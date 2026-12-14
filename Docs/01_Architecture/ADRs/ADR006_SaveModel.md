# ADR006: Save model

**Status:** Proposed. CLAUDE.md fixes the principle (state in plain C# models, version in the header, migration, backward-compatibility tests). The format details are proposed. The JSON library was chosen in sprint 1 (below) and is open to owner review under OD-21.

## Context

Saves must not depend on scene objects, must survive balance and content changes, and must be loadable by tests without Unity scenes.

## Decision (proposed)

- A save is the serialized `TowerState` plus a header with save format version, game version and blueprint hash. Schema in [DataSchemas.md](../DataSchemas.md), section 2.
- JSON text, compressed. Human-readable when decompressed, which helps debugging and bug reports.
- Blueprints are referenced by stable string ID.
- Derived data (floor regions, transport graph, route cache, overlay caches) is rebuilt on load, not saved. Trip batches in flight and elevator car states are saved, including their routes.
- Writes go to a temporary file and are renamed into place. Autosaves rotate through a fixed number of slots.
- Each save format version has a migration function to the next. Unknown or too-old versions are refused with a clear message.
- A fixture save from each milestone is kept in `SaveFixtures/` and loaded in tests. A round-trip test checks that save then load then N ticks matches N ticks without saving.
- **JSON library: none.** `SaveJson.cs` in the simulation assembly is a small writer, parser and reflection binder over public fields. Reasons: the simulation assembly may reference only `UnityEngine.CoreModule`; Unity's `JsonUtility` is in a different engine module and does not exist in the headless test build; Newtonsoft is a package reference and third-party code (OD-04). Floats are written with nine significant digits and doubles with seventeen, which round-trips them exactly; the save-and-continue test depends on that.
- The file is `{ "Header": {…}, "State": {…} }`: the header first, then `TowerState` as one object, rather than the state's fields at the top level.
- Fields marked `[NonSerialized]` are derived and are neither saved nor hashed. The state hash and the save binder walk the same field list, so a field cannot be hashed but not saved.
- Loading never throws. It returns false with a readable message for a malformed file, an unknown version, an unknown blueprint ID or overlapping rectangles.

## Consequences

- Save size grows with rooms and batches; compression keeps it small. If load time at benchmark scale is too long, a binary body with the same header is the fallback.
- Every new piece of simulation state must be added to the save model and the round-trip test will catch omissions.
- Renaming a blueprint ID breaks saves; IDs are retired, never renamed.
