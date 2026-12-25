using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Fields;
using Game.Simulation.Transport;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Who lives in one home, and why (Formulas.md 58): for each worker type, the scores of what that type wants, which of
    /// them counted, the fit they add up to, and the share of the home's working residents who have the skill.
    /// Indexed by <see cref="WorkerType"/>; index 0 (general) holds the people with no skill.
    /// </summary>
    public sealed class HomeProfile
    {
        public readonly float[] Share = new float[WorkerTypes.Count];
        /// <summary>The share the home would have with preferences left out: by its kind and tenant tier alone.</summary>
        public readonly float[] BaseShare = new float[WorkerTypes.Count];
        public readonly float[] Fit = new float[WorkerTypes.Count];
        /// <summary>The share of the home's working residents who have matching work within their reach (Formulas.md 59).</summary>
        public float NearWorkShare;
        /// <summary>What a school or university within reach adds to the type's share (Formulas.md 63): 0, or up to the room's TeachGain.</summary>
        public readonly float[] Taught = new float[WorkerTypes.Count];
        /// <summary>What the fit multiplies the type's share by.</summary>
        public readonly float[] Multiplier = new float[WorkerTypes.Count];
        /// <summary>By type, then by <see cref="ResidentWant"/>: the score 0 to 1, whether the tower offers it at all, and whether it counted.</summary>
        public readonly float[][] Score = new float[WorkerTypes.Count][];
        public readonly bool[][] Offered = new bool[WorkerTypes.Count][];
        public readonly bool[][] Counted = new bool[WorkerTypes.Count][];

        public HomeProfile()
        {
            for (int k = 0; k < WorkerTypes.Count; k++)
            {
                Score[k] = new float[ResidentWants.Count];
                Offered[k] = new bool[ResidentWants.Count];
                Counted[k] = new bool[ResidentWants.Count];
            }
        }
    }

    /// <summary>
    /// Where each type of worker prefers to live (Formulas.md 58). A home has a share of each skilled type among its working
    /// residents: from its kind (a home built for one type, or a mixed one) and its tenant tier, multiplied by how well the home
    /// fits what that type wants. Quiet, height, a quick way out and low rent always count, and so does a matching workplace
    /// within the type's reach once the tower has one: that is what makes a cluster of homes and workplaces worth building.
    /// A clinic, a garden, shops and a lounge count only where they raise the fit, so building one can never lower a home.
    /// Nothing here is saved: it is worked out from the layout each day.
    /// </summary>
    public sealed class ResidentModel
    {
        private const int Nearest = 3;

        private readonly List<RoomState>[] _workplaces = new List<RoomState>[WorkerTypes.Count];
        private readonly List<RoomState> _shops = new List<RoomState>();
        private readonly List<RoomState> _leisure = new List<RoomState>();
        private readonly RoomState[] _near = new RoomState[Nearest];
        private readonly int[] _nearDistance = new int[Nearest];
        private readonly float[] _shopCost = new float[Nearest];
        private readonly float[] _leisureCost = new float[Nearest];
        private readonly float[] _workCost = new float[Nearest];
        private readonly HomeProfile _scratch = new HomeProfile();
        internal HomeProfile Scratch { get { return _scratch; } }
        private readonly int[] _order = new int[ResidentWants.Count];
        // By type: the nearest workplaces of the home last worked out, and how near each is to that type.
        private readonly RoomState[][] _workRoom = new RoomState[WorkerTypes.Count][];
        private readonly float[][] _workNear = new float[WorkerTypes.Count][];
        internal readonly float[] SharesScratch = new float[WorkerTypes.Count];
        /// <summary>Extra skilled people the entrances bring, by worker type, while the skill market is worked out (Formulas.md 64).</summary>
        internal readonly float[] ArrivalScratch = new float[WorkerTypes.Count];

        public ResidentModel()
        {
            for (int k = 0; k < WorkerTypes.Count; k++)
            {
                _workplaces[k] = new List<RoomState>();
                _workRoom[k] = new RoomState[Nearest];
                _workNear[k] = new float[Nearest];
            }
        }

        private readonly List<RoomState> _schools = new List<RoomState>();
        private int[] _school = new int[0];
        private float[] _schoolReach = new float[0];

        /// <summary>
        /// Education (Formulas.md 63). Each home looks to the school and the university that reach it best, each laboratory to the
        /// university that reaches it best, and a room with more people looking to it than it can teach serves all of them
        /// proportionally less, as a clinic does. Worked out from the layout; nothing is saved. Call before <see cref="Shares"/>.
        /// </summary>
        internal void Educate(TowerSim sim)
        {
            List<RoomState> rooms = sim.State.Rooms;
            _schools.Clear();
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState r = rooms[i];
                r.TaughtVocational = 0f; r.TaughtHigher = 0f; r.StudyGain = 0f; r.TaughtRentPremium = 0f; r.Students = 0f; r.ResearchStaffTaught = 0f;
                if (r.Def.Teaches != TeachLevel.None && r.Def.ReachTicks > 0f && r.HasAccess && r.Fault <= 0f) _schools.Add(r);
            }
            if (_schools.Count == 0) return;
            // Three passes of the same shape: homes to schools, homes to universities, laboratories to universities.
            if (_school.Length < rooms.Count) { _school = new int[rooms.Count]; _schoolReach = new float[rooms.Count]; }
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < rooms.Count; i++)
                {
                    RoomState room = rooms[i];
                    _school[i] = -1; _schoolReach[i] = 0f;
                    if (room.Occupancy != OccupancyState.Occupied || !room.HasAccess) continue;
                    float people = pass == 2
                        ? (room.Def.ResearchPerStaff > 0f ? room.Headcount : 0f)
                        : (room.Def.Category == RoomCategory.Residential && room.Cohort != null ? room.OccupantCount * room.Cohort.WorkersPerOccupant : 0f);
                    if (people <= 0f) continue;
                    for (int f = 0; f < _schools.Count; f++)
                    {
                        RoomDef fd = _schools[f].Def;
                        bool fits = pass == 0 ? fd.Teaches == TeachLevel.Vocational && fd.TeachGain > 0f
                                  : pass == 1 ? fd.Teaches == TeachLevel.Higher && fd.TeachGain > 0f
                                  : fd.ResearchGain > 0f;
                        if (!fits) continue;
                        RouteEntry route = sim.FreeFlowRoutes.Get(_schools[f], room);
                        if (!route.Found) continue;
                        // The same fall-off as a resident's own reach (Formulas.md 58): full nearby, nothing at the room's reach, priced without queue waits.
                        float reach = 1f - SimMath.Smoothstep(sim.Balance.ResidentReachSoftStart * fd.ReachTicks, fd.ReachTicks, route.Cost);
                        if (reach > _schoolReach[i]) { _schoolReach[i] = reach; _school[i] = f; }
                    }
                    if (_school[i] < 0) continue;
                    if (pass == 2) _schools[_school[i]].ResearchStaffTaught += people; else _schools[_school[i]].Students += people;
                }
                for (int i = 0; i < rooms.Count; i++)
                {
                    if (_school[i] < 0) continue;
                    RoomState school = _schools[_school[i]];
                    RoomDef fd = school.Def;
                    if (pass == 2) rooms[i].StudyGain = fd.ResearchGain * _schoolReach[i] * Math.Min(1f, fd.ResearchStaffServed / Math.Max(school.ResearchStaffTaught, 1e-6f));
                    else
                    {
                        float served = _schoolReach[i] * Math.Min(1f, fd.StudentCapacity / Math.Max(school.Students, 1e-6f));
                        if (pass == 0) rooms[i].TaughtVocational = fd.TeachGain * served; else rooms[i].TaughtHigher = fd.TeachGain * served;
                        rooms[i].TaughtRentPremium += fd.TeachRentPremium * served;
                    }
                }
            }
        }

        /// <summary>Lists what the tower offers today. Call before <see cref="Shares"/>.</summary>
        internal void Prepare(TowerSim sim)
        {
            for (int k = 0; k < WorkerTypes.Count; k++) _workplaces[k].Clear();
            _shops.Clear();
            _leisure.Clear();
            sim.Fields.EnsureCurrent();
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Occupancy != OccupancyState.Occupied || !room.HasAccess) continue;
                RoomDef def = room.Def;
                if (def.JobSlots > 0 && def.WorkerType != WorkerType.General) _workplaces[(int)def.WorkerType].Add(room);
                if (def.ShopKind == ShopKind.Meals || def.ShopKind == ShopKind.Provisions) _shops.Add(room);
                else if (def.ShopKind == ShopKind.Leisure) _leisure.Add(room);
            }
        }

        /// <summary>
        /// The share of this home's working residents with each skill, into <paramref name="shares"/> (index 0 is left alone).
        /// <paramref name="trained"/> is the training grant's factor. With a profile, also fills in the reasons.
        /// </summary>
        internal void Shares(TowerSim sim, RoomState home, float trained, float[] shares, HomeProfile profile)
        {
            if (profile == null) profile = _scratch;
            BalanceDef balance = sim.Balance;
            RoomDef def = home.Def;
            int tier = home.Tier;

            // What does not depend on the type.
            float quiet = SimMath.Clamp01(1f - home.NuisanceLoad - balance.WearQuietPenalty * SimMath.Smoothstep(balance.WearNuisanceStart, 1f, home.Wear));
            float height = home.Floor <= 0 ? 0f : SimMath.Smoothstep(0f, balance.HeightFullFloor, home.Floor);
            float wayOut = DesirabilitySystem.AccessOf(sim, home);
            double rent = (double)def.BaseRent * balance.TierRentMult(tier) * sim.RentFactor(RoomCategory.Residential) / Math.Max(1, def.OccupantCapacity);
            float lowRent = 1f - SimMath.Smoothstep(balance.RentCheapPerHead, balance.RentDearPerHead, (float)rent);
            bool hasClinic = home.CoverageCounts[(int)ServiceKind.Medical];
            float clinic = hasClinic ? home.Coverage[(int)ServiceKind.Medical] : 0f;
            Costs(sim, home, _shops, _shopCost);
            Costs(sim, home, _leisure, _leisureCost);

            bool typed = def.HousesType != WorkerType.General && def.HousesShare > 0f;
            float main = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                // The type the home is built for first: the other types share what it leaves.
                for (int k = 1; k < WorkerTypes.Count; k++)
                {
                    bool isMain = typed && (int)def.HousesType == k;
                    if (isMain != (pass == 0)) continue;
                    WorkerType type = (WorkerType)k;
                    float reach = balance.ReachOf(type);
                    float[] score = profile.Score[k];
                    bool[] offered = profile.Offered[k], counted = profile.Counted[k];
                    score[(int)ResidentWant.Quiet] = quiet;
                    score[(int)ResidentWant.Height] = height;
                    score[(int)ResidentWant.WayOut] = wayOut;
                    score[(int)ResidentWant.LowRent] = lowRent;
                    Costs(sim, home, _workplaces[k], _workCost, _workRoom[k]);
                    score[(int)ResidentWant.NearWork] = Near(balance, _workCost, reach);
                    for (int i = 0; i < Nearest; i++) _workNear[k][i] = Near1(balance, _workCost[i], reach);
                    score[(int)ResidentWant.Clinic] = clinic;
                    score[(int)ResidentWant.Garden] = home.HasAmenityScore ? home.AmenityScore : 0f;
                    score[(int)ResidentWant.Shops] = Near(balance, _shopCost, reach);
                    score[(int)ResidentWant.Leisure] = Near(balance, _leisureCost, reach);
                    for (int w = 0; w < (int)ResidentWant.NearWork; w++) offered[w] = true;
                    offered[(int)ResidentWant.NearWork] = _workplaces[k].Count > 0;
                    offered[(int)ResidentWant.Clinic] = hasClinic;
                    offered[(int)ResidentWant.Garden] = home.HasAmenityScore;
                    offered[(int)ResidentWant.Shops] = _shops.Count > 0;
                    offered[(int)ResidentWant.Leisure] = _leisure.Count > 0;

                    // Education (Formulas.md 63): a school in reach raises trades and technical skills, a university professional and research ones.
                    float taught = type == WorkerType.Trades || type == WorkerType.Technical ? home.TaughtVocational : home.TaughtHigher;
                    profile.Taught[k] = taught;
                    float trainedK = trained * (1f + taught);
                    float fit = Fit(balance.WantsOf(type), score, offered, counted, _order);
                    float mult = SimMath.Lerp(balance.ResidentFitLow, balance.ResidentFitHigh, fit);
                    profile.Fit[k] = fit;
                    profile.Multiplier[k] = mult;
                    if (isMain)
                    {
                        profile.BaseShare[k] = def.HousesShare * balance.TypedHomeTierShare(tier);
                        main = Math.Min(1f, profile.BaseShare[k] * mult * trainedK);
                        shares[k] = main;
                    }
                    else
                    {
                        profile.BaseShare[k] = balance.HomeSkillShare(type, tier) * (typed ? 1f - def.HousesShare * balance.TypedHomeTierShare(tier) : 1f);
                        shares[k] = balance.HomeSkillShare(type, tier) * mult * trainedK * (1f - main);
                    }
                }
            }
            float skilled = 0f;
            for (int k = 1; k < WorkerTypes.Count; k++) skilled += shares[k];
            if (skilled > 1f)
                for (int k = 1; k < WorkerTypes.Count; k++) shares[k] /= skilled;
            for (int k = 1; k < WorkerTypes.Count; k++) profile.Share[k] = shares[k];
            profile.Share[0] = Math.Max(0f, 1f - Math.Min(1f, skilled));
            float near = 0f;
            for (int k = 1; k < WorkerTypes.Count; k++) near += shares[k] * profile.Score[k][(int)ResidentWant.NearWork];
            profile.NearWorkShare = near;
        }

        /// <summary>
        /// Clusters (Formulas.md 59), for the home <see cref="Shares"/> was last called on: its skilled working residents are
        /// counted as local staff of the nearest workplaces of their type, by how near each is. A resident counts once.
        /// </summary>
        internal void CreditLocalStaff(float workers, float[] shares)
        {
            for (int k = 1; k < WorkerTypes.Count; k++)
            {
                float best = 0f, sum = 0f;
                for (int i = 0; i < Nearest; i++) { float n = _workNear[k][i]; sum += n; if (n > best) best = n; }
                if (sum <= 0f) continue;
                float people = workers * shares[k] * best;
                for (int i = 0; i < Nearest; i++)
                    if (_workNear[k][i] > 0f && _workRoom[k][i] != null) _workRoom[k][i].LocalStaff += people * _workNear[k][i] / sum;
            }
        }

        /// <summary>
        /// The weighted mean of the scores, 0 to 1. Wants before FirstOptional count whenever they are offered. Each of the others counts only where it
        /// raises the mean: taken best first while the next one is above the mean so far, which gives the highest mean any choice of them can.
        /// With no weight at all the fit is the middle, which leaves the share as it is.
        /// </summary>
        internal static float Fit(float[] weights, float[] score, bool[] offered, bool[] counted, int[] order)
        {
            float weight = 0f, sum = 0f;
            int n = 0;
            for (int w = 0; w < ResidentWants.Count; w++)
            {
                counted[w] = false;
                if (weights == null || weights[w] <= 0f || !offered[w]) continue;
                if (w < ResidentWants.FirstOptional) { weight += weights[w]; sum += weights[w] * score[w]; counted[w] = true; }
                else order[n++] = w;
            }
            // Best first; a handful of entries, so a plain insertion sort. Ties keep the order of the list of wants.
            for (int i = 1; i < n; i++)
            {
                int w = order[i], j = i - 1;
                while (j >= 0 && score[order[j]] < score[w]) { order[j + 1] = order[j]; j--; }
                order[j + 1] = w;
            }
            for (int i = 0; i < n; i++)
            {
                int w = order[i];
                if (weight > 0f && score[w] <= sum / weight) break;
                weight += weights[w]; sum += weights[w] * score[w]; counted[w] = true;
            }
            return weight > 0f ? sum / weight : 0.5f;
        }

        /// <summary>
        /// Route costs from the home to the nearest few rooms of a list. Which are nearest is judged by floors and cells apart,
        /// so one home asks for three routes a list and not one for every room in the tower. The routes are priced without queue
        /// waits: how far apart the rooms are, not how busy the elevators were that minute.
        /// </summary>
        private void Costs(TowerSim sim, RoomState home, List<RoomState> list, float[] costs, RoomState[] which = null)
        {
            int found = 0;
            int homeCentre = home.Column * 2 + home.Width;
            for (int i = 0; i < list.Count; i++)
            {
                RoomState other = list[i];
                int distance = Math.Abs(other.Floor - home.Floor) * 16 + Math.Abs(other.Column * 2 + other.Width - homeCentre);
                int at = found;
                while (at > 0 && _nearDistance[at - 1] > distance) at--;
                if (at >= Nearest) continue;
                for (int j = Math.Min(found, Nearest - 1); j > at; j--) { _near[j] = _near[j - 1]; _nearDistance[j] = _nearDistance[j - 1]; }
                _near[at] = other; _nearDistance[at] = distance;
                if (found < Nearest) found++;
            }
            for (int i = 0; i < Nearest; i++)
            {
                costs[i] = float.MaxValue;
                if (which != null) which[i] = i < found ? _near[i] : null;
                if (i >= found || !home.HasAccess) { _near[i] = null; continue; }
                RouteEntry route = sim.FreeFlowRoutes.Get(home, _near[i]);
                if (route.Found) costs[i] = route.Cost;
                _near[i] = null;
            }
        }

        private static float Near1(BalanceDef balance, float cost, float reachTicks)
        {
            if (reachTicks <= 0f || cost == float.MaxValue) return 0f;
            return 1f - SimMath.Smoothstep(balance.ResidentReachSoftStart * reachTicks, reachTicks, cost);
        }

        /// <summary>1 while the nearest is well within reach, falling smoothly to 0 at the reach.</summary>
        private static float Near(BalanceDef balance, float[] costs, float reachTicks)
        {
            if (reachTicks <= 0f) return 0f;
            float best = float.MaxValue;
            for (int i = 0; i < costs.Length; i++) if (costs[i] < best) best = costs[i];
            if (best == float.MaxValue) return 0f;
            return 1f - SimMath.Smoothstep(balance.ResidentReachSoftStart * reachTicks, reachTicks, best);
        }
    }
}
