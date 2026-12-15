# Turns what the tube's drawing code laid down into images, the way the game shows it:
# sharp strokes over the glass, and under them the same strokes blurred by halving and doubling, as the game's glow is made.
import sys, os, glob, json
import numpy as np, cv2

BG = np.array([0.035, 0.027, 0.018], np.float32)        # the glass, as the panel paints it (r,g,b)
P = {                                                    # the glow's settings: kept in step with TubeGlow in the game
    "amber": [1.0, 0.62, 0.14],
    "src_width": 2.0, "src_extra": 1.0,                  # glow strokes are this much wider than the sharp ones
    "layers": [                                          # start level (1 = half size), levels down, strength, times stacked
        {"start": 1, "down": 2, "tint": 1.0, "stack": 2},
        {"start": 3, "down": 2, "tint": 1.0, "stack": 2},
    ],
}
if os.path.exists(os.path.join(os.path.dirname(__file__), "glow.json")):
    P.update(json.load(open(os.path.join(os.path.dirname(__file__), "glow.json"))))

def poly(a, b, width):
    d = b - a; l = np.hypot(*d)
    if l < 1e-4: return None
    s = np.array([-d[1], d[0]]) * (width * 0.5 / l)
    return np.array([a - s, a + s, b + s, b - s])

def paint(img, pts, color, alpha, square=False):
    """Lays one antialiased shape over img (float, any channel count) with ordinary blending."""
    h, w = img.shape[:2]
    lo = np.floor(pts.min(0)).astype(int) - 2; hi = np.ceil(pts.max(0)).astype(int) + 3
    x0, y0 = max(lo[0], 0), max(lo[1], 0); x1, y1 = min(hi[0], w), min(hi[1], h)
    if x1 <= x0 or y1 <= y0: return
    m = np.zeros((y1 - y0, x1 - x0), np.uint8)
    cv2.fillConvexPoly(m, np.round((pts - [x0, y0]) * 16).astype(np.int32), 255, cv2.LINE_AA, 4)
    cov = (m.astype(np.float32) / 255.0) * alpha
    roi = img[y0:y1, x0:x1]
    if img.ndim == 2:
        roi[:] = (cov * alpha if square else cov) + roi * (1 - cov)      # the game's off-screen pass blends alpha by alpha
    else:
        roi[:] = color * cov[..., None] + roi * (1 - cov[..., None])

def circle(c, r, n=20):
    t = np.linspace(0, 2 * np.pi, n, endpoint=False)
    return np.stack([c[0] + np.cos(t) * r, c[1] + np.sin(t) * r], 1)

def render(path, params=P, scale=1.0):
    lines = open(path).read().split("\n")
    w, h = [float(v) for v in lines[0].split()]
    W, H = int(round(w * scale)), int(round(h * scale))
    sharp = np.zeros((H, W, 3), np.float32); cover = np.zeros((H, W), np.float32)
    src = np.zeros((H, W), np.float32)
    def xy(x, y): return np.array([(x + w / 2) * scale, (h / 2 - y) * scale])
    for ln in lines[1:]:
        f = ln.split()
        if not f: continue
        if f[0] == "S":
            a, b, width = xy(float(f[1]), float(f[2])), xy(float(f[3]), float(f[4])), float(f[5]) * scale
            col = np.array([int(v) for v in f[6:9]], np.float32) / 255.0; al = int(f[9]) / 255.0
            p = poly(a, b, max(width, 1.0)); g = poly(a, b, width * params["src_width"] + params["src_extra"] * scale)
        else:
            c, r = xy(float(f[1]), float(f[2])), float(f[3]) * scale
            col = np.array([int(v) for v in f[4:7]], np.float32) / 255.0; al = int(f[7]) / 255.0
            p = circle(c, r); g = circle(c, r * params["src_width"] + params["src_extra"] * scale * 0.5)
        if p is None: continue
        # sharp layer, kept apart from the glass so the glow can go underneath
        tmp = np.concatenate([sharp, cover[..., None]], 2)
        paint(tmp, p, np.array([col[0], col[1], col[2], 1.0], np.float32), al)
        sharp, cover = tmp[..., :3], tmp[..., 3]
        level = (float(col[0]) * al) ** 2                                # how much a stroke feeds the glow: by its brightness
        if level > 0.004: paint(src, g, None, min(1.0, level), square=False)
    # the glow: halve, halve again, then double back up; each layer is one such chain
    out = np.tile(BG, (H, W, 1)).astype(np.float32)
    amber = np.array(params["amber"], np.float32)
    def down(i): return cv2.resize(i, (max(1, i.shape[1] // 2), max(1, i.shape[0] // 2)), interpolation=cv2.INTER_AREA)
    def up(i, size): return cv2.resize(i, size, interpolation=cv2.INTER_LINEAR)
    for layer in reversed(params["layers"]):                             # widest first, as they are stacked in the panel
        t = src
        for _ in range(layer["start"]): t = down(t)
        sizes = []
        for _ in range(layer["down"]): sizes.append((t.shape[1], t.shape[0])); t = down(t)
        for size in reversed(sizes): t = up(t, size)
        glow = np.clip(up(t, (W, H)) * layer["tint"], 0, 1)
        for _ in range(layer["stack"]): out = amber * glow[..., None] + out * (1 - glow[..., None])
    out = sharp + out * (1 - cover[..., None])                           # sharp already carries its own coverage
    return np.clip(out, 0, 1)

if __name__ == "__main__":
    d = sys.argv[1]
    for path in sorted(glob.glob(os.path.join(d, "*.txt"))):
        img = render(path)
        cv2.imwrite(path[:-4] + ".png", (img[..., ::-1] * 255 + 0.5).astype(np.uint8))
        print("wrote", path[:-4] + ".png")
