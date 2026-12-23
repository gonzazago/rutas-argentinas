using UnityEngine;

namespace RutasArgentinas.Vehicles
{
    /// <summary>
    /// Base común de todo cuerpo con ruedas (tractor, semirremolque, auto): masa, centro de masa,
    /// suspensión, barra estabilizadora y ruedas visuales. Las subclases deciden motor, dirección y frenos.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public abstract class WheeledBody : MonoBehaviour
    {
        [System.Serializable]
        public class Axle
        {
            public WheelCollider left;
            public WheelCollider right;
            public Transform leftVisual;
            public Transform rightVisual;
            public bool motor;
            public bool steering;
        }

        [SerializeField] protected VehicleSpec _spec;
        [SerializeField] protected Axle[] _axles = new Axle[0];

        protected Rigidbody Body { get; private set; }

        // Carga externa que apoya sobre este vehículo (p. ej. el perno rey del semi sobre la quinta rueda).
        private float _couplingLoadKg;
        private float _couplingLoadZ;

        public VehicleSpec Spec => _spec;
        public float SpeedKmh => Body != null ? Body.linearVelocity.magnitude * 3.6f : 0f;
        /// <summary>Velocidad en m/s sobre el eje adelante (negativa = marcha atrás).</summary>
        public float ForwardSpeed => Body != null ? Vector3.Dot(Body.linearVelocity, transform.forward) : 0f;
        public int WheelCount => _axles.Length * 2;

        /// <summary>Cuántas ruedas tocan el piso en este momento (diagnóstico).</summary>
        public int GroundedWheelCount
        {
            get
            {
                int count = 0;
                foreach (Axle axle in _axles)
                {
                    if (axle.left != null && axle.left.isGrounded) count++;
                    if (axle.right != null && axle.right.isGrounded) count++;
                }
                return count;
            }
        }

        protected virtual void Awake()
        {
            Body = GetComponent<Rigidbody>();
            if (_spec == null)
            {
                Debug.LogError($"[{name}] {GetType().Name} sin VehicleSpec asignado.", this);
                enabled = false;
                return;
            }

            ApplySpec();

            // Más sub-pasos de simulación de ruedas a baja velocidad: evita temblores casi quieto.
            if (_axles.Length > 0 && _axles[0].left != null)
            {
                _axles[0].left.ConfigureVehicleSubsteps(5f, 12, 15);
            }
        }

        /// <summary>Copia masa, centro de masa y suspensión del spec al Rigidbody y las ruedas.</summary>
        protected void ApplySpec()
        {
            Body.mass = _spec.TotalMassKg;
            if (_spec.overrideCenterOfMass)
            {
                Body.centerOfMass = _spec.CombinedCenterOfMass;
            }
            else
            {
                Body.ResetCenterOfMass();
                Body.centerOfMass += _spec.centerOfMassOffset;
            }

            foreach (Axle axle in _axles)
            {
                _spec.ApplyTo(axle.left);
                _spec.ApplyTo(axle.right);
            }

            ApplySprungMasses();
        }

        /// <summary>
        /// Registra una carga vertical externa (kg) apoyada en la posición z local indicada.
        /// La usa el semirremolque para avisarle al tractor cuánto peso le apoya en la quinta rueda.
        /// </summary>
        public void SetCouplingLoad(float massKg, float localZ)
        {
            _couplingLoadKg = Mathf.Max(0f, massKg);
            _couplingLoadZ = localZ;
            if (Body != null) ApplySprungMasses();
        }

        /// <summary>
        /// Modelo de masa suspendida (sprung mass): cada WheelCollider asume que sostiene una porción fija
        /// del peso. Unity la calcula sola suponiendo que el vehículo se apoya SOLO en sus ruedas; con un
        /// enganche eso es falso, así que se calcula a mano por estática (regla de la palanca) entre el
        /// grupo de ejes delanteros (los que doblan) y el de traseros, sumando la carga externa.
        /// </summary>
        protected virtual void ApplySprungMasses()
        {
            if (!TryGetAxleGroupCentroids(out float frontZ, out int frontAxles, out float rearZ, out int rearAxles))
            {
                ResetSprungMasses();
                return;
            }

            float bodyMass = Body.mass;
            float comZ = Body.centerOfMass.z;
            float total = bodyMass + _couplingLoadKg;

            // Momentos respecto del grupo trasero: cargaDelantera · (zF - zR) = Σ masa · (z - zR)
            float frontLoad = (bodyMass * (comZ - rearZ) + _couplingLoadKg * (_couplingLoadZ - rearZ)) / (frontZ - rearZ);
            frontLoad = Mathf.Clamp(frontLoad, 0.05f * total, 0.95f * total);
            float rearLoad = total - frontLoad;

            SetGroupSprungMass(steering: true, frontLoad / (2f * frontAxles));
            SetGroupSprungMass(steering: false, rearLoad / (2f * rearAxles));
        }

        protected void SetAllSprungMass(float perWheelKg)
        {
            foreach (Axle axle in _axles)
            {
                axle.left.sprungMass = perWheelKg;
                axle.right.sprungMass = perWheelKg;
            }
        }

        private void SetGroupSprungMass(bool steering, float perWheelKg)
        {
            foreach (Axle axle in _axles)
            {
                if (axle.steering != steering) continue;
                axle.left.sprungMass = perWheelKg;
                axle.right.sprungMass = perWheelKg;
            }
        }

        private void ResetSprungMasses()
        {
            if (_axles.Length > 0 && _axles[0].left != null) _axles[0].left.ResetSprungMasses();
        }

        /// <summary>Posición z promedio de todos los ejes (local), y cuántos son.</summary>
        protected bool TryGetAllAxlesCentroid(out float z, out int count)
        {
            z = 0f; count = 0;
            foreach (Axle axle in _axles)
            {
                if (axle.left == null) continue;
                z += transform.InverseTransformPoint(axle.left.transform.position).z;
                count++;
            }
            if (count == 0) return false;
            z /= count;
            return true;
        }

        private bool TryGetAxleGroupCentroids(out float frontZ, out int frontCount, out float rearZ, out int rearCount)
        {
            frontZ = rearZ = 0f;
            frontCount = rearCount = 0;
            foreach (Axle axle in _axles)
            {
                if (axle.left == null) continue;
                float z = transform.InverseTransformPoint(axle.left.transform.position).z;
                if (axle.steering) { frontZ += z; frontCount++; }
                else { rearZ += z; rearCount++; }
            }
            if (frontCount == 0 || rearCount == 0) return false;
            frontZ /= frontCount;
            rearZ /= rearCount;
            return Mathf.Abs(frontZ - rearZ) > 0.1f;
        }

        /// <summary>En el Editor re-aplica el spec en cada paso de física para tunear en vivo desde el asset.</summary>
        protected void EditorLiveTuning()
        {
#if UNITY_EDITOR
            ApplySpec();
#endif
        }

        protected virtual void LateUpdate()
        {
            foreach (Axle axle in _axles)
            {
                ApplyWheelPose(axle.left, axle.leftVisual);
                ApplyWheelPose(axle.right, axle.rightVisual);
            }
        }

        /// <summary>
        /// Barra estabilizadora: si una rueda del eje está más comprimida que la otra (el vehículo se inclina),
        /// empuja hacia abajo la rueda descargada y hacia arriba la cargada. Reduce el rolido sin endurecer
        /// la suspensión en línea recta. Es un componente real de autos y camiones.
        /// </summary>
        protected void ApplyAntiRoll(Axle axle)
        {
            if (_spec.antiRollStiffness <= 0f) return;

            bool groundedLeft = axle.left.GetGroundHit(out WheelHit hitLeft);
            bool groundedRight = axle.right.GetGroundHit(out WheelHit hitRight);

            // 0 = suspensión totalmente comprimida, 1 = totalmente extendida.
            float travelLeft = groundedLeft ? SuspensionTravel(axle.left, hitLeft) : 1f;
            float travelRight = groundedRight ? SuspensionTravel(axle.right, hitRight) : 1f;
            float force = (travelLeft - travelRight) * _spec.antiRollStiffness;

            if (groundedLeft)
                Body.AddForceAtPosition(axle.left.transform.up * -force, axle.left.transform.position);
            if (groundedRight)
                Body.AddForceAtPosition(axle.right.transform.up * force, axle.right.transform.position);
        }

        protected static void SetAxleTorques(Axle axle, float motorTorque, float brakeTorque)
        {
            axle.left.motorTorque = motorTorque;
            axle.right.motorTorque = motorTorque;
            axle.left.brakeTorque = brakeTorque;
            axle.right.brakeTorque = brakeTorque;
        }

        private static float SuspensionTravel(WheelCollider wheel, WheelHit hit)
        {
            float distance = -wheel.transform.InverseTransformPoint(hit.point).y - wheel.radius;
            return Mathf.Clamp01(distance / wheel.suspensionDistance);
        }

        private static void ApplyWheelPose(WheelCollider wheel, Transform visual)
        {
            if (wheel == null || visual == null) return;
            wheel.GetWorldPose(out Vector3 position, out Quaternion rotation);
            visual.SetPositionAndRotation(position, rotation);
        }
    }
}
