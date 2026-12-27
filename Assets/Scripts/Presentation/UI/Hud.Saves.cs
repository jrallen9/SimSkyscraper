using System;
using System.Collections.Generic;
using Game.Simulation.Core;
using Game.Simulation.Save;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The list of saved towers (Sprint5.md S5-02). "Load" in the top bar and Load Game on the title screen open one
    /// window that lists every save with its name, day, people, money and when it was saved, newest first. A save can be
    /// loaded or deleted from its row; deleting asks for a second click. In a game the window also saves the tower under a
    /// name, and asks before writing over a save that is already there. The quick save is one of the rows. The names, the
    /// order and the wording of each row come from <see cref="SaveSlots"/>, beside the rules.
    /// </summary>
    public sealed partial class Hud
    {
        private VisualElement _savesPanel, _savesRows, _saveAsRow;
        private TextField _saveName;
        private Button _saveAsButton;
        private Label _savesNote;
        private string _overwriteArmed = "";
        private string _deleteArmed = "";

        private bool SavesOpen { get { return _savesPanel != null && _savesPanel.style.display != DisplayStyle.None; } }

        private void BuildSavesPanel(VisualElement root)
        {
            _savesPanel = NewWindow(root, Loc.T("saves.saved_towers"), CloseSaves, 560);

            // Shown in a game only: a name and a button that saves the tower under it.
            _saveAsRow = new VisualElement();
            _saveAsRow.style.flexDirection = FlexDirection.Row;
            _saveAsRow.style.alignItems = Align.Center;
            _saveAsRow.style.marginTop = 6;
            _savesPanel.Add(_saveAsRow);
            _saveName = new TextField { maxLength = SaveSlots.MaxNameLength };
            _saveName.style.flexGrow = 1;
            _saveName.style.marginRight = 6;
            _saveName.RegisterValueChangedCallback(e => { _overwriteArmed = ""; RefreshSaveAsButton(); });
            _saveAsRow.Add(_saveName);
            _saveAsButton = NewButton(_saveAsRow, Loc.T("saves.save"), SaveAsClicked);
            _saveAsButton.style.backgroundColor = Active;

            _savesNote = Text(_savesPanel, "");
            _savesNote.style.whiteSpace = WhiteSpace.Normal;
            _savesNote.style.color = Faint;
            _savesNote.style.marginTop = 4;
            _savesNote.style.marginBottom = 6;

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.maxHeight = 460;
            _savesPanel.Add(scroll);
            _savesRows = scroll;
        }

        private void ToggleSaves()
        {
            if (SavesOpen) CloseSaves();
            else OpenSaves();
        }

        private void OpenSaves()
        {
            if (_savesPanel == null) return;
            if (NewGameOpen) CloseNewGame();
            if (GoalsOpen) ToggleGoals();
            bool onTitle = TitleOpen;
            _savesPanel.style.left = onTitle ? TitleColumnWidth + 32f : 250f;
            _savesPanel.style.top = onTitle ? 96f : 56f;
            _savesPanel.style.display = DisplayStyle.Flex;
            if (onTitle) _savesPanel.style.visibility = Visibility.Visible;
            _savesPanel.BringToFront();
            // Typing a name must not move the camera or press the game's keys.
            Rig.KeysEnabled = false;
            _overwriteArmed = "";
            _deleteArmed = "";
            _saveAsRow.style.display = onTitle ? DisplayStyle.None : DisplayStyle.Flex;
            if (!onTitle && Runner.Sim != null) _saveName.value = SaveSlots.SuggestName(Runner.Sim);
            _savesNote.text = onTitle ? Loc.T("saves.choose_a_tower_to_carry_on") : Loc.T("saves.save_this_tower_under_a_name");
            FillSaves();
        }

        private void CloseSaves()
        {
            if (!SavesOpen) return;
            _savesPanel.style.display = DisplayStyle.None;
            if (!TitleOpen && !LeaveOpen) Rig.KeysEnabled = true;
        }

        private void RefreshSaveAsButton()
        {
            string name = SaveSlots.CleanName(_saveName.value);
            bool armed = _overwriteArmed.Length > 0 && _overwriteArmed == SaveSlots.FileNameFor(name);
            _saveAsButton.text = armed ? Loc.T("saves.click_again_to_replace_it") : World.SaveExists(name) ? Loc.T("saves.save_over_it") : Loc.T("saves.save");
        }

        private void SaveAsClicked()
        {
            string name = SaveSlots.CleanName(_saveName.value);
            string file = SaveSlots.FileNameFor(name);
            // Writing over a save that is already there takes a second click.
            if (World.SaveExists(name) && _overwriteArmed != file)
            {
                _overwriteArmed = file;
                RefreshSaveAsButton();
                _savesNote.text = Loc.T("saves.a_save_named_like_is_already", name);
                return;
            }
            _overwriteArmed = "";
            string message;
            if (World.TrySaveAs(name, out message)) _unsaved.MarkSaved(Runner.Sim);
            _savesNote.text = message;
            Flash(message);
            FillSaves();
        }

        private static string LocalTime(SaveSlot slot)
        {
            DateTime utc;
            return SaveSlots.TrySavedAt(slot, out utc) ? utc.ToLocalTime().ToString("d MMM yyyy, HH:mm") : "";
        }

        /// <summary>The rows are made each time the window opens or a save is written or removed.</summary>
        private void FillSaves()
        {
            _savesRows.Clear();
            RefreshSaveAsButton();
            List<SaveSlot> slots = World.ListSaves();
            if (slots.Count == 0)
            {
                Label none = Text(_savesRows, Loc.T("saves.no_saved_towers_yet"));
                none.style.color = Faint;
                return;
            }
            for (int i = 0; i < slots.Count; i++)
            {
                SaveSlot slot = slots[i];
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.marginBottom = 8;
                _savesRows.Add(row);

                var words = new VisualElement();
                words.style.flexGrow = 1;
                words.style.flexShrink = 1;
                row.Add(words);
                Label name = Text(words, slot.Name);
                name.style.unityFontStyleAndWeight = FontStyle.Bold;
                name.style.whiteSpace = WhiteSpace.Normal;
                Label about = Text(words, SaveSlots.Describe(slot, LocalTime(slot)));
                about.style.fontSize = 12;
                about.style.whiteSpace = WhiteSpace.Normal;
                about.style.color = slot.Readable ? Faint : new Color(1f, 0.6f, 0.55f, 1f);

                var buttons = new VisualElement();
                buttons.style.flexDirection = FlexDirection.Row;
                buttons.style.flexShrink = 0;
                row.Add(buttons);
                if (slot.Readable)
                {
                    Button load = NewButton(buttons, Loc.T("saves.load"), () => LoadSlot(slot));
                    load.style.backgroundColor = Active;
                }
                bool armed = _deleteArmed == slot.Path;
                NewButton(buttons, armed ? Loc.T("saves.click_again_to_delete") : Loc.T("saves.delete"), () => DeleteSlot(slot));
            }
        }

        private void LoadSlot(SaveSlot slot)
        {
            bool onTitle = TitleOpen;
            string message;
            if (World.TryLoadSave(slot, out message))
            {
                CloseSaves();
                if (onTitle) HideTitle();
                _unsaved.MarkSaved(Runner.Sim);
                Flash(message);
            }
            else
            {
                _savesNote.text = message;
                if (onTitle) _titleMessage.text = message;
            }
        }

        private void DeleteSlot(SaveSlot slot)
        {
            // A save cannot be brought back, so the first click only asks.
            if (_deleteArmed != slot.Path)
            {
                _deleteArmed = slot.Path;
                _savesNote.text = Loc.T("saves.delete_it_cannot_be_brought_back", slot.Name);
                FillSaves();
                return;
            }
            _deleteArmed = "";
            _savesNote.text = World.DeleteSave(slot) ? Loc.T("saves.deleted", slot.Name) : Loc.T("saves.could_not_delete", slot.Name);
            FillSaves();
            if (TitleOpen) RefreshTitle();
        }
    }
}
