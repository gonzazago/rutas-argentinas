"""Tests de humo del CRS: si fallan, el contenedor o la proyección están mal configurados."""

import math

import pytest
from pyproj import Geod

from rutas_pipeline.crs import to_game, to_geo

# Coordenadas aproximadas de referencia (lon, lat).
CABA = (-58.3816, -34.6037)
MAR_DEL_PLATA = (-57.5426, -38.0055)
BAHIA_BLANCA = (-62.2724, -38.7183)


@pytest.mark.parametrize("lonlat", [CABA, MAR_DEL_PLATA, BAHIA_BLANCA])
def test_ida_y_vuelta_preserva_la_posicion(lonlat):
    lon, lat = to_geo(*to_game(*lonlat))
    assert lon == pytest.approx(lonlat[0], abs=1e-9)
    assert lat == pytest.approx(lonlat[1], abs=1e-9)


def test_origen_del_crs_esta_en_el_centro_de_la_provincia():
    x, y = to_game(-60.0, -37.0)
    assert abs(x) < 1e-6 and abs(y) < 1e-6


@pytest.mark.parametrize("a, b", [(CABA, MAR_DEL_PLATA), (CABA, BAHIA_BLANCA)])
def test_distorsion_de_distancias_menor_al_0_1_por_ciento(a, b):
    """La distancia en el plano del juego debe coincidir con la geodésica real."""
    geodesica = Geod(ellps="WGS84").line_length([a[0], b[0]], [a[1], b[1]])
    (xa, ya), (xb, yb) = to_game(*a), to_game(*b)
    plana = math.hypot(xb - xa, yb - ya)
    assert abs(plana - geodesica) / geodesica < 0.001
