using UnityEngine;

namespace Game.Simulation.Blueprints
{
    /// <summary>A research tree node as a blueprint asset (ADR005, Formulas.md 53).</summary>
    [CreateAssetMenu(menuName = "Game/Blueprints/Tech Node", fileName = "TechNode")]
    public sealed class TechNodeBlueprint : ScriptableObject
    {
        public TechNodeDef Definition = new TechNodeDef();
    }
}
