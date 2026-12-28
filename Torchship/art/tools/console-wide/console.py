"""The console without its seat back: the hood and its screen, the desk, the two arms of lamps and keys, and the glow."""
from collections import Counter
from math import exp, sqrt
from PIL import Image

base=Image.new('RGBA',(48,48))
height=Image.new('L',base.size)
glow=Image.new('RGBA',base.size)
palette=dict(zip('0123456789abcdefghiJKLMNO',"""
080b0f 0e141a 131e26 192830 22333c 304149 415057 596263 868984 aaa99f
c9c6bb dedbcf 902328 b52a29 d29b19 121112 191819 211f20 2b2929
343132 403e3d 4c292c 203c32 493c24 414447""".split()))
def row(x,y,end,c,z=None):
    for u in range(x,end+1):
        base.putpixel((u,y),tuple(bytes.fromhex(palette[c]))+(255,))
        if z is not None: height.putpixel((u,y),z)
def box(x,y,r,b,c,z=None,cut=0):
    for v in range(y,b+1):
        k=max(0,cut-min(v-y,b-v))
        row(x+k,v,r-k,c,z)
def dot(x,y,c,z=None):row(x,y,x,c,z)

# Seat frame, bolsters, two pads and rear cushion
box(4,14,43,47,'0',3,6)
box(6,16,41,46,'1',4,5)
box(8,17,39,46,'0',5,4)
for x in (9,34):
    box(x,20,x+4,41,'f',7,2)
    box(x+1,23,x+3,38,'g',9,1)
box(13,19,34,39,'f',5,2)
for y in (19,29):
    box(14,y,33,y+8,'f',5,2)
    box(15,y+1,32,y+8,'g',7,1)
row(16,28,30,'f',6)
row(16,37,31,'f',6)
box(9,38,38,47,'f',8,3)
box(10,39,37,46,'h',10,2)
box(13,39,34,45,'i',11,1)
row(15,39,30,'J')
row(31,45,34,'h')
for x in (14,33):box(x,40,x,45,'h')
# Desk
box(0,1,47,18,'0',8,4)
box(1,2,46,16,'5',10,3)
box(1,2,46,15,'2',11,3)
box(3,4,44,6,'2',11)
for x in (6,39):
    box(x,4,x+1,7,'0',11)
    box(x,4,x,6,'5',12)
box(9,5,38,16,'4',12,2)
box(10,5,37,15,'2',12,1)
box(11,6,36,14,'f',11,1)
for i in range(3):
    x=12+i%2
    for j in range(0,24-i%2,2):
        dot(x+j,7+i*2,'K' if (i+j)%3 else 'J',12)
row(13,13,15,'J',12)
row(19,13,28,'K',12)
row(32,13,34,'J',12)
row(12,16,35,'5',12)
row(13,17,34,'2',10)
# Screen
row(4,0,43,'a',17)
row(10,0,34,'b')
row(23,0,24,'e')
row(38,0,40,'9')
dot(6,0,'9')
row(3,1,44,'c',17)
row(9,1,36,'d')
row(3,2,44,'9',17)
row(5,3,42,'4',15)
row(7,2,18,'a')
row(34,2,37,'8')
for x in (3,43):
    box(x,3,x+1,5,'5',14)
    dot(x,3,'7')
# Wing panels
lamps={}
for side in range(2):
    def wing(l,y,r,b,c,z=None,cut=0):
        if side:l,r=47-r,47-l
        box(l,y,r,b,c,z,cut)
    wing(0,6,11,34,'0',9,3)
    wing(0,7,10,32,'2',11,3)
    wing(1,7,10,31,'4',12,2)
    wing(1,9,1,29,'7' if not side else '5',16)
    wing(2,8,2,30,'5',15)
    wing(3,9,9,22,'1',13,1)
    wing(3,17,9,17,'4',13)
    wing(9,10,9,21,'2',12)
    wing(10,10,10,29,'2',11)
    wing(3,23,9,29,'1',12,1)
    for y,bank in [(11,('RRRAAW','GGGGAW')[side]),(19,('RRRR','GGWA')[side])]:
        for i,c in enumerate(bank):
            x=5+2*(i%2)
            lamps[47-x if side else x,y+2*(i//2)]=c
    for y in (24,26,28):
        wing(4,y,5,y,'5' if y!=26 else '4',13)
        wing(7,y,8,y,'4',13)
    wing(2,30,8,30,'5',13)
    wing(3,31,7,31,'8',13)
    wing(2,10,2,12,'8',15)
    wing(2,24,2,28,'3',15)
# Exact Polaris lamp shades, assigned to new sockets
shades={'R':['d92020','db3134','e46f7b','e15c65','e0535a','dc3336','dd3b3f'],
        'G':['5de19c','21d365','57e098','37d97a','1fd363','1fd363'],
        'A':['f1cb47','f0c52f','f3d570','f3d161'],'W':['f2eddb','efead3','f3f0e2']}
blue=(177,208,239)
for y in range(3,18):
    for x in range(48):
        if not base.getpixel((x,y))[3]:continue
        a=round(120*exp(-((y-3)/8.4)**2-(max(0,13-x,x-34)/10)**2)*(1-.31*((x-18)/26)**2))
        if y==3 and 5<=x<=42:a=255
        glow.putpixel((x,y),blue+(a,))
for p,c in lamps.items():
    dot(*p,dict(R='L',G='M',A='N',W='O')[c])
    glow.putpixel(p,tuple(bytes.fromhex(shades[c].pop()))+(255,))
print({n:Counter(lamps.values())[c] for c,n in zip('RGAW',['red','green','amber','white'])})
assert len(lamps)==20 and not any(shades.values())
assert all(not(17<=x<=31 and 21<=y<=37) for x,y in lamps)
normal=Image.new('RGBA',base.size)
for y in range(48):
    for x in range(48):
        h=height.getpixel((x,y))
        if not h:continue
        def sample(i,j):
            v=height.getpixel((i,j)) if 0<=i<48 and 0<=j<48 else 0
            return max(h-3,min(h+3,v or h-3))
        dx=sample(x-1,y)-sample(x+1,y)
        dy=sample(x,y-1)-sample(x,y+1)
        if 3<=min(x,47-x)<=9 and 10<=y<=29:
            dx+=2 if x<24 else -2
        k=128/sqrt(dx*dx+dy*dy+100)
        normal.putpixel((x,y),(127+round(k*dx),127+round(k*dy),127+round(k*10),255))
