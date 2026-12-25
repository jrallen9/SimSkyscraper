using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Service fees (Formulas.md 42). A fee the player has switched on is charged each day to every occupied room
    /// that the matching service reaches, in proportion to the coverage it gets. It is a share of the rent the room pays.
    /// </summary>
    internal static class FeeSystem
    {
        /// <summary>What a room pays today for one fee: nothing if the fee is off, the room is empty, or no cover reaches it.</summary>
        public static long Charge(TowerSim sim, RoomState room, FeeKind kind)
        {
            if (!sim.State.Economy.FeesOn[(int)kind] || room.Occupancy != OccupancyState.Occupied) return 0;
            float coverage = room.Coverage[(int)FeeKinds.Service(kind)];
            if (coverage <= 0f) return 0;
            BalanceDef balance = sim.Balance;
            double rent = (double)room.Def.BaseRent * balance.TierRentMult(room.Tier) * sim.State.Economy.RentSliders[(int)room.Def.Category];
            return SimMath.RoundMoney(rent * balance.FeeShare(kind) * coverage);
        }

        /// <summary>The share of its rent a room pays in fees right now, 0 when none is charged.</summary>
        public static float Load(TowerSim sim, RoomState room)
        {
            float load = 0f;
            for (int k = 0; k < FeeKinds.Count; k++)
            {
                var kind = (FeeKind)k;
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
            var rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) total += Charge(sim, rooms[i], kind);
            return total;
        }
    }
}
