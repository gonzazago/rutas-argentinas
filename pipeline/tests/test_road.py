"""Tests del procesamiento de traza (no usan red ni GDAL)."""

import numpy as np
import pytest
from shapely.geometry import LineString

from rutas_pipeline import road
from rutas_pipeline.grid import Grid


def test_resample_respeta_la_separacion_y_el_final():
    pts = road.resample(LineString([(0, 0), (100, 0)]), 5.0)
    assert pts[0].tolist() == [0, 0]
    assert pts[-1].tolist() == [100, 0]
    assert np.allclose(np.diff(pts[:-1, 0]), 5.0)


def test_sample_heights_interpola_un_plano_inclinado():
    n, size = 5, 400.0
    grid = Grid(-size / 2, -size / 2, size / (n - 1), n, n)
    xs = np.linspace(-size / 2, size / 2, n)
    heights = np.tile(xs * 0.1, (n, 1))            # sube 0,1 m por metro hacia el este
    h = road.sample_heights(heights, grid, np.array([[50.0, 30.0], [-120.0, 0.0]]))
    assert h == pytest.approx([5.0, -12.0])


def test_smooth_profile_conserva_largo_y_aplana_un_escalon():
    values = np.array([0.0] * 10 + [10.0] * 10)
    smoothed = road.smooth_profile(values, 5)
    assert len(smoothed) == len(values)
    assert np.max(np.abs(np.diff(smoothed))) < 10.0


def test_carve_terrain_pone_la_calzada_a_la_altura_de_la_ruta():
    n, size = 101, 1000.0                          # 10 m entre muestras
    heights = np.full((n, n), 50.0)
    road_xy = np.array([[-400.0, 0.0], [400.0, 0.0]])
    road_h = np.array([20.0, 20.0])
    grid = Grid(-size / 2, -size / 2, size / (n - 1), n, n)
    carved = road.carve_terrain(heights, grid, road_xy, road_h, flat_half_width=10, blend_width=40, below_road=0.0)
    center = n // 2
    assert carved[center, center] == pytest.approx(20.0)      # sobre el eje
    assert carved[0, center] == pytest.approx(50.0)           # lejos de la ruta, sin tocar


def test_carve_terrain_en_grilla_rectangular_con_origen_lejano():
    """Como en el mundo en tiles: coordenadas globales grandes y grilla no cuadrada."""
    grid = Grid(148_000.0, -92_000.0, 10.0, 201, 101)   # 2 km x 1 km
    heights = np.full((grid.ny, grid.nx), 80.0)
    road_xy = np.array([[148_100.0, -91_500.0], [149_900.0, -91_500.0]])
    carved = road.carve_terrain(heights, grid, road_xy, np.array([60.0, 60.0]),
                                flat_half_width=10, blend_width=40, below_road=0.0)
    row = round((-91_500.0 - grid.y0) / grid.px)
    assert carved[row, 100] == pytest.approx(60.0)
    assert carved[0, 100] == pytest.approx(80.0)
