using System;
using System.Collections.Generic;

namespace Game.Simulation.Core
{
    public interface ISimSystem
    {
        string Name { get; }
        void Run(TowerSim sim);
    }

    /// <summary>
    /// Runs systems in registration order. A system with cadence c and offset o runs on the
    /// ticks where (tick + o) % c == 0 (SystemMap.md section 4).
    /// </summary>
    public sealed class SystemScheduler
    {
        private struct Entry
        {
            public ISimSystem System;
            public int Cadence;
            public int Offset;
        }

        private readonly List<Entry> _entries = new List<Entry>();

        public int Count { get { return _entries.Count; } }

        public void Add(ISimSystem system, int cadence = 1, int offset = 0)
        {
            if (system == null) throw new ArgumentNullException("system");
            if (cadence < 1) throw new ArgumentOutOfRangeException("cadence");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            _entries.Add(new Entry { System = system, Cadence = cadence, Offset = offset });
        }

        /// <summary>
        /// When on, each system's running time is added up (for the debug console and the benchmark).
        /// Timing is a measurement of the machine, never an input to the simulation.
        /// </summary>
        public bool Profiling;
        private long[] _ticksSpent = new long[0];
        private long[] _worst = new long[0];
        private int[] _runs = new int[0];

        public string SystemName(int index) { return _entries[index].System.Name; }
        /// <summary>Milliseconds this system has run for since the last <see cref="ResetProfile"/>.</summary>
        public double TotalMilliseconds(int index) { return index < _ticksSpent.Length ? _ticksSpent[index] * 1000.0 / System.Diagnostics.Stopwatch.Frequency : 0.0; }
        /// <summary>Its slowest single run, in milliseconds.</summary>
        public double WorstMilliseconds(int index) { return index < _worst.Length ? _worst[index] * 1000.0 / System.Diagnostics.Stopwatch.Frequency : 0.0; }
        public int Runs(int index) { return index < _runs.Length ? _runs[index] : 0; }

        public void ResetProfile()
        {
            _ticksSpent = new long[_entries.Count];
            _worst = new long[_entries.Count];
            _runs = new int[_entries.Count];
        }

        public void RunTick(TowerSim sim, long tick)
        {
            bool profiling = Profiling;
            if (profiling && _ticksSpent.Length != _entries.Count) ResetProfile();
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                if (e.Cadence != 1 && (tick + e.Offset) % e.Cadence != 0) continue;
                if (!profiling) { e.System.Run(sim); continue; }
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                e.System.Run(sim);
                long spent = System.Diagnostics.Stopwatch.GetTimestamp() - start;
                _ticksSpent[i] += spent;
                if (spent > _worst[i]) _worst[i] = spent;
                _runs[i]++;
            }
        }
    }
}
