using UnityEngine;
using UnityEngine.SceneManagement;

namespace RutasArgentinas.World
{
    /// <summary>
    /// Floating origin: mantiene al jugador cerca de (0, 0, 0) en coordenadas de Unity.
    ///
    /// Unity usa float de 32 bits (~7 dígitos significativos). A 150 km del origen la resolución cae a
    /// ~1,5 cm y la física, la cámara y las sombras empiezan a temblar. Las posiciones "verdaderas" se
    /// llevan en double (coordenadas de mundo, metros del CRS del juego), y cuando el foco se aleja más
    /// de <see cref="_threshold"/> se desplaza TODO el contenido cargado para recentrarlo.
    ///
    ///   posición de mundo = posición en Unity + Origin
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class FloatingOrigin : MonoBehaviour
    {
        [Tooltip("Origen inicial en coordenadas de mundo (m). Lo completa el importador con el punto de inicio")]
        [SerializeField] private double _initialOriginX;
        [SerializeField] private double _initialOriginZ;
        [Tooltip("Distancia al centro (m) a partir de la cual se recentra el mundo")]
        [SerializeField] private float _threshold = 2000f;
        [SerializeField] private Transform _focus;

        public static double OriginX { get; private set; }
        public static double OriginZ { get; private set; }
        public static int ShiftCount { get; private set; }

        /// <summary>Con "Enter Play Mode" rápido (sin recarga de dominio) los estáticos sobreviven entre Plays.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OriginX = 0;
            OriginZ = 0;
            ShiftCount = 0;
        }

        public static Vector3 WorldToUnity(double worldX, float y, double worldZ) =>
            new Vector3((float)(worldX - OriginX), y, (float)(worldZ - OriginZ));

        public static void UnityToWorld(Vector3 position, out double worldX, out double worldZ)
        {
            worldX = position.x + OriginX;
            worldZ = position.z + OriginZ;
        }

        public void SetFocus(Transform focus) => _focus = focus;

        private void Awake()
        {
            OriginX = _initialOriginX;
            OriginZ = _initialOriginZ;
            ShiftCount = 0;
        }

        private void LateUpdate()
        {
            if (_focus == null) return;

            Vector3 p = _focus.position;
            if (p.x * p.x + p.z * p.z < _threshold * _threshold) return;

            // Se desplaza solo en el plano horizontal: la altura no tiene problemas de precisión.
            Vector3 shift = new Vector3(p.x, 0f, p.z);
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    root.transform.position -= shift;
                }
            }

            OriginX += shift.x;
            OriginZ += shift.z;
            ShiftCount++;

            // Los cuerpos físicos se movieron por Transform: hay que avisarle al motor de física.
            Physics.SyncTransforms();
        }
    }
}
