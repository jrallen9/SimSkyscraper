using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The pharmacy (three cells, a shop a tenant runs) and the sanitation room (four cells, run by the tower). ----

        private static readonly Color32 CrossGreen = new Color32(90, 220, 150, 255);

        /// <summary>A medical cross, drawn as two bars.</summary>
        private static void Cross(Builder b, float x, float y, float r, Color32 colour)
        {
            b.Panel(x - r, y - r * 0.32f, x + r, y + r * 0.32f, r * 0.1f, colour);
            b.Panel(x - r * 0.32f, y - r, x + r * 0.32f, y + r, r * 0.1f, colour);
        }

        private static void Pharmacy(Builder b, Palette p, int style)
        {
            switch (style)
            {
                case 1: PillWall(b, p); break;
                case 2: DispenserRobot(b, p); break;
                case 3: HealthKiosk(b, p); break;
                case 4: MedDroneLockers(b, p); break;
                default: b.Panel(1.92f, 0.11f, 2.88f, 0.48f, 0.02f, p.Wainscot); break;
            }
        }

        /// <summary>1: a wall of small drawers under a lit green cross, a serving counter.</summary>
        private static void PillWall(Builder b, Palette p)
        {
            Cross(b, 0.62f, 0.88f, 0.17f, On(p, CrossGreen));
            for (int i = 0; i < 3; i++) b.Panel(0.14f + i * 0.33f, 0.2f, 0.4f + i * 0.33f, 0.58f, 0.03f, p.Trim);
            for (int i = 0; i < 3; i++) for (int row = 0; row < 3; row++)
                    b.Rect(0.2f + i * 0.33f, 0.26f + row * 0.11f, 0.34f + i * 0.33f, 0.3f + row * 0.11f, (i + row) % 2 == 0 ? Packs[row % Packs.Length] : Ink);
            for (int row = 0; row < 3; row++)
            {
                float y = 0.5f + row * 0.18f;
                b.Rect(1.9f, y, 2.86f, y + 0.03f, p.Trim);
                for (int i = 0; i < 6; i++) b.Panel(1.96f + i * 0.15f, y + 0.03f, 2.04f + i * 0.15f, y + 0.12f + (i % 2) * 0.03f, 0.02f, i % 3 == 0 ? p.Paper : Packs[(i + row) % Packs.Length]);
            }
            b.Panel(1.88f, 0.11f, 2.9f, 0.42f, 0.02f, p.Wainscot);
            b.Panel(1.86f, 0.43f, 2.92f, 0.46f, 0.01f, p.Trim);
            Monitor(b, p, 2.64f, 0.47f);
        }

        /// <summary>2: a glass cabinet where a robot picks boxes from the shelves and drops them down a tube.</summary>
        private static void DispenserRobot(Builder b, Palette p)
        {
            b.Panel(0.16f, 0.5f, 1.08f, 1.04f, 0.04f, p.Glass);
            if (p.LightsOn) { Cross(b, 0.62f, 0.78f, 0.18f, CrossGreen); }
            b.Panel(0.2f, 0.11f, 1.04f, 0.36f, 0.03f, p.Desk);
            b.Rect(0.28f, 0.2f, 0.96f, 0.23f, On(p, p.Screen));
            b.Panel(1.86f, 0.11f, 2.92f, 1.04f, 0.05f, p.Desk);
            b.Panel(1.96f, 0.3f, 2.82f, 0.98f, 0.04f, p.Glass);
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 4; i++) b.Panel(2.02f + i * 0.2f, 0.74f - row * 0.18f + 0.0f, 2.14f + i * 0.2f, 0.84f - row * 0.18f, 0.02f, i % 2 == 0 ? p.Paper : Packs[(i + row) % Packs.Length]);
            b.Rect(2.0f, 0.93f, 2.78f, 0.95f, SteelGrey);
            b.Panel(2.4f, 0.86f, 2.52f, 0.94f, 0.02f, HazardOrange);
            b.Rect(2.455f, 0.5f, 2.465f, 0.86f, Ink);
            Octagon(b, 2.46f, 0.46f, 0.045f, SteelGrey);
            b.Panel(2.4f, 0.11f, 2.8f, 0.28f, 0.03f, Ink);
            b.Rect(2.44f, 0.18f, 2.76f, 0.22f, On(p, CrossGreen));
        }

        /// <summary>3: a body-scan pod with a lit ring and a consulting screen.</summary>
        private static void HealthKiosk(Builder b, Palette p)
        {
            Chair(b, p, 0.2f, 1f);
            b.Panel(0.5f, 0.11f, 1.1f, 0.4f, 0.03f, p.Desk);
            Display(b, p, 0.2f, 0.7f, 1.06f, 1.04f);
            Cross(b, 0.84f, 0.92f, 0.07f, On(p, CrossGreen));
            b.Panel(1.9f, 0.11f, 2.86f, 1.0f, 0.1f, p.Desk);
            b.Panel(2.0f, 0.2f, 2.76f, 0.9f, 0.08f, p.Glass);
            Octagon(b, 2.38f, 0.56f, 0.26f, Ink);
            Octagon(b, 2.38f, 0.56f, 0.22f, On(p, CrossGreen));
            Octagon(b, 2.38f, 0.56f, 0.14f, p.Glass);
            if (p.LightsOn)
            {
                // A body in outline: head and shoulders.
                Octagon(b, 2.38f, 0.64f, 0.05f, p.Screen);
                b.Polygon(p.Screen, new Vector2(2.3f, 0.45f), new Vector2(2.46f, 0.45f), new Vector2(2.5f, 0.58f), new Vector2(2.26f, 0.58f));
            }
        }

        /// <summary>4: parcel lockers with a green light and a courier drone on its pad.</summary>
        private static void MedDroneLockers(Builder b, Palette p)
        {
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 3; i++)
                {
                    float x = 0.16f + i * 0.32f, y = 0.16f + row * 0.28f;
                    b.Panel(x, y, x + 0.27f, y + 0.23f, 0.03f, p.Trim);
                    Cross(b, x + 0.135f, y + 0.115f, 0.06f, On(p, (i + row) % 2 == 0 ? CrossGreen : Packs[2]));
                }
            b.Panel(1.96f, 0.11f, 2.8f, 0.2f, 0.03f, p.Wainscot);
            b.Panel(2.22f, 0.5f, 2.54f, 0.58f, 0.03f, SteelGrey);
            Cross(b, 2.38f, 0.54f, 0.03f, On(p, CrossGreen));
            b.Panel(2.04f, 0.6f, 2.28f, 0.625f, 0.01f, p.Paper); b.Panel(2.48f, 0.6f, 2.72f, 0.625f, 0.01f, p.Paper);
            b.Rect(2.37f, 0.3f, 2.39f, 0.5f, Ink);
            b.Panel(2.3f, 0.2f, 2.46f, 0.3f, 0.02f, p.Paper);
            Display(b, p, 2.12f, 0.8f, 2.7f, 1.0f);
        }

        // ---- Sanitation ----

        private static readonly Color32 BinGreen = new Color32(96, 190, 110, 255), BinBlue = new Color32(96, 150, 220, 255), BinYellow = new Color32(240, 200, 80, 255), BinGrey = new Color32(150, 160, 170, 255);

        private static void Sanitation(Builder b, Palette p, int cells, int style)
        {
            float right = cells * WorldSpace.CellSize - 0.14f;
            // Left of the door: a drop chute with a lit hatch over a wheeled bin and a notice board.
            b.Panel(0.2f, 0.62f, 0.7f, 1.04f, 0.04f, SteelGrey);
            b.Panel(0.3f, 0.7f, 0.6f, 0.9f, 0.03f, p.Glass);
            Octagon(b, 0.45f, 0.8f, 0.05f, On(p, CrossGreen));
            b.Panel(0.24f, 0.11f, 0.62f, 0.46f, 0.05f, BinGrey);
            b.Rect(0.22f, 0.44f, 0.64f, 0.5f, Ink);
            Octagon(b, 0.3f, 0.12f, 0.04f, Ink); Octagon(b, 0.56f, 0.12f, 0.04f, Ink);
            Display(b, p, 0.78f, 0.7f, 1.12f, 1.0f);

            if (style == 2)
            {
                // Plasma converter: a sealed chamber with a bright core, feed hopper above, ash drawer below.
                b.Panel(2.0f, 0.11f, 3.1f, 0.96f, 0.08f, p.Desk);
                b.Panel(2.16f, 0.3f, 2.94f, 0.82f, 0.1f, Ink);
                Octagon(b, 2.55f, 0.56f, 0.2f, On(p, new Color32(255, 150, 60, 255)));
                Octagon(b, 2.55f, 0.56f, 0.12f, p.LightsOn ? PlasmaHot : p.Glass);
                b.Polygon(SteelGrey, new Vector2(2.3f, 1.06f), new Vector2(2.8f, 1.06f), new Vector2(2.68f, 0.96f), new Vector2(2.42f, 0.96f));
                b.Panel(2.3f, 0.16f, 2.8f, 0.24f, 0.02f, p.Wainscot);
                // A recycling arm and a bale on the right.
                b.Panel(3.3f, 0.11f, right, 0.22f, 0.03f, p.Wainscot);
                b.Rect(3.46f, 0.22f, 3.5f, 0.66f, Ink);
                Strip(b, 3.48f, 0.66f, 3.78f, 0.52f, 0.05f, HazardOrange);
                b.Panel(3.66f, 0.22f, 3.9f, 0.42f, 0.02f, BinGrey);
                b.Rect(3.66f, 0.3f, 3.9f, 0.32f, Ink);
                return;
            }
            // Sorting bins in four colours under their chutes, and a compactor press with a lit ram.
            Color32[] bins = { BinGreen, BinBlue, BinYellow, BinGrey };
            for (int i = 0; i < 4; i++)
            {
                float x = 1.96f + i * 0.34f;
                b.Panel(x, 0.11f, x + 0.28f, 0.5f, 0.04f, bins[i]);
                b.Rect(x - 0.01f, 0.48f, x + 0.29f, 0.54f, Ink);
                Octagon(b, x + 0.14f, 0.3f, 0.06f, p.Paper);
                b.Rect(x + 0.12f, 0.66f, x + 0.16f, 0.9f, SteelGrey);
                b.Polygon(SteelGrey, new Vector2(x + 0.04f, 0.9f), new Vector2(x + 0.24f, 0.9f), new Vector2(x + 0.18f, 0.98f), new Vector2(x + 0.1f, 0.98f));
            }
            float px = 3.4f;
            b.Panel(px, 0.11f, right, 0.78f, 0.05f, p.Desk);
            b.Rect(px + 0.1f, 0.62f, right - 0.1f, 0.7f, HazardOrange);
            b.Panel(px + 0.1f, 0.16f, right - 0.1f, 0.34f, 0.02f, Ink);
            b.Panel(px + 0.14f, 0.38f, right - 0.14f, 0.58f, 0.03f, BinGrey);
            b.Rect(px + 0.1f, 0.72f, px + 0.14f, 0.96f, Ink);
            b.Panel(px + 0.04f, 0.92f, right - 0.04f, 1.0f, 0.02f, SteelGrey);
        }
    }
}
