# ADR010: Every word on screen is read from one table

Status: accepted (27 December 2026), as step S5-03 of [Sprint5.md](../../04_Milestones/Sprint5.md). The owner approved milestone 5 on 26 December 2026; that the text goes to keys now and is translated later is choice 6 of that plan, taken on the coordinator's reading of his approval.

## Context

Until now the words the player reads were English written into the code: about 1,200 pieces in the HUD files and in the simulation's wording classes (`EstateText`, `FundText`, `ScenarioText`, `TitleMenu`, `Setting`), and about 300 names and summaries in the blueprint tables. Rooms had a `DisplayNameKey` that nothing read; a room's name was worked out from its id. Translation (S5-09) needs the words in one place, and every room, window and tutorial line written from here on should go straight there.

## Decision

- **One table for each language**, a flat JSON object of key and text: `Assets/Resources/Text/en.json`. It is in a `Resources` folder so a player build keeps it. English is the source language.
- **`Game.Simulation.Core.Loc`** (pure C#) looks a key up: `Loc.T("budget.budget")`, or with values `Loc.T("hud.balance_2", money)` where the table holds `"Balance {0}"`. Values are placed with `string.Format` and the invariant culture, so a text is a template: a brace that is not a placeholder is doubled. A key the table lacks comes back as `[[the.key]]` and is remembered in `Loc.Missing`.
- **`Loc` reads no file.** `GameText` (presentation) hands it the table before the first scene loads; the headless tests and the asset generator read the file themselves. The simulation never reads a looked-up word back, and a save holds none.
- **A fixed list of texts is a `LocList`** of keys, looked up when read, so a list declared once still follows the language.
- **Keys** are an area and a few words of the English, lower case: `inspector.rent_per_day`. The area is the window or the wording class. Names from the setting have keys that do not repeat the name (`setting.city`, `setting.founder_07`). A key is never shown and never saved, so it can be renamed freely.
- **Blueprint text** is in the same table under the blueprint's id: `<id>.name` for every room, transport, research node, scenario and holding (this is `DisplayNameKey`), `<id>.summary` for a room's or transport's line in the build menu, a research node and a holding, `<id>.brief` for a scenario. The `Title`, `Summary` and `Brief` columns are gone from `Tech.csv`, `Scenarios.csv` and `Holdings.csv` and from the blueprint assets; `Title`, `Summary` and `Brief` on a definition are now read from the table. The asset generator refuses to write if a blueprint has no name in the table.
- **The test language.** `Loc.TestLanguage` returns every text with each letter swapped for a marked one ("Budget" reads "Ɓūďĝēţ") and leaves placeholders alone. Plain English on screen is then a word that did not come from the table. The debug window (`) has a "Test language" button; windows are built once, so it takes effect at the next start. Starting the game with `-testLanguage` does the same.
- **What stays in English in the code**, on purpose: log lines, exceptions and the internal checks of a save, the names of scene objects, and the system names in the debug window's timing table. The reason a damaged save could not be read is shown to the player after a translated "Could not load:", in English, because it is for a bug report. A line of that kind in a scanned file ends with the comment `// text: not shown`.

## How it is kept true

`TextTableTests` (EditMode, headless and Unity):

- reads every string in `Presentation/UI`, `Presentation/Controllers` and the simulation's wording files, and fails on any that is not a key, a code word (an id, a path, a number format) or marked as not shown;
- fails on a key the code names that the table lacks, on a text in the table that nothing asks for, and on a text that is not a valid template;
- builds the wording the simulation holds (estate, investments, scenarios, title menu, names, every blueprint's name and summary) in the test language over a sample tower and fails on any plain letter.

The windows themselves are not compiled by the headless tests. They are covered by the source scan, and by eye with the test language.

## Consequences

- Adding text is two steps: a line in `en.json`, and `Loc.T` with its key. A new room needs `<id>.name` (and `<id>.summary` if the build menu should describe it).
- A new simulation file that words what the player reads is added to `ScannedFiles` in `TextTableTests`. Files under `Presentation/Views` are not scanned: they hold object names only, and a view that starts drawing words must be added.
- Nothing the player sees changed. Seven rooms (the finance rooms, the residence, gallery, vault and data hall) had no line in the build menu before this step and still have none.
- A looked-up text costs a dictionary read and, with values, a `string.Format`. Windows refresh after ticks, not every frame, so this is small; it is more garbage than the string builder made before.

## Left for the translation step (S5-09)

The sweep kept each sentence as the code built it, so some texts are parts of a sentence. They work in English and are named here so the translation step meets no surprise:

- **Counted nouns in two keys**: " day" and " days", " tile" and " tiles", " term" and " terms", " room" and " rooms", " elevator car" and " elevator cars", " unit" and " units", " staffed branch" and " staffed branches", " business, " and " businesses, ", " person, " and " people, ", " car" and " cars", " shop takes " and " shops take ". One and many is enough for German, French, Spanish, Chinese and Japanese; a language with more forms needs a rule in `Loc`.
- **About 200 texts that begin or end part way through a sentence** (they start with a space, a comma or a full stop, or end with a space), because the code adds a clause only when it applies. Most are whole clauses. A translator needs to see the neighbouring texts; a few will want to be joined into one template.
- **Names put into a sentence in lower case** with `ToLowerInvariant` (four places, and a room's name in a scenario goal). A language that keeps capitals on nouns needs these to go through the table instead.
- **The article before a room's name** in a scenario goal: `scenario.article_before_vowel`, `scenario.article_before_consonant` and the letters in `scenario.article_vowels`.
- **Numbers and dates** are written the invariant way (1,234,567 and "d MMM yyyy, HH:mm"). The month name already follows the player's system.
- **Company names** are a founder and a trade from the table (`setting.company`), so a language can order them its own way.
- `debug.*` texts are for the developer and need no translation.
