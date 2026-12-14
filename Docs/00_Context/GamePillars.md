# Game Pillars

Status: first draft for owner review. Source of directives: `CLAUDE.md`. Anything marked **(OD-nn)** depends on an entry in [OpenDecisions.md](OpenDecisions.md); this doc proceeds on the recommended option there and nothing marked that way is final.

The title is SimSkyscraper (OD-03, decided). These docs mostly say "the game" and "the tower".

## What the game is

A tower-building economic management sim for Steam, built in Unity with C#. 3D isometric, cel-shaded. Set 100 to 200 years from now, in an original setting with a hard-sci-fi-leaning space opera tone (OD-19).

The player builds and operates one very tall building: offices, homes, shops, research, civic, education and entertainment space. People have to get between those rooms through lobbies, stairs, escalators, elevators, garages, transit stations and docking ports. Goods have to get to the shops and businesses that need them. Money has to stay positive.

It is an original game in the tower-sim genre. It does not recreate any existing game's name, characters, art, levels, room roster or rating structure, and it does not borrow any existing novel's or show's setting, factions, names or terms.

## Core fantasy

You are the operator of a vertical city. You see the whole machine at once, can open any floor, and every part of it is yours to arrange. When the morning rush clears the lobby in good order because of where you put the express elevators, that is the game.

Three feelings the game must deliver:

1. **Ownership of a living cross-section.** Thousands of people visibly going about a day inside a structure you laid out.
2. **Diagnosis.** Something is going wrong, the game shows you exactly what and why, and the fix is a layout or budget decision you can make.
3. **Earned height.** Every new band of floors is a new problem (longer trips, heavier structure, harder logistics), not just more of the same.

## Target player loop

### Minute to minute

1. Look at the tower and its overlays. Spot a problem or an opportunity: a queue at an elevator bank, a vacant floor, a shop out of stock, a noisy neighbour.
2. Click the thing and read the breakdown of why it is in that state.
3. Act: place, move or remove a room or a transport element; change a served-floor set, a rent slider, a policy.
4. Watch the change play out over the next in-game hours.

Nothing in this loop needs a menu deeper than two levels.

### Session (one sitting)

1. Pick a goal: open a new use (first research floor, first docking port), fix a district that is losing tenants, or push to the next unlock.
2. Fund it. Either wait on cash flow or take on a fixed-upkeep commitment the current income barely carries.
3. Build it, then absorb the second-order effects: new traffic patterns, new goods demand, new nuisance.
4. End with a tower that is visibly bigger or healthier, and with one new problem you want to come back to.

### Long term (a whole tower)

1. Early: a few floors, stairs and a single elevator bank. Learn rooms, rent and the daily rhythm.
2. Middle: zoning by height. Sky lobbies, express and local elevators, freight routes, service coverage, utilities.
3. Late: the tower is a logistics and budget puzzle at scale. Structural and maintenance costs grow faster than floor count, tenants expect more, and vertical transport is the scarce resource. The docking port and research unlocks open the top of the tower (OD-10, OD-11).

## Design pillars

### 1. Circulation is the game

The transport network (corridors, stairs, escalators, elevators, lobbies, garages, transit stations, docking ports) is the tower's circulatory system. It carries people, goods and service coverage. A room that cannot be reached does not function. Congestion throttles commutes, customer visits and deliveries, and all three feed money and satisfaction.

This is the tower translation of CLAUDE.md's road rule ("every building should validate road access; congestion throttles deliveries and commutes").

### 2. A closed, honest economy

Every faucet has a sink. Demand for homes, workplaces and commerce is interdependent: workplaces need workers, shops need goods and customers, residents need jobs and goods (OD-13). The numbers the player sees are the numbers the simulation uses. Nothing teleports, nothing is resolved off screen to hide a failure.

### 3. Every number has a reason the player can read

Any room can be clicked to show the exact factors behind its satisfaction, desirability, income and risk of vacancy. Every simulation field can be drawn as an overlay. If a mechanic cannot be explained in the inspector, it does not ship.

### 4. Friction before failure

Shortages and congestion hurt in proportion to their size and duration. Tenants complain for days before they leave. Utilities ration before they black out. The player always has time to see a problem coming and room to recover from it.

### 5. Height is the difficulty curve

Growth must create problems, not just income. Taller means longer trips, more transfers, heavier freight demand, higher structural upkeep, and tenants who expect more. This replaces the city-builder's "land scarcity and aging infrastructure" late game.

### 6. Believable near-future, original setting

Technology is extrapolated, not magic. New systems (new transport types, life-support and recycling plant, the docking port) appear as things with costs, capacity limits and failure modes. Names, factions and places are invented for this game (OD-19).

## Non-negotiable rules

Design rules:

- No instant death spirals. Every negative consequence has a grace period, hysteresis and a visible warning.
- No cliff-edge thresholds. Partial shortage gives partial penalty on a smooth curve.
- No hidden modifiers. Every factor in a formula is shown in an inspector or overlay.
- No fake simulation. People and goods that the player sees are a sample of flows the simulation actually moved.
- No snowball treasury. Costs and expectations scale with the tower.
- Fixed-upkeep buildings are a deliberate trap for players who unlock them too early; they are never a hidden one. The upkeep is shown before purchase.
- Sliders and policies are trade-offs, never free wins.
- Original content only, as stated above.

Technical rules (detail in [SystemMap.md](../01_Architecture/SystemMap.md) and [AntiPatterns.md](AntiPatterns.md)):

- The simulation is plain C#, deterministic, tick-driven, and runs headless.
- All state lives in simulation data, never in scene objects.
- People are cohorts and trip batches, not one object per person.
- Static balance data lives in read-only blueprints, not in prefabs or code.
- Formulas in [Formulas.md](../02_Simulation/Formulas.md) are the single source of truth for simulation math.

## City-builder principles translated to a tower

CLAUDE.md's "Game Design Context" is written for a city builder. This is how each principle is read for this game. Rows marked with an OD are real design choices, not obvious mappings.

| CLAUDE.md principle | Tower equivalent | Notes |
|---|---|---|
| Roads as the circulatory system; road access | Transport network of walkable floor regions plus vertical links; every room needs a route to an entrance | Obvious mapping |
| Roads carry power, water and services | People, goods and service reach travel the transport network. Power, water and waste use utility risers and plant rooms, not elevators | Design choice, OD-15 |
| RCI interdependence | Residential, Commercial, Workplace demand loop, with outside commuters and visitors arriving through entrances | Design choice, OD-13 |
| Service radius (travel time along roads) and capacity | Service reach measured as travel time through the transport network, plus a throughput cap per facility | Obvious mapping |
| Land value | Desirability per room, computed from height, quiet, access, services and amenities | Obvious mapping |
| Land value upgrades low density to high density | Desirability moves a room's tenant tier up or down; the player does not rebuild the room | Design choice, OD-14 |
| Zoning separation; pollution and noise radii | Nuisance fields (noise, odour, vibration, crowding) projected by room types, attenuating across cells and floors | Obvious mapping |
| Taxes as sliders | Rent sliders per room category and a levy on in-tower commerce | Design choice, OD-12 |
| Power blackouts, water shortages, overflowing landfills | Power, water and waste as capacity pools with buffers and rationing | Design choice, OD-15 |
| Maintenance debt traps (universities, docking bay, maglev depots) | High fixed upkeep on top-tier civic and transport rooms: university, docking port, transit station | Obvious mapping |
| Data map modes | Overlays drawn on the selected floor's plan from simulation arrays, with a per-floor summary on the whole-tower view | Follows OD-07 |
| Abstract agents; 50,000-population city | Cohorts per room and trip batches; target tower scale is a separate budget | Design choice, OD-08 |
| Dirty chunks for road edits | Dirty floor regions and transport components, recomputed when a build action commits | Obvious mapping |
| Aging infrastructure, land scarcity in late game | Wear, structural upkeep that grows with height, shaft space competing with rentable space | Obvious mapping |

## Out of scope for 1.0

- Multiplayer or co-op of any kind.
- More than one tower per save, or a city map around the tower.
- A flyable or simulated space layer. The docking port is an entrance and trade interface only (OD-10).
- Individually simulated citizens with names, relationships or bespoke daily schedules.
- First-person or free-walk camera.
- Multi-stage production chains deeper than two steps (OD-09).
- Scripted set-piece disasters (OD-20).
- Mod tools and Steam Workshop. The data pipeline should not block them later (OD-06).
- Console and mobile ports.
- Story campaign with characters and dialogue. Scenarios with goals are in scope (OD-11).
- Linux as a release platform (OD-02, decided: Windows and macOS).
