using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The four homes built for one kind of worker, a ladder from plain to fine: crew quarters (two cells, trades),
        //      technician's studio (three), professional suite (four), research residence (five). The door is in cell 1
        //      (x 1.23 to 1.77). The tenant's interior number picks between two looks of each. ----

        /// <summary>A bed seen from the side: frame, mattress, a blanket over most of it, a pillow at the head (the left end).</summary>
        private static void Bed(Builder b, Palette p, float x0, float x1, float y, Color32 frame, Color32 blanket)
        {
            b.Panel(x0, y, x1, y + 0.07f, 0.02f, frame);
            b.Panel(x0 + 0.03f, y + 0.07f, x1 - 0.03f, y + 0.16f, 0.03f, p.Paper);
            b.Panel(x0 + 0.26f, y + 0.07f, x1 - 0.03f, y + 0.18f, 0.03f, blanket);
            b.Panel(x0 + 0.05f, y + 0.14f, x0 + 0.24f, y + 0.2f, 0.02f, p.Paper);
        }

        // ---- Crew quarters ----

        private static void HomeCrew(Builder b, Palette p, int style)
        {
            if (style == 0) { b.Panel(0.26f, 0.7f, 0.92f, 1.02f, 0.05f, p.Glass); return; }
            Color32 blanket = style % 2 == 0 ? new Color32(96, 132, 176, 255) : HazardOrange;
            // Bunks three high on steel posts with a ladder, boots lined up underneath.
            b.Rect(0.14f, 0.11f, 0.18f, 1.08f, Ink); b.Rect(1.06f, 0.11f, 1.1f, 1.08f, Ink);
            for (int i = 0; i < 3; i++) Bed(b, p, 0.16f, 1.08f, 0.2f + i * 0.3f, SteelGrey, i == 1 ? p.Desk : blanket);
            for (int i = 0; i < 5; i++) b.Rect(0.9f, 0.24f + i * 0.16f, 1.04f, 0.26f + i * 0.16f, Ink);
            b.Rect(0.9f, 0.11f, 0.92f, 1.0f, Ink); b.Rect(1.02f, 0.11f, 1.04f, 1.0f, Ink);
            if (style % 2 == 0) { b.Panel(0.3f, 0.11f, 0.7f, 0.19f, 0.02f, p.Wainscot); b.Rect(0.36f, 0.14f, 0.64f, 0.16f, HazardOrange); }
            else for (int i = 0; i < 2; i++) b.Panel(0.3f + i * 0.2f, 0.11f, 0.44f + i * 0.2f, 0.19f, 0.02f, new Color32(96, 72, 52, 255));
            // A hook strip by the door: a hard hat and a work jacket.
            b.Rect(1.82f, 0.9f, 1.94f, 0.93f, Ink);
            b.Polygon(HazardOrange, new Vector2(1.82f, 0.82f), new Vector2(1.94f, 0.82f), new Vector2(1.92f, 0.9f), new Vector2(1.84f, 0.9f));
            b.Panel(1.83f, 0.42f, 1.93f, 0.78f, 0.02f, new Color32(70, 96, 150, 255));
        }

        // ---- Technician's studio ----

        private static void HomeStudio(Builder b, Palette p, int style)
        {
            if (style == 0) { Viewport(b, p, 2.02f, 2.74f, 0.72f, 1.05f); return; }
            Color32 teal = new Color32(62, 172, 160, 255);
            if (style % 2 == 0)
            {
                // A bed under a shelf of parts bins; on the right a bench with a printer and a screen.
                Bed(b, p, 0.14f, 1.1f, 0.14f, p.Wood, teal);
                b.Panel(0.16f, 0.72f, 1.08f, 0.76f, 0.01f, p.Wood);
                for (int i = 0; i < 4; i++) b.Panel(0.2f + i * 0.22f, 0.76f, 0.38f + i * 0.22f, 0.9f, 0.02f, i % 2 == 0 ? teal : HazardOrange);
                b.Panel(1.88f, 0.37f, 2.9f, 0.43f, 0.02f, p.Desk);
                b.Rect(1.94f, 0.11f, 1.98f, 0.37f, Ink); b.Rect(2.8f, 0.11f, 2.84f, 0.37f, Ink);
                b.Panel(1.96f, 0.43f, 2.34f, 0.76f, 0.03f, SteelGrey);
                b.Panel(2.02f, 0.5f, 2.28f, 0.7f, 0.02f, p.Glass);
                b.Rect(2.1f, 0.5f, 2.2f, 0.56f, On(p, HazardOrange));
                Monitor(b, p, 2.62f, 0.47f);
                Display(b, p, 1.96f, 0.82f, 2.84f, 1.06f);
                return;
            }
            // A loft bed over a workbench; a small sofa under a window, a drone on its shelf.
            b.Rect(0.14f, 0.11f, 0.18f, 0.74f, Ink); b.Rect(1.06f, 0.11f, 1.1f, 0.74f, Ink);
            Bed(b, p, 0.14f, 1.1f, 0.7f, p.Wood, teal);
            b.Panel(0.2f, 0.36f, 1.04f, 0.42f, 0.01f, p.Desk);
            Monitor(b, p, 0.5f, 0.46f);
            b.Panel(0.72f, 0.42f, 0.96f, 0.5f, 0.02f, HazardOrange);
            Chair(b, p, 0.26f, 1f);
            Viewport(b, p, 1.96f, 2.5f, 0.74f, 1.05f);
            b.Panel(1.92f, 0.2f, 2.6f, 0.48f, 0.08f, p.Wood);
            b.Panel(1.98f, 0.18f, 2.54f, 0.3f, 0.03f, p.Desk);
            b.Panel(2.6f, 0.78f, 2.9f, 0.81f, 0.01f, p.Wood);
            b.Panel(2.66f, 0.81f, 2.84f, 0.88f, 0.03f, SteelGrey);
            b.Panel(2.6f, 0.9f, 2.72f, 0.92f, 0.005f, p.Paper); b.Panel(2.78f, 0.9f, 2.9f, 0.92f, 0.005f, p.Paper);
            Plant(b, p, 2.76f, 0.6f);
        }

        // ---- Professional suite ----

        private static void HomeSuite(Builder b, Palette p, int style)
        {
            if (style == 0) { Viewport(b, p, 2.1f, 3.8f, 0.6f, 1.07f); return; }
            Color32 gold = new Color32(236, 196, 96, 255), cream = new Color32(244, 236, 214, 255);
            // A wide bed with a tall headboard and a wall lamp; a framed picture.
            b.Panel(0.14f, 0.14f, 0.24f, 0.66f, 0.04f, p.Wainscot);
            Bed(b, p, 0.2f, 1.1f, 0.16f, p.Wood, style % 2 == 0 ? new Color32(110, 140, 196, 255) : cream);
            b.Panel(0.4f, 0.72f, 0.94f, 1.04f, 0.02f, gold);
            b.Rect(0.45f, 0.77f, 0.89f, 0.99f, p.Glass);
            Octagon(b, 0.72f, 0.9f, 0.06f, cream);
            b.Polygon(p.Plant, new Vector2(0.45f, 0.77f), new Vector2(0.8f, 0.77f), new Vector2(0.6f, 0.9f));
            // The view: one long window, floor lamp, then either a sofa and desk or a dining table.
            Viewport(b, p, 1.96f, 3.86f, 0.5f, 1.07f);
            b.Rect(2.58f, 0.5f, 2.6f, 1.07f, Ink); b.Rect(3.22f, 0.5f, 3.24f, 1.07f, Ink);
            b.Rect(1.98f, 0.11f, 2.0f, 0.78f, Ink);
            b.Polygon(p.LightsOn ? gold : p.Wainscot, new Vector2(1.9f, 0.78f), new Vector2(2.08f, 0.78f), new Vector2(2.04f, 0.92f), new Vector2(1.94f, 0.92f));
            if (style % 2 == 0)
            {
                b.Panel(2.3f, 0.36f, 3.1f, 0.42f, 0.03f, p.Wood);
                b.Rect(2.66f, 0.11f, 2.74f, 0.36f, Ink);
                Chair(b, p, 2.16f, 1f); Chair(b, p, 3.24f, -1f);
                b.Panel(2.62f, 0.42f, 2.78f, 0.54f, 0.04f, cream);
                Desk(b, p, 3.84f, -1f);
            }
            else
            {
                b.Panel(2.16f, 0.2f, 3.06f, 0.52f, 0.12f, cream);
                b.Panel(2.1f, 0.14f, 2.26f, 0.42f, 0.06f, cream); b.Panel(2.96f, 0.14f, 3.12f, 0.42f, 0.06f, cream);
                b.Panel(2.26f, 0.18f, 2.96f, 0.3f, 0.03f, gold);
                Desk(b, p, 3.84f, -1f);
            }
            Plant(b, p, 3.3f, 0.7f);
        }

        // ---- Research residence ----

        private static void HomeResidence(Builder b, Palette p, int style)
        {
            if (style == 0) { Viewport(b, p, 2.1f, 4.8f, 0.5f, 1.07f); return; }
            Color32 violet = new Color32(196, 160, 255, 255), gold = new Color32(250, 216, 130, 255);
            // A wall of books with a rolling ladder.
            Shelves(b, p, 0.13f, 10);
            Strip(b, 0.86f, 0.11f, 1.0f, 1.02f, 0.03f, Ink);
            Strip(b, 0.98f, 0.11f, 1.12f, 1.02f, 0.03f, Ink);
            for (int i = 0; i < 5; i++) b.Rect(0.9f + i * 0.026f, 0.24f + i * 0.17f, 1.02f + i * 0.026f, 0.26f + i * 0.17f, Ink);
            // A great arched window on the stars, in three lights.
            Viewport(b, p, 1.96f, 4.0f, 0.44f, 1.1f);
            b.Rect(2.62f, 0.44f, 2.65f, 1.1f, gold); b.Rect(3.3f, 0.44f, 3.33f, 1.1f, gold);
            if (style % 2 == 0)
            {
                // A conservatory corner: specimen plants on a tiered stand, a telescope, a writing desk.
                Telescope(b, p, 2.3f);
                Desk(b, p, 2.7f, 1f);
                b.Panel(4.1f, 0.3f, 4.86f, 0.34f, 0.01f, p.Wood); b.Panel(4.1f, 0.62f, 4.86f, 0.66f, 0.01f, p.Wood);
                b.Rect(4.12f, 0.11f, 4.15f, 0.9f, Ink); b.Rect(4.81f, 0.11f, 4.84f, 0.9f, Ink);
                for (int i = 0; i < 3; i++)
                {
                    Octagon(b, 4.24f + i * 0.24f, 0.43f, 0.08f, p.Plant); b.Panel(4.19f + i * 0.24f, 0.34f, 4.29f + i * 0.24f, 0.39f, 0.01f, p.Wood);
                    Octagon(b, 4.24f + i * 0.24f, 0.76f, 0.085f, i == 1 ? violet : p.Plant); b.Panel(4.19f + i * 0.24f, 0.66f, 4.29f + i * 0.24f, 0.71f, 0.01f, p.Wood);
                }
                Plant(b, p, 3.76f, 1.1f);
                return;
            }
            // An orrery in light over a pedestal, a reading chair with a lamp, an instrument bench.
            b.Panel(2.16f, 0.14f, 2.7f, 0.56f, 0.12f, p.Wainscot);
            b.Panel(2.1f, 0.14f, 2.24f, 0.4f, 0.05f, p.Wainscot);
            b.Panel(2.26f, 0.18f, 2.66f, 0.3f, 0.03f, gold);
            b.Rect(2.84f, 0.11f, 2.86f, 0.84f, Ink);
            b.Polygon(p.LightsOn ? gold : p.Wainscot, new Vector2(2.74f, 0.84f), new Vector2(2.96f, 0.84f), new Vector2(2.9f, 0.98f), new Vector2(2.8f, 0.98f));
            b.Panel(3.3f, 0.11f, 3.9f, 0.3f, 0.05f, p.Desk);
            b.Rect(3.56f, 0.3f, 3.64f, 0.36f, Ink);
            Beam(b, p, violet, 3.6f, 0.36f, 0.56f, 0.34f);
            if (p.LightsOn)
            {
                Octagon(b, 3.6f, 0.76f, 0.09f, gold);
                b.Rect(3.3f, 0.755f, 3.9f, 0.765f, violet);
                Strip(b, 3.38f, 0.64f, 3.82f, 0.88f, 0.012f, violet);
                Octagon(b, 3.36f, 0.76f, 0.035f, new Color32(120, 220, 255, 255));
                Octagon(b, 3.82f, 0.88f, 0.045f, new Color32(255, 150, 110, 255));
                Octagon(b, 3.86f, 0.74f, 0.025f, p.Paper);
            }
            b.Panel(4.1f, 0.37f, 4.86f, 0.43f, 0.02f, p.Wood);
            b.Rect(4.16f, 0.11f, 4.2f, 0.37f, Ink); b.Rect(4.76f, 0.11f, 4.8f, 0.37f, Ink);
            Flask(b, p, 4.28f, 0.43f, 0.9f, On(p, violet));
            Monitor(b, p, 4.62f, 0.47f);
            Display(b, p, 4.1f, 0.72f, 4.86f, 1.02f);
        }
    }
}
