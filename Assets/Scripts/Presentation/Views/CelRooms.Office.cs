using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        private static void Office(Builder b, Palette p, int style, float right)
        {
            switch (style)
            {
                case 0: Bare(b, p, right); break;
                case 1: OpenDesks(b, p, right); break;
                case 2: MeetingRoom(b, p); break;
                case 3: Reception(b, p); break;
                case 4: ScreensAndServers(b, p); break;
                case 5: Filing(b, p); break;
                default: OfficeLounge(b, p); break;
            }
        }

        // ---- The six interiors. Left of the door: x 0.1 to 1.15. Right of it: x 1.9 to 3.9. ----

        private static void Bare(Builder b, Palette p, float right)
        {
            Viewport(b, p, 2.12f, right - 0.2f, 0.72f, 1.07f);
            b.Panel(0.26f, 0.7f, 0.92f, 1.02f, 0.05f, p.Glass);
        }

        /// <summary>1: a row of desks under one long viewport.</summary>
        private static void OpenDesks(Builder b, Palette p, float right)
        {
            Viewport(b, p, 2.12f, right - 0.2f, 0.72f, 1.07f);
            Display(b, p, 0.26f, 0.7f, 0.92f, 1.02f);
            Desk(b, p, 0.2f, 1f);
            Desk(b, p, 2.08f, 1f);
            Desk(b, p, 3.66f, -1f);
        }

        /// <summary>2: a long meeting table under a big whiteboard, one desk, a porthole.</summary>
        private static void MeetingRoom(Builder b, Palette p)
        {
            Octagon(b, 0.58f, 0.87f, 0.17f, p.Trim);
            Octagon(b, 0.58f, 0.87f, 0.12f, p.Glass);
            Desk(b, p, 0.2f, 1f);

            b.Panel(2.14f, 0.66f, 3.66f, 1.07f, 0.03f, p.Paper);
            b.Rect(2.26f, 0.76f, 2.38f, 0.86f, p.Wainscot);
            b.Rect(2.46f, 0.76f, 2.58f, 0.94f, p.Wainscot);
            b.Rect(2.66f, 0.76f, 2.78f, 1.0f, p.Wainscot);
            b.Rect(2.98f, 0.95f, 3.52f, 0.98f, Ink);
            b.Rect(2.98f, 0.85f, 3.4f, 0.88f, Ink);
            b.Rect(2.98f, 0.75f, 3.46f, 0.78f, Ink);

            Chair(b, p, 2.02f, 1f);
            Chair(b, p, 3.82f, -1f);
            b.Panel(2.42f, 0.24f, 2.6f, 0.56f, 0.05f, p.Wainscot);
            b.Panel(3.2f, 0.24f, 3.38f, 0.56f, 0.05f, p.Wainscot);
            b.Rect(2.5f, 0.11f, 2.58f, 0.34f, Ink);
            b.Rect(3.22f, 0.11f, 3.3f, 0.34f, Ink);
            b.Panel(2.24f, 0.34f, 3.58f, 0.43f, 0.04f, p.Wood);
        }

        /// <summary>3: waiting chairs, plants, a front desk under the firm's sign, a tall window.</summary>
        private static void Reception(Builder b, Palette p)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = 0.36f + i * 0.27f;
                b.Panel(x, 0.3f, x + 0.19f, 0.54f, 0.05f, p.Wood);
                b.Panel(x - 0.01f, 0.23f, x + 0.2f, 0.3f, 0.02f, p.Wood);
                b.Rect(x + 0.08f, 0.11f, x + 0.11f, 0.23f, Ink);
            }
            Plant(b, p, 0.19f, 0.75f);

            // The sign: a dark board with a ringed mark.
            b.Panel(2.06f, 0.68f, 3.12f, 1.06f, 0.08f, p.Glass);
            Octagon(b, 2.32f, 0.87f, 0.13f, p.Glow);
            Octagon(b, 2.32f, 0.87f, 0.06f, p.Glass);
            b.Rect(2.54f, 0.9f, 3.0f, 0.95f, p.Paper);
            b.Rect(2.54f, 0.8f, 2.86f, 0.84f, p.Glow);

            // Front desk, curved corners, with the receptionist's screen above it.
            Monitor(b, p, 2.66f, 0.55f);
            b.Panel(2.14f, 0.11f, 3.06f, 0.52f, 0.14f, p.Desk);
            b.Rect(2.2f, 0.36f, 3.0f, 0.4f, p.Wainscot);

            Viewport(b, p, 3.3f, 3.56f, 0.34f, 1.07f);
            Plant(b, p, 3.76f, 0.9f);
        }

        /// <summary>4: server racks with their lights and a wall of screens over one desk. No window.</summary>
        private static void ScreensAndServers(Builder b, Palette p)
        {
            Color32 casing = new Color32(44, 52, 74, 255);
            for (int rack = 0; rack < 3; rack++)
            {
                float x = 0.13f + rack * 0.33f;
                b.Panel(x, 0.11f, x + 0.26f, 1.02f, 0.03f, casing);
                for (int row = 0; row < 7; row++)
                {
                    float y = 0.2f + row * 0.11f;
                    b.Rect(x + 0.04f, y, x + 0.15f, y + 0.035f, p.Wainscot);
                    b.Rect(x + 0.18f, y, x + 0.215f, y + 0.035f, p.LightsOn ? ((row + rack) % 3 == 0 ? new Color32(255, 196, 80, 255) : p.Screen) : Ink);
                }
            }
            for (int column = 0; column < 3; column++)
                for (int row = 0; row < 2; row++)
                {
                    float x = 2.1f + column * 0.58f, y = 0.71f + row * 0.19f;
                    b.Panel(x, y, x + 0.48f, y + 0.13f, 0.02f, p.Screen);
                    b.Rect(x + 0.05f, y + 0.03f, x + 0.05f + 0.1f * ((column + row) % 3 + 1), y + 0.06f, p.Glass);
                }
            Desk(b, p, 2.5f, 1f);
        }

        /// <summary>5: desks among shelving and filing cabinets, two small windows.</summary>
        private static void Filing(Builder b, Palette p)
        {
            Shelves(b, p, 0.13f, 9);

            Viewport(b, p, 2.12f, 2.46f, 0.74f, 1.05f);
            Viewport(b, p, 2.68f, 3.02f, 0.74f, 1.05f);
            Desk(b, p, 2.0f, 1f);
            Plant(b, p, 2.97f, 0.55f);
            // Two filing cabinets.
            for (int i = 0; i < 2; i++)
            {
                float x = 3.18f + i * 0.34f;
                b.Panel(x, 0.11f, x + 0.28f, 0.8f, 0.02f, p.Desk);
                for (int drawer = 0; drawer < 3; drawer++)
                {
                    float y = 0.17f + drawer * 0.21f;
                    b.Rect(x + 0.03f, y + 0.17f, x + 0.25f, y + 0.19f, Ink);
                    b.Rect(x + 0.09f, y + 0.1f, x + 0.19f, y + 0.125f, Ink);
                }
            }
        }

        /// <summary>6: a sofa to wait on and a round table to meet at, before a wide panorama.</summary>
        private static void OfficeLounge(Builder b, Palette p)
        {
            Viewport(b, p, 1.96f, 3.86f, 0.5f, 1.07f);
            b.Rect(2.57f, 0.5f, 2.6f, 1.07f, Ink);
            b.Rect(3.21f, 0.5f, 3.24f, 1.07f, Ink);

            // A picture over the sofa.
            b.Panel(0.38f, 0.72f, 0.86f, 1.02f, 0.02f, p.Paper);
            b.Polygon(p.Plant, new Vector2(0.43f, 0.76f), new Vector2(0.73f, 0.76f), new Vector2(0.57f, 0.94f));
            Octagon(b, 0.75f, 0.93f, 0.05f, p.Wood);

            b.Panel(0.22f, 0.24f, 0.98f, 0.56f, 0.09f, p.Wood);
            b.Panel(0.14f, 0.16f, 0.28f, 0.44f, 0.05f, p.Wood);
            b.Panel(0.92f, 0.16f, 1.06f, 0.44f, 0.05f, p.Wood);
            b.Panel(0.3f, 0.2f, 0.9f, 0.32f, 0.03f, p.Desk);

            Chair(b, p, 2.12f, 1f);
            Chair(b, p, 3.14f, -1f);
            b.Rect(2.6f, 0.11f, 2.66f, 0.39f, Ink);
            b.Panel(2.36f, 0.39f, 2.9f, 0.45f, 0.03f, p.Desk);
            Plant(b, p, 3.56f, 1f);
        }
    }
}
