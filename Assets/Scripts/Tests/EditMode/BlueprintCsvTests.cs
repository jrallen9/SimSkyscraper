using System.Collections.Generic;
using Game.Simulation.Blueprints;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The CSV bulk-editing path (Sprint2 S2-09): tables round-trip, edits land, and bad cells are reported.</summary>
    public class BlueprintCsvTests
    {
        private static string Hash(List<RoomDef> rooms, List<TransportDef> transports, List<CohortArchetypeDef> cohorts, BalanceDef balance)
        {
            return new BlueprintDatabase(rooms, transports, cohorts, balance, TestBlueprints.Tech()).ContentHash;
        }

        [Test]
        public void ExportedTablesApplyBackWithoutChangingAnything()
        {
            string expected = TestBlueprints.Build().ContentHash;
            List<RoomDef> rooms = TestBlueprints.Rooms();
            List<TransportDef> transports = TestBlueprints.Transports();
            List<CohortArchetypeDef> cohorts = TestBlueprints.Cohorts();
            BalanceDef balance = TestBlueprints.Balance();

            var errors = new List<string>();
            errors.AddRange(BlueprintCsv.Apply(BlueprintCsv.Export(TestBlueprints.Rooms()), rooms, "Rooms"));
            errors.AddRange(BlueprintCsv.Apply(BlueprintCsv.Export(TestBlueprints.Transports()), transports, "Transports"));
            errors.AddRange(BlueprintCsv.Apply(BlueprintCsv.Export(TestBlueprints.Cohorts()), cohorts, "Cohorts"));
            errors.AddRange(BlueprintCsv.ApplySingle(BlueprintCsv.ExportSingle(TestBlueprints.Balance()), balance, "Balance"));

            Assert.IsEmpty(errors);
            Assert.AreEqual(expected, Hash(rooms, transports, cohorts, balance));
        }

        [Test]
        public void OneEditedCellReachesTheDefinitionAndNothingElse()
        {
            List<RoomDef> rooms = TestBlueprints.Rooms();
            RoomDef office = rooms.Find(r => r.Id == TestBlueprints.Office);
            RoomDef apartment = rooms.Find(r => r.Id == TestBlueprints.Apartment);
            long apartmentRent = apartment.BaseRent;

            List<string> errors = BlueprintCsv.Apply("Id,BaseRent,Sensitivity[0],UpkeepIsFixed,PlacementRules\n" +
                TestBlueprints.Office + ",75000,0.25,yes,\"MinFloor, MaxFloor\"\n", rooms, "Rooms");

            Assert.IsEmpty(errors);
            Assert.AreEqual(75000, office.BaseRent);
            Assert.AreEqual(0.25f, office.Sensitivity[0]);
            Assert.IsTrue(office.UpkeepIsFixed);
            Assert.AreEqual(PlacementRules.MinFloor | PlacementRules.MaxFloor, office.PlacementRules);
            Assert.AreEqual(apartmentRent, apartment.BaseRent);
        }

        [Test]
        public void BalanceTableSetsAConstant()
        {
            BalanceDef balance = TestBlueprints.Balance();
            List<string> errors = BlueprintCsv.ApplySingle("Key,Value\r\nWearPerDay,0.5\r\nStartingBalance,123\r\n", balance, "Balance");
            Assert.IsEmpty(errors);
            Assert.AreEqual(0.5f, balance.WearPerDay);
            Assert.AreEqual(123, balance.StartingBalance);
        }

        [Test]
        public void BadCellsAreReportedByRowAndColumn()
        {
            List<RoomDef> rooms = TestBlueprints.Rooms();
            long rent = rooms.Find(r => r.Id == TestBlueprints.Office).BaseRent;
            List<string> errors = BlueprintCsv.Apply("Id,BaseRent,Category,Nonsense\n" +
                TestBlueprints.Office + ",lots,Palace,1\n" +
                "room.missing,1,Workplace,1\n" +
                TestBlueprints.Office + ",1,Workplace,1\n" +
                "short,row\n", rooms, "Rooms");

            Assert.AreEqual(6, errors.Count, string.Join("\n", errors));
            StringAssert.Contains("unknown column 'Nonsense'", errors[0]);
            StringAssert.Contains("row 2", errors[1]);
            StringAssert.Contains("BaseRent", errors[1]);
            StringAssert.Contains("Palace", errors[2]);
            StringAssert.Contains("room.missing", errors[3]);
            StringAssert.Contains("appears twice", errors[4]);
            StringAssert.Contains("cells", errors[5]);
            Assert.AreEqual(rent, rooms.Find(r => r.Id == TestBlueprints.Office).BaseRent, "A bad cell leaves the old value.");
        }

        [Test]
        public void QuotedCellsKeepCommasQuotesAndLineBreaks()
        {
            List<List<string>> rows = BlueprintCsv.Parse("a,\"b,c\",\"say \"\"hi\"\"\"\n\"two\nlines\",,z");
            Assert.AreEqual(2, rows.Count);
            CollectionAssert.AreEqual(new[] { "a", "b,c", "say \"hi\"" }, rows[0]);
            CollectionAssert.AreEqual(new[] { "two\nlines", "", "z" }, rows[1]);
        }

        [Test]
        public void TheShippedSetPassesValidation()
        {
            Assert.IsEmpty(BlueprintValidator.Validate(TestBlueprints.Build()));
        }

        [Test]
        public void ValidationNamesNegativeNumbersAndDanglingReferences()
        {
            List<RoomDef> rooms = TestBlueprints.Rooms();
            RoomDef office = rooms.Find(r => r.Id == TestBlueprints.Office);
            office.BaseRent = -5;
            office.CohortArchetypeId = "cohort.nobody";
            office.Sensitivity[1] = float.NaN;
            BalanceDef balance = TestBlueprints.Balance();
            balance.WearPerDay = -0.1f;

            List<string> errors = BlueprintValidator.Validate(rooms, TestBlueprints.Transports(), TestBlueprints.Cohorts(), balance);
            string all = string.Join("\n", errors);

            Assert.AreEqual(4, errors.Count, all);
            StringAssert.Contains("BaseRent is negative", all);
            StringAssert.Contains("unknown cohort 'cohort.nobody'", all);
            StringAssert.Contains("Sensitivity[1] is not a finite number", all);
            StringAssert.Contains("Balance: WearPerDay is negative", all);
        }
    }
}
