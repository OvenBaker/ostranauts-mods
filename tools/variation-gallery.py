#!/usr/bin/env python3
"""Torchship's variation gallery: floor plans of every ship variation beside its stock ship, in the game's own art.

For each variation in the recipe (Torchship/res/ship-variations.json) it builds the ship as tools/ship-variations.py
does (the same build and checks), then draws it with tools/studio-render.py, flat and gridded, from the game's own
pictures and the mod's (Torchship/res):
  the whole ship, stock and refitted, on the same tiles at the same scale, so the two can be flipped or set side by side;
  a close-up of each changed area, stock and refitted, on the same tiles, at a larger scale, with tile numbers round it;
  marks: each part put in outlined in green and numbered, each part taken out outlined in red and lettered (dashed on
  the refitted pictures, where it is gone), and on the whole-ship pictures a blue box round each close-up.
Unmarked copies of every picture go under plain/. With --page it also writes the workshop's gallery page (Markdown):
the pictures side by side, each part in plain words with what it does and where it is, what was taken out, and the
figures (mass, room value, gas carried, loot list shares).

Usage: GAME=<Ostranauts folder> tools/variation-gallery.py OUT_DIR [--page PAGE.md] [NAME ...]
  OUT_DIR   where the pictures go. If this tool made it (it leaves a .variation-gallery file there), its old pictures are
            cleared first, so renamed variations leave nothing behind.
  --page    the Markdown page to write; its picture links are relative to it.
  --parts   the parts as the mod makes them (default: what tools/torchship-tests.sh wrote; run that first).
The pictures hold the game's own sprites: keep them out of this repo. Nothing is written to the game folder.
"""
import argparse, glob, importlib.util, os, re, sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("ship_variations", os.path.join(HERE, "ship-variations.py"))
sv = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(sv)
sr = sv.sr
from PIL import Image, ImageDraw, ImageFont

WHOLE, CLOSE = 3, 6                     # picture scales (a tile is 16 game pixels)
MARGIN, JOIN, LEAST = 3, 6, 9           # close-ups: tiles round the changes; changes this near share one; least size
ADDED, TAKEN, AREA, SET = (60, 235, 110), (245, 70, 60), (80, 185, 255), (250, 180, 40)
MARKER = ".variation-gallery"
GASES = {"O2": "oxygen", "N2": "nitrogen", "CO2": "carbon dioxide", "H2": "hydrogen", "He2": "helium", "CH4": "methane",
         "NH3": "ammonia", "H2O": "water vapour", "CO": "carbon monoxide"}
ROOMS = {"Airlock": "airlock", "BridgeRoom": "bridge", "Engineering": "engineering room", "Reactor": "reactor room",
         "CargoRoom": "cargo room", "CargoRoomExterior": "outer cargo space", "GasCargoRoom": "gas cargo room",
         "Blank": "unassigned space"}
TANKS = {"1x2": "canister", "1x3": "long tank", "2x2": "standing tank", "3x5": "broad tank"}   # the README's names
FITTINGS = (("IsTsCouplerCross", "cross coupler"), ("IsTsCouplerBar", "straight coupler"),
            ("IsTsPriorityCross", "priority coupler"), ("IsTsPriorityBar", "straight priority coupler"),
            ("IsTsSwitchConn", "switching connector"), ("IsTsSplitter", "splitter"), ("IsTsRefiller", "suit-bottle refiller"),
            ("IsTsVentTarget", "vent target"), ("IsTsPressureValve", "pressure valve"), ("IsTsLPumpL", "left-handed L-pump"),
            ("IsTsLPumpR", "right-handed L-pump"))
STOCK = (("ItmAirPump", "air pump"), ("ItmRCSDistro", "jet intake regulator"), ("ItmRTAO2", "stock oxygen canister"),
         ("ItmRTAN2", "stock nitrogen canister"), ("ItmRTACO2", "stock carbon dioxide canister"))
LISTS = {"RandomShipBrokerOKLG": "K-Leg broker list", "RandomShipBrokerBCER": "Port Mojave broker",
         "RandomShipBrokerBCRS": "third broker list", "RandomScavShip": "scavengers", "RandomScavShipVORB": "Venus scavengers",
         "RandomCivilianShipCCRE": "Ceres civilians", "RandomCivilianShipGalileanConfederacy": "Galilean civilians",
         "RandomDerelictBig": "K-Leg wrecks", "RandomDerelictEJDR_GEO": "Luna wrecks", "RandomDerelictMTRS_Phobos": "Phobos wrecks",
         "RandomDerelictMSUZ": "Panmen wrecks", "RandomDerelictJFTS": "Independence wrecks", "RandomDerelictSVIR": "Cassini wrecks",
         "RandomDerelictHQCH": "Qincheng wrecks"}
TURNS = {0: "", 90: ", turned a quarter anticlockwise", 180: ", turned half round", 270: ", turned a quarter clockwise"}


def die(msg):
    sys.exit("variation-gallery: " + msg)


class Quiet(sv.Result):
    """The build's checks, printing only what fails."""

    def ok(self, msg):
        pass


def slug(text):
    return re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-")


def num(v, sign=False):
    s = "{:,.0f}".format(abs(v))
    return ("+" if v >= 0 else "-") + s if sign else ("-" + s if v < 0 else s)


def pct(new, old):
    return "%+.1f%%" % ((new - old) / old * 100) if old else "new"


def coded(text):
    """Item and list codes in prose are put in backticks, so none is left bare."""
    return re.sub(r"(?<![`\w])((?:Random|Itm|TXT)[A-Za-z0-9_]+)(?![`\w])", r"`\1`", text)


# ---------------------------------------------------------------- what things are, in words

def friendly(world, name):
    d = world.data.t
    for table in ("cooverlays", "condowners"):
        e = d[table].get(name) or {}
        if e.get("strNameFriendly"):
            return e["strNameFriendly"]
    k = world.data.kind(name)
    return (k.co.get("strNameFriendly") if k else None) or name


def part_name(world, name):
    """A part's plain name: the mod's own names for its parts, a few stock ones, else the game's name made plain."""
    s = world.starting(name)
    if "IsTsTank" in s:
        size = next((c[len("IsTsTank"):] for c in s if re.match(r"IsTsTank\d+x\d+$", c)), "")
        gas = next((GASES[c[len("IsVessel"):]] for c in s if c.startswith("IsVessel") and c[len("IsVessel"):] in GASES), "gas")
        return "%s %s" % (gas, TANKS.get(size, "tank"))
    for mark, label in FITTINGS:
        if mark in s:
            return label
    for prefix, label in STOCK:
        if name.startswith(prefix):
            return label
    text = re.sub(r"\s*\([^)]*\)", "", friendly(world, name).split(":")[0]).strip()   # no "(Closed)" and the like
    for code, word in GASES.items():
        text = re.sub(r"\b%s\b" % code, word, text)
    return text.lower()


def size_of(k):
    return "1 tile" if k.w * k.h <= 1 else "%d by %d tiles" % (k.w, k.h)


def room_name(world, ship, r):
    if r < 0:
        return "outside the rooms"
    spec = ship["aRooms"][r].get("roomSpec") or "Blank"
    if spec in ROOMS:
        return ROOMS[spec]
    f = (world.roomspecs.get(spec) or {}).get("strNameFriendly") or spec
    return f[:1].lower() + f[1:]


def solid_tiles(p):
    """The tiles a part's sockets put something on (its footprint less the blank corners of an L)."""
    return {(tx, ty) for tx, ty, loot in p.tiles if loot and loot != "Blank"} or sr.footprint(p)


def picture_tiles(world, q):
    """The tiles a part's picture covers, centred on the part and turned with it (studio-render rounds it to tiles)."""
    im = world.data.png(q.kind.img)
    if im is None or q.kind.sheet:
        return set()
    w, h = max(1, round(im.width / 16)), max(1, round(im.height / 16))
    if q.cw % 2:
        w, h = h, w
    return {(int(round(q.x - w / 2.0 + 0.5 + i)), int(round(q.y + h / 2.0 - 0.5 - j))) for i in range(w) for j in range(h)}


def kg(gas):
    return {g: sv.MOLAR.get(g, 0) * m for g, m in gas.items() if m > 0}


def gas_words(world, name, conds):
    held = kg(world.gas(name, conds))
    return ", ".join("%s kg of %s" % (num(v), GASES.get(g, g)) for g, v in held.items()) if held else ""


def at(p):
    return "%g, %g" % (p.x, p.y)


# ---------------------------------------------------------------- the variation, built and described

class Variation:
    def __init__(self, world, v, doc):
        self.v, self.world = v, world
        self.res = Quiet(v["name"])
        print("%s (from %s)" % (v["name"], v["base"]))
        self.built = sv.build(world, v, self.res)
        if self.built is None:
            die("%s could not be built: %s" % (v["name"], "; ".join(self.res.fails)))
        self.base = self.res.base
        self.before = sv.Grid(world, self.base)          # the stock ship, for what the parts taken out did
        self.grid = self.res.grid                        # the refitted ship
        self.added, self.gone = self.res.added, self.res.gone
        self.sets = [(q, e) for e in v.get("set", []) for q in self.grid.placed
                     if not q.added and q.src["strName"] == e["name"] and abs(q.x - e["x"]) < 0.01 and abs(q.y - e["y"]) < 0.01]
        self.slug = slug(v["name"])
        self.bounds = sr.ship_bounds(self.base)
        self.areas = self._areas()
        self.doc = doc

    def _areas(self):
        """Close-up rectangles: the changed parts' tiles, near ones joined, a margin round each, at least LEAST wide."""
        boxes = []
        for n, p in enumerate(list(self.added) + list(self.gone) + [q for q, _ in self.sets]):
            fp = sr.footprint(p)
            boxes.append([min(t[0] for t in fp), min(t[1] for t in fp), max(t[0] for t in fp), max(t[1] for t in fp), n])
        joined = True
        while joined:
            joined = False
            for i in range(len(boxes)):
                for j in range(i + 1, len(boxes)):
                    a, b = boxes[i], boxes[j]
                    if a[0] - JOIN <= b[2] and b[0] - JOIN <= a[2] and a[1] - JOIN <= b[3] and b[1] - JOIN <= a[3]:
                        boxes[i] = [min(a[0], b[0]), min(a[1], b[1]), max(a[2], b[2]), max(a[3], b[3]), min(a[4], b[4])]
                        del boxes[j]
                        joined = True
                        break
                if joined:
                    break
        X0, Y0, X1, Y1 = self.bounds
        out = []
        for x0, y0, x1, y1, _ in sorted(boxes, key=lambda b: b[4]):
            x0, y0, x1, y1 = x0 - MARGIN, y0 - MARGIN, x1 + MARGIN, y1 + MARGIN
            for lo, hi in ((0, 2), (1, 3)):
                box = [x0, y0, x1, y1]
                short = LEAST - (box[hi] - box[lo] + 1)
                if short > 0:
                    box[lo] -= short // 2
                    box[hi] += short - short // 2
                x0, y0, x1, y1 = box
            out.append((max(x0, X0), max(y0, Y0), min(x1, X1), min(y1, Y1)))
        return out

    # what each part is and does
    def number(self, q):
        for i, p in enumerate(self.added):
            if p is q:
                return i + 1
        return None

    def vessel_words(self, q):
        if q is None:
            return "empty"
        n = self.number(q)
        return "part %d" % n if n else "the stock %s at %s" % (part_name(self.world, q.kind.name), at(q))

    def consumers(self, grid, tiles, ship, parts=None):
        """What draws from (or delivers to) a tile: inputs of anything that is not a fitting."""
        out = []
        for q in grid.placed:
            if "IsTsFitting" in self.world.starting(q.kind.name):
                continue
            for n, x, y in grid.points(q):
                if (n.startswith("GasInput") or n.startswith("GasOutput")) and (int(round(x)), int(round(y))) in tiles:
                    r = grid.room(q.x, q.y)
                    what = "the %s at %s" % (part_name(self.world, q.kind.name), at(q)) + (" (%s)" % room_name(self.world, ship, r) if r >= 0 else "")
                    if what not in out:
                        out.append(what)
                        if parts is not None:
                            parts.append(q)
        return out

    def sharing(self, p, skip=()):
        """Stock parts on a tile an added part fills, by their sockets or their pictures (not floors, walls, conduits or
        hidden markers), and which of the two the game draws on top (fZScale, then order in the ship file)."""
        used, out = solid_tiles(p), []
        for q in self.grid.placed:
            if q.added or q.kind.floor or q.kind.sheet or q.kind.system or q in skip:
                continue
            on = used & (solid_tiles(q) | picture_tiles(self.world, q))
            if not on:
                continue
            frame = []
            if any(loot.startswith("TILPortal") for _, _, loot in q.tiles):      # a door: is the part on its frame?
                frame = sorted((tx, ty) for tx, ty, loot in q.tiles if (tx, ty) in on and loot == "TILWallAdds")
            out.append({"q": q, "frame": frame, "over": q.kind.z > p.kind.z})
        return out

    def sharing_words(self, shared):
        out = []
        for s in shared:
            text = "the %s at %s" % (part_name(self.world, s["q"].kind.name), at(s["q"]))
            if s["frame"]:
                text += " (its frame at %s)" % " and ".join("%d, %d" % t for t in s["frame"])
            out.append(text + (", which is drawn on top" if s["over"] else ", which this part covers"))
        return out

    def added_rows(self):
        rows, grid, w = [], self.grid, self.world
        for i, p in enumerate(self.added):
            e, nm = p.entry, p.kind.name
            s = w.starting(nm)
            name = part_name(w, nm)
            where = "in the %s at %s%s" % (room_name(w, self.base, grid.room(p.x, p.y)), at(p), TURNS.get(sv.turn(e.get("rot", 0)), ""))
            does, fed = [], []
            if "IsTsLPump" in s:
                pts = {n: (int(round(x)), int(round(y))) for n, x, y in grid.points(p)}
                rin = room_name(w, self.base, grid.room(*pts.get("GasInput", (p.x, p.y))))
                rout = room_name(w, self.base, grid.room(*pts.get("GasOutput", (p.x, p.y))))
                where = "set through the wall between the %s and the %s, at %s%s" % (rin, rout, at(p), TURNS.get(sv.turn(e.get("rot", 0)), ""))
                does.append("Draws air from the %s through its two intakes and delivers it into the %s." % (rin, rout))
            elif any(m in s for m in ("IsTsCouplerCross", "IsTsCouplerBar", "IsTsPriorityCross", "IsTsPriorityBar", "IsTsSwitchConn")):
                feeds = self.consumers(grid, {grid.point(p, "TsOutlet")}, self.base, fed)
                does.append("Sits on the intake of %s." % (" and ".join(feeds) or "nothing (check the recipe)"))
                taps = e.get("conds") or {}
                ports = [(k, grid.vessel(grid.point(p, "TsPort%d" % k))) for k in (1, 2, 3) if grid.point(p, "TsPort%d" % k)]
                if "Priority" in nm:
                    does.append("Feeds it from one bottle at a time, port 1 until empty, then port 2, then port 3: " +
                                "; ".join("port %d %s" % (k, self.vessel_words(q)) for k, q in ports) + ".")
                else:
                    does.append("Joins up to three bottles to it, each port with its own tap: " +
                                "; ".join("port %d %s, tap %s" % (k, self.vessel_words(q), "open" if taps.get("IsTsTapOpen%d" % k) else "shut")
                                          for k, q in ports) + ".")
            elif "IsTsRefiller" in s:
                src = grid.vessel(grid.point(p, "TsSource"))
                does.append("A head on %s: fills the suit bottle of the crew member using it from that tank." % self.vessel_words(src))
            elif "IsTsSplitter" in s:
                src = grid.vessel(grid.point(p, "TsSource"))
                does.append("Offers %s to the intakes at its two outlets." % self.vessel_words(src))
            elif "StatVolume" in s:
                held = gas_words(w, nm, e.get("conds"))
                does.append("Holds %s." % (held or "nothing"))
                fp = sr.footprint(p)
                feeds = self.consumers(grid, fp, self.base, fed)
                on = [(self.number(f), k) for f in self.added if f is not p for k in (1, 2, 3)
                      if grid.point(f, "TsPort%d" % k) in fp and grid.vessel(grid.point(f, "TsPort%d" % k)) is p]
                if feeds:
                    does.append("Stands on the intake of %s, which draws from it." % " and ".join(feeds))
                for n, k in on:
                    does.append("On port %d of part %d." % (k, n))
                heads = [self.number(f) for f in self.added if f is not p and grid.point(f, "TsSource") in fp and grid.vessel(grid.point(f, "TsSource")) is p]
                for n in heads:
                    does.append("Part %d stands on it." % n)
            shared = self.sharing(p, fed)
            if shared:
                does.append("Shares tiles with %s." % "; ".join(self.sharing_words(shared)))
            rows.append({"n": i + 1, "name": name, "size": size_of(p.kind), "code": nm, "where": where, "does": " ".join(does), "shared": shared})
        return rows

    def gone_rows(self):
        rows, w = [], self.world
        for i, q in enumerate(self.gone):
            nm = q.kind.name.strip()
            held = gas_words(w, nm, sv.overrides_of(q.src))
            feeds = self.consumers(self.before, sr.footprint(q), self.base)
            took = [self.number(p) for p in self.added if sr.footprint(p) & sr.footprint(q)]
            text = "In the %s at %s." % (room_name(w, self.base, self.before.room(q.x, q.y)), at(q))
            if held:
                text += " Held %s." % held
            if feeds:
                text += " Stood on the intake of %s." % " and ".join(feeds)
            if took:
                text += " Its place is taken by part%s %s." % ("s" if len(took) > 1 else "", " and ".join(map(str, took)))
            rows.append({"n": chr(ord("A") + i), "name": part_name(w, nm), "size": size_of(q.kind), "code": nm, "text": text})
        return rows

    def gas_change(self):
        out = {}
        for p in self.added:
            for g, v in kg(self.world.gas(p.kind.name, p.entry.get("conds"))).items():
                out.setdefault(g, [0.0, 0.0])[1] += v
        for q in self.gone:
            for g, v in kg(self.world.gas(q.kind.name.strip(), sv.overrides_of(q.src))).items():
                out.setdefault(g, [0.0, 0.0])[0] += v
        return out

    def shares(self, kind):
        """Each list this variation joins: its label, the stock hull's chance there, this share, what the stock keeps."""
        picks = dict((ln, c) for ln, c in reversed(sv.list_picks(self.world, self.v["base"])) if c > 0)
        out = []
        for q in self.v.get(kind, []):
            others = [(o["name"], s["share"]) for o in self.doc["variations"] if o["base"] == self.v["base"]
                      for s in o.get(kind, []) if s["list"] == q["list"]]
            out.append({"list": q["list"], "share": q["share"], "chance": picks.get(q["list"]),
                        "keeps": 1 - sum(s for _, s in others), "others": [(n, s) for n, s in others if n != self.v["name"]]})
        return out


# ---------------------------------------------------------------- pictures

def font(size):
    return ImageFont.load_default(size=size)


def render(world, ship, fr, scale):
    o = argparse.Namespace(flat=True, scale=scale, show_system=False, bloom=0, ambient=0.05, gain=2.4, normals=0.6)
    placed = sr.ship_items(world.data, ship)
    sr.set_frames(world.data, placed)
    img = sr.draw(world.data, placed, fr, o)
    sr.grid_overlay(img, fr, o)
    return img


def framed(img, fr, scale, title, ruler):
    """The render with a title band above, and for a close-up the tile numbers along the top and left."""
    T = 16 * scale
    big, small = font(max(14, 5 * scale)), font(max(11, 4 * scale))
    head = int(big.size * 1.9)
    left = top = 0
    if ruler:
        left = int(max(small.getlength(str(y)) for y in range(fr.y0, fr.y1 + 1))) + 14
        top = int(small.size * 1.7)
    out = Image.new("RGB", (img.width + left, img.height + head + top), (24, 24, 28))
    out.paste(img, (left, head + top))
    d = ImageDraw.Draw(out)
    d.text((8, head // 2), title, fill=(236, 236, 236), font=big, anchor="lm")
    if ruler:
        for x in range(fr.x0, fr.x1 + 1):
            d.text((left + (x - fr.x0) * T + T // 2, head + top // 2), str(x), fill=(200, 200, 200), font=small, anchor="mm")
        for y in range(fr.y0, fr.y1 + 1):
            d.text((left - 6, head + top + (fr.y1 - y) * T + T // 2), str(y), fill=(200, 200, 200), font=small, anchor="rm")
    return out, (left, head + top)


class Marks:
    """Outlines and badges over a framed picture; badges kept clear of each other."""

    def __init__(self, img, fr, scale, origin):
        self.img, self.fr, self.T, self.o = img, fr, 16 * scale, origin
        self.d = ImageDraw.Draw(img, "RGBA")
        self.w = max(2, scale * 2 // 3 + 1)
        self.r = max(9, int(self.T * 0.27))
        self.f = font(int(self.r * 1.35))
        self.badges = []

    def box(self, x0, y0, x1, y1, inset=0):
        """Pixel box round tiles x0..x1, y0..y1 (inclusive)."""
        T, (ox, oy) = self.T, self.o
        return (ox + (x0 - self.fr.x0) * T + inset, oy + (self.fr.y1 - y1) * T + inset,
                ox + (x1 - self.fr.x0 + 1) * T - 1 - inset, oy + (self.fr.y1 - y0 + 1) * T - 1 - inset)

    def rect(self, b, colour, dashed=False, width=None):
        w = width or self.w
        if not dashed:
            self.d.rectangle(b, outline=(0, 0, 0, 200), width=w + 2)
            self.d.rectangle((b[0] + 1, b[1] + 1, b[2] - 1, b[3] - 1), outline=colour, width=w)
            return
        dash = max(6, self.T // 6)
        x0, y0, x1, y1 = b
        for (a, bb, fixed, horiz) in ((x0, x1, y0, True), (x0, x1, y1, True), (y0, y1, x0, False), (y0, y1, x1, False)):
            s = a
            while s < bb:
                e = min(s + dash, bb)
                seg = [(s, fixed), (e, fixed)] if horiz else [(fixed, s), (fixed, e)]
                self.d.line(seg, fill=(0, 0, 0, 200), width=w + 2)
                self.d.line(seg, fill=colour, width=w)
                s += dash * 2

    def badge(self, b, text, colour):
        r = self.r
        x0, y0, x1, y1 = b
        spots = [(x0, y0), (x1, y0), (x0, y1), (x1, y1), ((x0 + x1) // 2, y0 - r), ((x0 + x1) // 2, y1 + r),
                 (x0 - r, (y0 + y1) // 2), (x1 + r, (y0 + y1) // 2)]
        W, H = self.img.size
        ok = lambda c: r <= c[0] <= W - r and self.o[1] + r <= c[1] <= H - r and all((c[0] - a) ** 2 + (c[1] - bb) ** 2 >= (2 * r + 3) ** 2 for a, bb in self.badges)
        c = next((s for s in spots if ok(s)), spots[0])
        self.badges.append(c)
        self.d.ellipse((c[0] - r - 1, c[1] - r - 1, c[0] + r + 1, c[1] + r + 1), fill=(0, 0, 0, 230))
        self.d.ellipse((c[0] - r, c[1] - r, c[0] + r, c[1] + r), fill=colour)
        self.d.text(c, text, fill=(10, 10, 10), font=self.f, anchor="mm")

    def part(self, p, colour, dashed=False, inset=0):
        fp = sr.footprint(p)
        b = self.box(min(t[0] for t in fp), min(t[1] for t in fp), max(t[0] for t in fp), max(t[1] for t in fp), inset)
        self.rect(b, colour, dashed)
        return b

    def area(self, a, label):
        """A close-up's box on a whole ship, drawn just outside its tiles, thick enough (about 1/150 of the picture's
        width) to find on a big ship shown small."""
        w = max(self.w + 1, self.img.width // 150)
        x0, y0, x1, y1 = self.box(a[0], a[1], a[2], a[3])
        b = (x0 - w // 2 - 1, y0 - w // 2 - 1, x1 + w // 2 + 1, y1 + w // 2 + 1)
        self.rect(b, AREA, width=w)
        b = (x0, y0, x1, y1)
        f = font(max(12, self.r, self.img.width // 70))
        tw = f.getlength(label)
        x, y = b[0] + 4, b[1] + 4
        self.d.rectangle((x, y, x + tw + 10, y + f.size + 8), fill=(0, 0, 0, 200))
        self.d.text((x + 5, y + 4), label, fill=AREA, font=f)


def draw_pair(var, fr, scale, ruler, title, areas, out_dir, name):
    """Stock and refitted pictures of one rectangle, marked and plain."""
    files = {}
    for side, ship in (("stock", var.base), ("refit", var.built)):
        raw = render(var.world, ship, fr, scale)
        label = "%s, %s" % (title, "stock %s" % var.v["base"] if side == "stock" else var.v["name"])
        plain, origin = framed(raw, fr, scale, label, ruler)
        marked = plain.copy()
        m = Marks(marked, fr, scale, origin)
        for i, a in areas:
            m.area(a, "close-up %d" % i)
        bs = []
        for i, q in enumerate(var.gone):
            bs.append((m.part(q, TAKEN, dashed=(side == "refit"), inset=m.w + 2), chr(ord("A") + i), TAKEN))
        for q, _ in var.sets:
            bs.append((m.part(q, SET), "s", SET))
        if side == "refit":
            for i, p in enumerate(var.added):
                bs.append((m.part(p, ADDED), str(i + 1), ADDED))
        for b, text, colour in bs:
            m.badge(b, text, colour)
        for kind, im in (("", marked), ("plain", plain)):
            path = os.path.join(out_dir, kind, "%s-%s-%s.png" % (var.slug, name, side))
            os.makedirs(os.path.dirname(path), exist_ok=True)
            im.save(path, optimize=True)
            files[(side, kind)] = path
    return files


def draw(var, out_dir):
    pics = []
    whole = sr.Frame(*var.bounds)
    many = len(var.areas) > 1
    pics.append(("Whole ship", None, draw_pair(var, whole, WHOLE, False, "Whole ship", list(enumerate(var.areas, 1)), out_dir, "whole")))
    for i, a in enumerate(var.areas, 1):
        label = "Close-up %d" % i if many else "Close-up"
        pics.append((label, a, draw_pair(var, sr.Frame(*a), CLOSE, True, label, [], out_dir, "close%d" % i)))
    return pics


# ---------------------------------------------------------------- the page

INTRO = """---
status: exploring
type: concept
summary: Floor plans of Torchship's {count} proposed ship variations beside their stock ships, in the game's own art, with what each refit puts in and takes out.
---
# Torchships | Ship variation gallery

> **Proposals, not decisions.** These refits are built on Torchship's stage A development branch (`torchships-stage-a`) for milestone 4. None of them is in the game or in a release. Prices, loot shares and the new parts' figures (mass, contents, cost) are placeholders.

**What a variation is.** A stock ship as one kind of operator would run it: the same hull, with a few stock parts taken out and some of Torchship's new tanks and fittings put in. The mod would build each one at load from the player's own copy of the stock ship, and the game would sell, fly and wreck it through its own lists, each refit taking a share of its stock ship's place in a list. This page sets each refit beside the stock ship it is built from.

**How these were drawn.** Offline, by `tools/variation-gallery.py` on the branch, from the game's own data and pictures (game {game}) and Torchship's own part pictures. Each refit is built by the same code as the branch's offline checks (`tools/ship-variations.py`, whose builds the branch's tests compare with the mod's own, part for part), and {checks}. The pictures are flat (no lighting) and do not show tank contents or tap positions. Nothing here was run in the game: everything said about behaviour in play is untested.

**Reading the pictures.** Each pair shows the same tiles at the same scale. Open either picture and step with the arrows (or the arrow keys) to flip between stock and refit; the picture gallery's Compare sets any two side by side. Coordinates are game tiles, x to the right and y up, as in the ship files; close-ups have every tile numbered round the edge. On the marked pictures, green outlines with numbers are parts put in (the numbers match the lists), red outlines with letters are parts taken out (dashed on the refit, where they are gone), and blue boxes on the whole ship show where the close-ups are. Unmarked copies are linked under each refit.

**Regenerate** after a recipe change (on the branch, with the test parts written by `tools/torchship-tests.sh`): `GAME=<game folder> tools/variation-gallery.py {out} --page {page}`

"""


def counted(names):
    """'2 nitrogen canisters, cross coupler': each name once, with its count when more than one."""
    seen = {}
    for n in names:
        seen[n] = seen.get(n, 0) + 1
    return ["%d %ss" % (c, n) if c > 1 else n for n, c in sorted(seen.items())]


def look(world, vars_):
    """What the drawings show that a reviewer may want to check: parts on a door's frame, parts drawn under or over stock
    parts they do not feed, and recipe words that name a tank size the mod gives another name."""
    frame, under, over, words = [], [], [], []
    for var in vars_:
        rows = var.added_rows()
        for r in rows:
            for s in r["shared"]:
                q = s["q"]
                what = "%s, part %d (%s) and the %s at %s" % (var.v["name"], r["n"], r["name"], part_name(world, q.kind.name), at(q))
                if s["frame"]:
                    frame.append("%s, part %d (%s), on tile %s of the door centred at %s" % (
                        var.v["name"], r["n"], r["name"], " and ".join("%d, %d" % t for t in s["frame"]), at(q)))
                elif s["over"]:
                    under.append(what)
                else:
                    over.append(what)
        text = (var.v.get("why", "") + " " + var.v.get("description", "")).lower()
        sizes = {c for p in var.added for c in world.starting(p.kind.name) if re.match(r"IsTsTank\d+x\d+$", c)}
        if "long tank" in text and "IsTsTank1x3" not in sizes and sizes:
            words.append(var.v["name"])
    out = []
    if frame:
        out.append("- **A part set into a door's frame.** The game's placing rules take a door's frame tile as wall, so it fits and "
                   "every check passes, but the door is drawn on top of it; how the door looks and opens beside it in play is "
                   "untested. " + "; ".join(frame) + ".")
    if under:
        out.append("- **A new part partly drawn under a stock part** it does not feed, so it may be hard to see or to pick in "
                   "play (untested): " + "; ".join(under) + ".")
    if over:
        out.append("- **A stock part partly covered by a new part:** " + "; ".join(over) + ".")
    if words:
        out.append("- **Tank names.** The recipe's words (its reason, and the description players read) for %s call "
                   "a tank a long tank, but the parts are 1 by 2 canisters; the mod's README calls the 1 by 3 tank the "
                   "long tank." % ", ".join(words))
    return out


def link(path, page_dir):
    return os.path.relpath(path, page_dir).replace(os.sep, "/")


def anchor(title):
    return "#" + re.sub(r"[^a-z0-9 ]", "", title.lower()).replace(" ", "-")


def share_line(var, label, q, labels):
    words = coded(labels.get(q["list"], [None, q["list"]])[1])
    base = var.v["base"]
    text = "**%s:** %s. This refit takes %.0f%% of the stock %s's chance in that list" % (label, words[:1].upper() + words[1:], q["share"] * 100, base)
    if q["chance"]:
        text += " (%s of %s)" % (("%.6f" % (q["chance"] * q["share"])).rstrip("0"), ("%.6f" % q["chance"]).rstrip("0"))
    if q["others"]:
        text += "; with %s, the stock %s keeps %.0f%%" % (" and ".join("the %s's %.0f%%" % (n, s * 100) for n, s in q["others"]), base, q["keeps"] * 100)
    else:
        text += "; the stock %s keeps %.0f%%" % (base, q["keeps"] * 100)
    return text + "."


def words_for(n):
    return ("no one two three four five six seven eight nine ten eleven twelve".split() + [str(n)])[min(n, 13)]


def page(world, doc, vars_, pics, path, out_dir, game, failed):
    d = os.path.dirname(os.path.abspath(path))
    reg = sv.json.load(open(sv.REGISTER, encoding="utf-8"))
    labels, hulls = reg["lists"], {h["template"]: h for h in reg["hulls"]}
    count = words_for(len(vars_))
    checks = "every check passes" if not failed else "%d of its checks fail (the tool lists them)" % failed
    L = [INTRO.format(game=game, out=out_dir, page=path, count=count, checks=checks)]
    bases = []
    for var in vars_:
        if var.v["base"] not in bases:
            bases.append(var.v["base"])
    L.append("**Contents.** " + " · ".join("[%s](%s)" % (b, anchor("The stock " + b)) for b in bases) + " · [All %s compared](%s)\n" % (count, anchor("All %s compared" % count)))
    for b in bases:
        mine = [v for v in vars_ if v.v["base"] == b]
        ship = mine[0].base
        L.append("## The stock %s\n" % b)
        job = coded(hulls[b]["job"]) if b in hulls else ""
        L.append("**%s %s %s**, built %s; %s kg, %d by %d tiles. %s\n" % (
            ship.get("make"), ship.get("model"), ship.get("designation", "").lower(), ship.get("year"), num(ship["fShallowMass"]),
            ship["nCols"], ship["nRows"], job[:1].upper() + job[1:]))
        L.append("Refits drawn here: " + ", ".join("[%s](%s)" % (v.v["name"], anchor(v.v["name"])) for v in mine) + ".\n")
        for var in mine:
            v, res = var.v, var.res
            L.append("### %s\n" % v["name"])
            L.append("**Who runs it and why** (the recipe's words): %s\n" % coded(v["why"]))
            plain = []
            for label, a, files in pics[v["name"]]:
                if a:
                    rooms = []
                    for p in list(var.added) + list(var.gone):
                        if sr.footprint(p) & {(x, y) for x in range(a[0], a[2] + 1) for y in range(a[1], a[3] + 1)}:
                            r = room_name(world, var.base, var.grid.room(p.x, p.y))
                            if r not in rooms:
                                rooms.append(r)
                    L.append("**%s,** stock left, refit right: %s; tiles x %d to %d, y %d to %d.\n" % (label, ", ".join(rooms), a[0], a[2], a[1], a[3]))
                else:
                    L.append("**Whole ship,** stock left, refit right.\n")
                # a table of one row and no words: any text in a column (a caption, a heading) widens it, and the two
                # pictures would no longer be drawn at the same size
                L.append("| ![](%s) | ![](%s) |\n|---|---|\n" % (link(files[("stock", "")], d), link(files[("refit", "")], d)))
                plain.append("%s: [stock](%s), [refit](%s)" % (label.lower(), link(files[("stock", "plain")], d), link(files[("refit", "plain")], d)))
            L.append("**Put in** (green numbers):\n")
            for r in var.added_rows():
                L.append("%d. **%s** (%s), %s. %s `%s`" % (r["n"], r["name"][:1].upper() + r["name"][1:], r["size"], r["where"], r["does"], r["code"]))
            L.append("")
            gone = var.gone_rows()
            if gone:
                L.append("**Taken out** (red letters):\n")
                for r in gone:
                    L.append("- **%s.** %s (%s). %s `%s`" % (r["n"], r["name"][:1].upper() + r["name"][1:], r["size"], r["text"], r["code"]))
                L.append("")
            else:
                L.append("**Taken out:** nothing; this refit only adds.\n")
            for q, e in var.sets:
                L.append("- **s.** The stock %s at %s is set: %s." % (part_name(world, q.kind.name), at(q), ", ".join("%s %g" % kv for kv in (e.get("conds") or {}).items())))
            L.append("**Figures** (worked out by the tool, as the mod would; placeholders until tuned):\n")
            b0, b1 = res.base_mass, var.built["fShallowMass"]
            L.append("- **Mass:** %s kg stock, %s kg refitted (%s kg, %s)." % (num(b0), num(b1), num(b1 - b0, True), pct(b1, b0)))
            L.append("- **Room value:** %s stock, %s refitted (%s, %s). A broker's asking price is ten times the rooms' value times its own markup, so it moves by the same share (read in the game's code)." % (
                num(res.value0), num(res.value1), num(res.value1 - res.value0, True), pct(res.value1, res.value0)))
            for g, (a, bb) in var.gas_change().items():
                L.append("- **%s carried by the changed parts:** %s kg put in, %s taken out%s." % (
                    GASES.get(g, g)[:1].upper() + GASES.get(g, g)[1:], num(bb), ("%s kg" % num(a)) if a else "none",
                    (", %.1f times as much" % (bb / a)) if a else ""))
            for key, label in (("sold", "Sold"), ("flown", "Flown"), ("wrecks", "Wrecked")):
                for q in var.shares(key):
                    L.append("- " + share_line(var, label, q, labels))
            for n in res.notes:
                L.append("- **Note from the tool:** %s." % coded(n))
            L.append("\n*Unmarked pictures:* " + "; ".join(plain) + ".\n")
    notes = look(world, vars_)
    if notes:
        L.append("## Worth a look\n")
        L.append("Found by the tool in the drawings, for review; none of it is tested in play.\n")
        L += notes
        L.append("")
    L.append("## All %s compared\n" % count)
    L.append("Room value and mass against the stock ship; shares are of the stock ship's chance in each list.\n")
    L.append("| Refit | Stock ship | Job | Put in | Taken out | Mass | Room value | Sold | Flown | Wrecked |")
    L.append("|---|---|---|---|---|---|---|---|---|---|")
    for var in vars_:
        v, res = var.v, var.res
        short = lambda key: ", ".join("%.0f%% %s" % (q["share"] * 100, LISTS.get(q["list"], coded(q["list"]))) for q in v.get(key, [])) or "none"
        names = lambda ps: ", ".join(counted([part_name(world, p.kind.name.strip()) for p in ps]))
        L.append("| [%s](%s) | %s | %s | %s | %s | %s kg (%s) | %s | %s | %s | %s |" % (
            v["name"], anchor(v["name"]), v["base"], v.get("job", ""), names(var.added),
            names(var.gone) or "none",
            num(var.built["fShallowMass"] - res.base_mass, True), pct(var.built["fShallowMass"], res.base_mass),
            pct(res.value1, res.value0), short("sold"), short("flown"), short("wrecks")))
    L.append("")
    with open(path, "w", encoding="utf-8") as fh:
        fh.write("\n".join(L).rstrip() + "\n")
    print("wrote " + path)


# ---------------------------------------------------------------- command line

def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0], formatter_class=argparse.RawDescriptionHelpFormatter, epilog=__doc__.split("\n\n", 1)[1])
    ap.add_argument("out", help="folder for the pictures")
    ap.add_argument("names", nargs="*", help="variations to draw (default: all)")
    ap.add_argument("--game", default=os.environ.get("GAME"))
    ap.add_argument("--parts", help="the parts as the mod makes them (default: what tools/torchship-tests.sh wrote)")
    ap.add_argument("--recipe", default=sv.RECIPE)
    ap.add_argument("--page", help="Markdown page to write")
    ap.add_argument("--game-version", default=sv.json.load(open(sv.REGISTER, encoding="utf-8")).get("game", "?"),
                    help="the game version the page names (default: the one the ship register was checked against)")
    o = ap.parse_args()
    if not o.game:
        die("set GAME or --game to the Ostranauts folder")
    parts = o.parts or sv.find_parts(o.game)
    if not parts:
        die("no parts as made: run tools/torchship-tests.sh first, or give --parts")
    if o.page and o.names:
        die("--page draws every variation: leave out the names")
    world = sv.World(o.game, parts)
    own = world.data.png

    def png(name):
        """The game's pictures, then the mod's own (Torchship/res), which the parts' data names."""
        im = own(name)
        if im is None and name and os.path.exists(os.path.join(sv.ART, name + ".png")):
            im = world.data._img[name] = Image.open(os.path.join(sv.ART, name + ".png")).convert("RGBA")
        return im
    world.data.png = png
    doc = sv.load_recipe(o.recipe)
    chosen = [v for v in doc["variations"] if not o.names or v["name"] in o.names]
    if o.names and len(chosen) != len(o.names):
        die("no variation called: " + ", ".join(set(o.names) - {v["name"] for v in chosen}))
    os.makedirs(o.out, exist_ok=True)
    if not o.names and os.path.exists(os.path.join(o.out, MARKER)):
        for f in glob.glob(os.path.join(o.out, "*.png")) + glob.glob(os.path.join(o.out, "plain", "*.png")):
            os.remove(f)
    open(os.path.join(o.out, MARKER), "w").write("Pictures drawn by tools/variation-gallery.py; it clears this folder's pictures each run.\n")
    vars_, pics, failed = [], {}, 0
    for v in chosen:
        var = Variation(world, v, doc)
        failed += len(var.res.fails)
        pics[v["name"]] = draw(var, o.out)
        vars_.append(var)
        print("  %d close-up%s; %s" % (len(var.areas), "" if len(var.areas) == 1 else "s", ", ".join(os.path.basename(f) for _, _, fs in pics[v["name"]] for k, f in fs.items() if not k[1])))
    if o.page:
        page(world, doc, vars_, pics, o.page, o.out, o.game_version, failed)
    if failed:
        die("%d checks failed (above); the pictures are drawn all the same" % failed)


if __name__ == "__main__":
    main()
