"""Tests de utilidades del mundo en tiles."""

from rutas_pipeline.world import tile_name


def test_tile_name_marca_los_negativos_con_m():
    assert tile_name(37, -23) == "tile_37_m23"
    assert tile_name(-1, 0) == "tile_m1_0"
