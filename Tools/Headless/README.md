# Headless tools

These projects compile the simulation with the plain .NET 8 SDK, without the Unity editor. They exist so the simulation tests can run on any machine and in CI without a Unity licence. They are not part of the game build; Unity ignores everything outside `Assets/` and `Packages/`.

| Project | What it does |
|---|---|
| `UnityStubs` | Empty stand-ins for the few `UnityEngine` types the simulation and the architecture test name (`ScriptableObject`, `MonoBehaviour` and so on). |
| `Game.Simulation` | Compiles `Assets/Scripts/Simulation` as C# 9 against the stubs, with warnings as errors. |
| `Game.Tests` | Compiles `Assets/Scripts/Tests/EditMode` and runs it with NUnit. The same files run in the Unity Test Runner. |
| `AssetGen` | Writes the blueprint assets under `Assets/Data` from the in-code milestone 1 set in `TestBlueprints.cs`. A stopgap until the CSV importer exists (ADR005). |

Run from the repository root:

```
dotnet test Tools/Headless/Game.Tests
dotnet run --project Tools/Headless/AssetGen -- .
```

The headless run does not replace the Unity EditMode run. It cannot see asmdef references, asset import, serialization by the editor or anything in `Game.Presentation`.
