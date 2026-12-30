#!/usr/bin/env python3
# Draws the Approach module's face as the panel lays it: its two pictures, by the places the module's own code gives
# (out/arrive-sums.exe, which tools/flightplan-tests.sh builds). With no plate and no title, which are the game's.
# Usage: python3 Torchship/art/tools/approach-panel-preview.py out.png [width] [speed km time delta-v phase on err] ...
#        phase: -1 none, 0 turn, 1 close, 2 brake, 3 stop; on and err: 0 or 1
import os, subprocess, sys
from PIL import Image

here = os.path.dirname(os.path.abspath(__file__))
res, exe = os.path.join(here, '..', '..', 'res'), os.path.join(here, '..', '..', '..', 'out', 'arrive-sums.exe')
base, sheet = (Image.open(os.path.join(res, n)).convert('RGBA') for n in ('NavModApproach.png', 'NavModApproachLit.png'))
K = base.width / 320

def face(state):
    im = base.copy()
    for line in subprocess.check_output(['mono', exe] + state, text=True).splitlines():
        if line.startswith('key'): continue
        x, y, w, h, X, Y, W, H = (float(v) * K for v in line.split())
        im.alpha_composite(sheet.crop((round(x), round(y), round(x + w), round(y + h))).resize((round(W), round(H))), (round(X), round(Y)))
    return im

if __name__ == '__main__':
    wide, rest = int(sys.argv[2]), sys.argv[3:]
    all_ = [face(rest[i:i + 7]).convert('RGBa').resize((wide, round(wide * 0.45)), Image.LANCZOS).convert('RGBA') for i in range(0, len(rest), 7)]
    out = Image.new('RGBA', (wide, all_[0].height * len(all_)), (64, 79, 97, 255))
    for i, f in enumerate(all_): out.alpha_composite(f, (0, i * f.height))
    out.convert('RGB').save(sys.argv[1])
