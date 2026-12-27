using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Game.Simulation.Save;
using Unity.Scripting.LifecycleManagement;

namespace Game.Simulation.Core
{
    /// <summary>
    /// Every word the player reads comes from here (Sprint5.md S5-03, ADR010). The code names a key and the table gives
    /// the words: <c>Loc.T("budget.title")</c>, or with values <c>Loc.T("hud.floor_n", floor)</c> where the table holds
    /// "Floor {0}". The table is a flat JSON object, one file for each language under Assets/Resources/Text. This class
    /// reads no file itself: the presentation layer, the tools and the tests hand it the text of one.
    ///
    /// It is words only. Nothing in the simulation reads a looked-up string back, and a save holds none of them.
    /// </summary>
    public static class Loc
    {
        /// <summary>The language the game is written in, and the name of its table.</summary>
        public const string SourceLanguage = "en";

        // Kept across a Play session without a domain reload: the table is read once and is the same every time.
        [NoAutoStaticsCleanup] private static Dictionary<string, string> _table = new Dictionary<string, string>();
        [NoAutoStaticsCleanup] private static Dictionary<string, string> _pseudo = new Dictionary<string, string>();
        [NoAutoStaticsCleanup] private static readonly HashSet<string> _missing = new HashSet<string>();
        [NoAutoStaticsCleanup] private static bool _testLanguage;
        [NoAutoStaticsCleanup] private static string _language = "";
        [NoAutoStaticsCleanup] private static Func<string> _source;

        /// <summary>The language of the loaded table, or an empty string before one is loaded.</summary>
        public static string Language { get { return _language; } }
        public static bool Loaded { get { return _table.Count > 0; } }
        public static int Count { get { return _table.Count; } }

        /// <summary>
        /// Where the table comes from when a word is asked for before anything was loaded: a function that returns the
        /// JSON of the source language. The presentation layer sets it at start-up.
        /// </summary>
        public static Func<string> Source { get { return _source; } set { _source = value; } }

        /// <summary>
        /// The made-up test language. While it is on, every word from the table comes back with each letter swapped for a
        /// marked one ("Budget" reads "Ɓūďĝēţ"), so any plain English left on screen is a word that did not come from the table.
        /// </summary>
        public static bool TestLanguage
        {
            get { return _testLanguage; }
            set { _testLanguage = value; }
        }

        /// <summary>Keys asked for that the table does not hold, for the tests and the debug window.</summary>
        public static IEnumerable<string> Missing { get { return _missing; } }
        public static int MissingCount { get { return _missing.Count; } }

        /// <summary>Replaces the table with the one in <paramref name="json"/>: a flat object of key and text.</summary>
        public static void Load(string json, string language = SourceLanguage)
        {
            JsonNode root = SaveJson.Parse(json);
            if (root == null || root.Kind != JsonKind.Object) throw new FormatException("The text table must be one JSON object of keys and texts.");
            var table = new Dictionary<string, string>(root.Fields.Count);
            foreach (KeyValuePair<string, JsonNode> field in root.Fields)
            {
                if (field.Value == null || field.Value.Kind != JsonKind.String) throw new FormatException("The text for '" + field.Key + "' is not a string.");
                if (table.ContainsKey(field.Key)) throw new FormatException("The key '" + field.Key + "' is in the text table twice.");
                table.Add(field.Key, field.Value.Text);
            }
            _table = table;
            _pseudo = new Dictionary<string, string>();
            _missing.Clear();
            _language = language;
        }

        /// <summary>Every key of the loaded table, for the tests and tools.</summary>
        public static IEnumerable<string> Keys { get { EnsureLoaded(); return _table.Keys; } }

        public static bool Has(string key)
        {
            EnsureLoaded();
            return key != null && _table.ContainsKey(key);
        }

        /// <summary>The text as the table holds it, placeholders and all; null when the key is not there.</summary>
        public static string Raw(string key)
        {
            EnsureLoaded();
            string text;
            return key != null && _table.TryGetValue(key, out text) ? text : null;
        }

        /// <summary>The words for a key. An empty key gives an empty string; a key the table lacks comes back in brackets.</summary>
        public static string T(string key)
        {
            string template = Template(key);
            // A text with no values is still written as a template, so a brace in it is doubled.
            return template.IndexOf('{') < 0 && template.IndexOf('}') < 0 ? template : template.Replace("{{", "{").Replace("}}", "}");
        }

        public static string T(string key, object a) { return string.Format(CultureInfo.InvariantCulture, Template(key), a); }
        public static string T(string key, object a, object b) { return string.Format(CultureInfo.InvariantCulture, Template(key), a, b); }
        public static string T(string key, object a, object b, object c) { return string.Format(CultureInfo.InvariantCulture, Template(key), a, b, c); }
        public static string T(string key, params object[] values) { return string.Format(CultureInfo.InvariantCulture, Template(key), values); }

        private static void EnsureLoaded()
        {
            if (_table.Count > 0 || _source == null) return;
            string json = _source();
            if (!string.IsNullOrEmpty(json)) Load(json);
        }

        private static string Template(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            EnsureLoaded();
            string text;
            if (!_table.TryGetValue(key, out text))
            {
                _missing.Add(key);
                return "[[" + key.Replace("{", "{{").Replace("}", "}}") + "]]";
            }
            if (!_testLanguage) return text;
            string marked;
            if (!_pseudo.TryGetValue(key, out marked))
            {
                marked = ToTestLanguage(text);
                _pseudo.Add(key, marked);
            }
            return marked;
        }

        private const string Plain = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        private const string Marked = "ĀƁĆĎĒƑĜĤĪĴĶĹṀŃŌṔǪŔŚŤŪṼŴẌŶŹāƀćďēƒĝĥīĵķĺṁńōṕǫŕśţūṽŵẍŷź";

        /// <summary>Swaps every plain letter for a marked one and leaves placeholders such as {0} or {1:N0} alone.</summary>
        public static string ToTestLanguage(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '{')
                {
                    if (i + 1 < text.Length && text[i + 1] == '{') { sb.Append("{{"); i++; continue; }
                    int close = text.IndexOf('}', i);
                    if (close < 0) close = text.Length - 1;
                    sb.Append(text, i, close - i + 1);
                    i = close;
                    continue;
                }
                int at = c < 128 ? Plain.IndexOf(c) : -1;
                sb.Append(at >= 0 ? Marked[at] : c);
            }
            return sb.ToString();
        }

        /// <summary>True when the text holds a plain English letter, which no text in the test language does.</summary>
        public static bool HasPlainLetter(string text)
        {
            if (text == null) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// A fixed list of texts held as keys and looked up when read, so that a list declared once still follows the
    /// language: <c>Names[i]</c> gives the words for the i-th key. An empty key gives an empty string.
    /// </summary>
    public sealed class LocList
    {
        private readonly string[] _keys;

        public LocList(params string[] keys) { _keys = keys ?? new string[0]; }

        public int Length { get { return _keys.Length; } }
        public string this[int index] { get { return Loc.T(_keys[index]); } }
        public string Key(int index) { return _keys[index]; }
    }
}
