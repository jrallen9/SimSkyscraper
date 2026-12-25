using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The build toolbar's groups and research locks (owner's notes of 25 December 2026): infrastructure, service rooms and
    /// utilities each have their own group, and a locked room can name the research that opens it.
    /// </summary>
    public sealed class BuildMenuTests
    {
        private static BuildGroup Group(BlueprintDatabase blueprints, string id)
        {
            RoomDef def;
            Assert.IsTrue(blueprints.TryGetRoom(id, out def), id);
            return BuildMenu.GroupOf(def);
        }

        [Test]
        public void InfrastructureServiceRoomsAndUtilitiesAreSeparateGroups()
        {
            BlueprintDatabase b = TestBlueprints.Build();
            foreach (string id in new[] { TestBlueprints.Lobby, TestBlueprints.SkyLobby, TestBlueprints.ParkingGarage })
                Assert.AreEqual(BuildGroup.Infrastructure, Group(b, id), id);
            foreach (string id in new[] { TestBlueprints.PowerPlant, TestBlueprints.WaterPlant })
                Assert.AreEqual(BuildGroup.Utilities, Group(b, id), id);
            foreach (string id in new[] { TestBlueprints.SecurityPost, TestBlueprints.Clinic, TestBlueprints.MaintenanceBay, TestBlueprints.LoadingDock,
                         TestBlueprints.Storage, TestBlueprints.Sanitation, TestBlueprints.Kitchen, TestBlueprints.Hydroponics, TestBlueprints.Garden })
                Assert.AreEqual(BuildGroup.Services, Group(b, id), id);
            Assert.AreEqual(BuildGroup.Homes, Group(b, TestBlueprints.Apartment));
            Assert.AreEqual(BuildGroup.Offices, Group(b, TestBlueprints.Office));
            Assert.AreEqual(BuildGroup.Offices, Group(b, TestBlueprints.Laboratory));
            Assert.AreEqual(BuildGroup.Shops, Group(b, TestBlueprints.FoodCounter));
            Assert.AreEqual(BuildGroup.Shops, Group(b, TestBlueprints.Pharmacy));
            Assert.AreEqual(BuildGroup.Shops, Group(b, TestBlueprints.Lounge));
        }

        [Test]
        public void EveryLockedRoomAndTransportNamesTheResearchThatOpensIt()
        {
            BlueprintDatabase b = TestBlueprints.Build();
            int locked = 0;
            var ids = new List<string>();
            foreach (RoomDef r in b.Rooms) ids.Add(r.UnlockId);
            foreach (TransportDef t in b.Transports) ids.Add(t.UnlockId);
            foreach (string id in ids)
            {
                TechNodeDef node = BuildMenu.NodeGranting(b, id);
                if (string.IsNullOrEmpty(id)) { Assert.IsNull(node); continue; }
                locked++;
                Assert.IsNotNull(node, id);
                Assert.IsNotEmpty(node.Title, id);
            }
            Assert.Greater(locked, 0);
            Assert.IsNull(BuildMenu.NodeGranting(b, "unlock.nothing_grants_this"));
        }

        [Test]
        public void TheKitchenIsLockedInANewTowerAndOpenInOneThatStartsWithEverything()
        {
            SimSettings settings = SimSettings.Default(1);
            settings.ResearchStart = true;
            var locked = new TowerSim(TestBlueprints.Build(), settings);
            RoomDef kitchen;
            Assert.IsTrue(locked.Blueprints.TryGetRoom(TestBlueprints.Kitchen, out kitchen));
            Assert.IsFalse(locked.IsUnlocked(kitchen.UnlockId));
            Assert.AreEqual("Shared kitchen", BuildMenu.NodeGranting(locked.Blueprints, kitchen.UnlockId).Title);
            Assert.IsTrue(TestTower.NewSim().IsUnlocked(kitchen.UnlockId));
        }
    }
}
