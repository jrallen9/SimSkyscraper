using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Faint cell grid shown while placing: a patch on the working floor reaching a few cells past
    /// the footprint, and a wider patch on top of the floor below, so the player can see how the
    /// footprint lines up with what is underneath. Pure picture; holds no simulation state.
    /// </summary>
    public sealed class GridOverlay : MonoBehaviour
    {
        /// <summary>Cells the working-floor grid reaches beyond the footprint on every side.</summary>
        public int SameFloorMargin = 2;
        /// <summary>Cells the grid on the floor below reaches beyond the footprint on every side.</summary>
        public int LowerFloorMargin = 6;
        public Color SameFloorColour = new Color(1f, 1f, 1f, 0.55f);
        public Color LowerFloorColour = new Color(0.45f, 0.75f, 1f, 0.4f);
        /// <summary>Height above the floor below at which its grid is drawn: just over the room tops.</summary>
        public float LowerFloorLift = WorldSpace.FloorHeight * 0.7f + 0.03f;

        private MeshFilter _same, _lower;
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<int> _indices = new List<int>();
        private int _column = int.MinValue, _row, _floor, _width, _depth;
        private bool _lowerShown;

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
        public void Show(int column, int row, int floor, int width, int depth, int columns, int rows, bool hasFloorBelow)
        {
            if (_same == null)
            {
                _same = Layer("Grid, this floor", SameFloorColour);
                _lower = Layer("Grid, floor below", LowerFloorColour);
            }
            _same.gameObject.SetActive(true);
            _lower.gameObject.SetActive(hasFloorBelow);
            if (column == _column && row == _row && floor == _floor && width == _width && depth == _depth && hasFloorBelow == _lowerShown) return;
            _column = column; _row = row; _floor = floor; _width = width; _depth = depth; _lowerShown = hasFloorBelow;

            Build(_same.sharedMesh, column, row, width, depth, SameFloorMargin, columns, rows, WorldSpace.FloorY(floor) + 0.03f);
            if (hasFloorBelow)
                Build(_lower.sharedMesh, column, row, width, depth, LowerFloorMargin, columns, rows, WorldSpace.FloorY(floor - 1) + LowerFloorLift);
        }

        public void Hide()
        {
            if (_same != null) _same.gameObject.SetActive(false);
            if (_lower != null) _lower.gameObject.SetActive(false);
        }

        private void Build(Mesh mesh, int column, int row, int width, int depth, int margin, int columns, int rows, float y)
        {
            int c0 = Mathf.Clamp(column - margin, 0, columns), c1 = Mathf.Clamp(column + width + margin, 0, columns);
            int r0 = Mathf.Clamp(row - margin, 0, rows), r1 = Mathf.Clamp(row + depth + margin, 0, rows);
            _vertices.Clear();
            _indices.Clear();
            if (c1 > c0 && r1 > r0)
            {
                for (int c = c0; c <= c1; c++) Line(c * WorldSpace.CellSize, y, r0 * WorldSpace.CellSize, c * WorldSpace.CellSize, y, r1 * WorldSpace.CellSize);
                for (int r = r0; r <= r1; r++) Line(c0 * WorldSpace.CellSize, y, r * WorldSpace.CellSize, c1 * WorldSpace.CellSize, y, r * WorldSpace.CellSize);
            }
            mesh.Clear();
            mesh.SetVertices(_vertices);
            mesh.SetIndices(_indices, MeshTopology.Lines, 0);
            mesh.RecalculateBounds();
        }

        private void Line(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            _indices.Add(_vertices.Count);
            _vertices.Add(new Vector3(x0, y0, z0));
            _indices.Add(_vertices.Count);
            _vertices.Add(new Vector3(x1, y1, z1));
        }
    }
}
