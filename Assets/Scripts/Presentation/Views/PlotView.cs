using UnityEngine;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Shows the building plot from the side: the ground under it, and a thin frame around the
    /// whole buildable area, so its edges and its height limit are visible.
    /// </summary>
    public sealed class PlotView : MonoBehaviour
    {
        public float BorderWidth = 0.12f;
        /// <summary>How far the ground is drawn below ground level and past the sides of the plot.</summary>
        public float GroundDepth = 200f;
        public float GroundOverhang = 300f;

        private static readonly Color32 GroundColour = new Color32(118, 132, 120, 255);
        private static readonly Color32 BorderColour = new Color32(255, 150, 40, 255);

        private GameObject _ground;
        private readonly GameObject[] _border = new GameObject[3];

        public void Configure(int columns, int minFloor, int maxFloor)
        {
            if (_ground == null) _ground = WorldSpace.NewBox("Plot ground", transform, Vector3.zero, Vector3.one, GroundColour);
            for (int i = 0; i < _border.Length; i++)
                if (_border[i] == null) _border[i] = WorldSpace.NewBox("Plot border", transform, Vector3.zero, Vector3.one, BorderColour);

            float w = columns * WorldSpace.CellSize, b = BorderWidth;
            // The top of the ground sits just under the underside of a ground-floor slab, so the two never share a plane.
            float top = WorldSpace.FloorY(minFloor) - WorldSpace.SlabThickness - 0.01f;
            float roof = WorldSpace.FloorY(maxFloor + 1);
            Place(_ground, new Vector3(w * 0.5f, top - GroundDepth * 0.5f, 0.5f), new Vector3(w + 2f * GroundOverhang, GroundDepth, 1.4f));
            // The frame lies just outside the plot and behind everything, so it never covers a buildable cell.
            float z = WorldSpace.BackdropZ + 0.1f;
            Place(_border[0], new Vector3(-b * 0.5f, (top + roof) * 0.5f, z), new Vector3(b, roof - top, 0.05f));
            Place(_border[1], new Vector3(w + b * 0.5f, (top + roof) * 0.5f, z), new Vector3(b, roof - top, 0.05f));
            Place(_border[2], new Vector3(w * 0.5f, roof + b * 0.5f, z), new Vector3(w + 2f * b, b, 0.05f));
        }

        private static void Place(GameObject go, Vector3 centre, Vector3 size)
        {
            go.transform.position = centre;
            go.transform.localScale = size;
        }
    }
}
