# Headless tools

These projects compile the simulation with the plain .NET 8 SDK, without the Unity editor. They exist so the simulation tests can run on any machine and in CI without a Unity licence. They are not part of the game build; Unity ignores everything outside `Assets/` and `Packages/`.

| Project | What it does |
|---|---|
| `UnityStubs` | Empty stand-ins for the few `UnityEngine` types the simulation and the architecture test name (`ScriptableObject`, `MonoBehaviour` and so on). |
| `Game.Simulation` | Compiles `Assets/Scripts/Simulation` as C# 9 against the stubs, with warnings as errors. |
| `Game.Tests` | Compiles `Assets/Scripts/Tests/EditMode` and runs it with NUnit. The same files run in the Unity Test Runner. |
| `AssetGen` | The CSV importer. Reads the number tables in `Assets/Data/Csv` (rooms, transports, cohorts, balance), applies them to the blueprint set in `TestBlueprints.cs` (which still says which rooms exist and holds doors, emitters and schedule curves), validates the result, then writes the blueprint assets under `Assets/Data` and `Docs/02_Simulation/EntityCatalog.md`. Edit a CSV cell, run the tool, commit. It stops without writing if a cell is wrong or a value is negative. Names and descriptions are not in the tables: they are in `Assets/Resources/Text/en.json` under the blueprint's id (ADR010), and the tool stops if a blueprint has no name there. The EditMode tests still run on the in-code numbers, so move a lasting change into `TestBlueprints.cs` as well. |

Run from the repository root:

```
dotnet test Tools/Headless/Game.Tests
dotnet run --project Tools/Headless/AssetGen -- .
```

The headless run does not replace the Unity EditMode run. It cannot see asmdef references, asset import, serialization by the editor or anything in `Game.Presentation`.

## Room previews

`Tools/RoomPreview` is separate from the projects above. It compiles the room drawings (`Assets/Scripts/Presentation/Views/CelRooms.*`) against its own small stand-ins for Unity, writes their shapes out, and `RenderRoomSheet.py` (needs Pillow) draws them as a picture. The command is at the top of that script. It shows shapes and colours only, and it is a quick check that the drawing code compiles; it does not replace seeing a room in the game.
