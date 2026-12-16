# ADR004: Transport graph and routing

**Status:** Accepted in principle (CLAUDE.md: transport as the circulatory system, pathfinding for sim people, dirty sub-graph updates, no rerouting everything per tile change). Graph shape follows ADR003 (side-on tower, a floor region is an unbroken run of floor plate; OD-07 decided 16 December 2026). Threading is Proposed, pending OD-21.

## Context

Every room must validate access. Congestion must throttle commutes, visits and deliveries. Routing must be cheap at tower scale and must not be recomputed globally on each edit.

## Decision

- **Nodes** are floor regions (connected walkable cells on one floor, ADR003) and entrances. **Edges** are: walking within a region (cost by walking distance between the two access points, from a cached per-floor flood fill), stairs and escalators between adjacent floors, and elevator service between any two floors a shaft serves (cost is ride time plus current smoothed wait).
- One structure, two permission sets: passenger and freight. Freight uses freight elevators and loading entrances; service staff may use service elevators.
- **Reachability**: a room functions only if a door touches a region that connects to at least one entrance on the passenger graph. Rooms that need goods also need a freight connection. Unreachable rooms are flagged, not silently ignored.
- **Routes** are computed region to region with a shortest-cost search and cached. A cache entry is invalidated when a component it uses is marked dirty.
- **Congestion feedback**: edge costs include a smoothed measured wait. Costs refresh on a cadence. A batch switches from its cached route only if the new one is better by a margin, to stop oscillation.
- **Dirty handling**: edits mark floors and shafts dirty; the graph is patched once when the build command applies.
- Batches already travelling keep their route unless a leg was removed, in which case they reroute from where they are. If no route exists the trip fails and is reported.
- Routing runs on the simulation thread, time-sliced. Moving it to a background task is allowed later if results are applied at a fixed tick (OD-21).

## Consequences

- Access, travel time and service reach all come from one structure.
- A tower of 130 floors has on the order of hundreds to a few thousand region nodes, so all-pairs caching is feasible. This is an estimate to verify with the benchmark.
- Wait-time feedback can cause route flapping; the margin and smoothing constants are tuning-critical.
- No crowd simulation inside a floor region in 1.0: walking is unconstrained, capacity limits are at vertical links and entrances.
