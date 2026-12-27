using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Game.Presentation.Views
{
    /// <summary>
    /// The owner's rooms (Formulas.md 70): the charter holder's residence and the gallery. They are the one kind of room
    /// whose picture follows what the owner holds: every place on the wall or on a plinth is drawn empty until a piece
    /// is on show there, and a dearer piece is drawn larger and in a finer frame or metal.
    /// </summary>
    public static partial class CelRooms
    {
        [AutoStaticsCleanup]
        private static readonly Dictionary<long, Mesh> EstateMeshes = new Dictionary<long, Mesh>();

        private static readonly Color32 Bronze = new Color32(190, 128, 84, 255), Silver = new Color32(206, 214, 224, 255), Gold = new Color32(236, 196, 92, 255);

        /// <summary>True for a room whose picture is drawn from what it shows.</summary>
        public static bool ShowsHoldings(string blueprintId)
        {
            Kind kind;
            return TryKind(blueprintId, out kind) && (kind == Kind.OwnersResidence || kind == Kind.Gallery || kind == Kind.Vault || kind == Kind.DataHall);
        }

        /// <summary>
        /// How one piece is drawn, 1 to 12: its tier by price (under 20 million, under 100 million, above) and one of four
        /// shapes that stays the same for the piece wherever it hangs. Zero is an empty place.
        /// </summary>
        public static int PieceCode(long basePrice, string id)
        {
            int tier = basePrice < 20000000L ? 0 : basePrice < 100000000L ? 1 : 2;
            uint h = 2166136261u;
            for (int i = 0; i < id.Length; i++) h = (h ^ id[i]) * 16777619u;
            return 1 + tier * 4 + (int)(h % 4u);
        }

        /// <summary>The picture of an owner's room. <paramref name="contents"/> holds four bits a place: art places first, then luxury places.</summary>
        public static Mesh EstateMeshFor(string blueprintId, long contents, CelState state, bool lit, int width, float height, bool mirrored)
        {
            Kind kind;
            TryKind(blueprintId, out kind);
            if (state != CelState.Unreachable && state != CelState.Broken) state = CelState.Occupied;
            bool bare = state == CelState.Unreachable;
            lit = lit && !bare && state != CelState.Broken;
            long key = (((contents * 4 + (kind == Kind.Gallery ? 1 : kind == Kind.Vault ? 2 : kind == Kind.DataHall ? 3 : 0)) * 16 + (int)state) * 2 + (lit ? 1 : 0)) * 2 + (mirrored ? 1 : 0);
            Mesh mesh;
            if (EstateMeshes.TryGetValue(key, out mesh) && mesh != null) return mesh;
            Builder built = Build(kind, bare ? 0 : 1, state, lit, width, height, false, contents);
            if (mirrored) built.MirrorAcross(width * WorldSpace.CellSize);
            mesh = built.ToMesh("Cel " + kind + " " + contents + " " + state + (lit ? " lit" : " dim") + (mirrored ? " flipped" : ""));
            EstateMeshes[key] = mesh;
            return mesh;
        }

        private static int Place(long contents, int index) { return (int)((contents >> (index * 4)) & 15L); }

        private static Color32 Metal(int tier) { return tier == 0 ? Bronze : tier == 1 ? Silver : Gold; }

        /// <summary>A long hall of pictures: one place left of the door, five along the wall, a bench to look from.</summary>
        private static void Gallery(Builder b, Palette p, int cells, long contents)
        {
            float width = cells * WorldSpace.CellSize;
            WallPiece(b, p, 0.6f, 0.78f, Place(contents, 0));
            float from = 2.45f, step = (width - 0.67f - from) / 4f;
            for (int i = 0; i < 5; i++) WallPiece(b, p, from + i * step, 0.78f, Place(contents, 1 + i));
            Bench(b, p, p.Wood, width * 0.5f + 0.2f);
            // A rope on two posts keeps visitors off the wall.
            b.Rect(2.1f, 0.11f, 2.13f, 0.3f, Gold);
            b.Rect(width - 0.33f, 0.11f, width - 0.3f, 0.3f, Gold);
        }

        /// <summary>The charter holder's home: a picture by the door, a sofa under another, a row of plinths and a window on the night.</summary>
        private static void OwnersResidence(Builder b, Palette p, int cells, long contents)
        {
            float width = cells * WorldSpace.CellSize;
            WallPiece(b, p, 0.6f, 0.78f, Place(contents, 0));
            // The rug, the sofa and a low table.
            b.Rect(2.0f, 0.11f, 3.45f, 0.135f, p.Glow);
            Bench(b, p, p.Screen, 2.1f);
            b.Rect(3.1f, 0.24f, 3.42f, 0.27f, p.Wood);
            b.Rect(3.24f, 0.11f, 3.28f, 0.24f, Ink);
            WallPiece(b, p, 2.55f, 0.82f, Place(contents, 1));
            float from = 3.85f, step = (width - 1.2f - from) / 7f;
            for (int i = 0; i < 8; i++) Plinth(b, p, from + i * step, Place(contents, 2 + i));
            Viewport(b, p, width - 0.95f, width - 0.14f, 0.5f, 1.06f);
        }

        /// <summary>What a vault's picture is drawn from: the units that lie in it, and whether a security post covers it.</summary>
        public static long VaultCode(int units, bool guarded) { return (units < 0 ? 0 : units > 255 ? 255 : units) | (guarded ? 256L : 0L); }

        /// <summary>
        /// The vault (Formulas.md 71): racks that fill with bars and canisters as units are bought, the round strongroom door
        /// at the far end, and by the room's own door a lamp that is green under a security post's cover and red without.
        /// </summary>
        /// <summary>What a data hall shows (Formulas.md 78): the racks standing in it, and whether it is running.</summary>
        public static long RackCode(int racks, bool running) { return (racks < 0 ? 0 : racks > 255 ? 255 : racks) | (running ? 256L : 0L); }

        private static void DataHall(Builder b, Palette p, int cells, long contents)
        {
            float width = cells * WorldSpace.CellSize;
            int racks = (int)(contents & 255L);
            bool running = (contents & 256L) != 0;
            // The status lamp and its plate: green while the hall runs, red when it cannot.
            b.Panel(0.38f, 0.62f, 0.82f, 0.98f, 0.05f, p.Glass);
            Octagon(b, 0.6f, 0.8f, 0.09f, On(p, running ? new Color32(96, 226, 132, 255) : new Color32(240, 84, 76, 255)));
            // Ten cabinets of four places under a cooling duct. An empty place is a dark slot; a rack is a pale face with a lit strip.
            float x0 = 1.25f, x1 = width - 0.45f, cabinet = (x1 - x0) / 10f;
            b.Rect(x0 - 0.05f, 1.03f, x1 + 0.05f, 1.075f, p.Desk);
            for (int c = 0; c < 10; c++)
            {
                float cx0 = x0 + c * cabinet + cabinet * 0.08f, cx1 = x0 + (c + 1) * cabinet - cabinet * 0.08f;
                b.Rect(cx0 - Line, 0.11f, cx1 + Line, 1.0f + Line, Ink);
                b.Rect(cx0, 0.11f + Line, cx1, 1.0f, p.Wainscot);
                for (int r = 0; r < 4; r++)
                {
                    float y0 = 0.15f + r * 0.21f, y1 = y0 + 0.17f;
                    bool here = c * 4 + r < racks;
                    b.Rect(cx0 + 0.02f, y0, cx1 - 0.02f, y1, here ? p.Desk : p.Floor);
                    if (here) b.Rect(cx0 + 0.04f, y0 + 0.06f, cx1 - 0.04f, y0 + 0.11f, running ? On(p, p.Screen) : p.Wainscot);
                }
            }
        }

        private static void Vault(Builder b, Palette p, int cells, long contents)
        {
            float width = cells * WorldSpace.CellSize;
            int units = (int)(contents & 255L);
            bool guarded = (contents & 256L) != 0;
            // The guard lamp and its plate.
            b.Panel(0.38f, 0.62f, 0.82f, 0.98f, 0.05f, p.Glass);
            Octagon(b, 0.6f, 0.8f, 0.09f, On(p, guarded ? new Color32(96, 226, 132, 255) : new Color32(240, 84, 76, 255)));
            // The strongroom door: a ring, a dark plate and a three-spoked wheel.
            float cx = width - 0.66f, cy = 0.57f;
            Octagon(b, cx, cy, 0.43f + Line, Ink);
            Octagon(b, cx, cy, 0.43f, p.Desk);
            Octagon(b, cx, cy, 0.32f, p.Wainscot);
            Strip(b, cx, cy, cx, cy + 0.22f, 0.022f, Gold);
            Strip(b, cx, cy, cx + 0.19f, cy - 0.12f, 0.022f, Gold);
            Strip(b, cx, cy, cx - 0.19f, cy - 0.12f, 0.022f, Gold);
            Octagon(b, cx, cy, 0.07f, Gold);
            // The racks: five shelves of eight places. Bars fill from the floor up; every fifth place holds a canister.
            float x0 = 2.05f, x1 = width - 1.3f, cell = (x1 - x0) / 8f;
            b.Rect(x0 - 0.05f, 0.11f, x0 - 0.02f, 1.02f, Ink);
            b.Rect(x1 + 0.02f, 0.11f, x1 + 0.05f, 1.02f, Ink);
            for (int shelf = 0; shelf < 5; shelf++) b.Rect(x0 - 0.05f, 0.14f + shelf * 0.18f, x1 + 0.05f, 0.155f + shelf * 0.18f, p.Desk);
            for (int i = 0; i < units && i < 40; i++)
            {
                float x = x0 + (i % 8) * cell + cell * 0.5f, y = 0.155f + (i / 8) * 0.18f;
                if (i % 5 == 4)
                {
                    b.Panel(x - cell * 0.22f, y, x + cell * 0.22f, y + 0.13f, 0.03f, Ink);
                    b.Panel(x - cell * 0.22f + 0.012f, y + 0.012f, x + cell * 0.22f - 0.012f, y + 0.118f, 0.025f, On(p, p.Glow));
                }
                else
                {
                    b.Polygon(Ink, new Vector2(x - cell * 0.42f, y), new Vector2(x + cell * 0.42f, y), new Vector2(x + cell * 0.32f, y + 0.085f), new Vector2(x - cell * 0.32f, y + 0.085f));
                    b.Polygon(i % 3 == 1 ? Silver : Gold, new Vector2(x - cell * 0.42f + 0.014f, y + 0.01f), new Vector2(x + cell * 0.42f - 0.014f, y + 0.01f), new Vector2(x + cell * 0.32f - 0.01f, y + 0.075f), new Vector2(x - cell * 0.32f + 0.01f, y + 0.075f));
                }
            }
        }

        // ---- Finance (Formulas.md 72): the bank's counter, the brokerage's price wall, the investment house's table ----

        private static void FinanceOffice(Builder b, Palette p, Kind kind, int style)
        {
            bool second = style % 2 == 0;
            Desk(b, p, 0.2f, 1f);
            if (kind == Kind.OfficeBank)
            {
                // A crest on the wall, then a long counter with brass grilles and a queue rope.
                Octagon(b, 0.62f, 0.86f, 0.13f, Gold);
                Octagon(b, 0.62f, 0.86f, 0.08f, p.Wall);
                b.Panel(2.0f, 0.11f, 3.9f, 0.5f, 0.03f, p.Desk);
                b.Rect(2.0f, 0.5f, 3.9f, 0.54f, p.Wood);
                for (int i = 0; i < (second ? 4 : 3); i++)
                {
                    float x = 2.14f + i * (second ? 0.44f : 0.6f);
                    b.Panel(x, 0.54f, x + 0.34f, 0.94f, 0.04f, p.Glass);
                    b.Rect(x + 0.04f, 0.6f, x + 0.3f, 0.615f, Gold);
                    b.Rect(x + 0.04f, 0.7f, x + 0.3f, 0.715f, Gold);
                    b.Rect(x + 0.04f, 0.8f, x + 0.3f, 0.815f, Gold);
                }
            }
            else if (kind == Kind.OfficeBrokerage)
            {
                // A wall of prices: a jagged line that ends higher than it began, and a ticker under it.
                b.Panel(2.0f, 0.56f, 3.9f, 1.06f, 0.05f, p.Glass);
                float[] ys = second ? new[] { 0.7f, 0.82f, 0.74f, 0.9f, 0.8f, 0.98f } : new[] { 0.66f, 0.76f, 0.7f, 0.86f, 0.92f, 0.84f, 1.0f };
                float step = 1.7f / (ys.Length - 1);
                for (int i = 0; i + 1 < ys.Length; i++)
                    Strip(b, 2.1f + i * step, ys[i], 2.1f + (i + 1) * step, ys[i + 1], 0.02f, On(p, ys[i + 1] >= ys[i] ? p.Screen : new Color32(240, 96, 88, 255)));
                for (int i = 0; i < 6; i++) b.Rect(2.1f + i * 0.3f, 0.6f, 2.3f + i * 0.3f, 0.625f, On(p, i % 2 == 0 ? p.Screen : HazardOrange));
                Desk(b, p, 3.66f, -1f);
            }
            else
            {
                // A long table under a picture, and a globe on a stand.
                b.Rect(2.2f - Line, 0.66f - Line, 3.3f + Line, 1.04f + Line, Ink);
                b.Rect(2.2f, 0.66f, 3.3f, 1.04f, Gold);
                b.Rect(2.25f, 0.71f, 3.25f, 0.99f, second ? new Color32(52, 96, 150, 255) : new Color32(58, 44, 66, 255));
                Octagon(b, 2.75f, 0.85f, 0.1f, new Color32(246, 186, 132, 255));
                b.Panel(2.1f, 0.34f, 3.4f, 0.42f, 0.02f, p.Wood);
                b.Rect(2.2f, 0.11f, 2.25f, 0.34f, Ink);
                b.Rect(3.25f, 0.11f, 3.3f, 0.34f, Ink);
                b.Rect(3.69f, 0.11f, 3.71f, 0.5f, Ink);
                Octagon(b, 3.7f, 0.62f, 0.14f + Line * 0.6f, Ink);
                Octagon(b, 3.7f, 0.62f, 0.14f, On(p, p.Glow));
                Strip(b, 3.58f, 0.58f, 3.82f, 0.66f, 0.014f, Gold);
            }
        }

        /// <summary>A place on the wall: a faint mark where a picture would hang, or the picture in its frame.</summary>
        private static void WallPiece(Builder b, Palette p, float x, float y, int code)
        {
            if (code == 0)
            {
                const float w = 0.2f, h = 0.15f, t = 0.014f;
                b.Rect(x - w, y - h, x + w, y - h + t, p.Wainscot);
                b.Rect(x - w, y + h - t, x + w, y + h, p.Wainscot);
                b.Rect(x - w, y - h, x - w + t, y + h, p.Wainscot);
                b.Rect(x + w - t, y - h, x + w, y + h, p.Wainscot);
                return;
            }
            int tier = (code - 1) / 4, shape = (code - 1) % 4;
            float hw = 0.2f + 0.05f * tier, hh = 0.15f + 0.04f * tier, f = 0.03f + 0.008f * tier;
            b.Rect(x - hw - Line, y - hh - Line, x + hw + Line, y + hh + Line, Ink);
            b.Rect(x - hw, y - hh, x + hw, y + hh, tier == 0 ? p.Wood : Metal(tier));
            float x0 = x - hw + f, x1 = x + hw - f, y0 = y - hh + f, y1 = y + hh - f;
            switch (shape)
            {
                case 0: // A shoreline: sky, water and a low sun.
                    b.Rect(x0, y0, x1, y1, new Color32(246, 186, 132, 255));
                    b.Rect(x0, y0, x1, y0 + (y1 - y0) * 0.4f, new Color32(52, 96, 150, 255));
                    Octagon(b, x + (x1 - x0) * 0.18f, y0 + (y1 - y0) * 0.62f, (y1 - y0) * 0.16f, new Color32(255, 240, 190, 255));
                    break;
                case 1: // Flat blocks of colour.
                    b.Rect(x0, y0, x1, y1, new Color32(238, 234, 222, 255));
                    b.Rect(x0, y0, x0 + (x1 - x0) * 0.45f, y0 + (y1 - y0) * 0.6f, new Color32(206, 70, 62, 255));
                    b.Rect(x0 + (x1 - x0) * 0.55f, y0 + (y1 - y0) * 0.3f, x1, y1, new Color32(48, 78, 160, 255));
                    b.Rect(x0 + (x1 - x0) * 0.2f, y0 + (y1 - y0) * 0.72f, x0 + (x1 - x0) * 0.48f, y1, new Color32(238, 190, 70, 255));
                    break;
                case 2: // A portrait: head and shoulders on a dark ground.
                    b.Rect(x0, y0, x1, y1, new Color32(58, 44, 66, 255));
                    b.Rect(x - (x1 - x0) * 0.26f, y0, x + (x1 - x0) * 0.26f, y0 + (y1 - y0) * 0.38f, new Color32(120, 150, 170, 255));
                    Octagon(b, x, y0 + (y1 - y0) * 0.62f, (y1 - y0) * 0.2f, new Color32(232, 196, 168, 255));
                    break;
                default: // A ringed world on the night.
                    b.Rect(x0, y0, x1, y1, new Color32(26, 30, 62, 255));
                    Octagon(b, x, y, (y1 - y0) * 0.26f, new Color32(226, 150, 96, 255));
                    Strip(b, x - (x1 - x0) * 0.38f, y - (y1 - y0) * 0.1f, x + (x1 - x0) * 0.38f, y + (y1 - y0) * 0.1f, 0.012f, new Color32(240, 232, 200, 255));
                    break;
            }
            // The finest pieces have a lamp of their own and a plate under the frame.
            if (tier == 2)
            {
                b.Rect(x - 0.07f, y + hh + Line, x + 0.07f, y + hh + Line + 0.03f, On(p, p.Lamp));
                b.Rect(x - 0.06f, y - hh - Line - 0.05f, x + 0.06f, y - hh - Line - 0.025f, Gold);
            }
        }

        /// <summary>A plinth, bare or with a made thing on it: an urn, a clock, a model craft or a cut stone.</summary>
        private static void Plinth(Builder b, Palette p, float x, int code)
        {
            b.Rect(x - 0.13f - Line * 0.5f, 0.11f, x + 0.13f + Line * 0.5f, 0.36f + Line * 0.5f, Ink);
            b.Rect(x - 0.13f, 0.11f, x + 0.13f, 0.36f, code == 0 ? p.Wainscot : p.Desk);
            b.Rect(x - 0.15f, 0.33f, x + 0.15f, 0.36f, code == 0 ? p.Wall : p.Trim);
            if (code == 0) return;
            int tier = (code - 1) / 4, shape = (code - 1) % 4;
            Color32 metal = Metal(tier);
            float s = 1f + 0.2f * tier, y = 0.36f;
            switch (shape)
            {
                case 0: // An urn.
                    Octagon(b, x, y + 0.11f * s, 0.1f * s + Line * 0.6f, Ink);
                    Octagon(b, x, y + 0.11f * s, 0.1f * s, metal);
                    b.Rect(x - 0.035f * s, y + 0.2f * s, x + 0.035f * s, y + 0.26f * s, metal);
                    b.Rect(x - 0.06f * s, y + 0.26f * s, x + 0.06f * s, y + 0.28f * s, Ink);
                    break;
                case 1: // A clock under its dome.
                    b.Panel(x - 0.09f * s, y, x + 0.09f * s, y + 0.27f * s, 0.04f * s, Ink);
                    b.Panel(x - 0.075f * s, y + 0.012f, x + 0.075f * s, y + 0.26f * s, 0.035f * s, metal);
                    Octagon(b, x, y + 0.16f * s, 0.055f * s, p.Paper);
                    b.Rect(x - 0.006f, y + 0.16f * s, x + 0.006f, y + 0.205f * s, Ink);
                    b.Rect(x, y + 0.154f * s, x + 0.035f * s, y + 0.166f * s, Ink);
                    break;
                case 2: // A model craft on a stand.
                    b.Rect(x - 0.008f, y, x + 0.008f, y + 0.1f * s, Ink);
                    b.Polygon(Ink, new Vector2(x - 0.13f * s, y + 0.1f * s), new Vector2(x + 0.08f * s, y + 0.08f * s), new Vector2(x + 0.14f * s, y + 0.13f * s), new Vector2(x + 0.06f * s, y + 0.2f * s), new Vector2(x - 0.1f * s, y + 0.17f * s));
                    b.Polygon(metal, new Vector2(x - 0.11f * s, y + 0.11f * s), new Vector2(x + 0.075f * s, y + 0.095f * s), new Vector2(x + 0.12f * s, y + 0.13f * s), new Vector2(x + 0.055f * s, y + 0.185f * s), new Vector2(x - 0.09f * s, y + 0.16f * s));
                    b.Rect(x + 0.01f * s, y + 0.13f * s, x + 0.07f * s, y + 0.16f * s, p.Glass);
                    break;
                default: // A cut stone on a collar.
                    b.Rect(x - 0.05f * s, y, x + 0.05f * s, y + 0.04f * s, metal);
                    b.Polygon(Ink, new Vector2(x, y + 0.03f * s), new Vector2(x + 0.11f * s, y + 0.16f * s), new Vector2(x + 0.05f * s, y + 0.27f * s), new Vector2(x - 0.05f * s, y + 0.27f * s), new Vector2(x - 0.11f * s, y + 0.16f * s));
                    b.Polygon(On(p, p.Screen), new Vector2(x, y + 0.055f * s), new Vector2(x + 0.085f * s, y + 0.16f * s), new Vector2(x + 0.04f * s, y + 0.25f * s), new Vector2(x - 0.04f * s, y + 0.25f * s), new Vector2(x - 0.085f * s, y + 0.16f * s));
                    b.Polygon(p.Paper, new Vector2(x - 0.085f * s, y + 0.16f * s), new Vector2(x, y + 0.16f * s), new Vector2(x - 0.04f * s, y + 0.25f * s));
                    break;
            }
        }
    }
}
