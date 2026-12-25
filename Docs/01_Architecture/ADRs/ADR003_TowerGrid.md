# ADR003: Tower grid

**Status:** Accepted. Owner decision of 16 December 2026 (OD-07): the tower is a **side-on cross-section with floors one room deep**. This replaces the decision of 14 December 2026 (isometric view, floors several rooms deep with corridor cells), which is kept below as history. Plot size is Proposed (OD-08).

## Context

The first prototype used an isometric view over floors several rooms deep, with corridors as explicit cells. After playing it the owner found that "isometric corridors are hard to observe traffic flow and room placements", and that queues at the elevators could not be seen forming. The game is about moving people between floors, so the view has to show every floor, every shaft and every queue at once.

## Decision

- The tower is seen from the side. A cell is addressed by `(column, row, floor)`; the default plot has **one row**, so in practice a cell is a column on a floor. The row is kept in the address and in the save so that a deeper plot stays possible without a format change.
- Floor 0 is the ground floor. Floors -1 to -10 are basements.
- A room is a run of cells on one floor, one cell deep. A cell holds at most one room. Rooms cannot be turned; the rotation field stays in the data and is always 0. A room whose blueprint has a `MaxWidth` (the lobby) can be built to any width in its range, with cost and upkeep in proportion.
- **Stairs and elevators stand in front of rooms (owner ruling, 16 December 2026).** A shaft may share cells with a room, which is behind it in depth, but not with the cell of a room's door. A room placed behind a shaft that would cover its door is built flipped left to right, which moves the door to the same distance from the other end; a door in the very middle of a room (the three-cell apartment, counter and shops) steps one cell to the right instead. If that cell is covered too, the room is refused. Two shafts do not share cells, except that a flight of stairs may start on the landing where another ends, which chains flights into a stairwell.
- **An elevator starts one floor tall** and is extended upward or downward, into the basements too, up to its blueprint's span. **Stairs are one flight: two floors.** A shaft lays floor plate under itself on every level where there is none, at the normal price per tile, and that plate obeys the support rule like any other.
- **Floor comes first (owner ruling, 16 December 2026: "you can not place rooms with out a floor").** Floor plate is its own layer under the cell contents. Rooms can only be placed where every cell has plate, on the ground floor too.
- **The floor is the walkway.** A cell is walkable exactly when it has plate, whatever stands on it: people walk along the front of the floor, past the rooms. There are no corridor cells and no corridor command.
- An unbroken run of plate on one floor is a **floor region**. A gap in the plate splits a floor into two regions.
- A room is entered at its door cell (the cell of its first door, or its first cell if it has none). A room always stands on plate, so it always has a way in; whether it can be let depends on **reachability**: its region must connect, through stairs and elevators, to an entrance.
- Support rule (owner ruling, 16 December 2026). Ground floor: plate can be laid anywhere on the plot. Basements: level -1 anywhere across the plot; a deeper level only under plate on the level above. Above ground a floor may step out past the floors below it: a cell must be within 4 cells of plate one level down, within 3 of plate two levels down, 2 of three down, 1 of four down, and must have plate directly under it five levels down. Only plate carries; rooms and shafts support nothing.
- Demolition: one cell takes what is in front there, the shaft first and the room behind it on the next click. A wider rectangle takes every room and shaft in it. A rectangle that holds only bare plate removes the plate, unless plate that stays would then break the support rule, or people are standing on it.
- Outer walls are not simulated. The view draws a wall at each end of a run of plate.
- The plot has fixed bounds per save (proposed 96 columns, floors -10 to 130 since 19 December 2026; the grid was 40 floors before the sky lobby rule) and is stored as flat arrays indexed by cell.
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
