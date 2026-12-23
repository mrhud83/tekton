"""World file -> plan.json: what the street builder (town.js) needs, for any place.
   python3 plan.py <world dir> <out.json> [--home <building id>] [--door x,y --out x,y]
Everything is in metres from the player's own door, x along the front, y out of the door; no address and no
coordinates are written. Without --door the front faces the nearest street."""
import json,glob,sys,math,argparse
a=argparse.ArgumentParser();a.add_argument('world');a.add_argument('out');a.add_argument('--home');a.add_argument('--face');a.add_argument('--width',type=float,default=6.1);A=a.parse_args()
W=json.load(open(A.world+'/world.json'));C=[json.load(open(f)) for f in sorted(glob.glob(A.world+'/chunks/*.json'))]
g=lambda k:[x for c in C for x in c.get(k,[])];B,S,T=g('buildings'),g('streets'),g('trees')
def rect(r):      # the smallest box round a footprint, and how much of it the building fills
    best=None;n=len(r)
    for i in range(n):
        dx,dy=r[(i+1)%n][0]-r[i][0],r[(i+1)%n][1]-r[i][1];l=math.hypot(dx,dy)
        if l<.3:continue
        u=(dx/l,dy/l);p=[x*u[0]+y*u[1] for x,y in r];q=[-x*u[1]+y*u[0] for x,y in r];w,h=max(p)-min(p),max(q)-min(q)
        if best is None or w*h<best[0]:c,d=(max(p)+min(p))/2,(max(q)+min(q))/2;best=(w*h,(c*u[0]-d*u[1],c*u[1]+d*u[0]),u,w,h)
    ar=abs(sum(r[i][0]*r[(i+1)%n][1]-r[(i+1)%n][0]*r[i][1] for i in range(n)))/2;return best[1],best[2],best[3],best[4],ar/max(best[0],1e-6)
def near(p):      # nearest point of any street, wider ones count as nearer
    b=(1e9,None)
    for s in S:
        L=s['line'];k=1.0 if s['kind']!='trail' else 1.5
        for (x0,y0),(x1,y1) in zip(L,L[1:]):
            dx,dy=x1-x0,y1-y0;t=max(0,min(1,((p[0]-x0)*dx+(p[1]-y0)*dy)/max(dx*dx+dy*dy,1e-9)));q=(x0+t*dx,y0+t*dy);d=math.hypot(p[0]-q[0],p[1]-q[1])*k
            if d<b[0]:b=(d,q)
    return b[1]
def front(c,u):
    n=near(c);v=(-u[1],u[0]);d=(n[0]-c[0],n[1]-c[1]);return max(((u,1),((-u[0],-u[1]),1),(v,0),((-v[0],-v[1]),0)),key=lambda q:q[0][0]*d[0]+q[0][1]*d[1])
home=next((b for b in B if b['id']==A.home),None) or min(B,key=lambda b:math.hypot(*rect(b['ring'])[0]))
c,u,w,h,_=rect(home['ring']);f=tuple(map(float,A.face.split(','))) if A.face else front(c,u)[0]
f=max((u,(-u[0],-u[1]),(-u[1],u[0]),(u[1],-u[0])),key=lambda q:q[0]*f[0]+q[1]*f[1]);deep=w if abs(u[0]*f[0]+u[1]*f[1])>.7 else h;R=(f[1],-f[0]);O=(c[0]+f[0]*deep/2,c[1]+f[1]*deep/2)
FY=5.5;to=lambda p:(round((p[0]-O[0])*R[0]+(p[1]-O[1])*R[1],2),round((p[0]-O[0])*f[0]+(p[1]-O[1])*f[1]+FY,2));tv=lambda v:(v[0]*R[0]+v[1]*R[1],v[0]*f[0]+v[1]*f[1])
H=[]
for b in B:
    c,u,w,h,fill=rect(b['ring']);q,along=front(c,u) if b is not home else (f,abs(u[0]*f[0]+u[1]*f[1])>.7);d,l=(w,h) if along else (h,w);q=tv(q);x,y=to(c);H.append([x,y,round(math.atan2(-q[0],q[1]),3),round(l,2),round(d,2),round(fill,2),b['h'],int(b is home),sum(map(ord,b['id']))*7919%65521])
H.sort(key=lambda h:-h[7]);hh=json.load(open(A.world+'/'+W['height']['file']));n,st,half=hh['n'],hh['step'],W['half']
N=121;ex=half*1.18;D=[]
def hgt(x,y):
    a=min(n-1.001,max(0,(x+half)/st));b=min(n-1.001,max(0,(y+half)/st));i,j=int(a),int(b);a-=i;b-=j;d=hh['d'];return ((d[j*n+i]*(1-a)+d[j*n+i+1]*a)*(1-b)+(d[j*n+n+i]*(1-a)+d[j*n+n+i+1]*a)*b)*hh['q']
for j in range(N):
    for i in range(N):x,y=-ex+2*ex*i/(N-1),-ex+2*ex*j/(N-1);D.append(round(hgt(O[0]+R[0]*x+f[0]*(y-FY),O[1]+R[1]*x+f[1]*(y-FY)),1))
ways=[[round(s['w'],1),int(s['kind']=='trail'),[v for p in s['line'] for v in to(p)]] for s in S]
json.dump(dict(credit=W['credit'],north=round(math.atan2(-R[1],f[1]),4),homes=H,ways=ways,trees=[[*to(t),t[2]] for t in T],streams=[[v for p in r['line'] for v in to(p)] for r in W['regions'] if r['kind']=='waterLines'],height=dict(n=N,half=round(ex,1),d=D)),open(A.out,'w'),separators=(',',':'))
print(len(H),'buildings',len(ways),'ways',len(T),'trees; home',H[0])
