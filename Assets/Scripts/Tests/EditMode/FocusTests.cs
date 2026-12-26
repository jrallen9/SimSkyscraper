using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Sector focus (Formulas.md 56): a soft commitment. The bonus grows with the days a focus is kept and is lost on any
    /// change. The soft form is the coordinator's pick of 25 December 2026, standing in for the owner's ruling.
    /// </summary>
    public sealed class FocusTests
    {
        /// <summary>Two offices each of software, civil engineering and construction (a chain: construction buys from civil, civil from software) and two plain offices.</summary>
        private static TowerSim Tower()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 500000000;
            TestTower.BuildGround(sim);
            string[] kinds = { TestBlueprints.SoftwareSystems, TestBlueprints.CivilEngineering, TestBlueprints.Construction, TestBlueprints.Office };
            for (int f = 1; f <= 2; f++)
            {
                TestTower.Do(sim, TestTower.UpperFloor(f));
                for (int k = 0; k < kinds.Length; k++) TestTower.Do(sim, Command.PlaceRoom(kinds[k], k * 4, 0, f));
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 2, 2));
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long Revenue(TowerSim sim, SectorKind sector)
        {
            long sum = 0;
            foreach (RoomState room in sim.State.Rooms) if (room.Business.Valid && room.Def.Sector == sector) sum += room.Business.Revenue;
            return sum;
        }

        private static float Gain(TowerSim sim, SectorKind sector)
        {
            foreach (RoomState room in sim.State.Rooms) if (room.Business.Valid && room.Def.Sector == sector) return room.Business.Focus;
            return -1f;
        }

        private static long Rent(TowerSim sim)
        {
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) if (d.Day == sim.CurrentDay - 1) return d.Amounts[(int)LedgerCategory.Rent];
            return 0;
        }

        [Test]
        public void TheFocusedSectorsOfficesPayMoreRentAndNoOthersPayLess()
        {
            // Added at the close of milestone 4: the tower earns rent and a levy, so a bonus on revenue alone barely reached it.
            TowerSim plain = Tower(), focused = Tower();
            TestTower.Do(focused, Command.SetFocus(SectorKind.Construction));
            BalanceDef b = focused.Balance;
            Days(plain, b.FocusRampDays + 1); Days(focused, b.FocusRampDays + 1);
            RoomDef construction, civil, software, office;
            focused.Blueprints.TryGetRoom(TestBlueprints.Construction, out construction); focused.Blueprints.TryGetRoom(TestBlueprints.CivilEngineering, out civil);
            focused.Blueprints.TryGetRoom(TestBlueprints.SoftwareSystems, out software); focused.Blueprints.TryGetRoom(TestBlueprints.Office, out office);
            Assert.AreEqual(b.FocusRentPremium, focused.FocusRentPremiumOf(construction), 1e-5f, "In full once the focus has been kept for the ramp.");
            Assert.AreEqual(b.FocusRentPremium * b.FocusLinkedShare, focused.FocusRentPremiumOf(civil), 1e-5f, "The sector it buys from pays a share of it.");
            Assert.AreEqual(0f, focused.FocusRentPremiumOf(software));
            Assert.AreEqual(0f, focused.FocusRentPremiumOf(office));
            Assert.AreEqual(0f, plain.FocusRentPremiumOf(construction));
            Assert.Greater(Rent(focused), Rent(plain), "The tower's rent is higher for it.");
        }

        [Test]
        public void WithNoFocusNothingIsGained()
        {
            TowerSim sim = Tower();
            Days(sim, 3);
            Assert.AreEqual(SectorKind.None, sim.State.Economy.Focus.Sector);
            Assert.AreEqual(0f, sim.FocusBonus);
            foreach (RoomState room in sim.State.Rooms) Assert.AreEqual(0f, room.Business.Focus);
        }

        [Test]
        public void TheBonusGrowsWithTheDaysAFocusIsKeptUpToItsCeiling()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            TestTower.Do(sim, Command.SetFocus(SectorKind.Construction));
            Assert.AreEqual(0f, sim.FocusBonus, "Nothing on the day it is chosen.");
            float last = 0f;
            for (int day = 1; day <= b.FocusRampDays; day++)
            {
                Days(sim, 1);
                Assert.AreEqual(day, sim.State.Economy.Focus.Days);
                Assert.GreaterOrEqual(sim.FocusBonus, last);
                last = sim.FocusBonus;
                if (day == b.FocusRampDays / 2) Assert.AreEqual(b.FocusBonusMax / 2f, sim.FocusBonus, 1e-4f, "Half way there at half the days.");
            }
            Assert.AreEqual(b.FocusBonusMax, sim.FocusBonus, 1e-5f);
            Days(sim, 5);
            Assert.AreEqual(b.FocusRampDays, sim.State.Economy.Focus.Days, "It stops at the ceiling.");
            Assert.AreEqual(b.FocusBonusMax, Gain(sim, SectorKind.Construction), 1e-5f);
        }

        [Test]
        public void AFocusedSectorEarnsMoreAndTheSectorItBuysFromSharesInIt()
        {
            TowerSim plain = Tower(), focused = Tower();
            BalanceDef b = focused.Balance;
            TestTower.Do(focused, Command.SetFocus(SectorKind.Construction));
            Days(plain, b.FocusRampDays + 1); Days(focused, b.FocusRampDays + 1);
            Assert.AreEqual(SectorKind.CivilEngineering, focused.FocusLinkedSector);
            Assert.AreEqual(b.FocusBonusMax, Gain(focused, SectorKind.Construction), 1e-5f);
            Assert.AreEqual(b.FocusBonusMax * b.FocusLinkedShare, Gain(focused, SectorKind.CivilEngineering), 1e-5f);
            Assert.AreEqual(-b.FocusBonusMax * b.FocusOtherCut, Gain(focused, SectorKind.Software), 1e-5f, "A sector outside the focus pays for it.");
            Assert.Less(Revenue(focused, SectorKind.Software), Revenue(plain, SectorKind.Software));
            Assert.AreEqual(0f, Gain(focused, SectorKind.None), "Plain offices gain nothing.");
            // The tower focused on the chain beats the unfocused one at that chain, and the levy on it rises with it.
            Assert.Greater(Revenue(focused, SectorKind.Construction), Revenue(plain, SectorKind.Construction) * (1.0 + b.FocusBonusMax * 0.8));
            Assert.Greater(Revenue(focused, SectorKind.CivilEngineering), Revenue(plain, SectorKind.CivilEngineering) * (1.0 + b.FocusBonusMax * b.FocusLinkedShare * 0.8));
            Assert.AreEqual(Revenue(plain, SectorKind.None), Revenue(focused, SectorKind.None), Revenue(plain, SectorKind.None) * 0.02);
            StressTests.AssertSane(focused);
        }

        [Test]
        public void ChangingFocusLosesWhatWasBuiltUpAndChoosingTheSameOneAgainDoesNot()
        {
            TowerSim sim = Tower();
            TestTower.Do(sim, Command.SetFocus(SectorKind.Construction));
            Days(sim, 12);
            float built = sim.FocusBonus;
            Assert.Greater(built, 0f);
            TestTower.Do(sim, Command.SetFocus(SectorKind.Construction));
            Assert.AreEqual(built, sim.FocusBonus, "The same choice again is not a change.");
            TestTower.Do(sim, Command.SetFocus(SectorKind.Software));
            Assert.AreEqual(0, sim.State.Economy.Focus.Days);
            Assert.AreEqual(0f, sim.FocusBonus);
            Days(sim, 1);
            Assert.AreEqual(0f, Gain(sim, SectorKind.Construction), "The old focus earns its bonus no longer, and nothing is cut yet either.");
            TestTower.Do(sim, Command.SetFocus(SectorKind.Construction));
            Assert.AreEqual(0f, sim.FocusBonus, "Going back starts again from nothing.");
            TestTower.Do(sim, Command.SetFocus(SectorKind.None));
            Days(sim, 2);
            Assert.AreEqual(0, sim.State.Economy.Focus.Days);
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(new Command { Kind = CommandKind.SetFocus, Sector = (SectorKind)99 }));
        }

        [Test]
        public void AFocusOnASectorTheTowerDoesNotHaveBuildsNothing()
        {
            TowerSim sim = Tower();
            TestTower.Do(sim, Command.SetFocus(SectorKind.Automotive));
            Days(sim, 5);
            Assert.AreEqual(0, sim.State.Economy.Focus.Days, "Days count only while the sector is at work.");
            Assert.AreEqual(0f, sim.FocusBonus);
        }

        [Test]
        public void ASaveKeepsTheFocusAndOlderSavesHaveNone()
        {
            TowerSim sim = Tower();
            TestTower.Do(sim, Command.SetFocus(SectorKind.Construction));
            Days(sim, 7);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(SectorKind.Construction, loaded.State.Economy.Focus.Sector);
            Assert.AreEqual(7, loaded.State.Economy.Focus.Days);
            Days(sim, 2); Days(loaded, 2);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash(), "The loaded game runs on as the saved one does.");

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format29SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.AreEqual(SectorKind.None, old.State.Economy.Focus.Sector);
            Days(old, 1);
            StressTests.AssertSane(old);
        }
    }
}
