"""Script-made stand-ins for the atmosphere scoop and the 4x4 bulk tank, written straight into Torchship/res.

Run on its own (python3 Torchship/art/tools/standins.py [scoop.png]); build.py does not call it and it writes no other
picture. Nothing here reads stock art.

- The 4x4 bulk tank is a plain stand-in, and looks it: a deck plate in the gas's paint with a black and yellow band
  along its top edge and a round head in the middle 2x2. Real art is to be drawn.
- The scoop's installed picture is the author's chosen design (studies/scoop-art/take-45b/scoop.png, 64x80), copied in
  as the running form. The other forms are made from it here: off (its amber display dark), damaged (pieces cut out),
  loose (its lower three tiles on the tan packing board), loose damaged, and two normal maps worked out from its shading.
"""

import sys
from pathlib import Path

import numpy as np
from PIL import Image

from pixel import DARK, EDGE, IRON, SEAM, STEEL, TAN, Tile
from tanks import PAINT, mark

RES = Path(__file__).resolve().parents[2] / "res"
SCOOP = Path("/home/gareth/workspaces/modding/ostranauts/studies/scoop-art/take-45b/scoop.png")
YELLOW = "d8b21c"


def write(name, data):
    Image.fromarray(np.ascontiguousarray(data)).save(RES / f"ItmTs{name}.png")


def holes(alpha_shape, cuts):
    """A mask of the pieces cut out: (x, y, rows) with '#' for a hole."""
    m = np.zeros(alpha_shape, bool)
    for x, y, rows in cuts:
        for j, row in enumerate(rows):
            for i, c in enumerate(row):
                if c == "#":
                    m[y + j, x + i] = True
    return m


def damaged(paint, n, mask):
    hole = mask & (paint[:, :, 3] > 0)
    torn = paint.copy()
    torn[hole] = 0
    return torn


# ---------------------------------------------------------------- the 4x4 tank

TANK_CUTS = [
    (40, 8, ["..#..", ".####", "#####", ".###.", "..#"]),
    (6, 44, ["...#", ".####", "######", "#####", ".##"]),
    (26, 24, [".##", "###", ".#"]),
]


def tank(gas, loose):
    p = Tile(64, 64)
    dark, a, b, c, d, ink = PAINT[gas]
    # The deck plate over the ring that lies under the floor: flat, painted, a seam where the ring meets the head.
    p.rect(0, 0, 63, 63, SEAM, 0.5, 2)
    p.rect(1, 1, 62, 62, b, 0.3, 1)
    for y in range(4, 62, 4):
        for x in range(3, 61):
            if (x + y) % 8 < 1:
                p.dot(x, y, a)
    # The stand-in band: black and yellow along the top edge.
    for x in range(2, 62):
        for y in range(2, 6):
            p.dot(x, y, YELLOW if (x + y) // 3 % 2 else DARK)
    # The head in the middle 2x2: a round hatch with a valve boss and a gauge.
    p.rect(14, 14, 49, 49, IRON, 0.5, 4)
    p.disc(31.5, 31.5, 15.5, STEEL, 0.6)
    p.disc(31.5, 31.5, 13.0, c, 0.3)
    for ang in range(8):
        import math
        x = round(31.5 + 14.3 * math.cos(ang * math.pi / 4))
        y = round(31.5 + 14.3 * math.sin(ang * math.pi / 4))
        p.dot(x, y, EDGE)
    p.rect(28, 17, 35, 22, IRON, 0.5, 1)
    p.rect(30, 18, 33, 21, EDGE, 0.4)
    p.disc(44, 44, 3.0, "e0ddd1", 0.4)
    p.dot(44, 44, DARK)
    p.dot(45, 42, "a00909")
    mark(p, gas, 32, 32, scale=2)
    if loose:
        p.pack()
    mask = holes((64, 64), TANK_CUTS)
    return p, mask


def tanks():
    for loose in (False, True):
        end = "Loose" if loose else ""
        for gas in PAINT:
            p, mask = tank(gas, loose)
            write(f"Tank4x4{gas}{end}", p.paint)
            write(f"Tank4x4{gas}Dmg{end}", damaged(p.paint, p.n, mask))
            if gas == "O2":
                n = p.n.copy()
                n[mask & (p.paint[:, :, 3] > 0), :3] = (127, 127, 255)
                n[p.paint[:, :, 3] == 0] = 0
                write(f"Tank4x4{end}n", n)


# ---------------------------------------------------------------- the scoop

SCOOP_CUTS = [
    (6, 14, ["..##", ".####", "######", ".#####", "..###", "...#"]),
    (46, 26, ["...#", "..###", ".####", "#####", ".##"]),
    (20, 56, [".##", "####", ".###", "..#"]),
    (52, 60, ["##", "###", ".#"]),
]
DISPLAY = (35, 66, 44, 70)      # the amber display in the control box, x0, y0, x1, y1 inclusive


def shading_normal(rgba, strength=2.2):
    """A normal map from the picture's own shading: brighter towards the light, so the slope follows the brightness."""
    lum = rgba[:, :, :3].astype(float) @ np.array([0.299, 0.587, 0.114]) / 255.0
    alpha = rgba[:, :, 3] > 0
    lum = np.where(alpha, lum, 0.0)
    gx = np.zeros_like(lum)
    gy = np.zeros_like(lum)
    gx[:, 1:-1] = (lum[:, 2:] - lum[:, :-2]) / 2
    gy[1:-1, :] = (lum[2:, :] - lum[:-2, :]) / 2
    nx, ny = -gx * strength, -gy * strength
    length = np.sqrt(nx * nx + ny * ny + 1.0)
    out = np.zeros(rgba.shape, np.uint8)
    out[:, :, 0] = np.clip(np.round(127 + 127 * nx / length), 0, 255)
    out[:, :, 1] = np.clip(np.round(127 + 127 * ny / length), 0, 255)
    out[:, :, 2] = np.clip(np.round(127 + 128 / length), 0, 255)
    out[:, :, 3] = np.where(alpha, 255, 0)
    out[~alpha] = 0
    return out


def packed(rows):
    """The lower three tiles of the scoop on the tan packing board, 64x48."""
    p = Tile(64, 48)
    p.paint[:, :] = rows
    p.n = shading_normal(rows)
    p.pack()
    return p


def scoop(path):
    on = np.array(Image.open(path).convert("RGBA"))
    assert on.shape == (80, 64, 4), "the scoop's picture is 64x80"
    on[:, :, 3] = np.where(on[:, :, 3] >= 128, 255, 0)
    on[on[:, :, 3] == 0] = 0
    off = on.copy()
    x0, y0, x1, y1 = DISPLAY
    box = off[y0:y1 + 1, x0:x1 + 1]
    amber = (box[:, :, 0].astype(int) > 150) & (box[:, :, 0].astype(int) > box[:, :, 2].astype(int) + 60)
    box[amber, :3] = (0x4e, 0x46, 0x2c)
    n = shading_normal(on)
    mask = holes((80, 64), SCOOP_CUTS)
    write("ScoopOn", on)
    write("Scoop", off)
    write("ScoopDmg", damaged(off, n, mask))
    write("Scoopn", n)
    p = packed(off[32:80].copy())
    write("ScoopLoose", p.paint)
    write("ScoopDmgLoose", damaged(p.paint, p.n, holes((48, 64), [(x, y - 32, r) for x, y, r in SCOOP_CUTS if y >= 32])))
    write("ScoopLoosen", p.n)


if __name__ == "__main__":
    tanks()
    scoop(Path(sys.argv[1]) if len(sys.argv) > 1 else SCOOP)
    print("written to", RES)
