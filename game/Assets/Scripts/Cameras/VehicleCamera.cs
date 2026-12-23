using UnityEngine;
using UnityEngine.InputSystem;

namespace RutasArgentinas.Cameras
{
    /// <summary>
    /// Cámara de prueba con dos modos: persecución (tercera persona) y cabina (primera persona).
    /// Corre en LateUpdate para moverse DESPUÉS de que el vehículo se movió en el frame.
    /// Más adelante se reemplaza por Cinemachine.
    /// </summary>
    public class VehicleCamera : MonoBehaviour
    {
        private enum Mode { Chase, Cockpit }

        [SerializeField] private Transform _target;
        [SerializeField] private Transform _cockpitAnchor;

        [Header("Persecución")]
        [SerializeField] private float _distance = 7f;
        [SerializeField] private float _height = 2.5f;
        [SerializeField] private float _lookHeight = 1f;
        [Tooltip("Qué tan rápido alcanza la posición deseada (más alto = más rígida)")]
        [SerializeField] private float _positionSharpness = 6f;
        [SerializeField] private float _rotationSharpness = 10f;

        private Mode _mode = Mode.Chase;
        private InputAction _toggleAction;

        /// <summary>Cambia el vehículo que sigue la cámara.</summary>
        public void SetTarget(Transform target, Transform cockpitAnchor, float distance, float height)
        {
            _target = target;
            _cockpitAnchor = cockpitAnchor;
            _distance = distance;
            _height = height;
            _lookHeight = height * 0.4f;
        }

        private void Awake()
        {
            _toggleAction = new InputAction("CambiarCamara", InputActionType.Button);
            _toggleAction.AddBinding("<Keyboard>/c");
            _toggleAction.AddBinding("<Gamepad>/buttonNorth");
        }

        private void OnEnable() => _toggleAction.Enable();
        private void OnDisable() => _toggleAction.Disable();
        private void OnDestroy() => _toggleAction.Dispose();

        private void Update()
        {
            if (_toggleAction.WasPressedThisFrame() && _cockpitAnchor != null)
            {
                _mode = _mode == Mode.Chase ? Mode.Cockpit : Mode.Chase;
            }
        }

        private void LateUpdate()
        {
            if (_target == null) return;

            if (_mode == Mode.Cockpit && _cockpitAnchor != null)
            {
                transform.SetPositionAndRotation(_cockpitAnchor.position, _cockpitAnchor.rotation);
                return;
            }

            // Detrás del vehículo, usando su "adelante" proyectado al plano horizontal:
            // así la cámara no cabecea con cada pozo ni con la suspensión.
            Vector3 flatForward = Vector3.ProjectOnPlane(_target.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = transform.forward;

            Vector3 desiredPosition = _target.position - flatForward * _distance + Vector3.up * _height;
            Vector3 lookPoint = _target.position + Vector3.up * _lookHeight;
            Quaternion desiredRotation = Quaternion.LookRotation(lookPoint - desiredPosition, Vector3.up);

            // Suavizado independiente del framerate: con 1 - e^(-k·dt) se comporta igual a 30 o a 144 fps.
            float positionBlend = 1f - Mathf.Exp(-_positionSharpness * Time.deltaTime);
            float rotationBlend = 1f - Mathf.Exp(-_rotationSharpness * Time.deltaTime);

            transform.position = Vector3.Lerp(transform.position, desiredPosition, positionBlend);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, rotationBlend);
        }
    }
}
