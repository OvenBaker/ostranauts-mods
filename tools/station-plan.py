#!/usr/bin/env python3
"""A station of ours, from a readable plan to the game's ship file, checked by the game's own rules and drawn.

  station-plan.py build PLAN -o FILE [--deck FILE]
                                                writes the ship file, and the open deck's
  station-plan.py check PLAN                    builds it and checks it: every part placed as the game places it, rooms closed, reach, air,
                                                power, light, the pallet floor's room, and every stock ship at the berth
  station-plan.py picture PLAN --ship NAME -o PNG [--scale N]
                                                draws it with that stock ship docked, from the game's own pictures

The plan is text: a legend, a map, the conduits under the floor, the parts and the zones. Needs GAME (or --game): the Ostranauts folder.
Everything of the game's is read at run time and nothing of it is kept here. The checks are tools/ship-variations.py's, which say
themselves what they read in the game's code.
"""
import argparse, collections, importlib.util, json, math, os, re, sys, uuid

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)
_s = importlib.util.spec_from_file_location("ship_variations", os.path.join(HERE, "ship-variations.py"))
sv = importlib.util.module_from_spec(_s)
_s.loader.exec_module(sv)
sr = sv.sr
SPACE = uuid.UUID("6d1c4b1e-1f0b-4c57-9c0c-0d1a7a5e0001")     # for ids that stay the same from build to build
STAND_INS = os.path.join(REPO, "out", "station-plan", "stand-ins")


def die(msg):
    sys.exit("station-plan: " + msg)


def pair(s):
    return [float(v) for v in s.split(",")]


def read(path):
    """The plan: {"head": {}, "legend": {char: [layer, part]}, "map": [rows], "conduits": [[x0, y0, x1, y1]], "parts": [...], "zones": [...]}."""
    plan = {"head": {}, "legend": {}, "map": [], "conduits": [], "parts": [], "zones": [], "labels": [], "under": {}, "path": path}
    at = "head"
    for n, raw in enumerate(open(path, encoding="utf-8").read().split("\n"), 1):
        m = re.match(r"\[(\w+)\]$", raw)
        if m:
            at = m.group(1)
            continue
        if at == "map":
            if raw.startswith("# ") or (not raw.strip() and plan["map"] and sum(1 for r in plan["map"] if r.strip()) > 20):
                at = "none"
            else:
                plan["map"].append(raw.rstrip())
            continue
        if not raw.strip() or (raw.startswith("# ") and at != "legend"):
            continue
        w = raw.split()
        try:
            if at == "head":
                plan["head"][w[0]] = " ".join(w[1:])
            elif at == "legend":
                plan["legend"][w[0]] = w[1:3]
                plan["under"].update({w[0]: w[4]} if w[3:4] == ["on"] else {})
            elif at == "conduits":
                a, b = pair(w[0]), pair(w[2])
                plan["conduits"].append([int(v) for v in a + b])
            elif at == "parts":
                x, y = pair(w[1])
                ways = dict(q.split("=", 1) for q in w[3:] if "=" in q)
                plan["parts"].append({"name": w[0], "x": x, "y": y, "turn": int(w[2]), "id": ways.get("id"), "from": ways.get("from"), "line": n,
                                      "what": " ".join(q for q in w[3:] if "=" not in q)})
            elif at == "zones":
                q = raw.split("|")
                plan["zones"].append({"name": q[0].strip(), "for": q[1].strip(), "holds": q[2].split(), "rects": [[int(v) for v in r.split(",")] for r in q[3].split()]})
            elif at == "labels":
                q = [v.strip() for v in raw.split("|")]
                plan["labels"].append((q[0], float(q[1]), pair(q[2]), q[3]))
        except (ValueError, IndexError):
            die("%s line %d is not understood: %s" % (path, n, raw))
    return plan


DECK = """# %s's open deck, made by tools/station-plan.py from %s: change the plan, not this.
# One character is one tile, counted as the plan counts them. The game (Torch/Game/DrydockDeck.cs) makes one picture of it from its own
# floor plates, which are named here and not kept here.

class %s
%s# The corridor out to the berth: its middle column, its first row, and how many rows.
bridge %d %d %d

%s# Lettering, by the middle of it: before each suit lock's outer door, and along the lane toward the berth.
%s

# Its top left tile, then the deck.
map %d %d
%s
"""
PLATES = """# The plates: plain deck, the hazard edge toward space, the approach lane and its two yellow edges ("turned" is half a turn).
plate ~ tiles/FloorGrate10/ItmFloorGrate10Db
plate / tiles/FloorGrate10/ItmFloorGrate10A
plate = tiles/FloorGrate10/ItmFloorGrate10B06
plate [ tiles/FloorGrate10/ItmFloorGrate10I
plate ] tiles/FloorGrate10/ItmFloorGrate10I turned
# A deck lamp, on a plate of that kind.
lamp o ~ lights/ItmLitCeiling_Core

"""
# On the ground: the dark slabs of the port's own pad with its lattice corners and its tie-down plates, which have the slabs' relief.
PAD = """# The plates: the port's own dark slabs, its lattice corner and tie-down plates, a line round the edge, the approach lane and its two yellow edges
# ("turned" is half a turn). A full stop is bare ground.
plate ~ tiles/FloorGrate01/ItmFloorGrate01
plate x tiles/FloorGrate01/ItmFloorGrate01E relief tiles/FloorGrate01/ItmFloorGrate01n
plate c tiles/FloorGrate01/ItmFloorGrate01C relief tiles/FloorGrate01/ItmFloorGrate01n
plate / tiles/FloorGrate10/ItmFloorGrate10A
plate = tiles/FloorGrate10/ItmFloorGrate10B06
plate [ tiles/FloorGrate10/ItmFloorGrate10I
plate ] tiles/FloorGrate10/ItmFloorGrate10I turned
# A pad lamp, on a plate of that kind.
lamp o ~ lights/ItmLitCeiling_Core

"""
PADLAMPS = (10, 28), 14
LAMPS = (10, 28, 46), 14                                  # how far to each side of the lane they stand, and how many rows apart


def deck_text(plan):
    """The deck's file from the plan's class, size and corridor: hazard edge where there is no building beside it, the lane out from the
    berth, and the lamps."""
    h, parts = plan["head"], plan["parts"]
    wide, deep = [int(v) for v in pair(h["size"])]
    dock = next(q for q in parts if q["name"].startswith("ItmDockSys"))
    outer = [q for q in parts if q["name"].startswith("ItmDoor") and "outer" in q["what"]]
    top = int(min(q["y"] for q in parts if q["name"].startswith("ItmDoor") and "inner" in q["what"]))       # the row of the hall's outer wall
    mid, long = int(dock["x"]), int(h["corridor"])
    first, left, last = int(dock["y"] - 0.5) - long, mid - wide // 2, int(dock["y"] - 0.5) + deep
    wall = [c for c, ch in enumerate(plan["map"][top]) if ch != " "]
    rows = []
    for r in range(top, last + 1):
        row = ""
        for c in range(left, left + wide):
            off = abs(c - mid)
            if "ground" in h:
                row += pad(off, r, wide // 2, top, first + long, last, c < mid, c > mid)
                continue
            if off > wide // 2 - 2 or r > last - 2 or (r < top + 2 and not wall[0] <= c <= wall[-1]):
                row += "/"
            elif r > first + long and off <= 4:
                row += "[" if c == mid - 4 else "]" if c == mid + 4 else "="
            else:
                row += "o" if off in LAMPS[0] and r >= top + 10 and (r - top - 10) % LAMPS[1] == 0 else "~"
        rows.append(row)
    signs = ["sign ItmLabelAirlock01 %g %g" % (q["x"], q["y"] + 3) for q in outer] + ["sign ItmLabelArrow01 %d %d" % (mid, r) for r in range(first + long + 9, last - 4, 12)]
    ground = "# The planet's ground, laid under the deck and all round it: the game's own picture, and how many tiles it is wide.\nground %s\n" % h["ground"] if "ground" in h else ""
    return DECK % (h["public"], os.path.relpath(plan["path"], REPO), h["class"], ground, mid, first, long, PAD if ground else PLATES, "\n".join(signs), left, top, "\n".join(rows))


def pad(off, r, half, top, out, last, port, starboard):
    """One tile of a pad on the ground: so far from the middle, on this row; out is the row the berth is on. Round the building and in the corners the ground is bare."""
    if r < top + 5:
        return "."
    side, end = half - off, min(r - top - 5, last - r)                    # tiles from its long edges, and from the nearer of its ends
    if side + end < 6:
        return "."
    if side + end < 8 or side < 1 or end < 1:
        return "x" if side + end < 8 else "/"
    if r > out and off <= 4:
        return "[" if off == 4 and port else "]" if off == 4 else "="
    if off in PADLAMPS[0] and (r - top - 10) % PADLAMPS[1] == 0:
        return "o"
    return "c" if off % 9 == 6 and (r - top) % 9 == 8 else "~"


class Deck:
    """The open deck, from the text the mod reads (Torch/DeckModel.cs says the same in the mod's words). A picture and lamps, not parts:
    it is no part of the ship file."""

    def __init__(self, text):
        self.plates, self.signs, self.rows, self.ground, rows = {}, [], [], None, False
        for raw in text.split("\n"):
            w = raw.split()
            if rows:
                if raw:
                    self.rows.append(raw)
            elif not w or w[0] == "#":
                continue
            elif w[0] == "map":
                rows, self.left, self.top = True, int(w[1]), int(w[2])
            elif w[0] == "plate":
                self.plates[w[1]] = (w[2], None, w[3:] == ["turned"], w[4] if w[3:4] == ["relief"] else w[2] + "n")
            elif w[0] == "lamp":
                self.plates[w[1]] = (self.plates[w[2]][0], w[3], False, self.plates[w[2]][3])
            elif w[0] == "class":
                self.kind = w[1]
            elif w[0] == "ground":
                self.ground = (w[1], int(w[2]))
            elif w[0] == "bridge":
                self.bridge = [int(v) for v in w[1:]]
            elif w[0] == "sign":
                self.signs.append((w[1], float(w[2]), float(w[3])))
        self.wide, self.high = len(self.rows[0]), len(self.rows)
        self.lamps = [(self.left + c, self.top + r) for r, row in enumerate(self.rows) for c, ch in enumerate(row) if ch != "." and self.plates[ch][1]]
        self.tiles = {(self.left + c, self.top + r) for r in range(self.high) for c in range(self.wide)}
        c, r, n = self.bridge
        self.sections = [(c, r + 1.5 + 4 * i) for i in range(n // 4)]
        self.inside = [self.sections[0], self.sections[-1]]           # the corridor's own two lamps
        self.middle = (self.left + (self.wide - 1) / 2, self.top + (self.high - 1) / 2)

    def draw(self, png, norm):
        """The deck's picture, or its relief, from the game's own; png gives one of those."""
        from PIL import Image, ImageChops
        img, art = Image.new("RGBA", (self.wide * 16, self.high * 16)), {}
        for r, row in enumerate(self.rows):
            for c, ch in enumerate(row):
                if ch == ".":
                    continue
                name, over, turned, relief = self.plates[ch]
                if ch not in art:
                    a = png(relief if norm else name)
                    if turned:
                        a = a.rotate(180)
                        if norm:
                            q = a.split()
                            a = Image.merge("RGBA", (ImageChops.invert(q[0]), ImageChops.invert(q[1]), q[2], q[3]))
                    if over and not norm:
                        a = Image.alpha_composite(a, png(over))
                    art[ch] = a
                img.paste(art[ch], (c * 16, r * 16))
        for name, x, y in [] if norm else self.signs:
            a = png(name)
            img.alpha_composite(a, (round((x - self.left + 0.5) * 16 - a.width / 2), round((y - self.top + 0.5) * 16 - a.height / 2)))
        return img


class Station:
    """The plan laid out as the game's ship file has it."""

    def __init__(self, world, plan):
        self.w, self.plan, self.faults = world, plan, []
        h = plan["head"]
        self.left, self.top = [int(v) for v in pair(h["topleft"])]
        rows = plan["map"]
        self.nr = len(rows)
        items, at = [], {}
        parts = [q for q in plan["parts"]]
        cover, way = set(), set()
        for q in parts:                                       # a door or a docking system stands in the wall's place, on floor where one walks
            p = self.place(q["name"], q["x"], q["y"], q["turn"])
            if p is None:
                self.faults.append("line %d: there is no part called %s" % (q["line"], q["name"]))
                continue
            marks = world.starting(q["name"])
            q["placed"] = p
            if "IsPortal" in marks and "IsDockSys" not in marks:
                cover |= {self.tile(t) for t in sr.footprint(p)}
                way |= {self.tile((x, y)) for x, y, loot in p.tiles if world.data.loot_conds(loot, {}).get("IsPortal", 0) > 0}
            if "IsDockSys" in marks:
                self.dock = q
        reach = [max(self.tile(t)[i] for q in parts if "placed" in q for t in sr.footprint(q["placed"])) for i in (0, 1)]
        self.nc = max(max(len(r) for r in rows) - 1, reach[0]) + 2
        self.nr = max(max(n for n, r in enumerate(rows) if r.strip()), reach[1]) + 2
        first = next(c for c, (layer, _) in plan["legend"].items() if layer == "floor")
        walls = []
        for r, row in enumerate(rows):
            for c, ch in enumerate(row):
                if ch == " ":
                    continue
                if ch not in plan["legend"]:
                    die("the map has %r at %d,%d and the legend does not" % (ch, c, r))
                layer, name = plan["legend"][ch]
                if (c, r) in cover:
                    if (c, r) in way or layer == "floor":                 # a floor drawn under a door is that floor, its two ends included
                        items.append((name if layer == "floor" else plan["legend"][first][1], c, r, 0))
                    walls.append((c, r))
                elif layer == "wall":
                    items += [(n, c, r, 0) for n in [plan["under"].get(ch), name] if n]
                    walls.append((c, r))
                else:
                    items.append((name, c, r, 0))
                at[(c, r)] = ch
        runs = {t for t in walls if not plan["legend"][at[t]][1].startswith("ItmTsBridge")}      # none in the corridor: its walls have no picture to run under
        for x0, y0, x1, y1 in plan["conduits"]:
            runs |= {(x, y) for x in range(min(x0, x1), max(x0, x1) + 1) for y in range(min(y0, y1), max(y0, y1) + 1)}
        items += [("ItmConduit01", c, r, 0) for c, r in sorted(runs, key=lambda t: (t[1], t[0]))]
        self.map_at, self.names = at, {q["id"]: self.id("part", q["id"]) for q in parts if q["id"]}
        out = []
        for n, (name, c, r, turn) in enumerate(items):
            out.append(self.item(name, c, r, turn, self.id(name, c, r)))
        for q in parts:
            if "placed" not in q:
                continue
            it = self.item(q["name"], q["x"], q["y"], q["turn"], self.names[q["id"]] if q["id"] else self.id(q["name"], q["x"], q["y"]))
            if q["from"]:
                if q["from"] not in self.names:
                    die("line %d: nothing is called %s" % (q["line"], q["from"]))
                it["aGPMSettings"] = [{"strName": "Panel A", "dictGUIPropMap": self.panel(q["name"], self.names[q["from"]])}]
            q["item"] = it
            out.append(it)
        self.deck = Deck(deck_text(plan)) if "deck" in h else None
        self.ship = self.file(h, out)

    def id(self, *what):
        return str(uuid.uuid5(SPACE, self.plan["head"]["name"] + "|" + "|".join(str(v) for v in what)))

    def place(self, name, c, r, turn):
        return sr.place(self.w.data, name, self.left + c, self.top - r, turn)

    def tile(self, t):
        return (t[0] - self.left, self.top - t[1])

    def sealed(self, t):
        """Whether a tile is in one of the station's closed rooms."""
        if not self.grid.in_grid(*t):
            return False
        i = self.grid.index(*t)
        return any(i in r["tiles"] for r in self.rooms if not r["void"])

    def item(self, name, c, r, turn, i):
        return {"strName": name, "fX": float(self.left + c), "fY": float(self.top - r), "fRotation": float(turn), "strID": i}

    def panel(self, name, sensor):
        """A pump's own panel settings, as the game's data has them, listening to an alarm."""
        co = self.w.co(name)
        maps = co.get("mapGUIPropMaps") or []
        over = self.w.data.t["cooverlays"].get(name) or {}
        maps = over.get("mapGUIPropMaps") or maps
        name = dict(zip(maps[::2], maps[1::2])).get("Panel A")
        got = dict(props(self.w).get(name) or {})
        got["strInput01"] = sensor
        return [v for k in got for v in (k, got[k])]

    def file(self, h, items):
        ship = {
            "strName": h["name"], "strRegID": h["regid"], "nCurrentWaypoint": -1, "fTimeEngaged": 0.0, "fWearManeuver": 0.0, "fWearAccrued": 0.0,
            "aItems": items, "vShipPos": {"x": float(self.left), "y": float(self.top)},
            "objSS": {"boPORShip": "Sol", "vPosx": 0.0, "vPosy": 0.0, "bIsBO": False, "bIsRegion": False, "bIsNoFees": False, "bGrounded": "ground" in h, "size": 2 * max(self.nc, self.nr)},
            "aRooms": [], "aZones": [], "DMGStatus": 0, "strParallax": h.get("parallax"), "make": "n/a", "model": "n/a", "year": h["year"], "origin": h.get("origin", ""),
            "description": h.get("about", ""), "designation": h.get("designation", ""), "publicName": h.get("public", ""),
            "dimensions": "%.2fm x %.2fm" % (self.nc * 0.32, self.nr * 0.32),
            "aDockingPorts": [q["item"]["strID"] for q in self.plan["parts"] if q["name"].startswith("ItmDockSys")],
            "nO2PumpCount": sum(1 for i in items if i["strName"].startswith("ItmAirPump")) // 2, "nConstructionProgress": 100, "nRows": self.nr, "nCols": self.nc,
        }
        self.ship = ship
        self.grid = sv.Grid(self.w, ship)
        self.rooms = self.grid.rooms()
        for n, r in enumerate(self.rooms):
            c, q = min(r["tiles"]) % self.nc, min(r["tiles"]) // self.nc
            i = self.id("room", c, q)
            items.append(self.item("Compartment", c, q, 0, i))
            ship["aRooms"].append({"strID": i, "bVoid": r["void"], "aTiles": r["tiles"], "roomSpec": r["kind"], "roomValue": 0.0})
        for z in self.plan["zones"]:
            tiles = sorted({r * self.nc + c for c0, r0, c1, r1 in z["rects"] for c in range(c0, c1 + 1) for r in range(r0, r1 + 1)})
            ship["aZones"].append({"strName": z["name"], "strRegID": ship["strRegID"], "bTriggerOnOwner": False, "aTiles": tiles, "aTileConds": ["IsZoneBarter"],
                                   "categoryConds": [c for c in z["holds"] if c != "-"], "strTargetPSpec": z["for"], "zoneColor": {"r": 0.2, "g": 0.6, "b": 0.9, "a": 0.4}})
        return ship


_props = {}


def props(world):
    if not _props:
        folder = os.path.join(world.sa, "data", "guipropmaps")
        for f in sorted(os.listdir(folder)):
            for e in sr.Data._json(os.path.join(folder, f)):
                v = e.get("dictGUIPropMap") or []
                _props[e["strName"]] = dict(zip(v[::2], v[1::2])) if isinstance(v, list) else v
    return _props


# ---------------------------------------------------------------- the berth

SMALL_TOO = ("ItmDockSys", "ItmDoor", "ItmStationNav", "ItmRCS", "ItmHeavyLift", "ItmShipWeapon")


def quarter(items, times):
    """A ship's parts turned clockwise about 0,0."""
    out = []
    for it in items:
        x, y, a = it.get("fX", 0), it.get("fY", 0), it.get("fRotation", 0) or 0
        for _ in range(times):
            x, y, a = y, -x, a - 90
        out.append(dict(it, fX=x, fY=y, fRotation=a % 360))
    return out


def overlay(world, placed):
    """GridUtils.CanOverlay's picture of a ship: what its parts fill (small ones only their own tile), and a blank ring round each."""
    g = {}
    for p in placed:
        if p.kind.system:
            continue
        dock = p.kind.name.startswith("ItmDockSys") and "IsInstalled" in p.kind.conds
        cells = sr.footprint(p) if p.kind.name.startswith(SMALL_TOO) else {(math.floor(p.x), math.ceil(p.y))}
        for x, y in cells:
            if g.get((x, y)) in (None, "blank"):
                g[(x, y)] = "dock" if dock else "part"
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    g.setdefault((x + dx, y + dy), "blank")
    return g


def ports(world, placed):
    """A ship's docking systems: where DockB is (the middle of the pair of them once docked) and the way it faces, by the parts' own points."""
    out = []
    for p in placed:
        if not p.kind.name.startswith("ItmDockSys") or "IsInstalled" not in p.kind.conds:
            continue
        at = {}
        for s in p.kind.co.get("mapPoints") or []:
            n, x, y = s.split(",")
            vx, vy = sr.turn(float(x) / 16, float(y) / 16, p.angle)
            at[n] = (p.x + vx, p.y + vy)
        if "DockA" in at and "DockB" in at:
            a, b = at["DockA"], at["DockB"]
            out.append({"a": a, "b": b, "d": (int(round(b[0] - a[0])), int(round(b[1] - a[1]))), "p": p})
    return out


def docked(world, s, ship, out=0):
    """The ship's parts as they stand at the station's berth, port to port or so many tiles further out, with what clashes. The best of its ports, or None if it has none."""
    ours = overlay(world, s.grid.placed)
    mine = ports(world, s.grid.placed)[0]
    best = None
    items = [it for it in ship["aItems"] if sv.top_level(it)]
    for n in range(len(ports(world, [q for q in (sr.place(world.data, i["strName"], i.get("fX", 0), i.get("fY", 0), i.get("fRotation", 0), k, i) for k, i in enumerate(items)) if q]))):
        for t in range(4):
            turned = quarter(items, t)
            placed = [q for q in (sr.place(world.data, i["strName"], i["fX"], i["fY"], i["fRotation"], k, i) for k, i in enumerate(turned)) if q]
            theirs = ports(world, placed)[n]
            if theirs["d"] == (-mine["d"][0], -mine["d"][1]):
                break
        else:
            continue
        dx, dy = int(round(mine["b"][0] - theirs["a"][0])), int(round(mine["b"][1] - theirs["a"][1]))
        dx, dy = dx + mine["d"][0] * out, dy + mine["d"][1] * out
        clash = []
        for (x, y), v in overlay(world, placed).items():
            u = ours.get((x + dx, y + dy))
            if u is None or (u == "blank" and v != "part") or (u == "dock" and v == "blank"):
                continue
            clash.append((x + dx, y + dy))
        got = {"items": [dict(i, fX=i["fX"] + dx, fY=i["fY"] + dy) for i in turned], "clash": clash, "port": n}
        if best is None or len(clash) < len(best["clash"]):
            best = got
    return best


def outline(world, s, items):
    """Crew in suits from the nearer suit lock: the tiles beside the docked ship's hull, and those of them they can walk to. In weightlessness a
    bare tile of a ship's own grid is walked as decking is (Tile.IsEvaTileWithGravitation); a grid is the hull and one tile round it."""
    placed = [q for q in (sr.place(world.data, i["strName"], i["fX"], i["fY"], i["fRotation"], k, i) for k, i in enumerate(items)) if q and not q.kind.system]
    conds = {}
    hull = set()
    for p in placed:
        hull |= sr.footprint(p)
    for p in placed + s.grid.placed:
        for x, y, loot in p.tiles:
            c = conds.setdefault((x, y), {})
            for k, v in world.data.loot_conds(loot, {}).items():
                c[k] = c.get(k, 0) + v
    xs, ys = [x for x, _ in hull], [y for _, y in hull]
    box = (min(xs) - 1, min(ys) - 1, max(xs) + 1, max(ys) + 1)
    g = s.grid

    def walk(t):
        if not (g.in_grid(*t) or (box[0] <= t[0] <= box[2] and box[1] <= t[1] <= box[3])):
            return False
        c = conds.get(t, {})
        if c.get("IsWall", 0) > 0 and not c.get("IsPortal", 0) > 0:
            return False
        return not (c.get("IsObstruction", 0) > 0 and c.get("IsFixture", 0) > 0)
    space, todo = set(), [(box[0], box[3])]               # outside the hull: from a corner of its grid
    while todo:
        x, y = todo.pop()
        if (x, y) in space or (x, y) in hull or not (box[0] <= x <= box[2] and box[1] <= y <= box[3]):
            continue
        space.add((x, y))
        todo += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    door = sr.footprint(s.dock["placed"])                    # the tiles between the two docking systems are the doorway itself
    beside = {t for t in space if t not in door and any((t[0] + a, t[1] + b) in hull for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))) and walk(t)}
    starts = [(s.left + int(q["x"]), s.top - int(q["y"]) - 1) for q in s.plan["parts"] if q["name"].startswith("ItmDoor") and "outer" in q["what"]]
    steps, line = {t: 0 for t in starts}, collections.deque(starts)
    while line:
        x, y = line.popleft()
        for t in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if t not in steps and t not in hull and walk(t) and not s.sealed(t):
                steps[t] = steps[(x, y)] + 1
                line.append(t)
    return beside, steps, hull


def every_ship(world):
    folder = os.path.join(world.sa, "data", "ships")
    for f in sorted(os.listdir(folder)):
        if not f.endswith(".json") or f.startswith(("Station", "OKLG", "RND", "Port", "Rock", "Ast", "_", "Mooring")) or "Derelict" in f:
            continue
        for j in sr.Data._json(os.path.join(folder, f)):
            if isinstance(j, dict) and j.get("aItems") and j.get("aDockingPorts"):
                yield f[:-5], j


# ---------------------------------------------------------------- the checks

def in_bed(g, walk, p):
    """A bunk's use point is in its middle, two tiles from anyone beside it: the reach the game gives its sleepers (SeekSleepSimple, fTargetPointRange 2)."""
    x, y = [(x, y) for n, x, y in g.points(p) if n == "use"][0] if p.kind.name.startswith("ItmBed") else (1e9, 1e9)
    return any((t[0] - x) ** 2 + (t[1] - y) ** 2 <= 2.01 ** 2 for t in walk)


def check(world, s):
    bad, said = list(s.faults), []
    g = s.grid
    spot = lambda t: "%d,%d" % s.tile(t)
    here = lambda p: "%s at %g,%g" % ((p.kind.name,) + s.tile((p.x, p.y)))
    said.append("%d by %d tiles, %d parts" % (s.nc, s.nr, len(g.placed)))
    order = [p for p in g.placed]                         # built up as a crew would: floors, walls, conduits, then the parts in the plan's order
    for p in order:
        g.take(p)
    for p in order:
        why = g.fit(p)
        g.put(p)
        if why:
            bad.append("%s does not fit: %s" % (here(p), "; ".join(re.sub(r"(-?\d+),(-?\d+)", lambda m: "%d,%d" % s.tile((int(m.group(1)), int(m.group(2)))), v) for v in why[:4])))
    said.append("rooms: " + ", ".join("%s of %d tiles%s" % (r["kind"], len(r["tiles"]), " (open to space)" if r["void"] else "") for r in s.rooms))
    where = {t: r for r in s.rooms for t in r["tiles"]}
    for (c, r), ch in s.map_at.items():
        room = where.get(r * s.nc + c)
        if s.plan["legend"][ch][0] == "floor" and room and room["void"]:
            bad.append("the floor at %d,%d is open to space" % (c, r))
    # A thermostat reads the room it hangs in and no other. One in a colder room keeps a heater going until its own room is an oven, and the canisters in it burst.
    inside = lambda q: {id(where.get(int(t[1] * -1 + s.top) * s.nc + int(t[0] - s.left))) for t in sr.footprint(q["placed"]) if (int(t[1] * -1 + s.top) * s.nc + int(t[0] - s.left)) in where}
    for q in s.plan["parts"]:
        if q["name"].startswith("ItmHeater") and q["from"]:
            sensor = next(o for o in s.plan["parts"] if o["id"] == q["from"])
            if not inside(q) & inside(sensor):
                bad.append("%s listens to a thermostat in another room, and would not stop when its own is hot" % here(q["placed"]))
    live, watts = g.powered(), 0.0
    for p in g.placed:
        marks, points = world.starting(p.kind.name), g.power_points(p)
        if "IsPowerGen" in marks:
            continue
        if p.kind.co.get("jsonPI") and points:
            watts += world.watts(p.kind.name)
            if not any(t in live for t in points):
                bad.append("%s has no power: it wants it at %s" % (here(p), " or ".join(map(spot, points))))
    said.append("power: everything that wants it is on the conduit; %.1f kW if all of it ran at once" % (watts / 1000))
    kiosk = [p for p in g.placed if p.kind.name.startswith("ItmKioskTransit")][0]      # the lift's, or the train's
    start = g.point(kiosk, "teleport")
    walk = g.reach(start)
    beside = [(start[0] + x, start[1] + y) for x in (-1, 0, 1) for y in (-1, 0, 1) if g.walkable((start[0] + x, start[1] + y))]
    if not walk and beside:
        # The point can lie between two tiles, floor and wall, as at two of the game's own ports: from the wall the game starts a walk at the nearest
        # floor (Pathfinder.GetPathToWalkableOrigin).
        walk = g.reach(beside[0])
        said.append("transit: whoever arrives stands half on the wall at %s, and walks from the floor beside it" % spot(start))
    for t in s.deck.tiles if s.deck else ():
        if not g.in_grid(s.left + t[0], s.top - t[1]):
            bad.append("the station's tiles do not reach the deck at %d,%d" % t)
            break
    if not walk:
        bad.append("whoever arrives at the transit kiosk at %s cannot walk" % spot(start))
    for q in s.plan["parts"]:
        if "item" not in q or not q["placed"].kind.co.get("mapPoints") or q["placed"].kind.name.startswith(("ItmRack", "ItmLit")):
            continue
        if not sv.reachable(g, walk, q["placed"]) and not in_bed(g, walk, q["placed"]):
            bad.append("%s cannot be reached from the transit kiosk" % here(q["placed"]))
    for p in g.placed:
        ends = g.gas_ends(p)
        if ends:
            tank = [q.kind.name for q in g.at(ends[0]) if q.kind.name.startswith("ItmRTA")]
            if not tank:
                bad.append("%s draws from %s, where there is no tank" % (here(p), spot(ends[0])))
    for z in s.ship["aZones"]:
        free = [t for t in z["aTiles"] if not any(g.has((s.left + t % s.nc, s.top - t // s.nc), c) for c in ("IsObstruction", "IsWall"))]
        said.append("zone %s: %d tiles, %d free to stand goods on" % (z["strName"], len(z["aTiles"]), len(free)))
    lamps = [(p.x, p.y, max([float(l.get("fRadius") or 6) for l in p.kind.lights])) for p in g.placed if p.kind.lights and p.kind.name.startswith("ItmLit")]
    lamps += [(s.left + c, s.top - r, 18.0) for c, r in s.deck.inside] if s.deck else []
    dark = [t for t in walk if not any(math.hypot(t[0] - x, t[1] - y) < 0.8 * r for x, y, r in lamps)]
    said.append("light: %d of the %d tiles one can walk on are further from a lamp than four fifths of its reach" % (len(dark), len(walk)))
    locks = {s.tile(t) for p in g.placed if not p.kind.system for t in sr.footprint(p)} | {s.tile((s.left + t % s.nc, s.top - t // s.nc)) for r in s.rooms if not r["void"] for t in r["tiles"]}
    far = int(s.plan["head"].get("open", 0))
    for out, name_ in [(0, "berth")] + ([(far, "open berth, %d tiles further out" % far)] if far else []):
        fits, not_, whole, cuts = [], [], 0, []
        for name, ship in every_ship(world):
            d = docked(world, s, ship, out)
            if d is None:
                continue
            if d["clash"]:
                not_.append("%s (%d tiles clash)" % (name, len(d["clash"])))
                continue
            beside, steps, hull = outline(world, s, d["items"])
            missed = [t for t in beside if t not in steps]
            fits.append((name, len(beside), len(missed), max([steps[t] for t in beside if t in steps] or [0]), len(steps)))
            if s.deck:
                stood = {s.tile(t) for t in hull}
                whole += stood <= s.deck.tiles
                cut = [t for t in s.deck.tiles - stood if t not in locks and (s.left + t[0], s.top - t[1]) not in steps]
                if cut:
                    cuts.append("%s (%d)" % (name, len(cut)))
                # from the locks to her own airlock over the open deck: the tile in front of it, in line with the berth
                port = ports(world, g.placed)[0]
                front = (math.floor(port["b"][0] + port["d"][0] * (out - 1) + 0.5), math.ceil(port["b"][1] + port["d"][1] * (out - 1) - 0.5))
                if out and front not in steps:
                    bad.append("%s in the open berth: nobody can walk to her airlock, at %s" % (name, spot(front)))
        said.append("%s: %d stock ships fit; %d do not%s" % (name_, len(fits), len(not_), ": " + ", ".join(not_) if not_ else ""))
        said.append("  outside: at %d of those every tile beside the hull can be walked to from a suit lock; the longest walk is %d tiles (%s), the most tiles searched %d (%s)" % (
            sum(1 for f in fits if not f[2]), max(f[3] for f in fits), max(fits, key=lambda f: f[3])[0], max(f[4] for f in fits), max(fits, key=lambda f: f[4])[0]))
        if s.deck:
            said.append("  deck: %s, %d by %d tiles from %d,%d, %d lamps; %d of those ships lie wholly on it, the rest reach over its edges" % (s.deck.kind, s.deck.wide, s.deck.high, s.deck.left, s.deck.top, len(s.deck.lamps), whole))
            said.append("  every tile of it a ship there does not cover can be walked to from a suit lock%s" % (", but for these, shut in by the ship herself: " + ", ".join(cuts) if cuts else ""))
        for f in fits:
            if f[2]:
                said.append("  %s: %d of %d tiles beside the hull not reached" % (f[0], f[2], f[1]))
    return bad, said


# ---------------------------------------------------------------- parts of ours not yet made, and the picture

SPACER = ("ItmAsEvaLocker01", "ItmRack1x201"), ("ItmAsToolRack01", "ItmStorageBin3x101")      # Able Spacer's, and what it makes them from


def stand_ins(game):
    """Our counters, the bay's racking and the deck's pieces, and Able Spacer's suit locker and tool rack, as the game would have them (the mods make
    them at load), for the checks and the picture. A game without Able Spacer leaves those two out.
    Written under out/, never kept."""
    from PIL import Image
    data = sr.Data(game, [])
    for d in ("data/items", "data/cooverlays", "data/condowners", "images"):
        os.makedirs(os.path.join(STAND_INS, d), exist_ok=True)
    overlays = []
    for n in ("ItmTsKioskHull", "ItmTsKioskRefit"):      # the Mars yard's, which have no sign of their own yet: the game's own supply counter's
        overlays.append({"strName": n, "strCOBase": "ItmKioskSupplies01"})
    for n in ("ItmTsKioskTitanYards", "ItmTsKioskLangdonPhillips", "ItmTsDeliveryBay", "ItmTsDeliveryBayn", "ItmTsBridge", "ItmTsBridgen"):
        Image.open(os.path.join(REPO, "Torchship", "res", n + ".png")).save(os.path.join(STAND_INS, "images", n + ".png"))
        if "Kiosk" in n:
            overlays.append({"strName": n, "strCOBase": "ItmKioskSupplies01", "strImg": n, "strImgNorm": "ItmKioskFurnishings01n"})
    json.dump(overlays, open(os.path.join(STAND_INS, "data/cooverlays/ours.json"), "w"))
    wide, deep = 5, 6
    ring = lambda loot: ["Blank" if c in (0, wide + 1) or r in (0, deep + 1) else loot for r in range(deep + 2) for c in range(wide + 2)]
    item = dict(strName="ItmTsDeliveryBay", strImg="ItmTsDeliveryBay", strImgNorm="ItmTsDeliveryBayn", fZScale=0.5, nCols=wide,
                aSocketAdds=["TILFixtureAdds"] * wide * deep, aSocketReqs=ring("TILFloor"), aSocketForbids=ring("TILObstruction"))
    spacer = [dict(data.t["items"][like], strName=n, strImg=n, strImgNorm=n + "n", strImgDamaged=None) for n, like in SPACER]
    for n, _ in SPACER:
        for q in (n, n + "n"):
            Image.open(os.path.join(REPO, "AbleSpacer", "res", q + ".png")).save(os.path.join(STAND_INS, "images", q + ".png"))
    rack = spacer[1]                                      # it stands like a rack (AbleSpacer.cs, ToolRack.Stand): a fixture, with clear floor before it
    rack["aSocketAdds"] = rack["aSocketAdds"][:3] + ["TILFixtureAdds"] * 3
    rack["aSocketForbids"] = rack["aSocketForbids"][:16] + ["TILObstruction"] * 3 + ["Blank"]
    rack["aSocketReqs"] = rack["aSocketReqs"][:16] + ["TILFloor"] * 3 + ["Blank"]
    blank = data.t["items"]["Blank"]
    lamp = dict(blank, strName="ItmTsDeckLamp", aLights=["Ceiling1x1White"])
    bridge = dict(blank, strName="ItmTsBridge", strImg="ItmTsBridge", strImgNorm="ItmTsBridgen", fZScale=0.003)
    unseen = [dict(data.t["items"][q], strName=n, strImg="blank", strImgNorm="blankn", bHasSpriteSheet=False, ctSpriteSheet=None)
              for n, q in (("ItmTsBridgeWall", "ItmWall1x1"), ("ItmTsBridgeFloor", "ItmFloorGrate01"))]
    deck = dict(blank, strName="ItmTsDeck", strImg="ItmTsDeck", strImgNorm="ItmTsDeckn", fZScale=0.001)
    bay = dict(data.t["condowners"]["ItmStorageBin3x101"], strName="ItmTsDeliveryBay", strNameFriendly="Delivery Bay", strItemDef="ItmTsDeliveryBay",
               nContainerWidth=20, nContainerHeight=20, mapPoints=["use,0,-56"])
    plain = data.t["condowners"]["AABarTechnoLowPass"]
    json.dump([item, lamp, deck, bridge] + unseen + spacer, open(os.path.join(STAND_INS, "data/items/ours.json"), "w"))
    json.dump([dict(data.t["condowners"][q], strName=n, strItemDef=n) for n, q in (("ItmTsBridgeWall", "ItmWall1x1"), ("ItmTsBridgeFloor", "ItmFloorGrate01")) + SPACER] +
              [dict(plain, strName="ItmTsBridge", strItemDef="ItmTsBridge", aStartingConds=[]), bay, dict(plain, strName="ItmTsDeckCorner"), dict(plain, strName="ItmTsDeckLamp", strItemDef="ItmTsDeckLamp", aStartingConds=[]),
               dict(plain, strName="ItmTsDeck", strItemDef="ItmTsDeck", aStartingConds=[])], open(os.path.join(STAND_INS, "data/condowners/ours.json"), "w"))


def picture(world, s, ship, out, scale, far, rows=None, size=11):
    from PIL import ImageDraw, ImageFont
    d = docked(world, s, ship, far)
    if d is None:
        die("that ship has no docking port")
    items = s.ship["aItems"] + d["items"]
    if s.deck:                                            # the mod lays it when the station is loaded; a lamp under a ship is out
        hers = {t for p in sr.ship_items(world.data, {"aItems": d["items"]}) if not p.kind.system for t in sr.footprint(p)}
        for name, norm in (("ItmTsDeck", False), ("ItmTsDeckn", True)):
            world.data._img[name] = s.deck.draw(world.data.png, norm)
        if s.deck.ground:
            (name, wide), (c, r) = s.deck.ground, s.deck.middle
            items = items + [s.item(name, c + a * wide, r + b * wide, 0, "ground %d %d" % (a, b)) for a in (-1, 0, 1) for b in (-1, 0, 1)]
        items = items + [s.item("ItmTsDeck", *s.deck.middle, 0, "deck")] + [s.item("ItmTsBridge", c, r, 0, "bridge") for c, r in s.deck.sections] + [
            s.item("ItmTsDeckLamp", c, r, 0, "lamp") for c, r in s.deck.lamps + s.deck.inside if (s.left + c, s.top - r) not in hers]
    placed = sr.ship_items(world.data, {"aItems": items})
    ground = s.deck.ground[0] if s.deck and s.deck.ground else None
    seen = [t for p in placed if not p.kind.system and items[p.order]["strName"] != ground for t in sr.footprint(p)] + ([(s.left + c, s.top - r) for c, r in s.deck.tiles] if s.deck else [])
    labels = [q for q in s.plan["labels"] if rows is None or rows[0] <= q[1] <= rows[1]]
    aside = 14 if any(q[0] != "above" for q in labels) else 2
    fr = sr.Frame(min(x for x, _ in seen) - aside, min(y for _, y in seen) - 2, max(x for x, _ in seen) + aside, max(y for _, y in seen) + 2)
    if rows:
        fr = sr.Frame(fr.x0, s.top - rows[1], fr.x1, s.top - rows[0])
    sr.set_frames(world.data, placed)
    opts = argparse.Namespace(show_system=False, flat=False, ambient=0.3, gain=1.9, normals=0.6, bloom=0.3, scale=scale)
    img = sr.draw(world.data, placed, fr, opts)
    pen, font, T = ImageDraw.Draw(img), ImageFont.load_default(size=size * scale), sr.T
    for side, row, (c, r), words in labels:
        lines, line = [], ""
        for w in words.split():
            if len(line) + len(w) > 24:
                lines.append(line)
                line = ""
            line = (line + " " + w).strip()
        words = "\n".join(lines + [line])
        x0, y0, x1, y1 = pen.multiline_textbbox((0, 0), words, font=font)
        px, py = [v * scale for v in fr.px(s.left + c, s.top - r)]
        ty = fr.px(0, s.top - row)[1] * scale
        tx = 8 * scale if side == "left" else img.width - 8 * scale - x1
        if side == "above":
            tx = px - x1 / 2
            down = 1 if r > row else -1                  # the words may stand below what they name
            pen.line([(px, ty + down * (y1 / 2 + 4 * scale)), (px, py - down * 9 * scale)], fill=(255, 214, 120), width=max(1, scale // 2))
            pen.multiline_text((tx, ty - y1 / 2), words, font=font, fill=(240, 240, 240))
            continue
        edge = tx + x1 + 4 * scale if side == "left" else tx - 4 * scale
        pen.line([(edge, ty), (px, py)], fill=(255, 214, 120), width=max(1, scale // 2))
        pen.ellipse([px - 2 * scale, py - 2 * scale, px + 2 * scale, py + 2 * scale], fill=(255, 214, 120))
        pen.multiline_text((tx, ty - y1 / 2), words, font=font, fill=(240, 240, 240))
    img.save(out)
    print("%s: %d by %d, clash %d" % (out, img.width, img.height, len(d["clash"])))


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("mode", choices=("build", "check", "picture"))
    ap.add_argument("plan")
    ap.add_argument("--game", default=os.environ.get("GAME"))
    ap.add_argument("--ship", default=None)
    ap.add_argument("--scale", type=int, default=2)
    ap.add_argument("-o", "--out")
    ap.add_argument("--deck")
    ap.add_argument("--rows", type=lambda v: [int(q) for q in v.split(",")], help="only these rows of the plan in the picture: first,last")
    ap.add_argument("--font", type=int, default=11)
    ap.add_argument("--open", action="store_true", help="the picture's ship in the open berth, not at the corridor")
    o = ap.parse_args()
    if not o.game:
        die("say where the game is: --game or GAME")
    stand_ins(o.game)
    world = sv.World(o.game, None)
    world.data = sr.Data(o.game, [STAND_INS])
    world.loot, world.cos = world.data.t["loot"], world.data.t["condowners"]
    s = Station(world, read(o.plan))
    if o.mode == "check":
        bad, said = check(world, s)
        print("\n".join(said + bad))
        return 1 if bad else 0
    if o.mode == "build":
        with open(o.out or die("say where: -o FILE"), "w", encoding="utf-8") as fh:
            json.dump([s.ship], fh, separators=(",", ":"))
            fh.write("\n")
        if s.deck:
            with open(o.deck or os.path.join(REPO, s.plan["head"]["deck"]), "w", encoding="utf-8") as fh:
                fh.write(deck_text(s.plan))
    if o.mode == "picture":
        picture(world, s, world.data.ship(o.ship or die("say which ship: --ship NAME")), o.out or die("say where: -o PNG"), o.scale, int(s.plan["head"].get("open", 0)) if o.open else 0, o.rows, o.font)
    return 0


if __name__ == "__main__":
    sys.exit(main())
