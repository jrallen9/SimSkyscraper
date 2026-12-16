# Build and Release

Sprint 1 state. Versioning, changelog generation and store upload are added when the first player build exists.

## Editor version

The editor version is stated in one place, `ProjectSettings/ProjectVersion.txt` (currently `6000.7.0f1`, Unity 6.7 LTS). CI reads it from there. Change it only by opening the project in the new editor and committing the file Unity rewrites.

## First open on a new machine

`Packages/` and `ProjectSettings/` are committed, so a fresh clone opens directly:

1. Install Unity Hub and editor `6000.7.0f1` with Windows Build Support (and Mac Build Support on a Mac).
2. Add the repository root in Unity Hub and open it.
3. Open **Window > General > Test Runner** and run the EditMode tests. From a command line: `Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile Logs/editmode.log`.

**Game > Setup > Apply Project Setup** (`Game.Editor.ProjectSetup.Run`) is what installed the packages and settings. Run it in batch mode without `-quit`, so it can finish installing packages before the editor exits.

## Playing the current build

Open `Assets/Scenes/World.unity` and press Play. The game starts paused. Pick a tool on the left and click on the ground plane; building works while paused.

| Input | Action |
|---|---|
| W A S D or arrow keys, or right mouse drag | Pan |
| Mouse wheel | Zoom |
| Q, E | Turn the view a quarter turn |
| R, F or Page Up, Page Down | Floor up, floor down (floors above the selected one are hidden) |
| Space, 1, 2, 3, 4, 5, 6 | Pause, 1x, 2x, 4x, 8x, 16x, 32x. At 1x a game minute takes half a second |
| T | Turn the room being placed |
| Floor tool | Drag out floor first; rooms, corridors, stairs and elevators only go on floor |
| [ and ], - and = | Floors and cars of the elevator or stairs being placed. The span shortens to the floors that are built |
| Select tool, click an elevator or stairs | Shows a green handle above its top floor: drag it up to extend over built floors. The inspector has buttons to extend by one floor and to add a car |
| O | Wait-time overlay |
| Esc | Back to the select tool |

The building plot is the darker ground slab; an orange border marks its edge at the height of the selected floor. While a build tool is active, a white grid follows the footprint two cells out on the working floor, and a wider blue grid is drawn over the floor below. A room shows a door post on the side it opens to. On the preview the tile in front of the door is cyan when a walkway is already there and yellow when one is still needed.

**Game > Setup > Build World Scene** (`Game.Editor.SceneSetup.Run`) recreates the scene wiring, the HUD panel settings and the render pipeline assets if they are ever lost. **Game > Debug > Play Smoke Test** builds a small tower in play mode and saves a screenshot to `Logs/smoke.png`.

## Tests without Unity

```
dotnet test Tools/Headless/Game.Tests
```

See `Tools/Headless/README.md`. This is the check CI runs on every push and pull request.

## CI

`.github/workflows/ci.yml` has four jobs:

| Job | Runs | Needs |
|---|---|---|
| Simulation tests (headless) | Every push and pull request | Nothing |
| Read editor version | Every push and pull request | Nothing |
| EditMode tests (Unity), via GameCI | Only when the repository variable `UNITY_CI_ENABLED` is `true` | A GameCI editor image for the pinned version; repository secrets `UNITY_LICENSE`, `UNITY_EMAIL`, `UNITY_PASSWORD` |
| Windows build, via GameCI | As above, and only on pushes to `main` | As above |

The two GameCI jobs are off. On 14 December 2026 the Docker registry had no `unityci/editor` image for `6000.7.0f1` (the newest found was `6000.6.7f1`), and no Unity licence exists for this project yet. The GameCI jobs have never run and should be treated as a draft until their first green run.

To turn them on: confirm the image exists, add the three secrets under **Settings > Secrets and variables > Actions**, then add the variable `UNITY_CI_ENABLED` with value `true`. The licence goes only in the secret, never in a file.
