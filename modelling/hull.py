# Shape of the Goliath's own hull. x right, y up, z forward, metres, same origin as the game aircraft.
import numpy as np
from PIL import Image,ImageDraw,ImageFilter
def pchip(xk,yk,x):
    xk=np.array(xk,float);yk=np.array(yk,float);h=np.diff(xk);d=np.diff(yk)/h;m=np.zeros_like(yk)
    for i in range(1,len(xk)-1):
        if d[i-1]*d[i]>0: w1=2*h[i]+h[i-1];w2=h[i]+2*h[i-1];m[i]=(w1+w2)/(w1/d[i-1]+w2/d[i])
    m[0],m[-1]=d[0],d[-1]; x=np.asarray(x,float); i=np.clip(np.searchsorted(xk,x)-1,0,len(h)-1); t=(x-xk[i])/h[i]
    return (2*t**3-3*t**2+1)*yk[i]+(t**3-2*t**2+t)*h[i]*m[i]+(-2*t**3+3*t**2)*yk[i+1]+(t**3-t**2)*h[i]*m[i+1]
def ring(w,t,b,nt,nb,N):
    a=np.linspace(0,2*np.pi,N,endpoint=False)
    # start at belly centre, go round the right side
    s,c=np.sin(a),-np.cos(a); n=np.where(c>0,nt,nb); r=(np.abs(s)**n+np.abs(c)**n)**(-1/n); m=(t+b)/2; return np.c_[r*s*w,m+r*c*(t-b)/2]
def grid(rows,closed=True,flip=False):
    R,N=rows.shape[:2]; v=rows.reshape(-1,3); T=[]
    for i in range(R-1):
        for j in range(N if closed else N-1):
            a,b,c,d=i*N+j,i*N+(j+1)%N,(i+1)*N+j,(i+1)*N+(j+1)%N; T+=[(a,b,c),(b,d,c)]
    T=np.array(T); return v,(T[:,::-1] if flip else T)
BODY=dict(z=[-16.5,-16.1,-15.0,-13.3,-7.9,-7.0,7.5,10.0,12.4,14.35],
 w=[0.9,1.55,2.15,2.5,2.62,2.62,2.62,2.55,2.28,1.95],
 t=[0.35,0.62,0.78,0.8,0.8,0.8,0.8,0.62,-0.12,-0.84],
 b=[-0.35,-0.62,-1.05,-1.82,-4.36,-4.56,-4.56,-4.55,-4.42,-4.14],
 nt=[2.4,2.8,3.6,4.5,5,5,5,4.4,3.4,2.8], nb=[2.4,3,4.5,6,7,6,6,5,3.6,3.0])
def body_at(z): return {k:pchip(BODY['z'],BODY[k],z) for k in('w','t','b','nt','nb')}
def body():
    z=np.unique(np.r_[np.linspace(-16.5,-13,16),np.linspace(-13,14.35,72),-7.9]); p=body_at(z)
    rows=np.stack([np.c_[ring(*(p[k][i] for k in('w','t','b','nt','nb')),72),np.full(72,q)] for i,q in enumerate(z)])
    rows=np.concatenate([rows,rows[:,:1]],1)   # belly seam doubled so the paint does not wrap
    v,T=grid(rows,closed=False,flip=True); n=len(v); v=np.r_[v,[[0,0,-16.62]]]; T=np.r_[T,[(n,j+1,j) for j in range(72)]]
    return v,T
def tower(y0,y1,lead,trail,wid,flare,mast):
    """Streamlined tower. lead/trail/wid = (bottom, top)."""
    rows=[]
    for h in np.linspace(0,1,22):
        f=(1-h)**2.2; k=lambda e:e[1]+(e[0]-e[1])*((1-h)*(1-flare)+f*flare)
        a=np.linspace(0,2*np.pi,48,endpoint=False); L,B,W=k(lead),k(trail),k(wid); zc=B+(L-B)*0.62
        z=np.where(np.cos(a)>0,zc+np.cos(a)*(L-zc),zc+np.cos(a)*(zc-B)); x=np.sign(np.sin(a))*abs(np.sin(a))**.62*W/2*np.where(np.cos(a)>0,1,1-0.62*np.cos(a)**2)   # flat sides, rolled front edge
        rows.append(np.c_[x,np.full(48,y0+(y1-y0)*h),z])
    # cowl: the tower's outline closes smoothly into a round collar around the mast
    top=rows[-1]; d=top-[0,0,mast]; a=np.arctan2(d[:,0],d[:,2]); c=np.c_[np.sin(a)*.50,np.full(48,y1),mast+np.cos(a)*.50]
    for t in(.12,.3,.5,.7,.88,1): r=top+(c-top)*t; r[:,1]=y1+.30*np.sin(t*np.pi/2)**.8; rows.append(r)
    for q,dy in((1,.34),(.8,.36),(.8,.62),(.02,.62)): r=c.copy(); r[:,[0,2]]=[0,mast]+(c[:,[0,2]]-[0,mast])*q; r[:,1]=y1+dy; rows.append(r)
    return grid(np.stack(rows))
def pod_at(q):
    """Half width, top and bottom of the side pod at z."""
    z=np.array([-9.9,-9.6,-8.8,-7.9,-7.1,-5,0,5,9.0,9.65,10.05,10.35,10.5]); w=np.array([.05,.36,.74,.95,1,1,1,1,1,.97,.8,.45,.05])
    k=pchip(z,w,q); e=np.clip(np.minimum((np.asarray(q)+9.6)/2.0,(-2.9-np.asarray(q))/1.6),0,1); e=e*e*(3-2*e)      # fuller where the main wheels fold away
    return 1.2*k+.5*e,-3.88+0.86*k+.42*e,-3.88-0.80*k
def pod_low(x,z):
    """Height of the pod's underside at sideways distance x from the middle of the aircraft."""
    w,t,b=pod_at(z); return (t+b)/2-(t-b)/2*(1-np.clip(abs(x-2.6)/w,0,.999)**3.6)**(1/3.6)
def pod(side):
    q=np.r_[np.linspace(-9.9,-7.5,12),np.linspace(-7.2,7.6,26),np.linspace(7.9,10.5,18)]; W,Tp,Bt=pod_at(q); rows=[]
    for i,zz in enumerate(q):
        r=ring(W[i],Tp[i],Bt[i],3.2,3.6,40); rows.append(np.c_[side*2.6+r[:,0],r[:,1],np.full(40,zz)])
    return grid(np.stack(rows),flip=True)
def foil(root,tip,cr,ct,th):
    rows=[]
    for h in np.linspace(0,1,8):
        c=cr+(ct-cr)*h; a=np.linspace(0,2*np.pi,32,endpoint=False); o=np.array(root)+(np.array(tip)-np.array(root))*h; zz=np.cos(a)*c/2; yy=np.sin(a)*th*c/2*np.where(np.cos(a)>0,1,1-.75*np.cos(a)**2); rows.append(np.c_[np.full(32,o[0]),o[1]+yy,o[2]+zz])
    e=rows[-1]; m=e.mean(0); rows.append(m+(e-m)*.6+[np.sign(tip[0]-root[0])*.05,0,0]); rows.append(m+(e-m)*.02+[np.sign(tip[0]-root[0])*.06,0,0]); return grid(np.stack(rows),flip=tip[0]<root[0])
def pylon(x,y,z,l=1.5,h=.42):
    rows=[]
    for k in np.linspace(0,1,4):
        a=np.linspace(0,2*np.pi,20,endpoint=False); rows.append(np.c_[x+np.sin(a)*l*.055,np.full(20,y-h*k),z+.12*k+np.cos(a)*l/2*(1-.12*k)])
    r=rows[-1]; m=r.mean(0); rows.append(m+(r-m)*.02); return grid(np.stack(rows),flip=True)
def parts():
    P={'body':body(),'tower_F':tower(-.6,2.12,(12.95,11.7),(6.6,8.2),(2.5,1.7),.0,10.3),'tower_R':tower(-.2,3.88,(-5.3,-8.3),(-15.6,-14.1),(2.7,1.7),.0,-10.7)}
    for n,s in(('L',-1),('R',1)):
        P['pod_'+n]=pod(s); P['stub_'+n]=foil((s*2.4,-1.3,2.2),(s*6.7,-1.5,1.7),4.0,2.5,.17)
        P['pylonA_'+n]=pylon(s*4.25,-1.45,2.0,2.7,.62); P['pylonB_'+n]=pylon(s*6.05,-1.5,1.8,2.3,.6)
        v,t=foil((s*.9,1.55,-10.3),(s*2.46,1.70,-9.95),3.2,1.7,.2); r=v.reshape(-1,32,3)      # ends inside the casing wall, following its curve, never in the duct
        q=r[7]; K=.53/.62; R_=K*(3.35-np.interp((q[:,2]+10.2)/K-10.2,[-11.2,-10.8,-10.4,-10,-9.6,-9.2,-8.8],[2.57,2.53,2.495,2.465,2.455,2.47,2.53])); e=3.22-np.sqrt(R_**2-(q[:,1]-1.69)**2)+.02
        for k,h in enumerate(np.linspace(0,1,8)): r[k,:,0]=s*(.9+(e-.9)*h)
        r[8]=r[7]; r[9]=r[7].mean(0)+(r[7]-r[7].mean(0))*.02; P['jetmount_'+n]=(r.reshape(-1,3),t)
    return P
# ---------- front: the body's last metres flow into the outline of the game's cockpit ----------
CY=-2.6; Z0,Z1=9.9,11.3; M=288
# back edge of the cockpit skin up to the top corner of the side window (right side)
EDGE=np.array([(0,-4.12,14.67),(.35,-4.12,14.67),(.62,-4.08,14.66),(.80,-3.94,14.62),(.97,-3.79,14.6),(1.15,-3.6,14.6),(1.33,-3.4,14.6),(1.48,-3.22,14.68),(1.6,-3.04,14.82),(1.65,-2.79,14.81),(1.68,-2.6,14.8),(1.71,-2.43,14.76),(1.8,-2.23,14.5),(1.88,-2.0,14.44),(1.87,-1.85,14.43)])
def cast(tri,ang,z):
    """Distance from the centre line to the outermost skin, looking out at each angle (0 = down)."""
    out=[]; e1=tri[:,1]-tri[:,0]; e2=tri[:,2]-tri[:,0]
    for a,zz in zip(ang,z):
        d=np.array([np.sin(a),-np.cos(a),0]); h=np.cross(d,e2); q=np.sum(e1*h,1); q=np.where(abs(q)<1e-9,1e-9,q); o=np.array([1e-4,CY,zz])-tri[:,0]
        u=np.sum(o*h,1)/q; c=np.cross(o,e1); w=(c@d)/q; t=np.sum(e2*c,1)/q; k=(u>=0)&(w>=0)&(u+w<=1)&(t>.3); out.append(t[k].max() if k.any() else np.nan)
    return np.array(out)
def fill(a,r): k=np.isfinite(r); return np.interp(a,a[k],r[k])
def front(skin,back):
    """skin = (v,T) of the cockpit's outside; back = the 73 points of the body's ring at Z0. Returns rows x (M+1) x 3 and the angle of each column."""
    R=lambda z:ring(*[float(q[0]) for q in body_at([z]).values()],M)[:M//2+1]
    pol=lambda p:(np.arctan2(p[:,0],-(p[:,1]-CY)),np.hypot(p[:,0],p[:,1]-CY))
    a,r1=pol(R(Z1)); a[0],a[-1]=0,np.pi; b,r0=pol(R(Z1-.15)); b[0],b[-1]=0,np.pi; s0=(r1-np.interp(a,b,r0))/.15
    tri=skin[0][skin[1]]; ea,er=pol(EDGE); zf=14.80
    # columns sit exactly on the window's top corner and on the roof edge's lower corner, so the skin follows the window line
    dn=np.radians(np.arange(106,125,.1)); rd=cast(tri,dn,np.full(len(dn),zf)); ok=np.isfinite(rd)&(rd>1.9); lip=dn[ok][0]+.002; print('window corner',np.degrees(ea[-1]).round(1),'roof edge',np.degrees(lip).round(1),rd[ok][0].round(2))
    a0=a.copy(); i0=int(np.argmin(abs(a-ea[-1]))); i1=max(int(np.argmin(abs(a-lip))),i0+1); a[i0]=ea[-1]; a[i1]=lip
    if i1-i0>1: a[i0:i1+1]=np.linspace(ea[-1],lip,i1-i0+1)
    r1=np.interp(a,a0,r1)
    up=a>=lip-1e-9; ze=np.where(up,zf,np.interp(a,ea,EDGE[:,2])); rc=fill(a,cast(tri,np.where(up,a,lip+.06),np.full(len(a),zf)))
    re=np.where(up,rc+.012,np.interp(a,ea,er)+.006)
    m=(a>ea[-1])&~up; tt=(a[m]-ea[-1])/(lip-ea[-1]); ze[m]=14.43+tt*(zf-14.43); re[m]=er[-1]+tt*(rd[ok][0]-er[-1])+.006
    sl=(fill(a,cast(tri,a,np.full(len(a),15.15)))-fill(a,cast(tri,a,np.full(len(a),14.86))))/.29; k=np.ones(25)/25; sl=np.convolve(np.pad(sl,12,'edge'),k,'valid'); sl=np.clip(sl,-.45,-.1)
    rows=[]
    j=np.arange(M//2+1)/M*72; f=j.astype(int).clip(0,35); w=(j-f)[:,None]; q=back[f]*(1-w)+back[f+1]*w; rows.append(q)
    for z in(10.25,10.6,10.95,Z1): rows.append(np.c_[R(z),np.full(M//2+1,z)])
    d=ze-Z1
    for t in np.r_[np.linspace(0,1,23)[1:]]:
        r=(2*t**3-3*t**2+1)*r1+(t**3-2*t**2+t)*d*s0+(-2*t**3+3*t**2)*re+(t**3-t**2)*d*sl; rows.append(np.c_[np.sin(a)*r,CY-np.cos(a)*r,Z1+d*t])
    # a lip tucked under the cockpit's edge closes any pinholes; not beside the window
    tuck=(a<np.radians(80))|(a>lip+.07); zt=ze+.16; rt=np.where(tuck,fill(a,cast(tri,a,zt))-.014,re); zt=np.where(tuck,zt,ze); rows.append(np.c_[np.sin(a)*rt,CY-np.cos(a)*rt,zt])
    G=np.stack(rows); G[:,0,0]=0; G[:,-1,0]=0; L=G[:,-2::-1]*[-1,1,1]; return np.concatenate([G,L],1),a,ze
def soft_normals(v,T):
    n=np.zeros_like(v); f=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]])
    for k in range(3): np.add.at(n,T[:,k],f)
    return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)

# ---------- paint: one square texture, top 3/4 = body unrolled, bottom 1/4 = towers and pods seen from the side ----------
TS=4096; ZA,ZB=-16.7,18.3; YA,YB=-5.0,5.4
def body_uv(v):
    n=len(v)-1; j=np.r_[np.arange(n)%73,36]/72.; return np.c_[(v[:,2]-ZA)/(ZB-ZA),j*.75]
def side_uv(v): return np.c_[(v[:,2]-ZA)/(ZB-ZA),.75+.25*(1-(v[:,1]-YA)/(YB-YA))]
def frac(z,y):
    """Which part of the way round the ring (right side) is at height y."""
    p=[float(q[0]) for q in body_at([z]).values()]; r=ring(*p,1440)[:721]; return np.argmin(abs(r[:,1]-y))/1440.
def paint(seed=3):
    R=np.random.default_rng(seed); g=np.array([122,130,130]); im=Image.new('RGB',(TS,TS),tuple(g)); d=ImageDraw.Draw(im); U=lambda z:(z-ZA)/(ZB-ZA)*TS; B=TS*.75
    seam=(84,91,92); hi=(136,144,144)
    def Vr(f): return f*B
    import detail; detail.lay_paint(d,U,B,Vr,TS,R,g)
    def both(fn):
        for m in(0,1): fn(lambda f:Vr(f) if m==0 else Vr(1-f))
    def box(z0,z1,y0,y1,fill,outline,w,rad=18):
        zc=(z0+z1)/2; a,b=frac(zc,y0),frac(zc,y1)
        both(lambda q:d.rounded_rectangle([U(z0),min(q(a),q(b)),U(z1),max(q(a),q(b))],rad,fill=fill,outline=outline,width=w))
    detail.plate_paint(d,U,lambda fn:both(fn))
    for z in detail.WIN: box(z-.30,z+.30,-1.75,-1.12,(52,57,59),(74,80,81),5,38); box(z-.23,z+.23,-1.68,-1.2,(18,24,29),(18,24,29),1,30)     # portholes
    box(10.75,12.0,-3.4,-1.1,(118,126,126),(48,53,54),8,30); box(11.1,11.65,-1.95,-1.4,(18,24,29),(74,80,81),6,30)   # crew door
    box(-15.2,-13.6,-.35,.25,(18,24,29),(74,80,81),6,16)                                                                                                       # rear windows
    both(lambda q:[d.line([U(z0),q(frac(z0,y0)),U(z1),q(frac(z1,y1))],fill=(30,33,34),width=11) for z0,y0,z1,y1 in((-7.9,-4.2,-7.9,-4.5),(-7.9,-4.2,-13.3,-1.72),(-13.3,-1.72,-15.0,-.98))])  # ramp outline
    f=1/72.*8; d.line([U(-7.9),0,U(-7.9),f*B],fill=(30,33,34),width=11); d.line([U(-7.9),B*(1-f),U(-7.9),B],fill=(30,33,34),width=11); d.line([U(-13.3),0,U(-13.3),f*B],fill=(30,33,34),width=9); d.line([U(-13.3),B*(1-f),U(-13.3),B],fill=(30,33,34),width=9)
    # towers, pods
    Y=lambda y:B+(1-(y-YA)/(YB-YA))*TS*.25
    pods=[-9.05,-7.35,-4.3,-2.5,-.3,1.4,3.3,5.0,7.2,9.0]; e=(98,105,105)
    def riv(x0,y0,x1,y1):
        n=int(max(abs(x1-x0),abs(y1-y0))/13)
        for i in range(1,n): x,y=x0+(x1-x0)*i/n,y0+(y1-y0)*i/n; d.ellipse([x-1,y-1,x+2,y+2],fill=e)
    def joint(z,y0,y1):
        d.line([U(z),Y(y0),U(z),Y(y1)],fill=(74,80,81),width=3)
        for s in(-8,8): riv(U(z)+s,Y(y0),U(z)+s,Y(y1))
    for z in pods: joint(z,-4.38,-3.3)
    for z in(-8.2,-5.7,-3.4,-1.4,.6,2.6,4.2,6.2,8.1): joint(z,-3.3,-2.4); joint(z,-4.75,-4.38)      # top and bottom sheets are staggered against the sides
    for y in(-4.38,-3.3): d.line([U(-10),Y(y),U(10.6),Y(y)],fill=(74,80,81),width=2); riv(U(-10),Y(y)-8,U(10.6),Y(y)-8)
    for z0,z1 in((-6.6,-5.1),(-3.85,-2.95),(-1.85,-.95),(1.9,2.8),(5.6,6.6)):      # hatches sit inside one sheet each
        d.rounded_rectangle([U(z0),Y(-3.52),U(z1),Y(-4.16)],8,fill=(117,125,125),outline=(56,61,62),width=4); riv(U(z0)+9,Y(-3.60),U(z1)-9,Y(-3.60)); riv(U(z0)+9,Y(-4.08),U(z1)-9,Y(-4.08))
    for zs,y0,y1 in(((7.5,9.6,11.5),-.6,2.05),((-14.9,-12.3,-8.6,-6.6),-.2,2.45),((-13.6,-9.4,-8.0),2.45,3.75)):
        for z in zs: joint(z,y0,y1)
    for y,z0,z1 in((2.05,6.5,13),(3.75,-15.8,-5),(2.45,-15.8,-5)): d.line([U(z0),Y(y),U(z1),Y(y)],fill=(74,80,81),width=2); riv(U(z0),Y(y)-8,U(z1),Y(y)-8)
    for z0,z1,y0,y1,n in((-11.9,-9.9,2.62,3.45,8),(8.0,9.3,1.35,1.95,6)):         # cooling louvres in one framed panel
        d.rounded_rectangle([U(z0),Y(y1),U(z1),Y(y0)],8,fill=(114,122,122),outline=(56,61,62),width=4)
        for k in range(n): x=U(z0)+18+(U(z1)-U(z0)-36)*k/(n-1); d.line([x,Y(y0)-12,x,Y(y1)+12],fill=(38,42,43),width=8)
    detail.faces(d,R)
    global RELIEF; RELIEF=np.asarray(im.convert('L')).copy()
    a=np.asarray(im).astype(float); n=np.zeros((TS,TS))
    for s in(8,32,128,512): q=Image.fromarray((R.random((s,s))*255).astype('u1')).resize((TS,TS),Image.BICUBIC); n+=(np.asarray(q)/255.-.5)*(1.3 if s<100 else .7)
    st=Image.fromarray((R.random((TS//8,40))*255).astype('u1')).resize((TS,TS),Image.BICUBIC).filter(ImageFilter.GaussianBlur(3)); n+=(np.asarray(st)/255.-.5)*.8
    a*=1+n[...,None]*.05; h=int(B)//2; a[int(B)-h:int(B)]=a[:h][::-1]; k=np.clip((np.arange(TS)/TS*(ZB-ZA)+ZA-16.75)/.12,0,1)[None,:,None]; q=np.zeros((TS,TS,1)); q[:int(B)]=1; a=a*(1-k*q)+g*k*q; x0=int(U(16.75)); a[:int(B),x0-2:x0+2]=seam; im=Image.fromarray(np.clip(a,0,255).astype('u1')); import marks
    if marks.ON: marks.skin(im); marks.cards(im)
    return im

def relief(size=2048,swatch=True):
    """Bumps and shine to go with the paint: sunk joints, raised bolts, skin that dips slightly between frames. R,G = slope, B = shine."""
    R=np.random.default_rng(21); h=Image.fromarray(np.clip(RELIEF.astype(int),70,150).astype('u1')).filter(ImageFilter.GaussianBlur(1.1)).resize((size,size),Image.LANCZOS); h=np.asarray(h).astype(float)
    k=size/TS; px=np.arange(size)/size*(ZB-ZA)+ZA; f=(px+15.4)/1.1; col=np.sin(np.pi*(f%1))**2; row=np.sin(np.pi*((np.arange(size)/size*34)%1))**2
    amp=R.uniform(-1,1,(34,40)); ii=np.minimum((np.arange(size)/size*34).astype(int),33); jj=np.clip(np.floor(f).astype(int)+2,0,39); oil=col[None]*row[:,None]*amp[ii][:,jj]*9
    b_=int(.75*size); oil[b_-b_//2:b_]=oil[:b_//2][::-1]      # same gentle waviness left and right
    oil[int(.745*size):]*=.35; H=h*.055+oil*.16; gy,gx=np.gradient(H); nx,ny=-gx*.42,gy*.42; l=np.sqrt(1+nx**2+ny**2); nx/=l; ny/=l
    sh=np.asarray(Image.fromarray((R.random((90,90))*255).astype('u1')).resize((size,size),Image.BICUBIC)).astype(float); g=72+R.integers(-14,15,(34,40))[ii][:,jj]+(sh-128)*.16-(h<92)*28
    y=int(.75*size); w=int(.075*size); nx[y:y+int(.03*size),:w]=0; ny[y:y+int(.03*size),:w]=0
    return Image.fromarray(np.clip(np.stack([nx*127+128,ny*127+128,g],2),0,255).astype('u1'))
