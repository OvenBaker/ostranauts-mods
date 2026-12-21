"""Rubber hose with a replaceable tracer. The atlas stores path geometry only."""

from math import hypot

from fittings import tap
from pixel import BRASS, BRONZE, EDGE, GOLD, IRON, STEEL, Tile

INDEX = (1, 3, 11, 12, 7, 14, 0, 13, 15, 2, 4, 8, 6, 10, 5, 9)
RUBBER = "26292b"
TRACER = "e5b539"
CORE = "424649"
BAND = "888b8d"


def run(p, vertical, start, end, clamp):
    for j in range(start, end):
        for i, c in enumerate([RUBBER, TRACER, CORE, RUBBER]):
            n = (i - 1.5) / 2
            if vertical:
                p.dot(i + 6, j, c, n, 0)
            else:
                p.dot(j, i + 6, c, 0, n)
    if clamp is not None:
        a, b = (5, clamp) if vertical else (clamp, 5)
        p.pipe(a, b, 6, 2, [IRON, BAND, EDGE], vertical)


def elbow(p, code):
    # Circle centre at the intersection of the two connected tile edges.
    cx, cy = (15.5 if code & 2 else -0.5), (-0.5 if code & 8 else 15.5)
    for y in range(16):
        for x in range(16):
            dx, dy = x - cx, y - cy
            r = hypot(dx, dy)
            delta = r - 8
            clamp = abs(abs(dx) - abs(dy)) <= 1
            if abs(delta) > (2.8 if clamp else 2):
                continue
            n = delta / (2.8 if clamp else 2)
            if clamp:
                c = EDGE if abs(delta) < 1 else BAND if abs(delta) < 2 else IRON
            elif abs(delta) > 1:
                c = RUBBER
            else:
                # Follow the inner or outer surface to the matching stripe.
                c = TRACER if delta * (dx if abs(dx) > abs(dy) else dy) < 0 else CORE
            if y in (0, 15):
                p.dot(x, y, c, (x - 7.5) / 2, 0)
            elif x in (0, 15):
                p.dot(x, y, c, 0, (y - 7.5) / 2)
            else:
                p.dot(x, y, c, n * dx / r, n * dy / r)


def segment(code):
    p = Tile()
    if code in (3, 5, 10, 12):
        elbow(p, code)
    elif code in (6, 9):
        run(p, code == 9, 0, 16, 7)
    elif code in (0, 1, 2, 4, 8):
        vertical = code in (1, 8)
        start, end = (3, 13) if not code else (0, 10) if code in (4, 8) else (6, 16)
        run(p, vertical, start, end, None)
        for a in [start, end - 2] if not code else [start if start else end - 2]:
            x, y = (5, a) if vertical else (a, 5)
            p.pipe(x, y, 6, 2, [BRONZE, BRASS, GOLD], vertical)
    else:
        # Legacy masks only. Let an unbroken line cover a separate line or tail.
        over = 9 if code & 9 == 9 else 6
        p = segment(code ^ over)
        run(p, over == 9, 0, 16, 3)
    # A tear in the jacket; leave both seam rows at every edge untouched.
    if code in (3, 5, 10, 12):
        x, y = (8 if code & 2 else 6), (4 if code & 8 else 10)
    elif code == 9 or code in (1, 8):
        x, y = 7, 10 if code & 1 else 4
    elif code == 6 or code in (0, 2, 4):
        x, y = 10 if code & 2 else 4, 7
    else:
        x, y = 7, 7
    p.damage(x - 1, y - 1, ".##", "##.", ".#.")
    return p


def sheet():
    atlas = Tile(64, 64)
    for code, f in enumerate(INDEX):
        p = segment(code)
        x, y = 16 * (f % 4), 16 * (3 - f // 4)
        for target, source in [
            (atlas.paint, p.paint),
            (atlas.n, p.n),
            (atlas.holes, p.holes),
        ]:
            target[y : y + 16, x : x + 16] = source
    atlas.pair("HoseSheet")


def coil():
    p = Tile()
    for x in range(1, 15):
        for y in range(1, 15):
            dx, dy = x - 7.5, y - 7.5
            r = hypot(dx, dy)
            if 1.5 < r < 7:
                n = (r - (5.6 if r > 4.2 else 2.9)) / 1.4
                c = RUBBER if abs(n) > 0.61 else TRACER if n < 0 else CORE
                p.dot(x, y, c, n * dx / r, n * dy / r)
    p.rect(6, 1, 8, 5, BAND, 0.4)
    p.rect(6, 2, 8, 3, EDGE, 0.4)
    p.pipe(8, 10, 4, 7, [RUBBER, CORE], False)
    p.rect(8, 11, 14, 11, TRACER)
    p.pipe(12, 9, 6, 2, [BRONZE, BRASS, GOLD], False)
    p.pack()
    p.pair("HoseLoose", damaged=False)


def end(loose):
    p = Tile()
    run(p, True, 11, 16, None)
    p.pipe(5, 10, 6, 3, [BRONZE, BRASS])
    p.rect(3, 8, 12, 11, BRONZE, 0.55, 1)
    p.rect(4, 8, 11, 10, BRASS, 0.4)
    p.pipe(5, 6, 6, 3, [IRON, STEEL, EDGE])
    p.rect(4, 5, 11, 6, STEEL, 0.45, 1)
    p.rect(6, 5, 9, 5, RUBBER)
    tap(p, 4, 9, True)
    p.damage(4, 8, ".##", "###", ".#.")
    if loose:
        p.pack()
    p.pair("HoseEnd" + ("Loose" if loose else ""))


def draw():
    sheet()
    coil()
    end(False)
    end(True)
