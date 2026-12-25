using UnityEngine;

namespace Game.Simulation.Blueprints
{
    /// <summary>A scenario as a blueprint asset (ADR005, Formulas.md 66).</summary>
    [CreateAssetMenu(menuName = "Game/Blueprints/Scenario", fileName = "Scenario")]
    public sealed class ScenarioBlueprint : ScriptableObject
    {
        public ScenarioDef Definition = new ScenarioDef();
    }
}
