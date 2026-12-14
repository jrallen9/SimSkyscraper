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
