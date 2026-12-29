"""Modelo digital de elevación: Copernicus GLO-30, leído directo desde el bucket público de AWS."""

from __future__ import annotations

import math
import subprocess
from pathlib import Path

import numpy as np
import rasterio

from .crs import GAME_CRS_PROJ
from .grid import Grid

COPERNICUS_URL = (
    "https://copernicus-dem-30m.s3.amazonaws.com/"
    "Copernicus_DSM_COG_10_{lat}_00_{lon}_00_DEM/Copernicus_DSM_COG_10_{lat}_00_{lon}_00_DEM.tif"
)

ATTRIBUTION = (
    "Elevación: Copernicus DEM GLO-30. © DLR e.V. 2010-2014 y © Airbus Defence and Space GmbH 2014-2018, "
    "provisto bajo COPERNICUS por la Unión Europea y la ESA; todos los derechos reservados. "
    "Datos modificados (reproyección, remuestreo y excavación de calzada) para Rutas Argentinas."
)


def copernicus_tile_url(lon: float, lat: float) -> str:
    """URL del tile de 1°x1° que contiene el punto. El nombre usa la esquina inferior izquierda."""
    lat_floor = math.floor(lat)
    lon_floor = math.floor(lon)
    lat_tag = f"{'N' if lat_floor >= 0 else 'S'}{abs(lat_floor):02d}"
    lon_tag = f"{'E' if lon_floor >= 0 else 'W'}{abs(lon_floor):03d}"
    return COPERNICUS_URL.format(lat=lat_tag, lon=lon_tag)


def copernicus_tiles_for_bbox(west: float, south: float, east: float, north: float) -> list[str]:
    """URLs de todos los tiles de 1°x1° que cubren el bbox (lon/lat)."""
    urls = []
    for lat in range(math.floor(south), math.floor(north) + 1):
        for lon in range(math.floor(west), math.floor(east) + 1):
            urls.append(copernicus_tile_url(lon + 0.5, lat + 0.5))
    return urls


def warp_to_grid(tile_urls: list[str], grid: Grid, out_tif: Path, reuse: bool = False) -> np.ndarray:
    """Reproyecta el DEM a la grilla `grid`, expresada en coordenadas del CRS del juego.

    Devuelve las alturas (m) con la fila 0 al SUR (orden de Unity). Con `reuse=True`, si el GeoTIFF
    ya existe no se vuelve a descargar (borrarlo para regenerarlo).
    """
    out_tif.parent.mkdir(parents=True, exist_ok=True)
    if reuse and out_tif.exists():
        print(f"      reutilizo {out_tif.name} (borrarlo para volver a descargar)")
        with rasterio.open(out_tif) as src:
            return np.flipud(src.read(1).astype(np.float32))

    half = grid.px / 2
    # /vsicurl/: GDAL lee solo los bloques necesarios de cada COG remoto, sin bajar los tiles enteros.
    subprocess.run(
        [
            "gdalwarp", "-overwrite", "-q",
            "-t_srs", GAME_CRS_PROJ,
            "-te", str(grid.x0 - half), str(grid.y0 - half), str(grid.x1 + half), str(grid.y1 + half),
            "-ts", str(grid.nx), str(grid.ny),
            "-r", "bilinear",
            "-co", "COMPRESS=DEFLATE",
            *[f"/vsicurl/{url}" for url in tile_urls],
            str(out_tif),
        ],
        check=True,
    )
    with rasterio.open(out_tif) as src:
        heights = src.read(1).astype(np.float32)
    return np.flipud(heights)  # rasterio: fila 0 = norte. Unity: fila 0 = sur.
