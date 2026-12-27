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
            // Art drifts up and luxury goods fade; precious resources hold their level and lean against the cycle (Formulas.md 71).
            double drift = c == HoldingClass.Art ? b.ArtDriftPerDay : c == HoldingClass.Luxury ? -b.LuxuryFadePerDay : 0.0;
            double beta = c == HoldingClass.Art ? b.ArtCycleBeta : c == HoldingClass.Luxury ? b.LuxuryCycleBeta : -b.PreciousCycleBeta;
            double wander = c == HoldingClass.Art ? b.ArtWander : c == HoldingClass.Luxury ? b.LuxuryWander : b.PreciousWander;
            double level = 1.0 + beta * OutsideCycleModel.Value(sim, day) + wander * Noise(sim, c, day);
            return Math.Pow(1.0 + drift, Math.Max(0, day)) * Math.Max(0.1, level);
        }

        public static double CarryRate(BalanceDef b, HoldingClass c) { return c == HoldingClass.Art ? b.ArtCarryPerDay : c == HoldingClass.Luxury ? b.LuxuryCarryPerDay : b.PreciousCarryPerDay; }

        public static long Price(TowerSim sim, HoldingDef def, int day) { return Math.Max(1, SimMath.RoundMoney(def.BasePrice * Index(sim, def.Class, day))); }
        public static long BuyPrice(TowerSim sim, HoldingDef def, int day) { return SimMath.RoundMoney(Price(sim, def, day) * (1.0 + BrokerModel.Spread(sim))); }
        public static long SellPrice(TowerSim sim, HoldingDef def, int day) { return SimMath.RoundMoney(Price(sim, def, day) * (1.0 - BrokerModel.Spread(sim))); }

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
            int lots = sim.Balance.DealerLotsPerDay;
            if (i < 0 || i >= LotCount(sim) || lots <= 0) return null;
            HoldingDef drawn = Draw(sim, day, i, null);
            // A brokerage's lots (Formulas.md 74) are a second draw from each band, never the piece the dealer drew from it.
            if (i >= lots && drawn != null) drawn = Draw(sim, day, i, Draw(sim, day, i - lots, null));
            // A piece bought today was this lot: its place stays empty until tomorrow.
            return drawn == null || IndexOfHeld(sim, drawn.Id) >= 0 ? null : drawn;
        }

        /// <summary>The dealer's three lots, and as many again as the best staffed brokerage adds.</summary>
        public static int LotCount(TowerSim sim) { return sim.Balance.DealerLotsPerDay + Math.Min(sim.Balance.DealerLotsPerDay, BrokerModel.ExtraLots(sim)); }

        /// <summary>
        /// The piece draw number i of a day lands on: the band's pieces from a start the seed and the day fix, past whatever the
        /// owner held before today and past <paramref name="not"/>. What was bought today still counts as drawn, so buying one
        /// lot never changes the others that day.
        /// </summary>
        private static HoldingDef Draw(TowerSim sim, int day, int i, HoldingDef not)
        {
            IReadOnlyList<HoldingDef> all = sim.Blueprints.Pieces;
            int lots = sim.Balance.DealerLotsPerDay, band = i % lots;
            if (all.Count == 0) return null;
            int from = (int)((long)band * all.Count / lots), to = (int)((long)(band + 1) * all.Count / lots);
            if (to <= from) return null;
            ulong h = Mix(sim.State.Estate.Seed + 0x9E3779B97F4A7C15UL * (ulong)((long)day * 16 + i + 1));
            int start = (int)(h % (ulong)(to - from));
            List<HeldPiece> pieces = sim.State.Estate.Pieces;
            for (int k = 0; k < to - from; k++)
            {
                HoldingDef def = all[from + (start + k) % (to - from)];
                if (def == not) continue;
                int held = IndexOfHeld(sim, def.Id);
                if (held < 0 || pieces[held].BoughtDay == day) return def;
            }
            return null;
        }

        public static void Lots(TowerSim sim, int day, List<HoldingDef> into)
        {
            into.Clear();
            int count = LotCount(sim);
            for (int i = 0; i < count; i++)
            {
                HoldingDef def = Lot(sim, day, i);
                if (def != null) into.Add(def);
            }
        }

        public static bool Offered(TowerSim sim, string id)
        {
            int count = LotCount(sim);
            for (int i = 0; i < count; i++)
            {
                HoldingDef def = Lot(sim, sim.CurrentDay, i);
                if (def != null && def.Id == id) return true;
            }
            return false;
        }

        public static int SlotsOf(RoomDef def, HoldingClass c) { return c == HoldingClass.Art ? def.ArtSlots : c == HoldingClass.Luxury ? def.LuxurySlots : 0; }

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
            return standing + VaultModel.Standing(sim) + ComputeModel.Standing(sim);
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
            return value + VaultModel.SaleValue(sim) + sim.State.Estate.Bonds + FundModel.SaleValue(sim) + ComputeModel.SaleValue(sim);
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
            return carry + VaultModel.CarryPerDay(sim);
        }
    }

    /// <summary>
    /// Precious resources and the vault (Formulas.md 71). They are held by the unit, need room in a vault to be bought, and cost
    /// more to keep the less of them a security post covers.
    /// </summary>
    internal static class VaultModel
    {
        public static int IndexOf(TowerSim sim, string id)
        {
            List<HeldStock> stock = sim.State.Estate.Stock;
            for (int i = 0; i < stock.Count; i++) if (stock[i].Id == id) return i;
            return -1;
        }

        public static int UnitsOf(TowerSim sim, string id) { int at = IndexOf(sim, id); return at < 0 ? 0 : sim.State.Estate.Stock[at].Units; }

        public static int Units(TowerSim sim)
        {
            int units = 0;
            List<HeldStock> stock = sim.State.Estate.Stock;
            for (int i = 0; i < stock.Count; i++) units += stock[i].Units;
            return units;
        }

        public static int Capacity(TowerSim sim)
        {
            int capacity = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) capacity += rooms[i].Def.VaultUnits;
            return capacity;
        }

        /// <summary>The units kept in one vault: the vaults fill in the order they were built.</summary>
        public static int UnitsIn(TowerSim sim, RoomState room)
        {
            if (room.Def.VaultUnits <= 0) return 0;
            int before = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count && rooms[i].Id < room.Id; i++) before += rooms[i].Def.VaultUnits;
            return Math.Max(0, Math.Min(room.Def.VaultUnits, Units(sim) - before));
        }

        /// <summary>
        /// The share of the units held that a security post covers, 0 to 1: each vault's units count at that vault's security
        /// cover, and units with no vault to lie in (a vault was demolished) count as uncovered. 1 when nothing is held.
        /// </summary>
        public static float Cover(TowerSim sim)
        {
            int units = Units(sim);
            if (units <= 0) return 1f;
            float covered = 0f;
            int left = units;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count && left > 0; i++)
            {
                RoomState room = rooms[i];
                if (room.Def.VaultUnits <= 0) continue;
                int here = Math.Min(room.Def.VaultUnits, left);
                left -= here;
                float cover = room.Reachable ? room.Coverage[(int)ServiceKind.Security] : 0f;
                covered += here * Math.Max(0f, Math.Min(1f, cover));
            }
            return covered / units;
        }

        /// <summary>What the carrying cost of precious resources is multiplied by: 1 fully covered, 1 + UnguardedCarry with no cover at all.</summary>
        public static double Guard(TowerSim sim) { return 1.0 + sim.Balance.UnguardedCarry * (1.0 - Cover(sim)); }

        /// <summary>Units in a vault give standing; units with no vault to lie in give none. The most prestigious are counted first.</summary>
        public static int Standing(TowerSim sim)
        {
            int room = Capacity(sim), standing = 0;
            IReadOnlyList<HoldingDef> kinds = sim.Blueprints.Precious;
            for (int i = kinds.Count - 1; i >= 0 && room > 0; i--)
            {
                int units = Math.Min(room, UnitsOf(sim, kinds[i].Id));
                standing += units * kinds[i].Prestige;
                room -= units;
            }
            return standing;
        }

        public static long SaleValue(TowerSim sim)
        {
            long value = 0;
            List<HeldStock> stock = sim.State.Estate.Stock;
            for (int i = 0; i < stock.Count; i++)
            {
                HoldingDef def;
                if (sim.Blueprints.TryGetHolding(stock[i].Id, out def)) value += EstateModel.SellPrice(sim, def, sim.CurrentDay) * stock[i].Units;
            }
            return value;
        }

        public static long CarryPerDay(TowerSim sim)
        {
            List<HeldStock> stock = sim.State.Estate.Stock;
            if (stock.Count == 0) return 0;
            double value = 0;
            for (int i = 0; i < stock.Count; i++)
            {
                HoldingDef def;
                if (sim.Blueprints.TryGetHolding(stock[i].Id, out def)) value += (double)EstateModel.Price(sim, def, sim.CurrentDay) * stock[i].Units;
            }
            return SimMath.RoundMoney(value * sim.Balance.PreciousCarryPerDay * Guard(sim));
        }

        public static RejectReason ValidateBuy(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            HoldingDef def;
            if (!sim.Blueprints.TryGetHolding(c.BlueprintId, out def) || def.Class != HoldingClass.Precious) return RejectReason.UnknownTarget;
            if (c.Amount <= 0 || c.Amount > 100000) return RejectReason.InvalidValue;
            if (Units(sim) + c.Amount > Capacity(sim)) return RejectReason.VaultFull;
            cost = EstateModel.BuyPrice(sim, def, sim.CurrentDay) * c.Amount;
            if (sim.State.Economy.Solvency.Status == SolvencyStatus.Receivership) return RejectReason.Receivership;
            return sim.CanSpend(cost);
        }

        public static RejectReason ValidateSell(TowerSim sim, Command c)
        {
            if (c.Amount <= 0) return RejectReason.InvalidValue;
            return UnitsOf(sim, c.BlueprintId) >= c.Amount ? RejectReason.None : RejectReason.UnknownTarget;
        }

        public static void Buy(TowerSim sim, string id, int units, long cost)
        {
            int at = IndexOf(sim, id);
            if (at < 0) { sim.State.Estate.Stock.Add(new HeldStock { Id = id }); at = sim.State.Estate.Stock.Count - 1; }
            HeldStock held = sim.State.Estate.Stock[at];
            held.Units += units;
            held.Paid += cost;
            sim.Post(LedgerCategory.Holdings, -cost);
            sim.Events.Raise(new HoldingBought { HoldingId = id, Price = cost, Units = units });
        }

        public static void Sell(TowerSim sim, string id, int units)
        {
            int at = IndexOf(sim, id);
            HoldingDef def;
            if (at < 0 || units <= 0 || !sim.Blueprints.TryGetHolding(id, out def)) return;
            HeldStock held = sim.State.Estate.Stock[at];
            units = Math.Min(units, held.Units);
            long price = EstateModel.SellPrice(sim, def, sim.CurrentDay) * units;
            long paid = units == held.Units ? held.Paid : SimMath.RoundMoney((double)held.Paid * units / held.Units);
            held.Units -= units;
            held.Paid -= paid;
            if (held.Units == 0) sim.State.Estate.Stock.RemoveAt(at);
            sim.Post(LedgerCategory.Holdings, price);
            sim.Events.Raise(new HoldingSold { HoldingId = id, Price = price, Paid = paid, Units = units });
        }

        /// <summary>Before the lender lends, the precious resources are sold (Formulas.md 71): they are the part of the owner's wealth kept for a bad day.</summary>
        public static void SellEverything(TowerSim sim)
        {
            List<HeldStock> stock = sim.State.Estate.Stock;
            for (int i = stock.Count - 1; i >= 0; i--) Sell(sim, stock[i].Id, stock[i].Units);
            // Bonds go too: they are money lent to the Commission, and it pays them back at par.
            if (sim.State.Estate.Bonds > 0) BrokerModel.ChangeBonds(sim, -sim.State.Estate.Bonds);
            FundModel.SellEverything(sim);
        }
    }

    /// <summary>
    /// The brokerage's doors (Formulas.md 74): while one is staffed the owner pays its narrower spread, the day's sale has more
    /// lots, and Seawall bonds can be bought.
    /// </summary>
    internal static class BrokerModel
    {
        public static bool Staffed(RoomState room)
        {
            return room.Def.BrokerSpread > 0f && room.Occupancy == OccupancyState.Occupied && room.HasAccess && room.Fault <= 0f && room.Headcount > 0f;
        }

        public static int Brokerages(TowerSim sim)
        {
            int n = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (Staffed(rooms[i])) n++;
            return n;
        }

        /// <summary>The spread each way on everything bought and sold: the outside dealer's, or the narrowest a staffed brokerage gives.</summary>
        public static double Spread(TowerSim sim)
        {
            double spread = sim.Balance.DealerSpread;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (Staffed(rooms[i]) && rooms[i].Def.BrokerSpread < spread) spread = rooms[i].Def.BrokerSpread;
            return spread;
        }

        public static int ExtraLots(TowerSim sim)
        {
            int extra = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (Staffed(rooms[i]) && rooms[i].Def.BrokerLots > extra) extra = rooms[i].Def.BrokerLots;
            return extra;
        }

        public static long BondCap(TowerSim sim)
        {
            long cap = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (Staffed(rooms[i])) cap += rooms[i].Def.BondCap;
            return cap;
        }

        public static long CouponPerDay(TowerSim sim) { return SimMath.RoundMoney(sim.State.Estate.Bonds * (double)sim.Balance.BondCoupon); }

        public static RejectReason ValidateBuy(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            if (c.Amount <= 0) return RejectReason.InvalidValue;
            if (sim.State.Estate.Bonds + c.Amount > BondCap(sim)) return RejectReason.BondLimit;
            cost = c.Amount;
            if (sim.State.Economy.Solvency.Status == SolvencyStatus.Receivership) return RejectReason.Receivership;
            return sim.CanSpend(cost);
        }

        public static RejectReason ValidateSell(TowerSim sim, Command c)
        {
            return c.Amount > 0 && c.Amount <= sim.State.Estate.Bonds ? RejectReason.None : RejectReason.InvalidValue;
        }

        /// <summary>Bonds bought (positive) or sold (negative), at par, on the holdings line.</summary>
        public static void ChangeBonds(TowerSim sim, long amount)
        {
            sim.State.Estate.Bonds += amount;
            sim.Post(LedgerCategory.Holdings, -amount);
        }
    }

    /// <summary>Daily, before the books are settled: what the owner holds is paid for (Formulas.md 69).</summary>
    internal sealed class EstateSystem : ISimSystem
    {
        public string Name { get { return "Estate"; } }

        public void Run(TowerSim sim)
        {
            // Bonds pay their coupon (Formulas.md 74).
            if (sim.State.Estate.Bonds > 0) sim.Post(LedgerCategory.Investments, BrokerModel.CouponPerDay(sim));
            if (sim.State.Estate.Pieces.Count == 0 && sim.State.Estate.Stock.Count == 0) return;
            sim.Post(LedgerCategory.Carrying, -EstateModel.CarryPerDay(sim));
        }
    }
}
