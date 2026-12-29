"""Descarga de datos de OpenStreetMap vía la API Overpass."""

from __future__ import annotations

import heapq
import json
import math
import time
from collections import defaultdict
from pathlib import Path

import requests
from shapely.geometry import LineString

# Overpass es un servicio comunitario: la instancia principal a veces responde 502/504 por carga.
# Se prueban espejos públicos en orden, con reintentos y espera creciente.
OVERPASS_URLS = (
    "https://overpass-api.de/api/interpreter",
    "https://overpass.kumi.systems/api/interpreter",
    "https://overpass.private.coffee/api/interpreter",
)
RETRYABLE_STATUS = {429, 502, 503, 504}


def fetch_route_ways(relation_id: int, bbox: tuple[float, float, float, float], cache: Path) -> dict:
    """Ways de una relación de ruta dentro del bbox (sur, oeste, norte, este), con geometría.

    Se guarda la respuesta cruda en `cache` para no volver a pedirla en cada corrida
    (Overpass es un servicio comunitario: hay que usarlo con moderación).
    """
    if cache.exists():
        return json.loads(cache.read_text())

    south, west, north, east = bbox
    query = f"""
    [out:json][timeout:120];
    relation({relation_id});
    way(r)({south},{west},{north},{east});
    out geom;
    """
    data = _post_with_retries(query)
    cache.parent.mkdir(parents=True, exist_ok=True)
    cache.write_text(json.dumps(data))
    return data


def _post_with_retries(query: str, attempts_per_server: int = 3) -> dict:
    errors = []
    for url in OVERPASS_URLS:
        for attempt in range(attempts_per_server):
            try:
                response = requests.post(
                    url,
                    data={"data": query},
                    headers={"User-Agent": "rutas-argentinas-pipeline/0.1 (proyecto personal)"},
                    timeout=180,
                )
                if response.status_code in RETRYABLE_STATUS:
                    raise requests.HTTPError(f"{response.status_code} {response.reason}", response=response)
                response.raise_for_status()
                return response.json()
            except (requests.HTTPError, requests.ConnectionError, requests.Timeout) as error:
                wait = 5 * (2 ** attempt)   # 5 s, 10 s, 20 s
                errors.append(f"{url} intento {attempt + 1}: {error}")
                print(f"      Overpass no respondió ({error}); reintento en {wait} s")
                time.sleep(wait)
        print(f"      Paso al siguiente servidor Overpass")
    raise RuntimeError("Ningún servidor Overpass respondió:\n  " + "\n  ".join(errors))


def longest_merged_line(overpass_data: dict) -> LineString:
    """Recorrido continuo más largo de la ruta (en lon/lat), resuelto como problema de grafos.

    Unir ways contiguos no alcanza: en autovías hay dos calzadas y en los distribuidores hay ramas
    (`*_link`), y la unión se corta en cada bifurcación. En cambio:
      1. Cada nodo OSM es un vértice y cada segmento entre nodos, una arista con su largo en metros.
      2. Se descartan las ramas de distribuidor.
      3. Se buscan los dos extremos más alejados (por distancia sobre el grafo) y se toma el camino
         más corto entre ellos (Dijkstra). En una autovía, eso elige una de las dos calzadas.
    """
    adjacency: dict[int, list[tuple[int, float]]] = defaultdict(list)
    positions: dict[int, tuple[float, float]] = {}

    for element in overpass_data.get("elements", []):
        if element.get("type") != "way" or "geometry" not in element or "nodes" not in element:
            continue
        if element.get("tags", {}).get("highway", "").endswith("_link"):
            continue
        node_ids = element["nodes"]
        for node_id, point in zip(node_ids, element["geometry"]):
            positions[node_id] = (point["lon"], point["lat"])
        for a, b in zip(node_ids, node_ids[1:]):
            length = _approx_distance_m(positions[a], positions[b])
            adjacency[a].append((b, length))
            adjacency[b].append((a, length))

    if not adjacency:
        raise ValueError("Overpass no devolvió ways con geometría para esa relación y bbox")

    terminals = [n for n, edges in adjacency.items() if len(edges) == 1] or list(adjacency)
    best_length, best_path = 0.0, None
    for source in terminals:
        distances, previous = _dijkstra(adjacency, source)
        for target in terminals:
            if target != source and distances.get(target, 0.0) > best_length:
                best_length = distances[target]
                best_path = _rebuild_path(previous, source, target)

    if best_path is None or len(best_path) < 2:
        raise ValueError("No se encontró un recorrido continuo de la ruta")
    return LineString([positions[n] for n in best_path])


def _approx_distance_m(a: tuple[float, float], b: tuple[float, float]) -> float:
    """Distancia aproximada en metros entre dos puntos lon/lat cercanos (proyección equirectangular)."""
    lat = math.radians((a[1] + b[1]) / 2)
    return math.hypot((a[0] - b[0]) * 111_320 * math.cos(lat), (a[1] - b[1]) * 110_540)


def _dijkstra(adjacency, source):
    distances = {source: 0.0}
    previous = {}
    heap = [(0.0, source)]
    while heap:
        dist, node = heapq.heappop(heap)
        if dist > distances[node]:
            continue
        for neighbor, length in adjacency[node]:
            candidate = dist + length
            if candidate < distances.get(neighbor, math.inf):
                distances[neighbor] = candidate
                previous[neighbor] = node
                heapq.heappush(heap, (candidate, neighbor))
    return distances, previous


def _rebuild_path(previous, source, target):
    path = [target]
    while path[-1] != source:
        path.append(previous[path[-1]])
    return path[::-1]
