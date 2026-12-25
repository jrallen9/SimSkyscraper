using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        // ---- The seven sector offices. Each keeps the blue office walls and the tenant's interior number
        //      (1 to 6) picks between two of its looks, so two firms of one sector side by side differ. ----

        private static readonly Color32 HazardOrange = new Color32(255, 168, 40, 255);
        private static readonly Color32 SteelGrey = new Color32(186, 196, 208, 255);

        /// <summary>A colour that goes dark with the lights: screens, holograms, glowing tubes.</summary>
        private static Color32 On(Palette p, Color32 colour)
        {
            return p.LightsOn ? colour : new Color32(52, 66, 90, 255);
        }

        /// <summary>A hologram: a dark glass body with bright flat lines, drawn only while the lights are on.</summary>
        private static void Beam(Builder b, Palette p, Color32 colour, float x, float y0, float y1, float spread)
        {
            if (!p.LightsOn) return;
            b.Polygon(new Color32((byte)(colour.r / 3 + 30), (byte)(colour.g / 3 + 40), (byte)(colour.b / 3 + 60), 255),
                      new Vector2(x - 0.07f, y0), new Vector2(x + 0.07f, y0), new Vector2(x + spread, y1), new Vector2(x - spread, y1));
        }

        private static void SectorOffice(Builder b, Palette p, Kind kind, int style, float right)
        {
            if (style == 0) { Bare(b, p, right); return; }
            bool second = style % 2 == 0;
            switch (kind)
            {
                case Kind.OfficeConstruction: if (second) PrinterArm(b, p); else HoloSite(b, p); break;
                case Kind.OfficeCivil: if (second) BridgeModel(b, p); else CityTable(b, p); break;
                case Kind.OfficeSoftware: if (second) CodeCube(b, p); else CodeWall(b, p); break;
                case Kind.OfficeMarketing: if (second) MoodBoard(b, p); else AdBillboards(b, p); break;
                case Kind.Lab: if (second) Analyser(b, p); else ReactorBench(b, p); break;
                case Kind.OfficeMedical: if (second) ScanRing(b, p); else ProstheticBench(b, p); break;
                // Repair technicians share the vehicle makers' parts rack and hover car until they have a bench of their own.
                case Kind.OfficeRepair: if (second) FaultMap(b, p); else RepairBench(b, p); break;
                default: if (second) PartsRack(b, p); else HoverCar(b, p); break;
            }
        }

        // ---- Construction: orange hard hats, a holographic site, a robot that prints girders ----

        /// <summary>A thin straight strip between two points: a cable, a boom, a rail.</summary>
        private static void Strip(Builder b, float x0, float y0, float x1, float y1, float t, Color32 colour)
        {
            float dx = x1 - x0, dy = y1 - y0, len = Mathf.Sqrt(dx * dx + dy * dy);
            float nx = -dy / len * t * 0.5f, ny = dx / len * t * 0.5f;
            b.Polygon(colour, new Vector2(x0 + nx, y0 + ny), new Vector2(x1 + nx, y1 + ny), new Vector2(x1 - nx, y1 - ny), new Vector2(x0 - nx, y0 - ny));
        }

        private static void HardHats(Builder b, Palette p, float x0)
        {
            b.Rect(x0, 0.82f, x0 + 0.78f, 0.86f, p.Wood);
            for (int i = 0; i < 3; i++)
            {
                float x = x0 + 0.14f + i * 0.25f;
                b.Rect(x - 0.012f, 0.86f, x + 0.012f, 0.92f, Ink);
                b.Polygon(Ink, new Vector2(x - 0.115f, 0.9f), new Vector2(x + 0.115f, 0.9f), new Vector2(x + 0.09f, 1.04f), new Vector2(x - 0.09f, 1.04f));
                b.Polygon(i == 1 ? p.Paper : HazardOrange, new Vector2(x - 0.095f, 0.92f), new Vector2(x + 0.095f, 0.92f), new Vector2(x + 0.07f, 1.02f), new Vector2(x - 0.07f, 1.02f));
                b.Rect(x - 0.14f, 0.9f, x + 0.14f, 0.93f, Ink);
            }
        }

        private static void Crane(Builder b, Palette p, float x, float top, Color32 colour)
        {
            b.Rect(x - 0.012f, 0.11f, x + 0.012f, top, colour);
            b.Rect(x - 0.2f, top - 0.012f, x + 0.3f, top + 0.012f, colour);
            b.Rect(x + 0.22f, top - 0.14f, x + 0.228f, top - 0.012f, colour);
        }

        /// <summary>1: a hologram of a tower going up above the site table, hard hats on the wall.</summary>
        private static void HoloSite(Builder b, Palette p)
        {
            HardHats(b, p, 0.16f);
            Desk(b, p, 0.2f, 1f);
            Color32 line = On(p, p.Screen);
            b.Panel(2.1f, 0.11f, 3.7f, 0.36f, 0.05f, p.Desk);
            b.Rect(2.2f, 0.17f, 3.6f, 0.2f, p.Wainscot);
            b.Panel(2.74f, 0.36f, 3.06f, 0.4f, 0.01f, Ink);
            Beam(b, p, p.Screen, 2.9f, 0.4f, 0.6f, 0.45f);
            if (p.LightsOn)
            {
                // The tower: five storeys, the top two only a frame.
                for (int i = 0; i < 5; i++)
                {
                    float y = 0.46f + i * 0.12f, w = i < 3 ? 0.38f : 0.3f;
                    if (i < 3) b.Rect(2.9f - w * 0.5f, y, 2.9f + w * 0.5f, y + 0.1f, new Color32(60, 160, 190, 255));
                    b.Rect(2.9f - w * 0.5f, y, 2.9f + w * 0.5f, y + 0.02f, line);
                    b.Rect(2.9f - w * 0.5f, y, 2.9f - w * 0.5f + 0.02f, y + 0.1f, line);
                    b.Rect(2.9f + w * 0.5f - 0.02f, y, 2.9f + w * 0.5f, y + 0.1f, line);
                }
                Crane(b, p, 3.2f, 1.04f, line);
                Crane(b, p, 2.5f, 0.94f, line);
            }
            b.Panel(3.5f, 0.38f, 3.84f, 0.82f, 0.04f, p.Paper);
            b.Rect(3.55f, 0.46f, 3.79f, 0.48f, p.Glow); b.Rect(3.55f, 0.56f, 3.79f, 0.58f, p.Glow); b.Rect(3.55f, 0.66f, 3.7f, 0.68f, p.Glow);
        }

        /// <summary>2: a robot arm printing a steel girder, striped safety tape, one desk.</summary>
        private static void PrinterArm(Builder b, Palette p)
        {
            Desk(b, p, 0.2f, 1f);
            Display(b, p, 0.26f, 0.7f, 0.92f, 1.02f);
            // Hazard tape along the floor.
            for (int i = 0; i < 12; i++) b.Rect(1.95f + i * 0.17f, 0.11f, 1.95f + i * 0.17f + 0.085f, 0.15f, i % 2 == 0 ? HazardOrange : Ink);
            b.Panel(2.0f, 0.15f, 2.5f, 0.3f, 0.04f, p.Wainscot);
            b.Panel(2.2f, 0.3f, 2.3f, 0.6f, 0.03f, SteelGrey);
            Octagon(b, 2.25f, 0.62f, 0.09f, HazardOrange);
            b.Polygon(Ink, new Vector2(2.2f, 0.66f), new Vector2(2.32f, 0.7f), new Vector2(2.9f, 0.98f), new Vector2(2.82f, 1.04f));
            b.Polygon(HazardOrange, new Vector2(2.22f, 0.68f), new Vector2(2.31f, 0.71f), new Vector2(2.84f, 0.97f), new Vector2(2.8f, 1.0f));
            Octagon(b, 2.86f, 1.0f, 0.07f, SteelGrey);
            b.Rect(2.84f, 0.78f, 2.88f, 0.93f, Ink);
            if (p.LightsOn) b.Rect(2.83f, 0.74f, 2.89f, 0.8f, new Color32(255, 236, 140, 255));
            // The girder it has made so far: an I-beam on a rack.
            b.Panel(2.62f, 0.34f, 3.78f, 0.4f, 0.01f, SteelGrey);
            b.Rect(2.62f, 0.4f, 3.78f, 0.44f, Ink);
            b.Panel(2.68f, 0.44f, 3.72f, 0.48f, 0.01f, SteelGrey);
            b.Rect(2.76f, 0.11f, 2.82f, 0.34f, Ink); b.Rect(3.58f, 0.11f, 3.64f, 0.34f, Ink);
            Crane(b, p, 3.5f, 1.04f, On(p, p.Screen));
        }

        // ---- Civil engineering: a city on the table, a bridge on the wall ----

        /// <summary>1: a city grid hovering over the planning table with a surveyor drone beside it.</summary>
        private static void CityTable(Builder b, Palette p)
        {
            Desk(b, p, 0.2f, 1f);
            Display(b, p, 0.26f, 0.7f, 0.92f, 1.02f);
            // The drone: a body, two rotors, a lens.
            b.Rect(0.78f, 0.9f, 0.83f, 0.96f, Ink);
            b.Panel(0.64f, 0.84f, 0.98f, 0.92f, 0.03f, SteelGrey);
            Octagon(b, 0.81f, 0.83f, 0.045f, On(p, p.Screen));
            b.Panel(0.56f, 0.96f, 0.76f, 0.985f, 0.01f, p.Paper); b.Panel(0.86f, 0.96f, 1.06f, 0.985f, 0.01f, p.Paper);
            b.Panel(2.0f, 0.11f, 3.8f, 0.4f, 0.05f, p.Desk);
            b.Rect(2.1f, 0.18f, 3.7f, 0.22f, p.Wainscot);
            Beam(b, p, p.Screen, 2.9f, 0.4f, 0.56f, 0.8f);
            if (!p.LightsOn) return;
            Color32 glass = new Color32(40, 120, 150, 255), line = p.Screen;
            // Blocks of different heights along a road, a ring road drawn above them.
            float[] heights = { 0.14f, 0.26f, 0.2f, 0.34f, 0.16f, 0.28f, 0.12f };
            for (int i = 0; i < heights.Length; i++)
            {
                float x = 2.2f + i * 0.22f;
                b.Rect(x, 0.5f, x + 0.16f, 0.5f + heights[i], glass);
                b.Rect(x, 0.5f + heights[i] - 0.02f, x + 0.16f, 0.5f + heights[i], line);
            }
            b.Rect(2.1f, 0.47f, 3.7f, 0.5f, line);
            b.Rect(2.4f, 0.94f, 3.4f, 0.965f, line); b.Rect(2.4f, 0.94f, 2.425f, 0.86f, line); b.Rect(3.375f, 0.94f, 3.4f, 0.86f, line);
        }

        /// <summary>2: a suspension bridge model on a stand, load curves on the wall display.</summary>
        private static void BridgeModel(Builder b, Palette p)
        {
            Desk(b, p, 0.2f, 1f);
            b.Panel(0.22f, 0.66f, 1.0f, 1.04f, 0.04f, p.Glass);
            if (p.LightsOn)
            {
                // A load curve rising and falling, and a red line for the limit.
                b.Polygon(p.Screen, new Vector2(0.28f, 0.72f), new Vector2(0.4f, 0.8f), new Vector2(0.52f, 0.78f), new Vector2(0.64f, 0.92f), new Vector2(0.64f, 0.88f), new Vector2(0.52f, 0.74f), new Vector2(0.4f, 0.76f), new Vector2(0.28f, 0.7f));
                b.Rect(0.26f, 0.94f, 0.96f, 0.955f, new Color32(255, 110, 100, 255));
                b.Rect(0.7f, 0.72f, 0.74f, 0.88f, p.Glow); b.Rect(0.78f, 0.72f, 0.82f, 0.8f, p.Glow); b.Rect(0.86f, 0.72f, 0.9f, 0.84f, p.Glow);
            }
            // The model: two towers, a deck, hanging cables, on a glass-topped stand.
            b.Panel(2.0f, 0.11f, 3.8f, 0.4f, 0.04f, p.Desk);
            b.Rect(2.16f, 0.4f, 3.64f, 0.44f, Ink);
            b.Rect(2.18f, 0.4f, 3.62f, 0.43f, p.Wood);
            foreach (float x in new[] { 2.46f, 3.34f })
            {
                b.Rect(x - 0.035f, 0.43f, x + 0.035f, 1.0f, Ink);
                b.Rect(x - 0.015f, 0.43f, x + 0.015f, 0.98f, SteelGrey);
            }
            Color32 cable = On(p, p.Screen);
            for (int i = 0; i < 7; i++)
            {
                float x = 2.46f + 0.88f * (i + 1) / 8f;
                b.Rect(x - 0.008f, 0.45f, x + 0.008f, 0.98f - 0.4f * Mathf.Sin((i + 1) / 8f * Mathf.PI), cable);
            }
            for (int i = 0; i < 6; i++)
            {
                float t0 = i / 6f, t1 = (i + 1) / 6f;
                Strip(b, 2.46f + 0.88f * t0, 0.98f - 0.4f * Mathf.Sin(t0 * Mathf.PI), 2.46f + 0.88f * t1, 0.98f - 0.4f * Mathf.Sin(t1 * Mathf.PI), 0.03f, cable);
            }
            b.Rect(2.18f, 0.44f, 2.46f, 0.47f, cable); b.Rect(3.34f, 0.44f, 3.62f, 0.47f, cable);
        }

        // ---- Software: a wall of code, a hologram of data ----

        private static void CodeScreen(Builder b, Palette p, float x, float y, float w, float h, int seed)
        {
            b.Panel(x, y, x + w, y + h, 0.02f, p.Glass);
            if (!p.LightsOn) return;
            Color32[] ink = { p.Screen, new Color32(190, 140, 255, 255), new Color32(255, 196, 90, 255), p.Paper };
            for (int i = 0; i < 4; i++)
            {
                float yy = y + h - 0.07f - i * 0.065f;
                if (yy < y + 0.03f) break;
                float indent = ((seed + i) % 3) * 0.06f;
                b.Rect(x + 0.05f + indent, yy, x + 0.05f + indent + (w - 0.2f) * (0.35f + 0.13f * ((seed * 2 + i * 3) % 5)) * 0.5f, yy + 0.025f, ink[(seed + i) % 4]);
            }
        }

        /// <summary>1: a wall of code over two desks with double screens.</summary>
        private static void CodeWall(Builder b, Palette p)
        {
            CodeScreen(b, p, 0.22f, 0.68f, 0.45f, 0.36f, 1);
            CodeScreen(b, p, 0.7f, 0.68f, 0.45f, 0.36f, 2);
            Desk(b, p, 0.16f, 1f);
            for (int i = 0; i < 3; i++) CodeScreen(b, p, 2.02f + i * 0.62f, 0.7f, 0.56f, 0.36f, 3 + i);
            Desk(b, p, 2.06f, 1f);
            Desk(b, p, 3.66f, -1f);
            Monitor(b, p, 3.34f, 0.49f);
            b.Panel(3.5f, 0.1f, 3.9f, 0.2f, 0.04f, p.Plant);
        }

        /// <summary>2: a turning data cube over a pedestal, server blades, a bean bag.</summary>
        private static void CodeCube(Builder b, Palette p)
        {
            Color32 casing = new Color32(44, 52, 74, 255);
            for (int i = 0; i < 2; i++)
            {
                float x = 0.14f + i * 0.4f;
                b.Panel(x, 0.11f, x + 0.34f, 0.98f, 0.03f, casing);
                for (int row = 0; row < 8; row++)
                    b.Rect(x + 0.04f, 0.18f + row * 0.1f, x + 0.3f, 0.23f + row * 0.1f, (row + i) % 3 == 0 ? On(p, new Color32(190, 140, 255, 255)) : On(p, p.Wainscot));
            }
            b.Panel(0.96f, 0.1f, 1.14f, 0.26f, 0.05f, new Color32(150, 120, 190, 255));
            // The pedestal and the cube above it: two faces and a top, with bright edges.
            b.Panel(2.5f, 0.11f, 3.3f, 0.34f, 0.05f, p.Desk);
            b.Rect(2.8f, 0.34f, 3.0f, 0.4f, Ink);
            Beam(b, p, new Color32(190, 140, 255, 255), 2.9f, 0.4f, 0.55f, 0.28f);
            if (p.LightsOn)
            {
                Color32 edge = new Color32(214, 176, 255, 255), faceA = new Color32(104, 70, 170, 255), faceB = new Color32(72, 48, 124, 255), top = new Color32(150, 108, 220, 255);
                b.Polygon(faceA, new Vector2(2.7f, 0.58f), new Vector2(2.9f, 0.5f), new Vector2(2.9f, 0.78f), new Vector2(2.7f, 0.86f));
                b.Polygon(faceB, new Vector2(2.9f, 0.5f), new Vector2(3.1f, 0.58f), new Vector2(3.1f, 0.86f), new Vector2(2.9f, 0.78f));
                b.Polygon(top, new Vector2(2.7f, 0.86f), new Vector2(2.9f, 0.78f), new Vector2(3.1f, 0.86f), new Vector2(2.9f, 0.94f));
                b.Rect(2.89f, 0.5f, 2.91f, 0.78f, edge);
                b.Rect(2.7f, 0.58f, 2.72f, 0.86f, edge); b.Rect(3.09f, 0.58f, 3.11f, 0.86f, edge);
            }
            Desk(b, p, 3.7f, -1f);
            b.Panel(1.98f, 0.11f, 2.38f, 0.17f, 0.03f, p.Wood);
            Plant(b, p, 2.18f, 0.6f);
        }

        // ---- Marketing: billboards, a hologram advert, a mood board ----

        private static void Poster(Builder b, Palette p, float x, float y, float w, float h, Color32 field, int motif)
        {
            b.Panel(x, y, x + w, y + h, 0.02f, field);
            Color32 mark = motif % 2 == 0 ? p.Paper : Ink;
            if (motif % 3 == 0) Octagon(b, x + w * 0.5f, y + h * 0.58f, Mathf.Min(w, h) * 0.24f, mark);
            else if (motif % 3 == 1) b.Polygon(mark, new Vector2(x + w * 0.2f, y + h * 0.25f), new Vector2(x + w * 0.8f, y + h * 0.25f), new Vector2(x + w * 0.5f, y + h * 0.8f));
            else b.Rect(x + w * 0.2f, y + h * 0.3f, x + w * 0.8f, y + h * 0.7f, mark);
            b.Rect(x + w * 0.15f, y + 0.035f, x + w * 0.85f, y + 0.06f, mark);
        }

        /// <summary>1: three posters on the wall and a projector throwing a rotating advert above a desk.</summary>
        private static void AdBillboards(Builder b, Palette p)
        {
            Color32 pink = new Color32(255, 90, 170, 255), gold = new Color32(255, 196, 80, 255), mint = new Color32(110, 226, 190, 255);
            Poster(b, p, 0.2f, 0.62f, 0.4f, 0.44f, pink, 0);
            Poster(b, p, 0.68f, 0.62f, 0.4f, 0.44f, gold, 1);
            Desk(b, p, 0.2f, 1f);
            b.Panel(2.12f, 0.11f, 2.66f, 0.3f, 0.05f, p.Desk);
            b.Rect(2.34f, 0.3f, 2.44f, 0.36f, Ink);
            Beam(b, p, pink, 2.39f, 0.36f, 0.62f, 0.34f);
            if (p.LightsOn)
            {
                // The advert: a starburst of eight spikes.
                Vector2 c = new Vector2(2.39f, 0.84f);
                b.Polygon(pink, new Vector2(c.x, c.y + 0.32f), new Vector2(c.x + 0.07f, c.y + 0.07f), new Vector2(c.x + 0.28f, c.y), new Vector2(c.x + 0.07f, c.y - 0.07f),
                          new Vector2(c.x, c.y - 0.32f), new Vector2(c.x - 0.07f, c.y - 0.07f), new Vector2(c.x - 0.28f, c.y), new Vector2(c.x - 0.07f, c.y + 0.07f));
                Octagon(b, c.x, c.y, 0.09f, gold);
            }
            Poster(b, p, 2.9f, 0.58f, 0.46f, 0.5f, mint, 2);
            Poster(b, p, 3.4f, 0.58f, 0.46f, 0.5f, pink, 3);
            Desk(b, p, 3.66f, -1f);
        }

        /// <summary>2: a board of notes and a bar chart on a presentation screen, a megaphone.</summary>
        private static void MoodBoard(Builder b, Palette p)
        {
            b.Panel(0.16f, 0.58f, 1.1f, 1.04f, 0.03f, p.Wood);
            Color32[] notes = { new Color32(255, 214, 90, 255), new Color32(255, 130, 180, 255), new Color32(130, 226, 200, 255), new Color32(190, 160, 255, 255) };
            for (int i = 0; i < 6; i++)
            {
                float x = 0.22f + (i % 3) * 0.3f, y = 0.64f + (i / 3) * 0.2f + (i % 2) * 0.02f;
                b.Panel(x, y, x + 0.24f, y + 0.16f, 0.01f, notes[i % 4]);
                b.Rect(x + 0.04f, y + 0.09f, x + 0.19f, y + 0.105f, Ink);
                b.Rect(x + 0.04f, y + 0.04f, x + 0.13f, y + 0.055f, Ink);
            }
            b.Panel(2.0f, 0.54f, 3.2f, 1.06f, 0.03f, p.Glass);
            if (p.LightsOn)
            {
                float[] bars = { 0.12f, 0.2f, 0.17f, 0.3f, 0.38f };
                Color32[] cols = { p.Screen, p.Glow, notes[1], notes[0], notes[2] };
                for (int i = 0; i < bars.Length; i++) b.Rect(2.12f + i * 0.21f, 0.6f, 2.28f + i * 0.21f, 0.6f + bars[i], cols[i]);
                b.Rect(2.1f, 0.58f, 3.12f, 0.6f, p.Paper);
            }
            else b.Rect(2.1f, 0.58f, 3.12f, 0.6f, p.Wainscot);
            Desk(b, p, 3.66f, -1f);
            // A megaphone on a stand.
            b.Rect(3.32f, 0.11f, 3.35f, 0.4f, Ink);
            b.Polygon(Ink, new Vector2(3.22f, 0.4f), new Vector2(3.42f, 0.4f), new Vector2(3.46f, 0.7f), new Vector2(3.18f, 0.7f));
            b.Polygon(HazardOrange, new Vector2(3.24f, 0.42f), new Vector2(3.4f, 0.42f), new Vector2(3.43f, 0.67f), new Vector2(3.21f, 0.67f));
        }

        // ---- Laboratory ----

        private static void Flask(Builder b, Palette p, float x, float y, float size, Color32 liquid)
        {
            b.Polygon(Ink, new Vector2(x - 0.025f * size - Line, y + 0.2f * size), new Vector2(x + 0.025f * size + Line, y + 0.2f * size), new Vector2(x + 0.13f * size + Line, y - Line), new Vector2(x - 0.13f * size - Line, y - Line));
            b.Polygon(p.Paper, new Vector2(x - 0.025f * size, y + 0.19f * size), new Vector2(x + 0.025f * size, y + 0.19f * size), new Vector2(x + 0.115f * size, y), new Vector2(x - 0.115f * size, y));
            b.Polygon(liquid, new Vector2(x - 0.07f * size, y + 0.02f), new Vector2(x + 0.07f * size, y + 0.02f), new Vector2(x + 0.1f * size, y), new Vector2(x - 0.1f * size, y), new Vector2(x - 0.07f * size, y + 0.02f));
            b.Rect(x - 0.095f * size, y, x + 0.095f * size, y + 0.07f * size, liquid);
        }

        /// <summary>1: a bench of glowing flasks beside a tall reactor tube and a sampling arm.</summary>
        private static void ReactorBench(Builder b, Palette p)
        {
            Color32 acid = On(p, new Color32(150, 255, 120, 255)), violet = On(p, new Color32(190, 140, 255, 255)), amber = On(p, new Color32(255, 190, 70, 255));
            b.Panel(0.12f, 0.11f, 1.14f, 0.44f, 0.03f, p.Desk);
            b.Rect(0.18f, 0.44f, 1.08f, 0.47f, p.Trim);
            Flask(b, p, 0.3f, 0.47f, 1f, acid); Flask(b, p, 0.58f, 0.47f, 1.3f, violet); Flask(b, p, 0.88f, 0.47f, 0.9f, amber);
            b.Panel(0.22f, 0.8f, 1.04f, 1.04f, 0.03f, p.Glass);
            if (p.LightsOn) { b.Rect(0.3f, 0.9f, 0.6f, 0.93f, p.Screen); b.Rect(0.3f, 0.84f, 0.8f, 0.87f, p.Glow); b.Rect(0.3f, 0.96f, 0.5f, 0.99f, p.Glow); }
            // The reactor: a glass tube with a lit column, caps, and bubbles.
            b.Panel(2.1f, 0.11f, 2.8f, 0.24f, 0.04f, p.Wainscot);
            b.Panel(2.3f, 0.24f, 2.6f, 1.0f, 0.1f, p.Glass);
            b.Rect(2.34f, 0.28f, 2.56f, 0.9f, acid);
            if (p.LightsOn) for (int i = 0; i < 5; i++) Octagon(b, 2.4f + (i % 2) * 0.1f, 0.4f + i * 0.14f, 0.025f, p.Paper);
            b.Panel(2.26f, 0.98f, 2.64f, 1.06f, 0.03f, SteelGrey);
            // The arm.
            b.Panel(3.06f, 0.11f, 3.4f, 0.22f, 0.03f, p.Wainscot);
            b.Panel(3.16f, 0.22f, 3.26f, 0.62f, 0.02f, SteelGrey);
            Octagon(b, 3.21f, 0.65f, 0.07f, SteelGrey);
            b.Polygon(Ink, new Vector2(3.16f, 0.68f), new Vector2(3.26f, 0.72f), new Vector2(3.6f, 0.52f), new Vector2(3.52f, 0.46f));
            b.Polygon(SteelGrey, new Vector2(3.18f, 0.69f), new Vector2(3.25f, 0.71f), new Vector2(3.57f, 0.52f), new Vector2(3.53f, 0.49f));
            Flask(b, p, 3.62f, 0.2f, 0.9f, violet);
        }

        /// <summary>2: a spinning DNA helix hologram, an analyser and a shelf of specimen jars.</summary>
        private static void Analyser(Builder b, Palette p)
        {
            b.Panel(0.14f, 0.3f, 1.1f, 0.34f, 0.01f, p.Wood);
            b.Panel(0.14f, 0.62f, 1.1f, 0.66f, 0.01f, p.Wood);
            Color32[] jar = { On(p, new Color32(150, 255, 120, 255)), On(p, new Color32(255, 130, 180, 255)), On(p, new Color32(110, 200, 255, 255)), On(p, new Color32(255, 214, 90, 255)) };
            for (int shelf = 0; shelf < 2; shelf++)
                for (int i = 0; i < 4; i++)
                {
                    float x = 0.22f + i * 0.23f, y = shelf == 0 ? 0.34f : 0.66f;
                    b.Panel(x, y, x + 0.16f, y + 0.2f, 0.04f, p.Paper);
                    b.Rect(x + 0.02f, y + 0.02f, x + 0.14f, y + 0.12f, jar[(i + shelf) % 4]);
                    b.Rect(x + 0.04f, y + 0.2f, x + 0.12f, y + 0.23f, Ink);
                }
            b.Rect(0.14f, 0.11f, 1.1f, 0.3f, p.Wainscot);
            // A bench analyser: a box with a drawer and a display.
            b.Panel(2.0f, 0.11f, 2.9f, 0.5f, 0.04f, p.Desk);
            b.Panel(2.1f, 0.2f, 2.5f, 0.42f, 0.02f, p.Glass);
            Octagon(b, 2.3f, 0.31f, 0.07f, On(p, p.Screen));
            b.Rect(2.6f, 0.34f, 2.82f, 0.4f, Ink); Octagon(b, 2.7f, 0.25f, 0.03f, On(p, p.Glow));
            Display(b, p, 2.06f, 0.6f, 2.8f, 0.92f);
            // The helix, in front of a dark panel.
            b.Panel(3.14f, 0.2f, 3.84f, 1.06f, 0.05f, p.Glass);
            if (!p.LightsOn) return;
            Color32 a = new Color32(110, 255, 190, 255), c = new Color32(255, 130, 180, 255);
            for (int i = 0; i < 9; i++)
            {
                float y = 0.3f + i * 0.085f, s = Mathf.Sin(i * 0.78f) * 0.19f, cx = 3.49f;
                b.Rect(cx - Mathf.Abs(s), y + 0.015f, cx + Mathf.Abs(s), y + 0.03f, p.Glow);
                Octagon(b, cx + s, y + 0.02f, 0.04f, a); Octagon(b, cx - s, y + 0.02f, 0.04f, c);
            }
        }

        // ---- Medical devices ----

        /// <summary>1: a prosthetic arm on the bench and a bioprinter with an organ in its window.</summary>
        private static void ProstheticBench(Builder b, Palette p)
        {
            Color32 red = new Color32(255, 110, 120, 255);
            b.Panel(0.12f, 0.11f, 1.14f, 0.4f, 0.03f, p.Desk);
            b.Rect(0.18f, 0.4f, 1.08f, 0.43f, p.Trim);
            // Forearm, wrist, hand with four fingers.
            b.Panel(0.22f, 0.43f, 0.7f, 0.56f, 0.05f, SteelGrey);
            b.Rect(0.3f, 0.47f, 0.62f, 0.5f, On(p, p.Screen));
            Octagon(b, 0.72f, 0.5f, 0.08f, p.Paper);
            for (int i = 0; i < 4; i++) b.Panel(0.78f + i * 0.07f, 0.46f + (i % 2) * 0.01f, 0.84f + i * 0.07f, 0.5f + 0.045f * (i == 1 || i == 2 ? 2 : 1) + 0.04f, 0.015f, SteelGrey);
            b.Panel(0.22f, 0.7f, 1.04f, 1.04f, 0.03f, p.Glass);
            if (p.LightsOn) { b.Rect(0.28f, 0.88f, 0.4f, 0.9f, red); b.Polygon(red, new Vector2(0.4f, 0.88f), new Vector2(0.48f, 0.98f), new Vector2(0.54f, 0.78f), new Vector2(0.62f, 0.9f), new Vector2(0.9f, 0.9f), new Vector2(0.9f, 0.88f), new Vector2(0.62f, 0.88f), new Vector2(0.54f, 0.8f), new Vector2(0.48f, 0.95f), new Vector2(0.4f, 0.86f)); }
            // Bioprinter cabinet.
            b.Panel(2.1f, 0.11f, 3.0f, 1.0f, 0.06f, p.Desk);
            b.Panel(2.22f, 0.4f, 2.88f, 0.88f, 0.05f, p.Glass);
            if (p.LightsOn)
            {
                b.Polygon(red, new Vector2(2.4f, 0.5f), new Vector2(2.62f, 0.46f), new Vector2(2.74f, 0.58f), new Vector2(2.68f, 0.72f), new Vector2(2.52f, 0.8f), new Vector2(2.4f, 0.7f), new Vector2(2.34f, 0.58f));
                b.Rect(2.56f, 0.82f, 2.6f, 0.88f, p.Paper);
            }
            Octagon(b, 2.4f, 0.28f, 0.06f, On(p, p.Screen)); Octagon(b, 2.6f, 0.28f, 0.06f, On(p, p.Glow));
            Display(b, p, 3.2f, 0.7f, 3.86f, 1.02f);
            Desk(b, p, 3.66f, -1f);
        }

        /// <summary>2: a scanning ring over a patient bed and a heart monitor on the wall.</summary>
        private static void ScanRing(Builder b, Palette p)
        {
            b.Panel(0.22f, 0.66f, 1.04f, 1.04f, 0.04f, p.Glass);
            if (p.LightsOn)
            {
                Color32 beat = new Color32(120, 255, 170, 255);
                b.Rect(0.28f, 0.82f, 0.42f, 0.84f, beat); b.Polygon(beat, new Vector2(0.42f, 0.82f), new Vector2(0.48f, 0.98f), new Vector2(0.52f, 0.7f), new Vector2(0.56f, 0.84f), new Vector2(0.52f, 0.82f), new Vector2(0.5f, 0.78f), new Vector2(0.48f, 0.9f));
                b.Rect(0.56f, 0.82f, 0.74f, 0.84f, beat);
                b.Polygon(beat, new Vector2(0.74f, 0.82f), new Vector2(0.8f, 0.96f), new Vector2(0.84f, 0.7f), new Vector2(0.88f, 0.84f), new Vector2(0.84f, 0.82f), new Vector2(0.82f, 0.78f), new Vector2(0.8f, 0.88f));
                b.Rect(0.88f, 0.82f, 0.98f, 0.84f, beat);
            }
            Desk(b, p, 0.16f, 1f);
            // The bed and the ring.
            b.Panel(2.0f, 0.3f, 3.8f, 0.4f, 0.03f, p.Trim);
            b.Rect(2.4f, 0.11f, 2.5f, 0.3f, Ink); b.Rect(3.3f, 0.11f, 3.4f, 0.3f, Ink);
            b.Panel(2.2f, 0.4f, 2.56f, 0.46f, 0.02f, p.Wainscot);
            Octagon(b, 3.0f, 0.62f, 0.5f * 0.82f, Ink);
            Octagon(b, 3.0f, 0.62f, 0.5f * 0.82f - Line, SteelGrey);
            Octagon(b, 3.0f, 0.62f, 0.27f, p.Glass);
            Octagon(b, 3.0f, 0.62f, 0.2f, On(p, new Color32(120, 210, 255, 255)));
            Octagon(b, 3.0f, 0.62f, 0.1f, p.Glass);
            b.Panel(3.44f, 0.72f, 3.8f, 0.9f, 0.03f, p.Glass);
            if (p.LightsOn) b.Rect(3.5f, 0.8f, 3.74f, 0.83f, p.Screen);
        }

        // ---- Automotive ----

        /// <summary>1: a hover car on a lift, its thrusters glowing underneath.</summary>
        private static void HoverCar(Builder b, Palette p)
        {
            Color32 body = new Color32(238, 92, 70, 255);
            Desk(b, p, 0.2f, 1f);
            Display(b, p, 0.26f, 0.7f, 0.92f, 1.02f);
            b.Panel(2.0f, 0.11f, 3.9f, 0.25f, 0.04f, p.Wainscot);
            for (int i = 0; i < 9; i++) b.Rect(2.08f + i * 0.2f, 0.11f, 2.18f + i * 0.2f, 0.25f, i % 2 == 0 ? HazardOrange : Ink);
            // The lift posts, then the car: a low wedge with a glass canopy and no wheels.
            b.Rect(2.2f, 0.25f, 2.26f, 0.5f, Ink); b.Rect(3.64f, 0.25f, 3.7f, 0.5f, Ink);
            if (p.LightsOn) { b.Polygon(new Color32(255, 214, 120, 255), new Vector2(2.58f, 0.35f), new Vector2(2.86f, 0.35f), new Vector2(2.9f, 0.28f), new Vector2(2.54f, 0.28f)); b.Polygon(new Color32(255, 214, 120, 255), new Vector2(3.1f, 0.35f), new Vector2(3.38f, 0.35f), new Vector2(3.42f, 0.28f), new Vector2(3.06f, 0.28f)); }
            b.Polygon(Ink, new Vector2(2.14f, 0.5f), new Vector2(3.8f, 0.5f), new Vector2(3.86f, 0.6f), new Vector2(3.6f, 0.72f), new Vector2(3.36f, 0.98f), new Vector2(2.78f, 0.98f), new Vector2(2.5f, 0.72f), new Vector2(2.1f, 0.6f));
            b.Polygon(body, new Vector2(2.2f, 0.53f), new Vector2(3.74f, 0.53f), new Vector2(3.79f, 0.6f), new Vector2(3.57f, 0.7f), new Vector2(2.53f, 0.7f), new Vector2(2.23f, 0.6f));
            b.Polygon(p.Glass, new Vector2(2.6f, 0.72f), new Vector2(3.5f, 0.72f), new Vector2(3.3f, 0.93f), new Vector2(2.82f, 0.93f));
            b.Rect(3.04f, 0.72f, 3.07f, 0.93f, Ink);
            b.Rect(2.36f, 0.58f, 3.0f, 0.6f, p.Paper);
            Octagon(b, 2.4f, 0.5f, 0.045f, On(p, new Color32(120, 220, 255, 255))); Octagon(b, 3.6f, 0.5f, 0.045f, On(p, new Color32(120, 220, 255, 255)));
        }

        /// <summary>2: battery packs on a rack, a thruster ring on a stand, a diagnostic screen.</summary>
        private static void PartsRack(Builder b, Palette p)
        {
            Desk(b, p, 0.2f, 1f);
            Display(b, p, 0.26f, 0.7f, 0.92f, 1.02f);
            b.Rect(2.0f, 0.11f, 2.05f, 1.0f, Ink); b.Rect(3.0f, 0.11f, 3.05f, 1.0f, Ink);
            for (int shelf = 0; shelf < 3; shelf++)
            {
                float y = 0.3f + shelf * 0.3f;
                b.Panel(1.96f, y, 3.08f, y + 0.04f, 0.01f, SteelGrey);
                for (int i = 0; i < 3; i++)
                {
                    float x = 2.1f + i * 0.31f;
                    b.Panel(x, y + 0.04f, x + 0.26f, y + 0.24f, 0.03f, p.Wainscot);
                    b.Rect(x + 0.04f, y + 0.12f, x + 0.22f, y + 0.15f, On(p, shelf == 1 ? HazardOrange : p.Screen));
                    b.Rect(x + 0.1f, y + 0.24f, x + 0.16f, y + 0.27f, Ink);
                }
            }
            // The ring, standing on its edge.
            b.Rect(3.52f, 0.11f, 3.58f, 0.38f, Ink);
            b.Panel(3.38f, 0.11f, 3.72f, 0.18f, 0.03f, p.Desk);
            Octagon(b, 3.55f, 0.62f, 0.27f, Ink);
            Octagon(b, 3.55f, 0.62f, 0.23f, SteelGrey);
            Octagon(b, 3.55f, 0.62f, 0.15f, Ink);
            Octagon(b, 3.55f, 0.62f, 0.1f, On(p, new Color32(120, 220, 255, 255)));
        }
    }
}
