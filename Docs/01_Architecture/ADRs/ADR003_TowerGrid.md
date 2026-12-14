# ADR003: Tower grid

**Status:** Proposed. Depends on OD-07 (view and floor-plate depth) and OD-08 (scale).

## Context

CLAUDE.md fixes grid-based placement and a 3D isometric view. It does not fix whether floors have depth. The grid shape decides room footprints, routing on a floor, overlays and art.

## Decision (proposed)

- Cells are addressed by `(column, floor, depth)`. Depth is fixed at 0: the tower is one room deep and shown as a cutaway.
- Floor 0 is the ground floor. Negative floors are below ground.
- A room is an axis-aligned rectangle of cells. A cell holds at most one room or transport element.
- Walkable cells on a floor form floor spans; a span is a contiguous run. Whether rooms themselves are walkable-through or a corridor strip is implied along every floor is a milestone 1 prototype question; the proposal is that every built cell on a floor is walk-connected to its neighbours, with no drawn corridors.
- The grid has fixed maximum bounds per save (OD-08) and is stored as flat arrays indexed by cell.
- Edits mark the touched floors dirty. Spans are rebuilt only for dirty floors when the build command is applied.
- Field layers (nuisance, desirability and others) are arrays over the same cell index so they can be drawn as overlays directly.

## Consequences

- Routing on a floor is one-dimensional, which keeps the transport graph small.
- Overlays are a flat coloured grid on the cutaway face.
- If OD-07 moves to a shallow plate, depth becomes greater than 1: the coordinate type and saves already carry it, but span building, routing on a floor, placement UI and room art all gain work.
- The camera cannot orbit freely; there is no back side to look at.
