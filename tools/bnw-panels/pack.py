# Lays the pictures export.mjs made out on one sheet, with a list of where each is, for Torchship/res.
# Usage: python3 pack.py <folder export.mjs wrote> <Torchship/res>       (needs opencv)
import json, os, sys
import cv2, numpy as np

src, dst = sys.argv[1:3]
PAD, WIDE = 2, 2048
pics = json.load(open(os.path.join(src, 'list.json')))

def ink(img):
    """Gives clear pixels their neighbours' colour, so a picture drawn a little smaller or larger does not pick up dark edges."""
    a = img[..., 3]
    known = (a > 0).astype(np.uint8)
    rgb = img[..., :3].copy()
    for _ in range(6):
        grown = cv2.dilate(known, np.ones((3, 3), np.uint8))
        spread = cv2.dilate(rgb * known[..., None], np.ones((3, 3), np.uint8))
        edge = (grown > 0) & (known == 0)
        rgb[edge] = spread[edge]
        known = grown
    return np.dstack([rgb, a])

parts = []
for p in pics:
    img = cv2.imread(os.path.join(src, p['name'] + '.png'), cv2.IMREAD_UNCHANGED)
    if p.get('back'):
        cv2.imwrite(os.path.join(dst, p['name'] + '.png'), img[..., :3], [cv2.IMWRITE_PNG_COMPRESSION, 9])
        continue
    parts.append((p, cv2.copyMakeBorder(ink(img), PAD, PAD, PAD, PAD, cv2.BORDER_REPLICATE)))
parts.sort(key=lambda q: (-q[1].shape[0], q[0]['name']))

x = y = row = 0
at = {}
for p, img in parts:
    h, w = img.shape[:2]
    if x + w > WIDE: x, y, row = 0, y + row, 0
    at[p['name']] = (x, y); x += w; row = max(row, h)
high = -(-(y + row) // 4) * 4
sheet = np.zeros((high, WIDE, 4), np.uint8)
lines = [f'{WIDE} {high}']
for p, img in parts:
    (x, y), (h, w) = at[p['name']], img.shape[:2]
    sheet[y:y + h, x:x + w] = img
    lines.append(' '.join([p['name']] + [str(v) for v in (x + PAD, y + PAD, w - 2 * PAD, h - 2 * PAD)] + ['%g' % round(p[k], 3) for k in 'xywh']))
cv2.imwrite(os.path.join(dst, 'BnwParts.png'), sheet, [cv2.IMWRITE_PNG_COMPRESSION, 9])
with open(os.path.join(dst, 'BnwParts.txt'), 'w') as f: f.write('\n'.join([lines[0]] + sorted(lines[1:])) + '\n')
print(len(parts), 'pictures on a sheet', WIDE, 'by', high)
