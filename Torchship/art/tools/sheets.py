"""Comparison-only output. This is the only script that opens stock pictures."""

import json
from functools import lru_cache

from hoses import INDEX, TRACER
from PIL import Image, ImageDraw, ImageFont
from pixel import OUT, ROOT

STOCK = ROOT.parent / "round3/art-audit/stock"
SHEETS = ROOT / "sheets"
DECK = "#50545a"
BAR = "#292e34"
PAPER = "#f4f2e9"
MUTED = "#c8ced3"
GOLD = "#f2bd68"
shown = []


@lru_cache(None)
def font(size, bold=False):
    return ImageFont.truetype("DejaVuSans" + ("-Bold" if bold else "") + ".ttf", size)


def art(name):
    return Image.open(OUT / f"ItmTs{name}.png").convert("RGBA")


def stock(name):
    return Image.open(STOCK / f"Itm{name}.png").convert("RGBA")


class Sheet:
    def __init__(self, title, width=1440):
        self.width = width
        self.rows = []
        im = Image.new("RGB", (width, 96), "#1e2228")
        d = ImageDraw.Draw(im)
        d.text((32, 17), "TORCHSHIP    /    STAGE A", GOLD, font(14, True))
        d.text((30, 40), title, PAPER, font(34, True))
        d.text(
            (width - 32, 57),
            "6×     /     16 pixels per tile     /     North up",
            MUTED,
            font(18),
            anchor="rm",
        )
        self.rows.append(im)

    def section(self, title, note=""):
        im = Image.new("RGB", (self.width, 54), BAR)
        d = ImageDraw.Draw(im)
        d.text((32, 27), title, PAPER, font(21, True), anchor="lm")
        d.text((self.width - 32, 27), note, GOLD, font(16), anchor="rm")
        self.rows.append(im)

    def row(self, items):
        cells = []
        for src, label in items:
            if isinstance(src, str):
                shown.append(src)
                src = art(src)
            cells.append((src, label))
        w = self.width
        step = w / len(cells)
        h = max(pic.height for pic, label in cells) * 6 + 78
        im = Image.new("RGB", (w, h), DECK)
        d = ImageDraw.Draw(im)
        for i, (pic, label) in enumerate(cells):
            mid = round((i + 0.5) * step)
            if i:
                x = round(i * step)
                d.line((x, 12, x, h - 12), "#65696e")
            scaled = pic.resize(
                (pic.width * 6, pic.height * 6), Image.Resampling.NEAREST
            )
            assert scaled.width < step
            im.paste(
                scaled, (mid - scaled.width // 2, (h - 34 - scaled.height) // 2), scaled
            )
            size = 17
            while d.textlength(label, font(size)) > step - 14:
                size -= 1
            assert size >= 13, label
            d.text((mid, h - 24), label, PAPER, font(size), anchor="mm")
        d.line((0, h - 1, w, h - 1), "#42464a")
        self.rows.append(im)

    def save(self, name):
        im = Image.new("RGB", (self.width, sum(r.height for r in self.rows)))
        y = 0
        for row in self.rows:
            im.paste(row, (0, y))
            y += row.height
        im.save(SHEETS / f"{name}.png")
        print(name, im.size)


def states(name, label=""):
    return [
        (name + suffix, (label + " · " if label else "") + title)
        for suffix, title in [
            ("", "Installed"),
            ("Loose", "Loose"),
            ("Dmg", "Damaged"),
            ("DmgLoose", "Damaged loose"),
        ]
    ]


def maps(name, label=""):
    prefix = label + " · " if label else ""
    return [
        (name + "n", prefix + "Installed normal"),
        (name + "Loosen", prefix + "Loose normal"),
    ]


def tanks():
    s = Sheet("Gas storage", 1856)
    s.section("Stock comparison", "Canisters at the same scale")
    s.row(
        [
            (stock("Canister02"), "Oxygen"),
            (stock("Canister03"), "Nitrogen"),
            (stock("Canister04"), "Carbon dioxide"),
        ]
    )
    gases = [
        ("O2", "Oxygen"),
        ("N2", "Nitrogen"),
        ("CO2", "Carbon dioxide"),
        ("Gas", "Mixed gas"),
    ]
    for size, title in [
        ("1x2", "Short canister"),
        ("1x3", "Long tank"),
        ("2x2", "Standing tank"),
        ("3x5", "Broad tank"),
    ]:
        base = "Tank" + size
        s.section(
            title + "   /   " + size.replace("x", " × "),
            "One vessel assembly per footprint",
        )
        rows = [states(base + gas, label) for gas, label in gases]
        if size != "3x5":
            s.row(rows[0] + rows[1])
            s.row(rows[2] + rows[3])
        else:
            for row in rows:
                s.row(row)
    s.section("Shared surface maps", "Both damage states use the same map")
    for pair in [("1x2", "1x3"), ("2x2", "3x5")]:
        s.row(
            [
                cell
                for size in pair
                for cell in maps("Tank" + size, size.replace("x", " × "))
            ]
        )
    s.section("Station filling", "Tag on the top-right tile")
    tagged = art("Tank2x2N2")
    tagged.alpha_composite(art("FillTag"), (16, 0))
    s.row(
        [("FillTag", "Station fill tag"), (tagged, "Nitrogen tank marked for filling")]
    )
    s.save("tanks")


def fittings():
    s = Sheet("Gas fittings")
    s.section("Stock comparison", "Intake regulators and suit bottle")
    s.row(
        [
            (stock("RCSDistro01"), "Hydra regulator"),
            (stock("RCSDistro02"), "Kang regulator"),
            (stock("CanisterO2Small"), "Oxygen suit bottle"),
        ]
    )
    for name, label, note in [
        ("CouplerCross", "Mixing cross", "Three taps  /  south outlet"),
        (
            "PriorityCross",
            "Priority cross",
            "West first  /  north second  /  east third",
        ),
        ("CouplerBar", "Straight mixing coupler", "Three taps along the wall"),
        ("PriorityBar", "Straight priority coupler", "West to east"),
        ("Splitter", "Bottle splitter", "East and south outlets"),
        ("Refiller", "Suit-bottle refiller", "Clamp opens to the south"),
    ]:
        s.section(label, note)
        if name.endswith("Bar"):
            s.row(states(name))
            s.row(maps(name))
        else:
            s.row(states(name) + maps(name))
    s.section("Bottle attachments", "Stock oxygen canister underneath for comparison")
    samples = [("RefillerRefused", "Refiller · source refused")]
    for name, label in [
        ("Splitter", "Splitter"),
        ("Refiller", "Refiller"),
        ("RefillerRefused", "Refiller · source refused"),
    ]:
        pic = stock("Canister02")
        pic.alpha_composite(art(name))
        samples.append((pic, label + " on stock bottle"))
    s.row(samples)
    s.section("Switching connector", "One source at a time")
    s.row(
        [
            ("SwitchConnA", "West open"),
            ("SwitchConnShut", "Shut"),
            ("SwitchConnB", "East open"),
        ]
    )
    s.row(states("SwitchConn")[1:] + maps("SwitchConn"))
    s.section(
        "Pressure valve and tap handles", "Loose valve  /  independent tap overlays"
    )
    s.row(
        [
            ("PressureValve", "Pressure valve"),
            ("PressureValveDmg", "Damaged valve"),
            ("PressureValven", "Valve normal"),
            ("TapOpen", "Open tap"),
            ("TapShut", "Closed tap"),
        ]
    )
    s.save("fittings")


def pumps():
    s = Sheet("Wall pumps and floor vent")
    s.section("Stock comparison", "Air handling")
    s.row(
        [
            (stock("AirPump01Off"), "Turbo air pump"),
            (stock("AirPump02Off"), "Air pump"),
            (stock("Vent03Open"), "Power vent"),
        ]
    )
    for hand, label in [("R", "right"), ("L", "left")]:
        name = "LPump" + hand
        s.section(
            "L-pump   /   second intake on the " + label,
            "Delivery above  /  wall through the motor  /  suction below",
        )
        s.row(states(name) + maps(name))
    s.section("Vent to space", "Flap against the north wall")
    s.row(states("VentTarget") + maps("VentTarget"))
    s.save("pumps")


def crossing():
    # Layout demo. Each path chooses its own neighbours and tracer.
    demo = Image.new("RGBA", (9 * 16, 5 * 16))
    atlas = art("HoseSheet")
    end = art("HoseEnd")
    for path, ink in [
        ([(x, 2) for x in range(9)], TRACER),
        ([(2, 0), (2, 1), (2, 2), (2, 3), (3, 3), (4, 3), (5, 3)], "74c9da"),
        ([(5, 1), (6, 1), (6, 2), (6, 3), (6, 4)], "ef8467"),
    ]:
        for k, (x, y) in enumerate(path):
            bits = {(0, -1): 8, (-1, 0): 4, (1, 0): 2, (0, 1): 1}
            code = sum(
                bits[(a - x, b - y)]
                for a, b in path[max(0, k - 1) : k] + path[k + 1 : k + 2]
            )
            if code in (1, 2, 4, 8):
                # Reflect the fitting when necessary to keep the stripe continuous.
                tile = {
                    1: end.copy(),
                    2: end.transpose(Image.Transpose.TRANSPOSE),
                    4: end.rotate(270),
                    8: end.transpose(Image.Transpose.FLIP_TOP_BOTTOM),
                }[code]
            else:
                f = INDEX[code]
                a, b = (f % 4) * 16, 48 - 16 * (f // 4)
                tile = atlas.crop((a, b, a + 16, b + 16))
            for i in range(16):
                for j in range(16):
                    if tile.getpixel((i, j))[:3] == tuple(bytes.fromhex(TRACER)):
                        tile.putpixel((i, j), (*bytes.fromhex(ink), 255))
            demo.alpha_composite(tile, (16 * x, 16 * y))
    return demo


def hoses():
    s = Sheet("Hoses")
    s.section("Stock comparison", "Power conduit frames  /  the closest stock linework")
    ref = stock("Conduit02Sheet")
    s.row(
        [
            (ref.crop((x, y, x + 16, y + 16)), label)
            for x, y, label in [(0, 48, "Straight run"), (0, 0, "Bend"), (48, 0, "End")]
        ]
    )
    s.section("Hose ends and storage", "Tap and collar on the bottle tile")
    s.row(states("HoseEnd") + maps("HoseEnd"))
    s.row([("HoseLoose", "Coiled hose"), ("HoseLoosen", "Coil normal")])
    s.section("Path atlas", "4 × 4 frames  /  first frame at bottom left")
    s.row(
        [
            ("HoseSheet", "Laid hose"),
            ("HoseSheetDmg", "Split hose"),
            ("HoseSheetn", "Hose normal"),
        ]
    )
    s.section("Separate runs", "Illustrative colours  /  later runs lie on top")
    s.row(
        [
            (
                crossing(),
                "Long in yellow, medium in blue, short in red. Neither crossing joins the hoses.",
            )
        ]
    )
    s.save("hoses")


if __name__ == "__main__":
    SHEETS.mkdir(exist_ok=True)
    tanks()
    fittings()
    pumps()
    hoses()
    entries = json.loads((ROOT / "ART-MANIFEST.json").read_text())["entries"]
    assert sorted(shown) == sorted(t["file"][5:] for t in entries)
