using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Policies (Formulas.md 55): each has a cost every day it is on and one effect the formulas name. The first four are
    /// the coordinator's pick of 25 December 2026, standing in for the owner's ruling.
    /// </summary>
    public sealed class PolicyTests
    {
        /// <summary>Homes, offices, laboratories and shops with a dock, all let, run for two days so the books are full.</summary>
        private static TowerSim Tower(ulong seed = 1)
        {
            TowerSim sim = TestTower.NewSim(seed, TestBlueprints.Build());
            sim.State.Economy.Balance = 500000000;
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 6; f++)
            {
                TestTower.Do(sim, TestTower.UpperFloor(f));
                if (f <= 3) for (int c = 0; c < 18; c += 3) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, c, 0, f));
                else if (f == 4) for (int c = 0; c < 16; c += 4) TestTower.Do(sim, Command.PlaceRoom(c < 8 ? TestBlueprints.Laboratory : TestBlueprints.SoftwareSystems, c, 0, f));
                else if (f == 5) for (int c = 0; c < 16; c += 4) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, c, 0, f));
                else for (int c = 0; c < 12; c += 3) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, c, 0, f));
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 6, 3));
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, 2 * GameClock.TicksPerDay + 1);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long Yesterday(TowerSim sim, LedgerCategory c)
        {
            // The last day that was settled: the newest one with rent on it.
            var days = sim.State.Economy.LedgerDays;
            for (int i = days.Count - 1; i >= 0; i--)
                if (days[i].Amounts[(int)LedgerCategory.Rent] != 0) return days[i].Amounts[(int)c];
            return 0;
        }

        [Test]
        public void EveryPolicyIsOffInANewTowerAndCostsNothing()
        {
            TowerSim sim = Tower();
            for (int k = 0; k < PolicyKinds.Count; k++)
            {
                Assert.IsFalse(sim.PolicyOn((PolicyKind)k));
                Assert.AreEqual(0, sim.State.Economy.PolicyCost[k]);
            }
            Assert.AreEqual(0, Yesterday(sim, LedgerCategory.Policies));
            Assert.AreEqual(1f, sim.WasteFactor);
        }

        [Test]
        public void FreeTransitPaysCommutersFaresAndWidensTheOutsidePools()
        {
            TowerSim off = Tower(), on = Tower();
            TestTower.Do(on, Command.SetPolicy(PolicyKind.FreeTransit, true));
            Days(off, 1); Days(on, 1);
            BalanceDef b = on.Balance;
            LabourMarket a = off.State.Demand.Labour, m = on.State.Demand.Labour;
            Assert.AreEqual(a.OutsideSupply * (1f + b.FreeTransitPoolGain), m.OutsideSupply, 0.01f * a.OutsideSupply + 0.5f);
            Assert.AreEqual(a.OutsideJobs * (1f + b.FreeTransitPoolGain), m.OutsideJobs, 0.01f * a.OutsideJobs + 0.5f);
            long cost = on.State.Economy.PolicyCost[(int)PolicyKind.FreeTransit];
            Assert.AreEqual(SimMath.RoundMoney((double)b.FreeTransitFarePerCommuter * (m.FilledByOutside + m.WorkOutside)), cost);
            Assert.Greater(cost, 0);
            Assert.AreEqual(-cost, Yesterday(on, LedgerCategory.Policies));
            StressTests.AssertSane(on);
        }

        [Test]
        public void RecyclingCostsByTheLetRoomAndCutsTheWasteGoodsLeave()
        {
            TowerSim off = Tower(), on = Tower();
            TestTower.Do(on, Command.SetPolicy(PolicyKind.Recycling, true));
            double wasteOff = off.State.Economy.Goods.WasteMade, wasteOn = on.State.Economy.Goods.WasteMade, usedOff = off.State.Economy.Goods.Used, usedOn = on.State.Economy.Goods.Used;
            Days(off, 3); Days(on, 3);
            BalanceDef b = on.Balance;
            double perUnitOff = (off.State.Economy.Goods.WasteMade - wasteOff) / (off.State.Economy.Goods.Used - usedOff);
            double perUnitOn = (on.State.Economy.Goods.WasteMade - wasteOn) / (on.State.Economy.Goods.Used - usedOn);
            Assert.Greater(off.State.Economy.Goods.Used - usedOff, 1.0, "The shops sold something.");
            // Spoiled goods leave waste too and recycling does not touch that, so compare what the cut takes off each unit used.
            Assert.AreEqual(b.WastePerUnit * b.RecyclingWasteCut, perUnitOff - perUnitOn, 0.05);
            Assert.AreEqual(1f - b.RecyclingWasteCut, on.WasteFactor, 1e-6f);
            int let = 0;
            foreach (RoomState room in on.State.Rooms) if (room.Occupancy == OccupancyState.Occupied) let++;
            Assert.AreEqual(b.RecyclingCostPerRoom * let, on.State.Economy.PolicyCost[(int)PolicyKind.Recycling]);
            Assert.AreEqual(-on.State.Economy.PolicyCost[(int)PolicyKind.Recycling], Yesterday(on, LedgerCategory.Policies));
            StressTests.AssertSane(on);
        }

        [Test]
        public void TheTrainingGrantCostsByTheWorkingResidentAndRaisesTheSkilledSharesOfHomes()
        {
            TowerSim off = Tower(), on = Tower();
            TestTower.Do(on, Command.SetPolicy(PolicyKind.TrainingGrant, true));
            Days(off, 1); Days(on, 1);
            BalanceDef b = on.Balance;
            // Every skilled share rises by the same factor: the full gain, or less where that would make more skilled people than there are residents.
            float gain = on.State.Demand.Skills[1].Residents / off.State.Demand.Skills[1].Residents;
            Assert.Greater(gain, 1.2f);
            Assert.LessOrEqual(gain, 1f + b.TrainingSkillGain + 1e-4f);
            float skilled = 0f;
            for (int k = 1; k < WorkerTypes.Count; k++)
            {
                Assert.AreEqual(off.State.Demand.Skills[k].Residents * gain, on.State.Demand.Skills[k].Residents, 0.01f, ((WorkerType)k).ToString());
                skilled += on.State.Demand.Skills[k].Residents;
            }
            Assert.LessOrEqual(skilled, on.State.Demand.Labour.ResidentWorkers + 0.01f, "Never more skilled residents than residents.");
            Assert.GreaterOrEqual(on.State.Demand.Skills[(int)WorkerType.Research].Output, off.State.Demand.Skills[(int)WorkerType.Research].Output);
            long cost = on.State.Economy.PolicyCost[(int)PolicyKind.TrainingGrant];
            Assert.AreEqual(SimMath.RoundMoney((double)b.TrainingCostPerWorker * on.State.Demand.Labour.ResidentWorkers), cost);
            Assert.Greater(cost, 0);
            Assert.AreEqual(-cost, Yesterday(on, LedgerCategory.Policies));
        }

        [Test]
        public void RentControlTakesLessRentFromHomesOnlyAndMakesHomesMoreWanted()
        {
            TowerSim off = Tower(), on = Tower();
            TestTower.Do(on, Command.SetPolicy(PolicyKind.RentControl, true));
            Days(off, 1); Days(on, 1);
            BalanceDef b = on.Balance;
            long homeRent = 0;
            foreach (RoomState room in off.State.Rooms)
                if (room.Occupancy == OccupancyState.Occupied && room.Def.Category == RoomCategory.Residential)
                    homeRent += SimMath.RoundMoney((double)room.Def.BaseRent * b.TierRentMult(room.Tier));
            long forgone = on.State.Economy.PolicyCost[(int)PolicyKind.RentControl];
            Assert.AreEqual(homeRent * (double)b.RentControlCut, forgone, homeRent * 0.001 + 20);
            Assert.AreEqual(Yesterday(off, LedgerCategory.Rent) - forgone, Yesterday(on, LedgerCategory.Rent), "Only home rent falls, by what is forgone.");
            Assert.AreEqual(0, Yesterday(on, LedgerCategory.Policies), "It is not paid out: it shows as lower rent.");
            Assert.AreEqual(off.State.Demand.Terms[0].RentPressure + b.RentControlDemand, on.State.Demand.Terms[0].RentPressure, 1e-4f);
            Assert.AreEqual(off.State.Demand.Terms[2].RentPressure, on.State.Demand.Terms[2].RentPressure, 1e-6f, "Offices are untouched.");
            Assert.AreEqual(1f - b.RentControlCut, on.RentFactor(RoomCategory.Residential), 1e-6f);
            Assert.AreEqual(1f, on.RentFactor(RoomCategory.Workplace));
        }

        [Test]
        public void SwitchingAPolicyOffStopsItsCostAndItsEffect()
        {
            TowerSim sim = Tower();
            for (int k = 0; k < PolicyKinds.Count; k++) TestTower.Do(sim, Command.SetPolicy((PolicyKind)k, true));
            Days(sim, 1);
            Assert.Less(Yesterday(sim, LedgerCategory.Policies), 0);
            for (int k = 0; k < PolicyKinds.Count; k++) TestTower.Do(sim, Command.SetPolicy((PolicyKind)k, false));
            Days(sim, 1);
            Assert.AreEqual(0, Yesterday(sim, LedgerCategory.Policies));
            for (int k = 0; k < PolicyKinds.Count; k++) Assert.AreEqual(0, sim.State.Economy.PolicyCost[k]);
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(new Command { Kind = CommandKind.SetPolicy, Policy = (PolicyKind)9 }));
        }

        [Test]
        public void ASaveKeepsThePoliciesAndOlderSavesHaveThemOff()
        {
            TowerSim sim = Tower();
            TestTower.Do(sim, Command.SetPolicy(PolicyKind.Recycling, true));
            TestTower.Do(sim, Command.SetPolicy(PolicyKind.RentControl, true));
            Days(sim, 1);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.IsTrue(loaded.PolicyOn(PolicyKind.Recycling));
            Assert.IsFalse(loaded.PolicyOn(PolicyKind.FreeTransit));
            Days(sim, 2); Days(loaded, 2);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash(), "The loaded game runs on as the saved one does.");

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format28SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            for (int k = 0; k < PolicyKinds.Count; k++) Assert.IsFalse(old.PolicyOn((PolicyKind)k));
            Days(old, 1);
            StressTests.AssertSane(old);
        }
    }
}
