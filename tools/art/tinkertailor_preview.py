"""Draws the Workshop preview for Tinker & Tailor. Original art: the mod's own symbols, no game assets.
Usage: python3 tinkertailor_preview.py <TinkerTailor/res> out.png"""
import sys, os, random, math
from PIL import Image, ImageDraw, ImageFont

RES, OUT = sys.argv[1], sys.argv[2]
W = H = 1024
MONO_B = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf"
MONO = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf"
def font(path, size): return ImageFont.truetype(path, size)

BG = (9, 11, 16); WALL = (58, 62, 72); FLOOR = (30, 34, 43); GRID = (22, 25, 32)
AMBER = (255, 196, 61); CREAM = (240, 238, 228)
WHITE = (236, 236, 230); YELLOW = (240, 200, 40); RED = (214, 70, 60); BLUE = (86, 142, 220); GLOW = (150, 255, 170)

img = Image.new("RGBA", (W, H), BG + (255,))
d = ImageDraw.Draw(img, "RGBA")
rnd = random.Random(7)
for _ in range(260):
    x, y = rnd.randrange(W), rnd.randrange(H)
    d.point((x, y), fill=(220, 225, 235, rnd.choice([40, 70, 110])))

d.text((58, 46), "TINKER &", font=font(MONO_B, 104), fill=CREAM)
d.text((58, 154), "TAILOR", font=font(MONO_B, 104), fill=AMBER)
d.rectangle([58, 280, 560, 285], fill=AMBER)
d.text((58, 300), "Deck markings and crew patches", font=font(MONO, 29), fill=(205, 210, 220))

def symbol(name, colour, size, turns=0):
    s = Image.open(os.path.join(RES, name + ".png")).convert("RGBA").rotate(-90 * turns)
    s = s.resize((size, size), Image.NEAREST)
    tint = Image.new("RGBA", s.size, colour + (255,))
    tint.putalpha(s.split()[3].point(lambda a: int(a * 0.92)))
    return tint

# A lit cabin and a dark corridor, top-down, drawn small and enlarged so it keeps hard pixels. '#' wall, '.' deck, 'D' doorway.
import numpy as np
from PIL import ImageFilter
PLAN = ["##################",
        "#......#.........#",
        "#......#.........#",
        "#......D.........#",
        "#......D.........#",
        "#......#.........#",
        "#......#.........#",
        "##################"]
C, K = 16, 3                                  # a tile in art pixels, and how much it is enlarged
T = C * K; ox, oy = 80, 392
pw, ph = len(PLAN[0]) * C, len(PLAN) * C
rs = np.random.RandomState(11)
alb = np.zeros((ph, pw, 3), float)            # what the deck looks like fully lit
def tile(c, r, kind):
    x0, y0 = c * C, r * C
    if kind == "#":
        base = np.array([118, 124, 136], float)
        alb[y0:y0 + C, x0:x0 + C] = base + rs.randint(-5, 6, (C, C, 1))
        alb[y0, x0:x0 + C] += 26; alb[y0:y0 + C, x0] += 14                      # lit top and left
        alb[y0 + C - 1, x0:x0 + C] -= 40; alb[y0:y0 + C, x0 + C - 1] -= 28      # shaded bottom and right
        alb[y0 + 4:y0 + C - 4, x0 + 4:x0 + C - 4] -= 16                          # a recessed panel
    else:
        base = np.array([92, 98, 110], float) if kind == "." else np.array([78, 82, 92], float)
        alb[y0:y0 + C, x0:x0 + C] = base + rs.randint(-4, 5, (C, C, 1))
        alb[y0, x0:x0 + C] += 12; alb[y0:y0 + C, x0] += 7                       # plate edges
        alb[y0 + C - 1, x0:x0 + C] -= 22; alb[y0:y0 + C, x0 + C - 1] -= 16
        for dx, dy in ((2, 2), (C - 3, 2), (2, C - 3), (C - 3, C - 3)): alb[y0 + dy, x0 + dx] -= 26   # rivets
        if kind == "D": alb[y0:y0 + C, x0 + 7:x0 + 9] -= 30                     # the door's track
for r, row in enumerate(PLAN):
    for c, ch in enumerate(row): tile(c, r, ch)
glow = np.zeros((ph, pw, 3), float)           # what shines of itself
def put(name, c, r, colour, turns=0, tiles=1, luminous=False):
    sp = Image.open(os.path.join(RES, name + ".png")).convert("RGBA").rotate(-90 * turns)
    if tiles != 1: sp = sp.resize((C * tiles, C * tiles), Image.NEAREST)
    m = np.asarray(sp)[..., 3:4] / 255.0 * 0.92
    x0, y0 = int(c * C), int(r * C)
    reg = alb[y0:y0 + sp.height, x0:x0 + sp.width]
    reg[:] = reg * (1 - m) + np.array(colour, float) * m
    if luminous: glow[y0:y0 + sp.height, x0:x0 + sp.width] += np.array(colour, float) * m
FONT = {"A": "010101111101101", "I": "111010010010111", "R": "110101110101101", "L": "100100100100111", "O": "010101101101010", "C": "011100100100011", "K": "101101110101101"}
def letters(text, c, r, colour):
    for i, ch in enumerate(text):
        for k, bit in enumerate(FONT[ch]):
            if bit == "1":
                x, y = int(c * C) + i * 8 + 1 + (k % 3) * 2, int(r * C) + 3 + (k // 3) * 2
                alb[y:y + 2, x:x + 2] = colour
# The painted deck: hazard stripes at the doorway, glowing arrows down the dark corridor, a lettered label, an emblem.
for r in (1, 2, 5, 6): put("hazard", 6, r, (232, 190, 44))
for c in range(8, 16): put("arrow", c, 3, (150, 255, 170), 1, luminous=True)
for c in range(8, 16, 2): put("chevron", c, 4, (228, 228, 222), 1)
put("warn", 2, 1, (210, 66, 56)); put("bolt", 4, 1, (232, 190, 44)); put("no_entry", 3, 6, (210, 66, 56))
put("anchor", 12, 5, (84, 140, 220), 0, 2, luminous=True); put("star", 15, 1, (228, 228, 222))
letters("AIRLOCK", 1, 3.5, (236, 236, 230))
# Light: one lamp in the cabin, spilling through the doorway; the corridor is dark, so its luminous paint shows.
yy, xx = np.mgrid[0:ph, 0:pw]
lamp = np.clip(1.25 - np.hypot(xx - 3.6 * C, yy - 3.2 * C) / (6.5 * C), 0, 1) ** 1.4
room = (xx < 7 * C).astype(float)
spill = ((xx >= 7 * C) & (np.abs(yy - 4 * C) < 1.0 * C + (xx - 7 * C) * 0.55)).astype(float) * np.clip(1 - (xx - 7 * C) / (6.0 * C), 0, 1) * 0.55
light = 0.17 + lamp * room * 1.0 + spill
lit = alb * light[..., None] * np.array([1.0, 0.98, 0.92])
halo = np.asarray(Image.fromarray(np.clip(glow, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3.2))).astype(float)
out = np.clip(lit + glow * 0.85 + halo * 0.9, 0, 255).astype(np.uint8)
deck = Image.fromarray(out).resize((pw * K, ph * K), Image.NEAREST).convert("RGBA")
d.rectangle([ox - 6, oy - 6, ox + pw * K + 5, oy + ph * K + 5], fill=(20, 22, 28))
img.alpha_composite(deck, (ox, oy))

# The patch: a round border, a crown, initials, in thread on a black base, as the stitcher sews it.
px, py, R = 808, 190, 120
THREAD = (214, 168, 52); SHADE = (150, 112, 30)
d.ellipse([px - R - 12, py - R - 12, px + R + 12, py + R + 12], fill=(0, 0, 0, 110))
d.ellipse([px - R - 6, py - R - 6, px + R + 6, py + R + 6], fill=(22, 22, 26))
d.ellipse([px - R, py - R, px + R, py + R], outline=THREAD, width=12)
d.arc([px - R, py - R, px + R, py + R], 20, 150, fill=SHADE, width=12)
for a in range(0, 360, 9):
    x = px + (R - 22) * math.cos(math.radians(a)); y = py + (R - 22) * math.sin(math.radians(a))
    d.line([x - 3, y, x + 3, y], fill=(96, 78, 40), width=2)
img.alpha_composite(symbol("crown", THREAD, 128), (px - 64, py - 96))
tw = d.textlength("GITS", font=font(MONO_B, 44))
d.text((px - tw / 2, py + 30), "GITS", font=font(MONO_B, 44), fill=THREAD)

# The two tools, as they are drawn in the hand.
for name, at, k in (("kit_port", (704, 792), 0.74), ("stitcher_gott_port", (862, 806), 0.70)):
    t = Image.open(os.path.join(RES, name + ".png")).convert("RGBA")
    t = t.resize((int(t.width * k), int(t.height * k)), Image.NEAREST)
    img.alpha_composite(t, at)

grey = (205, 210, 220)
d.text((80, 800), "Order symbols, lettering and your ship's", font=font(MONO, 23), fill=grey)
d.text((80, 832), "emblem. Your crew print them on the deck.", font=font(MONO, 23), fill=grey)
d.text((80, 876), "Sew the emblem on as a crew patch.", font=font(MONO, 23), fill=grey)
d.text((80, 930), "Luminous paint glows when the lights go out.", font=font(MONO, 23), fill=GLOW)
img.convert("RGB").save(OUT)
