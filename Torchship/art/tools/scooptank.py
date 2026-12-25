"""The atmosphere scoop's and the 4x4 bulk tank's pictures, every form, written straight into Torchship/res.

Run on its own: python3 Torchship/art/tools/scooptank.py [scoop.png]. build.py does not call it, and it writes no other
picture. Nothing here reads stock art.

- The 4x4 bulk tank: the author's chosen picture (studies/tank44-art/take-b), drawn by tank44.py in each designation's
  paint and stencil, then the damaged and loose forms and the two normal maps made from it here.
- The scoop: its running picture, ItmTsScoopOn.png, is the author's (studies/scoop-art/take-45b7, 25 Dec 2026: the
  output coupling runs to the bottom edge, no inward arrows). To change it, give the new picture's path (it is copied in
  as ItmTsScoopOn) or replace ItmTsScoopOn.png and run this with no argument: the off form (its amber display dark),
  damaged, loose (its lower three tiles on the tan packing board), loose damaged and the two normal maps are made from it.
"""

import sys
from pathlib import Path

import numpy as np
from PIL import Image

import tank44
from pixel import Tile
from tanks import PAINT

RES = Path(__file__).resolve().parents[2] / "res"
SCOOP_ON = RES / "ItmTsScoopOn.png"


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


TAKE_B = Path("/home/gareth/workspaces/modding/ostranauts/studies/tank44-art/take-b/tank.png")


def tanks():
    if TAKE_B.exists():
        same = np.array_equal(np.array(tank44.draw("N2")), np.array(Image.open(TAKE_B).convert("RGBA")))
        print("4x4 N2 against the author's take-b:", "the same, pixel for pixel" if same else "DIFFERENT")
    normal = shading_normal(np.array(tank44.draw("N2")), 1.6)
    normal[28:35, 23:41, :3] = (127, 127, 255)       # the plate's face flat: one map for every designation, no letters in it
    for loose in (False, True):
        end = "Loose" if loose else ""
        for gas in PAINT:
            paint = np.array(tank44.draw(gas))
            n = normal.copy()
            if loose:
                p = Tile(64, 64)
                p.paint[:, :] = paint
                p.n = n
                p.pack()
                paint, n = p.paint, p.n
            mask = holes((64, 64), TANK_CUTS)
            write(f"Tank4x4{gas}{end}", paint)
            write(f"Tank4x4{gas}Dmg{end}", damaged(paint, n, mask))
            if gas == "O2":
                n = n.copy()
                n[mask & (paint[:, :, 3] > 0), :3] = (127, 127, 255)
                n[paint[:, :, 3] == 0] = 0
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
    scoop(Path(sys.argv[1]) if len(sys.argv) > 1 else SCOOP_ON)
    print("written to", RES)
