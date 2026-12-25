# Setting brief

Milestone 4 step S4-09. The four names were chosen by the owner on 25 December 2026 from a one-page draft with three options each. The premise is the one the draft was written on (OpenDecisions OD-19 option A, Earth and a coastal megacity); the owner has not ruled on OD-19 separately.

## Premise

It is the 2180s. The sea took the old shoreline a century ago, and the city now stands on a drowned river delta behind a storm wall. Dry land inside the wall is finite, so the city grows upward. It grants a charter for each plot, and the charter holder runs the tower like a small district: collecting rent and levies, providing clinics, schools and transit, and paying the city a charter fee. As the tower's laboratories mature, the skyline changes with them (ADR008): maglev lines between the towers, air taxis in the middle air, shuttles climbing to orbit from the highest decks. The technology is near-future and plausible.

## Names

| What | Name | Not chosen |
|---|---|---|
| The city | **Brackwater** | Sunder Bay, Lanternquay |
| The chartering body | **The Seawall Commission** ("the Commission") | The Delta Compact, the Tideline Authority |
| The currency | **ripples**: "36,000,000 ripples". The owner's choice of 25 December 2026, after tally and then eddies the same day | tally, crest, delta credit |
| Companies | **A founder's name and a trade**: Ferrow Construction, Quillon Systems, Vantry Medical, Ansel & Roe Civil | guilds and cooperatives, numbered concessions |
| The player | The charter holder | |

Two companies are named in the game's own text: **Northspan Rail** runs the elevated line, and **Orrery Launch** flies the shuttles from the docking port.

## Rules for new names

- Every proper noun is invented for this game. Nothing is taken from a book, film, game or real company. CLAUDE.md names a novel for tone only; none of its names, places or terms may be used.
- A company is a founder's surname and a trade, sometimes two founders. The founder names and the trades for each sector are the lists in `Assets/Scripts/Simulation/Core/Setting.cs`; add to those lists rather than writing a company name into other text.
- Money is written with the currency after the number where a sentence names it. Tables and tight panels may show the bare number.
- Names are words only. Nothing in the simulation reads them and no save holds them, so any of them can be changed in one place.

## Originality check

Each chosen name was searched on the web on 25 December 2026 (the city and the commission as fictional places and bodies, ripples as a fictional currency, and the company names as companies). No game, book or company using them came up. For "ripples" the search found no game that calls its money that; a few small games are titled Ripple or Ripples, which is a title and not a currency. **One thing to check before release:** Ripple is the name of a cryptocurrency company (its coin is XRP), so the trademark check should look at "ripples" as a name for money in particular. The name is one constant, `Setting.Currency`, so changing it is a one-line change. That is a search, not a trademark clearance: a clearance by someone qualified is still needed before the game is sold, and belongs with the Steam release tasks.

## Where the names are used

The balance in the top bar, the charter fee line in the budget, the tenant line of a let workplace in the inspector, the New game window, the scenario briefs and goals. The company of a workplace is picked from the room and its tenancy, so it stays the same while the tenant stays and changes with the next tenant.

## Not done

Names for homes' residents, shops, the outside districts, the calendar and the research nodes. Localisation: all text is still English in code. The many bare money numbers in panels are left as they are.
