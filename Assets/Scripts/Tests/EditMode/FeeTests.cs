using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Service fees the player switches on and off (Formulas.md 45).</summary>
    public sealed class FeeTests
    {
        private static TowerSim Stage(out RoomState home)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, 2, 0, 0));
            home = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, home);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SecurityPost, 6, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.MaintenanceBay, 10, 0, 0));
            TestTower.Run(sim, GameClock.TicksPerHour);
            return sim;
        }

        private static long Booked(TowerSim sim, LedgerCategory category)
        {
            long total = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) total += d.Amounts[(int)category];
            return total;
        }

        [Test]
        public void EveryFeeStartsOffAndNothingIsCharged()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            foreach (bool on in sim.State.Economy.FeesOn) Assert.IsFalse(on);
            TestTower.Run(sim, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(0, Booked(sim, LedgerCategory.MaintenanceFee));
            Assert.AreEqual(0, Booked(sim, LedgerCategory.SecurityFee));
            Assert.IsFalse(home.LastBreakdown.Exists(e => e.Factor == FactorId.Fee), "A room that pays no fee is scored as before.");
        }

        [Test]
        public void AFeeSwitchedOnIsChargedToRoomsTheServiceReachesAndBooked()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.SetFee(FeeKind.Security, true)));
            TestTower.Do(sim, Command.SetFee(FeeKind.Security, true));
            Assert.IsTrue(sim.State.Economy.FeesOn[(int)FeeKind.Security]);
            TestTower.Run(sim, GameClock.TicksPerDay);
            long security = Booked(sim, LedgerCategory.SecurityFee);
            Assert.Greater(security, 0, "The home is covered, so it pays.");
            Assert.AreEqual(0, Booked(sim, LedgerCategory.MaintenanceFee), "The maintenance fee is still off.");
            Assert.IsTrue(home.LastBreakdown.Exists(e => e.Factor == FactorId.Fee), "Paying costs a little satisfaction, shown in the breakdown.");
        }

        [Test]
        public void SwitchingAFeeOffStopsTheChargeAndTheDispleasure()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            TestTower.Do(sim, Command.SetFee(FeeKind.Maintenance, true));
            TestTower.Run(sim, GameClock.TicksPerDay);
            long booked = Booked(sim, LedgerCategory.MaintenanceFee);
            Assert.Greater(booked, 0);
            TestTower.Do(sim, Command.SetFee(FeeKind.Maintenance, false));
            TestTower.Run(sim, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(booked, Booked(sim, LedgerCategory.MaintenanceFee), "Nothing more is booked once it is off.");
            Assert.IsFalse(home.LastBreakdown.Exists(e => e.Factor == FactorId.Fee));
        }

        [Test]
        public void ARoomWithNoCoverageOrNobodyInItPaysNothing()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, 2, 0, 0));
            RoomState home = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, home);
            TestTower.Do(sim, Command.SetFee(FeeKind.Security, true));
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(0, Booked(sim, LedgerCategory.SecurityFee), "No security post, so there is nothing to pay for.");
        }

        [Test]
        public void ASaveKeepsWhichFeesAreOnAndAnUnknownFeeIsRefused()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            TestTower.Do(sim, Command.SetFee(FeeKind.Maintenance, true));
            string json = SaveCodec.Save(sim, "0.1.0", "Fees", "");
            TowerSim again; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, TestBlueprints.Build(), out again, out header, out error), error);
            Assert.IsTrue(again.State.Economy.FeesOn[(int)FeeKind.Maintenance]);
            Assert.IsFalse(again.State.Economy.FeesOn[(int)FeeKind.Security]);
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(new Command { Kind = CommandKind.SetFee, Fee = (FeeKind)9 }));
        }

        // ---- The parking fee (Formulas.md 49) ----

        private static TowerSim WithGarage(out RoomState garage)
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.ParkingGarage, 13, 0, 0));
            garage = TestTower.LastRoom(sim);
            return sim;
        }

        [Test]
        public void AGarageIsAnEntranceThatCountsWhoComesInThroughIt()
        {
            RoomState garage;
            TowerSim sim = WithGarage(out garage);
            Assert.IsTrue(sim.Entrances.Contains(garage));
            Assert.AreEqual(0, garage.PassedToday);
            garage.PassedToday = 40;
            Assert.AreEqual(0L, Game.Simulation.Economy.FeeSystem.Collect(sim, FeeKind.Parking), "The fee is off, so the gate takes nothing.");
            TestTower.Do(sim, Command.SetFee(FeeKind.Parking, true));
            Assert.AreEqual(40L * garage.Def.FeePerUse, Game.Simulation.Economy.FeeSystem.Collect(sim, FeeKind.Parking));
        }

        [Test]
        public void TheParkingFeeIsBookedForTheDayAndTheCountStartsAgain()
        {
            RoomState garage;
            TowerSim sim = WithGarage(out garage);
            TestTower.Do(sim, Command.SetFee(FeeKind.Parking, true));
            TestTower.Run(sim, 2 * GameClock.TicksPerDay);
            long booked = Booked(sim, LedgerCategory.ParkingFee);
            Assert.Greater(booked, 0, "People came in through the garage and paid.");
            Assert.AreEqual(0L, booked % garage.Def.FeePerUse, "Every payment is a whole number of gate charges.");
            Assert.Less(garage.PassedToday, 2000, "Today's count is only today's.");
        }

        [Test]
        public void AParkingFeeKeepsSomeOfTheGaragesWorkersAndVisitorsAway()
        {
            RoomState garage;
            TowerSim sim = WithGarage(out garage);
            Assert.AreEqual(1f, Game.Simulation.Economy.FeeSystem.Welcome(sim, garage.Def));
            TestTower.Do(sim, Command.SetFee(FeeKind.Parking, true));
            Assert.AreEqual(1f - sim.Balance.ParkingFeeDeterrent, Game.Simulation.Economy.FeeSystem.Welcome(sim, garage.Def), 1e-5f);
            RoomState lobby = null;
            foreach (RoomState e in sim.Entrances) if (e.Def.FeePerUse <= 0) lobby = e;
            Assert.AreEqual(1f, Game.Simulation.Economy.FeeSystem.Welcome(sim, lobby.Def), "A lobby has no parking to charge for.");
        }

        [Test]
        public void ASaveFromBeforeParkingKeepsItsOtherFeeSwitches()
        {
            RoomState garage;
            TowerSim sim = WithGarage(out garage);
            TestTower.Do(sim, Command.SetFee(FeeKind.Maintenance, true));
            TestTower.Do(sim, Command.SetFee(FeeKind.Parking, true));
            string json = SaveCodec.Save(sim, "0.1.0", "Parking", "");
            TowerSim again; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, TestBlueprints.Build(), out again, out header, out error), error);
            Assert.IsTrue(again.State.Economy.FeesOn[(int)FeeKind.Parking]);
            Assert.IsTrue(again.State.Economy.FeesOn[(int)FeeKind.Maintenance]);
            // A save from before parking has a two-entry list: the switches it had stay, parking reads as off.
            int at = json.IndexOf("\"FeesOn\"");
            Assert.Greater(at, 0);
            int open = json.IndexOf('[', at), close = json.IndexOf(']', open);
            string oldJson = json.Substring(0, open) + "[true, false" + json.Substring(close);
            Assert.IsTrue(SaveCodec.TryLoad(oldJson, TestBlueprints.Build(), out again, out header, out error), error);
            Assert.AreEqual(FeeKinds.Count, again.State.Economy.FeesOn.Length);
            Assert.IsTrue(again.State.Economy.FeesOn[(int)FeeKind.Maintenance]);
            Assert.IsFalse(again.State.Economy.FeesOn[(int)FeeKind.Parking]);
        }

        [Test]
        public void AFormat24SaveLoadsWithParkingOffAndItsOtherFeeSwitchesKept()
        {
            string path = System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format24SmallTower.sav");
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(24, header.SaveFormatVersion, "The header keeps the format the file was written in.");
            Assert.AreEqual(FeeKinds.Count, sim.State.Economy.FeesOn.Length);
            Assert.IsFalse(sim.State.Economy.FeesOn[(int)FeeKind.Parking], "Parking starts off.");
            foreach (RoomState room in sim.State.Rooms) Assert.AreEqual(0, room.PassedToday, "An older entrance has counted nobody.");
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(0L, Booked(sim, LedgerCategory.ParkingFee));
        }
    }
}
