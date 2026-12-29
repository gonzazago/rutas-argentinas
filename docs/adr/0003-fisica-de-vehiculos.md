# ADR-0003: Física de vehículos — WheelCollider nativo de Unity

- Estado: Aceptada
- Fecha: 2026-12-23

## Contexto

El juego necesita simular autos, colectivos y, sobre todo, camiones articulados (tractor + semirremolque)
con un manejo creíble. Las opciones eran el WheelCollider nativo de Unity (PhysX) o un asset pago
especializado (NWH Vehicle Physics, Edy's Vehicle Physics).

Los experimentos E01 y E02 (`docs/experimentos/`) probaron un auto de 1,5 t, un tractor 6x4 de 8,5 t
y un semirremolque tri-eje cargado (conjunto de ~38,5 t), con curvas, frenadas y tijeretazo.

## Decisión

Usar el **WheelCollider nativo** con una capa propia:

- `VehicleSpec` (ScriptableObject) con todos los parámetros de cada tipo de vehículo.
- `WheeledBody` como base común: masa, centro de masa con carga útil, suspensión, barra estabilizadora
  y **sprung mass calculada por estática** (necesaria con enganches).
- `VehicleController` (motor, dirección, frenos, input) y `TrailerController` (frenos a la par del tractor,
  torque mínimo para evitar la fricción "pegajosa" de PhysX).
- Quinta rueda modelada con `ConfigurableJoint`.
- Límite de dirección por aceleración lateral como **ayuda de gameplay** configurable.

## Consecuencias

- Positivas: sin dependencia ni costo de un asset externo; control total del modelo; el código queda
  entendido y documentado por el equipo.
- Negativas: hay que construir a mano lo que un asset trae resuelto (caja de cambios, curva de motor,
  diferencial, sonido de motor, daños).
- Trampas conocidas del WheelCollider que el código ya resuelve: reparto de carga con enganches y
  fricción "pegajosa" en vehículos sin motor.
- Revisar esta decisión si la caja de cambios, el manejo con volante o el rendimiento con tráfico
  muestran límites del modelo.
