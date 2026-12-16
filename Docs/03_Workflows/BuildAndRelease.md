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

Open `Assets/Scenes/World.unity` and press Play. The game starts paused. Pick a tool on the left and click in the plot; building works while paused. Start with the Floor tool on the ground level.

| Input | Action |
|---|---|
| W A S D or arrow keys, or right mouse drag | Pan |
| Mouse wheel | Zoom |
| Space, 1, 2, 3, 4, 5, 6 | Pause, 1x, 2x, 4x, 8x, 16x, 32x. At 1x a game minute takes half a second |
| Floor tool | Drag sideways to lay floor on the level under the mouse. Hold Shift and click to fill the open space out to the nearest floor on that level. A floor can reach 4 tiles past the floor below it, then 3, 2 and 1 on the levels above. Basements go down to level -10 |
| Lobby | Click for the standard width, or press and drag sideways for any width |
| Elevator tool | Click for one floor, or press and drag up or down for more. It lays its own floor tile on each level and can stand in front of a room, but not in front of a door |
| Stairs tool | One flight, two floors. Place the next flight on the top landing to chain a stairwell |
| - and = | Cars of the elevator being placed |
| Select tool, click an elevator | Shows green handles above its top and below its bottom: drag one to extend the shaft, down into the basement too. The inspector has buttons to extend up by one floor and to add a car |
| O | Wait-time overlay |
| Esc | Back to the select tool |

The tower is seen from the side, with every floor on screen. The ground is the green band at the bottom and a thin orange frame marks the edge and the height limit of the plot. Tools act on the floor under the mouse. While a build tool is active, a white grid marks the columns and floors around the footprint, and a room preview shows a yellow door mark. People walk along the front of each floor. People waiting for an elevator stand in line beside it, one figure each: going up on its left, going down on its right, dark red once the landing overflows.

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

## Playtest zips (Windows and macOS)

`.github/workflows/build.yml` builds `SimSkyscraper-Windows-*.zip` and `SimSkyscraper-macOS-*.zip` on GitHub's Linux runners. Run it from **Actions > Playtest builds > Run workflow**, then download the zips from the run's Artifacts. Pushing a tag such as `v0.1.0` also attaches them to a prerelease on the Releases page. It needs the same prerequisites as the GameCI jobs above (`UNITY_CI_ENABLED`, the three Unity secrets, an editor image). While no image exists for the pinned version, use the `unityVersion` input to build with the newest published one, for example `6000.6.7f1`; that is a test-only workaround.

Opening the builds on another machine:

- Windows: unzip and run `SimSkyscraper.exe`. SmartScreen may warn because the build is unsigned; choose More info, then Run anyway.
- macOS: unzip, then in Terminal run `xattr -cr SimSkyscraper.app` once (the build is unsigned and not notarised), or right-click the app and choose Open.
