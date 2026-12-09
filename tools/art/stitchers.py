"""Draws the portable stitcher item art for Tinker & Tailor, one per brand: 16x16, original art.
Usage: python3 stitchers.py outdir"""
import sys, os
from PIL import Image

OUT = sys.argv[1]
ROWS = [  # B body, D dark trim, G grip, M metal, N needle, L battery light, . clear
    "................",
    "................",
    "..BBBBBBBBBB....",
    ".BBBBBBBBBBBBM..",
    ".BDDBBBBBBLBBMM.",
    ".BBBBBBBBBBBBMN.",
    "..BBBBBBBBBB.MN.",
    "....GGGB.....MN.",
    "....GGG......N..",
    "....GGG......N..",
    "...GGGG.........",
    "...GGG..........",
    "..DDDDD.........",
    "..DDDDD.........",
    "................",
    "................",
]
BRANDS = {  # body, dark trim
    "gott": ((226, 172, 40), (60, 52, 30)),
    "halvorson": ((196, 62, 48), (62, 30, 28)),
    "weber": ((70, 120, 190), (28, 40, 66)),
}
for name, (body, dark) in BRANDS.items():
    pal = {"B": body, "D": dark, "G": (52, 54, 58), "M": (168, 172, 178), "N": (230, 232, 236), "L": (120, 240, 150)}
    im = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    for y, row in enumerate(ROWS):
        for x, ch in enumerate(row):
            if ch in pal: im.putpixel((x, y), pal[ch] + (255,))
    im.save(os.path.join(OUT, "stitcher_" + name + ".png"))
