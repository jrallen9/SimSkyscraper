using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The shared kitchen (five cells), run by the tower: a cold store and a food printer left of the door, the cooking line to the right. ----

        private static void Kitchen(Builder b, Palette p, int cells, int style)
        {
            float right = cells * WorldSpace.CellSize - 0.14f;
            Color32 cold = On(p, new Color32(150, 220, 255, 255)), flame = On(p, new Color32(255, 150, 40, 255));
            // The cold store: a tall steel cabinet with a glowing window, and a menu board over a food printer.
            b.Panel(0.14f, 0.11f, 0.58f, 0.98f, 0.04f, SteelGrey);
            b.Panel(0.2f, 0.52f, 0.52f, 0.9f, 0.03f, cold);
            if (p.LightsOn) for (int i = 0; i < 3; i++) Octagon(b, 0.26f + i * 0.1f, 0.62f + (i % 2) * 0.12f, 0.035f, Packs[i + 1]);
            b.Rect(0.5f, 0.3f, 0.54f, 0.44f, Ink);
            b.Panel(0.68f, 0.11f, 1.1f, 0.46f, 0.04f, p.Desk);
            b.Rect(0.76f, 0.2f, 1.02f, 0.3f, p.Glass);
            b.Panel(0.8f, 0.46f, 0.98f, 0.62f, 0.02f, SteelGrey);
            b.Rect(0.88f, 0.4f, 0.9f, 0.46f, Ink);
            Menu(b, p, 0.64f, 1.1f);

            if (style == 2)
            {
                // A soup vat with a pipe, and a belt of covered trays being filled by a nozzle.
                b.Panel(1.98f, 0.11f, 2.74f, 0.82f, 0.12f, SteelGrey);
                b.Rect(2.06f, 0.78f, 2.66f, 0.9f, Ink);
                b.Panel(2.1f, 0.3f, 2.62f, 0.7f, 0.08f, p.Glass);
                b.Rect(2.14f, 0.34f, 2.58f, 0.56f, On(p, new Color32(244, 150, 70, 255)));
                if (p.LightsOn) for (int i = 0; i < 3; i++) Octagon(b, 2.26f + i * 0.14f, 0.45f + (i % 2) * 0.04f, 0.025f, p.Paper);
                b.Rect(2.34f, 0.9f, 2.4f, 1.1f, SteelGrey);
                b.Rect(2.74f, 0.4f, 3.1f, 0.44f, SteelGrey);
                b.Panel(3.0f, 0.11f, right, 0.3f, 0.03f, p.Wainscot);
                for (float x = 3.1f; x < right - 0.2f; x += 0.16f) Octagon(b, x, 0.2f, 0.025f, Ink);
                b.Rect(3.0f, 0.3f, right, 0.33f, p.Trim);
                float tray = 3.2f;
                for (int i = 0; i < 3 && tray + 0.5f < right; i++, tray += 0.62f)
                {
                    b.Panel(tray, 0.33f, tray + 0.44f, 0.4f, 0.01f, p.Paper);
                    b.Panel(tray + 0.06f, 0.4f, tray + 0.38f, 0.5f, 0.05f, i == 1 ? Packs[1] : Packs[0]);
                }
                b.Rect(3.4f, 0.58f, 3.44f, 0.9f, Ink);
                b.Polygon(SteelGrey, new Vector2(3.32f, 0.9f), new Vector2(3.52f, 0.9f), new Vector2(3.46f, 0.98f), new Vector2(3.38f, 0.98f));
                return;
            }
            // The line: induction hobs with pans and steam, two robot arms from a ceiling rail, a serving hatch with its warmers.
            b.Panel(1.96f, 0.11f, 3.7f, 0.44f, 0.03f, p.Desk);
            b.Rect(1.9f, 0.44f, 3.76f, 0.48f, p.Trim);
            for (int i = 0; i < 3; i++)
            {
                float x = 2.06f + i * 0.5f;
                b.Panel(x, 0.48f, x + 0.36f, 0.54f, 0.01f, Ink);
                b.Rect(x + 0.04f, 0.5f, x + 0.32f, 0.52f, flame);
                b.Panel(x + 0.04f, 0.54f, x + 0.32f, 0.66f, 0.03f, SteelGrey);
                b.Rect(x + 0.32f, 0.6f, x + 0.44f, 0.63f, Ink);
                if (p.LightsOn) { b.Rect(x + 0.1f, 0.72f, x + 0.13f, 0.84f, p.Paper); b.Rect(x + 0.2f, 0.7f, x + 0.23f, 0.88f, p.Paper); }
            }
            b.Rect(1.96f, 1.08f, 4.5f, 1.12f, SteelGrey);
            for (int i = 0; i < 2; i++)
            {
                float x = 2.4f + i * 0.9f;
                b.Rect(x - 0.01f, 0.98f, x + 0.01f, 1.08f, Ink);
                Octagon(b, x, 0.95f, 0.045f, SteelGrey);
                Strip(b, x, 0.95f, x + 0.2f, 0.74f, 0.05f, HazardOrange);
                Octagon(b, x + 0.2f, 0.74f, 0.035f, On(p, p.Screen));
            }
            b.Panel(3.9f, 0.11f, right, 0.5f, 0.03f, p.Wainscot);
            b.Panel(3.94f, 0.5f, right - 0.04f, 0.9f, 0.04f, p.Glass);
            for (int i = 0; i < 3 && 4.0f + i * 0.28f + 0.2f < right - 0.04f; i++)
            {
                float x = 4.0f + i * 0.28f;
                b.Panel(x, 0.56f, x + 0.2f, 0.66f, 0.05f, p.Paper);
                b.Rect(x + 0.04f, 0.7f, x + 0.16f, 0.72f, On(p, HazardOrange));
            }
        }
    }
}
