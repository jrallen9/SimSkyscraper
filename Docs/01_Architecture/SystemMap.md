# System Map

Status: first draft. Technical blueprint for the simulation and its boundary with Unity. **(OD-nn)** marks a dependency on [OpenDecisions.md](../00_Context/OpenDecisions.md); the recommended option is assumed. Decisions are recorded in [ADRs/](ADRs/).

## 1. Assemblies

Folder layout is per OD-05.

| Assembly | Folder | May reference | Contains |
|---|---|---|---|
| `Game.Simulation` | `Assets/Scripts/Simulation/` | `UnityEngine.CoreModule` only (plus one JSON library, OD-21) | All game rules and state, blueprint classes, save models |
| `Game.Presentation` | `Assets/Scripts/Presentation/` | `Game.Simulation`, UI Toolkit, Input System, URP | MonoBehaviours: runner, camera, tools, views, UI |
| `Game.Editor` | `Assets/Scripts/Editor/` | Both of the above, `UnityEditor` | CSV importer, build script, catalog export, validation |
| `Game.Tests` | `Assets/Scripts/Tests/EditMode/` | `Game.Simulation`, test framework | Unit and stress tests, save compatibility tests |
| `Game.Tests.PlayMode` | `Assets/Scripts/Tests/PlayMode/` | All runtime assemblies, test framework | Benchmark tower, view smoke tests |

Rules:

- `Game.Simulation` uses `UnityEngine` only for the `ScriptableObject` base class of blueprint assets. No `MonoBehaviour`, `GameObject`, `Transform`, `Time`, `Debug`, `UnityEngine.Random` or `Resources`. A test enforces this by scanning the assembly's type references.
- Nothing in `Game.Simulation` references `Game.Presentation`. Dependency flows one way.
- Five assemblies, not CLAUDE.md's three (OD-05, decided).

## 2. Simulation and presentation split

```
            commands (queued, applied at next tick start)
 Presentation ─────────────────────────────────────────► Simulation
   tools, UI                                               TowerSim.Tick()
   views      ◄─────────────────────────────────────────
            events (queued in tick, delivered after it)
            read-only queries and overlay arrays
```

- **`TowerSim`** is the simulation root: it owns `TowerState`, the `BlueprintDatabase`, the tick scheduler, the command queue and the event bus. It can be constructed and ticked with no Unity scene. Tests do exactly that.
- **`SimulationRunner`** is the only MonoBehaviour that calls `TowerSim.Tick()`. It accumulates real time and fires whole ticks at the current speed: paused 0, 1x 5, 2x 10, 4x 20 ticks per second (OD-17). It caps ticks per frame; if the cap is hit the game slows down, it never skips ticks.
- **Commands** are the only way presentation changes state. They are plain data (`PlaceRoom`, `Demolish`, `PlaceTransport`, `SetServedFloors`, `SetRentSlider`, `SetLevy`, `SetPolicy`, `PurchaseTech`). Game speed is not a command; it belongs to the runner. Each command is validated in the simulation and yields an accepted or rejected event with a reason code. Build previews use the same validation as a query, without enqueuing.
- **Events** are plain structs raised during a tick, queued, and delivered to subscribers after the tick completes, in raise order. Subscribers never see a half-updated state.
- **Queries** are read-only: room breakdowns for the inspector, ledger history for charts, overlay layers. Presentation may read them between ticks. Views interpolate motion between ticks on their own; that interpolation is never fed back.
- **Views are disposable.** On load, presentation rebuilds every view from `TowerState`. Pedestrian views are a pooled sample of live trip batches in camera view.

## 3. Core data structures

Details and field lists are in [DataSchemas.md](DataSchemas.md).

- **Tower grid.** Cells addressed by `(column, row, floor)`. The tower is a side-on cross-section one room deep, so the default plot has a single row (OD-07 decided 16 December 2026, [ADR003](ADRs/ADR003_TowerGrid.md)). Floor 0 is ground; negative floors are below ground. Each cell has floor plate or not, and holds the ID of the room or transport element occupying it, or none.
- **Floor regions.** An unbroken run of floor plate on one floor. The floor is the walkway: people walk along it past the rooms. Regions are the horizontal nodes of the transport graph.
- **Transport graph.** Nodes are floor regions and entrances. Edges are walking within a region, and stairs, escalators and elevator service between regions ([ADR004](ADRs/ADR004_TransportGraph.md)). There is a passenger graph and a freight graph over the same structure with different edge permissions.
- **Rooms.** A `RoomInstance` has a blueprint ID, cell rectangle, occupancy state, cohort, tenant tier (OD-14), satisfaction and desirability with their factor breakdowns, stock buffers and wear.
- **Cohorts and trip batches.** A cohort is the group of people attached to one room (residents of a home, staff of an office). A trip batch is a count of people travelling together from one room to another on one route ([ADR002](ADRs/ADR002_CohortAgentsAndTripBatches.md)).
- **Field layers.** Per-cell or per-room float arrays (nuisance by kind, desirability, service coverage by kind, wait time, footfall, stock fulfilment, utility supply ratio). Every layer implements one interface (`IOverlayLayer`: ID, value range, sample by cell or room) so any of them can be drawn as an overlay without new simulation code.
- **Ledger.** Integer money (OD-16), typed entries by category, daily and monthly totals kept for charts.

## 4. Tick order and cadence

One tick is one game minute; 1,440 ticks make a day (OD-17). Systems run in the fixed order below. A system with a cadence above 1 runs when `(tick + offset) % cadence == 0`; offsets are chosen so heavy systems do not land on the same tick. Systems marked "sliced" process a fixed share of rooms per run and complete a full pass over several runs.

| # | System | Cadence (ticks) | What it does |
|---|---|---|---|
| 1 | `CommandSystem` | 1 | Validates and applies queued commands. Marks grid regions and transport components dirty |
| 2 | `ClockSystem` | 1 | Advances time. Raises hour, day and month boundaries that later systems key on |
| 3 | `TopologySystem` | on dirty | Rebuilds dirty floor regions and transport components; invalidates affected routes; revalidates room reachability |
| 4 | `TripGenerationSystem` | 1 | Cohorts emit trip batches from schedule curves |
| 5 | `TransportSystem` | 1 | Moves batches along routes; runs queues, elevator cars, stairs and escalator flow; records wait and trip times |
| 6 | `RoutingSystem` | 15, sliced | Refreshes edge costs from smoothed waits; recomputes stale routes |
| 7 | `VisitSystem` | 1 | Resolves arrivals: work attendance, shop visits and sales, service use |
| 8 | `LogisticsSystem` | 5 | Stock consumption, reorders, dock arrivals, freight batches, production, waste (from milestone 3) |
| 9 | `UtilitySystem` | 10 | Supply, demand, buffers and rationing for power, water, waste (from milestone 3, OD-15) |
| 10 | `ServiceCoverageSystem` | 30, sliced | Assigns rooms to service facilities by travel time and capacity |
| 11 | `NuisanceSystem` | 60, on dirty | Recomputes nuisance fields around changed emitters |
| 12 | `DesirabilitySystem` | 60, sliced | Per-room desirability from height, access, nuisance, services, amenities |
| 13 | `SatisfactionSystem` | 60, sliced | Per-room satisfaction and its factor breakdown |
| 14 | `OccupancySystem` | daily | Grievance, move-out, move-in, tenant tier changes |
| 15 | `DemandSystem` | daily | Residential, Commercial, Workplace demand (OD-13) |
| 16 | `EconomySystem` | hourly accrual, daily settlement | Rent, levy, fees, upkeep, wages, charter fee; solvency state |
| 17 | `ProgressionSystem` | daily | Research points, unlock conditions, scenario goals (OD-11) |
| 18 | `EventFlush` | 1 | Hands the tick's events to the bus for delivery after the tick |

Notes:

- Daily systems run at a fixed tick of the day (03:00 game time) when traffic is low, in table order.
- `TopologySystem` runs only when a command marked something dirty. A drag that places twenty cells is one command and one rebuild.
- Milestone 1 implements systems 1 to 7, 13 to 16 and 18 in reduced form. See [Roadmap.md](../04_Milestones/Roadmap.md).
- The tick budget is in OD-08. Each system reports its last and peak duration to the debug console.

## 5. Event bus contracts

Events are immutable structs in `Game.Simulation.Core.Events`. They carry IDs and values, not object references. First-draft list:

| Event | Payload | Raised by |
|---|---|---|
| `CommandAccepted` / `CommandRejected` | command ID, reason code | CommandSystem |
| `RoomPlaced` / `RoomRemoved` | room ID, blueprint ID, cell rect | CommandSystem |
| `TransportPlaced` / `TransportRemoved` / `TransportChanged` | transport ID, blueprint ID, cells, served floors | CommandSystem |
| `TopologyChanged` | affected floors | TopologySystem |
| `RoomReachabilityChanged` | room ID, reachable | TopologySystem |
| `HourChanged` / `DayChanged` / `MonthChanged` | game time | ClockSystem |
| `RoomOccupancyChanged` | room ID, old state, new state, reason code | OccupancySystem |
| `RoomTierChanged` | room ID, old tier, new tier | OccupancySystem |
| `RoomWarningRaised` / `RoomWarningCleared` | room ID, warning kind, top factor | SatisfactionSystem, OccupancySystem |
| `TripFailed` | origin room, destination room, count, reason code | TransportSystem |
| `QueueOverflow` | transport ID, floor, queue length | TransportSystem |
| `StockLow` / `StockOut` | room ID, good ID | LogisticsSystem |
| `UtilityRationing` | utility kind, supply ratio | UtilitySystem |
| `DaySettled` | ledger summary by category, balance | EconomySystem |
| `SolvencyStateChanged` | old state, new state, days remaining | EconomySystem |
| `DemandChanged` | R, C, W values | DemandSystem |
| `TechUnlocked` / `MilestoneReached` | ID | ProgressionSystem |

Contract rules:

- Events report what happened; they never request an action. Requests are commands.
- High-frequency motion (elevator car positions, batch positions) is not sent as events. Views read it through queries each frame.
- Every `Rejected`, `Failed` and occupancy event carries a reason code that maps to player-readable text. This is how the "no hidden modifiers" rule reaches the UI.
- Adding a field to an event is allowed. Removing or changing one needs every subscriber updated in the same change.

## 6. Save model

Proposed in [ADR006](ADRs/ADR006_SaveModel.md).

- A save is a serialization of `TowerState` plus a header. Nothing is read from the scene.
- Header: save format version (integer), game version (semantic version), blueprint content hash, creation time, play statistics for the load screen.
- Body: clock and tick, random generator state, grid and rooms, transport elements and elevator car states, cohorts, trip batches in flight, stock and orders, field layers that cannot be recomputed cheaply, ledger, demand, progression, policies and sliders, pending commands.
- Derived data is not saved: floor regions, the transport graph, routes, overlay caches. They are rebuilt on load. A test asserts that save, load, tick N gives the same state hash as tick N without saving.
- Blueprints are referenced by stable string ID. A missing ID on load is reported by name; the room is replaced by a placeholder, the load does not crash.
- Format: JSON, compressed, written to a temporary file and then renamed so a crash cannot corrupt an existing save.
- Migration: a chain of functions keyed on save format version, each upgrading one version. If no path exists the game refuses the save with a clear message. Reference saves from each milestone live in `SaveFixtures/` and are loaded by tests.

## 7. Scenes and boot

- `Boot`: loads `World`. There is no `MainMenu` scene: the title screen is a layer of the HUD drawn over the world, with a ready-made tower running behind it (ADR009). `World` bakes the `BlueprintDatabase`.
- `World`: camera, runner, view roots and UI. Loaded additively. It holds no tower content; the tower is built from state.
- `_Sandbox`: prototyping scene, tracked in git, excluded from builds (OD-22).

## 8. Debugging and tests

- Debug console (development builds only): add money, set time, unlock tech, dump state hash, show per-system tick durations, toggle any overlay layer.
- EditMode tests construct `TowerSim` from a small in-code blueprint set or `Blueprints.json` (OD-06) and run thousands of ticks. Invariants checked on every stress run: no NaN or infinity in any field, money conserved (ledger entries sum to balance change), people conserved (cohort counts equal people in rooms plus people in batches), no trip batch older than `MaxTripAgeTicks`.
