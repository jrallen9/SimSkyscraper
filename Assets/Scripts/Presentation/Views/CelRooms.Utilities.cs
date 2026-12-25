using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The power plant and the water plant (four cells each), run by the tower itself. The door is in cell 1 (x 1.23 to 1.77);
        //      the control board stands left of it, the plant to the right. Each has two looks. ----

        private static readonly Color32 PlasmaHot = new Color32(255, 236, 140, 255);

        /// <summary>A round gauge with a needle, centred on (x, y).</summary>
        private static void Gauge(Builder b, Palette p, float x, float y, float needle)
        {
            Octagon(b, x, y, 0.1f + Line, Ink);
            Octagon(b, x, y, 0.1f, p.Paper);
            float a = needle * Mathf.PI;
            Strip(b, x, y, x - Mathf.Cos(a) * 0.075f, y + Mathf.Sin(a) * 0.075f, 0.018f, Ink);
        }

        /// <summary>A zigzag bolt between two points, flat and bright.</summary>
        private static void Bolt(Builder b, float x0, float y0, float x1, float y1, Color32 colour)
        {
            const int n = 5;
            float px = x0, py = y0;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                float x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t + (i == n ? 0f : (i % 2 == 0 ? 0.07f : -0.07f));
                Strip(b, px, py, x, y, 0.035f, colour);
                px = x; py = y;
            }
        }

        private static void PowerPlant(Builder b, Palette p, int cells, int style)
        {
            Color32 warn = new Color32(255, 110, 100, 255);
            // The control board: a screen of load curves, three gauges, a big red switch.
            b.Panel(0.16f, 0.5f, 1.1f, 1.04f, 0.04f, p.Glass);
            if (p.LightsOn)
            {
                b.Polygon(p.Screen, new Vector2(0.22f, 0.82f), new Vector2(0.4f, 0.9f), new Vector2(0.58f, 0.84f), new Vector2(0.76f, 0.96f), new Vector2(0.76f, 0.92f), new Vector2(0.58f, 0.8f), new Vector2(0.4f, 0.86f), new Vector2(0.22f, 0.78f));
                b.Rect(0.22f, 0.7f, 0.5f, 0.73f, p.Glow); b.Rect(0.22f, 0.62f, 0.4f, 0.65f, p.Glow);
                b.Rect(0.84f, 0.6f, 1.02f, 0.98f, new Color32(40, 70, 90, 255));
                b.Rect(0.84f, 0.6f, 1.02f, 0.84f, p.Screen);
            }
            b.Panel(0.16f, 0.11f, 1.1f, 0.4f, 0.03f, p.Desk);
            Gauge(b, p, 0.34f, 0.28f, 0.7f); Gauge(b, p, 0.62f, 0.28f, 0.3f);
            Octagon(b, 0.9f, 0.27f, 0.07f, Ink); Octagon(b, 0.9f, 0.27f, 0.05f, On(p, warn));

            if (style == 2) { CapacitorBank(b, p, cells * WorldSpace.CellSize - 0.14f); return; }
            // The reactor: a ring of containment around a glowing plasma loop, field coils on the rim, a cooling stack beside it.
            float cx = 2.82f, cy = 0.62f;
            b.Panel(2.3f, 0.11f, 3.34f, 0.24f, 0.04f, p.Wainscot);
            b.Rect(cx - 0.05f, 0.24f, cx + 0.05f, 0.3f, Ink);
            Octagon(b, cx, cy, 0.42f + Line, Ink);
            Octagon(b, cx, cy, 0.42f, SteelGrey);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + Mathf.PI / 8f;
                Octagon(b, cx + Mathf.Cos(a) * 0.37f, cy + Mathf.Sin(a) * 0.37f, 0.045f, On(p, new Color32(120, 220, 255, 255)));
            }
            Octagon(b, cx, cy, 0.29f, Ink);
            Octagon(b, cx, cy, 0.26f, On(p, new Color32(255, 150, 60, 255)));
            Octagon(b, cx, cy, 0.17f, p.LightsOn ? PlasmaHot : p.Glass);
            Octagon(b, cx, cy, 0.09f, p.Glass);
            // Cooling stack and its vent.
            b.Panel(3.5f, 0.11f, 3.78f, 0.9f, 0.04f, p.Desk);
            for (int i = 0; i < 5; i++) b.Rect(3.54f, 0.2f + i * 0.14f, 3.74f, 0.23f + i * 0.14f, i % 2 == 0 ? p.Wainscot : p.Trim);
            Hazard(b, 3.5f, 0.9f, 3.78f, 0.97f);
            b.Rect(3.34f, 0.18f, 3.5f, 0.21f, Ink);
        }

        /// <summary>2: a row of storage cells with charge bars, and an arc between two electrodes.</summary>
        private static void CapacitorBank(Builder b, Palette p, float right)
        {
            Color32 charge = On(p, new Color32(255, 214, 90, 255));
            int cells = 4;
            for (int i = 0; i < cells; i++)
            {
                float x = 1.98f + i * 0.3f;
                b.Panel(x, 0.11f, x + 0.24f, 0.72f, 0.04f, p.Desk);
                b.Rect(x + 0.05f, 0.18f, x + 0.19f, 0.62f, p.Glass);
                float h = (0.14f + 0.1f * ((i * 3) % 4)) ;
                b.Rect(x + 0.06f, 0.19f, x + 0.18f, 0.19f + Mathf.Min(h, 0.42f), charge);
                Octagon(b, x + 0.12f, 0.67f, 0.025f, On(p, new Color32(120, 220, 255, 255)));
            }
            // Two electrodes on posts with an arc between them, a transformer on the right.
            b.Rect(3.28f, 0.11f, 3.33f, 0.82f, Ink); b.Rect(3.62f, 0.11f, 3.67f, 0.82f, Ink);
            Octagon(b, 3.305f, 0.88f, 0.07f, SteelGrey); Octagon(b, 3.645f, 0.88f, 0.07f, SteelGrey);
            if (p.LightsOn) Bolt(b, 3.34f, 0.88f, 3.6f, 0.88f, PlasmaHot);
            b.Panel(3.2f, 0.11f, 3.76f, 0.2f, 0.03f, p.Wainscot);
            b.Panel(1.96f, 0.76f, 3.12f, 0.84f, 0.02f, SteelGrey);
            Hazard(b, 1.96f, 0.9f, 3.12f, 0.98f);
        }

        private static void WaterPlant(Builder b, Palette p, int cells, int style)
        {
            Color32 water = On(p, new Color32(80, 190, 255, 255)), foam = On(p, new Color32(200, 240, 255, 255));
            // The control board: level readouts and a flow gauge.
            b.Panel(0.16f, 0.5f, 1.1f, 1.04f, 0.04f, p.Glass);
            if (p.LightsOn)
                for (int i = 0; i < 4; i++)
                {
                    b.Rect(0.24f + i * 0.2f, 0.58f, 0.34f + i * 0.2f, 0.9f, new Color32(30, 60, 90, 255));
                    b.Rect(0.24f + i * 0.2f, 0.58f, 0.34f + i * 0.2f, 0.58f + 0.1f + 0.07f * ((i * 3) % 4), water);
                }
            b.Panel(0.16f, 0.11f, 1.1f, 0.4f, 0.03f, p.Desk);
            Gauge(b, p, 0.4f, 0.28f, 0.55f);
            b.Panel(0.64f, 0.2f, 0.98f, 0.34f, 0.03f, p.Glass);
            b.Rect(0.68f, 0.25f, 0.84f, 0.28f, On(p, p.Screen));

            if (style == 2) { Filtration(b, p, water, foam); return; }
            // Two tall tanks with waves on top and level marks, joined by a pipe, a pump between.
            for (int t = 0; t < 2; t++)
            {
                float x = 1.98f + t * 1.1f;
                b.Panel(x, 0.11f, x + 0.8f, 1.02f, 0.12f, p.Glass);
                float level = t == 0 ? 0.76f : 0.52f;
                b.Rect(x + 0.05f, 0.16f, x + 0.75f, level, water);
                b.Polygon(foam, new Vector2(x + 0.05f, level), new Vector2(x + 0.75f, level), new Vector2(x + 0.6f, level + 0.05f), new Vector2(x + 0.4f, level + 0.02f), new Vector2(x + 0.22f, level + 0.06f), new Vector2(x + 0.05f, level + 0.03f));
                for (int i = 0; i < 4; i++) b.Rect(x + 0.62f, 0.26f + i * 0.2f, x + 0.75f, 0.275f + i * 0.2f, Ink);
                if (p.LightsOn) for (int i = 0; i < 3; i++) Octagon(b, x + 0.18f + i * 0.16f, 0.26f + i * 0.08f, 0.025f, p.Paper);
            }
            b.Rect(2.78f, 0.3f, 3.08f, 0.36f, SteelGrey);
            Octagon(b, 2.93f, 0.2f, 0.09f, Ink); Octagon(b, 2.93f, 0.2f, 0.065f, HazardOrange);
        }

        /// <summary>2: a manifold feeding four vertical light tubes that treat the water.</summary>
        private static void Filtration(Builder b, Palette p, Color32 water, Color32 foam)
        {
            b.Panel(1.96f, 0.11f, 3.86f, 0.24f, 0.03f, SteelGrey);
            for (int i = 0; i < 4; i++)
            {
                float x = 2.06f + i * 0.46f;
                b.Panel(x, 0.24f, x + 0.3f, 0.96f, 0.1f, p.Glass);
                b.Rect(x + 0.04f, 0.28f, x + 0.26f, 0.8f, water);
                b.Rect(x + 0.13f, 0.28f, x + 0.17f, 0.9f, On(p, new Color32(214, 170, 255, 255)));
                b.Panel(x + 0.02f, 0.94f, x + 0.28f, 1.01f, 0.02f, SteelGrey);
            }
            b.Rect(2.0f, 1.01f, 3.86f, 1.05f, SteelGrey);
        }
    }
}
