using UnityEngine;

namespace RutasArgentinas.Vehicles
{
    /// <summary>
    /// Semirremolque: no tiene motor ni dirección. Frena a la par del tractor (en un camión real,
    /// el circuito de aire del tractor acciona también los frenos del semi). Si no está enganchado,
    /// queda frenado como si tuviera el freno de estacionamiento puesto.
    /// La unión física con el tractor la hace un ConfigurableJoint (la "quinta rueda").
    /// </summary>
    public class TrailerController : WheeledBody
    {
        [SerializeField] private VehicleController _tractor;

        private const float FreeRollingTorque = 0.0001f;

        public VehicleController Tractor => _tractor;
        /// <summary>Freno aplicado en este paso, de 0 a 1 (diagnóstico).</summary>
        public float AppliedBrake01 { get; private set; }

        private ConfigurableJoint _coupling;

        /// <summary>Peso (kg) que el semi apoya sobre la quinta rueda del tractor.</summary>
        public float KingpinLoadKg { get; private set; }

        protected override void Awake()
        {
            _coupling = GetComponent<ConfigurableJoint>();
            if (_tractor == null && _coupling != null && _coupling.connectedBody != null)
            {
                _tractor = _coupling.connectedBody.GetComponent<VehicleController>();
            }

            base.Awake();
            if (enabled && _tractor == null)
            {
                Debug.LogWarning($"[{name}] Semirremolque sin tractor asignado: queda frenado.", this);
            }
        }

        /// <summary>
        /// El semi se apoya en dos lugares: el perno rey (adelante) y su grupo de ejes (atrás).
        /// Por la regla de la palanca respecto del perno rey:
        ///   cargaEjes = masa · (zCM - zPerno) / (zEjes - zPerno),  cargaPerno = masa - cargaEjes.
        /// Los ejes reciben su parte como sprung mass y la carga del perno se le avisa al tractor.
        /// </summary>
        protected override void ApplySprungMasses()
        {
            if (_coupling == null || !TryGetAllAxlesCentroid(out float axlesZ, out int axleCount))
            {
                base.ApplySprungMasses();
                return;
            }

            float mass = Body.mass;
            float kingpinZ = _coupling.anchor.z;
            float comZ = Body.centerOfMass.z;

            float axlesLoad = mass * (comZ - kingpinZ) / (axlesZ - kingpinZ);
            axlesLoad = Mathf.Clamp(axlesLoad, 0.05f * mass, mass);
            KingpinLoadKg = mass - axlesLoad;

            SetAllSprungMass(axlesLoad / (2f * axleCount));

            if (_tractor != null)
            {
                _tractor.SetCouplingLoad(KingpinLoadKg, _coupling.connectedAnchor.z);
            }
        }

        private void FixedUpdate()
        {
            EditorLiveTuning();

            float brake01 = 1f;
            if (_tractor != null)
            {
                brake01 = _tractor.HandbrakeActive ? 1f : _tractor.AppliedBrake01;
            }

            AppliedBrake01 = brake01;
            float brakeTorque = brake01 * _spec.maxBrakeTorque;

            // PhysX activa una fricción "pegajosa" (sticky tire) en los vehículos casi quietos que no tienen
            // torque de motor en ninguna rueda: sirve para que un auto estacionado no se deslice, pero deja al
            // semi clavado y el tractor no lo puede arrastrar. Un torque mínimo (despreciable) lo evita.
            float rollingTorque = brakeTorque > 0f ? 0f : FreeRollingTorque;

            foreach (Axle axle in _axles)
            {
                SetAxleTorques(axle, rollingTorque, brakeTorque);
                ApplyAntiRoll(axle);
            }
        }
    }
}
