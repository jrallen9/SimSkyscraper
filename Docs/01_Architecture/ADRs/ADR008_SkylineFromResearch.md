# ADR008: The skyline is read from research, not saved

Status: accepted (25 December 2026), on the owner's request for a city behind the tower that grows more futuristic as research unlocks.

## Context

The tower stood against one flat colour. The owner asked for a background city that changes with the higher research levels. It must stay behind the rooms and the overlays, and it must not become simulation state or a reason to change the save format.

## Decision

- `SkylineProgress` (simulation, pure C#) reads an **era** from 0 to 4 from the share of the tech tree the tower holds, each node weighed by its research cost (eras begin at 8%, 30%, 55% and 80%; first guesses). Single nodes add **features**: `tech.transit` puts maglev lines through the city, `tech.docking_port` sends shuttles up from it. Nothing is stored; a save from any version shows the right city.
- `SkylineView` (presentation) draws four layers behind the plot: sky, far, middle and near buildings. Every lot keeps its place and is rebuilt taller and newer as the era rises, so the city is seen to grow. The layers follow the camera sideways by different amounts. The near layer leaves the plot clear.
- It is drawn with the room material in flat shapes, but with no outlines and in hazy tones that follow the game clock (day, dusk, night), so rooms and overlays stay the strongest thing on screen.
- The layers are redrawn only when the era, a feature or the light changes. Flying craft, trains, the shuttle and roof beacons are separate meshes that are moved, not redrawn, on real time; they stand still while the game is paused.
- A test tower holds every room without research, so its city is well on. The debug console has a button that steps through the eras.

## Consequences

- The connections part-way up the tower that are proposed (elevated rail, air taxi decks, skybridges) each need one more node named in `SkylineProgress` and one more flag; the lanes of flying craft already leave the plot clear.
- The city drawn is an inland skyline with no landmark of any real place. Where the tower stands (the plan recommends a coastal city on Earth) is not yet the owner's ruling, so no coast is drawn.
- The era thresholds move when the tree grows, since they are shares of its whole cost.
