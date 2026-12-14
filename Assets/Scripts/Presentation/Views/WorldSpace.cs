using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>Grid-to-world mapping and the shared greybox mesh and materials.</summary>
    public static partial class WorldSpace
    {
        public const float CellSize = 1f;
        public const float FloorHeight = 1.5f;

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

        /// <summary>
        /// Box marking a door: it sits on the edge of the door's cell, on the side the door opens to,
        /// and sticks out a little so the facing reads from any camera rotation.
        /// </summary>
        public static void DoorMarker(int column, int row, int floor, int stepColumn, int stepRow, float height, out Vector3 centre, out Vector3 size)
        {
            centre = CellCentre(column, row, floor) + new Vector3(stepColumn * 0.5f * CellSize, height * 0.5f, stepRow * 0.5f * CellSize);
            size = stepColumn != 0 ? new Vector3(0.24f, height, 0.6f) : new Vector3(0.6f, height, 0.24f);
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
