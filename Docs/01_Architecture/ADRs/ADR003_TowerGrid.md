# ADR003: Tower grid

**Status:** Accepted for the grid shape (owner decision on OD-07, 14 December 2026: isometric, floors several rooms deep, a 2D grid per floor). Plate size, corridor rule and view method are Proposed (OD-07 sub-decisions, OD-08).

## Context

CLAUDE.md fixes grid-based placement and a 3D isometric view. The owner has decided that each floor is a 2D grid several rooms deep. The grid shape decides room footprints, routing on a floor, overlays and art.

## Decision

- Cells are addressed by `(column, row, floor)`. Column and row are the two axes of a floor; floor is the vertical index.
- Floor 0 is the ground floor. Negative floors are below ground.
- A room is an axis-aligned box of cells: width by depth on one floor, and one or more floors tall. A cell holds at most one room, corridor or transport element.
- A room has one or more door cells on its edge, with a facing. Rooms can be rotated in 90-degree steps.
- **Corridors are explicit cells (proposed).** Corridor, lobby and transport cells are walkable. A room functions only if a door touches a walkable cell.
- Connected walkable cells on one floor form a **floor region**. Regions replace the one-dimensional spans of the earlier draft.
- Support rule (proposed; overhangs are a later question), as built in sprint 1: any cell on floor 0 can be built. A cell above ground needs a built cell directly below it. A cell below ground needs a built cell directly above it, so basements are dug downward from the ground floor. Demolition is refused if it would leave another cell unsupported.
- The grid has fixed maximum bounds per save (proposed 64 columns by 32 rows; floors per OD-08) and is stored as flat arrays indexed by cell.
- Edits mark the touched floors dirty. Regions are rebuilt only for dirty floors when the build command is applied.
- Field layers (nuisance, desirability and others) are arrays over the same cell index so they can be drawn as overlays directly.

## Consequences

- Floor layout is a real design space: corridor length, room depth and window access all trade against each other.
- Walking on a floor is two-dimensional. Distances inside a region come from a per-floor flood fill, cached until the floor is dirty.
- The whole tower cannot be read from one cut face. The view needs a floor-selection mode, and overlays are per floor with a whole-tower summary.
- Room art needs to read from four sides and from above.
- Cell count per floor is much higher than in a one-room-deep tower; the performance budget in OD-08 must be restated and tested.
