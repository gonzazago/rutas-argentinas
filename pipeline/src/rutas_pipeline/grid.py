"""Grilla regular de muestras de altura, la convención que comparten el pipeline y Unity."""

from __future__ import annotations

from dataclasses import dataclass

import numpy as np
from affine import Affine


@dataclass(frozen=True)
class Grid:
    """Muestra (fila j, columna i) en la posición (x0 + i·px, y0 + j·px). La fila 0 es la del SUR.

    Es la convención del heightmap de Unity: la primera y la última muestra caen justo en los bordes,
    por eso un tile de lado T con N muestras por lado tiene px = T / (N - 1), y dos tiles vecinos
    comparten exactamente la fila o columna del borde (sin costuras).
    """

    x0: float
    y0: float
    px: float
    nx: int
    ny: int

    @property
    def x1(self) -> float:
        return self.x0 + (self.nx - 1) * self.px

    @property
    def y1(self) -> float:
        return self.y0 + (self.ny - 1) * self.px

    def to_index(self, xy: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
        """Índices fraccionarios (columna, fila) de puntos (x, y)."""
        return (xy[:, 0] - self.x0) / self.px, (xy[:, 1] - self.y0) / self.px

    def north_up_transform(self) -> Affine:
        """Transformación afín estilo GDAL/rasterio (fila 0 al norte, coordenadas de esquina de píxel)."""
        return Affine(self.px, 0.0, self.x0 - self.px / 2, 0.0, -self.px, self.y1 + self.px / 2)
