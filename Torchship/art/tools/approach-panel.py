#!/usr/bin/env python3
# Makes the Approach module's two panel pictures in Torchship/res from the parts approach-panel-model.py rendered:
# NavModApproach.png, all that never changes (the parts, the dark glass, every segment unlit, the lettering on the keys), and
# NavModApproachLit.png, each thing that lights with its glow, apart from the rest. The panel lays the second over the first.
# Where everything is: ArriveFace in Torch/ArriveModel.cs has the same figures; approach-panel-preview.py shows the two together.
# Usage: python3 Torchship/art/tools/approach-panel.py SourceSans3.ttf     (needs Pillow, and Source Sans 3 from Google Fonts, open licence)
import os, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

here = os.path.dirname(os.path.abspath(__file__))
parts, res = os.path.join(here, '..', 'nav-modules', 'approach-panel-parts.png'), os.path.join(here, '..', '..', 'res')
K, OUT = 12, 4          # drawn at 12 dots a unit, kept at 4
ON, OFF, GLASS, LINE, WORD = (120, 255, 214), (24, 44, 41), (7, 13, 13), (44, 92, 82), (52, 112, 98)
INK, WHITE = (26, 28, 28), (244, 232, 224)

def font(size, weight):
    f = ImageFont.truetype(sys.argv[1], int(round(size * K)))
    f.set_variation_by_axes([weight])
    return f
def blank(w, h, c=(0, 0, 0)): return Image.new('RGBA', (int(w * K), int(h * K)), c + (0,))
def text(im, x, y, t, size, weight, c, anchor='mm'): ImageDraw.Draw(im).text((x * K, y * K), t, font=font(size, weight), fill=c + (255,), anchor=anchor)

SEGMENTS = {'0': 'abcdef', '1': 'bc', '2': 'abged', '3': 'abgcd', '4': 'fgbc', '5': 'afgcd', '6': 'afgedc', '7': 'abc', '8': 'abcdefg', '9': 'abcdfg', 'E': 'afged', 'r': 'eg', '-': 'g'}
def digit(im, x, y, ch, c, w=7, h=15, t=2.1):
    at = lambda X, Y: ((X + (y + h - Y) * .10) * K, Y * K)
    mid, q = y + h / 2, .35
    across = lambda Y: [at(x + q, Y), at(x + q + t / 2, Y - t / 2), at(x + w - q - t / 2, Y - t / 2), at(x + w - q, Y), at(x + w - q - t / 2, Y + t / 2), at(x + q + t / 2, Y + t / 2)]
    up = lambda X, a, b: [at(X, a + q), at(X + t / 2, a + q + t / 2), at(X + t / 2, b - q - t / 2), at(X, b - q), at(X - t / 2, b - q - t / 2), at(X - t / 2, a + q + t / 2)]
    all_ = dict(a=across(y), g=across(mid), d=across(y + h), f=up(x, y, mid), b=up(x + w, y, mid), e=up(x, mid, y + h), c=up(x + w, mid, y + h))
    for k in SEGMENTS[ch]: ImageDraw.Draw(im).polygon(all_[k], fill=c + (255,))
def dot(im, x, y, d, c): ImageDraw.Draw(im).ellipse((x * K, y * K, (x + d) * K, (y + d) * K), fill=c + (255,))
def arrow(x, y, first):                 # one of the four, 69 wide and 11 high
    return [((x + a) * K, (y + b) * K) for a, b in ((3, 0), (66, 0), (69, 5.5), (66, 11), (3, 11), (3 if first else 6, 5.5))]
def lit(im, glow=1.5, share=.42):
    halo = im.filter(ImageFilter.GaussianBlur(glow * K))
    halo.putalpha(halo.getchannel('A').point(lambda v: int(v * share)))
    halo.alpha_composite(im)
    return halo

PHASES = ('TURN', 'CLOSE', 'BRAKE', 'STOP')
COLUMNS = ((28, 4, 'SPEED', 'M/S', 0), (104, 3, 'STOP AT', 'KM', 3.4), (180, 4, 'TIME', '', 2.4), (248, 4, 'DELTA-V', '', 0))
places = lambda x, n, gap: [x + i * 11.6 + (gap if i > 1 else 0) for i in range(n)]

# ------------------------------------------------------------- what never changes
base = blank(320, 144)
ImageDraw.Draw(base).rounded_rectangle((12 * K, 26 * K, 308 * K - 1, 85 * K - 1), 3 * K, fill=GLASS + (255,))
legends = blank(320, 144, ON)
for x, n, name, unit, gap in COLUMNS:
    for at in places(x, n, gap): digit(base, at, 44, '8', OFF)
    text(legends, x - 1, 35, name, 7, 600, ON, 'lm')
    if unit: text(legends, x + n * 11.6 - 1.5 + gap, 57.2, unit, 6, 600, ON, 'lm')
dot(base, 124.9, 57.6, 2.4, OFF)
for y in (48.5, 55): dot(base, 202.6, y, 2.2, OFF)
text(base, 232, 57.2, 'H', 6, 600, OFF)
text(legends, 247 + 4 * 11.6 - .5, 57.2, 'M/S', 6, 600, ON, 'lm')
for i, name in enumerate(PHASES):
    a = arrow(20 + i * 70.5, 68, i == 0)
    ImageDraw.Draw(base).line(a + [a[0]], fill=LINE + (255,), width=K // 2, joint='curve')
    text(base, 20 + i * 70.5 + 36, 73.6, name, 8, 600, WORD)
base.alpha_composite(lit(legends))
p = Image.open(parts).convert('RGBA').resize(base.size, Image.LANCZOS)
p.putalpha(p.getchannel('A').point(lambda a: 0 if a < 30 else int((a - 30) * 255 / 225)))       # the faint far edge of the shadows would show as a seam
base.alpha_composite(p)
for x in (16, 92):
    text(base, x + 16, 107.7, '-', 15, 600, INK)
    text(base, x + 51, 107.7, '+', 15, 600, INK)
text(base, 264, 113, 'ENGAGE', 9.5, 600, WHITE)
base.resize((320 * OUT, 144 * OUT), Image.LANCZOS).save(os.path.join(res, 'NavModApproach.png'), optimize=True)

# ------------------------------------------------------------- what lights
sheet = blank(320, 72, ON)
def put(x, y, w, h, draw, glow=1.5, share=.42):
    cell = blank(w, h, ON)
    draw(cell)
    cell = lit(cell, glow, share)
    sheet.paste(cell, (int(x * K), int(y * K)))
for i, ch in enumerate('0123456789Er-'): put(i * 18, 0, 18, 25, lambda c: digit(c, 5, 5, ch, ON))
put(236, 0, 10, 10, lambda c: dot(c, 3.8, 3.8, 2.4, ON))
def colon(c): dot(c, 3.9, 3.9, 2.2, ON); dot(c, 3.9, 10.4, 2.2, ON)
put(248, 0, 10, 17, colon)
put(260, 0, 13, 14, lambda c: text(c, 6, 7, 'H', 6, 600, ON))
put(276, 0, 32, 13, lambda c: ImageDraw.Draw(c).rounded_rectangle((5 * K, 5 * K, 27 * K, 8 * K), K, fill=ON + (255,)), 1.6, 1)
for i, name in enumerate(PHASES):
    put(i * 78, 26, 77, 19, lambda c: ImageDraw.Draw(c).polygon(arrow(4, 4, i == 0), fill=ON + (255,)))
    text(sheet, i * 78 + 4 + 36, 26 + 4 + 5.6, name, 8, 700, (6, 16, 14))
small = sheet.convert('RGBa').resize((320 * OUT, 72 * OUT), Image.LANCZOS).convert('RGBA')
px = small.load()                       # nothing at all still has the lit colour, so no dark edge comes of it when the game draws it smaller
for y in range(small.height):
    for x in range(small.width):
        if px[x, y][3] == 0: px[x, y] = ON + (0,)
small.save(os.path.join(res, 'NavModApproachLit.png'), optimize=True)
