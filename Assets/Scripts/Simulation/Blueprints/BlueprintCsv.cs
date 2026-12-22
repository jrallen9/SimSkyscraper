using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Game.Simulation.Blueprints
{
    /// <summary>
    /// Reads and writes blueprint numbers as CSV, the bulk-editing format (OpenDecisions OD-06, option A).
    /// A table has one row per definition, keyed by Id, and one column per number, flag, enum or text field;
    /// a fixed-size array becomes one column per slot (<c>Sensitivity[0]</c>). Lists of sub-objects (doors, emitters,
    /// schedule curves) stay in the blueprint asset: a spreadsheet cannot hold them cleanly.
    /// Importing only changes definitions that already exist; a new room is still added in the blueprint set first.
    /// </summary>
    public static class BlueprintCsv
    {
        private const string KeyColumn = "Id";

        /// <summary>One table: a header row, then one row per definition, columns in declaration order.</summary>
        public static string Export<T>(IList<T> defs) where T : class
        {
            List<Column> columns = Columns(typeof(T), defs.Count > 0 ? defs[0] : null);
            var sb = new StringBuilder();
            for (int c = 0; c < columns.Count; c++) { if (c > 0) sb.Append(','); sb.Append(Quote(columns[c].Name)); }
            sb.Append('\n');
            for (int r = 0; r < defs.Count; r++)
            {
                for (int c = 0; c < columns.Count; c++) { if (c > 0) sb.Append(','); sb.Append(Quote(columns[c].Read(defs[r]))); }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>A two-column table (Key, Value) for a single object such as the balance constants.</summary>
        public static string ExportSingle(object def)
        {
            List<Column> columns = Columns(def.GetType(), def);
            var sb = new StringBuilder("Key,Value\n");
            for (int c = 0; c < columns.Count; c++)
                sb.Append(Quote(columns[c].Name)).Append(',').Append(Quote(columns[c].Read(def))).Append('\n');
            return sb.ToString();
        }

        /// <summary>Writes the table's values into the matching definitions. Returns what was wrong; empty means all applied.</summary>
        public static List<string> Apply<T>(string csv, IList<T> defs, string tableName) where T : class
        {
            var errors = new List<string>();
            List<List<string>> rows = Parse(csv);
            if (rows.Count == 0) { errors.Add(tableName + ": the table is empty."); return errors; }
            List<string> header = rows[0];
            int keyIndex = header.IndexOf(KeyColumn);
            if (keyIndex < 0) { errors.Add(tableName + ": no '" + KeyColumn + "' column."); return errors; }

            var byName = new Dictionary<string, Column>();
            foreach (Column column in Columns(typeof(T), defs.Count > 0 ? defs[0] : null)) byName[column.Name] = column;
            var targets = new Column[header.Count];
            for (int c = 0; c < header.Count; c++)
            {
                if (c == keyIndex) continue;
                if (!byName.TryGetValue(header[c], out targets[c])) errors.Add(tableName + ": unknown column '" + header[c] + "'.");
            }

            FieldInfo idField = typeof(T).GetField(KeyColumn);
            var byId = new Dictionary<string, T>();
            for (int i = 0; i < defs.Count; i++) byId[(string)idField.GetValue(defs[i])] = defs[i];
            var seen = new HashSet<string>();
            for (int r = 1; r < rows.Count; r++)
            {
                List<string> row = rows[r];
                if (row.Count == 1 && row[0].Length == 0) continue;
                if (row.Count != header.Count) { errors.Add(tableName + " row " + (r + 1) + ": " + row.Count + " cells, the header has " + header.Count + "."); continue; }
                string id = row[keyIndex];
                T def;
                if (!byId.TryGetValue(id, out def)) { errors.Add(tableName + " row " + (r + 1) + ": no definition with Id '" + id + "'."); continue; }
                if (!seen.Add(id)) { errors.Add(tableName + " row " + (r + 1) + ": Id '" + id + "' appears twice."); continue; }
                for (int c = 0; c < header.Count; c++)
                {
                    if (targets[c] == null) continue;
                    string problem = targets[c].Write(def, row[c]);
                    if (problem != null) errors.Add(tableName + " row " + (r + 1) + " (" + id + "), " + header[c] + ": " + problem);
                }
            }
            return errors;
        }

        /// <summary>Writes a Key, Value table into one object.</summary>
        public static List<string> ApplySingle(string csv, object def, string tableName)
        {
            var errors = new List<string>();
            List<List<string>> rows = Parse(csv);
            var byName = new Dictionary<string, Column>();
            foreach (Column column in Columns(def.GetType(), def)) byName[column.Name] = column;
            var seen = new HashSet<string>();
            for (int r = 1; r < rows.Count; r++)
            {
                List<string> row = rows[r];
                if (row.Count == 1 && row[0].Length == 0) continue;
                if (row.Count != 2) { errors.Add(tableName + " row " + (r + 1) + ": expected Key,Value."); continue; }
                Column column;
                if (!byName.TryGetValue(row[0], out column)) { errors.Add(tableName + " row " + (r + 1) + ": unknown key '" + row[0] + "'."); continue; }
                if (!seen.Add(row[0])) { errors.Add(tableName + " row " + (r + 1) + ": key '" + row[0] + "' appears twice."); continue; }
                string problem = column.Write(def, row[1]);
                if (problem != null) errors.Add(tableName + " row " + (r + 1) + ", " + row[0] + ": " + problem);
            }
            return errors;
        }

        /// <summary>Splits CSV text into rows of cells. Handles quoted cells, doubled quotes, and both line endings.</summary>
        public static List<List<string>> Parse(string csv)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false, any = false;
            for (int i = 0; i < csv.Length; i++)
            {
                char ch = csv[i];
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < csv.Length && csv[i + 1] == '"') { cell.Append('"'); i++; }
                        else quoted = false;
                    }
                    else cell.Append(ch);
                    continue;
                }
                if (ch == '"') { quoted = true; any = true; }
                else if (ch == ',') { row.Add(cell.ToString()); cell.Length = 0; any = true; }
                else if (ch == '\n' || ch == '\r')
                {
                    if (ch == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n') i++;
                    if (any || cell.Length > 0) { row.Add(cell.ToString()); rows.Add(row); }
                    row = new List<string>(); cell.Length = 0; any = false;
                }
                else if (ch == '\uFEFF' && i == 0) { }
                else cell.Append(ch);
            }
            if (any || cell.Length > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }

        private static string Quote(string text)
        {
            if (text.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>The editable columns of a type. A sample object gives the length of its fixed arrays.</summary>
        private static List<Column> Columns(Type type, object sample)
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            Array.Sort(fields, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
            var columns = new List<Column>();
            foreach (FieldInfo field in fields)
            {
                if (field.IsNotSerialized || field.IsInitOnly || field.IsLiteral) continue;
                if (IsScalar(field.FieldType)) { columns.Add(new Column(field.Name, field, -1)); continue; }
                if (field.FieldType.IsArray && IsScalar(field.FieldType.GetElementType()))
                {
                    var array = sample == null ? null : (Array)field.GetValue(sample);
                    int length = array == null ? 0 : array.Length;
                    for (int i = 0; i < length; i++) columns.Add(new Column(field.Name + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", field, i));
                }
            }
            return columns;
        }

        private static bool IsScalar(Type type)
        {
            return type.IsPrimitive || type.IsEnum || type == typeof(string);
        }

        private sealed class Column
        {
            public readonly string Name;
            private readonly FieldInfo _field;
            private readonly int _slot;

            public Column(string name, FieldInfo field, int slot) { Name = name; _field = field; _slot = slot; }

            private Type ValueType { get { return _slot < 0 ? _field.FieldType : _field.FieldType.GetElementType(); } }

            public string Read(object def)
            {
                object value = _field.GetValue(def);
                if (_slot >= 0)
                {
                    var list = (IList)value;
                    value = list != null && _slot < list.Count ? list[_slot] : Activator.CreateInstance(ValueType);
                }
                Type type = ValueType;
                if (type == typeof(string)) return (string)value ?? "";
                if (type == typeof(bool)) return (bool)value ? "true" : "false";
                if (type.IsEnum) return value.ToString();
                if (type == typeof(float)) return ((float)value).ToString("R", CultureInfo.InvariantCulture);
                if (type == typeof(double)) return ((double)value).ToString("R", CultureInfo.InvariantCulture);
                return Convert.ToString(value, CultureInfo.InvariantCulture);
            }

            /// <summary>Returns null when the cell was written, otherwise what was wrong with it.</summary>
            public string Write(object def, string text)
            {
                object value;
                string problem = ParseCell(text.Trim(), ValueType, out value);
                if (problem != null) return problem;
                if (_slot < 0) { _field.SetValue(def, value); return null; }
                var list = (IList)_field.GetValue(def);
                if (list == null || _slot >= list.Count) return "the array has no slot " + _slot.ToString(CultureInfo.InvariantCulture) + ".";
                list[_slot] = value;
                return null;
            }

            private static string ParseCell(string text, Type type, out object value)
            {
                value = null;
                const NumberStyles Whole = NumberStyles.AllowLeadingSign;
                const NumberStyles Real = NumberStyles.Float;
                CultureInfo inv = CultureInfo.InvariantCulture;
                if (type == typeof(string)) { value = text; return null; }
                if (type == typeof(bool))
                {
                    string lower = text.ToLowerInvariant();
                    if (lower == "true" || lower == "1" || lower == "yes") { value = true; return null; }
                    if (lower == "false" || lower == "0" || lower == "no" || lower.Length == 0) { value = false; return null; }
                    return "'" + text + "' is not true or false.";
                }
                if (type.IsEnum)
                {
                    // A flags enum lists its names with commas: "GroundOnly, MinFloor".
                    string[] names = Enum.GetNames(type);
                    bool known = text.Length > 0;
                    foreach (string part in text.Split(','))
                        if (Array.IndexOf(names, part.Trim()) < 0) known = false;
                    if (known) { value = Enum.Parse(type, text); return null; }
                    return "'" + text + "' is not one of " + string.Join(", ", Enum.GetNames(type)) + ".";
                }
                if (type == typeof(int)) { int v; if (int.TryParse(text, Whole, inv, out v)) { value = v; return null; } return "'" + text + "' is not a whole number."; }
                if (type == typeof(long)) { long v; if (long.TryParse(text, Whole, inv, out v)) { value = v; return null; } return "'" + text + "' is not a whole number."; }
                if (type == typeof(float))
                {
                    float v;
                    if (float.TryParse(text, Real, inv, out v) && !float.IsNaN(v) && !float.IsInfinity(v)) { value = v; return null; }
                    return "'" + text + "' is not a number.";
                }
                if (type == typeof(double))
                {
                    double v;
                    if (double.TryParse(text, Real, inv, out v) && !double.IsNaN(v) && !double.IsInfinity(v)) { value = v; return null; }
                    return "'" + text + "' is not a number.";
                }
                return "columns of type " + type.Name + " cannot be imported.";
            }
        }
    }
}
