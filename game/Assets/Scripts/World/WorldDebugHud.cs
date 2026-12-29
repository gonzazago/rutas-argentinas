using UnityEngine;
using RutasArgentinas.Cameras;

namespace RutasArgentinas.World
{
    /// <summary>HUD de depuración del mundo: posición real, origen flotante y estado del streaming.</summary>
    [RequireComponent(typeof(WorldStreamer))]
    public class WorldDebugHud : MonoBehaviour
    {
        private WorldStreamer _streamer;
        private GUIStyle _style;

        private void Awake() => _streamer = GetComponent<WorldStreamer>();

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 22, normal = { textColor = Color.white } };

            Transform focus = VehicleSwitcher.Active != null ? VehicleSwitcher.Active.transform : null;
            string position = "";
            if (focus != null)
            {
                FloatingOrigin.UnityToWorld(focus.position, out double wx, out double wz);
                Vector3 p = focus.position;
                position = $"mundo ({wx / 1000:0.000}, {wz / 1000:0.000}) km · en Unity ({p.x:0}, {p.z:0}) m · ";
            }

            string status = _streamer.InitialLoadDone ? "" : "CARGANDO TERRENO… · ";
            GUI.Label(new Rect(20, 110, 1600, 30),
                $"{status}{position}recentrados {FloatingOrigin.ShiftCount} · " +
                $"tiles cargados {_streamer.LoadedCount}/{_streamer.TotalTiles} (cargando {_streamer.LoadsInFlight})", _style);
        }
    }
}
