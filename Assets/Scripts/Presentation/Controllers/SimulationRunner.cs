using System;
using Game.Simulation.Core;
using UnityEngine;

namespace Game.Presentation.Controllers
{
    /// <summary>
    /// Drives the simulation tick from the frame loop (ADR001). The only place that calls
    /// TowerSim.Tick. Views and UI read state after <see cref="Ticked"/> and change the
    /// simulation only by enqueueing commands here.
    /// </summary>
    public sealed class SimulationRunner : MonoBehaviour
    {
        /// <summary>
        /// Ticks per real second at 1x. One tick is one game minute, so at 2 a game day takes
        /// twelve real minutes at 1x: slow enough to follow one person or one elevator car
        /// (owner playtest, 16 December 2026). The faster speeds are for getting through days.
        /// </summary>
        public float TicksPerSecond = 2f;

        /// <summary>
        /// Upper bound on ticks in one frame. When a frame cannot keep up, the backlog is dropped,
        /// so game time slows down; ticks are never skipped or merged.
        /// </summary>
        public int MaxTicksPerFrame = 8;

        /// <summary>Speeds the player can pick, as multiples of <see cref="TicksPerSecond"/>. 0 is pause.</summary>
        public static int[] AvailableSpeeds { get { return (int[])Speeds.Clone(); } }

        private static readonly int[] Speeds = { 0, 1, 2, 4, 8, 16, 32 };
        private float _accumulator;

        public TowerSim Sim { get; private set; }
        public int Speed { get; private set; }

        /// <summary>Raised once per frame in which at least one tick ran, after the last tick.</summary>
        public event Action Ticked;

        /// <summary>Raised after commands were applied while paused, and after ticks.</summary>
        public event Action StateChanged;

        /// <summary>Raised when the simulation instance is replaced (new game or load).</summary>
        public event Action<TowerSim> SimChanged;

        public event Action<int> SpeedChanged;

        public void SetSim(TowerSim sim)
        {
            Sim = sim;
            _accumulator = 0f;
            if (SimChanged != null) SimChanged(sim);
            if (StateChanged != null) StateChanged();
        }

        public void SetSpeed(int speed)
        {
            if (Array.IndexOf(Speeds, speed) < 0) return;
            if (speed == Speed) return;
            Speed = speed;
            _accumulator = 0f;
            if (SpeedChanged != null) SpeedChanged(speed);
        }

        public int Enqueue(Command command)
        {
            return Sim.Enqueue(command);
        }

        private void Update()
        {
            if (Sim == null) return;
            Step(Time.unscaledDeltaTime);
        }

        /// <summary>Advances by a frame of the given length. Public so tests can drive it without a frame loop.</summary>
        public int Step(float deltaSeconds)
        {
            if (Speed == 0)
            {
                // Building while paused: apply commands without moving the clock.
                if (Sim.State.PendingCommands.Count > 0)
                {
                    Sim.ApplyPendingCommands();
                    if (StateChanged != null) StateChanged();
                }
                return 0;
            }

            _accumulator += deltaSeconds * TicksPerSecond * Speed;
            int ticks = 0;
            while (_accumulator >= 1f && ticks < MaxTicksPerFrame)
            {
                Sim.Tick();
                _accumulator -= 1f;
                ticks++;
            }
            if (_accumulator >= 1f) _accumulator = 0f;

            if (ticks > 0)
            {
                if (Ticked != null) Ticked();
                if (StateChanged != null) StateChanged();
            }
            return ticks;
        }
    }
}
