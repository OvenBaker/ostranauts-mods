"""Draws the Workshop preview for Quartermaster. Original art, no game assets.
Usage: python3 quartermaster_preview.py out.png"""
import sys, random
from PIL import Image, ImageDraw, ImageFont

W = H = 1024
S = 2
MONO_B = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf"
MONO = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf"
def font(path, size): return ImageFont.truetype(path, size * S)

BG = (9, 11, 16); WALL = (58, 62, 72); FLOOR = (30, 34, 43); GRID = (22, 25, 32)
AMBER = (255, 196, 61); CREAM = (240, 238, 228); DIM = (150, 158, 172)
KINDS = {"a": (228, 88, 40), "b": (86, 142, 220), "c": (120, 190, 120), "d": (200, 170, 90)}

img = Image.new("RGB", (W * S, H * S), BG)
d = ImageDraw.Draw(img, "RGBA")
rnd = random.Random(11)
for _ in range(300):
    x, y = rnd.randrange(W * S), rnd.randrange(H * S)
    d.ellipse([x, y, x + 1, y + 1], fill=(220, 225, 235, rnd.choice([30, 50, 80])))

d.text((58 * S, 52 * S), "QUARTER", font=font(MONO_B, 104), fill=CREAM)
d.text((58 * S, 160 * S), "MASTER", font=font(MONO_B, 104), fill=AMBER)
d.rectangle([58 * S, 286 * S, 560 * S, 291 * S], fill=AMBER)
d.text((58 * S, 306 * S), "Stocked racks, salvage to order", font=font(MONO, 29), fill=(205, 210, 220))

# Store room, top-down. '#' wall, '.' deck, 'D' door, letters = racks by kind.
PLAN = ["################",
        "#a.a.b.b.c.c.d.#",
        "#a.a.b.b.c.c.d.#",
        "#..............#",
        "#..............D",
        "#..............#",
        "#..............#",
        "################"]
T = 50; ox, oy = 112, 400
def cell(c, r): return [(ox + c * T) * S, (oy + r * T) * S, (ox + c * T + T) * S - 1, (oy + r * T + T) * S - 1]
for r, row in enumerate(PLAN):
    for c, ch in enumerate(row):
        box = cell(c, r)
        if ch == "#": d.rectangle(box, fill=WALL, outline=GRID, width=S)
        elif ch == "D": d.rectangle(box, fill=(84, 78, 60), outline=GRID, width=S)
        else:
            d.rectangle(box, fill=FLOOR, outline=GRID, width=S)
            if ch in KINDS:
                k = KINDS[ch]; x0, y0, x1, y1 = box; m = 6 * S
                d.rectangle([x0 + m, y0 + m, x1 - m, y1 - m], fill=(44, 48, 58), outline=k, width=3 * S)
                full = not (ch == "c" and r == 2) and not (ch == "d" and r == 2)
                n = 3 if full else (1 if ch == "c" else 0)
                for i in range(n):
                    yy = y0 + m + 6 * S + i * 11 * S
                    d.rectangle([x0 + m + 6 * S, yy, x1 - m - 6 * S, yy + 7 * S], fill=k)

def centre(c, r): return ((ox + c * T + T / 2) * S, (oy + r * T + T / 2) * S)
def dashed(pts, col):
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(1, int(max(abs(x1 - x0), abs(y1 - y0)) / (14 * S)))
        for i in range(n):
            if i % 2 == 0:
                a, b = i / n, (i + 1) / n
                d.line([x0 + (x1 - x0) * a, y0 + (y1 - y0) * a, x0 + (x1 - x0) * b, y0 + (y1 - y0) * b], fill=col, width=3 * S)
def item(c, r, k):
    x, y = centre(c, r); h = 9 * S
    d.rectangle([x - h, y - h, x + h, y + h], fill=KINDS[k], outline=(15, 16, 20), width=S)

# Loose goods on the deck and the trips that put them away.
dashed([centre(12, 5), centre(11, 5), centre(11, 3), centre(10, 3)], KINDS["c"] + (230,))
dashed([centre(5, 6), centre(13, 6), centre(13, 3)], KINDS["d"] + (230,))
item(12, 5, "c"); item(5, 6, "d"); item(3, 5, "d")
# Crew member.
x, y = centre(8, 4); d.ellipse([x - 13 * S, y - 13 * S, x + 13 * S, y + 13 * S], fill=CREAM, outline=(15, 16, 20), width=2 * S)

# Contents list, as shown beside the cursor.
bx, by = 640, 150
d.rectangle([bx * S, by * S, (bx + 330) * S, (by + 170) * S], fill=(12, 14, 19, 235), outline=(90, 96, 110), width=2 * S)
f = font(MONO, 22); fb = font(MONO_B, 22)
d.text(((bx + 16) * S, (by + 12) * S), "Storage Rack", font=fb, fill=CREAM)
for i, (t, col) in enumerate([("  12 x scrap steel", DIM), ("   4 x heat sink", DIM), ("   1 x toolbox", DIM), ("  out of: motor", AMBER)]):
    d.text(((bx + 16) * S, (by + 46 + i * 29) * S), t, font=f, fill=col)
d.line([centre(7, 2)[0], centre(7, 2)[1], (bx + 40) * S, (by + 170) * S], fill=(90, 96, 110), width=2 * S)

fb2 = font(MONO_B, 24)
d.text((58 * S, 946 * S), "STOCK   SALVAGE   CONTENTS", font=fb2, fill=(168, 176, 192))
d.text((570 * S, 948 * S), "for Ostranauts · needs BepInEx", font=font(MONO, 21), fill=(120, 128, 142))
img.resize((W, H), Image.LANCZOS).save(sys.argv[1])
