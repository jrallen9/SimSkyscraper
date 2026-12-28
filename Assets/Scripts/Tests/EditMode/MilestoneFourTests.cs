using System;
using System.Collections.Generic;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// The exit checks of milestone 4 (Roadmap.md, M4) that no single feature's tests cover: a research game grown from nothing
    /// that then builds every milestone 4 piece with its own money, left alone and measured.
    /// </summary>
    public sealed class MilestoneFourTests
    {
        /// <summary>The upper tower a player adds once the research tree is open: one list of rooms per floor from floor 14 up.</summary>
        /// <summary>Nodes added after milestone 4's reference save was made (milestone 5): it does not hold them.</summary>
        private static bool Later(string id) { return id == "tech.estate" || id == "tech.vault" || id == "tech.data_hall" || id == "tech.banking" || id == "tech.brokerage" || id == "tech.investment_house" || id == "tech.venues" || id == "tech.retail" || id == "tech.data_links"; }

        private static readonly string[][] UpperPlan =
        {
            new[] { TestBlueprints.ElevatedRail, TestBlueprints.School, TestBlueprints.Construction, TestBlueprints.Construction, TestBlueprints.CrewQuarters, TestBlueprints.CrewQuarters, TestBlueprints.CrewQuarters, TestBlueprints.CrewQuarters, TestBlueprints.Studio, TestBlueprints.Studio },
            new[] { TestBlueprints.SkyLobby, TestBlueprints.Skybridge, TestBlueprints.Skybridge, TestBlueprints.Skybridge, TestBlueprints.Skybridge, TestBlueprints.FoodCounter, TestBlueprints.Provisions, TestBlueprints.Lounge },
            new[] { TestBlueprints.DockingPort, TestBlueprints.MedicalDevices, TestBlueprints.MedicalDevices, TestBlueprints.Automotive, TestBlueprints.Marketing, TestBlueprints.Studio, TestBlueprints.Studio, TestBlueprints.Studio, TestBlueprints.Studio },
            new[] { TestBlueprints.University, TestBlueprints.Laboratory, TestBlueprints.Laboratory, TestBlueprints.Laboratory, TestBlueprints.Laboratory, TestBlueprints.Residence, TestBlueprints.Residence, TestBlueprints.Residence },
            new[] { TestBlueprints.Laboratory, TestBlueprints.Laboratory, TestBlueprints.Laboratory, TestBlueprints.Laboratory, TestBlueprints.Residence, TestBlueprints.Residence, TestBlueprints.Residence, TestBlueprints.Residence, TestBlueprints.Garden },
            new[] { TestBlueprints.SoftwareSystems, TestBlueprints.SoftwareSystems, TestBlueprints.CivilEngineering, TestBlueprints.CivilEngineering, TestBlueprints.Suite, TestBlueprints.Suite, TestBlueprints.Suite, TestBlueprints.Suite, TestBlueprints.Suite, TestBlueprints.Suite },
            new[] { TestBlueprints.AirTaxiDeck, TestBlueprints.Suite, TestBlueprints.Suite, TestBlueprints.Suite, TestBlueprints.Suite, TestBlueprints.Marketing, TestBlueprints.Marketing, TestBlueprints.Clinic, TestBlueprints.PowerPlant, TestBlueprints.WaterPlant },
        };

        internal const int UpperTop = TuningMeasurement.TopFloor + 6;

        /// <summary>
        /// Builds as much of <see cref="UpperPlan"/> as the tower's research and money allow, a floor at a time, and returns true once
        /// every room of it stands. Safe to call again: each floor and room is built once. <paramref name="skybridges"/> caps the bridges.
        /// </summary>
        internal static bool BuildUpper(TuningMeasurement.Grown g, int skybridges, bool connections, List<string> waiting)
        {
            TowerSim sim = g.Sim;
            bool all = true;
            TuningMeasurement.ResearchWhatItCan(sim);
            for (int i = 0; i < UpperPlan.Length; i++)
            {
                int floor = TuningMeasurement.TopFloor + i;
                if (sim.Grid.TopBuiltFloor < floor)
                {
                    if (!TuningMeasurement.Try(sim, Command.PlaceFloor(0, 0, floor, TuningMeasurement.Width, 1))) { if (waiting != null) waiting.Add("floor " + floor + " " + sim.Validate(Command.PlaceFloor(0, 0, floor, TuningMeasurement.Width, 1))); return false; }
                }
                TransportState lift = null;
                bool stairs = false;
                foreach (TransportState t in sim.State.Transports)
                {
                    if (t.Id == g.Elevator) lift = t;
                    if (t.Def.Kind == TransportKind.Stairs && t.BottomFloor == floor - 1) stairs = true;
                }
                if (lift.TopFloor < floor && !TuningMeasurement.Try(sim, Command.ExtendTransport(g.Elevator, floor))) { if (waiting != null) waiting.Add("elevator to " + floor); return false; }
                if (!stairs && !TuningMeasurement.Try(sim, Command.PlaceTransport(TestBlueprints.Stairs, 1, 0, floor - 1, floor))) { if (waiting != null) waiting.Add("stairs to " + floor); return false; }
                var want = new Dictionary<string, int>();
                int bridges = 0;
                foreach (string id in UpperPlan[i])
                {
                    RoomDef def; sim.Blueprints.TryGetRoom(id, out def);
                    if (def.Category == RoomCategory.Entrance && !connections) continue;
                    if (id == TestBlueprints.Skybridge && ++bridges > skybridges) continue;
                    int n; want.TryGetValue(id, out n); want[id] = n + 1;
                }
                foreach (RoomState r in sim.State.Rooms)
                    if (r.Floor == floor) { int n; if (want.TryGetValue(r.Def.Id, out n)) want[r.Def.Id] = n - 1; }
                foreach (KeyValuePair<string, int> w in new List<KeyValuePair<string, int>>(want))
                    for (int k = 0; k < w.Value; k++)
                    {
                        bool placed = false;
                        RejectReason why = RejectReason.None;
                        // A skybridge stands at the end of its floor (Formulas.md 80), so it may reach past the floor's last cell.
                        int span = TuningMeasurement.Width + (w.Key == TestBlueprints.Skybridge ? 6 : 0);
                        for (int c = 2; c < span && !placed; c++)
                        {
                            Command place = Command.PlaceRoom(w.Key, c, 0, floor);
                            why = sim.Validate(place);
                            if (why == RejectReason.None) { sim.Enqueue(place); sim.ApplyPendingCommands(); placed = true; }
                            else if (why == RejectReason.InsufficientFunds || why == RejectReason.Locked || why == RejectReason.TowerClosed) break;
                        }
                        if (!placed) { all = false; if (waiting != null) waiting.Add(w.Key + " on " + floor + " " + why); }
                    }
                if (!all && i == 1 && !Has(sim, TestBlueprints.SkyLobby)) return false;
            }
            return all;
        }

        private static bool Has(TowerSim sim, string id)
        {
            foreach (RoomState r in sim.State.Rooms) if (r.Def.Id == id) return true;
            return false;
        }

        internal sealed class Full
        {
            public TuningMeasurement.Grown Grown;
            public int TreeDoneDay = -1, UpperDoneDay = -1;
        }

        /// <summary>A research game from an empty plot: the bot of <see cref="TuningMeasurement"/> fills fourteen floors, then the upper plan is built as research and money allow.</summary>
        internal static Full GrowFull(ulong seed, int days, int skybridges, bool connections, StringBuilder report)
        {
            var full = new Full { Grown = TuningMeasurement.Start(seed, true) };
            TuningMeasurement.Grown g = full.Grown;
            TowerSim sim = g.Sim;
            for (int day = 0; day < days; day++)
            {
                for (int tick = 0; tick < GameClock.TicksPerDay; tick++)
                {
                    if (tick % GameClock.TicksPerHour == 0)
                    {
                        TuningMeasurement.BuildHour(g, true);
                        if (g.Floor + 1 >= TuningMeasurement.TopFloor && full.UpperDoneDay < 0 && BuildUpper(g, skybridges, connections, null)) full.UpperDoneDay = day;
                        if (full.TreeDoneDay < 0)
                        {
                            bool done = true;
                            foreach (TechNodeDef node in sim.Blueprints.Tech) if (node.Programme == ProgrammeKind.None && !sim.IsUnlocked(node.Id)) done = false;
                            if (done) full.TreeDoneDay = day;
                        }
                    }
                    sim.Tick();
                }
                int n = day + 1;
                if (report != null && (n == 3 || n == 6 || n == 10 || n % 10 == 0)) report.Append("  ").Append(TuningMeasurement.Row(g, n)).Append('\n');
            }
            return full;
        }

        internal static long NetOver(TowerSim sim, int fromDay, int toDay)
        {
            long n = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays)
                if (d.Day >= fromDay && d.Day < toDay)
                    for (int i = 0; i < d.Amounts.Length; i++) if (i != (int)LedgerCategory.Construction) n += d.Amounts[i];
            return n;
        }

        /// <summary>The whole of milestone 4 in one tower, grown and then left alone, with and without the connections and with more and fewer skybridges.</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureMilestoneFour()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
                foreach (int variant in new[] { 0, 1, 2, 3, 4 })
                {
                    int bridges = variant == 2 ? 0 : variant == 3 ? 2 : variant == 4 ? 4 : 1;
                    bool connections = variant != 0;
                    report.Append("Seed ").Append(seed).Append(connections ? ", connections, skybridges " + bridges : ", no connections").Append(":\n");
                    Full full = GrowFull(seed, 120, bridges, connections, variant == 1 ? report : null);
                    TowerSim sim = full.Grown.Sim;
                    var waiting = new List<string>();
                    BuildUpper(full.Grown, bridges, connections, waiting);
                    int let = 0, rooms = 0;
                    foreach (RoomState r in sim.State.Rooms) { if (r.Def.BaseRent > 0) { rooms++; if (r.Occupancy == OccupancyState.Occupied) let++; } }
                    report.Append("  tree done day ").Append(full.TreeDoneDay).Append(", upper done day ").Append(full.UpperDoneDay).Append(", waiting: ").Append(string.Join("; ", waiting)).Append('\n');
                    report.Append("  rooms ").Append(rooms).Append(" let ").Append(let).Append(", cash ").Append(sim.State.Economy.Balance / 1000000).Append("M, net/day in the last two 20 days:");
                    for (int d = 80; d < 120; d += 20) report.Append(' ').Append(NetOver(sim, d, d + 20) / 20 / 1000).Append('k');
                    long[] sum = new long[(int)LedgerCategory.Count];
                    foreach (LedgerDay d in sim.State.Economy.LedgerDays) if (d.Day >= 100) for (int c = 0; c < sum.Length; c++) sum[c] += d.Amounts[c];
                    report.Append("\n  last 20 days per day:");
                    for (int c = 0; c < sum.Length; c++) if (sum[c] != 0) report.Append(' ').Append((LedgerCategory)c).Append(' ').Append(sum[c] / 20 / 1000).Append('k');
                    report.Append("\n  programmes:");
                    foreach (ProgrammeLevel level in sim.State.Research.Programmes) report.Append(' ').Append(level.TechId).Append(' ').Append(level.Level);
                    report.Append("\n  research/day ").Append(sim.State.Research.PerDay.ToString("0")).Append(" points held ").Append(sim.State.Research.Points.ToString("0")).Append(", solvency ").Append(sim.State.Economy.Solvency.Status)
                          .Append(", demand R ").Append(sim.State.Demand.Residential.ToString("0.00")).Append(" C ").Append(sim.State.Demand.Commercial.ToString("0.00")).Append(" W ").Append(sim.State.Demand.Workplace.ToString("0.00"))
                          .Append(", visitors entered ").Append(sim.State.Visitors.EnteredYesterday).Append('\n');
                    StressTests.AssertSane(sim);
                }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }
        /// <summary>One change at a time to the same full tower on day 40, each left forty days with nothing built: a focus, a policy, a room taken away.</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureTheChoicesOnAFullTower()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
            {
                Full full = GrowFull(seed, 40, 1, true, null);
                string save = SaveCodec.Save(full.Grown.Sim, "0.4.0", "t", "");
                report.Append("Seed ").Append(seed).Append(":\n");
                var names = new List<string> { "nothing", "focus Construction", "focus Software", "focus Laboratory", "no school", "no university", "no typed homes bonus rooms (apartments instead)" };
                for (int k = 0; k < PolicyKinds.Count; k++) names.Add("policy " + (PolicyKind)k);
                for (int v = 0; v < names.Count; v++)
                {
                    if (v == 6) continue;
                    TowerSim sim; SaveHeader header; string error;
                    Assert.IsTrue(SaveCodec.TryLoad(save, TestBlueprints.Build(), out sim, out header, out error), error);
                    if (v == 1) TestTower.Do(sim, Command.SetFocus(SectorKind.Construction));
                    if (v == 2) TestTower.Do(sim, Command.SetFocus(SectorKind.Software));
                    if (v == 3) TestTower.Do(sim, Command.SetFocus(SectorKind.Laboratory));
                    if (v == 4 || v == 5)
                        foreach (RoomState r in new List<RoomState>(sim.State.Rooms))
                            if (r.Def.Id == (v == 4 ? TestBlueprints.School : TestBlueprints.University)) TestTower.Do(sim, Command.Demolish(r.Column, 0, r.Floor, r.Width, 1));
                    if (v >= 7) TestTower.Do(sim, Command.SetPolicy((PolicyKind)(v - 7), true));
                    long start = sim.State.Economy.Balance;
                    TestTower.Run(sim, 40 * GameClock.TicksPerDay);
                    long[] sum = new long[(int)LedgerCategory.Count];
                    int n = 0;
                    foreach (LedgerDay d in sim.State.Economy.LedgerDays) if (d.Day >= 60) { n++; for (int c = 0; c < sum.Length; c++) sum[c] += d.Amounts[c]; }
                    int let = 0; foreach (RoomState r in sim.State.Rooms) if (r.Def.BaseRent > 0 && r.Occupancy == OccupancyState.Occupied) let++;
                    report.Append("  ").Append(names[v].PadRight(22)).Append(" net/day ").Append((sim.State.Economy.Balance - start) / 40 / 1000).Append("k, last 20 days rent ").Append(sum[(int)LedgerCategory.Rent] / Math.Max(1, n) / 1000)
                          .Append("k levy ").Append(sum[(int)LedgerCategory.BusinessLevy] / Math.Max(1, n) / 1000).Append("k upkeep ").Append(sum[(int)LedgerCategory.Upkeep] / Math.Max(1, n) / 1000)
                          .Append("k policies ").Append(sum[(int)LedgerCategory.Policies] / Math.Max(1, n) / 1000).Append("k, let ").Append(let).Append(", research/day ").Append(sim.State.Research.PerDay.ToString("0")).Append('\n');
                    StressTests.AssertSane(sim);
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }
        private static readonly string[] SignatureRooms =
        {
            TestBlueprints.ElevatedRail, TestBlueprints.Skybridge, TestBlueprints.DockingPort, TestBlueprints.AirTaxiDeck, TestBlueprints.School, TestBlueprints.University,
            TestBlueprints.CrewQuarters, TestBlueprints.Studio, TestBlueprints.Suite, TestBlueprints.Residence, TestBlueprints.Laboratory, TestBlueprints.SkyLobby,
        };

        private static TowerSim Copy(string save)
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(save, TestBlueprints.Build(), out sim, out header, out error), error);
            return sim;
        }

        private static long NetOfDaysLeftAlone(TowerSim sim, int days)
        {
            long start = sim.State.Economy.Balance;
            TestTower.Run(sim, days * GameClock.TicksPerDay);
            return (sim.State.Economy.Balance - start) / days;
        }

        // Unity's test runner plays these towers far more slowly than the headless one, so the grown tower is built once and
        // shared as a save, and the two tests that use it are given longer than the runner's three minutes.
        private static string _fullSave;
        private static int _fullTreeDay, _fullUpperDay;

        private static string FullSave()
        {
            if (_fullSave == null)
            {
                Full full = GrowFull(7, 40, 1, true, null);
                StressTests.AssertSane(full.Grown.Sim);
                _fullTreeDay = full.TreeDoneDay; _fullUpperDay = full.UpperDoneDay;
                _fullSave = SaveCodec.Save(full.Grown.Sim, "0.4.0", "t", "");
            }
            return _fullSave;
        }

        /// <summary>
        /// Roadmap M4, first exit criterion: a sandbox run from an empty site reaches the end of the tree and builds every signature room
        /// with nothing but the money the tower earned, and a full tower then left alone earns no faster as time goes on.
        /// </summary>
        [Test, Timeout(600000)]
        public void AResearchGameFromAnEmptyPlotReachesTheEndOfTheTreeAndThenEarnsNoFasterLeftAlone()
        {
            TowerSim sim = Copy(FullSave());
            Assert.GreaterOrEqual(_fullTreeDay, 15, "The tree is not over in the first two weeks.");
            Assert.LessOrEqual(_fullTreeDay, 40, "And a player who builds laboratories finishes it: every node was researched.");
            Assert.GreaterOrEqual(_fullUpperDay, 0, "Every room of the upper tower was built from the tower's own money.");
            foreach (string id in SignatureRooms) Assert.IsTrue(Has(sim, id), "The tower has a " + id);
            Assert.AreEqual(SolvencyStatus.Solvent, sim.State.Economy.Solvency.Status);
            Assert.AreEqual(0, sim.State.Economy.Solvency.Loan, "No loan was needed.");
            StressTests.AssertSane(sim);

            long first = NetOfDaysLeftAlone(sim, 15), second = NetOfDaysLeftAlone(sim, 15);
            Assert.Greater(second, 0, "It stays profitable.");
            Assert.LessOrEqual(second, first + first / 50, "No snowball: with nothing built, the second fortnight earns no more than the first (wear takes a little each day). First " + first + ", second " + second);
            StressTests.AssertSane(sim);
        }

        /// <summary>The owner's ruling of 25 December 2026: unlocks only add in the first ten days. A tower that starts on research is as far on by day 10 as one with everything open.</summary>
        [Test]
        public void StartingOnResearchDoesNotSlowTheFirstTenDays()
        {
            TuningMeasurement.Grown open = TuningMeasurement.Grow(7, 10, true, null, false, false), research = TuningMeasurement.Grow(7, 10, true, null, false, true);
            int a = open.Homes + open.Offices + open.Shops, b = research.Homes + research.Offices + research.Shops;
            Assert.Greater(a, 80, "The opening still builds a tower worth the name: " + a + " rooms on day 10.");
            Assert.GreaterOrEqual(b, a - 3, "Research start " + b + " rooms on day 10, everything open " + a + ".");
        }

        /// <summary>
        /// The first guesses that stacked up in milestone 4, tried one at a time on the same full tower: none of them is free money.
        /// More skybridges do not out-earn one, and the training grant is a cost on a tower whose jobs are already well filled.
        /// </summary>
        [Test, Timeout(600000)]
        public void OnAFullTowerMoreSkybridgesAndTheTrainingGrantAreNotFreeMoney()
        {
            string save = FullSave();
            long plain = NetOfDaysLeftAlone(Copy(save), 12);

            TowerSim more = Copy(save);
            int placed = 0;
            // Each bridge needs an end of a floor to itself (Formulas.md 80), so the two more go on the floors above the first.
            for (int f = TuningMeasurement.TopFloor + 2; f <= TuningMeasurement.TopFloor + 5 && placed < 2; f++)
                for (int c = 2; c < TuningMeasurement.Width + 6; c++)
                    if (TuningMeasurement.Try(more, Command.PlaceRoom(TestBlueprints.Skybridge, c, 0, f))) { placed++; break; }
            Assert.AreEqual(2, placed, "Two more skybridges fit at the ends of the floors above.");
            long start = more.State.Economy.Balance;
            TestTower.Run(more, 12 * GameClock.TicksPerDay);
            long withMore = (more.State.Economy.Balance - start) / 12;
            Assert.LessOrEqual(withMore, plain + plain / 50, "Three skybridges earn no more than one on the same tower (within 2%): " + withMore + " against " + plain);

            TowerSim grant = Copy(save);
            TestTower.Do(grant, Command.SetPolicy(PolicyKind.TrainingGrant, true));
            long withGrant = NetOfDaysLeftAlone(grant, 12);
            Assert.Less(withGrant, plain, "The training grant costs more than it brings where the jobs are already filled: " + withGrant + " against " + plain);
            Assert.Greater(withGrant, plain - plain / 20, "And it is a cost, not a trap: within 5% of the same tower without it.");
        }

        private const string ReferenceSave = "M4ResearchTower.sav";

        /// <summary>
        /// Writes the milestone 4 reference save: a research game grown from an empty plot on the shipped numbers, seed 7, with the
        /// upper tower of milestone 4 built from its own money, at midday on day 41. Run by hand, once, never as part of the suite:
        /// dotnet test Tools/Headless/Game.Tests --filter WriteTheMilestoneFourReferenceSave
        /// </summary>
        [Test, Explicit]
        public void WriteTheMilestoneFourReferenceSave()
        {
            Full full = GrowFull(7, 40, 1, true, null);
            TestTower.Do(full.Grown.Sim, Command.SetFocus(SectorKind.Laboratory));
            TestTower.Do(full.Grown.Sim, Command.SetPolicy(PolicyKind.Recycling, true));
            TestTower.Run(full.Grown.Sim, 12 * GameClock.TicksPerHour - 6);
            string folder = StressTests.ReferenceFolder();
            Assert.IsNotNull(folder);
            SaveCodec.WriteFile(System.IO.Path.Combine(folder, ReferenceSave), SaveCodec.Save(full.Grown.Sim, "0.4.0", "Milestone 4 research tower", "2026-12-25T00:00:00Z"));
        }

        [Test]
        public void TheMilestoneFourReferenceSaveStillLoadsAndRuns()
        {
            string folder = StressTests.ReferenceFolder();
            Assert.IsNotNull(folder, "Assets/Scripts/Tests/ReferenceSaves was not found.");
            string path = System.IO.Path.Combine(folder, ReferenceSave);
            Assert.IsTrue(System.IO.File.Exists(path), path + " is missing.");
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(32, header.SaveFormatVersion, "The reference save is the format 32 fixture.");
            Assert.AreEqual(40, sim.CurrentDay);
            foreach (string id in SignatureRooms) Assert.IsTrue(Has(sim, id), "The tower has a " + id);
            // Standing programmes (Formulas.md 68) and the owner's rooms (Formulas.md 70) came after this save; it holds none of them.
            foreach (TechNodeDef node in sim.Blueprints.Tech) if (node.Programme == ProgrammeKind.None && !Later(node.Id)) Assert.IsTrue(sim.IsUnlocked(node.Id), node.Id + " is researched.");
            Assert.AreEqual(SectorKind.Laboratory, sim.State.Economy.Focus.Sector);
            Assert.IsTrue(sim.PolicyOn(PolicyKind.Recycling));
            Assert.Greater(sim.State.Research.Earned, 0.0);
            long before = sim.State.Economy.Balance;
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            StressTests.AssertSane(sim);
            Assert.Greater(sim.State.Economy.Balance, before, "It still earns.");
        }
        /// <summary>The weak spots found at the close of milestone 4, on the same full tower: where cluster bonuses land, and what a focus, the university and rent control are worth over forty days.</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureTheWeakSpots()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
            {
                Full full = GrowFull(seed, 40, 1, true, null);
                TowerSim g = full.Grown.Sim;
                string save = SaveCodec.Save(g, "0.4.0", "t", "");
                report.Append("Seed ").Append(seed).Append(":\n");
                for (int part = 0; part < 2; part++)
                {
                    float near = 0f, local = 0f, study = 0f, tier = 0f; int homes = 0, works = 0, labs = 0;
                    var nears = new List<float>(); var locals = new List<float>();
                    foreach (RoomState r in g.State.Rooms)
                    {
                        if (r.Occupancy != OccupancyState.Occupied || (r.Floor >= TuningMeasurement.TopFloor) != (part == 1)) continue;
                        if (r.Def.Category == RoomCategory.Residential) { homes++; near += r.NearWorkShare; nears.Add(r.NearWorkShare); tier += r.Tier; }
                        if (r.Def.RevenuePerStaff > 0 && r.Def.WorkerType != WorkerType.General && r.Headcount > 0) { works++; float sh = r.LocalStaff / r.Headcount; local += sh; locals.Add(sh); }
                        if (r.Def.ResearchPerStaff > 0f) { labs++; study += r.StudyGain; }
                    }
                    nears.Sort(); locals.Sort();
                    report.Append(part == 0 ? "  bot floors: " : "  planned floors: ").Append(homes).Append(" homes, near-work share mean ").Append((near / Math.Max(1, homes)).ToString("0.000"))
                          .Append(" max ").Append((nears.Count > 0 ? nears[nears.Count - 1] : 0f).ToString("0.000")).Append(" tier ").Append((tier / Math.Max(1, homes)).ToString("0.0"))
                          .Append("; ").Append(works).Append(" skilled workplaces, local staff per job mean ").Append((local / Math.Max(1, works)).ToString("0.000"))
                          .Append(" median ").Append((locals.Count > 0 ? locals[locals.Count / 2] : 0f).ToString("0.000")).Append(" max ").Append((locals.Count > 0 ? locals[locals.Count - 1] : 0f).ToString("0.000"))
                          .Append("; ").Append(labs).Append(" labs, study gain mean ").Append((study / Math.Max(1, labs)).ToString("0.000")).Append('\n');
                }
                string[] names = { "nothing", "no university", "focus Laboratory", "focus Construction", "focus Software", "rent control" };
                for (int v = 0; v < names.Length; v++)
                {
                    TowerSim sim = Copy(save);
                    if (v == 1)
                        foreach (RoomState r in new List<RoomState>(sim.State.Rooms))
                            if (r.Def.Id == TestBlueprints.University) TestTower.Do(sim, Command.Demolish(r.Column, 0, r.Floor, r.Width, 1));
                    if (v == 2) TestTower.Do(sim, Command.SetFocus(SectorKind.Laboratory));
                    if (v == 3) TestTower.Do(sim, Command.SetFocus(SectorKind.Construction));
                    if (v == 4) TestTower.Do(sim, Command.SetFocus(SectorKind.Software));
                    if (v == 5) TestTower.Do(sim, Command.SetPolicy(PolicyKind.RentControl, true));
                    long start = sim.State.Economy.Balance; double earned = sim.State.Research.Earned;
                    TestTower.Run(sim, 40 * GameClock.TicksPerDay);
                    float sat = 0f; int homes = 0, tiers = 0;
                    foreach (RoomState r in sim.State.Rooms) if (r.Def.Category == RoomCategory.Residential && r.Occupancy == OccupancyState.Occupied) { homes++; sat += r.Satisfaction; tiers += r.Tier; }
                    report.Append("  ").Append(names[v].PadRight(20)).Append(" net/day ").Append((sim.State.Economy.Balance - start) / 40 / 1000).Append("k, research/day ").Append(((sim.State.Research.Earned - earned) / 40).ToString("0.0"))
                          .Append(", demand R ").Append(sim.State.Demand.Residential.ToString("0.00")).Append(", home satisfaction ").Append((sat / Math.Max(1, homes)).ToString("0.000")).Append(" tier sum ").Append(tiers).Append('\n');
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }
    }
}
