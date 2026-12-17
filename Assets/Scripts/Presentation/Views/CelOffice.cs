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
    /// A first cel-shaded room, as a look test: a small office seen from the side, built from flat
    /// polygons with dark outlines. One mesh per state and width and one material for all of them,
    /// so the number of offices adds draw objects but no materials or meshes.
    /// </summary>
    public static partial class CelOffice
    {
        public const string BlueprintId = "room.office_small";

        private const float Line = 0.028f;
        /// <summary>Each shape sits this much nearer the camera than the one before it.</summary>
        private const float Step = 0.0004f;

        private struct Palette
        {
            public Color32 Ceiling, Wall, Wainscot, Floor, Trim, Lamp, Glass, Glow, Desk, Screen;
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
        public static GameObject Create(Transform parent, int column, int floor, int width, float height, float z, CelState state)
        {
            var go = new GameObject("Body");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(column * WorldSpace.CellSize, WorldSpace.FloorY(floor), z);
            go.AddComponent<MeshFilter>().sharedMesh = MeshFor(state, width, height);
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = SharedMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        public static void SetState(GameObject body, int width, float height, CelState state)
        {
            body.GetComponent<MeshFilter>().sharedMesh = MeshFor(state, width, height);
        }

        private static Palette PaletteFor(CelState state)
        {
            var p = new Palette
            {
                Ceiling = new Color32(196, 232, 244, 255), Wall = new Color32(112, 168, 214, 255), Wainscot = new Color32(74, 118, 170, 255),
                Floor = new Color32(54, 74, 104, 255), Trim = new Color32(236, 248, 252, 255), Lamp = new Color32(255, 250, 214, 255),
                Glass = new Color32(30, 40, 78, 255), Glow = new Color32(130, 214, 232, 255), Desk = new Color32(214, 222, 230, 255),
                Screen = new Color32(92, 240, 220, 255), Furnished = true, LightsOn = true,
            };
            switch (state)
            {
                case CelState.Vacant:
                    p.Ceiling = new Color32(104, 108, 116, 255); p.Wall = new Color32(84, 88, 98, 255); p.Wainscot = new Color32(66, 70, 80, 255);
                    p.Floor = new Color32(48, 50, 58, 255); p.Trim = new Color32(120, 124, 132, 255); p.Lamp = new Color32(128, 130, 134, 255);
                    p.Glass = new Color32(36, 40, 56, 255); p.Glow = new Color32(80, 92, 112, 255); p.Furnished = false; p.LightsOn = false;
                    break;
                case CelState.Warned:
                    p.Ceiling = new Color32(255, 240, 150, 255); p.Wall = new Color32(240, 212, 56, 255); p.Wainscot = new Color32(196, 164, 34, 255);
                    p.Floor = new Color32(116, 96, 30, 255);
                    break;
                case CelState.MovingOut:
                    p.Ceiling = new Color32(255, 196, 120, 255); p.Wall = new Color32(232, 138, 40, 255); p.Wainscot = new Color32(182, 100, 26, 255);
                    p.Floor = new Color32(108, 62, 24, 255);
                    break;
                case CelState.Unreachable:
                    p.Ceiling = new Color32(176, 72, 72, 255); p.Wall = new Color32(146, 42, 46, 255); p.Wainscot = new Color32(112, 30, 36, 255);
                    p.Floor = new Color32(66, 22, 28, 255); p.Lamp = new Color32(150, 110, 110, 255); p.Glow = new Color32(150, 100, 110, 255);
                    p.Furnished = false; p.LightsOn = false;
                    break;
            }
            return p;
        }

        private static Mesh MeshFor(CelState state, int width, float height)
        {
            int key = (int)state * 1000 + width;
            Mesh mesh;
            if (Meshes.TryGetValue(key, out mesh) && mesh != null) return mesh;

            Palette p = PaletteFor(state);
            var build = new Builder();
            const float inset = 0.04f;
            float left = inset, right = width * WorldSpace.CellSize - inset, top = height;
            float inner = left + Line, innerRight = right - Line, ceiling = top - Line;

            // Shell: outline, then the wall in three flat bands and the floor strip.
            build.Rect(left, 0f, right, top, Ink);
            build.Rect(inner, Line, innerRight, ceiling, p.Wall);
            build.Rect(inner, ceiling - 0.2f, innerRight, ceiling, p.Ceiling);
            build.Rect(inner, Line, innerRight, 0.42f, p.Wainscot);
            build.Rect(inner, 0.42f, innerRight, 0.42f + Line * 0.8f, p.Trim);
            build.Rect(inner, Line, innerRight, 0.11f, p.Floor);

            // Ceiling light strips with chamfered ends.
            for (float x = 0.28f; x + 0.8f <= right - 0.1f; x += 1.3f)
                build.Panel(x, ceiling - 0.1f, x + 0.8f, ceiling - 0.04f, 0.03f, p.Lamp);

            // One long viewport to the right of the door: a night sky, a planet's limb and a few stars.
            float from = 2.12f, to = right - 0.2f;
            build.Panel(from, 0.72f, to, 1.07f, 0.1f, p.Glass);
            build.Polygon(p.Glow, new Vector2(from + 0.02f, 0.74f), new Vector2(from + 0.62f, 0.74f), new Vector2(from + 0.5f, 0.81f),
                          new Vector2(from + 0.3f, 0.87f), new Vector2(from + 0.02f, 0.9f));
            foreach (var star in new[] { new Vector2(0.55f, 0.99f), new Vector2(0.92f, 0.84f), new Vector2(1.22f, 0.96f), new Vector2(1.4f, 0.79f) })
                if (from + star.x < to - 0.08f) build.Rect(from + star.x, star.y, from + star.x + 0.025f, star.y + 0.025f, p.Trim);
            build.Rect((from + to) * 0.5f - Line * 0.5f, 0.72f, (from + to) * 0.5f + Line * 0.5f, 1.07f, Ink);

            // A wall display left of the door.
            build.Panel(0.26f, 0.7f, 0.92f, 1.02f, 0.05f, p.Glass);
            if (p.LightsOn)
            {
                build.Rect(0.33f, 0.92f, 0.72f, 0.95f, p.Screen);
                build.Rect(0.33f, 0.84f, 0.62f, 0.87f, p.Glow);
                build.Rect(0.33f, 0.76f, 0.8f, 0.79f, p.Glow);
            }

            // Frame behind the door marker, which the view draws in front.
            float door = 1.5f * WorldSpace.CellSize;
            build.Panel(door - 0.29f, 0f, door + 0.29f, 1.03f, 0.08f, p.Trim);

            if (p.Furnished)
            {
                Desk(build, p, 0.2f, 1f);
                Desk(build, p, 2.08f, 1f);
                Desk(build, p, 3.66f, -1f);
            }

            mesh = build.ToMesh("Cel office " + state + " " + width);
            Meshes[key] = mesh;
            return mesh;
        }

        /// <summary>A desk with a screen and a chair. <paramref name="x"/> is the chair's end; facing is +1 to the right, -1 to the left.</summary>
        private static void Desk(Builder build, Palette p, float x, float facing)
        {
            System.Func<float, float, float> span = (a, b) => x + facing * a;
            // Chair back, seat and post.
            build.Panel(Mathf.Min(x, x + facing * 0.09f), 0.24f, Mathf.Max(x, x + facing * 0.09f), 0.56f, 0.03f, p.Wainscot);
            build.Panel(Mathf.Min(x, x + facing * 0.24f), 0.24f, Mathf.Max(x, x + facing * 0.24f), 0.31f, 0.02f, p.Wainscot);
            build.Rect(x + facing * 0.12f - 0.02f, 0.11f, x + facing * 0.12f + 0.02f, 0.24f, Ink);
            // Desk top and its far leg.
            float a0 = span(0.2f, 0f), a1 = span(0.8f, 0f);
            build.Panel(Mathf.Min(a0, a1), 0.37f, Mathf.Max(a0, a1), 0.45f, 0.02f, p.Desk);
            float leg = x + facing * 0.72f;
            build.Rect(leg - 0.025f, 0.11f, leg + 0.025f, 0.37f, Ink);
            // Screen on a short stand.
            float s0 = span(0.46f, 0f), s1 = span(0.74f, 0f), stand = x + facing * 0.6f;
            build.Rect(stand - 0.02f, 0.45f, stand + 0.02f, 0.49f, Ink);
            build.Panel(Mathf.Min(s0, s1), 0.48f, Mathf.Max(s0, s1), 0.66f, 0.02f, p.Screen);
        }

        /// <summary>Flat polygons stacked in the order they are added.</summary>
        private sealed class Builder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Color> _colours = new List<Color>();
            private readonly List<int> _triangles = new List<int>();
            private int _layer;

            /// <summary>A convex, or fan-friendly, polygon given in order round its edge.</summary>
            public void Polygon(Color32 colour, params Vector2[] points)
            {
                // Vertex colours reach the shader as they are, so convert them here in a linear project.
                Color c = colour;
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
