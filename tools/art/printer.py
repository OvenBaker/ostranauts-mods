"""Draws the T-Inker Surface Printer's item art for Tinker & Tailor: 32x16 (two tiles wide, one
high, like the game's angle grinder), original art. A ring grip at one end, and a print bar with a
small screen and three pigment windows. Muted colours, to sit with the game's own tools.
Usage: python3 printer.py outdir [sheet.png]"""
import sys, os
from PIL import Image, ImageDraw

PAL = {"B": (168, 172, 168), "T": (84, 104, 110), "K": (98, 102, 106), "C": (92, 134, 150), "M": (150, 92, 120),
       "Y": (178, 150, 84), "S": (124, 152, 160), "N": (196, 198, 190), "L": (120, 176, 128)}
SIDE = """
................................
................................
...TTTTTT.......................
..TT....TT......BBBBBBBBBBBBBB..
.TT......TT....BBBBBBBBBBBBBBBB.
.T........T...BBSSSSSBBBBBBLBBB.
.T........TTTTBBSSSSSBBBBBBBBBB.
.T........TTTTBBBBBBBBBBBBBBBBB.
.T........T...BBCCCBBMMMBBYYYBB.
.TT......TT...BBCCCBBMMMBBYYYBB.
..TT....TT....BBBBBBBBBBBBBBBBB.
...TTTTTT.....KKKKKKKKKKKKKKKKK.
...............N.N.N.N.N.N.N.N..
................................
................................
................................"""
TOP = """
............TTTTTT..............
...........TT....TT.............
...........T......T.............
...........T......T.............
...........TT....TT.............
............TTTTTT..............
..............BB................
..BBBBBBBBBBBBBBBBBBBBBBBBBBBB..
.BBBCCCCBBBBBMMMMBBBBBYYYYBBBBB.
.BBBCCCCBBBBBMMMMBBBBBYYYYBBBBB.
.BBBBBBBBBBBBBBBBBBBBBBBBBBBBBB.
.KKKKKKKKKKKKKKKKKKKKKKKKKKKKKK.
..N.N.N.N.N.N.N.N.N.N.N.N.N.N...
................................
................................
................................"""

def draw(art):
    rows = [r.ljust(32, ".")[:32] for r in art.strip("\n").split("\n")]
    assert len(rows) == 16, len(rows)
    im = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch in PAL: im.putpixel((x, y), PAL[ch] + (255,))
    return im

draw(SIDE).save(os.path.join(sys.argv[1], "kit_item.png"))
if len(sys.argv) > 2:
    S = 10
    sheet = Image.new("RGB", (70 * S, 22 * S), (58, 60, 62))
    d = ImageDraw.Draw(sheet)
    for i, (name, art) in enumerate((("1", SIDE), ("2", TOP))):
        im = draw(art).resize((32 * S, 16 * S), Image.NEAREST)
        # slot lines, to show the two tiles
        d.rectangle([(1 + i * 35) * S, 1 * S, (33 + i * 35) * S, 17 * S], outline=(90, 92, 94))
        d.line([(17 + i * 35) * S, 1 * S, (17 + i * 35) * S, 17 * S], fill=(90, 92, 94))
        sheet.paste(im, ((1 + i * 35) * S, 1 * S), im)
        d.text(((16 + i * 35) * S, 18.6 * S), name, fill=(242, 230, 196))
    sheet.save(sys.argv[2])
