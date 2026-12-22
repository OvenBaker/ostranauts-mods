#!/usr/bin/env python3
"""Tells the story of Quartermaster's haul trips from its trace file, in words.

    python3 tools/haul-trace.py <BepInEx/QuartermasterHauls.jsonl>          one line per trip
    python3 tools/haul-trace.py <BepInEx/QuartermasterHauls.jsonl> b7e1     one trip, step by step

The trace is written with Hauling/Trace set to Steps (pick-ups, walks and drops) or Trips (plans and ends only).
Trip ids are four hex digits picked at random, so two sessions can share one: each trip with that id is shown.
"""
import json
import sys

REASONS = {
    "no-room-hands": "no free hand",
    "no-room-pack": "no room in hands or bags",
    "would-swap": "would drop what is dragged",
    "bag-full": "no room in the bag, and would drop what is dragged",
    "too-heavy": "too heavy on top of the rest",
    "trip-full": "the trip is at its limit",
    "no-zone": "no stockpile takes it",
    "came-along": "picked up with another of its kind",
    "home": "already in the stockpile",
    "own-stack": "would join the hauler's own things",
    "item-gone": "item gone",
    "item-taken": "taken by someone else",
    "dest-full": "no room there",
    "dest-gone": "the place is gone",
    "leftover": "some of it stayed with the hauler",
    "set-down": "set down outside the zone for want of room",
    "no-route": "no way there",
    "order": "interrupted",
    "auto-off": "auto-task switched off",
    "away": "none of your ships is docked there",
    "retest": "the game called it off",
    "model": "did not fit as predicted",
    "game-widened": "put down outside the zone by the game",
    "other-tile": "put down on another tile",
    "superseded": "a new trip began",
    "gone": "the hauler is gone",
    "timeout": "nothing done for 10 game minutes",
    "broken-off": "broken off each of the 3 times it was picked up again",
    "dead": "the hauler died",
    "knocked-out": "the hauler was knocked out",
    "load": "the game was loaded",
    "resume": "picked up again",
    "down": "already put down",
    "end": "trip over",
    "error": "an error (see LogOutput.log)",
}


def reason(code):
    return REASONS.get(code, code) if code else ""


def trips(path):
    """Groups the lines into trips: each starts at its plan."""
    found, current = [], {}
    with open(path, encoding="utf-8") as f:
        for n, line in enumerate(f, 1):
            line = line.strip()
            if not line:
                continue
            try:
                e = json.loads(line)
            except ValueError:
                print(f"line {n}: not JSON, skipped", file=sys.stderr)
                continue
            tid = e.get("trip")
            if e.get("ev") == "plan" or tid not in current:
                t = {"id": tid, "events": []}
                found.append(t)
                current[tid] = t
            current[tid]["events"].append(e)
    return found


def first(t, ev):
    return next((e for e in t["events"] if e.get("ev") == ev), None)


def summary(t):
    p, end = first(t, "plan") or t["events"][0], first(t, "end")
    head = f'{t["id"]}  {p.get("crew", "?")}  {p.get("clock", "")}  {p.get("ship", "")}'
    if p.get("refused"):
        return f'{head}  did not start: {reason(p["refused"])}'
    loads = len(p.get("load") or [])
    if not end:
        return f"{head}  {loads} things, not finished in this file"
    return f'{head}  {end.get("put", 0)} of {loads} put away, {end.get("carried", 0)} still carried' + (
        f', stopped: {reason(end["why"])}' if end.get("why") else "")


def story(t):
    p = first(t, "plan") or t["events"][0]
    print(f'{t["id"]}  {p.get("crew", "?")}  {p.get("clock", "")}  {p.get("ship", "")}')
    for e in t["events"]:
        ev = e.get("ev")
        if ev == "plan":
            if e.get("refused"):
                print(f'  plan   {e.get("first")}: did not start, {reason(e["refused"])}')
                print(f'         {e.get("status", "")}')
                continue
            walk = e.get("walk") or {}
            reach = f', {walk["reach"]} tiles to gather' if walk.get("reach") else ""
            carry = f', {walk["carry"]} to carry' if walk.get("carry") is not None else ""
            print(f'  plan   {len(e.get("load") or [])} things{" for kept-stocked containers" if e.get("restock") else " for the garbage furnace" if e.get("rubbish") else ""}{reach}{carry} ({e.get("ms", 0)} ms)')
            if e.get("unload"):
                kept = f', {e["kept"]} kept for want of a place' if e.get("kept") else ""
                print(f'         ore they mined themselves: {"no room for another piece" if e["unload"] == "full" else "nothing left to mine"}{kept}')
            for l in e.get("load") or []:
                print(f'         {l.get("item", ""):<34} {l.get("carry", ""):<22} to {l.get("to", "")}')
                if l.get("nobag"):
                    print(f'           not in a bag: {l["nobag"]}')
            for l in e.get("left") or []:
                print(f'  left   {l.get("item", ""):<34} {reason(l.get("why"))}' + (f' ({l["limit"]})' if l.get("limit") else ""))
        elif ev == "pick":
            how = "as planned" if e.get("planned") else f'planned {e.get("want")}'
            if not e.get("ok"):
                how = "not picked up"
            extra = f', {e["left"]} left behind' if e.get("left") else ""
            fell = f', dropped {e["fell"]}' if e.get("fell") else ""
            bag = f', put in {e["bag"]}' if e.get("bag") else f', not in a bag: {e["nobag"]}' if e.get("nobag") else ""
            print(f'  pick   {e.get("item", ""):<34} {e.get("got", ""):<22} {how}{bag}{extra}{fell}')
        elif ev == "model":
            print(f'  model  {e.get("item", "")}: predicted {e.get("want")}, got {e.get("got")}')
            print(f'         before: {e.get("before", "")}')
        elif ev == "replan":
            print(f'  replan {reason(e.get("why"))}: {e.get("what", "")}')
        elif ev == "walk":
            print(f'  walk   {e.get("to", ""):<57} {"ok" if e.get("ok") else reason(e.get("why"))}')
        elif ev == "skip":
            print(f'  skip   {e.get("item", ""):<34} {reason(e.get("why"))} (left for another trip)' + (f': {e["limit"]}' if e.get("limit") else ""))
        elif ev == "drop":
            how = "as planned" if e.get("ok") and not e.get("why") else reason(e.get("why")) or "not in a zone"
            print(f'  drop   {e.get("item", ""):<34} {e.get("at", ""):<22} {how}' + (
                f' (wanted {e.get("want")})' if e.get("why") else ""))
        elif ev == "put":
            how = "as planned" if e.get("ok") and not e.get("why") else reason(e.get("why")) or "not put in"
            print(f'  put    {e.get("item", ""):<34} {e.get("at") or e.get("want", ""):<22} {how}')
        elif ev == "giveup":
            print(f'  giveup {e.get("item", ""):<34} no more tries: {", ".join(reason(w) for w in (e.get("why") or "").split(", "))}')
        elif ev == "letgo":
            print(f'  letgo  {reason(e.get("why"))}: its room and its jobs are free for others, {e.get("carried", 0)} still carried')
        elif ev == "suspend":
            print(f'  wait   {reason(e.get("why"))}, {e.get("carried", 0)} still carried: put away when the hauler is next idle on auto-task')
        elif ev == "resume":
            print(f'  resume after {round(e.get("mins", 0))} min waiting')
        elif ev == "end":
            rp = e.get("replans", 0)
            print(f'  end    {e.get("put", 0)} put away, {e.get("back", 0)} back on the job list, {e.get("carried", 0)} still carried, '
                  f'{rp} re-plan{"" if rp == 1 else "s"}, {round(e.get("mins", 0))} min' + (f'; stopped: {reason(e["why"])}' if e.get("why") else ""))
        else:
            print(f"  {ev:<6} {json.dumps({k: v for k, v in e.items() if k not in ('t', 'clock', 'trip', 'crew', 'ev')})}")


def main(argv):
    if len(argv) < 2:
        print(__doc__.strip())
        return 2
    all_trips = trips(argv[1])
    if len(argv) < 3:
        for t in all_trips:
            print(summary(t))
        return 0
    wanted = [t for t in all_trips if t["id"] == argv[2]]
    if not wanted:
        print(f"no trip {argv[2]} in {argv[1]}", file=sys.stderr)
        return 1
    for i, t in enumerate(wanted):
        if i:
            print()
        story(t)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
