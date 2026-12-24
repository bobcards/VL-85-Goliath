# Cuts the hull into the aircraft's parts and writes hull.bin + paint.jpg for the mod.
import sys,struct,pickle,numpy as np
from collections import Counter
sys.path.insert(0,sys.argv[1]); import hull,detail
pk,out=sys.argv[2:4]
D=np.pi/180; SW=hull.TS
# swatches in an unused corner of the paint: (u,v) for inside, floor, metal
DARK,FLOOR,METAL=(.004,.755),(.012,.755),(.020,.755)
KEEP={}
P={}   # part -> list of (v,n,uv,t)
def put(name,v,T,uv,ref=None,n=None):
    v=np.asarray(v,float); T=np.asarray(T); 
    if n is None: n=hull.soft_normals(v,T)
    # Unity: a triangle faces the side its numeric cross product points to
    f=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]); s=np.sum(f*n[T].mean(1),1); T=np.where(s[:,None]<0,T[:,::-1],T)
    uv=np.broadcast_to(np.array(uv,float),(len(v),2)); used=np.unique(T); m=np.full(len(v),-1); m[used]=np.arange(len(used)); P.setdefault(name,[]).append((v[used],n[used],uv[used],m[T])); KEEP.setdefault(name,[]).append(put.kind)
put.kind='skin'
def outward(v,T,c=None):
    n=hull.soft_normals(v,T); c=v.mean(0) if c is None else c; 
    return n if np.sum(n*(v-c))>0 else -n
def solid(name,mesh,uv,axis=False):
    v,T=mesh; 
    n=hull.soft_normals(v,T); f=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]); vol=np.sum(v[T[:,0]]*f)   # signed volume decides which way is out
    put(name,v,T,uv,n=n if vol>0 else -n)
def F(p):
    p=np.array(p,float); t=np.clip((p[:,2]-6)/4.4,0,1); t=1-(t*t*(3-2*t)); q=p.copy(); q[:,0]+=np.sign(p[:,0])*np.minimum(abs(p[:,0])/1.7,1)*.5*t; q[:,1]+=np.clip((p[:,1]+2.6)/1.7,0,1)*.5*t; q[:,2]+=np.clip(p[:,2],-2.9,3.3)*4/6.2; return q
sk=[(F(v),T) for r_,p,v,T,o in pickle.load(open(pk,'rb')) if p.endswith('/cockpit')][0]
# ---- body
CUT=[-15.0,-13.3,-7.9,-5.9,5.2,9.9]
z=np.r_[np.linspace(-16.5,-13,16),np.linspace(-13,14.35,72)]; z=np.array([q for q in z if q<9.9 and min(abs(q-c) for c in CUT)>.12]+CUT); z.sort()
def shell(off):
    p=hull.body_at(z); return np.stack([np.c_[hull.ring(max(p['w'][i]-off,.05),p['t'][i]-off,p['b'][i]+off,p['nt'][i],p['nb'][i],72),np.full(72,q)] for i,q in enumerate(z)])
O=np.concatenate([shell(0)]*1,0); O=np.concatenate([O,O[:,:1]],1); I=shell(.09); I=np.concatenate([I,I[:,:1]],1); R=len(z)
def field(G):
    v,T=hull.grid(G,closed=False); n=hull.soft_normals(v,T).reshape(G.shape); n[:,0]+=n[:,-1]; n[:,0]/=np.linalg.norm(n[:,0],axis=1,keepdims=True); n[:,-1]=n[:,0]
    c=G.mean(1,keepdims=True); return n if np.sum(n*(G-c)*[1,1,0])>0 else -n
NO,NI=field(O),-field(I)
UV=np.stack([np.c_[np.full(73,(q-hull.ZA)/(hull.ZB-hull.ZA)),np.arange(73)/72*.75] for q in z])
row=lambda q:int(np.argmin(abs(z-q)))
def panel(name,z0,z1,c0,c1,inner=True):
    a,b=row(z0),row(z1)+1; s=np.s_[a:b,c0:c1+1]; v,T=hull.grid(O[s],closed=False); put(name,v,T,UV[s].reshape(-1,2),n=NO[s].reshape(-1,3))
    if inner:
        v2,T2=hull.grid(I[s],closed=False); put(name,v2,T2,DARK,n=NI[s].reshape(-1,3))
        for e in((np.s_[a,c0:c1+1]),(np.s_[b-1,c0:c1+1]),(np.s_[a:b,c0]),(np.s_[a:b,c1])):   # close the thin edge
            q=np.stack([O[e]*.9+I[e]*.1,I[e]]); v3,T3=hull.grid(q,closed=False); out=(q.reshape(-1,3).mean(0)-O[s].reshape(-1,3).mean(0)); n3=np.cross(q[0,1]-q[0,0],q[1,0]-q[0,0]); n3/=np.linalg.norm(n3)+1e-9; n3*=np.sign(n3@out) or 1
            put(name,v3,T3,DARK,n=np.broadcast_to(n3,v3.shape))
PANELS=[]
def around(name,z0,z1,which):
    PANELS.extend((name,z0,z1,a,b) for a,b in {'belly':((0,9),(63,72)),'roof':((27,45),),'R':((9,27),),'L':((45,63),)}[which])
    if which=='belly': panel(name,z0,z1,0,9); panel(name,z0,z1,63,72)
    if which=='roof': panel(name,z0,z1,27,45)
    if which=='R': panel(name,z0,z1,9,27)
    if which=='L': panel(name,z0,z1,45,63)
B0=z[0]
around('ramp',-13.3,-7.9,'belly'); around('ramp_upper',-15,-13.3,'belly')
for w in('belly','roof','R','L'): around('tail',B0,-15,w)
around('tail',-15,-13.3,'roof'); around('wall_RL',-15,-5.9,'L'); around('wall_RR',-15,-5.9,'R'); around('gearbox_R',-13.3,-5.9,'roof')
around('floor',-7.9,5.2,'belly'); around('ROOT',-5.9,5.2,'roof'); around('wall_L',-5.9,5.2,'L'); around('wall_R',-5.9,5.2,'R')
around('gearbox_F',5.2,9.9,'roof')
for w in('belly','R','L'): around('floor _F',5.2,9.9,w)
G,ANG,ZE=hull.front(sk,O[-1]); K=G.shape[1]-1; Fv,Ft=hull.grid(G[:-1],closed=False); Fn=hull.soft_normals(Fv,Ft).reshape(G[:-1].shape); Fn=np.concatenate([Fn,Fn[-1:]]); Fn[:,0]+=Fn[:,-1]; Fn[:,-1]=Fn[:,0]; Fn/=np.linalg.norm(Fn,axis=2,keepdims=True)
Fn*=np.sign(np.sum(Fn*(G-G.mean(1,keepdims=True))*[1,1,0])); Fn[0]=np.stack([np.interp(np.arange(K+1)/K*72,np.arange(73),NO[-1][:,k]) for k in range(3)],1); FU=np.stack([(G[...,2]-hull.ZA)/(hull.ZB-hull.ZA),np.broadcast_to(np.arange(K+1)/K*.75,G.shape[:2])],2)
off=np.linspace(.09,.015,len(G))[:,None,None]; GI=G-Fn*off
for nm,c0,c1 in(('floor_FF',0,27*4),('floor_FF',45*4,72*4),('roof_F',27*4,45*4)):
    s_=np.s_[:,c0:c1+1]; v,T=hull.grid(G[s_],closed=False); put(nm,v,T,FU[s_].reshape(-1,2),n=Fn[s_].reshape(-1,3)); t_=(s_[0],s_[1]); gi,fi=GI[:-1][t_],Fn[:-1][t_]; v,T=hull.grid(gi,closed=False); put(nm,v,T,DARK,n=-fi.reshape(-1,3))
FT=Fv[Ft]
def roof_at(x,zz):
    """Height of the new front's top skin."""
    A,B,C_=FT[:,0],FT[:,1],FT[:,2]; dn=(B[:,2]-C_[:,2])*(A[:,0]-C_[:,0])+(C_[:,0]-B[:,0])*(A[:,2]-C_[:,2]); dn=np.where(abs(dn)<1e-9,1e-9,dn)
    u=((B[:,2]-C_[:,2])*(x-C_[:,0])+(C_[:,0]-B[:,0])*(zz-C_[:,2]))/dn; w=((C_[:,2]-A[:,2])*(x-C_[:,0])+(A[:,0]-C_[:,0])*(zz-C_[:,2]))/dn; k=(u>=-1e-6)&(w>=-1e-6)&(u+w<=1+1e-6); return (u*A[:,1]+w*B[:,1]+(1-u-w)*C_[:,1])[k].max() if k.any() else -9
# tail end cap
r=O[0,:72]; v=np.r_[r,[[0,0,-16.62]]]; T=[(72,j,(j+1)%72) for j in range(72)]; put('tail',v,T,np.r_[UV[0,:72],[[.002,.375]]],n=np.r_[NO[0,:72]*.5+[0,0,-.8],[[0,0,-1]]])
# bay floor and the wall behind the crew
def plate(name,x,y,z0,z1,uv):
    v=np.array([(-x,y,z0),(x,y,z0),(x,y,z1),(-x,y,z1)],float); put(name,v,[(0,1,2),(0,2,3)],uv,n=np.tile([0,1.,0],(4,1)))
plate('floor',2.42,-4.2,-7.85,5.2,FLOOR); plate('floor _F',2.42,-4.2,5.2,9.0,FLOOR)
i=row(9.0); r=I[i,:72].copy(); r[:,2]=9.0; c=r.mean(0); put('floor _F',np.r_[r,[c]],[(72,j,(j+1)%72) for j in range(72)],DARK,n=np.tile([0,0,-1.],(73,1)))
# ---- everything else, straight from the model
M=hull.parts(); plain=(.0286,.40)
FOOT={}
for k in('tower_F','tower_R'):    # stop at the roof skin
    v=M[k][0]; q=hull.body_at(v[:,2]); c=np.clip(abs(v[:,0])/q['w'],0,.97); top=(q['t']+q['b'])/2+(q['t']-q['b'])/2*(1-c**q['nt'])**(1/q['nt']); top=np.array([roof_at(p_[0],p_[2]) if p_[2]>9.95 else t_ for p_,t_ in zip(v,top)]); rw=v.reshape(-1,48,3); tp=top.reshape(-1,48); foot=[]
    for j in range(48):      # where each side of the tower meets the roof: a bolted angle goes along that line
        i=int(np.argmax(rw[:22,j,1]>tp[:22,j])); a_,b_=rw[max(i-1,0),j],rw[i,j]; da,db=a_[1]-tp[max(i-1,0),j],b_[1]-tp[i,j]; foot.append(a_+(b_-a_)*np.clip(-da/(db-da+1e-9),0,1))
    FOOT[k]=np.array(foot); v[:,1]=np.where(v[:,1]<=top,top-.03,v[:,1])
RAMPX=max(abs(q[0][:,0]).max() for q in P['ramp'])+.05
for k in M:                       # stop at the side skin
    if k[:3]=='stu': v=M[k][0]; v[:,0]=np.where(v[:,0]>0,1,-1)*np.maximum(abs(v[:,0]),2.56)
    if k[:3]=='pod':              # the inner side follows the body's own curve, a hand's width inside it, so no gap can show
        v=M[k][0]; q=hull.body_at(v[:,2]); m_=(q['t']+q['b'])/2; h_=(q['t']-q['b'])/2; c=np.clip(abs(v[:,1]-m_)/h_,0,.995); lim=q['w']*(1-c**q['nb'])**(1/q['nb'])-.09
        g_=np.clip((-7.25-v[:,2])/.35,0,1); lim=np.maximum(lim,RAMPX*g_*g_*(3-2*g_))      # behind the wheels the pods stay clear of the ramp's path
        v[:,0]=(1 if k[-1]=='R' else -1)*np.maximum(abs(v[:,0]),lim)
solid('gearbox_F',M['tower_F'],hull.side_uv(M['tower_F'][0])); solid('gearbox_R',M['tower_R'],hull.side_uv(M['tower_R'][0]))
def split(name0,name1,mesh,zc,uv):
    v,T=mesh; n=hull.soft_normals(v,T); f=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]); n=n if np.sum(v[T[:,0]]*f)>0 else -n; k=v[T][:,:,2].mean(1)<zc
    put(name0,v,T[k],uv,n=n); put(name1,v,T[~k],uv,n=n)
for s in 'LR':
    split('sponson_'+s,'cheek_'+s,M['pod_'+s],3.3,hull.side_uv(M['pod_'+s][0]))
    v=M['stub_'+s][0]; solid('wing1_F'+s,M['stub_'+s],detail.wing_uv(v,2.4,.2)); solid('wing1_F'+s,M['pylonA_'+s],METAL); solid('wing1_F'+s,M['pylonB_'+s],METAL)
    v=M['jetmount_'+s][0]; solid('wing1_R'+s,M['jetmount_'+s],detail.wing_uv(v,.9,-12.1))
detail.build(globals()|{'P':P,'KEEP':KEEP,'roof_at':roof_at})
# the ramp swung through its whole travel, against both pods and everything in them
def ramp_clear():
    h=np.array([-4.36,-7.9]); r=np.concatenate([q[0] for q in P['ramp']]); wide=abs(r[:,0]).max(); worst=9
    d=r[:,1:]-h; reach=np.hypot(d[:,0],d[:,1]).max(); a0=np.arctan2(d[:,0].max(),-d[:,1].min())
    for s in'LR':
        v=np.concatenate([q[0] for q in P['sponson_'+s]]); e=v[:,1:]-h; w=np.arctan2(e[:,0],-e[:,1]); k=(e[:,1]<-.02)&(np.hypot(e[:,0],e[:,1])<reach)&(w<a0+.1)&(w>np.radians(-50)); worst=min(worst,abs(v[k,0]).min() if k.any() else 9)
    return wide,worst
w_,n_=ramp_clear(); print(f'RAMP half width {w_:.2f} m, nearest pod part in its path {n_:.2f} m from the middle:','clear' if n_>w_+.02 else 'CLASH')
# ---- simple shapes for hits and collisions (points only, the game wraps them)
C={}
for n,k in(('gearbox_F','tower_F'),('gearbox_R','tower_R')): v=M[k][0].reshape(-1,48,3); C[n]=v[[2,8,21]][:,::6].reshape(-1,3)
for s,g in(('L',-1),('R',1)):
    v=M['pod_'+s][0].reshape(-1,40,3)[:,::4]; zz=v[:,0,2]
    for n,a,b in(('sponson_',-9.9,3.3),('cheek_',3.3,11)):
        w=v[(zz>=a)&(zz<=b)]; w=w[np.unique(np.linspace(0,len(w)-1,7).astype(int))].reshape(-1,3).copy(); w[:,0]=g*np.maximum(abs(w[:,0]),2.66); C[n+s]=w
    v=M['stub_'+s][0].reshape(-1,32,3); w=v[[0,7]][:,::4].reshape(-1,3).copy(); w[:,0]=g*np.maximum(abs(w[:,0]),2.7); C['wing1_F'+s]=w
    v=M['jetmount_'+s][0].reshape(-1,32,3); w=v[[0,7]][:,::4].reshape(-1,3).copy(); w[:,0]=g*np.maximum(abs(w[:,0]),1.9); C['wing1_R'+s]=w
zs=np.linspace(-16.5,14.35,60); prof=hull.body_at(zs)
for i_,q_ in enumerate(zs):
    if q_>11.3: k_=Fv[abs(Fv[:,2]-q_)<.16]; prof['w'][i_],prof['t'][i_],prof['b'][i_]=abs(k_[:,0]).max(),k_[:,1].max(),k_[:,1].min()
import torn; TORN=torn.build(P,KEEP)
import gzip
with gzip.open(out+'/hull.bin','wb',6) as f:
    st=lambda s:f.write(struct.pack('<i',len(s))+s.encode())
    def parts(P):
      f.write(struct.pack('<i',len(P)))
      for n,l in P.items():
        o=0; V=[];N=[];U=[];T=[]
        kk=KEEP[n] if P is not TORN else ['skin']*len(l); order=sorted(range(len(l)),key=lambda q:kk[q]=='works'); l=[l[q] for q in order]; far=sum(np.size(l[i][3]) for i,q in enumerate(order) if kk[q]!='works')      # machinery last, so the far-away version can leave it out
        for v,nn,uv,t in l: V.append(v);N.append(nn);U.append(uv);T.append(t+o);o+=len(v)
        V,N,U,T=map(np.concatenate,(V,N,U,T)); N=N/np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-9); U=np.c_[U[:,0],1-U[:,1]]; assert np.isfinite(V).all() and np.isfinite(N).all() and T.max()<65000
        st(n); f.write(struct.pack('<iii',len(V),T.size,far)); f.write(np.c_[V,N,U].astype('<f4').tobytes()); f.write(T.astype('<i4').tobytes()); print(n,len(V),len(T),V.min(0).round(1),V.max(0).round(1))
    parts(P)
    f.write(struct.pack('<i',len(C)))
    for n,v in C.items(): st(n); f.write(struct.pack('<i',len(v))); f.write(v.astype('<f4').tobytes())
    f.write(struct.pack('<i',len(zs))); f.write(np.c_[zs,prof['w'],prof['t'],prof['b']].astype('<f4').tobytes())
    f.write(struct.pack('<i',len(ANG))); f.write(np.c_[ANG,np.arange(len(ANG))/K*.75,ZE].astype('<f4').tobytes())   # angle -> paint, for the cockpit
    parts(TORN)
pickle.dump((P,ANG,K,ZE),open(pk.replace('parts','final'),'wb')); pickle.dump((TORN,KEEP),open(pk.replace('parts','torn'),'wb'))
im=hull.paint(); a=np.asarray(im).astype(float)
a=np.clip(a/128*205,0,255)     # bright grey: the faction colour is multiplied in by the game
y=int(.75*SW); 
for (uu,vv),c in((DARK,100),(FLOOR,52),(METAL,95))+tuple(zip((detail.PRIMER,detail.BARE,detail.WEB,detail.BLACK,detail.PIPE,detail.TANK,detail.HOT),detail.COL)): x=int(uu*SW); a[y:y+60,x-15:x+17]=c
from PIL import Image
Image.fromarray(a.astype('u1')).save(out+'/paint.jpg',quality=90)

def mirror_check():
    """Every part against its opposite number: how far the shape and the paint differ from a true mirror image."""
    def close(w,q,k):
        """Closest k points of w for each q, looking only at points within reach along the length."""
        o=np.argsort(w[:,2]); ws=w[o]; D_=np.full((len(q),k),9.); I_=np.zeros((len(q),k),int); so=np.argsort(q[:,2])
        for c in np.array_split(so,max(1,len(q)//400)):
            a,b=np.searchsorted(ws[:,2],[q[c,2].min()-.06,q[c,2].max()+.06])
            if b<=a: continue
            d=np.linalg.norm(q[c][:,None]-ws[a:b][None],axis=2); j=np.argsort(d,1)[:,:k]; m=j.shape[1]; D_[c,:m]=np.take_along_axis(d,j,1); I_[c,:m]=o[a+j]
        return D_,I_
    A={n:(np.concatenate([q[0] for q in l]),np.concatenate([q[2] for q in l])) for n,l in P.items()}; swap=lambda n:n[:-1]+{'L':'R','R':'L'}[n[-1]] if n[:-1]+{'L':'R','R':'L'}.get(n[-1],'?') in A and n not in('gearbox_R','cap_R') else {'gearDoor_RL':'gearDoor_RR','gearDoor_RLL':'gearDoor_RRR','gearDoor_FL':'gearDoor_FR','gearDoor_FLL':'gearDoor_FRR','gearDoor_RR':'gearDoor_RL','gearDoor_RRR':'gearDoor_RLL','gearDoor_FR':'gearDoor_FL','gearDoor_FRR':'gearDoor_FLL'}.get(n,n)
    for n,(v,u) in A.items():
        m=swap(n); w,t=A[m]; d,i=close(w,v*[-1,1,1],min(8,len(w))); near=d<d[:,:1]+1e-4
        e=np.minimum(abs(t[i]-u[:,None]).max(2),abs(t[i]-np.c_[u[:,0],.75-u[:,1]][:,None]).max(2)); e=np.where(near,e,9).min(1)
        print('MIRROR %-13s vs %-13s shape off >2cm: %5.1f%%  paint off: %5.1f%%'%(n,m,(d[:,0]>.02).mean()*100,((e>.004)&(d[:,0]<.02)).mean()*100))
mirror_check()
c_=detail.crossings(); print('joints',len(detail.LINES),'crossings',len(c_),c_[:6])
hull.relief().save(out+'/relief.png')
