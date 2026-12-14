using UnityEngine;

namespace Game.Simulation.Blueprints
{
    // A blueprint asset (ADR005). It embeds the plain definition the simulation uses; fields that
    // only presentation needs (prefabs, icons) will sit beside it and are not baked.
    // The blueprint asset classes are the only place the simulation assembly touches UnityEngine.
    [CreateAssetMenu(menuName = "Game/Blueprints/Room", fileName = "Room")]
    public sealed class RoomBlueprint : ScriptableObject
    {
        public RoomDef Definition = new RoomDef();
    }
}
