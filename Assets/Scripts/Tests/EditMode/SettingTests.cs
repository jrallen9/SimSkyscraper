using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The setting's names (milestone 4 step S4-09, Docs/00_Context/SettingBrief.md): the names the owner chose are the ones the game uses, and companies are named without touching the simulation.</summary>
    public class SettingTests
    {
        [Test]
        public void TheNamesAreTheOnesTheOwnerChose()
        {
            Assert.AreEqual("Brackwater", Setting.City);
            Assert.AreEqual("the Seawall Commission", Setting.CharterBody);
            Assert.AreEqual("36,000,000 " + Setting.Currency, Setting.Money(36000000));
            Assert.AreEqual("-1,500 " + Setting.Currency, Setting.Money(-1500));
            ScenarioDef red, link;
            BlueprintDatabase db = TestBlueprints.Build();
            Assert.IsTrue(db.TryGetScenario(TestBlueprints.OutOfTheRed, out red));
            Assert.IsTrue(db.TryGetScenario(TestBlueprints.SkyLink, out link));
            StringAssert.Contains("The Seawall Commission", red.Brief);
            StringAssert.Contains(Setting.RailCompany, link.Brief);
        }

        [Test]
        public void ALetWorkplaceHasACompanyNameThatLastsAsLongAsItsTenant()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Large, TestBlueprints.Build(), 3);
            var names = new HashSet<string>();
            int workplaces = 0;
            foreach (RoomState room in sim.State.Rooms)
            {
                string name = Setting.CompanyName(room);
                if (room.Def.Category != RoomCategory.Workplace) { Assert.AreEqual("", name, room.Def.Id + " is not a company."); continue; }
                workplaces++;
                Assert.IsNotEmpty(name);
                Assert.AreEqual(name, Setting.CompanyName(room), "The same tenant, the same name.");
                Assert.AreEqual(name.Trim(), name);
                names.Add(name);
            }
            Assert.Greater(workplaces, 100);
            Assert.Greater(names.Count, 40, "Enough different names that a floor of offices does not read as one firm.");

            // Naming draws nothing from the simulation: the state is the same after as before.
            ulong before = sim.ComputeStateHash();
            foreach (RoomState room in sim.State.Rooms) Setting.CompanyName(room);
            Assert.AreEqual(before, sim.ComputeStateHash());

            RoomState office = null;
            foreach (RoomState room in sim.State.Rooms) if (room.Def.Category == RoomCategory.Workplace) { office = room; break; }
            string first = Setting.CompanyName(office);
            office.Occupancy = OccupancyState.Vacant;
            Assert.AreEqual("", Setting.CompanyName(office), "An empty office has no company.");
            // The next tenant is another firm: find a later vacating day that gives a different name (the first few always do).
            office.Occupancy = OccupancyState.Occupied;
            bool changed = false;
            for (int day = 1; day <= 3 && !changed; day++) { office.VacatedOnDay = day; changed = Setting.CompanyName(office) != first; }
            Assert.IsTrue(changed);

            RoomDef construction;
            Assert.IsTrue(sim.Blueprints.TryGetRoom(TestBlueprints.Construction, out construction));
            var site = new RoomState { Id = 7, BlueprintId = construction.Id, Def = construction, Occupancy = OccupancyState.Occupied };
            string builder = Setting.CompanyName(site);
            Assert.IsTrue(builder.EndsWith(" Construction") || builder.EndsWith(" Builders") || builder.EndsWith(" Works"), builder);
        }
    }
}
