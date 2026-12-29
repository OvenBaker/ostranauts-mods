#!/usr/bin/env python3
"""Pictures of Torchship's refitted ships for the ship brokers, as the game's own ship editor would take them.

A broker shows a stock ship by the pictures in the game's images/ships/<ship>: the whole ship, and one of each room that
has a kind. The refits (Torchship/res/ship-variations.json) are made in code, so they have none. This tool draws them, with
tools/studio-render.py's copy of the game's camera and light: the whole ship, and each room a refit changes. For its other
rooms the mod shows the base ship's own pictures, from the player's game folder.

  tools/refit-pictures.py make [NAME ...]     draws them (all, or those refits) into Torchship/res, with the list the mod
                                              reads, RefitPictures.json. Run it after any change to a refit, or to the art of
                                              a part that one has. About two minutes.
  tools/refit-pictures.py check               that every refit has its pictures and that they are of the refit as it is now;
                                              tools/torchship-tests.sh runs this. Nothing is drawn.
  tools/refit-pictures.py measure FOLDER      draws the stock ships the refits start from and says how far each picture is
                                              from the game's own: FOLDER is (a copy of) the game's images/ships.
  tools/refit-pictures.py sheet FOLDER OUT.png   the refits beside those stock pictures, to look at.

A room's picture is framed by the game's rule (ScreenshotUtil.GetCenteredPosition), which often leaves out half the room.
Where it leaves out what the refit changed, the frame is moved just far enough to show it (or the most of it that fits), at
the same zoom.
Needs GAME (or --game), and the parts as the mod makes them (tools/torchship-tests.sh writes them; or --parts).
The stock pictures are the game's: keep them, and any sheet, out of this repo.
"""
import argparse, concurrent.futures, glob, hashlib, importlib.util, json, math, os, re, sys

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("ship_variations", os.path.join(HERE, "ship-variations.py"))
sv = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(sv)
sr = sv.sr
import numpy as np
from PIL import Image, ImageDraw, ImageFont

RES = sv.ART
LIST = os.path.join(RES, "RefitPictures.json")
PREFIX = "Refit-"
MARGIN = 0.3                                          # tiles kept clear round what a moved frame must show


def die(msg):
    sys.exit("refit-pictures: " + msg)


class Quiet(sv.Result):
    def ok(self, msg):
        pass


class View:
    show_system = False


def world_of(o):
    if not o.game:
        die("set GAME or --game to the Ostranauts folder")
    parts = o.parts or sv.find_parts(o.game)
    if not parts:
        die("no parts as made: run tools/torchship-tests.sh first, or give --parts")
    world = sv.World(o.game, parts)
    stock = world.data.png

    def png(name):
        """The game's pictures, then the mod's."""
        im = stock(name)
        if im is None and name and os.path.exists(os.path.join(RES, name + ".png")):
            im = world.data._img[name] = Image.open(os.path.join(RES, name + ".png")).convert("RGBA")
        return im
    world.data.png = png
    return world


# ---------------------------------------------------------------- rooms, as ScreenshotUtil names and frames them

def tiles_in_order(grid, room):
    """A room's tiles in the order Ship.CreateRooms finds them, which the framing goes by: out from the first, then its doors."""
    inside = [t for t in room["tiles"] if not grid.has((grid.sx + t % grid.nc, grid.sy - t // grid.nc), "IsPortal")]
    at = lambda i: (grid.sx + i % grid.nc, grid.sy - i // grid.nc)
    todo = [at(min(inside))]
    seen = set(todo)
    for x, y in todo:
        for q in ((x, y + 1), (x - 1, y), (x + 1, y), (x, y - 1)):
            if grid.in_grid(*q) and q not in seen and not grid.has(q, "IsWall") and not grid.has(q, "IsPortal"):
                seen.add(q)
                todo.append(q)
    return todo + [at(t) for t in sorted(set(room["tiles"])) if at(t) not in seen]


def named_rooms(grid):
    """ScreenshotUtil.BuildTargetDict: picture name -> room, for airtight rooms of a kind and more than three tiles."""
    out = {}
    for room in grid.rooms():
        if room["void"] or room["kind"] == "Blank" or len(room["tiles"]) <= 3:
            continue
        name, n = room["kind"], 0
        while name in out:
            n += 1
            name = "%s_%d" % (room["kind"], n)
        out[name] = tiles_in_order(grid, room)
    return out


def layers_of(world, grid):
    x0, y0, x1, y1 = sr.ship_bounds(grid.ship)
    fr = sr.Frame(x0 - 3, y0 - 3, x1 + 3, y1 + 3)
    placed = sorted(grid.placed, key=lambda p: p.order)
    sr.set_frames(world.data, placed)
    got = sr.layers(world.data, placed, fr, View)
    if got.missing:
        die("no picture for " + ", ".join(got.missing))
    return got, fr


def whole(grid):
    return sr.shot_centre([(grid.sx + i % grid.nc, grid.sy - i // grid.nc) for i in range(grid.nc * grid.nr)])


class Refit:
    """A refit and its base, and which rooms the changes touch."""

    def __init__(self, world, v):
        res = Quiet(v["name"])
        self.ship = sv.build(world, v, res)
        if self.ship is None or res.fails:
            die(v["name"] + " does not build: tools/ship-variations.py check says why")
        a = res.applied
        self.name, self.base, self.grid, self.before = v["name"], v["base"], a.grid, a.before
        self.rooms, self.was = named_rooms(a.grid), named_rooms(a.before)
        seen = lambda p: not p.kind.system and not p.kind.floor
        there, gone = [p for p in a.new if seen(p)], [p for p in a.gone + [q.was for q in a.moved] if seen(p)]
        every = [set(room["tiles"]) for room in a.grid.rooms()]
        every = [{(a.grid.sx + t % a.grid.nc, a.grid.sy - t // a.grid.nc) for t in room} for room in every]

        def reach(p):
            """The tiles that say which rooms a part is in: its own, or, for one in a wall, those round it."""
            own = sr.footprint(p)
            return own if any(own & room for room in every) else {(x + i, y + j) for x, y in own for i in (-1, 0, 1) for j in (-1, 0, 1)}
        # name -> the tiles of what was changed in that room or its walls: the new parts, or where the old ones were
        self.touched = {}
        for name, tiles in self.rooms.items():
            hits = [p for p in there if reach(p) & set(tiles)] or [p for p in gone if reach(p) & set(tiles)]
            if hits:
                self.touched[name] = set().union(*(sr.footprint(p) for p in hits))
        # the base's name for each room whose tiles are as they were
        self.same = {n: b for n, t in self.rooms.items() for b, u in self.was.items() if set(t) == set(u)}
        # and for any room, the base's name for the one it was most of: the numbers shift when a room loses its kind
        self.like = {n: max(self.was, key=lambda b: len(set(t) & set(self.was[b]))) for n, t in self.rooms.items()}

    def frame(self, name):
        """The game's frame for a room; moved, if it leaves out part of what was changed there, to the nearest place that shows most of it."""
        x, y, zoom = sr.shot_centre(self.rooms[name])
        tiles = np.array(sorted(self.touched.get(name, ()))).reshape(-1, 2)
        half = np.array(sr.SHOT) / 2.0 / (540.0 / zoom)
        shows = lambda c, clear: (np.abs(tiles - c) + 0.5 + clear <= half).all(axis=1).sum()
        if shows((x, y), -MARGIN) == len(tiles):      # all of it, but for a sliver
            return x, y, zoom
        lo, hi = tiles.min(axis=0) - half, tiles.max(axis=0) + half
        places = [(cx, cy) for cx in np.arange(math.floor(lo[0]), hi[0] + 0.5, 0.5) for cy in np.arange(math.floor(lo[1]), hi[1] + 0.5, 0.5)]
        cx, cy = min(places, key=lambda c: (-shows(c, MARGIN), math.dist(c, (x, y))))
        return float(cx), float(cy), zoom

    def fingerprint(self, world):
        """What the pictures show: every part the ship has and where, and, for the mod's own parts, how they are drawn."""
        lines, ours = [], set()
        for it in self.ship["aItems"]:
            k = world.data.kind(it["strName"]) if sv.top_level(it) else None
            if k is None or k.system:
                continue
            lines.append("%s|%d|%d|%d" % (it["strName"].strip(), round(it.get("fX", 0) * 2), round(it.get("fY", 0) * 2), sv.turn(it.get("fRotation", 0))))
            if it["strName"].startswith("ItmTs"):
                ours.add(it["strName"])
        lines.sort()
        for n in sorted(ours):
            k = world.data.kind(n)
            art = []
            for pic in (k.img, k.norm):
                f = os.path.join(RES, (pic or "") + ".png")
                art.append(hashlib.md5(open(f, "rb").read()).hexdigest() if os.path.exists(f) else str(pic))
            lines.append("%s|%g|%s|%s|%s" % (n, k.z, "|".join(art), json.dumps(k.lights, sort_keys=True), k.boxes))
        return hashlib.md5("\n".join(lines).encode()).hexdigest()


def slug(text):
    return re.sub(r"[^A-Za-z0-9]+", "-", text).strip("-")


def differ(a, b):
    """Whether two pictures of one place differ as an eye would see it: 300 pixels (a tenth of a tile, close up) by 32 levels."""
    return (np.abs(np.asarray(a).astype(int) - np.asarray(b).astype(int)).max(-1) > 32).sum() >= 300


def draw_refit(world, v):
    r = Refit(world, v)
    now, fr = layers_of(world, r.grid)
    old, _ = layers_of(world, r.before)
    pictures, said = [(r.name, sr.screenshot(now, fr, whole(r.grid)))], []
    kept = []
    for name in sorted(r.rooms):
        at = r.frame(name)
        im = sr.screenshot(now, fr, at)
        base = r.same.get(name)
        if base is None or name in r.touched or differ(im, sr.screenshot(old, fr, at)):
            pictures.append((name, im))
            x, y, _ = sr.shot_centre(r.rooms[name])
            if (x, y) != at[:2]:
                said.append("%s's frame moved by %.1f, %.1f" % (name, at[0] - x, at[1] - y))
        else:
            kept.append((name, base))
    return r.name, r.base, r.fingerprint(world), pictures, kept, said


# ---------------------------------------------------------------- the commands

def save(im, path):
    """256 colours of its own, chosen for it: about a third of the size, and nothing an eye would find."""
    im.quantize(256, method=Image.Quantize.MEDIANCUT, kmeans=2, dither=Image.Dither.NONE).save(path, optimize=True)


_world = None


def _start(o):
    global _world
    _world = world_of(o)


def _draw(v):
    return draw_refit(_world, v)


def make(o):
    recipes = sv.load_recipe()["variations"]
    only = o.what or [v["name"] for v in recipes]
    if set(only) - {v["name"] for v in recipes}:
        die("no refit called " + ", ".join(sorted(set(only) - {v["name"] for v in recipes})))
    had = {r["name"]: r for r in json.load(open(LIST, encoding="utf-8"))["refits"]} if os.path.exists(LIST) else {}
    out = {}
    with concurrent.futures.ProcessPoolExecutor(min(6, os.cpu_count() or 1), initializer=_start, initargs=(o,)) as pool:
        for name, base, of, pictures, kept, said in pool.map(_draw, [v for v in recipes if v["name"] in only]):
            for f in glob.glob(os.path.join(RES, PREFIX + slug(name) + ".png")) + glob.glob(os.path.join(RES, PREFIX + slug(name) + "~*.png")):
                os.remove(f)
            entry = {"name": name, "base": base, "of": of, "pictures": []}
            size = 0
            for key, im in pictures:
                f = PREFIX + slug(name) + ("" if key == name else "~" + key) + ".png"
                save(im, os.path.join(RES, f))
                size += os.path.getsize(os.path.join(RES, f))
                entry["pictures"].append({"as": key, "ours": f})
            entry["pictures"] += [{"as": key, "base": b} for key, b in kept]
            out[name] = entry
            print("%s: %s; from %s: %s; %d KB%s" % (name, ", ".join(k for k, _ in pictures[1:]) or "no rooms", base, ", ".join(k for k, _ in kept) or "none", size // 1024, "".join("; " + s for s in said)))
    with open(LIST, "w", encoding="utf-8") as fh:
        json.dump({"about": "Which pictures a ship broker shows of each refit: ours, or its base ship's own. Written by tools/refit-pictures.py make; 'of' is what they were drawn from.",
                   "refits": [out.get(v["name"]) or had[v["name"]] for v in recipes if v["name"] in out or v["name"] in had]}, fh, indent=1)
        fh.write("\n")


def check(o):
    world, bad = world_of(o), 0

    def say(ok, what):
        nonlocal bad
        bad += not ok
        print("  %s  %s" % ("pass" if ok else "FAIL", what))
    recipes = sv.load_recipe()["variations"]
    listed = json.load(open(LIST, encoding="utf-8"))["refits"]
    say([r["name"] for r in listed] == [v["name"] for v in recipes], "each refit has its pictures listed (%d)" % len(recipes))
    by, used = {r["name"]: r for r in listed}, set()
    for v in recipes:
        r, e = Refit(world, v), by.get(v["name"])
        if e is None:
            continue
        ours = {p["as"]: p["ours"] for p in e["pictures"] if "ours" in p}
        base = {p["as"]: p["base"] for p in e["pictures"] if "base" in p}
        used |= set(ours.values())
        say(e["of"] == r.fingerprint(world), "%s: its pictures are of the ship as it is now%s" % (r.name, "" if e["of"] == r.fingerprint(world) else ": it has changed since. Run tools/refit-pictures.py make, and look at them"))
        lacks = [n for n in r.touched if n not in ours]
        say(e["base"] == r.base and e["pictures"][0]["as"] == r.name and not lacks, "%s: one of the whole ship, and one of each room it changes (%s)%s" % (r.name, ", ".join(sorted(r.touched)) or "none", ": none of " + ", ".join(lacks) if lacks else ""))
        say(set(ours) | set(base) == set(r.rooms) | {r.name} and all(r.same.get(k) == b for k, b in base.items()), "%s: its other rooms are its base ship's, each by the base's own name (%s)" % (r.name, ", ".join(sorted(base)) or "none"))
    there = {os.path.basename(f) for f in glob.glob(os.path.join(RES, PREFIX + "*.png"))}
    say(there == used, "the pictures in Torchship/res are the ones listed (%d)" % len(used))
    odd = [f for f in sorted(there) if Image.open(os.path.join(RES, f)).size != sr.SHOT]
    say(not odd, "each is the size of the game's own, %dx%d%s" % (*sr.SHOT, ": not " + ", ".join(odd) if odd else ""))
    print("\n" + ("The refits' pictures are up to date." if not bad else "%d checks FAILED." % bad))
    sys.exit(1 if bad else 0)


def measure(o):
    world, off = world_of(o), []
    for base in sorted({v["base"] for v in sv.load_recipe()["variations"]}):
        grid = sv.Grid(world, world.data.ship(base))
        got, fr = layers_of(world, grid)
        for name, at in [(base, whole(grid))] + [(n, sr.shot_centre(t)) for n, t in named_rooms(grid).items()]:
            f = os.path.join(o.what[0], base, name + ".png")
            if not os.path.exists(f):
                print("%-20s %-15s no stock picture" % (base, name))
                continue
            a, b = [np.asarray(i.convert("RGB")).astype(int) for i in (sr.screenshot(got, fr, at), Image.open(f))]
            d = np.abs(a - b)
            off.append(d.mean())
            print("%-20s %-15s off by %.2f of 255 on average; %.1f%% of pixels by more than 16; mean brightness %.1f, the game's %.1f" % (base, name, d.mean(), (d.max(-1) > 16).mean() * 100, a.mean(), b.mean()))
    print("%d pictures, off by %.2f on average, %.2f at worst" % (len(off), sum(off) / len(off), max(off)))


def sheet(o):
    folder, out = o.what
    world = world_of(o)
    like = {v["name"]: Refit(world, v).like for v in sv.load_recipe()["variations"]}
    listed = json.load(open(LIST, encoding="utf-8"))["refits"]
    w, h, gap = 400, 300, 6
    font = ImageFont.load_default(size=15)
    mains, rooms = [], []
    for base in dict.fromkeys(r["base"] for r in listed):
        mine = [r for r in listed if r["base"] == base]
        mains.append([(base + " (the game's)", os.path.join(folder, base, base + ".png"))] + [(r["name"], os.path.join(RES, r["pictures"][0]["ours"])) for r in mine])
        for r in mine:
            for p in r["pictures"][1:]:
                if "ours" in p:
                    stock = like[r["name"]][p["as"]]
                    rooms.append([("%s: %s (the game's)" % (base, stock), os.path.join(folder, base, stock + ".png")), ("%s: %s" % (r["name"], p["as"]), os.path.join(RES, p["ours"]))])
    pairs = [sum(rooms[i:i + 3], []) for i in range(0, len(rooms), 3)]
    rows = mains + pairs
    im = Image.new("RGB", (max(len(r) for r in rows) * (w + gap), len(rows) * (h + 22 + gap)), (40, 42, 48))
    d = ImageDraw.Draw(im)
    for j, row in enumerate(rows):
        for i, (label, f) in enumerate(row):
            x, y = i * (w + gap), j * (h + 22 + gap)
            d.text((x + 4, y + 3), label, fill=(235, 235, 235), font=font)
            if os.path.exists(f):
                im.paste(Image.open(f).convert("RGB").resize((w, h), Image.LANCZOS), (x, y + 22))
    im.save(out)
    print(out)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0], formatter_class=argparse.RawDescriptionHelpFormatter, epilog=__doc__.split("\n\n", 1)[1])
    ap.add_argument("mode", choices=("make", "check", "measure", "sheet"))
    ap.add_argument("what", nargs="*")
    ap.add_argument("--game", default=os.environ.get("GAME"))
    ap.add_argument("--parts", help="the parts as the mod makes them (default: what tools/torchship-tests.sh wrote)")
    o = ap.parse_args()
    if len(o.what) != {"measure": 1, "sheet": 2}.get(o.mode, len(o.what)):
        die("see --help for what %s needs" % o.mode)
    {"make": make, "check": check, "measure": measure, "sheet": sheet}[o.mode](o)


if __name__ == "__main__":
    main()
