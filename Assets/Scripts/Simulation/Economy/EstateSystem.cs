using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// The owner's holdings (Formulas.md 69). Prices and the day's lots are pure functions of the estate's seed, the day and the
    /// outside cycle: they draw nothing from the simulation's random stream and nothing about them is saved.
    /// </summary>
    internal static class EstateModel
    {
        private static double Wave(ulong seed, HoldingClass c, int which, int day, float days)
        {
            if (days <= 0f) return 0.0;
            float phase = OutsideCycleModel.PhaseFromSeed(seed, (ulong)(100 + (int)c * 3 + which));
            return Math.Sin(2.0 * Math.PI * (day / (double)days + phase));
        }

        /// <summary>A class's wander on a day, -1 to 1: three slow waves of fixed lengths, started where the seed puts them.</summary>
        public static double Noise(TowerSim sim, HoldingClass c, int day)
        {
            BalanceDef b = sim.Balance;
            ulong seed = sim.State.Estate.Seed;
            return 0.5 * Wave(seed, c, 0, day, b.HoldingWaveDaysA) + 0.3 * Wave(seed, c, 1, day, b.HoldingWaveDaysB) + 0.2 * Wave(seed, c, 2, day, b.HoldingWaveDaysC);
        }

        /// <summary>What a class's base prices are multiplied by on a day: its drift since day 0, its lean with the cycle and its wander.</summary>
        public static double Index(TowerSim sim, HoldingClass c, int day)
        {
            BalanceDef b = sim.Balance;
            double drift = c == HoldingClass.Art ? b.ArtDriftPerDay : -b.LuxuryFadePerDay;
            double beta = c == HoldingClass.Art ? b.ArtCycleBeta : b.LuxuryCycleBeta;
            double wander = c == HoldingClass.Art ? b.ArtWander : b.LuxuryWander;
            double level = 1.0 + beta * OutsideCycleModel.Value(sim, day) + wander * Noise(sim, c, day);
            return Math.Pow(1.0 + drift, Math.Max(0, day)) * Math.Max(0.1, level);
        }

        public static double CarryRate(BalanceDef b, HoldingClass c) { return c == HoldingClass.Art ? b.ArtCarryPerDay : b.LuxuryCarryPerDay; }

        public static long Price(TowerSim sim, HoldingDef def, int day) { return Math.Max(1, SimMath.RoundMoney(def.BasePrice * Index(sim, def.Class, day))); }
        public static long BuyPrice(TowerSim sim, HoldingDef def, int day) { return SimMath.RoundMoney(Price(sim, def, day) * (1.0 + sim.Balance.DealerSpread)); }
        public static long SellPrice(TowerSim sim, HoldingDef def, int day) { return SimMath.RoundMoney(Price(sim, def, day) * (1.0 - sim.Balance.DealerSpread)); }

        public static int IndexOfHeld(TowerSim sim, string id)
        {
            List<HeldPiece> pieces = sim.State.Estate.Pieces;
            for (int i = 0; i < pieces.Count; i++) if (pieces[i].Id == id) return i;
            return -1;
        }

        private static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>
        /// Lot number i of a day, or null when its band has nothing left. The catalogue, cheapest first, is cut into as many bands
        /// as there are lots and one piece is drawn from each, so there is always something cheap and something dear on offer.
        /// The bands are cut over the whole catalogue, not over what is left, so buying one lot does not change the others that day.
        /// </summary>
        public static HoldingDef Lot(TowerSim sim, int day, int i)
        {
            IReadOnlyList<HoldingDef> all = sim.Blueprints.Holdings;
            int lots = sim.Balance.DealerLotsPerDay;
            if (i < 0 || i >= lots || all.Count == 0) return null;
            int from = (int)((long)i * all.Count / lots), to = (int)((long)(i + 1) * all.Count / lots);
            if (to <= from) return null;
            ulong h = Mix(sim.State.Estate.Seed + 0x9E3779B97F4A7C15UL * (ulong)((long)day * 16 + i + 1));
            int start = (int)(h % (ulong)(to - from));
            // Walk on from the drawn piece past what the owner already held. A piece bought today was this lot: its place stays empty until tomorrow.
            List<HeldPiece> pieces = sim.State.Estate.Pieces;
            for (int k = 0; k < to - from; k++)
            {
                HoldingDef def = all[from + (start + k) % (to - from)];
                int held = IndexOfHeld(sim, def.Id);
                if (held < 0) return def;
                if (pieces[held].BoughtDay == day) return null;
            }
            return null;
        }

        public static void Lots(TowerSim sim, int day, List<HoldingDef> into)
        {
            into.Clear();
            for (int i = 0; i < sim.Balance.DealerLotsPerDay; i++)
            {
                HoldingDef def = Lot(sim, day, i);
                if (def != null) into.Add(def);
            }
        }

        public static bool Offered(TowerSim sim, string id)
        {
            for (int i = 0; i < sim.Balance.DealerLotsPerDay; i++)
            {
                HoldingDef def = Lot(sim, sim.CurrentDay, i);
                if (def != null && def.Id == id) return true;
            }
            return false;
        }

        public static int SlotsOf(RoomDef def, HoldingClass c) { return c == HoldingClass.Art ? def.ArtSlots : def.LuxurySlots; }

        /// <summary>Whether a comes before b on show: the more prestigious first, then by id so the order never depends on when a piece was bought.</summary>
        private static bool Before(HoldingDef a, HoldingDef b)
        {
            return a.Prestige != b.Prestige ? a.Prestige > b.Prestige : string.CompareOrdinal(a.Id, b.Id) < 0;
        }

        /// <summary>
        /// The pieces of one class in the order they go on show (Formulas.md 70): the most prestigious first. The rooms, in the
        /// order they were built, take them in that order until the places run out; what is left over is in storage.
        /// </summary>
        public static void Ranked(TowerSim sim, HoldingClass c, List<HoldingDef> into)
        {
            into.Clear();
            List<HeldPiece> pieces = sim.State.Estate.Pieces;
            for (int i = 0; i < pieces.Count; i++)
            {
                HoldingDef def;
                if (!sim.Blueprints.TryGetHolding(pieces[i].Id, out def) || def.Class != c) continue;
                int at = into.Count;
                while (at > 0 && Before(def, into[at - 1])) at--;
                into.Insert(at, def);
            }
        }

        public static int Places(TowerSim sim, HoldingClass c)
        {
            int places = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) places += SlotsOf(rooms[i].Def, c);
            return places;
        }

        /// <summary>Fills the list with the pieces of one class shown in a room, best first. Empty for a room with no places of that class.</summary>
        public static void ShownIn(TowerSim sim, RoomState room, HoldingClass c, List<HoldingDef> into)
        {
            int own = SlotsOf(room.Def, c);
            if (own <= 0) { into.Clear(); return; }
            int before = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count && rooms[i].Id < room.Id; i++) before += SlotsOf(rooms[i].Def, c);
            Ranked(sim, c, into);
            if (before >= into.Count) { into.Clear(); return; }
            into.RemoveRange(0, before);
            if (into.Count > own) into.RemoveRange(own, into.Count - own);
        }

        /// <summary>The room a held piece is shown in, or null when it is in storage.</summary>
        public static RoomState RoomShowing(TowerSim sim, HoldingDef piece, List<HoldingDef> scratch)
        {
            Ranked(sim, piece.Class, scratch);
            int rank = scratch.IndexOf(piece);
            if (rank < 0) return null;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                int slots = SlotsOf(rooms[i].Def, piece.Class);
                if (rank < slots) return rooms[i];
                rank -= slots;
            }
            return null;
        }

        /// <summary>The owner's standing: the prestige of every piece on show. What is in storage, and cash, add nothing.</summary>
        public static int Standing(TowerSim sim, List<HoldingDef> scratch)
        {
            int standing = 0;
            for (int c = 0; c < HoldingClasses.Count; c++)
            {
                Ranked(sim, (HoldingClass)c, scratch);
                int shown = Math.Min(scratch.Count, Places(sim, (HoldingClass)c));
                for (int i = 0; i < shown; i++) standing += scratch[i].Prestige;
            }
            return standing;
        }

        /// <summary>The rank a standing earns, 0 to 5.</summary>
        public static int Rank(BalanceDef b, int standing)
        {
            if (standing >= b.StandingRank5) return 5;
            if (standing >= b.StandingRank4) return 4;
            if (standing >= b.StandingRank3) return 3;
            if (standing >= b.StandingRank2) return 2;
            return standing >= b.StandingRank1 ? 1 : 0;
        }

        /// <summary>How full a room looks, 0 (bare) to 4 (lavish), from the places it has filled across both classes.</summary>
        public static int Look(int shown, int places)
        {
            if (places <= 0 || shown <= 0) return 0;
            if (shown >= places) return 4;
            return 1 + Math.Min(2, 3 * shown / places);
        }

        /// <summary>What everything held would fetch if sold today.</summary>
        public static long SaleValue(TowerSim sim)
        {
            long value = 0;
            List<HeldPiece> pieces = sim.State.Estate.Pieces;
            int day = sim.CurrentDay;
            for (int i = 0; i < pieces.Count; i++)
            {
                HoldingDef def;
                if (sim.Blueprints.TryGetHolding(pieces[i].Id, out def)) value += SellPrice(sim, def, day);
            }
            return value;
        }

        /// <summary>What everything held costs to keep for a day.</summary>
        public static long CarryPerDay(TowerSim sim)
        {
            long carry = 0;
            List<HeldPiece> pieces = sim.State.Estate.Pieces;
            int day = sim.CurrentDay;
            for (int i = 0; i < pieces.Count; i++)
            {
                HoldingDef def;
                if (sim.Blueprints.TryGetHolding(pieces[i].Id, out def)) carry += SimMath.RoundMoney(Price(sim, def, day) * CarryRate(sim.Balance, def.Class));
            }
            return carry;
        }
    }

    /// <summary>Daily, before the books are settled: what the owner holds is paid for (Formulas.md 69).</summary>
    internal sealed class EstateSystem : ISimSystem
    {
        public string Name { get { return "Estate"; } }

        public void Run(TowerSim sim)
        {
            if (sim.State.Estate.Pieces.Count == 0) return;
            sim.Post(LedgerCategory.Carrying, -EstateModel.CarryPerDay(sim));
        }
    }
}
