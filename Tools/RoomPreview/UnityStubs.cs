// Stand-ins for the UnityEngine types the room drawings name: enough to compile them and keep the shapes they build. Not part of the game.
using System;
using System.Collections.Generic;
namespace Unity.Scripting.LifecycleManagement { public sealed class AutoStaticsCleanupAttribute : Attribute { } }
namespace UnityEngine.Rendering { public enum ShadowCastingMode { Off } public enum IndexFormat { UInt16, UInt32 } }
namespace UnityEngine
{
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float f) => new Vector2(a.x * f, a.y * f);
        public static Vector2 zero => new Vector2(); public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0); }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; this.z = 0; }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float f) => new Vector3(a.x * f, a.y * f, a.z * f);
        public static Vector3 zero => new Vector3(); public static Vector3 one => new Vector3(1,1,1); }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color32 Lerp(Color32 x, Color32 y, float t) { t = Mathf.Clamp01(t); return new Color32((byte)(x.r + (y.r - x.r) * t), (byte)(x.g + (y.g - x.g) * t), (byte)(x.b + (y.b - x.b) * t), (byte)(x.a + (y.a - x.a) * t)); } }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1, 1);
        public Color linear => this;
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
        public static implicit operator Color32(Color c) => new Color32((byte)Math.Round(Mathf.Clamp01(c.r) * 255), (byte)Math.Round(Mathf.Clamp01(c.g) * 255), (byte)Math.Round(Mathf.Clamp01(c.b) * 255), (byte)Math.Round(Mathf.Clamp01(c.a) * 255));
        public static Color operator *(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);
        public static Color operator *(Color a, float b) => new Color(a.r * b, a.g * b, a.b * b, a.a * b);
        public static Color Lerp(Color x, Color y, float t) { t = Mathf.Clamp01(t); return new Color(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t); } }
    public static class Mathf
    {
        public const float PI = 3.14159265f, Rad2Deg = 57.29578f; public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Min(float a, float b) => Math.Min(a, b); public static float Max(float a, float b) => Math.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b); public static int Max(int a, int b) => Math.Max(a, b);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Sin(float v) => (float)Math.Sin(v); public static float Cos(float v) => (float)Math.Cos(v);
        public static float Abs(float v) => Math.Abs(v); public static int Abs(int v) => Math.Abs(v);
        public static float Sqrt(float v) => (float)Math.Sqrt(v); public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Repeat(float t, float l) => t - (float)Math.Floor(t / l) * l;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float Floor(float v) => (float)Math.Floor(v);
        public static int FloorToInt(float v) => (int)Math.Floor(v); public static int CeilToInt(float v) => (int)Math.Ceiling(v); public static int RoundToInt(float v) => (int)Math.Round(v);
        public static float Sign(float v) => v < 0 ? -1f : 1f;
    }
    public class Object { public string name; public static void Destroy(Object o) { } }
    public class Shader : Object { }
    public class Material : Object { public Material(Shader s) { } }
    public static class Resources { public static T Load<T>(string n) where T : class => null; }
    public enum ColorSpace { Gamma, Linear }
    public static class QualitySettings { public static ColorSpace activeColorSpace => ColorSpace.Gamma; }
    public class Mesh : Object
    {
        public List<Vector3> V = new List<Vector3>(); public List<Color> C = new List<Color>(); public List<int> T = new List<int>();
        public UnityEngine.Rendering.IndexFormat indexFormat;
        public void Clear() { V.Clear(); C.Clear(); T.Clear(); }
        public void SetVertices(List<Vector3> v) { V = new List<Vector3>(v); } public void SetColors(List<Color> c) { C = new List<Color>(c); }
        public void SetTriangles(List<int> t, int sub) { T = new List<int>(t); } public void RecalculateBounds() { }
    }
    public class Component : Object { public Transform transform; public GameObject gameObject; }
    public class Transform : Component { public Vector3 position, localPosition, localScale; public void SetParent(Transform p, bool w) { } }
    public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Renderer : Component { public Material sharedMaterial; public UnityEngine.Rendering.ShadowCastingMode shadowCastingMode; }
    public class MeshRenderer : Renderer { }
    public class GameObject : Object { public new Transform transform = new Transform(); public GameObject(string n) { } public T AddComponent<T>() where T : new() => new T(); public T GetComponent<T>() where T : new() => new T(); }
}
namespace Game.Presentation.Views
{
    public static class WorldSpace { public const float CellSize = 1f, FloorHeight = 1.5f, SlabThickness = 0.12f; public static float FloorY(int f) => f * FloorHeight; public static float FloorY(float f) => f * FloorHeight; }
}
