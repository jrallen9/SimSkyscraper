using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The parking garage (ten cells, an entrance the tower runs): a ticket booth with a barrier arm by the door, then bays of parked hover cars under striped pillars. ----

        private static readonly Color32 CarBlue = new Color32(84, 140, 214, 255);
        private static readonly Color32 CarRed = new Color32(214, 96, 92, 255);
        private static readonly Color32 CarYellow = new Color32(236, 196, 84, 255);

        /// <summary>A small hover car seen from the side: body, canopy and a glow underneath.</summary>
        private static void HoverCar(Builder b, Palette p, float x, float width, Color32 body)
        {
            b.Panel(x, 0.2f, x + width, 0.4f, 0.05f, body);
            b.Panel(x + width * 0.25f, 0.4f, x + width * 0.75f, 0.54f, 0.04f, p.Glass);
            b.Rect(x + width * 0.1f, 0.15f, x + width * 0.9f, 0.18f, On(p, new Color32(130, 220, 255, 255)));
        }

        private static void ParkingGarage(Builder b, Palette p, int cells, int style)
        {
            float right = cells * WorldSpace.CellSize;
            // The booth by the door: a desk, a screen and a barrier arm striped like hazard tape.
            b.Panel(0.14f, 0.11f, 1.08f, 0.5f, 0.03f, p.Desk);
            b.Rect(0.2f, 0.5f, 1.02f, 0.53f, p.Trim);
            Monitor(b, p, 0.4f, 0.53f);
            Display(b, p, 0.2f, 0.8f, 0.9f, 1.04f);
            b.Panel(1.86f, 0.11f, 1.94f, 0.62f, 0.01f, SteelGrey);
            Hazard(b, 1.94f, 0.58f, style == 2 ? 2.4f : 3.0f, 0.64f);

            // The bays: a painted line between each pair of cars and a pillar striped at the foot.
            float x = 2.2f;
            Color32[] bodies = { CarBlue, CarRed, CarYellow };
            int n = 0;
            while (x + 1.0f < right - 0.2f)
            {
                b.Rect(x - 0.05f, 0.11f, x - 0.03f, 0.14f, p.Trim);
                if (style != 2 || n % 2 == 0) HoverCar(b, p, x + 0.08f, 0.84f, bodies[n % bodies.Length]);
                x += 1.1f; n++;
            }
            b.Panel(right - 0.3f, 0.11f, right - 0.18f, 1.04f, 0.01f, SteelGrey);
            Hazard(b, right - 0.3f, 0.11f, right - 0.18f, 0.2f);
        }
    }
}
