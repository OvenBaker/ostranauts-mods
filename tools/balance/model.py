import json,glob,sys
from collections import Counter
D='/mnt/user-data/uploads/Games--Ostranauts/Ostranauts_Data/StreamingAssets/data/'
S='/mnt/user-data/uploads/common--Ostranauts/Ostranauts_Data/StreamingAssets/data/ships/'
pis={};cos={}
for f in glob.glob(D+'powerinfos/*.json'):
    for p in json.load(open(f,encoding='utf-8-sig')): pis[p['strName']]=p
for f in glob.glob(D+'condowners/*.json'):
    for c in json.load(open(f,encoding='utf-8-sig')): cos[c['strName']]=c
ORDER=['SalvagePod','UtilityPod','ShuttleSmall','SalvagePodEndurance','Light Tug','Local Ferry','Vector2','Myna','Vector3','Rouncy','Tombolo','Halberd','Ocelot','Ibex','Pequod2','Mesa','Babak']
def ship(n):
    d=json.load(open(S+n+'.json',encoding='utf-8-sig')); s=d[0] if isinstance(d,list) else d
    cnt=Counter(i['strName'] for i in s['aItems'])
    r=dict(name=n,floor=sum(v for k,v in cnt.items() if k.startswith('ItmFloor')),batt=0,cool=0,heat=0,nav=0,ant=[],out=0.0,ind=0.0)
    for k,v in cnt.items():
        c=cos.get(k)
        if not c or not c.get('jsonPI') or c['jsonPI'] not in pis: continue
        w=pis[c['jsonPI']].get('fAmount',0)*3600.0   # kW
        if 'Battery' in k: r['batt']+=v
        elif k.startswith('ItmCooler'): r['cool']+=v
        elif k.startswith('ItmHeater'): r['heat']+=v
        elif k=='ItmStationNav': r['nav']+=v
        elif 'Antenna' in k: r['ant']+=[w]*v
        elif any(x in k for x in('Reactor','Fusion','Capacitor','RTG','Weapon','TowingBrace','Charger')): pass
        elif 'Sensor' in k: r['out']+=w*v
        else: r['ind']+=w*v
    return r
def run(r,P):
    ants=sorted(r['ant'],reverse=True)
    if P['one_ant'] and ants: ant=P['ant'](ants[0])+P['standby']*(len(ants)-1)
    else: ant=sum(P['ant'](a) for a in ants)
    nav=r['nav']*P['nav']
    base=nav+ant+r['out']+r['ind']
    hull=r['floor']*0.005
    tot=base
    for _ in range(30):
        H=(nav+r['ind'])*P['eq']+0.05*tot+P['ant_in']*ant
        C=max(0.0,H-hull); cap=r['cool']*P['plate']
        Cgot=min(C,cap)
        heater=max(0.0,hull-H)
        if P['idle_draw']: hv=r['heat']*3.96+r['cool']*0.274
        else: hv=heater+Cgot*0.366
        tot=base+hv
    return dict(tot=tot,hrs=r['batt']*80.96/tot if r['batt'] else 0,perb=80.96/(tot/max(1,r['batt'])),H=H,short=C-cap,hull=hull)
PK={
 'stock+0.9.6':dict(one_ant=False,ant=lambda a:a,standby=0,nav=2.0,eq=0.0,ant_in=0.0,plate=1.0,idle_draw=True),
 'A radio-heavy (1 ant 5kW, nav 3)':dict(one_ant=True,ant=lambda a:5.0,standby=0.15,nav=3.0,eq=1.0,ant_in=0.1,plate=1.0,idle_draw=False),
 'B realistic (ant 150W, nav 3)':dict(one_ant=True,ant=lambda a:0.15,standby=0.15,nav=3.0,eq=1.0,ant_in=0.1,plate=1.0,idle_draw=False),
 'C = B + coolers 3 kW':dict(one_ant=True,ant=lambda a:0.15,standby=0.15,nav=3.0,eq=1.0,ant_in=0.1,plate=3.0,idle_draw=False),
}
ships=[ship(n) for n in ORDER]
for name,P in PK.items():
    print('\n==',name)
    print('%-20s %4s %2s %2s  %6s %6s %7s %6s %6s'%('ship','tile','B','C','kW','hours','h/batt','heatkW','short'))
    for r in ships:
        o=run(r,P)
        print('%-20s %4d %2d %2d  %6.1f %6.1f %7.1f %6.1f %6.1f'%(r['name'],r['floor'],r['batt'],r['cool'],o['tot'],o['hrs'],o['hrs']/max(1,r['batt']),o['H'],max(0,o['short'])))
print('\n== A + coolers 3 kW (radiators 3x area)')
P=dict(one_ant=True,ant=lambda a:5.0,standby=0.15,nav=3.0,eq=1.0,ant_in=0.1,plate=3.0,idle_draw=False)
for r in ships:
    o=run(r,P)
    # emergency: nav off, antenna standby, sensors off; air + thermals only
    e=dict(r); e['nav']=0; e['out']=0; e['ant']=[0.15]; e['ind']=min(r['ind'],0.55+0.018*4)
    Pe=dict(P); Pe['ant']=lambda a:0.15
    oe=run(e,Pe)
    print('%-20s B%2d C%d  %5.1f kW  %5.1f h/batt  short %.1f | survival %4.1f kW  %5.0f h/batt'%(r['name'],r['batt'],r['cool'],o['tot'],o['hrs']/max(1,r['batt']),max(0,o['short']),oe['tot'],oe['hrs']/max(1,r['batt'])))
