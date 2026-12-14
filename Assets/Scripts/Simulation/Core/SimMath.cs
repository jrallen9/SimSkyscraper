using System;

namespace Game.Simulation.Core
{
    /// <summary>Helpers from Docs/02_Simulation/Formulas.md section 0.</summary>
    public static class SimMath
    {
        public static float Clamp01(float x)
        {
            return x < 0f ? 0f : (x > 1f ? 1f : x);
        }

        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * Clamp01(t);
        }

        public static float Smoothstep(float a, float b, float x)
        {
            float t = Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static float SoftCap(float x)
        {
            return 1f - (float)Math.Exp(-x);
        }

        /// <summary>Moves v toward target; tau is the time for about 63% of a change to arrive.</summary>
        public static float Approach(float v, float target, float tau, float dt)
        {
            return v + (target - v) * (1f - (float)Math.Exp(-dt / tau));
        }

        /// <summary>Money enters the ledger rounded half away from zero.</summary>
        public static long RoundMoney(double x)
        {
            return (long)Math.Round(x, MidpointRounding.AwayFromZero);
        }

        public static int CeilToInt(float x)
        {
            return (int)Math.Ceiling(x);
        }
    }

    /// <summary>SplitMix64. The state lives in TowerState so it is saved and hashed.</summary>
    public static class SimRandom
    {
        public static ulong NextULong(ref ulong state)
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Uniform integer in [0, exclusiveMax).</summary>
        public static int NextInt(ref ulong state, int exclusiveMax)
        {
            if (exclusiveMax <= 1) return 0;
            return (int)(NextULong(ref state) % (ulong)exclusiveMax);
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public static float NextFloat(ref ulong state)
        {
            return (NextULong(ref state) >> 40) * (1f / 16777216f);
        }
    }
}
