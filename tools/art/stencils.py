"""Draws the built-in stencil symbols for Wheeler & Wilson: 16x16 white-on-clear pixel art,
one tile each at the game's 16 pixels per tile. Original art, no game assets.
Usage: python3 stencils.py outdir"""
import sys, os, math
from PIL import Image, ImageDraw

OUT = sys.argv[1]
W = (255, 255, 255, 255)
FONT = {  # 3x5, rows top to bottom, bits left to right
 'A':"010101111101101",'B':"110101110101110",'C':"011100100100011",'D':"110101101101110",'E':"111100110100111",
 'F':"111100110100100",'G':"011100101101011",'H':"101101111101101",'I':"111010010010111",'J':"001001001101010",
 'K':"101101110101101",'L':"100100100100111",'M':"101111111101101",'N':"110101101101101",'O':"010101101101010",
 'P':"110101110100100",'Q':"010101101110011",'R':"110101110101101",'S':"011100010001110",'T':"111010010010010",
 'U':"101101101101111",'V':"101101101101010",'W':"101101111111101",'X':"101101010101101",'Y':"101101010010010",
 'Z':"111001010100111",'0':"111101101101111",'1':"010110010010111",'2':"110001010100111",'3':"110001010001110",
 '4':"101101111001001",'5':"111100110001110",'6':"011100110101010",'7':"111001010010010",'8':"010101010101010",
 '9':"010101011001110",
}
FONT['8'] = "111101111101111"; FONT['9'] = "111101111001110"; FONT['6'] = "011100111101111"

def new(): return Image.new("RGBA", (16, 16), (0, 0, 0, 0))
def save(img, name): img.save(os.path.join(OUT, name + ".png"))

def text(img, s, scale, y=None):
    w = len(s) * 3 * scale + (len(s) - 1) * scale
    x0 = (16 - w) // 2
    y0 = (16 - 5 * scale) // 2 if y is None else y
    px = img.load()
    for i, ch in enumerate(s):
        bits = FONT[ch]
        for r in range(5):
            for c in range(3):
                if bits[r * 3 + c] == '1':
                    for dy in range(scale):
                        for dx in range(scale):
                            X, Y = x0 + i * 4 * scale + c * scale + dx, y0 + r * scale + dy
                            if 0 <= X < 16 and 0 <= Y < 16: px[X, Y] = W

for ch in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789":
    im = new(); text(im, ch, 2); save(im, "char_" + ch)
for word in ("O2", "N2", "CO2", "H2O", "EVA", "MED", "PWR", "FWD", "AFT", "NO"):
    im = new(); text(im, word, 1); save(im, "word_" + word)

def shape(name, fn):
    im = new(); fn(ImageDraw.Draw(im), im); save(im, name)

shape("arrow", lambda d, im: (d.rectangle([7, 5, 8, 13], fill=W), d.polygon([(7, 1), (8, 1), (13, 6), (13, 7), (2, 7), (2, 6)], fill=W)))
shape("chevron", lambda d, im: (d.line([(2, 10), (7, 5), (8, 5), (13, 10)], fill=W, width=1), d.line([(2, 11), (7, 6), (8, 6), (13, 11)], fill=W, width=1),
                               d.line([(2, 6), (7, 1), (8, 1), (13, 6)], fill=W, width=1), d.line([(2, 7), (7, 2), (8, 2), (13, 7)], fill=W, width=1)))
shape("line_edge", lambda d, im: d.rectangle([0, 0, 15, 1], fill=W))
shape("line_mid", lambda d, im: d.rectangle([0, 7, 15, 8], fill=W))
shape("corner", lambda d, im: (d.rectangle([0, 0, 15, 1], fill=W), d.rectangle([0, 0, 1, 15], fill=W)))
shape("box", lambda d, im: d.rectangle([1, 1, 14, 14], outline=W, width=2))
shape("circle", lambda d, im: d.ellipse([1, 1, 14, 14], outline=W, width=2))
shape("dot", lambda d, im: d.ellipse([5, 5, 10, 10], fill=W))
shape("cross", lambda d, im: (d.line([(3, 3), (12, 12)], fill=W, width=2), d.line([(12, 3), (3, 12)], fill=W, width=2)))
shape("plus", lambda d, im: (d.rectangle([6, 2, 9, 13], fill=W), d.rectangle([2, 6, 13, 9], fill=W)))
shape("no_entry", lambda d, im: (d.ellipse([1, 1, 14, 14], fill=W), d.rectangle([4, 7, 11, 8], fill=(0, 0, 0, 0))))
shape("bolt", lambda d, im: d.polygon([(9, 1), (4, 8), (7, 8), (6, 14), (11, 7), (8, 7)], fill=W))
shape("drop", lambda d, im: (d.polygon([(7, 2), (8, 2), (11, 9), (4, 9)], fill=W), d.ellipse([4, 6, 11, 13], fill=W)))
shape("warn", lambda d, im: (d.polygon([(7, 1), (8, 1), (15, 14), (0, 14)], outline=W), d.polygon([(7, 2), (8, 2), (14, 13), (1, 13)], outline=W),
                            d.rectangle([7, 5, 8, 9], fill=W), d.rectangle([7, 11, 8, 12], fill=W)))
shape("star", lambda d, im: d.polygon([(7.5, 1), (9.3, 5.6), (14.2, 5.8), (10.4, 8.9), (11.7, 13.6), (7.5, 11), (3.3, 13.6), (4.6, 8.9), (0.8, 5.8), (5.7, 5.6)], fill=W))
shape("diamond", lambda d, im: d.polygon([(7, 1), (8, 1), (14, 7), (14, 8), (8, 14), (7, 14), (1, 8), (1, 7)], outline=W))
def hazard(d, im):
    px = im.load()
    for y in range(16):
        for x in range(16):
            if ((x + y) // 4) % 2 == 0: px[x, y] = W
shape("hazard", hazard)
def hazard_edge(d, im):
    px = im.load()
    for y in range(4):
        for x in range(16):
            if ((x + y) // 3) % 2 == 0: px[x, y] = W
shape("hazard_edge", hazard_edge)
shape("crate", lambda d, im: (d.rectangle([2, 2, 13, 13], outline=W), d.line([(2, 2), (13, 13)], fill=W), d.line([(13, 2), (2, 13)], fill=W)))
shape("bed", lambda d, im: (d.rectangle([2, 8, 13, 10], fill=W), d.rectangle([2, 5, 3, 12], fill=W), d.rectangle([12, 10, 13, 12], fill=W), d.rectangle([4, 6, 6, 7], fill=W)))
shape("wrench", lambda d, im: (d.line([(4, 12), (10, 6)], fill=W, width=2), d.ellipse([9, 2, 13, 6], outline=W), d.rectangle([11, 2, 13, 3], fill=(0, 0, 0, 0))))
print(len(os.listdir(OUT)), "symbols")
