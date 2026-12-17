using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- Four food counters. Seats left of the door (x 0.1 to 1.15), the counter right of it (x 1.85 to 2.9). ----

        private static void FoodCounter(Builder b, Palette p, int style)
        {
            switch (style)
            {
                case 1: NoodleBar(b, p); break;
                case 2: CoffeeAndBakery(b, p); break;
                case 3: Grill(b, p); break;
                case 4: JuiceBar(b, p); break;
                default: b.Panel(1.92f, 0.11f, 2.88f, 0.48f, 0.02f, p.Wainscot); break;
            }
        }

        /// <summary>1: lanterns, stools at a ledge, steaming bowls on the counter.</summary>
        private static void NoodleBar(Builder b, Palette p)
        {
            Color32 lantern = p.LightsOn ? new Color32(255, 150, 70, 255) : new Color32(150, 96, 70, 255);
            foreach (float x in new[] { 0.3f, 0.66f, 1.02f })
            {
                b.Rect(x - 0.01f, 0.98f, x + 0.01f, 1.12f, Ink);
                b.Panel(x - 0.11f, 0.76f, x + 0.11f, 0.98f, 0.08f, lantern);
            }
            b.Panel(0.14f, 0.46f, 1.08f, 0.52f, 0.01f, p.Wood);
            foreach (float x in new[] { 0.34f, 0.84f }) Stool(b, p, x);

            Menu(b, p, 1.94f, 2.86f);
            Counter(b, p, p.Wood);
            foreach (float x in new[] { 2.12f, 2.58f })
            {
                b.Polygon(Ink, new Vector2(x - 0.14f, 0.64f), new Vector2(x - 0.08f, 0.52f), new Vector2(x + 0.08f, 0.52f), new Vector2(x + 0.14f, 0.64f));
                b.Polygon(p.Paper, new Vector2(x - 0.11f, 0.62f), new Vector2(x - 0.07f, 0.54f), new Vector2(x + 0.07f, 0.54f), new Vector2(x + 0.11f, 0.62f));
                if (!p.LightsOn) continue;
                b.Rect(x - 0.05f, 0.66f, x - 0.03f, 0.74f, p.Paper);
                b.Rect(x + 0.03f, 0.68f, x + 0.05f, 0.77f, p.Paper);
            }
        }

        /// <summary>2: a glass case of buns, a coffee machine, a table for two.</summary>
        private static void CoffeeAndBakery(Builder b, Palette p)
        {
            Chair(b, p, 0.16f, 1f);
            Chair(b, p, 1.08f, -1f);
            b.Rect(0.6f, 0.11f, 0.66f, 0.38f, Ink);
            b.Panel(0.4f, 0.38f, 0.86f, 0.43f, 0.02f, p.Paper);
            b.Panel(0.5f, 0.45f, 0.6f, 0.54f, 0.02f, p.Paper);
            // A big cup as the sign.
            b.Panel(0.42f, 0.72f, 0.78f, 1.0f, 0.1f, p.Paper);
            b.Panel(0.8f, 0.8f, 0.9f, 0.92f, 0.04f, p.Paper);
            b.Rect(0.48f, 0.82f, 0.72f, 0.88f, p.Wood);

            Menu(b, p, 1.94f, 2.34f);
            b.Panel(2.46f, 0.55f, 2.86f, 0.94f, 0.06f, p.Desk);
            b.Rect(2.54f, 0.82f, 2.78f, 0.87f, Ink);
            b.Rect(2.6f, 0.6f, 2.72f, 0.7f, Ink);
            Counter(b, p, p.Paper);
            b.Panel(1.94f, 0.2f, 2.84f, 0.42f, 0.03f, p.Glass);
            for (int i = 0; i < 4; i++)
            {
                Octagon(b, 2.08f + i * 0.21f, 0.27f, 0.075f, new Color32(226, 164, 90, 255));
                b.Rect(2.04f + i * 0.21f, 0.29f, 2.12f + i * 0.21f, 0.31f, p.Paper);
            }
        }

        /// <summary>3: a hood over a grill with flames, and a bench table.</summary>
        private static void Grill(Builder b, Palette p)
        {
            b.Panel(0.3f, 0.4f, 0.96f, 0.46f, 0.01f, p.Wood);
            b.Rect(0.42f, 0.11f, 0.48f, 0.4f, Ink);
            b.Rect(0.78f, 0.11f, 0.84f, 0.4f, Ink);
            b.Panel(0.14f, 0.25f, 1.1f, 0.29f, 0.01f, p.Wood);
            Menu(b, p, 0.24f, 1.04f);

            Color32 steel = new Color32(186, 196, 208, 255);
            b.Rect(2.24f, 1.0f, 2.52f, 1.29f, Ink);
            b.Rect(2.28f, 1.0f, 2.48f, 1.29f, steel);
            b.Polygon(Ink, new Vector2(1.86f, 0.76f), new Vector2(2.92f, 0.76f), new Vector2(2.62f, 1.07f), new Vector2(2.16f, 1.07f));
            b.Polygon(steel, new Vector2(1.93f, 0.8f), new Vector2(2.85f, 0.8f), new Vector2(2.6f, 1.04f), new Vector2(2.18f, 1.04f));
            Counter(b, p, p.Wainscot);
            b.Rect(2.0f, 0.51f, 2.78f, 0.56f, Ink);
            if (!p.LightsOn) return;
            for (int i = 0; i < 4; i++)
            {
                float x = 2.08f + i * 0.2f;
                b.Polygon(new Color32(255, 150, 40, 255), new Vector2(x, 0.56f), new Vector2(x + 0.13f, 0.56f), new Vector2(x + 0.06f, 0.72f));
                b.Polygon(new Color32(255, 226, 90, 255), new Vector2(x + 0.035f, 0.56f), new Vector2(x + 0.095f, 0.56f), new Vector2(x + 0.065f, 0.65f));
            }
        }

        /// <summary>4: juice tanks and greens on a pale counter, stools under a wide window.</summary>
        private static void JuiceBar(Builder b, Palette p)
        {
            Viewport(b, p, 0.2f, 1.04f, 0.62f, 1.05f);
            b.Panel(0.14f, 0.46f, 1.08f, 0.52f, 0.01f, p.Paper);
            foreach (float x in new[] { 0.34f, 0.84f }) Stool(b, p, x);

            Color32[] juice = { new Color32(255, 160, 44, 255), new Color32(120, 205, 80, 255), new Color32(236, 72, 96, 255) };
            for (int i = 0; i < 3; i++)
            {
                float x = 1.96f + i * 0.31f;
                b.Panel(x, 0.56f, x + 0.22f, 0.98f, 0.07f, p.Paper);
                b.Rect(x + 0.02f, 0.58f, x + 0.2f, 0.84f, juice[i]);
                b.Rect(x + 0.08f, 1.0f, x + 0.14f, 1.05f, Ink);
            }
            Counter(b, p, p.Desk);
            foreach (float x in new[] { 2.14f, 2.62f })
            {
                Octagon(b, x - 0.06f, 0.34f, 0.08f, p.Plant);
                Octagon(b, x + 0.07f, 0.35f, 0.07f, p.Plant);
                b.Panel(x - 0.16f, 0.18f, x + 0.16f, 0.3f, 0.06f, p.Wood);
            }
        }

        private static void Counter(Builder b, Palette p, Color32 front)
        {
            b.Panel(1.88f, 0.11f, 2.9f, 0.46f, 0.02f, front);
            b.Panel(1.86f, 0.47f, 2.92f, 0.5f, 0.01f, p.Trim);
        }

        /// <summary>A dark board with plain bars for the dishes and their prices.</summary>
        private static void Menu(Builder b, Palette p, float x0, float x1)
        {
            b.Panel(x0, 0.74f, x1, 1.05f, 0.03f, p.Glass);
            float w = x1 - x0;
            for (int i = 0; i < 3; i++)
            {
                float y = 0.79f + i * 0.085f;
                b.Rect(x0 + 0.05f, y, x0 + w * (0.5f + 0.08f * ((i * 2) % 3)), y + 0.028f, p.LightsOn ? p.Paper : p.Screen);
                b.Rect(x1 - 0.15f, y, x1 - 0.05f, y + 0.028f, p.Screen);
            }
        }

        private static void Stool(Builder b, Palette p, float x)
        {
            b.Rect(x - 0.02f, 0.11f, x + 0.02f, 0.3f, Ink);
            b.Panel(x - 0.11f, 0.3f, x + 0.11f, 0.35f, 0.02f, p.Wainscot);
        }
    }
}
