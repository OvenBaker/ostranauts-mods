#!/usr/bin/env python3
# Makes the Approach View module's pictures in Torchship/res from the two Codex made for it (art/nav-modules, with the brief):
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

def save(name, pixels):
    im = Image.new('RGBA', (16, 16), (0, 0, 0, 0))
    for (x, y), c in pixels.items(): im.putpixel((x + X, y + Y), tuple(c) + (255,))
    im.save(os.path.join(res, 'ItmNavModApproachView' + name + '.png'))

# Burnt out, as the stock ones are when damaged: the glass dead, the casing scorched unevenly.
burnt = {}
for (x, y), c in item.items():
    glass = 1 <= x <= 7 and 2 <= y <= 9
    k = 0.16 + 0.42 * ((x * 37 + y * 61 + x * y * 17) % 11) / 10.0
    burnt[x, y] = (10 + (x * 5 + y * 3) % 7,) * 3 if glass else tuple(int(v * k) for v in c)
# The bevel every stock module has.
flat, top, foot, left, right = (126, 129, 255), (128, 15, 214), (125, 209, 226), (33, 122, 226), (216, 131, 224)
bevel = {}
for y in range(H):
    for x in range(W):
        end, side = y in (0, H - 1), x in (0, W - 1)
        bevel[x, y] = flat if end and side else top if y == 0 or side and y == 1 else foot if y == H - 1 or side and y == H - 2 else left if x == 0 else right if side else flat
save('', item); save('Dmg', burnt); save('n', bevel); save('Dmgn', bevel)
