using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>What a room looks like right now; the small office draws each one differently.</summary>
    public enum CelState
    {
        Occupied,
        Vacant,
        Warned,
        MovingOut,
        Unreachable,
    }

    /// <summary>
    /// The cel-shaded small office, seen from the side: flat polygons with dark outlines, in one of
    /// six interiors that the tenant brings. Lit while somebody is in, shaded down when nobody is.
    /// One mesh per interior, state, light and width and one material for all of them, so the number
    /// of offices adds draw objects but no materials or meshes.
    /// </summary>
    public static partial class CelOffice
    {
        public const string BlueprintId = "room.office_small";
        public const int Interiors = 6;
        /// <summary>The cell the drawn door stands in.</summary>
        public const int DoorColumn = 1;

        private const float Line = 0.028f;
        /// <summary>Each shape sits this much nearer the camera than the one before it.</summary>
        private const float Step = 0.0002f;

        private struct Palette
        {
            public Color32 Ceiling, Wall, Wainscot, Floor, Trim, Lamp, Glass, Glow, Desk, Screen, Door, Plant, Wood, Paper;
            public bool Furnished, LightsOn;
        }

        private static readonly Color32 Ink = new Color32(24, 28, 40, 255);

        [AutoStaticsCleanup]
        private static readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();
        [AutoStaticsCleanup]
        private static Material _material;

        private static Material SharedMaterial
        {
            get
            {
                // The shader lives in a Resources folder so that a player build keeps it.
                if (_material == null) _material = new Material(Resources.Load<Shader>("CelRoom")) { name = "Cel room" };
                return _material;
            }
        }

        /// <summary>A new office body. Its origin is the room's left end at floor level.</summary>
        public static GameObject Create(Transform parent, int column, int floor, float z, Mesh mesh)
        {
            var go = new GameObject("Body");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(column * WorldSpace.CellSize, WorldSpace.FloorY(floor), z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = SharedMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>
        /// The picture for a room as it is now. Vacant and unreachable rooms are bare and look the
        /// same whatever interior they had. A let room with no interior (from a save made before
        /// there were any) shows the first one.
        /// </summary>
        public static Mesh MeshFor(int interior, CelState state, bool occupantsPresent, int width, float height)
        {
            bool bare = state == CelState.Vacant || state == CelState.Unreachable;
            int style = bare ? 0 : Mathf.Clamp(interior, 1, Interiors);
            bool lit = !bare && occupantsPresent;
            int key = ((width * 8 + style) * 8 + (int)state) * 2 + (lit ? 1 : 0);
            Mesh mesh;
            if (Meshes.TryGetValue(key, out mesh) && mesh != null) return mesh;

            mesh = Build(style, state, lit, width, height).ToMesh("Cel office " + style + " " + state + (lit ? " lit " : " dim ") + width);
            Meshes[key] = mesh;
            return mesh;
        }

        private static Palette PaletteFor(CelState state)
        {
            var p = new Palette
            {
                Ceiling = new Color32(196, 232, 244, 255), Wall = new Color32(112, 168, 214, 255), Wainscot = new Color32(74, 118, 170, 255),
                Floor = new Color32(54, 74, 104, 255), Trim = new Color32(236, 248, 252, 255), Lamp = new Color32(255, 250, 214, 255),
                Glass = new Color32(30, 40, 78, 255), Glow = new Color32(130, 214, 232, 255), Desk = new Color32(214, 222, 230, 255),
                Screen = new Color32(92, 240, 220, 255), Door = new Color32(168, 186, 204, 255), Plant = new Color32(86, 178, 112, 255),
                Wood = new Color32(172, 130, 92, 255), Paper = new Color32(240, 244, 248, 255), Furnished = true, LightsOn = true,
            };
            switch (state)
            {
                case CelState.Vacant:
                    p.Ceiling = new Color32(104, 108, 116, 255); p.Wall = new Color32(84, 88, 98, 255); p.Wainscot = new Color32(66, 70, 80, 255);
                    p.Floor = new Color32(48, 50, 58, 255); p.Trim = new Color32(120, 124, 132, 255); p.Lamp = new Color32(128, 130, 134, 255);
                    p.Glass = new Color32(36, 40, 56, 255); p.Glow = new Color32(80, 92, 112, 255); p.Door = new Color32(100, 104, 114, 255);
                    p.Furnished = false; p.LightsOn = false;
                    break;
                case CelState.Warned:
                    p.Ceiling = new Color32(255, 240, 150, 255); p.Wall = new Color32(240, 212, 56, 255); p.Wainscot = new Color32(196, 164, 34, 255);
                    p.Floor = new Color32(116, 96, 30, 255); p.Door = new Color32(250, 226, 130, 255);
                    break;
                case CelState.MovingOut:
                    p.Ceiling = new Color32(255, 196, 120, 255); p.Wall = new Color32(232, 138, 40, 255); p.Wainscot = new Color32(182, 100, 26, 255);
                    p.Floor = new Color32(108, 62, 24, 255); p.Door = new Color32(248, 176, 100, 255);
                    break;
                case CelState.Unreachable:
                    p.Ceiling = new Color32(176, 72, 72, 255); p.Wall = new Color32(146, 42, 46, 255); p.Wainscot = new Color32(112, 30, 36, 255);
                    p.Floor = new Color32(66, 22, 28, 255); p.Lamp = new Color32(150, 110, 110, 255); p.Glow = new Color32(150, 100, 110, 255);
                    p.Door = new Color32(170, 100, 104, 255); p.Furnished = false; p.LightsOn = false;
                    break;
            }
            return p;
        }

        private static Builder Build(int style, CelState state, bool lit, int width, float height)
        {
            Palette p = PaletteFor(state);
            var b = new Builder();
            Color32 rail = p.Trim;
            if (p.Furnished && !lit)
            {
                // Nobody in: everything shaded down, lamps and screens off. A tenant in trouble is
                // shaded less and keeps a bright rail, so its yellow or orange still reads.
                bool alarmed = state == CelState.Warned || state == CelState.MovingOut;
                b.Shade = alarmed ? new Color(0.66f, 0.62f, 0.62f) : new Color(0.44f, 0.48f, 0.62f);
                if (alarmed) rail = p.Wall;
                p.LightsOn = false;
                p.Lamp = new Color32(120, 128, 140, 255);
                p.Screen = new Color32(52, 66, 90, 255);
            }

            const float inset = 0.04f;
            float left = inset, right = width * WorldSpace.CellSize - inset, top = height;
            float inner = left + Line, innerRight = right - Line, ceiling = top - Line;

            // Shell: outline, then the wall in three flat bands and the floor strip.
            b.Rect(left, 0f, right, top, Ink);
            b.Rect(inner, Line, innerRight, ceiling, p.Wall);
            b.Rect(inner, ceiling - 0.2f, innerRight, ceiling, p.Ceiling);
            b.Rect(inner, Line, innerRight, 0.42f, p.Wainscot);
            if (p.Furnished && !lit && (state == CelState.Warned || state == CelState.MovingOut))
                b.Unshaded(inner, 0.42f, innerRight, 0.42f + Line * 1.6f, rail);
            else b.Rect(inner, 0.42f, innerRight, 0.42f + Line * 0.8f, rail);
            b.Rect(inner, Line, innerRight, 0.11f, p.Floor);

            // Ceiling light strips with chamfered ends.
            for (float x = 0.28f; x + 0.8f <= right - 0.1f; x += 1.3f)
                b.Panel(x, ceiling - 0.1f, x + 0.8f, ceiling - 0.04f, 0.03f, p.Lamp);

            // The drawn interiors are laid out for the four-cell office.
            switch (style)
            {
                case 0: Bare(b, p, right); break;
                case 1: OpenDesks(b, p, right); break;
                case 2: MeetingRoom(b, p); break;
                case 3: Reception(b, p); break;
                case 4: ScreensAndServers(b, p); break;
                case 5: Filing(b, p); break;
                default: Lounge(b, p); break;
            }

            Door(b, p);
            return b;
        }

        private static void Door(Builder b, Palette p)
        {
            float x = (DoorColumn + 0.5f) * WorldSpace.CellSize;
            b.Panel(x - 0.27f, 0f, x + 0.27f, 1.0f, 0.09f, p.Trim);
            b.Panel(x - 0.2f, 0.02f, x + 0.2f, 0.92f, 0.06f, p.Door);
            b.Panel(x - 0.11f, 0.62f, x + 0.11f, 0.8f, 0.05f, p.Glass);
            b.Rect(x - Line * 0.5f, 0.04f, x + Line * 0.5f, 0.58f, Ink);
            b.Rect(x + 0.06f, 0.44f, x + 0.12f, 0.48f, Ink);
        }

        // ---- The six interiors. Left of the door: x 0.1 to 1.15. Right of it: x 1.9 to 3.9. ----

        private static void Bare(Builder b, Palette p, float right)
        {
            Viewport(b, p, 2.12f, right - 0.2f, 0.72f, 1.07f);
            b.Panel(0.26f, 0.7f, 0.92f, 1.02f, 0.05f, p.Glass);
        }

        /// <summary>1: a row of desks under one long viewport.</summary>
        private static void OpenDesks(Builder b, Palette p, float right)
        {
            Viewport(b, p, 2.12f, right - 0.2f, 0.72f, 1.07f);
            Display(b, p, 0.26f, 0.7f, 0.92f, 1.02f);
            Desk(b, p, 0.2f, 1f);
            Desk(b, p, 2.08f, 1f);
            Desk(b, p, 3.66f, -1f);
        }

        /// <summary>2: a long meeting table under a big whiteboard, one desk, a porthole.</summary>
        private static void MeetingRoom(Builder b, Palette p)
        {
            Octagon(b, 0.58f, 0.87f, 0.17f, p.Trim);
            Octagon(b, 0.58f, 0.87f, 0.12f, p.Glass);
            Desk(b, p, 0.2f, 1f);

            b.Panel(2.14f, 0.66f, 3.66f, 1.07f, 0.03f, p.Paper);
            b.Rect(2.26f, 0.76f, 2.38f, 0.86f, p.Wainscot);
            b.Rect(2.46f, 0.76f, 2.58f, 0.94f, p.Wainscot);
            b.Rect(2.66f, 0.76f, 2.78f, 1.0f, p.Wainscot);
            b.Rect(2.98f, 0.95f, 3.52f, 0.98f, Ink);
            b.Rect(2.98f, 0.85f, 3.4f, 0.88f, Ink);
            b.Rect(2.98f, 0.75f, 3.46f, 0.78f, Ink);

            Chair(b, p, 2.02f, 1f);
            Chair(b, p, 3.82f, -1f);
            b.Panel(2.42f, 0.24f, 2.6f, 0.56f, 0.05f, p.Wainscot);
            b.Panel(3.2f, 0.24f, 3.38f, 0.56f, 0.05f, p.Wainscot);
            b.Rect(2.5f, 0.11f, 2.58f, 0.34f, Ink);
            b.Rect(3.22f, 0.11f, 3.3f, 0.34f, Ink);
            b.Panel(2.24f, 0.34f, 3.58f, 0.43f, 0.04f, p.Wood);
        }

        /// <summary>3: waiting chairs, plants, a front desk under the firm's sign, a tall window.</summary>
        private static void Reception(Builder b, Palette p)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = 0.36f + i * 0.27f;
                b.Panel(x, 0.3f, x + 0.19f, 0.54f, 0.05f, p.Wood);
                b.Panel(x - 0.01f, 0.23f, x + 0.2f, 0.3f, 0.02f, p.Wood);
                b.Rect(x + 0.08f, 0.11f, x + 0.11f, 0.23f, Ink);
            }
            Plant(b, p, 0.19f, 0.75f);

            // The sign: a dark board with a ringed mark.
            b.Panel(2.06f, 0.68f, 3.12f, 1.06f, 0.08f, p.Glass);
            Octagon(b, 2.32f, 0.87f, 0.13f, p.Glow);
            Octagon(b, 2.32f, 0.87f, 0.06f, p.Glass);
            b.Rect(2.54f, 0.9f, 3.0f, 0.95f, p.Paper);
            b.Rect(2.54f, 0.8f, 2.86f, 0.84f, p.Glow);

            // Front desk, curved corners, with the receptionist's screen above it.
            Monitor(b, p, 2.66f, 0.55f);
            b.Panel(2.14f, 0.11f, 3.06f, 0.52f, 0.14f, p.Desk);
            b.Rect(2.2f, 0.36f, 3.0f, 0.4f, p.Wainscot);

            Viewport(b, p, 3.3f, 3.56f, 0.34f, 1.07f);
            Plant(b, p, 3.76f, 0.9f);
        }

        /// <summary>4: server racks with their lights and a wall of screens over one desk. No window.</summary>
        private static void ScreensAndServers(Builder b, Palette p)
        {
            Color32 casing = new Color32(44, 52, 74, 255);
            for (int rack = 0; rack < 3; rack++)
            {
                float x = 0.13f + rack * 0.33f;
                b.Panel(x, 0.11f, x + 0.26f, 1.02f, 0.03f, casing);
                for (int row = 0; row < 7; row++)
                {
                    float y = 0.2f + row * 0.11f;
                    b.Rect(x + 0.04f, y, x + 0.15f, y + 0.035f, p.Wainscot);
                    b.Rect(x + 0.18f, y, x + 0.215f, y + 0.035f, p.LightsOn ? ((row + rack) % 3 == 0 ? new Color32(255, 196, 80, 255) : p.Screen) : Ink);
                }
            }
            for (int column = 0; column < 3; column++)
                for (int row = 0; row < 2; row++)
                {
                    float x = 2.1f + column * 0.58f, y = 0.71f + row * 0.19f;
                    b.Panel(x, y, x + 0.48f, y + 0.13f, 0.02f, p.Screen);
                    b.Rect(x + 0.05f, y + 0.03f, x + 0.05f + 0.1f * ((column + row) % 3 + 1), y + 0.06f, p.Glass);
                }
            Desk(b, p, 2.5f, 1f);
        }

        /// <summary>5: desks among shelving and filing cabinets, two small windows.</summary>
        private static void Filing(Builder b, Palette p)
        {
            // Shelves of binders, floor to lamp.
            b.Panel(0.13f, 0.11f, 1.08f, 1.04f, 0.02f, p.Wood);
            Color32[] spines = { p.Paper, p.Glow, p.Wainscot, p.Desk };
            for (int shelf = 0; shelf < 3; shelf++)
            {
                float y = 0.18f + shelf * 0.29f;
                b.Rect(0.17f, y, 1.04f, y + 0.22f, Ink);
                for (int i = 0; i < 9; i++)
                {
                    if ((i + shelf * 2) % 7 == 3) continue;
                    float x = 0.19f + i * 0.093f;
                    b.Rect(x, y + 0.01f, x + 0.07f, y + ((i + shelf) % 3 == 0 ? 0.16f : 0.2f), spines[(i + shelf) % spines.Length]);
                }
            }

            Viewport(b, p, 2.12f, 2.46f, 0.74f, 1.05f);
            Viewport(b, p, 2.68f, 3.02f, 0.74f, 1.05f);
            Desk(b, p, 2.0f, 1f);
            Plant(b, p, 2.97f, 0.55f);
            // Two filing cabinets.
            for (int i = 0; i < 2; i++)
            {
                float x = 3.18f + i * 0.34f;
                b.Panel(x, 0.11f, x + 0.28f, 0.8f, 0.02f, p.Desk);
                for (int drawer = 0; drawer < 3; drawer++)
                {
                    float y = 0.17f + drawer * 0.21f;
                    b.Rect(x + 0.03f, y + 0.17f, x + 0.25f, y + 0.19f, Ink);
                    b.Rect(x + 0.09f, y + 0.1f, x + 0.19f, y + 0.125f, Ink);
                }
            }
        }

        /// <summary>6: a sofa to wait on and a round table to meet at, before a wide panorama.</summary>
        private static void Lounge(Builder b, Palette p)
        {
            Viewport(b, p, 1.96f, 3.86f, 0.5f, 1.07f);
            b.Rect(2.57f, 0.5f, 2.6f, 1.07f, Ink);
            b.Rect(3.21f, 0.5f, 3.24f, 1.07f, Ink);

            // A picture over the sofa.
            b.Panel(0.38f, 0.72f, 0.86f, 1.02f, 0.02f, p.Paper);
            b.Polygon(p.Plant, new Vector2(0.43f, 0.76f), new Vector2(0.73f, 0.76f), new Vector2(0.57f, 0.94f));
            Octagon(b, 0.75f, 0.93f, 0.05f, p.Wood);

            b.Panel(0.22f, 0.24f, 0.98f, 0.56f, 0.09f, p.Wood);
            b.Panel(0.14f, 0.16f, 0.28f, 0.44f, 0.05f, p.Wood);
            b.Panel(0.92f, 0.16f, 1.06f, 0.44f, 0.05f, p.Wood);
            b.Panel(0.3f, 0.2f, 0.9f, 0.32f, 0.03f, p.Desk);

            Chair(b, p, 2.12f, 1f);
            Chair(b, p, 3.14f, -1f);
            b.Rect(2.6f, 0.11f, 2.66f, 0.39f, Ink);
            b.Panel(2.36f, 0.39f, 2.9f, 0.45f, 0.03f, p.Desk);
            Plant(b, p, 3.56f, 1f);
        }

        // ---- Pieces ----

        /// <summary>A window on the night sky, a planet's limb in its lower left and a few stars.</summary>
        private static void Viewport(Builder b, Palette p, float x0, float x1, float y0, float y1)
        {
            b.Panel(x0, y0, x1, y1, 0.1f, p.Glass);
            float w = Mathf.Min(x1 - x0 - 0.04f, 0.6f), h = y1 - y0;
            b.Polygon(p.Glow, new Vector2(x0 + 0.02f, y0 + 0.02f), new Vector2(x0 + 0.02f + w, y0 + 0.02f), new Vector2(x0 + w * 0.82f, y0 + h * 0.26f),
                      new Vector2(x0 + w * 0.48f, y0 + h * 0.43f), new Vector2(x0 + 0.02f, y0 + h * 0.51f));
            float span = x1 - x0;
            foreach (var star in new[] { new Vector2(0.42f, 0.77f), new Vector2(0.62f, 0.34f), new Vector2(0.78f, 0.69f), new Vector2(0.88f, 0.2f) })
                b.Rect(x0 + span * star.x, y0 + h * star.y, x0 + span * star.x + 0.025f, y0 + h * star.y + 0.025f, p.Trim);
        }

        private static void Display(Builder b, Palette p, float x0, float y0, float x1, float y1)
        {
            b.Panel(x0, y0, x1, y1, 0.05f, p.Glass);
            if (!p.LightsOn) return;
            b.Rect(x0 + 0.07f, y0 + 0.22f, x0 + 0.46f, y0 + 0.25f, p.Screen);
            b.Rect(x0 + 0.07f, y0 + 0.14f, x0 + 0.36f, y0 + 0.17f, p.Glow);
            b.Rect(x0 + 0.07f, y0 + 0.06f, x0 + 0.54f, y0 + 0.09f, p.Glow);
        }

        private static void Octagon(Builder b, float x, float y, float r, Color32 colour)
        {
            float c = r * 0.42f;
            b.Polygon(colour, new Vector2(x - c, y - r), new Vector2(x + c, y - r), new Vector2(x + r, y - c), new Vector2(x + r, y + c),
                      new Vector2(x + c, y + r), new Vector2(x - c, y + r), new Vector2(x - r, y + c), new Vector2(x - r, y - c));
        }

        /// <summary>A potted plant centred on <paramref name="x"/>.</summary>
        private static void Plant(Builder b, Palette p, float x, float size)
        {
            Octagon(b, x, 0.11f + 0.36f * size, 0.14f * size + Line, Ink);
            Octagon(b, x, 0.11f + 0.36f * size, 0.14f * size, p.Plant);
            Octagon(b, x - 0.07f * size, 0.11f + 0.52f * size, 0.09f * size, p.Plant);
            Octagon(b, x + 0.06f * size, 0.11f + 0.57f * size, 0.08f * size, p.Plant);
            b.Panel(x - 0.08f * size, 0.11f, x + 0.08f * size, 0.11f + 0.2f * size, 0.02f, p.Wood);
        }

        /// <summary>A chair whose back is at <paramref name="x"/>, facing +1 to the right or -1 to the left.</summary>
        private static void Chair(Builder b, Palette p, float x, float facing)
        {
            b.Panel(Mathf.Min(x, x + facing * 0.09f), 0.24f, Mathf.Max(x, x + facing * 0.09f), 0.56f, 0.03f, p.Wainscot);
            b.Panel(Mathf.Min(x, x + facing * 0.24f), 0.24f, Mathf.Max(x, x + facing * 0.24f), 0.31f, 0.02f, p.Wainscot);
            b.Rect(x + facing * 0.12f - 0.02f, 0.11f, x + facing * 0.12f + 0.02f, 0.24f, Ink);
        }

        /// <summary>A screen on a short stand, standing on a surface at height <paramref name="y"/>.</summary>
        private static void Monitor(Builder b, Palette p, float x, float y)
        {
            b.Rect(x - 0.02f, y - 0.04f, x + 0.02f, y, Ink);
            b.Panel(x - 0.14f, y - 0.01f, x + 0.14f, y + 0.17f, 0.02f, p.Screen);
        }

        /// <summary>A desk with a screen and a chair. <paramref name="x"/> is the chair's end; facing is +1 to the right, -1 to the left.</summary>
        private static void Desk(Builder b, Palette p, float x, float facing)
        {
            Chair(b, p, x, facing);
            // Desk top and its far leg.
            float a0 = x + facing * 0.2f, a1 = x + facing * 0.8f;
            b.Panel(Mathf.Min(a0, a1), 0.37f, Mathf.Max(a0, a1), 0.45f, 0.02f, p.Desk);
            float leg = x + facing * 0.72f;
            b.Rect(leg - 0.025f, 0.11f, leg + 0.025f, 0.37f, Ink);
            Monitor(b, p, x + facing * 0.6f, 0.49f);
        }

        /// <summary>Flat polygons stacked in the order they are added.</summary>
        private sealed class Builder
        {
            /// <summary>Multiplies every colour added from now on: how an empty office is shaded down.</summary>
            public Color Shade = Color.white;

            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Color> _colours = new List<Color>();
            private readonly List<int> _triangles = new List<int>();
            private int _layer;

            /// <summary>A convex, or fan-friendly, polygon given in order round its edge.</summary>
            public void Polygon(Color32 colour, params Vector2[] points)
            {
                Color c = (Color)colour * Shade;
                // Vertex colours reach the shader as they are, so convert them here in a linear project.
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
                int first = _vertices.Count;
                float z = -Step * _layer++;
                for (int i = 0; i < points.Length; i++)
                {
                    _vertices.Add(new Vector3(points[i].x, points[i].y, z));
                    _colours.Add(c);
                }
                for (int i = 1; i + 1 < points.Length; i++)
                {
                    _triangles.Add(first);
                    _triangles.Add(first + i + 1);
                    _triangles.Add(first + i);
                }
            }

            public void Rect(float x0, float y0, float x1, float y1, Color32 colour)
            {
                Polygon(colour, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1));
            }

            /// <summary>A rectangle that keeps its full colour whatever the shade.</summary>
            public void Unshaded(float x0, float y0, float x1, float y1, Color32 colour)
            {
                Color shade = Shade;
                Shade = Color.white;
                Rect(x0, y0, x1, y1, colour);
                Shade = shade;
            }

            /// <summary>A shape with cut corners and a dark outline: the common form of the whole room.</summary>
            public void Panel(float x0, float y0, float x1, float y1, float corner, Color32 fill)
            {
                Chamfered(x0 - Line, Mathf.Max(0f, y0 - Line), x1 + Line, y1 + Line, corner + Line * 0.4f, Ink);
                Chamfered(x0, y0, x1, y1, corner, fill);
            }

            private void Chamfered(float x0, float y0, float x1, float y1, float corner, Color32 colour)
            {
                float c = Mathf.Min(corner, Mathf.Min(x1 - x0, y1 - y0) * 0.45f);
                Polygon(colour, new Vector2(x0 + c, y0), new Vector2(x1 - c, y0), new Vector2(x1, y0 + c), new Vector2(x1, y1 - c),
                        new Vector2(x1 - c, y1), new Vector2(x0 + c, y1), new Vector2(x0, y1 - c), new Vector2(x0, y0 + c));
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetColors(_colours);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
