using System;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Step 0 of Docs/03_Workflows/Specs/FeatureSpec_OutsideEconomyAndOfficeServices.md: how workplace demand behaves as offices and
    /// homes are added. A measurement, not a check (Explicit), so it only runs when asked for by name.
    /// </summary>
    public sealed class DemandMeasurement
    {
        private static string Terms(TowerSim sim)
        {
            DemandState d = sim.State.Demand;
            return "R " + d.Residential.ToString("0.00") + " (bal " + d.Terms[0].Balance.ToString("0.00") + "), "
                 + "C " + d.Commercial.ToString("0.00") + " (bal " + d.Terms[1].Balance.ToString("0.00") + "), "
                 + "W " + d.Workplace.ToString("0.00") + " (bal " + d.Terms[2].Balance.ToString("0.00") + ", raw " + d.Terms[2].Raw.ToString("0.00") + ")";
        }

        [Test, Explicit("A measurement, not a check.")]
        public void MeasureWorkplaceDemandAgainstOfficesAndHomes()
        {
            var report = new StringBuilder();
            foreach (int homes in new[] { 0, 5, 10, 20 })
            {
                report.Append("Ground floor, one lobby, ").Append(homes).Append(" apartments (all let), offices added one at a time (all let), steady state after 10 days:\n");
                int firstNonPositive = -1;
                foreach (int offices in new[] { 1, 2, 3, 4, 5, 6, 8, 10, 12, 16, 20, 24 })
                {
                    TowerSim sim = TestTower.NewSim();
                    TestTower.BuildGround(sim);
                    int homeFloors = (homes + 4) / 5, officeFloors = (offices + 3) / 4, top = homeFloors + officeFloors;
                    int homesLeft = homes, officesLeft = offices;
                    for (int f = 1; f <= top; f++)
                    {
                        sim.Enqueue(TestTower.UpperFloor(f));
                        if (f <= homeFloors)
                            for (int c = 0; c < 15 && homesLeft > 0; c += 3, homesLeft--) sim.Enqueue(Command.PlaceRoom(TestBlueprints.Apartment, c, 0, f));
                        else
                            for (int c = 0; c < 16 && officesLeft > 0; c += 4, officesLeft--) sim.Enqueue(Command.PlaceRoom(TestBlueprints.Office, c, 0, f));
                        sim.Tick();
                    }
                    TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, top, 4));
                    TestTower.OccupyAll(sim);
                    TestTower.Run(sim, 10 * GameClock.TicksPerDay);
                    if (firstNonPositive < 0 && sim.State.Demand.Terms[2].Raw <= 0f) firstNonPositive = offices;
                    report.Append("  ").Append(offices).Append(" offices: ").Append(Terms(sim)).Append('\n');
                }
                report.Append("  workplace raw term first at or below zero with ").Append(firstNonPositive < 0 ? "never (within 12)" : firstNonPositive + " offices").Append('\n');
            }

            foreach (SampleTower kind in new[] { SampleTower.Small, SampleTower.Large })
            {
                TowerSim sim = SampleTowers.Build(kind, TestBlueprints.Build(), 7);
                report.Append(SampleTowers.DisplayName(kind)).Append(", demand by day:\n");
                for (int day = 1; day <= 60; day++)
                {
                    TestTower.Run(sim, GameClock.TicksPerDay);
                    if (day == 1 || day == 3 || day == 5 || day == 10 || day == 30 || day == 60)
                        report.Append("  day ").Append(day).Append(": ").Append(Terms(sim)).Append(", balance ").Append(sim.State.Economy.Balance).Append('\n');
                }
            }
            Console.WriteLine(report.ToString());
            TestContext.Out.WriteLine(report.ToString());
        }
    }
}
