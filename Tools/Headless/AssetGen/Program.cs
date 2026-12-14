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

    private static int Main(string[] args)
    {
        _root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
        if (!Directory.Exists(Path.Combine(_root, "Assets", "Data"))) { Console.Error.WriteLine("Pass the repository root."); return 1; }

        var rooms = new List<string>();
        foreach (RoomDef def in TestBlueprints.Rooms()) rooms.Add(WriteAsset("Rooms", def.Id, "RoomBlueprint", "Definition", def));
        var transports = new List<string>();
        foreach (TransportDef def in TestBlueprints.Transports()) transports.Add(WriteAsset("Transport", def.Id, "TransportBlueprint", "Definition", def));
        var cohorts = new List<string>();
        foreach (CohortArchetypeDef def in TestBlueprints.Cohorts()) cohorts.Add(WriteAsset("Cohorts", def.Id, "CohortArchetypeBlueprint", "Definition", def));
        string balance = WriteAsset("Balance", "balance.BalanceConstants", "BalanceConstantsBlueprint", "Constants", TestBlueprints.Balance());

        var sb = Header("BlueprintCatalog", "BlueprintCatalog");
        AppendRefs(sb, "Rooms", rooms);
        AppendRefs(sb, "Transports", transports);
        AppendRefs(sb, "Cohorts", cohorts);
        sb.Append("  Balance: ").Append(Ref(balance)).Append('\n');
        Save("Assets/Data/BlueprintCatalog.asset", sb.ToString());

        foreach (string path in Written) Console.WriteLine(path);
        return 0;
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
        if (type == typeof(string)) return (string)value;
        if (type == typeof(bool)) return (bool)value ? "1" : "0";
        if (type.IsEnum) return Convert.ToInt64(value).ToString(CultureInfo.InvariantCulture);
        if (type == typeof(float)) return ((float)value).ToString("R", CultureInfo.InvariantCulture);
        return Convert.ToString(value, CultureInfo.InvariantCulture);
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
