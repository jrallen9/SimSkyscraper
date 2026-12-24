# Sprint 2 (Milestone 2, Living Tower), proposed order

Status: **closed by the owner on 24 December 2026.** In his words: "lets close milestone 2 and move forward. the pacing is a little slow by day 6, but i think once we add more dynamics and strategy to the economy we will adjust." S2-01 to S2-10, S2-12 and the first part of S2-11 (escalators) are built and merged; S2-13 has looks for every room. How each exit criterion stood at the close is under "Closing milestone 2" below. Written 19 December 2026 for the owner's review. Scope and exit criteria are in [Roadmap.md](Roadmap.md) section M2; formulas are in [Formulas.md](../02_Simulation/Formulas.md) sections 4 to 8. **(OD-nn)** refers to [OpenDecisions.md](../00_Context/OpenDecisions.md).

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

## Closing milestone 2 (24 December 2026)

The Roadmap's exit list, one line each.

| Exit criterion | State |
|---|---|
| Formulas 4 to 9 implemented, tested at their edges, visible in the inspector or an overlay | Built. Overlays and inspector lines were written without the editor in part; the owner has played them but not signed each one off |
| Scripted bad neighbour: desirability, then tier, then occupancy, in order, and recovery | Desirability then tier then recovery: `InvariantTests.ABadNeighbourCostsDesirabilityThenATierAndTheFixBringsBothBack`. Occupancy does not follow: noise alone cannot empty a room (Formulas section 20, second tuning pass). **Ruled 24 December 2026:** it stays as it is for now. The owner: "noise can affect tenant satisfaction, but this mechanic needs refinement once the economy model and drivers / sinks are tuned. move out to milestone 3 after we have built more businesses." |
| Invariants pass, including no-spiral, no-snowball and recovery | `InvariantTests` (large tower loses and regains its upper elevator bank; small tower left alone for 90 days), with the existing sanity checks |
| A balance change made only in CSV reaches the game with no code change | Met through `Tools/Headless/AssetGen` (CSV to assets, checked by CI). Not built: a menu item in the editor, and a baked `Blueprints.json` (the generated `BlueprintCatalog.asset` does that job) |
| The M1 fixture save loads | `StressTests.TheMilestoneOneReferenceSaveStillLoadsAndRuns` |
| M2 leaves a fixture save | `M2LivingTower.sav` (format 11; large tower with services, garden, escalator, tiers), `InvariantTests.TheMilestoneTwoReferenceSaveStillLoadsAndRuns` |
| Benchmark numbers recorded and OD-08 decided | Recorded below. **OD-08's speed budget ruled 24 December 2026:** a mean simulation tick of 4 ms is the target. The owner: "yes 4ms is a good target. if we exceed that we will do actual play testing for speed on larger towers and optimizations." The measurements below show where larger towers exceed it today; that work follows from play on larger towers, not from this milestone |
| Look target approved by the owner | Every room has a look. The owner closed the milestone after playing it and raised nothing about the look; he did not sign it off in so many words |

Scope items not built. Moved to milestone 3 by the owner's ruling of 24 December 2026: the service elevator type. Still proposed, not ruled: an escalator exempt from the three-flight limit, the reprice-waits-less-often speed option (changes behaviour), and OD-06, OD-13 and OD-14 (built on option A).

Carried forward at the close, not to tune now: the owner found the pacing "a little slow by day 6". Revisit it once the economy has more dynamics and strategy in it (milestone 3), with a fresh run of the spend-everything player in `InvariantTests.ANewTowerKeepsGrowingFromDayThreeToDayTen`.

Measured on the numbers of 23 December, seed 7 (headless .NET): the small tower cost about 82M to build and nets 1.3M a day at first, 1.7 to 2.0M once tiers rise; the large tower cost about 600M and nets 10M a day, falling to 8.8M by day 60 as rooms wear. Both paid back in roughly 60 game days, which hid the opening squeeze the owner then reported: Formulas section 27 has the new-tower measurement and the cut in room build costs that answers it (payback about 20 days). Nobody moves out of either tower left alone, and the tier mix stops changing after day 30.

## S2-13: looks for the rooms the tower runs itself (23 December 2026)

The sky lobby, garden, security post, clinic and maintenance bay were plain boxes. Each now has one cel look in `CelRooms.Common.cs`, in the same flat bands and dark outlines as the tenant rooms. They have no tenant, so they are never bare, and the clock lights them (`CelRooms.CommonRoomLit`): security post and clinic always, lobbies and maintenance bay 05:00 to 23:00, garden 06:00 to 21:00 or while somebody is in it. A room nobody can reach is still drawn red, except the two lobbies. `LookTests/m2-art/CommonRoomsPreview.png` is a render of the meshes made outside Unity (same shapes and colours, no shader), for the owner to approve or redirect; it has not been seen in the game. People (second pull request, same day): the garden shows a sample of the visitors the simulation counts in it (one for the first, one more per three, up to five; the second sits on the bench). The security post, clinic and maintenance bay show one member of staff while lit. That figure is decoration: the simulation keeps no staff for service rooms. The lobbies show nobody of their own. Preview: `LookTests/m2-art/CommonRoomsPeoplePreview.png`. Not done: kiosks and escalators, any second variant, and nothing here has been seen in the game.

## Second looks, visitors, escalators and kiosks (owner request, 23 December 2026)

- **Second looks.** Each room the tower runs itself has two looks (`CelRooms.CommonLooks`), chosen by room id (`CelRooms.CommonLook`), so it is stable across saves and nothing in the simulation depends on it: a viewing deck for the sky lobby, a rock garden with a pond, a scanner arch and tower map in the security post, a diagnostic pod in the clinic, a repair robot's dock in the maintenance bay. Preview: `LookTests/m2-art/CommonRoomsSecondLook.png`.
- **Visitors.** People from outside walk in a warm orange and a little shorter than tenants. Once they wait at a shaft they take the waiting colours like everyone else, because that colour carries how long they have waited.
- **Escalators (S2-11, first part).** A new transport, Formulas.md section 26. Drawn as a sloped body with dark steps and a bright handrail.
- **Kiosks.** A post with a lit screen stands at each landing of a shaft while any of its cars runs destination control.
- **Express shafts** are drawn in a darker violet with a gold strip down each edge.
- None of the drawing has been seen in the game; the room looks were previewed outside Unity, the escalator, kiosk, visitor and express looks were not previewed at all.

## Suggested first slice

S2-01 to S2-03: the overlay framework, one noisy room, and desirability visible in the inspector. It is the smallest step the owner can see and judge in a playtest, and it does not touch the elevator code.

## S2-12: first measurements against the OD-08 budgets (22 December 2026)

OD-08 proposes, for a tower of about 5,000 rooms and 20,000 people on the minimum-spec machine: a mean simulation tick under 4 ms, no tick over 16 ms, nothing allocated per tick. These are the first measurements. They were taken headless on .NET 8 (Release) on a 2.3 GHz cloud server core, not in the Unity player and not on a minimum-spec machine, so they show the shape of the problem, not a pass or fail.

How to repeat: `dotnet test Tools/Headless/Game.Tests -c Release --filter "FullyQualifiedName~MeasureTheBenchmarkTower" --logger "console;verbosity=detailed"`, or run `BenchmarkTests.MeasureTheBenchmarkTower` by name in the Unity Test Runner. In the game the tower is under Test towers, "Benchmark tower (61 floors)". `sim.Scheduler.Profiling = true` turns the per-system timer on.

| Tower | Rooms let | People | Mean tick | Worst tick | Ticks over 16 ms, per day of 1,440 |
|---|---|---|---|---|---|
| Large test tower (35 floors), at the start of the day's work | 362 | 2,364 | 0.75 ms | 43 ms | 17 |
| Large test tower, after the three changes below | 362 | 2,364 | 0.5 ms | 13 ms | 0 |
| Benchmark tower (61 floors, full plot width), at the start | 1,579 | 9,933 | 21 ms | 740 ms | 340 to 410 |
| Benchmark tower, after the three changes below | 1,579 | 9,933 | 12 ms | 270 ms | 330 to 420 |

The benchmark tower is about a third of the OD-08 room count and half its people, and after the changes it is still three times over the mean budget, with long single ticks at rush hours. Where two days of it went at the start, and go now:

| System | At the start | Now | What it is doing |
|---|---|---|---|
| Trip generation | about 50 percent (30 s) | about 64 percent (23 s) | Looking up a route from each room to each food counter when choosing where to eat, and to the lobby for every commute |
| Desirability | about 35 percent (21 s) | about 2 percent (0.6 s) | The access score: one route from each room to the lobby |
| Transport (cars and queues) | about 15 percent (9 s) | about 32 percent (11 s) | Moving 30 cars and their queues |
| Everything else | under 2 percent | under 3 percent | |

**Cause.** Routes are found one room pair at a time and kept in a cache, but the whole cache of elevator routes is thrown away whenever any elevator queue's rounded waiting time changes, which with six busy shafts is nearly every refresh (15 ticks). So most lookups are a fresh search, and the number of pairs grows with rooms times shops: 1,000 to 3,000 searches an hour through the day and 5,000 to 13,000 an hour at lunch. The cost per search also grows with the tower (about 0.04 ms in the large tower, 0.27 ms in the benchmark).

**Done in this slice, three changes.**

1. The desirability update used to step every room on the same tick each hour: a 40 ms hitch every game hour in the large tower and 700 ms in the benchmark. Rooms now take their step on the tick of the hour matching their id, so the work is spread over 60 ticks.
2. The access score now prices distance without queue waits (Formulas section 19), so its routes are found once and kept until the tower is rebuilt. That removed desirability's third of the time.
3. Choosing where to eat tries the nearest counters first and skips the route search for a counter that could not win even in its best case (a route cannot cost less than walking the columns between the doors plus riding the floors between them on the fastest transport). The choice is identical to searching every counter: state hashes are equal on six towers, and a test compares it with the plain rule for every room of the large tower. It removed about 37 percent of all route searches in the large and benchmark towers.

**Tried and dropped.** Keeping a cached route for as long as the particular queue waits its search read are unchanged, instead of dropping everything on any change. It gave the same simulation to the last bit (state hashes equal on six towers) but saved only 3 to 5 percent of the searches, because a search reads dozens of queues and one of them has nearly always moved.

**Routing: one search per starting cell.** `TransportGraph` now keeps the search it ran from a starting cell, with the ordered list of states it closed. A later lookup from the same cell replays that list up to its own cut-off and carries the search on only if it has to. A kept search is dropped when the graph changes, and when a queue wait it actually read has changed. The answers are the same as a fresh search: `RoutingTests.ASearchCarriedOnForAnotherDestinationGivesTheRouteAFreshSearchWould` compares more than 2,000 pairs at rush hour, and the state hashes of six towers are unchanged.

| Tower | Mean tick before | Mean tick after | Worst tick before | Worst tick after | Ticks over 16 ms in two days |
|---|---|---|---|---|---|
| Large (35 floors) | 0.5 ms | 0.2 to 0.3 ms | 13 ms | 1.5 to 10 ms | 0 |
| Benchmark (61 floors) | 12 ms | 1.0 to 1.2 ms | 270 ms | 9 to 11 ms | 0 |

Against the OD-08 proposal (4 ms mean, 16 ms worst) the benchmark tower now meets the mean. The worst tick is on the first day, while the route cache is still filling; on later days the worst seen is 10 to 12 ms. About 180 ticks a day still take over 4 ms, nearly all in the morning, lunch and evening rushes.

**Satisfaction: a check inside the loop.** The hourly satisfaction pass asked the nuisance fields whether the layout had changed once per room, and each check walked every room, so the pass cost 11 ms on the benchmark tower every hour. The check now runs once, and returns at once unless a room was added or removed (`TowerSim.RoomSetVersion`). Satisfaction went from 549 ms to 3 ms over two days. Same state hashes, including a tower edited mid-run.

**Memory in a running tower (measured, not changed).** An idle tower allocates nothing, as before. A busy one does:

| Tower | Allocated per game day, after the first days | Per tick |
|---|---|---|
| Small | about 0.3 MB | about 200 bytes |
| Large | 2 to 3.5 MB | 1.5 to 2.5 KB |
| Benchmark | 3.5 to 7 MB | 2.5 to 5 KB |

Nearly all of it is the trip generator creating a new batch object, with its own list of legs, for every group that sets out; the rest is new route cache entries, which taper off over the first week. At 1x a game day is 12 minutes, so this is small, and at 32x it is about 5 MB every 20 seconds on the benchmark tower. It could be removed by reusing batch objects, which was not done: a reused object that keeps one stale field would break determinism, and the cost today does not justify the risk. Worth revisiting if the Unity profiler shows collection pauses.

**Not done.** Letting a wait move by more than a tick before routes are repriced. It changes how quickly people react to queues, so it needs the owner's go-ahead, and after the change above it may not be needed.

**A tower at the full plot height (measured once, not kept as a sample tower).** The benchmark layout carried up to 130 floors: 3,364 rented rooms, 21,192 occupants, 15 elevator shafts of 5 cars in five 30-floor stages, one stairwell. Everything is reachable, but with four changes of elevator to the top it is badly under-served (mean satisfaction 0.38 after three days), so it is a hard case for routing rather than a healthy tower.

| Day | Mean tick | Worst tick | Ticks over 4 ms | Ticks over 16 ms |
|---|---|---|---|---|
| Work day | 6.5 ms | 67 ms | 562 | 158 |
| Work day | 4.9 ms | 48 ms | 470 | 138 |
| Rest day | 1.2 ms | 19 ms | 137 | 5 |

So at full height the OD-08 proposal (4 ms mean, 16 ms worst) is not met on work days. These timings are from a shared machine and vary by a third from run to run; the counts below do not.

Where the time goes, counted on one work day: 57,700 route searches, from about 5,000 different starting rooms per wait update, so most searches do reuse a kept one. The cost is in two places. A kept search has to be started again whenever a queue wait it read has moved, which happened 8,800 times that day at about 1,300 states each (11 million states expanded). And each destination read the kept list entry by entry, 196 million entries in the day. (An earlier version of this note blamed the evening rush, every room heading for the lobby. A count showed that was wrong: there are eight times more distinct destinations than starting rooms.)

**Done for the second cost: an index over the kept search.** A destination now looks only at the landings on its own floor and finds where it would have stopped reading by a binary search; the floors touched and whether a queue was priced are read from first-seen positions. The kept searches were also raised from 16 to 128, which stops the transport system's replanning from pushing out the trip generator's. Both give the same simulation to the last bit (same six state hashes, and the 130-floor tower's). On the benchmark tower the mean tick went from 1.5 ms to 1.0 to 1.2 ms, the worst from 12 to 19 ms down to 9 to 11 ms, and ticks over 4 ms from about 180 a day to about 80. On the 130-floor tower the transport system's time roughly halved; the total is within the run-to-run noise of this machine and should be measured again on a quiet one.

**Not done for the first cost.** Starting a search again after a wait moves is what keeps a cached route equal to a fresh one. Doing less of it means either carrying a search on past a changed wait, or repricing waits less often. Both change results, so they need the owner's go-ahead.

Not measured: the Unity player and drawing cost.
