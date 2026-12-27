# Data Schemas

Status: first draft. Field names and types will change as systems are built; change this file in the same commit. **(OD-nn)** marks a dependency on [OpenDecisions.md](../00_Context/OpenDecisions.md).

Two kinds of data:

- **Blueprints**: static, read-only, authored. ScriptableObject assets under `Assets/Data/`, filled in bulk from CSV, baked at load into plain immutable definitions held by `BlueprintDatabase` (OD-06).
- **Save data**: mutable simulation state, serialized to JSON ([ADR006](ADRs/ADR006_SaveModel.md)).

Conventions for both:

- IDs are stable lowercase strings with a type prefix: `room.office_small`, `transport.elevator_standard`, `good.food`. Never renamed after a save containing them has shipped; retire and add instead.
- Money is a 64-bit integer in minor units (OD-16). Field names end in `Cost`, `Rent`, `Upkeep`, `Price`, `Fee`.
- Time is in ticks (`...Ticks`) or days (`...Days`). One tick is one game minute (OD-17).
- Rates are per day unless the name says otherwise.
- Ratios and scores are floats in 0 to 1 unless stated.
- The class name of each ScriptableObject ends in `Blueprint`; its baked plain form ends in `Def`.

## 1. Blueprints

### 1.1 RoomBlueprint

One per room type. CSV: `Rooms.csv`, one row per room.

| Field | Type | Notes |
|---|---|---|
| `Id` | string | `room.*` |
| `DisplayNameKey` | string | Key of the room's name in the text table, always `<Id>.name` (section 5) |
| `Category` | enum | `Residential`, `Commercial`, `Workplace`, `Civic`, `Infrastructure`, `Entrance` (OD-13) |
| `Width`, `Depth`, `Height` | int | Footprint in cells on the floor grid, and floors tall (OD-07) |
| `MinWidth`, `MaxWidth` | int | Above zero, the room can be built at any width in this range (the lobby); cost and upkeep scale with width |
| `Doors` | list | Door cells on the footprint. The first door's cell is where the room's people step onto the floor |
| `PlacementRules` | flags | `GroundOnly`, `BelowGroundOnly`, `TopOnly`, `MinFloor`, `MaxFloor`, `NeedsExteriorCell` |
| `MinFloor`, `MaxFloor` | int | Used when the matching flag is set |
| `BuildCost` | money | |
| `BaseUpkeep` | money per day | |
| `UpkeepIsFixed` | bool | True: charged in full whether or not the room is used (debt-trap rooms) |
| `BaseRent` | money per day | Zero for non-rentable rooms |
| `MaxTenantTier` | int | 1 if the room has no tiers (OD-14) |
| `CohortArchetypeId` | string | Who occupies it; empty for unoccupied rooms |
| `OccupantCapacity` | int | Residents or staff at full occupancy |
| `JobSlots` | int | Jobs offered |
| `VisitorCapacity` | int | Customers or users served at one time |
| `SpendPerVisit` | money | Commercial rooms |
| `RevenuePerStaff`, `WagePerStaff`, `SuppliesPerStaff` | money per day | A tenant business's day per staffed job at tier 1; zero for rooms that are not businesses (Formulas 29) |
| `Sector`, `InputSector` | enum `SectorKind` | The sector a business room belongs to and the one it buys from (Formulas 30) |
| `InputInsidePerStaff`, `InputOutsidePerStaff` | money per day | Input price per staffed job at tier 1 from a supplier in the tower and from outside (Formulas 30) |
| `SupplyPerStaff` | buyer jobs | How many buyer jobs one staffed job here can supply (Formulas 30) |
| `CycleSensitivity` | share | How far a business's revenue follows the outside cycle (Formulas 31) |
| `ShopKind` | enum `ShopKind` | What a shop sells: meals, everyday goods or leisure (Formulas 32) |
| `PowerDemand`, `WaterDemand`, `PowerSupply`, `WaterSupply` | units | What a room draws while let and what a plant room supplies (Formulas 39). `TransportDef.PowerPerCar` is the draw of one elevator car |
| `ProducePerHour`, `SpoilPerDay`, `WasteCapacity` | units, share, units | Goods a room makes each hour, the share of a shelf lost a day, and the waste a shop holds tidily (Formulas 37) |
| `GoodsPerVisit`, `StockCapacity` | units | Goods one customer uses and the most a shop holds (Formulas 34) |
| `FreightPerHour` | carts | Carts a dock, a lobby or a storage room sends out in an hour (Formulas 34). A room with `StockCapacity` and `FreightPerHour` but no `GoodsPerVisit` is a storage room (Formulas 36) |
| `LevyKind` | enum | `Sales`, `Goods`, `Services`, `Subscriptions`: which levy rate applies to the room's revenue (Formulas 29) |
| `GoodsDemand` | list of `{GoodId, PerDay}` | Milestone 3 (OD-09) |
| `RecipeId` | string | Production rooms only |
| `Service` | `ServiceSpec` or none | See 1.2 |
| `NuisanceEmitted` | list of `{Kind, Strength, Radius}` | Kinds: `Noise`, `Odour`, `Vibration`, `Crowd` |
| `NuisanceSensitivity` | list of `{Kind, Weight}` | |
| `DesirabilityWeights` | `{Height, Access, Quiet, Services, Amenity}` | Weights for this room type; see Formulas |
| `AmenityValue`, `AmenityRadius` | float, int | What this room adds to neighbours' amenity score |
| `Utilities` | `{PowerDemand, WaterDemand, WasteOutput}` | Milestone 3 (OD-15) |
| `MoveOutGraceDays` | float | Overrides the category default if set |
| `UnlockTechId` | string | Empty means available from the start |
| `ViewPrefab` | asset reference | Not in CSV. Presentation only; stripped from the baked `RoomDef` |

### 1.2 ServiceSpec (embedded in RoomBlueprint)

| Field | Type | Notes |
|---|---|---|
| `Kind` | enum | `Security`, `Medical`, `Maintenance`, `Education`, `Sanitation`, more as designed |
| `ReachTicks` | int | Maximum travel time through the transport graph |
| `Capacity` | int | Demand units served per day |

### 1.3 TransportBlueprint

One per transport type: stairs, escalator, elevator variants. CSV: `Transport.csv`.

| Field | Type | Notes |
|---|---|---|
| `Id` | string | `transport.*` |
| `Kind` | enum | `Stairs`, `Escalator`, `Elevator` |
| `Carries` | flags | `Passengers`, `Freight`, `ServiceStaff` |
| `Width` | int | Cells wide per shaft or flight |
| `MinFloorsSpanned`, `MaxFloorsSpanned` | int | Fewest and most floors between the bottom and top landing. Stairs are 1 and 1 (one flight, two floors). An elevator is 0 to its type's limit: it starts on one floor and is extended |
| `MaxCars` | int | Elevators |
| `CarCapacity` | int | People, or freight units |
| `FloorsPerTick` | float | Car speed |
| `StopTicks` | float | Door and dwell time per stop |
| `FlowPerTick` | int | Stairs and escalators: people per tick per direction |
| `TicksPerFloor` | float | Stairs and escalators |
| `ComfortFloors` | int | Stairs: floors people climb willingly |
| `BuildCostBase`, `BuildCostPerFloor`, `BuildCostPerCar` | money | |
| `UpkeepBase`, `UpkeepPerFloor`, `UpkeepPerCar` | money per day | |
| `NuisanceEmitted` | list | As for rooms |
| `UnlockTechId` | string | |

Entrances (lobby, garage, transit station, loading dock, docking port) are rooms with `Category = Entrance` and an `EntranceSpec`:

| Field | Type | Notes |
|---|---|---|
| `Carries` | flags | `Passengers`, `Freight` |
| `ThroughputPerTick` | int | People or freight units that can enter or leave per tick |
| `ArrivalPattern` | enum | `Continuous`, `Scheduled` |
| `ScheduleIntervalTicks`, `BatchSize` | int | For scheduled arrivals (transit, docking port, OD-10). As built for the transit station (Formulas.md 57): `ArrivalEveryTicks`, with the batch being `ThroughputPerTick` times it, and `FarePerUse`. `ArrivalSize` gives a small craft its own batch, and `ArrivalSkillShare[type]` says who rides in (Formulas.md 64) |
| `OutsideWorkerPool`, `OutsideJobPool` | int | People outside who would take a job in the tower, and outside jobs residents could take, through this entrance (Formulas 28) |
| `CatchmentVisitors` | int | Outside people this entrance can supply per day (OD-13) |
| `FeePerUse` | money | Parking, docking |

### 1.4 CohortArchetypeBlueprint

Who lives or works in a room and how they move. CSV: `Cohorts.csv` plus `Schedules.csv`.

| Field | Type | Notes |
|---|---|---|
| `Id` | string | `cohort.*` |
| `Role` | enum | `Resident`, `Worker`, `Visitor` |
| `WorkersPerOccupant` | float | Residents: share who hold jobs |
| `SpendingPerDay` | money | Per person, before tier multiplier |
| `Schedules` | list of `ScheduleCurve` | One per trip purpose |
| `ComfortTripTicks`, `MaxTripTicks` | int | Trip time that starts to hurt, and that is intolerable |
| `PatienceTicks` | int | Queue wait before a batch gives up |
| `ServiceNeeds` | list of `{Kind, Weight, DemandPerDay}` | |

`ScheduleCurve`: `{Purpose, DayType, HourlyRate[24]}`. `Purpose` is one of `ToWork`, `ToHome`, `ToShop`, `ToFood`, `ToLeisure`, `ToService`, `LeaveTower`. `DayType` is `WorkDay` or `RestDay`. `HourlyRate[h]` is the share of the cohort that starts this kind of trip during hour `h`.

### 1.5 GoodBlueprint and RecipeBlueprint (milestone 3, OD-09)

`GoodBlueprint`: `Id` (`good.*`), `DisplayNameKey`, `ImportPrice`, `PriceVariation`, `UnitsPerFreightSlot`, `SpoilDays` (0 for none), `IsWaste`.

`RecipeBlueprint`: `Id` (`recipe.*`), `Inputs` (at most two `{GoodId, PerDay}`), `Outputs` (`{GoodId, PerDay}`), `StaffRequired`.

### 1.6 TechNodeBlueprint and PolicyBlueprint (milestone 4, OD-11)

`TechNodeBlueprint`: `Id` (`tech.*`), `DisplayNameKey`, `ResearchCost`, `Prerequisites` (list of tech IDs), `Conditions` (list of `{Metric, Comparison, Value}`), `Unlocks` (list of blueprint IDs). As built (S4-02, Formulas.md 53): `Id`, `DisplayNameKey`, `Title`, `Summary`, `ResearchCost`, `Prerequisites`, `Unlocks` (unlock ids that rooms and transports name in `UnlockId`); `Conditions` (list of `{Metric: Residents | SectorStaff | Shops, Sector, Value}`) and `RoomDef.UnlockId` came with S4-03 (Formulas.md 54, save format 28). Save data: `Research {Points, PerDay, Earned}` beside `Unlocked` (save format 27).

`PolicyBlueprint`: `Id` (`policy.*`), `DisplayNameKey`, `CostPerDay`, `Modifiers` (list of `{Target, Operation, Value}`). Every modifier must name a constant or factor that appears in Formulas.md, so its effect can be shown in the inspector.

### 1.7 BalanceConstantsBlueprint

One asset. Every named constant in [Formulas.md](../02_Simulation/Formulas.md) is a field here, with the same name. CSV: `Balance.csv` with columns `Name, Value, Unit, Notes`. Baked into an immutable `BalanceDef`. No simulation code contains a numeric literal that is a tuning value.

### 1.8 Validation (importer and pre-build)

The importer and the pre-build check fail on: duplicate or missing IDs, references to unknown IDs, negative costs or capacities, a rentable room with zero capacity, a schedule curve whose rates sum above 1 for a purpose, a tech node with a prerequisite cycle, a room no tech or start set unlocks, a constant in `Balance.csv` with no matching field or the reverse.

## 2. Save data

Top-level JSON object. Derived data (floor regions, graph, routes, overlay caches) is not saved.

```json
{
  "Header": {
    "SaveFormatVersion": 10,
    "GameVersion": "0.1.0",
    "BlueprintHash": "…",
    "SavedAtUtc": "…",
    "TowerName": "…",
    "Summary": { "Day": 12, "Population": 340, "Balance": 1250000 }
  },
  "Clock":   { "Tick": 17280, "DayType": "WorkDay" },
  "Rng":     { "State": "…" },
  "Grid":    { "Columns": 96, "Rows": 1, "MinFloor": -10, "MaxFloor": 130 },
  "Rooms":   [ /* RoomState */ ],
  "Transports": [ /* TransportState */ ],
  "Batches": [ /* TripBatchState */ ],
  "Logistics": { "Orders": [], "FreightBatches": [] },
  "Utilities": { "Power": {}, "Water": {}, "Waste": {} },
  "Economy": { "Balance": 1250000, "Sliders": {}, "Solvency": {}, "LedgerDays": [] },
  "Demand":  { "Residential": 0.2, "Commercial": -0.1, "Workplace": 0.4 },
  "Progression": { "ResearchPoints": 0, "UnlockedTech": [], "Policies": [] },
  "PendingCommands": []
}
```

The grid's occupancy array is not saved; it is rebuilt from room and transport rectangles, and a load fails loudly if two rectangles overlap.

### 2.1 RoomState

| Field | Type | Notes |
|---|---|---|
| `Id` | int | Unique within the save, never reused |
| `BlueprintId` | string | |
| `Column`, `Row`, `Floor` | int | Origin cell (OD-07) |
| `Rotation` | int | Always 0 in the side-on model (rooms cannot be turned); kept for a later deeper plot |
| `BuiltOnDay` | int | |
| `Occupancy` | enum | `Vacant`, `Occupied`, `Unreachable`, `Closed` |
| `OccupantCount` | int | |
| `TenantTier` | int | |
| `TierProgressDays` | float | Signed: toward upgrade or downgrade |
| `MoveInProgress` | float | Unused since move-ins became hourly (Formulas section 15); kept so format version 1 files still load |
| `Grievance` | float | Days of accumulated grievance |
| `Satisfaction`, `Desirability` | float | Smoothed values |
| `LastBreakdown` | list of `{FactorId, Weight, Value}` | Kept after move-out so the player can see why |
| `Wear` | float | 0 to 1 |
| `Stock` | list of `{GoodId, Amount}` | |
| `TripAccumulators` | list of float | One per schedule purpose; carries fractions between ticks |
| `PeopleAway` | int | Occupants currently out of the room |

### 2.2 TransportState

| Field | Type | Notes |
|---|---|---|
| `Id` | int | |
| `BlueprintId` | string | |
| `Column`, `BottomFloor`, `TopFloor` | int | |
| `ServedFloors` | list of int | Elevators |
| `Cars` | list of `CarState` | `{Position, Direction, Load: [{BatchId}], StopTicksLeft, TargetFloor}` |
| `Queues` | list of `{Floor, Direction, BatchIds}` | Order is arrival order |
| `WaitEma` | list of `{Floor, Direction, Ticks}` | Smoothed measured wait |
| `Wear` | float | |

### 2.3 TripBatchState

| Field | Type | Notes |
|---|---|---|
| `Id` | int | |
| `Count` | int | People in the batch |
| `OriginRoomId`, `DestinationRoomId` | int | An entrance room stands in for "outside" |
| `Purpose` | enum | As in schedules |
| `RouteLegs` | list of `{TransportId or Walk, FromFloor, ToFloor}` | Saved, so a load does not reroute people mid-trip |
| `LegIndex`, `LegProgressTicks` | int | |
| `StartedTick`, `WaitedTicks` | int | |

### 2.4 Economy

`Sliders`: `{RentResidential, RentCommercial, RentWorkplace, LevyCommercial}` as multipliers or rates (OD-12).

`Solvency` (as built, save format 26, Formulas.md 52): `{Status: Solvent | Warning | Receivership | Failed, DaysOverLimit, Loan, TermDay, FailedTerms, SpentToday, FailureEnds, DebtLimit}`. `FailureEnds` is false in a sandbox and set by a scenario.

`Policies` (as built, save format 29, Formulas.md 55): `PoliciesOn` and `PolicyCost`, one entry per `PolicyKind` (FreeTransit, Recycling, TrainingGrant, RentControl).

`Focus` (as built, save format 30, Formulas.md 56): `{Sector, Days}`.

`LedgerDay`: `{Day, Entries: [{Category, Amount}]}`. Categories: `Rent`, `Levy`, `Fees`, `Upkeep`, `TransportUpkeep`, `StructuralUpkeep`, `Wages`, `CharterFee`, `GoodsImport`, `Construction`, `Demolition`, `Policy`, `Interest`. Old days are rolled up into monthly totals after `LedgerDetailDays`.

## 3. Versioning

- `SaveFormatVersion` increases by one on any change to save structure or meaning. Each increase ships with a step in the migration chain (`SaveCodec.Migrate`) and a reference save written by that build, kept in `Assets/Scripts/Tests/ReferenceSaves` (inside `Assets` so the Unity test run can read it too; `SaveFixtures/` at the root is unused). `SaveFixtureTests` loads every one and fails if the current format has none. The header keeps the format the file was written in. Format 7 (19 December 2026) adds tenant tiers and format 8 (20 December 2026) adds room wear; older saves read as tier 1 and unworn. Format 9 (22 December 2026) saves each room's service and amenity scores as of the top of the hour, because rooms now take their desirability step on different ticks of the hour; an older save has none until the next hour starts. The one exception so far: format 1 (deep floors with corridor cells, sprint 1 prototype) is refused with a clear message instead of migrated, because the side-on model of format 2 (ADR003) has no place for depth or corridors. Format 3 (17 December 2026) adds elevator schedules per car; a format 2 save loads unchanged with every car on Automatic, and the milestone 1 reference save is its fixture. Format 4 (same day) adds each car's hourly plans, the riders-per-hour counts on a shaft and the `ScheduleSurcharge` ledger line; formats 2 and 3 load unchanged, with two-way plans and the new ledger line at zero. Format 5 (19 December 2026) adds each car's hourly dispatch types; older saves load unchanged with every hour selective collective. Format 6 (same day) raises the grid to 130 floors (an older save is extended on loading), adds an elevator's `SkippedFloors`, the `IsSkyLobby` room flag, the `Structure` room category and `SkyLobbyEveryFloors` in the balance constants. Format 10 (22 December 2026) adds the unlock list (`Unlocked`) and dispatch type 3 (destination control); `TransportDef` gains `StopEvery`, `ExtraStops` and `UnlockId`. Older saves have nothing unlocked. Format 11 (22 December 2026) adds the `Debug` ledger line (cash moved by the debug console) and a command's `Amount`; an older ledger day gains the line at zero. Its reference save was given 250,000 through that line on day 2. Format 15 (24 December 2026) adds goods made in the tower, waste, what shops pay for goods, the goods ledger and the `GoodsSales` ledger line (Formulas 37); an older save has no waste and its goods ledger starts from what is on the shelves. Format 16 (25 December 2026) adds `Economy.Utilities` (Formulas 39); an older tower is given a power and water connection sized to it on loading. Format 17 (same day) adds floor bands (Formulas 40); the floors an older tower already has stay fully reached. Format 18 (same day) adds sanitation rooms and the waste disposal fee (Formulas 42): `RoomState.WasteOnCall`, `BatchState.Collecting` and the ledger column `WasteDisposal`, all zero in an older save. Format 19 (same day) adds medical devices as a kind of goods (Formulas 43): `BatchState.Exporting`, `RoomState.ExportedToday/Yesterday`, `GoodsLedger.Exported`, the ledger columns `ExportFees` and `FacilitySupplies`; a clinic in an older save gets a full shelf. 20 (same day) adds parts, vehicles and food as kinds of goods (Formulas 44): `RoomState.InputStock/InputOnOrder`, `BatchState.ForInput`; an occupied maker in an older save gets a full input shelf. Format 21 (same day) adds room faults (`Fault`, `FaultDays`, `FaultWork`) and the `Repairs` ledger line (Formulas 46); an older room reads as working. Format 22 (same day) adds elevator car wear and faults (`Wear`, `Fault`, `FaultDays`, `FaultWork` on a car; Formulas 48); an older car reads as unworn and running. 24 (same day; 23 is kept for other work) adds the shared kitchen (Formulas 51): `RoomState.MealsYesterday`. Format 25 (25 December 2026) adds the parking fee: `EconomyState.FeesOn` gains a third switch and each entrance counts `PassedToday`, the people who came in through it that day (Formulas.md 49). An older save keeps the fee switches it had.
- `GameVersion` is the build's semantic version.
- `BlueprintHash` is a hash of all baked definitions. A mismatch on load is allowed (balance changes are normal) and is logged; it is included in crash reports.

## 4. Save data as built (format version 1, sprint 1)

Section 2 is the target shape. This is what format version 1 contains. The source of truth is `Assets/Scripts/Simulation/Core/TowerState.cs`: every public field is saved and hashed, every `[NonSerialized]` field is derived and rebuilt on load.

File: gzip of `{ "Header": {…}, "State": {…} }`. `Header` is as in section 2. `State` is `TowerState`:

| Field | Notes |
|---|---|
| `Clock.Tick` | Day, hour and day type are computed from the tick |
| `Rng.State` | 64-bit generator state |
| `Grid` | `Columns`, `Rows`, `MinFloor`, `MaxFloor` |
| `NextRoomId`, `NextTransportId`, `NextBatchId`, `NextCommandId` | IDs are never reused |
| `Rooms` | Below |
| `FloorCells` | Cell indices of cells with floor plate, sorted. Plate lies under rooms and shafts and is what people walk on. A save in which something stands on no plate is refused as damaged |
| `Transports`, `Batches` | Below |
| `Visits` | People currently inside a food or shop room: `RoomId`, `CohortRoomId`, `Count`, `LeaveTick`. `CohortRoomId` 0 means outside visitors, on a batch too |
| `Visitors` | Outside visitors (Formulas.md section 16): `Accumulator`, `Day`, `Inside`, `PoolToday` and the parts it was made from (`Residents`, `Workers`, `ShopKinds`, `Connections`), `EnteredToday`, `EnteredYesterday`, `TurnedBackToday`, `TurnedBackYesterday` |
| `Economy` | `Balance`, `RentSliders` (one per room category), `LedgerDays` |
| `Demand` | `Residential`, `Commercial`, `Workplace` |
| `PendingCommands` | Commands queued but not yet applied |

Not in version 1: `Logistics`, `Utilities`, `Progression`, solvency state.

**RoomState.** `Id`, `BlueprintId`, `Column`, `Row`, `Floor`, `Rotation`, `StretchWidth` (width of a stretched room, 0 for the blueprint's), `Interior` (the interior the current tenant brought, 1 to the blueprint's `InteriorStyles`, picked at move-in and never the same as the last tenant's; 0 if never let), `BuiltOnDay`, `Occupancy`, `Reachable`, `DemolishWhenVacant`, `OccupantCount`, `Present`, `Outside`, `AtVisit`, `Visitors`, `TripAccumulators`, `MoveInProgress`, `VacatedOnDay`, `Grievance`, `WarningActive`, `Satisfaction`, `Desirability`, `LastBreakdown`, `TopFactor`, the trip statistics (`TripTicksSum`, `TripsCompleted`, `TripsFailed`, `HasTripStats`, `AvgTripTicks`, `FailedTripShare`) and the attendance and visit statistics (`PeakPresentToday`, `Attendance`, `VisitsToday`, `VisitsYesterday`, `HasVisitStats`).

- `Occupancy` is `Vacant`, `Occupied` or `MovingOut`. Reachability is the separate `Reachable` flag, so an occupied room that loses its route stays occupied and its tenants complain, rather than changing state.
- `PeopleAway` from section 2.1 is replaced by counts of where the occupants are: `Present` in the room, `Outside` the tower, `AtVisit` in another room. The rest are in batches. The conservation check is `OccupantCount = Present + Outside + AtVisit + people in this room's batches`.
- `Visitors` is other rooms' people currently inside this room.
- `TenantTier`, `TierProgressDays`, `Wear` and `Stock` are not in version 1.

**TransportState.** `Id`, `BlueprintId`, `Column`, `Row`, `BottomFloor`, `TopFloor`, `CarCount`, `Closing`, `Cars`, `Queues`, `Climbers`.

- `CarState`: `Position` (floor, fractional), `Direction`, `StopTicksLeft`, `HasTarget`, `TargetFloor`, `TargetDirection`, `Riders` (batch IDs), `RiderCount`, and from format 3 `Scheduled` (off Automatic), `HasWaitingFloor`, `WaitingFloor` (where a scheduled car with no call goes to park), and from format 4 `WorkDayPlan` and `RestDayPlan` (24 traffic modes each: 0 two-way, 1 up-peak, 2 down-peak, 3 random) and `DwellUntilTick`, and from format 5 `WorkDayDispatch` and `RestDayDispatch` (24 dispatch types each: 0 selective collective, 1 collective, 2 push-button) and `ServedCallTick`.
- `QueueState`, one per floor and direction: `Entries` (`BatchId`, `EnqueuedTick`, in arrival order), `People`, `WaitEma`, `LastEmaTick`, `LastBoardTick`, `RoutingWait` (the snapshot routing uses), `ClaimCar` (the car answering the call, or -1), `Overflowing`. The measured wait lives here rather than in a separate `WaitEma` list.
- `Climbers`: batches on stairs, `BatchId` and `TicksLeft`.
- `ServedFloors` is not in version 1; an elevator serves every floor in its range.

**BatchState.** `Id`, `Count`, `CohortRoomId` (whose people these are), `OriginRoomId`, `DestinationRoomId`, `Purpose`, `Returning`, `Legs`, `LegIndex`, `LegProgressTicks`, `Phase`, `Column`, `Row`, `Floor`, `StartedTick`, `QueueEnterTick`, `TriedReroute`, `NeedsReplan`. A leg is `Kind` (walk or ride), `TransportId`, `FromFloor`, `ToFloor`, `ToColumn`, `ToRow`, `Ticks`.

**LedgerDay.** `Day`, `StartBalance`, `Amounts` (one whole-unit total per `LedgerCategory`). The balance at the end of a day equals `StartBalance` plus the sum of `Amounts`; a test checks it. Days older than `LedgerDetailDays` are dropped; monthly roll-up is not built yet.

## 5. The text table (ADR010, Sprint5.md S5-03)

Every word the player reads is in `Assets/Resources/Text/<language>.json`, a flat JSON object of key and text. English (`en.json`) is the source. The code names a key with `Loc.T`; nothing in a save or in the simulation's state is a looked-up word.

```json
{
 "budget.budget": "Budget",
 "hud.balance_2": "Balance {0}",
 "room.lobby.name": "Lobby",
 "room.lobby.summary": "The entrance. People arrive and leave here, ...",
 "tech.leisure.name": "Leisure rooms",
 "tech.leisure.summary": "The lounge and the garden. ...",
 "scenario.first_charter.brief": "The Seawall Commission has chartered you an empty plot ..."
}
```

| Key | What it is |
|---|---|
| `<area>.<words>` | A text of a window or a wording class. The area is the window (`hud`, `budget`, `inspector`, `estate`, ...) |
| `<Id>.name` | The name of a room, transport, research node, scenario or holding. This is its `DisplayNameKey` |
| `<Id>.summary` | A room's or transport's line in the build menu (optional), a research node's and a holding's description |
| `<Id>.brief` | A scenario's brief |
| `setting.*` | The names of the setting: city, charter body, currency, companies, founders and trades |
| `debug.*` | The debug window. Not translated |

A text with values is a template: `{0}`, `{1}` are filled in order, and a brace that is not a placeholder is doubled. `Title`, `Summary` and `Brief` are no longer columns of `Tech.csv`, `Scenarios.csv` and `Holdings.csv` or fields of the assets. The asset generator stops if a blueprint has no name in the table, and `TextTableTests` fails on a key the code names that is missing, on a text nothing uses, and on English left in the scanned sources.
