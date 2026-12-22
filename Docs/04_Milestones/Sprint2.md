# Sprint 2 (Milestone 2, Living Tower), proposed order

Status: S2-01 to S2-03 built on the simulation side (19 December 2026, Formulas section 19), S2-04 built (Formulas section 20), S2-05 built in the simulation (section 21), S2-06 built (section 22), S2-07 built (section 23), S2-08 wear built (section 24); ledger charts still to do; S2-09 CSV tables, validator and generated EntityCatalog built (no baked Blueprints.json, no in-editor import menu yet); S2-10 migration chain built with a reference save per format (2, 3, 4, 6, 7, 8) in `Assets/Scripts/Tests/ReferenceSaves`; first tuning pass on tiers and wear (22 December 2026, Formulas sections 20 and 24); overlay drawing and the inspector panel still need a Unity check. The rest is a proposal. Written 19 December 2026 for the owner's review. Scope and exit criteria are in [Roadmap.md](Roadmap.md) section M2; formulas are in [Formulas.md](../02_Simulation/Formulas.md) sections 4 to 8. **(OD-nn)** refers to [OpenDecisions.md](../00_Context/OpenDecisions.md).

Elevator scheduling (FeatureSpec_ElevatorScheduling steps 3 to 5) is a separate track and is not part of this sprint.

## Where things stand

- Nothing in M2's simulation exists yet. `Room.Desirability` is a stored number that stays at `DefaultDesirability`; there are no nuisance fields, service coverage, tiers or demand values. Move-ins use the M1 simplified demand.
- M1's exit still needs the external playtest and the M1 fixture save (Roadmap M1).
- OD-06 (data pipeline), OD-08 (scale), OD-13 (R/C/W demand) and OD-14 (tenant tiers) are proposed, not ruled. This plan proceeds on their recommendations (all option A) and changes if the owner rules otherwise.

## Order, each task one pull request

| ID | Task | Why this order | Exit check |
|---|---|---|---|
| S2-01 | Field layers and overlay framework: a generic per-cell float layer, one overlay shown at a time, legend | Every later feature needs a way to be seen (CLAUDE.md "map modes first") | Any layer renders as a colour overlay; a test confirms layers are in the state hash |
| S2-02 | Nuisance fields (Formulas 4): noise, odour, vibration, crowd; emitter and sensitivity fields on room blueprints; first noisy room | Gives layout meaning beyond elevators | Hand-computed falloff cases; stacking uses SoftCap |
| S2-03 | Desirability (Formulas 5) feeding rent and move-in; inspector breakdown | Replaces the constant 0.5 | Each of the five scores shown in the inspector |
| S2-04 | Tenant tiers (Formulas 7.5, OD-14) with separate up and down thresholds and dwell | Needs desirability | The "bad neighbour" scripted test: desirability, then tier, then occupancy, in order |
| S2-05 | Service coverage (Formulas 6): security, medical, maintenance rooms with reach and capacity | Feeds ServiceScore | Overloaded facility serves everyone proportionally worse |
| S2-06 | R/C/W demand (Formulas 8, OD-13) replacing the M1 move-in value | Needs satisfaction, tiers, services | Demand curves stay in -1..1; no-spiral and recovery tests |
| S2-07 | Rest-day schedules, shopping and leisure trips, amenity rooms | Uses demand and desirability | Weekend traffic differs from weekdays in a test |
| S2-08 | Wear and ledger window with charts | Sinks for the faucet | Ledger sums still balance |
| S2-09 | CSV importer, baked `Blueprints.json`, generated `EntityCatalog.md` (OD-06) | Easier once the room fields have settled | One CSV edit reaches the game with no code change |
| S2-10 | Versioned saves with a migration chain; M1 fixture | After the state shape settles | The M1 fixture loads |
| S2-11 | Escalators, express and service elevator types, sky lobby play | Overlaps the elevator track; coordinate | Per the elevator spec |
| S2-12 | Debug console, benchmark tower and OD-08 measurements, TestingGuide and EdgeCases docs | Closes the milestone | Roadmap M2 exit list |
| S2-13 | Art look development target (owner approval) | Runs alongside | Owner approves |

## Suggested first slice

S2-01 to S2-03: the overlay framework, one noisy room, and desirability visible in the inspector. It is the smallest step the owner can see and judge in a playtest, and it does not touch the elevator code.
