"""The three pictures of the console's wear, drawn over what build.py has put in art/out/console-wide: run that first."""
from pathlib import Path
from math import sqrt
from PIL import Image

out = Path(__file__).resolve().parents[2]/'out'/'console-wide'
name = 'ItmTsStationNavWide'
def read(suffix):
    return Image.open(out/(name+suffix+'.png')).convert('RGBA')

new, packed, normal = map(read, ('', 'Loose', 'n'))
worn = new.copy()
relief = {}
def put(x,y,c,scale=1,dx=0,dy=0):
    assert new.getpixel((x,y))[3]==255
    worn.putpixel((x,y), (*bytes.fromhex(c),255))
    if (scale,dx,dy)!=(1,0,0):
        relief[x,y] = scale,dx,dy

def mix(x,y,c,a,scale=1):
    old = new.getpixel((x,y))
    rgb = bytes(round(u+(v-u)*a) for u,v in zip(old,bytes.fromhex(c)))
    put(x,y,rgb.hex(),scale)

def run(x,y,pattern,palette,vertical=False,scale=1,dx=0,dy=0):
    for i,k in enumerate(pattern):
        if k!='.':
            put(x+(0 if vertical else i),y+(i if vertical else 0),palette[int(k)],scale,dx,dy)

# Bone enamel, with grime caught beneath the hood and at its ends.
for x in range(3,45):
    edge = max(0,1-min(x-3,44-x)/9)
    if 4<=x<=43:
        if x in (23,24):
            put(x,0,'b08832')
        else:
            mix(x,0,'777c7a',.38+.44*edge)
    mix(x,1,'50262e',.47+.38*edge)
    mix(x,2,'515655',.44+.40*edge)
    mix(x,3,'292824',.36+.35*edge)

# Thin red paint and the shallow metal scrape just right of the amber mark.
hood = '788083 979c9b bbbcb5 c9c8be 893238 96393e a65051'.split()
run(9,1,'45233254',hood,scale=.8,dy=6)
run(25,0,'332211123',hood,dy=9)
run(27,1,'4510012654',hood,dy=-8)
run(31,2,'11001',hood,dy=-6)
run(37,1,'52234',hood,scale=.8,dy=5)

# Keyboard. Rows of key caps are offset by one pixel.
caps = '252222 4b4841 747067 97958a bbb8a9'.split()
for y,x0,pattern in [(7,12,'0012233221.0'),(9,13,'00134443421'),(11,12,'001344344210')]:
    for i,k in enumerate(pattern):
        x=x0+2*i
        if k!='.':
            put(x,y,caps[int(k)],.55)
        if x<18 or x>29:
            mix(x,y+1,'211b13',.24)
            mix(x+1,y,'211b13',.28)
for x in range(13,35):
    mix(x,14,'332b20',.16 if 18<x<29 else .28)
run(19,13,'1234444321',caps,scale=.45)
run(13,13,'001',caps)
run(32,13,'100',caps)

# Metal exposed along the desk and armrests.
steel = '253238 35474d 495658 717873 959990 aba99e'.split()
run(13,15,'012333321...012332210',steel,dy=7)
run(12,16,'123445554322123455443321',steel,scale=.67,dy=-6)
run(14,17,'12333211.....122321',steel)
run(9,15,'1233444555544321',steel,True,.7,-7)
run(38,17,'0123344554321',steel,True,.7,6)
run(10,16,'1223344433211',steel,True,.72,8)
run(37,19,'123333221',steel,True,.75,-7)
run(3,17,'344432',steel,dy=7)
run(40,17,'1221',steel)
for x,y,c in [(5,13,'663b30'),(7,15,'595240'),(5,19,'44302b'),(40,11,'364737'),
              (42,13,'304036'),(40,15,'55513b'),(42,21,'635c41')]:
    put(x,y,c)
run(4,26,'23.11',steel)
run(4,28,'34.21',steel)
run(39,24,'12.22',steel)

# Left entry rail, with a few softer knocks on the far side.
run(1,13,'22343..2345543454',steel,True,.74,10)
run(2,16,'23.234543324554',steel,True,.76,-11)
run(3,22,'32.....24',steel,True)
run(2,30,'45544332',steel,dy=9)
run(3,31,'554543',steel,dy=-9)
run(3,32,'3321',steel,dy=-6)
run(4,29,'21',steel)
run(2,14,'21',steel,dy=8)
run(3,15,'1',steel,dy=-7)
run(46,22,'123321.2',steel,True)
run(45,26,'2312',steel,True)
run(41,30,'12332',steel)
run(40,31,'3324',steel)

# Six ribs. Separate contact zones for the seat and back bolster.
for i,profile in enumerate(('.....00111110...', '..01223344433210', '0123334555544321',
                             '.012334555544321', '..01123344433210','......011110....')):
    x=12+4*i
    for y,k in enumerate(profile,20):
        if k=='.':
            continue
        a=(int(k)+1)/7.4
        for j,f in enumerate((.92,1,.82,.18)):
            mix(x+j,y,'908f8b',a*f,1-a*(.95 if j<3 else .53))
    for y,f in enumerate((.81,1,.82,.64,.48,.35,.23),39):
        for j,g in enumerate((.91,1,.84,.21)):
            a=f*g*(.25,.62,.88,.82,.55,.27)[i]
            if x+j in (29,30) and y>=44: continue
            mix(x+j,y,'a7a6a0',a,1-a)
cloth='29292b 383839 464646 555550 514f47 796f58'.split()
run(16,29,'012',cloth,dy=10)
run(17,30,'01',cloth,dy=-9)
run(24,32,'211',cloth,dy=8)
run(24,33,'10',cloth,dy=-8)
run(21,25,'12',cloth,dy=8)
run(20,26,'12',cloth,dy=-7)
run(25,41,'21',cloth,dy=6)
run(24,42,'12',cloth,dy=-6)
for y,p in enumerate(('454','544','445','544','454'),26):
    run(28,y,p,cloth,scale=.48,dy=(9 if y==26 else -9 if y==30 else 0))
run(8,38,'54',steel,scale=.75)
run(8,39,'4455',steel,True,.75)
for x,y,p in [(8,43,'45'),(9,44,'54'),(10,45,'554'),(12,46,'4321'),(38,41,'3'),(38,42,'4'),(37,43,'54'),(36,44,'54'),(35,45,'43'),(33,46,'123')]:
    run(x,y,p,steel,scale=.72)

# Canvas with a one-pixel drop across the width. Stitch pixels replace seam pixels.
patch = '352a22 807052 908060 705e45 d6c49c 76674b'.split()
rows = (
    '00400....',
    '022220400',
    '421112220',
    '021151134',
    '033351130',
    '004003330',
    '.....0400',
)
pixels = {(16+i,39+j):int(k) for j,row in enumerate(rows)
          for i,k in enumerate(row) if k!='.'}
for (x,y),tone in pixels.items():
    dx = 21*(((x-1,y) in pixels)-((x+1,y) in pixels))
    dy = 22*(((x,y-1) in pixels)-((x,y+1) in pixels))
    put(x,y,patch[tone],0,dx,dy)

# Map each surviving packed pixel back to the fitted part it came from.
loose=packed.copy()
for y in range(3,45):
    for x in range(3,45):
        sx,sy=x,y-3
        if y>=35:
            sy=y+2
        elif 12<=y<=34 and (x<=10 or x>=37):
            if y>=26:
                sy=y-2
            if y<=31:
                if x==3: sx=2
                if x>=43: sx=x+2
        elif y>=27:
            sy=y-2
        if packed.getpixel((x,y))==new.getpixel((sx,sy)):
            loose.putpixel((x,y),worn.getpixel((sx,sy)))
        if x==3 and 16<=y<=31:
            # The two outside strips share a single pixel when packed.
            loose.putpixel((x,y),max((worn.getpixel((i,sy)) for i in (1,2)),key=sum))

for y in range(48):
    for x in range(48):
        if not new.getpixel((x,y))[3]:
            normal.putpixel((x,y),(127,127,255,255))
        elif (x,y) in relief:
            scale,dx,dy=relief[x,y]
            r,g,_,_=normal.getpixel((x,y))
            u,v=round((r-127)*scale+dx),round((g-127)*scale+dy)
            normal.putpixel((x,y),(127+u,127+v,127+round(128*sqrt(1-(u*u+v*v)/127**2)),255))
for suffix,im in [('',worn),('n',normal),('Loose',loose)]:
    im.save(out/(name+'Worn'+suffix+'.png'))
