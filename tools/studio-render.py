#!/usr/bin/env python3
"""Studio render: draws Ostranauts ships, single rooms, test scenes and item contact sheets to PNG, offline, from the
game's own data files and loose PNGs (16 px a tile). Placement, layers, wall and conduit joins follow the game's code;
the lighting is an approximation (light pools from the items' own lights, blocked by walls, normal maps applied).

Game folder: --game or the GAME environment variable (the Ostranauts folder, or its StreamingAssets folder). Output goes
to out/studio/ in this repo unless -o is given. Nothing is ever written to the game folder.

  tools/studio-render.py list Myna                         rooms of a stock ship, with their tile bounds
  tools/studio-render.py ship Myna --room Reactor          one room ("Engineering#2" for the second of that kind)
  tools/studio-render.py ship Babak --crop 21,-53,43,-35   any rectangle of tiles: x0,y0,x1,y1, inclusive, game coordinates
  tools/studio-render.py scene my-scene.json               a stock room with items added, replaced or removed
  tools/studio-render.py sheet ItmFusionCryoPump01         one item in each rotation and each state, on a plain floor

Options for all of them: --extra DIR (a folder laid out like a mod: data/<type>/*.json and images/...; read after the
game's own, so it can add or override items; may be repeated), --flat (no lighting), --ambient 0.05 (light where no
lamp reaches), --scale 3, --grid (tile lines, with coordinates every 5 tiles), --show-system (draw loot spawners and
other markers the game hides), -o out.png.

Scene file (JSON). Paths are relative to the file. x, y are the item's centre as in ship files (a 2x2 item sits on
half tiles); "tl": [x, y] gives the top-left tile instead; rot is in degrees as in ship files. "replace": true first
removes the items centred under the new one, apart from floors and conduits. "remove" takes away the items centred on a tile or in a
rectangle of tiles (floors too with "floors": true), or with "name", that item wherever it covers the tile. Removals
and replacements are printed. "color" of a light: a name from data/colors, or [r, g, b, a] in 0-255.
  {"ship": "Myna", "room": "Reactor",                  (or "crop": [x0, y0, x1, y1]; "ship" may be a path to a ship JSON)
   "extra": ["../mymod"],
   "remove": [{"x": 3, "y": 5}, {"rect": [0, 0, 4, 2]}, {"name": "ItmCanisterLH03", "x": 6, "y": 10}],
   "items": [{"name": "ItmMyPart", "tl": [2, 6], "rot": 90, "replace": true}],
   "lights": [{"x": 4, "y": 6, "color": "WhiteWarm", "radius": 18}]}
"""
import argparse, json, math, os, re, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

T = 16                      # pixels a tile
FOLDERS = ("items", "condowners", "cooverlays", "lights", "colors", "loot", "condtrigs")
# Item.SpriteSheetIndices: neighbour code (up 8, left 4, right 2, down 1) -> frame of a 16 px sheet, frame 0 bottom left.
SHEET_FRAME = {3: 12, 7: 13, 5: 14, 8: 15, 11: 8, 15: 9, 13: 10, 2: 11, 10: 4, 14: 5, 12: 6, 4: 7, 6: 0, 0: 1, 9: 2, 1: 3}
STATE_SUFFIXES = ("", "Off", "On", "Open", "Closed", "Dmg", "Patch", "Loose", "OffLoose", "DmgLoose")
REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def die(msg):
    sys.exit("studio-render: " + msg)


# ---------------------------------------------------------------- game data

class Kind:
    """What one item name resolves to: images, footprint, socket adds, lights, shadow boxes."""


class Data:
    def __init__(self, game, extras):
        sa = game if os.path.isdir(os.path.join(game, "data")) else os.path.join(game, "Ostranauts_Data", "StreamingAssets")
        if not os.path.isdir(os.path.join(sa, "data")):
            die("no game data under %s (give the Ostranauts folder with --game or GAME)" % game)
        self.roots = [sa] + list(extras)                 # later roots override earlier ones, as mods do
        self.t = {f: {} for f in FOLDERS}
        for root in self.roots:
            for f in FOLDERS:
                d = os.path.join(root, "data", f)
                if not os.path.isdir(d):
                    continue
                for fn in sorted(os.listdir(d)):
                    if fn.endswith(".json"):
                        for e in self._json(os.path.join(d, fn)):
                            if isinstance(e, dict) and "strName" in e:
                                self.t[f][e["strName"]] = e
        self._img, self._kind, self._dirs = {}, {}, {}
        self._conds = {}

    @staticmethod
    def _json(path):
        try:
            with open(path, encoding="utf-8-sig") as fh:
                v = json.load(fh)
            return v if isinstance(v, list) else [v]
        except (OSError, ValueError) as e:
            print("skipping %s: %s" % (path, e), file=sys.stderr)
            return []

    def png(self, name):
        if not name or name in ("blank", "blankn"):
            return None
        if name not in self._img:
            self._img[name] = None
            for root in reversed(self.roots):
                p = self._find(os.path.join(root, "images", name + ".png"))
                if p:
                    self._img[name] = Image.open(p).convert("RGBA")
                    break
        return self._img[name]

    def _find(self, path):
        """The file, ignoring case as Windows (and so the game) does: data says ItmAlarmCO2Off, the file is ...Co2Off."""
        if os.path.exists(path):
            return path
        d, f = os.path.split(path)
        if d and not os.path.isdir(d) and d != os.path.dirname(d):
            d = self._find(d) or d                    # a folder in the path spelt differently too
        if d not in self._dirs:
            self._dirs[d] = {n.lower(): n for n in os.listdir(d)} if os.path.isdir(d) else {}
        n = self._dirs[d].get(f.lower())
        return os.path.join(d, n) if n else None

    def color(self, name):
        c = self.t["colors"].get(name) if isinstance(name, str) else None
        if isinstance(name, (list, tuple)):
            c = dict(zip(("nR", "nG", "nB", "nA"), list(name) + [255]))
        if not c:
            return None
        return np.array([c.get("nR", 0), c.get("nG", 0), c.get("nB", 0)]) / 255.0, c.get("nA", 255) / 255.0

    def loot_conds(self, name, out, depth=0):
        if not out and not depth:           # asked for the same few lists over and over: worked out once
            if name not in self._conds:
                self._conds[name] = self._loot_conds(name, {}, 0)
            out.update(self._conds[name])
            return out
        return self._loot_conds(name, out, depth)

    def _loot_conds(self, name, out, depth):
        lo = self.t["loot"].get(name)
        if not lo or depth > 5:
            return out
        for s in lo.get("aCOs", []):
            m = re.match(r"\s*([^=]+)=([\d.]+)x([\d.]+)", s)
            if m and float(m.group(3)) > 0:
                out[m.group(1)] = out.get(m.group(1), 0) + float(m.group(3))
        for s in lo.get("aLoots", []):
            self._loot_conds(s.split("=")[0], out, depth + 1)
        return out

    def triggered(self, ct_name, conds, depth=0):
        """CondTrigger.Triggered on a tile's conditions (chance and higher/lower conditions ignored)."""
        ct = self.t["condtrigs"].get(ct_name)
        if not ct or depth > 5:
            return False
        has = lambda c: conds.get(c, 0) > 0
        reqs, trigs = ct.get("aReqs") or [], ct.get("aTriggers") or []
        if any(has(c) for c in ct.get("aForbids") or []):
            r = False
        elif any(self.triggered(t, conds, depth + 1) for t in ct.get("aTriggersForbid") or []):
            r = False
        elif ct.get("bAND", True):
            r = all(has(c) for c in reqs) and all(self.triggered(t, conds, depth + 1) for t in trigs)
        else:
            r = (not reqs and not trigs) or any(has(c) for c in reqs) or any(self.triggered(t, conds, depth + 1) for t in trigs)
        return (not r) if ct.get("bNOT") else r

    def kind(self, name):
        """DataHandler.GetCondOwner's lookup: overlay -> base condowner -> item def, overlay images winning."""
        if name in self._kind:
            return self._kind[name]
        k = None
        for n in (name, name.strip()):
            o = self.t["cooverlays"].get(n)
            base = o["strCOBase"] if o else n
            co = self.t["condowners"].get(base)
            idef = self.t["items"].get((co or {}).get("strItemDef") or base)
            if idef:
                break
        if idef:
            k = Kind()
            k.name, k.idef, k.co = name, idef, co or {}
            k.img, k.norm = idef.get("strImg"), idef.get("strImgNorm")
            if o and o.get("strImg"):
                k.img, k.norm = o["strImg"], o.get("strImgNorm")
            k.conds = {s.split("=")[0] for s in k.co.get("aStartingConds", [])}
            k.system = "IsSystem" in k.conds or "IsLootSpawner" in k.conds
            k.sheet = bool(idef.get("bHasSpriteSheet"))
            k.ct = idef.get("ctSpriteSheet")
            k.anim = idef.get("objAnimation")
            k.z = float(idef.get("fZScale", 1.0))
            k.adds = list(idef.get("aSocketAdds") or [])
            k.w = max(1, int(idef.get("nCols", 1) or 1))
            k.h = len(k.adds) // k.w
            added = {}
            for a in k.adds:
                self.loot_conds(a, added)
            k.floor = "IsFloor" in added and "IsWall" not in added
            k.wall = "TILWallAdds" in k.adds                 # Item.bIsWall: its shadow boxes are lit like walls
            k.lights = [self.t["lights"][n] for n in idef.get("aLights") or [] if n in self.t["lights"]]
            k.boxes = []
            for s in idef.get("aShadowBoxes") or []:
                p = [v.strip() for v in s.split(",")]
                try:
                    k.boxes.append((float(p[0]), float(p[1]), float(p[2]), float(p[3]), len(p) > 4 and p[4].lower() == "true"))
                except (ValueError, IndexError):
                    pass
        self._kind[name] = k
        return k

    def ship(self, ref):
        """A ship by path, file name in data/ships (game or extra folders), or strName."""
        path = ref if os.path.isfile(ref) else None
        if not path:
            for root in reversed(self.roots):
                d = os.path.join(root, "data", "ships")
                if not os.path.isdir(d):
                    continue
                files = os.listdir(d)
                for fn in files:
                    if fn.lower() in (ref.lower() + ".json", ref.lower()):
                        path = os.path.join(d, fn)
                if path:
                    break
        if not path:
            die("no ship %r: give a path, or a file name from data/ships without .json" % ref)
        ships = [s for s in self._json(path) if isinstance(s, dict) and "aItems" in s]
        if not ships:
            die("no ship in " + path)
        return next((s for s in ships if s.get("strName") == ref), ships[0])


# ---------------------------------------------------------------- placing items

def rot_cw(lst, w):
    """TileUtils.RotateTilesCW: a row-major w-wide list turned a quarter clockwise (new width = old height)."""
    h = len(lst) // w
    return [lst[r * w + c] for c in range(w) for r in range(h - 1, -1, -1)]


class Placed:
    pass


def place(data, name, x, y, rot=0.0, order=0, src=None):
    k = data.kind(name)
    if k is None:
        return None
    p = Placed()
    p.kind, p.x, p.y, p.order, p.src = k, float(x), float(y), order, src
    # Item.fLastRotation: turns clockwise in quarters until within 45 degrees; sheet items (walls, conduits) never turn.
    p.cw = 0 if k.sheet else (-int(round(float(rot or 0) / 90.0))) % 4
    p.angle = (-90 * p.cw) % 360                     # counter-clockwise degrees, as Unity's z rotation and PIL
    adds, w, h = list(k.adds), k.w, k.h
    for _ in range(p.cw):
        if adds:
            adds = rot_cw(adds, w)
        w, h = h, w
    p.w, p.h = w, h
    tlx, tly = p.x - (w / 2.0 - 0.5), p.y + (h / 2.0 - 0.5)  # CondOwner.TLTileCoords
    p.tiles = []
    for i in range(h):
        for j in range(w):
            if i * w + j < len(adds):
                p.tiles.append((int(round(tlx + j)), int(round(tly - i)), adds[i * w + j]))
    p.frame = 0
    return p


def footprint(p):
    """Tiles an item covers: its sockets, or its picture if it has none."""
    if p.tiles:
        return {(tx, ty) for tx, ty, _ in p.tiles}
    w, h = max(1, p.w), max(1, p.h)
    return {(int(round(p.x - (w / 2.0 - 0.5) + j)), int(round(p.y + (h / 2.0 - 0.5) - i))) for i in range(h) for j in range(w)}


def ship_items(data, ship):
    out = []
    for n, it in enumerate(ship["aItems"]):
        if it.get("strParentID") or it.get("strSlotParentID"):
            continue                                  # inside a container or a slot: not drawn on the map
        p = place(data, it["strName"], it.get("fX", 0), it.get("fY", 0), it.get("fRotation", 0), n, it)
        if p:
            out.append(p)
        else:
            print("no item definition for %s" % it["strName"], file=sys.stderr)
    return out


def set_frames(data, placed):
    """Ship.cs after loading: each sheet item picks its frame from the four neighbouring tiles' conditions."""
    conds = {}
    for p in placed:
        for tx, ty, loot in p.tiles:
            data.loot_conds(loot, conds.setdefault((tx, ty), {}))
    for p in placed:
        if p.kind.sheet and p.kind.ct:
            tx, ty = int(round(p.x)), int(round(p.y))
            n = 0
            for bit, (dx, dy) in ((8, (0, 1)), (4, (-1, 0)), (2, (1, 0)), (1, (0, -1))):
                c = conds.get((tx + dx, ty + dy))
                if c and data.triggered(p.kind.ct, c):
                    n += bit
            p.frame = SHEET_FRAME[n]


# ---------------------------------------------------------------- drawing

def sprite(data, p, name):
    """The item's picture (or its normal map) as drawn: sheet frame or animation frame, stretched to whole tiles."""
    im = data.png(name)
    if im is None:
        return None
    k = p.kind
    if k.sheet:
        cols, rows = max(1, im.width // T), max(1, im.height // T)
        f = p.frame if p.frame < cols * rows else 0
        r, c = divmod(f, cols)
        im = im.crop((c * T, im.height - (r + 1) * T, (c + 1) * T, im.height - r * T))
    elif k.anim:
        cols, rows = max(1, k.anim.get("nSheetColumns", 1)), max(1, k.anim.get("nSheetRows", 1))
        im = im.crop((0, 0, im.width // cols, im.height // rows))
    w, h = max(1, round(im.width / T)) * T, max(1, round(im.height / T)) * T
    if (w, h) != im.size:
        im = im.resize((w, h), Image.NEAREST)
    return im


def rotated(im, angle):
    return im.rotate(angle, expand=True) if angle else im


def paste(dst, src, x, y):
    """alpha_composite that tolerates pictures hanging off the canvas."""
    x0, y0 = max(0, x), max(0, y)
    x1, y1 = min(dst.width, x + src.width), min(dst.height, y + src.height)
    if x1 <= x0 or y1 <= y0:
        return None
    s = src.crop((x0 - x, y0 - y, x1 - x, y1 - y))
    dst.alpha_composite(s, (x0, y0))
    return s, x0, y0


def turn(vx, vy, angle):
    a = math.radians(angle)
    return vx * math.cos(a) - vy * math.sin(a), vx * math.sin(a) + vy * math.cos(a)


class Frame:
    """The canvas: tile rectangle x0..x1, y0..y1 inclusive, in game coordinates (y up)."""

    def __init__(self, x0, y0, x1, y1):
        self.x0, self.y0, self.x1, self.y1 = x0, y0, x1, y1
        self.W, self.H = (x1 - x0 + 1) * T, (y1 - y0 + 1) * T
        self.ox, self.oy = x0 - 0.5, y1 + 0.5           # game coordinates of the top-left corner

    def px(self, x, y):
        return (x - self.ox) * T, (self.oy - y) * T


class Layers:
    """What the parts put on the canvas before any light: colours, normals, heights, lamp pictures, lights and shadow boxes."""


def layers(data, placed, fr, opts, extra_lights=()):
    vis = [p for p in placed if opts.show_system or not p.kind.system]
    vis.sort(key=lambda p: (round(p.kind.z * 100), p.order))   # renderQueue 2000 + fZScale * 100
    albedo = Image.new("RGBA", (fr.W, fr.H), (0, 0, 0, 0))
    normal = np.zeros((fr.H, fr.W, 3), np.float32)
    normal[..., 2] = 1
    depth = np.zeros((fr.H, fr.W), np.float32)        # the height of the topmost part, 0 to 1, as the game's depth picture holds it
    glow = Image.new("RGBA", (fr.W, fr.H), (0, 0, 0, 0))
    lights, blocks, missing = [], [], set()
    for p in placed:                                  # blocks and lights from every item, drawn or not, on or off canvas
        for bx, by, rx, ry, glass in p.kind.boxes:
            if not glass:
                ox, oy = turn(bx, by, p.angle)
                if p.cw % 2:
                    rx, ry = ry, rx
                blocks.append((p.x + ox, p.y + oy, abs(rx), abs(ry), p.kind.wall))
        if p.kind.system and not opts.show_system:
            continue
        for L in p.kind.lights:
            pos = L.get("ptPos") or {}
            ox, oy = turn(pos.get("x", 0) / T, pos.get("y", 0) / T, p.angle)
            lx, ly = p.x + ox, p.y + oy
            col = data.color(L.get("strColor"))
            if L.get("strColor") != "Blank" and col:
                lights.append((lx, ly, col[0], col[1], float(L.get("fRadius") or 6.0)))
            if L.get("strImg"):
                im = data.png(L["strImg"])
                if im is not None:
                    im = rotated(im, p.angle)
                    cx, cy = fr.px(lx, ly)
                    paste(glow, im, int(round(cx - im.width / 2)), int(round(cy - im.height / 2)))
    for L in extra_lights:
        lights.append(L)
    for p in vis:
        k = p.kind
        im = sprite(data, p, k.img)
        if im is None:
            missing.add(k.img or k.name)
            continue
        im = rotated(im, p.angle)
        cx, cy = fr.px(p.x, p.y)
        x, y = int(round(cx - im.width / 2)), int(round(cy - im.height / 2))
        if paste(albedo, im, x, y) is None:
            continue
        # normal buffer: this item's normals (turned with it) wherever it is opaque; flat where it has none
        nm = sprite(data, p, k.norm) if k.norm else None
        x0, y0 = max(0, x), max(0, y)
        x1, y1 = min(fr.W, x + im.width), min(fr.H, y + im.height)
        a = np.asarray(im)[y0 - y:y1 - y, x0 - x:x1 - x, 3] > 127
        if nm is not None:
            nm = rotated(nm, p.angle)
            if nm.size != im.size:
                nm = nm.resize(im.size, Image.NEAREST)
            # ShaderSetup.NormalPNGtoDXTnm: x from red, y from 1 - green (green points down the picture), z rebuilt
            raw = np.asarray(nm)[y0 - y:y1 - y, x0 - x:x1 - x].astype(np.float32) / 127.5 - 1
            nx, ny = raw[..., 0], -raw[..., 1]
            c, s = math.cos(math.radians(p.angle)), math.sin(math.radians(p.angle))
            nx, ny = nx * c - ny * s, nx * s + ny * c
            n = np.stack([nx, ny, np.sqrt(np.clip(1 - nx * nx - ny * ny, 0, 1))], -1)
        else:
            n = np.array([0, 0, 1], np.float32)
        region = normal[y0:y1, x0:x1]
        region[a] = n[a] if nm is not None else n
        depth[y0:y1, x0:x1][a] = min(max(k.z, 0.0), 1.0)
    if missing:
        print("missing pictures: " + ", ".join(sorted(missing)[:12]), file=sys.stderr)
    out = Layers()
    a = np.asarray(albedo).astype(np.float32) / 255
    out.rgb, out.normal, out.depth = a[..., :3] * a[..., 3:4], normal, depth
    out.glow, out.lights, out.blocks, out.missing = np.asarray(glow).astype(np.float32) / 255, lights, blocks, sorted(missing)
    return out


def draw(data, placed, fr, opts, extra_lights=(), shadows=True):
    got = layers(data, placed, fr, opts, extra_lights)
    rgb, normal, g, lights, blocks = got.rgb, got.normal, got.glow, got.lights, got.blocks
    if opts.flat:
        out = rgb * (1 - g[..., 3:4]) + g[..., :3] * g[..., 3:4]
        return finish(out, None, opts)
    lm = light_map(fr, lights, blocks if shadows else [], normal, opts)
    out = rgb * lm
    out = np.where(out > 0.8, 1 - 0.2 * np.exp(-(out - 0.8) / 0.2), out)   # ease into white instead of clipping flat
    out = out * (1 - g[..., 3:4]) + g[..., :3] * g[..., 3:4]  # lamp pictures are drawn unlit, over everything
    return finish(out, g, opts)


def finish(out, glow, opts):
    img = Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB")
    S = max(1, opts.scale)
    img = img.resize((img.width * S, img.height * S), Image.NEAREST)
    if glow is not None and opts.bloom > 0:
        # a little bloom round lamp pictures, as the game's post-processing gives them
        pm = Image.fromarray((np.clip(glow[..., :3] * glow[..., 3:4], 0, 1) * 255).astype(np.uint8), "RGB")
        pm = pm.resize(img.size, Image.BILINEAR).filter(ImageFilter.GaussianBlur(4 * S))
        b = np.asarray(pm).astype(np.float32) * opts.bloom * 2.0
        img = Image.fromarray(np.clip(np.asarray(img).astype(np.float32) + b, 0, 255).astype(np.uint8), "RGB")
    return img


def light_map(fr, lights, blocks, normal, opts):
    """Ambient plus a pool from each light: Visibility's radius and colour, a cubic falloff (nLightFalloff 3), shadows
    cast by the items' shadow boxes, and the normal maps tilting each pixel to or from the light. As in Visibility, a
    wall is lit to the depth of its box's half-width from the faces the light sees, and any other box is lit whole once
    the light reaches it."""
    acc = np.full((fr.H, fr.W, 3), opts.ambient, np.float32)
    xs = fr.ox + (np.arange(fr.W) + 0.5) / T
    ys = fr.oy - (np.arange(fr.H) + 0.5) / T
    # shadow box grids, 8 cells a tile, over the canvas plus the reach of the longest light: walls counted, other
    # boxes by number so a box does not shade itself
    reach = min(20.0, max([L[4] for L in lights] or [0]))
    G = 8
    gx0, gy1 = fr.ox - reach, fr.oy + reach
    gw, gh = int((fr.W / T + 2 * reach) * G), int((fr.H / T + 2 * reach) * G)
    walls = np.zeros((gh, gw), np.int16)
    boxes = np.full((gh, gw), -1, np.int32)
    rects = []
    for n, (bx, by, rx, ry, wall) in enumerate(blocks):
        c0, c1 = int(math.floor((bx - rx - gx0) * G + 0.5)), int(math.floor((bx + rx - gx0) * G + 0.5))
        r0, r1 = int(math.floor((gy1 - (by + ry)) * G + 0.5)), int(math.floor((gy1 - (by - ry)) * G + 0.5))
        c0, c1, r0, r1 = max(c0, 0), min(c1, gw), max(r0, 0), min(r1, gh)
        if c1 > c0 and r1 > r0:
            if wall:
                walls[r0:r1, c0:c1] += 1
            else:
                boxes[r0:r1, c0:c1] = n
            rects.append((bx, by, rx, ry, wall, r0, r1, c0, c1))
    C = 4                                             # shadows worked out on 4 px cells, then smoothed up
    cw, ch = fr.W // C, fr.H // C
    cxs = fr.ox + (np.arange(cw) + 0.5) * C / T
    cys = fr.oy - (np.arange(ch) + 0.5) * C / T
    for lx, ly, rgb, alpha, R in lights:
        if lx < fr.ox - R or lx > fr.ox + fr.W / T + R or ly > fr.oy + R or ly < fr.oy - fr.H / T - R:
            continue
        # pixel window the light can reach
        i0 = max(0, int((fr.oy - (ly + R)) * T)); i1 = min(fr.H, int(math.ceil((fr.oy - (ly - R)) * T)))
        j0 = max(0, int((lx - R - fr.ox) * T)); j1 = min(fr.W, int(math.ceil((lx + R - fr.ox) * T)))
        if i1 <= i0 or j1 <= j0:
            continue
        dx = xs[j0:j1][None, :] - lx
        dy = ys[i0:i1][:, None] - ly
        d = np.sqrt(dx * dx + dy * dy)
        att = np.clip(1 - d / R, 0, 1) ** 3
        if not att.any():
            continue
        # shadows: march from the light to each cell. Boxes round the light itself (a lamp in its fitting) do not count.
        wl, bl = walls, boxes
        own = [r for r in rects if abs(lx - r[0]) < r[2] and abs(ly - r[1]) < r[3]]
        if own:
            wl, bl = walls.copy(), boxes.copy()
            for _, _, _, _, wall, r0, r1, c0, c1 in own:
                if wall:
                    wl[r0:r1, c0:c1] -= 1
                else:
                    bl[r0:r1, c0:c1] = -1
        ci0, ci1, cj0, cj1 = i0 // C, -(-i1 // C), j0 // C, -(-j1 // C)
        shape = (ci1 - ci0, cj1 - cj0)
        tx = np.broadcast_to(cxs[cj0:cj1][None, :], shape).ravel()
        ty = np.broadcast_to(cys[ci0:ci1][:, None], shape).ravel()
        dist = np.hypot(tx - lx, ty - ly)
        near = np.flatnonzero(dist < R + 0.5)
        hit, inwall = np.ones(tx.size, bool), np.zeros(tx.size, bool)
        steps = max(2, int(min(R, dist.max()) * G * 1.2))
        t = (np.arange(steps) + 0.5) / steps
        for k in range(0, near.size, 2048):          # in chunks, to keep memory down on whole-ship renders
            idx = near[k:k + 2048]
            gc = ((lx + (tx[idx, None] - lx) * t - gx0) * G).astype(np.int32)
            gr = ((gy1 - (ly + (ty[idx, None] - ly) * t)) * G).astype(np.int32)
            ok = (gc >= 0) & (gc < gw) & (gr >= 0) & (gr < gh)
            gc, gr = np.where(ok, gc, 0), np.where(ok, gr, 0)
            w = (wl[gr, gc] > 0) & ok
            sb = np.where(ok, bl[gr, gc], -1)         # the box each sample is in; the last is the cell's own
            hit[idx] = w.any(axis=1) | ((sb >= 0) & (sb != sb[:, -1:])).any(axis=1)
            inwall[idx] = w[:, -1]
        lit, inwall = ~hit.reshape(shape), inwall.reshape(shape)
        # walls: lit half a tile deep behind any open ground the light reaches (Visibility's skirt, 0.5 for a 1x1 wall)
        src = np.pad(lit & ~inwall, 2)
        grown = np.zeros(shape, bool)
        for di in range(-2, 3):
            for dj in range(-2, 3):
                if di * di + dj * dj <= 4:
                    grown |= src[2 + di:2 + di + shape[0], 2 + dj:2 + dj + shape[1]]
        lit = np.where(inwall, grown, lit).astype(np.float32)
        big = Image.fromarray(lit, "F").resize(((cj1 - cj0) * C, (ci1 - ci0) * C), Image.BILINEAR)
        vis = np.asarray(big)[i0 - ci0 * C:i1 - ci0 * C, j0 - cj0 * C:j1 - cj0 * C]
        # normal maps: light sits fLightZ (0.25) of its radius above the floor; flat ground gets exactly the falloff
        h = 0.25 * R
        inv = 1 / np.sqrt(d * d + h * h)
        n = normal[i0:i1, j0:j1]
        ndl = (-dx * n[..., 0] - dy * n[..., 1] + h * n[..., 2]) * inv
        shade = np.clip(1 + opts.normals * (ndl - h * inv), 0.35, 1.65)   # gentle: the game's shader is not readable
        acc[i0:i1, j0:j1] += (att * vis * shade)[..., None] * (rgb * alpha * opts.gain)[None, None, :]
    return acc


# ---------------------------------------------------------------- as the game's own ship pictures show it

# The game's light, as the stock pictures in images/ships show it. The shapes are the game's code (Visibility: what a light
# sees, with the skirt that lights a wall half a tile deep). The shaders cannot be read, so their sums were found by
# measuring 27 stock pictures of five ships against their ship files; drawn this way those come out within about 1 level in
# 255 on average. For a light of radius R, a pixel at distance d gets
#     1.5 x colour x alpha x (n.l) / (1 + 3 (d/R)^2),  with l from a light 0.5 R above the floor and n's z taken as 1,
# and lights add as screens do: a + b (1 - a). No light, no picture: the game has no ambient light. Then the ambient
# occlusion: 8 rings, each 0.0435 of a tile further out; the n-th darkens by the step up to the taller part there / n, at
# most by 0.6, and the darkest counts. Lamp pictures are added last, their alpha counted twice.
ANGLES = 7200                                         # a light's view, in twentieths of a degree
SHOT = (800, 600)                                     # ScreenshotUtil.TakeScreenShot, from a view 1080 pixels high


def crossing(p, q, c, s):
    """How far along each ray (c, s) from the light the line p-q is."""
    with np.errstate(divide="ignore", invalid="ignore"):
        return ((q[1] - p[1]) * p[0] - (q[0] - p[0]) * p[1]) / ((q[1] - p[1]) * c - (q[0] - p[0]) * s)


def seen_from(p, q):
    """The rays that meet p-q, or None if the light is behind it (Visibility.AddOccluder: only faces turned to the light count)."""
    a0, a1 = math.atan2(p[1], p[0]), math.atan2(q[1], q[0])
    if a1 < a0:
        a1 += 2 * math.pi
    if a1 == a0 or a1 - a0 >= math.pi:
        return None
    step = 2 * math.pi / ANGLES
    i0, i1 = math.ceil((a0 + math.pi) / step - 0.5), math.floor((a1 + math.pi) / step - 0.5)
    return np.arange(i0, i1 + 1) % ANGLES if i1 >= i0 else None


def light_reach(lx, ly, R, blocks):
    """Visibility.LateUpdate: how far the light reaches along each ray, and the boxes (not walls) it lights whole."""
    step = 2 * math.pi / ANGLES
    th = -math.pi + (np.arange(ANGLES) + 0.5) * step
    c, s = np.cos(th), np.sin(th)
    ring = [np.array([math.cos(a), math.sin(a)]) * (R - 0.5) for a in (-math.pi + i * math.pi / 32 for i in range(65))]
    faces = [(ring[i], ring[i + 1], 0.5, None) for i in range(64)]    # from, to, how deep its skirt is, whose it is
    best, who = np.full(ANGLES, np.inf), np.zeros(ANGLES, int)

    def add(n):
        p, q = faces[n][:2]
        rays = seen_from(p, q)
        if rays is not None:
            r = crossing(p, q, c[rays], s[rays])
            near = r < best[rays] - 1e-7
            best[rays[near]], who[rays[near]] = r[near], n
    for n in range(64):
        add(n)
    for b, (bx, by, rx, ry, wall) in enumerate(blocks):
        x, y = bx - lx, by - ly
        if math.hypot(x, y) > R + 2 * max(rx, ry):
            continue
        tl, tr, br, bl = [np.array(v) for v in ((x - rx, y + ry), (x + rx, y + ry), (x + rx, y - ry), (x - rx, y - ry))]
        for p, q in ((tl, tr), (tr, br), (br, bl), (bl, tl)):
            faces.append((p, q, max(rx, ry) if wall else 0.0, b))
            add(len(faces) - 1)
    # what is seen, in turn, as edges; neighbours in one line are one edge
    edges, whole = [], set()
    cuts = np.concatenate([[0], np.flatnonzero(np.diff(who)) + 1, [ANGLES]])
    for i0, i1 in zip(cuts[:-1], cuts[1:]):
        p, q, deep, b = faces[who[i0]]
        ends = []
        for i, corner in ((i0, p), (i1, q)):
            a = -math.pi + i * step
            v = np.array([math.cos(a), math.sin(a)]) * crossing(p, q, math.cos(a), math.sin(a))
            ends.append(corner if math.hypot(*(v - corner)) < 0.02 else v)
        if b is not None and not blocks[b][4]:
            whole.add(b)
        if edges and edges[-1][2] == deep and math.hypot(*(edges[-1][1] - ends[0])) < 0.02:
            u, w = ends[1] - edges[-1][0], edges[-1][1] - edges[-1][0]
            if abs(u[0] * w[1] - u[1] * w[0]) < 0.01 * math.hypot(*u):
                edges[-1][1] = ends[1]
                continue
        edges.append([ends[0], ends[1], deep])
    # Visibility.EmitSkirt: each edge pushed back by its depth, corners closed up, breaks stretched towards the shadow's edge
    back = []
    for p, q, deep in edges:
        d = (p - q) / max(math.hypot(*(p - q)), 1e-9)
        o = np.array([-d[1], d[0]]) * deep
        back.append([p + o, q + o])

    def meet(a, b, c_, d_):
        r, t = b - a, d_ - c_
        den = r[0] * t[1] - r[1] * t[0]
        return None if abs(den) < 1e-5 else ((c_ - a)[0] * t[1] - (c_ - a)[1] * t[0]) / den

    def stretch(a, b, to):
        t = meet(a, b, np.zeros(2), to)
        return to.copy() if t is None else a + min(t, 1 + 0.5 / max(math.hypot(*(b - a)), 1e-9)) * (b - a)
    for i in range(len(edges)):
        j = (i + 1) % len(edges)
        here, there = edges[i][1], edges[j][0]
        if math.hypot(*(here - there)) < 0.02:
            t = meet(back[i][0], back[i][1], back[j][0], back[j][1])
            if t is not None:
                back[i][1] = back[i][0] + t * (back[i][1] - back[i][0])
                back[j][0] = back[i][1].copy()
        else:
            back[i][1] = stretch(back[i][0], back[i][1], here)
            back[j][0] = stretch(back[j][1], back[j][0], there)
    reach = np.full(ANGLES, 0.5)
    for i in range(len(back)):
        for p, q in ((back[i][0], back[i][1]), (back[i][1], back[(i + 1) % len(back)][0])):
            rays = seen_from(p, q)
            if rays is not None:
                r = crossing(p, q, c[rays], s[rays])
                reach[rays] = np.maximum(reach[rays], np.where(np.isfinite(r) & (r > 0), r, 0))
    return reach, [blocks[b] for b in sorted(whole)]


def shot_centre(tiles):
    """ScreenshotUtil.GetCenteredPosition, quirks and all: the picture's middle and its zoom, from tiles in the game's order.
    A room's picture may miss much of the room: it goes by two tiles picked on the way through the list, not by the bounds."""
    a = b = None
    for t in tiles:
        if a is None:
            a = t
        elif b is None:
            b = t
        elif a[0] > t[0] or a[1] < t[1]:
            a = t
        elif b[0] < t[0] or b[1] > t[1]:
            b = t
    if a is None or b is None:
        return 0.0, 0.0, 10.0
    return (a[0] + b[0]) / 2.0, (a[1] + b[1]) / 2.0, max(math.dist(a, b), 5.0)


def screenshot(got, fr, centre):
    """The picture ScreenshotUtil takes of these layers: centre is (x, y, orthographic size)."""
    cx, cy, zoom = centre
    ppt = 540.0 / zoom                                # pixels a tile
    W, H = SHOT
    X, Y = cx + (np.arange(W) + 0.5 - W / 2) / ppt, cy - (np.arange(H) + 0.5 - H / 2) / ppt

    def pick(a, xs=X, ys=Y):
        c, r = np.floor((xs - fr.ox) * T).astype(int), np.floor((fr.oy - ys) * T).astype(int)
        ok_c, ok_r = (c >= 0) & (c < fr.W), (r >= 0) & (r < fr.H)
        out = np.zeros((H, W) + a.shape[2:], np.float32)
        out[np.ix_(ok_r, ok_c)] = a[np.ix_(r[ok_r], c[ok_c])]
        return out
    rgb, normal, glow, high = pick(got.rgb), pick(got.normal), pick(got.glow), pick(got.depth)
    out = np.zeros((H, W, 3), np.float32)
    for lx, ly, colour, alpha, R in got.lights:
        cols, rows = np.flatnonzero(np.abs(X - lx) < R + 0.5), np.flatnonzero(np.abs(Y - ly) < R + 0.5)
        if not len(cols) or not len(rows):
            continue
        at = np.ix_(rows, cols)
        dx, dy = X[cols][None, :] - lx, Y[rows][:, None] - ly
        d2 = dx * dx + dy * dy
        reach, whole = light_reach(lx, ly, R, got.blocks)
        ray = ((np.arctan2(*np.broadcast_arrays(dy, dx)) + math.pi) / (2 * math.pi) * ANGLES).astype(int) % ANGLES
        lit = d2 <= reach[ray] ** 2
        for bx, by, rx, ry, _ in whole:
            lit |= (np.abs(X[cols] - bx) <= rx)[None, :] & (np.abs(Y[rows] - by) <= ry)[:, None]
        if not lit.any():
            continue
        n = normal[at]
        u2 = d2 / (R * R)
        nl = np.clip((-dx / R * n[..., 0] - dy / R * n[..., 1] + 0.5) / np.sqrt(u2 + 0.25), 0, None)
        add = np.clip((1.5 * alpha * lit * nl / (1 + 3 * u2))[..., None] * colour * rgb[at], 0, 1)
        out[at] += add * (1 - out[at])
    dark = np.zeros((H, W), np.float32)
    for ring in range(1, 9):
        for a in range(8):
            r = 0.0435 * ring
            up = pick(got.depth, X + r * math.cos(a * math.pi / 4), Y + r * math.sin(a * math.pi / 4)) - high
            dark = np.maximum(dark, up / ring)
    out = out * (1 - np.minimum(dark, 0.6))[..., None] + glow[..., :3] * glow[..., 3:4] ** 2
    return Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB")


def grid_overlay(img, fr, opts):
    S = max(1, opts.scale)
    d = ImageDraw.Draw(img, "RGBA")
    font = ImageFont.load_default(size=max(9, 4 * S))
    for x in range(fr.x0, fr.x1 + 2):
        X = int((x - 0.5 - fr.ox) * T * S)
        d.line([(X, 0), (X, img.height)], fill=(255, 255, 255, 60 if x % 5 else 120))
    for y in range(fr.y0 - 1, fr.y1 + 1):
        Y = int((fr.oy - (y + 0.5)) * T * S)
        d.line([(0, Y), (img.width, Y)], fill=(255, 255, 255, 60 if (y + 1) % 5 else 120))
    for x in range(fr.x0, fr.x1 + 1):
        for y in range(fr.y0, fr.y1 + 1):
            if x % 5 == 0 and y % 5 == 0:
                X, Y = (x - fr.ox) * T * S, (fr.oy - y) * T * S
                d.text((X - 7 * S, Y - 3 * S), "%d,%d" % (x, y), fill=(255, 255, 0, 230), font=font,
                       stroke_width=1, stroke_fill=(0, 0, 0, 255))


# ---------------------------------------------------------------- rooms, scenes, sheets

def ship_rooms(ship):
    """Each room's spec and tile bounds; tile index = row * nCols + col from the top-left at vShipPos."""
    sx, sy, nc = ship["vShipPos"]["x"], ship["vShipPos"]["y"], ship["nCols"]
    out = []
    for r in ship.get("aRooms", []):
        if r.get("bVoid") or not r.get("aTiles"):
            continue
        xs = [sx + i % nc for i in r["aTiles"]]
        ys = [sy - i // nc for i in r["aTiles"]]
        out.append((r.get("roomSpec", "?"), len(r["aTiles"]), (int(min(xs)), int(min(ys)), int(max(xs)), int(max(ys)))))
    return out


def ship_bounds(ship):
    sx, sy = ship["vShipPos"]["x"], ship["vShipPos"]["y"]
    return int(sx), int(sy - ship["nRows"] + 1), int(sx + ship["nCols"] - 1), int(sy)


def pick_bounds(ship, room=None, crop=None, margin=1):
    if crop:
        x0, y0, x1, y1 = [int(round(float(v))) for v in (crop.split(",") if isinstance(crop, str) else crop)]
        return min(x0, x1), min(y0, y1), max(x0, x1), max(y0, y1)
    if room:
        spec, _, nth = room.partition("#")
        rooms = [r for r in ship_rooms(ship) if r[0].lower() == spec.lower()]
        if not rooms:
            die("no room %r; this ship has: %s" % (spec, ", ".join(sorted({r[0] for r in ship_rooms(ship)}))))
        idx = int(nth or 1) - 1
        if not 0 <= idx < len(rooms):
            die("%s has %d room(s) of kind %s" % (ship.get("strName"), len(rooms), spec))
        x0, y0, x1, y1 = rooms[idx][2]
        return x0 - margin, y0 - margin, x1 + margin, y1 + margin
    return ship_bounds(ship)


def apply_scene(data, placed, scene):
    """Removals, then additions. Items overlap a lot in ship files (a hatch's sockets reach under its neighbours), so
    an item counts as being in a rectangle when its centre is, and a named removal goes by the tiles the item covers."""
    def centred(p, x0, y0, x1, y1):
        return min(x0, x1) - 0.5 <= p.x <= max(x0, x1) + 0.5 and min(y0, y1) - 0.5 <= p.y <= max(y0, y1) + 0.5

    def drop(goes, verb):
        for p in placed:
            if goes(p):
                print("%s %s at centre %g,%g" % (verb, p.kind.name.strip(), p.x, p.y))
        placed[:] = [p for p in placed if not goes(p)]
    for r in scene.get("remove", []):
        x0, y0, x1, y1 = r["rect"] if "rect" in r else (r["x"], r["y"], r["x"], r["y"])
        if r.get("name"):
            box = {(x, y) for x in range(int(min(x0, x1)), int(max(x0, x1)) + 1) for y in range(int(min(y0, y1)), int(max(y0, y1)) + 1)}
            drop(lambda p: p.kind.name.strip() == r["name"].strip() and bool(footprint(p) & box), "removed")
        else:
            drop(lambda p: (r.get("floors") or not p.kind.floor) and centred(p, x0, y0, x1, y1), "removed")
    order = max([p.order for p in placed] or [0]) + 1
    for n, it in enumerate(scene.get("items", [])):
        name, rot = it["name"], it.get("rot", 0)
        p = place(data, name, 0, 0, rot, order + n, {"strName": name})
        if p is None:
            die("no item definition for %r (looked in the game and in: %s)" % (name, ", ".join(data.roots[1:]) or "no extra folders"))
        if "tl" in it:
            tx, ty = it["tl"]
            p = place(data, name, tx + (p.w / 2.0 - 0.5), ty - (p.h / 2.0 - 0.5), rot, order + n, {"strName": name})
        else:
            p = place(data, name, it["x"], it["y"], rot, order + n, {"strName": name})
        if it.get("replace"):
            x0, x1 = p.x - p.w / 2.0 + 0.5, p.x + p.w / 2.0 - 0.5
            y0, y1 = p.y - p.h / 2.0 + 0.5, p.y + p.h / 2.0 - 0.5
            keep = lambda q: q.kind.floor or (q.kind.sheet and not q.kind.wall)   # floors, conduits and the like
            drop(lambda q: not keep(q) and centred(q, x0, y0, x1, y1), "replaced")
        placed.append(p)
        print("placed %s at centre %g,%g, %dx%d tiles, rotation %d" % (name, p.x, p.y, p.w, p.h, p.angle))
    lights = []
    for L in scene.get("lights", []):
        col = data.color(L.get("color", "WhiteWarm")) or (np.ones(3), 0.3)
        lights.append((float(L["x"]), float(L["y"]), col[0], col[1], float(L.get("radius", 18))))
    return lights


def states(data, name):
    """The forms the data defines for an item: on, off, open, closed, damaged, patched, loose (by name, as the game's
    own state changes swap one condowner for another), plus a cooverlay's mode switches."""
    base = name
    for suf in sorted(STATE_SUFFIXES, key=len, reverse=True):
        if suf and name.endswith(suf) and data.kind(name[:-len(suf)]):
            base = name[:-len(suf)]
            break
    names = [base + s for s in STATE_SUFFIXES]
    o = data.t["cooverlays"].get(base)
    if o:
        names += (o.get("mapModeSwitches") or [])[1::2]
    seen, out = set(), []
    for n in names:
        if n not in seen and data.kind(n):
            seen.add(n)
            out.append(n)
    return out or die("no item definition for %r" % name)


def sheet(data, name, opts):
    """Rows: the item's states. Columns: rotations 0, 90, 180, 270. A wall-like item (one that joins its neighbours)
    is drawn instead as a ring with a cross through it, so every kind of join shows."""
    rows = states(data, name)

    def tiles(k):                                     # width and height drawn, unrotated: sockets or picture
        im = data.png(k.img)
        w, h = k.w, max(k.h, 1)
        if im is not None and not k.sheet:
            w, h = max(w, round(im.width / T)), max(h, round(im.height / T))
        return w, h
    kinds = [data.kind(n) for n in rows]
    size = max(max(tiles(k)) for k in kinds)
    if any(k.sheet for k in kinds):
        size = max(size, 5)
    cell = size + 2                                   # a tile of floor all round
    cols = 1 if all(k.sheet for k in kinds) else 4
    placed, lights, order = [], [], 0
    for r, n in enumerate(rows):
        k = data.kind(n)
        for c in range(cols):
            L, Tp = c * cell, -r * cell               # left column and top row of this cell
            for i in range(cell):
                for j in range(cell):
                    p = place(data, opts.floor, L + j, Tp - i, 0, order)
                    if p is None:
                        die("no floor item %r" % opts.floor)
                    placed.append(p)
                    order += 1
            if k.sheet:
                if c == 0:                            # ends, corners, tees and a crossing
                    o = (cell - 5) // 2
                    for x in range(5):
                        for y in range(5):
                            if (x in (0, 4) or y in (0, 4) or x == 2 or y == 2) and (x, y) not in ((2, 0), (0, 2)):
                                placed.append(place(data, n, L + o + x, Tp - o - y, 0, order + 100000))
            else:
                w, h = tiles(k) if c % 2 == 0 else tiles(k)[::-1]
                x = L + (cell - w) // 2 + (w - 1) / 2.0  # centred, on the tile grid as the game places it
                y = Tp - (cell - h) // 2 - (h - 1) / 2.0
                placed.append(place(data, n, x, y, c * 90, order + 100000))
            cx, cy = L + (cell - 1) / 2.0, Tp - (cell - 1) / 2.0
            lights.append((cx - cell * 0.15, cy + cell * 0.15, np.array([1.0, 0.92, 0.82]), 0.45, cell * 2.5))
    fr = Frame(0, -(len(rows) * cell - 1), cols * cell - 1, 0)
    set_frames(data, placed)
    img = draw(data, placed, fr, opts, lights, shadows=False)   # no shadows: the item itself is the subject
    # labels: rotation across the top, state down the left
    S = max(1, opts.scale)
    font = ImageFont.load_default(size=max(12, 5 * S))
    lw = max(int(font.getlength(n)) for n in rows) + 16
    top = 8 * S + 16
    out = Image.new("RGB", (img.width + lw, img.height + top), (24, 24, 28))
    out.paste(img, (lw, top))
    d = ImageDraw.Draw(out)
    for c in range(cols):
        d.text((lw + c * cell * T * S + 6, 4), "rotation %d" % (c * 90) if cols > 1 else "joins", fill=(230, 230, 230), font=font)
    for r, n in enumerate(rows):
        d.text((6, top + r * cell * T * S + cell * T * S // 2 - 8), n, fill=(230, 230, 230), font=font)
    return out


# ---------------------------------------------------------------- command line

def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0], formatter_class=argparse.RawDescriptionHelpFormatter,
                                 epilog=__doc__.split("\n\n", 1)[1])
    ap.add_argument("mode", choices=("list", "ship", "scene", "sheet"))
    ap.add_argument("what", help="ship (file name in data/ships or a path), scene file, or item name")
    ap.add_argument("--game", default=os.environ.get("GAME"))
    ap.add_argument("--extra", action="append", default=[], help="mod-style folder with data/ and images/")
    ap.add_argument("--room", help="room kind from 'list', e.g. Reactor or Engineering#2")
    ap.add_argument("--crop", help="x0,y0,x1,y1 in tiles, inclusive")
    ap.add_argument("--margin", type=int, default=1, help="tiles round a --room (default 1)")
    ap.add_argument("--floor", default="ItmFloorTSDO01", help="floor for contact sheets")
    ap.add_argument("--flat", action="store_true", help="no lighting: the pictures as they are")
    ap.add_argument("--ambient", type=float, default=0.05, help="light where no lamp reaches (the game has none)")
    ap.add_argument("--gain", type=float, default=2.4, help="light strength")
    ap.add_argument("--normals", type=float, default=0.6, help="normal map strength (0 = off)")
    ap.add_argument("--bloom", type=float, default=0.35, help="glow round lamp pictures")
    ap.add_argument("--scale", type=int, default=3)
    ap.add_argument("--grid", action="store_true")
    ap.add_argument("--show-system", action="store_true", help="draw loot spawners and other hidden markers")
    ap.add_argument("-o", "--out")
    argv, i = sys.argv[1:], 0
    while i < len(argv) - 1:                          # "--crop -6,-3,14,12": argparse would read -6,... as an option
        if argv[i] == "--crop":
            argv[i:i + 2] = ["--crop=" + argv[i + 1]]
        i += 1
    o = ap.parse_args(argv)
    if not o.game:
        die("set GAME or --game to the Ostranauts folder")

    extras, scene = list(o.extra), None
    if o.mode == "scene":
        with open(o.what, encoding="utf-8-sig") as fh:
            scene = json.load(fh)
        here = os.path.dirname(os.path.abspath(o.what))
        extras = [os.path.join(here, e) for e in scene.get("extra", [])] + extras
    data = Data(o.game, extras)
    stem = os.path.splitext(os.path.basename(o.what))[0]

    if o.mode == "list":
        ship = data.ship(o.what)
        print("%s: tiles %s (x0,y0,x1,y1)" % (ship.get("strName"), ",".join(map(str, ship_bounds(ship)))))
        seen = {}
        for spec, n, b in ship_rooms(ship):
            seen[spec] = seen.get(spec, 0) + 1
            print("  --room %-22s %4d tiles   --crop %s" % (spec + ("#%d" % seen[spec] if seen[spec] > 1 else ""), n,
                                                           ",".join(map(str, b))))
        return
    if o.mode == "sheet":
        img = sheet(data, o.what, o)
        name = "sheet-" + o.what
    else:
        if scene is not None:
            ship = data.ship(scene["ship"]) if scene.get("ship") else None
            room, crop = scene.get("room") or o.room, scene.get("crop") or o.crop
            name = stem
        else:
            ship, room, crop = data.ship(o.what), o.room, o.crop
            name = (stem + ("-" + room.replace("#", "") if room else "") + ("-crop" if crop else "")).replace(" ", "_")
        if ship is None:
            die("a scene needs a \"ship\"")
        placed = ship_items(data, ship)
        extra_lights = apply_scene(data, placed, scene) if scene is not None else []
        fr = Frame(*pick_bounds(ship, room, crop, o.margin))
        set_frames(data, placed)
        img = draw(data, placed, fr, o, extra_lights)
        if o.grid:
            grid_overlay(img, fr, o)
        print("tiles %d,%d to %d,%d" % (fr.x0, fr.y0, fr.x1, fr.y1))
    out = o.out or os.path.join(REPO, "out", "studio", name + (".flat" if o.flat else "") + ".png")
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    img.save(out)
    print(out)


if __name__ == "__main__":
    main()
