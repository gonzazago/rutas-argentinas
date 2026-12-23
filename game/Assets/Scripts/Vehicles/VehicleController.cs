using UnityEngine;
using UnityEngine.InputSystem;

namespace RutasArgentinas.Vehicles
{
    /// <summary>
    /// Vehículo manejable (auto, tractor): input, motor, dirección y frenos.
    /// Lo común con el semirremolque (ruedas, suspensión, estabilizadora) está en <see cref="WheeledBody"/>.
    ///
    ///  - Update      → lee el input (una vez por frame dibujado).
    ///  - FixedUpdate → aplica torques (paso fijo, sincronizado con la física).
    ///  - LateUpdate  → (en la base) acomoda los meshes de las ruedas.
    /// </summary>
    public class VehicleController : WheeledBody
    {
        [SerializeField] private Transform _cockpitAnchor;

        private InputAction _throttleAction;
        private InputAction _brakeAction;
        private InputAction _steerAction;
        private InputAction _handbrakeAction;

        private float _throttleInput;
        private float _brakeInput;
        private float _steerInput;
        private bool _handbrakeInput;
        private float _currentSteerAngle;
        private float _wheelbase;

        /// <summary>Si es false, el vehículo ignora el input y queda con freno de mano (estacionado).</summary>
        public bool InputEnabled { get; set; } = true;
        public Transform CockpitAnchor => _cockpitAnchor;
        public float CurrentSteerAngle => _currentSteerAngle;
        /// <summary>Freno de servicio aplicado en este paso, de 0 a 1. Lo usa el semirremolque para frenar a la par.</summary>
        public float AppliedBrake01 { get; private set; }
        /// <summary>Torque de motor total aplicado en este paso (N·m, diagnóstico).</summary>
        public float AppliedMotorTorque { get; private set; }
        public bool HandbrakeActive => _handbrakeInput;
        /// <summary>Aceleración lateral aproximada en g (velocidad × velocidad de giro).</summary>
        public float LateralG => Body != null ? Mathf.Abs(ForwardSpeed * Body.angularVelocity.y) / 9.81f : 0f;

        protected override void Awake()
        {
            base.Awake();
            if (!enabled) return;
            _wheelbase = ComputeWheelbase();
            CreateInputActions();
        }

        private void CreateInputActions()
        {
            _throttleAction = new InputAction("Acelerar", InputActionType.Value);
            _throttleAction.AddBinding("<Keyboard>/w");
            _throttleAction.AddBinding("<Keyboard>/upArrow");
            _throttleAction.AddBinding("<Gamepad>/rightTrigger");

            _brakeAction = new InputAction("Frenar", InputActionType.Value);
            _brakeAction.AddBinding("<Keyboard>/s");
            _brakeAction.AddBinding("<Keyboard>/downArrow");
            _brakeAction.AddBinding("<Gamepad>/leftTrigger");

            _steerAction = new InputAction("Doblar", InputActionType.Value);
            _steerAction.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a")
                .With("Positive", "<Keyboard>/d");
            _steerAction.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftArrow")
                .With("Positive", "<Keyboard>/rightArrow");
            _steerAction.AddBinding("<Gamepad>/leftStick/x");

            _handbrakeAction = new InputAction("FrenoDeMano", InputActionType.Button);
            _handbrakeAction.AddBinding("<Keyboard>/space");
            _handbrakeAction.AddBinding("<Gamepad>/buttonSouth");
        }

        private void OnEnable()
        {
            _throttleAction?.Enable();
            _brakeAction?.Enable();
            _steerAction?.Enable();
            _handbrakeAction?.Enable();
        }

        private void OnDisable()
        {
            _throttleAction?.Disable();
            _brakeAction?.Disable();
            _steerAction?.Disable();
            _handbrakeAction?.Disable();
        }

        private void OnDestroy()
        {
            _throttleAction?.Dispose();
            _brakeAction?.Dispose();
            _steerAction?.Dispose();
            _handbrakeAction?.Dispose();
        }

        private void Update()
        {
            if (!InputEnabled)
            {
                _throttleInput = 0f;
                _brakeInput = 0f;
                _steerInput = 0f;
                _handbrakeInput = true;
                return;
            }

            _throttleInput = Mathf.Clamp01(_throttleAction.ReadValue<float>());
            _brakeInput = Mathf.Clamp01(_brakeAction.ReadValue<float>());
            _steerInput = Mathf.Clamp(_steerAction.ReadValue<float>(), -1f, 1f);
            _handbrakeInput = _handbrakeAction.IsPressed();
        }

        private void FixedUpdate()
        {
            EditorLiveTuning();

            float forwardSpeed = ForwardSpeed;
            float speedFactor = Mathf.Clamp01(SpeedKmh / _spec.maxSpeedKmh);

            // --- Dirección. Ayuda de gameplay: con la geometría de Ackermann, R ≈ distancia entre ejes / tan(ángulo)
            // y la aceleración lateral es v²/R. Despejando, el ángulo máximo para no pasar de maxLateralAccel es
            // atan(distanciaEntreEjes · aMax / v²). A más velocidad, menos ángulo.
            float steerLimit = _spec.maxSteerAngle;
            float absSpeed = Mathf.Abs(forwardSpeed);
            if (_spec.maxLateralAccel > 0f && absSpeed > 1f && _wheelbase > 0.1f)
            {
                float limitDeg = Mathf.Atan(_wheelbase * _spec.maxLateralAccel / (absSpeed * absSpeed)) * Mathf.Rad2Deg;
                steerLimit = Mathf.Min(steerLimit, limitDeg);
            }
            float targetSteer = _steerInput * steerLimit;
            _currentSteerAngle = Mathf.MoveTowards(_currentSteerAngle, targetSteer, _spec.steerSpeed * Time.fixedDeltaTime);

            // --- Motor y freno. "Frenar" estando casi quieto pone marcha atrás.
            float motorTorque = 0f;
            float brakeTorque = 0f;

            if (_throttleInput > 0.01f)
            {
                if (forwardSpeed < -0.5f)
                    brakeTorque = _throttleInput * _spec.maxBrakeTorque;
                else
                    motorTorque = _throttleInput * _spec.maxMotorTorque * (1f - speedFactor);
            }

            if (_brakeInput > 0.01f)
            {
                if (forwardSpeed > 0.5f)
                {
                    brakeTorque = Mathf.Max(brakeTorque, _brakeInput * _spec.maxBrakeTorque);
                }
                else if (_throttleInput <= 0.01f)
                {
                    bool underReverseLimit = -forwardSpeed * 3.6f < _spec.maxReverseSpeedKmh;
                    motorTorque = underReverseLimit ? -_brakeInput * _spec.maxMotorTorque * 0.5f : 0f;
                }
            }

            AppliedBrake01 = _spec.maxBrakeTorque > 0f ? brakeTorque / _spec.maxBrakeTorque : 0f;
            AppliedMotorTorque = motorTorque;

            int motorWheels = CountMotorWheels();
            float torquePerWheel = motorWheels > 0 ? motorTorque / motorWheels : 0f;

            foreach (Axle axle in _axles)
            {
                if (axle.steering)
                {
                    axle.left.steerAngle = _currentSteerAngle;
                    axle.right.steerAngle = _currentSteerAngle;
                }

                // Freno de mano: solo ejes que no doblan.
                float axleBrake = (_handbrakeInput && !axle.steering) ? _spec.maxBrakeTorque * 2f : brakeTorque;
                SetAxleTorques(axle, axle.motor ? torquePerWheel : 0f, axleBrake);
                ApplyAntiRoll(axle);
            }
        }

        private int CountMotorWheels()
        {
            int count = 0;
            foreach (Axle axle in _axles)
            {
                if (axle.motor) count += 2;
            }
            return count;
        }

        /// <summary>Distancia entre el eje que dobla y el promedio de los ejes que no doblan.</summary>
        private float ComputeWheelbase()
        {
            float steerZ = 0f, rearZ = 0f;
            int steerCount = 0, rearCount = 0;
            foreach (Axle axle in _axles)
            {
                if (axle.left == null) continue;
                float z = transform.InverseTransformPoint(axle.left.transform.position).z;
                if (axle.steering) { steerZ += z; steerCount++; }
                else { rearZ += z; rearCount++; }
            }
            if (steerCount == 0 || rearCount == 0) return 0f;
            return Mathf.Abs(steerZ / steerCount - rearZ / rearCount);
        }
    }
}
