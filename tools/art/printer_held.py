"""Draws the T-Inker Surface Printer as the paper doll holds it: a large picture in the manner of the game's own held
tools (about 250 px, soft shading with a little grain, some 50 colours, tilted with the grip at lower left), original
art. Writes the picture placed in the doll's 968x1200 frame at the left hand, and the same picture cropped as a portrait.
Usage: python3 printer_held.py outdir [preview.png]"""
import sys, os, random, math
from PIL import Image, ImageDraw, ImageFilter, ImageChops

S = 4                      # supersample
U = 8 * S                  # one sprite pixel of the 32x16 item art, in working pixels
W, H = 34 * U, 18 * U
random.seed(7)

def layer(): return Image.new("RGBA", (W, H), (0, 0, 0, 0))
def P(pts): return [(x * U, y * U) for x, y in pts]

def shaded(mask, top, mid, bot, grain=7, rim=True):
    """Fill a mask with a vertical run of three tones, a lit upper rim and a shaded lower one, and a little grain."""
    box = mask.getbbox()
    out = layer()
    if not box: return out
    y0, y1 = box[1], box[3]
    px = out.load(); m = mask.load()
    for y in range(y0, y1):
        t = (y - y0) / max(1, y1 - y0 - 1)
        if t < 0.5: c = [top[i] + (mid[i] - top[i]) * (t / 0.5) for i in range(3)]
        else: c = [mid[i] + (bot[i] - mid[i]) * ((t - 0.5) / 0.5) for i in range(3)]
        for x in range(box[0], box[2]):
            a = m[x, y]
            if a: px[x, y] = (int(c[0]), int(c[1]), int(c[2]), a)
    if rim:
        up = ImageChops.subtract(mask, ImageChops.offset(mask, 0, S * 2))       # the top edge
        dn = ImageChops.subtract(mask, ImageChops.offset(mask, 0, -S * 2))      # the bottom edge
        out = Image.composite(Image.new("RGBA", (W, H), tuple(min(255, int(v * 1.18 + 14)) for v in top) + (255,)), out, up.point(lambda v: v * 0.75))
        out = Image.composite(Image.new("RGBA", (W, H), tuple(int(v * 0.62) for v in bot) + (255,)), out, dn.point(lambda v: v * 0.8))
        out.putalpha(mask)
    return out

def M(draw_fn):
    m = Image.new("L", (W, H), 0); draw_fn(ImageDraw.Draw(m)); return m

metal = ((224, 216, 214), (176, 167, 166), (118, 110, 110))
dark  = ((96, 92, 92), (68, 66, 66), (44, 43, 43))
rubber = ((58, 58, 58), (38, 38, 38), (22, 22, 22))
gold  = ((255, 222, 70), (236, 190, 30), (160, 128, 0))

art = layer()
def put(l): art.alpha_composite(l)

# carry handle: a thin bar on two posts
put(shaded(M(lambda d: (d.rounded_rectangle(P([(12.2, 0.6), (22.8, 1.7)]), radius=U * 0.5, fill=255),
                        d.rectangle(P([(12.2, 1.2), (13.2, 3.4)]), fill=255), d.rectangle(P([(21.8, 1.2), (22.8, 3.4)]), fill=255))), *dark))
# rear grip: a closed loop of rubber
def loop(d):
    d.rounded_rectangle(P([(1.2, 3.0), (8.4, 12.8)]), radius=U * 2.2, fill=255)
    d.rounded_rectangle(P([(3.3, 5.2), (6.1, 10.6)]), radius=U * 1.2, fill=0)
put(shaded(M(loop), *rubber, rim=True))
ribs = layer(); rd = ImageDraw.Draw(ribs)
for i in range(7):
    y = 4.6 + i * 1.05
    rd.line(P([(1.5, y), (3.0, y + 0.25)]), fill=(74, 74, 74, 255), width=S * 2)
    rd.line(P([(1.5, y + 0.3), (3.0, y + 0.55)]), fill=(14, 14, 14, 255), width=S * 2)
ribs.putalpha(ImageChops.multiply(ribs.split()[3], M(loop))); put(ribs)
# body
body = M(lambda d: d.rounded_rectangle(P([(7.6, 3.0), (25.0, 9.2)]), radius=U * 0.9, fill=255))
put(shaded(body, *metal))
seam = layer(); ImageDraw.Draw(seam).line(P([(8.2, 7.9), (24.4, 7.9)]), fill=(98, 92, 92, 200), width=S * 2); put(seam)
# pigment bands, set into the body
for x, c in ((9.6, ((132, 186, 208), (84, 140, 166), (52, 96, 118))), (12.6, ((204, 136, 172), (158, 92, 128), (112, 60, 88))), (15.6, ((228, 200, 124), (190, 158, 84), (138, 110, 50)))):
    put(shaded(M(lambda d, x=x: d.rounded_rectangle(P([(x, 3.9), (x + 2.0, 7.5)]), radius=U * 0.35, fill=255)), *c))
    g = layer(); ImageDraw.Draw(g).line(P([(x + 0.4, 4.3), (x + 0.4, 7.0)]), fill=(255, 255, 255, 90), width=S * 2); put(g)
# display
put(shaded(M(lambda d: d.rounded_rectangle(P([(18.7, 3.9), (23.9, 6.5)]), radius=U * 0.3, fill=255)), (30, 34, 30), (20, 24, 20), (12, 14, 12), rim=False))
scr = layer(); sd = ImageDraw.Draw(scr)
for i, wdt in enumerate((2.6, 1.6, 3.4)):
    sd.line(P([(19.3, 4.5 + i * 0.6), (19.3 + wdt, 4.5 + i * 0.6)]), fill=(86, 255, 40, 255), width=S * 2)
sd.rectangle(P([(23.0, 5.6), (23.5, 6.1)]), fill=(232, 226, 222, 255)); put(scr)
# collar
put(shaded(M(lambda d: d.rectangle(P([(24.7, 2.8), (25.9, 9.4)]), fill=255)), *gold))
# nose and snout raked down to the deck
snout = M(lambda d: d.polygon(P([(25.9, 3.6), (27.2, 4.2), (30.6, 8.4), (31.0, 13.2), (25.2, 13.2), (24.6, 10.6), (22.2, 8.8), (25.9, 8.8)]), fill=255))
put(shaded(snout, *metal))
sh = layer(); ImageDraw.Draw(sh).polygon(P([(22.2, 8.8), (25.9, 8.8), (26.6, 13.2), (25.2, 13.2), (24.6, 10.6)]), fill=(70, 66, 66, 150)); sh.putalpha(ImageChops.multiply(sh.split()[3], snout)); put(sh)
vent = layer(); vd = ImageDraw.Draw(vent)
for i in range(3): vd.line(P([(27.6 + i * 0.9, 9.6), (27.9 + i * 0.9, 12.0)]), fill=(92, 86, 86, 255), width=S * 2)
put(vent)
# print face and wet ink
put(shaded(M(lambda d: d.rectangle(P([(25.0, 13.2), (31.2, 14.1)]), fill=255)), *rubber, rim=False))
ink = layer(); idr = ImageDraw.Draw(ink)
for x in (26.0, 27.7, 29.4): idr.rectangle(P([(x, 14.1), (x + 0.9, 14.7)]), fill=(240, 238, 230, 255))
put(ink)
# trigger inside the loop
put(shaded(M(lambda d: d.polygon(P([(6.1, 6.0), (7.4, 6.2), (7.2, 8.4), (6.1, 8.0)]), fill=255)), *gold, rim=False))

# grain, as the game's art has
g = Image.effect_noise((W // S, H // S), 22).resize((W, H), Image.NEAREST).point(lambda v: v - 128)
r, gg, b, a = art.split()
grain = Image.effect_noise((W // S, H // S), 18).resize((W, H), Image.NEAREST)
def add(ch): return ImageChops.add(ch, grain, scale=1, offset=-128)
art = Image.merge("RGBA", (add(r), add(gg), add(b), a))
# down to size, hard-edged, and a soft dark outline
small = art.resize((W // S, H // S), Image.LANCZOS)
al = small.split()[3].point(lambda v: 255 if v > 110 else 0)
small.putalpha(al)
edge = ImageChops.subtract(al.filter(ImageFilter.MaxFilter(3)), al)
out = Image.new("RGBA", small.size, (0, 0, 0, 0))
out.paste((26, 24, 26, 255), mask=edge)
out.alpha_composite(small)
# about fifty colours
rgb = out.convert("RGB").quantize(48, dither=Image.Dither.NONE).convert("RGB")
flat = Image.merge("RGBA", (*rgb.split(), out.split()[3]))
# tilted as the hand holds it: grip low and left, snout high and right
held = flat.rotate(47, expand=True, resample=Image.NEAREST)
held = held.crop(held.getbbox())

OUT = sys.argv[1]
held.save(os.path.join(OUT, "kit_port.png"))
doll = Image.new("RGBA", (968, 1200), (0, 0, 0, 0))
# the grip's middle goes where the hand is: found on the game's own held tools
gx, gy = int(held.width * 0.16), int(held.height * 0.80)
doll.alpha_composite(held, (700 - gx, 640 - gy))
doll.save(os.path.join(OUT, "kit_held.png"))
print("held", held.size, "colours", len(held.getcolors(100000)), "bbox in doll", doll.getbbox())
if len(sys.argv) > 2:
    game = "/mnt/user-data/uploads/common--Ostranauts/Ostranauts_Data/StreamingAssets/images/paperdoll/"
    sheet = Image.new("RGBA", (1500, 620), (40, 44, 52, 255))
    x = 20
    for name in (game + "held/portGrinder02.png", None, game + "held/portDrill01.png", game + "held/portHacksaw01.png"):
        im = held if name is None else Image.open(name).convert("RGBA")
        sheet.alpha_composite(im, (x, 30)); x += im.width + 40
    # and in the hand, on the doll
    base = Image.open(game + "bodyBaseA.png").convert("RGBA")
    for k, tool in enumerate((Image.open(game + "held/bodyGrinder02L.png").convert("RGBA"), doll)):
        fig = base.copy(); fig.alpha_composite(tool)
        fig = fig.crop((380, 200, 968, 800)); fig.thumbnail((300, 300))
        sheet.alpha_composite(fig, (880 + k * 310, 300))
    sheet.convert("RGB").save(sys.argv[2])
