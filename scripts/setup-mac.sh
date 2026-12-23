#!/usr/bin/env bash
# Setup del entorno de Rutas Argentinas en macOS (Apple Silicon).
# Es idempotente: se puede correr varias veces, saltea lo que ya está instalado.
#
# Uso:
#   ./scripts/setup-mac.sh [--ide rider|vscode|none] [--docker orbstack|docker-desktop]
#                          [--unity-version 6000.7.xf1] [--skip-pipeline]
#
# Variables equivalentes (útiles desde make): IDE, DOCKER, UNITY_VERSION, SKIP_PIPELINE=1

set -euo pipefail

IDE="${IDE:-rider}"
DOCKER="${DOCKER:-orbstack}"
UNITY_VERSION="${UNITY_VERSION:-}"
SKIP_PIPELINE="${SKIP_PIPELINE:-0}"

while [[ $# -gt 0 ]]; do
  case "$1" in
    --ide)           IDE="$2"; shift 2 ;;
    --docker)        DOCKER="$2"; shift 2 ;;
    --unity-version) UNITY_VERSION="$2"; shift 2 ;;
    --skip-pipeline) SKIP_PIPELINE=1; shift ;;
    -h|--help)       sed -n '2,10p' "$0"; exit 0 ;;
    *) echo "Opción desconocida: $1" >&2; exit 1 ;;
  esac
done

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
HUB_APP="/Applications/Unity Hub.app"
HUB_CLI="$HUB_APP/Contents/MacOS/Unity Hub"
PENDIENTES=()

paso()  { printf '\n\033[1;34m==> %s\033[0m\n' "$*"; }
ok()    { printf '    \033[32m✓\033[0m %s\n' "$*"; }
aviso() { printf '    \033[33m!\033[0m %s\n' "$*"; }

# Devuelve la ruta de Unity.app de la versión 6000.7 más nueva instalada, buscando en:
#  1. la carpeta por defecto de Unity Hub
#  2. la carpeta de instalación configurada en Unity Hub (secondaryInstallPath.json)
#  3. Spotlight, por si está en otro lado
find_unity_app() {
  local candidates=() hub_cfg="$HOME/Library/Application Support/UnityHub/secondaryInstallPath.json" custom
  candidates+=(/Applications/Unity/Hub/Editor/6000.7*/Unity.app)
  if [[ -f "$hub_cfg" ]]; then
    custom="$(tr -d '"' < "$hub_cfg")"
    [[ -n "$custom" ]] && candidates+=("$custom"/6000.7*/Unity.app)
  fi
  while IFS= read -r app; do candidates+=("$app"); done < <(mdfind "kMDItemCFBundleIdentifier == 'com.unity3d.UnityEditor5.x'" 2>/dev/null)
  for app in "${candidates[@]}"; do
    [[ -d "$app" && "$app" == *6000.7* ]] && echo "$app"
  done | sort -uV | tail -1
}

brew_formula() { brew list --formula "$1" &>/dev/null && ok "$1 ya instalado" || { brew install "$1"; ok "$1 instalado"; }; }
# brew_cask <cask> [App.app]: si la app ya está en /Applications (instalada desde la web o con brew), no hace nada.
brew_cask() {
  local cask="$1" app="${2:-}"
  if brew list --cask "$cask" &>/dev/null; then
    ok "$cask ya instalado (Homebrew)"
  elif [[ -n "$app" && ( -d "/Applications/$app" || -d "$HOME/Applications/$app" ) ]]; then
    ok "$app ya instalado"
  else
    brew install --cask "$cask"; ok "$cask instalado"
  fi
}

# ---------------------------------------------------------------------------
paso "Verificando sistema"
[[ "$(uname -s)" == "Darwin" ]] || { echo "Este script es para macOS." >&2; exit 1; }
[[ "$(uname -m)" == "arm64" ]] && ok "Apple Silicon" || aviso "No es Apple Silicon: se instalan las variantes Intel"

if ! command -v brew &>/dev/null; then
  echo "Falta Homebrew. Instalalo con el comando de https://brew.sh y volvé a correr este script." >&2
  exit 1
fi
ok "Homebrew $(brew --version | head -1 | awk '{print $2}')"

# ---------------------------------------------------------------------------
paso "Git y Git LFS"
brew_formula git
brew_formula git-lfs
git lfs install >/dev/null
ok "git lfs configurado"

cd "$REPO_ROOT"
if [[ ! -d .git ]]; then
  git init -b main >/dev/null
  ok "repo git inicializado (main)"
else
  ok "repo git existente"
fi

# ---------------------------------------------------------------------------
paso "Docker ($DOCKER)"
case "$DOCKER" in
  orbstack)       brew_cask orbstack "OrbStack.app" ;;
  docker-desktop) brew_cask docker-desktop "Docker.app" ;;
  *) echo "DOCKER inválido: $DOCKER (orbstack|docker-desktop)" >&2; exit 1 ;;
esac

# ---------------------------------------------------------------------------
paso "Editor de código ($IDE)"
case "$IDE" in
  rider)  brew_cask rider "Rider.app" ;;
  vscode) brew_cask visual-studio-code "Visual Studio Code.app"
          command -v dotnet &>/dev/null && ok "dotnet ya instalado" || brew_cask dotnet-sdk
          if command -v code &>/dev/null; then
            code --install-extension visualstudiotoolsforunity.vstuc >/dev/null && ok "extensión Unity para VS Code"
          else
            PENDIENTES+=("Instalar la extensión 'Unity' de Microsoft en VS Code")
          fi ;;
  none)   ok "salteado" ;;
  *) echo "IDE inválido: $IDE (rider|vscode|none)" >&2; exit 1 ;;
esac

# ---------------------------------------------------------------------------
paso "Unity Hub y Editor"
brew_cask unity-hub "Unity Hub.app"

UNITY_APP="$(find_unity_app)"
if [[ -n "$UNITY_APP" ]]; then
  ok "Unity encontrado: $UNITY_APP"
elif [[ -n "$UNITY_VERSION" ]]; then
  if [[ -d "/Applications/Unity/Hub/Editor/$UNITY_VERSION" ]]; then
    ok "Unity $UNITY_VERSION ya instalado"
  else
    aviso "Instalando Unity $UNITY_VERSION con Windows Build Support (Mono). Son varios GB, tarda un rato."
    "$HUB_CLI" -- --headless install --version "$UNITY_VERSION" --architecture arm64 --module windows-mono \
      || PENDIENTES+=("Instalar Unity $UNITY_VERSION desde Unity Hub (el CLI falló)")
  fi
else
  PENDIENTES+=("Instalar Unity 6.7 LTS (Apple Silicon) + módulo 'Windows Build Support (Mono)' desde Unity Hub, o correr: make setup UNITY_VERSION=6000.7.xf1")
  PENDIENTES+=("Abrir Unity Hub, iniciar sesión y activar la licencia Personal")
fi

# ---------------------------------------------------------------------------
paso "Merge de escenas y prefabs (UnityYAMLMerge)"
UNITY_APP="$(find_unity_app)"
MERGE_TOOL=""
if [[ -n "$UNITY_APP" ]]; then
  # La ubicación cambió entre versiones: se busca dentro de todo el bundle.
  MERGE_TOOL="$(find "$UNITY_APP/Contents" -type f \( -name UnityYAMLMerge -o -name unityyamlmerge \) 2>/dev/null | head -1)"
fi
if [[ -n "$MERGE_TOOL" ]]; then
  git config merge.unityyamlmerge.name "Unity SmartMerge"
  git config merge.unityyamlmerge.driver "\"$MERGE_TOOL\" merge -p %O %B %A %A"
  git config merge.unityyamlmerge.recursive binary
  ok "configurado con $MERGE_TOOL"
else
  if [[ -n "$UNITY_APP" ]]; then
    aviso "No encontré UnityYAMLMerge dentro de $UNITY_APP"
  fi
  PENDIENTES+=("Cuando esté instalado Unity 6.7, volver a correr 'make setup' para configurar UnityYAMLMerge")
fi

# ---------------------------------------------------------------------------
if [[ "$SKIP_PIPELINE" == "1" ]]; then
  paso "Pipeline geográfico: salteado"
elif ! docker info &>/dev/null; then
  paso "Pipeline geográfico"
  aviso "Docker no está corriendo todavía"
  PENDIENTES+=("Abrir $DOCKER una vez y después correr: make build doctor test")
else
  paso "Pipeline geográfico (Docker)"
  make -C "$REPO_ROOT" build doctor test
  ok "imagen construida, doctor y tests OK"
fi

# ---------------------------------------------------------------------------
if [[ ! -d "$REPO_ROOT/game/ProjectSettings" ]]; then
  PENDIENTES+=("Crear el proyecto en Unity Hub: New project → Universal 3D, nombre 'game', ubicación $REPO_ROOT")
fi

paso "Resumen"
if [[ ${#PENDIENTES[@]} -eq 0 ]]; then
  ok "Entorno completo"
else
  echo "    Pasos manuales pendientes:"
  for i in "${!PENDIENTES[@]}"; do printf '    %d. %s\n' "$((i+1))" "${PENDIENTES[$i]}"; done
fi
