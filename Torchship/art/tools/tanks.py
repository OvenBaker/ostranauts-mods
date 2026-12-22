"""Four pressure vessel constructions. Geometry is independent of the contents."""

from math import hypot
from random import Random

from pixel import (
    BRASS,
    BRONZE,
    DARK,
    EDGE,
    IRON,
    RED,
    SEAM,
    STEEL,
    Tile,
    gauge,
    save,
)

PAINT = {
    "O2": ("245333", "2a5d38", "2d633d", "306a41", "347048", "e1e6e1"),
    "N2": ("164883", "164e90", "1457a5", "105cb4", "1863ba", "e5e8ef"),
    "CO2": ("91919a", "b6b6bd", "d1d1d4", "dbdbdb", "dfdfe1", "50505b"),
    "Gas": ("98380f", "ac3910", "b43f10", "c3410e", "c74511", "f7cd81"),
}
SMALL = {
    "O": "010/101/101/101/010",
    "N": "1001/1101/1011/1001/1001",
    "C": "011/100/100/100/011",
    "2": "111/001/111/100/111",
}
LARGE = {
    "O": "01110/11011/11011/11011/11011/11011/01110",
    "N": "10001/11001/11001/10101/10011/10011/10001",
    "C": "01111/11000/11000/11000/11000/11000/01111",
    "2": SMALL["2"],
}


def mark(p, gas, x, y, along=False, scale=1):
    font = SMALL if along else LARGE
    if gas == "Gas":
        for j in range(-1, 2):
            for i in range(-5, 5):
                c = BRASS if (i + j) % 4 < 2 else DARK
                for a in range(scale):
                    for b in range(scale):
                        p.ink(x + i * scale + a, y + j * scale + b, c)
        return
    width = sum(len(font[ch].split("/")[0]) + 1 for ch in gas) - 1
    left = -(width * scale // 2)
    for ch in gas:
        top = ((-3 if along else -4) + (2 if ch == "2" else 0)) * scale
        rows = font[ch].split("/")
        for j, row in enumerate(rows):
            for i, bit in enumerate(row):
                if bit == "0":
                    continue
                for a in range(scale):
                    for b in range(scale):
                        u, v = left + i * scale + a, top + j * scale + b
                        xx, yy = (x + v, y - u - 1) if along else (x + u, y + v)
                        p.ink(xx, yy, PAINT[gas][-1])
        left += (len(rows[0]) + 1) * scale


def shell(p, gas, x0, top, width, bottom):
    """Round ends are hemispheres tangent to the barrel."""
    rng = Random(top + width * 100 + bottom)
    mid, r = x0 + (width - 1) / 2, width / 2
    for y in range(top, bottom + 1):
        for x in range(x0, x0 + width):
            dx = (x - mid) / r
            dy = (y - min(max(y, top + r - 0.5), bottom - r + 0.5)) / r
            distance = hypot(dx, dy)
            if distance > 1:
                continue
            value = (
                0
                if distance > 0.94
                else 1
                if distance > 0.82
                else 2
                if distance > 0.58
                else 3
            )
            fleck = rng.randrange(12)
            if fleck < 3:
                value = max(0, value + (-1 if fleck else 1))
            p.dot(x, y, PAINT[gas][value], dx * 0.96, dy * 0.96)


def boss(p, x, y):
    p.rect(x - 3, y - 2, x + 3, y + 2, IRON, 0.6, 1)
    p.disc(x, y, 2.2, EDGE)
    p.disc(x, y, 1.45, BRONZE)
    p.rect(x - 2, y - 1, x + 2, y, RED, 0.45)
    p.dot(x, y, STEEL)


def cylinder(gas, long, loose):
    p = Tile(16, 48 if long else 32)
    shell(p, gas, 2 if long else 1, 2, 12 if long else 14, p.h - 1)
    for y in [11, 24, 36] if long else [9, 24]:
        p.pipe(1, y, 2, 14, [STEEL], False)
        for x in (0, 13):
            p.rect(x, y - 1, x + 2, y + 2, IRON, 0.55, 1)
            if not loose:
                p.dot(x + 1, y, EDGE)
                p.dot(x + 1, y + 1, SEAM)
    p.pipe(6, 0, 4, 5, [STEEL, EDGE])
    boss(p, 7 if long else 6, 4)
    if not long:
        gauge(p, 11, 5)
    mark(p, gas, 8, 18 if long else 17, True)
    if long:
        p.damage(3, 26, "..#..", "..##.", "####.", ".###.", ".####", "...#.")
        p.damage(9, 8, ".#", "##")
        p.damage(9, 36, "###", "##")
    else:
        p.damage(9, 19, "...#", "..##", "####", ".###", "..#.")
        p.damage(4, 8, "##.", "###", ".#.")
    return p


def standing(gas, loose):
    p = Tile(32, 32)
    if not loose:
        for x in [1, 25]:
            for y in [1, 25]:
                p.rect(x, y, x + 5, y + 5, IRON, 0.55, 1)
                p.disc(x + 2.5, y + 2.5, 1.6, SEAM)
                p.disc(x + 2.5, y + 2.5, 1, EDGE)
    shell(p, gas, 0, 0, 32, 31)
    p.rect(9, 4, 22, 7, STEEL, 0.65, 1)
    boss(p, 12, 5)
    gauge(p, 19, 6, True)
    mark(p, gas, 16, 17)
    p.damage(
        4,
        19,
        "....#..",
        "...###.",
        "..####.",
        "######.",
        ".#####.",
        "...####",
        ".....##",
    )
    p.damage(22, 8, ".##.", "####", ".###", "..#.", "..##")
    p.damage(17, 25, ".#", "##")
    return p


def broad(gas, loose):
    p = Tile(48, 80)
    for x in [1, 17, 33]:
        shell(p, gas, x, 6, 14, 79)
        p.pipe(x + 4, 3, 6, 6, [IRON, STEEL, EDGE])
        p.rect(x + 3, 5, x + 10, 6, IRON, 0.5)
    # One distribution casting, three unions.
    p.pipe(5, 1, 4, 38, [IRON, STEEL], False)
    for x in [5, 21, 37]:
        p.rect(x, 0, x + 5, 4, STEEL, 0.55, 1)
        p.rect(x + 1, 1, x + 4, 3, EDGE, 0.4)
    p.rect(14, 1, 33, 7, IRON, 0.5, 2)
    boss(p, 19, 4)
    gauge(p, 28, 4, True)
    # Pressed shell, raised channels and end retainers.
    p.rect(1, 15, 46, 69, IRON, 0.65, 3)
    for a, b in [(2, 14), (17, 30), (33, 45)]:
        p.rect(a, 16, b, 68, STEEL, 0.55, 2)
        for x in [a + 3, b - 4]:
            for y in [20, 54]:
                p.pipe(x, y, 3, 12, ["82868c", "777d85"])
    for y in (15, 66):
        p.rect(0, y, 47, y + 3, "747880", 0.5, 1)
        p.rect(2, y + 1, 45, y + 2, "a7a9ad", 0.45)
        for x in [2, 15, 30, 43]:
            p.rect(x, y, x + 2, y + 3, IRON, 0.35)
            if not loose:
                p.dot(x + 1, y + 1, EDGE)
                p.dot(x + 1, y + 2, SEAM)
    p.rect(0, 33, 47, 52, SEAM, 0.4, 2)
    p.rect(1, 34, 46, 51, PAINT[gas][2], 0.5, 1)
    p.rect(3, 35, 44, 50, PAINT[gas][3])
    mark(p, gas, 24, 43, scale=2)
    for x in (2, 43):
        p.rect(x, 37, x + 2, 48, IRON, 0.45, 1)
        for y in [38, 47]:
            p.dot(x + 1, y, EDGE)
    p.damage(
        33,
        21,
        "..#..#",
        "..####",
        "..####",
        "######",
        ".#####",
        ".#####",
        "..####",
        "..#####",
        "..###",
        "...#",
    )
    p.damage(
        7,
        47,
        ".....#",
        "....###",
        "...####.",
        "########",
        "#########",
        "..######",
        "..###..#",
        "..##",
    )
    p.damage(20, 66, "..#######", ".#######", "########", "####..##", ".#")
    p.damage(39, 10, "##.", "###", ".##")
    p.damage(17, 2, "..#", "###", ".##")
    return p


def draw():
    for size, make in [
        ("1x2", lambda g, l: cylinder(g, False, l)),
        ("2x2", standing),
        ("1x3", lambda g, l: cylinder(g, True, l)),
        ("3x5", broad),
    ]:
        for loose in [False, True]:
            for gas in PAINT:
                p = make(gas, loose)
                if loose:
                    p.pack()
                base = "Tank" + size
                end = "Loose" if loose else ""
                p.pair(base + gas + end, key=base + end, mapped=gas == "O2")
    p = Tile()
    for x, y in [(8, 3), (9, 2), (10, 1), (11, 1), (12, 2)]:
        p.dot(x, y, STEEL)
    p.rect(10, 3, 14, 9, "eedcb1", cut=1)
    p.dot(12, 4, SEAM)
    p.rect(10, 7, 14, 8, RED)
    save("FillTag", p.paint)
