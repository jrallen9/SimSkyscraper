using UnityEngine;

namespace Game.Simulation.Blueprints
{
    // A blueprint asset (ADR005). It embeds the plain definition the simulation uses; fields that
    // only presentation needs (prefabs, icons) will sit beside it and are not baked.
    // The blueprint asset classes are the only place the simulation assembly touches UnityEngine.
    [CreateAssetMenu(menuName = "Game/Blueprints/Transport", fileName = "Transport")]
    public sealed class TransportBlueprint : ScriptableObject
    {
        public TransportDef Definition = new TransportDef();
    }
}
