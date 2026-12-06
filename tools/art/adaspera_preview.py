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
PLAN = [
    "      #######       ",
    "    ###.....###     ",
    "  ###.........#     ",
    "  #...........##### ",
    "###.....#.........##",
    "#.......#..........#",
    "#.......D..........#",
    "#.......#..........#",
    "###.....#.........##",
    "  #...........##### ",
    "  ###.........#     ",
    "    ###.....###     ",
    "      #######       ",
]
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

# Floors coloured by temperature: warm towards the sunlit side, cold in the lee.
for r in range(rows):
    for c in range(cols):
        ch = cell(c, r)
        x0, y0 = ox + c * T, oy + r * T
        if ch in ".D":
            along = ((c + 0.5) - cols / 2) * lx + ((r + 0.5) - rows / 2) * ly      # distance down-light
            t = max(0.0, min(1.0, 0.5 + along / 13.0))
            col = mix(WARM, MID, t * 2) if t < 0.5 else mix(MID, COLD, (t - 0.5) * 2)
            if c > 8: col = mix(col, COLD, 0.25)                                    # the far room runs cooler
            d.rectangle([x0, y0, x0 + T, y0 + T], fill=col + (255,))
            d.rectangle([x0, y0, x0 + T, y0 + T], outline=(10, 12, 18, 90), width=S)
        elif ch == "#":
            d.rectangle([x0, y0, x0 + T, y0 + T], fill=(58, 64, 76, 255))
            d.rectangle([x0, y0, x0 + T, y0 + T], outline=(22, 25, 32, 255), width=S)

# Door: a gap in the inner wall with air moving through it.
dc, dr = 8, 6
x0, y0 = ox + dc * T, oy + dr * T
d.rectangle([x0 + T * 0.3, y0, x0 + T * 0.7, y0 + T], fill=(20, 22, 28, 255))
for i, a in enumerate([200, 140, 80]):
    ax = x0 + T * (1.25 + i * 0.75)
    d.line([ax - T * 0.28, y0 + T * 0.5, ax + T * 0.18, y0 + T * 0.5], fill=(235, 240, 250, a), width=3 * S)
    d.polygon([(ax + T * 0.3, y0 + T * 0.5), (ax + T * 0.06, y0 + T * 0.3), (ax + T * 0.06, y0 + T * 0.7)], fill=(235, 240, 250, a))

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

# Radiator on the shaded side: a finned panel glowing as it sheds heat.
rc, rr = 19, 6
x0, y0 = ox + (rc + 1) * T, oy + (rr - 1) * T
rad = Image.new("RGBA", img.size, (0, 0, 0, 0))
rd = ImageDraw.Draw(rad)
rd.ellipse([x0 - T * 0.6, y0 - T * 0.4, x0 + T * 2.6, y0 + T * 3.4], fill=(255, 80, 40, 110))
rad = rad.filter(ImageFilter.GaussianBlur(16 * S))
img.paste(rad, (0, 0), rad)
d = ImageDraw.Draw(img, "RGBA")
d.rectangle([x0, y0 + T * 1.3, x0 + T * 0.35, y0 + T * 1.7], fill=(58, 64, 76, 255))
for i in range(7):
    fy = y0 + T * 0.1 + i * T * 0.42
    d.rectangle([x0 + T * 0.35, fy, x0 + T * 1.5, fy + T * 0.2], fill=(255, 120 + i * 6, 60, 255))
for i, a in enumerate([150, 100, 55]):
    ax = x0 + T * (1.95 + i * 0.5)
    d.arc([ax - T * 0.5, y0 + T * 0.5, ax + T * 0.5, y0 + T * 2.5], -50, 50, fill=(255, 130, 80, a), width=3 * S)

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
