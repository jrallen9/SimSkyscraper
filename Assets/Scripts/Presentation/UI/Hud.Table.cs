using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// A table for comparing the same few figures across several things: a name column, then a fixed number of
    /// narrow figure columns under a header band, and an optional caption in grey below that says what the
    /// columns mean. Rows are pooled like the stat grid's, so a window refills it every refresh without
    /// allocating. Fill it by calling Begin, Header once, then Row and Cell for each line, Caption, then End.
    /// </summary>
    public sealed partial class Hud
    {
        private sealed class StatTable
        {
            private sealed class Line
            {
                public VisualElement Box;
                public Label[] Cells;
            }

            public readonly VisualElement Root = new VisualElement();
            private readonly VisualElement _lines = new VisualElement();
            private readonly Label _caption = new Label();
            private readonly List<Line> _pool = new List<Line>();
            private readonly float[] _weights;
            private Line _current;
            private int _used;

            /// <param name="weights">One entry per column, the name column first: each column's share of the width.</param>
            public StatTable(VisualElement parent, float topMargin, params float[] weights)
            {
                _weights = weights;
                Root.style.marginTop = topMargin;
                Root.style.display = DisplayStyle.None;
                Root.Add(_lines);
                _caption.style.whiteSpace = WhiteSpace.Normal;
                _caption.style.color = GridMuted;
                _caption.style.fontSize = 11;
                _caption.style.marginLeft = _caption.style.marginRight = 0;
                _caption.style.marginTop = 3;
                _caption.style.display = DisplayStyle.None;
                Root.Add(_caption);
                parent.Add(Root);
            }

            public void Begin()
            {
                _used = 0;
                _current = null;
                _caption.style.display = DisplayStyle.None;
            }

            public void End()
            {
                for (int i = _used; i < _pool.Count; i++) _pool[i].Box.style.display = DisplayStyle.None;
                Root.style.display = _used > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            /// <summary>The band at the top that names the columns.</summary>
            public void Header(params string[] titles)
            {
                Line line = Next();
                line.Box.style.backgroundColor = GridHeading;
                for (int c = 0; c < line.Cells.Length; c++)
                {
                    Label cell = line.Cells[c];
                    cell.text = c < titles.Length ? titles[c] : "";
                    cell.style.color = Color.white;
                    cell.style.unityFontStyleAndWeight = FontStyle.Bold;
                    cell.style.fontSize = 11;
                }
            }

            /// <summary>Starts a row with its name; fill its figures with Cell.</summary>
            public void Row(string name)
            {
                Line line = Next();
                for (int c = 0; c < line.Cells.Length; c++)
                {
                    Label cell = line.Cells[c];
                    cell.text = c == 0 ? name : "";
                    cell.style.color = c == 0 ? Color.white : GridNeutral;
                    cell.style.unityFontStyleAndWeight = c == 0 ? FontStyle.Normal : FontStyle.Bold;
                    cell.style.fontSize = 12;
                }
            }

            /// <summary>One figure of the row just started. Column 1 is the first figure column.</summary>
            public void Cell(int column, string text, Color colour)
            {
                if (_current == null || column <= 0 || column >= _current.Cells.Length) return;
                _current.Cells[column].text = text;
                _current.Cells[column].style.color = colour;
            }

            /// <summary>A grey line under the table that says what the columns or the words in the cells mean.</summary>
            public void Caption(string text)
            {
                _caption.text = text;
                _caption.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
            }

            private Line Next()
            {
                if (_used == _pool.Count) _pool.Add(NewLine());
                _current = _pool[_used++];
                _current.Box.style.display = DisplayStyle.Flex;
                _current.Box.style.backgroundColor = StyleKeyword.Null;
                return _current;
            }

            private Line NewLine()
            {
                var line = new Line { Box = new VisualElement(), Cells = new Label[_weights.Length] };
                line.Box.style.flexDirection = FlexDirection.Row;
                line.Box.style.paddingTop = line.Box.style.paddingBottom = 2;
                line.Box.style.borderBottomWidth = 1;
                line.Box.style.borderBottomColor = new Color(1f, 1f, 1f, 0.07f);
                for (int c = 0; c < _weights.Length; c++)
                {
                    var cell = new Label();
                    // Every column takes its share of the width whatever its text, so the columns line up row to row.
                    cell.style.flexGrow = _weights[c];
                    cell.style.flexShrink = 1;
                    cell.style.flexBasis = 0;
                    cell.style.overflow = Overflow.Hidden;
                    cell.style.whiteSpace = WhiteSpace.NoWrap;
                    cell.style.unityTextAlign = c == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight;
                    cell.style.marginLeft = cell.style.marginRight = 0;
                    cell.style.paddingLeft = c == 0 ? 4 : 0;
                    cell.style.paddingRight = c == 0 ? 0 : 4;
                    line.Cells[c] = cell;
                    line.Box.Add(cell);
                }
                _lines.Add(line.Box);
                return line;
            }
        }
    }
}
