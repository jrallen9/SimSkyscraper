using Game.Presentation.Controllers;
using Game.Simulation.Core;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Grants everything on the research tree (Formulas.md 53, 54) at once, for looking at rooms without
    /// playing for them. Run it while the World scene is playing.
    /// </summary>
    public static class DebugUnlocks
    {
        [MenuItem("Game/Debug/Unlock Research Items")]
        public static void Run()
        {
            WorldBootstrap world = Object.FindAnyObjectByType<WorldBootstrap>();
            if (world == null || world.Runner == null || world.Runner.Sim == null)
            {
                Debug.LogWarning("Unlock Research Items: enter Play mode in the World scene first.");
                return;
            }
            foreach (string unlock in ResearchRoster.Everything(world.Runner.Sim.Blueprints)) world.Runner.Enqueue(Command.Unlock(unlock));
            Debug.Log("Unlocked everything on the research tree.");
        }
    }
}
