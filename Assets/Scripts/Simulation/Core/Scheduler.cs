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

        public void RunTick(TowerSim sim, long tick)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                if (e.Cadence == 1 || (tick + e.Offset) % e.Cadence == 0) e.System.Run(sim);
            }
        }
    }
}
