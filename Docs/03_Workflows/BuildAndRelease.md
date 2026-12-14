# Build and Release

Sprint 1 state. Versioning, changelog generation and store upload are added when the first player build exists.

## Editor version

The editor version is stated in one place, `ProjectSettings/ProjectVersion.txt` (currently `6000.7.0f1`, Unity 6.7 LTS). CI reads it from there. Change it only by opening the project in the new editor and committing the file Unity rewrites.

## First open on a new machine

No `Packages/manifest.json` or project settings are committed yet, because the package versions that ship with the pinned editor could not be checked without the editor (see ActiveSprint S1-01). On first open:

1. Install Unity Hub and editor `6000.7.0f1` with Windows Build Support (and Mac Build Support on a Mac).
2. Open the repository root as a project. Unity creates `Packages/`, `ProjectSettings/` and `Library/`.
3. Run **Game > Setup > Apply Project Setup**. It installs URP, the Input System and the Test Framework, sets text serialization and visible meta files, and adds the three scenes to the build list. From a command line: `Unity -batchmode -quit -projectPath . -executeMethod Game.Editor.ProjectSetup.Run`.
4. Open **Window > General > Test Runner** and run the EditMode tests.
5. Commit `Packages/` and `ProjectSettings/`.

`ProjectSetup.cs`, the three scene files and the `.meta` files in this repository were written by hand and have not been opened in the editor yet. Expect Unity to rewrite some of them on first import; commit what it writes.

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
