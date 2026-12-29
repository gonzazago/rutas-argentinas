"""Genera un tramo de ruta jugable a partir de OpenStreetMap + Copernicus DEM.

Uso (dentro del contenedor):  python -m rutas_pipeline.tramo e03

Salida en data/out/<tramo>/:
  heightmap.r16   alturas en 16 bits sin signo, little-endian, fila 0 al sur (formato que lee Unity)
  terrain.json    resolución, tamaño y rango de alturas del terreno
  road.json       traza de la ruta en coordenadas locales de Unity (x este, y altura, z norte)
  ATTRIBUTION.md  atribución obligatoria de las fuentes
"""

from __future__ import annotations

import argparse
import json
import os
from dataclasses import dataclass
from pathlib import Path

import numpy as np
from shapely.geometry import LineString, box

from . import dem, osm, road
from .crs import to_game
from .grid import Grid


@dataclass(frozen=True)
class TramoConfig:
    name: str
    description: str
    relation_id: int          # relación OSM de la ruta
    center_lon: float
    center_lat: float
    size_m: float             # lado del cuadrado de terreno
    resolution: int           # muestras por lado del heightmap (2^n + 1, lo exige Unity)
    road_width: float         # ancho de calzada (m)
    spacing: float = 5.0      # separación entre puntos de la traza (m)
    smooth_m: float = 120.0   # largo de la ventana de suavizado del perfil (m)


TRAMOS = {
    "e03": TramoConfig(
        name="e03",
        description="RN 226 entre Balcarce y La Barrosa (sierras de Balcarce)",
        relation_id=1773880,          # Ruta Nacional 226
        center_lon=-58.32,
        center_lat=-37.82,
        size_m=16000.0,
        resolution=2049,              # ~7,8 m entre muestras
        road_width=7.3,               # dos carriles de 3,65 m
    ),
}


def build(cfg: TramoConfig, data_dir: Path) -> None:
    out_dir = data_dir / "out" / cfg.name
    raw_dir = data_dir / "raw" / cfg.name
    out_dir.mkdir(parents=True, exist_ok=True)

    # --- Centro del tramo en el CRS del juego. Todo se expresa relativo a este punto (origen local),
    # así las coordenadas en Unity quedan chicas (±8 km) y no perdemos precisión de float.
    cx, cy = to_game(cfg.center_lon, cfg.center_lat)
    half = cfg.size_m / 2

    # --- 1. Elevación
    print(f"[1/4] DEM Copernicus GLO-30 → grilla {cfg.resolution}x{cfg.resolution} de {cfg.size_m / 1000:.0f} km")
    px = cfg.size_m / (cfg.resolution - 1)
    dem_grid = Grid(cx - half, cy - half, px, cfg.resolution, cfg.resolution)      # coordenadas del CRS
    local_grid = Grid(-half, -half, px, cfg.resolution, cfg.resolution)            # relativas al centro
    tile = dem.copernicus_tile_url(cfg.center_lon, cfg.center_lat)
    heights = dem.warp_to_grid([tile], dem_grid, raw_dir / "dem_game.tif", reuse=True)
    print(f"      alturas {heights.min():.1f} m a {heights.max():.1f} m")

    # --- 2. Traza de la ruta
    print(f"[2/4] OSM: relación {cfg.relation_id}")
    # bbox en lon/lat con margen, para pedir a Overpass (sur, oeste, norte, este)
    margin_deg = cfg.size_m / 111_000
    bbox = (cfg.center_lat - margin_deg, cfg.center_lon - margin_deg * 1.3,
            cfg.center_lat + margin_deg, cfg.center_lon + margin_deg * 1.3)
    data = osm.fetch_route_ways(cfg.relation_id, bbox, raw_dir / "overpass.json")
    line_lonlat = osm.longest_merged_line(data)

    local_coords = [(gx - cx, gy - cy) for gx, gy in (to_game(lon, lat) for lon, lat in line_lonlat.coords)]
    line_local = LineString(local_coords)
    clip = box(-half + 50, -half + 50, half - 50, half - 50)   # 50 m de margen al borde del terreno
    clipped = line_local.intersection(clip)
    if clipped.geom_type == "MultiLineString":
        clipped = max(clipped.geoms, key=lambda g: g.length)
    if clipped.is_empty or clipped.length < 1000:
        raise ValueError("La ruta no cruza el terreno o el tramo es muy corto: revisar centro y tamaño")
    print(f"      tramo de {clipped.length / 1000:.1f} km dentro del terreno")

    # --- 3. Perfil de la ruta
    print("[3/4] Perfil: remuestreo y suavizado")
    xy = road.resample(LineString(clipped), cfg.spacing)
    raw_h = road.sample_heights(heights, local_grid, xy)
    window = max(1, int(round(cfg.smooth_m / cfg.spacing)))
    road_h = road.smooth_profile(raw_h, window)
    grades = np.abs(np.diff(road_h)) / cfg.spacing * 100
    print(f"      {len(xy)} puntos, pendiente máxima {grades.max():.1f} %, desnivel {road_h.max() - road_h.min():.0f} m")

    # --- 4. Terreno excavado y exportación
    print("[4/4] Excavación del terreno y exportación")
    carved = road.carve_terrain(
        heights, local_grid, xy, road_h,
        flat_half_width=cfg.road_width / 2 + 6.0,   # calzada + banquina + talud plano
        blend_width=40.0,
    )

    min_h = float(carved.min())
    max_h = float(carved.max())
    span = max(max_h - min_h, 1.0)
    normalized = np.clip((carved - min_h) / span, 0.0, 1.0)
    (normalized * 65535).round().astype("<u2").tofile(out_dir / "heightmap.r16")

    (out_dir / "terrain.json").write_text(json.dumps({
        "name": cfg.name,
        "description": cfg.description,
        "resolution": cfg.resolution,
        "sizeMeters": cfg.size_m,
        "minHeight": min_h,
        "maxHeight": max_h,
        "heightmapFile": "heightmap.r16",
        "centerLon": cfg.center_lon,
        "centerLat": cfg.center_lat,
    }, indent=2))

    # Unity: x = este, y = altura (relativa al mínimo del terreno), z = norte.
    points = [{"x": float(x), "y": float(h - min_h), "z": float(y)} for (x, y), h in zip(xy, road_h)]
    (out_dir / "road.json").write_text(json.dumps({
        "width": cfg.road_width,
        "points": points,
    }))

    (out_dir / "ATTRIBUTION.md").write_text(
        "# Atribución de datos\n\n"
        "- Traza de la ruta: © colaboradores de OpenStreetMap, disponible bajo la licencia ODbL "
        "(https://www.openstreetmap.org/copyright).\n"
        f"- {dem.ATTRIBUTION}\n"
    )
    print(f"Listo: {out_dir}")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("tramo", choices=sorted(TRAMOS))
    args = parser.parse_args()
    build(TRAMOS[args.tramo], Path(os.environ.get("DATA_DIR", "/workspace/data")))


if __name__ == "__main__":
    main()
