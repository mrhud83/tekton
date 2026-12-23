"""Draws the real island, from its heights, in pen on the old chart, and writes the shore the fire follows.
usage: chart_isle.py <island dir> <chart in> <chart out> <burn.png>"""
import json,sys,numpy as np
from PIL import Image,ImageDraw
from scipy import ndimage as ni
import contourpy
d,ci,co,bo=sys.argv[1:];MPP=32.;K=3;CX,CY=1584,1653;W,H=640,600;r=np.random.default_rng(3)
J=json.load(open(d+'/island.json'));q=J['height'];h=np.asarray(Image.open(d+'/height.png')).astype(np.float32)/65535*(q['max_m']-q['min_m'])+q['min_m'];S=h.shape[0];ext=J['extent_km']*1000
big=ni.gaussian_filter(h,2)>1;lab,n=ni.label(big);sz=ni.sum(big,lab,range(n+1));m=lab==np.argmax(sz);ys,xs=np.nonzero(m);cx,cy=(xs.min()+xs.max())/2,(ys.min()+ys.max())/2;k=ext/S
E,N=(cx/S-.5)*ext,(.5-cy/S)*ext;v=J['village']['centre_km'];print(json.dumps({'centre_from_village_en':[E-v[0]*1000,N-v[1]*1000],'metres_per_unit':MPP*8/3,'village_px':[CX+(v[0]*1000-E)/MPP,CY-(v[1]*1000-N)/MPP],'size_px':[float(np.ptp(xs)*k/MPP),float(np.ptp(ys)*k/MPP)]}))
y,x=np.mgrid[0:H*K,0:W*K].astype(np.float32);z=ni.map_coordinates(ni.gaussian_filter(h,1.2),[cy+(y/K-H/2)*MPP/k,cx+(x/K-W/2)*MPP/k],order=1,mode='nearest')
land=ni.gaussian_filter(z,K*1.1)>1.0;lab,n=ni.label(land);sz=ni.sum(land,lab,range(n+1));land&=sz[lab]>K*K*14
sd=ni.distance_transform_edt(~land)-ni.distance_transform_edt(land);sd/=K      # px of the chart; land is negative
A=np.asarray(Image.open(ci).convert('RGB')).astype(np.float32)/255;x0,y0=CX-W//2,CY-H//2;P=A[y0:y0+H,x0:x0+W].copy();L=P.mean(2)
yy,xx=np.mgrid[0:H,0:W];gone=((xx>105)&(xx<462)&(yy>143)&(yy<397))|((xx>175)&(xx<462)&(yy>390)&(yy<463))
# clean paper: the wide tone of the sheet, and grain borrowed from an empty bit of sea
gr=(ni.gaussian_filter(r.standard_normal((H,W)),1.4)*.030+ni.gaussian_filter(r.standard_normal((H,W)),(1,7))*.030)[...,None]
soft=ni.gaussian_filter(gone.astype(np.float32),5)[...,None];hole=np.where(ni.binary_dilation(gone,iterations=12)[...,None],np.nan,ni.gaussian_filter(P,(3,3,0)));ok=~np.isnan(hole[...,0]);f=lambda a,s:ni.gaussian_filter(a,s);w=f((ok&(L>.72)).astype(np.float32),75)+1e-4;clean=np.stack([f(np.where(ok&(L>.72),P[...,c],0),75)/w for c in range(3)],2)+gr
P=P*(1-soft)+clean*soft
s1=sd[K//2::K,K//2::K];sea=np.clip(np.exp(-np.maximum(s1,0)/26),0,1)*(s1>0);sea=ni.gaussian_filter(sea,1.2)[...,None];P=P*(1-sea*np.array([.20,.075,.06]));P=np.where((s1<0)[...,None],P*np.array([1.03,1.0,.96]),P)
im=Image.new('L',(W*K,H*K),0);D=ImageDraw.Draw(im)
def pen(p,wd,a=255,taper=0.):      # a dipped pen: width breathes, the line trembles
    p=np.asarray(p,float);n=len(p)
    if n<2:return
    t=np.linspace(0,1,n);wob=ni.gaussian_filter1d(r.standard_normal((n,2)),3,axis=0)*1.1*K*.6;p=p+wob;b=1+.55*ni.gaussian_filter1d(r.standard_normal(n),6)*2;b*=1-taper*t
    for i in range(n-1):
        q=max(.35*K,wd*K*b[i])/2;D.line([*p[i],*p[i+1]],fill=a,width=max(1,int(round(q*2))));D.ellipse([p[i][0]-q,p[i][1]-q,p[i][0]+q,p[i][1]+q],fill=a)
def lines(f,l):return contourpy.contour_generator(z=f).lines(l)
for c in lines(ni.gaussian_filter(sd,K*.7),0):
    if len(c)>20:pen(c[::3],2.7)
for off,a in((6,150),(11,125),(17,100),(24,75)):
    for c in lines(ni.gaussian_filter(sd,K*(1+off*.22)),off):
        i=int(r.integers(0,30))
        while i<len(c):
            n=int(r.integers(60,330));pen(c[i:i+n:4],1.0,a);i+=n+int(r.integers(25,120))
G=ni.gaussian_filter(z,K*1.6);gy,gx=np.gradient(G,MPP/K);sl=np.hypot(gx,gy)
free=np.zeros((H*K,W*K),bool);pts=r.random((26000,2))*[W*K-1,H*K-1]
for px,py in pts:                     # hachures: down the fall line, thick on the side away from the light
    i,j=int(py),int(px)
    if sd[i,j]>-2 or free[i,j] or sl[i,j]<.20:continue
    shade=(gx[i,j]*-.75+gy[i,j]*-.65)/sl[i,j];ln=int(np.clip((6+16*min(sl[i,j],.8))*(1.05+.55*shade),4,24)*K/2);p=[];X,Y=px,py
    if shade<-.35 and r.random()<.72:continue
    for _ in range(ln):
        a,b=int(np.clip(Y,0,H*K-1)),int(np.clip(X,0,W*K-1));s=sl[a,b]
        if s<.08 or sd[a,b]>-1:break
        p.append((X,Y));X-=gx[a,b]/s*2;Y-=gy[a,b]/s*2
    if len(p)<4:continue
    R=int((3.0-1.1*max(shade,0))*K)
    for X,Y in p[::2]:free[max(0,int(Y)-R):int(Y)+R,max(0,int(X)-R):int(X)+R]=True
    pen(p,1.15+1.25*max(shade,0),235,.65)
vx,vy=(W/2+(v[0]*1000-E)/MPP)*K,(H/2-(v[1]*1000-N)/MPP)*K
for i in range(34):                   # the village: a few roofs, drawn as one would from memory
    a,t=r.random()*6.28,r.random()**.6*11*K;X,Y=vx+np.cos(a)*t*1.25,vy+np.sin(a)*t*.8;s=1.5*K
    if np.hypot(X-vx,Y-vy)<3*K:continue
    pen([(X-s,Y),(X,Y-s*1.1),(X+s,Y)],.8,215)
for i in range(130):                  # tufts on the green shelf
    X,Y=r.random(2)*[W*K-1,H*K-1];a,b=int(Y),int(X)
    if sd[a,b]>-5 or sl[a,b]>.16 or free[a,b] or np.hypot((X-vx)/1.2,Y-vy)<15*K:continue
    for o in(-1.6,0,1.6):pen([(X+o*K*.6,Y),(X+o*K,Y-(2.6-abs(o)*.5)*K)],.7,170)
ink=np.asarray(im.resize((W,H),Image.LANCZOS)).astype(np.float32)/255;ink=ink*(.86+.14*np.clip(1+ni.gaussian_filter(r.standard_normal((H,W)),1.2)*2.2,0,1.4));ink=np.clip(ink,0,1)[...,None];P=P*(1-ink*.92)+np.array([.20,.145,.11])*ink*.92
A[y0:y0+H,x0:x0+W]=P;Image.fromarray((np.clip(A,0,1)*255+.5).astype(np.uint8)).save(co,quality=88)
# the fire runs round the great ring only, and the glow lies outside it
from scipy.spatial import cKDTree
lab,n=ni.label(land);one=lab==np.argmax(np.r_[0,ni.sum(land,lab,range(1,n+1))]);fill=one
c=max(lines(ni.gaussian_filter(fill.astype(np.float32),K*.5),.5),key=len);l=np.r_[0,np.cumsum(np.hypot(*np.diff(c,axis=0).T))];st=l[np.argmin(np.hypot(c[:,0]-vx,c[:,1]-vy))];pos=((l-st)/l[-1])%1
s2=ni.zoom((ni.distance_transform_edt(~one)-ni.distance_transform_edt(one)).astype(np.float32),2/K,order=1)*2/K;yy2,xx2=np.mgrid[0:2*H,0:2*W];q=np.c_[xx2.ravel(),yy2.ravel()]*K/2;near=np.abs(s2.ravel())<20;dd=np.full(near.shape,99.);ps=np.zeros(near.shape);a,b=cKDTree(c).query(q[near]);dd[near]=a*2/K;ps[near]=pos[b]
b=np.where((dd<20).reshape(s2.shape),np.clip(128+6*s2,0,255),np.where(s2>0,255,0));u=(ps*65535).astype(int).reshape(s2.shape);Image.fromarray(np.stack([b,u>>8,u&255],2).astype(np.uint8)).save(bo,optimize=True)      # red: how far from the shore; green and blue: how far round it
