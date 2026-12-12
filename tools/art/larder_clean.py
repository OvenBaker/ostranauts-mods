#!/usr/bin/env python3
"""Make Larder's delivered art game-ready. The pictures in Larder/art/codex are generated at final
size but with soft edges and thousands of colours. The game's finished item art (the grinder, the laser torch, the crate) has hard edges and a few
hundred colours, so each picture is cut to fully opaque or fully clear and reduced to 160 colours
(portraits) or 24 (16x16 deck sprites). Writes Larder/res/."""
import glob, os
import numpy as np
from PIL import Image

HERE = os.path.dirname(__file__)
SRC = os.path.join(HERE, '..', '..', 'Larder', 'art', 'codex')
OUT = os.path.join(HERE, '..', '..', 'Larder', 'res')

def clean(im, colours):
    a = np.asarray(im.convert('RGBA')).copy()
    solid = a[..., 3] >= 128
    rgb = Image.fromarray(a[..., :3], 'RGB').quantize(colours, method=Image.MEDIANCUT, dither=Image.NONE).convert('RGB')
    out = np.dstack([np.asarray(rgb), np.where(solid, 255, 0).astype(np.uint8)])
    out[~solid] = 0
    return Image.fromarray(out, 'RGBA')

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    for f in sorted(glob.glob(os.path.join(SRC, '*.png'))):
        name = os.path.basename(f)
        clean(Image.open(f), 160 if name.endswith('Port.png') else 24).save(os.path.join(OUT, name))
