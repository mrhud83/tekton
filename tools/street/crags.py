"""Cuts gullies and ribs into an island's heights and bakes them as a picture of slopes and hollows.
usage: crags.py <island dir with height.png, island.json> <out.jpg> [half side in metres]
red, green: slope to the east and north (0.5 = flat, full scale 2.2); blue: how open the place lies to the sky."""
import json,sys,numpy as np
from PIL import Image
from scipy import ndimage as ni
src,out=sys.argv[1:3];HALF=float(sys.argv[3]) if len(sys.argv)>3 else 4000;N=2048;m=2*HALF/N
J=json.load(open(src+'/island.json'));e,n=[v*1000 for v in J['village']['centre_km']];ext=J['extent_km']*1000;q=J['height']
h=np.asarray(Image.open(src+'/height.png')).astype(np.float32)/65535*(q['max_m']-q['min_m'])+q['min_m'];S=h.shape[0]
y,x=np.mgrid[0:N,0:N].astype(np.float32);X=(x+.5)*m-HALF;Y=HALF-(y+.5)*m
H=ni.map_coordinates(h,[(ext/2-(Y+n))/ext*S-.5,((X+e)+ext/2)/ext*S-.5],order=3,mode='nearest').astype(np.float32)
def rnd(i,j,k):
    a=(i*374761393+j*668265263+k*1442695041)&0xffffffff;a=((a^(a>>13))*1274126177)&0xffffffff;return ((a^(a>>16))&0xffff)/65535.
D=H.copy()
for k,(c,amp) in enumerate(((210,30),(95,17),(44,8.5),(21,4))):     # ribs run down the slope: waves laid across the fall line, cell by cell
    G=ni.gaussian_filter(D,c/m*.35);gy,gx=np.gradient(G,m);gy=-gy;sl=np.hypot(gx,gy);ux,uy=-gy/(sl+1e-4),gx/(sl+1e-4)
    U,V=X/c,Y/c;I,K=np.floor(U).astype(np.int64),np.floor(V).astype(np.int64);s=np.zeros_like(H);w=s.copy()
    for dj in(-1,0,1):
        for di in(-1,0,1):
            i,j=I+di,K+dj;dx=U-i-.15-.7*rnd(i,j,k*3+1);dy=V-j-.15-.7*rnd(i,j,k*3+2);g=np.exp(-2.6*(dx*dx+dy*dy));s+=g*np.cos((dx*ux+dy*uy)*6.2832*1.15+6.28*rnd(i,j,k*3+3));w+=g
    v=s/w;v=np.where(v>0,1-(1-v)**1.6,v*.9);steep=np.clip((sl-.10)/.45,0,1);steep=steep*steep*(3-2*steep);D+=amp*v*steep*np.clip((H+4)/40,0,1)
gy,gx=np.gradient(D,m);gy=-gy
ao=sum(a*np.clip((ni.gaussian_filter(D,r/m)-D)/r,-.35,.35) for r,a in((14,.5),(45,.6),(140,.7)));im=np.stack([.5+gx/4.4,.5+gy/4.4,np.clip(.62-ao*1.25,0,1)],2)
Image.fromarray((np.clip(im,0,1)*255+.5).astype(np.uint8)).save(out,quality=88,subsampling=0)
if len(sys.argv)>4:
    nn=np.stack([-gx,-gy,np.ones_like(gx)],2);nn/=np.linalg.norm(nn,axis=2,keepdims=True);l=np.clip(nn@np.array([.55,.35,.45])/.79,0,1)*(.3+.7*im[...,2]);Image.fromarray((l*255).astype(np.uint8)).resize((1000,1000)).save(sys.argv[4])
