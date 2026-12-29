using System;
using System.Collections.Generic;
using System.IO;
using RutasArgentinas.Vehicles;
using RutasArgentinas.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RutasArgentinas.EditorTools
{
    /// <summary>
    /// Importa un mundo en tiles generado por el pipeline (data/out/&lt;mundo&gt;, ver world.py):
    ///  - una escena por tile (terreno + tramos de calzada que caen en el tile), con WorldAnchor;
    ///  - un WorldManifest con la lista de tiles;
    ///  - la escena principal con vehículos, cámara, FloatingOrigin y WorldStreamer;
    ///  - la lista de escenas del build (necesaria para cargar escenas en runtime).
    /// </summary>
    public static class WorldImporter
    {
        [Serializable]
        private class WorldInfo
        {
            public string name;
            public string description;
            public float tileSize;
            public int tileResolution;
            public float minHeight;
            public float maxHeight;
            public int spawnIndex;
            public TileInfo[] tiles;
        }

        [Serializable]
        private class TileInfo
        {
            public int ix;
            public int iz;
            public string name;
            public string file;
        }

        [Serializable]
        private class RoadInfo
        {
            public float width;
            public double[] x;
            public float[] y;
            public double[] z;
        }

        [MenuItem("Rutas Argentinas/Geo/Importar mundo E04 (RN 226 en tiles)")]
        public static void ImportE04() => Import("e04", "Mundo_RN226");

        private static void Import(string world, string mainSceneName)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Salí de Play", "El mundo se importa fuera de Play mode.", "Entendido");
                return;
            }

            string dataDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data", "out", world));
            string worldJson = Path.Combine(dataDir, "world.json");
            string roadJson = Path.Combine(dataDir, "road.json");
            if (!File.Exists(worldJson) || !File.Exists(roadJson))
            {
                EditorUtility.DisplayDialog("Faltan datos",
                    $"No encontré los archivos del mundo en:\n{dataDir}\n\nCorré primero en la terminal:\nmake {world}", "Entendido");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            WorldInfo info = JsonUtility.FromJson<WorldInfo>(File.ReadAllText(worldJson));
            RoadInfo road = JsonUtility.FromJson<RoadInfo>(File.ReadAllText(roadJson));

            string assetsFolder = $"Assets/Data/Geo/{world}";
            string scenesFolder = $"Assets/Scenes/Mundo/{world}";
            VehicleSandboxBuilder.EnsureFolder(assetsFolder);
            VehicleSandboxBuilder.EnsureFolder(scenesFolder);

            var manifestTiles = new List<WorldManifest.Tile>();
            var buildScenes = new List<EditorBuildSettingsScene>();
            string mainScenePath = $"Assets/Scenes/{mainSceneName}.unity";

            try
            {
                for (int i = 0; i < info.tiles.Length; i++)
                {
                    TileInfo tile = info.tiles[i];
                    EditorUtility.DisplayProgressBar("Importando mundo", $"Tile {tile.name} ({i + 1}/{info.tiles.Length})",
                        (float)i / info.tiles.Length);
                    string scenePath = CreateTileScene(tile, info, road, dataDir, assetsFolder, scenesFolder);
                    manifestTiles.Add(new WorldManifest.Tile { ix = tile.ix, iz = tile.iz, scenePath = scenePath });
                    buildScenes.Add(new EditorBuildSettingsScene(scenePath, true));
                }

                EditorUtility.DisplayProgressBar("Importando mundo", "Manifiesto y escena principal", 0.95f);
                WorldManifest manifest = ScriptableObject.CreateInstance<WorldManifest>();
                manifest.tileSize = info.tileSize;
                manifest.tiles = manifestTiles.ToArray();
                string manifestPath = $"{assetsFolder}/WorldManifest.asset";
                AssetDatabase.DeleteAsset(manifestPath);
                AssetDatabase.CreateAsset(manifest, manifestPath);

                CreateMainScene(mainScenePath, info, road, manifestPath);

                // La escena principal primero: es la que arranca el juego. Las demás escenas que ya estaban
                // en la lista (sandbox, tramo E03) se conservan al final.
                buildScenes.Insert(0, new EditorBuildSettingsScene(mainScenePath, true));
                foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
                {
                    if (existing.path != mainScenePath && !existing.path.StartsWith(scenesFolder + "/"))
                        buildScenes.Add(existing);
                }
                EditorBuildSettings.scenes = buildScenes.ToArray();
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            EditorSceneManager.OpenScene(mainScenePath);
            Debug.Log($"[Mundo] {info.description}: {info.tiles.Length} tiles importados. Escena principal: {mainScenePath}.");
        }

        // ------------------------------------------------------------------ tiles

        private static string CreateTileScene(TileInfo tile, WorldInfo info, RoadInfo road, string dataDir,
            string assetsFolder, string scenesFolder)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            double originX = tile.ix * (double)info.tileSize;
            double originZ = tile.iz * (double)info.tileSize;

            // Raíz del tile: su posición la fija el WorldAnchor al cargar, según el origen flotante vigente.
            GameObject root = new GameObject($"Tile_{tile.name}");
            root.AddComponent<WorldAnchor>().SetWorldPosition(originX, originZ);

            // --- Terreno (la esquina del Terrain coincide con la esquina del tile)
            TerrainData data = new TerrainData { heightmapResolution = info.tileResolution };
            data.size = new Vector3(info.tileSize, Mathf.Max(info.maxHeight - info.minHeight, 1f), info.tileSize);
            data.SetHeights(0, 0, ReadHeights(Path.Combine(dataDir, tile.file), info.tileResolution));
            data.terrainLayers = new[] { TramoImporter.GetOrCreateGroundLayer() };
            string dataPath = $"{assetsFolder}/{tile.name}_TerrainData.asset";
            AssetDatabase.DeleteAsset(dataPath);
            AssetDatabase.CreateAsset(data, dataPath);

            GameObject terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.name = "Terreno";
            terrainGo.transform.SetParent(root.transform, false);
            terrainGo.isStatic = true;
            Terrain terrain = terrainGo.GetComponent<Terrain>();
            terrain.allowAutoConnect = true;   // se une sola con los tiles vecinos (mismo groupingID) para el LOD
            terrain.groupingID = 1;
            terrain.heightmapPixelError = 3f;
            terrain.basemapDistance = 2000f;

            // --- Tramos de calzada que caen dentro del tile (con 10 m de solapamiento con los vecinos)
            int segment = 0;
            foreach (Vector3[] points in RoadSegmentsInTile(road, originX, originZ, info.tileSize, 10.0))
            {
                string prefix = $"{assetsFolder}/{tile.name}_ruta{segment}";
                Mesh asphalt = TramoImporter.BuildRibbon(points, road.width, 0.05f, $"{prefix}_calzada.asset");
                GameObject asphaltGo = TramoImporter.CreateMeshObject(root.transform, $"Calzada_{segment}", asphalt,
                    VehicleSandboxBuilder.GetOrCreateMaterial("Asfalto", new Color(0.18f, 0.18f, 0.19f)));
                asphaltGo.AddComponent<MeshCollider>().sharedMesh = asphalt;

                Mesh line = TramoImporter.BuildRibbon(points, 0.15f, 0.07f, $"{prefix}_linea.asset");
                TramoImporter.CreateMeshObject(root.transform, $"Linea_Central_{segment}", line,
                    VehicleSandboxBuilder.GetOrCreateMaterial("Pintura_Amarilla", new Color(0.95f, 0.75f, 0.1f)));
                segment++;
            }

            string scenePath = $"{scenesFolder}/{tile.name}.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }

        private static float[,] ReadHeights(string path, int n)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length != n * n * 2)
                throw new InvalidDataException($"{Path.GetFileName(path)} mide {bytes.Length} bytes; se esperaban {n * n * 2}");

            float[,] heights = new float[n, n];
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    int i = (z * n + x) * 2;
                    heights[z, x] = (bytes[i] | (bytes[i + 1] << 8)) / 65535f;
                }
            }
            return heights;
        }

        /// <summary>
        /// Corridas continuas de puntos de la traza que caen en el tile (ampliado por `margin`), convertidas a
        /// coordenadas locales del tile. Una ruta puede entrar y salir varias veces de un mismo tile.
        /// </summary>
        private static IEnumerable<Vector3[]> RoadSegmentsInTile(RoadInfo road, double originX, double originZ, float size, double margin)
        {
            var current = new List<Vector3>();
            for (int i = 0; i < road.x.Length; i++)
            {
                double lx = road.x[i] - originX;
                double lz = road.z[i] - originZ;
                bool inside = lx >= -margin && lx <= size + margin && lz >= -margin && lz <= size + margin;
                if (inside)
                {
                    current.Add(new Vector3((float)lx, road.y[i], (float)lz));
                }
                else if (current.Count > 0)
                {
                    if (current.Count >= 2) yield return current.ToArray();
                    current = new List<Vector3>();
                }
            }
            if (current.Count >= 2) yield return current.ToArray();
        }

        // ------------------------------------------------------------------ escena principal

        private static void CreateMainScene(string scenePath, WorldInfo info, RoadInfo road, string manifestPath)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // NewScene en modo Single descarga de memoria los assets que ninguna escena usa: una referencia
            // tomada antes queda apuntando a un objeto descargado (Unity la trata como null). Se recarga del disco.
            WorldManifest manifest = AssetDatabase.LoadAssetAtPath<WorldManifest>(manifestPath);

            // Origen flotante inicial = punto de inicio: los vehículos arrancan cerca de (0, 0, 0) en Unity.
            int spawn = Mathf.Clamp(info.spawnIndex, 0, road.x.Length - 2);
            double originX = road.x[spawn];
            double originZ = road.z[spawn];

            GameObject worldGo = new GameObject("Mundo");
            FloatingOrigin origin = worldGo.AddComponent<FloatingOrigin>();
            SerializedObject so = new SerializedObject(origin);
            so.FindProperty("_initialOriginX").doubleValue = originX;
            so.FindProperty("_initialOriginZ").doubleValue = originZ;
            so.ApplyModifiedPropertiesWithoutUndo();

            WorldStreamer streamer = worldGo.AddComponent<WorldStreamer>();
            SerializedObject streamerSo = new SerializedObject(streamer);
            streamerSo.FindProperty("_manifest").objectReferenceValue = manifest;
            streamerSo.ApplyModifiedPropertiesWithoutUndo();
            worldGo.AddComponent<WorldDebugHud>();

            // --- Vehículos sobre la calzada, en el carril derecho (en Argentina se circula por la derecha)
            VehicleSpec carSpec = VehicleSandboxBuilder.LoadOrCreateSpec("Auto_Prueba", VehicleSandboxBuilder.ConfigureCar);
            VehicleSpec truckSpec = VehicleSandboxBuilder.LoadOrCreateSpec("Camion_Prueba", VehicleSandboxBuilder.ConfigureTruck);
            VehicleSpec trailerSpec = VehicleSandboxBuilder.LoadOrCreateSpec("Semirremolque_Prueba", VehicleSandboxBuilder.ConfigureTrailer);

            (Vector3 truckPos, Quaternion truckRot) = PoseOnRoad(road, spawn, road.width / 4f, originX, originZ);
            GameObject truck = VehicleSandboxBuilder.CreateVehicle("Vehiculo_2_Camion", truckSpec, truckPos + Vector3.up * 1.5f);
            truck.transform.rotation = truckRot;
            VehicleSandboxBuilder.CreateCoupledTrailer(truck.GetComponent<VehicleController>(), trailerSpec);

            (Vector3 carPos, Quaternion carRot) = PoseOnRoad(road, spawn + 12, road.width / 4f, originX, originZ);
            GameObject car = VehicleSandboxBuilder.CreateVehicle("Vehiculo_1_Auto", carSpec, carPos + Vector3.up * 1.2f);
            car.transform.rotation = carRot;

            VehicleSandboxBuilder.SetupCamera(truck);
            Camera.main.farClipPlane = 6000f;

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static (Vector3, Quaternion) PoseOnRoad(RoadInfo road, int index, float lateralOffset, double originX, double originZ)
        {
            index = Mathf.Clamp(index, 0, road.x.Length - 2);
            Vector3 p = new Vector3((float)(road.x[index] - originX), road.y[index], (float)(road.z[index] - originZ));
            Vector3 next = new Vector3((float)(road.x[index + 1] - originX), road.y[index + 1], (float)(road.z[index + 1] - originZ));
            Vector3 forward = next - p;
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            return (p + right * lateralOffset, Quaternion.LookRotation(forward, Vector3.up));
        }
    }
}
