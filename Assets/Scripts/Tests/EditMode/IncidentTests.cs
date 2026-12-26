using System.Collections.Generic;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Population;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Small incidents (Formulas.md 83; OpenDecisions OD-20 option A): a medical call, a small fire, a theft. The tower's clinic
    /// or security post answers by reach; what it does not cover costs money and a few days of satisfaction, never the tenant outright.
    /// </summary>
    public sealed class IncidentTests
    {
        private static TowerSim OneOffice(out RoomState office, string facility = null)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0));
            office = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, office);
            if (facility != null) TestTower.Do(sim, Command.PlaceRoom(facility, office.Column + office.Def.Width, 0, 0));
            return sim;
        }

        /// <summary>Only one kind can happen, and it happens every day.</summary>
        private static void Force(TowerSim sim, IncidentKind kind)
        {
            BalanceDef b = sim.Balance;
            b.IncidentStartDay = 0;
            b.IncidentMedicalPerPersonDay = kind == IncidentKind.Medical ? 1f : 0f;
            b.IncidentFirePerDay = kind == IncidentKind.Fire ? 1f : 0f;
            b.IncidentTheftPerVisit = kind == IncidentKind.Theft ? 1f : 0f;
        }

        private static void Quiet(TowerSim sim)
        {
            sim.Balance.IncidentMedicalPerPersonDay = 0f;
            sim.Balance.IncidentFirePerDay = 0f;
            sim.Balance.IncidentTheftPerVisit = 0f;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        [Test]
        public void AFireNobodyAnswersCostsInFullAndShakesTheTenantForAFewDays()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            BalanceDef b = sim.Balance;
            Force(sim, IncidentKind.Fire);
            List<IncidentHappened> seen = TestTower.Record<IncidentHappened>(sim);
            Days(sim, 1);
            Assert.AreEqual(1, seen.Count);
            Assert.AreEqual(IncidentKind.Fire, seen[0].Kind);
            Assert.AreEqual(office.Id, seen[0].RoomId);
            Assert.AreEqual(0f, seen[0].Cover);
            Assert.AreEqual(-1, seen[0].Responder);
            Assert.AreEqual(b.IncidentCost_Fire, seen[0].Cost);
            Assert.AreEqual(b.IncidentCost_Fire, office.IncidentCost);
            Assert.AreEqual(b.IncidentHurtMax, office.IncidentHurt, 1e-5f);
            Assert.Greater(office.Wear, b.IncidentFireWear * 0.9f, "A fire nobody fights wears the room.");
            StringAssert.Contains("small fire", IncidentModel.Describe(office, null, sim.CurrentDay));
            StringAssert.Contains("city", IncidentModel.Describe(office, null, sim.CurrentDay));

            // The bill is on its own line of the books.
            long booked = 0;
            foreach (LedgerDay day in sim.State.Economy.LedgerDays) booked += day.Amounts[(int)LedgerCategory.Incidents];
            Assert.AreEqual(-b.IncidentCost_Fire, booked);

            // No more fires: the tenant sees it in satisfaction while it lasts, and it fades away.
            Quiet(sim);
            Days(sim, 1);
            bool counted = false;
            foreach (FactorEntry e in office.LastBreakdown) if (e.Factor == FactorId.Incident) counted = true;
            Assert.IsTrue(counted, "The inspector's breakdown names the incident.");
            Days(sim, (int)b.IncidentMemoryDays + 1);
            Assert.AreEqual(0f, office.IncidentHurt);
            foreach (FactorEntry e in office.LastBreakdown) Assert.AreNotEqual(FactorId.Incident, e.Factor);
            Assert.AreEqual(OccupancyState.Occupied, office.Occupancy);
            Assert.IsFalse(office.WarningActive, "One incident is not a reason to leave.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ASecurityPostInReachAnswersAFireCheaply()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office, TestBlueprints.SecurityPost);
            RoomState post = TestTower.LastRoom(sim);
            BalanceDef b = sim.Balance;
            Force(sim, IncidentKind.Fire);
            List<IncidentHappened> seen = TestTower.Record<IncidentHappened>(sim);
            Days(sim, 1);
            Assert.AreEqual(1, seen.Count, "The post itself has no incidents.");
            Assert.AreEqual(post.Id, seen[0].Responder);
            Assert.AreEqual(1f, seen[0].Cover, 1e-4f, "Next door is in full reach.");
            Assert.AreEqual(SimMath.RoundMoney(b.IncidentCost_Fire * (double)b.IncidentCoveredCostShare), seen[0].Cost);
            Assert.AreEqual(0f, office.IncidentHurt, 1e-4f);
            Assert.Less(office.Wear, b.IncidentFireWear * 0.5f);
            StringAssert.Contains("answered by the Security post", IncidentModel.Describe(office, "Security post", sim.CurrentDay));
        }

        [Test]
        public void AClinicAnswersAMedicalCallAndASecurityPostDoesNot()
        {
            RoomState office;
            TowerSim withClinic = OneOffice(out office, TestBlueprints.Clinic);
            Force(withClinic, IncidentKind.Medical);
            List<IncidentHappened> a = TestTower.Record<IncidentHappened>(withClinic);
            Days(withClinic, 1);
            Assert.AreEqual(IncidentKind.Medical, a[0].Kind);
            Assert.Greater(a[0].Cover, 0.9f);
            Assert.Less(a[0].Cost, withClinic.Balance.IncidentCost_Medical / 2);

            TowerSim withPost = OneOffice(out office, TestBlueprints.SecurityPost);
            Force(withPost, IncidentKind.Medical);
            List<IncidentHappened> c = TestTower.Record<IncidentHappened>(withPost);
            Days(withPost, 1);
            Assert.AreEqual(0f, c[0].Cover);
            Assert.AreEqual(withPost.Balance.IncidentCost_Medical, c[0].Cost);
            Assert.AreEqual(ServiceKind.Security, IncidentModel.AnsweredBy(IncidentKind.Theft));
            Assert.AreEqual(ServiceKind.Security, IncidentModel.AnsweredBy(IncidentKind.Fire));
        }

        [Test]
        public void CoverLowersTheBillEvenlyNotAtACliff()
        {
            BalanceDef b = TestBlueprints.Build().Balance;
            long last = long.MaxValue;
            for (int i = 0; i <= 10; i++)
            {
                long bill = IncidentModel.Bill(b, IncidentKind.Fire, i / 10f);
                Assert.Less(bill, last);
                if (last != long.MaxValue) Assert.AreEqual((b.IncidentCost_Fire - SimMath.RoundMoney(b.IncidentCost_Fire * (double)b.IncidentCoveredCostShare)) / 10.0, last - bill, 2.0);
                last = bill;
            }
        }

        [Test]
        public void ANewTowersOpeningIsLeftAloneAndTheRuleCanBeSwitchedOff()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            int start = sim.Balance.IncidentStartDay;
            Assert.Greater(start, 0);
            sim.Balance.IncidentFirePerDay = 1f;
            List<IncidentHappened> seen = TestTower.Record<IncidentHappened>(sim);
            Days(sim, start - 1);
            Assert.AreEqual(0, seen.Count, "Nothing before day " + start + ".");
            Days(sim, 3);
            Assert.Greater(seen.Count, 0);

            TowerSim off = OneOffice(out office);
            Force(off, IncidentKind.Fire);
            off.Balance.IncidentStartDay = -1;
            List<IncidentHappened> none = TestTower.Record<IncidentHappened>(off);
            Days(off, 5);
            Assert.AreEqual(0, none.Count);
        }

        [Test]
        public void EmptyRoomsLobbiesAndTheTowersOwnFacilitiesHaveNone()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 3);
            Force(sim, IncidentKind.Fire);
            List<IncidentHappened> seen = TestTower.Record<IncidentHappened>(sim);
            Days(sim, 1);
            Assert.Greater(seen.Count, 0);
            foreach (IncidentHappened e in seen)
            {
                RoomState room = sim.FindRoom(e.RoomId);
                Assert.IsTrue(IncidentModel.CanHave(room), room.Def.Id);
                Assert.AreNotEqual(RoomCategory.Entrance, room.Def.Category);
                Assert.IsFalse(room.Def.ProvidesService);
            }
        }

        [Test]
        public void IncidentsMoveNoOtherDrawAndComeThroughASave()
        {
            // The same tower with incidents made free and harmless runs exactly as one with none: they use a stream of their own.
            TowerSim with = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 5);
            TowerSim without = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 5);
            without.Balance.IncidentStartDay = -1;
            with.Balance.IncidentStartDay = 0;
            with.Balance.IncidentFirePerDay = 0.2f;
            with.Balance.IncidentCost_Fire = 0; with.Balance.IncidentCost_Medical = 0; with.Balance.IncidentCost_Theft = 0;
            with.Balance.IncidentHurtMax = 0f; with.Balance.IncidentFireWear = 0f;
            int count = 0;
            with.Events.Subscribe<IncidentHappened>(e => count++);
            Days(with, 4); Days(without, 4);
            Assert.Greater(count, 0);
            Assert.AreEqual(with.State.Rng.State, without.State.Rng.State);
            Assert.AreEqual(with.State.Economy.Balance, without.State.Economy.Balance);

            TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 5);
            sim.Balance.IncidentStartDay = 0;
            sim.Balance.IncidentFirePerDay = 0.2f;
            Days(sim, 3);
            BlueprintDatabase db = TestBlueprints.Build();
            db.Balance.IncidentStartDay = 0;
            db.Balance.IncidentFirePerDay = 0.2f;
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "test", "", ""), db, out loaded, out header, out error), error);
            int hurt = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                RoomState again = loaded.FindRoom(r.Id);
                Assert.AreEqual(r.IncidentDay, again.IncidentDay);
                Assert.AreEqual(r.IncidentKind, again.IncidentKind);
                Assert.AreEqual(r.IncidentCost, again.IncidentCost);
                Assert.AreEqual(r.IncidentHurt, again.IncidentHurt);
                Assert.AreEqual(r.IncidentResponder, again.IncidentResponder);
                if (r.IncidentDay >= 0) hurt++;
            }
            Assert.Greater(hurt, 0);
            Days(sim, 3); Days(loaded, 3);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }

        [Test]
        public void AtShippedNumbersIncidentsAreASmallCostAndDriveNobodyOut()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Large, TestBlueprints.Build(), 7);
            int count = 0, leftOverIncident = 0;
            sim.Events.Subscribe<IncidentHappened>(e => count++);
            sim.Events.Subscribe<RoomOccupancyChanged>(e => { if (e.New == OccupancyState.MovingOut && e.Reason == FactorId.Incident) leftOverIncident++; });
            Days(sim, 40);
            long cost = 0, rent = 0;
            foreach (LedgerDay day in sim.State.Economy.LedgerDays) { cost -= day.Amounts[(int)LedgerCategory.Incidents]; rent += day.Amounts[(int)LedgerCategory.Rent]; }
            TestContext.WriteLine("Large tower, 40 days: " + count + " incidents, cost " + cost + " against rent " + rent);
            Assert.Greater(count, 5, "They do happen.");
            Assert.Less(count, 40 * 4, "A few a day at most on a big tower.");
            Assert.Less(cost, rent / 20, "A cost to notice, not one that decides the books.");
            Assert.AreEqual(0, leftOverIncident);
            StressTests.AssertSane(sim);
        }

        /// <summary>
        /// What incidents cost with and without a clinic and security posts. Run by hand:
        /// dotnet test Tools/Headless/Game.Tests --filter MeasureIncidents
        /// </summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureIncidents()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
                foreach (SampleTower kind in new[] { SampleTower.Small, SampleTower.Large })
                {
                    TowerSim sim = SampleTowers.Build(kind, TestBlueprints.Build(), seed);
                    int[] byKind = new int[3];
                    float cover = 0f; int n = 0; long cost = 0;
                    sim.Events.Subscribe<IncidentHappened>(e => { byKind[(int)e.Kind]++; cover += e.Cover; n++; cost += e.Cost; });
                    Days(sim, 60);
                    long rent = 0;
                    foreach (LedgerDay day in sim.State.Economy.LedgerDays) rent += day.Amounts[(int)LedgerCategory.Rent];
                    int shaken = 0;
                    foreach (RoomState r in sim.State.Rooms) if (r.IncidentHurt > 0f) shaken++;
                    report.Append(kind).Append(" seed ").Append(seed).Append(": rooms ").Append(sim.State.Rooms.Count).Append(", 60 days: medical ").Append(byKind[0]).Append(", fire ").Append(byKind[1])
                          .Append(", theft ").Append(byKind[2]).Append(", mean cover ").Append(n > 0 ? (cover / n).ToString("0.00") : "-").Append(", cost/day ").Append(cost / 60)
                          .Append(", rent in ledger window/day ").Append(rent / System.Math.Max(1, sim.State.Economy.LedgerDays.Count)).Append(", shaken now ").Append(shaken).Append('\n');
                }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-incidents.txt"), report.ToString());
        }
    }
}
