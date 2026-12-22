using System.Collections.Generic;
using Game.Presentation.Controllers;
using Game.Presentation.Views;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The elevator Schedule panel, opened from the inspector: a row per car with its waiting floor,
    /// a 24-hour strip for work days and one for rest days, painted with a traffic mode; a copy
    /// control; the schedule surcharge; and the riders per hour. Every change is a command, so it
    /// works while paused. Strips are redrawn only when what they show changes.
    /// </summary>
    public sealed partial class Hud
    {
        private const float CellWidth = 24f, CellHeight = 14f, ChartHeight = 34f;
        private static readonly string[] ModeNames = { "Two-way", "Up-peak", "Down-peak", "Random" };
        private static readonly string[] ModeHints =
        {
            "Nearest free car takes the nearest call, either way. Good at midday.",
            "Empty cars wait at the entry floor and leave well filled. Good for morning arrivals.",
            "Empty cars go to the farthest call towards the entry floor. Good for evening departures.",
            "Idle cars spread out along the shaft. Good for lunch and mixed traffic.",
        };
        private static readonly Color32[] ModeColours =
        {
            new Color32(110, 134, 178, 255), new Color32(238, 138, 64, 255), new Color32(62, 172, 160, 255), new Color32(154, 114, 194, 255),
        };
        private static readonly string[] DispatchNames = { "Selective", "Collective", "Push-button", "Destination" };
        private static readonly string[] DispatchHints =
        {
            "Stops for every call in its direction of travel, then reverses. What Automatic does.",
            "Serves calls in the order they were made, the oldest first, however far away. Fewer detours, longer trips.",
            "Takes one call, carries those riders, and takes the next only when empty. Passes everyone else. Direct rides, little capacity.",
            "Riders give their floor at the landing and the group puts riders for the same or neighbouring floors in one car. Best capacity at peaks. Held for research.",
        };
        private static readonly Color32[] DispatchColours =
        {
            new Color32(0, 0, 0, 0), new Color32(236, 236, 240, 255), new Color32(250, 214, 70, 255), new Color32(120, 220, 255, 255),
        };
        private static readonly Color32 AutomaticCell = new Color32(52, 58, 72, 255);
        private static readonly Color32 FromEntryColour = new Color32(110, 200, 120, 255);
        private static readonly Color32 ToEntryColour = new Color32(235, 110, 150, 255);
        private static readonly Color32 BetweenColour = new Color32(150, 156, 170, 255);

        private sealed class Strip
        {
            public VisualElement Root;
            public VisualElement[] Cells = new VisualElement[24];
            public VisualElement[] Tags = new VisualElement[24];
            public Label Name;
            public bool Rest;
            public int Car;
            public int DragFrom = -1, DragTo = -1;
            public int Signature = int.MinValue;
        }

        private sealed class CarBlock
        {
            public VisualElement Box, Options;
            public Label Title, Waiting;
            public Button AutoToggle, Pick, Minus, Plus, Stay, CopyAll;
            public readonly List<Button> CopyTo = new List<Button>();
            public Strip Work, Rest;
        }

        private VisualElement _schedule, _carList, _chartBox;
        private Button _scheduleButton, _stopsButton;
        private Label _stopsLabel;
        private Label _scheduleSummary, _scheduleSurcharge, _paintHint, _chartLegend;
        private readonly Button[] _modeButtons = new Button[4];
        private readonly Button[] _dispatchButtons = new Button[4];
        private DispatchType _paintDispatch = DispatchType.Collective;
        /// <summary>The brush paints how cars answer calls rather than the traffic mode.</summary>
        private bool _paintingDispatch;
        private readonly List<CarBlock> _blocks = new List<CarBlock>();
        private int _scheduleTransport, _blocksTransport = -1;
        private TrafficMode _paintMode = TrafficMode.UpPeak;
        private int _pickingCar = -1, _pickTransport, _pickEndedFrame = -1;
        private readonly VisualElement[,] _chartBars = new VisualElement[2, 24 * 3];
        private readonly Label[] _chartTitles = new Label[2];

        private bool ScheduleOpen { get { return _schedule != null && _schedule.style.display != DisplayStyle.None; } }

        // ---- building -----------------------------------------------------------------------

        private void BuildScheduleBox(VisualElement inspector)
        {
            _scheduleSummary = new Label();
            _scheduleSummary.style.color = Color.white;
            _scheduleSummary.style.fontSize = 12;
            _scheduleSummary.style.whiteSpace = WhiteSpace.Normal;
            _scheduleSummary.style.marginTop = 4;
            _scheduleSummary.style.display = DisplayStyle.None;
            inspector.Add(_scheduleSummary);
            _scheduleButton = NewButton(inspector, "Schedule", () => ToggleSchedule());
            _scheduleButton.style.display = DisplayStyle.None;

            VisualElement root = Document.rootVisualElement;
            _schedule = new VisualElement();
            _schedule.style.position = Position.Absolute;
            _schedule.style.top = 56;
            _schedule.style.left = 250; _schedule.style.maxWidth = 900;
            _schedule.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.96f);
            _schedule.style.paddingLeft = _schedule.style.paddingRight = 12;
            _schedule.style.paddingTop = _schedule.style.paddingBottom = 6;
            _schedule.style.display = DisplayStyle.None;
            root.Add(_schedule);

            var title = new VisualElement();
            title.style.flexDirection = FlexDirection.Row;
            title.style.justifyContent = Justify.SpaceBetween;
            title.style.alignItems = Align.Center;
            Label heading = Text(title, "Elevator schedule");
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            Compact(NewButton(title, "Close", () => CloseSchedule()));
            _schedule.Add(title);

            _scheduleSurcharge = Text(_schedule, "");
            _scheduleSurcharge.style.fontSize = 12;
            _scheduleSurcharge.style.whiteSpace = WhiteSpace.Normal;
            _scheduleSurcharge.style.color = new Color(1f, 0.85f, 0.35f, 1f);

            // Floors the shaft passes without a door: low-rise and high-rise banks can share a lobby.
            var stops = new VisualElement();
            stops.style.flexDirection = FlexDirection.Row;
            stops.style.alignItems = Align.Center;
            _stopsButton = NewButton(stops, "Choose stops", () => ToggleStopPick());
            Compact(_stopsButton);
            _stopsButton.tooltip = "Click a floor on the shaft to make the elevator skip it, or stop at it again. The ends and the entry floor always stop.";
            _stopsLabel = Text(stops, "");
            _stopsLabel.style.fontSize = 12;
            _schedule.Add(stops);

            // The legend doubles as the brush: pick a mode, then click or drag across hours.
            var legend = new VisualElement();
            legend.style.flexDirection = FlexDirection.Row;
            legend.style.alignItems = Align.Center;
            legend.style.marginTop = 4;
            Text(legend, "Paint with").style.fontSize = 12;
            for (int m = 0; m < 4; m++)
            {
                int mode = m;
                Button b = NewButton(legend, ModeNames[m], () => { _paintMode = (TrafficMode)mode; _paintingDispatch = false; RefreshLegend(); });
                Compact(b);
                b.tooltip = ModeHints[m];
                b.style.borderBottomWidth = 4;
                b.style.borderBottomColor = (Color)ModeColours[m];
                _modeButtons[m] = b;
            }
            Text(legend, "  Answer calls").style.fontSize = 12;
            for (int d = 0; d < 4; d++)
            {
                int type = d;
                Button b = NewButton(legend, DispatchNames[d], () => { _paintDispatch = (DispatchType)type; _paintingDispatch = true; RefreshLegend(); });
                Compact(b);
                b.tooltip = DispatchHints[d];
                b.style.borderBottomWidth = 4;
                b.style.borderBottomColor = d == 0 ? new Color(0.45f, 0.48f, 0.55f, 1f) : (Color)DispatchColours[d];
                _dispatchButtons[d] = b;
            }
            _schedule.Add(legend);
            _paintHint = Text(_schedule, "Click or drag across the hours of a strip. A car that is painted leaves Automatic.");
            _paintHint.style.fontSize = 11;
            _paintHint.style.whiteSpace = WhiteSpace.Normal;

            // Hour ruler shared by every strip.
            var ruler = new VisualElement();
            ruler.style.flexDirection = FlexDirection.Row;
            ruler.style.marginLeft = 74;
            ruler.style.marginTop = 6;
            for (int h = 0; h < 24; h++)
            {
                Label l = new Label(h % 3 == 0 ? h.ToString("00") : "");
                l.style.width = CellWidth;
                l.style.fontSize = 10;
                l.style.color = new Color(0.75f, 0.78f, 0.85f, 1f);
                ruler.Add(l);
            }
            _schedule.Add(ruler);

            _carList = new VisualElement();
            _schedule.Add(_carList);

            BuildChart(_schedule);
            RefreshLegend();
        }

        private void BuildChart(VisualElement parent)
        {
            _chartBox = new VisualElement();
            _chartBox.style.marginTop = 8;
            parent.Add(_chartBox);
            var head = Text(_chartBox, "Riders per hour");
            head.style.unityFontStyleAndWeight = FontStyle.Bold;
            _chartLegend = Text(_chartBox, ""); _chartLegend.style.marginRight = 0;
            _chartLegend.style.fontSize = 11;
            _chartLegend.style.whiteSpace = WhiteSpace.Normal;
            for (int d = 0; d < 2; d++)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.marginTop = 2;
                _chartBox.Add(row);
                _chartTitles[d] = new Label(d == 0 ? "Today" : "Yesterday");
                _chartTitles[d].style.width = 74;
                _chartTitles[d].style.fontSize = 12;
                _chartTitles[d].style.color = Color.white;
                _chartTitles[d].style.unityTextAlign = TextAnchor.LowerLeft;
                row.Add(_chartTitles[d]);
                for (int h = 0; h < 24; h++)
                {
                    var column = new VisualElement();
                    column.style.width = CellWidth;
                    column.style.height = ChartHeight;
                    column.style.justifyContent = Justify.FlexEnd;
                    column.style.borderBottomWidth = 1;
                    column.style.borderBottomColor = new Color(0.5f, 0.52f, 0.58f, 1f);
                    column.pickingMode = PickingMode.Ignore;
                    row.Add(column);
                    // Top to bottom: between floors, going to the entry floor, leaving it.
                    Color32[] colours = { BetweenColour, ToEntryColour, FromEntryColour };
                    for (int s = 0; s < 3; s++)
                    {
                        var bar = new VisualElement();
                        bar.style.height = 0;
                        bar.style.marginLeft = bar.style.marginRight = 2;
                        bar.style.backgroundColor = (Color)colours[s];
                        bar.pickingMode = PickingMode.Ignore;
                        column.Add(bar);
                        _chartBars[d, h * 3 + s] = bar;
                    }
                }
            }
            var hours = new VisualElement();
            hours.style.flexDirection = FlexDirection.Row;
            hours.style.marginLeft = 74;
            for (int h = 0; h < 24; h++)
            {
                Label l = new Label(h % 3 == 0 ? h.ToString("00") : "");
                l.style.width = CellWidth; l.style.fontSize = 10; l.style.color = new Color(0.75f, 0.78f, 0.85f, 1f);
                hours.Add(l);
            }
            _chartBox.Add(hours);
        }

        private Strip NewStrip(VisualElement parent, int car, bool rest)
        {
            var strip = new Strip { Rest = rest, Car = car };
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 1;
            parent.Add(row);
            strip.Name = new Label(rest ? "Rest days" : "Work days");
            strip.Name.style.width = 74;
            strip.Name.style.fontSize = 11;
            strip.Name.style.color = Color.white;
            row.Add(strip.Name);
            strip.Root = new VisualElement();
            strip.Root.style.flexDirection = FlexDirection.Row;
            strip.Root.style.width = CellWidth * 24;
            strip.Root.style.height = CellHeight;
            row.Add(strip.Root);
            for (int h = 0; h < 24; h++)
            {
                var cell = new VisualElement();
                cell.style.width = CellWidth;
                cell.style.height = CellHeight;
                cell.style.borderLeftWidth = cell.style.borderRightWidth = 1;
                cell.style.borderTopWidth = cell.style.borderBottomWidth = 1;
                SetBorder(cell, new Color(0.08f, 0.09f, 0.12f, 1f));
                cell.pickingMode = PickingMode.Ignore;
                cell.style.justifyContent = Justify.FlexEnd;
                // A bar along the bottom of the cell shows how the car answers calls that hour.
                var tag = new VisualElement();
                tag.style.height = 4;
                tag.pickingMode = PickingMode.Ignore;
                cell.Add(tag);
                strip.Root.Add(cell);
                strip.Cells[h] = cell;
                strip.Tags[h] = tag;
            }
            strip.Root.RegisterCallback<PointerDownEvent>(e => { StripDown(strip, e.localPosition.x); strip.Root.CapturePointer(e.pointerId); e.StopPropagation(); });
            strip.Root.RegisterCallback<PointerMoveEvent>(e => { if (strip.DragFrom >= 0) StripMove(strip, e.localPosition.x); });
            strip.Root.RegisterCallback<PointerUpEvent>(e => { StripUp(strip); if (strip.Root.HasPointerCapture(e.pointerId)) strip.Root.ReleasePointer(e.pointerId); });
            strip.Root.RegisterCallback<PointerCaptureOutEvent>(e => { if (strip.DragFrom >= 0) StripUp(strip); });
            return strip;
        }

        // Panel buttons are short, so five cars fit on a 1080 screen.
        private static Button Compact(Button b)
        {
            b.style.height = 22; b.style.minHeight = 0; b.style.paddingTop = b.style.paddingBottom = 0; b.style.marginTop = b.style.marginBottom = 1;
            b.style.fontSize = 11; b.style.unityTextAlign = TextAnchor.MiddleCenter;
            return b;
        }

        private static void SetBorder(VisualElement e, Color c)
        {
            e.style.borderLeftColor = e.style.borderRightColor = e.style.borderTopColor = e.style.borderBottomColor = c;
        }

        private static int HourAt(float x) { return Mathf.Clamp((int)(x / CellWidth), 0, 23); }

        // One command per drag: the strip remembers where the press began and sends the range on release.
        private void StripDown(Strip strip, float x) { strip.DragFrom = strip.DragTo = HourAt(x); strip.Signature = int.MinValue; DrawStrips(); }
        private void StripMove(Strip strip, float x) { int h = HourAt(x); if (h != strip.DragTo) { strip.DragTo = h; strip.Signature = int.MinValue; DrawStrips(); } }
        private void StripUp(Strip strip)
        {
            if (strip.DragFrom < 0) return;
            int from = Mathf.Min(strip.DragFrom, strip.DragTo), to = Mathf.Max(strip.DragFrom, strip.DragTo);
            strip.DragFrom = strip.DragTo = -1;
            strip.Signature = int.MinValue;
            if (_scheduleTransport != 0)
            {
                if (_paintingDispatch) Send(Command.SetCarDispatch(_scheduleTransport, strip.Car, strip.Rest, from, to, _paintDispatch));
                else Send(Command.SetCarPlan(_scheduleTransport, strip.Car, strip.Rest, from, to, _paintMode));
            }
            DrawStrips();
        }

        private CarBlock NewCarBlock(int car)
        {
            var block = new CarBlock { Box = new VisualElement() };
            block.Box.style.marginTop = 4;
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            block.Box.Add(head);
            block.Title = Text(head, "");
            block.Title.style.unityFontStyleAndWeight = FontStyle.Bold;
            block.Title.style.minWidth = 200;
            int index = car;
            block.AutoToggle = NewButton(head, "", () =>
            {
                TransportState t = Runner.Sim.FindTransport(_scheduleTransport);
                if (t == null || index >= t.Cars.Count) return;
                // Taking a car off Automatic keeps it two-way until it is painted; the waiting floor starts at the entry floor.
                if (t.Cars[index].Scheduled) Send(Command.SetCarAutomatic(t.Id, index));
                else Send(Command.SetCarSchedule(t.Id, index, t.EntryFloor));
            });
            block.Options = new VisualElement();
            block.Options.style.flexDirection = FlexDirection.Row;
            block.Options.style.alignItems = Align.Center;
            block.Options.style.flexWrap = Wrap.Wrap;
            block.Box.Add(block.Options);
            block.Waiting = Text(block.Options, "");
            block.Waiting.style.fontSize = 12;
            block.Waiting.style.minWidth = 130;
            block.Pick = NewButton(block.Options, "Pick floor", () => TogglePick(index));
            block.Minus = NewButton(block.Options, "-1", () => StepWaitingFloor(index, -1));
            block.Plus = NewButton(block.Options, "+1", () => StepWaitingFloor(index, 1));
            block.Stay = NewButton(block.Options, "Stay put", () => { if (_scheduleTransport != 0) Send(Command.SetCarSchedule(_scheduleTransport, index, null)); });
            Text(block.Options, "Copy to").style.fontSize = 12;
            block.Options.style.flexWrap = Wrap.NoWrap;
            // One button per other car; they are given their labels when the block is refreshed.
            block.Work = NewStrip(block.Box, car, false);
            block.Rest = NewStrip(block.Box, car, true);
            return block;
        }

        private void RebuildBlocks(TransportState t)
        {
            _carList.Clear(); _blocks.Clear();
            for (int i = 0; i < t.Cars.Count; i++)
            {
                CarBlock block = NewCarBlock(i);
                // Copy buttons for every other car, then all of them.
                for (int other = 0; other < t.Cars.Count; other++)
                {
                    if (other == i) continue;
                    int from = i, to = other;
                    Button b = NewButton(block.Options, (other + 1).ToString(), () => { if (_scheduleTransport != 0) Send(Command.CopyCarSchedule(_scheduleTransport, from, to)); });
                    b.tooltip = "Copy this car's schedule and waiting floor to car " + (other + 1) + ".";
                    block.CopyTo.Add(b);
                }
                if (t.Cars.Count > 2)
                {
                    int from = i;
                    block.CopyAll = NewButton(block.Options, "All", () =>
                    {
                        TransportState now = Runner.Sim.FindTransport(_scheduleTransport);
                        if (now == null) return;
                        for (int k = 0; k < now.Cars.Count; k++) if (k != from) Send(Command.CopyCarSchedule(now.Id, from, k));
                    });
                }
                foreach (Button b in block.CopyTo) Compact(b);
                if (block.CopyAll != null) Compact(block.CopyAll);
                foreach (Button b in new[] { block.Pick, block.Minus, block.Plus, block.Stay, block.AutoToggle }) Compact(b);
                foreach (Button b in new[] { block.Pick, block.Minus, block.Plus, block.Stay, block.AutoToggle }) { b.style.paddingLeft = b.style.paddingRight = 6; b.style.marginRight = 3; }
                _blocks.Add(block);
                _carList.Add(block.Box);
            }
            _blocksTransport = t.Id;
        }

        // ---- opening, closing, picking ------------------------------------------------------

        private void ToggleSchedule()
        {
            if (ScheduleOpen) { CloseSchedule(); return; }
            if (_selectedTransport == 0) return;
            _scheduleTransport = _selectedTransport;
            _schedule.style.display = DisplayStyle.Flex;
            _blocksTransport = -1;
            RefreshInspector();
        }

        private void CloseSchedule()
        {
            if (_pickingCar != -1) { _pickingCar = -1; Tool.CancelFloorPick(); }
            if (_schedule != null) _schedule.style.display = DisplayStyle.None;
            _scheduleTransport = 0;
            _blocksTransport = -1;
        }

        private void Send(Command command)
        {
            RejectReason reason = Runner.Sim.Validate(command);
            if (reason != RejectReason.None) { Flash("Cannot change the car: " + PlacementTool.ReasonText(reason)); return; }
            Runner.Enqueue(command);
        }

        private void StepWaitingFloor(int car, int delta)
        {
            TransportState t = Runner.Sim.FindTransport(_scheduleTransport);
            if (t == null || car >= t.Cars.Count) return;
            CarState state = t.Cars[car];
            int from = state.HasWaitingFloor ? state.WaitingFloor : Mathf.RoundToInt(state.Position);
            Send(Command.SetCarSchedule(t.Id, car, Mathf.Clamp(from + delta, t.BottomFloor, t.TopFloor)));
        }

        private void TogglePick(int car)
        {
            if (_pickingCar == car) { Tool.CancelFloorPick(); return; }
            TransportState t = Runner.Sim.FindTransport(_scheduleTransport);
            if (t == null) return;
            _pickingCar = car; _pickTransport = t.Id;
            int id = t.Id;
            // The panel steps aside while a floor is chosen, so the shaft is not hidden behind it.
            _schedule.style.display = DisplayStyle.None;
            Tool.BeginFloorPick(floor =>
            {
                _pickingCar = -1; _pickEndedFrame = Time.frameCount;
                _schedule.style.display = DisplayStyle.Flex;
                TransportState now = Runner.Sim.FindTransport(id);
                if (now == null) return;
                if (floor < now.BottomFloor || floor > now.TopFloor) Flash("That floor is not served by this elevator (floors " + now.BottomFloor + " to " + now.TopFloor + ").");
                else { Send(Command.SetCarSchedule(id, car, floor)); Flash("Car " + (car + 1) + " will wait at floor " + floor + "."); }
                RefreshInspector();
            }, () =>
            {
                _pickingCar = -1; _pickEndedFrame = Time.frameCount;
                _schedule.style.display = DisplayStyle.Flex;
                Flash("Cancelled."); RefreshInspector();
            });
            Flash("Click the floor car " + (car + 1) + " should wait at. Esc cancels.");
        }

        private void ToggleStopPick()
        {
            if (_pickingCar == -2) { Tool.CancelFloorPick(); return; }
            TransportState t = Runner.Sim.FindTransport(_scheduleTransport);
            if (t == null) return;
            _pickingCar = -2; _pickTransport = t.Id;
            int id = t.Id;
            _schedule.style.display = DisplayStyle.None;
            Tool.BeginFloorPick(floor =>
            {
                _pickingCar = -1; _pickEndedFrame = Time.frameCount;
                _schedule.style.display = DisplayStyle.Flex;
                TransportState now = Runner.Sim.FindTransport(id);
                if (now == null) return;
                if (floor < now.BottomFloor || floor > now.TopFloor) Flash("That floor is not served by this elevator (floors " + now.BottomFloor + " to " + now.TopFloor + ").");
                else
                {
                    bool serve = !now.Serves(floor);
                    Command command = Command.SetServedFloor(id, floor, serve);
                    RejectReason reason = Runner.Sim.Validate(command);
                    if (reason != RejectReason.None) Flash("Floor " + floor + " always stops: it is an end of the shaft or its entry floor.");
                    else { Runner.Enqueue(command); Flash(serve ? "The elevator stops at floor " + floor + " again." : "The elevator now skips floor " + floor + "."); }
                }
                RefreshInspector();
            }, () =>
            {
                _pickingCar = -1; _pickEndedFrame = Time.frameCount;
                _schedule.style.display = DisplayStyle.Flex;
                Flash("Cancelled."); RefreshInspector();
            });
            Flash("Click a floor to skip it or stop at it again. Esc cancels.");
        }

        private static string SkippedText(TransportState t)
        {
            if (t.SkippedFloors.Count == 0) return "  Stops at every floor.";
            return "  Skips floor" + (t.SkippedFloors.Count == 1 ? " " : "s ") + string.Join(", ", t.SkippedFloors);
        }

        /// <summary>Escape closes the panel, unless it was just used to cancel a floor pick.</summary>
        private bool EscapeClosesSchedule()
        {
            if (!ScheduleOpen && _pickingCar == -1) return false;
            if (_pickingCar != -1 || _pickEndedFrame == Time.frameCount) return false;
            CloseSchedule();
            return true;
        }

        // ---- refreshing ---------------------------------------------------------------------

        private static void Show(VisualElement element, bool visible) { element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None; }

        private void RefreshLegend()
        {
            for (int m = 0; m < 4; m++) _modeButtons[m].style.backgroundColor = !_paintingDispatch && (int)_paintMode == m ? Active : Idle;
            for (int d = 0; d < 4; d++) _dispatchButtons[d].style.backgroundColor = _paintingDispatch && (int)_paintDispatch == d ? Active : Idle;
        }

        private static string SurchargeText(TowerSim sim, TransportState t, out int off)
        {
            off = 0;
            for (int i = 0; i < t.Cars.Count; i++) if (t.Cars[i].Scheduled) off++;
            long upkeep = sim.ShaftUpkeep(t);
            if (off == 0) return "Schedule surcharge: none (every car is on Automatic). Shaft upkeep " + upkeep.ToString("N0") + " a day.";
            float share = Mathf.Min(sim.Balance.ScheduledUpkeepShareMax, sim.Balance.ScheduledCarUpkeepShare * off);
            return "Schedule surcharge: " + sim.ScheduleSurcharge(t).ToString("N0") + " a day (" + off + (off == 1 ? " car" : " cars") + " off Automatic, " +
                   (share * 100f).ToString("0.#") + "% of upkeep " + upkeep.ToString("N0") + ")";
        }

        private void RefreshSchedule(TowerSim sim, TransportState transport)
        {
            if (_scheduleButton == null) return;
            bool elevator = transport != null && !transport.Closing && transport.Def.Kind == TransportKind.Elevator && transport.Cars.Count > 0;
            Show(_scheduleButton, elevator);
            Show(_scheduleSummary, elevator);
            if (ScheduleOpen && (!elevator || transport.Id != _scheduleTransport)) CloseSchedule();
            _scheduleButton.text = ScheduleOpen ? "Close schedule" : "Schedule";
            if (!elevator) return;
            int off;
            string surcharge = SurchargeText(sim, transport, out off);
            _scheduleSummary.text = "Cars on Automatic " + (transport.Cars.Count - off) + " of " + transport.Cars.Count + "\n" + (off > 0 ? surcharge : "No schedule surcharge");
            if (ScheduleOpen && _pickingCar == -1) RefreshSchedulePanel(sim, transport, surcharge);
        }

        private static string ModeNow(TowerSim sim, CarState car)
        {
            if (!car.Scheduled) return "Automatic";
            DispatchType dispatch = sim.CarDispatch(car);
            return ModeNames[(int)sim.CarMode(car)].ToLowerInvariant() + (dispatch == DispatchType.SelectiveCollective ? "" : ", " + DispatchNames[(int)dispatch].ToLowerInvariant()) + " now";
        }

        private void RefreshSchedulePanel(TowerSim sim, TransportState t, string surcharge)
        {
            if (_blocksTransport != t.Id || _blocks.Count != t.Cars.Count) RebuildBlocks(t);
            _scheduleSurcharge.text = surcharge;
            _stopsLabel.text = SkippedText(t);
            bool restToday = sim.CurrentDayType == DayType.RestDay;
            int hour = GameClock.Hour(sim.State.Clock.Tick);
            for (int i = 0; i < t.Cars.Count; i++)
            {
                CarState car = t.Cars[i];
                CarBlock block = _blocks[i];
                Color carColour = (Color)CelRooms.ShaftLabelPainter.CarColours[i % CelRooms.ShaftLabelPainter.CarColours.Length];
                block.Title.style.color = carColour;
                block.Title.text = "Car " + (i + 1) + ": " + ModeNow(sim, car);
                block.AutoToggle.text = car.Scheduled ? "Back to Automatic" : "Take off Automatic";
                Show(block.Options, car.Scheduled);
                if (car.Scheduled)
                {
                    block.Waiting.text = car.HasWaitingFloor ? "Waits at floor " + car.WaitingFloor : "Stays where it stops";
                    block.Pick.text = "Pick floor";
                    block.Minus.SetEnabled(!car.HasWaitingFloor || car.WaitingFloor > t.BottomFloor);
                    block.Plus.SetEnabled(!car.HasWaitingFloor || car.WaitingFloor < t.TopFloor);
                    Show(block.Stay, car.HasWaitingFloor);
                }
                DrawStrip(block.Work, car, false, !restToday ? hour : -1, !restToday);
                DrawStrip(block.Rest, car, true, restToday ? hour : -1, restToday);
            }
            RefreshChart(sim, t);
        }

        private void DrawStrips()
        {
            TowerSim sim = Runner.Sim;
            TransportState t = sim != null ? sim.FindTransport(_scheduleTransport) : null;
            if (t == null || _blocks.Count != t.Cars.Count) return;
            bool restToday = sim.CurrentDayType == DayType.RestDay;
            int hour = GameClock.Hour(sim.State.Clock.Tick);
            for (int i = 0; i < t.Cars.Count; i++)
            {
                DrawStrip(_blocks[i].Work, t.Cars[i], false, !restToday ? hour : -1, !restToday);
                DrawStrip(_blocks[i].Rest, t.Cars[i], true, restToday ? hour : -1, restToday);
            }
        }

        private void DrawStrip(Strip strip, CarState car, bool rest, int currentHour, bool isToday)
        {
            int[] plan = rest ? car.RestDayPlan : car.WorkDayPlan;
            int[] dispatch = rest ? car.RestDayDispatch : car.WorkDayDispatch;
            int signature = car.Scheduled ? 1 : 0;
            for (int h = 0; h < 24; h++) signature = signature * 5 + plan[h] + 1 + dispatch[h] * 17;
            signature = signature * 31 + currentHour * 7 + (isToday ? 1 : 0) + strip.DragFrom * 101 + strip.DragTo * 1009 + (int)_paintMode * 3 + (_paintingDispatch ? 11 + (int)_paintDispatch : 0);
            if (signature == strip.Signature) return;
            strip.Signature = signature;
            strip.Name.text = (rest ? "Rest days" : "Work days") + (isToday ? "*" : "");
            strip.Name.style.unityFontStyleAndWeight = isToday ? FontStyle.Bold : FontStyle.Normal;
            int lo = strip.DragFrom < 0 ? -1 : Mathf.Min(strip.DragFrom, strip.DragTo), hi = strip.DragFrom < 0 ? -1 : Mathf.Max(strip.DragFrom, strip.DragTo);
            for (int h = 0; h < 24; h++)
            {
                bool brushed = h >= lo && h <= hi;
                Color32 colour = brushed && !_paintingDispatch ? ModeColours[(int)_paintMode] : car.Scheduled ? ModeColours[plan[h]] : AutomaticCell;
                VisualElement cell = strip.Cells[h];
                cell.style.backgroundColor = (Color)colour;
                int shown = brushed && _paintingDispatch ? (int)_paintDispatch : car.Scheduled || brushed ? dispatch[h] : 0;
                strip.Tags[h].style.backgroundColor = (Color)DispatchColours[shown];
                SetBorder(cell, h == currentHour ? Color.white : new Color(0.08f, 0.09f, 0.12f, 1f));
            }
        }

        private void RefreshChart(TowerSim sim, TransportState t)
        {
            int today = sim.CurrentDay;
            // Counts belong to StatsDay: if no one has boarded yet today, what is stored is yesterday's.
            int[][] now = null, before = null;
            if (t.StatsDay == today)
            {
                now = new[] { t.RidersFromEntry, t.RidersToEntry, t.RidersBetween };
                before = new[] { t.RidersFromEntryYesterday, t.RidersToEntryYesterday, t.RidersBetweenYesterday };
            }
            else if (t.StatsDay == today - 1) before = new[] { t.RidersFromEntry, t.RidersToEntry, t.RidersBetween };
            int max = 1;
            for (int d = 0; d < 2; d++)
            {
                int[][] data = d == 0 ? now : before;
                if (data == null) continue;
                for (int h = 0; h < 24; h++) max = Mathf.Max(max, data[0][h] + data[1][h] + data[2][h]);
            }
            for (int d = 0; d < 2; d++)
            {
                int[][] data = d == 0 ? now : before;
                for (int h = 0; h < 24; h++)
                {
                    // Segments top to bottom are between, going to the entry floor, leaving it.
                    int between = data == null ? 0 : data[2][h], toEntry = data == null ? 0 : data[1][h], fromEntry = data == null ? 0 : data[0][h];
                    _chartBars[d, h * 3 + 0].style.height = ChartHeight * between / max;
                    _chartBars[d, h * 3 + 1].style.height = ChartHeight * toEntry / max;
                    _chartBars[d, h * 3 + 2].style.height = ChartHeight * fromEntry / max;
                }
            }
            _chartLegend.text = "Green: leaving floor " + t.EntryFloor + ".  Pink: going to floor " + t.EntryFloor + ".  Grey: between other floors.  Tallest bar " + max + " riders.";
        }
    }
}
