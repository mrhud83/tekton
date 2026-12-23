# paints a surface with brush strokes: big ones first, small ones only where the picture still differs. Tiles without a seam.
import numpy as np,sys,math
from PIL import Image
from scipy import ndimage as ni
N=1024;G=lambda a,s:ni.gaussian_filter(a,(s,s,0)[:a.ndim] if a.ndim==3 else s,mode='wrap')
def load(n,t='d'):return np.asarray(Image.open(f'{n}_{t}.jpg').convert('RGB' if t=='d' else 'L').resize((N,N),Image.LANCZOS),np.float32)/255
lin=lambda c:np.where(c<.04045,c/12.92,((c+.055)/1.055)**2.4)
def tone(c,mean,con=1,sat=1):      # to a chosen middle colour, keeping the picture's own variation
    g=c.mean(2,keepdims=True);c=g+(c-g)*sat;m=c.mean((0,1));return np.clip(np.array(mean)/1.0*(1+(c/m-1)*con),0.01,1)
def noise(s,seed):
    r=np.random.default_rng(seed).standard_normal((N,N)).astype(np.float32);a=ni.gaussian_filter(r,s,mode='wrap');return a/a.std()
def shingles():
    p=load('weathered_planks');h=np.zeros((N,N),np.float32);o=np.zeros((N,N,3),np.float32);r=np.random.default_rng(4);rows=5;ch=N/rows
    for row in range(rows):
        y0=int(row*ch+(row>0)*r.integers(-16,17));x=int(r.integers(0,120));end=x+N;y1=int((row+1)*ch)
        while x<end:
            w=int(r.integers(70,210));w=w if end-x-w>70 else end-x;d=int(r.integers(-34,30));ys=(np.arange(y0-6,y1+22+d))%N;xs=np.arange(x+2,x+w-2)%N
            sx=int(r.integers(0,N));sy=int(r.integers(0,N));q=p[np.ix_((np.arange(len(ys))+sy)%N,(np.arange(len(xs))+sx)%N)]*r.uniform(.80,1.2)*np.array([1,r.uniform(.95,1.02),r.uniform(.88,1.04)])
            k=np.linspace(0,1,len(ys))[:,None]+np.linspace(-.03,.03,len(xs))[None]*r.uniform(-1,1);z=k*.8+.1*r.random();ix=np.ix_(ys,xs);m=z>h[ix]-9 if row==0 else np.ones_like(z,bool)
            a=o[ix];a[m]=(q*(1-.45*(k<.2)[...,None]))[m];o[ix]=a;b=h[ix];b[m]=z[m];h[ix]=b;x+=w
    return np.clip(o,0,1),h
def thatch():      # one combed coat of reed, no rows: only soft darker drifts and the odd loose lock
    c=load('riet_01');g=c.mean(2);g=g/np.maximum(ni.gaussian_filter(g,60,mode='wrap'),.05);b=noise((34,5),8);d=noise((90,40),5);v=np.clip(.62*g+.10*b+.09*d,.15,1.6)
    w=np.clip(.5+.35*noise(70,9),0,1)[...,None];return np.clip(v[...,None]*(w*np.array([.57,.48,.35])+(1-w)*np.array([.60,.485,.31])),0,1),ni.gaussian_filter(g,1)*.5+.06*b
S={
'rubble':lambda:(tone(load('stone_wall'),(.50,.47,.42),1.35,.62),load('stone_wall','h'),1.9),
'rough':lambda:(tone(load('rock_wall_04'),(.38,.335,.28),1.2,.9),load('rock_wall_04','h'),1.8),
'lime':lambda:(np.where((load('old_stone_wall','h')+.10*noise(60,1)>.70)[...,None],tone(load('old_stone_wall'),(.46,.41,.35),1.1,1),tone(load('grey_plaster_02'),(.74,.69,.60),1.1,.8)),load('old_stone_wall','h')*.6+.1*load('grey_plaster_02','h'),1.1),
'clay':lambda:(tone(load('patterned_clay_plaster'),(.63,.47,.31),1.7,1)*(1+.09*noise(50,2)[...,None]),load('patterned_clay_plaster','h'),.8),
'thatch':lambda:(lambda t:(tone(t[0],(.50,.42,.29),.85,1),t[1],1.6))(thatch()),
'shingle':lambda:(lambda t:(tone(t[0],(.42,.37,.32),1.25,.55),t[1],2.0))(shingles()),
'plank':lambda:(tone(load('weathered_planks'),(.36,.285,.215),1.5,.8),load('weathered_planks','h'),1.6),
'timber':lambda:(tone(load('wood_trunk_wall'),(.36,.29,.22),1.3,.8),load('wood_trunk_wall','h'),1.2),
'grass':lambda:(tone(load('leafy_grass'),(.285,.335,.135),1.5,.85)*(1+.10*noise(80,6)[...,None]*np.array([1.4,.7,.3])),load('leafy_grass','h'),1.2),
'earth':lambda:(tone(load('brown_mud_03'),(.405,.32,.235),1.0,1.1)*(1+.07*noise(80,7)[...,None]),load('brown_mud_03','h'),1.0),
'rock':lambda:(tone(load('rock_face_03'),(.40,.39,.36),1.5,.45),load('rock_face_03','h'),2.4),
'trail':lambda:(tone(load('rocky_trail'),(.50,.43,.34),1.35,.9),load('rocky_trail','h'),1.2)}
def brush(R,ang,v):
    L=R*3.4;s=int(L*1.35)|1;y,x=np.mgrid[-s:s+1,-s:s+1].astype(np.float32);c,q=math.cos(ang),math.sin(ang);u=(x*c+y*q)/L;w=(-x*q+y*c)/R+.35*(1+v%2*-2)*u*u
    r=np.random.default_rng(v);b=ni.gaussian_filter1d(r.standard_normal(256),1.6);b=b/b.std();br=b[np.clip(((w+1.4)*90).astype(int),0,255)]
    end=.92+.10*br;a=np.clip((end-np.abs(u))*L/1.6,0,1)*np.clip((1-np.abs(w)+.06*br)*R/1.1,0,1)*np.clip(1-.30*np.clip(br*.7+u*1.3-.2,0,1),0,1);H=a*(.5+.28*br+.5*np.exp(-((np.abs(w)-.82)/.16)**2));return a.astype(np.float32),H.astype(np.float32),s
def paint(src,seed):
    r=np.random.default_rng(seed);C=G(src,30).copy();H=np.zeros((N,N),np.float32);g=src.mean(2)
    for R,step,thr,jit in((34,26,0,.05),(15,12,.018,.06),(7,6,.03,.055),(3.4,3.4,.045,.05)):
        T=G(src,R*.42);l=ni.gaussian_filter(g,R*.35,mode='wrap');gx=ni.sobel(l,1,mode='wrap');gy=ni.sobel(l,0,mode='wrap');q=max(2,R*.8);xx,yy,xy=[ni.gaussian_filter(a,q,mode='wrap') for a in(gx*gx,gy*gy,gx*gy)];th=.5*np.arctan2(2*xy,xx-yy)+math.pi/2
        D=np.abs(T-C).mean(2);B={}
        n=int(N/step);P=[(int((i+r.random())*N/n)%N,int((j+r.random())*N/n)%N) for i in range(n) for j in range(n)];r.shuffle(P)
        for y,x in P:
            if D[y,x]<thr:continue
            a=int(round((th[y,x]+r.normal(0,.12))/math.pi*24))%24;k=(a,int(r.integers(6)))
            if k not in B:B[k]=brush(R,a*math.pi/24,k[1]*7+3)
            al,hh,s=B[k];col=T[y,x]*(1+r.normal(0,jit))+r.normal(0,jit*.10,3)
            if s<=y<N-s-1 and s<=x<N-s-1:ix=np.s_[y-s:y+s+1,x-s:x+s+1]
            else:ix=np.ix_(np.arange(y-s,y+s+1)%N,np.arange(x-s,x+s+1)%N)
            A=al*.94;C[ix]=C[ix]*(1-A[...,None])+col*A[...,None];H[ix]=H[ix]*(1-A)+hh
    return np.clip(C,0,1),H
if __name__=='__main__':
    for i,k in enumerate(S):
        if len(sys.argv)>1 and k not in sys.argv[1:]:continue
        s,h,rel=S[k]();h=(h-h.mean())/max(h.std(),.02)*.16;C,H=paint(s.astype(np.float32),i);z=ni.gaussian_filter(h,1.2,mode='wrap')*rel+H*.10
        gx=(np.roll(z,-1,1)-np.roll(z,1,1))*3.2;gy=(np.roll(z,-1,0)-np.roll(z,1,0))*3.2;n=np.stack([-gx,-gy,np.ones_like(gx)],2);n/=np.linalg.norm(n,axis=2,keepdims=True)
        im=Image.fromarray((C*255+.5).astype(np.uint8));im.save(f'p{i:02d}.jpg',quality=86);b=np.stack([n[...,0]*.5+.5,n[...,1]*.5+.5,np.clip(.5+.28*ni.gaussian_filter(h,1.5,mode='wrap')/.16,0,1)],2);Image.fromarray((b*255+.5).astype(np.uint8)).save(f'n{i:02d}.jpg',quality=88,subsampling=0);print(k,flush=True)
