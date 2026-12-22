#!/usr/bin/env python3
"""The shoulder clip's two paper-doll pictures: the click area (plain white) and the marker shown over it (a yellow disc
in a ring), in the format of the game's own HB... pictures: 968 x 1200, clear apart from the shape. Not artwork.
Usage: hitbox.py OUTPUT_FOLDER"""
import os, sys
from PIL import Image, ImageDraw

SIZE = (968, 1200)
AREA = (584, 176, 650, 242)             # where the lamps sit on the wearer's left shoulder (Gott's is drawn at x 588-634, y 189-237, Halvorson's at x 585-647, y 177-241)
S = 4                                   # drawn larger and brought down, for a soft edge
out = sys.argv[1]


def picture(draw, colour):
    w, h = AREA[2] - AREA[0], AREA[3] - AREA[1]
    mask = Image.new("L", (w * S, h * S), 0)
    draw(ImageDraw.Draw(mask), w * S, h * S)
    mask = mask.resize((w, h), Image.LANCZOS)
    im = Image.new("RGBA", SIZE, (0, 0, 0, 0))
    im.paste(Image.merge("RGBA", [Image.new("L", (w, h), c) for c in colour] + [mask]), AREA[:2])
    return im


def area(d, w, h):
    d.rounded_rectangle((0, 0, w - 1, h - 1), 12 * S, fill=255)


def marker(d, w, h):
    c, m = w // 2, h // 2
    for r, v in ((18, 255), (16, 0), (14, 255)):
        d.ellipse((c - r * S, m - r * S, c + r * S, m + r * S), fill=v)


picture(area, (255, 255, 255)).save(os.path.join(out, "HBasShoulder.png"), optimize=True)
picture(marker, (255, 210, 16)).save(os.path.join(out, "HBasShoulderIcon.png"), optimize=True)
