using System;
using Game.Simulation.Core;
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
        private static readonly string[] DemandCategoryNames = { "Homes", "Shops", "Offices" };
        // What a positive and a negative balance term means, by category: homes, shops, offices.
        private static readonly string[] BalanceName = { "Jobs against people", "Spending against shop space", "Workers against jobs" };
        private static readonly string[] BalanceUp =
        {
            "more jobs than people to fill them, which pulls new tenants in",
            "people want to spend more than the shops can take, which calls for more shops",
            "more workers than jobs, so businesses want more room",
        };
        private static readonly string[] BalanceDown =
        {
            "more people than jobs, which pushes new tenants away",
            "the shops can take more than people spend, so another shop would sit quiet",
            "more jobs than workers, so another office would struggle to staff itself",
        };
        private static readonly string[] SatisfactionName = { "Tenants' mood", "Shop tenants' mood", "Office tenants' mood" };

        private void BuildDemandPanel(VisualElement root)
        {
            _demandPanel = new VisualElement();
            _demandPanel.style.position = Position.Absolute;
            _demandPanel.style.top = 56;
            _demandPanel.style.left = 250;
            _demandPanel.style.width = 520;
            _demandPanel.style.backgroundColor = Panel;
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
            for (int c = 0; c < 3; c++)
            {
                _demandText[c] = Text(_demandPanel, "");
                _demandText[c].style.whiteSpace = WhiteSpace.Normal;
                _demandText[c].style.fontSize = 12;
                _demandText[c].style.marginTop = 6;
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
            for (int c = 0; c < 3; c++)
            {
                DemandTerms t = demand.Terms[c];
                _text.Length = 0;
                _text.Append(DemandCategoryNames[c]).Append(":  demand ").Append(Signed(now[c])).Append('\n');
                // Terms are all zero until a day has ended (or after a load); a worked-out set always has a small outside pull.
                if (t.OutsidePull == 0f && t.Raw == 0f && t.Balance == 0f && t.Satisfaction == 0f && t.RentPressure == 0f)
                {
                    _text.Append("  available after the next day ends");
                    _demandText[c].text = _text.ToString();
                    continue;
                }
                TermLine(BalanceName[c], t.Balance, BalanceUp[c], BalanceDown[c], "no pull either way");
                TermLine(SatisfactionName[c], t.Satisfaction, "tenants here are more content than average, which attracts more",
                         "tenants here are unhappy, which puts newcomers off", "no rooms of this kind yet, or tenants are neither content nor unhappy");
                TermLine("Rent", t.RentPressure, "", "rent is set above what tenants will accept (the rent slider)", "rent is within what tenants accept");
                TermLine("Pull from outside", t.OutsidePull, "a small steady draw from outside, which fades as the tower grows", "", "none");
                _text.Append("  Total ").Append(Signed(t.Raw)).Append(", so demand heads toward ").Append(Signed((float)Math.Tanh(t.Raw)));
                AppendTierRows(sim, c);
                _demandText[c].text = _text.ToString();
            }
        }

        /// <summary>
        /// Demand by tenant tier, below the category's total. Empty for now.
        /// TODO: fill in from Game.Simulation.Population.TierDemand.For(sim, category, tier) once it is on main
        /// (PR 44). For tiers 2 and 3 it returns MarketShare, HeldShare, Unmet and EntryShare; add one line per
        /// tier here, in plain words, appending to _text. <paramref name="category"/> is 0 homes, 1 shops, 2 offices.
        /// </summary>
        private void AppendTierRows(TowerSim sim, int category)
        {
        }

        private void TermLine(string name, float value, string up, string down, string zero)
        {
            _text.Append("  ").Append(name).Append("  ").Append(Signed(value)).Append("  ")
                 .Append(value > 0.005f ? up : value < -0.005f ? down : zero).Append('\n');
        }

        private static string Signed(float value) { return value.ToString("+0.00;-0.00;0.00"); }
    }
}
