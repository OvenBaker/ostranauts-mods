"""Torchship's coolant link and Ad Aspera's heat sums, for tools/ship-variations.py.

The link rules are Torchship/Torch/CoolantModel.cs (Solve), the view of space and the heat pump AdAspera/Torch/HeatPump.cs,
and a room's heat balance AdAspera/AdAspera.cs (RoomThermal.Step, Equipment.Adjust, CoolerPatch.Step), written out again
here step for step. agree() replays the cases Torchship/Tests/ShipTests.cs works out with the mods' own code and stops at
the first difference, so neither side can change alone. Ad Aspera's settings are its own defaults, read from its source.
"""
import json, math, os, re

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def _default(section, key, _text=[None]):
    """A setting's default, from the line in AdAspera.cs that declares it."""
    if _text[0] is None:
        with open(os.path.join(REPO, "AdAspera", "AdAspera.cs"), encoding="utf-8") as fh:
            _text[0] = fh.read()
    m = re.search(r'(?:Num|Flag)\("%s", "%s", (true|false|[\d.]+)f?' % (section, key), _text[0])
    if not m:
        raise SystemExit("coolant_rules: AdAspera.cs declares no setting %s %s" % (section, key))
    return {"true": True, "false": False}.get(m.group(1)) if m.group(1) in ("true", "false") else float(m.group(1))


# ---------------------------------------------------------------- the link (CoolantModel.Solve)

REACH, PUMPED_REACH = 8, 16


class Part:
    def __init__(self, pid, tiles, working=True, radiator=None, evaporator=None, chosen=None):
        self.id, self.tiles, self.working, self.radiator, self.evaporator, self.chosen = pid, [tuple(t) for t in tiles], working, radiator, evaporator, chosen


class Link:
    def __init__(self, cooler, to, length, pump=None):
        self.cooler, self.to, self.length, self.pump, self.spare = cooler, to, length, pump, False

    @property
    def flows(self):
        return self.pump is None or self.pump.working

    @property
    def limit(self):
        return REACH if self.pump is None else PUMPED_REACH


def _spread(tiles, wall, reach):
    found, todo, i = {}, [], 0
    for t in tiles:
        if t not in found:
            found[t] = 0
            todo.append(t)
    while i < len(todo):
        x, y = todo[i]
        i += 1
        d = found[(x, y)] + 1
        if d > reach:
            continue
        for t in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if t not in found and wall(t):
                found[t] = d
                todo.append(t)
    return found


def _distance(found, part):
    return min((found[t] for t in part.tiles if t in found), default=10 ** 9)


def solve(coolers, radiators, evaporators, pumps, wall):
    """Every link on a ship, radiators first: those picked by hand, a cooler's own from before, the nearest free, and for a
    cooler with none the nearest shared (spare); running links before stopped ones, then the shortest, ties by id."""
    from_cooler = [_spread(c.tiles, wall, PUMPED_REACH) for c in coolers]
    from_pump = [_spread(p.tiles, wall, PUMPED_REACH) for p in pumps]
    pump_of, working_for, made = {}, {}, []
    for kind in (radiators, evaporators):
        could = []
        for c, cooler in enumerate(coolers):
            for to in kind:
                d = _distance(from_cooler[c], to)
                if d <= REACH:
                    could.append(Link(cooler, to, d))
                    continue
                for p, pump in enumerate(pumps):
                    a, b = _distance(from_cooler[c], pump), _distance(from_pump[p], to)
                    if a <= PUMPED_REACH and b <= PUMPED_REACH and a + b <= PUMPED_REACH:
                        could.append(Link(cooler, to, a + b, pump))
        before = lambda l: l.to.id == (l.cooler.radiator if kind is radiators else l.cooler.evaporator)
        could.sort(key=lambda l: (not before(l), not l.flows, l.length, l.cooler.id, l.to.id, l.pump.id if l.pump else ""))
        served, used, kept = set(), set(), set()
        rad = kind is radiators
        for turn in ("chosen", "own", "sharing") if rad else ("own",):
            for l in could:
                if l.cooler in served or (turn == "chosen" and l.to.id != l.cooler.chosen):
                    continue
                if turn == "own" and (l.to in kept if before(l) else l.to in used or (rad and not l.flows)):
                    continue
                if l.pump:
                    if working_for.get(l.pump, l.cooler) is not l.cooler or pump_of.get(l.cooler, l.pump) is not l.pump:
                        continue
                    working_for[l.pump], pump_of[l.cooler] = l.cooler, l.pump
                l.spare = turn == "sharing" and l.to in used
                served.add(l.cooler)
                used.add(l.to)
                if turn == "own":
                    kept.add(l.to)
                made.append(l)
    return made


# ---------------------------------------------------------------- the view of space and the heat pump (HeatPump.cs)

SIGMA, EMISSIVITY = 5.67e-8, 0.9
VIEW_REACH, RAYS, FREE, FLOOR = 10, 16, 0.25, 0.5


def _fan():
    paths = []
    for i in range(RAYS):
        s = (2 * i + 1) / RAYS - 1.0
        c = math.sqrt(1.0 - s * s)
        cells, x, y, step = [], 0, 1, 1 if s > 0 else -1
        next_x, next_y, at = 0.5 / abs(s), 1.0 / c, 0.0
        while at < VIEW_REACH:
            cells.append((x, y))
            if next_x < next_y:
                at, next_x, x = next_x, next_x + 1.0 / abs(s), x + step
            else:
                at, next_y, y = next_y, next_y + 1.0 / c, y + 1
        paths.append(cells)
    return paths


PATHS = _fan()


def blocked(width, meets):
    """The share of the rays from a radiator's outer row that meet something: meets(tiles along the row, tiles outward)."""
    met = sum(any(meets(tile + x, y) for x, y in path) for tile in range(width) for path in PATHS)
    return met / (width * RAYS) if width else 0.0


def view(share):
    return 1.0 - (1.0 - FLOOR) * max(0.0, (share - FREE) / (1.0 - FREE))


def plate_temp(air):
    return max(200.0, air - 10.0)


def cop(share, cold, hot):
    return min(12.0, share * cold / max(20.0, hot - cold))


def pump_heat(want, share, plate, limit, area, seen, sun_load, sink=0.0, film=0.0, out_t=0.0, others=()):
    """HeatPump.Solve: (radiator K, heat moved per watt, what it can shed beyond the sun W, heat taken from the room W).
    others: (W wanted, plate K) of each other cooler on the radiator."""
    k = EMISSIVITY * SIGMA * area
    if seen < 1.0:
        k *= seen
    back = k * sink ** 4
    sheds = lambda th: k * th * th * th * th - back + film * (th - out_t)
    together = lambda th: sum(w * (1.0 + 1.0 / cop(share, p, th)) for w, p in [(want, plate)] + list(others))
    spare = lambda th: sheds(th) - sun_load - together(th)
    lo = min([plate] + [p for _, p in others]) + 20.0
    hi = max(lo, limit)
    if spare(lo) >= 0.0:
        th = lo
    elif spare(hi) < 0.0:
        th = hi
    else:
        for _ in range(40):
            mid = 0.5 * (lo + hi)
            if spare(mid) >= 0.0:
                hi = mid
            else:
                lo = mid
        th = hi
    c = cop(share, plate, th)
    net = max(0.0, sheds(th) - sun_load)
    load = together(th)
    return th, c, net, want * net / load if load > net else want


def agree(path):
    """Replays the cases the mods' own code worked out (ShipTests.cs). A line per kind of case; stops at a difference."""
    with open(path, encoding="utf-8") as fh:
        cases = json.load(fh)
    part = lambda p: Part(p["id"], p["tiles"], p.get("working", True), p.get("radiator"), p.get("evaporator"), p.get("chosen"))
    for n, c in enumerate(cases["links"]):
        wall = {(x, y) for y, row in enumerate(c["plan"]) for x, ch in enumerate(row) if ch == "#"}
        got = solve(*[[part(p) for p in c[k]] for k in ("coolers", "radiators", "evaporators", "pumps")], wall=wall.__contains__)
        text = " ".join("%s-%s:%d%s%s" % (l.cooler.id, l.to.id, l.length, "/" + l.pump.id if l.pump else "", ("" if l.flows else "off") + ("+" if l.spare else "")) for l in got)
        if text != c["made"]:
            raise SystemExit("coolant_rules: link case %d: the mod makes \"%s\", this file \"%s\"\n%s" % (n, c["made"], text, "\n".join(c["plan"])))
    for n, c in enumerate(cases["views"]):
        met = {tuple(t) for t in c["met"]}
        got = view(blocked(c["width"], lambda x, y: (x, y) in met))
        if abs(got - c["view"]) > 1e-12:
            raise SystemExit("coolant_rules: view case %d: Ad Aspera says %r, this file %r" % (n, c["view"], got))
    for n, c in enumerate(cases["pumps"]):
        got = pump_heat(*c["in"], others=[tuple(o) for o in c["others"]])
        if any(abs(a - b) > 1e-6 * max(1.0, abs(b)) for a, b in zip(got, c["out"])):
            raise SystemExit("coolant_rules: heat pump case %d: Ad Aspera says %r, this file %r" % (n, c["out"], got))
    made, shared = sum(1 for c in cases["links"] if c["made"]), sum(1 for c in cases["links"] if "+" in c["made"])
    return ["the link: %d wall plans, %d of them with a link, %d with a radiator shared for want of a free one" % (len(cases["links"]), made, shared),
            "a radiator's view: %d layouts" % len(cases["views"]),
            "the heat pump: %d loads, %d of them on a shared radiator" % (len(cases["pumps"]), sum(1 for c in cases["pumps"] if c["others"]))]


# ---------------------------------------------------------------- a room's heat (AdAspera.cs)

SPACE, WALL_AREA, DECK_AREA = 3.0, 0.64, 0.32
SOLAR = 1361.0                          # W/m2 at 1 AU


def _radiative(emissivity, a, b):
    mean = 0.5 * (a + b)
    return 4.0 * emissivity * 5.670374e-8 * mean ** 3


class Balance:
    """Where the rooms of a ship settle, in shade, at one atmosphere: RoomThermal.Step with everything steady.

    rooms: for each airtight room a dict with tiles, boundary and exterior (wall tiles round it, and those with space on
    the other side), shared {other: wall tiles} and gear (W its equipment puts into its air)."""

    def __init__(self, rooms):
        self.rooms = rooms
        self.emittance = _default("Walls", "HullEmittance")
        self.u = _default("Walls", "InteriorWallU")
        self.film = _default("Thermal", "Convection")

    def loss(self, i, t, around):
        """What a room's structure at t loses to space and to its neighbours, W."""
        r = self.rooms[i]
        out = r["exterior"] * WALL_AREA + r["tiles"] * DECK_AREA
        w = _radiative(self.emittance, t, SPACE) * out * (t - SPACE)
        return w + sum(self.u * n * WALL_AREA * (t - around[j]) for j, n in r["shared"].items() if j in around)

    def settle(self, cooling, hold=293.0):
        """The air's temperature in each room once steady, and the heat its coolers take: each room's coolers can take up
        to cooling(room, air K) and run only while its air is above hold."""
        temps = {i: hold for i in self.rooms}
        air, taken = dict(temps), {i: 0.0 for i in self.rooms}
        for _ in range(4000):
            moved = 0.0
            for i, r in self.rooms.items():
                g = self.film * (r["tiles"] * DECK_AREA + r["boundary"] * WALL_AREA)

                def structure(net):
                    lo, hi = SPACE, 3000.0
                    for _ in range(50):
                        mid = 0.5 * (lo + hi)
                        if self.loss(i, mid, temps) < net:
                            lo = mid
                        else:
                            hi = mid
                    return hi
                t = structure(r["gear"])
                a, q = t + r["gear"] / g, 0.0
                if a > hold and cooling(i, hold) > 0.0:
                    # Enough to hold it, or all there is.
                    lo, hi = 0.0, r["gear"] + 20000.0
                    for _ in range(50):
                        mid = 0.5 * (lo + hi)
                        s = structure(r["gear"] - mid)
                        if s + (r["gear"] - mid) / g > hold and mid < cooling(i, s + (r["gear"] - mid) / g):
                            lo = mid
                        else:
                            hi = mid
                    q = hi
                    t = structure(r["gear"] - q)
                    a = t + (r["gear"] - q) / g
                moved = max(moved, abs(t - temps[i]))
                temps[i], air[i], taken[i] = t, a, q
            if moved < 0.01:
                break
        return air, taken
