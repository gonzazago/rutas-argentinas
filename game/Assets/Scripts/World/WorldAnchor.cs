using UnityEngine;

namespace RutasArgentinas.World
{
    /// <summary>
    /// Va en la raíz de cada tile. Guarda la posición del tile en coordenadas de mundo (double) y, al
    /// cargarse, se ubica según el origen flotante vigente. Así un tile que se carga después de varios
    /// recentrados aparece en el lugar correcto.
    /// </summary>
    public class WorldAnchor : MonoBehaviour
    {
        [SerializeField] private double _worldX;
        [SerializeField] private double _worldZ;

        public double WorldX => _worldX;
        public double WorldZ => _worldZ;

        public void SetWorldPosition(double x, double z)
        {
            _worldX = x;
            _worldZ = z;
        }

        private void Awake()
        {
            transform.position = FloatingOrigin.WorldToUnity(_worldX, transform.position.y, _worldZ);
        }
    }
}
