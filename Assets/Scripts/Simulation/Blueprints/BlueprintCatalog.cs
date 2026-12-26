using System.Collections.Generic;
using UnityEngine;

namespace Game.Simulation.Blueprints
{
    /// <summary>The list of blueprint assets a build ships with. Boot loads this one asset and bakes it.</summary>
    [CreateAssetMenu(menuName = "Game/Blueprints/Catalog", fileName = "BlueprintCatalog")]
    public sealed class BlueprintCatalog : ScriptableObject
    {
        public List<RoomBlueprint> Rooms = new List<RoomBlueprint>();
        public List<TransportBlueprint> Transports = new List<TransportBlueprint>();
        public List<CohortArchetypeBlueprint> Cohorts = new List<CohortArchetypeBlueprint>();
        public BalanceConstantsBlueprint Balance;
        public List<TechNodeBlueprint> Tech = new List<TechNodeBlueprint>();
        public List<ScenarioBlueprint> Scenarios = new List<ScenarioBlueprint>();
        public List<HoldingBlueprint> Holdings = new List<HoldingBlueprint>();
    }
}
