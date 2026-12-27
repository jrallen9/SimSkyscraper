using System;
using System.Collections.Generic;
using Game.Simulation.Tower;

namespace Game.Simulation.Blueprints
{
    /// <summary>One flat-coloured shape of the roof crown: a convex polygon, its points in order round its edge.</summary>
    public struct CrownShape
    {
        /// <summary>x, y pairs in metres. x runs from the left end of the roof, y up from the roof.</summary>
        public float[] Points;
        /// <summary>0xRRGGBB.</summary>
        public uint Colour;
        /// <summary>True for lamps and lit windows, which keep their colour at night.</summary>
        public bool Lit;
    }

    /// <summary>
    /// The crown the roof wears for the owner's standing (Formulas.md 79): where it stands and what it is made of. Kept on the
    /// simulation side as plain shapes, like the toolbar icons, so that it can be tested and previewed without the engine.
    /// Rank 1 is a plain crown: a parapet with a gilt cap, a finial at each end and a mast. Rank 2 is lit: stepped tiers with
    /// lit windows and a beacon. Rank 3 is the great crown: a spire with a sunburst behind it.
    /// </summary>
    public static class CrownArt
    {
        public const uint Stone = 0xC9CED6, StoneDark = 0xA4ABB8, StoneLight = 0xE1E5EA, Gold = 0xD9A92F, GoldLight = 0xF4D676, Window = 0xFFE9A0, Beacon = 0xFF5A4A, Ray = 0xEBC35A;

        /// <summary>The crown stands on the widest unbroken run of floor on the highest floor that has any. False when nothing is built above ground.</summary>
        public static bool Find(TowerGrid grid, out int floor, out int fromColumn, out int toColumn)
        {
            floor = 0; fromColumn = 0; toColumn = 0;
            for (int f = grid.MinFloor + grid.FloorCount - 1; f >= 1; f--)
            {
                int best = 0, start = -1;
                for (int column = 0; column <= grid.Columns; column++)
                {
                    bool any = false;
                    for (int row = 0; row < grid.Rows && column < grid.Columns; row++) any |= grid.Plate[grid.Index(column, row, f)];
                    if (any) { if (start < 0) start = column; continue; }
                    if (start < 0) continue;
                    if (column - start > best) { best = column - start; fromColumn = start; toColumn = column; }
                    start = -1;
                }
                if (best > 0) { floor = f; return true; }
            }
            return false;
        }

        /// <summary>How high the crown of a rank reaches above the roof on a roof this wide, in metres.</summary>
        public static float Height(int rank, float width)
        {
            float k = Scale(width);
            return rank <= 0 ? 0f : rank == 1 ? 2.3f * k : rank == 2 ? 3.4f * k : 5.2f * k;
        }

        // A narrow roof gets a smaller crown: everything is sized for a roof of twelve metres or more.
        private static float Scale(float width) { return Math.Max(0.35f, Math.Min(1f, width / 12f)); }

        /// <summary>Fills the list with the crown's shapes, back to front. Nothing for rank 0 or a roof under two metres.</summary>
        public static void Shapes(int rank, float width, List<CrownShape> into)
        {
            into.Clear();
            if (rank <= 0 || width < 2f) return;
            if (rank > 3) rank = 3;
            float k = Scale(width), c = width * 0.5f;
            float cap = 0.24f * k;

            if (rank >= 3)
            {
                // The sunburst: seven rays fanning out behind the spire.
                for (int i = -3; i <= 3; i++)
                {
                    double a = Math.PI / 2 + i * 0.3;
                    float len = (i % 2 == 0 ? 3.6f : 2.9f) * k, half = 0.09f * k;
                    float bx = c, by = 1.2f * k;
                    float tx = bx + (float)Math.Cos(a) * len, ty = by + (float)Math.Sin(a) * len;
                    float nx = -(float)Math.Sin(a) * half * 2.2f, ny = (float)Math.Cos(a) * half * 2.2f;
                    Add(into, Ray, false, bx - nx, by - ny, tx, ty, bx + nx, by + ny);
                }
            }

            // The parapet along the whole roof, with its gilt cap.
            Rect(into, Stone, 0f, 0f, width, 0.18f * k);
            Rect(into, StoneDark, 0f, 0f, width, 0.04f * k);
            Rect(into, Gold, 0f, 0.18f * k, width, cap);
            Rect(into, GoldLight, 0f, cap - 0.02f * k, width, cap);

            // A finial at each end.
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? 0.1f * k : width - 0.34f * k;
                Rect(into, Stone, x, 0f, x + 0.24f * k, 0.62f * k);
                Rect(into, StoneLight, x, 0f, x + 0.06f * k, 0.62f * k);
                Add(into, Gold, false, x - 0.03f * k, 0.62f * k, x + 0.27f * k, 0.62f * k, x + 0.12f * k, 1.0f * k);
            }

            if (rank >= 3)
            {
                // The great crown's battlement: a gilt tooth every metre and a half between the finials and the tiers.
                float spacing = 1.5f * k;
                for (float x = 0.8f * k; x < width - 0.9f * k; x += spacing)
                {
                    if (Math.Abs(x + 0.1f * k - c) < 3.3f * k) continue;
                    Rect(into, Gold, x, cap, x + 0.2f * k, cap + 0.16f * k);
                }
            }

            // The tiers. A plain crown has one low plinth; a lit crown steps up twice more, with lit windows.
            float h1 = rank == 1 ? 1.4f * k : 3.0f * k, top1 = rank == 1 ? 0.55f * k : 0.8f * k;
            Tier(into, c, h1, cap, top1, k, rank >= 2 ? (int)Math.Max(2, Math.Round(h1 * 2 / (0.7f * k))) : 0);
            float top = top1;
            if (rank >= 2)
            {
                Tier(into, c, 1.9f * k, top1, 1.3f * k, k, 5);
                Tier(into, c, 0.9f * k, 1.3f * k, 1.75f * k, k, 2);
                top = 1.75f * k;
            }

            if (rank >= 3)
            {
                // Fins either side of the top tier, and the spire.
                Add(into, StoneDark, false, c - 1.9f * k, 0.8f * k, c - 1.2f * k, 0.8f * k, c - 1.2f * k, 2.4f * k);
                Add(into, StoneDark, false, c + 1.2f * k, 0.8f * k, c + 1.9f * k, 0.8f * k, c + 1.2f * k, 2.4f * k);
                Add(into, Stone, false, c - 0.45f * k, top, c + 0.45f * k, top, c, 4.6f * k);
                Add(into, StoneLight, false, c - 0.45f * k, top, c - 0.2f * k, top, c, 4.6f * k);
                Rect(into, Gold, c - 0.5f * k, top, c + 0.5f * k, top + 0.08f * k);
                Rect(into, Gold, c - 0.035f * k, 4.5f * k, c + 0.035f * k, 5.0f * k);
                Diamond(into, Beacon, true, c, 5.05f * k, 0.13f * k);
            }
            else
            {
                // The mast, with a beacon on the lit crown.
                float mast = rank == 1 ? 2.1f * k : 3.1f * k;
                Rect(into, StoneDark, c - 0.05f * k, top, c + 0.05f * k, mast);
                Rect(into, Gold, c - 0.16f * k, top, c + 0.16f * k, top + 0.08f * k);
                if (rank == 1) Diamond(into, Gold, false, c, mast + 0.05f * k, 0.1f * k);
                else Diamond(into, Beacon, true, c, mast + 0.08f * k, 0.13f * k);
            }
        }

        private static void Tier(List<CrownShape> into, float c, float half, float y0, float y1, float k, int windows)
        {
            Rect(into, Stone, c - half, y0, c + half, y1);
            Rect(into, StoneLight, c - half, y0, c - half + 0.08f * k, y1);
            Rect(into, StoneDark, c + half - 0.08f * k, y0, c + half, y1);
            Rect(into, Gold, c - half - 0.05f * k, y1 - 0.07f * k, c + half + 0.05f * k, y1);
            if (windows <= 0) return;
            float gap = half * 2f / windows, w = Math.Min(0.22f * k, gap * 0.4f), inset = (y1 - y0) * 0.22f;
            for (int i = 0; i < windows; i++)
            {
                float x = c - half + gap * (i + 0.5f);
                Add(into, Window, true, x - w * 0.5f, y0 + inset, x + w * 0.5f, y0 + inset, x + w * 0.5f, y1 - inset - 0.07f * k, x - w * 0.5f, y1 - inset - 0.07f * k);
            }
        }

        private static void Rect(List<CrownShape> into, uint colour, float x0, float y0, float x1, float y1)
        {
            Add(into, colour, false, x0, y0, x1, y0, x1, y1, x0, y1);
        }

        private static void Diamond(List<CrownShape> into, uint colour, bool lit, float x, float y, float r)
        {
            Add(into, colour, lit, x, y - r, x + r, y, x, y + r, x - r, y);
        }

        private static void Add(List<CrownShape> into, uint colour, bool lit, params float[] points)
        {
            into.Add(new CrownShape { Points = points, Colour = colour, Lit = lit });
        }
    }
}
