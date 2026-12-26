using UnityEngine;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Shows the building plot from the side: the earth below ground level, and a thin frame around
    /// the whole buildable area, basements included, so its edges and limits are visible.
    /// </summary>
    public sealed class PlotView : MonoBehaviour
    {
        public float BorderWidth = 0.12f;
        /// <summary>How far the ground is drawn below ground level and past the sides of the plot.</summary>
        public float GroundDepth = 200f;
        public float GroundOverhang = 300f;

        private static readonly Color32 GroundColour = new Color32(74, 52, 38, 255);
        private static readonly Color32 BorderColour = new Color32(255, 150, 40, 255);

        private GameObject _ground;
        private readonly GameObject[] _border = new GameObject[4];
        private bool _borderShown = true;

        /// <summary>The frame is a guide for building. The title screen hides it; the earth stays.</summary>
        public void ShowBorder(bool show)
        {
            _borderShown = show;
            for (int i = 0; i < _border.Length; i++)
                if (_border[i] != null) _border[i].SetActive(show);
        }

        public void Configure(int columns, int minFloor, int maxFloor)
        {
            if (_ground == null) _ground = WorldSpace.NewBox("Plot ground", transform, Vector3.zero, Vector3.one, GroundColour);
            for (int i = 0; i < _border.Length; i++)
                if (_border[i] == null) _border[i] = WorldSpace.NewBox("Plot border", transform, Vector3.zero, Vector3.one, BorderColour);

            float w = columns * WorldSpace.CellSize, b = BorderWidth;
            // The earth starts just under ground level and lies behind the tower, so basement floors are drawn in front of it.
            float top = WorldSpace.FloorY(0) - 0.01f;
            float bottom = WorldSpace.FloorY(minFloor) - WorldSpace.SlabThickness;
            float roof = WorldSpace.FloorY(maxFloor + 1);
            Place(_ground, new Vector3(w * 0.5f, top - GroundDepth * 0.5f, WorldSpace.BackdropZ + 0.3f), new Vector3(w + 2f * GroundOverhang, GroundDepth, 0.1f));
            // The frame lies just outside the plot, behind the tower and in front of the earth, so it never covers a buildable cell.
            float z = WorldSpace.BackdropZ + 0.1f;
            Place(_border[0], new Vector3(-b * 0.5f, (bottom + roof) * 0.5f, z), new Vector3(b, roof - bottom, 0.05f));
            Place(_border[1], new Vector3(w + b * 0.5f, (bottom + roof) * 0.5f, z), new Vector3(b, roof - bottom, 0.05f));
            Place(_border[2], new Vector3(w * 0.5f, roof + b * 0.5f, z), new Vector3(w + 2f * b, b, 0.05f));
            Place(_border[3], new Vector3(w * 0.5f, bottom - b * 0.5f, z), new Vector3(w + 2f * b, b, 0.05f));
            ShowBorder(_borderShown);
        }

        private static void Place(GameObject go, Vector3 centre, Vector3 size)
        {
            go.transform.position = centre;
            go.transform.localScale = size;
        }
    }
}
