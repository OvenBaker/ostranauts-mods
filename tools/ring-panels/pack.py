# Lays the pictures export.mjs made out for Torchship/res: the parts on one sheet, with a list of where each is and where it
# stands on the panel, the manual's sixteen leaves as its pages, and the bar above them, one strip to each pair of pages.
# Usage: python3 pack.py <folder export.mjs wrote> <Torchship/res>       (needs opencv)
import json, os, sys
import cv2, numpy as np

src, dst = sys.argv[1:3]
PAD, WIDE = 2, 2048
made = json.load(open(os.path.join(src, 'list.json')))
png = lambda name: cv2.imread(os.path.join(src, name + '.png'), cv2.IMREAD_UNCHANGED)
save = lambda name, img: cv2.imwrite(os.path.join(dst, name + '.png'), img, [cv2.IMWRITE_PNG_COMPRESSION, 9])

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
for p in made['pics']:
    img = png(p['name'])
    if p.get('back'): save(p['name'], img[..., :3]); continue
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
lines = []
for p, img in parts:
    (x, y), (h, w) = at[p['name']], img.shape[:2]
    sheet[y:y + h, x:x + w] = img
    lines.append(' '.join([p['name']] + [str(v) for v in (x + PAD, y + PAD, w - 2 * PAD, h - 2 * PAD)] + ['%g' % round(p[k], 3) for k in 'xywh']))
save('RingParts', sheet)
with open(os.path.join(dst, 'RingParts.txt'), 'w') as f: f.write('\n'.join([f'{WIDE} {high}'] + sorted(lines)) + '\n')
print(len(parts), 'pictures on a sheet', WIDE, 'by', high)

for i in range(1, 17): save('ItmTsRingManual%02d' % i, png('manual%02d' % i)[..., :3])
save('RingManualBar', np.vstack([png('bar%d' % i)[..., :3] for i in range(8)]))
b = made['bars'][0]
print('bar', b['bar'], 'buttons', b['buttons'], 'leaf', b['leaves'][0]['box'])
