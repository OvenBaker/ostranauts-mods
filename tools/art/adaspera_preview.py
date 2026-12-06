"""Draws the Workshop preview for Ad Aspera Per Ostra. Original art, no game assets.
Usage: python3 adaspera_preview.py out.png"""
import sys, math, random
from PIL import Image, ImageDraw, ImageFilter, ImageFont

W = H = 1024
S = 2                                   # supersample
MONO_B = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf"
MONO = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf"

def font(path, size): return ImageFont.truetype(path, size * S)

img = Image.new("RGB", (W * S, H * S), (7, 9, 14))
px = img.load()

# Background: a faint warm glow from the sun's corner, falling to near-black.
sunx, suny = -140 * S, 250 * S
for y in range(H * S):
    for x in range(0, W * S):
        d = math.hypot(x - sunx, y - suny) / (W * S)
        g = max(0.0, 1.0 - d / 1.15) ** 2.4
        px[x, y] = (int(7 + 120 * g), int(9 + 78 * g), int(14 + 22 * g))

rnd = random.Random(7)
d = ImageDraw.Draw(img, "RGBA")
for _ in range(420):
    x, y = rnd.randrange(W * S), rnd.randrange(H * S)
    a = rnd.choice([40, 60, 90, 140])
    r = rnd.choice([1, 1, 1, 2])
    d.ellipse([x, y, x + r, y + r], fill=(220, 225, 235, a))

# The sun itself, mostly off the left edge.
glow = Image.new("RGBA", img.size, (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
for r, a in [(330, 26), (250, 40), (190, 70), (150, 120)]:
    gd.ellipse([sunx - r * S, suny - r * S, sunx + r * S, suny + r * S], fill=(255, 190, 70, a))
gd.ellipse([sunx - 128 * S, suny - 128 * S, sunx + 128 * S, suny + 128 * S], fill=(255, 236, 170, 255))
glow = glow.filter(ImageFilter.GaussianBlur(14 * S))
img.paste(glow, (0, 0), glow)
d = ImageDraw.Draw(img, "RGBA")

# Ship plan: '#' wall, '.' floor, 'D' door, ' ' space. Top-down, like the game's deck view.
PLAN = [list(r) for r in [
    "      #######       ",
    "    ###.....###     ",
    "  ###.........#     ",
    "  #...........##### ",
    "###...............##",
    "#..................#",
    "#..................#",
    "#..................#",
    "###...............##",
    "  #...........##### ",
    "  ###.........#     ",
    "    ###.....###     ",
    "      #######       ",
]]
# Inner bulkheads split the hull into four compartments, joined by doors.
for r in range(1, 12): PLAN[r][8] = "#"
for c in range(8, 15): PLAN[6][c] = "#"
for r in range(3, 10): PLAN[r][14] = "#"
DOORS = [(8, 4), (8, 8), (14, 5), (14, 7)]
for c, r in DOORS: PLAN[r][c] = "D"
PLAN = ["".join(r) for r in PLAN]
T = 34 * S
cols, rows = len(PLAN[0]), len(PLAN)
ox, oy = (W * S - cols * T) // 2 + 34 * S, 388 * S
cell = lambda c, r: PLAN[r][c] if 0 <= r < rows and 0 <= c < cols else " "
solid = lambda c, r: cell(c, r) != " "

# Sunlight direction: from the sun at upper left, travelling right and slightly down.
cx0, cy0 = ox + cols * T / 2, oy + rows * T / 2
lx, ly = cx0 - sunx, cy0 - suny
ln = math.hypot(lx, ly); lx, ly = lx / ln, ly / ln

# Shadow the hull throws, drawn as fading copies of its outline along the light.
mask = Image.new("L", img.size, 0)
md = ImageDraw.Draw(mask)
for r in range(rows):
    for c in range(cols):
        if solid(c, r): md.rectangle([ox + c * T, oy + r * T, ox + (c + 1) * T, oy + (r + 1) * T], fill=255)
shadow = Image.new("L", img.size, 0)
steps = 90
for k in range(steps, 0, -1):
    off = (int(lx * k * 9 * S), int(ly * k * 9 * S))
    layer = Image.new("L", img.size, 0)
    layer.paste(mask, off)
    shadow = Image.composite(Image.new("L", img.size, int(150 * (1 - k / steps) ** 1.3)), shadow, layer)
shadow = shadow.filter(ImageFilter.GaussianBlur(6 * S))
img.paste(Image.new("RGB", img.size, (3, 4, 8)), (0, 0), shadow)
d = ImageDraw.Draw(img, "RGBA")

# Light rays reaching the hull.
for i in range(-6, 12):
    px0 = sunx + 200 * S
    py0 = suny + i * 46 * S
    t = (ox - 40 * S - px0) / lx
    x1, y1 = px0 + lx * t, py0 + ly * t
    if oy - 60 * S < y1 < oy + rows * T + 60 * S:
        for seg in range(24):
            a = int(90 * (seg / 24))
            xa, ya = px0 + lx * t * seg / 24, py0 + ly * t * seg / 24
            xb, yb = px0 + lx * t * (seg + 1) / 24, py0 + ly * t * (seg + 1) / 24
            d.line([xa, ya, xb, yb], fill=(255, 205, 100, a), width=2 * S)

def lit(c, r, nx, ny):
    """An outer face is lit if it faces the sun and a ray towards the sun leaves the ship."""
    if nx * lx + ny * ly >= -0.05: return False
    x, y = c + 0.5 + nx * 0.6, r + 0.5 + ny * 0.6
    for _ in range(60):
        x -= lx * 0.25; y -= ly * 0.25
        if solid(int(math.floor(x)), int(math.floor(y))): return False
    return True

def mix(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))
WARM, MID, COLD = (214, 120, 52), (96, 92, 98), (44, 70, 110)

# Compartments: flood-fill the floor into rooms, each with its own air temperature.
room_of = {}
rooms = []
for r in range(rows):
    for c in range(cols):
        if cell(c, r) == "." and (c, r) not in room_of:
            idx = len(rooms); stack = [(c, r)]; cells = []
            while stack:
                x, y = stack.pop()
                if (x, y) in room_of or cell(x, y) != ".": continue
                room_of[(x, y)] = idx; cells.append((x, y))
                stack += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
            rooms.append(cells)
HOT, WARM, MILD, COOL = (226, 86, 40), (188, 92, 62), (72, 96, 150), (36, 74, 150)
def room_colour(cells):
    cx = sum(x for x, _ in cells) / len(cells); cy = sum(y for _, y in cells) / len(cells)
    if cx < 8: return HOT                       # the sunlit side
    if cx > 14: return COOL                     # the lee side, by the radiator
    return WARM if cy < 6 else MILD
colour = [room_colour(cells) for cells in rooms]

# Air mixing: near an open door each room takes on some of its neighbour's temperature.
def side_rooms(c, r):
    a = room_of.get((c - 1, r)); b = room_of.get((c + 1, r))
    return a, b
for r in range(rows):
    for c in range(cols):
        ch = cell(c, r)
        x0, y0 = ox + c * T, oy + r * T
        if ch == ".":
            me = room_of[(c, r)]
            col = colour[me]
            for dc, dr in DOORS:
                a, b = side_rooms(dc, dr)
                if me not in (a, b) or a is None or b is None: continue
                other = b if me == a else a
                dist = math.hypot(c - dc, (r - dr) * 1.25)
                col = mix(col, colour[other], 0.7 * math.exp(-dist / 2.3))
            shade = 0.94 + 0.06 * ((c * 7 + r * 13) % 5) / 4.0          # a little texture
            col = tuple(int(v * shade) for v in col)
            d.rectangle([x0, y0, x0 + T, y0 + T], fill=col + (255,))
            d.rectangle([x0, y0, x0 + T, y0 + T], outline=(10, 12, 18, 80), width=S)
        elif ch == "#":
            d.rectangle([x0, y0, x0 + T, y0 + T], fill=(58, 64, 76, 255))
            d.rectangle([x0, y0, x0 + T, y0 + T], outline=(22, 25, 32, 255), width=S)

# Doors: an open gap in the bulkhead, with warm air going one way and cool air coming back.
def arrow(x, y, direction, colour_rgba):
    length, head = T * 0.95, T * 0.2
    x1 = x + direction * length
    d.line([x, y, x1 - direction * head * 0.6, y], fill=colour_rgba, width=3 * S)
    d.polygon([(x1, y), (x1 - direction * head, y - head * 0.75), (x1 - direction * head, y + head * 0.75)], fill=colour_rgba)
for dc, dr in DOORS:
    x0, y0 = ox + dc * T, oy + dr * T
    a, b = side_rooms(dc, dr)
    d.rectangle([x0, y0, x0 + T, y0 + T], fill=mix(colour[a], colour[b], 0.5) + (255,))
    d.rectangle([x0 + T * 0.38, y0, x0 + T * 0.62, y0 + T * 0.08], fill=(58, 64, 76, 255))
    d.rectangle([x0 + T * 0.38, y0 + T * 0.92, x0 + T * 0.62, y0 + T], fill=(58, 64, 76, 255))
    warm_from_left = sum(colour[a]) - colour[a][2] * 2 > sum(colour[b]) - colour[b][2] * 2
    warm_dir = 1 if warm_from_left else -1
    cx = x0 + T * 0.5
    arrow(cx - warm_dir * T * 0.55, y0 + T * 0.30, warm_dir, (255, 96, 60, 255))
    arrow(cx + warm_dir * T * 0.55, y0 + T * 0.70, -warm_dir, (110, 180, 255, 255))

# Outer faces: bright where the sun lands, dim blue in shadow.
edge = 5 * S
for r in range(rows):
    for c in range(cols):
        if cell(c, r) != "#": continue
        x0, y0 = ox + c * T, oy + r * T
        for nx, ny, box in [(-1, 0, [x0 - 1, y0, x0 + edge, y0 + T]), (1, 0, [x0 + T - edge, y0, x0 + T + 1, y0 + T]),
                            (0, -1, [x0, y0 - 1, x0 + T, y0 + edge]), (0, 1, [x0, y0 + T - edge, x0 + T, y0 + T + 1])]:
            if solid(c + nx, r + ny): continue
            d.rectangle(box, fill=(255, 208, 84, 255) if lit(c, r, nx, ny) else (40, 58, 92, 255))

# A soft bloom on the lit faces.
bloom = Image.new("RGBA", img.size, (0, 0, 0, 0))
bd = ImageDraw.Draw(bloom)
for r in range(rows):
    for c in range(cols):
        if cell(c, r) != "#": continue
        x0, y0 = ox + c * T, oy + r * T
        for nx, ny in [(-1, 0), (0, -1)]:
            if not solid(c + nx, r + ny) and lit(c, r, nx, ny):
                bd.ellipse([x0 + nx * T * 0.6 - T * 0.2, y0 + ny * T * 0.6 - T * 0.2, x0 + T * 1.2 + nx * T * 0.6, y0 + T * 1.2 + ny * T * 0.6], fill=(255, 190, 70, 60))
bloom = bloom.filter(ImageFilter.GaussianBlur(10 * S))
img.paste(bloom, (0, 0), bloom)
d = ImageDraw.Draw(img, "RGBA")

# Cooler radiator: a flat plate mounted on the shaded outer wall, dull red as it sheds heat.
# Deliberately a wall plate, not anything that could be read as an engine.
x0 = ox + cols * T + T * 0.12
ya, yb = oy + 5 * T + T * 0.15, oy + 8 * T - T * 0.15
rad = Image.new("RGBA", img.size, (0, 0, 0, 0))
rd = ImageDraw.Draw(rad)
rd.rectangle([x0 - T * 0.1, ya - T * 0.2, x0 + T * 0.9, yb + T * 0.2], fill=(255, 70, 40, 90))
rad = rad.filter(ImageFilter.GaussianBlur(9 * S))
img.paste(rad, (0, 0), rad)
d = ImageDraw.Draw(img, "RGBA")
d.rectangle([x0, ya, x0 + T * 0.3, yb], fill=(214, 84, 48, 255))
d.rectangle([x0, ya, x0 + T * 0.3, yb], outline=(90, 34, 24, 255), width=S)
n = 6
for i in range(1, n):
    y = ya + (yb - ya) * i / n
    d.line([x0, y, x0 + T * 0.3, y], fill=(90, 34, 24, 255), width=S)

# Cold plate: the cooler's indoor face, on the inside of the same wall, icy blue with a faint chill.
cx1 = ox + (cols - 1) * T - T * 0.06
cx0 = cx1 - T * 0.3
chill = Image.new("RGBA", img.size, (0, 0, 0, 0))
cd = ImageDraw.Draw(chill)
cd.rectangle([cx0 - T * 0.7, ya - T * 0.15, cx1, yb + T * 0.15], fill=(150, 215, 255, 110))
chill = chill.filter(ImageFilter.GaussianBlur(8 * S))
img.paste(chill, (0, 0), chill)
d = ImageDraw.Draw(img, "RGBA")
d.rectangle([cx0, ya, cx1, yb], fill=(176, 226, 255, 255))
d.rectangle([cx0, ya, cx1, yb], outline=(40, 80, 130, 255), width=S)
for i in range(1, n):
    y = ya + (yb - ya) * i / n
    d.line([cx0, y, cx1, y], fill=(40, 80, 130, 255), width=S)
# The link through the wall between plate and radiator.
d.rectangle([cx1, (ya + yb) / 2 - T * 0.09, x0, (ya + yb) / 2 + T * 0.09], fill=(120, 126, 140, 255))

# Title block.
d.text((56 * S, 54 * S), "AD ASPERA", font=font(MONO_B, 86), fill=(240, 240, 234, 255))
d.text((56 * S, 148 * S), "PER OSTRA", font=font(MONO_B, 86), fill=(255, 196, 64, 255))
d.rectangle([58 * S, 258 * S, 560 * S, 263 * S], fill=(255, 196, 64, 255))
d.text((58 * S, 282 * S), "Realistic gas, heat and sunlight", font=font(MONO, 30), fill=(205, 210, 220, 255))

# Footer.
fy = 944 * S
x = 58 * S
f = font(MONO_B, 24)
for word in ["AIR", "HEAT", "SUNLIGHT", "POWER"]:
    d.text((x, fy), word, font=f, fill=(165, 174, 190, 255))
    x += d.textlength(word, font=f) + 44 * S
note = "for Ostranauts · needs BepInEx"
nf = font(MONO, 22)
d.text((W * S - 58 * S - d.textlength(note, font=nf), fy + 2 * S), note, font=nf, fill=(120, 128, 142, 255))

img.resize((W, H), Image.LANCZOS).save(sys.argv[1], optimize=True)
