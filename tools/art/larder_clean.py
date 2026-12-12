#!/usr/bin/env python3
"""Make Larder's delivered art game-ready. The pictures in Larder/art/codex are generated at final
size but with soft edges and thousands of colours. The game's finished item art (the grinder, the laser torch, the crate) has hard edges and a few
hundred colours, so each picture is cut to fully opaque or fully clear and reduced to 160 colours
(portraits) or 24 (16x16 deck sprites), and each portrait is also set in the paper doll's frame as the
in-hand picture. Writes Larder/res/."""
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
        done = clean(Image.open(f), 160 if name.endswith('Port.png') else 24)
        done.save(os.path.join(OUT, name))
        # In the hand: the game's paper doll takes a 968x1200 frame with the item where the left hand
        # is. Its own food sits there at portrait size, centred about (727, 605).
        if name.endswith('Port.png') and not name.startswith('ItmLdBox'):
            frame = Image.new('RGBA', (968, 1200), (0, 0, 0, 0))
            frame.alpha_composite(done, (727 - done.size[0] // 2, 605 - done.size[1] // 2))
            frame.save(os.path.join(OUT, name[:-8] + 'Held.png'))
