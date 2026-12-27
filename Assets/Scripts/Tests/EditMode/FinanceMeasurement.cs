using System.Collections.Generic;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Step F0 of the finance, investments and owner's wealth specification: the numbers its section 5.5 worked out by hand,
    /// measured on the full tower of milestone 4. Nothing here checks anything; the report is what the later steps are sized against.
    /// </summary>
    public sealed class FinanceMeasurement
    {
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureTenantProfitSurplusAndCash()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
            {
                MilestoneFourTests.Full full = MilestoneFourTests.GrowFull(seed, 60, 1, true, null);
                TowerSim sim = full.Grown.Sim;
                int sectors = 9;
                var profit = new double[sectors]; var revenue = new double[sectors]; var levy = new double[sectors]; var rent = new double[sectors];
                var lowest = new double[sectors]; var highest = new double[sectors];
                var slots = new int[sectors]; var rooms = new int[sectors];
                for (int k = 0; k < sectors; k++) { lowest[k] = double.MaxValue; highest[k] = double.MinValue; }
                const int Days = 60;
                report.Append("Seed ").Append(seed).Append(", days 60 to 120 left to the bot, tree done day ").Append(full.TreeDoneDay).Append(", upper done day ").Append(full.UpperDoneDay).Append(":\n");
                long cashStart = sim.State.Economy.Balance;
                for (int day = 0; day < Days; day++)
                {
                    for (int tick = 0; tick < GameClock.TicksPerDay; tick++)
                    {
                        if (tick % GameClock.TicksPerHour == 0) TuningMeasurement.BuildHour(full.Grown, true);
                        sim.Tick();
                    }
                    var today = new double[sectors];
                    for (int k = 0; k < sectors; k++) { slots[k] = 0; rooms[k] = 0; }
                    foreach (RoomState r in sim.State.Rooms)
                    {
                        if (r.Def.RevenuePerStaff <= 0 || r.Occupancy != OccupancyState.Occupied || !r.Business.Valid) continue;
                        int k = (int)r.Def.Sector;
                        today[k] += r.Business.Profit; profit[k] += r.Business.Profit; revenue[k] += r.Business.Revenue; levy[k] += r.Business.Levy; rent[k] += r.Business.Rent;
                        slots[k] += r.Def.JobSlots; rooms[k]++;
                    }
                    for (int k = 0; k < sectors; k++) { if (today[k] < lowest[k]) lowest[k] = today[k]; if (today[k] > highest[k]) highest[k] = today[k]; }
                }
                double allProfit = 0, allLow = 0, allHigh = 0;
                for (int k = 0; k < sectors; k++)
                {
                    if (rooms[k] == 0) continue;
                    allProfit += profit[k] / Days; allLow += lowest[k]; allHigh += highest[k];
                    report.Append("  ").Append(((SectorKind)k).ToString().PadRight(18)).Append(" rooms ").Append(rooms[k]).Append(" job slots ").Append(slots[k])
                          .Append(" profit/day ").Append((profit[k] / Days / 1000).ToString("0")).Append("k (lowest ").Append((lowest[k] / 1000).ToString("0")).Append("k, highest ").Append((highest[k] / 1000).ToString("0"))
                          .Append("k) revenue ").Append((revenue[k] / Days / 1000).ToString("0")).Append("k rent ").Append((rent[k] / Days / 1000).ToString("0")).Append("k levy ").Append((levy[k] / Days / 1000).ToString("0")).Append("k\n");
                }
                // The ledger keeps fewer days than this run, so the surplus is read from the cash itself (the bot builds almost nothing after day 60).
                long net = (sim.State.Economy.Balance - cashStart) / Days;
                report.Append("  all tenant businesses: profit/day ").Append((allProfit / 1000).ToString("0")).Append("k (sum of lowest days ").Append((allLow / 1000).ToString("0")).Append("k, of highest ").Append((allHigh / 1000).ToString("0")).Append("k)\n");
                report.Append("  cash gained a day ").Append(net / 1000).Append("k; cash ").Append(cashStart / 1000000).Append("M on day 60, ").Append(sim.State.Economy.Balance / 1000000).Append("M on day 120\n");
                report.Append("  a full position at 40%: costs ").Append((0.4 * 60 * allProfit / 1000000).ToString("0.0")).Append("M, pays ").Append((0.4 * 0.8 * allProfit / 1000).ToString("0")).Append("k a day, ")
                      .Append((100 * 0.4 * 0.8 * allProfit / net).ToString("0.0")).Append("% of net\n");
                StressTests.AssertSane(sim);
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        /// <summary>Step F7: what a full position in every sector fund costs and pays at outside terms, on the same tower.</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureSectorFundsAtOutsideTerms() { MeasureFunds(false); }

        /// <summary>
        /// Step F8: the same with every fund managed. The grown tower has no investment house, so the outside terms are
        /// set to the managed ones for the run, which is what three staffed houses give its eight sectors.
        /// </summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureSectorFundsManaged() { MeasureFunds(true); }

        private static void MeasureFunds(bool managed)
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
            {
                MilestoneFourTests.Full full = MilestoneFourTests.GrowFull(seed, 60, 1, true, null);
                TowerSim sim = full.Grown.Sim;
                if (managed) { sim.Balance.StakeCapOutside = sim.Balance.StakeCapManaged; sim.Balance.FundSpreadOutside = sim.Balance.FundSpreadManaged; }
                for (int k = 0; k < SectorKinds.Count; k++) sim.Enqueue(Command.SetFundTarget((SectorKind)k, 1f));
                const int Days = 90;
                long spent = 0, dividends = 0, lowest = long.MaxValue, highest = 0, cashStart = sim.State.Economy.Balance;
                double priceLow = double.MaxValue, priceHigh = 0;
                for (int day = 0; day < Days; day++)
                {
                    for (int tick = 0; tick < GameClock.TicksPerDay; tick++)
                    {
                        if (tick % GameClock.TicksPerHour == 0) TuningMeasurement.BuildHour(full.Grown, true);
                        sim.Tick();
                    }
                    var days = sim.State.Economy.LedgerDays;
                    LedgerDay last = days[days.Count - 1];
                    spent -= last.Amounts[(int)LedgerCategory.Holdings];
                    long paid = last.Amounts[(int)LedgerCategory.Investments];
                    if (day >= 30) { dividends += paid; if (paid < lowest) lowest = paid; if (paid > highest) highest = paid; }
                    double price = sim.FundPricePerJob(SectorKind.Construction);
                    if (day >= 30) { if (price < priceLow) priceLow = price; if (price > priceHigh) priceHigh = price; }
                    if (day == 5 || day == 14 || day == 29 || day == Days - 1)
                        report.Append("  seed ").Append(seed).Append(" day ").Append(day + 1).Append(": spent ").Append((spent / 1000000.0).ToString("0.0")).Append("M, would sell for ")
                              .Append((sim.FundsSaleValue / 1000000.0).ToString("0.0")).Append("M, paid today ").Append((paid / 1000).ToString("0")).Append("k\n");
                }
                report.Append("  seed ").Append(seed).Append(": full position cost ").Append((spent / 1000000.0).ToString("0.0")).Append("M; dividends after duty, days 31 to 90: ")
                      .Append((dividends / 60 / 1000).ToString("0")).Append("k a day (lowest ").Append((lowest / 1000).ToString("0")).Append("k, highest ").Append((highest / 1000).ToString("0"))
                      .Append("k); back in ").Append((spent / System.Math.Max(1.0, dividends / 60.0)).ToString("0")).Append(" days; cash gained a day ").Append(((sim.State.Economy.Balance - cashStart + spent) / Days / 1000).ToString("0"))
                      .Append("k; construction price a job ").Append(priceLow.ToString("0")).Append(" to ").Append(priceHigh.ToString("0")).Append("\n");
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }
    }
}
