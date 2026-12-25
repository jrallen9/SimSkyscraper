using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.Views
{
    /// <summary>What the skyline is drawn for: the era of the city, the features single tech nodes add, and the light of the hour in eighths.</summary>
    public struct SkylineLook
    {
        public int Era;
        public bool Maglev, Shuttles;
        /// <summary>How much of full daylight and of the warm light of dawn and dusk there is, each 0 to 8. What is left of 8 is night.</summary>
        public int Day, Dusk;

        public bool Same(SkylineLook o) { return Era == o.Era && Maglev == o.Maglev && Shuttles == o.Shuttles && Day == o.Day && Dusk == o.Dusk; }

        /// <summary>The light at a minute of the day: night until 05:00, dawn to 07:30, day to 17:30, dusk to 21:00.</summary>
        public static void LightAt(int minuteOfDay, out int day, out int dusk)
        {
            float h = minuteOfDay / 60f, d = 0f, k = 0f;
            if (h >= 5f && h < 6f) k = h - 5f;
            else if (h >= 6f && h < 7.5f) { d = (h - 6f) / 1.5f; k = 1f - d; }
            else if (h >= 7.5f && h < 17.5f) d = 1f;
            else if (h >= 17.5f && h < 19f) { k = (h - 17.5f) / 1.5f; d = 1f - k; }
            else if (h >= 19f && h < 21f) k = 1f - (h - 19f) / 2f;
            day = Mathf.RoundToInt(d * 8f);
            dusk = Mathf.Min(8 - day, Mathf.RoundToInt(k * 8f));
        }
    }

    public enum SkylineMotion
    {
        /// <summary>Slides along its velocity and starts again every loop: a lane of craft, a train, the climbers on the tether.</summary>
        Slide,
        /// <summary>Shown for the first part of each loop: the beacons on tall roofs.</summary>
        Blink,
        /// <summary>Climbs a curve from the city to the top of the sky once a loop.</summary>
        Shuttle,
    }

    /// <summary>One moving piece of the skyline: which layer it belongs to and how it moves, in that layer's own units a second.</summary>
    public struct SkylineMover
    {
        public int Layer;
        public SkylineMotion Motion;
        public Vector2 Velocity;
        /// <summary>Seconds before the movement starts again.</summary>
        public float Loop;
    }

    public static partial class CelRooms
    {
        /// <summary>
        /// Draws the city behind the tower in the same flat shapes as the rooms, but with no outlines and in
        /// hazy tones, so it stays behind them. Four layers: the sky, then far, middle and near buildings.
        /// Every lot keeps its place from era to era and is rebuilt taller and newer as research moves on,
        /// so the city is seen to grow rather than to change places. The moving pieces (lanes of flying
        /// craft, maglev trains, a shuttle, roof beacons) are meshes of their own that the view slides,
        /// so nothing is redrawn from frame to frame.
        /// </summary>
        public sealed class SkylinePainter
        {
            public const int Sky = 0, Far = 1, Mid = 2, Near = 3, LayerCount = 4;
            /// <summary>How much of the camera's sideways movement each layer follows: the farther, the more it stays put on screen.</summary>
            public static readonly float[] Parallax = { 0.7f, 0.35f, 0.18f, 0f };
            /// <summary>Depth of each layer, all behind the plot's ground and frame.</summary>
            public static readonly float[] LayerZ = { 20f, 16f, 12f, 8f };
            /// <summary>Moving pieces stand this much in front of their layer's buildings.</summary>
            public const float MoverZ = -1.5f;

            /// <summary>The run of each layer that is drawn: wide enough for the farthest zoom at either end of the plot.</summary>
            private const float Left = -250f, Right = 350f;
            /// <summary>The near buildings leave the plot and a strip beside it clear.</summary>
            private const float PlotLeft = -9f, PlotRight = 105f;
            private const float TetherX = 64f, MaglevY = 7f;
            /// <summary>Each building stands this much nearer than the one before, room for the shapes stacked inside it.</summary>
            private const float LotDepth = 0.006f;

            private static readonly float[] BandFrom = { -400f, 12f, 30f, 55f, 90f, 135f, 190f, 260f };
            private static readonly Color32[] DayBands = { C(216, 224, 226), C(198, 212, 222), C(178, 198, 216), C(158, 184, 210), C(138, 168, 202), C(118, 150, 192), C(98, 130, 178), C(78, 108, 160) };
            private static readonly Color32[] DuskBands = { C(248, 206, 160), C(240, 184, 150), C(224, 160, 150), C(190, 140, 160), C(150, 124, 166), C(112, 106, 160), C(80, 88, 146), C(56, 66, 122) };
            private static readonly Color32[] NightBands = { C(46, 56, 92), C(38, 48, 84), C(32, 40, 74), C(26, 34, 66), C(22, 28, 58), C(18, 24, 50), C(14, 20, 44), C(10, 14, 36) };
            // The far, middle and near buildings by day, dusk and night.
            private static readonly Color32[] DayWalls = { C(186, 199, 212), C(162, 177, 196), C(136, 151, 174) };
            private static readonly Color32[] DuskWalls = { C(184, 140, 142), C(140, 110, 130), C(102, 86, 114) };
            private static readonly Color32[] NightWalls = { C(34, 42, 74), C(27, 33, 60), C(20, 25, 48) };

            private static readonly Color32 White = C(255, 255, 255), Dark = C(30, 38, 66), LitWindow = C(248, 214, 140), Brick = C(176, 142, 124);
            private static readonly Color32 Leaf = C(104, 168, 118), Cyan = C(110, 226, 238), Magenta = C(236, 120, 204), Red = C(255, 96, 84);

            /// <summary>Chance that a lot is rebuilt when the city enters eras 1 to 4.</summary>
            private static readonly float[] Rebuilt = { 0f, 0.5f, 0.45f, 0.34f, 0.2f };
            /// <summary>The lowest and tallest building of each style, before the layer's own scale.</summary>
            private static readonly float[] Lowest = { 6f, 14f, 24f, 36f, 60f }, Tallest = { 22f, 40f, 64f, 96f, 150f };
            private static readonly float[] LayerHeight = { 0f, 1.1f, 0.62f, 0.42f };

            /// <summary>A lane of flying craft: its height, layer, direction, speed, the gap between craft, and the era it opens in. Busier the higher it is.</summary>
            private struct Lane { public float Y, Speed, Gap; public int Layer, Era; }
            private static readonly Lane[] Lanes =
            {
                L(21f, Mid, 5f, 26f, 3), L(33f, Far, -3.2f, 19f, 3), L(47f, Mid, -5.5f, 23f, 3), L(64f, Far, 3.5f, 17f, 3),
                L(83f, Mid, 6f, 20f, 4), L(101f, Far, -4f, 14f, 4), L(122f, Mid, -6.5f, 17f, 4), L(143f, Far, 4.2f, 12f, 4),
                L(166f, Mid, 7f, 14f, 4), L(186f, Far, -4.5f, 10f, 4),
            };

            private enum Piece { Lane, Train, Climbers, Shuttle, Beacons }
            private struct Spec { public Piece Piece; public int Index; }

            private readonly Builder _b = new Builder();
            private readonly List<Spec> _movers = new List<Spec>();
            private readonly List<Vector2>[] _beacons = { new List<Vector2>(), new List<Vector2>(), new List<Vector2>(), new List<Vector2>() };
            private readonly Color32[] _bands = new Color32[8];
            private readonly Color32[] _walls = new Color32[3];
            private SkylineLook _look;
            private float _night, _dusk, _lit;
            private int _lot;

            private static Color32 C(int r, int g, int b) { return new Color32((byte)r, (byte)g, (byte)b, 255); }
            private static Lane L(float y, int layer, float speed, float gap, int era) { return new Lane { Y = y, Layer = layer, Speed = speed, Gap = gap, Era = era }; }

            private static Color32 Tone(Color32 a, Color32 b, float t)
            {
                t = Mathf.Clamp01(t);
                return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), 255);
            }

            private static uint Hash(uint a, uint b)
            {
                uint h = a * 2654435761u ^ (b + 0x9e3779b9u) * 2246822519u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return h;
            }

            /// <summary>A fixed number from 0 up to 1 for a seed and a purpose, the same every time.</summary>
            private static float F(uint seed, uint salt) { return (Hash(seed, salt) & 0xffffff) / 16777216f; }

            /// <summary>The colour that fills the screen past the top of the sky.</summary>
            public Color32 Zenith { get { return _bands[7]; } }

            /// <summary>Sets what is drawn from now on, and lists the moving pieces. Returns how many there are.</summary>
            public int Begin(SkylineLook look)
            {
                _look = look;
                float day = look.Day / 8f;
                _dusk = look.Dusk / 8f;
                _night = Mathf.Clamp01(1f - day - _dusk);
                _lit = 0.5f * _night + 0.22f * _dusk;
                for (int i = 0; i < 8; i++) _bands[i] = Mix(NightBands[i], DuskBands[i], DayBands[i], day);
                for (int i = 0; i < 3; i++) _walls[i] = Mix(NightWalls[i], DuskWalls[i], DayWalls[i], day);
                for (int i = 0; i < LayerCount; i++) _beacons[i].Clear();

                _movers.Clear();
                for (int i = 0; i < Lanes.Length; i++)
                    if (look.Era >= Lanes[i].Era) _movers.Add(new Spec { Piece = Piece.Lane, Index = i });
                if (look.Maglev) _movers.Add(new Spec { Piece = Piece.Train });
                if (look.Era >= 4) _movers.Add(new Spec { Piece = Piece.Climbers });
                if (look.Shuttles) _movers.Add(new Spec { Piece = Piece.Shuttle });
                for (int layer = Far; layer <= Near; layer++) _movers.Add(new Spec { Piece = Piece.Beacons, Index = layer });
                return _movers.Count;
            }

            private Color32 Mix(Color32 night, Color32 dusk, Color32 day, float dayShare)
            {
                return new Color32((byte)(night.r * _night + dusk.r * _dusk + day.r * dayShare), (byte)(night.g * _night + dusk.g * _dusk + day.g * dayShare),
                                   (byte)(night.b * _night + dusk.b * _dusk + day.b * dayShare), 255);
            }

            private const int SkySteps = 4;

            /// <summary>The colour of the sky at a height.</summary>
            private Color32 BandAt(float y)
            {
                int i = 7;
                while (i > 0 && y < BandFrom[i]) i--;
                if (i == 7) return _bands[7];
                return Tone(_bands[i], _bands[i + 1], Mathf.Floor((y - BandFrom[i]) / (BandFrom[i + 1] - BandFrom[i]) * SkySteps) / SkySteps);
            }

            /// <summary>A light: faint by day, at full strength by night.</summary>
            private Color32 Glow(Color32 under, Color32 light, float byDay = 0.3f) { return Tone(under, light, byDay + (0.8f - byDay) * _night + (0.55f - byDay) * _dusk); }

            /// <summary>Starts the next building or piece a step nearer than the last.</summary>
            private void NextLot()
            {
                _b.Offset = new Vector3(0f, 0f, -LotDepth * _lot++);
                _b.Layer = 0;
            }

            private void Quad(float x0, float y0, float x1, float y1, float corner, Color32 colour)
            {
                float c = Mathf.Min(corner, Mathf.Min(x1 - x0, y1 - y0) * 0.45f);
                _b.Polygon(colour, new Vector2(x0 + c, y0), new Vector2(x1 - c, y0), new Vector2(x1, y0 + c), new Vector2(x1, y1 - c),
                           new Vector2(x1 - c, y1), new Vector2(x0 + c, y1), new Vector2(x0, y1 - c), new Vector2(x0, y0 + c));
            }

            // ---- The four layers ----

            /// <summary>Draws one layer as it stands still. Draw all four before the moving pieces: the beacons stand on the roofs found here.</summary>
            public void FillLayer(Mesh mesh, int layer)
            {
                _b.Clear();
                _b.Shade = Color.white;
                _lot = 0;
                NextLot();
                if (layer == Sky) SkyLayer();
                else
                {
                    Buildings(layer);
                    if (layer == Far && _look.Era >= 4) Tether();
                    if (layer == Mid && _look.Maglev) Guideway();
                }
                _b.Fill(mesh);
            }

            private void SkyLayer()
            {
                // Each band of sky is cut into four steps towards the next, so the sky deepens in small flat steps.
                for (int i = 0; i < 8; i++)
                {
                    if (i == 7) { _b.Rect(-3000f, BandFrom[i], 3000f, 1200f, _bands[i]); break; }
                    for (int k = 0; k < SkySteps; k++)
                    {
                        float y0 = BandFrom[i] + (BandFrom[i + 1] - BandFrom[i]) * k / SkySteps, y1 = BandFrom[i] + (BandFrom[i + 1] - BandFrom[i]) * (k + 1) / SkySteps;
                        _b.Rect(-3000f, y0, 3000f, y1, Tone(_bands[i], _bands[i + 1], (float)k / SkySteps));
                    }
                }
                int above = _b.Layer;
                if (_night > 0.35f)
                {
                    // Stars share one depth: they never overlap.
                    for (uint i = 0; i < 260; i++)
                    {
                        float x = Left + (Right - Left) * F(i, 1), y = 26f + 330f * F(i, 2), s = 0.16f + 0.2f * F(i, 3);
                        _b.Layer = above;
                        _b.Rect(x, y, x + s, y + s, Tone(BandAt(y), White, (0.35f + 0.5f * F(i, 4)) * _night));
                    }
                    _b.Layer = above + 1;
                    Octagon(_b, 96f, 118f, 4.2f, Tone(BandAt(118f), C(236, 240, 226), 0.8f * _night));
                    Octagon(_b, 97.6f, 119.2f, 3.6f, Tone(BandAt(118f), C(236, 240, 226), 0.55f * _night));
                }
                // Long flat clouds, each a bar with a shorter one on top.
                for (uint i = 0; i < 11; i++)
                {
                    float w = 16f + 26f * F(i, 11), x = Left + (Right - Left) * F(i, 12), y = 34f + 150f * F(i, 13), t = 1.6f + 1.4f * F(i, 14);
                    Color32 cloud = Tone(BandAt(y), _night > 0.5f ? C(70, 82, 124) : White, 0.34f);
                    _b.Layer = above + 3;
                    Quad(x, y, x + w, y + t, t * 0.45f, cloud);
                    _b.Layer = above + 3;
                    Quad(x + w * 0.22f, y + t * 0.8f, x + w * 0.7f, y + t * 1.7f, t * 0.4f, cloud);
                }
                if (_look.Era >= 4) OrbitalRing(above + 2);
            }

            /// <summary>A ring of stations round the planet, seen as a thin bow high across the sky.</summary>
            private void OrbitalRing(int layer)
            {
                const float step = 20f;
                for (float x = Left; x < Right; x += step)
                {
                    float y0 = RingY(x), y1 = RingY(x + step);
                    Color32 ring = Tone(BandAt(y0), White, 0.2f + 0.25f * _night);
                    _b.Layer = layer;
                    _b.Polygon(ring, new Vector2(x, y0), new Vector2(x + step, y1), new Vector2(x + step, y1 + 0.45f), new Vector2(x, y0 + 0.45f));
                    if (Mathf.RoundToInt((x - Left) / step) % 4 != 1) continue;
                    _b.Layer = layer + 1;
                    _b.Rect(x + 6f, y0 - 0.5f, x + 9.5f, y0 + 1.3f, Tone(BandAt(y0), White, 0.3f + 0.3f * _night));
                }
            }

            private static float RingY(float x) { return 168f + 0.1f * (x - Left) - 0.00012f * (x - 60f) * (x - 60f); }

            private void Buildings(int layer)
            {
                // Lots are a little narrower far away, and there is no gap between most of them.
                float min = layer == Far ? 5f : layer == Mid ? 6.5f : 6f, max = layer == Far ? 13f : layer == Mid ? 15f : 12f;
                float x = Left;
                for (uint i = 0; x < Right; i++)
                {
                    uint seed = Hash((uint)layer, i);
                    float w = min + (max - min) * F(seed, 1);
                    // The far city has open sky between its towers; nearer streets are closed up.
                    float gap = layer == Far ? (F(seed, 2) < 0.55f ? 2f + 12f * F(seed, 3) : 0f) : F(seed, 2) < 0.3f ? 1f + 4f * F(seed, 3) : 0f;
                    float from = x;
                    x += w + gap;
                    if (layer == Near && from + w > PlotLeft && from < PlotRight) continue;
                    if (layer == Far && _look.Era >= 4 && from + w > TetherX - 8f && from < TetherX + 8f) continue;

                    int style = 0;
                    for (int era = 1; era <= _look.Era && era < Rebuilt.Length; era++)
                        if (F(seed, 10u + (uint)era) < Rebuilt[era]) style = era;
                    float r = F(seed, 20u + (uint)style);
                    // Most buildings are near the low end of their style, and the newest styles have only a few giants.
                    float h = (Lowest[style] + (Tallest[style] - Lowest[style]) * (style >= 3 ? r * r * r : r * r)) * LayerHeight[layer];
                    NextLot();
                    Building(layer, style, from, w, h, seed);
                }
            }

            private void Building(int layer, int style, float x, float w, float h, uint seed)
            {
                int detail = layer - 1;
                Color32 wall = Tone(_walls[detail], F(seed, 30) < 0.5f ? Dark : White, 0.07f * F(seed, 31));
                switch (style)
                {
                    case 0: Block(detail, x, w, h, seed, Tone(wall, Brick, 0.2f * (1f - _night))); break;
                    case 1: Setback(detail, x, w, h, seed, wall); break;
                    case 2: Tapered(detail, x, w, h, seed, wall); break;
                    case 3: Twin(detail, x, w, h, seed, wall); break;
                    default: Arcology(detail, x, w, h, seed, wall); break;
                }
                float tall = detail == 0 ? 70f : detail == 1 ? 38f : 24f;
                if (h > tall) _beacons[layer].Add(new Vector2(style == 3 ? x + w * 0.19f : x + w * 0.5f, h + (style == 1 ? 2.2f + h * 0.1f : 0.3f)));
            }

            /// <summary>
            /// Rows of windows on a facade. Near blocks have separate windows, glass towers and everything in
            /// the middle distance have bands, and the far city shows only scattered lights after dark.
            /// They all lie at one depth, since they never overlap.
            /// </summary>
            private void Windows(int detail, bool bands, float x0, float y0, float x1, float y1, Color32 wall, uint seed)
            {
                int layer = _b.Layer;
                Color32 dark = Tone(wall, Dark, 0.1f + 0.12f * _night), lit = Tone(wall, LitWindow, detail == 2 ? 0.62f : detail == 1 ? 0.52f : 0.4f);
                if (detail == 0)
                {
                    if (_lit < 0.05f) return;
                    uint n = 0;
                    for (float y = y0 + 1f; y + 0.6f <= y1; y += 2.6f)
                        for (float x = x0 + 0.6f; x + 0.5f <= x1 - 0.3f; x += 1.9f, n++)
                            if (F(seed, 100u + n) < _lit * 0.6f) { _b.Layer = layer; _b.Rect(x, y, x + 0.45f, y + 0.4f, lit); }
                }
                else if (bands || detail == 1)
                {
                    float rise = detail == 2 ? 1.5f : 1.3f, tall = detail == 2 ? 0.6f : 0.45f, piece = detail == 2 ? 1.1f : 1.3f;
                    uint n = 0;
                    for (float y = y0 + 0.5f; y + tall <= y1; y += rise)
                    {
                        _b.Layer = layer;
                        _b.Rect(x0 + 0.3f, y, x1 - 0.3f, y + tall, dark);
                        if (_lit < 0.05f) continue;
                        for (float x = x0 + 0.3f; x + piece * 0.8f <= x1 - 0.3f; x += piece, n++)
                            if (F(seed, 100u + n) < _lit) { _b.Layer = layer + 1; _b.Rect(x, y, x + piece * 0.8f, y + tall, lit); }
                    }
                }
                else
                {
                    uint n = 0;
                    for (float y = y0 + 0.5f; y + 0.75f <= y1; y += 1.5f)
                        for (float x = x0 + 0.45f; x + 0.55f <= x1 - 0.3f; x += 1f, n++)
                        {
                            _b.Layer = layer;
                            _b.Rect(x, y, x + 0.55f, y + 0.75f, F(seed, 100u + n) < _lit ? lit : dark);
                        }
                }
                _b.Layer = layer + 2;
            }

            /// <summary>Era 0: a plain block with a parapet, and a water tank, an aerial, a stair hut or a crane on the roof.</summary>
            private void Block(int detail, float x, float w, float h, uint seed, Color32 wall)
            {
                _b.Rect(x, 0f, x + w, h, wall);
                _b.Rect(x + w * 0.84f, 0f, x + w, h, Tone(wall, Dark, 0.1f));
                _b.Rect(x, h - 0.3f, x + w, h, Tone(wall, White, 0.14f));
                Windows(detail, false, x, 0.6f, x + w * 0.84f, h - 0.5f, wall, seed);
                if (detail == 0) return;
                float r = F(seed, 40), cx = x + w * (0.3f + 0.4f * F(seed, 41));
                Color32 gear = Tone(wall, Dark, 0.22f);
                if (r < 0.28f)
                {
                    _b.Rect(cx - 0.5f, h, cx - 0.4f, h + 0.7f, gear); _b.Rect(cx + 0.4f, h, cx + 0.5f, h + 0.7f, gear);
                    Quad(cx - 0.7f, h + 0.7f, cx + 0.7f, h + 1.9f, 0.2f, gear);
                }
                else if (r < 0.5f)
                {
                    _b.Rect(cx - 0.06f, h, cx + 0.06f, h + 3.2f, gear);
                    _b.Rect(cx - 0.5f, h + 2.2f, cx + 0.5f, h + 2.32f, gear);
                }
                else if (r < 0.7f) _b.Rect(cx - 0.9f, h, cx + 0.9f, h + 1.1f, Tone(wall, Dark, 0.12f));
                else if (r > 0.86f && _look.Era <= 2)
                {
                    // A tower crane: the city is still building.
                    Color32 crane = Tone(wall, C(232, 176, 80), 0.45f);
                    _b.Rect(cx - 0.12f, h, cx + 0.12f, h + 6f, crane);
                    _b.Rect(cx - 2f, h + 5.4f, cx + 5.5f, h + 5.62f, crane);
                    _b.Polygon(crane, new Vector2(cx, h + 5.6f), new Vector2(cx + 0.12f, h + 6.8f), new Vector2(cx - 0.12f, h + 6.8f));
                    _b.Rect(cx + 4.2f, h + 3.6f, cx + 4.26f, h + 5.4f, crane);
                }
            }

            /// <summary>Era 1: a glass tower set back on a wider base, with a light crown and a mast.</summary>
            private void Setback(int detail, float x, float w, float h, uint seed, Color32 wall)
            {
                float baseTop = h * (0.26f + 0.2f * F(seed, 42)), inset = w * 0.14f;
                Color32 glass = Tone(wall, C(150, 196, 226), 0.22f * (1f - _night));
                _b.Rect(x, 0f, x + w, baseTop, Tone(wall, Dark, 0.08f));
                _b.Rect(x + inset, baseTop, x + w - inset, h, glass);
                _b.Rect(x + w - inset - w * 0.13f, baseTop, x + w - inset, h, Tone(glass, Dark, 0.1f));
                _b.Rect(x + inset, h - 0.5f, x + w - inset, h, Tone(glass, White, 0.2f));
                _b.Rect(x, baseTop - 0.25f, x + w, baseTop, Tone(wall, White, 0.14f));
                Windows(detail, false, x, 0.6f, x + w, baseTop - 0.4f, wall, seed);
                Windows(detail, true, x + inset, baseTop + 0.3f, x + w - inset - w * 0.13f, h - 0.7f, glass, seed + 7u);
                float cx = x + w * 0.5f;
                _b.Rect(cx - 0.08f, h, cx + 0.08f, h + 2f + h * 0.1f, Tone(wall, Dark, 0.2f));
            }

            /// <summary>Era 2: a tower with a sloped solar crown, planted terraces and a garden floor part-way up.</summary>
            private void Tapered(int detail, float x, float w, float h, uint seed, Color32 wall)
            {
                bool leftHigh = F(seed, 43) < 0.5f;
                float hi = h, lo = h * 0.84f, garden = h * (0.42f + 0.14f * F(seed, 44));
                Color32 green = Tone(wall, Leaf, 0.55f * (1f - 0.6f * _night));
                _b.Rect(x - 0.7f, 0f, x + w + 0.7f, h * 0.1f, Tone(wall, Dark, 0.1f));
                _b.Rect(x - 0.7f, h * 0.1f, x + w + 0.7f, h * 0.1f + 0.4f, green);
                _b.Polygon(wall, new Vector2(x, h * 0.1f), new Vector2(x + w, h * 0.1f), new Vector2(x + w, leftHigh ? lo : hi), new Vector2(x, leftHigh ? hi : lo));
                _b.Rect(x + w * 0.86f, h * 0.1f, x + w, lo, Tone(wall, Dark, 0.09f));
                // The solar crown: a light edge along the slope.
                _b.Polygon(Tone(wall, C(120, 200, 230), 0.3f), new Vector2(x, (leftHigh ? hi : lo) - 0.5f), new Vector2(x + w, (leftHigh ? lo : hi) - 0.5f), new Vector2(x + w, leftHigh ? lo : hi), new Vector2(x, leftHigh ? hi : lo));
                Windows(detail, true, x, h * 0.1f + 0.5f, x + w * 0.86f, garden - 0.2f, wall, seed);
                Windows(detail, true, x, garden + 1.5f, x + w * 0.86f, lo - 0.9f, wall, seed + 7u);
                _b.Rect(x, garden, x + w, garden + 1.2f, Tone(wall, Dark, 0.28f));
                _b.Rect(x + 0.3f, garden, x + w - 0.3f, garden + 0.5f, green);
                if (detail == 0) return;
                for (float tx = x + 0.9f; tx < x + w - 0.6f; tx += 1.7f) Octagon(_b, tx, garden + 0.62f, 0.3f, green);
                float fin = leftHigh ? x + w * 0.2f : x + w * 0.8f;
                _b.Rect(fin - 0.07f, hi - 0.4f, fin + 0.07f, hi + 2.6f, Tone(wall, White, 0.2f));
            }

            /// <summary>Era 3: two slim towers joined by skybridges, with a lit sign and a landing pad for flying craft.</summary>
            private void Twin(int detail, float x, float w, float h, uint seed, Color32 wall)
            {
                float tw = w * 0.38f, hb = h * (0.66f + 0.22f * F(seed, 45)), slope = tw * 0.7f;
                Color32 accent = F(seed, 46) < 0.5f ? Cyan : Magenta, shade = Tone(wall, Dark, 0.1f);
                _b.Polygon(wall, new Vector2(x, 0f), new Vector2(x + tw, 0f), new Vector2(x + tw, h), new Vector2(x, h - slope));
                _b.Polygon(shade, new Vector2(x + w - tw, 0f), new Vector2(x + w, 0f), new Vector2(x + w, hb - slope), new Vector2(x + w - tw, hb));
                Windows(detail, true, x, 0.6f, x + tw, h - slope - 0.3f, wall, seed);
                Windows(detail, true, x + w - tw, 0.6f, x + w, hb - slope - 0.3f, shade, seed + 7u);
                foreach (float at in new[] { 0.42f, 0.82f })
                {
                    float y = hb * at;
                    _b.Rect(x + tw, y, x + w - tw, y + 0.8f, Tone(wall, White, 0.16f));
                    _b.Rect(x + tw, y, x + w - tw, y + 0.14f, Tone(wall, Dark, 0.25f));
                    _b.Rect(x + tw, y + 0.34f, x + w - tw, y + 0.5f, Glow(wall, LitWindow));
                }
                // The sign, and a light strip up the edge of the tall tower.
                Quad(x + tw * 0.3f, h * 0.6f, x + tw * 0.7f, h * 0.6f + Mathf.Min(4f, h * 0.12f), 0.1f, Glow(wall, accent, 0.18f));
                _b.Rect(x + tw - 0.14f, h * 0.3f, x + tw, h - 0.4f, Glow(wall, accent, 0.14f));
                if (detail == 0) return;
                float pad = hb * 0.6f;
                _b.Rect(x + w, pad, x + w + 1.9f, pad + 0.2f, Tone(wall, White, 0.2f));
                _b.Polygon(shade, new Vector2(x + w, pad - 1f), new Vector2(x + w + 1.5f, pad), new Vector2(x + w, pad));
                _b.Rect(x + w + 1.6f, pad + 0.2f, x + w + 1.82f, pad + 0.4f, Glow(wall, Cyan));
            }

            /// <summary>Era 4: a stepped arcology with planted ledges, a lit spine and a ringed spire.</summary>
            private void Arcology(int detail, float x, float w, float h, uint seed, Color32 wall)
            {
                float cx = x + w * 0.5f, half = w * 0.68f, body = h * 0.62f, tier = body / 4f;
                Color32 green = Tone(wall, Leaf, 0.55f * (1f - 0.6f * _night));
                for (int k = 0; k < 4; k++)
                {
                    float a = half * (1f - 0.2f * k), b = a * 0.9f, y = tier * k;
                    _b.Polygon(k % 2 == 0 ? wall : Tone(wall, White, 0.06f), new Vector2(cx - a, y), new Vector2(cx + a, y), new Vector2(cx + b, y + tier), new Vector2(cx - b, y + tier));
                    _b.Polygon(Tone(wall, Dark, 0.1f), new Vector2(cx + a * 0.62f, y), new Vector2(cx + a, y), new Vector2(cx + b, y + tier), new Vector2(cx + b * 0.62f, y + tier));
                    Windows(detail, true, cx - b, y + 0.2f, cx + b * 0.62f, y + tier - 0.5f, wall, seed + (uint)k);
                    float next = half * (1f - 0.2f * (k + 1));
                    _b.Rect(cx - b, y + tier - 0.45f, cx - next + 0.2f, y + tier, green);
                    _b.Rect(cx + next - 0.2f, y + tier - 0.45f, cx + b, y + tier, green);
                }
                _b.Rect(cx - 0.14f, body * 0.5f, cx + 0.14f, body, Glow(wall, Cyan, 0.14f));
                float neck = half * 0.1f;
                _b.Polygon(Tone(wall, White, 0.1f), new Vector2(cx - neck, body), new Vector2(cx + neck, body), new Vector2(cx + 0.12f, h), new Vector2(cx - 0.12f, h));
                foreach (float at in new[] { 0.3f, 0.62f })
                {
                    float y = body + (h - body) * at, reach = neck + 1.4f * (1f - at) + 0.5f;
                    Quad(cx - reach, y, cx + reach, y + 0.3f, 0.12f, Tone(wall, White, 0.3f));
                    _b.Rect(cx - reach * 0.6f, y + 0.08f, cx + reach * 0.6f, y + 0.2f, Glow(wall, Cyan));
                }
            }

            /// <summary>The space elevator: an anchor station in the far city and a cable that runs out of the top of the sky.</summary>
            private void Tether()
            {
                NextLot();
                Color32 wall = Tone(_walls[0], White, 0.12f);
                _b.Polygon(wall, new Vector2(TetherX - 7f, 0f), new Vector2(TetherX + 7f, 0f), new Vector2(TetherX + 3.4f, 9f), new Vector2(TetherX - 3.4f, 9f));
                _b.Polygon(Tone(wall, Dark, 0.1f), new Vector2(TetherX + 4.2f, 0f), new Vector2(TetherX + 7f, 0f), new Vector2(TetherX + 3.4f, 9f), new Vector2(TetherX + 2f, 9f));
                Quad(TetherX - 4.6f, 9f, TetherX + 4.6f, 10.2f, 0.4f, Tone(wall, White, 0.2f));
                _b.Rect(TetherX - 3f, 9.4f, TetherX + 3f, 9.7f, Glow(wall, Cyan));
                _b.Rect(TetherX - 0.16f, 10.2f, TetherX + 0.16f, 1200f, Tone(wall, White, 0.25f));
            }

            /// <summary>The maglev guideway through the middle distance, in front of its buildings.</summary>
            private void Guideway()
            {
                NextLot();
                Color32 beam = Tone(_walls[1], White, 0.24f), under = Tone(_walls[1], Dark, 0.2f);
                int depth = _b.Layer;
                for (float x = Left + 6f; x < Right; x += 16f)
                {
                    _b.Layer = depth;
                    _b.Rect(x - 0.3f, 0f, x + 0.3f, MaglevY - 0.5f, Tone(_walls[1], White, 0.12f));
                    _b.Layer = depth;
                    _b.Polygon(Tone(_walls[1], White, 0.12f), new Vector2(x - 0.3f, MaglevY - 0.5f), new Vector2(x + 0.3f, MaglevY - 0.5f), new Vector2(x + 0.9f, MaglevY), new Vector2(x - 0.9f, MaglevY));
                }
                _b.Layer = depth + 1;
                _b.Rect(Left, MaglevY, Right, MaglevY + 0.42f, beam);
                _b.Rect(Left, MaglevY, Right, MaglevY + 0.1f, under);
                _b.Rect(Left, MaglevY + 0.3f, Right, MaglevY + 0.36f, Glow(beam, Cyan));
            }

            // ---- The moving pieces ----

            /// <summary>Draws one moving piece and says how the view should move it.</summary>
            public SkylineMover FillMover(Mesh mesh, int index)
            {
                Spec spec = _movers[index];
                _b.Clear();
                _b.Shade = Color.white;
                _b.Offset = Vector3.zero;
                var mover = new SkylineMover { Motion = SkylineMotion.Slide, Loop = 1f };
                switch (spec.Piece)
                {
                    case Piece.Lane:
                    {
                        Lane lane = Lanes[spec.Index];
                        mover.Layer = lane.Layer;
                        mover.Velocity = new Vector2(lane.Speed, 0f);
                        // The same seven craft come round again and again, so the lane can start over without a jump.
                        const uint round = 7;
                        mover.Loop = round * lane.Gap / Mathf.Abs(lane.Speed);
                        uint n = 0;
                        for (float x = Left - round * lane.Gap; x < Right + round * lane.Gap; x += lane.Gap, n++)
                        {
                            uint seed = Hash(1000u + (uint)spec.Index, n % round);
                            if (F(seed, 1) < 0.18f) continue;
                            Craft(x + lane.Gap * 0.3f * F(seed, 2), lane.Y + 1.6f * (F(seed, 3) - 0.5f), lane.Layer == Mid ? 1.35f : 0.85f, lane.Speed > 0f, _walls[lane.Layer - 1], seed);
                        }
                        break;
                    }
                    case Piece.Train:
                        mover.Layer = Mid;
                        mover.Velocity = new Vector2(11f, 0f);
                        mover.Loop = 170f / 11f;
                        for (float x = Left - 170f; x < Right + 170f; x += 170f) Train(x, MaglevY + 0.42f);
                        break;
                    case Piece.Climbers:
                        mover.Layer = Far;
                        mover.Velocity = new Vector2(0f, 6f);
                        mover.Loop = 60f / 6f;
                        for (float y = -50f; y < 480f; y += 60f)
                        {
                            _b.Layer = 0;
                            Quad(TetherX - 0.45f, y, TetherX + 0.45f, y + 1.5f, 0.2f, Tone(_walls[0], White, 0.4f));
                            _b.Rect(TetherX - 0.25f, y + 0.5f, TetherX + 0.25f, y + 0.9f, Glow(_walls[0], LitWindow));
                        }
                        break;
                    case Piece.Shuttle:
                    {
                        mover.Layer = Far;
                        mover.Motion = SkylineMotion.Shuttle;
                        mover.Loop = 50f;
                        // Nose along +x at the origin, its trail behind it.
                        Color32 hull = Tone(_walls[0], White, 0.55f), trail = Tone(_bands[4], White, 0.4f);
                        _b.Polygon(trail, new Vector2(-22f, -0.06f), new Vector2(-2.6f, -0.4f), new Vector2(-2.6f, 0.4f), new Vector2(-22f, 0.06f));
                        _b.Polygon(Glow(trail, LitWindow), new Vector2(-5.2f, 0f), new Vector2(-2.6f, -0.3f), new Vector2(-2.6f, 0.3f));
                        _b.Polygon(hull, new Vector2(-2.6f, -0.45f), new Vector2(-0.6f, -0.45f), new Vector2(0.6f, 0f), new Vector2(-0.6f, 0.45f), new Vector2(-2.6f, 0.45f));
                        _b.Polygon(Tone(hull, Dark, 0.3f), new Vector2(-2.6f, 0.45f), new Vector2(-1.7f, 0.45f), new Vector2(-2.5f, 1.2f));
                        break;
                    }
                    default:
                        mover.Layer = spec.Index;
                        mover.Motion = SkylineMotion.Blink;
                        mover.Loop = 2.4f;
                        float size = spec.Index == Far ? 0.3f : 0.36f;
                        foreach (Vector2 at in _beacons[spec.Index])
                        {
                            _b.Layer = 0;
                            _b.Rect(at.x - size * 0.5f, at.y, at.x + size * 0.5f, at.y + size, Glow(_walls[spec.Index - 1], Red));
                        }
                        break;
                }
                _b.Fill(mesh);
                return mover;
            }

            /// <summary>Where the shuttle is, and the way it points, at a time into its loop. It is out of sight for the second half.</summary>
            public static bool ShuttleAt(float seconds, out Vector2 position, out float degrees)
            {
                const float flight = 26f;
                position = Vector2.zero; degrees = 0f;
                if (seconds < 0f || seconds > flight) return false;
                float u = seconds / flight;
                position = new Vector2(150f - 190f * u, 5f + 420f * u * u);
                degrees = Mathf.Atan2(840f * u, -190f) * Mathf.Rad2Deg;
                return true;
            }

            /// <summary>A small flying craft: a dark hull with a lit nose and a red tail. One in five is a longer bus.</summary>
            private void Craft(float x, float y, float size, bool right, Color32 layerWall, uint seed)
            {
                float len = (F(seed, 4) < 0.2f ? 2.1f : 1.1f) * size, tall = 0.34f * size, dir = right ? 1f : -1f;
                Color32 hull = Tone(layerWall, Dark, 0.5f);
                _b.Layer = 0;
                _b.Polygon(hull, P(x, y, dir, 0f, tall * 0.25f), P(x, y, dir, len * 0.72f, 0f), P(x, y, dir, len, tall * 0.4f), P(x, y, dir, len * 0.7f, tall), P(x, y, dir, len * 0.14f, tall));
                _b.Rect(Mathf.Min(x + dir * len * 0.28f, x + dir * len * 0.62f), y + tall * 0.5f, Mathf.Max(x + dir * len * 0.28f, x + dir * len * 0.62f), y + tall * 0.82f, Glow(hull, F(seed, 5) < 0.5f ? Cyan : LitWindow));
                _b.Rect(Mathf.Min(x + dir * len * 0.86f, x + dir * len), y + tall * 0.2f, Mathf.Max(x + dir * len * 0.86f, x + dir * len), y + tall * 0.55f, Glow(hull, White));
                _b.Rect(Mathf.Min(x, x + dir * len * 0.1f), y + tall * 0.3f, Mathf.Max(x, x + dir * len * 0.1f), y + tall * 0.65f, Glow(hull, Red));
            }

            private static Vector2 P(float x, float y, float dir, float along, float up) { return new Vector2(x + dir * along, y + up); }

            /// <summary>A four-car maglev train heading right, standing on the guideway.</summary>
            private void Train(float x, float y)
            {
                Color32 body = Tone(_walls[1], White, 0.5f), stripe = Tone(body, C(62, 172, 190), 0.6f);
                const float car = 2.7f, tall = 0.8f;
                for (int i = 0; i < 4; i++)
                {
                    float x0 = x + i * car, x1 = x0 + car - 0.12f;
                    _b.Layer = 0;
                    if (i == 3) _b.Polygon(body, new Vector2(x0, y), new Vector2(x1 + 0.5f, y), new Vector2(x1 + 0.5f, y + 0.2f), new Vector2(x1 - 0.5f, y + tall), new Vector2(x0, y + tall));
                    else if (i == 0) _b.Polygon(body, new Vector2(x0 - 0.5f, y), new Vector2(x1, y), new Vector2(x1, y + tall), new Vector2(x0 + 0.5f, y + tall), new Vector2(x0 - 0.5f, y + 0.2f));
                    else _b.Rect(x0, y, x1, y + tall, body);
                    _b.Rect(x0 + 0.1f, y + 0.14f, x1 - 0.1f, y + 0.24f, stripe);
                    _b.Rect(x0 + 0.55f, y + 0.4f, x1 - 0.55f, y + 0.64f, _lit > 0.05f ? Tone(body, LitWindow, 0.85f) : Tone(body, Dark, 0.45f));
                }
            }
        }
    }
}
