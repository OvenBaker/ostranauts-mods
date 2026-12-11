#!/usr/bin/env python3
"""Larder's inventory pictures: one portrait per new item, in the manner of the game's own food
portraits. Those are pixel paintings about 110 pixels across: no drawn outline, edges made by a
darker tone of the thing itself, a limited set of colours, hard-edged against nothing. So each one
here is drawn large with soft tonal edges, shrunk to that size, cut to a hard edge and reduced to a
small palette. Every dish is closed for carrying: wrapped, sleeved, or under a clear lid.
Writes Larder/res/<Item>Port.png. Needs cairocffi, numpy and Pillow.
Usage: larder_portraits.py [contact-sheet.png]"""
import math, os, random, sys
import cairocffi as cairo
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Larder', 'res')
SIZE, OVER, COLOURS = 112, 4, 64


def rgb(h):
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def darker(h, by=0.62):
    r, g, b = rgb(h)
    return (r * by, g * by, b * by * 1.04)


class Pic:
    """A 100x100 drawing space."""

    def __init__(self):
        n = SIZE * OVER
        self.s = cairo.ImageSurface(cairo.FORMAT_ARGB32, n, n)
        self.c = cairo.Context(self.s)
        self.c.scale(n / 100.0, n / 100.0)
        self.c.set_line_join(cairo.LINE_JOIN_ROUND)
        self.c.set_line_cap(cairo.LINE_CAP_ROUND)

    def poly(self, pts, close=True):
        c = self.c
        c.move_to(*pts[0])
        for q in pts[1:]:
            c.line_to(*q)
        if close:
            c.close_path()

    def blob(self, pts):
        c = self.c
        n = len(pts)
        c.move_to((pts[0][0] + pts[-1][0]) / 2, (pts[0][1] + pts[-1][1]) / 2)
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            c.curve_to(a[0], a[1], a[0], a[1], (a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
        c.close_path()

    def shape(self, pts, top, bottom=None, smooth=False, edge=1.3, x0=0, y0=0, x1=0, y1=100, alpha=1.0):
        """A filled shape whose edge is a darker tone of its own colour."""
        c = self.c
        (self.blob if smooth else self.poly)(pts)
        if bottom is None:
            col = rgb(top)
            c.set_source_rgba(col[0], col[1], col[2], alpha)
        else:
            g = cairo.LinearGradient(x0, y0, x1, y1)
            a, b = rgb(top), rgb(bottom)
            g.add_color_stop_rgba(0, a[0], a[1], a[2], alpha)
            g.add_color_stop_rgba(1, b[0], b[1], b[2], alpha)
            c.set_source(g)
        if edge > 0:
            c.fill_preserve()
            d = darker(bottom or top)
            c.set_source_rgba(d[0], d[1], d[2], min(1.0, alpha + 0.2))
            c.set_line_width(edge)
            c.stroke()
        else:
            c.fill()

    def line(self, pts, w=1.2, colour='000000', alpha=0.35):
        self.poly(pts, close=False)
        col = rgb(colour)
        self.c.set_source_rgba(col[0], col[1], col[2], alpha)
        self.c.set_line_width(w)
        self.c.stroke()

    def dot(self, x, y, r, colour, alpha=1.0, squash=1.0):
        c = self.c
        c.save(); c.translate(x, y); c.scale(1.0, squash)
        c.arc(0, 0, r, 0, 2 * math.pi)
        c.restore()
        col = rgb(colour)
        c.set_source_rgba(col[0], col[1], col[2], alpha)
        c.fill()

    def image(self, seed):
        self.s.flush()
        n = SIZE * OVER
        a = np.frombuffer(self.s.get_data(), np.uint8).reshape(n, n, 4).astype(np.float32)   # BGRA, premultiplied
        alpha = a[..., 3:4] / 255.0
        col = a[..., :3] / np.maximum(alpha, 1e-3)
        big = Image.fromarray(np.dstack([col[..., 2], col[..., 1], col[..., 0], a[..., 3]]).clip(0, 255).astype(np.uint8), 'RGBA')
        small = big.resize((SIZE, SIZE), Image.BOX)
        px = np.asarray(small).astype(np.float32)
        solid = px[..., 3] >= 128
        rng = np.random.default_rng(seed)
        px[..., :3] += rng.normal(0, 4.5, (SIZE, SIZE, 1))                 # brush grain, pixel by pixel
        grey = px[..., :3].mean(axis=2, keepdims=True)
        px[..., :3] = grey + (px[..., :3] - grey) * 1.25                     # the palette cut dulls colour; put it back first
        flat = Image.fromarray(px[..., :3].clip(0, 255).astype(np.uint8), 'RGB')
        flat = flat.quantize(COLOURS, method=Image.MEDIANCUT, dither=Image.NONE).convert('RGB')
        out = np.dstack([np.asarray(flat), np.where(solid, 255, 0).astype(np.uint8)])
        out[~solid] = 0
        return Image.fromarray(out.astype(np.uint8), 'RGBA')


# ---- shared packaging ----

TOP = [(14, 40), (66, 30), (88, 46), (36, 58)]             # a tub's top face: back-left, back-right, front-right, front-left
DEPTH = 26


def inset(pts, k):
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(p[1] for p in pts) / len(pts)
    return [(cx + (x - cx) * k, cy + (y - cy) * k) for x, y in pts]


def tub(p, wall, wall_dark, contents, band=None, rim='f2f4f4', depth=DEPTH):
    """A lidded tub seen from above its front corner: walls, the food, then a clear lid over it."""
    bl, br, fr, fl = TOP
    p.shape([bl, fl, (fl[0] + 2, fl[1] + depth), (bl[0] + 3, bl[1] + depth - 4)], wall_dark, darker_hex(wall_dark))
    p.shape([fl, fr, (fr[0] - 3, fr[1] + depth - 4), (fl[0] + 2, fl[1] + depth)], wall, wall_dark, x0=0, y0=fl[1], x1=0, y1=fl[1] + depth)
    if band:
        p.shape([(fl[0] + 0.6, fl[1] + 8), (fr[0] - 1, fr[1] + 7), (fr[0] - 1.8, fr[1] + 15), (fl[0] + 1.2, fl[1] + 17)], band, edge=0)
    p.shape(TOP, rim, 'd0d4d6')
    well = inset(TOP, 0.86)
    p.shape(well, '4a4038', edge=0)
    contents(p, well)
    # the clear lid: a film of light over the food, brighter where it catches
    p.shape(well, 'eaf4fa', alpha=0.16, edge=0)
    p.line([(26, 43), (40, 40.5)], 2.6, 'ffffff', 0.55)
    p.line([(44, 39.5), (50, 38.5)], 2.2, 'ffffff', 0.45)
    p.line([(58, 49), (76, 45.5)], 1.6, 'ffffff', 0.30)
    p.line(TOP + [TOP[0]], 1.0, '8a949a', 0.55)


def darker_hex(h, by=0.8):
    r, g, b = rgb(h)
    return '%02x%02x%02x' % (int(r * by * 255), int(g * by * 255), int(b * by * 255))


def scatter(p, rnd, well, n, colours, r0, r1):
    xs = [q[0] for q in well]; ys = [q[1] for q in well]
    bl, br, fr, fl = well
    for _ in range(n):
        u, v = rnd.uniform(0.06, 0.94), rnd.uniform(0.08, 0.92)
        x = bl[0] + (br[0] - bl[0]) * u + (fl[0] - bl[0]) * v
        y = bl[1] + (br[1] - bl[1]) * u + (fl[1] - bl[1]) * v
        p.dot(x, y, rnd.uniform(r0, r1), rnd.choice(colours), 0.95, 0.7)


def at(well, u, v):
    bl, br, fr, fl = well
    return (bl[0] + (br[0] - bl[0]) * u + (fl[0] - bl[0]) * v, bl[1] + (br[1] - bl[1]) * u + (fl[1] - bl[1]) * v)


def roll(p, paper_top, paper_bottom, stripe, foil_from, sticker, flip=False):
    """A wrap closed at both ends: paper round the top, foil round the bottom, each end twisted shut."""
    f = (lambda x: 100 - x) if flip else (lambda x: x)
    P = lambda pts: [(f(x), y) for x, y in pts]
    body = P([(62, 16), (80, 22), (84, 38), (50, 78), (30, 84), (20, 68), (26, 52)])
    p.shape(body, paper_top, paper_bottom, smooth=True, x0=f(30), y0=20, x1=f(72), y1=82)
    for k in range(4):                                             # print on the paper
        x, y = 44 + k * 8.5, 50 - k * 9.5
        p.line(P([(x - 7, y - 5), (x + 6, y + 9)]), 2.4, stripe, 0.8)
    foil = P([(46, 40), (60, 52), (64, 64), (50, 78), (30, 86), (18, 70), (24, 54)]) if foil_from else None
    if foil:
        p.shape(foil, 'e8eef2', '98a6b2', smooth=True, x0=f(20), y0=44, x1=f(58), y1=88)
        for pts in [[(26, 60), (33, 71), (29, 80)], [(38, 50), (44, 63), (40, 76)], [(50, 58), (52, 68), (46, 77)], [(23, 67), (30, 65)]]:
            p.line(P(pts), 1.0, '5c6873', 0.5)
        p.line(P([(30, 57), (36, 61)]), 1.8, 'ffffff', 0.85)
        p.line(P([(46, 53), (51, 57)]), 1.6, 'ffffff', 0.8)
    # the two ends, gathered and twisted
    p.shape(P([(70, 16), (80, 8), (88, 12), (86, 22), (92, 28), (84, 30)]), paper_top, paper_bottom, smooth=True)
    p.line(P([(76, 20), (84, 14)]), 1.0, darker_hex(paper_bottom, 0.7), 0.7)
    end = 'dfe6ea' if foil_from else paper_top
    p.shape(P([(26, 78), (16, 82), (10, 90), (20, 92), (26, 96), (30, 86)]), end, 'a0acb6' if foil_from else paper_bottom, smooth=True)
    p.line(P([(26, 82), (18, 88)]), 1.0, '5c6873', 0.6)
    p.dot(f(58), 38, 5.2, sticker, 1.0, 0.9)
    p.dot(f(58), 38, 2.0, 'fbf6ea', 1.0, 0.9)


# ---- the ten ----

def burrito(p, rnd):
    roll(p, 'f3ead4', 'd6c6a0', '4f8a4a', True, 'c8392b')


def suya_wrap(p, rnd):
    roll(p, 'f6e6c4', 'dcc08c', 'd8782a', False, '2f62b4', flip=True)


def noodle_box(p, rnd):
    def food(p, well):
        p.shape(well, 'e8c468', 'cfa046', edge=0)
        rnd.seed(3)
        for i in range(16):
            u = rnd.uniform(0.05, 0.75); v = rnd.uniform(0.1, 0.85)
            a, b, c = at(well, u, v), at(well, u + 0.12, v + rnd.uniform(-0.2, 0.2)), at(well, u + 0.24, v + rnd.uniform(-0.25, 0.25))
            p.line([a, b, c], 1.5, rnd.choice(['a8782a', 'f6dc8c', 'b88a34']), 0.9)
        scatter(p, rnd, well, 9, ['5c9a40', '5c9a40', 'c23a2c'], 1.0, 1.6)
    tub(p, 'f4f1ea', 'cfcac0', food, band='c8392b')


def jollof_box(p, rnd):
    def food(p, well):
        p.shape(well, 'e07e30', 'bc5a1c', edge=0)
        rnd.seed(7)
        scatter(p, rnd, well, 120, ['f2a858', 'd06a26', 'eb9648', 'a84a18'], 0.6, 1.1)
        scatter(p, rnd, well, 8, ['5c9a40', 'c23a2c', '5c9a40'], 1.1, 1.7)
    tub(p, 'cfa878', 'a67c50', food, band='f1e8d4')


def bao(p, rnd):
    def food(p, well):
        p.shape(well, 'd8dcde', 'c2c8cc', edge=0)
        for u, v in [(0.27, 0.28), (0.73, 0.28), (0.27, 0.74), (0.73, 0.74)]:
            x, y = at(well, u, v)
            p.dot(x, y + 1.2, 9.2, '9aa0a4', 0.8, 0.62)
            c = p.c
            g = cairo.RadialGradient(x - 3, y - 3, 1, x, y, 10)
            g.add_color_stop_rgb(0, 1.0, 1.0, 0.97); g.add_color_stop_rgb(1, 0.82, 0.80, 0.74)
            c.save(); c.translate(x, y); c.scale(1.0, 0.64); c.arc(0, 0, 8.8, 0, 2 * math.pi); c.restore()
            c.set_source(g); c.fill()
            for k in range(6):
                a = k * math.pi / 3
                p.line([(x + 5.0 * math.cos(a), y - 0.8 + 3.0 * math.sin(a)), (x + 1.2 * math.cos(a + 0.9), y - 1.4 + 0.8 * math.sin(a + 0.9))], 0.8, '8a8478', 0.55)
    tub(p, 'f2f3f2', 'c9cdcf', food, depth=18)


def pizza_fold(p, rnd):
    # a half-round card sleeve with a window, lying flat: curved edge away, straight edge near
    p.shape([(10, 60), (14, 44), (28, 30), (50, 24), (72, 28), (88, 42), (92, 58), (92, 68), (10, 70)], 'efe6d2', 'cdbf9e', smooth=False, x0=0, y0=24, x1=0, y1=72)
    p.shape([(10, 60), (92, 58), (92, 68), (10, 70)], 'd9cdb0', 'b8a984')
    p.shape([(12, 60), (16, 45), (29, 32), (50, 26.5), (71, 30), (86, 43), (90, 58)], 'c8392b', edge=0)
    p.shape([(17, 59.5), (20, 47), (31, 36.5), (50, 31.5), (69, 35), (81, 46), (85, 58)], 'f3ead4', 'e4d8ba', edge=0)
    # the window, and the fold inside it
    win = [(30, 57), (33, 47), (42, 41), (52, 39.5), (62, 42), (70, 49), (72, 56.5)]
    p.shape(win, 'e2a94e', 'c48432', smooth=False, edge=0.8)
    for i in range(7):
        a = math.pi * (1.08 + 0.84 * i / 6.0)
        p.dot(51 + 19 * math.cos(a), 57 + 15.5 * math.sin(a), 2.2, 'b87a2c', 0.95)
    for x, y in [(44, 50), (56, 47), (62, 53), (50, 54)]:
        p.dot(x, y, 1.7, '8a4a1c', 0.6)
    p.shape(win, 'eaf4fa', alpha=0.18, edge=0)
    p.line([(36, 50), (44, 44.5)], 2.0, 'ffffff', 0.55)
    p.line([(20, 63.5), (60, 62.6)], 1.3, '8a7a54', 0.45)                # print on the near edge


def meat_pie(p, rnd):
    # a paper bag with a window, top folded over and stuck down
    p.shape([(20, 24), (76, 18), (84, 82), (26, 90)], 'f1e6cc', 'd2c29a', x0=20, y0=20, x1=80, y1=90)
    p.shape([(20, 24), (76, 18), (77.5, 31), (21.5, 37)], 'e2d4b2', 'c6b68e')
    p.line([(21.5, 37), (77.5, 31)], 1.0, '8a7a54', 0.6)
    p.dot(49, 31, 4.6, 'c8392b', 1.0, 0.92)
    win = [(30, 50), (40, 43), (56, 41), (70, 45), (76, 58), (72, 72), (58, 79), (42, 80), (32, 72)]
    p.shape(win, 'e6ac50', 'b87a2a', smooth=True, edge=0.9, x0=30, y0=42, x1=70, y1=80)
    for i in range(8):
        t = i / 7.0
        p.dot(36 + 34 * t, 73 + 3.2 * math.sin(math.pi * t), 2.5, 'c48a34', 0.95)
    for x in (46, 53, 60):
        p.line([(x - 1.5, 52), (x + 1.5, 60)], 1.8, '6a3a14', 0.85)
    p.shape(win, 'eaf4fa', alpha=0.2, smooth=True, edge=0)
    p.line([(36, 54), (44, 48)], 2.2, 'ffffff', 0.55)
    p.line([(28, 86), (82, 79)], 1.0, '8a7a54', 0.4)


def bar(p, rnd):
    c = p.c
    c.save(); c.translate(50, 52); c.rotate(-0.24); c.translate(-50, -52)
    saw_r = [(92 if i % 2 == 0 else 87.5, 37 + i * 5.0) for i in range(7)]
    saw_l = [(8 if i % 2 == 0 else 12.5, 67 - i * 5.0) for i in range(7)]
    p.shape([(16, 35), (84, 35)] + saw_r + [(84, 69), (16, 69)] + saw_l, '5b9be0', '2f62b4', x0=0, y0=35, x1=0, y1=70)
    p.shape([(18, 43), (82, 43), (82, 50), (18, 50)], 'f4f7fb', edge=0)
    p.shape([(18, 58), (82, 58), (82, 60.5), (18, 60.5)], '1f3f7c', edge=0)
    p.line([(24, 46.5), (52, 46.5)], 2.4, '2f62b4', 0.95)
    p.line([(58, 46.5), (67, 46.5)], 2.4, 'c8392b', 0.95)
    p.line([(16, 35), (16, 69)], 1.0, '16305e', 0.5); p.line([(84, 35), (84, 69)], 1.0, '16305e', 0.5)
    p.line([(20, 38), (80, 38)], 1.6, 'ffffff', 0.5)
    c.restore()


def jerky(p, rnd):
    p.shape([(24, 22), (76, 22), (80, 84), (72, 90), (28, 90), (20, 84)], '3e3836', '211d1c', x0=0, y0=22, x1=0, y1=92)
    p.shape([(24, 12), (76, 12), (76, 30), (24, 30)], 'c8392b', '98261c')
    p.dot(50, 18, 2.6, '211d1c')
    p.line([(32, 25), (68, 25)], 2.2, 'f6efe0', 0.95)
    p.shape([(30, 40), (70, 40), (72, 78), (28, 78)], 'd9cdb8', 'b8a98e', edge=0.9)
    rnd.seed(11)
    for i in range(5):
        x = 32 + i * 8.2
        w = rnd.uniform(5.0, 6.6)
        top = 42 + rnd.uniform(0, 3)
        p.shape([(x, top), (x + w, top + rnd.uniform(-1, 1)), (x + w + rnd.uniform(-1, 1), 76 - rnd.uniform(0, 3)), (x + rnd.uniform(-1, 1), 76)], '8a4630', '5a2a1c', edge=0.7)
        p.line([(x + 1.5, top + 4), (x + 2.5, 70)], 0.9, 'c07850', 0.6)
    p.shape([(30, 40), (70, 40), (72, 78), (28, 78)], 'eaf4fa', alpha=0.14, edge=0)
    p.line([(33, 44), (36, 72)], 2.2, 'ffffff', 0.4)


def box(p, rnd):
    # a taped carton, shut: top, front and right side
    p.shape([(12, 34), (40, 22), (90, 30), (62, 44)], 'e0c08e', 'caa672')
    p.shape([(12, 34), (62, 44), (62, 88), (12, 78)], 'd4b080', 'b08a58', x0=0, y0=36, x1=0, y1=90)
    p.shape([(62, 44), (90, 30), (90, 74), (62, 88)], 'b08a5a', '8c6a40', x0=0, y0=30, x1=0, y1=90)
    p.line([(26, 28), (76, 37)], 1.0, '7a5a34', 0.55)                      # where the flaps meet
    # tape along that seam and down both ends
    p.shape([(23.5, 26.5), (28.5, 24.4), (79, 33), (74, 35.6)], 'efe4c8', 'dccfae', edge=0)
    p.shape([(74, 35.6), (79, 33), (79, 50), (74, 52.6)], 'e2d6b6', 'cdbf9c', edge=0)
    p.shape([(23.5, 26.5), (28.5, 28.4), (28.5, 45), (23.5, 44)], 'efe4c8', 'dccfae', edge=0)
    for y in (58, 66, 74):
        p.line([(14, y - 3), (60, y + 6)], 0.8, '7a5a34', 0.28)
    # cold-chain label
    p.shape([(26, 52), (48, 56.4), (48, 74), (26, 69.6)], 'f4f7fb', 'dfe6ee', edge=0.7)
    cx, cy = 37, 63
    for k in range(3):
        a = k * math.pi / 3 + 0.25
        p.line([(cx - 5.5 * math.cos(a), cy - 5.5 * math.sin(a)), (cx + 5.5 * math.cos(a), cy + 5.5 * math.sin(a))], 1.6, '2f62b4', 0.95)
    p.line([(68, 50), (84, 42)], 2.0, '7a5a34', 0.45)
    p.line([(68, 56), (80, 50)], 1.4, '7a5a34', 0.35)


PORTRAITS = [
    ('ItmLdMealBurrito', burrito), ('ItmLdMealNoodleBox', noodle_box), ('ItmLdMealPizzaFold', pizza_fold),
    ('ItmLdMealBao', bao), ('ItmLdMealSuyaWrap', suya_wrap), ('ItmLdMealJollofBox', jollof_box),
    ('ItmLdMealMeatPie', meat_pie), ('ItmLdSnackBar', bar), ('ItmLdSnackJerky', jerky), ('ItmLdBox01', box),
]

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    k = 2
    sheet = Image.new('RGBA', (SIZE * k * 5 + 60, SIZE * k * 2 + 30), (58, 60, 70, 255))
    for i, (name, draw) in enumerate(PORTRAITS):
        pic = Pic()
        draw(pic, random.Random(i))
        im = pic.image(i + 1)
        im.save(os.path.join(OUT, name + 'Port.png'))
        sheet.alpha_composite(im.resize((SIZE * k, SIZE * k), Image.NEAREST), (10 + (i % 5) * (SIZE * k + 10), 10 + (i // 5) * (SIZE * k + 10)))
    if len(sys.argv) > 1:
        sheet.save(sys.argv[1])
