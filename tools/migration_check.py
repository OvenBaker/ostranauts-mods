#!/usr/bin/env python3
"""Checks the swap of stock wall coolers that Torchship makes when a ship is spawned, over the game's own ship templates.

    migration_check.py lay-out --game DIR --parts DIR --to ships.json       every template with a stock cooler, and where they stand
    migration_check.py check --game DIR --parts DIR --answers answers.json  each answer of the mod's own code, gone over again

The mod's rules (Torchship/Torch/MigrationModel.cs) are run on the first by tools/torchship-tests.sh. The second makes each
swap on ship-variations.py's own copy of the game's ship, which knows nothing of the mod's, and checks that the two
parts hold just the tiles the stock cooler did, row by row, with the same rooms on both sides,
the same points in the world and the same sky; that they are linked, and
cool and draw just what the stock cooler did, in shade and in sun; that they weigh and cost the same; that no room changes;
and that whatever overlaps them can be taken out, as they can, without harm to the marks of the rest. A broken one
becomes a broken pair, checked the same way but for what it cools and draws, which is nothing.
Reads the game's files only: the wear and looting the game does as it spawns a wreck is not in them.
"""
import argparse
import collections
import contextlib
import importlib.util
import io
import json
import os
import sys
from multiprocessing import Pool

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
_spec = importlib.util.spec_from_file_location("ship_variations", os.path.join(HERE, "ship-variations.py"))
sv = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(sv)

STOCK, COOLER, RADIATOR = "ItmCooler01", "ItmTsCoolerStd", "ItmTsRadiator5w450"
SUNS = (None, 1.0, 0.3)          # shade, and square to the sun at these distances in AU
W = None
# Made-up places for a stock cooler, besides the ships': every turn, on both sides of zero. The first is on the author's ship.
TURNED = "every turn"
PLACES = [(-27, -25.5, 90)] + [(x + (0.5 if t % 180 == 0 else 0), y + (0.5 if t % 180 else 0), t) for t in (0, 90, 180, 270) for x, y in ((0, 0), (-1, 1), (12, -7), (-31, -18))]


def start(game, parts):
    global W
    W = sv.World(game, parts)


def stock(g, forms=("On", "Off", "Dmg")):
    return sorted((p for p in g.placed if p.kind.name.strip() in [STOCK + f for f in forms]), key=lambda p: (p.y, p.x))


def names(game):
    out = []
    for dirpath, _, files in os.walk(os.path.join(game, "Ostranauts_Data", "StreamingAssets", "data", "ships")):
        for f in sorted(files):
            if not f.endswith(".json"):
                continue
            try:
                doc = json.load(open(os.path.join(dirpath, f), encoding="utf-8-sig"), strict=False)
            except ValueError:
                continue
            for s in doc if isinstance(doc, list) else [doc]:
                if any(str(i.get("strName", "")).strip() in (STOCK + "On", STOCK + "Off", STOCK + "Dmg") for i in s.get("aItems") or []):
                    out.append(s["strName"])
    return sorted(set(out))


def grid(name):
    with contextlib.redirect_stdout(io.StringIO()):
        return sv.Grid(W, W.data.ship(name))


def lay_out(name):
    return {"name": name, "coolers": [{"n": p.index, "x": p.x, "y": p.y, "turn": sv.turn(p.src.get("fRotation", 0))} for p in stock(grid(name))]}


def radiator(form):
    """The radiator that goes with a form of the cooler (MigrationModel.RadiatorForm)."""
    return RADIATOR + ("Dmg" if form == "Dmg" else "")


def part(name, x, y, rot):
    q = sv.sr.place(W.data, name, x, y, rot)
    q.src = {"strName": name, "fRotation": rot}
    q.index, q.added = -1, True
    return q


def adds(p):
    """Each tile of a part and the marks it puts there."""
    return [((x, y), {k for k, v in W.data.loot_conds(loot, {}).items() if v > 0}) for x, y, loot in p.tiles]


def fixed(p):
    return {t for t, marks in adds(p) if "IsFixture" in marks}


def lies(*parts):
    """
    The world tiles parts mark, by their real lists: for each row, how far out it is (the way the first part's top points)
    and where along it the tiles are. Not rounded to the grid, as the game does it, so half a tile is seen.
    """
    up, right = [[round(v) for v in sv.sr.turn(x, y, parts[0].angle)] for x, y in ((0, 1), (1, 0))]
    rows = {}
    for p in parts:
        left, top = p.x - (p.w / 2.0 - 0.5), p.y + (p.h / 2.0 - 0.5)         # CondOwner.TLTileCoords
        for i, (_, _, loot) in enumerate(p.tiles):
            if any(v > 0 for v in W.data.loot_conds(loot, {}).values()):
                x, y = left + i % p.w, top - i // p.w
                rows.setdefault(round(x * up[0] + y * up[1], 3) + 0.0, set()).add(round(x * right[0] + y * right[1], 3) + 0.0)
    return rows


def misplaced(old, cooler, radiator):
    """What is wrong with where a swap puts its two parts, or None: together just the stock cooler's tiles, each its own rows of them."""
    want = lies(old)
    rows = sorted(want, reverse=True)
    if len(rows) != 3:
        return "the stock cooler has not three rows"
    for what, have, of in (("the radiator", lies(radiator), rows[:2]), ("the cooler", lies(cooler), rows[1:]), ("the two together", lies(cooler, radiator), rows)):
        if have != {r: want[r] for r in of}:
            return "%s lies on %r, and the stock cooler's rows are %r" % (what, have, {r: want[r] for r in of})
    return None


def turned(answers):
    """The mod's answers for the made-up places, and each of its parts then pushed half a tile and a tile every way: that has to be seen."""
    bad, pushed = [], 0
    if len(answers) != len(PLACES):
        return ["%d made-up places and %d answers" % (len(PLACES), len(answers))], 0
    for at, a in zip(PLACES, answers):
        for form in ("On", "Off", "Dmg"):
            old = part(STOCK + form, *at)
            two = lambda c=(0, 0), r=(0, 0): (part(COOLER + form, a["cooler"][0] + c[0], a["cooler"][1] + c[1], a["cooler"][2]), part(radiator(form), a["radiator"][0] + r[0], a["radiator"][1] + r[1], a["radiator"][2]))
            wrong = misplaced(old, *two())
            if wrong:
                bad.append("stock cooler at %g,%g turned %d: %s" % (at + (wrong,)))
                continue
            for far in (0.5, 1.0):
                for push in ((far, 0), (-far, 0), (0, far), (0, -far)):
                    for which in ("c", "r"):
                        pushed += 1
                        if not misplaced(old, *two(**{which: push})):
                            bad.append("stock cooler at %g,%g turned %d: a part pushed by %r is not noticed" % (at + (push,)))
    return bad, pushed


def near(a, b):
    """The same place, but for the last digits a template's coordinates and a turn have lost."""
    return all(abs(x - y) < 1e-3 for x, y in zip(a, b))


def held(p):
    """The tiles a part puts any mark on."""
    return {t for t, marks in adds(p) if marks}


def side(g, rooms, p, name):
    """The room a cooler's cold or hot point is in: the nearest tile, as the game rounds."""
    if not name:
        t = sorted(sv.Coolant.row(p, 0))[1]
    else:
        t = g.point(p, name)
    return rooms.get(g.index(*t), -1)


def check(job):
    name, answers = job
    g, bad, done, notes = grid(name), [], collections.Counter(), []
    of = lambda: {t: n for n, r in enumerate(g.rooms()) for t in r["tiles"]}
    listed = lambda: [(sorted(r["tiles"]), r["void"], r["kind"]) for r in g.rooms()]
    was, rooms, old, pairs = listed(), of(), stock(g), []
    if [p.index for p in old] != [a["n"] for a in answers]:
        return name, done, ["%s: not the coolers the ship has" % name], notes
    before = sv.Coolant(W, g)
    form_of = lambda p: p.kind.name.strip()[len(STOCK):]
    did = [form_of(p) != "Dmg" and [before.works(p, au) for au in SUNS] for p in old]
    rest = [q for q in g.placed if q not in old]
    for p, a in zip(old, answers):
        say = lambda what, p=p: bad.append("%s, cooler at %g,%g: %s" % (name, p.x, p.y, what))
        form = form_of(p)
        rows = lambda: sorted(sv.Coolant(W, g).rows)
        sky = rows()
        g.take(p)
        rad, new = part(radiator(form), *a["radiator"]), part(COOLER + form, *a["cooler"])
        wrong = misplaced(p, new, rad)
        if wrong:
            say(wrong)
        ux, uy = [round(v) for v in sv.sr.turn(0, 1, p.angle)]
        if not near((new.x, new.y, new.angle), (p.x - ux * .5, p.y - uy * .5, p.angle)) or not near((rad.x, rad.y, rad.angle), (p.x + ux * .5, p.y + uy * .5, p.angle)):
            say("the new parts do not stand where it stood")
        # Tile by tile: the stock cooler's fixtures are the new cooler's, its fins' tiles the radiator's, the radiator's root the cooler's wall tiles, and none is over.
        root = set(sv.Coolant.row(rad, 1))
        if fixed(new) != fixed(p) or held(new) | held(rad) != held(p) or root != set(sv.Coolant.row(new, 0)) or held(rad) - root != held(p) - fixed(p) or fixed(new) & fixed(rad) != set(sv.Coolant.row(new, 0)):
            say("the two do not cover just the stock cooler's tiles")
        # The broken stock cooler has no line-of-sight point of its own; ours has, in the same place as the whole one's.
        spots = lambda q: sorted((n, x, y) for n, x, y in g.points(q) if n in ("use", "PowerA", "PowerB", "Cool", "Heat") or n == "LOS" and form != "Dmg")
        if [n for n, x, y in spots(new)] != [n for n, x, y in spots(p)] or not all(near(a[1:], b[1:]) for a, b in zip(spots(new), spots(p))):
            say("its points are not where the stock cooler's are: %r and %r" % (spots(new), spots(p)))
        # Would the game let a player fit the two here by hand, in either order?
        orders = []
        for first, second in ((rad, new), (new, rad)):
            fits = not g.fit(first)
            g.put(first)
            orders.append(fits and not g.fit(second))
            g.take(first)
        if orders[0] != orders[1]:
            say("they can be fitted by hand in one order and not in the other")
        done["could be fitted there by hand, in either order"] += orders[0]
        g.put(rad)
        g.put(new)
        done["swapped"] += 1
        done["of them broken"] += form == "Dmg"
        if side(g, rooms, new, "use") != side(g, rooms, p, "use") or side(g, rooms, rad, None) != side(g, rooms, p, "Heat" if form == "On" else None):
            say("the room on one side is not the one it had")
        done["cooling a room open to space"] += side(g, rooms, new, "use") < 0 or g.rooms()[side(g, rooms, new, "use")]["void"]
        if sorted(g.power_points(new)) != sorted(g.power_points(p)):
            say("its sockets are not where they were")
        if rows() != sky:
            say("the radiator does not stand where the old one did")
        if abs(W.mass(COOLER + form) + W.mass(radiator(form)) - W.mass(STOCK + form)) > 1e-6 or abs(W.price(COOLER + form) + W.price(radiator(form)) - W.price(STOCK + form)) > 1e-6:
            say("the mass or price is not the stock cooler's")
        rad.src["strID"], new.src["strID"] = "radiator %d" % p.index, "cooler %d" % p.index
        pairs.append((new, rad, say))
    # Broken ones stand where they should; they are linked and work once mended, when they are the whole parts above.
    pairs, did, broken = [q for q, had in zip(pairs, did) if had], [had for had in did if had], [q for q, had in zip(pairs, did) if not had]
    if [q for q in g.placed if q not in [x for new, rad, _ in pairs + broken for x in (new, rad)]] != rest:
        bad.append(name + ": something else has changed")
    # The links once every cooler is swapped, each new one remembering the radiator that came with it (Coolant.Pair).
    c = sv.Coolant(W, g)
    for q in c.coolers:
        q.working = True            # as the stock cooler's figures are given: what it does while it has power, which is checked by its sockets
        q.radiator = next((rad.src["strID"] for new, rad, _ in pairs if c.part_of[q] is new), None)
    wall = lambda t: g.in_grid(*t) and g.has(t, "IsWall") and not g.has(t, "IsPortal")
    c.links = sv.cool.solve(c.coolers, c.radiators, c.evaporators, c.pumps, wall)
    links = {id(c.part_of[l.cooler]): l for l in c.links}
    for (new, rad, say), had in zip(pairs, did):
        l = links.get(id(new))
        if l is None or c.part_of[l.to] is not rad or l.length != 0 or not l.flows or l.spare:
            say("it is not linked to its radiator")
        now = [c.works(new, au) for au in SUNS]
        if any(abs(x - y) > 1e-6 for a, b in zip(now, had) for x, y in zip(a, b)):
            say("it took and drew %r, and now %r" % (had, now))
    # What overlaps the new radiators, and each of them taken out in turn.
    for new, rad, say in pairs + broken:
        fins = held(rad) - fixed(rad)
        others = [q for q in g.placed if q is not rad and q is not new and "IsInstalled" in W.starting(q.kind.name) and (fixed(q) & fixed(rad) or any(t in fins and marks & set(sv.FIXINGS) for t, marks in adds(q)))]
        if not others:
            continue
        done["overlapping another fitting"] += 1
        notes.append("%s at %g,%g: %s" % (name, new.x, new.y, " and ".join(sorted(q.kind.name.strip() for q in others))))
        for out in others + [rad, new]:
            whole = {t: dict(v) for t, v in g.conds.items()}
            g.take(out)
            if any(not g.has(t, m) for q in others + [rad, new] if q is not out for t, marks in adds(q) for m in marks):
                say("taking %s out takes marks from the rest" % out.kind.name)
            g.put(out)
            if any(g.conds[t].get(k, 0) != v for t, conds in whole.items() for k, v in conds.items()):
                say("putting %s back does not leave the tiles as they were" % out.kind.name)
    if listed() != was:
        bad.append(name + ": a room has changed")
    return name, done, bad, notes


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("mode", choices=("lay-out", "check"))
    ap.add_argument("--game", required=True)
    ap.add_argument("--parts", required=True)
    ap.add_argument("--to")
    ap.add_argument("--answers")
    o = ap.parse_args()
    with Pool(min(12, os.cpu_count() or 1), start, (o.game, o.parts)) as pool:
        if o.mode == "lay-out":
            json.dump(pool.map(lay_out, names(o.game), 1) + [{"name": TURNED, "coolers": [{"n": n, "x": x, "y": y, "turn": t} for n, (x, y, t) in enumerate(PLACES)]}], open(o.to, "w"))
            return
        by_ship = collections.OrderedDict((n, []) for n in names(o.game) + [TURNED])
        for a in json.load(open(o.answers)):
            by_ship[a["ship"]].append(a)
        start(o.game, o.parts)
        bad, pushed = turned(by_ship.pop(TURNED))
        if not bad:
            print("  pass  at every turn the cooler and the radiator lie on just the stock cooler's tiles, row by row, by the parts' own lists: %d places" % len(PLACES))
            print("  pass  either of them half a tile or a tile off, any way, is seen: %d tries" % pushed)
        total, notes, most = collections.Counter(), [], (0, "")
        for name, done, wrong, more in pool.imap_unordered(check, by_ship.items(), 1):
            total.update(done)
            bad += wrong
            notes += more
            most = max(most, (done["swapped"], name))
    print("  %d templates: %s" % (len(by_ship), "; ".join("%d %s" % (n, what) for what, n in sorted(total.items(), key=lambda kv: (-kv[1], kv[0])))))
    print("  most on one: %d, on %s" % most)
    for n in sorted(notes):
        print("  overlap  " + n)
    for b in bad:
        print("  FAIL  " + b)
    if not bad:
        print("  pass  every swap stands where the stock cooler stood: the same tiles, rooms, points, view, mass and price, linked, and cooling and drawing just what it did")
        print("  pass  whatever overlaps a new radiator, and the new parts, can each be taken out and put back without harm to the others' marks")
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
