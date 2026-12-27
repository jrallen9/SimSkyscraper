# Feature Spec: Data links

- **Kind:** Room type (two rooms) with a small simulation rule
- **Milestone:** M5, step S5-04, third group
- **Status:** Done (simulation, data, text, toolbar icons, inspector lines). Room pictures wait for S5-05.
- **Depends on open decisions:** none. The owner approved the two rooms by name on 27 December 2026 ("Continue with the new rooms planned"). What they do is this spec's reading of the outside economy spec, not his words.
- **Depends on features:** tenant businesses (Formulas.md 29), sectors (30), the shared kitchen as the pattern (51), research (53, 54).

## 1. Player-facing summary

A data relay high in the tower sells data links to the software, finance, marketing and laboratory businesses on the floors around it, for less than they pay outside. A systems operations office is a new tenant whose technicians also make a nearby relay carry more. Together they reward stacking the data-hungry sectors on neighbouring floors.

## 2. Pillar check

The economy loop and the layout puzzle (GamePillars): a common service that pays only when enough of the right tenants are within reach, with a high fixed upkeep if built too early.

## 3. Behaviour

Formulas.md 89 has the rules in full. In short: businesses that use data already pay an outside carrier inside their supplies. A working relay within reach of their floor carries their links instead; they pay the tower a lower price. A relay's links are shared in proportion when too many ask. Reach is counted in floors, full on the relay's floor and gone 13 floors away.

Systems operations is a software-sector tenant with technicians for staff, lower revenue, and twice a software firm's supply to other sectors. Its staff add links to a relay that reaches their floor, up to half the relay's own capacity.

### Faucets and sinks

| Flow | Direction | Source or destination | Scales with |
|---|---|---|---|
| Link fees | income | businesses to tower | linked staff, up to capacity |
| Relay upkeep | cost | tower | fixed, 45,000 a day |
| Relay power | cost | utilities | fixed, 30 units |
| Systems operations rent and levy | income | tenant to tower | as any office |

The fee is capped by capacity and by who is in reach; the upkeep is not. A relay with too few clients loses money.

### Traffic it creates

The relay: none (no staff, no visitors). Systems operations: commuters, as any office of 12.

### Effects on neighbours

Relay: noise 0.3 over 4 cells; needs maintenance cover. Systems operations: as an office.

## 4. Data

Rows in `Rooms.csv` and `TestBlueprints.cs`. New `RoomDef` fields, all zero by default so existing rows are unchanged: `LinkCapacity` (int), `DataPerStaff` (float), `OpsLinksPerStaff` (float). New balance constants: `DataOutsidePerLink`, `DataInsidePerLink`, `OpsLinkGainMax`. One research node, `tech.data_links`.

Text keys: `room.data_relay.name` / `.summary`, `room.office_systems_ops.name` / `.summary`, `tech.data_links.name` / `.summary`, `inspector.data_links`, `inspector.carried_by_the_towers_relay_room`, `inspector.carried_of_up_to_data_links`, `inspector.of_those_are_added_by_systems_operations`. The budget row `budget.income_goods_and_meals_sold` now reads "Income: goods, meals and data links sold".

## 5. Formulas

Formulas.md 89.

- [x] No step functions: reach fades evenly, an overloaded relay shares in proportion, the staff gain is linear to its cap.
- [x] No new consequence that needs a buffer: without a relay a business buys outside as before.
- [x] Every term is shown in the relay's or the business's inspector.
- [x] No constant is a literal in code.

## 6. Simulation changes

- `BusinessSystem.ComputeLinks`, run daily inside the sector pass; `BusinessSystem.FloorReach`.
- Derived state only: `BusinessDay.Linked / DataSaved / Relay`, `RoomState.LinksYesterday / LinkCapacityYesterday / OpsLinksYesterday` (not saved, not hashed).
- No new command or event.
- Cost: relays times businesses, once a day.

## 7. Presentation

- View: none yet (S5-05).
- Inspector: the relay's line and the business's "Data links" line.
- Build menu: relay under Services, systems operations under Offices; both locked until "Data links".

## 8. Failure and edge cases

Relay broken down or unreachable: carries nothing that day, businesses buy outside, nothing else follows. Demolished: the same from the next daily run. No clients in reach: upkeep and no income. An older save: loads unchanged; existing software, finance, marketing and laboratory tenants gain nothing until a relay is built.

## 9. Save compatibility

No change to the save format.

## 10. Tests

`DataLinkTests`, listed in Formulas.md 89.

## 11. Acceptance criteria

- Given a relay on floor 10 and software offices on the same floor, each office's inspector shows its data links carried and the budget shows the fees.
- Given an office seven floors from the relay, it is carried by less than one on the relay's floor.
- Given a systems operations office beside the relay, the relay's inspector shows the links its staff add.
- A relay cannot be placed below floor 10.

## 12. Out of scope

Delay to orbit, secure channels, link prices that move, data for homes or the data hall, a ledger line of its own.

## 13. Originality check

- [x] Names and rules are this game's own.
- [x] No setting terms from an existing work.

## 14. Open questions

For the owner: whether reach by floors (not by walking route) reads well in play; whether systems operations should be a sector of its own; all the numbers.
