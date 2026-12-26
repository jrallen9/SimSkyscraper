# Feature Spec: Finance, Investments and the Owner's Wealth

- **Kind:** Simulation system, with rooms, UI and art states
- **Milestone:** M5 (proposed; the milestone 5 plan takes its steps from section 15)
- **Status:** Approved with milestone 5 on 26 December 2026; the four choices of section 14 stand on their recommendations. Step F0 (measurement) is done; nothing else is built.
- **Depends on open decisions:** OD-12 (ruled B: tenants keep their profit, the tower earns rent and a levy). The four choices in section 14.
- **Depends on features:** tenant businesses and the levy (Formulas 29), linked sectors (30), the outside cycle (31), worker types (50), solvency (52), research (53, 54), sector focus (56), homes and clusters (58, 59), utilities (39, 40), service coverage (21), scenarios (66), the skyline (ADR008).
- **Source:** the owner's three ideas of 26 December 2026: (1) a banking, brokerage and private equity sector; (2) tower revenue that grows with the success of its sectors, "like a profit sharing from investments from the tower cash flow"; (3) a long-term use for money in which the owner buys luxury goods, art, precious resources and investment-grade assets or grows a compute and AI data center, to "show off greater opulence", selling for a gain or hoarding so that the art of "their personal space / room / vault / data center" changes.

## 1. Player-facing summary

Three things arrive as one system, and each is the reason for the next.

1. **Finance moves into the tower.** Bank branches, brokerages and investment houses are tenants like any other sector: they pay the best rent in the tower, employ professionals, and swing hardest with the outside cycle. Each also opens a door for the owner: the bank lends by choice and steadies tenants in a slump, the brokerage gives fair prices on what the owner buys and sells, the investment house lets the owner back the tower's own sectors.
2. **The owner invests in the tower's sectors.** Out of the tower's cash the owner buys a share of a sector's businesses (a sector fund) and is paid that share of their profit as a dividend. When a sector does well the tower earns more; when it slumps the dividend falls first.
3. **The owner's wealth is somewhere to put the money.** A residence, galleries, a vault and data halls are rooms in the tower that hold what the owner buys: art and luxury goods (bought at auction outside, or commissioned from the tower's own businesses), precious resources and bonds, and racks of compute. Everything held is drawn in the room, so a full gallery looks full. Holdings can be sold, but they cost money every day to insure, guard and keep current, so opulence is a standing commitment and not a free store.

## 2. Pillar check

- **Pillar 2, a closed, honest economy.** This is the missing late sink. Milestone 4's balance runs (Sprint4.md, "Closing milestone 4") found that a finished tower of 180 rooms nets 7 to 8 million ripples a day with nothing to spend it on. Every new income line here has a named cost that grows with it (section 5).
- **Pillar 3, every number has a reason.** A dividend, a price and a carrying cost each have a breakdown in a window or an inspector.
- **Pillar 4, friction before failure.** A slump lowers dividends in proportion; a sector that leaves the tower writes a fund down over days, not at once; wealth buys time in a debt warning.
- **Pillar 5, height is the difficulty curve.** The residence wants a high floor, the vault a low one with guards, and a data hall draws as much power as seventeen ordinary rooms. Each is a layout problem as well as a purchase.
- **The core loop the owner named on 24 December** (use the outside economy or build the inside one): an outside dealer, lender and fund manager are always there at worse terms; the rooms in the tower give better terms and take floor space and staff.

## 3. How investing sits beside "tenants keep their profit"

The ruling of 24 December 2026 stands and nothing here changes it. As **landlord** the tower takes rent, the levy and fees, and a tenant's profit is the tenant's. As **investor** the owner buys part of the businesses at a price, with the tower's cash, and is paid a dividend on the part bought. Nothing is taken; a share is purchased and can be sold.

The two hats pull against each other, which is the interesting part:

- A higher levy or rent slider is income for the landlord and lowers the profit the investor is paid on, and the price the fund would sell for. With 30 percent of a sector held, raising its levy by one point of revenue returns about 0.8 of a point, not 1.
- Rent is steady; profit is what the cycle moves. An office's margin ran between 8 and 18 percent over one cycle (Formulas 31), so a dividend swings by more than a third either way while rent does not move. Investing is a way to take on the cycle on purpose.
- A tenant that leaves takes the owner's share with it (section 5.2), so an investor has one more reason to care about satisfaction.

## 4. Behaviour

### 4.1 The finance sector (idea 1)

A ninth sector, `SectorKind.Finance`, with three rooms. All employ `WorkerType.Professional`, so they want professional suites and a lounge nearby and gain from a cluster (Formulas 58, 59). All buy their input from Software, in the tower or outside (Formulas 30). All pay the services levy. Finance can be the tower's sector focus (Formulas 56).

| Room | As a tenant | What it opens for the owner | Without one in the tower |
|---|---|---|---|
| **Bank branch** | Steady, mildly cyclical | A credit line taken and repaid by choice, cheaper than debt. Businesses within reach of a branch let staff go half as fast in a slump (working capital) | Debt and the forced loan only, as today |
| **Brokerage** | High revenue, the most cyclical room in the tower | Narrow spreads on everything the owner buys and sells, more lots offered each day, and Seawall bonds | An outside dealer: wide spreads, few lots, no bonds |
| **Investment house** | The highest revenue per job, wants tier 2 or better | Sector funds up to 30 percent of a sector (each house manages three sectors) | Funds up to 10 percent, at a wider spread |

Finance is the first sector whose main gift is not what it sells to other tenants but what it lets the owner do.

### 4.2 Sector funds (idea 2)

One fund per sector that has businesses in the tower, plus one for plain offices. Shops are left out until shops have a margin model. The Investments window lists each fund with its businesses, yesterday's profit, the fund's price, the share held, yesterday's dividend and the levy the same businesses paid.

- The owner sets the share to hold. It moves toward that by at most 2 points a day, so a position is built over weeks and cannot be flipped on a forecast.
- The price is 60 days of the sector's profit, smoothed over one long cycle so that booms and slumps mostly cancel in it.
- The dividend is the share held times yesterday's profit, when there was profit. The Seawall Commission takes a quarter as dividend duty. A loss pays nothing and costs nothing more: the owner's risk is the price paid.
- What is held is a number of **backed jobs**, shown as a percentage. If the player builds more offices in the sector the same backed jobs are a smaller share, so new businesses are not owned for free. If businesses leave or are demolished and the backed jobs pass the cap, the excess is written off over a week, and is kept if the rooms are let again in time.

### 4.3 The owner's wealth (idea 3)

Four kinds of room, built like any room, each a fixed upkeep whatever it holds.

| Room | Holds | Wants |
|---|---|---|
| **Charter holder's residence** (one per tower) | Luxury goods; a few pieces of art | A high floor, quiet, household staff |
| **Gallery** | Art | Any floor; visitors may come if the owner opens it |
| **Vault** | Precious resources (bullion, orbital platinum, rare earths, helium-3) and bonds | Below ground, inside a security post's reach |
| **Data hall** | Racks of compute | A great deal of power and water; technical staff |

**Buying.** Art and luxury goods are single named pieces. A few lots come up each day in the sale room (a window): three from the outside dealer, three more with a brokerage in the tower. Precious resources are bought by the unit at the day's price. Racks are bought new.

**Commissions: the owner as a customer of the tower.** Some pieces can be ordered from the tower's own businesses instead of bought outside: a custom vehicle from the vehicle sector, a medical suite from medical devices, fittings and a roof garden from construction and civil engineering, a household system from software, a prototype from the laboratories. A commission needs enough staffed businesses of that sector, takes days to make, costs less than the outside piece, and the money is the tenant's revenue. Some of it comes back as levy and dividend, always well under what was paid (section 5.5).

**Selling and hoarding.** Anything can be sold at the day's price less the spread. Prices drift and wander: art tends to rise slowly, luxury goods to fall, precious resources to move against the cycle. Everything held costs a small share of its value each day. A patient or lucky owner can sell for a gain; nobody can make a living from it (section 5.4).

**Showing it off.** Each room draws what it holds: frames on the gallery wall, cars and furniture in the residence, stacked bars and sealed canisters in the vault, lit racks in the hall. A room has five looks, from bare to lavish, chosen by the value on show against the room's capacity. **Standing** is the sum of the prestige of everything on show. Cash earns no standing. Standing has named ranks, is shown in the top bar and on the title screen, and at the higher ranks adds a crown to the tower's roof against the skyline.

**The data hall earns and helps research.** Racks rent compute first to the tower's software, laboratory and finance businesses, then to the outside at a much lower price. Laboratories that are covered research faster. Racks age: output and resale value fall every day, so a cluster is kept current by buying. Research points, which have no use once the tree is finished, can be spent on training runs that make the whole cluster more efficient, each run dearer than the last.

### 4.4 How the three feed each other and the existing game

| Existing system | What changes |
|---|---|
| The eight sectors | Each gets a fund. Makers' profit includes the goods they sell, so dividends rise with goods sold. Several sectors take commissions |
| Outside cycle | Finance is the most cyclical tenant. Dividends swing with profit. Asset prices lean with or against the cycle. A bank softens lay-offs in a slump |
| Levies and rent | The landlord and the investor pull against each other (section 3) |
| Sector focus | A focused chain earns more, so its funds pay more, and the other sectors' funds pay less. This gives focus the weight the balance runs said it lacks on a mixed tower |
| Worker homes and clusters | Finance needs professionals; the residence needs general staff; halls need technical staff. Clusters raise profit and therefore dividends |
| Forced loan and receivership | Wealth raises the debt limit, so it buys time. On entering receivership bonds, precious resources and funds are sold before the lender lends; art, luxury goods and racks are kept but nothing may be bought |
| Research tree | The six rooms are earned through research. Training runs give points a use after the tree |
| Evolving skyline | Standing adds a crown to the tower itself. The city stays read from research (ADR008) |
| Utilities | A data hall is the largest single draw in the game; short power gives proportionally less compute |
| Scenarios | Standing and dividends become goal metrics |

### Faucets and sinks

| Flow | Direction | Source or destination | Scales with |
|---|---|---|---|
| Rent and levy from finance rooms | income | finance tenants | rooms built; the cycle |
| Dividends | income | sector funds | share held times tenant profit; capped by the cap and by floor space |
| Dividend duty | cost | the Commission | dividends |
| Fund spread | cost | fund manager | every change of position |
| Compute sales | income | tenants, then outside | racks, limited by staffed jobs in three sectors |
| Rack ageing and power | cost | obsolescence; utilities | racks held |
| Bond coupon | income | the Commission | bonds held, capped per brokerage |
| Credit interest | cost | the bank | credit drawn |
| Purchases of art, goods, resources, racks | capital out | outside dealer or tenants | the owner's choice |
| Sales of the same | capital in | outside dealer | price less spread |
| Carrying cost | cost | insurers, conservators, guards | value held, every day |
| Upkeep of the four rooms | cost | fixed | rooms built |

Purchases and sales are movements of capital and are shown apart from operating income in the budget, so buying a painting does not read as a bad day.

### Traffic it creates

Finance rooms commute like offices (26 jobs across one of each). The residence and galleries bring a few staff and, if a gallery is open, some visitors. Commissions and racks arrive as freight through the dock. None of it is a peak load.

### Effects on neighbours

A data hall emits noise. A gallery is a small amenity. The vault needs security cover. Nothing else.

## 5. Formulas

All daily, run after the business day and before the books are settled. Every constant is a row in `Balance.csv`. All numbers are first guesses.

### 5.1 Finance rooms

Ordinary sector offices under Formulas 29 and 30. At full staff and fair rent:

| Room | Jobs | Revenue / wage / supplies per job | Rent | Profit (margin) | `CycleSensitivity` |
|---|---|---|---|---|---|
| Bank branch | 10 | 18,000 / 6,500 / 2,000 | 60,000 | 26,000 (14%) | 0.20 |
| Brokerage | 8 | 26,000 / 9,000 / 3,000 | 70,000 | 31,600 (15%) | 0.40 |
| Investment house | 6 | 40,000 / 14,000 / 4,000 | 80,000 | 40,000 (17%) | 0.35 |

A plain office of 12 pays 60,000 rent and construction, the most cyclical sector today, is at 0.25.

```
Working capital: for a business with a staffed bank branch within BankReach (route cost),
  fire = FireStepPerDay * (1 - WorkingCapitalRelief * cover)            relief 0.5
  cover = clamp01(BankClientCapacity * branches in reach / businesses in their reach)     capacity 20
Credit line:  CreditLimit = CreditPerBranch * staffed branches          30,000,000 each
  interest = Credit * CreditInterestPerDay                              0.001; ordinary debt is 0.002, the forced loan 0.004
  Borrow and Repay are commands. A branch that closes does not call the credit in; the limit falls and no more can be drawn.
```

### 5.2 Sector funds

```
Profit_k    = sum of Profit over let businesses of sector k (Formulas 29; may be negative)
Smoothed_k += (Profit_k - Smoothed_k) / ValuationTauDays                          56, one long cycle
PerJob_k    = ValuationDays * max(Smoothed_k / JobSlots_k, FundFloorPerJob)       60 days; floor 500 a job a day
Share_k     = Backed_k / JobSlots_k
Cap_k       = StakeCapOutside (0.10), or StakeCapManaged (0.30) for a sector an investment house manages (3 each)
Each day Backed_k moves toward Target_k * JobSlots_k by at most StakeStepPerDay * JobSlots_k      0.02
  buying  d jobs costs   d * PerJob_k * (1 + FundSpread)
  selling d jobs returns d * PerJob_k * (1 - FundSpread)                FundSpread 0.03 managed, 0.08 outside
Dividend_k  = Share_k * max(0, Profit_k)
Duty        = DividendDuty * sum of Dividend_k                                    0.25
Write-down: jobs backed above Cap_k * JobSlots_k for more than BackedGraceDays (7) decay by BackedDecayPerDay (0.1) of the excess
```

The 56-day smoothing passes about 16 percent of the long wave and less of the short one, so a fund's price moves by a few percent over a cycle, inside the spread. Buying low and selling high on the forecast does not pay.

### 5.3 Holdings

```
Index_c(day)  = (1 + Drift_c)^day * (1 + CycleBeta_c * Cycle(day) + Wander_c * Noise_c(day))
Price         = BasePrice * Index_c
Buy at Price * (1 + Spread), sell at Price * (1 - Spread)        Spread 0.10 outside, 0.04 with a brokerage
Carry         = sum over holdings of Price * CarryPerDay_c * guard
guard         = 1 + UnguardedCarry * (1 - security cover)        vault only; 1.0 extra at no cover, smooth
Standing      = sum of Prestige over pieces on show + racks' share
Look(room)    = five steps by value on show / room capacity, with hysteresis of one tenth
```

`Noise_c` is three slow seeded waves, a pure function of the seed and the day like the outside cycle, so nothing but the seed is saved and it draws nothing from the simulation's random stream. No forecast of it is shown.

| Class | `Drift` a day | `CycleBeta` | `Wander` | `CarryPerDay` |
|---|---|---|---|---|
| Art | +0.0002 | +0.04 | 0.08 | 0.0005 |
| Luxury goods | -0.0003 | +0.05 | 0.05 | 0.0004 |
| Precious resources | 0 | -0.05 | 0.10 | 0.0003 |
| Seawall bonds | fixed price | 0 | 0 | 0; pays `BondCoupon` 0.0003 a day; `BondCapPerBrokerage` 100,000,000; no standing |

A commission costs `CommissionDiscount` (0.8) of the outside price, needs `CommissionMinStaff` (36) staffed jobs in the sector and takes `CommissionDays` (5 to 20 by piece). The price is posted to the sector's businesses as revenue over those days.

### 5.4 Compute

```
Output       = sum over racks of Health_r * Efficiency * PowerRatio
Health_r    *= (1 - RackAgeingPerDay)                                    0.004; half in about 173 days
UsedInside   = min(Output, ComputePerStaff * staffed jobs of Software, Laboratory and Finance within reach)     0.05
Income       = UsedInside * ComputeInsidePrice + (Output - UsedInside) * ComputeOutsidePrice * (1 + 0.1 * Cycle)
               30,000 and 12,000 a rack a day
Research     = laboratories' points * (1 + ComputeResearchGain * inside cover)        0.2
Efficiency   = 1 + TrainGain * runs; run n costs TrainBaseCost * TrainCostGrowth^n research points    0.05; 500; 1.5
RackPrice    = 6,000,000; resale = RackPrice * Health * RackResaleShare                0.5
```

A rack used inside earns back its price in 200 days while losing half its output in 173, so compute used by the tower's own businesses about breaks even and compute sold outside loses money. A cluster pays in proportion to the software, laboratory and finance businesses around it, and otherwise is a showpiece with a running cost.

### 5.5 Sizing against 7 to 8 million a day, and why nothing runs away

These are arithmetic on the shipped numbers, not runs. Step 0 measures them.

**Dividends are capped.** With `P` the profit of all tenant businesses in a day, a full position costs `0.4 * 60 * P` and pays `0.4 * 0.8 * P` a day: its price back in 75 days in a level cycle. Formulas 29 puts an office's profit near 22,000 a day, so `P` is between about 2 and 3.5 million on a finished tower, a full position costs 50 to 85 million, and dividends top out near 0.65 to 1.1 million a day, 9 to 15 percent on today's net. They cannot grow past that without more floor space, and they do not compound: a dividend buys nothing that raises the next dividend once the cap is reached. Building a room pays back far sooner than a fund while there is space, so funds are a late-game purchase.

**Measured in step F0 (26 December 2026; `FinanceMeasurement`, seeds 7 and 11, the full tower of milestone 4 from day 60 to day 120).** The hand figures above were too low. Tenant businesses make 4.8 to 5.1 million a day between them, not 2 to 3.5: 79 businesses, with margins nearer 25 percent than 14 once clusters, skills and focus are in. The tower gains 7.8 to 7.9 million of cash a day. The total swings hard with the cycle, from 1.2 million on the worst days to 8 million on the best, and construction, marketing and the vehicle office each have loss-making days. By sector, a day: laboratories 1.1M, construction 0.8M, software 0.75M, civil engineering 0.7M, plain offices 0.65M, marketing 0.4M, medical devices 0.4M, vehicles 0.1M. At the 40 percent cap and a fifth of duty first written here, a full position would cost about 120 million and pay 1.55 to 1.6 million a day, 20 percent of net, which is over this spec's own limit of 15. **So the cap is now 30 percent and the duty a quarter:** a full position costs about 90 million and pays about 1.1 million a day in a level cycle, 14 percent of net, back in about 80 days. Both are first values and are tuned again when funds are built (F7, F8).

**Wealth has a ceiling.** Carrying cost grows with what is held. With net income `N` and a blended carrying rate `r`, holdings stop growing at `N / r`. At 8.5 million a day and 0.045 percent that is about 19 billion, never reached in practice; the useful figures are on the way there:

| Stage | Held | Standing cost a day | Share of an 8.5M net |
|---|---|---|---|
| First pieces, tower still growing (about day 30) | 20 to 60M | under 0.1M | 1% |
| Finished tower, two months of surplus | 450M | 0.5M | 6% |
| Every room of each kind well filled | 1.5B | 1.3M | 15% |
| Lavish: four galleries, three vaults, three halls | 3B | 2.6M | 30% |

Standing cost here is carrying, the rooms' upkeep and rack ageing. Prices on the catalogue run from 2 million to 300 million in a geometric ladder, about sixty named pieces worth 3 billion together, so there is something within reach every few days and the last pieces are most of a year away. The rooms themselves (20M residence, 12M gallery, 15M vault, 25M hall, 40,000 to 80,000 a day each) are spent, not held.

**Trading cannot be a living.** The largest swing the cycle gives a class is `2 * CycleBeta * CycleAmplitudeMax` (8 percent at 0.05 and 0.8), the same as a round trip's spread with a brokerage and less than half of it without. What is left is drift and wander: luck, and patience with art. A test holds this with a trader that knows the future.

**A commission is not a pump.** Of each ripple paid to a tenant the tower gets back the levy (5 percent) and at most the owner's share of the profit on it after duty, about 30 percent in all at the extreme and near 10 percent typically.

**What this does not fix.** The sink is the owner's choice. A player who ignores it still piles up cash, so the other levers named in Sprint4.md (dearer upper floors, rising expectations) are still worth having and belong to the milestone 4 follow-up.

Checklist:

- [x] No step functions: cover, power and guard are smooth; looks have hysteresis.
- [x] Buffers: a seven-day grace before a fund is written down; a closed bank does not call its credit.
- [x] Every term is in a breakdown (section 7).
- [x] No constant is a literal in code.

## 6. Simulation changes

- **Systems.** `FinanceSystem` (daily, after `BusinessSystem`: funds, dividends, credit, working-capital cover) and `EstateSystem` (daily, after it: prices, carry, compute, standing). Both are a pass over rooms or holdings; nothing runs per tick.
- **Saved state.** `Economy.Finance {Credit, Backed[sector], Target[sector], Smoothed[sector], OverCapDays[sector]}`; `State.Estate {pieces held with day and price paid, units per precious class, bonds, racks with health, training runs, open commissions, three noise phases per class}`. Prices, standing, looks and cover are derived.
- **Commands.** `Borrow`, `Repay`, `SetFundTarget(sector, share)`, `BuyLot`, `SellHolding`, `BuyUnits`, `SellUnits`, `Commission`, `BuyRacks`, `SellRacks`, `TrainingRun`, `OpenGallery`. Rejections reuse `NotEnoughMoney`, `Receivership`, `Locked`, `NotEnoughResearch`, and add `NoCapacity` (room full, cap reached, credit limit) and `NotOffered` (lot gone, sector too small for a commission).
- **Events.** `DividendPaid`, `FundWrittenDown`, `HoldingBought`, `HoldingSold`, `CommissionDelivered`, `StandingChanged`.
- **Ledger.** `Dividends`, `DividendDuty`, `ComputeSales`, `Coupon`, `Carrying`, `CreditInterest` on the operating side; `Investments`, `Holdings` and `Credit` as capital lines that are not income, like `Loan`.
- **Net worth** = cash - loan - credit + funds at sale price + holdings at sale price. Shown in the budget and on the title screen. Read, not saved.
- **Solvency.** `DebtLimit` gains `CollateralShare (0.5) * (funds + holdings at sale price)`.
- **Research.** Six nodes: `tech.banking`, `tech.brokerage`, `tech.investment_house` (a chain, the last with a condition on sector staff), `tech.residence`, `tech.vault`, `tech.data_hall` (after software staff and a power plant). None gates anything a new tower can build today, so the opening cannot be slower.
- **Cost.** Daily, linear in businesses, holdings (tens) and racks (tens).

## 7. Presentation

- **Investments window** (top bar): funds table as in 4.2, credit drawn and limit, net worth with its parts.
- **Sale room window:** today's lots with price, spread and class; holdings with price paid, price now, days held, carrying cost; commissions with the days left.
- **Inspectors:** a business shows the share the owner holds and yesterday's dividend from it; the four rooms show what they hold, capacity, look, cost a day; a bank shows who it covers.
- **Budget:** operating lines and capital lines in separate groups.
- **Art:** three finance rooms; four owner's rooms with five looks each; the roof crown at three ranks; toolbar icons. All for the art thread.
- **Alerts:** a fund over its cap with the days left; a vault without guards; a data hall short of power.

## 8. Failure and edge cases

- **A room of the owner's is demolished or unreachable:** what it held goes into storage, still carried and insured, off show and without standing, until there is room again. Nothing is destroyed.
- **A sector's last business leaves:** the fund pays nothing and is written down after the grace.
- **Power short:** compute falls in proportion; racks age regardless.
- **Receivership:** as in 4.4. Buying is refused; selling is always allowed.
- **A save from before this feature:** no finance rooms, no funds, no holdings, standing zero.
- **No theft, fire or loss of holdings.** Incidents are OD-20 and not ruled.

## 9. Save compatibility

Each step that adds saved state takes the next free format at the time (main is at 32) and reads an older save as holding nothing. A reference save with funds, holdings and racks is added at the close.

## 10. Tests

- Each formula at its edges: zero profit, loss, the cap, zero cover, zero power, a full room.
- A dividend is never paid on a loss, and never more than share times profit.
- Building offices in a held sector does not raise the dividend share; demolishing them writes down only after the grace and restores if re-let.
- A trader with perfect foresight of the cycle earns under 3 percent of the tower's net from funds and holdings together over 120 days.
- A commission returns under a third of its price to the tower.
- Standing cost rises with holdings and net worth levels off in a 400-day run.
- Days 3, 6 and 10 of a new tower are unchanged in rooms and income.
- Entering receivership sells in the stated order and the books balance.
- Save round trip with every kind of holding; state hash equal after load.
- The 10,000-tick stress run passes the invariants with all of it in use.

## 11. Acceptance criteria

- A player can build each finance room, see it staffed by professionals, and see its profit swing more than an office's over a cycle.
- A player can set a fund share, watch it fill over days, and read in one window what each sector paid in levy and in dividend.
- Given a slump, dividends fall while rent holds, and both are visible in the budget.
- A player can buy a piece, see it in the room, see the room's look change as it fills, and sell it.
- Given a finished tower spending its whole surplus on wealth for 60 days, standing costs are between 4 and 8 percent of net.
- Given the same tower with every fund at its cap, net income is no more than 15 percent above the tower without funds.

## 12. Out of scope

A market index or shares in outside companies (the forecast would make it a money machine). Lending by the owner to tenants. Residents' savings and mortgages. Standing changing rent, demand or satisfaction (choice 2). Theft and insurance claims. Inheritance, rivals or a ranking against other towers. A second play space for the residence. Shops in funds.

## 13. Originality check

- [x] Banks, brokerages, funds, galleries, vaults and data halls are generic. No room, name or art is taken from another tower game; the set does not reproduce another game's roster.
- [x] Names follow SettingBrief.md: ripples, Seawall bonds, the charter holder. The piece names for the catalogue are still to be invented and searched when written.

## 14. Open questions: choices only the owner can make

1. **What a stake is in.** (A) A fund per sector, as written (recommended: a dozen rows instead of a hundred rooms, and it is what "the success of industry sectors" asked for). (B) A share of each business, bought room by room. (C) Funds now, single businesses later for a few flagship tenants.
2. **Whether standing does anything.** (A) Show only: looks, ranks, the roof crown, scenario goals (recommended, so the money sink cannot become an income source). (B) A small lift to the tower's desirability for upper tiers.
3. **How much trading can earn.** (A) Break even at best on timing; gains come from patience and luck (recommended, guarded by a test). (B) No price movement at all, a pure store. (C) A real market that skill can beat.
4. **Which comes first.** (A) The owner's wealth first, then finance, then funds (recommended: the measured problem is unspent money, and funds add income, so the sink should land before the faucet). (B) Finance and funds first.

Smaller picks made here that the owner may overrule: the owner's space is rooms in the tower and not a separate screen; the data hall earns and helps research and is not show only; training runs are the use for research points after the tree (the milestone 4 follow-up may choose another, and both can stand); a 30 percent cap and a quarter as dividend duty (40 percent and a fifth before step F0 measured them).

## 15. Proposed build order

Each step is one pull request, playable on its own, with the opening re-measured.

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
| F8 | The investment house's door: managed sectors, the 30 percent cap, write-downs | no |
| F9 | Commissions from the tower's sectors | yes |
| F10 | The data hall: racks, compute sales, ageing, power, research gain | yes |
| F11 | Training runs; standing and dividends as scenario goals; receivership order; roof crown | yes |
| F12 | Balance runs, the foresight-trader test, a reference save, tuning | none |

**The smallest useful version is F0 to F2:** the owner can buy art and luxury goods from the outside dealer, see them in a residence and a gallery, pay to keep them and sell them. That alone gives the surplus somewhere to go. F3 is the next natural stop, and F4 to F8 are a second block that can wait.

**Numbering.** Each step takes the next free save format and Formulas.md section when it is built, one at a time, and copies its part of section 5 into Formulas.md as built. This spec adds seven rooms to the roster: bank branch, brokerage, investment house, charter holder's residence, gallery, vault and data hall.

Art for the seven rooms and their looks runs beside F2 to F10 in the art thread. If the owner picks 4 (B), F4 to F8 move ahead of F1 to F3 and nothing else changes.
