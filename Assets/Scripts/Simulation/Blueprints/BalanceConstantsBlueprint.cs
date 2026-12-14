using UnityEngine;

namespace Game.Simulation.Blueprints
{
    // A blueprint asset (ADR005). It embeds the plain definition the simulation uses; fields that
    // only presentation needs (prefabs, icons) will sit beside it and are not baked.
    // The blueprint asset classes are the only place the simulation assembly touches UnityEngine.
    [CreateAssetMenu(menuName = "Game/Blueprints/Balance Constants", fileName = "BalanceConstants")]
    public sealed class BalanceConstantsBlueprint : ScriptableObject
    {
        public BalanceDef Constants = new BalanceDef();
    }
}
