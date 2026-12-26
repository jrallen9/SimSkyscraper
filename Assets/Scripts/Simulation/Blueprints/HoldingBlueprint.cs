using UnityEngine;

namespace Game.Simulation.Blueprints
{
    /// <summary>A piece the owner can hold, as a blueprint asset (ADR005, Formulas.md 69).</summary>
    [CreateAssetMenu(menuName = "Game/Blueprints/Holding", fileName = "Holding")]
    public sealed class HoldingBlueprint : ScriptableObject
    {
        public HoldingDef Definition = new HoldingDef();
    }
}
