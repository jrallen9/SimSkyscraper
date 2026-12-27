# Feature Spec Template

Copy this file to `Docs/03_Workflows/Specs/FeatureSpec_<Name>.md` (a proposed location; CLAUDE.md's layout does not say where filled-in specs go) and fill it in before any code or data is written for a new room type, transport type or system. Delete sections that truly do not apply and say why in one line; do not leave them blank.

A spec is ready when someone who has read only this spec, [GamePillars.md](../00_Context/GamePillars.md), [AntiPatterns.md](../00_Context/AntiPatterns.md), [SystemMap.md](../01_Architecture/SystemMap.md) and [Formulas.md](../02_Simulation/Formulas.md) could implement and test it.

---

# Feature Spec: <Name>

- **Kind:** Room type | Transport type | Simulation system | UI or overlay | Tooling
- **Milestone:** <M-number from Roadmap.md>
- **Status:** Draft | Ready | In progress | Done
- **Depends on open decisions:** <OD-nn list, or "none">
- **Depends on features:** <other specs or systems that must exist first>

## 1. Player-facing summary

Two or three sentences. What the player sees and does, and why they would want it.

## 2. Pillar check

Which pillar in GamePillars.md does this serve, and how? If it serves none, stop.

## 3. Behaviour

Plain description of how it works, from the player's side and then the simulation's side. For a room: who occupies it, who visits it, what it needs, what it gives.

### Faucets and sinks

| Flow | Direction | Source or destination | Scales with |
|---|---|---|---|
| | income / cost / goods in / goods out | | |

Every income line needs a matching ongoing cost. State how this feature's cost grows as the tower grows.

### Traffic it creates

Trip purposes, peak hours, passenger and freight. State the expected load on vertical transport at full occupancy.

### Effects on neighbours

Nuisance emitted and sensitivity, amenity value, service provided (kind, reach, capacity).

## 4. Data

Blueprint rows to add, using the schemas in [DataSchemas.md](../01_Architecture/DataSchemas.md). Give the stable ID and starting values for every field.

| Field | Value | Reasoning |
|---|---|---|
| `Id` | | |

New fields on an existing schema: name, type, default, and the migration needed for existing assets and saves.

Every word the player will read: its key and its English text for `Assets/Resources/Text/en.json` (ADR010). A room or transport needs `<Id>.name` and, for the build menu, `<Id>.summary`. No English goes into the code or the CSV tables.

## 5. Formulas

New or changed math, written in the style of Formulas.md, with every constant named and given a starting value. These lines are copied into Formulas.md in the same change.

Checklist:

- [ ] No step functions; partial shortage gives partial effect.
- [ ] Every consequence has a buffer or grace period, and the recovery threshold differs from the failure threshold.
- [ ] Every term appears in a breakdown the inspector can show.
- [ ] No constant is a literal in code.

## 6. Simulation changes

- Systems touched, and where in the tick order any new system runs, with its cadence.
- New state, and whether it is saved or derived.
- New commands and their validation rules and rejection reason codes.
- New events and payloads.
- Dirty-marking: what an edit invalidates, and what is recomputed.
- Cost: what it does per tick or per run, and how that scales with rooms, batches or floors.

## 7. Presentation

- View: prefab, states it must show (vacant, occupied, warning, unreachable, tier dressing).
- Inspector: fields and breakdown lines.
- Overlay: which layer shows this feature's effect; new layer if needed.
- Build menu: where it appears, what the preview shows (cost, daily upkeep, placement validity and reason).
- Audio and feedback cues.
- Text keys for localization.

## 8. Failure and edge cases

What happens when: it is unreachable; it has no staff; it has no stock; power is short; it is demolished while occupied or while batches are travelling to it; the tower is at the grid limit; the save predates this feature. Each answer must respect the buffer and no-teleport rules. Add lasting ones to `Docs/02_Simulation/EdgeCases.md`.

## 9. Save compatibility

Does the save format version change? If so: the migration, and the fixture save to add.

## 10. Tests

EditMode tests to write, each as one line: setup, action, expected result. At minimum:

- [ ] A unit test for each new formula at its edges (0, 1, the thresholds).
- [ ] A stress run with this feature present that passes the invariants in Formulas.md, section 14.
- [ ] A recovery test: break the thing it depends on, restore it, confirm it recovers.
- [ ] A save round-trip with this feature in use.

## 11. Acceptance criteria

Observable, testable statements. "A player can…" or "Given…, when…, then…".

## 12. Out of scope

What this spec deliberately does not do, so nobody adds it quietly.

## 13. Originality check

- [ ] Name, function and art brief are not taken from an existing game, and the set of rooms this adds to does not reproduce another game's roster.
- [ ] No setting terms from an existing novel, show or game.

## 14. Open questions

Anything undecided. Move design-level ones to [OpenDecisions.md](../00_Context/OpenDecisions.md).
