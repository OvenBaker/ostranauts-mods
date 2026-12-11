#!/usr/bin/env python3
"""Larder's inventory pictures: one drawn portrait per new item, in the manner of the game's own
(a single object, three-quarter view, dark outline, soft shading). Writes Larder/res/<Item>Port.png.
Needs cairocffi, numpy and Pillow. Usage: larder_portraits.py [contact-sheet.png]"""
import math, os, random, sys
import cairocffi as cairo
import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Larder', 'res')
SIZE = 144
INK = (0.13, 0.11, 0.10)


def rgb(h):
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


class Pic:
    """A 100x100 drawing space on a SIZE x SIZE picture."""

    def __init__(self):
        self.s = cairo.ImageSurface(cairo.FORMAT_ARGB32, SIZE, SIZE)
        self.c = cairo.Context(self.s)
        self.c.scale(SIZE / 100.0, SIZE / 100.0)
        self.c.set_line_join(cairo.LINE_JOIN_ROUND)
        self.c.set_line_cap(cairo.LINE_CAP_ROUND)

    def poly(self, pts, close=True):
        c = self.c
        c.move_to(*pts[0])
        for p in pts[1:]:
            c.line_to(*p)
        if close:
            c.close_path()

    def blob(self, pts):
        """A closed smooth curve through the points."""
        c = self.c
        n = len(pts)
        c.move_to((pts[0][0] + pts[-1][0]) / 2, (pts[0][1] + pts[-1][1]) / 2)
        for i in range(n):
            a, b = pts[i], pts[(i + 1) % n]
            c.curve_to(a[0], a[1], a[0], a[1], (a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
        c.close_path()

    def fill(self, top, bottom=None, x0=0, y0=0, x1=0, y1=100, keep=False):
        c = self.c
        if bottom is None:
            c.set_source_rgb(*rgb(top))
        else:
            g = cairo.LinearGradient(x0, y0, x1, y1)
            g.add_color_stop_rgb(0, *rgb(top))
            g.add_color_stop_rgb(1, *rgb(bottom))
            c.set_source(g)
        c.fill_preserve() if keep else c.fill()

    def ink(self, w=2.2, colour=INK, alpha=1.0):
        c = self.c
        c.set_source_rgba(colour[0], colour[1], colour[2], alpha)
        c.set_line_width(w)
        c.stroke()

    def shape(self, pts, top, bottom=None, w=2.2, smooth=False, **grad):
        (self.blob if smooth else self.poly)(pts)
        self.fill(top, bottom, keep=True, **grad)
        self.ink(w)

    def line(self, pts, w=1.2, colour='000000', alpha=0.35):
        self.poly(pts, close=False)
        self.ink(w, rgb(colour), alpha)

    def dot(self, x, y, r, colour, alpha=1.0):
        c = self.c
        c.arc(x, y, r, 0, 2 * math.pi)
        col = rgb(colour)
        c.set_source_rgba(col[0], col[1], col[2], alpha)
        c.fill()

    def shadow(self, cx, cy, rx, ry):
        c = self.c
        c.save()
        c.translate(cx, cy)
        c.scale(rx, ry)
        g = cairo.RadialGradient(0, 0, 0.2, 0, 0, 1)
        g.add_color_stop_rgba(0, 0, 0, 0, 0.38)
        g.add_color_stop_rgba(1, 0, 0, 0, 0)
        c.set_source(g)
        c.arc(0, 0, 1, 0, 2 * math.pi)
        c.fill()
        c.restore()

    def image(self, seed):
        """The finished picture, with a little grain so flat areas read as painted."""
        self.s.flush()
        a = np.frombuffer(self.s.get_data(), np.uint8).reshape(SIZE, SIZE, 4).copy()      # BGRA, premultiplied
        alpha = a[..., 3:4].astype(np.float32) / 255.0
        col = a[..., :3].astype(np.float32) / np.maximum(alpha, 1e-3)
        rng = np.random.default_rng(seed)
        grain = rng.normal(0, 5.0, (SIZE // 2, SIZE // 2, 1)).repeat(2, 0).repeat(2, 1)
        col = np.clip(col + grain * (alpha > 0.5), 0, 255)
        out = np.dstack([col[..., 2], col[..., 1], col[..., 0], a[..., 3]]).astype(np.uint8)
        return Image.fromarray(out, 'RGBA')


def burrito(p, rnd):
    p.shadow(52, 84, 40, 9)
    # tortilla body, top right to bottom left
    p.shape([(60, 14), (82, 20), (88, 36), (52, 78), (30, 84), (20, 66), (26, 52)], 'efd3a0', 'd2a468', smooth=True, x0=30, y0=20, x1=70, y1=80)
    # the open end
    p.shape([(60, 16), (76, 15), (87, 24), (86, 36), (74, 38), (62, 30)], 'c9a273', 'a67c4c', smooth=True)
    for x, y, r, col in [(70, 22, 3.2, 'f4ecd8'), (77, 27, 3.0, '5a3424'), (69, 30, 2.6, '6fa046'), (79, 21, 2.4, 'c23a2c'),
                         (74, 33, 2.2, 'f4ecd8'), (82, 31, 2.2, 'e0b040'), (65, 25, 2.0, '5a3424')]:
        p.dot(x, y, r, col)
    for x, y in [(44, 40), (52, 34), (38, 50)]:
        p.dot(x, y, 2.6, 'b07840', 0.45)                 # griddle marks
    # foil sleeve over the lower half
    p.shape([(40, 44), (58, 52), (66, 66), (50, 82), (30, 88), (16, 70), (22, 54)], 'eef3f6', '9aa7b2', smooth=True, x0=20, y0=45, x1=60, y1=90)
    for pts in [[(26, 60), (34, 72), (30, 82)], [(38, 50), (44, 64), (40, 78)], [(50, 56), (52, 68), (46, 78)], [(22, 68), (30, 66)], [(44, 58), (56, 62)]]:
        p.line(pts, 1.1, '5c6873', 0.55)
    p.line([(30, 56), (36, 60)], 1.6, 'ffffff', 0.9)
    p.line([(46, 52), (52, 56)], 1.6, 'ffffff', 0.9)
    # torn edge of the sleeve
    p.line([(40, 44), (45, 49), (49, 46), (54, 53), (58, 52), (62, 60), (66, 66)], 1.8, '2a2422', 0.9)


def noodle_box(p, rnd):
    p.shadow(50, 88, 34, 8)
    # carton: wider at the top
    p.shape([(22, 42), (78, 42), (70, 88), (30, 88)], 'f6f3ec', 'cfcac0', x0=20, y0=0, x1=80, y1=0)
    p.shape([(50, 42), (78, 42), (70, 88), (50, 88)], 'e2ddd2', 'b9b3a8', w=0, x0=50, y0=0, x1=80, y1=0)
    p.poly([(22, 42), (78, 42), (70, 88), (30, 88)]); p.ink(2.2)
    p.line([(50, 42), (50, 88)], 1.0, '6a655c', 0.5)
    # brand band
    p.poly([(25.5, 62), (74.5, 62), (72.8, 72), (27.2, 72)]); p.fill('c8392b')
    p.dot(50, 67, 3.4, 'f6f3ec')
    # noodles heaped in the opening
    p.shape([(26, 42), (32, 30), (44, 26), (58, 27), (70, 32), (74, 42)], 'f0d070', 'd9ae48', smooth=True)
    rnd.seed(3)
    for i in range(9):
        x = 30 + i * 4.6
        p.line([(x, 41), (x + rnd.uniform(-3, 3), 34), (x + rnd.uniform(-4, 4), 29 + rnd.uniform(0, 3))], 1.5, 'a87a22', 0.7)
    for x, y, col in [(40, 32, '6fa046'), (58, 31, 'c23a2c'), (50, 35, '6fa046'), (64, 36, 'c23a2c'), (36, 37, 'e8e0c8')]:
        p.dot(x, y, 2.0, col)
    # side flaps and the lid, a third open
    p.shape([(22, 42), (14, 30), (24, 28), (30, 42)], 'f6f3ec', 'd8d3c8')
    p.shape([(78, 42), (86, 30), (76, 28), (70, 42)], 'e4dfd4', 'c2bcb0')
    p.shape([(30, 42), (36, 16), (66, 12), (70, 42)], 'fbf9f4', 'e2ddd2', x0=30, y0=10, x1=70, y1=44)
    p.shape([(26, 42), (74, 42), (72, 47), (28, 47)], 'e9e5dc', 'd0cbc0', w=1.6)
    # fold-out fork tucked in the side
    p.line([(84, 20), (72, 40)], 2.6, '2a2422', 1.0)
    p.line([(84, 20), (72, 40)], 1.3, 'c9a273', 1.0)


def pizza_fold(p, rnd):
    p.shadow(50, 80, 42, 9)
    # paper tray
    p.shape([(12, 62), (88, 62), (80, 82), (20, 82)], 'f3efe6', 'cfc9bc')
    # the fold: a half moon, flat edge down
    p.shape([(12, 62), (16, 44), (30, 28), (50, 22), (70, 28), (84, 44), (88, 62), (70, 68), (50, 70), (30, 68)], 'f0bc62', 'c98a34', smooth=True, x0=0, y0=20, x1=0, y1=70)
    # crimped edge along the curve
    for i in range(11):
        a = math.pi * (1.0 + i / 10.0)
        x, y = 50 + 37 * math.cos(a), 62 + 36 * math.sin(a)
        p.dot(x, y, 3.6, 'd99a40')
        p.c.arc(x, y, 3.6, 0, 2 * math.pi); p.ink(1.2, alpha=0.75)
    for x, y, r in [(38, 44, 3.5), (56, 38, 3.0), (64, 52, 4.0), (46, 56, 2.6), (30, 54, 2.4), (72, 44, 2.2)]:
        p.dot(x, y, r, '8a4a1c', 0.55)                   # char
    p.dot(52, 48, 2.6, 'c23a2c', 0.9); p.dot(40, 36, 2.0, 'c23a2c', 0.8)   # sauce at a vent
    p.line([(48, 46), (56, 50)], 1.6, '5a2c14', 0.8)
    p.line([(26, 40), (40, 30), (54, 27)], 1.8, 'ffe9b0', 0.7)


def bao(p, rnd):
    p.shadow(50, 86, 42, 9)
    # lid, standing open behind
    p.shape([(14, 46), (20, 14), (80, 14), (86, 46)], 'eef0f0', 'c4c9cc', x0=0, y0=10, x1=0, y1=50)
    p.shape([(22, 42), (26, 20), (74, 20), (78, 42)], 'dfe3e4', 'b6bcc0', w=1.2)
    # base
    p.shape([(8, 50), (92, 50), (84, 86), (16, 86)], 'f4f5f4', 'c9cdcf', x0=0, y0=48, x1=0, y1=88)
    p.shape([(14, 54), (86, 54), (80, 80), (20, 80)], 'd9dddf', 'bcc2c5', w=1.2)
    # four buns, two behind and two in front
    for cx, cy, r in [(36, 52, 13), (64, 52, 13), (33, 68, 14.5), (67, 68, 14.5)]:
        c = p.c
        c.save(); c.translate(cx, cy); c.scale(1.0, 0.78)
        c.arc(0, 0, r, 0, 2 * math.pi); c.restore()
        g = cairo.RadialGradient(cx - r * 0.3, cy - r * 0.35, 1, cx, cy, r * 1.1)
        g.add_color_stop_rgb(0, 1.0, 1.0, 0.98); g.add_color_stop_rgb(1, 0.84, 0.82, 0.76)
        c.set_source(g); c.fill_preserve(); p.ink(2.0)
        for k in range(6):                                # pleats twisting to the top
            a = k * math.pi / 3
            p.line([(cx + r * 0.55 * math.cos(a), cy - r * 0.12 + r * 0.42 * math.sin(a)), (cx + r * 0.12 * math.cos(a + 0.9), cy - r * 0.2 + r * 0.1 * math.sin(a + 0.9))], 1.0, '8a8478', 0.6)
        p.dot(cx, cy - r * 0.2, 1.4, '8a8478', 0.7)


def suya_wrap(p, rnd):
    p.shadow(48, 84, 40, 9)
    # flatbread roll, top left to bottom right
    p.shape([(40, 14), (18, 20), (12, 36), (48, 78), (70, 84), (80, 66), (74, 52)], 'ead2a2', 'c89c62', smooth=True, x0=70, y0=20, x1=30, y1=80)
    p.shape([(40, 16), (24, 15), (13, 24), (14, 36), (26, 38), (38, 30)], 'b98a58', '946a3c', smooth=True)
    for x, y, r, col in [(22, 23, 3.4, '8a3c1c'), (30, 28, 3.0, 'a8481e'), (20, 31, 2.6, 'e9e0f0'), (31, 21, 2.4, 'd8782a'),
                         (26, 34, 2.2, 'c8b8dc'), (17, 27, 2.0, 'd8782a'), (35, 25, 2.0, '6fa046')]:
        p.dot(x, y, r, col)
    for x, y in [(48, 34), (56, 42), (44, 26)]:
        p.dot(x, y, 2.4, 'a8703c', 0.4)
    # paper sleeve, printed with a stripe
    p.shape([(60, 44), (42, 52), (34, 66), (50, 82), (70, 88), (84, 70), (78, 54)], 'fbf6ea', 'd9d0bc', smooth=True, x0=80, y0=45, x1=40, y1=90)
    for off in (0, 9, 18):
        p.line([(40 + off * 0.2, 62 - off), (58 + off * 0.3, 84 - off * 1.05)], 2.6, 'd8782a', 0.85)
    p.line([(60, 44), (54, 49), (50, 46), (45, 53), (42, 52), (37, 60), (34, 66)], 1.8, '2a2422', 0.9)
    p.line([(70, 56), (76, 64)], 1.5, 'ffffff', 0.9)


def jollof_box(p, rnd):
    p.shadow(50, 86, 42, 9)
    # kraft carton, seen from above its front edge
    p.shape([(10, 44), (90, 44), (82, 84), (18, 84)], 'cfa878', 'a67c50', x0=0, y0=44, x1=0, y1=86)
    p.shape([(16, 30), (84, 30), (90, 44), (10, 44)], 'b88e5e', '9a7244')
    # rice
    p.shape([(20, 33), (80, 33), (85, 43), (15, 43)], 'e88a36', 'c8601e', w=1.4)
    rnd.seed(7)
    for i in range(46):
        x, y = rnd.uniform(20, 80), rnd.uniform(34, 42)
        p.dot(x, y, rnd.uniform(0.7, 1.3), rnd.choice(['f6b060', 'd8702a', 'f0a050', 'b8501a']), 0.9)
    for x, y, col in [(34, 37, '6fa046'), (58, 39, '6fa046'), (70, 36, 'c23a2c'), (46, 35, 'c23a2c'), (27, 40, '5a8c3a')]:
        p.dot(x, y, 1.8, col)
    # lid folded back
    p.shape([(16, 30), (84, 30), (78, 10), (22, 10)], 'dcb888', 'c09868', x0=0, y0=8, x1=0, y1=32)
    p.line([(26, 14), (74, 14)], 1.0, '7a5a34', 0.5)
    # label on the front
    p.shape([(34, 56), (66, 56), (64, 72), (36, 72)], 'f6efe0', 'e2d8c2', w=1.2)
    p.line([(40, 61), (60, 61)], 1.6, 'c8601e', 0.9)
    p.line([(40, 66), (54, 66)], 1.2, '7a5a34', 0.7)
    p.line([(18, 84), (10, 44)], 0.1)


def meat_pie(p, rnd):
    p.shadow(50, 80, 42, 9)
    # wax paper
    p.shape([(10, 56), (30, 44), (88, 50), (92, 72), (64, 88), (14, 80)], 'f6f1e4', 'd8d0bc')
    p.line([(30, 44), (36, 80)], 1.0, '9a927e', 0.5)
    # the pie: a fat half-round
    p.shape([(16, 64), (20, 44), (36, 30), (56, 28), (74, 36), (84, 52), (82, 66), (64, 74), (40, 74), (24, 72)], 'ecb660', 'bd7e2c', smooth=True, x0=20, y0=28, x1=70, y1=76)
    # crimped seam round the lower edge
    for i in range(10):
        t = i / 9.0
        x = 20 + 62 * t
        y = 68 + 6 * math.sin(math.pi * t) - 2
        p.dot(x, y, 3.4, 'd0923a')
        p.c.arc(x, y, 3.4, 0, 2 * math.pi); p.ink(1.2, alpha=0.75)
    # steam slits and glaze
    for x in (40, 50, 60):
        p.line([(x - 2, 42), (x + 2, 52)], 2.2, '6a3a14', 0.9)
    p.line([(28, 46), (40, 36), (54, 33)], 2.0, 'ffe8ac', 0.75)
    for x, y in [(68, 48), (30, 58), (56, 60)]:
        p.dot(x, y, 2.6, '9a5a1c', 0.4)


def bar(p, rnd):
    p.shadow(50, 74, 44, 8)
    # flow-wrap with sawtooth ends, lying at a slight angle
    c = p.c
    c.save(); c.translate(50, 52); c.rotate(-0.22); c.translate(-50, -52)
    left = [(10, 38 + i * 4.67 + (0 if i % 2 == 0 else 0)) for i in range(7)]
    saw_l = []
    for i in range(7):
        saw_l.append((10 if i % 2 == 0 else 14, 38 + i * 4.67))
    saw_r = [(90 if i % 2 == 0 else 86, 66 - i * 4.67) for i in range(7)]
    body = [(18, 36), (82, 36)] + saw_r[::-1][0:0] + [(90, 38)] + [(90 if i % 2 == 0 else 86, 38 + i * 4.67) for i in range(7)] + [(82, 68), (18, 68)] + saw_l[::-1]
    p.shape(body, '5b9be0', '2f62b4', x0=0, y0=36, x1=0, y1=70)
    p.poly([(20, 44), (80, 44), (80, 50), (20, 50)]); p.fill('f4f7fb')
    p.poly([(20, 58), (80, 58), (80, 60), (20, 60)]); p.fill('1f3f7c')
    p.line([(26, 47), (52, 47)], 2.2, '2f62b4', 0.95)
    p.line([(58, 47), (66, 47)], 2.2, 'c8392b', 0.95)
    p.line([(18, 36), (18, 68)], 1.0, '16305e', 0.6); p.line([(82, 36), (82, 68)], 1.0, '16305e', 0.6)
    p.line([(22, 39), (78, 39)], 1.4, 'ffffff', 0.55)
    c.restore()


def jerky(p, rnd):
    p.shadow(50, 88, 34, 8)
    # stand-up pouch
    p.shape([(24, 20), (76, 20), (80, 84), (72, 90), (28, 90), (20, 84)], '3a3432', '1e1a19', x0=0, y0=20, x1=0, y1=92)
    # header card with a hang hole
    p.shape([(24, 12), (76, 12), (76, 30), (24, 30)], 'c8392b', '98261c')
    p.dot(50, 18, 2.6, '1e1a19')
    p.line([(32, 25), (68, 25)], 2.0, 'f6efe0', 0.95)
    p.line([(22, 30), (78, 30)], 1.2, '000000', 0.6)             # the seal
    # window showing the strips
    p.shape([(30, 40), (70, 40), (72, 78), (28, 78)], 'd9cdb8', 'b8a98e', w=1.4)
    rnd.seed(11)
    for i in range(5):
        x = 32 + i * 8.2
        w = rnd.uniform(5.0, 6.6)
        top = 42 + rnd.uniform(0, 3)
        pts = [(x, top), (x + w, top + rnd.uniform(-1, 1)), (x + w + rnd.uniform(-1, 1), 76 - rnd.uniform(0, 3)), (x + rnd.uniform(-1, 1), 76)]
        p.shape(pts, '8a4630', '5a2a1c', w=1.0)
        p.line([(x + 1.5, top + 4), (x + 2.5, 70)], 0.9, 'c07850', 0.6)
    p.line([(33, 43), (36, 74)], 2.0, 'ffffff', 0.35)            # shine on the film


def box(p, rnd):
    p.shadow(50, 88, 44, 9)
    # carton body: front and right side
    p.shape([(12, 40), (62, 46), (62, 88), (12, 80)], 'd4b080', 'b08a58', x0=0, y0=40, x1=0, y1=90)
    p.shape([(62, 46), (90, 36), (90, 76), (62, 88)], 'b08a5a', '8c6a40', x0=0, y0=36, x1=0, y1=90)
    # foam liner showing at the rim
    p.shape([(12, 40), (40, 30), (90, 36), (62, 46)], 'f4f6f6', 'd8dcde')
    p.shape([(18, 40), (41, 33), (83, 37), (61, 43)], 'c9ced0', 'aab0b3', w=1.2)
    # flaps: back one up, front one folded out
    p.shape([(40, 30), (90, 36), (86, 14), (42, 10)], 'c8a270', 'ae8856')
    p.shape([(12, 40), (62, 46), (58, 56), (6, 50)], 'e0be8e', 'c8a270')
    # corrugation and tape
    for y in (58, 66, 74):
        p.line([(14, y - 1.5), (60, y + 4.5)], 0.8, '7a5a34', 0.35)
    p.shape([(33, 52.5), (41, 53.5), (41, 85), (33, 83.7)], 'e9dcc0', 'd2c4a4', w=0.8)
    # cold-chain label on the side
    p.shape([(68, 52), (84, 46), (84, 64), (68, 70)], 'f4f7fb', 'dfe6ee', w=1.2)
    cx, cy = 76, 58
    for k in range(3):
        a = k * math.pi / 3 + 0.3
        p.line([(cx - 5 * math.cos(a), cy - 5 * math.sin(a)), (cx + 5 * math.cos(a), cy + 5 * math.sin(a))], 1.5, '2f62b4', 0.95)


PORTRAITS = [
    ('ItmLdMealBurrito', burrito), ('ItmLdMealNoodleBox', noodle_box), ('ItmLdMealPizzaFold', pizza_fold),
    ('ItmLdMealBao', bao), ('ItmLdMealSuyaWrap', suya_wrap), ('ItmLdMealJollofBox', jollof_box),
    ('ItmLdMealMeatPie', meat_pie), ('ItmLdSnackBar', bar), ('ItmLdSnackJerky', jerky), ('ItmLdBox01', box),
]

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    sheet = Image.new('RGBA', (SIZE * 5 + 60, SIZE * 2 + 30), (58, 60, 70, 255))
    for i, (name, draw) in enumerate(PORTRAITS):
        pic = Pic()
        draw(pic, random.Random(i))
        im = pic.image(i + 1)
        im.save(os.path.join(OUT, name + 'Port.png'))
        sheet.alpha_composite(im, (10 + (i % 5) * (SIZE + 10), 10 + (i // 5) * (SIZE + 10)))
    if len(sys.argv) > 1:
        sheet.save(sys.argv[1])
