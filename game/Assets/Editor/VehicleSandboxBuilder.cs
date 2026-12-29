using System;
using RutasArgentinas.Cameras;
using RutasArgentinas.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RutasArgentinas.EditorTools
{
    /// <summary>
    /// Arma en la escena abierta el escenario de manejo de la Fase 0: piso de 1 km, postes de
    /// referencia, un auto y un camión construidos a partir de sus VehicleSpec, y la cámara.
    /// Menú: Rutas Argentinas → Sandbox → Crear escenario de manejo.
    ///
    /// Es código de Editor: vive en una carpeta "Editor" y NO se incluye en los builds del juego.
    /// </summary>
    public static class VehicleSandboxBuilder
    {
        private const string SpecsFolder = "Assets/Data/Vehicles";
        private const string MaterialsFolder = "Assets/Data/Materials";

        [MenuItem("Rutas Argentinas/Sandbox/Crear escenario de manejo")]
        public static void Build()
        {
            // En Play mode, todo lo que se crea en la escena desaparece al salir de Play.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Salí de Play",
                    "El escenario se arma fuera de Play mode: lo que se crea durante Play se pierde al detenerlo. " +
                    "Detené Play (▶) y volvé a ejecutar el menú.", "Entendido");
                return;
            }

            if (Object.FindObjectsByType<VehicleController>().Length > 0 &&
                !EditorUtility.DisplayDialog("Ya hay vehículos",
                    "La escena ya tiene vehículos. ¿Borrarlos y volver a crear el escenario?", "Recrear", "Cancelar"))
            {
                return;
            }

            foreach (WheeledBody old in Object.FindObjectsByType<WheeledBody>())
            {
                Undo.DestroyObjectImmediate(old.gameObject);
            }

            VehicleSpec carSpec = LoadOrCreateSpec("Auto_Prueba", ConfigureCar);
            VehicleSpec truckSpec = LoadOrCreateSpec("Camion_Prueba", ConfigureTruck);
            VehicleSpec trailerSpec = LoadOrCreateSpec("Semirremolque_Prueba", ConfigureTrailer);

            if (GameObject.Find("Suelo") == null) CreateGround();
            GameObject car = CreateVehicle("Vehiculo_1_Auto", carSpec, new Vector3(0f, 1.2f, 0f));
            GameObject truck = CreateVehicle("Vehiculo_2_Camion", truckSpec, new Vector3(8f, 1.5f, 0f));
            CreateCoupledTrailer(truck.GetComponent<VehicleController>(), trailerSpec);
            SetupCamera(car);

            Selection.activeGameObject = car;
            EditorSceneManager.MarkSceneDirty(car.scene);
            Debug.Log("[Sandbox] Escenario creado (auto + camión con semirremolque). Guardá la escena (Cmd+S) y apretá Play. Tab cambia de vehículo.");
        }

        [MenuItem("Rutas Argentinas/Sandbox/Restablecer specs de prueba")]
        public static void ResetSpecs()
        {
            ResetSpec("Auto_Prueba", ConfigureCar);
            ResetSpec("Camion_Prueba", ConfigureTruck);
            ResetSpec("Semirremolque_Prueba", ConfigureTrailer);
            AssetDatabase.SaveAssets();
            Debug.Log("[Sandbox] Specs de prueba restablecidos a los valores por defecto.");
        }

        private static void ResetSpec(string assetName, Action<VehicleSpec> configure)
        {
            VehicleSpec spec = AssetDatabase.LoadAssetAtPath<VehicleSpec>($"{SpecsFolder}/{assetName}.asset");
            if (spec == null) { LoadOrCreateSpec(assetName, configure); return; }
            Undo.RecordObject(spec, "Restablecer spec");
            configure(spec);
            EditorUtility.SetDirty(spec);
        }

        // ------------------------------------------------------------------ specs

        internal static VehicleSpec LoadOrCreateSpec(string assetName, Action<VehicleSpec> configure)
        {
            string path = $"{SpecsFolder}/{assetName}.asset";
            VehicleSpec spec = AssetDatabase.LoadAssetAtPath<VehicleSpec>(path);
            if (spec != null) return spec;   // si ya existe, se respeta el tuning que tenga

            EnsureFolder(SpecsFolder);
            spec = ScriptableObject.CreateInstance<VehicleSpec>();
            configure(spec);
            AssetDatabase.CreateAsset(spec, path);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Sandbox] Creado {path}");
            return spec;
        }

        internal static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        internal static void ConfigureCar(VehicleSpec s)
        {
            s.displayName = "Auto de prueba";
            s.massKg = 1500f;
            s.centerOfMassOffset = new Vector3(0f, -0.45f, 0f);
            s.maxMotorTorque = 2000f;
            s.maxBrakeTorque = 3000f;
            s.maxSpeedKmh = 120f;
            s.overrideCenterOfMass = false;
            s.maxSteerAngle = 32f;
            s.maxLateralAccel = 8f;          // ~0,8 g: un auto agarra bastante
            s.steerSpeed = 120f;
            s.wheelRadius = 0.36f;
            s.wheelWidth = 0.25f;
            s.wheelMass = 20f;
            s.suspensionDistance = 0.2f;
            s.spring = 35000f;
            s.damper = 4500f;
            s.forceAppPointDistance = 0.3f;
            s.antiRollStiffness = 5000f;
            s.axles = new[]
            {
                new VehicleSpec.AxleSpec { z = 1.35f, halfTrack = 0.82f, steering = true },
                new VehicleSpec.AxleSpec { z = -1.35f, halfTrack = 0.82f, motor = true },
            };
            s.bodyBoxes = new[]
            {
                new VehicleSpec.BoxSpec { center = new Vector3(0f, 0.45f, 0f), size = new Vector3(1.8f, 0.6f, 4.2f) },
                new VehicleSpec.BoxSpec { center = new Vector3(0f, 1.0f, -0.3f), size = new Vector3(1.6f, 0.55f, 2.0f) },
            };
            s.cockpitPosition = new Vector3(-0.38f, 1.15f, 0.25f);
            s.chaseDistance = 7f;
            s.chaseHeight = 2.5f;
            s.bodyColor = new Color(0.2f, 0.4f, 0.85f);    // azul
        }

        internal static void ConfigureTruck(VehicleSpec s)
        {
            // Tractor 6x4 sin semirremolque: ~8,5 t, dirección delantera, dos ejes traseros motrices.
            s.displayName = "Camión de prueba (tractor 6x4)";
            s.massKg = 8500f;
            // Centro de masa explícito: Unity lo calcularía con la cabina (la caja más grande) y quedaría altísimo.
            // El piso queda ~0,55 m debajo del origen del vehículo: y = 0,55 → ~1,1 m de altura real.
            s.overrideCenterOfMass = true;
            s.centerOfMass = new Vector3(0f, 0.55f, 0.4f);
            // Sin caja de cambios todavía: torque constante en rueda. Con 12 000 N·m el tractor solo
            // acelera ~2,7 m/s² y con el semi cargado (~38 t) ~0,6 m/s². La caja de cambios lo va a resolver mejor.
            s.maxMotorTorque = 12000f;
            s.maxBrakeTorque = 6000f;
            s.maxSpeedKmh = 90f;
            s.maxReverseSpeedKmh = 10f;
            s.maxSteerAngle = 35f;
            s.maxLateralAccel = 3.5f;        // ~0,35 g: un camión vuelca bastante antes que un auto
            s.steerSpeed = 60f;                                  // dirección más lenta que la del auto
            s.wheelRadius = 0.52f;
            s.wheelWidth = 0.3f;
            s.wheelMass = 80f;
            s.suspensionDistance = 0.25f;
            // ~1400 kg por rueda: resorte para hundirse ~12 cm en reposo, amortiguado ~30 %.
            s.spring = 110000f;
            s.damper = 7500f;
            s.forceAppPointDistance = 0.6f;
            s.antiRollStiffness = 40000f;
            s.axles = new[]
            {
                new VehicleSpec.AxleSpec { z = 2.3f, halfTrack = 1.0f, steering = true },
                new VehicleSpec.AxleSpec { z = -1.5f, halfTrack = 0.95f, motor = true },
                new VehicleSpec.AxleSpec { z = -2.85f, halfTrack = 0.95f, motor = true },
            };
            s.bodyBoxes = new[]
            {
                new VehicleSpec.BoxSpec { center = new Vector3(0f, 0.9f, -0.4f), size = new Vector3(1.0f, 0.4f, 6.8f) },  // largueros del chasis
                new VehicleSpec.BoxSpec { center = new Vector3(0f, 2.0f, 2.1f), size = new Vector3(2.45f, 2.3f, 2.1f) },  // cabina
                new VehicleSpec.BoxSpec { center = new Vector3(0f, 1.2f, -2.2f), size = new Vector3(2.0f, 0.15f, 1.6f) }, // quinta rueda
            };
            s.cockpitPosition = new Vector3(-0.6f, 2.5f, 2.5f);
            s.chaseDistance = 24f;   // lejos y alto: el semi mide más de 13 m
            s.chaseHeight = 7.5f;
            s.bodyColor = new Color(0.8f, 0.15f, 0.1f);    // rojo
        }

        internal static void ConfigureTrailer(VehicleSpec s)
        {
            // Semirremolque tri-eje de 13,5 m. Vacío ~7 t; con 23 t de carga queda en ~30 t.
            s.displayName = "Semirremolque tri-eje";
            s.massKg = 7000f;
            s.overrideCenterOfMass = true;
            s.centerOfMass = new Vector3(0f, 1.0f, -7.0f);
            s.payloadKg = 23000f;
            s.payloadCenter = new Vector3(0f, 1.9f, -6.2f);   // carga sobre la plataforma: sube el centro de masa
            s.maxMotorTorque = 0f;
            s.maxBrakeTorque = 12000f;
            s.maxSpeedKmh = 90f;
            s.maxSteerAngle = 0f;
            s.maxLateralAccel = 0f;
            s.wheelRadius = 0.5f;
            s.wheelWidth = 0.3f;
            s.wheelMass = 100f;
            s.suspensionDistance = 0.2f;
            // ~5000 kg por rueda cargado: resorte para hundirse ~10 cm, amortiguado ~30 %.
            s.spring = 490000f;
            s.damper = 30000f;
            s.forceAppPointDistance = 0.8f;
            s.antiRollStiffness = 150000f;
            s.axles = new[]
            {
                new VehicleSpec.AxleSpec { z = -10.0f, halfTrack = 0.95f },
                new VehicleSpec.AxleSpec { z = -11.3f, halfTrack = 0.95f },
                new VehicleSpec.AxleSpec { z = -12.6f, halfTrack = 0.95f },
            };
            s.bodyBoxes = new[]
            {
                new VehicleSpec.BoxSpec { center = new Vector3(0f, 1.55f, -6.2f), size = new Vector3(2.6f, 0.3f, 13.5f) },  // plataforma
                new VehicleSpec.BoxSpec { center = new Vector3(0f, 2.9f, -6.2f), size = new Vector3(2.6f, 2.4f, 13.4f) },   // caja / carga
            };
            s.cockpitPosition = Vector3.zero;
            s.bodyColor = new Color(0.85f, 0.85f, 0.78f);  // blanco hueso
        }

        // Punto de enganche: quinta rueda en el tractor y perno rey en el semi (coordenadas locales de cada uno).
        private static readonly Vector3 FifthWheelOnTractor = new Vector3(0f, 1.3f, -2.1f);
        private static readonly Vector3 KingpinOnTrailer = new Vector3(0f, 1.35f, 0f);

        internal static void CreateCoupledTrailer(VehicleController tractor, VehicleSpec spec)
        {
            // Se ubica el semi de modo que su perno rey coincida con la quinta rueda del tractor.
            Vector3 couplingWorld = tractor.transform.TransformPoint(FifthWheelOnTractor);
            Vector3 position = couplingWorld - tractor.transform.rotation * KingpinOnTrailer;

            GameObject trailer = CreateWheeledBody<TrailerController>("Vehiculo_2_Semirremolque", spec, position, out _);
            trailer.transform.rotation = tractor.transform.rotation;

            SerializedObject so = new SerializedObject(trailer.GetComponent<TrailerController>());
            so.FindProperty("_tractor").objectReferenceValue = tractor;
            so.ApplyModifiedPropertiesWithoutUndo();

            Rigidbody tractorBody = tractor.GetComponent<Rigidbody>();
            Rigidbody trailerBody = trailer.GetComponent<Rigidbody>();

            // Más iteraciones del solver: con cuerpos de masas tan distintas (8,5 t contra 30 t),
            // pocas iteraciones dejan el enganche "elástico".
            tractorBody.solverIterations = 20;
            trailerBody.solverIterations = 20;

            // Quinta rueda = ConfigurableJoint en el semi, conectado al tractor.
            ConfigurableJoint joint = trailer.AddComponent<ConfigurableJoint>();
            joint.connectedBody = tractorBody;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = KingpinOnTrailer;
            joint.connectedAnchor = FifthWheelOnTractor;
            joint.axis = Vector3.right;            // eje X del joint: cabeceo
            joint.secondaryAxis = Vector3.up;      // eje Y del joint: giro horizontal (articulación)
            joint.enableCollision = false;         // tractor y semi se superponen en el enganche

            // Posición: bloqueada en los tres ejes (el perno rey no se separa de la quinta rueda).
            joint.xMotion = ConfigurableJointMotion.Locked;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Locked;

            // Rotación: cabeceo ±15°, articulación ±85° (más allá es el tijeretazo completo), rolido ±5°.
            joint.angularXMotion = ConfigurableJointMotion.Limited;
            joint.angularYMotion = ConfigurableJointMotion.Limited;
            joint.angularZMotion = ConfigurableJointMotion.Limited;
            joint.lowAngularXLimit = new SoftJointLimit { limit = -15f };
            joint.highAngularXLimit = new SoftJointLimit { limit = 15f };
            joint.angularYLimit = new SoftJointLimit { limit = 85f };
            joint.angularZLimit = new SoftJointLimit { limit = 5f };
        }

        // ------------------------------------------------------------------ escena

        private static void CreateGround()
        {
            GameObject root = new GameObject("Suelo");
            Undo.RegisterCreatedObjectUndo(root, "Crear suelo");

            // Un Plane de Unity mide 10 x 10 m: escala 100 → 1 km x 1 km.
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Piso_1km";
            plane.transform.SetParent(root.transform, false);
            plane.transform.localScale = new Vector3(100f, 1f, 100f);

            // Postes cada 50 m: sin referencias visuales es imposible percibir la velocidad.
            GameObject markers = new GameObject("Postes_Referencia");
            markers.transform.SetParent(root.transform, false);
            for (int x = -450; x <= 450; x += 50)
            {
                for (int z = -450; z <= 450; z += 50)
                {
                    if (x == 0 && z == 0) continue;
                    GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    post.name = $"Poste_{x}_{z}";
                    post.transform.SetParent(markers.transform, false);
                    post.transform.localPosition = new Vector3(x, 1f, z);
                    post.transform.localScale = new Vector3(0.4f, 2f, 0.4f);
                    post.isStatic = true;
                }
            }
        }

        internal static GameObject CreateVehicle(string name, VehicleSpec spec, Vector3 position)
        {
            GameObject root = CreateWheeledBody<VehicleController>(name, spec, position, out SerializedObject so);

            // Punto de vista del conductor (en Argentina el volante va a la izquierda).
            GameObject anchor = new GameObject("Camara_Cabina");
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = spec.cockpitPosition;
            so.FindProperty("_cockpitAnchor").objectReferenceValue = anchor.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<VehicleDebugHud>();
            return root;
        }

        private static GameObject CreateWheeledBody<T>(string name, VehicleSpec spec, Vector3 position, out SerializedObject so)
            where T : WheeledBody
        {
            // Raíz: lleva el Rigidbody (la masa que simula la física) y el controlador.
            GameObject root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, "Crear vehículo");
            root.transform.position = position;

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = spec.TotalMassKg;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Carrocería provisoria: cajas con collider.
            for (int i = 0; i < spec.bodyBoxes.Length; i++)
            {
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = $"Carroceria_{i}";
                box.transform.SetParent(root.transform, false);
                box.transform.localPosition = spec.bodyBoxes[i].center;
                box.transform.localScale = spec.bodyBoxes[i].size;
                box.GetComponent<Renderer>().sharedMaterial = GetOrCreateMaterial($"Carroceria_{spec.name}", spec.bodyColor);
            }

            // Ruedas: colliders (física) separados de los visuales (lo que se ve).
            GameObject collidersRoot = new GameObject("Ruedas_Colliders");
            collidersRoot.transform.SetParent(root.transform, false);
            GameObject visualsRoot = new GameObject("Ruedas_Visuales");
            visualsRoot.transform.SetParent(root.transform, false);

            T body = root.AddComponent<T>();
            so = new SerializedObject(body);
            so.FindProperty("_spec").objectReferenceValue = spec;
            SerializedProperty axles = so.FindProperty("_axles");
            axles.arraySize = spec.axles.Length;

            for (int i = 0; i < spec.axles.Length; i++)
            {
                VehicleSpec.AxleSpec a = spec.axles[i];
                Vector3 leftPos = new Vector3(-a.halfTrack, 0.1f, a.z);
                Vector3 rightPos = new Vector3(a.halfTrack, 0.1f, a.z);

                WheelCollider left = CreateWheelCollider(collidersRoot.transform, $"Eje{i + 1}_Izq", leftPos, spec);
                WheelCollider right = CreateWheelCollider(collidersRoot.transform, $"Eje{i + 1}_Der", rightPos, spec);
                Transform leftVisual = CreateWheelVisual(visualsRoot.transform, $"Eje{i + 1}_Izq", leftPos, spec);
                Transform rightVisual = CreateWheelVisual(visualsRoot.transform, $"Eje{i + 1}_Der", rightPos, spec);

                SerializedProperty axle = axles.GetArrayElementAtIndex(i);
                axle.FindPropertyRelative("left").objectReferenceValue = left;
                axle.FindPropertyRelative("right").objectReferenceValue = right;
                axle.FindPropertyRelative("leftVisual").objectReferenceValue = leftVisual;
                axle.FindPropertyRelative("rightVisual").objectReferenceValue = rightVisual;
                axle.FindPropertyRelative("motor").boolValue = a.motor;
                axle.FindPropertyRelative("steering").boolValue = a.steering;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        private static WheelCollider CreateWheelCollider(Transform parent, string name, Vector3 localPosition, VehicleSpec spec)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;

            WheelCollider wheel = go.AddComponent<WheelCollider>();
            spec.ApplyTo(wheel);
            return wheel;
        }

        private static Transform CreateWheelVisual(Transform parent, string name, Vector3 localPosition, VehicleSpec spec)
        {
            // Pivote vacío: recibe la pose que calcula el WheelCollider (posición + giro + dirección).
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPosition;

            // El cilindro de Unity está parado sobre Y y mide 1 x 2 x 1: lo acostamos y lo escalamos.
            GameObject mesh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mesh.name = "Mesh";
            mesh.transform.SetParent(pivot.transform, false);
            mesh.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            mesh.transform.localScale = new Vector3(spec.wheelRadius * 2f, spec.wheelWidth * 0.5f, spec.wheelRadius * 2f);

            // La rueda visual NO debe chocar con nada: de eso se encarga el WheelCollider.
            Object.DestroyImmediate(mesh.GetComponent<Collider>());
            mesh.GetComponent<Renderer>().sharedMaterial = GetOrCreateMaterial("Rueda", new Color(0.1f, 0.1f, 0.1f));

            // Marca blanca en el costado: sin ella es imposible ver si la rueda gira o patina.
            GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mark.name = "Marca";
            mark.transform.SetParent(pivot.transform, false);
            mark.transform.localPosition = new Vector3(0f, spec.wheelRadius * 0.5f, 0f);
            mark.transform.localScale = new Vector3(spec.wheelWidth * 1.05f, spec.wheelRadius * 0.9f, spec.wheelRadius * 0.25f);
            Object.DestroyImmediate(mark.GetComponent<Collider>());
            mark.GetComponent<Renderer>().sharedMaterial = GetOrCreateMaterial("Rueda_Marca", Color.white);
            return pivot.transform;
        }

        /// <summary>
        /// Material URP guardado como asset. Si se asignara un material creado solo en memoria,
        /// la escena guardaría una referencia vacía y el objeto se vería rosa al reabrirla.
        /// </summary>
        internal static Material GetOrCreateMaterial(string materialName, Color color)
        {
            string path = $"{MaterialsFolder}/{materialName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(MaterialsFolder);
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static void SetupCamera(GameObject firstVehicle)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[Sandbox] No hay Main Camera en la escena: agregá una y volvé a correr el menú.");
                return;
            }

            if (cam.GetComponent<VehicleCamera>() == null) Undo.AddComponent<VehicleCamera>(cam.gameObject);
            if (cam.GetComponent<VehicleSwitcher>() == null) Undo.AddComponent<VehicleSwitcher>(cam.gameObject);

            cam.transform.position = firstVehicle.transform.position + new Vector3(0f, 2.5f, -7f);
            cam.transform.LookAt(firstVehicle.transform.position + Vector3.up);
            cam.nearClipPlane = 0.05f;
        }
    }
}
