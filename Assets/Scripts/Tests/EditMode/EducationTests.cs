using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The school and the university (Formulas.md 63): costly whatever their use, they raise the skills of residents who live
    /// within reach, up to a number of students, and a university lifts the research of laboratories beside it.
    /// </summary>
    public sealed class EducationTests
    {
        private const int Top = 12;

        /// <summary>A lobby and an elevator to floor 12, with every floor laid. Rooms go on with <see cref="Put"/>.</summary>
        private static TowerSim Shell()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildRich());
            TestTower.BuildGround(sim);
            for (int f = 1; f <= Top; f++) TestTower.Do(sim, TestTower.UpperFloor(f));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, Top, 3));
            return sim;
        }

        private static RoomState Put(TowerSim sim, string id, int column, int floor)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, floor));
            return TestTower.LastRoom(sim);
        }

        private static void Settle(TowerSim sim, int days = 1)
        {
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, days * GameClock.TicksPerDay + 1);
        }

        private static long Rent(TowerSim sim)
        {
            var days = sim.State.Economy.LedgerDays;
            for (int i = days.Count - 1; i >= 0; i--) if (days[i].Amounts[(int)LedgerCategory.Rent] != 0) return days[i].Amounts[(int)LedgerCategory.Rent];
            return 0;
        }

        private const int Trades = (int)WorkerType.Trades, Technical = (int)WorkerType.Technical, Professional = (int)WorkerType.Professional, Research = (int)WorkerType.Research;

        [Test]
        public void ASchoolRaisesTradesAndTechnicalSkillsAndAUniversityProfessionalAndResearchOnes()
        {
            TowerSim none = Shell(), school = Shell(), university = Shell();
            RoomState a = Put(none, TestBlueprints.Apartment, 0, 1), b = Put(school, TestBlueprints.Apartment, 0, 1), c = Put(university, TestBlueprints.Apartment, 0, 1);
            RoomState s = Put(school, TestBlueprints.School, 4, 1), u = Put(university, TestBlueprints.University, 4, 1);
            Settle(none); Settle(school); Settle(university);
            HomeProfile p0 = none.HomeProfileOf(a), p1 = school.HomeProfileOf(b), p2 = university.HomeProfileOf(c);
            for (int k = 1; k < WorkerTypes.Count; k++) Assert.AreEqual(0f, p0.Taught[k]);
            // Next door is well within reach and one home is far under the room's capacity, so the gain is the whole of it.
            Assert.AreEqual(s.Def.TeachGain, p1.Taught[Trades], 1e-4f);
            Assert.AreEqual(s.Def.TeachGain, p1.Taught[Technical], 1e-4f);
            Assert.AreEqual(0f, p1.Taught[Professional]); Assert.AreEqual(0f, p1.Taught[Research]);
            // Where the skilled shares would pass everyone they are scaled back together, so compare one type against another.
            Assert.Greater(p1.Share[Trades], p0.Share[Trades]);
            Assert.AreEqual(p0.Share[Trades] / p0.Share[Professional] * (1f + s.Def.TeachGain), p1.Share[Trades] / p1.Share[Professional], 1e-2f);
            Assert.AreEqual(u.Def.TeachGain, p2.Taught[Professional], 1e-4f);
            Assert.AreEqual(u.Def.TeachGain, p2.Taught[Research], 1e-4f);
            Assert.AreEqual(0f, p2.Taught[Trades]);
            Assert.Greater(p2.Share[Research], p0.Share[Research]);
            Assert.AreEqual(p0.Share[Research] / p0.Share[Trades] * (1f + u.Def.TeachGain), p2.Share[Research] / p2.Share[Trades], 1e-2f);
            // A taught home pays more rent, by the room's premium.
            Assert.AreEqual(0f, a.TaughtRentPremium);
            Assert.AreEqual(s.Def.TeachRentPremium, b.TaughtRentPremium, 1e-5f);
            Assert.AreEqual(u.Def.TeachRentPremium, c.TaughtRentPremium, 1e-5f);
            long r0 = Rent(none), r1 = Rent(school);
            Assert.AreEqual(r0 * (1.0 + s.Def.TeachRentPremium), r1, 0.01 * r0);
            // The tower's count of skilled residents follows.
            Assert.Greater(school.State.Demand.Skills[Trades].Residents, none.State.Demand.Skills[Trades].Residents);
            Assert.AreEqual(TestBlueprints.UnlockSchool, s.Def.UnlockId); Assert.AreEqual(TestBlueprints.UnlockUniversity, u.Def.UnlockId);
            StressTests.AssertSane(school); StressTests.AssertSane(university);
        }

        [Test]
        public void AHomeFarFromTheSchoolLearnsLessAndABrokenSchoolTeachesNobody()
        {
            TowerSim sim = Shell();
            RoomState school = Put(sim, TestBlueprints.School, 4, 1);
            RoomState near = Put(sim, TestBlueprints.Apartment, 0, 1), mid = Put(sim, TestBlueprints.Apartment, 0, 6), far = Put(sim, TestBlueprints.Apartment, 0, Top);
            Settle(sim);
            float a = sim.HomeProfileOf(near).Taught[Trades], b = sim.HomeProfileOf(mid).Taught[Trades], c = sim.HomeProfileOf(far).Taught[Trades];
            Assert.AreEqual(school.Def.TeachGain, a, 1e-4f);
            Assert.Less(b, a, "It fades with the trip.");
            Assert.Less(c, b);
            Assert.GreaterOrEqual(c, 0f);
            school.Fault = 1f;
            Assert.AreEqual(0f, sim.HomeProfileOf(near).Taught[Trades], "Out of order, it teaches nobody until it is mended.");
        }

        [Test]
        public void ASchoolWithMoreStudentsThanPlacesTeachesEachOfThemLess()
        {
            TowerSim sim = Shell();
            RoomState school = Put(sim, TestBlueprints.School, 0, 1);
            RoomState first = null;
            // Crew quarters fill the two floors around the school: far more working residents than it has places.
            for (int f = 1; f <= 5; f++)
                for (int c = f == 1 ? 6 : 0; c + 2 <= TestTower.ElevatorColumn; c += 2)
                {
                    RoomState home = Put(sim, TestBlueprints.CrewQuarters, c, f);
                    if (first == null) first = home;
                }
            Settle(sim);
            sim.HomeProfileOf(first);
            Assert.Greater(school.Students, school.Def.StudentCapacity);
            float expected = school.Def.TeachGain * school.Def.StudentCapacity / school.Students;
            Assert.AreEqual(expected, first.TaughtVocational, 1e-3f, "The home next door is fully in reach, so only the crowding cuts it.");
            Assert.Less(first.TaughtVocational, school.Def.TeachGain);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void AUniversityLiftsTheResearchOfLaboratoriesInReachUpToTheStaffItServes()
        {
            TowerSim without = Shell(), with = Shell(), crowded = Shell();
            // Two laboratories beside where the university goes; the crowded tower has ten more up two flights of stairs.
            foreach (TowerSim sim in new[] { without, with, crowded })
            {
                Put(sim, TestBlueprints.Laboratory, 12, 1); Put(sim, TestBlueprints.Laboratory, 16, 1);
            }
            TestTower.Do(crowded, Command.PlaceTransport(TestBlueprints.Stairs, 21, 0, 1, 2));
            TestTower.Do(crowded, Command.PlaceTransport(TestBlueprints.Stairs, 21, 0, 2, 3));
            for (int f = 2; f <= 3; f++)
                for (int c = 0; c < 20; c += 4) Put(crowded, TestBlueprints.Laboratory, c, f);
            RoomState u = Put(with, TestBlueprints.University, 0, 1), u2 = Put(crowded, TestBlueprints.University, 0, 1);
            Settle(without, 2); Settle(with, 2); Settle(crowded, 2);
            float a = without.State.Research.PerDay, b = with.State.Research.PerDay;
            Assert.Greater(a, 0f);
            RoomState lab = with.State.Rooms.Find(r => r.Def.Id == TestBlueprints.Laboratory);
            Assert.Greater(lab.Business.Study, 0.5f * u.Def.ResearchGain);
            Assert.LessOrEqual(lab.Business.Study, u.Def.ResearchGain + 1e-5f);
            Assert.Greater(b, a * (1f + 0.5f * u.Def.ResearchGain));
            Assert.LessOrEqual(b, a * (1f + u.Def.ResearchGain) * 1.001f, "Never more than its gain.");
            // Twelve laboratories are more staff than one university serves: each gains less.
            Assert.Greater(u2.ResearchStaffTaught, u2.Def.ResearchStaffServed);
            RoomState busy = crowded.State.Rooms.Find(r => r.Def.Id == TestBlueprints.Laboratory);
            Assert.Less(busy.Business.Study, lab.Business.Study);
            Assert.Greater(busy.Business.Study, 0f);
            StressTests.AssertSane(with);
        }

        [Test]
        public void AUniversityBuiltTooEarlyIsADebtTrapTheTowerRecoversFrom()
        {
            TowerSim with = Shell(), without = Shell();
            foreach (TowerSim sim in new[] { with, without })
                for (int c = 0; c < 16; c += 4) Put(sim, TestBlueprints.Office, c, 2);
            RoomState u = Put(with, TestBlueprints.University, 0, 1);
            Settle(with); Settle(without);
            long a0 = with.State.Economy.Balance, b0 = without.State.Economy.Balance;
            TestTower.Run(with, 5 * GameClock.TicksPerDay); TestTower.Run(without, 5 * GameClock.TicksPerDay);
            long withNet = (with.State.Economy.Balance - a0) / 5, withoutNet = (without.State.Economy.Balance - b0) / 5;
            Assert.AreEqual(withoutNet - u.Def.BaseUpkeep, withNet, 0.15 * u.Def.BaseUpkeep, "With nobody to teach, all of its upkeep is a loss.");
            foreach (RoomState room in with.State.Rooms) if (room.Def.Id == TestBlueprints.Office) Assert.AreEqual(OccupancyState.Occupied, room.Occupancy, "Nobody leaves over it.");
            TestTower.Do(with, Command.Demolish(0, 0, 1, u.Def.Width, 1));
            long c0 = with.State.Economy.Balance;
            TestTower.Run(with, 3 * GameClock.TicksPerDay);
            Assert.Greater((with.State.Economy.Balance - c0) / 3, withNet + u.Def.BaseUpkeep / 2, "Without it the tower earns as before.");
        }

        /// <summary>Two clusters, each with and without its place of learning, over ten days (Formulas.md 63).</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureEducation()
        {
            var report = new System.Text.StringBuilder();
            for (int cluster = 0; cluster < 2; cluster++)
                for (int k = 0; k < 2; k++)
                {
                    TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
                    sim.State.Economy.Balance = 2000000000;
                    TestTower.BuildGround(sim);
                    for (int f = 1; f <= 5; f++) TestTower.Do(sim, TestTower.UpperFloor(f));
                    TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 5, 3));
                    for (int f = 1; f < 5; f++) TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 22, 0, f, f + 1));
                    string work = cluster == 0 ? TestBlueprints.Laboratory : TestBlueprints.Construction;
                    string home = cluster == 0 ? TestBlueprints.Residence : TestBlueprints.CrewQuarters;
                    string learn = cluster == 0 ? TestBlueprints.University : TestBlueprints.School;
                    int type = cluster == 0 ? Research : Trades;
                    for (int f = 1; f <= 3; f++) for (int c = 0; c < 20; c += 4) Put(sim, work, c, f);
                    int start = 0;
                    if (k == 1) { RoomState l = Put(sim, learn, 0, 4); start = l.Def.Width; }
                    RoomDef hd; sim.Blueprints.TryGetRoom(home, out hd);
                    for (int c = start; c + hd.Width <= 22; c += hd.Width) Put(sim, home, c, 4);
                    for (int c = 0; c + hd.Width <= 22; c += hd.Width) Put(sim, home, c, 5);
                    TestTower.OccupyAll(sim);
                    TestTower.Run(sim, 3 * GameClock.TicksPerDay + 1);
                    long before = sim.State.Economy.Balance;
                    TestTower.Run(sim, 10 * GameClock.TicksPerDay);
                    SkillMarket m = sim.State.Demand.Skills[type];
                    long revenue = 0; int homes = 0; float taught = 0f;
                    foreach (RoomState r in sim.State.Rooms)
                    {
                        if (r.Def.Id == work && r.Business.Valid) revenue += r.Business.Revenue;
                        if (r.Def.Id == home) { homes++; taught += cluster == 0 ? r.TaughtHigher : r.TaughtVocational; }
                    }
                    report.Append(cluster == 0 ? "15 laboratories, " : "15 construction offices, ").Append(homes).Append(" homes").Append(k == 1 ? ", with " + learn : ", none")
                          .Append(": jobs ").Append(m.Jobs.ToString("0")).Append(", skilled residents ").Append(m.Residents.ToString("0.0")).Append(", from outside ").Append(m.Outside.ToString("0"))
                          .Append(", output ").Append(m.Output.ToString("0.000")).Append(", sector revenue/day ").Append((revenue / 1000).ToString()).Append("k")
                          .Append(", research/day ").Append(sim.State.Research.PerDay.ToString("0.0"))
                          .Append(", mean taught ").Append((homes > 0 ? taught / homes : 0f).ToString("0.00"))
                          .Append(", net/day ").Append(((sim.State.Economy.Balance - before) / 10 / 1000).ToString()).Append("k\n");
                }
            // The same rooms with as many homes around them as they have places: two wide floors of homes, the room in the middle of the lower one.
            for (int cluster = 0; cluster < 2; cluster++)
                for (int k = 0; k < 2; k++)
                {
                    TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
                    sim.State.Economy.Balance = 2000000000;
                    TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 88, 1));
                    TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, TestTower.LobbyColumn, 0, 0));
                    for (int f = 1; f <= 2; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, 88, 1));
                    TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 2, 3));
                    TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 26, 0, 1, 2));
                    TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 56, 0, 1, 2));
                    string home = cluster == 0 ? TestBlueprints.Residence : TestBlueprints.Studio;
                    string learn = cluster == 0 ? TestBlueprints.University : TestBlueprints.School;
                    if (k == 1) Put(sim, learn, 40, 1);
                    RoomDef hd; sim.Blueprints.TryGetRoom(home, out hd);
                    int homes = 0;
                    for (int f = 1; f <= 2; f++)
                        for (int c = 0; c + hd.Width <= 88; c++)
                            if (sim.Validate(Command.PlaceRoom(home, c, 0, f)) == RejectReason.None) { Put(sim, home, c, f); homes++; c += hd.Width - 1; }
                    TestTower.OccupyAll(sim);
                    TestTower.Run(sim, 3 * GameClock.TicksPerDay + 1);
                    long before = sim.State.Economy.Balance;
                    TestTower.Run(sim, 10 * GameClock.TicksPerDay);
                    float taught = 0f, premium = 0f, students = 0f;
                    foreach (RoomState r in sim.State.Rooms)
                    {
                        if (r.Def.Id == home) { taught += cluster == 0 ? r.TaughtHigher : r.TaughtVocational; premium += r.TaughtRentPremium; }
                        if (r.Def.Id == learn) students = r.Students;
                    }
                    report.Append("At capacity: ").Append(homes).Append(' ').Append(home).Append(k == 1 ? ", with " + learn : ", none")
                          .Append(": students ").Append(students.ToString("0")).Append(", mean taught ").Append((taught / homes).ToString("0.00")).Append(", mean rent premium ").Append((premium / homes).ToString("0.000"))
                          .Append(", rent last day ").Append((Rent(sim) / 1000).ToString()).Append("k, net/day ").Append(((sim.State.Economy.Balance - before) / 10 / 1000).ToString()).Append("k\n");
                }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-MeasureEducation.txt"), report.ToString());
        }

        [Test]
        public void ALoadedGameWorksOutTheSameTeaching()
        {
            TowerSim sim = Shell();
            Put(sim, TestBlueprints.University, 0, 1); Put(sim, TestBlueprints.School, 12, 1);
            for (int c = 0; c < 16; c += 4) Put(sim, TestBlueprints.Laboratory, c, 2);
            for (int c = 0; c < 18; c += 3) Put(sim, TestBlueprints.Apartment, c, 3);
            Settle(sim, 2);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.BuildRich(), out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            TestTower.Run(sim, 2 * GameClock.TicksPerDay); TestTower.Run(loaded, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(sim.State.Research.PerDay, loaded.State.Research.PerDay);
        }
    }
}
