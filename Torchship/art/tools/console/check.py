"""Check the exported PNGs directly, without running the painter. Set GAME to the game's folder: they are compared with its own."""
import os
from pathlib import Path

import numpy as np
from PIL import Image
from numpy.lib.stride_tricks import sliding_window_view

OUT = Path(__file__).resolve().parents[2] / "out" / "console"
REF = Path(os.environ["GAME"]) / "Ostranauts_Data/StreamingAssets/images"
NAMES = {"ItmTsStationNav2": 48, "ItmTsStationNavTandem": 80}
FORMS = ("", "Loose", "Dmg", "DmgLoose")
STOCK = "ItmStationNav01"
FLAT = (127, 127, 255)


def require(test, message):
    if not test:
        raise ValueError(message)


def files(name):
    return [name + form + suffix + ".png" for form in FORMS for suffix in ("", "n")] + [
        name.replace("Itm", "ItmLit") + ".png"
    ]


def read(path, width):
    with Image.open(path) as im:
        require(im.format == "PNG" and im.size == (width, 48), f"{path.name} format or dimensions")
        return np.array(im.convert("RGBA"))


def blocks(data):
    """Every non-uniform 6×6 window, including windows across an alpha edge."""
    data = data.copy()
    data[data[:, :, 3] == 0] = 0  # Disregard invisible RGB.
    windows = sliding_window_view(data, (6, 6), axis=(0, 1))
    varied = np.any(windows != windows[:, :, :, :1, :1], axis=(2, 3, 4))
    for y, x in zip(*np.nonzero(varied)):
        yield windows[y, x].tobytes(), (int(x), int(y))


def normals(file, data, mask):
    n = data[:, :, :3].astype(float)
    require(np.all(data[:, :, 3] == 255), f"{file} has transparent normals")
    require(np.all(n[~mask] == FLAT), f"{file} exterior is not flat")
    lengths = np.linalg.norm((n - 127) / (127, 127, 128), axis=2)
    require(np.all((n[:, :, 2] >= 127) & (abs(lengths-1) < .008)), f"{file} invalid vector")
    # The left and right shoulders of the backrest turn out. Its near edge
    # turns down even where the packed version covers the last three rows.
    for c in ([24, 56] if data.shape[1] == 80 else [24]):
        require(n[42, c-15, 0] < 80 and n[42, c+14, 0] > 174, f"{file} red direction")
        require(np.median(n[39, c-7:c+7, 1]) < 80 and
                np.median(n[44, c-7:c+7, 1]) > 144, f"{file} green direction")


def lighting(name, paint, glow, reference_sum):
    w = paint.shape[1]
    alpha = glow[:, :, 3]
    require(not np.any((alpha > 0) & (paint[:, :, 3] == 0)), f"{name} stray glow")
    require(len(np.unique(alpha)) >= 64 and not alpha[32:].any(), f"{name} falloff")
    require(abs(alpha.sum()*48/w/reference_sum-1) < .05, f"{name} light strength")
    # Read the glass from the unlit materials, then find each column's first row.
    rgb = paint[:, :, :3]
    glass = np.all(rgb == (16, 27, 35), axis=2) | np.all(rgb == (24, 40, 50), axis=2)
    columns = glass.any(axis=0)
    runs = np.flatnonzero(np.diff(np.r_[False, columns, False])).tolist()
    expected = [2, 21, 27, 46] if w == 48 else [2, 23, 28, 52, 57, 78]
    require(runs == expected and np.all(glass.sum(axis=0)[columns] == 3), f"{name} frame spans")
    rim = glass & (glass.cumsum(axis=0) == 1)
    blue = np.all(glow[:, :, :3] == (175, 207, 242), axis=2)
    require(np.array_equal(blue & (alpha == 255), rim), f"{name} misaligned screen edges")
    require(np.all(blue[glass] & (alpha[glass] > 0)), f"{name} unlit glass")
    # Every other emitter must sit on a single switch cap on the fitted desk.
    keys = {(i, 8) for i in (11, 14, 16, 20)} | {(3, 16), (5, 14), (7, 12)}
    keys |= {(w-1-x, y) for x, y in keys}
    if w == 80:
        keys |= {(30, 9), (49, 9), (34, 17), (37, 17), (42, 17), (45, 17)}
    lit = (~blue) & (alpha > 0)
    require(set(zip(*np.nonzero(lit)[::-1])) == keys, f"{name} key registration")
    require(np.all(rgb[lit] == (75, 86, 91)), f"{name} missing switch caps")
    colours = {bytes(v).hex() for v in glow[lit]}
    require(colours == {"ea3545ff", "f4c839ff", "28d672ff", "f2f1dfff"}, f"{name} lamp colours")


def main():
    expected = {file for name in NAMES for file in files(name)}
    diff = expected ^ {f.name for f in OUT.iterdir()}
    require(not diff, f"Missing or extra files: {sorted(diff)}")
    index = {}
    for file in files(STOCK):
        stock = read(REF / file, 48)
        for key, xy in blocks(stock):
            index[key] = file, xy
    ref_sum = read(REF / "ItmLitStationNav01.png", 48)[:, :, 3].sum()
    count = 0
    for name, w in NAMES.items():
        images = {}
        for file in files(name):
            a = images[file] = read(OUT / file, w)
            if not file.startswith("ItmLit"):
                require(np.isin(a[:, :, 3], [0, 255]).all(), f"{file} soft alpha")
            for key, xy in blocks(a):
                count += 1
                if key in index:
                    raise ValueError(f"{file} at {xy} matches {index[key]}")
        for form in FORMS:
            file = name + form
            mask = images[file+".png"][:, :, 3] > 0
            require(mask.any(), f"{file} empty")
            if "Loose" in form:
                require(mask.all(), f"{file} incomplete board")
            if "Dmg" in form:
                base = file.replace("Dmg", "")
                original = images[base+".png"]
                require(np.all(original[mask, 3] > 0), f"{file} exceeds intact outline")
                for suffix in (".png", "n.png"):
                    require(not np.array_equal(images[file+suffix], images[base+suffix]),
                            f"{file+suffix} unchanged after damage")
            normals(file+"n.png", images[file+"n.png"], mask)
        glow = images[name.replace("Itm", "ItmLit")+".png"]
        lighting(name, images[name+".png"], glow, ref_sum)
        print(f"{name} ({w} x 48) passed, light per width {glow[:, :, 3].sum()*48/w/ref_sum:.2%} of stock")
    print(f"{len(expected)} files passed. Checked {count:,} non-uniform blocks against all nine references.")


if __name__ == "__main__":
    main()
