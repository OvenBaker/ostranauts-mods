import os
W=os.environ.get('COMPAT_WORK','/tmp/compat')
R=os.environ.get('COMPAT_REPO',os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..')))
import pickle,re,collections
(am,af,ac),(bm,bf,bc)=pickle.load(open(W+'/parsed.pkl','rb'))
gen=lambda k: "'<" in k[0] or '<' in k[1] or 'DisplayClass' in k[0]
added=sorted(k for k in bm if k not in am and not gen(k)); removed=sorted(k for k in am if k not in bm and not gen(k))
skip={'Ship','FusionIC','FlyToPath','NavData'}
print('ADDED'); 
for k in added:
    if k[0] not in skip: print('  +',k[0].split('.')[-1],k[1],'(',k[2][:90],')')
print('REMOVED')
for k in removed:
    if k[0] not in skip: print('  -',k[0].split('.')[-1],k[1],'(',k[2][:90],')')
ch=[(bm[k][2]-am[k][2],k) for k in am if k in bm and am[k][1]!=bm[k][1] and not gen(k)]
print('BIGGEST CHANGES')
for d,k in sorted(ch,key=lambda x:-abs(x[0]))[:45]: print('  %+5d lines  %s.%s'%(d,k[0].split('.')[-1],k[1]))
fa=[(c,f) for c in bf for f in bf[c]-af.get(c,set()) if "'<" not in c and 'DisplayClass' not in c and '<' not in f]
print('NEW FIELDS'); 
for c,f in sorted(fa): print('  ',c.split('.')[-1],':',f[:100])
