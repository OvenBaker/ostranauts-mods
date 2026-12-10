"""Draws the T-Inker Surface Printer's item art for Tinker & Tailor: 32x16 (two tiles wide, one
high, like the game's angle grinder), original art. Side view: a closed grip at the back in line with the body (like a hacksaw's),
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
# top handle: a bar on two posts, with room for fingers under it
d.rectangle([12, 0, 23, 1], fill=K)
d.rectangle([12, 2, 13, 3], fill=K)
d.rectangle([22, 2, 23, 3], fill=K)
# body, and the snout angled down to the deck
d.polygon([(7, 4), (24, 4), (28, 8), (28, 9), (7, 9)], fill=B)
d.polygon([(21, 9), (28, 9), (30, 13), (25, 13)], fill=B)
d.line([(8, 9), (20, 9)], fill=SH)                      # underside in shade
d.line([(25, 14), (30, 14)], fill=D)                    # print face
for x in (26, 28, 30): im.putpixel((x, 15), N + (255,))  # wet ink
# grip at the back, in line with the body, closed like a hacksaw's: a loop the hand goes through
d.rectangle([1, 4, 8, 13], fill=T)
d.rectangle([3, 6, 6, 11], fill=(0, 0, 0, 0))            # the opening
for x, y in ((1, 4), (1, 13), (8, 13)): im.putpixel((x, y), (0, 0, 0, 0))   # rounded corners
# three pigment bands, and the name in lettering too small to read
for x, c in ((10, C), (13, M), (16, Y)): d.rectangle([x, 5, x + 1, 8], fill=c)
for x in (19, 21, 22, 24, 25): im.putpixel((x, 6), D + (255,))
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
