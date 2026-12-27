using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Game.Simulation.Core;

namespace Game.Simulation.Save
{
    /// <summary>One saved tower as the list of saves shows it.</summary>
    public sealed class SaveSlot
    {
        public string Path = "";
        /// <summary>The name the player gave it; the quick save is "Quick save".</summary>
        public string Name = "";
        /// <summary>When it was saved, as written in its header (UTC, ISO 8601). Empty in a save that does not say.</summary>
        public string SavedAtUtc = "";
        public int Day;
        public int Population;
        public long Balance;
        public int FormatVersion;
        public bool IsQuickSave;
        /// <summary>False when the header could not be read or the save is from a newer game. Such a save is listed, never hidden.</summary>
        public bool Readable;
        /// <summary>Why it cannot be loaded, in plain words; empty when it can.</summary>
        public string Problem = "";
    }

    /// <summary>
    /// The list of saves (Sprint5.md S5-02, ADR009). Named saves live as one file each in a Saves folder beside the quick
    /// save, which stays where it always was. Listing reads only the header at the start of each file, so a long list of
    /// large towers opens quickly. The simulation never reads the wall clock: the time of a save is given by the caller.
    /// </summary>
    public static class SaveSlots
    {
        public const string Extension = ".sav";
        public const string QuickSaveFile = "QuickSave.sav";
        public const string Folder = "Saves";
        public static string QuickSaveName { get { return Loc.T("saves.quick_save"); } }
        public const int MaxNameLength = 40;

        private const int HeadChars = 4096;

        public static string QuickSavePath(string root) { return System.IO.Path.Combine(root, QuickSaveFile); }

        public static string FolderPath(string root) { return System.IO.Path.Combine(root, Folder); }

        /// <summary>The name as it will be kept: trimmed, runs of spaces made one, control characters dropped, cut to length. Empty gives "Tower".</summary>
        public static string CleanName(string typed)
        {
            var sb = new StringBuilder();
            bool space = false;
            foreach (char c in typed ?? "")
            {
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (char.IsControl(c)) continue;
                if (space) sb.Append(' ');
                space = false;
                sb.Append(c);
                if (sb.Length >= MaxNameLength) break;
            }
            string name = sb.ToString().Trim();
            return name.Length == 0 ? Loc.T("saves.tower") : name;
        }

        /// <summary>
        /// The file a name is saved under: letters and digits kept, everything else a dash, lower case. Two names that differ
        /// only in punctuation or case share a file, so saving under one overwrites the other; the list shows the name inside.
        /// </summary>
        public static string FileNameFor(string name)
        {
            var sb = new StringBuilder();
            bool dash = false;
            foreach (char c in CleanName(name))
            {
                if (char.IsLetterOrDigit(c)) { if (dash && sb.Length > 0) sb.Append('-'); dash = false; sb.Append(char.ToLowerInvariant(c)); }
                else dash = true;
            }
            if (sb.Length == 0) sb.Append("tower"); // text: not shown
            return sb + Extension;
        }

        public static string PathFor(string root, string name) { return System.IO.Path.Combine(FolderPath(root), FileNameFor(name)); }

        /// <summary>A name to offer for a new save: the scenario's title or "Tower", and the day.</summary>
        public static string SuggestName(TowerSim sim)
        {
            string what = sim.Scenario != null ? sim.Scenario.Title : Loc.T("saves.tower");
            return CleanName(Loc.T("saves.day", what, (sim.CurrentDay + 1).ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>Writes a named save, making the folder if it is not there. Returns the file written.</summary>
        public static string Write(string root, string name, TowerSim sim, string gameVersion, string savedAtUtc)
        {
            string clean = CleanName(name);
            Directory.CreateDirectory(FolderPath(root));
            string path = PathFor(root, clean);
            SaveCodec.WriteFile(path, SaveCodec.Save(sim, gameVersion, clean, savedAtUtc));
            return path;
        }

        /// <summary>True if a save with this name's file is already there, so the caller can ask before overwriting.</summary>
        public static bool Exists(string root, string name)
        {
            try { return File.Exists(PathFor(root, name)); }
            catch (Exception) { return false; }
        }

        /// <summary>Removes one save. Only files with the save extension inside the two places saves live are ever deleted.</summary>
        public static bool Delete(string root, SaveSlot slot)
        {
            try
            {
                if (slot == null || !slot.Path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) return false;
                string full = System.IO.Path.GetFullPath(slot.Path);
                string dir = System.IO.Path.GetDirectoryName(full);
                bool inFolder = string.Equals(dir, System.IO.Path.GetFullPath(FolderPath(root)), StringComparison.Ordinal);
                bool isQuick = string.Equals(full, System.IO.Path.GetFullPath(QuickSavePath(root)), StringComparison.Ordinal);
                if (!inFolder && !isQuick) return false;
                if (!File.Exists(full)) return false;
                File.Delete(full);
                return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// Every save there is, newest first: the quick save and the named saves. A file that cannot be read is listed with
        /// the reason, so a damaged save is seen and can be removed by the player, never silently skipped.
        /// </summary>
        public static List<SaveSlot> List(string root)
        {
            var slots = new List<SaveSlot>();
            try
            {
                string quick = QuickSavePath(root);
                if (File.Exists(quick)) slots.Add(Read(quick, true));
                string folder = FolderPath(root);
                if (Directory.Exists(folder))
                    foreach (string path in Directory.GetFiles(folder, "*" + Extension)) slots.Add(Read(path, false));
            }
            catch (Exception) { /* A folder that cannot be listed shows as no saves. */ }
            slots.Sort(Newest);
            return slots;
        }

        private static int Newest(SaveSlot a, SaveSlot b)
        {
            // ISO 8601 in UTC sorts as text. A save with no time sorts last; ties go by name so the order is steady.
            int byTime = string.CompareOrdinal(b.SavedAtUtc, a.SavedAtUtc);
            return byTime != 0 ? byTime : string.CompareOrdinal(a.Name, b.Name);
        }

        /// <summary>Reads one file's header.</summary>
        public static SaveSlot Read(string path, bool quick)
        {
            var slot = new SaveSlot { Path = path, IsQuickSave = quick, Name = quick ? QuickSaveName : System.IO.Path.GetFileNameWithoutExtension(path) };
            try
            {
                SaveHeader header;
                string problem;
                if (!TryReadHeader(ReadHead(path), out header, out problem) && !TryReadHeader(SaveCodec.ReadFile(path), out header, out problem))
                {
                    slot.Problem = problem;
                    return slot;
                }
                if (!quick && !string.IsNullOrEmpty(header.TowerName)) slot.Name = header.TowerName;
                slot.SavedAtUtc = header.SavedAtUtc ?? "";
                slot.FormatVersion = header.SaveFormatVersion;
                if (header.Summary != null) { slot.Day = header.Summary.Day; slot.Population = header.Summary.Population; slot.Balance = header.Summary.Balance; }
                if (header.SaveFormatVersion > SaveCodec.CurrentFormatVersion) slot.Problem = Loc.T("saves.made_by_a_newer_version_of");
                else if (header.SaveFormatVersion <= 1) slot.Problem = Loc.T("saves.from_an_earlier_tower_layout_this");
                else slot.Readable = true;
            }
            catch (Exception)
            {
                slot.Problem = Loc.T("saves.this_file_is_damaged_or_is");
            }
            return slot;
        }

        /// <summary>The first few thousand characters of a save, which hold its header.</summary>
        private static string ReadHead(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
            {
                var buffer = new char[HeadChars];
                int n = 0, got;
                while (n < HeadChars && (got = reader.Read(buffer, n, HeadChars - n)) > 0) n += got;
                return new string(buffer, 0, n);
            }
        }

        /// <summary>
        /// Finds the Header object in save text, which may be only the start of the file, and reads it. False when there
        /// is none or it is cut short.
        /// </summary>
        public static bool TryReadHeader(string json, out SaveHeader header, out string problem)
        {
            header = null;
            problem = Loc.T("saves.this_file_is_damaged_or_is");
            if (string.IsNullOrEmpty(json)) return false;
            int key = json.IndexOf("\"Header\"", StringComparison.Ordinal); // text: not shown
            if (key < 0) return false;
            int open = json.IndexOf('{', key);
            if (open < 0) return false;
            int depth = 0;
            bool inString = false;
            for (int i = open; i < json.Length; i++)
            {
                char c = json[i];
                if (inString)
                {
                    if (c == '\\') i++;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') inString = true;
                else if (c == '{') depth++;
                else if (c == '}' && --depth == 0)
                {
                    try
                    {
                        header = SaveJson.Bind<SaveHeader>(SaveJson.Parse(json.Substring(open, i - open + 1)));
                    }
                    catch (Exception) { header = null; }
                    if (header == null || header.SaveFormatVersion < 1) { header = null; return false; }
                    problem = "";
                    return true;
                }
            }
            return false;
        }

        /// <summary>The line under a save's name: the day, the people, the money, and when it was saved in the given local wording.</summary>
        public static string Describe(SaveSlot slot, string savedAtLocal)
        {
            if (!slot.Readable) return slot.Problem;
            var sb = new StringBuilder();
            sb.Append(Loc.T("saves.day_2", (slot.Day + 1).ToString(CultureInfo.InvariantCulture), slot.Population.ToString("N0", CultureInfo.InvariantCulture), slot.Population == 1 ? Loc.T("saves.person") : Loc.T("saves.people"), Setting.Money(slot.Balance)));
            if (!string.IsNullOrEmpty(savedAtLocal)) sb.Append(Loc.T("saves.saved", savedAtLocal));
            return sb.ToString();
        }

        /// <summary>The save's time as a moment, for the screen to show in the player's own time. False when the header has none.</summary>
        public static bool TrySavedAt(SaveSlot slot, out DateTime utc)
        {
            return DateTime.TryParse(slot.SavedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out utc);
        }
    }
}
