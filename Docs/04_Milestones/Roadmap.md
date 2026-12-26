# Roadmap

Status: first draft. Milestones from an empty repository to a Steam release. No dates or durations: a milestone ends when its exit criteria are met. **(OD-nn)** marks a dependency on [OpenDecisions.md](../00_Context/OpenDecisions.md).

CLAUDE.md's example sequence ("M1: Roads, M2: RCI, M3: Budget") is a city-builder order. This roadmap replaces it: transport and money come first together, because for a tower they are the core loop.

Ordering principles:

1. Prove the loop is fun before building breadth. Milestone 1 is a playable slice, not a foundation layer.
2. Every milestone ends with something playable and a headless stress test that passes.
3. Systems arrive before content. The full room roster and production art wait until the systems they depend on are stable.
4. Each milestone leaves a fixture save that all later builds must load.

| # | Name | One-line goal |
|---|---|---|
| M1 | Core Loop Slice | Build rooms, move people, earn rent; find out if it is fun |
| M2 | Living Tower | The full demand, desirability and service simulation, with overlays and real saves |
| M3 | Goods and Utilities | Supply chains, freight, waste, power and water |
| M4 | Progression and Setting | Research, unlocks, policies, special entrances, scenarios, solvency |
| M5 | Content and Look | Full room roster, production art, audio, UI, onboarding |
| M6 | Scale and Hardening | Performance at target scale, platforms, migration, crash reporting |
| M7 | Public Testing | Steam playtest and demo, balance from real players |
| M8 | Release 1.0 | Ship |

---

## M1. Core Loop Slice

**Goal.** A small playable tower where the player places rooms and transport, people visibly commute, money comes in and goes out, and a badly placed elevator visibly hurts. Answer one question: is building and fixing circulation fun in this view?

**Scope.**

- Unity project, assemblies, CI running EditMode tests on every push.
- Tick core: clock, scheduler, commands, events, speed control.
- Tower grid and placement with validation and preview. Side-on cross-section, floors one room deep, the floor is the walkway (OD-07 as decided on 16 December 2026, ADR003). The first prototype was isometric with deep floors and corridor cells.
- Four room types: lobby (the entrance), office, apartment, food shop. Two transport types: stairs and one standard elevator.
- Transport graph, reachability, routing, queues, simulated elevator cars.
- Cohorts and trip batches for home to work and to food, on a work-day schedule, with outside commuters through the lobby.
- Economy: build cost, rent with one slider per category, upkeep, a simple structural cost, daily ledger. Reduced satisfaction (trip, rent, staff or customers), grievance and move-out with grace, move-in from a simple demand value.
- One overlay (wait time or satisfaction), a room inspector with the factor breakdown, HUD with money, date, speed.
- Sampled pedestrian views. Greybox art with a first pass of the cel-shaded look on one room.
- Minimal save and load (no migration yet).
- Headless stress test and the first invariants.

**Exit criteria.**

- A new player can build a tower of at least 15 floors and 60 rooms with no crash and no explanation beyond a one-page handout.
- Removing or undersizing the elevator produces queues the player can see, a satisfaction drop the inspector explains, a warning, and only after the grace period, vacancies. Restoring it recovers.
- The EditMode stress test runs 10,000 ticks on a scripted tower with invariants 1, 2, 3 and 5 of Formulas.md section 14 passing.
- No type from outside `UnityEngine.CoreModule` is referenced by `Game.Simulation`; the enforcement test passes.
- Playtest with at least five people who are not on the project: most keep playing past the handout's goal unprompted, and most can say in their own words why a tenant left. If not, the milestone repeats with changes; later milestones do not start.
- Decisions recorded for OD-17 and OD-18, informed by the prototype. OD-07 was decided on 16 December 2026.

**Deferred.** Desirability and nuisance, tenant tiers, services, goods, utilities, research, policies, escalators, garages, transit, docking port, save migration, CSV importer (blueprints are hand-made assets or in-code for this milestone), production art, audio, tutorial, localization, macOS build.

---

## M2. Living Tower

**Closed by the owner on 24 December 2026.** How each exit criterion stood is in [Sprint2.md](Sprint2.md) under "Closing milestone 2". Carried forward: the service elevator, refining noise, and pacing around day 6 ("a little slow"), to revisit once the economy has more in it.

**Goal.** The simulation that makes layout matter beyond elevators: what goes next to what, what is in reach of what, and why some floors command higher rent.

**Scope.**

- Nuisance fields, desirability, service coverage (first services: security, medical, maintenance), amenity rooms.
- Full satisfaction factors, tenant tiers (OD-14), R/C/W demand loop (OD-13), wear.
- Rest-day schedules, shopping and leisure trips, visitors.
- Escalators, express elevator type, sky-lobby play. (The service elevator type moved to M3 by the owner's ruling of 24 December 2026.)
- Overlay framework: any field layer can be shown. Ledger window with charts.
- CSV importer, baked blueprint database, `Blueprints.json` and generated `EntityCatalog.md` (OD-06).
- Versioned saves with migration chain and the M1 fixture.
- Debug console. Benchmark tower scene and first measurements against OD-08 budgets.
- `TestingGuide.md` and `EdgeCases.md` written.
- Art look-development: cel shader, outline, lighting and one finished floor of rooms as the target.

**Exit criteria.**

- Each formula in Formulas.md sections 4 to 9 is implemented, unit-tested at its edges, and visible in the inspector or an overlay.
- A scripted "bad neighbour" test (noisy room beside homes) lowers desirability, then tier, then occupancy, in that order with the specified delays, and recovers when fixed.
- All invariants except goods conservation pass, including the no-spiral, no-snowball and recovery tests.
- A balance change made only in CSV reaches the game through one import with no code change.
- The M1 fixture save loads.
- Benchmark numbers are recorded and OD-08 is decided.
- Look target approved by the owner.

**Deferred.** Goods, utilities, research, policies, special entrances, incidents, scenarios, full roster, final UI.

---

## M3. Goods and Utilities

**Goal.** The second network: things, not people. Shops and businesses need supplying, waste needs removing, and the tower needs power and water.

**Scope.**

- The economy of businesses (owner's direction of 24 December 2026): the labour market, offices and shops as businesses with a levy the player sets, linked sectors, an outside economic cycle and shop variety, ahead of goods. Order and status in [Sprint3.md](Sprint3.md).
- Goods categories, stock buffers, reorder, loading dock entrance, storage rooms, freight elevators, freight batches (OD-09, built as import-and-distribute first).
- One-step production rooms and recipes. Spoilage. Waste and sanitation.
- Utilities as capacity pools with plant rooms and floor bands (OD-15).
- Logistics and utility overlays; stock and supply lines in the inspector.
- Incidents as service demand, if OD-20 option A is taken.
- Moved from M2 by the owner's ruling of 24 December 2026: the service elevator type, and refining how noise affects tenant satisfaction and move-outs, once more businesses exist and the economy's drivers and sinks are tuned.

**Exit criteria.**

- A shop with no freight route visibly runs down its stock, sells proportionally less, and recovers when a route is built. Nothing is delivered without a route.
- Passenger and freight traffic compete only where they share transport, and the player can separate them.
- A power shortfall slows elevators and lowers satisfaction progressively; no room vacates before the grace period.
- Goods conservation invariant passes in the stress test.
- A tower that imports everything and a tower that produces some goods are both viable in scripted balance runs, with different cost profiles.
- M1 and M2 fixture saves load.

**Deferred.** Research, policies, docking port, scenarios, moving prices beyond the slow wave, multi-step recipes.

---

## M4. Progression and Setting

**Status.** Started 25 December 2026, when the owner closed milestone 3 ("Close milestone 3 and carry forward tuning. Proceed into milestone 4"). The plan is [Sprint4.md](Sprint4.md).

**Goal.** A game with a beginning, a middle and reasons to keep going: unlocks, commitments and the setting's signature pieces.

**Closing.** The balance runs, exit tests and reference save are done (S4-10); how each exit criterion stands and what is left for the owner is in Sprint4.md, "Closing milestone 4". **Closed on 26 December 2026, on the coordinator's reading of the owner's words:** "milestone 5 is approved. Proceed with development and the closeout items from milestones, 1,2,3,4." He did not name the close. What was left is carried into milestone 5 as step S5-02 of [Sprint5.md](Sprint5.md).

**Scope.**

- Research rooms, research points, tech tree, unlock conditions (OD-11). Points and the tree are built (S4-02, Formulas.md 53); conditions and gated rooms are built too (S4-03, Formulas.md 54).
- Policies as budget-for-modifier trades. First four built (S4-04, Formulas.md 55); the list is not yet the owner's ruling. Commerce levy slider if not already in.
- Special entrances: garage, transit station, docking port (OD-10), with scheduled batch arrivals and fees. Garage (Formulas.md 49), transit station (Formulas.md 57) and docking port (Formulas.md 62, as an entrance and trade point; OD-10 not ruled) built. Ways into the middle of the tower: elevated rail station and air taxi deck (S4-06c, Formulas.md 64) and skybridge (S4-06d, Formulas.md 65) built.
- High fixed-upkeep civic and education rooms.
- Solvency states and receivership. Built (S4-01, Formulas.md 52).
- Homes for each worker type and where each type prefers to live. Built (S4-06b, Formulas.md 58); the preferences are not yet the owner's ruling.
- Scenario framework and a first set of scenarios. Sandbox start options.
- Setting brief written and applied to names and text (OD-19).

**Exit criteria.**

- A full sandbox run from empty site to the end of the tech tree is possible, and scripted balance runs show no point where income outruns costs without player action.
- Unlocking a fixed-upkeep room too early produces a visible, recoverable cash problem in a scripted test.
- Every policy and slider has a measurable downside in a test.
- The docking port changes traffic patterns in the upper tower in a way playtesters notice.
- Insolvency follows the grace and hysteresis rules, and receivership can be recovered from.
- Setting brief reviewed for originality; no borrowed names or terms.
- Earlier fixture saves load.

**Deferred.** Full roster, tutorial, final art and audio, localization, achievements.

---

## M5. Content and Look

**Status.** Approved by the owner and started on 26 December 2026 ("milestone 5 is approved. Proceed with development and the closeout items from milestones, 1,2,3,4."). The plan is [Sprint5.md](Sprint5.md); its nine choices go ahead on their recommended options, which is the coordinator's reading and not his ruling on each. It adds two things to the scope below: the owner's ideas of that day (a finance sector, investments in the tower's sectors, and an owner's collection), as its first step, and what milestones 3 and 4 left open.

**Goal.** Everything the player sees and hears at release quality, on top of systems that no longer change shape.

**Scope.**

- Full room and transport roster for 1.0, each through a feature spec. Tenant tier dressing.
- Production art for all rooms, exterior, people, vehicles at entrances. Final shaders and lighting, day and night.
- UI in final form on UI Toolkit. Audio: interface, ambience, alerts, music.
- Onboarding: guided first tower and contextual help. Remaining scenarios.
- Text moved to localization keys. Settings, key rebinding, colour-blind-safe overlay palettes, UI scaling.
- Balance pass over the full roster.

**Exit criteria.**

- No placeholder art, audio or text remains in the release scene list.
- Every room type has a spec, a catalog row, and passes the template's test list.
- A new player completes the guided first tower without outside help in playtest.
- Overlays are readable with the colour-blind palettes.
- Earlier fixture saves load.

**Deferred.** Performance work beyond obvious fixes, platform certification items, store assets.

---

## M6. Scale and Hardening

**Goal.** The game holds up at target scale, on target machines, across versions.

**Scope.**

- Performance to the OD-08 budgets on the minimum-spec machine: tick time, frame time, allocations, load and save time. Threading only if measurements require it (OD-21).
- Platform builds for the decided platforms (OD-02). Windows and macOS are decided. Steam integration: cloud saves, achievements, rich presence as chosen.
- Crash and exception reporting with save snapshot attached (vendor per OD-22).
- Build pipeline complete: one-click build, CI builds on tags, automated upload to Steam branches, strip checks. `BuildAndRelease.md` written.
- Save migration proven across every fixture. Autosave and corruption recovery.
- Long-run soak tests.

**Exit criteria.**

- The benchmark tower meets the budgets at 4x on minimum spec for each platform.
- A soak run of a large tower over many in-game years ends with no invariant failure, no unbounded memory growth and no NaN.
- Every fixture save from M1 onward loads or is refused with the specified message.
- A tagged commit produces installable builds on a Steam test branch with no manual steps.
- Release builds contain no sandbox scene and no debug console.

**Deferred.** Post-launch features, mod support, additional languages beyond the launch set.

---

## M7. Public Testing

**Goal.** Real players on real machines, before the price tag.

**Scope.**

- Closed playtest branch, then a wider Steam playtest or demo.
- Telemetry that is opt-in and limited to what balance needs.
- Balance and onboarding changes from findings. Bug fixing to a release bar.
- Store page, trailer, screenshots, age ratings, legal review of title and licence closed out (OD-03, OD-04).
- Changelog generated from Conventional Commits.

**Exit criteria.**

- No known crash or save-loss bug open.
- Playtest data shows players reaching mid-game unlocks without a common stall point, and the most-cited reasons for stopping are addressed or accepted in writing.
- Title cleared by a lawyer; licence matches every dependency in the build.
- Store page live and release build approved by Steam.

**Deferred.** Anything not needed to ship.

---

## M8. Release 1.0

**Goal.** Ship, and be able to patch.

**Scope.** Release candidate, day-one patch process, public branch plus a staged testing branch, support channel, known-issues list.

**Exit criteria.**

- 1.0 is live on Steam for the decided platforms.
- A patch can go from fix to public branch through the testing branch with the automated pipeline.
- A 1.0 fixture save is archived.

**Deferred to post-1.0.** Deeper space layer and off-map contracts, larger tower scale, mod support, native Linux, new settings (OD-19 options B and C), elevator scheduling depth if not already in.
