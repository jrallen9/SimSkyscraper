using System;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Population;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The demand breakdown: click "Demand ..." in the top bar and see, for homes, shops and
    /// offices, each term of Formulas.md section 8 with its value and a plain-words reason, and the
    /// demand that results. It only reads <c>sim.State.Demand</c>.
    /// </summary>
    public sealed partial class Hud
    {
        private VisualElement _demandPanel;
        private readonly StatGrid[] _demandGrid = new StatGrid[3];
        private StatGrid _outsideGrid, _labourGrid, _utilityGrid;
        private static readonly LocList DemandCategoryNames = new LocList("demand.homes", "demand.shops", "demand.offices");
        // What a positive and a negative balance term means, by category: homes, shops, offices.
        private static readonly LocList BalanceName = new LocList(
            "demand.open_jobs_against_jobless_residents",
            "demand.spending_against_shop_space",
            "demand.workers_available_against_vacant_jobs");
        private static readonly LocList BalanceUp = new LocList(
            "demand.there_are_open_jobs_in_the",
            "demand.people_want_to_spend_more_than",
            "demand.there_are_people_outside_or_without");
        private static readonly LocList BalanceDown = new LocList(
            "demand.more_residents_are_without_work_than",
            "demand.the_shops_can_take_more_than",
            "demand.jobs_go_unfilled_because_the_entrance");
        private static readonly LocList SatisfactionName = new LocList("demand.tenants_mood", "demand.shop_tenants_mood", "demand.office_tenants_mood");

        private void BuildDemandPanel(VisualElement root)
        {
            _demandPanel = new VisualElement();
            _demandPanel.style.position = Position.Absolute;
            _demandPanel.style.top = 56;
            _demandPanel.style.left = 250;
            _demandPanel.style.width = 520;
            _demandPanel.style.backgroundColor = Window;
            _demandPanel.style.paddingLeft = _demandPanel.style.paddingRight = 12;
            _demandPanel.style.paddingTop = _demandPanel.style.paddingBottom = 8;
            _demandPanel.style.display = DisplayStyle.None;
            root.Add(_demandPanel);

            var title = new VisualElement();
            title.style.flexDirection = FlexDirection.Row;
            title.style.justifyContent = Justify.SpaceBetween;
            title.style.alignItems = Align.Center;
            Label heading = Text(title, Loc.T("demand.why_demand_is_what_it_is"));
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            NewButton(title, Loc.T("demand.close"), () => ToggleDemand());
            _demandPanel.Add(title);

            Label intro = Text(_demandPanel, Loc.T("demand.above_zero_vacant_rooms_of_that"));
            intro.style.fontSize = 11;
            intro.style.whiteSpace = WhiteSpace.Normal;
            // One grid per block: the outside economy, jobs and workers, then homes, shops and offices.
            var scroll = new ScrollView();
            scroll.style.maxHeight = 640;
            scroll.style.marginTop = 4;
            _demandPanel.Add(scroll);
            _outsideGrid = new StatGrid(scroll, 4);
            _labourGrid = new StatGrid(scroll, 4);
            _utilityGrid = new StatGrid(scroll, 4);
            for (int c = 0; c < 3; c++) _demandGrid[c] = new StatGrid(scroll, 4);
        }

        private void ToggleDemand()
        {
            bool show = _demandPanel.style.display == DisplayStyle.None;
            _demandPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show && Runner.Sim != null) RefreshDemand(Runner.Sim);
        }

        private bool DemandPanelOpen { get { return _demandPanel != null && _demandPanel.style.display != DisplayStyle.None; } }

        private void RefreshDemand(TowerSim sim)
        {
            DemandState demand = sim.State.Demand;
            float[] now = { demand.Residential, demand.Commercial, demand.Workplace };
            RefreshOutside(sim.State.Economy.Outside);
            RefreshLabour(demand.Labour, demand.Skills);
            RefreshUtilities(sim);
            for (int c = 0; c < 3; c++)
            {
                DemandTerms t = demand.Terms[c];
                StatGrid g = _demandGrid[c];
                g.Begin();
                g.Heading(Signed(now[c]), now[c], Loc.T("demand.demand", DemandCategoryNames[c]));
                // Terms are all zero until a day has ended (or after a load); a worked-out set always has a small outside pull.
                if (t.OutsidePull == 0f && t.Raw == 0f && t.Balance == 0f && t.Satisfaction == 0f && t.RentPressure == 0f)
                {
                    g.Note(Loc.T("demand.available_after_the_next_day_ends"));
                    g.End();
                    continue;
                }
                TermRow(g, BalanceName[c], t.Balance, BalanceUp[c], BalanceDown[c], Loc.T("demand.no_pull_either_way"));
                if (c == 1) AddShopKindRows(g, demand.Shops);
                TermRow(g, SatisfactionName[c], t.Satisfaction, Loc.T("demand.tenants_here_are_more_content_than"),
                        Loc.T("demand.tenants_here_are_unhappy_which_puts"), Loc.T("demand.no_rooms_of_this_kind_yet"));
                TermRow(g, Loc.T("demand.rent"), t.RentPressure, "", Loc.T("demand.rent_is_set_above_what_tenants"), Loc.T("demand.rent_is_within_what_tenants_accept"));
                if (c == 2) TermRow(g, Loc.T("demand.office_profit"), t.Profit, Loc.T("demand.offices_here_keep_a_healthy_margin"), Loc.T("demand.offices_here_keep_too_little_after"), Loc.T("demand.offices_are_at_the_neutral_margin"));
                if (c == 1) TermRow(g, Loc.T("demand.levy_on_sales"), t.Levy, "", Loc.T("demand.the_levy_on_sales_is_high"), Loc.T("demand.the_levy_on_sales_is_low"));
                TermRow(g, Loc.T("demand.pull_from_outside"), t.OutsidePull, Loc.T("demand.a_small_steady_draw_from_outside"), "", Loc.T("demand.none"));
                g.Stat(Signed(t.Raw), t.Raw, Loc.T("demand.total"), Loc.T("demand.demand_heads_toward", Signed((float)Math.Tanh(t.Raw))));
                AppendTierRows(g, sim, c);
                g.End();
            }
            // One figure column down the whole window, so every block's names line up.
            StatGrid.ShareFigureColumn(_outsideGrid, _labourGrid, _utilityGrid, _demandGrid[0], _demandGrid[1], _demandGrid[2]);
        }

        private static readonly LocList ShopKindName = new LocList("", "demand.meals", "demand.everyday_goods", "demand.leisure", "demand.health");

        /// <summary>Shop kinds (Formulas.md 32): what people want to spend on each, what the shops can take, and what leaves the tower. Red where money leaves.</summary>
        private static void AddShopKindRows(StatGrid g, ShopKindDay[] kinds)
        {
            for (int k = 1; k < kinds.Length && k < ShopKindName.Length; k++)
            {
                ShopKindDay d = kinds[k];
                string wanted = Loc.T("demand.people_want_to_spend_a_day", d.Wanted.ToString("N0"));
                if (d.Shops == 0) g.Stat(d.Wanted.ToString("N0"), -1f, ShopKindName[k], Loc.T("demand.and_the_tower_has_no_such", wanted));
                else if (d.Leakage > 0f) g.Stat(d.Wanted.ToString("N0"), -1f, ShopKindName[k], Loc.T("demand.and_is_spent_outside", wanted, d.Shops, (d.Shops == 1 ? Loc.T("demand.shop_takes") : Loc.T("demand.shops_take")), d.Capacity.ToString("N0"), d.Leakage.ToString("N0")));
                else g.Fact(d.Wanted.ToString("N0"), ShopKindName[k], Loc.T("demand.so_there_are_more_shops_than", wanted, d.Shops, (d.Shops == 1 ? Loc.T("demand.shop_can_take") : Loc.T("demand.shops_can_take")), d.Capacity.ToString("N0")));
            }
        }

        private static void TermRow(StatGrid g, string name, float value, string up, string down, string zero)
        {
            g.Stat(Signed(value), value, name, value > GridEpsilon ? up : value < -GridEpsilon ? down : zero);
        }

        /// <summary>Jobs and workers (Formulas.md 28): who fills the tower's jobs, who works outside, and what limits each flow.</summary>
        private void RefreshLabour(LabourMarket m, SkillMarket[] skills)
        {
            StatGrid g = _labourGrid;
            g.Begin();
            g.Heading("", 0f, Loc.T("demand.jobs_and_workers"));
            if (m.Jobs == 0f && m.ResidentWorkers == 0f && m.OutsideSupply == 0f)
            {
                g.Note(Loc.T("demand.available_after_the_next_day_ends"));
                g.End();
                return;
            }
            g.Fact(Whole(m.Jobs), Loc.T("demand.jobs_in_the_tower"), Loc.T("demand.residents_fill_workers_from_outside_fill", Whole(m.FilledByResidents), Whole(m.FilledByOutside)));
            g.Stat(Whole(m.Vacant), -m.Vacant, Loc.T("demand.vacant_jobs"), Loc.T("demand.nobody_is_working_them_yet"));
            g.Fact(Whole(m.ResidentWorkers), Loc.T("demand.residents_who_work"), Loc.T("demand.in_the_tower_outside_without_a", Whole(m.FilledByResidents), Whole(m.WorkOutside), Whole(m.Unemployed)));
            bool doorLimits = m.CommuteCapacity < m.OutsideSupply;
            g.Fact(Whole(m.SpareInbound), Loc.T("demand.outside_workers_who_could_still_come"),
                   Loc.T("demand.limit", (doorLimits ? Loc.T("demand.what_the_entrances_can_carry_in", Whole(m.CommuteCapacity)) : Loc.T("demand.the_people_available_outside", Whole(m.OutsideSupply)))));
            g.Fact(Whole(m.OutsideJobs), Loc.T("demand.outside_jobs_open_to_residents"), Loc.T("demand.the_entrances_carry_a_day_out", Whole(m.CommuteCapacity)));
            // Worker types (Formulas.md 50): for each kind of skilled job, the jobs against the people who have the skill.
            if (skills != null)
            {
                g.Heading("", 0f, Loc.T("demand.skilled_jobs"));
                for (int k = 1; k < WorkerTypes.Count && k < skills.Length; k++)
                {
                    SkillMarket s = skills[k];
                    if (s.Jobs <= 0f) continue;
                    float shortOf = s.Output - 1f;
                    g.Stat(Whole(s.Jobs), shortOf, Loc.T("demand.jobs_for", WorkerTypeName((WorkerType)k)),
                           Loc.T("demand.live_in_the_tower_can_come", Whole(s.Residents), Whole(s.Outside), (shortOf < -0.005f ? Loc.T("demand.too_few_so_these_jobs_earn", Percent(s.Output)) : "")));
                }
            }
            g.End();
        }

        private static readonly LocList UtilityNames = new LocList("demand.power", "demand.water");

        /// <summary>Power and water (Formulas.md 39): what the tower draws against the mains and its plant rooms, what is stored, and what a shortfall is doing.</summary>
        private void RefreshUtilities(TowerSim sim)
        {
            UtilityState u = sim.State.Economy.Utilities;
            StatGrid g = _utilityGrid;
            g.Begin();
            g.Heading("", 0f, Loc.T("demand.power_and_water"));
            for (int k = 0; k < UtilityState.Count; k++)
            {
                float mains = k == 0 ? sim.Balance.MainsPower : sim.Balance.MainsWater;
                float supply = u.Supply[k], demand = u.Demand[k];
                if (supply <= 0f && demand <= 0f) { g.Note(Loc.T("demand.available_after_the_next_hour", UtilityNames[k])); continue; }
                string sources = Loc.T("demand.mains", Whole(mains), (u.FromPlants[k] > 0f ? Loc.T("demand.plant_rooms", Whole(u.FromPlants[k])) : ""), (u.Grant[k] > 0f ? Loc.T("demand.the_connection_this_tower_came_with", Whole(u.Grant[k])) : ""));
                float spare = supply - demand;
                string state;
                if (u.Ratio[k] < 1f)
                    state = Loc.T("demand.short_only_of_what_is_drawn", Percent(u.Ratio[k]), (k == 0 ? Loc.T("demand.elevators_run_slower_and_tenants_are") : Loc.T("demand.tenants_are_less_satisfied_and_rooms")), (k == 0 ? Loc.T("demand.power_plant") : Loc.T("demand.water_plant")));
                else if (spare < 0f)
                    state = Loc.T("demand.drawing_more_than_is_supplied_hours", Whole(u.Buffer[k] / -spare), (k == 0 ? Loc.T("demand.power_plant") : Loc.T("demand.water_plant")));
                else if (spare < 0.1f * supply)
                    state = Loc.T("demand.nearly_all_in_use_the_next", (k == 0 ? Loc.T("demand.power_plant") : Loc.T("demand.water_plant")));
                else
                    state = Loc.T("demand.room_for_more");
                g.Stat(Loc.T("demand.of", Whole(demand), Whole(supply)), u.Ratio[k] < 1f || spare < 0f ? -1f : spare < 0.1f * supply ? 0f : 1f, Loc.T("demand.drawn", UtilityNames[k]), sources + "; " + state);
            }
            g.End();
        }

        private static readonly LocList PhaseName = new LocList(
            "demand.growing",
            "demand.boom_starting_to_cool",
            "demand.slump_still_deepening",
            "demand.slump_starting_to_ease");

        /// <summary>The outside economy (Formulas.md 31): where the cycle is, the week's forecast, and how much the tower leans on the outside.</summary>
        private void RefreshOutside(OutsideEconomy o)
        {
            StatGrid g = _outsideGrid;
            g.Begin();
            g.Heading(o != null && o.Valid ? Signed(o.Cycle) : "", o != null && o.Valid ? o.Cycle : 0f, Loc.T("demand.outside_economy"));
            if (o == null || !o.Valid) { g.Note(Loc.T("demand.available_after_the_next_day_ends")); g.End(); return; }
            g.Stat(Signed(o.Cycle), o.Cycle, Loc.T("demand.cycle_now"), Loc.T("demand.1_is_a_deep_slump_1", (Math.Abs(o.Cycle) < 0.05f ? Loc.T("demand.steady") : PhaseName[(int)o.Phase])));
            if (o.Forecast.Length > 0)
            {
                _text.Length = 0;
                for (int k = 0; k < o.Forecast.Length; k++) _text.Append(k == 0 ? "" : ", ").Append(Signed(o.Forecast[k]));
                _text.Append(Loc.T("demand.it_may_be_off_by_tomorrow", o.ForecastBand[0].ToString("0.00"), o.ForecastBand[o.Forecast.Length - 1].ToString("0.00")));
                g.Stat(Signed(o.Forecast[o.Forecast.Length - 1]), o.Forecast[o.Forecast.Length - 1], Loc.T("demand.forecast_days_ahead"), _text.ToString());
            }
            g.Note(Loc.T("demand.in_a_boom_offices_earn_more"));
            g.Fact(Percent(o.JobsFilledFromOutside), Loc.T("demand.jobs_done_by_outside_workers"), Loc.T("demand.how_much_the_tower_leans_on"));
            g.Fact(Percent(o.ResidentsWorkingOutside), Loc.T("demand.working_residents_employed_outside"), Loc.T("demand.their_pay_follows_the_cycle_not"));
            g.Fact(Percent(o.InputsBoughtOutside), Loc.T("demand.business_inputs_bought_outside"), Loc.T("demand.their_price_follows_the_cycle"));
            g.Fact(Percent(o.RevenueSensitivity), Loc.T("demand.revenue_sensitivity"), Loc.T("demand.revenue_moves_this_far_as_the"));
            g.End();
        }

        private static string Whole(float value) { return ((int)Math.Round(value)).ToString(); }

        private static readonly RoomCategory[] DemandCategories = { RoomCategory.Residential, RoomCategory.Commercial, RoomCategory.Workplace };

        /// <summary>
        /// Demand by tenant tier under a category's total (Formulas.md 20): for tiers 2 and 3, what share of
        /// the market is of that tier or better, what share the tower holds, whether that leaves demand unmet,
        /// and so what share of prospects for a good room are of that tier today.
        /// </summary>
        private void AppendTierRows(StatGrid g, TowerSim sim, int category)
        {
            for (int tier = 2; tier <= 3; tier++)
            {
                TierDemand d = TierDemand.For(sim, DemandCategories[category], tier);
                g.Stat(Signed(d.Unmet), d.Unmet, Loc.T("demand.tier_or_better", tier),
                       Loc.T("demand.the_market_is_you_hold_of", Percent(d.MarketShare), Percent(d.HeldShare), (d.Unmet > 0.05f ? Loc.T("demand.unmet_so_more_prospects_are_this") : d.Unmet < -0.05f ? Loc.T("demand.over_supplied_so_fewer_prospects_are") : Loc.T("demand.matches_the_market")), Percent(d.EntryShare), tier));
            }
        }

        private static string Signed(float value) { return value.ToString("+0.00;-0.00;0.00"); }
    }
}
