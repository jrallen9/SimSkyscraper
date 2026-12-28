# Feature Spec: More shops

- **Kind:** Room type (three rooms)
- **Milestone:** M5, step S5-04, second group
- **Status:** Done (simulation data, text, toolbar icons). Room pictures wait for S5-05.
- **Depends on open decisions:** none. The owner on the planned list, 27 December 2026: "Continue with the new rooms planned."
- **Depends on features:** shop kinds (Formulas.md 32), goods kinds (43, 44), opening hours (87), research (53, 54).

## 1. Player-facing summary

Three more shops: a market hall, an outfitter and a bookshop. The market hall replaces a row of provisions shops in a large tower; the other two are small, quiet shops whose goods always come in from outside.

## 2. Pillar check

The economy loop and the supply puzzle (GamePillars): more of residents' spending stays in the tower, and each shop asks something different of freight and of its neighbours.

## 3. Behaviour

A tenant rents each. The tower earns rent and the sales levy. Residents come on shopping trips, outside visitors too.

- **Market hall.** Everyday goods. Eight cells, 110 expected visits a day. Sells food, so it takes a growing bay's or a storage room's food first and its stock spoils. A crowd by day and a little smell.
- **Outfitter.** Everyday goods. Few customers who each spend much more. General goods: no spoilage, always freighted in.
- **Bookshop.** Leisure spending, reached by a shopping trip, so outside visitors come to it. Silent. General goods.

### Faucets and sinks

| Flow | Direction | Source or destination | Scales with |
|---|---|---|---|
| Rent | income | tenant to tower | tier, rent slider |
| Sales levy | income | tenant to tower | visits, the sales rate |
| Upkeep, power, water | cost | tower | fixed per room, wear |
| Goods | goods in | docks, storage, growing bay (market hall only) | visits |
| Waste | goods out | sanitation or the disposal fee | visits |

More shops than the tower's spending supports get too few customers and their tenants leave (the customer score).

### Traffic it creates

Shopping trips at 17:00 to 20:00 on work days and through the day on rest days; porters with carts, most of all to the market hall (up to 220 units of food a day at full trade).

### Effects on neighbours

Formulas.md 88. No amenity value and no service.

## 4. Data

Rows in `Assets/Data/Csv/Rooms.csv` and `TestBlueprints.cs`; values in Formulas.md 88. One research node, `tech.retail` (70 points, four shops). No new fields.

Text keys: `room.market_hall.name` / `.summary`, `room.shop_outfitter.*`, `room.shop_books.*`, `tech.retail.name` / `.summary`.

## 5. Formulas

None new. Formulas.md 88 records the numbers.

## 6. Simulation changes

None. Data only.

## 7. Presentation

- View: none yet; the plain room until S5-05.
- Build menu: under Shops, locked until "Shopping floor" is researched. Each has a drawn toolbar icon.

## 8. Failure and edge cases

As any shop. An older save loads unchanged; the rooms are locked until the node is researched.

## 9. Save compatibility

No change.

## 10. Tests

`MoreShopsTests`, listed in Formulas.md 88. The stress and invariant suites run with the new blueprints present.

## 11. Acceptance criteria

- Given "Shopping floor" is researched, a player can place each of the three from the Shops group.
- Given a let market hall and outfitter, the demand window counts both under everyday goods; a bookshop under leisure.
- Given a tower whose only shop is a bookshop, outside visitors come to it.

## 12. Out of scope

New shop kinds with their own share of spending; goods made in the tower for these shops; room art; sound.

## 13. Originality check

- [x] Everyday kinds of shop with generic names; sizes, numbers and rules are this game's own.
- [x] No setting terms from an existing work.

## 14. Open questions

Whether clothes and books should become shop kinds of their own (see "Not built" in Formulas.md 88). All numbers are first values.
