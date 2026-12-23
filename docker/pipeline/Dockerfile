# Imagen del pipeline geográfico de Rutas Argentinas.
# Corre nativa en Apple Silicon (arm64) y en x86_64: Docker elige la variante de la imagen base.
FROM python:3.12-slim-bookworm

# Herramientas de línea de comandos para datos geográficos:
#  - gdal-bin:     gdalinfo, gdalwarp, ogr2ogr (rasters y vectores, reproyección)
#  - proj-bin:     cs2cs, projinfo (inspeccionar y probar sistemas de coordenadas)
#  - osmium-tool:  recortar y filtrar extractos de OpenStreetMap (.osm.pbf)
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        gdal-bin proj-bin osmium-tool curl make \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /workspace/pipeline

# Primero solo las dependencias, para aprovechar la caché de capas de Docker.
COPY pipeline/requirements.txt /tmp/requirements.txt
RUN pip install --no-cache-dir -r /tmp/requirements.txt

# El código se monta como volumen en docker-compose, así que no se copia acá:
# los cambios en el código no requieren reconstruir la imagen.
ENV PYTHONPATH=/workspace/pipeline/src \
    PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

CMD ["bash"]
