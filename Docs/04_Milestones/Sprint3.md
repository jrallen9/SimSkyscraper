# Sprint 3 (Milestone 3, Goods and Utilities, opened with the economy of businesses)

Status: **closed by the owner on 25 December 2026** ("Close milestone 3 and carry forward tuning. Proceed into milestone 4"). Tuning and the items listed under "Closing milestone 3" as left out carry forward into milestone 4 ([Sprint4.md](Sprint4.md)). Before the close: every step from S3-01 to S3-10 is built except the items listed under "Closing milestone 3"; closing the milestone is the owner's call. Scope and exit criteria are in [Roadmap.md](Roadmap.md) section M3. The design behind S3-01 to S3-05 is [FeatureSpec_OutsideEconomyAndOfficeServices.md](../03_Workflows/Specs/FeatureSpec_OutsideEconomyAndOfficeServices.md). **(OD-nn)** refers to [OpenDecisions.md](../00_Context/OpenDecisions.md).

## Why the economy goes first

The owner's play notes of 24 December 2026: the opening is slow (about day 3 to 10, and "a little slow by day 6" even after the first fix), office demand ran out, shops had little variety, and the tower had no outside economy to lean on or build against. The goods work of milestone 3 needs businesses that buy and sell things, so those businesses, and the money they move, come first. After each economy step, re-run the opening measurement of Formulas.md section 27 and the demand measurement (`DemandMeasurement`) and write the numbers in the step's notes: the owner expects the richer economy, not more tuning of the opening, to fix the pacing.

## Order, each task one pull request

| ID | Task | Status | Exit check |
|---|---|---|---|
| S3-01 | Labour market: outside workers fill tower jobs, residents work outside (Formulas 28) | Built (PR 54) | Office demand stays positive past 24 offices on one lobby |
| S3-02 | Offices as businesses (revenue, wages, supplies, rent, hiring) and a levy per kind of income with sliders (Formulas 29) | Built (this step) | A high services rate lowers margin, hiring and office demand; a high sales rate lowers shop demand |
| S3-03 | First linked sectors: construction, civil engineering, software and systems, with their rooms, worker types, inputs bought inside or outside, a cluster bonus, and the common grown-food kitchen | Built (this step), except worker types and the kitchen, which move to later steps | Removing the software sector raises engineering's cost and then construction's, with no step |
| S3-04 | The outside cycle: phase, a forecast a week ahead, per-sector sensitivity, exposure shown | Built (this step; save format 13). Visitors and shop sales follow the cycle since Formulas 32 (checked 26 December 2026: the visitor pool and a shop's sales both carry `1 + SpendCycleGain × Cycle`) | A tower of supplier sectors and one without behave differently through a slump |
| S3-05 | More sectors in groups of two or three (marketing, laboratory, medical devices, automotive), more shop kinds with leakage and variety in satisfaction, and the goods and subscriptions levy sliders as those earners appear | Shop kinds, leakage and variety built (Formulas 32); more sectors and the two levy sliders still to do | A sector added in CSV alone works; a missing shop kind is a named reason in the demand window |
| S3-06 | Goods: stock buffers, reorder, loading dock, storage, freight elevators, freight batches, and the **service elevator** (moved from M2 by the owner, 24 December 2026) | Part built (Formulas 34, save format 14): shop stock, reorder, loading dock, porters as freight batches. The service elevator is built (Formulas 35). Storage rooms are built (Formulas 36). The freight elevator is built (Formulas 42) | Roadmap M3 exit: a shop with no freight route runs down and recovers |
| S3-07 | One-step production, spoilage, waste and sanitation; sector outputs that are goods become real | Part built (Formulas 37, save format 15): hydroponics bay, goods prices and tower sales, spoilage, waste carted out, goods ledger and invariant. The sanitation room and the waste disposal fee are built (Formulas 42, save format 18). Medical devices are the first kind of goods, made and held by their sector office (Formulas 43, save format 19; the owner's ruling of 25 December 2026). Left out: more kinds (see below) | Goods conservation invariant |
| S3-06a | Tuning pass on S3-01 to S3-07 (asked for by the owner, 24 December 2026) | Built (Formulas 38): early money, gradual demand for homes, cycle bite on cyclical sectors, bay cost | Before and after numbers in Formulas 38 |
| S3-08 | Utilities as capacity pools (OD-15) | Part built (Formulas 39, save format 16): power and water pools, free mains, plant rooms, buffer, progressive shortfall, a grant for older towers. Floor bands and the power and water overlays are built (Formulas 40, save format 17) | A shortfall slows elevators and lowers satisfaction progressively |
| S3-11 | **Breakdowns and repairs** (ruled by the owner, 25 December 2026): worn rooms break, maintenance bays and a repair technicians' business mend them, an outside crew is the fallback | Built (Formulas 46, save format 21). Fires and elevator faults are not built | A tower with no bay or technicians pays outside crews; one with a bay in reach does not |
| S3-12 | **Elevator breakdowns and the out-of-order alert** (owner, 25 December 2026): elevator cars wear and break, a broken car crawls and never stops, mended like rooms; an alert row for anything out of order | Built (Formulas 48, save format 22). Fires are not built | A one-shaft tower with a broken car still moves people |
| S3-09 | **Noise refinement** (moved from M2 by the owner, 24 December 2026): how noise affects satisfaction and move-outs, done after more businesses exist and the faucets and sinks are tuned | Built (Formulas 41, no save change): one loud neighbour counts in full, a higher tier minds more, the inspector names the sources. Noise alone still does not empty a room; that ruling is the owner's | The bad-neighbour test still passes with the refined numbers |
| S3-10 | Close the milestone: benchmark, fixtures, balance runs of an import-everything and a produce-some tower | Built (Formulas 42): the two balance runs as a test, the `M3GoodsTower.sav` reference save, benchmark numbers, the stock overlay, the cycle-turn alert. Closing the milestone is the owner's call | Roadmap M3 exit list |

S3-06 to S3-08 can swap order with S3-03 to S3-05 if the owner wants goods sooner; the sectors need goods only from S3-07.

## Closing milestone 3

How each exit criterion of [Roadmap.md](Roadmap.md) section M3 stands on 25 December 2026.

| Exit criterion | Where it is checked |
|---|---|
| A shop with no freight route runs down, sells proportionally less, and recovers when a route is built; nothing is delivered without a route | `GoodsTests` (stock run-down and recovery), `MilestoneThreeTests.NothingIsFetchedWithoutARoute...` for waste |
| Passenger and freight traffic compete only where they share transport, and the player can separate them | `ServiceElevatorTests`, `MilestoneThreeTests.TheFreightElevatorCarriesGoodsOnly...` |
| A power shortfall slows elevators and lowers satisfaction progressively; no room vacates before the grace period | `UtilityTests` |
| Goods conservation invariant passes in the stress test | `TowerSim.CheckGoodsConservation` inside `StressTests.AssertSane`, on every stress and balance run |
| A tower that imports everything and one that produces some goods are both viable, with different cost profiles | `MilestoneThreeTests.ATowerThatImportsEverything...`; numbers in Formulas 42 |
| M1 and M2 fixture saves load | `SaveFixtureTests`, `InvariantTests.TheMilestoneTwoReferenceSaveStillLoadsAndRuns`; milestone 3 adds `M3GoodsTower.sav` |

**Left out of milestone 3, and why.**

- **More kinds of goods.** Medical devices are built (Formulas 43), by the owner's ruling of 25 December 2026: made by the medical devices office, used by clinics, sold to residents by a pharmacy, and exported. Parts as an input to makers, vehicles, and food from the growing bay are built too (Formulas 44), by the owner's rulings of the same day. Not built: parts made in the tower, vehicles used inside the tower, more than one input per maker. The roadmap already defers multi-step recipes.
- **Incidents as service demand.** Waits on OD-20.
- **Worker types** are built after the close-out list was written (Formulas 50): each sector's jobs need a kind of worker, homes supply them by tier, and jobs done by others earn half. Trips still do not follow who fills which job. The **common grown-food kitchen** (from S3-03) follows as its own step.
- The **common grown-food kitchen** (from S3-03) is built after the close-out list was written (Formulas 51): a tower room that cooks staff meals for businesses within reach from food on its shelf. **Worker types** are built separately (Formulas 50).
- **Noise by time of day, and whether noise alone can empty a room.** The owner will review noise and move-outs later (25 December 2026).
- **Visitors following the cycle** beyond shop sales, and a business that loses money leaving its room: listed in the gaps below, both change how hard a slump bites and want a playtest of the cycle first.
- **Tuning.** Every number from Formulas 39 to 42 is a starting value. A first goods tuning pass (Formulas 47) makes a growing bay and a sanitation room pay back in 11 to 19 days at ten shops; numbers from Formulas 39 to 44 are otherwise starting values.
- **Seen on screen.** The HUD parts of milestone 3 written in the cloud (overlays, inspector lines, alerts, budget rows) are compiled by Unity CI and have not been looked at in the game. Art for the plant rooms, the sanitation room and the freight elevator is with the art thread.

## Known gaps in what is built

- Trips do not follow the labour fill: residents do not yet walk to offices inside the tower, and the number of outside workers does not change how many people arrive (S3-01).
- Headcount moves jobs, revenue and wages, not the people who walk to an office (S3-02).
- Jobless residents spend less but are not unhappier (S3-01).
- A business that loses money keeps its room; there is no move-out for losses yet (S3-02).
- Every number in Formulas 28 and 29 is untuned: the outside pools (1,500 workers and 600 jobs a lobby), the business revenue per staff, and the levy defaults.
- Home demand sits at its maximum until about 330 apartments, because open outside jobs outnumber jobless residents (S3-01). Watch it in play.
