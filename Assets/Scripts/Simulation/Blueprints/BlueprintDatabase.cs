using System;
using System.Collections.Generic;
using Game.Simulation.Core;

namespace Game.Simulation.Blueprints
{
    /// <summary>
    /// Immutable set of baked definitions keyed by stable string ID (ADR005). Built once from
    /// blueprint assets (BlueprintBaker) or in code (tests). The simulation reads only this.
    /// </summary>
    public sealed class BlueprintDatabase
    {
        private readonly Dictionary<string, RoomDef> _rooms = new Dictionary<string, RoomDef>(StringComparer.Ordinal);
        private readonly Dictionary<string, TransportDef> _transports = new Dictionary<string, TransportDef>(StringComparer.Ordinal);
        private readonly Dictionary<string, CohortArchetypeDef> _cohorts = new Dictionary<string, CohortArchetypeDef>(StringComparer.Ordinal);
        private readonly List<RoomDef> _roomList = new List<RoomDef>();
        private readonly List<TransportDef> _transportList = new List<TransportDef>();
        private readonly List<CohortArchetypeDef> _cohortList = new List<CohortArchetypeDef>();

        public BalanceDef Balance { get; private set; }

        /// <summary>Sorted by ID.</summary>
        public IReadOnlyList<RoomDef> Rooms { get { return _roomList; } }
        public IReadOnlyList<TransportDef> Transports { get { return _transportList; } }
        public IReadOnlyList<CohortArchetypeDef> Cohorts { get { return _cohortList; } }

        /// <summary>Hash of all definitions, stored in save headers.</summary>
        public string ContentHash { get; private set; }

        public BlueprintDatabase(IEnumerable<RoomDef> rooms, IEnumerable<TransportDef> transports,
            IEnumerable<CohortArchetypeDef> cohorts, BalanceDef balance)
        {
            if (balance == null) throw new ArgumentNullException("balance");
            Balance = balance;
            foreach (var r in rooms) { AddUnique(_rooms, r.Id, r, "room."); _roomList.Add(r); }
            foreach (var t in transports) { AddUnique(_transports, t.Id, t, "transport."); _transportList.Add(t); }
            foreach (var c in cohorts) { AddUnique(_cohorts, c.Id, c, "cohort."); _cohortList.Add(c); }
            _roomList.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            _transportList.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            _cohortList.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var r in _roomList)
            {
                if (r.CohortArchetypeId.Length > 0 && !_cohorts.ContainsKey(r.CohortArchetypeId))
                    throw new ArgumentException("Room '" + r.Id + "' refers to unknown cohort '" + r.CohortArchetypeId + "'.");
                if (r.Width < 1 || r.Depth < 1) throw new ArgumentException("Room '" + r.Id + "' has an empty footprint.");
                if (r.BuildCost < 0 || r.BaseUpkeep < 0 || r.BaseRent < 0) throw new ArgumentException("Room '" + r.Id + "' has a negative money value.");
            }
            foreach (var c in _cohortList)
                foreach (var s in c.Schedules)
                    if (s.HourlyRate == null || s.HourlyRate.Length != GameClock.HoursPerDay)
                        throw new ArgumentException("Cohort '" + c.Id + "' has a schedule without 24 hourly rates.");

            ulong h = StateHasher.Hash(_roomList);
            h = h * 31 + StateHasher.Hash(_transportList);
            h = h * 31 + StateHasher.Hash(_cohortList);
            h = h * 31 + StateHasher.Hash(Balance);
            ContentHash = StateHasher.ToHex(h);
        }

        private static void AddUnique<T>(Dictionary<string, T> map, string id, T def, string prefix)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith(prefix, StringComparison.Ordinal))
                throw new ArgumentException("Blueprint ID '" + id + "' must start with '" + prefix + "'.");
            if (map.ContainsKey(id)) throw new ArgumentException("Duplicate blueprint ID '" + id + "'.");
            map.Add(id, def);
        }

        public bool TryGetRoom(string id, out RoomDef def) { def = null; return id != null && _rooms.TryGetValue(id, out def); }
        public bool TryGetTransport(string id, out TransportDef def) { def = null; return id != null && _transports.TryGetValue(id, out def); }
        public bool TryGetCohort(string id, out CohortArchetypeDef def) { def = null; return id != null && _cohorts.TryGetValue(id, out def); }
    }
}
