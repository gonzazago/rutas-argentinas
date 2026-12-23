using System;
using UnityEngine;

namespace RutasArgentinas.Vehicles
{
    /// <summary>
    /// Especificación de un tipo de vehículo, guardada como asset (.asset) en el proyecto.
    ///
    /// Un ScriptableObject es un objeto de datos que vive en el proyecto, no en una escena.
    /// Varios vehículos de la escena pueden compartir el mismo asset, y los cambios que se le
    /// hacen en Play mode NO se pierden al salir: es el lugar ideal para tunear el manejo.
    /// </summary>
    [CreateAssetMenu(menuName = "Rutas Argentinas/Vehículos/Especificación", fileName = "VehicleSpec")]
    public class VehicleSpec : ScriptableObject
    {
        [Serializable]
        public struct AxleSpec
        {
            [Tooltip("Posición del eje sobre el largo del vehículo (m, + = adelante)")]
            public float z;
            [Tooltip("Mitad de la trocha: distancia del centro a cada rueda (m)")]
            public float halfTrack;
            public bool motor;
            public bool steering;
        }

        [Serializable]
        public struct BoxSpec
        {
            public Vector3 center;
            public Vector3 size;
        }

        [Header("Identidad")]
        public string displayName = "Vehículo";

        [Header("Masa")]
        public float massKg = 1500f;
        [Tooltip("Si está activo, se usa el centro de masa explícito en vez del calculado por Unity")]
        public bool overrideCenterOfMass;
        [Tooltip("Centro de masa explícito (coordenadas locales del vehículo)")]
        public Vector3 centerOfMass = new Vector3(0f, 0.3f, 0f);
        [Tooltip("Ajuste sobre el centro de masa que calcula Unity a partir de los colliders (si no hay override)")]
        public Vector3 centerOfMassOffset = new Vector3(0f, -0.45f, 0f);

        [Header("Carga útil")]
        [Tooltip("Masa de la carga (kg). 0 = vacío")]
        public float payloadKg;
        [Tooltip("Centro de masa de la carga (coordenadas locales). Solo se usa con centro de masa explícito")]
        public Vector3 payloadCenter = new Vector3(0f, 1.5f, 0f);

        [Header("Motor y frenos")]
        [Tooltip("Torque total en las ruedas motrices (N·m). Ya incluye el efecto de la caja y el diferencial")]
        public float maxMotorTorque = 2000f;
        [Tooltip("Torque de freno por rueda (N·m)")]
        public float maxBrakeTorque = 3000f;
        public float maxSpeedKmh = 120f;
        public float maxReverseSpeedKmh = 20f;

        [Header("Dirección")]
        public float maxSteerAngle = 32f;
        [Tooltip("AYUDA DE GAMEPLAY: limita el ángulo de dirección para que la aceleración lateral no supere este valor (m/s²). " +
                 "9.81 = 1 g. 0 = sin límite (más realista y más difícil)")]
        public float maxLateralAccel = 8f;
        [Tooltip("Grados por segundo con los que la dirección alcanza el ángulo pedido")]
        public float steerSpeed = 120f;

        [Header("Ruedas")]
        public float wheelRadius = 0.36f;
        public float wheelWidth = 0.25f;
        public float wheelMass = 20f;

        [Header("Suspensión (por rueda)")]
        [Tooltip("Recorrido de la suspensión (m)")]
        public float suspensionDistance = 0.2f;
        [Tooltip("Rigidez del resorte (N/m)")]
        public float spring = 35000f;
        [Tooltip("Amortiguador (N·s/m)")]
        public float damper = 4500f;
        [Range(0f, 1f)] public float targetPosition = 0.5f;
        [Tooltip("Altura (desde la base de la rueda) donde se aplican las fuerzas del neumático. " +
                 "Cuanto más cerca de la altura del centro de masa, menos rolido")]
        public float forceAppPointDistance = 0.3f;

        [Header("Barra estabilizadora")]
        [Tooltip("Fuerza (N) por cada recorrido completo de diferencia entre la suspensión izquierda y derecha de un eje")]
        public float antiRollStiffness = 5000f;

        [Header("Geometría (para el armado del prototipo)")]
        public AxleSpec[] axles = Array.Empty<AxleSpec>();
        [Tooltip("Cajas que forman la carrocería provisoria")]
        public BoxSpec[] bodyBoxes = Array.Empty<BoxSpec>();
        public Vector3 cockpitPosition = new Vector3(-0.38f, 1.15f, 0.25f);

        [Header("Aspecto provisorio")]
        public Color bodyColor = new Color(0.25f, 0.45f, 0.8f);

        [Header("Cámara de persecución")]
        public float chaseDistance = 7f;
        public float chaseHeight = 2.5f;

        public float TotalMassKg => massKg + Mathf.Max(0f, payloadKg);

        /// <summary>Centro de masa combinado vehículo + carga (promedio ponderado por masa).</summary>
        public Vector3 CombinedCenterOfMass
        {
            get
            {
                float payload = Mathf.Max(0f, payloadKg);
                return (centerOfMass * massKg + payloadCenter * payload) / (massKg + payload);
            }
        }

        /// <summary>Copia los parámetros de suspensión y rueda a un WheelCollider.</summary>
        public void ApplyTo(WheelCollider wheel)
        {
            wheel.mass = wheelMass;
            wheel.radius = wheelRadius;
            wheel.suspensionDistance = suspensionDistance;
            wheel.forceAppPointDistance = forceAppPointDistance;
            wheel.suspensionSpring = new JointSpring
            {
                spring = spring,
                damper = damper,
                targetPosition = targetPosition
            };
        }
    }
}
