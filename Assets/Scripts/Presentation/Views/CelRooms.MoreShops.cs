using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- More shops (Formulas.md 88): the market hall, the outfitter and the bookshop. One look each.
        //      What greets a customer is left of the door (x 0.1 to 1.15), the goods are right of it. ----

        // ---- Market hall: a trolley by the door, then a row of stalls under striped awnings: greens, fish on ice, bread, flowers. ----

        private static void MarketHall(Builder b, Palette p, int style, float right)
        {
            if (style == 0) { b.Panel(1.98f, 0.11f, 3.18f, 0.4f, 0.02f, p.Wainscot); return; }

            Display(b, p, 0.2f, 0.76f, 1.08f, 1.04f);
            // The trolley: a wire basket on wheels with a few packs in it.
            b.Panel(0.5f, 0.34f, 0.62f, 0.46f, 0.02f, Packs[0]); b.Panel(0.66f, 0.34f, 0.8f, 0.5f, 0.02f, Packs[1]);
            b.Panel(0.38f, 0.22f, 0.92f, 0.4f, 0.03f, SteelGrey);
            for (float x = 0.47f; x < 0.9f; x += 0.09f) b.Rect(x, 0.22f, x + 0.012f, 0.4f, Ink);
            b.Rect(0.38f, 0.3f, 0.92f, 0.312f, Ink);
            b.Polygon(Ink, new Vector2(0.26f, 0.46f), new Vector2(0.4f, 0.36f), new Vector2(0.42f, 0.39f), new Vector2(0.28f, 0.49f));
            b.Rect(0.2f, 0.47f, 0.3f, 0.5f, Ink);
            Octagon(b, 0.46f, 0.16f, 0.05f, Ink); Octagon(b, 0.84f, 0.16f, 0.05f, Ink);

            Color32[] cloth = { new Color32(86, 178, 112, 255), new Color32(96, 170, 226, 255), new Color32(240, 180, 70, 255), new Color32(214, 110, 170, 255) };
            int stalls = Mathf.Max(1, Mathf.FloorToInt((right - 0.1f - 1.9f + 0.001f) / 1.49f));
            for (int i = 0; i < stalls; i++) Stall(b, p, 1.9f + i * 1.49f, i % 4, cloth[i % 4]);
        }

        /// <summary>One stall 1.36 wide: two posts, a striped awning, a table and what it sells.</summary>
        private static void Stall(Builder b, Palette p, float x0, int sells, Color32 stripe)
        {
            const float w = 1.36f;
            b.Rect(x0 + 0.04f, 0.11f, x0 + 0.08f, 0.9f, Ink);
            b.Rect(x0 + w - 0.08f, 0.11f, x0 + w - 0.04f, 0.9f, Ink);

            switch (sells)
            {
                case 0: // greens and fruit in three tilted crates
                    for (int i = 0; i < 3; i++)
                    {
                        float x = x0 + 0.14f + i * 0.38f;
                        Color32 c = i == 0 ? new Color32(236, 72, 96, 255) : i == 1 ? p.Plant : HazardOrange;
                        for (int k = 0; k < 3; k++) Octagon(b, x + 0.07f + k * 0.1f, 0.6f + (k % 2) * 0.03f, 0.055f, c);
                        b.Polygon(Ink, new Vector2(x - 0.02f, 0.44f), new Vector2(x + 0.36f, 0.44f), new Vector2(x + 0.36f, 0.6f), new Vector2(x - 0.02f, 0.54f));
                        b.Polygon(p.Wood, new Vector2(x, 0.45f), new Vector2(x + 0.34f, 0.45f), new Vector2(x + 0.34f, 0.575f), new Vector2(x, 0.52f));
                    }
                    break;
                case 1: // fish laid on a bed of ice
                    b.Panel(x0 + 0.12f, 0.44f, x0 + w - 0.12f, 0.56f, 0.04f, new Color32(206, 234, 250, 255));
                    for (int i = 0; i < 4; i++)
                    {
                        float x = x0 + 0.18f + i * 0.26f, y = 0.56f + (i % 2) * 0.02f;
                        b.Panel(x, y, x + 0.17f, y + 0.07f, 0.03f, i % 2 == 0 ? SteelGrey : new Color32(240, 150, 140, 255));
                        b.Polygon(Ink, new Vector2(x + 0.16f, y + 0.035f), new Vector2(x + 0.24f, y - 0.01f), new Vector2(x + 0.24f, y + 0.08f));
                        b.Rect(x + 0.03f, y + 0.04f, x + 0.05f, y + 0.055f, Ink);
                    }
                    b.Panel(x0 + 0.5f, 0.7f, x0 + 0.86f, 0.8f, 0.02f, p.Paper);
                    b.Rect(x0 + 0.55f, 0.74f, x0 + 0.81f, 0.76f, Ink);
                    break;
                case 2: // loaves on a shelf, long loaves standing in a basket
                    Color32 crust = new Color32(214, 160, 90, 255);
                    b.Panel(x0 + 0.14f, 0.64f, x0 + w - 0.14f, 0.67f, 0.01f, p.Trim);
                    for (int i = 0; i < 4; i++) b.Panel(x0 + 0.2f + i * 0.25f, 0.67f, x0 + 0.4f + i * 0.25f, 0.77f, 0.05f, crust);
                    for (int i = 0; i < 4; i++) b.Panel(x0 + 0.2f + i * 0.07f, 0.5f, x0 + 0.25f + i * 0.07f, 0.6f + (i % 2) * 0.03f, 0.02f, crust);
                    b.Panel(x0 + 0.16f, 0.44f, x0 + 0.52f, 0.54f, 0.03f, p.Wood);
                    for (int i = 0; i < 3; i++) Octagon(b, x0 + 0.72f + i * 0.18f, 0.49f, 0.06f, i == 1 ? p.Paper : crust);
                    break;
                default: // flowers in buckets
                    for (int i = 0; i < 4; i++)
                    {
                        float x = x0 + 0.16f + i * 0.28f;
                        Color32 bloom = Packs[(i * 2) % Packs.Length];
                        b.Rect(x + 0.06f, 0.56f, x + 0.075f, 0.7f, p.Plant); b.Rect(x + 0.14f, 0.56f, x + 0.155f, 0.76f, p.Plant);
                        Octagon(b, x + 0.065f, 0.72f, 0.05f, bloom); Octagon(b, x + 0.15f, 0.78f, 0.05f, bloom); Octagon(b, x + 0.11f, 0.66f, 0.045f, p.Plant);
                        b.Polygon(Ink, new Vector2(x + 0.02f, 0.44f), new Vector2(x + 0.2f, 0.44f), new Vector2(x + 0.24f, 0.6f), new Vector2(x - 0.02f, 0.6f));
                        b.Polygon(SteelGrey, new Vector2(x + 0.04f, 0.45f), new Vector2(x + 0.18f, 0.45f), new Vector2(x + 0.21f, 0.58f), new Vector2(x + 0.01f, 0.58f));
                    }
                    break;
            }

            // The table with a price card, then the awning over everything: stripes and a fringe.
            b.Panel(x0 + 0.1f, 0.11f, x0 + w - 0.1f, 0.4f, 0.02f, p.Wood);
            b.Panel(x0 + 0.06f, 0.4f, x0 + w - 0.06f, 0.44f, 0.01f, p.Trim);
            b.Panel(x0 + 0.52f, 0.2f, x0 + 0.84f, 0.32f, 0.02f, p.Paper);
            b.Rect(x0 + 0.57f, 0.25f, x0 + 0.79f, 0.27f, Ink);
            b.Polygon(Ink, new Vector2(x0 - 0.03f, 0.84f), new Vector2(x0 + w + 0.03f, 0.84f), new Vector2(x0 + w - 0.05f, 1.07f), new Vector2(x0 + 0.05f, 1.07f));
            const int stripes = 8;
            for (int i = 0; i < stripes; i++)
            {
                float a = x0 + w * i / stripes, c = x0 + w * (i + 1) / stripes;
                float topA = x0 + 0.07f + (w - 0.14f) * i / stripes, topC = x0 + 0.07f + (w - 0.14f) * (i + 1) / stripes;
                Color32 colour = i % 2 == 0 ? stripe : p.Paper;
                b.Polygon(colour, new Vector2(a, 0.9f), new Vector2(c, 0.9f), new Vector2(topC, 1.045f), new Vector2(topA, 1.045f));
                b.Rect(a + (i == 0 ? 0f : 0.01f), 0.865f, c - (i == stripes - 1 ? 0f : 0.01f), 0.9f, colour);
            }
        }

        // ---- Outfitter: a dressed figure and a mirror by the door, a rail of clothes over a row of boots, helmets and folded gear behind the counter. ----

        private static void Outfitter(Builder b, Palette p, int style, float right)
        {
            if (style == 0) { b.Panel(right - 0.86f, 0.11f, right - 0.08f, 0.44f, 0.02f, p.Wainscot); return; }
            Color32 mirror = new Color32(196, 222, 236, 255), glint = new Color32(236, 246, 250, 255);
            Color32[] cloth =
            {
                new Color32(240, 180, 70, 255), new Color32(62, 172, 160, 255), new Color32(226, 84, 76, 255), new Color32(236, 240, 246, 255),
                new Color32(154, 114, 194, 255), new Color32(60, 70, 104, 255),
            };

            // The figure in the window: a jacket with a bright stripe on a stand.
            b.Panel(0.22f, 0.11f, 0.54f, 0.17f, 0.02f, p.Desk);
            b.Rect(0.37f, 0.17f, 0.39f, 0.42f, Ink);
            b.Polygon(Ink, new Vector2(0.25f, 0.39f), new Vector2(0.51f, 0.39f), new Vector2(0.55f, 0.8f), new Vector2(0.44f, 0.85f), new Vector2(0.32f, 0.85f), new Vector2(0.21f, 0.8f));
            b.Polygon(HazardOrange, new Vector2(0.275f, 0.415f), new Vector2(0.485f, 0.415f), new Vector2(0.52f, 0.785f), new Vector2(0.43f, 0.825f), new Vector2(0.33f, 0.825f), new Vector2(0.24f, 0.785f));
            b.Rect(0.37f, 0.42f, 0.39f, 0.82f, Ink);
            b.Rect(0.26f, 0.6f, 0.5f, 0.64f, p.Paper);
            Octagon(b, 0.38f, 0.93f, 0.065f + Line * 0.6f, Ink);
            Octagon(b, 0.38f, 0.93f, 0.065f, p.Desk);
            // The mirror, on a wooden frame.
            b.Panel(0.7f, 0.14f, 1.08f, 1.0f, 0.06f, p.Wood);
            b.Panel(0.75f, 0.2f, 1.03f, 0.94f, 0.04f, mirror);
            b.Polygon(glint, new Vector2(0.78f, 0.36f), new Vector2(0.84f, 0.36f), new Vector2(1.0f, 0.78f), new Vector2(0.94f, 0.78f));

            // The rail: clothes on hangers, boots in a row under them.
            float railEnd = right - 0.98f;
            b.Rect(1.95f, 0.11f, 1.98f, 0.94f, Ink); b.Rect(railEnd - 0.03f, 0.11f, railEnd, 0.94f, Ink);
            b.Rect(1.92f, 0.92f, railEnd + 0.03f, 0.95f, Ink);
            int n = 0;
            for (float x = 2.03f; x + 0.14f <= railEnd - 0.05f; x += 0.165f, n++)
            {
                float hem = 0.44f + ((n * 5) % 3) * 0.09f;
                b.Rect(x + 0.06f, 0.88f, x + 0.08f, 0.92f, Ink);
                b.Panel(x, hem, x + 0.14f, 0.88f, 0.03f, cloth[n % cloth.Length]);
                if (n % 2 == 0) b.Rect(x + 0.02f, 0.74f, x + 0.12f, 0.77f, p.Paper);
            }
            for (float x = 2.04f; x + 0.2f <= railEnd - 0.04f; x += 0.3f)
            {
                b.Panel(x, 0.11f, x + 0.2f, 0.18f, 0.02f, p.Wood);
                b.Panel(x, 0.11f, x + 0.1f, 0.32f, 0.02f, p.Wood);
                b.Rect(x, 0.26f, x + 0.1f, 0.28f, Ink);
            }

            // Behind the counter: a shelf of helmets with lit visors over a shelf of folded gear.
            float c0 = right - 0.86f;
            b.Panel(c0 + 0.02f, 0.84f, right - 0.1f, 0.87f, 0.01f, p.Trim);
            for (float x = c0 + 0.14f; x + 0.1f <= right - 0.1f; x += 0.25f)
            {
                Octagon(b, x, 0.96f, 0.085f + Line * 0.6f, Ink);
                Octagon(b, x, 0.96f, 0.085f, SteelGrey);
                b.Panel(x - 0.01f, 0.93f, x + 0.075f, 0.99f, 0.02f, On(p, p.Screen));
            }
            b.Panel(c0 + 0.02f, 0.58f, right - 0.1f, 0.61f, 0.01f, p.Trim);
            n = 0;
            for (float x = c0 + 0.06f; x + 0.2f <= right - 0.12f; x += 0.25f, n++)
                for (int k = 0; k < 2 + n % 2; k++)
                    b.Panel(x, 0.61f + k * 0.055f, x + 0.2f, 0.655f + k * 0.055f, 0.015f, cloth[(n + k * 2 + 1) % cloth.Length]);
            b.Panel(c0, 0.11f, right - 0.08f, 0.44f, 0.02f, p.Wainscot);
            b.Panel(c0 - 0.03f, 0.45f, right - 0.06f, 0.48f, 0.01f, p.Trim);
            Monitor(b, p, right - 0.3f, 0.52f);
        }

        // ---- Bookshop: an armchair under a reading lamp left of the door, shelves to the ceiling and a table of new books right of it. ----

        private static void Bookshop(Builder b, Palette p, int style)
        {
            if (style == 0) { b.Panel(1.92f, 0.11f, 2.88f, 0.48f, 0.02f, p.Wainscot); return; }
            Color32 amber = On(p, Candle), leather = new Color32(176, 84, 70, 255);
            Color32[] spines = { p.Paper, new Color32(226, 84, 76, 255), new Color32(96, 170, 226, 255), new Color32(240, 180, 70, 255) };

            // A short shelf on the wall, the armchair, the lamp and a pile of books to read.
            b.Panel(0.16f, 0.82f, 0.74f, 0.85f, 0.01f, p.Wood);
            for (int i = 0; i < 6; i++)
            {
                if (i == 3) continue;
                float x = 0.2f + i * 0.085f;
                b.Rect(x - 0.006f, 0.85f, x + 0.066f, 0.992f + (i % 2) * 0.04f, Ink);
                b.Rect(x, 0.85f, x + 0.06f, 0.985f + (i % 2) * 0.04f, spines[i % spines.Length]);
            }
            b.Panel(0.16f, 0.2f, 0.36f, 0.68f, 0.07f, leather);
            b.Panel(0.2f, 0.11f, 0.72f, 0.36f, 0.05f, leather);
            b.Panel(0.6f, 0.2f, 0.76f, 0.48f, 0.05f, leather);
            b.Rect(0.94f, 0.11f, 0.96f, 0.76f, Ink);
            b.Panel(0.88f, 0.11f, 1.02f, 0.14f, 0.01f, SteelGrey);
            b.Polygon(Ink, new Vector2(0.82f, 0.74f), new Vector2(1.08f, 0.74f), new Vector2(1.02f, 0.94f), new Vector2(0.88f, 0.94f));
            b.Polygon(amber, new Vector2(0.855f, 0.765f), new Vector2(1.045f, 0.765f), new Vector2(1.0f, 0.915f), new Vector2(0.9f, 0.915f));
            for (int i = 0; i < 3; i++) b.Panel(0.8f + i * 0.015f, 0.14f + i * 0.055f, 1.08f - i * 0.03f, 0.185f + i * 0.055f, 0.01f, spines[(i + 1) % spines.Length]);

            Shelves(b, p, 1.88f, 4);
            // The table of new books, a till, and a poster of an open book over it.
            b.Panel(2.46f, 0.72f, 2.88f, 1.04f, 0.03f, p.Glass);
            b.Polygon(On(p, p.Paper), new Vector2(2.52f, 0.8f), new Vector2(2.66f, 0.84f), new Vector2(2.66f, 0.98f), new Vector2(2.52f, 0.94f));
            b.Polygon(On(p, p.Paper), new Vector2(2.68f, 0.84f), new Vector2(2.82f, 0.8f), new Vector2(2.82f, 0.94f), new Vector2(2.68f, 0.98f));
            b.Panel(2.46f, 0.11f, 2.88f, 0.4f, 0.02f, p.Wood);
            b.Panel(2.43f, 0.41f, 2.91f, 0.44f, 0.01f, p.Trim);
            for (int i = 0; i < 3; i++) b.Panel(2.48f, 0.445f + i * 0.045f, 2.66f - i * 0.02f, 0.485f + i * 0.045f, 0.01f, spines[(i + 1) % spines.Length]);
            Monitor(b, p, 2.76f, 0.48f);
        }
    }
}
