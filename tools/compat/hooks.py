import os
W=os.environ.get('COMPAT_WORK','/tmp/compat')
R=os.environ.get('COMPAT_REPO',os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..')))
import pickle,re,glob,collections,sys
(am,af,ac),(bm,bf,bc)=pickle.load(open(W+'/parsed.pkl','rb'))
def idx(m):
    d=collections.defaultdict(list)
    for (c,n,p),v in m.items(): d[(c.split('.')[-1].split('/')[-1] if False else c, n)].append((p,v))
    return d
ai,bi=idx(am),idx(bm)
short=lambda c:c
def find(index,T,M):
    out=[]
    for (c,n),v in index.items():
        if n==M and (c==T or c.endswith('.'+T) or c.split('.')[-1]==T): out+= [(c,)+x for x in v]
    return out
res=collections.defaultdict(list)
for f in sorted(glob.glob(R+'/*/*.cs')+glob.glob(R+'/*/Torch/Game/*.cs')):
    mod=os.path.relpath(f,R).split(os.sep)[0]; s=open(f,errors='replace').read()
    refs=set()
    for m in re.finditer(r'HarmonyPatch\(typeof\(([\w\.]+)\),\s*"(\w+)"(?:,\s*MethodType\.(\w+))?',s):
        T,M,mt=m.group(1),m.group(2),m.group(3)
        if mt=='Getter': M='get_'+M
        if mt=='Setter': M='set_'+M
        refs.add((T,M))
    for m in re.finditer(r'HarmonyPatch\(typeof\(([\w\.]+)\),\s*nameof\([\w\.]*?(\w+)\)',s): refs.add((m.group(1),m.group(2)))
    for m in re.finditer(r'AccessTools\.(Method|PropertyGetter|PropertySetter|DeclaredMethod)\(typeof\(([\w\.]+)\),\s*"(\w+)"',s):
        k,T,M=m.groups(); refs.add((T,('get_' if k=='PropertyGetter' else 'set_' if k=='PropertySetter' else '')+M))
    # TypeByName variables
    tv={}
    for m in re.finditer(r'(\w+)\s*=\s*AccessTools\.TypeByName\("([\w\.]+)"\)',s): tv[m.group(1)]=m.group(2).split('.')[-1]
    for m in re.finditer(r'AccessTools\.(Method|PropertyGetter)\((\w+),\s*"(\w+)"',s):
        k,v,M=m.groups()
        if v in tv: refs.add((tv[v],('get_' if k=='PropertyGetter' else '')+M))
    for m in re.finditer(r'Hook\(h,\s*typeof\((\w+)\),\s*"(\w+)"',s): refs.add((m.group(1),m.group(2)))
    for m in re.finditer(r'Hook\(h,\s*(\w+),\s*"(\w+)"',s):
        if m.group(1) in tv: refs.add((tv[m.group(1)],m.group(2)))
    for T,M in sorted(refs):
        a=find(ai,T,M); b=find(bi,T,M)
        if not a and not b: st='?? not found in either (generic/base type?)'
        elif a and not b: st='REMOVED in beta'
        elif not a and b: st='only in beta'
        else:
            ap=sorted(x[1] for x in a); bp=sorted(x[1] for x in b)
            if ap!=bp: st='SIGNATURE changed: %s -> %s'%(ap,bp)
            elif sorted(x[2][1] for x in a)!=sorted(x[2][1] for x in b): st='body changed'
            else: st='same'
        res[mod].append((T,M,st))
tot=collections.Counter()
for mod,l in res.items():
    c=collections.Counter(x[2].split(':')[0].split(' in')[0] for x in l); tot.update(c)
    print('\n##',mod,dict(c))
    for T,M,st in l:
        if st!='same': print('   %-28s %-34s %s'%(T,M,st[:150]))
print('\nTOTAL',dict(tot))
