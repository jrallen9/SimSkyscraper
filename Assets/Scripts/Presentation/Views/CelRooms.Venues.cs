using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The evening venues (Formulas.md 87): restaurant, club, gym and theatre. One look each. They are wider than the
        //      shops, so each is laid out from its own width: the entrance left of the door (x 0.1 to 1.15), the room right of it. ----

        private static readonly Color32 NeonPink = new Color32(255, 100, 190, 255);
        private static readonly Color32 NeonCyan = new Color32(120, 255, 235, 255);
        private static readonly Color32 NeonGold = new Color32(255, 214, 90, 255);
        private static readonly Color32 Candle = new Color32(255, 196, 110, 255);
        private static readonly Color32 DarkCasing = new Color32(44, 52, 74, 255);

        // ---- Restaurant: a host stand, tables for two under hanging lamps along a window, the kitchen pass at the far end. ----

        private static void Restaurant(Builder b, Palette p, int style, float right)
        {
            if (style == 0) { b.Panel(right - 0.76f, 0.11f, right - 0.08f, 0.5f, 0.02f, p.Wainscot); return; }
            Color32 amber = On(p, Candle);

            Menu(b, p, 0.5f, 1.08f);
            Plant(b, p, 0.3f, 1.0f);
            b.Panel(0.62f, 0.11f, 1.0f, 0.54f, 0.03f, p.Wood);
            b.Panel(0.58f, 0.54f, 1.04f, 0.58f, 0.01f, p.Trim);
            b.Rect(0.7f, 0.58f, 0.92f, 0.62f, amber);

            // The window runs behind the tables and stops short of the pass.
            float passLeft = right - 0.76f, windowRight = passLeft - 0.2f;
            Viewport(b, p, 1.96f, windowRight, 0.6f, 1.06f);
            for (float x = 3.0f; x < windowRight - 0.4f; x += 1.05f) b.Rect(x, 0.6f, x + 0.03f, 1.06f, Ink);
            for (float x = 2.48f; x + 0.56f <= passLeft - 0.04f; x += 1.06f) DiningTable(b, p, x, amber);

            // The pass: a steel counter, a lit hatch with plates waiting under the heat lamps.
            b.Panel(passLeft + 0.04f, 0.58f, right - 0.1f, 1.02f, 0.04f, amber);
            b.Rect(passLeft + 0.04f, 0.9f, right - 0.1f, 1.02f, SteelGrey);
            b.Rect(passLeft + 0.04f, 0.88f, right - 0.1f, 0.9f, Ink);
            foreach (float x in new[] { passLeft + 0.2f, passLeft + 0.5f })
            {
                b.Rect(x - 0.012f, 0.8f, x + 0.012f, 0.88f, Ink);
                b.Panel(x - 0.06f, 0.74f, x + 0.06f, 0.8f, 0.02f, HazardOrange);
            }
            b.Panel(passLeft, 0.11f, right - 0.08f, 0.5f, 0.02f, p.Desk);
            b.Panel(passLeft - 0.03f, 0.51f, right - 0.06f, 0.55f, 0.01f, p.Trim);
            foreach (float x in new[] { passLeft + 0.12f, passLeft + 0.42f })
            {
                b.Panel(x, 0.56f, x + 0.2f, 0.585f, 0.01f, p.Paper);
                Octagon(b, x + 0.1f, 0.62f, 0.045f, x < passLeft + 0.3f ? p.Plant : HazardOrange);
            }
        }

        /// <summary>A table for two with a cloth and a candle, a chair each side and a lamp hanging over it.</summary>
        private static void DiningTable(Builder b, Palette p, float x, Color32 amber)
        {
            b.Rect(x - 0.008f, 0.86f, x + 0.008f, 1.12f, Ink);
            b.Polygon(Ink, new Vector2(x - 0.2f, 0.7f), new Vector2(x + 0.2f, 0.7f), new Vector2(x + 0.1f, 0.89f), new Vector2(x - 0.1f, 0.89f));
            b.Polygon(amber, new Vector2(x - 0.16f, 0.725f), new Vector2(x + 0.16f, 0.725f), new Vector2(x + 0.08f, 0.865f), new Vector2(x - 0.08f, 0.865f));
            Chair(b, p, x - 0.54f, 1f);
            Chair(b, p, x + 0.54f, -1f);
            b.Rect(x - 0.025f, 0.11f, x + 0.025f, 0.32f, Ink);
            b.Panel(x - 0.25f, 0.3f, x + 0.25f, 0.44f, 0.02f, p.Paper);
            b.Panel(x - 0.29f, 0.43f, x + 0.29f, 0.465f, 0.01f, p.Trim);
            b.Rect(x - 0.2f, 0.465f, x - 0.08f, 0.485f, p.Desk);
            b.Rect(x + 0.08f, 0.465f, x + 0.2f, 0.485f, p.Desk);
            b.Rect(x - 0.014f, 0.465f, x + 0.014f, 0.54f, p.Paper);
            Octagon(b, x, 0.57f, 0.028f, amber);
        }

        // ---- Club: a rope at the door, a bar, a lit dance floor under a mirror ball, the booth and its speakers on a stage. ----

        private static void Club(Builder b, Palette p, int style, float right)
        {
            if (style == 0) { b.Panel(1.94f, 0.11f, 3.46f, 0.46f, 0.02f, p.Wainscot); return; }
            Color32 pink = On(p, NeonPink), cyan = On(p, NeonCyan), gold = On(p, NeonGold);

            // The way in: three arrows of neon over a rope between two posts.
            for (int i = 0; i < 3; i++)
            {
                float x = 0.24f + i * 0.27f;
                Color32 c = i % 2 == 0 ? pink : cyan;
                b.Polygon(c, new Vector2(x, 0.72f), new Vector2(x + 0.08f, 0.72f), new Vector2(x + 0.2f, 0.87f), new Vector2(x + 0.12f, 0.87f));
                b.Polygon(c, new Vector2(x + 0.12f, 0.87f), new Vector2(x + 0.2f, 0.87f), new Vector2(x + 0.08f, 1.02f), new Vector2(x, 1.02f));
            }
            Color32 velvet = new Color32(196, 56, 96, 255);
            b.Polygon(Ink, new Vector2(0.3f, 0.41f), new Vector2(0.65f, 0.31f), new Vector2(0.65f, 0.4f), new Vector2(0.3f, 0.5f));
            b.Polygon(Ink, new Vector2(0.65f, 0.31f), new Vector2(1.0f, 0.41f), new Vector2(1.0f, 0.5f), new Vector2(0.65f, 0.4f));
            b.Polygon(velvet, new Vector2(0.3f, 0.44f), new Vector2(0.65f, 0.34f), new Vector2(0.65f, 0.375f), new Vector2(0.3f, 0.475f));
            b.Polygon(velvet, new Vector2(0.65f, 0.34f), new Vector2(1.0f, 0.44f), new Vector2(1.0f, 0.475f), new Vector2(0.65f, 0.375f));
            foreach (float x in new[] { 0.3f, 1.0f })
            {
                b.Panel(x - 0.025f, 0.11f, x + 0.025f, 0.5f, 0.01f, SteelGrey);
                Octagon(b, x, 0.53f, 0.045f, NeonGold);
                b.Panel(x - 0.09f, 0.11f, x + 0.09f, 0.14f, 0.01f, SteelGrey);
            }

            // The bar: bottles lit from behind, a counter with a strip of light, two stools.
            b.Panel(1.92f, 0.58f, 3.48f, 1.04f, 0.03f, p.Glass);
            b.Panel(1.98f, 0.64f, 3.42f, 0.67f, 0.01f, p.Trim);
            Color32[] liquid = { cyan, pink, gold };
            for (int i = 0; i < 7; i++)
            {
                float x = 2.04f + i * 0.2f, h = 0.84f + (i % 3) * 0.05f;
                b.Panel(x, 0.67f, x + 0.1f, h, 0.03f, liquid[i % 3]);
                b.Rect(x + 0.035f, h, x + 0.065f, h + 0.08f, Ink);
            }
            b.Panel(1.9f, 0.11f, 3.5f, 0.46f, 0.04f, p.Desk);
            b.Panel(1.86f, 0.47f, 3.54f, 0.51f, 0.01f, p.Wood);
            b.Rect(1.98f, 0.2f, 3.42f, 0.24f, cyan);
            Stool(b, p, 2.3f); Stool(b, p, 3.0f);

            // The dance floor: a wall of light behind it, tiles that glow, a mirror ball throwing two beams.
            float d0 = 3.72f, d1 = right - 1.72f, cx = (d0 + d1) * 0.5f;
            b.Panel(d0, 0.56f, d1, 1.04f, 0.04f, p.Glass);
            if (p.LightsOn)
            {
                int i = 0;
                for (float x = d0 + 0.1f; x + 0.08f <= d1 - 0.08f; x += 0.14f, i++)
                    b.Rect(x, 0.62f, x + 0.08f, 0.68f + ((i * 7) % 5) * 0.07f, i % 3 == 0 ? pink : i % 3 == 1 ? cyan : gold);
            }
            b.Rect(d0 - 0.02f, 0.11f, d1 + 0.02f, 0.2f, Ink);
            {
                int tiles = Mathf.Max(1, Mathf.RoundToInt((d1 - d0) / 0.3f));
                float tile = (d1 - d0) / tiles;
                for (int i = 0; i < tiles; i++)
                    b.Rect(d0 + i * tile + 0.012f, 0.122f, d0 + (i + 1) * tile - 0.012f, 0.188f, i % 3 == 0 ? cyan : i % 3 == 1 ? pink : gold);
            }
            if (p.LightsOn)
            {
                b.Polygon(new Color32(120, 80, 170, 255), new Vector2(cx - 1.0f, 0.2f), new Vector2(cx - 0.62f, 0.2f), new Vector2(cx + 0.02f, 0.86f), new Vector2(cx - 0.04f, 0.86f));
                b.Polygon(new Color32(70, 120, 170, 255), new Vector2(cx + 0.62f, 0.2f), new Vector2(cx + 1.0f, 0.2f), new Vector2(cx + 0.04f, 0.86f), new Vector2(cx - 0.02f, 0.86f));
            }
            b.Rect(cx - 0.008f, 1.02f, cx + 0.008f, 1.16f, Ink);
            Octagon(b, cx, 0.9f, 0.14f, Ink);
            Octagon(b, cx, 0.9f, 0.115f, SteelGrey);
            b.Rect(cx - 0.08f, 0.93f, cx - 0.03f, 0.98f, p.Paper); b.Rect(cx + 0.02f, 0.86f, cx + 0.07f, 0.91f, p.Paper);
            b.Rect(cx + 0.02f, 0.94f, cx + 0.06f, 0.98f, On(p, NeonCyan)); b.Rect(cx - 0.07f, 0.84f, cx - 0.03f, 0.88f, On(p, NeonPink));

            // The stage at the far end: a ring of neon, the booth with its decks, a speaker stack.
            float s0 = right - 1.56f;
            Octagon(b, s0 + 0.56f, 0.84f, 0.2f, Ink);
            Octagon(b, s0 + 0.56f, 0.84f, 0.17f, pink);
            Octagon(b, s0 + 0.56f, 0.84f, 0.12f, p.Glass);
            Octagon(b, s0 + 0.56f, 0.84f, 0.07f, gold);
            b.Panel(s0, 0.11f, right - 0.1f, 0.22f, 0.03f, p.Wood);
            b.Panel(right - 0.46f, 0.22f, right - 0.12f, 1.0f, 0.03f, DarkCasing);
            Octagon(b, right - 0.29f, 0.42f, 0.12f, SteelGrey); Octagon(b, right - 0.29f, 0.42f, 0.05f, Ink);
            Octagon(b, right - 0.29f, 0.78f, 0.08f, SteelGrey); Octagon(b, right - 0.29f, 0.78f, 0.03f, Ink);
            b.Panel(s0 + 0.16f, 0.22f, right - 0.62f, 0.56f, 0.04f, DarkCasing);
            b.Rect(s0 + 0.24f, 0.3f, right - 0.7f, 0.34f, pink);
            b.Rect(s0 + 0.24f, 0.4f, right - 0.7f, 0.44f, cyan);
            b.Panel(s0 + 0.22f, 0.57f, s0 + 0.46f, 0.6f, 0.01f, SteelGrey);
            b.Panel(right - 0.92f, 0.57f, right - 0.68f, 0.6f, 0.01f, SteelGrey);
            Monitor(b, p, (s0 + 0.16f + right - 0.62f) * 0.5f, 0.62f);
        }

        // ---- Gym: lockers by the door, a treadmill, a bench under a loaded bar, a rack of weights and a heavy bag, a mirror behind. ----

        private static void Gym(Builder b, Palette p, int style, float right)
        {
            if (style == 0) { b.Panel(0.16f, 0.11f, 1.08f, 0.9f, 0.02f, p.Wainscot); return; }
            Color32 mirror = new Color32(196, 222, 236, 255), glint = new Color32(236, 246, 250, 255), rubber = new Color32(52, 58, 70, 255);
            Color32 red = new Color32(226, 84, 76, 255);

            // Lockers, a bench in front of them.
            for (int i = 0; i < 3; i++)
            {
                float x = 0.16f + i * 0.31f;
                b.Panel(x, 0.11f, x + 0.28f, 0.98f, 0.02f, i == 1 ? p.Trim : p.Desk);
                b.Rect(x + 0.05f, 0.84f, x + 0.23f, 0.86f, Ink); b.Rect(x + 0.05f, 0.79f, x + 0.23f, 0.81f, Ink);
                b.Rect(x + 0.21f, 0.5f, x + 0.24f, 0.58f, Ink);
            }
            b.Rect(0.26f, 0.11f, 0.3f, 0.24f, Ink); b.Rect(0.92f, 0.11f, 0.96f, 0.24f, Ink);
            b.Panel(0.2f, 0.24f, 1.02f, 0.29f, 0.02f, p.Wood);

            // The mirror along the wall, two glints across it.
            float m1 = right - 1.1f;
            b.Panel(1.94f, 0.56f, m1, 1.04f, 0.03f, mirror);
            for (float x = 2.2f; x + 0.5f < m1; x += 1.1f)
            {
                b.Polygon(glint, new Vector2(x, 0.58f), new Vector2(x + 0.1f, 0.58f), new Vector2(x + 0.4f, 1.02f), new Vector2(x + 0.3f, 1.02f));
                b.Polygon(glint, new Vector2(x + 0.16f, 0.58f), new Vector2(x + 0.2f, 0.58f), new Vector2(x + 0.5f, 1.02f), new Vector2(x + 0.46f, 1.02f));
            }

            // Treadmill: a deck with a belt, an upright, a console and a rail.
            b.Panel(1.94f, 0.11f, 2.78f, 0.2f, 0.03f, rubber);
            b.Rect(2.0f, 0.2f, 2.6f, 0.225f, SteelGrey);
            b.Polygon(Ink, new Vector2(2.6f, 0.2f), new Vector2(2.68f, 0.2f), new Vector2(2.74f, 0.66f), new Vector2(2.66f, 0.66f));
            b.Polygon(Ink, new Vector2(2.3f, 0.5f), new Vector2(2.68f, 0.56f), new Vector2(2.68f, 0.6f), new Vector2(2.3f, 0.54f));
            b.Panel(2.56f, 0.64f, 2.8f, 0.76f, 0.03f, p.Desk);
            b.Rect(2.6f, 0.67f, 2.76f, 0.73f, On(p, p.Screen));

            // The bench and the bar on its stand, seen end on: two plates.
            float x0 = 2.98f;
            b.Rect(x0 + 0.08f, 0.11f, x0 + 0.12f, 0.27f, Ink); b.Rect(x0 + 0.52f, 0.11f, x0 + 0.56f, 0.27f, Ink);
            b.Panel(x0, 0.27f, x0 + 0.66f, 0.34f, 0.02f, rubber);
            b.Panel(x0 + 0.58f, 0.11f, x0 + 0.64f, 0.7f, 0.01f, SteelGrey);
            Octagon(b, x0 + 0.61f, 0.7f, 0.17f, Ink);
            Octagon(b, x0 + 0.61f, 0.7f, 0.14f, red);
            Octagon(b, x0 + 0.61f, 0.7f, 0.085f, rubber);
            Octagon(b, x0 + 0.61f, 0.7f, 0.03f, SteelGrey);
            // A ball to stretch on.
            Octagon(b, x0 + 0.84f, 0.24f, 0.13f + Line, Ink);
            Octagon(b, x0 + 0.84f, 0.24f, 0.13f, p.Trim);

            // The far end: two shelves of weights, a heavy bag hanging over them, a water tank.
            float r0 = right - 0.96f;
            for (int row = 0; row < 2; row++)
            {
                float y = 0.2f + row * 0.19f;
                b.Panel(r0, y, right - 0.34f, y + 0.03f, 0.01f, SteelGrey);
                for (int i = 0; i < 3; i++)
                {
                    float x = r0 + 0.04f + i * 0.21f;
                    b.Rect(x + 0.03f, y + 0.065f, x + 0.15f, y + 0.085f, SteelGrey);
                    b.Panel(x, y + 0.03f, x + 0.05f, y + 0.12f, 0.01f, row == 0 ? rubber : red);
                    b.Panel(x + 0.13f, y + 0.03f, x + 0.18f, y + 0.12f, 0.01f, row == 0 ? rubber : red);
                }
            }
            b.Rect(r0, 0.11f, r0 + 0.03f, 0.42f, Ink); b.Rect(right - 0.37f, 0.11f, right - 0.34f, 0.42f, Ink);
            b.Rect(r0 + 0.31f, 0.98f, r0 + 0.33f, 1.12f, Ink);
            b.Panel(r0 + 0.2f, 0.56f, r0 + 0.44f, 0.98f, 0.07f, red);
            b.Rect(r0 + 0.2f, 0.86f, r0 + 0.44f, 0.89f, Ink);
            b.Panel(right - 0.3f, 0.11f, right - 0.1f, 0.5f, 0.02f, p.Desk);
            b.Panel(right - 0.28f, 0.52f, right - 0.12f, 0.78f, 0.05f, On(p, new Color32(150, 220, 255, 255)));
            b.Rect(right - 0.22f, 0.36f, right - 0.18f, 0.4f, Ink);
        }

        // ---- Theatre: a ticket booth under a lit canopy, posters, rows of seats stepping down to a stage with its curtains drawn back. ----

        private static void Theatre(Builder b, Palette p, int style, float right)
        {
            Color32 curtain = new Color32(190, 50, 70, 255), fold = new Color32(140, 34, 54, 255), gilt = new Color32(250, 214, 120, 255);
            Color32 seat = new Color32(170, 56, 74, 255);
            float stage = right - 3.06f;
            if (style == 0) { b.Panel(stage, 0.11f, right - 0.08f, 0.3f, 0.03f, p.Wainscot); return; }

            // The ticket booth: a window over a wooden front, a canopy with a row of bulbs.
            b.Panel(0.18f, 0.11f, 1.08f, 0.5f, 0.03f, p.Wood);
            b.Panel(0.26f, 0.52f, 1.0f, 0.86f, 0.04f, p.Glass);
            b.Rect(0.5f, 0.52f, 0.76f, 0.57f, Ink);
            b.Rect(0.36f, 0.74f, 0.7f, 0.77f, On(p, p.Screen)); b.Rect(0.36f, 0.67f, 0.58f, 0.7f, On(p, p.Glow));
            b.Panel(0.14f, 0.9f, 1.12f, 1.06f, 0.03f, gilt);
            for (int i = 0; i < 6; i++) Octagon(b, 0.24f + i * 0.156f, 0.98f, 0.035f, On(p, i % 2 == 0 ? p.Paper : Candle));

            // Two posters by the door.
            b.Panel(1.94f, 0.54f, 2.26f, 1.04f, 0.02f, gilt);
            b.Rect(1.97f, 0.57f, 2.23f, 1.01f, new Color32(60, 150, 170, 255));
            Octagon(b, 2.1f, 0.84f, 0.08f, p.Paper);
            b.Rect(2.0f, 0.62f, 2.2f, 0.65f, p.Paper);
            b.Panel(2.36f, 0.54f, 2.68f, 1.04f, 0.02f, gilt);
            b.Rect(2.39f, 0.57f, 2.65f, 1.01f, new Color32(226, 132, 70, 255));
            b.Polygon(Ink, new Vector2(2.42f, 0.7f), new Vector2(2.62f, 0.7f), new Vector2(2.52f, 0.96f));
            b.Rect(2.42f, 0.62f, 2.62f, 0.65f, p.Paper);

            // The seats: each row a step lower than the one behind, all facing the stage.
            float front = stage - 0.56f;
            int rows = Mathf.Max(1, Mathf.Min(7, Mathf.FloorToInt((front - 2.8f) / 0.5f) + 1));
            for (int i = rows - 1; i >= 1; i--)
            {
                float x = front - i * 0.5f, y = 0.11f + i * 0.075f;
                b.Rect(x - 0.07f - Line, 0.11f, x + 0.43f, y + Line, Ink);
                b.Rect(x - 0.07f, 0.11f, x + 0.43f, y, p.Wainscot);
            }
            for (int i = rows - 1; i >= 0; i--)
            {
                float x = front - i * 0.5f, y = 0.11f + i * 0.075f;
                b.Panel(x, y, x + 0.1f, y + 0.36f, 0.04f, seat);
                b.Panel(x, y + 0.06f, x + 0.28f, y + 0.15f, 0.03f, seat);
                b.Rect(x + 0.1f, y + 0.19f, x + 0.26f, y + 0.215f, gilt);
            }
            // An aisle light on each step.
            for (int i = 1; i < rows; i++)
                b.Rect(front - i * 0.5f + 0.34f, 0.11f + i * 0.075f - 0.045f, front - i * 0.5f + 0.4f, 0.11f + i * 0.075f - 0.02f, On(p, Candle));

            // The stage: boards, a backdrop of a night sky with two players in light, curtains tied back under a pelmet.
            b.Panel(stage + 0.2f, 0.3f, right - 0.16f, 1.02f, 0.03f, p.Glass);
            if (p.LightsOn)
            {
                float mid = (stage + right) * 0.5f;
                Octagon(b, right - 0.9f, 0.84f, 0.1f, p.Paper);
                foreach (var star in new[] { new Vector2(0.7f, 0.9f), new Vector2(1.1f, 0.74f), new Vector2(1.5f, 0.92f), new Vector2(1.84f, 0.66f) })
                    b.Rect(stage + star.x, star.y, stage + star.x + 0.025f, star.y + 0.025f, p.Trim);
                b.Polygon(new Color32(52, 74, 130, 255), new Vector2(stage + 0.3f, 0.3f), new Vector2(right - 0.3f, 0.3f), new Vector2(right - 0.9f, 0.5f), new Vector2(mid, 0.47f), new Vector2(stage + 0.9f, 0.52f));
                Beam(b, p, NeonGold, mid - 0.3f, 0.3f, 0.5f, 0.3f);
                Beam(b, p, NeonCyan, mid + 0.36f, 0.3f, 0.5f, 0.3f);
                Player(b, mid - 0.3f, NeonGold);
                Player(b, mid + 0.36f, NeonCyan);
            }
            b.Panel(stage, 0.11f, right - 0.08f, 0.3f, 0.03f, p.Wood);
            for (float x = stage + 0.16f; x < right - 0.2f; x += 0.3f) Octagon(b, x, 0.33f, 0.03f, On(p, Candle));
            // Left curtain, right curtain, each gathered at a tie; then the pelmet with its fringe.
            b.Polygon(Ink, new Vector2(stage + 0.02f, 0.3f), new Vector2(stage + 0.38f, 0.3f), new Vector2(stage + 0.3f, 0.6f), new Vector2(stage + 0.68f, 1.06f), new Vector2(stage + 0.02f, 1.06f));
            b.Polygon(curtain, new Vector2(stage + 0.05f, 0.3f), new Vector2(stage + 0.34f, 0.3f), new Vector2(stage + 0.29f, 0.6f), new Vector2(stage + 0.6f, 1.04f), new Vector2(stage + 0.05f, 1.04f));
            b.Rect(stage + 0.12f, 0.32f, stage + 0.15f, 1.0f, fold); b.Rect(stage + 0.21f, 0.32f, stage + 0.24f, 0.74f, fold);
            b.Rect(stage + 0.05f, 0.58f, stage + 0.29f, 0.62f, gilt);
            float r = right - 0.1f;
            b.Polygon(Ink, new Vector2(r, 0.3f), new Vector2(r, 1.06f), new Vector2(r - 0.66f, 1.06f), new Vector2(r - 0.28f, 0.6f), new Vector2(r - 0.38f, 0.3f));
            b.Polygon(curtain, new Vector2(r - 0.03f, 0.3f), new Vector2(r - 0.03f, 1.04f), new Vector2(r - 0.58f, 1.04f), new Vector2(r - 0.27f, 0.6f), new Vector2(r - 0.34f, 0.3f));
            b.Rect(r - 0.13f, 0.32f, r - 0.1f, 1.0f, fold); b.Rect(r - 0.22f, 0.32f, r - 0.19f, 0.74f, fold);
            b.Rect(r - 0.27f, 0.58f, r - 0.03f, 0.62f, gilt);
            b.Panel(stage - 0.02f, 0.96f, right - 0.08f, 1.1f, 0.03f, curtain);
            b.Rect(stage - 0.02f, 0.96f, right - 0.08f, 0.99f, gilt);
        }

        /// <summary>A player on the stage, made of light: a head, a body and a raised arm.</summary>
        private static void Player(Builder b, float x, Color32 colour)
        {
            b.Polygon(colour, new Vector2(x - 0.07f, 0.34f), new Vector2(x + 0.07f, 0.34f), new Vector2(x + 0.09f, 0.62f), new Vector2(x - 0.09f, 0.62f));
            Octagon(b, x, 0.7f, 0.055f, colour);
            b.Polygon(colour, new Vector2(x + 0.07f, 0.54f), new Vector2(x + 0.2f, 0.7f), new Vector2(x + 0.17f, 0.73f), new Vector2(x + 0.05f, 0.6f));
        }
    }
}
