# Feature Spec: Elevator Scheduling

- **Kind:** Simulation system, with UI
- **Milestone:** M1 follow-on (steps 1 and 2), M2 (steps 3 and 4)
- **Status:** Draft, for the owner's review. No code is written yet.
- **Depends on open decisions:** OD-18 (decided 16 December 2026: automatic by default, advanced scheduling the player can open). OD-17 tick rate affects the numbers only.
- **Depends on features:** elevators as built (extendable shafts, up to 5 cars, lobby rule, stairs-first routing).

## 1. Player-facing summary

A new elevator runs itself. A player who wants more opens the elevator's **Schedule** panel and takes control: which floor idle cars wait on, how the bank behaves in each hour of the day, and how it answers calls. Later, a second elevator type lets a tall tower be split into low, mid and high banks fed by express shuttles to sky lobbies. Every setting changes something the player can watch: where idle cars sit, which line empties first, how full the cars leave.

## 2. Pillar check

Pillar 1, vertical transport is the game. The owner's ruling is that the default must need no attention and the depth must be optional. The side-on view exists so the player can see queues; this feature gives them levers whose effect shows up in those queues.

## 3. Behaviour

### 3.1 Automatic (the default)

Every new elevator starts on **Automatic**. Automatic is today's dispatch with one addition: it picks the traffic mode for each hour itself, from what the bank measured at that hour on recent days of the same kind (work day or rest day). The panel shows what it picked and why, so Automatic is never a black box and is also the worked example for a player learning the manual settings.

### 3.2 Manual schedule

Switching a bank to **Manual** copies what Automatic is doing into an editable schedule. Switching back discards nothing; the manual schedule is kept. A schedule has:

**Waiting floors.** One waiting floor per car, or "stay where it stopped" (today's behaviour). An idle car with no call travels to its waiting floor and parks there with doors shut. The shaft shows its floor numbers beside it whenever the Schedule panel is open or an elevator tool is active, and the waiting floor of each car is marked on the shaft.

**An hourly plan.** 24 slots for work days and 24 for rest days. Each slot holds a traffic mode and a dispatch type. Painting across hours sets several at once.

Traffic modes (priorities for the group of cars in the bank):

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
| Destination control | Riders give their floor at a kiosk on the landing. The group puts riders for the same or neighbouring floors in the same car, so each car makes few stops. | Best capacity at peaks; needs a kiosk on every served floor, which costs money and upkeep. |

### 3.3 Zoned banks and sky lobbies (second elevator type)

A new transport, the **express elevator**: large, fast cars that stop only at floors marked as its stops (at least two). A player builds one from the lobby to a high floor and builds a wide lobby room there, a **sky lobby**. Standard elevators that start at the sky lobby serve the floors above. Because routing already lets people change from one transport to another, the low bank, the shuttle and the high bank form a zoned tower with no special rule. What is new:

- **Served floors.** Any elevator can be told to skip floors. A skipped floor has no queue and the shaft shows no door there. A standard elevator may skip floors too, which gives low-rise and high-rise banks that share a ground lobby.
- **Sky lobby.** The lobby blueprint may be placed above ground when an express elevator stops on that floor. It is not an entrance to the tower; it is a waiting room, and the ground-floor rule (an elevator opens at ground level only inside a lobby) is unchanged.
- **Height.** The express type spans more floors than the standard 20, so the 40-floor plot can be served.

### Faucets and sinks

| Flow | Direction | Source or destination | Scales with |
|---|---|---|---|
| Destination kiosks | cost, once and daily | Construction, Transport upkeep | Floors served |
| Express elevator | cost, once and daily | Construction, Transport upkeep | Floors spanned, cars |
| Manual schedule | none | | Free: it is skill, not a purchase |
| Better service | income, indirect | Fewer move-outs, higher occupancy | Tower size |

Scheduling adds no faucet of its own. The sink side grows with height: kiosks per floor and express shafts are the price of making a tall tower work.

### Traffic it creates

None. It changes how existing traffic is carried.

### Effects on neighbours

None.

## 4. Data

`transport.elevator_express` (step 4), starting values to be tuned:

| Field | Value | Reasoning |
|---|---|---|
| `Id` | `transport.elevator_express` | |
| `Kind` | Elevator | |
| `MaxFloorsSpanned` | 50 | The whole plot, basements included |
| `MaxCars` | 4 | |
| `CarCapacity` | 2.5 × standard | A shuttle moves a crowd |
| `FloorsPerTick` | 2 × standard | |
| `StopTicks` | 1.5 × standard | Big doors |
| Costs and upkeep | about 3 × standard | A maintenance debt trap if built too early |

New fields on `TransportDef`: `MinStops` (int, default 0), `MaxStops` (int, 0 = no limit), `AllowsDestinationControl` (bool), `KioskCostPerFloor`, `KioskUpkeepPerFloor` (long). Existing assets take the defaults.

## 5. Formulas

To be copied into Formulas.md section 2 when built.

```
Automatic mode for an hour h on a day type d, from the bank's own boardings:
  up[h,d], down[h,d], inter[h,d] = smoothed riders boarded that hour, by trip shape
      (from the entry floor, to the entry floor, neither), time constant ModeLearnTauDays
  total = up + down + inter
  if total < ModeMinRiders                    -> Two-way
  else if up   / total >= ModePeakShare       -> Up-peak
  else if down / total >= ModePeakShare       -> Down-peak
  else if inter / total >= ModeInterShare     -> Random
  else                                        -> Two-way
  A mode changes only when the new one has won for ModeHoldDays days running (hysteresis).

Up-peak departure from the entry floor:
  leave when riders >= UpPeakLoadShare * CarCapacity or doors open for UpPeakDwellTicks

Destination control, choosing a car for a new rider group going to floor f:
  cost(car) = ticks until the car reaches the landing
            + StopTicks * (new stops this group adds to the car)
            + DestinationFullPenalty if the group does not fit
  take the car with the least cost; ties go to the lower car index.
```

| Constant | Start | Unit |
|---|---|---|
| `ModeLearnTauDays` | 3 | days |
| `ModeMinRiders` | 20 | riders an hour |
| `ModePeakShare` | 0.6 | |
| `ModeInterShare` | 0.5 | |
| `ModeHoldDays` | 2 | days |
| `UpPeakLoadShare` | 0.8 | |
| `UpPeakDwellTicks` | 4 | ticks |
| `DestinationFullPenalty` | 60 | ticks |

- [x] No step functions that hurt the player: a wrong mode makes waits longer in proportion, never breaks service. Every mode still answers every call eventually (see 8).
- [x] Buffers: Automatic changes mode only after `ModeHoldDays`.
- [x] Every term appears in the panel (3.1).
- [x] No constant is a literal in code.

## 6. Simulation changes

- **System touched:** `TransportSystem` only. Dispatch moves behind one internal interface with a function per decision (which call an empty car takes, whether a passing car stops, where an idle car goes, when a loading car leaves). The three dispatch types and four modes are implementations and parameters of it. No new system, no change to tick order.
- **New saved state on `TransportState`:** `ScheduleMode` (Automatic or Manual), `WaitingFloors` (one per car, or none), `WorkDayPlan` and `RestDayPlan` (24 entries of mode and dispatch type), `ServedFloors` (a bit per floor), `HasKiosks`, and the learned hourly counts. On `CarState`: assigned stops, for destination control.
- **New commands:** `SetTransportSchedule` (mode, waiting floors, plans), `SetServedFloors`, `SetKiosks`. Rejections: `InvalidValue` (a waiting floor the shaft does not serve, fewer served floors than `MinStops`, destination control without kiosks), `CellsInUse` is not used: a floor can be unserved while people wait there; they re-plan, as when a transport closes.
- **New events:** `TransportScheduleChanged`.
- **Dirty-marking:** changing served floors is a transport change on those floors (routes that land there are dropped, reachability is rebuilt). Changing a schedule or waiting floors touches no route.
- **Routing:** ride cost uses the measured wait per landing, as now, so a better schedule lowers route cost by itself. The route search skips unserved floors the same way it skips a ground stop outside a lobby.
- **Cost:** per car per tick, as now. Destination control adds a pass over the bank's cars for each new rider group: at most 5 cars.

## 7. Presentation

- **Shaft:** floor numbers down one side of every shaft while an elevator is selected or being built. A marker per car at its waiting floor. No door drawn on unserved floors. A kiosk post beside the queue on floors with destination control.
- **Schedule panel** (from the elevator's inspector): Automatic or Manual switch; per-car waiting floor (click a floor number on the shaft); two 24-hour strips (work day, rest day) coloured by mode, with the dispatch type under each; the current hour highlighted; for Automatic, the line "Up-peak this hour: 72% of riders came from the lobby".
- **Served floors:** click floor numbers on the shaft to toggle stops.
- **Feedback:** the inspector already shows people waiting and the longest measured wait. Add riders carried today and average car load at departure, so a player can compare schedules.
- **Text:** all new strings go through the string table.

## 8. Failure and edge cases

- **A mode that starves a direction.** Up-peak and down-peak always leave one car answering the other direction, and any call older than `GiveUpFactor` × patience ÷ 2 is treated as top priority by every mode. No setting can leave a floor unserved for ever.
- **Push-button under load.** Works, slowly; the queue alert fires as for any undersized bank.
- **Waiting floor removed** (shaft shortened by demolition, floor unserved): that car falls back to "stay where it stopped", and the panel says so.
- **Destination control with a full bank:** riders are assigned to the least bad car and wait for it; they are never refused.
- **Kiosks removed while riders are assigned:** assignments are dropped and the cars carry on as selective collective.
- **Express elevator with one stop left:** it idles, as a one-floor elevator does today.
- **Single-car bank:** modes still apply; "at most one car for the other direction" means that car alternates.
- **Save from before this feature:** see 9.

## 9. Save compatibility

Save format 3. A format 2 save loads: every elevator gets Automatic, no waiting floors, all floors served, no kiosks. Add a format 2 fixture (the milestone 1 reference save already is one) and a test that it loads and that its elevators behave as before for the first day.

## 10. Tests

- [ ] Automatic with no history equals today's dispatch tick for tick (hash match against the current build on the stress tower's first day).
- [ ] Each mode: a scripted morning with up-peak carries the same crowd in fewer ticks of total waiting than two-way; the same for down-peak in the evening; random gives a shorter mean wait than two-way under inter-floor traffic.
- [ ] Each dispatch type: push-button never has riders of two calls in one car; selective collective stops only in its direction; destination control makes fewer stops per trip than collective at the same load.
- [ ] Waiting floor: an idle car travels to it and stays; a call interrupts the trip.
- [ ] No starvation: under each mode, every call is answered within the bound in section 8.
- [ ] Served floors: an unserved floor has no route through this shaft; people waiting there when it is unserved re-plan and nobody is lost.
- [ ] Zoned tower: a 40-floor tower with a low bank, an express shuttle and a high bank from a sky lobby runs the stress invariants for 30 days and beats one tall bank with the same number of cars.
- [ ] Automatic learning: after `ModeHoldDays` of morning rush, the 08:00 slot reads Up-peak; it does not flip on one odd day.
- [ ] Save round-trip with a manual schedule, kiosks and assigned riders in the cars; format 2 fixture loads.

## 11. Acceptance criteria

- A player who never opens the Schedule panel sees elevators behave at least as well as today.
- A player can set a waiting floor by clicking a floor number, and sees idle cars go there.
- Given a morning rush, when the player sets 07:00 to 09:00 to up-peak, then the lobby line is visibly shorter than with two-way, and the inspector's figures agree.
- A player can build an express elevator to a sky lobby and a second bank above it, and people ride all three.
- Every setting's effect can be read from the panel or the inspector; nothing is hidden.

## 12. Out of scope

Player-written dispatch scripts. Double-deck cars, twin cars in one shaft and freight or service car types. Per-tenant priority or VIP service. Riders drawn inside cars. Escalators.

## 13. Originality check

- [x] The modes and dispatch types are standard terms from real elevator engineering, not another game's feature list.
- [x] No names, art or layouts from an existing game.

## 14. Proposed build order

Each step is a pull request that can be played on its own.

1. **Floor numbers and waiting floors.** Small; visible at once.
2. **Traffic modes and the hourly plan**, with Automatic choosing modes and explaining itself.
3. **Dispatch types:** push-button and collective first, then destination control with kiosks.
4. **Served floors, the express elevator and sky lobbies.** Save format 3 lands with the first step that adds saved state (step 1).

## 15. Open questions for the owner

1. **Is the hourly plan per bank or per car?** This spec says per bank (one shaft with its cars), with waiting floors per car. Real group controllers work per bank.
2. **Should destination control cost money** (kiosks per floor), or be a free setting? This spec charges for it, so it is a choice and not simply the best option.
3. **Sky lobby:** reuse the lobby room above ground, as here, or a separate room type with its own look?
4. **Should Automatic be good or merely adequate?** If Automatic picks modes well, few players will need Manual. This spec makes it sensible but slow to learn (`ModeHoldDays`), so a player who plans ahead does better.
5. **Unlocks:** are destination control and the express elevator available from the start, or held for the research milestone (M4)?
