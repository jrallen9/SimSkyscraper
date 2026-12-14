## Project Overview

SkyScraper project is a Windows, Linux and MacOS video game based on the Simulation genre and specifically in the theme of SimTower and Yoot's Tower.
The game will be based on Unity game engine and a 3D isometric with cel-shaded art theme.
The game is about building a skyscraper in near future genre similar to the novel the Expanse, where the driving gameplays is about economic management simulation.
Players will construct businesses, offices, research and civil administration, eduation, residence, commercial shopping and enternaiment spaces. Gameplay is on building layout, transporting people between floors, lobbies, garages, and public transportation entry points. Players will also manage supply chains for business and consumer goods to fulfill the needs of citizens and business in the tower.
The theme of the game is a space science fiction space opera blended with hard sci-fi realism to allow for expimental technologies and systems in the near future (100-200 years from present day)

## Tech Stack
- **Engine:** Unity 6.6 (GDScript)
- **UI:** Unity UI Toolkit
- **Data:** JSON resource files
- **Audio:** Unity Built-in Audio System
- **Build:** GameCI, CI via GitHub Actions
- **Testing:** Unity Test Framework for unit tests
- **Distribution:** Steam

## Architecture

Project layout:
├── AGENTS.md                  # Root AI system prompt: architecture rules, build commands, coding style
├── Docs/
│   ├── 00_Context/            # High-level vision & hard design constraints
│   │   ├── GamePillars.md     # Core fantasy, target loop, non-negotiable design rules
│   │   └── AntiPatterns.md    # Forbidden patterns (e.g., no MonoBehaviours in Simulation/)
│   ├── 01_Architecture/       # Technical blueprint for AI code generation
│   │   ├── SystemMap.md       # Assembly boundaries, TickSystem order, EventBus contracts
│   │   ├── DataSchemas.md     # ScriptableObject & SaveData JSON schemas
│   │   └── ADRs/              # Short Architecture Decision Records (001-road-graph.md)
│   ├── 02_Simulation/         # Deterministic math & balance specs (Single Source of Truth)
│   │   ├── Formulas.md        # Exact RCI demand, tax, land value, and utility propagation math
│   │   ├── EntityCatalog.md   # Auto-generated Markdown table from ScriptableObjects/CSVs
│   │   └── EdgeCases.md       # Hysteresis buffers, bankruptcy recovery, zero-power behavior
│   ├── 03_Workflows/          # Executable SOPs for AI agents & CI pipelines
│   │   ├── FeatureSpec_Template.md  # Prompt template for specifying a new building/system
│   │   ├── TestingGuide.md    # How AI should write EditMode simulation stress tests
│   │   └── BuildAndRelease.md # CLI build commands, versioning, and changelog generation
│   └── 04_Milestones/         # Active iterative work
│       ├── Roadmap.md         # High-level milestone breakdown (M1: Roads, M2: RCI, M3: Budget)
│       ├── ActiveSprint.md    # Current tasks, acceptance criteria, and AI context pointers
│       └── Changelog.md       # Auto-generated release notes from Conventional Commits
│
├──Assets/
│   ├── Art/                   # Models, Sprites, UI Icons, Shaders
│   ├── Audio/                 # UI clicks, ambient loops, alerts
│   ├── Data/                  # ScriptableObject definitions (Resources, Recipes, Buildings)
│   ├── Prefabs/               # Building views, Agents, UI tooltips & windows
│   ├── Scenes/                # Boot, MainMenu, World, _Sandbox
│   ├── Scripts/               # C# codebase split into Simulation vs. Presentation
│   └── Settings/              # Input Actions, URP settings, Balance curves
├── ThirdParty/                # External tools (e.g., DOTween, Odin, PrimeTween)
│
├── Scripts/
│   ├──Simulation/             # Pure C# (NO UnityEngine.MonoBehaviour here)
│   │   ├── Core/              # TickSystem, GameClock, SaveData models, EventBus
│   │   ├── Economy/           # MarketPricing, SupplyDemand, Ledger, Taxes
│   │   ├── Production/        # Recipes, CraftingQueues, ResourceStorage, Nodes
│   │   ├── Entities/          # BuildingState, WorkerAgent, Inventory models
│   │   └── Progression/       # TechTree, Unlocks, Milestones
│   ├── Presentation/          # Unity Engine layer (MonoBehaviours)
│   ├── Controllers/           # SimulationRunner (drives the C# tick), CameraRig, PlacementTool
│   ├── Views/                 # BuildingView, AgentView (syncs visuals to Simulation state)
│   └── UI/                    # HUD, ResourceBars, LedgerWindows, Charts, Tooltips
├── Data/                      # ScriptableObject blueprints (ItemSO, RecipeSO, BuildingSO)
├── Editor/                    # Custom balance tables, CSV-to-ScriptableObject importers
└── Tests/                     # EditMode unit tests for economy math & production loops

- Isolate third-party assets. Keep Asset Store downloads inside a separate ThirdParty folder so updates do not overwrite or clutter your custom files.

- Include a Sandbox scene. Maintain an untracked or isolated test scene inside Scenes/ to prototype mechanics without breaking main levels.

- Decouple logic from MonoBehaviour. Keep core rules (like damage calculation or inventory state) in plain C# classes so they can be unit-tested independently, leaving MonoBehaviour scripts to handle Unity lifecycle hooks and transforms.

- Drive data with ScriptableObjects. Store shared stats, item definitions, and event channels in ScriptableObjects under Data/ rather than hardcoding values in prefabs.

- Separate UI from game state. Follow an MVP (Model-View-Presenter) or event-driven pattern—as outlined in the Unity Learn modular codebase tutorial—so UI canvases listen for state changes rather than polling gameplay scripts every frame.

- Use three lightweight assemblies to enforce clean architecture and keep compile times near-instant:
  Game.Simulation.asmdef: Contains Data/ and Simulation/. Have it reference only UnityEngine.CoreModule (for ScriptableObject and Mathf), preventing you from accidentally coupling UI or GameObject logic into your economy math.
  Game.Presentation.asmdef: Contains Presentation/. References Game.Simulation and Unity UI/Input packages.
  Game.Tests.asmdef: Contains Tests/. References Game.Simulation so you can run instant EditMode tests verifying that your economy doesn't spiral into infinite inflation or deadlocks without hitting Play.

- Keep scenes modular. Break large levels into multiple additive scenes (LoadSceneMode.Additive) and rely heavily on nested Prefabs to avoid Git merge conflicts on binary scene files.

- Drive the world with a deterministic Tick System. Avoid updating economy math inside Update() with Time.deltaTime; instead, run a SimulationRunner MonoBehaviour that fires discrete simulation ticks (e.g., 5–10 ticks per second) so you can easily implement 1x, 2x, 4x, and Pause speeds.

- Keep save files trivial. Because all live state (balances, inventories, building timers) lives inside plain C# model classes under Simulation/, you can serialize your entire game state to JSON or binary in a few lines of code without scraping GameObjects in the scene.

- Use ScriptableObjects as read-only blueprints. Store static balancing data (base cost, production time, upkeep) in ScriptableObjects, and instantiate lightweight plain C# runtime objects (e.g., BuildingInstance) to track mutable state like current inventory or wear-and-tear.

- Build a CSV/Google Sheets importer early. Economy games live and die by spreadsheet balancing; write a small Editor/ script that parses CSVs into your ScriptableObjects so you can tweak hundreds of prices and production rates in bulk.

- placement is in a grid/tile-based like Satisfactory

- sim people need pathfinding/logistics


## Conventions
- Use PascalCase without spaces. Name all folders and files in PascalCase (e.g., PlayerController.cs) to prevent issues with version control and command-line build tools.

- Inside Project/Scripts/, code is typically split into Core/Runtime logic, Editor scripts, and Tests so Unity can compile them into separate assemblies.

- Match namespaces to folders. Mirror your folder path in C# namespaces (e.g., namespace MyGame.Gameplay.Combat) so dependencies stay obvious.

## Game Design Context

- Balance Faucets and Sinks: Every resource generator (faucet) needs a matching ongoing cost (sink)—such as building maintenance, worker wages, spoilage, or taxes—to prevent late-game inflation where money becomes meaningless.

- Drive Growth via RCI Interdependence: Balance Residential, Commercial, and Industrial (RCI) demand as a closed loop—factories need workers, shops need factory goods and shoppers, and residents need jobs and goods.

- Enforce Service Radius & Capacity: Civic buildings (clinics, fire stations, schools) require two limits: a spatial radius (travel time along roads) and a throughput cap (maximum patients or students served) so one giant hospital cannot cover a sprawling metropolis.

- Make elevators, stairs, escalators, docking ports the Circulatory System. Treat these transports not just as visual paths, but as the primary carrier for traffic, power, water, and services. Every building should validate road access, and traffic congestion should directly throttle commercial deliveries and worker commutes.

- Use Land Value as an Organic Gatekeeper: Let parks, schools, and transit raise surrounding land value, which automatically upgrades low-density homes into high-density apartments—increasing tax revenue while multiplying traffic, garbage, and utility demand.

- Penalize Poor Zoning Separation: Heavy industry and power plants must project pollution and noise radii that suppress nearby residential land value and trigger health problems, forcing players to separate districts and build transit links between them.

- Build in Maintenance Debt Traps: High-tier civic buildings (universities, docking bay, maglev depots) should have high fixed upkeep regardless of usage. Unlocking them too early before the tax base can support them creates an organic financial puzzle.

- Use Taxes & Policies as Sliders, Not Instant Wins: Raising taxes boosts immediate cash flow but slows RCI demand and triggers citizen flight if pushed too high; policies (free transit, recycling, industrial subsidies) should trade budget for specific systemic modifiers.

- Buffer Systemic Failures: Utilities (power blackouts, water shortages, overflowing landfills) should degrade happiness and productivity progressively before causing building abandonment, giving players time to react.

- Build Data Map Modes First: Players govern a city through info-views (traffic heatmaps, land value gradients, power/water grids, pollution clouds). Design your C# grid/graph data layers so any simulation array can be rendered directly as a color-coded terrain overlay.

- Abstract Agents at Scale: Instead of simulating 50,000 individual citizens every tick, use statistical cohorts per building (calculating employment, happiness, and tax output mathematically) and spawn visual cars/pedestrians solely as a sampled representation of active route traffic.


## Common Tasks

1. Build Lifecycle Tasks (Automation & Consistency)

- One-Click Build Editor Script: Write a custom Editor/ menu script using Unity's BuildPipeline.BuildPlayer to automate target platform selection, scene inclusion, output paths, and build numbering so you never misconfigure a release manually.
- Headless / Batchmode CI Builds: Configure GitHub Actions, Unity Cloud Build, or a local batch script (Unity.exe -batchmode -quit -executeMethod) to compile builds automatically on tagged commits, catching missing references or compile errors early.
- Data & Spreadsheet Sync Pre-Build Step: Run a pre-build validation script that re-imports your balancing CSVs into ScriptableObjects and verifies that no recipes, building costs, or tech tree nodes have null references or negative values.
- Asset & Scene Strip Checks: Automate checks to ensure _Sandbox test scenes, debug cheat menus, and unused high-res textures are excluded from release builds.


4. Documentation Lifecycle Tasks (Living & Low-Overhead)

- Living Game Design Doc (GDD) as Markdown in Repo: Keep concise feature specs, formulas, and milestone checklists inside a /Docs folder in your Git repository rather than external wikis so documentation stays versioned alongside the code it describes.
- Auto-Generated Balance & Entity Tables: Write a small Unity Editor script that exports your ScriptableObject stats (building costs, upkeep, power output, RCI weights) directly into a Markdown table or CSV so your balance documentation is always 100% synced with actual game data.
- Architecture Decision Records (ADRs): Write short 1-paragraph notes (Docs/ADRs/001-grid-chunking.md) whenever you make a major technical choice (e.g., switching from NavMesh to custom A* pathfinding) so you remember why a system was built that way six months later.
- Automated Changelogs from Commits: Use Conventional Commits (feat:, fix:, balance:, perf:) so you can generate clean, player-facing patch notes automatically at the end of every milestone.


3. Deployment & Release Lifecycle Tasks

- Semantic Versioning & Save Migration: Use Major.Minor.Patch versioning (e.g., 0.4.2) embedded directly inside save file headers so your game can either run a migration step or warn players cleanly when a milestone breaks old saves.
- Automated Storefront Uploads: Use command-line tools like SteamPipe (steamcmd) or itch.io (butler) inside your build script to push incremental binary diffs directly to beta branches for playtesters.
- Crash & Exception Reporting: Integrate lightweight crash/log capture (such as Unity Cloud Diagnostics, Backtrace, or a custom exception logger) so silent NullReferenceException errors in players' late-game cities are reported with stack traces and save snapshots.
- Staged Rollout Branches: Maintain separate dev, playtest (closed beta), and main (public) channels so you can test risky simulation rebalances with a small group before updating everyone.


2. Test Lifecycle Tasks (Simulation & Performance Validation)

- Headless Simulation Stress Tests (EditMode): Because your simulation core is pure C#, write Unity Test Framework EditMode tests that simulate 10,000+ ticks in seconds to verify that RCI demand, budgets, and utility networks stay balanced without death spirals or NaN errors.
- Save/Load Backward Compatibility Tests: Maintain a folder of reference save files from previous milestones and run an automated test that loads each legacy save into the newest build to catch serialization breaks before players do.
- Automated City Benchmarking (PlayMode): Create a test scene with a pre-built 50,000-population benchmark city that runs at 4x speed while logging frame times, GC allocations, and pathfinding latency so you immediately spot performance regressions.
- In-Game Debug & Telemetry Console: Build a lightweight runtime cheat overlay (~ key) to add cash, unlock milestones, force disasters, and inspect live tick durations while playtesting new features.


## What NOT to Do

- Instant Death Spirals (Zero-Buffer Cascades): Do not let a temporary power dip or traffic jam immediately trigger building abandonment, which tanks tax revenue, forcing you to cut power budgets further. Always add grace periods, hysteresis, and decay buffers so citizens complain for several in-game days before moving out.

- The "Snowball" Late-Game Treasury: Avoid linear tax scaling without scaling municipal problems. If a city of 100,000 prints infinite money with zero effort, the simulation loses tension—introduce late-game challenges like aging infrastructure upkeep, traffic bottlenecks, higher citizen service expectations, or land scarcity.

- Rubber-Banding / Fake Simulation: Players quickly notice and resent when traffic or goods teleport or magically resolve off-screen just to hide broken pathfinding. Keep the underlying math honest, even when abstracting visuals.

- Hidden Modifiers (The "Black Box" City): Never bury crucial penalties (like noise pollution, commute times, or education gaps) inside invisible formulas. If a skyscraper abandons, the player must be able to click it and see the exact breakdown of why.

- All-or-Nothing Thresholds: Avoid cliff-edge rules where 99% water coverage means zero sickness and 100% means instant plague. Use smooth curves so partial shortages cause proportional, recoverable friction.

- One MonoBehaviour Per Citizen or Car: Do not attach Update() loops, NavMeshAgents, or heavy GameObjects to tens of thousands of individual residents. Store citizens as lightweight structs/classes in pure C# arrays, update them in batched ticks, and pool a small cap of visual cars/pedestrians for the camera view.

- Running Economy & Pathfinding on the Main Thread Every Frame: Calculating road graphs, utility propagation, and RCI demand inside Update() will tank frame rates as the city grows. Time-slice heavy updates across ticks (e.g., update power grids every 10 ticks, land value every 30 ticks) and push pathfinding/grid diffusion to C# Jobs or background threads.

- Storing Simulation State Inside Scene GameObjects: Never treat Transform.position or MeshRenderer states as your source of truth. Keep all city state in serializable C# grid/graph data structures so saving, loading, and running headless balance tests don't require loading 3D meshes.

- Recalculating Global Graphs on Every Tile Change: Rebuilding your entire road network or flood-filling water pipes from scratch every time a player drags a 20-tile road causes massive lag spikes. Mark affected chunks or network islands as dirty and recalculate only the modified sub-graph once the player releases the mouse button.

- Over-Engineering Agent AI Early: Do not build bespoke daily schedules, complex social relationships, and dynamic lane-changing AI before your core RCI and budget loop is fun. Start with simple statistical cohorts or basic shortest-path routing, and add depth only where the player can actually see and interact with it.