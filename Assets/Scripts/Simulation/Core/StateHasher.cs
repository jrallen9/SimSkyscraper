using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;

namespace Game.Simulation.Core
{
    /// <summary>
    /// FNV-1a 64 hash over every serialized field of an object graph. Used for determinism and
    /// save round-trip tests and for the blueprint content hash. Reflection based, so new state
    /// fields are covered without touching this file. Not for use inside a tick.
    /// </summary>
    public static class StateHasher
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        public static ulong Hash(object root)
        {
            ulong h = Offset;
            Visit(root, root == null ? typeof(object) : root.GetType(), ref h);
            return h;
        }

        public static string ToHex(ulong hash)
        {
            return hash.ToString("x16");
        }

        private static void Mix(ref ulong h, ulong v)
        {
            for (int i = 0; i < 8; i++)
            {
                h ^= (v >> (i * 8)) & 0xFF;
                h *= Prime;
            }
        }

        private static void Visit(object value, Type type, ref ulong h)
        {
            if (value == null) { Mix(ref h, 0xDEADUL); return; }
            if (type == typeof(int)) { Mix(ref h, (ulong)(long)(int)value); return; }
            if (type == typeof(long)) { Mix(ref h, (ulong)(long)value); return; }
            if (type == typeof(ulong)) { Mix(ref h, (ulong)value); return; }
            if (type == typeof(bool)) { Mix(ref h, (bool)value ? 1UL : 2UL); return; }
            if (type == typeof(float)) { Mix(ref h, (ulong)(long)BitConverter.SingleToInt32Bits((float)value)); return; }
            if (type == typeof(double)) { Mix(ref h, (ulong)BitConverter.DoubleToInt64Bits((double)value)); return; }
            if (type == typeof(byte)) { Mix(ref h, (byte)value); return; }
            if (type.IsEnum) { Mix(ref h, (ulong)Convert.ToInt64(value)); return; }
            if (type == typeof(string))
            {
                var s = (string)value;
                Mix(ref h, (ulong)s.Length);
                for (int i = 0; i < s.Length; i++) Mix(ref h, s[i]);
                return;
            }
            var list = value as IList;
            if (list != null)
            {
                Type element = ReflectionCache.ElementType(type);
                Mix(ref h, (ulong)list.Count);
                for (int i = 0; i < list.Count; i++) Visit(list[i], element, ref h);
                return;
            }
            FieldInfo[] fields = ReflectionCache.Fields(type);
            for (int i = 0; i < fields.Length; i++) Visit(fields[i].GetValue(value), fields[i].FieldType, ref h);
        }
    }

    /// <summary>Field lists shared by the hasher and the save serializer: public instance fields, declaration order, minus [NonSerialized].</summary>
    public static class ReflectionCache
    {
        // Reflection cache: stays valid for as long as the types are loaded.
        [NoAutoStaticsCleanup]
        private static readonly Dictionary<Type, FieldInfo[]> FieldMap = new Dictionary<Type, FieldInfo[]>();

        public static FieldInfo[] Fields(Type type)
        {
            lock (FieldMap)
            {
                FieldInfo[] fields;
                if (FieldMap.TryGetValue(type, out fields)) return fields;
                var all = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
                var kept = new List<FieldInfo>();
                for (int i = 0; i < all.Length; i++)
                    if (!all[i].IsNotSerialized && !all[i].IsInitOnly && !all[i].IsLiteral) kept.Add(all[i]);
                kept.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                fields = kept.ToArray();
                FieldMap[type] = fields;
                return fields;
            }
        }

        public static Type ElementType(Type listType)
        {
            if (listType.IsArray) return listType.GetElementType();
            if (listType.IsGenericType) return listType.GetGenericArguments()[0];
            return typeof(object);
        }
    }
}
