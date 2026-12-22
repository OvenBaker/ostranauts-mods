"""Native pixel grid. Each stroke can set both material and surface direction."""

from functools import lru_cache
from math import hypot, sqrt
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "out" / "console"
FLAT = (127, 127, 255)
DARK, SEAM, IRON, STEEL, EDGE, WHITE = (
    "292d31",
    "4e5054",
    "696e74",
    "90939a",
    "bdbfc2",
    "e0ddd1",
)
BRONZE, BRASS, GOLD = "a16b2f", "dca237", "f7cd81"
RED = "a00909"
TAN = "bba889"


@lru_cache(None)
def rgba(col):
    return (*bytes.fromhex(col), 255)


def normal(x, y):
    # Projected x,y components of a unit normal, positive down the screen.
    length = max(1, hypot(x, y) / 0.98)
    x, y = x / length, y / length
    return (
        round(127 + 127 * x),
        round(127 + 127 * y),
        round(127 + 128 * sqrt(1 - x * x - y * y)),
    )


class Tile:
    def __init__(self, w=16, h=16):
        self.w, self.h = w, h
        self.paint = np.zeros((h, w, 4), np.uint8)
        self.n = self.paint.copy()
        self.n[:, :, :3] = FLAT
        self.holes = np.zeros((h, w), bool)

    def dot(self, x, y, c, nx=0, ny=0):
        self.paint[y, x] = rgba(c)
        self.n[y, x] = (*normal(nx, ny), 255)

    def ink(self, x, y, c):
        """Flush paint on an existing surface."""
        assert self.paint[y, x, 3]
        self.paint[y, x] = rgba(c)

    def rect(self, a, b, r, d, c, bevel=0.0, cut=0):
        for y in range(b, d + 1):
            for x in range(a, r + 1):
                dx, dy = min(x - a, r - x), min(y - b, d - y)
                if dx + dy < cut:
                    continue
                corner = dx + dy == cut and cut
                self.dot(
                    x,
                    y,
                    c,
                    bevel
                    * (
                        (x == r) - (x == a)
                        if not corner
                        else (0.7 if x >= (a + r) / 2 else -0.7)
                    ),
                    bevel
                    * (
                        (y == d) - (y == b)
                        if not corner
                        else (0.7 if y >= (b + d) / 2 else -0.7)
                    ),
                )

    def disc(self, cx, cy, r, c, tilt=0.8):
        for y in range(self.h):
            for x in range(self.w):
                if hypot(x - cx, y - cy) <= r:
                    self.dot(x, y, c, tilt * (x - cx) / r, tilt * (y - cy) / r)

    def pipe(self, x, y, w, h, colors, vertical=True):
        for j in range(h):
            for i in range(w):
                n = (2 * i + 1 - w) / w
                c = colors[min(i, w - i - 1, len(colors) - 1)]
                if vertical:
                    self.dot(x + i, y + j, c, n, 0)
                else:
                    self.dot(x + j, y + i, c, 0, n)

    def damage(self, x, y, *rows):
        for j, row in enumerate(rows, y):
            for i, mark in enumerate(row, x):
                if mark == "#":
                    self.holes[j, i] = True

    def pack(self):
        """Tan battens and mitre clips. Leave the centre of the frame open."""
        w, h = self.w, self.h
        t = 1 if w == 16 or h == 16 else 3
        for y in range(h):
            for x in range(w):
                i, j = min(x, w - 1 - x), min(y, h - 1 - y)
                if min(i, j) < t:
                    self.dot(x, y, IRON if i == j else TAN)
                    self.holes[y, x] = False

    def export(self, name, running=None):
        """Use one intact map per pair. Flatten all future openings in it."""
        if running is not None:
            active = self.paint.copy()
            for (x, y), c in running.items():
                assert active[y, x, 3]
                active[y, x] = rgba(c)
            save(name + "On", active)
        for suffix in ("", "Loose"):
            if suffix:
                self.pack()
            self.n[self.holes, :3] = FLAT
            torn = self.paint.copy()
            torn[self.holes] = 0
            save(name + suffix, self.paint)
            save(name + "Dmg" + suffix, torn)
            save(name + suffix + "n", self.n)


def save(name, data):
    Image.fromarray(data).save(OUT / f"ItmTs{name}.png")


def gauge(p, x, y):
    p.disc(x, y, 2.55, SEAM)
    p.disc(x, y, 1.6, WHITE, 0.16)
    p.ink(x, y, DARK)
    p.ink(x - 1, y - 1, DARK)
    p.ink(x + 1, y, RED)


def lamp(p, x, y):
    p.rect(x, y, x + 3, y + 3, SEAM, 0.48)
    p.rect(x + 1, y + 1, x + 2, y + 2, DARK, -0.28)
    return {(x + i, y + j): "61ec81" for i in (1, 2) for j in (1, 2)}
