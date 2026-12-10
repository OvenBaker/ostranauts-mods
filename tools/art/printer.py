"""Draws the T-Inker Surface Printer's item art for Tinker & Tailor: 32x16 (two tiles wide, one
high, like the game's angle grinder), original art. Side view: a hand-contoured grip at the back,
a second handle on top for pressing it to the deck, an angled snout, three pigment bands and a
line of lettering too small to read. Muted colours, to sit with the game's own tools.
Usage: python3 printer.py outdir [preview.png]"""
import sys, os
from PIL import Image, ImageDraw

B, T, K = (168, 172, 168), (84, 104, 110), (98, 102, 106)
C, M, Y = (92, 134, 150), (150, 92, 120), (178, 150, 84)
D, N, SH = (70, 76, 80), (196, 198, 190), (136, 140, 138)

im = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
# top handle: a bar on two posts
d.rectangle([10, 1, 21, 2], fill=K)
d.rectangle([10, 3, 11, 3], fill=K)
d.rectangle([20, 3, 21, 3], fill=K)
# grip at the back, raked, with finger grooves down its front
d.polygon([(4, 9), (9, 9), (7, 14), (2, 14)], fill=T)
for x, y in ((8, 10), (7, 12)): im.putpixel((x, y), (0, 0, 0, 0))
d.point([(8, 11), (7, 13)], fill=T)
# body, and the snout angled down to the deck
d.polygon([(5, 4), (23, 4), (27, 8), (27, 9), (5, 9)], fill=B)
d.polygon([(20, 9), (27, 9), (30, 13), (24, 13)], fill=B)
d.line([(5, 9), (19, 9)], fill=SH)                      # underside in shade
d.line([(24, 14), (30, 14)], fill=D)                    # print face
for x in (25, 27, 29): im.putpixel((x, 15), N + (255,))  # wet ink
# three pigment bands, and the name in lettering too small to read
for x, c in ((7, C), (10, M), (13, Y)): d.rectangle([x, 5, x + 1, 8], fill=c)
for x in (16, 18, 19, 21, 22): im.putpixel((x, 6), D + (255,))
im.save(os.path.join(sys.argv[1], "kit_item.png"))
if len(sys.argv) > 2:
    S = 12
    sheet = Image.new("RGB", (34 * S, 18 * S), (58, 60, 62))
    g = ImageDraw.Draw(sheet)
    g.rectangle([S, S, 33 * S, 17 * S], outline=(90, 92, 94))
    g.line([17 * S, S, 17 * S, 17 * S], fill=(90, 92, 94))
    big = im.resize((32 * S, 16 * S), Image.NEAREST)
    sheet.paste(big, (S, S), big)
    sheet.save(sys.argv[2])
