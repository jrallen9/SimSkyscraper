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
- A list of several saves needs a save browser; until then Load Game means the quick save.
