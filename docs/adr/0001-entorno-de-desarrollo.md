# ADR-0001: Entorno de desarrollo — Docker para el pipeline, motor nativo

- Estado: Aceptada. La elección de Unreal Engine fue reemplazada por Unity 6.7 LTS en la [ADR-0002](0002-motor-unity.md); la decisión de Docker para el pipeline y motor nativo en la Mac sigue vigente.
- Fecha: 2026-11-20

## Contexto

Queremos instalar dependencias con Docker para que el entorno sea reproducible.
La máquina de desarrollo es una Mac con Apple Silicon (arm64).

El proyecto tiene dos tipos de trabajo:

1. Un pipeline batch de datos geográficos (OSM, DEM, proyecciones) con dependencias nativas pesadas: GDAL, PROJ, osmium.
2. El juego en Unreal Engine 5.8: editor gráfico, compilación C++, render con GPU.

Epic publica imágenes Docker de Unreal, pero:

- El soporte oficial de contenedores sigue en beta.
- Solo hay imágenes de desarrollo Linux, no Windows.
- La aceleración por GPU de esas imágenes es solo NVIDIA.
- Descargarlas requiere vincular la cuenta de GitHub con Epic.

Están pensadas para CI y builds en la nube, no para editar un mundo con el editor en una Mac.

## Decisión

- **Pipeline geográfico en Docker.** Imagen `python:3.12-slim-bookworm` (multi-arquitectura, nativa en arm64) con GDAL, PROJ y osmium-tool desde apt, y librerías Python por pip. El código se monta como volumen. Se maneja con `make`.
- **Unreal Engine 5.8 nativo en macOS**, instalado con el Epic Games Launcher, con Xcode 26.1.1.
- El contrato entre ambos mundos son **archivos en `data/out/`** (heightmaps, JSON de splines y POIs). Unreal no depende de Docker para abrir el proyecto.

## Consecuencias

- Positivas: el pipeline corre igual en cualquier máquina o en CI; la Mac no se llena de dependencias GIS.
- Negativas: Unreal no queda "dockerizado"; su versión se fija documentándola (README) y no por imagen.
- Riesgo: macOS es plataforma secundaria para Unreal. Hay reportes en los foros de Epic de crashes de UE 5.8 con combinaciones específicas de macOS 26 y Xcode. Si el rendimiento o la estabilidad en la Mac bloquean el vertical slice, evaluar una PC Windows con GPU dedicada. El pipeline en Docker no cambia con esa decisión.
- Más adelante: las imágenes oficiales de Unreal sí pueden servir para CI (compilar y empaquetar en un servidor Linux).

## Alternativas descartadas

- Unreal dentro de Docker para el día a día: sin GPU usable en Mac, editor sin ventana nativa.
- Instalar GDAL/PROJ con Homebrew: funciona, pero no es reproducible ni portable a CI.
