using Game.Presentation.Controllers;
using Game.Simulation.Core;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Until the research milestone (M4) exists, this grants the unlocks it will hand out: destination
    /// control and the express elevator. Run it while the World scene is playing.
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
            world.Runner.Enqueue(Command.Unlock(Unlocks.DestinationControl));
            world.Runner.Enqueue(Command.Unlock(Unlocks.ExpressElevator));
            Debug.Log("Unlocked destination control and the express elevator.");
        }
    }
}
