# ADR-0002: Motor de juego — Unity 6.7 LTS en lugar de Unreal Engine 5

- Estado: Aceptada
- Fecha: 2026-12-22
- Reemplaza: la parte de Unreal Engine de la ADR-0001

## Contexto

- El desarrollo se hace en una MacBook Pro 13" M1 (2020) con 16 GB de RAM y macOS.
- En Mac, Unreal Engine 5 no tiene Nanite en M1, el antialiasing TSR rinde peor en Apple Silicon y no se pueden compilar builds de Windows desde macOS.
- El público natural de un simulador de camiones está en Windows/Steam.
- El responsable del proyecto tiene experiencia en backend (Go, Java/Kotlin, TS) y es nuevo en desarrollo de videojuegos.

## Decisión

Usar **Unity 6.7 LTS** (lanzado el 9/12/2026, con dos años de soporte) y **URP** como pipeline de render, programando en **C#**.
El pipeline geográfico en Docker de la ADR-0001 no cambia.

## Alternativas consideradas

- **Unreal Engine 5:** tiene el mejor render y World Partition, pero en M1 queda limitado y requiere una PC con Windows o CI para sacar builds de release.
- **Godot 4:** es liviano y open source, pero está más verde en mundos grandes, terrenos y física de vehículos.

## Consecuencias

**A favor**
- Se desarrolla y se generan builds de Windows desde la Mac (backend Mono).
- Es el ecosistema más maduro de física de vehículos para indies.
- Hay herramientas disponibles para OSM y geodatos (Cesium for Unity).
- C# resulta cercano a Java/Kotlin.

**En contra / a resolver**
- No hay World Partition ni coordenadas de doble precisión: hay que implementar floating origin y streaming con escenas aditivas y Addressables. El CRS de `crs.py` (metros, origen en 37° S / 60° O) se convierte en las coordenadas del mundo de Unity.
- El techo gráfico es menor que el de UE5 (aceptable: el foco es la simulación).
- Unity 7 (previsto para 2027) migra a CoreCLR: hay que evitar depender de comportamiento específico de Mono.
- Los builds IL2CPP de Windows no se pueden hacer desde Mac. Para release puede hacer falta CI con Windows; para desarrollo alcanza con Mono.

## Validaciones pendientes (Fase 0)

1. Rendimiento de URP con terreno y tráfico básico en el M1.
2. Comparar WheelCollider contra NWH/Edy's para camiones pesados.
3. Prueba de floating origin a más de 50 km del origen.
4. Pipeline OSM → splines de ruta → mesh en Unity.
