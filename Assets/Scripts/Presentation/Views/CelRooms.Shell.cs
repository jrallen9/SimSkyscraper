using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        /// <summary>
        /// The unfinished shell behind a floor's plate, in the same flat style but quieter than any room:
        /// a back wall of panels with ribs and studs, conduit under the ceiling and a kerb along the floor.
        /// One mesh per floor, written into <paramref name="mesh"/>, one run of plate at a time.
        /// </summary>
        public static void FillShell(Mesh mesh, int floor, bool basement, List<int> runFrom, List<int> runTo, float height)
        {
            var b = new Builder();
            // A basement is a little darker.
            if (basement) b.Shade = new Color(0.8f, 0.82f, 0.88f);
            b.Offset = new Vector3(0f, WorldSpace.FloorY(floor), WorldSpace.BackdropZ);

            var wall = new Color32(182, 188, 196, 255);
            var band = new Color32(160, 166, 176, 255);
            var line = new Color32(132, 140, 152, 255);
            var rib = new Color32(150, 157, 168, 255);
            var stud = new Color32(166, 172, 182, 255);
            var kerb = new Color32(136, 142, 152, 255);
            var kerbTop = new Color32(158, 164, 174, 255);
            var pipe = new Color32(120, 128, 142, 255);
            var pipeLight = new Color32(150, 158, 170, 255);

            for (int r = 0; r < runFrom.Count; r++)
            {
                float x0 = runFrom[r] * WorldSpace.CellSize, x1 = runTo[r] * WorldSpace.CellSize;
                b.Layer = 0;
                b.Rect(x0, 0f, x1, height, wall);
                // Under the ceiling: a darker band with a conduit run along it.
                b.Rect(x0, height - 0.19f, x1, height, band);
                b.Rect(x0, height - 0.2f, x1, height - 0.19f, line);
                b.Rect(x0, height - 0.13f, x1, height - 0.095f, pipe);
                b.Rect(x0, height - 0.1f, x1, height - 0.095f, pipeLight);
                // Along the floor: a kerb.
                b.Rect(x0, 0f, x1, 0.1f, kerb);
                b.Rect(x0, 0.1f, x1, 0.115f, kerbTop);

                int perCell = b.Layer;
                for (int c = runFrom[r]; c < runTo[r]; c++)
                {
                    b.Layer = perCell;
                    float x = c * WorldSpace.CellSize;
                    // A rib between panels, three studs in each, and a clamp holding the conduit.
                    b.Rect(x, 0.115f, x + 0.03f, height - 0.2f, rib);
                    for (int s = 1; s <= 3; s++) b.Rect(x + 0.25f * s, 0.115f, x + 0.25f * s + 0.022f, height - 0.2f, stud);
                    b.Rect(x + 0.46f, height - 0.145f, x + 0.54f, height - 0.085f, line);
                }
            }
            b.Fill(mesh);
        }

        private static readonly List<Game.Simulation.Blueprints.CrownShape> CrownScratch = new List<Game.Simulation.Blueprints.CrownShape>();
        private static readonly Vector2[][] CrownPoints = { null, null, null, new Vector2[3], new Vector2[4] };

        /// <summary>
        /// The crown on the roof for the owner's standing (Formulas.md 79), on the back wall's plane above the highest floor. The
        /// shapes come from <see cref="Game.Simulation.Blueprints.CrownArt"/>; a rank of 0 leaves the mesh empty.
        /// </summary>
        public static void FillCrown(Mesh mesh, int rank, int floor, int fromColumn, int toColumn)
        {
            var b = new Builder();
            b.Offset = new Vector3(fromColumn * WorldSpace.CellSize, WorldSpace.FloorY(floor + 1), WorldSpace.BackdropZ);
            Game.Simulation.Blueprints.CrownArt.Shapes(rank, (toColumn - fromColumn) * WorldSpace.CellSize, CrownScratch);
            for (int i = 0; i < CrownScratch.Count; i++)
            {
                Game.Simulation.Blueprints.CrownShape shape = CrownScratch[i];
                Vector2[] points = CrownPoints[shape.Points.Length / 2];
                for (int k = 0; k < points.Length; k++) points[k] = new Vector2(shape.Points[2 * k], shape.Points[2 * k + 1]);
                b.Polygon(new Color32((byte)(shape.Colour >> 16), (byte)(shape.Colour >> 8), (byte)shape.Colour, 255), points);
            }
            b.Fill(mesh);
        }
    }
}
