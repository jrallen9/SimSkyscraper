using System.Globalization;
using System.Text;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Core
{
    /// <summary>
    /// The wording of the owner's estate (Formulas.md 70), kept with the simulation so the headless tests can read what the
    /// windows will say. Nothing in the simulation reads it.
    /// </summary>
    public static class EstateText
    {
        private static readonly string[] Ranks = { "Charter holder", "Collector", "Patron", "Magnate", "Grandee", "Luminary" };
        private static readonly string[] Looks = { "bare", "sparse", "furnished", "rich", "lavish" };

        public static string RankName(int rank) { return Ranks[rank < 0 ? 0 : rank >= Ranks.Length ? Ranks.Length - 1 : rank]; }
        public static string LookName(int look) { return Looks[look < 0 ? 0 : look >= Looks.Length ? Looks.Length - 1 : look]; }
        public static string ClassName(HoldingClass kind) { return kind == HoldingClass.Art ? "Art" : "Luxury goods"; }

        public static string Money(long amount) { return amount.ToString("#,0", CultureInfo.InvariantCulture); }

        /// <summary>The line at the head of the estate window: standing, rank and what the next rank needs.</summary>
        public static string StandingLine(TowerSim sim)
        {
            int standing = sim.Standing, rank = sim.StandingRank, next = sim.NextRankAt;
            var sb = new StringBuilder();
            sb.Append("Standing ").Append(standing).Append(": ").Append(RankName(rank));
            if (next > 0) sb.Append(" (").Append(RankName(rank + 1)).Append(" at ").Append(next).Append(')');
            return sb.ToString();
        }

        /// <summary>Where a held piece is: the room that shows it, or storage and why.</summary>
        public static string Where(TowerSim sim, HoldingDef piece)
        {
            RoomState room = sim.RoomShowing(piece);
            if (room != null) return "On show, floor " + room.Floor;
            return sim.PlacesFor(piece.Class) == 0
                ? "In storage: no room shows " + (piece.Class == HoldingClass.Art ? "art" : "luxury goods") + " yet"
                : "In storage: every place is taken by a finer piece";
        }

        /// <summary>The head of the estate window: net worth, standing, and what keeping the holdings costs.</summary>
        public static string Summary(TowerSim sim)
        {
            var sb = new StringBuilder();
            sb.Append("Net worth ").Append(Money(sim.NetWorth)).Append(' ').Append(Setting.Currency)
              .Append(" (cash less the loan, plus what the holdings would sell for: ").Append(Money(sim.HoldingsSaleValue)).Append(")\n");
            sb.Append(StandingLine(sim)).Append(". Only pieces on show count; cash counts for nothing.\n");
            sb.Append("Insurance and keeping: ").Append(Money(sim.HoldingsCarryPerDay)).Append(" a day");
            int art = sim.PlacesFor(HoldingClass.Art), luxury = sim.PlacesFor(HoldingClass.Luxury);
            if (art + luxury == 0) sb.Append("\nNo room shows anything yet. Research \"The owner's rooms\", then build the residence or a gallery.");
            else sb.Append("\nPlaces on show: ").Append(art).Append(" for art, ").Append(luxury).Append(" for luxury goods");
            return sb.ToString();
        }

        /// <summary>One of the day's lots as the sale room lists it.</summary>
        public static string LotLine(TowerSim sim, HoldingDef lot)
        {
            var sb = new StringBuilder();
            sb.Append(lot.Title).Append("  (").Append(ClassName(lot.Class)).Append(", standing ").Append(lot.Prestige).Append(")\n");
            sb.Append(lot.Summary).Append('\n');
            sb.Append("Asked ").Append(Money(sim.HoldingBuyPrice(lot))).Append(". Would sell back today for ").Append(Money(sim.HoldingSellPrice(lot)))
              .Append(". Keeping it costs ").Append(Money(sim.HoldingCarry(lot))).Append(" a day.");
            string why = WhyNot(sim.Validate(Command.BuyLot(lot.Id)));
            if (why.Length > 0) sb.Append('\n').Append(why).Append('.');
            return sb.ToString();
        }

        /// <summary>A held piece as the estate window lists it: what was paid, what it would fetch, the gain or loss, and where it is.</summary>
        public static string HeldLine(TowerSim sim, HeldPiece held, HoldingDef piece)
        {
            long sells = sim.HoldingSellPrice(piece), gain = sells - held.Paid;
            int days = sim.CurrentDay - held.BoughtDay;
            var sb = new StringBuilder();
            sb.Append(piece.Title).Append("  (").Append(ClassName(piece.Class)).Append(", standing ").Append(piece.Prestige).Append(")\n");
            sb.Append("Paid ").Append(Money(held.Paid)).Append(days <= 0 ? " today" : days == 1 ? " a day ago" : " " + days + " days ago")
              .Append(". Sells for ").Append(Money(sells)).Append(gain >= 0 ? ", a gain of " : ", a loss of ").Append(Money(gain < 0 ? -gain : gain))
              .Append(". Costs ").Append(Money(sim.HoldingCarry(piece))).Append(" a day.\n");
            sb.Append(Where(sim, piece)).Append('.');
            return sb.ToString();
        }

        /// <summary>What the inspector says of an owner's room: what it shows, how full it is, and how it looks for it.</summary>
        public static string RoomLines(TowerSim sim, RoomState room, System.Collections.Generic.List<HoldingDef> scratch)
        {
            var sb = new StringBuilder();
            sb.Append("The owner's own room. It earns nothing; what is on show here gives standing.\n");
            int standing = 0;
            for (int c = 0; c < HoldingClasses.Count; c++)
            {
                var kind = (HoldingClass)c;
                int places = kind == HoldingClass.Art ? room.Def.ArtSlots : room.Def.LuxurySlots;
                if (places <= 0) continue;
                sim.ShownIn(room, kind, scratch);
                sb.Append(ClassName(kind)).Append(": ").Append(scratch.Count).Append(" of ").Append(places).Append(" places filled");
                for (int i = 0; i < scratch.Count; i++)
                {
                    sb.Append(i == 0 ? " (" : ", ").Append(scratch[i].Title);
                    standing += scratch[i].Prestige;
                }
                if (scratch.Count > 0) sb.Append(')');
                sb.Append('\n');
            }
            sb.Append("It looks ").Append(LookName(sim.LookOf(room))).Append(". Standing from this room: ").Append(standing)
              .Append(". Buy and sell pieces in the Estate window.");
            return sb.ToString();
        }

        /// <summary>Why a lot cannot be bought, in a few words; empty when it can.</summary>
        public static string WhyNot(RejectReason reason)
        {
            switch (reason)
            {
                case RejectReason.None: return "";
                case RejectReason.InsufficientFunds: return "Not enough money";
                case RejectReason.Receivership: return "Nothing is bought in receivership";
                case RejectReason.TowerClosed: return "The tower is closed";
                case RejectReason.NotOffered: return "No longer offered";
                case RejectReason.InvalidValue: return "Already yours";
                default: return "Not available";
            }
        }
    }
}
