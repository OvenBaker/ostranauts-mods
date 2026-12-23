#!/usr/bin/env python3
"""Cuts the paintings in AdAspera/art/ to what goes in the DLL (AdAspera/res/): the globe cropped to its disc, both tinted
towards the game's own globe and saved as JPEG. Prints the figures PlanetScene.Bodies needs. Usage: cut.py Venus R G B
(the lit colour of the game's globe). Draws nothing: the pictures are painted (BRIEF.md)."""
import os, sys
import numpy as np
from PIL import Image
here = os.path.dirname(os.path.abspath(__file__)); name = sys.argv[1]; want = np.array([float(x) for x in sys.argv[2:5]]) / 255
load = lambda f: np.asarray(Image.open(os.path.join(here, f)).convert('RGB')).astype(np.float32) / 255
def tint(a, m): return np.clip(a * (1 + (want / a[m].mean(0) - 1) * .75), 0, 1)
def save(a, f): Image.fromarray((a * 255 + .5).astype('uint8')).save(os.path.join(here, '..', 'res', f), quality=93, subsampling=0)
g = load(name + '-globe.png'); m = g.max(2) > .25; ys, xs = np.where(m); g = tint(g, m)
r = (xs.max() - xs.min() + ys.max() - ys.min()) / 4; cx, cy = (xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2
k = int(r * .985); save(g[int(cy) - k:int(cy) + k, int(cx) - k:int(cx) + k], 'View' + name + 'Globe.jpg'); print('globe', 2 * k)
l = load(name + '-low.png'); n = l.shape[0]; m = l.max(2) > .3; l = tint(l, m); edge = [np.where(m[:, c])[0].max() for c in (5, n // 2, n - 6)]
sag = edge[1] - (edge[0] + edge[2]) / 2; h = (n - 11) / 2; R = (h * h + sag * sag) / (2 * sag); save(l, 'View' + name + 'Low.jpg')
print('low: radius %.4f, centre %.4f from the top, of the picture side' % (R / n, (edge[1] - R) / n))
