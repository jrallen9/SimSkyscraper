using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        /// <summary>
        /// The ground-floor lobby, any width from two cells up. An entrance door at each outer end (one at
        /// the left end of a very narrow lobby), then three-cell modules of a bench, a planter and a notice
        /// panel repeating along a band of windows, and a reception desk in the middle once it is wide
        /// enough. Kept pale and low in contrast, because shafts, stairs and queues stand in front of it.
        /// </summary>
        private static void Lobby(Builder b, Palette p, bool lit, int cells, float top)
        {
            float width = cells * WorldSpace.CellSize;
            bool twoDoors = cells >= 4;
            float start = 1.15f, end = twoDoors ? width - 1.15f : width - 0.2f;
            Color32 sky = lit ? new Color32(152, 210, 234, 255) : p.Glass;
            Color32 seat = new Color32(96, 128, 176, 255);

            EntranceDoor(b, p, sky, 0.1f);
            if (twoDoors) EntranceDoor(b, p, sky, width - 1.0f);
            if (end - start < 0.5f) return;

            // Reception desks: one in the middle of a lobby of moderate width, two at the quarter points of a wide one (a shaft often stands in the middle).
            float span = end - start;
            float desk1 = span >= 12f ? start + span * 0.25f : (start + end) * 0.5f;
            float desk2 = span >= 12f ? start + span * 0.75f : -10f;
            bool desk = span >= 6f;
            Rangef clear1 = desk ? new Rangef(desk1 - 1.4f, desk1 + 1.4f) : new Rangef(-1f, -1f);
            Rangef clear2 = desk2 > 0f ? new Rangef(desk2 - 1.4f, desk2 + 1.4f) : new Rangef(-1f, -1f);

            // A band of windows with a mullion between each.
            for (float x = start + 0.1f; x + 1.45f <= end - 0.05f; x += 1.65f)
            {
                if ((clear1.Overlaps(x, x + 1.45f) || clear2.Overlaps(x, x + 1.45f))) continue;
                b.Panel(x, 0.56f, x + 1.45f, 1.02f, 0.08f, sky);
                if (lit) b.Polygon(new Color32(214, 238, 248, 255), new Vector2(x + 0.12f, 0.6f), new Vector2(x + 0.34f, 0.6f), new Vector2(x + 0.62f, 0.98f), new Vector2(x + 0.4f, 0.98f));
                else
                    foreach (var star in new[] { new Vector2(0.2f, 0.7f), new Vector2(0.5f, 0.36f), new Vector2(0.72f, 0.78f), new Vector2(0.9f, 0.42f) })
                        b.Rect(x + 1.45f * star.x, 0.56f + 0.46f * star.y, x + 1.45f * star.x + 0.025f, 0.56f + 0.46f * star.y + 0.025f, p.Trim);
            }

            // Modules along the floor.
            for (float x = start; x + 1.15f <= end; x += 3f)
            {
                if (!(clear1.Overlaps(x + 0.25f, x + 1.15f) || clear2.Overlaps(x + 0.25f, x + 1.15f))) Bench(b, p, seat, x + 0.25f);
                if (x + 1.85f <= end && !(clear1.Overlaps(x + 1.4f, x + 1.9f) || clear2.Overlaps(x + 1.4f, x + 1.9f))) Plant(b, p, x + 1.65f, 1.25f);
                if (x + 2.7f <= end && !(clear1.Overlaps(x + 2.1f, x + 2.7f) || clear2.Overlaps(x + 2.1f, x + 2.7f)))
                {
                    b.Panel(x + 2.1f, 0.5f, x + 2.7f, 0.95f, 0.05f, p.Paper);
                    b.Rect(x + 2.18f, 0.84f, x + 2.54f, 0.87f, p.Glow);
                    b.Rect(x + 2.18f, 0.76f, x + 2.62f, 0.79f, p.Wainscot);
                    b.Rect(x + 2.18f, 0.68f, x + 2.46f, 0.71f, p.Wainscot);
                }
            }

            if (desk) ReceptionDesk(b, p, desk1);
            if (desk2 > 0f) ReceptionDesk(b, p, desk2);
        }

        private struct Rangef
        {
            public float From, To;
            public Rangef(float from, float to) { From = from; To = to; }
            public bool Overlaps(float a, float c) { return To > From && a < To && c > From; }
        }

        private static void EntranceDoor(Builder b, Palette p, Color32 glass, float x)
        {
            b.Panel(x - 0.05f, 1.02f, x + 0.95f, 1.07f, 0.02f, p.Wainscot);
            b.Panel(x, 0f, x + 0.9f, 1.0f, 0.09f, p.Trim);
            b.Panel(x + 0.07f, 0.03f, x + 0.43f, 0.94f, 0.05f, glass);
            b.Panel(x + 0.47f, 0.03f, x + 0.83f, 0.94f, 0.05f, glass);
            b.Rect(x + 0.39f, 0.4f, x + 0.41f, 0.64f, Ink);
            b.Rect(x + 0.49f, 0.4f, x + 0.51f, 0.64f, Ink);
        }

        private static void Bench(Builder b, Palette p, Color32 seat, float x)
        {
            b.Rect(x + 0.08f, 0.11f, x + 0.12f, 0.2f, Ink);
            b.Rect(x + 0.78f, 0.11f, x + 0.82f, 0.2f, Ink);
            b.Panel(x, 0.2f, x + 0.9f, 0.3f, 0.03f, seat);
            b.Panel(x + 0.04f, 0.31f, x + 0.86f, 0.52f, 0.05f, seat);
        }

        private static void ReceptionDesk(Builder b, Palette p, float x)
        {
            // A sign on the wall behind: plain bars and a round mark, nothing that reads as a brand.
            b.Panel(x - 0.85f, 0.7f, x + 0.85f, 1.02f, 0.07f, p.Glass);
            if (p.LightsOn)
            {
                b.Rect(x - 0.68f, 0.9f, x - 0.1f, 0.93f, p.Screen);
                b.Rect(x - 0.68f, 0.82f, x + 0.1f, 0.85f, p.Glow);
                b.Rect(x - 0.68f, 0.74f, x - 0.2f, 0.77f, p.Glow);
                Octagon(b, x + 0.52f, 0.86f, 0.11f, p.Glow);
            }
            b.Panel(x - 1.1f, 0.11f, x + 1.1f, 0.5f, 0.12f, p.Desk);
            b.Panel(x - 1.18f, 0.5f, x + 1.18f, 0.58f, 0.04f, p.Wood);
            Monitor(b, p, x + 0.5f, 0.62f);
        }
    }
}
