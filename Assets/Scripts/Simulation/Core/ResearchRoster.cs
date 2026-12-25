using System.Collections.Generic;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Core
{
    /// <summary>
    /// Which unlocks a tower holds without researching them (Formulas.md 54). A game that starts on research holds none.
    /// Every other tower (a save from before rooms were gated, a sample tower, a test tower, a sandbox with everything
    /// open) holds every room and transport it could build before gating, and the nodes that grant them.
    /// </summary>
    public static class ResearchRoster
    {
        /// <summary>Was held for research before the tree existed (Formulas.md 25), so it is never handed out here.</summary>
        private static bool HeldBefore(string unlockId)
        {
            return unlockId == Unlocks.ExpressElevator || unlockId == Unlocks.DestinationControl;
        }

        /// <summary>Adds the unlock of every gated room and transport except the two held before the tree, and each node that grants only those.</summary>
        public static void GrantRooms(BlueprintDatabase blueprints, List<string> unlocked)
        {
            foreach (RoomDef r in blueprints.Rooms) Add(unlocked, r.UnlockId);
            foreach (TransportDef t in blueprints.Transports) Add(unlocked, t.UnlockId);
            foreach (TechNodeDef n in blueprints.Tech)
            {
                bool all = n.Unlocks.Count > 0;
                for (int i = 0; all && i < n.Unlocks.Count; i++) all = unlocked.Contains(n.Unlocks[i]);
                if (all && !unlocked.Contains(n.Id)) unlocked.Add(n.Id);
            }
        }

        /// <summary>Every tech node and everything it grants: the debug "unlock everything".</summary>
        public static List<string> Everything(BlueprintDatabase blueprints)
        {
            var all = new List<string>();
            foreach (TechNodeDef n in blueprints.Tech)
            {
                if (!all.Contains(n.Id)) all.Add(n.Id);
                foreach (string u in n.Unlocks) if (!all.Contains(u)) all.Add(u);
            }
            return all;
        }

        private static void Add(List<string> unlocked, string id)
        {
            if (string.IsNullOrEmpty(id) || HeldBefore(id) || unlocked.Contains(id)) return;
            unlocked.Add(id);
        }
    }
}
