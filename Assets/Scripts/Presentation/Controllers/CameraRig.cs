using Game.Presentation.Views;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Controllers
{
    /// <summary>
    /// Orthographic camera that looks at the tower from the side (ADR003): pan along the columns and
    /// up the floors, and zoom. Every floor is on screen at once, so there is no selected floor and
    /// no rotation. Holds no simulation state.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Camera Camera;
        public float PanSpeed = 1.2f;
        public float MinSize = 3f;
        public float MaxSize = 120f; // a 130-floor tower is about 196 units tall
        public float Distance = 300f;
        /// <summary>World units the view may be panned past the edge of the plot.</summary>
        public float PanMargin = 6f;

        private Vector2 _focus = new Vector2(24f, 8f);
        private float _width = 96f, _height = 60f, _bottom;

        /// <summary>When false, keyboard and mouse are ignored (pointer is over the UI).</summary>
        public bool PointerInWorld = true;
        /// <summary>False while a screen that is not the game has the keyboard (the title screen), so its keys do not move the camera.</summary>
        public bool KeysEnabled = true;

        public void Configure(int minFloor, int maxFloor, int columns)
        {
            _width = columns * WorldSpace.CellSize;
            _bottom = WorldSpace.FloorY(minFloor);
            _height = WorldSpace.FloorY(maxFloor + 1) - _bottom;
            // Start on the middle of the plot with the ground near the bottom of the screen.
            // Start zoomed out far enough to see both edges of the plot.
            if (Camera != null) Camera.orthographicSize = Mathf.Clamp(_width * 0.54f / Mathf.Max(0.5f, Camera.aspect), MinSize, MaxSize);
            float size = Camera != null ? Camera.orthographicSize : 12f;
            _focus = new Vector2(_width * 0.5f, WorldSpace.FloorY(0) + size * 0.7f);
            Apply();
        }

        /// <summary>Fits the whole of a built tower on screen: its rooms, floors and shafts, with a little room around them.</summary>
        public void Frame(Game.Simulation.Core.TowerSim sim)
        {
            if (Camera == null || sim == null) return;
            int left = int.MaxValue, right = int.MinValue, top = 0, bottom = 0;
            var grid = sim.Grid;
            foreach (int cell in sim.State.FloorCells)
            {
                int column = cell % grid.Columns, floor = cell / grid.CellsPerFloor + grid.MinFloor;
                if (column < left) left = column;
                if (column + 1 > right) right = column + 1;
                if (floor > top) top = floor;
                if (floor < bottom) bottom = floor;
            }
            if (left > right) return;
            float x0 = left * WorldSpace.CellSize, x1 = right * WorldSpace.CellSize;
            float y0 = WorldSpace.FloorY(bottom), y1 = WorldSpace.FloorY(top + 1);
            float byHeight = (y1 - y0) * 0.5f * 1.12f, byWidth = (x1 - x0) * 0.5f * 1.12f / Mathf.Max(0.5f, Camera.aspect);
            Camera.orthographicSize = Mathf.Clamp(Mathf.Max(byHeight, byWidth), MinSize, MaxSize);
            _focus = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
            Apply();
        }

        /// <summary>Where the camera looks, in world units.</summary>
        public Vector2 Focus { get { return _focus; } }
        /// <summary>Half the height of the view in world units.</summary>
        public float ViewSize { get { return Camera != null ? Camera.orthographicSize : 0f; } }
        public float ViewAspect { get { return Camera != null ? Mathf.Max(0.5f, Camera.aspect) : 1f; } }

        /// <summary>Centres the view on a world point, kept inside the pan limits.</summary>
        public void CenterOn(float x, float y)
        {
            _focus = new Vector2(x, y);
            Apply();
        }

        /// <summary>Centres the view on a cell, for example the landing an alert is about.</summary>
        public void LookAt(float column, int floor)
        {
            _focus = new Vector2((column + 0.5f) * WorldSpace.CellSize, WorldSpace.FloorY(floor) + WorldSpace.FloorHeight * 0.5f);
            Apply();
        }

        private void Update()
        {
            if (Camera == null) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys != null && KeysEnabled)
            {
                Vector2 move = Vector2.zero;
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) move.y += 1f;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) move.y -= 1f;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) move.x += 1f;
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) move.x -= 1f;
                if (move != Vector2.zero) _focus += move * (Camera.orthographicSize * PanSpeed * Time.unscaledDeltaTime);
            }
            if (mouse != null && PointerInWorld)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    float factor = scroll > 0f ? 0.9f : 1.1f;
                    Camera.orthographicSize = Mathf.Clamp(Camera.orthographicSize * factor, MinSize, MaxSize);
                }
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    float unitsPerPixel = Camera.orthographicSize * 2f / Mathf.Max(1, Screen.height);
                    _focus -= delta * unitsPerPixel;
                }
            }
            Apply();
        }

        private void Apply()
        {
            if (Camera == null) return;
            _focus.x = Mathf.Clamp(_focus.x, -PanMargin, _width + PanMargin);
            _focus.y = Mathf.Clamp(_focus.y, _bottom - PanMargin, _bottom + _height + PanMargin);
            Transform t = Camera.transform;
            t.rotation = Quaternion.identity;
            t.position = new Vector3(_focus.x, _focus.y, -Distance);
        }

        /// <summary>The column and floor under a screen point. They can lie outside the plot.</summary>
        public bool ScreenToCell(Vector2 screen, out int column, out int floor)
        {
            column = 0; floor = 0;
            if (Camera == null) return false;
            Vector3 world = Camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, Distance));
            column = Mathf.FloorToInt(world.x / WorldSpace.CellSize);
            floor = Mathf.FloorToInt(world.y / WorldSpace.FloorHeight);
            return true;
        }
    }
}
