using System.Collections.Generic;
using Game.Presentation.Views;
using Game.Simulation.Core;
using Game.Simulation.Fields;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The overlay selector (Off, Noise, Odour, Vibration, Crowd, Desirability, Satisfaction) and its legend. The tint
    /// itself is drawn by <see cref="FieldOverlayView"/> from the simulation's field layers; this part
    /// only picks the layer and explains the colours.
    /// </summary>
    public sealed partial class Hud
    {
        private const int LegendSwatches = 9;
        private VisualElement _legend;
        private Label _legendTitle, _legendLow, _legendHigh;
        private readonly List<VisualElement> _legendSwatches = new List<VisualElement>();
        private readonly List<Button> _overlayButtons = new List<Button>();
        // 0 is Off; 1 to 9 are the FieldLayerId values in order.
        private int _overlayChoice;

        private static readonly LocList OverlayNames = new LocList(
            "overlay.off",
            "overlay.noise",
            "overlay.odour",
            "overlay.vibration",
            "overlay.crowd",
            "overlay.desirability",
            "overlay.satisfaction",
            "overlay.power",
            "overlay.water",
            "overlay.stock");

        // The overlay panel is collapsed into a menu icon at the lower right. MinimapSlotWidth is room kept to the
        // right of the icon for the minimap (Hud.Minimap.cs).
        private const float MinimapSlotWidth = 180f, OverlayIconSize = 34f, OverlayIconBottom = 34f;
        private const float OverlayIconRight = 12f + MinimapSlotWidth;
        private VisualElement _overlayPanel;
        private Button _overlayIcon;

        /// <summary>The menu icon: three stacked isometric squares (diamonds). Click to open or collapse the overlay panel.</summary>
        private void BuildOverlayIcon(VisualElement root)
        {
            _overlayIcon = new Button(ToggleOverlayPanel);
            _overlayIcon.tooltip = Loc.T("overlay.overlays");
            _overlayIcon.style.position = Position.Absolute;
            _overlayIcon.style.right = OverlayIconRight;
            _overlayIcon.style.bottom = OverlayIconBottom;
            _overlayIcon.style.width = _overlayIcon.style.height = OverlayIconSize;
            _overlayIcon.style.backgroundColor = Panel;
            _overlayIcon.style.marginLeft = _overlayIcon.style.marginRight = _overlayIcon.style.marginTop = _overlayIcon.style.marginBottom = 0;
            _overlayIcon.style.paddingLeft = _overlayIcon.style.paddingRight = _overlayIcon.style.paddingTop = _overlayIcon.style.paddingBottom = 0;
            _overlayIcon.generateVisualContent += DrawOverlayIcon;
            root.Add(_overlayIcon);
        }

        private void DrawOverlayIcon(MeshGenerationContext ctx)
        {
            Painter2D p = ctx.painter2D;
            float cx = OverlayIconSize * 0.5f, hw = 11f, hh = 5.5f, gap = 7f;
            for (int i = 0; i < 3; i++)
            {
                float cy = 9f + i * gap;
                p.BeginPath();
                p.MoveTo(new Vector2(cx, cy - hh));
                p.LineTo(new Vector2(cx + hw, cy));
                p.LineTo(new Vector2(cx, cy + hh));
                p.LineTo(new Vector2(cx - hw, cy));
                p.ClosePath();
                p.fillColor = _overlayChoice > 0 ? new Color(0.55f, 0.85f, 1f, 1f) : new Color(0.85f, 0.88f, 0.95f, 1f);
                p.strokeColor = new Color(0.1f, 0.12f, 0.18f, 1f);
                p.lineWidth = 1.5f;
                p.Fill();
                p.Stroke();
            }
        }

        private void ToggleOverlayPanel()
        {
            _overlayPanel.style.display = _overlayPanel.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>A small panel at the bottom left of the view, clear of the tool column, so the legend is never pushed off a short window.</summary>
        private void BuildOverlay(VisualElement root)
        {
            var parent = new VisualElement();
            _overlayPanel = parent;
            parent.style.position = Position.Absolute;
            parent.style.right = OverlayIconRight;
            parent.style.bottom = OverlayIconBottom + OverlayIconSize + 4;
            parent.style.width = 400;
            parent.style.display = DisplayStyle.None;
            parent.style.backgroundColor = Panel;
            parent.style.paddingLeft = parent.style.paddingRight = 6;
            parent.style.paddingTop = parent.style.paddingBottom = 4;
            root.Add(parent);
            Label heading = Text(parent, Loc.T("overlay.overlay_tints_the_tower"));
            heading.style.fontSize = 11;
            BuildOverlayIcon(root);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            parent.Add(row);
            _overlayButtons.Clear();
            for (int i = 0; i < OverlayNames.Length; i++)
            {
                int choice = i;
                Button button = NewButton(row, OverlayNames[i], () => SetOverlay(choice));
                button.style.fontSize = 11;
                button.style.paddingLeft = button.style.paddingRight = 4; button.style.marginRight = 3;
                _overlayButtons.Add(button);
            }

            _legend = new VisualElement();
            _legend.style.marginTop = 2;
            parent.Add(_legend);
            _legendTitle = Text(_legend, "");
            _legendTitle.style.fontSize = 11;
            _legendTitle.style.whiteSpace = WhiteSpace.Normal;
            var swatches = new VisualElement();
            swatches.style.flexDirection = FlexDirection.Row;
            swatches.style.height = 10;
            swatches.style.marginRight = 14;
            _legend.Add(swatches);
            _legendSwatches.Clear();
            for (int i = 0; i < LegendSwatches; i++)
            {
                var swatch = new VisualElement();
                swatch.style.flexGrow = 1;
                swatches.Add(swatch);
                _legendSwatches.Add(swatch);
            }
            var ends = new VisualElement();
            ends.style.flexDirection = FlexDirection.Row;
            ends.style.justifyContent = Justify.SpaceBetween;
            ends.style.marginRight = 14;
            _legend.Add(ends);
            _legendLow = Text(ends, "");
            _legendHigh = Text(ends, "");
            _legendLow.style.fontSize = _legendHigh.style.fontSize = 11;
            _legendLow.style.marginRight = _legendHigh.style.marginRight = 0;
            SetOverlay(0);
        }

        /// <summary>Picks the overlay: 0 is Off, then Noise, Odour, Vibration, Crowd, Desirability, Satisfaction.</summary>
        public void SetOverlay(int choice)
        {
            _overlayChoice = Mathf.Clamp(choice, 0, OverlayNames.Length - 1);
            bool on = _overlayChoice > 0;
            _overlayIcon?.MarkDirtyRepaint();
            for (int i = 0; i < _overlayButtons.Count; i++) _overlayButtons[i].style.backgroundColor = i == _overlayChoice ? Active : Idle;
            if (View != null) View.ShowFieldOverlay(on, on ? (FieldLayerId)(_overlayChoice - 1) : FieldLayerId.Noise);
            _legend.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;

            var layer = (FieldLayerId)(_overlayChoice - 1);
            bool desirability = layer == FieldLayerId.Desirability;
            bool satisfaction = layer == FieldLayerId.Satisfaction;
            bool utility = layer == FieldLayerId.Power || layer == FieldLayerId.Water;
            bool stock = layer == FieldLayerId.Stock;
            bool redToGreen = desirability || satisfaction || utility || stock;
            for (int i = 0; i < _legendSwatches.Count; i++)
            {
                float t = i / (float)(LegendSwatches - 1);
                _legendSwatches[i].style.backgroundColor = redToGreen ? (Color)FieldOverlayView.DesirabilityColour(t) : (Color)FieldOverlayView.NuisanceColour(t);
            }
            if (desirability)
            {
                _legendTitle.text = Loc.T("overlay.desirability_of_each_room_only_cells");
                _legendLow.text = Loc.T("overlay.low");
                _legendHigh.text = Loc.T("overlay.high");
            }
            else if (satisfaction)
            {
                _legendTitle.text = Loc.T("overlay.tenant_satisfaction_of_each_occupied_room");
                _legendLow.text = Loc.T("overlay.unhappy");
                _legendHigh.text = Loc.T("overlay.content");
            }
            else if (stock)
            {
                _legendTitle.text = Loc.T("overlay.how_full_the_shelves_are_in");
                _legendLow.text = Loc.T("overlay.empty");
                _legendHigh.text = Loc.T("overlay.full");
            }
            else if (utility)
            {
                _legendTitle.text = Loc.T("overlay.reaching_each_floor_as_a_share", OverlayNames[_overlayChoice]);
                _legendLow.text = Loc.T("overlay.short");
                _legendHigh.text = Loc.T("overlay.full");
            }
            else
            {
                _legendTitle.text = Loc.T("overlay.over_built_floor", OverlayNames[_overlayChoice]);
                _legendLow.text = Loc.T("overlay.none");
                _legendHigh.text = Loc.T("overlay.worst");
            }
        }
    }
}
