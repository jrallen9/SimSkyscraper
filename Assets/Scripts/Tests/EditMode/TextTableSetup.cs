using System.IO;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Loads the English text table once before any test runs, so the tests read the same words the player does
    /// (Sprint5.md S5-03). The simulation reads no file itself; in the game the presentation layer does this.
    /// </summary>
    [SetUpFixture]
    public sealed class TextTableSetup
    {
        [OneTimeSetUp]
        public void LoadTheEnglishTable()
        {
            Loc.TestLanguage = false;
            Loc.Load(File.ReadAllText(TablePath(Loc.SourceLanguage)), Loc.SourceLanguage);
        }

        /// <summary>Finds Assets/Resources/Text from Unity (project root) or from the headless test run.</summary>
        internal static string TableFolder()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), TestContext.CurrentContext.TestDirectory })
            {
                DirectoryInfo dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, "Assets", "Resources", "Text");
                    if (Directory.Exists(candidate)) return candidate;
                    dir = dir.Parent;
                }
            }
            throw new FileNotFoundException("Assets/Resources/Text was not found above the test directory.");
        }

        internal static string TablePath(string language) { return Path.Combine(TableFolder(), language + ".json"); }

        /// <summary>The folder that holds Assets, for the tests that read the sources.</summary>
        internal static string ProjectRoot() { return Directory.GetParent(Directory.GetParent(Directory.GetParent(TableFolder()).FullName).FullName).FullName; }
    }
}
