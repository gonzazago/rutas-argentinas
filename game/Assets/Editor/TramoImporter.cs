using System;
using System.IO;
using RutasArgentinas.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RutasArgentinas.EditorTools
{
    /// <summary>
    /// Importa un tramo generado por el pipeline geográfico (data/out/&lt;tramo&gt;) y arma una escena
    /// jugable: terreno real, calzada siguiendo la traza de OSM y el camión con semi al inicio.
    ///
    /// Contrato con el pipeline (ver pipeline/src/rutas_pipeline/tramo.py):
    ///   terrain.json  resolución, tamaño y rango de alturas
    ///   heightmap.r16 alturas uint16 little-endian, fila 0 al sur
    ///   road.json     puntos de la traza en coordenadas locales (x este, y altura, z norte)
    /// </summary>
    public static class TramoImporter
    {
        [Serializable]
        private class TerrainInfo
        {
            public string name;
            public string description;
            public int resolution;
            public float sizeMeters;
            public float minHeight;
            public float maxHeight;
            public string heightmapFile;
        }

        [Serializable]
        private class RoadInfo
        {
            public float width;
            public Vector3[] points;
        }

        private const string GeoAssetsFolder = "Assets/Data/Geo";

        [MenuItem("Rutas Argentinas/Geo/Importar tramo E03 (RN 226 Balcarce)")]
        public static void ImportE03() => Import("e03", "Tramo_RN226");

        private static void Import(string tramo, string sceneName)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Salí de Play", "El tramo se importa fuera de Play mode.", "Entendido");
                return;
            }

            // game/Assets → ../../data/out/<tramo>
            string dataDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data", "out", tramo));
            string terrainJson = Path.Combine(dataDir, "terrain.json");
            string roadJson = Path.Combine(dataDir, "road.json");
            if (!File.Exists(terrainJson) || !File.Exists(roadJson))
            {
                EditorUtility.DisplayDialog("Faltan datos",
                    $"No encontré los archivos del tramo en:\n{dataDir}\n\nCorré primero en la terminal:\nmake {tramo}", "Entendido");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            TerrainInfo info = JsonUtility.FromJson<TerrainInfo>(File.ReadAllText(terrainJson));
            RoadInfo road = JsonUtility.FromJson<RoadInfo>(File.ReadAllText(roadJson));

            try
            {
                EditorUtility.DisplayProgressBar("Importando tramo", "Escena nueva", 0.1f);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                VehicleSandboxBuilder.EnsureFolder(GeoAssetsFolder);

                EditorUtility.DisplayProgressBar("Importando tramo", "Terreno", 0.3f);
                CreateTerrain(tramo, info, Path.Combine(dataDir, info.heightmapFile));

                EditorUtility.DisplayProgressBar("Importando tramo", "Calzada", 0.6f);
                CreateRoad(tramo, road);

                EditorUtility.DisplayProgressBar("Importando tramo", "Vehículos", 0.8f);
                SpawnVehicles(road);

                Camera.main.farClipPlane = 6000f;   // el terreno mide kilómetros

                string scenePath = $"Assets/Scenes/{sceneName}.unity";
                EditorSceneManager.SaveScene(scene, scenePath);
                Debug.Log($"[Tramo] {info.description}: escena guardada en {scenePath}. " +
                          $"Terreno {info.sizeMeters / 1000f:0} km, desnivel {info.maxHeight - info.minHeight:0} m, " +
                          $"ruta de {road.points.Length} puntos.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ------------------------------------------------------------------ terreno

        private static void CreateTerrain(string tramo, TerrainInfo info, string heightmapPath)
        {
            int n = info.resolution;
            byte[] bytes = File.ReadAllBytes(heightmapPath);
            if (bytes.Length != n * n * 2)
                throw new InvalidDataException($"heightmap.r16 mide {bytes.Length} bytes; se esperaban {n * n * 2}");

            // Unity espera heights[fila, columna] = [z, x], normalizadas 0..1. El archivo ya viene con fila 0 al sur.
            float[,] heights = new float[n, n];
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    int i = (z * n + x) * 2;
                    heights[z, x] = (bytes[i] | (bytes[i + 1] << 8)) / 65535f;
                }
            }

            TerrainData data = new TerrainData
            {
                heightmapResolution = n,   // asignar ANTES que size: cambiar la resolución reescala el tamaño
            };
            data.size = new Vector3(info.sizeMeters, Mathf.Max(info.maxHeight - info.minHeight, 1f), info.sizeMeters);
            data.SetHeights(0, 0, heights);
            data.terrainLayers = new[] { GetOrCreateGroundLayer() };

            // El TerrainData tiene que ser un asset: si no, la escena no lo puede guardar.
            string path = $"{GeoAssetsFolder}/{tramo}_TerrainData.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(data, path);

            GameObject terrain = Terrain.CreateTerrainGameObject(data);
            terrain.name = $"Terreno_{tramo}";
            // Origen local del tramo en el centro: el terreno empieza en -size/2.
            terrain.transform.position = new Vector3(-info.sizeMeters / 2f, 0f, -info.sizeMeters / 2f);
            terrain.isStatic = true;

            Terrain t = terrain.GetComponent<Terrain>();
            t.heightmapPixelError = 3f;      // detalle del terreno a distancia (más bajo = más triángulos)
            t.basemapDistance = 2000f;
        }

        internal static TerrainLayer GetOrCreateGroundLayer()
        {
            const string layerPath = GeoAssetsFolder + "/Pasto.terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer != null) return layer;

            // Textura mínima provisoria: verde de campo con algo de ruido para percibir el movimiento.
            const string texPath = GeoAssetsFolder + "/Pasto.png";
            Texture2D tex = new Texture2D(64, 64, TextureFormat.RGBA32, true);
            var random = new System.Random(226);
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float v = 0.85f + (float)random.NextDouble() * 0.3f;
                    tex.SetPixel(x, y, new Color(0.33f * v, 0.45f * v, 0.2f * v));
                }
            }
            File.WriteAllBytes(Path.GetFullPath(texPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);

            layer = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath),
                tileSize = new Vector2(8f, 8f),
            };
            AssetDatabase.CreateAsset(layer, layerPath);
            return layer;
        }

        // ------------------------------------------------------------------ calzada

        private static void CreateRoad(string tramo, RoadInfo road)
        {
            GameObject root = new GameObject($"Ruta_{tramo}");
            root.isStatic = true;

            Mesh asphalt = BuildRibbon(road.points, road.width, 0.05f, $"{GeoAssetsFolder}/{tramo}_Calzada.asset");
            GameObject asphaltGo = CreateMeshObject(root.transform, "Calzada", asphalt,
                VehicleSandboxBuilder.GetOrCreateMaterial("Asfalto", new Color(0.18f, 0.18f, 0.19f)));
            asphaltGo.AddComponent<MeshCollider>().sharedMesh = asphalt;   // las ruedas apoyan sobre la calzada

            // Línea central amarilla (doble amarilla = prohibido adelantar; provisoria y continua por ahora).
            Mesh centerLine = BuildRibbon(road.points, 0.15f, 0.07f, $"{GeoAssetsFolder}/{tramo}_LineaCentral.asset");
            CreateMeshObject(root.transform, "Linea_Central", centerLine,
                VehicleSandboxBuilder.GetOrCreateMaterial("Pintura_Amarilla", new Color(0.95f, 0.75f, 0.1f)));
        }

        /// <summary>
        /// Malla tipo "cinta" a lo largo de la traza: dos vértices por punto (izquierda y derecha del eje).
        /// El costado se calcula en el plano horizontal, así la calzada no se inclina en las pendientes.
        /// </summary>
        internal static Mesh BuildRibbon(Vector3[] points, float width, float lift, string assetPath)
        {
            int count = points.Length;
            var vertices = new Vector3[count * 2];
            var uvs = new Vector2[count * 2];
            var triangles = new int[(count - 1) * 6];
            float half = width / 2f;
            float distance = 0f;

            for (int i = 0; i < count; i++)
            {
                Vector3 prev = points[Mathf.Max(i - 1, 0)];
                Vector3 next = points[Mathf.Min(i + 1, count - 1)];
                Vector3 forward = next - prev;
                forward.y = 0f;
                forward.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, forward);

                if (i > 0) distance += Vector3.Distance(points[i - 1], points[i]);
                Vector3 center = points[i] + Vector3.up * lift;
                vertices[i * 2] = center - right * half;
                vertices[i * 2 + 1] = center + right * half;
                uvs[i * 2] = new Vector2(0f, distance / width);
                uvs[i * 2 + 1] = new Vector2(1f, distance / width);
            }

            for (int i = 0; i < count - 1; i++)
            {
                int v = i * 2, t = i * 6;
                triangles[t] = v;         triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }

            Mesh mesh = new Mesh { name = Path.GetFileNameWithoutExtension(assetPath) };
            if (vertices.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        internal static GameObject CreateMeshObject(Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.isStatic = true;
            return go;
        }

        // ------------------------------------------------------------------ vehículos

        private static void SpawnVehicles(RoadInfo road)
        {
            VehicleSpec carSpec = VehicleSandboxBuilder.LoadOrCreateSpec("Auto_Prueba", VehicleSandboxBuilder.ConfigureCar);
            VehicleSpec truckSpec = VehicleSandboxBuilder.LoadOrCreateSpec("Camion_Prueba", VehicleSandboxBuilder.ConfigureTruck);
            VehicleSpec trailerSpec = VehicleSandboxBuilder.LoadOrCreateSpec("Semirremolque_Prueba", VehicleSandboxBuilder.ConfigureTrailer);

            // El camión arranca a ~150 m del inicio (deja lugar para el semi detrás), en el carril derecho.
            // En Argentina se circula por la derecha: el carril derecho está a +ancho/4 del eje.
            (Vector3 truckPos, Quaternion truckRot) = PoseOnRoad(road, 30, road.width / 4f);
            GameObject truck = VehicleSandboxBuilder.CreateVehicle("Vehiculo_2_Camion", truckSpec, truckPos + Vector3.up * 1.5f);
            truck.transform.rotation = truckRot;
            VehicleSandboxBuilder.CreateCoupledTrailer(truck.GetComponent<VehicleController>(), trailerSpec);

            // El auto, 60 m más adelante en el mismo carril.
            (Vector3 carPos, Quaternion carRot) = PoseOnRoad(road, 42, road.width / 4f);
            GameObject car = VehicleSandboxBuilder.CreateVehicle("Vehiculo_1_Auto", carSpec, carPos + Vector3.up * 1.2f);
            car.transform.rotation = carRot;

            VehicleSandboxBuilder.SetupCamera(truck);
            Selection.activeGameObject = truck;
        }

        private static (Vector3, Quaternion) PoseOnRoad(RoadInfo road, int index, float lateralOffset)
        {
            index = Mathf.Clamp(index, 0, road.points.Length - 2);
            Vector3 p = road.points[index];
            Vector3 forward = road.points[index + 1] - p;
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            return (p + right * lateralOffset, Quaternion.LookRotation(forward, Vector3.up));
        }
    }
}
