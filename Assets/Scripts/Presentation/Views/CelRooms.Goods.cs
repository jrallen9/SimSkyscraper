using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The rooms that move and grow goods, run by the tower itself: loading dock (five cells), storage (four), hydroponics (five). ----
        //      The door is in cell 1 (x 1.23 to 1.77); each has two looks. ----

        private static readonly Color32 CrateBrown = new Color32(196, 150, 96, 255);
        private static readonly Color32 CrateBlue = new Color32(96, 150, 214, 255);

        /// <summary>A shipping crate with a strap and a lit tag.</summary>
        private static void Crate(Builder b, Palette p, float x, float y, float w, float h, Color32 colour)
        {
            b.Panel(x, y, x + w, y + h, 0.02f, colour);
            b.Rect(x + w * 0.5f - 0.015f, y, x + w * 0.5f + 0.015f, y + h, Ink);
            b.Rect(x, y + h * 0.5f - 0.012f, x + w, y + h * 0.5f + 0.012f, Ink);
            b.Rect(x + w * 0.12f, y + h * 0.7f, x + w * 0.3f, y + h * 0.82f, On(p, p.Screen));
        }

        private static void Hazard(Builder b, float x0, float y0, float x1, float y1)
        {
            b.Rect(x0, y0, x1, y1, Ink);
            float step = (y1 - y0) * 1.6f;
            for (float x = x0 + 0.02f; x + step * 0.5f < x1; x += step)
                b.Polygon(HazardOrange, new Vector2(x, y0), new Vector2(x + step * 0.5f, y0), new Vector2(x + step * 0.5f + (y1 - y0) * 0.4f, y1), new Vector2(x + (y1 - y0) * 0.4f, y1));
        }

        // ---- Loading dock ----

        private static void LoadingDock(Builder b, Palette p, int cells, int style)
        {
            float right = cells * WorldSpace.CellSize;
            // Left of the door: a parcel desk with a scanner and crates stacked to the wall.
            b.Panel(0.14f, 0.11f, 1.08f, 0.4f, 0.03f, p.Desk);
            b.Rect(0.2f, 0.4f, 1.02f, 0.43f, p.Trim);
            b.Rect(0.5f, 0.43f, 0.54f, 0.52f, Ink);
            Monitor(b, p, 0.52f, 0.52f);
            Crate(b, p, 0.18f, 0.43f, 0.22f, 0.18f, CrateBrown);
            b.Panel(0.7f, 0.43f, 0.98f, 0.5f, 0.02f, p.Paper);
            Display(b, p, 0.2f, 0.76f, 0.9f, 1.04f);

            if (style == 2) { DockGantry(b, p, 1.95f, right - 0.14f); return; }

            // The bay: a frame of hazard tape around a half-raised shutter and the black beyond it.
            float x0 = 2.0f, x1 = 3.6f;
            Hazard(b, x0 - 0.1f, 0.11f, x1 + 0.1f, 0.18f);
            b.Panel(x0, 0.18f, x1, 1.02f, 0.04f, p.Glass);
            if (p.LightsOn)
            {
                // A cargo shuttle docked in the bay: a hull with a lit hatch.
                b.Polygon(new Color32(214, 222, 232, 255), new Vector2(x0 + 0.1f, 0.2f), new Vector2(x1 - 0.1f, 0.2f), new Vector2(x1 - 0.1f, 0.58f), new Vector2(x1 - 0.3f, 0.74f), new Vector2(x0 + 0.3f, 0.74f), new Vector2(x0 + 0.1f, 0.58f));
                b.Rect(x0 + 0.1f, 0.34f, x1 - 0.1f, 0.37f, Ink);
                b.Panel(x0 + 0.5f, 0.2f, x0 + 0.96f, 0.5f, 0.05f, p.Glass);
                b.Rect(x0 + 0.56f, 0.24f, x0 + 0.9f, 0.46f, new Color32(255, 236, 160, 255));
                Octagon(b, x1 - 0.34f, 0.5f, 0.07f, new Color32(255, 168, 40, 255));
            }
            // The shutter: ribs hanging from the top, down to a bar.
            b.Panel(x0, 0.7f, x1, 1.02f, 0.02f, SteelGrey);
            for (float y = 0.74f; y < 1.0f; y += 0.08f) b.Rect(x0 + 0.04f, y, x1 - 0.04f, y + 0.02f, Ink);
            b.Rect(x0, 0.66f, x1, 0.7f, HazardOrange);
            // Right: a loader on tracks lifting a crate, and a cargo drone above.
            b.Panel(3.84f, 0.11f, right - 0.4f, 0.3f, 0.04f, p.Wainscot);
            Octagon(b, 3.98f, 0.17f, 0.06f, Ink); Octagon(b, right - 0.56f, 0.17f, 0.06f, Ink);
            b.Panel(3.94f, 0.3f, 4.2f, 0.58f, 0.03f, HazardOrange);
            b.Rect(4.2f, 0.18f, 4.24f, 0.84f, Ink);
            b.Panel(4.24f, 0.46f, 4.52f, 0.5f, 0.01f, SteelGrey);
            Crate(b, p, 4.28f, 0.5f, 0.22f, 0.2f, CrateBlue);
            if (right > 4.6f) { b.Panel(4.1f, 0.92f, 4.54f, 0.98f, 0.02f, SteelGrey); b.Panel(3.98f, 1.0f, 4.18f, 1.02f, 0.005f, p.Paper); b.Panel(4.46f, 1.0f, 4.66f, 1.02f, 0.005f, p.Paper); b.Panel(4.22f, 0.8f, 4.42f, 0.92f, 0.02f, CrateBrown); }
        }

        /// <summary>2: an overhead gantry with a crate on its hook, a belt with parcels and a scanner arch.</summary>
        private static void DockGantry(Builder b, Palette p, float x0, float x1)
        {
            b.Panel(x0, 1.04f, x1, 1.09f, 0.01f, SteelGrey);
            float car = x0 + (x1 - x0) * 0.35f;
            b.Panel(car - 0.14f, 0.96f, car + 0.14f, 1.04f, 0.02f, HazardOrange);
            b.Rect(car - 0.008f, 0.62f, car + 0.008f, 0.96f, Ink);
            Crate(b, p, car - 0.2f, 0.4f, 0.4f, 0.22f, CrateBlue);
            // The belt and what rides on it.
            b.Panel(x0 + 0.5f, 0.11f, x1, 0.25f, 0.04f, p.Wainscot);
            for (float x = x0 + 0.6f; x < x1 - 0.1f; x += 0.16f) Octagon(b, x, 0.18f, 0.025f, Ink);
            b.Rect(x0 + 0.5f, 0.25f, x1, 0.28f, p.Trim);
            Crate(b, p, x0 + 0.7f, 0.28f, 0.28f, 0.2f, CrateBrown);
            Crate(b, p, x0 + 1.5f, 0.28f, 0.2f, 0.14f, CrateBlue);
            // The arch: two posts and a bar with a lit beam.
            float arch = x1 - 0.7f;
            b.Panel(arch, 0.11f, arch + 0.08f, 0.8f, 0.01f, SteelGrey);
            b.Panel(arch + 0.44f, 0.11f, arch + 0.52f, 0.8f, 0.01f, SteelGrey);
            b.Panel(arch - 0.04f, 0.74f, arch + 0.56f, 0.86f, 0.03f, p.Desk);
            b.Rect(arch + 0.08f, 0.76f, arch + 0.44f, 0.79f, On(p, new Color32(255, 110, 100, 255)));
            Hazard(b, x0 + 0.2f, 0.11f, x0 + 0.5f, 0.15f);
        }

        // ---- Storage ----

        private static void Storage(Builder b, Palette p, int cells, int style)
        {
            float right = cells * WorldSpace.CellSize;
            // Left of the door: an inventory screen over a small cart.
            Display(b, p, 0.2f, 0.7f, 0.92f, 1.04f);
            b.Panel(0.2f, 0.11f, 0.8f, 0.28f, 0.03f, p.Wainscot);
            b.Panel(0.28f, 0.28f, 0.72f, 0.34f, 0.01f, SteelGrey);
            Crate(b, p, 0.34f, 0.34f, 0.26f, 0.2f, CrateBrown);
            Octagon(b, 0.3f, 0.14f, 0.04f, Ink); Octagon(b, 0.7f, 0.14f, 0.04f, Ink);

            if (style == 2) { StorageBins(b, p, 1.92f, right - 0.14f); return; }
            // Tall racks: uprights, shelves, crates of mixed sizes.
            float width = right - 0.14f - 1.92f;
            int bays = Mathf.Max(1, Mathf.RoundToInt(width / 0.9f));
            float bay = width / bays;
            for (int i = 0; i <= bays; i++) b.Rect(1.92f + i * bay - 0.025f, 0.11f, 1.92f + i * bay + 0.025f, 1.06f, Ink);
            for (int i = 0; i < bays; i++)
                for (int row = 0; row < 3; row++)
                {
                    float x = 1.92f + i * bay + 0.04f, y = 0.18f + row * 0.31f;
                    b.Panel(x - 0.02f, y, x + bay - 0.06f, y + 0.035f, 0.005f, HazardOrange);
                    if ((i + row) % 4 == 3) continue;
                    float w1 = bay * 0.4f;
                    Crate(b, p, x + 0.02f, y + 0.035f, w1, 0.2f + (row % 2) * 0.04f, (i + row) % 2 == 0 ? CrateBrown : CrateBlue);
                    Crate(b, p, x + w1 + 0.1f, y + 0.035f, bay - w1 - 0.24f, 0.16f, (i + row) % 2 == 0 ? CrateBlue : CrateBrown);
                }
        }

        /// <summary>2: a wall of sealed bins with a shuttle in one open cell and a lit port at the bottom.</summary>
        private static void StorageBins(Builder b, Palette p, float x0, float x1)
        {
            int columns = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / 0.36f));
            float cell = (x1 - x0) / columns;
            for (int c = 0; c < columns; c++)
                for (int row = 0; row < 3; row++)
                {
                    float x = x0 + c * cell, y = 0.34f + row * 0.24f;
                    bool open = c == 1 && row == 1;
                    b.Panel(x + 0.015f, y, x + cell - 0.015f, y + 0.22f, 0.02f, open ? p.Glass : ((c + row) % 2 == 0 ? p.Desk : p.Trim));
                    if (open)
                    {
                        b.Panel(x + 0.06f, y + 0.05f, x + cell - 0.06f, y + 0.11f, 0.02f, HazardOrange);
                        Octagon(b, x + 0.12f, y + 0.05f, 0.03f, Ink); Octagon(b, x + cell - 0.12f, y + 0.05f, 0.03f, Ink);
                        b.Rect(x + cell * 0.5f - 0.02f, y + 0.11f, x + cell * 0.5f + 0.02f, y + 0.18f, On(p, p.Screen));
                    }
                    else b.Rect(x + cell * 0.3f, y + 0.1f, x + cell * 0.7f, y + 0.13f, On(p, (c * 2 + row) % 3 == 0 ? p.Screen : p.Glow));
                }
            b.Rect(x0, 1.1f - 0.34f + 0.0f, x1, 1.1f - 0.32f, Ink);
            b.Panel(x0, 0.11f, x1, 0.3f, 0.03f, p.Wainscot);
            b.Panel(x0 + 0.2f, 0.17f, x0 + 0.7f, 0.24f, 0.02f, On(p, p.Screen));
            Octagon(b, x1 - 0.3f, 0.2f, 0.05f, On(p, HazardOrange));
        }

        // ---- Hydroponics ----

        private static void Hydroponics(Builder b, Palette p, int cells, int style)
        {
            float right = cells * WorldSpace.CellSize;
            Color32 leaf = new Color32(96, 214, 112, 255), leafDark = new Color32(46, 140, 84, 255), grow = On(p, new Color32(214, 120, 255, 255));
            // Left of the door: a nutrient dosing panel and a water tank.
            b.Panel(0.14f, 0.11f, 0.62f, 0.9f, 0.1f, p.Glass);
            b.Rect(0.2f, 0.17f, 0.56f, 0.6f, On(p, new Color32(90, 190, 255, 255)));
            b.Rect(0.2f, 0.6f, 0.56f, 0.63f, p.Paper);
            if (p.LightsOn) for (int i = 0; i < 3; i++) Octagon(b, 0.3f + i * 0.1f, 0.26f + i * 0.12f, 0.025f, p.Paper);
            b.Rect(0.62f, 0.5f, 1.12f, 0.54f, SteelGrey);
            Display(b, p, 0.7f, 0.64f, 1.12f, 0.96f);

            if (style == 2)
            {
                // Vertical towers: pipes up the middle, a pot of greens at every other level.
                int towers = Mathf.Max(2, Mathf.RoundToInt((right - 0.3f - 1.95f) / 0.7f));
                float gap = (right - 0.3f - 1.95f) / towers;
                for (int t = 0; t < towers; t++)
                {
                    float cx = 1.95f + gap * (t + 0.5f);
                    b.Rect(cx - 0.05f, 0.11f, cx + 0.05f, 1.1f, Ink);
                    b.Rect(cx - 0.03f, 0.11f, cx + 0.03f, 1.1f, On(p, new Color32(90, 190, 255, 255)));
                    for (int level = 0; level < 4; level++)
                    {
                        float y = 0.2f + level * 0.23f;
                        float side = (level + t) % 2 == 0 ? 1f : -1f;
                        b.Panel(Mathf.Min(cx, cx + side * 0.28f), y, Mathf.Max(cx, cx + side * 0.28f), y + 0.05f, 0.015f, p.Desk);
                        Octagon(b, cx + side * 0.15f, y + 0.12f, 0.1f, leafDark);
                        Octagon(b, cx + side * 0.19f, y + 0.14f, 0.07f, leaf);
                    }
                    b.Panel(cx - 0.18f, 0.97f, cx + 0.18f, 1.02f, 0.01f, grow);
                }
                return;
            }
            // Racks of trays, three high, under bars of grow light.
            float x0 = 1.95f, x1 = right - 0.16f;
            b.Rect(x0, 0.11f, x0 + 0.05f, 1.08f, Ink); b.Rect(x1 - 0.05f, 0.11f, x1, 1.08f, Ink);
            for (int tier = 0; tier < 3; tier++)
            {
                float y = 0.16f + tier * 0.32f;
                b.Panel(x0, y + 0.18f, x1, y + 0.22f, 0.01f, grow);
                b.Panel(x0 + 0.05f, y, x1 - 0.05f, y + 0.07f, 0.02f, p.Desk);
                b.Rect(x0 + 0.05f, y + 0.07f, x1 - 0.05f, y + 0.09f, On(p, new Color32(90, 190, 255, 255)));
                for (float x = x0 + 0.18f; x < x1 - 0.12f; x += 0.22f)
                {
                    float h = 0.05f + (((int)(x * 10) + tier) % 3) * 0.02f;
                    Octagon(b, x, y + 0.09f + h, 0.07f + h * 0.4f, ((int)(x * 10) + tier) % 2 == 0 ? leaf : leafDark);
                }
            }
        }
    }
}
