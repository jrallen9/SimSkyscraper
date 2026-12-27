using Game.Presentation.Views;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The minimap at the lower right, beside the overlay icon: the whole plot seen from the side, with each room
    /// as a coloured block, floors and shafts as lines, and the camera's view as an outline. Click or drag on it to move the camera.
    /// The tower layer is redrawn at most a few times a second; only the view outline follows the camera every frame.
    /// </summary>
    public sealed partial class Hud
    {
        private const float MinimapBoxWidth = MinimapSlotWidth - 12f, MinimapBoxHeight = 150f, MinimapRedrawSeconds = 0.5f;
        private VisualElement _minimap, _minimapView;
        private MinimapMap _minimapMap;
        private float _minimapNextRedraw;
        private Vector2 _minimapLastFocus;
        private float _minimapLastSize = -1f;
        private bool _minimapDragging;

        private void BuildMinimap(VisualElement root)
        {
            _minimap = new VisualElement();
            _minimap.name = "Minimap";
            _minimap.tooltip = Loc.T("minimap.click_or_drag_to_move_the");
            _minimap.style.position = Position.Absolute;
            _minimap.style.right = 12f;
            _minimap.style.bottom = OverlayIconBottom;
            _minimap.style.width = MinimapBoxWidth;
            _minimap.style.height = MinimapBoxHeight;
            _minimap.style.backgroundColor = Panel;
            _minimap.generateVisualContent += DrawMinimapTower;
            _minimap.RegisterCallback<PointerDownEvent>(OnMinimapDown);
            _minimap.RegisterCallback<PointerMoveEvent>(OnMinimapMove);
            _minimap.RegisterCallback<PointerUpEvent>(OnMinimapUp);
            root.Add(_minimap);

            // The view outline is its own layer, so panning repaints one rectangle and not the tower.
            _minimapView = new VisualElement();
            _minimapView.pickingMode = PickingMode.Ignore;
            _minimapView.style.position = Position.Absolute;
            _minimapView.style.left = _minimapView.style.top = 0;
            _minimapView.style.right = _minimapView.style.bottom = 0;
            _minimapView.generateVisualContent += DrawMinimapView;
            _minimap.Add(_minimapView);
        }

        private void UpdateMinimap()
        {
            if (_minimap == null || Rig == null) return;
            if (Time.unscaledTime >= _minimapNextRedraw)
            {
                _minimapNextRedraw = Time.unscaledTime + MinimapRedrawSeconds;
                _minimap.MarkDirtyRepaint();
            }
            if (Rig.Focus != _minimapLastFocus || Rig.ViewSize != _minimapLastSize)
            {
                _minimapLastFocus = Rig.Focus;
                _minimapLastSize = Rig.ViewSize;
                _minimapView.MarkDirtyRepaint();
            }
        }

        private bool TryFitMinimap(out TowerSim sim)
        {
            sim = Runner != null ? Runner.Sim : null;
            if (sim == null) return false;
            Game.Simulation.Tower.TowerGrid grid = sim.Grid;
            float bottom = WorldSpace.FloorY(grid.MinFloor), top = WorldSpace.FloorY(grid.MaxFloor + 1);
            _minimapMap = MinimapMap.Fit(0f, bottom, grid.Columns * WorldSpace.CellSize, top - bottom, MinimapBoxWidth, MinimapBoxHeight);
            return true;
        }

        private static Color MinimapRoomColour(RoomState room)
        {
            if (!room.Reachable) return new Color(0.85f, 0.25f, 0.25f, 1f);
            if (room.Def.Category == RoomCategory.Entrance || room.Def.Category == RoomCategory.Structure) return new Color(0.9f, 0.85f, 0.6f, 1f);
            Color c;
            switch (room.Def.Category)
            {
                case RoomCategory.Residential: c = new Color(0.43f, 0.75f, 0.47f, 1f); break;
                case RoomCategory.Commercial: c = new Color(0.86f, 0.47f, 0.67f, 1f); break;
                default: c = new Color(0.39f, 0.59f, 0.86f, 1f); break;
            }
            return room.Occupancy == OccupancyState.Vacant ? Color.Lerp(c, new Color(0.3f, 0.32f, 0.38f, 1f), 0.65f) : c;
        }

        private void DrawMinimapTower(MeshGenerationContext ctx)
        {
            TowerSim sim;
            if (!TryFitMinimap(out sim)) return;
            Painter2D p = ctx.painter2D;
            MinimapMap map = _minimapMap;
            float cell = WorldSpace.CellSize, floorH = WorldSpace.FloorHeight;
            Game.Simulation.Tower.TowerGrid grid = sim.Grid;

            // The plot, and the ground line.
            Vector2 a = map.WorldToMap(0f, WorldSpace.FloorY(grid.MaxFloor + 1)), b = map.WorldToMap(grid.Columns * cell, WorldSpace.FloorY(grid.MinFloor));
            p.fillColor = new Color(0.12f, 0.14f, 0.19f, 1f);
            p.BeginPath(); Rect(p, a, b); p.Fill();
            Vector2 g0 = map.WorldToMap(0f, 0f), g1 = map.WorldToMap(grid.Columns * cell, 0f);
            p.strokeColor = new Color(0.45f, 0.5f, 0.6f, 1f);
            p.lineWidth = 1f;
            p.BeginPath(); p.MoveTo(g0); p.LineTo(g1); p.Stroke();

            // Floor plate, as runs of neighbouring cells (the list is sorted).
            p.fillColor = new Color(0.62f, 0.66f, 0.74f, 1f);
            int perFloor = grid.CellsPerFloor, count = sim.State.FloorCells.Count, i = 0;
            float thick = Mathf.Max(1f, map.Scale * 0.25f);
            while (i < count)
            {
                int start = sim.State.FloorCells[i], end = start;
                while (i + 1 < count && sim.State.FloorCells[i + 1] == end + 1 && (end + 1) / grid.Columns == start / grid.Columns) { i++; end++; }
                i++;
                int column = start % grid.Columns, floor = start / perFloor + grid.MinFloor;
                float y = WorldSpace.FloorY(floor);
                Vector2 s0 = map.WorldToMap(column * cell, y), s1 = map.WorldToMap((column + (end - start) + 1) * cell, y);
                p.BeginPath(); Rect(p, new Vector2(s0.x, s0.y - thick), new Vector2(s1.x, s0.y)); p.Fill();
            }

            var rooms = sim.State.Rooms;
            for (int r = 0; r < rooms.Count; r++)
            {
                RoomState room = rooms[r];
                float y0 = WorldSpace.FloorY(room.Floor);
                Vector2 r0 = map.WorldToMap(room.Column * cell, y0 + floorH - 0.1f), r1 = map.WorldToMap((room.Column + room.Width) * cell, y0 + 0.05f);
                p.fillColor = MinimapRoomColour(room);
                p.BeginPath(); Rect(p, r0, r1); p.Fill();
            }

            // Elevator and stair shafts.
            p.strokeColor = new Color(0.95f, 0.95f, 1f, 0.9f);
            p.lineWidth = Mathf.Max(1f, map.Scale * 0.6f);
            var transports = sim.State.Transports;
            for (int t = 0; t < transports.Count; t++)
            {
                TransportState tr = transports[t];
                float x = (tr.Column + 0.5f) * cell;
                p.BeginPath();
                p.MoveTo(map.WorldToMap(x, WorldSpace.FloorY(tr.BottomFloor)));
                p.LineTo(map.WorldToMap(x, WorldSpace.FloorY(tr.TopFloor + 1)));
                p.Stroke();
            }
        }

        private static void Rect(Painter2D p, Vector2 topLeft, Vector2 bottomRight)
        {
            p.MoveTo(topLeft);
            p.LineTo(new Vector2(bottomRight.x, topLeft.y));
            p.LineTo(bottomRight);
            p.LineTo(new Vector2(topLeft.x, bottomRight.y));
            p.ClosePath();
        }

        private void DrawMinimapView(MeshGenerationContext ctx)
        {
            TowerSim sim;
            if (Rig == null || !TryFitMinimap(out sim)) return;
            Vector2 focus = Rig.Focus;
            float halfH = Rig.ViewSize, halfW = Rig.ViewSize * Rig.ViewAspect;
            Vector2 tl = _minimapMap.WorldToMap(focus.x - halfW, focus.y + halfH), br = _minimapMap.WorldToMap(focus.x + halfW, focus.y - halfH);
            Painter2D p = ctx.painter2D;
            p.strokeColor = new Color(1f, 0.85f, 0.25f, 1f);
            p.lineWidth = 1.5f;
            p.BeginPath(); Rect(p, tl, br); p.Stroke();
        }

        private void MinimapMoveCamera(Vector2 local)
        {
            if (Rig == null || !TryFitMinimap(out _)) return;
            Vector2 world = _minimapMap.MapToWorld(local);
            Rig.CenterOn(world.x, world.y);
            _minimapView.MarkDirtyRepaint();
        }

        private void OnMinimapDown(PointerDownEvent e)
        {
            if (e.button != 0) return;
            _minimapDragging = true;
            _minimap.CapturePointer(e.pointerId);
            MinimapMoveCamera(e.localPosition);
            e.StopPropagation();
        }

        private void OnMinimapMove(PointerMoveEvent e)
        {
            if (_minimapDragging) MinimapMoveCamera(e.localPosition);
        }

        private void OnMinimapUp(PointerUpEvent e)
        {
            if (!_minimapDragging) return;
            _minimapDragging = false;
            _minimap.ReleasePointer(e.pointerId);
        }
    }
}
