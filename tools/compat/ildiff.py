import os
W=os.environ.get('COMPAT_WORK','/tmp/compat')
R=os.environ.get('COMPAT_REPO',os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..')))
import re,sys,hashlib,json,collections
def parse(path):
    meths={}; fields=collections.defaultdict(set); classes=set()
    cls=[]; ns=''
    lines=open(path,errors='replace').read().split('\n')
    i=0; n=len(lines)
    while i<n:
        l=lines[i]
        m=re.match(r'\s*\.namespace\s+(\S+)',l)
        if m: ns=m.group(1)
        m=re.match(r'\s*\.class\s+(.*)$',l)
        if m:
            name=m.group(1).split()[-1]
            cls.append(name); classes.add('/'.join(cls))
        m=re.search(r'\}\s*// end of class (\S+)',l)
        if m and cls: cls.pop()
        m=re.match(r'\s*\.field\s+(.*)$',l)
        if m and cls:
            fields['/'.join(cls)].add(re.sub(r'\s+',' ',m.group(1).split('=')[0].strip()))
        if re.match(r'\s*\.method\b',l) and cls:
            head=[l.strip()]; i+=1
            while i<n and lines[i].strip()!='{': head.append(lines[i].strip()); i+=1
            body=[]; i+=1
            name=None
            while i<n:
                mm=re.search(r'\}\s*// end of method (.+)$',lines[i])
                if mm: name=mm.group(1).strip(); break
                t=lines[i].strip()
                if t and not t.startswith('//'):
                    t=re.sub(r'^IL_[0-9a-f]+:\s*','',t)
                    t=re.sub(r'IL_[0-9a-f]+','L',t)
                    body.append(t)
                i+=1
            h=' '.join(head)
            sig=re.sub(r'\s+',' ',h)
            mname=name.split('::')[-1] if name else '?'
            mm=re.search(r'\s(\S+)\s*\((.*)\)\s*cil managed',sig)
            params=mm.group(2) if mm else ''
            key=('/'.join(cls), mname, re.sub(r'\s+',' ',params))
            meths[key]=(sig, hashlib.md5('\n'.join(body).encode()).hexdigest(), len(body))
        i+=1
    return meths,fields,classes
if __name__=='__main__':
    a=parse(W+'/cur.il'); b=parse(W+'/new.il')
    import pickle; pickle.dump((a,b),open(W+'/parsed.pkl','wb'))
    am,af,ac=a; bm,bf,bc=b
    print('classes',len(ac),len(bc),'methods',len(am),len(bm))
    print('classes added',len(bc-ac),'removed',len(ac-bc))
    added=[k for k in bm if k not in am]; removed=[k for k in am if k not in bm]; changed=[k for k in am if k in bm and am[k][1]!=bm[k][1]]
    print('methods added',len(added),'removed',len(removed),'body changed',len(changed))
    byc=collections.Counter(k[0] for k in changed); 
    print('most changed classes:', byc.most_common(45))
    print('new classes:', sorted(bc-ac)[:80])
    print('removed classes:', sorted(ac-bc)[:40])
