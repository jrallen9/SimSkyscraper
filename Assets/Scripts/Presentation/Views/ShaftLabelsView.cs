using Game.Presentation.Controllers;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Floor numbers beside an elevator shaft and a marker for each scheduled car's waiting floor.
    /// Shown for the selected elevator, or for every elevator while an elevator is being built. One mesh,
    /// redrawn only when the selection, the zoom, or a car's schedule changes.
    /// </summary>
    public sealed class ShaftLabelsView : MonoBehaviour
    {
        public SimulationRunner Runner;
        public PlacementTool Tool;
        public Camera Camera;
        /// <summary>Label height in screen pixels the view aims for, so numbers stay readable when zoomed out.</summary>
        public float TargetPixels = 12f;

        private Mesh _mesh;
        private CelRooms.ShaftLabelPainter _painter;
        private MeshRenderer _renderer;
        private int _signature = int.MinValue;
        public int LabelCount { get; private set; }

        private void Awake()
        {
            _painter = new CelRooms.ShaftLabelPainter();
            _mesh = new Mesh { name = "Shaft labels" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = CelRooms.Material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

        private bool Shows(TransportState t)
        {
            if (t.Closing || t.Def.Kind != TransportKind.Elevator) return false;
            if (Tool.Tool == ToolKind.Transport) return true;
            return Tool.Tool == ToolKind.Select && Tool.SelectedTransportId == t.Id;
        }

        private void LateUpdate()
        {
            TowerSim sim = Runner != null ? Runner.Sim : null;
            if (sim == null || Tool == null || Camera == null) return;

            float pixelsPerUnit = Screen.height / (2f * Mathf.Max(0.01f, Camera.orthographicSize));
            float height = Mathf.Clamp(TargetPixels / pixelsPerUnit, 0.3f, 0.62f);
            // Labels this far apart, in floors, so neighbours never touch at the current zoom.
            float need = height * 1.9f / WorldSpace.FloorHeight;
            int step = 1;
            foreach (int candidate in new[] { 1, 2, 5, 10, 20 }) { step = candidate; if (candidate >= need) break; }

            int signature = (int)Tool.Tool * 31 + step;
            signature = signature * 31 + Mathf.RoundToInt(height * 100f);
            signature = signature * 31 + Tool.SelectedTransportId;
            int shown = 0;
            var transports = sim.State.Transports;
            for (int i = 0; i < transports.Count; i++)
            {
                TransportState t = transports[i];
                if (!Shows(t)) continue;
                shown++;
                signature = signature * 31 + t.Id * 7 + t.BottomFloor * 13 + t.TopFloor;
                for (int c = 0; c < t.Cars.Count; c++)
                {
                    CarState car = t.Cars[c];
                    signature = signature * 31 + (car.Scheduled ? 1 : 0) + (car.HasWaitingFloor ? 2 : 0) + car.WaitingFloor * 4;
                }
            }
            if (shown == 0) { _renderer.enabled = false; _signature = int.MinValue; return; }
            if (signature == _signature) return;
            _signature = signature;

            _painter.Begin();
            int labels = 0;
            for (int i = 0; i < transports.Count; i++)
            {
                TransportState t = transports[i];
                if (!Shows(t)) continue;
                float right = (t.Column + t.Def.Width) * WorldSpace.CellSize + 0.05f;
                for (int floor = t.BottomFloor; floor <= t.TopFloor; floor++)
                {
                    if (floor % step != 0 && floor != t.BottomFloor && floor != t.TopFloor) continue;
                    // Ends are kept when a step skips them, unless they would crowd a neighbour.
                    if (floor % step != 0 && (Mathf.Abs(floor - Mathf.RoundToInt(floor / (float)step) * step) < Mathf.CeilToInt(need))) continue;
                    _painter.AddFloorNumber(floor, right, WorldSpace.FloorY(floor) + 0.72f, height);
                    labels++;
                }
                float size = height + height * 0.44f;
                for (int c = 0; c < t.Cars.Count; c++)
                {
                    CarState car = t.Cars[c];
                    if (!car.Scheduled || !car.HasWaitingFloor) continue;
                    float y = WorldSpace.FloorY(car.WaitingFloor) + 0.18f;
                    float left = t.Column * WorldSpace.CellSize;
                    // Cars that wait at the same floor sit side by side, not on top of each other.
                    int beside = 0;
                    for (int k = 0; k < c; k++) if (t.Cars[k].Scheduled && t.Cars[k].HasWaitingFloor && t.Cars[k].WaitingFloor == car.WaitingFloor) beside++;
                    _painter.AddCarMarker(c, left - (size + 0.04f) * (beside + 1), y, size, left, left + t.Def.Width * WorldSpace.CellSize);
                }
            }
            LabelCount = labels;
            _painter.End(_mesh);
            _renderer.enabled = true;
        }
    }
}
