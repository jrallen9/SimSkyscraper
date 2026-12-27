using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Game.Simulation.Blueprints
{
    /// <summary>
    /// Checks a blueprint set before it is baked or built into a release: no negative or non-finite numbers,
    /// no dangling references, no missing text keys. Returns one line per problem; empty means the set is sound.
    /// </summary>
    public static class BlueprintValidator
    {
        /// <summary>The research tree (Formulas.md 53): ids, costs, known prerequisites, no cycle, and nothing held for research that no node grants.</summary>
        /// <summary>Scenarios (Formulas.md 66): each has a deadline, at least one goal, and goals that name things that exist.</summary>
        /// <summary>The owner's pieces (Formulas.md 69): an id, a name, a price and a prestige above zero.</summary>
        public static List<string> ValidateHoldings(IList<HoldingDef> holdings)
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            foreach (HoldingDef h in holdings)
            {
                CheckId(errors, ids, h.Id, "holding.");
                string name = "Holding '" + h.Id + "'";
                if (string.IsNullOrEmpty(h.DisplayNameKey)) errors.Add(name + ": DisplayNameKey is empty.");
                if (h.BasePrice <= 0) errors.Add(name + ": BasePrice must be above zero.");
                if (h.Prestige <= 0) errors.Add(name + ": Prestige must be above zero.");
                if (h.MakeDays < 0) errors.Add(name + ": MakeDays must not be negative.");
                if (h.MakeDays > 0 && h.Class == HoldingClass.Precious) errors.Add(name + ": a precious resource cannot be made to order.");
                if ((int)h.Class < 0 || (int)h.Class >= HoldingClasses.All) errors.Add(name + ": unknown Class.");
            }
            return errors;
        }

        public static List<string> ValidateScenarios(IList<ScenarioDef> scenarios, IList<RoomDef> rooms)
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            var roomIds = new HashSet<string>();
            foreach (RoomDef r in rooms) roomIds.Add(r.Id);
            foreach (ScenarioDef s in scenarios)
            {
                CheckId(errors, ids, s.Id, "scenario.");
                string name = "Scenario '" + s.Id + "'";
                if (string.IsNullOrEmpty(s.DisplayNameKey)) errors.Add(name + ": DisplayNameKey is empty.");
                if (s.DeadlineDays < 1) errors.Add(name + ": DeadlineDays must be at least 1.");
                if (s.StartingLoan < 0 || s.StartingResearch < 0f) errors.Add(name + ": a negative starting loan or research.");
                if (s.GoalMetric == null || s.GoalValue == null || s.GoalSector == null || s.GoalType == null || s.GoalTarget == null ||
                    s.GoalMetric.Length != ScenarioDef.GoalSlots || s.GoalValue.Length != ScenarioDef.GoalSlots || s.GoalSector.Length != ScenarioDef.GoalSlots ||
                    s.GoalType.Length != ScenarioDef.GoalSlots || s.GoalTarget.Length != ScenarioDef.GoalSlots)
                {
                    errors.Add(name + ": every goal column needs " + ScenarioDef.GoalSlots + " slots.");
                    continue;
                }
                int goals = 0;
                for (int i = 0; i < ScenarioDef.GoalSlots; i++)
                {
                    ScenarioMetric m = s.GoalMetric[i];
                    if (m == ScenarioMetric.None) continue;
                    goals++;
                    if (s.GoalValue[i] <= 0) errors.Add(name + " goal " + i + ": GoalValue must be above zero.");
                    if (m == ScenarioMetric.SectorStaff && s.GoalSector[i] == SectorKind.None) errors.Add(name + " goal " + i + ": a sector staff goal needs a GoalSector.");
                    if (m == ScenarioMetric.ResidentsOfType && s.GoalType[i] == WorkerType.General) errors.Add(name + " goal " + i + ": a residents-of-type goal needs a GoalType.");
                    if (m == ScenarioMetric.RoomsBuilt && !roomIds.Contains(s.GoalTarget[i] ?? "")) errors.Add(name + " goal " + i + ": GoalTarget '" + s.GoalTarget[i] + "' is not a room.");
                }
                if (goals == 0) errors.Add(name + ": no goal.");
            }
            return errors;
        }

        public static List<string> ValidateTech(IList<TechNodeDef> tech, IList<RoomDef> rooms, IList<TransportDef> transports)
        {
            var errors = new List<string>();
            var byId = new Dictionary<string, TechNodeDef>();
            var ids = new HashSet<string>();
            var granted = new HashSet<string>();
            foreach (TechNodeDef n in tech)
            {
                CheckId(errors, ids, n.Id, "tech.");
                byId[n.Id] = n;
                granted.Add(n.Id);
                foreach (string u in n.Unlocks) granted.Add(u);
                if (n.ResearchCost < 0) errors.Add("Tech node '" + n.Id + "': ResearchCost is negative.");
                if (string.IsNullOrEmpty(n.DisplayNameKey)) errors.Add("Tech node '" + n.Id + "': DisplayNameKey is empty.");
                if (n.Programme != ProgrammeKind.None)
                {
                    if (n.MaxLevel < 1) errors.Add("Tech node '" + n.Id + "': a programme needs MaxLevel of 1 or more.");
                    if (n.ProgrammeStep <= 0f) errors.Add("Tech node '" + n.Id + "': a programme needs a ProgrammeStep above 0.");
                    if (n.CostGrowth < 1f) errors.Add("Tech node '" + n.Id + "': CostGrowth below 1 would make each level cheaper than the last.");
                    if (n.ResearchCost <= 0) errors.Add("Tech node '" + n.Id + "': a programme that costs nothing could be researched without end.");
                    if (n.Programme == ProgrammeKind.Materials && n.MaxLevel * n.ProgrammeStep > 0.9f) errors.Add("Tech node '" + n.Id + "': the materials programme may slow wear by nine tenths at most.");
                }
            }
            foreach (TechNodeDef n in tech)
            {
                foreach (string p in n.Prerequisites)
                    if (!byId.ContainsKey(p)) errors.Add("Tech node '" + n.Id + "': unknown prerequisite '" + p + "'.");
                // A cycle: walking the prerequisites from a node must never come back to it.
                var seen = new HashSet<string>();
                var stack = new List<string>(n.Prerequisites);
                while (stack.Count > 0)
                {
                    string id = stack[stack.Count - 1];
                    stack.RemoveAt(stack.Count - 1);
                    if (id == n.Id) { errors.Add("Tech node '" + n.Id + "': its prerequisites lead back to itself."); break; }
                    TechNodeDef p;
                    if (!seen.Add(id) || !byId.TryGetValue(id, out p)) continue;
                    stack.AddRange(p.Prerequisites);
                }
            }
            foreach (TechNodeDef n in tech)
                foreach (TechConditionDef c in n.Conditions)
                {
                    if (c.Value <= 0) errors.Add("Tech node '" + n.Id + "': a condition needs a Value above zero.");
                    if (c.Metric == TechMetric.SectorStaff && c.Sector == SectorKind.None) errors.Add("Tech node '" + n.Id + "': a sector staff condition needs a Sector.");
                }
            if (tech.Count > 0)
            {
                bool canResearch = false;
                foreach (RoomDef r in rooms)
                {
                    if (!string.IsNullOrEmpty(r.UnlockId) && !granted.Contains(r.UnlockId)) errors.Add("Room '" + r.Id + "': no tech node grants '" + r.UnlockId + "'.");
                    if (r.ResearchPerStaff > 0f && string.IsNullOrEmpty(r.UnlockId)) canResearch = true;
                }
                if (!canResearch) errors.Add("No room a new tower starts with earns research points, so research could never begin.");
                foreach (TransportDef t in transports)
                    if (!string.IsNullOrEmpty(t.UnlockId) && !granted.Contains(t.UnlockId)) errors.Add("Transport '" + t.Id + "': no tech node grants '" + t.UnlockId + "'.");
            }
            return errors;
        }

        public static List<string> Validate(IList<RoomDef> rooms, IList<TransportDef> transports, IList<CohortArchetypeDef> cohorts, BalanceDef balance)
        {
            var errors = new List<string>();
            var cohortIds = new HashSet<string>();
            foreach (CohortArchetypeDef c in cohorts) cohortIds.Add(c.Id);

            var ids = new HashSet<string>();
            foreach (RoomDef r in rooms)
            {
                string name = "Room '" + r.Id + "'";
                CheckId(errors, ids, r.Id, "room.");
                CheckNumbers(errors, name, r);
                if (string.IsNullOrEmpty(r.DisplayNameKey)) errors.Add(name + ": DisplayNameKey is empty.");
                if (r.Width < 1 || r.Depth < 1) errors.Add(name + ": the footprint is empty.");
                if (r.MinWidth > 0 && r.MaxWidth > 0 && r.MinWidth > r.MaxWidth) errors.Add(name + ": MinWidth is above MaxWidth.");
                if (r.MaxWidth > 0 && r.Width > r.MaxWidth) errors.Add(name + ": Width is above MaxWidth.");
                if (r.MinWidth > 0 && r.Width < r.MinWidth) errors.Add(name + ": Width is below MinWidth.");
                if (!string.IsNullOrEmpty(r.CohortArchetypeId) && !cohortIds.Contains(r.CohortArchetypeId))
                    errors.Add(name + ": unknown cohort '" + r.CohortArchetypeId + "'.");
                if (r.OpenHour > 24 || r.CloseHour > 24) errors.Add(name + ": opening hours run past 24.");
                if (r.MaxTenantTier > 3) errors.Add(name + ": MaxTenantTier is above 3.");
                if (r.HousesShare < 0f || r.HousesShare > 1f) errors.Add(name + ": HousesShare is a share of the working residents and must be from 0 to 1.");
                if (r.VisitorDraw > 0f && r.Category != RoomCategory.Entrance) errors.Add(name + ": VisitorDraw is for an entrance.");
                if (r.ArrivalSize > 0 && r.ArrivalEveryTicks <= 1) errors.Add(name + ": ArrivalSize needs ArrivalEveryTicks above 1; a door with no schedule uses ThroughputPerTick.");
                if (r.ArrivalSkillShare == null || r.ArrivalSkillShare.Length != WorkerTypes.Count) errors.Add(name + ": ArrivalSkillShare needs one slot for each worker type.");
                else
                {
                    float skilled = 0f;
                    for (int k = 0; k < WorkerTypes.Count; k++)
                    {
                        if (r.ArrivalSkillShare[k] < 0f) errors.Add(name + ": ArrivalSkillShare cannot be negative.");
                        if (k > 0) skilled += r.ArrivalSkillShare[k];
                    }
                    if (r.ArrivalSkillShare[0] != 0f) errors.Add(name + ": ArrivalSkillShare has no share for general workers; leave slot 0 at 0.");
                    if (skilled > 1.0001f) errors.Add(name + ": ArrivalSkillShare adds up to more than everyone who rides in.");
                    if (skilled > 0f && (r.Category != RoomCategory.Entrance || r.OutsideWorkerPool <= 0)) errors.Add(name + ": ArrivalSkillShare is for an entrance with outside workers in reach.");
                }
                if ((r.HousesType != WorkerType.General) != (r.HousesShare > 0f)) errors.Add(name + ": a home for one type of worker needs both HousesType and HousesShare.");
                if (r.HousesType != WorkerType.General && r.Category != RoomCategory.Residential) errors.Add(name + ": only a home can house a type of worker.");
                if (r.ProvidesService && (r.ReachTicks <= 0f || r.ServiceCapacity <= 0f)) errors.Add(name + ": a service room needs ReachTicks and ServiceCapacity above zero.");
                if (r.AmenityValue > 0f && r.AmenityRadius <= 0f) errors.Add(name + ": an amenity needs AmenityRadius above zero.");
                if (r.InputSector != SectorKind.None && (r.RevenuePerStaff <= 0 || r.InputInsidePerStaff > r.InputOutsidePerStaff || r.InputOutsidePerStaff <= 0))
                    errors.Add(name + ": a room that buys an input must be a business and the outside price must be set and not below the inside price.");
                if (r.CycleSensitivity > 1f) errors.Add(name + ": CycleSensitivity is a share of revenue and cannot be above 1.");
                if (r.SupplyPerStaff > 0f && r.Sector == SectorKind.None) errors.Add(name + ": a room that supplies others needs a Sector.");
                foreach (EmitterDef e in r.Emitters)
                    if (e.Strength > 0f && e.Radius <= 0f) errors.Add(name + ": an emitter needs Radius above zero.");
            }

            ids.Clear();
            foreach (TransportDef t in transports)
            {
                string name = "Transport '" + t.Id + "'";
                CheckId(errors, ids, t.Id, "transport.");
                CheckNumbers(errors, name, t);
                if (string.IsNullOrEmpty(t.DisplayNameKey)) errors.Add(name + ": DisplayNameKey is empty.");
                if (t.MaxFloorsSpanned < 1) errors.Add(name + ": MaxFloorsSpanned is below 1.");
                if (t.MinFloorsSpanned > t.MaxFloorsSpanned) errors.Add(name + ": MinFloorsSpanned is above MaxFloorsSpanned.");
            }

            ids.Clear();
            foreach (CohortArchetypeDef c in cohorts)
            {
                string name = "Cohort '" + c.Id + "'";
                CheckId(errors, ids, c.Id, "cohort.");
                CheckNumbers(errors, name, c);
            }

            if (balance == null) errors.Add("Balance constants are missing.");
            else
            {
                CheckNumbers(errors, "Balance", balance);
                if (balance.RecoverThreshold < balance.MoveOutThreshold) errors.Add("Balance: RecoverThreshold is below MoveOutThreshold, so grievance could build and drain at once.");
                if (balance.RentSliderMin > balance.RentSliderMax) errors.Add("Balance: RentSliderMin is above RentSliderMax.");
                if (balance.MarginFireLow >= balance.MarginFireHigh || balance.MarginFireHigh > balance.MarginHireLow || balance.MarginHireLow >= balance.MarginHireHigh) errors.Add("Balance: the hiring margins must run FireLow < FireHigh <= HireLow < HireHigh, with a band between letting go and hiring where nothing changes (hysteresis).");
                if (balance.ClusterBonus < 0f || balance.ClusterBonus > 1f || balance.ClusterFullStaff <= 0f) errors.Add("Balance: ClusterBonus is a revenue share between 0 and 1 and ClusterFullStaff must be above zero.");
                if (balance.CycleAmplitudeMax > 1f || balance.JobCycleGain > 1f || balance.SlackCycleGain > 1f || balance.OutsidePriceCycleGain > 1f) errors.Add("Balance: the cycle's amplitude and gains are shares and cannot be above 1.");
                if (balance.CycleAmplitudeMax > 0f && (balance.CycleLongDays <= 0f || balance.CycleShortDays <= 0f)) errors.Add("Balance: the cycle's periods must be above zero.");
                if (balance.SpendShare_Meals + balance.SpendShare_Provisions + balance.SpendShare_Leisure > 1.0001f) errors.Add("Balance: the spending shares of the shop kinds add up to more than 1.");
                if (balance.MinHeadcountShare > 1f) errors.Add("Balance: MinHeadcountShare is a share of job slots and cannot be above 1.");
                if (balance.LevyDefaultRate > balance.LevyRateMax || balance.LevyFree >= balance.LevyMax) errors.Add("Balance: the levy default rate is above the most a player can set, or LevyFree is not below LevyMax.");
                if (balance.FairRentFloor > balance.FairRentCeiling) errors.Add("Balance: FairRentFloor is above FairRentCeiling.");
                if (balance.TierEntryShare_2 > 1f || balance.TierEntryShare_3 > 1f) errors.Add("Balance: a tier entry share is a share of prospects and cannot be above 1.");
                if (balance.TierDemandGain > 1f) errors.Add("Balance: TierDemandGain above 1 would make a tier's share negative when demand is sated.");
                if (balance.TierDown_2 >= balance.TierUp_1 || balance.TierDown_3 >= balance.TierUp_2) errors.Add("Balance: a tier's down threshold must sit below the up threshold beneath it (hysteresis).");
            }
            return errors;
        }

        public static List<string> Validate(BlueprintDatabase db)
        {
            return Validate(new List<RoomDef>(db.Rooms), new List<TransportDef>(db.Transports), new List<CohortArchetypeDef>(db.Cohorts), db.Balance);
        }

        /// <summary>Balance constants that are margins: a business can be below break-even, so these may be below zero.</summary>
        private static bool AllowsNegative(string name)
        {
            return name == "MarginFireLow" || name == "MarginFireHigh" || name == "MarginHireLow" || name == "MarginHireHigh" || name == "MarginNeutral";
        }

        private static void CheckId(List<string> errors, HashSet<string> seen, string id, string prefix)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith(prefix, StringComparison.Ordinal)) errors.Add("Blueprint Id '" + id + "' must start with '" + prefix + "'.");
            else if (!seen.Add(id)) errors.Add("Blueprint Id '" + id + "' is used twice.");
        }

        /// <summary>Every number in a definition, nested lists included, must be finite and not negative.</summary>
        private static void CheckNumbers(List<string> errors, string owner, object value)
        {
            if (value == null) { errors.Add(owner + ": a reference is null."); return; }
            foreach (FieldInfo field in value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.IsNotSerialized || field.IsLiteral) continue;
                CheckValue(errors, owner, field.Name, field.GetValue(value), field.FieldType);
            }
        }

        private static void CheckValue(List<string> errors, string owner, string name, object value, Type type)
        {
            if (type == typeof(string)) { if (value == null) errors.Add(owner + ": " + name + " is null."); return; }
            if (type.IsEnum || type == typeof(bool)) return;
            if (type == typeof(float))
            {
                float f = (float)value;
                if (float.IsNaN(f) || float.IsInfinity(f)) errors.Add(owner + ": " + name + " is not a finite number.");
                else if (f < 0f && !AllowsNegative(name)) errors.Add(owner + ": " + name + " is negative (" + f.ToString("R", CultureInfo.InvariantCulture) + ").");
                return;
            }
            if (type == typeof(int) || type == typeof(long))
            {
                long n = Convert.ToInt64(value, CultureInfo.InvariantCulture);
                if (n < 0) errors.Add(owner + ": " + name + " is negative (" + n.ToString(CultureInfo.InvariantCulture) + ").");
                return;
            }
            if (type.IsPrimitive) return;
            var list = value as IList;
            if (list != null)
            {
                Type element = type.IsArray ? type.GetElementType() : type.IsGenericType ? type.GetGenericArguments()[0] : typeof(object);
                for (int i = 0; i < list.Count; i++) CheckValue(errors, owner, name + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", list[i], element);
                return;
            }
            if (value == null) { errors.Add(owner + ": " + name + " is null."); return; }
            CheckNumbers(errors, owner + "." + name, value);
        }
    }
}
