# E04 — Mundo grande: tiles, streaming y floating origin

- Fecha: 2026-12-29
- Fase: 0 (validación técnica)
- Escena principal: `game/Assets/Scenes/Mundo_RN226.unity` (+ una escena por tile en `Scenes/Mundo/e04/`)

## Objetivo

Validar la arquitectura de mundo abierto antes del vertical slice:

1. Terreno partido en tiles alineados a una grilla global, sin costuras.
2. Streaming: carga y descarga de tiles en segundo plano según la posición del vehículo.
3. Floating origin: el mundo vive en coordenadas reales (≈150 km del origen del CRS) sin perder precisión.

## Diseño

**Coordenadas.** Las posiciones verdaderas son coordenadas de mundo en `double` (metros del CRS del juego).
Unity trabaja cerca de (0, 0, 0): `posición de mundo = posición en Unity + origen`. La traza de E04 queda entre
137 y 165 km al este y entre 76 y 100 km al sur del origen del CRS; en float32, a esa distancia la resolución es
de ~1,5 cm.

**Pipeline (`make e04`, `world.py`).**
- Tile (ix, iz) de 4 km: cubre x ∈ [ix·4000, (ix+1)·4000], z ∈ [iz·4000, (iz+1)·4000]. 513 muestras por lado
  (~7,8 m); los vecinos comparten la fila/columna del borde.
- Solo se generan los tiles a menos de 3 km de la ruta: 31 tiles para 36,7 km de traza.
- Normalización de alturas con el rango GLOBAL (si cada tile usara el suyo, los bordes no coincidirían).
- Excavación del corredor con máscara rasterizada (GDAL) para no procesar ~19 M de celdas con geometría exacta.

**Unity.**
- Una escena aditiva por tile: Terrain + tramos de calzada del tile, con `WorldAnchor` (posición de mundo en double).
- `WorldManifest` (ScriptableObject): lista de tiles y sus escenas.
- `WorldStreamer`: carga los tiles a menos de 5 km del vehículo y descarga los que pasan los 7 km (histéresis);
  máximo 2 cargas simultáneas; congela la física de los vehículos hasta que su tile esté cargado.
- `FloatingOrigin`: cuando el vehículo se aleja más de 2 km del centro, desplaza todas las raíces de todas las
  escenas cargadas y llama a `Physics.SyncTransforms()`.
- Terrenos con `allowAutoConnect` para unir el LOD entre vecinos.

## Qué observar

- Que al recorrer la ruta los tiles aparezcan antes de que se vean los bordes (radio de carga suficiente).
- Tirones (stutter) al cargar o descargar un tile.
- Saltos visibles o físicos en el instante del recentrado (contador "recentrados" en el HUD).
- Costuras entre tiles (escalones en el terreno o en la calzada).
- fps y memoria.

## Iteración 1

- Pipeline: OK. 31 tiles, traza de 36,7 km, pendiente máxima 6,0 %, desnivel 47 m.
- **Problema:** no cargó ningún tile y el auto cayó al vacío. El `WorldStreamer` quedó sin manifiesto:
  el importador creaba el `WorldManifest` y después una escena nueva en modo *Single*, que descarga de
  memoria los assets sin uso; la referencia quedó apuntando a un objeto descargado (null para Unity).
- **Solución:** recargar el manifiesto con `AssetDatabase.LoadAssetAtPath` después de crear la escena, y que
  el streamer falle con un error claro si no tiene manifiesto.

## Resultado iteración 2

- Carga inicial con los vehículos congelados hasta tener terreno debajo: OK.
- Streaming: 8 de 31 tiles en memoria, sin cargas trabadas.
- Floating origin: recentrado al pasar los 2 km; la posición de mundo sigue continua y la posición en Unity
  vuelve cerca de (0, 0). Sin saltos visibles según la prueba del responsable del proyecto.
- Costuras entre tiles y tirones al cargar: no se reportaron problemas.

## Conclusión

La arquitectura de mundo abierto queda validada para el vertical slice. Decisión registrada en
[ADR-0004](../adr/0004-mundo-en-tiles.md).

Pendientes que no bloquean: medir el costo de carga de un tile (profiler) y probar el recentrado con el
camión con semi a velocidad.
