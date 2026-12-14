# ADR006: Save model

**Status:** Proposed. CLAUDE.md fixes the principle (state in plain C# models, version in the header, migration, backward-compatibility tests). The format details and the JSON library are open (OD-21).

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
- The JSON library is chosen when the save task starts and recorded here.

## Consequences

- Save size grows with rooms and batches; compression keeps it small. If load time at benchmark scale is too long, a binary body with the same header is the fallback.
- Every new piece of simulation state must be added to the save model and the round-trip test will catch omissions.
- Renaming a blueprint ID breaks saves; IDs are retired, never renamed.
