# Sprint 5 (Milestone 5, Content and Look)

Status (26 December 2026): **approved by the owner, and started.** His words: "milestone 5 is approved. Proceed with development and the closeout items from milestones, 1,2,3,4." Two things are read into them by the coordinator and were not named by him: that the nine choices at the end of this page stand as recommended, and that milestone 4 is closed with what it left carried forward into S5-02. Each is marked as a reading where it is recorded, and his own answer on any of them replaces it. He named milestones 1 and 2 as well as 3 and 4, so their leftovers are added to the list under S5-02. Who builds what: S5-01 (finance, investments and the owner's wealth) and S5-02 (the leftovers) each have their own thread; S5-03 (text to keys) touches every screen and waits until those two are clear of the interface. Scope and exit criteria come from [Roadmap.md](Roadmap.md) section M5; the open choices are in [OpenDecisions.md](../00_Context/OpenDecisions.md).

## What milestone 5 is for

Milestones 1 to 4 built the systems: people, rent, demand, businesses, goods, utilities, research, policies, entrances, scenarios. Milestone 5 turns them into the game a stranger could buy: every room the release needs, pictures and sound at release quality, screens in their final form, a first tower that teaches itself, and text that can be translated.

It also has two jobs the roadmap did not give it:

- **The owner's three ideas of 26 December 2026:** a finance sector (banking, brokerage, private equity), tower income that grows with the sectors it invests in, and an owner's collection (luxury goods, art, a vault of precious resources, or a growing data center) that can be shown off, hoarded or sold. They are being designed as one system in their own specification, and they are the answer to the late-game money question milestone 4 left open.
- **What milestones 3 and 4 left open** and did not fix.

The roadmap says milestone 5 sits "on top of systems that no longer change shape". So the last new systems go first, and the look, sound and teaching go on after them.

## What exists already that milestone 5 builds on

| Piece | Where it stands |
|---|---|
| Rooms | 39 rooms and 6 kinds of transport in `Rooms.csv` and `Transports.csv`. Two feature specifications exist (elevator scheduling, outside economy); most rooms were built from a sprint line, not a specification. |
| Art | Every room is drawn by code in the cel style (`Views/CelRooms.*`), with drawn toolbar icons, a skyline that changes with research, and a title screen. There are no modelled or painted assets, and `Assets/Art` holds only shaders. Much of it has not been seen in the game by the owner. |
| Sound | None. `Assets/Audio` is empty and no code plays a sound. |
| Screens | Already on UI Toolkit (`UI/Hud.*`): budget, charts, demand, inspector, overlays, minimap, research, scenarios, schedule, title, tooltips. Each was written when its system was, so they do not yet share one style. No settings screen, no key rebinding, no scaling. |
| Text | Rooms, tech and scenarios carry a name key, but the words on screen are English written into the code and the tables. Nothing is read from a language file. |
| Saves | One save, the quick save. "Load Game" on the title screen loads it (ADR009). Format 32, with a reference save for each milestone. |
| Teaching | None in the game. A one-page handout was planned in milestone 1. Four scenarios exist and none starts from an empty plot. |
| Late game | A full tower banks 7M to 8M ripples a day with nothing to spend it on, and research points have no use once the tree ends (Sprint4.md). The second is being fixed inside milestone 4; the first is what the owner's three ideas are for. |

## Order, each step one or more pull requests

| ID | Step | What the player gets | Exit check |
|---|---|---|---|
| S5-01 | **Finance, investments and the owner's wealth.** The owner's three ideas, as one system. Its steps F0 to F12 are listed below, copied from section 15 of [FeatureSpec_FinanceInvestmentsAndOwnersWealth.md](../03_Workflows/Specs/FeatureSpec_FinanceInvestmentsAndOwnersWealth.md) (pull request 118) | A finance sector in the tower; a way to put the tower's spare cash into its sectors and share in how they do; an owner's space that fills with what he buys, and that can be sold again | The specification's acceptance criteria (its section 11). At the least: the balance runs of milestone 4 are run again and a full tower no longer piles up cash with nothing to do; an investment can lose money; nothing bought is a hidden modifier |
| S5-02 | **Loose ends from milestones 1 to 4** (the list is below) | The small things that were left out: a list of saves, playing on after a scenario is lost, a scenario from an empty plot, and the others | Each item has its own test; earlier saves load |
| S5-03 | **Text moved to keys** | Nothing the player sees changes. Every word on screen is read from one table, and a made-up test language shows any word that was missed | A search finds no player-facing English left in the code; the test language shows no English in any window. **Built 27 December 2026** (pull request 144, [ADR010](../01_Architecture/ADRs/ADR010_TextTable.md)): about 1,500 texts in `Assets/Resources/Text/en.json`, the search is the test `TextTableTests`, and the test language is a button in the debug window. Not yet seen in the game by the owner; what the translation step will meet is listed in the ADR |
| S5-04 | **The room roster for 1.0** (choice 4), each room through [FeatureSpec_Template.md](../03_Workflows/FeatureSpec_Template.md). Existing rooms get a short specification written from what is built | The remaining rooms, in groups: places to eat and spend an evening, more kinds of shop, the common services the economy specification names (a fabricator bay, a data relay), emergency rooms if incidents are in (choice 5) | Every room has a specification, a row in `EntityCatalog.md` and passes the template's tests; days 3, 6 and 10 of a new tower are no slower. **First group built 27 December 2026** (Formulas 87, [FeatureSpec_EveningVenues.md](../03_Workflows/Specs/FeatureSpec_EveningVenues.md)): restaurant, club, gym and theatre, opening hours that count, and the seven build-menu descriptions that were missing. The owner on the planned list that day: "Continue with the new rooms planned." Found already built: the fabricator bay (S5-02), and the lounge serves as the bar. **Second group built 27 December 2026** (Formulas 88, [FeatureSpec_MoreShops.md](../03_Workflows/Specs/FeatureSpec_MoreShops.md)): market hall, outfitter and bookshop. **Third group built 27 December 2026** (Formulas 89, [FeatureSpec_DataLinks.md](../03_Workflows/Specs/FeatureSpec_DataLinks.md)): the data relay and the systems operations office. Still to come: short specifications for the rooms that exist; pictures for the new rooms (S5-05) |
| S5-05 | **Final art, in passes** (choice 2): rooms and tenant tiers; people and the vehicles at entrances; the outside of the tower and the skyline; light by day, evening and night | A tower that looks finished at every zoom and every hour. Homes and offices look their tier, as the owner asked for homes on 25 December 2026 | The owner signs off each pass from the game, not from a preview picture; no room draws as a plain box. **Rooms, first pass, 28 December 2026:** one drawn interior each for the restaurant, club, gym, theatre, market hall, outfitter and bookshop (`CelRooms.Venues.cs`, `CelRooms.MoreShops.cs`), which were plain boxes. Preview, rendered from the game's own shapes outside Unity by `Tools/RoomPreview`: `LookTests/m5-art/NewRoomsPreview.png`. Not seen in the game, so not signed off. **Second part, same day:** the data relay (two looks, always lit) and the systems operations office (two looks, like the other sector offices) in `CelRooms.DataLinks.cs`; preview `LookTests/m5-art/DataLinksRoomsPreview.png`. Every room on the roster now has a drawn look. Still to do: second looks for the seven venues and shops; the other passes |
| S5-06 | **Screens in final form** | One style across every window; a settings screen; keys that can be changed; text and windows that scale; overlay colours that work for colour-blind players | Every window is reachable and readable at the smallest and largest scale; overlays pass a colour-blind check |
| S5-07 | **Sound and music** (choice 3) | Clicks and placement sounds, the hum of the tower that changes with what is on screen, alerts that can be told apart with eyes closed, music | No action or alert is silent; volume sliders for each kind; the owner has listened to all of it |
| S5-08 | **The guided first tower, and help in place** (choice 7); the remaining scenarios | A first tower that walks a new player from an empty plot to a working elevator, a first shop and first research, then lets go. A "what is this" on every window | A new player finishes the guided tower with no outside help; it can be skipped; it never blocks the first ten days for a player who skips it |
| S5-09 | **Translations** (choice 6) | The game in its launch languages | Every language fits its windows; no key shows on screen |
| S5-10 | **Balance pass over the whole roster, and close** | Numbers that hold across every room; a reference save | Roadmap M5 exit criteria; no point where income outruns costs without player action; earlier reference saves load |

## Finance, investments and the owner's wealth (S5-01)

Copied on 26 December 2026 from section 15 of the specification, which is the source if the two differ. Each step is one pull request, playable on its own, with the opening measured again. Each takes the next free save format and Formulas.md section when it is built, one at a time.

| Step | What | Saved state |
|---|---|---|
| F0 | Measure: tenant profit by sector, surplus and net worth on the finished tower of milestone 4. Tests only | none |
| F1 | Holdings core: catalogue table, outside dealer, buy and sell, prices, carrying, storage, standing, net worth, capital lines in the budget | yes |
| F2 | The residence and the gallery, with luxury goods and art, plain art first; sale room window | no |
| F3 | The vault and precious resources; security cover; wealth as collateral in solvency | yes |
| F4 | Finance as a sector: the three rooms as tenants, research nodes, focus | no |
| F5 | The bank's doors: credit line and working capital | yes |
| F6 | The brokerage's doors: spreads, lots, Seawall bonds | yes |
| F7 | Sector funds at outside terms, dividends, duty, Investments window | yes |
| F8 | The investment house's door: managed sectors, the 40 percent cap, write-downs | no |
| F9 | Commissions from the tower's sectors | yes |
| F10 | The data hall: racks, compute sales, ageing, power, research gain | yes |
| F11 | Training runs; standing and dividends as scenario goals; receivership order; roof crown | yes |
| F12 | Balance runs, the foresight-trader test, a reference save, tuning | none |

**The smallest useful version is F0 to F2:** the owner can buy art and luxury goods from an outside dealer, see them in a residence and a gallery, pay to keep them and sell them. F3 is the next natural stop. F4 to F8 (the finance sector and the funds) are a second block that can wait, so the rest of milestone 5 need not sit behind all thirteen steps: once F3 is in, text keys, the roster and the art can begin while F4 onward goes on beside them.

**The order assumes the owner agrees to build the money sink before the finance sector and the funds.** That is a choice in the specification (its section 14). If he would rather have finance first, F4 to F8 move ahead of F1 to F3 and nothing else changes.

**Rooms.** The system adds seven to the roster: bank branch, brokerage, investment house, charter holder's residence, gallery, vault and data hall. Their art runs beside F2 to F10.

**Why this order.** New systems first (S5-01, S5-02), because final art, sound and a tutorial made for a system that then changes are made twice. Text keys third, so that every room, window and tutorial line written afterwards goes straight into the table, and the one large sweep through the code happens once. The roster before the art, so the art is made for the full list. Screens before sound, because sounds hang on buttons and windows. The guided tower near the end, because it teaches the game as it finally is. Translations last, when the words have stopped changing.

**What can run side by side.** S5-01 (new economy code) and S5-03 (a sweep through every screen) touch different files and can overlap. Art passes can overlap with anything that does not change the same room. Steps that change the save format or add a section to Formulas.md go one at a time, with numbers handed out before work starts: milestone 3 lost time to two pull requests taking the same number.

## Loose ends carried in (S5-02)

From Sprint3.md and Sprint4.md, and, since the owner's approval of 26 December 2026 named them, from milestones 1 and 2 (the last rows). Items marked as being fixed inside milestone 4 are milestone 5 work wherever they were still open on that day.

| Item | From | Note |
|---|---|---|
| A list of several saves, with names and dates | ADR009 | Today "Load Game" means the one quick save. Autosave and recovery from a damaged save stay in milestone 6, as the roadmap has them **Built 26 December 2026** (pull request 129, ADR009). |
| Playing on after a scenario is lost | S4-08 | **Built 26 December 2026** (pull request 129, Formulas 81). |
| A scenario that starts from an empty plot | S4-08 | Also the natural base for the guided first tower (S5-08) **Built 26 December 2026**: "First charter" (pull request 129, Formulas 81). |
| A limit on skybridges, and the rule that a bridge needs an outside edge | S4-06d | Money does not need the limit; the picture might **Built 26 December 2026**: four to a tower, at an end of its floor (pull request 129, Formulas 80). |
| Jobs given by nearness, and trips that follow who fills which job | S3-01, S3-02, S4-06b | Residents do not yet walk to the offices they work in. This changes traffic, so it wants the owner's playtest of clusters first |
| A business that loses money leaves its room | S3-02 | Needs the grace and warning rules every other move-out has **Built 26 December 2026** (pull request 135, Formulas 82). |
| Visitors rising and falling with the outside cycle | S3-04 | **Was already built** (Formulas 32); a test now shows it. |
| Noise by time of day, and whether noise alone can empty a room | S3-09 | The owner said on 25 December 2026 he would review noise and move-outs later **Noise by time of day built 26 December 2026** (Formulas 85). Whether noise alone can empty a room: the owner chose "Yes, in the worst cases" on that day; built as Formulas 86. |
| Incidents: fire, medical calls, security | OD-20 | Choice 5 below **Built 26 December 2026** as small incidents (pull request 135, Formulas 83). |
| More goods: parts made in the tower, vehicles used in it, a maker with two inputs | S3-07 | Two-step chains at most (GamePillars) **Built 26 December 2026** (pull request 135, Formulas 84). |
| Tuning carried from milestone 3 | Sprint3.md | Folded into S5-10 |
| Research after the tree ends; sector focus, the university and rent control | Sprint4.md items 2 and 4 | First fix made in milestone 4 on 26 December 2026 (Formulas 67, see Sprint4.md); the numbers want the owner's playtest |
| Cluster bonuses that reward unplanned towers too | Sprint4.md item 5 | Waits on the owner's playtest of clusters |
| Late-game money | Sprint4.md item 3 | Answered by S5-01 |
| Choices built on the coordinator's picks and never ruled | Sprint4.md item 6 | The policies list, sector focus as a soft commitment, the docking port's depth, the four scenarios, resident preferences, the setting's premise, the forecast. They stand until the owner says otherwise; the guided tower and final text should not be written around one he means to change |
| The playtest with at least five people from outside the project, its write-up, and the one-page handout | Milestone 1 exit criteria (Roadmap M1; ActiveSprint.md, "Not in this sprint") | Never run. It needs people the owner finds; milestone 7 is public testing, and the guided first tower (S5-08) takes the handout's place if he prefers |
| Pacing around day 6 ("a little slow") | Milestone 2, carried forward at its close | Measured on days 3, 6 and 10 at every step since; wants his word after playing milestone 4's opening |
| Windows 10 as well as 11, and Intel Macs as well as Apple Silicon | OD-02, open since milestone 1 | A choice for the owner, needed by milestone 6 |
| A trademark clearance for Brackwater, the Seawall Commission and ripples | S4-09 | Needs a lawyer; milestone 7 has the legal review. Listed so translations do not start on names that might change |

## Choices only the owner can make

Each has a recommendation. Choices 1 to 4 shape the whole milestone; the rest can wait until their step.

**26 December 2026.** The owner approved the milestone: "milestone 5 is approved. Proceed with development and the closeout items from milestones, 1,2,3,4." He did not answer the choices one by one. Work goes on with the recommended option of each, as the coordinator's reading of those words, which he did not spell out. Each is marked below; none is recorded as his ruling, and his answer on any of them replaces the mark.

1. **Where the finance, investment and wealth system goes.** (A) First in milestone 5, before any final art (recommended: it is a new system, it fixes the late-game money gap, and the art for the owner's space can then be made once). (B) Its own milestone between 4 and 5. (C) After the look and sound, as the last content before public testing. **Taken as (A) on 26 December 2026, on the coordinator's reading of the owner's approval; not named by him.**
2. **Who makes the final art (OD-24).** Everything today is drawn by code in the cel style. (A) Keep that and raise it to release quality, room by room, with the owner signing off each pass in the game (recommended: it is the look he has been approving, it costs nothing, and it stays in step with the data). (B) Hire or commission an artist for painted or modelled art. (C) A, with a commissioned artist for a few showpieces: the title screen, the owner's space, the skyline. **Taken as (A) on 26 December 2026, on the coordinator's reading of the owner's approval; not named by him.**
3. **Who makes sound and music (OD-24).** (A) Interface sounds, alerts and the tower's hum made in code or from licensed sound libraries now; music licensed or commissioned later, chosen by the owner by ear (recommended). (B) Commission a composer and sound designer for all of it. (C) Ship 1.0 testing with sounds and no music. A caution that applies to all three: sound cannot be judged from the cloud. Every sound needs the owner's ears before it counts as done. **Taken as (A) on 26 December 2026, on the coordinator's reading of the owner's approval; not named by him.**
4. **How big the 1.0 roster is.** Today there are 39 rooms. The finance system adds seven (S5-01). (A) About ten more beyond those seven, in three groups: evenings out (a restaurant, a bar or club, a gym, a cinema or theatre), shops (two or three more kinds), and common services (fabricator bay, data relay, a systems operations office), for about 56 in all (recommended). (B) Only the seven and what the open loose ends need. (C) About twenty-five more, with hotels, a convention floor and landmark rooms. The owner's own list is wanted here, as it was for the starting rooms. The roster must stay the game's own and not copy another tower game's list (GamePillars). **Taken as (A) on 26 December 2026, on the coordinator's reading of the owner's approval; not named by him.**
5. **Incidents (OD-20).** Breakdowns are built; fire, medical calls and security incidents are not. (A) Add them as small events that good coverage handles cheaply, which gives the clinic and security post a visible job, with an emergency room in the roster (recommended). (B) Leave them out of 1.0. Large set-piece disasters are out of scope either way. **Taken as (A) on 26 December 2026, on the coordinator's reading of the owner's approval; not named by him.**
6. **Languages at launch.** (A) Move all text to keys now, translate near the end of milestone 5 or in milestone 7 when the words have stopped changing, into English plus five: German, French, Spanish, Simplified Chinese and Japanese (recommended as a starting list; it is a guess to check against Steam's own language figures before any translation is paid for). (B) English only at 1.0, keys in place for later. (C) A longer list. Who translates is also the owner's call: a translation made by AI needs a native reader's check before release. **Taken as (A) on 26 December 2026, on the coordinator's reading of the owner's approval; not named by him.**
7. **How the game teaches.** (A) A guided first tower: an empty-plot scenario with steps, which can be skipped, plus a "what is this" on every window (recommended). (B) Tips that appear in the sandbox the first time each thing comes up, with no separate guided tower. (C) Both. **Taken as (A) on 26 December 2026, on the coordinator's reading of the owner's approval; not named by him.**
8. **Construction depth (OD-23).** Rooms open the moment they are paid for. (A) Leave it so for 1.0 (recommended: the opening is already "a little slow" by the owner's notes, and build time slows it more). (B) Rooms take some hours to build and show as a building site. (C) B, and building uses materials carried by freight. **Taken as (A) on 26 December 2026, on the coordinator's reading of the owner's approval; not named by him.**
9. **Does milestone 5 wait for milestone 4 to close.** (A) S5-01's design and this plan go on now; building starts when the owner closes milestone 4 or says to start (recommended). (B) Start S5-03 (text to keys) at once, since it changes nothing the player sees. (C) Nothing until milestone 4 is closed. **Taken as (A) on 26 December 2026, on the coordinator's reading of the owner's approval; not named by him.**

## What is deliberately not in this proposal

Performance at scale, autosave and recovery from a damaged save, crash reports, Steam features and achievements, and the build pipeline are milestone 6. A playtest with strangers, the store page and the legal review are milestone 7. More than one tower, a city map, a space layer that can be flown, named citizens, mod tools and a story campaign are out of scope for 1.0 (GamePillars). Moving prices beyond the outside cycle and chains deeper than two steps stay unplaced, unless the finance specification brings prices in.

## Risks

- **The finance system is a new system in a milestone meant for finish.** It is thirteen steps. If all of them go ahead of the rest, the look and sound wait a long time; the plan lets the rest begin after F3.
- **Art and sound made in the cloud have not been seen or heard.** Most of milestone 4's screens and pictures are still unseen. Milestone 5 is almost all things that must be looked at or listened to, so it moves at the speed the owner can review, not the speed they can be written. Each pass should be small enough to check in one sitting.
- **The roster can grow without end.** Every room added is a specification, a picture, sounds, text in every language and a line in the balance pass. Choice 4 sets the size once.
- **Text keys touch every screen.** While S5-03 is open, any other change to a window collides with it. It should be one short, sharp step with nothing else changing the screens.
- **Unruled picks.** The tutorial, final text and translations will bake in choices the owner has not made (Sprint4.md item 6). The cheap time to change them is before S5-08.
- **The opening.** New rooms and a guided tower can both slow the first ten days, the owner's standing complaint. Every step measures days 3, 6 and 10 of a new tower, as milestones 3 and 4 did.
