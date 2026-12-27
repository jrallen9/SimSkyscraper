using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The budget window: one column each for today so far, yesterday and the total of the days the
    /// ledger still keeps, with a row per kind of income and cost. It only reads the ledger the
    /// simulation already keeps, and refreshes on the tick while it is open.
    /// </summary>
    public sealed partial class Hud
    {
        private const int BudgetColumns = 3;
        private readonly string[] BudgetColumnNames = { Loc.T("budget.today_so_far"), Loc.T("budget.yesterday"), Loc.T("budget.all_kept_days") };
        private static readonly Color Gain = new Color(0.45f, 0.85f, 0.5f, 1f);
        private static readonly Color Loss = new Color(0.95f, 0.45f, 0.4f, 1f);
        private static readonly Color Neutral = new Color(0.8f, 0.82f, 0.87f, 1f);

        private struct BudgetRow { public string Label; public LedgerCategory Category; public bool IsNet, IsStart, IsEnd; }
        private readonly BudgetRow[] BudgetRows =
        {
            new BudgetRow { Label = Loc.T("budget.income_rent"), Category = LedgerCategory.Rent },
            new BudgetRow { Label = Loc.T("budget.income_business_levy"), Category = LedgerCategory.BusinessLevy },
            new BudgetRow { Label = Loc.T("budget.income_goods_and_meals_sold"), Category = LedgerCategory.GoodsSales },
            new BudgetRow { Label = Loc.T("budget.income_export_handling"), Category = LedgerCategory.ExportFees },
            new BudgetRow { Label = Loc.T("budget.income_maintenance_fee"), Category = LedgerCategory.MaintenanceFee },
            new BudgetRow { Label = Loc.T("budget.income_security_fee"), Category = LedgerCategory.SecurityFee },
            new BudgetRow { Label = Loc.T("budget.income_parking_fee"), Category = LedgerCategory.ParkingFee },
            new BudgetRow { Label = Loc.T("budget.income_transit_and_landing_fees"), Category = LedgerCategory.TransitFares },
            new BudgetRow { Label = Loc.T("budget.income_coupons_and_dividends"), Category = LedgerCategory.Investments },
            new BudgetRow { Label = Loc.T("budget.income_compute_sold"), Category = LedgerCategory.ComputeSales },
            new BudgetRow { Label = Loc.T("budget.room_upkeep"), Category = LedgerCategory.Upkeep },
            new BudgetRow { Label = Loc.T("budget.clinic_kitchen_and_fleet_supplies"), Category = LedgerCategory.FacilitySupplies },
            new BudgetRow { Label = Loc.T("budget.waste_taken_away"), Category = LedgerCategory.WasteDisposal },
            new BudgetRow { Label = Loc.T("budget.repairs"), Category = LedgerCategory.Repairs },
            new BudgetRow { Label = Loc.T("budget.incidents"), Category = LedgerCategory.Incidents },
            new BudgetRow { Label = Loc.T("budget.elevators_and_stairs_upkeep"), Category = LedgerCategory.TransportUpkeep },
            new BudgetRow { Label = Loc.T("budget.schedule_surcharge"), Category = LedgerCategory.ScheduleSurcharge },
            new BudgetRow { Label = Loc.T("budget.structure_upkeep"), Category = LedgerCategory.StructuralUpkeep },
            new BudgetRow { Label = Loc.T("budget.charter_fee_to", Setting.CharterBody), Category = LedgerCategory.CharterFee },
            new BudgetRow { Label = Loc.T("budget.construction"), Category = LedgerCategory.Construction },
            new BudgetRow { Label = Loc.T("budget.policies"), Category = LedgerCategory.Policies },
            new BudgetRow { Label = Loc.T("budget.holdings_insurance_and_keeping"), Category = LedgerCategory.Carrying },
            new BudgetRow { Label = Loc.T("budget.interest"), Category = LedgerCategory.Interest },
            new BudgetRow { Label = Loc.T("budget.receivership_loan_lent_repaid"), Category = LedgerCategory.Loan },
            new BudgetRow { Label = Loc.T("budget.holdings_bought_and_sold_not_income"), Category = LedgerCategory.Holdings },
            new BudgetRow { Label = Loc.T("budget.bank_credit_drawn_and_repaid_not"), Category = LedgerCategory.Credit },
            new BudgetRow { Label = Loc.T("budget.debug_cash"), Category = LedgerCategory.Debug },
            new BudgetRow { Label = Loc.T("budget.net_for_the_period"), IsNet = true },
            new BudgetRow { Label = Loc.T("budget.balance_at_start"), IsStart = true },
            new BudgetRow { Label = Loc.T("budget.balance_at_end"), IsEnd = true },
        };

        private readonly Slider[] _levySliders = new Slider[4];
        private readonly VisualElement[] _levyRows = new VisualElement[4];
        private static readonly LocList LevyNames = new LocList("budget.levy_on_sales", "budget.levy_on_goods", "budget.levy_on_services", "budget.levy_on_subscriptions");
        private static readonly LocList LevyHints = new LocList(
            "budget.a_share_of_what_shops_take",
            "budget.a_share_of_what_makers_of",
            "budget.a_share_of_what_offices_that",
            "budget.a_share_of_what_subscription_businesses");

        private VisualElement _budget, _levyWindow;
        private readonly Toggle[] _feeToggles = new Toggle[FeeKinds.Count];
        private readonly VisualElement[] _feeRows = new VisualElement[FeeKinds.Count];
        private static readonly LocList FeeNames = new LocList("budget.maintenance_fee", "budget.security_fee", "budget.parking_fee");
        private static readonly LocList FeeHints = new LocList(
            "budget.tenants_pay_a_share_of_their",
            "budget.tenants_pay_a_share_of_their_2",
            "budget.everyone_who_comes_in_through_a");
        private readonly Toggle[] _policyToggles = new Toggle[PolicyKinds.Count];
        private readonly Label[] _policyNotes = new Label[PolicyKinds.Count];
        /// <summary>Sector focus (Formulas.md 56): one button for each sector, in SectorKind order, with None first.</summary>
        private static readonly SectorKind[] FocusChoices =
        {
            SectorKind.None, SectorKind.Construction, SectorKind.CivilEngineering, SectorKind.Software, SectorKind.Marketing,
            SectorKind.Laboratory, SectorKind.MedicalDevices, SectorKind.Automotive, SectorKind.Repair, SectorKind.Finance,
        };
        private readonly Button[] _focusButtons = new Button[FocusChoices.Length];
        private Label _focusNote;
        private static readonly LocList PolicyNames = new LocList("budget.free_transit_passes", "budget.recycling", "budget.training_grant", "budget.rent_control");
        private static readonly LocList PolicyHints = new LocList(
            "budget.nobody_pays_a_fare_at_your",
            "budget.sorting_and_reuse_on_every_let",
            "budget.courses_for_residents_more_of_them",
            "budget.homes_are_let_below_the_going");
        private Label[,] _budgetCells;
        private Label _budgetNote;

        private void ToggleBudget()
        {
            bool show = _budget.style.display == DisplayStyle.None;
            _budget.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show && _levyWindow != null) _levyWindow.style.display = DisplayStyle.None;
            if (show && Runner.Sim != null) RefreshBudget(Runner.Sim);
        }

        private void BuildBudget(VisualElement root)
        {
            _budget = new VisualElement();
            _budget.style.position = Position.Absolute;
            _budget.style.top = 56;
            _budget.style.left = 250;
            _budget.style.backgroundColor = Window;
            _budget.style.paddingLeft = _budget.style.paddingRight = 12;
            _budget.style.paddingTop = _budget.style.paddingBottom = 8;
            _budget.style.display = DisplayStyle.None;
            root.Add(_budget);
            // Keep the window inside the screen: it scrolls when the screen is too short (WXGA is 768 to 800 high).
            root.RegisterCallback<GeometryChangedEvent>(evt => _budget.style.maxHeight = Mathf.Max(200f, evt.newRect.height - 56f - 34f));

            var title = new VisualElement();
            title.style.flexDirection = FlexDirection.Row;
            title.style.justifyContent = Justify.SpaceBetween;
            title.style.alignItems = Align.Center;
            Label heading = Text(title, Loc.T("budget.budget"));
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            NewButton(title, Loc.T("budget.close"), () => ToggleBudget());
            _budget.Add(title);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexShrink = 1;
            _budget.Add(scroll);
            VisualElement body = scroll.contentContainer;

            _budgetCells = new Label[BudgetRows.Length + 1, BudgetColumns + 1];
            for (int r = 0; r <= BudgetRows.Length; r++)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                if (r == BudgetRows.Length - 2 || r == BudgetRows.Length - 1) row.style.borderTopWidth = r == BudgetRows.Length - 2 ? 1 : 0;
                row.style.borderTopColor = Neutral;
                body.Add(row);
                for (int c = 0; c <= BudgetColumns; c++)
                {
                    Label cell = Text(row, r == 0 ? (c == 0 ? "" : BudgetColumnNames[c - 1]) : c == 0 ? BudgetRows[r - 1].Label : "");
                    cell.style.width = c == 0 ? 210 : 110;
                    if (c == 0 && r > 0 && BudgetRows[r - 1].Category == LedgerCategory.BusinessLevy && !BudgetRows[r - 1].IsNet)
                    {
                        // A stacked coin icon to the left of the label opens the levies and fees window.
                        var coin = new Button(ToggleLevyWindow) { tooltip = Loc.T("budget.management_levies_fees") };
                        coin.style.width = coin.style.height = 22;
                        coin.style.marginLeft = coin.style.marginRight = coin.style.marginTop = coin.style.marginBottom = 0;
                        coin.style.paddingLeft = coin.style.paddingRight = coin.style.paddingTop = coin.style.paddingBottom = 0;
                        coin.style.backgroundColor = Idle;
                        coin.generateVisualContent += DrawCoinStack;
                        row.Insert(0, coin);
                        cell.style.width = 210 - 26;
                    }
                    cell.style.unityTextAlign = c == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                    cell.style.marginRight = 6;
                    _budgetCells[r, c] = cell;
                }
            }
            BuildLedgerCharts(body);
            BuildLevyWindow(root);
            _budgetNote = Text(body, "");
            _budgetNote.style.marginTop = 6;
            _budgetNote.style.fontSize = 11;
            _budgetNote.style.whiteSpace = WhiteSpace.Normal;
            _budgetNote.style.maxWidth = 210 + 3 * 116;
        }

        private void ToggleLevyWindow()
        {
            bool show = _levyWindow.style.display == DisplayStyle.None;
            _levyWindow.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show && Runner.Sim != null) { RefreshLevySliders(Runner.Sim); RefreshFeeToggles(Runner.Sim); RefreshPolicyToggles(Runner.Sim); RefreshFocusChoice(Runner.Sim); }
        }

        private static void Ellipse(Painter2D p, float cx, float cy, float rx, float ry)
        {
            const float k = 0.5523f;
            p.MoveTo(new Vector2(cx + rx, cy));
            p.BezierCurveTo(new Vector2(cx + rx, cy + k * ry), new Vector2(cx + k * rx, cy + ry), new Vector2(cx, cy + ry));
            p.BezierCurveTo(new Vector2(cx - k * rx, cy + ry), new Vector2(cx - rx, cy + k * ry), new Vector2(cx - rx, cy));
            p.BezierCurveTo(new Vector2(cx - rx, cy - k * ry), new Vector2(cx - k * rx, cy - ry), new Vector2(cx, cy - ry));
            p.BezierCurveTo(new Vector2(cx + k * rx, cy - ry), new Vector2(cx + rx, cy - k * ry), new Vector2(cx + rx, cy));
        }

        private static void DrawCoinStack(MeshGenerationContext ctx)
        {
            Painter2D p = ctx.painter2D;
            for (int i = 0; i < 3; i++)
            {
                p.BeginPath();
                Ellipse(p, 11f, 15f - i * 4f, 7f, 3f);
                p.ClosePath();
                p.fillColor = new Color(0.95f, 0.78f, 0.25f, 1f);
                p.strokeColor = new Color(0.45f, 0.3f, 0.05f, 1f);
                p.lineWidth = 1.2f;
                p.Fill();
                p.Stroke();
            }
        }

        /// <summary>The Management Levies and Fees window: one slider per kind of business income the tower levies (Formulas.md 29). Goods and subscriptions show only once a room uses them. The fee tick boxes sit below the sliders (Formulas.md 45).</summary>
        private void BuildLevyWindow(VisualElement root)
        {
            _levyWindow = new VisualElement();
            _levyWindow.style.position = Position.Absolute;
            _levyWindow.style.top = 80;
            _levyWindow.style.left = 290;
            _levyWindow.style.backgroundColor = Window;
            _levyWindow.style.paddingLeft = _levyWindow.style.paddingRight = 12;
            _levyWindow.style.paddingTop = _levyWindow.style.paddingBottom = 8;
            _levyWindow.style.display = DisplayStyle.None;
            root.Add(_levyWindow);
            root.RegisterCallback<GeometryChangedEvent>(evt => _levyWindow.style.maxHeight = Mathf.Max(200f, evt.newRect.height - 80f - 34f));
            var title = new VisualElement();
            title.style.flexDirection = FlexDirection.Row;
            title.style.justifyContent = Justify.SpaceBetween;
            title.style.alignItems = Align.Center;
            Label heading = Text(title, Loc.T("budget.management_levies_fees"));
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            NewButton(title, Loc.T("budget.close"), () => ToggleLevyWindow());
            _levyWindow.Add(title);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexShrink = 1;
            _levyWindow.Add(scroll);
            VisualElement parent = scroll.contentContainer;
            for (int k = 0; k < _levySliders.Length; k++)
            {
                int kind = k;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Column;
                parent.Add(row);
                _levyRows[k] = row;
                var slider = new Slider(LevyNames[k], 0f, 0.3f);
                slider.style.width = 440;
                slider.RegisterValueChangedCallback(evt => { if (Runner != null) Runner.Enqueue(Command.SetLevyRate((LevyKind)kind, evt.newValue)); });
                row.Add(slider);
                _levySliders[k] = slider;
                Label hint = Text(row, LevyHints[k]);
                hint.style.fontSize = 11;
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.maxWidth = 440;
            }

            Label feeHeading = Text(parent, Loc.T("budget.fees"));
            feeHeading.style.unityFontStyleAndWeight = FontStyle.Bold;
            feeHeading.style.marginTop = 8;
            for (int k = 0; k < FeeKinds.Count; k++)
            {
                FeeKind fee = (FeeKind)k;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Column;
                parent.Add(row);
                _feeRows[k] = row;
                var toggle = new Toggle(FeeNames[k]);
                toggle.RegisterValueChangedCallback(evt => { if (Runner != null) Runner.Enqueue(Command.SetFee(fee, evt.newValue)); });
                row.Add(toggle);
                _feeToggles[k] = toggle;
                Label hint = Text(row, FeeHints[k]);
                hint.style.fontSize = 11;
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.maxWidth = 440;
            }
            BuildPolicyToggles(parent);
            BuildFocusChoice(parent);
        }

        private void BuildFocusChoice(VisualElement parent)
        {
            Label heading = Text(parent, Loc.T("budget.sector_focus"));
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.marginTop = 8;
            Label hint = Text(parent, Loc.T("budget.lead_with_one_sector_its_businesses"));
            hint.style.fontSize = 11;
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.maxWidth = 440;
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.maxWidth = 440;
            parent.Add(row);
            for (int k = 0; k < FocusChoices.Length; k++)
            {
                SectorKind sector = FocusChoices[k];
                var button = new Button(() => { if (Runner != null) Runner.Enqueue(Command.SetFocus(sector)); });
                button.text = sector == SectorKind.None ? Loc.T("budget.no_focus") : SectorName(sector);
                button.style.fontSize = 11;
                row.Add(button);
                _focusButtons[k] = button;
            }
            _focusNote = Text(parent, "");
            _focusNote.style.fontSize = 11;
            _focusNote.style.whiteSpace = WhiteSpace.Normal;
            _focusNote.style.maxWidth = 440;
        }

        /// <summary>The focus, what it gives today and what it will give, and which sectors the tower has to choose from (Formulas.md 56).</summary>
        private void RefreshFocusChoice(TowerSim sim)
        {
            if (_focusNote == null) return;
            BalanceDef b = sim.Balance;
            FocusState focus = sim.State.Economy.Focus;
            for (int k = 0; k < FocusChoices.Length; k++)
            {
                SectorKind sector = FocusChoices[k];
                // A sector shows once the tower has a business of it, so the player is not offered a focus with nothing behind it.
                bool present = sector == SectorKind.None || sector == focus.Sector;
                if (!present)
                    foreach (RoomState room in sim.State.Rooms)
                        if (room.Def.Sector == sector) { present = true; break; }
                _focusButtons[k].style.display = present ? DisplayStyle.Flex : DisplayStyle.None;
                _focusButtons[k].style.unityFontStyleAndWeight = sector == focus.Sector ? FontStyle.Bold : FontStyle.Normal;
            }
            if (focus.Sector == SectorKind.None)
            {
                _focusNote.text = Loc.T("budget.no_focus_chosen_a_focus_is", SignedPercent(b.FocusBonusMax), SignedPercent(b.FocusRentPremium), b.FocusRampDays);
                _focusNote.style.color = Neutral;
                return;
            }
            SectorKind linked = sim.FocusLinkedSector;
            float bonus = sim.FocusBonus;
            _focusNote.text = Loc.T("budget.focus_day_of_revenue_now_at", SectorName(focus.Sector), focus.Days, b.FocusRampDays, SignedPercent(bonus), SignedPercent(b.FocusBonusMax), SignedPercent(sim.FocusRentPremiumOf(focus.Sector)), (linked != SectorKind.None ? Loc.T("budget.gains", SectorName(linked), SignedPercent(bonus * b.FocusLinkedShare)) : ""), SignedPercent(-bonus * b.FocusOtherCut), (focus.Days == 0 ? Loc.T("budget.days_count_while_a_business_of") : Loc.T("budget.changing_focus_loses_this")));
            _focusNote.style.color = bonus > 0f ? Gain : Neutral;
        }

        private void BuildPolicyToggles(VisualElement parent)
        {
            Label heading = Text(parent, Loc.T("budget.policies"));
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.marginTop = 8;
            for (int k = 0; k < PolicyKinds.Count; k++)
            {
                PolicyKind policy = (PolicyKind)k;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Column;
                parent.Add(row);
                var toggle = new Toggle(PolicyNames[k]);
                toggle.RegisterValueChangedCallback(evt => { if (Runner != null) Runner.Enqueue(Command.SetPolicy(policy, evt.newValue)); });
                row.Add(toggle);
                _policyToggles[k] = toggle;
                Label hint = Text(row, PolicyHints[k]);
                hint.style.fontSize = 11;
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.maxWidth = 440;
                Label note = Text(row, "");
                note.style.fontSize = 11;
                note.style.whiteSpace = WhiteSpace.Normal;
                note.style.maxWidth = 440;
                _policyNotes[k] = note;
            }
        }

        /// <summary>Each policy with its switch, what it costs and what it changes, in the tower's own numbers (Formulas.md 55).</summary>
        private void RefreshPolicyToggles(TowerSim sim)
        {
            BalanceDef b = sim.Balance;
            for (int k = 0; k < PolicyKinds.Count; k++)
            {
                bool on = sim.State.Economy.PoliciesOn[k];
                _policyToggles[k].SetValueWithoutNotify(on);
                long cost = sim.State.Economy.PolicyCost[k];
                string price;
                switch ((PolicyKind)k)
                {
                    case PolicyKind.FreeTransit: price = StationNote(sim, b); break;
                    case PolicyKind.Recycling: price = Loc.T("budget.a_day_for_each_let_room", b.RecyclingCostPerRoom.ToString("N0"), SignedPercent(-b.RecyclingWasteCut)); break;
                    case PolicyKind.TrainingGrant: price = Loc.T("budget.a_day_for_each_working_resident", b.TrainingCostPerWorker.ToString("N0"), SignedPercent(b.TrainingSkillGain)); break;
                    default: price = Loc.T("budget.home_rent_demand_for_homes_rises", SignedPercent(-b.RentControlCut)); break;
                }
                _policyNotes[k].text = price + (on ? (k == (int)PolicyKind.RentControl ? Loc.T("budget.rent_not_taken_yesterday") : k == (int)PolicyKind.FreeTransit ? Loc.T("budget.fares_not_taken_yesterday") : Loc.T("budget.cost_yesterday")) + cost.ToString("N0") : "");
                _policyNotes[k].style.color = on ? Loss : Neutral;
            }
        }

        /// <summary>What free transit gives up and gains at the tower's stations, or that it has none to act on (Formulas.md 57).</summary>
        private static string StationNote(TowerSim sim, BalanceDef b)
        {
            long fare = 0;
            foreach (RoomState room in sim.State.Rooms) if (room.Def.FarePerUse > fare) fare = room.Def.FarePerUse;
            if (fare <= 0) return Loc.T("budget.needs_a_station_an_air_taxi");
            return Loc.T("budget.gives_up_the_fare_or_landing", fare.ToString("N0"), SignedPercent(b.FreeTransitPoolGain));
        }

        private void RefreshLevySliders(TowerSim sim)
        {
            for (int k = 0; k < _levySliders.Length; k++)
            {
                bool used = k == (int)LevyKind.Sales || k == (int)LevyKind.Services;
                if (!used)
                    foreach (RoomState room in sim.State.Rooms)
                        if ((int)room.Def.LevyKind == k && (room.Def.RevenuePerStaff > 0 || room.Def.SpendPerVisit > 0)) { used = true; break; }
                _levyRows[k].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                _levySliders[k].highValue = sim.Balance.LevyRateMax;
                _levySliders[k].label = LevyNames[k] + " " + Percent(sim.State.Economy.LevyRates[k]);
                _levySliders[k].SetValueWithoutNotify(sim.State.Economy.LevyRates[k]);
            }
        }

        /// <summary>A fee shows once the facility that provides its service exists, so the player is not offered a charge for nothing.</summary>
        private void RefreshFeeToggles(TowerSim sim)
        {
            for (int k = 0; k < FeeKinds.Count; k++)
            {
                bool service = FeeKinds.IsServiceFee((FeeKind)k);
                bool offered = sim.State.Economy.FeesOn[k];
                if (!offered)
                    foreach (RoomState room in sim.State.Rooms)
                        if (service ? room.Def.ProvidesService && room.Def.Service == FeeKinds.Service((FeeKind)k) : room.Def.FeePerUse > 0) { offered = true; break; }
                _feeRows[k].style.display = offered ? DisplayStyle.Flex : DisplayStyle.None;
                _feeToggles[k].SetValueWithoutNotify(sim.State.Economy.FeesOn[k]);
            }
        }

        private static LedgerDay FindDay(TowerSim sim, int day)
        {
            var days = sim.State.Economy.LedgerDays;
            for (int i = days.Count - 1; i >= 0; i--) if (days[i].Day == day) return days[i];
            return null;
        }

        private static void SetMoney(Label cell, long value, bool colour)
        {
            cell.text = value.ToString("N0");
            cell.style.color = !colour || value == 0 ? Neutral : value > 0 ? Gain : Loss;
        }

        private void RefreshBudget(TowerSim sim)
        {
            var economy = sim.State.Economy;
            int today = sim.CurrentDay;
            var columns = new LedgerDay[BudgetColumns];
            columns[0] = FindDay(sim, today);
            columns[1] = FindDay(sim, today - 1);
            var total = new LedgerDay();
            bool any = false;
            foreach (LedgerDay d in economy.LedgerDays)
            {
                if (!any) { total.StartBalance = d.StartBalance; any = true; }
                for (int i = 0; i < d.Amounts.Length; i++) total.Amounts[i] += d.Amounts[i];
            }
            if (!any) total.StartBalance = economy.Balance;
            columns[2] = total;

            for (int c = 0; c < BudgetColumns; c++)
            {
                LedgerDay day = columns[c];
                bool missing = day == null;
                // A day with no entry had no income or cost. Today sits at the current balance; a day that is gone shows a dash.
                bool dash = missing && c == 1;
                long net = 0;
                for (int r = 1; r <= BudgetRows.Length; r++)
                {
                    BudgetRow row = BudgetRows[r - 1];
                    Label cell = _budgetCells[r, c + 1];
                    if (dash) { cell.text = "-"; cell.style.color = Neutral; continue; }
                    if (row.IsNet) { SetMoney(cell, net, true); continue; }
                    if (row.IsStart) { SetMoney(cell, missing ? economy.Balance : day.StartBalance, false); continue; }
                    if (row.IsEnd) { SetMoney(cell, missing ? economy.Balance : c == 0 || c == 2 ? economy.Balance : day.StartBalance + net, false); continue; }
                    long amount = missing ? 0 : day.Amounts[(int)row.Category];
                    net += amount;
                    SetMoney(cell, amount, true);
                }
            }
            RefreshLedgerCharts(sim);
            RefreshLevySliders(sim);
            RefreshFeeToggles(sim);
            RefreshPolicyToggles(sim);
            RefreshFocusChoice(sim);
            _budgetNote.text = Loc.T("budget.costs_are_shown_as_negative_day", (today + 1), sim.Balance.LedgerDetailDays);
        }
    }
}
