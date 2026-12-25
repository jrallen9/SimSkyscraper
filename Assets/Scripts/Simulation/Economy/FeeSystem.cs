using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Service fees (Formulas.md 45). A fee the player has switched on is charged each day to every occupied room
    /// that the matching service reaches, in proportion to the coverage it gets. It is a share of the rent the room pays.
    /// </summary>
    internal static class FeeSystem
    {
        /// <summary>What a room pays today for one fee: nothing if the fee is off, the room is empty, or no cover reaches it.</summary>
        public static long Charge(TowerSim sim, RoomState room, FeeKind kind)
        {
            if (!FeeKinds.IsServiceFee(kind)) return 0;
            if (!sim.State.Economy.FeesOn[(int)kind] || room.Occupancy != OccupancyState.Occupied) return 0;
            float coverage = room.Coverage[(int)FeeKinds.Service(kind)];
            if (coverage <= 0f) return 0;
            BalanceDef balance = sim.Balance;
            double rent = (double)room.Def.BaseRent * balance.TierRentMult(room.Tier) * sim.RentFactor(room.Def.Category);
            return SimMath.RoundMoney(rent * balance.FeeShare(kind) * coverage);
        }

        /// <summary>The share of its rent a room pays in fees right now, 0 when none is charged.</summary>
        public static float Load(TowerSim sim, RoomState room)
        {
            float load = 0f;
            for (int k = 0; k < FeeKinds.Count; k++)
            {
                var kind = (FeeKind)k;
                if (!FeeKinds.IsServiceFee(kind)) continue;
                if (!sim.State.Economy.FeesOn[k] || room.Occupancy != OccupancyState.Occupied) continue;
                float coverage = room.Coverage[(int)FeeKinds.Service(kind)];
                if (coverage > 0f) load += sim.Balance.FeeShare(kind) * coverage;
            }
            return load;
        }

        /// <summary>The day's takings for one fee, over every room.</summary>
        public static long Collect(TowerSim sim, FeeKind kind)
        {
            long total = 0;
            if (kind == FeeKind.Parking)
            {
                if (!sim.State.Economy.FeesOn[(int)FeeKind.Parking]) return 0;
                for (int i = 0; i < sim.Entrances.Count; i++) total += (long)sim.Entrances[i].PassedToday * sim.Entrances[i].Def.FeePerUse;
                return total;
            }
            var rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) total += Charge(sim, rooms[i], kind);
            return total;
        }

        /// <summary>The fares on everyone who came in through a transit station today, whether or not the tower keeps them (Formulas.md 57).</summary>
        public static long Fares(TowerSim sim)
        {
            long total = 0;
            for (int i = 0; i < sim.Entrances.Count; i++) total += (long)sim.Entrances[i].PassedToday * sim.Entrances[i].Def.FarePerUse;
            return total;
        }

        /// <summary>What free transit does to a station's reach: 1, or more for an entrance with a fare while the policy pays it (Formulas.md 57).</summary>
        public static float TransitReach(TowerSim sim, RoomDef entrance)
        {
            return entrance.FarePerUse > 0 && sim.PolicyOn(PolicyKind.FreeTransit) ? 1f + sim.Balance.FreeTransitPoolGain : 1f;
        }

        /// <summary>The day's count of people through each entrance starts again from nothing.</summary>
        public static void EndOfDay(TowerSim sim)
        {
            for (int i = 0; i < sim.Entrances.Count; i++) sim.Entrances[i].PassedToday = 0;
        }

        /// <summary>How much of an entrance's pull is left: 1, or less for a garage while the parking fee is on (Formulas.md 49).</summary>
        public static float Welcome(TowerSim sim, RoomDef entrance)
        {
            if (entrance.FeePerUse <= 0 || !sim.State.Economy.FeesOn[(int)FeeKind.Parking]) return 1f;
            return 1f - sim.Balance.ParkingFeeDeterrent;
        }
    }
}
