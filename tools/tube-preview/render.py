# Turns what the tube's drawing code laid down into images, the way the game shows it:
# the glow maps the game's own code worked out, stretched smoothly under the sharp strokes.
import sys, os, glob
import numpy as np, cv2

BG = np.array([0.035, 0.027, 0.018], np.float32)        # the glass, as the panel paints it (r,g,b)
AMBER = np.array([1.0, 0.62, 0.14], np.float32)         # the glow's colour: keep in step with TubeGraphic
SCALE = 2.0                                             # screen pixels to a panel unit at 1440p

def poly(a, b, width):
    d = b - a; l = np.hypot(*d)
    if l < 1e-4: return None
    s = np.array([-d[1], d[0]]) * (width * 0.5 / l)
    return np.array([a - s, a + s, b + s, b - s])

def paint(img, pts, color, alpha):
    h, w = img.shape[:2]
    lo = np.floor(pts.min(0)).astype(int) - 2; hi = np.ceil(pts.max(0)).astype(int) + 3
    x0, y0 = max(lo[0], 0), max(lo[1], 0); x1, y1 = min(hi[0], w), min(hi[1], h)
    if x1 <= x0 or y1 <= y0: return
    m = np.zeros((y1 - y0, x1 - x0), np.uint8)
    cv2.fillConvexPoly(m, np.round((pts - [x0, y0]) * 16).astype(np.int32), 255, cv2.LINE_AA, 4)
    cov = (m.astype(np.float32) / 255.0) * alpha
    roi = img[y0:y1, x0:x1]
    roi[:] = color * cov[..., None] + roi * (1 - cov[..., None])

def circle(c, r, n=20):
    t = np.linspace(0, 2 * np.pi, n, endpoint=False)
    return np.stack([c[0] + np.cos(t) * r, c[1] + np.sin(t) * r], 1)

def render(path, glow=True):
    lines = open(path).read().split("\n")
    w, h = [float(v) for v in lines[0].split()]
    W, H = int(round(w * SCALE)), int(round(h * SCALE))
    sharp = np.zeros((H, W, 4), np.float32)
    def xy(x, y): return np.array([(x + w / 2) * SCALE, (h / 2 - y) * SCALE])
    for ln in lines[1:]:
        f = ln.split()
        if not f: continue
        if f[0] == "S":
            a, b, width = xy(float(f[1]), float(f[2])), xy(float(f[3]), float(f[4])), float(f[5]) * SCALE
            col = [int(v) / 255.0 for v in f[6:9]]; al = int(f[9]) / 255.0
            p = poly(a, b, max(width, 1.0))
        else:
            c, r = xy(float(f[1]), float(f[2])), float(f[3]) * SCALE
            col = [int(v) / 255.0 for v in f[4:7]]; al = int(f[7]) / 255.0
            p = circle(c, r)
        if p is not None: paint(sharp, p, np.array(col + [1.0], np.float32), al)
    out = np.tile(BG, (H, W, 1)).astype(np.float32)
    if glow:
        for layer in ("wide", "tight"):                                  # widest underneath, as they are stacked in the panel
            m = cv2.imread(path[:-4] + "." + layer + ".pgm", cv2.IMREAD_GRAYSCALE).astype(np.float32) / 255.0
            m = cv2.resize(m, (W, H), interpolation=cv2.INTER_LINEAR)    # the panel stretches the map smoothly
            out = AMBER * m[..., None] + out * (1 - m[..., None])
    out = sharp[..., :3] + out * (1 - sharp[..., 3:])
    return np.clip(out, 0, 1)

if __name__ == "__main__":
    d = sys.argv[1]
    for path in sorted(glob.glob(os.path.join(d, "*.txt"))):
        img = render(path)
        cv2.imwrite(path[:-4] + ".png", (img[..., ::-1] * 255 + 0.5).astype(np.uint8))
        print("wrote", path[:-4] + ".png")
