using System.Collections.Generic;
using Game.Presentation.Controllers;
using Game.Simulation.Core;
using Game.Simulation.Save;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The title screen and the menu for leaving a game (owner's notes of 25 December 2026). The title screen is drawn over
    /// the world, with a ready-made tower running behind it against the skyline, and offers New Tower, Challenge Mode,
    /// Load Game and Exit Game. In a game, the red cross in the top bar opens a menu with Exit to Menu, Save and Main Menu,
    /// and Save and Exit Game; closing it goes back to the game. The words and the rules are in <see cref="TitleMenu"/>.
    /// </summary>
    public sealed partial class Hud
    {
        private VisualElement _title, _leave;
        private Label _titleMessage, _leaveNote;
        private readonly List<Button> _titleButtons = new List<Button>();
        private readonly List<Label> _titleHints = new List<Label>();
        private readonly UnsavedChanges _unsaved = new UnsavedChanges();
        private int _speedBeforeLeave;

        private static readonly Color TitleColumn = new Color(0.05f, 0.06f, 0.09f, 0.86f);
        private static readonly Color Scrim = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color Hover = new Color(0.3f, 0.52f, 0.85f, 1f);
        private static readonly Color Faint = new Color(0.72f, 0.76f, 0.82f, 1f);
        private const float TitleColumnWidth = 400f;

        private const float TitleFontSize = 46f, TitleFontSizeMin = 12f;
        private Label _titleName;

        /// <summary>
        /// Sets the name's size so it fits on one line inside the column: as large as <see cref="TitleFontSize"/> when
        /// there is room, smaller when the name is long or the column is narrow. Text width grows in step with font size,
        /// so the size is worked out from one measurement of the line as it is now.
        /// </summary>
        private void FitTitleName()
        {
            if (_titleName == null || _titleName.parent == null) return;
            VisualElement column = _titleName.parent;
            float room = column.resolvedStyle.width - column.resolvedStyle.paddingLeft - column.resolvedStyle.paddingRight;
            float current = _titleName.resolvedStyle.fontSize;
            if (float.IsNaN(room) || room <= 0f || current <= 0f) return;
            float width = _titleName.MeasureTextSize(_titleName.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;
            if (float.IsNaN(width) || width <= 0f) return;
            // A little under the room, so rounding never pushes the last letter out.
            float wanted = Mathf.Clamp(Mathf.Floor(current * (room - 2f) / width), TitleFontSizeMin, TitleFontSize);
            if (Mathf.Abs(wanted - current) >= 1f) _titleName.style.fontSize = wanted;
        }

        public bool TitleOpen { get { return _title != null && _title.style.display != DisplayStyle.None; } }
        private bool LeaveOpen { get { return _leave != null && _leave.style.display != DisplayStyle.None; } }

        private static VisualElement FullScreen(VisualElement root)
        {
            var layer = new VisualElement();
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.right = layer.style.top = layer.style.bottom = 0;
            layer.style.display = DisplayStyle.None;
            root.Add(layer);
            return layer;
        }

        /// <summary>A wide menu button that lights up under the pointer.</summary>
        private static Button MenuButton(VisualElement parent, string text, System.Action onClick)
        {
            Button button = NewButton(parent, text, onClick);
            button.style.fontSize = 20;
            button.style.width = 300;
            button.style.paddingLeft = 16;
            button.style.paddingTop = button.style.paddingBottom = 9;
            button.style.marginTop = 10;
            button.style.marginRight = 0;
            button.RegisterCallback<MouseEnterEvent>(e => { if (button.enabledSelf) button.style.backgroundColor = Hover; });
            button.RegisterCallback<MouseLeaveEvent>(e => button.style.backgroundColor = Idle);
            return button;
        }

        private void BuildTitle(VisualElement root)
        {
            // The title screen: a dark column on the left with the name and the four entries; the rest shows the world.
            _title = FullScreen(root);
            _title.style.flexDirection = FlexDirection.Row;
            var column = new VisualElement();
            column.style.width = TitleColumnWidth;
            column.style.backgroundColor = TitleColumn;
            column.style.paddingLeft = 48;
            column.style.paddingRight = 24;
            column.style.justifyContent = Justify.Center;
            _title.Add(column);

            Label name = Text(column, TitleMenu.GameTitle);
            name.style.fontSize = TitleFontSize;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            // One line, whatever the name and the window: never wrapped, and shrunk until it fits the column.
            name.style.whiteSpace = WhiteSpace.NoWrap;
            name.style.marginRight = 0;
            _titleName = name;
            column.RegisterCallback<GeometryChangedEvent>(e => FitTitleName());
            var rule = new VisualElement();
            rule.style.width = 72;
            rule.style.height = 4;
            rule.style.marginTop = 8;
            rule.style.marginBottom = 18;
            rule.style.backgroundColor = Active;
            column.Add(rule);

            _titleButtons.Clear();
            _titleHints.Clear();
            for (int i = 0; i < TitleMenu.Choices.Length; i++)
            {
                TitleChoice choice = TitleMenu.Choices[i];
                _titleButtons.Add(MenuButton(column, TitleMenu.Label(choice), () => TitleChosen(choice)));
                Label hint = Text(column, "");
                hint.style.fontSize = 12;
                hint.style.color = Faint;
                hint.style.whiteSpace = WhiteSpace.Normal;
                hint.style.marginTop = 3;
                _titleHints.Add(hint);
            }
            _titleMessage = Text(column, "");
            _titleMessage.style.whiteSpace = WhiteSpace.Normal;
            _titleMessage.style.marginTop = 16;
            _titleMessage.style.color = new Color(1f, 0.85f, 0.35f, 1f);
            Label version = Text(column, Loc.T("title.version", Application.version));
            version.style.position = Position.Absolute;
            version.style.left = 48;
            version.style.bottom = 20;
            version.style.fontSize = 11;
            version.style.color = Faint;

            // The leave menu: the game dimmed, one box in the middle.
            _leave = FullScreen(root);
            _leave.style.backgroundColor = Scrim;
            _leave.style.alignItems = Align.Center;
            _leave.style.justifyContent = Justify.Center;
            var box = new VisualElement();
            box.style.backgroundColor = Window;
            box.style.width = 380;
            box.style.paddingLeft = box.style.paddingRight = 24;
            box.style.paddingTop = 18;
            box.style.paddingBottom = 22;
            box.style.alignItems = Align.Center;
            _leave.Add(box);
            Label heading = Text(box, Loc.T("title.leave_this_tower"));
            heading.style.fontSize = 20;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.marginRight = 0;
            _leaveNote = Text(box, "");
            _leaveNote.style.whiteSpace = WhiteSpace.Normal;
            _leaveNote.style.unityTextAlign = TextAnchor.MiddleCenter;
            _leaveNote.style.marginRight = 0;
            _leaveNote.style.marginTop = 8;
            _leaveNote.style.marginBottom = 6;
            for (int i = 0; i < TitleMenu.LeaveChoices.Length; i++)
            {
                LeaveChoice choice = TitleMenu.LeaveChoices[i];
                MenuButton(box, TitleMenu.Label(choice), () => LeaveChosen(choice));
            }
            Button back = MenuButton(box, Loc.T("title.back_to_the_tower"), CloseLeave);
            back.style.marginTop = 22;
            back.style.backgroundColor = Color.clear;
            back.RegisterCallback<MouseLeaveEvent>(e => back.style.backgroundColor = Color.clear);
        }

        /// <summary>Puts the title screen over the world and hides the game's own panels under it. The tower behind it is the world's to choose.</summary>
        public void ShowTitle()
        {
            if (_title == null) return;
            if (NewGameOpen) CloseNewGame();
            if (GoalsOpen) ToggleGoals();
            if (SavesOpen) CloseSaves();
            _leave.style.display = DisplayStyle.None;
            VisualElement root = Document.rootVisualElement;
            foreach (VisualElement child in root.Children())
                if (child != _title && child != _leave) child.style.visibility = Visibility.Hidden;
            _title.style.display = DisplayStyle.Flex;
            _title.BringToFront();
            _titleMessage.text = "";
            Rig.KeysEnabled = false;
            if (World.Plot != null) World.Plot.ShowBorder(false); // the plot's orange frame is a building guide
            Tool.SetTool(ToolKind.Select);
            RefreshTitle();
            FitTitleName();
        }

        private void HideTitle()
        {
            if (!TitleOpen) return;
            if (NewGameOpen) CloseNewGame();
            if (SavesOpen) CloseSaves();
            _title.style.display = DisplayStyle.None;
            foreach (VisualElement child in Document.rootVisualElement.Children()) child.style.visibility = StyleKeyword.Null;
            Rig.KeysEnabled = true;
            if (World.Plot != null) World.Plot.ShowBorder(true);
        }

        private void RefreshTitle()
        {
            // Load Game opens the list of saves, so it is offered when any save can be read.
            List<SaveSlot> slots = World.ListSaves();
            bool hasSave = TitleMenu.AnyLoadable(slots);
            int scenarios = Runner.Sim != null ? Runner.Sim.Blueprints.Scenarios.Count : 0;
            for (int i = 0; i < _titleButtons.Count; i++)
            {
                TitleChoice choice = TitleMenu.Choices[i];
                _titleButtons[i].SetEnabled(TitleMenu.Enabled(choice, hasSave, scenarios));
                string hint = choice == TitleChoice.LoadGame ? TitleMenu.LoadHint(slots) : TitleMenu.Hint(choice, hasSave, scenarios, "");
                _titleHints[i].text = hint;
                _titleHints[i].style.display = hint.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void TitleChosen(TitleChoice choice)
        {
            _titleMessage.text = "";
            switch (choice)
            {
                case TitleChoice.NewTower: if (SavesOpen) CloseSaves(); OpenNewGame(NewGameMode.Sandbox); break;
                case TitleChoice.ChallengeMode: if (SavesOpen) CloseSaves(); OpenNewGame(NewGameMode.Scenarios); break;
                case TitleChoice.LoadGame: OpenSaves(); break;
                default: QuitNow(); break;
            }
        }

        /// <summary>
        /// After New Tower or a challenge was started from the window. On the title screen a game that started closes the
        /// title; one that could not start says why there, because the status line is hidden under the title.
        /// </summary>
        private void AfterStart(string message)
        {
            Flash(message);
            if (!TitleOpen) return;
            if (World.Backdrop == null) HideTitle();
            else _titleMessage.text = message;
        }

        /// <summary>The red cross in the top bar: pauses the game and asks how to leave it.</summary>
        private void OpenLeave()
        {
            if (_leave == null || TitleOpen || LeaveOpen) return;
            _speedBeforeLeave = Runner.Speed;
            Runner.SetSpeed(0);
            _leaveNote.text = TitleMenu.LeaveNote(_unsaved.Unsaved(Runner.Sim));
            _leaveNote.style.color = Color.white;
            _leave.style.display = DisplayStyle.Flex;
            _leave.BringToFront();
            Rig.KeysEnabled = false;
        }

        /// <summary>Back to the game as it was, at the speed it was running.</summary>
        private void CloseLeave()
        {
            if (!LeaveOpen) return;
            _leave.style.display = DisplayStyle.None;
            Rig.KeysEnabled = true;
            Runner.SetSpeed(_speedBeforeLeave);
        }

        private void LeaveChosen(LeaveChoice choice)
        {
            if (TitleMenu.Saves(choice))
            {
                string message;
                if (!World.TryQuickSave(out message))
                {
                    // Not saved, so nothing is left behind: stay in the menu and say why.
                    _leaveNote.text = Loc.T("title.the_tower_is_still_here", message);
                    _leaveNote.style.color = new Color(1f, 0.6f, 0.55f, 1f);
                    return;
                }
                _unsaved.MarkSaved(Runner.Sim);
            }
            if (TitleMenu.Quits(choice)) { QuitNow(); return; }
            if (!World.ShowBackdrop())
            {
                _leaveNote.text = Loc.T("title.the_title_screen_could_not_be");
                return;
            }
            _leave.style.display = DisplayStyle.None;
            ShowTitle();
        }

        /// <summary>Keys while the title screen or the leave menu is up. Returns true when one of them has the keyboard, so the game's own keys are skipped.</summary>
        private bool UpdateMenuKeys(Keyboard keys)
        {
            if (LeaveOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame) CloseLeave();
                return true;
            }
            if (SavesOpen)
            {
                // The window has a name field, so no key reaches the game while it is open.
                if (keys.escapeKey.wasPressedThisFrame) CloseSaves();
                return true;
            }
            if (!TitleOpen) return false;
            if (keys.escapeKey.wasPressedThisFrame && NewGameOpen) CloseNewGame();
            return true;
        }

        private static void QuitNow()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
