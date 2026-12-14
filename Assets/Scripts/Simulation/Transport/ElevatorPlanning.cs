using System;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Transport
{
    public struct ElevatorEstimate
    {
        /// <summary>Ticks for one car to go up and come back.</summary>
        public float RoundTrip;
        /// <summary>People per tick in one direction.</summary>
        public float Capacity;
        /// <summary>Expected wait at light load, in ticks.</summary>
        public float ExpectWait;
    }

    /// <summary>The planning estimate of Formulas.md section 2. Shown in build previews and used to seed a new elevator's wait average.</summary>
    public static class ElevatorPlanning
    {
        public static ElevatorEstimate Estimate(TransportDef def, int cars, int floorsAboveBase, BalanceDef balance)
        {
            float stops = Math.Min(floorsAboveBase, def.CarCapacity * balance.StopsPerRiderFactor);
            float roundTrip = 2f * floorsAboveBase / def.FloorsPerTick + (stops + 1f) * def.StopTicks +
                              2f * def.CarCapacity * balance.BoardTicksPerPerson;
            return new ElevatorEstimate
            {
                RoundTrip = roundTrip,
                Capacity = cars * def.CarCapacity / roundTrip,
                ExpectWait = roundTrip / (2f * cars),
            };
        }

        /// <summary>Expected wait at a given arrival rate, or a negative value when the bank is over capacity.</summary>
        public static float ExpectWaitAt(ElevatorEstimate estimate, float arrivalsPerTick)
        {
            float utilisation = arrivalsPerTick / estimate.Capacity;
            if (utilisation >= 1f) return -1f;
            return estimate.ExpectWait * (1f + utilisation * utilisation / Math.Max(0.05f, 1f - utilisation));
        }
    }
}
