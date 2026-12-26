# ADR009: The title screen is drawn over the World scene

Status: accepted (25 December 2026), on the owner's request for a title screen with New Tower, Challenge Mode, Load Game and Exit Game, and for the red cross in a game to open a menu with Exit to Menu, Save and Main Menu, and Save and Exit Game.

## Context

SystemMap.md planned a separate `MainMenu` scene between `Boot` and `World`. Everything on screen in `World` is made in code by `WorldBootstrap`, the blueprints are baked there, and the skyline the title wants as its backdrop lives there. A second scene would have to bake the blueprints again or carry them across, and scene files cannot be made or checked outside the Unity editor.

## Decision

- There is no `MainMenu` scene. `Boot` still loads `World`. `WorldBootstrap.ShowTitle` (true by default) starts the world with a ready-made tower (`SampleTower.Large`) running behind the title screen, which is a layer of the HUD (`Hud.Title.cs`). That tower is `WorldBootstrap.Backdrop`; it is never a game in progress and is never saved.
- New Tower and Challenge Mode open the New game window of step S4-08 on the sandbox options or on the scenarios. Load Game loads the one save that exists, the quick save.
- Leaving a game puts the backdrop tower back and shows the title again. The leave menu says whether anything is unsaved (`UnsavedChanges`: the clock or the count of commands differs from the last save, load or start). A save that fails keeps the player in the game.
- The words, their order and the rules for what can be chosen are in `TitleMenu` (simulation side, pure C#) so they are tested without Unity. The game's name is read from `TitleMenu.GameTitle` only.
- The editor's capture and smoke scripts set `ShowTitle` false before pressing Play, so they start on the empty plot as before.

## Consequences

- The title appears as soon as the world does, with a living tower behind it, and costs one more HUD layer.
- Returning to the title builds the backdrop tower again, which takes a moment on a slow machine.
- A list of several saves needs a save browser; until then Load Game means the quick save. **Built on 26 December 2026 (Sprint5.md S5-02), below.**

## The list of saves (26 December 2026)

- Load Game on the title screen and "Saves" in the top bar open one window, `Hud.Saves.cs`, that lists every saved tower newest first: its name, day, people, money and when it was saved. A row loads or deletes its save; deleting takes a second click, because a save cannot be brought back. In a game the window also saves the tower under a name the player types, and asks before writing over a save that is already there.
- The quick save is unchanged: one click on "Save", one file, `QuickSave.sav`. It is a row of the list. Named saves are one file each in a `Saves` folder beside it. The leave menu still writes the quick save.
- The rules are in `Game.Simulation.Save.SaveSlots`, pure C# with tests (`SaveSlotTests`): cleaning a typed name, the file a name is kept under (letters and digits only, so a name can never point outside the folder), reading only the header at the start of each file so a long list opens quickly, the order, and the wording of each row. Only files with the save extension inside those two places are ever deleted.
- A file that cannot be read, or that a newer version of the game made, is listed with the reason and can be deleted. It is never hidden.
- The save format is unchanged: the header already held the name, the time and the summary.
- Not built, and still milestone 6 as the roadmap has it: autosave, and recovery from a damaged save. Also not built: renaming a save, and a picture of the tower in each row.
