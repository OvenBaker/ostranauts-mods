# Lays what the panel's drawing code drew over its plate, at two pixels to a panel unit (a 1440-line screen), several side by side.
# Usage: render.py <dir of .txt> <Torchship/res> <out.png> [font.ttf]     The title is live lettering in the game's font: it is near enough here.
import sys, os, glob
import numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont
where, res, out = sys.argv[1:4]
font = sys.argv[4] if len(sys.argv) > 4 else '/usr/share/fonts/truetype/ubuntu/UbuntuSans[wdth,wght].ttf'
S = 2.0; W, H = int(192 * S), int(288 * S)
plate = cv2.resize(cv2.imread(os.path.join(res, 'NavModApproachView.png')), (W, H), interpolation=cv2.INTER_LINEAR).astype(np.float32) / 255.0
gx, gy = 62 / 1024 * W, 250 / 1536 * H

def stroke(img, a, b, w, color, alpha):
    """As TubeGraphic lays one: its width solid, then faded to nothing over 0.45 of a unit each side; the ends cut square."""
    d = b - a; n = np.hypot(*d)
    if n < 1e-3: return
    d /= n; soft = 0.45 * S; pad = w / 2 + soft + 1
    x0, y0 = np.maximum(np.floor(np.minimum(a, b) - pad).astype(int), 0); x1, y1 = np.minimum(np.ceil(np.maximum(a, b) + pad).astype(int), [img.shape[1], img.shape[0]])
    if x1 <= x0 or y1 <= y0: return
    xs, ys = np.meshgrid(np.arange(x0, x1) + 0.5 - a[0], np.arange(y0, y1) + 0.5 - a[1])
    along = xs * d[0] + ys * d[1]; off = np.abs(ys * d[0] - xs * d[1])
    k = (np.clip((w / 2 + soft - off) / soft, 0, 1) * ((along >= 0) & (along < n)) * alpha)[..., None]
    roi = img[y0:y1, x0:x1]; roi[:] = roi * (1 - k) + color * k

files = sorted(glob.glob(os.path.join(where, '*.txt')))
gap, top = 28, 44
sheet = Image.new('RGB', (len(files) * (W + gap) + gap, H + top + gap), (30, 32, 36)); ink = ImageDraw.Draw(sheet)
for i, f in enumerate(files):
    lines = open(f).read().split('\n'); size, what = lines[0].split('|'); w, h = [float(v) for v in size.split()]
    img = plate.copy()
    for l in lines[1:]:
        p = l.split()
        if not p: continue
        ax, ay, bx, by, wide = [float(v) for v in p[1:6]]; r, g, b, a = [int(v) for v in p[6:10]]
        at = lambda x, y: np.array([gx + (x + w / 2) * S, gy + (h / 2 - y) * S])
        stroke(img, at(ax, ay), at(bx, by), wide * S, np.array([b, g, r], np.float32) / 255.0, a / 255.0)
    im = Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)[..., ::-1])
    ImageDraw.Draw(im).text((W / 2, 75 / 1536 * H), 'APPROACH VIEW', font=ImageFont.truetype(font, 26), fill=(41, 38, 36), anchor='mm')
    x = gap + i * (W + gap); sheet.paste(im, (x, top)); ink.text((x + W / 2, top / 2 + 2), what, font=ImageFont.truetype(font, 20), fill=(220, 220, 220), anchor='mm')
sheet.save(out); print('wrote', out)
