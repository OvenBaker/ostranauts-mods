"""Delivery north of the bulkhead, both intakes below it."""

from pixel import DARK, EDGE, IRON, RED, SEAM, STEEL, WHITE, Tile, gauge

TEAL = ["233238", "30464c", "385258"]
ORANGE = ["974520", "ac5223", "bf612a", "c7672d"]


def intake(p, x):
    p.rect(x + 1, 33, x + 14, 47, IRON, 0.55, 2)
    p.rect(x + 2, 34, x + 13, 46, TEAL[0], 0.55, 1)
    p.rect(x + 3, 35, x + 12, 45, "17262b", -0.45, 1)
    for y in range(36, 46, 2):
        p.pipe(x + 3, y, 1, 10, [TEAL[1], "507078", "617c81"], False)
        for k in range(4, 12):
            p.dot(x + k, y, "58767d", 0, -0.5)
            p.dot(x + k, y + 1, TEAL[0], 0, 0.5)
    for i in [2, 13]:
        for j in [35, 45]:
            p.dot(x + i, j, EDGE)
    p.rect(x + 6, 46, x + 9, 47, STEEL, 0.35)


def pump():
    p = Tile(32, 48)
    # Neck and power take-off
    p.pipe(3, 10, 10, 25, [SEAM, IRON, STEEL, EDGE])
    for y in (14, 17, 29, 32):
        p.rect(2, y, 13, y + 1, IRON, 0.55)
        p.rect(4, y, 11, y, STEEL)
    p.rect(11, 15, 15, 21, SEAM, 0.5, 1)
    p.rect(13, 16, 15, 19, STEEL, 0.4)
    p.rect(14, 17, 15, 18, DARK)
    p.pipe(0, 13, 2, 10, ["a16b2f", "dca237"])
    p.rect(0, 14, 2, 15, IRON, 0.4)
    p.rect(0, 19, 2, 20, IRON, 0.4)
    # Enamel delivery box with slats, status lens, flow arrow.
    p.rect(0, 0, 15, 13, STEEL, 0.55, 2)
    p.rect(1, 1, 14, 12, WHITE, 0.45, 1)
    p.rect(2, 1, 13, 7, SEAM, -0.5)
    for x in range(3, 14, 2):
        p.pipe(x, 0, 1, 8, [EDGE])
        for y in range(1, 8):
            p.dot(x, y, "d3d1ca", -0.48, 0)
            p.dot(x - 1, y, IRON, 0.48, 0)
    p.rect(11, 9, 14, 12, SEAM, 0.4)
    p.rect(12, 10, 13, 11, "273932", -0.5)
    for x, y in [
        (7, 8),
        (6, 9),
        (7, 9),
        (8, 9),
        (5, 10),
        (6, 10),
        (7, 10),
        (8, 10),
        (9, 10),
        (7, 11),
        (7, 12),
    ]:
        p.ink(x, y, RED)
    for y in (9, 11):
        p.dot(2, y, IRON)
    # Capped orange motor. The gauge carries one red limit tick.
    p.rect(1, 19, 14, 29, SEAM, 0.6, 2)
    p.pipe(2, 19, 12, 11, ORANGE)
    p.disc(7.5, 24.5, 7.45, ORANGE[0], 0.85)
    p.disc(7.5, 24.5, 6.45, ORANGE[2], 0.65)
    p.disc(7.5, 24.5, 5.55, ORANGE[3], 0.38)
    for x, y in [(3, 21), (4, 21), (3, 22), (12, 26), (11, 29), (6, 19)]:
        p.ink(x, y, IRON)
    gauge(p, 8, 24, True)
    for x in (4, 7, 10):
        p.rect(x, 28, x + 1, 28, ORANGE[0])
    # Crossover duct runs behind the two filter baskets.
    p.pipe(11, 36, 9, 10, [SEAM, IRON, STEEL], False)
    intake(p, 0)
    intake(p, 16)
    p.rect(14, 37, 17, 43, STEEL, 0.45)
    p.rect(15, 38, 16, 42, IRON, 0.45)
    p.damage(3, 2, "..#..", "..##.", "####.", ".####", "..##.")
    p.damage(9, 24, "...#", "..##", "####", "###.", "..#.")
    p.damage(18, 37, "....#..", "...###.", "######.", "#######", "..####.", "....#..")
    p.damage(3, 40, "##.", "###", ".#.")
    return p


def vent():
    p = Tile()
    p.pipe(4, 0, 8, 7, [IRON, STEEL, EDGE])
    p.rect(3, 1, 12, 4, SEAM, 0.5, 1)
    p.rect(4, 2, 11, 3, STEEL, 0.45)
    p.rect(6, 3, 9, 3, RED)
    p.rect(0, 5, 15, 15, IRON, 0.5, 1)
    p.rect(1, 5, 14, 14, "a2b4bd", 0.4, 1)
    p.rect(2, 6, 13, 13, DARK, -0.55)
    for x in range(3, 14, 2):
        for y in range(6, 14):
            p.dot(x, y, "afc4ce" if y < 9 or (x + y) % 5 == 0 else STEEL, 0.45, 0)
    p.rect(1, 9, 14, 9, IRON, 0.4)
    for x, y in [
        (3, 6),
        (4, 6),
        (5, 6),
        (5, 7),
        (9, 6),
        (11, 6),
        (10, 9),
        (11, 9),
        (13, 12),
        (12, 14),
    ]:
        p.ink(x, y, "d9e4e4")
    for x in (1, 14):
        for y in (6, 13):
            p.dot(x, y, SEAM)
    p.damage(3, 7, "...#", "..##", "####", "####", ".##.")
    p.damage(8, 3, "##", ".##")
    return p


def draw():
    for name, make in [("LPumpR", pump), ("VentTarget", vent)]:
        for loose in (False, True):
            p = make()
            if loose:
                p.pack()
            p.pair(name + ("Loose" if loose else ""), mirror=make == pump)
