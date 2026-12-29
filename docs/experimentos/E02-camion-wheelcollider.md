# E02 — Camión pesado con WheelCollider

- Fecha: 2026-12-23
- Fase: 0 (validación técnica)
- Escena: `game/Assets/Scenes/Sandbox_Manejo.unity`
- Specs: `game/Assets/Data/Vehicles/Camion_Prueba.asset`, `Auto_Prueba.asset`

## Objetivo

Validar si el WheelCollider nativo sirve para un vehículo pesado de varios ejes, que es el caso
central del juego, o si hace falta un asset de física de vehículos (NWH, Edy's).

## Montaje

- Parámetros de manejo extraídos a un ScriptableObject (`VehicleSpec`), compartible y tuneable en Play.
- Tractor 6x4 sin semirremolque: 8,5 t, eje delantero direccional, dos ejes traseros motrices,
  ruedas de 0,52 m de radio, suspensión dimensionada para ~1400 kg por rueda.
- Selector de vehículo con Tab para comparar auto y camión en la misma escena.

## Iteración 1 — resultado

- Arranque: se siente pesado (esperable con 8,5 t y ~1 m/s² de aceleración).
- **Problema: vuelca al doblar a 30 km/h.**

Causas identificadas:

1. Centro de masa calculado por Unity a partir de los colliders (densidad uniforme): la cabina,
   que es la caja más grande y la más alta, lo subía muy por encima de lo real.
2. `forceAppPointDistance` bajo (0,1 m): la fuerza lateral del neumático se aplicaba casi en el piso,
   con mucha palanca respecto del centro de masa.
3. La dirección permitía unos 25° a 30 km/h: radio de unos 10 m, casi 0,7 g laterales.

## Iteración 2 — cambios

| Cambio | Tipo |
| --- | --- |
| Centro de masa explícito a ~1,1 m del piso | Realismo |
| Barra estabilizadora por eje (`antiRollStiffness`) | Realismo |
| `forceAppPointDistance` 0,6 m (camión) / 0,3 m (auto) | Ajuste del modelo de rueda |
| Límite de dirección por aceleración lateral: `atan(distanciaEntreEjes · aMax / v²)`, 3,5 m/s² en el camión y 8 m/s² en el auto | **Ayuda de gameplay** (configurable, 0 = desactivada) |

Resultado iteración 2: **mejoró bastante**; el tractor solo ya no vuelca en curvas normales.

## Iteración 3 — tractor + semirremolque

El tractor solo ("bobtail") no es el caso representativo. Se agrega un semirremolque tri-eje
enganchado, que es la configuración típica de larga distancia en Argentina.

- Semirremolque: 7 t vacío + 23 t de carga (centro de masa de la carga sobre la plataforma).
  Conjunto completo: ~38,5 t.
- Quinta rueda modelada con `ConfigurableJoint`: posición bloqueada, articulación horizontal ±85°,
  cabeceo ±15°, rolido ±5°. Sin colisión entre tractor y semi.
- `solverIterations = 20` en ambos cuerpos por la diferencia de masas.
- El semi frena a la par del tractor (freno de servicio y de estacionamiento).
- Código común extraído a `WheeledBody` (base de `VehicleController` y `TrailerController`).
- Torque del tractor subido a 12 000 N·m: sin caja de cambios, es un compromiso entre el tractor
  solo (~2,7 m/s²) y el conjunto cargado (~0,6 m/s²).

Qué observar: estabilidad del enganche (vibraciones, estiramiento), arrastre del semi por
adentro de la curva, vuelco del semi cargado, distancia de frenado, tijeretazo en frenadas en curva.

Resultado iteración 3: *pendiente de prueba.*


### Iteración 3 — problema encontrado

Con el semi enganchado, el tractor aplica el torque completo pero no se mueve; sin el joint, el tractor anda.

Causa: el modelo de **masa suspendida** del WheelCollider. Cada rueda asume que sostiene una porción
fija del peso, y Unity la calcula suponiendo que el vehículo se apoya solo en sus propias ruedas.
Con el enganche eso es falso:

- El tractor no sabe que tiene ~13 t extra del perno rey sobre los ejes traseros: la suspensión hace
  tope y las ruedas motrices pierden contacto.
- El semi tiene el centro de masa delante de todas sus ruedas (lo sostiene el perno rey) y Unity
  reparte mal su peso.

Solución: sprung mass calculada a mano por estática (`WheelCollider.sprungMass` es asignable).

- Semi: palanca entre perno rey y grupo de ejes → carga en ejes y carga en el perno.
- Tractor: su peso + la carga del perno, repartidos entre eje delantero y traseros.
- El semi le informa al tractor la carga del perno (`SetCouplingLoad`).

Resultado: las 12 ruedas tocan el piso y el perno rey carga 13 t (coincide con el cálculo),
pero el conjunto **sigue sin moverse**. Con 60 000 N·m el tractor levanta el eje delantero:
empuja contra un semi que no se deja arrastrar.

### Iteración 3 — segunda causa: fricción "pegajosa" de PhysX

PhysX trata cada Rigidbody con WheelColliders como un vehículo. Si está casi quieto y ninguna rueda
tiene torque de motor, activa una fricción "pegajosa" (*sticky tire*) para que no se deslice
estacionado. El semi no tiene motor: queda siempre en ese modo y no rueda.

Solución: torque mínimo (0,0001 N·m) en las ruedas del semi cuando no está frenando.

También: materiales de color por vehículo y marca blanca en las ruedas, para ver si giran o patinan.

Resultado: **el conjunto tractor + semi cargado arranca y se mueve.**

## Aprendizajes de la iteración 3

- El WheelCollider sirve para conjuntos articulados, pero hay que asumir dos cosas a mano:
  la distribución de carga (sprung mass) cuando hay enganches, y el torque mínimo en vehículos sin motor.
- Ninguno de los dos problemas se veía en el armado: aparecieron recién al simular. Medir con el HUD
  de diagnóstico (torque, frenos, ruedas en piso, carga en el perno) fue lo que permitió aislarlos.

## Resultado final

Pruebas de curvas (semi cargado y vacío), frenada en recta y frenada en curva: **positivas**,
según la prueba del responsable del proyecto. Todo con Fixed Timestep de 0,02 s (el valor por defecto).

## Conclusión

El WheelCollider nativo alcanza para la Fase 0 y el vertical slice, incluyendo el conjunto
tractor + semirremolque. No se evalúan assets pagos (NWH, Edy's) por ahora. Decisión registrada
en [ADR-0003](../adr/0003-fisica-de-vehiculos.md).

Pendientes que no bloquean:

- Caja de cambios y curva de torque del motor (hoy el torque en rueda es constante).
- Medición de fps con tráfico y terreno real.
- Comparar Fixed Timestep 0,02 contra 0,01 si aparecen inestabilidades.
