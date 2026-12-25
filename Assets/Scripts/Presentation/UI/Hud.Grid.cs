using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// A column and row grid for at-a-glance reading. Column 1 is the figure, red when it hurts and green when it
    /// helps; column 2 is what the item is and, under it in grey, what it does. Rows are pooled, so a window can
    /// refill the same grid every refresh without allocating elements. Windows fill it by calling Begin, then
    /// Heading, Stat, Note and Group in any order, then End; new lines in a window are one more call each.
    /// </summary>
    public sealed partial class Hud
    {
        private static readonly Color GridNeutral = new Color(0.8f, 0.82f, 0.87f, 1f);
        private static readonly Color GridMuted = new Color(0.62f, 0.65f, 0.72f, 1f);
        private static readonly Color GridHeading = new Color(0.16f, 0.19f, 0.26f, 1f);
        private const float GridFigureWidth = 70f;
        private const float GridFigurePadding = 10f;
        private const float GridFigureCharWidth = 7.5f;
        private const float GridEpsilon = 0.005f;

        private sealed class StatGrid
        {
            private sealed class Row
            {
                public VisualElement Box;
                public Label Figure, Name, Detail;
            }

            public readonly VisualElement Root = new VisualElement();
            private readonly List<Row> _rows = new List<Row>();
            private int _used;

            /// <summary>The figure column width this grid's current rows need, worked out by End.</summary>
            public float FigureWidthNeeded { get; private set; } = GridFigureWidth;

            public StatGrid(VisualElement parent, float topMargin)
            {
                Root.style.marginTop = topMargin;
                parent.Add(Root);
            }

            public void Begin() { _used = 0; }

            public void End()
            {
                for (int i = _used; i < _rows.Count; i++) _rows[i].Box.style.display = DisplayStyle.None;
                Root.style.display = _used > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                // The figure column is as wide as its longest figure ("233 of 450"), never narrower than the
                // usual width, so a long figure is not cut off at the window's edge.
                float needed = GridFigureWidth;
                for (int i = 0; i < _used; i++) needed = Mathf.Max(needed, FigureWidth(_rows[i].Figure));
                FigureWidthNeeded = needed;
                SetFigureWidth(needed);
            }

            /// <summary>Sets the figure column width on every row, so several grids in one window can share a column.</summary>
            public void SetFigureWidth(float width)
            {
                for (int i = 0; i < _rows.Count; i++) _rows[i].Figure.style.width = width;
            }

            /// <summary>Gives the grids of one window the same figure column, as wide as the widest needs. Call after each has ended.</summary>
            public static void ShareFigureColumn(params StatGrid[] grids)
            {
                float width = GridFigureWidth;
                foreach (StatGrid g in grids) if (g != null) width = Mathf.Max(width, g.FigureWidthNeeded);
                foreach (StatGrid g in grids) if (g != null) g.SetFigureWidth(width);
            }

            private static float FigureWidth(Label figure)
            {
                string text = figure.text;
                if (string.IsNullOrEmpty(text)) return 0f;
                // Measured once the label is in a window; before that, a generous estimate per character.
                float measured = figure.panel != null
                    ? figure.MeasureTextSize(text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x
                    : 0f;
                if (float.IsNaN(measured) || measured <= 0f) measured = text.Length * GridFigureCharWidth;
                return Mathf.Ceil(measured) + GridFigurePadding + 2f;
            }

            /// <summary>The colour a signed figure takes: green above zero, red below, grey at zero.</summary>
            public static Color SignColour(float sign)
            {
                return sign > GridEpsilon ? Gain : sign < -GridEpsilon ? Loss : GridNeutral;
            }

            /// <summary>A bold band that starts a section. The figure is optional and coloured by its sign.</summary>
            public void Heading(string figure, float sign, string title)
            {
                Row r = Next();
                r.Box.style.backgroundColor = GridHeading;
                r.Box.style.marginTop = 6;
                r.Figure.text = figure;
                r.Figure.style.color = SignColour(sign);
                r.Name.text = title;
                r.Name.style.unityFontStyleAndWeight = FontStyle.Bold;
                r.Detail.style.display = DisplayStyle.None;
            }

            /// <summary>One stat: the figure (coloured by sign), what it is, and what it means.</summary>
            public void Stat(string figure, float sign, string name, string detail)
            {
                Stat(figure, SignColour(sign), name, detail);
            }

            /// <summary>A stat with no good or bad side, such as a count or a share: the figure stays neutral.</summary>
            public void Fact(string figure, string name, string detail)
            {
                Stat(figure, GridNeutral, name, detail);
            }

            private void Stat(string figure, Color colour, string name, string detail)
            {
                Row r = Next();
                r.Figure.text = figure;
                r.Figure.style.color = colour;
                r.Name.text = name;
                r.Name.style.unityFontStyleAndWeight = FontStyle.Normal;
                bool hasDetail = !string.IsNullOrEmpty(detail);
                r.Detail.style.display = hasDetail ? DisplayStyle.Flex : DisplayStyle.None;
                r.Detail.text = detail ?? "";
            }

            /// <summary>A line of plain explanation that spans the second column.</summary>
            public void Note(string text)
            {
                Row r = Next();
                r.Figure.text = "";
                r.Name.text = "";
                r.Name.style.display = DisplayStyle.None;
                r.Detail.style.display = DisplayStyle.Flex;
                r.Detail.text = text;
            }

            private Row Next()
            {
                if (_used == _rows.Count) _rows.Add(NewRow());
                Row r = _rows[_used++];
                r.Box.style.display = DisplayStyle.Flex;
                r.Box.style.backgroundColor = StyleKeyword.Null;
                r.Box.style.marginTop = 0;
                r.Name.style.display = DisplayStyle.Flex;
                return r;
            }

            private Row NewRow()
            {
                var r = new Row { Box = new VisualElement(), Figure = new Label(), Name = new Label(), Detail = new Label() };
                r.Box.style.flexDirection = FlexDirection.Row;
                r.Box.style.paddingTop = r.Box.style.paddingBottom = 2;
                r.Box.style.borderBottomWidth = 1;
                r.Box.style.borderBottomColor = new Color(1f, 1f, 1f, 0.07f);

                r.Figure.style.width = GridFigureWidth;
                r.Figure.style.flexShrink = 0;
                r.Figure.style.unityTextAlign = TextAnchor.UpperRight;
                r.Figure.style.unityFontStyleAndWeight = FontStyle.Bold;
                r.Figure.style.paddingRight = GridFigurePadding;
                r.Figure.style.paddingLeft = 0;
                r.Figure.style.marginLeft = r.Figure.style.marginRight = 0;
                r.Figure.style.whiteSpace = WhiteSpace.NoWrap;
                r.Figure.style.fontSize = 12;

                var text = new VisualElement();
                text.style.flexGrow = 1;
                text.style.flexShrink = 1;
                text.style.flexBasis = 0;
                foreach (Label l in new[] { r.Name, r.Detail })
                {
                    l.style.whiteSpace = WhiteSpace.Normal;
                    l.style.fontSize = 12;
                    l.style.marginLeft = l.style.marginRight = 0;
                    text.Add(l);
                }
                r.Name.style.color = Color.white;
                r.Detail.style.color = GridMuted;
                r.Detail.style.fontSize = 11;

                r.Box.Add(r.Figure);
                r.Box.Add(text);
                Root.Add(r.Box);
                return r;
            }
        }

        private static string SignedMoney(long value) { return value.ToString("+#,##0;-#,##0;0"); }
        private static string SignedPercent(float value) { return (value * 100f).ToString("+0;-0;0") + "%"; }
    }
}
