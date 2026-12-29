using System;
using UnityEngine;

namespace RutasArgentinas.World
{
    /// <summary>Índice del mundo en tiles: qué tiles existen, dónde están y qué escena carga cada uno.</summary>
    [CreateAssetMenu(menuName = "Rutas Argentinas/Mundo/Manifiesto", fileName = "WorldManifest")]
    public class WorldManifest : ScriptableObject
    {
        [Serializable]
        public struct Tile
        {
            public int ix;
            public int iz;
            [Tooltip("Ruta de la escena del tile (tiene que estar en la lista de escenas del build)")]
            public string scenePath;
        }

        [Tooltip("Lado del tile (m). El tile (ix, iz) cubre x ∈ [ix·T, (ix+1)·T], z ∈ [iz·T, (iz+1)·T] en coordenadas de mundo")]
        public float tileSize = 4000f;
        public Tile[] tiles = Array.Empty<Tile>();
    }
}
