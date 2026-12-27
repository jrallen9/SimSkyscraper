using System;
using Game.Simulation.Core;
using UnityEngine;

namespace Game.Presentation.Controllers
{
    /// <summary>
    /// Hands the text table to <see cref="Loc"/> (Sprint5.md S5-03, ADR010). The table is a JSON file for each language
    /// under Assets/Resources/Text, so a player build keeps it. The simulation reads no file itself.
    /// </summary>
    public static class GameText
    {
        /// <summary>The Resources path of a language's table, without the extension.</summary>
        public const string ResourceFolder = "Text/";
        /// <summary>Remembers the made-up test language between runs, so that every window is built in it from the start.</summary>
        public const string TestLanguagePref = "Text.TestLanguage";
        public const string TestLanguageArgument = "-testLanguage";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            Ensure();
        }

        /// <summary>Loads the table if nothing has yet, and turns the test language on when it was asked for.</summary>
        public static void Ensure()
        {
            if (Loc.Source == null) Loc.Source = ReadSource;
            if (!Loc.Loaded)
            {
                string json = ReadSource();
                if (!string.IsNullOrEmpty(json)) Loc.Load(json, Loc.SourceLanguage);
            }
            Loc.TestLanguage = TestLanguageWanted;
        }

        /// <summary>True when the next start should be in the test language: set from the debug window, or by starting the game with -testLanguage.</summary>
        public static bool TestLanguageWanted
        {
            get
            {
                if (PlayerPrefs.GetInt(TestLanguagePref, 0) == 1) return true;
                return Array.IndexOf(Environment.GetCommandLineArgs(), TestLanguageArgument) >= 0;
            }
            set
            {
                PlayerPrefs.SetInt(TestLanguagePref, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private static string ReadSource()
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourceFolder + Loc.SourceLanguage);
            if (asset == null)
            {
                Debug.LogError("The text table Resources/" + ResourceFolder + Loc.SourceLanguage + ".json is missing, so every text shows as its key.");
                return null;
            }
            return asset.text;
        }
    }
}
