using System.Collections;
using System.Collections.Generic;
using RutasArgentinas.Cameras;
using RutasArgentinas.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RutasArgentinas.World
{
    /// <summary>
    /// Streaming de tiles: carga en segundo plano (escenas aditivas) los tiles cercanos al foco y
    /// descarga los lejanos. Dos radios distintos (histéresis) evitan que un tile se cargue y descargue
    /// en loop cuando el vehículo anda justo por el límite.
    /// </summary>
    public class WorldStreamer : MonoBehaviour
    {
        private enum TileState { Loading, Loaded, Unloading }

        [SerializeField] private WorldManifest _manifest;
        [Tooltip("Se cargan los tiles a menos de esta distancia del foco (m)")]
        [SerializeField] private float _loadRadius = 5000f;
        [Tooltip("Se descargan los tiles a más de esta distancia (m). Mayor que el de carga")]
        [SerializeField] private float _unloadRadius = 7000f;
        [SerializeField] private int _maxConcurrentLoads = 2;
        [SerializeField] private float _refreshInterval = 0.25f;

        private readonly Dictionary<Vector2Int, TileState> _states = new();
        private readonly Dictionary<Vector2Int, string> _scenePaths = new();
        private int _loadsInFlight;
        private float _nextRefresh;

        public int LoadedCount { get; private set; }
        public int LoadsInFlight => _loadsInFlight;
        public int TotalTiles => _scenePaths.Count;
        public bool InitialLoadDone { get; private set; }

        private void Awake()
        {
            if (_manifest == null)
            {
                Debug.LogError("[WorldStreamer] Falta el WorldManifest: no hay tiles para cargar. " +
                               "Volvé a importar el mundo (Rutas Argentinas → Geo).", this);
                enabled = false;
                return;
            }

            foreach (WorldManifest.Tile tile in _manifest.tiles)
            {
                _scenePaths[new Vector2Int(tile.ix, tile.iz)] = tile.scenePath;
            }
        }

        private IEnumerator Start()
        {
            if (!enabled) yield break;

            // Hasta que no esté cargado el terreno bajo los vehículos, se congela la física: si no, caen al vacío.
            List<Rigidbody> frozen = new();
            foreach (WheeledBody body in FindObjectsByType<WheeledBody>())
            {
                Rigidbody rb = body.GetComponent<Rigidbody>();
                if (!rb.isKinematic)
                {
                    rb.isKinematic = true;
                    frozen.Add(rb);
                }
            }

            Refresh();
            while (_loadsInFlight > 0 || !IsFocusTileLoaded())
            {
                Refresh();
                yield return null;
            }

            foreach (Rigidbody rb in frozen) rb.isKinematic = false;
            InitialLoadDone = true;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + _refreshInterval;
            Refresh();
        }

        private Transform Focus => VehicleSwitcher.Active != null ? VehicleSwitcher.Active.transform :
            (Camera.main != null ? Camera.main.transform : transform);

        private bool IsFocusTileLoaded()
        {
            FloatingOrigin.UnityToWorld(Focus.position, out double wx, out double wz);
            Vector2Int key = new((int)System.Math.Floor(wx / _manifest.tileSize), (int)System.Math.Floor(wz / _manifest.tileSize));
            return !_scenePaths.ContainsKey(key) || (_states.TryGetValue(key, out TileState s) && s == TileState.Loaded);
        }

        private void Refresh()
        {
            FloatingOrigin.UnityToWorld(Focus.position, out double fx, out double fz);
            float size = _manifest.tileSize;

            // Tiles a cargar, del más cercano al más lejano.
            List<(Vector2Int key, double dist)> wanted = new();
            foreach (KeyValuePair<Vector2Int, string> pair in _scenePaths)
            {
                double dist = DistanceToTile(fx, fz, pair.Key, size);
                bool known = _states.TryGetValue(pair.Key, out TileState state);

                if (dist <= _loadRadius && !known)
                {
                    wanted.Add((pair.Key, dist));
                }
                else if (dist > _unloadRadius && known && state == TileState.Loaded)
                {
                    Unload(pair.Key);
                }
            }

            wanted.Sort((a, b) => a.dist.CompareTo(b.dist));
            foreach ((Vector2Int key, double _) in wanted)
            {
                if (_loadsInFlight >= _maxConcurrentLoads) break;
                Load(key);
            }
        }

        private static double DistanceToTile(double x, double z, Vector2Int tile, float size)
        {
            double minX = tile.x * (double)size, minZ = tile.y * (double)size;
            double dx = System.Math.Max(System.Math.Max(minX - x, 0), x - (minX + size));
            double dz = System.Math.Max(System.Math.Max(minZ - z, 0), z - (minZ + size));
            return System.Math.Sqrt(dx * dx + dz * dz);
        }

        private void Load(Vector2Int key)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(_scenePaths[key], LoadSceneMode.Additive);
            if (op == null)
            {
                Debug.LogError($"[WorldStreamer] No se pudo cargar {_scenePaths[key]}: ¿está en la lista de escenas del build?");
                _scenePaths.Remove(key);
                return;
            }

            _states[key] = TileState.Loading;
            _loadsInFlight++;
            op.completed += _ =>
            {
                _loadsInFlight--;
                _states[key] = TileState.Loaded;
                LoadedCount++;
            };
        }

        private void Unload(Vector2Int key)
        {
            AsyncOperation op = SceneManager.UnloadSceneAsync(_scenePaths[key]);
            if (op == null) return;

            _states[key] = TileState.Unloading;
            LoadedCount--;
            op.completed += _ => _states.Remove(key);
        }
    }
}
