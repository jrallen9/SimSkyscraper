using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Grid-to-world mapping and the shared greybox mesh and materials. The tower is seen from the
    /// side (ADR003): a column is a step along world x, a floor is a step up world y, and world z
    /// only orders what is drawn in front of what. The camera looks along +z, so a smaller z is nearer.
    /// </summary>
    public static partial class WorldSpace
    {
        public const float CellSize = 1f;
        public const float FloorHeight = 1.5f;

        // Depth layers, nearest first. Each is the z of the centre of what is drawn there.
        public const float OverlayZ = -0.2f;
        public const float QueueZ = 0.05f;
        public const float PeopleZ = 0.14f;
        public const float CarZ = 0.3f;
        public const float DoorZ = 0.42f;
        /// <summary>Stairs and elevator shafts stand in front of the rooms and their doors, behind the cars and the people.</summary>
        public const float ShaftZ = 0.36f;
        public const float RoomZ = 0.72f;
        public const float RoomDepth = 0.5f;
        public const float BackdropZ = 1f;
        /// <summary>Thickness of a floor's slab, which hangs below floor level.</summary>
        public const float SlabThickness = 0.12f;

        public static float FloorY(int floor) { return floor * FloorHeight; }
        public static float FloorY(float floor) { return floor * FloorHeight; }

        /// <summary>World position of the centre of a cell, at floor level.</summary>
        public static Vector3 CellCentre(float column, float row, float floor)
        {
            return new Vector3((column + 0.5f) * CellSize, floor * FloorHeight, (row + 0.5f) * CellSize);
        }

        /// <summary>Centre of a box of cells standing on a floor, with the given height.</summary>
        public static Vector3 BoxCentre(int column, int row, float floor, int width, int depth, float height)
        {
            return new Vector3((column + width * 0.5f) * CellSize, floor * FloorHeight + height * 0.5f, (row + depth * 0.5f) * CellSize);
        }

        [AutoStaticsCleanup]
        private static Mesh _cube;
        [AutoStaticsCleanup]
        private static Shader _shader;
        [AutoStaticsCleanup]
        private static readonly Dictionary<Color32, Material> Materials = new Dictionary<Color32, Material>();

        public static Mesh Cube
        {
            get
            {
                if (_cube == null) _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                return _cube;
            }
        }

        public static Material MaterialFor(Color32 colour)
        {
            Material material;
            if (Materials.TryGetValue(colour, out material) && material != null) return material;
            if (_shader == null)
            {
                _shader = GraphicsSettings.currentRenderPipeline != null ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
                if (_shader == null) _shader = Shader.Find("Sprites/Default");
            }
            material = new Material(_shader) { color = colour, name = "Greybox " + colour };
            Materials[colour] = material;
            return material;
        }

        public static GameObject NewBox(string name, Transform parent, Vector3 centre, Vector3 size, Color32 colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Cube;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFor(colour);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A box of cells standing on a floor, placed at one of the depth layers.</summary>
        public static Vector3 LayerCentre(float column, float floor, float width, float height, float z)
        {
            return new Vector3((column + width * 0.5f) * CellSize, floor * FloorHeight + height * 0.5f, z);
        }

        /// <summary>Box marking a door on the front of a room, in the door's column.</summary>
        public static void DoorMarker(int column, int floor, float z, out Vector3 centre, out Vector3 size)
        {
            const float height = 0.95f;
            centre = LayerCentre(column, floor, 1f, height, z);
            size = new Vector3(0.45f, height, 0.06f);
        }

        public static void SetColour(GameObject go, Color32 colour)
        {
            go.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(colour);
        }

        public static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
