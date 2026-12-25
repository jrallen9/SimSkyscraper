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

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            List<RoomState> rooms = sim.State.Rooms;
            int n = rooms.Count;
            if (_tech.Length < n) { _tech = new int[n]; _load = new float[n]; }

            // New faults. One draw per room that can break, in list order, so the same seed breaks the same rooms.
            for (int i = 0; i < n; i++)
            {
                RoomState room = rooms[i];
                room.Repair = default(RepairDay);
                room.Repair.Technician = -1;
                if (room.Fault > 0f || room.Def.Category == RoomCategory.Entrance || balance.BreakdownBasePerDay <= 0f) continue;
                float chance = balance.BreakdownBasePerDay * (1f + balance.BreakdownWearGain * room.Wear);
                float draw = SimRandom.NextFloat(ref sim.State.Rng.State);
                if (draw >= chance) continue;
                // The same draw sets how bad it is: a rare break is a bad one. Position inside the chance, 0 to 1.
                float severity = chance > 0f ? draw / chance : 0f;
                room.FaultWork = SimMath.Lerp(balance.BreakdownWorkMin, balance.BreakdownWorkMax, severity);
                room.Fault = room.FaultWork;
                room.FaultDays = 0f;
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
            double outsidePrice = 1.0 + balance.OutsidePriceCycleGain * sim.State.Economy.Outside.Cycle;
            for (int i = 0; i < n; i++)
            {
                RoomState room = rooms[i];
                if (room.Fault <= 0f) continue;
                RepairDay day = default(RepairDay);
                day.Technician = -1;
                float left = room.Fault;
                // Bays first: their staff are already on the tower's books.
                day.FromBay = Math.Min(left, balance.BayRepairPerDay * room.Coverage[(int)ServiceKind.Maintenance]);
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
            sim.Post(LedgerCategory.Repairs, -fees);
        }

        private static bool CanRepair(RoomState room)
        {
            return room.Def.RepairWorkPerStaff > 0f && room.Occupancy == OccupancyState.Occupied && room.HasAccess && room.Fault <= 0f;
        }
    }
}
