using System;
using System.Collections.Generic;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The measured runs behind the milestone 3 tuning pass (Formulas.md 38): a tower grown from nothing by a player who builds
    /// what demand asks for, and the sample towers left alone. Measurements, not checks (Explicit).
    /// </summary>
    public sealed class TuningMeasurement
    {
        internal sealed class Grown
        {
            public TowerSim Sim;
            public int Floor, Slot = 2, Elevator, Homes, Offices, Shops, Others;
            public int OfficeTurn, ShopTurn;
            public bool Dock, Store, Bay, Sanitation;
            /// <summary>Buys every unit of goods outside: no growing bay and no sanitation room.</summary>
            public bool ImportOnly;
            public float[] Credit = new float[3];
            public int Pending;
        }

        internal const int Width = 46, PerFloor = 11, TopFloor = 14;
        private static readonly string[] OfficeKinds = { TestBlueprints.Office, TestBlueprints.Construction, TestBlueprints.CivilEngineering, TestBlueprints.SoftwareSystems, TestBlueprints.Office, TestBlueprints.Marketing, TestBlueprints.Laboratory, TestBlueprints.MedicalDevices, TestBlueprints.Automotive };
        private static readonly string[] ShopKinds = { TestBlueprints.FoodCounter, TestBlueprints.Provisions, TestBlueprints.Lounge, TestBlueprints.Pharmacy };

        internal static Grown Start(ulong seed, bool researchStart = false)
        {
            SimSettings settings = SimSettings.Default(seed);
            settings.ResearchStart = researchStart;
            var g = new Grown { Sim = new TowerSim(TestBlueprints.Build(), settings) };
            TowerSim sim = g.Sim;
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, Width, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0, 0, 8));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 1, Width, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 0, 0, 0, 1, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 1, 0, 0, 1));
            g.Elevator = sim.State.Transports[0].Id;
            return g;
        }

        /// <summary>Adds one more floor above the grown tower, reached by its elevator and stairs, and returns its number. For tests that add rooms without displacing any.</summary>
        internal static int AddTopFloor(Grown g)
        {
            TestTower.Do(g.Sim, Command.PlaceFloor(0, 0, TopFloor, Width, 1));
            TestTower.Do(g.Sim, Command.ExtendTransport(g.Elevator, TopFloor));
            TestTower.Do(g.Sim, Command.PlaceTransport(TestBlueprints.Stairs, 1, 0, TopFloor - 1, TopFloor));
            return TopFloor;
        }

        internal static bool Try(TowerSim sim, Command c)
        {
            if (sim.Validate(c) != RejectReason.None) return false;
            sim.Enqueue(c); sim.ApplyPendingCommands();
            return true;
        }

        /// <summary>A player on research: every node of the tree as soon as the tower can, and once the tree is done, the standing programmes level by level (Formulas.md 68).</summary>
        internal static void ResearchWhatItCan(TowerSim sim)
        {
            bool treeDone = true;
            foreach (TechNodeDef node in sim.Blueprints.Tech)
            {
                if (node.Programme != ProgrammeKind.None || sim.IsUnlocked(node.Id)) continue;
                if (!Try(sim, Command.Research(node.Id))) treeDone = false;
            }
            if (!treeDone) return;
            foreach (TechNodeDef node in sim.Blueprints.Tech)
                if (node.Programme != ProgrammeKind.None) Try(sim, Command.Research(node.Id));
        }

        /// <summary>One hour's building: whatever demand asks for most, as long as the money lasts. Shops in turn of kind, offices in turn of sector.</summary>
        internal static void BuildHour(Grown g, bool goodsRooms)
        {
            TowerSim sim = g.Sim;
            // A player on research buys each node as soon as the tower can (Formulas.md 54).
            ResearchWhatItCan(sim);
            for (int tries = 0; tries < 40; tries++)
            {
                if (g.Slot >= PerFloor)
                {
                    if (g.Floor + 1 >= TopFloor) return;
                    int up = g.Floor + 1;
                    if (up > 1)
                    {
                        if (sim.State.Economy.Balance < 3000000) return;
                        Try(sim, Command.PlaceFloor(0, 0, up, Width, 1));
                        Try(sim, Command.ExtendTransport(g.Elevator, up));
                        Try(sim, Command.PlaceTransport(TestBlueprints.Stairs, 1, 0, up - 1, up));
                        if (up % 3 == 0) Try(sim, Command.AddTransportCars(g.Elevator, 1));
                    }
                    g.Floor = up; g.Slot = 0;
                }
                DemandState d = sim.State.Demand;
                string blueprint;
                int kind;
                if (goodsRooms && g.Floor == 0 && !g.Dock && g.Shops >= 4) { blueprint = TestBlueprints.LoadingDock; kind = 3; }
                else if (goodsRooms && !g.ImportOnly && !g.Bay && g.Shops >= 8 && sim.IsUnlocked(TestBlueprints.UnlockGrowing)) { blueprint = TestBlueprints.Hydroponics; kind = 4; }
                else if (goodsRooms && !g.Store && g.Shops >= 6 && g.Floor >= 3) { blueprint = TestBlueprints.Storage; kind = 5; }
                else if (goodsRooms && !g.ImportOnly && !g.Sanitation && g.Bay && g.Store) { blueprint = TestBlueprints.Sanitation; kind = 7; }
                else if (Short(sim, 0)) { blueprint = TestBlueprints.PowerPlant; kind = 6; }
                else if (Short(sim, 1)) { blueprint = TestBlueprints.WaterPlant; kind = 6; }
                else
                {
                    // A mix in step with demand: each kind earns credit at its demand and the one with most credit is built next.
                    if (g.Credit[0] < 1f && g.Credit[1] < 1f && g.Credit[2] < 1f)
                    {
                        g.Credit[0] += Math.Max(0f, d.Residential); g.Credit[1] += Math.Max(0f, d.Workplace); g.Credit[2] += Math.Max(0f, d.Commercial) * 0.5f;
                    }
                    kind = g.Credit[0] >= g.Credit[1] && g.Credit[0] >= g.Credit[2] ? 0 : g.Credit[1] >= g.Credit[2] ? 1 : 2;
                    if (g.Credit[kind] < 1f) { if (d.Residential <= 0.05f && d.Workplace <= 0.05f && d.Commercial <= 0.05f) return; continue; }
                    g.Pending = kind;
                    blueprint = kind == 0 ? TestBlueprints.Apartment : kind == 1 ? OfficeKinds[g.OfficeTurn % OfficeKinds.Length] : ShopKinds[g.ShopTurn % ShopKinds.Length];
                }
                int column = (g.Floor == 0 ? 10 : 2) + g.Slot * 4;
                if (column + 5 > Width) { g.Slot = PerFloor; continue; }
                Command place = Command.PlaceRoom(blueprint, column, 0, g.Floor);
                RejectReason reason = sim.Validate(place);
                if (reason == RejectReason.InsufficientFunds) return;
                if (reason == RejectReason.Locked)
                {
                    // Not researched yet: the next kind in turn takes the slot instead.
                    if (kind == 1) { g.OfficeTurn++; continue; }
                    if (kind == 2) { g.ShopTurn++; continue; }
                }
                if (reason != RejectReason.None)
                {
                    if (kind == 3) { g.Dock = true; continue; }
                    if (kind == 4) { g.Bay = true; continue; }
                    if (kind == 7) { g.Sanitation = true; continue; }
                    g.Slot++; continue;
                }
                sim.Enqueue(place); sim.ApplyPendingCommands();
                g.Slot += blueprint == TestBlueprints.LoadingDock || blueprint == TestBlueprints.Hydroponics ? 2 : 1;
                if (kind <= 2) g.Credit[kind] -= 1f;
                if (kind == 0) g.Homes++; else if (kind == 1) { g.Offices++; g.OfficeTurn++; } else if (kind == 2) { g.Shops++; g.ShopTurn++; }
                else { g.Others++; if (kind == 3) g.Dock = true; else if (kind == 4) g.Bay = true; else if (kind == 7) g.Sanitation = true; else if (kind == 5) g.Store = true; }
            }
        }

        /// <summary>A sensible player adds a plant room when nine tenths of a supply is in use.</summary>
        private static bool Short(TowerSim sim, int k)
        {
            UtilityState u = sim.State.Economy.Utilities;
            float supply = (k == 0 ? sim.Balance.MainsPower : sim.Balance.MainsWater) + u.Grant[k], demand = 0f;
            foreach (RoomState r in sim.State.Rooms)
            {
                supply += k == 0 ? r.Def.PowerSupply : r.Def.WaterSupply;
                demand += k == 0 ? r.Def.PowerDemand : r.Def.WaterDemand;
            }
            return demand > 0.9f * supply;
        }

        internal static long Line(TowerSim sim, int day, LedgerCategory c)
        {
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) if (d.Day == day) return d.Amounts[(int)c];
            return 0;
        }

        internal static long Net(TowerSim sim, int day, bool withConstruction)
        {
            foreach (LedgerDay d in sim.State.Economy.LedgerDays)
                if (d.Day == day)
                {
                    long n = 0;
                    for (int i = 0; i < d.Amounts.Length; i++) if (withConstruction || i != (int)LedgerCategory.Construction) n += d.Amounts[i];
                    return n;
                }
            return 0;
        }

        internal static string Row(Grown g, int day)
        {
            TowerSim sim = g.Sim;
            DemandState d = sim.State.Demand;
            int let = 0, rentable = 0, offices = 0, emptyShelves = 0, shops = 0; float margin = 0f, unhired = 0f, sat = 0f, custom = 0f; int people = 0, shedding = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.Def.BaseRent <= 0) continue;
                rentable++;
                if (r.Occupancy != OccupancyState.Occupied) continue;
                let++; sat += r.Satisfaction; people += r.OccupantCount;
                if (r.Def.RevenuePerStaff > 0 && r.Business.Valid) { offices++; margin += r.Business.FullMargin; unhired += r.Unhired; if (r.Unhired > 0.05f) shedding++; }
                if (r.Def.GoodsPerVisit > 0f) { shops++; custom += (float)r.VisitsYesterday / Math.Max(1, r.Def.ExpectedVisitsPerDay); if (r.StockFactor(sim.Balance) < 0.5f) emptyShelves++; }
            }
            int y = day - 1;
            return "day " + day.ToString().PadLeft(3) + ": cash " + (sim.State.Economy.Balance / 1000000.0).ToString("0.0").PadLeft(6) + "M, rooms " + rentable.ToString().PadLeft(3) + " (H" + g.Homes + " O" + g.Offices + " S" + g.Shops + "), let " + let
                 + ", people " + people + ", income/day " + (Net(sim, y, false) / 1000.0).ToString("0") + "k (rent " + (Line(sim, y, LedgerCategory.Rent) / 1000.0).ToString("0") + "k levy " + (Line(sim, y, LedgerCategory.BusinessLevy) / 1000.0).ToString("0") + "k goods " + (Line(sim, y, LedgerCategory.GoodsSales) / 1000.0).ToString("0") + "k)"
                 + ", R " + d.Residential.ToString("0.00") + " C " + d.Commercial.ToString("0.00") + " W " + d.Workplace.ToString("0.00")
                 + ", office margin " + (offices > 0 ? margin / offices : 0f).ToString("0.00") + " unhired " + (offices > 0 ? unhired / offices : 0f).ToString("0.00")
                 + " short-staffed " + shedding + "/" + offices + ", sat " + (let > 0 ? sat / let : 0f).ToString("0.00") + ", custom " + (shops > 0 ? custom / shops : 0f).ToString("0.00") + ", thin shelves " + emptyShelves + "/" + shops + ", cycle " + sim.State.Economy.Outside.Cycle.ToString("0.00")
                 + ", power " + sim.State.Economy.Utilities.Demand[0].ToString("0") + "/" + sim.State.Economy.Utilities.Supply[0].ToString("0") + " water " + sim.State.Economy.Utilities.Demand[1].ToString("0") + "/" + sim.State.Economy.Utilities.Supply[1].ToString("0") + " met " + Math.Min(sim.State.Economy.Utilities.Ratio[0], sim.State.Economy.Utilities.Ratio[1]).ToString("0.00");
        }

        internal static Grown Grow(ulong seed, int days, bool goodsRooms, StringBuilder report, bool importOnly = false, bool researchStart = false, bool incidents = true)
        {
            Grown g = Start(seed, researchStart);
            // A test that compares two towers to the ripple takes the chance of a fire in one of them out (Formulas.md 83).
            if (!incidents) g.Sim.Balance.IncidentStartDay = -1;
            g.ImportOnly = importOnly;
            for (int day = 0; day < days; day++)
            {
                for (int tick = 0; tick < GameClock.TicksPerDay; tick++)
                {
                    if (tick % GameClock.TicksPerHour == 0) BuildHour(g, goodsRooms);
                    g.Sim.Tick();
                }
                int n = day + 1;
                if (report != null && (n == 1 || n == 3 || n == 6 || n == 10 || n == 20 || n == 25 || n == 30 || n == 60)) report.Append("  ").Append(Row(g, n)).Append('\n');
            }
            StressTests.AssertSane(g.Sim);
            return g;
        }

        /// <summary>Each policy switched on in a copy of the same grown tower and left for twenty days with nothing built (Formulas.md 55).</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureThePolicies()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
            {
                Grown g = Grow(seed, 20, true, null);
                string save = Game.Simulation.Save.SaveCodec.Save(g.Sim, "0.1.0", "t", "");
                report.Append("Seed ").Append(seed).Append(", ").Append(g.Sim.State.Rooms.Count).Append(" rooms:\n");
                for (int k = -1; k < PolicyKinds.Count; k++)
                {
                    TowerSim sim; Game.Simulation.Save.SaveHeader header; string error;
                    Assert.IsTrue(Game.Simulation.Save.SaveCodec.TryLoad(save, TestBlueprints.Build(), out sim, out header, out error), error);
                    if (k >= 0) TestTower.Do(sim, Command.SetPolicy((PolicyKind)k, true));
                    long start = sim.State.Economy.Balance;
                    TestTower.Run(sim, 20 * GameClock.TicksPerDay);
                    long[] sum = new long[(int)LedgerCategory.Count];
                    foreach (LedgerDay d in sim.State.Economy.LedgerDays) for (int c = 0; c < sum.Length; c++) sum[c] += d.Amounts[c];
                    int let = 0; foreach (RoomState r in sim.State.Rooms) if (r.Occupancy == OccupancyState.Occupied) let++;
                    DemandState dm = sim.State.Demand;
                    report.Append("  ").Append(k < 0 ? "none" : ((PolicyKind)k).ToString()).Append(": net/day ").Append(((sim.State.Economy.Balance - start) / 20 / 1000).ToString()).Append("k")
                          .Append(", policy cost/day ").Append(k < 0 ? 0 : sim.State.Economy.PolicyCost[k] / 1000).Append("k")
                          .Append(", let ").Append(let).Append(", demand R ").Append(dm.Residential.ToString("0.00")).Append(" W ").Append(dm.Workplace.ToString("0.00"))
                          .Append(", filled by outside ").Append(dm.Labour.FilledByOutside.ToString("0")).Append(" vacant ").Append(dm.Labour.Vacant.ToString("0")).Append(" work outside ").Append(dm.Labour.WorkOutside.ToString("0")).Append(" unemployed ").Append(dm.Labour.Unemployed.ToString("0"))
                          .Append(", research/day ").Append(sim.State.Research.PerDay.ToString("0"))
                          .Append(", waste fee/day ").Append((-sum[(int)LedgerCategory.WasteDisposal] / Math.Max(1, sim.State.Economy.LedgerDays.Count) / 1000).ToString()).Append("k")
                          .Append(", levy last day ").Append((Last(sim, LedgerCategory.BusinessLevy) / 1000).ToString()).Append("k\n");
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        /// <summary>Each sector the grown tower has, chosen as its focus in a copy and kept forty days with nothing built, beside no focus and a focus changed half way (Formulas.md 56).</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureTheSectorFocus()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
            {
                Grown g = Grow(seed, 20, true, null);
                string save = Game.Simulation.Save.SaveCodec.Save(g.Sim, "0.1.0", "t", "");
                int[] offices = new int[10];
                foreach (RoomState r in g.Sim.State.Rooms) offices[(int)r.Def.Sector]++;
                report.Append("Seed ").Append(seed).Append(", ").Append(g.Sim.State.Rooms.Count).Append(" rooms:\n");
                for (int k = 0; k <= 9; k++)
                {
                    if (k >= 1 && k <= 8 && offices[k] == 0) continue;
                    TowerSim sim; Game.Simulation.Save.SaveHeader header; string error;
                    Assert.IsTrue(Game.Simulation.Save.SaveCodec.TryLoad(save, TestBlueprints.Build(), out sim, out header, out error), error);
                    SectorKind first = k == 9 ? SectorKind.Software : (SectorKind)k;
                    if (k > 0) TestTower.Do(sim, Command.SetFocus(first));
                    long start = sim.State.Economy.Balance;
                    TestTower.Run(sim, 20 * GameClock.TicksPerDay);
                    if (k == 9) TestTower.Do(sim, Command.SetFocus(SectorKind.Construction));
                    TestTower.Run(sim, 20 * GameClock.TicksPerDay);
                    int staff = 0; foreach (RoomState r in sim.State.Rooms) if (r.Business.Valid && r.Def.Sector == first) staff += (int)r.Business.Staffed;
                    report.Append("  ").Append(k == 0 ? "no focus" : k == 9 ? "software then construction at day 20" : first + " (" + offices[k] + " offices, " + staff + " staff)")
                          .Append(": net/day ").Append(((sim.State.Economy.Balance - start) / 40 / 1000).ToString()).Append("k")
                          .Append(", levy last day ").Append((Last(sim, LedgerCategory.BusinessLevy) / 1000).ToString()).Append("k")
                          .Append(", bonus ").Append(sim.FocusBonus.ToString("0.000")).Append(", demand W ").Append(sim.State.Demand.Workplace.ToString("0.00")).Append("\n");
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        /// <summary>A transit station added to the same grown tower, with and without free transit, beside the tower without one (Formulas.md 57).</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureTheTransitStation()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
                foreach (int grownDays in new[] { 6, 20 })
                {
                    Grown g = Grow(seed, grownDays, true, null);
                    string save = Game.Simulation.Save.SaveCodec.Save(g.Sim, "0.1.0", "t", "");
                    report.Append("Seed ").Append(seed).Append(", grown ").Append(grownDays).Append(" days, ").Append(g.Sim.State.Rooms.Count).Append(" rooms:\n");
                    for (int k = 0; k < 3; k++)
                    {
                        TowerSim sim; Game.Simulation.Save.SaveHeader header; string error;
                        Assert.IsTrue(Game.Simulation.Save.SaveCodec.TryLoad(save, TestBlueprints.Build(), out sim, out header, out error), error);
                        sim.State.Economy.Balance += 100000000;
                        bool placed = false;
                        if (k > 0)
                        {
                            // The first free stretch of ground floor, or new ground laid past the end of the tower.
                            for (int c = 0; c < 400 && !placed; c++)
                            {
                                sim.Enqueue(Command.PlaceFloor(c, 0, 0, 16, 1)); sim.Tick();
                                if (sim.Validate(Command.PlaceRoom(TestBlueprints.TransitStation, c, 0, 0)) == RejectReason.None) { TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.TransitStation, c, 0, 0)); placed = true; }
                            }
                            if (k == 2) TestTower.Do(sim, Command.SetPolicy(PolicyKind.FreeTransit, true));
                        }
                        long start = sim.State.Economy.Balance;
                        TestTower.Run(sim, 20 * GameClock.TicksPerDay);
                        long fares = 0; foreach (LedgerDay d in sim.State.Economy.LedgerDays) fares += d.Amounts[(int)LedgerCategory.TransitFares];
                        int let = 0; foreach (RoomState r in sim.State.Rooms) if (r.Occupancy == OccupancyState.Occupied) let++;
                        DemandState dm = sim.State.Demand;
                        report.Append("  ").Append(k == 0 ? "no station" : k == 1 ? "station" + (placed ? "" : " (NOT PLACED)") : "station, free transit")
                              .Append(": net/day ").Append(((sim.State.Economy.Balance - start) / 20 / 1000).ToString()).Append("k")
                              .Append(", fares/day ").Append((fares / Math.Max(1, sim.State.Economy.LedgerDays.Count) / 1000).ToString()).Append("k")
                              .Append(", fares given up last day ").Append((sim.State.Economy.PolicyCost[(int)PolicyKind.FreeTransit] / 1000).ToString()).Append("k")
                              .Append(", let ").Append(let).Append(", demand R ").Append(dm.Residential.ToString("0.00")).Append(" C ").Append(dm.Commercial.ToString("0.00")).Append(" W ").Append(dm.Workplace.ToString("0.00"))
                              .Append(", outside supply ").Append(dm.Labour.OutsideSupply.ToString("0")).Append(" filled by outside ").Append(dm.Labour.FilledByOutside.ToString("0")).Append(" vacant ").Append(dm.Labour.Vacant.ToString("0"))
                              .Append(", visitors/day ").Append(sim.State.Visitors.PoolToday.ToString("0")).Append("\n");
                    }
                }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        /// <summary>A docking port on a new top floor of the grown tower, beside the same tower with the empty floor alone (Formulas.md 62).</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureTheDockingPort()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
                foreach (int grownDays in new[] { 20, 30 })
                {
                    report.Append("Seed ").Append(seed).Append(", grown ").Append(grownDays).Append(" days:\n");
                    for (int k = 0; k < 2; k++)
                    {
                        Grown g = Grow(seed, grownDays, true, null);
                        TowerSim sim = g.Sim;
                        sim.State.Economy.Balance += 100000000;
                        int floor = AddTopFloor(g);
                        bool placed = false;
                        if (k == 1)
                            for (int c = 2; c < Width && !placed; c++)
                                if (Try(sim, Command.PlaceRoom(TestBlueprints.DockingPort, c, 0, floor))) placed = true;
                        long start = sim.State.Economy.Balance;
                        TestTower.Run(sim, 20 * GameClock.TicksPerDay);
                        long[] sum = new long[(int)LedgerCategory.Count];
                        int days = 0;
                        foreach (LedgerDay d in sim.State.Economy.LedgerDays) if (d.Day > grownDays) { days++; for (int c = 0; c < sum.Length; c++) sum[c] += d.Amounts[c]; }
                        float highTrip = 0f, lowTrip = 0f; int highN = 0, lowN = 0, let = 0;
                        foreach (RoomState r in sim.State.Rooms)
                        {
                            if (r.Occupancy == OccupancyState.Occupied) let++;
                            if (!r.HasTripStats) continue;
                            if (r.Floor >= 10) { highTrip += r.AvgTripTicks; highN++; } else { lowTrip += r.AvgTripTicks; lowN++; }
                        }
                        DemandState dm = sim.State.Demand;
                        report.Append("  ").Append(k == 0 ? "no port" : "port" + (placed ? "" : " (NOT PLACED)")).Append(", ").Append(sim.State.Rooms.Count).Append(" rooms")
                              .Append(": net/day ").Append(((sim.State.Economy.Balance - start) / 20 / 1000).ToString()).Append("k")
                              .Append(", landing fees/day ").Append((sum[(int)LedgerCategory.TransitFares] / Math.Max(1, days) / 1000).ToString()).Append("k")
                              .Append(", export fees/day ").Append((sum[(int)LedgerCategory.ExportFees] / Math.Max(1, days) / 1000).ToString()).Append("k")
                              .Append(", let ").Append(let)
                              .Append(", trip floors 10+ ").Append((highN > 0 ? highTrip / highN : 0f).ToString("0.0")).Append(" below ").Append((lowN > 0 ? lowTrip / lowN : 0f).ToString("0.0"))
                              .Append(", demand W ").Append(dm.Workplace.ToString("0.00")).Append(" C ").Append(dm.Commercial.ToString("0.00"))
                              .Append(", visitors/day ").Append(sim.State.Visitors.PoolToday.ToString("0")).Append("\n");
                    }
                }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        /// <summary>
        /// An elevated rail station, then an air taxi deck, on a new top floor of the grown tower, beside the same tower with the
        /// empty floor alone (Formulas.md 64). The bot's tower stops at floor 14, so the lowest floor of the deck and the skybridge is set to 14 here only.
        /// </summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureTheMidTowerConnections()
        {
            var report = new StringBuilder();
            string[] rooms = { null, TestBlueprints.ElevatedRail, TestBlueprints.AirTaxiDeck, TestBlueprints.Skybridge };
            foreach (ulong seed in new ulong[] { 7, 11 })
                foreach (int grownDays in new[] { 20, 30 })
                {
                    report.Append("Seed ").Append(seed).Append(", grown ").Append(grownDays).Append(" days:\n");
                    for (int k = 0; k < rooms.Length; k++)
                    {
                        Grown g = Grow(seed, grownDays, true, null);
                        TowerSim sim = g.Sim;
                        sim.State.Economy.Balance += 100000000;
                        int floor = AddTopFloor(g);
                        bool placed = rooms[k] == null;
                        RoomDef low; if (rooms[k] != null && sim.Blueprints.TryGetRoom(rooms[k], out low) && low.MinFloor > floor) low.MinFloor = floor;
                        for (int c = 2; c < Width && !placed; c++)
                            if (Try(sim, Command.PlaceRoom(rooms[k], c, 0, floor))) placed = true;
                        long start = sim.State.Economy.Balance;
                        TestTower.Run(sim, 20 * GameClock.TicksPerDay);
                        long[] sum = new long[(int)LedgerCategory.Count];
                        int days = 0;
                        foreach (LedgerDay d in sim.State.Economy.LedgerDays) if (d.Day > grownDays) { days++; for (int c = 0; c < sum.Length; c++) sum[c] += d.Amounts[c]; }
                        float highTrip = 0f, lowTrip = 0f; int highN = 0, lowN = 0, let = 0;
                        foreach (RoomState r in sim.State.Rooms)
                        {
                            if (r.Occupancy == OccupancyState.Occupied) let++;
                            if (!r.HasTripStats) continue;
                            if (r.Floor >= 10) { highTrip += r.AvgTripTicks; highN++; } else { lowTrip += r.AvgTripTicks; lowN++; }
                        }
                        DemandState dm = sim.State.Demand;
                        report.Append("  ").Append(rooms[k] ?? "nothing").Append(placed ? "" : " (NOT PLACED)").Append(", ").Append(sim.State.Rooms.Count).Append(" rooms")
                              .Append(": net/day ").Append(((sim.State.Economy.Balance - start) / 20 / 1000).ToString()).Append("k")
                              .Append(", fares/day ").Append((sum[(int)LedgerCategory.TransitFares] / Math.Max(1, days) / 1000).ToString()).Append("k")
                              .Append(", levy/day ").Append((sum[(int)LedgerCategory.BusinessLevy] / Math.Max(1, days) / 1000).ToString()).Append("k")
                              .Append(", let ").Append(let)
                              .Append(", trip floors 10+ ").Append((highN > 0 ? highTrip / highN : 0f).ToString("0.0")).Append(" below ").Append((lowN > 0 ? lowTrip / lowN : 0f).ToString("0.0"))
                              .Append(", demand W ").Append(dm.Workplace.ToString("0.00")).Append(" C ").Append(dm.Commercial.ToString("0.00"))
                              .Append(", research/day ").Append(sim.State.Research.PerDay.ToString("0.0"))
                              .Append(", visitors/day ").Append(sim.State.Visitors.PoolToday.ToString("0")).Append(" entered ").Append(sim.State.Visitors.EnteredYesterday)
                              .Append(", rent/day ").Append((sum[(int)LedgerCategory.Rent] / Math.Max(1, days) / 1000).ToString()).Append("k")
                              .Append(", demand R ").Append(dm.Residential.ToString("0.00"));
                        for (int t = 1; t < WorkerTypes.Count; t++)
                            report.Append(", ").Append((WorkerType)t).Append(" out ").Append(dm.Skills[t].Output.ToString("0.00")).Append(" (").Append(dm.Skills[t].Outside.ToString("0")).Append(" outside, ").Append(dm.Skills[t].Jobs.ToString("0")).Append(" jobs)");
                        report.Append("\n");
                    }
                }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        private static long Last(TowerSim sim, LedgerCategory c)
        {
            var days = sim.State.Economy.LedgerDays;
            for (int i = days.Count - 1; i >= 0; i--) if (days[i].Amounts[(int)LedgerCategory.Rent] != 0) return days[i].Amounts[(int)c];
            return 0;
        }

        /// <summary>The same bot on a tower that starts with only the starting rooms and researches the rest (Formulas.md 54), beside one with everything open.</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureATowerThatStartsOnResearch()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
                foreach (bool research in new[] { false, true })
                {
                    report.Append("Seed ").Append(seed).Append(research ? ", starts on research:\n" : ", everything open:\n");
                    Grown g = Grow(seed, 30, true, report, false, research);
                    report.Append("  research: ").Append(g.Sim.State.Research.Earned.ToString("0")).Append(" points earned, unlocked: ").Append(string.Join(", ", g.Sim.State.Unlocked)).Append("\n");
                }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        [Test, Explicit("A measurement, not a check.")]
        public void MeasureATowerGrownFromNothing()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
            {
                report.Append("Grown tower, seed ").Append(seed).Append(", with dock, storage and bay once there are shops:\n");
                Grown g = Grow(seed, 60, true, report);
                GoodsLedger books = g.Sim.State.Economy.Goods;
                report.Append("  goods: bought ").Append(books.Bought.ToString("0")).Append(", made ").Append(books.Made.ToString("0")).Append(", used ").Append(books.Used.ToString("0")).Append(", spoiled ").Append(books.Spoiled.ToString("0")).Append('\n');
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        [Test, Explicit("A measurement, not a check.")]
        public void MeasureHomeDemandInATowerOfHomesOnly()
        {
            var report = new StringBuilder("Homes only, all let, one lobby, demand for homes after 12 days:\n");
            foreach (int homes in new[] { 50, 100, 150, 200, 250, 300, 350, 400 })
            {
                TowerSim sim = TestTower.NewSim();
                TestTower.BuildGround(sim);
                int floors = (homes + 29) / 30, left = homes;
                TestTower.Do(sim, Command.PlaceFloor(TestTower.GroundWidth, 0, 0, 96 - TestTower.GroundWidth, 1));
                for (int f = 1; f <= floors; f++)
                {
                    sim.Enqueue(Command.PlaceFloor(0, 0, f, 96, 1));
                    for (int c = 0; c + 3 <= 96 && left > 0; c += 3)
                    {
                        if (c + 3 > TestTower.ElevatorColumn - 1 && c < TestTower.ElevatorColumn + 2) continue;
                        sim.Enqueue(Command.PlaceRoom(TestBlueprints.Apartment, c, 0, f)); left--;
                    }
                    sim.Tick();
                }
                TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, floors, 5));
                TestTower.OccupyAll(sim);
                TestTower.Run(sim, 12 * GameClock.TicksPerDay);
                int built = 0; foreach (RoomState r in sim.State.Rooms) if (r.Def.Category == RoomCategory.Residential && r.Occupancy == OccupancyState.Occupied) built++;
                report.Append("  ").Append(built).Append(" homes: R ").Append(sim.State.Demand.Residential.ToString("0.00")).Append(" (jobs balance ").Append(sim.State.Demand.Labour.JobsBalance.ToString("0.00")).Append(")\n");
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-homes.txt"), report.ToString());
        }

        [Test, Explicit("A measurement, not a check.")]
        public void MeasureTheSampleTowers()
        {
            var report = new StringBuilder();
            foreach (SampleTower kind in new[] { SampleTower.Small, SampleTower.Large })
            {
                var g = new Grown { Sim = SampleTowers.Build(kind, TestBlueprints.Build(), 7) };
                foreach (RoomState r in g.Sim.State.Rooms)
                {
                    if (r.Def.Category == RoomCategory.Residential) g.Homes++;
                    else if (r.Def.Category == RoomCategory.Workplace) g.Offices++;
                    else if (r.Def.Category == RoomCategory.Commercial) g.Shops++;
                }
                report.Append(SampleTowers.DisplayName(kind)).Append(":\n");
                for (int day = 1; day <= 120; day++)
                {
                    TestTower.Run(g.Sim, GameClock.TicksPerDay);
                    if (day == 3 || day == 10 || day % 30 == 0) report.Append("  ").Append(Row(g, day)).Append('\n');
                }
                GoodsLedger books = g.Sim.State.Economy.Goods;
                report.Append("  goods: bought ").Append(books.Bought.ToString("0")).Append(", used ").Append(books.Used.ToString("0")).Append(", spoiled ").Append(books.Spoiled.ToString("0")).Append('\n');
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        /// <summary>How much nuisance tenants live with, and what it costs their satisfaction.</summary>
        internal static void NoiseRows(TowerSim sim, string name, StringBuilder report)
        {
            sim.Fields.EnsureCurrent();
            report.AppendLine(name);
            foreach (RoomCategory cat in new[] { RoomCategory.Residential, RoomCategory.Workplace, RoomCategory.Commercial })
            {
                int n = 0, any = 0, heavy = 0, unhappy = 0, leaving = 0; float sum = 0f, max = 0f, sat = 0f, satNoisy = 0f; int noisy = 0;
                foreach (RoomState r in sim.State.Rooms)
                {
                    if (r.Def.Category != cat || r.Occupancy == OccupancyState.Vacant) continue;
                    n++; sum += r.NuisanceLoad; if (r.NuisanceLoad > max) max = r.NuisanceLoad;
                    if (r.NuisanceLoad > 0.05f) any++;
                    if (r.NuisanceLoad > 0.3f) { heavy++; satNoisy += r.Satisfaction; noisy++; }
                    sat += r.Satisfaction;
                    if (r.Satisfaction < sim.Balance.RecoverThreshold) unhappy++;
                    if (r.Occupancy == OccupancyState.MovingOut) leaving++;
                }
                if (n == 0) continue;
                report.AppendLine(string.Format("  {0,-12} rooms {1,4}, load mean {2:0.00} max {3:0.00}, over 0.05: {4,4}, over 0.3: {5,4}, satisfaction mean {6:0.00}, of the over-0.3 rooms {7:0.00}, under content {8}, moving out {9}",
                    cat, n, sum / n, max, any, heavy, sat / n, noisy > 0 ? satNoisy / noisy : 0f, unhappy, leaving));
            }
        }

        [Test, Explicit("A measurement, not a check.")]
        public void MeasureNoise()
        {
            StringBuilder report = new StringBuilder();
            Grown g = Grow(7, 30, true, null);
            NoiseRows(g.Sim, "Grown tower, day 30", report);
            foreach (SampleTower kind in new[] { SampleTower.Small, SampleTower.Large })
            {
                TowerSim sim = SampleTowers.Build(kind, TestBlueprints.Build(), 7);
                TestTower.Run(sim, 20 * GameClock.TicksPerDay);
                NoiseRows(sim, kind + " sample tower, day 20", report);
            }
            System.IO.File.WriteAllText("/tmp/tuning-MeasureNoise.txt", report.ToString());
        }

        /// <summary>One day's books in the lines that differ between a tower that imports its goods and one that makes some.</summary>
        internal static string GoodsRow(Grown g, int day)
        {
            TowerSim sim = g.Sim;
            GoodsLedger books = sim.State.Economy.Goods;
            return string.Format("day {0,3}: rooms {1,3} (shops {2}), cash {3,6:0.0}M, net/day {4,5:0}k, rent {5,5:0}k, levy {6,4:0}k, goods sold {7,3:0}k, room upkeep {8,5:0}k, waste fee {9,4:0}k, export fees {14:0}k, clinic supplies {15:0}k; goods bought {10:0}, made {11:0}, spoiled {12:0}, waste out {13:0}, exported {16:0}",
                day, g.Homes + g.Offices + g.Shops + g.Others, g.Shops, sim.State.Economy.Balance / 1e6, Net(sim, day - 1, false) / 1e3, Line(sim, day - 1, LedgerCategory.Rent) / 1e3, Line(sim, day - 1, LedgerCategory.BusinessLevy) / 1e3,
                Line(sim, day - 1, LedgerCategory.GoodsSales) / 1e3, Line(sim, day - 1, LedgerCategory.Upkeep) / 1e3, Line(sim, day - 1, LedgerCategory.WasteDisposal) / 1e3, books.Bought, books.Made, books.Spoiled, books.WasteHauled, Line(sim, day - 1, LedgerCategory.ExportFees) / 1e3, Line(sim, day - 1, LedgerCategory.FacilitySupplies) / 1e3, books.Exported);
        }

        [Test, Explicit("A measurement, not a check.")]
        public void MeasureImportingAgainstMakingGoods()
        {
            StringBuilder report = new StringBuilder();
            foreach (bool importOnly in new[] { true, false })
            {
                report.AppendLine(importOnly ? "Imports everything" : "Makes some goods and deals with its own waste");
                Grown g = Start(7);
                g.ImportOnly = importOnly;
                for (int day = 1; day <= 40; day++)
                {
                    for (int tick = 0; tick < GameClock.TicksPerDay; tick++)
                    {
                        if (tick % GameClock.TicksPerHour == 0) BuildHour(g, true);
                        g.Sim.Tick();
                    }
                    if (day == 10 || day == 20 || day == 30 || day == 40) report.Append("  ").AppendLine(GoodsRow(g, day));
                }
                StressTests.AssertSane(g.Sim);
            }
            System.IO.File.WriteAllText("/tmp/tuning-MeasureImportingAgainstMakingGoods.txt", report.ToString());
        }
    }
}