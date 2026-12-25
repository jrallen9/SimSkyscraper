using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The repair technicians' office, and the out-of-order look any broken room wears. ----

        /// <summary>
        /// Drawn over a room with a fault, at full colour whatever the shade: two crossed strips of hazard tape, a warning
        /// sign above the door and a loose spark. The room underneath is dark, as if nobody were in.
        /// </summary>
        private static void OutOfOrder(Builder b, int width, float top, int doorColumn)
        {
            b.Shade = Color.white;
            float left = 0.16f, right = width * WorldSpace.CellSize - 0.16f, floor = 0.14f, ceil = top - 0.12f;
            for (int band = 0; band < 2; band++)
            {
                float y0 = band == 0 ? floor : ceil, y1 = band == 0 ? ceil : floor;
                Strip(b, left, y0, right, y1, 0.1f, Ink);
                float dx = right - left, dy = y1 - y0, len = Mathf.Sqrt(dx * dx + dy * dy);
                int stripes = Mathf.RoundToInt(len / 0.2f);
                for (int i = 0; i < stripes; i += 2)
                {
                    float t0 = i / (float)stripes, t1 = (i + 1) / (float)stripes;
                    Strip(b, left + dx * t0, y0 + dy * t0, left + dx * t1, y0 + dy * t1, 0.075f, HazardOrange);
                }
            }
            // The warning triangle above the door.
            float x = (doorColumn + 0.5f) * WorldSpace.CellSize, y = top - 0.36f;
            b.Polygon(Ink, new Vector2(x - 0.17f, y), new Vector2(x + 0.17f, y), new Vector2(x, y + 0.3f));
            b.Polygon(HazardOrange, new Vector2(x - 0.12f, y + 0.03f), new Vector2(x + 0.12f, y + 0.03f), new Vector2(x, y + 0.24f));
            b.Rect(x - 0.015f, y + 0.08f, x + 0.015f, y + 0.16f, Ink);
            b.Rect(x - 0.015f, y + 0.04f, x + 0.015f, y + 0.065f, Ink);
            // A loose spark, hanging from the ceiling at the far end.
            float sx = right - 0.3f;
            b.Rect(sx - 0.006f, top - 0.34f, sx + 0.006f, top - 0.14f, Ink);
            Bolt(b, sx, top - 0.34f, sx + 0.16f, top - 0.58f, PlasmaHot);
        }

        /// <summary>1: a bench under a pegboard of tools, a crawler robot being mended, a stack of spare panels.</summary>
        private static void RepairBench(Builder b, Palette p)
        {
            // The pegboard: a board with hung spanners, a saw and a hammer.
            b.Panel(0.16f, 0.56f, 1.1f, 1.04f, 0.03f, p.Wood);
            for (int i = 0; i < 4; i++)
            {
                float x = 0.26f + i * 0.22f;
                b.Rect(x - 0.012f, 0.62f, x + 0.012f, 0.94f, Ink);
                if (i % 2 == 0) { Octagon(b, x, 0.98f - 0.04f, 0.05f, SteelGrey); b.Rect(x - 0.01f, 0.62f, x + 0.01f, 0.9f, SteelGrey); }
                else { b.Panel(x - 0.08f, 0.82f, x + 0.08f, 0.94f, 0.02f, HazardOrange); b.Rect(x - 0.012f, 0.62f, x + 0.012f, 0.82f, p.Wainscot); }
            }
            b.Panel(0.14f, 0.11f, 1.1f, 0.4f, 0.03f, p.Desk);
            b.Rect(0.2f, 0.4f, 1.04f, 0.43f, p.Trim);
            Monitor(b, p, 0.9f, 0.43f);
            // The crawler: a low body, four legs, a lens and a lit panel.
            b.Panel(1.96f, 0.11f, 3.4f, 0.4f, 0.03f, p.Desk);
            b.Rect(2.0f, 0.4f, 3.36f, 0.43f, p.Trim);
            b.Panel(2.3f, 0.43f, 2.96f, 0.62f, 0.06f, SteelGrey);
            Octagon(b, 2.78f, 0.55f, 0.05f, On(p, p.Screen));
            b.Rect(2.4f, 0.5f, 2.64f, 0.54f, On(p, p.Glow));
            for (int i = 0; i < 4; i++)
            {
                float x = 2.34f + i * 0.2f;
                Strip(b, x, 0.46f, x + (i < 2 ? -0.08f : 0.08f), 0.43f, 0.03f, Ink);
            }
            // An open panel on the bench with its wires out, and spare panels stacked on the floor.
            b.Panel(3.04f, 0.45f, 3.3f, 0.5f, 0.01f, p.Wainscot);
            Strip(b, 3.08f, 0.5f, 3.14f, 0.6f, 0.02f, On(p, new Color32(255, 110, 100, 255))); Strip(b, 3.2f, 0.5f, 3.24f, 0.62f, 0.02f, On(p, p.Screen));
            for (int i = 0; i < 3; i++) b.Panel(3.56f + (i % 2) * 0.04f, 0.11f + i * 0.08f, 3.86f + (i % 2) * 0.04f, 0.17f + i * 0.08f, 0.01f, i % 2 == 0 ? p.Desk : SteelGrey);
            b.Panel(3.56f, 0.4f, 3.84f, 0.76f, 0.02f, HazardOrange);
            b.Rect(3.6f, 0.46f, 3.8f, 0.5f, Ink);
        }

        /// <summary>2: a floor plan on the wall with red fault markers, a call board, and two repair drones on charging pads.</summary>
        private static void FaultMap(Builder b, Palette p)
        {
            Desk(b, p, 0.2f, 1f);
            b.Panel(0.16f, 0.6f, 1.1f, 1.04f, 0.04f, p.Glass);
            if (p.LightsOn)
            {
                // A tower in section: a column of floors, the rooms with faults pulsing red.
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i < 6; i++)
                    {
                        float x = 0.22f + i * 0.14f, y = 0.66f + row * 0.11f;
                        bool fault = (i * 2 + row * 3) % 7 == 0;
                        b.Rect(x, y, x + 0.12f, y + 0.09f, fault ? new Color32(255, 110, 100, 255) : new Color32(40, 110, 140, 255));
                    }
            }
            b.Panel(2.0f, 0.62f, 2.8f, 1.04f, 0.03f, p.Glass);
            if (p.LightsOn) { b.Rect(2.08f, 0.94f, 2.5f, 0.97f, p.Screen); b.Rect(2.08f, 0.86f, 2.64f, 0.89f, p.Glow); b.Rect(2.08f, 0.78f, 2.36f, 0.81f, new Color32(255, 110, 100, 255)); b.Rect(2.08f, 0.7f, 2.56f, 0.73f, p.Glow); }
            for (int i = 0; i < 2; i++)
            {
                float x = 2.14f + i * 0.9f;
                b.Panel(x, 0.11f, x + 0.5f, 0.2f, 0.02f, p.Wainscot);
                b.Rect(x + 0.1f, 0.2f, x + 0.4f, 0.23f, On(p, p.Screen));
                b.Panel(x + 0.1f, 0.26f, x + 0.4f, 0.4f, 0.05f, SteelGrey);
                Octagon(b, x + 0.25f, 0.33f, 0.04f, On(p, HazardOrange));
                b.Rect(x + 0.04f, 0.4f, x + 0.46f, 0.43f, p.Paper);
            }
            b.Panel(3.5f, 0.11f, 3.84f, 0.5f, 0.03f, HazardOrange);
            b.Rect(3.56f, 0.34f, 3.78f, 0.38f, Ink);
            b.Rect(3.56f, 0.24f, 3.78f, 0.28f, Ink);
        }
    }
}
