"""Who lives where: picks the few houses worth visiting out of every house on the map, by where each one stands.
   python3 chosen.py plan.json            adds "helpers" to the plan
The fisher is nearest the sea, the mage farthest out under the mountain, the healer by the wood, the teacher in the longest house."""
import json,sys,math
P=sys.argv[1];d=json.load(open(P));H=d['homes'];T=d['trees'];c0,s0=.949,.316
E=lambda x,y:(x*c0-y*s0,x*s0+y*c0)      # the room's axes to east and north
pts=[E(h[0],h[1]) for h in H]
trees=lambda x,y,r:sum(math.hypot(t[0]-x,t[1]-y)<r for t in T)
way=lambda x,y,least:min((math.hypot(w[2][i]-x,w[2][i+1]-y) for w in d['ways'] if w[0]>=least for i in range(0,len(w[2]),2)),default=99)
stream=lambda x,y:min((math.hypot(s[i]-x,s[i+1]-y) for s in d['streams'] for i in range(0,len(s),2)),default=999)
def front(h,k=6.0):      # the ground before the door, and how much of it is free
    q=(h[0]-math.sin(h[2])*(h[4]/2+k),h[1]+math.cos(h[2])*(h[4]/2+k));return q
def clear(h):
    for k in (3,6,9):
        q=front(h,k)
        for g in H:
            if g is h or abs(g[0]-q[0])>30 or abs(g[1]-q[1])>30:continue
            c,s=math.cos(g[2]),math.sin(g[2]);x,y=q[0]-g[0],q[1]-g[1]
            if abs(x*c+y*s)<g[3]/2+1.5 and abs(-x*s+y*c)<g[4]/2+1.5:return False
    return True
ok=[i for i,h in enumerate(H) if not h[7] and math.hypot(*pts[i])<385 and 45<h[3]*h[4]<230 and h[3]>4.6 and clear(h)]
lone=lambda i:min(math.hypot(H[i][0]-g[0],H[i][1]-g[1]) for j,g in enumerate(H) if j!=i)
ROLES=[      # role, what makes a house right for it (higher is better), what is said of them
 ('The Mage',   lambda i:pts[i][1]+3*min(lone(i),30),                 'The lamp is lit all day. No one has seen it filled.'),
 ('The Fisher', lambda i:-pts[i][1],                                  'Knows where the water ends. Will not say how.'),
 ('The Teacher',lambda i:H[i][3]*H[i][4]-0.15*math.hypot(*pts[i]),    'Asks one question. You may be a year answering it.'),
 ('The Healer', lambda i:min(trees(H[i][0],H[i][1],45),40)-0.05*math.hypot(*pts[i]),'Gathers before sunrise, and never from the same place twice.'),
 ('The Weaver', lambda i:-stream(H[i][0],H[i][1]),                    'The pattern on the loom is a map of somewhere.'),
 ('The Smith',  lambda i:-way(H[i][0],H[i][1],6)*2-0.05*math.hypot(*pts[i]),'Can mend anything once.'),
 ('The Baker',  lambda i:-math.hypot(*pts[i]),                        'First smoke of the morning. Hears everything.'),
 ('The Herder', lambda i:abs(pts[i][0])-0.4*trees(H[i][0],H[i][1],40),'Has walked farther up the mountain than anyone living.'),
]
got=[]
for role,score,line in ROLES:
    far=150
    while far>30:
        c=[i for i in ok if all(math.hypot(pts[i][0]-pts[j][0],pts[i][1]-pts[j][1])>far for j,_,_ in got) and math.hypot(*pts[i])>105]
        if c:break
        far-=20
    i=max(c,key=score);got.append((i,role,line))
d['helpers']=[dict(home=i,role=r,line=l) for i,r,l in got];json.dump(d,open(P,'w'),separators=(',',':'))
for i,r,_ in got:print(r,[round(v) for v in pts[i]],'%.0f x %.0f m'%(H[i][3],H[i][4]))
