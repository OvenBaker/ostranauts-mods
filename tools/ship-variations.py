#!/usr/bin/env python3
"""Torchship's ship variations: survey stock hulls, build and check operating variations, draw them, write the register.

A variation is a stock hull as one kind of operator runs it. Its recipe (Torchship/res/ship-variations.json, the same
file the mod builds into its DLL and builds the variation from at load) names the stock template it starts from and the
parts taken out, put in and set, with tile positions, turns, tank contents and tap and valve settings. The base is
always read from the game's own data at run time: nothing of the game's is stored.

Commands
  survey SHIP [--room KIND | --crop x0,y0,x1,y1]
        A tile map of a ship (or one room, or a rectangle), its rooms, its gas parts and their points, its free floor,
        and its runs of clear outer wall: what a fit is drawn on.
  check [NAME ...] [--shape] [--compare DIR] [--no-pictures] [--expect-refused]
        Builds each variation from its base (all, or those named), checks it and draws it:
          the base has the shape the recipe was drawn on (grid, rooms, the parts where it is fitted);
          every part taken out or moved is there; every part put in or moved is defined and placed by the game's own
          rules (Item.CheckFit: its socket needs and forbids, turned with it, against the tiles as the other changes
          leave them); nothing overlaps;
          the rooms, worked out from the parts as the game does when it spawns the ship, are exactly the ones the recipe
          expects, and every room is airtight but the ones that were open to space before;
          nothing of ours is on a door's opening, its frame or the step either side; no L-pump stands beside a stock
          pump doing its job, and no collection canister is left without its pump; nothing stands loose in a deck;
          nothing covers a light or an alarm; everything that had power has it, and so has what is put in or moved;
          every part put in or moved can be reached by the crew, and nothing stock, no room and no bunk that could be
          reached no longer can;
          every fitting has what it needs (a consumer on its outlet, bottles on its ports, an outer wall behind a
          vent target, oxygen under a refiller); mass and price against the base, as the mod works them out.
        --shape writes each variation's shape block into the recipe (after a change to the recipe or the game).
        --compare DIR compares each with the mod's own build (the ship files tools/torchship-tests.sh writes).
        --expect-refused is for a recipe of deliberate mistakes (Torchship/Tests/refused-variations.json): each must
        fail on every check its "refused" list names, and on no other.
        Pictures go to out/ship-variations/.
          every cooler can send its heat to a radiator or a fuelled evaporator by the mod's own link rules, has a clear face
          and a thermostat in its room; every radiator has clear hull outside and a cooler to serve (its share of its
          view of space is reported); a radiator pump is on the link it serves; an evaporator has ammonia on its feed
          tile; a room that had a cooler keeps one; and the heat of each room they change, before and after;
          a peroxide generator vents into space, has a filled tank against it and feeds the batteries' conduit.
        The coolant rules are tools/coolant_rules.py; check first makes sure it agrees with the mods' own code, on cases
        tools/torchship-tests.sh works out with it.
  heat SHIP [SHIP ...]
        What each airtight room's equipment puts into it, and where it settles with and without its coolers.
  links SHIP COOLER RADIATOR --room N [--remove NAME@x,y ...] [--radius N]
        Every place a cooler can stand to cool a room (numbered as heat numbers them) with a radiator or an evaporator in
        reach of its coolant, best view first: for drawing a recipe.
  fits SHIP PART [PART ...] --near x,y [--radius N] [--remove NAME@x,y ...]
        Every place and turn near a tile where each part fits by the game's rules (after taking out the parts named),
        with what a fitting there would feed: for drawing a recipe.
  register
        Writes Torchship/ships/REGISTER.md from Torchship/ships/register.json, checking every fit-map figure in it
        against the game's data.

Needs GAME (or --game): the Ostranauts folder or its StreamingAssets. The parts as the mod makes them come from
tools/torchship-tests.sh (it writes them under out/torchship-tests/), and so do the weights Ad Aspera gives the stock gas
vessels; give another folder with --parts.
Uses tools/studio-render.py's data reader and placing (read only), and Pillow for pictures.
"""
import argparse, glob, hashlib, importlib.util, json, math, os, re, sys, uuid

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import coolant_rules as cool
_spec = importlib.util.spec_from_file_location("studio_render", os.path.join(HERE, "studio-render.py"))
sr = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(sr)

RECIPE = os.path.join(REPO, "Torchship", "res", "ship-variations.json")
REGISTER = os.path.join(REPO, "Torchship", "ships", "register.json")
REGISTER_MD = os.path.join(REPO, "Torchship", "ships", "REGISTER.md")
ART = os.path.join(REPO, "Torchship", "res")

# A wall cooler and a radiator may share wall tiles, one of each: the forbids of one, and the tile mark of the other.
BACK_TO_BACK = {"TILTsCoolerForbids": "IsTsRootTile", "TILTsRootForbids": "IsTsCoolerTile"}
# No fitting goes onto a radiator's fins: what a fitting marks a tile with (CoolantModel.Fixings), and the fins' own mark.
FIXINGS, FIN = ("IsFixture", "IsObstruction", "IsWallDeco", "IsWall"), "IsTsFinTile"

# GasContainer.GetGasMass: kg a mole.
MOLAR = {"H2": 0.0020158999999999997, "He2": 0.008005204, "CH4": 0.016042999999999998, "NH3": 0.017030999999999998,
         "H2O": 0.0180153, "N2": 0.0280134, "O2": 0.0319988, "CO2": 0.04401, "H2SO4": 0.0980785, "CO": 0.02801,
         "Smoke": 0.0980785}
SOLID = ("IsWall", "IsPortal", "IsObstruction", "IsFixture", "IsFloor", "IsSubTile")   # Tile.IsShipTileOrSub


def die(msg):
    sys.exit("ship-variations: " + msg)


def fnv(text):
    """FNV-1a, 32 bits, over UTF-8: ShipVariations.Hash."""
    h = 2166136261
    for b in text.encode("utf-8"):
        h = ((h ^ b) * 16777619) & 0xFFFFFFFF
    return "%08x" % h


def turn(rot):
    return (int(round(rot)) % 360 + 360) % 360


def cs_round(v):
    """C#'s Math.Round (to even), as the mod rounds."""
    return int(round(v))


def round_away(v):
    """MathUtils.RoundToInt: halves away from zero."""
    return int(v + 0.5) if v >= 0 else int(v - 0.5)


NEW_ROOM = 100000                                      # ShipVariations.NewRoom: where new rooms' ids are numbered from


def part_id(variation, n):
    """ShipVariations.Id: an MD5 read as a .NET Guid."""
    return str(uuid.UUID(bytes_le=hashlib.md5(("%s#%d" % (variation, n)).encode("utf-8")).digest()))


def top_level(it):
    return not it.get("strParentID") and not it.get("strSlotParentID")


def rooms_key(ship):
    lines = []
    for r in ship.get("aRooms") or []:
        lines.append(("V:" if r.get("bVoid") else "R:") + ",".join(str(t) for t in r.get("aTiles") or []) + "\n")
    return fnv("".join(lines))


def in_rects(x, y, rects):
    return any(min(q[0], q[2]) - 0.5 <= x <= max(q[0], q[2]) + 0.5 and min(q[1], q[3]) - 0.5 <= y <= max(q[1], q[3]) + 0.5 for q in rects)


def region_key(ship, rects):
    lines = []
    for it in ship["aItems"]:
        if top_level(it) and in_rects(float(it.get("fX", 0)), float(it.get("fY", 0)), rects):
            lines.append("%s|%d|%d|%d" % (it["strName"], cs_round(float(it.get("fX", 0)) * 2), cs_round(float(it.get("fY", 0)) * 2), turn(float(it.get("fRotation", 0)))))
    lines.sort()
    return fnv("\n".join(lines))


# ---------------------------------------------------------------- data

def find_parts(game):
    want = os.path.join(REPO, "out", "torchship-tests", hashlib.md5(game.encode()).hexdigest()[:8], "ships", "parts")
    if os.path.isdir(want):
        return want
    found = sorted(glob.glob(os.path.join(REPO, "out", "torchship-tests", "*", "ships", "parts")), key=os.path.getmtime)
    return found[-1] if found else None


class World:
    """The game's data plus the parts as the mod makes them, with a few lookups the checks need."""

    def __init__(self, game, parts):
        self.data = sr.Data(game, [parts] if parts else [])
        self._starting = {}
        self.parts = parts
        self.sa = self.data.roots[0]
        self.loot = self.data.t["loot"]
        self.cos = self.data.t["condowners"]
        rooms = {}
        p = os.path.join(self.sa, "data", "rooms")
        for fn in sorted(os.listdir(p)) if os.path.isdir(p) else []:
            if fn.endswith(".json"):
                for e in sr.Data._json(os.path.join(p, fn)):
                    if isinstance(e, dict) and "strName" in e:
                        rooms[e["strName"]] = e
        self.roomspecs = rooms
        self.watts_of = {}                             # power entry -> W, the parts as made last
        for root in self.data.roots:
            for f in sorted(glob.glob(os.path.join(root, "data", "powerinfos", "*.json"))):
                self.watts_of.update((e["strName"], (e.get("fAmount") or 0.0) * 3.6e6) for e in sr.Data._json(f) if "strName" in e)
        self.by_priority = sorted(rooms.values(), key=lambda r: -r.get("nPriority", 0))
        self.gas_price = {}
        for s in (self.loot.get("GasPrices") or {}).get("aCOs") or []:
            m = re.match(r"\s*([^=]+)=([\d.]+)x([\d.]+)", s)
            if m:
                self.gas_price[m.group(1)] = float(m.group(3))
        # The stock gas vessels as Ad Aspera, which Torchship requires, weighs them: written with the parts from its own table.
        self.weights = {}
        self.installables = {}
        if parts:
            f = os.path.join(parts, "ad-aspera-weights.json")
            if not os.path.exists(f):
                die("no %s: run tools/torchship-tests.sh again" % f)
            self.weights = sr.Data._json(f)[0]
            f = os.path.join(parts, "data", "installables", "torchship.json")
            if os.path.exists(f):
                for e in sr.Data._json(f):
                    self.installables[e["strName"]] = e

    def co(self, name):
        k = self.data.kind(name)
        return k.co if k else None

    def starting(self, name):
        if name in self._starting:
            return dict(self._starting[name])
        out = {}
        for line in (self.co(name) or {}).get("aStartingConds") or []:
            if "=" in line:
                much = line[line.rfind("x") + 1:] if "x" in line else "0"
                out[line.split("=")[0]] = float(re.sub(r"(?<=\d)-[\d.]+$", "", much))      # "1-30" is rolled at spawn: its least
        self._starting[name] = out
        return dict(out)

    def mass(self, name):
        """A part's empty weight in the game with Ad Aspera, as ShipVariations.Mass reads it."""
        return self.weights.get(name, self.starting(name).get("StatMass", 0.0))

    def reweighed(self, ship):
        """What Ad Aspera's weights add to a ship's stock gas vessels. A template's own mass is the game's and leaves it out."""
        return sum(self.weights[it["strName"]] - self.starting(it["strName"]).get("StatMass", 0.0) for it in ship["aItems"] if it["strName"] in self.weights)

    def price(self, name, overrides=None):
        """ShipVariations.Price: CondOwner.GetBasePrice for a new part, with its gas at the game's prices."""
        s = self.starting(name)
        p = s.get("StatBasePrice", 0.0) or s.get("StatMass", 0.0)
        if "IsPristine" in s:
            p *= 1.25
        if "StatVolume" not in s:                      # a vessel: the game gives it StatGasPressure once its gas is set up
            return p
        mols = {k: v for k, v in s.items() if k.startswith("StatGasMol") and k != "StatGasMolTotal"}
        for k, v in (overrides or {}).items():
            if k.startswith("StatGasMol") and k != "StatGasMolTotal":
                mols[k] = v
        for k, v in mols.items():
            g = k[len("StatGasMol"):]
            p += self.gas_price.get(g, 0.0) * MOLAR.get(g, 0.0) * v
        return p

    def gas(self, name, overrides=None):
        s = self.starting(name)
        mols = {k[len("StatGasMol"):]: v for k, v in s.items() if k.startswith("StatGasMol") and k != "StatGasMolTotal"}
        for k, v in (overrides or {}).items():
            if k.startswith("StatGasMol") and k != "StatGasMolTotal":
                mols[k[len("StatGasMol"):]] = v
        return mols

    def watts(self, name):
        """What a part draws while it runs, W."""
        return self.watts_of.get((self.co(name) or {}).get("jsonPI") or "", 0.0)

    def installed(self, name):
        """Whether the game counts a part in its room's value and kind (Ship.CreateRooms: TIsInstalled)."""
        return "IsInstalled" in self.starting(name)

    def room_kind(self, void, tiles, parts):
        """Room.CreateRoomSpecs: the first kind, by priority, whose size, needs and forbids the room's installed parts meet."""
        parts = [c for c in parts if not c.get("IsFloorGrate")]
        count = lambda line: float(line[line.rfind("x") + 1:])
        for r in self.by_priority:
            if not r.get("aReqs") or bool(r.get("bAllowVoid")) != void:
                continue
            if (r["nMinTileSize"] != -1 and tiles < r["nMinTileSize"]) or (r["nMaxTileSize"] != -1 and tiles > r["nMaxTileSize"]):
                continue
            if any(self.data.triggered(f.split("=")[0], c) for f in r.get("aForbids") or [] for c in parts):
                continue
            if all(sum(1 for c in parts if self.data.triggered(q.split("=")[0], c)) >= count(q) for q in r["aReqs"]):
                return r["strName"]
        return "Blank"

    def value_factor(self, spec):
        r = self.roomspecs.get(spec)
        return float(r.get("fValueModifier", 1.0)) if r else 1.0


def overrides_of(it):
    out = {}
    for d in it.get("aCondOverrides") or []:
        out[d["CondName"]] = -d["Amount"] if d.get("NegativeValue") else d["Amount"]
    return out


# ---------------------------------------------------------------- a ship on a grid

class Grid:
    """A ship's parts placed on its tiles, with the conditions each tile gets from what covers it (Tile.coProps)."""

    def __init__(self, world, ship):
        self.w, self.ship = world, ship
        self.sx, self.sy = int(ship["vShipPos"]["x"]), int(ship["vShipPos"]["y"])
        self.nc, self.nr = int(ship["nCols"]), int(ship["nRows"])
        self.placed = []
        self.conds = {}
        for n, it in enumerate(ship["aItems"]):
            if not top_level(it):
                continue
            p = sr.place(world.data, it["strName"], it.get("fX", 0), it.get("fY", 0), it.get("fRotation", 0), n, it)
            if p is None:
                continue
            p.index, p.added = n, False
            self.put(p)
        self.by_index = {p.index: p for p in self.placed}
        self.room_of_tile = {}
        for i, r in enumerate(ship.get("aRooms") or []):
            for t in r.get("aTiles") or []:
                self.room_of_tile[t] = i

    def rooms(self):
        """The rooms these parts make, as Ship.CreateRooms works them out when it spawns a template: a flood over the tiles
        that are not wall or door, open to space if any tile has no sealed floor or lies on the grid's edge; then each
        door's opening, given to the first airtight room beside it. In the order the game finds them, which is a stock
        template's own order."""
        rooms, of, doors = [], {}, []
        for row in range(self.nr):
            for col in range(self.nc):
                t = (self.sx + col, self.sy - row)
                if t in of or self.has(t, "IsWall") or self.has(t, "IsPortal"):
                    continue
                room = {"tiles": [], "void": False, "parts": []}
                rooms.append(room)
                todo, of[t] = [t], len(rooms) - 1
                while todo:
                    x, y = todo.pop()
                    room["tiles"].append(self.index(x, y))
                    room["void"] |= not self.has((x, y), "IsFloorSealed")
                    for q in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                        if not self.in_grid(*q):
                            room["void"] = True
                        elif q not in of and not self.has(q, "IsWall") and not self.has(q, "IsPortal"):
                            of[q] = len(rooms) - 1
                            todo.append(q)
        for p in self.placed:
            for t in self.opening(p):
                sides = [of[q] for q in (self.point(p, "RoomA"), self.point(p, "RoomB")) if q in of]
                sides = [r for r in sides if not rooms[r]["void"]] or sides
                if sides:
                    rooms[sides[0]]["tiles"].append(self.index(*t))
                    doors.append((t, sides[0]))
        of.update(doors)
        for p in self.placed:
            r = of.get((round_away(p.x), round_away(p.y)), -1)
            if r >= 0 and self.w.installed(p.kind.name):
                conds = dict(self.w.starting(p.kind.name))
                conds.update(overrides_of(p.src))
                rooms[r]["parts"].append(conds)
        for r in rooms:
            r["tiles"].sort()
            r["kind"] = self.w.room_kind(r["void"], len(r["tiles"]), r.pop("parts"))
        return rooms

    def opening(self, p):
        """A door's opening: the tile or tiles of it that are a doorway."""
        return [(x, y) for x, y, loot in p.tiles if self.w.data.loot_conds(loot, {}).get("IsPortal", 0) > 0]

    def in_grid(self, x, y):
        return self.sx <= x < self.sx + self.nc and self.sy - self.nr < y <= self.sy

    def index(self, x, y):
        col, row = round_away(x - self.sx), -round_away(y - self.sy)
        if col < 0 or col >= self.nc or row < 0 or row >= self.nr:
            return -1
        return col + row * self.nc

    def room(self, x, y):
        return self.room_of_tile.get(self.index(x, y), -1)

    def _apply(self, p, sign):
        for tx, ty, loot in p.tiles:
            c = self.conds.setdefault((tx, ty), {})
            for k, v in self.w.data.loot_conds(loot, {}).items():
                c[k] = c.get(k, 0) + sign * v

    def put(self, p):
        self.placed.append(p)
        self._apply(p, 1)

    def take(self, p):
        self.placed.remove(p)
        self._apply(p, -1)

    def has(self, t, cond):
        return self.conds.get(t, {}).get(cond, 0) > 0

    def exists(self, t):
        """Ship.GetTileAtWorldCoords1: a tile of the grid that something makes part of the ship."""
        return self.in_grid(*t) and any(self.has(t, c) for c in SOLID)

    def walkable(self, t):
        """Tile.IsWalkable for a crew member: not a wall unless a door, not an obstructing fixture."""
        if not self.exists(t):
            return False
        if self.has(t, "IsWall") and not self.has(t, "IsPortal"):
            return False
        return not (self.has(t, "IsObstruction") and self.has(t, "IsFixture"))

    def fit(self, p):
        """Item.CheckFit: each tile of the part and the ring round it, its needs and forbids against that tile."""
        idef = p.kind.idef
        reqs, forbids = list(idef.get("aSocketReqs") or []), list(idef.get("aSocketForbids") or [])
        bw = p.kind.w + 2
        bh = (len(reqs) // bw) if reqs else 0
        for _ in range(p.cw):                          # Item.RotateCW: the ring turns with the part
            if reqs:
                reqs = sr.rot_cw(reqs, bw)
            if forbids:
                forbids = sr.rot_cw(forbids, bw)
            bw, bh = bh, bw
        w, h = p.w, p.h
        x0, y0 = p.x - (w / 2.0 - 0.5) - 1, p.y + (h / 2.0 - 0.5) + 1
        bad = []
        for j in range(h + 2):
            for k in range(w + 2):
                i = j * (w + 2) + k
                if i >= len(reqs):
                    break
                need = self.w.data.loot_conds(reqs[i], {}) if reqs[i] != "Blank" else {}
                nope = self.w.data.loot_conds(forbids[i], {}) if i < len(forbids) and forbids[i] != "Blank" else {}
                need = [c for c, v in need.items() if v > 0]
                nope = [c for c, v in nope.items() if v > 0]
                if not need and not nope:
                    continue
                t = (int(round(x0 + k)), int(round(y0 - j)))
                if not self.exists(t):
                    if need:
                        bad.append("%d,%d needs %s and is not part of the ship" % (t[0], t[1], "+".join(need)))
                    continue
                miss = [c for c in need if not self.has(t, c)]
                hit = [c for c in nope if self.has(t, c)]
                other = BACK_TO_BACK.get(forbids[i]) if i < len(forbids) else None      # CoolantParts.BackToBack
                if other and self.conds[t].get("IsFixture", 0) > self.conds[t].get(other, 0):
                    hit.append("IsFixture")
                if miss or hit:
                    bad.append("%d,%d %s" % (t[0], t[1], "; ".join((["lacks " + "+".join(miss)] if miss else []) + (["has " + "+".join(hit)] if hit else []))))
        if "IsInstalled" in self.w.starting(p.kind.name):                               # CoolantParts.Fit
            for tx, ty, loot in p.tiles:
                if self.has((tx, ty), FIN) and any(self.w.data.loot_conds(loot, {}).get(c, 0) > 0 for c in FIXINGS):
                    bad.append("%d,%d is under a radiator's fins" % (tx, ty))
        return bad

    def points(self, p, name_prefix=None):
        out = []
        for s in p.kind.co.get("mapPoints") or []:
            n, x, y = s.split(",")
            if name_prefix and not n.startswith(name_prefix):
                continue
            vx, vy = sr.turn(float(x) / 16.0, float(y) / 16.0, p.angle)
            out.append((n, p.x + vx, p.y + vy))
        return out

    def gas_points(self, p):
        """A part's gas points. A pump that is off has none of its own: they are on the same pump switched on."""
        got = [q for q in self.points(p) if q[0].startswith("Gas")]
        on = self.w.data.kind(re.sub("Off$", "OnG", p.kind.name.strip())) if not got and p.kind.name.strip().endswith("Off") else None
        for s in (on.co.get("mapPoints") or []) if on else []:
            n, x, y = s.split(",")
            if n.startswith("Gas"):
                vx, vy = sr.turn(float(x) / 16.0, float(y) / 16.0, p.angle)
                got.append((n, p.x + vx, p.y + vy))
        return got

    def gas_ends(self, p):
        """The tiles an air pump draws from and delivers to, its panel's reverse switch counted; None for anything else."""
        if "IsAirPump" not in self.w.starting(p.kind.name):
            return None
        at = {n: (int(round(x)), int(round(y))) for n, x, y in self.gas_points(p)}
        if "GasInput" not in at or "GasOutput" not in at:
            return None
        panel = {}
        for m in p.src.get("aGPMSettings") or []:
            if m["strName"] == "Panel A":
                panel = dict(zip(m["dictGUIPropMap"][::2], m["dictGUIPropMap"][1::2]))
        ends = (at["GasInput"], at["GasOutput"])
        return ends[::-1] if str(panel.get("bReverse")).lower() == "true" else ends

    def power_points(self, p):
        return [(int(round(x)), int(round(y))) for n, x, y in self.points(p, "Power") if n != "PowerOutput"]

    def powered(self):
        """The conduit tiles a generator, a battery or a charging container reaches (TileUtils.GetPoweredTiles). One that is stopped has no such mark."""
        gives = ("IsPowerGen", "IsPowerStorage", "IsRechargingContainer", "IsPowerPortable")
        todo = [self.point(p, "PowerOutput") for p in self.placed if any(m in self.w.starting(p.kind.name) for m in gives)]
        todo = [t for t in todo if t and self.has(t, "IsPowerPath")]
        live = set(todo)
        while todo:
            x, y = todo.pop()
            for t in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if t not in live and self.has(t, "IsPowerPath"):
                    live.add(t)
                    todo.append(t)
        return live

    def point(self, p, name):
        for n, x, y in self.points(p):
            if n == name:
                return (int(round(x)), int(round(y)))
        return None

    def at(self, t):
        return [q for q in self.placed if t in sr.footprint(q)]

    def vessels(self, t):
        """What a fitting's port finds on a tile (Fittings.VesselAt): any vessel covering it, a bulk tank under the floor too."""
        out = []
        for q in self.at(t):
            s = self.w.starting(q.kind.name)
            if "StatVolume" in s and not any(k in s for k in ("IsRoom", "IsHuman", "IsTsFitting")):
                out.append(q)
        return out

    def vessel(self, t):
        v = self.vessels(t)
        return v[0] if v else None

    def reach(self, start):
        seen, todo = set(), [start] if self.walkable(start) else []
        seen.update(todo)
        while todo:
            x, y = todo.pop()
            for t in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if t not in seen and self.walkable(t):
                    seen.add(t)
                    todo.append(t)
        return seen

    def helm(self):
        for p in self.placed:
            if p.kind.name.startswith("ItmStationNav"):
                for n in ("use", "sit"):
                    t = self.point(p, n)
                    if t and self.walkable(t):
                        return t
        return None


def reachable(grid, live, p):
    """A walkable tile the crew can reach touches the part's use point, or its centre when it has none (a tank between
    two tiles touches both). The game's own reach for these jobs is 2 tiles (fTargetPointRange 2 on GUISensor, which the
    fittings' actions copy, and on the canister jobs: read in data), so this is the stricter rule."""
    u = None
    for n, x, y in grid.points(p):
        if n == "use":
            u = (x, y)
    cx, cy = u or (p.x, p.y)
    return any(abs(t[0] - cx) <= 1.5 and abs(t[1] - cy) <= 1.5 for t in live)


# ---------------------------------------------------------------- coolant and heat

COOLER, RADIATOR, PUMP, EVAPORATOR = "IsTsCooler", "IsTsRadiator", "IsTsRadPump", "IsTsEvaporator"
STOCK_PLATE, STOCK_AREA = cool._default("Coolers", "PlateCapacity"), 2.0
AREA_SCALE, SHARE = cool._default("Coolers", "RadiatorArea"), cool._default("Coolers", "IdealShare")
STOCK_LIMIT, ABSORB = cool._default("Coolers", "RadiatorMaxTemp"), cool._default("Coolers", "RadiatorAbsorb")
IDLE, LARGEST, VENT = cool._default("Equipment", "IdleDraw"), cool._default("Equipment", "Largest"), cool._default("Equipment", "VentDraw")
HOLD = 293.0                                           # K the rooms are held at in the sums
AMMONIA_SHARE, BOIL_HEAT = 0.95, 1.37e6                 # CoolantModel.AmmoniaShare, BoilHeat (J/kg)


class Coolant:
    """The coolers, radiators, pumps and evaporators of a ship as Coolant.Build finds them, their links and their views."""

    def __init__(self, world, grid, ids=None):
        self.w, self.grid = world, grid
        self.coolers, self.radiators, self.pumps, self.evaporators = [], [], [], []
        self.rows = set()                              # every radiator's outer row, broken ones and stock coolers' too
        self.live = grid.powered()
        parts = {}
        for n, p in enumerate(grid.placed):
            nm = p.kind.name.strip()
            s = world.starting(nm)
            if "IsInstalled" not in s:
                continue
            if "IsCooler" in s and "IsTsCoolant" not in s and p.kind.h > 1:
                self.rows |= set(self.row(p, 0))       # Radiators.Gather: a stock cooler's own radiator, damaged or not
            if "IsTsCoolant" not in s:
                continue
            kind = next((k for k in (COOLER, RADIATOR, PUMP, EVAPORATOR) if any(c.startswith(k) for c in s)), None)
            if kind == RADIATOR:
                self.rows |= set(self.row(p, 0))
            if "IsDamaged" in s or "Dmg" in nm:
                continue
            tiles = self.row(p, 1 if kind in (RADIATOR, EVAPORATOR) else 0)
            q = cool.Part((ids or {}).get(id(p)) or p.src.get("strID") or "~%06d" % n, tiles, not grid.power_points(p) or any(t in self.live for t in grid.power_points(p)))
            parts[q] = p
            {COOLER: self.coolers, RADIATOR: self.radiators, PUMP: self.pumps, EVAPORATOR: self.evaporators}[kind].append(q)
        self.part_of = parts
        self.of = {id(p): q for q, p in parts.items()}
        wall = lambda t: grid.in_grid(*t) and grid.has(t, "IsWall") and not grid.has(t, "IsPortal")
        self.links = cool.solve(self.coolers, self.radiators, self.evaporators, self.pumps, wall)

    @staticmethod
    def row(p, n):
        """A row of a part's tiles from the top of its picture, however it is turned (CoolantModel.Tiles). Of a radiator's
        wall row, those it claims: all but the two at the ends."""
        up = (p.kind.h - 1) / 2.0 - n
        out = []
        w = p.kind.w - (2 if n == 1 and p.kind.name.strip().startswith("ItmTsRadiator") else 0)
        for i in range(w):
            x, y = sr.turn(i - (w - 1) / 2.0, up, p.angle)
            out.append((int(round(p.x + x)), int(round(p.y + y))))
        return out

    def view(self, p):
        """The share of its view of space a radiator keeps (Radiators.View). p: a radiator or a stock cooler."""
        out = self.row(p, 0)
        fx, fy = [int(round(v)) for v in sr.turn(0, 1, p.angle)]
        ax, ay = abs(fy), abs(fx)
        x0, y0 = min(out)

        def meets(side, away):
            t = (x0 + ax * side + fx * away, y0 + ay * side + fy * away)
            return self.grid.exists(t) or t in self.rows
        return cool.view(cool.blocked(len(out), meets))

    def linked(self, p):
        """(radiator link, evaporator link) of a cooler."""
        q = self.of.get(id(p))
        mine = [l for l in self.links if l.cooler is q]
        return next((l for l in mine if l.to in self.radiators), None), next((l for l in mine if l.to in self.evaporators), None)

    def ammonia(self, p):
        """(the vessel on an evaporator's feed tile, kg of ammonia in it): None and 0 where it would find none it can use."""
        v = self.grid.vessel(self.grid.point(p, "TsFeed"))
        gas = {} if v is None else self.w.gas(v.kind.name, overrides_of(v.src))
        total = sum(gas.values())
        ok = total > 1.0 and gas.get("NH3", 0.0) / total >= AMMONIA_SHARE
        return v, MOLAR["NH3"] * gas["NH3"] if ok else 0.0

    def works(self, p, au=None):
        """What a cooler can do at one atmosphere and HOLD in shade, or square to the sun at au: (W out of the room, W
        drawn, radiator K). The stock cooler's radiator is its own top row."""
        nm = p.kind.name.strip()
        s = self.w.starting(nm)
        if "IsTsCoolant" in s:
            if not self.of[id(p)].working:
                return 0.0, 0.0, 0.0
            r, e = self.linked(p)
            plate = cooler_plate(s)
            r = r if r and r.flows else None
            rp = self.part_of[r.to] if r else None
            area, limit = radiator_size(self.w.starting(rp.kind.name)) if rp else (0.0, 0.0)
        else:
            plate, rp, e, area, limit = STOCK_PLATE, p, None, STOCK_AREA, STOCK_LIMIT
        standing = self.w.watts(nm)
        boil = e is not None and e.flows and self.ammonia(self.part_of[e.to])[1] > 0 and self.of[id(self.part_of[e.to])].working
        got, drawn, hot = 0.0, standing, 0.0
        if rp:
            area *= AREA_SCALE
            hot, c, _, got = cool.pump_heat(plate, SHARE, cool.plate_temp(HOLD), limit, area, self.view(rp), ABSORB * cool.SOLAR / au ** 2 * area if au else 0.0)
            drawn = max(standing, got / c)
        return (plate if boil else got), drawn, hot


def cooler_plate(marks):
    """W, from CoolantModel.Coolers in the source."""
    return figures()["plates"][next(m[len("IsTs"):] for m in marks if m.startswith(COOLER))]


def radiator_size(marks):
    """(area as StatHeatArea has it, hottest K) of one of ours."""
    m = next(re.match(r"IsTsRadiator(\d)w(\d+)$", c) for c in marks if c.startswith(RADIATOR))
    return STOCK_AREA * int(m.group(1)) / 5.0, float(m.group(2))


def figures(_known={}):
    if not _known:
        with open(os.path.join(REPO, "Torchship", "Torch", "CoolantModel.cs"), encoding="utf-8") as fh:
            text = fh.read()
        _known["plates"] = {k: float(v) for k, v in re.findall(r'new CoolerSize\(new PartFigures\("(\w+)".*?\), \d, ([\d.]+),', text)}
        if len(_known["plates"]) != 3:
            die("CoolantModel.cs no longer lists three coolers as this reads them")
    return _known


class Heat:
    """A ship's rooms by Ad Aspera's sums: what its equipment puts into each, where each would settle with no cooler and
    with the ones it has, in shade at one atmosphere. Everything that is on in the ship's file is taken to run all the
    time, and the ship to run on its batteries if it has no reactor. Not counted: people, sunlight on the hull, doors
    standing open and the air that moves through them."""

    def __init__(self, world, grid, rooms):
        self.w, self.grid, self.rooms = world, grid, rooms
        of = {t: i for i, r in enumerate(rooms) for t in r["tiles"]}
        self.room_at = lambda x, y: of.get(grid.index(x, y), -1)
        sealed = {i for i, r in enumerate(rooms) if not r["void"]}
        self.gear = {i: [] for i in sealed}
        self.coolers = {i: [] for i in sealed}
        self.coolant = Coolant(world, grid)
        batteries, draw, reactor = [], 0.0, False
        for p in grid.placed:
            nm = p.kind.name.strip()
            s = world.starting(nm)
            if "IsInstalled" not in s or "Dmg" in nm:
                continue
            i = self.room_at(p.x, p.y)
            rated = world.watts(nm)
            reactor |= "FusionReactorCore" in nm
            if "IsPowerStorage" in s and "IsAICargo" not in s and s.get("StatPowerMax", 0) >= 5.0:
                batteries.append(i)
            if "IsCooler" in s:
                if nm.endswith("Loose"):
                    continue
                on = world.co(re.sub("Off$", "On", nm)) and world.data.kind(re.sub("Off$", "On", nm))
                at = [sr.turn(float(x) / 16.0, float(y) / 16.0, p.angle) for n, x, y in (m.split(",") for m in on.co["mapPoints"]) if n == "Cool"][0]
                j = self.room_at(round(p.x + at[0]), round(p.y + at[1]))
                if j in sealed:
                    self.coolers[j].append(p)
                continue
            if "IsPowered" not in s or "IsHeater" in s:
                continue
            if "Fusion" in nm or "Reactor" in nm or "IsFusionCoreModule" in s:
                # Left to the game's own rule (Heater.Heat): a plate at its marked temperature.
                if i in sealed and s.get("StatHeatArea"):
                    w = 0.9 * 5.67e-8 * s["StatHeatArea"] * (s.get("StatSolidTemp", 0.0) ** 4 - HOLD ** 4) * s.get("StatHeatVol", 0.0) / (0.256 * len(rooms[i]["tiles"]))
                    if w > 0:
                        self.gear[i].append((nm, w))
                continue
            if "IsPowerStorage" in s or not rated:
                continue
            w = min(rated, cool._default("Antennas", "Standby")) if "IsAntennaXPDR" in s else min(rated, VENT) if "ItmVent" in nm else rated
            draw += w
            if "IsAntennaXPDR" in s or rated > LARGEST or i not in sealed:
                continue
            self.gear[i].append((nm, w))
        if batteries and not reactor:
            for i in batteries:
                if i in sealed:
                    self.gear[i].append(("battery losses", draw * cool._default("Batteries", "Loss") / len(batteries)))
        shape = {i: {"tiles": len(rooms[i]["tiles"]), "boundary": 0, "exterior": 0, "shared": {}, "gear": sum(w for _, w in self.gear[i])} for i in sealed}
        for t in {(grid.sx + c, grid.sy - r) for c in range(grid.nc) for r in range(grid.nr)}:
            if not (grid.has(t, "IsWall") or grid.has(t, "IsPortal")):
                continue
            by = {of.get(grid.index(*q), -1) for q in beside(t) if grid.in_grid(*q) and not grid.has(q, "IsWall") and not grid.has(q, "IsPortal")} & sealed
            for i in by:
                shape[i]["boundary"] += 1
                shape[i]["exterior"] += len(by) == 1
                for j in by - {i}:
                    shape[i]["shared"][j] = shape[i]["shared"].get(j, 0) + 1
        self.shape = shape
        self.balance = cool.Balance(shape)
        self.bare, _ = self.balance.settle(lambda i, air: 0.0, HOLD)
        self.can = {i: sum(self.coolant.works(p)[0] for p in self.coolers[i]) for i in sealed}
        self.air, self.taken = self.balance.settle(lambda i, air: self.can[i], HOLD)

    def lines(self, only=None):
        out = []
        for i in sorted(self.shape):
            if only is not None and i not in only:
                continue
            s = self.shape[i]
            out.append("%s, %d tiles, %d outer wall tiles: equipment %.0f W; with no cooler it settles at %.0f K%s" % (
                self.rooms[i]["kind"], s["tiles"], s["exterior"], s["gear"], self.bare[i],
                "" if not self.coolers[i] else "; its %d cooler%s can take %.0f W: %.0f K, taking %.0f W" % (
                    len(self.coolers[i]), "s" if len(self.coolers[i]) > 1 else "", self.can[i], self.air[i], self.taken[i])))
        return out


def heat(world, name):
    ship = world.data.ship(name)
    grid = Grid(world, ship)
    h = Heat(world, grid, grid.rooms())
    print("%s (%s %s), %.0f kg in the ship file" % (name, ship.get("make"), ship.get("model"), ship.get("fShallowMass", 0)))
    for i, line in zip(sorted(h.shape), h.lines()):
        xy = [(grid.sx + t % grid.nc, grid.sy - t // grid.nc) for t in h.rooms[i]["tiles"]]
        print("  room %d x %d..%d y %d..%d: %s" % (i, min(x for x, _ in xy), max(x for x, _ in xy), min(y for _, y in xy), max(y for _, y in xy), line))
        load = {}
        for n, w in h.gear[i]:
            load[n] = load.get(n, 0.0) + w
        if load:
            print("      " + ", ".join("%s %.0f" % kv for kv in sorted(load.items(), key=lambda kv: -kv[1])[:8]))
        for p in h.coolers[i]:
            got, drawn, hot = h.coolant.works(p)
            print("      cooler %s at %g,%g turned %d: takes %.0f W for %.0f W, radiator %.0f K, view %s" % (p.kind.name, p.x, p.y, turn(float(p.src.get("fRotation", 0))), got, drawn, hot,
                  "%.0f%%" % (100 * h.coolant.view(p)) if "IsTsCoolant" not in world.starting(p.kind.name.strip()) else "of its link"))


# ---------------------------------------------------------------- recipes

def load_recipe(path=RECIPE):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def dump_recipe(doc, path=RECIPE):
    """The recipe written back with each part on one line, so it reads as a list."""
    def one(v):
        return json.dumps(v, ensure_ascii=False)
    out = ["{"]
    keys = [k for k in doc if k != "variations"]
    for k in keys:
        out.append("  %s: %s," % (one(k), one(doc[k])))
    out.append('  "variations": [')
    for i, v in enumerate(doc["variations"]):
        out.append("    {")
        items = list(v.items())
        for j, (k, val) in enumerate(items):
            end = "," if j < len(items) - 1 else ""
            if isinstance(val, list) and val and isinstance(val[0], dict):
                out.append("      %s: [" % one(k))
                for m, e in enumerate(val):
                    out.append("        %s%s" % (one(e), "," if m < len(val) - 1 else ""))
                out.append("      ]" + end)
            elif isinstance(val, dict):
                out.append("      %s: %s%s" % (one(k), json.dumps(val, ensure_ascii=False, separators=(", ", ": ")), end))
            else:
                out.append("      %s: %s%s" % (one(k), one(val), end))
        out.append("    }" + ("," if i < len(doc["variations"]) - 1 else ""))
    out.append("  ]")
    out.append("}")
    with open(path, "w", encoding="utf-8") as fh:
        fh.write("\n".join(out) + "\n")


def footprint_rect(world, name, x, y, rot, grow=1):
    p = sr.place(world.data, name, x, y, rot)
    if p is None:
        return [int(math.floor(x)) - grow, int(math.floor(y)) - grow, int(math.ceil(x)) + grow, int(math.ceil(y)) + grow]
    fp = sr.footprint(p)
    xs, ys = [t[0] for t in fp], [t[1] for t in fp]
    return [min(xs) - grow, min(ys) - grow, max(xs) + grow, max(ys) + grow]


def cells(world, p):
    """A part's own tiles, with the conditions it gives each (its picture may be wider: an L-pump's blank corner is not its tile)."""
    out = {}
    for x, y, loot in p.tiles:
        c = world.data.loot_conds(loot, {}) if loot != "Blank" else {}
        if c:
            out.setdefault((x, y), {}).update(c)
    return out


def stands_on_deck(world, p):
    """A tank, a machine or a crate: something that takes up floor (a wall's own block does not count)."""
    return any("IsItemTile" in c or ("IsObstruction" in c and "IsWall" not in c) for c in cells(world, p).values())


def beside(t):
    return ((t[0] + 1, t[1]), (t[0] - 1, t[1]), (t[0], t[1] + 1), (t[0], t[1] - 1))


class Applied:
    """A recipe's changes made to its base, part by part, with what went wrong. The same steps as ShipVariations.Build."""

    def __init__(self, world, base, v):
        self.grid, self.before = Grid(world, base), Grid(world, base)
        self.gone, self.moved, self.sets, self.added, self.problems, self.unfit = [], [], [], [], [], []
        grid = self.grid

        def find(e, verb, by_turn=True):
            hits = [p for p in grid.placed if not p.added and p.src["strName"] == e["name"] and abs(float(p.src.get("fX", 0)) - e["x"]) < 0.01
                    and abs(float(p.src.get("fY", 0)) - e["y"]) < 0.01 and (not by_turn or turn(float(p.src.get("fRotation", 0))) == turn(e.get("rot", 0)))]
            if len(hits) != 1:
                self.problems.append("%s has %s %s at %g,%g turned %d to %s" % (v["base"], "no" if not hits else "more than one", e["name"], e["x"], e["y"], turn(e.get("rot", 0)), verb))
                return None
            sid = hits[0].src.get("strID")
            if verb != "set" and sid and any(it.get("strParentID") == sid or it.get("strSlotParentID") == sid for it in base["aItems"]):
                self.problems.append("the %s to %s holds other parts" % (e["name"], verb))
            return hits[0]

        waiting = []
        for e in v.get("remove", []):
            p = find(e, "take out")
            if p:
                self.gone.append(p)
        for e in v.get("move", []):
            p = find(e, "move")
            if p:
                x, y, rot = e["to"]
                q = sr.place(world.data, e["name"], x, y, rot, p.order, dict(p.src, fX=x, fY=y, fRotation=rot))
                q.index, q.added, q.was, q.entry = p.index, False, p, e
                self.moved.append(q)
                waiting.append(q)
        for p in self.gone + [q.was for q in self.moved]:
            grid.take(p)
        for e in v.get("set", []):
            p = find(e, "set", False)
            if p:
                self.sets.append((p, e))
        for n, e in enumerate(v.get("add", [])):
            if world.data.kind(e["name"]) is None:
                self.problems.append("%s is not defined (in the game or the parts as made, %s)" % (e["name"], world.parts))
                continue
            conds = [{"CondName": c, "Chance": 1.0, "Amount": abs(val), "NegativeValue": val < 0} for c, val in (e.get("conds") or {}).items()]
            p = sr.place(world.data, e["name"], e["x"], e["y"], e.get("rot", 0), 10 ** 6 + n, {"strName": e["name"], "fX": e["x"], "fY": e["y"], "fRotation": e.get("rot", 0), "aCondOverrides": conds})
            p.index, p.added, p.entry = 10 ** 6 + n, True, e
            self.added.append(p)
            waiting.append(p)
        # Each goes in as soon as it fits, as a fitter would do it: a door before the pump in its end, a bottle before its head.
        while waiting:
            fits_now = [p for p in waiting if not grid.fit(p)]
            for p in fits_now[:1] or waiting:
                if not fits_now:
                    self.unfit.append("%s at %g,%g turned %d does not fit by the game's rules: %s" % (p.kind.name, p.x, p.y, turn(p.src["fRotation"]), "; ".join(grid.fit(p)[:4])))
                grid.put(p)
                waiting = [q for q in waiting if q is not p]
        self.rooms = grid.rooms()
        self.of_tile = {t: i for i, r in enumerate(self.rooms) for t in r["tiles"]}
        self.new = self.added + self.moved

    def room(self, x, y):
        return self.of_tile.get(self.grid.index(x, y), -1)

    def kind(self, i):
        return self.rooms[i]["kind"] if i >= 0 else "no room"

    def came_from(self, base):
        """Which of the base's rooms each room was: the one it shares most tiles with; -1 for a new one (the smaller part of a room cut in two)."""
        pairs = sorted(((len(set(r["tiles"]) & set(b.get("aTiles") or [])), -i, -j) for i, r in enumerate(self.rooms) for j, b in enumerate(base["aRooms"])), reverse=True)
        out, used = {}, set()
        for n, i, j in pairs:
            if n and -i not in out and -j not in used:
                out[-i] = -j
                used.add(-j)
        return [out.get(i, -1) for i in range(len(self.rooms))]


def shape_of(world, base, v):
    a = Applied(world, base, v)
    moved = [dict(e, x=e["to"][0], y=e["to"][1], rot=e["to"][2]) for e in v.get("move", [])]
    rects = [footprint_rect(world, e["name"], e["x"], e["y"], e.get("rot", 0)) for part in (v.get("remove", []), v.get("move", []), moved, v.get("add", []), v.get("set", [])) for e in part]
    out = {"cols": base["nCols"], "rows": base["nRows"], "origin": [base["vShipPos"]["x"], base["vShipPos"]["y"]],
           "rooms": rooms_key(base), "region": region_key(base, rects), "rects": rects}
    after = []
    for r, j in zip(a.rooms, a.came_from(base)):
        b = base["aRooms"][j] if j >= 0 else {}
        if sorted(b.get("aTiles") or []) != r["tiles"] or b.get("roomSpec") != r["kind"]:
            after.append({"from": j, "kind": r["kind"], "tiles": r["tiles"]})
    if after:
        out["after"] = sorted(after, key=lambda r: (r["from"] < 0, r["from"]))
    return out


class Result:
    def __init__(self, name, expected=False):
        self.name, self.fails, self.notes, self.heat, self.heat_after = name, [], [], [], None
        self.word = "refused" if expected else "FAIL"

    def fail(self, msg):
        self.fails.append(msg)
        print("  %s  %s" % (self.word, msg))

    def ok(self, msg):
        print("  pass  " + msg)

    def check(self, cond, msg, detail=None):
        if cond:
            self.ok(msg)
        else:
            self.fail(msg + (": " + detail if detail else ""))


def where(p):
    return "%s at %g,%g" % (p.kind.name.strip(), p.x, p.y)


def check_layout(world, a, res):
    """What the author's reviews of the refits ask of any layout, beyond the game's own placing rules (STAGE-A.md, section 8)."""
    grid, before = a.grid, a.before
    solid = ("IsObstruction", "IsFixture", "IsWallDeco", "IsItemTile")
    mine = [(p, {t for t, c in cells(world, p).items() if any(k in c for k in solid)}) for p in a.new]

    # Doorways: the opening, the frame either side of it and the step in front of and behind it.
    bad = []
    for d in grid.placed:
        opening = grid.opening(d)
        if not opening:
            continue
        door = cells(world, d)
        near = {n for t in opening for n in beside(t)}
        frame = {t for t in near if t in door}
        steps = {t for t in near if t not in door and not grid.has(t, "IsWall")}
        for p, tiles in mine:
            for part, what in ((set(opening), "the opening"), (frame, "the frame"), (steps, "the step")):
                if p is not d and tiles & part:
                    bad.append("%s is on %s of the door at %g,%g (%s)" % (where(p), what, d.x, d.y, " ".join("%d,%d" % t for t in sorted(tiles & part))))
    res.check(not bad, "nothing put in or moved is on a door's opening, its frame or the step either side", "; ".join(bad))

    # One reclaimer a lock: an L-pump replaces the stock pump that bottles the lock's air, and the canister it fills.
    def bottling(g):
        out = []
        for q in g.placed:
            ends = g.gas_ends(q)
            if ends and not q.kind.name.startswith("ItmTsLPump"):
                for near, far in (ends, ends[::-1]):
                    out += [(q, near, c) for c in g.vessels(far) if "IsVessel01" in world.starting(c.kind.name)]
        return out
    beside_it = []
    for p in a.added:
        if p.kind.name.startswith("ItmTsLPump"):
            lock = a.room(*grid.gas_ends(p)[0])
            beside_it += ["%s stands beside the stock %s, which bottles the same lock's air" % (where(p), where(q)) for q, near, _ in bottling(grid) if a.room(*near) == lock]
    res.check(not beside_it, "no L-pump stands beside a stock pump doing the same job for the same lock", "; ".join(beside_it))
    fed = {id(c) for _, _, c in bottling(grid)}
    orphans = [c for _, _, c in bottling(before) if any(q.index == c.index and id(q) not in fed for q in grid.placed)]
    res.check(not orphans, "no collection canister is left without the pump that filled it", ", ".join(where(c) for c in orphans))

    # Tanks, fittings and crates stand against a wall or a stock machine, or against one of ours that does.
    stands = {}
    for p, tiles in mine:
        if stands_on_deck(world, p) and not any(grid.has(t, "IsWall") for t in tiles):
            stands.update((t, p) for t in tiles)
    firm = {t for t in grid.conds if t not in stands and (grid.has(t, "IsWall") or grid.has(t, "IsObstruction"))}
    held, more = set(), True
    while more:
        now = {p for t, p in stands.items() if p not in held and any(n in firm or stands.get(n) in held for n in beside(t))}
        held, more = held | now, bool(now)
    loose = sorted({where(p) for p in stands.values() if p not in held})
    res.check(not loose, "nothing put in or moved stands loose in the middle of a deck", ", ".join(loose))

    # Lights and alarms: nothing of ours drawn over one.
    over = []
    for p, tiles in mine:
        for t in sorted(tiles):
            for q in grid.at(t):
                s = world.starting(q.kind.name)
                if q is p or not ("IsLightSource" in s or "IsAlarm2" in s) or world.starting(p.kind.name).keys() & {"IsLightSource", "IsAlarm2"}:
                    continue
                if p.kind.z >= q.kind.z:
                    over.append("%s covers the %s" % (where(p), where(q)))
                else:
                    res.notes.append("%s stands under the %s, which stays in view" % (where(p), where(q)))
    res.check(not over, "nothing put in or moved covers a light or an alarm", "; ".join(over))

    # Power: what had it still has it, and what is put in or moved has it.
    live0, live1 = before.powered(), grid.powered()
    fed = lambda g, live, p: any(t in live for t in g.power_points(p))
    lost = [q for q in grid.placed if not q.added and before.power_points(before.by_index[q.index]) and fed(before, live0, before.by_index[q.index]) and not fed(grid, live1, q)]
    res.check(not lost, "everything stock on a live conduit is still on one (%d conduit tiles live, %d before)" % (len(live1), len(live0)), ", ".join(where(q) for q in lost[:6]))
    dark = [p for p in a.new if grid.power_points(p) and not fed(grid, live1, p)]
    res.check(not dark, "everything put in or moved that needs power is on a live conduit", ", ".join(where(p) for p in dark))


def check_cooling(world, a, res, v):
    """The coolers, radiators, pumps and evaporators put in, by the mod's own link rules; a cooler kept where there was one;
    and the heat of every room they change, before and after. Returns a line for each, for the report."""
    grid, work = a.grid, []
    marks = lambda p: world.starting(p.kind.name.strip())
    kind = lambda p: next((k for k in (COOLER, RADIATOR, PUMP, EVAPORATOR) if any(c.startswith(k) for c in marks(p))), None)
    ours = [(p, kind(p)) for p in a.new if kind(p)]
    if not ours and not any("IsCooler" in marks(p) for p in a.new + a.gone):
        return work
    heat = Heat(world, grid, a.rooms)
    was = Heat(world, a.before, a.before.rooms())
    c = heat.coolant
    res.heat_after = heat
    void = {t for r in a.rooms if r["void"] for t in r["tiles"]}
    base_of = a.came_from(world.data.ship(v["base"]))
    panel_id = {part_id(v["name"], n): p for n, p in enumerate(a.added)}
    panel_id.update((p.src.get("strID"), p) for p in grid.placed if not p.added)

    for p, k in ours:
        me, at = c.of.get(id(p)), where(p)
        if k == COOLER:
            face = grid.point(p, "use")
            i = a.room(*face)
            res.check(grid.walkable(face) and i >= 0 and not a.rooms[i]["void"], "%s has a clear face into an airtight room" % at, "its face is at %d,%d" % face)
            r, e = c.linked(p)
            kg = c.ammonia(c.part_of[e.to])[1] if e else 0.0
            good = [l for l in (r, e if kg else None) if l and l.flows]
            stuck = [l for l in (r, e) if l and not l.flows]
            res.check(good, "%s can send its heat to a radiator or a fuelled evaporator" % at,
                      "its coolant stops at %s, which has no power" % where(c.part_of[stuck[0].pump]) if stuck else
                      "%s, all it reaches, has no ammonia" % where(c.part_of[e.to]) if e else "none is free within %d wall tiles, or %d by way of a pump" % (cool.REACH, cool.PUMPED_REACH))
            input_id = panel_of(p, a, v).get("strInput01")
            sensor = panel_id.get(input_id)
            felt = a.room(int(round(sensor.x)), int(round(sensor.y))) if sensor and "IsAlarmTemp" in marks(sensor) else None
            res.check(felt is not None and felt == i, "%s follows a thermostat that feels the room it cools" % at,
                      "its panel names none" if felt is None else "%s feels the %s" % (where(sensor), a.kind(felt)))
            got, drawn, hot = c.works(p)
            line = "%s at %g,%g cools the %s: up to %.0f W for %.0f W" % (p.kind.name, p.x, p.y, a.kind(i), got, drawn)
            for l in (r, e):
                if l:
                    line += "; %d wall tiles%s to the %s at %g,%g" % (l.length, " by way of the pump at %g,%g" % (c.part_of[l.pump].x, c.part_of[l.pump].y) if l.pump else "",
                                                                      "radiator" if l is r else "evaporator", c.part_of[l.to].x, c.part_of[l.to].y)
            if r and hot:
                line += "; radiator at %.0f K" % hot
                need = heat.taken.get(i, 0.0)
                if got >= need > 0 and e is None:
                    line += "; holds its room with full sun on the radiator %s" % sun_limit(c, p, need)
            work.append(line)
        elif k == RADIATOR:
            bad = outside(grid, void, c.row(p, 0))
            res.check(not bad, "%s has clear hull tiles outside" % at, "; ".join(bad))
            res.check(any(l.to is me for l in c.links), "%s serves a cooler" % at, "no cooler's coolant reaches it")
            work.append("%s at %g,%g keeps %.0f%% of its view of space" % (p.kind.name, p.x, p.y, 100 * c.view(p)))
        elif k == PUMP:
            res.check(any(l.pump is me for l in c.links), "%s is on the link it serves" % at, "no cooler's coolant goes by way of it")
        else:
            bad = outside(grid, void, [grid.point(p, "TsVent")])
            res.check(not bad, "%s vents into clear space" % at, "; ".join(bad))
            v0, kg = c.ammonia(p)
            res.check(kg > 0, "%s has ammonia on its feed tile" % at, "%s holds none it can use" % where(v0) if v0 else "there is no canister at %d,%d" % grid.point(p, "TsFeed"))
            res.check(any(l.to is me for l in c.links), "%s serves a cooler" % at, "no cooler's coolant reaches it")
            for l in c.links:
                if l.to is me and kg:
                    watts = cooler_plate(marks(c.part_of[l.cooler]))
                    work.append("%s at %g,%g has %.0f kg of ammonia: %.0f hours with its cooler flat out" % (p.kind.name, p.x, p.y, kg, kg * BOIL_HEAT / watts / 3600))

    # Rooms: one that had a cooler keeps one, and what the changes do to its heat.
    for i, r in enumerate(a.rooms):
        j = base_of[i]
        if i not in heat.shape or j not in was.shape:
            continue
        can0, can1 = was.can[j], heat.can[i]
        if was.coolers[j]:
            res.check(heat.coolers[i], "the %s keeps a cooler" % r["kind"], "it had %s" % ", ".join(where(p) for p in was.coolers[j]))
        if [where(p) for p in was.coolers[j]] == [where(p) for p in heat.coolers[i]] and abs(can0 - can1) < 1.0:
            continue
        work.append("heat before: " + was.lines([j])[0])
        work.append("heat after:  " + heat.lines([i])[0])
        work.append("  (steady, in shade, everything on all the time, by Ad Aspera's sums)")
        res.heat.append({"room": i, "gear": (was.shape[j]["gear"], heat.shape[i]["gear"]), "bare": was.bare[j], "air": (was.air[j], heat.air[i])})
    return work


def check_peroxide(world, a, res):
    """The peroxide generators put in: an open vent, a tank of peroxide on the feed tile, and their power into a conduit that has a
    battery on it. A refit with a recovery condenser would need Coolant to know it first. Returns a line for each."""
    grid, work = a.grid, []
    void = {t for r in a.rooms if r["void"] for t in r["tiles"]}
    live = grid.powered()                              # what the batteries reach: a stopped generator counts for nothing
    for p in a.new:
        if "IsTsPeroxideGen" not in world.starting(p.kind.name):
            continue
        at = where(p)
        bad = outside(grid, void, [grid.point(p, "TsVent")])
        res.check(not bad, "%s vents into clear space" % at, "; ".join(bad))
        feed = grid.point(p, "TsFeed")
        tank = next((q for q in grid.at(feed) if "IsTsPeroxideTank" in world.starting(q.kind.name)), None)
        kg = (tank.entry.get("conds") or {}).get("StatTsPeroxide", 0.0) if tank and tank.added else 0.0
        res.check(kg > 0, "%s has peroxide in a tank against it" % at, "the tank holds none" if tank else "there is no tank at %d,%d" % feed)
        out = grid.point(p, "PowerOutput")
        res.check(out in live, "%s feeds the conduit the batteries are on" % at, "the wall tile behind its cable box, %d,%d, is on none" % out)
        stored = sum(world.starting(q.kind.name).get("StatPowerMax", 0.0) for q in grid.placed if "IsPowerStorage" in world.starting(q.kind.name))
        work.append("%s at %g,%g has %.0f kg of peroxide: %.1f hours, %.1f kWh; the ship's batteries hold %.2f kWh" % (p.kind.name, p.x, p.y, kg, kg / 36.0, kg / 10.0, stored))
    return work


def panel_of(p, a, v):
    """A part's own panel keys: as the recipe lays them for a part put in, else as its ship file has them."""
    if p.added:
        n = next(n for n, q in enumerate(a.added) if q is p)
        return {k: panel_value(a, v, n, val) for k, val in (p.entry.get("panel") or {}).items()}
    for m in p.src.get("aGPMSettings") or []:
        if m["strName"] == "Panel A":
            d = m["dictGUIPropMap"]
            return dict(zip(d[::2], d[1::2]))
    return {}


def panel_value(a, v, n, val):
    """ShipVariations.PanelValue: "@self" is the part's own id, "@NAME" that of the one NAME the recipe puts in, "@NAME@x,y"
    that of the base's own NAME there; None when that part is not there."""
    if val == "@self":
        return part_id(v["name"], n)
    if not val.startswith("@"):
        return val
    at = val[1:].split("@")
    if len(at) == 1:
        hits = [part_id(v["name"], m) for m, e in enumerate(v["add"]) if e["name"] == at[0]]
    else:
        x, y = [float(t) for t in at[1].split(",")]
        hits = [p.src.get("strID") for p in a.before.placed if p.src["strName"] == at[0] and abs(p.x - x) < 0.01 and abs(p.y - y) < 0.01]
    return hits[0] if len(hits) == 1 else None


def sun_limit(c, p, need):
    """How near the sun a cooler still takes this many watts with its radiator square to it."""
    lo, hi = 0.05, 5.0
    if c.works(p, hi)[0] < need:
        return "nowhere inside 5 AU"
    for _ in range(40):
        mid = 0.5 * (lo + hi)
        if c.works(p, mid)[0] >= need:
            hi = mid
        else:
            lo = mid
    return "from %.2f AU out" % hi


def build(world, v, res):
    """The variation as the mod builds it (ShipVariations.Build), with every check the mod cannot make at load."""
    base = world.data.ship(v["base"])
    if base.get("strName") != v["base"]:
        res.fail("no stock template called %s" % v["base"])
        return None
    shape = v.get("shape")
    want = shape_of(world, base, v)
    if not shape:
        res.fail("no shape block (run with --shape)")
        return None
    res.check(shape.get("cols") == want["cols"] and shape.get("rows") == want["rows"] and shape.get("origin") == want["origin"],
              "the base's grid is the one the recipe was drawn on (%dx%d from %s)" % (want["cols"], want["rows"], want["origin"]))
    res.check(shape.get("rooms") == want["rooms"], "the base's rooms are the ones it was drawn on")
    res.check(shape.get("rects") == want["rects"] and shape.get("region") == want["region"], "the base's parts where it is fitted are the ones it was drawn on (%d areas)" % len(want["rects"]))

    a = Applied(world, base, v)
    grid, before, added, moved, gone = a.grid, a.before, a.added, a.moved, a.gone
    for p in a.problems:
        res.fail(p)
    if a.problems:
        return None
    res.ok("every part taken out (%d) or moved (%d) is in the base, alone and holding nothing" % (len(gone), len(moved)))
    res.check(not a.unfit, "every part put in (%d) or moved (%d) fits by the game's own placing rules" % (len(added), len(moved)), "; ".join(a.unfit))

    # nothing overlaps: no tile with two parts on the same layer, where one of them is ours
    def layers(q, t):
        out = set()
        for tx, ty, loot in q.tiles:
            if (tx, ty) != t:
                continue
            c = world.data.loot_conds(loot, {})
            if loot.startswith("TILTsHead"):
                out.add("head on a bottle")
            elif c.get("IsFixture", 0) > 0 or c.get("IsItemTile", 0) > 0:   # a wall's own block is not a fixture: wall-mounted parts sit in it
                out.add("fixture")
            if c.get("IsWallDeco", 0) > 0:
                out.add("wall fitting")
        return out
    clash = []
    for p in a.new:
        for t in sr.footprint(p):
            for q in grid.at(t):
                both = layers(p, t) & layers(q, t) if q is not p else None
                if both:
                    clash.append("%s and %s on %d,%d (%s)" % (p.kind.name, q.kind.name.strip(), t[0], t[1], ", ".join(sorted(both))))
    res.check(not clash, "nothing overlaps (no tile holds two fixtures, two wall fittings or two heads)", "; ".join(clash[:4]))

    # rooms: worked out from the parts, as the game does when it spawns the ship
    stock = before.rooms()
    res.check([(sorted(r["aTiles"]), bool(r["bVoid"]), r["roomSpec"]) for r in base["aRooms"]] == [(r["tiles"], r["void"], r["kind"]) for r in stock],
              "the base's rooms, worked out from its parts, are the ones its file lists (%d)" % len(stock))
    after = [dict(strID=r["strID"], bVoid=r["bVoid"], aTiles=r["aTiles"], roomSpec=r["roomSpec"], roomValue=r.get("roomValue", 0.0)) for r in base["aRooms"]]
    for r in shape.get("after") or []:
        old = after[r["from"]] if r["from"] >= 0 else {"strID": part_id(v["name"], NEW_ROOM + len(after)), "bVoid": False, "roomValue": 0.0}
        new = dict(old, aTiles=r["tiles"], roomSpec=r["kind"])
        if r["from"] >= 0:
            after[r["from"]] = new
        else:
            after.append(new)
    listed = lambda rooms: sorted((sorted(r["aTiles"]), bool(r["bVoid"]), r["roomSpec"]) for r in rooms)
    made = sorted((r["tiles"], r["void"], r["kind"]) for r in a.rooms)
    changed = [r["kind"] + (" (new)" if r["from"] < 0 else "") + ", %d tiles" % len(r["tiles"]) for r in shape.get("after") or []]
    res.check(listed(after) == made, "the rooms the parts make are exactly the ones the recipe expects (%s)" % ("changed: " + "; ".join(changed) if changed else "the base's own"))
    open0 = {t for r in stock if r["void"] for t in r["tiles"]}
    leaks = [r for r in a.rooms if r["void"] and not set(r["tiles"]) <= open0]
    res.check(not leaks, "every room is airtight but the ones that were open to space before (%d of %d airtight)" % (sum(1 for r in a.rooms if not r["void"]), len(a.rooms)),
              ", ".join("%s, %d tiles, is open to space" % (r["kind"], len(r["tiles"])) for r in leaks))
    if len(after) != len(a.rooms):
        return None

    check_layout(world, a, res)

    uses = lambda q: any(s.startswith("use,") for s in q.kind.co.get("mapPoints") or [])
    live0 = before.reach(before.helm()) if before.helm() else set()
    stock_reach = {q.index for q in before.placed if uses(q) and reachable(before, live0, q)}
    start = grid.helm()
    live = grid.reach(start) if start else set()
    res.check(start is not None, "the crew's start (the helm) is found, at %s" % (start,))
    unreached = [p for p in a.new if (uses(p) or stands_on_deck(world, p)) and not reachable(grid, live, p)]
    res.check(not unreached, "everything put in or moved that the crew works or takes from can be reached from the helm (a walkable tile next to its use point)", ", ".join(where(p) for p in unreached))
    lost = [q for q in grid.placed if not q.added and q.index in stock_reach and not reachable(grid, live, q)]
    res.check(not lost, "nothing stock that the crew could reach before is out of reach now (%d stock parts checked)" % len(stock_reach), ", ".join(where(q) for q in lost[:6]))

    inside = lambda r, tiles: any(grid.index(*t) in set(r["tiles"]) for t in tiles)
    halls = [r for r in a.rooms if not r["void"] and inside(r, live0)]
    shut = [r["kind"] for r in halls if not inside(r, live)]
    beside = lambda q, tiles: any(abs(t[0] - x) + abs(t[1] - y) == 1 for x, y in sr.footprint(q) for t in tiles)       # a bunk is an obstruction: got into from any side of it
    bunks = [q for q in grid.placed if q.kind.name.startswith("ItmBed") and beside(q, live0)]
    lone = [where(q) for q in bunks if not beside(q, live)]
    res.check(not shut and not lone, "every airtight room and every bunk the crew could walk to before can still be walked to (rooms: %d of %d, bunks: %d of %d)" % (
        len(halls), sum(1 for r in a.rooms if not r["void"]), len(bunks), sum(1 for q in grid.placed if q.kind.name.startswith("ItmBed"))), ", ".join(shut + lone))
    cut = {t for t in live0 if grid.walkable(t)} - live
    if cut:
        print("      clear tiles closed in by the refit: " + " ".join("%d,%d" % t for t in sorted(cut)))

    # what each fitting does here
    work = check_cooling(world, a, res, v) + check_peroxide(world, a, res)
    def inputs_on(t, out_too=False):
        got = []
        for q in grid.placed:
            for n, x, y in grid.gas_points(q):
                if (n.startswith("GasInput") or (out_too and n.startswith("GasOutput"))) and (int(round(x)), int(round(y))) == t and q.kind.name.find("ItmTsCoupler") < 0:
                    got.append("%s %s" % (q.kind.name.strip(), n))
        return got
    def end(t):
        got = grid.vessels(t)
        return got[0].kind.name if got else "the %s room" % a.kind(a.room(*t))
    for p in a.new:
        nm = p.kind.name
        mark = world.starting(nm)
        if any(k in mark for k in ("IsTsCouplerCross", "IsTsCouplerBar", "IsTsPriorityCross", "IsTsPriorityBar", "IsTsSwitchConn")):
            outlet = grid.point(p, "TsOutlet")
            ports = [grid.point(p, "TsPort%d" % i) for i in (1, 2, 3)]
            on = [(i + 1, grid.vessel(t)) for i, t in enumerate(ports) if t]
            feeds = inputs_on(outlet, True)
            taps = ["IsTsTapOpen%d" % i for i in (1, 2, 3) if (p.entry.get("conds") or {}).get("IsTsTapOpen%d" % i)]
            work.append("%s at %g,%g feeds %s from %s%s" % (nm, p.x, p.y, ", ".join(feeds) or "NOTHING",
                        ", ".join("port %d: %s" % (i, q.kind.name if q else "empty") for i, q in on),
                        ("; open: " + ", ".join(taps)) if "Coupler" in nm else ""))
            for i, t in enumerate(ports):
                if t and len(grid.vessels(t)) > 1:
                    res.fail("%s at %g,%g: port %d (%d,%d) finds more than one vessel (%s), so which one the game takes is not certain"
                             % (nm, p.x, p.y, i + 1, t[0], t[1], ", ".join(q.kind.name for q in grid.vessels(t))))
            if not feeds:
                res.fail("%s at %g,%g has no consumer's input or pump's delivery on its tile" % (nm, p.x, p.y))
            if not any(q for _, q in on):
                res.fail("%s at %g,%g has no bottle on any port" % (nm, p.x, p.y))
            if "Coupler" in nm and not taps:
                res.fail("%s at %g,%g has every tap shut (taps start shut; open them with IsTsTapOpen1-3)" % (nm, p.x, p.y))
        elif "IsTsSplitter" in mark:
            src = grid.vessel(grid.point(p, "TsSource"))
            if len(grid.vessels(grid.point(p, "TsSource"))) > 1:
                res.fail("%s at %g,%g stands on more than one vessel" % (nm, p.x, p.y))
            outs = [(i, inputs_on(grid.point(p, "TsOut%d" % i))) for i in (1, 2)]
            work.append("%s at %g,%g presents %s to %s" % (nm, p.x, p.y, src.kind.name if src else "NOTHING", "; ".join("tap %d: %s" % (i, ", ".join(f) or "nothing") for i, f in outs)))
            if not src:
                res.fail("%s at %g,%g stands on no bottle" % (nm, p.x, p.y))
            if not any(f for _, f in outs):
                res.fail("%s at %g,%g presents its bottle to no consumer" % (nm, p.x, p.y))
        elif "IsTsRefiller" in mark:
            src = grid.vessel(grid.point(p, "TsSource"))
            if len(grid.vessels(grid.point(p, "TsSource"))) > 1:
                res.fail("%s at %g,%g stands on more than one vessel" % (nm, p.x, p.y))
            o2 = src is not None and ("IsVesselO2" in world.starting(src.kind.name) or "O2" in src.kind.name)
            shared = inputs_on(grid.point(p, "TsSource"))
            work.append("%s at %g,%g fills suit bottles from %s%s" % (nm, p.x, p.y, src.kind.name if src else "NOTHING", ", which also feeds " + ", ".join(shared) if shared else ""))
            res.check(o2, "the refiller at %g,%g stands on an oxygen vessel" % (p.x, p.y))
        elif "IsTsVentTarget" in mark:
            out = grid.point(p, "TsOutside")
            use = grid.point(p, "use")
            wall = ((use[0] + out[0]) // 2, (use[1] + out[1]) // 2)
            outside = not grid.exists(out) or (a.room(*out) >= 0 and a.rooms[a.room(*out)]["void"])
            work.append("%s at %g,%g vents through %s to %s" % (nm, p.x, p.y, wall, "space" if outside else "a room"))
            res.check(outside and grid.has(wall, "IsWall"), "the vent target at %g,%g has an outer wall behind it and space beyond" % (p.x, p.y))
        elif "IsCooler" in mark or "IsTsCoolant" in mark:
            pass                                       # check_cooling
        elif grid.gas_ends(p):
            draw, give = grid.gas_ends(p)
            rin, rout = a.room(*draw), a.room(*give)
            work.append("%s at %g,%g pumps from %s at %d,%d to %s at %d,%d" % ((nm, p.x, p.y, end(draw)) + draw + (end(give),) + give))
            res.check(rin >= 0 and rout >= 0 and rin != rout, "the %s at %g,%g pumps from one room into another (%s to %s)" % ("L-pump" if nm.startswith("ItmTsLPump") else "pump", p.x, p.y, a.kind(rin), a.kind(rout)))
        else:
            g = world.gas(nm, p.entry.get("conds"))
            if g and p.added:
                work.append("%s at %g,%g holds %s" % (nm, p.x, p.y, ", ".join("%.0f kg %s" % (MOLAR.get(k, 0) * m, k) for k, m in g.items() if m > 0) or "nothing"))
    for q, e in a.sets:
        work.append("%s at %g,%g set: %s" % (q.kind.name.strip(), q.x, q.y, ", ".join("%s=%g" % kv for kv in (e.get("conds") or {}).items())))

    # the variation itself, as ShipVariations.Build makes it
    out = json.loads(json.dumps(base))
    out["strName"], out["model"] = v["name"], v["model"]
    if v.get("description"):
        out["description"] = v["description"]
    index_of = lambda x, y: grid.index(float(x), float(y))
    was = {t: i for i, r in enumerate(base["aRooms"]) for t in r.get("aTiles") or []}
    now = {t: i for i, r in enumerate(after) for t in r["aTiles"]}
    gone_idx, moved_to = {p.index for p in gone}, {q.index: q for q in moved}
    items, worth, mass = [], [0.0] * len(after), 0.0
    for i, it in enumerate(out["aItems"]):
        counts = top_level(it) and world.installed(it["strName"])
        r0 = was.get(index_of(it.get("fX", 0), it.get("fY", 0)), -1) if counts else -1
        r1 = -1
        if i in gone_idx:
            mass -= world.mass(it["strName"])
        else:
            items.append(it)
            if i in moved_to:
                it["fX"], it["fY"], it["fRotation"] = moved_to[i].entry["to"]
            r1 = now.get(index_of(it.get("fX", 0), it.get("fY", 0)), -1) if counts else -1
        if r0 != r1:
            price = world.price(it["strName"], overrides_of(it))
            if r0 >= 0:
                worth[r0] -= price
            if r1 >= 0:
                worth[r1] += price
    for q, e in a.sets:
        it = out["aItems"][q.index]
        before_price = world.price(it["strName"], overrides_of(it))
        ov = it.get("aCondOverrides") or []
        for c, val in (e.get("conds") or {}).items():
            hit = [d for d in ov if d["CondName"] == c]
            if hit:
                hit[0]["Amount"], hit[0]["NegativeValue"] = abs(val), val < 0
            else:
                ov.append({"CondName": c, "Chance": 1.0, "Amount": abs(val), "NegativeValue": val < 0})
        it["aCondOverrides"] = ov
        r = now.get(index_of(it.get("fX", 0), it.get("fY", 0)), -1)
        if r >= 0:
            worth[r] += world.price(it["strName"], overrides_of(it)) - before_price
    rows = []
    for n, p in enumerate(added):
        e = p.entry
        it = {"strName": e["name"], "fX": e["x"], "fY": e["y"], "fRotation": e.get("rot", 0), "strID": part_id(v["name"], n), "aCondOverrides": p.src["aCondOverrides"] or None}
        if e.get("panel"):
            it["aGPMSettings"] = [{"strName": "Panel A", "dictGUIPropMap": [s for k, val in e["panel"].items() for s in (k, panel_value(a, v, n, val))]}]
        items.append(it)
        m, pr = world.mass(e["name"]), world.price(e["name"], e.get("conds"))
        mass += m
        r = now.get(index_of(e["x"], e["y"]), -1) if world.installed(e["name"]) else -1
        if r >= 0:
            worth[r] += pr
        rows.append((e["name"], m, pr, after[r]["roomSpec"] if r >= 0 else "no room"))
    out["aItems"] = items
    for i, r in enumerate(after):
        is1 = world.value_factor(r["roomSpec"])
        was1 = world.value_factor(base["aRooms"][i].get("roomSpec")) if i < len(base["aRooms"]) else is1
        r["roomValue"] = r["roomValue"] / was1 * is1 + worth[i] * is1
    out["aRooms"] = after
    out["fShallowMass"] = base["fShallowMass"] + mass
    v0 = sum(r.get("roomValue", 0.0) for r in base["aRooms"])
    v1 = sum(r["roomValue"] for r in out["aRooms"])
    res.mass, res.value0, res.value1, res.rows, res.work, res.removed = mass, v0, v1, rows, work, [(p.kind.name.strip(), world.mass(p.kind.name), world.price(p.kind.name)) for p in gone]
    res.base_mass, res.grid, res.added, res.gone, res.moved, res.base, res.applied = base["fShallowMass"], grid, added, gone, moved, base, a
    return out


# ---------------------------------------------------------------- pictures

def picture(world, v, res, path):
    from PIL import Image, ImageDraw, ImageFont
    grid, base = res.grid, res.base
    rects = v["shape"]["rects"]
    x0 = min(min(q[0], q[2]) for q in rects) - 3
    x1 = max(max(q[0], q[2]) for q in rects) + 3
    y0 = min(min(q[1], q[3]) for q in rects) - 3
    y1 = max(max(q[1], q[3]) for q in rects) + 3
    T = 28
    W, H = (x1 - x0 + 1) * T, (y1 - y0 + 1) * T
    font = ImageFont.load_default(size=13)
    small = ImageFont.load_default(size=10)
    legend = 18 * (len(res.added) + len(res.gone) + len(res.moved) + 7)
    img = Image.new("RGB", (max(W, 760), H + legend + 40), (22, 24, 28))
    d = ImageDraw.Draw(img)
    px = lambda x, y: ((x - x0) * T, (y1 - y) * T + 30)
    d.text((6, 6), "%s: %s (from %s)" % (v["name"], v.get("job", ""), v["base"]), fill=(235, 235, 235), font=font)
    for x in range(x0, x1 + 1):
        for y in range(y0, y1 + 1):
            t = (x, y)
            X, Y = px(x, y)
            if not grid.exists(t):
                col = (14, 16, 20)
            elif grid.has(t, "IsPortal"):
                col = (150, 110, 60)
            elif grid.has(t, "IsWall"):
                col = (70, 76, 88)
            elif grid.has(t, "IsObstruction") and grid.has(t, "IsFixture"):
                col = (104, 108, 116)
            else:
                col = (168, 170, 166)
            r = res.applied.room(x, y)
            if grid.exists(t) and r >= 0 and res.applied.rooms[r]["void"] and col == (168, 170, 166):
                col = (118, 122, 128)                 # deck open to space
            d.rectangle([X, Y, X + T - 1, Y + T - 1], fill=col, outline=(30, 32, 36))
    # stock vessels and consumer inputs
    for q in grid.placed:
        if q.added:
            continue
        if grid.vessel((int(round(q.x)), int(round(q.y)))) is q:
            fp = sr.footprint(q)
            xs, ys = [t[0] for t in fp], [t[1] for t in fp]
            if min(xs) <= x1 and max(xs) >= x0 and min(ys) <= y1 and max(ys) >= y0:
                X0, Y0 = px(min(xs), max(ys))
                X1, Y1 = px(max(xs), min(ys))
                d.rectangle([X0 + 3, Y0 + 3, X1 + T - 4, Y1 + T - 4], outline=(110, 170, 230), width=2)
        for n, x, y in grid.points(q):
            if n.startswith("GasInput") or n.startswith("GasOutput"):
                tx, ty = int(round(x)), int(round(y))
                if x0 <= tx <= x1 and y0 <= ty <= y1:
                    X, Y = px(tx, ty)
                    c = (240, 200, 60) if n.startswith("GasInput") else (230, 120, 60)
                    d.ellipse([X + T // 2 - 4, Y + T // 2 - 4, X + T // 2 + 4, Y + T // 2 + 4], outline=c, width=2)
    for i, p in enumerate(res.gone):
        fp = sr.footprint(p)
        for t in fp:
            X, Y = px(*t)
            d.line([X + 4, Y + 4, X + T - 5, Y + T - 5], fill=(220, 60, 60), width=3)
            d.line([X + T - 5, Y + 4, X + 4, Y + T - 5], fill=(220, 60, 60), width=3)
    for q in res.moved:
        for p, w in ((q.was, 1), (q, 3)):                 # thin where it was, thick where it is
            for t in sr.footprint(p):
                X, Y = px(*t)
                d.rectangle([X + 2, Y + 2, X + T - 3, Y + T - 3], outline=(250, 180, 60), width=w)
    for i, p in enumerate(res.added):
        fp = sr.footprint(p)
        xs, ys = [t[0] for t in fp], [t[1] for t in fp]
        X0, Y0 = px(min(xs), max(ys))
        im = world.data.png(p.kind.img)
        if im is None and p.kind.img and os.path.exists(os.path.join(ART, p.kind.img + ".png")):
            im = Image.open(os.path.join(ART, p.kind.img + ".png")).convert("RGBA")
        if im is not None:
            im = sr.rotated(im, p.angle)
            im = im.resize((max(1, im.width * T // 16), max(1, im.height * T // 16)), Image.NEAREST)
            cx, cy = px(p.x, p.y)
            img.paste(im, (int(round(cx + T / 2.0 - im.width / 2.0)), int(round(cy + T / 2.0 - im.height / 2.0))), im)
        X1, Y1 = px(max(xs), min(ys))
        d.rectangle([X0 + 1, Y0 + 1, X1 + T - 2, Y1 + T - 2], outline=(90, 220, 120), width=2)
        d.text((X0 + 3, Y0 + 2), str(i + 1), fill=(255, 255, 255), font=small)
    y = H + 40
    for i, p in enumerate(res.added):
        d.text((8, y), "%d  %s at %g,%g, turned %d" % (i + 1, p.kind.name, p.x, p.y, turn(p.src.get("fRotation", 0))), fill=(150, 230, 160), font=font)
        y += 18
    for p in res.gone:
        d.text((8, y), "x  %s taken out, at %g,%g" % (p.kind.name.strip(), p.x, p.y), fill=(230, 120, 120), font=font)
        y += 18
    for q in res.moved:
        d.text((8, y), ">  %s moved from %g,%g to %g,%g" % (q.kind.name.strip(), q.was.x, q.was.y, q.x, q.y), fill=(250, 200, 110), font=font)
        y += 18
    d.text((8, y + 6), "light grey: floor; darker grey: deck open to space; slate: wall; brown: door; mid grey: fixed parts;", fill=(190, 190, 190), font=small)
    d.text((8, y + 20), "blue frame: stock vessel; yellow ring: gas input; orange ring: delivery; red cross: taken out; green: put in; amber: moved (thin where it was)", fill=(190, 190, 190), font=small)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.save(path)
    return path


# ---------------------------------------------------------------- survey

def survey(world, name, room=None, crop=None):
    ship = world.data.ship(name)
    grid = Grid(world, ship)
    print("%s: %s %s, %s; grid %dx%d from %s; %d parts, %d rooms; shallow mass %.0f kg; room value %.0f"
          % (ship["strName"], ship.get("make"), ship.get("model"), ship.get("designation"), ship["nCols"], ship["nRows"],
             (grid.sx, grid.sy), len(ship["aItems"]), len(ship.get("aRooms") or []), ship.get("fShallowMass", 0),
             sum(r.get("roomValue", 0) for r in ship.get("aRooms") or [])))
    for i, r in enumerate(ship.get("aRooms") or []):
        tiles = r.get("aTiles") or []
        xs = [grid.sx + t % grid.nc for t in tiles]
        ys = [grid.sy - t // grid.nc for t in tiles]
        free = sum(1 for t in tiles if grid.walkable((grid.sx + t % grid.nc, grid.sy - t // grid.nc)) and not grid.has((grid.sx + t % grid.nc, grid.sy - t // grid.nc), "IsFixture"))
        print("  room %d %-18s %s %4d tiles, %4d free floor, x %d..%d y %d..%d, value %.0f" % (i, r.get("roomSpec"), "void" if r.get("bVoid") else "    ", len(tiles), free,
              min(xs) if xs else 0, max(xs) if xs else 0, min(ys) if ys else 0, max(ys) if ys else 0, r.get("roomValue", 0)))
    if room:
        rooms = [i for i, r in enumerate(ship["aRooms"]) if (r.get("roomSpec") or "").lower() == room.split("#")[0].lower()]
        idx = int(room.split("#")[1]) - 1 if "#" in room else 0
        if not rooms or idx >= len(rooms):
            die("no room %s" % room)
        tiles = ship["aRooms"][rooms[idx]]["aTiles"]
        xs = [grid.sx + t % grid.nc for t in tiles]
        ys = [grid.sy - t // grid.nc for t in tiles]
        box = (min(xs) - 1, min(ys) - 1, max(xs) + 1, max(ys) + 1)
    elif crop:
        a = [int(v) for v in crop.split(",")]
        box = (min(a[0], a[2]), min(a[1], a[3]), max(a[0], a[2]), max(a[1], a[3]))
    else:
        box = (grid.sx, grid.sy - grid.nr + 1, grid.sx + grid.nc - 1, grid.sy)
    inputs = {}
    for q in grid.placed:
        for n, x, y in grid.points(q):
            if n.startswith("GasInput"):
                inputs[(int(round(x)), int(round(y)))] = "i"
            elif n.startswith("GasOutput"):
                inputs[(int(round(x)), int(round(y)))] = "o"
    vessels = set()
    for q in grid.placed:
        s = world.starting(q.kind.name)
        if "StatVolume" in s and "IsRoom" not in s:
            vessels |= sr.footprint(q)
    print("\nmap x %d..%d, y %d..%d. # wall  + door  . free floor  o fixed part  v gas vessel  i gas input  > delivery  ~ outer space in grid  (blank: no tile)" % box)
    print("      " + "".join(str(abs(x) % 10) for x in range(box[0], box[2] + 1)))
    for y in range(box[3], box[1] - 1, -1):
        row = []
        for x in range(box[0], box[2] + 1):
            t = (x, y)
            if t in inputs and inputs[t] == "i":
                ch = "i"
            elif t in inputs:
                ch = ">"
            elif t in vessels:
                ch = "v"
            elif not grid.exists(t):
                r = grid.room(x, y)
                ch = "~" if r >= 0 and ship["aRooms"][r].get("bVoid") else " "
            elif grid.has(t, "IsPortal"):
                ch = "+"
            elif grid.has(t, "IsWall"):
                ch = "#"
            elif grid.has(t, "IsObstruction") and grid.has(t, "IsFixture"):
                ch = "o"
            elif grid.has(t, "IsFixture"):
                ch = "o"
            else:
                ch = "."
            row.append(ch)
        print("%5d %s" % (y, "".join(row)))
    print("\ngas parts and their points:")
    for q in grid.placed:
        s = world.starting(q.kind.name)
        pts = [(n, x, y) for n, x, y in grid.points(q) if n.startswith("Gas") or n == "use"]
        if ("StatVolume" in s or any(n.startswith("Gas") for n, _, _ in pts)) and "IsRoom" not in s:
            if box[0] - 1 <= q.x <= box[2] + 1 and box[1] - 1 <= q.y <= box[3] + 1:
                gas = world.gas(q.kind.name, overrides_of(q.src))
                print("  %-28s %6g,%-6g turned %3d %dx%d %s %s" % (q.kind.name.strip(), q.x, q.y, turn(float(q.src.get("fRotation", 0))), q.w, q.h,
                      " ".join("%s@%d,%d" % (n, round(x), round(y)) for n, x, y in pts),
                      ("holds " + ", ".join("%.0f kg %s" % (MOLAR.get(k, 0) * m, k) for k, m in gas.items() if m > 0)) if gas else ""))
    runs = outer_wall_runs(grid, ship)
    print("\nclear outer wall (wall tiles with space beyond and a room's floor inside, nothing fitted in them), runs of 3 or more:")
    for r in runs:
        if r["length"] >= 3:
            print("  %s from %d,%d to %d,%d, %d tiles, facing %s, inside %s" % (r["axis"], r["from"][0], r["from"][1], r["to"][0], r["to"][1], r["length"], r["facing"], r["room"]))


def outer_wall_runs(grid, ship):
    def outside(t):
        if not grid.exists(t):
            return True
        r = grid.room(*t)
        return r >= 0 and ship["aRooms"][r].get("bVoid") and not grid.has(t, "IsWall")
    cand = {}
    for t, c in grid.conds.items():
        if not grid.has(t, "IsWall") or grid.has(t, "IsPortal") or grid.has(t, "IsWallDeco") or grid.has(t, "IsFixture"):
            continue
        for dx, dy, face in ((0, 1, "north"), (0, -1, "south"), (1, 0, "east"), (-1, 0, "west")):
            o, i = (t[0] + dx, t[1] + dy), (t[0] - dx, t[1] - dy)
            ri = grid.room(*i)
            if outside(o) and grid.walkable(i) and ri >= 0 and not ship["aRooms"][ri].get("bVoid"):
                cand[(t, face)] = ship["aRooms"][ri].get("roomSpec")
    runs, seen = [], set()
    for (t, face), room in sorted(cand.items(), key=lambda kv: (kv[0][1], kv[0][0][1], kv[0][0][0])):
        if (t, face) in seen:
            continue
        step = (1, 0) if face in ("north", "south") else (0, -1)
        while ((t[0] - step[0], t[1] - step[1]), face) in cand:
            t = (t[0] - step[0], t[1] - step[1])
        a, n = t, 0
        while (t, face) in cand and cand[(t, face)] == room:
            seen.add((t, face))
            n += 1
            t = (t[0] + step[0], t[1] + step[1])
        runs.append({"from": a, "to": (t[0] - step[0], t[1] - step[1]), "length": n, "facing": face, "room": room, "axis": "row" if step[0] else "column"})
    runs.sort(key=lambda r: -r["length"])
    return runs


def taken_out(grid, removes):
    for r in removes:
        n, xy = r.split("@")
        x, y = [float(v) for v in xy.split(",")]
        hit = [p for p in grid.placed if p.kind.name.strip() == n and abs(p.x - x) < 0.01 and abs(p.y - y) < 0.01]
        if not hit:
            die("no %s at %g,%g" % (n, x, y))
        grid.take(hit[0])


def outside(grid, void, tiles):
    """What is wrong with these tiles as the outside of a hull fitting: each has to be open to space, with nothing fixed on it."""
    bad = []
    for t in tiles:
        if grid.exists(t) and grid.index(*t) not in void:
            bad.append("%d,%d is not outside" % t)
        elif any(grid.has(t, c) for c in ("IsObstruction", "IsFixture", "IsWall")):
            bad.append("%d,%d has something on it" % t)
    return bad


def places(world, grid, part):
    """Everywhere a part fits on a ship by the game's rules."""
    out = []
    if world.data.kind(part) is None:
        die("no part " + part)
    for rot in (0, 90, 180, 270):
        probe = sr.place(world.data, part, 0, 0, rot)
        for tx in range(grid.sx, grid.sx + grid.nc):
            for ty in range(grid.sy - grid.nr + 1, grid.sy + 1):
                p = sr.place(world.data, part, tx + (probe.w / 2.0 - 0.5), ty - (probe.h / 2.0 - 0.5), rot)
                if not grid.fit(p):
                    p.src = {"strName": part, "fRotation": rot}
                    out.append(p)
    return out


def links(world, name, parts, room, removes, most):
    """Where a cooler can stand for a room and a radiator (or an evaporator) take its heat: every pair in reach."""
    if len(parts) != 2 or not room:
        die("links SHIP COOLER RADIATOR --room N (heat numbers the rooms)")
    grid = Grid(world, world.data.ship(name))
    taken_out(grid, removes)
    rooms = grid.rooms()
    want = set(rooms[int(room)]["tiles"])
    void = {t for r in rooms if r["void"] for t in r["tiles"]}
    wall = lambda t: grid.in_grid(*t) and grid.has(t, "IsWall") and not grid.has(t, "IsPortal")
    live = grid.powered()
    none = Coolant(world, grid)
    away = []
    for q in places(world, grid, parts[1]):
        evaporator = parts[1].startswith("ItmTsEvaporator")
        if outside(grid, void, none.row(q, 0)) or any(grid.has(t, "IsPortal") for t in sr.footprint(q)):
            continue
        seen = 1.0 if evaporator else none.view(q)
        away.append((q, none.row(q, 1), seen))
    found = []
    for p in places(world, grid, parts[0]):
        face = grid.point(p, "use")
        if grid.index(*face) not in want or not grid.walkable(face):
            continue
        spread = cool._spread(none.row(p, 0), wall, cool.PUMPED_REACH)
        dark = sum(t not in live for t in grid.power_points(p))
        for q, tiles, seen in away:
            d = min((spread[t] for t in tiles if t in spread), default=99)
            if d <= cool.PUMPED_REACH:
                found.append((d > cool.REACH, dark, -seen, d, p, q))
    found.sort(key=lambda f: f[:4])
    print("%d pairs in reach" % len(found))
    shown = {}
    for pumped, dark, seen, d, p, q in found:
        if shown.setdefault((q.x, q.y), 0) >= 2 or len(shown) > most:
            continue
        shown[(q.x, q.y)] += 1
        print("  cooler %g,%g turned %d (%s), %d wall tiles%s to %g,%g turned %d, view %.0f%%" % (p.x, p.y, turn(p.src["fRotation"]), "live" if not dark else "%d sockets with no live conduit" % dark, d,
              " with a pump on the way" if pumped else "", q.x, q.y, turn(q.src["fRotation"]), -100 * seen))


def fits(world, name, parts, near, radius, removes):
    ship = world.data.ship(name)
    grid = Grid(world, ship)
    taken_out(grid, removes)
    cx, cy = near
    for part in parts:
        k = world.data.kind(part)
        if k is None:
            die("no part " + part)
        print("%s (%dx%d) near %g,%g:" % (part, k.w, len(k.adds) // max(1, k.w), cx, cy))
        for rot in (0, 90, 180, 270):
            probe = sr.place(world.data, part, 0, 0, rot)
            w, h = probe.w, probe.h
            for tx in range(int(cx) - radius, int(cx) + radius + 1):
                for ty in range(int(cy) - radius, int(cy) + radius + 1):
                    x, y = tx + (w / 2.0 - 0.5), ty - (h / 2.0 - 0.5)
                    p = sr.place(world.data, part, x, y, rot)
                    if grid.fit(p):
                        continue
                    extra = []
                    for n, px_, py_ in grid.points(p):
                        t = (int(round(px_)), int(round(py_)))
                        if n.startswith("TsPort"):
                            v = grid.vessel(t)
                            extra.append("%s %d,%d %s" % (n[2:], t[0], t[1], v.kind.name if v else ("free floor" if grid.walkable(t) and not grid.has(t, "IsFixture") else "-")))
                        elif n.startswith("Gas"):
                            r = grid.room(*t)
                            extra.append("%s %d,%d in %s" % (n, t[0], t[1], ship["aRooms"][r].get("roomSpec") if r >= 0 else "no room"))
                        elif n in ("TsOutlet", "TsSource") or n.startswith("TsOut"):
                            got = [q.kind.name.strip() + " " + m for q in grid.placed for m, qx, qy in grid.points(q)
                                   if (m.startswith("GasInput") or m.startswith("GasOutput")) and (int(round(qx)), int(round(qy))) == t]
                            v = grid.vessel(t)
                            extra.append("%s %s" % (n[2:], ", ".join(got) or (v.kind.name if v else "-")))
                    print("  %g,%g turned %d%s" % (x, y, rot, ("  " + "; ".join(extra)) if extra else ""))


# ---------------------------------------------------------------- register

def fitmap(world, name):
    """The figures a register entry's fit map cites, worked out from the game's data."""
    ship = world.data.ship(name)
    grid = Grid(world, ship)
    rooms = []
    for i, r in enumerate(ship.get("aRooms") or []):
        tiles = r.get("aTiles") or []
        xy = [(grid.sx + t % grid.nc, grid.sy - t // grid.nc) for t in tiles]
        free = sum(1 for t in xy if grid.walkable(t) and not grid.has(t, "IsFixture"))
        rooms.append({"kind": r.get("roomSpec"), "void": bool(r.get("bVoid")), "tiles": len(tiles), "free": free,
                      "x": [min(t[0] for t in xy), max(t[0] for t in xy)] if xy else None, "y": [min(t[1] for t in xy), max(t[1] for t in xy)] if xy else None})
    runs = [r for r in outer_wall_runs(grid, ship) if r["length"] >= 3]
    feeds = []
    for q in grid.placed:
        for n, x, y in grid.points(q):
            if n.startswith("GasInput"):
                t = (int(round(x)), int(round(y)))
                r = grid.room(*t)
                on = grid.vessels(t)
                feeds.append({"part": q.kind.name, "at": [q.x, q.y], "input": list(t), "room": ship["aRooms"][r].get("roomSpec") if r >= 0 else None,
                              "on": [v.kind.name for v in on]})
    return {"rooms": rooms, "walls": runs[:6], "feeds": feeds, "helm": grid.helm()}


def list_picks(world, template):
    """Every loot list that names a ship template directly, with its chance there (data/loot)."""
    out = []
    for ln, e in sorted(world.loot.items()):
        for line in e.get("aCOs") or []:
            for pick in line.split("|"):
                m = re.match(r"^(.*)=([-+0-9.eE]+)x", pick)
                if m and m.group(1) == template:
                    out.append((ln, float(m.group(2))))
    return out


def register(world):
    """Torchship/ships/REGISTER.md from register.json. What each hull is and how it is used is written by hand, with
    its sources; every figure (lists and chances, rooms, intakes, outer wall, helm) is read again from the game's data
    each time, and the hand-written checks stop the tool if a figure they rest on has changed."""
    with open(REGISTER, encoding="utf-8") as fh:
        reg = json.load(fh)
    recipes = load_recipe()["variations"]
    labels = reg["lists"]
    out = ["# Torchship ship register", "",
           "Written by `tools/ship-variations.py register` from [register.json](register.json); edit that, not this. "
           "Lines marked *read in data* are worked out again from the game's own files each time this is written "
           "(game %s); the tool stops if a figure the hand-written text rests on no longer matches." % reg.get("game", "?"), "",
           reg.get("about", ""), ""]
    bad = []
    for h in reg["hulls"]:
        t = h["template"]
        fm = fitmap(world, t)
        ship = world.data.ship(t)
        picks = list_picks(world, t)
        out += ["## %s %s (`%s.json`)" % (ship.get("make"), ship.get("model"), t), ""]
        out.append("- **Maker and model** (read in data): %s %s, designation \"%s\", built %s." % (ship.get("make"), ship.get("model"), ship.get("designation"), ship.get("year")))
        out.append("- **Its job:** %s" % h["job"])
        groups = {"sold": [], "flown": [], "wrecked": [], "other": []}
        for ln, ch in picks:
            kind = labels.get(ln, ["other", ln])[0]
            groups[kind if kind in groups else "other"].append("`%s` %s (%s)" % (ln, ("%.6f" % ch).rstrip("0").rstrip("."), labels.get(ln, ["", "not labelled"])[1]))
        for key, label in (("sold", "Sold"), ("flown", "Flown by"), ("wrecked", "Wrecked")):
            out.append("- **%s:** %s" % (label, h[key]))
            out.append("  - *Read in data* (lists naming it, with its chance there): %s" % ("; ".join(groups[key]) or "none"))
        if groups["other"]:
            out.append("  - *Also named in* (read in data): %s" % "; ".join(groups["other"]))
        out.append("- **Place in a working life:** %s" % h["life"])
        out.append("- **Fit map.** Tile x, y as in the ship file; free floor is walkable floor with nothing fixed on it.")
        rows = ["%s%s %d tiles (%d free), x %d..%d, y %d..%d" % (r["kind"], " (open to space)" if r["void"] else "", r["tiles"], r["free"], r["x"][0], r["x"][1], r["y"][0], r["y"][1])
                for r in fm["rooms"] if r["x"]]
        out.append("  - *Rooms* (read in data): " + "; ".join(rows) + ".")
        if fm["helm"]:
            out.append("  - *Helm* (read in data): the nav station is worked from %d, %d; the reach checks start there." % tuple(fm["helm"]))
        fl = ["%s at %g, %g draws at %d, %d in %s from %s" % (f["part"], f["at"][0], f["at"][1], f["input"][0], f["input"][1], f["room"] or "no room", ", ".join(f["on"]) or "the room's air")
              for f in fm["feeds"] if not f["part"].startswith("ItmAtmo")]
        out.append("  - *Gas intakes* (read in data): " + "; ".join(fl) + ".")
        wl = ["%s from %d,%d to %d,%d (%d tiles, facing %s, inside %s)" % ("column" if r["from"][0] == r["to"][0] else "row", r["from"][0], r["from"][1], r["to"][0], r["to"][1], r["length"], r["facing"], r["room"]) for r in fm["walls"]]
        out.append("  - *Clear outer wall*, runs of 3 or more with space beyond and floor inside, longest first (read in data): " + ("; ".join(wl) or "none") + ".")
        for f in h["fit"]:
            out.append("  - **%s:** %s" % (f["what"], f["text"]))
            for c in f.get("checks", []):
                got = None
                if c["kind"] == "room":
                    rr = [r for r in fm["rooms"] if r["kind"] == c["room"]]
                    idx = c.get("n", 1) - 1
                    got = rr[idx] if idx < len(rr) else None
                    ok = got is not None and all(got.get(k) == c[k] for k in ("tiles", "free", "x", "y") if k in c)
                elif c["kind"] == "wall":
                    ok = any(list(r["from"]) == c["from"] and list(r["to"]) == c["to"] and r["length"] == c["length"] for r in outer_wall_runs(Grid(world, ship), ship))
                elif c["kind"] == "part":
                    ok = any(it["strName"].strip() == c["name"] and abs(float(it.get("fX", 0)) - c["x"]) < 0.01 and abs(float(it.get("fY", 0)) - c["y"]) < 0.01 for it in ship["aItems"])
                else:
                    ok = False
                if not ok:
                    bad.append("%s: %s (%s)" % (t, json.dumps(c), json.dumps(got)))
        mine = [v for v in recipes if v["base"] == t]
        if mine:
            out.append("- **Torchship's variations of it:**")
            out += ["  - %s (%s): %s" % (v["name"], v.get("job", ""), v.get("why", "")) for v in mine]
        else:
            out.append("- **Torchship's variations of it:** none yet. %s" % h.get("no_variation", ""))
        out.append("- **Sources:** %s" % h["sources"])
        out.append("")
    if bad:
        die("register figures that no longer match the game's data:\n  " + "\n  ".join(bad))
    with open(REGISTER_MD, "w", encoding="utf-8") as fh:
        fh.write("\n".join(out).rstrip() + "\n")
    print("wrote %s (%d hulls, every fit-map figure checked)" % (REGISTER_MD, len(reg["hulls"])))


# ---------------------------------------------------------------- command line

def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0], formatter_class=argparse.RawDescriptionHelpFormatter, epilog=__doc__.split("\n\n", 1)[1])
    ap.add_argument("mode", choices=("survey", "check", "fits", "heat", "links", "register"))
    ap.add_argument("what", nargs="*")
    ap.add_argument("--game", default=os.environ.get("GAME"))
    ap.add_argument("--parts", help="the parts as the mod makes them (default: what tools/torchship-tests.sh wrote)")
    ap.add_argument("--room")
    ap.add_argument("--near")
    ap.add_argument("--radius", type=int, default=3)
    ap.add_argument("--remove", action="append", default=[])
    ap.add_argument("--crop")
    ap.add_argument("--recipe", default=RECIPE)
    ap.add_argument("--shape", action="store_true")
    ap.add_argument("--compare")
    ap.add_argument("--no-pictures", action="store_true")
    ap.add_argument("--expect-refused", action="store_true")
    ap.add_argument("--out", default=os.path.join(REPO, "out", "ship-variations"))
    o = ap.parse_args()
    if not o.game:
        die("set GAME or --game to the Ostranauts folder")
    parts = o.parts or find_parts(o.game)
    if o.mode == "check" and not parts:
        die("no parts as made: run tools/torchship-tests.sh first, or give --parts")
    world = World(o.game, parts)
    if o.mode == "survey":
        for n in o.what:
            survey(world, n, o.room, o.crop)
        return
    if o.mode == "register":
        register(world)
        return
    if o.mode == "heat":
        for n in o.what:
            heat(world, n)
        return
    if o.mode == "links":
        links(world, o.what[0], o.what[1:], o.room, o.remove, o.radius * 10)
        return
    if o.mode == "fits":
        if len(o.what) < 2 or not o.near:
            die("fits SHIP PART [PART ...] --near x,y")
        fits(world, o.what[0], o.what[1:], [float(v) for v in o.near.split(",")], o.radius, o.remove)
        return
    cases = os.path.join(world.parts or "", "coolant-cases.json")
    if not os.path.exists(cases):
        die("no " + cases + ": run tools/torchship-tests.sh again")
    for line in cool.agree(cases):
        print("  pass  the coolant rules agree with the mods' own code on " + line)
    doc = load_recipe(o.recipe)
    if o.shape:
        for v in doc["variations"]:
            if o.what and v["name"] not in o.what:
                continue
            base = world.data.ship(v["base"])
            v["shape"] = dict(shape_of(world, base, v), **(v.get("wrong_shape") or {}))
        dump_recipe(doc, o.recipe)
        print("wrote the shape of each variation into " + o.recipe)
    failures, table = 0, []
    for v in doc["variations"]:
        if o.what and v["name"] not in o.what:
            continue
        print("\n%s (%s, from %s)" % (v["name"], v.get("job", ""), v["base"]))
        res = Result(v["name"], o.expect_refused)
        built = build(world, v, res)
        if built is not None:
            for w in res.work:
                print("      " + w)
            for n in res.notes:
                print("      note: " + n)
            print("      mass %.0f -> %.0f kg (%+.1f); price (room value) %.0f -> %.0f (%+.0f)" % (res.base_mass, built["fShallowMass"], res.mass, res.value0, res.value1, res.value1 - res.value0))
            for nm, m, pr, room in res.rows:
                print("        + %-26s %7.1f kg  $%9.0f  in %s" % (nm, m, pr, room))
            for nm, m, pr in res.removed:
                print("        - %-26s %7.1f kg  $%9.0f" % (nm, m, pr))
            for q in res.moved:
                print("        > %-26s from %g,%g turned %d to %g,%g turned %d" % (q.kind.name.strip(), q.was.x, q.was.y, turn(q.was.src.get("fRotation", 0)), q.x, q.y, turn(q.src["fRotation"])))
            if o.compare:
                f = os.path.join(o.compare, v["name"] + ".json")
                if not os.path.exists(f):
                    res.fail("the mod's own build of it is not in " + o.compare)
                else:
                    mod = sr.Data._json(f)[0]
                    panel = lambda it: tuple(sorted((m["strName"],) + tuple(m["dictGUIPropMap"]) for m in it.get("aGPMSettings") or []))
                    key = lambda it: json.dumps([it["strName"], round(float(it.get("fX", 0)), 2), round(float(it.get("fY", 0)), 2), turn(float(it.get("fRotation", 0))), it.get("strID"),
                                                 sorted((d["CondName"], round(float(d["Amount"]), 6)) for d in it.get("aCondOverrides") or []), panel(it)])
                    room = lambda r: (r["strID"], bool(r.get("bVoid")), r.get("roomSpec"), list(r["aTiles"]))
                    same_items = sorted(map(key, mod["aItems"])) == sorted(map(key, built["aItems"]))
                    same_rooms = list(map(room, mod["aRooms"])) == list(map(room, built["aRooms"]))
                    same_value = all(abs(float(a.get("roomValue", 0)) - float(b.get("roomValue", 0))) < 0.5 for a, b in zip(mod["aRooms"], built["aRooms"]))
                    res.check(same_items and same_rooms and same_value and abs(float(mod["fShallowMass"]) - built["fShallowMass"]) < 0.01 and mod["model"] == built["model"],
                              "the mod's own build is the same: every part, id and setting, each room's tiles, kind and value, the mass and the model",
                              ", ".join(n for n, ok in (("parts", same_items), ("rooms", same_rooms), ("values", same_value)) if not ok))
            if not o.no_pictures:
                print("      picture: " + picture(world, v, res, os.path.join(o.out, re.sub(r"[^A-Za-z0-9.-]+", "_", v["name"]) + ".png")))
            table.append((v, res, built))
        if o.expect_refused:
            unmet = [w for w in v["refused"] if not any(w in f for f in res.fails)]
            other = [f for f in res.fails if not any(w in f for w in v["refused"])]
            wrong = ["not refused for: " + w for w in unmet] + ["also refused for: " + f for f in other]
            print("  %s  %s" % ("MISSED" if wrong else "caught", "; ".join(wrong or v["refused"])))
            failures += len(wrong)
            continue
        failures += len(res.fails)
    good = "Every mistake is refused, and for the right reason." if o.expect_refused else "All variations check."
    print("\n" + (good if failures == 0 else "%d checks FAILED." % failures))
    sys.exit(1 if failures else 0)


if __name__ == "__main__":
    main()
