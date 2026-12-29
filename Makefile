COMPOSE := docker compose
RUN     := $(COMPOSE) run --rm pipeline

OSM_URL  := https://download.geofabrik.de/south-america/argentina-latest.osm.pbf
OSM_FILE := data/raw/argentina-latest.osm.pbf

# Opciones de make setup
IDE           ?= rider
DOCKER        ?= orbstack
UNITY_VERSION ?=
SKIP_PIPELINE ?= 0

.PHONY: help setup build shell test doctor fetch-osm e03 e04

help: ## Lista los comandos disponibles
	@grep -E '^[a-zA-Z0-9_-]+:.*?## ' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*?## "}; {printf "  make %-10s %s\n", $$1, $$2}'

setup: ## Instala y configura el entorno en la Mac (vars: IDE, DOCKER, UNITY_VERSION, SKIP_PIPELINE)
	IDE=$(IDE) DOCKER=$(DOCKER) UNITY_VERSION=$(UNITY_VERSION) SKIP_PIPELINE=$(SKIP_PIPELINE) ./scripts/setup-mac.sh

build: ## Construye la imagen Docker del pipeline
	$(COMPOSE) build pipeline

shell: ## Abre una terminal dentro del contenedor
	$(RUN) bash

test: ## Corre los tests del pipeline
	$(RUN) pytest -q

doctor: ## Verifica que GDAL, PROJ y osmium respondan dentro del contenedor
	$(RUN) bash -c "gdalinfo --version && projinfo EPSG:5340 -o PROJ -q && osmium --version | head -1 && python -c 'import pyproj, shapely, rasterio, osmium; print(\"Python OK\")'"

fetch-osm: ## Descarga el extracto de OpenStreetMap de Argentina (varios cientos de MB)
	$(RUN) bash -c "curl -L --fail -o /workspace/$(OSM_FILE) $(OSM_URL) && ls -lh /workspace/$(OSM_FILE)"

e03: ## Genera el tramo E03 (RN 226, sierras de Balcarce) en data/out/e03 para importar en Unity
	$(RUN) python -m rutas_pipeline.tramo e03

e04: ## Genera el mundo E04 (RN 226 completa en tiles de 4 km) en data/out/e04 para importar en Unity
	$(RUN) python -m rutas_pipeline.world e04
