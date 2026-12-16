using UnityEngine;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Shows the building plot: a ground slab the size of the grid, and a border that follows the
    /// selected floor so the edge of the buildable area is visible at any height.
    /// </summary>
    public sealed class PlotView : MonoBehaviour
    {
        public float BorderWidth = 0.12f;

        private static readonly Color32 GroundColour = new Color32(118, 132, 120, 255);
        private static readonly Color32 BorderColour = new Color32(255, 150, 40, 255);

        private GameObject _ground;
        private readonly GameObject[] _border = new GameObject[4];
        private int _columns, _rows, _floor;

        public void Configure(int columns, int rows, int minFloor)
        {
            _columns = columns;
            _rows = rows;
            const float thickness = 0.1f;
            if (_ground == null) _ground = WorldSpace.NewBox("Plot ground", transform, Vector3.zero, Vector3.one, GroundColour);
            // Below the underside of a floor plate (0.12 down), so neither a slab nor an outer wall
            // on the plot edge shares a plane with it and flickers.
            _ground.transform.position = WorldSpace.BoxCentre(0, 0, minFloor, columns, rows, thickness) - new Vector3(0f, thickness + 0.13f, 0f);
            _ground.transform.localScale = new Vector3(columns * WorldSpace.CellSize, thickness, rows * WorldSpace.CellSize);
            for (int i = 0; i < _border.Length; i++)
                if (_border[i] == null) _border[i] = WorldSpace.NewBox("Plot border", transform, Vector3.zero, Vector3.one, BorderColour);
            SetFloor(_floor);
        }

        /// <summary>Moves the border to the given floor's level.</summary>
        public void SetFloor(int floor)
        {
            _floor = floor;
            if (_border[0] == null) return;
            float y = WorldSpace.FloorY(floor) + 0.02f;
            float w = _columns * WorldSpace.CellSize, d = _rows * WorldSpace.CellSize, b = BorderWidth;
            // The border lies just outside the plot, so it never covers a buildable cell.
            Place(_border[0], new Vector3(w * 0.5f, y, -b * 0.5f), new Vector3(w + 2f * b, 0.04f, b));
            Place(_border[1], new Vector3(w * 0.5f, y, d + b * 0.5f), new Vector3(w + 2f * b, 0.04f, b));
            Place(_border[2], new Vector3(-b * 0.5f, y, d * 0.5f), new Vector3(b, 0.04f, d));
            Place(_border[3], new Vector3(w + b * 0.5f, y, d * 0.5f), new Vector3(b, 0.04f, d));
        }

        private static void Place(GameObject go, Vector3 centre, Vector3 size)
        {
            go.transform.position = centre;
            go.transform.localScale = size;
        }
    }
}
