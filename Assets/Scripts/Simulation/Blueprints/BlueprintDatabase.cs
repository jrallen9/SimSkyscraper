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

        private readonly Dictionary<string, TechNodeDef> _tech = new Dictionary<string, TechNodeDef>(StringComparer.Ordinal);
        private readonly List<TechNodeDef> _techList = new List<TechNodeDef>();
        /// <summary>The research tree (Formulas.md 53), cheapest first and then by id. Empty when a set has none.</summary>
        public IReadOnlyList<TechNodeDef> Tech { get { return _techList; } }
        public bool TryGetTech(string id, out TechNodeDef def) { def = null; return id != null && _tech.TryGetValue(id, out def); }

        private readonly Dictionary<string, ScenarioDef> _scenarios = new Dictionary<string, ScenarioDef>(StringComparer.Ordinal);
        private readonly List<ScenarioDef> _scenarioList = new List<ScenarioDef>();
        /// <summary>
        /// The scenarios (Formulas.md 66), in the order they were given. Empty when a set has none. They are not part of the
        /// content hash: a scenario only sets how a game starts and what ends it, so a changed one never makes a save unreadable.
        /// </summary>
        public IReadOnlyList<ScenarioDef> Scenarios { get { return _scenarioList; } }
        public bool TryGetScenario(string id, out ScenarioDef def) { def = null; return !string.IsNullOrEmpty(id) && _scenarios.TryGetValue(id, out def); }

        private readonly Dictionary<string, HoldingDef> _holdings = new Dictionary<string, HoldingDef>(StringComparer.Ordinal);
        private readonly List<HoldingDef> _holdingList = new List<HoldingDef>();
        /// <summary>
        /// The pieces the owner can hold (Formulas.md 69), cheapest first. Empty when a set has none. Like scenarios they are
        /// not part of the content hash; a save that holds a piece this build does not have is refused with a message, as for a room.
        /// </summary>
        public IReadOnlyList<HoldingDef> Holdings { get { return _holdingList; } }
        private readonly List<HoldingDef> _pieceList = new List<HoldingDef>(), _preciousList = new List<HoldingDef>();
        /// <summary>The single named pieces, cheapest first: what the dealer draws the day's lots from (Formulas.md 69).</summary>
        public IReadOnlyList<HoldingDef> Pieces { get { return _pieceList; } }
        /// <summary>The precious resources, cheapest first (Formulas.md 71).</summary>
        public IReadOnlyList<HoldingDef> Precious { get { return _preciousList; } }
        private readonly List<HoldingDef> _madeList = new List<HoldingDef>();
        /// <summary>The pieces the tower's own businesses make to order (Formulas.md 77), cheapest first. The dealer never offers them.</summary>
        public IReadOnlyList<HoldingDef> MadeToOrder { get { return _madeList; } }
        public bool TryGetHolding(string id, out HoldingDef def) { def = null; return !string.IsNullOrEmpty(id) && _holdings.TryGetValue(id, out def); }

        public BlueprintDatabase(IEnumerable<RoomDef> rooms, IEnumerable<TransportDef> transports,
            IEnumerable<CohortArchetypeDef> cohorts, BalanceDef balance, IEnumerable<TechNodeDef> tech = null, IEnumerable<ScenarioDef> scenarios = null,
            IEnumerable<HoldingDef> holdings = null)
        {
            if (holdings != null) foreach (var piece in holdings) { AddUnique(_holdings, piece.Id, piece, "holding."); _holdingList.Add(piece); }
            _holdingList.Sort((a, b) => a.BasePrice != b.BasePrice ? a.BasePrice.CompareTo(b.BasePrice) : string.CompareOrdinal(a.Id, b.Id));
            foreach (var piece in _holdingList) (piece.Class == HoldingClass.Precious ? _preciousList : piece.MakeDays > 0 ? _madeList : _pieceList).Add(piece);
            if (scenarios != null) foreach (var s in scenarios) { AddUnique(_scenarios, s.Id, s, "scenario."); _scenarioList.Add(s); }
            if (tech != null) foreach (var n in tech) { AddUnique(_tech, n.Id, n, "tech."); _techList.Add(n); }
            _techList.Sort((a, b) => a.ResearchCost != b.ResearchCost ? a.ResearchCost.CompareTo(b.ResearchCost) : string.CompareOrdinal(a.Id, b.Id));
            foreach (var n in _techList)
            {
                if (n.ResearchCost < 0) throw new ArgumentException("Tech node '" + n.Id + "' has a negative cost.");
                foreach (string p in n.Prerequisites)
                    if (!_tech.ContainsKey(p)) throw new ArgumentException("Tech node '" + n.Id + "' needs unknown node '" + p + "'.");
            }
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
            if (_techList.Count > 0) h = h * 31 + StateHasher.Hash(_techList);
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
