"""Check the painted pictures in art/out/console-wide without running the painters (build.py, then worn.py). Set GAME to the game's folder: they are compared with its own."""
import os
import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve()
OUT, RES = HERE.parents[2]/'out'/'console-wide', HERE.parents[3]/'res'
STOCK = Path(os.environ['GAME'])/'Ostranauts_Data/StreamingAssets/images'
NAME, GLOW = 'ItmTsStationNavWide', 'ItmLitTsStationNavWide'
FORMS = ('', 'Dmg', 'Loose', 'DmgLoose', 'Worn', 'WornLoose')
FLAT = (127, 127, 255)


def read(path):
    return np.array(Image.open(path).convert('RGBA'))


def blocks(a):
    """Every 6 x 6 window that is not one plain colour."""
    a = a.copy()
    a[a[:, :, 3] == 0] = 0
    for y in range(a.shape[0]-5):
        for x in range(a.shape[1]-5):
            b = a[y:y+6, x:x+6]
            if (b != b[0, 0]).any():
                yield b.tobytes(), (x, y)


bad = []
files = [NAME+f+n for f in FORMS for n in ('', 'n') if f+n != 'WornLoosen'] + [GLOW]
out = {f: read(OUT/(f+'.png')) for f in files}
for f, a in out.items():
    if a.shape != (48, 48, 4):
        bad.append(f'{f}: size {a.shape}')
    if not np.array_equal(a, read(RES/(f+'.png'))):
        bad.append(f'{f}: not the picture in res')
solid = {f: out[NAME+f][:, :, 3] > 0 for f in FORMS}
if not np.array_equal(solid['Dmg'], solid['']):
    bad.append('damaged: not the fitted outline')
if not np.array_equal(solid['Worn'], solid['']):
    bad.append('worn: not the fitted outline')
if any(not np.array_equal(solid[f], solid['Loose']) for f in ('DmgLoose', 'WornLoose')):
    bad.append('the packed forms differ in outline')
if (out[GLOW][:, :, 3] > 0)[~solid['']].any():
    bad.append('light outside the console')
for f in FORMS:
    if not np.isin(out[NAME+f][:, :, 3], (0, 255)).all():
        bad.append(f'{f}: half-transparent pixels')
    if f == 'WornLoose':
        continue        # a packed one keeps its own normal map
    n = out[NAME+f+'n']
    if not (n[:, :, 3] == 255).all() or not (n[~solid[f]][:, :3] == FLAT).all():
        bad.append(f'{f}n: not opaque, or not flat outside')
    length = np.linalg.norm((n[:, :, :3].astype(float)-127)/(127, 127, 128), axis=2)
    if (abs(length-1) > .03).any():
        bad.append(f'{f}n: vectors not of length 1')
stock = {k for p in STOCK.glob('*StationNav01*.png') for k, _ in blocks(read(p))}
if not stock:
    bad.append('no stock pictures found to compare with')
for f in FORMS:
    copied = [at for k, at in blocks(out[NAME+f]) if k in stock]
    if copied:
        bad.append(f'{f}: {len(copied)} blocks of 6 x 6 are the stock console\'s own, first at {copied[0]}')
print(*(bad or [f'{len(files)} files passed']), sep='\n')
sys.exit(1 if bad else 0)
