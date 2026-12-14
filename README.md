# SimSkyscraper
Futuristic Reimagining of Retro game SimTower and Yoot's Tower

## Status

Sprint 1: the simulation core (tick loop, tower grid, routing, elevators, rent and upkeep, save and load) exists as plain C# under `Assets/Scripts/Simulation` with tests. Nothing is on screen yet.

- Planning and design docs: `Docs/`. Current work: `Docs/04_Milestones/ActiveSprint.md`.
- Run the simulation tests without Unity: `dotnet test Tools/Headless/Game.Tests` (.NET 8 SDK).
- Open in Unity 6.7 LTS (`6000.7.0f1`): see `Docs/03_Workflows/BuildAndRelease.md`.
