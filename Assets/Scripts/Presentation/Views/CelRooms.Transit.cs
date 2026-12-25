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

        private static void TransitStation(Builder b, Palette p, int cells, int style, float trainShare = 1f)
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
            float nose = t0 + (t1 - t0) * trainShare - 0.2f, tail = t0 + 0.2f;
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

        // ---- The docking port (ten cells and up, an entrance high in the tower): arrival gates at the left end, a shuttle
        //      seen through the bay window in the middle with a boarding tube down to the floor, and a goods bay at the right end. ----

        private static void DockingPort(Builder b, Palette p, bool lit, int cells, int style)
        {
            float width = cells * WorldSpace.CellSize;
            Color32 hull = style == 2 ? new Color32(250, 226, 170, 255) : new Color32(232, 238, 246, 255);
            Color32 mark = style == 2 ? new Color32(214, 96, 92, 255) : new Color32(84, 140, 214, 255);
            Color32 sky = lit ? new Color32(150, 208, 236, 255) : p.Glass;
            FareGates(b, p, 0.2f);
            Display(b, p, 0.3f, 0.72f, 1.2f, 1.04f);

            // The bay window, framed in hazard tape, with cloud tops by day and stars by night.
            float w0 = 1.9f, w1 = width - 3.0f;
            if (w1 - w0 < 3f) w1 = width - 0.3f;
            Hazard(b, w0 - 0.08f, 0.11f, w1 + 0.08f, 0.18f);
            b.Panel(w0, 0.18f, w1, 1.1f, 0.12f, sky);
            if (lit)
            {
                b.Polygon(new Color32(226, 242, 250, 255), new Vector2(w0 + 0.04f, 0.2f), new Vector2(w1 - 0.04f, 0.2f), new Vector2(w1 - 0.04f, 0.3f), new Vector2(w0 + (w1 - w0) * 0.7f, 0.4f), new Vector2(w0 + (w1 - w0) * 0.35f, 0.32f), new Vector2(w0 + 0.04f, 0.38f));
            }
            else
                for (int i = 0; i < 9; i++)
                    b.Rect(w0 + (w1 - w0) * (0.06f + i * 0.105f), 0.5f + ((i * 7) % 5) * 0.11f, w0 + (w1 - w0) * (0.06f + i * 0.105f) + 0.025f, 0.525f + ((i * 7) % 5) * 0.11f, p.Trim);
            // The shuttle, nose to the left: hull, cockpit, tail fin, engine glow, a stripe.
            float s0 = w0 + 0.5f, s1 = Mathf.Min(w1 - 0.5f, w0 + 5.2f);
            float len = s1 - s0;
            b.Polygon(Ink, new Vector2(s0 - Line, 0.56f), new Vector2(s0 + len * 0.16f, 0.4f - Line), new Vector2(s1 - 0.1f, 0.4f - Line), new Vector2(s1 + Line, 0.5f), new Vector2(s1 + Line, 0.78f), new Vector2(s1 - 0.2f, 0.86f + Line), new Vector2(s0 + len * 0.3f, 0.86f + Line), new Vector2(s0 + len * 0.1f, 0.72f));
            b.Polygon(hull, new Vector2(s0, 0.56f), new Vector2(s0 + len * 0.16f, 0.4f), new Vector2(s1 - 0.1f, 0.4f), new Vector2(s1, 0.5f), new Vector2(s1, 0.78f), new Vector2(s1 - 0.2f, 0.86f), new Vector2(s0 + len * 0.3f, 0.86f), new Vector2(s0 + len * 0.1f, 0.71f));
            b.Polygon(p.Glass, new Vector2(s0 + len * 0.13f, 0.64f), new Vector2(s0 + len * 0.3f, 0.64f), new Vector2(s0 + len * 0.3f, 0.8f), new Vector2(s0 + len * 0.22f, 0.76f));
            b.Rect(s0 + len * 0.18f, 0.48f, s1 - 0.04f, 0.54f, mark);
            b.Polygon(Ink, new Vector2(s1 - 0.7f, 0.86f), new Vector2(s1 - 0.1f, 0.86f), new Vector2(s1 - 0.06f, 1.08f), new Vector2(s1 - 0.3f, 1.08f));
            b.Polygon(mark, new Vector2(s1 - 0.64f, 0.87f), new Vector2(s1 - 0.14f, 0.87f), new Vector2(s1 - 0.1f, 1.04f), new Vector2(s1 - 0.3f, 1.04f));
            for (float x = s0 + len * 0.38f; x + 0.22f < s1 - 0.7f; x += 0.36f) b.Panel(x, 0.62f, x + 0.22f, 0.76f, 0.04f, p.LightsOn ? new Color32(255, 244, 196, 255) : p.Glass);
            b.Panel(s1 - 0.02f, 0.52f, s1 + 0.14f, 0.74f, 0.04f, SteelGrey);
            if (p.LightsOn) b.Polygon(new Color32(130, 220, 255, 255), new Vector2(s1 + 0.14f, 0.56f), new Vector2(s1 + 0.4f, 0.63f), new Vector2(s1 + 0.14f, 0.7f));
            // The boarding tube: a ribbed sleeve from the hull down to a gate on the floor.
            float tube = s0 + len * 0.34f;
            b.Panel(tube, 0.11f, tube + 0.5f, 0.6f, 0.03f, p.Desk);
            for (int i = 0; i < 4; i++) b.Rect(tube + 0.02f, 0.2f + i * 0.1f, tube + 0.48f, 0.22f + i * 0.1f, Ink);
            b.Panel(tube + 0.1f, 0.11f, tube + 0.4f, 0.48f, 0.04f, p.Glass);
            b.Rect(tube + 0.1f, 0.5f, tube + 0.4f, 0.53f, On(p, new Color32(120, 255, 170, 255)));

            if (w1 > width - 1f) return;
            // The goods bay: cargo pods on a roller bed, a lift arm, a lit scale.
            float g0 = w1 + 0.3f, g1 = width - 0.2f;
            b.Panel(g0, 0.11f, g1, 0.22f, 0.03f, p.Wainscot);
            for (float x = g0 + 0.1f; x < g1 - 0.05f; x += 0.16f) Octagon(b, x, 0.165f, 0.025f, Ink);
            Crate(b, p, g0 + 0.1f, 0.22f, 0.5f, 0.3f, CrateBlue);
            Crate(b, p, g0 + 0.7f, 0.22f, 0.44f, 0.24f, CrateBrown);
            Crate(b, p, g0 + 0.16f, 0.52f, 0.4f, 0.22f, CrateBrown);
            b.Rect(g1 - 0.9f, 0.22f, g1 - 0.84f, 0.96f, Ink);
            b.Panel(g1 - 1.3f, 0.92f, g1 - 0.2f, 0.98f, 0.01f, SteelGrey);
            b.Panel(g1 - 0.7f, 0.84f, g1 - 0.46f, 0.92f, 0.02f, HazardOrange);
            b.Rect(g1 - 0.585f, 0.6f, g1 - 0.575f, 0.84f, Ink);
            Crate(b, p, g1 - 0.76f, 0.4f, 0.36f, 0.2f, CrateBlue);
            Display(b, p, g0 + 0.1f, 0.84f, g0 + 0.9f, 1.06f);
        }

        // ---- The elevated rail station (twelve cells and up, part way up the tower): the ground station's gates, train and
        //      platform doors, but out in the open: sky and a far skyline behind the train, and the viaduct's truss under it. ----

        private static void ElevatedRail(Builder b, Palette p, bool lit, int cells, int style)
        {
            float width = cells * WorldSpace.CellSize;
            float t0 = 2.3f, t1 = width - 1.7f;
            if (t1 - t0 >= 4f)
            {
                Color32 sky = lit ? new Color32(150, 208, 236, 255) : p.Glass;
                Color32 far = lit ? new Color32(112, 170, 206, 255) : new Color32(44, 56, 96, 255);
                b.Panel(t0 - 0.1f, 0.2f, t1 + 0.1f, 1.0f, 0.04f, sky);
                // The skyline: towers of uneven height, their windows lit at night.
                int n = 0;
                for (float x = t0; x + 0.5f < t1; x += 0.62f, n++)
                {
                    float h = 0.5f + ((n * 5) % 4) * 0.11f;
                    b.Rect(x, 0.22f, x + 0.5f, 0.22f + h, far);
                    if (!lit) for (int k = 0; k < 3; k++) b.Rect(x + 0.1f + (k % 2) * 0.2f, 0.3f + k * 0.14f, x + 0.16f + (k % 2) * 0.2f, 0.34f + k * 0.14f, new Color32(255, 236, 160, 255));
                }
            }
            // The train has pulled part way in, so the open side of the viaduct shows beyond its nose.
            TransitStation(b, p, cells, style, 0.6f);
            if (t1 - t0 < 4f) return;
            // The viaduct's parapet along the open side: a rail on crossed braces.
            float open = t0 + (t1 - t0) * 0.6f + 0.1f;
            b.Rect(open, 0.36f, t1, 0.39f, SteelGrey);
            for (float x = open; x + 0.3f <= t1; x += 0.6f)
            {
                Strip(b, x, 0.2f, x + 0.3f, 0.36f, 0.015f, SteelGrey);
                Strip(b, x + 0.3f, 0.36f, Mathf.Min(x + 0.6f, t1), 0.2f, 0.015f, SteelGrey);
            }
        }

        // ---- The air taxi deck (six to twelve cells, high in the tower): a gate and a beacon mast at the left, then a bay open
        //      to the sky with a lit landing ring and a flying car on it; a second one on approach where the deck is long. ----

        /// <summary>The skyline's flying craft, landed: the same dark hull, lit cabin, white nose and red tail, on two skids.</summary>
        private static void AirTaxi(Builder b, Palette p, float x, float y, float size, Color32 hull)
        {
            float len = 1.5f * size, tall = 0.42f * size, x0 = x - len * 0.5f;
            b.Rect(x0 + len * 0.2f, y, x0 + len * 0.26f, y + 0.08f * size, Ink);
            b.Rect(x0 + len * 0.6f, y, x0 + len * 0.66f, y + 0.08f * size, Ink);
            b.Rect(x0 + len * 0.12f, y, x0 + len * 0.76f, y + 0.025f * size, Ink);
            y += 0.06f * size;
            b.Polygon(hull, new Vector2(x0, y + tall * 0.25f), new Vector2(x0 + len * 0.72f, y), new Vector2(x0 + len, y + tall * 0.4f), new Vector2(x0 + len * 0.7f, y + tall), new Vector2(x0 + len * 0.14f, y + tall));
            b.Rect(x0 + len * 0.28f, y + tall * 0.5f, x0 + len * 0.62f, y + tall * 0.82f, new Color32(110, 232, 236, 255));
            b.Rect(x0 + len * 0.86f, y + tall * 0.24f, x0 + len * 0.96f, y + tall * 0.5f, new Color32(250, 252, 255, 255));
            b.Rect(x0, y + tall * 0.3f, x0 + len * 0.1f, y + tall * 0.6f, new Color32(255, 96, 90, 255));
        }

        private static void AirTaxiDeck(Builder b, Palette p, bool lit, int cells, int style)
        {
            float width = cells * WorldSpace.CellSize;
            Color32 sky = lit ? new Color32(150, 208, 236, 255) : p.Glass;
            Color32 body = style == 2 ? new Color32(70, 58, 96, 255) : new Color32(44, 60, 92, 255);
            // The gate: one fare post, a display, a beacon on a mast.
            b.Panel(0.24f, 0.11f, 0.4f, 0.5f, 0.03f, p.Desk);
            b.Rect(0.27f, 0.4f, 0.37f, 0.44f, On(p, new Color32(120, 255, 170, 255)));
            b.Panel(0.4f, 0.3f, 0.7f, 0.34f, 0.01f, On(p, p.Screen));
            Display(b, p, 0.22f, 0.74f, 1.0f, 1.04f);
            b.Rect(1.28f, 0.11f, 1.32f, 0.96f, Ink);
            Octagon(b, 1.3f, 1.0f, 0.06f, On(p, HazardOrange));
            // The open bay and its sky.
            float w0 = 1.6f, w1 = width - 0.2f;
            b.Panel(w0, 0.11f, w1, 1.12f, 0.12f, sky);
            if (lit)
            {
                // Two flat clouds.
                b.Panel(w0 + (w1 - w0) * 0.55f, 0.84f, w0 + (w1 - w0) * 0.55f + 0.9f, 0.94f, 0.04f, new Color32(226, 242, 250, 255));
                b.Panel(w0 + 0.2f, 0.94f, w0 + 0.8f, 1.02f, 0.03f, new Color32(226, 242, 250, 255));
            }
            else for (int i = 0; i < 6; i++) b.Rect(w0 + (w1 - w0) * (0.1f + i * 0.15f), 0.6f + ((i * 7) % 4) * 0.12f, w0 + (w1 - w0) * (0.1f + i * 0.15f) + 0.025f, 0.625f + ((i * 7) % 4) * 0.12f, p.Trim);
            // The pad: a deck with a lit ring and edge lights, hazard tape at its lip.
            float pad = w0 + 0.3f, padEnd = Mathf.Min(w1 - 0.3f, pad + 3.4f), mid = (pad + padEnd) * 0.5f;
            b.Panel(pad, 0.11f, padEnd, 0.2f, 0.02f, SteelGrey);
            Hazard(b, pad, 0.11f, padEnd, 0.15f);
            b.Rect(mid - 0.9f, 0.2f, mid + 0.9f, 0.225f, On(p, new Color32(130, 220, 255, 255)));
            for (float x = pad + 0.1f; x < padEnd; x += 0.5f) Octagon(b, x, 0.215f, 0.025f, On(p, HazardOrange));
            AirTaxi(b, p, mid, 0.225f, 1.15f, body);
            // A second taxi coming in, small and high, where the deck is long enough to see it.
            if (w1 - padEnd > 1.4f) AirTaxi(b, p, (padEnd + w1) * 0.5f + 0.2f, 0.7f, 0.6f, body);
        }

        // ---- The skybridge (four to eight cells, high in the tower): a glass tube toward the next tower. One long pane of
        //      sky with the far tower in it, mullions and a handrail in front, an arched truss over, guide lights in the floor. ----

        private static void Skybridge(Builder b, Palette p, bool lit, int cells, int style)
        {
            float width = cells * WorldSpace.CellSize, g0 = 0.16f, g1 = width - 0.16f;
            Color32 sky = lit ? new Color32(150, 208, 236, 255) : p.Glass;
            Color32 far = lit ? new Color32(112, 170, 206, 255) : new Color32(44, 56, 96, 255);
            b.Panel(g0, 0.11f, g1, 1.12f, 0.1f, sky);
            // The neighbouring tower the bridge leads to, at the far end, and lower roofs before it.
            b.Rect(g1 - 0.7f, 0.13f, g1 - 0.06f, 1.08f, far);
            for (int i = 0; i < 5; i++) b.Rect(g1 - 0.6f + (i % 2) * 0.28f, 0.24f + i * 0.16f, g1 - 0.44f + (i % 2) * 0.28f, 0.3f + i * 0.16f, lit ? sky : new Color32(255, 236, 160, 255));
            int n = 0;
            for (float x = g0 + 0.2f; x + 0.5f < g1 - 0.8f; x += 0.62f, n++) b.Rect(x, 0.13f, x + 0.5f, 0.3f + ((n * 5) % 4) * 0.09f, far);
            if (lit) b.Panel(g0 + 0.5f, 0.86f, g0 + 1.3f, 0.95f, 0.04f, new Color32(226, 242, 250, 255));
            // The tube: an arched truss overhead, mullions every cell, a handrail.
            Color32 frame = style == 2 ? HazardOrange : SteelGrey;
            float mid = width * 0.5f;
            Strip(b, g0, 0.9f, mid, 1.08f, 0.025f, frame);
            Strip(b, mid, 1.08f, g1, 0.9f, 0.025f, frame);
            for (float x = 1f; x < width - 0.5f; x += 1f)
            {
                b.Rect(x - 0.02f, 0.11f, x + 0.02f, 1.1f, Ink);
                b.Rect(x - 0.008f, 0.11f, x + 0.008f, 1.1f, frame);
            }
            b.Rect(g0, 0.44f, g1, 0.47f, Ink);
            b.Rect(g0, 0.11f, g1, 0.16f, p.Wainscot);
            for (float x = 0.5f; x < width - 0.2f; x += 0.5f) b.Rect(x - 0.08f, 0.125f, x + 0.08f, 0.145f, On(p, new Color32(130, 220, 255, 255)));
        }
    }
}
