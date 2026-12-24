# What is inside: wing and arm structure, pod frames and fuel tanks, gearboxes and engines. Tanks sit where the game keeps the fuel.
import numpy as np, hull
SZ=.72; ENG={'F':(.245,.93,8.93),'R':(.36,1.30,-12.02)}      # middle of each engine, clear of the gearboxes
GB={'F':(10.3,.45,2.7),'R':(-10.7,.9,4.45)}
def build(E,put,tube,box,facets,C):
    M=E['M']; PRIMER,BARE,WEB,BLACK,PIPE,TANK,HOT=C
    def rows(k,n): return M[k][0].reshape(-1,n,3)
    def inset(r,d):
        c=r.mean(0); q=r-c; return c+q*np.maximum(1-d/(np.linalg.norm(q,axis=1,keepdims=True)+1e-9),.02)
    def web(nm,lo,up,uv,hole=.62):      # a plate between two edges, one round hole in every bay
        lo,up=np.asarray(lo),np.asarray(up); q=[]
        for i in range(len(lo)-1):
            c=np.array([lo[i],lo[i+1],up[i+1],up[i]]); m=c.mean(0); hgt=min(np.linalg.norm(up[i]-lo[i]),np.linalg.norm(up[i+1]-lo[i+1])); wd=np.linalg.norm(lo[i+1]-lo[i])
            if hgt<.03: continue
            if hgt<.13 or wd<.1: q.append(c); continue
            o=[]; h=[]; ex=(c[1]-c[0]+c[2]-c[3])/2; ey=(c[3]-c[0]+c[2]-c[1])/2; ex/=np.linalg.norm(ex); ey-=ex*(ey@ex); ey/=np.linalg.norm(ey); rr=min(hgt,wd)*hole/2
            for k in range(16):      # walk round the bay's edge and the hole together
                s=k/4; j=int(s)%4; o.append(c[j]*(1-s%1)+c[(j+1)%4]*(s%1)); t=o[-1]-m; a=np.arctan2(t@ey,t@ex); h.append(m+rr*(np.cos(a)*ex+np.sin(a)*ey))
            q+=[np.array([o[k],o[(k+1)%16],h[(k+1)%16],h[k]]) for k in range(16)]
        facets(nm,q,uv); facets(nm,[k[::-1] for k in q],uv)
    def section(R_,h): h=np.clip(h,0,1)*(len(R_)-1); i=min(int(h),len(R_)-2); return R_[i]*(1-h+i)+R_[i+1]*(h-i)
    # ---------- wings and engine arms: ribs, two spars, stringers
    for g,s in((-1,'L'),(1,'R')):
        for nm,k,ribs,skin in(('wing1_F'+s,'stub_'+s,(.10,.22,.34,.46,.58,.70,.82,.94),.03),('wing1_R'+s,'jetmount_'+s,(.12,.34,.56,.78,.93),.03)):
            R_=rows(k,32)[:8]; U=np.arange(1,16); L=(32-U)%32
            for h in ribs: r=inset(section(R_,h),skin); web(nm,r[L],r[U],PRIMER)
            hs=np.linspace(.03,.97,17)
            for a in(5,11):      # front and rear spar
                p=np.array([inset(section(R_,h),skin) for h in hs]); web(nm,p[:,32-a],p[:,a],BARE,.5); tube(nm,p[:,a]-[0,.02,0],.022,BARE,6); tube(nm,p[:,32-a]+[0,.02,0],.022,BARE,6)
            for a in(3,7,9,13):
                p=np.array([inset(section(R_,h),skin+.012) for h in(.03,.5,.97)]); tube(nm,p[:,a],.012,PRIMER,5); tube(nm,p[:,32-a],.012,PRIMER,5)
        # wing fuel cell between the spars, strapped down, with its feed pipe
        nm='wing1_F'+s; R_=rows('stub_'+s,32)[:8]; T=[]
        def cell(h,f):
            r=inset(section(R_,h),.075); u,l=r[5:12],r[[27,26,25,24,23,22,21]]; q=np.r_[u,l[::-1]]; c=q.mean(0); return c+(q-c)*f
        for h,f in((.13,.55),(.14,.80),(.16,.92),(.52,.92),(.54,.80),(.55,.55)): T.append(cell(h,f))
        loft(E,put,nm,T,TANK)
        for h in(.24,.34,.44): q=cell(h,.955); tube(nm,np.r_[q,q[:1]],.012,BLACK,5,False)
        tube(nm,[cell(.14,.6).mean(0),cell(.06,.6).mean(0),cell(.01,.6).mean(0)],.035,PIPE,8)
    # ---------- side pods: ring frames, long stringers, main tanks, a small power unit at the back
    for g,s in((-1,'L'),(1,'R')):
        R_=rows('pod_'+s,40); Z=R_[:,0,2]
        def at(z): i=int(np.clip(np.searchsorted(Z,z)-1,0,len(Z)-2)); t=(z-Z[i])/(Z[i+1]-Z[i]); return R_[i]*(1-t)+R_[i+1]*t
        part=lambda z:('cheek_' if z>3.3 else 'sponson_')+s
        for z in(-8.9,-8.1,-7.3,-4.35,-3.3,-2.2,-1.1,0,1.1,2.2,4.3,5.3,6.3,7.3,8.25,9.85):
            r=at(z); a,b=inset(r,.035),inset(r,.15)
            for dz,f in((-.02,1),(.02,-1)):
                q=[np.array([a[j],a[(j+1)%40],b[(j+1)%40],b[j]])+[0,0,dz] for j in range(40)]; facets(part(z),q,PRIMER); facets(part(z),[k[::-1] for k in q],PRIMER)
        for a,b in((-8.9,-7.3),(-4.35,3.1),(3.5,8.25)):
            for j in(3,8,13,18,23,28,33,38): tube(part((a+b)/2),[inset(at(z),.05)[j] for z in np.linspace(a,b,7)],.016,PRIMER,5)
        for a,b in((-4.1,-.62),(-.38,2.95),(3.65,8.0)):      # tanks: rounded ends, seams, straps
            nm=part((a+b)/2); form=lambda z,f:(lambda r:r.mean(0)+(inset(r,.19)-r.mean(0))*f)(at(z))
            loft(E,put,nm,[form(a,.45),form(a+.03,.70),form(a+.10,.88),form(a+.22,.97),*[form(z,1) for z in np.linspace(a+.35,b-.35,6)],form(b-.22,.97),form(b-.10,.88),form(b-.03,.70),form(b,.45)],TANK)
            for z in np.linspace(a+.55,b-.55,4): q=form(z,1.012); tube(nm,np.r_[q,q[:1]],.016,BARE,5,False)
            c=form((a+b)/2,1); top=c[np.argmax(c[:,1])]; tube(nm,[top-[0,.05,0],top+[0,.045,0]],[.16,.16],BARE,14)
        lo=lambda z:(lambda r:np.array([r[:,0].mean(),inset(r,.19)[:,1].mean(),z]))(at(z))
        for a,b in((-.75,-.25),(2.8,3.24),(3.36,3.8)): tube(part((a+b)/2),[lo(a),lo(b)],.05,PIPE,8)      # tank to tank
        c=lo(-8.1); nm='sponson_'+s; tube(nm,[c+[0,0,q] for q in(-.55,-.45,-.1,-.05,.3,.4)],[.12,.19,.19,.23,.23,.13],HOT,14); box(nm,c+[0,-.27,.1],(.26,.12,.4),BARE)
    # ---------- gearboxes: ribbed case, bolted ring, oil cooler, inputs from both engines
    for e,(z,y0,y1) in GB.items():
        nm='gearbox_'+e; x,ey,ez=ENG[e]; d=-1
        tube(nm,[(0,y0+h,z) for h in(0,.05,.42,.47,.56,.61,.95,1.0,1.03)],[.50,.55,.60,.68,.68,.56,.44,.36,.17],BARE,28); tube(nm,[(0,y0+1.0,z),(0,y1,z)],[.15,.15],BARE,20)
        for a in np.arange(0,2*np.pi,2*np.pi/18): c,w=np.cos(a),np.sin(a); box(nm,(.64*c,y0+.575,z+.64*w),(.05,.05,.05),BLACK)
        for a in np.arange(0,2*np.pi,2*np.pi/12)+.13: c,w=np.cos(a),np.sin(a); tube(nm,[(.57*c,y0+.61,z+.57*w),(.44*c,y0+.96,z+.44*w)],.022,BARE,5)      # stiffening ribs
        for a in(.5,2.6,4.71): c,w=np.cos(a),np.sin(a); tube(nm,[(.40*c,y0+.95,z+.40*w),(.34*c,y1-.45,z+.34*w)],.045,BLACK,10); tube(nm,[(.34*c,y1-.45,z+.34*w),(.33*c,y1-.12,z+.33*w)],.024,BARE,8)      # blade pitch rams
        k=1 if e=='F' else 1; box(nm,(0,y0+.30,z+.82*k),(.62,.36,.12),BLACK); [box(nm,(q,y0+.30,z+.89*k),(.02,.33,.03),BARE) for q in np.linspace(-.27,.27,10)]      # oil cooler
        for q in(-.2,.2): tube(nm,[(q,y0+.22,z+.76*k),(q,y0+.18,z+.60*k),(q,y0+.18,z+.45*k)],.03,PIPE,8)
        for g in(-1,1): tube(nm,[(g*x,ey,ez+.84*SZ),(g*x,ey,ez+.90*SZ),(g*min(x,.3),y0+.48,z-.46)],[.075,.06,.06],BARE,12)      # drive from each engine
        # ---------- engines, drawn on the engine parts themselves
        for g,s in((-1,'L'),(1,'R')):
            nm='engine_'+e+s; P=lambda q,r=0,a=0:(g*x+r*SZ*np.cos(a),ey+r*SZ*np.sin(a),ez+q*SZ); pipe=lambda n_,p_,r_,*k:tube(n_,p_,np.array(r_)*SZ,*k)
            pipe(nm,[P(q) for q in(.84,.80,.62,.58,.34,.30)],[.16,.25,.27,.20,.22,.22],BARE,20)            # gear end and air intake
            for q in(.52,.45,.38): pipe(nm,[P(q-.012),P(q+.012)],.245,BLACK,20)                             # compressor rings
            pipe(nm,[P(q) for q in(.30,.26,-.12,-.18)],[.22,.29,.29,.24],HOT,20)                            # burner
            for a in np.arange(0,2*np.pi,2*np.pi/10): pipe(nm,[P(.24,.30,a),P(.14,.318,a),P(-.02,.318,a),P(-.12,.29,a)],.011,PIPE,5)      # fuel nozzles' pipes
            pipe(nm,[P(q) for q in(-.18,-.22,-.44,-.50,-.80)],[.24,.26,.26,.21,.25],BARE,20); 
            for q in(-.22,-.44): pipe(nm,[P(q-.015),P(q+.015)],.28,BLACK,20)
            box(nm,P(.42,.30,-np.pi/2),(.24*SZ,.12*SZ,.30*SZ),BARE); pipe(nm,[P(.30,.33,-np.pi/2),P(.0,.325,-1.35),P(-.4,.30,-1.2)],.018,PIPE,6)      # pumps and starter
    return clash(E)
def loft(E,put,nm,secs,uv):
    A=np.stack([np.r_[q,q[:1]] for q in secs]); v,T=hull.grid(A,closed=False); n=hull.soft_normals(v,T); n=n if np.sum(n*(v-np.repeat(A.mean(1),A.shape[1],0)))>0 else -n; put(nm,v,T,uv,n=n)
    for i,j in((0,1),(-1,-2)):
        r=A[i][:-1]; c=r.mean(0); d=c-A[j].mean(0); d/=np.linalg.norm(d)+1e-9; m=len(r); put(nm,np.r_[r,[c]],[(m,k,(k+1)%m) for k in range(m)],uv,n=np.tile(d,(m+1,1)))
def clash(E):
    """How far any inside vertex reaches past the skin around it. Each skin is a stack of closed outlines."""
    def within(r,q):      # which points lie inside a closed outline
        a,b=r,np.roll(r,-1,0); c=(a[:,1][None]>q[:,1:2])!=(b[:,1][None]>q[:,1:2]); x=(b[:,0]-a[:,0])*(q[:,1:2]-a[:,1])/np.where(b[:,1]==a[:,1],1e-9,b[:,1]-a[:,1])+a[:,0]; return (c&(q[:,0:1]<x)).sum(1)%2==1
    P,K,M=E['P'],E['KEEP'],E['M']; bad={}; MOVED=[]
    for nm,k,n,ax in[('gearbox_F','tower_F',48,1),('gearbox_R','tower_R',48,1)]+[('engine_'+e+s,'tower_'+e,48,1) for e in'FR' for s in'LR']+[(a+s,'pod_'+s,40,2) for a in('sponson_','cheek_') for s in'LR']+[('wing1_F'+s,'stub_'+s,32,0) for s in'LR']+[('wing1_R'+s,'jetmount_'+s,32,0) for s in'LR']:
        R_=M[k][0].reshape(-1,n,3); R_=R_[:22] if ax==1 else R_[:8] if ax==0 else R_; o=[q for q in range(3) if q!=ax]; lv=R_[:,:,ax].mean(1); sg=np.sign(lv[-1]-lv[0]); 
        out=0; OUT=[]; fine=np.linspace(0,len(lv)-1,(len(lv)-1)*8+1); fl=np.interp(fine,np.arange(len(lv)),lv)
        for q_,kk in zip(P[nm],K[nm]):
            if kk!='works': continue
            v=q_[0]; lo=v[:,ax]*sg
            for i in range(len(fl)-1):
                m=np.where((lo>=fl[i]*sg)&(lo<fl[i+1]*sg))[0]
                if not len(m): continue
                f=(fine[i]+fine[i+1])/2; j=int(f); t=f-j; r=(R_[j]*(1-t)+R_[j+1]*t)[:,o]; c=r.mean(0); r=c+(r-c)*(1-.012/(np.linalg.norm(r-c,axis=1,keepdims=True)+1e-9)); w=v[m][:,o]; bad_=~within(r,w)
                if not bad_.any(): continue
                w=w[bad_]; a=r; ab=np.roll(r,-1,0)-r; t_=np.clip(((w[:,None]-a)*ab).sum(2)/((ab**2).sum(1)+1e-12),0,1); near=a+ab*t_[...,None]; dd=np.linalg.norm(w[:,None]-near,axis=2); k_=dd.argmin(1); d=dd.min(1); pos=near[np.arange(len(w)),k_]
                if ax!=1: u=v[m[bad_]].copy(); u[:,o]=pos; v[m[bad_]]=u; MOVED.append(d.max())      # wings and pods: drawn back inside the skin
                else: out+=int((d>.008).sum()); OUT.append(d)
        if out: bad[nm]=f'{out} points, up to {max(q.max() for q in OUT)*100:.0f} cm'
    # engines against gearbox cases
    for e,(z,y0,y1) in GB.items():
        for s in'LR': v=np.concatenate([q[0] for q in P['engine_'+e+s]]); h=np.hypot(v[:,0],v[:,2]-z); c=int(((h<.70)&(v[:,1]<y0+1.0)).sum()); bad.update({f'engine_{e}{s} in gearbox':c} if c else {})
    print('INSIDE pulled in by at most %.0f cm'%(max(MOVED+[0])*100)); return bad
