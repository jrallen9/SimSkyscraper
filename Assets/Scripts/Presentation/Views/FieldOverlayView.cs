using Game.Simulation.Core;
using Game.Simulation.Fields;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Map mode (CLAUDE.md "map modes first"): tints the tower from one simulation field layer. One
    /// texel per cell column and floor, drawn as a single quad in front of the rooms. Nuisance
    /// layers run green (0) to red (1) over every built cell; desirability and satisfaction run red (low) to green
    /// (high) where a room stands and shows nothing elsewhere. Reads the layer and never writes it.
    /// The texture is refilled in place on a slow timer, or at once when the layout changes, so it
    /// allocates nothing after the first build. Pure picture: deleting it loses nothing.
    /// </summary>
    public sealed class FieldOverlayView : MonoBehaviour
    {
        /// <summary>Real seconds between refills while the overlay is on. Desirability moves by the hour, so this is plenty.</summary>
        public float RefreshSeconds = 0.5f;

        private const byte NuisanceAlphaFloor = 70;
        private const byte NuisanceAlphaSpan = 90;
        private const byte DesirabilityAlpha = 165;

        private TowerSim _sim;
        private bool _on;
        private FieldLayerId _layer = FieldLayerId.Noise;
        private bool _dirty;
        private float _nextRefresh;
        private Texture2D _texture;
        private Color32[] _pixels;
        private bool[] _built;
        private int _columns, _floors, _firstFloor;
        private MeshRenderer _renderer;
        private MeshFilter _filter;
        private Material _material;
        private Mesh _quad;

        public bool On { get { return _on; } }
        public FieldLayerId Layer { get { return _layer; } }

        /// <summary>Texels coloured on the last refill. Used by the tests.</summary>
        public int LastTintedCells { get; private set; }

        /// <summary>Shows one layer, or hides the overlay.</summary>
        public void Show(bool on, FieldLayerId layer)
        {
            _on = on;
            _layer = layer;
            _dirty = true;
            if (_renderer != null) _renderer.enabled = on && _sim != null;
            if (on) Refresh();
        }

        public void Bind(TowerSim sim)
        {
            Unsubscribe();
            _sim = sim;
            _dirty = true;
            if (sim != null)
            {
                sim.Events.Subscribe<RoomPlaced>(OnLayoutChanged);
                sim.Events.Subscribe<RoomRemoved>(OnLayoutChanged);
                sim.Events.Subscribe<FloorChanged>(OnLayoutChanged);
                sim.Events.Subscribe<RoomTierChanged>(OnLayoutChanged);
                sim.Events.Subscribe<HourChanged>(OnHour);
            }
            if (_renderer != null) _renderer.enabled = _on && sim != null;
            if (_on) Refresh();
        }

        private void Unsubscribe()
        {
            if (_sim == null) return;
            _sim.Events.Unsubscribe<RoomPlaced>(OnLayoutChanged);
            _sim.Events.Unsubscribe<RoomRemoved>(OnLayoutChanged);
            _sim.Events.Unsubscribe<FloorChanged>(OnLayoutChanged);
            _sim.Events.Unsubscribe<RoomTierChanged>(OnLayoutChanged);
            _sim.Events.Unsubscribe<HourChanged>(OnHour);
        }

        private void OnLayoutChanged(RoomPlaced e) { _dirty = true; }
        private void OnLayoutChanged(RoomRemoved e) { _dirty = true; }
        private void OnLayoutChanged(FloorChanged e) { _dirty = true; }
        private void OnLayoutChanged(RoomTierChanged e) { _dirty = true; }
        private void OnHour(HourChanged e) { _dirty = true; }

        private void OnDestroy()
        {
            Unsubscribe();
            WorldSpace.Kill(_texture);
            WorldSpace.Kill(_material);
            WorldSpace.Kill(_quad);
        }

        private void Update()
        {
            if (!_on || _sim == null) return;
            float now = Time.unscaledTime;
            // A layout change can come many times in a second (a dragged floor): refill at most ten times a second for those,
            // and otherwise only on the slow timer.
            if (_dirty ? now >= _lastRefresh + MinGapSeconds : now >= _nextRefresh) Refresh();
        }

        private const float MinGapSeconds = 0.1f;
        private float _lastRefresh = -10f;

        /// <summary>Refills the texture from the layer now.</summary>
        public void Refresh()
        {
            _lastRefresh = Time.unscaledTime;
            _nextRefresh = _lastRefresh + RefreshSeconds;
            _dirty = false;
            if (_sim == null) return;
            FieldLayer layer = _sim.GetLayer(_layer);
            EnsureTexture(layer);

            // Which cells stand on built floor. Nuisance is valid everywhere, but only the tower is worth tinting.
            System.Array.Clear(_built, 0, _built.Length);
            var grid = _sim.Grid;
            System.Collections.Generic.List<int> cells = _sim.State.FloorCells;
            for (int i = 0; i < cells.Count; i++)
            {
                int column, row, floor;
                grid.Decompose(cells[i], out column, out row, out floor);
                if (column < 0 || column >= _columns || floor < _firstFloor || floor >= _firstFloor + _floors) continue;
                _built[(floor - _firstFloor) * _columns + column] = true;
            }

            bool desirability = _layer == FieldLayerId.Desirability || _layer == FieldLayerId.Satisfaction || _layer == FieldLayerId.Power || _layer == FieldLayerId.Water || _layer == FieldLayerId.Stock; // all: red low to green high, valid cells only
            int tinted = 0;
            for (int i = 0; i < _pixels.Length; i++)
            {
                bool show = desirability ? layer.Valid[i] : _built[i] || layer.Values[i] > 0.0005f;
                if (!show) { _pixels[i] = default(Color32); continue; }
                _pixels[i] = desirability ? DesirabilityColour(layer.Values[i]) : NuisanceColour(layer.Values[i]);
                tinted++;
            }
            LastTintedCells = tinted;
            _texture.SetPixelData(_pixels, 0);
            _texture.Apply(false);
        }

        private void EnsureTexture(FieldLayer layer)
        {
            if (_texture != null && layer.Columns == _columns && layer.FloorCount == _floors && layer.FirstFloor == _firstFloor) return;
            _columns = layer.Columns; _floors = layer.FloorCount; _firstFloor = layer.FirstFloor;
            WorldSpace.Kill(_texture);
            _texture = new Texture2D(_columns, _floors, TextureFormat.RGBA32, false)
            {
                name = "Field overlay",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            _pixels = new Color32[_columns * _floors];
            _built = new bool[_columns * _floors];

            if (_quad == null)
            {
                _quad = new Mesh { name = "Field overlay quad" };
                _quad.SetVertices(new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 0) });
                _quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                _quad.SetIndices(new[] { 0, 2, 1, 0, 3, 2 }, MeshTopology.Triangles, 0);
                _quad.bounds = new Bounds(new Vector3(0.5f, 0.5f, 0f), new Vector3(1f, 1f, 0.1f));
            }
            if (_material == null)
            {
                // An alpha-blended unlit shader that every render pipeline draws, as the placement grid uses.
                _material = new Material(Shader.Find("Sprites/Default")) { name = "Field overlay" };
                _filter = gameObject.AddComponent<MeshFilter>();
                _filter.sharedMesh = _quad;
                _renderer = gameObject.AddComponent<MeshRenderer>();
                _renderer.sharedMaterial = _material;
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
            }
            _material.mainTexture = _texture;
            // The quad covers the whole plot, one texel per cell: a floor's band runs from its floor level up one floor height.
            transform.localPosition = new Vector3(0f, WorldSpace.FloorY(_firstFloor), WorldSpace.OverlayZ - 0.1f);
            transform.localScale = new Vector3(_columns * WorldSpace.CellSize, _floors * WorldSpace.FloorHeight, 1f);
            _renderer.enabled = _on && _sim != null;
        }

        // ---- Colours, shared with the HUD legend ----

        /// <summary>Green at 0 through yellow to red at 1.</summary>
        public static Color32 Ramp(float t)
        {
            t = Mathf.Clamp01(t);
            // Two straight steps, green to yellow to red, so the middle stays readable.
            float r = Mathf.Clamp01(t * 2f);
            float g = Mathf.Clamp01(2f - t * 2f);
            return new Color32((byte)(40 + 200 * r), (byte)(60 + 170 * g), 50, 255);
        }

        /// <summary>Nuisance value to colour: green is calm, red is bad. A little more opaque the worse it is.</summary>
        public static Color32 NuisanceColour(float value)
        {
            Color32 c = Ramp(value);
            c.a = (byte)(NuisanceAlphaFloor + NuisanceAlphaSpan * Mathf.Clamp01(value));
            return c;
        }

        /// <summary>Desirability to colour: red is low, green is high.</summary>
        public static Color32 DesirabilityColour(float value)
        {
            Color32 c = Ramp(1f - value);
            c.a = DesirabilityAlpha;
            return c;
        }
    }
}
