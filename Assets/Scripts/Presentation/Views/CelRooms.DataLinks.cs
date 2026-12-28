using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- Data links (Formulas.md 89): the data relay the tower runs itself, in two looks, and the systems
        //      operations office, a tenant's, in two looks like the other sector offices. Both are four cells wide. ----

        private static readonly Color32 LinkGreen = new Color32(96, 226, 132, 255);
        private static readonly Color32 LinkAmber = new Color32(255, 196, 80, 255);

        /// <summary>A switch cabinet: a dark case with rows of lit ports.</summary>
        private static void SwitchCabinet(Builder b, Palette p, float x0, float x1, int seed)
        {
            b.Panel(x0, 0.11f, x1, 1.0f, 0.03f, DarkCasing);
            int row = 0;
            for (float y = 0.2f; y + 0.07f <= 0.94f; y += 0.125f, row++)
            {
                b.Rect(x0 + 0.04f, y, x1 - 0.04f, y + 0.07f, p.Floor);
                int i = 0;
                for (float x = x0 + 0.06f; x + 0.04f <= x1 - 0.06f; x += 0.07f, i++)
                    b.Rect(x, y + 0.02f, x + 0.04f, y + 0.05f, On(p, (i * 3 + row * 5 + seed) % 7 == 0 ? LinkAmber : (i + row + seed) % 3 == 0 ? p.Screen : LinkGreen));
            }
        }

        /// <summary>A bracket of signal, opening away from the sender: three short strips.</summary>
        private static void SignalArc(Builder b, float x, float y, float reach, float side, Color32 colour)
        {
            float tip = x + side * reach, bend = x + side * reach * 1.35f, half = reach * 0.9f;
            Strip(b, tip, y + half, bend, y + half * 0.4f, 0.03f, colour);
            Strip(b, bend, y + half * 0.4f, bend, y - half * 0.4f, 0.03f, colour);
            Strip(b, bend, y - half * 0.4f, tip, y - half, 0.03f, colour);
        }

        private static void DataRelay(Builder b, Palette p, int cells, int style)
        {
            float right = cells * WorldSpace.CellSize - 0.04f;
            Color32 signal = On(p, p.Screen);

            // The board by the door: how full the relay's links are.
            b.Panel(0.16f, 0.5f, 1.1f, 1.04f, 0.04f, p.Glass);
            for (int i = 0; i < 5; i++)
            {
                float y = 0.58f + i * 0.085f;
                b.Rect(0.24f, y, 1.02f, y + 0.045f, p.Floor);
                b.Rect(0.24f, y, 0.24f + 0.78f * (0.35f + ((i * 3) % 5) * 0.13f), y + 0.045f, On(p, i == 3 ? LinkAmber : LinkGreen));
            }
            b.Panel(0.2f, 0.11f, 1.06f, 0.4f, 0.03f, p.Desk);
            b.Rect(0.3f, 0.26f, 0.96f, 0.3f, signal);

            if (style == 2)
            {
                // A dish on a mast, facing out of the wall, with a cabinet each side of it.
                SwitchCabinet(b, p, 1.92f, 2.4f, 1);
                SwitchCabinet(b, p, right - 0.54f, right - 0.08f, 4);
                float cx = (2.4f + right - 0.54f) * 0.5f, cy = 0.68f;
                b.Panel(cx - 0.05f, 0.11f, cx + 0.05f, cy, 0.01f, SteelGrey);
                b.Panel(cx - 0.22f, 0.11f, cx + 0.22f, 0.18f, 0.03f, p.Desk);
                Octagon(b, cx, cy, 0.36f + Line, Ink);
                Octagon(b, cx, cy, 0.36f, p.Desk);
                Octagon(b, cx, cy, 0.27f, SteelGrey);
                Octagon(b, cx, cy, 0.16f, p.Desk);
                Strip(b, cx - 0.2f, cy - 0.22f, cx, cy, 0.03f, Ink);
                Strip(b, cx + 0.2f, cy - 0.22f, cx, cy, 0.03f, Ink);
                Octagon(b, cx, cy, 0.06f + Line * 0.6f, Ink);
                Octagon(b, cx, cy, 0.06f, On(p, p.Glow));
                return;
            }

            // The relay core: a column with lit rings, signal opening out on both sides, a cabinet at each end.
            SwitchCabinet(b, p, 1.92f, 2.34f, 0);
            SwitchCabinet(b, p, right - 0.5f, right - 0.08f, 3);
            float x = (2.34f + right - 0.5f) * 0.5f;
            b.Panel(x - 0.24f, 0.11f, x + 0.24f, 0.2f, 0.03f, p.Desk);
            b.Panel(x - 0.1f, 0.2f, x + 0.1f, 1.02f, 0.03f, SteelGrey);
            for (int i = 0; i < 4; i++) b.Panel(x - 0.14f, 0.3f + i * 0.17f, x + 0.14f, 0.35f + i * 0.17f, 0.015f, i % 2 == 0 ? signal : On(p, p.Glow));
            Octagon(b, x, 1.02f, 0.08f + Line * 0.6f, Ink);
            Octagon(b, x, 1.02f, 0.08f, On(p, p.Glow));
            if (p.LightsOn)
                for (int i = 0; i < 2; i++)
                {
                    SignalArc(b, x, 0.64f, 0.2f + i * 0.13f, 1f, p.Screen);
                    SignalArc(b, x, 0.64f, 0.2f + i * 0.13f, -1f, p.Screen);
                }
        }

        // ---- Systems operations: people who keep other firms' systems up. A wall of status tiles, or a map of the network in light. ----

        /// <summary>1: consoles facing a wall of status tiles and a load trace; an all-clear lamp over the desk by the door.</summary>
        private static void OpsWall(Builder b, Palette p)
        {
            b.Panel(0.26f, 0.7f, 0.92f, 1.02f, 0.05f, p.Glass);
            Octagon(b, 0.46f, 0.86f, 0.09f, On(p, LinkGreen));
            b.Rect(0.62f, 0.9f, 0.84f, 0.93f, On(p, p.Screen)); b.Rect(0.62f, 0.82f, 0.78f, 0.85f, On(p, p.Glow));
            Desk(b, p, 0.2f, 1f);
            b.Panel(1.96f, 0.6f, 3.86f, 1.06f, 0.04f, p.Glass);
            if (p.LightsOn)
            {
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i < 6; i++)
                        b.Rect(2.04f + i * 0.16f, 0.66f + row * 0.125f, 2.16f + i * 0.16f, 0.75f + row * 0.125f, (i * 5 + row * 3) % 11 == 4 ? LinkAmber : (i + row * 2) % 7 == 6 ? new Color32(240, 84, 76, 255) : LinkGreen);
                float[] trace = { 0.72f, 0.8f, 0.76f, 0.9f, 0.84f, 0.96f, 0.82f, 0.88f };
                for (int i = 0; i + 1 < trace.Length; i++) Strip(b, 3.08f + i * 0.1f, trace[i], 3.18f + i * 0.1f, trace[i + 1], 0.024f, p.Screen);
                b.Rect(3.06f, 0.66f, 3.8f, 0.675f, p.Glow);
            }
            Desk(b, p, 2.06f, 1f);
            Desk(b, p, 3.66f, -1f);
            Monitor(b, p, 3.34f, 0.49f);
        }

        /// <summary>2: the network drawn in light over a round table, a cabinet each side, one console.</summary>
        private static void OpsMap(Builder b, Palette p)
        {
            Display(b, p, 0.2f, 0.72f, 1.08f, 1.04f);
            Desk(b, p, 0.16f, 1f);
            SwitchCabinet(b, p, 1.92f, 2.3f, 5);
            SwitchCabinet(b, p, 3.5f, 3.88f, 1);
            const float cx = 2.9f;
            b.Rect(cx - 0.03f, 0.11f, cx + 0.03f, 0.3f, Ink);
            b.Panel(cx - 0.46f, 0.3f, cx + 0.46f, 0.37f, 0.03f, p.Desk);
            Beam(b, p, p.Screen, cx, 0.37f, 0.6f, 0.42f);
            if (!p.LightsOn) return;
            Vector2[] nodes = { new Vector2(cx, 0.94f), new Vector2(cx - 0.36f, 0.76f), new Vector2(cx + 0.36f, 0.78f), new Vector2(cx - 0.2f, 0.56f), new Vector2(cx + 0.22f, 0.54f), new Vector2(cx, 0.72f) };
            int[] links = { 0, 1, 0, 2, 1, 3, 2, 4, 3, 4, 5, 0, 5, 3, 5, 4, 5, 1, 5, 2 };
            for (int i = 0; i + 1 < links.Length; i += 2)
                Strip(b, nodes[links[i]].x, nodes[links[i]].y, nodes[links[i + 1]].x, nodes[links[i + 1]].y, 0.018f, p.Glow);
            for (int i = 0; i < nodes.Length; i++)
                Octagon(b, nodes[i].x, nodes[i].y, i == 5 ? 0.07f : 0.05f, i == 2 ? LinkAmber : i == 5 ? p.Screen : LinkGreen);
        }
    }
}
