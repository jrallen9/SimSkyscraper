using System;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// The outside economy's cycle (Formulas.md 31): two slow waves whose starting phases come from the world seed.
    /// A pure function of the saved phases and the day number, so nothing but the phases is saved and a forecast is honest:
    /// it is the real future value blurred by an error that grows with the days ahead.
    /// </summary>
    internal static class OutsideCycleModel
    {
        /// <summary>A phase 0 to 1 from the seed, without drawing from the simulation's random stream.</summary>
        public static float PhaseFromSeed(ulong seed, ulong which)
        {
            return (float)(Mix(seed + which * 0x9E3779B97F4A7C15UL) >> 40) / (1 << 24);
        }

        private static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>The cycle on a day, -1 to 1.</summary>
        public static float Value(TowerSim sim, int day)
        {
            BalanceDef b = sim.Balance;
            if (b.CycleAmplitudeMax <= 0f || b.CycleLongDays <= 0f || b.CycleShortDays <= 0f) return 0f;
            EconomyState e = sim.State.Economy;
            float amplitude = b.CycleAmplitudeMax * (e.CycleScale > 0f ? e.CycleScale : 1f) * SimMath.Smoothstep(b.CycleQuietDays, b.CycleQuietDays + b.CycleRampDays, day);
            double wave = 0.6 * Math.Sin(2.0 * Math.PI * (day / (double)b.CycleLongDays + e.CyclePhaseLong))
                        + 0.4 * Math.Sin(2.0 * Math.PI * (day / (double)b.CycleShortDays + e.CyclePhaseShort));
            return Math.Max(-1f, Math.Min(1f, (float)(amplitude * wave)));
        }

        public static float Today(TowerSim sim) { return Value(sim, sim.CurrentDay); }

        public static CyclePhase PhaseOf(float today, float tomorrow)
        {
            bool rising = tomorrow >= today;
            if (today >= 0f) return rising ? CyclePhase.Expansion : CyclePhase.Peak;
            return rising ? CyclePhase.Trough : CyclePhase.Contraction;
        }

        /// <summary>Fills the readout: today, the phase and the forecast. Exposure is filled by the business run.</summary>
        public static void Refresh(TowerSim sim)
        {
            BalanceDef b = sim.Balance;
            EconomyState e = sim.State.Economy;
            OutsideEconomy o = e.Outside;
            int day = sim.CurrentDay;
            o.Valid = true;
            o.Day = day;
            o.Cycle = Value(sim, day);
            o.Phase = PhaseOf(o.Cycle, Value(sim, day + 1));
            int n = Math.Max(0, b.ForecastDays);
            if (o.Forecast.Length != n) { o.Forecast = new float[n]; o.ForecastBand = new float[n]; }
            ulong key = (ulong)BitConverter.ToInt32(BitConverter.GetBytes(e.CyclePhaseLong), 0) * 31UL + (ulong)BitConverter.ToInt32(BitConverter.GetBytes(e.CyclePhaseShort), 0);
            for (int k = 0; k < n; k++)
            {
                int target = day + k + 1;
                // The error belongs to the target day, so the forecast for a given day closes in on the truth as the day nears.
                float noise = (float)(Mix(key + (ulong)target * 0x9E3779B97F4A7C15UL) >> 40) / (1 << 23) - 1f;
                float band = b.ForecastErrorPerDay * (k + 1);
                o.ForecastBand[k] = band;
                o.Forecast[k] = Math.Max(-1f, Math.Min(1f, Value(sim, target) + noise * band));
            }
            // The turn ahead, as the player's own forecast shows it: the first day it sits on the other side of the long-run level.
            o.TurnInDays = 0;
            for (int k = 0; k < n && o.TurnInDays == 0; k++)
            {
                // Past the long-run level by more than the forecast may be off that day, so its own error never announces a turn.
                float clear = b.CycleTurnDeadband + o.ForecastBand[k];
                if (o.Cycle >= 0f && o.Forecast[k] < -clear) { o.TurnInDays = k + 1; o.TurnIsDown = true; }
                else if (o.Cycle < 0f && o.Forecast[k] > clear) { o.TurnInDays = k + 1; o.TurnIsDown = false; }
            }
        }
    }
}
