using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Transport;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Breakdowns and repairs (Formulas.md 46), worked out once a day before the businesses. A worn room can break down; while it does it is
    /// out of order. Maintenance bays in reach repair it for nothing beyond their upkeep, repair technicians in reach repair it for a fee that
    /// is their revenue, and an outside crew comes for a higher fee once the fault has waited. Nothing is lost for good: a fault only costs
    /// output, custom and satisfaction until it is mended.
    /// </summary>
    internal sealed class BreakdownSystem : ISimSystem
    {
        public string Name { get { return "Breakdown"; } }

        private int[] _tech = new int[0];
        private float[] _load = new float[0];
        /// <summary>Work each technician office has already done today, so elevators only get what is left (Formulas.md 48).</summary>
        private float[] _spent = new float[0];
        /// <summary>Rooms that broke in this run: work on them starts tomorrow, so the player sees every fault.</summary>
        private bool[] _fresh = new bool[0];

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            List<RoomState> rooms = sim.State.Rooms;
            int n = rooms.Count;
            if (_tech.Length < n) { _tech = new int[n]; _load = new float[n]; _spent = new float[n]; _fresh = new bool[n]; }
            Array.Clear(_spent, 0, n);

            // New faults. One draw per room that can break, in list order, so the same seed breaks the same rooms.
            for (int i = 0; i < n; i++)
            {
                RoomState room = rooms[i];
                room.Repair = default(RepairDay);
                room.Repair.Technician = -1;
                room.Repair.Bay = -1;
                _fresh[i] = false;
                if (room.Fault > 0f || room.Def.Category == RoomCategory.Entrance || balance.BreakdownBasePerDay <= 0f) continue;
                float chance = Chance(balance, balance.BreakdownBasePerDay, balance.BreakdownWearGain, room.Wear);
                float draw = SimRandom.NextFloat(ref sim.State.Rng.State);
                if (draw >= chance) continue;
                // The same draw sets how bad it is: a rare break is a bad one. Position inside the chance, 0 to 1.
                float severity = chance > 0f ? draw / chance : 0f;
                room.FaultWork = SimMath.Lerp(balance.BreakdownWorkMin, balance.BreakdownWorkMax, severity);
                room.Fault = room.FaultWork;
                room.FaultDays = 0f;
                _fresh[i] = true;
                sim.Events.Raise(new RoomFaultChanged { RoomId = room.Id, Broken = true, Work = room.Fault });
            }

            // Bays and technicians reach a broken room by the day's coverage and routes.
            sim.Fields.Services.Compute(sim);
            for (int i = 0; i < n; i++) { _tech[i] = -1; _load[i] = 0f; }
            for (int i = 0; i < n; i++)
            {
                RoomState room = rooms[i];
                if (room.Fault <= 0f) continue;
                float best = 0f;
                for (int j = 0; j < n; j++)
                {
                    if (j == i || !CanRepair(rooms[j])) continue;
                    float reach = BusinessSystem.Reach(sim, rooms[j], room);
                    if (reach > best) { best = reach; _tech[i] = j; }
                }
                if (_tech[i] >= 0) _load[_tech[i]] += balance.TechRepairPerRoomDay;
            }

            long fees = 0;
            // The outside readout is not saved and the business run fills it after this, so the cycle is worked out here: otherwise the first
            // day after a load priced the outside crew as if the cycle were level, and a loaded game ran apart from the one saved.
            double outsidePrice = 1.0 + balance.OutsidePriceCycleGain * OutsideCycleModel.Value(sim, sim.CurrentDay);
            for (int i = 0; i < n; i++)
            {
                RoomState room = rooms[i];
                if (room.Fault <= 0f) continue;
                RepairDay day = default(RepairDay);
                day.Technician = -1;
                float left = room.Fault;
                // Bays first: their staff are already on the tower's books. A crew walks over when the elevators are quiet,
                // so the bay's reach is by the route without queues: a crowded shaft does not leave a room unmended.
                day.BayReach = BayReach(sim, room, out day.Bay);
                if (_fresh[i]) { room.Repair = day; continue; } // work starts tomorrow
                day.FromBay = Math.Min(left, balance.BayRepairPerDay * day.BayReach);
                left -= day.FromBay;
                int t = _tech[i];
                if (t >= 0 && left > 0f)
                {
                    RoomState tech = rooms[t];
                    float capacity = tech.Headcount * tech.Def.RepairWorkPerStaff;
                    float served = Math.Min(1f, capacity / Math.Max(_load[t], 1e-6f));
                    float reach = BusinessSystem.Reach(sim, tech, room);
                    day.FromTech = Math.Min(left, balance.TechRepairPerRoomDay * reach * served);
                    left -= day.FromTech;
                    _spent[t] += day.FromTech;
                    day.Technician = tech.Id;
                    long fee = SimMath.RoundMoney(day.FromTech * (double)balance.RepairFeePerWork);
                    tech.Repair.Earned += fee; // the technician's revenue for the day, read by the business run
                    day.Fee += fee;
                }
                if (room.FaultDays >= balance.OutsideCallDays && left > 0f)
                {
                    day.Called = true;
                    day.FromOutside = Math.Min(left, balance.OutsideRepairPerDay);
                    left -= day.FromOutside;
                    day.Fee += SimMath.RoundMoney(day.FromOutside * (double)balance.RepairFeePerWork * balance.OutsideFeeMult * outsidePrice);
                }
                fees += day.Fee;
                room.Fault = Math.Max(0f, room.Fault - (day.FromBay + day.FromTech + day.FromOutside));
                room.FaultDays += 1f;
                if (room.Fault <= 1e-4f)
                {
                    room.Fault = 0f;
                    room.FaultDays = 0f;
                    room.Wear = SimMath.Clamp01(room.Wear - balance.RepairWearRelief);
                    sim.Events.Raise(new RoomFaultChanged { RoomId = room.Id, Broken = false, Work = 0f });
                }
                room.Repair = day;
            }
            fees += RunElevators(sim, outsidePrice);
            sim.Post(LedgerCategory.Repairs, -fees);
        }

        /// <summary>Straight-line reach of a facility to a shaft (Formulas.md 48): there is no room to route to, so walking along the floor plus a fixed cost per floor stand in.</summary>
        private static float ShaftReach(TowerSim sim, RoomState facility, float reachTicks, TransportState shaft)
        {
            BalanceDef balance = sim.Balance;
            if (!facility.HasAccess || facility.Fault > 0f || reachTicks <= 0f) return 0f;
            float cost = Math.Abs(facility.AccessColumn - shaft.Column) / Math.Max(balance.WalkCellsPerTick, 1e-3f) + Math.Abs(facility.Floor - shaft.EntryFloor) * balance.ElevatorServiceFloorTicks;
            return 1f - SimMath.Smoothstep(balance.ReachSoftStart * reachTicks, reachTicks, cost);
        }

        /// <summary>
        /// Elevator cars wear, break down and are mended like rooms (Formulas.md 48). A broken car crawls; it never stops, so a tower
        /// with one shaft is slowed, not stranded. Returns what the tower paid for repairs today.
        /// </summary>
        private long RunElevators(TowerSim sim, double outsidePrice)
        {
            BalanceDef balance = sim.Balance;
            List<RoomState> rooms = sim.State.Rooms;
            List<TransportState> transports = sim.State.Transports;
            long fees = 0;
            for (int ti = 0; ti < transports.Count; ti++)
            {
                TransportState shaft = transports[ti];
                if (shaft.Closing || shaft.Def == null || shaft.Def.Kind != TransportKind.Elevator || shaft.Cars.Count == 0) continue;
                // The best maintenance bay and technician office in reach of this shaft.
                float bay = 0f, techReach = 0f;
                int tech = -1;
                for (int j = 0; j < rooms.Count; j++)
                {
                    RoomState r = rooms[j];
                    if (r.Def.ProvidesService && r.Def.Service == ServiceKind.Maintenance)
                        bay = Math.Max(bay, ShaftReach(sim, r, r.Def.ReachTicks, shaft));
                    if (CanRepair(r))
                    {
                        float reach = ShaftReach(sim, r, balance.InputReachTicks, shaft);
                        if (reach > techReach) { techReach = reach; tech = j; }
                    }
                }
                int riders = 0;
                for (int h = 0; h < 24; h++) riders += shaft.RidersFromEntryYesterday[h] + shaft.RidersToEntryYesterday[h] + shaft.RidersBetweenYesterday[h];
                float usage = SimMath.Clamp01(riders / Math.Max(1f, shaft.Cars.Count * balance.ElevatorBusyRidersPerCar));
                int broken = 0;
                for (int c = 0; c < shaft.Cars.Count; c++) if (shaft.Cars[c].Fault > 0f) broken++;
                for (int c = 0; c < shaft.Cars.Count; c++)
                {
                    CarState car = shaft.Cars[c];
                    car.Repair = default(RepairDay);
                    car.Repair.Technician = -1;
                    car.Wear = SimMath.Clamp01(car.Wear + balance.ElevatorWearPerDay * (1f + balance.ElevatorWearUsageFactor * usage) - balance.MaintenanceRepairPerDay * bay);
                    if (car.Fault <= 0f)
                    {
                        float chance = Chance(balance, balance.ElevatorBreakdownPerDay, balance.ElevatorBreakdownWearGain, car.Wear);
                        float draw = chance > 0f ? SimRandom.NextFloat(ref sim.State.Rng.State) : 1f;
                        if (draw >= chance) continue;
                        car.FaultWork = SimMath.Lerp(balance.BreakdownWorkMin, balance.BreakdownWorkMax, draw / chance);
                        car.Fault = car.FaultWork;
                        car.FaultDays = 0f;
                        sim.Events.Raise(new CarFaultChanged { TransportId = shaft.Id, CarIndex = c, Broken = true, Work = car.Fault });
                        continue; // work starts tomorrow
                    }
                    RepairDay day = default(RepairDay);
                    day.Technician = -1;
                    float left = car.Fault;
                    day.FromBay = Math.Min(left, balance.BayRepairPerDay * bay);
                    left -= day.FromBay;
                    if (tech >= 0 && left > 0f)
                    {
                        RoomState office = rooms[tech];
                        float capacity = Math.Max(0f, office.Headcount * office.Def.RepairWorkPerStaff - _spent[tech]);
                        day.FromTech = Math.Min(left, Math.Min(balance.TechRepairPerRoomDay * techReach, capacity));
                        left -= day.FromTech;
                        _spent[tech] += day.FromTech;
                        day.Technician = office.Id;
                        long fee = SimMath.RoundMoney(day.FromTech * (double)balance.RepairFeePerWork);
                        office.Repair.Earned += fee;
                        day.Fee += fee;
                    }
                    if (car.FaultDays >= balance.OutsideCallDays && left > 0f)
                    {
                        day.Called = true;
                        day.FromOutside = Math.Min(left, balance.OutsideRepairPerDay);
                        left -= day.FromOutside;
                        day.Fee += SimMath.RoundMoney(day.FromOutside * (double)balance.RepairFeePerWork * balance.OutsideFeeMult * outsidePrice);
                    }
                    fees += day.Fee;
                    car.Fault = Math.Max(0f, car.Fault - (day.FromBay + day.FromTech + day.FromOutside));
                    car.FaultDays += 1f;
                    if (car.Fault <= 1e-4f)
                    {
                        car.Fault = 0f;
                        car.FaultDays = 0f;
                        car.Wear = SimMath.Clamp01(car.Wear - balance.RepairWearRelief);
                        sim.Events.Raise(new CarFaultChanged { TransportId = shaft.Id, CarIndex = c, Broken = false, Work = 0f });
                    }
                    car.Repair = day;
                }
            }
            return fees;
        }

        /// <summary>The chance of a breakdown in a day (Formulas.md 46): nothing below BreakdownWearStart, so new and well-kept rooms and cars never break.</summary>
        internal static float Chance(BalanceDef balance, float basePerDay, float wearGain, float wear)
        {
            return basePerDay * (1f + wearGain * wear) * SimMath.Smoothstep(balance.BreakdownWearStart, balance.BreakdownWearFull, wear);
        }

        /// <summary>How well the best working maintenance bay reaches a room, 0 to 1, by the route without queues, and which bay it is (-1 for none).</summary>
        internal static float BayReach(TowerSim sim, RoomState room, out int bayId)
        {
            return FacilityReach(sim, room, ServiceKind.Maintenance, out bayId);
        }

        /// <summary>How well the best working facility of a kind reaches a room, 0 to 1, by the route without queues, and which room it is (-1 for none).</summary>
        internal static float FacilityReach(TowerSim sim, RoomState room, ServiceKind kind, out int facilityId)
        {
            facilityId = -1;
            float best = 0f;
            List<RoomState> rooms = sim.State.Rooms;
            for (int j = 0; j < rooms.Count; j++)
            {
                RoomState facility = rooms[j];
                RoomDef def = facility.Def;
                if (facility == room || !def.ProvidesService || def.Service != kind || facility.Fault > 0f || def.ReachTicks <= 0f) continue;
                if (!facility.HasAccess || !room.HasAccess) continue;
                RouteEntry route = sim.FreeFlowRoutes.Get(facility, room);
                if (!route.Found) continue;
                float reach = 1f - SimMath.Smoothstep(sim.Balance.ReachSoftStart * def.ReachTicks, def.ReachTicks, route.Cost);
                if (reach > best) { best = reach; facilityId = facility.Id; }
            }
            return best;
        }

        private static bool CanRepair(RoomState room)
        {
            return room.Def.RepairWorkPerStaff > 0f && room.Occupancy == OccupancyState.Occupied && room.HasAccess && room.Fault <= 0f;
        }
    }
}
