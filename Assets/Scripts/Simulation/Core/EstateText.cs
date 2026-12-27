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
        private static readonly LocList Ranks = new LocList(
            "estate.charter_holder",
            "estate.collector",
            "estate.patron",
            "estate.magnate",
            "estate.grandee",
            "estate.luminary");
        private static readonly LocList Looks = new LocList("estate.bare", "estate.sparse", "estate.furnished", "estate.rich", "estate.lavish");

        public static string RankName(int rank) { return Ranks[rank < 0 ? 0 : rank >= Ranks.Length ? Ranks.Length - 1 : rank]; }
        public static string LookName(int look) { return Looks[look < 0 ? 0 : look >= Looks.Length ? Looks.Length - 1 : look]; }
        public static string ClassName(HoldingClass kind) { return kind == HoldingClass.Art ? Loc.T("estate.art") : kind == HoldingClass.Luxury ? Loc.T("estate.luxury_goods") : Loc.T("estate.precious_resources"); }

        public static string Money(long amount) { return amount.ToString("#,0", CultureInfo.InvariantCulture); }

        /// <summary>The line at the head of the estate window: standing, rank and what the next rank needs.</summary>
        public static string StandingLine(TowerSim sim)
        {
            int standing = sim.Standing, rank = sim.StandingRank, next = sim.NextRankAt;
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.standing", standing, RankName(rank)));
            if (next > 0) sb.Append(Loc.T("estate.at", RankName(rank + 1), next));
            return sb.ToString();
        }

        /// <summary>Where a held piece is: the room that shows it, or storage and why.</summary>
        public static string Where(TowerSim sim, HoldingDef piece)
        {
            RoomState room = sim.RoomShowing(piece);
            if (room != null) return Loc.T("estate.on_show_floor", room.Floor);
            return sim.PlacesFor(piece.Class) == 0
                ? Loc.T("estate.in_storage_no_room_shows_yet", (piece.Class == HoldingClass.Art ? Loc.T("estate.art_2") : Loc.T("estate.luxury_goods_2")))
                : Loc.T("estate.in_storage_every_place_is_taken");
        }

        /// <summary>The head of the estate window: net worth, standing, and what keeping the holdings costs.</summary>
        public static string Summary(TowerSim sim)
        {
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.net_worth_cash_less_the_loan", Money(sim.NetWorth), Setting.Currency, Money(sim.HoldingsSaleValue)));
            sb.Append(Loc.T("estate.only_pieces_on_show_count_cash", StandingLine(sim)));
            string crown = CrownLine(sim);
            if (crown.Length > 0) sb.Append(' ').Append(crown);
            sb.Append('\n');
            sb.Append(Loc.T("estate.insurance_and_keeping_a_day", Money(sim.HoldingsCarryPerDay)));
            int art = sim.PlacesFor(HoldingClass.Art), luxury = sim.PlacesFor(HoldingClass.Luxury);
            if (art + luxury == 0) sb.Append(Loc.T("estate.no_room_shows_anything_yet_research"));
            else sb.Append(Loc.T("estate.places_on_show_for_art_for", art, luxury));
            return sb.ToString();
        }

        /// <summary>One of the day's lots as the sale room lists it.</summary>
        public static string LotLine(TowerSim sim, HoldingDef lot)
        {
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.standing_2", lot.Title, ClassName(lot.Class), lot.Prestige));
            sb.Append(lot.Summary).Append('\n');
            sb.Append(Loc.T("estate.asked_would_sell_back_today_for", Money(sim.HoldingBuyPrice(lot)), Money(sim.HoldingSellPrice(lot)), Money(sim.HoldingCarry(lot))));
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
            sb.Append(Loc.T("estate.standing_2", piece.Title, ClassName(piece.Class), piece.Prestige));
            sb.Append(Loc.T("estate.paid_sells_for_costs_a_day", Money(held.Paid), days <= 0 ? Loc.T("estate.today") : days == 1 ? Loc.T("estate.a_day_ago") : Loc.T("estate.days_ago", days), Money(sells), gain >= 0 ? Loc.T("estate.a_gain_of") : Loc.T("estate.a_loss_of"), Money(gain < 0 ? -gain : gain), Money(sim.HoldingCarry(piece))));
            sb.Append(Where(sim, piece)).Append('.');
            return sb.ToString();
        }

        /// <summary>What the inspector says of an owner's room: what it shows, how full it is, and how it looks for it.</summary>
        public static string RoomLines(TowerSim sim, RoomState room, System.Collections.Generic.List<HoldingDef> scratch)
        {
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.the_owners_own_room_it_earns"));
            int standing = 0;
            for (int c = 0; c < HoldingClasses.Count; c++)
            {
                var kind = (HoldingClass)c;
                int places = kind == HoldingClass.Art ? room.Def.ArtSlots : room.Def.LuxurySlots;
                if (places <= 0) continue;
                sim.ShownIn(room, kind, scratch);
                sb.Append(Loc.T("estate.of_places_filled", ClassName(kind), scratch.Count, places));
                for (int i = 0; i < scratch.Count; i++)
                {
                    sb.Append(i == 0 ? " (" : ", ").Append(scratch[i].Title);
                    standing += scratch[i].Prestige;
                }
                if (scratch.Count > 0) sb.Append(')');
                sb.Append('\n');
            }
            sb.Append(Loc.T("estate.it_looks_standing_from_this_room", LookName(sim.LookOf(room)), standing));
            return sb.ToString();
        }

        /// <summary>The brokerage part of the estate window: the spread paid today and the Seawall bonds (Formulas.md 74).</summary>
        public static string BrokerSummary(TowerSim sim)
        {
            int brokers = sim.Brokerages;
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.the_dealers_spread_today_is_each", (sim.DealerSpreadNow * 100.0).ToString("0.#", CultureInfo.InvariantCulture)));
            if (brokers == 0)
                sb.Append(Loc.T("estate.a_staffed_brokerage_in_the_tower"));
            else
                sb.Append(Loc.T("estate.through_your_brokerage_the_outside_dealer", (sim.Balance.DealerSpread * 100f).ToString("0.#", CultureInfo.InvariantCulture), sim.LotsOnOffer));
            if (brokers > 0 || sim.Bonds > 0)
            {
                sb.Append(Loc.T("estate.seawall_bonds_held_of_they_trade", Money(sim.Bonds), Money(sim.BondCap), (sim.Balance.BondCoupon * 100f).ToString("0.###", CultureInfo.InvariantCulture), Money(sim.BondCouponPerDay)));
                if (sim.Bonds > sim.BondCap) sb.Append(Loc.T("estate.the_limit_has_fallen_below_what"));
            }
            return sb.ToString();
        }

        /// <summary>Why bonds cannot be bought, in a few words; empty when they can.</summary>
        public static string WhyNotBonds(TowerSim sim, RejectReason reason)
        {
            if (reason == RejectReason.BondLimit) return sim.Brokerages == 0 ? Loc.T("estate.no_staffed_brokerage") : Loc.T("estate.over_the_bond_limit");
            return WhyNot(reason);
        }

        /// <summary>The bank part of the estate window: the credit drawn, the limit and what it costs (Formulas.md 73).</summary>
        public static string BankSummary(TowerSim sim)
        {
            long credit = sim.Credit, limit = sim.CreditLimit;
            int branches = sim.BankBranches;
            var sb = new StringBuilder();
            if (branches == 0 && credit == 0)
                return Loc.T("estate.a_staffed_bank_branch_in_the", Money(CreditPerBranch(sim)));
            sb.Append(Loc.T("estate.credit_drawn_of", Money(credit), Money(limit), branches, branches == 1 ? Loc.T("estate.staffed_branch") : Loc.T("estate.staffed_branches")));
            if (credit > 0) sb.Append(Loc.T("estate.interest_a_day", Money(sim.CreditInterestPerDay)));
            if (credit > limit) sb.Append(Loc.T("estate.the_limit_has_fallen_below_what_2"));
            sb.Append(Loc.T("estate.credit_costs_a_day_a_debt", (sim.Balance.CreditInterestPerDay * 100f).ToString("0.##", CultureInfo.InvariantCulture), (sim.Balance.DebtInterestPerDay * 100f).ToString("0.##", CultureInfo.InvariantCulture), (sim.Balance.LoanInterestPerDay * 100f).ToString("0.##", CultureInfo.InvariantCulture)));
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
            if (reason == RejectReason.CreditLimit) return sim.BankBranches == 0 ? Loc.T("estate.no_staffed_bank_branch") : Loc.T("estate.over_the_credit_limit");
            if (reason == RejectReason.InvalidValue) return borrowing ? Loc.T("estate.not_available") : Loc.T("estate.more_than_is_drawn");
            return WhyNot(reason);
        }

        /// <summary>What the inspector says of a business's working capital, or empty when no branch reaches it.</summary>
        public static string WorkingCapitalLine(TowerSim sim, float cover)
        {
            if (cover <= 0f) return "";
            int slower = (int)System.Math.Round(sim.Balance.WorkingCapitalRelief * cover * 100f);
            return Loc.T("estate.a_bank_branch_in_reach_keeps", (int)System.Math.Round(cover * 100f), slower);
        }

        /// <summary>The head of the vault part of the estate window: room, cover and what the guard costs (Formulas.md 71).</summary>
        public static string VaultSummary(TowerSim sim)
        {
            int capacity = sim.VaultCapacity, held = sim.VaultUnitsHeld;
            var sb = new StringBuilder();
            if (capacity == 0 && held == 0)
                return Loc.T("estate.precious_resources_are_bought_by_the");
            sb.Append(Loc.T("estate.of_units_of_room_filled_worth", held, capacity, Money(sim.PreciousSaleValue), Money(sim.DebtLimitFromHoldings)));
            if (held > 0)
            {
                int cover = (int)System.Math.Round(sim.VaultCover * 100f);
                sb.Append(Loc.T("estate.security_cover_keeping_them_costs_a", cover, Money(sim.PreciousCarryPerDay)));
                if (cover < 100) sb.Append(Loc.T("estate.up_to_twice_as_much_as"));
                sb.Append('.');
                if (held > capacity) sb.Append(Loc.T("estate.units_have_no_vault_to_lie", held - capacity));
            }
            return sb.ToString();
        }

        /// <summary>One precious resource as the estate window lists it: the day's prices by the unit and what is held.</summary>
        public static string PreciousLine(TowerSim sim, HoldingDef kind)
        {
            int units = sim.PreciousUnits(kind.Id);
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.standing_a_unit", kind.Title, kind.Prestige, kind.Summary));
            sb.Append(Loc.T("estate.a_unit_costs_and_sells_for", Money(sim.HoldingBuyPrice(kind)), Money(sim.HoldingSellPrice(kind))));
            if (units > 0)
            {
                long paid = 0;
                for (int i = 0; i < sim.State.Estate.Stock.Count; i++) if (sim.State.Estate.Stock[i].Id == kind.Id) paid = sim.State.Estate.Stock[i].Paid;
                long sells = sim.HoldingSellPrice(kind) * units, gain = sells - paid;
                sb.Append(Loc.T("estate.you_hold_bought_for_they_sell", units, units == 1 ? Loc.T("estate.unit") : Loc.T("estate.units"), Money(paid), Money(sells), gain >= 0 ? Loc.T("estate.a_gain_of") : Loc.T("estate.a_loss_of"), Money(gain < 0 ? -gain : gain)));
            }
            return sb.ToString();
        }

        /// <summary>Why units cannot be bought, in a few words; empty when they can.</summary>
        public static string WhyNotPrecious(TowerSim sim, RejectReason reason)
        {
            if (reason == RejectReason.VaultFull) return sim.VaultCapacity == 0 ? Loc.T("estate.build_a_vault_first") : Loc.T("estate.the_vaults_are_full");
            return WhyNot(reason);
        }

        /// <summary>What the inspector says of a vault.</summary>
        public static string VaultRoomLines(TowerSim sim, RoomState room)
        {
            int units = sim.VaultUnitsIn(room);
            int cover = (int)System.Math.Round((room.Reachable ? System.Math.Max(0f, System.Math.Min(1f, room.Coverage[(int)ServiceKind.Security])) : 0f) * 100f);
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.the_owners_vault_it_earns_nothing"));
            sb.Append(Loc.T("estate.holds_of_units_security_cover", units, room.Def.VaultUnits, cover));
            if (cover < 100) sb.Append(units > 0 ? Loc.T("estate.what_lies_here_costs_more_to") : Loc.T("estate.build_a_security_post_within_reach"));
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
                return Loc.T("estate.racks_of_compute_stand_in_a");
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.of_places_filled_a_new_rack", racks, capacity, Money(b.RackPrice)));
            if (racks == 0)
            {
                sb.Append(Loc.T("estate.the_towers_software_laboratory_and_finance", Racks(sim.ComputeDemand), Money(b.ComputeInsidePrice), Money(b.ComputeOutsidePrice)));
                return sb.ToString();
            }
            float output = sim.ComputeOutputNow, demand = sim.ComputeDemand, inside = System.Math.Min(output, demand);
            int health = (int)System.Math.Round(sim.RackHealth * 100f);
            sb.Append(Loc.T("estate.health_racks_lose_of_their_output", health, (b.RackAgeingPerDay * 100f).ToString("0.#", CultureInfo.InvariantCulture), Money(sim.RackSellPrice(racks))));
            sb.Append(Loc.T("estate.making_racks_worth_your_software_laboratory", Racks(output), Racks(inside), Racks(demand), Money(b.ComputeInsidePrice), Racks(output - inside), Money(sim.ComputeIncomeNow)));
            int gain = (int)System.Math.Round(b.ComputeResearchGain * (demand > 0f ? System.Math.Min(1f, inside / demand) : 0f) * 100f);
            sb.Append(Loc.T("estate.laboratories_research_faster_for_it_up", gain, (int)System.Math.Round(b.ComputeResearchGain * 100f), sim.RackStanding));
            sb.Append('\n').Append(TrainingLine(sim));
            if (output < racks * sim.RackHealth * sim.ComputeEfficiency - 0.05f) sb.Append(Loc.T("estate.some_racks_are_not_running_at"));
            if (racks > capacity) sb.Append(Loc.T("estate.racks_have_no_hall_to_stand", racks - capacity));
            return sb.ToString();
        }

        /// <summary>Training runs as the estate window puts them (Formulas.md 79).</summary>
        public static string TrainingLine(TowerSim sim)
        {
            int runs = sim.TrainingRuns;
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.training_runs_done_every_rack_makes", runs, (int)System.Math.Round((sim.ComputeEfficiency - 1f) * 100f), sim.TrainingCost.ToString("0", CultureInfo.InvariantCulture), System.Math.Floor(sim.State.Research.Points).ToString("0", CultureInfo.InvariantCulture), (int)System.Math.Round(sim.Balance.TrainGain * 100f)));
            return sb.ToString();
        }

        /// <summary>What the roof wears for the owner's standing, in a few words; empty below the third rank.</summary>
        public static string CrownLine(TowerSim sim)
        {
            switch (sim.CrownRank)
            {
                case 1: return Loc.T("estate.the_roof_wears_a_plain_crown");
                case 2: return Loc.T("estate.the_roof_wears_a_lit_crown");
                case 3: return Loc.T("estate.the_roof_wears_the_great_crown");
                default: return "";
            }
        }

        /// <summary>Why racks cannot be bought, in a few words; empty when they can.</summary>
        public static string WhyNotRacks(TowerSim sim, RejectReason reason)
        {
            if (reason == RejectReason.NoRackSpace) return sim.RackCapacity == 0 ? Loc.T("estate.build_a_data_hall_first") : Loc.T("estate.the_data_halls_are_full");
            return WhyNot(reason);
        }

        /// <summary>What the inspector says of a data hall.</summary>
        public static string HallRoomLines(TowerSim sim, RoomState room)
        {
            int racks = sim.RacksIn(room);
            int met = (int)System.Math.Round(sim.State.Economy.Utilities.RatioFor(room.Def, room.Floor, sim.Balance) * 100f);
            var sb = new StringBuilder();
            sb.Append(Loc.T("estate.the_owners_data_hall_it_holds"));
            sb.Append(Loc.T("estate.holds_of_racks_power_and_water", racks, room.Def.RackSlots, met));
            if (met < 100) sb.Append(racks > 0 ? Loc.T("estate.so_its_racks_make_that_much") : Loc.T("estate.build_power_and_water_plants_within"));
            sb.Append('.');
            if (room.Fault > 0f) sb.Append(Loc.T("estate.it_is_out_of_order_and"));
            return sb.ToString();
        }

        /// <summary>The line above the made-to-order pieces in the estate window (Formulas.md 77).</summary>
        public static string CommissionSummary(TowerSim sim)
        {
            return Loc.T("estate.your_own_tenants_make_these_to", sim.Balance.CommissionMinStaff.ToString("0", CultureInfo.InvariantCulture));
        }

        /// <summary>A made-to-order piece as the estate window lists it: what it costs here, or how far along it is, or that it is held.</summary>
        public static string CommissionLine(TowerSim sim, HoldingDef piece)
        {
            var sb = new StringBuilder();
            string sector = FundText.SectorTitle(piece.MadeBy);
            sb.Append(Loc.T("estate.standing_made_by", piece.Title, ClassName(piece.Class), piece.Prestige, sector));
            sb.Append(piece.Summary).Append('\n');
            List<OpenOrder> orders = sim.State.Estate.Orders;
            OpenOrder order = null;
            for (int i = 0; i < orders.Count; i++) if (orders[i].Id == piece.Id) order = orders[i];
            float staff = sim.SectorStaffAtWork(piece.MadeBy), need = sim.Balance.CommissionMinStaff;
            if (order != null)
            {
                sb.Append(Loc.T("estate.on_order_of_work_left_of", order.DaysLeft, order.DaysLeft == 1 ? Loc.T("estate.day") : Loc.T("estate.days"), piece.MakeDays));
                if (sim.CommissionAtWork(order)) sb.Append(Loc.T("estate.being_made_now"));
                else if (staff < need) sb.Append(Loc.T("estate.waiting_has_staff_at_work_and", sector, staff.ToString("0", CultureInfo.InvariantCulture), need.ToString("0", CultureInfo.InvariantCulture)));
                else sb.Append(Loc.T("estate.waiting_its_turn_behind_another_piece"));
                sb.Append(Loc.T("estate.calling_it_off_returns_of_the", Money(order.Paid - order.Credited), Money(order.Paid)));
                return sb.ToString();
            }
            if (sim.State.Estate.Pieces.Exists(p => p.Id == piece.Id)) { sb.Append(Loc.T("estate.yours_it_is_listed_with_your")); return sb.ToString(); }
            sb.Append(Loc.T("estate.made_here_for_in_days_of", Money(sim.CommissionCost(piece)), piece.MakeDays, Money(sim.HoldingSellPrice(piece)), Money(sim.HoldingCarry(piece))));
            RejectReason reason = sim.Validate(Command.Commission(piece.Id));
            if (reason == RejectReason.NotOffered)
                sb.Append(Loc.T("estate.has_staff_at_work_and_needs", sector, staff.ToString("0", CultureInfo.InvariantCulture), need.ToString("0", CultureInfo.InvariantCulture)));
            else if (reason != RejectReason.None) sb.Append('\n').Append(WhyNot(reason)).Append('.');
            return sb.ToString();
        }

        /// <summary>Why a lot cannot be bought, in a few words; empty when it can.</summary>
        public static string WhyNot(RejectReason reason)
        {
            switch (reason)
            {
                case RejectReason.None: return "";
                case RejectReason.InsufficientFunds: return Loc.T("estate.not_enough_money");
                case RejectReason.Receivership: return Loc.T("estate.nothing_is_bought_in_receivership");
                case RejectReason.TowerClosed: return Loc.T("estate.the_tower_is_closed");
                case RejectReason.NotOffered: return Loc.T("estate.no_longer_offered");
                case RejectReason.InvalidValue: return Loc.T("estate.already_yours");
                case RejectReason.VaultFull: return Loc.T("estate.no_room_in_a_vault");
                case RejectReason.CreditLimit: return Loc.T("estate.over_the_credit_limit");
                case RejectReason.BondLimit: return Loc.T("estate.over_the_bond_limit");
                case RejectReason.NoRackSpace: return Loc.T("estate.no_place_in_a_data_hall");
                case RejectReason.NotEnoughResearch: return Loc.T("estate.not_enough_research_points");
                default: return Loc.T("estate.not_available");
            }
        }
    }
}
