using System.Collections.Generic;

namespace Game.Simulation.Blueprints
{
    /// <summary>The groups the build toolbar sorts rooms into. Transport has its own group, made of the transport blueprints.</summary>
    public enum BuildGroup
    {
        /// <summary>What the tower stands on and is entered through: lobby, sky lobby, parking garage (and bare floor).</summary>
        Infrastructure = 0,
        Homes = 1,
        Offices = 2,
        Shops = 3,
        /// <summary>Rooms that serve the tower's tenants and businesses: security, clinic, maintenance, docks, storage, amenities.</summary>
        Services = 4,
        /// <summary>Rooms that supply power or water.</summary>
        Utilities = 5,
    }

    /// <summary>
    /// How the build toolbar reads the blueprints: which group a room belongs to, and which research opens a locked one.
    /// It lives with the blueprints, not the HUD, so the headless tests can check that every shipped room lands where intended.
    /// </summary>
    public static class BuildMenu
    {
        public static BuildGroup GroupOf(RoomDef def)
        {
            if (def.PowerSupply > 0f || def.WaterSupply > 0f) return BuildGroup.Utilities;
            if (def.Category == RoomCategory.Entrance || def.IsSkyLobby) return BuildGroup.Infrastructure;
            if (def.Category == RoomCategory.Residential) return BuildGroup.Homes;
            if (def.Category == RoomCategory.Workplace) return BuildGroup.Offices;
            if (def.Category == RoomCategory.Commercial && !def.ProvidesService && def.AmenityValue <= 0f) return BuildGroup.Shops;
            return BuildGroup.Services;
        }

        /// <summary>The research node that grants this unlock id, or null if the id is empty or nothing grants it.</summary>
        public static TechNodeDef NodeGranting(BlueprintDatabase blueprints, string unlockId)
        {
            if (string.IsNullOrEmpty(unlockId)) return null;
            IReadOnlyList<TechNodeDef> tech = blueprints.Tech;
            for (int i = 0; i < tech.Count; i++)
            {
                TechNodeDef node = tech[i];
                if (node.Id == unlockId || node.Unlocks.Contains(unlockId)) return node;
            }
            return null;
        }
    }
}
