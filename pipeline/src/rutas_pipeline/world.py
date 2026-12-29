"""Genera un mundo en tiles a partir de OpenStreetMap + Copernicus DEM (experimento E04).

Uso (dentro del contenedor):  python -m rutas_pipeline.world e04

A diferencia de `tramo` (un terreno único con origen en su centro), acá todo vive en las coordenadas
GLOBALES del CRS del juego (metros desde -37° / -60°), y el terreno se parte en tiles cuadrados
alineados a una grilla global: el tile (ix, iz) cubre x ∈ [ix·T, (ix+1)·T], z ∈ [iz·T, (iz+1)·T].
Así, tiles generados en corridas distintas encajan entre sí.

Salida en data/out/<mundo>/:
  tiles/tile_<ix>_<iz>.r16  alturas uint16 little-endian, fila 0 al sur, normalizadas con el rango GLOBAL
  world.json                tamaño de tile, resolución, rango de alturas, lista de tiles, punto de inicio
  road.json                 traza en coordenadas globales (double) para repartirla entre tiles
  ATTRIBUTION.md            atribución obligatoria de las fuentes
"""

from __future__ import annotations

import argparse
import json
import math
import os
from dataclasses import dataclass
from pathlib import Path

import numpy as np
from shapely.geometry import LineString, box

from . import dem, osm, road
from .crs import to_game, to_geo
from .grid import Grid


@dataclass(frozen=True)
class WorldConfig:
    name: str
    description: str
    relation_id: int
    bbox: tuple[float, float, float, float]   # sur, oeste, norte, este (lon/lat) para pedir la ruta a OSM
    tile_size: float = 4000.0                 # lado del tile (m)
    tile_resolution: int = 513                # muestras por lado (2^n + 1): ~7,8 m entre muestras
    corridor: float = 3000.0                  # se generan los tiles a menos de esta distancia de la ruta
    road_width: float = 7.3
    spacing: float = 5.0
    smooth_m: float = 120.0
    spawn_distance: float = 150.0             # dónde arranca el camión, medido desde el inicio de la traza


WORLDS = {
    "e04": WorldConfig(
        name="e04",
        description="RN 226 completa en la zona de Balcarce, en tiles de 4 km",
        relation_id=1773880,
        # Mismo bbox que E03: reutiliza la respuesta de Overpass que ya está en caché.
        bbox=(-37.964144, -58.507387, -37.675856, -58.132613),
    ),
}


def tile_name(ix: int, iz: int) -> str:
    """Nombre seguro para archivos y escenas: los índices negativos llevan 'm' (tile_37_m23)."""
    def fmt(v: int) -> str:
        return f"m{-v}" if v < 0 else str(v)
    return f"tile_{fmt(ix)}_{fmt(iz)}"


def build(cfg: WorldConfig, data_dir: Path) -> None:
    out_dir = data_dir / "out" / cfg.name
    raw_dir = data_dir / "raw" / cfg.name
    (out_dir / "tiles").mkdir(parents=True, exist_ok=True)
    T, N = cfg.tile_size, cfg.tile_resolution
    px = T / (N - 1)

    # --- 1. Traza en coordenadas globales del juego
    print(f"[1/5] OSM: relación {cfg.relation_id}")
    data = osm.fetch_route_ways(cfg.relation_id, cfg.bbox, raw_dir / "overpass.json")
    line_lonlat = osm.longest_merged_line(data)
    line = LineString([to_game(lon, lat) for lon, lat in line_lonlat.coords])
    xy = road.resample(line, cfg.spacing)
    print(f"      traza de {line.length / 1000:.1f} km, {len(xy)} puntos")

    # --- 2. Tiles: los de la grilla global que quedan a menos de `corridor` de la ruta
    minx, miny, maxx, maxy = line.bounds
    tiles = []
    for ix in range(math.floor((minx - cfg.corridor) / T), math.floor((maxx + cfg.corridor) / T) + 1):
        for iz in range(math.floor((miny - cfg.corridor) / T), math.floor((maxy + cfg.corridor) / T) + 1):
            if box(ix * T, iz * T, (ix + 1) * T, (iz + 1) * T).distance(line) < cfg.corridor:
                tiles.append((ix, iz))
    ix0, ix1 = min(t[0] for t in tiles), max(t[0] for t in tiles)
    iz0, iz1 = min(t[1] for t in tiles), max(t[1] for t in tiles)
    grid = Grid(ix0 * T, iz0 * T, px, (ix1 - ix0 + 1) * (N - 1) + 1, (iz1 - iz0 + 1) * (N - 1) + 1)
    print(f"[2/5] {len(tiles)} tiles de {T / 1000:.0f} km (grilla {grid.nx}x{grid.ny} muestras)")

    # --- 3. Elevación para todo el rectángulo que envuelve a los tiles
    corners = [to_geo(x, y) for x in (grid.x0, grid.x1) for y in (grid.y0, grid.y1)]
    lons, lats = [c[0] for c in corners], [c[1] for c in corners]
    urls = dem.copernicus_tiles_for_bbox(min(lons), min(lats), max(lons), max(lats))
    print(f"[3/5] DEM Copernicus GLO-30 ({len(urls)} tile/s de 1°)")
    heights = dem.warp_to_grid(urls, grid, raw_dir / "dem_world.tif", reuse=True)

    # --- 4. Perfil de la ruta y excavación
    print("[4/5] Perfil y excavación del terreno")
    raw_h = road.sample_heights(heights, grid, xy)
    road_h = road.smooth_profile(raw_h, max(1, int(round(cfg.smooth_m / cfg.spacing))))
    grades = np.abs(np.diff(road_h)) / cfg.spacing * 100
    print(f"      pendiente máxima {grades.max():.1f} %, desnivel {road_h.max() - road_h.min():.0f} m")
    carved = road.carve_terrain(heights, grid, xy, road_h, flat_half_width=cfg.road_width / 2 + 6.0, blend_width=40.0)

    # --- 5. Exportación. El rango de alturas es GLOBAL: si cada tile se normalizara con su propio
    # mínimo y máximo, los bordes compartidos quedarían a alturas distintas.
    print("[5/5] Exportación")
    min_h, max_h = float(carved.min()), float(carved.max())
    span = max(max_h - min_h, 1.0)
    tile_entries = []
    for ix, iz in tiles:
        c0 = (ix - ix0) * (N - 1)
        r0 = (iz - iz0) * (N - 1)
        block = carved[r0:r0 + N, c0:c0 + N]
        name = tile_name(ix, iz)
        ((np.clip((block - min_h) / span, 0, 1) * 65535).round().astype("<u2")).tofile(out_dir / "tiles" / f"{name}.r16")
        tile_entries.append({"ix": ix, "iz": iz, "name": name, "file": f"tiles/{name}.r16"})

    cumulative = np.concatenate([[0.0], np.cumsum(np.hypot(*np.diff(xy, axis=0).T))])
    spawn_index = int(np.searchsorted(cumulative, cfg.spawn_distance))

    (out_dir / "world.json").write_text(json.dumps({
        "name": cfg.name,
        "description": cfg.description,
        "tileSize": T,
        "tileResolution": N,
        "minHeight": min_h,
        "maxHeight": max_h,
        "spawnIndex": spawn_index,
        "tiles": tile_entries,
    }, indent=2))

    (out_dir / "road.json").write_text(json.dumps({
        "width": cfg.road_width,
        "x": [float(v) for v in xy[:, 0]],
        "y": [float(v - min_h) for v in road_h],     # altura relativa al mínimo global
        "z": [float(v) for v in xy[:, 1]],
    }))

    (out_dir / "ATTRIBUTION.md").write_text(
        "# Atribución de datos\n\n"
        "- Traza de la ruta: © colaboradores de OpenStreetMap, disponible bajo la licencia ODbL "
        "(https://www.openstreetmap.org/copyright).\n"
        f"- {dem.ATTRIBUTION}\n"
    )
    print(f"Listo: {out_dir} ({len(tiles)} tiles)")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("world", choices=sorted(WORLDS))
    args = parser.parse_args()
    build(WORLDS[args.world], Path(os.environ.get("DATA_DIR", "/workspace/data")))


if __name__ == "__main__":
    main()
