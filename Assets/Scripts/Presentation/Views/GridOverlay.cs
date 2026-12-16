using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Faint cell grid shown while placing: column and floor lines around the footprint, reaching a
    /// few cells to either side and one floor up and down, so the player can see how the footprint
    /// lines up with what is around it. Pure picture; holds no simulation state.
    /// </summary>
    public sealed class GridOverlay : MonoBehaviour
    {
        /// <summary>Columns the grid reaches beyond the footprint on either side.</summary>
        public int ColumnMargin = 4;
        /// <summary>Floors the grid reaches above and below the footprint.</summary>
        public int FloorMargin = 1;
        public Color LineColour = new Color(1f, 1f, 1f, 0.45f);

        private MeshFilter _lines;
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<int> _indices = new List<int>();
        private int _column = int.MinValue, _floor, _width, _floors;

        private MeshFilter Layer(string layerName, Color colour)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(transform, false);
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = new Mesh { name = layerName };
            filter.sharedMesh.MarkDynamic();
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            // An alpha-blended unlit shader that every render pipeline draws.
            var material = new Material(Shader.Find("Sprites/Default")) { name = layerName, color = colour };
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return filter;
        }

        /// <summary>Shows the grid around a footprint. Cheap to call every frame: rebuilds only when the footprint changes.</summary>
        public void Show(int column, int floor, int width, int floors, int columns, int minFloor, int maxFloor)
        {
            if (_lines == null) _lines = Layer("Placement grid lines", LineColour);
            _lines.gameObject.SetActive(true);
            if (column == _column && floor == _floor && width == _width && floors == _floors) return;
            _column = column; _floor = floor; _width = width; _floors = floors;

            int c0 = Mathf.Clamp(column - ColumnMargin, 0, columns), c1 = Mathf.Clamp(column + width + ColumnMargin, 0, columns);
            int f0 = Mathf.Clamp(floor - FloorMargin, minFloor, maxFloor + 1), f1 = Mathf.Clamp(floor + floors + FloorMargin, minFloor, maxFloor + 1);
            _vertices.Clear();
            _indices.Clear();
            if (c1 > c0 && f1 > f0)
            {
                float z = WorldSpace.OverlayZ - 0.6f;
                for (int c = c0; c <= c1; c++) Line(c * WorldSpace.CellSize, WorldSpace.FloorY(f0), c * WorldSpace.CellSize, WorldSpace.FloorY(f1), z);
                for (int f = f0; f <= f1; f++) Line(c0 * WorldSpace.CellSize, WorldSpace.FloorY(f), c1 * WorldSpace.CellSize, WorldSpace.FloorY(f), z);
            }
            Mesh mesh = _lines.sharedMesh;
            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetIndices(_indices, MeshTopology.Lines, 0);
            mesh.RecalculateBounds();
        }

        public void Hide()
        {
            if (_lines != null) _lines.gameObject.SetActive(false);
        }

        private void Line(float x0, float y0, float x1, float y1, float z)
        {
            _indices.Add(_vertices.Count);
            _vertices.Add(new Vector3(x0, y0, z));
            _indices.Add(_vertices.Count);
            _vertices.Add(new Vector3(x1, y1, z));
        }
    }
}
