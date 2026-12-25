using Game.Presentation.Controllers;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>
    /// The small movements inside rooms that have people in them: workers at their desks, residents
    /// who are up, patrons and staff in a food counter, visitors in a garden, staff in the service rooms. One mesh for the whole tower, redrawn about
    /// twelve times a second and only for rooms on screen. It runs on real time, so the pace does not
    /// change with game speed, and it freezes while the game is paused.
    /// </summary>
    public sealed class RoomActivityView : MonoBehaviour
    {
        public SimulationRunner Runner;
        public Camera Camera;
        /// <summary>Real seconds between redraws while the game runs.</summary>
        public float Interval = 1f / 12f;
        /// <summary>Figures this small on screen, in pixels, are not worth drawing.</summary>
        public float MinFigurePixels = 3f;
        private const float FigureHeight = 0.5f;

        public int FigureCount { get { return _painter == null ? 0 : _painter.Figures; } }

        private Mesh _mesh;
        private CelRooms.ActivityPainter _painter;
        private float _time, _nextDraw;
        private Vector3 _lastCamera;
        private float _lastSize;
        private TowerSim _lastSim;
        private int _lastSpeed = -1;
        private long _lastTick = -1;

        private void Awake()
        {
            _painter = new CelRooms.ActivityPainter();
            _mesh = new Mesh { name = "Room activity", indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CelRooms.Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }

        private void LateUpdate()
        {
            TowerSim sim = Runner != null ? Runner.Sim : null;
            if (sim == null || Camera == null) return;
            int speed = Runner.Speed;
            if (speed > 0) _time += Time.unscaledDeltaTime;

            float size = Camera.orthographicSize;
            float pixels = FigureHeight * Screen.height / (2f * Mathf.Max(0.01f, size));
            var renderer = GetComponent<MeshRenderer>();
            if (pixels < MinFigurePixels) { renderer.enabled = false; return; }

            Vector3 camera = Camera.transform.position;
            long tick = sim.State.Clock.Tick;
            // While paused, redraw only when the picture could have changed: a different view, speed or tower.
            bool changed = sim != _lastSim || speed != _lastSpeed || (camera - _lastCamera).sqrMagnitude > 1e-6f || !Mathf.Approximately(size, _lastSize) || tick != _lastTick;
            bool due = speed > 0 ? Time.unscaledTime >= _nextDraw : changed;
            if (!due) return;
            _nextDraw = Time.unscaledTime + Interval;
            _lastSim = sim; _lastSpeed = speed; _lastCamera = camera; _lastSize = size; _lastTick = tick;
            Draw(sim, camera, size);
            renderer.enabled = true;
        }

        private void Draw(TowerSim sim, Vector3 camera, float size)
        {
            float halfH = size + 1f, halfW = size * Camera.aspect + 2f;
            float left = camera.x - halfW, right = camera.x + halfW, bottom = camera.y - halfH, top = camera.y + halfH;
            _painter.Begin();
            var rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Def == null) continue;
                bool common = room.Def.Category == RoomCategory.Structure;
                if (!common && room.Occupancy == OccupancyState.Vacant) continue;
                // Nobody works in, or shops at, a room that is out of order.
                if (room.Fault > 0f) continue;
                float x0 = room.Column * WorldSpace.CellSize, y0 = WorldSpace.FloorY(room.Floor);
                if (x0 + room.Width < left || x0 > right || y0 + WorldSpace.FloorHeight < bottom || y0 > top) continue;
                if (common)
                {
                    if (!room.Reachable) continue;
                    bool lit = CelRooms.CommonRoomLit(room.BlueprintId, GameClock.Hour(sim.State.Clock.Tick), room.Visitors);
                    _painter.AddCommonRoom(room.BlueprintId, room.Id, room.Column, room.Floor, room.Width, room.Mirrored, room.Visitors, lit, _time);
                    continue;
                }
                int people = room.Def.VisitorCapacity > 0 ? room.Visitors : room.Present;
                if (people <= 0 && room.Def.VisitorCapacity == 0) continue;
                _painter.AddRoom(room.BlueprintId, room.Id, room.Column, room.Floor, room.Width, room.Mirrored, people, sim.IsLit(room), _time);
            }
            _painter.End(_mesh);
        }
    }
}
