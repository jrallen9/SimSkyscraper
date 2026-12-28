# Room specifications: the rooms built before step S5-04

Short specifications of the rooms that were built from a sprint line and never had one (Sprint5.md S5-04: "Existing rooms get a short specification written from what is built"). Each is written from the room as it stands on 28 December 2026: the numbers are read from `Assets/Data/Csv/Rooms.csv` and `EntityCatalog.md` and the words from the text table by `Tools/RoomSpecs/WriteRoomSpecs.py` (run it again after the importer; do not edit this page by hand), and the rules are in the sections of [Formulas.md](../../02_Simulation/Formulas.md) each names. Where a number here and the table differ, the table is right.

The nine rooms added in step S5-04 have full specifications of their own: [evening venues](FeatureSpec_EveningVenues.md), [more shops](FeatureSpec_MoreShops.md) and [data links](FeatureSpec_DataLinks.md). The elevators are in [FeatureSpec_ElevatorScheduling.md](FeatureSpec_ElevatorScheduling.md), the sectors in [FeatureSpec_OutsideEconomyAndOfficeServices.md](FeatureSpec_OutsideEconomyAndOfficeServices.md), and the finance rooms and the owner's rooms in [FeatureSpec_FinanceInvestmentsAndOwnersWealth.md](FeatureSpec_FinanceInvestmentsAndOwnersWealth.md).

**What holds for every room here.** Money is per day. Every room pays upkeep; a room marked "fixed" pays it whether used or not. Rooms open the moment they are paid for (OD-23). A tenant room earns the tower rent, and the levy on what its business takes in; its tenant warns and then leaves by the grace rules of Formulas.md 7. None has saved state of its own beyond what its Formulas section names. Each has a drawn toolbar icon; its picture in the tower is the code-drawn cel art until the art step S5-05. Almost every number is a first value that has been measured but not tuned by the owner; the balance pass is S5-10.

## Ways in

### Lobby (`room.lobby`)

- **What the player reads:** The entrance. People arrive and leave here, and every elevator that reaches the street opens in a lobby. Drag sideways to widen it.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 8 cells wide (it can be drawn from 2 to 96), ground floor only.
- **Money and utilities:** 500,000 to build, upkeep 5,000 fixed.
- **Who uses it:** lets 20 people a tick through; reaches 1,500 outside workers and 500 outside jobs.
- **Goods:** sends 2 carts an hour.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 1, 15, 16.
- **Tests:** `GridTests`, `PeopleRuleTests`, `CoreTests`, `ScenarioTests`

### Parking garage (`room.parking_garage`)

- **What the player reads:** A parking garage. A second door into the tower for people who drive: more outside workers can reach your offices and more outside visitors come to the shops. It costs a fixed upkeep and makes a little noise. With the parking fee on, everyone who comes in pays at the gate, but fewer come.
- **Earned by:** the research node "Parking garage" (60 points, once the tower has 90 residents).
- **Size and place:** 10 cells wide (it can be drawn from 6 to 40), ground floor only.
- **Money and utilities:** 1,200,000 to build, upkeep 15,000 fixed; uses 2 power and 0 water.
- **Who uses it:** lets 12 people a tick through; reaches 600 outside workers and 0 outside jobs; fee 250 when the parking fee is on.
- **Neighbours and needs:** gives off Noise 0.4 / 6 by day.
- **Rules:** Formulas.md 49.
- **Tests:** `UnlockTests`, `FeeTests`, `BuildMenuTests`

### Transit station (`room.transit_station`)

- **What the player reads:** A transit station. A rail stop on the ground floor, or a subway stop on any basement level: far more outside workers and outside jobs in reach than a lobby, and a fare on everyone who rides in. People arrive a train at a time, so plan elevators for the surge. Its upkeep is high whether or not anyone uses it.
- **Earned by:** the research node "Transit station" (150 points, once the tower has 90 residents).
- **Size and place:** 16 cells wide (it can be drawn from 12 to 40), no higher than floor 0.
- **Money and utilities:** 6,000,000 to build, upkeep 70,000 fixed; uses 6 power and 0 water.
- **Who uses it:** lets 24 people a tick through, who arrive every 10 ticks; reaches 3,000 outside workers and 1,500 outside jobs; fare 40.
- **Neighbours and needs:** gives off Noise 0.6 / 8.
- **Rules:** Formulas.md 57.
- **Tests:** `TransitTests`, `UnlockTests`

### Docking port (`room.docking_port`)

- **What the player reads:** A docking port. A shuttle dock from floor 10 up: a second way into the tower at the top, so the upper floors stop depending on the long ride from the lobby. People land a shuttle at a time and pay a landing fee. Goods can come and go here, and exports through it earn double. Its upkeep is very high whether or not anyone uses it.
- **Earned by:** the research node "Docking port" (400 points, after "Transit station" and "Freight elevator").
- **Size and place:** 12 cells wide (it can be drawn from 10 to 30), from floor 10 up.
- **Money and utilities:** 15,000,000 to build, upkeep 150,000 fixed; uses 10 power and 0 water.
- **Who uses it:** lets 4 people a tick through, who arrive every 30 ticks; reaches 600 outside workers and 600 outside jobs; fare 150.
- **Goods:** sends 20 carts an hour.
- **Neighbours and needs:** gives off Noise 0.8 / 10.
- **Rules:** Formulas.md 62.
- **Tests:** `DockTests`, `MilestoneFourTests`, `UnlockTests`

### Elevated rail station (`room.elevated_rail_station`)

- **What the player reads:** An elevated rail station. A maglev stop on floors 5 to 30: a second lobby part way up, so the middle of the tower fills and empties without the ride from the ground. Many outside workers and outside jobs in reach, and a fare on everyone who rides in. People arrive a train at a time. It is noisy and its upkeep is high whether or not anyone uses it.
- **Earned by:** the research node "Elevated rail" (250 points, after "Transit station").
- **Size and place:** 14 cells wide (it can be drawn from 12 to 40), from floor 5 up, no higher than floor 30.
- **Money and utilities:** 9,000,000 to build, upkeep 100,000 fixed; uses 8 power and 0 water.
- **Who uses it:** lets 20 people a tick through, who arrive every 10 ticks; reaches 2,500 outside workers and 1,200 outside jobs; fare 40.
- **Neighbours and needs:** gives off Noise 0.7 / 9.
- **Rules:** Formulas.md 64.
- **Tests:** `MidTowerTests`, `MilestoneFourTests`, `UnlockTests`, `ScenarioTests`

### Air taxi deck (`room.air_taxi_deck`)

- **What the player reads:** An air taxi deck. A landing bay for flying cars from floor 20 up. It carries few people at a high fare, and about half of them are professionals and a third researchers, so put it beside the offices and laboratories that are short of them. Its taxis wear out, so it uses up vehicles, from a vehicle maker in the tower or dearer from outside, and with none left it flies half as often. Its upkeep is fixed whether or not anyone lands.
- **Earned by:** the research node "Air taxi deck" (300 points, after "Transit station").
- **Size and place:** 6 cells wide (it can be drawn from 6 to 12), from floor 20 up.
- **Money and utilities:** 4,000,000 to build, upkeep 60,000 fixed; uses 4 power and 0 water.
- **Who uses it:** lets 1 people a tick through, who arrive every 8 ticks; reaches 200 outside workers and 100 outside jobs; fare 400.
- **Goods:** a shelf of 40 units of vehicles, uses 0.2 an hour.
- **Neighbours and needs:** gives off Noise 0.5 / 6 by day.
- **Rules:** Formulas.md 64, 84.
- **Tests:** `GoodsChainTests`, `MidTowerTests`, `MilestoneFourTests`, `UnlockTests`

### Skybridge (`room.skybridge`)

- **What the player reads:** A skybridge. An enclosed walkway to a neighbouring tower, on floors 15 to 60. People walk across at any moment and pay no fare. It brings that tower's shoppers to the shops near it, counting as three doors for outside visitors, and some of its workers, and your residents can take jobs across it. It is busy, so homes beside it mind the crowd. Its upkeep is fixed whether or not anyone crosses.
- **Earned by:** the research node "Skybridge" (350 points, after "Elevated rail").
- **Size and place:** 4 cells wide (it can be drawn from 4 to 8), from floor 15 up, no higher than floor 60, at an outside end of its floor, at most 4 to a tower.
- **Money and utilities:** 5,000,000 to build, upkeep 50,000 fixed; uses 2 power and 0 water.
- **Who uses it:** lets 6 people a tick through; reaches 400 outside workers and 400 outside jobs.
- **Neighbours and needs:** gives off Crowd 0.4 / 5.
- **Rules:** Formulas.md 65, 80.
- **Tests:** `MidTowerTests`, `MilestoneFourTests`, `UnlockTests`

## Rooms the tower runs

### Sky lobby (`room.sky_lobby`)

- **What the player reads:** A second lobby high up. It opens the next block of floors above it and is where express elevators change over.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 16 cells wide (it can be drawn from 8 to 96).
- **Money and utilities:** 4,000,000 to build, upkeep 60,000 fixed.
- **What it gives:** opens the next block of floors.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 20.
- **Tests:** `TallTowerTests`, `MilestoneFourTests`, `UnlockTests`, `BuildMenuTests`

### Garden (`room.garden`)

- **What the player reads:** A garden. Tenants nearby are happier, and people visit on rest days.
- **Earned by:** the research node "Leisure rooms" (30 points).
- **Size and place:** 6 cells wide.
- **Money and utilities:** 2,000,000 to build, upkeep 12,000 fixed; uses 1 power and 4 water.
- **Who uses it:** room for 20 visitors, never closed.
- **What it gives:** an amenity worth 0.6 within 60 ticks.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 23.
- **Tests:** `BreakdownTests`, `AmenityTests`, `UnlockTests`, `InvariantTests`

### Loading dock (`room.loading_dock`)

- **What the player reads:** A loading dock. Goods for the shops come in here and porters cart them through the tower. It sends many more carts an hour than the lobby can. Ground floor only.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 5 cells wide, ground floor only.
- **Money and utilities:** 1,500,000 to build, upkeep 20,000 fixed; uses 3 power and 0 water.
- **Goods:** sends 30 carts an hour.
- **Neighbours and needs:** gives off Noise 0.7 / 8 by day.
- **Rules:** Formulas.md 34.
- **Tests:** `NoiseTests`, `UnlockTests`, `GoodsTests`, `BuildMenuTests`

### Storage (`room.storage`)

- **What the player reads:** A storage room. It fills with food from the docks and hydroponics bays in quiet hours, and nearby food counters and provisions shops restock from it instead of waiting for carts from the ground floor. It starts empty.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 900,000 to build, upkeep 9,000 fixed; uses 2 power and 0 water.
- **Goods:** a shelf of 600 units of food, 2% spoils a day, sends 12 carts an hour.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 36.
- **Tests:** `UnlockTests`, `StorageTests`, `MoreGoodsTests`, `MilestoneThreeTests`

### Sanitation (`room.sanitation`)

- **What the player reads:** A sanitation room. Its carts fetch waste from shops and storage rooms and deal with it in the tower, so you pay no fee to have it taken away (the fee is 200 a unit of waste) and shops stay clean between deliveries. It smells, so keep it away from homes.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 800,000 to build, upkeep 9,000 fixed; uses 4 power and 3 water.
- **Goods:** fetches 8 carts of waste an hour.
- **Neighbours and needs:** gives off Odour 0.5 / 5.
- **Rules:** Formulas.md 42.
- **Tests:** `MilestoneThreeTests`, `UnlockTests`, `BuildMenuTests`

### Hydroponics (`room.hydroponics`)

- **What the player reads:** A hydroponics bay. It grows food in the tower every hour. Its food is cheaper than food from outside, so food counters, provisions shops and storage rooms take it first, and they pay the tower instead of an outside supplier. That also leaves the dock and lobby free for other freight. It costs upkeep whether the food sells or not, so build it once there are four or five food shops to buy it.
- **Earned by:** the research node "Growing bay" (60 points, once the tower has 4 shops).
- **Size and place:** 5 cells wide.
- **Money and utilities:** 1,000,000 to build, upkeep 12,000 fixed; uses 8 power and 10 water.
- **Goods:** a shelf of 300 units of food, makes 15 an hour, 5% spoils a day, sends 10 carts an hour.
- **Neighbours and needs:** gives off Odour 0.4 / 6.
- **Rules:** Formulas.md 37, 47.
- **Tests:** `MoreGoodsTests`, `MilestoneThreeTests`, `UnlockTests`, `ProductionTests`

### Fabricator (`room.fabricator`)

- **What the player reads:** A fabricator bay. It makes parts in the tower every hour. Medical device makers and vehicle makers take its parts before any from outside, at a lower price, and they pay the tower instead of an outside supplier. That also leaves the dock and lobby free for other freight. It costs upkeep whether the parts are wanted or not, and it is noisy, so build it near the makers and away from homes. Opened by the research that opens medical device makers.
- **Earned by:** the research node "Medical device makers" (150 points, after "Health care", once the tower has 12 staff in Laboratory).
- **Size and place:** 4 cells wide.
- **Money and utilities:** 1,500,000 to build, upkeep 9,000 fixed; uses 10 power and 2 water.
- **Goods:** a shelf of 240 units of parts, makes 12 an hour, sends 8 carts an hour.
- **Neighbours and needs:** gives off Noise 0.4 / 6 by day.
- **Rules:** Formulas.md 84.
- **Tests:** `GoodsChainTests`, `UnlockTests`

### Power plant (`room.power_plant`)

- **What the player reads:** A power plant. It adds power beyond what the site's mains give. Build one when the demand window shows power nearly all in use, or on a high floor the mains do not reach: it serves 15 floors above and below it. It is noisy and shakes its neighbours, so keep it away from homes.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 2,000,000 to build, upkeep 60,000 fixed; uses 0 power and 2 water; supplies 300 power over 15 floors each way.
- **Neighbours and needs:** gives off Noise 0.6 / 7, Vibration 0.5 / 5.
- **Rules:** Formulas.md 39, 40.
- **Tests:** `UtilityTests`, `UnlockTests`, `NoiseTests`, `MilestoneFourTests`

### Water plant (`room.water_plant`)

- **What the player reads:** A water plant. It adds water beyond what the site's mains give. Build one when the demand window shows water nearly all in use, or on a high floor the mains do not reach: it serves 15 floors above and below it. It smells, so keep it away from homes and shops.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 1,500,000 to build, upkeep 40,000 fixed; uses 6 power and 0 water; supplies 220 water over 15 floors each way.
- **Neighbours and needs:** gives off Odour 0.5 / 6.
- **Rules:** Formulas.md 39, 40.
- **Tests:** `UtilityTests`, `UnlockTests`, `MilestoneFourTests`, `BuildMenuTests`

### Security post (`room.security_post`)

- **What the player reads:** Security. Covers rooms within walking reach, up to a daily limit of calls.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 3 cells wide.
- **Money and utilities:** 1,500,000 to build, upkeep 20,000 fixed; uses 2 power and 0 water.
- **What it gives:** security cover within 70 ticks of route, 30 calls a day.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 6, 21, 83.
- **Tests:** `IncidentTests`, `VaultTests`, `UnlockTests`, `SaveFixtureTests`

### Kitchen (`room.kitchen`)

- **What the player reads:** A shared kitchen. It cooks the staff meals of every business within reach, up to 400 a day. Each business pays the tower for them, less than it pays a caterer outside, so it keeps more profit too. It uses food, which the tower pays for: a hydroponics bay's food comes first. Worth building once a few hundred people work within reach.
- **Earned by:** the research node "Shared kitchen" (80 points, after "Growing bay").
- **Size and place:** 5 cells wide.
- **Money and utilities:** 1,200,000 to build, upkeep 20,000 fixed; uses 5 power and 5 water.
- **Goods:** a shelf of 120 units of food, uses 4 an hour, 5% spoils a day.
- **What it gives:** cooks 400 staff meals a day.
- **Neighbours and needs:** gives off Odour 0.3 / 4.
- **Rules:** Formulas.md 51.
- **Tests:** `BuildMenuTests`, `UnlockTests`, `KitchenTests`

### Clinic (`room.clinic`)

- **What the player reads:** A clinic. Treats tenants within reach, up to a daily limit of patients. It uses medical devices, paid for by the tower: cheaper from a maker in the tower than from outside. Short of them it treats fewer people.
- **Earned by:** the research node "Health care" (60 points, once the tower has 60 residents).
- **Size and place:** 4 cells wide.
- **Money and utilities:** 3,000,000 to build, upkeep 40,000 fixed; uses 3 power and 2 water.
- **Goods:** a shelf of 40 units of devices, uses 0.5 an hour.
- **What it gives:** medical cover within 90 ticks of route, 24 calls a day.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 6, 21, 43, 83.
- **Tests:** `ServiceTests`, `UnlockTests`, `DeviceTests`, `SaveFixtureTests`

### Owner's residence (`room.owners_residence`)

- **What the player reads:** The owner's residence. The charter holder's own home, from floor 10 up, one to a tower. It shows up to eight luxury pieces and two works of art, which count toward the owner's standing. It earns nothing and costs upkeep every day.
- **Earned by:** the research node "The owner's rooms" (120 points, once the tower has 90 residents).
- **Size and place:** 8 cells wide, from floor 10 up, at most 1 to a tower.
- **Money and utilities:** 20,000,000 to build, upkeep 60,000 fixed; uses 4 power and 3 water.
- **What it gives:** shows 2 works of art and 8 luxury pieces.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 70.
- **Tests:** `EstateTests`, `WealthBalanceTests`, `UnlockTests`, `ScenarioTests`

### Gallery (`room.gallery`)

- **What the player reads:** A gallery. It shows up to six works of art from the owner's holdings, which count toward the owner's standing. It earns nothing and costs upkeep every day.
- **Earned by:** the research node "The owner's rooms" (120 points, once the tower has 90 residents).
- **Size and place:** 6 cells wide.
- **Money and utilities:** 12,000,000 to build, upkeep 40,000 fixed; uses 3 power and 1 water.
- **What it gives:** shows 6 works of art and 0 luxury pieces.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 70.
- **Tests:** `EstateTests`, `WealthBalanceTests`, `UnlockTests`, `ScenarioTests`

### Vault (`room.vault`)

- **What the player reads:** A vault. A strongroom below ground that holds up to 40 units of precious resources. It needs a security post within reach: unguarded, what is in it costs twice as much to keep.
- **Earned by:** the research node "The vault" (200 points, after "The owner's rooms").
- **Size and place:** 5 cells wide, ground floor only, below ground only.
- **Money and utilities:** 15,000,000 to build, upkeep 50,000 fixed; uses 2 power and 0 water.
- **What it gives:** holds 40 units of precious resources.
- **Neighbours and needs:** gives off nothing; needs security, medical and maintenance cover by 1, 0, 0.
- **Rules:** Formulas.md 71.
- **Tests:** `VaultTests`, `WealthBalanceTests`, `UnlockTests`

### Data hall (`room.data_hall`)

- **What the player reads:** A data hall. It holds up to 40 racks of compute that the owner buys. It draws more power and water than any other room and is loud at all hours, so check the supply before building one and keep it away from homes.
- **Earned by:** the research node "The data hall" (300 points, after "The owner's rooms", once the tower has 24 staff in Software).
- **Size and place:** 6 cells wide.
- **Money and utilities:** 25,000,000 to build, upkeep 80,000 fixed; uses 60 power and 24 water.
- **What it gives:** holds 40 racks.
- **Neighbours and needs:** gives off Noise 0.6 / 8; needs security, medical and maintenance cover by 0, 0, 1.
- **Rules:** Formulas.md 78.
- **Tests:** `ComputeTests`, `WealthBalanceTests`, `UnlockTests`, `TrainingTests`

### School (`room.school`)

- **What the player reads:** A trade school. Residents who live close by, on its floor or a short walk away, gain trades and technical skills, up to 60 working residents, and their homes pay more rent. Put it among crew quarters and technician's studios. Its upkeep is high whoever attends.
- **Earned by:** the research node "Trade school" (80 points, once the tower has 60 residents).
- **Size and place:** 6 cells wide.
- **Money and utilities:** 4,000,000 to build, upkeep 60,000 fixed; uses 3 power and 2 water.
- **What it gives:** teaches vocational skills to 60 working residents within 36 ticks, and their homes pay 15% more rent.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 63.
- **Tests:** `EducationTests`, `MilestoneFourTests`, `UnlockTests`

### University (`room.university`)

- **What the player reads:** A university. Residents who live close by gain professional and research skills, up to 80 working residents, their homes pay more rent, and laboratories beside it earn more research. Put it among suites, research residences and laboratories. Its upkeep is very high whoever attends.
- **Earned by:** the research node "University" (250 points, after "Trade school", once the tower has 24 staff in Laboratory).
- **Size and place:** 12 cells wide.
- **Money and utilities:** 14,000,000 to build, upkeep 150,000 fixed; uses 8 power and 4 water.
- **What it gives:** teaches higher skills to 120 working residents within 30 ticks, and their homes pay 20% more rent.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 63.
- **Tests:** `EducationTests`, `MilestoneFourTests`, `UnlockTests`, `ScenarioTests`

### Maintenance bay (`room.maintenance_bay`)

- **What the player reads:** Maintenance. Repairs wear on rooms within reach, up to a daily limit of jobs.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 3 cells wide.
- **Money and utilities:** 1,200,000 to build, upkeep 15,000 fixed; uses 2 power and 1 water.
- **What it gives:** maintenance cover within 70 ticks of route, 40 calls a day.
- **Neighbours and needs:** gives off nothing.
- **Rules:** Formulas.md 21, 24, 46.
- **Tests:** `BreakdownTests`, `WearTests`, `UnlockTests`, `SaveFixtureTests`

## Homes

### Apartment small (`room.apartment_small`)

- **What the player reads:** A home for anyone. Residents pay rent, travel to work and out to eat, and leave if the building lets them down. Its residents are a mix of every kind of worker, set by its tenant tier.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 3 cells wide.
- **Money and utilities:** 350,000 to build, upkeep 7,000, rent 38,000 at the first tier; uses 2 power and 3 water.
- **Who uses it:** 3 residents, any type of worker.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 1, 0.5, 0.5, 0.5; needs security, medical and maintenance cover by 1, 1, 0.5.
- **Rules:** Formulas.md 7, 9, 58.
- **Tests:** `ResidentTests`, `DemandTests`, `ServiceTests`, `NoiseTests`

### Crew quarters (`room.crew_quarters`)

- **What the player reads:** A small, cheap home built for tradespeople. Most of its working residents are tradespeople, more so with low rent, a quick way out to the lobby, garage or station, and construction work within reach. They will live further from their work than anyone else.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 2 cells wide.
- **Money and utilities:** 200,000 to build, upkeep 4,500, rent 21,000 at the first tier; uses 2 power and 3 water.
- **Who uses it:** 3 residents, built for trades workers (80% of its places).
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0.5, 0.25, 0.25; needs security, medical and maintenance cover by 1, 1, 0.5.
- **Rules:** Formulas.md 58, 59.
- **Tests:** `ResidentTests`, `MilestoneFourTests`, `ScenarioTests`, `EducationTests`

### Technician studio (`room.technician_studio`)

- **What the player reads:** A compact home built for technicians. Most of its working residents are technicians, more so close to the workshops and makers that need them, with fair rent and shops nearby.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 3 cells wide.
- **Money and utilities:** 340,000 to build, upkeep 7,000, rent 34,000 at the first tier; uses 2 power and 3 water.
- **Who uses it:** 3 residents, built for technical workers (70% of its places).
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.75, 0.5, 0.5, 0.5; needs security, medical and maintenance cover by 1, 1, 0.5.
- **Rules:** Formulas.md 58, 59.
- **Tests:** `MilestoneFourTests`, `ResidentTests`, `UnlockTests`, `EducationTests`

### Professional suite (`room.professional_suite`)

- **What the player reads:** A roomy home built for professionals. Most of its working residents are professionals, more so near their offices, with fast elevators to the way out, and shops and a lounge nearby.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 560,000 to build, upkeep 11,000, rent 60,000 at the first tier; uses 3 power and 4 water.
- **Who uses it:** 4 residents, built for professional workers (70% of its places).
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 1, 0.75, 0.5, 0.5; needs security, medical and maintenance cover by 1, 1, 0.5.
- **Rules:** Formulas.md 58, 59.
- **Tests:** `MilestoneFourTests`, `ResidentTests`, `UnlockTests`

### Research residence (`room.research_residence`)

- **What the player reads:** The finest home, built for researchers. Many of its working residents are researchers, more so somewhere quiet and high, right beside the laboratories, with a clinic and a garden close by. They will not live far from their work.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 5 cells wide.
- **Money and utilities:** 800,000 to build, upkeep 15,000, rent 80,000 at the first tier; uses 4 power and 4 water.
- **Who uses it:** 5 residents, built for research workers (60% of its places).
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 1.5, 1, 0.75, 0.5; needs security, medical and maintenance cover by 1, 1, 0.5.
- **Rules:** Formulas.md 58, 59.
- **Tests:** `ResidentTests`, `MilestoneFourTests`, `EducationTests`, `UnlockTests`

## Offices and makers

### Office small (`room.office_small`)

- **What the player reads:** A small office. A company rents it, brings workers every work day, and pays rent while it stays.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 560,000 to build, upkeep 14,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 12 jobs; each staffed job earns its business 13,000 and costs it 4,000 in wages and 1,500 in supplies.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 7, 9, 29.
- **Tests:** `GridTests`, `MidTowerTests`, `BreakdownTests`, `BlueprintCsvTests`

### Office construction (`room.office_construction`)

- **What the player reads:** A construction firm. It buys engineering from a civil engineering office in the tower if one reaches it, and from outside at a higher price if not. Linked staff nearby lift its revenue. Its jobs need tradespeople, who mostly live in plain homes.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 630,000 to build, upkeep 15,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 12 jobs for trades workers; each staffed job earns its business 14,000 and costs it 4,500 in wages and 500 in supplies; sector Construction, buys from CivilEngineering.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 30, 50.
- **Tests:** `ResidentTests`, `SectorTests`, `ProgrammeTests`, `MilestoneFourTests`

### Office civil engineering (`room.office_civil_engineering`)

- **What the player reads:** A civil engineering firm. Supplies construction, and buys software and systems the same way: cheaper from a software office in the tower, dearer from outside. Its jobs need professionals, who mostly live in higher-tier homes.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 630,000 to build, upkeep 15,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 12 jobs for professional workers; each staffed job earns its business 14,500 and costs it 5,000 in wages and 500 in supplies; sector CivilEngineering, buys from Software.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 30, 50.
- **Tests:** `MilestoneFourTests`, `FocusTests`, `WorkerTypeTests`, `UnlockTests`

### Office software (`room.office_software`)

- **What the player reads:** A software and systems firm. Supplies civil engineering, marketing and laboratories within reach, up to what its staff can carry. Its income pays the levy on subscriptions. Its jobs need professionals, who mostly live in higher-tier homes.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 630,000 to build, upkeep 15,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 12 jobs for professional workers; each staffed job earns its business 15,000 and costs it 5,500 in wages and 1,500 in supplies; sector Software.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 30, 50, 89.
- **Tests:** `DataLinkTests`, `UnlockTests`, `FundTests`, `MoreSectorTests`

### Office repair (`room.office_repair`)

- **What the player reads:** Repair technicians. They mend broken rooms within reach for a fee, which is their income; cheaper than an outside crew, and they hire as the work comes in. A maintenance bay mends for nothing beyond its upkeep. Its jobs need technicians, who mostly live in mid-tier homes.
- **Earned by:** the research node "Repair services" (40 points).
- **Size and place:** 4 cells wide.
- **Money and utilities:** 630,000 to build, upkeep 15,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 12 jobs for technical workers; each staffed job earns its business 10,000 and costs it 4,500 in wages and 800 in supplies; sector Repair.
- **What it gives:** 0.25 units of repair work a staffed job a day.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 46.
- **Tests:** `BreakdownTests`, `UnlockTests`

### Bank branch (`room.bank_branch`)

- **What the player reads:** A bank branch. A finance tenant that pays rent and the levy like any office, and buys software. While one is open the tower has a credit line to borrow on, and businesses within reach get working capital, so they let staff go more slowly in a slump. Its jobs need professionals.
- **Earned by:** the research node "Bank branches" (150 points).
- **Size and place:** 4 cells wide.
- **Money and utilities:** 900,000 to build, upkeep 15,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 10 jobs for professional workers; each staffed job earns its business 18,000 and costs it 6,500 in wages and 2,000 in supplies; sector Finance, buys from Software.
- **What it gives:** a credit line of 30,000,000 and working capital for 20 businesses.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 72, 73, 89.
- **Tests:** `BankTests`, `FinanceSectorTests`, `WorkerTypeTests`, `WealthBalanceTests`

### Brokerage (`room.brokerage`)

- **What the player reads:** A brokerage. A finance tenant with high revenue that swings widely with the outside economy. While one is open the owner buys and sells holdings at a narrower spread, can sell more lots a day, and can place Seawall bonds. Its jobs need professionals.
- **Earned by:** the research node "Brokerages" (250 points, after "Bank branches").
- **Size and place:** 4 cells wide.
- **Money and utilities:** 1,000,000 to build, upkeep 15,000, rent 70,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 8 jobs for professional workers; each staffed job earns its business 26,000 and costs it 9,000 in wages and 3,000 in supplies; sector Finance, buys from Software.
- **What it gives:** narrows the owner's spread by 0.07, 3 more lots a day, bonds up to 100,000,000.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 72, 74, 89.
- **Tests:** `BrokerTests`, `WealthBalanceTests`, `FinanceSectorTests`, `WorkerTypeTests`

### Investment house (`room.investment_house`)

- **What the player reads:** An investment house. The dearest tenant by the job. While one is open it manages up to three of the owner's sector funds. Its jobs need professionals.
- **Earned by:** the research node "Investment houses" (350 points, after "Brokerages", once the tower has 24 staff in Software).
- **Size and place:** 4 cells wide.
- **Money and utilities:** 1,200,000 to build, upkeep 15,000, rent 80,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 6 jobs for professional workers; each staffed job earns its business 40,000 and costs it 14,000 in wages and 4,000 in supplies; sector Finance, buys from Software.
- **What it gives:** manages 3 sector funds.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 72, 76, 89.
- **Tests:** `WealthBalanceTests`, `WorkerTypeTests`, `UnlockTests`, `FundTests`

### Office marketing (`room.office_marketing`)

- **What the player reads:** A marketing firm. Supplies vehicle makers within reach and buys software. Its revenue swings hard with the outside economy. Its jobs need professionals, who mostly live in higher-tier homes.
- **Earned by:** the research node "Marketing offices" (80 points, once the tower has 12 staff in Software).
- **Size and place:** 4 cells wide.
- **Money and utilities:** 630,000 to build, upkeep 15,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 12 jobs for professional workers; each staffed job earns its business 13,500 and costs it 4,500 in wages and 800 in supplies; sector Marketing, buys from Software.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 30, 38, 89.
- **Tests:** `UnlockTests`, `MoreSectorTests`, `MilestoneFourTests`, `WorkerTypeTests`

### Lab (`room.lab`)

- **What the player reads:** A laboratory. Supplies medical device makers within reach and buys software. Steady through booms and slumps. Its jobs need researchers, who are scarce outside and live in the best homes.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 4 cells wide.
- **Money and utilities:** 630,000 to build, upkeep 15,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 12 jobs for research workers; each staffed job earns its business 16,500 and costs it 6,000 in wages and 1,500 in supplies; sector Laboratory, buys from Software.
- **What it gives:** 1 research point a staffed job a day.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 30, 53, 89.
- **Tests:** `ResidentTests`, `WorkerTypeTests`, `MilestoneFourTests`, `ResearchTests`

### Office medical devices (`room.office_medical_devices`)

- **What the player reads:** A medical device maker. Its staff make devices every hour. It needs parts, which come in from outside by freight: with none it makes nothing and lets staff go. Clinics and pharmacies in the tower take the devices, and the rest is exported through a dock or the lobby for a handling fee. Buys laboratory work, cheaper from a lab in the tower. It needs a freight route, or its shelf fills and it earns less. Its jobs need technicians, who mostly live in mid-tier homes.
- **Earned by:** the research node "Medical device makers" (150 points, after "Health care", once the tower has 12 staff in Laboratory).
- **Size and place:** 4 cells wide.
- **Money and utilities:** 630,000 to build, upkeep 15,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 12 jobs for technical workers; each staffed job earns its business 16,500 and costs it 5,500 in wages and 1,000 in supplies; sector MedicalDevices, buys from Laboratory.
- **Goods:** a shelf of 120 units of devices, makes 3 an hour, needs 1 of parts for each unit, sends 6 carts an hour.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 43, 44.
- **Tests:** `DeviceTests`, `MoreSectorTests`, `MoreGoodsTests`, `MilestoneFourTests`

### Office automotive (`room.office_automotive`)

- **What the player reads:** A vehicle maker. Its staff turn parts and fittings into vehicles. The parts come from a fabricator bay in the tower or from outside, the fittings from outside, and without either nothing is made. An air taxi deck in the tower takes vehicles for its fleet; the rest are exported through a dock or the lobby for a handling fee four times that of a device. It moves a lot of freight, so give it a dock and a service elevator. Buys marketing, cheaper from a firm in the tower. Its sales pay the levy on goods and swing hard with the outside economy. Its jobs need technicians, who mostly live in mid-tier homes.
- **Earned by:** the research node "Vehicle makers" (200 points, after "Marketing offices" and "Freight elevator", once the tower has 12 staff in Marketing).
- **Size and place:** 4 cells wide.
- **Money and utilities:** 630,000 to build, upkeep 15,000, rent 60,000 at the first tier; uses 4 power and 1 water.
- **Who uses it:** 12 jobs for technical workers; each staffed job earns its business 15,500 and costs it 5,000 in wages and 1,200 in supplies; sector Automotive, buys from Marketing.
- **Goods:** a shelf of 60 units of vehicles, makes 1 an hour, needs 3 of parts for each unit, and 0.25 of general goods, sends 4 carts an hour.
- **Neighbours and needs:** gives off nothing; minds noise, odour, vibration and crowd by 0.5, 0, 0.3, 0; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 44, 84.
- **Tests:** `GoodsChainTests`, `MoreSectorTests`, `WorkerTypeTests`, `UnlockTests`

## Shops

### Shop provisions (`room.shop_provisions`)

- **What the player reads:** A provisions shop. Residents stop here for food and everyday goods. Without one, that spending leaves the tower.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 3 cells wide.
- **Money and utilities:** 380,000 to build, upkeep 9,000, rent 40,000 at the first tier; uses 3 power and 1 water.
- **Who uses it:** 3 jobs; room for 10 visitors who spend 900 a visit, 40 visits a day expected, open 7 to 23.
- **Goods:** a shelf of 240 units of food, 2 a visit, 4% spoils a day.
- **Neighbours and needs:** gives off nothing; needs security, medical and maintenance cover by 0.5, 0, 1.
- **Rules:** Formulas.md 32, 34, 87.
- **Tests:** `ShopKindTests`, `UnlockTests`, `ScenarioTests`, `MoreGoodsTests`

### Shop pharmacy (`room.shop_pharmacy`)

- **What the player reads:** A pharmacy. Residents buy medical devices here for everyday health. Its shelf fills from a medical devices office in the tower, or from outside at a higher price.
- **Earned by:** the research node "Health care" (60 points, once the tower has 60 residents).
- **Size and place:** 3 cells wide.
- **Money and utilities:** 420,000 to build, upkeep 10,000, rent 45,000 at the first tier; uses 3 power and 1 water.
- **Who uses it:** 3 jobs; room for 8 visitors who spend 1,400 a visit, 30 visits a day expected, open 8 to 22.
- **Goods:** a shelf of 60 units of devices, 0.5 a visit.
- **Neighbours and needs:** gives off nothing; needs security, medical and maintenance cover by 0.5, 0, 1.
- **Rules:** Formulas.md 43, 87.
- **Tests:** `DeviceTests`, `UnlockTests`, `BuildMenuTests`

### Lounge (`room.lounge`)

- **What the player reads:** A lounge. People come to relax and spend in the evening and on rest days. It is noisy for its neighbours.
- **Earned by:** the research node "Leisure rooms" (30 points).
- **Size and place:** 4 cells wide.
- **Money and utilities:** 630,000 to build, upkeep 14,000, rent 50,000 at the first tier; uses 3 power and 2 water.
- **Who uses it:** 4 jobs; room for 16 visitors who spend 1,500 a visit, 30 visits a day expected, open 12 to 24.
- **Goods:** a shelf of 60 units of general goods, 0.5 a visit, 2% spoils a day.
- **Neighbours and needs:** gives off Noise 0.9 / 8 at night; needs security, medical and maintenance cover by 1, 0, 1.
- **Rules:** Formulas.md 23, 32, 85, 87.
- **Tests:** `NoiseTests`, `UnlockTests`, `VenueTests`, `ShopKindTests`

### Food counter (`room.food_counter`)

- **What the player reads:** A food counter. Workers and residents come to eat here, and it earns rent and sales from the lunch rush. It sells food, from a hydroponics bay or storage room in the tower or from outside.
- **Earned by:** nothing. A new tower can build it from the first day.
- **Size and place:** 3 cells wide.
- **Money and utilities:** 420,000 to build, upkeep 11,000, rent 45,000 at the first tier; uses 3 power and 3 water.
- **Who uses it:** 4 jobs; room for 12 visitors who spend 1,200 a visit, 40 visits a day expected, open 10 to 22.
- **Goods:** a shelf of 120 units of food, 1 a visit, 10% spoils a day.
- **Neighbours and needs:** gives off Noise 0.8 / 8, Odour 0.5 / 5; needs security, medical and maintenance cover by 0.5, 0, 1.
- **Rules:** Formulas.md 1, 16, 32, 34, 87.
- **Tests:** `GoodsTests`, `UnlockTests`, `ShopKindTests`, `ScenarioTests`

## Open questions

- The owner has ruled on few of these numbers; they stand as measured first values until the balance pass (S5-10).
- Rooms whose rules rest on a reading that was never ruled are listed in Sprint4.md item 6 and Sprint5.md ("Choices built on the coordinator's picks").
