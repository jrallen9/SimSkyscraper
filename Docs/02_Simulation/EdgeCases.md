# Edge cases: buffers, limits and what happens at the extremes

What the simulation does when things go wrong or run out, as built on 22 December 2026. The numbers are the shipped constants (`Assets/Data/Csv/Balance.csv`); the formulas are in [Formulas.md](Formulas.md). The rule behind all of it (CLAUDE.md, "What NOT to Do"): no instant death spirals, no cliff edges, nothing hidden. Where the game does not yet meet that rule, this file says so under "Gaps".

## A tenant who is unhappy

- Nothing happens at once. A room whose satisfaction is under `MoveOutThreshold` (0.45) gains grievance each day, faster the further under it is: `(0.45 - satisfaction) / 0.45` per day. Above `RecoverThreshold` (0.6) grievance drains by 0.5 a day. Between the two it holds. The gap between the thresholds is the hysteresis: a room hovering at the edge does not flip.
- At 30 percent of the grace (`WarningShare` times `MoveOutGraceDays` = 1.5 of 5) the room shows a warning and names its worst factor.
- At the full grace (5) the tenant begins to move out. At the worst possible satisfaction that takes five days; a mildly unhappy tenant takes much longer.
- Rent is paid until the room is vacant.
- A vacated room is slow to let again for `RelistDays` (5): move-ins come at 30 percent of the usual rate, so the same room does not fill and empty in a loop.
- Satisfaction itself moves gradually: it falls with a time constant of 1.5 days and recovers with 3 days.

## A tenant's tier

- Climbing needs desirability above the threshold (0.7 for tier 2, 0.85 for tier 3) and satisfaction above 0.6, for `TierDwellDays` (10) days.
- Falling needs desirability below a lower threshold (0.55 from tier 2, 0.7 from tier 3) for 10 days. The gap between the climb and fall thresholds stops flipping.
- A day that meets neither condition moves the progress one day back toward zero, so a brief spell does not count.
- A new tenant starts at tier 1. A room in the middle of moving out is not stepped.

## People who cannot get where they are going

- **No route at all** (no stairs or elevator connects, or no entrance): the trip is counted as failed for the room (`TripFailed`, reason `NoRoute`). Failed trips pull the trip factor of satisfaction down; nobody teleports.
- **A long queue.** After a cohort's patience (15 ticks for tenants, 40 for outside visitors) a queued group looks once for another route and takes it if it is at least 15 percent cheaper. After 2.5 times the patience it gives up and heads back where it came from; the trip counts as failed for its room (`QueueTimeout`). Outside visitors who turn back are counted on the visitor tally instead. People already on their way home, or moving out, do not give up.
- **A crowded landing.** Over 60 people in one queue marks it as overflowing, which is what the elevator alert shows. The mark clears only when the queue is back to half that, not the moment it dips under 60.
- **The route is cut while people are on it** (a shaft demolished, a floor removed): the group is marked stranded and re-plans at the next route refresh (every 15 ticks). It does not vanish.
- **A full shop or garden.** A room with no free places attracts nobody and is not chosen. If every candidate is full or out of reach the tenant stays in: that is not a failed trip.
- **A dead elevator** keeps no flattering average: if nobody has boarded for 20 ticks while people wait, the wait used for routing becomes the oldest waiter's wait.
- **Stairs.** People take at most three flights by stairs; beyond that they prefer an elevator. In a tower with no elevator they take the stairs anyway, however far, so a stairs-only tower still works.

## Money

- **Not enough money to build:** the command is refused (`InsufficientFunds`) and nothing is spent.
- **Debt.** Daily settlement can take the balance below zero (upkeep, structural upkeep and the charter fee are charged regardless). A negative balance is charged `DebtInterestPerDay` on the amount owed, on its own ledger line. While in debt nothing can be built, because any cost exceeds the balance.
- **A vacant room** still costs 40 percent of its upkeep (`VacantUpkeepShare`); a room with fixed upkeep (lobby, sky lobby, garden, service rooms) costs all of it whether used or not. Building these before the rent can carry them is the intended trap.
- **Rent slider.** Above the fair rent the rent factor of satisfaction falls smoothly, reaching zero at 1.6 times fair (`RentToleranceMax`). It is one factor among several and the move-out grace above still applies, so no price empties the tower in a day.

## Wear

- Every room except an entrance wears a little each day, twice as fast when occupied. With no maintenance bay in reach nothing repairs it.
- Wear raises the room's upkeep in proportion (up to three times at full wear). From 40 percent wear it also lowers the room's quiet score smoothly, up to 0.5 at full wear, which lowers desirability and in time the tier.
- Measured on the small test tower with no maintenance: full wear after about 170 days, the daily gain falling by about 60 percent over that time, the tower still in profit. There is no breakdown event and no abandonment from wear alone.

## Services and gardens

- **Before the first facility exists, a service does not count.** A room is not marked down for lacking security, medical or maintenance cover until the tower has at least one room providing it, and the same for gardens. Otherwise every new tower would start penalised for rooms the player cannot yet afford. This rule is a choice made while building, not in the original specification.
- **Reach** falls off smoothly from 60 percent of a facility's reach to its limit; there is no edge where cover drops from full to none.
- **Capacity.** A facility serving more rooms than its capacity gives each of them proportionally less (`capacity / load`), so one clinic cannot cover a whole tower, and overload degrades cover instead of cutting anyone off.

## Building limits

- A room needs floor under it; a floor above ground needs support below, within the overhang rule.
- Floors above 15 need a sky lobby on floor 15, above 30 one on floor 30, and so on. The refusal names the reason (`NeedsSkyLobby`).
- A standard elevator spans at most 30 floors and holds at most 5 cars.
- Removing a floor that holds something up, or cells in use, is refused (`WouldRemoveSupport`, `CellsInUse`).

## Saves

- A save from a newer version of the game, a damaged file, or a file that is not a save is refused with a sentence the player can read. Loading never throws.
- Format 1 saves (the early deep-floor layout) are refused by name; formats 2 to 8 are upgraded on loading.
- A save is written to a temporary file first and swapped in, so a crash while saving cannot damage the previous save.

## Gaps: where the game does not yet meet its own rule

- **Bankruptcy has no floor and no recovery path.** Debt can grow without limit and nothing ends the game or offers a way out (a loan, a bail-out, a forced sale). OD-11 (progression and win or lose) is not decided.
- **Wear is invisible.** The inspector does not show a room's wear and there is no overlay for it, so a falling tier from wear cannot yet be traced by the player. This breaks the "no black box" rule.
- **Service cover and the demand terms are not on screen either**, for the same reason.
- **No utilities.** Power and water do not exist yet, so the "zero power" case has no behaviour to describe.
- **Elevators do not wear.**
- **A service has no direct effect on satisfaction**, only on desirability.
- **Building a garden and services removes tier 3.** Measured on the small test tower over 180 days with a garden, security post, clinic and maintenance bay on the ground floor: tiers 23/23/0, against 15/25/6 for the same tower without them. Desirability is a weighted mean, and the amenity and service terms only join it once the first facility of that kind exists. On this tower they score 0.27 (amenity) and 0.86 (service), below what the rooms scored without them, so the mean falls (0.75 against 0.77) and no room holds 0.85. A facility should never lower a room that it reaches. Not fixed: the fix is a formula change (for example an additive bonus, or scoring an absent kind as neutral rather than leaving it out) and needs a ruling. The maintenance bay itself works: wear stays at 0 and daily net holds near 1.7M where the bare tower falls to 0.8M by day 180.
