using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Game.Simulation.Core;

namespace Game.Simulation.Save
{
    public sealed class SaveFormatException : Exception
    {
        public SaveFormatException(string message) : base(message) { }
    }

    public enum JsonKind { Null, Bool, Number, String, Array, Object }

    /// <summary>A parsed JSON value. Numbers keep their text so floats are parsed once, by the binder, at their target type.</summary>
    public sealed class JsonNode
    {
        public JsonKind Kind;
        public string Text;
        public bool Bool;
        public List<JsonNode> Items;
        public List<KeyValuePair<string, JsonNode>> Fields;

        public JsonNode Get(string name)
        {
            if (Fields == null) return null;
            for (int i = 0; i < Fields.Count; i++)
                if (Fields[i].Key == name) return Fields[i].Value;
            return null;
        }
    }

    /// <summary>
    /// The save format's JSON reader and writer (ADR006). Small and dependency-free on purpose:
    /// the simulation assembly references nothing but UnityEngine.CoreModule, and floats are
    /// written with nine significant digits so every value survives a round trip bit for bit.
    /// Objects are written by reflection over public fields; [NonSerialized] fields are skipped.
    /// </summary>
    public static class SaveJson
    {
        // ---- Writing ----

        public static string Write(object root, bool indented = true)
        {
            var sb = new StringBuilder(4096);
            WriteValue(sb, root, root == null ? typeof(object) : root.GetType(), indented, 0);
            return sb.ToString();
        }

        private static void NewLine(StringBuilder sb, bool indented, int depth)
        {
            if (!indented) return;
            sb.Append('\n');
            sb.Append(' ', depth * 2);
        }

        private static void WriteValue(StringBuilder sb, object value, Type type, bool indented, int depth)
        {
            if (value == null) { sb.Append("null"); return; }
            if (type == typeof(string)) { WriteString(sb, (string)value); return; }
            if (type == typeof(bool)) { sb.Append((bool)value ? "true" : "false"); return; }
            if (type == typeof(int)) { sb.Append(((int)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (type == typeof(long)) { sb.Append(((long)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (type == typeof(ulong)) { sb.Append(((ulong)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (type == typeof(byte)) { sb.Append(((byte)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (type == typeof(float))
            {
                float f = (float)value;
                if (float.IsNaN(f) || float.IsInfinity(f)) throw new SaveFormatException("The state holds a value that is not a finite number.");
                sb.Append(f.ToString("G9", CultureInfo.InvariantCulture));
                return;
            }
            if (type == typeof(double))
            {
                double d = (double)value;
                if (double.IsNaN(d) || double.IsInfinity(d)) throw new SaveFormatException("The state holds a value that is not a finite number.");
                sb.Append(d.ToString("G17", CultureInfo.InvariantCulture));
                return;
            }
            if (type.IsEnum) { WriteString(sb, value.ToString()); return; }
            var list = value as IList;
            if (list != null)
            {
                Type element = ReflectionCache.ElementType(type);
                bool simple = element.IsPrimitive || element.IsEnum || element == typeof(string);
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    if (!simple) NewLine(sb, indented, depth + 1);
                    WriteValue(sb, list[i], element, indented, depth + 1);
                }
                if (!simple && list.Count > 0) NewLine(sb, indented, depth);
                sb.Append(']');
                return;
            }
            FieldInfo[] fields = ReflectionCache.Fields(type);
            sb.Append('{');
            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0) sb.Append(',');
                NewLine(sb, indented, depth + 1);
                WriteString(sb, fields[i].Name);
                sb.Append(indented ? ": " : ":");
                WriteValue(sb, fields[i].GetValue(value), fields[i].FieldType, indented, depth + 1);
            }
            if (fields.Length > 0) NewLine(sb, indented, depth);
            sb.Append('}');
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---- Parsing ----

        private const int MaxDepth = 64;

        public static JsonNode Parse(string json)
        {
            if (json == null) throw new SaveFormatException("The save file is empty.");
            int at = 0;
            JsonNode node = ParseValue(json, ref at, 0);
            SkipSpace(json, ref at);
            if (at != json.Length) throw new SaveFormatException("Unexpected text after the end of the save data.");
            return node;
        }

        private static void SkipSpace(string s, ref int at)
        {
            while (at < s.Length && (s[at] == ' ' || s[at] == '\n' || s[at] == '\r' || s[at] == '\t')) at++;
        }

        private static JsonNode ParseValue(string s, ref int at, int depth)
        {
            if (depth > MaxDepth) throw new SaveFormatException("The save data is nested too deeply.");
            SkipSpace(s, ref at);
            if (at >= s.Length) throw new SaveFormatException("The save data ends unexpectedly.");
            char c = s[at];
            if (c == '{')
            {
                var node = new JsonNode { Kind = JsonKind.Object, Fields = new List<KeyValuePair<string, JsonNode>>() };
                at++;
                SkipSpace(s, ref at);
                if (at < s.Length && s[at] == '}') { at++; return node; }
                while (true)
                {
                    SkipSpace(s, ref at);
                    string key = ParseString(s, ref at);
                    SkipSpace(s, ref at);
                    Expect(s, ref at, ':');
                    node.Fields.Add(new KeyValuePair<string, JsonNode>(key, ParseValue(s, ref at, depth + 1)));
                    SkipSpace(s, ref at);
                    if (at < s.Length && s[at] == ',') { at++; continue; }
                    Expect(s, ref at, '}');
                    return node;
                }
            }
            if (c == '[')
            {
                var node = new JsonNode { Kind = JsonKind.Array, Items = new List<JsonNode>() };
                at++;
                SkipSpace(s, ref at);
                if (at < s.Length && s[at] == ']') { at++; return node; }
                while (true)
                {
                    node.Items.Add(ParseValue(s, ref at, depth + 1));
                    SkipSpace(s, ref at);
                    if (at < s.Length && s[at] == ',') { at++; continue; }
                    Expect(s, ref at, ']');
                    return node;
                }
            }
            if (c == '"') return new JsonNode { Kind = JsonKind.String, Text = ParseString(s, ref at) };
            if (Match(s, ref at, "true")) return new JsonNode { Kind = JsonKind.Bool, Bool = true };
            if (Match(s, ref at, "false")) return new JsonNode { Kind = JsonKind.Bool, Bool = false };
            if (Match(s, ref at, "null")) return new JsonNode { Kind = JsonKind.Null };
            int start = at;
            while (at < s.Length && (char.IsDigit(s[at]) || s[at] == '-' || s[at] == '+' || s[at] == '.' || s[at] == 'e' || s[at] == 'E')) at++;
            if (at == start) throw new SaveFormatException("Unexpected character '" + c + "' in the save data.");
            return new JsonNode { Kind = JsonKind.Number, Text = s.Substring(start, at - start) };
        }

        private static bool Match(string s, ref int at, string word)
        {
            if (string.CompareOrdinal(s, at, word, 0, word.Length) != 0) return false;
            at += word.Length;
            return true;
        }

        private static void Expect(string s, ref int at, char c)
        {
            if (at >= s.Length || s[at] != c) throw new SaveFormatException("The save data is malformed: expected '" + c + "'.");
            at++;
        }

        private static string ParseString(string s, ref int at)
        {
            Expect(s, ref at, '"');
            var sb = new StringBuilder();
            while (true)
            {
                if (at >= s.Length) throw new SaveFormatException("The save data ends inside a text value.");
                char c = s[at++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (at >= s.Length) throw new SaveFormatException("The save data ends inside a text value.");
                char e = s[at++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        int code;
                        if (at + 4 > s.Length || !int.TryParse(s.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                            throw new SaveFormatException("The save data has a bad escape sequence.");
                        sb.Append((char)code);
                        at += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
        }

        // ---- Binding ----

        public static T Bind<T>(JsonNode node)
        {
            return (T)Bind(node, typeof(T), typeof(T).Name);
        }

        private static object Bind(JsonNode node, Type type, string where)
        {
            const NumberStyles Integer = NumberStyles.AllowLeadingSign;
            const NumberStyles Real = NumberStyles.Float;
            CultureInfo inv = CultureInfo.InvariantCulture;
            bool isNull = node == null || node.Kind == JsonKind.Null;

            if (type == typeof(string)) return isNull ? "" : Require(node, JsonKind.String, where).Text;
            if (type == typeof(bool)) { if (isNull) return false; if (node.Kind != JsonKind.Bool) throw Bad(where); return node.Bool; }
            if (type == typeof(int)) { int v; if (isNull) return 0; if (!int.TryParse(Require(node, JsonKind.Number, where).Text, Integer, inv, out v)) throw Bad(where); return v; }
            if (type == typeof(long)) { long v; if (isNull) return 0L; if (!long.TryParse(Require(node, JsonKind.Number, where).Text, Integer, inv, out v)) throw Bad(where); return v; }
            if (type == typeof(ulong)) { ulong v; if (isNull) return 0UL; if (!ulong.TryParse(Require(node, JsonKind.Number, where).Text, NumberStyles.None, inv, out v)) throw Bad(where); return v; }
            if (type == typeof(byte)) { byte v; if (isNull) return (byte)0; if (!byte.TryParse(Require(node, JsonKind.Number, where).Text, NumberStyles.None, inv, out v)) throw Bad(where); return v; }
            if (type == typeof(float))
            {
                float v;
                if (isNull) return 0f;
                if (!float.TryParse(Require(node, JsonKind.Number, where).Text, Real, inv, out v) || float.IsNaN(v) || float.IsInfinity(v)) throw Bad(where);
                return v;
            }
            if (type == typeof(double))
            {
                double v;
                if (isNull) return 0.0;
                if (!double.TryParse(Require(node, JsonKind.Number, where).Text, Real, inv, out v) || double.IsNaN(v) || double.IsInfinity(v)) throw Bad(where);
                return v;
            }
            if (type.IsEnum)
            {
                if (isNull) return Activator.CreateInstance(type);
                string name = Require(node, JsonKind.String, where).Text;
                if (!Enum.IsDefined(type, name)) throw new SaveFormatException("The save has an unknown value '" + name + "' at " + where + ".");
                return Enum.Parse(type, name);
            }
            if (type.IsArray)
            {
                Type element = type.GetElementType();
                if (isNull) return Array.CreateInstance(element, 0);
                List<JsonNode> items = Require(node, JsonKind.Array, where).Items;
                Array array = Array.CreateInstance(element, items.Count);
                for (int i = 0; i < items.Count; i++) array.SetValue(Bind(items[i], element, where), i);
                return array;
            }
            if (typeof(IList).IsAssignableFrom(type))
            {
                Type element = ReflectionCache.ElementType(type);
                var list = (IList)Activator.CreateInstance(type);
                if (isNull) return list;
                List<JsonNode> items = Require(node, JsonKind.Array, where).Items;
                for (int i = 0; i < items.Count; i++) list.Add(Bind(items[i], element, where));
                return list;
            }
            object result = Activator.CreateInstance(type);
            if (isNull) return type.IsValueType ? result : null;
            Require(node, JsonKind.Object, where);
            FieldInfo[] fields = ReflectionCache.Fields(type);
            for (int i = 0; i < fields.Length; i++)
            {
                JsonNode child = node.Get(fields[i].Name);
                if (child == null) continue; // a field this save predates keeps its default
                fields[i].SetValue(result, Bind(child, fields[i].FieldType, where + "." + fields[i].Name));
            }
            return result;
        }

        private static JsonNode Require(JsonNode node, JsonKind kind, string where)
        {
            if (node.Kind != kind) throw Bad(where);
            return node;
        }

        private static SaveFormatException Bad(string where)
        {
            return new SaveFormatException("The save has a value of the wrong kind at " + where + ".");
        }
    }
}
