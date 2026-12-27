# Testing guide

How simulation tests are written and run in this project. Written 22 December 2026 from the tests as they stand (about 200 in `Assets/Scripts/Tests/EditMode`). It describes what is done today; where a practice is only a proposal it says so.

## Where tests live and how they run

- `Assets/Scripts/Tests/EditMode`: NUnit tests of the pure C# simulation. The same files run two ways.
  - **Headless**, with the .NET 8 SDK and no Unity: `dotnet test Tools/Headless/Game.Tests`. About 30 seconds. This is what to run while working.
  - **Unity EditMode**, in the Test Runner or CI's "EditMode tests (Unity)" job.
- `Assets/Scripts/Tests/PlayMode`: the few tests that need the engine (overlay drawing, the smoke test).
- `Assets/Scripts/Tests/ReferenceSaves`: one save file per save format, loaded by `SaveFixtureTests`.

The two runtimes are not bit-identical. A run that passes headless can fail in Unity, and the totals of a long run differ slightly between them. Treat the Unity job as the final word, and do not write a test whose pass depends on the last digit of a long run.

One test at a time: `dotnet test Tools/Headless/Game.Tests --filter "FullyQualifiedName~NameOfTheTest"`. After a failure, rerun only what failed while fixing it; run the whole suite again before pushing.

## The three things every simulation change must keep true

1. **Determinism.** The same seed and the same commands give the same state hash. Compare with `sim.ComputeStateHash()`. Never read the wall clock, a static, or an unseeded random number in the simulation.
2. **A loaded tower continues exactly like one that never stopped.** Save at an awkward moment (mid-trip, mid-hour), load, run both on, and compare hashes and save text. `SaveTests.SaveAtThreeThousandLoadAndRunToSixThousandMatchesAnUninterruptedRun` and `SaveFixtureTests.ATowerWithServicesAndAGardenSavedMidHourContinuesExactly` are the patterns. Any value that is not saved must be rebuilt from saved state at the moment it is used, not on a timer.
3. **An idle tower allocates nothing.** `CoreTests` runs ten thousand empty ticks and fails on any allocation. Keep working lists on an instance (the system, or a scratch object on `TowerSim`), not in locals and not in statics.

## Building a tower in a test

- `TestBlueprints.Build()` is the shipped numbers. `BuildRich()` is the same with enough money to build freely and the sky lobby rule off. `BuildReference()` has round numbers for route arithmetic.
- `TestTower.NewSim`, `BuildGround`, `BuildScripted`, `Do(sim, Command...)`, `Occupy`, `Run(sim, ticks)` and `Record<TEvent>(sim)` are the helpers. `Do` validates the command and fails the test with the reject reason, so a wrong layout shows up at once.
- `SampleTowers.Build(SampleTower.Small | Large | Benchmark, blueprints, seed)` gives the ready-made towers the game's menu loads.
- **Test with the shipped numbers at least once.** The large test tower could not be loaded in the game for three days because every test built it with `BuildRich()`, which switches the sky lobby rule off.

## Writing the assertion

- Read thresholds and multipliers from `sim.Balance`, not as literals. A tuning pass should not break a test that is about behaviour. Five tier and wear tests broke on 22 December for exactly this reason.
- Read the save format as `SaveCodec.CurrentFormatVersion`.
- Check your arithmetic against the layout before blaming the code: a room's width, the lobby's worker catchment and an emitter's radius have each produced a wrong expectation.
- Money events: take income and expense from `DaySettled` events, not from a ledger index.
- When counting route searches, count around the one lookup you mean (`int before = sim.RouteComputations; ...`). Other systems look routes up on their own ticks.
- State what the test proves in its name, as a sentence.

## Stress, balance and speed

- **Stress.** `StressTests` runs the stress tower for days and calls `AssertSane` (people conserved, every value finite and in range) every 60 ticks. Use `StressTests.AssertSane(sim)` in any long run.
- **Balance.** A balance claim is a measurement: build a sample tower, run it for the stated days, print tier counts, mean desirability, wear and the daily change in balance. Record the figures and the date in `Formulas.md` beside the constants. Measure again after any later code change before repeating a figure; a late fix has silently changed one before.
- **Speed.** `BenchmarkTests.MeasureTheBenchmarkTower` is marked `Explicit` and prints mean and worst tick and the time per system. Run it in Release: `dotnet test Tools/Headless/Game.Tests -c Release --filter "FullyQualifiedName~MeasureTheBenchmarkTower" --logger "console;verbosity=detailed"`. `sim.Scheduler.Profiling = true` turns the per-system timer on anywhere. Figures so far are in `Docs/04_Milestones/Sprint2.md`.
- **Proving a speed change kept the simulation the same.** Hash six towers before and after (small, large with the shipped and the rich numbers, benchmark, a tower with services, the stress tower) and compare. Equal hashes on all six is the bar for calling a change exact.

Temporary probe tests are fine while working. Delete them before committing.

## When a change touches saved state

1. Raise `SaveCodec.CurrentFormatVersion` and add the step to the chain in `SaveCodec.Migrate`, with a comment saying what older saves get.
2. Write that format's reference save with the new build (the small test tower, seed 7, shipped numbers, saved at midday on day 3) into `Assets/Scripts/Tests/ReferenceSaves` as `Format<N>SmallTower.sav`, with a `.meta`. `SaveFixtureTests.TheCurrentFormatHasAReferenceSave` fails until it exists.
3. Add the format to the `TestCase` list of `AnOlderSaveLoadsAndKeepsRunning`.
4. Note the format in `Docs/01_Architecture/DataSchemas.md`.

## When a change touches blueprints or balance numbers

Run `dotnet run --project Tools/Headless/AssetGen -- .` and commit what it writes. CI regenerates and fails on any difference in `Assets/Data` or `Docs/02_Simulation/EntityCatalog.md`. The CSV tables win over the numbers in `TestBlueprints.cs` when the two differ, so after editing the code delete the CSV for that table (or edit both) before running the tool.

## New files

Every new `.cs` file and every new file under `Assets` needs a `.meta` file with its own guid, or the Unity job fails where the headless one passes.

## What tests do not cover yet

- Anything drawn: only a handful of PlayMode checks exist.
- The Unity player's speed and memory.
- A tower at the full OD-08 size.
- Long runs with services and gardens in place (only short ones exist).

## Text (ADR010)

The words the player reads are in `Assets/Resources/Text/en.json`, and `TextTableSetup` loads that file once before any test, so a test that compares wording reads what the player does. `TextTableTests` reads the sources: it fails on English left in the HUD files or the simulation's wording files, on a key the table lacks, on a text nothing uses, and on any plain letter in wording built in the made-up test language. When it names a string that nobody plays (a log line, an object name), end that line with `// text: not shown`. A test that needs the test language turns `Loc.TestLanguage` on and off again in a `finally`.
