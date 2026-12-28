# Formulas

Status: first draft. This file is the single source of truth for simulation math. Code implements what is written here; if they differ, one of them is a bug. Change the formula here in the same commit as the code.

Every constant is named, lives in `BalanceConstantsBlueprint` ([DataSchemas.md](../01_Architecture/DataSchemas.md), 1.7), and has a starting value below. **Starting values are untested guesses to begin tuning from, not balanced numbers.** **(OD-nn)** marks a dependency on [OpenDecisions.md](../00_Context/OpenDecisions.md).

CLAUDE.md asks for "RCI demand, tax, land value, and utility propagation math". The tower versions are: R/C/W demand (section 8), rent and levy (9), desirability (5), and utility pools (12). The mapping is explained in [GamePillars.md](../00_Context/GamePillars.md).

## 0. Conventions and helpers

- One tick is one game minute; `TicksPerDay = 1440` (OD-17).
- Money is integer minor units; results are rounded half away from zero at the point they enter the ledger (OD-16).
- Scores are in 0 to 1 unless stated.

```
Clamp01(x)          = min(1, max(0, x))
Lerp(a, b, t)       = a + (b - a) * Clamp01(t)
Smoothstep(a, b, x) = t*t*(3 - 2t),  t = Clamp01((x - a) / (b - a))
SoftCap(x)          = 1 - exp(-x)                    maps 0..inf to 0..1
Approach(v, target, tau, dt) = v + (target - v) * (1 - exp(-dt / tau))
```

`Approach` is the standard smoother. `tau` is the time for about 63% of a change to arrive. Where a value should fall faster than it rises, there are two constants, `TauDown` and `TauUp`.

Rules that apply to every formula here:

1. No step functions on simulation quantities. Use `Smoothstep` or `SoftCap`.
2. Every consequence (vacancy, tier loss, insolvency) goes through an accumulator with a grace period.
3. A threshold that triggers a state change has a separate, more lenient threshold to undo it.
4. Every term of every score is stored in the room's breakdown and shown in the inspector.

## 1. Trip generation

For each occupied room `r` with `N_r` occupants and archetype `a`, for each trip purpose `p`:

```
rate_p(tick) = N_present * HourlyRate_a,p[hour] / 60          trips per tick
acc_r,p     += rate_p
emit         = floor(acc_r,p);  acc_r,p -= emit
```

`N_present` is the number of the cohort currently at the origin of that purpose (people at home for `ToWork`, people at work for `ToHome`). `emit` people form one trip batch, merged into an existing batch of the same origin, destination and purpose if one was created in the last `BatchMergeTicks` and has not left the origin floor region.

Destination choice for purposes without a fixed destination (`ToShop`, `ToFood`, `ToLeisure`): among reachable rooms offering that purpose, pick the highest

```
attract = TierMatch * FreeCapacityShare * StockFulfilment / (1 + routeTime / ShopTripScale)
```

with ties broken by room ID. `FreeCapacityShare = Clamp01(1 - visitors / VisitorCapacity)`.

Outside commuters and visitors (OD-13) are generated at entrances the same way, from the entrance's catchment, limited by `ThroughputPerTick`.

| Constant | Start | Unit |
|---|---|---|
| `BatchMergeTicks` | 5 | ticks |
| `MaxBatchSize` | 40 | people |
| `ShopTripScale` | 20 | ticks |

## 2. Transport: time, capacity and wait

All speeds are stylised (OD-17).

**Walking** within a floor region: `ticks = cells / WalkCellsPerTick`, where `cells` is the distance along the floor between the two points, which in the side-on model is the difference in columns (OD-07, ADR003). No capacity limit in 1.0.

**Stairs and escalators** from floor `f1` to `f2`, `n = |f2 - f1|`:

```
ticks = n * TicksPerFloor
flow  = at most FlowPerTick people per tick per direction; excess queues at the foot
```

Stairs get a perceived-cost multiplier used for routing and trip stress, not for actual travel time:

```
stairEffort = 1 + (n / ComfortFloors)^2
```

**Elevators** are simulated car by car. For a car:

```
travelTicks(f1, f2) = |f2 - f1| / FloorsPerTick
stopTicks           = StopTicks + boarders * BoardTicksPerPerson
load               <= CarCapacity         a batch too large for the space left is split
```

Dispatch (OD-18, automatic): a car continues in its direction while there are calls or riders ahead, then reverses; an idle car goes to the nearest unanswered call; two cars in a bank do not answer the same call. Queues are first come, first served per floor and direction.

**Planning estimate**, shown in the build preview and used to sanity-check the simulated result. For a bank with `C` cars serving `F` floors above its base, average stops per round trip `S = min(F, CarCapacity * StopsPerRiderFactor)`:

```
roundTrip   = 2 * F / FloorsPerTick + (S + 1) * StopTicks + 2 * CarCapacity * BoardTicksPerPerson
capacity    = C * CarCapacity / roundTrip                 people per tick, one direction
expectWait  = roundTrip / (2 * C)                         at light load
utilisation = arrivalsPerTick / capacity
expectWait' = expectWait * (1 + utilisation^2 / max(0.05, 1 - utilisation))   for utilisation < 1
```

At `utilisation >= 1` the queue grows without limit; the preview says "over capacity" instead of a number.

**Measured wait**, the value everything else uses:

```
WaitEma[floor, dir] = Approach(WaitEma, lastBoardedWait, WaitEmaTau, dt)
```

updated each time a batch boards. If nobody has boarded for `WaitStaleTicks` and the queue is not empty, the oldest waiter's current wait is used, so a dead elevator cannot keep a good average.

**Patience.** A batch that has waited `PatienceTicks` at one queue tries to reroute from where it is. If no other route is cheaper, it keeps waiting until `GiveUpFactor * PatienceTicks`, then abandons the trip: it walks back to its origin, the trip counts as failed, and `TripFailed` is raised. Nobody disappears.

| Constant | Start | Unit |
|---|---|---|
| `WalkCellsPerTick` | 2 | cells |
| `BoardTicksPerPerson` | 0.05 | ticks |
| `StopsPerRiderFactor` | 0.5 | |
| `WaitEmaTau` | 30 | ticks |
| `WaitStaleTicks` | 20 | ticks |
| `GiveUpFactor` | 2.5 | |

Per-type values (`FloorsPerTick`, `StopTicks`, `CarCapacity`, `FlowPerTick`, `TicksPerFloor`, `ComfortFloors`) are in `TransportBlueprint`.

## 3. Routing cost

Cost of a route is the sum over its legs:

```
legCost(walk)      = cells / WalkCellsPerTick
legCost(stairs)    = n * TicksPerFloor * stairEffort
legCost(escalator) = n * TicksPerFloor + queueEstimate
legCost(elevator)  = WaitEma[floor, dir] + travelTicks + StopTicks * expectedStops
routeCost          = sum(legCost) + TransferPenalty * (verticalLegs - 1)
```

Changing from one transport to another costs `TransferPenalty`. Carrying on from one flight of stairs to the next where they share a landing (a stairwell) is not a change and costs nothing.

**Stairs before elevators (owner request, 16 December 2026).** A route is chosen in this order:

1. Stairs alone, if the destination can be reached with no more than `MaxStairFlights` flights. One flight is one floor. This wins even when an elevator would be quicker.
2. Otherwise the cheapest route that climbs no more than `MaxStairFlights` flights in all. Stairs may carry people to or from an elevator.
3. Otherwise, so that a tower with no elevator still works, the cheapest route of any kind.

The owner's wording also had people prefer stairs "except when destination is over 3 floors away and over 10 tiles away", counting a flight as one tile. Under rule 1 a stairs route never covers more than 3 floors, so that exception cannot arise and is not coded; if long walks to a far stairwell turn out to look wrong in play, a walking limit on rule 1 is the place to add it.

**Elevators and the lobby (owner request, 16 December 2026).** An elevator lets people on and off at the ground floor only where its shaft stands in an entrance room (a lobby). Every other stop is open. An elevator that reaches the ground outside a lobby still serves its other floors, for people who get to it by stairs or another elevator.

A batch with a cached route switches only if `newCost < oldCost * (1 - RouteSwitchMargin)`.

| Constant | Start | Unit |
|---|---|---|
| `TransferPenalty` | 3 | ticks |
| `MaxStairFlights` | 3 | flights; 0 turns the stairs rules off |
| `RouteSwitchMargin` | 0.15 | |
| `RouteRefreshTicks` | 15 | ticks |

## 4. Nuisance

Tower version of pollution and noise radii. For nuisance kind `k`, emitter `e` with strength `S_e` and radius `R_e`, at cell `c`:

```
dist(c, e)   = |dColumn| + FloorDistanceWeight_k * |dFloor|       measured from the emitter's nearest cell
contrib_e(c) = S_e * max(0, 1 - dist / R_e)^2
raw_k(c)     = sum over emitters of contrib_e(c)
Nuisance_k(c)= SoftCap(raw_k(c))
```

(Replaced on 25 December 2026 by the stacking rule of section 41; the mean below is how it stood before.) A room's nuisance load is the sensitivity-weighted mean over the kinds, each kind averaged over the room's cells:

```
NuisanceLoad_r = sum_k(Sensitivity_r,k * Nuisance_k(r)) / sum_k(Sensitivity_r,k)
```

The quadratic falloff has no edge discontinuity. `SoftCap` means stacking emitters gives diminishing harm. Emitters are also receivers only of kinds they list a sensitivity for.

| Constant | Start |
|---|---|
| `FloorDistanceWeight_Noise` | 3 |
| `FloorDistanceWeight_Odour` | 2 |
| `FloorDistanceWeight_Vibration` | 4 |
| `FloorDistanceWeight_Crowd` | 6 |

## 5. Desirability

Tower version of land value. Per room, five component scores:

```
HeightScore  = Smoothstep(0, HeightFullFloor, floor)                    0 for below-ground floors
AccessScore  = 1 - Smoothstep(AccessGoodTicks, AccessBadTicks, routeCostToNearestEntrance)
QuietScore   = 1 - NuisanceLoad_r
ServiceScore = weighted mean of Coverage_r,s over the services its archetype needs   (section 6)
AmenityScore = SoftCap(sum over amenity rooms within AmenityRadius of AmenityValue * max(0, 1 - dist / AmenityRadius))

target = (wH*HeightScore + wA*AccessScore + wQ*QuietScore + wS*ServiceScore + wM*AmenityScore)
         / (wH + wA + wQ + wS + wM)
Desirability_r = Approach(Desirability_r, target, DesirabilityTauDays, dt)
```

The weights `w*` come from the room's `DesirabilityWeights`, so each room type values different things: homes weight height and quiet, offices weight access and services, shops weight access and care little for height. A room type can give height a zero weight; ground-floor shops should not be punished for being low.

| Constant | Start | Unit |
|---|---|---|
| `HeightFullFloor` | 80 | floors |
| `AccessGoodTicks` | 5 | ticks |
| `AccessBadTicks` | 40 | ticks |
| `DesirabilityTauDays` | 3 | days |

## 6. Service coverage

Tower version of service radius and capacity. For service kind `s`, each facility `f` has `ReachTicks_f` and `Capacity_f`. Each room `r` that needs `s` has demand `d_r,s` per day.

```
reach_f(r)  = 1 - Smoothstep(ReachSoftStart * ReachTicks_f, ReachTicks_f, routeCost(f, r))
```

Assignment, in room ID order: each room is assigned to the facility with the highest `reach_f(r)` above zero. Then per facility:

```
load_f        = sum of d_r,s over assigned rooms
fulfil_f      = min(1, Capacity_f / max(load_f, epsilon))
Coverage_r,s  = reach_f(r) * fulfil_f
```

An overloaded facility serves everyone proportionally worse, never some rooms fully and others not at all. A room with no facility in reach has coverage 0. One pass per run; rooms do not re-shuffle to less loaded facilities in this draft (a second balancing pass is a known possible refinement).

| Constant | Start |
|---|---|
| `ReachSoftStart` | 0.6 |

## 7. Satisfaction and occupancy

### 7.1 Factor scores

Each occupied room computes these, all 0 to 1, higher is better:

```
TripScore     = 1 - Smoothstep(ComfortTripTicks, MaxTripTicks, avgTripTicks_r)
                  then multiplied by Clamp01(1 - TripFailWeight * failedTripShare_r)
RentScore     = 1 - Smoothstep(1.0, RentToleranceMax, rentCharged / fairRent)       (section 9)
ServiceScore  = as in section 5
GoodsScore    = mean StockFulfilment over goods the room needs (section 11); 1 if it needs none
QuietScore    = 1 - NuisanceLoad_r
UtilityScore  = min over utilities of SupplyRatio (section 12); 1 before utilities exist
CustomerScore = Clamp01(visitsPerDay / ExpectedVisits)       commercial rooms only
StaffScore    = Clamp01(staffPresent / JobSlots)             workplaces and commercial only
```

`avgTripTicks_r` and `failedTripShare_r` are smoothed over `TripStatsTauDays` across the cohort's completed and failed trips.

### 7.2 Satisfaction

```
target_r = sum_i(w_i * Factor_i) / sum_i(w_i)        over the factors that apply to the room's category
tau      = SatTauDown if target_r < Satisfaction_r else SatTauUp
Satisfaction_r = Approach(Satisfaction_r, target_r, tau, dt)
```

A weighted mean, not a product, so one bad factor hurts in proportion and cannot zero everything. The breakdown stores each `w_i`, `Factor_i` and the contribution `w_i * (Factor_i - 1) / sum(w)` so the inspector can list "what is costing this room the most".

### 7.3 Move-out with grace and hysteresis

Run daily per occupied room:

```
if   Satisfaction_r < MoveOutThreshold:
        Grievance_r += (MoveOutThreshold - Satisfaction_r) / MoveOutThreshold
elif Satisfaction_r > RecoverThreshold:
        Grievance_r  = max(0, Grievance_r - GrievanceRecoveryPerDay)
# between the two thresholds grievance holds steady

warning raised  when Grievance_r >= WarningShare * MoveOutGraceDays
tenant leaves   when Grievance_r >= MoveOutGraceDays
```

At the worst possible satisfaction a tenant still takes `MoveOutGraceDays` days to leave; at mild dissatisfaction it takes much longer. On leaving, the room becomes `Vacant`, keeps `LastBreakdown`, and `RoomOccupancyChanged` carries the top factor as the reason.

### 7.4 Move-in

Run daily per vacant, reachable room of category `X`:

```
MoveInProgress_r += MoveInRatePerDay * max(0, Demand_X) * Lerp(MoveInDesirabilityFloor, 1, Desirability_r)
occupied when MoveInProgress_r >= 1        (then reset to 0)
```

New tenants start at `Satisfaction = NewTenantSatisfaction` and `Grievance = 0`. A room vacated in the last `RelistDays` has its rate multiplied by `RelistRateFactor`, so a room with an unfixed problem does not churn tenants every few days.

### 7.5 Tenant tier (OD-14)

Run daily per occupied room with `MaxTenantTier > 1`:

```
if   Desirability_r > TierUp[tier]   and Satisfaction_r > RecoverThreshold:  TierProgressDays += 1
elif Desirability_r < TierDown[tier]:                                        TierProgressDays -= 1
else: TierProgressDays moves 1 toward 0

tier += 1 when TierProgressDays >=  TierDwellDays     (then reset)
tier -= 1 when TierProgressDays <= -TierDwellDays     (then reset)
```

`TierDown[t] < TierUp[t-1]` always, so a room cannot flip between tiers on a small change. A higher tier multiplies rent by `TierRentMult[tier]`, spending by `TierSpendMult[tier]`, and raises the factor weights for services, goods and trips by `TierExpectationMult[tier]`.

| Constant | Start | Unit |
|---|---|---|
| `TripFailWeight` | 2 | |
| `TripStatsTauDays` | 2 | days |
| `SatTauDown` | 1.5 | days |
| `SatTauUp` | 3 | days |
| `MoveOutThreshold` | 0.45 | |
| `RecoverThreshold` | 0.5 | |
| `MoveOutGraceDays` | 5 (per category override) | days |
| `GrievanceRecoveryPerDay` | 0.5 | |
| `WarningShare` | 0.3 | |
| `MoveInRatePerDay` | 0.5 | |
| `MoveInDesirabilityFloor` | 0.2 | |
| `NewTenantSatisfaction` | 0.6 | |
| `RelistDays` | 5 | days |
| `RelistRateFactor` | 0.3 | |
| `TierUp[1..]` | 0.7, 0.85 | |
| `TierDown[2..]` | 0.62, 0.78 | |
| `TierDwellDays` | 10 | days |
| `TierRentMult[1..3]` | 1.0, 1.4, 2.0 | |
| `TierSpendMult[1..3]` | 1.0, 1.4, 2.0 | |
| `TierExpectationMult[1..3]` | 1.0, 1.3, 1.7 | |

## 8. Demand (R/C/W)

Tower version of RCI (OD-13). Computed daily. Each value is in -1 to 1; positive means vacant rooms of that category fill, negative means none do and the category's rent tolerance tightens (section 9).

Inputs, all from occupied rooms and entrances:

```
Jobs        = sum of JobSlots in occupied workplaces, commercial and civic rooms
LocalLabour = sum over homes of OccupantCount * WorkersPerOccupant
OutsideLabour = min(sum of entrance CatchmentWorkers, entrance passenger capacity per day * CommuterShare)
Labour      = LocalLabour + OutsideLabourWeight * OutsideLabour
Spending    = sum over cohorts present of SpendingPerDay * TierSpendMult      residents, workers, visitors
ShopCapacity= sum over occupied commercial rooms of VisitorCapacity * turnsPerDay * SpendPerVisit
Vacancy_X   = vacant reachable rooms of X / all rooms of X         (0 if none built)
```

Demand:

```
jobBalance    = (Jobs - Labour) / max(Jobs + Labour, 1)            -1 .. 1; positive means unfilled jobs
spendBalance  = (Spending - ShopCapacity) / max(Spending + ShopCapacity, 1)

rawR = aR1 * jobBalance      + aR2 * (avgSat_R - 0.5) - aR3 * RentPressure_R + OutsidePull_R
rawW = -aW1 * jobBalance     + aW2 * (avgSat_W - 0.5) - aW3 * RentPressure_W + OutsidePull_W
rawC = aC1 * spendBalance    + aC2 * (avgSat_C - 0.5) - aC3 * RentPressure_C - aC4 * LevyPressure

Demand_X = Approach(Demand_X, tanh(rawX), DemandTauDays, 1 day)
```

- Unfilled jobs pull residents in; surplus labour pulls workplaces in. Spending in excess of shop capacity pulls shops in.
- `avgSat_X` with no rooms of X yet is 0.5, so the term is zero.
- `RentPressure_X = Smoothstep(1.0, RentToleranceMax, RentSlider_X)`; `LevyPressure = Smoothstep(LevyFree, LevyMax, LevyRate)`.
- `OutsidePull_X` is a small positive constant that keeps an empty tower from being stuck at zero demand. It shrinks as the tower grows: `OutsidePull_X = OutsidePullBase_X / (1 + rooms_X / OutsidePullHalfRooms)`.
- Vacancy does not enter demand directly; it limits how fast demand converts to tenants through move-in (7.4).

| Constant | Start |
|---|---|
| `aR1, aR2, aR3` | 1.2, 0.8, 1.0 |
| `aW1, aW2, aW3` | 1.2, 0.8, 1.0 |
| `aC1, aC2, aC3, aC4` | 1.5, 0.6, 0.8, 1.0 |
| `OutsideLabourWeight` | 0.6 |
| `CommuterShare` | 0.5 |
| `OutsidePullBase_R, _W, _C` | 0.3, 0.3, 0.1 |
| `OutsidePullHalfRooms` | 30 |
| `DemandTauDays` | 2 |

## 9. Income: rent, levy and fees

Player role is a chartered tower authority (OD-12). CLAUDE.md's "tax" becomes rent sliders plus a commerce levy.

**Rent**, daily, per occupied room:

```
fairRent_r    = BaseRent * TierRentMult[tier] * Lerp(FairRentFloor, FairRentCeiling, Desirability_r)
rentCharged_r = BaseRent * TierRentMult[tier] * RentSlider_X
```

The player sets `RentSlider_X` per category between `RentSliderMin` and `RentSliderMax`. What the tenant thinks of it is `RentScore` in 7.1, which compares charged to fair: a desirable room tolerates a high slider, a poor one does not. So desirability raises income only if the player also sets rent to capture it, and overcharging poor rooms empties them, slowly.

**Sales and levy**, accrued per visit, per commercial room:

```
sale        = SpendPerVisit * TierSpendMult[visitorTier] * StockFulfilment_r
levyIncome  = sale * LevyRate
```

The cost of a high levy is `LevyPressure` on commercial demand (section 8). A per-shop profit model is not in this draft.

Visits happen only when a customer batch physically arrives (section 1), and are capped by `VisitorCapacity`. A congested route means fewer arrivals and less levy.

**Fees**: `FeePerUse` per person or freight unit through a garage or docking port.

| Constant | Start |
|---|---|
| `FairRentFloor`, `FairRentCeiling` | 0.6, 1.4 |
| `RentSliderMin`, `RentSliderMax` | 0.5, 2.0 |
| `RentToleranceMax` | 1.6 |
| `LevyFree`, `LevyMax` | 0.05, 0.30 |

## 10. Costs: upkeep, wear, structure, charter

**Room upkeep**, daily:

```
usage_r   = 1 if UpkeepIsFixed else Lerp(VacantUpkeepShare, 1, occupancyShare_r)
upkeep_r  = BaseUpkeep * usage_r * (1 + WearUpkeepFactor * Wear_r)
```

Fixed-upkeep rooms cost the same full or empty. This is the "maintenance debt trap" and the build menu shows the daily figure before purchase.

**Wear**, daily:

```
Wear_r += WearPerDay * (1 + WearUsageFactor * usageShare_r) - MaintenanceRepairPerDay * Coverage_r,Maintenance
Wear_r  = Clamp01(Wear_r)
```

Wear raises upkeep, and above `WearNuisanceStart` it feeds a small penalty into `QuietScore` for the room itself and, for elevators, slows `FloorsPerTick` by up to `WearSpeedLoss`. This is the "aging infrastructure" late-game pressure.

**Transport upkeep**, daily: `UpkeepBase + UpkeepPerFloor * floorsSpanned + UpkeepPerCar * cars`, times `(1 + WearUpkeepFactor * Wear)`.

**Structural upkeep**, daily, for the whole tower. This is the main anti-snowball sink:

```
StructuralUpkeep = StructuralBase * builtCells * (1 + (topFloor / StructuralHeightScale)^StructuralExponent)
```

With `StructuralExponent > 1`, each added floor costs more to carry than the last, across every cell already built.

**Charter fee**, daily: `CharterBase + CharterPerCell * builtCells`. A flat sink that exists from day one.

**Interest**: if balance is negative, `interest = -balance * DebtInterestPerDay`.

| Constant | Start |
|---|---|
| `VacantUpkeepShare` | 0.4 |
| `WearUpkeepFactor` | 2.0 |
| `WearPerDay` | 0.003 |
| `WearUsageFactor` | 1.0 |
| `MaintenanceRepairPerDay` | 0.009 |
| `WearNuisanceStart` | 0.4 |
| `WearSpeedLoss` | 0.3 |
| `StructuralBase` | tune against rent per cell |
| `StructuralHeightScale` | 60 floors |
| `StructuralExponent` | 1.6 |
| `CharterBase`, `CharterPerCell` | tune |
| `DebtInterestPerDay` | 0.002 |

Money values marked "tune" have no sensible start until the first rent table exists; milestone 1 sets them.

## 11. Goods flow (milestone 3, OD-09)

Per consuming room `r` and good `g`:

```
need_r,g       = GoodsDemand_r,g * activityShare_r                per day; activity is occupancy or visits
bufferCap_r,g  = BufferDays * GoodsDemand_r,g
Stock_r,g     -= min(Stock_r,g, need_r,g * dt)
StockFulfilment_r,g = Smoothstep(0, LowStockShare, Stock_r,g / bufferCap_r,g)
```

A room keeps working at full effect until its buffer drops below `LowStockShare`, then degrades smoothly to zero at empty. Sales and `GoodsScore` scale with fulfilment.

**Reorder**: when `Stock + onOrder < ReorderShare * bufferCap`, order `bufferCap - Stock - onOrder` from the nearest storage room holding `g` by freight route cost; if none holds enough, from an import entrance.

**Imports**: each freight entrance accepts `ThroughputPerTick` freight units. Orders beyond that queue at the entrance. Cost is `ImportPrice_g * (1 + PriceVariation_g * priceWave(day))`, a slow seeded wave, not a market.

**Movement**: freight batches use the freight graph and the same queue and car rules as section 2, with `UnitsPerFreightSlot`. Freight competes for freight elevator capacity. Nothing is delivered without a route.

**Production** (one-step recipes):

```
staffShare  = Clamp01(staffPresent / StaffRequired)
inputShare  = min over inputs of StockFulfilment
output/day  = Outputs * staffShare * inputShare * UtilityScore
```

**Spoilage**: goods with `SpoilDays > 0` lose `Stock / SpoilDays` per day in storage. A sink that punishes over-ordering.

**Waste**: every room produces `WasteOutput * activityShare` per day into its waste buffer. Sanitation coverage empties it. A buffer above `WasteNuisanceStart` of capacity emits odour nuisance rising smoothly to full strength at capacity.

| Constant | Start |
|---|---|
| `BufferDays` | 2 |
| `LowStockShare` | 0.25 |
| `ReorderShare` | 0.5 |
| `WasteNuisanceStart` | 0.5 |

## 12. Utilities (milestone 3, OD-15)

Per utility `u` (power, water, waste processing), tower-wide:

```
Supply_u     = sum of plant capacity * plantUtilisation
Demand_u     = sum of room demand * activityShare
Buffer_u    += (Supply_u - Demand_u) * dt,  clamped to 0 .. BufferCapacity_u
SupplyRatio_u = 1                                       if Buffer_u > 0
              = Clamp01(Supply_u / Demand_u)            if Buffer_u = 0
```

A room outside every mechanical room's floor band gets `SupplyRatio * OutOfBandShare`, and the band edge is blended with `Smoothstep` over `BandBlendFloors`, not cut off.

`SupplyRatio` enters `UtilityScore` (7.1), production output (11) and, for power, elevator speed: `FloorsPerTick * Lerp(PowerMinSpeedShare, 1, SupplyRatio_power)`. Elevators slow under a shortfall; they do not stop.

A shortfall therefore passes through three buffers before anyone leaves: the utility buffer, the satisfaction smoother, and the grievance grace period.

| Constant | Start |
|---|---|
| `OutOfBandShare` | 0.5 |
| `BandBlendFloors` | 3 |
| `PowerMinSpeedShare` | 0.4 |

## 13. Solvency

Daily, after settlement:

```
Solvent      -> Warning       when Balance < 0
Warning      -> Solvent       when Balance >= SolvencyRecoverBalance            (above zero: hysteresis)
Warning      -> Receivership  when Balance < -DebtLimit for InsolvencyGraceDays consecutive days
Receivership -> Solvent       when Balance >= SolvencyRecoverBalance and the recovery target is met
```

`DebtLimit = DebtLimitBase + DebtLimitPerCell * builtCells`, so a larger tower can carry more debt. What receivership does was decided with OD-11 on 25 December 2026 and is built: see section 52, which replaces the outline here.

| Constant | Start |
|---|---|
| `InsolvencyGraceDays` | 7 |
| `SolvencyRecoverBalance` | tune |
| `DebtLimitBase`, `DebtLimitPerCell` | tune |

## 14. Invariants the stress tests check

1. No NaN or infinity in any stored value.
2. Balance change over a day equals the sum of that day's ledger entries.
3. People are conserved: occupants equal people present in rooms plus people in batches.
4. Goods are conserved: stock change equals deliveries plus production minus consumption minus spoilage.
5. All scores stay in 0 to 1 and demand in -1 to 1.
6. From a healthy reference tower, removing one elevator bank does not cause more than `MaxCascadeVacancyShare` of rooms to vacate within `MoveOutGraceDays` days (no instant spiral).
7. A reference tower left untouched for 10,000 ticks does not grow its balance faster than linearly (no snowball), and does not go insolvent if it started profitable.
8. Restoring the removed elevator bank in test 6 returns average satisfaction to within a tolerance of its starting value (recoverable).

## 15. Milestone 1 as built (sprint 1)

What the code runs today, where it is narrower than or different from the sections above. The numbers are the starting set in `Assets/Data` (generated from `TestBlueprints.cs`). None of them is tuned.

**Scope.** Factors in use: Trip, Rent, Staff (workplaces and commercial), Customer (commercial). Service, Goods, Quiet and Utility scores are not computed. `Desirability` is the constant `DefaultDesirability` (0.5). Demand uses the section 8 loop with the outside pulls only. Income is rent; costs are room upkeep (reduced to `VacantUpkeepShare` when vacant), transport upkeep, structural upkeep, the charter fee and interest on a negative balance. There is no levy, wear, tier or solvency state yet. Money is whole integer units throughout.

**Satisfaction weights.** Trip 4, Rent 1, Staff 1, Customer 2, with `TripFailWeight = 2` (half the trips failing takes the trip factor to zero; the product is clamped at zero). With lower trip weight or a fail weight under 1, a room whose every trip fails could not fall below `MoveOutThreshold`, so bad transport could never cause a move-out. `SatTauDown = 1.5` days, `SatTauUp = 3` days, `MoveOutThreshold = 0.45`, `RecoverThreshold = 0.6`, `MoveOutGraceDays = 5`, `GrievanceRecoveryPerDay = 0.5`, `WarningShare = 0.3`.

**Move-out is two steps.** When grievance reaches the limit the room becomes `MovingOut`: no new trips start and people out of the room come home or leave by an entrance. It becomes `Vacant` when the last person is accounted for. Demolishing an occupied room does the same and removes the room when it empties. Removing a transport marks it `Closing`: it takes no new riders and is removed once its cars and queues are empty.

**Move-in is hourly and by chance (owner ruling, 15 December 2026: a room can take tenants as soon as it is built).** Section 7.4's daily accumulator is replaced. Every game hour, each vacant, reachable room with rent is let with chance `Clamp01(MoveInRatePerDay * max(0, Demand_X) * Lerp(MoveInDesirabilityFloor, 1, Desirability_r) / 24)`, drawn from the seeded generator, times `RelistRateFactor` if it was vacated in the last `RelistDays`. `MoveInRatePerDay = 6`. A new tower starts with demand `InitialDemand_R = 1`, `InitialDemand_W = 1`, `InitialDemand_C = 0.6` instead of zero; the daily demand step then pulls it toward the section 8 value. In the scripted four-floor tower the first tenants arrive within the first hour, people are walking the same morning, and about 23 of 25 rooms are let by the end of day one. `MoveInProgress` stays in the save format but is no longer used, and `MoveInJitter` is gone. `RelistDays = 5`, `RelistRateFactor = 0.3`, `NewTenantSatisfaction = 0.6`.

**Floor plate.** Laying floor costs `FloorBuildCost = 4,000` a cell. Plate has no upkeep line of its own: it counts as a built cell, so it pays structural upkeep and the charter fee per cell whether or not anything stands on it. Building on plate adds no further built cells.

**A room lays its own floor (owner request, 26 December 2026).** A room may be placed where floor is missing if an elevator stops on that level (a shaft that reaches the level, is not closing, and has a door there). The room then lays floor under itself and across the gap to the nearest run of floor that such an elevator stands on, to the left or the right, so the room is joined to the rest of the level. Floor already there is kept and not paid for again. Each new cell costs `FloorBuildCost`, added to the room's build cost, and must pass the support rule and the sky lobby gate like any other floor; if one cell fails, the whole placement is refused. With no elevator stopping on the level, a room still needs floor under every cell (`NoFloor`). A room placed on floor that already exists lays nothing, even if that floor is not joined to an elevator.

**First tuning pass (16 December 2026).** Measured on the scripted tower (per floor: four offices of 12, two apartments of 3, one shaft), 30 game days, tenants arriving on their own. Before the pass a 20-floor tower with one two-car shaft failed about 1,040 trips a day, kept every tenant, and earned 6.03M a day against 1.72M of costs. Changes:

- Walking: `WalkCellsPerTick` 8 to 2, so a walk lasts long enough to be seen. `ComfortTripTicks` 20 to 30 and `MaxTripTicks` 60 to 75 to allow for the longer walks.
- Standard elevator: `FloorsPerTick` 1 to 2, `StopTicks` 1 to 0.5, `CarCapacity` 16 to 20. At one floor a game minute a four-car shaft moved about 80 people an hour against a morning peak near 770.
- `TripFailWeight` 1 to 2, so failed trips cost tenants.
- Room upkeep up by half (office 18,000, apartment 9,000, food counter 15,000 a day).

After the pass, same tower: one shaft with two cars fails about 760 trips a day and loses tenants from the top floors (satisfaction 0.52 on floors 15 to 19); one shaft with four cars holds everyone at 0.61 on the top floors; two four-car shafts give 0.72 there. Ten floors run well on two cars (0.84). Costs are about 39 per cent of income at full occupancy (2.35M of 6.03M), up from 29. These are still starting values: the owner has not played them yet.

**Correction, same day (the elevator lesson).** The move-out figures above were measured before the trip factor was clamped at zero. With the clamp, satisfaction in the worst rooms settled near 0.37, just above the old `MoveOutThreshold` of 0.35, so an undersized elevator crowded its landings but no tenant ever warned or left. Fixed by `SatWeightTrip` 3 to 4, `MoveOutThreshold` 0.35 to 0.45 and `RecoverThreshold` 0.5 to 0.6. On the 20-floor scripted tower with one two-car shaft, seed 7: a landing overflows on day 1, the first tenant warns on day 9, the first moves out on day 20, and 29 of 120 have left by day 30, mostly from the upper half. With two four-car shafts nobody leaves. The test `AnUndersizedElevatorCrowdsThenWarnsThenEmptiesTheUpperFloors` holds this order.

**Changing a built transport (owner request, 15 December 2026).** `ExtendTransport` raises the top of an elevator or stairs over floors that have plate, up to `MaxFloorsSpanned` (standard elevator 30 since 19 December 2026, stairs 4), for `BuildCostPerFloor` a floor. `AddTransportCars` adds cars up to `MaxCars` (standard elevator 5) for `BuildCostPerCar` each; new cars start at the bottom floor. Neither closes the transport. Shortening a shaft and removing cars are not built.

**Visits.** A food or shop trip stays `VisitTicks = 30` at the destination, then returns. A destination admits at most `ThroughputPerTick` people per tick and holds at most `VisitorCapacity`.

**Routing.** Elevator ride cost adds `ExpectedStopsPerFloor = 0.25` stops per floor travelled, each costing the blueprint's `StopTicks`. `TransferPenalty = 3`, `RouteSwitchMargin = 0.15`. Waits used by routing are a snapshot of each queue's measured wait, refreshed every `RouteRefreshTicks = 15`; a cached route that used a wait is dropped when the snapshot changes, and a route is dropped when a floor it walks on or lands on is edited. A cached route therefore always equals a freshly computed one, which the save-and-continue hash test relies on.

**Wait estimate accuracy.** In the single-bank test the measured morning wait was 12.9 ticks against a section 2 estimate of 22. The test accepts the measurement within 50 percent of the estimate. The estimate is good enough for a build preview and too loose for anything else; tightening it is a tuning task.

**Batches.** Trips with the same origin, destination and purpose that start within `BatchMergeTicks = 5` merge, up to `MaxBatchSize = 40`. A queue past `QueueOverflowPeople = 60` raises an overflow event. `PatienceTicks` is per transport blueprint; `GiveUpFactor = 2.5`.

**Known from a 30-day run of the scripted 20-floor tower (before the hourly move-in change).** People are conserved and no value leaves its range. The single elevator bank is far too small: about 1,500 trips a work day time out in the queue. Daily income is about 59,400 against 17,000 of costs, so the tower is comfortably profitable with no effort. Invariant 7 (no snowball) is not tested yet. Both are for the M1 tuning pass.

## 16. Outside visitors (owner request, 16 December 2026)

People from outside the tower who come in to eat or shop and leave again. They belong to no room. Each hour the size of the day's pool is worked out from the tower as it stands:

```
people      = VisitorBasePerDay
            + residents * VisitorsPerResident[dayType]
            + workers   * VisitorsPerWorker[dayType]
variety     = 1 + VisitorVarietyBonus    * (kindsOfShopOpen - 1)
connections = 1 + VisitorConnectionBonus * (entrances - 1)
pool        = people * variety * connections        (0 with no open shop or no entrance)
arrivals per tick = pool * VisitorHourlyShare[hour] / TicksPerHour
```

`residents` and `workers` are the people of occupied residential and workplace rooms. A kind of shop counts when at least one room of that blueprint is occupied and reachable. Arrivals go through the fractional accumulator of section 1. Each arrival picks an entrance and a shop by the destination rule of section 1, is limited by the entrance's `ThroughputPerTick` and the shop's free `VisitorCapacity`, walks and rides like anyone else under the rules of section 3, stays `VisitTicks`, and walks out by the nearest entrance. When no shop has room, at most 4 arrivals are held over; the rest do not come. A visitor who finds the shop full or shut, or waits `GiveUpFactor * VisitorPatienceTicks` in a queue, turns back and is counted in `TurnedBackToday`, not as a tenant's failed trip. Visits by outsiders count toward a shop's `VisitsToday` exactly as tenants' visits do.

People conservation covers them: the visitors inside equal the visitors in batches plus the visitors in shops, checked by the same test as the cohorts.

| Constant | Start | Unit |
|---|---|---|
| `VisitorBasePerDay` | 12 | people a day |
| `VisitorsPerResidentWorkDay` / `RestDay` | 0.05 / 0.25 | visitors a day per resident |
| `VisitorsPerWorkerWorkDay` / `RestDay` | 0.06 / 0.01 | visitors a day per worker |
| `VisitorVarietyBonus` | 0.35 | per extra kind of shop |
| `VisitorConnectionBonus` | 0.25 | per extra entrance |
| `VisitorHourlyShare` | 11h 0.10, 12h 0.22, 13h 0.18, 14h 0.06, 17h 0.08, 18h 0.16, 19h 0.14, 20h 0.06 | share of the pool; sums to 1 |
| `VisitorPatienceTicks` | 40 | ticks |

None of these is tuned. The rest-day values already make family and friends outnumber office guests at weekends; the owner has said this is to be refined later (separate weekend and lunch curves, guests who go to a flat or an office instead of a shop). External connections are entrances only until transit exists.

## 17. Each tenant's own hours (owner request, 17 December 2026)

So that a tower's lights come on and go off at scattered times and not as one block.

```
ScheduleOffset = a fixed pick at move-in, evenly spread over -ScheduleScatterTicks .. +ScheduleScatterTicks
roomHour       = hour of (tick - ScheduleOffset)
```

A cohort's schedule curves (section 1) are read at `roomHour`, so one office starts and ends its day up to an hour earlier than the clock and another up to an hour later: opening and closing are spread over 2 hours around each rush. The same shift applies to homes and shops.

Lights (`TowerSim.IsLit`, colour shading only for now):

| Room | Lit when |
|---|---|
| Workplace | anyone is in it |
| Home | someone is in it and `roomHour` is outside `SleepStartHour`..`SleepEndHour` |
| Shop | it has a tenant and `roomHour` is within the blueprint's `OpenHour`..`CloseHour`, or it has customers |
| No tenant | never |

| Constant | Start | Unit |
|---|---|---|
| `ScheduleScatterTicks` | 60 | ticks (minutes) each way |
| `SleepStartHour`, `SleepEndHour` | 23, 6 | hour |
| Food counter `OpenHour`, `CloseHour` | 10, 22 | hour |

Opening hours only set the lights at this step. Since section 87 nobody sets out for a room that is closed. Spreading the rush over 2 hours also lowers the peak load on elevators a little; the elevator lesson test still passes.

## 18. Elevator schedules (OD-18; steps 1 to 3 of FeatureSpec_ElevatorScheduling)

A car is on **Automatic** (the default, free, section 2's dispatch unchanged) or **scheduled**. A scheduled car has a waiting floor (or "stay where it stopped") and two plans of 24 hours, one for work days and one for rest days, each hour holding a traffic mode and a dispatch type. Cars of one shaft in the same mode act as a group.

```
entryFloor(shaft) = 0 if the shaft stops at the ground floor, otherwise its end nearest the ground

Choosing a call (an empty car with no call):
  two-way, random: the nearest unclaimed call
  up-peak:   a call at the entry floor first (nearest), then other calls
  down-peak: a call heading for the entry floor first (farthest from it), then other calls
  "other calls" (side calls): at most one car of the group is on its way to one at a time,
  unless the people at the head of that queue have waited GiveUpFactor * patience / 2,
  in which case any car takes it ahead of everything else

Where a scheduled car with no call goes:
  up-peak: the entry floor
  random:  car k of n on random parks at bottom + span * (2k + 1) / (2n)
  two-way, down-peak: its waiting floor, or stays put
  It answers calls it meets on the way.

Dispatch type (how one car answers calls, set per car and hour; Automatic is selective collective):
  selective collective: stops for every call in its direction of travel (the behaviour before step 3)
  collective:   an empty car takes the call whose head has waited longest, however far; on the way it
                stops only for calls made no later than the one it serves (ServedCallTick)
  push-button:  an empty car takes the nearest call; loaded, it carries those riders to their floors and
                passes everyone else; on the way to its call it passes too
  Every type still answers every call: the overdue rule above and the queue timeout apply to all.

Up-peak departure from the entry floor:
  a car that arrived empty holds its doors until riders >= UpPeakLoadShare * CarCapacity
  or UpPeakDwellTicks have passed since it first boarded

Surcharge, its own ledger line, billed with the daily upkeep:
  surcharge = shaftUpkeep * min(ScheduledUpkeepShareMax, ScheduledCarUpkeepShare * carsOffAutomatic)
```

| Constant | Value | Unit |
|---|---|---|
| `ScheduledCarUpkeepShare` | 0.05 | of the shaft's daily upkeep per scheduled car |
| `ScheduledUpkeepShareMax` | 0.25 | of the shaft's daily upkeep |
| `UpPeakLoadShare` | 0.8 | |
| `UpPeakDwellTicks` | 4 | ticks |

Each shaft counts riders boarded per hour for today and yesterday in three groups: leaving the entry floor, going to it, and between other floors. This is shown to the player and drives nothing.

Measured on the large sample tower (35 floors, two shafts, about 2,400 people; person-ticks spent queueing for elevators on day 1): every car on up-peak from 06:00 to 10:59, random to 14:59 and down-peak to 21:59 gave 15,184 against 22,073 on Automatic in the morning, 7,427 against 9,609 at lunch and 28,266 against 31,751 in the evening. The wrong mode costs in proportion: down-peak all day gave 38,925 in the morning. In the Unity editor the same run gave 28,265 against 29,220 in the evening, so the evening gain is between 3 and 11 percent depending on the runtime; down-peak needs tuning before it earns its surcharge.

Down-peak tuning, 19 December 2026. The 28,266 against 31,751 above mixes two effects: the morning mode also changes who is still in the tower by evening. Scheduling only 15:00 to 21:59 as down-peak, with everything else on Automatic, gave 26,478 against 31,751 on .NET (17 percent less). Six changes were tried and none beat the present rule (farthest call first, one car spared for side calls): zoning cars by band of floors (36,074), nearest down call first (32,041), weighting calls by people waiting (29,024), parking idle cars at the top (27,304), a dwell at the first pick-up (36,775) and sparing more cars for side calls (worse in both rushes). In the Unity editor runtime the same isolated run is slightly worse than Automatic (29,961 against 29,220), so down-peak alone in the evening is not a reliable gain yet and the test for it is Explicit. The combined hand schedule (above) still beats Automatic in both runtimes.

## 19. Milestone 2, first slice: nuisance and desirability as built (S2-01 to S2-03)

Sections 4 and 5 as specified, with these decisions. Service and amenity scores (S2-05) and tenant tiers (S2-04) are not in yet, so the desirability target uses only height, access and quiet.

**Layers.** `TowerSim.GetLayer(FieldLayerId)` returns a `FieldLayer`: one float per column and floor, 0 to 1, with a `Valid` flag per cell. Ids: Noise, Odour, Vibration, Crowd (nuisance, valid everywhere), Desirability (valid only on cells under a room) and Satisfaction (valid only under occupied rented rooms). Layers are derived data, never saved. Nuisance is rebuilt whenever a room that emits or is bothered by nuisance is placed, removed or resized, and on first use after a load, so a loaded tower and one that never stopped hold identical values. The room-based layers (desirability, satisfaction) are repainted from the rooms' current values whenever `GetLayer` is called for them, so they are never an hour stale.

**Nuisance.** As section 4: `contrib = S * max(0, 1 - dist / R)^2`, `dist = columns from the emitter's nearest cell + FloorDistanceWeight_k * floors`, summed over emitters then `SoftCap`. A room's per-kind value is the mean over its cells. `NuisanceLoad` was the sensitivity-weighted mean over kinds (since section 41 the kinds stack), 0 if the room has no sensitivities. Rooms are bothered only by kinds they list in `Sensitivity` (index order noise, odour, vibration, crowd). Constants: `FloorDistanceWeight_Noise/Odour/Vibration/Crowd` = 3, 2, 4, 6.

**Desirability.** Hourly, `target = (wH*Height + wA*Access + wQ*Quiet) / (wH + wA + wQ)` with the room's `HeightWeight`, `AccessWeight`, `QuietWeight`. Height is `Smoothstep(0, HeightFullFloor = 80, floor)`, zero at or below ground. Access is `1 - Smoothstep(AccessGoodTicks = 5, AccessBadTicks = 40, cost)` where cost is the cheapest route to any entrance, 0 for a room with no access. Quiet is `1 - NuisanceLoad`. `Desirability` approaches the target with `DesirabilityTauDays = 3`. A room whose weights are all zero keeps its current value. Entrances have none. The existing uses (fair rent, move-in rate) read the same field as before.

**Satisfaction.** A room with a nonzero `NuisanceLoad` gets a Quiet factor, value `1 - NuisanceLoad`, weight `SatWeightQuiet * NuisanceLoad` (`SatWeightQuiet = 3`), shown in the inspector breakdown. Scaling the weight by the load means a quiet room is scored exactly as in milestone 1 and the factor fades in without a step. A first version with a fixed weight diluted the trip factor in every apartment, even quiet ones, and the undersized-elevator test stopped producing move-outs in the Unity runtime (CI) while still passing headless.

**Sample numbers.** Food counter: noise 0.8 radius 8, odour 0.5 radius 5. Apartment sensitivities noise 1, odour/vibration/crowd 0.5; office noise 0.5, vibration 0.3. Apartments weight quiet 2, height 1, access 1; offices access 2, quiet 1, height 0.5; food counters access 2, quiet 0.5. All untuned. Not yet measured on the sample towers: how far desirability moves rent and move-in there.

**Access is distance, not traffic (22 December 2026).** The access score now prices the route from the room to the nearest entrance with every elevator wait taken as zero: walking, riding and changing only. It answers "how far is this room from the lobby" and changes only when the tower is rebuilt. Queues still reach the tenant, through the trip factor of satisfaction (section 6), so congestion is counted once instead of twice. The reason for the change was cost: with live waits every room needed a fresh route search every hour, which was a third of the simulation time in the benchmark tower (Sprint2, S2-12). `AccessGoodTicks` and `AccessBadTicks` are unchanged at 5 and 40. Effect on the sample towers after 30 days: the small tower is unchanged within a room; the large tower's mean desirability goes from 0.55 to 0.65.

**A facility never lowers a room (22 December 2026; the owner agreed the rule the same day).** The service and amenity scores join the weighted mean only where they raise it: `target = max(own, own+service, own+amenity, own+service+amenity)`, each a weighted mean over the terms named, where `own` is height, access and quiet (`DesirabilitySystem.Blend`). Before this, both always joined once the first facility of the kind existed, and on the small test tower a garden, security post and clinic took the tiers from 15/25/6 to 23/23/0, because the new scores (amenity 0.27, service 0.86) sat below what many rooms already scored. With the rule the same tower measures 4/36/6 and mean desirability 0.80 against 0.77 bare, held for 180 days. What it gives up: poor cover from a facility that exists no longer counts against a room; a room is simply not helped. Alternatives not taken: an additive bonus on top of the mean, or scoring an absent kind as a neutral 0.5. The change is one commit and reverts cleanly.

**When rooms are stepped (22 December 2026).** Each room is still stepped once an hour with an hour's `dt`, but on the tick of the hour equal to `roomId mod 60`, so the route lookups behind the access score do not all land on one tick. Service and amenity scores are worked out for the whole tower at minute 0 and are saved with the room, so a tower loaded mid-hour steps its remaining rooms with the same scores.

## 20. A taller tower (OD-18; step 4 of FeatureSpec_ElevatorScheduling)

The plot is 96 columns by floors -10 to 130 (a save made when the top was 40 gains room above when it loads). A standard elevator spans 30 floors.

```
Height gate, on laying floor plate on floor f (PlaceFloor, and the plate under a new or extended shaft):
  if SkyLobbyEveryFloors = 0 or f <= SkyLobbyEveryFloors: allowed (basements and the first block are free)
  needed = SkyLobbyEveryFloors * floor((f - 1) / SkyLobbyEveryFloors)
  refused with NeedsSkyLobby unless a sky lobby room stands on floor `needed`
  (a lobby on 15 opens 16 to 30, one on 30 opens 31 to 45, and so on)

Sky lobby: a Structure room, 16 wide (8 to 96), placeable only on floors that are multiples of
  SkyLobbyEveryFloors above the ground. No tenant and no rent (BaseRent 0). Build cost 4,000,000,
  fixed upkeep 60,000 a day, which is the price of every further block.
  It cannot be demolished while any floor plate stands in the 15 floors above it.

Served floors: an elevator can skip floors it passes. A skipped floor has no door, no queue and no
  route through the shaft; the ends and the entry floor always stop. People waiting there re-plan;
  riders already bound for it still land on it.
```

| Constant | Value | Unit |
|---|---|---|
| `SkyLobbyEveryFloors` | 15 | floors |

Not yet built from the spec's step 4: the line across the plot showing where the buildable block ends, and a performance pass at 130 floors (routing and region work are per floor and cached per floor; the first measurement belongs on the development PC).


## 20. Milestone 2: tenant tiers as built (S2-04)

Section 7.5 as written, with the shipped starting numbers. `RoomDef.MaxTenantTier` says how far a room can climb (apartments and offices 3, food counters 1: shop tiers wait for spending and demand). The tier and its progress are saved per room (save format 7); an older save reads every room as tier 1.

- Daily, for an occupied room under its maximum: desirability above `TierUp[tier]` with satisfaction above `RecoverThreshold` adds a day of progress; desirability below `TierDown[tier]` (tier 2 and up) takes one off; anything else moves progress one day toward zero. At plus or minus `TierDwellDays` (10 since the first tuning pass) the tier changes and progress resets. A `RoomTierChanged` event is raised.
- A new tenant starts at tier 1. A room that is moving out is not stepped.
- Rent: `BaseRent * TierRentMult[tier] * slider` is both what is charged and, with the same multiplier, what is fair, so a higher tier raises income without by itself upsetting the tenant.
- Expectation: the trip factor's weight is multiplied by `TierExpectationMult[tier]` (1, 1.3, 1.7), so a higher tier minds a bad commute more. Service and goods factors will take the same multiplier when they exist.
- `TierSpendMult` is stored but unused until shop sales and demand (S2-06).

**First measurement (untuned).** After 30 days from the sample towers' fresh lets: small tower, 0 / 28 / 15 rooms at tier 1 / 2 / 3, mean desirability 0.75; large tower 297 / 54 / 5, mean 0.55. The small tower is close to the lobby and quiet, so almost everything climbs and its rent roughly doubles within a month. That is probably too fast; dwell, the climb thresholds or the rent multipliers need tuning with the owner's playtest, along with the height and access weights.

**First tuning pass (22 December 2026).** Climb thresholds 0.6 / 0.8 became 0.7 / 0.85, fall thresholds 0.45 / 0.65 became 0.55 / 0.7, the dwell went from 7 to 10 days and the rent multipliers from 1.6 / 2.4 to 1.4 / 2.0. Measured after 30 days with no services or amenities built, and with access as distance (section 19): small tower 15 / 25 / 6 rooms at tier 1 / 2 / 3 (before the pass: 3 / 28 / 15), large tower 289 / 67 / 6 (before: 300 / 57 / 5; the large tower's upper floors gained from the access change what the higher thresholds took away). The intent is that a bare tower sits mostly at tier 1 and 2, and tier 3 needs gardens and services; that second half has not been measured yet.

**Second tuning pass (24 December 2026).** A measured run showed layout did not cost anything: a home at tier 2 with a food counter built on each side fell from desirability 0.75 to 0.60 and stayed at tier 2 for good, because the fall threshold was 0.55. The fall thresholds became 0.62 (from tier 2) and 0.78 (from tier 3). That home now loses its tier 15 days after the counters arrive and regains it once they go (`InvariantTests.ABadNeighbourCostsDesirabilityThenATierAndTheFixBringsBothBack`); one counter on one side (0.66) still costs nothing. The sample towers are unchanged to the room: small 15 / 25 / 6 and large 288 / 67 / 7 at day 60. Noise alone cannot empty a room: quiet is 3 of 8 weight in a home's satisfaction, so the worst case is 0.625, above the move-out line of 0.45. Whether it should is the owner's call.

**Turnover by tier (owner's ruling, 22 December 2026).** "Dissatisfaction would allow a higher tier tenant to leave and abandon their room. This would require the player to remediate satisfaction issues to allow a new tenant to move in and occupy an old space. It will be possible for higher tier rooms to be moved into."

- *Leaving.* Unchanged: a tenant of any tier leaves when grievance outlasts the grace period (section 6), and a higher tier expects more of the trip (`TierExpectationMult`), so it leaves sooner.
- *An abandoned room.* A vacant room whose last tenant left unhappy (not evicted) is abandoned. Its chance of letting is multiplied by `Smoothstep(MoveOutThreshold, RecoverThreshold, prospect)`, where `prospect` is the satisfaction a new tier 1 tenant could expect there today, from what can be judged with nobody living there: the trip to the nearest entrance as routed now, queue waits included, scored as the trip factor; the rent factor; and the quiet factor. Same weights as section 6. Staff and customers cannot be judged in an empty room and are left out. So at or below 0.45 nobody takes the room, however long it stands and whatever demand is, and it lets normally again from 0.6. A room that has never been let, or whose tenant was evicted, is not affected. The existing re-listing delay (`RelistDays`, `RelistRateFactor`) still applies on top. The inspector says which state the room is in and the number it has to reach.
- *Moving in at a tier.* The tenant who takes a room comes in at the highest tier the room can attract: the same thresholds a sitting tenant rises on (`TierUp_1 = 0.7`, `TierUp_2 = 0.85` on desirability), without the dwell. Of the prospects for a tier only a share are of that tier, and the rest are of the tier below; the tenant can still rise or fall afterwards as before.
- *Demand by tier.* That share follows demand for the tier, worked out per category (homes, offices, shops each on their own) from the rooms as they stand, so nothing new is saved:

```
MarketShare_2 = TierEntryShare_2 = 0.5                  share of the market's tenants who are tier 2 or better
MarketShare_3 = TierEntryShare_2 * TierEntryShare_3 = 0.2   (TierEntryShare_3 = 0.4)
HeldShare_t   = tenants in the tower of tier t or better / all tenants in the category
Unmet_t       = clamp((MarketShare_t - HeldShare_t) / MarketShare_t, -1, 1)
EntryShare_t  = clamp01(TierEntryShare_t * (1 + TierDemandGain * Unmet_t)),  TierDemandGain = 0.5
```

  A tower with no tier 2 tenants has `Unmet = 1`, so three quarters of the prospects for a good enough room are tier 2 (0.5 * 1.5). As tier 2 tenants move in the share falls through 0.5, where the tower matches the market, to 0.25 once it holds twice the market's share. It thins out and never stops dead. The overall chance that anyone moves in is still the category demand of section 22; this decides only who comes. The three numbers are mine and untuned.
- Not changed by this: the sample towers start full at tier 1 and lose no tenants, so their measured tiers and income are the same as before.

## 21. Milestone 2: service coverage as built (S2-05)

Section 6 as written. Three facility rooms exist: security post, clinic and maintenance bay (category Structure: no tenant, no rent, fixed upkeep). `RoomDef.ProvidesService`, `Service`, `ReachTicks` and `ServiceCapacity` describe a facility; `ServiceNeed[kind]` (units per day) and `ServiceWeight` describe a room that uses them. Recomputed hourly with desirability; derived, never saved.

- Reach is `1 - Smoothstep(ReachSoftStart * ReachTicks, ReachTicks, routeCost(facility, room))` using the real route cost, so an elevator wait counts. `ReachSoftStart = 0.6`.
- Each needing room goes to the facility with the highest reach (ties to the lowest room ID). A facility's load is the sum of the needs assigned to it; `Coverage = reach * min(1, Capacity / load)`. Two clinics that both fully reach a room do not share the load in this draft; the first takes it all and serves everyone proportionally worse. That is the known limit named in section 6.
- `ServiceScore` is the need-weighted mean coverage over the kinds that count for the room, and enters desirability with `ServiceWeight`.
- **Introduction rule (not in section 6):** a service kind with no facility anywhere in the tower is not counted against any room, so old towers are unchanged and a player is not marked down for something they cannot yet have. Once one clinic exists, every room that needs medical care is scored on its coverage, and rooms out of reach score zero for it. The inspector must show this; it does not yet.
- Satisfaction does not yet have a service factor (section 7.1's `ServiceScore`); services affect tenants only through desirability, and so tier and rent, for now.

| Kind | Reach (ticks) | Capacity (units/day) | Build | Upkeep/day |
|---|---|---|---|---|
| Security post | 70 | 30 | 1,500,000 | 20,000 |
| Clinic | 90 | 24 | 3,000,000 | 40,000 |
| Maintenance bay | 70 | 40 | 1,200,000 | 15,000 |

Needs: apartment security 1, medical 1, maintenance 0.5 (weight 1.5); office security 1, maintenance 1 (weight 1); food counter security 0.5, maintenance 1 (weight 0.5). All untuned. The facilities have no art yet and draw as plain shells.

## 22. Milestone 2: R/C/W demand as built (S2-06, OD-13 option A)

Section 8 as written, run daily, with these differences from the text.

- **No levy term.** There is no commerce levy yet, so `aC4 * LevyPressure` is zero.
- **Spending** is people living or working in the tower: `OccupantCount * SpendingPerOccupantPerDay (500) * TierSpendMult[tier]` over occupied homes and workplaces. Visitors are not in it: they arrive from the visitor pool (section 16) and are not drawn by demand.
- **Shop capacity** is `ExpectedVisitsPerDay * SpendPerVisit` of each occupied shop (48,000 for a food counter), the same visits the customer score expects.
- **Rent pressure** reads the category's own slider (residential, commercial, workplace) with `Smoothstep(1.0, RentToleranceMax, slider)`.
- **Coefficients:** `aR1,aR2,aR3 = 1.2, 0.8, 1.0`; `aW1,aW2,aW3 = 1.2, 0.8, 1.0`; `aC1,aC2,aC3 = 1.5, 0.6, 0.8`.
- `DemandState.Terms[category]` keeps `Balance`, `Satisfaction`, `RentPressure`, `OutsidePull` and `Raw` (their sum) from the last daily run, for the player to read and for tests. It is derived and not saved. Nothing in the HUD shows it yet.

The first measurement on the sample towers shows nothing, because they start fully let: the large one sits at residential 0.8, commercial 0.7, workplace -0.5 after 60 days, the small one at 0.85, 0.65 and -0.14. Workplace demand is negative in both because the outside catchment already fills more jobs than exist, so the next office will not fill itself until jobs outgrow labour; that is by design in the formula, and whether it feels right is for a playtest.

## 23. Milestone 2: amenities and leisure trips as built (S2-07)

**Amenity rooms.** A room with `AmenityValue > 0` is an amenity. The first is the garden (Structure category: no tenant, no rent, fixed upkeep 12,000 a day, build 2,000,000, 6 cells wide, room for 20 visitors). A room's amenity score is `SoftCap(sum over amenities of AmenityValue * max(0, 1 - routeCost(amenity, room) / AmenityRadius))`, using the real route cost, so an amenity behind a slow elevator counts for less. It enters desirability with the room's `AmenityWeight` (apartments 1, offices 0.3, shops 0). Like services, it is counted only once the tower has an amenity room (section 21's introduction rule).

**Leisure trips.** New trip purpose `ToLeisure`. A cohort's schedule may carry `ToLeisure` curves; each emitted trip goes to the best reachable visit room whose `VisitPurpose` is `ToLeisure`, by the same destination rule as food (section 1), and returns after `VisitTicks`. With no such room nothing is emitted and nothing fails. Shipped curves: residents 0.04 an hour at 18:00 and 19:00 on work days, and on rest days 0.08 at 10:00 and 11:00, 0.1 at 14:00 and 15:00, 0.08 at 16:00; office workers 0.05 at 13:00 and 14:00 on work days.

**Visit rooms without a tenant.** `RoomState.TakesVisitors` is true for an occupied room with visitor capacity, or for a Structure room with visitor capacity (an amenity is always open). Outside visitors (section 16) are sent to shops only: a room whose `VisitPurpose` is `ToLeisure` is skipped for them, so the garden serves the people who live and work in the tower.

Not in this slice: more amenity types, amenity upkeep scaling with use, spending in amenities. Numbers are untuned.

## 24. Milestone 2: room wear as built (S2-08)

Section 10's wear, for rooms. Each room has `Wear` from 0 (as built) to 1 (worn out), saved (save format 8; an older save reads as unworn). Daily, before upkeep is charged:

```
Wear += WearPerDay * (1 + WearUsageFactor * occupied) - MaintenanceRepairPerDay * MaintenanceCoverage
Wear  = Clamp01(Wear)
upkeep_r = BaseUpkeep * usage_r * (1 + WearUpkeepFactor * Wear_r)
```

`occupied` is 1 for an occupied room, 0 otherwise (a vacant room still ages). Maintenance coverage is the room's coverage of the maintenance service (section 21), recomputed at settlement so a loaded tower and one that never stopped agree. With no maintenance bay in reach nothing repairs. Above `WearNuisanceStart` the room's quiet score loses up to `WearQuietPenalty`: `Quiet = 1 - NuisanceLoad - WearQuietPenalty * Smoothstep(WearNuisanceStart, 1, Wear)`. Entrances do not wear. Constants since the first tuning pass (22 December 2026): `WearPerDay 0.003`, `WearUsageFactor 1`, `MaintenanceRepairPerDay 0.009`, `WearUpkeepFactor 2`, `WearNuisanceStart 0.4`, `WearQuietPenalty 0.5` (before: 0.002, 1, 0.006, 1, 0.6, 0.3).

Not built: elevator wear (it would touch the elevator code the scheduling work is changing), a visible wear overlay, and a repair action.

**First measurement (small sample tower, no maintenance bay).** Mean wear 0.12, 0.23, 0.35, 0.47 and 0.59 at days 30, 60, 90, 120 and 150; the daily balance gain moves from about 3.1 million at day 60 to 2.9 million at day 150, a drop of about 7 percent. The tower stays strongly profitable, so wear alone does not yet supply the anti-snowball pressure the design asks for; the structural and charter sinks and the scale of rents need the same tuning pass.

**After the first tuning pass (small sample tower, no maintenance bay, new tier numbers too).** Mean wear 0.18, 0.36, 0.54, 0.72 and 1.0 at days 30, 60, 90, 120 and 180. The daily balance gain goes 1.96 million at day 30, 1.73 at day 60, 1.51 at day 90, 1.28 at day 120 and 0.82 at day 180, and mean desirability slides from 0.77 to 0.58, which starts to pull tenants down a tier (24 / 16 / 6 at day 180 against 15 / 25 / 6 at day 30). So an unmaintained tower loses about 60 percent of its daily gain over half a year, gradually, and stays in profit. A maintenance bay at full coverage repairs 0.009 a day against 0.006 of wear on an occupied room, so it holds a covered room at zero. Not measured: a tower with a bay, and whether the bay's 15,000 a day upkeep is the right price for that.

## 25. Research unlocks: destination control and the express elevator (OD-18; step 5)

Since 25 December 2026 both are granted by the research tree (section 53); the debug menu below still grants them at once. As first written: both are held for the research milestones (M4), which do not exist yet. `TowerState.Unlocked` lists the unlocks granted; the `Unlock` command adds one, and **Game > Debug > Unlock Research Items** issues it for both while the World scene plays. Until then `PlaceTransport` of the express elevator and `SetCarDispatch` to destination control are refused with `Locked` ("held for a research milestone").

```
Destination control (dispatch type 3), choosing who boards a car at a landing:
  anchor = the destination floor of the first rider already in the car, or of the oldest waiting group if it is empty
  the next group to board is the waiting group whose floor is nearest the anchor
  unless the people at the head of the queue are overdue (GiveUpFactor * patience / 2), who go first
  Calls are still answered as selective collective; only who boards changes.

Express elevator (transport.elevator_express): spans up to 100 floors, 4 cars of 50, 4 floors a tick,
  0.75 ticks a stop. Stops only at its ends, its entry floor, every StopEvery = 30th floor and floor 100;
  the player cannot change them. Build 6,000,000 + 900,000 a floor + 3,000,000 a car; upkeep 60,000 +
  6,000 a floor + 30,000 a car: about three times a standard shaft.
```

Not built: the kiosk drawn beside a queue, and a destination car taking riders assigned before they board (the group is chosen as the doors open). Both wait for the research screens.

## 26. Escalators as built (S2-11, first part; 23 December 2026)

An escalator is a transport of kind `Stairs` with its own numbers, so every stairs rule applies to it unchanged: one flight per piece, pieces chain end to end, no cars, no queue beyond its flow, and its flights count toward `MaxStairFlights` (three) like any others. What differs is the blueprint row `transport.escalator`:

| | Stairs | Escalator |
|---|---|---|
| Width (cells) | 1 | 2 |
| `FlowPerTick` (people) | 6 | 12 |
| `TicksPerFloor` | 2 | 1 |
| `ComfortFloors` | 2 | 4 |
| Build, per flight | 400,000 | 1,600,000 |
| Upkeep a day, per flight | 2,500 | 10,000 |

By section 2 a single flight costs 2 x (1 + (1/2)^2) = 2.5 ticks by stairs and 1 x (1 + (1/4)^2) = 1.06 by escalator, and three flights 19.5 against 4.7, so people take the escalator where both stand side by side. The upkeep is fixed whether or not anyone rides. The numbers are a first guess and untuned. Not built: an escalator exempt from the three-flight limit, a direction that reverses with the rush, and power use (milestone 3).

## 27. The opening: build cost against rent (owner's playtest, 24 December 2026)

The owner's note: "The tower seems to become not fun around day 3 - 10 due lack of funds to continue building income." Measured with a scripted player who spends everything (a thirty-cell floor plan, a home or an office by demand, a new floor when one fills; seed 7):

| | Rooms on day 1 | Day 3 | Day 10 | Day 20 | Net income on day 10 |
|---|---|---|---|---|---|
| Before | 27 | 29 | 34 | 44 | 1.0M a day |
| After | 52 | 58 | 80 | 111 (the plan's limit) | 2.3M a day |

The cause was payback, not the starting sum. A room's rent less upkeep repaid its build cost in about 50 days at tier 1 (office 2,000,000 against 42,000 a day; home 1,200,000 against 21,000; food counter 1,500,000 against 30,000), so once the first day's money was spent, rent bought one room every day and a half.

What changed: the three rented rooms cost 800,000 (office), 500,000 (home) and 600,000 (food counter), which pays back in 19, 24 and 20 days. `StartingBalance` went from 60,000,000 to 50,000,000 so the first day does not double as well. Rent, upkeep, and the cost of transport, lobbies and service rooms are unchanged, so a finished tower earns what it did; the elevator, sky lobby and services are now the larger share of what a growing tower spends on. `InvariantTests.RentPaysARoomBackInTenToThirtyDays` and `ANewTowerKeepsGrowingFromDayThreeToDayTen` hold the line.

Seen in the same runs and not changed here: office demand falls to zero or below by day 3 or 4 and stays there for weeks, so the player builds homes. That belongs with the outside economy and office services, which the owner raised in the same note.


## 28. The labour market as built (outside economy spec, step 1; 24 December 2026)

Section 8's `jobBalance` is replaced by two balances from a daily labour market, `DemandState.Labour` (derived, not saved, so the save format does not change). Spec: `Docs/03_Workflows/Specs/FeatureSpec_OutsideEconomyAndOfficeServices.md` section 4.1. The jobs are still the occupied rooms' `JobSlots`; hiring by profit comes in step 2.

```
OutsideSupply  = sum over entrances of OutsideWorkerPool
OutsideJobs    = sum over entrances of OutsideJobPool
Capacity       = sum over entrances of ThroughputPerTick * TicksPerHour * CommutePeakHours      people a day, each way
Inbound        = min(OutsideSupply, Capacity)
FilledByResidents = min(ResidentWorkers, Jobs)
FilledByOutside   = min(Jobs - FilledByResidents, Inbound)
Vacant            = Jobs - FilledByResidents - FilledByOutside
Surplus           = ResidentWorkers - FilledByResidents
WorkOutside       = min(Surplus, min(OutsideJobs, Capacity))
Unemployed        = Surplus - WorkOutside
SpareLabour       = Unemployed + (Inbound - FilledByOutside)
OpenJobs          = (Jobs - FilledByResidents) + (min(OutsideJobs, Capacity) - WorkOutside)

WorkerBalance = (SpareLabour - Vacant) / max(Jobs + SpareLabour, 1)        feeds workplace demand: rawW gets +aW1 * WorkerBalance
JobsBalance   = (OpenJobs - Unemployed) / max(OpenJobs + Unemployed, 1)    feeds residential demand: rawR gets +aR1 * JobsBalance
```

Residents with no job anywhere spend `UnemployedSpendShare` of the usual: residential spending is multiplied by `1 - (1 - UnemployedSpendShare) * Unemployed / ResidentWorkers`. The lobby's old `CatchmentWorkers` (60, and a 0.6 weight, 36 people in all) becomes `OutsideWorkerPool`; `OutsideLabourWeight` and `CommuterShare` are gone.

| Constant | Start |
|---|---|
| `OutsideWorkerPool` (lobby) | 1,500 |
| `OutsideJobPool` (lobby) | 600 |
| `CommutePeakHours` | 3 (a lobby carries 3,600 a day each way) |
| `UnemployedSpendShare` | 0.4 |

All four are untuned. What was done and not done: the people who come in to work in offices and the residents who go out to work already walked through the entrance before this change (office workers are a separate cohort that arrives from outside; residents leave in the morning), so trips are unchanged; the labour market decides demand and spending only. Residents walking to jobs inside the tower, and trips that follow `FilledByResidents`, `FilledByOutside` and `WorkOutside`, are not built.

**Measured (the same cases as the step 0 table in the spec, section 10a).** One lobby, an elevator, all let, 10 days. Workplace demand's raw term is positive for every case up to 24 offices (it is 1.5 at 24 offices; it was at or below zero at 10 to 20 offices); it falls as jobs approach the pool. Residential demand's balance sits at its maximum (+1.2) in every case, because open outside jobs (600) outnumber the jobless until about 330 apartments. On the sample towers workplace demand at day 3, 5 and 10 is 0.91, 0.90 and 0.91 (small tower) and 0.43, 0.35 and 0.31 (large tower); before it was 0.01, -0.12 and -0.15, and -0.15, -0.35 and -0.44. The large tower sits close to the 1,500 limit (its balance is +0.04), so the next lobby's pool, not a constant, is what lets it grow.

## 29. Tenant businesses and the levy as built (outside economy spec, step 2; 24 December 2026)

Spec: `Docs/03_Workflows/Specs/FeatureSpec_OutsideEconomyAndOfficeServices.md` section 4.2. The owner ruled on 24 December 2026 that tenants keep their profit and the tower earns rent plus a levy (OD-12 B). Run daily by `BusinessSystem`, after occupancy and before demand and the ledger. The results are derived (`RoomState.Business`); the one saved number is `RoomState.Unhired` (save format 12; an older save reads every business as fully hired and every levy at the default rate).

**An office** (a room with `RevenuePerStaff` above zero), at tier `t` with `tierMult = TierRentMult[t]`:

```
fill       = (FilledByResidents + FilledByOutside) / Jobs            tower-wide, from section 28; Jobs counts hired jobs
Headcount  = JobSlots * (1 - Unhired)
Staffed    = Headcount * fill
Revenue    = Staffed * RevenuePerStaff * tierMult
Wages      = Staffed * WagePerStaff * tierMult
Supplies   = Staffed * SuppliesPerStaff * tierMult
Rent       = BaseRent * tierMult * RentSlider_workplace              what the tenant pays under section 9
Levy       = Revenue * LevyRate[room.LevyKind]
Profit     = Revenue - Wages - Supplies - Rent - Levy
Margin     = Profit / Revenue                                         -1 when nothing was earned
FullMargin = the same with Headcount = JobSlots and today's fill, that is
             (JobSlots*fill*tierMult*(RevenuePerStaff*(1-LevyRate) - WagePerStaff - SuppliesPerStaff) - Rent) / (JobSlots*fill*tierMult*RevenuePerStaff)
```

Hiring reads `FullMargin`, not the margin it actually made, so a business that has shrunk is not trapped by a rent it can no longer carry (fixed rent over fewer staff would otherwise make every smaller size worse):

```
hire   = HireStepPerDay * Smoothstep(MarginHireLow, MarginHireHigh, FullMargin)
fire   = FireStepPerDay * (1 - Smoothstep(MarginFireLow, MarginFireHigh, FullMargin))
Unhired = Clamp(Unhired - hire + fire, 0, 1 - MinHeadcountShare)
```

Between `MarginFireHigh` (2 percent) and `MarginHireLow` (5 percent) nothing changes: the hysteresis band. Jobs in section 28 are the hired jobs, so hiring and letting go move labour demand and, through it, homes. Workplace demand gains `Profit = aW4 * (mean FullMargin of offices - MarginNeutral)` (`DemandTerms.Profit`). Headcount moves the jobs only: the people who walk to the office are still its `OccupantCapacity`.

**A shop** (a commercial room with `SpendPerVisit` above zero): `Revenue` (its sales) = `VisitsYesterday * SpendPerVisit`, and `Levy = Revenue * LevyRate[room.LevyKind]`. A shop has no margin model yet.

**The levy.** Four rates, one per `LevyKind`: sales (shops), goods, services (offices), subscriptions. The player sets each between 0 and `LevyRateMax` with the `SetLevyRate` command; a new tower starts every rate at `LevyDefaultRate`. The sum of every occupied room's `Levy` is posted daily as `LedgerCategory.BusinessLevy`. Goods and subscriptions have no earner yet; their sliders appear when a room uses them.

What a high rate costs, so that it is a choice and not a free tap:

- Services: the levy comes out of the office's profit, so `FullMargin` falls by the rate. At the shipped numbers an office has 14 percent, hires at full speed above 15 percent, stops at 5 percent and lets staff go below 2 percent, which is at about a 17 percent rate; and the mean margin lowers workplace demand through `Profit`.
- Sales: commercial demand loses `aC4 * Smoothstep(LevyFree, LevyMax, SalesRate)` (the `LevyPressure` of section 8): nothing up to 5 percent, all of `aC4` at 25 percent.

| Constant | Start |
|---|---|
| `RevenuePerStaff`, `WagePerStaff`, `SuppliesPerStaff` (office, per staffed job a day at tier 1) | 13,000, 4,000, 1,500 |
| `MinHeadcountShare` | 0.5 |
| `HireStepPerDay`, `FireStepPerDay` | 0.1, 0.05 of job slots |
| `MarginHireLow`, `MarginHireHigh` | 0.05, 0.15 |
| `MarginFireHigh`, `MarginFireLow` | 0.02, -0.10 |
| `MarginNeutral`, `aW4` | 0.08, 0.8 |
| `LevyDefaultRate`, `LevyRateMax` | 0.05, 0.30 |
| `LevyFree`, `LevyMax`, `aC4` | 0.05, 0.25, 1.0 |

All untuned. An office at full staff and fair rent earns 156,000, pays 48,000 wages, 18,000 supplies, 60,000 rent and 7,800 levy, and keeps 22,200 (14.2 percent). A rent slider at 1.6 (rent 96,000) gives a full-staff margin of about -9 percent and the office sheds 5 percent of its jobs a day down to half; at a fair rent again it rehires over about 5 days.

**Measured on the sample towers (60 days).** Every office stays fully hired at the default rates; the mean margin is 14 percent. The levy brings 180,000 a day on the small tower (22 offices, rising to 277,000 once the shops fill) and 1.2 to 1.4 million on the large one, about 12 to 14 percent more daily income than before it. Workplace demand: small 0.95, 0.92, 0.91 at days 1, 3 and 5; large 0.71, 0.47, 0.39. Not built: services and supplies from other businesses (step 3), the cycle (step 4), a levy on goods or subscriptions, and eviction or move-out of a business for losses.

## 30. Linked sectors as built (outside economy spec, step 3; 24 December 2026)

Spec: `Docs/03_Workflows/Specs/FeatureSpec_OutsideEconomyAndOfficeServices.md` section 4.3a. The owner chose construction, civil engineering and software and systems as the first linked set. Run inside `BusinessSystem` (section 29), so everything here is derived and **nothing new is saved** (no format change).

A sector room is an office (section 29) with a `Sector`. A room may also name an `InputSector` it buys from. The chain is construction buys from civil engineering, civil engineering buys from software and systems, software buys from outside only.

**Supply.** For each buyer `b` with staff `Staffed_b`, its supplier is the room `s` of sector `InputSector_b` with `SupplyPerStaff > 0` that maximises `Reach(s, b)`:

```
Reach(s, b) = 1 - Smoothstep(ReachSoftStart * InputReachTicks, InputReachTicks, routeCost(s, b))     0 if either room has no access
Load_s      = sum of Staffed_b over buyers that chose s
Served_s    = min(1, Staffed_s * SupplyPerStaff_s / Load_s)
InsideShare_b = Reach(s, b) * Served_s                                                                0 with no supplier
InputPerStaff = (InsideShare * InputInsidePerStaff + (1 - InsideShare) * InputOutsidePerStaff) * tierMult
InputCost     = Staffed_b * InputPerStaff        added to Supplies
```

The input is always bought: a business with no supplier in the tower, or one too far or too busy, buys outside at the higher price. Nothing stops or steps; the margin moves and hiring (section 29) follows it a few days later. Removing software raises engineering's input cost at once, engineering's margin then falls, it hires fewer, its capacity falls, and construction's inside share falls with it.

**Cluster.** `Linked_i = sum over j of Staffed_j * Reach(j, i)` for the rooms `j` whose sector is the input sector of `i` or that buy from `i`'s sector. `Cluster_i = ClusterBonus * Smoothstep(0, ClusterFullStaff, Linked_i)`, and revenue is multiplied by `1 + Cluster_i`. Full margin (the one hiring reads) includes input cost at the current inside share and the cluster.

| Constant | Start |
|---|---|
| `InputReachTicks` | 220 |
| `ClusterBonus`, `ClusterFullStaff` | 0.10, 24 staff |
| Construction: revenue / wage / supplies per staff; input inside / outside | 14,000 / 4,500 / 500; 700 / 1,900 |
| Civil engineering: the same; supplies 1.5 buyer staff per staff | 14,500 / 5,000 / 500; 600 / 1,700 |
| Software and systems: the same; supplies 1.5 buyer staff per staff | 15,000 / 5,500 / 1,500; none |

All untuned. Margins at full staff and fair rent, measured: construction alone 10 percent; with engineering in reach 22 percent. Engineering alone 15 percent, with software 25 percent. Software 19 percent. Every one stays above the 5 percent hire line even when buying everything outside, so a missing supplier makes a business poorer, not shut.

**Not built in this step.** Worker types (a labour pool per type by home tier) are left for a later step: they need per-type labour pools and housing tiers, and are too large to land together with the supply chain. The common grown-food kitchen is left for the goods step (S3-06/07), when food is a good. The inside price is not booked as the supplier's income: a supplier's revenue is its own flat figure, so the chain's gain is the buyer's lower cost, the cluster, and the demand that follows from margins.

## 31. The outside cycle as built (outside economy spec, step 4; 24 December 2026)

Spec: `Docs/03_Workflows/Specs/FeatureSpec_OutsideEconomyAndOfficeServices.md` section 4.4. `OutsideCycleModel` is a pure function of two saved phases and the day number; it draws nothing from the simulation's random stream. Save format 13 adds `EconomyState.CyclePhaseLong` and `CyclePhaseShort` (0 to 1, from the world seed when the tower is made; an older save reads 0 for both). Everything else is derived (`EconomyState.Outside`).

```
Amplitude(day) = CycleAmplitudeMax * Smoothstep(CycleQuietDays, CycleQuietDays + CycleRampDays, day)
Cycle(day)     = clamp(-1, 1, Amplitude * ( 0.6 * sin(2*pi*(day / CycleLongDays  + PhaseLong))
                                          + 0.4 * sin(2*pi*(day / CycleShortDays + PhaseShort)) ))
```

The first `CycleQuietDays` are exactly flat, so the opening is not moved by it, and the swing then grows over `CycleRampDays`. The two waves are smooth, so no separate smoothing (`CycleTauDays` in the spec) is applied. The named phase is Expansion (at or above 0 and rising), Peak (above 0 and falling), Contraction (below 0 and falling) or Trough (below 0 and rising).

**What it moves**, each a smooth function of `Cycle`, read once a day by the labour market (section 28) and the business run (sections 29, 30):

| Effect | Formula |
|---|---|
| Outside jobs open to residents | `OutsideJobPool * (1 + JobCycleGain * Cycle)` |
| Outside workers willing to come | `OutsideWorkerPool * (1 - SlackCycleGain * Cycle)` |
| A business's revenue | `* (1 + CycleSensitivity_room * Cycle)` |
| Outside input price | `InputOutsidePerStaff * (1 + OutsidePriceCycleGain * Cycle)`; the inside price does not move |

So a boom pays offices and a residential tower, makes outside workers scarcer and outside supplies dearer; a slump is the reverse. A business with its supplier in the tower is insulated on cost, not on revenue.

**Forecast.** For each of the next `ForecastDays` days, `Forecast_k = Cycle(day + k) + noise(target day) * ForecastErrorPerDay * k`, with `noise` a fixed value in -1 to 1 for each target day. The error belongs to the target day and shrinks as it nears, so the forecast is honest (it is the real future, blurred) and tomorrow is nearly certain. The band shown is `ForecastErrorPerDay * k`.

**Exposure**, shown with the forecast: the share of the tower's filled jobs done by outside workers, the share of working residents employed outside, the share of input money spent outside, and the revenue-weighted mean `CycleSensitivity`.

| Constant | Start |
|---|---|
| `CycleLongDays`, `CycleShortDays` | 56, 17 |
| `CycleQuietDays`, `CycleRampDays`, `CycleAmplitudeMax` | 7, 14, 0.8 |
| `JobCycleGain`, `SlackCycleGain`, `OutsidePriceCycleGain` | 0.4, 0.3, 0.25 |
| `ForecastDays`, `ForecastErrorPerDay` | 7, 0.03 |
| `CycleSensitivity`: office, construction, civil engineering, software | 0.10, 0.25, 0.15, 0.08 |

All untuned. **Measured on the sample towers over 120 days (seed 7):** the cycle ran between -0.75 and +0.53; the mean office margin moved between 8 percent (day 80, cycle -0.75) and 18 percent (day 40, cycle +0.53) and no office let staff go. On the large tower workplace demand moved between 0.18 in booms (outside workers scarce) and 0.43 in slumps. A construction office buying everything outside reaches a negative margin in a deep slump and sheds staff toward half; with an engineering supplier in the tower it holds at least as many.

**Not built in this step.** The cycle does not yet move visitors or shop sales (spec 4.4 last row; it waits for shop kinds in S3-05). There is no alert when the phase turns. Residents working outside do not yet change the tower's income except through spending and demand.

## 32. Shop kinds, leakage and variety as built (outside economy spec, step 5, consumer side; 24 December 2026)

Spec: `Docs/03_Workflows/Specs/FeatureSpec_OutsideEconomyAndOfficeServices.md` section 4.5. Nothing new is saved. A shop has a `ShopKind`: meals (the food counter), everyday goods (the provisions shop, reached by the new `ToShop` trip), leisure (the lounge, reached by `ToLeisure` like the garden).

**Spending by kind**, daily in `DemandSystem`, replacing the single spending balance of section 8:

```
Spending   = (section 8 and 28) * (1 + SpendCycleGain * Cycle)
Wanted_k   = Spending * SpendShare_k
Capacity_k = sum over occupied shops of kind k of ExpectedVisitsPerDay * SpendPerVisit
Leakage_k  = max(0, Wanted_k - Capacity_k)                 spent outside the tower
Balance_k  = (Wanted_k - Capacity_k) / max(Wanted_k + Capacity_k, 1)
SpendingBalance = sum_k SpendShare_k * Balance_k / sum_k SpendShare_k
```

A kind with no shop has `Balance_k = 1` and all its spending leaks, so a missing kind pulls commercial demand up and the demand window names it. Commercial demand is still one number: it lets any shop fill, and a shop of a kind that already has too many gets few customers and its tenant leaves by the customer score (section 7), so the mix corrects itself rather than being gated per kind.

**Variety in satisfaction.** `Variety = sum of SpendShare_k over kinds with an occupied, reachable shop`, tower-wide. It is a factor of weight `SatWeightVariety` in the satisfaction of homes and workplaces, counted only once the tower has any shop. It is tower-wide, not by each room's reach.

**The cycle** (section 31) now also moves a shop's sales (`VisitsYesterday * SpendPerVisit * (1 + SpendCycleGain * Cycle)`) and the outside visitor pool by the same factor.

| Constant | Start |
|---|---|
| `SpendShare_Meals`, `SpendShare_Provisions`, `SpendShare_Leisure` | 0.5, 0.3, 0.2 |
| `SatWeightVariety` | 1 |
| `SpendCycleGain` | 0.2 |
| Provisions shop: rent, spend per visit, expected visits | 40,000, 900, 40 |
| Lounge: rent, spend per visit, expected visits | 50,000, 1,500, 30 |

All untuned. **Measured on the sample towers** (which have food counters only): commercial demand at day 5 rose from 0.40 to 0.69 on the small tower and from 0.66 to 0.76 on the large one, because half of everyday spending now has no shop; workplace demand on the large tower fell slightly (0.39 to 0.37) from the variety factor.

**Not built in this step.** More sectors (marketing, laboratory, medical devices, automotive) and the goods and subscriptions levy sliders, which are the other half of S3-05. Variety by each room's own reach. Office workers do not shop for everyday goods yet. Outside visitors do not go to the lounge.

## 34. Goods and freight as built (milestone 3 step S3-06, first part; 24 December 2026)

Save format 14 adds `RoomState.Stock` and `RoomState.OnOrder` (units of goods). A shop in an older save starts with full shelves. Run hourly by `FreightSystem`; selling happens when a visit starts.

**Stock.** A shop with `GoodsPerVisit > 0` holds up to `StockCapacity` units. A new tenant arrives with full shelves. Each customer's visit uses `GoodsPerVisit` units, and a shop serves only as many arriving customers as it has goods for (the rest are turned away as from a closed shop). How well stocked it looks scales how many people choose it (the `free` factor of the visit choice, section 3):

```
StockFactor = 0                                              when Stock < GoodsPerVisit
            = Smoothstep(0, LowStockShare, Stock / StockCapacity)   otherwise
```

So thin shelves draw fewer customers and empty ones nobody; the tenant then loses customers and, by the customer score and grievance of section 7, moves out only after the usual grace period. Nothing new punishes it at once.

**Ordering and freight.** Once an hour a shop with `Stock + OnOrder < ReorderShare * StockCapacity` orders `floor((StockCapacity - Stock - OnOrder) / CartLoad)` carts. They leave from the dock nearest by route cost that still has carts this hour (`FreightPerHour`: the loading dock sends 30, a lobby 2, so a lobby is a poor dock). Each cart is a porter: a trip batch (`TripPurpose.ToDeliver`, cohort `VisitorState.FreightCohort`) that walks and rides exactly like people, takes a place in elevators and queues, and so is delayed by crowding and adds to it. On arrival `Stock += carts * CartLoad` (capped) and `OnOrder` falls by the same; the porters walk back to the dock and leave. Porters who wait past the visitor patience turn back with the goods (`OnOrder` is released, and the shop orders again next hour). A shop no dock can reach gets nothing, runs down as it sells, and refills within hours once a route exists.

| Constant | Start |
|---|---|
| `CartLoad` | 20 units |
| `ReorderShare`, `LowStockShare` | 0.5, 0.25 |
| Food counter: `GoodsPerVisit`, `StockCapacity` | 1, 120 |
| Provisions shop | 2, 240 |
| Lounge | 0.5, 60 |
| `FreightPerHour`: lobby, loading dock | 2, 30 |

All untuned. **Measured on the sample towers over 30 days (lobby only, no dock):** every shop stayed stocked (mean 0.56 to 0.67 of capacity, none below the low-stock line); the large tower's 12 shops took 500 to 670 visits a day against the lobby's 960 units a day, so one lobby copes up to roughly 18 busy food counters.

**Not built in this part.** The service elevator and freight elevators: porters use the same stairs and elevators as people, and keeping people off a service elevator needs a second routing class, which is the next step. Storage rooms. Goods cost the tenant nothing and are not conserved against a supplier (the conservation invariant comes with production, S3-07). Sector businesses (medical devices, vehicles) do not hold stock yet. Porters are drawn like other people.

## 35. The service elevator as built (milestone 3 step S3-06, second part; 24 December 2026)

Nothing new is saved. A transport with `ServiceOnly` (the service elevator) is ridden only by porters (section 34).

**Two graphs.** `TowerSim.Graph` and the route caches people use leave service elevators out, so no person's route can include one, and a floor joined to an entrance only by a service elevator is not reachable for tenants. `TowerSim.FreightGraph` and `FreightRoutes` hold every transport; porters are planned, replanned and rerouted on it. A service elevator opens on every floor it serves, the ground floor included (a passenger elevator opens at ground only inside a lobby).

**Preference.** On the freight graph a ride on a passenger elevator costs `FreightPassengerCarPenaltyTicks` more (routing cost only; the ride takes no longer). So porters take a service elevator where one reaches, and share the passenger cars where none does or where the service route is worse by more than the penalty. Stairs are priced for porters as for people.

| Constant | Start |
|---|---|
| `FreightPassengerCarPenaltyTicks` | 40 |
| Service elevator: floors, cars, car capacity, floors per tick, stop ticks | 30, 2, 12, 1.5, 0.75 |
| Build cost: base + per floor + per car | 1,200,000 + 200,000 + 600,000 |
| Upkeep: base + per floor + per car | 12,000 + 1,500 + 6,000 |

All untuned. **Not built.** A freight elevator that takes bigger loads than a porter's cart, and storage rooms. Staff do not use the service elevator. A cart takes one place in a car, the same as a person.

## 36. Storage rooms as built (milestone 3 step S3-06, third part; 24 December 2026)

Nothing new is saved: a storage room uses the `Stock` and `OnOrder` every room already has. A room is a storage room when it has `StockCapacity` and `FreightPerHour` and no `GoodsPerVisit`. It has no tenant, pays fixed upkeep, and starts empty.

**Filling.** The hourly freight run (section 34) now has two passes. Shops order first. Then each storage room below `ReorderShare` of its capacity orders `floor((capacity - stock - on order) / CartLoad)` carts from the nearest dock or lobby that still has carts that hour. A storage room never orders from another storage room. So storage fills with the carts the shops leave over, which is mostly in quiet hours.

**Supplying.** For a shop's order a storage room counts as a source beside the docks, with `min(FreightPerHour left, floor(Stock / CartLoad))` carts. The shop takes the nearest source by freight route cost, so a storage room on the shop's floor wins over a dock many floors down. The goods leave the storage room's `Stock` when the porters set off and reach the shop's shelves when they arrive. If the porters turn back, the goods go back into the storage room (capped at capacity). Nothing is created or lost between the two rooms.

| Constant | Start |
|---|---|
| Storage room: width, capacity, carts per hour | 4, 600 units, 12 |
| Build cost, fixed upkeep per day | 900,000, 9,000 |

Untuned. **Not built.** Goods have no purchase cost yet and do not spoil (S3-07). There is one kind of goods for all shops. A shop splits an order across sources only over successive hours, not within one.

## 37. Production, what goods cost, spoilage and waste as built (milestone 3 step S3-07; 24 December 2026)

Save format 15. Saved: per room `StockInside`, `Waste`, `GoodsCostToday`, `GoodsCostYesterday`; per porter batch `Waste`, `InsideShare`; `Economy.Goods` (the goods ledger); the ledger line `GoodsSales`. An older save has no waste, and its goods ledger starts at what is on shelves and with porters.

**Production.** A room with `ProducePerHour` (the hydroponics bay) adds `min(ProducePerHour, StockCapacity - Stock)` to its own stock each hour while it has access. It never orders. For a shop's or a storage room's order it is a source like a storage room (section 36), limited by its carts per hour and what it holds. It has fixed upkeep whether its goods sell or not.

**Made in the tower.** `StockInside` is the part of a room's stock that was made in the tower. Goods taken off a shelf (sold, spoiled, carted away) take the tower-made part in proportion. A cart load carries the source's share with it (`InsideShare`: 1 from a bay, 0 from a dock, the shelf's mix from a storage room).

**What a shop pays.** When a load reaches a shop: `cost = load × (InsideShare × GoodsInsidePrice + (1 - InsideShare) × GoodsOutsidePrice × max(0, 1 + OutsidePriceCycleGain × cycle))`. The tower-made part is posted to the tower as `GoodsSales` income at once; the rest goes outside. Yesterday's cost shows in the shop's books as goods bought, and `left for the tenant = sales - goods - rent - levy`. The tenant's result is shown and does not yet change the shop's satisfaction or rent.

**Spoilage.** Each hour a room loses `Stock × SpoilPerDay / 24`. Spoiled goods become waste in that room, one for one. A bay composts its own spoilage (counted as made and hauled at once).

**Waste.** A customer who uses `u` units leaves `u × WastePerUnit` waste in the shop. Porters who deliver to a room take up to their load in waste on the empty carts and walk it to the nearest dock or lobby by freight route, where it leaves the tower. With no dock in reach they go back where they came from and put it down there. A shop's `clean = 1 - DirtyMaxPenalty × smoothstep(DirtyStartShare, DirtyFullShare, Waste / WasteCapacity)` multiplies its pull on customers beside the stock factor (section 34), so mess costs custom progressively and is undone by the next carts.

**The goods ledger and its invariant** (`TowerSim.CheckGoodsConservation`, checked in every sanity pass of the tests):

`Bought + Made = Used + Spoiled + stock in rooms + loads with outbound porters`
`WasteMade = WasteHauled + waste in rooms + waste with porters`

`Bought` counts goods entering through docks and lobbies and the full shelves a new tenant brings; loads that turn back to a dock are subtracted. Loads that turn back to a storage room or bay go back on its shelves; what does not fit, and the stock of a demolished room, is written off as spoiled.

| Constant | Start |
|---|---|
| `GoodsOutsidePrice`, `GoodsInsidePrice` | 250, 200 per unit |
| `WastePerUnit` | 0.5 |
| `DirtyStartShare`, `DirtyFullShare`, `DirtyMaxPenalty` | 0.5, 1.5, 0.6 |
| `SpoilPerDay`: food counter, provisions, lounge, storage, bay | 0.10, 0.04, 0.02, 0.02, 0.05 |
| `WasteCapacity`: food counter, provisions, lounge | 60, 120, 30 |
| Hydroponics bay: width, capacity, made an hour, carts an hour | 5, 300, 15, 10 |
| Hydroponics bay: build cost, fixed upkeep a day | 2,500,000, 30,000 |

**Measured** (stress tower, 30 days, no bay): 5,200 units bought, 4,260 used, 685 spoiled (13%); 2,815 waste made, 2,796 hauled; the worst shop held 25% of its waste capacity; the three shops paid 34,216 for goods against 192,022 of sales on the last day. That tower uses about 140 units a day, and a bay makes 360, so one bay earns about 28,000 a day there against 30,000 upkeep: it pays only with more shops. Untuned.

**Not built.** One kind of goods for all shops. A bay needs no inputs, staff, power or water (utilities are S3-08). The makers among the sector businesses (medical devices, vehicles) still do not hold stock. No sanitation or recycling room, and hauling waste out costs nothing. Waste in homes and offices.

## 38. Tuning pass on the outside economy, sectors and goods (24 December 2026)

Numbers and one formula, from measured runs. No save format change. The runs are in `TuningMeasurement` (Explicit): a tower grown from nothing by a player who builds what demand asks for and spends everything (seeds 7 and 11, 60 days), the two sample towers left alone for 120 days, and towers of homes only. Where this section and an earlier one disagree on a number, this one is current.

**The owner's notes it is held against.** Too little money to build with around days 3 to 10; pacing a little slow by day 6.

**1. Early money.** A room now pays back its build cost from rent less upkeep in 12 to 18 days at tier 1 (was 19 to 28).

| | Before | After |
|---|---|---|
| Apartment: build, upkeep, rent | 500,000 / 9,000 / 30,000 | 350,000 / 7,000 / 36,000 |
| Office: build, upkeep | 800,000 / 18,000 | 560,000 / 14,000 |
| Sector offices: build, upkeep | 900,000 / 20,000 | 630,000 / 15,000 |
| Food counter: build, upkeep | 600,000 / 15,000 | 420,000 / 11,000 |
| Provisions: build, upkeep | 550,000 / 12,000 | 380,000 / 9,000 |
| Lounge: build, upkeep | 900,000 / 18,000 | 630,000 / 14,000 |
| `StartingBalance` | 50,000,000 | 36,000,000 (the same first-day tower of about 55 rooms) |

Office and shop rents are unchanged, so tenant margins are unchanged.

**2. Demand for homes.** The jobs balance was 1 until residents of working age outnumbered all work, then -1 at once. It is now

`JobsBalance = (work - residentWorkers) / max(work, residentWorkers, 1)`, with `work = jobs in the tower + outside jobs in reach`

a straight line from 1 with nobody living in the tower to 0 where residents match the work, then on toward -1. Building offices raises `work`, so offices make homes wanted. The lobby's `OutsideJobPool` is 500 (was 600).

**3. The outside cycle.** `CycleSensitivity` of construction 0.4 (was 0.25), marketing and vehicles 0.45 (was 0.3). Before, a deep slump barely moved any business; now the cyclical sectors let staff go in one and hire back after.

**4. Hydroponics bay.** Build 1,500,000 and upkeep 20,000 a day (was 2,500,000 and 30,000).

**Measured, before and after, same player, final code.**

| | Before | After |
|---|---|---|
| Grown tower, rooms on day 3 / 6 / 10 (seed 7) | 62 / 69 / 81 | 60 / 73 / 92 |
| Rooms added from day 3 to day 10 (seed 7; seed 11) | 19; 19 | 32; 28 |
| Income a day on day 10 (seed 7) | 2.36M | 3.16M |
| Day the 133-room plot fills (seed 7) | 25 | before 20 |
| Homes only, demand for homes at 100 / 200 / 300 / 350 homes | 0.93 / 0.92 / 0.92 / -0.69 | 0.84 / 0.62 / 0.27 / 0.08 |
| Deep slump (cycle -0.8, seed 11, day 25): offices short-staffed, mean full-staff margin | 7 of 60, 0.08 | 20 of 60, 0.02 |
| Same tower five days later: mean share of jobs unhired | 0.01 | 0.10 (back to 0 by day 60) |
| Small sample tower, income a day on day 10 / 120 | 1.45M / 1.54M | 1.73M / 2.02M |
| Large sample tower, income a day on day 10 / 120 | 10.8M / 6.9M | 13.1M / 10.6M |
| Large sample tower, demand R / C / W on day 60 | 0.91 / 0.82 / 0.24 | 0.87 / 0.82 / 0.24 |

**Measured and left alone.**
- Shops: mean custom is 0.95 to 1.2 of what a shop expects in every run, and demand for shops falls to about 0 with 7 shops in a 60-room tower and climbs back as it grows. No change.
- Freight: no shop ran thin in any run. The lobby's 2 carts an hour carry about 960 units a day and the large sample tower uses about 560. Halving the lobby to 1 cart left 3 to 7 of its 12 shops thin and cost 0.05 of mean satisfaction, so the lobby stays at 2 and a dock is needed from about 18 busy shops. Storage has no measurable effect in these towers.
- Spoilage is 13 to 17 percent of goods bought and made. Waste never passed a quarter of a shop's capacity. No change.
- Levies at the default 5 percent bring 11 to 13 percent of income. No change.
- Workplace demand stays at 0.8 or more in the grown tower with 60 offices and one lobby and is 0.2 to 0.45 in the large sample tower. `OutsideWorkerPool` stays at 1,500.
- With a bay, tower-made goods bring 50,000 to 100,000 a day from ten shops against 20,000 upkeep.

**Still open.** The sample towers are left alone, so their cash piles up; income falls over 120 days as rooms wear with no maintenance bay. The grown tower stops at 133 rooms because the measuring player's plot is full, not because of the economy. A shop tenant's own result still drives nothing. Sliders (rent, levies) were left at their defaults in every run.

## 39. Power and water as built (milestone 3 step S3-08; 25 December 2026)

Save format 16. Saved: `Economy.Utilities` with, per utility, `Buffer`, `Ratio` and `Grant`. This is section 12 (OD-15 option A) without floor bands and without waste processing; where the two differ this section is current.

**Pools.** Two utilities, power and water, each one tower-wide total. Once an hour (`UtilitySystem`, before freight):

```
Supply_u  = Mains_u + Grant_u + sum of plant rooms' supply
Demand_u  = sum over let rooms and rooms with no tenant of their demand  (+ PowerPerCar for every elevator car, for power)
Buffer_u  = clamp(Buffer_u + Supply_u - Demand_u, 0, Supply_u × UtilityBufferHours)
Ratio_u   = 1                                 while Buffer_u > 0 or Demand_u <= Supply_u
          = clamp01(Supply_u / Demand_u)      otherwise
```

A vacant rentable room draws nothing. Plant rooms supply from the hour they are built; they need no staff and no route.

**Mains.** Every site gives `MainsPower` and `MainsWater` free. At the shipped numbers that carries about 125 rooms of an ordinary mix, so a new tower meets utilities in its third week, not its first.

**A tower older than utilities.** A save from format 15 or earlier, and each sample tower, gets a `Grant`: `ceil(max(0, demand with every room let × (1 + UtilityGrantHeadroom) - supply))`, set once. Nothing in such a tower goes short on loading. The grant never grows, so what is built later needs plant rooms.

**What a shortfall does**, all in proportion and only once the buffer is empty:
- Satisfaction: a room that draws the short utility gets a `Utility` factor with weight `SatWeightUtility × (1 - ratio)` and value `ratio`, where `ratio` is the lower of the utilities it draws. As with quiet, a supplied room is scored exactly as before.
- Elevators: a car that draws power moves at `FloorsPerTick × lerp(PowerMinSpeedShare, 1, Ratio_power)`. They slow; they do not stop. Route costs are not repriced.
- Rooms that make goods make `ProducePerHour × ratio`.

So a shortfall passes the buffer, the satisfaction smoother and the grievance grace period before anyone leaves.

| Constant | Start |
|---|---|
| `MainsPower`, `MainsWater` | 450, 260 |
| `UtilityBufferHours` | 6 |
| `PowerMinSpeedShare` | 0.5 |
| `SatWeightUtility` | 8 |
| `UtilityGrantHeadroom` | 0.1 |
| Power plant: width, supply, build, upkeep a day | 4, 300 power, 2,000,000, 60,000 (draws 2 water) |
| Water plant: width, supply, build, upkeep a day | 4, 220 water, 1,500,000, 40,000 (draws 6 power) |
| Draw, power / water: apartment | 2 / 3 |
| offices of every sector | 4 / 1 |
| food counter, provisions, lounge | 3 / 3, 3 / 1, 3 / 2 |
| hydroponics bay | 8 / 10 |
| garden, clinic, maintenance bay, security post, dock, storage | 1 / 4, 3 / 2, 2 / 1, 2 / 0, 3 / 0, 2 / 0 |
| elevator car: standard, service, express | 5, 4, 10 power |

**Measured on the final code** (same runs as section 38). The grown tower is unchanged through day 10: 60 / 73 / 92 rooms on days 3 / 6 / 10 for seed 7 and 60 / 73 / 88 for seed 11, drawing 283 of 450 power and 175 of 260 water on day 10. It builds one plant of each kind between days 10 and 20 and is never short; income on day 20 is 5.46M against 5.66M before (two plant rooms where two rented rooms stood, and 100,000 a day of upkeep). The sample towers are unchanged: small draws 149 / 94, large draws 1,078 of 1,186 power and 794 of 874 water with its grant.

**Not built.** Floor bands and mechanical floors (reach). Waste processing as a utility. An overlay. A daily profile of demand (it is flat, so the buffer is a grace period and not a peak shaver). Buying extra mains from outside. Shops and offices do not earn less when short; only satisfaction, elevators and rooms that make goods react. Plant rooms have no cel art.

## 40. Floor bands and the utility overlays as built (milestone 3 step S3-08, second part; 25 December 2026)

Save format 17. Saved in `Economy.Utilities`: `CoverPower`, `CoverWater` (one value per floor), `FirstFloor`, and the legacy floor range `HasLegacyFloors`, `LegacyBottomFloor`, `LegacyTopFloor`.

**Reach.** The pools of section 39 stay tower-wide. What changes is how much of the tower's supply a floor gets. Each hour, per utility and floor `f`:

```
band(d, reach) = 1 - smoothstep(reach, reach + BandBlendFloors, d)
Cover_u(f)     = max( band(|f|, MainsReachFloors),                       the mains, from the ground floor
                      band(|f - plantFloor|, UtilityReachFloors) ... )   each plant room of that utility
Met_u(f)       = Ratio_u × lerp(OutOfBandShare, 1, Cover_u(f))
```

A room's share is the lowest `Met` among the utilities it draws; it feeds the satisfaction factor and goods production of section 39. A band's edge fades over `BandBlendFloors`, and a floor beyond every band still gets `OutOfBandShare` of the tower's supply, never nothing. Elevator speed still follows the tower-wide power ratio. A plant room reaches for its own utility only, so a high block of homes needs one of each. The grant of section 39 has no reach of its own; it rides the bands and the legacy floors.

**Existing towers.** A save from format 16 or earlier, and each sample tower, records the lowest and highest floor it has. Those floors are always fully reached (`Cover = 1`), wherever its plant rooms stand, so nothing that already works stops working. Floors built above or below that range later follow the bands.

**Overlays.** Two more layers, `Power` and `Water`: on every built cell, `Met_u` of that floor, red (short) to green (full). They show both a tower-wide shortfall and the bands.

| Constant | Start |
|---|---|
| `MainsReachFloors` | 20 |
| `BandBlendFloors` | 5 |
| `OutOfBandShare` | 0.5 |
| `UtilityReachFloors`, power plant and water plant | 15 |

So the mains serve the ground to floor 20 in full and fade to floor 25; a pair of plant rooms on floor 35 carries floors 20 to 50; the sky lobby rule (every 15 floors) and a plant pair every 30 floors fit together. A new tower's first weeks are below floor 20 and are not affected: the grown tower of section 38 is 14 floors and measures the same as in section 39.

**Not built.** Separate pools per band (a plant high up still adds to the one tower-wide total). A plant room does not need its own floor. Untuned.

## 41. Noise refinement as built (milestone 3 step S3-09; 25 December 2026)

No save format change: the load is worked out from the layout.

**What was measured first.** With the rooms milestone 3 added (lounge, dock, plant rooms, hydroponics), nuisance still barely mattered. In a tower grown for 30 days no home had a load over 0.21, and the homes with any load lost about 0.02 of satisfaction. The cause was the load formula of section 4: a mean over all four kinds weighted by sensitivity, so a home (sensitivities 1, 0.5, 0.5, 0.5) beside a loud room with no smell felt 40% of the noise.

**Load.** Each kind bothers by its own sensitivity and the kinds stack:

```
NuisanceLoad_r = 1 - product over kinds k of (1 - clamp01(Sensitivity_r,k × Nuisance_k(r)))
```

One loud neighbour counts in full for a home (noise sensitivity 1) and by half for an office (0.5). A second kind adds to it and never thins it. `QuietScore`, and so desirability and the tier, follow the same load as before.

**Satisfaction.** A tenant of a higher tier hears the same nuisance as more, and the weight is doubled:

```
heard  = clamp01(NuisanceLoad × TierExpectationMult[tier])          1, 1.3, 1.7
Quiet factor: weight SatWeightQuiet × heard, value 1 - heard         SatWeightQuiet 6 (was 3)
```

The factor still fades in from nothing, so a quiet room is scored exactly as before.

**What noise can and cannot do.** Noise alone still does not empty a room. A home at the third tier between two lounges (load 0.53) sits at satisfaction 0.60, against 0.85 quiet and a move-out line of 0.45; the same home at the first tier sits at 0.69. It costs the tier first (section 20's bad-neighbour chain is unchanged and its test passes), leaves the tenant at or under the level they are content at, and so makes any second grievance (a power shortfall, a long commute) enough to start the grace period. Whether noise alone should ever empty a room is still the owner's to rule.

**Sources.** `FieldSet.Sources(room)` lists the rooms the nuisance comes from, strongest first: each emitter's mean contribution over the room's cells before the soft cap, times the tenant's sensitivity to that kind. The inspector names the top three with the kind and how many floors away.

**Measured (same grown tower, day 30).** Homes with a load over 0.3: 9 of 61 (before: none); their mean satisfaction 0.90 against 0.98 for all homes; highest load 0.51 (before 0.21). Offices: highest load 0.26 (before 0.32). Nobody is under the content line or moving out. The large sample tower: 3 of 204 homes over 0.3, at 0.79 against 0.85. Days 3, 6 and 10 of a grown tower are unchanged (60, 73, 92 rooms).

**Not built.** (Noise by time of day was built later: section 85.) A way to deaden noise other than distance and a floor between. Shops are not bothered by anything.
## 42. Finishing goods as built: sanitation, the freight elevator, the stock overlay and the cycle's turn (milestone 3 steps S3-06, S3-07 and S3-10; 25 December 2026)

Save format 18. Saved: `RoomState.WasteOnCall`, `BatchState.Collecting`, and a twelfth ledger column, `WasteDisposal`.

**Waste disposal fee.** Waste that leaves the tower through a dock or the lobby costs `WasteDisposalFee` a unit, posted as it leaves to the ledger line `WasteDisposal` ("Waste taken away" in the budget). Until now it left free, so waste was a nuisance with no cost. A room that makes goods still composts its own spoilage, and the rubble of a demolished room takes its waste with it, both free.

**Sanitation room** (`room.sanitation`, `RoomDef.WasteCartsPerHour` 8). Each hour, after the shelves spoil and before the docks send goods:

```
for each shop or storage room r with access, in room order:
    waiting = Waste_r - WasteOnCall_r
    if waiting < 0.5 × CartLoad: skip
    carts = ceil(waiting / CartLoad), capped by the carts the nearest sanitation room (by freight route) has left this hour
    WasteOnCall_r += carts × CartLoad; porters set off from the sanitation room with empty carts
on arriving: they load min(Waste_r, carts × CartLoad), WasteOnCall_r falls by carts × CartLoad, and they walk back
on arriving back: the waste is dealt with in the tower, at no fee
```

The collectors are porters like any others: they need a freight route, share cars and stairs, prefer a service elevator, and split at a full car. No route, no collection. Carts that turn back free the waste to be called for again. Delivery carts still take what is not already called for. Short of power or water the room sends fewer carts in proportion, never fewer than one. The room costs 1,000,000 to build and 12,000 a day whether used or not, and gives off odour (0.5, radius 5).

**Freight elevator** (`transport.elevator_freight`). Goods only, like the service elevator of section 35, two cells wide, 36 carts a car against 12, 1.2 floors a tick, two cars at most, 9 power a car. 2,400,000 plus 320,000 a floor and 1,100,000 a car to build; 26,000 plus 2,500 a floor and 11,000 a car a day.

**Stock overlay.** A ninth layer, `Stock`: the cells of every room that holds goods, by `Stock / StockCapacity`, red (empty) to green (full). Other cells are not drawn.

**The cycle's turn.** The daily readout gains `TurnInDays` and `TurnIsDown`: the first forecast day `k` on the other side of the long-run level by more than `CycleTurnDeadband + ForecastBand[k]`, so the forecast's own error never announces a turn. The alert panel says "the forecast turns down into a slump in N days" (or up into a recovery).

**A fix found on the way.** Porters who split at a full car lost the tower-made share of their load (`InsideShare`), so the shop paid the outside price for goods made in the tower, and all the waste on the carts stayed with one half. `Trips.Split` now copies the load's kind and shares the waste by cart.

| Constant | Start |
|---|---|
| `WasteDisposalFee` | 100 a unit |
| `CycleTurnDeadband` | 0.05 |

**Balance runs (the milestone's exit).** Two towers grown from nothing by the same bot for 40 days, seed 7 (`MeasureImportingAgainstMakingGoods`; the check is `ATowerThatImportsEverythingAndOneThatMakesSomeGoodsAreBothViableWithDifferentCosts`). The bot's ground floor has no room for a loading dock, so both bring goods in through the lobby.

| Day 30 | Imports everything | Growing bay, storage and sanitation |
|---|---|---|
| Rooms (shops) | 136 (10) | 135 (10) |
| Net a day, before construction | 5.77M | 5.67M |
| Goods bought outside so far | 13,220 | 8,320 |
| Goods made in the tower so far | 0 | 5,094 |
| Goods sold to shops, a day | 0 | 59k |
| Waste taken away, a day | 27k | 2k |

Both are viable. Making goods costs about 100k a day more than it brings at this size: the bay and the sanitation room are fixed upkeep, and ten shops do not use what one bay grows. That is the intended shape (a fixed cost that pays once there are enough shops), but where it crosses over has not been tuned.

**Speed** (headless .NET, this machine): the large sample tower 0.2 to 0.3 ms a tick, the benchmark tower 1.4 to 1.5 ms a tick with a worst tick of 11 ms, against the 4 ms target. Freight costs 4 ms a day and utilities under 1 ms.

**Not built.** Sector makers holding stock and kinds of goods (every shelf would hold several kinds; see Sprint3.md). A dock for waste only. Sanitation as a service with a radius.

## 43. Medical devices, the first kind of goods, as built (25 December 2026)

The owner's ruling of 25 December 2026: the medical devices office makes a physical good, clinics use it in care, residents buy it for general health, and the rest is exported. Save format 19. Saved: `BatchState.Exporting`, `RoomState.ExportedToday/Yesterday`, `RoomState.MadeToday/Yesterday` and `CouldMakeToday/Yesterday`, `GoodsLedger.Exported`, and two ledger columns, `ExportFees` and `FacilitySupplies`.

**Kinds.** `RoomDef.StockKind` is `General` (everything before this section) or `Devices`. A shelf holds one kind. A shelf is only restocked from a shelf of the same kind, or from outside through a dock or the lobby, which bring in any kind. Storage rooms hold general goods (food, from section 44 on). The goods ledger and its conservation check count units of every kind together, with `Exported` on the way out.

**Making.** The medical devices office (`ProducePerHour` 3, shelf 120, 6 carts an hour) makes, each hour it has access:

```
could = ProducePerHour × Headcount / JobSlots × utilities met
made  = min(could × (1 − smoothstep(FullShelfStartShare, 1, Stock / StockCapacity)), room left on the shelf)
```

No tenant, no devices. All of it counts as made in the tower. `could` and `made` are summed over the day and kept for yesterday.

**Using.**

- **Clinic** (shelf 40, `GoodsPerHour` 0.5). It is built with a full shelf, uses half a unit an hour, and orders like a shop below `ReorderShare`. Its capacity is `ServiceCapacity × lerp(ClinicNoDevicesShare, 1, StockFactor)`: full until the shelf is thin, down smoothly to 60% with none. What it uses leaves waste. The tower pays for its deliveries on the ledger line `FacilitySupplies` ("Clinic supplies").
- **Pharmacy** (`room.shop_pharmacy`, a new shop of kind `Health`, 0.5 units a visit, shelf 60). Residents and workers shop there like any shop; the tenant pays for its deliveries. `Health` takes 10% of everyday spending (`SpendShare_Health`), and the other three kinds became 45%, 27% and 18%, so a tower with no pharmacy loses that tenth to the outside and scores a tenth lower on variety.

A delivery costs `DevicesInsidePrice` a unit for the part made in the tower and `DevicesOutsidePrice × (1 + OutsidePriceCycleGain × cycle)` for the rest. Devices are a tenant's goods, so that money does not come to the tower (general goods grown in the tower's own bay still do); the tower's share is the goods levy on the maker's revenue.

**Exporting.** After the hour's orders, a maker with carts left sends whole carts of what is on its shelf above `ExportAboveShare` to the nearest dock or lobby by freight route. The porters walk and ride like any others. When they arrive the goods leave the tower and the tower earns

```
ExportFeePerUnit × units × max(0, 1 + ExportCycleGain × cycle)
```

on the ledger line `ExportFees` ("Income: export handling"). No route, no export; porters who turn back put the goods back on the maker's shelf.

**Unsold stock, a halt, and staffing** (the owner's ruling of 25 December 2026: "Producing businesses should have a stock level that builds when goods aren't sold and this could lead to declines in staffing when production has to halt"). What is not sold or exported stays on the maker's shelf. From `FullShelfStartShare` of a full shelf production slows smoothly, and with the shelf full it halts. The maker earns by what it makes:

```
OutputFactor = lerp(HaltedRevenueShare, 1, MadeYesterday / CouldMakeYesterday)        1 when it has not yet run a day
Revenue      = (section 29's revenue) × OutputFactor
```

A day with nothing made leaves it half its revenue. Its margin at full staff falls with that, so the hiring rule of section 29 lets staff go, 5% of its jobs a day, down to the core staff (`MinHeadcountShare`). It never shuts. Once goods leave again it makes again, earns again and hires back. The inspector shows yesterday's made against could, and says why it is letting staff go. The tower's own growing bay has no staff and no revenue: it still simply stops at a full shelf.

**Older saves.** A clinic in a save from format 15 to 18 is given a full shelf, counted as bought.

| Constant | Start |
|---|---|
| `SpendShare_Health` | 0.10 (meals 0.45, everyday goods 0.27, leisure 0.18) |
| `DevicesOutsidePrice`, `DevicesInsidePrice` | 600, 400 |
| `ClinicNoDevicesShare` | 0.6 |
| `ExportAboveShare` | 0.5 |
| `ExportFeePerUnit`, `ExportCycleGain` | 150, 0.5 |
| `FullShelfStartShare`, `HaltedRevenueShare` | 0.8, 0.5 |

**Measured.** A tower grown from nothing (section 38's bot, now also building pharmacies): days 3, 6 and 10 at 60, 73 and 92 rooms, unchanged. By day 30 its medical offices have made about 10,200 devices and exported about 9,400, and export handling brings 47k a day against a net of 5.9M.

**Decided by the owner:** devices as a good, clinics, residents, exports, and stock that builds until production halts and staff are let go. **My choices, not ruled:** the handling fee on exports, the tower paying for the clinic's devices, the pharmacy as the way residents buy, and every number. **Not built:** parts brought in as an input (proposed, not answered), and the same pattern for vehicles and for food from the growing bay.

## 44. Parts, vehicles and food as kinds of goods, as built (25 December 2026)

The owner's rulings of 25 December 2026: parts delivered from outside are an input for medical devices; vehicles (parts in, vehicles out) and food from the growing bay follow the pattern of section 43. Save format 20. Saved: `RoomState.InputStock` and `InputOnOrder`, and `BatchState.ForInput`. The numbers are first guesses.

**Kinds.** `GoodsKind` is now `General`, `Devices`, `Parts`, `Vehicles`, `Food`. The rule of section 43 is unchanged: a shelf holds one kind and is restocked only from a shelf of the same kind in the tower, or from outside.

| Kind | Made in the tower by | Held and used by | From outside |
|---|---|---|---|
| Food | the hydroponics bay | food counter, provisions shop, storage room | yes, `GoodsOutsidePrice` |
| General | nothing | lounge | yes, `GoodsOutsidePrice` |
| Devices | medical devices office | clinic, pharmacy | yes, `DevicesOutsidePrice` |
| Parts | nothing | the input shelf of the medical devices and vehicle offices | only from outside, `PartsOutsidePrice` 100 |
| Vehicles | vehicle office | nobody in the tower: all exported | no |

Food and general goods made in the tower are the tower's own, so the shop's payment for that part comes to the tower (`GoodsSales`). Devices and vehicles are a tenant's. Because the lounge's goods are not food, it no longer restocks from the bay or a storage room, only from outside.

**The input shelf.** A maker with `InputCapacity > 0` has a second shelf for its `InputKind` (medical devices: 80 parts, 1 a device; vehicles: 120 parts, 3 a vehicle). A new tenant arrives with it full. Each hour, after shops and storage rooms have ordered, a maker whose parts held and on order are below `ReorderShare` of the shelf orders whole carts from the dock or lobby nearest by freight route with carts left. The porters carry them like any delivery (`BatchState.ForInput`). When they arrive the parts go on the input shelf and the maker pays

```
units × PartsOutsidePrice × max(0, 1 + OutsidePriceCycleGain × cycle)
```

which joins that day's supplies in its books (section 29), so parts lower its profit and its hiring. Porters who cannot get there take the parts back outside.

**Making with parts.** Section 43's rule gains one limit:

```
made = min(section 43's made, InputStock / InputPerUnit)
InputStock −= made × InputPerUnit            counted as used in the goods ledger
```

With no parts nothing is made, and section 43's `OutputFactor` does the rest: revenue falls toward `HaltedRevenueShare`, and the maker lets staff go down to its core staff until parts arrive again. So a maker with no freight route, or one that loses the race for carts hour after hour, shrinks; it never shuts. The inspector shows parts on hand and says when it is out.

**Vehicles.** The vehicle office (`ProducePerHour` 1, shelf 60, 4 carts an hour) makes vehicles from parts. Nothing in the tower takes them, so everything above `ExportAboveShare` of the shelf is exported, and the tower earns `ExportFeePerUnit × ExportFeeMult` (4 for vehicles, 1 for devices) a unit, moved by the cycle as in section 43.

**Conservation.** The goods ledger's held total includes input shelves. Parts are bought when ordered and used when made into something; what is made counts as made. A maker that is demolished sends its parts out with its stock as waste.

**Older saves.** An occupied maker in a save before format 20 is given a full input shelf, counted as bought.

**Not built.** Separate storage for kinds other than food. (Parts made in the tower, vehicles used inside it and a second input per maker were built later: section 84.)


## 45. Service fees as built (milestone 3, fee switches; 25 December 2026)

Save: no format change. `EconomyState.FeesOn` is one flag per `FeeKind`; a save without it reads every fee off. (Main is at format 20; no reference save was made for this change.)

**The fees.** Two, switched on and off with the `SetFee` command from tick boxes under the levy sliders in the Management Levies & Fees window (the coin icon in the budget panel): `Maintenance` (pays for maintenance bay cover) and `Security` (pays for security post cover). All are off in a new tower, so nothing changes until the player ticks one. A tick box shows once a room that provides its service exists. **Parking is not built:** the game has no parking room to charge for. `FeeKind` has room to add it with that room.

**Charge.** Daily, for each occupied room, per fee that is on:

```
Fee_r,k = round(BaseRent × TierRentMult[tier] × RentSlider[category] × FeeShare_k × Coverage_r,k)
```

`Coverage` is the service coverage of section 6, so a room no facility reaches pays nothing, and an overloaded facility earns less. Posted as `LedgerCategory.MaintenanceFee` and `SecurityFee` (budget rows "Income: maintenance fee" and "Income: security fee") and counted as income in `DaySettled`.

**Satisfaction.** A room paying fees gets a `Fee` factor in the breakdown. As with quiet and utilities it fades in, so a room that pays nothing is scored exactly as before:

```
FeeLoad = sum over fees on of FeeShare_k × Coverage_r,k
Fee factor: weight SatWeightFee × clamp01(FeeLoad / FeeLoadFull), value 1 - FeeDispleasure
```

| Constant | Start |
|---|---|
| `FeeShare_Maintenance`, `FeeShare_Security` | 0.04, 0.04 of rent |
| `SatWeightFee`, `FeeLoadFull`, `FeeDispleasure` | 1, 0.08, 0.5 |

All untuned. With both fees on and full cover a room pays 8 percent of its rent again and loses roughly 0.08 of satisfaction. A fee alone is expected to leave a content tenant above the move-out line (not measured: nothing here can run the tests). Not built: a parking fee, fees by room kind, a fee that changes with satisfaction.
## 46. Breakdowns, maintenance bays and repair technicians as built (milestone 3 step S3-11; 25 December 2026)

Save format 21: each room saves `Fault` (repair work still to do, 0 while it works), `FaultDays` and `FaultWork` (what the fault started with); the ledger gains a `Repairs` line. An older save reads every room as working. Ruled by the owner on 25 December 2026: breakdowns, remedied by maintenance bays and by a repair technicians' service business. Fires and other incidents are not built (OD-20).

**Breaking.** Once a day (after move-in, before the businesses) each room that is not an entrance and not already broken draws one number from the seeded generator, in room-list order:

```
chance = BreakdownBasePerDay × (1 + BreakdownWearGain × Wear)          0.003 × (1 + 6 × Wear)
broken when draw < chance;  severity = draw / chance                    0 to 1
work   = Lerp(BreakdownWorkMin, BreakdownWorkMax, severity)             0.5 to 3 technician days
```

A new room breaks about once in 330 days, one at wear 0.5 about once in 80. Wear is the existing wear of section 10, so the maintenance bays that hold wear down also prevent faults.

**What a fault does.** The room is out of order until its work is done:

- A business earns nothing and supplies its buyers nothing, but its staff are still paid (the day shows as a loss and the margin falls, so hiring slows).
- A shop, garden or lounge takes no visitors.
- A plant room supplies no power or water; a maintenance bay, clinic or security post serves nobody, so one broken bay stops repairing wear and faults too.
- Tenants see a satisfaction factor `Fault` (weight `SatWeightFault` 4, value 0) for as long as it lasts. It fades in and out with the usual satisfaction smoothing and the move-out grace period, so a short fault never empties a room.
- Not yet affected: elevators, stairs, freight (a broken loading dock still sends carts).

**Repairing.** Each day the work left falls by the sum of three sources, taken in this order and never past what is left:

```
bay      = BayRepairPerDay × Coverage(room, maintenance)                        1 work a day at full coverage; free beyond the bay's upkeep
tech     = TechRepairPerRoomDay × reach(technicians, room) × served             1 work a day at full reach; paid per unit
outside  = OutsideRepairPerDay                                                  0.5 a day, only once the fault is OutsideCallDays (2) old
```

`Coverage` is the capacity-shared maintenance coverage of section 6 (a broken bay counts for nothing). A repair business is a sector office (`SectorKind.Repair`, `RepairWorkPerStaff` 0.25). Each broken room picks the technician office with the best route reach; `served = min(1, staff × RepairWorkPerStaff / (TechRepairPerRoomDay × rooms asking))`, so too many faults share the staff. The tower pays:

```
technician fee = work done × RepairFeePerWork                                    8,000 a unit; the technician's revenue, so the services levy takes its share back
outside fee    = work done × RepairFeePerWork × OutsideFeeMult × outside price   3 times, and it follows the outside cycle's prices
```

Both go to the `Repairs` ledger line and into the day's expense. A finished repair takes `RepairWearRelief` (0.15) off the room's wear and raises `RoomFaultChanged`.

**The choice.** A bay costs 15,000 a day whether or not anything breaks and works for every room in reach, up to its capacity. Technicians cost nothing until work arrives and hire as it comes; they are a business that profits from a worn tower. An outside crew is always there but waits two days and costs three times as much. A small tower does better on outside crews, a large one on bays.

**Inspector.** A broken room shows "OUT OF ORDER", the work left of the work it started with, the days broken, what each source did yesterday, the bill, and, when nobody is in reach, that an outside crew is called after the wait. A repair business shows the repairs paid to it yesterday as part of its revenue.

**Measured (shipped numbers, bays absent, seed 7; day counts as run).** Small sample tower (47 rooms): 7 faults by day 30, 16 by day 60, 2 down at a time, repairs 474,000 in 60 days. Large sample tower (365 rooms): 49 by day 30, 135 by day 60, about 13 rooms (3.5%) down at a time, repairs 3.56 million in 60 days. Untuned; the numbers are for the owner's playtest.

**Not built.** Fires (elevators are in section 48); a debug command to force a fault; repair business staff walking to the room; an alert on the HUD when a room breaks (the inspector and the Repairs line in the budget show it).

## 47. Goods tuning: making food in the tower pays, as built (25 December 2026)

The coordinator's call, not the owner's ruling. Measured before: at ten shops the growing bay stood full and sold about 215 units a day of the 360 it grows, earning about 43,000 a day against 20,000 upkeep on a 1.5M room, and a sanitation room saved about 22,000 a day against 12,000 upkeep. Neither was worth building.

**One rule changed.** A shop or storage room that orders goods takes them from a shelf of the same kind in the tower with a cart's worth to spare, before it takes them from outside; among shelves, and among docks and lobbies, it still takes the nearest by freight route. Before, it took the nearest source of any sort, so a shop near the ground bought outside at the higher price while the bay stood full. The tower's goods are the cheaper ones, so this is the shop's own interest. With no shelf in stock or in reach it buys outside as before, in the same hour.

**Numbers changed.**

| Number | Before | Now |
|---|---|---|
| `GoodsInsidePrice` | 200 | 225 (outside stays 250) |
| Hydroponics bay build cost, upkeep a day | 1.5M, 20,000 | 1.0M, 12,000 |
| `WasteDisposalFee` a unit | 100 | 200 |
| Sanitation room build cost, upkeep a day | 1.0M, 12,000 | 0.8M, 9,000 |

**Measured after** (a tower grown by the test bot on seed 7, importing everything for 20 days, then run 20 more days twice: left alone, and with a bay and a sanitation room on a new floor so no rent room is displaced; daily averages):

| Line | Importing | With the two rooms |
|---|---|---|
| Food sold to shops | 0 | about 75,000 |
| Waste disposal fees | −49,000 | −8,500 |
| Upkeep of the two rooms | 0 | −21,000 |
| Export handling and levy | about 739,000 | about 815,000 |
| The two rooms' gain | | about 169,000 a day on 1.8M: paid back in 11 days |

The last gain is larger than food and waste alone because that tower has no loading dock: once shops buy the tower's food the lobby's two carts an hour are free for the makers' parts and exports. In a tower with a dock expect roughly 95,000 a day, paid back in about 19 days, which is about what the same floor space earns let to tenants, without needing demand for it. The importing tower still nets about 5.8M a day, and its disposal bill is under 1% of its income. Days 3, 6 and 10 of a new tower are unchanged (60, 73 to 74, 88 to 92 rooms): the bot builds no bay before day 10.

A bay feeds about ten food shops. Below four or five it does not sell enough to be worth its upkeep, which is the intended size gate.

**Tests.** `AGrowingBayAndASanitationRoomAddedToAnImportingTowerPayForThemselvesInAboutAMonth` (pays back within 35 days and not within 8; the importer stays sound) and `AShopTakesTheTowersCheaperFoodBeforeGoodsFromOutsideEvenWhenTheLobbyIsNearer`.

**Left alone.** Device, parts and export prices; shop spending; storage; spoilage; the numbers of the open fee-switch and breakdown work.

## 48. Elevator breakdowns and the out-of-order alert as built (milestone 3 step S3-12; 25 December 2026)

Save format 22: each elevator car saves `Wear`, `Fault`, `FaultDays` and `FaultWork`; an older car reads as unworn and running. There is no new ledger line: repairs go to the `Repairs` line of section 46. Fires are not built.

**Wear and breaking.** Once a day, in the same system as section 46, each car of each elevator shaft (stairs and escalators do not break) wears and may break:

```
usage  = clamp01(riders of the shaft yesterday / (cars × ElevatorBusyRidersPerCar))      120 riders a car is "busy"
Wear  += ElevatorWearPerDay × (1 + ElevatorWearUsageFactor × usage) - MaintenanceRepairPerDay × bayReach
chance = ElevatorBreakdownPerDay × (1 + ElevatorBreakdownWearGain × Wear)                0.002 × (1 + 6 × Wear)
```

A car draws once a day from the seeded generator, after the rooms; the same draw sets the work (`BreakdownWorkMin` to `BreakdownWorkMax`, as for rooms). `ElevatorWearPerDay` is 0.003.

**What a fault does.** A broken car moves at `FaultSpeedShare` (0.35) of its speed, multiplied with the power shortfall slow-down of section 39. It never stops: its riders arrive and it still answers calls, so a tower with a single shaft and a single car is slowed, not stranded. The other cars of the shaft carry on at full speed.

**Mending.** As for rooms, in the same order: a maintenance bay in reach, repair technicians in reach, an outside crew once the fault is `OutsideCallDays` old. Work starts the day after the break. There is no room to route to, so reach is a straight-line stand-in:

```
cost  = |facility column - shaft column| / WalkCellsPerTick + |facility floor - shaft entry floor| × ElevatorServiceFloorTicks     4 ticks a floor
reach = 1 - Smoothstep(ReachSoftStart × R, R, cost)     R is the bay's ReachTicks, or InputReachTicks for technicians
bay    = BayRepairPerDay × best bay reach               a bay's capacity is not charged for cars
tech   = min(TechRepairPerRoomDay × reach, what the office has left today after its rooms)
```

Fees, the outside multiple and the outside price level are the same as section 46. A finished repair takes `RepairWearRelief` off the car's wear.

**Alerts and inspector.** The alert panel (it floats, so nothing else moves) gains one row per broken room and per broken car, after the crowded landings and before the unhappy rooms, and a summary line "Out of order: N rooms, M elevator cars". A click goes to it. The elevator inspector shows each broken car's work left, what each source did yesterday and the bill, and a worn car's wear when it passes 40%.

**Measured (shipped numbers, seed 7, large sample tower, 60 days, no bay).** 10 cars: 4 breakdowns, none down at day 60, mean car wear 0.28. Untuned.

**Not built.** Fires; stuck or stopped cars; elevator wear raising shaft upkeep (section 10's `WearUpkeepFactor` is still for rooms only); a debug command to force a fault.

## 49. The parking garage and the parking fee as built (25 December 2026)

Save format 25: each entrance counts `PassedToday`, and `EconomyState.FeesOn` has a third switch. An older save keeps the switches it had and reads parking as off. Formats 22 to 24 came from other work (elevator wear, worker types, the shared kitchen).

**Design choices.**

- A garage is an entrance like the lobby (`Category = Entrance`, ground floor only), so everything that reads the entrance list sees it with no new rule: commuters pick the cheapest entrance for their route, visitors the best pairing of an entrance and a shop, and every extra entrance adds `VisitorConnectionBonus` to the visitor pool (section 16).
- What it brings that a lobby does not: a second door with its own throughput (12 a tick, against a lobby's 20 for five times the cost), and 600 more outside workers a day for the labour market (section 28). It has a fixed upkeep (15,000 a day), draws power, and makes a little noise (strength 0.4, radius 6). It has no tenant, no rent and no inside rooms, so it earns nothing on its own: its value is the labour and visitors it lets in, and the fee.
- The fee is per person, not a share of rent, because the people who pay are visitors and commuters, who belong to no room. It is a gate charge, `FeePerUse` (250) on the garage's definition, so a later transit station or docking port can charge its own.
- The cost of the fee is in people, not satisfaction: nobody in the tower is marked down. A charging garage keeps some of its pull away.

**Count and charge.** Every person who is let in through an entrance by the visitor system or by commuter trip generation adds one to that entrance's `PassedToday`. At the end of each day:

```
ParkingFee = sum over entrances of PassedToday × FeePerUse        (0 while the fee is off)
```

It is posted as `LedgerCategory.ParkingFee` (budget row "Income: parking fee", counted as income in `DaySettled`), then every count starts again from 0, fee on or off. A lobby has `FeePerUse` 0 and never pays.

**Deterrent.** While the fee is on, a garage's pull is scaled by `Welcome = 1 - ParkingFeeDeterrent` (0.15). It applies to the garage's `OutsideWorkerPool` in `LabourMarketModel`, and it counts for `Welcome` rather than 1 in the visitor connection term: `connections = 1 + VisitorConnectionBonus × (sum of Welcome - 1)`. The fee is therefore a real choice: at the shipped numbers a garage with the fee on brings 510 workers instead of 600, and a visitor pool a few percent lower, in return for 250 a head.

| Constant | Start |
|---|---|
| garage `ThroughputPerTick`, `OutsideWorkerPool`, `FeePerUse` | 12, 600, 250 |
| garage `BuildCost`, `BaseUpkeep` | 1,200,000, 15,000 a day |
| `ParkingFeeDeterrent` | 0.15 |

All untuned. **Switch:** the third tick box in the Management Levies & Fees window (section 45), shown once a room with a `FeePerUse` exists.

**Not built.** Cars as a kind of traffic, parking spaces with a limited number of bays, a fee that varies by hour, fees at a transit station or docking port, the people who leave being charged.

## 50. Worker types as built (25 December 2026)

From the outside economy spec (section 4.3a, "worker types") and milestone 3 step S3-03, where they were left out. Built on the coordinator's call; the types, which sector needs which, and every share are first guesses for the owner to change. Nothing is saved: the market is worked out each day by `BusinessSystem` into `DemandState.Skills`, and the save format does not change. (Sections 48 and 49 are taken by work in other threads.)

**Types.** `RoomDef.WorkerType`: `General`, `Trades`, `Technical`, `Professional`, `Research`.

| Type | Rooms whose jobs need it |
|---|---|
| General (anyone) | plain office, shops, civic rooms |
| Trades | construction |
| Technical | medical devices, vehicles, repair technicians |
| Professional | civil engineering, software and systems, marketing |
| Research | laboratory |

**Who has a skill.** Of the people who can come in from outside today (section 28's inbound: the outside pool after the cycle, capped by what the entrances carry), a fixed share has each skill. Of the working residents of a home, a share has each skill by the home's tier; the rest are general.

| Share with the skill | Outside | Tier 1 home | Tier 2 home | Tier 3 home |
|---|---|---|---|---|
| Trades | 0.30 | 0.45 | 0.20 | 0.05 |
| Technical | 0.20 | 0.20 | 0.30 | 0.20 |
| Professional | 0.20 | 0.10 | 0.30 | 0.45 |
| Research | 0.05 | 0.01 | 0.05 | 0.20 |

With one lobby (1,500 people outside) that is 450 tradespeople, 300 technicians, 300 professionals and 75 researchers from outside.

**The market, per skilled type k, each day.** Section 28 still decides how many jobs are filled, and by whom in total. This section decides how many of a type's jobs are done by someone who has the skill:

```
Jobs_k      = hired jobs in occupied rooms of type k
Worked_k    = Jobs_k × fill                                   fill is section 29's tower-wide fill
Residents_k = sum over homes of working residents × HomeSkillShare(k, tier)
Outside_k   = Inbound × OutsideSkillShare_k
Matched_k   = min(Worked_k, Residents_k + Outside_k)
Output_k    = lerp(UnskilledOutput, 1, Matched_k / Worked_k)   1 when no job of the type is worked
```

`UnskilledOutput` is 0.5: a job done by someone without the skill earns half. General jobs always have `Output` 1.

**Effect.** A business's revenue (section 29) is multiplied by its type's `Output`, alongside the cluster, the cycle and section 43's output factor; wages and supplies are unchanged, because the people still come to work. The same factor is in the full-staff margin, so a sector short of its workers sheds staff by section 29's hiring rule, 5% of its jobs a day down to its core staff, until the skilled people it has cover more of the jobs left. It never shuts from this alone. There is no cliff: each job beyond the skilled people available takes the same small step off.

So a tower with more than about six laboratories needs tier 3 homes for the researchers the outside does not have, and a tower of construction firms does well with plain homes. Demand (section 8) and the labour balances of section 28 are unchanged.

**Seen by the player.** The room inspector's business grid says which workers the room's jobs need and, when short, what it loses and which homes house them. The demand window lists, for each skilled type with jobs, the jobs against the residents and outside workers who have the skill.

**Measured.** A tower grown from nothing has 60, 73 to 74 and 89 to 91 rooms on days 3, 6 and 10, the same as before: a young tower's skilled jobs are well inside the outside shares. The grown tower at day 30 and day 60 (59 offices, seven of them laboratories) still nets 5.5M to 5.8M a day.

**Tests.** `WorkerTypeTests`: each sector's type; a few labs earn in full; more labs than researchers lose output step by step and never below the floor; tier 3 homes raise it; a short sector sheds staff and recovers; a load recomputes the same market.

**Not built.** Trips that follow who fills which job (section 28's gap stays); wages by type; residents preferring jobs that match their skill over outside jobs; an outside cycle per type; schools or training that raise a home's shares.

## 51. The shared kitchen as built (25 December 2026)

From the outside economy spec (the common grown-food kitchen, a common service every sector can use) and milestone 3 step S3-03, where it was left for when food is a good. Built on the coordinator's call; every number is a first guess. Save format 24: `RoomState.MealsYesterday` (format 23 is kept for work in another thread).

**Staff meals.** Every business (a room with `RevenuePerStaff`) already buys its staff's meals outside, inside its supplies of section 29: `CateringOutsidePerStaff` (300) a staffed job a day. Nothing changes for a business with no kitchen in reach.

**The kitchen** (`room.kitchen`, a tower room with no tenant: 5 wide, 1.2M, 20,000 a day fixed upkeep, `MealsPerDay` 400, a food shelf of 120). Each day, in `BusinessSystem`:

```
kitchen of a business = the kitchen with the best reach to it (section 30's reach, by passenger route)
asked_j     = sum over its businesses of Staffed × reach
capacity_j  = MealsPerDay × StockFactor                      StockFactor: section 34, full until the shelf is thin
Catered_i   = reach × min(1, capacity_j / asked_j)           the kitchen's meals are shared in proportion
Meals_j     = min(asked_j, capacity_j)                        kept as MealsYesterday

business:  Supplies −= Staffed × Catered × (CateringOutsidePerStaff − CateringInsidePerStaff)
tower:     + Staffed × Catered × CateringInsidePerStaff       on the ledger line GoodsSales ("Income: goods and meals sold")
```

`CateringInsidePerStaff` is 240. The saving is also in the business's full-staff margin, so fed businesses hire a little more readily.

**Food.** The kitchen is built with a full shelf and uses `GoodsPerHour × Meals / MealsPerDay` units an hour (`GoodsPerHour` 4, so 96 units a day when it cooks all 400 meals, about a quarter of a unit a meal). It reorders like a shop: from a shelf of food in the tower first (section 47), else from outside. The tower pays for its deliveries on `FacilitySupplies` ("Clinic and kitchen supplies"). For food from the tower's own hydroponics bay the same amount comes back as the bay's sales, so the tower pays itself. Its food spoils at 5% a day and what it uses leaves waste. Thin on food it cooks fewer meals in proportion; with none it cooks none, and the businesses buy outside again with no other effect.

**Measured.** With food bought outside: under 8 offices (96 jobs) a kitchen nets about −3,000 a day after food and upkeep; under 36 offices (432 jobs) about +52,000 a day, paying back its 1.2M in about 23 days. A tower grown from nothing is unchanged on days 3, 6 and 10 (the test bot builds no kitchen).

**Tests.** `KitchenTests`: nothing changes without a kitchen; a kitchen in reach feeds staff, the business saves and the tower is paid; meals are shared when too many ask and fall with thin food; the bay's food makes the tower pay itself; the size at which it pays; save and older saves.

**Not built.** Meals for residents or shop staff; satisfaction from being fed; a kitchen run by a tenant; the other common services of the spec (fabrication, data links, brokerage).

## 52. Solvency as built: warning, receivership and recovery (milestone 4 step S4-01; 25 December 2026)

Section 13 was the outline. The owner ruled on 25 December 2026 that a game is lost only in scenarios; the sandbox gets a forced loan and a way back. This is what is built. The numbers are first guesses, not yet tuned in play.

Settled once a day, after everything else is posted (`SolvencyModel.Settle`, called from the economy run). State is `Economy.Solvency`.

```
DebtLimit = DebtLimitBase + DebtLimitPerCell × builtCells

Solvent      -> Warning       Balance < 0
Warning      -> Solvent       Balance >= SolvencyRecoverBalance                 (a cushion above zero, so it does not flicker)
Warning:     a day with Balance < -DebtLimit adds one to DaysOverLimit; a day inside the limit takes one off (never below 0)
Warning      -> Receivership  DaysOverLimit reaches InsolvencyGraceDays
Receivership -> Solvent       Loan is repaid and Balance >= SolvencyRecoverBalance
Receivership -> (term failed) TermDay reaches ReceivershipTermDays with the loan unpaid
```

**Warning.** Nothing is restricted. Debt costs `DebtInterestPerDay` as before. The alert panel says the tower is in debt, gives the debt limit, and once the debt is past the limit counts down the days to receivership. The count falls by one for each day back inside the limit instead of clearing, so one good day does not reset a tower that is sinking, and one bad day does not undo a recovery.

**Entering receivership.** The lender lends `SolvencyRecoverBalance - Balance`: the debt is cleared and the tower is left with the cushion. The loan is posted on its own ledger line, `Loan` (lent positive, repaid negative), which is not income.

**In receivership, each day:**

```
interest   = Loan × LoanInterestPerDay × (1 + LoanInterestStep × FailedTerms)        posted on Interest; ordinary debt interest is not charged as well
if Balance < 0:                       Loan += -Balance, Balance = 0                 the lender covers the day's shortfall
else if Balance > SolvencyRecoverBalance:  repay min(Loan, Balance - SolvencyRecoverBalance)
```

So everything the tower earns above the cushion goes to the loan, and the tower leaves receivership by earning, not by waiting. Building is limited: the cost of everything built in a day may not pass `ReceivershipSpendPerDay` (reject reason `Receivership`), which is about one ordinary room a day. Demolishing, rents, levies, fees and schedules are all still the player's. `TowerSim.CanSpend(cost)` is the one check every build rule uses.

**When a term runs out** with the loan unpaid, `FailedTerms` goes up by one and what happens next is one switch, `Solvency.FailureEnds`:

- `false` (a sandbox, the default): the term starts again and the loan costs more by `LoanInterestStep` for each failed term. The tower is never closed and the player can always act. `FailedTerms` returns to zero when the tower is solvent again.
- `true` (to be set by a scenario, step S4-08): the status becomes `Failed`, every build is refused (reject reason `TowerClosed`), and nothing more is lent or charged. What the screen does with a failed scenario belongs to S4-08.

`SolvencyChanged {From, To, Loan, FailedTerms}` is raised on every change of status and on every failed term.

| Constant | Value | |
|---|---|---|
| `DebtLimitBase` | 3,000,000 | |
| `DebtLimitPerCell` | 10,000 | a 100-room tower of 4-wide rooms may owe about 7M |
| `InsolvencyGraceDays` | 7 | |
| `SolvencyRecoverBalance` | 500,000 | the cushion |
| `ReceivershipSpendPerDay` | 700,000 | |
| `ReceivershipTermDays` | 30 | |
| `LoanInterestPerDay` | 0.004 | twice ordinary debt interest |
| `LoanInterestStep` | 0.5 | each failed term adds half the base rate |

**Save format 26.** `Economy.Solvency` and the `Loan` ledger line. An older save reads as solvent with no loan.

**Measured.** A tower grown from nothing by the building bot is unchanged at days 3, 6 and 10 (60, 74 and 91 to 93 rooms): the bot cannot build into debt, and a warning restricts nothing.

**Also fixed here.** The outside repair crew's price read the outside-economy readout, which is not saved and is filled later in the day's run, so on the first day after a load it was priced as if the cycle were level and a loaded game ran apart from the saved one by a few hundred in repairs. The breakdown run now works the cycle out itself.

**Not built.** A recovery target beyond repaying the loan; selling rooms back for cash; a choice of lenders; the failed-scenario screen (S4-08). The player cannot yet take a loan by choice.

## 53. Research points and the tech tree as built (milestone 4 step S4-02; 25 December 2026)

The owner ruled on 25 December 2026 that research comes from the laboratories, and that unlocks only add to what a new tower can do in its first ten days. So the tree as built holds only what was already held back (section 25); every room a new tower could build before, it can still build. Which rooms move behind research is step S4-03 and waits on the owner's choice of what a new tower starts with.

**Earning points.** In the daily business run, for each let room with `ResearchPerStaff` above zero:

```
research(room) = staffed × ResearchPerStaff × SkillOutput
Research.PerDay = Σ research(room);  Research.Points += PerDay;  Research.Earned += PerDay
```

`staffed` is the jobs actually worked (zero while the room is out of order) and `SkillOutput` is the worker-type factor of section 50, `UnskilledOutput` (0.5) to 1. Laboratories need research workers, who come mostly from tier 3 homes, so a tower that wants research quickly has to house or attract them. Only the laboratory (`room.lab`) researches today: `ResearchPerStaff` 1, so a fully staffed, fully skilled laboratory of 12 earns 12 points a day and one staffed by people without the skill earns 6. The laboratory keeps its revenue, rent and levy; research is on top.

**Spending points.** A tech node (`TechNodeDef`: `Id`, `Title`, `Summary`, `ResearchCost`, `Prerequisites`, `Unlocks`) is bought with the `Research` command:

```
refused UnknownTarget      no such node
refused InvalidValue       already researched
refused Locked             a prerequisite is not researched
refused NotEnoughResearch  Points < ResearchCost
else   Points -= ResearchCost; Unlocked gains the node's id and every id in its Unlocks
```

A room or a transport is held back by naming an unlock id in `UnlockId`; nothing else changes for it. `TechResearched {TechId, Cost}` is raised.

| Node | Cost | Needs | Grants |
|---|---|---|---|
| `tech.destination_control` Destination control | 80 | nothing | `unlock.destination_control` |
| `tech.express_elevator` Express elevator | 300 | destination control | `unlock.express_elevator` |

With four laboratories and nothing else done for them, the whole tree takes between 5 and 60 days (a test holds it there). The costs are first guesses.

**Data.** Nodes are blueprints like rooms: `TestBlueprints.Tech()` gives the structure, `Assets/Data/Csv/Tech.csv` the title, summary and cost, `Assets/Data/Tech/*.asset` the baked assets, listed in the catalog's `Tech`. The validator refuses a duplicate or wrongly prefixed id, a negative cost, an unknown prerequisite, prerequisites that lead back to the node, and a transport held for an unlock no node grants. A blueprint set with no tree is still valid (tests that build their own sets).

**Screens.** "Research" in the top bar opens a window with the points held, the points earned a day, and each node: cost, what it gives, what it still needs or how many days short it is, and a button. A laboratory's inspector shows the points it earned.

**Save format 27.** `TowerState.Research {Points, PerDay, Earned}`. An older save has no points and keeps what it had unlocked.

**Measured.** A tower grown from nothing is unchanged at days 3, 6 and 10 (60, 74, 91 to 93 rooms): nothing was taken away, so the opening cannot be slower.

**Not built.** Tower conditions on nodes and the first gated rooms (S4-03); a dedicated research room; policies as nodes (S4-04); a capstone; drawing the tree as a tree (the window is a list).

## 54. Starting rooms, rooms earned through research, and tower conditions as built (milestone 4 step S4-03; 25 December 2026)

The owner ruled on 25 December 2026 what a new tower can build from its first day; everything else is earned through research. The earlier rulings still hold: research comes from the laboratories, and days 3 to 10 must not get slower.

**A new tower starts with** (no `UnlockId`): lobby, stairs, elevator, plain office, apartment, food counter, provisions shop, the construction, civil engineering and software offices, the laboratory, loading dock, maintenance bay, power plant and water plant. Those are the owner's list. Placed with them because a tower cannot be run without them or they are part of the same basic kit (the placement is the builder's, to be changed if the owner prefers): sky lobby (tall towers are refused without one), security post (offices and homes need its cover), storage and sanitation (the basics of goods and waste beside the dock), service elevator (the plain goods shaft) and escalator (a wider flight of stairs).

**Earned through research:**

| Node | Cost | Needs first | The tower must have | Opens |
|---|---|---|---|---|
| `tech.leisure` Leisure rooms | 30 | | | lounge, garden |
| `tech.repair_services` Repair services | 40 | | | repair technicians' office |
| `tech.health` Health care | 60 | | 60 residents | clinic, pharmacy |
| `tech.growing` Growing bay | 60 | | 4 let shops | growing bay |
| `tech.parking` Parking garage | 60 | | 90 residents | parking garage |
| `tech.kitchen` Shared kitchen | 80 | growing bay | | shared kitchen |
| `tech.marketing` Marketing offices | 80 | | 12 staff in software | marketing office |
| `tech.freight_elevator` Freight elevator | 100 | | | freight elevator |
| `tech.medical_devices` Medical device makers | 150 | health care | 12 staff in laboratories | medical devices office |
| `tech.vehicles` Vehicle makers | 200 | marketing, freight elevator | 12 staff in marketing | vehicle office |
| `tech.destination_control` | 80 | | | destination control (section 25) |
| `tech.express_elevator` | 300 | destination control | | express elevator |

1,240 points in all. The conditions follow what each room needs to be worth building: care needs residents, a growing bay needs shops to sell to, and each sector office needs the sector it buys from to be at work.

**Rules.**

```
PlaceRoom / PlaceTransport   refused Locked when the blueprint's UnlockId is not held
Research                     refused ConditionNotMet when any condition's metric is below its Value (after the prerequisite and before the points check)

Residents              = Σ OccupantCapacity over let homes
SectorStaff(sector)    = Σ Headcount over let businesses of that sector
Shops                  = let commercial rooms
```

A condition is checked when the node is bought, not afterwards: a tower that later shrinks keeps what it researched. Rooms already built are never taken away by a lock.

**Who starts with what.** `SimSettings.ResearchStart` is true for a new game (set by the world's start-up) and the tower then holds nothing. Everywhere else it is false, and the tower is handed every room and transport that research now gates, with the nodes that grant them marked researched (`ResearchRoster.GrantRooms`): sample towers, test towers, and any save older than format 28, so **a tower from an existing save keeps every room it could build**. Destination control and the express elevator were held before the tree existed and are never handed out this way. The debug console's "Unlock all research" and **Game > Debug > Unlock Research Items** grant the whole tree.

**Pacing, measured** with the building bot on a new tower, two seeds, against the same bot with everything open. The bot buys each node as soon as it can.

| Rooms at day | 3 | 6 | 10 | 20 |
|---|---|---|---|---|
| Everything open | 63 | 76 | 96 | 134 |
| Starts on research | 65 | 76 | 96 | 134 |

That is with the goods rooms left out of both. With them, the research tower has 62, 71 and 88 to 89 rooms against 60, 74 and 91 to 93, because having fewer kinds of shop it reaches eight shops sooner and so buys its dock, storage and growing bay sooner; both stand at 130 to 131 by day 20. Income a day at day 10 is about 3% lower on research without goods rooms (fewer sector kinds to cluster and buy from each other). So the opening is no slower in rooms and slightly lower in income; the first node opens in about a week with one laboratory, and the bot finishes the tree inside 30 days.

**Save format 28.** No new fields; the number marks which saves are handed the rooms.

**Validation.** As well as section 53's checks: a room held for an unlock no node grants, a condition with no value or a sector condition with no sector, and a tree where no starting room earns research points.

**Not built.** Conditions on a freight route or on money; showing locked rooms greyed in the build menu (they say "Locked" in their description); the tree drawn as a tree; a start option in the game for "everything open" (the setting exists, the menu does not).

## 55. Policies as built (milestone 4 step S4-04; 25 December 2026)

**Changed by section 67 (26 December 2026):** rent control's numbers.

A policy is a switch with a cost every day it is on and one effect on a number these formulas already name. **Which policies to build is the owner's choice 11 in Sprint4.md and is not ruled yet.** These four are the coordinator's pick so that work could go on; each is one enum value, a pair of constants and a few lines, so the list is easy to change. All are off in a new tower and in an older save. The switches are in the Levies & Fees window under "Policies"; costs are paid on the `Policies` ledger line.

| Policy | Costs each day | Changes |
|---|---|---|
| Free transit passes | `FreeTransitFarePerCommuter` (60) × (outside workers employed here + residents working outside) | Outside worker pool and outside job pool × (1 + `FreeTransitPoolGain` 0.25), before the cycle and the entrances' limit (section 28) |
| Recycling | `RecyclingCostPerRoom` (60) × let rooms | Waste from goods used × (1 − `RecyclingWasteCut` 0.4) (section 37). Waste from spoiled goods is not changed |
| Training grant | `TrainingCostPerWorker` (500) × working residents | Every skilled share of homes (section 50) × (1 + `TrainingSkillGain` 0.5), scaled back together where that would make more skilled residents than residents |
| Rent control | Nothing paid out: home rent × `RentControlCut` (0.15) is not taken | Homes are charged slider × (1 − cut) everywhere the charged rent is used (rent, the rent satisfaction factor, the rent demand term), and demand for homes gains `RentControlDemand` (0.15) on its rent term |

`Economy.PolicyCost` holds what each cost at the last daily run (for rent control, the rent not taken) so the window can show it. Costs use the day's labour market, worked out earlier in the same daily run.

**Superseded for free transit by section 57:** the transit station now exists and the policy acts on it alone. The rest of this paragraph and the free transit rows of the tables describe what was built before it.

**There is no transit station yet** (step S4-06), so "free transit" has no room to act on. It is built as a fare subsidy on the commute through whatever entrances the tower has, which is real today: it widens the pools section 28 already has. When the station exists the policy should move to it (free rides through the station, with the station's own capacity and fee), and the name should follow.

**Measured** on a tower grown for 20 days by the building bot (136 rooms, every room let, every job filled from outside, demand already near its ceiling), each policy switched on in a copy and left 20 days with nothing built, against 5.82M net a day with none:

| Policy | Cost a day | Net a day | What moved |
|---|---|---|---|
| Free transit | 37k | −37k | office demand 0.81 to 0.85; no job was vacant, so nothing more was filled |
| Recycling | 7k | −6k | waste fee 9k to 8k a day |
| Training grant | 8k | −8k | nothing visible: this tower is staffed from outside and has few working residents |
| Rent control | 381k not taken | −375k | home demand 0.92 to 0.94 |

So on a full, healthy tower every policy is a cost, as it should be: each is worth its price only where its problem exists (jobs nobody comes to fill, a tower of homes short of skilled residents, heavy use of goods, homes nobody wants). That is the intended shape, but it has not been tuned in play, and rent control in particular looks dear for what it gives. The numbers are first guesses.

**Save format 29.** `Economy.PoliciesOn`, `Economy.PolicyCost`, the `Policies` ledger line.

**Not built.** Policies as blueprints with a list of modifiers (DataSchemas 1.6); policies gated by research; an industry subsidy by sector; a policy's effect shown in the inspector of each room it touches (the window shows the tower-wide figure).

**Changed at the close of milestone 4 (S4-10).** `TrainingCostPerWorker` was 80. On a full tower with homes beside their work the grant then earned more than it cost (51k a day on the 180-room tower of Sprint4.md, "Closing milestone 4"), because skilled residents raise the rent of homes near matching work (section 59). At 500 it is a small net cost where jobs are already filled, and pays where skilled jobs go unfilled. The measured table above is from before the change.

## 56. Sector focus as built (milestone 4 step S4-05; 25 December 2026)

**Changed by section 67 (26 December 2026):** what a focus gives.

The tower can lead with one sector. **How hard the focus locks in is the owner's choice 6 in Sprint4.md and is not ruled yet.** This is option A, the soft commitment, on the coordinator's pick so that work could go on. It is three constants and a few lines in `BusinessSystem`, so it is easy to change.

- `Economy.Focus = {Sector, Days}`. `Command.SetFocus(sector)` sets it; `None` clears it. Choosing the focus the tower already has changes nothing. **Any other choice sets `Days` to 0**, including going back to an earlier focus.
- Each daily run in which at least one business of the focused sector had staff at work adds one to `Days`, up to `FocusRampDays` (30). A day without one adds nothing and takes nothing away.
- `bonus = FocusBonusMax (0.2) × smoothstep(0, FocusRampDays, Days)`. No cliff: nothing on the first day, half at day 15, all of it at day 30.
- Revenue of a sector business (section 30) is multiplied by `1 + gain`, where `gain` is
  - `bonus` for the focused sector,
  - `bonus × FocusLinkedShare (0.5)` for the sector the focused one buys its input from (construction buys from civil engineering, and so on),
  - `−bonus × FocusOtherCut (0.25)` for every other sector. This is the price: at full focus the others earn 5% less.
  - Rooms with no sector (plain offices, shops) are not touched.
- The tower gains through the levy on that revenue and through hiring, since margin moves with revenue (section 29). `BusinessDay.Focus` holds the gain and the inspector shows it as its own line with the reason, on the rooms that lose as well as those that gain.
- The choice is in the Levies & Fees window under "Sector focus": a button for each sector the tower has, the day count, the bonus now and at full, and what the other sectors lose.

**Measured** on the same grown tower as section 55 (136 rooms, six or seven offices of each of seven sectors), each focus kept 40 days against none: the levy moves between −1% and +1% and net income by under 0.3% either way. On an evenly mixed tower focus is close to a wash, which is intended: it pays in proportion to how much of the tower is the focused chain. In the scripted tower of `FocusTests` (two offices each of a three-sector chain) the focused sector earns over 16% more and its supplier over 8% more than in the unfocused copy, and the sector outside the chain earns less. A focus changed at day 20 holds 0.148 of bonus at day 40 where the kept one holds 0.2. Not tuned in play; the numbers are first guesses.

**Save format 30.** `Economy.Focus`.

**Not built.** A hard choice at the start of a game (option B); focus changing which workers arrive or what research costs; a focus bonus on the goods a sector makes; a cool-down on changing.

## 57. The transit station as built (milestone 4 step S4-06, first half; 25 December 2026)

`room.transit_station` is an entrance on the ground floor, or on any basement level as a subway stop (owner's request, 26 December 2026; the blueprint rule is `MaxFloor` 0, and the plate rule still asks for floor on the level above from -2 down). Nothing else differs underground: same cost, pools, trains and fare. The docking port, the other half of S4-06, is not built.

| | Lobby | Parking garage | Transit station |
|---|---|---|---|
| Build cost | 0.5M | 1.2M | 6M |
| Upkeep a day, fixed | 5k | 15k | 70k |
| Outside workers in reach (section 28) | 1,500 | 600 | 3,000 |
| Outside jobs in reach | 500 | 0 | 1,500 |
| People through, per tick | 20 | 12 | 24, as a train of 240 every 10 ticks |
| Charge on each person in | none | parking fee 250 if switched on | fare 40, always |

- **Trains.** `ArrivalEveryTicks` (10): the station's throughput for a tick is `ThroughputPerTick × ArrivalEveryTicks` on every tenth tick of the clock and 0 between. People bound for a room wait outside until a train and then come in together, so elevators near a station see a surge every ten minutes. The hourly total and the commute capacity of section 28 are unchanged. It is a function of the clock, so nothing is saved for it.
- **Fare.** `FarePerUse` (40) × everyone who came in through the station today (workers and visitors; the same count the parking fee uses, section 49), posted on the new `TransitFares` ledger line at the daily run.
- **Which door.** As for every entrance, a person uses the entrance with the cheapest route to their room (nothing new). A station at the far end of the ground floor from the elevators carries few people and earns few fares, while still widening the pools.
- **Research.** Behind `tech.transit`: 150 points and 90 residents. Existing saves and towers not started on research have it, as with every gated room (section 54).
- **Noise** 0.6 over 8 cells; power demand 6.

**Free transit moves onto the station** (it replaces the fare subsidy of section 55, and `FreeTransitFarePerCommuter` is gone). With the policy on, for each entrance that has a fare:
- the fare is not taken. The fares given up are `Economy.PolicyCost[FreeTransit]`; nothing is posted on the `Policies` line, as with rent control;
- its outside worker pool, its outside job pool and its part of the visitor connection (section 49) are × (1 + `FreeTransitPoolGain` 0.25).

With no station the policy does nothing and costs nothing, and the window says so.

**Measured** by adding a station at the first free stretch of ground to towers grown 6 and 20 days by the building bot, then 20 days with nothing built:

| Tower | Net a day without | With a station | With free transit too | What moved |
|---|---|---|---|---|
| 76 rooms (day 6) | 3.15M | 3.10M | 3.10M | outside workers in reach 1,700 to 5,100 (6,000 free); visitors a day 77 to 96 (101); office demand 0.89 to 0.93 |
| 136 rooms (day 20) | 5.82M | 5.78M | 5.78M | outside workers in reach 1,260 to 3,790 (4,420); visitors 147 to 184 (193); office demand 0.81 to 0.91 |

On a tower that builds nothing more, the station is a cost of about 40k to 50k a day: its upkeep less what the extra visitors bring. These towers had no vacant jobs, so the wider pool filled nothing, and the bot put the station at the far end of the ground floor, where almost nobody's cheapest way in is the station, so fares were about 1k a day. Its worth is headroom: the day-20 tower was already using half the workers its lobby could reach. In `TransitTests` a four-office tower with a station nets less than the same tower without, keeps every tenant, and earns as before once the station is demolished: a cash problem, not a spiral. Not tuned in play; the numbers are first guesses. The fare in particular is small beside the upkeep.

**Save format 31.** The `TransitFares` ledger line. `RoomDef.FarePerUse`, `RoomDef.ArrivalEveryTicks`.

**Not built.** The docking port. A timetable the player sets, trains that are full or late, a fare slider, residents leaving through the station counted for the fare, a picture of the station (it draws as a plain room until the art is done), an alert when a train's surge overwhelms the elevators (the existing queue alerts cover it).

## 58. Homes for each worker type, and where each type prefers to live, as built (milestone 4 step S4-06b; 25 December 2026)

The owner's words, 25 December 2026: "housing types and services for the different residents should go in together in the same phase and build out", and "I'd like to envision a tower where there are clusters of housing and workplaces aligned to the resident type". The home types follow that. **What each type wants and how far it will go are the coordinator's suggestions, not the owner's rulings**, and every number is a first guess; all of them are rows of `Balance.csv` and `Rooms.csv`. Nothing is saved: who lives in a home is worked out from the layout each day, and the save format does not change. (Section 59 is the second part of this work; 60 and 61 are unused; section 62 is the docking port's.)

**The homes.** `RoomDef.HousesType` and `RoomDef.HousesShare`: the type a home is built for, and the share of its working residents who have that skill at tenant tier 3. All five are open from a new tower's first day.

| Home | Cells | Occupants | Rent a day | Built for | Share at tier 3 | Top tenant tier |
|---|---|---|---|---|---|---|
| Crew quarters | 2 | 3 | 21,000 | Trades | 0.8 | 2 |
| Technician's studio | 3 | 3 | 34,000 | Technical | 0.7 | 3 |
| Apartment (as before; rent 38,000 from section 67) | 3 | 3 | 36,000 | nobody: mixed, by tier (section 50) | | 3 |
| Professional suite | 4 | 4 | 60,000 | Professional | 0.7 | 3 |
| Research residence | 5 | 5 | 80,000 | Research | 0.6 | 3 |

A home built for a type reaches 0.6, 0.8 and 1 of its share at tenant tiers 1, 2 and 3 (`TypedHomeTierShare`). The finer homes mind noise more and weigh quiet and height more in their desirability; crew quarters mind it least and weigh access most.

**What each type wants** (`ResidentWants_<Type>`, one weight per want, each row adding up to 1) **and how far it will go** (`ResidentReach_<Type>`, in ticks of route cost without queue waits):

| Want | Trades | Technical | Professional | Research | Score, 0 to 1 |
|---|---|---|---|---|---|
| Quiet | 0 | 0.10 | 0.10 | 0.25 | the home's quiet score (section 5) |
| Height | 0 | 0 | 0.10 | 0.15 | the home's height score |
| A quick way out | 0.20 | 0.10 | 0.15 | 0 | the home's access score: the route to the nearest entrance |
| Low rent | 0.30 | 0.15 | 0 | 0 | 1 at 6,000 a day per occupant or less, 0 at 24,000 or more |
| Work nearby | 0.25 | 0.35 | 0.25 | 0.30 | nearness of the nearest let workplace whose jobs need the type |
| A clinic | 0.05 | 0.05 | 0.05 | 0.10 | the home's medical coverage (section 21) |
| A garden | 0 | 0.05 | 0.05 | 0.10 | the home's amenity score |
| Shops nearby | 0.10 | 0.10 | 0.15 | 0.05 | nearness of the nearest food counter or provisions shop |
| A lounge nearby | 0.10 | 0.10 | 0.15 | 0.05 | nearness of the nearest leisure room |
| **Reach, ticks** | **45** | **18** | **24** | **12** | |

```
Near(cost, k)  = 1 - smoothstep(ResidentReachSoftStart × Reach_k, Reach_k, cost)        soft start 0.25
Fit_k(home)    = the weighted mean of the scores, by type k's weights:
                 quiet, height, way out and low rent always count;
                 work nearby counts for every home once the tower has a let workplace that needs type k;
                 clinic, garden, shops and lounge count only where they raise the mean
Factor_k       = lerp(ResidentFitLow, ResidentFitHigh, Fit_k)                             0.5 to 1.25

A home built for type m, at tenant tier t:
  Share_m      = min(1, HousesShare × TypedHomeTierShare(t) × Factor_m × trained)
  Share_k      = HomeSkillShare(k, t) × Factor_k × trained × (1 - Share_m)                for the other types
A mixed home:
  Share_k      = HomeSkillShare(k, t) × Factor_k × trained
If the shares add up to more than 1 they are scaled down to 1. The rest of the working residents are general.
```

`trained` is the training grant's factor (section 55). `Residents_k` of section 50 is now the sum over homes of working residents × `Share_k`; the rest of section 50 is unchanged.

**Work nearby always counts.** Once the tower has a workplace for a type, every home is scored on how near it is: a home far from the laboratories suits researchers less than it did, and one beside them more. This is what makes a cluster worth building. Before the tower has such a workplace the want is left out, and nothing is lost.

**The services, only where they raise it.** Clinic, garden, shops and lounge are taken best first while the next one is above the mean so far, which is the highest mean any choice of them gives. So each can lift a home and can never lower one, the same rule the owner agreed for desirability (section 19), and a tower is not marked down for a clinic or lounge it has not researched. A want the tower does not offer at all is shown in the inspector as "none in the tower".

**Nearness.** For each list (workplaces of a type, shops, leisure rooms) a home looks at the three nearest by floors and cells apart and takes the best route among them, priced without queue waits (`FreeFlowRoutes`): how far apart the rooms are, not how busy the elevators were that minute. In the test towers a room four floors away by elevator is about 25 to 30 ticks off, so a researcher wants the laboratory on the same floor or the next, and a tradesperson will cross a third of a small tower.

**What this is for.** A cluster, homes of a type beside the workplaces that need it, houses more of that type, and a sector short of its people (section 50) earns more. Two research residences on the laboratories' floor have a fit of 0.79 and 39% researchers among their working residents; the same two seven floors up have 0.36 and 28% (test). Fifteen laboratories on three floors with eight homes on the two floors above them (one to four floors from a lab, so most are past a researcher's reach of the nearest):

| Homes above the labs | Resident researchers | From outside | Output | A lab's revenue a day | Research points a day |
|---|---|---|---|---|---|
| Eight apartments | 0.6 | 75 | 0.710 | 140,564 | 127.8 |
| Eight research residences | 9.1 | 75 | 0.734 | 145,281 | 132.1 |

That is a real gain and a modest one: a home holds three to five people and a laboratory twelve jobs, so it takes many homes to staff a sector from inside. **This weak lever is the main thing to tune**, by the homes' sizes, the factor's range or the outside shares.

**Existing towers.** With the rule on and with it off (`ResidentFitLow` and `ResidentFitHigh` both 1), the tower grown from nothing has the same 60, 73 and 89 rooms on days 3, 6 and 10 and the same income to the thousand through day 30, and the small and large sample towers the same rooms, people and income on days 10 and 30. Their skilled jobs are inside what the outside supplies, so output stays 1; only the mix of residents moves (tradespeople in the grown tower's homes, 0.45 of working residents without the rule, 0.50 with it on day 10; professionals in the large tower's homes, 0.10 without and 0.08 with). Nobody moves out because of this section: it changes who the residents are, not whether they stay.

**Seen by the player.** A home's inspector lists the share of each type among its working residents, what the home and tier alone would give, the factor, and for each type what the home has and what it would like. The build menu says who each home is for. A business short of its workers is told which home houses them.

**Tests.** `ResidentTests`: each home houses mostly its type and an apartment stays mixed; more at a higher tier; homes beside their workplaces beat the same homes far away; tradespeople go further than researchers; work nearby counts once offered, far or near; a clinic, garden, shop or lounge counts only where it raises the fit and the fit never falls; with the factor at 1 an apartment gives section 50's table exactly; the factor stays inside its two ends; laboratories earn more under research residences; a load recomputes the same shares and the state hash matches two days on.

**Not built.** Section 59 adds what a cluster pays and patience by home. Jobs are still counted tower-wide (section 28). Rent by type, households moving between homes, a school or university raising skills (S4-07), pictures for the four homes (drawn in another thread; they are plain rooms until then), an overlay of where each type lives.

## 59. Clusters that pay, and patience by home, as built (milestone 4 step S4-06b, second part; 25 December 2026)

**Changed by section 67 (26 December 2026):** which homes count toward a cluster.

Section 58 made a cluster house more of its type, which lifted a laboratory's revenue by a few per cent: hard to notice in play. This section makes a well-placed cluster clearly worth building. Asked for by the coordinator on the owner's wish for "clusters of housing and workplaces aligned to the resident type"; **the three effects and their sizes are first guesses, not the owner's rulings.** Each is a bonus over what a tower did before, never a penalty, so nothing here can empty a room. Nothing is saved and the save format does not change.

**A home near matching work pays more rent.**

```
NearWorkShare(home) = sum over skilled types k of Share_k × NearWork score_k        section 58's shares and scores
Rent charged        = BaseRent × tier × rent factor × (1 + NearWorkRentPremium × NearWorkShare)      premium 0.15
```

Only skilled work counts: a plain office or a shop takes anyone and is nobody's matching work. The premium is part of the home's rent, so rent control (section 55) cuts it with the rest.

**A workplace whose staff live nearby earns more.** Each home's skilled residents are counted as local staff of the nearest workplaces of their type, by how near each is (a resident counts once, shared among up to three).

```
LocalStaff(room) = sum over homes of working residents × Share_k × Near, split among the home's nearest workplaces of type k
Local            = LocalStaffBonus × clamp01(LocalStaff / (jobs worked × LocalStaffFullShare))       bonus 0.2, full at 0.25
Revenue and research points of the room are multiplied by 1 + Local
```

This is how residents favour a matching job near home: the people who live within reach are the ones the room gets the most from. Who fills how many jobs is still section 28's tower-wide count.

**Patience by home.** `RoomDef.DistancePatience` stretches the trip lengths a home's residents accept (the comfortable and the longest trip of section 7) and the distance over which a shop pulls them (`ShopTripScale`): crew quarters 1.5, professional suite 1.2, technician's studio 1.1, apartment and research residence 1. It is read as never below 1. It goes by the home and not by who is living in it that day, so it needs nothing saved and a loaded tower behaves exactly as one that never stopped.

**Measured.** Twelve laboratories and twelve homes on six floors, all let, tenant tier 2, second day:

| Layout | Rent a day | Levy a day | A lab's revenue | Research points |
|---|---|---|---|---|
| Apartments, labs below and homes above | 1,324,831 | 87,712 | 146,186 | 106.3 |
| Apartments, two labs and two homes a floor | 1,329,513 | 88,426 | 147,289 | 107.2 |
| Research residences, labs below and homes above | 2,064,654 | 92,933 | 154,789 | 112.7 |
| Research residences, two labs and two homes a floor | 2,164,539 | 107,603 | 177,494 | 130.4 |

So the cluster against the same rooms kept apart: rent up 4.8%, levy up 16%, a lab's revenue up 15% and research up 16%; against apartments kept apart, a lab earns 21% more and research is up 23%. (These labs still lose money: twelve are more than one lobby's researchers can staff, which is section 50's shortage and not this section's.)

**Existing towers.** The small and large sample towers have no skilled workplaces, so their rooms, people and income are the same to the thousand on days 10 and 30, with every home an apartment whose patience is 1. The tower grown from nothing, which has sector offices among its homes by chance, earns more: income 2,175k against 2,076k on day 3, 3,485k against 3,240k on day 10 and 6,206k against 5,732k on day 30 (5 to 8% up), with 61, 75 and 92 rooms on days 3, 6 and 10 against 60, 73 and 89. Nothing empties. **The opening is a little faster, which is the direction the owner asked for, but it is extra income a tower gets without planning for it**, and the premium or the bonus may want trimming once clusters are built on purpose.

**Seen by the player.** A business's inspector has a "Staff living nearby" line with the count and what full marks take. A home's inspector shows its rent premium and, for a home with patience, how much further its residents will go.

**Tests.** `ResidentTests`: a home beside matching work pays the premium and one far away the usual rent, and the ledger has it; a workplace with staff nearby earns more, never past the bonus, and a resident counts once; a tower with no skilled workplaces ends three days with the same money and the same state hash as with all of this switched off; crew quarters are pulled harder by a far shop and mind a long trip less; a cluster of labs and research residences earns clearly more than the same rooms apart.

**Not built.** Patience below 1 (researchers who will not put up with a long trip): it would lower satisfaction in rooms that are fine today, and wants the owner's word. Jobs assigned by nearness inside section 28. A bonus for general staff living near plain offices. An overlay showing clusters.

## 62. The docking port as built (milestone 4 step S4-06, second half; 25 December 2026)

(Sections 58 to 61 are kept for the housing work in another thread.)

**How deep the docking port goes is the owner's choice 8 in Sprint4.md (OD-10) and is not ruled yet.** This is option A, an entrance and a trade point high in the tower and nothing more, on the coordinator's pick so that work could go on. It is one room row and one multiplier, so it is easy to change or extend.

`room.docking_port` is an entrance (section 28) and a goods dock (section 34) in one room, placed on floor 10 or higher.

| | Value |
|---|---|
| Build cost, upkeep | 15M; 150k a day, fixed |
| Floors | 10 and up (`PlacementRules.MinFloor`, `MinFloor` 10) |
| Outside workers and outside jobs in reach | 600 and 600 |
| People through | 4 a tick, as a shuttle of 120 every 30 ticks (`ArrivalEveryTicks`, section 57) |
| Landing fee | `FarePerUse` 150 on each person in, on the same ledger line as transit fares |
| Goods | `FreightPerHour` 20 carts, in and out, like a loading dock |
| Exports | `ExportFeeBonus` 1: goods that leave through it earn the handling fee of section 43 × (1 + bonus), so double |
| Noise, power | 0.8 over 10 cells; 10 |
| Research | `tech.docking_port`: 400 points, after the transit station and the freight elevator |

- **A second way in at the top.** Everyone uses the entrance with the cheapest route to their room, and porters and makers the nearest dock by freight route (both as before). So rooms near the port fill and empty through it, and the elevators below carry less of the upper tower.
- **Free transit** (section 57) covers the landing fee as it does the station's fare: the fee is given up and the port's reach widens.
- Nothing is saved for it, so the save format does not change.

**Measured** on the building bot's 136-room tower (seven sectors, makers that export) with one more floor added on top, with and without a port on that floor, 20 days with nothing built:

| | Without | With the port |
|---|---|---|
| Net a day | 5.76M to 5.85M | 7k to 19k more |
| Landing fees a day | 0 | 26k to 32k |
| Export fees a day | 111k to 155k | 177k to 229k |
| Average trip, rooms on floors 10 and up | 19.7 to 20.5 minutes | 16.4 to 17.2 |
| Average trip, rooms below | 16.8 | 16.8 to 17.0 |
| Visitors a day | 128 to 150 | 160 to 188 |
| Office demand | 0.80 to 0.82 | 0.85 to 0.86 |

So on a full tower that exports, the port just about pays its 150k a day and takes three to four minutes off every trip to the upper floors. In `DockTests`, a tower of four offices with a port loses most of the port's upkeep each day, keeps every tenant, and earns as before once the port is demolished: built too early it is a visible cash problem and not a spiral. Not tuned in play; the numbers are first guesses.

**Not built.** Off-map contracts and a second play space (options B and C of choice 8); goods that can only be bought or sold through the port; shuttles that are full or late; a picture of the port (it draws as a plain room until the art is done); a limit of one port per tower.

## 63. The trade school and the university as built (milestone 4 step S4-07; 25 December 2026)

**Changed by section 67 (26 December 2026):** the university's numbers.

Rooms the tower runs, costly whatever their use, that raise the skills of residents who live close by. They build on sections 58 and 59: a place of learning belongs inside a cluster of homes of the types it teaches. Asked for by the coordinator from the roadmap; **every number is a first guess, not the owner's ruling.** The transit depot of the roadmap's list is left out, since the transit station (section 57) covers it. Nothing is saved: it is worked out from the layout each day, and the save format does not change.

| | Trade school | University |
|---|---|---|
| Cells, build cost | 6; 4M | 12; 14M |
| Upkeep a day, fixed | 60k | 150k |
| Teaches (`Teaches`) | trades and technical | professional and research |
| Gain at full service (`TeachGain`) | 0.5 | 0.6 |
| Places (`StudentCapacity`), in working residents | 60 | 80 |
| Reach (`ReachTicks`), in ticks of route cost without queue waits | 36 | 30 |
| Rent premium of a fully served home (`TeachRentPremium`) | 0.15 | 0.2 |
| Research of laboratories in reach (`ResearchGain`), for up to `ResearchStaffServed` staff | none | 0.4, 96 staff |
| Research | `tech.school`: 80 points, 60 residents | `tech.university`: 250 points, after the school, 24 laboratory staff |

```
Reach(room, home)   = 1 - smoothstep(ResidentReachSoftStart × ReachTicks, ReachTicks, route cost)     soft start 0.25, as section 58
Each let home looks to the school that reaches it best, and to the university that reaches it best.
Students(room)      = sum of working residents of the homes that look to it
Served(home, room)  = Reach × min(1, StudentCapacity / Students)
Taught_k(home)      = TeachGain × Served            k trades or technical for a school, professional or research for a university
Share_k(home)       = section 58's share with `trained` replaced by trained × (1 + Taught_k)
Rent charged        = section 59's rent, with its premium factor + sum over the home's school and university of TeachRentPremium × Served

Each let laboratory looks to the university that reaches it best.
Study(lab)          = ResearchGain × Reach × min(1, ResearchStaffServed / hired staff of the laboratories that look to it)
Research(lab)       = section 53's points × (1 + Study)
```

- **Reach is short on purpose.** A room across an elevator ride is about 25 ticks off in the test towers, so a school serves its own floor and the next by stairs in full and little beyond. That is what makes it part of a cluster: crew quarters and studios around a school, suites, research residences and laboratories around a university.
- **Crowding is proportional, not a cliff.** More students than places and every home is served that much less, as with a clinic (section 6).
- **Where the shares would pass everyone**, section 58's scaling applies, so a school also thins the other skilled types in a home that was already full of skilled people.
- A room that is out of order (section 46) teaches nobody until it is mended.
- **Seen by the player.** A home's inspector says what the school and the university in reach add to its skills and its rent; a laboratory's says what the university adds to its research; the school's and university's own say how many students they have against their places, and that their upkeep is owed whoever attends.

**Measured** in scripted towers over ten days.

| Tower | Without | With | What moved |
|---|---|---|---|
| 15 laboratories, a few research residences above (8, or 6 and a university) | 1,177k net a day | 956k | research 94.5 to 107.5 points a day; resident researchers 6.8 to 7.3 with two fewer homes |
| 15 construction offices, crew quarters above (22, or 19 and a school) | 1,167k | 1,115k | resident tradespeople 30.0 to 33.6 with three fewer homes |
| Two wide floors of research residences (34, or 32 and a university) | 2,031k | 2,057k | 96 students for 80 places; rent 2,720k to 2,870k a day |
| Two wide floors of technician's studios (58, or 56 and a school) | 1,476k | 1,506k | 101 students for 60 places; rent 2,434k to 2,516k |

So a school or a university with few homes around it is a plain cost, 50k to 220k a day here, and one with as many homes in reach as it has places just pays for itself through rent, with the skills and the research on top. That is the debt-trap shape the roadmap asks for. The skill gain itself stays modest, for the reason given in section 58: a home holds few people beside a workplace's jobs. In `EducationTests` a university in a tower of four offices loses all of its upkeep each day, nobody leaves, and the tower earns as before once it is demolished.

**Not built.** Students as people who walk to class (no trips are made); children and a school-age population; a tier bonus for taught homes beyond the rent premium; a school as one of the wants of section 58; fees; pictures for the two rooms (plain rooms until the art is done); the transit depot.

## 64. Ways into the middle of the tower as built: elevated rail and the air taxi deck (milestone 4 step S4-06c; 25 December 2026)

(Section 63 is kept for the school and university, S4-07, in another thread.)

The owner asked on 25 December 2026 whether stations can be above ground and how future technology could connect the middle of the tower, and said yes to the coordinator's layers: elevated rail and air taxi decks first, skybridges later. **The floor bands, costs, fares and who rides an air taxi are first guesses, not his rulings.** Each is a cell in `Rooms.csv`.

Both rooms are entrances (section 28), so each works as a second lobby: everyone uses the entrance with the cheapest route to their room, and a neighbourhood of homes, shops and workplaces around one fills and empties without the ride from the ground.

| | Elevated rail station (`room.elevated_rail_station`) | Air taxi deck (`room.air_taxi_deck`) |
|---|---|---|
| Floors | 5 to 30 (`PlacementRules.MinFloor, MaxFloor`) | 20 and up (`MinFloor` 20) |
| Width | 14 cells (12 to 40) | 6 cells (6 to 12) |
| Build cost, upkeep | 9M; 100k a day, fixed | 4M; 60k a day, fixed |
| Outside workers and outside jobs in reach | 2,500 and 1,200 | 200 and 100 |
| People through | A maglev train of 200 every 10 ticks (20 a tick) | A taxi of 4 every 8 ticks (`ArrivalSize` 4; half a person a tick) |
| Fare | `FarePerUse` 40 | `FarePerUse` 400 |
| Who rides | The usual mix | Half professionals, three in ten researchers (`ArrivalSkillShare`) |
| Noise, power | 0.7 over 9 cells; 8 | 0.5 over 6 cells; 4 |
| Research | `tech.elevated_rail`: 250 points, after the transit station | `tech.air_taxi`: 300 points, after the transit station |

For comparison the ground transit station (section 57) is 6M and 70k a day for 3,000 and 1,500 in reach, and the docking port (section 62) 15M and 150k a day from floor 10.

**Two new numbers on a room.**

- `ArrivalSize`. With scheduled arrivals (`ArrivalEveryTicks` above 1), the people one arrival carries, in place of `ThroughputPerTick × ArrivalEveryTicks`. It lets an entrance carry less than one person a tick. The commute limit of section 28 uses the same figure: people a tick = `ArrivalSize / ArrivalEveryTicks`.
- `ArrivalSkillShare[type]`. The share of the entrance's outside workers who have each skill. Section 50 gave every outside worker the balance's usual mix (`OutsideSkillShare`: trades 0.3, technical 0.2, professional 0.2, research 0.05). Now, for each skilled type:

```
extra[type]   = sum over entrances of pool × max(0, ArrivalSkillShare[type] − OutsideSkillShare[type])
pool          = OutsideWorkerPool × parking welcome (49) × free transit reach (57)
Outside[type] = inbound × OutsideSkillShare[type] + extra[type] × inbound / (sum of pools)
```

`inbound` is the outside supply after the cycle and the commute limit, as before, so the extra people are cut by the same factor as everyone else when fewer can come. A share at or below the usual one changes nothing: the rule only adds skilled people. A deck's 200 in reach therefore bring 60 more professionals and 50 more researchers than 200 people through a lobby would, before the cycle.

- **Free transit** (section 57) covers both fares as it does the station's and the port's, and widens their reach.
- Fares go on the existing transit and landing fees line. Nothing is saved for either room, so the save format does not change.

**Measured** on the building bot's 136-room tower (seven sectors) with one more floor added on top (floor 14), with nothing, a station, or a deck on that floor, 20 days with nothing built. The bot's tower stops below floor 20, so the deck's lowest floor was set to 14 for the measurement only.

| | Nothing | Elevated rail | Air taxi deck |
|---|---|---|---|
| Net a day | 6.15M to 6.27M | 30k to 90k less | 20k to 70k more |
| Fares a day | 0 | 4k to 8k | 50k to 61k |
| Average trip, rooms on floors 10 and up | 20.9 to 22.7 minutes | 17.0 to 18.5 | 17.4 to 18.6 |
| Workplace demand | 0.81 to 0.83 | 0.91 | 0.83 to 0.85 |
| Researchers who can come from outside | 58 to 78 | 154 to 207 | 104 to 140 |
| Output of research jobs | 0.92 to 1.00 | 1.00 | 1.00 |

So on a full tower a station on the top floor costs a little and buys room to grow (far more workers in reach, shorter trips above it), like the ground station. The deck about pays for itself in fares and ends a shortage of researchers. This tower has few rooms on the floor beside either one; a neighbourhood built around them is not measured yet. Not tuned in play.

**Tests.** `MidTowerTests`: each room is an entrance that fits only in its band of floors and is earned through research; offices beside a station on floor 12 are staffed by train, pay the fare, and have shorter trips than without it; a deck raises the professionals and researchers who can come, never by more than its pool holds, leaves trades at the usual share, lifts the output and research of laboratories short of researchers, and lands four at a time; a station built for four offices loses most of its upkeep each day, keeps every tenant, and the tower earns as before once it is demolished.

**Not built.** Flying traffic and maglev trains drawn past the tower: the skyline work (ADR008) draws them from research, and these two nodes can be added to it once it is merged. Pictures of the two rooms (they draw as plain rooms until the art is done). A limit on how many of each a tower may have, or a rule that a station must sit on an outside edge of the tower. Visitors who prefer one way in over another.

## 65. The skybridge as built (milestone 4 step S4-06d; 25 December 2026)

The third of the ways into the middle of the tower the owner said yes to on 25 December 2026 (section 64 has the first two). **The floor band, cost and what a neighbouring tower holds are first guesses, not his rulings.** Each is a cell in `Rooms.csv`.

`room.skybridge` is an enclosed walkway to a neighbouring tower, and an entrance like the others (section 28).

| | Value |
|---|---|
| Floors | 15 to 60 (`PlacementRules.MinFloor, MaxFloor`) |
| Width | 4 cells (4 to 8) |
| Build cost, upkeep | 5M; 50k a day, fixed |
| People through | 6 a tick, at any moment: a door, not a schedule |
| Fare | None |
| Outside workers and outside jobs in reach | 400 and 400: the neighbour's people can work here, and residents can work there |
| Visitors | `VisitorDraw` 3: it counts as three doors |
| Crowd, power | 0.4 over 5 cells; 2 |
| Research | `tech.skybridge`: 350 points, after elevated rail |

**One new number on a room.** `VisitorDraw`. Section 16 grows the pool of outside visitors with the number of entrances: `connections = 1 + VisitorConnectionBonus × (doors − 1)`, where each entrance was one door (times the parking welcome of section 49 and the free transit reach of section 57). Now each entrance counts as `VisitorDraw` doors, 1 where the cell is 0. With the bonus at 0.25, a lobby and one skybridge give `1 + 0.25 × 3 = 1.75` times the visitors of the lobby alone. Visitors still walk in through the entrance with the best route to a shop with room, so the shops beside a bridge get them.

The bridge gives off crowd, not noise, so homes beside it mind it and shops do not. Free transit does nothing for it, since it has no fare. Nothing is saved, so the save format does not change.

**Measured** on the building bot's 136-room tower with one more floor added on top (floor 14, the bridge's lowest floor set to 14 for the measurement only), 20 days with nothing built:

| | Without | With a skybridge |
|---|---|---|
| Net a day | 6.15M to 6.27M | 0 to 45k more |
| Outside visitors a day | 130 to 151 | 227 to 263 |
| Rent a day | 7.52M to 7.69M | 50k to 80k more |
| Commercial demand | 0.44 to 0.50 | 0.48 to 0.54 |
| Workplace demand | 0.81 to 0.83 | 0.85 to 0.86 |
| Average trip, rooms on floors 10 and up | 20.9 to 22.7 minutes | 17.1 to 18.4 |

So on a full tower it covers its upkeep and brings about three quarters more shoppers, with no shops built for them: this tower's shops are far below the bridge. A shopping floor built beside one is not measured yet. Not tuned in play.

**Tests.** `MidTowerTests`: a bridge is an entrance for floors 15 to 60 only, earned through research, with no fare; people cross at any moment; the visitor pool is the lobby's times `1 + bonus × VisitorDraw`; more visitors come in and the food counters beside it are busier; built for four offices it loses most of its upkeep each day, nobody leaves, and the tower earns as before once it is demolished.

**Not built.** A limit on bridges and the rule that a bridge sits at an outside end of its floor are built in section 80. The neighbouring towers and the bridge itself drawn in the skyline (ADR008). A picture of the room. Goods carried across.

**Not built.** Skybridges to neighbouring towers (the next pull request). Flying traffic and maglev trains drawn past the tower: the skyline work (ADR008) draws them from research, and these two nodes can be added to it once it is merged. Pictures of the two rooms (they draw as plain rooms until the art is done). A limit on how many of each a tower may have, or a rule that a station must sit on an outside edge of the tower. Visitors who prefer one way in over another.

## 66. Scenarios and sandbox start options as built (milestone 4 step S4-08; 25 December 2026)

The owner ruled on 25 December 2026 that the game is a sandbox with separate scenarios, and that a game can be lost only in a scenario. This section is the rule that makes that true. **Which scenarios the game has, and every number in them, is the build's pick, not the owner's ruling.** Each scenario is one row of `Assets/Data/Csv/Scenarios.csv`, so one can be changed, added or dropped without touching the rules.

**A scenario** (`ScenarioDef`) is a start, up to three goals, a last day, and whether a failed receivership loses it.

| Field | Meaning |
|---|---|
| `Start` | An empty plot, the let tower of six levels, or the let tower of thirty-five levels |
| `ResearchStart` | True: only the starting rooms are open and the rest is researched (section 54). False: every room is open |
| `StartingBalance`, `StartingResearch` | Money and research points on the first morning |
| `StartingLoan` | Above zero, the tower starts in receivership owing this much (section 52), on the daily building allowance, at day 0 of its term |
| `DeadlineDays` | The number of day closes the goals can be met at |
| `LoseOnFailedReceivership` | True (the default): a receivership term that runs out unpaid closes the tower and loses the scenario |
| `GoalMetric[i]`, `GoalValue[i]` | Goal i is met while the metric is at least the value |
| `GoalSector[i]`, `GoalType[i]`, `GoalTarget[i]` | Which sector, which worker type, or which room the metric counts |

**What a goal can measure** (`ScenarioMetric`). Each is a number the player can already read in the game.

| Metric | Counts |
|---|---|
| `Residents` | Places in let homes (the same count the research tree uses) |
| `ResidentsOfType` | Places in let homes built for one worker type (`HousesType`, section 58) |
| `SectorStaff` | Staff hired by the tower's businesses of one sector |
| `Shops` | Let shops |
| `Balance` | The balance |
| `ResearchEarned` | Research points earned since the scenario began |
| `RoomsBuilt` | Rooms of one kind standing in the tower |
| `DebtCleared` | 1 while the tower is solvent and owes nothing on a receivership loan |
| `TopFloor` | The highest floor with anything built on it |

**Judging.** Once a day, straight after the day's books and solvency are settled (section 52), `DaysPlayed` goes up by one and the scenario is judged in this order:

1. The tower failed its receivership (and the scenario says that loses it): **lost**, reason receivership.
2. Every goal holds now: **won**.
3. `DaysPlayed` has reached `DeadlineDays`: **lost**, reason out of time.

Goals must hold at the same close; a goal that was met last week and is not met today does not count. Winning needs no hold period: the first close at which everything holds wins. The books close in the small hours, so the first close falls inside the first day of play and close number `DeadlineDays` is the last chance.

**After the end.** Won: the scenario is over and the game goes on as a sandbox; from then on a failed receivership term only makes the loan dearer, as in any sandbox. Lost: nothing more can be built (every build command is refused with "tower closed"); the tower keeps running so the player can look at what happened, and starts again from the New game window. Neither outcome is ever reversed. A sandbox has no scenario, is never judged, and cannot be lost; a save from before this section reads as a sandbox. A save whose scenario is no longer in the data plays on without being judged.

**The first four scenarios (the build's picks).** One for each thing milestone 4 added. All four start from the let tower of six levels with every room open.

| Scenario | Start | Goals | Days | What it asks of the player |
|---|---|---|---|---|
| Out of the red | 0.5M in hand, 66M owed, in receivership | Loan repaid; 60 residents | 30 | The 700k a day building allowance is too small to build a way out, so the money has to come from rents, levies and fees on what is already let, without emptying the homes |
| Research campus | 30M | A university; 80 laboratory staff; 1,500 research points earned | 20 | A campus (section 63): laboratories beside a university, and enough of them staffed for long enough |
| Trades quarter | 12M | 72 residents in homes for trades workers; 60 construction staff; a balance of 30M | 15 | A cluster (sections 58 and 59), built in stages as the money comes in, that still leaves money in hand |
| Sky link | 16M | An elevated rail station; the tower built up to floor 10; 150 residents | 15 | Building up to the line (section 64) with a 9M station to pay for on the way |

Measured with the scripted players in `ScenarioTests` on seeds 1 to 8, which all gave the same days: Out of the red is won on day 27 by raising all three rents by a fifth, and left alone the tower repays about 60M of the 66M and loses when the term runs out with about 6M still owed. Research campus is won on day 13; the staff of its eleven laboratories falls from about 110 to 89 in the first week (why was not looked into), which is why the goal is 80. Trades quarter is won on day 12. Sky link is won on day 5 or 6, once the floors, the station and the homes are paid for. A player who does nothing loses each one on its last day. None has been played by a person, and nothing here says they are the right length or difficulty.

**Sandbox start options** (`SandboxOptions`). Chosen in the New game window before a sandbox starts. The default is the game as tuned.

| Option | Choices | Effect |
|---|---|---|
| Starting money | standard, lean, generous | `StartingBalance` × 1, × `SandboxFundsLean` (0.6), × `SandboxFundsGenerous` (1.75) |
| Rooms | earned through research (default), every room open | Section 54's research start, or every gated room held from the first morning |
| Outside economy | standard, calm, stormy | The cycle's amplitude (section 31) × 1, × `SandboxCycleCalm` (0.5), × `SandboxCycleStormy` (1.5); saved with the game as `CycleScale` |

**What the player sees.** A New game button in the top bar opens a window with the sandbox and its three options, and each scenario with its brief, goals, days and start. While a scenario runs, a button in the top bar reads "Goals 1 of 3, 12 days left" and opens the goals window, which lists each goal with where the tower stands on it. The window opens on the brief when a scenario starts, and again, with the game paused, when it is won or lost. The words come from `ScenarioText`, beside the rules, so what is shown is what is judged.

**Save.** Format 32 adds the scenario state (`Id`, `Status`, `Loss`, `DaysPlayed`, `ResearchAtStart`) and `CycleScale`. An older save reads as a sandbox with the cycle as tuned. Scenarios are not part of the blueprint content hash: editing one never makes a save unreadable.

**Tests.** `ScenarioTests`: every shipped scenario is won by its scripted player and lost by one who does nothing, on two seeds, the loss falling on the last day and for the right reason; a scenario is judged at each close and lost at close number `DeadlineDays`; a sandbox is never judged; each metric counts what it says; a scenario survives saving and plays on identically; the sandbox options set the money, the research start and the swing; the words on screen match the state; the shipped table agrees with the code and the validator catches a scenario with no deadline, no goal, an unknown room or a missing worker type.

**Not built.** A scenario that starts from an empty plot on research (the framework allows it; none is shipped, because a scripted player that wins one from nothing is a larger piece of work). Scenario-specific rules such as a fixed outside cycle, a locked room or a rent cap. Goals that must hold for several days. A score, medals or a harder tier of the same scenario. A way to carry on building after a loss. A main menu before the game: the game still opens on a standard sandbox, and New game replaces it. Starting towers made for a scenario rather than the two test towers. A seed choice.

## 67. The weak spots of milestone 4, fixed (26 December 2026)

The balance runs at the close of milestone 4 (Sprint4.md, "Closing milestone 4") found four things that were too weak or paid the wrong player. The owner agreed to have them fixed. **Every number here is a first value, not the owner's ruling,** and each is one constant. No save format change: everything here is worked out each day.

**Clusters reward planning (changes section 59).** An unplanned tower of apartments collected both cluster bonuses, because in a mixed tower every home has some matching work within reach: its homes' near-work share averaged 0.68, the same as a planned cluster's. Now a home built for one kind of worker (crew quarters, studio, suite, research residence) counts in full, and the mixed apartment counts `ClusterMixedHomeShare` (0.25) of what it would, both for its rent premium and for the staff it lends to workplaces nearby:

`near-work share of a home = (the share of section 59) × (1 for a typed home, ClusterMixedHomeShare for an apartment)`
`local staff credited by a home = its working residents × the same factor, shared as in section 59`

Measured on the full tower of the close-out: the bot's apartments now average a near-work share of 0.16 and the planned floors 0.68; local staff per job 0.04 against 0.16.

**The apartment's rent is 38,000, was 36,000.** Taking the bonus from unplanned towers took about 3% from the opening (89 to 90 rooms on day 10 instead of 92). The apartment's rent makes that up, so the first ten days are as quick as before for a player who plans nothing: 62, 72 and 92 rooms on days 3, 6 and 10 on research (seed 7), 63, 72 and 91 (seed 11), against 62, 72, 92 and 63, 72, 92 before. A player who builds typed homes beside their work is ahead of that.

**Sector focus reaches the tower (changes section 56).** The tower earns rent and a levy, not revenue, so a bonus on revenue alone moved a mixed tower by 0.1 to 0.3%. Two additions, both growing with the same ramp as the revenue bonus:

`rent of an office of the focused sector × (1 + FocusRentPremium × bonus reached / FocusBonusMax)`, `FocusRentPremium` 0.2; the sector it buys from pays `FocusLinkedShare` of that. No office pays less rent. The premium is rent the business pays and comes off its profit.
`research of a laboratory × (1 + its focus gain)`: more for a tower that leads with laboratories, a little less (the `FocusOtherCut` share) for one that leads with something else.

Measured on the same evenly mixed tower over forty days: a laboratory focus +2.9% net and +12% research, construction +2.0% net, software +1.2% net, each with 3% less research. A specialised tower gains up to the full 20% on its offices' rent.

**The university (changes section 63).** `ResearchGain` 0.4 to 0.6, `ResearchStaffServed` 96 to 120, `StudentCapacity` 80 to 120. Measured: research +16% on the full tower (was +8%), for about 110k a day net. It is still a cost in money; what it buys is research, which wants the use for points after the tree that is the next step.

**Rent control (changes section 55).** `RentControlCut` 0.15 to 0.08 and `RentControlDemand` 0.15 to 0.2. Measured on the full tower: 376k a day (4.6% of net) instead of 730k, for the same lift to demand for homes. On a tower whose homes are already full it is still only a cost; it pays where homes stand empty.

**Tests.** `ResidentTests.AnApartmentBesideMatchingWorkCountsOnlyAShareSoAClusterIsPlanned`, `FocusTests.TheFocusedSectorsOfficesPayMoreRentAndNoOthersPayLess`, `MilestoneFourTests.StartingOnResearchDoesNotSlowTheFirstTenDays`; the measurement is `MilestoneFourTests.MeasureTheWeakSpots`.

**Not done here.** A use for research points after the tree ends is section 68. A late-game money sink is being designed separately.

## 68. Standing programmes: research after the tree ends (26 December 2026)

The close-out runs found the tree finished around day 30, after which research points piled up with nothing to buy (20,000 held by day 120). The owner agreed to give them a use. **The three programmes and all their numbers are first values, not the owner's ruling.** Save format 33.

**What a programme is.** A node of the research tree that can be researched again and again. It is a row of `Tech.csv` like any other, with four more columns: `Programme` (what it changes), `ProgrammeStep` (how much a level adds), `MaxLevel`, and `CostGrowth`.

`cost of the next level = ResearchCost × CostGrowth ^ levels held`, rounded
`gain of a kind = Σ over its programmes (levels held × ProgrammeStep)`

| Programme | Follows | Each level | Levels | First level | Growth |
|---|---|---|---|---|---|
| Materials | Repair services | wear gained a day × (1 − gain): 5% slower a level (sections 23 and 46) | 10 | 300 | × 1.5 |
| Research methods | University | research points × (1 + gain): +5% a level (section 53) | 10 | 300 | × 1.5 |
| Market reach | Marketing offices | every business's revenue × (1 + gain): +1% a level, so the levy follows (section 29) | 10 | 300 | × 1.5 |

Ten levels of one programme cost about 34,000 points; all three about 102,000. Wear is never slowed by more than nine tenths, and the validator refuses a materials programme that could.

**Where it sits.** A programme needs the node it follows and nothing else, so it cannot be reached in the first ten days (the first costs 300 points and a new tower earns its first 30 around day 6). It grants no room. It is left out of the share of the tree the skyline follows (ADR008), since it has no end. The research window shows its level, what the next level costs and what it gives now; its button reads "Next level".

**State.** `Research.Programmes`: one `{TechId, Level}` per programme started. A save from before format 33 has none. `TowerSim.ProgrammeLevelOf`, `ProgrammeGain`.

**Measured** (`MilestoneFourTests.MeasureMilestoneFour`, seeds 7 and 11): the bot finishes the tree on day 29 and then buys programme levels as points allow. By day 120 it holds levels 7, 7 and 6 and under 1,000 points, where it held 20,000 before. Research is 318 a day against 217 without the methods programme. The three levels left of each cost about 73,000 points more, some 230 days at that rate. Days 3, 6 and 10 are unchanged (62, 72, 92 rooms).

**Tests.** `ProgrammeTests`: levels, rising cost and the last level; each programme changes what it says and nothing else; levels survive a save and an older save has none.

**Not built.** More kinds of programme (the kinds are an enum, so a new one needs a line of code where it acts); a programme that needs a tower condition as well as a node (the columns exist and work, none is used); anything that spends points on something other than a lasting bonus.

## 69. The owner's holdings: the dealer, prices and carrying cost as built (milestone 5 step S5-01 F1; 26 December 2026)

Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md`, sections 4.3 and 5.3. This is the core only: the pieces, the outside dealer, buying, selling and what holding costs. There is no room to show a piece in and no window to buy from yet; those are step F2, and standing comes with them, since nothing can be on show without a room. **Every number is a first value.** Save format 34.

**The catalogue.** A piece is a row of `Holdings.csv` (`HoldingDef`: `Id`, `Title`, `Summary`, `Class`, `BasePrice`, `Prestige`). Thirty-four pieces: eighteen of art and sixteen luxury goods, from 2 million to 300 million, 2.1 billion together. Each exists once. `Prestige` is the base price in millions.

**The price of a class on a day.**

```
Noise_c(day) = 0.5 * sin(2*pi*(day / HoldingWaveDaysA + pA)) + 0.3 * sin(... B ...) + 0.2 * sin(... C ...)
Index_c(day) = (1 + drift_c)^day * max(0.1, 1 + CycleBeta_c * Cycle(day) + Wander_c * Noise_c(day))
Price        = BasePrice * Index_c(day)
Buy          = Price * (1 + DealerSpread)        Sell = Price * (1 - DealerSpread)
```

`Cycle` is the outside cycle of section 31. The three phases of each class come from the estate's seed (the tower's seed, kept as `Estate.Seed`), so a price is a pure function of the seed and the day: it draws nothing from the simulation's random stream and nothing about it is saved. No forecast of it is shown. Art drifts up (`ArtDriftPerDay`); luxury goods fade (`LuxuryFadePerDay`, so `drift` is its negative).

**The dealer's lots.** Each day the dealer offers `DealerLotsPerDay` lots. The catalogue, cheapest first, is cut into that many bands and one piece is drawn from each by a hash of the seed, the day and the band, walking on past anything the owner already held. So there is always something cheap and something dear. A lot is there for the day; once bought, its place stays empty until the next day. The bands are cut over the whole catalogue, so buying one lot does not change the others.

**Commands.** `BuyLot(id)`: refused `UnknownTarget` (no such piece), `InvalidValue` (already held), `NotOffered` (not among today's lots), `Receivership` (nothing is bought while the lender is in), else whatever `CanSpend` says of the buy price. `SellHolding(id)`: refused `UnknownTarget` if it is not held; selling is always allowed otherwise. Events `HoldingBought {HoldingId, Price}` and `HoldingSold {HoldingId, Price, Paid}`.

**Carrying.** Run daily just before the books are settled (`EstateSystem`):

```
Carry = sum over pieces held of Price(today) * CarryPerDay_class
```

posted on the ledger line `Carrying` and counted in the day's expense.

**The books.** Buying and selling are posted on `Holdings`, a capital line like `Loan`: money changing form, not income or cost. `TowerSim.NetWorth = Balance - Loan + what everything held would fetch today`. On the day a piece is bought net worth falls by the two spreads and nothing else.

| Constant | Value | |
|---|---|---|
| `ArtDriftPerDay`, `LuxuryFadePerDay` | 0.0002, 0.0003 | art +7.6% a year of 365 days, luxury goods -10% |
| `ArtCycleBeta`, `LuxuryCycleBeta` | 0.04, 0.05 | |
| `ArtWander`, `LuxuryWander` | 0.08, 0.05 | |
| `ArtCarryPerDay`, `LuxuryCarryPerDay` | 0.0005, 0.0004 | |
| `DealerSpread` | 0.10 | each way; the brokerage of step F6 narrows it |
| `DealerLotsPerDay` | 3 | |
| `HoldingWaveDaysA`, `B`, `C` | 23, 41, 97 | |

**Why trading does not pay.** The largest swing a class can make is `2 * (CycleBeta * CycleAmplitudeMax + Wander)`: 22% for art and 18% for luxury goods, against a round trip of 20% in spreads plus the carrying cost and, for luxury goods, the fade. `EstateTests.ATraderWhoKnowsTheFutureDoesNotComeOutAheadThroughTheOutsideDealer` holds it: over 240 days and three seeds, the best single trade open to an owner who knew every future price still lost money. So through the outside dealer a holding is a cost carried for the pleasure of it, and a gain needs the brokerage's narrower spread and patience with art.

**Save format 34.** `TowerState.Estate {Seed, Pieces: {Id, BoughtDay, Paid}}` and the two ledger lines. An older save holds nothing, its seed reads 0, and its ledger days gain the lines at zero. A save that holds a piece this build does not have is refused with a message, as for a room. Pieces are not part of the blueprint content hash.

**Tests.** `EstateTests`: the lots (bands, the same on the same day, different by day and by tower); buying (price, ledger line, net worth, not twice, the slot stays empty); the refusals; carrying on the day's price and none for an empty estate; selling and the cost of a round trip; prices inside their wander with art up and luxury down over 400 days; the trader who knows the future; save round trip and the format 33 and 34 reference saves; the shipped table against the code.

**Not built.** Rooms to show pieces in, looks, standing and the sale room window (F2); precious resources and the vault (F3); wealth as collateral (F3); the brokerage (F6); commissions (F9).

## 70. The owner's rooms: places on show, standing and looks as built (milestone 5 step S5-01 F2; 26 December 2026)

The second step of the owner's wealth: rooms in the tower where what the dealer sells (section 69) is shown, the standing that showing it gives, and the Estate window that makes all of it playable. Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` section 4.3.

**The rooms.** Both are `Structure` rooms: no tenant, no rent, a fixed upkeep whoever looks at them, power and water like any room. They are earned with the research node `tech.estate` ("The owner's rooms", 120 points, the tower holds 90 residents); a new tower that starts with everything open has them, and an older save finds the node in its research window.

| Room | Cells | Cost | Upkeep a day | Places | Rules |
|---|---|---|---|---|---|
| `room.owners_residence` | 8 | 20,000,000 | 60,000 | 2 art, 8 luxury goods | floor 10 or above (`MinFloor`); one to a tower (`MaxCount = 1`, refused `TooMany`, section 80) |
| `room.gallery` | 6 | 12,000,000 | 40,000 | 6 art | as many as the owner pays for |

**Places.** A room has `ArtSlots` and `LuxurySlots`. For each class, the pieces held are ranked by `Prestige`, highest first (the id breaks a tie), and the rooms take them in the order the rooms were built:

```
Ranked_class   = pieces held of the class, by Prestige descending
room r shows   Ranked_class[ before_r .. before_r + Slots_r )     before_r = places of the class in rooms built earlier
```

A piece past the last place is in storage. It is still the owner's, still costs its carrying (section 69) and can still be sold; it gives no standing. Nothing is moved by hand in this step, and demolishing a room destroys nothing: its pieces fall back into the ranking.

**Standing.**

```
Standing = sum of Prestige over pieces on show          (Prestige = BasePrice in millions)
Rank     = how many of StandingRank1..5 the standing has reached
```

Cash gives no standing, nor does a piece in storage. Rank is a name only (the owner's ruling as read by the coordinator on 26 December 2026: standing is show, it changes nothing in the simulation).

| Rank | Standing from | Name |
|---|---|---|
| 0 | 0 | Charter holder |
| 1 | `StandingRank1` 25 | Collector |
| 2 | `StandingRank2` 100 | Patron |
| 3 | `StandingRank3` 300 | Magnate |
| 4 | `StandingRank4` 800 | Grandee |
| 5 | `StandingRank5` 1600 | Luminary |

The residence and two galleries filled with the finest pieces of the first catalogue come to about 1,700, so the last rank asks for nearly all of it.

**Looks.** `Look = 0` bare with nothing shown, `4` lavish with every place filled, otherwise `1 + min(2, floor(3 * shown / places))` (sparse, furnished, rich). The picture is drawn from the pieces themselves: every place is an empty mark or plinth until a piece is in it, and a piece is drawn by its tier (`BasePrice` under 20 million, under 100 million, above: wood, silver and gold frames or bronze, silver and gold metal, each larger than the last) and one of four shapes fixed by its id.

**The Estate window** (top bar). Net worth, standing with the next rank, the carrying cost a day and the places there are; the day's lots with the asking price, what the piece would sell back for today and its cost a day, and a Buy button that says why when it is refused; the pieces held with what was paid, what each fetches, the gain or loss and whether it is on show. The inspector of an owner's room lists what it shows. All the wording is `EstateText`, on the simulation side, so the headless tests read it.

**No save format change.** Places, standing and looks are worked out from the rooms and the pieces; nothing new is stored.

**Tests.** `EstateTests`: the residence is one to a tower and wants a high floor; standing counts only what is on show, the finest pieces take the places, a gallery gives a stored piece a wall and demolishing it takes nothing away; looks and ranks; the rooms cost their upkeep and earn nothing; the windows' wording.

**Not built.** Moving a piece by hand; visitors who come to see a gallery; the vault and precious resources (F3). The pictures and the window have not been seen on screen.

## 71. The vault, precious resources and wealth behind the debt as built (milestone 5 step S5-01 F3; 26 December 2026)

The third step of the owner's wealth: a store of value that moves against the outside economy, a room to keep it in that wants guarding, and the first tie between what the owner holds and the tower's solvency (section 52). Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` sections 4.3, 5.3 and 6.

**Precious resources.** Four rows of `Holdings.csv` with `Class = Precious`. They are never among the dealer's lots (section 69 draws those from the named pieces only): they are bought and sold by the unit, any day, at the day's price and the dealer's spread.

| Resource | Unit `BasePrice` | Standing a unit (`Prestige`) |
|---|---|---|
| `holding.bullion` | 2,000,000 | 1 |
| `holding.rare_earths` | 4,000,000 | 2 |
| `holding.orbital_platinum` | 8,000,000 | 4 |
| `holding.helium3` | 16,000,000 | 8 |

A unit gives half the standing of a named piece of the same price: it is kept for a bad day, not for show.

```
Index_precious(day) = 1 - PreciousCycleBeta * Cycle(day) + PreciousWander * Noise_precious(day)      no drift
Price, buy and sell prices as section 69
```

**The vault.** `room.vault`: a `Structure` room of 5 cells, below ground only, 15,000,000 to build and 50,000 a day, `VaultUnits = 40`, with a need for security (`ServiceNeed` security 1). Earned with `tech.vault` ("The vault", 200 points, after `tech.estate`). `BuyPrecious(id, units)` is refused `VaultFull` when the units held and the units asked for exceed the room in all vaults (so also with no vault), `Receivership` while the lender is in, else whatever `CanSpend` says. `SellPrecious(id, units)` is always allowed for units held. The vaults fill in the order they were built. Demolishing a vault destroys nothing: units with no vault to lie in are still owned and can be sold, but they count as unguarded and give no standing.

**The guard.**

```
cover = sum over vaults of units in the vault * its security cover (section 21; 0 if unreachable), over all units held
guard = 1 + UnguardedCarry * (1 - cover)
Carry_precious = sum of Price * units * PreciousCarryPerDay * guard          posted with the rest on Carrying
```

Smooth: half cover costs half the penalty. With no security post anywhere the cover is 0.

**Standing.** Units lying in a vault add `units * Prestige`, the most prestigious counted first when there is not room for all.

**Wealth behind the debt.**

```
DebtLimit = DebtLimitBase + DebtLimitPerCell * cells + CollateralShare * (everything held, at today's sale price)
```

When the grace days past the limit run out, the precious resources are sold first, at the day's sale price. If that brings the balance to zero or above there is no loan and the count of days starts again; otherwise the lender lends as in section 52. Art and luxury goods are not sold for the owner, and nothing may be bought in receivership.

| Constant | Value | |
|---|---|---|
| `PreciousCycleBeta` | 0.05 | applied against the cycle |
| `PreciousWander` | 0.06 | the spec proposed 0.10; at that a round trip could beat the spreads |
| `PreciousCarryPerDay` | 0.0003 | |
| `UnguardedCarry` | 1.0 | no cover doubles the carrying cost |
| `CollateralShare` | 0.5 | |

**Why trading does not pay.** The largest swing is `2 * (PreciousCycleBeta * CycleAmplitudeMax + PreciousWander)`, 19.5%, against 20% in spreads plus the carrying cost. `VaultTests.ATraderWhoKnowsTheFutureDoesNotComeOutAheadOnPreciousResources` holds it over a year and four seeds, under full cover.

**Save format 36.** `Estate.Stock: {Id, Units, Paid}`, one entry a resource held. An older save holds none. Format 35 is the save list of step S5-02 and changes nothing here. A save from before this step has the vault as a node in its research window, like any tower that earns its rooms.

**On screen.** The Estate window gains "The vault": room filled, security cover, the cost a day, and a row a resource with the day's unit prices, what is held, and buttons to buy or sell one or ten units. The vault's picture fills its racks with the units that lie in it and shows a green lamp under cover, a red one without. Neither has been seen on screen.

**Tests.** `VaultTests`: buying by the unit, the refusals and part sales; the guard; units left without a vault; the lean against the cycle and the bounds; the trader who knows the future; collateral and the sale before the loan; save round trip, the format 34 fixture holding none and the format 36 fixture; the wording.

**Not built.** Seawall bonds (they come with the brokerage, F6); funds as collateral (F7); a theft or raid on an unguarded vault (an incident, OD-20).

## 72. Finance as a sector: the bank branch, the brokerage and the investment house as built (milestone 5 step S5-01 F4; 26 December 2026)

A ninth sector, `SectorKind.Finance`, with three rooms. In this step they are tenants and nothing more: ordinary sector offices under sections 29 and 30 that employ professionals (section 50), buy their input from Software in the tower or outside, sell nothing to other tenants (`SupplyPerStaff = 0`), pay the services levy and can be the tower's sector focus (section 56). What each opens for the owner (credit, spreads and bonds, funds) comes with steps F5 to F8. Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` sections 4.1 and 5.1.

| Room | Jobs | Revenue / wage / supplies a job a day | Input inside / outside a job | Rent | Build | `CycleSensitivity` | Margin at full staff, input bought inside |
|---|---|---|---|---|---|---|---|
| `room.bank_branch` | 10 | 18,000 / 6,500 / 2,000 | 600 / 1,700 | 60,000 | 900,000 | 0.20 | 16% |
| `room.brokerage` | 8 | 26,000 / 9,000 / 3,000 | 600 / 1,700 | 70,000 | 1,000,000 | 0.40 | 18% |
| `room.investment_house` | 6 | 40,000 / 14,000 / 4,000 | 600 / 1,700 | 80,000 | 1,200,000 | 0.35 | 20% |

All are four cells with an upkeep of 15,000 a day, like the other sector offices. A plain office has 12 jobs at 60,000 rent; the most cyclical sector before this was marketing and vehicles at 0.45, so the brokerage is close behind them, not ahead as the spec proposed.

**Research.** `tech.banking` (150 points), `tech.brokerage` (250, after banking), `tech.investment_house` (350, after the brokerage, and the tower has 24 software staff). None gates anything a tower could build before, so the opening is no slower. The tree is 750 points longer; with the owner's rooms and the vault, milestone 5 has added 1,070 points so far, and the test tower with four laboratories that finished milestone 4's tree inside 90 days now takes about 104 (`UnlockTests.AResearchGameCanReachTheEndOfTheTree`, bound moved to 120).

**No save format change.** A sector is an enum value and three rows of `Rooms.csv`.

**Tests.** `FinanceSectorTests`: sector, input, worker type, levy, toolbar group, fewer jobs and more per job than an office, the margins, the cycle ordering; the research chain; a let bank buys from a software office in the tower, has a firm's name and finance can be the focus.

**Not built.** The investment house wanting tier 2 or better (there is no lower bound on a tenant's tier yet); everything the three rooms open for the owner (F5 to F8). The pictures and icons have not been seen on screen.

## 73. The bank's doors: the credit line and working capital as built (milestone 5 step S5-01 F5; 26 December 2026)

What a bank branch (section 72) opens for the owner and for the businesses around it. Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` sections 4.1 and 5.1.

**A staffed branch** is a room with `CreditLine > 0` that is let, reachable, in working order and has staff.

**The credit line.**

```
CreditLimit = sum of CreditLine over staffed branches            30,000,000 each
Borrow(amount): refused CreditLimit if Credit + amount > CreditLimit; Receivership while the lender is in
Repay(amount):  refused InvalidValue above what is drawn, InsufficientFunds above the cash there is
Interest a day = Credit * CreditInterestPerDay                   posted on Interest with the rest
```

Drawing and repaying are posted on `Credit`, a capital line like `Loan` and `Holdings`: money changing form. `NetWorth = Balance - Loan - Credit + holdings at sale price`, so borrowing moves cash and not net worth. A branch that closes, loses its staff or is demolished calls nothing in: the limit falls, what is drawn stays drawn and keeps costing interest, and no more can be drawn until the limit is above it again. Credit is the cheapest of the three ways to owe: 0.1% a day against 0.2% on a debt (section 6) and 0.4% on the lender's loan (section 52). It is the owner's choice; nothing draws it for them.

**Working capital.**

```
for each staffed branch b:  clients_b = sum over other staffed businesses i of Reach(b, i)        Reach as section 30
                            share_b   = min(1, BankClients_b / clients_b)                         BankClients 20
cover_i = clamp01( sum over branches b of share_b * Reach(b, i) )
fire_i  = FireStepPerDay * (1 - Smoothstep(MarginFireLow, MarginFireHigh, FullMargin_i)) * (1 - WorkingCapitalRelief * cover_i)
```

A business fully covered lets staff go half as fast in a slump (`WorkingCapitalRelief` 0.5); it still lets them go. Hiring is not changed. The cover is smooth in distance and in load: a branch with forty businesses in full reach covers each by half.

| Constant | Value |
|---|---|
| `CreditLine` (bank branch) | 30,000,000 |
| `BankClients` (bank branch) | 20 |
| `CreditInterestPerDay` | 0.001 |
| `WorkingCapitalRelief` | 0.5 |

**Save format 37.** `Economy.Finance {Credit}` and the ledger line `Credit` (24; 23 is the incidents line of step S5-02). An older save has drawn nothing and its ledger days gain the line at zero.

**On screen.** The Estate window gains "The bank: credit" with what is drawn, the limit, the interest a day, the three rates side by side, and buttons to draw or repay 5 or 25 million. The inspector of a business shows its working capital cover. The budget has a row for credit drawn and repaid. None of it has been seen on screen.

**Tests.** `BankTests`: drawing and repaying and the refusals; the interest and the order of the three rates; a branch that closes; nothing drawn in receivership; a failing office beside a branch has let fewer than three quarters as many staff go after six days; a branch with more clients than it can carry; save round trip, the format 36 fixture owing nothing and the format 37 fixture.

**Not built.** Credit as part of the solvency rule: a tower can still fall into debt while holding unused credit, by the owner's choice.

## 74. The brokerage's doors: spread, lots and Seawall bonds as built (milestone 5 step S5-01 F6; 26 December 2026)

What a brokerage (section 72) opens for the owner. Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` sections 4.1 and 5.3. A **staffed brokerage** is a room with `BrokerSpread > 0` that is let, reachable, in working order and has staff. Everything here holds only while one is staffed and ends the moment none is.

**The spread.**

```
Spread = DealerSpread (0.10) with no staffed brokerage, else the lowest BrokerSpread among them (0.07)
Buy at Price * (1 + Spread), sell at Price * (1 - Spread)            art, luxury goods and precious resources alike
```

The spec proposed 0.04. At that a round trip costs 8% against swings of 18 to 22%, and buying low and selling high would pay, against the ruling that trading is break-even at best. At 0.07 a trader who knew every future price clears under 8% on the best single trade of a year, and one who buys 6% under and sells 6% over by rule, as a player can, does not come out ahead (`BrokerTests.ThroughABrokerageATraderByRuleStillDoesNotComeOutAhead`, four seeds, every piece and resource).

**The lots.** A brokerage adds `BrokerLots` (3) to the dealer's three, never more than one more from each band. Draw `i` of a day lands on the piece `hash(seed, day, i)` picks in band `i mod 3`, passing over what the owner held before today; a brokerage's draw also passes over the piece the dealer drew from the same band. A piece bought today is still counted as drawn, so buying a lot leaves the rest of the day's sale as it was, and opening or closing a brokerage never changes the dealer's own three.

**Seawall bonds.** Money lent to the Commission.

```
BuyBonds(amount):  at face value, no spread. Refused BondLimit if Bonds + amount > BondCap, Receivership while the lender is in
BondCap = sum of BondCap over staffed brokerages                 100,000,000 each
SellBonds(amount): at face value, always allowed for what is held
Coupon a day = Bonds * BondCoupon                                0.0003, posted on Investments and counted as income
```

Bonds cost nothing to keep, give no standing, need no vault, count in net worth and behind the debt (section 71) at face value, and are sold with the precious resources before the lender lends. A brokerage that closes takes nothing away: the bonds are kept and still pay, and no more can be bought. The coupon is under a third of the cost of bank credit (section 73), so borrowing to buy bonds loses money. A full brokerage's worth pays 30,000 a day.

| Constant | Value |
|---|---|
| `BrokerSpread` (brokerage) | 0.07 |
| `BrokerLots` (brokerage) | 3 |
| `BondCap` (brokerage) | 100,000,000 |
| `BondCoupon` | 0.0003 |

**Save format 39.** `Estate.Bonds` and the ledger line `Investments` (25). An older save holds none. Format 38 is kept for step S5-02.

**On screen.** The Estate window gains "The brokerage: spread and Seawall bonds": today's spread, the lots a day, bonds held and allowed, the coupon, and buttons to buy or sell 5 or 25 million. The day's sale simply lists more lots. The budget has an income row for coupons. None of it has been seen on screen.

**Tests.** `BrokerTests`: the spread, the added lots and the dealer's unchanged; bonds at par, the coupon as income, the cap, a brokerage that closes; bonds behind the debt and sold before the loan; the two traders; save round trip, the format 37 fixture holding none and the format 39 fixture.

**Not built.** Bonds with terms or changing yields. A brokerage does not change the spread of sector funds (section 75).

## 75. Sector funds at outside terms (milestone 5 step S5-01 F7; 26 December 2026)

How the owner shares in what the tower's businesses make. Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` sections 4.2 and 5.2. As landlord the tower takes rent and the levy and a tenant's profit stays the tenant's (section 29). As investor the owner buys a share of a sector's businesses and is paid that share of their profit. Nothing is held until the owner asks, and no room is needed: these are the terms an outside house gives. The investment house's better terms are step F8.

**The funds.** One for each `SectorKind`, with `None` standing for plain offices: ten in all. A fund's businesses are the let workplaces of its sector that earn by their staff (`RevenuePerStaff > 0`). Shops are left out until shops have a margin model.

```
Jobs_k       = sum of JobSlots over the fund's businesses
Profit_k     = sum of their Profit on the last business day (section 29; may be negative)
Smoothed_k  += (Profit_k / Jobs_k - Smoothed_k) / ValuationTauDays       56; the first day seen sets it outright
PerJob_k     = ValuationDays * max(Smoothed_k, FundFloorPerJob)          60 days; floor 500 a job a day
Share_k      = min(1, Backed_k / Jobs_k)
Cap_k        = StakeCapOutside                                           0.10
```

The spec smoothed the sector's whole profit and divided by today's jobs. Here the profit **a job** is smoothed, so building more offices in a sector does not make each job look cheaper for two months.

**Each day**, after the businesses have been worked out and before the books are settled, for each sector in turn:

```
Dividend_k   = Share_k * max(0, Profit_k)                    on what was held through the day, before today's dealing
goal         = min(Target_k, Cap_k) * Jobs_k
buying:  d = min(StakeStepPerDay * Jobs_k, goal - Backed_k)  0.02;  costs d * PerJob_k * (1 + FundSpreadOutside)   0.08
         only if the cash is in hand (CanSpend) and the lender is not in; otherwise nothing is bought that day
selling: d = min(StakeStepPerDay * Jobs_k, Backed_k - goal);        returns d * PerJob_k * (1 - FundSpreadOutside)
Paid to the tower = sum of Dividend_k * (1 - DividendDuty)   0.25; posted on Investments, counted as income
```

Buying and selling are posted on `Holdings`, as art and bonds are. `SetFundTarget(sector, share)` takes any share from 0 to 1; what is over the cap is simply not bought, and stands ready if the cap rises. A sector at a loss pays nothing and asks for nothing more: the owner's risk is the price paid.

**Backed jobs.** What is held is a number of jobs, not a percentage. More offices in the sector make the same backed jobs a smaller share, so new businesses are not owned for free. When businesses leave or are demolished the same backed jobs are a larger share, and what is over the cap is sold down at the daily step like any other sale. A stake that is still over the cap after `BackedGraceDays` (7) running loses `BackedDecayPerDay` (0.1) of the excess each day, for nothing. Letting the rooms again stops both. With no business left in the sector there is no one to sell to: the stake fetches nothing, is kept for the seven days and is then written off a tenth a day.

**Net worth, debt and the lender.** A fund counts in net worth, and behind the debt (section 71) at half, at what it would sell for today: `min(Backed_k, Jobs_k) * PerJob_k * (1 - FundSpreadOutside)`. Before the lender lends, the funds are sold with the bonds and the precious resources and their targets are cleared.

**Measured** (`FinanceMeasurement.MeasureSectorFundsAtOutsideTerms`, the full tower of milestone 4, seeds 7 and 11, every fund asked for in full from day 60). A full position at the 10 percent cap is bought in five days for 24.1 to 24.7 million. From day 90 to day 150 it pays 371,000 to 374,000 a day after duty, between 174,000 on the worst day and 584,000 on the best, against a tower that gains 7.8 to 7.9 million a day: under 5 percent of net, and the price is back in about 66 days. It would sell for 21.0 million on the day it is complete, and for 24.2 to 24.6 million sixty days on.

The price moved more than the spec expected: a construction job went from about 300,000 to 400,000 over the sixty days, where the spec looked for a few percent. A buyer who knew the low and the high would clear 7 to 8 percent after both spreads on a position that cannot pass a tenth of a sector, about 200,000 once, which is less than the same position pays in dividends in a day. So holding beats trading by a wide margin, as ruled, but the smoothing is weaker than written and is looked at again with the balance runs (F12).

| Constant | Value |
|---|---|
| `ValuationDays` | 60 |
| `ValuationTauDays` | 56 |
| `FundFloorPerJob` | 500 |
| `StakeCapOutside` | 0.10 |
| `StakeStepPerDay` | 0.02 |
| `FundSpreadOutside` | 0.08 |
| `DividendDuty` | 0.25 |
| `BackedGraceDays` | 7 |
| `BackedDecayPerDay` | 0.1 |

**Save format 40.** `Economy.Finance` gains five arrays of ten: `Backed`, `Target`, `SmoothedPerJob`, `Seen`, `OverCapDays`. An older save holds nothing and its prices start from the first day played.

**On screen.** "Investments" in the top bar opens a window that lists each fund with a business in the tower: its businesses and jobs, their profit and levy on the last day, the price of a job and of one point of the sector, the share held, aimed for and allowed, what it would sell for and what it paid. Four buttons move the share aimed for: Less and More by two points, Most to the cap, Sell to nothing. The window also shows the credit drawn. The budget's income row reads "coupons and dividends". None of it has been seen on screen.

**Tests.** `FundTests`: nothing held or paid unasked; two points a day to the cap at the price plus the spread; the dividend less duty and a loss paying nothing; new businesses not owned for free; the excess sold down, and written off when there is no one to sell to; a round trip losing both spreads; never bought on debt and sold before the lender lends; save round trip; the window's wording; the format 39 fixture holding none and the format 40 fixture.

**Not built.** Shops in a fund; a chart of a fund's price. The investment house's terms are section 76.

## 76. The investment house's door: managed funds (milestone 5 step S5-01 F8; 26 December 2026)

What an investment house (section 72) opens for the owner. Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` sections 4.1 and 5.2. A house **at work** is a room with `ManagedSectors > 0` that is let, reachable, in working order and has staff, the same test as a staffed brokerage (section 74).

```
Slots        = sum of ManagedSectors over houses at work                3 each, never more than the ten funds
Managed      = the Slots funds with the highest Target > 0; among equals the larger stake, then the earlier sector
Cap_k        = StakeCapManaged (0.30) for a managed fund, else StakeCapOutside (0.10)
Spread_k     = FundSpreadManaged (0.03) for a managed fund, else FundSpreadOutside (0.08)
```

Everything else is section 75 with these two numbers in place of the outside ones: the price, the two points a day, the dividend and the duty do not change. Which funds are managed is settled once a day, on the targets as the day began. The owner does not pick funds from a list: a house takes the funds the owner aims highest in, so asking for more than a tenth of a sector is how a fund is handed to a house, and asking for more in a fourth fund takes the place of the lowest of three. Nothing new is saved.

**When a house stops.** A fund that is no longer managed falls back to the outside cap and spread, and what is held over the cap is then treated as in section 75, with one day of grace first:

```
day 1 over the cap:                  nothing is sold           (a house shut for a day costs nothing)
from day 2:                          sold down by StakeStepPerDay of the sector a day, at the outside spread
after BackedGraceDays (7) still over: also loses BackedDecayPerDay (0.1) of the excess a day, for nothing
```

The day of grace applies only where the cap came down. Where the owner asked for less, or businesses left the sector, selling starts the same day as before. A house that opens again within the day finds the stake untouched. From 30 percent, a fund whose house is gone for good is sold from 30 to 18 percent over the grace days and then sold and written down together until it rests at 10 four days later; about 1 point of the sector is lost for nothing.

**Measured** (`FinanceMeasurement.MeasureSectorFundsManaged`, the full tower of milestone 4, seeds 7 and 11, every fund managed and asked for in full from day 60; the grown tower has eight sectors, which three houses cover). A full position is bought in fifteen days for 71 million. From day 90 to day 150 it pays 1.11 to 1.12 million a day after duty, between 0.5 million on the worst day and 1.75 million on the best. The tower then gains 8.4 to 8.6 million a day, so the funds are about 13 percent of it, inside the spec's limit of 15, and the price is back in about 64 days. The spec's own estimate from step F0 was 90 million and 1.1 million a day: the cost came in lower because the price is set on smoothed profit a job, which was below the sixty-day mean when the buying was done.

| Constant | Value |
|---|---|
| `ManagedSectors` (investment house) | 3 |
| `StakeCapManaged` | 0.30 |
| `FundSpreadManaged` | 0.03 |

**On screen.** The Investments window says what the houses do today, or what one would do and how to get one. A managed fund reads "managed by your investment house"; one asked past a tenth with no house to take it says why it stops. The four buttons now aim as far as 30 percent once a house is at work. The inspector of an investment house has a row "Funds managed" naming the funds it manages now. None of it has been seen on screen.

**Tests.** `FundTests`: a house manages the three funds aimed highest in, at the higher cap and the narrower spread, and a fourth takes the place of the lowest; a house shut for a day costs nothing, and one gone for good sees the excess sold, then written down, to rest at the outside cap.

**Not built.** Choosing managed funds by hand; a fee to the house; funds for shops.

## 77. Commissions: pieces made in the tower (milestone 5 step S5-01 F9; 26 December 2026)

The owner as a customer of the tower. Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` sections 4.3 and 5.3. Six pieces in the catalogue carry a sector (`MadeBy`) and a number of days of work (`MakeDays`). The dealer never has them (they are left out of the bands of section 69, so the day's lots are what they were), and they are held, shown, kept and sold like any other piece.

| Piece | Class | Made by | Base price | Days |
|---|---|---|---|---|
| Household system | luxury | software and systems | 10,000,000 | 5 |
| Working tidal model | art | civil engineering | 14,000,000 | 8 |
| Private medical suite | luxury | medical devices | 18,000,000 | 10 |
| First working prototype | art | laboratories | 20,000,000 | 15 |
| Coachbuilt tower car | luxury | vehicles | 24,000,000 | 12 |
| Roof garden pavilion | luxury | construction | 32,000,000 | 20 |

```
Cost            = Price(day) * (1 + DealerSpread) * CommissionDiscount       0.10 and 0.95: 1.045 of the day's price
StaffAtWork_k   = sum of Staffed over the sector's let businesses, on the last business day
Commission(piece): refused NotOffered unless StaffAtWork >= CommissionMinStaff (36); InvalidValue if held or on order;
                   Receivership while the lender is in; InsufficientFunds. The whole Cost is paid at once, on Holdings.
Each day, after the businesses' own day, each sector works on its first open order if StaffAtWork >= CommissionMinStaff:
  today         = (Paid - Credited) / DaysLeft                                the last day takes whatever is left
  each business gets today * Staffed / StaffAtWork as Revenue (shown as Commission)
    Levy       += share * levy rate                                           the tower's, as on any revenue
    Supplies   += share * CommissionCostShare                                 0.7: materials, bought outside
    Profit     += share - levy - materials
  Credited += today, DaysLeft -= 1; at 0 the piece joins the holdings at the price paid
CancelCommission(piece): returns Paid - Credited, on Holdings
```

A sector without the staff does no work that day and takes nothing: the order waits, however long. A sector makes one piece at a time, in the order asked. Net worth counts an open order at what calling it off would return. The hiring rule (section 29) does not see commission revenue, so an order does not make a business hire.

**What it costs and what comes back.** The spec priced a commission at 0.8 of the outside price and passed the whole price to the makers as profit. Built that way it was a pump: the piece cost 0.88 of the day's price and sold at once for 0.90, and an owner holding 30 percent of the sector got another 26 percent back. So two things changed. The price is 0.95 of what the **outside dealer** would ask, 1.045 of the day's price: under any dealer's ask (1.07 through a brokerage, 1.10 without) and well over what the piece sells for (0.93 or 0.90). And seven tenths of the price is the makers' materials, so what returns to the tower is the levy (5 percent) and the owner's share of a 25 percent margin after duty: 6 to 7 percent with a tenth of the sector, 10.5 percent measured with the full 30 (`CommissionTests.ACommissionReturnsFarLessThanItCostsEvenWithTheLargestStake`). Ordering a piece to sell it loses money in every case at the price of the day.

What a commission is for: a piece of standing the owner can have on any day without waiting for the dealer's draw, a little cheaper than outside, with the money spent among the tower's own tenants, who earn more on those days.

| Constant | Value |
|---|---|
| `CommissionDiscount` | 0.95 |
| `CommissionMinStaff` | 36 |
| `CommissionCostShare` | 0.7 |

**Save format 41.** `Estate.Orders`: each open order's piece, day ordered, days of work left, price paid and the part already passed on. An older save has none.

**On screen.** The Estate window gains "Made to order in your tower": the six pieces, each with what it costs here, what it would sell for and cost to keep, or the days of work left and what calling it off returns, or that it is yours. A piece its sector is too small for says how many staff the sector has and needs. Buttons: Order, and Call off while it is on order. None of it has been seen on screen.

**Tests.** `CommissionTests`: the dealer never offers the six; paid at once, an equal share a day to the sector with the levy on it, delivered on the last day; a sector without the staff waits and takes nothing, and calling off returns the rest; what comes back with the largest stake; one piece at a time and orders through a save; the format 40 fixture holding none and the format 41 fixture.

**Not built.** Pieces arriving as freight through the dock; a commission that several sectors work on; businesses hiring for an order.

## 78. The data hall: racks of compute (milestone 5 step S5-01 F10; 26 December 2026)

The fourth of the owner's rooms. Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` sections 4.3 and 5.4. The data hall (`room.data_hall`) is a room the tower runs: six cells, 25,000,000 to build, 80,000 a day whatever it holds, 40 places for racks (`RackSlots`), a maintenance need, noise of 0.6 over 8 cells, and 60 units of power and 24 of water, the largest draw of any room (the next is 10). It is earned by the research node "The data hall" (300 points, after "The owner's rooms", with 24 software staff at work).

```
BuyRacks(n):  n * RackPrice (6,000,000), new, no spread. Refused NoRackSpace if Racks + n > sum of RackSlots,
              Receivership while the lender is in, InsufficientFunds.
SellRacks(n): n * Health * RackPrice * RackResaleShare (0.5), where Health = RackHealth / Racks, the cluster's average
RackHealth  = sum of the racks' health: +1 for each new rack, and each day RackHealth *= (1 - RackAgeingPerDay)    0.004
              half in about 173 days, whether or not the racks ran
Each day, after the businesses' day:
  Output    = sum over halls of racks standing there * Health * utility ratio of the hall      (section 40)
              a hall that cannot be reached or is out of order makes nothing; the halls fill in the order built
  Demand    = ComputePerStaff (0.05) * staff at work in software, laboratories and finance      tower-wide
  Inside    = min(Output, Demand)
  Income    = Inside * ComputeInsidePrice (30,000) + (Output - Inside) * ComputeOutsidePrice (12,000) * (1 + ComputeCycleGain (0.1) * Cycle)
              posted on ComputeSales, counted as income
  Cover     = Inside / Demand
Research of every laboratory the next day *= 1 + ComputeResearchGain (0.2) * Cover                (section 53)
Standing   += floor(racks with a place * Health * RackPrestige (2))                               (section 70)
```

A rack counts in net worth, and behind the debt (section 71) at half, at what it would sell for: half its price the moment it is bought, and less every day. Racks are not sold when the lender comes in; nothing may be bought then. Racks left without a place when a hall is demolished make nothing, give no standing, still age, and can be sold.

**What it is worth.** Over its whole life a rack makes 1 / 0.004 = 250 rack-days of compute. Used by the tower's own businesses that is 7.5 million against a price of 6 million, most of it in the first year; sold outside it is 3 million and never pays (`ComputeTests.ARackUsedInsideEarnsBackItsPriceInAboutTwoHundredDaysAndOneSoldOutsideNeverDoes`). So a cluster pays in proportion to the software, laboratory and finance staff in the tower: twenty staff a rack. A full hall wants 800 of them. Past that it is a showpiece with a running cost, which is what the spec asked for. The research gain is on top.

| Constant | Value |
|---|---|
| `RackSlots` (data hall) | 40 |
| `RackPrice` | 6,000,000 |
| `RackResaleShare` | 0.5 |
| `RackAgeingPerDay` | 0.004 |
| `ComputePerStaff` | 0.05 |
| `ComputeInsidePrice` | 30,000 |
| `ComputeOutsidePrice` | 12,000 |
| `ComputeCycleGain` | 0.1 |
| `ComputeResearchGain` | 0.2 |
| `RackPrestige` | 2 |

**Differences from the spec.** Demand is counted over the whole tower, not within reach of each hall. The businesses' books do not change: what they pay for compute is taken to be inside the supplies they already buy, so the 30,000 is new income to the tower and not a new cost to a tenant. Efficiency is 1 until the training runs of step F11.

**Save format 42.** `Estate.Racks`, `Estate.RackHealth`, and the last day's `ComputeOutput`, `ComputeInside` and `ComputeCover`; the ledger line `ComputeSales` (26). An older save holds none.

**On screen.** The Estate window gains "The data hall: compute": places filled, health, what all the racks would sell for, what is made and who uses it, the day's income, the research gain and the standing, with buttons to buy or sell one or ten racks. The hall is drawn as ten cabinets of four places that fill as racks are bought, with a lamp that is green while it runs. The inspector says how many racks it holds and how much of its power and water reaches it. The budget has an income row "compute sold", and the toolbar an icon. None of it has been seen on screen.

**Tests.** `ComputeTests`: racks need a place and cost a fixed price; inside first, the rest outside for less, ageing; a rack's lifetime inside and outside; the research gain in full and in part; selling by health; a hall out of order or short of power; save round trip; the format 41 fixture holding none and the format 42 fixture.

**Not built.** Reach from a hall to its users; an alert for a hall short of power; racks arriving as freight. Training runs are section 79.

## 79. Training runs, the owner's goals, the crown and the lender's order (milestone 5 step S5-01 F11; 26 December 2026)

Four small things that close the owner's wealth. Spec: `Docs/03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md` sections 4.3, 5.4 and 6.

**Training runs.** A second use for research points once the tree is done, beside the standing programmes of section 68.

```
Efficiency  = 1 + TrainGain (0.05) * TrainingRuns
Output      = (section 78's sum) * Efficiency
TrainingRun: costs round(TrainBaseCost (500) * TrainCostGrowth (1.5) ^ TrainingRuns) research points
             refused NoRackSpace with no rack or no hall, NotEnoughResearch without the points
```

The runs are the owner's for good: they stay when racks are sold and bought again. Run 1 costs 500 points, run 5 about 2,500, run 10 about 19,000, so the gain is steep to buy and has no cap of its own. Efficiency multiplies what is sold inside and outside alike and the research gain only through the cover.

**Scenario goals.** Two metrics join section 66: `Standing` (10), the owner's standing as shown in the Estate window, and `InvestmentIncome` (11), what coupons and dividends paid after duty on the last settled day. One shipped scenario uses the first: **The collector** (`scenario.collector`), on the small let tower with 90M and 20 days: build the owner's residence (which needs the tenth floor), reach a standing of 50, and still have 10M in hand. Five floors and the residence take about half the money, and the dealer's lots give about one point of standing for each million, so the scripted owner in `ScenarioTests` wins on day 16 to 18 while keeping 20M back. No shipped scenario uses investment income yet.

**The crown.** `CrownRank = max(0, standing rank - 2)`: nothing below the third rank, then a plain crown, a lit crown and the great crown at ranks three, four and five (standing 300, 800 and 1,600). The Estate window says which the roof wears. The crown is drawn on the roof: `CrownArt` (simulation side, plain shapes like the toolbar icons) puts it on the widest unbroken run of floor on the highest floor, sized down on a roof under twelve cells and left off one under two, and `TowerView` redraws it when the crown rank or the roof under it changes. The plain crown is a parapet with a gilt cap, a finial at each end and a mast; the lit crown adds stepped tiers with lit windows and a beacon; the great crown adds a spire, fins and a sunburst. Preview: `LookTests/m5-art/RoofCrownPreview.png`, drawn from the same shapes. Tests: `CrownArtTests`.

**The lender's order.** Nothing new is built here; the rule of sections 71, 74 and 75 is now tested as a whole. Before the lender lends, the bonds, the precious resources and the sector funds are sold, in that order of certainty, and the fund targets are cleared. Art, luxury goods, racks and pieces on order are kept. While the lender is in, nothing may be bought, ordered or commissioned; everything may be sold.

| Constant | Value |
|---|---|
| `TrainGain` | 0.05 |
| `TrainBaseCost` | 500 |
| `TrainCostGrowth` | 1.5 |

**Save format 43.** `Estate.TrainingRuns`. An older save has done none.

**On screen.** The data hall part of the Estate window gains a "Training run" button and a line with the runs done, what they add, and what the next costs against the points in hand. None of it has been seen on screen.

**Tests.** `TrainingTests`: a run's cost, gain, rising price and refusal, kept through a sale and a save; the two goal metrics; the crown by rank; what the lender sells and what is kept; the format 42 fixture with no runs and the format 43 fixture.

**The closing run (step F12).** No new rule: the whole of sections 69 to 79 on one tower. `WealthBalanceTests` loads the milestone 4 reference tower (`M4ResearchTower.sav`, 180 rooms, about 8M a day), adds the residence, two galleries, the data hall, a bank branch, a brokerage and an investment house, and runs it beside the same tower left alone. The owner follows one rule each morning: every fund at its full target, racks up to the tower's demand five at a time, every commission and dealer's lot that leaves 60M in hand, and bonds 25M at a time.

| After | Cash, owner / alone | Net worth, owner / alone | Standing (rank) | Pieces | Racks | Carrying cost | Investment income |
|---|---|---|---|---|---|---|---|
| 40 days | 69M / 363M | 297M / 363M | 171 (2) | 18 | 10 | 64k a day | 454k a day |
| 80 days | 105M / 676M | 618M / 676M | 324 (3) | 24 | 19 | 138k a day | 826k a day |
| 120 days | 94M / 946M | 910M / 946M | 612 (3) | 30 | 19 | 301k a day | 975k a day |

The owner turned about 850M of cash into things and ended 36M (4%) poorer in net worth than the tower that kept the cash: the spreads, the ageing of racks and the carrying cost are the price of the show, and the funds' income pays most of it back. The tower was solvent on every day and its lowest cash was 20M. The pile of idle cash that milestone 4 closed with (946M by day 120) is what the system is there to absorb, and it does.

A trader with perfect sight of the outside cycle (all funds in while the cycle will be higher 5, 15 or 30 days on, all out while it will be lower) ended 55M, 42M and 53M *behind* an owner who simply held every fund, on a tower netting 1,014M over the 120 days: minus 4 to 5 percent, against the specification's bound of plus 3. The spread and the daily step on a stake cost more than the timing gains. The same for single pieces is `BrokerTests` (section 74).

**What the run found and left.** The vault found no room on this tower (it has no basement floor to spare), so the reference save holds no vault units; `VaultTests` covers them. Fund prices swing by 300k to 400k a job across a cycle, wider than the specification expected; since timing them still loses, they are left. Investment income is a goal kind no shipped scenario uses yet.

**Tests.** `WealthBalanceTests.AnOwnerWhoBuysEverythingStaysSolventAndIsNoRicherForItInCash`, `ATraderWhoSeesTheCycleDoesNoBetterThanOneWhoHolds`, `TheWealthReferenceSaveHoldsFundsHoldingsAndRacksAndKeepsRunning` (`M5WealthTower.sav`, save format 43, day 80 of the tower's life), and two measurements run by hand.

## 80. Where a skybridge may stand, and how many (milestone 5 step S5-02; 26 December 2026)

Two loose ends of section 65. **The limit of four is a first value, not the owner's ruling;** it is the `MaxCount` cell of the skybridge's row in `Rooms.csv`. Nothing is saved, so the save format does not change.

**The end of the floor.** A room whose `PlacementRules` hold `OutsideEdge` must stand at an end of its floor: on its west side or on its east side there is no floor between it and the edge of the plot. A bridge in the middle of a floor is refused (`NeedsOutsideEdge`). Floor is carried from below (ADR003), so in practice a bridge takes the last cells of a floor that is already there.

`faces out = no floor on its level from its west edge to column 0, or none from its east edge to the last column`

**It stays there.** Floor that would wall in a bridge is refused (`ClosesOutsideEdge`), whether it is laid by hand, by a room laying its own floor (the rule of 26 December 2026) or by a shaft. A gap does not help: any floor between the bridge and the plot's edge on that side closes it. A bridge that faces out on both sides may lose one of them. Demolish the bridge and the end of the floor is free again.

**How many.** `MaxCount` on a room: the most of it a tower may hold, 0 for no limit. The skybridge has 4 (`TooMany` for a fifth). The neighbouring towers are finite, and a tower with a bridge at the end of every floor is not the picture the owner agreed to. Demolishing one frees a place.

**Earlier saves.** A tower saved before the rule keeps every bridge it has, wherever it stands and however many there are; they work as before. A bridge that is already walled in cannot be closed again, so floor can still be laid on its level. Only new bridges meet the two rules.

**Tests.** `MidTowerTests.ASkybridgeNeedsAnEndOfItsFloorAndATowerHoldsOnlySoMany`, `ABridgeWalledInBeforeTheRuleIsLeftAlone`. The full-tower runs of `MilestoneFourTests` now put their bridges at the ends of floors; their results are unchanged.

**Not built.** Falling returns from the second bridge on. The neighbouring towers drawn in the skyline. Which side a bridge faces shown in its picture.

## 81. Playing on after a lost scenario, and the scenario from an empty plot (milestone 5 step S5-02; 26 December 2026)

Two loose ends of section 66. **The goals and the days of the new scenario are first values, not the owner's ruling.** The save format does not change: playing on is one more value of the scenario's status, which an older save never holds.

**Playing on.** A lost scenario closes the tower (section 66). The goals window now offers "Play on as a sandbox". It is the command `PlayOn`, valid only while the scenario is lost:

- the scenario's status becomes `PlayingOn`. The loss and its reason stay on the record; the scenario is not judged again, so goals met later do not turn it into a win;
- nothing more can be lost (`FailureEnds` off), and building is allowed again;
- if the lender had closed the tower, the lender comes back on sandbox terms (section 52): the loan stands, a new term starts, and the term that ran out counts as a missed term, so the loan costs more. It is the same thing a missed term does in a sandbox, so playing on is not a way to shed a debt.

The window says all of this before the button is pressed, and the top bar reads "Goals: lost, playing on" afterwards.

**First charter, from an empty plot.** `scenario.first_charter`, the first row of `Scenarios.csv` and the natural base for a guided first tower (S5-08):

| | Value |
|---|---|
| Start | An empty plot, the standard starting money, rooms earned through research |
| Goals | 180 residents; 3 shops let; 20,000,000 in hand |
| Days | 15 |
| Lost by | The last day closing with a goal unmet (a receivership term running out would lose it too, though fifteen days is too short to reach one) |

Homes fill as soon as they are built, so the first two goals can be met on the first day by spending nearly all the starting money. The third is what takes time: the tower has to earn the money back. The scripted player builds a lobby floor with three shops and eight floors of nine homes on the first morning, is left with 2.3M, and wins on day 12 (seed 7). A player who does nothing loses on day 15 with all the money and no tower.

**Tests.** `ScenarioTests.ALostScenarioCanBePlayedOnAsASandbox`, `TheEmptyPlotScenarioStartsWithNothingBuiltOnTheStandardMoney`, and `EveryShippedScenarioCanBeWonAndLostByAScriptedPlayer`, which now plays six scenarios (the sixth is section 79's collector).

**Not built.** Steps and hints for the first charter (that is the guided tower, S5-08). A record of scenarios won and lost across games.

## 82. A business that loses money leaves its room (milestone 5 step S5-02; 26 December 2026)

The gap left in section 29: a business that lost money let staff go down to the floor and then stayed for ever. **Every number here is a first value, not the owner's ruling,** and each is a cell in `Balance.csv`. Save format 38: two numbers on a room.

It applies to businesses with revenue of their own (the plain office and every sector office). Homes are not judged on money, and shops already leave when customers stay away (section 6).

**The trend.** A business's profit is smoothed, so one dear delivery of parts or one day out of order is not a bad week:

`ProfitTrend += (the day's profit − ProfitTrend) / LossTrendDays` (4 days). A new tenant starts at zero.

**Counting.** Once a day, after the books of section 29:

`ProfitTrend < 0: Losses += min(1, −ProfitTrend / the day's rent)`
`ProfitTrend ≥ 0: Losses −= LossRecoveryPerDay` (0.5), never below zero

So a loss the size of the rent counts a full day and a small loss counts a little: there is no cliff. No day counts more than one.

**Warning and leaving.** At `WarningShare × LossGraceDays` (3 of 10) the room is warned about, with the same alert row and the same look as an unhappy tenant, reading "losing money". At `LossGraceDays` (10) the business moves out, with `Losses` as the reason. Ten is the fastest it can be: ten days in a row each losing a full day's rent. A lower rent, a lower levy, a supplier or a kitchen within reach, more of the workers it needs, or the end of a slump all turn the trend, and the count then runs back down.

**The empty room.** It keeps the reason. For `LossVacancyDays` (5) after a failure it lets slowly, from nothing on the day itself up to the usual chance (a smooth step), then as any other room. The inspector says so, and what would help the next tenant.

**What the player sees.** The business table has a row "Days of losses" with the smoothed profit and the rule in words; the room's lines show "Losing money: 3.4 of 10.0 days"; the alert list names the room; the empty room says a business failed there and how long it will let slowly.

**Measured** (`LossTests.MeasureBusinessesLeavingForLosses`, seeds 7 and 11, 120 days on the small and large sample towers, 60 days on the building bot's tower from an empty plot). At the shipped rents and levies no business leaves any of them. Through the slumps (the cycle reaches −0.75 on day 80) up to 19 of the large tower's 146 businesses are losing money and up to 7 are warned, and they recover as the cycle turns. Days 3, 6 and 10 of a new tower are unchanged (62, 72 and 92 rooms). One office alone with its rent raised to 1.6 times is warned after 14 days and leaves after 27, because it first lets staff go and its loss is about a fifth of its rent a day. The rule bites a tower that is run badly, not one that is run as shipped; whether it should bite harder in a slump is for the balance pass (S5-10).

**Earlier saves** read both numbers as zero, so every business starts with a clean count.

**Tests.** `LossTests`: the warning comes days before the move-out and never before the grace days; a loss put right is forgiven; a small loss counts less than a large one; one bad day is not a bad week; homes and shops are not judged, and `LossGraceDays` of 0 switches the rule off; the count comes through a save.

**Not built.** A prospective tenant that judges whether a business could profit in the room before taking it (today the room only waits). Shops leaving over losses directly, not through their customers. A notice to the player when a slump is about to push businesses under.

## 83. Small incidents: a medical call, a small fire, a theft (milestone 5 step S5-02; 26 December 2026)

Open decision OD-20, option A: small events the tower's own services answer, not disasters. **Every number here is a first value, not the owner's ruling,** and each is a cell in `Balance.csv`. Save format 38: the last incident and how shaken the tenant is, on a room. Ledger line `Incidents` (23).

**Who can have one.** A room with a tenant in it and a way in: a home, a workplace or a shop. Not an empty room, a lobby, or the tower's own facilities.

**The chance, once a day, after the breakdowns.** One draw per room decides whether anything happens and which kind:

`medical = IncidentMedicalPerPersonDay (0.0003) × (residents + staff of the room)`
`fire    = IncidentFirePerDay (0.001) × (1 + IncidentFireWearGain (8) × Wear)`
`theft   = IncidentTheftPerVisit (0.0002) × yesterday's customers` (shops only)

So a full office has a call about once in five months, a worn room burns several times as often as a kept one (maintenance bays lower the chance by lowering wear), and a busy shop is robbed more than a quiet one. Nothing happens before day `IncidentStartDay` (5), so a new tower's opening is as before; a negative start day switches incidents off. The draws use a stream of their own, started from the saved random state and the day, so no other draw in the tower moves because incidents exist, and the same save has the same incidents.

**The answer.** A clinic answers a medical call; a security post answers a fire and a theft. `cover` is how well the best working one reaches the room, 0 to 1, by the route without queues, as for a maintenance bay (section 46). Where nothing of the tower's reaches, the city's services come.

**What it costs.**

`bill = full cost × Lerp(1, IncidentCoveredCostShare (0.15), cover)`, full cost 30,000 (medical), 150,000 (fire), 40,000 (theft)

It is paid on the day on the `Incidents` line of the books. A fire also adds `IncidentFireWear (0.1) × (1 − cover)` to the room's wear. Cover lowers both evenly: there is no cliff.

**What the tenant thinks.** `IncidentHurt = max(itself, IncidentHurtMax (0.6) × (1 − cover))`, fading by `1 / IncidentMemoryDays` (4) a day. While it lasts it is a part of satisfaction of its own, "A badly handled incident", with weight `SatWeightIncident (3) × IncidentHurt` and value `1 − IncidentHurt`: like quiet, a room with no incident is scored exactly as before. An incident answered in full leaves no mark. A tenant who moves out takes the memory along.

**What the player sees.** The alert list has a row for each incident of today and yesterday, naming the room, what happened, which room answered and how well, and the bill; the room's lines keep "Last incident" for a week; the satisfaction breakdown names the part; the budget has an "Incidents" row.

**Measured** (`IncidentTests.MeasureIncidents`, seeds 7 and 11, 60 days, sample towers, which have no clinic or security post in reach, so this is the worst case). Small tower (47 rooms): about 20 incidents, 26,000 a day against 3.1M of rent a day. Large tower (365 rooms): about 125 incidents, two a day, 135,000 to 165,000 a day against 19M of rent. That is under 1% of rent, and nobody moved out over an incident. With full cover the bill is 15% of that.

**Earlier saves** read every room as never having had an incident.

**Tests.** `IncidentTests`: an unanswered fire costs in full, shows on its own ledger line, wears the room and is forgotten in days without a warning; a security post next door answers a fire cheaply and a clinic a medical call, and neither does the other's work; cover lowers the bill evenly; nothing before the start day, and the rule can be switched off; empty rooms, lobbies and facilities have none; incidents move no other draw and come through a save; at shipped numbers they are under a twentieth of rent on the large tower and drive nobody out.

**Not built.** A fire that spreads or closes a room, an injury that takes a worker off the job, a theft that takes stock: each incident is a bill and a mood, nothing more. A facility's capacity does not limit how many incidents it answers in a day. No sound or picture in the room. The player cannot force one from the debug console.

## 84. More goods: parts made in the tower, a maker with two inputs, vehicles used in the tower (milestone 5 step S5-02; 26 December 2026)

The three things section 44 left unbuilt. **Every number here is a first value, not the owner's ruling,** and each is a cell in `Rooms.csv` or `Balance.csv`. Save format 38: a second input shelf on a room and which shelf a load of porters is for. Chains stay two steps at most (GamePillars): bay, maker, user.

**Parts made in the tower: the fabricator bay** (`room.fabricator`, 4 cells, 1.5M, 9,000 a day fixed, power 10, water 2, noisy). It is the tower's own room, like the growing bay: no tenant, no staff, no input. It makes `ProducePerHour` 12 parts an hour onto a shelf of 240 and sends up to 8 carts an hour. It is opened by the research that opens medical device makers.

A maker ordering an input (section 44) now looks first for a shelf of that kind in the tower that makes it and has whole carts to spare, the nearest by freight route; only if there is none does it order from outside through a dock or the lobby. On arrival the maker pays

`units × (inside share × PartsInsidePrice (80) + outside share × PartsOutsidePrice (100) × the cycle of section 44)`

and the inside part comes to the tower on the `GoodsSales` line, as food from the growing bay does. So a bay saves a maker a fifth on parts whatever the outside cycle does, earns the tower 80 a part, and frees the dock's carts. One bay at full output covers four vehicle makers or a dozen device makers; with two makers it roughly pays its upkeep, with more it earns. Porters who cannot get there put the parts back on the bay's shelf.

**A maker with two inputs: the vehicle office.** `RoomDef.Input2Kind / Input2PerUnit / Input2Capacity` give a maker a second input shelf. The vehicle office now needs 3 parts and 0.25 of general goods (fittings) for each vehicle, on shelves of 120 and 40. Section 44's rule becomes

`made = min(section 43's made, InputStock / InputPerUnit, InputStock2 / Input2PerUnit)`

and both are used in step, so a maker short of one input makes nothing and uses up none of the other. Each shelf is ordered for by itself, by the same rule and at the price of its own kind; a new tenant arrives with both full. Fittings come only from outside (nothing in the tower makes general goods). The second input was first tried at 0.5 a vehicle; the freight it took from the lobby of a tower with no dock was enough to move the growing bay's payback test, so it is 0.25.

**Vehicles used in the tower: the air taxi deck's fleet.** The deck now holds vehicles (`StockKind` Vehicles, shelf 40) and wears out `GoodsPerHour` 0.2 an hour, 4.8 a day. It restocks like a clinic does with devices: from a vehicle maker's shelf in the tower first, at `VehiclesInsidePrice` 700, otherwise from outside at `VehiclesOutsidePrice` 900 times the cycle, and the tower pays on the `FacilitySupplies` line (about 3,400 to 4,300 a day). A new deck comes with its fleet. As the fleet runs down the deck flies fewer:

`people per arrival = max(1, round(ArrivalBatch × Lerp(FleetShortShare (0.5), 1, StockFactor)))`

with section 34's `StockFactor`, so it is a smooth fall to half, never a stop. Any entrance that uses goods follows the same rule; the deck is the only one. What the maker does not sell to a deck is exported as before.

**Conservation.** The goods ledger's held total includes the second shelf. Parts taken from the bay were counted as made there and are counted as used when made into something.

**Earlier saves.** A vehicle office in a save from before this step is given a full second shelf, and a deck its full fleet, both counted as bought. The save is told apart by a mark of its own in the state (`GoodsRules`), not by its format number, because other work reached format 39 before this step was merged; once loaded it carries the mark and is not filled again.

**What the player sees.** The maker's lines show each input on hand and say which is missing; the deck's lines show its fleet, what it costs and how often it flies; the build tooltips of the bay, the vehicle maker and the deck say all of this; the budget row reads "Clinic, kitchen and fleet supplies".

**Tests.** `GoodsChainTests`: makers take the bay's parts before any from outside and their payment comes to the tower, and they order outside again when the bay is empty; the vehicle office needs both inputs and uses them in step; the deck takes vehicles from the tower's maker first, flies half without a fleet and in full with one; with no maker its vehicles come from outside; the chain adds up and comes through a save.

**Not built.** A picture and a toolbar icon of its own for the bay (it uses its group's). The deck's outside worker pool does not shrink with its fleet, only the people per arrival. Vehicles for the parking garage or the docks. Storage for parts. A third input.

## 85. Noise by time of day (milestone 5 step S5-02; 26 December 2026)

What section 41 left unbuilt. No save format change: it is worked out from the layout. **The numbers are first values, not the owner's ruling.** Whether noise alone may empty a room is unchanged (it cannot) and is still the owner's to rule.

**When a nuisance is made.** An emitter has `Hours`: at any hour (the default, and every emitter before this), by day, or in the evening and at night. The lounge is heard at night. The loading dock, the parking garage, the air taxi deck and the fabricator bay are heard by day. Plant rooms, stations, the docking port and every smell stay at any hour.

**Two fields.** Each kind of nuisance is worked out twice by section 4's rule: once from what is made by day (any-hour and day emitters) and once from what is made at night (any-hour and night emitters). Section 41's load is taken for each: `LoadDay` and `LoadNight`.

**How much the tenant minds each.**

```
NuisanceLoad = max(MindDay × LoadDay, MindNight × LoadNight)
home:       MindDay 0.5, MindNight 1      asleep at night, half of them out by day
workplace:  MindDay 1,   MindNight 0.1    few are in at night
other rooms mind both in full
```

It is the worse of the two, not their sum: a tenant bothered by day and by night is not bothered twice at once. Everything after the load (the quiet score, desirability, the tier, the satisfaction factor of section 41) is unchanged.

**What changes and what does not.** A room that is loud at any hour counts exactly as before, for every tenant. A lounge beside a home counts exactly as before; beside an office it now counts a tenth. A loading dock beside an office counts as before; beside a home it counts half. So the planning rule the player learns is: evening rooms by the offices, daytime rooms away from the offices, and neither beside homes if it can be helped.

**What the player sees.** The room's lines show the load by day and at night where they differ, and say how its kind of tenant minds each; each named source says "by day" or "in the evening and at night". The entity catalog lists each emitter's hours. The noise overlay still shows everything that is made at any hour.

**Tests.** `NoiseTests`: a lounge is minded in full by a home and hardly by an office; a loading dock in full by an office and by half by a home; a room loud at any hour counts exactly as before; the worse of day and night counts, not their sum.

**Not built.** An overlay that follows the clock. Hours of the emitting business itself (a lounge shut for want of customers is still heard). Shops are still bothered by nothing.

## 86. Noise that cannot be lived with (milestone 5 step S5-02; the owner's choice of 26 December 2026)

Asked whether noise alone can make a tenant move out, the owner chose "Yes, in the worst cases" on 26 December 2026. Until then it could not (section 41). No save format change. **The three numbers are first values, not his.**

**The rule.** Section 41's quiet factor keeps its form, and gains a part that depends on the nuisance load itself, the same for every tenant:

```
past    = Smoothstep(NoiseBearable 0.45, NoiseUnbearable 0.55, NuisanceLoad)
weight  = SatWeightQuiet × heard × (1 + NoiseWorstGain (2) × past)
value   = (1 − heard) × (1 − past)
```

`heard` is still the load times the tier's expectation. Below a load of 0.45 nothing changes: the factor is exactly section 41's. From 0.45 the factor weighs more and scores less, smoothly, and at 0.55 it scores nothing and weighs three times as much. There the noise alone takes satisfaction under the move-out line, and everything after that is the ordinary machinery of section 7: the grievance builds, the room is warned about with "Quiet" as the reason, the tenant leaves after the grace days, the empty room says why, and the next tenant is slow to take it while the noise is still there (the same factor is in a prospect's view of the room).

It is judged on the load and not on what a better tenant hears, so that one loud neighbour never does it: a tenant of a higher tier minds the same noise more (section 41) and loses the tier first (section 20), and only surroundings that are bad for anyone end a tenancy.

**What it means in a tower.**

| Where a home stands | Load | What happens |
|---|---|---|
| Beside one lounge, or one food counter | 0.40, 0.42 | As before: discontented, the tier at risk, the tenancy safe |
| Between two lounges | 0.53 | Warned on day 15, moving out on day 42, alone |
| Remove the lounges after the warning | 0 | The warning clears and the tenant stays |

Section 85 still applies first: a lounge is night noise, so an office between two lounges is hardly bothered.

**Measured** (`NoiseTests.MeasureNoisePastBearing`, seeds 7 and 11, 60 days). Small sample tower: worst load 0.21, nothing past bearable. Large sample tower: 3 of 362 rooms just past bearable (0.46), none warned, none left. A tower grown by the bot from an empty plot: worst load 0.40, nothing past bearable. So towers built before the rule lose nobody; it bites only where a home is boxed in by loud rooms.

**What the player sees.** The room's nuisance lines say when the noise is close to, or more than, a tenant will live with, under the named sources. The warning row and the empty room name quiet as the reason, as for any other move-out.

**Tests.** `NoiseTests`: one loud neighbour leaves the tenant discontented and in the room, at any tier; a home between two lounges is warned, has days, and then leaves, with quiet as the reason on the warning and the move-out; taking the noise away in time keeps the tenant; the extra weight comes in smoothly and a gain of 0 switches it off. `InvariantTests`' bad-neighbour chain now uses one food counter, since one on each side is past bearing.

**Not built.** A way to deaden noise other than distance and a floor between. A tenant who knowingly takes a loud room at a lower rent.

## 87. Evening venues, and opening hours that count (milestone 5 step S5-04, first group; 27 December 2026)

Spec: `Docs/03_Workflows/Specs/FeatureSpec_EveningVenues.md`. The owner's word of 27 December 2026 on the planned list: "Continue with the new rooms planned." Nothing new is saved.

**Four rooms a tenant rents**, all of an existing shop kind (section 32), so they need no new system: they add capacity to their kind, pay rent and the sales levy, and their tenant stays or leaves by the customer score like any shop.

| Room | Cells | Build | Upkeep | Rent | Jobs | Seats | Spend a visit | Expected visits | Kind | Hours | Goods | Neighbours |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Restaurant `room.restaurant` | 6 | 900,000 | 22,000 | 90,000 | 8 | 28 | 2,400 | 45 | meals | 11 to 23 | food, 1.5 a visit, shelf 200 | noise 0.5 over 6, odour 0.4 over 5 |
| Club `room.club` | 8 | 1,400,000 | 30,000 | 110,000 | 8 | 48 | 2,000 | 65 | leisure | 18 to 2 | general, 0.5 a visit, shelf 120 | noise 1.0 over 10 and vibration 0.5 over 5, at night |
| Gym `room.gym` | 5 | 700,000 | 15,000 | 62,000 | 3 | 20 | 1,100 | 45 | leisure | 6 to 22 | none | vibration 0.4 over 4, by day |
| Theatre `room.theatre` | 10 | 2,400,000 | 35,000 | 130,000 | 6 | 60 | 2,200 | 75 | leisure | 13 to 24 | none | crowd 0.6 over 6 |

All four are earned by one research node, "Evening venues" (`tech.venues`, 90 points, after "Leisure rooms", with 60 residents). Rent per cell is in the band of the small shops (12,400 to 15,000 a cell). All numbers are first values and untuned.

**Opening hours count.**

```
IsOpen(room) = OpenHour == CloseHour, or roomHour within OpenHour..CloseHour      roomHour as section 17; hours may run through midnight
ChooseVisitRoom skips a room that is not open
```

A room whose two hours are the same never closes (the garden). People already on their way when the doors close are still served, and people inside finish their visit, so nothing is cut off at the hour. With nowhere open for a purpose no trip is emitted, as before (section 23). This holds for the rooms that were there already: food counter 10 to 22, provisions shop 7 to 23, pharmacy 8 to 22, lounge 12 to 24.

**Leisure trips in the evening.** So that the evening rooms have an evening, the residents' `ToLeisure` curve gains hours: on work days 0.02 at 7:00 and 0.04 at 20:00 and 21:00 (with the 18:00 and 19:00 it had); on rest days 0.08 at 20:00 and 21:00 and 0.06 at 22:00 (with the daytime hours it had). A lounge loses its rest-day visitors of 10:00 and 11:00, who now find only a garden or a gym open, and gains the evening.

**Measured on a tower grown from nothing** (`MeasureATowerGrownFromNothing`, seeds 7 and 11, which has no venue): income a day on days 3, 6 and 10 is 2,148k, 2,579k and 3,442k against 2,152k, 2,575k and 3,445k before, and 2,193k, 2,534k on days 3 and 6 against 2,193k, 2,514k. The opening is not slower.

**Tests.** `VenueTests`: each venue draws people and its sales are levied; a theatre counts as leisure capacity and not as meals; all four wait for the one node and sit under Shops; the club is lit past midnight and dark in the morning; nobody sets out for a closed club and a garden never closes; a home beside a club minds it more than one beside a lounge and a gym hardly at all; a tower with all four runs ten days and loads again to the same two days.

**A test given more room.** `EconomyTests.AnUndersizedElevatorCrowdsThenWarnsThenEmptiesTheUpperFloors` ran 19 floors on two cars, where a tower loses from none to five tenants in a month. The new trip hours moved the draws, and in Unity's runtime the first tower lost none (it still lost two in .NET). The test now runs 20 floors, which loses three to ten, mostly from the top as before.

**Not built.** Pictures of the four rooms (they show the plain room until the art step S5-05). A show that starts at a set time. Outside visitors still do not go to leisure rooms (section 23).

## 88. More shops: the market hall, the outfitter and the bookshop (milestone 5 step S5-04, second group; 27 December 2026)

Spec: `Docs/03_Workflows/Specs/FeatureSpec_MoreShops.md`. Nothing new is saved and no rule changes: the three reuse the shop kinds of section 32 and the goods kinds of section 43.

| Room | Cells | Build | Upkeep | Rent | Jobs | Room for | Spend a visit | Expected visits | Kind | Hours | Goods | Neighbours |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Market hall `room.market_hall` | 8 | 1,100,000 | 24,000 | 100,000 | 8 | 30 | 1,000 | 110 | everyday goods | 7 to 21 | food, 2 a visit, shelf 600, spoils 4% a day | crowd 0.5 over 6 by day, odour 0.3 over 4 |
| Outfitter `room.shop_outfitter` | 4 | 520,000 | 12,000 | 54,000 | 3 | 10 | 2,400 | 22 | everyday goods | 9 to 21 | general, 1 a visit, shelf 80 | none |
| Bookshop `room.shop_books` | 3 | 400,000 | 9,000 | 40,000 | 2 | 8 | 1,300 | 30 | leisure | 9 to 21 | general, 0.5 a visit, shelf 60 | none |

All three are earned by one research node, "Shopping floor" (`tech.retail`, 70 points, once the tower has four shops). Rent per cell is in the band of the small shops. All numbers are first values and untuned.

**What sets each apart.** The market hall is the provisions shop at nearly three times the trade (110,000 a day of capacity against 36,000), and takes food from a growing bay or storage room first, like any food shop. The outfitter and the bookshop sell general goods: they do not spoil, and nothing in the tower makes them, so they always come in by freight. The bookshop is of the leisure kind but is reached by a shopping trip, so it is the one leisure room outside visitors come to (section 23 keeps them out of rooms reached by a leisure trip), and the one that is silent.

**Tests.** `MoreShopsTests`: each shop draws people and is levied; the capacity each adds to its kind; only the market hall holds food; an outside visitor is sent to a bookshop and not to a lounge; all three wait for the one node and sit under Shops; a home beside a bookshop or an outfitter hears nothing and one beside a market hall does; a tower with all three runs ten days and loads again to the same two days.

**Not built.** A shop kind of its own for clothes or books, with its own share of spending: that changes the split every existing tower runs on (and the saved demand table), so it belongs to the balance pass (S5-10) if the owner wants it. Pictures of the three rooms (S5-05).

## 89. Data links: the data relay and systems operations (milestone 5 step S5-04, third group; 27 December 2026)

Spec: `Docs/03_Workflows/Specs/FeatureSpec_DataLinks.md`. From the outside economy spec, which names data links as a common service beside the kitchen and fabrication (its section 4.3a). Built in the shape of the shared kitchen (section 51). The owner approved the two rooms by name on 27 December 2026 ("Continue with the new rooms planned"); how they work is this step's reading, and every number is a first value. Nothing new is saved.

**Who uses data.** A business with `DataPerStaff` above zero uses that many links a staffed job a day: software, systems operations and the three finance tenants 1; marketing and the laboratory 0.5. It already buys them outside, inside its supplies of section 29, at `DataOutsidePerLink` (400) a link. Nothing changes for a business with no relay in reach.

**The relay** (`room.data_relay`, a tower room with no tenant: 4 wide, from floor 10 up, 4,000,000, 45,000 a day fixed upkeep, 30 power, `LinkCapacity` 400, reach 12 floors, a maintenance need, noise 0.3 over 4). Each day, in `BusinessSystem`:

```
FloorReach(relay, room) = clamp01(1 - |floor difference| / (UtilityReachFloors + 1))        1 on its floor, 0 at 13 floors
ops_j       = min(LinkCapacity * OpsLinkGainMax, sum over systems operations offices of Staffed * OpsLinksPerStaff * FloorReach)
capacity_j  = LinkCapacity + ops_j                     a relay that is broken down or cut off carries nothing
relay of a business = the working relay with the best FloorReach to it
asked_j     = sum over its businesses of Staffed * DataPerStaff * FloorReach
Linked_i    = FloorReach * min(1, capacity_j / asked_j)                the relay's links are shared in proportion
Links_j     = min(asked_j, capacity_j)

business:  Supplies -= Staffed * DataPerStaff * Linked * (DataOutsidePerLink - DataInsidePerLink)
tower:     + Staffed * DataPerStaff * Linked * DataInsidePerLink        on the ledger line GoodsSales
```

`DataInsidePerLink` is 300. The saving is also in the business's full-staff margin. Reach is by floors and not by walking route, because data does not ride the elevator: it is the one service whose placement is about height alone. The budget row reads "Income: goods, meals and data links sold".

**Systems operations** (`room.office_systems_ops`): a tenant of the software sector, so it counts as software staff for research conditions, focus and funds. Against a software firm: technicians in place of professionals, revenue 13,000 a job against 15,000, wages 4,500, supplies 1,200, and it supplies twice the clients (`SupplyPerStaff` 3). Its staff add `OpsLinksPerStaff` (15) links each to a relay, by the relay's reach to their floor, up to `OpsLinkGainMax` (0.5) of the relay's own capacity: one full office beside a relay adds 180 of the 200 it can gain.

Both are earned by the research node "Data links" (`tech.data_links`, 200 points, with 24 software staff at work).

**The sums.** A full relay earns 120,000 a day against 45,000 upkeep and its power, so it pays back its 4,000,000 in about 53 days when 400 links are in reach: 34 software offices, or fewer with finance among them. With a full gain from systems operations it carries 600 and earns 180,000. A relay with ten software offices in reach earns 36,000 and loses money. Each linked job saves its business 100 a day (software: 1,200 a day an office, under 1 percent of revenue), so the relay is the tower's income more than the tenant's.

| Constant | Value |
|---|---|
| `DataOutsidePerLink`, `DataInsidePerLink` | 400, 300 |
| `LinkCapacity`, `UtilityReachFloors` (relay) | 400, 12 |
| `OpsLinksPerStaff` (systems operations), `OpsLinkGainMax` | 15, 0.5 |
| `DataPerStaff` | 1 (software, systems operations, finance), 0.5 (marketing, laboratory) |

**On screen.** The relay's inspector: links carried of what it can carry, the two prices, and the links its systems operations staff add. A business's inspector: "Data links", the share carried and what it saved. Not seen on screen.

**Tests.** `DataLinkTests`: nothing changes without a relay; a relay on the floor carries every link, the business saves and the tower is paid; a plain office is not carried; reach fades evenly and ends at 13 floors; an overloaded relay shares in proportion; systems operations staff add links up to half again; a broken relay carries nothing; the relay is refused below floor 10; save and load.

**Not built.** The delay to orbit and secure channels the spec mentions; the data hall's racks using links; data for homes; a price that moves with the cycle; a ledger line of its own (it would change the save).
