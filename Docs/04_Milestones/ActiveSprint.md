# Active Sprint

**Milestone:** M1, Core Loop Slice ([Roadmap.md](Roadmap.md)).
**Sprint goal:** from an empty repository to a headless simulation in which people commute by elevator and rent is collected, plus a first on-screen tower to place rooms in.

This is the first set of tasks for M1, not the whole milestone. Tasks are in dependency order. Each has acceptance criteria and pointers to the docs an implementer needs. **(OD-nn)** refers to [OpenDecisions.md](../00_Context/OpenDecisions.md).

Status values: Todo, In progress, Blocked, Done.

## Blockers for the owner

These need an owner decision before the task that cites them can start. Everything else proceeds on the recommended options.

| ID | Decision | Blocks |
|---|---|---|
| B1 | Decided: C# on Unity 6.7 LTS (OD-01) | Nothing |
| B2 | Decided: layout accepted (OD-05) | Nothing |
| B3 | OD-04: confirm the licence before third-party code or contributors are added | Turning on the GameCI jobs in S1-02. The headless job already uses GitHub's own actions and NUnit as a test-only dependency; nothing third-party ships in the game |
| B6 | Done 14 December 2026: Unity Hub, editor 6000.7.0f1 and a Personal licence are on the development PC. Mac Build Support is not installed | Nothing. A CI licence secret is still needed for the GameCI half of S1-02 |
| B4 | Decided: floors are 2D grids several rooms deep (OD-07). The sub-decisions proceed on their proposals | Nothing |
| B5 | OD-03: title decided as SimSkyscraper. README reworded to "Futuristic Reimagining". Still open: get the title checked (owner) | Nothing technical; do before the repo is made public |

## Tasks

### S1-01. Create the Unity project and assemblies

Status: Done. The project imports and compiles in editor `6000.7.0f1` on the development PC (14 December 2026), `ProjectSetup.Run` installed URP 17.7.0, Input System 6.7.0 and Test Framework 1.9.0, and `Packages/` and `ProjectSettings/` are committed. The compiler reported UAL0010 and UAL0013 warnings about static fields in `EventBus.cs`, `Trips.cs`, `StateHasher.cs`, `ProjectSetup.cs` and `ArchitectureTests.cs`, these were fixed with `NoAutoStaticsCleanup` and the later runs show no warnings. The default render pipeline asset is now assigned and the URP assets are in `Assets/Settings/`.

- Create the project at the repo root with the decided editor version, URP, UI Toolkit, Input System and the Test Framework.
- Create the folder layout and the five assembly definitions from OD-05. Root namespace `Game`.
- Add `.gitignore` and `.gitattributes` for Unity; set text serialization and visible meta files.
- Add empty `Boot`, `World` and `_Sandbox` scenes.

Acceptance:

- The project opens with no errors or warnings in the console.
- `Game.Simulation` references nothing but `UnityEngine.CoreModule`. `Game.Tests` references only `Game.Simulation` and the test framework.
- An EditMode test in `Game.Tests` fails if any type in `Game.Simulation` derives from or references `MonoBehaviour`, `GameObject`, `Transform`, `Time` or `UnityEngine.Random`.
- The exact editor version is pinned and recorded in OD-01.

Context: [SystemMap.md](../01_Architecture/SystemMap.md) section 1, [AntiPatterns.md](../00_Context/AntiPatterns.md) A1.

### S1-02. Continuous integration

Status: In progress (B3, B6). A headless job runs the simulation tests with the .NET SDK on every push and pull request. GameCI has no image for `6000.7.0f1` yet (checked 14 December 2026; newest found `6000.6.7f1`), so the GameCI EditMode and Windows build jobs are written but switched off behind the repository variable `UNITY_CI_ENABLED`, and have never run. No workaround was chosen; waiting for the image is the default.

- GitHub Actions workflow using GameCI: run EditMode tests on every push and pull request; build a Windows player on the main branch.
- Confirm GameCI has an image for the pinned editor version. If not, report back before choosing a workaround (OD-01).

Acceptance:

- A push with a failing test shows a failed check; a passing push shows test results.
- The Unity licence secret is stored as a repository secret and appears in no file or log.
- The workflow file states the editor version in one place.

Context: CLAUDE.md "Build Lifecycle Tasks".

### S1-03. Tick core

Status: Done in the headless build (62 tests). Also passes in the Unity Test Runner (63 of 63 EditMode tests, 14 December 2026).

- `TowerSim` root with `Tick()`. `GameClock` (tick, minute, hour, day, day type). System scheduler with fixed order, cadence and offset.
- Command queue (applied at tick start, accepted or rejected with reason code). Event bus (queued in tick, delivered after).
- Seeded random generator held in state.
- State hash function over all simulation state, for determinism tests.

Acceptance:

- Two `TowerSim` instances given the same seed and the same commands have equal state hashes after 10,000 ticks.
- A test system registered with cadence 10 and offset 3 runs on exactly the expected ticks.
- An event raised during a tick reaches subscribers only after that tick's last system has run.
- 10,000 empty ticks complete in well under a second in an EditMode test, with zero allocations per tick after warm-up.

Context: [ADR001](../01_Architecture/ADRs/ADR001_DeterministicTickSimulation.md), [ADR007](../01_Architecture/ADRs/ADR007_CommandsAndEvents.md), SystemMap sections 2, 4, 5.

### S1-04. Blueprint definitions for the slice

Status: Done in the headless build. Assets under `Assets/Data` are generated from the in-code set by `Tools/Headless/AssetGen`; the test that compares assets with code runs only in the editor and passes there.

- Plain definition types `RoomDef`, `TransportDef`, `CohortArchetypeDef`, `BalanceDef` and a `BlueprintDatabase` keyed by string ID, with only the fields M1 uses.
- Matching ScriptableObject classes and a bake function. No CSV importer yet.
- Assets for: lobby, office, apartment, food shop, stairs, standard elevator; two cohort archetypes (resident, office worker); the M1 balance constants.
- A test helper that builds the same database in code.

Acceptance:

- The simulation code reads only the baked definitions; a test confirms no simulation system takes a ScriptableObject parameter.
- Baking the assets and building in code give equal databases (test).
- No tuning number appears as a literal in a simulation system; all come from `BalanceDef` or a definition.

Context: [DataSchemas.md](../01_Architecture/DataSchemas.md) section 1, [ADR005](../01_Architecture/ADRs/ADR005_BlueprintsAndDataPipeline.md).

### S1-05. Tower grid and placement commands

Status: Done in the headless build. Also passes in the Unity Test Runner (63 of 63 EditMode tests, 14 December 2026).

- Grid with `(column, row, floor)` cells. `PlaceRoom` (with rotation), `PlaceCorridor`, `PlaceTransport`, `Demolish` commands with validation: in bounds, cells free, support below (no floating rooms), placement flags. A room is flagged unreachable unless a door touches a walkable cell.
- Validation exposed as a read-only query for previews.
- Dirty-floor marking. Floor region builder (flood fill over walkable cells).

Acceptance:

- Each rejection reason has a test: out of bounds, overlap, unsupported, wrong floor for type.
- Placing a room of width 4 as one command marks its floor dirty once and rebuilds regions once.
- Demolishing a corridor cell that splits a floor produces two regions.
- `RoomPlaced` and `RoomRemoved` events carry the ID and cell rectangle.

Context: [ADR003](../01_Architecture/ADRs/ADR003_TowerGrid.md), AntiPatterns A6.

### S1-06. Transport graph, reachability and routing

Status: Done in the headless build. Also passes in the Unity Test Runner (63 of 63 EditMode tests, 14 December 2026).

- Graph of floor regions and the lobby entrance, with walk, stairs and elevator edges. Reachability flag per room. Shortest-cost routing with a route cache and dirty invalidation.

Acceptance:

- A room on a floor with no stairs or elevator is flagged unreachable and raises `RoomReachabilityChanged`; adding stairs clears it.
- Route cost matches Formulas.md section 3 on three hand-computed cases (walk only; stairs with the effort multiplier; elevator with a given wait).
- Editing floor 10 does not invalidate cached routes that use only floors 0 to 5 (test counts recomputations).

Context: [ADR004](../01_Architecture/ADRs/ADR004_TransportGraph.md), [Formulas.md](../02_Simulation/Formulas.md) section 3.

### S1-07. Cohorts, trip generation and elevator simulation

Status: Done in the headless build. The measured wait is within 50 percent of the section 2 estimate, not closer; see Formulas section 15. Also passes in the Unity Test Runner (63 of 63 EditMode tests, 14 December 2026).

- Cohorts on occupied rooms. Schedule-driven trip batches for work, home and food, plus outside commuters at the lobby. Batch merge and split.
- Stairs flow limit. Elevator cars with capacity, speed, stop time, queues and automatic dispatch (OD-18). Measured wait average. Patience, reroute, give-up and `TripFailed`.

Acceptance:

- People conservation holds on every tick of a 10,000-tick test (occupants equal people in rooms plus people in batches).
- With a fixed arrival rate below capacity, measured average wait is within a stated tolerance of the planning estimate in Formulas.md section 2; above capacity the queue grows and `QueueOverflow` is raised.
- No batch changes floor without occupying a stairs slot or an elevator car. A test with the elevator removed mid-trip shows batches rerouting or failing, never arriving.
- A batch that gives up returns to its origin and is counted as a failed trip.

Context: [ADR002](../01_Architecture/ADRs/ADR002_CohortAgentsAndTripBatches.md), Formulas sections 1 and 2, AntiPatterns D3.

### S1-08. Economy and occupancy, reduced

Status: Done in the headless build, with the weights in Formulas section 15. Constants are untuned: the scripted 20-floor tower has too few elevators and is strongly profitable. Also passes in the Unity Test Runner (63 of 63 EditMode tests, 14 December 2026).

- Integer-money ledger with categories. Build cost, daily rent with one slider per category, room and transport upkeep, structural upkeep, charter fee.
- Satisfaction from trip, rent, staff or customer factors with the stored breakdown. Grievance, warning, move-out with grace; move-in from a simplified demand value (job balance plus outside pull only).

Acceptance:

- Balance change each day equals the sum of that day's ledger entries (test).
- Dropping trip score to zero on an occupied room produces a warning event before a move-out, and the move-out is no sooner than `MoveOutGraceDays`.
- Restoring service before the grace period ends prevents the move-out, and grievance decays.
- A vacated room keeps its last breakdown with the top factor identified.
- A scripted 20-floor tower left alone for 10,000 ticks produces no NaN, no negative occupant count and no score outside 0 to 1.

Context: Formulas sections 7, 8 (reduced), 9, 10; AntiPatterns D1, D4, D5.

### S1-09. Minimal save and load

Status: Done in the headless build. JSON is written and read by a small reader and writer inside the simulation assembly (ADR006). Also passes in the Unity Test Runner (63 of 63 EditMode tests, 14 December 2026).

- Serialize `TowerState` with a header (format version 1, game version). Rebuild derived data on load. Choose the JSON library and record it in ADR006 (OD-21).

Acceptance:

- Save at tick 3,000, load, run to 6,000: state hash equals an uninterrupted run to 6,000.
- Loading a file with an unknown format version is refused with a clear error, not an exception.
- The save and load code references no scene object.

Context: [ADR006](../01_Architecture/ADRs/ADR006_SaveModel.md), DataSchemas section 2.

### S1-10. First on-screen tower

Status: In progress. Built and running in editor `6000.7.0f1` (14 December 2026): `SimulationRunner`, `CameraRig`, `TowerView`, `PlacementTool`, the UI Toolkit HUD with inspector and wait overlay, quick save and load, and `SceneSetup` which wires the World and Boot scenes. EditMode 64 of 64 and PlayMode 3 of 3 pass; the PlayMode tests cover the rebuild-without-hash-change and no-skipped-ticks criteria. A scripted play run (**Game > Debug > Play Smoke Test**) built rooms, corridors and stairs with no errors and a readable HUD. Not yet done: nobody has driven it with a real mouse and keyboard, so the "build the 20-floor tower by hand" criterion is unmet; pedestrians and elevator cars have not been seen on screen; the owner has played it and called the camera "good for now" (14 December 2026); the OD-07 sub-decisions on plate size and corridor rule are still not ruled on. Added from play feedback: placement grid, door markers, plot border, hourly move-ins from day one, 8x speed. Greybox limits: people are drawn on a straight line between the ends of a walk, and the wait overlay colours elevator shafts only.

- `SimulationRunner` with pause, 1x, 2x, 4x. Orthographic isometric camera with pan, zoom, four fixed rotations and floor selection that hides the floors above.
- Greybox room and transport views built from events and rebuilt from state on load. Elevator cars and a pooled sample of pedestrians drawn from live batches.
- Placement tool with a valid or invalid preview and the rejection reason.
- HUD: balance, date and time, speed. Room inspector with the satisfaction breakdown. One overlay (measured wait time per floor).

Acceptance:

- A person with a mouse can build the scripted 20-floor tower from S1-08 by hand and watch a morning rush.
- Deleting every view GameObject and triggering a rebuild restores the picture with no change to the state hash.
- UI updates come from events or once-per-tick snapshots; a code search finds no simulation mutation outside the command queue.
- At 4x the simulation does not skip ticks; if the frame cannot keep up, game time slows.
- The camera prototype has been shown to the owner and the OD-07 sub-decisions (view method, plate size, corridor rule) are recorded.

Context: SystemMap section 2, AntiPatterns A2, A3, A5, A8.

## After sprint 1

**Owner playtest notes.**

- 14 December 2026: camera placement is "good for now" (OD-07).
- 15 December 2026: a room must be able to take tenants as soon as it is built. Built as hourly move-ins (Formulas section 15).
- 15 December 2026: people move "very fast" at 1x; "okay for now" (OD-17). Walking was slowed in the first tuning pass.
- 16 December 2026: at 1x people and elevator cars are too fast to see a queue form. 1x slowed from 8 to 2 game minutes a second, with 16x and 32x added and movement smoothed between ticks (OD-17). The owner also asked to move from the isometric view to a 2D model; which 2D model is with the owner to choose (reopens OD-07).
- 16 December 2026: floor construction. Floor is built first, on the lower floors, before rooms are filled in; nothing can be placed without floor ([ADR003](../01_Architecture/ADRs/ADR003_TowerGrid.md)).
- 16 December 2026: the owner chose a **side-on cross-section with floors one room deep** over the isometric deep-floor view (decision card; OD-07, ADR003). Reason given: "isometric corridors are hard to observe traffic flow and room placements", and queues could not be seen forming. The sprint 1 criteria above that mention corridors, rotation or a selected floor describe the first prototype, not the current build.

**Done after the sprint.** Floor plate layer with the `PlaceFloor` command and Floor tool; first tuning pass on the M1 constants (Formulas section 15); extendable elevators with up to five cars; slower 1x with 16x and 32x; the side-on model: one-row plot of 96 columns, floor as the walkway, corridors retired, side camera, waiting lines drawn one figure per person, save format 2.

## Not in this sprint (rest of M1)

Further tuning of the M1 constants once the owner has played the first pass; first cel-shaded room as a look test; the one-page playtest handout; the external playtest and its write-up; fixture save for M1.

## Definition of done for any task

- Acceptance criteria pass, with EditMode tests where the criterion is testable.
- No anti-pattern in [AntiPatterns.md](../00_Context/AntiPatterns.md) is introduced.
- Any formula or schema that changed is updated in Formulas.md or DataSchemas.md in the same commit.
- Commits follow Conventional Commits (`feat:`, `fix:`, `balance:`, `perf:`, `docs:`, `test:`).
