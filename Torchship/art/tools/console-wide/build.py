"""Paint the wide console's nine pictures into art/out/console-wide. Coordinates are native 48-pixel sprite coordinates."""
from pathlib import Path
from math import sqrt

from PIL import Image

from console import glow
from seat import seat as base, normal as relief

out = Path(__file__).resolve().parents[2]/'out'/'console-wide'
out.mkdir(parents=True, exist_ok=True)
name = 'ItmTsStationNavWide'
flat = (127,127,255)
normal = relief.convert('RGB')
for y in range(48):
    for x in range(48):
        if not base.getpixel((x,y))[3]:
            normal.putpixel((x,y), flat)
base.save(out/(name+'.png'))
glow.save(out/'ItmLitTsStationNavWide.png')
normal.save(out/(name+'n.png'))

# Lower-case letters are mostly shadow, capitals mostly highlights.
palette = dict(zip('abcdefghijklmnopqrstuvwxyzABCDEFG', (
    '080b0f 121112 101114 0e141a 171719 191819 131e26 1d1d20 '
    '242426 192830 22282c 2b2b2e 203c32 22333c 313133 343132 '
    '4c292c 493c24 343b40 3b3b3c 304149 403e3d 762529 414447 902328 '
    '4b5154 b52a29 596263 d29b19 868984 aaa99f c9c6bb dedbcf'
).split()))
palette.update(H='cbb88b', J='947745', W='a23d39', Y='b58c36',
               T='bca98c', R='392e25')
ink = {k: tuple(bytes.fromhex(v)) for k,v in palette.items()}

def vector(x,y):
    return 127+x,127+y,round(127+128*sqrt(1-(x*x+y*y)/127**2))

def damage():
    pic, norm = base.copy(), normal.copy()
    depth = {}
    def patch(x,y,*rows):
        for j,row in enumerate(rows):
            for i,k in enumerate(row):
                if k == '.':
                    continue
                pt = x+i,y+j
                assert base.getpixel(pt)[3], pt
                pic.putpixel(pt,ink[k])
                depth[pt] = (-3 if k in 'ab' else -2 if k in 'cdge'
                             else -1 if k in 'hkijnqr' else 1 if k in 'WHYFG' else 0)
    # Crushed hood, sheared band and broken glass
    patch(6,0,
          '...EDzkakBDE....',
          '..wqqbakzaqwy...',
          '.DBskagDEnakBDE.',
          '..gkaDunugakg...',
          '...azaaaggazu...',
          '..ag..zna...ag..')
    # Open port lamp housing, two leads pulled through the lower lip
    patch(2,7,
          '...ugaanu.',
          '..naaaakz.',
          '.gaaaabag.',
          'zdauraaaag',
          'naYgawawaa',
          'gaYaaWaaan',
          'daaraWaaaz',
          'gaaraawaak',
          'naaaaaWaag',
          'BuaaagaWaa',
          '.nzBuaaWay',
          '....n.aawW',
          '.......aaW',
          '........aw',
          '.......aWa',
          '.......Ya.')
    # Lost caps and scuffed desk
    patch(11,6,'...hk...','aabbaaav','..baak..','..aaab..','..sa....')
    patch(22,9,'..aab..','.e.a...','aaabaaa','...k...','..aaa..')
    patch(27,6,'...k..','..aa..','.sa...','aa..v.')
    patch(16,8,'...z','..ka','..a.','aa..')
    patch(13,15,'..s....','nggaazz')
    patch(4,24,'aa...','..z..','...aa')
    patch(40,19,'a..','..u')
    # Torn seat seam and exposed padding
    patch(14,24,
          '...........ah.',
          '.........kaaa.',
          '.......akbJr..',
          '.....aabJHka..',
          '...abJHHJaa...',
          '.aarHra.J.....',
          '.rJrk.........',
          '.a............')
    patch(19,30,'r.a','..k')
    patch(32,33,'..s','h..')
    patch(29,39,'...i..','..k...','.aaal.','ars...','..v...')
    patch(38,28,'.n..','..s.','nug.')
    patch(7,37,'D.','kn','.B')
    for (x,y) in depth:
        dx = depth.get((x-1,y),0)-depth.get((x+1,y),0)
        dy = depth.get((x,y-1),0)-depth.get((x,y+1),0)
        norm.putpixel((x,y),vector(dx*17,dy*17))
    return pic,norm

def pack(pic,norm):
    board = Image.new('RGBA',(48,48))
    relief = Image.new('RGB',(48,48),flat)
    # Lower the header, shorten the long cushion, fold the rear rail under.
    rows = [None]*3 + list(range(23)) + list(range(24,33)) + list(range(37,47)) + [None]*3
    for y,sy in enumerate(rows):
        for x in range(48):
            a,b = min(x,47-x), min(y,47-y)
            if a==b==0:
                continue
            if min(a,b)<3:
                color = 'T'
                nx = (-28 if x==0 else 28 if x==47 else 0)
                ny = (-28 if y==0 else 28 if y==47 else 0)
                if a+b in (2,3):
                    color = 'R' if a+b==2 else 'i'
                    nx = (-1 if x<24 else 1)*(25 if a+b==2 else -25)
                    ny = (-1 if y<24 else 1)*(25 if a+b==2 else -25)
                board.putpixel((x,y),ink[color])
                relief.putpixel((x,y),vector(nx,ny))
            else:
                sx = x
                if 9 <= sy <= 29 and a in (3,4):
                    if x == 3:
                        sx = 2
                    elif x > 24:
                        sx += 2
                board.putpixel((x,y),pic.getpixel((sx,sy)))
                relief.putpixel((x,y),norm.getpixel((sx,sy)))
    return board,relief

broken = damage()
for suffix,(pic,norm) in [('Dmg',broken),('Loose',pack(base,normal)),('DmgLoose',pack(*broken))]:
    pic.save(out/(name+suffix+'.png'))
    norm.save(out/(name+suffix+'n.png'))
