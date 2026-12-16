# ADR003: Tower grid

**Status:** Accepted. Owner decision of 16 December 2026 (OD-07): the tower is a **side-on cross-section with floors one room deep**. This replaces the decision of 14 December 2026 (isometric view, floors several rooms deep with corridor cells), which is kept below as history. Plot size is Proposed (OD-08).

## Context

The first prototype used an isometric view over floors several rooms deep, with corridors as explicit cells. After playing it the owner found that "isometric corridors are hard to observe traffic flow and room placements", and that queues at the elevators could not be seen forming. The game is about moving people between floors, so the view has to show every floor, every shaft and every queue at once.

## Decision

- The tower is seen from the side. A cell is addressed by `(column, row, floor)`; the default plot has **one row**, so in practice a cell is a column on a floor. The row is kept in the address and in the save so that a deeper plot stays possible without a format change.
- Floor 0 is the ground floor. Negative floors are below ground (not used yet).
- A room is a run of cells on one floor, one cell deep. A cell holds at most one room or transport element. Rooms cannot be turned; the rotation field stays in the data and is always 0.
- **Floor comes first (owner ruling, 16 December 2026: "you can not place rooms with out a floor").** Floor plate is its own layer under the cell contents. Rooms and transport shafts can only be placed where every cell has plate, on the ground floor too.
- **The floor is the walkway.** A cell is walkable exactly when it has plate, whatever stands on it: people walk along the front of the floor, past the rooms. There are no corridor cells and no corridor command.
- An unbroken run of plate on one floor is a **floor region**. A gap in the plate splits a floor into two regions.
- A room is entered at its door cell (the cell of its first door, or its first cell if it has none). A room always stands on plate, so it always has a way in; whether it can be let depends on **reachability**: its region must connect, through stairs and elevators, to an entrance.
- Support rule: plate on floor 0 can be laid anywhere on the plot. Plate above ground needs plate directly below it. Because everything stands on plate, plate is the only thing that needs a support check.
- Demolition takes what stands on the floor first and leaves the plate; a rectangle that holds only bare plate removes the plate. Removing plate is refused if plate on the next floor rests on it, or while people are standing on it.
- Outer walls are not simulated. The view draws a wall at each end of a run of plate.
- The plot has fixed bounds per save (proposed 96 columns, floors 0 to 40) and is stored as flat arrays indexed by cell.
- Edits mark the touched floors dirty. Regions are rebuilt only for dirty floors when the build command is applied.
- Field layers (nuisance, desirability and others) are arrays over the same cell index so they can be drawn as overlays directly.

## View

- An orthographic camera looks at the cut face. It pans along the columns and up the floors and zooms; there is no rotation and no selected floor.
- Rooms stand at the back of their floor. People are drawn in front of them, walking along the floor.
- People waiting for an elevator stand in line on the floor beside the shaft, one figure per person: going up on its left, going down on its right. The length of the line is the size of the queue.
- Build tools act on the floor under the mouse.

## Consequences

- Traffic can be read at a glance: every floor, shaft and queue is on screen at once.
- Layout on a floor is one-dimensional: what matters is how far a room is from the stairs and elevators, and where the shafts stand.
- Walking distance on a floor is the difference in columns. Shafts do not block the walkway.
- Room art only has to read from the front.
- Saves made with the deep-floor model (save format 1) cannot be loaded. Save format 2 starts with this model; loading a format 1 save is refused with a message that says why.

## History

14 December 2026: the owner chose an isometric view with floors several rooms deep, each floor a 2D grid, with explicit corridor cells and rooms that needed a door touching a walkable cell. Built in sprint 1 and played by the owner on 14 to 16 December 2026. Replaced by the decision above.
