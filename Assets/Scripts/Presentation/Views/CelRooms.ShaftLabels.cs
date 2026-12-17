using UnityEngine;

namespace Game.Presentation.Views
{
    public static partial class CelRooms
    {
        /// <summary>
        /// Draws floor numbers and waiting-floor markers beside an elevator shaft in the same flat,
        /// outlined style: numbers are built from seven bars, so there is no font and the whole set is
        /// one mesh. Written to be redrawn only when what it shows changes.
        /// </summary>
        public sealed class ShaftLabelPainter
        {
            private readonly Builder _b = new Builder();

            /// <summary>Where, nearer than everything else in the tower, the labels sit.</summary>
            public const float Z = -0.25f;

            private static readonly Color32 ChipFill = new Color32(30, 38, 58, 235);
            private static readonly Color32 Digit = new Color32(236, 240, 248, 255);
            private static readonly Color32 DigitGround = new Color32(120, 230, 140, 255);

            /// <summary>One colour per car, so a marker can be matched with its row in the inspector.</summary>
            public static readonly Color32[] CarColours =
            {
                new Color32(238, 138, 64, 255), new Color32(62, 172, 160, 255), new Color32(154, 114, 194, 255),
                new Color32(232, 184, 72, 255), new Color32(224, 112, 92, 255), new Color32(110, 160, 235, 255),
            };

            // Which of the seven bars each digit lights: top, top-right, bottom-right, bottom, bottom-left, top-left, middle.
            private static readonly byte[] Bars =
            {
                0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F,
            };

            public void Begin() { _b.Clear(); }
            public void End(Mesh mesh) { _b.Fill(mesh); }

            /// <summary>Width of the text for a floor, in the same units as the height given to it.</summary>
            public static float TextWidth(int floor, float height)
            {
                int digits = Mathf.Abs(floor) >= 100 ? 3 : Mathf.Abs(floor) >= 10 ? 2 : 1;
                float glyph = height * 0.55f;
                return (digits + (floor < 0 ? 1 : 0)) * glyph + (digits - 1 + (floor < 0 ? 1 : 0)) * height * 0.18f;
            }

            /// <summary>A floor number in a small dark chip. x is the chip's left edge, y its bottom.</summary>
            public void AddFloorNumber(int floor, float x, float y, float height)
            {
                _b.Offset = new Vector3(0f, 0f, Z);
                _b.Layer = 0;
                float pad = height * 0.22f;
                float width = TextWidth(floor, height) + pad * 2f;
                _b.Panel(x, y, x + width, y + height + pad * 2f, pad, ChipFill);
                float cursor = x + pad;
                float glyph = height * 0.55f, gap = height * 0.18f;
                if (floor < 0)
                {
                    Bar(cursor, y + pad, glyph, height, 6, floor == 0 ? DigitGround : Digit);
                    cursor += glyph + gap;
                }
                string text = Mathf.Abs(floor).ToString();
                for (int i = 0; i < text.Length; i++)
                {
                    DrawDigit(text[i] - '0', cursor, y + pad, glyph, height, floor == 0 ? DigitGround : Digit);
                    cursor += glyph + gap;
                }
            }

            /// <summary>A coloured tag with the car's number, and a line across the shaft at its waiting floor.</summary>
            public void AddCarMarker(int carIndex, float x, float y, float size, float lineFrom, float lineTo)
            {
                _b.Offset = new Vector3(0f, 0f, Z - 0.02f);
                _b.Layer = 0;
                Color32 colour = CarColours[carIndex % CarColours.Length];
                _b.Rect(lineFrom, y - size * 0.06f, lineTo, y + size * 0.06f, colour);
                _b.Panel(x, y, x + size, y + size, size * 0.25f, colour);
                float h = size * 0.62f, glyph = h * 0.55f;
                DrawDigit((carIndex + 1) % 10, x + (size - glyph) * 0.5f, y + (size - h) * 0.5f, glyph, h, Ink);
            }

            private void DrawDigit(int digit, float x, float y, float width, float height, Color32 colour)
            {
                int mask = Bars[Mathf.Clamp(digit, 0, 9)];
                for (int bar = 0; bar < 7; bar++)
                    if ((mask & (1 << bar)) != 0) Bar(x, y, width, height, bar, colour);
            }

            private void Bar(float x, float y, float w, float h, int bar, Color32 colour)
            {
                float t = Mathf.Max(h * 0.14f, 0.001f), half = h * 0.5f;
                switch (bar)
                {
                    case 0: _b.Rect(x, y + h - t, x + w, y + h, colour); break;
                    case 1: _b.Rect(x + w - t, y + half, x + w, y + h, colour); break;
                    case 2: _b.Rect(x + w - t, y, x + w, y + half, colour); break;
                    case 3: _b.Rect(x, y, x + w, y + t, colour); break;
                    case 4: _b.Rect(x, y, x + t, y + half, colour); break;
                    case 5: _b.Rect(x, y + half, x + t, y + h, colour); break;
                    default: _b.Rect(x, y + half - t * 0.5f, x + w, y + half + t * 0.5f, colour); break;
                }
            }
        }
    }
}
