# ADR005: Blueprints and the data pipeline

**Status:** Proposed. Depends on OD-06.

## Context

CLAUDE.md says "Data: JSON resource files", "Drive data with ScriptableObjects", "Use ScriptableObjects as read-only blueprints" and "Build a CSV importer early". The three formats need distinct roles. Headless tests must not need the asset database.

## Decision (proposed)

- **CSV** files under `Assets/Data/Csv/` are where bulk numeric balance data is edited.
- An editor **importer** creates and updates **ScriptableObject** blueprint assets from the CSVs. For fields with a CSV column the CSV wins. Fields with no column (prefab references, icons) are edited in the inspector.
- At load, blueprint assets are **baked** into immutable plain definitions (`RoomDef`, `TransportDef`, `BalanceDef` and others) held in a `BlueprintDatabase`. The simulation reads only these. Presentation-only fields are not baked.
- An editor export writes the baked database to **`Blueprints.json`** for headless tests, and to `Docs/02_Simulation/EntityCatalog.md` for documentation.
- Runtime state is held in plain instances (`RoomInstance` and others) that reference a definition by stable string ID. The simulation never writes to a definition.
- A pre-build step re-runs the import and validation and fails the build on errors.

## Consequences

- Balance changes are spreadsheet edits followed by one import.
- Tests run from JSON or in-code definitions with no assets.
- There are two representations of a blueprint (asset and baked definition); the bake code must be kept in step with the schema, and a test checks that every baked field is populated.
- Loading blueprints from JSON at runtime, for mods, stays possible later because the simulation depends only on the baked form.
