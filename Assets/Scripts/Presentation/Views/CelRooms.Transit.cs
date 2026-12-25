using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The transit station (twelve cells and up, an entrance the tower runs): fare gates at each end, and a maglev train
        //      standing behind platform screen doors along the middle. An open hall like the lobby, so it draws no room door. ----

        private static void FareGates(Builder b, Palette p, float x0)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = x0 + i * 0.42f;
                b.Panel(x, 0.11f, x + 0.16f, 0.5f, 0.03f, p.Desk);
                b.Rect(x + 0.03f, 0.4f, x + 0.13f, 0.44f, On(p, i == 1 ? new Color32(255, 110, 100, 255) : new Color32(120, 255, 170, 255)));
                if (i < 2) b.Panel(x + 0.16f, 0.3f, x + 0.34f, 0.34f, 0.01f, On(p, p.Screen));
            }
        }

        private static void TransitStation(Builder b, Palette p, int cells, int style)
        {
            float width = cells * WorldSpace.CellSize;
            Color32 body = style == 2 ? new Color32(236, 240, 246, 255) : new Color32(240, 244, 248, 255);
            Color32 stripe = style == 2 ? new Color32(238, 138, 64, 255) : new Color32(62, 172, 190, 255);
            // Gates and a ticket machine at each end.
            FareGates(b, p, 0.2f);
            FareGates(b, p, width - 1.2f);
            b.Panel(1.5f, 0.11f, 1.86f, 0.74f, 0.04f, stripe);
            b.Panel(1.55f, 0.44f, 1.81f, 0.66f, 0.02f, p.Glass);
            b.Rect(1.6f, 0.3f, 1.76f, 0.34f, Ink);
            Display(b, p, 0.3f, 0.72f, 1.2f, 1.04f);
            Display(b, p, width - 1.2f, 0.72f, width - 0.3f, 1.04f);

            float t0 = 2.3f, t1 = width - 1.7f;
            if (t1 - t0 < 4f) return;
            // The track bed and its guideway glow, then the train: nose to the right.
            b.Rect(t0 - 0.1f, 0.11f, t1 + 0.1f, 0.2f, Ink);
            b.Rect(t0, 0.14f, t1, 0.17f, On(p, new Color32(130, 220, 255, 255)));
            float nose = t1 - 0.2f, tail = t0 + 0.2f;
            b.Polygon(Ink, new Vector2(tail - Line, 0.22f - Line), new Vector2(nose + Line, 0.22f - Line), new Vector2(nose + Line, 0.34f), new Vector2(nose - 0.5f, 0.9f + Line), new Vector2(tail + 0.1f, 0.9f + Line), new Vector2(tail - Line, 0.8f));
            b.Polygon(body, new Vector2(tail, 0.22f), new Vector2(nose, 0.22f), new Vector2(nose, 0.33f), new Vector2(nose - 0.5f, 0.9f), new Vector2(tail + 0.1f, 0.9f), new Vector2(tail, 0.8f));
            b.Rect(tail, 0.36f, nose - 0.04f, 0.44f, stripe);
            b.Polygon(p.Glass, new Vector2(nose - 0.62f, 0.56f), new Vector2(nose - 0.2f, 0.56f), new Vector2(nose - 0.42f, 0.82f), new Vector2(nose - 0.62f, 0.82f));
            // Windows and doors along the cars, a joint every four cells.
            for (float x = tail + 0.2f; x + 0.5f < nose - 0.7f; x += 0.66f)
            {
                int n = Mathf.RoundToInt((x - tail) / 0.66f);
                if (n % 6 == 5) { b.Rect(x + 0.2f, 0.22f, x + 0.26f, 0.9f, Ink); continue; }
                if (n % 6 == 2) { b.Panel(x + 0.04f, 0.26f, x + 0.46f, 0.84f, 0.03f, stripe); b.Rect(x + 0.24f, 0.26f, x + 0.26f, 0.84f, Ink); b.Panel(x + 0.09f, 0.56f, x + 0.21f, 0.78f, 0.02f, p.Glass); b.Panel(x + 0.29f, 0.56f, x + 0.41f, 0.78f, 0.02f, p.Glass); continue; }
                b.Panel(x, 0.52f, x + 0.5f, 0.8f, 0.04f, p.LightsOn ? new Color32(255, 244, 196, 255) : p.Glass);
            }
            // Platform screen doors in front: posts, a header beam, a departure board on every other bay.
            b.Panel(t0 - 0.1f, 1.0f, t1 + 0.1f, 1.06f, 0.01f, SteelGrey);
            int bay = 0;
            for (float x = t0; x <= t1 + 0.01f; x += 2f, bay++)
            {
                b.Rect(x - 0.03f, 0.11f, x + 0.03f, 1.0f, Ink);
                b.Rect(x - 0.012f, 0.11f, x + 0.012f, 1.0f, SteelGrey);
                if (bay % 2 == 0 && x + 1.6f <= t1)
                {
                    b.Panel(x + 0.5f, 1.07f, x + 1.5f, 1.2f, 0.02f, p.Glass);
                    if (p.LightsOn) { b.Rect(x + 0.56f, 1.12f, x + 1.0f, 1.15f, new Color32(255, 196, 80, 255)); b.Rect(x + 1.1f, 1.12f, x + 1.42f, 1.15f, p.Screen); }
                }
            }
            b.Rect(t0, 0.5f, t1, 0.515f, p.Trim);
            // Benches between the gates and the platform, where there is room.
            if (cells >= 14) { b.Panel(width - 1.66f, 0.24f, width - 1.3f, 0.3f, 0.02f, p.Wainscot); }
        }
    }
}
