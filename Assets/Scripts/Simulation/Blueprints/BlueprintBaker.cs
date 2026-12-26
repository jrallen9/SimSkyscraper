using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Simulation.Core;

namespace Game.Simulation.Blueprints
{
    /// <summary>Turns blueprint assets into an immutable BlueprintDatabase. Definitions are deep-copied so the simulation never holds an asset's own object.</summary>
    public static class BlueprintBaker
    {
        public static BlueprintDatabase Bake(BlueprintCatalog catalog)
        {
            if (catalog == null) throw new ArgumentNullException("catalog");
            if (catalog.Balance == null) throw new ArgumentException("The blueprint catalog has no balance constants asset.");
            return Bake(catalog.Rooms, catalog.Transports, catalog.Cohorts, catalog.Balance, catalog.Tech, catalog.Scenarios, catalog.Holdings);
        }

        public static BlueprintDatabase Bake(IEnumerable<RoomBlueprint> rooms, IEnumerable<TransportBlueprint> transports,
            IEnumerable<CohortArchetypeBlueprint> cohorts, BalanceConstantsBlueprint balance, IEnumerable<TechNodeBlueprint> tech = null,
            IEnumerable<ScenarioBlueprint> scenarios = null, IEnumerable<HoldingBlueprint> holdings = null)
        {
            var roomDefs = new List<RoomDef>();
            var transportDefs = new List<TransportDef>();
            var cohortDefs = new List<CohortArchetypeDef>();
            foreach (var r in rooms) if (r != null) roomDefs.Add(DeepCopy(r.Definition));
            foreach (var t in transports) if (t != null) transportDefs.Add(DeepCopy(t.Definition));
            foreach (var c in cohorts) if (c != null) cohortDefs.Add(DeepCopy(c.Definition));
            var techDefs = new List<TechNodeDef>();
            if (tech != null) foreach (var n in tech) if (n != null) techDefs.Add(DeepCopy(n.Definition));
            var scenarioDefs = new List<ScenarioDef>();
            if (scenarios != null) foreach (var s in scenarios) if (s != null) scenarioDefs.Add(DeepCopy(s.Definition));
            var holdingDefs = new List<HoldingDef>();
            if (holdings != null) foreach (var h in holdings) if (h != null) holdingDefs.Add(DeepCopy(h.Definition));
            return new BlueprintDatabase(roomDefs, transportDefs, cohortDefs, DeepCopy(balance.Constants), techDefs, scenarioDefs, holdingDefs);
        }

        public static T DeepCopy<T>(T source)
        {
            return (T)Copy(source, typeof(T));
        }

        private static object Copy(object value, Type type)
        {
            if (type == typeof(string)) return value ?? "";
            if (type.IsPrimitive || type.IsEnum) return value;
            if (type.IsArray)
            {
                Type element = type.GetElementType();
                var source = (Array)value;
                var copy = Array.CreateInstance(element, source == null ? 0 : source.Length);
                for (int i = 0; i < copy.Length; i++) copy.SetValue(Copy(source.GetValue(i), element), i);
                return copy;
            }
            if (typeof(IList).IsAssignableFrom(type))
            {
                Type element = ReflectionCache.ElementType(type);
                var copy = (IList)Activator.CreateInstance(type);
                var source = (IList)value;
                if (source != null)
                    for (int i = 0; i < source.Count; i++) copy.Add(Copy(source[i], element));
                return copy;
            }
            object result = Activator.CreateInstance(type);
            if (value == null) return result;
            FieldInfo[] fields = ReflectionCache.Fields(type);
            for (int i = 0; i < fields.Length; i++)
                fields[i].SetValue(result, Copy(fields[i].GetValue(value), fields[i].FieldType));
            return result;
        }
    }
}
