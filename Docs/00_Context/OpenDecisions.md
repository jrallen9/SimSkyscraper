# Open Decisions

Every choice that `CLAUDE.md` leaves open, ambiguous or self-contradictory, plus design choices that came out of translating its city-builder principles to a tower. Each entry has options, a recommendation and the reason. The other planning docs proceed on the recommended option and point back here with the entry ID, so nothing is decided silently.

Nothing here is decided until the owner says so. Entries the owner has ruled on carry a **Decided** line under the heading; the options and reasoning are kept as the record. Decided so far: OD-01, OD-02, OD-03, OD-05, OD-07, OD-13. When an entry is decided, record the decision in the entry, update the docs that cite it, and write or update an ADR if it is technical.

Entries are numbered for reference, not ranked. The suggested order to decide them is at the end.

---

## OD-01. Engine version and scripting language

**Decided (owner, 14 December 2026): C# on Unity 6.7 LTS.** **Pinned: `6000.7.0f1`** (the 9 December 2026 release, the only 6000.7 build found on 14 December 2026), in `ProjectSettings/ProjectVersion.txt`. GameCI had no `unityci/editor` image for it on that date; the newest found was `6000.6.7f1`. The Unity jobs in CI stay off until an image exists (ActiveSprint S1-02). The pin has not been confirmed by opening the project, because no editor was installed anywhere it could be tried.

**Issue.** CLAUDE.md's tech stack says "Unity 6.6 (GDScript)". GDScript is the Godot engine's language. Unity uses C#, and the rest of CLAUDE.md assumes C# throughout (asmdefs, MonoBehaviour, ScriptableObject, "Pure C#").

**What was checked (14 December 2026).**

- Unity 6.6 exists. It was announced as available on 1 September 2026 and is a Supported (update) release, not an LTS. Its announcement says it is supported until the next release, 6.7. A patch build 6000.6.6f1 is dated 15 October 2026. Sources: [Unity 6.6 is now available](https://discussions.unity.com/t/unity-6-6-is-now-available/1735357), [6000.6.6f1 release page](https://unity.com/releases/editor/whats-new/6000.6.6f1).
- Unity 6.7 LTS was announced as available on 9 December 2026, with two years of support, and is described as the last Unity 6 release before Unity 7, which that post says is due in early 2027. Source: [Unity 6.7 LTS blog post](https://unity.com/blog/unity-6.7-lts-is-now-available).
- Unity's support page, as retrieved on 13 December 2026, still labelled 6.3 LTS as the "Latest LTS release" (supported until December 2027) and listed 6.0 LTS as supported through October 2026. It did not yet mention 6.7. Source: [Unity 6 support page](https://unity.com/releases/unity-6/support). The two Unity pages disagree; the blog post is newer, so the support page is probably just not updated yet. This was not confirmed.
- Not checked: whether GameCI publishes an editor image for 6.7 yet, and the exact latest 6000.7 patch number.

**Options.**

- A. Unity 6.7 LTS, C#.
- B. Unity 6.6, C#, as written. It loses support now that 6.7 is out.
- C. Unity 6.3 LTS, C#. Older, supported until December 2027.

**Recommendation: A, with C# as the only language.** A new project should start on the current LTS: two years of fixes cover the path to release, and it is the stated bridge to Unity 7 if that is ever wanted. Before creating the project, confirm that GameCI supports the chosen 6.7 patch; if it does not yet, start on 6.3 LTS and upgrade once it does. Pin the exact editor version in the repo.

---

## OD-02. Target platforms

**Decided (owner, 14 December 2026): the game ships on Windows and macOS.** Linux is not a release platform. Still open: Windows 11 only or Windows 10 as well, and Apple Silicon only or Intel too.

**Issue.** CLAUDE.md says Windows, Linux and macOS. The project's stated goal elsewhere says Windows 11 and macOS only.

**Options.**

- A. Windows and macOS are the supported 1.0 platforms. No native Linux build is promised. Steam Deck and Linux players run the Windows build through Proton, tested but not a blocking requirement.
- B. Windows, macOS and native Linux all supported at 1.0.
- C. Windows only at 1.0, macOS after.

**Recommendation: A.** It matches the more recent statement of the goal. The simulation is platform neutral and CI can compile a Linux player as a non-blocking check, so B stays cheap to adopt later; what B really costs is QA and support, not code. Sub-questions the owner should settle with this: minimum Windows version (Windows 11 only, or 10 as well), and whether macOS means Apple Silicon only or Intel too. These set the minimum-spec machine for OD-08.

---

## OD-03. Title, trademark and "remake" framing

**Decided (owner, 14 December 2026): the title is SimSkyscraper** (option B). The docs now use it. The owner also ruled that the README says "Futuristic Reimagining" in place of "Modern Remake"; that edit is made. One point below was not ruled on and stays open: a legal check of the "Sim" prefix, and of naming the two older games in public text, before the store page goes public.

**Issue.** Three linked problems.

1. CLAUDE.md calls it the "SkyScraper project"; the repository is "SimSkyscraper".
2. A "Sim"-prefixed title on a commercial tower game is close to a well-known family of simulation game titles owned by a large publisher. That is a trademark risk. This doc does not give legal advice; it needs a lawyer's look before any store page, logo or domain uses the name.
3. `README.md` describes the project as a "Modern Remake" of two named existing games, and CLAUDE.md's overview names the same two games and a novel as the theme. The direction for this planning phase is an original game. Public text that says "remake" works against that and is the kind of statement a rights holder would point to.

**Options.**

- A. Treat "SimSkyscraper" as a working repo name only. Pick an original commercial title after a trademark search and legal review. Use a neutral code namespace (`Game.*`, as CLAUDE.md's assembly names already do) so a rename costs nothing. Reword the README and the CLAUDE.md overview to describe an original tower-sim, with no "remake" and no named works.
- B. Keep "SimSkyscraper" as the shipping title.
- C. Use "SkyScraper" as the title. It is generic and hard to protect or search for.

**Recommendation at the time: A.** The README and CLAUDE.md were not modified in this phase by instruction; rewording them is an owner action.

---

## OD-04. Repository license

**Issue.** `LICENSE` is the GNU GPL version 2. CLAUDE.md does not mention licensing. The goal is a commercial Steam release that will probably use closed third-party code and assets (CLAUDE.md lists commercial Asset Store tools as examples, and Steam distribution normally involves the Steamworks SDK).

Selling GPL software is allowed, but the licence requires offering source to recipients and places conditions on what it can be combined with. Whether that is compatible with the intended third-party SDKs and assets, and whether it is what the owner wants for a commercial game, is a legal and business question. This doc does not give legal advice.

**Options.**

- A. Private repository, proprietary licence (all rights reserved).
- B. Keep GPL-2.0 on purpose as an open-source commercial game, and vet every dependency for compatibility.
- C. Split: open-source the code under a chosen licence, keep art and data proprietary.

**Status. Decided: option A.** The owner asked for a proprietary licence; pull request 1 replaced the GPL text with an all-rights-reserved licence and is merged.

**Recommendation: A, unless open source is an intended goal,** in which case take C to a lawyer. The licence should be settled before outside contributors or third-party code enter the repo, because changing it later needs every contributor's agreement.

---

## OD-05. Project layout

**Decided (owner, 14 December 2026): the layout below is accepted,** including the five assembly definitions and everything Unity compiles under `Assets/`.

**Issue.** CLAUDE.md's layout tree is ambiguous:

- `Scripts/`, `Data/`, `Editor/` and `Tests/` appear at the repo root and also (for `Scripts/` and `Data/`) under `Assets/`. Unity only compiles and imports what is under `Assets/` or `Packages/`.
- `Controllers/`, `Views/` and `UI/` are drawn as siblings of `Presentation/` though their comments make them its children.
- `ThirdParty/` is at the repo root, where Unity would not import it.
- The Conventions section mentions `Project/Scripts/`, a path that appears nowhere else.
- The tree lists three assemblies, but editor scripts cannot live in a runtime assembly, and the PlayMode benchmark cannot live in an EditMode test assembly.

**Recommendation: one layout, everything Unity needs under `Assets/`.**

```
SimSkyscraper/                      (repo root; folder name follows OD-03)
├── CLAUDE.md                       (see OD-22 on AGENTS.md)
├── Docs/                           (as CLAUDE.md prescribes)
├── Assets/
│   ├── Art/
│   ├── Audio/
│   ├── Data/                       blueprint assets (.asset) only, no code
│   │   ├── Rooms/  Transport/  Goods/  Recipes/  Cohorts/  Tech/  Policies/  Balance/
│   │   └── Csv/                    source CSVs the importer reads
│   ├── Prefabs/
│   ├── Scenes/                     Boot, MainMenu, World, _Sandbox
│   ├── Settings/                   input actions, URP assets, UI Toolkit theme
│   ├── Scripts/
│   │   ├── Simulation/             Game.Simulation.asmdef
│   │   │   ├── Core/               tick scheduler, clock, commands, event bus, RNG, save models
│   │   │   ├── Blueprints/         ScriptableObject classes and their plain definition types
│   │   │   ├── Tower/              grid, rooms, floor spans, placement rules
│   │   │   ├── Transport/          graph, routing, elevators, trip batches
│   │   │   ├── Population/         cohorts, schedules, occupancy, satisfaction
│   │   │   ├── Economy/            ledger, rent, levy, upkeep, demand
│   │   │   ├── Environment/        desirability, nuisance, service coverage, utilities
│   │   │   ├── Logistics/          goods, stock, orders, freight, production
│   │   │   └── Progression/        tech tree, unlocks, milestones
│   │   ├── Presentation/           Game.Presentation.asmdef
│   │   │   ├── Controllers/        SimulationRunner, CameraRig, PlacementTool
│   │   │   ├── Views/              room, transport and pedestrian views, overlays
│   │   │   └── UI/                 HUD, inspector, ledger, charts
│   │   ├── Editor/                 Game.Editor.asmdef (editor only): importers, build script, catalog export
│   │   └── Tests/
│   │       ├── EditMode/           Game.Tests.asmdef, references Game.Simulation only
│   │       └── PlayMode/           Game.Tests.PlayMode.asmdef, benchmark tower
│   └── ThirdParty/                 vendor assets, never referenced by Game.Simulation
├── Packages/                       Unity package manifest
├── ProjectSettings/
└── SaveFixtures/                   reference saves from past milestones, read by tests
```

Differences from CLAUDE.md, each needing the owner's nod:

- Five assembly definitions instead of three (adds `Game.Editor` and `Game.Tests.PlayMode`). The three-assembly intent, a simulation that cannot see presentation, is unchanged.
- Simulation subfolders are renamed for a tower (`Tower`, `Transport`, `Population`, `Environment`, `Logistics` in place of `Production` and `Entities`).
- Blueprint classes live in `Scripts/Simulation/Blueprints/`; blueprint assets live in `Assets/Data/`. CLAUDE.md says the simulation assembly "contains Data/"; an asmdef covers code, so this is the same intent.
- Root namespace `Game`, matching folders: `Game.Simulation.Transport`, and so on.

**Alternative.** Put the simulation in a local package under `Packages/` so it has no access to `Assets/` at all. Stronger isolation, more setup; not needed at this size.

---

## OD-06. Data pipeline: JSON, ScriptableObjects and CSV

**Issue.** The tech stack says "Data: JSON resource files". The architecture section says to drive data with ScriptableObjects and to build a CSV importer. Three formats, no stated roles.

**Options.**

- A. One direction, three roles. CSV is where bulk numbers are edited. ScriptableObjects are the in-project blueprint assets, generated or updated from CSV by the importer, and also hold what a spreadsheet cannot (art references, curves). JSON is for save files, settings, and a generated blueprint snapshot used by headless tests and the entity catalog. Nobody hand-edits JSON.
- B. JSON is the source of truth for blueprints, loaded at runtime; ScriptableObjects only for art bindings. Best for modding, loses editor tooling and contradicts "drive data with ScriptableObjects".
- C. ScriptableObjects only, edited in the inspector. Fails "tweak hundreds of prices in bulk".

**Recommendation: A.**

```
Assets/Data/Csv/*.csv  --importer-->  ScriptableObject assets  --bake at load-->  BlueprintDatabase (plain C#)
                                                │
                                                └--export--> Blueprints.json (tests), EntityCatalog.md (docs)
```

Rules that make it work:

- For a field that exists in a CSV column, the CSV wins; the importer overwrites it. Fields with no column are edited in the inspector and the importer leaves them alone.
- Every blueprint has a stable string ID. Saves and CSV rows use that ID.
- The simulation never reads a ScriptableObject directly. At load they are baked into immutable plain definitions in a `BlueprintDatabase`. Tests build the same database from `Blueprints.json` or in code, with no asset loading.
- This keeps option B reachable later for mods: the bake step could read JSON from a mod folder.

---

## OD-07. View, camera and floor-plate depth

**Decided (owner, 16 December 2026): a side-on cross-section, floors one room deep.** The whole tower is seen from the side with every floor and queue visible at once; the floor is the walkway and there are no corridors. This reverses the decision of 14 December 2026 below, after the owner played the isometric prototype: "isometric corridors are hard to observe traffic flow and room placements". It is option A's grid without the angled camera. [ADR003](../01_Architecture/ADRs/ADR003_TowerGrid.md) is rewritten for it. The sub-decision table below belongs to the earlier decision and no longer applies; still proposed is the plot size (96 columns, floors 0 to 40).

**Earlier decision, replaced (owner, 14 December 2026): isometric, with floors several rooms deep. Each floor is a 2D grid.** This is neither option A nor the first-milestone recommendation below; it is closest to option C's grid with the whole-tower isometric view kept. [ADR003](../01_Architecture/ADRs/ADR003_TowerGrid.md) is rewritten for it.

What the decision opens, each with a proposal the docs proceed on until the owner rules:

| Sub-decision | Proposal |
|---|---|
| Seeing inside a deep floor | Whole tower visible from outside when zoomed out; selecting a floor hides the floors above it and shows that floor's plan. Test in the milestone 1 camera prototype |
| Camera rotation | Four fixed 90-degree views, orthographic |
| Floor-plate size | Fixed maximum footprint per save, proposed 64 columns by 32 rows; the player builds the plate out cell by cell inside it |
| Movement on a floor | Explicit corridor cells. A room works only if one of its door cells touches a corridor, lobby or transport cell. Without this a room in the middle of a deep floor has no defined way in |
| Exterior cells | Cells on the plate edge count as having a window; this feeds desirability |
| Overlays | Drawn per floor on the selected floor's plan, plus a per-floor summary colour on the whole-tower view |

Cost to note: art, routing and UI all grow compared with a one-room-deep tower, and the scale numbers in OD-08 need restating for a deep plate.

**Issue.** 3D isometric is fixed. How the player sees inside the tower is not, and it decides the grid, the art pipeline and the overlays. CLAUDE.md also says placement is "grid/tile-based like Satisfactory", which suggests a full 3D grid but does not say so.

**Options.**

- A. **Cutaway slab.** The tower is one room deep. The simulation grid is 2D: column and floor. The camera is isometric with the near face removed, like a doll's house seen at an angle. Rooms are 3D models with fixed depth. Cheapest art and UI, always readable, overlays are simple. The risk is that it reads as a 2D game drawn in 3D.
- B. **Shallow plate.** Each floor is a few cells deep (for example a front bay, a corridor and a back bay). Floors above the selected one fade or the near bays cut away. More layout decisions per floor, more art cases, harder to read at a glance, more complex routing on a floor.
- C. **Full 3D plate with floor slicing.** Free-form floor plans, one floor visible at a time. This is a different game: the player loses the whole-tower view that the core fantasy depends on.

**Recommendation: A for milestone 1, with the grid coordinate carrying a depth index fixed at 0** so B can be adopted without changing saves or APIs. Milestone 1 includes a camera and readability prototype; decide between A and B on what it shows, before production art starts. C is not recommended.

Sub-decisions that follow from this: orthographic or narrow-angle perspective camera; whether the camera can rotate (A probably allows only a mirrored view); how the exterior facade is shown (recommended: visible when zoomed out, cut away when zoomed in).

Depends on this: [ADR003](../01_Architecture/ADRs/ADR003_TowerGrid.md), overlay rendering, room footprint schema, all room art.

---

## OD-08. Target tower scale and performance budgets

**Decided in part (owner, 24 December 2026): the speed budget is a mean simulation tick of 4 ms.** In his words: "yes 4ms is a good target. if we exceed that we will do actual play testing for speed on larger towers and optimizations." One tick is one game minute; at the fastest speed (32x, 64 ticks a second) a tick has about 15.6 ms of real time. The scale figures (rooms, people, floors) and the other budgets below are still proposals.

**Issue.** CLAUDE.md's numbers are for a city (50,000 citizens, a "50,000-population benchmark city"). A tower needs its own targets: floors, width, rooms, population, elevator count, and the machine they must run on.

**Options.**

Note: these options were written for a one-room-deep tower. With the OD-07 decision the width figure becomes a floor plate (proposed 64 by 32 cells); room and population counts need restating once the milestone 1 prototype shows how much of a plate players fill.

- A. Mid scale: about 120 floors above ground and 10 below, about 200 columns wide, about 5,000 rooms, about 20,000 people associated with the tower (residents, workers and peak visitors), about 80 elevator shafts.
- B. Megastructure scale: 300 or more floors, 50,000 or more people. Fits the setting; multiplies art, routing and UI cost.
- C. Small scale: 50 floors, 5,000 people. Safe, may feel slight for the setting.

**Recommendation: A as the 1.0 budget, with B as a post-1.0 stretch.** Proposed budgets on the minimum-spec machine (to be defined with OD-02): a benchmark tower at scale A runs at 4x speed with an average simulation tick under 4 ms, no tick over 16 ms, zero garbage allocated per tick in steady state, and at most 500 visible pedestrians. These numbers are proposals to be tested by the benchmark in milestone 2, not measurements.

---

## OD-09. Supply chain scope

**Issue.** CLAUDE.md wants supply chains for business and consumer goods, and its folder list includes recipes and crafting queues, but gives no depth. Depth here drives a large share of total scope.

**Options.**

- A. **Import and distribute.** A handful of goods categories arrive at loading docks, sit in storage, and travel by freight elevator to rooms that consume them. Waste flows back out. No production.
- B. **A plus shallow production.** As A, and some rooms make goods in the tower (for example a farm floor producing food, a fabrication shop producing parts) with single-step recipes. Making goods in the tower trades floor space, labour, utilities and nuisance against import cost.
- C. **Deep chains.** Multi-step recipes, intermediate goods, markets with moving prices.

**Recommendation: B for 1.0, built as A first.** About six goods categories plus waste. Recipes are one step, at most two inputs. Import prices come from a table with slow variation, not a simulated market. C would make this a factory game and compete with pillar 1. Goods are out of milestone 1 entirely.

---

## OD-10. Depth of the docking port and space layer

**Issue.** Docking ports are named as part of the circulatory system and as a high-upkeep building. The setting is space opera. Nothing says how much "space" there is to play.

**Options.**

- A. **Entrance and trade interface.** The docking port is a top-of-tower entrance for people and freight with scheduled arrivals, large batch sizes, high fixed upkeep, and access to some goods and visitor types that ground entrances do not bring. Outside the tower nothing is simulated.
- B. A plus an off-map contracts layer: named destinations, trade agreements, shipments with travel times.
- C. A second play space: an orbital station or fleet the player also manages.

**Recommendation: A for 1.0.** It gives the tower a second entrance at the far end from the lobby, which is the most interesting thing it can do for circulation, at low scope. B is a good expansion. C is another game.

---

## OD-11. Progression and win or lose structure

**Issue.** CLAUDE.md lists a tech tree, unlocks and milestones, and mentions bankruptcy recovery, but not how a game starts, progresses or ends. The genre's usual structure is a population-gated rating ladder; this game must not copy an existing rating structure.

**Options.**

- A. **Research-driven sandbox with scenarios.** Research rooms produce research points over time. Points are spent in a tech tree to unlock room types, transport types and policies. Some nodes also need a tower condition (for example a working transit station). Sandbox has no win state. A separate set of scenarios has start conditions, goals and fail conditions. Insolvency is a soft fail: after a grace period the tower enters receivership (forced loan, spending limits, a recovery target); failing the recovery ends a scenario, and in sandbox offers restart from an autosave or continuing with penalties.
- B. Linear tier ladder gated on population.
- C. Pure sandbox, everything unlocked.

**Decided 25 December 2026 (owner): A.** A sandbox where research unlocks things, plus separate scenarios with goals. A game is lost only in scenarios; in the sandbox a tower that cannot pay gets a forced loan and a way back (built as Formulas.md 52). Research comes from the laboratories. Unlocks only add to what a new tower can do in its first ten days; they must not slow the opening. Which rooms a new tower starts with was ruled the same day (Sprint4.md choice 5; built as Formulas.md 54).

**Recommendation: A.** It makes research space a real part of the economy (a room with upkeep whose payoff is unlocks), it suits the setting, and it is structurally different from a rating ladder. A capstone project at the end of the tree is desirable; what it is depends on OD-19. The first unlocks should not need research, so the opening minutes are not gated behind a room the player has not learned yet.

---

## OD-12. Player role and income model: rent or tax

**Issue.** CLAUDE.md's economy is a city government's: taxes, municipal services, policies. A tower owner charges rent. The choice changes what the sliders mean and what is plausible as a sink.

**Options.**

- A. **Landlord.** Income is rent only. Simple, but "policies" and civic services fit poorly.
- B. **Chartered tower authority.** The player runs the tower under a charter from the outside city: collects rent by room category, takes a levy on sales made in the tower, charges fees (parking, docking), provides civic services, sets policies, and pays a charter fee to the city as a standing sink.
- C. **Government.** Taxes only, as in a city builder.

**Recommendation: B.** It keeps every CLAUDE.md principle usable (sliders, policies, civic debt traps, faucets and sinks) and explains why a building operator runs clinics and schools. The name and nature of the chartering body is a setting detail (OD-19).

---

## OD-13. Demand loop: translating RCI

**Decided (owner, 19 December 2026): option A, R/C/W open at the entrances.** Built as milestone 2 task S2-06 ([Formulas.md](../02_Simulation/Formulas.md) sections 8 and 22).

**Issue.** CLAUDE.md's loop is Residential, Commercial, Industrial, closed: factories need workers, shops need factory goods. A tower has little industry, and it is not closed: people and goods come in from outside.

**Options.**

- A. **R/C/W, open at the entrances.** Three demand categories: Residential, Commercial (shops, food, entertainment), Workplace (offices, research, and any production rooms). Civic rooms are not demand driven; the player places them. Workers and customers can come from outside, limited by entrance capacity and trip time, and each outside commuter is worth less than a resident. Goods come from imports or in-tower production (OD-09).
- B. Fully closed tower: every worker lives in the tower.
- C. Keep an Industrial category as a peer of the others.

**Recommendation: A.** The closed-loop tension is kept (workplaces need labour, shops need customers and stock, residents need jobs and goods) while the entrances become the throttle, which serves pillar 1. B makes early game impossible without a contrivance. C overweights production against OD-09.

---

## OD-14. Desirability as gatekeeper: tenant tiers

**Issue.** In CLAUDE.md, land value "automatically upgrades low-density homes into high-density apartments". A tower room has a fixed size, so density cannot change in place.

**Options.**

- A. **Tenant tiers.** Each rentable room has a tenant tier (for example 1 to 3). Sustained high desirability moves the tier up, sustained low moves it down, with separate up and down thresholds and a dwell time. A higher tier pays more rent and expects more services, more goods and shorter trips. The room's footprint and art shell stay; dressing changes.
- B. Player-driven upgrades: the player pays to refit a room to a higher class.
- C. No tiers; desirability scales rent directly.

**Recommendation: A, with B's refit as a possible later addition.** It keeps the "organic gatekeeper" behaviour and feeds the anti-snowball rule, because better tenants cost more to keep. It needs a clear inspector readout or it will feel arbitrary.

---

## OD-15. Utilities model

**Issue.** CLAUDE.md says transport should carry "traffic, power, water, and services" and lists power, water and landfills as utilities. In a tower, running power through elevators makes no sense, and how much pipe-laying the player does is open.

**Options.**

- A. **Capacity pools with plant rooms and reach.** Power, water and waste are tower-wide supply and demand totals with buffers. Plant rooms supply capacity. Distribution is by reach: a mechanical room serves a band of floors above and below it. No pipes or cables are drawn.
- B. Drawn networks: the player lays risers and branches.
- C. No utilities; fold their cost into upkeep.

**Recommendation: A, added in milestone 3, not in milestone 1.** It gives buffered, progressive failures and a reason for mechanical floors, without a second routing game competing with circulation. People, goods and service reach use the transport network; utilities do not. That is a deliberate departure from the letter of CLAUDE.md's sentence and needs the owner's agreement.

---

## OD-16. Determinism level and numeric types

**Issue.** CLAUDE.md asks for a deterministic tick system and also suggests `Mathf` (single-precision floats). Floating-point results can differ between CPUs, compilers and platforms. How strict determinism must be is not stated.

**Options.**

- A. **Same-build determinism.** Same build, same platform, same save and same commands give the same state. Money is an integer type. Other values are floats. One seeded generator. No promise that Windows and macOS produce bit-identical runs.
- B. Cross-platform bit-exact determinism using fixed-point math everywhere.

**Recommendation: A.** The game is single player. Determinism is needed for tests, bug reproduction from a save, and honest balance runs, all of which A gives. B is a large tax on every formula and only pays off for lockstep multiplayer or shared replays, both out of scope. Money as integer minor units avoids drift in the ledger either way.

---

## OD-17. Tick rate and time scale

**Issue.** CLAUDE.md gives "e.g., 5-10 ticks per second" and speeds of pause, 1x, 2x, 4x. It does not say how much game time a tick is, how long a day lasts, or whether there is a week.

**Options.**

- A. One tick is one game minute. 5 ticks per second at 1x, 10 at 2x, 20 at 4x. A day is 1,440 ticks. Transport speeds are tuned in cells and floors per tick so that movement reads well on screen; they are not real-world physics, and a ride takes more game minutes than it would in life.
- B. A tick of a few game seconds, for physically plausible elevator timing. Days become very long in real time, or need far more ticks per second.

**Recommendation: A.** A compressed day with stylised transport timing is the genre norm and keeps daily economics moving. All rates are stored per tick or per day so the constants can change. A week of work days and rest days is recommended (different schedule curves), with the exact calendar left to OD-19.

---

## OD-18. Elevator control depth

**Issue.** Elevators are the centre of pillar 1. How much the player programs them is open.

**Options.**

- A. **Automatic dispatch, player-set structure.** The player decides shaft position, floors served, number of cars, car type (standard, express, freight, service). Dispatch is automatic.
- B. A plus schedules: per-period settings such as waiting floors and up-peak modes.
- C. Player-scripted dispatch logic.

**Recommendation: A for milestone 1, B as a candidate for a later milestone if playtests ask for more control.** The interesting decisions are where shafts go and what they serve.

**Status. Decided by the owner, 16 December 2026: A as the default, with B as advanced control the player can open.** A new elevator runs on an automatic schedule. The player may then take control of its schedule. Not player scripting (C). The owner's list for advanced scheduling:

- **Waiting floor.** The player picks the floor idle cars wait on. The shaft needs its floor numbers visible.
- **Traffic flow, hour by hour.** A configuration for each hour of the day:
  - *Traffic mode:* group priorities for up-peak, down-peak, two-way and random traffic.
  - *Dispatch and control:* push-button (one request at a time, by the rider's call and destination); collective (calls are queued and served in order, and selective collective groups the stops along one direction of travel); destination control (riders give their floor at a lobby or hall kiosk and the group controller puts similar destinations in one car).
- **Multi-car and shaft layouts**, as a second elevator type beside the standard one: zoning and sky lobbies, splitting a tall building into low-, mid- and high-rise banks with express shuttles to sky lobbies.

Planned after the milestone 1 items in hand (alert, cel-shaded room, stress test) unless the owner asks sooner. A feature spec comes first; the dispatch in the code today is closest to selective collective.

**Owner's answers to the spec's questions, 17 December 2026** (written by him into section 15 of his copy of `FeatureSpec_ElevatorScheduling.md`; the spec's draft 2 carries them):

1. *Plan per bank or per car?* Per car. Advanced mode schedules by the hour for each car, for example random for 2 of 5 cars, and for the rest up-peak in the morning, two-way off-peak and down-peak in the evening rush.
2. *Does destination control cost money?* A global economy setting: automatic mode is free; each car set to a non-automatic traffic mode adds 5 percent, up to 25 percent per shaft.
3. *Sky lobby?* A special room, unlocked in higher tiers of tower. It allows the tower to be extended every 15 floors. Standard elevators span 30 floors; the express elevator spans 100.
4. *How good is Automatic?* Barely adequate for small towers of around 10 floors. Advanced mode is what lets traffic be managed at scale in the rush hours; this may need tuning against tower population. The goal is a reward for micromanaging.
5. *Unlocks?* Destination control and the express elevator are held for the research milestones.

**Settled by the owner the same day:**

- The 5 percent is on the shaft's daily upkeep: 5 percent for each car not on automatic mode, up to 25 percent a shaft.
- A tower needs a sky lobby every 15 floors to be extended for the next 15 floors.
- Plan for a tower of 130 floors. Express elevators can stop every 30 floors and at floor 100.

Consequences to work through in the revised spec: the plot grows from 40 floors to 130 (OD-07; grid size, camera and performance budgets); the sky lobby becomes a gate on building height, a new support rule beside the overhang rule; express stops are fixed positions (every 30 floors and floor 100), not free choices.

---

## OD-19. Setting specifics

**Issue.** The setting is fixed only as 100 to 200 years ahead, space opera tone, hard-sci-fi-leaning. CLAUDE.md points at an existing novel for flavour, which cannot be used. Where the tower is, who charters it, what the calendar and currency are, and what the docking port connects to are all open.

**Options.**

- A. Earth, a coastal megacity, with the tower's upper levels serving shuttles to orbit.
- B. Off-world: a pressurised tower on the Moon or Mars, where life support is a core system.
- C. An orbital or rotating habitat structure.

**Recommendation: A for 1.0, details to be written in a setting brief.** It keeps transit stations, garages and weather-free familiar reading of homes and offices, and leaves B as a strong scenario or expansion setting. All proper nouns (city, chartering body, currency, companies) are open and must be invented. Until the brief exists, docs and data use neutral words: "the city", "the charter", "credits".

**Names decided 25 December 2026 (owner):** the city is Brackwater, the chartering body is the Seawall Commission, the currency is ripples (the owner's last word that day, after tally and then eddies), and companies are named as a founder and a trade. The brief is [SettingBrief.md](SettingBrief.md), written on option A; the owner has not ruled on A, B or C separately.

---

## OD-20. Incidents and disasters

**Issue.** CLAUDE.md's debug console can "force disasters" and its service examples include fire stations and clinics, but disasters are not otherwise specified.

**Options.**

- A. **Incidents as service demand.** Small seeded events (a medical call, a small fire, an elevator fault) occur at rates that depend on wear, crowding and coverage. Good coverage resolves them cheaply; poor coverage lets them cost money and satisfaction.
- B. A plus large set-piece disasters.
- C. None.

**Partly ruled (25 December 2026):** the owner asked for breakdowns remedied by maintenance bays and a repair technicians' business, built as milestone 3 step S3-11 (Formulas 46). Fires and medical calls are still open; the rest of A stands.

**Recommendation: A, after milestone 2.** It gives security, medical and maintenance rooms a visible job. B is out of scope for 1.0.

**Not ruled; working assumption from 26 December 2026.** The owner approved milestone 5 ("milestone 5 is approved. Proceed with development and the closeout items from milestones, 1,2,3,4.") without answering its choices one by one. Work goes on with option A for fire, medical calls and security incidents (Sprint5.md choice 5). This is the coordinator's reading of his approval, recorded in [Sprint5.md](../04_Milestones/Sprint5.md); his answer replaces it.

---

## OD-21. Threading and packages inside the simulation assembly

**Issue.** CLAUDE.md says the simulation assembly references only `UnityEngine.CoreModule`, and also says to push pathfinding and diffusion to "C# Jobs or background threads". Unity's job system, Burst and collections are separate packages, so using them breaks the "only CoreModule" rule. The save format also needs a JSON library, which is another reference.

**Options.**

- A. Single-threaded simulation first, with cadence and time-slicing. Add plain .NET background tasks for route computation only if the benchmark requires it, with results applied at a fixed tick. No Unity job packages in the simulation. Save serialization lives in the simulation assembly behind an interface, using one approved JSON library.
- B. Adopt Unity Jobs and Burst in the simulation from the start.

**Recommendation: A.** At the scale in OD-08 a cohort simulation should fit in the tick budget on one thread; that is a judgment to be tested by the benchmark, not a measurement. Starting single-threaded keeps determinism simple. Which JSON library (Unity's Newtonsoft package or another) is to be chosen when the save task starts; record it in ADR006.

**Sprint 1 note (not an owner decision).** The save task used no library: a small JSON reader and writer lives in the simulation assembly, so the "only CoreModule" rule holds and the same code runs outside Unity. Reasoning in ADR006. Switching to Newtonsoft later would change only `SaveJson.cs`.

---

## OD-23. Construction depth

**Issue.** CLAUDE.md calls for "construction elements" in the project goal but does not say how deep building itself goes. The other docs assume paid placement with a structural upkeep cost and a "no floating rooms" support rule.

**Options.**

- A. Instant paid placement. Simplest; construction is only layout.
- B. Timed builds paid in cash: a room is a visible construction site for some game hours before it opens.
- C. Timed builds that also consume materials delivered over the freight network, so building competes with tenants for elevator capacity. Structural tiers (frame, core, foundation depth) gate height.

**Recommendation: B for milestone 1, and decide on C after the goods milestone (M3)** when freight exists and can be judged for fun. C is the most distinctive option and the most expensive; it should be earned by a working freight loop, not assumed.

**Not ruled; working assumption from 26 December 2026.** The owner approved milestone 5 ("milestone 5 is approved. Proceed with development and the closeout items from milestones, 1,2,3,4.") without answering its choices one by one. Work goes on with option A for 1.0: rooms open the moment they are paid for (Sprint5.md choice 8). This is the coordinator's reading of his approval, recorded in [Sprint5.md](../04_Milestones/Sprint5.md); his answer replaces it.

---

## OD-24. Team, art production and business model

**Issue.** CLAUDE.md does not say who makes the game or how it is sold. 3D cel-shaded art and audio are the largest costs and the roadmap's content milestone (M5) cannot be sized without knowing who produces them.

**Open points and recommendations.**

| Point | Recommendation |
|---|---|
| Team | State whether this is solo plus AI agents or a team; decide who makes 3D art and audio before M5 starts |
| Art approach | Modular kit of room parts; lock the style on a small set during M1 and M2 before any volume production |
| Business model | Premium single purchase, no microtransactions |
| Early Access | Decide at M7; a playtest and demo come first either way |
| Target date | Set none until the M1 fun check has passed |
| Input | Mouse and keyboard only until the platform decision (OD-02) settles controller and handheld support |

**Not ruled; working assumption from 26 December 2026.** The owner approved milestone 5 ("milestone 5 is approved. Proceed with development and the closeout items from milestones, 1,2,3,4.") without answering its choices one by one. Work goes on with the code-drawn cel art raised to release quality, and with interface sounds and ambience made in code or from licensed libraries, music to be chosen by the owner by ear later (Sprint5.md choices 2 and 3). This is the coordinator's reading of his approval, recorded in [Sprint5.md](../04_Milestones/Sprint5.md); his answer replaces it.

---

## OD-22. Repo and process housekeeping

Small contradictions in CLAUDE.md that need a one-line ruling each.

| Item | Issue | Recommendation |
|---|---|---|
| `AGENTS.md` | The tree lists a root `AGENTS.md` as the AI prompt file; the file that exists is `CLAUDE.md` | Keep `CLAUDE.md` as the one source. Add `AGENTS.md` only as a pointer to it if another tool needs it |
| ADR location | The tree says `Docs/01_Architecture/ADRs/`; Common Tasks says `Docs/ADRs/` | Use `Docs/01_Architecture/ADRs/` |
| ADR file names | Examples are kebab-case (`001-road-graph.md`); the convention says PascalCase for all files | PascalCase with a number prefix: `ADR001_Topic.md` |
| Roadmap example | "M1: Roads, M2: RCI, M3: Budget" is a city-builder sequence | Superseded by [Roadmap.md](../04_Milestones/Roadmap.md) |
| Common Tasks numbering | Sections are numbered 1, 4, 3, 2 | Cosmetic; renumber when CLAUDE.md is next edited |
| Sandbox scene | "Untracked or isolated" are different things | Track `_Sandbox` in git, exclude it from builds |
| Third-party tools | DOTween, Odin and PrimeTween are given as examples, not choices | Add none until a task needs one; each needs a licence check against OD-04 |
| Crash reporting | Three candidates named, none chosen | Decide in the hardening milestone |
| Benchmark | "50,000-population benchmark city" | Replace with the benchmark tower in OD-08 |
| Docs not yet written | `EntityCatalog.md`, `EdgeCases.md`, `TestingGuide.md`, `BuildAndRelease.md`, `Changelog.md` | Scheduled in the roadmap; the first and last are generated |
| Binary assets | No rule for large files in git | Git LFS for art and audio from the first Unity commit |
| Modding and localisation | Neither is mentioned | Commit to neither yet; keep all data in CSV or JSON and all player-facing strings in tables from the start so both stay cheap |
| Typos in CLAUDE.md | "eduation", "enternaiment", "expimental" | Fix when next edited |

---

## Suggested order of decision

Most blocking first. OD-01, OD-02, OD-03, OD-05 and OD-07 are decided; they stay in the list for reference.

1. OD-01 Engine version and language
2. OD-07 View, camera and floor-plate depth
3. OD-05 Project layout
4. OD-04 Licence
5. OD-03 Title and "remake" framing
6. OD-02 Platforms
7. OD-06 Data pipeline
8. OD-17 Tick rate and time scale
9. OD-16 Determinism level
10. OD-12 Player role and income model
11. OD-13 Demand loop
12. OD-18 Elevator control depth
13. OD-08 Tower scale and budgets
14. OD-14 Tenant tiers
15. OD-11 Progression and win or lose
16. OD-09 Supply chain scope
17. OD-15 Utilities model
18. OD-21 Threading and packages
19. OD-10 Docking port depth
20. OD-19 Setting specifics
21. OD-20 Incidents
22. OD-23 Construction depth
23. OD-24 Team, art production and business model
24. OD-22 Housekeeping
