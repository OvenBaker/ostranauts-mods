#!/usr/bin/env python3
"""Torchship's variation gallery: floor plans of every ship variation beside its stock ship, in the game's own art.

For each variation in the recipe (Torchship/res/ship-variations.json) it builds the ship as tools/ship-variations.py
does (the same build and checks), then draws it with tools/studio-render.py, flat and gridded, from the game's own
pictures and the mod's (Torchship/res):
  the whole ship, stock and refitted, on the same tiles at the same scale, so the two can be flipped or set side by side;
  a close-up of each changed area, stock and refitted, on the same tiles, at a larger scale, with tile numbers round it;
  marks: each part put in outlined in green and numbered, each part taken out (a wall too) outlined in red and lettered
  (dashed on the refitted pictures, where it is gone), each stock part moved outlined in violet and numbered m1, m2
  (dashed where it was, on the refitted pictures), and on the whole-ship pictures a blue box round each close-up.
Unmarked copies of every picture go under plain/. With --page it also writes the workshop's gallery page (Markdown):
the pictures side by side, each part in plain words with what it does and where it is, what was taken out, and the
figures (mass, room value, gas carried, loot list shares).

Usage: GAME=<Ostranauts folder> tools/variation-gallery.py OUT_DIR [--page PAGE.md [--notes NOTES.json]] [NAME ...]
  OUT_DIR   where the pictures go. If this tool made it (it leaves a .variation-gallery file there), its old pictures are
            cleared first, so renamed variations leave nothing behind.
  --page    the Markdown page to write; its picture links are relative to it.
  --notes   what a review of the refits said, kept beside the page and out of this repo, so that a redraw keeps it:
            {"date": "...", "look": [lines for "Worth a look"], "refits": {NAME: {"said": the reviewer's words,
            "note": what was done with them, "filled": [choices made where those words leave one], "short": [what could not be done as asked],
            "rooms": [[x, y, "vestibule"], ...] (a name for the room holding that tile)}}}. Anything may be left out.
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
ADDED, TAKEN, AREA, SET, MOVED = (60, 235, 110), (245, 70, 60), (80, 185, 255), (250, 180, 40), (205, 140, 255)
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
            ("IsTsLPumpR", "right-handed L-pump"), ("IsTsCoolerSmall", "small wall cooler"), ("IsTsCoolerStd", "standard wall cooler"),
            ("IsTsCoolerLarge", "large wall cooler"), ("IsTsRadPump", "radiator pump"), ("IsTsEvaporator", "ammonia evaporator"))
MAKERS = ("rakow", "weber")                  # names that keep their capital in a part's name made plain
STOCK = (("ItmCooler01", "stock cooler"), ("ItmAlarmTemp", "thermostat"), ("ItmAirPump", "air pump"), ("ItmRCSDistro", "jet intake regulator"), ("ItmRTAO2", "stock oxygen canister"),
         ("ItmRTAN2", "stock nitrogen canister"), ("ItmRTACO2", "stock carbon dioxide canister"))
LISTS = {"RandomShipBrokerOKLG": "K-Leg broker list", "RandomShipBrokerBCER": "Port Mojave broker",
         "RandomShipBrokerBCRS": "third broker list", "RandomScavShip": "scavengers", "RandomScavShipVORB": "Venus scavengers",
         "RandomCivilianShipCCRE": "Ceres civilians", "RandomCivilianShipGalileanConfederacy": "Galilean civilians",
         "RandomDerelictBig": "K-Leg wrecks", "RandomDerelictSmall": "K-Leg small wrecks", "RandomDerelictEJDR_GEO": "Luna wrecks", "RandomDerelictMTRS_Phobos": "Phobos wrecks",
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
    m = next((m for m in (re.match(r"IsTsRadiator(\d+)w(\d+)$", c) for c in s) if m), None)
    if m:
        return "hull radiator, %s wide, %s K" % m.groups()
    for prefix, label in STOCK:
        if name.startswith(prefix):
            return label
    text = re.sub(r"\s*\([^)]*\)", "", friendly(world, name).split(":")[0]).strip()   # no "(Closed)" and the like
    for code, word in GASES.items():
        text = re.sub(r"\b%s\b" % code, word, text)
    return re.sub(r"\b(%s)\b" % "|".join(MAKERS), lambda m: m.group(0).capitalize(), text.lower())


def together(items):
    """'1, 3 and m1'."""
    items = [str(i) for i in items]
    return " and ".join([", ".join(items[:-1])] * (len(items) > 1) + items[-1:])


def size_of(k):
    return "1 tile" if k.w * k.h <= 1 else "%d by %d tiles" % (k.w, k.h)


def room_name(world, ship, r):
    if r < 0:
        return "hull"
    if ship["aRooms"][r].get("called"):
        return ship["aRooms"][r]["called"]
    spec = ship["aRooms"][r].get("roomSpec") or "Blank"
    if spec in ROOMS:
        return ROOMS[spec]
    f = (world.roomspecs.get(spec) or {}).get("strNameFriendly") or spec
    return f[:1].lower() + f[1:]


def solid_tiles(p):
    """The tiles a part's sockets put something on (its footprint less the blank corners of an L)."""
    return {(tx, ty) for tx, ty, loot in p.tiles if loot and loot != "Blank"} or sr.footprint(p)


def picture_tiles(world, q):
    """The tiles a part's picture shows on, centred on the part and turned with it (studio-render rounds it to tiles)."""
    im = world.data.png(q.kind.img)
    if im is None or q.kind.sheet:
        return set()
    im = im.convert("RGBA").getchannel("A").rotate(-90 * q.cw, expand=True)
    w, h = max(1, round(im.width / 16)), max(1, round(im.height / 16))
    return {(int(round(q.x - w / 2.0 + 0.5 + i)), int(round(q.y + h / 2.0 - 0.5 - j))) for i in range(w) for j in range(h)
            if sum(v > 0 for v in im.crop((i * 16, j * 16, i * 16 + 16, j * 16 + 16)).getdata()) > 40}      # not a sliver of an edge


def kg(gas):
    return {g: sv.MOLAR.get(g, 0) * m for g, m in gas.items() if sv.MOLAR.get(g, 0) * m >= 0.5}     # an empty canister holds a trace


def gas_words(world, name, conds):
    held = kg(world.gas(name, conds))
    return ", ".join("%s kg of %s" % (num(v), GASES.get(g, g)) for g, v in held.items()) if held else ""


def at(p):
    return "%g, %g" % (p.x, p.y)


# ---------------------------------------------------------------- the variation, built and described

class Variation:
    def __init__(self, world, v, doc, notes):
        self.v, self.world, self.notes = v, world, notes
        self.res = Quiet(v["name"])
        print("%s (from %s)" % (v["name"], v["base"]))
        self.built = sv.build(world, v, self.res)
        if self.built is None:
            die("%s could not be built: %s" % (v["name"], "; ".join(self.res.fails)))
        self.base = dict(self.res.base, aRooms=[dict(r) for r in self.res.base["aRooms"]])
        self.before = sv.Grid(world, self.base)          # the stock ship, for what the parts taken out did
        self.grid = self.res.grid                        # the refitted ship
        self.added, self.gone, self.moved = self.res.added, self.res.gone, self.res.moved
        self.grid.room_of_tile = {t: i for i, r in enumerate(self.built["aRooms"]) for t in r["aTiles"]}   # as refitted
        for x, y, called in notes.get("rooms", []):      # where a bulkhead parts a room, the stock one has the last name given
            self.built["aRooms"][self.grid.room(x, y)]["called"] = called
            self.base["aRooms"][self.before.room(x, y)]["called"] = called
        self.shown = [q for q in self.moved if not q.kind.system]      # a hidden marker moves too, but shows on no picture
        self.sets = [(q, e) for e in v.get("set", []) for q in self.grid.placed
                     if not q.added and q.src["strName"] == e["name"] and abs(q.x - e["x"]) < 0.01 and abs(q.y - e["y"]) < 0.01]
        self.slug = slug(v["name"])
        self.bounds = sr.ship_bounds(self.base)
        self.areas = self._areas()
        self.doc = doc

    def _areas(self):
        """Close-up rectangles: the changed parts' tiles, near ones joined, a margin round each, at least LEAST wide."""
        boxes = []
        for n, p in enumerate(list(self.added) + list(self.gone) + [q for q, _ in self.sets] + self.shown + [q.was for q in self.shown]):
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
    def housing(self, q):
        """The tiles of a door put in that a moved part stands on: its end housings (the checks refuse the rest of it)."""
        return sorted(t for p in self.added if any(loot.startswith("TILPortal") for _, _, loot in p.tiles) for t in solid_tiles(q) & solid_tiles(p))

    def number(self, q):
        for i, p in enumerate(self.added):
            if p is q:
                return i + 1
        for i, p in enumerate(self.shown):
            if p is q:
                return "m%d" % (i + 1)
        return None

    def vessel_words(self, q):
        if q is None:
            return "empty"
        n = self.number(q)
        return "part %s" % n if n else "the stock %s at %s" % (part_name(self.world, q.kind.name), at(q))

    def consumers(self, grid, tiles, ship, parts=None, but=None):
        """What draws from (or delivers to) a tile: inputs of anything that is not a fitting."""
        out = []
        for q in grid.placed:
            if q is but or "IsTsFitting" in self.world.starting(q.kind.name):
                continue
            for n, x, y in grid.gas_points(q):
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
            if q is p or q.added or q.kind.floor or q.kind.sheet or q.kind.system or q in skip or p.kind.sheet or p.kind.floor:
                continue
            on = used & (solid_tiles(q) | picture_tiles(self.world, q))
            if not on:
                continue
            frame = []
            if any(loot.startswith("TILPortal") for _, _, loot in q.tiles):      # a door: is the part in its end or its frame?
                frame = sorted((tx, ty) for tx, ty, loot in q.tiles if (tx, ty) in on & solid_tiles(p) and loot == "TILWallAdds")
                if not frame:
                    continue
            out.append({"q": q, "frame": frame, "over": q.kind.z > p.kind.z})
        return out

    def sharing_words(self, shared):
        out = []
        for s in shared:
            text = "the %s at %s" % (part_name(self.world, s["q"].kind.name), at(s["q"]))
            if s["frame"]:
                text += " (its end housing at %s)" % " and ".join("%d, %d" % t for t in s["frame"])
            out.append(text + (", which is drawn on top" if s["over"] else ", which this part covers"))
        return out

    def added_rows(self):
        rows, grid, w = [], self.grid, self.world
        for i, p in enumerate(self.added):
            e, nm = p.entry, p.kind.name
            s = w.starting(nm)
            name = part_name(w, nm)
            where = "in the %s at %s%s" % (room_name(w, self.built, grid.room(p.x, p.y)), at(p), TURNS.get(sv.turn(e.get("rot", 0)), ""))
            does, fed = [], []
            if "IsTsLPump" in s:
                rin, rout = (room_name(w, self.built, grid.room(*t)) for t in grid.gas_ends(p))
                where = "set through the wall between the %s and the %s, at %s%s" % (rin, rout, at(p), TURNS.get(sv.turn(e.get("rot", 0)), ""))
                does.append("Draws air from the %s through its two intakes and delivers it into the %s. Off until the crew switches it on at its panel, as the stock lock pump is." % (rin, rout))
            elif any(m in s for m in ("IsTsCouplerCross", "IsTsCouplerBar", "IsTsPriorityCross", "IsTsPriorityBar", "IsTsSwitchConn")):
                feeds = self.consumers(grid, {grid.point(p, "TsOutlet")}, self.built, fed)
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
                also = self.consumers(grid, {grid.point(p, "TsSource")}, self.built, fed)
                does.append("A head on %s: fills the suit bottle of the crew member using it from that tank%s." % (
                    self.vessel_words(src), ", which goes on feeding %s" % " and ".join(also) if also else ""))
                fed.append(src)
            elif "IsTsSplitter" in s:
                src = grid.vessel(grid.point(p, "TsSource"))
                does.append("Offers %s to the intakes at its two outlets." % self.vessel_words(src))
            elif "IsTsCoolant" in s:
                where = "set in the wall at %s%s" % (at(p), TURNS.get(sv.turn(e.get("rot", 0)), ""))
                does.append(self.cooling_words(p))
            elif "IsTsPeroxideGen" in s:
                where = "through the hull wall at %s%s" % (at(p), TURNS.get(sv.turn(e.get("rot", 0)), ""))
                does.append("Makes 3.6 kW from 36 kg of peroxide an hour, for the conduit in the wall behind its cable box, at its right end. Stopped until a crew member starts it by hand.")
            elif "IsTsPeroxideTank" in s:
                does.append("Holds %s kg of peroxide for the generator it stands against." % num((e.get("conds") or {}).get("StatTsPeroxide", 0)))
            elif "StatVolume" in s:
                held = gas_words(w, nm, e.get("conds"))
                if (e.get("conds") or {}).get("StatGasMolNH3"):
                    name = "ammonia canister"
                does.append("Holds %s." % (held or "nothing"))
                fp = sr.footprint(p)
                feeds = self.consumers(grid, fp, self.built, fed)
                on = [(self.number(f), k) for f in self.added if f is not p for k in (1, 2, 3)
                      if grid.point(f, "TsPort%d" % k) in fp and grid.vessel(grid.point(f, "TsPort%d" % k)) is p]
                if feeds:
                    does.append("Stands on the intake of %s, which draws from it." % " and ".join(feeds))
                for n, k in on:
                    does.append("On port %d of part %s." % (k, n))
                heads = [self.number(f) for f in self.added if f is not p and grid.point(f, "TsSource") in fp and grid.vessel(grid.point(f, "TsSource")) is p]
                for n in heads:
                    does.append("Part %s stands on it." % n)
            elif any(loot.startswith("TILPortal") for _, _, loot in p.tiles):
                sides = [room_name(w, self.built, grid.room(*grid.point(p, "Room" + e))) for e in "AB"]
                where = "between the %s, at %s%s" % (" and the ".join(sides), at(p), TURNS.get(sv.turn(e.get("rot", 0)), ""))
                does.append("A stock door across the whole width: its housings and frame are the new bulkhead.")
                fed += [q for q in self.shown if solid_tiles(q) & solid_tiles(p)]
            elif "IsAlarmTemp" in s:
                does.append("Feels the room and switches the cooler on while it is too warm.")
            elif "IsAlarm2" in s:
                does.append("Shows whether the room it stands in has breathable air, as the stock one in the lock does.")
            elif "IsPowerConduit" in s:
                does.append("Joins the parts on this tile to the ship's power.")
                fed += self.shown
            shared = self.sharing(p, fed)
            if shared:
                does.append("Shares tiles with %s." % "; ".join(self.sharing_words(shared)))
            rows.append({"n": i + 1, "name": name, "size": size_of(p.kind), "code": nm, "where": where, "does": " ".join(does), "shared": shared})
        return rows

    def cooling_words(self, p):
        """What a cooler, a radiator, a radiator pump or an evaporator does here, by the checks' own link and heat sums."""
        c = self.res.heat_after.coolant
        me, part, number = c.of[id(p)], c.part_of, lambda q: "part %s" % self.number(q) if self.number(q) else "the one at %s" % at(q)
        kw = lambda watts: "%.1f kW" % (watts / 1000)
        if me in c.coolers:
            i = self.grid.room(*self.grid.point(p, "use"))
            got, drawn, hot = c.works(p)
            text = "Cools the %s: up to %s, drawing %s at that rate in shade." % (room_name(self.world, self.built, i), kw(got), kw(drawn))
            for l in c.linked(p):
                if l:
                    text += " Its coolant runs through %d wall tile%s%s to %s." % (l.length, "" if l.length == 1 else "s", " by way of %s" % number(part[l.pump]) if l.pump else "", number(part[l.to]))
            need = self.res.heat_after.taken[i]
            if hot and got >= need > 0:
                text += " With full sun on its radiator it still holds the room %s." % sv.sun_limit(c, p, need)
            return text
        served = [l for l in c.links if me in (l.to, l.pump)]
        serves = together([number(part[l.cooler]) for l in served]) if served else "no cooler (check the recipe)"
        if me in c.radiators:
            return "Glows away the heat of %s. It keeps %.0f%% of its view of space." % (serves, 100 * c.view(p))
        if me in c.pumps:
            return "Carries the coolant of %s further than it runs alone." % serves
        return "Boils ammonia into space to take the heat of %s when it has no radiator or the radiator cannot keep up. %.0f kg stand on its feed tile." % (serves, c.ammonia(p)[1])

    def heat_rows(self):
        """Each room whose cooling the refit changes, as stock and as refitted."""
        out = []
        for h in self.res.heat:
            g0, g1 = h["gear"]
            gear = "%s W" % num(g0) + ("" if abs(g1 - g0) < 1 else " stock, %s W refitted" % num(g1))
            out.append("- **Heat in the %s:** equipment puts in up to %s. With no cooler it would settle at %.0f K; it settles at %.0f K in the stock ship and %.0f K in the refit (in shade, by Ad Aspera's sums, everything on all the time)." % (
                room_name(self.world, self.built, h["room"]), gear, h["bare"], h["air"][0], h["air"][1]))
        return out

    def moved_rows(self):
        """The stock parts moved: from where, to where and, for a pump, what it does there. Hidden markers last."""
        rows, w, grid = [], self.world, self.grid
        for q in self.moved:
            nm, n = q.kind.name.strip(), self.number(q)
            text = "From %s in the %s to %s in the %s." % (at(q.was), room_name(w, self.base, self.before.room(q.was.x, q.was.y)), at(q), room_name(w, self.built, grid.room(q.x, q.y)))
            ends = grid.gas_ends(q)
            if ends:
                side = lambda t: ("%s" % self.vessel_words(grid.vessel(t))) if grid.vessel(t) else "the " + room_name(w, self.built, grid.room(*t))
                text += " Draws from %s and delivers into %s, with the settings it had." % (side(ends[0]), side(ends[1]))
            shared = self.sharing(q, self.moved) if n else []
            on = self.housing(q)
            if on:
                text += " Stands on the end housing, at %s, of the door put in." % " and ".join("%d, %d" % t for t in on)
            if shared:
                text += " Shares tiles with %s." % "; ".join(self.sharing_words(shared))
            rows.append({"n": n, "name": part_name(w, nm) if n else "hidden loot marker", "size": size_of(q.kind), "code": nm, "text": text, "shared": shared, "housing": on})
        return sorted(rows, key=lambda r: r["n"] is None)

    def gone_rows(self):
        rows, w = [], self.world
        for i, q in enumerate(self.gone):
            nm = q.kind.name.strip()
            held = gas_words(w, nm, sv.overrides_of(q.src))
            feeds = self.consumers(self.before, sr.footprint(q), self.base, but=q) if "StatVolume" in w.starting(nm) else []
            took = [self.number(p) for p in self.added + self.shown if solid_tiles(p) & solid_tiles(q) and not p.kind.sheet]
            text = "In the %s at %s." % (room_name(w, self.base, self.before.room(q.x, q.y)), at(q))
            if held:
                text += " Held %s." % held
            if feeds:
                text += (" Stood on the intake of %s." if held else " The canister of %s.") % " and ".join(feeds)
            if took:
                text += " Its place is taken by part%s %s." % ("s" if len(took) > 1 else "", together(took))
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
        self.d.text(c, text, fill=(10, 10, 10), font=self.f if len(text) < 2 else font(int(r * 1.0)), anchor="mm")

    def part(self, p, colour, dashed=False, inset=0):
        fp = sr.footprint(p)
        b = self.box(min(t[0] for t in fp), min(t[1] for t in fp), max(t[0] for t in fp), max(t[1] for t in fp), inset)
        own = solid_tiles(p)
        if own == fp or dashed:
            self.rect(b, colour, dashed)
        else:                                        # an L: round its own tiles, not the corner it leaves free
            lines = []
            for x, y in own:
                x0, y0, x1, y1 = self.box(x, y, x, y)
                for dx, dy, line in ((-1, 0, (x0, y0, x0, y1)), (1, 0, (x1, y0, x1, y1)), (0, 1, (x0, y0, x1, y0)), (0, -1, (x0, y1, x1, y1))):
                    if (x + dx, y + dy) not in own:
                        lines.append(line)
            for c, w in (((0, 0, 0, 200), self.w + 2), (colour, self.w)):
                for line in lines:
                    self.d.line(line, fill=c, width=w)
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
        for q in var.shown:
            inset = 0 if q.kind.sheet else m.w
            bs.append((m.part(q.was, MOVED, dashed=(side == "refit"), inset=inset), var.number(q), MOVED))
            if side == "refit":
                bs.append((m.part(q, MOVED, inset=inset), var.number(q), MOVED))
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

> **Proposals, not decisions.** These refits are in Torchship {version}, a test build. None of them is in a release. Prices, loot shares and the new parts' figures (mass, contents, cost) are placeholders.{review}

**What a variation is.** A stock ship as one kind of operator would run it: the same ship, with a few stock parts taken out or moved and some of Torchship's new tanks, fittings, coolers and radiators put in. The mod would build each one at load from the player's own copy of the stock ship, and the game would sell, fly and wreck it through its own lists, each refit taking a share of its stock ship's place in a list. This page sets each refit beside the stock ship it is built from.

**How these were drawn.** Offline, by `tools/variation-gallery.py` on the branch, from the game's own data and pictures (game {game}) and Torchship's own part pictures. Each refit is built by the same code as the branch's offline checks (`tools/ship-variations.py`, whose builds the branch's tests compare with the mod's own, part for part), and {checks}. The pictures are flat (no lighting) and do not show tank contents or tap positions. Nothing here was run in the game: everything said about behaviour in play is untested.

**Reading the pictures.** Each pair shows the same tiles at the same scale. Open either picture and step with the arrows (or the arrow keys) to flip between stock and refit; the picture gallery's Compare sets any two side by side. Coordinates are game tiles, x to the right and y up, as in the ship files; close-ups have every tile numbered round the edge. On the marked pictures, green outlines with numbers are parts put in (the numbers match the lists), red outlines with letters are parts taken out, walls too (dashed on the refit, where they are gone), violet outlines with m1, m2 and so on are stock parts moved (on the refit, dashed where they were and solid where they are now), and blue boxes on the whole ship show where the close-ups are. Unmarked copies are linked under each refit.

**Masses are those of a game with Ad Aspera Per Ostra**, which Torchship requires. It gives every stock gas canister 230 kg empty (the game says 70 or 115). A stock ship's mass here is the game's own figure for the ship plus what those weights add to the canisters and bottles aboard; a refit's is that, less the parts taken out, plus the parts put in. That is the dry mass. The wet mass adds the reactor fuel the plant can use: helium-3 and heavy water at 30 g to 100 g, as much as the ship's tanks allow, and a peroxide generator's peroxide. Gas for the jets and the cabin is not counted.

**Regenerate** after a recipe change (on the branch, with the test parts written by `tools/torchship-tests.sh`): `GAME=<game folder> tools/variation-gallery.py {out} --page {page}{notes}`

"""


def counted(names):
    """'2 nitrogen canisters, cross coupler': each name once, with its count when more than one."""
    seen = {}
    for n in names:
        seen[n] = seen.get(n, 0) + 1
    return ["%d %ss" % (c, n) if c > 1 else n for n, c in sorted(seen.items())]


def look(world, vars_):
    """What the drawings show that a reviewer may want to check: parts on a door's end housing, and parts drawn under or
    over stock parts they do not feed."""
    housing, under, over = [], [], []
    for var in vars_:
        for r in var.added_rows() + [r for r in var.moved_rows() if r["n"]]:
            if r.get("housing"):
                housing.append("%s, part %s (%s) at %s" % (var.v["name"], r["n"], r["name"], " and ".join("%d, %d" % t for t in r["housing"])))
            for s in r["shared"]:
                q = s["q"]
                what = "%s, part %s (%s) and the %s at %s" % (var.v["name"], r["n"], r["name"], part_name(world, q.kind.name), at(q))
                if s["frame"]:
                    housing.append("%s, part %s (%s) at %s" % (var.v["name"], r["n"], r["name"], " and ".join("%d, %d" % t for t in s["frame"])))
                elif s["over"]:
                    under.append(what)
                else:
                    over.append(what)
    out = []
    if housing:
        out.append("- **Pumps on a door's end housing.** Each of these stands on the last tile of its door, clear of the opening and "
                   "of the frame beside it, where most stock lock pumps stand too: " + "; ".join(housing) + ".")
    if under:
        out.append("- **A part partly drawn under a stock part** it does not feed, so it may be hard to see or to pick in "
                   "play (untested): " + "; ".join(under) + ".")
    if over:
        out.append("- **A stock part partly covered by a part put in or moved:** " + "; ".join(over) + ".")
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


def masses(world, var):
    """The stock ship's mass and the refit's. The game's figure for the stock ship leaves out what Ad Aspera's weights add
    to its gas vessels; it is put back into both."""
    more = world.reweighed(var.base)
    return var.res.base_mass + more, var.built["fShallowMass"] + more


HE3_TANK, WATER_TANK, WATER_SHORT = 40.4 * 129.11, 40.4 * 1107.0, 4.04 * 1107.0      # kg the refuelling kiosk puts in each


def fuel(ship):
    """The reactor fuel a ship can use, kg: helium-3 and heavy water at the pellet's 30 g to 100 g, cut to the scarcer."""
    n = lambda stem: sum(it["strName"].startswith(stem) for it in ship["aItems"])
    he3 = min(n("ItmCanisterLHe02") * HE3_TANK, 0.3 * (n("ItmCanisterLH02") * WATER_TANK + n("ItmCanisterLH03") * WATER_SHORT))
    return he3 * 1.3 / 0.3


def liquids(ship):
    """What a ship's wet mass adds to its dry, kg: the reactor fuel it can use, and its peroxide."""
    return fuel(ship) + sum(float(c["Amount"]) for it in ship["aItems"] for c in it.get("aCondOverrides") or [] if c["CondName"] == "StatTsPeroxide")


def dry_wet(dry, ship):
    """'12,697 kg dry, 18,511 kg wet': wet has the reactor fuel the plant can use, and the peroxide in the tanks."""
    f = liquids(ship)
    return "%s kg dry, %s" % (num(dry), "%s kg wet" % num(dry + f) if f else "the same wet with no reactor fuel aboard")


def version():
    with open(os.path.join(sv.REPO, "Torchship", "Torchship.cs"), encoding="utf-8") as fh:
        return re.search(r'Version = "([\d.]+)"', fh.read()).group(1)


def words_for(n):
    return ("no one two three four five six seven eight nine ten eleven twelve".split() + [str(n)])[min(n, 13)]


def page(world, doc, vars_, pics, path, out_dir, game, failed, notes, notes_path):
    d = os.path.dirname(os.path.abspath(path))
    reg = sv.json.load(open(sv.REGISTER, encoding="utf-8"))
    labels, hulls = reg["lists"], {h["template"]: h for h in reg["hulls"]}
    count = words_for(len(vars_))
    checks = "every check passes" if not failed else "%d of its checks fail (the tool lists them)" % failed
    review = ""
    if notes.get("date"):
        review = (" The layouts follow the author's review of %s, quoted under each refit. The author's words are decisions; everything "
                  "listed as filled in is a proposal, still to be looked at." % notes["date"])
    L = [INTRO.format(game=game, version=version(), out=out_dir, page=path, count=count, checks=checks, review=review, notes=" --notes " + notes_path if notes_path else "")]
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
        L.append("**%s %s %s**, built %s; %s, %d by %d tiles. %s\n" % (
            ship.get("make"), ship.get("model"), ship.get("designation", "").lower(), ship.get("year"), dry_wet(ship["fShallowMass"] + world.reweighed(ship), ship),
            ship["nCols"], ship["nRows"], job[:1].upper() + job[1:]))
        L.append("Refits drawn here: " + ", ".join("[%s](%s)" % (v.v["name"], anchor(v.v["name"])) for v in mine) + ".\n")
        for var in mine:
            v, res = var.v, var.res
            L.append("### %s\n" % v["name"])
            L.append("**Who runs it and why** (the recipe's words): %s\n" % coded(v["why"]))
            if var.notes.get("said"):
                L.append("**The author's review,** %s:\n" % notes["date"])
                L.append("> %s\n" % var.notes["said"])
            if var.notes.get("note"):
                L.append(var.notes["note"] + "\n")
            for key, title in (("filled", "Filled in where the review leaves a choice (proposals)"), ("short", "Not exactly as asked")):
                if var.notes.get(key):
                    L.append("**%s:**\n" % title)
                    L.append("\n".join("- " + t for t in var.notes[key]) + "\n")
            plain = []
            for label, a, files in pics[v["name"]]:
                if a:
                    rooms = []
                    for p, ship, grid in [(p, var.built, var.grid) for p in list(var.added) + var.shown] + [(p, var.base, var.before) for p in list(var.gone) + [q.was for q in var.shown]]:
                        if sr.footprint(p) & {(x, y) for x in range(a[0], a[2] + 1) for y in range(a[1], a[3] + 1)}:
                            r = room_name(world, ship, grid.room(p.x, p.y))
                            if r not in rooms and r != "hull":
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
            if var.moved:
                L.append("**Moved** (violet marks; the same stock part, with its settings and contents):\n")
                for r in var.moved_rows():
                    L.append("- %s%s (%s). %s `%s`" % ("**%s.** " % r["n"] if r["n"] else "", r["name"][:1].upper() + r["name"][1:], r["size"], r["text"], r["code"]))
                L.append("")
            for q, e in var.sets:
                L.append("- **s.** The stock %s at %s is set: %s." % (part_name(world, q.kind.name), at(q), ", ".join("%s %g" % kv for kv in (e.get("conds") or {}).items())))
            L.append("**Figures** (worked out by the tool, as the mod would; placeholders until tuned):\n")
            b0, b1 = masses(world, var)
            L.append("- **Mass:** stock %s; refitted %s (%s kg, %s of the dry mass)." % (dry_wet(b0, var.base), dry_wet(b1, var.built), num(b1 - b0, True), pct(b1, b0)))
            L.append("- **Room value:** %s stock, %s refitted (%s, %s). A broker's asking price is ten times the rooms' value times its own markup, so it moves by the same share (read in the game's code)." % (
                num(res.value0), num(res.value1), num(res.value1 - res.value0, True), pct(res.value1, res.value0)))
            for g, (a, bb) in var.gas_change().items():
                L.append("- **%s carried by the changed parts:** %s kg put in, %s taken out%s." % (
                    GASES.get(g, g)[:1].upper() + GASES.get(g, g)[1:], num(bb), ("%s kg" % num(a)) if a else "none",
                    (", %.1f times as much" % (bb / a)) if a else ""))
            L += var.heat_rows()
            for key, label in (("sold", "Sold"), ("flown", "Flown"), ("wrecks", "Wrecked")):
                for q in var.shares(key):
                    L.append("- " + share_line(var, label, q, labels))
            for n in res.notes:
                L.append("- **Note from the tool:** %s." % coded(n))
            L.append("\n*Unmarked pictures:* " + "; ".join(plain) + ".\n")
    found = look(world, vars_)
    if found or notes.get("look"):
        L.append("## Worth a look\n")
        L.append("For review; none of it is tested in play.\n")
        L += ["- " + t for t in notes.get("look", [])] + found
        L.append("")
    L.append("## All %s compared\n" % count)
    L.append("Room value and mass against the stock ship; shares are of the stock ship's chance in each list.\n")
    L.append("| Refit | Stock ship | Job | Put in | Taken out | Moved | Dry mass, kg | Wet mass, kg | Against stock | Room value | Sold | Flown | Wrecked |")
    L.append("|---|---|---|---|---|---|---|---|---|---|---|---|---|")
    for var in vars_:
        v, res = var.v, var.res
        b0, b1 = masses(world, var)
        short = lambda key: ", ".join("%.0f%% %s" % (q["share"] * 100, LISTS.get(q["list"], coded(q["list"]))) for q in v.get(key, [])) or "none"
        names = lambda ps: ", ".join(counted([part_name(world, p.kind.name.strip()) for p in ps]))
        L.append("| [%s](%s) | %s | %s | %s | %s | %s | %s | %s | %s kg (%s) | %s | %s | %s | %s |" % (
            v["name"], anchor(v["name"]), v["base"], v.get("job", ""), names(var.added),
            names(var.gone) or "none", names(var.shown) or "none",
            num(b1), num(b1 + liquids(var.built)), num(b1 - b0, True), pct(b1, b0),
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
    ap.add_argument("--notes", help="what a review said of the refits, for the page (JSON, see above)")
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
    notes = sv.json.load(open(o.notes, encoding="utf-8")) if o.notes else {}
    vars_, pics, failed = [], {}, 0
    for v in chosen:
        var = Variation(world, v, doc, notes.get("refits", {}).get(v["name"], {}))
        failed += len(var.res.fails)
        pics[v["name"]] = draw(var, o.out)
        vars_.append(var)
        print("  %d close-up%s; %s" % (len(var.areas), "" if len(var.areas) == 1 else "s", ", ".join(os.path.basename(f) for _, _, fs in pics[v["name"]] for k, f in fs.items() if not k[1])))
    if o.page:
        page(world, doc, vars_, pics, o.page, o.out, o.game_version, failed, notes, o.notes)
    if failed:
        die("%d checks failed (above); the pictures are drawn all the same" % failed)


if __name__ == "__main__":
    main()
