using System.Collections.Generic;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Core
{
    /// <summary>
    /// How far the city behind the tower has moved into the future. It is read from the research the tower
    /// already holds, so nothing new is saved: the era from the share of the tech tree researched, weighed by
    /// cost, and each named feature from one tech node. Nothing in the simulation depends on it; the skyline
    /// view draws from it.
    /// </summary>
    public static class SkylineProgress
    {
        /// <summary>The last era. Eras run from 0, the city as a new tower finds it.</summary>
        public const int MaxEra = 4;

        /// <summary>The share of the tree, by research cost, at which eras 1 to 4 begin. First guesses.</summary>
        private static readonly float[] EraShares = { 0.08f, 0.30f, 0.55f, 0.80f };

        private static readonly LocList EraNames = new LocList(
            "skyline.present_day_city",
            "skyline.glass_boom",
            "skyline.maglev_metropolis",
            "skyline.sky_lane_city",
            "skyline.orbital_gateway");

        /// <summary>The node that puts maglev lines through the city, and the one that sends shuttles up from it.</summary>
        public const string MaglevNode = "tech.transit";
        public const string ShuttleNode = "tech.docking_port";
        // Room for the connections part-way up the tower when they are built: each is one more node named here
        // and one more flag on SkylineLevel (elevated rail, air taxi decks, skybridges).

        /// <summary>A plain name for an era, for the debug console.</summary>
        public static string EraName(int era) { return EraNames[era < 0 ? 0 : era > MaxEra ? MaxEra : era]; }

        /// <summary>The share of the tech tree this tower has researched, each node weighed by its cost. 0 with no tree.</summary>
        public static float ResearchedShare(BlueprintDatabase blueprints, List<string> unlocked)
        {
            long all = 0, held = 0;
            foreach (TechNodeDef n in blueprints.Tech)
            {
                // Standing programmes have no end, so they are not part of the tree the skyline follows.
                if (n.Programme != ProgrammeKind.None) continue;
                all += n.ResearchCost;
                if (unlocked.Contains(n.Id)) held += n.ResearchCost;
            }
            return all > 0 ? (float)held / all : 0f;
        }

        public static int EraOf(float share)
        {
            int era = 0;
            while (era < MaxEra && share >= EraShares[era]) era++;
            return era;
        }

        public static SkylineLevel Of(BlueprintDatabase blueprints, List<string> unlocked)
        {
            return new SkylineLevel
            {
                Era = EraOf(ResearchedShare(blueprints, unlocked)),
                Maglev = unlocked.Contains(MaglevNode),
                Shuttles = unlocked.Contains(ShuttleNode),
            };
        }
    }

    /// <summary>What the skyline shows: the era of its buildings, and the features single tech nodes add.</summary>
    public struct SkylineLevel
    {
        public int Era;
        /// <summary>Elevated maglev lines run through the city.</summary>
        public bool Maglev;
        /// <summary>Shuttles climb from the city to orbit.</summary>
        public bool Shuttles;
    }
}
