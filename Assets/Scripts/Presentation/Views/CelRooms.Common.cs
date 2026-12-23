using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The rooms the tower runs itself. One look each; the door, where there is one, is in cell 1 (x 1.23 to 1.77). ----

        /// <summary>
        /// The sky lobby, any width: glass from knee height to the ceiling behind a handrail, then four-cell
        /// modules of a bench, a planter and a floor directory. Cool and pale, because the shafts that meet
        /// here stand in front of it.
        /// </summary>
        private static void SkyLobby(Builder b, Palette p, bool lit, int cells)
        {
            float width = cells * WorldSpace.CellSize;
            float start = 0.16f, end = width - 0.16f;
            Color32 sky = lit ? new Color32(150, 208, 236, 255) : p.Glass;
            Color32 cloud = new Color32(226, 242, 250, 255);

            // Glazing in panes with a mullion between each.
            int panes = Mathf.Max(1, Mathf.RoundToInt((end - start) / 1.9f));
            float pane = (end - start) / panes;
            for (int i = 0; i < panes; i++)
            {
                float x0 = start + i * pane + 0.04f, x1 = start + (i + 1) * pane - 0.04f;
                b.Panel(x0, 0.3f, x1, 1.04f, 0.06f, sky);
                if (lit)
                {
                    // A long cloud bank low in each pane, a higher wisp in every other one.
                    b.Polygon(cloud, new Vector2(x0 + 0.02f, 0.32f), new Vector2(x1 - 0.02f, 0.32f), new Vector2(x1 - 0.02f, 0.42f), new Vector2(x1 - pane * 0.3f, 0.5f),
                              new Vector2(x0 + pane * 0.45f, 0.44f), new Vector2(x0 + pane * 0.2f, 0.52f), new Vector2(x0 + 0.02f, 0.46f));
                    if (i % 2 == 0) b.Panel(x0 + pane * 0.35f, 0.8f, x0 + pane * 0.7f, 0.85f, 0.02f, cloud);
                }
                else
                {
                    b.Polygon(p.Glow, new Vector2(x0 + 0.02f, 0.32f), new Vector2(x1 - 0.02f, 0.32f), new Vector2(x1 - 0.02f, 0.38f), new Vector2(x0 + pane * 0.5f, 0.47f), new Vector2(x0 + 0.02f, 0.4f));
                    foreach (var star in new[] { new Vector2(0.16f, 0.62f), new Vector2(0.4f, 0.86f), new Vector2(0.58f, 0.5f), new Vector2(0.8f, 0.78f), new Vector2(0.9f, 0.4f) })
                        b.Rect(x0 + (x1 - x0) * star.x, 0.3f + 0.74f * star.y, x0 + (x1 - x0) * star.x + 0.025f, 0.3f + 0.74f * star.y + 0.025f, p.Trim);
                }
            }
            // The handrail and its posts.
            for (float x = start + 0.06f; x <= end - 0.02f; x += pane * 0.5f) b.Rect(x - 0.012f, 0.11f, x + 0.012f, 0.5f, Ink);
            b.Panel(start + 0.02f, 0.5f, end - 0.02f, 0.54f, 0.01f, p.Trim);

            Color32 seat = new Color32(88, 132, 150, 255);
            for (float x = start + 0.3f; x + 0.9f <= end; x += 4f)
            {
                Bench(b, p, seat, x);
                if (x + 1.6f <= end) Plant(b, p, x + 1.35f, 1.2f);
                if (x + 2.7f <= end) Directory(b, p, x + 2.3f);
            }
        }

        /// <summary>A standing board listing floors: a column of short bars beside a lit strip.</summary>
        private static void Directory(Builder b, Palette p, float x)
        {
            b.Rect(x - 0.03f, 0.11f, x + 0.03f, 0.3f, Ink);
            b.Panel(x - 0.2f, 0.28f, x + 0.2f, 0.96f, 0.04f, p.Glass);
            for (int i = 0; i < 5; i++)
            {
                float y = 0.36f + i * 0.11f;
                b.Rect(x - 0.14f, y, x - 0.08f, y + 0.05f, p.LightsOn ? p.Screen : p.Glow);
                b.Rect(x - 0.04f, y + 0.01f, x + (i % 2 == 0 ? 0.14f : 0.08f), y + 0.04f, p.LightsOn ? p.Paper : p.Glow);
            }
        }

        /// <summary>
        /// The garden: daylight lamps over a raised bed of shrubs and two small trees, a bench between
        /// them and an open gate where the door would be. Wider or narrower, the bed and trees spread to fit.
        /// </summary>
        private static void Garden(Builder b, Palette p, bool lit, int cells)
        {
            float width = cells * WorldSpace.CellSize;
            float end = width - 0.14f;
            Color32 leafDark = new Color32(40, 122, 70, 255), leafLight = new Color32(132, 204, 104, 255);
            Color32 bloomA = new Color32(250, 214, 92, 255), bloomB = new Color32(240, 132, 150, 255);

            // A band of sky-coloured light panels, which is what the plants grow by.
            Color32 lightPanel = lit ? new Color32(206, 240, 250, 255) : p.Glass;
            for (float x = 0.2f; x + 0.86f <= end; x += 0.98f) b.Panel(x, 0.66f, x + 0.86f, 1.0f, 0.05f, lightPanel);

            // The open gate, in the door's cell.
            float gate = (DoorColumn + 0.5f) * WorldSpace.CellSize;
            b.Panel(gate - 0.33f, 0f, gate - 0.25f, 0.96f, 0.02f, p.Wood);
            b.Panel(gate + 0.25f, 0f, gate + 0.33f, 0.96f, 0.02f, p.Wood);
            b.Panel(gate - 0.4f, 0.92f, gate + 0.4f, 1.02f, 0.04f, p.Wood);
            Octagon(b, gate - 0.29f, 1.0f, 0.09f, leafDark);
            Octagon(b, gate + 0.3f, 1.02f, 0.1f, p.Plant);
            Octagon(b, gate + 0.02f, 1.05f, 0.08f, leafLight);

            // Left of the gate: a tall fern in a pot.
            if (gate - 0.45f > 0.5f) Plant(b, p, 0.5f, 1.3f);

            // Right of the gate: the raised bed, with trees at its thirds and a bench in the gap between them.
            float bed0 = gate + 0.5f, bed1 = end - 0.04f;
            if (bed1 - bed0 < 0.8f) return;
            float span = bed1 - bed0;
            bool bench = span >= 3.2f;
            float benchAt = bed0 + span * 0.5f - 0.45f;
            int shrub = 0;
            for (float x = bed0 + 0.16f; x <= bed1 - 0.12f; x += 0.27f, shrub++)
            {
                if (bench && x > benchAt - 0.16f && x < benchAt + 1.06f) continue;
                float r = shrub % 3 == 0 ? 0.15f : 0.12f;
                Octagon(b, x, 0.3f + r * 0.5f, r + Line * 0.6f, Ink);
                Octagon(b, x, 0.3f + r * 0.5f, r, shrub % 2 == 0 ? p.Plant : leafDark);
                if (shrub % 4 == 1) Octagon(b, x + 0.03f, 0.34f + r, 0.035f, bloomA);
                if (shrub % 4 == 3) Octagon(b, x - 0.04f, 0.32f + r, 0.035f, bloomB);
            }
            if (bench)
            {
                b.Panel(bed0, 0.11f, benchAt - 0.12f, 0.27f, 0.02f, p.Wood);
                b.Panel(benchAt + 1.02f, 0.11f, bed1, 0.27f, 0.02f, p.Wood);
                Bench(b, p, p.Wood, benchAt);
                Tree(b, p, bed0 + span * 0.17f, leafDark, leafLight);
                Tree(b, p, bed0 + span * 0.85f, leafDark, leafLight);
            }
            else
            {
                b.Panel(bed0, 0.11f, bed1, 0.27f, 0.02f, p.Wood);
                Tree(b, p, bed0 + span * 0.5f, leafDark, leafLight);
            }
        }

        /// <summary>A small tree rooted in the bed: a trunk and a crown of three flat masses.</summary>
        private static void Tree(Builder b, Palette p, float x, Color32 dark, Color32 light)
        {
            b.Rect(x - 0.035f - Line * 0.5f, 0.27f, x + 0.035f + Line * 0.5f, 0.7f, Ink);
            b.Rect(x - 0.035f, 0.27f, x + 0.035f, 0.7f, p.Wood);
            Octagon(b, x, 0.8f, 0.25f + Line, Ink);
            Octagon(b, x, 0.8f, 0.25f, p.Plant);
            Octagon(b, x - 0.12f, 0.74f, 0.13f, dark);
            Octagon(b, x + 0.1f, 0.88f, 0.11f, light);
        }

        /// <summary>The security post: a badge on the wall and a bench left of the door, a wall of camera screens over a console right of it.</summary>
        private static void SecurityPost(Builder b, Palette p, int cells)
        {
            float right = cells * WorldSpace.CellSize;
            // The badge: a shield, point down.
            float sx = 0.62f, sy = 0.8f;
            b.Polygon(Ink, new Vector2(sx - 0.2f, sy + 0.2f), new Vector2(sx - 0.2f, sy - 0.04f), new Vector2(sx, sy - 0.26f), new Vector2(sx + 0.2f, sy - 0.04f), new Vector2(sx + 0.2f, sy + 0.2f));
            b.Polygon(p.LightsOn ? new Color32(250, 206, 84, 255) : p.Desk, new Vector2(sx - 0.16f, sy + 0.16f), new Vector2(sx - 0.16f, sy - 0.02f), new Vector2(sx, sy - 0.2f), new Vector2(sx + 0.16f, sy - 0.02f), new Vector2(sx + 0.16f, sy + 0.16f));
            b.Rect(sx - 0.09f, sy + 0.02f, sx + 0.09f, sy + 0.06f, Ink);
            // A locker and a short bench under it.
            b.Panel(0.14f, 0.11f, 0.4f, 0.56f, 0.02f, p.Desk);
            b.Rect(0.26f, 0.13f, 0.28f, 0.54f, Ink);
            b.Rect(0.2f, 0.4f, 0.24f, 0.44f, Ink);
            b.Rect(0.3f, 0.4f, 0.34f, 0.44f, Ink);
            b.Rect(0.62f, 0.11f, 0.66f, 0.22f, Ink);
            b.Rect(0.98f, 0.11f, 1.02f, 0.22f, Ink);
            b.Panel(0.54f, 0.22f, 1.1f, 0.29f, 0.02f, p.Wainscot);

            // The camera wall: two rows of screens, each a different view.
            float x0 = 1.92f, x1 = right - 0.12f;
            int across = Mathf.Max(2, Mathf.FloorToInt((x1 - x0) / 0.33f));
            float w = (x1 - x0) / across;
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < across; i++)
                {
                    float sx0 = x0 + i * w + 0.03f, sx1 = x0 + (i + 1) * w - 0.03f, y0 = 0.62f + row * 0.23f, y1 = y0 + 0.17f;
                    b.Panel(sx0, y0, sx1, y1, 0.02f, p.Glass);
                    if (!p.LightsOn) continue;
                    int view = (i + row * 2) % 3;
                    if (view == 0) b.Rect(sx0 + 0.03f, y0 + 0.03f, sx1 - 0.03f, y0 + 0.06f, p.Screen);
                    else if (view == 1) b.Polygon(p.Glow, new Vector2(sx0 + 0.03f, y0 + 0.03f), new Vector2(sx1 - 0.03f, y0 + 0.03f), new Vector2(sx1 - 0.03f, y0 + 0.11f));
                    else { b.Rect(sx0 + 0.04f, y0 + 0.03f, sx0 + 0.08f, y1 - 0.03f, p.Screen); b.Rect(sx1 - 0.1f, y0 + 0.03f, sx1 - 0.06f, y0 + 0.1f, p.Glow); }
                }
            // The console under it, with a chair.
            b.Panel(x0 + 0.26f, 0.11f, x1, 0.44f, 0.03f, p.Desk);
            b.Polygon(Ink, new Vector2(x0 + 0.24f, 0.44f), new Vector2(x1 + 0.02f, 0.44f), new Vector2(x1 + 0.02f, 0.54f), new Vector2(x0 + 0.34f, 0.54f));
            b.Polygon(p.Wainscot, new Vector2(x0 + 0.28f, 0.455f), new Vector2(x1, 0.455f), new Vector2(x1, 0.525f), new Vector2(x0 + 0.36f, 0.525f));
            for (float x = x0 + 0.44f; x + 0.05f <= x1 - 0.04f; x += 0.12f)
                b.Rect(x, 0.475f, x + 0.05f, 0.505f, p.LightsOn ? ((int)(x * 25f) % 3 == 0 ? new Color32(250, 110, 96, 255) : p.Screen) : p.Glow);
            Chair(b, p, x0, 1f);
        }

        /// <summary>The clinic: a lit cross and waiting seats left of the door, a bed behind a curtain and a cabinet right of it.</summary>
        private static void Clinic(Builder b, Palette p, int cells)
        {
            float right = cells * WorldSpace.CellSize;
            Color32 mark = p.LightsOn ? new Color32(40, 190, 150, 255) : new Color32(70, 120, 110, 255);

            // The sign: a green cross on a white disc.
            Octagon(b, 0.62f, 0.82f, 0.21f + Line, Ink);
            Octagon(b, 0.62f, 0.82f, 0.21f, p.Paper);
            b.Rect(0.57f, 0.69f, 0.67f, 0.95f, mark);
            b.Rect(0.49f, 0.77f, 0.75f, 0.87f, mark);
            // Two waiting seats on a rail.
            b.Rect(0.2f, 0.2f, 1.06f, 0.23f, Ink);
            b.Rect(0.3f, 0.11f, 0.33f, 0.2f, Ink);
            b.Rect(0.93f, 0.11f, 0.96f, 0.2f, Ink);
            foreach (float x in new[] { 0.2f, 0.66f })
            {
                b.Panel(x, 0.23f, x + 0.38f, 0.3f, 0.02f, p.Wainscot);
                b.Panel(x + 0.03f, 0.31f, x + 0.35f, 0.5f, 0.04f, p.Wainscot);
            }

            // The bed, head to the right, under a curtain rail.
            float bed0 = 1.96f, bed1 = Mathf.Min(right - 0.7f, bed0 + 1.25f);
            b.Rect(bed0 - 0.06f, 1.0f, bed1 + 0.06f, 1.02f, Ink);
            b.Polygon(Ink, new Vector2(bed0 - 0.07f, 1.0f), new Vector2(bed0 + 0.21f, 1.0f), new Vector2(bed0 + 0.17f, 0.24f), new Vector2(bed0 - 0.07f, 0.24f));
            b.Polygon(p.Wainscot, new Vector2(bed0 - 0.045f, 0.985f), new Vector2(bed0 + 0.185f, 0.985f), new Vector2(bed0 + 0.145f, 0.265f), new Vector2(bed0 - 0.045f, 0.265f));
            b.Rect(bed0 + 0.05f, 0.27f, bed0 + 0.065f, 0.98f, p.Wall);
            b.Rect(bed0 + 0.3f, 0.11f, bed0 + 0.34f, 0.3f, Ink);
            b.Rect(bed1 - 0.1f, 0.11f, bed1 - 0.06f, 0.3f, Ink);
            b.Panel(bed0 + 0.24f, 0.3f, bed1, 0.4f, 0.03f, p.Desk);
            b.Panel(bed0 + 0.26f, 0.4f, bed1 - 0.3f, 0.46f, 0.02f, new Color32(150, 214, 220, 255));
            b.Panel(bed1 - 0.28f, 0.4f, bed1 - 0.03f, 0.5f, 0.04f, p.Paper);
            // A monitor on an arm over the bed: one trace.
            b.Rect(bed1 - 0.01f, 0.5f, bed1 + 0.02f, 0.78f, Ink);
            b.Panel(bed1 - 0.3f, 0.66f, bed1 - 0.01f, 0.86f, 0.02f, p.Glass);
            if (p.LightsOn)
            {
                b.Rect(bed1 - 0.27f, 0.74f, bed1 - 0.19f, 0.755f, p.Screen);
                b.Polygon(p.Screen, new Vector2(bed1 - 0.19f, 0.74f), new Vector2(bed1 - 0.16f, 0.83f), new Vector2(bed1 - 0.13f, 0.74f));
                b.Polygon(p.Screen, new Vector2(bed1 - 0.14f, 0.755f), new Vector2(bed1 - 0.12f, 0.69f), new Vector2(bed1 - 0.1f, 0.755f));
                b.Rect(bed1 - 0.11f, 0.74f, bed1 - 0.04f, 0.755f, p.Screen);
            }

            // The supplies cabinet at the far end.
            float c0 = bed1 + 0.16f, c1 = right - 0.14f;
            if (c1 - c0 < 0.3f) return;
            b.Panel(c0, 0.11f, c1, 0.98f, 0.03f, p.Desk);
            b.Rect((c0 + c1) * 0.5f - Line * 0.4f, 0.13f, (c0 + c1) * 0.5f + Line * 0.4f, 0.96f, Ink);
            b.Rect(c0 + 0.02f, 0.56f, c1 - 0.02f, 0.56f + Line * 0.8f, Ink);
            b.Panel(c0 + 0.05f, 0.64f, (c0 + c1) * 0.5f - 0.04f, 0.92f, 0.02f, p.Glass);
            b.Panel((c0 + c1) * 0.5f + 0.04f, 0.64f, c1 - 0.05f, 0.92f, 0.02f, p.Glass);
            float cx = (c0 + c1) * 0.5f - (c1 - c0) * 0.25f;
            b.Rect(cx - 0.02f, 0.3f, cx + 0.02f, 0.44f, mark);
            b.Rect(cx - 0.07f, 0.35f, cx + 0.07f, 0.39f, mark);
        }

        /// <summary>The maintenance bay: a board of tools left of the door, a workbench, parts shelves and a hazard stripe right of it.</summary>
        private static void MaintenanceBay(Builder b, Palette p, int cells)
        {
            float right = cells * WorldSpace.CellSize;
            Color32 amber = new Color32(246, 186, 50, 255), steel = new Color32(190, 198, 208, 255);

            // The tool board: silhouettes on pegs.
            b.Panel(0.16f, 0.52f, 1.1f, 1.02f, 0.03f, p.Desk);
            // A wrench.
            b.Rect(0.27f, 0.6f, 0.31f, 0.88f, Ink);
            b.Polygon(Ink, new Vector2(0.23f, 0.88f), new Vector2(0.35f, 0.88f), new Vector2(0.35f, 0.96f), new Vector2(0.32f, 0.96f), new Vector2(0.32f, 0.92f), new Vector2(0.26f, 0.92f), new Vector2(0.26f, 0.96f), new Vector2(0.23f, 0.96f));
            // A hammer.
            b.Rect(0.47f, 0.6f, 0.51f, 0.9f, p.Wood);
            b.Rect(0.41f, 0.88f, 0.59f, 0.96f, Ink);
            // A saw.
            b.Polygon(steel, new Vector2(0.68f, 0.62f), new Vector2(0.74f, 0.62f), new Vector2(0.8f, 0.86f), new Vector2(0.68f, 0.86f));
            b.Panel(0.66f, 0.86f, 0.82f, 0.96f, 0.02f, p.Wood);
            // A coil of cable.
            Octagon(b, 0.97f, 0.8f, 0.1f, Ink);
            Octagon(b, 0.97f, 0.8f, 0.07f, amber);
            Octagon(b, 0.97f, 0.8f, 0.035f, p.Desk);
            // A rolling tool chest under the board.
            b.Panel(0.22f, 0.16f, 0.9f, 0.46f, 0.02f, new Color32(214, 82, 62, 255));
            for (int i = 0; i < 3; i++) b.Rect(0.27f, 0.21f + i * 0.08f, 0.85f, 0.21f + i * 0.08f + Line * 0.7f, Ink);
            Octagon(b, 0.32f, 0.14f, 0.045f, Ink);
            Octagon(b, 0.8f, 0.14f, 0.045f, Ink);

            // Right of the door: hazard stripe, shelves of crates, then the bench in front.
            float x0 = 1.9f, x1 = right - 0.12f;
            b.Rect(x0, 1.0f, x1, 1.07f, Ink);
            for (float x = x0 + 0.02f; x + 0.1f <= x1; x += 0.16f)
                b.Polygon(amber, new Vector2(x, 1.01f), new Vector2(x + 0.07f, 1.01f), new Vector2(x + 0.11f, 1.06f), new Vector2(x + 0.04f, 1.06f));
            b.Rect(x0, 0.76f, x1, 0.76f + Line, Ink);
            Color32[] crate = { p.Wood, steel, new Color32(96, 150, 196, 255) };
            int n = 0;
            for (float x = x0 + 0.04f; x + 0.2f <= x1; x += 0.25f, n++)
                b.Panel(x, 0.79f, x + 0.2f, n % 3 == 1 ? 0.9f : 0.95f, 0.02f, crate[n % crate.Length]);
            // The bench: a thick top on two legs, a vice at one end, a lamp arm at the other.
            b.Rect(x0 + 0.08f, 0.11f, x0 + 0.13f, 0.4f, Ink);
            b.Rect(x1 - 0.13f, 0.11f, x1 - 0.08f, 0.4f, Ink);
            b.Panel(x0 + 0.16f, 0.14f, x1 - 0.16f, 0.2f, 0.01f, p.Wainscot);
            b.Panel(x0, 0.4f, x1, 0.48f, 0.02f, p.Wood);
            b.Panel(x0 + 0.1f, 0.48f, x0 + 0.34f, 0.56f, 0.02f, steel);
            b.Rect(x0 + 0.16f, 0.56f, x0 + 0.2f, 0.64f, Ink);
            b.Rect(x0 + 0.25f, 0.56f, x0 + 0.29f, 0.64f, Ink);
            // A part on the bench: a small motor.
            float m = (x0 + x1) * 0.5f + 0.05f;
            b.Panel(m - 0.13f, 0.48f, m + 0.13f, 0.62f, 0.03f, steel);
            Octagon(b, m + 0.17f, 0.55f, 0.05f, Ink);
            b.Rect(m - 0.08f, 0.53f, m + 0.06f, 0.56f, amber);
            // The lamp.
            b.Rect(x1 - 0.14f, 0.48f, x1 - 0.11f, 0.68f, Ink);
            b.Polygon(Ink, new Vector2(x1 - 0.13f, 0.66f), new Vector2(x1 - 0.3f, 0.72f), new Vector2(x1 - 0.29f, 0.745f), new Vector2(x1 - 0.12f, 0.69f));
            b.Polygon(p.LightsOn ? p.Lamp : p.Desk, new Vector2(x1 - 0.38f, 0.66f), new Vector2(x1 - 0.22f, 0.66f), new Vector2(x1 - 0.26f, 0.73f), new Vector2(x1 - 0.34f, 0.73f));
        }
    }
}
