# ADR001: Pure C# deterministic tick simulation

**Status:** Accepted (fixed by CLAUDE.md). The determinism level and the tick length are Proposed, pending OD-16 and OD-17.

## Context

CLAUDE.md requires game rules in plain C# with no MonoBehaviours, a `SimulationRunner` that fires discrete ticks, speed settings of pause, 1x, 2x and 4x, trivial saves, and EditMode tests that run 10,000 or more ticks headless.

## Decision

- All rules and state live in the `Game.Simulation` assembly as plain C#. Its only Unity reference is `UnityEngine.CoreModule`, used for the `ScriptableObject` base of blueprint assets.
- `TowerSim.Tick()` advances the whole simulation by one fixed step. Nothing in the simulation reads frame time or wall-clock time.
- `SimulationRunner` in the presentation assembly is the only caller in the game. Speed changes the number of ticks per second, never the step size.
- Systems run in a fixed order with fixed cadences ([SystemMap.md](../SystemMap.md), section 4).
- Random numbers come from one seeded generator stored in the save. Collections whose order affects results are iterated in ID order.
- Proposed: one tick is one game minute at 5 ticks per second at 1x (OD-17). Proposed: same-build determinism, integer money, floats elsewhere (OD-16).

## Consequences

- The simulation can be tested, benchmarked and balanced without a scene.
- A bug report with a save and a build number can be replayed.
- Views must interpolate between ticks to look smooth.
- Slow frames slow the game down; ticks are never skipped or merged.
- Windows and macOS runs of the same save may drift apart under the proposed determinism level. Acceptable for a single-player game.
