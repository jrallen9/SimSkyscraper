using System.Collections.Generic;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The two charts under the budget table: what came in and went out each day, and the balance
    /// at the end of each day. Both read <c>sim.State.Economy.LedgerDays</c> and draw with
    /// Painter2D; axis text is ordinary labels laid over the drawing, because the painter has no text.
    /// </summary>
    public sealed partial class Hud
    {
        private const float ChartPlotWidth = 480f, ChartPlotHeight = 84f, ChartAxisWidth = 66f;
        private static readonly Color IncomeColour = new Color(0.45f, 0.85f, 0.5f, 1f);
        private static readonly Color CostColour = new Color(0.95f, 0.45f, 0.4f, 1f);
        private static readonly Color NetColour = new Color(1f, 0.85f, 0.35f, 1f);
        private static readonly Color BalanceColour = new Color(0.5f, 0.75f, 1f, 1f);
        private static readonly Color GridColour = new Color(1f, 1f, 1f, 0.18f);

        private LedgerChart _flowChart, _balanceChart;
        private readonly List<LedgerDay> _chartDays = new List<LedgerDay>();

        /// <summary>Adds both charts, with titles and a legend each, to the bottom of the budget window.</summary>
        private void BuildLedgerCharts(VisualElement parent)
        {
            Label flowTitle = Text(parent, Loc.T("charts.each_day_income_costs_and_net"));
            flowTitle.style.marginTop = 8;
            flowTitle.style.fontSize = 12;
            Legend(parent, (IncomeColour, Loc.T("charts.income_up")), (CostColour, Loc.T("charts.costs_down")), (NetColour, Loc.T("charts.net_for_the_day")));
            _flowChart = new LedgerChart(false);
            parent.Add(_flowChart);

            Label balanceTitle = Text(parent, Loc.T("charts.balance_at_the_end_of_each"));
            balanceTitle.style.marginTop = 8;
            balanceTitle.style.fontSize = 12;
            Legend(parent, (BalanceColour, Loc.T("charts.balance_the_last_point_is_now")));
            _balanceChart = new LedgerChart(true);
            parent.Add(_balanceChart);
        }

        private static void Legend(VisualElement parent, params (Color colour, string text)[] items)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            parent.Add(row);
            for (int i = 0; i < items.Length; i++)
            {
                var swatch = new VisualElement();
                swatch.style.width = 10;
                swatch.style.height = 10;
                swatch.style.marginRight = 4;
                swatch.style.backgroundColor = items[i].colour;
                row.Add(swatch);
                Label label = Text(row, items[i].text);
                label.style.fontSize = 11;
            }
        }

        /// <summary>Copies the kept days into the charts and redraws them. Cheap enough to call on every tick while the window is open.</summary>
        private void RefreshLedgerCharts(TowerSim sim)
        {
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            _chartDays.Clear();
            for (int i = 0; i < days.Count; i++) _chartDays.Add(days[i]);
            _flowChart.SetData(_chartDays);
            _balanceChart.SetData(_chartDays);
        }

        /// <summary>One chart: bars of income and costs with the net as a line, or the end-of-day balance as a line.</summary>
        private sealed class LedgerChart : VisualElement
        {
            private readonly bool _balanceMode;
            private long[] _income = new long[8], _cost = new long[8], _net = new long[8], _end = new long[8];
            private int[] _dayNumber = new int[8];
            private int _count;
            private long _min, _max;
            private readonly VisualElement _plot;
            private readonly Label _topLabel, _zeroLabel, _bottomLabel, _empty;
            private readonly List<Label> _dayLabels = new List<Label>();
            private int _lastCount = -1, _lastFirstDay = -1, _lastLastDay = -1;
            private long _lastMin = long.MinValue, _lastMax = long.MinValue;

            public LedgerChart(bool balanceMode)
            {
                _balanceMode = balanceMode;
                style.flexDirection = FlexDirection.Row;
                style.height = ChartPlotHeight + 20;
                style.marginBottom = 2;

                var axis = new VisualElement();
                axis.style.width = ChartAxisWidth;
                axis.style.height = ChartPlotHeight;
                axis.style.marginRight = 4;
                Add(axis);
                _topLabel = AxisLabel(axis);
                _zeroLabel = AxisLabel(axis);
                _bottomLabel = AxisLabel(axis);

                var column = new VisualElement();
                Add(column);
                _plot = new VisualElement();
                _plot.style.width = ChartPlotWidth;
                _plot.style.height = ChartPlotHeight;
                _plot.style.backgroundColor = new Color(0f, 0f, 0f, 0.25f);
                _plot.generateVisualContent += Draw;
                column.Add(_plot);

                _empty = new Label(Loc.T("charts.no_day_on_the_ledger_yet"));
                _empty.style.position = Position.Absolute;
                _empty.style.left = 0;
                _empty.style.right = 0;
                _empty.style.top = ChartPlotHeight / 2 - 8;
                _empty.style.unityTextAlign = TextAnchor.MiddleCenter;
                _empty.style.fontSize = 11;
                _empty.style.color = Neutral;
                _empty.pickingMode = PickingMode.Ignore;
                _plot.Add(_empty);

                var days = new VisualElement();
                days.style.width = ChartPlotWidth;
                days.style.height = 16;
                column.Add(days);
                for (int i = 0; i < 5; i++)
                {
                    var label = new Label();
                    label.style.position = Position.Absolute;
                    label.style.fontSize = 11;
                    label.style.color = Neutral;
                    label.style.width = 60;
                    label.style.marginLeft = -30;
                    label.style.unityTextAlign = TextAnchor.UpperCenter;
                    label.pickingMode = PickingMode.Ignore;
                    days.Add(label);
                    _dayLabels.Add(label);
                }
            }

            private static Label AxisLabel(VisualElement axis)
            {
                var label = new Label();
                label.style.position = Position.Absolute;
                label.style.left = 0;
                label.style.width = ChartAxisWidth;
                label.style.height = 14;
                label.style.fontSize = 11;
                label.style.color = Neutral;
                label.style.unityTextAlign = TextAnchor.MiddleRight;
                label.pickingMode = PickingMode.Ignore;
                axis.Add(label);
                return label;
            }

            /// <summary>Money on an axis, short enough for the narrow column: 1,250 stays whole, 12,500 becomes 12.5k, 1,250,000 becomes 1.25M.</summary>
            private static string Short(long value)
            {
                long a = value < 0 ? -value : value;
                if (a >= 1000000) return (value / 1000000.0).ToString("0.##") + "M";
                if (a >= 10000) return Loc.T("charts.k", (value / 1000.0).ToString("0.#"));
                return value.ToString("N0");
            }

            private void Grow()
            {
                int size = _income.Length * 2;
                System.Array.Resize(ref _income, size); System.Array.Resize(ref _cost, size);
                System.Array.Resize(ref _net, size); System.Array.Resize(ref _end, size);
                System.Array.Resize(ref _dayNumber, size);
            }

            public void SetData(List<LedgerDay> days)
            {
                _count = days.Count;
                while (_count > _income.Length) Grow();
                _min = 0; _max = 0;
                for (int i = 0; i < _count; i++)
                {
                    LedgerDay day = days[i];
                    long income = 0, cost = 0;
                    for (int c = 0; c < day.Amounts.Length; c++)
                    {
                        long amount = day.Amounts[c];
                        if (amount > 0) income += amount; else cost += amount;
                    }
                    _income[i] = income; _cost[i] = cost; _net[i] = income + cost;
                    _end[i] = day.StartBalance + income + cost;
                    _dayNumber[i] = day.Day + 1;
                    if (_balanceMode)
                    {
                        if (i == 0 || _end[i] < _min) _min = _end[i];
                        if (i == 0 || _end[i] > _max) _max = _end[i];
                    }
                    else
                    {
                        if (income > _max) _max = income;
                        if (cost < _min) _min = cost;
                        if (_net[i] > _max) _max = _net[i];
                        if (_net[i] < _min) _min = _net[i];
                    }
                }
                // A flat series still needs a range to draw in.
                if (_max == _min) { _max = _min + 1; if (!_balanceMode) _min = _max - 2; }

                // Axis text only changes when the data does, so the labels are not rebuilt on every tick.
                int first = _count > 0 ? _dayNumber[0] : -1, last = _count > 0 ? _dayNumber[_count - 1] : -1;
                if (_count != _lastCount || first != _lastFirstDay || last != _lastLastDay || _min != _lastMin || _max != _lastMax)
                {
                    _lastCount = _count; _lastFirstDay = first; _lastLastDay = last; _lastMin = _min; _lastMax = _max;
                    UpdateLabels();
                }
                _plot.MarkDirtyRepaint();
            }

            private float Y(long value) { return ChartPlotHeight - (float)(value - _min) / (_max - _min) * ChartPlotHeight; }

            private void UpdateLabels()
            {
                _empty.style.display = _count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                bool data = _count > 0;
                _topLabel.style.display = _bottomLabel.style.display = data ? DisplayStyle.Flex : DisplayStyle.None;
                _topLabel.text = Short(_max);
                _topLabel.style.top = -2;
                _bottomLabel.text = Short(_min);
                _bottomLabel.style.top = ChartPlotHeight - 12;
                // A zero line is only worth naming when it sits clear of the two end labels.
                float zeroY = Y(0);
                bool showZero = data && _min < 0 && _max > 0 && zeroY > 14 && zeroY < ChartPlotHeight - 14;
                _zeroLabel.style.display = showZero ? DisplayStyle.Flex : DisplayStyle.None;
                if (showZero) { _zeroLabel.text = "0"; _zeroLabel.style.top = zeroY - 7; }

                // Up to five day numbers, evenly by slot, always including the first and the last.
                int labels = Mathf.Min(5, _count);
                for (int i = 0; i < _dayLabels.Count; i++)
                {
                    Label label = _dayLabels[i];
                    if (i >= labels) { label.style.display = DisplayStyle.None; continue; }
                    int slot = labels == 1 ? 0 : Mathf.RoundToInt(i * (_count - 1) / (float)(labels - 1));
                    label.style.display = DisplayStyle.Flex;
                    label.text = Loc.T("charts.day", _dayNumber[slot]);
                    label.style.left = SlotCentre(slot);
                }
            }

            private float SlotWidth() { return ChartPlotWidth / Mathf.Max(1, _count); }
            private float SlotCentre(int slot) { return (slot + 0.5f) * SlotWidth(); }

            private void Draw(MeshGenerationContext mgc)
            {
                Painter2D p = mgc.painter2D;
                p.lineWidth = 1f;
                if (_count == 0) return;

                // Gridlines at the top, the bottom and, for a series that crosses zero, at zero.
                p.strokeColor = GridColour;
                Line(p, 0, 0.5f, ChartPlotWidth, 0.5f);
                Line(p, 0, ChartPlotHeight - 0.5f, ChartPlotWidth, ChartPlotHeight - 0.5f);
                if (_min < 0 && _max > 0) Line(p, 0, Y(0), ChartPlotWidth, Y(0));

                float slot = SlotWidth();
                if (_balanceMode)
                {
                    DrawLine(p, _end, BalanceColour);
                    return;
                }
                float barWidth = Mathf.Clamp(slot * 0.62f, 2f, 40f);
                float zero = Y(0);
                for (int i = 0; i < _count; i++)
                {
                    float x = SlotCentre(i) - barWidth * 0.5f;
                    if (_income[i] > 0) Rect(p, x, Y(_income[i]), barWidth, zero - Y(_income[i]), IncomeColour);
                    if (_cost[i] < 0) Rect(p, x, zero, barWidth, Y(_cost[i]) - zero, CostColour);
                }
                DrawLine(p, _net, NetColour);
            }

            private static void Line(Painter2D p, float x0, float y0, float x1, float y1)
            {
                p.BeginPath(); p.MoveTo(new Vector2(x0, y0)); p.LineTo(new Vector2(x1, y1)); p.Stroke();
            }

            private static void Rect(Painter2D p, float x, float y, float w, float h, Color colour)
            {
                if (h < 1f) { y -= (1f - h) * 0.5f; h = 1f; }
                p.fillColor = colour;
                p.BeginPath();
                p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h));
                p.ClosePath();
                p.Fill();
            }

            /// <summary>A line through one value per day with a dot on each, so a single day still shows as a mark.</summary>
            private void DrawLine(Painter2D p, long[] values, Color colour)
            {
                p.strokeColor = colour;
                p.lineWidth = 2f;
                if (_count > 1)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(SlotCentre(0), Y(values[0])));
                    for (int i = 1; i < _count; i++) p.LineTo(new Vector2(SlotCentre(i), Y(values[i])));
                    p.Stroke();
                }
                if (_count <= 40)
                    for (int i = 0; i < _count; i++) Rect(p, SlotCentre(i) - 2f, Y(values[i]) - 2f, 4f, 4f, colour);
            }
        }
    }
}
