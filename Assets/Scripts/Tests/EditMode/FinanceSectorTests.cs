using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Finance as a sector (Formulas.md 72): the bank branch, the brokerage and the investment house are ordinary tenants
    /// under the business model, earned through research. What they open for the owner comes in later steps.
    /// </summary>
    public sealed class FinanceSectorTests
    {
        private static readonly string[] Rooms = { TestBlueprints.BankBranch, TestBlueprints.Brokerage, TestBlueprints.InvestmentHouse };

        private static RoomDef Def(BlueprintDatabase db, string id)
        {
            RoomDef def;
            Assert.IsTrue(db.TryGetRoom(id, out def), id);
            return def;
        }

        [Test]
        public void TheThreeRoomsAreProfessionalTenantsThatBuySoftwareAndPayTheServicesLevy()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            RoomDef office = Def(db, TestBlueprints.Office);
            long lastPerJob = 0;
            foreach (string id in Rooms)
            {
                RoomDef def = Def(db, id);
                Assert.AreEqual(SectorKind.Finance, def.Sector, id);
                Assert.AreEqual(SectorKind.Software, def.InputSector, id);
                Assert.AreEqual(WorkerType.Professional, def.WorkerType, id);
                Assert.AreEqual(LevyKind.Services, def.LevyKind, id);
                Assert.AreEqual(RoomCategory.Workplace, def.Category, id);
                Assert.AreEqual(BuildGroup.Offices, BuildMenu.GroupOf(def), id);
                Assert.Less(def.JobSlots, office.JobSlots, id + " has fewer jobs than a plain office.");
                Assert.GreaterOrEqual(def.BaseRent, office.BaseRent, id);
                Assert.Greater(def.RevenuePerStaff, lastPerJob, "Each is worth more by the job than the one before.");
                lastPerJob = def.RevenuePerStaff;
                // At full staff, buying its input in the tower and paying fair rent, it clears a margin of 10 to 22 percent.
                double revenue = (double)def.RevenuePerStaff * def.JobSlots;
                double profit = revenue - (double)(def.WagePerStaff + def.SuppliesPerStaff + def.InputInsidePerStaff) * def.JobSlots - def.BaseRent;
                Assert.That(profit / revenue, Is.InRange(0.10, 0.22), id + " margin");
                Assert.IsTrue(BuildIcons.HasOwnIcon(id), id);
            }
            Assert.Greater(Def(db, TestBlueprints.Brokerage).CycleSensitivity, Def(db, TestBlueprints.BankBranch).CycleSensitivity);
            float most = 0f;
            foreach (RoomDef def in db.Rooms) if (def.Sector != SectorKind.Finance && def.CycleSensitivity > most) most = def.CycleSensitivity;
            Assert.Less(Def(db, TestBlueprints.BankBranch).CycleSensitivity, most, "The bank is steadier than the most cyclical tenant.");
        }

        [Test]
        public void TheyAreEarnedInAChainAndATowerWithEverythingOpenHasThem()
        {
            TowerSim open = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(open);
            foreach (string id in Rooms) Assert.AreEqual(RejectReason.None, open.Validate(Command.PlaceRoom(id, 6, 0, 0)), id);

            TechNodeDef bank, broker, house;
            Assert.IsTrue(open.Blueprints.TryGetTech("tech.banking", out bank));
            Assert.IsTrue(open.Blueprints.TryGetTech("tech.brokerage", out broker));
            Assert.IsTrue(open.Blueprints.TryGetTech("tech.investment_house", out house));
            CollectionAssert.Contains(broker.Prerequisites, bank.Id);
            CollectionAssert.Contains(house.Prerequisites, broker.Id);
            Assert.AreEqual(1, house.Conditions.Count);
            Assert.AreEqual(SectorKind.Software, house.Conditions[0].Sector);
            Assert.Less(bank.ResearchCost, broker.ResearchCost);
            Assert.Less(broker.ResearchCost, house.ResearchCost);
        }

        [Test]
        public void ALetBankBranchBuysFromSoftwareInTheTowerAndFinanceCanBeTheFocus()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.BankBranch, 6, 0, 0));
            RoomState bank = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, bank);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SoftwareSystems, 10, 0, 0));
            RoomState software = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, software);
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.SetFocus(SectorKind.Finance)));
            TestTower.Do(sim, Command.SetFocus(SectorKind.Finance));
            TestTower.Run(sim, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(software.Id, bank.Business.Supplier, "It buys its software in the tower.");
            Assert.Greater(bank.Business.InsideShare, 0.5f);
            Assert.AreEqual(SectorKind.Finance, sim.State.Economy.Focus.Sector);
            StringAssert.Contains(" ", Setting.CompanyName(bank), "It has a firm's name.");
            StressTests.AssertSane(sim);
        }
    }
}
