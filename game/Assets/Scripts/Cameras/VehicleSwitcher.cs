using System.Linq;
using RutasArgentinas.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RutasArgentinas.Cameras
{
    /// <summary>
    /// Herramienta de prueba: con Tab cambia qué vehículo de la escena maneja el jugador.
    /// Solo el vehículo activo recibe input; los demás quedan con freno de mano.
    /// </summary>
    [RequireComponent(typeof(VehicleCamera))]
    public class VehicleSwitcher : MonoBehaviour
    {
        private VehicleCamera _camera;
        private VehicleController[] _vehicles = new VehicleController[0];
        private int _activeIndex;
        private InputAction _nextAction;

        private void Awake()
        {
            _camera = GetComponent<VehicleCamera>();
            _nextAction = new InputAction("SiguienteVehiculo", InputActionType.Button);
            _nextAction.AddBinding("<Keyboard>/tab");
            _nextAction.AddBinding("<Gamepad>/rightShoulder");
        }

        private void OnEnable() => _nextAction.Enable();
        private void OnDisable() => _nextAction.Disable();
        private void OnDestroy() => _nextAction.Dispose();

        private void Start()
        {
            _vehicles = FindObjectsByType<VehicleController>()
                .OrderBy(v => v.name)
                .ToArray();
            Activate(0);
        }

        private void Update()
        {
            if (_vehicles.Length > 1 && _nextAction.WasPressedThisFrame())
            {
                Activate((_activeIndex + 1) % _vehicles.Length);
            }
        }

        private void Activate(int index)
        {
            if (_vehicles.Length == 0) return;
            _activeIndex = index;

            for (int i = 0; i < _vehicles.Length; i++)
            {
                _vehicles[i].InputEnabled = i == _activeIndex;
            }

            VehicleController active = _vehicles[_activeIndex];
            VehicleSpec spec = active.Spec;
            _camera.SetTarget(active.transform, active.CockpitAnchor,
                spec != null ? spec.chaseDistance : 7f,
                spec != null ? spec.chaseHeight : 2.5f);
        }
    }
}
