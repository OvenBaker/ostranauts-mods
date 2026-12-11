#!/usr/bin/env python3
"""Larder's pictures: a 16x16 deck sprite for each new item, drawn here as character grids,
and a portrait made from it at eight times the size. Writes Larder/res/<Item>.png and <Item>Port.png."""
import os, sys
from PIL import Image

OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Larder', 'res')

PAL = {
    '.': None,
    'k': (38, 30, 28), 'K': (70, 60, 58),            # outline, soft outline
    'w': (238, 236, 230), 'W': (205, 203, 198), 'g': (150, 150, 152), 'G': (104, 106, 110),
    's': (196, 204, 210), 'S': (150, 160, 170), 'h': (236, 242, 246),      # foil
    't': (226, 196, 140), 'T': (196, 160, 104), 'u': (160, 122, 74),       # tortilla, bread
    'c': (232, 178, 84), 'C': (200, 138, 52), 'd': (150, 96, 36),          # crust
    'r': (196, 52, 40), 'R': (140, 34, 30),                                # tomato
    'o': (226, 120, 44), 'O': (186, 86, 30),                               # jollof, spice
    'y': (240, 210, 110), 'Y': (214, 176, 70),                             # noodle
    'n': (126, 72, 44), 'N': (86, 48, 32),                                 # meat
    'e': (96, 150, 70), 'E': (62, 110, 52),                                # green
    'b': (60, 110, 190), 'B': (36, 70, 140), 'l': (150, 196, 240),         # blue
    'p': (206, 170, 120), 'P': (170, 132, 88), 'q': (132, 100, 66),        # carton
    'x': (250, 250, 250),
}

ART = {
'ItmLdMealBurrito': """
................
..........kkk...
........kkttTk..
.......kttnetTk.
......kttreyttk.
.....kttttttTk..
....khsttttTk...
...khssshtTk....
..khsssSshk.....
.khsssSssSk.....
.kssshsSsk......
.ksSsssSk.......
..ksSsSk........
...kkSk.........
....kk..........
................
""",
'ItmLdMealNoodleBox': """
................
...kkkkkkkkkk...
..kwwwwwwwwwwk..
.kwWkkkkkkkkWwk.
.kwkyYyyYyyYkwk.
.kwkYyyeyYyykwk.
.kwkyyYyyyrYkwk.
.kwkYyyYyYyykwk.
.kwkyeyyYyyYkwk.
.kwkyYyyyYyykwk.
.kwkYyyrYyyYkwk.
.kwkyyYyyyYykwk.
.kwWkkkkkkkkWwk.
..kwwwwrrwwwwk..
...kkkkkkkkkk...
................
""",
'ItmLdMealPizzaFold': """
................
................
.....kkkkkk.....
...kkcccccckk...
..kccCccrccCck..
.kcCcccccccccCk.
.kccrccCcccrcck.
kdcccccccCccccdk
kdcCccrccccCccdk
kddcccccccccccdk
.kddCdcdCdcdCdk.
..kdddddddddkk..
...kkkkkkkkk....
................
................
................
""",
'ItmLdMealBao': """
................
..kkkkkkkkkkkk..
.kgGGGGGGGGGGgk.
.kGWWkkkWWkkkGk.
.kGWkwwwkkwwwkk.
.kGWkwWwkkwWwkk.
.kGWkwwwkkwwwkk.
.kGWWkkkWWkkkGk.
.kGWWWWkkkWWWGk.
.kGWWWkwwwkWWGk.
.kGWWWkwWwkWWGk.
.kGWWWkwwwkWWGk.
.kGWWWWkkkWWWGk.
.kgGGGGGGGGGGgk.
..kkkkkkkkkkkk..
................
""",
'ItmLdMealSuyaWrap': """
................
...kkk..........
..kTttkk........
.kTonettk.......
.kttoNottk......
..kTttttttk.....
...kTtttttwk....
....kTtttwWwk...
.....kTtwWwwwk..
......kwWwwwWwk.
.......kwwwWwwk.
........kwwWwwk.
.........kwwwk..
..........kkk...
................
................
""",
'ItmLdMealJollofBox': """
................
................
.kkkkkkkkkkkkkk.
.kpppppppppppPk.
.kpkkkkkkkkkkPk.
.kpkoOooOoooqPk.
.kpkOoeoooOoqPk.
.kpkooOoroooqPk.
.kpkoOooOoeoqPk.
.kpkOooeoOooqPk.
.kpkooOooooOqPk.
.kpkqqqqqqqqqPk.
.kPPPPPPPPPPPPk.
.kkkkkkkkkkkkkk.
................
................
""",
'ItmLdMealMeatPie': """
................
................
....kkkkkkkk....
...kcccccccck...
..kcCccccccCck..
.kdcccdccdccCdk.
.kdccdccdcccCdk.
.kdcccccccccCdk.
.kdccdccdcccCdk.
.kdcccdccdccCdk.
..kdCccccccCdk..
...kddddddddk...
....kkkkkkkk....
................
................
................
""",
'ItmLdSnackBar': """
................
................
................
................
.kkkkkkkkkkkkkk.
.kSbbbbbbbbbbSk.
.kSblbbbxxxbbSk.
.kSbbbbbbbbbbSk.
.kSBBBBBBBBBBSk.
.kSbbbbbbbbbbSk.
.kkkkkkkkkkkkkk.
................
................
................
................
................
""",
'ItmLdSnackJerky': """
................
..kkkkkkkkkkkk..
..kRRRRRRRRRRk..
..krrrxxxxrrrk..
..kRRRRRRRRRRk..
..khhhhhhhhhhk..
..khnNhnnhNnhk..
..khnNhnNhnnhk..
..khNnhnNhnNhk..
..khnNhNnhnNhk..
..khnnhnNhNnhk..
..khNnhnnhnNhk..
..khhhhhhhhhhk..
..kkkkkkkkkkkk..
................
................
""",
'ItmLdBox01': """
................
.kkkkkkkkkkkkkk.
.kppppptTpppppk.
.kpPPPPtTPPPPpk.
.kpPppptTpppPpk.
.kpPppptTpppPpk.
.kpPpbbtTpppPpk.
.kttttttTtttttk.
.kTTTTTTTTTTTTk.
.kpPpbbtTpppPpk.
.kpPppptTpppPpk.
.kpPppptTpppPpk.
.kpPPPPtTPPPPpk.
.kqqqqqtTqqqqqk.
.kkkkkkkkkkkkkk.
................
""",
}

def draw(grid):
    rows = [r for r in grid.strip('\n').split('\n')]
    assert len(rows) == 16 and all(len(r) == 16 for r in rows), [len(r) for r in rows]
    im = Image.new('RGBA', (16, 16), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            c = PAL[ch]
            if c: im.putpixel((x, y), c + (255,))
    return im

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    sheet = Image.new('RGBA', (16 * 8 * 5 + 60, 16 * 8 * 2 + 30), (58, 60, 70, 255))
    for i, (name, grid) in enumerate(ART.items()):
        im = draw(grid)
        im.save(os.path.join(OUT, name + '.png'))
        big = im.resize((128, 128), Image.NEAREST)
        big.save(os.path.join(OUT, name + 'Port.png'))
        sheet.alpha_composite(big, (10 + (i % 5) * 138, 10 + (i // 5) * 138))
    if len(sys.argv) > 1: sheet.save(sys.argv[1])
