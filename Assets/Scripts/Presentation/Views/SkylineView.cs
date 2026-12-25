using System.Collections.Generic;
using Game.Presentation.Controllers;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>
    /// The city and sky behind the tower. What it shows follows the research the tower holds
    /// (<see cref="SkylineProgress"/>) and the hour on the game clock, and it is redrawn only when one of
    /// those changes. The layers follow the camera sideways by different amounts, so the far city drifts
    /// more slowly than the near one. Flying craft, trains and the shuttle are moved, not redrawn, on real
    /// time, and stand still while the game is paused. Holds no simulation state.
    /// </summary>
    public sealed class SkylineView : MonoBehaviour
    {
        public SimulationRunner Runner;
        public Camera Camera;
        /// <summary>Shows this era whatever the tower has researched, with every feature on. Below 0 follows the tower. For the debug console.</summary>
        public int ForceEra = -1;

        /// <summary>What is on screen now.</summary>
        public SkylineLook Look { get { return _look; } }

        private struct Moving
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public SkylineMover How;
        }

        private readonly CelRooms.SkylinePainter _painter = new CelRooms.SkylinePainter();
        private readonly Transform[] _layers = new Transform[CelRooms.SkylinePainter.LayerCount];
        private readonly Mesh[] _meshes = new Mesh[CelRooms.SkylinePainter.LayerCount];
        private readonly List<Moving> _moving = new List<Moving>();
        private SkylineLook _look;
        private bool _drawn;
        private float _time;

        private void Awake()
        {
            for (int i = 0; i < _layers.Length; i++)
            {
                _meshes[i] = new Mesh { name = "Skyline layer " + i, indexFormat = IndexFormat.UInt32 };
                _layers[i] = NewPiece("Layer " + i, transform, _meshes[i]).transform;
            }
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in _meshes) if (mesh != null) Destroy(mesh);
            foreach (Moving m in _moving) if (m.Mesh != null) Destroy(m.Mesh);
        }

        private static MeshRenderer NewPiece(string name, Transform parent, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CelRooms.Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>What the skyline should show for a tower at this moment.</summary>
        public static SkylineLook LookFor(TowerSim sim, int forceEra)
        {
            SkylineLevel level = SkylineProgress.Of(sim.Blueprints, sim.State.Unlocked);
            if (forceEra >= 0) level = new SkylineLevel { Era = Mathf.Min(forceEra, SkylineProgress.MaxEra), Maglev = forceEra >= 2, Shuttles = forceEra >= 4 };
            var look = new SkylineLook { Era = level.Era, Maglev = level.Maglev, Shuttles = level.Shuttles };
            SkylineLook.LightAt(GameClock.TickOfDay(sim.State.Clock.Tick), out look.Day, out look.Dusk);
            return look;
        }

        private void LateUpdate()
        {
            TowerSim sim = Runner != null ? Runner.Sim : null;
            if (sim == null || Camera == null) return;
            SkylineLook look = LookFor(sim, ForceEra);
            if (!_drawn || !look.Same(_look)) Redraw(look);
            if (Runner.Speed > 0) _time += Time.unscaledDeltaTime;

            float x = Camera.transform.position.x;
            for (int i = 0; i < _layers.Length; i++)
                _layers[i].position = new Vector3(x * CelRooms.SkylinePainter.Parallax[i], 0f, CelRooms.SkylinePainter.LayerZ[i]);
            for (int i = 0; i < _moving.Count; i++) Move(_moving[i]);
        }

        private void Redraw(SkylineLook look)
        {
            _look = look;
            _drawn = true;
            int movers = _painter.Begin(look);
            for (int i = 0; i < _meshes.Length; i++) _painter.FillLayer(_meshes[i], i);
            while (_moving.Count > movers)
            {
                Moving last = _moving[_moving.Count - 1];
                _moving.RemoveAt(_moving.Count - 1);
                WorldSpace.Kill(last.Mesh);
                WorldSpace.Kill(last.Transform.gameObject);
            }
            for (int i = 0; i < movers; i++)
            {
                Moving m;
                if (i < _moving.Count) m = _moving[i];
                else
                {
                    m = new Moving { Mesh = new Mesh { name = "Skyline mover " + i, indexFormat = IndexFormat.UInt32 } };
                    m.Renderer = NewPiece("Mover " + i, transform, m.Mesh);
                    m.Transform = m.Renderer.transform;
                    _moving.Add(m);
                }
                m.How = _painter.FillMover(m.Mesh, i);
                m.Transform.SetParent(_layers[m.How.Layer], false);
                m.Transform.localRotation = Quaternion.identity;
                m.Renderer.enabled = true;
                _moving[i] = m;
            }
            Camera.backgroundColor = (Color)_painter.Zenith;
        }

        private void Move(Moving m)
        {
            float into = m.How.Loop > 0f ? _time % m.How.Loop : 0f;
            switch (m.How.Motion)
            {
                case SkylineMotion.Slide:
                    m.Transform.localPosition = new Vector3(m.How.Velocity.x * into, m.How.Velocity.y * into, CelRooms.SkylinePainter.MoverZ);
                    break;
                case SkylineMotion.Blink:
                    m.Transform.localPosition = new Vector3(0f, 0f, CelRooms.SkylinePainter.MoverZ);
                    m.Renderer.enabled = into < m.How.Loop * 0.55f;
                    break;
                default:
                    Vector2 at; float degrees;
                    bool flying = CelRooms.SkylinePainter.ShuttleAt(into, out at, out degrees);
                    m.Renderer.enabled = flying;
                    if (!flying) break;
                    m.Transform.localPosition = new Vector3(at.x, at.y, CelRooms.SkylinePainter.MoverZ);
                    m.Transform.localRotation = Quaternion.Euler(0f, 0f, degrees);
                    break;
            }
        }
    }
}
