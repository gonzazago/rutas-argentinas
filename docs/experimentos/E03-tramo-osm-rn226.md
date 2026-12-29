# E03 — Tramo real desde OpenStreetMap: RN 226 en las sierras de Balcarce

- Fecha: 2026-12-23
- Fase: 0 (validación técnica)
- Escena: `game/Assets/Scenes/Tramo_RN226.unity` (generada por el importador)

## Objetivo

Validar el pipeline geográfico de punta a punta: datos reales → terreno y calzada en Unity →
manejar el camión con semi por una ruta argentina con curvas y pendientes.

## Fuentes y licencias

| Dato | Fuente | Licencia |
| --- | --- | --- |
| Traza de la ruta | OpenStreetMap, relación 1773880 (Ruta Nacional 226), vía Overpass | ODbL, con atribución |
| Elevación | Copernicus DEM GLO-30, tile público en AWS (`copernicus-dem-30m`) | Licencia Copernicus gratuita; aviso obligatorio por datos modificados |

El texto de atribución se genera en `data/out/e03/ATTRIBUTION.md`. **Pendiente:** confirmar la redacción exacta
del aviso contra el PDF de la licencia Copernicus WorldDEM-30 antes de cualquier distribución.

## Pipeline (`make e03`)

1. DEM: `gdalwarp` lee por `/vsicurl/` solo la ventana necesaria del COG remoto y la reproyecta al CRS
   del juego (`crs.py`) en una grilla de 2049 x 2049 muestras sobre 16 km (~7,8 m entre muestras).
2. OSM: ways de la relación dentro del bbox → unión de tramos contiguos → línea más larga.
3. Perfil: remuestreo cada 5 m, altura bilineal del DEM, suavizado con ventana de 120 m.
4. Terreno: excavación a la altura de la calzada (plano hasta 9,65 m del eje, transición de 40 m).
5. Exportación: `heightmap.r16`, `terrain.json`, `road.json`, `ATTRIBUTION.md` en `data/out/e03/`.

Coordenadas locales con origen en el centro del tramo (−37,82, −58,32): el terreno va de −8 km a +8 km.
Con float de 32 bits, a 8 km la precisión es de ~1 mm: todavía no hace falta floating origin.

## Importador Unity

Menú *Rutas Argentinas → Geo → Importar tramo E03*: crea una escena nueva con Terrain (TerrainData como asset),
calzada como malla tipo cinta con MeshCollider, línea central, y el camión con semi en el carril derecho.

## Qué observar

- ¿La traza coincide con la ruta real? (Comparar con el mapa de OSM.)
- ¿El terreno atraviesa la calzada en algún punto?
- Comportamiento del camión con semi en subidas y bajadas.
- fps con un terreno de 16 km.

## Iteración 1 — pipeline

- DEM: OK. La zona va de 93 m a 359 m.
- Overpass: la instancia principal respondió 502 de forma repetida. Se agregaron reintentos con espera
  creciente y servidores espejo; funcionó con el segundo.
- **Problema:** la traza salió de 3,5 km. En la zona hay tramos de autovía (dos calzadas) y ramas de
  distribuidores (`trunk_link`), y unir ways contiguos (`linemerge`) corta la línea en cada bifurcación.
- **Solución:** la traza se resuelve como grafo: nodos OSM como vértices, segmentos como aristas con su
  largo, sin ramas `*_link`; se toman los dos extremos más alejados y el camino más corto entre ellos
  (Dijkstra). Recorrido continuo disponible: 36,6 km; dentro del terreno de 16 km: **11,8 km**,
  pendiente máxima 5,8 % (perfil suavizado), desnivel 25 m.

Observación: la ruta va por los valles; el relieve fuerte (hasta 359 m) queda a los costados.
Para cubrir los 36 km haría falta un terreno de ~28 km de lado o varios tiles.

## Resultado en Unity

- Importación OK: escena `Tramo_RN226` con terreno de 16 km, calzada con línea central y vehículos.
- La calzada se ve correctamente sobre el terreno; el camión con semi la recorre (las salidas al pasto
  fueron de manejo, no de geometría).
- Pendiente: medir fps en el tramo y revisar puntos donde el LOD del terreno pueda tapar la calzada.

## Conclusión

El pipeline geográfico funciona de punta a punta: OSM + Copernicus → Docker → Unity → jugable.
La calidad visual del terreno (texturas por pendiente, usos del suelo, vegetación) queda para la Fase 2.

Riesgos técnicos que quedan para la Fase 0: terreno en tiles con streaming, floating origin y rendimiento
con terreno grande.
