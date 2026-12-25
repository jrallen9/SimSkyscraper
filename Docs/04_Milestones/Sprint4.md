# Sprint 4 (Milestone 4, Progression and Setting)

Status (25 December 2026): **started.** The owner closed milestone 3 and ruled on choices 1 to 4 and 12 below the same day; the rulings are marked on each. S4-01 (solvency) is built, Formulas.md section 52. S4-02 (research points and the tech tree) is built, Formulas.md section 53; its tree holds only the two things that were already held back, because nothing may be taken from a new tower until choice 5 is made. S4-03 (starting rooms and rooms earned through research) is built, Formulas.md section 54, on the ruling on choice 5. Choices 6 to 11 are still open. Scope and exit criteria come from [Roadmap.md](Roadmap.md) section M4; the open choices are in [OpenDecisions.md](../00_Context/OpenDecisions.md).

## What milestone 4 is for

Milestones 1 to 3 built a tower that works: people, rent, demand, businesses, goods, utilities. A game started today has every room from the first minute, no goal, no end and no way to fail. Milestone 4 gives it a beginning, a middle and reasons to keep going: things to unlock, commitments that cost money, a way to get into trouble and out of it, and the setting's own pieces.

It also has to answer the owner's play notes that are still open: the opening is "a little slow by day 6", and the choice between leaning on the outside economy and building the tower's own should be a strategy the player commits to.

## What exists already that milestone 4 builds on

| Piece | Where it stands |
|---|---|
| Unlocks | `TowerState.Unlocked` and the `Unlock` command exist; destination control and the express elevator are held behind them (Formulas 25). Nothing grants an unlock in play. |
| Debt | A negative balance pays interest (`DebtInterestPerDay`). The solvency states of Formulas 13 (warning, receivership, recovery) are specified and not built. |
| Levies and fees | Four levy sliders and two fee switches (maintenance, security) are in the "Management Levies & Fees" window. They are the first policies in all but name. |
| Outside economy | The cycle, its forecast and the turn alert are built. Sector focus has no lock-in: a player can build any sector at any time. |
| Sectors and goods | Eight sectors, four worker types (proposed in PR 86), five kinds of goods, a shared kitchen (proposed in PR 88). |
| Entrances | The lobby and the loading dock. No garage (the parking work is in another thread), no transit station, no docking port. (Since built: the garage, Formulas 49, and the transit station, Formulas 57.) |
| Laboratory | A sector office that sells laboratory work. It produces no research. |

## Order, each step one pull request

| ID | Step | What the player gets | Exit check |
|---|---|---|---|
| S4-01 | **Built.** Solvency: warning, receivership and recovery (Formulas 52) | Running out of money is a state with a way back, not a number below zero: a warning, then a forced loan with spending limits and a recovery target | Insolvency follows the grace and hysteresis rules; a scripted tower in receivership recovers; one that does not ends as OD-11 decides |
| S4-02 | **Built.** Research points and the tech tree (Formulas 53) | Laboratories (or a research room) earn points; points buy unlocks in a tree; the first rooms need none | A sandbox run can reach the end of the tree; the opening is no slower than today |
| S4-03 | **Built.** Unlock conditions and the first gated rooms (Formulas 54) | Some nodes also need a tower condition (a number of residents, a working sector, a freight route). The roster is split into what a new tower has and what it earns | Every gated room states its condition in the build menu; no room is gated by a hidden rule |
| S4-04 | **Built (first four).** Policies (Formulas 55) | Budget-for-modifier trades beside the levies and fees: for example free transit, recycling, an industry subsidy, a training grant that raises homes' skilled shares | Every policy has a measurable downside in a test |
| S4-05 | **Built (soft form).** Sector focus as a commitment (Formulas 56) | Choosing a sector to lead with gives it a bonus and costs something to change, so "outside or inside" is a strategy | A tower focused on one chain beats an unfocused one at that chain and loses elsewhere, in scripted runs |
| S4-06 | **Built: transit station (Formulas 57) and docking port (Formulas 62).** Special entrances: transit station, then docking port | Scheduled batch arrivals, fees, high fixed upkeep, and a second entrance at the far end from the lobby | The docking port changes traffic in the upper tower; unlocking it too early gives a visible, recoverable cash problem |
| S4-06b | **Built (Formulas 58 and 59).** Homes for each worker type and what each type wants near home, together in one phase (the owner's words of 25 December 2026) | Crew quarters, technician's studio, professional suite and research residence beside the mixed apartment. Each type has its own wants (quiet, height, a way out, low rent, work nearby, clinic, garden, shops, lounge) and its own reach, so homes clustered with the workplaces that need them house more of that type | A cluster houses more of its type than the same homes far away; a sector short of its workers earns more with its homes beside it; existing towers keep their rooms and income |
| S4-06c | **Built (Formulas 64).** Ways into the middle of the tower: elevated rail station (floors 5 to 30) and air taxi deck (floor 20 up). Skybridges follow in their own pull request | A second lobby part way up, behind research: trains of workers at a low fare, or a few professionals and researchers at a high one | Rooms beside one have shorter trips than without it; built too early it is a visible, recoverable cash problem |
| S4-06d | **Built (Formulas 65).** Skybridge to a neighbouring tower (floors 15 to 60) | A free door part way up that brings a neighbour's shoppers and workers to that floor, and gives residents jobs across it | A lobby and a bridge draw 1.75 times the visitors of a lobby; built too early it is a visible, recoverable cash problem |
| S4-07 | **Built: trade school and university (Formulas 63); the depot is left out, since the transit station covers it.** High fixed-upkeep civic and education rooms | A school, a university, a transit depot: expensive whatever their use, with payoffs through tiers, skills and research | The debt-trap test of the roadmap passes |
| S4-08 | **Built (Formulas 66, save format 32).** Scenario framework and first scenarios; sandbox start options | A scenario is a row of data: a start, up to three goals, a last day, and whether a failed receivership loses it. Four first scenarios, which are the build's picks and not the owner's ruling: Out of the red (debt recovery), Research campus, Trades quarter (clusters), Sky link (elevated rail). A sandbox chooses its starting money, research or every room open, and how hard the outside economy swings | Met: each scenario is won by a scripted player and lost by one who does nothing, on two seeds (`ScenarioTests`). Not played by a person |
| S4-09 | **Built.** Setting brief, applied to names and text ([SettingBrief.md](../00_Context/SettingBrief.md)) | The owner chose the names on 25 December 2026: the city is Brackwater, the charter comes from the Seawall Commission, the currency is ripples (after tally and eddies the same day), and companies are a founder's name and a trade | Met as far as a web search goes: none of the names came up as a game, book or company. A trademark clearance is still needed before release |
| S4-10 | Close milestone 4 | Balance runs and a fixture save | No point where income outruns costs without player action; earlier fixture saves load |

**Added on the owner's request, 25 December 2026:** a title screen (New Tower, Challenge Mode, Load Game, Exit Game) and a menu on the red cross for leaving a game (Exit to Menu, Save and Main Menu, Save and Exit Game). Built over S4-08's New game window; see ADR009. Written without Unity and not yet seen on screen.

Why this order: solvency first, because every later step adds a way to spend more than the tower earns, and today nothing happens when it does. Research and unlocks next, because they change what a new game looks like and everything after them is content behind an unlock. Policies and sector focus use systems that exist. Entrances and civic rooms are the largest new content and want unlocks to sit behind. Scenarios come last because they are built out of everything else. The setting brief can be written at any time and is listed late only because it blocks nothing.

## Housing and residents (S4-06b)

Added on 25 December 2026 from the owner's question about where researchers, professionals and tradespeople live. His words set the goal: home types and the services residents want go in together, and a tower should be buildable as clusters of housing and workplaces matched to the resident type. Which type wants what, and how far each will go, are the coordinator's suggestions and wait for his reaction; they are rows in `Balance.csv`. A second part (Formulas.md 59) makes a cluster pay: a rent premium for homes near matching work, more revenue and research for workplaces whose staff live nearby, and longer patience for some homes, all as bonuses so nothing empties. Still to decide with him: the sizes, and whether any type should be less patient than today.

## Ways into the middle of the tower (S4-06c)

Added on 25 December 2026 from the owner's question: "can train stations be above ground? up to what floor? How can we use future tech to allow connections mid tower". He said yes to the coordinator's layers: elevated rail on about floors 5 to 30, air taxi decks from floor 20, skybridges on about floors 15 to 60 later, and the docking port near the top. The first two are built (Formulas.md 64), and the skybridge after them (Formulas.md 65). The floor bands, costs, fares and the mix of people an air taxi carries are first guesses and wait for his reaction; they are cells in `Rooms.csv`.

## Choices only the owner can make

Each has a recommendation. None is needed before S4-01 except the first.

1. **Is milestone 3 closed?** What is left is listed in Sprint3.md: incidents as service demand (OD-20), noise by time of day and whether noise alone can empty a room, visitors following the cycle, a business that loses money leaving its room, and tuning. Recommended: close it and carry those into milestone 4 as tuning, as milestone 2 was closed. **Ruled 25 December 2026: closed.** "Close milestone 3 and carry forward tuning. Proceed into milestone 4".
2. **How a game is structured (OD-11).** (A) A research-driven sandbox with separate scenarios (recommended). (B) A ladder of tiers gated on population. (C) A pure sandbox with everything unlocked. **Ruled 25 December 2026: (A).** A sandbox where research unlocks things, plus separate scenarios with goals.
3. **What ends a game.** (A) Nothing in the sandbox; receivership that is not recovered ends a scenario only (recommended). (B) Failing receivership ends a sandbox game too. (C) No fail state anywhere. **Ruled 25 December 2026: (A).** A game is lost only in scenarios; the sandbox gets a forced loan and a way back.
4. **Where research comes from.** (A) The laboratory sector earns research points as well as revenue, so a research tower needs tier 3 homes and researchers (recommended; it uses worker types). (B) A separate research room the tower owns, with upkeep and no tenant. (C) Points simply accrue with time and population. **Ruled 25 December 2026: (A).** Research comes from the laboratories.
5. **What a new tower starts with.** A proposed split: lobby, stairs, elevator, plain office, apartment, food counter, provisions shop and the first three sectors from the start; everything else earned. The owner's own list is wanted here, because it sets the first hour. **Ruled 25 December 2026:** from the start, lobby, stairs, elevator, offices, apartments, food counter, provisions shop, the construction, civil engineering and software offices, the laboratory, and the basics that keep a tower running such as the loading dock, maintenance bay, and power and water plants; everything else is earned through research. The full placement is in Formulas.md section 54.
6. **Whether sector focus locks in, and how hard.** (A) A soft commitment: a bonus that grows with time in a focus and is lost on changing (recommended). (B) A hard choice at the start of a game. (C) No lock-in. **Not ruled.** Built as (A) on the coordinator's pick of 25 December 2026 so work could go on (Formulas.md 56). The owner's answer replaces this.
7. **How much of the forecast the player sees.** Today the seven-day forecast is free. (A) Keep it free (recommended for now). (B) Make a better forecast something to unlock or pay for.
8. **Depth of the docking port (OD-10).** (A) An entrance and trade interface at the top of the tower (recommended). (B) A plus off-map contracts. (C) A second play space. **Not ruled.** Built as (A) on the coordinator's pick of 25 December 2026 so work could go on (Formulas.md 62). The owner's answer replaces this.
9. **The setting (OD-19).** (A) Earth, a coastal megacity, shuttles to orbit from the upper levels (recommended). (B) Off-world, with life support as a core system. (C) An orbital habitat. The names themselves are also the owner's. **Names ruled 25 December 2026: Brackwater, the Seawall Commission, tally, founder-and-trade company names** ([SettingBrief.md](../00_Context/SettingBrief.md)). The brief is written on (A); (A) itself has not been ruled separately.
10. **Incidents (OD-20).** Breakdowns are built. Fire, medical emergencies and security incidents are not. Whether they belong in milestone 4, later, or not at all.
11. **Which policies.** A first list to react to: free transit, recycling, an industry subsidy by sector, a training grant, rent control, a visitor promotion. **Not ruled.** Built on the coordinator's pick of 25 December 2026 so work could go on: free transit, recycling, a training grant and rent control (Formulas.md 55). The owner's answer replaces this.
12. **Pacing.** Whether unlocks are allowed to slow the first ten days at all, or whether they must only add to what a new tower can already do. Recommended: they only add. **Ruled 25 December 2026:** unlocks only add things in the first ten days; they must not slow the opening.

## What is deliberately not in this proposal

The full room roster, production art, audio, the tutorial and localization are milestone 5. Performance work is milestone 6. Moving prices beyond the outside cycle, multi-step recipes and the spec's other common services (fabrication, data links, brokerage) are not placed in any milestone yet.

## Risks

- **Unlocks can make the opening slower**, which is the owner's standing complaint. Every step measures days 3, 6 and 10 of a new tower, as milestone 3 did.
- **Save format.** Solvency, research and policies all add saved state. Other threads are changing the format in parallel; steps should merge one at a time.
- **Screens written in the cloud have not been seen in the game.** Milestone 4 adds at least three new windows (tech tree, policies, scenario goals). They need the owner's look early.
