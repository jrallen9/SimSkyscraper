# Feature Spec: Outside Economy and Office Services

- **Kind:** Simulation system, with rooms, UI and an overlay
- **Milestone:** M2 follow-on (steps 1 to 3), M3 (steps 4 to 6: goods), M4 (policies on the cycle)
- **Status:** Draft 2 (24 December 2026): sectors added after the owner's idea of the same day. Step 0 measured (section 10a), step 1 built (Formulas.md section 28) and step 2 built (section 29, with a levy rate per kind of income that the owner asked for on 24 December 2026); steps 3 to 6 not started. No code is written yet.
- **Depends on open decisions:** OD-12 (chartered authority: rent plus a levy), OD-13 (R/C/W demand, option A), OD-09 (goods, import first), OD-10 (docking port as an entrance), OD-19 (setting: names below are placeholders until the brief exists).
- **Depends on features:** R/C/W demand (Formulas 22), service coverage (Formulas 21), outside visitors (Formulas 16), entrances. Goods (Formulas 11) are *not* needed for steps 1 to 5.
- **Source:** the owner's play notes of 24 December 2026, points 2 to 6, and the addition of the same day asking for futuristic themes on the goods and services that offices, homes and shops provide, need and turn into profit, satisfaction and demand. Point 1 (the early cash squeeze) is tuned elsewhere and only touched here where this spec finds a cause.

## 1. Player-facing summary

The tower is no longer a closed box that has to house everyone who works in it. People come in from outside to fill jobs, and residents can hold jobs outside, so a tower can be mostly offices, mostly homes, or a mix, and the player chooses. Outside is also a **cycle**: booms and slumps that change how many outside jobs and workers there are, what outside suppliers charge, and what offices earn. Offices are small businesses. Each buys the services it needs, either from outside suppliers (always available, dearer, and swinging with the cycle) or from supplier rooms inside the tower (cheaper and steady, but they take floor space, staff and a lift ride). A business that earns more hires more, and its new staff need homes and shops. So the player's central choice becomes: ride the outside economy, or build the inside one, and when.

## 2. Pillar check

Pillar 1 (vertical transport is the game): every new flow is a commute or a delivery through the entrance and the shafts, and the entrance capacity is what limits outside labour. Pillar on honest simulation (AntiPatterns, no black boxes): every term below is shown in the inspector or the demand panel. Pillar on buffers: the cycle moves slowly and is shown ahead of time, and nothing is a cliff.

## 3. What is wrong today (read from the code and Formulas, 24 December 2026)

These are findings from reading `DemandSystem` (`EconomySystems.cs`), Formulas section 8 and 22, and `Rooms.csv`. They are arithmetic on the shipped numbers, not a playtest measurement; step 0 below measures them.

1. **Office demand is capped by a fixed amount of labour.** Workplace demand is `-1.2 * jobBalance + ...`, where `jobBalance = (Jobs - Labour) / (Jobs + Labour)` and `Labour = homes' workers + 0.6 * min(catchment, throughput)`. A lobby's catchment is 60, so outside labour is a fixed 36 people, and each apartment adds only 1.8 workers while each office needs 12. **Measured in step 0 (section 10a):** with one lobby, an elevator and every room let, workplace demand reaches zero at 10 offices with no homes, 12 with 5 apartments, 16 with 10 and 20 with 20. Past that, an office the player builds stays vacant and pays no rent. (My first hand calculation said under 7 offices for 10 apartments; it left out the satisfaction and outside-pull terms, which are worth about +0.3 early on. The measurement is the number to use.)
2. **Homes and offices are tied to each other, not to the outside.** Residential demand uses the same `jobBalance` with the opposite sign, so when offices stall, homes are what the formula asks for. Nothing makes the outside world a real source of workers or jobs, and residents cannot work outside at all.
3. **Nothing from shops reaches office demand.** Commercial demand responds to spending against shop capacity; workplace demand has no commercial term. More shop variety cannot raise office demand today, whatever it does for shops. There is also only one shop (food counter), and one counter's capacity (48,000 a day) is met by about 100 people's spending, so commercial demand saturates at once.
4. **Shops and offices earn the tower nothing beyond rent.** The ledger has Rent, Upkeep, Transport, Structural, Charter, Interest and Construction. A sale produces no income because the commerce levy is not built (Formulas 9, Roadmap M4). So spending is a number that moves demand but not cash, which contributes to point 1 of the play notes (little to build income with). **This needs the levy; step 2 includes it.**
5. **Offices have no business.** An office's occupants appear with the tenant; its jobs are always counted as present. There is no revenue, wage, cost of supplies or profit, so there is nothing to hire against and nothing for services to improve.

## 4. Behaviour

### 4.1 The labour market (step 1)

Three pools, all shown in one panel (Jobs and workers):

```
Jobs             = hired jobs of occupied workplace, commercial and civic rooms
ResidentWorkers  = sum over homes of OccupantCount * WorkersPerOccupant
OutsideSupply    = sum over entrances of OutsideWorkerPool_e * ExternalLabourSlack(day)
OutsideJobsOpen  = sum over entrances of OutsideJobPool_e * ExternalJobIndex(day)
CommuteCapacity_e= ThroughputPerTick_e * TicksPerHour * CommutePeakHours      per direction
```

Fill order, which the player can read and which is the same one the people walk:

```
FilledByResidents = min(ResidentWorkers, Jobs)
FilledByOutside   = min(Jobs - FilledByResidents, min(OutsideSupply, InboundCapacity))
Vacant            = Jobs - FilledByResidents - FilledByOutside
Surplus           = ResidentWorkers - FilledByResidents
WorkOutside       = min(Surplus, min(OutsideJobsOpen, OutboundCapacity))
Unemployed        = Surplus - WorkOutside
SpareLabour       = Surplus - WorkOutside + (min(OutsideSupply, InboundCapacity) - FilledByOutside)
```

Residents prefer a job in the tower (shorter trip), so outside workers fill only what residents do not. Inbound workers use the entrance, the lobby and the shafts to reach their floor, in the existing commute trips; outbound residents walk from their home to the entrance in the morning and back in the evening (new trip purpose `ToWorkOutside`). So an office-heavy tower has a heavy morning up-peak, and a residential tower has a heavy morning down-peak, which is what the scheduling work was built to handle.

**What it means for demand** (replaces the `jobBalance` terms of Formulas 8, keeps every other term):

```
workerBalance = (SpareLabour - Vacant) / max(Jobs + SpareLabour, 1)         -1 .. 1
jobsBalance   = (OpenJobsForResidents - Unemployed) / max(OpenJobsForResidents + Unemployed, 1)
OpenJobsForResidents = (Jobs - FilledByResidents) + (OutsideJobsOpen_capped - WorkOutside)

rawW gains  +aW1 * workerBalance          (was -aW1 * jobBalance)
rawR gains  +aR1 * jobsBalance            (was +aR1 * jobBalance)
```

So office demand stays positive as long as there are people to staff offices, and stops falling only when the entrance cannot bring more in or the outside has no slack. The limit is now the lobby, which is a thing the player can build, not a constant.

**Unemployed residents** spend `UnemployedSpendShare` of the usual amount and are less satisfied (a new `Income` line in satisfaction later; in step 1 only the spending effect). **Residents working outside** bring wages home: their spending counts in full. A residential tower is therefore viable: homes, shops, and outside jobs.

### 4.2 Offices as businesses (step 2)

Each occupied office keeps a small business state, shown in its inspector:

```
Headcount_r      in [MinHeadcountShare * Jobs_r, Jobs_r]       hired jobs, moves by HireStepPerDay
Staffed_r        = Headcount_r * fillShare                    fillShare from 4.1, spread evenly
Revenue_r / day  = Staffed_r * RevenuePerStaff * TierRevenueMult[tier] * SectorIndex(day)
Wages_r / day    = Staffed_r * WagePerStaff
Supplies_r / day = sum over services s of need_s * Staffed_r * unitPrice_s        (4.3)
Rent_r / day     = rent charged (Formulas 9)
Profit_r         = Revenue - Wages - Supplies - Rent
Margin_r         = Profit_r / max(Revenue_r, 1)
```

The tower authority is paid by rent and a new **commerce levy** of `BusinessLevyRate` of Revenue for offices and of Sales for shops (OD-12, B). The player does not pay wages or supplies; they are the business's own money, so profit is the tenant's. What it drives:

- **Hiring.** `Headcount` rises by `HireStepPerDay` times `Smoothstep(MarginHireLow, MarginHireHigh, Margin)` and falls by `FireStepPerDay` times `Smoothstep(MarginFireHigh, MarginFireLow, Margin)`. Rising headcount raises `Jobs`, so it raises labour demand and, through 4.1, homes and shops.
- **Office demand.** A new term `aW4 * (avgMargin_offices - MarginNeutral)`: offices want to be where businesses are doing well, including because inside services make them cheaper to run.
- **Rent tolerance.** `RentScore` compares rent with fair rent (Formulas 9); a profitable office tolerates a higher slider, with the tolerance rising with margin. Leaving is by the existing grievance and grace days, never at the first bad day.
- **Revenue is cyclical** by sector (4.4) and **never negative**.

### 4.3 Services (step 3 onward)

An office has a **needs profile**: units of each service kind per staffed worker per day. For each kind the business buys from the inside supplier it can reach, else from outside.

```
insideShare_s = Coverage_r,s                    Formulas 6 and 21: reach by real route cost, capacity shared proportionally
unitPrice_s   = insideShare_s * InsidePrice_s * (1 + InsideInputMarkup_s)
              + (1 - insideShare_s) * OutsidePrice_s * (1 + OutsideCycleSensitivity_s * Cycle(day))
```

- **Outside is always available.** No office stops working because a supplier is missing; it pays more. No cliff.
- **Inside is cheaper and steady** (inside prices do not follow the cycle, only the supplier's input cost does), but costs floor space, upkeep, staff and traffic, and its capacity is limited, so overselling it makes it serve everyone proportionally worse.
- **A supplier room is a business too.** It has jobs, pays rent and the levy, and has its own needs (a print shop needs data comms and fabrication feedstock). Its customers are offices, so a tower with a supplier cluster raises its offices' margins.
- **Courier trips (not in this spec's first steps).** Deliveries are staff walking and riding between floors. In steps 3 to 5 coverage by route cost stands for it; step 6 makes deliveries real freight when freight exists, so nothing teleports.

### 4.3a Sectors (the owner's idea of 24 December 2026; reshapes 4.2, 4.3 and the order)

An economic **sector** is a data row, not code: construction, civil engineering, software, IT services, automotive, marketing, laboratory hi-tech, medical devices, and any added later. A sector's businesses are rooms (each office or workshop blueprint names its sector). A sector defines:

| Part | Meaning |
|---|---|
| Worker types | Which skill classes its jobs need: for example trades, technical, professional, research. Homes supply them by tier (Formulas 7.5) and outside labour supplies them in different amounts, so a research sector needs better homes and a construction sector needs more bodies |
| Inputs | Services and goods it consumes per staffed worker a day. **An input is the output of another sector, or a common service** (kitchens, fabrication, data links), or an outside supplier |
| Outputs | What it sells: to the outside world (revenue, 4.2), and to other sectors (inside sales: rent and levy to the tower, cheaper inputs to the buyer) |
| Cycle sensitivity | How much its outside revenue swings with the cycle (construction high, medical devices low) |
| Room roster | The rooms that belong to it, with space and nuisance that fit (a fabrication-heavy sector is noisy) |

**Affiliations** are the inputs between sectors, with an inside price and an outside price for each, exactly as in 4.3. The owner's chain: construction buys from civil engineering, which buys from software and IT. So the services of 4.3 stop being a separate list: they are the sectors' outputs. A business buys an input from the inside supplier it can reach (coverage by route cost, Formulas 6 and 21), else from outside at the outside price. Nothing stops without it; it costs more.

```
Sector chain (first three, all placeholders for names):
  Structural construction  --needs-->  Civil engineering  --needs-->  Software and systems
  each also uses common services: kitchens (grown-food), fabrication, data links
```

**Focus.** The player chooses what to concentrate on by building it. Two effects reward it, both smooth:
- **Cluster bonus.** A business gets a margin bonus of `ClusterBonus * Smoothstep(0, ClusterFull, sameAndAffiliatedStaffNearby)` from route cost to staff of its own and its supplier sectors, so a connected district of linked sectors earns more than the same rooms scattered. The inspector shows the line.
- **Specialisation exposure.** A tower leaning on one sector swings with that sector's cycle sensitivity (4.4); the HUD's exposure figure is per sector. Spreading out is safer and earns less. This is the "when to rely on the outside and when to build inside" decision at sector level.

No hard "focus" slot or lock-in in the first version: focus is what the player's rooms add up to. (An explicit charter focus, with a policy slot in M4, is an option for later.)

**Workers.** Each business has a worker mix by type, and `Staffed` of 4.2 is the *minimum* fill across the types it needs, weighted, so it softens: missing professionals cut output in proportion, never to zero. The labour market of 4.1 runs per type: homes by tier supply types; outside pools per entrance have a mix. This is what makes a software district want good homes nearby and a construction district want a big entrance.

**Goods (M3).** Sectors with goods outputs (automotive, medical devices, laboratory hi-tech) become producers in step 6, with recipes of one step. Until then their output is a *service-like contract* priced the same way, so no goods system is needed to start.

### 4.4 The outside economy (step 4)

One slow, deterministic **external cycle**, from the world seed and the day number, not a simulated market (as OD-09 recommends for prices):

```
Cycle(day)       = clamp(-1, 1, CycleAmplitude(day) * ( 0.6 * sin(2*pi*(day / CycleLongDays  + phase1))
                                                       + 0.4 * sin(2*pi*(day / CycleShortDays + phase2)) ))
CycleAmplitude   = CycleAmplitudeMax * Smoothstep(0, CycleRampDays, day)           quiet first days
```

Four phases are named for the player (Expansion, Peak, Contraction, Trough) from the sign and slope of `Cycle`. Every effect is a smooth function of `Cycle` (the cycle itself is smoothed with `CycleTauDays`), so there are no steps:

| Effect | Formula | Sign of the lesson |
|---|---|---|
| Outside jobs for residents | `OutsideJobPool_e * (1 + JobCycleGain * Cycle)` | Boom pays a residential tower; a slump leaves residents unemployed |
| Outside labour slack | `1 - SlackCycleGain * Cycle` | In a boom outside workers are scarcer, so inbound filling gets harder |
| Business revenue | `SectorIndex = 1 + SectorSensitivity_sector * Cycle` | Sectors swing by their own sensitivity (4.3a) |
| Outside service prices | `1 + OutsideCycleSensitivity_s * Cycle` | Boom makes outside suppliers dear; inside suppliers stay put |
| Visitors | pool times `1 + VisitorCycleGain * Cycle` | Shops feel it |

**The loop the player manages.** A tower leaning on the outside earns well in a boom and bleeds in a slump; one with an inside economy earns less in a boom and holds in a slump. The HUD shows the current phase, a forecast of the next `ForecastDays` days with growing uncertainty, and the tower's **exposure**: the share of income, jobs and supplies that depends on the outside. Costs of insulation (supplier rooms, upkeep) are paid all the time; benefits come in a slump. That is the maintenance-debt trap pattern on purpose.

### 4.5 Consumer variety (step 5)

Spending is split across **shop kinds**. Spending in a kind with no open reachable shop leaves the tower (leakage), and it is shown. Commercial demand is computed per kind, so a missing kind is a named reason to build ("residents want cheap meals and have nowhere to buy them"). A resident's and a worker's satisfaction gain a **Variety** term from how many kinds they can reach. Outside visitors already respond to variety (`VisitorVarietyBonus`, Formulas 16). Variety raises office demand through the office's own staff (workers who can lunch, shop and relax nearby are more satisfied and the office's `Staff` score rises) and through visitors to offices' clients; it does not need a special rule.

### 4.6 The futuristic theme (a setting layer on all of the above)

The goods, services and rooms are given a near-future, hard-sci-fi identity, 100 to 200 years out. All names are **placeholders pending the OD-19 setting brief and must not borrow names or terms from existing fiction**; the mechanics do not depend on the names. Each is a real input, output or need in the model above.

*Sectors (4.3a), placeholder names:* structural and orbital construction, civil and habitat engineering, software and autonomous systems, systems operations (IT), mobility and vehicle engineering (automotive, including ground, air and orbital lift vehicles), attention brokerage (marketing), advanced laboratories (hi-tech), medical devices and bio-fabrication. Chains the setting suggests: habitat engineering needs structural modelling software; construction needs engineering sign-off and fabricated parts; medical devices need laboratory output and fabrication; mobility needs software and fabrication.

*Services and goods that sectors buy (step 3 onward), the common ones every sector can use:*

| Kind (placeholder name) | What the office uses it for | Inside supplier room | Outside price follows |
|---|---|---|---|
| Fabrication (the print shop: prototypes, parts, secure documents of record) | Prints physical objects, signed paper, parts for its own gear | Fabricator bay | Feedstock prices |
| Systems and AI operations (IT) | Runs the office's models, security, backups | Operations floor | Talent market |
| Data links (data comms) | Bandwidth and secure channels, with the delay to orbit and other stations a real cost | Relay and routing hub | Link capacity |
| Attention brokerage (marketing) | Buys reach in the feeds and public channels | Brand studio | Boom and slump |
| Grown-food kitchens (catering) | Meals from hydroponic and vat produce | Central kitchen | Food import price |
| Credential and labour brokerage (HR) | Finds, vets and contracts staff; raises the inbound pool | Talent bureau | Labour slack |

*Consumer shops (step 5):* a vat-grill and noodle counter (the food counter, reskinned), an oxygen and tea lounge, a compounding pharmacy (medicines made on request), a fabrication boutique (clothes and objects printed to measure), immersion pods, a low-gravity gym. Each is a shop kind for 4.5 and may need goods from M3.

*Residents' needs and satisfaction (step 5 onward):* clean water and air quality (utilities, M3), data bandwidth (a home that is on a poor link is less satisfied), grown-food variety, and leisure through immersion and low-gravity sport. These feed the existing `Goods`, `Utility` and `Variety` terms of satisfaction.

*Goods for M3 (step 6):* water and recycled-air filters, fabrication feedstock (powders and resins), hydroponic and vat produce, compounding stock for medicines, and data hardware. Each is an import good with a slow price wave tied to `Cycle`, and each has a provider in the tower who can produce some of it (OD-09 option B).

*Exotic exposure.* Outside is not only a city: some jobs and clients are orbital and some goods come through the docking port. With OD-10 (option A) the docking port is an entrance with its own pools: higher wages and prices, a slower, larger, scheduled arrival. This is the late-game answer to "the outside is also a place the player connects to".

### Faucets and sinks

| Flow | Direction | Source or destination | Scales with |
|---|---|---|---|
| Rent from offices and suppliers | income | Tenants | Rooms let; rises with margin through rent tolerance |
| Business levy | income | Offices' revenue, shops' sales | Activity and the cycle |
| Wages | not the tower's | Staff (a home's spending income) | Staffed jobs; wages outside flow in via residents working out |
| Supplies and services | not the tower's | Outside, or an inside supplier (whose rent and levy are the tower's income) | Staff, the cycle, coverage |
| Supplier rooms | cost, once and daily | Build and fixed upkeep | One per cluster of offices; capacity |
| Entrances for commuters | cost | Lobby, later garage, transit, docking port | Capacity wanted |
| Leakage | loss | Spending that goes outside | Missing shop kinds |
| Cycle slump | loss | Lower revenue, fewer outside jobs | Exposure |

Every income line has a cost on the other side: a supplier room has fixed upkeep, the levy scales with activity that itself needs lifts, and a boom brings costs (outside prices) as well as revenue. A big office tower is rewarded in a boom and punished in a slump, which is the anti-snowball pressure the late game lacks.

### Traffic it creates

Inbound and outbound commutes are the main new load: an office-dominant tower puts its whole morning on the up-peak; a residential tower on the down-peak. Supplier rooms create small flows between floors. Peak numbers are untested; step 1 measures them on the sample towers.

### Effects on neighbours

Fabricator bays add noise and odour (existing nuisance fields), data hubs add heat later. Supplier rooms are good to be near their customers by route cost, bad to be near homes. Immersion pods and the lounge are quiet.

## 5. Data

New fields (defaults keep every existing asset unchanged):

| Where | Field | Type | Default | Meaning |
|---|---|---|---|---|
| `RoomDef` (entrance) | `OutsideWorkerPool` | int | 0 | people who would take a job here (lobby: 400, from `CatchmentWorkers` 60) |
| `RoomDef` (entrance) | `OutsideJobPool` | int | 0 | outside jobs open to residents (lobby: 150) |
| `RoomDef` (workplace) | `Revenue per staff`, `WagePerStaff`, `ServiceNeeds[]` | | 0 | the business of 4.2 |
| `RoomDef` (supplier) | `ProvidesService` (existing) with a new `ServiceKind` set | enum | | Fabrication, SystemsOps, DataLinks, Attention, Kitchen, Brokerage; kinds are open data |
| `BalanceDef` | the constants below | float | | |
| New `SectorDef` blueprint (step 3) | `Id`, worker-type mix, inputs (sector or common service, units per staff, inside and outside price), outputs, `CycleSensitivity`, room ids; CSV importable | | | the sectors of 4.3a |
| `RoomDef` (business) | `SectorId`, worker-type needs | | none | which sector a room belongs to |
| New `ExternalEconomy` blueprint | seed phases, periods, amplitudes, sector sensitivities | | | one table, CSV importable |

Starting constants (all untuned, to be tested in step 0):

| Constant | Start |
|---|---|
| `OutsideWorkerPool` per lobby, `OutsideJobPool` per lobby | 400, 150 |
| `CommutePeakHours` | 3 |
| `UnemployedSpendShare` | 0.4 |
| `RevenuePerStaff`, `WagePerStaff` | 12,000, 4,000 a day |
| Service need, inside and outside price per staff a day | Fabrication 1.0, 400 / 600; Systems 0.5, 800 / 1,300; Data links 0.5, 700 / 1,000; Attention 0.2, 3,000 / 4,500; Kitchen 1.0, 500 / 700; Brokerage 0.1, 5,000 / 7,000 |
| `BusinessLevyRate` | 0.03 |
| `MinHeadcountShare`, `HireStepPerDay`, `FireStepPerDay` | 0.5, 0.1, 0.05 of jobs |
| `MarginHireLow/High`, `MarginFireHigh/Low`, `MarginNeutral` | 0.05 / 0.15, 0.02 / -0.10, 0.08 |
| `aW4` | 0.8 |
| `CycleLongDays`, `CycleShortDays`, `CycleAmplitudeMax`, `CycleRampDays`, `CycleTauDays`, `ForecastDays` | 60, 17, 0.25, 10, 3, 7 |
| `JobCycleGain`, `SlackCycleGain`, `VisitorCycleGain` | 0.5, 0.3, 0.3 |

Check on the numbers: an office of 12 staff has revenue 144,000, wages 48,000, rent 60,000, outside services about 48,600 a day, so profit is about -12,600 a day (-9 percent) on outside prices alone and about +3,000 (+2 percent) with all six inside suppliers (33,000 of supplies). The sign is the intended shape, but the margins are far too thin and the starting hire thresholds would never fire; revenue per staff or rent needs retuning in step 0. These need tuning before they mean anything, and the 60,000 rent means rent is a large share, which step 0 must look at.

Save format: a new version adds `Business` per office (`Headcount`, a margin smoother), the labour pool carry-overs (none: all derived), and the cycle seed. An older save reads every office at full headcount with a neutral margin, and the cycle starting in its quiet ramp.

## 6. Simulation changes

- **New systems (plain C#, in `Game.Simulation`, tick order unchanged):** `LabourSystem` (daily, before `DemandSystem`, writes the pools of 4.1), `BusinessSystem` (daily, after labour and service coverage, writes 4.2 and hiring), `ExternalEconomySystem` (daily, a pure function of the seed and day, writes the cycle and the forecast). `DemandSystem` reads their output; it changes only its two balance terms and gains the profit and the per-kind commercial terms.
- **Existing systems touched:** `TripGenerationSystem` (`ToWorkOutside`, inbound commuters scaled to `FilledByOutside`), `EconomySystem` (levy line in the ledger as `BusinessLevy`), service coverage (new kinds), `VisitorSystem` (cycle gain).
- **Commands:** none new for step 1; later a sector and needs inspector are read-only.
- **Events:** `LabourMarketChanged`, `BusinessSettled`, `ExternalCycleChanged`.
- **Dirty-marking:** labour and cycle are daily and tower-wide, no graph work. Service coverage is as now (hourly).
- **Cost:** daily passes over rooms, linear in rooms. Does not add route searches. Inbound and outbound trips add batches in the morning: measure with the benchmark tower, which is already over the OD-08 budget.
- **Determinism:** the cycle is a function of `(seed, day)`, so save and load need only the seed.

## 7. Presentation

- **Jobs and workers panel** (step 1): jobs by who fills them (residents, outside, vacant), residents working outside, unemployed, each with the entrance that limits it.
- **Demand panel** (exists): the new labour and profit terms with their sentences, as for the existing terms.
- **Office inspector** (step 2): the business lines of 4.2 and 4.3, each service marked inside or outside, with the price paid and the price it would pay from the other source.
- **Outside panel** (step 4): current phase, a strip showing the next days with a widening band, and the tower's exposure.
- **Overlay:** supplier coverage per service kind, using the existing overlay framework.
- **Look and text:** supplier rooms in the cel look, with the placeholder names above through the string table.

## 8. Failure and edge cases

- **No entrance capacity.** Inbound pool clamps to capacity; offices staff less, revenue falls smoothly, demand follows. Nobody is lost.
- **A slump with no inside suppliers.** Margins fall; headcount falls at `FireStepPerDay`; rent tolerance falls; leaving takes the usual grievance days. A visible, recoverable squeeze, never a cascade in a day.
- **A boom with all-outside labour.** Slack falls, so inbound filling gets harder and offices go short: the player is pushed to add homes or a talent bureau.
- **Supplier overloaded.** Everyone is served proportionally worse (Formulas 6).
- **Supplier demolished.** Customers fall back to outside prices the next day.
- **Early game.** The cycle ramps in over `CycleRampDays` and its amplitude is quiet for the first days, so the first days are not a boom or slump lottery.
- **No outside jobs, no tower jobs.** Residents are unemployed, spend less, and satisfaction falls through the existing smoother, with grace.
- Add the lasting ones to `Docs/02_Simulation/EdgeCases.md` when built.

## 9. Save compatibility

Save format version rises by one; migration as in section 5; a reference save per format as the rule is. The M2 reference saves must load and, with the new pools at their defaults, stay close to today's demand for the first day (a test, tolerance stated in the step).

## 10. Order to build it, in small playable steps

Each step is one pull request and ends with something the owner can play and react to.

| Step | What the owner sees | Why this order |
|---|---|---|
| **0. Measure** (done, section 10a) | A headless run writing the demand terms for towers with 0 to 20 apartments and 1 to 24 offices, and by day on the two sample towers | Cheap; the fix should be sized on numbers, not on my reading |
| **1. Labour market** | The Jobs and workers panel. Offices keep getting tenants until the lobby (not a constant) is the limit. Residents can work outside. | **Best fix for office demand sticking**, and unlocks office-dominant and residential towers (play notes 3 and 4) with no new rooms |
| **2. Offices as businesses, and the commerce levy** | Office inspector shows revenue, wages, rent, profit. Offices hire up and down. Shops and offices pay a levy into the ledger. | Gives hiring a cause and gives spending a cash value (finding 4) |
| **3. First linked sectors** | Three sectors that buy from each other (construction, civil engineering, software and systems) with their rooms, plus the common kitchen, each business showing which inputs it buys inside or outside and the cluster bonus | Proves the cross-sector loop and the inside-or-outside choice (notes 5 and 6) on the smallest set |
| **4. The outside cycle** | Phase, forecast and exposure; the cycle moves jobs, revenue, prices, visitors | Needs steps 1 to 3 to have something to act on (note 5) |
| **5. More sectors and consumer variety** | The rest of the sector list in groups of two or three (marketing, laboratory, medical devices, automotive), common services (data links, talent bureau), more shop kinds, leakage, variety in satisfaction | Content on a working system (notes 2 and 6); each new sector is a data row and rooms |
| **6. Goods** | Services consume real goods; deliveries are real freight; the import price wave rides the cycle | This is M3; do not start it earlier |

Step 1 changes `Labour`, the two balance terms and the entrance data; it touches no room art and needs no goods. Sectors do not change it: step 1 is the labour market of one undifferentiated worker, and worker types arrive with step 3. The only thing steps 1 and 2 must do for sectors is to keep jobs, revenue and inputs as **per-room data** and not constants, so a sector row can drive them later.

### 10a. Step 0 results (24 December 2026, current main after PR 51)

Measured with `DemandMeasurement.MeasureWorkplaceDemandAgainstOfficesAndHomes` (`Assets/Scripts/Tests/EditMode/DemandMeasurement.cs`, an Explicit test: `dotnet test Tools/Headless/Game.Tests -c Release --filter MeasureWorkplaceDemand`). Each case is a ground lobby, an elevator, apartments and offices all let, run for 10 days. Defaults, no rent change, no shops. Workplace raw term, the sum fed to demand:

| Offices | 0 apartments | 5 | 10 | 20 |
|---|---|---|---|---|
| 1 | 1.28 | 1.37 | 1.44 | 1.54 |
| 4 | 0.48 | 0.61 | 0.72 | 0.89 |
| 8 | 0.08 | 0.19 | 0.29 | 0.45 |
| 12 | -0.12 | -0.03 | 0.06 | 0.20 |
| 16 | -0.24 | -0.16 | -0.09 | 0.04 |
| 20 | -0.32 | -0.25 | -0.19 | -0.08 |
| 24 | -0.38 | -0.32 | -0.27 | -0.17 |

Each extra apartment buys roughly a third to a half of an office before the zero point (10 offices with none, 12 with 5, 16 with 10, 20 with 20). Each added office pulls the term down by about 0.1 early and 0.02 late, so the squeeze is gradual and not a cliff, but it ends at zero.

On the two sample towers (all let at the start), workplace demand is already low on day 1 and falls below zero by day 3 to 5, which matches the milestone 2 thread's runs:

| Tower | Day 1 | Day 3 | Day 5 | Day 10 | Day 60 |
|---|---|---|---|---|---|
| Small, workplace demand | 0.47 | 0.01 | -0.12 | -0.15 | -0.14 |
| Large, workplace demand | 0.40 | -0.15 | -0.35 | -0.44 | -0.47 |

Their residential demand stays at 0.81 to 0.91 throughout, because the same unfilled-jobs term pulls homes. Commercial demand sits at 0.36 to 0.73: shops are never short of demand, which fits finding 3 (one kind of shop, spending never limits it, and nothing feeds back into offices).

What this changes in the spec: finding 1's cap is real and arrives early on the sample towers, so step 1 stays first. The numbers of section 4.1 (`OutsideWorkerPool` 400 against 36 today) are untouched by this and still untuned.

## 11. Tests

- [ ] Step 1: with 10 apartments and a lobby, workplace demand stays above zero until jobs exceed the inbound capacity, and the number of offices let at the cap is well above the 16 measured today for 10 apartments.
- [ ] Fill order: residents fill before outside; vacant, unemployed and spare sum to the same totals; nobody counted twice.
- [ ] Capacity: halving `ThroughputPerTick` lowers `FilledByOutside` in proportion, and demand follows smoothly (no step).
- [ ] Residential tower: homes, shops and outside jobs only; the tower is solvent, and demand for homes does not go below zero while open outside jobs exist.
- [ ] Step 2: profit, hiring and firing move in the right direction; hysteresis (the up and down thresholds differ); a single bad day removes no one.
- [ ] Step 3: coverage 1 gives the inside price, 0 the outside price, 0.5 the mean; an overloaded supplier serves proportionally worse.
- [ ] Step 3: with construction, engineering and software present, construction's input cost from engineering falls toward the inside price as engineering coverage rises; removing the software sector raises engineering's cost and then construction's, by the stated amounts, with no step; the cluster bonus is zero at scatter and full at ClusterFull and shown in the inspector.
- [ ] Worker types: a missing type cuts output in proportion; none reaches zero staffed from one missing type.
- [ ] A sector row added in CSV with no code change produces a working business.
- [ ] Step 4: the cycle is the same for the same seed on any machine; its first days stay within the ramp amplitude; no effect jumps by more than a bounded amount between days.
- [ ] Invariants: stress run for 30 days on every sample tower with no negative revenue, no NaN, people conserved including commuters, ledger sums balance with the new line.
- [ ] Anti-snowball: a tower of all-outside suppliers and a tower with all-inside suppliers both stay solvent in a scripted run and differ in how they cope with a slump.
- [ ] Save round-trip; each earlier reference save loads.

## 12. Acceptance criteria

- A player building offices on a small tower no longer finds office demand stuck at or below zero before about 20 offices, and can see in the panel what limits them.
- A player can build a tower of only offices that staffs itself from outside, and one of only homes whose residents work outside, and either can be solvent.
- A player can open an office's inspector and see exactly what it earns, pays and why it hired or let go, and which of its services come from inside.
- A player can tell the phase of the outside economy a week ahead and sees a difference in outcome between a tower that built supplier rooms and one that did not, through a slump.
- Nothing in the demand panel, inspector or ledger is a hidden modifier.

## 13. Choices for the owner

Recommended answers are in the pull request and thread message that carry this spec.

1. **Whose money are business profits?** (A) Tenant businesses keep their own profit; the player earns rent and a levy (recommended; matches OD-12 B). (B) The player owns and runs the businesses.
2. **How visible is the cycle?** (A) Forecast a week ahead, smooth and bounded (recommended). (B) Surprise shocks and no forecast.
3. **Which sectors first? Decided 24 December 2026: option A.** (A) The owner's own chain: structural construction, civil engineering, software and systems, with the common kitchen (recommended; it is the chain the owner named, the shortest one that has a three-link dependency, and one sector (construction) is strongly cyclical while another (software) is steady, so step 4 has a contrast to show). (B) A set with more variety and a shorter chain, for example software, marketing and medical devices.
4. **How hard does focus bind?** (A) Focus is what the player builds: a smooth cluster bonus and a per-sector exposure figure, with no lock-in (recommended). (B) An explicit focus choice per district or per tower, with a policy slot, that unlocks bonuses and forecloses others.
5. **The levy now or with the cycle?** Recommended: now, with step 2, because it is also the missing income for shops.
