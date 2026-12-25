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
            /// <summary>The width of the room being drawn when it is built mirrored, so its people stand where its furniture is; negative otherwise.</summary>
            private float _flipWidth = -1f;
            /// <summary>True while drawing a room whose door has stepped one cell right, so its people stand where its furniture moved to.</summary>
            private bool _stepped;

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
            public bool AddRoom(string blueprintId, int roomId, int column, int floor, int width, bool mirrored, int people, bool active, float time)
            {
                Kind kind;
                if (!TryKind(blueprintId, out kind) || IsCommon(kind) || !active) return false;
                if (_figures >= MaxFigures) return false;
                _flipWidth = -1f;
                _stepped = DoorSteps(width, mirrored);
                _b.Offset = new Vector3(column, WorldSpace.FloorY(floor), Z);
                _b.Layer = 0;
                uint seed = (uint)roomId * 2654435761u;
                float w = width;

                if (IsOffice(kind))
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
                else if (IsHome(kind))
                {
                    int n = people >= 3 ? 2 : 1;
                    for (int i = 0; i < n; i++)
                        Figure(w * (i + 1) / (n + 1), 0.9f, 30f, seed, i, time, false, true);
                }
                else // food counter, provisions shop, lounge: staff behind the counter, patrons in front of it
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
                _stepped = false;
                return true;
            }

            /// <summary>
            /// Adds the figures of a room the tower runs itself. The garden shows a sample of the visitors
            /// the simulation counts in it. The security post, clinic, maintenance bay, loading dock, storage room and hydroponics bay show one member of
            /// staff while they are lit; that figure is decoration, as the simulation keeps no staff for them.
            /// The lobbies show nobody: the people crossing them are drawn on the floor in front.
            /// </summary>
            public bool AddCommonRoom(string blueprintId, int roomId, int column, int floor, int width, bool mirrored, int visitors, bool lit, float time)
            {
                Kind kind;
                if (!TryKind(blueprintId, out kind) || !IsCommon(kind) || kind == Kind.Lobby || kind == Kind.SkyLobby) return false;
                if (kind == Kind.Garden ? visitors <= 0 : !lit) return false;
                if (_figures >= MaxFigures) return false;
                _stepped = DoorSteps(width, mirrored);
                _flipWidth = mirrored && !_stepped ? width : -1f;
                _b.Offset = new Vector3(column, WorldSpace.FloorY(floor), Z);
                _b.Layer = 0;
                uint seed = (uint)roomId * 2654435761u;
                float w = width;

                if (kind == Kind.Garden)
                {
                    // One figure for the first visitor, then one more for every three, up to five. The second sits on the bench.
                    int n = Mathf.Min(5, (visitors + 2) / 3);
                    float from = 2.15f, to = w - 0.35f, bench = (2f + w - 0.18f) * 0.5f;
                    for (int i = 0; i < n; i++)
                    {
                        if (i == 1 && to - from >= 3f) { Figure(bench, 0f, 1f, seed, i, time, true, false); continue; }
                        Figure(from + (to - from) * (i + 0.5f) / n, 0.45f, 18f + i * 3f, seed, i, time, false, true);
                    }
                }
                else if (kind == Kind.SecurityPost) Figure(2.06f, 0f, 1f, seed, 0, time, true, false); // the guard, at the console
                else if (kind == Kind.Clinic) Figure(1.98f, Mathf.Min(1.1f, w - 2.9f), 24f, seed, 0, time, false, true); // the nurse, between the door and the bed's head
                else if (kind == Kind.LoadingDock) Figure(2.0f, Mathf.Min(1.5f, w - 2.6f), 26f, seed, 0, time, false, true); // a porter, between the door and the bay
                else if (kind == Kind.Storage) Figure(1.98f, Mathf.Min(1.0f, w - 2.9f), 30f, seed, 0, time, false, true); // the stock clerk, in the aisle
                else if (kind == Kind.Hydroponics) Figure(2.1f, Mathf.Min(2.0f, w - 2.9f), 34f, seed, 0, time, false, true); // the grower, along the racks
                else if (kind == Kind.TradeSchool) Figure(2.0f, Mathf.Min(1.0f, w - 3.2f), 28f, seed, 0, time, false, true); // the instructor, at the board
                else if (kind == Kind.University) Figure(2.1f, Mathf.Min(1.4f, w - 3.2f), 32f, seed, 0, time, false, true); // the lecturer, in front of the screen
                else if (kind == Kind.Kitchen) Figure(2.0f, Mathf.Min(1.2f, w - 3.2f), 26f, seed, 0, time, false, true); // the cook, at the line
                else if (kind == Kind.Sanitation) Figure(2.0f, Mathf.Min(1.0f, w - 2.9f), 28f, seed, 0, time, false, true); // the sanitation worker, between the door and the compactor
                else if (kind == Kind.PowerPlant || kind == Kind.WaterPlant) Figure(2.0f, Mathf.Min(0.9f, w - 2.9f), 30f, seed, 0, time, false, true); // the plant operator, at the board
                else Figure(w - 0.75f, Mathf.Min(1.9f, w - 1.35f), 28f, seed, 1, time, false, true); // the technician, between the bench and the tool board
                _flipWidth = -1f;
                _stepped = false;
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
                if (_flipWidth > 0f) x = _flipWidth - x;
                else if (_stepped) x = SteppedX(x);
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
