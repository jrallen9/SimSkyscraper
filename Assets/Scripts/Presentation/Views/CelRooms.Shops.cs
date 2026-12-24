using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The provisions shop (three cells) and the lounge (four): coral and violet, like the other commercial rooms. ----
        //      Seating or shelving left of the door (x 0.1 to 1.15), the counter right of it. ----

        private static void ProvisionsShop(Builder b, Palette p, int style)
        {
            switch (style)
            {
                case 1: Grocery(b, p); break;
                case 2: ColdStore(b, p); break;
                case 3: VendingRobot(b, p); break;
                case 4: DroneLockers(b, p); break;
                default: b.Panel(1.92f, 0.11f, 2.88f, 0.48f, 0.02f, p.Wainscot); break;
            }
        }

        private static readonly Color32[] Packs =
        {
            new Color32(255, 196, 80, 255), new Color32(110, 226, 190, 255), new Color32(255, 130, 150, 255), new Color32(150, 190, 255, 255), new Color32(236, 240, 246, 255),
        };

        /// <summary>A shelf of boxes and tins in mixed colours between x0 and x1.</summary>
        private static void GoodsShelf(Builder b, Palette p, float x0, float x1, float y, int seed)
        {
            b.Panel(x0, y, x1, y + 0.04f, 0.01f, p.Trim);
            float x = x0 + 0.04f;
            int i = seed;
            while (x + 0.1f < x1)
            {
                float w = 0.08f + (i % 3) * 0.03f, h = 0.12f + ((i * 5) % 4) * 0.025f;
                if (x + w > x1 - 0.02f) break;
                b.Panel(x, y + 0.04f, x + w, y + 0.04f + h, i % 2 == 0 ? 0.01f : 0.03f, Packs[i % Packs.Length]);
                b.Rect(x + 0.015f, y + 0.07f, x + w - 0.015f, y + 0.085f, Ink);
                x += w + 0.035f; i++;
            }
        }

        /// <summary>1: shelves of packs on both sides of a till with a scanner arch.</summary>
        private static void Grocery(Builder b, Palette p)
        {
            for (int row = 0; row < 3; row++) GoodsShelf(b, p, 0.14f, 1.1f, 0.3f + row * 0.24f, row * 3);
            b.Rect(0.12f, 0.11f, 1.12f, 0.3f, p.Wainscot);
            Display(b, p, 1.9f, 0.76f, 2.86f, 1.04f);
            GoodsShelf(b, p, 1.9f, 2.86f, 0.62f, 2);
            // The till: a counter, a screen, a scanner arch.
            b.Panel(1.88f, 0.11f, 2.9f, 0.4f, 0.02f, p.Wainscot);
            b.Panel(1.86f, 0.41f, 2.92f, 0.44f, 0.01f, p.Trim);
            b.Rect(2.14f, 0.44f, 2.2f, 0.58f, Ink); b.Rect(2.44f, 0.44f, 2.5f, 0.58f, Ink);
            b.Rect(2.14f, 0.55f, 2.5f, 0.6f, On(p, p.Screen));
            Monitor(b, p, 2.72f, 0.45f);
        }

        /// <summary>2: a chilled cabinet glowing blue with produce, wire baskets by the door.</summary>
        private static void ColdStore(Builder b, Palette p)
        {
            b.Panel(0.14f, 0.11f, 1.1f, 0.2f, 0.02f, p.Wainscot);
            for (int i = 0; i < 3; i++)
            {
                float x = 0.22f + i * 0.3f;
                b.Panel(x, 0.2f, x + 0.24f, 0.36f + i * 0.05f, 0.03f, p.Trim);
                b.Rect(x + 0.04f, 0.24f, x + 0.2f, 0.26f, Ink); b.Rect(x + 0.04f, 0.3f, x + 0.2f, 0.32f, Ink);
            }
            Color32 cold = On(p, new Color32(150, 220, 255, 255));
            b.Panel(1.86f, 0.11f, 2.92f, 1.04f, 0.04f, p.Desk);
            for (int row = 0; row < 4; row++)
            {
                float y = 0.2f + row * 0.2f;
                b.Panel(1.94f, y, 2.84f, y + 0.17f, 0.02f, cold);
                for (int i = 0; i < 5; i++) Octagon(b, 2.04f + i * 0.17f, y + 0.08f, 0.055f, row % 2 == 0 ? Packs[(i + row) % 3 + 1] : p.Plant);
            }
            b.Rect(2.38f, 0.2f, 2.4f, 0.97f, Ink);
            b.Rect(1.9f, 1.0f, 2.88f, 1.02f, On(p, p.Screen));
        }

        /// <summary>3: a robot arm picking ration packs behind glass, a stack of spare packs.</summary>
        private static void VendingRobot(Builder b, Palette p)
        {
            for (int row = 0; row < 3; row++)
                for (int i = 0; i <= 2 - row; i++)
                    b.Panel(0.18f + i * 0.3f + row * 0.15f, 0.11f + row * 0.19f, 0.44f + i * 0.3f + row * 0.15f, 0.27f + row * 0.19f, 0.02f, Packs[(i + row * 2) % Packs.Length]);
            b.Panel(1.86f, 0.11f, 2.92f, 1.04f, 0.06f, p.Desk);
            b.Panel(1.96f, 0.3f, 2.82f, 0.96f, 0.04f, p.Glass);
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 4; i++)
                    b.Panel(2.02f + i * 0.2f, 0.34f + row * 0.2f, 2.14f + i * 0.2f, 0.46f + row * 0.2f, 0.02f, Packs[(i + row) % Packs.Length]);
            // The picker: a rail, a carriage and a claw.
            b.Rect(2.0f, 0.9f, 2.78f, 0.93f, SteelGrey);
            b.Panel(2.3f, 0.82f, 2.46f, 0.92f, 0.02f, HazardOrange);
            b.Rect(2.37f, 0.62f, 2.39f, 0.82f, Ink);
            b.Polygon(Ink, new Vector2(2.3f, 0.6f), new Vector2(2.46f, 0.6f), new Vector2(2.42f, 0.52f), new Vector2(2.34f, 0.52f));
            b.Panel(2.3f, 0.11f, 2.82f, 0.28f, 0.03f, Ink);
            b.Rect(2.34f, 0.17f, 2.78f, 0.21f, On(p, p.Screen));
        }

        /// <summary>4: a wall of parcel lockers with lit numbers and a drone pad with its hologram.</summary>
        private static void DroneLockers(Builder b, Palette p)
        {
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 3; i++)
                {
                    float x = 0.16f + i * 0.32f, y = 0.16f + row * 0.28f;
                    b.Panel(x, y, x + 0.27f, y + 0.23f, 0.03f, p.Desk);
                    b.Rect(x + 0.06f, y + 0.12f, x + 0.21f, y + 0.19f, On(p, Packs[(i + row) % Packs.Length]));
                    b.Rect(x + 0.1f, y + 0.05f, x + 0.17f, y + 0.08f, Ink);
                }
            b.Panel(1.96f, 0.11f, 2.8f, 0.22f, 0.04f, p.Wainscot);
            Octagon(b, 2.38f, 0.2f, 0.2f, Ink);
            b.Panel(2.05f, 0.16f, 2.71f, 0.22f, 0.02f, On(p, p.Screen));
            // The drone: a body, four rotors, a parcel on a line.
            b.Panel(2.26f, 0.6f, 2.5f, 0.68f, 0.03f, SteelGrey);
            Octagon(b, 2.38f, 0.64f, 0.035f, On(p, p.Screen));
            b.Panel(2.1f, 0.7f, 2.34f, 0.725f, 0.01f, p.Paper); b.Panel(2.42f, 0.7f, 2.66f, 0.725f, 0.01f, p.Paper);
            b.Rect(2.37f, 0.4f, 2.39f, 0.6f, Ink);
            b.Panel(2.3f, 0.3f, 2.46f, 0.4f, 0.02f, Packs[0]);
            Display(b, p, 2.12f, 0.84f, 2.7f, 1.04f);
        }

        // ---- Lounge ----

        private static void Lounge(Builder b, Palette p, int style)
        {
            switch (style)
            {
                case 1: NeonBar(b, p); break;
                case 2: ZeroGLounge(b, p); break;
                case 3: PlayPods(b, p); break;
                case 4: MusicStage(b, p); break;
                default: b.Panel(2.0f, 0.11f, 3.8f, 0.4f, 0.02f, p.Wainscot); break;
            }
        }

        /// <summary>1: a lit rack of bottles over a long bar, stools, a ring of neon on the wall.</summary>
        private static void NeonBar(Builder b, Palette p)
        {
            Color32 neon = On(p, new Color32(120, 255, 235, 255)), pink = On(p, new Color32(255, 100, 190, 255));
            Octagon(b, 0.64f, 0.84f, 0.26f, Ink);
            Octagon(b, 0.64f, 0.84f, 0.22f, pink);
            Octagon(b, 0.64f, 0.84f, 0.16f, p.Glass);
            Octagon(b, 0.64f, 0.84f, 0.1f, neon);
            Stool(b, p, 0.34f); Stool(b, p, 0.94f);
            b.Panel(0.14f, 0.38f, 1.1f, 0.42f, 0.01f, p.Wood);
            b.Panel(2.0f, 0.6f, 3.8f, 0.64f, 0.01f, p.Trim);
            Color32[] liquid = { neon, pink, On(p, new Color32(255, 200, 80, 255)) };
            for (int i = 0; i < 9; i++)
            {
                float x = 2.1f + i * 0.19f;
                b.Panel(x, 0.64f, x + 0.1f, 0.84f + (i % 3) * 0.05f, 0.03f, liquid[i % 3]);
                b.Rect(x + 0.035f, 0.84f + (i % 3) * 0.05f, x + 0.065f, 0.93f + (i % 3) * 0.05f, Ink);
            }
            b.Panel(1.94f, 0.11f, 3.86f, 0.46f, 0.04f, p.Wainscot);
            b.Panel(1.9f, 0.47f, 3.9f, 0.51f, 0.01f, p.Trim);
            b.Rect(2.0f, 0.2f, 3.8f, 0.24f, neon);
            Stool(b, p, 2.5f); 
        }

        /// <summary>2: a long window on the planet, a curved sofa, drinks floating above a low table.</summary>
        private static void ZeroGLounge(Builder b, Palette p)
        {
            Viewport(b, p, 1.96f, 3.86f, 0.5f, 1.07f);
            b.Rect(2.57f, 0.5f, 2.6f, 1.07f, Ink); b.Rect(3.21f, 0.5f, 3.24f, 1.07f, Ink);
            b.Panel(0.14f, 0.2f, 1.08f, 0.52f, 0.14f, p.Wood);
            b.Panel(0.1f, 0.14f, 0.26f, 0.46f, 0.06f, p.Wood);
            b.Panel(0.96f, 0.14f, 1.12f, 0.46f, 0.06f, p.Wood);
            b.Panel(0.28f, 0.2f, 0.94f, 0.34f, 0.04f, p.Desk);
            Octagon(b, 0.62f, 0.86f, 0.14f, Ink);
            Octagon(b, 0.62f, 0.86f, 0.1f, p.Glow);
            // Handholds, a table on a post, cups hovering.
            b.Rect(2.3f, 0.11f, 2.36f, 0.34f, Ink);
            b.Panel(2.0f, 0.34f, 2.66f, 0.4f, 0.03f, p.Desk);
            b.Panel(3.1f, 0.14f, 3.82f, 0.4f, 0.1f, p.Wood);
            foreach (float x in new[] { 2.16f, 2.34f, 2.52f })
            {
                float y = 0.56f + ((int)(x * 10)) % 3 * 0.08f;
                b.Panel(x, y, x + 0.09f, y + 0.1f, 0.025f, p.Paper);
                b.Rect(x + 0.02f, y + 0.07f, x + 0.07f, y + 0.09f, On(p, p.Screen));
            }
        }

        /// <summary>3: two play pods with glowing visors and an arcade cabinet.</summary>
        private static void PlayPods(Builder b, Palette p)
        {
            Color32 visor = On(p, new Color32(190, 140, 255, 255));
            b.Panel(0.16f, 0.11f, 0.58f, 0.62f, 0.12f, p.Desk);
            b.Panel(0.24f, 0.36f, 0.5f, 0.52f, 0.05f, visor);
            b.Panel(0.62f, 0.11f, 1.04f, 0.62f, 0.12f, p.Desk);
            b.Panel(0.7f, 0.36f, 0.96f, 0.52f, 0.05f, visor);
            Octagon(b, 0.37f, 0.74f, 0.07f, On(p, p.Screen)); Octagon(b, 0.83f, 0.74f, 0.07f, On(p, p.Glow));
            for (int i = 0; i < 2; i++)
            {
                float x = 2.0f + i * 0.78f;
                b.Panel(x, 0.11f, x + 0.62f, 0.96f, 0.08f, new Color32(56, 44, 96, 255));
                b.Panel(x + 0.08f, 0.52f, x + 0.54f, 0.84f, 0.03f, p.Glass);
                if (p.LightsOn)
                {
                    b.Rect(x + 0.14f, 0.6f, x + 0.2f, 0.66f, p.Screen); b.Rect(x + 0.26f, 0.7f, x + 0.32f, 0.76f, new Color32(255, 100, 190, 255)); b.Rect(x + 0.38f, 0.58f, x + 0.44f, 0.64f, new Color32(255, 214, 90, 255));
                }
                b.Panel(x + 0.08f, 0.34f, x + 0.54f, 0.44f, 0.02f, p.Desk);
                Octagon(b, x + 0.2f, 0.4f, 0.03f, On(p, new Color32(255, 100, 190, 255)));
                Octagon(b, x + 0.42f, 0.4f, 0.03f, On(p, p.Screen));
            }
            b.Panel(3.58f, 0.11f, 3.84f, 0.4f, 0.04f, p.Wood); Plant(b, p, 3.72f, 0.6f);
        }

        /// <summary>4: a low stage with a hologram singer and an equaliser, a speaker stack each side.</summary>
        private static void MusicStage(Builder b, Palette p)
        {
            Color32 casing = new Color32(44, 52, 74, 255);
            b.Panel(0.14f, 0.11f, 0.5f, 0.84f, 0.03f, casing);
            Octagon(b, 0.32f, 0.3f, 0.11f, SteelGrey); Octagon(b, 0.32f, 0.62f, 0.07f, SteelGrey);
            b.Panel(1.98f, 0.11f, 3.82f, 0.28f, 0.03f, p.Wood);
            b.Panel(3.5f, 0.28f, 3.86f, 0.98f, 0.03f, casing);
            Octagon(b, 3.68f, 0.46f, 0.11f, SteelGrey); Octagon(b, 3.68f, 0.78f, 0.07f, SteelGrey);
            Beam(b, p, new Color32(255, 100, 190, 255), 2.9f, 0.28f, 0.5f, 0.3f);
            if (p.LightsOn)
            {
                Color32 hot = new Color32(255, 120, 200, 255);
                // The singer: a head and a body in light.
                Octagon(b, 2.9f, 0.9f, 0.075f, hot);
                b.Polygon(hot, new Vector2(2.78f, 0.52f), new Vector2(3.02f, 0.52f), new Vector2(3.06f, 0.78f), new Vector2(2.74f, 0.78f));
                for (int i = 0; i < 7; i++)
                {
                    float h = 0.08f + ((i * 5) % 4) * 0.07f;
                    b.Rect(2.14f + i * 0.09f, 0.3f, 2.2f + i * 0.09f, 0.3f + h, i % 2 == 0 ? p.Screen : hot);
                    b.Rect(3.36f - i * 0.09f, 0.3f, 3.42f - i * 0.09f, 0.3f + h, i % 2 == 0 ? p.Screen : hot);
                }
            }
        }
    }
}
