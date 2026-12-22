"""Validate saved PNGs independently of the drawing code."""

import json
import re
import sys
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
FLAT = (127, 127, 255)


def outside(mask):
    """Flood from beyond the canvas. Enclosed holes don't count towards the rim."""
    solid = np.pad(mask, 1)
    rim = np.zeros_like(solid)
    queue = deque([(0, 0)])
    visited = set(queue)
    while queue:
        x, y = queue.popleft()
        for i, j in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
            if (
                0 <= j < solid.shape[0]
                and 0 <= i < solid.shape[1]
                and (i, j) not in visited
            ):
                visited.add((i, j))
                if solid[j, i]:
                    rim[j, i] = True
                else:
                    queue.append((i, j))
    return rim[1:-1, 1:-1]


def companion(name):
    base = name.replace("Dmg", "")
    if base == "SwitchConn":
        base += "Shut"
    shared = re.sub(r"^(Tank\dx\d)(CO2|O2|N2|Gas)", r"\1", base)
    shared = re.sub("SwitchConn(A|B|Shut)$", "SwitchConn", shared)
    return base, shared.replace("RefillerRefused", "Refiller") + "n"


def atlas(data):
    # Frames in storage order from bottom left, path directions as a bit mask.
    codes = [6, 0, 9, 1, 10, 14, 12, 4, 11, 15, 13, 2, 3, 7, 5, 8]
    for name in ("HoseSheet", "HoseSheetDmg", "HoseSheetn"):
        seams = {}
        for f, code in enumerate(codes):
            x, y = f % 4 * 16, 48 - (f // 4) * 16
            tile = data[name][y : y + 16, x : x + 16]
            test(tile[:, :, 3].any(), name, f"empty frame {f}")
            if name == "HoseSheetDmg":
                orig = data["HoseSheet"][y : y + 16, x : x + 16]
                test(np.any(tile != orig), name, f"unchanged frame {f}")
            for bit, line in [
                (8, tile[0]),
                (4, tile[:, 0]),
                (2, tile[:, -1]),
                (1, tile[-1]),
            ]:
                expected = [6, 7, 8, 9] if code & bit else []
                test(
                    np.flatnonzero(line[:, 3]).tolist() == expected,
                    name,
                    f"wrong edge in frame {f}",
                )
                if expected:
                    key = bit in (8, 1)
                    test(
                        np.array_equal(seams.setdefault(key, line), line),
                        name,
                        f"seam in frame {f}",
                    )


errors = []


def test(ok, name, msg):
    if not ok:
        errors.append(f"{name} — {msg}")


def check():
    entries = json.loads((ROOT / "ART-MANIFEST.json").read_text())["entries"]
    data = {}
    for entry in entries:
        stem = entry["file"]
        name = stem.removeprefix("ItmTs")
        try:
            with Image.open(ROOT / "out" / (stem + ".png")) as im:
                if (
                    im.format != "PNG"
                    or im.mode != "RGBA"
                    or list(im.size) != entry["pixels"]
                ):
                    errors.append(
                        f"{name} — expected RGBA PNG {entry['pixels']}, got {im.format} {im.mode} {im.size}"
                    )
                    continue
                data[name] = np.array(im)
        except OSError as e:
            errors.append(str(e))
    if errors:
        return
    test(len(data) == len(entries), "manifest", "duplicate names")
    stats = []
    used = set()
    for entry in entries:
        name = entry["file"].removeprefix("ItmTs")
        a = data[name]
        mask = a[:, :, 3] > 0
        rgb = a[:, :, :3]
        test(mask.any(), name, "empty")
        test(np.all(a[mask, 3] == 255), name, "partial alpha")
        if name.startswith("LPump"):
            blocked = mask[:32, 16:] if name[5] == "R" else mask[:32, :16]
            test(not blocked.any(), name, "art outside L")
            if name[5] == "L":
                flip = data[name.replace("PumpL", "PumpR")][:, ::-1].copy()
                if entry["kind"] == "normal":
                    flip[:, :, 0] = 254 - flip[:, :, 0]
                test(np.array_equal(flip, a), name, "wrong mirror or slope")
        if entry["kind"] == "normal":
            test(np.all(rgb[~mask] == FLAT), name, "nonflat background")
            test(np.any(rgb[mask] != FLAT), name, "no surface relief")
            test(np.all(rgb[:, :, 2] >= 127), name, "backwards normal")
            continue
        if not mask.any():
            continue
        count = len(np.unique(rgb[mask], axis=0))
        edge = rgb[outside(mask)] @ [0.2126, 0.7152, 0.0722]
        black = np.mean(edge <= 32)
        small = a.shape[:2] == (16, 16)
        low = 2 if entry["form"] == "overlay" else 6
        test(low <= count <= (12 if small else 60), name, f"{count} colours")
        test(black <= 0.15, name, f"{black:.1%} near-black rim")
        stats.append((name, count, black, small and low == 6))
        if name in ("Splitter", "Refiller", "RefillerRefused", "HoseEnd"):
            test(mask.mean() < 0.5, name, "covers most of bottle")
        if entry["form"] == "overlay":
            continue
        base, key = companion(name)
        n = data[key]
        used.add(key)
        original = data[base]
        intact = original[:, :, 3] > 0
        test(
            np.array_equal(n[:, :, 3], original[:, :, 3]),
            name,
            "normal outline mismatch",
        )
        test(np.all(n[~mask, :3] == FLAT), name, "nonflat normal in clear area")
        if "Dmg" in name:
            test(
                np.array_equal(a[mask], original[mask]), name, "damage repainted pixels"
            )
            test(mask.sum() < intact.sum(), name, "no missing material")
            if name != "HoseSheetDmg":
                test(mask[outside(intact)].all(), name, "damage changes outline")
        if name.startswith("Tank"):
            other = re.sub(r"^(Tank\dx\d)(CO2|N2|Gas)", r"\1O2", name)
            test(
                np.array_equal(data[other][:, :, 3], a[:, :, 3]),
                name,
                "repaint changed mask",
            )
    test(len(used) == sum(e["kind"] == "normal" for e in entries), "maps", "unused map")
    atlas(data)
    if "--verbose" in sys.argv:
        for name, count, black, _ in stats:
            print(f"{name:30} {count:2} colours  {black:5.1%} near-black rim")
    if stats:
        singles = [n for _, n, _, small in stats if small]
        print(
            f"{len(data)} files, {len(stats)} colour, {len(used)} normals. "
            f"Single tiles excluding overlays {min(singles)}–{max(singles)} colours. "
            f"Maximum near-black rim {max(row[2] for row in stats):.1%}."
        )


if __name__ == "__main__":
    check()
    if errors:
        sys.exit("\n".join(errors))
    print("PASS")
