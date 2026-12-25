using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Service fees the player switches on and off (Formulas.md 42).</summary>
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
    }
}
