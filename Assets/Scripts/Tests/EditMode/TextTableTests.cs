using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Sprint5.md S5-03: every word the player reads comes from one table. These tests read the sources and the table,
    /// so they catch English written into the code, a key the table lacks, and a text nobody uses. The made-up test
    /// language checks the same thing from the other side: text built in it holds no plain letter.
    /// </summary>
    public sealed class TextTableTests
    {
        // ---- Loc itself ----

        [Test]
        public void ATextIsFoundByItsKeyAndTakesValues()
        {
            Assert.AreEqual("Budget", Loc.T("budget.budget"));
            Assert.AreEqual("Balance 12 ripples", Loc.T("hud.balance_2", Setting.Money(12)));
            Assert.AreEqual("", Loc.T(""));
            Assert.AreEqual("", Loc.T(null));
        }

        [Test]
        public void AMissingKeyShowsInBracketsAndIsRemembered()
        {
            Assert.AreEqual("[[no.such_key]]", Loc.T("no.such_key"));
            Assert.AreEqual("[[no.such_key]]", Loc.T("no.such_key", 3));
            CollectionAssert.Contains(new List<string>(Loc.Missing), "no.such_key");
            Assert.IsFalse(Loc.Has("no.such_key"));
        }

        [Test]
        public void TheTestLanguageSwapsEveryLetterAndKeepsPlaceholders()
        {
            Assert.AreEqual("Ɓūďĝēţ", Loc.ToTestLanguage("Budget"));
            Assert.AreEqual("Ďāŷ {0}  {1:00}:{2}", Loc.ToTestLanguage("Day {0}  {1:00}:{2}"));
            Assert.AreEqual("{{ǫ}} 100%", Loc.ToTestLanguage("{{q}} 100%"));
            Assert.IsFalse(Loc.HasPlainLetter(Loc.ToTestLanguage("The quick brown fox jumps over the lazy dog. THE QUICK BROWN FOX JUMPS OVER THE LAZY DOG.")));
            Assert.IsTrue(Loc.HasPlainLetter("Ɓūďĝēt"));
        }

        [Test]
        public void AListOfKeysFollowsTheLanguage()
        {
            var list = new LocList("budget.budget", "");
            Assert.AreEqual(2, list.Length);
            Assert.AreEqual("Budget", list[0]);
            Assert.AreEqual("", list[1]);
            InTestLanguage(() => Assert.AreEqual("Ɓūďĝēţ", list[0]));
            Assert.AreEqual("Budget", list[0]);
        }

        [Test]
        public void LoadingRefusesATableThatIsNotKeysAndTexts()
        {
            string good = File.ReadAllText(TextTableSetup.TablePath(Loc.SourceLanguage));
            try
            {
                Assert.Throws<FormatException>(() => Loc.Load("[1, 2]"));
                Assert.Throws<FormatException>(() => Loc.Load("{ \"a.b\": 3 }"));
                Assert.Throws<FormatException>(() => Loc.Load("{ \"a.b\": \"x\", \"a.b\": \"y\" }"));
            }
            finally { Loc.Load(good); }
            Assert.AreEqual("Budget", Loc.T("budget.budget"));
        }

        // ---- The table ----

        private static readonly Regex KeyShape = new Regex("^[a-z0-9_]+(\\.[a-z0-9_]+)+$");

        [Test]
        public void EveryTextInTheTableIsAUsableTemplate()
        {
            var problems = new List<string>();
            var values = new object[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 };
            foreach (string key in Loc.Keys)
            {
                if (!KeyShape.IsMatch(key)) problems.Add(key + ": a key is lower case words joined by dots and underscores");
                string text = Loc.Raw(key);
                if (text.Length == 0) problems.Add(key + ": empty text");
                try { string.Format(text, values); }
                catch (FormatException) { problems.Add(key + ": not a valid template (a single brace must be doubled): " + text); }
                if (Loc.HasPlainLetter(Loc.ToTestLanguage(text).Replace("{{", "").Replace("}}", "")) && !Regex.IsMatch(text, "\\{\\d+:[^}]*[A-Za-z]"))
                    problems.Add(key + ": the test language leaves a letter in it");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void EveryBlueprintHasItsNameAndSummaryInTheTable()
        {
            var problems = new List<string>();
            foreach (string key in BlueprintKeys(TestBlueprints.Build()))
                if (!Loc.Has(key)) problems.Add(key);
            Assert.IsEmpty(problems, "Missing from Assets/Resources/Text/en.json:\n" + string.Join("\n", problems));
            foreach (RoomDef def in TestBlueprints.Rooms()) Assert.AreEqual(def.Id + ".name", def.DisplayNameKey, "The screens ask for a room's name by its id.");
            foreach (TransportDef def in TestBlueprints.Transports()) Assert.AreEqual(def.Id + ".name", def.DisplayNameKey);
        }

        private static List<string> BlueprintKeys(BlueprintDatabase db)
        {
            var keys = new List<string>();
            foreach (RoomDef def in db.Rooms) keys.Add(def.DisplayNameKey);
            foreach (TransportDef def in db.Transports) keys.Add(def.DisplayNameKey);
            foreach (TechNodeDef def in db.Tech) { keys.Add(def.DisplayNameKey); keys.Add(def.Id + ".summary"); }
            foreach (ScenarioDef def in db.Scenarios) { keys.Add(def.DisplayNameKey); keys.Add(def.Id + ".brief"); }
            foreach (HoldingDef def in db.Holdings) { keys.Add(def.DisplayNameKey); keys.Add(def.Id + ".summary"); }
            return keys;
        }

        // ---- The sources ----

        /// <summary>The folders whose every string is either a key, a code word, or listed below as not for the player.</summary>
        private static readonly string[] ScannedFolders = { "Assets/Scripts/Presentation/UI", "Assets/Scripts/Presentation/Controllers" };
        /// <summary>Simulation files that word what the player reads. A new one that does is added here.</summary>
        private static readonly string[] ScannedFiles =
        {
            "Assets/Scripts/Simulation/Core/EstateText.cs", "Assets/Scripts/Simulation/Core/FundText.cs", "Assets/Scripts/Simulation/Core/ScenarioText.cs",
            "Assets/Scripts/Simulation/Core/TitleMenu.cs", "Assets/Scripts/Simulation/Core/Setting.cs", "Assets/Scripts/Simulation/Core/SkylineProgress.cs",
            "Assets/Scripts/Simulation/Tower/SampleTowers.cs", "Assets/Scripts/Simulation/Save/SaveSlots.cs", "Assets/Scripts/Simulation/Economy/IncidentSystem.cs",
            "Assets/Scripts/Simulation/Blueprints/Defs.cs",
        };

        /// <summary>
        /// Lines that may hold English because nobody plays them: log lines, errors for a programmer, and the names of
        /// scene objects. A line counts when it holds one of these.
        /// </summary>
        private static readonly string[] NotForThePlayer =
        {
            "Debug.Log", "Exception(", "new GameObject(", "Child<", "WorldSpace.NewBox(", ".name = ", "SaveCodec.Save(", "public const string", "throw ",
            "PlayerPrefs", "private const string", "GetCommandLineArgs",
            // The way out for anything else: end the line with this comment and say nothing more.
            "// text: not shown",
        };

        private struct Literal { public string File; public int Line; public string Text; public string LineText; }

        private static List<Literal> Literals()
        {
            string root = TextTableSetup.ProjectRoot();
            var files = new List<string>();
            foreach (string folder in ScannedFolders) files.AddRange(Directory.GetFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories));
            foreach (string file in ScannedFiles) files.Add(Path.Combine(root, file));
            files.Sort(StringComparer.Ordinal);
            var found = new List<Literal>();
            foreach (string file in files)
            {
                string source = File.ReadAllText(file);
                string[] lines = source.Split('\n');
                string name = file.Substring(root.Length + 1).Replace('\\', '/');
                int line = 1;
                for (int i = 0; i < source.Length; i++)
                {
                    char c = source[i];
                    if (c == '\n') { line++; continue; }
                    if (c == '/' && i + 1 < source.Length && source[i + 1] == '/') { while (i < source.Length && source[i] != '\n') i++; line++; continue; }
                    if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
                    {
                        i += 2;
                        while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/')) { if (source[i] == '\n') line++; i++; }
                        i++;
                        continue;
                    }
                    if (c == '\'') { i++; if (i < source.Length && source[i] == '\\') i++; while (i < source.Length && source[i] != '\'') i++; continue; }
                    if (c != '"') continue;
                    var text = new StringBuilder();
                    i++;
                    while (i < source.Length && source[i] != '"')
                    {
                        if (source[i] == '\\' && i + 1 < source.Length) { text.Append(source[i + 1] == 'n' ? '\n' : source[i + 1]); i += 2; continue; }
                        text.Append(source[i]);
                        i++;
                    }
                    found.Add(new Literal { File = name, Line = line, Text = text.ToString(), LineText = lines[line - 1] });
                }
            }
            return found;
        }

        /// <summary>A code word, not words: an id, a path, a number format, a colour, a single key cap.</summary>
        private static bool IsCodeWord(string text)
        {
            string t = text.Trim();
            if (!Regex.IsMatch(t, "[A-Za-z]{2}")) return true;
            if (Regex.IsMatch(t, "^[0#.,%+;\\- ]*[NFDXPGE]?\\d*$")) return true;
            if (Regex.IsMatch(t, "^[+\\-]?[0#.,]+[0#.,%;+\\- x]*$")) return true;
            if (t.IndexOf(' ') < 0 && Regex.IsMatch(t, "[A-Za-z0-9]\\.[A-Za-z]")) return true;
            if (t.IndexOf(' ') < 0 && Regex.IsMatch(t, "^\\.?[a-z0-9]+(_[a-z0-9]+)*\\.?$") && (t.IndexOf('_') >= 0 || t.IndexOf('.') >= 0)) return true;
            if (t.IndexOf(' ') < 0 && t.IndexOf('/') >= 0) return true;
            if (Regex.IsMatch(t, "^[dMyHhms][dMyHhms ,:./-]*$")) return true; // a date format
            return false;
        }

        [Test]
        public void NoPlayerFacingEnglishIsLeftInTheCode()
        {
            var problems = new List<string>();
            foreach (Literal literal in Literals())
            {
                if (Loc.Has(literal.Text) || IsCodeWord(literal.Text)) continue;
                bool excused = false;
                foreach (string mark in NotForThePlayer) if (literal.LineText.Contains(mark)) { excused = true; break; }
                if (excused) continue;
                problems.Add(literal.File + ":" + literal.Line + "  \"" + literal.Text.Replace("\n", "\\n") + "\"");
            }
            Assert.IsEmpty(problems, "English written into the code. Put the words in Assets/Resources/Text/en.json and name the key with Loc.T:\n" + string.Join("\n", problems));
        }

        [Test]
        public void EveryKeyTheCodeNamesIsInTheTable()
        {
            var problems = new List<string>();
            foreach (Literal literal in Literals())
            {
                // A literal handed to the table: the first thing in Loc.T(...), Loc.Raw(...), or inside a LocList.
                if (!KeyShape.IsMatch(literal.Text) || Loc.Has(literal.Text)) continue;
                if (Regex.IsMatch(literal.LineText, "Loc\\.(T|Raw)\\(\\s*\"" + Regex.Escape(literal.Text) + "\"") ||
                    Regex.IsMatch(literal.LineText, "^\\s*\"" + Regex.Escape(literal.Text) + "\"[,)]") || literal.LineText.Contains("new LocList("))
                    problems.Add(literal.File + ":" + literal.Line + "  " + literal.Text);
            }
            Assert.IsEmpty(problems, "Keys the code asks for that Assets/Resources/Text/en.json does not hold:\n" + string.Join("\n", problems));
        }

        [Test]
        public void EveryTextInTheTableIsUsed()
        {
            var used = new HashSet<string>();
            foreach (Literal literal in Literals()) used.Add(literal.Text);
            foreach (string key in BlueprintKeys(TestBlueprints.Build())) used.Add(key);
            // Summaries of rooms and transports are asked for by id, for the build menu.
            foreach (RoomDef def in TestBlueprints.Rooms()) used.Add(def.Id + ".summary");
            foreach (TransportDef def in TestBlueprints.Transports()) used.Add(def.Id + ".summary");
            var unused = new List<string>();
            foreach (string key in Loc.Keys) if (!used.Contains(key)) unused.Add(key);
            Assert.IsEmpty(unused, "Texts in the table that nothing asks for. Remove them, so nobody translates words that are never shown:\n" + string.Join("\n", unused));
        }

        // ---- The test language over the wording the simulation holds ----

        private static void InTestLanguage(Action body)
        {
            Loc.TestLanguage = true;
            try { body(); }
            finally { Loc.TestLanguage = false; }
        }

        [Test]
        public void TheTestLanguageLeavesNoEnglishInTheWordingTheSimulationHolds()
        {
            BlueprintDatabase db = TestBlueprints.BuildRich();
            TowerSim sim = SampleTowers.Build(SampleTower.Large, db, 5);
            TestTower.Run(sim, GameClock.TicksPerDay + 40);
            var problems = new List<string>();
            InTestLanguage(() =>
            {
                Action<string, string> see = (what, text) => { if (Loc.HasPlainLetter(text)) problems.Add(what + ": " + text.Replace("\n", " / ")); };
                see("city", Setting.City); see("money", Setting.Money(1200)); see("charter", Setting.CharterBody + Setting.CharterBodyShort + Setting.RailCompany + Setting.LaunchCompany);
                // Not every room has a summary for the build menu yet; one that has it is read like any other text.
                foreach (RoomDef def in db.Rooms) { see(def.Id, def.Title); if (Loc.Has(def.Id + ".summary")) see(def.Id, Loc.T(def.Id + ".summary")); }
                foreach (TransportDef def in db.Transports) { see(def.Id, def.Title); if (Loc.Has(def.Id + ".summary")) see(def.Id, Loc.T(def.Id + ".summary")); }
                foreach (TechNodeDef def in db.Tech) see(def.Id, def.Title + def.Summary);
                foreach (ScenarioDef def in db.Scenarios)
                {
                    see(def.Id, def.Title + def.Brief);
                    see(def.Id + " described", ScenarioText.Describe(def, db.Balance));
                    for (int i = 0; i < ScenarioDef.GoalSlots; i++) see(def.Id + " goal", ScenarioText.Goal(def, i));
                }
                foreach (HoldingDef def in db.Holdings)
                {
                    see(def.Id, def.Title + def.Summary);
                    see(def.Id + " lot", EstateText.LotLine(sim, def));
                    see(def.Id + " where", EstateText.Where(sim, def));
                    if (def.Class == HoldingClass.Precious) see(def.Id + " precious", EstateText.PreciousLine(sim, def));
                    if (def.MadeBy != SectorKind.None) see(def.Id + " made", EstateText.CommissionLine(sim, def));
                }
                see("standing", EstateText.StandingLine(sim)); see("estate", EstateText.Summary(sim)); see("broker", EstateText.BrokerSummary(sim));
                see("bank", EstateText.BankSummary(sim)); see("vault", EstateText.VaultSummary(sim)); see("compute", EstateText.ComputeSummary(sim));
                see("training", EstateText.TrainingLine(sim)); see("crown", EstateText.CrownLine(sim)); see("commissions", EstateText.CommissionSummary(sim));
                see("capital", EstateText.WorkingCapitalLine(sim, 0.5f));
                for (int r = 0; r < 6; r++) { see("rank", EstateText.RankName(r)); see("look", EstateText.LookName(r)); }
                foreach (HoldingClass kind in Enum.GetValues(typeof(HoldingClass))) see("class", EstateText.ClassName(kind));
                foreach (RejectReason reason in Enum.GetValues(typeof(RejectReason)))
                {
                    see("why not " + reason, EstateText.WhyNot(reason)); see("why not bonds", EstateText.WhyNotBonds(sim, reason));
                    see("why not credit", EstateText.WhyNotCredit(sim, reason, true) + EstateText.WhyNotCredit(sim, reason, false));
                    see("why not precious", EstateText.WhyNotPrecious(sim, reason)); see("why not racks", EstateText.WhyNotRacks(sim, reason));
                }
                var scratch = new List<HoldingDef>();
                foreach (RoomState room in sim.State.Rooms)
                {
                    see("company", Setting.CompanyName(room));
                    see("room lines", EstateText.RoomLines(sim, room, scratch) + EstateText.VaultRoomLines(sim, room) + EstateText.HallRoomLines(sim, room) + FundText.HouseRoomLines(sim, room));
                }
                see("funds", FundText.Summary(sim)); see("house", FundText.HouseLine(sim));
                for (int k = 0; k < SectorKinds.Count; k++) { see("sector", FundText.SectorTitle((SectorKind)k)); see("fund line", FundText.Line(sim, (SectorKind)k)); }
                foreach (TitleChoice choice in TitleMenu.Choices)
                {
                    see("title", TitleMenu.Label(choice));
                    see("title hint", TitleMenu.Hint(choice, true, 3, "12:00") + TitleMenu.Hint(choice, false, 0, null));
                }
                foreach (LeaveChoice choice in Enum.GetValues(typeof(LeaveChoice))) see("leave", TitleMenu.Label(choice));
                see("leave note", TitleMenu.LeaveNote(true) + TitleMenu.LeaveNote(false)); see("game title", TitleMenu.GameTitle);
                see("play on", ScenarioText.PlayOnLabel + ScenarioText.PlayOnOffer(true) + ScenarioText.PlayOnOffer(false));
                for (int era = 0; era <= SkylineProgress.MaxEra; era++) see("era", SkylineProgress.EraName(era));
                foreach (SampleTower kind in Enum.GetValues(typeof(SampleTower))) see("sample", SampleTowers.DisplayName(kind));
                foreach (IncidentKind kind in Enum.GetValues(typeof(IncidentKind))) see("incident", IncidentModel.Name(kind));
                see("save name", Game.Simulation.Save.SaveSlots.QuickSaveName + Game.Simulation.Save.SaveSlots.SuggestName(sim) + Game.Simulation.Save.SaveSlots.CleanName(""));
            });
            Assert.IsEmpty(problems, "Plain English in text built in the test language, so these words did not come from the table:\n" + string.Join("\n", problems));
            Assert.IsFalse(Loc.TestLanguage);
        }

        [Test]
        public void AScenarioInPlayReadsFromTheTableToo()
        {
            BlueprintDatabase db = TestBlueprints.BuildRich();
            var problems = new List<string>();
            foreach (ScenarioDef def in db.Scenarios)
            {
                TowerSim sim = Scenarios.Start(db, def.Id, 3);
                TestTower.Run(sim, 30);
                InTestLanguage(() =>
                {
                    string text = ScenarioText.Short(sim) + ScenarioText.Outcome(sim) + ScenarioText.Full(sim);
                    if (Loc.HasPlainLetter(text)) problems.Add(def.Id + ": " + text.Replace("\n", " / "));
                });
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
