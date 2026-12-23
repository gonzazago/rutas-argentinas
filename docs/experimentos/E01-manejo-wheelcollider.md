# E01 — Manejo básico con WheelCollider

- Fecha: 2026-12-23
- Fase: 0 (validación técnica)
- Escena: `game/Assets/Scenes/Sandbox_Manejo.unity`

## Objetivo

Validar que el WheelCollider nativo de Unity da una base de manejo aceptable en la MacBook M1,
antes de evaluar assets pagos (NWH, Edy's).

## Montaje

- Piso de 1 km x 1 km con postes de referencia cada 50 m.
- Auto de 1500 kg, tracción trasera, dirección delantera, 4 WheelColliders.
- Controlador propio (`VehicleController`): input en `Update`, torques en `FixedUpdate`,
  ruedas visuales en `LateUpdate`. Ángulo de dirección que baja con la velocidad.
- Cámara propia de persecución y de cabina (`VehicleCamera`), con tecla C para cambiar.
- Se genera con el menú *Rutas Argentinas → Sandbox → Crear escenario de manejo*.

## Resultado

- Sensación de manejo: **aceptable** según la prueba del responsable del proyecto.
- Fixed Timestep: se probó con 0.02 s (valor por defecto). Pendiente comparar con 0.01 s.
- Rendimiento en M1 (fps): **no medido**.

## Conclusiones y próximos pasos

- El WheelCollider alcanza como base para seguir iterando con un auto liviano.
- Falta lo importante para este juego: validar un **vehículo pesado** (camión de varios ejes),
  donde el WheelCollider suele tener más problemas (vuelcos, oscilaciones de suspensión, falta de tracción). Ver E02.
