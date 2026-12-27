using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The estate window (Formulas.md 69 and 70): the owner's net worth and standing, the sale room's lots of the day,
    /// and the pieces held with what each would fetch. Opened by "Estate" in the top bar. It reads the simulation and
    /// issues the BuyLot and SellHolding commands; the wording is the simulation's (EstateText).
    /// </summary>
    public sealed partial class Hud
    {
        private VisualElement _estatePanel, _estateLots, _estateHeld, _estateVault;
        private Label _estateVaultSummary;
        private readonly List<string> _estateVaultIds = new List<string>();
        private readonly List<Label> _estateVaultText = new List<Label>();
        private readonly List<Button> _estateVaultButtons = new List<Button>();
        private static readonly int[] VaultSteps = { 1, 10 };
        private Label _estateBank, _estateBroker;
        private VisualElement _estateMade;
        private Label _estateCompute;
        private readonly Button[] _estateRackButtons = new Button[4];
        private Button _estateTrainButton;
        private Label _estateMadeSummary;
        private readonly List<Label> _estateMadeText = new List<Label>();
        private readonly List<Button> _estateMadeOrder = new List<Button>(), _estateMadeCancel = new List<Button>();
        private readonly Button[] _estateBondButtons = new Button[4];
        private static readonly long[] CreditSteps = { 5000000, 25000000 };
        private readonly Button[] _estateCreditButtons = new Button[4];
        private Label _estateSummary, _estateNoLots, _estateNoneHeld;
        private readonly List<HoldingDef> _estateLotDefs = new List<HoldingDef>();
        private readonly List<string> _estateLotIds = new List<string>(), _estateHeldIds = new List<string>();
        private readonly List<Label> _estateLotText = new List<Label>(), _estateHeldText = new List<Label>();
        private readonly List<Button> _estateLotButtons = new List<Button>();

        private void BuildEstatePanel(VisualElement root)
        {
            _estatePanel = NewWindow(root, Loc.T("estate.estate"), () => ToggleEstate(), 520);
            _estateSummary = Text(_estatePanel, "");
            _estateSummary.style.whiteSpace = WhiteSpace.Normal;
            _estateSummary.style.marginBottom = 8;
            var scroll = new ScrollView();
            scroll.style.maxHeight = 520;
            _estatePanel.Add(scroll);

            Label lots = Text(scroll, Loc.T("estate.the_sale_room_today"));
            lots.style.unityFontStyleAndWeight = FontStyle.Bold;
            lots.style.marginBottom = 4;
            _estateNoLots = Text(scroll, Loc.T("estate.nothing_is_left_on_offer_today"));
            _estateNoLots.style.whiteSpace = WhiteSpace.Normal;
            _estateLots = new VisualElement();
            scroll.Add(_estateLots);

            Label held = Text(scroll, Loc.T("estate.your_holdings"));
            held.style.unityFontStyleAndWeight = FontStyle.Bold;
            held.style.marginTop = 8;
            held.style.marginBottom = 4;
            _estateNoneHeld = Text(scroll, Loc.T("estate.you_hold_nothing_yet"));
            _estateHeld = new VisualElement();
            scroll.Add(_estateHeld);

            // The bank (Formulas.md 73): credit drawn and repaid by choice, in steps of 5 and 25 million.
            Label bank = Text(scroll, Loc.T("estate.the_bank_credit"));
            bank.style.unityFontStyleAndWeight = FontStyle.Bold;
            bank.style.marginTop = 8;
            bank.style.marginBottom = 4;
            _estateBank = Text(scroll, "");
            _estateBank.style.whiteSpace = WhiteSpace.Normal;
            var credit = new VisualElement();
            credit.style.flexDirection = FlexDirection.Row;
            scroll.Add(credit);
            for (int s = 0; s < CreditSteps.Length; s++)
            {
                long amount = CreditSteps[s];
                _estateCreditButtons[s] = NewButton(credit, Loc.T("estate.draw_m", (amount / 1000000)), () => Runner.Enqueue(Command.Borrow(amount)));
            }
            for (int s = 0; s < CreditSteps.Length; s++)
            {
                long amount = CreditSteps[s];
                _estateCreditButtons[2 + s] = NewButton(credit, Loc.T("estate.repay_m", (amount / 1000000)), () => Runner.Enqueue(Command.Repay(amount)));
            }

            // The brokerage (Formulas.md 74): the spread, and Seawall bonds bought and sold at par in the same steps as credit.
            Label broker = Text(scroll, Loc.T("estate.the_brokerage_spread_and_seawall_bonds"));
            broker.style.unityFontStyleAndWeight = FontStyle.Bold;
            broker.style.marginTop = 8;
            broker.style.marginBottom = 4;
            _estateBroker = Text(scroll, "");
            _estateBroker.style.whiteSpace = WhiteSpace.Normal;
            var bonds = new VisualElement();
            bonds.style.flexDirection = FlexDirection.Row;
            scroll.Add(bonds);
            for (int s = 0; s < CreditSteps.Length; s++)
            {
                long amount = CreditSteps[s];
                _estateBondButtons[s] = NewButton(bonds, Loc.T("estate.buy_m", (amount / 1000000)), () => Runner.Enqueue(Command.BuyBonds(amount)));
            }
            for (int s = 0; s < CreditSteps.Length; s++)
            {
                long amount = CreditSteps[s];
                _estateBondButtons[2 + s] = NewButton(bonds, Loc.T("estate.sell_m", (amount / 1000000)), () => Runner.Enqueue(Command.SellBonds(amount)));
            }

            // Commissions (Formulas.md 77): the pieces the tower's own sectors make to order. The list is the catalogue's and never changes.
            Label made = Text(scroll, Loc.T("estate.made_to_order_in_your_tower"));
            made.style.unityFontStyleAndWeight = FontStyle.Bold;
            made.style.marginTop = 8;
            made.style.marginBottom = 4;
            _estateMadeSummary = Text(scroll, "");
            _estateMadeSummary.style.whiteSpace = WhiteSpace.Normal;
            _estateMadeSummary.style.marginBottom = 4;
            _estateMade = new VisualElement();
            scroll.Add(_estateMade);

            // Compute (Formulas.md 78): racks for the data halls, bought new and sold used, one or ten at a time.
            Label compute = Text(scroll, Loc.T("estate.the_data_hall_compute"));
            compute.style.unityFontStyleAndWeight = FontStyle.Bold;
            compute.style.marginTop = 8;
            compute.style.marginBottom = 4;
            _estateCompute = Text(scroll, "");
            _estateCompute.style.whiteSpace = WhiteSpace.Normal;
            var racks = new VisualElement();
            racks.style.flexDirection = FlexDirection.Row;
            scroll.Add(racks);
            for (int s = 0; s < VaultSteps.Length; s++)
            {
                int count = VaultSteps[s];
                _estateRackButtons[s] = NewButton(racks, Loc.T("estate.buy", count), () => Runner.Enqueue(Command.BuyRacks(count)));
            }
            for (int s = 0; s < VaultSteps.Length; s++)
            {
                int count = VaultSteps[s];
                _estateRackButtons[2 + s] = NewButton(racks, Loc.T("estate.sell", count), () => Runner.Enqueue(Command.SellRacks(count)));
            }
            _estateTrainButton = NewButton(racks, Loc.T("estate.training_run"), () => Runner.Enqueue(Command.TrainingRun()));

            Label vault = Text(scroll, Loc.T("estate.the_vault_precious_resources"));
            vault.style.unityFontStyleAndWeight = FontStyle.Bold;
            vault.style.marginTop = 8;
            vault.style.marginBottom = 4;
            _estateVaultSummary = Text(scroll, "");
            _estateVaultSummary.style.whiteSpace = WhiteSpace.Normal;
            _estateVaultSummary.style.marginBottom = 4;
            _estateVault = new VisualElement();
            scroll.Add(_estateVault);
        }

        private void ToggleEstate()
        {
            bool show = _estatePanel.style.display == DisplayStyle.None;
            _estatePanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show && Runner.Sim != null) RefreshEstate(Runner.Sim);
        }

        private bool EstatePanelOpen { get { return _estatePanel != null && _estatePanel.style.display != DisplayStyle.None; } }

        private static VisualElement EstateRow(VisualElement parent, out Label text)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 6;
            text = Text(row, "");
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.flexGrow = 1;
            text.style.flexShrink = 1;
            parent.Add(row);
            return row;
        }

        /// <summary>One row a precious resource (Formulas.md 71): the day's prices, what is held, and buttons to buy or sell one or ten units.</summary>
        private void RefreshEstateVault(TowerSim sim)
        {
            _estateVaultSummary.text = EstateText.VaultSummary(sim);
            IReadOnlyList<HoldingDef> kinds = sim.Blueprints.Precious;
            bool same = kinds.Count == _estateVaultIds.Count;
            for (int i = 0; same && i < kinds.Count; i++) same = kinds[i].Id == _estateVaultIds[i];
            if (!same)
            {
                _estateVault.Clear();
                _estateVaultIds.Clear();
                _estateVaultText.Clear();
                _estateVaultButtons.Clear();
                for (int i = 0; i < kinds.Count; i++)
                {
                    string id = kinds[i].Id;
                    Label text;
                    VisualElement row = EstateRow(_estateVault, out text);
                    // Four buttons a row, in this order: buy 1, buy 10, sell 1, sell 10.
                    for (int s = 0; s < VaultSteps.Length; s++)
                    {
                        int units = VaultSteps[s];
                        Button buy = NewButton(row, Loc.T("estate.buy", units), () => Runner.Enqueue(Command.BuyPrecious(id, units)));
                        buy.style.flexShrink = 0;
                        _estateVaultButtons.Add(buy);
                    }
                    for (int s = 0; s < VaultSteps.Length; s++)
                    {
                        int units = VaultSteps[s];
                        Button sell = NewButton(row, Loc.T("estate.sell", units), () => Runner.Enqueue(Command.SellPrecious(id, units)));
                        sell.style.flexShrink = 0;
                        _estateVaultButtons.Add(sell);
                    }
                    _estateVaultIds.Add(id);
                    _estateVaultText.Add(text);
                }
            }
            for (int i = 0; i < kinds.Count; i++)
            {
                string id = kinds[i].Id;
                RejectReason one = sim.Validate(Command.BuyPrecious(id, 1));
                _text.Length = 0;
                _text.Append(EstateText.PreciousLine(sim, kinds[i]));
                string why = EstateText.WhyNotPrecious(sim, one);
                if (why.Length > 0) _text.Append('\n').Append(why).Append('.');
                _estateVaultText[i].text = _text.ToString();
                int held = sim.PreciousUnits(id);
                for (int s = 0; s < VaultSteps.Length; s++)
                {
                    _estateVaultButtons[i * 4 + s].SetEnabled(sim.Validate(Command.BuyPrecious(id, VaultSteps[s])) == RejectReason.None);
                    _estateVaultButtons[i * 4 + 2 + s].SetEnabled(held >= VaultSteps[s]);
                }
            }
        }

        private void RefreshEstate(TowerSim sim)
        {
            _estateSummary.text = EstateText.Summary(sim);

            // The lots of the day: rows are made again only when the list itself changes (a new day, or a lot bought).
            sim.LotsToday(_estateLotDefs);
            bool same = _estateLotDefs.Count == _estateLotIds.Count;
            for (int i = 0; same && i < _estateLotDefs.Count; i++) same = _estateLotDefs[i].Id == _estateLotIds[i];
            if (!same)
            {
                _estateLots.Clear();
                _estateLotIds.Clear();
                _estateLotText.Clear();
                _estateLotButtons.Clear();
                for (int i = 0; i < _estateLotDefs.Count; i++)
                {
                    string id = _estateLotDefs[i].Id;
                    Label text;
                    VisualElement row = EstateRow(_estateLots, out text);
                    Button buy = NewButton(row, Loc.T("estate.buy_2"), () => Runner.Enqueue(Command.BuyLot(id)));
                    buy.style.flexShrink = 0;
                    _estateLotIds.Add(id);
                    _estateLotText.Add(text);
                    _estateLotButtons.Add(buy);
                }
            }
            _estateNoLots.style.display = _estateLotDefs.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < _estateLotDefs.Count; i++)
            {
                _estateLotText[i].text = EstateText.LotLine(sim, _estateLotDefs[i]);
                _estateLotButtons[i].SetEnabled(sim.Validate(Command.BuyLot(_estateLotDefs[i].Id)) == RejectReason.None);
            }

            RefreshEstateVault(sim);
            string whyNoRacks = EstateText.WhyNotRacks(sim, sim.Validate(Command.BuyRacks(1)));
            _estateCompute.text = EstateText.ComputeSummary(sim) + (whyNoRacks.Length > 0 && sim.RackCapacity > 0 ? "\n" + whyNoRacks + "." : "");
            for (int s = 0; s < VaultSteps.Length; s++)
            {
                _estateRackButtons[s].SetEnabled(sim.Validate(Command.BuyRacks(VaultSteps[s])) == RejectReason.None);
                _estateRackButtons[2 + s].SetEnabled(sim.Validate(Command.SellRacks(VaultSteps[s])) == RejectReason.None);
            }
            _estateTrainButton.SetEnabled(sim.Validate(Command.TrainingRun()) == RejectReason.None);
            IReadOnlyList<HoldingDef> madeToOrder = sim.Blueprints.MadeToOrder;
            _estateMadeSummary.text = EstateText.CommissionSummary(sim);
            if (_estateMadeText.Count != madeToOrder.Count)
            {
                _estateMade.Clear();
                _estateMadeText.Clear();
                _estateMadeOrder.Clear();
                _estateMadeCancel.Clear();
                for (int i = 0; i < madeToOrder.Count; i++)
                {
                    string id = madeToOrder[i].Id;
                    Label text;
                    VisualElement row = EstateRow(_estateMade, out text);
                    Button order = NewButton(row, Loc.T("estate.order"), () => Runner.Enqueue(Command.Commission(id)));
                    Button cancel = NewButton(row, Loc.T("estate.call_off"), () => Runner.Enqueue(Command.CancelCommission(id)));
                    order.style.flexShrink = 0;
                    cancel.style.flexShrink = 0;
                    _estateMadeText.Add(text);
                    _estateMadeOrder.Add(order);
                    _estateMadeCancel.Add(cancel);
                }
            }
            for (int i = 0; i < madeToOrder.Count; i++)
            {
                _estateMadeText[i].text = EstateText.CommissionLine(sim, madeToOrder[i]);
                bool onOrder = sim.Validate(Command.CancelCommission(madeToOrder[i].Id)) == RejectReason.None;
                _estateMadeOrder[i].SetEnabled(sim.Validate(Command.Commission(madeToOrder[i].Id)) == RejectReason.None);
                _estateMadeCancel[i].style.display = onOrder ? DisplayStyle.Flex : DisplayStyle.None;
                _estateMadeOrder[i].style.display = onOrder ? DisplayStyle.None : DisplayStyle.Flex;
            }
            string whyNoBonds = EstateText.WhyNotBonds(sim, sim.Validate(Command.BuyBonds(CreditSteps[0])));
            _estateBroker.text = EstateText.BrokerSummary(sim) + (whyNoBonds.Length > 0 && sim.Brokerages > 0 ? "\n" + whyNoBonds + "." : "");
            for (int s = 0; s < CreditSteps.Length; s++)
            {
                _estateBondButtons[s].SetEnabled(sim.Validate(Command.BuyBonds(CreditSteps[s])) == RejectReason.None);
                _estateBondButtons[2 + s].SetEnabled(sim.Validate(Command.SellBonds(CreditSteps[s])) == RejectReason.None);
            }
            RejectReason draw = sim.Validate(Command.Borrow(CreditSteps[0]));
            string whyNot = EstateText.WhyNotCredit(sim, draw, true);
            _estateBank.text = EstateText.BankSummary(sim) + (whyNot.Length > 0 && sim.BankBranches > 0 ? "\n" + whyNot + "." : "");
            for (int s = 0; s < CreditSteps.Length; s++)
            {
                _estateCreditButtons[s].SetEnabled(sim.Validate(Command.Borrow(CreditSteps[s])) == RejectReason.None);
                _estateCreditButtons[2 + s].SetEnabled(sim.Validate(Command.Repay(CreditSteps[s])) == RejectReason.None);
            }

            // What is held, in the order it was bought.
            List<HeldPiece> pieces = sim.State.Estate.Pieces;
            same = pieces.Count == _estateHeldIds.Count;
            for (int i = 0; same && i < pieces.Count; i++) same = pieces[i].Id == _estateHeldIds[i];
            if (!same)
            {
                _estateHeld.Clear();
                _estateHeldIds.Clear();
                _estateHeldText.Clear();
                for (int i = 0; i < pieces.Count; i++)
                {
                    string id = pieces[i].Id;
                    Label text;
                    VisualElement row = EstateRow(_estateHeld, out text);
                    Button sell = NewButton(row, Loc.T("estate.sell_2"), () => Runner.Enqueue(Command.SellHolding(id)));
                    sell.style.flexShrink = 0;
                    _estateHeldIds.Add(id);
                    _estateHeldText.Add(text);
                }
            }
            _estateNoneHeld.style.display = pieces.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < pieces.Count; i++)
            {
                HoldingDef piece;
                if (!sim.Blueprints.TryGetHolding(pieces[i].Id, out piece)) { _estateHeldText[i].text = pieces[i].Id; continue; }
                _estateHeldText[i].text = EstateText.HeldLine(sim, pieces[i], piece);
                _estateHeldText[i].style.color = sim.RoomShowing(piece) != null ? Gain : Color.white;
            }
        }
    }
}
