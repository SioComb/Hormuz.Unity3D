"""Reproject GLO-30 into the game's east/north lattice, in metres."""
import gzip
import json
import re
import struct
from functools import lru_cache

import numpy as np
import rasterio
import shapely as geo

from sources import CACHE, ASSETS, key

RADIUS = 6371008.8
LAT = np.radians(26.4)
CELL = 30
N = 192
SPAN = N * CELL


def project(points):
    lon, lat = np.radians(np.asarray(points)).T
    delta = lon - np.radians(56.32)
    x = np.cos(lat) * np.sin(delta)
    z = np.cos(LAT) * np.sin(lat) - np.sin(LAT) * np.cos(lat) * np.cos(delta)
    sine = np.hypot(x, z)
    return np.column_stack((x, z)) * (RADIUS * np.arcsin(sine) / sine)[:, None]


def inverse(x, z):
    distance = np.hypot(x, z)
    angle = distance / RADIUS
    s = np.sinc(angle / np.pi) / RADIUS
    lat = np.arcsin(np.cos(angle) * np.sin(LAT) + z * s * np.cos(LAT))
    lon = np.arctan2(x * s, np.cos(angle) * np.cos(LAT) - z * s * np.sin(LAT))
    return np.degrees(lon) + 56.32, np.degrees(lat)


@lru_cache(8)
def source(lat, lon):
    name = key(lat, lon)
    path = CACHE / (name + '.tif')
    if not path.exists():
        if name in (CACHE / 'tileList.txt').read_text():
            raise FileNotFoundError(path)
        return np.zeros((3600, 3600), dtype='float32')
    with rasterio.open(path) as src:
        assert src.shape == (3600, 3600)
        assert np.allclose(src.xy(0, 0), (lon, lat + 1), atol=1e-7, rtol=0)
        return src.read(1)


def samples(x, y):
    # AWS omits duplicate east/south pixels. Resolve each corner independently.
    west, north = x // 3600, (y + 3599) // 3600
    ids = north * 1000 + west
    result = np.zeros(x.shape, dtype='float32')
    for code in np.unique(ids):
        n, w = divmod(int(code), 1000)
        mask = ids == code
        result[mask] = source(n - 1, w)[n * 3600 - y[mask], x[mask] - w * 3600]
    return result


def elevation(x, z):
    lon, lat = inverse(x, z)
    u, v = lon * 3600, lat * 3600
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    a, b = u - i, v - j
    low = samples(i, j) * (1 - a) + samples(i + 1, j) * a
    high = samples(i, j + 1) * (1 - a) + samples(i + 1, j + 1) * a
    return low * (1 - b) + high * b


def build():
    coast = json.loads((ASSETS / 'Coastline.json').read_text(encoding='utf-8'))
    rings = [geo.Polygon(project(f['geometry']['coordinates'][0]).astype('float32'))
             for f in coast['features']]
    for ring in rings:
        geo.prepare(ring)
    index = geo.STRtree(rings)
    guide = (ASSETS.parent / 'Voyage.cs').read_text(encoding='utf-8')
    pairs = re.findall(r'Coast.Project\(([\d.]+), ([\d.]+)\)', guide)
    route = geo.LineString(project(np.array(pairs, dtype=float)))
    assert len(pairs) == 10
    x0, z0, x1, z1 = route.bounds
    chunks = []
    for ix in range(int(x0 // SPAN) - 12, int(x1 // SPAN) + 13):
        for iz in range(int(z0 // SPAN) - 12, int(z1 // SPAN) + 13):
            west, south = ix * SPAN, iz * SPAN
            box = geo.box(west, south, west + SPAN, south + SPAN)
            if route.distance(box) > 60000:
                continue
            ids = index.query(box, predicate='intersects')
            if not len(ids):
                continue
            east = west + np.arange(N + 1) * CELL
            north = south + np.arange(N + 1)[:, None] * CELL
            land = np.zeros((N + 1, N + 1), dtype=bool)
            for i in ids:
                land |= geo.contains_xy(rings[i], east, north)
            if not land.any():
                continue
            row, col = np.nonzero(land)
            heights = elevation(east[col], north[row, 0])
            # Keep the same dry/wet mask as Pilot, even where the DSM sees ocean.
            grid = np.zeros(land.shape, dtype='<i2')
            grid[land] = np.rint(heights).clip(1, 5000)
            delta = np.diff(grid, axis=1, prepend=np.int16(0))
            chunks.append((ix, iz, gzip.compress(delta.tobytes(), compresslevel=3, mtime=0)))
        if ix % 20 == 0:
            print(ix, len(chunks), sum(len(c) for _, _, c in chunks), flush=True)
    output = ASSETS / 'Relief.bytes'
    with output.open('wb') as out:
        out.write(struct.pack('<4siii', b'DEM1', CELL, N, len(chunks)))
        for ix, iz, chunk in chunks:
            out.write(struct.pack('<iii', ix, iz, len(chunk)))
            out.write(chunk)
    print(len(chunks), 'land tiles,', output.stat().st_size, 'bytes')


if __name__ == '__main__':
    build()
