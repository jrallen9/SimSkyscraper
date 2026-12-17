using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- Six small homes. Left of the door: x 0.1 to 1.15. Right of it: x 1.85 to 2.9. ----

        private static void Apartment(Builder b, Palette p, int style)
        {
            switch (style)
            {
                case 1: Living(b, p); break;
                case 2: Bedroom(b, p); break;
                case 3: Kitchen(b, p); break;
                case 4: Study(b, p); break;
                case 5: Reading(b, p); break;
                case 6: Bunks(b, p); break;
                default: Viewport(b, p, 2.02f, 2.74f, 0.72f, 1.05f); break;
            }
        }

        /// <summary>1: a sofa facing a big wall screen.</summary>
        private static void Living(Builder b, Palette p)
        {
            b.Panel(0.22f, 0.24f, 0.98f, 0.6f, 0.09f, p.Wood);
            b.Panel(0.14f, 0.16f, 0.28f, 0.46f, 0.05f, p.Wood);
            b.Panel(0.92f, 0.16f, 1.06f, 0.46f, 0.05f, p.Wood);
            b.Panel(0.3f, 0.2f, 0.9f, 0.34f, 0.03f, p.Desk);
            Viewport(b, p, 0.34f, 0.86f, 0.74f, 1.04f);

            b.Panel(1.92f, 0.5f, 2.86f, 1.04f, 0.03f, p.Glass);
            if (p.LightsOn)
            {
                b.Rect(1.96f, 0.54f, 2.82f, 1.0f, p.Screen);
                b.Polygon(p.Plant, new Vector2(1.96f, 0.54f), new Vector2(2.5f, 0.54f), new Vector2(2.2f, 0.8f));
                Octagon(b, 2.62f, 0.86f, 0.07f, p.Paper);
            }
            b.Panel(2.0f, 0.13f, 2.78f, 0.3f, 0.03f, p.Desk);
            b.Rect(2.38f, 0.14f, 2.4f, 0.29f, Ink);
        }

        /// <summary>2: a wardrobe and a bed under a round port.</summary>
        private static void Bedroom(Builder b, Palette p)
        {
            b.Panel(0.16f, 0.11f, 1.02f, 1.02f, 0.02f, p.Wood);
            b.Rect(0.57f, 0.11f, 0.61f, 1.02f, Ink);
            b.Rect(0.49f, 0.5f, 0.53f, 0.66f, Ink);
            b.Rect(0.65f, 0.5f, 0.69f, 0.66f, Ink);

            b.Panel(2.8f, 0.11f, 2.9f, 0.66f, 0.03f, p.Wood);
            b.Panel(1.9f, 0.18f, 2.8f, 0.34f, 0.04f, p.Paper);
            b.Panel(2.5f, 0.34f, 2.76f, 0.45f, 0.05f, p.Paper);
            b.Panel(1.9f, 0.18f, 2.46f, 0.42f, 0.05f, p.Glow);
            b.Rect(1.92f, 0.11f, 1.98f, 0.18f, Ink);
            b.Rect(2.72f, 0.11f, 2.78f, 0.18f, Ink);
            Octagon(b, 2.34f, 0.82f, 0.2f, p.Trim);
            Octagon(b, 2.34f, 0.82f, 0.15f, p.Glass);
            b.Polygon(p.Glow, new Vector2(2.23f, 0.76f), new Vector2(2.41f, 0.73f), new Vector2(2.37f, 0.8f), new Vector2(2.25f, 0.85f));
        }

        /// <summary>3: a table for two, and a kitchen counter under cupboards.</summary>
        private static void Kitchen(Builder b, Palette p)
        {
            Chair(b, p, 0.16f, 1f);
            Chair(b, p, 1.08f, -1f);
            b.Rect(0.6f, 0.11f, 0.66f, 0.38f, Ink);
            b.Panel(0.38f, 0.38f, 0.88f, 0.44f, 0.02f, p.Wood);
            Octagon(b, 0.62f, 0.9f, 0.11f, p.Paper);
            b.Rect(0.61f, 0.9f, 0.63f, 0.97f, Ink);
            b.Rect(0.62f, 0.89f, 0.68f, 0.91f, Ink);

            for (int i = 0; i < 3; i++)
            {
                float x = 1.9f + i * 0.33f;
                b.Panel(x, 0.76f, x + 0.29f, 1.04f, 0.02f, p.Paper);
                b.Rect(x + 0.12f, 0.79f, x + 0.17f, 0.82f, Ink);
                b.Panel(x, 0.11f, x + 0.29f, 0.46f, 0.02f, p.Paper);
                b.Rect(x + 0.1f, 0.38f, x + 0.19f, 0.4f, Ink);
            }
            b.Panel(1.88f, 0.47f, 2.9f, 0.52f, 0.01f, p.Wood);
            b.Panel(2.0f, 0.55f, 2.22f, 0.66f, 0.04f, p.Desk);
            b.Rect(2.5f, 0.54f, 2.78f, 0.57f, Ink);
        }

        /// <summary>4: a wall of books and a desk by a pinboard.</summary>
        private static void Study(Builder b, Palette p)
        {
            Shelves(b, p, 0.13f, 9);
            b.Panel(1.98f, 0.74f, 2.8f, 1.04f, 0.02f, p.Wood);
            b.Rect(2.06f, 0.82f, 2.24f, 0.98f, p.Paper);
            b.Rect(2.32f, 0.86f, 2.46f, 1.0f, p.Glow);
            b.Rect(2.54f, 0.8f, 2.72f, 0.94f, p.Paper);
            Desk(b, p, 1.94f, 1f);
            b.Rect(2.82f, 0.11f, 2.86f, 0.62f, Ink);
            b.Polygon(p.Lamp, new Vector2(2.74f, 0.58f), new Vector2(2.94f, 0.58f), new Vector2(2.89f, 0.7f), new Vector2(2.79f, 0.7f));
        }

        /// <summary>5: a room of plants with a reading chair by a lamp and a tall window.</summary>
        private static void Reading(Builder b, Palette p)
        {
            Viewport(b, p, 0.2f, 1.04f, 0.46f, 1.05f);
            Plant(b, p, 0.26f, 1f);
            Plant(b, p, 0.62f, 0.65f);
            Plant(b, p, 0.96f, 0.85f);

            b.Panel(2.1f, 0.3f, 2.34f, 0.72f, 0.1f, p.Wood);
            b.Panel(2.1f, 0.17f, 2.6f, 0.36f, 0.05f, p.Wood);
            b.Panel(2.5f, 0.17f, 2.62f, 0.47f, 0.03f, p.Wood);
            b.Rect(2.4f, 0.37f, 2.5f, 0.44f, p.Paper);
            b.Rect(2.8f, 0.11f, 2.83f, 0.9f, Ink);
            b.Polygon(Ink, new Vector2(2.62f, 0.84f), new Vector2(2.94f, 0.84f), new Vector2(2.87f, 1.02f), new Vector2(2.69f, 1.02f));
            b.Polygon(p.Lamp, new Vector2(2.66f, 0.87f), new Vector2(2.9f, 0.87f), new Vector2(2.85f, 0.99f), new Vector2(2.71f, 0.99f));
        }

        /// <summary>6: bunk beds and a wall of lockers, for a shared household.</summary>
        private static void Bunks(Builder b, Palette p)
        {
            foreach (float y in new[] { 0.22f, 0.68f })
            {
                b.Panel(0.16f, y, 1.0f, y + 0.1f, 0.02f, p.Paper);
                b.Panel(0.18f, y + 0.1f, 0.42f, y + 0.19f, 0.04f, p.Paper);
                b.Panel(0.46f, y + 0.06f, 0.98f, y + 0.17f, 0.04f, y > 0.5f ? p.Glow : p.Wood);
            }
            b.Rect(0.12f, 0.11f, 0.17f, 0.98f, Ink);
            b.Rect(1.0f, 0.11f, 1.05f, 0.98f, Ink);
            for (float y = 0.3f; y < 0.7f; y += 0.13f) b.Rect(1.04f, y, 1.15f, y + 0.025f, Ink);

            for (int column = 0; column < 3; column++)
                for (int row = 0; row < 3; row++)
                {
                    float x = 1.9f + column * 0.34f, y = 0.13f + row * 0.31f;
                    b.Panel(x, y, x + 0.29f, y + 0.26f, 0.03f, (column + row) % 3 == 0 ? p.Wood : p.Desk);
                    b.Rect(x + 0.1f, y + 0.18f, x + 0.19f, y + 0.2f, Ink);
                }
        }
    }
}
