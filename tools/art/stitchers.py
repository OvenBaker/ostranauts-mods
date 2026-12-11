"""Draws the Gott Portable Stitcher item art for Tinker & Tailor: 16x16, original art.
Built to the proportions and palette of the game's own Gott tools: a six by six body in Gott teal, a three pixel
haft raked back from it, a battery foot, shaded metal with a light upper edge. A short sewing head with a small curved needle stands where
the drill has its chuck, and a thread spool sits on top.
Usage: python3 stitchers.py outdir"""
import sys, os
from PIL import Image

OUT = sys.argv[1]
ROWS = [
    ".........hh.....",
    ".........nn.....",
    "........aaaaaa..",
    "..cpkNNNaagaga..",
    "..mpeaaafalalamm",
    "..mmexxxfaaaaapp",
    ".lbj....aaaaaamm",
    ".l......paaaaa..",
    "..ll.....pmmm...",
    "..........fmm...",
    "...........fmm..",
    "...........fmm..",
    "............fmm.",
    "...........aaaaa",
    "...........fffff",
    "................",
]
PAL = {
    "a": (15, 108, 97), "x": (9, 98, 88), "N": (92, 135, 130),       # Gott teal: body, shade, light
    "k": (255, 213, 45), "e": (167, 136, 0),                           # yellow collar
    "h": (231, 203, 156), "n": (196, 180, 165),                        # thread spool
    "l": (218, 209, 210), "p": (173, 164, 165), "m": (124, 115, 116),  # metal, light to mid
    "c": (150, 138, 126), "j": (89, 85, 85), "b": (74, 70, 66), "f": (62, 62, 62),
    "g": (81, 35, 18),
}
im = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
for y, row in enumerate(ROWS):
    assert len(row) == 16, (y, len(row))
    for x, ch in enumerate(row):
        if ch != ".": im.putpixel((x, y), PAL[ch] + (255,))
im.save(os.path.join(OUT, "stitcher_gott.png"))
