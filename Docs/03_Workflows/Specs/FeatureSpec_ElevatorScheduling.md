# Feature Spec: Elevator Scheduling

- **Kind:** Simulation system, with UI
- **Milestone:** M1 follow-on (steps 1 to 3), M2 (step 4), M4 research (step 5)
- **Status:** Draft 2, revised with the owner's answers of 17 December 2026 (OpenDecisions OD-18). No code is written yet.
- **Depends on open decisions:** OD-18 (decided 16 December 2026: automatic by default, advanced scheduling the player can open). OD-07 plot size (the owner now plans for 130 floors). OD-17 tick rate affects the numbers only.
- **Depends on features:** elevators as built (extendable shafts, up to 5 cars, lobby rule, stairs-first routing).

## 1. Player-facing summary

A new elevator runs itself, well enough for a small tower. A player who wants more opens the elevator's **Schedule** panel and takes control car by car: which floor each idle car waits on, what it gives priority to in each hour of the day, and how it answers calls, for a small rise in upkeep. A tower grows in blocks of 15 floors, each opened by a sky lobby, up to 130 floors, with express elevators as the trunk once researched. Every setting changes something the player can watch: where idle cars sit, which line empties first, how full the cars leave.

## 2. Pillar check

Pillar 1, vertical transport is the game. The owner's ruling is that the default needs no attention but is only barely adequate, and that managing elevators by hand is rewarded. The side-on view exists so the player can see queues; this feature gives them levers whose effect shows up in those queues.

## 3. Behaviour

### 3.1 Automatic (the default)

Every new elevator starts on **Automatic**, and Automatic is free. It is today's dispatch and nothing more: two-way traffic, selective collective, cars stay where they stopped. By the owner's ruling it should feel barely adequate for a small tower of around 10 floors and fall behind in the rush hours of anything bigger. It does not learn and it does not pick modes. The reward for running a tall tower well goes to the player who schedules it by hand.

So that the player has what they need to do that, the Schedule panel shows, for each hour of the last few days, how many riders the shaft carried up from the entry floor, down to it, and between other floors. That is information, not automation.

### 3.2 Advanced schedule

Each **car** is either on Automatic or on its own schedule. A shaft can mix them: for example two of five cars on random all day, and the other three on up-peak in the morning, two-way off-peak and down-peak in the evening. A car's schedule has:

**A waiting floor,** or "stay where it stopped". An idle car with no call travels to its waiting floor and parks there with doors shut. The shaft shows its floor numbers beside it whenever the Schedule panel is open or an elevator tool is active, and each car's waiting floor is marked on the shaft.

**An hourly plan.** 24 slots for work days and 24 for rest days. Each slot holds a traffic mode and a dispatch type for that car. Painting across hours sets several at once, and a plan can be copied from one car to another.

**What it costs.** Each car that is not on Automatic adds `ScheduledCarUpkeepShare` (5 percent) to the shaft's daily upkeep, up to `ScheduledUpkeepShareMax` (25 percent) a shaft. The inspector shows the surcharge as its own line. Putting a car back on Automatic removes it from the next day's bill.

Traffic modes (what a car gives priority to; cars in the same mode in one shaft work as a group):

| Mode | What the bank does | Good for |
|---|---|---|
| Two-way (balanced) | Nearest free car takes the oldest call in either direction. This is today's behaviour. | Midday |
| Up-peak | Empty cars return to the main entry floor at once and leave when `UpPeakLoadShare` full or after `UpPeakDwellTicks`. Down calls are served by at most one car at a time. | Morning arrivals |
| Down-peak | Empty cars go to the highest floor with a down call and collect downward. Up calls from the entry floor are served by at most one car at a time. | Evening departures |
| Random (inter-floor) | Cars spread out: each idle car parks in its own zone of the shaft, so some car is near any call. | Lunch, mixed-use floors |

Dispatch types (how one car answers calls):

| Type | What a car does | Trade-off |
|---|---|---|
| Push-button | Takes one call, carries those riders to their floors, and takes the next call only when empty. Passes other waiting people. | Fast, direct rides; poor capacity. Suits a small private or service shaft. |
| Collective | Serves calls in the order they were made. **Selective collective** (the default, and what the game does now) instead stops for every call in its direction of travel, then reverses. | Good all-round capacity; many stops when busy. |
| Destination control | Riders give their floor at a kiosk on the landing. The group puts riders for the same or neighbouring floors in the same car, so each car makes few stops. | Best capacity at peaks. Held for research (M4). |

### 3.3 A taller tower: sky lobbies and the express elevator

The owner plans for a tower of **130 floors**. Three rules shape how it is reached.

**Sky lobbies gate height.** A tower can be built 15 floors high from the ground. To build the next 15 floors it needs a **sky lobby** on the top floor of the block below: one on floor 15 opens floors 16 to 30, one on floor 30 opens 31 to 45, and so on. The sky lobby is its own room, not the ground lobby reused, and it is unlocked in higher tiers of tower. Without one, floor plate above the block is refused with the reason "Needs a sky lobby on floor N". Demolishing a sky lobby that floors above depend on is refused, like removing support.

**Standard elevators span 30 floors** (20 today).

**The express elevator spans 100 floors** and stops only at fixed floors: the ground, every 30th floor (30, 60, 90) and floor 100. It has large, fast cars. Standard banks start at those floors and serve the 30 above, so the express is the trunk and the standard banks are the branches; routing already lets people change from one to the other. Floors 101 to 130 are served by a standard bank from floor 100. The express elevator is held for research (M4).

**Served floors.** A standard elevator can be told to skip floors, which gives low-rise and high-rise banks that share a lobby. A skipped floor has no queue and the shaft shows no door there.

### Faucets and sinks

| Flow | Direction | Source or destination | Scales with |
|---|---|---|---|
| Scheduled cars | cost, daily | Transport upkeep, +5 percent of the shaft's upkeep per car, to +25 percent | Cars off Automatic, shaft size |
| Sky lobby | cost, once and daily | Construction, room upkeep | One per 15 floors |
| Express elevator | cost, once and daily | Construction, Transport upkeep | Floors spanned, cars |
| Better service | income, indirect | Fewer move-outs, higher occupancy | Tower size |

Scheduling adds no faucet of its own. The sink side grows with height: the surcharge is a share of upkeep that itself grows with the shaft, and sky lobbies and express shafts are the fixed price of each further block of floors.

### Traffic it creates

None. It changes how existing traffic is carried.

### Effects on neighbours

None.

## 4. Data

`transport.elevator_express` (step 5), starting values to be tuned:

| Field | Value | Reasoning |
|---|---|---|
| `Id` | `transport.elevator_express` | |
| `Kind` | Elevator | |
| `MaxFloorsSpanned` | 100 | Owner's ruling |
| `StopEvery`, `ExtraStops` | 30, [100] | Stops at 0, 30, 60, 90 and 100 |
| `MaxCars` | 4 | |
| `CarCapacity` | 2.5 × standard | A shuttle moves a crowd |
| `FloorsPerTick` | 2 × standard | |
| `StopTicks` | 1.5 × standard | Big doors |
| Costs and upkeep | about 3 × standard | A maintenance debt trap if built too early |

`transport.elevator_standard`: `MaxFloorsSpanned` 20 becomes 30.

`room.sky_lobby` (step 4): a wide room, placeable only on floors that are multiples of `SkyLobbyEveryFloors` above ground; high fixed upkeep; no tenant.

New fields on `TransportDef`: `StopEvery` (int, 0 = every floor), `ExtraStops` (list of floors), `AllowsDestinationControl` (bool). On `RoomDef`: `IsSkyLobby` (bool). Existing assets take the defaults.

Grid: `MaxFloor` 40 becomes 130 (step 4). The plot is then 96 columns by 141 levels, about 13,500 cells.

## 5. Formulas

To be copied into Formulas.md section 2 when built.

```
Up-peak departure from the entry floor:
  leave when riders >= UpPeakLoadShare * CarCapacity or doors open for UpPeakDwellTicks

Destination control, choosing a car for a new rider group going to floor f:
  cost(car) = ticks until the car reaches the landing
            + StopTicks * (new stops this group adds to the car)
            + DestinationFullPenalty if the group does not fit
  take the car with the least cost; ties go to the lower car index.

Scheduling surcharge, added to transport upkeep each day:
  surcharge = shaftUpkeep * min(ScheduledUpkeepShareMax, ScheduledCarUpkeepShare * carsOffAutomatic)

Height gate: floor plate on floor f > SkyLobbyEveryFloors needs a sky lobby on floor
  SkyLobbyEveryFloors * floor((f - 1) / SkyLobbyEveryFloors)
```

| Constant | Start | Unit |
|---|---|---|
| `ScheduledCarUpkeepShare` | 0.05 | of the shaft's daily upkeep, per car off Automatic |
| `ScheduledUpkeepShareMax` | 0.25 | of the shaft's daily upkeep |
| `SkyLobbyEveryFloors` | 15 | floors |
| `UpPeakLoadShare` | 0.8 | |
| `UpPeakDwellTicks` | 4 | ticks |
| `DestinationFullPenalty` | 60 | ticks |

- [x] No step functions that hurt the player: a wrong mode makes waits longer in proportion, never breaks service. Every mode still answers every call eventually (see 8).
- [x] Buffers: the surcharge is billed with the daily upkeep, never at the moment of a click, so trying a schedule for an hour costs nothing.
- [x] Every term appears in the panel or the inspector: the surcharge line, the sky lobby a refused floor needs.
- [x] No constant is a literal in code.

## 6. Simulation changes

- **System touched:** `TransportSystem` only. Dispatch moves behind one internal interface with a function per decision (which call an empty car takes, whether a passing car stops, where an idle car goes, when a loading car leaves). The three dispatch types and four modes are implementations and parameters of it. No new system, no change to tick order.
- **New saved state on `CarState`:** `Scheduled` (off Automatic), `WaitingFloor`, `WorkDayPlan` and `RestDayPlan` (24 entries of mode and dispatch type), and assigned stops for destination control. On `TransportState`: `ServedFloors` (a bit per floor) and the hourly rider counts shown in the panel.
- **New commands:** `SetCarSchedule` (car, scheduled or not, waiting floor, plans), `SetServedFloors`. Rejections: `InvalidValue` (a waiting floor the shaft does not serve, a mode or dispatch type not yet unlocked), and a new `NeedsSkyLobby` for floor plate above an unopened block. A floor can be unserved while people wait there; they re-plan, as when a transport closes.
- **New events:** `TransportScheduleChanged`.
- **Dirty-marking:** changing served floors is a transport change on those floors (routes that land there are dropped, reachability is rebuilt). Changing a schedule or waiting floors touches no route.
- **Routing:** ride cost uses the measured wait per landing, as now, so a better schedule lowers route cost by itself. The route search skips unserved floors the same way it skips a ground stop outside a lobby.
- **Build rules:** the height gate in `BuildRules` beside the overhang rule; a sky lobby that floors above depend on cannot be demolished. `EconomySystem` adds the surcharge to transport upkeep.
- **Cost:** per car per tick, as now. Destination control adds a pass over the bank's cars for each new rider group: at most 5 cars.

## 7. Presentation

- **Shaft:** floor numbers down one side of every shaft while an elevator is selected or being built. A marker per car at its waiting floor. No door drawn on unserved floors. A kiosk post beside the queue on floors served by a car on destination control.
- **Schedule panel** (from the elevator's inspector): a row per car with an Automatic switch, its waiting floor (click a floor number on the shaft) and two 24-hour strips (work day, rest day) coloured by mode, with the dispatch type under each; the current hour highlighted; copy a plan to another car; the day's surcharge; and the shaft's riders per hour by direction for the last few days.
- **Height gate:** the floor tool shows the top of the buildable block as a line across the plot with "Sky lobby needed here".
- **Served floors:** click floor numbers on the shaft to toggle stops.
- **Feedback:** the inspector already shows people waiting and the longest measured wait. Add riders carried today and average car load at departure, so a player can compare schedules.
- **Text:** all new strings go through the string table.

## 8. Failure and edge cases

- **A mode that starves a direction.** Up-peak and down-peak always leave one car answering the other direction, and any call older than `GiveUpFactor` × patience ÷ 2 is treated as top priority by every mode. No setting can leave a floor unserved for ever.
- **Push-button under load.** Works, slowly; the queue alert fires as for any undersized bank.
- **Waiting floor removed** (shaft shortened by demolition, floor unserved): that car falls back to "stay where it stopped", and the panel says so.
- **Destination control with a full bank:** riders are assigned to the least bad car and wait for it; they are never refused.
- **A car leaves destination control while riders are assigned to it:** assignments are dropped and it carries on as selective collective.
- **A sky lobby loses its tenantless status or is unreachable:** it still opens the block above; it is a structure, not a service.
- **Towers built before the height gate:** floors already above an unopened block stay and work; new floor plate there is refused until the sky lobbies exist.
- **Express elevator with one stop left:** it idles, as a one-floor elevator does today.
- **Single-car shaft:** modes still apply; "at most one car for the other direction" means that car alternates.
- **Save from before this feature:** see 9.

## 9. Save compatibility

Save format 3. A format 2 save loads: every car is on Automatic with no waiting floor, all floors are served, and the grid is extended upward to 130 floors with nothing above what was built. Add a format 2 fixture (the milestone 1 reference save already is one) and a test that it loads and that its elevators behave as before for the first day.

## 10. Tests

- [ ] Automatic equals today's dispatch tick for tick (hash match against the current build on the stress tower's first day).
- [ ] Surcharge: 0 with every car on Automatic; 5 percent of the shaft's upkeep per scheduled car; 25 percent with five or more; shown as its own ledger line.
- [ ] Mixed shaft: two cars on random and three on up-peak behave each by their own plan in the same hour.
- [ ] Height gate: plate on floor 16 is refused without a sky lobby on 15 and accepted with one; the sky lobby cannot then be demolished while floors above stand.
- [ ] Each mode: a scripted morning with up-peak carries the same crowd in fewer ticks of total waiting than two-way; the same for down-peak in the evening; random gives a shorter mean wait than two-way under inter-floor traffic.
- [ ] Each dispatch type: push-button never has riders of two calls in one car; selective collective stops only in its direction; destination control makes fewer stops per trip than collective at the same load.
- [ ] Waiting floor: an idle car travels to it and stays; a call interrupts the trip.
- [ ] No starvation: under each mode, every call is answered within the bound in section 8.
- [ ] Served floors: an unserved floor has no route through this shaft; people waiting there when it is unserved re-plan and nobody is lost.
- [ ] Tall tower: a 130-floor tower with sky lobbies, an express trunk and standard banks runs the stress invariants for 30 days within the tick budget.
- [ ] Balance target: on a 10-floor tower Automatic keeps waits tolerable; on a 30-floor tower in the rush, a sensible hand schedule gives clearly shorter waits than Automatic.
- [ ] Save round-trip with scheduled cars and assigned riders in the cars; format 2 fixture loads.

## 11. Acceptance criteria

- A player who never opens the Schedule panel sees elevators behave exactly as today, and can run a tower of about 10 floors that way.
- A player with a 30-floor tower gets visibly shorter rush-hour lines by scheduling cars than by leaving them on Automatic, and pays 5 percent of the shaft's upkeep per car for it.
- A player can set a waiting floor by clicking a floor number, and sees idle cars go there.
- Given a morning rush, when the player sets 07:00 to 09:00 to up-peak, then the lobby line is visibly shorter than with two-way, and the inspector's figures agree.
- A player cannot build past floor 15 without a sky lobby there, is told why, and can after building one.
- After research, a player can build an express elevator and standard banks from its stops, and people ride both.
- Every setting's effect can be read from the panel or the inspector; nothing is hidden.

## 12. Out of scope

Player-written dispatch scripts. Double-deck cars, twin cars in one shaft and freight or service car types. Per-tenant priority or VIP service. Riders drawn inside cars. Escalators.

## 13. Originality check

- [x] The modes and dispatch types are standard terms from real elevator engineering, not another game's feature list.
- [x] No names, art or layouts from an existing game.

## 14. Proposed build order

Each step is a pull request that can be played on its own.

1. **Floor numbers and waiting floors,** per car. Small; visible at once. Save format 3 lands here.
2. **Hourly plans per car with the four traffic modes,** the upkeep surcharge, and the riders-per-hour display.
3. **Dispatch types:** push-button and collective beside today's selective collective.
4. **The taller tower:** plot to 130 floors, camera and performance work, standard span 30, the sky lobby room and the height gate, served floors.
5. **Research unlocks (M4):** destination control and the express elevator.

## 15. The owner's answers (17 December 2026)

1. **Plan per bank or per car?** Per car, by the hour: for example random for 2 of 5 cars, and up-peak in the morning, two-way off-peak and down-peak in the evening for the others.
2. **Does specialised operation cost money?** Automatic is free. Each car not on Automatic adds 5 percent to the shaft's daily upkeep, up to 25 percent a shaft.
3. **Sky lobby?** A special room unlocked in higher tiers of tower. One is required every 15 floors to extend the tower the next 15. Standard elevators span 30 floors. The express elevator spans 100, stopping every 30 floors and at floor 100. Plan for 130 floors.
4. **How good is Automatic?** Barely adequate for small towers of around 10 floors. Advanced mode is what manages traffic at scale in the rush hours; tune against tower population. The goal is a reward for micromanaging.
5. **Unlocks?** Destination control and the express elevator are held for the research milestones.

## 16. Questions these answers raise

1. **Sky lobbies before tiers exist.** Tiers and research arrive in M4. Until then, is the sky lobby simply available, so towers can still pass 15 floors? This spec assumes yes; otherwise today's 40-floor towers would be capped at 15 until M4.
2. **Floor 100.** Sky lobbies fall on multiples of 15 and the express also stops at 100, which is not one. Is floor 100 a sky lobby floor as well (a special top station), or just an express stop that needs no lobby?
3. **Basements.** Does the 15-floor rule apply only above ground? This spec assumes basements (to -10) are not gated.
4. **Existing towers** taller than 15 floors when step 4 lands: this spec keeps them and only refuses new floors above an unopened block.
