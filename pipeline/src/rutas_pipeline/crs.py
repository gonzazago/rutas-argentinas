"""Sistema de coordenadas del juego.

Todo el pipeline proyecta a una Transversa de Mercator propia centrada en la provincia de
Buenos Aires (ver research, sección "Coordenadas y proyección"). Así evitamos el borde entre
UTM 20S y 21S, que cae en medio del área jugable.

Este módulo es la única fuente de verdad del CRS: las coordenadas en metros que genera son las que
usa el mundo de Unity (con floating origin, ver ADR-0002).
"""

from pyproj import CRS, Transformer

# Meridiano central 60° O y latitud de origen 37° S: centro aproximado de la provincia.
GAME_CRS_PROJ = (
    "+proj=tmerc +lat_0=-37 +lon_0=-60 +k=1 +x_0=0 +y_0=0 "
    "+ellps=WGS84 +units=m +no_defs +type=crs"
)

WGS84 = CRS.from_epsg(4326)
GAME_CRS = CRS.from_proj4(GAME_CRS_PROJ)

_to_game = Transformer.from_crs(WGS84, GAME_CRS, always_xy=True)
_to_geo = Transformer.from_crs(GAME_CRS, WGS84, always_xy=True)


def to_game(lon: float, lat: float) -> tuple[float, float]:
    """Longitud/latitud (grados, WGS 84) -> (x este, y norte) en metros del CRS del juego."""
    return _to_game.transform(lon, lat)


def to_geo(x: float, y: float) -> tuple[float, float]:
    """(x, y) en metros del CRS del juego -> (longitud, latitud) en grados WGS 84."""
    return _to_geo.transform(x, y)
