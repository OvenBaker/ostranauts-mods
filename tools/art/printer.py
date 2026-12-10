"""Draws the T-Inker Surface Printer's item art for Tinker & Tailor: 16x16, original art.
A T-shaped hand tool: a grip on top, a wide print head below with its three pigment windows.
Usage: python3 printer.py outdir"""
import sys, os
from PIL import Image

ROWS = [  # G grip, L status light, B body, C M Y pigment windows, D print strip, N wet ink, . clear
    "................",
    ".......GG.......",
    "......GGGG......",
    "......GLLG......",
    "......GGGG......",
    "......GGGG......",
    ".......BB.......",
    ".......BB.......",
    "......BBBB......",
    "..BBBBBBBBBBBB..",
    ".BBCCBBMMBBYYBB.",
    ".BBCCBBMMBBYYBB.",
    ".BBBBBBBBBBBBBB.",
    ".DDDDDDDDDDDDDD.",
    "..N.N.N.N.N.N...",
    "................",
]
PAL = {"G": (47, 160, 150), "L": (120, 240, 150), "B": (217, 221, 224), "C": (63, 182, 217), "M": (217, 74, 154),
       "Y": (242, 200, 58), "D": (47, 160, 150), "N": (236, 236, 228)}
im = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
for y, row in enumerate(ROWS):
    assert len(row) == 16, (y, len(row))
    for x, ch in enumerate(row):
        if ch in PAL: im.putpixel((x, y), PAL[ch] + (255,))
im.save(os.path.join(sys.argv[1], "kit_item.png"))
