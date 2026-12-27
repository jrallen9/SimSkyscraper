using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The research window (Formulas.md 53): the points the tower holds, what its laboratories earn a day, and the tree
    /// of things points buy. Opened by "Research" in the top bar. It reads the simulation and issues the Research command.
    /// </summary>
    public sealed partial class Hud
    {
        private VisualElement _researchPanel, _researchRows;
        private Label _researchPoints;
        private readonly List<Label> _researchText = new List<Label>();
        private readonly List<Button> _researchButtons = new List<Button>();
        private readonly List<string> _researchIds = new List<string>();

        private void BuildResearchPanel(VisualElement root)
        {
            _researchPanel = new VisualElement();
            _researchPanel.style.position = Position.Absolute;
            _researchPanel.style.top = 56;
            _researchPanel.style.left = 250;
            _researchPanel.style.width = 480;
            _researchPanel.style.backgroundColor = Window;
            _researchPanel.style.paddingLeft = _researchPanel.style.paddingRight = 12;
            _researchPanel.style.paddingTop = _researchPanel.style.paddingBottom = 8;
            _researchPanel.style.display = DisplayStyle.None;
            root.Add(_researchPanel);

            var title = new VisualElement();
            title.style.flexDirection = FlexDirection.Row;
            title.style.justifyContent = Justify.SpaceBetween;
            title.style.alignItems = Align.Center;
            Label heading = Text(title, Loc.T("research.research"));
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            NewButton(title, Loc.T("research.close"), () => ToggleResearch());
            _researchPanel.Add(title);

            _researchPoints = Text(_researchPanel, "");
            _researchPoints.style.whiteSpace = WhiteSpace.Normal;
            _researchPoints.style.marginBottom = 6;
            var scroll = new ScrollView();
            scroll.style.maxHeight = 520;
            _researchPanel.Add(scroll);
            _researchRows = scroll;
        }

        private void ToggleResearch()
        {
            bool show = _researchPanel.style.display == DisplayStyle.None;
            _researchPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show && Runner.Sim != null) RefreshResearch(Runner.Sim);
        }

        private bool ResearchPanelOpen { get { return _researchPanel != null && _researchPanel.style.display != DisplayStyle.None; } }

        /// <summary>One row per node, made again when the tree on screen is not the simulation's (a new game or a loaded one).</summary>
        private void EnsureResearchRows(TowerSim sim)
        {
            IReadOnlyList<TechNodeDef> tech = sim.Blueprints.Tech;
            bool same = tech.Count == _researchIds.Count;
            for (int i = 0; same && i < tech.Count; i++) same = tech[i].Id == _researchIds[i];
            if (same) return;
            _researchRows.Clear();
            _researchText.Clear();
            _researchButtons.Clear();
            _researchIds.Clear();
            for (int i = 0; i < tech.Count; i++)
            {
                string id = tech[i].Id;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 6;
                Label text = Text(row, "");
                text.style.whiteSpace = WhiteSpace.Normal;
                text.style.flexGrow = 1;
                text.style.flexShrink = 1;
                Button button = NewButton(row, Loc.T("research.research"), () => Runner.Enqueue(Command.Research(id)));
                button.style.flexShrink = 0;
                _researchRows.Add(row);
                _researchText.Add(text);
                _researchButtons.Add(button);
                _researchIds.Add(id);
            }
        }

        private static string ConditionText(TechConditionDef condition)
        {
            switch (condition.Metric)
            {
                case TechMetric.Residents: return Loc.T("research.residents", condition.Value);
                case TechMetric.SectorStaff: return Loc.T("research.staff_in", condition.Value, SectorName(condition.Sector));
                case TechMetric.Shops: return Loc.T("research.let_shops", condition.Value);
                default: return condition.Metric + " " + condition.Value;
            }
        }

        private void RefreshResearch(TowerSim sim)
        {
            EnsureResearchRows(sim);
            ResearchState research = sim.State.Research;
            IReadOnlyList<TechNodeDef> tech = sim.Blueprints.Tech;
            _text.Length = 0;
            _text.Append(Loc.T("research.research_points_earned_a_day", Mathf.FloorToInt(research.Points), research.PerDay.ToString("0.#")));
            if (research.PerDay <= 0f) _text.Append(Loc.T("research.laboratories_earn_research_points_from_their"));
            _researchPoints.text = _text.ToString();
            for (int i = 0; i < tech.Count; i++)
            {
                TechNodeDef node = tech[i];
                // A standing programme is never done until its last level (Formulas.md 68): it shows its level and what the next costs.
                bool programme = node.Programme != ProgrammeKind.None;
                int level = sim.ProgrammeLevelOf(node);
                int cost = node.CostAt(level);
                bool done = programme ? level >= node.MaxLevel : sim.IsUnlocked(node.Id);
                RejectReason why = done ? RejectReason.None : sim.Validate(Command.Research(node.Id));
                _text.Length = 0;
                _text.Append(node.Title);
                if (programme) _text.Append(Loc.T("research.level_of", level, node.MaxLevel, done ? ")\n" : Loc.T("research.next_points", cost)));
                else _text.Append(Loc.T("research.points", node.ResearchCost));
                _text.Append(node.Summary);
                if (programme && level > 0) _text.Append(Loc.T("research.now", SignedPercent((node.Programme == ProgrammeKind.Materials ? -1f : 1f) * level * node.ProgrammeStep), node.Programme == ProgrammeKind.Materials ? Loc.T("research.wear") : node.Programme == ProgrammeKind.Methods ? Loc.T("research.research_2") : Loc.T("research.revenue")));
                if (done) _text.Append(programme ? Loc.T("research.at_its_last_level") : Loc.T("research.researched"));
                else if (why == RejectReason.Locked)
                {
                    _text.Append(Loc.T("research.needs_first"));
                    bool first = true;
                    for (int p = 0; p < node.Prerequisites.Count; p++)
                    {
                        if (sim.IsUnlocked(node.Prerequisites[p])) continue;
                        TechNodeDef needed;
                        if (!first) _text.Append(", ");
                        _text.Append(sim.Blueprints.TryGetTech(node.Prerequisites[p], out needed) ? needed.Title : node.Prerequisites[p]);
                        first = false;
                    }
                }
                else if (why == RejectReason.ConditionNotMet)
                {
                    _text.Append(Loc.T("research.the_tower_needs"));
                    bool first = true;
                    for (int c = 0; c < node.Conditions.Count; c++)
                    {
                        TechConditionDef condition = node.Conditions[c];
                        int now = sim.TechMetricValue(condition);
                        if (now >= condition.Value) continue;
                        if (!first) _text.Append("; ");
                        _text.Append(Loc.T("research.now_2", ConditionText(condition), now));
                        first = false;
                    }
                }
                else if (why == RejectReason.NotEnoughResearch)
                {
                    float short_ = cost - research.Points;
                    _text.Append(Loc.T("research.short_by_points", Mathf.CeilToInt(short_)));
                    if (research.PerDay > 0f) _text.Append(Loc.T("research.about_more_days_at_todays_rate", Mathf.CeilToInt(short_ / research.PerDay)));
                    _text.Append('.');
                }
                _researchText[i].text = _text.ToString();
                _researchText[i].style.color = done || (programme && level > 0) ? Gain : Color.white;
                _researchButtons[i].text = programme && level > 0 ? Loc.T("research.next_level") : Loc.T("research.research");
                _researchButtons[i].style.display = done ? DisplayStyle.None : DisplayStyle.Flex;
                _researchButtons[i].SetEnabled(why == RejectReason.None);
            }
        }
    }
}
