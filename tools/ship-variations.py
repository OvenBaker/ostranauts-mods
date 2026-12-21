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
  check [NAME ...] [--shape] [--compare DIR] [--no-pictures]
        Builds each variation from its base (all, or those named), checks it and draws it:
          the base has the shape the recipe was drawn on (grid, rooms, the parts where it is fitted);
          every part taken out is there; every part put in is defined and placed by the game's own rules
          (Item.CheckFit: its socket needs and forbids, turned with it, against the tiles as the earlier parts leave
          them); nothing overlaps; walls, doors and floors are where they were, so every room is as sealed as before;
          every part put in can be reached by the crew, and nothing stock that could be reached no longer can;
          every fitting has what it needs (a consumer on its outlet, bottles on its ports, an outer wall behind a
          vent target, oxygen under a refiller); mass and price against the base, as the mod works them out.
        --shape writes each variation's shape block into the recipe (after a change to the recipe or the game).
        --compare DIR compares each with the mod's own build (the ship files tools/torchship-tests.sh writes).
        Pictures go to out/ship-variations/.
  fits SHIP PART [PART ...] --near x,y [--radius N] [--remove NAME@x,y ...]
        Every place and turn near a tile where each part fits by the game's rules (after taking out the parts named),
        with what a fitting there would feed: for drawing a recipe.
  register
        Writes Torchship/ships/REGISTER.md from Torchship/ships/register.json, checking every fit-map figure in it
        against the game's data.

Needs GAME (or --game): the Ostranauts folder or its StreamingAssets. The parts as the mod makes them come from
tools/torchship-tests.sh (it writes them under out/torchship-tests/); give another folder with --parts.
Uses tools/studio-render.py's data reader and placing (read only), and Pillow for pictures.
"""
import argparse, glob, hashlib, importlib.util, json, math, os, re, sys, uuid

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(HERE)
_spec = importlib.util.spec_from_file_location("studio_render", os.path.join(HERE, "studio-render.py"))
sr = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(sr)

RECIPE = os.path.join(REPO, "Torchship", "res", "ship-variations.json")
REGISTER = os.path.join(REPO, "Torchship", "ships", "register.json")
REGISTER_MD = os.path.join(REPO, "Torchship", "ships", "REGISTER.md")
ART = os.path.join(REPO, "Torchship", "res")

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
        self.gas_price = {}
        for s in (self.loot.get("GasPrices") or {}).get("aCOs") or []:
            m = re.match(r"\s*([^=]+)=([\d.]+)x([\d.]+)", s)
            if m:
                self.gas_price[m.group(1)] = float(m.group(3))
        self.installables = {}
        if parts:
            f = os.path.join(parts, "data", "installables", "torchship.json")
            if os.path.exists(f):
                for e in sr.Data._json(f):
                    self.installables[e["strName"]] = e

    def co(self, name):
        k = self.data.kind(name)
        return k.co if k else None

    def starting(self, name):
        out = {}
        for line in (self.co(name) or {}).get("aStartingConds") or []:
            if "=" in line:
                out[line.split("=")[0]] = float(line[line.rfind("x") + 1:]) if "x" in line else 0.0
        return out

    def mass(self, name):
        return self.starting(name).get("StatMass", 0.0)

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
        self.room_of_tile = {}
        for i, r in enumerate(ship.get("aRooms") or []):
            for t in r.get("aTiles") or []:
                self.room_of_tile[t] = i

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
                if miss or hit:
                    bad.append("%d,%d %s" % (t[0], t[1], "; ".join((["lacks " + "+".join(miss)] if miss else []) + (["has " + "+".join(hit)] if hit else []))))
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


def shape_of(world, base, v):
    rects = [footprint_rect(world, e["name"], e["x"], e["y"], e.get("rot", 0)) for op in ("remove", "add", "set") for e in v.get(op, [])]
    return {"cols": base["nCols"], "rows": base["nRows"], "origin": [base["vShipPos"]["x"], base["vShipPos"]["y"]],
            "rooms": rooms_key(base), "region": region_key(base, rects), "rects": rects}


class Result:
    def __init__(self, name):
        self.name, self.fails, self.notes = name, [], []

    def fail(self, msg):
        self.fails.append(msg)
        print("  FAIL  " + msg)

    def ok(self, msg):
        print("  pass  " + msg)

    def check(self, cond, msg, detail=None):
        if cond:
            self.ok(msg)
        else:
            self.fail(msg + (": " + detail if detail else ""))


def build(world, v, res, quiet=False):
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

    grid = Grid(world, base)
    before = Grid(world, base)
    live0 = before.reach(before.helm()) if before.helm() else set()
    stock_reach = {q.index for q in before.placed if q.kind.co.get("mapPoints") and any(s.startswith("use,") for s in q.kind.co.get("mapPoints")) and reachable(before, live0, q)}

    gone = []
    for e in v.get("remove", []):
        hits = [p for p in grid.placed if not p.added and p.src["strName"] == e["name"] and abs(float(p.src.get("fX", 0)) - e["x"]) < 0.01
                and abs(float(p.src.get("fY", 0)) - e["y"]) < 0.01 and turn(float(p.src.get("fRotation", 0))) == turn(e.get("rot", 0))]
        if len(hits) != 1:
            res.fail("%s has %s %s at %g,%g turned %d" % (v["base"], "no" if not hits else "more than one", e["name"], e["x"], e["y"], turn(e.get("rot", 0))))
            continue
        sid = hits[0].src.get("strID")
        if sid and any(it.get("strParentID") == sid or it.get("strSlotParentID") == sid for it in base["aItems"]):
            res.fail("the %s to take out holds other parts" % e["name"])
        walls = [c for c in ("IsWall", "IsPortal", "IsFloor") if any(world.data.loot_conds(l, {}).get(c, 0) > 0 for _, _, l in hits[0].tiles)]
        if walls:
            res.fail("taking out %s would change walls, doors or floors (%s)" % (e["name"], ", ".join(walls)))
        gone.append(hits[0])
        grid.take(hits[0])
    if v.get("remove"):
        res.check(len(gone) == len(v["remove"]), "every part taken out (%d) is in the base, alone and holding nothing" % len(v["remove"]))

    sets = []
    for e in v.get("set", []):
        hits = [p for p in grid.placed if not p.added and p.src["strName"] == e["name"] and abs(float(p.src.get("fX", 0)) - e["x"]) < 0.01 and abs(float(p.src.get("fY", 0)) - e["y"]) < 0.01]
        if len(hits) != 1:
            res.fail("%s has %s %s at %g,%g to set" % (v["base"], "no" if not hits else "more than one", e["name"], e["x"], e["y"]))
            continue
        sets.append((hits[0], e))

    added = []
    for n, e in enumerate(v.get("add", [])):
        k = world.data.kind(e["name"])
        if k is None:
            res.fail("%s is not defined (in the game or the parts as made, %s)" % (e["name"], world.parts))
            continue
        p = sr.place(world.data, e["name"], e["x"], e["y"], e.get("rot", 0), 10 ** 6 + n, {"strName": e["name"], "fX": e["x"], "fY": e["y"], "fRotation": e.get("rot", 0)})
        p.index, p.added, p.entry = 10 ** 6 + n, True, e
        bad = grid.fit(p)
        if bad:
            res.fail("%s at %g,%g turned %d does not fit by the game's rules: %s" % (e["name"], e["x"], e["y"], turn(e.get("rot", 0)), "; ".join(bad[:4])))
        grid.put(p)
        added.append(p)
    if v.get("add"):
        res.check(len(added) == len(v["add"]) and not any("does not fit" in f for f in res.fails),
                  "every part put in (%d) is defined and fits by the game's own placing rules, in order" % len(v["add"]))

    # nothing overlaps: no tile with two parts on the same layer, where one of them is ours
    def layers(q, t):
        out = set()
        for tx, ty, loot in q.tiles:
            if (tx, ty) != t:
                continue
            c = world.data.loot_conds(loot, {})
            if loot.startswith("TILTsHead"):
                out.add("head on a bottle")
            elif c.get("IsFixture", 0) > 0:          # a wall's own block is not a fixture: wall-mounted parts sit in it
                out.add("fixture")
            if c.get("IsWallDeco", 0) > 0:
                out.add("wall fitting")
        return out
    clash = []
    for p in added:
        for t in sr.footprint(p):
            mine = layers(p, t)
            for q in grid.at(t):
                if q is p:
                    continue
                both = mine & layers(q, t)
                if both:
                    clash.append("%s and %s on %d,%d (%s)" % (p.kind.name, q.kind.name.strip(), t[0], t[1], ", ".join(sorted(both))))
    res.check(not clash, "nothing overlaps (no tile holds two fixtures, two wall fittings or two heads)", "; ".join(clash[:4]))

    shell = lambda g: {t: tuple(c for c in ("IsWall", "IsPortal", "IsFloor") if g.has(t, c)) for t in g.conds if any(g.has(t, c) for c in ("IsWall", "IsPortal", "IsFloor"))}
    res.check(shell(grid) == shell(before) and not any(world.data.loot_conds(l, {}).get(c, 0) > 0 for p in added for _, _, l in p.tiles for c in ("IsWall", "IsPortal", "IsFloor")),
              "walls, doors and floors are on the same tiles: every room is as sealed as it was")

    start = grid.helm()
    live = grid.reach(start) if start else set()
    res.check(start is not None, "the crew's start (the helm) is found, at %s" % (start,))
    unreached = [p for p in added if not reachable(grid, live, p)]
    res.check(not unreached, "every part put in can be reached from the helm (a walkable tile next to its use point)",
              ", ".join("%s at %g,%g" % (p.kind.name, p.x, p.y) for p in unreached))
    lost = [q for q in grid.placed if not q.added and q.index in stock_reach and not reachable(grid, live, q)]
    res.check(not lost, "nothing stock that the crew could reach before is out of reach now (%d stock parts checked)" % len(stock_reach),
              ", ".join("%s at %g,%g" % (q.kind.name.strip(), q.x, q.y) for q in lost[:6]))

    # what each fitting does here
    work = []
    def inputs_on(t, out_too=False):
        got = []
        for q in grid.placed:
            for n, x, y in grid.points(q):
                if (n.startswith("GasInput") or (out_too and n.startswith("GasOutput"))) and (int(round(x)), int(round(y))) == t and q.kind.name.find("ItmTsCoupler") < 0:
                    got.append("%s %s" % (q.kind.name.strip(), n))
        return got
    for p in added:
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
            work.append("%s at %g,%g fills suit bottles from %s" % (nm, p.x, p.y, src.kind.name if src else "NOTHING"))
            res.check(o2, "the refiller at %g,%g stands on an oxygen vessel" % (p.x, p.y))
        elif "IsTsVentTarget" in mark:
            out = grid.point(p, "TsOutside")
            use = grid.point(p, "use")
            wall = ((use[0] + out[0]) // 2, (use[1] + out[1]) // 2)
            outside = not grid.exists(out) or (grid.room(*out) >= 0 and base["aRooms"][grid.room(*out)].get("bVoid"))
            work.append("%s at %g,%g vents through %s to %s" % (nm, p.x, p.y, wall, "space" if outside else "a room"))
            res.check(outside and grid.has(wall, "IsWall"), "the vent target at %g,%g has an outer wall behind it and space beyond" % (p.x, p.y))
        elif "IsTsLPump" in mark or nm.startswith("ItmTsLPump"):
            pts = {n: (int(round(x)), int(round(y))) for n, x, y in grid.points(p)}
            rin = grid.room(*pts.get("GasInput", (0, 0)))
            rout = grid.room(*pts.get("GasOutput", (0, 0)))
            spec = lambda r: base["aRooms"][r].get("roomSpec") if r >= 0 else "no room"
            work.append("%s at %g,%g pumps from %s to %s" % (nm, p.x, p.y, spec(rin), spec(rout)))
            res.check(rin >= 0 and rout >= 0 and rin != rout, "the L-pump at %g,%g pumps from one room into another (%s to %s)" % (p.x, p.y, spec(rin), spec(rout)))
        else:
            g = world.gas(nm, p.entry.get("conds"))
            if g:
                kg = sum(MOLAR.get(k, 0) * m for k, m in g.items())
                work.append("%s at %g,%g holds %s" % (nm, p.x, p.y, ", ".join("%.0f kg %s" % (MOLAR.get(k, 0) * m, k) for k, m in g.items() if m > 0) or "nothing"))
    for q, e in sets:
        work.append("%s at %g,%g set: %s" % (q.kind.name.strip(), q.x, q.y, ", ".join("%s=%g" % kv for kv in (e.get("conds") or {}).items())))

    # the variation itself, as ShipVariations.Build makes it
    out = json.loads(json.dumps(base))
    out["strName"], out["model"] = v["name"], v["model"]
    if v.get("description"):
        out["description"] = v["description"]
    gone_idx = {p.index for p in gone}
    items = [it for i, it in enumerate(out["aItems"]) if i not in gone_idx]
    value = [0.0] * len(out["aRooms"])
    mass = 0.0
    for p in gone:
        it = base["aItems"][p.index]
        mass -= world.mass(it["strName"])
        r = grid.room(float(it.get("fX", 0)), float(it.get("fY", 0)))
        if r >= 0:
            value[r] -= world.price(it["strName"], overrides_of(it)) * world.value_factor(base["aRooms"][r].get("roomSpec"))
    for q, e in sets:
        it = out["aItems"][q.index]
        was = world.price(it["strName"], overrides_of(it))
        ov = it.get("aCondOverrides") or []
        for c, val in (e.get("conds") or {}).items():
            hit = [d for d in ov if d["CondName"] == c]
            if hit:
                hit[0]["Amount"], hit[0]["NegativeValue"] = abs(val), val < 0
            else:
                ov.append({"CondName": c, "Chance": 1.0, "Amount": abs(val), "NegativeValue": val < 0})
        it["aCondOverrides"] = ov
        r = grid.room(float(it.get("fX", 0)), float(it.get("fY", 0)))
        if r >= 0:
            value[r] += (world.price(it["strName"], overrides_of(it)) - was) * world.value_factor(base["aRooms"][r].get("roomSpec"))
    rows = []
    for n, p in enumerate(added):
        e = p.entry
        ov = [{"CondName": c, "Chance": 1.0, "Amount": abs(val), "NegativeValue": val < 0} for c, val in (e.get("conds") or {}).items()]
        items.append({"strName": e["name"], "fX": e["x"], "fY": e["y"], "fRotation": e.get("rot", 0), "strID": part_id(v["name"], n), "aCondOverrides": ov or None})
        m, pr = world.mass(e["name"]), world.price(e["name"], e.get("conds"))
        mass += m
        r = grid.room(e["x"], e["y"])
        if r >= 0:
            value[r] += pr * world.value_factor(base["aRooms"][r].get("roomSpec"))
        rows.append((e["name"], m, pr, base["aRooms"][r].get("roomSpec") if r >= 0 else "no room"))
    out["aItems"] = items
    for i, r in enumerate(out["aRooms"]):
        r["roomValue"] = r.get("roomValue", 0.0) + value[i]
    out["fShallowMass"] = base["fShallowMass"] + mass
    canisters = {}
    for p in added:
        if "IsCanister" in world.starting(p.kind.name) or p.kind.name.startswith("ItmTsTank"):
            r = grid.room(p.x, p.y)
            canisters[r] = canisters.get(r, 0) + 1
    for r, c in canisters.items():
        if r >= 0 and c >= 6:
            res.notes.append("%d tanks put in the %s: the game may call it a Gas Cargo Room once loaded (same value factor 1.2 if it was a cargo room)" % (c, base["aRooms"][r].get("roomSpec")))
    v0 = sum(r.get("roomValue", 0.0) for r in base["aRooms"])
    v1 = sum(r["roomValue"] for r in out["aRooms"])
    o2 = any("IsO2Pump" in world.starting(it["strName"]) for it in base["aItems"])
    res.mass, res.value0, res.value1, res.rows, res.work, res.removed = mass, v0, v1, rows, work, [(p.kind.name.strip(), world.mass(p.kind.name), world.price(p.kind.name)) for p in gone]
    res.base_mass, res.grid, res.added, res.gone, res.base = base["fShallowMass"], grid, added, gone, base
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
    legend = 18 * (len(res.added) + len(res.gone) + 7)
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
            r = grid.room(x, y)
            if grid.exists(t) and r >= 0 and base["aRooms"][r].get("bVoid") and col == (168, 170, 166):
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
    d.text((8, y + 6), "light grey: floor; darker grey: deck open to space; slate: wall; brown: door; mid grey: fixed parts;", fill=(190, 190, 190), font=small)
    d.text((8, y + 20), "blue frame: stock vessel; yellow ring: gas input; orange ring: delivery; red cross: taken out; green: put in", fill=(190, 190, 190), font=small)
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


def fits(world, name, parts, near, radius, removes):
    ship = world.data.ship(name)
    grid = Grid(world, ship)
    for r in removes:
        n, xy = r.split("@")
        x, y = [float(v) for v in xy.split(",")]
        hit = [p for p in grid.placed if p.kind.name.strip() == n and abs(p.x - x) < 0.01 and abs(p.y - y) < 0.01]
        if not hit:
            die("no %s at %g,%g" % (n, x, y))
        grid.take(hit[0])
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
            out.append("- **Torchship's variations of it:** " + "; ".join("%s (%s): %s" % (v["name"], v.get("job", ""), v.get("why", "")) for v in mine))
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
    ap.add_argument("mode", choices=("survey", "check", "fits", "register"))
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
    if o.mode == "fits":
        if len(o.what) < 2 or not o.near:
            die("fits SHIP PART [PART ...] --near x,y")
        fits(world, o.what[0], o.what[1:], [float(v) for v in o.near.split(",")], o.radius, o.remove)
        return
    doc = load_recipe(o.recipe)
    if o.shape:
        for v in doc["variations"]:
            if o.what and v["name"] not in o.what:
                continue
            base = world.data.ship(v["base"])
            v["shape"] = shape_of(world, base, v)
        dump_recipe(doc, o.recipe)
        print("wrote the shape of each variation into " + o.recipe)
    failures, table = 0, []
    for v in doc["variations"]:
        if o.what and v["name"] not in o.what:
            continue
        print("\n%s (%s, from %s)" % (v["name"], v.get("job", ""), v["base"]))
        res = Result(v["name"])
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
            if o.compare:
                f = os.path.join(o.compare, v["name"] + ".json")
                if not os.path.exists(f):
                    res.fail("the mod's own build of it is not in " + o.compare)
                else:
                    mod = sr.Data._json(f)[0]
                    key = lambda it: (it["strName"], round(float(it.get("fX", 0)), 2), round(float(it.get("fY", 0)), 2), turn(float(it.get("fRotation", 0))), it.get("strID"),
                                      tuple(sorted((d["CondName"], round(float(d["Amount"]), 6)) for d in it.get("aCondOverrides") or [])))
                    same_items = sorted(map(key, mod["aItems"])) == sorted(map(key, built["aItems"]))
                    same_rooms = all(abs(float(a.get("roomValue", 0)) - float(b.get("roomValue", 0))) < 0.5 for a, b in zip(mod["aRooms"], built["aRooms"]))
                    res.check(same_items and same_rooms and abs(float(mod["fShallowMass"]) - built["fShallowMass"]) < 0.01 and mod["model"] == built["model"],
                              "the mod's own build is the same: every part, id and setting, each room's value, the mass and the model")
            if not o.no_pictures:
                print("      picture: " + picture(world, v, res, os.path.join(o.out, re.sub(r"[^A-Za-z0-9.-]+", "_", v["name"]) + ".png")))
            table.append((v, res, built))
        failures += len(res.fails)
    print("\n" + ("All variations check." if failures == 0 else "%d checks FAILED." % failures))
    sys.exit(1 if failures else 0)


if __name__ == "__main__":
    main()
