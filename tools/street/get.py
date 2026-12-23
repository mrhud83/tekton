import json,sys,urllib.request as U,os
from concurrent.futures import ThreadPoolExecutor as T
def g(u):
    r=U.Request(u,headers={'User-Agent':'map-tool/1.0'});return U.urlopen(r,timeout=60).read()
def one(a):
    n,maps=a
    try:
        f=json.loads(g('https://api.polyhaven.com/files/'+n))
        for tag,keys in maps.items():
            p=f'{n}_{tag}.jpg'
            if os.path.exists(p):continue
            k=[x for x in keys if x in f][0];open(p,'wb').write(g(f[k]['1k']['jpg']['url']))
        return n,'ok'
    except Exception as e:return n,repr(e)[:90]
M={'d':['Diffuse','diffuse'],'n':['nor_gl'],'h':['Displacement','displacement'],'a':['AO','arm']}
names=sys.argv[2:];m={k:M[k] for k in sys.argv[1]}
for r in T(8).map(one,[(n,m) for n in names]):print(*r)
