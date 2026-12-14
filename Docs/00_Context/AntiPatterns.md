# Anti-Patterns

Forbidden patterns, restated for a tower from CLAUDE.md's "What NOT to Do" and its architecture rules. Each entry gives the rule, what it looks like in this game, and what to do instead. A change that breaks one of these needs an ADR that says why.

Where the original is written in city terms (roads, tiles, cities), the tower reading is given. Constants named here are defined in [Formulas.md](../02_Simulation/Formulas.md).

## Design anti-patterns

### D1. Instant death spirals

**Forbidden:** a short elevator jam or power dip causes tenants to leave at once, which cuts income, which forces cuts, which causes more leaving.

**Instead:** every failure passes through a buffer. Rooms accumulate grievance over in-game days before a tenant leaves (`MoveOutGraceDays`). Stock, power and water have buffers that drain before any penalty starts. Recovery thresholds sit above failure thresholds so states do not flicker. The player gets a visible warning at the start of the grace period, not the end.

### D2. Snowball treasury

**Forbidden:** income that grows linearly with floors while problems stay flat, so a tall tower prints money.

**Instead:** costs that grow faster than height (structural upkeep, wear), transport that gets harder with height (longer trips, transfers, shaft space taking rentable area), tenant tiers that expect more services, and fixed upkeep on top-tier rooms. A stress test must show that a large tower left alone trends toward break-even or loss, not unlimited profit.

### D3. Rubber-banding and fake simulation

**Forbidden:** people or goods that teleport, queues that silently clear, deliveries that arrive when no route exists, trips that complete off screen to hide a routing failure.

**Instead:** every trip and every delivery moves through the transport graph and consumes real capacity. A trip that cannot complete fails visibly and is counted. Visual pedestrians and freight carts are samples of real batches; abstraction is in the drawing, never in the math.

### D4. Hidden modifiers

**Forbidden:** penalties for noise, long commutes, missing services or high rent that exist only inside a formula.

**Instead:** each room exposes a breakdown record with every factor, its weight and its current value. The inspector shows it. If a tenant leaves, the last breakdown is kept and shown on the vacant room. Every field that feeds a formula has an overlay.

### D5. All-or-nothing thresholds

**Forbidden:** 99% coverage is fine and 100% load is catastrophe; a shop with one unit of stock sells normally and with zero sells nothing and closes.

**Instead:** smooth curves (`Smoothstep`, soft caps) so a partial shortage gives a proportional, recoverable penalty. A hard gate is allowed only for build rules the player sees while placing (for example, a room needs a walkable connection).

### D6. Over-engineered agent AI before the loop is fun

**Forbidden:** named individuals, bespoke daily schedules, social relationships or detailed crowd steering before the build, move, earn loop is proven.

**Instead:** cohorts per room with schedule curves and shortest-cost routing. Add depth only where the player can see it and act on it.

### D7. Free wins from sliders and policies

**Forbidden:** a rent or levy setting, or a policy, that is simply best.

**Instead:** every slider and policy trades money for a specific, stated systemic effect, and extreme settings cost demand and satisfaction on a smooth curve.

### D8. Derivative content

**Forbidden:** names, characters, art, room rosters, rating structures or terminology taken from an existing game, novel or show.

**Instead:** genre mechanics are fine; content and setting are invented for this game or left as open items.

## Architecture anti-patterns

### A1. MonoBehaviours or scene types in the simulation

**Forbidden:** `MonoBehaviour`, `GameObject`, `Transform`, `Time.deltaTime`, `UnityEngine.Random`, UI or input types anywhere under `Simulation/`.

**Instead:** plain C# in the `Game.Simulation` assembly, which may reference only `UnityEngine.CoreModule`, and uses it only for blueprint asset classes (see OD-06, OD-21). The assembly definition enforces this; a test scans the assembly for forbidden type references.

### A2. One object per person

**Forbidden:** a GameObject, `Update()` loop or NavMeshAgent per resident, worker, visitor or freight item.

**Instead:** cohorts per room and trip batches held in plain arrays, updated in batched ticks. The presentation layer draws a pooled, capped sample of pedestrians for what the camera can see (`MaxVisiblePedestrians`).

### A3. Simulation driven by frame time

**Forbidden:** economy, demand, routing or transport math inside `Update()` or scaled by `Time.deltaTime`.

**Instead:** `SimulationRunner` (the one MonoBehaviour allowed to call the simulation) fires discrete ticks. Speed settings change ticks per second, never the size of a tick.

### A4. Everything every tick

**Forbidden:** recomputing desirability, service coverage, demand and routes for the whole tower on each tick.

**Instead:** each system has a cadence and a stagger offset (see the tick table in [SystemMap.md](../01_Architecture/SystemMap.md)). Heavy work is sliced across ticks. Background threads are an option only where the result is applied at a fixed tick so the outcome stays deterministic (OD-21).

### A5. State stored in the scene

**Forbidden:** treating a prefab's position, a renderer's state or a UI field as the truth about the tower.

**Instead:** all state is in serializable simulation data. Views are rebuilt from that state at load. Deleting every GameObject in the scene must lose nothing.

### A6. Global recomputation on each edit

**Forbidden:** rebuilding the whole transport graph or re-running every route when the player places one room or drags a corridor across twenty cells.

**Instead:** edits mark the affected floor regions and transport components dirty. Recalculation runs once when the build action commits (mouse release or confirm), and only for dirty parts.

### A7. Balance data in code or prefabs

**Forbidden:** costs, rents, capacities, rates or curve constants as literals in C# or serialized on prefabs.

**Instead:** blueprints are read-only data (OD-06). Mutable state lives in runtime instances that reference a blueprint by stable ID. Simulation code never writes to a blueprint.

### A8. UI that polls or mutates the simulation

**Forbidden:** UI code reading simulation objects every frame to detect change, or writing to simulation state directly.

**Instead:** UI and views receive events and read snapshots. They change the simulation only by enqueuing commands, which are applied at the start of the next tick.

### A9. Nondeterminism in the simulation

**Forbidden:** wall-clock time, unseeded random numbers, iteration over unordered collections where order affects results, or results that depend on frame rate or thread timing.

**Instead:** one seeded random generator stored in the save, stable iteration order (by ID), and the same inputs giving the same state on the same build. The level of cross-platform determinism is OD-16.

### A10. Saves that scrape the scene or break silently

**Forbidden:** save code that walks GameObjects; save files with no version; blueprint references by asset path or array index.

**Instead:** the save is a serialization of simulation state with a header holding the game version and save format version. Blueprints are referenced by stable string ID. Old saves are either migrated or refused with a clear message. Reference saves from each milestone are loaded in tests.

### A11. Third-party code mixed into project folders

**Forbidden:** Asset Store or vendor packages unpacked into `Scripts/`, `Art/` or `Data/`.

**Instead:** they live in the isolated third-party folder (location per OD-05). The simulation assembly never references them.

### A12. Test and debug content in release builds

**Forbidden:** the sandbox scene, the debug console or cheat commands shipping in a release build.

**Instead:** the build script excludes them and a pre-build check fails the build if they are included.
