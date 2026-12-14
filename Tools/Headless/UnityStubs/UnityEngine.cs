// Stand-ins for the few UnityEngine types the simulation assembly may see, so it can be
// compiled and tested with the .NET SDK alone. The forbidden types exist here too, so the
// assembly-scan test can catch a forbidden reference outside the editor as well.
using System;

namespace UnityEngine
{
    public class Object { public string name; }
    public class ScriptableObject : Object { }
    public class Component : Object { }
    public class Behaviour : Component { }
    public class MonoBehaviour : Behaviour { }
    public sealed class GameObject : Object { }
    public class Transform : Component { }
    public static class Time { public static float deltaTime { get { return 0f; } } }
    public static class Random { public static float value { get { return 0f; } } }
    public static class Debug { public static void Log(object message) { } }
    public static class Resources { }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class CreateAssetMenuAttribute : Attribute
    {
        public string menuName { get; set; }
        public string fileName { get; set; }
        public int order { get; set; }
    }
}

namespace Unity.Scripting.LifecycleManagement
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Event)]
    public sealed class NoAutoStaticsCleanupAttribute : Attribute { }
}
