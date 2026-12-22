#!/usr/bin/env python3
"""Checks the swap of stock wall coolers that Torchship makes when a save is loaded, over the game's own ship templates.

    migration_check.py lay-out --game DIR --parts DIR --to ships.json       every template with a stock cooler, tile by tile
    migration_check.py check --game DIR --parts DIR --answers answers.json  each answer of the mod's own code, gone over again

The mod's rules (Torchship/Torch/MigrationModel.cs) are run on the first by tools/torchship-tests.sh. The second takes each
swap and applies it with ship-variations.py's own copy of the game's rules, which knows nothing of the mod's: that both
parts fit, stand in the same room with power, are linked, see the same sky, weigh and cost what the stock cooler did, and
that no room changes. For each cooler left it looks for a swap itself, and there must be none. Reads the game's files only.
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

STOCK, COOLER, RADIATOR, REACH = "ItmCooler01", "ItmTsCoolerStd", "ItmTsRadiator5w450", 8
W = None


def start(game, parts):
    global W
    W = sv.World(game, parts)


def stock(g):
    """The fitted stock coolers in the order the mod takes them: from the bottom up, then left to right."""
    return sorted((p for p in g.placed if p.kind.name.strip() in (STOCK + "On", STOCK + "Off")), key=lambda p: (p.y, p.x))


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
                if any(str(i.get("strName", "")).strip() in (STOCK + "On", STOCK + "Off") for i in s.get("aItems") or []):
                    out.append(s["strName"])
    return sorted(set(out))


def sealed(g):
    """Which airtight room each tile is in, as the game works them out."""
    return {t: n for n, r in enumerate(g.rooms()) if not r["void"] for t in r["tiles"]}


def nets(g):
    """Each live conduit tile's net."""
    live, of, n = g.powered(), {}, 0
    for t in sorted(live):
        if t in of:
            continue
        todo, of[t] = [t], n
        while todo:
            x, y = todo.pop()
            for q in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if q in live and q not in of:
                    of[q] = n
                    todo.append(q)
        n += 1
    return of


def grid(name):
    with contextlib.redirect_stdout(io.StringIO()):
        return sv.Grid(W, W.data.ship(name))


def lay_out(name):
    g = grid(name)
    rooms, net = sealed(g), nets(g)
    return {"name": name,
            "tiles": [[x, y, {k: v for k, v in c.items() if v > 0}, rooms.get(g.index(x, y), -1), net.get((x, y), -1)] for (x, y), c in sorted(g.conds.items())],
            "coolers": [{"n": p.index, "x": p.x, "y": p.y, "turn": sv.turn(p.src.get("fRotation", 0)), "form": p.kind.name.strip()[len(STOCK):]} for p in stock(g)]}


def part(name, x, y, rot):
    q = sv.sr.place(W.data, name, x, y, rot)
    q.src = {"strName": name, "fRotation": rot}
    q.index, q.added = -1, True
    return q


def out_of(p):
    x, y = sv.sr.turn(0, 1, p.angle)
    return round(x), round(y)


def search(g, p, rooms, net, to_come):
    """Every place a whole swap could put the new cooler, found without the mod's code; p is off the ship."""
    use, form = g.point(p, "use"), p.kind.name.strip()[len(STOCK):]
    room = rooms.get(g.index(*use), -1)
    ux, uy = out_of(p)
    rad = part(RADIATOR, p.x + ux * .5, p.y + uy * .5, p.src.get("fRotation", 0))
    wanted = set()
    for q in to_come:
        ux, uy = out_of(q)
        wanted |= set(sv.Coolant.row(part(RADIATOR, q.x + ux * .5, q.y + uy * .5, q.src.get("fRotation", 0)), 1))
    if room < 0 or g.fit(rad):
        return []
    supply = {net[t] for t in g.power_points(p) if t in net}
    g.put(rad)
    c, found = sv.Coolant(W, g), []
    wall = lambda t: g.in_grid(*t) and g.has(t, "IsWall") and not g.has(t, "IsPortal")
    run = sv.cool._spread(c.row(rad, 1), wall, REACH)
    for t in run:
        for rot, (dx, dy) in ((a, d) for a in (0, 90, 180, 270) for d in ((.5, 0), (-.5, 0), (0, .5), (0, -.5))):
            if (rot % 180 == 0) != (dy == 0):
                continue
            q = part(COOLER + form, t[0] + dx, t[1] + dy, rot)
            at = g.point(q, "use")
            if rooms.get(g.index(*at), -1) != room or not g.walkable(at) or g.fit(q):
                continue
            power = [net.get(u) for u in g.power_points(q)]
            live = all(n is not None and (not supply or n in supply) for n in power)
            if live or not supply:
                found.append((not live, bool(wanted & set(c.row(q, 0))), min(run[u] for u in c.row(q, 0) if u in run), q.y, q.x, rot))
    g.take(rad)
    return sorted(set(found))


def check(job):
    name, answers = job
    g, bad, done = grid(name), [], collections.Counter()
    rooms, net = sealed(g), nets(g)
    pairs = []
    was = [(sorted(r["tiles"]), r["void"], r["kind"]) for r in g.rooms()]
    old = stock(g)
    if [p.index for p in old] != [a["n"] for a in answers]:
        return name, done, ["not the coolers the ship has"]
    for p, a in zip(old, answers):
        say = lambda what, p=p: bad.append("%s, cooler at %g,%g: %s" % (name, p.x, p.y, what))
        form = p.kind.name.strip()[len(STOCK):]
        rows = lambda: sv.Coolant(W, g).rows
        sky, others = rows(), [q for q in g.placed if q is not p]
        g.take(p)
        could = search(g, p, rooms, net, old[old.index(p) + 1:])
        if a["why"]:
            done["left: " + a["why"]] += 1
            if could:
                say("left because %s, but %r would do" % (a["why"], could[0]))
            g.put(p)
            continue
        done["swapped"] += 1
        done["with power" if a["live"] else "without power, as before"] += 1
        done["%d tiles" % a["length"]] += 1
        rad, new = part(RADIATOR, *a["radiator"]), part(COOLER + form, *a["cooler"])
        for q, what in ((rad, "radiator"), (new, "cooler")):
            misfit = g.fit(q)
            if misfit:
                say("the %s does not fit: %s" % (what, misfit[:2]))
            g.put(q)
        if not could or could[0][:1] + could[0][2:] != (not a["live"], a["length"], new.y, new.x, sv.turn(new.src["fRotation"])) or len(could) != a["places"]:
            say("the best place is %r of %d, not %r of %d" % (could[:1], len(could), a["cooler"], a["places"]))
        if rooms.get(g.index(*g.point(new, "use")), -1) != rooms.get(g.index(*g.point(p, "use")), -2):
            say("it cools another room")
        if any(t in net for t in g.power_points(p)) and not all(t in net for t in g.power_points(new)):
            say("it has lost its power")
        if rows() != sky:
            say("the radiator does not stand where the old one did")
        rad.src["strID"], new.src["strID"] = "radiator %d" % p.index, "cooler %d" % p.index
        pairs.append((new, rad, a["length"], say))
        if abs(W.mass(COOLER + form) + W.mass(RADIATOR) - W.mass(STOCK + form)) > 1e-6 or abs(W.price(COOLER + form) + W.price(RADIATOR) - W.price(STOCK + form)) > 1e-6:
            say("the mass or price is not the stock cooler's")
        if [q for q in g.placed if q is not rad and q is not new] != others:
            say("something else has changed")
    # The links once every cooler is swapped, each new one remembering the radiator that came with it (Coolant.Pair).
    c = sv.Coolant(W, g)
    for q in c.coolers:
        q.radiator = next((rad.src["strID"] for new, rad, _, _ in pairs if c.part_of[q] is new), None)
    wall = lambda t: g.in_grid(*t) and g.has(t, "IsWall") and not g.has(t, "IsPortal")
    links = {id(c.part_of[l.cooler]): l for l in sv.cool.solve(c.coolers, c.radiators, c.evaporators, c.pumps, wall)}
    for new, rad, length, say in pairs:
        l = links.get(id(new))
        if l is None or c.part_of[l.to] is not rad or l.length > REACH or not l.flows or l.length != length or l.spare:
            say("it is not linked to its radiator")
    if [(sorted(r["tiles"]), r["void"], r["kind"]) for r in g.rooms()] != was:
        bad.append(name + ": a room has changed")
    return name, done, bad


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
            json.dump(pool.map(lay_out, names(o.game), 1), open(o.to, "w"))
            return
        by_ship = collections.OrderedDict()
        for a in json.load(open(o.answers)):
            by_ship.setdefault(a["ship"], []).append(a)
        total, bad = collections.Counter(), []
        for _, done, wrong in pool.imap_unordered(check, by_ship.items(), 1):
            total.update(done)
            bad += wrong
    print("  %d templates: %s" % (len(by_ship), "; ".join("%d %s" % (n, what) for what, n in sorted(total.items(), key=lambda kv: (-kv[1], kv[0])))))
    for b in bad:
        print("  FAIL  " + b)
    if not bad:
        print("  pass  every swap fits by the game's rules, in the same room, powered if the old one was, linked, with the same view, mass and price, and nothing else changed")
        print("  pass  every cooler left has no whole swap to be found")
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
