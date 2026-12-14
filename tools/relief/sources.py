"""Download only the public Copernicus GLO-30 cells needed for this game."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import hashlib
import subprocess

ROOT = Path(__file__).resolve().parents[2]
CACHE = ROOT / 'Verification' / 'DEM'
BASE = 'https://copernicus-dem-30m.s3.amazonaws.com/'
ASSETS = ROOT / 'Hormuz.Unity' / 'Assets' / 'Passage' / 'Resources'


def fetch(name):
    target = CACHE / name.split('/')[-1]
    if not target.exists():
        temp = target.with_suffix('.part')
        subprocess.run(['curl', '-fsS', '--retry', '3', '--max-time', '180',
                        BASE + name, '-o', str(temp)], check=True)
        temp.replace(target)
    print(target.name, target.stat().st_size, flush=True)
    return target


def key(lat, lon):
    return f'Copernicus_DSM_COG_10_N{lat:02}_00_E{lon:03}_00_DEM'


def download(cell):
    tile = key(*cell)
    path = fetch(f'{tile}/{tile}.tif')
    with path.open('rb') as src:
        return hashlib.file_digest(src, 'sha256').hexdigest() + '  ' + path.name


if __name__ == '__main__':
    CACHE.mkdir(exist_ok=True, parents=True)
    available = set(fetch('tileList.txt').read_text().splitlines())
    # Bounds of the corridor by degree of latitude, west and east inclusive.
    bounds = {29: (49, 51), 28: (49, 52), 27: (50, 57), 26: (51, 57),
              25: (52, 60), 24: (56, 61), 23: (57, 62), 22: (60, 62)}
    cells = [(lat, lon) for lat, (west, east) in bounds.items()
             for lon in range(west, east + 1) if key(lat, lon) in available]
    cells.sort(key=lambda c: c not in [(29, 50), (26, 56), (26, 55), (25, 56)])
    with ThreadPoolExecutor(4) as pool:
        hashes = sorted(pool.map(download, cells))
    manifest = Path(__file__).with_name('sha256.txt')
    content = '\n'.join(hashes) + '\n'
    if manifest.exists() and manifest.read_text() != content:
        raise ValueError('Source list or checksum changed. Review before regenerating.')
    manifest.write_text(content, newline='\n')
