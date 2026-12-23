# Rutas Argentinas

Simulador de manejo por rutas argentinas (camión, colectivo de larga distancia, viajero).
Fase actual: **0 — research y validación técnica**. Ver el research en el Project de Claude.

- **Motor:** Unity 6.7 LTS + URP, C# ([ADR-0002](docs/adr/0002-motor-unity.md))
- **Máquina de desarrollo:** MacBook Pro M1, 16 GB, macOS
- **Plataforma de release:** Windows (Steam), con builds generados desde la Mac

## Cómo está armado el entorno

Hay dos mundos con reglas distintas:

| Parte | Dónde corre | Por qué |
| --- | --- | --- |
| Pipeline geográfico (OSM, DEM, proyecciones) | **Docker** | Dependencias GIS pesadas (GDAL, PROJ, osmium) que conviene aislar y versionar. Reproducible en cualquier máquina |
| Unity 6.7 LTS (editor y juego) | **Nativo en la Mac** | El editor necesita GPU (Metal) y ventana nativa |

El contrato entre los dos son **archivos en `data/out/`** (heightmaps, JSON de splines y POIs).
Ver `docs/adr/0001-entorno-de-desarrollo.md`.

## Configuración en la Mac (Apple Silicon)

### Setup automático

Con Homebrew instalado:

```bash
make setup                                  # Rider + OrbStack
make setup IDE=vscode DOCKER=docker-desktop # otras opciones
make setup UNITY_VERSION=6000.7.xf1         # además instala el Editor por CLI de Unity Hub
```

`scripts/setup-mac.sh` instala git, git-lfs, Docker/OrbStack, el editor de código y Unity Hub. También
configura UnityYAMLMerge y, si Docker está corriendo, construye y prueba el pipeline. Se puede correr
varias veces sin problema. Al final lista los pasos que quedan manuales (iniciar sesión en Unity,
activar la licencia, crear el proyecto). Los pasos de abajo describen lo mismo a mano.


### 1. Herramientas base

```bash
brew install git git-lfs
git lfs install          # una vez por máquina
```

Instalá también **Docker Desktop** u **OrbStack** (es más liviano en el M1).

**Por qué Git LFS:** un juego versiona binarios pesados (modelos, texturas, audio, terrenos). En git
común, cada versión infla el historial para siempre. LFS guarda en el repo solo un puntero. Qué
extensiones van por LFS está definido en `.gitattributes`.

### 2. Unity Hub y el Editor

1. Instalá **Unity Hub**: `brew install --cask unity-hub` o desde unity.com/download.
2. Iniciá sesión con tu Unity ID y activá una licencia **Personal**.
3. En **Installs → Install Editor**, elegí **Unity 6.7 LTS** (6000.7.x), la versión **Apple Silicon**.
4. Módulos: **Windows Build Support (Mono)**, para generar el `.exe` desde la Mac. Visual Studio for Mac no: está discontinuado.

### 3. Editor de código

- **JetBrains Rider** (gratis para uso no comercial): la mejor integración con Unity. Recomendado.
- **VS Code** con la extensión **Unity** de Microsoft. Necesita el SDK de .NET: `brew install --cask dotnet-sdk`.

En Unity: *Settings → External Tools → External Script Editor* → elegir el editor → **Regenerate project files**.

### 4. Crear el proyecto Unity (una sola vez)

1. En Unity Hub: **New project** → plantilla **Universal 3D** (URP).
2. **Project name:** `game`. **Location:** la raíz de este repo. Hub crea la carpeta `game/`.
3. En **Edit → Project Settings → Editor**, revisá:
   - *Version Control → Mode*: **Visible Meta Files**
   - *Asset Serialization → Mode*: **Force Text**
4. Hacé commit de `game/Assets/`, `game/Packages/` y `game/ProjectSettings/`. El resto queda fuera por `.gitignore`.

**Qué son los `.meta`:** Unity le asigna a cada asset un GUID y lo guarda en un `.meta` al lado del
archivo. Las escenas y los prefabs referencian assets por GUID, no por ruta. Si se pierde un `.meta`,
se rompen todas las referencias a ese asset. Regla: mover y renombrar siempre desde el Editor, nunca desde Finder.

**Qué es `game/Library/`:** una caché que Unity regenera con los assets ya importados. Pesa varios GB,
no se versiona y se puede borrar si algo se corrompe (el próximo arranque reimporta todo).

### 5. Paquetes iniciales

Se instalan desde **Window → Package Manager → Unity Registry**:

| Paquete | Para qué |
| --- | --- |
| Input System | Teclado, joystick y volante (ya viene en la plantilla URP) |
| Cinemachine | Cámaras de primera y tercera persona |
| Splines | Trazado de rutas |
| Addressables | Streaming de contenido (más adelante) |
| Test Framework | Tests en C# |

Los assets de física de vehículos (NWH, Edy's) todavía no: se evalúan en la Fase 0 contra WheelCollider.

### 6. Merge de escenas y prefabs (UnityYAMLMerge)

Cambiá `<VERSION>` por la versión instalada:

```bash
UNITY_MERGE="/Applications/Unity/Hub/Editor/<VERSION>/Unity.app/Contents/Helpers/UnityYAMLMerge"
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "\"$UNITY_MERGE\" merge -p %O %B %A %A"
git config merge.unityyamlmerge.recursive binary
```

## Pipeline: primeros comandos

```bash
make build      # construye la imagen Docker (la primera vez tarda unos minutos)
make doctor     # verifica GDAL, PROJ, osmium y las librerías Python
make test       # corre los tests del pipeline
make shell      # terminal dentro del contenedor
make fetch-osm  # descarga el extracto OSM de Argentina a data/raw/ (cientos de MB)
```

## Checklist de verificación

- [ ] `git lfs version` responde
- [ ] `make doctor` y `make test` pasan
- [ ] `game/` abre en Unity 6.7 LTS sin errores en la consola
- [ ] Doble clic en un `.cs` lo abre en tu editor, con autocompletado
- [ ] *File → Build Profiles* muestra Windows disponible
- [ ] Primer commit hecho, con los binarios en LFS (`git lfs ls-files`)

## Estructura

```
docker/pipeline/   Dockerfile del pipeline
pipeline/          código Python del pipeline (se monta en el contenedor)
  src/rutas_pipeline/crs.py   sistema de coordenadas del juego (única fuente de verdad)
data/raw/          datos descargados (fuera de git)
data/out/          artefactos generados para Unity (fuera de git)
game/              proyecto Unity 6.7 LTS (se crea desde Unity Hub, ver paso 4)
docs/adr/          Architecture Decision Records
```

## Atribución de datos

Este proyecto usa datos de © colaboradores de OpenStreetMap (ODbL). Las fuentes de relieve
se documentan en `data/out/ATTRIBUTION.md` cuando el pipeline las genere.
