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
        private static readonly string[] DemandCategoryNames = { "Homes", "Shops", "Offices" };
        // What a positive and a negative balance term means, by category: homes, shops, offices.
        private static readonly string[] BalanceName = { "Open jobs against jobless residents", "Spending against shop space", "Workers available against vacant jobs" };
        private static readonly string[] BalanceUp =
        {
            "there are open jobs, in the tower or outside, that residents could take, which pulls new tenants in",
            "people want to spend more than the shops can take, which calls for more shops",
            "there are people outside, or without work, ready to staff more offices, so businesses want more room",
        };
        private static readonly string[] BalanceDown =
        {
            "more residents are without work than there are open jobs, which pushes new tenants away",
            "the shops can take more than people spend, so another shop would sit quiet",
            "jobs go unfilled because the entrance cannot carry enough people in or nobody is left outside to come, so another office would struggle to staff itself",
        };
        private static readonly string[] SatisfactionName = { "Tenants' mood", "Shop tenants' mood", "Office tenants' mood" };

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
            Label heading = Text(title, "Why demand is what it is");
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            NewButton(title, "Close", () => ToggleDemand());
            _demandPanel.Add(title);

            Label intro = Text(_demandPanel, "Above zero, vacant rooms of that kind find tenants; below zero, none do. Demand drifts toward the total over about two days, and the terms are worked out once a day.");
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
                g.Heading(Signed(now[c]), now[c], DemandCategoryNames[c] + ": demand");
                // Terms are all zero until a day has ended (or after a load); a worked-out set always has a small outside pull.
                if (t.OutsidePull == 0f && t.Raw == 0f && t.Balance == 0f && t.Satisfaction == 0f && t.RentPressure == 0f)
                {
                    g.Note("Available after the next day ends.");
                    g.End();
                    continue;
                }
                TermRow(g, BalanceName[c], t.Balance, BalanceUp[c], BalanceDown[c], "no pull either way");
                if (c == 1) AddShopKindRows(g, demand.Shops);
                TermRow(g, SatisfactionName[c], t.Satisfaction, "tenants here are more content than average, which attracts more",
                        "tenants here are unhappy, which puts newcomers off", "no rooms of this kind yet, or tenants are neither content nor unhappy");
                TermRow(g, "Rent", t.RentPressure, "", "rent is set above what tenants will accept (the rent slider)", "rent is within what tenants accept");
                if (c == 2) TermRow(g, "Office profit", t.Profit, "offices here keep a healthy margin, which draws more offices", "offices here keep too little after rent, wages, supplies and the levy, so another office would struggle", "offices are at the neutral margin, or there are none yet");
                if (c == 1) TermRow(g, "Levy on sales", t.Levy, "", "the levy on sales is high enough to put shops off", "the levy on sales is low enough not to matter");
                TermRow(g, "Pull from outside", t.OutsidePull, "a small steady draw from outside, which fades as the tower grows", "", "none");
                g.Stat(Signed(t.Raw), t.Raw, "Total", "demand heads toward " + Signed((float)Math.Tanh(t.Raw)));
                AppendTierRows(g, sim, c);
                g.End();
            }
            // One figure column down the whole window, so every block's names line up.
            StatGrid.ShareFigureColumn(_outsideGrid, _labourGrid, _utilityGrid, _demandGrid[0], _demandGrid[1], _demandGrid[2]);
        }

        private static readonly string[] ShopKindName = { "", "Meals", "Everyday goods", "Leisure", "Health" };

        /// <summary>Shop kinds (Formulas.md 32): what people want to spend on each, what the shops can take, and what leaves the tower. Red where money leaves.</summary>
        private static void AddShopKindRows(StatGrid g, ShopKindDay[] kinds)
        {
            for (int k = 1; k < kinds.Length && k < ShopKindName.Length; k++)
            {
                ShopKindDay d = kinds[k];
                string wanted = "people want to spend " + d.Wanted.ToString("N0") + " a day on this, ";
                if (d.Shops == 0) g.Stat(d.Wanted.ToString("N0"), -1f, ShopKindName[k], wanted + "and the tower has no such shop, so all of it is spent outside. A reason to build one.");
                else if (d.Leakage > 0f) g.Stat(d.Wanted.ToString("N0"), -1f, ShopKindName[k], wanted + d.Shops + (d.Shops == 1 ? " shop takes " : " shops take ") + d.Capacity.ToString("N0") + ", and " + d.Leakage.ToString("N0") + " is spent outside.");
                else g.Fact(d.Wanted.ToString("N0"), ShopKindName[k], wanted + d.Shops + (d.Shops == 1 ? " shop can take " : " shops can take ") + d.Capacity.ToString("N0") + ", so there are more shops than custom.");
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
            g.Heading("", 0f, "Jobs and workers");
            if (m.Jobs == 0f && m.ResidentWorkers == 0f && m.OutsideSupply == 0f)
            {
                g.Note("Available after the next day ends.");
                g.End();
                return;
            }
            g.Fact(Whole(m.Jobs), "Jobs in the tower", "residents fill " + Whole(m.FilledByResidents) + ", workers from outside fill " + Whole(m.FilledByOutside));
            g.Stat(Whole(m.Vacant), -m.Vacant, "Vacant jobs", "nobody is working them yet");
            g.Fact(Whole(m.ResidentWorkers), "Residents who work", Whole(m.FilledByResidents) + " in the tower, " + Whole(m.WorkOutside) + " outside, " + Whole(m.Unemployed) + " without a job");
            bool doorLimits = m.CommuteCapacity < m.OutsideSupply;
            g.Fact(Whole(m.SpareInbound), "Outside workers who could still come",
                   "limit: " + (doorLimits ? "what the entrances can carry in at the rush (" + Whole(m.CommuteCapacity) + " a day)" : "the people available outside (" + Whole(m.OutsideSupply) + ")"));
            g.Fact(Whole(m.OutsideJobs), "Outside jobs open to residents", "the entrances carry " + Whole(m.CommuteCapacity) + " a day out");
            // Worker types (Formulas.md 50): for each kind of skilled job, the jobs against the people who have the skill.
            if (skills != null)
            {
                g.Heading("", 0f, "Skilled jobs");
                for (int k = 1; k < WorkerTypes.Count && k < skills.Length; k++)
                {
                    SkillMarket s = skills[k];
                    if (s.Jobs <= 0f) continue;
                    float shortOf = s.Output - 1f;
                    g.Stat(Whole(s.Jobs), shortOf, "Jobs for " + WorkerTypeName((WorkerType)k),
                           Whole(s.Residents) + " live in the tower, " + Whole(s.Outside) + " can come from outside" + (shortOf < -0.005f ? "; too few, so these jobs earn " + Percent(s.Output) + " of the usual" : ""));
                }
            }
            g.End();
        }

        private static readonly string[] UtilityNames = { "Power", "Water" };

        /// <summary>Power and water (Formulas.md 39): what the tower draws against the mains and its plant rooms, what is stored, and what a shortfall is doing.</summary>
        private void RefreshUtilities(TowerSim sim)
        {
            UtilityState u = sim.State.Economy.Utilities;
            StatGrid g = _utilityGrid;
            g.Begin();
            g.Heading("", 0f, "Power and water");
            for (int k = 0; k < UtilityState.Count; k++)
            {
                float mains = k == 0 ? sim.Balance.MainsPower : sim.Balance.MainsWater;
                float supply = u.Supply[k], demand = u.Demand[k];
                if (supply <= 0f && demand <= 0f) { g.Note(UtilityNames[k] + ": available after the next hour."); continue; }
                string sources = "mains " + Whole(mains) + (u.FromPlants[k] > 0f ? ", plant rooms " + Whole(u.FromPlants[k]) : "") + (u.Grant[k] > 0f ? ", the connection this tower came with " + Whole(u.Grant[k]) : "");
                float spare = supply - demand;
                string state;
                if (u.Ratio[k] < 1f)
                    state = "short: only " + Percent(u.Ratio[k]) + " of what is drawn is met. " + (k == 0 ? "Elevators run slower and tenants are less satisfied" : "Tenants are less satisfied and rooms that make goods make less") + ". Build a " + (k == 0 ? "power plant" : "water plant") + ".";
                else if (spare < 0f)
                    state = "drawing more than is supplied; " + Whole(u.Buffer[k] / -spare) + " hours of reserve left before anyone goes short. Build a " + (k == 0 ? "power plant" : "water plant") + ".";
                else if (spare < 0.1f * supply)
                    state = "nearly all in use; the next rooms will need a " + (k == 0 ? "power plant" : "water plant");
                else
                    state = "room for more";
                g.Stat(Whole(demand) + " of " + Whole(supply), u.Ratio[k] < 1f || spare < 0f ? -1f : spare < 0.1f * supply ? 0f : 1f, UtilityNames[k] + " drawn", sources + "; " + state);
            }
            g.End();
        }

        private static readonly string[] PhaseName = { "growing", "boom, starting to cool", "slump, still deepening", "slump, starting to ease" };

        /// <summary>The outside economy (Formulas.md 31): where the cycle is, the week's forecast, and how much the tower leans on the outside.</summary>
        private void RefreshOutside(OutsideEconomy o)
        {
            StatGrid g = _outsideGrid;
            g.Begin();
            g.Heading(o != null && o.Valid ? Signed(o.Cycle) : "", o != null && o.Valid ? o.Cycle : 0f, "Outside economy");
            if (o == null || !o.Valid) { g.Note("Available after the next day ends."); g.End(); return; }
            g.Stat(Signed(o.Cycle), o.Cycle, "Cycle now", (Math.Abs(o.Cycle) < 0.05f ? "steady" : PhaseName[(int)o.Phase]) + ". -1 is a deep slump, +1 a high boom.");
            if (o.Forecast.Length > 0)
            {
                _text.Length = 0;
                for (int k = 0; k < o.Forecast.Length; k++) _text.Append(k == 0 ? "" : ", ").Append(Signed(o.Forecast[k]));
                _text.Append(". It may be off by ").Append(o.ForecastBand[0].ToString("0.00")).Append(" tomorrow and ")
                     .Append(o.ForecastBand[o.Forecast.Length - 1].ToString("0.00")).Append(" on the last day.");
                g.Stat(Signed(o.Forecast[o.Forecast.Length - 1]), o.Forecast[o.Forecast.Length - 1], "Forecast, days ahead", _text.ToString());
            }
            g.Note("In a boom offices earn more, residents find more jobs outside, outside workers are harder to get and outside supplies cost more. A slump is the reverse.");
            g.Fact(Percent(o.JobsFilledFromOutside), "Jobs done by outside workers", "how much the tower leans on outside labour");
            g.Fact(Percent(o.ResidentsWorkingOutside), "Working residents employed outside", "their pay follows the cycle, not the tower");
            g.Fact(Percent(o.InputsBoughtOutside), "Business inputs bought outside", "their price follows the cycle");
            g.Fact(Percent(o.RevenueSensitivity), "Revenue sensitivity", "revenue moves this far as the cycle does");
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
                g.Stat(Signed(d.Unmet), d.Unmet, "Tier " + tier + " or better",
                       "the market is " + Percent(d.MarketShare) + ", you hold " + Percent(d.HeldShare) + ". "
                       + (d.Unmet > 0.05f ? "Unmet, so more prospects are this tier" : d.Unmet < -0.05f ? "Over-supplied, so fewer prospects are this tier" : "Matches the market")
                       + "; " + Percent(d.EntryShare) + " of prospects for a good room are tier " + tier + ".");
            }
        }

        private static string Signed(float value) { return value.ToString("+0.00;-0.00;0.00"); }
    }
}
