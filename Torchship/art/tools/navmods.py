#!/usr/bin/env python3
# Makes the Approach View and Approach modules' pictures in Torchship/res. Approach View's are from the two Codex made for it (art/nav-modules, with the brief):
# the plate at the size a console shows it, and the item's four 16-pixel pictures, read off the drawn one cell by cell.
# Usage: python3 Torchship/art/tools/navmods.py       (needs Pillow)
import os
from PIL import Image

here = os.path.dirname(os.path.abspath(__file__))
art, res = os.path.join(here, '..', 'nav-modules'), os.path.join(here, '..', '..', 'res')
Image.open(os.path.join(art, 'approach-view-plate.png')).convert('RGB').resize((512, 768), Image.LANCZOS).save(os.path.join(res, 'NavModApproachView.png'), optimize=True)

drawn = Image.open(os.path.join(art, 'approach-view-item.png')).convert('RGB')
at = lambda x, y: drawn.getpixel((x, y))
casing, corner, red, gold, dark, lime, orange = at(626, 190), at(350, 190), at(420, 274), at(626, 274), at(500, 900), at(626, 400), at(774, 398)
# The drawing is 8 cells wide with its middle on a line between two. Made 9, so that the line of the approach is one pixel wide.
W, H, X, Y = 9, 12, 3, 2
item = {}
for y in range(H):
    for x in range(W):
        glass = 1 <= x <= 7 and 2 <= y <= 9
        item[x, y] = dark if glass else corner if x in (0, 8) and y in (0, H - 1) else (gold if x == 4 else red) if y == 1 else casing
for x, y in ((4, 2), (3, 3), (4, 3), (5, 3), (4, 5), (4, 7), (4, 9)): item[x, y] = lime
item[7, 3] = orange

def save(name, pixels, of='ItmNavModApproachView'):
    im = Image.new('RGBA', (16, 16), (0, 0, 0, 0))
    for (x, y), c in pixels.items(): im.putpixel((x + X, y + Y), tuple(c) + (255,))
    im.save(os.path.join(res, of + name + '.png'))

# Burnt out, as the stock ones are when damaged: the glass dead, the casing scorched unevenly.
def scorch(item, glass):
    burnt = {}
    for (x, y), c in item.items():
        k = 0.16 + 0.42 * ((x * 37 + y * 61 + x * y * 17) % 11) / 10.0
        burnt[x, y] = (10 + (x * 5 + y * 3) % 7,) * 3 if glass(x, y) else tuple(int(v * k) for v in c)
    return burnt
burnt = scorch(item, lambda x, y: 1 <= x <= 7 and 2 <= y <= 9)
# The bevel every stock module has.
flat, top, foot, left, right = (126, 129, 255), (128, 15, 214), (125, 209, 226), (33, 122, 226), (216, 131, 224)
bevel = {}
for y in range(H):
    for x in range(W):
        end, side = y in (0, H - 1), x in (0, W - 1)
        bevel[x, y] = flat if end and side else top if y == 0 or side and y == 1 else foot if y == H - 1 or side and y == H - 2 else left if x == 0 else right if side else flat
save('', item); save('Dmg', burnt); save('n', bevel); save('Dmgn', bevel)

# Approach's own, after its panel (approach-panel.py): a wide display with a row of figures and its four stages, one lit; two keys and ENGAGE.
steel, edge, black, figure, unlit, key, red = (86, 90, 94), (60, 63, 66), (9, 15, 15), (120, 255, 214), (34, 66, 60), (134, 136, 132), (176, 54, 44)
own = {}
for y in range(H):
    for x in range(W): own[x, y] = black if 1 <= x <= 7 and 1 <= y <= 6 else edge if x in (0, 8) and y in (0, H - 1) else steel
for x, y in ((1, 2), (2, 2), (4, 2), (6, 2), (7, 2), (2, 3), (4, 3), (6, 3)): own[x, y] = figure
for x in range(1, 8): own[x, 5] = figure if x in (5, 6) else unlit
for x, y in ((1, 8), (3, 8), (1, 9), (3, 9)): own[x, y] = key
for x in (5, 6, 7):
    for y in (8, 9): own[x, y] = red
own[6, 8] = figure
save('', own, 'ItmNavModApproach'); save('Dmg', scorch(own, lambda x, y: 1 <= x <= 7 and 1 <= y <= 6 or (x, y) == (6, 8)), 'ItmNavModApproach'); save('n', bevel, 'ItmNavModApproach'); save('Dmgn', bevel, 'ItmNavModApproach')
