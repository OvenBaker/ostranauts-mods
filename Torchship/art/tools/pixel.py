"""Native pixel grid. Each stroke can set both material and surface direction."""

from functools import lru_cache
from math import hypot, sqrt
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "out"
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
RED, GRIP = "a00909", "c12d21"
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
        # Open-centred packing frame. Follow the pump's re-entrant corner.
        w, h = self.w, self.h
        step = w == 32 and h == 48
        t = 1 if min(w, h) == 16 else 3
        for y in range(h):
            for x in range(w):
                if step and x >= 16 and y < 32:
                    continue
                inner = (x < 16 - t or y >= 32 + t) if step else True
                if min(x, y, w - 1 - x, h - 1 - y) >= t and inner:
                    continue
                self.dot(x, y, TAN)
                self.holes[y, x] = False
        for u, v, sx, sy in [
            (0, 0, 1, 1),
            (15 if step else w - 1, 0, -1, 1),
            (0, h - 1, 1, -1),
            (w - 1, h - 1, -1, -1),
        ] + ([(31, 32, -1, 1)] if step else []):
            for j in range(t):
                self.dot(u + sx * j, v + sy * j, IRON)

    def pair(self, name, *, damaged=True, mapped=True, mirror=False, key=None):
        key = key or name
        hole = self.holes & (self.paint[:, :, 3] > 0)
        if damaged:
            # Shared map keeps intact alpha. No relief in an opening in either state.
            self.n[hole, :3] = FLAT
            torn = self.paint.copy()
            torn[hole] = 0
            save(
                name.replace("Loose", "")
                + "Dmg"
                + ("Loose" if name.endswith("Loose") else ""),
                torn,
                mirror,
            )
        save(name, self.paint, mirror)
        if mapped:
            save(key + "n", self.n, mirror, True)


def save(name, data, mirror=False, mapped=False):
    Image.fromarray(data).save(OUT / f"ItmTs{name}.png")
    if mirror:
        flip = data[:, ::-1].copy()
        if mapped:
            flip[:, :, 0] = 254 - flip[:, :, 0]
        save(name.replace("PumpR", "PumpL"), flip)


def gauge(p, x, y, large=False):
    """Pressure dial centred at x,y. Red limit tick, dark spindle."""
    r = 3.5 if large else 2.55
    p.disc(x, y, r, SEAM)
    p.disc(x, y, r - 1, WHITE, 0.16)
    p.ink(x, y, DARK)
    p.ink(x - 1, y - 1, DARK)
    if large:
        p.ink(x - 2, y - 1, DARK)
        p.ink(x + 2, y - 1, RED)
    p.ink(x + int(r - 1), y, RED)
