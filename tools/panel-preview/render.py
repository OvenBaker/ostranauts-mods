# Turns what the panels' drawing code laid down into images at two pixels to a panel unit, the way the game shows it.
# Usage: render.py <dir of .txt> <Torchship/res> [condensed.ttf han.ttf]     The heading is live lettering in the game's own font: it is drawn only with fonts given.
import sys, os, glob
import numpy as np, cv2

S, H = 2.0, 616.0
BOARD = 0.944      # RingBook.Board: the ring's panels are drawn this much smaller than the space the game gives them, at the top of it
where, res = sys.argv[1:3]
fonts = sys.argv[3:5]
sheet = lambda name: cv2.imread(os.path.join(res, name + '.png'), cv2.IMREAD_UNCHANGED).astype(np.float32) / 255.0
sheets = {}

def lay(img, corners, uv, tint, alpha):
    """A piece of the sheet on four corners, sampled between pixels as the graphics card does."""
    c = np.array([[x * S, (H - y) * S] for x, y in corners], np.float32)
    u0, v0, u1, v1 = uv
    t = np.array([[u0, v0], [u1, v0], [u1, v1]], np.float32)
    x0, y0 = np.maximum(np.floor(c.min(0)).astype(int), 0); x1, y1 = np.minimum(np.ceil(c.max(0)).astype(int), [img.shape[1], img.shape[0]])
    if x1 <= x0 or y1 <= y0: return
    m = cv2.getAffineTransform(c[:3], t)
    xs, ys = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
    u = m[0, 0] * xs + m[0, 1] * ys + m[0, 2]; v = m[1, 0] * xs + m[1, 1] * ys + m[1, 2]
    inside = (u >= min(u0, u1)) & (u <= max(u0, u1)) & (v >= min(v0, v1)) & (v <= max(v0, v1))
    got = cv2.remap(parts, (u - 0.5).astype(np.float32), (v - 0.5).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    a = got[..., 3:] * alpha * inside[..., None]
    roi = img[y0:y1, x0:x1]
    roi[:] = roi * (1 - a) + got[..., :3] * tint * a

def glass(img, name):
    """The ring's round glass: the glow, then the trace, each a picture of its own drawn out over it (363, 399, 168 in panel units)."""
    x0, y0, w = int((363 - 168) * S), int((H - 399 - 168) * S), int(336 * S)
    for what in ('glow', 'trace'):
        raw = np.fromfile(os.path.join(where, name + '-' + what + '.raw'), np.uint8); n = int(np.sqrt(raw.size / 4))
        p = raw.reshape(n, n, 4)[::-1, :, [2, 1, 0, 3]].astype(np.float32) / 255.0
        p = cv2.resize(p, (w, w), interpolation=cv2.INTER_LINEAR)
        roi = img[y0:y0 + w, x0:x0 + w]; roi[:] = roi * (1 - p[..., 3:]) + p[..., :3] * p[..., 3:]

def picture(img, name, x, y, w, h, px, py, lean, u0, v0, u1, v1):
    """A whole picture put on the screen by one point of it and turned about that: as the manual at a panel is."""
    p = cv2.imread(os.path.join(res, name + '.png'), cv2.IMREAD_UNCHANGED).astype(np.float32) / 255.0
    if p.shape[2] == 3: p = np.dstack([p, np.ones(p.shape[:2], np.float32)])
    if u1 <= 1: u0, u1, v0, v1 = [round(q) for q in (u0 * p.shape[1], u1 * p.shape[1], v0 * p.shape[0], v1 * p.shape[0])]
    p = p[int(v0):int(v1), int(u0):int(u1)]; p[..., :3] *= p[..., 3:]
    s2 = S * BOARD
    p = cv2.resize(p, (int(round(w * s2)), int(round(h * s2))), interpolation=cv2.INTER_AREA)
    c, s = np.cos(np.radians(lean)), np.sin(np.radians(lean))
    turn = np.array([[c, -s], [s, c]]); at = np.array([1211 * S * (1 - BOARD) / 2 + x * s2, (H - y) * s2])
    m = np.hstack([turn, (at - turn @ np.array([px * w * s2, (1 - py) * h * s2]))[:, None]])
    p = cv2.warpAffine(p, m, (img.shape[1], img.shape[0]), flags=cv2.INTER_LINEAR)
    img[:] = img * (1 - p[..., 3:]) + p[..., :3]

def fill(img, pts, color, alpha):
    lo = np.floor(pts.min(0)).astype(int) - 2; hi = np.ceil(pts.max(0)).astype(int) + 3
    x0, y0 = max(lo[0], 0), max(lo[1], 0); x1, y1 = min(hi[0], img.shape[1]), min(hi[1], img.shape[0])
    if x1 <= x0 or y1 <= y0: return
    m = np.zeros((y1 - y0, x1 - x0), np.uint8)
    cv2.fillConvexPoly(m, np.round((pts - [x0, y0] - 0.5) * 16).astype(np.int32), 255, cv2.LINE_AA, 4)
    a = (m.astype(np.float32) / 255.0 * alpha)[..., None]
    roi = img[y0:y1, x0:x1]; roi[:] = roi * (1 - a) + color * a

def stroke(img, a, b, w, color, alpha):
    """As TubeGraphic lays one: its width solid, then faded to nothing over 0.45 of a unit each side; the ends cut square."""
    d = b - a; n = np.hypot(*d)
    if n < 1e-3: return
    d /= n; soft = 0.45 * S; pad = w / 2 + soft + 1
    x0, y0 = np.maximum(np.floor(np.minimum(a, b) - pad).astype(int), 0); x1, y1 = np.minimum(np.ceil(np.maximum(a, b) + pad).astype(int), [img.shape[1], img.shape[0]])
    xs, ys = np.meshgrid(np.arange(x0, x1) + 0.5 - a[0], np.arange(y0, y1) + 0.5 - a[1])
    along = xs * d[0] + ys * d[1]; off = np.abs(ys * d[0] - xs * d[1])
    k = (np.clip((w / 2 + soft - off) / soft, 0, 1) * ((along >= 0) & (along < n)) * alpha)[..., None]
    roi = img[y0:y1, x0:x1]; roi[:] = roi * (1 - k) + color * k

def at(x, y): return np.array([x * S, (H - y) * S])

def heading(img):
    if len(fonts) < 2: return img
    from PIL import Image, ImageDraw, ImageFont
    im = Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)[..., ::-1]); d = ImageDraw.Draw(im)
    x, y = 54 * S, (H - 587) * S
    for text, font in (('大锣', fonts[1]), (' / GREAT GONG', fonts[0])):
        f = ImageFont.truetype(font, int(14 * S)); d.text((x, y), text, font=f, fill=(23, 25, 27), anchor='ls'); x += d.textlength(text, font=f)
    return np.asarray(im)[..., ::-1].astype(np.float32) / 255.0

for path in sorted(glob.glob(os.path.join(where, '*.txt'))):
    lines = open(path).read().split('\n')
    img = cv2.imread(os.path.join(res, lines[0] + '.png')).astype(np.float32) / 255.0
    ring = lines[0].startswith('Ring'); which = 'RingParts' if ring else 'BnwParts'
    parts = sheets[which] if which in sheets else sheets.setdefault(which, sheet(which))
    for ln in lines[1:]:
        f = ln.split()
        if not f: continue
        if f[0] == 'G': glass(img, f[1]); continue
        if f[0] == 'SCREEN':
            # the space the game gives a panel, and nothing outside it
            whole = np.empty_like(img); whole[:] = np.array([28, 24, 21], np.float32) / 255.0
            small = cv2.resize(img, None, fx=BOARD, fy=BOARD, interpolation=cv2.INTER_AREA); x = (img.shape[1] - small.shape[1]) // 2
            whole[:small.shape[0], x:x + small.shape[1]] = small; img = whole; continue
        if f[0] == 'B': picture(img, f[1], *map(float, f[2:])); continue
        v = [float(q) for q in f[1:]]
        if f[0] == 'Q': lay(img, [(v[0], v[1]), (v[2], v[3]), (v[4], v[5]), (v[6], v[7])], v[8:12], np.array([v[14], v[13], v[12]], np.float32) / 255.0, v[15])
        elif f[0] == 'S':
            stroke(img, at(v[0], v[1]), at(v[2], v[3]), v[4] * S, np.array([v[7], v[6], v[5]], np.float32) / 255.0, v[8] / 255.0)
        else:
            t = np.linspace(0, 2 * np.pi, 20, endpoint=False); c, r = at(v[0], v[1]), v[2] * S
            fill(img, np.stack([c[0] + np.cos(t) * r, c[1] + np.sin(t) * r], 1), np.array([v[5], v[4], v[3]], np.float32) / 255.0, v[6] / 255.0)
    cv2.imwrite(path[:-4] + '.png', (np.clip(img if ring else heading(img), 0, 1) * 255 + 0.5).astype(np.uint8))
