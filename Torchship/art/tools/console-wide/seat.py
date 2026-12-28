"""The ribbed seat, drawn over the console's own."""
from math import sqrt
from console import base, normal as relief

seat = base.copy()
normal = relief.copy()
colors = dict(zip('.Xabcdefghijkr', '''
000000 080b0f 101114 171719 1d1d20 242426 2b2b2e 313133
3b3b3c 22282c 343b40 4b5154 626769 762529'''.split()))
height = {}

def put(x, y, shade, z):
    assert 19 <= y < 48 and (12 <= x <= 35 or y >= 35)
    rgba = tuple(bytes.fromhex(colors[shade])) + (255,) if shade != '.' else (0,)*4
    seat.putpixel((x, y), rgba)
    height[x, y] = z

def pair(x, y, left, right, z):
    put(x, y, left, z)
    put(47-x, y, right, z)

for y in range(19, 48):
    edge = 12 if y < 35 else 4
    for x in range(edge, 48-edge):
        put(x, y, '.', 0)
    if y >= 35:
        side = 6 + max(0, y-42) + (y==47)
        for x in range(side, 24):
            pair(x, y, 'X','X', 3)
        if y <= 45:
            pair(side+1, y, 'h','a', 6)
        if y <= 39:
            pair(9,y,'a','a',7)
            pair(10,y,'c','b',8)
            pair(11,y,'b','b',8)
    for x in range(12,36):
        put(x,y,'a' if y < 47 else 'X',5)

# Six rolls with an inset between the seat and the standing back.
for x in range(12,36,4):
    for y in range(20,47):
        if y == 38:
            continue
        shades = ('bcca' if y == 20 else 'ddca' if y == 21 else
                  'dcba' if y < 36 else 'ccbb' if y == 36 else 'bbba' if y == 37 else
                  'deeb' if y == 39 else 'fggc' if y == 40 else
                  'feec' if y < 45 else 'eddc' if y == 45 else 'bccb')
        z = (8 if y < 38 else 12) - (y in (20,36,39,45)) - 2*(y in (37,46))
        for i,c in enumerate(shades):
            put(x+i,y,c,z-(1,0,0,2)[i])
for y in range(38,47):
    side = 7 + max(0,y-42)
    for x in range(side,12):
        pair(x,y,'a','a',7)
    if y < 46:
        pair(side,y,'i','h',8)
        pair(side+1,y,'j' if y<44 else 'i','i',9)
    if y == 38:
        pair(8,y,'j','i',9)
        pair(9,y,'j','i',9)
    if 39 <= y <= 45:
        pair(11,y,'b','b',10)
        if y < 44:
            pair(10,y,'d','c',10)
            pair(9,y,'c','b',9)
    if 43 <= y <= 45:
        pair(side+1,y,'j','i',9)
        pair(side+2,y,'i','h',9)
    if y==46:
        pair(12,y,'h','h',8)
        pair(13,y,'h','h',8)
for x,y in [(13,24),(13,25),(21,32),(22,32),(29,25),(17,41),(32,42)]:
    put(x,y,'d' if y<38 else 'g',height[x,y])
for y in (44,45):
    for x in (29,30):
        put(x,y,'r',12)

for (x,y),z in height.items():
    if not z:
        normal.putpixel((x,y),(0,)*4)
        continue
    def sample(u,v):
        h = height.get((u,v), 8 if v==18 else 9 if v<=34 else 0)
        return max(z-3,min(z+3,h))
    dx = sample(x-1,y)-sample(x+1,y)
    dy = sample(x,y-1)-sample(x,y+1)
    k = 128/sqrt(100+dx*dx+dy*dy)
    normal.putpixel((x,y),(127+round(k*dx),127+round(k*dy),127+round(k*10),255))

assert seat.getchannel('A').tobytes() == normal.getchannel('A').tobytes()
