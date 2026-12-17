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
    /// The car rows of an elevator's inspector: each car is on Automatic, or has its own schedule
    /// with a waiting floor to park at (or none, so it stays where it stopped). Every change is a
    /// command, so it works while the game is paused.
    /// </summary>
    public sealed partial class Hud
    {
        private sealed class CarRow
        {
            public VisualElement Box;
            public Label Text;
            public Button Own, Pick, Minus, Plus, Stay, Auto;
        }

        private VisualElement _carBox;
        private readonly List<CarRow> _carRows = new List<CarRow>();
        private int _carBoxTransport = -1;
        private int _pickingCar = -1, _pickTransport;

        private void BuildScheduleBox(VisualElement parent)
        {
            _carBox = new VisualElement();
            _carBox.style.marginTop = 6;
            _carBox.style.display = DisplayStyle.None;
            parent.Add(_carBox);
        }

        private void Send(Command command)
        {
            RejectReason reason = Runner.Sim.Validate(command);
            if (reason != RejectReason.None) { Flash("Cannot change the car: " + PlacementTool.ReasonText(reason)); return; }
            Runner.Enqueue(command);
        }

        private CarRow NewCarRow(int car)
        {
            var row = new CarRow { Box = new VisualElement() };
            row.Box.style.marginBottom = 5;
            row.Text = Text(row.Box, "");
            row.Text.style.unityFontStyleAndWeight = FontStyle.Bold;
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.flexWrap = Wrap.Wrap;
            row.Box.Add(buttons);
            int index = car;
            row.Own = NewButton(buttons, "Own schedule", () => { TransportState t = Runner.Sim.FindTransport(_selectedTransport); if (t != null) Send(Command.SetCarSchedule(t.Id, index, Mathf.Clamp(0, t.BottomFloor, t.TopFloor))); });
            row.Pick = NewButton(buttons, "Pick floor", () => TogglePick(index));
            row.Minus = NewButton(buttons, "-1", () => StepWaitingFloor(index, -1));
            row.Plus = NewButton(buttons, "+1", () => StepWaitingFloor(index, 1));
            row.Stay = NewButton(buttons, "Stay put", () => { if (_selectedTransport != 0) Send(Command.SetCarSchedule(_selectedTransport, index, null)); });
            row.Auto = NewButton(buttons, "Automatic", () => { if (_selectedTransport != 0) Send(Command.SetCarAutomatic(_selectedTransport, index)); });
            foreach (Button b in new[] { row.Own, row.Pick, row.Minus, row.Plus, row.Stay, row.Auto }) { b.style.paddingLeft = b.style.paddingRight = 6; b.style.marginRight = 3; }
            return row;
        }

        private void StepWaitingFloor(int car, int delta)
        {
            TransportState t = Runner.Sim.FindTransport(_selectedTransport);
            if (t == null || car >= t.Cars.Count) return;
            CarState state = t.Cars[car];
            int from = state.HasWaitingFloor ? state.WaitingFloor : Mathf.RoundToInt(state.Position);
            Send(Command.SetCarSchedule(t.Id, car, Mathf.Clamp(from + delta, t.BottomFloor, t.TopFloor)));
        }

        private void TogglePick(int car)
        {
            if (_pickingCar == car) { Tool.CancelFloorPick(); return; }
            TransportState t = Runner.Sim.FindTransport(_selectedTransport);
            if (t == null) return;
            _pickingCar = car; _pickTransport = t.Id;
            int id = t.Id;
            Tool.BeginFloorPick(floor =>
            {
                _pickingCar = -1;
                TransportState now = Runner.Sim.FindTransport(id);
                if (now == null) return;
                if (floor < now.BottomFloor || floor > now.TopFloor) Flash("That floor is not served by this elevator (floors " + now.BottomFloor + " to " + now.TopFloor + ").");
                else { Send(Command.SetCarSchedule(id, car, floor)); Flash("Car " + (car + 1) + " will wait at floor " + floor + "."); }
                RefreshInspector();
            }, () => { _pickingCar = -1; Flash("Cancelled."); RefreshInspector(); });
            Flash("Click the floor car " + (car + 1) + " should wait at. Esc cancels.");
            RefreshInspector();
        }

        private static void Show(VisualElement element, bool visible) { element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None; }

        private void RefreshSchedule(TowerSim sim, TransportState transport)
        {
            if (_carBox == null) return;
            bool show = transport != null && !transport.Closing && transport.Def.Kind == TransportKind.Elevator && transport.Cars.Count > 0;
            if (_pickingCar >= 0 && (!show || transport.Id != _pickTransport)) { _pickingCar = -1; Tool.CancelFloorPick(); }
            Show(_carBox, show);
            if (!show) { _carBoxTransport = -1; return; }
            if (_carBoxTransport != transport.Id || _carRows.Count != transport.Cars.Count)
            {
                _carBox.Clear(); _carRows.Clear();
                Text(_carBox, "Cars").style.unityFontStyleAndWeight = FontStyle.Bold;
                for (int i = 0; i < transport.Cars.Count; i++) { CarRow row = NewCarRow(i); _carRows.Add(row); _carBox.Add(row.Box); }
                _carBoxTransport = transport.Id;
            }
            for (int i = 0; i < transport.Cars.Count; i++)
            {
                CarState car = transport.Cars[i];
                CarRow row = _carRows[i];
                row.Text.style.color = (Color)CelRooms.ShaftLabelPainter.CarColours[i % CelRooms.ShaftLabelPainter.CarColours.Length];
                row.Text.text = "Car " + (i + 1) + ": " + (!car.Scheduled ? "Automatic" : car.HasWaitingFloor ? "Waits at floor " + car.WaitingFloor : "Stays where it stops");
                Show(row.Own, !car.Scheduled);
                Show(row.Pick, car.Scheduled);
                Show(row.Minus, car.Scheduled);
                Show(row.Plus, car.Scheduled);
                Show(row.Stay, car.Scheduled && car.HasWaitingFloor);
                Show(row.Auto, car.Scheduled);
                row.Pick.text = _pickingCar == i ? "Click a floor... (cancel)" : "Pick floor";
                row.Minus.SetEnabled(!car.HasWaitingFloor || car.WaitingFloor > transport.BottomFloor);
                row.Plus.SetEnabled(!car.HasWaitingFloor || car.WaitingFloor < transport.TopFloor);
            }
        }
    }
}
