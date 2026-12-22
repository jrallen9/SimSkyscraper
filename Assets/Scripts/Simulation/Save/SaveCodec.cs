using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Save
{
    public sealed class SaveSummary
    {
        public int Day;
        public int Population;
        public long Balance;
    }

    public sealed class SaveHeader
    {
        public int SaveFormatVersion;
        public string GameVersion = "";
        public string BlueprintHash = "";
        public string SavedAtUtc = "";
        public string TowerName = "";
        public SaveSummary Summary = new SaveSummary();
    }

    public sealed class SaveFile
    {
        public SaveHeader Header = new SaveHeader();
        public TowerState State;
    }

    /// <summary>
    /// A save is the simulation state plus a header (ADR006). Nothing is read from a scene.
    /// Derived data is not written; TowerSim.TryFromState rebuilds it.
    /// </summary>
    public static class SaveCodec
    {
        /// <summary>Raise by one on any change to save structure or meaning, and add a migration step in Migrate.</summary>
        public const int CurrentFormatVersion = 8;

        /// <summary>savedAtUtc is supplied by the caller: the simulation never reads the wall clock.</summary>
        public static string Save(TowerSim sim, string gameVersion, string towerName, string savedAtUtc)
        {
            int population = 0;
            foreach (RoomState room in sim.State.Rooms) population += room.OccupantCount;
            var file = new SaveFile { State = sim.State };
            file.Header.SaveFormatVersion = CurrentFormatVersion;
            file.Header.GameVersion = gameVersion ?? "";
            file.Header.BlueprintHash = sim.Blueprints.ContentHash;
            file.Header.SavedAtUtc = savedAtUtc ?? "";
            file.Header.TowerName = towerName ?? "";
            file.Header.Summary.Day = sim.CurrentDay;
            file.Header.Summary.Population = population;
            file.Header.Summary.Balance = sim.State.Economy.Balance;
            return SaveJson.Write(file);
        }

        /// <summary>
        /// Loads a save. Returns false with a player-readable message when the file is damaged,
        /// from an unknown format version, or uses content this build does not have. Never throws
        /// for bad input.
        /// </summary>
        public static bool TryLoad(string json, BlueprintDatabase blueprints, out TowerSim sim, out SaveHeader header, out string error)
        {
            sim = null;
            header = null;
            error = null;
            try
            {
                JsonNode root = SaveJson.Parse(json);
                if (root.Kind != JsonKind.Object) { error = "This file is not a tower save."; return false; }
                JsonNode headerNode = root.Get("Header");
                JsonNode versionNode = headerNode == null ? null : headerNode.Get("SaveFormatVersion");
                int version;
                if (versionNode == null || versionNode.Kind != JsonKind.Number ||
                    !int.TryParse(versionNode.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out version))
                {
                    error = "This file is not a tower save: it has no format version.";
                    return false;
                }
                if (version > CurrentFormatVersion)
                {
                    error = "This save was made by a newer version of the game (save format " + version + "; this version reads up to " + CurrentFormatVersion + ").";
                    return false;
                }
                if (version == 1)
                {
                    error = "This save uses the earlier tower layout (deep floors with corridors), which this version of the game cannot read.";
                    return false;
                }
                if (version < 1 || !Migrate(root, version))
                {
                    error = "This save uses format " + version + ", which this version of the game cannot read.";
                    return false;
                }
                SaveFile file = SaveJson.Bind<SaveFile>(root);
                header = file.Header;
                TowerState state = file.State;
                if (state != null && state.Economy != null)
                {
                    if (state.Economy.RentSliders.Length != 4) { error = "The save has a damaged economy section."; return false; }
                    foreach (LedgerDay day in state.Economy.LedgerDays)
                    {
                        if (day == null || day.Amounts.Length > (int)LedgerCategory.Count || day.Amounts.Length < 7) { error = "The save has a damaged ledger."; return false; }
                        // Ledger lines added since the save was made start at nothing.
                        if (day.Amounts.Length < (int)LedgerCategory.Count) Array.Resize(ref day.Amounts, (int)LedgerCategory.Count);
                    }
                    if (state.Transports != null)
                        foreach (TransportState t in state.Transports)
                        {
                            if (t == null) continue;
                            if (t.RidersFromEntry.Length != 24 || t.RidersToEntry.Length != 24 || t.RidersBetween.Length != 24 ||
                                t.RidersFromEntryYesterday.Length != 24 || t.RidersToEntryYesterday.Length != 24 || t.RidersBetweenYesterday.Length != 24)
                            { error = "The save has a damaged elevator record."; return false; }
                            foreach (CarState car in t.Cars)
                            {
                                if (car == null || car.WorkDayPlan.Length != 24 || car.RestDayPlan.Length != 24 || car.WorkDayDispatch.Length != 24 || car.RestDayDispatch.Length != 24) { error = "The save has a damaged elevator schedule."; return false; }
                                for (int h = 0; h < 24; h++)
                                    if (car.WorkDayPlan[h] < 0 || car.WorkDayPlan[h] > (int)TrafficMode.Random || car.RestDayPlan[h] < 0 || car.RestDayPlan[h] > (int)TrafficMode.Random)
                                    { error = "The save has a damaged elevator schedule."; return false; }
                                for (int h = 0; h < 24; h++)
                                    if (car.WorkDayDispatch[h] < 0 || car.WorkDayDispatch[h] > (int)DispatchType.PushButton || car.RestDayDispatch[h] < 0 || car.RestDayDispatch[h] > (int)DispatchType.PushButton)
                                    { error = "The save has a damaged elevator schedule."; return false; }
                            }
                        }
                }
                // Format 6 raised the tallest floor from 40 to 130; an older tower keeps what it built and gains room above.
                if (state != null && state.Grid != null && state.Grid.MaxFloor < SimSettings.DefaultMaxFloor && state.Grid.MaxFloor >= 0)
                    state.Grid.MaxFloor = SimSettings.DefaultMaxFloor;
                return TowerSim.TryFromState(blueprints, state, out sim, out error);
            }
            catch (SaveFormatException e)
            {
                error = e.Message;
                return false;
            }
            catch (Exception e)
            {
                error = "The save could not be read (" + e.GetType().Name + ").";
                sim = null;
                return false;
            }
        }

        /// <summary>
        /// The migration chain: one step per format version, each upgrading the parsed JSON to the
        /// next version. Format 1 (deep floors with corridors) is refused: the side-on model of format 2
        /// has one row per floor and no corridors, so those towers cannot be carried over.
        /// Format 8 (20 December 2026) adds each room's wear; older saves read as unworn.
        /// Format 7 (19 December 2026) adds each room's tenant tier and its progress; older saves read as tier 1.
        /// Format 6 (19 December 2026) raises the grid to 130 floors and adds an elevator's skipped floors;
        /// older saves are extended on loading. Formats 2 to 4 to 5 (elevator schedules, hourly plans and the surcharge ledger
        /// line, then dispatch types) need no rewriting: the fields an older save predates keep their defaults, which put
        /// every car on Automatic with a two-way plan, and the ledger gets its new line on loading.
        /// </summary>
        private static bool Migrate(JsonNode root, int fromVersion)
        {
            return fromVersion >= 2 && fromVersion <= CurrentFormatVersion;
        }

        // ---- Files ----

        /// <summary>Writes compressed, to a temporary file first, so a crash cannot damage an existing save.</summary>
        public static void WriteFile(string path, string json)
        {
            string temp = path + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write))
            using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                gzip.Write(bytes, 0, bytes.Length);
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        public static string ReadFile(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read))
            using (var gzip = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new StreamReader(gzip, Encoding.UTF8))
                return reader.ReadToEnd();
        }
    }
}
