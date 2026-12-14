"""Check the actual compressed payload, including every shared tile border."""
import gzip
import struct

import numpy as np

from sources import ASSETS


def check():
    edges = {}
    peak = 0
    with (ASSETS / 'Relief.bytes').open('rb') as src:
        magic, cell, n, count = struct.unpack('<4siii', src.read(16))
        assert (magic, cell, n) == (b'DEM1', 30, 192)
        for _ in range(count):
            x, z, length = struct.unpack('<iii', src.read(12))
            raw = gzip.decompress(src.read(length))
            grid = np.frombuffer(raw, dtype='<i2').reshape(n + 1, n + 1).cumsum(axis=1)
            assert (x, z) not in edges and grid.min() >= 0 and grid.max() > 0
            peak = max(peak, grid.max())
            edges[x, z] = (grid[:, 0].copy(), grid[:, -1].copy(), grid[0].copy(), grid[-1].copy())
        assert not src.read(1)
    pairs = 0
    for (x, z), (_, east, _, north) in edges.items():
        for key, i, edge in [((x + 1, z), 0, east), ((x, z + 1), 2, north)]:
            if key in edges:
                assert np.array_equal(edge, edges[key][i]), key
                pairs += 1
    print(f'{count} tiles, {pairs} shared edges, maximum {peak} m')


if __name__ == '__main__':
    check()
