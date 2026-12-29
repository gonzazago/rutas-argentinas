# Fase 0 — Cierre y plan de la Fase 1 (vertical slice)

- Fecha: 2026-12-29

## 1. Qué validó la Fase 0

| Riesgo | Experimento / decisión | Resultado |
| --- | --- | --- |
| Motor y entorno de desarrollo en Mac M1 | ADR-0001, ADR-0002 | Unity 6.7 LTS + URP nativo; pipeline geográfico en Docker; `make setup` |
| Física de vehículos livianos | E01 | WheelCollider + controlador propio: manejo aceptable |
| Camión pesado y articulado | E02, ADR-0003 | Tractor 6x4 + semi tri-eje cargado (~38 t) estable; sprung mass por estática y torque mínimo en el semi |
| Datos reales → ruta jugable | E03 | OSM + Copernicus → pipeline → Unity, con terreno excavado bajo la calzada |
| Mundo grande | E04, ADR-0004 | 36,7 km en 31 tiles con streaming y floating origin |

## 2. Arquitectura actual

```
pipeline/ (Python, Docker)                     game/ (Unity 6.7, C#)
  osm.py      traza de la ruta (Overpass,         Scripts/Vehicles   VehicleSpec, WheeledBody,
              grafo + Dijkstra)                                      VehicleController, TrailerController
  dem.py      relieve Copernicus reproyectado     Scripts/Cameras    VehicleCamera, VehicleSwitcher
  road.py     perfil y excavación                 Scripts/World      FloatingOrigin, WorldStreamer,
  world.py    mundo en tiles  ──data/out/──▶                         WorldAnchor, WorldManifest
                                                  Editor/            importadores y sandbox (no van al build)
```

Contratos: coordenadas de mundo en metros del CRS del juego (`crs.py`); tiles de 4 km con 513 muestras;
`world.json` / `road.json` / `tiles/*.r16`.

## 3. Deuda técnica conocida

- Torque en rueda constante: falta motor con curva de torque, caja de cambios y freno motor.
- Input definido en código: pasar a un `.inputactions` para remapear (volante).
- Cámaras propias: evaluar Cinemachine; faltan espejos y mirar alrededor en cabina.
- HUD de depuración con IMGUI: reemplazar por UI real en el vertical slice.
- Calzada como cinta simple: sin banquinas, señalización ni cruces.
- Atribución de Copernicus: verificar la redacción exacta contra la licencia antes de distribuir.
- Sin tests automáticos del lado de Unity (Test Framework instalable).

## 4. Fase 1 — vertical slice

**Objetivo:** una experiencia chica pero representativa: manejar el camión con semi por la RN 226 en la zona
de Balcarce y que se sienta un viaje por una ruta argentina. Se valida la *experiencia de manejo*.

Requisitos del proyecto para el slice: un vehículo, un tramo realista, entorno chico, cámara en primera y
tercera persona, física básica, tráfico básico, ciclo día/noche, navegación simple.

### Hitos (en orden; cada uno se cierra jugándolo antes de seguir)

| Hito | Contenido | Por qué en este orden |
| --- | --- | --- |
| **S1. Tren motriz** | Motor con curva de torque y RPM, caja automática (después manual), freno motor, embrague simplificado, tacómetro | Es el corazón de la sensación de manejar un camión; hoy es la mayor deuda |
| **S2. Cabina y cámaras** | Primera persona con mirar alrededor, espejos retrovisores, tercera persona orbitable (Cinemachine) | Requisito del slice; los espejos son clave con semi |
| **S3. Entorno mínimo de ruta** | Banquinas, pintura de carriles real, mojones de kilómetro, alambrados y postes, texturas por pendiente | Sin referencias al costado no se percibe la velocidad ni el lugar |
| **S4. Tráfico básico** | Autos y camiones IA por carril en ambos sentidos, distancia de seguimiento, aparición y desaparición alrededor del jugador, compatibles con el recentrado | Una ruta vacía no se siente real |
| **S5. Día y noche** | Ciclo solar, iluminación, faros y luces de posición | Requisito del slice; los viajes largos cruzan la noche |
| **S6. Navegación simple** | Viaje Tandil→Balcarce (o el tramo disponible), progreso en km, cartel de destino, indicador de rumbo | Le da propósito al recorrido |
| **S7. Cierre del slice** | UI real (velocímetro, tacómetro, marcha), medición de rendimiento, build de Windows, prueba completa | Valida que el slice es jugable de punta a punta |

### Fuera del slice (fases siguientes)

Economía, contratos de carga, combustible, mantenimiento, daños, clima, peatones, más ciudades y rutas,
colectivo y viajero como roles jugables.
