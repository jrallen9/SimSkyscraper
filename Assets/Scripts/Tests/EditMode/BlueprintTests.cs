using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>S1-04: blueprint definitions.</summary>
    public class BlueprintTests
    {
        private static T Asset<T>() where T : UnityEngine.ScriptableObject
        {
#if UNITY_5_3_OR_NEWER
            return UnityEngine.ScriptableObject.CreateInstance<T>();
#else
            return Activator.CreateInstance<T>();
#endif
        }

        [Test]
        public void BakingBlueprintObjectsGivesTheSameDatabaseAsBuildingInCode()
        {
            var rooms = new List<RoomBlueprint>();
            foreach (RoomDef def in TestBlueprints.Rooms()) { var a = Asset<RoomBlueprint>(); a.Definition = def; rooms.Add(a); }
            var transports = new List<TransportBlueprint>();
            foreach (TransportDef def in TestBlueprints.Transports()) { var a = Asset<TransportBlueprint>(); a.Definition = def; transports.Add(a); }
            var cohorts = new List<CohortArchetypeBlueprint>();
            foreach (CohortArchetypeDef def in TestBlueprints.Cohorts()) { var a = Asset<CohortArchetypeBlueprint>(); a.Definition = def; cohorts.Add(a); }
            var balance = Asset<BalanceConstantsBlueprint>();
            balance.Constants = TestBlueprints.Balance();

            var tech = new List<TechNodeBlueprint>();
            foreach (TechNodeDef def in TestBlueprints.Tech()) { var a = Asset<TechNodeBlueprint>(); a.Definition = def; tech.Add(a); }

            var scenarios = new List<ScenarioBlueprint>();
            foreach (ScenarioDef def in TestBlueprints.Scenarios()) { var a = Asset<ScenarioBlueprint>(); a.Definition = def; scenarios.Add(a); }

            var holdings = new List<HoldingBlueprint>();
            foreach (HoldingDef def in TestBlueprints.Holdings()) { var a = Asset<HoldingBlueprint>(); a.Definition = def; holdings.Add(a); }

            BlueprintDatabase baked = BlueprintBaker.Bake(rooms, transports, cohorts, balance, tech, scenarios, holdings);
            BlueprintDatabase coded = TestBlueprints.Build();
            Assert.AreEqual(coded.ContentHash, baked.ContentHash);
            Assert.AreEqual(BlueprintCsv.Export(new List<ScenarioDef>(coded.Scenarios)), BlueprintCsv.Export(new List<ScenarioDef>(baked.Scenarios)), "The scenarios come through the bake.");
            Assert.AreNotSame(scenarios[0].Definition, baked.Scenarios[0]);
            Assert.AreEqual(BlueprintCsv.Export(new List<HoldingDef>(coded.Holdings)), BlueprintCsv.Export(new List<HoldingDef>(baked.Holdings)), "The owner's pieces come through the bake.");

            // The bake copies: changing the asset afterwards must not reach the database.
            RoomDef bakedOffice;
            Assert.IsTrue(baked.TryGetRoom(TestBlueprints.Office, out bakedOffice));
            foreach (RoomBlueprint a in rooms)
            {
                Assert.AreNotSame(a.Definition, bakedOffice);
                a.Definition.BaseRent += 1;
            }
            Assert.AreEqual(coded.ContentHash, StateHasherOf(baked));
        }

        private static string StateHasherOf(BlueprintDatabase db)
        {
            return new BlueprintDatabase(db.Rooms, db.Transports, db.Cohorts, db.Balance, db.Tech).ContentHash;
        }

#if UNITY_EDITOR
        [Test]
        public void BakingTheProjectAssetsGivesTheSameDatabaseAsBuildingInCode()
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:BlueprintCatalog", new[] { "Assets/Data" });
            Assert.AreEqual(1, guids.Length, "Expected exactly one BlueprintCatalog asset under Assets/Data.");
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<BlueprintCatalog>(UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]));
            Assert.AreEqual(TestBlueprints.Build().ContentHash, BlueprintBaker.Bake(catalog).ContentHash,
                "Assets/Data and TestBlueprints have drifted apart. Regenerate the assets or update the code.");
            // Scenarios are not part of the content hash, so they are compared by their table.
            Assert.AreEqual(BlueprintCsv.Export(TestBlueprints.Scenarios()), BlueprintCsv.Export(new List<ScenarioDef>(BlueprintBaker.Bake(catalog).Scenarios)),
                "The scenario assets under Assets/Data/Scenarios differ from TestBlueprints. Regenerate the assets or update the code.");
            Assert.AreEqual(BlueprintCsv.Export(new List<HoldingDef>(TestBlueprints.Build().Holdings)), BlueprintCsv.Export(new List<HoldingDef>(BlueprintBaker.Bake(catalog).Holdings)),
                "The holding assets under Assets/Data/Holdings differ from TestBlueprints. Regenerate the assets or update the code.");
        }
#endif

        [Test]
        public void EveryBalanceConstantIsSet()
        {
            // A constant left at zero is almost always a forgotten value, and several are divisors.
            BalanceDef balance = TestBlueprints.Balance();
            foreach (var field in ReflectionCache.Fields(typeof(BalanceDef)))
            {
                object value = field.GetValue(balance);
                var shares = value as float[];
                if (shares != null)
                {
                    float sum = 0f;
                    foreach (float share in shares) sum += share;
                    Assert.AreEqual(1f, sum, 1e-4f, "BalanceDef." + field.Name + " must add up to 1.");
                    continue;
                }
                Assert.AreNotEqual(0.0, Convert.ToDouble(value), "BalanceDef." + field.Name + " is zero.");
            }
        }

        [Test]
        public void DatabaseRejectsBadContent()
        {
            var twice = TestBlueprints.Rooms();
            twice.Add(twice[0]);
            Assert.Throws<ArgumentException>(() => new BlueprintDatabase(twice, TestBlueprints.Transports(), TestBlueprints.Cohorts(), TestBlueprints.Balance()));

            var wrongPrefix = TestBlueprints.Rooms();
            wrongPrefix[0].Id = "lobby";
            Assert.Throws<ArgumentException>(() => new BlueprintDatabase(wrongPrefix, TestBlueprints.Transports(), TestBlueprints.Cohorts(), TestBlueprints.Balance()));

            var noCohort = TestBlueprints.Rooms();
            noCohort[1].CohortArchetypeId = "cohort.nobody";
            Assert.Throws<ArgumentException>(() => new BlueprintDatabase(noCohort, TestBlueprints.Transports(), TestBlueprints.Cohorts(), TestBlueprints.Balance()));
        }

        [Test]
        public void ScheduleRatesAreSane()
        {
            foreach (CohortArchetypeDef cohort in TestBlueprints.Cohorts())
                foreach (ScheduleCurveDef curve in cohort.Schedules)
                    foreach (float rate in curve.HourlyRate)
                        Assert.IsTrue(rate >= 0f && rate <= 1f, cohort.Id + " has an hourly rate outside 0 to 1.");
        }
    }
}
