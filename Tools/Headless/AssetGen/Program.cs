using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Tests;

/// <summary>Emits Unity ScriptableObject assets (text YAML) for the blueprint set in TestBlueprints.</summary>
internal static class Program
{
    private static string _root;
    private static readonly List<string> Written = new List<string>();

    private static void NeedsText(string key, List<string> errors)
    {
        if (!Game.Simulation.Core.Loc.Has(key)) errors.Add("The text table has no '" + key + "'. Add it to Assets/Resources/Text/en.json.");
    }

    private static int Main(string[] args)
    {
        _root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
        if (!Directory.Exists(Path.Combine(_root, "Assets", "Data"))) { Console.Error.WriteLine("Pass the repository root."); return 1; }

        // The in-code set gives the structure (which rooms exist, doors, emitters, curves); the CSV tables give the numbers.
        List<RoomDef> roomDefs = TestBlueprints.Rooms();
        List<TransportDef> transportDefs = TestBlueprints.Transports();
        List<CohortArchetypeDef> cohortDefs = TestBlueprints.Cohorts();
        BalanceDef balanceDef = TestBlueprints.Balance();
        List<TechNodeDef> techDefs = TestBlueprints.Tech();
        List<ScenarioDef> scenarioDefs = TestBlueprints.Scenarios();
        List<HoldingDef> holdingDefs = TestBlueprints.Holdings();

        var errors = new List<string>();
        // Names and summaries are words, and words live in the text table (Sprint5.md S5-03): the catalog reads them from it.
        string table = Path.Combine(_root, "Assets", "Resources", "Text", Game.Simulation.Core.Loc.SourceLanguage + ".json");
        if (!File.Exists(table)) { Console.Error.WriteLine("The text table is missing: " + table); return 1; }
        Game.Simulation.Core.Loc.Load(File.ReadAllText(table));
        string csv;
        if (ReadCsv("Rooms", out csv)) errors.AddRange(BlueprintCsv.Apply(csv, roomDefs, "Rooms.csv"));
        if (ReadCsv("Transports", out csv)) errors.AddRange(BlueprintCsv.Apply(csv, transportDefs, "Transports.csv"));
        if (ReadCsv("Cohorts", out csv)) errors.AddRange(BlueprintCsv.Apply(csv, cohortDefs, "Cohorts.csv"));
        if (ReadCsv("Balance", out csv)) errors.AddRange(BlueprintCsv.ApplySingle(csv, balanceDef, "Balance.csv"));
        if (ReadCsv("Tech", out csv)) errors.AddRange(BlueprintCsv.Apply(csv, techDefs, "Tech.csv"));
        if (ReadCsv("Scenarios", out csv)) errors.AddRange(BlueprintCsv.Apply(csv, scenarioDefs, "Scenarios.csv"));
        if (ReadCsv("Holdings", out csv)) errors.AddRange(BlueprintCsv.Apply(csv, holdingDefs, "Holdings.csv"));
        errors.AddRange(BlueprintValidator.ValidateHoldings(holdingDefs));
        errors.AddRange(BlueprintValidator.ValidateScenarios(scenarioDefs, roomDefs));
        errors.AddRange(BlueprintValidator.Validate(roomDefs, transportDefs, cohortDefs, balanceDef));
        errors.AddRange(BlueprintValidator.ValidateTech(techDefs, roomDefs, transportDefs));
        foreach (RoomDef def in roomDefs) NeedsText(def.DisplayNameKey, errors);
        foreach (TransportDef def in transportDefs) NeedsText(def.DisplayNameKey, errors);
        foreach (TechNodeDef def in techDefs) { NeedsText(def.DisplayNameKey, errors); NeedsText(def.Id + ".summary", errors); }
        foreach (ScenarioDef def in scenarioDefs) { NeedsText(def.DisplayNameKey, errors); NeedsText(def.Id + ".brief", errors); }
        foreach (HoldingDef def in holdingDefs) { NeedsText(def.DisplayNameKey, errors); NeedsText(def.Id + ".summary", errors); }
        if (errors.Count > 0)
        {
            foreach (string error in errors) Console.Error.WriteLine(error);
            Console.Error.WriteLine(errors.Count + " problem(s). Nothing was written.");
            return 1;
        }

        // Written back in one tidy form, with any column or row the tables were missing.
        SaveText("Assets/Data/Csv/Rooms.csv", BlueprintCsv.Export(roomDefs));
        SaveText("Assets/Data/Csv/Transports.csv", BlueprintCsv.Export(transportDefs));
        SaveText("Assets/Data/Csv/Cohorts.csv", BlueprintCsv.Export(cohortDefs));
        SaveText("Assets/Data/Csv/Balance.csv", BlueprintCsv.ExportSingle(balanceDef));
        SaveText("Assets/Data/Csv/Tech.csv", BlueprintCsv.Export(techDefs));
        SaveText("Assets/Data/Csv/Scenarios.csv", BlueprintCsv.Export(scenarioDefs));
        SaveText("Assets/Data/Csv/Holdings.csv", BlueprintCsv.Export(holdingDefs));

        var rooms = new List<string>();
        foreach (RoomDef def in roomDefs) rooms.Add(WriteAsset("Rooms", def.Id, "RoomBlueprint", "Definition", def));
        var transports = new List<string>();
        foreach (TransportDef def in transportDefs) transports.Add(WriteAsset("Transport", def.Id, "TransportBlueprint", "Definition", def));
        var cohorts = new List<string>();
        foreach (CohortArchetypeDef def in cohortDefs) cohorts.Add(WriteAsset("Cohorts", def.Id, "CohortArchetypeBlueprint", "Definition", def));
        string balance = WriteAsset("Balance", "balance.BalanceConstants", "BalanceConstantsBlueprint", "Constants", balanceDef);
        var tech = new List<string>();
        Directory.CreateDirectory(Path.Combine(_root, "Assets", "Data", "Tech"));
        foreach (TechNodeDef def in techDefs) tech.Add(WriteAsset("Tech", def.Id, "TechNodeBlueprint", "Definition", def));
        var scenarios = new List<string>();
        Directory.CreateDirectory(Path.Combine(_root, "Assets", "Data", "Scenarios"));
        foreach (ScenarioDef def in scenarioDefs) scenarios.Add(WriteAsset("Scenarios", def.Id, "ScenarioBlueprint", "Definition", def));
        var holdings = new List<string>();
        Directory.CreateDirectory(Path.Combine(_root, "Assets", "Data", "Holdings"));
        foreach (HoldingDef def in holdingDefs) holdings.Add(WriteAsset("Holdings", def.Id, "HoldingBlueprint", "Definition", def));
        WriteCatalog(roomDefs, transportDefs, balanceDef, techDefs, scenarioDefs, holdingDefs);

        var sb = Header("BlueprintCatalog", "BlueprintCatalog");
        AppendRefs(sb, "Rooms", rooms);
        AppendRefs(sb, "Transports", transports);
        AppendRefs(sb, "Cohorts", cohorts);
        sb.Append("  Balance: ").Append(Ref(balance)).Append('\n');
        AppendRefs(sb, "Tech", tech);
        AppendRefs(sb, "Scenarios", scenarios);
        AppendRefs(sb, "Holdings", holdings);
        Save("Assets/Data/BlueprintCatalog.asset", sb.ToString());

        foreach (string path in Written) Console.WriteLine(path);
        return 0;
    }

    private static bool ReadCsv(string table, out string text)
    {
        string full = Path.Combine(_root, "Assets", "Data", "Csv", table + ".csv");
        text = File.Exists(full) ? File.ReadAllText(full) : null;
        return text != null;
    }

    private static void SaveText(string assetPath, string text)
    {
        string full = Path.Combine(_root, assetPath);
        File.WriteAllText(full, text);
        string meta = full + ".meta";
        if (!File.Exists(meta))
            File.WriteAllText(meta, "fileFormatVersion: 2\nguid: " + NewGuid(assetPath) +
                "\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n");
        Written.Add(assetPath);
    }

    private static string Num(float value) { return value.ToString("0.###", CultureInfo.InvariantCulture); }

    private static string Money(long amount) { return amount.ToString("#,0", CultureInfo.InvariantCulture); }

    /// <summary>Docs/02_Simulation/EntityCatalog.md: the balance tables as people read them, always in step with the data.</summary>
    private static void WriteCatalog(List<RoomDef> rooms, List<TransportDef> transports, BalanceDef balance, List<TechNodeDef> tech, List<ScenarioDef> scenarios, List<HoldingDef> holdings)
    {
        var sb = new StringBuilder();
        sb.Append("# Entity catalog\n\n");
        sb.Append("Generated by `dotnet run --project Tools/Headless/AssetGen -- .` from the blueprint set and the tables in `Assets/Data/Csv`. Do not edit by hand: change the CSV and run the tool again.\n\n");
        sb.Append("Money is shown as the game shows it. Upkeep and rent are per day.\n\n");

        sb.Append("## Rooms\n\n");
        sb.Append("| Id | Category | Width | Build cost | Upkeep | Rent | Occupants | Jobs | Visitors | Spend per visit | Top tier |\n");
        sb.Append("|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (RoomDef r in rooms)
            sb.Append("| ").Append(r.Id).Append(" | ").Append(r.Category).Append(" | ").Append(r.Width)
              .Append(" | ").Append(Money(r.BuildCost)).Append(" | ").Append(Money(r.BaseUpkeep)).Append(r.UpkeepIsFixed ? " fixed" : "")
              .Append(" | ").Append(Money(r.BaseRent)).Append(" | ").Append(r.OccupantCapacity).Append(" | ").Append(r.JobSlots)
              .Append(" | ").Append(r.VisitorCapacity).Append(" | ").Append(Money(r.SpendPerVisit)).Append(" | ").Append(r.MaxTenantTier).Append(" |\n");

        sb.Append("\n## What rooms give off and mind\n\n");
        sb.Append("Emitters are strength / radius in cells. Sensitivity is how much each nuisance counts against the room (noise, odour, vibration, crowd). Desirability weights are height, access, quiet, services, amenities.\n\n");
        sb.Append("| Id | Emits | Sensitivity | Desirability weights | Service needs (security, medical, maintenance) |\n|---|---|---|---|---|\n");
        foreach (RoomDef r in rooms)
        {
            var emits = new List<string>();
            foreach (EmitterDef e in r.Emitters) emits.Add(e.Kind + " " + Num(e.Strength) + " / " + Num(e.Radius) + (e.Hours == NuisanceHours.Day ? " by day" : e.Hours == NuisanceHours.Night ? " at night" : ""));
            sb.Append("| ").Append(r.Id).Append(" | ").Append(emits.Count == 0 ? "none" : string.Join(", ", emits))
              .Append(" | ").Append(Join(r.Sensitivity))
              .Append(" | ").Append(Num(r.HeightWeight)).Append(", ").Append(Num(r.AccessWeight)).Append(", ").Append(Num(r.QuietWeight)).Append(", ").Append(Num(r.ServiceWeight)).Append(", ").Append(Num(r.AmenityWeight))
              .Append(" | ").Append(Join(r.ServiceNeed)).Append(" |\n");
        }

        sb.Append("\n## Service and amenity rooms\n\n");
        sb.Append("| Id | Provides | Reach (ticks) | Capacity | Amenity value | Amenity radius |\n|---|---|---|---|---|---|\n");
        foreach (RoomDef r in rooms)
        {
            if (!r.ProvidesService && r.AmenityValue <= 0f) continue;
            sb.Append("| ").Append(r.Id).Append(" | ").Append(r.ProvidesService ? r.Service.ToString() : "amenity")
              .Append(" | ").Append(r.ProvidesService ? Num(r.ReachTicks) : "").Append(" | ").Append(r.ProvidesService ? Num(r.ServiceCapacity) : "")
              .Append(" | ").Append(r.AmenityValue > 0f ? Num(r.AmenityValue) : "").Append(" | ").Append(r.AmenityValue > 0f ? Num(r.AmenityRadius) : "").Append(" |\n");
        }

        sb.Append("\n## Transport\n\n");
        sb.Append("| Id | Kind | Floors spanned | Cars | Car capacity | Build cost (base + per floor + per car) | Upkeep (base + per floor + per car) |\n|---|---|---|---|---|---|---|\n");
        foreach (TransportDef t in transports)
            sb.Append("| ").Append(t.Id).Append(" | ").Append(t.Kind).Append(" | ").Append(t.MinFloorsSpanned).Append(" to ").Append(t.MaxFloorsSpanned)
              .Append(" | ").Append(t.MaxCars).Append(" | ").Append(t.CarCapacity)
              .Append(" | ").Append(Money(t.BuildCostBase)).Append(" + ").Append(Money(t.BuildCostPerFloor)).Append(" + ").Append(Money(t.BuildCostPerCar))
              .Append(" | ").Append(Money(t.UpkeepBase)).Append(" + ").Append(Money(t.UpkeepPerFloor)).Append(" + ").Append(Money(t.UpkeepPerCar)).Append(" |\n");

        sb.Append("\n## Research tree\n\nBought with research points (Formulas.md 53).\n\n| Id | Name | Cost (points) | Needs | The tower must have | Grants | Rooms and transport it opens |\n|---|---|---|---|---|---|---|\n");
        foreach (TechNodeDef n in tech)
            sb.Append("| ").Append(n.Id).Append(" | ").Append(n.Title).Append(" | ").Append(n.Programme == ProgrammeKind.None ? n.ResearchCost.ToString() : n.ResearchCost + " at first, × " + n.CostGrowth.ToString("0.##") + " a level, " + n.MaxLevel + " levels of " + n.Programme + " +" + n.ProgrammeStep.ToString("0.###"))
              .Append(" | ").Append(n.Prerequisites.Count == 0 ? "nothing" : string.Join(", ", n.Prerequisites))
              .Append(" | ").Append(Conditions(n))
              .Append(" | ").Append(string.Join(", ", n.Unlocks))
              .Append(" | ").Append(Opens(n, rooms, transports)).Append(" |\n");

        sb.Append("\n## Scenarios\n\nFormulas.md 66. Every goal must hold at a day's close on or before the last day.\n\n| Id | Name | Starts from | Balance | Loan owed | Last day | Goals | A failed receivership loses it |\n|---|---|---|---|---|---|---|---|\n");
        foreach (ScenarioDef s in scenarios)
            sb.Append("| ").Append(s.Id).Append(" | ").Append(s.Title).Append(" | ").Append(s.Start).Append(s.ResearchStart ? ", rooms to research" : ", every room open")
              .Append(" | ").Append(Money(s.StartingBalance)).Append(" | ").Append(Money(s.StartingLoan)).Append(" | ").Append(s.DeadlineDays)
              .Append(" | ").Append(Goals(s)).Append(" | ").Append(s.LoseOnFailedReceivership ? "yes" : "no").Append(" |\n");

        sb.Append("\n## The owner's pieces\n\nFormulas.md 69. The price is before the day's index and the dealer's spread.\n\n| Id | Name | Class | Base price | Prestige |\n|---|---|---|---|---|\n");
        foreach (HoldingDef h in holdings)
            sb.Append("| ").Append(h.Id).Append(" | ").Append(h.Title).Append(" | ").Append(h.Class).Append(" | ").Append(Money(h.BasePrice)).Append(" | ").Append(h.Prestige).Append(" |\n");

        sb.Append("\n## Balance constants\n\nThe formulas that use them are in `Formulas.md`.\n\n| Constant | Value |\n|---|---|\n");
        List<List<string>> rows = BlueprintCsv.Parse(BlueprintCsv.ExportSingle(balance));
        for (int i = 1; i < rows.Count; i++) sb.Append("| ").Append(rows[i][0]).Append(" | ").Append(rows[i][1]).Append(" |\n");

        File.WriteAllText(Path.Combine(_root, "Docs", "02_Simulation", "EntityCatalog.md"), sb.ToString());
        Written.Add("Docs/02_Simulation/EntityCatalog.md");
    }

    private static string Join(float[] values)
    {
        var parts = new List<string>();
        foreach (float v in values) parts.Add(Num(v));
        return string.Join(", ", parts);
    }

    private static string Goals(ScenarioDef s)
    {
        var parts = new List<string>();
        for (int i = 0; i < s.GoalMetric.Length; i++)
        {
            ScenarioMetric m = s.GoalMetric[i];
            if (m == ScenarioMetric.None) continue;
            string what = m == ScenarioMetric.SectorStaff ? "staff in " + s.GoalSector[i] : m == ScenarioMetric.ResidentsOfType ? s.GoalType[i] + " residents"
                : m == ScenarioMetric.RoomsBuilt ? s.GoalTarget[i] : m.ToString();
            parts.Add(m == ScenarioMetric.DebtCleared ? "DebtCleared" : what + " at least " + Money(s.GoalValue[i]));
        }
        return string.Join("; ", parts);
    }

    private static string Conditions(TechNodeDef n)
    {
        var parts = new List<string>();
        foreach (TechConditionDef c in n.Conditions)
            parts.Add(c.Metric == TechMetric.SectorStaff ? c.Value + " staff in " + c.Sector : c.Value + " " + c.Metric.ToString().ToLowerInvariant());
        return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
    }

    private static string Opens(TechNodeDef n, List<RoomDef> rooms, List<TransportDef> transports)
    {
        var parts = new List<string>();
        foreach (RoomDef r in rooms) if (n.Unlocks.Contains(r.UnlockId)) parts.Add(r.Id);
        foreach (TransportDef t in transports) if (n.Unlocks.Contains(t.UnlockId)) parts.Add(t.Id);
        return parts.Count == 0 ? "a setting, not a room" : string.Join(", ", parts);
    }

    private static string PascalName(string id)
    {
        string tail = id.Substring(id.IndexOf('.') + 1);
        var sb = new StringBuilder();
        foreach (string part in tail.Split('_')) sb.Append(char.ToUpperInvariant(part[0])).Append(part.Substring(1));
        return sb.ToString();
    }

    private static string WriteAsset(string folder, string id, string scriptClass, string field, object def)
    {
        string name = PascalName(id);
        string path = "Assets/Data/" + folder + "/" + name + ".asset";
        var sb = Header(name, scriptClass);
        sb.Append("  ").Append(field).Append(":\n");
        AppendObject(sb, def, 2);
        Save(path, sb.ToString());
        return path;
    }

    private static StringBuilder Header(string name, string scriptClass)
    {
        string scriptGuid = ReadGuid("Assets/Scripts/Simulation/Blueprints/" + scriptClass + ".cs");
        var sb = new StringBuilder();
        sb.Append("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!114 &11400000\nMonoBehaviour:\n");
        sb.Append("  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n");
        sb.Append("  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n");
        sb.Append("  m_Script: {fileID: 11500000, guid: ").Append(scriptGuid).Append(", type: 3}\n");
        sb.Append("  m_Name: ").Append(name).Append("\n  m_EditorClassIdentifier: \n");
        return sb;
    }

    private static void AppendRefs(StringBuilder sb, string field, List<string> paths)
    {
        sb.Append("  ").Append(field).Append(":\n");
        foreach (string path in paths) sb.Append("  - ").Append(Ref(path)).Append('\n');
    }

    private static string Ref(string assetPath)
    {
        return "{fileID: 11400000, guid: " + ReadGuid(assetPath) + ", type: 2}";
    }

    private static void AppendObject(StringBuilder sb, object value, int indent)
    {
        // Declaration order, as Unity writes it.
        FieldInfo[] fields = value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance);
        Array.Sort(fields, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
        foreach (FieldInfo f in fields) AppendField(sb, f.Name, f.GetValue(value), f.FieldType, indent);
    }

    private static void AppendField(StringBuilder sb, string name, object value, Type type, int indent)
    {
        string pad = new string(' ', indent * 2);
        if (typeof(IList).IsAssignableFrom(type))
        {
            var list = (IList)value;
            Type element = ReflectionCache.ElementType(type);
            if (list.Count == 0) { sb.Append(pad).Append(name).Append(": []\n"); return; }
            sb.Append(pad).Append(name).Append(":\n");
            foreach (object item in list)
            {
                if (IsScalar(element)) { sb.Append(pad).Append("- ").Append(Scalar(item, element)).Append('\n'); continue; }
                var inner = new StringBuilder();
                AppendObject(inner, item, indent + 1);
                string text = inner.ToString();
                // The first field of a sequence item sits on the dash line.
                sb.Append(pad).Append("- ").Append(text.Substring((indent + 1) * 2));
            }
            return;
        }
        if (IsScalar(type)) { sb.Append(pad).Append(name).Append(": ").Append(Scalar(value, type)).Append('\n'); return; }
        sb.Append(pad).Append(name).Append(":\n");
        AppendObject(sb, value, indent + 1);
    }

    private static bool IsScalar(Type type)
    {
        return type.IsPrimitive || type.IsEnum || type == typeof(string);
    }

    private static string Scalar(object value, Type type)
    {
        if (type == typeof(string)) return YamlText((string)value);
        if (type == typeof(bool)) return (bool)value ? "1" : "0";
        if (type.IsEnum) return Convert.ToInt64(value).ToString(CultureInfo.InvariantCulture);
        if (type == typeof(float)) return ((float)value).ToString("R", CultureInfo.InvariantCulture);
        return Convert.ToString(value, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Text as a YAML scalar. Plain where YAML reads it back unchanged, as every asset so far is written; single-quoted
    /// where a plain scalar would be misread (a colon followed by a space, a comment mark, a leading indicator), which is
    /// how Unity writes such text itself. A brief with "nothing: a lobby" once came back empty in the editor.
    /// </summary>
    private static string YamlText(string text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        bool quote = text.Contains(": ") || text.Contains(" #") || text.EndsWith(":", StringComparison.Ordinal)
                     || text[0] == ' ' || text[text.Length - 1] == ' ' || "!&*-?[]{}|>@%\"'#,`".IndexOf(text[0]) >= 0;
        if (text.IndexOf('\n') >= 0 || text.IndexOf('\r') >= 0)
            return "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n") + "\"";
        return quote ? "'" + text.Replace("'", "''") + "'" : text;
    }

    private static string ReadGuid(string assetPath)
    {
        string meta = Path.Combine(_root, assetPath + ".meta");
        if (!File.Exists(meta)) return NewGuid(assetPath);
        Match m = Regex.Match(File.ReadAllText(meta), @"^guid: ([0-9a-f]{32})", RegexOptions.Multiline);
        if (!m.Success) throw new InvalidOperationException("No guid in " + meta);
        return m.Groups[1].Value;
    }

    /// <summary>Stable GUID for a new asset: the MD5 of its path. Existing .meta files always win.</summary>
    private static string NewGuid(string assetPath)
    {
        using (MD5 md5 = MD5.Create())
        {
            byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes("SimSkyscraper/" + assetPath));
            var sb = new StringBuilder();
            foreach (byte b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    private static void Save(string assetPath, string yaml)
    {
        string full = Path.Combine(_root, assetPath);
        File.WriteAllText(full, yaml);
        string meta = full + ".meta";
        if (!File.Exists(meta))
            File.WriteAllText(meta, "fileFormatVersion: 2\nguid: " + NewGuid(assetPath) +
                "\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n");
        Written.Add(assetPath);
    }
}
