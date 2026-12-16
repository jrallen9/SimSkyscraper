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
- **Floor comes first (owner ruling, 16 December 2026: "you can not place rooms with out a floor").** Floor plate is its own layer under the cell contents: a cell either has plate or not, whatever stands on it. Rooms, corridors and transport shafts can only be placed where every cell has plate, on the ground floor too. This lets the player lay out floors and their outer walls on the lower levels first and fill in rooms and corridors afterwards.
- Support rule (overhangs are a later question): plate on floor 0 can be laid anywhere on the plot. Plate above ground needs plate directly below it. Plate below ground needs plate directly above it, so basements are dug downward from the ground floor. Because everything stands on plate, plate is the only thing that needs a support check.
- Demolition takes what stands on the floor first and leaves the plate; a rectangle that holds only bare plate removes the plate. Removing plate is refused if plate on the next floor rests on it.
- Outer walls are not simulated. The view draws a low wall along every plate edge that has no plate on the other side.
- The grid has fixed maximum bounds per save (proposed 64 columns by 32 rows; floors per OD-08) and is stored as flat arrays indexed by cell.
- Edits mark the touched floors dirty. Regions are rebuilt only for dirty floors when the build command is applied.
- Field layers (nuisance, desirability and others) are arrays over the same cell index so they can be drawn as overlays directly.

## Consequences

- Floor layout is a real design space: corridor length, room depth and window access all trade against each other.
- Walking on a floor is two-dimensional. Distances inside a region come from a per-floor flood fill, cached until the floor is dirty.
- The whole tower cannot be read from one cut face. The view needs a floor-selection mode, and overlays are per floor with a whole-tower summary.
- Room art needs to read from four sides and from above.
- Cell count per floor is much higher than in a one-room-deep tower; the performance budget in OD-08 must be restated and tested.
