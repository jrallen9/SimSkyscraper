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
        private readonly Label[] _demandText = new Label[3];
        private Label _labourText;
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
            _labourText = Text(_demandPanel, "");
            _labourText.style.whiteSpace = WhiteSpace.Normal;
            _labourText.style.fontSize = 12;
            _labourText.style.marginTop = 8;
            for (int c = 0; c < 3; c++)
            {
                _demandText[c] = Text(_demandPanel, "");
                _demandText[c].style.whiteSpace = WhiteSpace.Normal;
                _demandText[c].style.fontSize = 12;
                _demandText[c].style.marginTop = 10;
            }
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
            RefreshLabour(demand.Labour, sim.State.Economy.Outside);
            for (int c = 0; c < 3; c++)
            {
                DemandTerms t = demand.Terms[c];
                _text.Length = 0;
                _text.Append(DemandCategoryNames[c]).Append(":  demand ").Append(Signed(now[c])).Append('\n');
                // Terms are all zero until a day has ended (or after a load); a worked-out set always has a small outside pull.
                if (t.OutsidePull == 0f && t.Raw == 0f && t.Balance == 0f && t.Satisfaction == 0f && t.RentPressure == 0f)
                {
                    _text.Append("  available after the next day ends");
                    _demandText[c].text = KeepIndent(_text.ToString());
                    continue;
                }
                TermLine(BalanceName[c], t.Balance, BalanceUp[c], BalanceDown[c], "no pull either way");
                if (c == 1) AppendShopKinds(demand.Shops);
                TermLine(SatisfactionName[c], t.Satisfaction, "tenants here are more content than average, which attracts more",
                         "tenants here are unhappy, which puts newcomers off", "no rooms of this kind yet, or tenants are neither content nor unhappy");
                TermLine("Rent", t.RentPressure, "", "rent is set above what tenants will accept (the rent slider)", "rent is within what tenants accept");
                if (c == 2) TermLine("Office profit", t.Profit, "offices here keep a healthy margin, which draws more offices", "offices here keep too little after rent, wages, supplies and the levy, so another office would struggle", "offices are at the neutral margin, or there are none yet");
                if (c == 1) TermLine("Levy on sales", t.Levy, "", "the levy on sales is high enough to put shops off", "the levy on sales is low enough not to matter");
                TermLine("Pull from outside", t.OutsidePull, "a small steady draw from outside, which fades as the tower grows", "", "none");
                _text.Append("  Total ").Append(Signed(t.Raw)).Append(", so demand heads toward ").Append(Signed((float)Math.Tanh(t.Raw)));
                AppendTierRows(sim, c);
                _demandText[c].text = KeepIndent(_text.ToString());
            }
        }

        /// <summary>Jobs and workers (Formulas.md 28): who fills the tower's jobs, who works outside, and what limits each flow.</summary>
        private void RefreshLabour(LabourMarket m, OutsideEconomy outside)
        {
            _text.Length = 0;
            AppendOutside(outside);
            _text.Append("Jobs and workers\n");
            if (m.Jobs == 0f && m.ResidentWorkers == 0f && m.OutsideSupply == 0f)
            {
                _text.Append("  available after the next day ends");
                _labourText.text = KeepIndent(_text.ToString());
                return;
            }
            _text.Append("  Jobs in the tower: ").Append(Whole(m.Jobs)).Append(". Residents fill ").Append(Whole(m.FilledByResidents))
                 .Append(", workers from outside fill ").Append(Whole(m.FilledByOutside)).Append(", ").Append(Whole(m.Vacant)).Append(" are vacant.\n");
            _text.Append("  Residents who work: ").Append(Whole(m.ResidentWorkers)).Append(". ").Append(Whole(m.FilledByResidents)).Append(" in the tower, ")
                 .Append(Whole(m.WorkOutside)).Append(" outside, ").Append(Whole(m.Unemployed)).Append(" without a job.\n");
            bool doorLimits = m.CommuteCapacity < m.OutsideSupply;
            _text.Append("  Outside workers who could still come: ").Append(Whole(m.SpareInbound)).Append(". Limit: ")
                 .Append(doorLimits ? "what the entrances can carry in at the rush (" + Whole(m.CommuteCapacity) + " a day)" : "the people available outside (" + Whole(m.OutsideSupply) + ")").Append(".\n");
            _text.Append("  Outside jobs open to residents: ").Append(Whole(m.OutsideJobs)).Append(" (the entrances carry ").Append(Whole(m.CommuteCapacity)).Append(" a day out).");
            _labourText.text = KeepIndent(_text.ToString());
        }

        private static readonly string[] PhaseName = { "growing", "boom, starting to cool", "slump, still deepening", "slump, starting to ease" };

        /// <summary>The outside economy (Formulas.md 31): where the cycle is, the week's forecast, and how much the tower leans on the outside.</summary>
        private void AppendOutside(OutsideEconomy o)
        {
            _text.Append("Outside economy\n");
            if (o == null || !o.Valid) { _text.Append("  available after the next day ends\n"); return; }
            _text.Append("  Now ").Append(Signed(o.Cycle)).Append(" (").Append(Math.Abs(o.Cycle) < 0.05f ? "steady" : PhaseName[(int)o.Phase])
                 .Append("). -1 is a deep slump, +1 a high boom.\n");
            if (o.Forecast.Length > 0)
            {
                _text.Append("  Forecast, days ahead:");
                for (int k = 0; k < o.Forecast.Length; k++)
                    _text.Append(k == 0 ? " " : ", ").Append(Signed(o.Forecast[k]));
                _text.Append(". It may be off by ").Append(o.ForecastBand[0].ToString("0.00")).Append(" tomorrow and ")
                     .Append(o.ForecastBand[o.Forecast.Length - 1].ToString("0.00")).Append(" on the last day.\n");
            }
            _text.Append("  In a boom offices earn more, residents find more jobs outside, outside workers are harder to get and outside supplies cost more. A slump is the reverse.\n");
            _text.Append("  How much the tower leans on the outside: ").Append(Percent(o.JobsFilledFromOutside)).Append(" of its jobs are done by outside workers, ")
                 .Append(Percent(o.ResidentsWorkingOutside)).Append(" of working residents are employed outside, ").Append(Percent(o.InputsBoughtOutside))
                 .Append(" of business inputs are bought outside, and revenue moves ").Append(Percent(o.RevenueSensitivity)).Append(" as far as the cycle does.\n");
        }

        private static readonly string[] ShopKindName = { "", "Meals", "Everyday goods", "Leisure" };

        /// <summary>Shop kinds (Formulas.md 32): what people want to spend on each, what the shops can take, and what leaves the tower.</summary>
        private void AppendShopKinds(ShopKindDay[] kinds)
        {
            for (int k = 1; k < kinds.Length && k < ShopKindName.Length; k++)
            {
                ShopKindDay d = kinds[k];
                _text.Append("    ").Append(ShopKindName[k]).Append(": people want to spend ").Append(d.Wanted.ToString("N0")).Append(" a day, ");
                if (d.Shops == 0) _text.Append("and the tower has no such shop, so all of it is spent outside. A reason to build one.\n");
                else if (d.Leakage > 0f) _text.Append(d.Shops).Append(d.Shops == 1 ? " shop takes " : " shops take ").Append(d.Capacity.ToString("N0")).Append(", and ").Append(d.Leakage.ToString("N0")).Append(" is spent outside.\n");
                else _text.Append(d.Shops).Append(d.Shops == 1 ? " shop can take " : " shops can take ").Append(d.Capacity.ToString("N0")).Append(", so there are more shops than custom.\n");
            }
        }

        private static string Whole(float value) { return ((int)Math.Round(value)).ToString(); }

        private static readonly RoomCategory[] DemandCategories = { RoomCategory.Residential, RoomCategory.Commercial, RoomCategory.Workplace };

        /// <summary>
        /// Demand by tenant tier under a category's total (Formulas.md 20): for tiers 2 and 3, what share of
        /// the market is of that tier or better, what share the tower holds, whether that leaves demand unmet,
        /// and so what share of prospects for a good room are of that tier today.
        /// </summary>
        private void AppendTierRows(TowerSim sim, int category)
        {
            for (int tier = 2; tier <= 3; tier++)
            {
                TierDemand d = TierDemand.For(sim, DemandCategories[category], tier);
                _text.Append("\n  Tier ").Append(tier).Append(" or better: the market is ").Append(Percent(d.MarketShare)).Append(", you hold ")
                     .Append(Percent(d.HeldShare)).Append(". ")
                     .Append(d.Unmet > 0.05f ? "Unmet, so more prospects are this tier"
                           : d.Unmet < -0.05f ? "Over-supplied, so fewer prospects are this tier"
                           : "Matches the market")
                     .Append(" (").Append(Signed(d.Unmet)).Append("); ").Append(Percent(d.EntryShare)).Append(" of prospects for a good room are tier ").Append(tier).Append('.');
            }
        }

        private void TermLine(string name, float value, string up, string down, string zero)
        {
            _text.Append("  ").Append(name).Append(": ").Append(Signed(value)).Append(", ")
                 .Append(value > 0.005f ? up : value < -0.005f ? down : zero).Append('\n');
        }

        private static string Signed(float value) { return value.ToString("+0.00;-0.00;0.00"); }
    }
}
