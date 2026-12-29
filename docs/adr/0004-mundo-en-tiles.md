# ADR-0004: Mundo abierto — tiles de 4 km en escenas aditivas + floating origin

- Estado: Aceptada
- Fecha: 2026-12-29

## Contexto

El mundo del juego cubre regiones de la provincia de Buenos Aires: cientos de kilómetros. Unity no tiene
World Partition ni coordenadas de doble precisión (ver ADR-0002), y a ~150 km del origen el float de 32 bits
pierde precisión (~1,5 cm). El experimento E04 probó 36,7 km de la RN 226 en 31 tiles.

## Decisión

- **Coordenadas de mundo** en `double`: metros del CRS del juego (`pipeline/src/rutas_pipeline/crs.py`).
  Es la única fuente de verdad de posición entre el pipeline y Unity.
- **Tiles cuadrados de 4 km** alineados a una grilla global (el tile (ix, iz) cubre [ix·4000, (ix+1)·4000]),
  con 513 muestras por lado y bordes compartidos. Se generan solo cerca de las rutas.
- **Una escena aditiva por tile**, con `WorldAnchor` en la raíz; índice en `WorldManifest`.
- **`WorldStreamer`**: carga a 5 km, descarga a 7 km, máximo 2 cargas simultáneas.
- **`FloatingOrigin`**: recentrado al pasar los 2 km del centro, desplazando las raíces de todas las escenas.
- El pipeline genera los tiles y el importador de Unity crea las escenas: ningún tile se edita a mano.

## Consecuencias

- Positivas: el mundo puede crecer sin cargar todo en memoria; los tiles de corridas distintas encajan;
  todo es reproducible desde los datos.
- Negativas: cualquier objeto que se mueva por el mundo (tráfico, partículas, sistemas propios) tiene que
  tolerar el recentrado; todo lo que se coloque en el mundo tiene que guardarse en coordenadas de mundo.
- Más adelante: Addressables en lugar de la lista de escenas del build, cuando el número de tiles crezca;
  niveles de detalle para tiles lejanos (horizonte).
