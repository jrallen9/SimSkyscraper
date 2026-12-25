using UnityEngine;

namespace Game.Presentation.Views
{
    /// <summary>The places residents learn: the trade school's workshop and the university's lecture hall.</summary>
    public static partial class CelRooms
    {
        // ---- The trade school (six cells): a tool wall left of the door, then a teaching board, a workbench with a
        //      training robot arm, and a welding booth or a wiring rig, by look. ----

        private static void TradeSchool(Builder b, Palette p, int cells, int style)
        {
            float width = cells * WorldSpace.CellSize;
            // The tool wall: a pegboard with spanners and a row of hard hats on hooks.
            b.Panel(0.16f, 0.5f, 1.1f, 1.02f, 0.03f, p.Desk);
            for (int i = 0; i < 4; i++)
            {
                float x = 0.26f + i * 0.21f;
                b.Rect(x, 0.72f, x + 0.04f, 0.96f, SteelGrey);
                b.Rect(x - 0.03f, 0.92f, x + 0.07f, 0.97f, i % 2 == 0 ? HazardOrange : SteelGrey);
            }
            HardHats(b, p, 0.24f);
            Crate(b, p, 0.2f, 0.11f, 0.5f, 0.3f, CrateBlue);
            Crate(b, p, 0.72f, 0.11f, 0.36f, 0.22f, CrateBrown);
            if (width < 4.5f) return;
            // The teaching board: a lit diagram of a gear and steps beside it.
            Display(b, p, 1.95f, 0.56f, 3.05f, 1.04f);
            Octagon(b, 2.25f, 0.8f, 0.13f, On(p, p.Screen));
            Octagon(b, 2.25f, 0.8f, 0.05f, Ink);
            for (int i = 0; i < 3; i++) b.Rect(2.5f, 0.68f + i * 0.1f, 2.95f - i * 0.1f, 0.71f + i * 0.1f, On(p, p.Screen));
            // The workbench: a steel top with a vice, and a training arm that reaches over it.
            float w0 = 3.25f, w1 = Mathf.Min(width - 1.5f, w0 + 1.6f);
            b.Panel(w0, 0.36f, w1, 0.44f, 0.01f, p.Desk);
            b.Rect(w0 + 0.06f, 0.11f, w0 + 0.12f, 0.36f, Ink);
            b.Rect(w1 - 0.12f, 0.11f, w1 - 0.06f, 0.36f, Ink);
            b.Panel(w0 + 0.2f, 0.44f, w0 + 0.42f, 0.54f, 0.02f, SteelGrey);
            float ax = w1 - 0.3f;
            b.Panel(ax - 0.12f, 0.44f, ax + 0.12f, 0.52f, 0.02f, HazardOrange);
            Strip(b, ax, 0.5f, ax - 0.2f, 0.86f, 0.035f, HazardOrange);
            Strip(b, ax - 0.2f, 0.86f, ax - 0.6f, 0.7f, 0.03f, HazardOrange);
            Octagon(b, ax - 0.2f, 0.86f, 0.05f, Ink);
            Octagon(b, ax - 0.6f, 0.7f, 0.035f, Ink);
            Stool(b, p, w0 + 0.75f);
            // The end bay.
            float e0 = w1 + 0.25f, e1 = width - 0.14f;
            if (e1 - e0 < 0.8f) return;
            if (style % 2 == 1)
            {
                // A welding booth: a dark screen, a hot spark, a gas bottle.
                b.Panel(e0, 0.11f, e1 - 0.3f, 0.98f, 0.04f, new Color32(52, 56, 70, 255));
                Hazard(b, e0, 0.92f, e1 - 0.3f, 0.98f);
                Bolt(b, (e0 + e1 - 0.3f) * 0.5f - 0.12f, 0.3f, (e0 + e1 - 0.3f) * 0.5f + 0.12f, 0.72f, On(p, PlasmaHot));
                b.Panel(e1 - 0.24f, 0.11f, e1 - 0.06f, 0.6f, 0.05f, CrossGreen);
            }
            else
            {
                // A wiring rig: a panel of breakers with cables hanging to a test box.
                b.Panel(e0, 0.4f, e1, 1.0f, 0.03f, p.Desk);
                for (int i = 0; i < 3; i++)
                    for (float x = e0 + 0.1f; x + 0.1f < e1; x += 0.2f)
                        b.Rect(x, 0.5f + i * 0.16f, x + 0.1f, 0.6f + i * 0.16f, On(p, (i + (int)(x * 5f)) % 3 == 0 ? HazardOrange : p.Screen));
                Crate(b, p, e0 + 0.1f, 0.11f, e1 - e0 - 0.2f, 0.24f, SteelGrey);
            }
        }

        // ---- The university (twelve cells): a library wall left of the door, a lectern under a wide lit screen with a
        //      turning model in light, rows of seats that climb to the right, and a study at the far end. ----

        private static void University(Builder b, Palette p, int cells, int style)
        {
            float width = cells * WorldSpace.CellSize;
            Shelves(b, p, 0.16f, 2);
            if (width < 7f) return;
            // The screen and the lectern.
            float s1 = Mathf.Min(4.9f, width - 3.6f);
            Display(b, p, 1.95f, 0.58f, s1, 1.06f);
            float mx = 1.95f + (s1 - 1.95f) * 0.3f;
            if (style % 2 == 1)
            {
                // An atom: a core with three crossed orbits.
                Strip(b, mx - 0.3f, 0.82f, mx + 0.3f, 0.82f, 0.012f, On(p, p.Screen));
                Strip(b, mx - 0.2f, 0.66f, mx + 0.2f, 0.98f, 0.012f, On(p, p.Screen));
                Strip(b, mx - 0.2f, 0.98f, mx + 0.2f, 0.66f, 0.012f, On(p, p.Screen));
                Octagon(b, mx, 0.82f, 0.06f, On(p, HazardOrange));
            }
            else
            {
                // A planet with a ring and a moon.
                Octagon(b, mx, 0.82f, 0.15f, On(p, p.Screen));
                Strip(b, mx - 0.34f, 0.76f, mx + 0.34f, 0.88f, 0.014f, On(p, HazardOrange));
                Octagon(b, mx + 0.42f, 0.96f, 0.04f, On(p, p.Paper));
            }
            for (int i = 0; i < 4; i++) b.Rect(mx + 0.62f, 0.68f + i * 0.09f, Mathf.Min(s1 - 0.12f, mx + 0.62f + 1.3f - (i % 2) * 0.4f), 0.705f + i * 0.09f, On(p, p.Screen));
            b.Panel(2.5f, 0.11f, 2.86f, 0.46f, 0.03f, p.Desk);
            b.Rect(2.44f, 0.46f, 2.92f, 0.5f, p.Wood);
            // The seats: rows on steps that climb away from the screen.
            float r0 = s1 - 1.3f, study = width - 2.3f;
            int row = 0;
            for (float x = r0; x + 0.62f <= study; x += 0.62f, row++)
            {
                float top = 0.11f + Mathf.Min(row, 6) * 0.07f;
                if (row > 0) b.Rect(x, 0.11f, x + 0.62f, top, p.Wainscot);
                b.Rect(x, top - 0.012f, x + 0.62f, top, Ink);
                b.Panel(x + 0.34f, top, x + 0.42f, top + 0.3f, 0.02f, p.Desk);
                b.Rect(x + 0.12f, top + 0.12f, x + 0.36f, top + 0.16f, p.Desk);
                b.Rect(x + 0.04f, top + 0.2f, x + 0.26f, top + 0.23f, p.Wood);
                b.Rect(x + 0.13f, top, x + 0.16f, top + 0.2f, Ink);
            }
            // The study: a telescope at a tall window, or a reading desk under more books.
            if (style % 2 == 1)
            {
                Viewport(b, p, study + 0.3f, width - 0.2f, 0.4f, 1.04f);
                Telescope(b, p, study + 1.2f);
            }
            else
            {
                Shelves(b, p, study + 0.35f, 2);
                Plant(b, p, width - 0.36f, 1f);
            }
        }
    }
}
