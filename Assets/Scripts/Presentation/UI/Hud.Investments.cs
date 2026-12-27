using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The investments window (Formulas.md 75): one fund for each sector with a business in the tower, with what its
    /// businesses made, what a share costs, what is held and what it paid. Opened by "Investments" in the top bar. It
    /// reads the simulation and issues the SetFundTarget command; the wording is the simulation's (FundText).
    /// </summary>
    public sealed partial class Hud
    {
        private VisualElement _fundPanel, _fundRows;
        private Label _fundSummary, _fundNone, _fundBank;
        private readonly List<SectorKind> _fundListed = new List<SectorKind>(), _fundShown = new List<SectorKind>();
        private readonly List<Label> _fundText = new List<Label>();
        private readonly List<Button[]> _fundButtons = new List<Button[]>();

        private void BuildInvestmentsPanel(VisualElement root)
        {
            _fundPanel = NewWindow(root, Loc.T("investments.investments"), () => ToggleInvestments(), 560);
            _fundSummary = Text(_fundPanel, "");
            _fundSummary.style.whiteSpace = WhiteSpace.Normal;
            _fundSummary.style.marginBottom = 8;
            var scroll = new ScrollView();
            scroll.style.maxHeight = 520;
            _fundPanel.Add(scroll);

            Label funds = Text(scroll, Loc.T("investments.sector_funds"));
            funds.style.unityFontStyleAndWeight = FontStyle.Bold;
            funds.style.marginBottom = 4;
            _fundNone = Text(scroll, Loc.T("investments.no_business_is_let_in_the"));
            _fundNone.style.whiteSpace = WhiteSpace.Normal;
            _fundRows = new VisualElement();
            scroll.Add(_fundRows);

            Label bank = Text(scroll, Loc.T("investments.credit"));
            bank.style.unityFontStyleAndWeight = FontStyle.Bold;
            bank.style.marginTop = 8;
            bank.style.marginBottom = 4;
            _fundBank = Text(scroll, "");
            _fundBank.style.whiteSpace = WhiteSpace.Normal;
            _fundPanel.style.display = DisplayStyle.None;
        }

        private void ToggleInvestments()
        {
            bool show = _fundPanel.style.display == DisplayStyle.None;
            _fundPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show && Runner.Sim != null) RefreshInvestments(Runner.Sim);
        }

        private bool InvestmentsPanelOpen { get { return _fundPanel != null && _fundPanel.style.display != DisplayStyle.None; } }

        /// <summary>Moves the share aimed for by a step.</summary>
        private void AimFund(SectorKind sector, float step)
        {
            TowerSim sim = Runner.Sim;
            if (sim == null) return;
            // The aim may pass what this fund is allowed today, up to what a managed fund may reach: the houses manage
            // the funds aimed highest in, so asking for more is how a fund is handed to them.
            float most = sim.FundCapMost;
            float aim = Mathf.Clamp(Mathf.Min(sim.FundTarget(sector), most) + step, 0f, most);
            Runner.Enqueue(Command.SetFundTarget(sector, Mathf.Round(aim * 100f) / 100f));
        }

        private void RefreshInvestments(TowerSim sim)
        {
            _fundSummary.text = FundText.Summary(sim);
            _fundBank.text = Loc.T("investments.credit_is_drawn_and_repaid_in", EstateText.BankSummary(sim));
            FundText.Listed(sim, _fundListed);
            bool same = _fundListed.Count == _fundShown.Count;
            for (int i = 0; same && i < _fundListed.Count; i++) same = _fundListed[i] == _fundShown[i];
            if (!same)
            {
                _fundRows.Clear();
                _fundShown.Clear();
                _fundText.Clear();
                _fundButtons.Clear();
                for (int i = 0; i < _fundListed.Count; i++)
                {
                    SectorKind sector = _fundListed[i];
                    Label text;
                    VisualElement row = EstateRow(_fundRows, out text);
                    var buttons = new Button[4];
                    buttons[0] = NewButton(row, Loc.T("investments.less"), () => AimFund(sector, -0.02f));
                    buttons[1] = NewButton(row, Loc.T("investments.more"), () => AimFund(sector, 0.02f));
                    buttons[2] = NewButton(row, Loc.T("investments.most"), () => AimFund(sector, 1f));
                    buttons[3] = NewButton(row, Loc.T("investments.sell"), () => AimFund(sector, -1f));
                    for (int b = 0; b < buttons.Length; b++) buttons[b].style.flexShrink = 0;
                    _fundShown.Add(sector);
                    _fundText.Add(text);
                    _fundButtons.Add(buttons);
                }
            }
            _fundNone.style.display = _fundListed.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < _fundListed.Count; i++)
            {
                SectorKind sector = _fundListed[i];
                _fundText[i].text = FundText.Line(sim, sector);
                _fundText[i].style.color = sim.FundOverCapDays(sector) > 0 ? Loss : sim.FundShare(sector) > 0f ? Gain : Color.white;
                float cap = sim.FundCapMost, aim = Mathf.Min(sim.FundTarget(sector), cap);
                bool any = sim.FundToday(sector).Jobs > 0;
                _fundButtons[i][0].SetEnabled(aim > 0f);
                _fundButtons[i][1].SetEnabled(any && aim < cap);
                _fundButtons[i][2].SetEnabled(any && aim < cap);
                _fundButtons[i][3].SetEnabled(aim > 0f);
            }
        }
    }
}
