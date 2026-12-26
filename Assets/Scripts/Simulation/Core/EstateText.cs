using System.Collections.Generic;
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
        public static string ClassName(HoldingClass kind) { return kind == HoldingClass.Art ? "Art" : kind == HoldingClass.Luxury ? "Luxury goods" : "Precious resources"; }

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
            sb.Append(StandingLine(sim)).Append(". Only pieces on show count; cash counts for nothing.");
            string crown = CrownLine(sim);
            if (crown.Length > 0) sb.Append(' ').Append(crown);
            sb.Append('\n');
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

        /// <summary>The brokerage part of the estate window: the spread paid today and the Seawall bonds (Formulas.md 74).</summary>
        public static string BrokerSummary(TowerSim sim)
        {
            int brokers = sim.Brokerages;
            var sb = new StringBuilder();
            sb.Append("The dealer's spread today is ").Append((sim.DealerSpreadNow * 100.0).ToString("0.#", CultureInfo.InvariantCulture)).Append("% each way");
            if (brokers == 0)
                sb.Append(". A staffed brokerage in the tower narrows it, adds lots to the day's sale and places Seawall bonds. Research \"Brokerages\", build one and let it.");
            else
                sb.Append(", through your brokerage; the outside dealer takes ").Append((sim.Balance.DealerSpread * 100f).ToString("0.#", CultureInfo.InvariantCulture)).Append("%. ")
                  .Append(sim.LotsOnOffer).Append(" lots come up each day.");
            if (brokers > 0 || sim.Bonds > 0)
            {
                sb.Append("\nSeawall bonds held ").Append(Money(sim.Bonds)).Append(" of ").Append(Money(sim.BondCap)).Append(". They trade at face value, pay ")
                  .Append((sim.Balance.BondCoupon * 100f).ToString("0.###", CultureInfo.InvariantCulture)).Append("% a day (").Append(Money(sim.BondCouponPerDay))
                  .Append(" a day now), cost nothing to keep and give no standing.");
                if (sim.Bonds > sim.BondCap) sb.Append(" The limit has fallen below what is held: the bonds are kept, but no more can be bought.");
            }
            return sb.ToString();
        }

        /// <summary>Why bonds cannot be bought, in a few words; empty when they can.</summary>
        public static string WhyNotBonds(TowerSim sim, RejectReason reason)
        {
            if (reason == RejectReason.BondLimit) return sim.Brokerages == 0 ? "No staffed brokerage" : "Over the bond limit";
            return WhyNot(reason);
        }

        /// <summary>The bank part of the estate window: the credit drawn, the limit and what it costs (Formulas.md 73).</summary>
        public static string BankSummary(TowerSim sim)
        {
            long credit = sim.Credit, limit = sim.CreditLimit;
            int branches = sim.BankBranches;
            var sb = new StringBuilder();
            if (branches == 0 && credit == 0)
                return "A staffed bank branch in the tower opens a credit line of " + Money(CreditPerBranch(sim)) + ", at half the cost of running a debt. Research \"Bank branches\", build one and let it.";
            sb.Append("Credit drawn ").Append(Money(credit)).Append(" of ").Append(Money(limit)).Append(" (").Append(branches).Append(branches == 1 ? " staffed branch" : " staffed branches").Append(").");
            if (credit > 0) sb.Append(" Interest ").Append(Money(sim.CreditInterestPerDay)).Append(" a day.");
            if (credit > limit) sb.Append("\nThe limit has fallen below what is drawn. Nothing is called in, but no more can be drawn until it is repaid or a branch is staffed again.");
            sb.Append("\nCredit costs ").Append((sim.Balance.CreditInterestPerDay * 100f).ToString("0.##", CultureInfo.InvariantCulture)).Append("% a day; a debt costs ")
              .Append((sim.Balance.DebtInterestPerDay * 100f).ToString("0.##", CultureInfo.InvariantCulture)).Append("% and the lender's loan ").Append((sim.Balance.LoanInterestPerDay * 100f).ToString("0.##", CultureInfo.InvariantCulture)).Append("%.");
            return sb.ToString();
        }

        private static long CreditPerBranch(TowerSim sim)
        {
            foreach (RoomDef def in sim.Blueprints.Rooms) if (def.CreditLine > 0) return def.CreditLine;
            return 0;
        }

        /// <summary>Why credit cannot be drawn or repaid, in a few words; empty when it can.</summary>
        public static string WhyNotCredit(TowerSim sim, RejectReason reason, bool borrowing)
        {
            if (reason == RejectReason.None) return "";
            if (reason == RejectReason.CreditLimit) return sim.BankBranches == 0 ? "No staffed bank branch" : "Over the credit limit";
            if (reason == RejectReason.InvalidValue) return borrowing ? "Not available" : "More than is drawn";
            return WhyNot(reason);
        }

        /// <summary>What the inspector says of a business's working capital, or empty when no branch reaches it.</summary>
        public static string WorkingCapitalLine(TowerSim sim, float cover)
        {
            if (cover <= 0f) return "";
            int slower = (int)System.Math.Round(sim.Balance.WorkingCapitalRelief * cover * 100f);
            return "a bank branch in reach keeps it in working capital (" + (int)System.Math.Round(cover * 100f) + "% covered): in a slump it lets staff go " + slower + "% more slowly";
        }

        /// <summary>The head of the vault part of the estate window: room, cover and what the guard costs (Formulas.md 71).</summary>
        public static string VaultSummary(TowerSim sim)
        {
            int capacity = sim.VaultCapacity, held = sim.VaultUnitsHeld;
            var sb = new StringBuilder();
            if (capacity == 0 && held == 0)
                return "Precious resources are bought by the unit and kept in a vault below ground. Research \"The vault\" and build one to buy any.";
            sb.Append(held).Append(" of ").Append(capacity).Append(" units of room filled. Worth ").Append(Money(sim.PreciousSaleValue))
              .Append(" if sold; half of what all your holdings would sell for stands behind the tower's debt (").Append(Money(sim.DebtLimitFromHoldings)).Append(").");
            if (held > 0)
            {
                int cover = (int)System.Math.Round(sim.VaultCover * 100f);
                sb.Append("\nSecurity cover ").Append(cover).Append("%. Keeping them costs ").Append(Money(sim.PreciousCarryPerDay)).Append(" a day");
                if (cover < 100) sb.Append(", up to twice as much as under full cover. Put a security post within reach of every vault");
                sb.Append('.');
                if (held > capacity) sb.Append("\n").Append(held - capacity).Append(" units have no vault to lie in: they are unguarded and give no standing.");
            }
            return sb.ToString();
        }

        /// <summary>One precious resource as the estate window lists it: the day's prices by the unit and what is held.</summary>
        public static string PreciousLine(TowerSim sim, HoldingDef kind)
        {
            int units = sim.PreciousUnits(kind.Id);
            var sb = new StringBuilder();
            sb.Append(kind.Title).Append("  (standing ").Append(kind.Prestige).Append(" a unit)\n").Append(kind.Summary).Append('\n');
            sb.Append("A unit costs ").Append(Money(sim.HoldingBuyPrice(kind))).Append(" and sells for ").Append(Money(sim.HoldingSellPrice(kind))).Append(" today.");
            if (units > 0)
            {
                long paid = 0;
                for (int i = 0; i < sim.State.Estate.Stock.Count; i++) if (sim.State.Estate.Stock[i].Id == kind.Id) paid = sim.State.Estate.Stock[i].Paid;
                long sells = sim.HoldingSellPrice(kind) * units, gain = sells - paid;
                sb.Append("\nYou hold ").Append(units).Append(units == 1 ? " unit" : " units").Append(", bought for ").Append(Money(paid)).Append(". They sell for ")
                  .Append(Money(sells)).Append(gain >= 0 ? ", a gain of " : ", a loss of ").Append(Money(gain < 0 ? -gain : gain)).Append('.');
            }
            return sb.ToString();
        }

        /// <summary>Why units cannot be bought, in a few words; empty when they can.</summary>
        public static string WhyNotPrecious(TowerSim sim, RejectReason reason)
        {
            if (reason == RejectReason.VaultFull) return sim.VaultCapacity == 0 ? "Build a vault first" : "The vaults are full";
            return WhyNot(reason);
        }

        /// <summary>What the inspector says of a vault.</summary>
        public static string VaultRoomLines(TowerSim sim, RoomState room)
        {
            int units = sim.VaultUnitsIn(room);
            int cover = (int)System.Math.Round((room.Reachable ? System.Math.Max(0f, System.Math.Min(1f, room.Coverage[(int)ServiceKind.Security])) : 0f) * 100f);
            var sb = new StringBuilder();
            sb.Append("The owner's vault. It earns nothing; it keeps precious resources bought in the Estate window.\n");
            sb.Append("Holds ").Append(units).Append(" of ").Append(room.Def.VaultUnits).Append(" units. Security cover ").Append(cover).Append('%');
            if (cover < 100) sb.Append(units > 0 ? ": what lies here costs more to keep. Build a security post within reach" : ". Build a security post within reach before you fill it");
            sb.Append('.');
            return sb.ToString();
        }

        private static string Racks(float racks) { return racks.ToString("0.#", CultureInfo.InvariantCulture); }

        /// <summary>The compute part of the estate window (Formulas.md 78): racks, what they make, who uses it and what it pays.</summary>
        public static string ComputeSummary(TowerSim sim)
        {
            BalanceDef b = sim.Balance;
            int capacity = sim.RackCapacity, racks = sim.Racks;
            if (capacity == 0 && racks == 0)
                return "Racks of compute stand in a data hall. Research \"The data hall\" and build one to buy any. It draws a great deal of power and water.";
            var sb = new StringBuilder();
            sb.Append(racks).Append(" of ").Append(capacity).Append(" places filled. A new rack costs ").Append(Money(b.RackPrice)).Append(".");
            if (racks == 0)
            {
                sb.Append(" The tower's software, laboratory and finance staff would use ").Append(Racks(sim.ComputeDemand)).Append(" racks' worth at ")
                  .Append(Money(b.ComputeInsidePrice)).Append(" a rack a day; the rest sells outside for about ").Append(Money(b.ComputeOutsidePrice)).Append('.');
                return sb.ToString();
            }
            float output = sim.ComputeOutputNow, demand = sim.ComputeDemand, inside = System.Math.Min(output, demand);
            int health = (int)System.Math.Round(sim.RackHealth * 100f);
            sb.Append(" Health ").Append(health).Append("%: racks lose ").Append((b.RackAgeingPerDay * 100f).ToString("0.#", CultureInfo.InvariantCulture))
              .Append("% of their output and resale value every day. All of them would sell for ").Append(Money(sim.RackSellPrice(racks))).Append(".\n");
            sb.Append("Making ").Append(Racks(output)).Append(" racks' worth. Your software, laboratory and finance staff use ").Append(Racks(inside)).Append(" of the ")
              .Append(Racks(demand)).Append(" they want, at ").Append(Money(b.ComputeInsidePrice)).Append(" a rack a day; ").Append(Racks(output - inside))
              .Append(" sells outside for much less. Income today about ").Append(Money(sim.ComputeIncomeNow)).Append(".\n");
            int gain = (int)System.Math.Round(b.ComputeResearchGain * (demand > 0f ? System.Math.Min(1f, inside / demand) : 0f) * 100f);
            sb.Append("Laboratories research ").Append(gain).Append("% faster for it (up to ").Append((int)System.Math.Round(b.ComputeResearchGain * 100f)).Append("% when all the demand is covered). Standing from racks: ")
              .Append(sim.RackStanding).Append('.');
            sb.Append('\n').Append(TrainingLine(sim));
            if (output < racks * sim.RackHealth * sim.ComputeEfficiency - 0.05f) sb.Append("\nSome racks are not running at full: a hall is short of power or water, out of order or cannot be reached.");
            if (racks > capacity) sb.Append("\n").Append(racks - capacity).Append(" racks have no hall to stand in and make nothing.");
            return sb.ToString();
        }

        /// <summary>Training runs as the estate window puts them (Formulas.md 79).</summary>
        public static string TrainingLine(TowerSim sim)
        {
            int runs = sim.TrainingRuns;
            var sb = new StringBuilder();
            sb.Append("Training runs done: ").Append(runs).Append(". Every rack makes ").Append((int)System.Math.Round((sim.ComputeEfficiency - 1f) * 100f)).Append("% more for them. The next costs ")
              .Append(sim.TrainingCost.ToString("0", CultureInfo.InvariantCulture)).Append(" research points (you have ").Append(System.Math.Floor(sim.State.Research.Points).ToString("0", CultureInfo.InvariantCulture))
              .Append(") and adds ").Append((int)System.Math.Round(sim.Balance.TrainGain * 100f)).Append("%, for good.");
            return sb.ToString();
        }

        /// <summary>What the roof wears for the owner's standing, in a few words; empty below the third rank.</summary>
        public static string CrownLine(TowerSim sim)
        {
            switch (sim.CrownRank)
            {
                case 1: return "The roof wears a plain crown.";
                case 2: return "The roof wears a lit crown.";
                case 3: return "The roof wears the great crown.";
                default: return "";
            }
        }

        /// <summary>Why racks cannot be bought, in a few words; empty when they can.</summary>
        public static string WhyNotRacks(TowerSim sim, RejectReason reason)
        {
            if (reason == RejectReason.NoRackSpace) return sim.RackCapacity == 0 ? "Build a data hall first" : "The data halls are full";
            return WhyNot(reason);
        }

        /// <summary>What the inspector says of a data hall.</summary>
        public static string HallRoomLines(TowerSim sim, RoomState room)
        {
            int racks = sim.RacksIn(room);
            int met = (int)System.Math.Round(sim.State.Economy.Utilities.RatioFor(room.Def, room.Floor, sim.Balance) * 100f);
            var sb = new StringBuilder();
            sb.Append("The owner's data hall. It holds racks of compute bought in the Estate window.\n");
            sb.Append("Holds ").Append(racks).Append(" of ").Append(room.Def.RackSlots).Append(" racks. Power and water reaching it: ").Append(met).Append('%');
            if (met < 100) sb.Append(racks > 0 ? ", so its racks make that much less. Build power and water plants within reach of this floor" : ". Build power and water plants within reach of this floor before you fill it");
            sb.Append('.');
            if (room.Fault > 0f) sb.Append(" It is out of order and makes nothing until it is repaired.");
            return sb.ToString();
        }

        /// <summary>The line above the made-to-order pieces in the estate window (Formulas.md 77).</summary>
        public static string CommissionSummary(TowerSim sim)
        {
            return "Your own tenants make these to order. The price is paid when you order and passed to the sector's businesses a day's share at a time, so part of it comes back as levy and dividend. "
                + "A sector needs " + sim.Balance.CommissionMinStaff.ToString("0", CultureInfo.InvariantCulture) + " staff at work and makes one piece at a time. The dealer never has them.";
        }

        /// <summary>A made-to-order piece as the estate window lists it: what it costs here, or how far along it is, or that it is held.</summary>
        public static string CommissionLine(TowerSim sim, HoldingDef piece)
        {
            var sb = new StringBuilder();
            string sector = FundText.SectorTitle(piece.MadeBy);
            sb.Append(piece.Title).Append("  (").Append(ClassName(piece.Class)).Append(", standing ").Append(piece.Prestige).Append(", made by ").Append(sector).Append(")\n");
            sb.Append(piece.Summary).Append('\n');
            List<OpenOrder> orders = sim.State.Estate.Orders;
            OpenOrder order = null;
            for (int i = 0; i < orders.Count; i++) if (orders[i].Id == piece.Id) order = orders[i];
            float staff = sim.SectorStaffAtWork(piece.MadeBy), need = sim.Balance.CommissionMinStaff;
            if (order != null)
            {
                sb.Append("On order: ").Append(order.DaysLeft).Append(order.DaysLeft == 1 ? " day" : " days").Append(" of work left of ").Append(piece.MakeDays).Append(". ");
                if (sim.CommissionAtWork(order)) sb.Append("Being made now.");
                else if (staff < need) sb.Append("Waiting: ").Append(sector).Append(" has ").Append(staff.ToString("0", CultureInfo.InvariantCulture)).Append(" staff at work and needs ").Append(need.ToString("0", CultureInfo.InvariantCulture)).Append('.');
                else sb.Append("Waiting its turn behind another piece from the same sector.");
                sb.Append(" Calling it off returns ").Append(Money(order.Paid - order.Credited)).Append(" of the ").Append(Money(order.Paid)).Append(" paid.");
                return sb.ToString();
            }
            if (sim.State.Estate.Pieces.Exists(p => p.Id == piece.Id)) { sb.Append("Yours. It is listed with your holdings."); return sb.ToString(); }
            sb.Append("Made here for ").Append(Money(sim.CommissionCost(piece))).Append(" in ").Append(piece.MakeDays).Append(" days of work. Would sell today for ")
              .Append(Money(sim.HoldingSellPrice(piece))).Append(". Keeping it costs ").Append(Money(sim.HoldingCarry(piece))).Append(" a day.");
            RejectReason reason = sim.Validate(Command.Commission(piece.Id));
            if (reason == RejectReason.NotOffered)
                sb.Append('\n').Append(sector).Append(" has ").Append(staff.ToString("0", CultureInfo.InvariantCulture)).Append(" staff at work and needs ").Append(need.ToString("0", CultureInfo.InvariantCulture)).Append(" to take the order.");
            else if (reason != RejectReason.None) sb.Append('\n').Append(WhyNot(reason)).Append('.');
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
                case RejectReason.VaultFull: return "No room in a vault";
                case RejectReason.CreditLimit: return "Over the credit limit";
                case RejectReason.BondLimit: return "Over the bond limit";
                case RejectReason.NoRackSpace: return "No place in a data hall";
                case RejectReason.NotEnoughResearch: return "Not enough research points";
                default: return "Not available";
            }
        }
    }
}
