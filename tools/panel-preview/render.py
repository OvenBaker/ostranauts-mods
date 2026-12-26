# Turns what the panels' drawing code laid down into images at two pixels to a panel unit, the way the game shows it.
# Usage: render.py <dir of .txt> <Torchship/res> [condensed.ttf han.ttf]     The heading is live lettering in the game's own font: it is drawn only with fonts given.
import sys, os, glob
import numpy as np, cv2

S, H = 2.0, 616.0
where, res = sys.argv[1:3]
fonts = sys.argv[3:5]
parts = cv2.imread(os.path.join(res, 'BnwParts.png'), cv2.IMREAD_UNCHANGED).astype(np.float32) / 255.0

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
    for ln in lines[1:]:
        f = ln.split()
        if not f: continue
        v = [float(q) for q in f[1:]]
        if f[0] == 'Q': lay(img, [(v[0], v[1]), (v[2], v[3]), (v[4], v[5]), (v[6], v[7])], v[8:12], np.array([v[14], v[13], v[12]], np.float32) / 255.0, v[15])
        elif f[0] == 'S':
            stroke(img, at(v[0], v[1]), at(v[2], v[3]), v[4] * S, np.array([v[7], v[6], v[5]], np.float32) / 255.0, v[8] / 255.0)
        else:
            t = np.linspace(0, 2 * np.pi, 20, endpoint=False); c, r = at(v[0], v[1]), v[2] * S
            fill(img, np.stack([c[0] + np.cos(t) * r, c[1] + np.sin(t) * r], 1), np.array([v[5], v[4], v[3]], np.float32) / 255.0, v[6] / 255.0)
    cv2.imwrite(path[:-4] + '.png', (np.clip(heading(img), 0, 1) * 255 + 0.5).astype(np.uint8))
