"""Draw at one pixel per sample. Coordinates include both ends of a stroke."""
from math import copysign
import numpy as np
from PIL import Image
from pixel import Tile, OUT, TAN, rgba

NAMES = {48: "ItmTsStationNav2", 80: "ItmTsStationNavTandem"}      # width in pixels: file name
WELL, BASE, CASE, RAIL = "0a0c0e", "13181a", "1c242a", "293136"
RIM, LIP, NICKEL = "363e42", "4b565b", "606b70"
GLASS, TINT = "101b23", "182832"
SLOT, BED, CAP, PALE, BAR = "232425", "303031", "424243", "535354", "656566"
LEDS = dict(r="ea3545", a="f4c839", g="28d672", w="f2f1df")
BLUE = "afcff2"


class Console(Tile):
    def __init__(self, w):
        super().__init__(w, 48)
        self.panes = []
        self.keys = {}
        self.centres = (24,) if w == 48 else (24, 56)
        chassis(self)
        for c in self.centres:
            seat(self, c)
        for right in (False, True):
            wing(self, right)
        if w == 80:
            common_bank(self)
        else:
            self.rect(23, 1, 24, 14, WELL)
            for y in (2, 6, 12):
                self.rect(23, y, 24, y, RAIL, .39)

    def key(self, x, y, colour):
        self.dot(x, y, LIP, 0, .23)
        self.keys[x, y] = colour


def chassis(p):
    for y in range(48):
        inset = 0 if y < 20 else 2 + max(y - 43, 0)
        for x in range(inset, p.w - inset):
            d = min(x, p.w - 1 - x)
            sign = -1 if x < p.w // 2 else 1
            if y < 20:
                c = CASE if d + y < 8 or d < 3 else BASE if d+y <= 10 else WELL
                p.dot(x, y, c, sign * .46 if d == 0 else 0, .35 if y < 16 else 0)
            else:
                p.dot(x, y, BASE if d < inset + 2 else WELL,
                      sign * (.74 if d == inset else .24 if d == inset + 1 else 0),
                      .65 if y == 47 or (y > 43 and d == inset) else 0)
    p.rect(6, 13, p.w-7, 18, BASE, .42, 2)
    p.rect(8, 16, p.w-9, 16, CASE, .18)
    for x in (4, p.w-7):
        p.rect(x, 24, x+2, 37, BASE, .46, 1)
        for y in (25, 35):
            p.rect(x, y, x+2, y+1, CASE, .4)


def roll(p, box, colors, cut, rx, ry):
    """A stuffed cushion with a rounded shoulder and a shallow crown."""
    l, t, r, b = box
    for y in range(t, b+1):
        for x in range(l, r+1):
            i, j = min(x-l, r-x), min(y-t, b-y)
            if i+j < cut:
                continue
            u, v = max(0, 1-(i+.45)/rx), max(0, 1-(j+.45)/ry)
            nx = copysign(.94*u + .06, x-(l+r)/2)
            ny = copysign(.93*v + .05, y-(t+b)/2)
            d = min(i, j, i+j-cut)
            p.dot(x, y, colors[min(d, len(colors)-1)], nx, ny)


def seat(p, c):
    p.rect(c-14, 18, c+13, 46, "101112", .56, 4)
    for y in (19, 29):
        roll(p, (c-11, y, c+10, y+9),
             ("121212", "161616", "191919", "1b1b1b"), 2, 5, 4.8)
    for side in (-1, 1):
        outside = (side < 0 and c == 24) or (side > 0 and c == p.w-24)
        if outside:
            x = c-17 if side < 0 else c+10
            roll(p, (x, 19, x+6, 42),
                 ("101112", "151515", "191919", "1c1c1c"), 3, 3.5, 5)
        else:
            # Low stitched welting only on the inboard edge of the seat pan.
            x = c+11 if side > 0 else c-13
            p.rect(x, 22, x+1, 37, "151515", .17, 1)
    roll(p, (c-15, 39, c+14, 47),
         ("1e1e1e", "262626", "2c2c2c", "2f2f2f"), 3, 5, 4.5)
    for side in (-1, 1):
        x = c-11 if side < 0 else c+10
        for y in range(40, 46):
            p.dot(x, y, "232323", -.24*side, (y-43)*.19)


def panel(p, start, end, direction, rake):
    """One bent hood. The local y coordinate follows the sweep of the glass."""
    pixels = {}
    for i in range(end-start+1):
        x = start+i if direction == 1 else end-i
        d = min(i, end-start-i)
        offset = max(0, rake-i)
        angle = .71 * direction if offset else 0
        for j, col in enumerate((RIM, LIP, GLASS, GLASS, TINT, RIM, RAIL, BASE)):
            y = offset+j
            if d == 0 and j in (0, 7):
                continue
            tilt = (-.77, -.18, .49, .49, .49, .76, .18, .56)[j]
            nx, ny = tilt*angle, tilt*(.71 if offset else 1)
            if d <= 1:
                nx = direction * (-1 if i < 2 else 1) * (.65 if d == 0 else .21)
                col = (RAIL if d == 0 else RIM) if j < 7 else BASE
                if d == 1 and j in (1, 5):
                    col = LIP
            elif 2 <= j <= 4:
                pixels[x, y] = j
            elif j == 1 and (i == rake or d == 2):
                col = NICKEL
            p.dot(x, y, col, nx, ny)
    p.panes.append(pixels)


def keyboard(p, x, y):
    p.rect(x-1, y-1, x+12, y+6, SLOT, .36, 1)
    p.rect(x, y, x+11, y+5, BED)
    for j, pattern in enumerate(("212021202011", "121212102120", "210333332011")):
        for i, k in enumerate(pattern):
            if k != '0':
                p.dot(x+i, y+j*2, (BED, CAP, PALE, BAR)[int(k)], 0, .32)
    p.rect(x+3, y+5, x+7, y+5, CAP, .17)


def wing(p, right):
    origin, step = (p.w-1, -1) if right else (0, 1)
    end = 22 if p.w == 48 else 24
    panel(p, origin-end if right else 0, origin if right else end, step, 10)
    x = p.w-22 if right else 10
    keyboard(p, x, 10)
    for i, k in zip((11, 14, 16, 20), "rawg" if right else "gwra"):
        p.key(origin+step*i, 8, k)
    for i, k in zip((3, 5, 7), "agr" if right else "raw"):
        x, y = origin+step*i, 19-i
        p.rect(x-1, y-1, x+1, y+1, RAIL, .3, 1)
        p.key(x, y, k)
    for i in range(3):
        p.dot(origin+step*(6+i), 17, RIM, 0, .52)


def common_bank(p):
    panel(p, 26, 53, 1, 0)
    p.rect(32, 8, 47, 19, RAIL, .53, 2)
    p.rect(33, 9, 46, 18, BASE, .37, 1)
    p.rect(35, 10, 44, 16, WELL, -.28, 2)
    # Low trackball, with a flanking pair of thumb rockers and two key strips.
    p.disc(39.5, 13, 3.1, RIM)
    p.disc(39.5, 13, 2.25, BAR)
    for x in (34, 44):
        p.rect(x, 11, x+1, 15, RIM, .42)
        p.rect(x, 12, x+1, 13, PALE, .4)
    for x in (24, 51):
        p.rect(x, 9, x+4, 15, RAIL, .4, 1)
        for j in range(3):
            p.rect(x+1, 10+2*j, x+3, 10+2*j, CAP, .24)
    for x, k in zip((30, 34, 37, 42, 45, 49), "wgrawg"):
        p.key(x, 9 if x in (30, 49) else 17, k)


def glow(p):
    # Diffuse pools follow the bent screens. Sum intensity per unit of desk width.
    y, x = np.indices((48, p.w))
    light = np.zeros_like(x, dtype=float)
    # Stronger scatter from the port display, like the stock lamp. Shield the
    # deck behind the angled glass and leave the centre joints in shadow.
    stops = np.zeros(p.w)
    for pane, intensity in zip(p.panes, (1.55, .76, 1.07)):
        for (i, j), row in pane.items():
            if row == 2:
                stops[i] = j
                light += intensity*np.exp(-.5*(((x-i)/5)**2+((y-j-2)/6.4)**2))
    # Continue the hood around each outside corner. The shadow of a joint
    # softens as light from adjacent panes overlaps across the keys.
    stops[:2], stops[-2:] = (12, 11), (11, 12)
    light *= (p.paint[:, :, 3] > 0) & (y >= np.maximum(stops, 2))
    light *= 1 - .55*(stops == 0)*np.exp(-.5*((y-3)/4)**2)
    # Reserve the emitters at full strength, with a softer band below the rim.
    core = np.zeros_like(light)
    for pane in p.panes:
        for (i, j), row in pane.items():
            core[j, i] = (255, 69, 26)[row-2]
    for i, j in p.keys:
        core[j, i] = 255
    light *= 1 - core/255
    light *= (49357*p.w/48 - core.sum())/light.sum()
    out = np.zeros_like(p.paint)
    out[:, :, 3] = np.rint(core+light).astype(np.uint8)
    out[out[:, :, 3] > 0, :3] = rgba(BLUE)[:3]
    for (i, j), colour in p.keys.items():
        out[j, i] = rgba(LEDS[colour])
    return out


# The cracked housings, splits, wires and chips get their own relief.
CHIP = {
    ".": (WELL, -.52, .29), "_": (BASE, .4, -.7),
    "s": (RAIL, -.59, -.31), "S": (RIM, .47, .59),
    "+": (LIP, .16, -.48), "*": ("8a9193", .74, .28),
    "r": ("501b22", -.5, .4), "R": ("802a30", .48, -.44),
    "g": ("414821", .23, .47), "G": ("5e642c", -.4, .12),
    "b": ("453721", -.24, .6), "o": ("806436", .45, -.24),
    "a": ("b48c4d", -.32, -.55), "f": ("c1a168", .3, .36),
    "t": ("272321", .16, -.62), "v": ("191615", -.64, .12),
}


def stamp(p, x, y, *pattern):
    for j, row in enumerate(pattern, y):
        for i, mark in enumerate(row, x):
            if mark != " ":
                p.dot(i, j, *CHIP[mark])


def damage(p):
    w = p.w
    # An imploded port screen. The end of the harness hangs below the tray.
    stamp(p, 2, 0,
          "          sS    ",
          "          .+   s",
          "      + ..s. .+ ",
          "     S.._...S.._",
          "    +.SS.sS.  .+",
          "   s+.sSs.S+   .",
          "  ..s..s+S.     ",
          "  rRrs_.S  .    ",
          " Rg..r+s.    .  ",
          " rg.  R..s.. .  ",
          "  g   R. S..+   ",
          "   Gg r s..    .",
          "     G.r .   .  ",
          "       rR  .    ",
          "        Rr   .  ",
          "         R.     ",
          "        rR      ",
          "       ro       ",
          "       a        ")
    stamp(p, w-17, 0,
          "    s          ",
          "     .  _      ",
          "  ++ ..+       ",
          "    ..S...s    ",
          "   S. ..  . S  ",
          "  _  o..s  .   ",
          "   . b.o+   .  ",
          "    oo  b.    .",
          "   oa   o      ",
          "  ab    o      ",
          "bbo S  o       ",
          "     oo    s   ",
          "   .  *        ")
    stamp(p, w-21, 10, "    .  .", "   .. .S", ".   .   ", "  .  S .", ".  .__  ")
    stamp(p, 29, 21, "   .v  ", "  vt..b", " vboob.", "  .aob.", " .botv ", "  .b.  ", "   .   ")
    stamp(p, 13, 30,
          "  .         .b  ",
          "   v.     vba.  ",
          "    .v..bbo.v   ",
          "tbv..booa.v     ",
          " .oafobtv.      ",
          "  bfb.   t      ",
          " .bv.           ")
    stamp(p, 18, 40, " .t   t    ", "  bbv.b...v", "  voafaoob ", " vt bobv  t", "      .    ")
    if w == 80:
        # Broken collar on the shared controller, pulled out towards the right.
        stamp(p, 37, 2, "    +.  ", " s... . ", "    . S.", "   ..   ",
              "  _. +  ", " .      ")
        stamp(p, 40, 11, "  .s_   ", " ...S.. ", "  +.rg.S",
              " *s.r g.", "  ssR. g", "   Rr  g", "   r  G ", "   r g  ",
              "   R G  ", "   R  gG", "    Rr  ", "      ro")
        stamp(p, 56, 24, "    .vt  ", "   v.bo.b", " t.boofb.", " .b.bv   ", " vb.     ", " .       ")
        stamp(p, 49, 36, " .b    ", "  .ob.v", "   bfo.", "   .obv", " t.bob.", "  .tv .", " .t    ")
        stamp(p, 64, 32, " +", "sS", "  ", "  .", "  S")
        stamp(p, 39, 28, "S+", " S", "   ", "  *")
    # Dropped key caps and loose flecks of glass.
    for x, y, shape in ((5, 20, "S+"), (16, 19, "+"), (20, 24, "sS"),
                        (9, 29, "*"), (22, 37, "S+"), (29, 32, "S"),
                        (w-7, 23, "S"), (w-14, 18, "+*"), (w-11, 35, "s+"),
                        (w-17, 43, "+"), (w-5, 39, "S"), (w-22, 16, "S")):
        stamp(p, x, y, shape)


def packed(p):
    board = Tile(p.w, 48)
    board.rect(0, 0, p.w-1, 47, TAN, .43)
    # Compress the two soft pads by three rows to clear the upper batten.
    rows = [y for y in range(45) if y not in (22, 25, 33)]
    for y, source in enumerate(rows, 3):
        for x in range(3, p.w-3):
            if p.paint[source, x, 3]:
                board.paint[y, x] = p.paint[source, x]
                board.n[y, x] = p.n[source, x]
    for sx in (-1, 1):
        for sy in (-1, 1):
            for i in range(4):
                for j in (2-i, 3-i):
                    if j < 0:
                        continue
                    x = i if sx < 0 else p.w-1-i
                    y = j if sy < 0 else 47-j
                    side = 1 if i+j == 2 else -1
                    board.dot(x, y, "282423" if side == 1 else "3b342d",
                              .28*side*sx, .28*side*sy)
    return board


def export(p, stem):
    Image.fromarray(p.paint).save(OUT / (stem+".png"))
    Image.fromarray(p.n[:, :, :3]).save(OUT / (stem+"n.png"))


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for w, name in NAMES.items():
        p = Console(w)
        Image.fromarray(glow(p)).save(OUT / (name.replace("Itm", "ItmLit")+".png"))
        for state in ("", "Dmg"):
            if state:
                damage(p)
            export(p, name+state)
            export(packed(p), name+state+"Loose")


if __name__ == "__main__":
    main()
