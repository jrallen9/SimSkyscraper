using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        /// <summary>
        /// Draws the people moving about inside rooms: flat figures with a dark outline, a few per room,
        /// all into one mesh that the caller rebuilds a dozen times a second. Nothing here is a scene
        /// object; a figure is a handful of polygons.
        /// </summary>
        public sealed class ActivityPainter
        {
            private readonly Builder _b = new Builder();
            private int _figures;

            /// <summary>The most figures one picture holds, so a very busy tower cannot make it heavy.</summary>
            public int MaxFigures = 1100;
            /// <summary>Where, in front of the rooms' pictures, the figures stand.</summary>
            public const float Z = 0.40f;

            private static readonly Color32[] Shirts =
            {
                new Color32(224, 112, 92, 255), new Color32(232, 184, 72, 255), new Color32(62, 172, 160, 255),
                new Color32(154, 114, 194, 255), new Color32(228, 231, 238, 255), new Color32(238, 138, 64, 255),
            };
            private static readonly Color32[] Skins =
            {
                new Color32(240, 200, 164, 255), new Color32(206, 148, 108, 255), new Color32(140, 94, 66, 255),
            };
            private static readonly Color32 Trousers = new Color32(60, 70, 104, 255);

            public int Figures { get { return _figures; } }

            public void Begin() { _b.Clear(); _figures = 0; }

            public void End(Mesh mesh) { _b.Fill(mesh); }

            /// <summary>
            /// Adds the figures of one room. People: workers present, residents at home, or the shop's patrons.
            /// Returns false when the room is not one that shows activity.
            /// </summary>
            public bool AddRoom(string blueprintId, int roomId, int column, int floor, int width, int people, bool active, float time)
            {
                Kind kind;
                if (!TryKind(blueprintId, out kind) || kind == Kind.Lobby || !active) return false;
                if (_figures >= MaxFigures) return false;
                _b.Offset = new Vector3(column, WorldSpace.FloorY(floor), Z);
                _b.Layer = 0;
                uint seed = (uint)roomId * 2654435761u;
                float w = width;

                if (kind == Kind.Office)
                {
                    int n = Mathf.Clamp(1 + people / 3, 1, 3);
                    for (int i = 0; i < n; i++)
                    {
                        float home = w * (i + 1) / (n + 1);
                        // The first worker now and then walks to the meeting table and back; the rest stay at their desks.
                        bool walker = i == 0;
                        Figure(home, walker ? 0.7f : 0f, 22f, seed, i, time, !walker, walker);
                    }
                }
                else if (kind == Kind.Apartment)
                {
                    int n = people >= 3 ? 2 : 1;
                    for (int i = 0; i < n; i++)
                        Figure(w * (i + 1) / (n + 1), 0.9f, 30f, seed, i, time, false, true);
                }
                else // food counter: staff behind the counter, patrons in front of it
                {
                    Figure(w * 0.18f, 0f, 1f, seed, 5, time, false, false);
                    int n = Mathf.Min(4, (people + 2) / 3);
                    for (int i = 0; i < n; i++)
                    {
                        float home = w * (0.38f + 0.52f * (i + 0.5f) / Mathf.Max(1, n));
                        bool seated = i % 2 == 1;
                        Figure(home, i == 0 ? 0.5f : 0f, 16f, seed, i, time, seated, i == 0);
                    }
                }
                return true;
            }

            /// <summary>
            /// One person. A stroller drifts between its place and an offset over a long loop, swinging
            /// its legs while it moves; everyone bobs a little so a still figure does not look frozen.
            /// </summary>
            private void Figure(float home, float stroll, float period, uint seed, int index, float time, bool seated, bool mayWalk)
            {
                if (_figures >= MaxFigures) return;
                _figures++;
                uint h = seed + (uint)index * 40503u + 12345u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                Color32 shirt = Shirts[h % (uint)Shirts.Length];
                Color32 skin = Skins[(h >> 8) % (uint)Skins.Length];
                float phase = ((h >> 12) & 1023) / 1023f;

                float x = home, move = 0f;
                bool walking = false;
                if (mayWalk && stroll > 0f)
                {
                    // Still for a while, walk out, stay, walk back.
                    float u = Mathf.Repeat(time / period + phase, 1f);
                    float t;
                    if (u < 0.35f) t = 0f;
                    else if (u < 0.45f) { t = (u - 0.35f) / 0.1f; walking = true; }
                    else if (u < 0.85f) t = 1f;
                    else if (u < 0.95f) { t = 1f - (u - 0.85f) / 0.1f; walking = true; }
                    else t = 0f;
                    t = t * t * (3f - 2f * t);
                    move = (index % 2 == 0 ? 1f : -1f) * stroll * t;
                    x += move;
                }
                float bob = Mathf.Sin((time * 1.3f + phase) * Mathf.PI * 2f) * 0.012f;
                float baseY = seated ? 0.16f : 0.06f;
                float bodyH = seated ? 0.2f : 0.26f;
                float legH = seated ? 0f : 0.14f;
                const float halfW = 0.075f;

                if (legH > 0f)
                {
                    float swing = walking ? Mathf.Sin(time * 9f + phase * 6f) * 0.035f : 0f;
                    _b.Rect(x - 0.06f + swing, baseY, x - 0.012f + swing, baseY + legH + 0.01f, Ink);
                    _b.Rect(x + 0.012f - swing, baseY, x + 0.06f - swing, baseY + legH + 0.01f, Ink);
                    _b.Rect(x - 0.05f + swing, baseY + 0.012f, x - 0.022f + swing, baseY + legH + 0.01f, Trousers);
                    _b.Rect(x + 0.022f - swing, baseY + 0.012f, x + 0.05f - swing, baseY + legH + 0.01f, Trousers);
                }
                float y0 = baseY + legH;
                _b.Rect(x - halfW - Line, y0, x + halfW + Line, y0 + bodyH + bob + Line, Ink);
                _b.Rect(x - halfW, y0 + Line * 0.5f, x + halfW, y0 + bodyH + bob, shirt);
                float hy = y0 + bodyH + bob + 0.012f;
                _b.Panel(x - 0.058f, hy, x + 0.058f, hy + 0.112f, 0.03f, skin);
            }
        }
    }
}
