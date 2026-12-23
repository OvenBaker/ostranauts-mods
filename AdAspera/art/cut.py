#!/usr/bin/env python3
"""Cuts the paintings in AdAspera/art/ to what goes in the DLL (AdAspera/res/): the globe cropped to its disc, both tinted
towards the game's own globe and saved as JPEG. Prints the figures PlanetScene.Bodies needs. Draws nothing: the pictures are
painted (BRIEF.md). Usage: cut.py Venus R G B (the lit colour of the game's globe) and, if wanted,
how far to go towards it (0.75 as standard; less for a world of many colours) and how
much of its colour to keep (1 as standard), or cut.py Saturn-rings, which reads the
rings' colour and thickness from the inside out off the painting and saves them as a strip."""
import os, sys
import numpy as np
from PIL import Image
here = os.path.dirname(os.path.abspath(__file__)); name = sys.argv[1]
def find(f): p = os.path.join(here, f); return p if os.path.exists(p) else p[:-4] + '.jpg'
load = lambda f: np.asarray(Image.open(find(f)).convert('RGB')).astype(np.float32) / 255
out = lambda f: os.path.join(here, '..', 'res', f)
def body(a):                                                     # what is not black space: the largest stretch of each row and column, so that a stray speck does not count
    m = a.max(2) > .045; m &= (m.mean(1) > .02)[:, None]; return m & (m.mean(0) > .02)[None, :]
def disc(m):
    ys, xs = np.where(m); return (xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2, (xs.max() - xs.min() + ys.max() - ys.min()) / 4
if name.endswith('-rings'):
    a = load(name + '.png'); cx, cy, r = disc(a.max(2) > .1); n = 1024; t = np.linspace(0, 2 * np.pi, 1440, endpoint=False)
    rho = np.linspace(.45, 1.02, 2400); line = np.array([np.median(a[np.clip((cy + q * r * np.sin(t)).round().astype(int), 0, a.shape[0] - 1), np.clip((cx + q * r * np.cos(t)).round().astype(int), 0, a.shape[1] - 1)], 0) for q in rho])
    on = np.where(line.max(1) > .05)[0]; i, o = rho[on[0]], rho[on[-1]]; line = np.array([np.interp(np.linspace(i, o, n), rho, line[:, c]) for c in range(3)]).T
    solid = np.clip(line.max(1) / .62, 0, 1) ** .8; colour = np.clip(line / np.maximum(solid, .02)[:, None], 0, 1)
    strip = np.repeat((np.concatenate([colour, solid[:, None]], 1)[None] * 255 + .5).astype('uint8'), 4, 0); Image.fromarray(strip, 'RGBA').save(out('View' + name.replace('-rings', 'Rings') + '.png')); print('rings: inner edge %.3f of the outer' % (i / o)); sys.exit()
want = np.array([float(x) for x in sys.argv[2:5]]) / 255
far = float(sys.argv[5]) if len(sys.argv) > 5 else .75
keep = float(sys.argv[6]) if len(sys.argv) > 6 else 1
def tint(a, m): a = np.clip(a * (1 + (want / a[m].mean(0) - 1) * far), 0, 1); grey = a.mean(2, keepdims=True); return grey + (a - grey) * keep
def save(a, f): Image.fromarray((a * 255 + .5).astype('uint8')).save(out(f), quality=88)
g = load(name + '-globe.png'); m = body(g); cx, cy, r = disc(m); g = tint(g, m)
k = int(r * .985); save(g[int(cy) - k:int(cy) + k, int(cx) - k:int(cx) + k], 'View' + name + 'Globe.jpg')
l = load(name + '-low.png'); n = l.shape[0]; m = body(l); l = tint(l, m); edge = [np.where(m[:, c])[0].max() for c in (5, n // 2, n - 6)]
sag = edge[1] - (edge[0] + edge[2]) / 2; h = (n - 11) / 2; R = (h * h + sag * sag) / (2 * sag); save(l, 'View' + name + 'Low.jpg')
print('%s: globe %d of %d, off centre %.3f %.3f; low: LowR = %.4f, LowCy = %.4f, edge %s' % (name, 2 * k, g.shape[0], cx / g.shape[1] - .5, cy / g.shape[0] - .5, R / n, (edge[1] - R) / n, edge))
