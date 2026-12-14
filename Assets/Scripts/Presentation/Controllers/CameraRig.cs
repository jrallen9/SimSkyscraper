using System;
using Game.Presentation.Views;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Controllers
{
    /// <summary>
    /// Orthographic isometric camera (OD-07): pan, zoom, four fixed rotations and a selected floor.
    /// Holds no simulation state.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public Camera Camera;
        public float Pitch = 35f;
        public float PanSpeed = 1.2f;
        public float MinSize = 4f;
        public float MaxSize = 60f;
        public float Distance = 300f;

        private Vector3 _focus = new Vector3(16f, 0f, 6f);
        private int _quarterTurns;
        private int _minFloor;
        private int _maxFloor = 40;

        public int SelectedFloor { get; private set; }
        public event Action<int> FloorChanged;

        /// <summary>When false, keyboard and mouse are ignored (pointer is over the UI).</summary>
        public bool PointerInWorld = true;

        public void Configure(int minFloor, int maxFloor, int columns, int rows)
        {
            _minFloor = minFloor;
            _maxFloor = maxFloor;
            _focus = new Vector3(Mathf.Min(columns, 32) * 0.5f, 0f, Mathf.Min(rows, 12) * 0.5f);
            SetFloor(Mathf.Clamp(0, minFloor, maxFloor));
            Apply();
        }

        public void SetFloor(int floor)
        {
            floor = Mathf.Clamp(floor, _minFloor, _maxFloor);
            bool changed = floor != SelectedFloor;
            SelectedFloor = floor;
            _focus.y = WorldSpace.FloorY(floor);
            Apply();
            if (changed && FloorChanged != null) FloorChanged(floor);
        }

        public void Rotate(int quarterTurns)
        {
            _quarterTurns = ((_quarterTurns + quarterTurns) % 4 + 4) % 4;
            Apply();
        }

        private void Update()
        {
            if (Camera == null) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keys != null)
            {
                Vector2 move = Vector2.zero;
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) move.y += 1f;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) move.y -= 1f;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) move.x += 1f;
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) move.x -= 1f;
                if (move != Vector2.zero) Pan(move * (Camera.orthographicSize * PanSpeed * Time.unscaledDeltaTime));

                if (keys.qKey.wasPressedThisFrame) Rotate(-1);
                if (keys.eKey.wasPressedThisFrame) Rotate(1);
                if (keys.pageUpKey.wasPressedThisFrame || keys.rKey.wasPressedThisFrame) SetFloor(SelectedFloor + 1);
                if (keys.pageDownKey.wasPressedThisFrame || keys.fKey.wasPressedThisFrame) SetFloor(SelectedFloor - 1);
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
                    Pan(-delta * unitsPerPixel);
                }
            }
            Apply();
        }

        /// <summary>Moves the focus along the ground by screen-relative amounts.</summary>
        private void Pan(Vector2 amount)
        {
            Quaternion yaw = Quaternion.Euler(0f, Yaw, 0f);
            // Screen-up covers more ground than screen-right because the view is tilted.
            float upScale = 1f / Mathf.Max(0.2f, Mathf.Sin(Pitch * Mathf.Deg2Rad));
            _focus += yaw * new Vector3(amount.x, 0f, amount.y * upScale);
        }

        private float Yaw { get { return 45f + 90f * _quarterTurns; } }

        private void Apply()
        {
            if (Camera == null) return;
            Quaternion rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            Transform t = Camera.transform;
            t.rotation = rotation;
            t.position = _focus - rotation * Vector3.forward * Distance;
        }

        /// <summary>The cell under a screen point on the given floor. False when the ray misses the floor plane.</summary>
        public bool ScreenToCell(Vector2 screen, int floor, out int column, out int row)
        {
            column = 0; row = 0;
            if (Camera == null) return false;
            Ray ray = Camera.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            var plane = new Plane(Vector3.up, new Vector3(0f, WorldSpace.FloorY(floor), 0f));
            float distance;
            if (!plane.Raycast(ray, out distance)) return false;
            Vector3 hit = ray.GetPoint(distance);
            column = Mathf.FloorToInt(hit.x / WorldSpace.CellSize);
            row = Mathf.FloorToInt(hit.z / WorldSpace.CellSize);
            return true;
        }
    }
}
