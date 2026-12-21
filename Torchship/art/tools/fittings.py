"""Port positions are tile-centred. A tap rotates around its spindle."""

from math import atan2, hypot, pi

from pixel import (
    BRASS,
    BRONZE,
    DARK,
    EDGE,
    GOLD,
    GRIP,
    IRON,
    RED,
    SEAM,
    STEEL,
    WHITE,
    Tile,
    gauge,
    save,
)

COPPER = [BRONZE, BRASS, GOLD]
METAL = [IRON, STEEL, EDGE]


def tap(p, x, y, across=False):
    for i in range(-2, 3):
        for j in [-1, 0]:
            u, v = (i, j) if across else (j, i)
            p.dot(x + u, y + v, RED if j == -1 else GRIP)
    p.dot(x, y, EDGE)


def outlet(p, x):
    p.pipe(x - 3, 10, 6, 6, COPPER)
    p.rect(x - 4, 12, x + 3, 15, IRON, 0.5, 1)
    p.pipe(x - 4, 13, 8, 2, METAL)
    p.rect(x - 2, 15, x + 1, 15, DARK)


def regulator(p, x, y, num):
    p.disc(x, y, 3.2, BRONZE)
    p.disc(x, y, 3.05, "306a41")
    p.disc(x, y, 2.1, "398156", 0.5)
    marks = ["010/110/010/010/111", "111/001/111/100/111", "111/001/011/001/111"]
    for j, row in enumerate(marks[num - 1].split("/"), y - 2):
        for i, bit in enumerate(row, x - 1):
            if bit == "1":
                p.ink(i, j, WHITE)


def coupler(bar, priority):
    p = Tile(48 if bar else 16)
    cx = p.w // 2
    p.pipe(3 if bar else 0, 5, 6, 42 if bar else 16, COPPER, False)
    if bar:
        for x in (3, 12, 33, 42):
            p.pipe(x, 4, 8, 3, METAL, False)
        for x in (8, 40):
            p.rect(x - 3, 5, x + 2, 11, BRONZE, 0.6, 1)
            p.disc(x - 0.5, 8, 2.2, BRASS)
            p.dot(x, 8, IRON)
    else:
        for x in (0, 14):
            p.pipe(x, 4, 8, 2, METAL, False)
    outlet(p, cx)
    for x in [8, 24, 40] if bar else [8]:
        p.pipe(x - 3, 0, 6, 8, COPPER)
        p.pipe(x - 4, 0, 8, 2, METAL)
    if priority:
        p.disc(cx - 0.5, 8, 3.6, BRONZE)
        p.disc(cx - 0.5, 8, 2.6, STEEL)
        p.disc(cx - 0.5, 8, 1.3, SEAM)
        for k, (x, y) in enumerate(
            [(8, 3), (24, 3), (40, 3)] if bar else [(3, 8), (8, 3), (12, 8)]
        ):
            regulator(p, x, y, k + 1)
        p.damage(5 if bar else 1, 6, "##.", "###", "###", ".##")
    else:
        for x in [8, 24, 40] if bar else [8]:
            tap(p, x, 3)
        if not bar:
            tap(p, 3, 8, True)
            tap(p, 12, 8, True)
        gauge(p, cx, 8, bar)
        p.damage(6 if bar else 1, 6, ".##.", "####", "###.", "..#.")
    if bar:
        p.damage(34, 6, "..##", "####", "###")
    p.damage(cx - 1, 12, "##.", "###")
    return p


def splitter():
    p = Tile()
    p.pipe(6, 6, 4, 10, COPPER)
    p.pipe(6, 6, 4, 10, COPPER, False)
    p.pipe(5, 14, 6, 2, METAL)
    p.pipe(14, 5, 6, 2, METAL, False)
    p.rect(4, 4, 10, 10, BRONZE, 0.6, 1)
    p.disc(7, 7, 2.6, BRASS)
    p.disc(7, 7, 1.45, IRON)
    p.dot(7, 7, EDGE)
    tap(p, 12, 8, True)
    tap(p, 8, 12)
    p.damage(9, 6, "##..", "####", "..##")
    p.damage(7, 12, "##", ".#")
    return p


def selector(which):
    p = Tile()
    p.pipe(0, 6, 6, 16, COPPER, False)
    for x in (0, 14):
        p.pipe(x, 5, 8, 2, METAL, False)
    outlet(p, 8)
    p.rect(1, 0, 14, 7, SEAM, 0.45, 1)
    p.disc(7.5, 8.5, 5.1, IRON)
    p.disc(7.5, 8.5, 4.1, BRONZE)
    p.disc(7.5, 8.5, 3.5, BRASS, 0.3)
    # A, a closed stop, B. Leave all three clear of the throw.
    for x, mark in [
        (2, "010/101/111/101/101"),
        (6, "0000/0000/1111/0000"),
        (11, "110/101/110/101/110"),
    ]:
        for j, row in enumerate(mark.split("/"), 1):
            for i, bit in enumerate(row, x):
                if bit == "1":
                    p.ink(i, j, WHITE)
    for k in range(1, 7):
        for i in range(3):
            x, y = {"A": (8 - k, 8 + i), "B": (7 + k, 8 + i), "Shut": (7 + i, 10 - k)}[
                which
            ]
            p.ink(x, y, GRIP if i == 1 else RED)
    p.disc(7.5, 9, 1.55, SEAM)
    p.disc(7.5, 9, 1.15, EDGE)
    p.damage(3, 7, "...#", "..##", "####", ".###", "..#")
    p.damage(11, 3, "##", ".##")
    return p


def pressure():
    p = Tile()
    for y in range(10, 15):
        p.pipe(5, y, 6, 1, METAL if y % 2 == 0 else [SEAM, IRON])
    for y in range(1, 13):
        for x in range(2, 14):
            dx, dy = x - 7.5, y - 6.5
            if hypot(dx, dy) < 6:
                sector = int((atan2(dy, dx) + pi) * 6 / pi)
                p.dot(x, y, DARK if sector % 2 else "ffb214", dx / 8, dy / 8)
    p.disc(7.5, 6.5, 4.2, IRON)
    p.disc(7.5, 6.5, 3.55, STEEL)
    p.disc(7.5, 6.5, 2.6, EDGE, 0.3)
    for i in range(4):
        p.ink(6 + i, 8 - i, SEAM)
    p.damage(3, 4, "###", "##.", "##.", ".#.")
    p.damage(8, 10, ".#", "##")
    return p


def refiller(lit=False):
    p = Tile()
    p.pipe(1, 3, 5, 8, METAL)
    for y in (3, 5, 10):
        p.rect(1, y, 5, y, SEAM)
    p.rect(2, 2, 4, 3, BRASS, 0.4)
    # South-facing split ring with a clear central bore.
    for y in range(4, 15):
        for x in range(2, 14):
            dx, dy = x - 7.5, y - 9
            r = hypot(dx, dy)
            if 3 < r < 5.6 and (dy < 2 or abs(dx) > 1.5):
                slope = (r - 4.3) * 0.55
                p.dot(
                    x,
                    y,
                    SEAM if r < 3.8 else EDGE if r < 4.9 else IRON,
                    slope * dx / r,
                    slope * dy / r,
                )
    for x in (3, 10):
        p.rect(x, 12, x + 2, 14, STEEL, 0.6)
        p.rect(x, 13, x + 2, 13, BRASS)
    p.disc(12, 4, 3.16, SEAM)
    p.disc(12, 4, 2.55, "ffb214" if lit else DARK, 0.35)
    # Bottle silhouette with diagonal overstrike.
    for j, row in enumerate(("..o..", ".ooo.", ".ooo.", ".ooo.", ".ooo."), 2):
        for i, bit in enumerate(row, 10):
            if bit == "o":
                p.ink(i, j, WHITE if lit else IRON)
        p.ink(16 - j, j, RED if lit else STEEL)
    p.damage(2, 6, ".##", "###", "##.")
    p.damage(11, 10, ".#", "#.", "#.", "#.")
    return p


def draw():
    for loose in (False, True):
        for name, make in [
            ("CouplerCross", lambda: coupler(False, False)),
            ("CouplerBar", lambda: coupler(True, False)),
            ("PriorityCross", lambda: coupler(False, True)),
            ("PriorityBar", lambda: coupler(True, True)),
            ("Splitter", splitter),
            ("Refiller", refiller),
        ]:
            p = make()
            if loose:
                p.pack()
            p.pair(name + ("Loose" if loose else ""))
    save("RefillerRefused", refiller(True).paint)
    for state in ["A", "B", "Shut"]:
        p = selector(state)
        save("SwitchConn" + state, p.paint)
    p.n[p.holes, :3] = (127, 127, 255)
    save("SwitchConnn", p.n)
    p.paint[p.holes] = 0
    save("SwitchConnDmg", p.paint)
    p = selector("Shut")
    p.pack()
    p.pair("SwitchConnLoose")
    p = pressure()
    p.pack()
    p.pair("PressureValve")
    for state in ("Open", "Shut"):
        p = Tile()
        tap(p, 8, 3, state == "Shut")
        save("Tap" + state, p.paint)
