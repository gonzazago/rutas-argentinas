"""Procesamiento de la traza de una ruta: remuestreo, perfil de alturas y excavación del terreno."""

from __future__ import annotations

import numpy as np
import shapely
from rasterio.features import rasterize
from shapely.geometry import LineString

from .grid import Grid


def resample(line: LineString, spacing: float) -> np.ndarray:
    """Puntos (x, y) cada `spacing` metros a lo largo de la línea, incluyendo el último."""
    length = line.length
    distances = np.append(np.arange(0.0, length, spacing), length)
    points = shapely.line_interpolate_point(line, distances)
    return np.array([[p.x, p.y] for p in points])


def sample_heights(heights: np.ndarray, grid: Grid, xy: np.ndarray) -> np.ndarray:
    """Altura interpolada (bilineal) de la grilla en los puntos (x, y)."""
    col, row = grid.to_index(xy)
    col = np.clip(col, 0, grid.nx - 1.000001)
    row = np.clip(row, 0, grid.ny - 1.000001)
    c0, r0 = np.floor(col).astype(int), np.floor(row).astype(int)
    fc, fr = col - c0, row - r0
    h00 = heights[r0, c0]
    h01 = heights[r0, c0 + 1]
    h10 = heights[r0 + 1, c0]
    h11 = heights[r0 + 1, c0 + 1]
    return (h00 * (1 - fc) * (1 - fr) + h01 * fc * (1 - fr) + h10 * (1 - fc) * fr + h11 * fc * fr)


def smooth_profile(values: np.ndarray, window: int) -> np.ndarray:
    """Promedio móvil con bordes replicados. Una ruta real no tiene los escalones del DEM de 30 m."""
    if window <= 1 or len(values) < 3:
        return values.copy()
    window = min(window, len(values))
    pad = window // 2
    padded = np.pad(values, (pad, window - 1 - pad), mode="edge")
    kernel = np.ones(window) / window
    return np.convolve(padded, kernel, mode="valid")


def carve_terrain(
    heights: np.ndarray,
    grid: Grid,
    road_xy: np.ndarray,
    road_h: np.ndarray,
    flat_half_width: float,
    blend_width: float,
    below_road: float = 0.15,
) -> np.ndarray:
    """Baja/levanta el terreno para que siga a la calzada.

    - Hasta `flat_half_width` del eje: terreno = altura de la ruta - `below_road`.
    - De ahí hasta `flat_half_width + blend_width`: transición lineal al terreno original.

    La grilla puede tener decenas de millones de celdas: primero se rasteriza (en C, con GDAL) el
    corredor de la ruta como máscara, y solo esas celdas se procesan con geometría exacta.
    """
    line = LineString(road_xy)
    reach = flat_half_width + blend_width

    mask_north_up = rasterize(
        [(line.buffer(reach + grid.px), 1)],
        out_shape=(grid.ny, grid.nx),
        transform=grid.north_up_transform(),
        fill=0,
        dtype="uint8",
    )
    rows, cols = np.nonzero(np.flipud(mask_north_up))
    if rows.size == 0:
        return heights.copy()

    xs = grid.x0 + cols * grid.px
    ys = grid.y0 + rows * grid.px
    points = shapely.points(xs, ys)
    distance = shapely.distance(points, line)
    near = distance < reach
    rows, cols, points, distance = rows[near], cols[near], points[near], distance[near]

    # Altura de la ruta en el punto más cercano del eje.
    along = shapely.line_locate_point(line, points)
    cumulative = np.concatenate([[0.0], np.cumsum(np.hypot(*np.diff(road_xy, axis=0).T))])
    road_at = np.interp(along, cumulative, road_h) - below_road

    weight = np.clip(1.0 - (distance - flat_half_width) / blend_width, 0.0, 1.0)  # 1 en la calzada
    out = heights.copy()
    out[rows, cols] = weight * road_at + (1 - weight) * heights[rows, cols]
    return out
