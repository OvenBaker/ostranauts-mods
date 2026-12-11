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

# A corridor and an airlock, top-down. '#' wall, '.' deck.
PLAN = ["##################",
        "#......#.........#",
        "#......#.........#",
        "#................#",
        "#................#",
        "#......#.........#",
        "#......#.........#",
        "##################"]
T = 48; ox, oy = 80, 392
for r, row in enumerate(PLAN):
    for c, ch in enumerate(row):
        box = [ox + c * T, oy + r * T, ox + c * T + T - 1, oy + r * T + T - 1]
        d.rectangle(box, fill=WALL if ch == "#" else FLOOR)
        if ch != "#": d.rectangle(box, outline=GRID)
def put(name, c, r, colour, turns=0, tiles=1):
    img.alpha_composite(symbol(name, colour, T * tiles, turns), (ox + c * T, oy + r * T))
# The painted deck: hazard edge round the airlock, arrows down the corridor, a lettered label, an emblem.
for r in (1, 2, 5, 6): put("hazard", 6, r, YELLOW)
for c in range(8, 16): put("arrow", c, 3, GLOW, 1)
for c in range(8, 16, 2): put("chevron", c, 4, WHITE, 1)
put("warn", 2, 1, RED); put("bolt", 4, 1, YELLOW); put("no_entry", 3, 6, RED)
put("anchor", 12, 5, BLUE, 0, 2); put("star", 15, 1, WHITE)
f = font(MONO_B, 34)
for i, ch in enumerate("AIRLOCK"): d.text((ox + (1 + i * 0.72) * T + 6, oy + 3.5 * T - 20), ch, font=f, fill=WHITE + (235,))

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
