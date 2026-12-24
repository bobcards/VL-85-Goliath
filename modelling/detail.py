# Armour plates, doors, spine and the inside structure that shows when the aircraft breaks up.
import numpy as np, hull
R=np.random.default_rng(12)
WIN=[-5.2,-3.7,-2.2,-.7]; DOOR=(10.75,12.0,-3.4,-1.1)
SW=lambda i:(.030+.008*i,.755)
PRIMER,BARE,WEB,BLACK,PIPE,TANK,HOT=map(SW,range(7)); COL=((150,160,128),(168,170,166),(120,52,40),(26,27,28),(150,140,70),(112,100,78),(128,96,74))
# plates: part, z0, z1, y0, y1 (one side; mirrored)
WING=(3632,3790,4072,4080)      # the wings' own skin, same one for both sides, top and bottom
def wing_uv(v,x0,z0): return np.c_[(WING[0]+np.clip((abs(v[:,0])-x0)/4.4,0,1)*(WING[2]-WING[0]))/hull.TS,(WING[1]+np.clip((v[:,2]-z0)/4.0,0,1)*(WING[3]-WING[1]))/hull.TS]
BAND=[-4.3,-3.0,-1.92,-.95,.1]      # heights of the long joints, measured at mid body; armour fills a band and never crosses one
SECT=[(-16.7,-15,-.14),(-15,-13.3,0),(-13.3,-5.9,-.14),(-5.9,5.2,0),(5.2,9.9,-.14),(9.9,14.2,0),(14.2,18.3,-.14)]   # body sections; the long joints step up or down at each section, so four sheets never meet at a point
SH=lambda z:next(q[2] for q in SECT if z<=q[1])
F0=lambda y:hull.frac(0,y)
LOW=(-2.94,-1.98); MID=(-1.86,-1.01)
PL=[('wall',a,b,*LOW) for a,b in((-5.72,-3.6),(-3.5,-1.4),(-1.3,.8),(.9,3.0),(3.1,5.06))]+[('floor _F',5.36,7.45,*LOW),('floor _F',7.55,9.75,*LOW)]
PL+=[('wallR',a,b,*MID) for a,b in((-7.95,-6.1),(-9.95,-8.05),(-11.95,-10.05))]+[('floor_FF',a,b,*c) for a,b in((12.32,13.08),(13.17,13.93)) for c in(LOW,MID)]
HATCH=[(-7.0,.46),(-3.0,.46),(2.5,.46),(8.1,.46)]      # service hatches: middle, half length
WIDE=(3632,3090,4072,3290); SQR=(3632,3310,3932,3610); HAT=(3632,3630,3832,3770)   # clean plate faces in an unused corner of the paint
def build(E):
    put,P,G,Fn,K=E['put'],E['P'],E['G'],E['Fn'],E['K']; around=E['PANELS']; hb=lambda f:np.interp(f*K,np.arange(K+1),np.arange(K+1))
    def S(z,f,off):
        """Point on the skin at z and fraction f round the body, moved in (+) or out (-) by off; and the outward direction."""
        f=f%1
        if z<=9.9:
            r=hull.ring(*[float(q[0]) for q in hull.body_at([z]).values()],288); t=np.roll(r,-1,0)-np.roll(r,1,0); n=np.c_[t[:,1],-t[:,0]]; n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-9
            if np.sum(n*(r-r.mean(0)))<0: n=-n
            j=f*288; i=int(j); w=j-i; p=np.r_[r[i%288]*(1-w)+r[(i+1)%288]*w,z]; m=np.r_[n[i%288]*(1-w)+n[(i+1)%288]*w,0]
        else:
            j=f*K; i=min(int(j),K-1); w=j-i; g=G[:-1,i]*(1-w)+G[:-1,i+1]*w; q=Fn[:-1,i]*(1-w)+Fn[:-1,i+1]*w; p=np.array([np.interp(z,g[:,2],g[:,k]) for k in range(3)]); m=np.array([np.interp(z,g[:,2],q[:,k]) for k in range(3)])
        m=m/np.linalg.norm(m); return p-m*off,m
    def facets(name,quads,uv):
        for q in quads:
            q=np.asarray(q,float); n=np.cross(q[1]-q[0],q[2]-q[0]); l=np.linalg.norm(n)
            if l<1e-9: continue
            put(name,q,[(0,1,2),(0,2,3)],uv,n=np.tile(n/l,(4,1)))
    def slab(name,zs,fs,o0,o1,uv,bevel=0.,bodyuv=False,under=False):
        """A patch of thickness o0..o1 (measured inward) following the skin."""
        A=[[S(z,f,o0) for f in fs] for z in zs]; B=np.array([[S(z,f,o1)[0] for f in fs] for z in zs]); N=np.array([[a[1] for a in r] for r in A]); A=np.array([[a[0] for a in r] for r in A]); s=np.sign(o1-o0)   # A is the face away from B
        N=N*s; H,W_=len(zs),len(fs); uu=np.array([[((z-hull.ZA)/(hull.ZB-hull.ZA),(f%1)*.75) for f in fs] for z in zs]) if bodyuv else None
        v,T=hull.grid(A,closed=False); put(name,v,T,uu.reshape(-1,2) if bodyuv else uv,n=N.reshape(-1,3))
        if under: v,T=hull.grid(B,closed=False); put(name,v,T,uv,n=-N.reshape(-1,3))
        c=A.reshape(-1,3).mean(0)
        for e in(np.s_[0,:],np.s_[-1,:],np.s_[:,0],np.s_[:,-1]):
            a,b=A[e],B[e]; u_=uu[e] if bodyuv else None
            for i in range(len(a)-1):
                q=np.array([a[i],a[i+1],b[i+1],b[i]]); n=np.cross(q[1]-q[0],q[3]-q[0]); l=np.linalg.norm(n)
                if l<1e-9: continue
                n/=l; n*=np.sign(n@(q.mean(0)-c)) or 1; put(name,q,[(0,1,2),(0,2,3)],np.array([u_[i],u_[i+1],u_[i+1],u_[i]]) if bodyuv else uv,n=np.tile(n,(4,1)))
    def box(name,c,s,uv):
        c,s=np.array(c,float),np.array(s,float)/2
        for k in range(3):
            for g in(-1,1):
                a,b=(k+1)%3,(k+2)%3; q=[]
                for i,j in((-1,-1),(1,-1),(1,1),(-1,1)): p=c.copy(); p[k]+=g*s[k]; p[a]+=i*s[a]; p[b]+=j*s[b]; q.append(p)
                n=np.zeros(3); n[k]=g; put(name,q,[(0,1,2),(0,2,3)],uv,n=np.tile(n,(4,1)))
    def tube(name,pts,rad,uv,N=14,caps=True):
        pts=np.array(pts,float); rad=np.broadcast_to(rad,len(pts)); d=np.gradient(pts,axis=0); d/=np.linalg.norm(d,axis=1,keepdims=True); u=np.cross(d[0],[0,1,0]); u=np.array([1.,0,0]) if np.linalg.norm(u)<.1 else u/np.linalg.norm(u)
        a=np.linspace(0,2*np.pi,N+1); rows=[];nn=[]
        for p,t,r in zip(pts,d,rad): e=u-t*(u@t); e/=np.linalg.norm(e); w=np.cross(t,e); o=np.cos(a)[:,None]*e+np.sin(a)[:,None]*w; rows.append(p+o*r); nn.append(o)
        v,T=hull.grid(np.stack(rows),closed=False); put(name,v,T,uv,n=np.concatenate(nn))
        if caps:
            for i,s in((0,-1),(-1,1)): put(name,np.r_[rows[i][:-1],[pts[i]]],[(N,j,(j+1)%N) for j in range(N)],uv,n=np.tile(d[i]*s,(N+1,1)))
    fr=hull.frac
    FLATS=[]
    def flat(*a): FLATS.append(a)      # laid down at the end: right side built, left side its mirror image
    def lay_flats():
        ctr=lambda a:a[1].reshape(-1,3).mean(0); right=[a for a in FLATS if ctr(a)[0]>=-.1]; left=[a for a in FLATS if ctr(a)[0]<-.1]
        for a in right: flat_(False,a[0],*a[1:])
        for a in left:
            d=[np.linalg.norm(ctr(r)*[-1,1,1]-ctr(a)) for r in right]; i=int(np.argmin(d)); assert d[i]<.25,(a[0],ctr(a),d[i]); flat_(True,a[0],*right[i][1:])
        print('plates',len(right),'right',len(left),'left')
    def flat_(mir,name,A,N,rect=None,th=.04,ch=.03):
        """One flat plate, cut from sheet, laid over a patch of skin: it touches at the high spot and stands off elsewhere."""
        q=A.reshape(-1,3); c=q.mean(0); _,_,V=np.linalg.svd(q-c); n=V[2]; n=n*(np.sign(n@N.reshape(-1,3).mean(0)) or 1); up=((q-c)@n).max()
        C=[A[0,0],A[0,-1],A[-1,-1],A[-1,0]]; o=[p-n*((p-c)@n)+n*(up+.012) for p in C]; m=np.mean(o,0); top=[p+n*th+(m-p)/np.linalg.norm(m-p)*ch for p in o]; side=[p+n*(th-.012) for p in o]; base=[a-b*.03 for a,b in zip(C,[N[0,0],N[0,-1],N[-1,-1],N[-1,0]])]
        e1=(A[-1,0]-A[0,0]); e2=(A[0,-1]-A[0,0]); L1,L2=np.linalg.norm(e1),np.linalg.norm(e2); turn=L2>L1*1.25; asp=max(L1,L2)/min(L1,L2); rc=rect or (WIDE if asp>1.55 else SQR)
        def uvf(Q):
            d=Q-A[0,0]; p,q=np.clip(d@e1/L1**2,0,1),np.clip(d@e2/L2**2,0,1); p,q=(q,p) if turn else (p,q); return np.c_[(rc[0]+p*(rc[2]-rc[0]))/hull.TS,(rc[1]+q*(rc[3]-rc[1]))/hull.TS]
        def face(Q,ref):
            Q=np.array(Q); k=np.cross(Q[1]-Q[0],Q[2]-Q[0]); k/=np.linalg.norm(k)+1e-9; k*=np.sign(k@ref) or 1; sx=np.array([-1.,1,1]) if mir else np.ones(3); put(name,Q*sx,[(0,2,1),(0,3,2)] if mir else [(0,1,2),(0,2,3)],uvf(Q),n=np.tile(k*sx,(4,1)))
        face(top,n)
        for i in range(4):
            j=(i+1)%4; ref=(o[i]+o[j])/2-m; face([top[i],top[j],side[j],side[i]],ref*.3+n); face([side[i],side[j],base[j],base[i]],ref)
        return n
    def both(f0,f1): return ((f0,f1),(1-f1,1-f0))
    # ---------- outside: bolted armour, door and window frames
    for part,z0,z1,y0,y1 in PL:
        k_=SH((z0+z1)/2); f0,f1=F0(y0+k_),F0(y1+k_)
        for (a,b),s in zip(both(f0,f1),'RL'):
            nm={'wall':'wall_'+s,'wallR':'wall_R'+s}.get(part,part); g=[[S(z,f,0) for f in np.linspace(a,b,5)] for z in np.linspace(z0,z1,5)]; A=np.array([[p[0] for p in q] for q in g]); N=np.array([[p[1] for p in q] for q in g])
            flat(nm,A,N)
    def frame(nm,z0,z1,y0,y1,w,h,uv):
        zc=(z0+z1)/2; f0,f1=fr(zc,y0),fr(zc,y1); df=(f1-f0)*w/(y1-y0)
        for a,b in both(f0,f1):
            n=nm(1 if a<.5 else -1); 
            slab(n,np.linspace(z0-w,z1+w,5),(a-df,a),-h,0,uv); slab(n,np.linspace(z0-w,z1+w,5),(b,b+df),-h,0,uv); slab(n,(z0-w,z0),np.linspace(a,b,9),-h,0,uv); slab(n,(z1,z1+w),np.linspace(a,b,9),-h,0,uv)
    FR=E['METAL']; DOORP=((HAT[0]+100)/hull.TS,(HAT[1]+70)/hull.TS); YELL=PIPE
    for z in WIN: frame(lambda s,z=z:('wall_'+('R' if s>0 else 'L')) if z<5 else 'floor _F',z-.24,z+.24,-1.70,-1.18,.055,.03,FR)
    frame(lambda s:'floor_FF',*DOOR,.05,.028,FR)
    for g in(-1,1):
        for y,o in((-2.95,.05),(-1.7,.06)): p,m=S(11.95,fr(11.4,y) if g>0 else 1-fr(11.4,y),-o); box('floor_FF',p,(.07,.2,.09),BLACK)      # hinges
        p,m=S(11.38,fr(11.4,-3.6) if g>0 else 1-fr(11.4,-3.6),-.14); box('floor_FF',p,(.36,.05,.8),BLACK)                                  # boarding step
        p,m=S(10.88,fr(11.4,-2.3) if g>0 else 1-fr(11.4,-2.3),-.05); box('floor_FF',p,(.05,.06,.18),BLACK)                                    # handle
    def patch(z0,z1,f0,f1): g=[[S(z,f,0) for f in np.linspace(f0,f1,4)] for z in np.linspace(z0,z1,4)]; return np.array([[p[0] for p in q] for q in g]),np.array([[p[1] for p in q] for q in g])
    def owner(z,s): return 'wall_R'+s if z<-5.9 else 'wall_'+s if z<5.2 else 'floor _F' if z<9.9 else 'floor_FF'
    def bar(nm,p,q,h,rad,uv):      # handle: two feet and a rail, h = outward offset
        tube(nm,[p,p+h,q+h,q],rad,uv,8)
    for s,g in(('R',1),('L',-1)):
        sd=(lambda f:f) if g>0 else (lambda f:1-f)
        for z,hl in HATCH:         # hatches with hinges and quarter-turn latches
            a,b=sorted((sd(F0(-.78+SH(z))),sd(F0(-.22+SH(z))))); A,N=patch(z-hl,z+hl,a,b); flat(owner(z,s),A,N,HAT,.016,.01)
            for dz in(-.25,.25): p,m=S(z+dz,sd(F0(-.2+SH(z))),-.03); tube(owner(z,s),[p-[0,0,.07],p+[0,0,.07]],.018,BLACK,8)
        for z,y0,y1 in((10.62,-2.6,-1.9),(12.13,-2.6,-1.9)):      # grab rails either side of the crew door
            p,m=S(z,sd(fr(11.4,y0)),0); q,_=S(z,sd(fr(11.4,y1)),0); bar('floor_FF',p,q,m*.09,.017,YELL)
        for i,y in enumerate((-2.0,-1.45,-.9,-.35,.2)):           # climbing rungs up to the roof walkway
            p,m=S(9.62,sd(F0(y)),0); q,_=S(9.88,sd(F0(y)),0); bar('floor _F',p,q,m*.075,.014,BLACK)
        for z in(-4.4,-.4,4.35): p,m=S(z,sd(F0(-2.98)),-.02); box(owner(z,s),p,(.16,.10,.30),FR); tube(owner(z,s),[p+[g*.06,-.03,-.09],p+[g*.06,-.03,.09]],.03,BLACK,8)       # pod attachment lugs
        for z in(6.1,9.3): 
            p,m=S(z,sd(F0(-4.1)),-.02); tube(owner(z,s),[p,p+m*.05],[.055,.055],BLACK,12)                                 # tie-down points
        for z,r_ in((6.3,.13),(-1.9,.13)): tube(('cheek_' if z>3.3 else 'sponson_')+s,[(g*3.3,-3.08,z),(g*3.3,-2.985,z)],r_,FR,18); box(('cheek_' if z>3.3 else 'sponson_')+s,(g*3.3,-2.975,z),(.2,.02,.035),BLACK)  # fuel fillers on top of the pods
        tube('wing1_F'+s,[(g*2.5,-2.55,2.1),(g*4.05,-1.62,2.05)],.055,BARE,10); tube('wing1_F'+s,[(g*2.5,-2.55,2.1),(g*2.75,-2.4,2.1)],.09,BLACK,10)                              # brace under the stub wing
        for z in(.9,3.4): box('wing1_F'+s,(g*2.72,-1.05,z),(.34,.05,.34),FR); [box('wing1_F'+s,(g*2.72+dx,-1.02,z+dz),(.04,.03,.04),BLACK) for dx in(-.1,.1) for dz in(-.1,.1)]  # wing root fittings
    # rescue hoist over the right-hand door
    p,m=S(11.38,fr(11.4,-.62),-.02); tube('floor_FF',[p,p+m*.62+[0,.12,0]],.06,FR,12); tube('floor_FF',[p+[0,-.38,0],p+m*.5+[0,.06,0]],.035,BARE,8); h_=p+m*.62+[0,.10,0]; tube('floor_FF',[h_-[0,0,.24],h_+[0,0,.24]],.12,BLACK,16); tube('floor_FF',[h_-[0,.1,0],h_-[0,.36,0]],.012,BARE,6); box('floor_FF',h_-[0,.4,0],(.06,.1,.05),YELL)
    # spine: cover over the shaft that ties both rotors together
    def spine(nm,z0,z1,h0=1.,h1=1.):
        x=np.array([-.44,-.40,-.26,.26,.40,.44]); h=np.array([0,.2,.30,.30,.2,0]); rows=[]
        for z,k in zip(np.linspace(z0,z1,6),np.linspace(h0,h1,6)): rows.append(np.c_[x,.77+h*k,np.full(6,z)])
        G_=np.stack(rows)
        for j in range(5): q=G_[:,j:j+2]; v,T=hull.grid(q,closed=False); n=np.array([-(h[j+1]-h[j]),x[j+1]-x[j],0]); put(nm,v,T,np.c_[(v[:,2]-hull.ZA)/(hull.ZB-hull.ZA),.352+.046*(v[:,0]+.44)/.88],n=np.tile(n/np.linalg.norm(n),(len(v),1)))
        for z in np.arange(z0+.5,z1-.2,1.1): box(nm,(0,.99,z),(.62,.17,.05),FR)
    spine('ROOT',-5.6,5.2); spine('gearbox_F',5.2,7.2)
    # engine armour, exhausts and intakes on both towers
    for nm,mesh,spans in(('gearbox_F',E['M']['tower_F'],((8.0,10.9),)),('gearbox_R',E['M']['tower_R'],((-14.9,-12.45),(-8.35,-5.4)))):
        v=mesh[0].reshape(-1,48,3); vn=hull.soft_normals(*mesh).reshape(-1,48,3); 
        if np.sum(vn*(v-v.mean(1,keepdims=True)))<0: vn=-vn
        for a,b in spans:
            for g in(-1,1):
                rs=[i for i in range(22) if (.95<v[i,:,1].max()<2.35)]; ci=[j for j in range(48) if g*v[rs[0],j,0]>.02 and a<=v[rs[len(rs)//2],j,2]<=b]
                if len(rs)<2 or len(ci)<2: continue
                if max(np.diff(ci))>1: ci=ci[int(np.argmax(np.diff(ci)))+1:]+ci[:int(np.argmax(np.diff(ci)))+1]
                h=len(ci)//2 if len(ci)>5 and b-a>2.4 else len(ci)-1
                for c0,c1 in((0,h),(h,len(ci)-1)) if h<len(ci)-1 else ((0,h),): flat(nm,v[rs][:,ci[c0:c1+1]],vn[rs][:,ci[c0:c1+1]])
    for nm,k in(('gearbox_F','tower_F'),('gearbox_R','tower_R')):
        F_=E['FOOT'][k]; t=np.roll(F_,-1,0)-np.roll(F_,1,0); o=np.c_[t[:,2],np.zeros(48),-t[:,0]]; o/=np.linalg.norm(o,axis=1,keepdims=True)+1e-9; o*=np.sign(np.sum(o*(F_-F_.mean(0)),1))[:,None]
        def roof(p):
            q=hull.body_at([p[2]]); c=min(abs(p[0])/float(q['w'][0]),.97); t_,b_,n_=[float(q[i][0]) for i in('t','b','nt')]; y=(t_+b_)/2+(t_-b_)/2*(1-c**n_)**(1/n_); return y if p[2]<9.95 else E['roof_at'](p[0],p[2])
        A=F_+o*.035+[0,.17,0]; B=F_+o*.04; C=F_+o*.17; C[:,1]=[roof(p)+.022 for p in C]; B[:,1]=[roof(p)+.03 for p in B]; D=C-[0,.05,0]
        for j in range(48):
            i=(j+1)%48
            for q in((A[j],A[i],B[i],B[j]),(B[j],B[i],C[i],C[j]),(C[j],C[i],D[i],D[j])):
                q=np.array(q); n=np.cross(q[1]-q[0],q[2]-q[0]); l=np.linalg.norm(n)
                if l<1e-7: continue
                n/=l; n*=np.sign(n@(o[j]+[0,.6,0])) or 1; put(nm,q,[(0,1,2),(0,2,3)],E['METAL'],n=np.tile(n,(4,1)))
            if j%2==0: box(nm,(B[j]+C[j])/2+[0,.012,0],(.045,.03,.045),BLACK)
    # straps over the main joints of the body
    for name,z0,z1,c0,c1 in around:
        if name in('ramp','ramp_upper','tail') or z1>9.8 and False: continue
        if (c1<=9 or c0>=63) and z0<-7: continue
        slab(name,(z0+.0,z0+.07,z0+.13),np.linspace(c0/72,c1/72,c1-c0+1),-.014,0,None,bodyuv=True)
    for g in(-1,1):
        for nm,z,x in(('gearbox_F',7.75,.55),('gearbox_R',-14.6,.5)):
            y=1.55; tube(nm,[(g*x,y,z+.7),(g*(x+.35),y+.03,z+.2),(g*(x+.62),y+.08,z-.25)],[.27,.27,.25],FR,18,False); tube(nm,[(g*(x+.62),y+.08,z-.25),(g*(x+.35),y+.03,z+.2)],[.215,.2],BLACK,18)
    for z,nm in((-4.6,'ROOT'),(3.9,'ROOT')): facets(nm,[[(.012*s,.75,z),(.012*s,1.28,z-.22),(.012*s,1.28,z-.42),(.012*s,.75,z-.5)][::s] for s in(1,-1)],BLACK)
    # ---------- inside: frames, stringers, pipes, torn edges
    put.kind='in'
    RAMP={('floor','z0'),('tail','z1'),('wall_RL','c1'),('wall_RR','c0'),('ramp_upper','*'),('ramp','*')}
    for name,z0,z1,c0,c1 in around:
        f0,f1=c0/72,c1/72; belly=c1<=9 or c0>=63; zz=[z for z in np.arange(-15.4,9.8,1.1) if z0+.12<z<z1-.12]; low=.07 if belly else .13; zm=min(z1,9.88)
        if name=='tail' : zz=[]
        for z in zz: slab(name,(z-.035,z+.035),np.linspace(f0+.002,f1-.002,max(3,(c1-c0)//2+1)),.085+low,.085,PRIMER)
        for c in np.arange(c0+1.5,c1,3): slab(name,np.linspace(z0+.03,zm-.03,4),(c/72-.0016,c/72+.0016),.085+low*.45,.085,PRIMER)
        if c0==27 or c0 in(9,45):    # pipes and cable runs under the roof corners
            for f,rad,uv in(((f0+.018),.035,PIPE),((f1-.018),.03,BLACK)) if c0==27 else ((((f1-.012) if c0==9 else (f0+.012)),.04,PIPE),):
                q=np.linspace(z0-.18,min(z1+.14,9.86),9); tube(name,[S(z,f,.26+.012*np.sin(z*3))[0] for z in q],rad*(1 if name!='ROOT' else .97),uv,8)
        # torn skin: strips that lie hidden between the neighbour's two skins until they part
        def teeth(line,step):
            i=0; n=len(line)-1; h=.06
            while i<n:      # ragged flaps of uneven width and length, not even spikes
                w=min(int(R.integers(1,4)),n-i); a,b=line[i],line[i+w]; h2=R.choice([.03,.07,.12,.2,.33],p=[.3,.3,.2,.13,.07]); k=np.cross(b-a,step); k/=np.linalg.norm(k)+1e-9
                e=(b-a)*R.uniform(-.15,.2); p=[a,b,b+step*h2-e*.5,a+(b-a)*R.uniform(.35,.65)+step*(h+h2)/2*R.uniform(.5,1.3),a+step*h]
                for s in(1,-1): put(name,p,[(0,1,3),(1,2,3),(0,3,4)],BARE,n=np.tile(k*s,(5,1)))
                h=h2; i+=w
        no=lambda e:(name,e) in RAMP or (name,'*') in RAMP or (name=='tail' and belly)
        fs=np.linspace(f0,f1,2*(c1-c0)+1); zs=np.linspace(z0,z1,max(3,int((z1-z0)/.2)))
        if not no('z0') and z0>-16: teeth(np.array([S(z0+.01,f,.045)[0] for f in fs]),np.array([0,0,-1.]))
        if not no('z1'): teeth(np.array([S(min(z1,9.9)-.01,f,.045)[0] for f in fs]),np.array([0,0,1.]))
        for c,e,d in((f0,'c0',-1),(f1,'c1',1)):
            if c%1==0 or no(e): continue
            t=S((z0+z1)/2,c+d*.004,.045)[0]-S((z0+z1)/2,c,.045)[0]; teeth(np.array([S(min(z,9.9),c,.045)[0] for z in zs]),t/np.linalg.norm(t))
    # nose section
    for z in(10.4,11.5,12.6,13.5):
        slab('floor_FF',(z-.03,z+.03),np.linspace(.002,.373,20),.2,.085,PRIMER); slab('floor_FF',(z-.03,z+.03),np.linspace(.627,.998,20),.2,.085,PRIMER); slab('roof_F',(z-.03,z+.03),np.linspace(.377,.623,14),.2,.085,PRIMER)
    # floor beams and folded troop seats
    for nm,a,b in(('floor',-7.8,5.2),('floor _F',5.2,8.95)):
        for z in np.arange(a+.3,b-.1,.8): box(nm,(0,-4.33,z),(4.5,.2,.07),PRIMER)
        for x in(-1.5,-.5,.5,1.5): box(nm,(x,-4.34,(a+b)/2),(.08,.22,b-a+.16),PRIMER)
        box(nm,(0,-4.225,(a+b)/2),(4.8,.03,b-a-.02),PRIMER)
    for g,s in((-1,'L'),(1,'R')):
        for z in np.arange(-5.3,5.0,.72): box('wall_'+s,(g*2.36,-2.95,z+.1),(.05,1.15,.56),WEB)
        tube('wall_'+s,[(g*2.36,-2.36,-5.8),(g*2.36,-2.36,5.1)],.025,BARE,8)
    # gearboxes, shaft and engines
    for nm,a,b in(('gearbox_F',5.0,10.0),('ROOT',-6.1,5.35),('gearbox_R',-10.6,-5.7)): tube(nm,[(0,.90 if nm!='x' else 0,a),(0,.90,b)],.07 if nm!='ROOT' else .066,BARE,10)
    put.kind='works'; import inside; bad=inside.build(E,put,tube,box,facets,(PRIMER,BARE,WEB,BLACK,PIPE,TANK,HOT)); put.kind='in'; print('INSIDE poking out:',bad or 'nothing')
    # wheel bays: dark well, rim, and doors that hang on the game's own door hinges
    for g,s in((-1,'L'),(1,'R')):
        for nm,x0,xm,x1,z0,z1,y,inn,outr in(('sponson_'+s,2.86,3.45,4.08,-6.98,-4.66,-4.70,'gearDoor_R'+s,'gearDoor_R'+s*2),('cheek_'+s,2.12,2.62,3.22,8.55,9.62,-4.70,'gearDoor_F'+s,'gearDoor_F'+s*2)):
            w=.05
            def skin(part,xa,xb,za,zb,o0,o1,uv):      # a panel bent to the pod's underside, from o0 to o1 below it
                xs,zs=np.linspace(xa,xb,9),np.linspace(za,zb,7); lo=np.array([[(g*x,hull.pod_low(x,z)-o1,z) for x in xs] for z in zs]); up=lo+[0,o1-o0,0]
                v,T=hull.grid(lo,closed=False); n=hull.soft_normals(v,T); n=n if n[:,1].mean()<0 else -n; put(part,v,T,uv,n=n); v,T=hull.grid(up,closed=False); put(part,v,T,uv,n=-n); c=lo.reshape(-1,3).mean(0)
                for e in(np.s_[0,:],np.s_[-1,:],np.s_[:,0],np.s_[:,-1]):
                    p,q=lo[e],up[e]
                    for i in range(len(p)-1):
                        k=np.array([p[i],p[i+1],q[i+1],q[i]]); m=np.cross(k[1]-k[0],k[3]-k[0]); m/=np.linalg.norm(m)+1e-9; m*=np.sign(m@(k.mean(0)-c)) or 1; put(part,k,[(0,1,2),(0,2,3)],uv,n=np.tile(m,(4,1)))
            skin(nm,x0,x1,z0,z1,-.03,.004,BLACK)
            for r in((x0-w,x0,z0-w,z1+w),(x1,x1+w,z0-w,z1+w),(x0,x1,z0-w,z0),(x0,x1,z1,z1+w)): skin(nm,*r,-.02,.010,FR)
            for d_,a_,b_ in((inn,x0,xm),(outr,xm,x1)): skin(d_,a_+.008,b_-.008,z0+.008,z1-.008,.005,.012,DOORP)
    put.kind='skin'; lay_flats()
    # spinning caps over the hubs
    a=np.linspace(0,2*np.pi,33)
    for nm,y,z in(('cap_F',2.93,10.3),('cap_R',4.70,-10.7)):
        G_=np.stack([np.c_[np.cos(a)*q,np.full(33,y+h),z+np.sin(a)*q] for q,h in((.45,.20),(.78,.21),(.82,.25),(.78,.31),(.62,.40),(.38,.46),(.02,.48))]); v,T=hull.grid(G_,closed=False); n=hull.soft_normals(v,T); n=n if np.sum(n*(v-[0,y+.25,z]))>0 else -n; put(nm,v,T,FR,n=n)
        for k in range(8): t=k*np.pi/4+.2; box(nm,(np.cos(t)*.7,y+.355,z+np.sin(t)*.7),(.06,.03,.06),BLACK)
    # inner lining of towers and pods, and closed ends
    for nm,k in(('gearbox_F','tower_F'),('gearbox_R','tower_R')):
        v,T=E['M'][k]; n=hull.soft_normals(v,T); f=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]); n=n if np.sum(v[T[:,0]]*f)>0 else -n; put(nm,v-n*.05,T,PRIMER,n=-n)
    for s in'LR':
        v,T=E['M']['pod_'+s]; r=v.reshape(-1,40,3); i=int(np.argmin(abs(r[:,0,2]-3.3))); r0=r[i]; c=r0.mean(0)
        for nm,d in(('sponson_'+s,1),('cheek_'+s,-1)):
            w=c+(r0-c)*.97; w[:,2]=3.3-d*.12; put(nm,np.r_[w,[[c[0],c[1],3.3-d*.12]]],[(40,j,(j+1)%40) for j in range(40)],PRIMER,n=np.tile([0,0,float(d)],(41,1))); tube(nm,[(c[0],c[1],3.3-d*.14),(c[0],c[1],3.3+d*.03)],.3,BLACK,16)
        g=1 if s=='R' else -1
        for z in(1.2,3.1): box('wing1_F'+s,(g*2.55,-1.3,z),(.32,.3,.12),BARE)
    import marks; card,cap=marks.fit(E,tube,box)
    # refuelling, power and earthing on the pods
    cap(-.45,-3.86,.13,WEB,BLACK,.05); card('fuel',.15,-3.84); card('ground',1.15,-3.90); cap(1.48,-3.95,.03,BARE,BLACK,.03)
    cap(3.35,-3.86,.09,BLACK,BLACK,.04); card('power',3.80,-3.84);
    for k,(z,hl) in zip(('h2','h1','h3','h4'),HATCH): card(k,z+(hl+.38)*(-1 if k=='h2' else 1),-.50+SH(z),reach=(.35,.3))
    card('rescue',10.35,-1.35); card('ramp',-12.6,-.75); card('danger',10.2,1.62); card('xmsn',-7.4,1.45); card('fire',1.35,-.50)
def lay_paint(d,U,B,Vr,TS,rng,g):
    """Skin laid out like a real build: long bands, one sheet per few frames, and joints kept clear of windows, hatches, armour and doors."""
    seam=(74,80,81); hi=(134,142,142); e=(98,105,105); fr=[z for z in np.arange(-15.4,14.0,1.1)]; keep={}; LINES.clear()
    keep[2]=[(p[1],p[2]) for p in PL if p[3]==LOW[0]]+[DOOR[:2]]; keep[3]=[(w-.4,w+.4) for w in WIN]+[(p[1],p[2]) for p in PL if p[3]==MID[0]]+[DOOR[:2]]; keep[4]=[(z-h-.1,z+h+.1) for z,h in HATCH]+[DOOR[:2]]
    for sa,sb,sh in SECT:
        q0=[0]+[hull.frac(0,y+sh) for y in BAND]+[.44+sh*.06,.5]; last=[]
        for k in range(len(q0)-1):
            js=[]
            for z in [z for i,z in enumerate(fr) if (i+k*2)%3==0]:
                if z-sa>.8 and sb-z>.8 and not any(a-.12<z<b+.12 for a,b in keep.get(k,[])) and min([9]+[abs(z-o) for o in last])>.5: js.append(z)
            last=js; js=[sa]+js+[sb]; tone=[int(rng.integers(-6,7)) if rng.random()>.12 else int(rng.choice([-17,13])) for _ in js]      # now and then a replaced sheet
            for m in(0,1):
                a,b=q0[k],q0[k+1]; y0,y1=(a*B,b*B) if m==0 else ((1-b)*B,(1-a)*B)
                for z0,z1,t in zip(js[:-1],js[1:],tone):
                    d.rectangle([U(z0),y0,U(z1),y1],fill=tuple(int(x+t) for x in g)); d.line([U(z0),y0,U(z0),y1],fill=seam,width=3); d.line([U(z0)+3,y0,U(z0)+3,y1],fill=hi,width=1); LINES.append(('v',z0,a,b,m))
                    for y in np.arange(y0+9,y1-5,13):
                        for x in(U(z0)-9,U(z0)+7): d.ellipse([x,y,x+3,y+3],fill=e)
                    for z in[f for f in fr if z0+.3<f<z1-.3]:
                        for y in np.arange(y0+9,y1-5,13): d.ellipse([U(z),y,U(z)+2,y+2],fill=(107,114,114))
                    for x in np.arange(U(z0)+20,U(z1)-12,13): d.ellipse([x,y0+7,x+3,y0+10],fill=e); d.ellipse([x,y1-10,x+3,y1-7],fill=e)
                if k: y=a*B if m==0 else B-a*B; d.line([U(sa),y,U(sb),y],fill=seam,width=2); LINES.append(('h',a,sa,sb,m))
LINES=[]
def crossings():
    """Places where a joint runs straight through another one."""
    v={}; n=[]
    for l in LINES:
        if l[0]=='v': v.setdefault((round(l[1],3),l[4]),[]).append(l[2:4])
    for (z,m),sp in v.items():
        for h in LINES:
            if h[0]=='h' and h[4]==m and h[2]+.01<z<h[3]-.01 and any(a<h[1]-1e-6 for a,b in sp if abs(b-h[1])<1e-6 or a<h[1]<b) and any(b>h[1]+1e-6 for a,b in sp if abs(a-h[1])<1e-6 or a<h[1]<b): n.append((z,h[1]))
        for h in LINES:      # at a section joint: the long lines either side must not line up
            if h[0]=='h' and h[4]==m and abs(h[3]-z)<.01 and any(o[0]=='h' and o[4]==m and abs(o[2]-z)<.01 and abs(o[1]-h[1])<.003 for o in LINES): n.append((z,h[1]))
    return n
def plate_paint(d,U,both):
    g=(122,130,130)
    for z0,z1,y0,y1 in[(p[1],p[2],F0(p[3]+SH((p[1]+p[2])/2)),F0(p[4]+SH((p[1]+p[2])/2))) for p in PL]+[(z-h,z+h,F0(-.78+SH(z)),F0(-.22+SH(z))) for z,h in HATCH]:      # clean bare skin with a soft shadow under everything bolted on
        both(lambda q:d.rectangle([U(z0)-5,min(q(y0),q(y1))-5,U(z1)+5,max(q(y0),q(y1))+5],fill=(92,99,100)))
    zc=(DOOR[0]+DOOR[1])/2; a,b=hull.frac(zc,DOOR[2]),hull.frac(zc,DOOR[3]); both(lambda q:d.rectangle([U(DOOR[0])-8,min(q(a),q(b))-8,U(DOOR[1])+8,max(q(a),q(b))+8],fill=g))   # one-piece door
    for z in WIN: a,b=F0(-1.76),F0(-1.12); both(lambda q:d.rectangle([U(z-.3),min(q(a),q(b)),U(z+.3),max(q(a),q(b))],fill=g))
def faces(d,rng):
    """The plates' own faces: plain sheet, worn rim, bolts along the edges."""
    d.rectangle([3622,3074,4095,4095],fill=(108,115,114))
    x0,y0,x1,y1=WING; X=lambda x:x0+(x-0)/4.4*(x1-x0); Y=lambda z:y0+z/4.0*(y1-y0); g=(122,130,130); seam=(74,80,81); e=(98,105,105)
    d.rectangle(WING,fill=g)      # three bands front to back, joints staggered so none cross
    for a,b,js in((0,1.05,(1.5,3.1)),(1.05,2.9,(.75,2.35,3.7)),(2.9,4.0,(1.5,3.1))):
        q=[0,*js,4.4]
        for i,(p_,r_) in enumerate(zip(q[:-1],q[1:])):
            t=(0,-5,4,-2)[i]; d.rectangle([X(p_),Y(a),X(r_),Y(b)],fill=tuple(c+t for c in g))
            if i:
                d.line([X(p_),Y(a),X(p_),Y(b)],fill=seam,width=3)
                for y in np.arange(Y(a)+8,Y(b)-4,11): [d.ellipse([X(p_)+k,y,X(p_)+k+2,y+2],fill=e) for k in(-8,6)]
    for z in(1.05,2.9):
        d.line([x0,Y(z),x1,Y(z)],fill=seam,width=3)
        for x in np.arange(x0+8,x1-4,11): [d.ellipse([x,Y(z)+k,x+2,Y(z)+k+2],fill=e) for k in(-8,6)]
    for (x0,y0,x1,y1),nx,ny,r in((WIDE,7,3,8),(SQR,5,5,8),(HAT,4,3,5)):
        d.rectangle([x0,y0,x1,y1],fill=(106,114,113)); d.rectangle([x0,y0,x1,y1],outline=(139,146,145),width=4)
        for i in range(nx):
            for j in range(ny):
                if 0<i<nx-1 and 0<j<ny-1: continue
                x=x0+22+(x1-x0-44)*i/(nx-1); y=y0+22+(y1-y0-44)*j/(ny-1); d.ellipse([x-r-2,y-r-2,x+r+2,y+r+2],fill=(52,57,57)); d.ellipse([x-r+1,y-r+1,x+r-1,y+r-1],fill=(150,157,156))
        for _ in range(9): x,y=rng.uniform(x0+40,x1-60),rng.uniform(y0+35,y1-35); d.line([x,y,x+rng.uniform(8,34),y+rng.uniform(-6,6)],fill=(122,130,129),width=1)
