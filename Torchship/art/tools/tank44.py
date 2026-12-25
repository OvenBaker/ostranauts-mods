"""The 4x4 bulk tank, set into the deck: the author's chosen picture (studies/tank44-art/take-b, drawn through Codex,
25 Dec 2026), as its build.py draws it, with the gas's paint and stencil as a parameter.

Three cylinders under a slotted deck grating, a flat jacket across their middles, and a closed dome rising through the
centre 2x2 with a small designation plate on it. No valve, gauge, neck or port. For "N2" this draws take-b's tank.png
pixel for pixel (scooptank.py checks that when the original is at hand). Nothing here reads stock art.
"""

from PIL import Image, ImageDraw

from tanks import PAINT, SMALL

INK, PIT, LIP, DEEP, MID, STEEL, EDGE, SHINE = ("#171a1b", "#232526", "#30373c", "#42494e", "#545b60", "#666d72", "#797f85", "#90939a")
BRASS, DARK = "#dca237", "#292d31"

# take-b's own N2 stencil, at native size; the other designations in the small stencil font our other tanks use.
N2 = ("#...#..###", "##..#....#", "#.#.#..###", "#..##..#..", "#...#..###")


def stencil(gas):
    """Rows of '#' and '.', five high, for the plate."""
    if gas == "N2":
        return N2
    rows = ["", "", "", "", ""]
    for k, ch in enumerate(gas):
        glyph = SMALL[ch].split("/")
        for j in range(5):
            rows[j] += ("." if k else "") + glyph[j].replace("1", "#").replace("0", ".")
    return tuple(rows)


def draw(gas):
    """The tank, 64x64 RGBA, in this designation's paint and stencil."""
    tone = ["#" + c for c in PAINT[gas][:5]]
    ink_mark = "#" + PAINT[gas][5]
    tank = Image.new("RGBA", (64, 64))
    d = ImageDraw.Draw(tank)

    def bar(x, y, r, b, c):
        d.rectangle((x, y, r, b), fill=c)

    def plate(x, y, r, b, cut, c):
        for j in range(y, b + 1):
            i = max(0, cut - min(j - y, b - j))
            bar(x + i, j, r - i, j, c)

    # The well's frame.
    for i, c in enumerate([INK, DEEP, LIP, INK]):
        plate(i, i, 63 - i, 63 - i, 4 - i, c)
    # Three bottles, banded round their shoulders.
    for x in (14, 32, 50):
        for y in range(6, 60):
            e = min(y - 6, 59 - y)
            radius = [3, 5, 6, 7, 7, 8, 8, 9][min(7, e)]
            for i in range(radius):
                t = min([0, 1, 2, 2, 3, 3, 3, 3, 3, 3][radius - i - 1], min(e + 1, 3))
                if t == 3 and (i, e) in {(3, 5), (2, 6), (4, 8), (3, 9), (1, 4)}:
                    t = 4
                if e < 2:
                    t = min(t, 1)
                for u in (x - i - 1, x + i):
                    bar(u, y, u, y, tone[t])
    # A flat jacket between the bottles' ends, then the well darkened under the grate.
    plate(4, 21, 59, 41, 2, INK)
    for x in (5, 23, 41):
        bar(x, 22, x + 17, 40, DEEP)
        bar(x + 1, 22, x + 16, 40, STEEL)
        for i in (4, 11):
            bar(x + i, 22, x + i + 2, 40, MID)
    for y in (21, 40):
        bar(4, y, 59, y + 1, EDGE)
    bar(4, 28, 59, 37, tone[2])
    for y in range(4, 60):
        for x in range(4, 60):
            rgb = tank.getpixel((x, y))[:3]
            tank.putpixel((x, y), tuple(round(7 + v * 0.53) for v in rgb) + (255,))
    # The deck grating over it.
    for y in range(6, 60, 5):
        for x in (4, 23, 42):
            bar(x, y, x + 17, y, "#3c4348")
            bar(x, y + 1, x + 17, y + 1, "#2b2e34")
    for x in (21, 40):
        bar(x, 3, x + 2, 60, LIP)
        bar(x + 1, 3, x + 1, 60, DEEP)
    for y in (21, 41):
        bar(3, y, 60, y, DEEP)
        for x in (21, 40):
            bar(x, y, x + 2, y + 1, PIT)
            bar(x + 1, y, x + 1, y, STEEL)
    for x in (4, 58):
        for y in (4, 58):
            bar(x, y, x + 1, y + 1, MID)
    # The closed dome through the centre 2x2.
    d.ellipse((16, 16, 47, 47), fill=INK)
    d.ellipse((17, 17, 46, 46), fill=DEEP)
    d.ellipse((17, 17, 46, 45), fill=STEEL)
    d.ellipse((18, 18, 45, 45), fill=LIP)
    for y in range(18, 46):
        for x in range(18, 46):
            dx, dy = abs(x - 31.5), abs(y - 31)
            radius = (dx ** 2 + (dy * 14 / 13.5) ** 2) ** 0.5
            if radius <= 14:
                grain = ((int(dx) * 7 + int(dy) * 11) % 13 - 6) / 9
                r = radius + grain
                d.point((x, y), tone[0 if r > 13 else 1 if r > 11.6 else 2 if r > 9.6 else 3])
    # The designation plate on the dome.
    plate(20, 27, 43, 35, 2, LIP)
    plate(21, 28, 42, 34, 1, tone[0])
    bar(22, 29, 41, 33, tone[3])
    for x, step in ((22, 1), (41, -1)):
        bar(x, 29, x, 33, EDGE)
        for y in (29, 33):
            d.point((x + step, y), SHINE)
    if gas == "Gas":
        # Any gas: the hazard stripes our other any-gas tanks carry, in place of letters.
        for y in range(29, 34):
            for x in range(24, 40):
                d.point((x, y), BRASS if (x + y) % 4 < 2 else DARK)
    else:
        rows = stencil(gas)
        left = 32 - (len(rows[0]) + 1) // 2 if gas != "N2" else 27
        for y, row in enumerate(rows, 29):
            for x, px in enumerate(row, left):
                if px == "#":
                    d.point((x, y), ink_mark)
    return tank
