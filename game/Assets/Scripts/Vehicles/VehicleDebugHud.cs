using UnityEngine;

namespace RutasArgentinas.Vehicles
{
    /// <summary>HUD de depuración mínimo (IMGUI). Solo para la Fase 0: después se reemplaza por UI real.</summary>
    [RequireComponent(typeof(VehicleController))]
    public class VehicleDebugHud : MonoBehaviour
    {
        private VehicleController _vehicle;
        private TrailerController _trailer;
        private GUIStyle _style;
        private float _smoothedFps;

        private void Awake() => _vehicle = GetComponent<VehicleController>();

        private void Start()
        {
            foreach (TrailerController t in FindObjectsByType<TrailerController>())
            {
                if (t.Tractor == _vehicle) _trailer = t;
            }
        }

        private void Update()
        {
            float fps = 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            _smoothedFps = Mathf.Lerp(_smoothedFps, fps, 0.05f);
        }

        private void OnGUI()
        {
            if (!_vehicle.InputEnabled || _vehicle.Spec == null) return;

            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 22, normal = { textColor = Color.white } };
            float totalTons = (_vehicle.Spec.TotalMassKg + (_trailer != null ? _trailer.Spec.TotalMassKg : 0f)) / 1000f;
            string trailerInfo = _trailer != null ? " + semi" : "";
            string header = $"{_vehicle.Spec.displayName}{trailerInfo} · {totalTons:0.#} t · " +
                            $"{_vehicle.SpeedKmh:0} km/h · dirección {_vehicle.CurrentSteerAngle:0.0}° · lateral {_vehicle.LateralG:0.00} g · {_smoothedFps:0} fps";
            GUI.Label(new Rect(20, 20, 1400, 30), header, _style);
            string diag = $"motor {_vehicle.AppliedMotorTorque:0} N·m · freno {_vehicle.AppliedBrake01:P0} · " +
                          $"ruedas en piso {_vehicle.GroundedWheelCount}/{_vehicle.WheelCount}";
            if (_trailer != null)
            {
                diag += $" · semi: freno {_trailer.AppliedBrake01:P0}, ruedas en piso {_trailer.GroundedWheelCount}/{_trailer.WheelCount}" +
                        $", perno rey {_trailer.KingpinLoadKg / 1000f:0.0} t";
            }
            GUI.Label(new Rect(20, 80, 1400, 30), diag, _style);
            GUI.Label(new Rect(20, 50, 1400, 30),
                "W/S: acelerar/frenar · A/D: doblar · Espacio: freno de mano · C: cámara · Tab: cambiar vehículo", _style);
        }
    }
}
