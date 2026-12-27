# Feature Spec: Evening venues

- **Kind:** Room type (four rooms), with one rule change to visits
- **Milestone:** M5, step S5-04, first group
- **Status:** Done (simulation, data, text, toolbar icons). Room pictures wait for S5-05.
- **Depends on open decisions:** none. Choice 4 of Sprint5.md (the size of the roster) was answered by the owner on 27 December 2026 for the planned list: "Continue with the new rooms planned."
- **Depends on features:** shop kinds (Formulas.md 32), goods (34), tenant hours (17), noise by time of day (85), research (53, 54).

## 1. Player-facing summary

Four larger places to eat and to spend an evening: a restaurant, a club, a gym and a theatre. A tower that has outgrown its food counters and lounges lets one of these in place of several small rooms. Each keeps its own hours and brings its own trouble for the neighbours, so where it goes matters.

## 2. Pillar check

The economy loop and the layout puzzle (GamePillars): they are sinks for residents' spending that would otherwise leave the tower, and each is a placement problem (the club's noise at night, the theatre's crowd at the elevator).

## 3. Behaviour

A tenant rents each room, as with the food counter and the lounge. The tower earns rent and the sales levy. People in the tower visit on food and leisure trips; the tenant leaves if too few come (the customer score of Formulas.md 7).

- **Restaurant.** Meals. Open 11 to 23. Twice a food counter's spend a visit and more than twice its seats. Uses food from the tower or outside.
- **Club.** Leisure. Open 18 to 2. Three times a lounge's room. The loudest room in the tower at night, with vibration.
- **Gym.** Leisure. Open 6 to 22, so it takes the morning and midday trips nothing else is open for. Cheap visits, no goods, a little vibration by day.
- **Theatre.** Leisure. Open 13 to 24. The widest tenant room (10 cells) and the most seats (60). Crowds the floor around it.

Opening hours now count for every room that takes visitors: nobody sets out for a closed room. Residents gain leisure trips in the evening so the evening rooms have trade.

### Faucets and sinks

| Flow | Direction | Source or destination | Scales with |
|---|---|---|---|
| Rent | income | tenant to tower | tier, rent slider |
| Sales levy | income | tenant to tower | visits, the sales rate |
| Upkeep | cost | tower | fixed per room, wear |
| Food and general goods | goods in | docks, storage, hydroponics | visits |
| Waste | goods out | sanitation or the disposal fee | visits |
| Power and water | cost | utilities | fixed per room |

Each added venue adds capacity to its kind; past what residents spend, it gets too few customers and its tenant leaves, so more venues do not mean more income without more people.

### Traffic it creates

Food trips at midday and early evening; leisure trips at 7:00, 18:00 to 21:00 on work days and through rest days until 22:00. A full theatre is 60 people on one floor at once, the heaviest single load a tenant room puts on an elevator.

### Effects on neighbours

Given in the table of Formulas.md 87. No amenity value and no service.

## 4. Data

The rows are in `Assets/Data/Csv/Rooms.csv` and `TestBlueprints.cs`; the values and their reasons are in Formulas.md 87. One research node, `tech.venues` (90 points, after `tech.leisure`, 60 residents). No new fields.

Text keys: `room.restaurant.name` / `.summary`, `room.club.*`, `room.gym.*`, `room.theatre.*`, `tech.venues.name` / `.summary`. The same change adds the `.summary` the build menu lacked for the bank branch, brokerage, investment house, owner's residence, gallery, vault and data hall.

## 5. Formulas

Formulas.md 87.

- [x] No step functions in money or satisfaction. Opening is a yes or no by its nature; it is softened by each tenant's own hour (doors open over two hours) and by serving everyone already on the way.
- [x] Consequences keep their buffers: a venue with too few customers leaves by the existing grace rules.
- [x] Every term is in an existing breakdown (sales, customers, nuisance).
- [x] No constant is a literal in code.

## 6. Simulation changes

- `TowerSim.IsOpen(room)`; `TripGenerationSystem.ChooseVisitRoom` skips closed rooms. No new system, state, command or event.
- The residents' leisure curve gains evening hours.
- Cost: one comparison per candidate room per choice.

## 7. Presentation

- View: none yet. The four rooms draw as the plain room until S5-05.
- Inspector, overlays: the existing shop lines and the noise, vibration and crowd overlays.
- Build menu: under Shops, locked with the flask until "Evening venues" is researched. Each has a drawn toolbar icon.
- Audio: S5-07.

## 8. Failure and edge cases

Unreachable, no staff, no stock, short power, demolished while occupied: as any shop. A room demolished or closed while people walk to it: they are turned back at the door and go home, as before. An older save: loads unchanged; the rooms are locked until the node is researched. A tower with a lounge and nothing else open in the morning: morning leisure trips are not emitted, which is not a failed trip.

## 9. Save compatibility

No change to the save format.

## 10. Tests

`VenueTests` (listed in Formulas.md 87), covering the visit and levy of each room, the hours at their edges, the nuisance order, and a save round trip. The stress and invariant suites run with the new blueprints present.

## 11. Acceptance criteria

- Given "Evening venues" is researched, a player can place each of the four rooms from the Shops group.
- Given a let club, when it is 10:00, then no resident sets out for it; at 21:00 they do.
- Given a home beside a club, its noise load is higher than beside a lounge.
- Days 3, 6 and 10 of a new tower earn the same as before to within 1 percent.

## 12. Out of scope

Shows at set times, ticket prices the player sets, outside visitors at leisure rooms, room art, sound.

## 13. Originality check

- [x] The four are everyday kinds of place with generic names; their sizes, numbers and rules are this game's own, and the roster as a whole (sector offices, makers, finance, the owner's rooms) does not reproduce another game's.
- [x] No setting terms from an existing work.

## 14. Open questions

All numbers are first values. Whether the club should be a separate room from the lounge at all is the owner's to say once he has seen both.
