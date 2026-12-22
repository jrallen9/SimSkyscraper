using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Tooltips in the running game. Unity shows <see cref="VisualElement.tooltip"/> only in the editor's own
    /// windows, so the HUD draws its own: one label, shown beside the pointer while it is over any element
    /// (or a child of one) that has tooltip text. Nothing has to register; setting <c>tooltip</c> is enough.
    /// </summary>
    public sealed partial class Hud
    {
        private const float TipMaxWidth = 280f;
        private Label _tip;
        private VisualElement _tipOwner, _tipHookedRoot;

        /// <summary>Call last in Build, so the tip is drawn over everything else.</summary>
        private void BuildTooltip(VisualElement root)
        {
            _tip = new Label();
            _tip.pickingMode = PickingMode.Ignore;
            _tip.style.position = Position.Absolute;
            _tip.style.maxWidth = TipMaxWidth;
            _tip.style.whiteSpace = WhiteSpace.Normal;
            _tip.style.fontSize = 12;
            _tip.style.color = new Color(0.95f, 0.95f, 0.97f, 1f);
            _tip.style.backgroundColor = new Color(0.03f, 0.03f, 0.05f, 1f);
            _tip.style.borderTopWidth = _tip.style.borderBottomWidth = _tip.style.borderLeftWidth = _tip.style.borderRightWidth = 1;
            Color edge = new Color(0.45f, 0.48f, 0.55f, 1f);
            _tip.style.borderTopColor = _tip.style.borderBottomColor = _tip.style.borderLeftColor = _tip.style.borderRightColor = edge;
            _tip.style.paddingLeft = _tip.style.paddingRight = 6;
            _tip.style.paddingTop = _tip.style.paddingBottom = 4;
            _tip.style.display = DisplayStyle.None;
            _tipOwner = null;

            root.Add(_tip);
            // Build runs again when the view is rebuilt, on the same root: hook the root once only.
            if (_tipHookedRoot == root) return;
            _tipHookedRoot = root;
            // These events bubble, so the root hears them for every element under it.
            root.RegisterCallback<PointerOverEvent>(e => ShowTipFor(root, e.target as VisualElement, e.position));
            root.RegisterCallback<PointerMoveEvent>(e => { if (_tipOwner != null) PlaceTip(root, e.position); });
            root.RegisterCallback<PointerOutEvent>(e => HideTip());
            root.RegisterCallback<PointerDownEvent>(e => HideTip(), TrickleDown.TrickleDown);
        }

        /// <summary>The nearest element at or above this one that has tooltip text, or null.</summary>
        internal static VisualElement TipOwner(VisualElement element)
        {
            for (VisualElement e = element; e != null; e = e.parent)
                if (!string.IsNullOrEmpty(e.tooltip)) return e;
            return null;
        }

        private void ShowTipFor(VisualElement root, VisualElement target, Vector3 pointer)
        {
            VisualElement owner = TipOwner(target);
            if (owner == null) { HideTip(); return; }
            _tipOwner = owner;
            _tip.text = owner.tooltip;
            _tip.style.display = DisplayStyle.Flex;
            _tip.BringToFront();
            PlaceTip(root, pointer);
        }

        private void HideTip()
        {
            _tipOwner = null;
            if (_tip != null) _tip.style.display = DisplayStyle.None;
        }

        /// <summary>Below and to the right of the pointer, pulled back inside the screen at the right and bottom edges.</summary>
        private void PlaceTip(VisualElement root, Vector3 pointer)
        {
            Vector2 local = root.WorldToLocal(new Vector2(pointer.x, pointer.y));
            float width = root.resolvedStyle.width, height = root.resolvedStyle.height;
            float tipWidth = _tip.resolvedStyle.width, tipHeight = _tip.resolvedStyle.height;
            if (float.IsNaN(tipWidth) || tipWidth <= 0f) tipWidth = TipMaxWidth;
            if (float.IsNaN(tipHeight) || tipHeight <= 0f) tipHeight = 40f;
            float x = local.x + 14f, y = local.y + 18f;
            if (!float.IsNaN(width) && x + tipWidth > width) x = Mathf.Max(0f, width - tipWidth);
            if (!float.IsNaN(height) && y + tipHeight > height) y = Mathf.Max(0f, local.y - tipHeight - 6f);
            _tip.style.left = x;
            _tip.style.top = y;
        }
    }
}
