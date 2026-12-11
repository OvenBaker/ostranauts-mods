"""Draws the T-Inker Surface Printer item art for Tinker & Tailor: 32x16 (two tiles, like the angle grinder), original art.
Drawn with the game's own tool palette and shading: light upper edge, mid body, dark underside, ribbed black rubber
for the grips, a yellow collar where the head joins. A closed grip at the back in line with the body (like a
hacksaw's), a thin carry handle on top, three pigment bands, a small display, and a snout angled down to the deck.
Usage: python3 printer.py outdir [preview.png]"""
import sys, os
from PIL import Image

L, P, M = (218, 209, 210), (173, 164, 165), (124, 115, 116)     # metal: light, mid, shade
J, F, D = (89, 85, 85), (62, 62, 62), (66, 62, 63)
Q, U = (31, 31, 31), (43, 43, 43)                                # rubber
K, E = (255, 213, 45), (167, 136, 0)                             # collar
H = (150, 138, 126)
im = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
def px(x, y, c): im.putpixel((x, y), c + (255,))
def row(y, x0, x1, c):
    for x in range(x0, x1 + 1): px(x, y, c)

# carry handle: thin, like the welder's
row(0, 12, 22, M)
for y in (1, 2): px(12, y, J); px(22, y, J)
# body, cols 8 to 24, rows 3 to 8
row(3, 8, 24, L)
for y in (4, 5, 6): row(y, 8, 24, P)
row(7, 8, 24, M)
row(8, 8, 21, J)
# pigment bands, each lit from above
for x, (hi, mid, lo) in ((10, ((112, 164, 186), (84, 138, 162), (60, 104, 124))),
                         (13, ((180, 116, 150), (156, 90, 124), (120, 66, 94))),
                         (16, ((206, 178, 106), (186, 154, 80), (146, 118, 56)))):
    for dx in (0, 1):
        px(x + dx, 4, hi); px(x + dx, 5, mid); px(x + dx, 6, mid); px(x + dx, 7, lo)
# display
row(4, 19, 23, Q); row(5, 19, 23, Q)
px(20, 4, (72, 254, 8)); px(22, 5, L)
# collar
for y in (3, 4, 5): px(25, y, K)
for y in (6, 7, 8): px(25, y, E)
# nose, tapering, then the snout raked down to the deck
row(4, 26, 26, L); row(5, 26, 27, L); row(6, 26, 28, P); row(7, 26, 29, P); row(8, 22, 29, M)
row(9, 23, 30, M); row(10, 24, 30, M); row(11, 25, 30, J); row(12, 25, 30, J)
for x, y in ((22, 8), (23, 9), (24, 10)): px(x, y, D)              # shaded leading edge
for x, y in ((27, 5), (28, 6), (29, 7), (30, 9), (30, 10)): px(x, y, L if y < 8 else P)   # lit outer edge
row(13, 25, 30, Q)                                                 # print face
for x in (26, 28, 30): px(x, 14, (236, 234, 226))                  # wet ink
# rear grip: a closed loop of ribbed rubber, in line with the body
for y in range(3, 13):
    for x in range(1, 8):
        if 3 <= x <= 5 and 5 <= y <= 10: continue
        if (x, y) in ((1, 3), (1, 12), (7, 12)): continue
        px(x, y, F if x == 1 or (x in (6, 7) and y % 2 == 0 and y > 8) else U)
for y in (5, 7, 9): px(2, y, F)                                    # ribs on the back of the loop
row(3, 2, 7, J)                                                    # light catching the top of the loop

OUT = sys.argv[1]
im.save(os.path.join(OUT, "kit_item.png"))
if len(sys.argv) > 2:
    S = 12
    game = "/mnt/user-data/uploads/common--Ostranauts/Ostranauts_Data/StreamingAssets/images/"
    names = [game + "ItmToolDrill01Full.png", os.path.join(OUT, "stitcher_gott.png"), game + "ItmToolWelder01Full.png",
             game + "ItmToolGrinder02Full.png", os.path.join(OUT, "kit_item.png")]
    ims = [Image.open(n).convert("RGBA") for n in names]
    W = sum(i.width * S + 16 for i in ims) + 16
    sheet = Image.new("RGBA", (W, 16 * S + 32), (40, 40, 40, 255))
    x = 16
    for i in ims:
        tile = Image.new("RGBA", (i.width * S, 16 * S), (22, 22, 22, 255))
        tile.alpha_composite(i.resize((i.width * S, 16 * S), Image.NEAREST))
        sheet.paste(tile, (x, 16)); x += i.width * S + 16
    sheet.save(sys.argv[2])
