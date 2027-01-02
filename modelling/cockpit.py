# The Goliath's own cockpit pieces: slim dashboard, two wide screens, backup dials, jet levers, side sticks and floor windows.
# cockpit.py <hull folder> <out folder>  ->  pit.bin (shapes + cuts), pit.png (paint), preview.pkl. Positions are the donor's cockpit; the mod moves them.
import os,sys,pickle,struct,gzip,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
H,OUT=sys.argv[1:3]; CK=pickle.load(open(H+'/cockpit.pkl','rb'))[0]; rng=np.random.default_rng(7); N=1024
VAR=os.environ.get('VAR','A')
# ---- paint sheet: 4 x 4 tiles of 256 px, each tile is half a metre
TILE={'key':(3,2),'panel':(0,0),'edge':(1,0),'black':(2,0),'metal':(3,0),'yellow':(0,1),'rubber':(1,1),'floor':(2,1),'red':(3,1),'cloth':(0,2),'dark':(1,2),'orange':(2,2),'tread':(3,2)}
X=2; TS=256*X      # the sheet is drawn at twice the size its positions are counted in
def noise(n,o,sx=1):
    a=np.zeros((n,n))
    for k in o: q=rng.random((max(2,n//k),max(2,n//(k*sx)))); a+=np.asarray(Image.fromarray((q*255).astype('u1')).resize((n,n),3),float)/255
    return a/len(o)
im=np.zeros((N*X,N*X,3)); hi=np.zeros((N*X,N*X)); gl=np.full((N*X,N*X),.42); me=np.full((N*X,N*X),.10)
def tile(name,col,var,wear=None,much=0,metal=.5,shine=.5,brushed=0,bumps=None,grain=.25):
    """Paint over steel: where it is worn through, bare metal shows, a hair lower and shinier."""
    x,y=[q*TS for q in TILE[name]]; fine=noise(TS,(2,4),1); a=np.array(col,float)[None,None]*(1+var*(noise(TS,(4,16,80))-.5)[...,None]*2); h=fine*grain; g=shine+.10*(noise(TS,(6,40))-.5); m0=np.full((TS,TS),float(metal))
    if brushed: b=noise(TS,(1,2),40)-.5; a=a*(1+brushed*b[...,None]*2); h=h+b*.7; g=g+b*.10
    if bumps is not None: h=h+bumps*6; a=a*(1+.10*bumps[...,None])
    if wear is not None:
        k=noise(TS,(3,9,30,70))-(1.03-much); k=k+(bumps*.16 if bumps is not None else 0); m=np.clip(k*14,0,1); w=np.array(wear,float)*(.88+.24*noise(TS,(2,4),12))[...,None]; a=a*(1-m[...,None])+w*m[...,None]; h=h-m*.9; g=g*(1-m)+.36*m; m0=m0*(1-m)+.35*m
    q=np.s_[y:y+TS,x:x+TS]; im[q],hi[q],gl[q],me[q]=a,h,g,m0
yy,xx=np.mgrid[0:TS,0:TS]/TS*8.; cu,cv=xx%1-.5,yy%1-.5; sg=np.where((np.floor(xx)+np.floor(yy))%2>0,1,-1); al,ac=(cu+sg*cv)*.7071,(cu-sg*cv)*.7071
TREAD=np.clip((1-((al/.42)**2+(ac/.11)**2))*2.5,0,1)      # raised bars of tread plate
steel=(136,137,135)
tile('panel',(46,48,50),.07,(108,105,104),.10,.05,.28,0); tile('edge',(66,68,69),.08,(132,133,131),.30,.14,.30,0); tile('black',(28,29,30),.08,(62,59,59),.07,.02,.22,0); tile('metal',(58,60,62),.07,(124,121,119),.18,.18,.32,.03)
tile('yellow',(172,132,34),.07,steel,.20,.02,.30); tile('rubber',(22,22,23),.12,(40,39,38),.22,0,.18,grain=.6); tile('floor',(68,71,73),.10,steel,.26,.06,.26,.03); tile('red',(122,26,20),.07,steel,.18,.02,.32); tile('cloth',(66,70,58),.14,metal=0,shine=.12,grain=1.1); tile('dark',(9,10,11),.1,metal=0,shine=.25)
tile('key',(92,95,96),.06,(150,151,149),.10,.02,.30,0); tile('orange',(196,92,24),.05,metal=0,shine=.3)
img=Image.fromarray(np.clip(im,0,255).astype('u1')); d=ImageDraw.Draw(img)
for _ in range(34):      # boot scuffs
    x,y=X*(512+rng.integers(4,220)),X*(256+rng.integers(4,240)); l,a=X*rng.integers(8,34),rng.normal(1.5,.4); d.line([x,y,min(766*X,x+l*np.cos(a)),min(510*X,y+l*np.sin(a))],fill=tuple([int(rng.integers(90,150))]*3),width=1)
def font(s):
    for f in('C:/Windows/Fonts/bahnschrift.ttf','C:/Windows/Fonts/arialbd.ttf'):
        try: return ImageFont.truetype(f,s)
        except OSError: pass
LAB={}; cur=[0,768,0]
def label(key,w,h,draw):      # a small picture for the bottom quarter of the sheet
    if cur[0]+w+4>N: cur[0]=0; cur[1]+=cur[2]+4; cur[2]=0
    x,y=cur[0],cur[1]; assert y+h<=N,'paint sheet full'; t=Image.new('RGB',(w*4,h*4),(24,25,26)); draw(ImageDraw.Draw(t),w*4,h*4); img.paste(t.resize((w*X,h*X),3),(x*X,y*X)); LAB[key]=(x+.5,y+.5,x+w-.5,y+h-.5); cur[0]+=w+4; cur[2]=max(cur[2],h)
def words(s,size=30,col=(205,205,195)): return lambda D,w,h:D.text((w/2,h/2),s,fill=col,font=font(size),anchor='mm')
for k in('HOOK CAM','LAND CAM','SCREEN LOCK','JETS','FWD','REV','ENG 1-4','LIGHTS','FUEL','ROTOR BRAKE','RAMP','VL-85 GOLIATH','BATT','APU','PUMPS','HYD','HOIST','HEAT','RADIO','GEAR','ARM','CABIN','DE-ICE','TEST'): label(k,84 if len(k)<9 else 112,16,words(k,46))
def dial(kind,marks='0 1 2 3 4 5',unit='KM/H x100'):
    def f(D,w,h):
        c=w/2; D.rectangle([0,0,w,h],fill=(14,14,15)); D.ellipse([6,6,w-6,h-6],outline=(120,120,118),width=5)
        if kind=='att': D.pieslice([22,22,w-22,h-22],180,360,fill=(58,106,146)); D.pieslice([22,22,w-22,h-22],0,180,fill=(104,72,42)); D.line([22,c,w-22,c],fill=(235,235,230),width=6); [D.line([c-e,c+y,c+e,c+y],fill=(235,235,230),width=4) for y,e in((-60,30),(-110,50),(60,30),(110,50))]; D.line([c-120,c,c-46,c,c-20,c+26],fill=(236,170,30),width=11); D.line([c+120,c,c+46,c,c+20,c+26],fill=(236,170,30),width=11)
        else:
            for i in range(41):
                a=np.radians(-220+i*6.5); r=c-(70 if i%4==0 else 46); D.line([c+np.cos(a)*(c-24),c+np.sin(a)*(c-24),c+np.cos(a)*r,c+np.sin(a)*r],fill=(225,225,218),width=6 if i%4==0 else 3)
                if i%8==0: D.text((c+np.cos(a)*(c-108),c+np.sin(a)*(c-108)),marks.split()[i//8],fill=(225,225,218),font=font(50),anchor='mm')
            D.text((c,c+80),unit,fill=(170,170,165),font=font(34),anchor='mm')
    return f
for k_ in 'ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789': label('k'+k_,18,16,words(k_,50,(215,215,205)))
for k_,w_ in(('r1','121.80'),('r2','HDG 360'),('r3','ALT 359'),('r4','SPD 250'),('r5','243.00')): label(k_,72,18,words(w_,58,(255,170,50)))
for k_ in('COM 1','COM 2','NAV','IFF','FD','HDG','ALT','SPD','HOVER','MSTR'): label(k_,48,14,words(k_,40))
label('rpm',128,128,dial('rpm','0 25 50 75 100 125','ROTOR %')); label('spd',128,128,dial('spd'))
def ballmap(D,w,h):
    D.rectangle([0,0,w,h/2],fill=(52,112,164)); D.rectangle([0,h/2,w,h],fill=(112,74,38)); D.rectangle([0,h/2-5,w,h/2+5],fill=(240,240,235))
    for i,k in((1,.5),(2,1),(3,.5)):
        for g in(-1,1):
            y=h/2+g*i*h/12
            for c in range(8): D.line([w*(c+.5-.17*k)/8,y,w*(c+.5+.17*k)/8,y],fill=(240,240,235),width=5)
label('ball',128,64,ballmap)
label('stripes',128,24,lambda D,w,h:[D.polygon([(x,h),(x+48,h),(x+48+h,0),(x+h,0)],fill=(214,166,30)) for x in range(-h,w,96)])
img.save(OUT+'/pit.png')
gx=np.roll(hi,-1,1)-np.roll(hi,1,1); gy=np.roll(hi,-1,0)-np.roll(hi,1,0); k=.30; nx,ny=-gx*k,gy*k; l=np.sqrt(nx*nx+ny*ny+1)
Image.fromarray(np.clip(np.stack([nx/l*127+128,ny/l*127+128,gl*255,me*255],-1),0,255).astype('u1'),'RGBA').save(OUT+'/pit_relief.png')
# ---------------------------------------------------------------- shapes
P={}      # group -> list of (v, n, uv, T)
def add(g,v,T,tile_=None,uv=None,soft=None):
    v=np.asarray(v,float); T=np.asarray(T).reshape(-1,3)
    if soft is None:      # flat faces, mapped straight on from the side they face
        f=v[T]; n=np.cross(f[:,1]-f[:,0],f[:,2]-f[:,0]); a=np.linalg.norm(n,axis=1,keepdims=True); k=a[:,0]>1e-12; f,n=f[k],(n/np.maximum(a,1e-12))[k]
        if uv is None:
            ax=np.argmax(abs(n),1); U=np.stack([f[i][:,[q for q in range(3) if q!=ax[i]]] for i in range(len(f))]); tx,ty=TILE[tile_]; U=U-np.floor(U.min(1,keepdims=True)/.5)*.5; U=np.where(U>.498,.996-U,U).clip(.003,.497); uvs=((U/.5*256+np.array([tx,ty])*256)/N)
        else: uvs=np.asarray(uv,float)[T][k]
        P.setdefault(g,[]).append((f.reshape(-1,3),np.repeat(n,3,0),uvs.reshape(-1,2),np.arange(len(f)*3).reshape(-1,3)))
    else: P.setdefault(g,[]).append((v,soft,uv,T))
def rot(v,deg,o,ax=0):
    a=np.radians(deg); c,s=np.cos(a),np.sin(a); i,j=[(1,2),(2,0),(0,1)][ax]; q=np.array(v,float)-o; r=q.copy(); r[:,i]=q[:,i]*c-q[:,j]*s; r[:,j]=q[:,i]*s+q[:,j]*c; return r+o
def outline(w,h,r,n=5):      # rounded rectangle, anticlockwise
    p=[]; r=min(r,w/2,h/2)
    for cx,cy,a0 in((w/2-r,h/2-r,0),(-w/2+r,h/2-r,90),(-w/2+r,-h/2+r,180),(w/2-r,-h/2+r,270)): a=np.radians(np.linspace(a0,a0+90,n)); p+=[(cx+r*np.cos(q),cy+r*np.sin(q)) for q in a]
    return np.array(p)
def facing(v,T,c):      # every triangle turned away from the middle c
    f=np.asarray(v)[T]; n=np.cross(f[:,1]-f[:,0],f[:,2]-f[:,0]); s=np.sum(n*(f.mean(1)-c),1)<0; T=T.copy(); T[s]=T[s][:,::-1]; return T
def slab(g,c,w,h,dep,r=.01,b=.004,face='panel',side='panel',edge='edge',tilt=0,yaw=0,roll=0,hole=None):
    """Block whose face looks back at the pilot (towards -z), with worn, softened edges."""
    c=np.array(c,float); a=outline(w,h,r); q=outline(w-2*b,h-2*b,max(r-b,.001)); n=len(a); j=(np.arange(n)+1)%n
    v=np.r_[np.c_[q,np.full(n,-dep/2)],np.c_[a,np.full(n,-dep/2+b)],np.c_[a,np.full(n,dep/2-b)],np.c_[q,np.full(n,dep/2)],[[0,0,-dep/2],[0,0,dep/2]]]
    ring=lambda i,k:np.r_[np.c_[i*n+np.arange(n),i*n+j,k*n+j],np.c_[i*n+np.arange(n),k*n+j,k*n+np.arange(n)]]; fan=lambda i,m:np.c_[np.full(n,m),i*n+np.arange(n),i*n+j]
    v=rot(rot(rot(v,roll,0,2),tilt,0,0),yaw,0,1)+c
    for T,t in((fan(0,4*n),face),(fan(3,4*n+1),side),(ring(0,1),edge),(ring(2,3),edge),(ring(1,2),side)): add(g,v,facing(v,T,c),t)
def rod(g,a,b,r0,r1=None,t='metal',k=14,cap=True):
    a,b=np.array(a,float),np.array(b,float); r1=r0 if r1 is None else r1; z=(b-a)/np.linalg.norm(b-a); x=np.cross(z,[0,1,0] if abs(z[1])<.9 else [1,0,0]); x/=np.linalg.norm(x); y=np.cross(z,x); q=np.linspace(0,2*np.pi,k,endpoint=False); o=np.cos(q)[:,None]*x+np.sin(q)[:,None]*y
    v=np.r_[a+o*r0,b+o*r1,[a],[b]]; j=(np.arange(k)+1)%k; i=np.arange(k); T=np.r_[np.c_[i,j,k+j],np.c_[i,k+j,k+i]]
    if cap: T=np.r_[T,np.c_[np.full(k,2*k),i,j],np.c_[np.full(k,2*k+1),k+i,k+j]]
    add(g,v,facing(v,T,(a+b)/2),t)
def decal(g,key,c,w,h,tilt=0,yaw=0,roll=0,up=False):
    x0,y0,x1,y1=[q/N for q in LAB[key]]; v=np.array([(-w/2,-h/2,0),(w/2,-h/2,0),(w/2,h/2,0),(-w/2,h/2,0)]); v=rot(rot(rot(v,roll,0,2),tilt,0,0),yaw,0,1)+c; uv=np.array([(x0,y1),(x1,y1),(x1,y0),(x0,y0)])
    n=np.cross(v[1]-v[0],v[2]-v[0]); add(g,v,[(0,2,1),(0,3,2)],uv=uv)
class Face:
    """A flat place to mount things on: x across, y up, out towards the pilot."""
    def __init__(s,g,c,tilt=0,yaw=0): s.g,s.c,s.t,s.y=g,np.array(c,float),tilt,yaw
    def p(s,x,y,o=0): return rot(rot(np.array([[x,y,-o]],float),s.t,0,0),s.y,0,1)[0]+s.c
    def slab(s,x,y,o,w,h,dep,r=.004,b=.002,face='panel',side=None,edge='edge',roll=0,g=None): slab(g or s.g,s.p(x,y,o),w,h,dep,r,b,face,side or face,edge,tilt=s.t,yaw=s.y,roll=roll)
    def rod(s,a,b,r0,r1=None,t='metal',k=10,g=None): rod(g or s.g,s.p(*a),s.p(*b),r0,r1,t,k)
    def bolt(s,x,y,o=0,r=.0052): s.rod((x,y,o-.001),(x,y,o+.0012),r*1.45,None,'metal',10); s.rod((x,y,o),(x,y,o+.0046),r,r*.9,'edge',6)
    def bolts(s,q,o=0,r=.0052): [s.bolt(x,y,o,r) for x,y in q]
    def toggle(s,x,y,up=1): s.rod((x,y,-.001),(x,y,.004),.0066,.0058,'edge',8); s.rod((x,y,.004),(x,y+.0095*up,.022),.0024,.0038,'metal',8)
    def guard(s,x,y): s.slab(x,y,.003,.024,.036,.006,.003,.0012,'black'); s.slab(x,y+.003,.012,.017,.027,.014,.003,.0016,'red','red','red'); s.slab(x,y-.012,.017,.017,.005,.006,.001,.0005,'edge')
    def knob(s,x,y,r=.014,turn=30): s.rod((x,y,-.001),(x,y,.003),r*1.22,r*1.15,'panel',20); s.rod((x,y,.004),(x,y,.020),r,r*.86,'black',14); q=np.radians(turn); s.slab(x+r*.42*np.sin(q),y+r*.42*np.cos(q),.0205,.0030,r*.8,.002,.0006,.0004,'orange','orange','orange',roll=-turn)
    def key(s,x,y,w=.021,h=.016,t='black'): s.slab(x,y,.004,w,h,.010,.0025,.0018,t,t,'panel' if t=='black' else t)
    def ck(s,x,y,o,w,h,dep=.005,lab=None,t='black',g='keys'):
        a,b=w/2,h/2; z_=min(.0011,w*.2,h*.2); c,d=a-z_,b-z_; v=np.array([s.p(x+i,y+j,o) for i,j in((-a,-b),(a,-b),(a,b),(-a,b))]+[s.p(x+i,y+j,o+dep) for i,j in((-c,-d),(c,-d),(c,d),(-c,d))]); m=v.mean(0)-(s.p(0,0,1)-s.p(0,0,0))*.01
        for i in range(4): j=(i+1)%4; add(g,v,facing(v,np.array([(i,j,4+j),(i,4+j,4+i)]),m),'edge' if lab is None else t)
        add(g,v,facing(v,np.array([(4,5,6),(4,6,7)]),m),t)
        if lab: decal('backlit',lab,s.p(x,y,o+dep+.0004),min(w*.82,h*1.0),h*.80,s.t,s.y)
    def kn(s,x,y,r=.010): s.rod((x,y,0),(x,y,.003),r*1.3,r*1.25,'edge',12); s.rod((x,y,.003),(x,y,.018),r,r*.84,'metal',12); s.ck(x,y+r*.45,.018,.0018,r*.8,.0008,t='orange')
    def win(s,k,x,y,w,h,o=0): s.ck(x,y,o,w+.008,h+.008,.0035); decal('glow',k,s.p(x,y,o+.0044),w,h,s.t,s.y)
    def mfd(s,x,y,w,h,rc,o=0,b=.0155,nt=5,ns=6,nb=5):
        '''A display the way real ones are built: a deep black frame with keys all the way round the glass.'''
        W_,H_=w+2*b,h+2*b; e=.006
        for X_,Y_,w_,h_ in((0,(h+b)/2+e/4,W_,b),(0,-(h+b)/2-e/4,W_,b),((w+b)/2,0,b,H_),(-(w+b)/2,0,b,H_)): s.slab(x+X_,y+Y_,o+.010,w_,h_,.020,.003,.002,'black')
        s.ck(x,y,o+.012,w+.002,h+.002,.001,t='dark'); glass(s.p(x,y,o+.0165),w,h,s.t,s.y,rc)
        for i in range(nt): s.ck(x+(i-(nt-1)/2)*w/nt,y+(h+b)/2,o+.020,w/nt*.58,b*.56,.0045,t='key')
        for i in range(nb): s.ck(x+(i-(nb-1)/2)*w/nb,y-(h+b)/2,o+.020,w/nb*.58,b*.56,.0045,t='key')
        for i in range(ns): [s.ck(x+q*(w+b)/2,y+(i-(ns-1)/2)*h/ns,o+.020,b*.56,h/ns*.58,.0045,t='key') for q in(-1,1)]
        for q in(-1,1): s.rod((x+q*(w+b)/2,y-(h+b)/2,o+.020),(x+q*(w+b)/2,y-(h+b)/2,o+.029),.0062,.0055,'edge',10)
    def pad(s,x,y,w,h,nx,ny,o=0,start=0,leg=True):
        s.slab(x,y,o,w,h,.006,.004,.0015,'panel'); L='ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789'
        for j in range(ny):
            for i in range(nx): s.ck(x+(i-(nx-1)/2)*(w-.008)/nx,y-(j-(ny-1)/2)*(h-.008)/ny,o+.003,(w-.008)/nx*.80,(h-.008)/ny*.76,.0045,'k'+L[(start+i+j*nx)%36] if leg else None)
        [s.ck(x+p*(w/2-.0035),y+q*(h/2-.0035),o+.003,.004,.004,.0015,t='edge') for p in(-1,1) for q in(-1,1)]
    def box(s,x,y,w,h,o=0): s.slab(x,y,o,w,h,.006,.004,.0015,'panel'); [s.rod((x+p*(w/2-.006),y+q*(h/2-.006),o+.003),(x+p*(w/2-.006),y+q*(h/2-.006),o+.0048),.0032,.0030,'edge',8) for p in(-1,1) for q in(-1,1)]
    def lamp(s,x,y,w=.010,h=.006): s.slab(x,y,.002,w+.005,h+.005,.006,.0015,.001,'black'); s.slab(x,y,.0052,w,h,.003,.001,.0006,'orange','orange','orange',g='glow')
    def say(s,k,x,y,w,h,o=.0009): decal('backlit',k,s.p(x,y,o),w,h,s.t,s.y)
    def ring(s,x,y,r,o=.0,wide=.006,high=.013,t='edge',k=28):
        q=np.linspace(0,2*np.pi,k,endpoint=False); v=np.array([s.p(x+R*np.cos(a),y+R*np.sin(a),h) for R,h in((r+wide,o),(r+wide,o+high*.7),(r+wide*.6,o+high),(r,o+high*.8),(r,o)) for a in q]); i=np.arange(k); j=(i+1)%k; m=s.p(x,y,o)
        for a in range(4):
            T=np.r_[np.c_[a*k+i,a*k+j,a*k+k+j],np.c_[a*k+i,a*k+k+j,a*k+k+i]]; f=v[T]; n=np.cross(f[:,1]-f[:,0],f[:,2]-f[:,0]); out=f.mean(1)-m; ax=s.p(0,0,1)-s.p(0,0,0); want=ax if a<3 else -(out-np.outer(out@ax,ax)); want=np.broadcast_to(want,n.shape) if a else out-np.outer(out@ax,ax); bad=np.sum(n*want,1)<0; T[bad]=T[bad][:,::-1]; add(s.g,v,T,t)
def tube(g,pts,r,t='metal',k=10):      # bent pipe
    for a,b in zip(pts[:-1],pts[1:]): rod(g,a,b,r,None,t,k)
def beam(g,pts,across,w,h,t='panel',mid=(0,-2.2),every=1):
    """A frame following the wall: a bolted flange with a raised box along it. pts lie on the wall, across is the way it is wide."""
    P_=np.array(pts,float); A=np.array(across,float); tg=np.gradient(P_,axis=0); tg/=np.linalg.norm(tg,axis=1,keepdims=True); nr=np.cross(tg,A); nr/=np.linalg.norm(nr,axis=1,keepdims=True); c=np.array([mid[0],mid[1],0]); d_=(c-P_)*[1,1,0]; nr*=np.where(np.sum(nr*d_,1)<0,-1,1)[:,None]; n=len(P_)
    def strip(prof,tt):
        m=len(prof); v=np.concatenate([P_+A*a+nr*b for a,b in prof]); i=np.arange(n-1)
        for q in range(m-1):
            T=np.r_[np.c_[q*n+i,q*n+i+1,(q+1)*n+i+1],np.c_[q*n+i,(q+1)*n+i+1,(q+1)*n+i]]; f=v[T]; k=np.cross(f[:,1]-f[:,0],f[:,2]-f[:,0]); e=np.array(prof[q+1])-np.array(prof[q]); o=nr[np.r_[i,i]]*abs(e[0])+A*np.sign((prof[q][0]+prof[q+1][0]) or 1)*abs(e[1]); bad=np.sum(k*o,1)<0; T[bad]=T[bad][:,::-1]; add(g,v,T,tt[q])
        for e in(0,n-1): T=np.array([[0,q,q+1] for q in range(1,m-1)])*n+e; f=v[T]; k=np.cross(f[:,1]-f[:,0],f[:,2]-f[:,0]); o=tg[e]*(-1 if e==0 else 1); T=np.where((np.sum(k*o,1)<0)[:,None],T[:,::-1],T); add(g,v,T,tt[0])
    f=w*.85; b=.006; strip([(-f,-.012),(-f,b),(f,b),(f,-.012)],['edge',t,'edge']); q=w/2; z=h*.28; strip([(-q,0),(-q,h-z),(-q+z,h),(q-z,h),(q,h-z),(q,0)],[t,'edge',t,'edge',t])
    for k in range(0,n-1,every):
        for sg_ in(-1,1): m=(P_[k]+P_[k+1])/2+A*sg_*f*.80; nn=nr[k]+nr[k+1]; nn/=np.linalg.norm(nn); rod(g,m+nn*b,m+nn*(b+.006),.0068,.0062,'metal',6)
SCR=[]
def glass(c,w,h,tilt,yaw,rect):      # a screen face; rect is its place in the 1024 x 512 picture, from the top left
    v=rot(rot(np.array([(-w/2,-h/2,0),(w/2,-h/2,0),(w/2,h/2,0),(-w/2,h/2,0)]),tilt,0,0),yaw,0,1)+c; x,y,a,b=rect; SCR.append((v,np.array([(x,y+b),(x+a,y+b),(x+a,y),(x,y)])/[1024,512]*[1,-1]+[0,1]))
# ---- dashboard, laid out like the V-22: square displays with keys round them, a control strip on the hood, standby dials in the middle
TILT=9.; Y,Z=-2.300,14.82; W,HI=1.90,.236
at=lambda x,y,out=0:rot(np.array([[x,y,-out]]),TILT,0,0)[0]+[0,Y,Z]
DF=Face('dash',at(0,0),TILT); PIV={}; SW=Face('switches',at(0,0),TILT)
slab('dash',at(0,0,-.050),W,HI,.10,.030,.006,'panel','black','edge',tilt=TILT); slab('dash',at(0,-.01,-.17),1.50,HI-.07,.18,.03,.006,'black','black','black',tilt=TILT)
PG=[(4,4,250,236),(258,4,250,236),(516,4,250,236),(770,4,250,236)]; RY=-.012
def ballgeo(c,r):
    q=np.array([(a,b) for b in np.linspace(-90,90,17) for a in np.linspace(0,360,33)]); a_,b_=np.radians(q.T); v=np.c_[np.cos(b_)*np.cos(a_),np.sin(b_),np.cos(b_)*np.sin(a_)]; x0,y0,x1,y1=[k/N for k in LAB['ball']]; i=(np.arange(16)[:,None]*33+np.arange(32)).ravel(); T=np.r_[np.c_[i,i+1,i+34],np.c_[i,i+34,i+33]]; PIV['ball']=c; add('ball',c+v*r,facing(v,T,np.zeros(3)),uv=np.c_[x0+(x1-x0)*q[:,0]/360,y1+(y0-y1)*(q[:,1]+90)/180],soft=v)
def ball(F,x,y,r):
    F.slab(x,y,.001,r*2.5,r*2.5,.008,.006,.0015,'black'); ballgeo(F.p(x,y,-.002),r*.98); F.ring(x,y,r,0,.006,.014,'edge'); [F.ck(x+e*r*.68,y,r+.002,r*.44,.0022,.0008,t='orange') for e in(-1,1)]
def needle(name,at0,L): PIV[name]=np.array(at0); n=Face(name,at0,0); n.slab(0,L*.36,0,.0024,L*1.05,.0012,.0008,.0004,'orange','orange','orange'); n.rod((0,0,-.002),(0,0,.003),.0032,.0028,'edge',10)
def clock(F,x,y,r,k,nd=None,g=None): F.slab(x,y,.004,r*2.45,r*2.45,.008,.005,.0015,'metal'); F.say(k,x,y,r*2,r*2,.0088); F.ring(x,y,r*.96,.007,.005,.008,'edge'); nd and needle(nd,F.p(x,y,.0125),r*.74)
if VAR=='C':      # the wide pairs at the size they are now, each pair in one frame
    for e in(-1,1):
        for x,rc in((e*.7065,PG[:2]),(e*.2755,PG[2:])):
            r_=(rc[0][0],4,504,236); DF.mfd(x,RY,.398,.186,r_,0,.0150,10,6,10); DF.slab(x,RY,.011,.006,.186,.006,.001,.0008,'black')
    CW=.110
else:
    for e in(-1,1):
        q=sorted((.2085+.2075*k)*e for k in range(4)); rc=PG if e<0 else PG; rc=[PG[0],PG[1],PG[2],PG[3]] if e<0 else [PG[2],PG[3],PG[0],PG[1]]
        for x,r_ in zip(q,rc): DF.mfd(x,RY,.1765,.1665,r_)
    CW=.190
# middle of the dashboard
DF.slab(0,RY,.002,CW,.204,.006,.004,.0015,'black')
if VAR=='C': ball(DF,0,.050,.033); [DF.ck(e*.026,y,.005,.040,.016,.005,k,g='keys') for y,a in((-.010,('FD','HDG')),(-.032,('ALT','SPD'))) for e,k in zip((-1,1),a)]; DF.say('SCREEN LOCK',0,-.072,.060,.0095,.006); DF.ck(0,-.090,.005,.040,.014,.005,t='key')
elif VAR=='A':
    ball(DF,-.040,.043,.034); DF.slab(.0485,.043,.003,.082,.084,.010,.004,.002,'black'); DF.ck(.0485,.043,.008,.074,.074,.0015,t='dark'); glass(DF.p(.0485,.043,.0112),.0715,.0715,TILT,0,(770,250,160,160))
    clock(DF,-.044,-.056,.034,'spd','needle_spd'); clock(DF,.046,-.056,.034,'rpm','needle_rpm'); DF.ck(0,-.103,.005,.040,.011,.005,t='key')
else:
    ball(DF,0,.040,.040); [DF.win(k,e*.071,.066,.034,.011,.005) for e,k in((-1,'r3'),(1,'r4'))]; [DF.ck(e*.071,.040-.020*i,.005,.032,.014,.005,k) for e,a in((-1,('FD','HDG')),(1,('ALT','SPD'))) for i,k in enumerate(a)]
    DF.pad(0,-.060,.178,.076,8,3,.005)
# hood with its control strip: a raised middle and slimmer wings, as on the Osprey
HY=HI/2
slab('dash',at(0,HY+.022,-.055),W+.02,.046,.17,.016,.006,'panel','black','edge',tilt=TILT)
DF.slab(0,HY+.030,.012,.66,.070,.060,.008,.004,'panel'); HF=Face('switches',at(0,HY+.030,.042),TILT); HF.slab(0,0,.0005,.640,.056,.003,.004,.001,'black')
for e in(-1,1):
    DF.slab(e*.630,HY+.022,.008,.585,.046,.045,.008,.004,'panel'); G2=Face('switches',at(e*.630,HY+.022,.0305),TILT); G2.slab(0,0,.0005,.565,.034,.003,.004,.001,'black')
    G2.win('r1' if e<0 else 'r5',0,0,.110,.016); [G2.kn(q,0,.0095) for q in(-.090,.090)]; [G2.ck(q,0,.002,.022,.018,.006,t='key') for q in(-.262,-.232,.232,.262)]; [G2.toggle(q,0,1) for q in(-.190,-.160,-.130,.130,.160,.190)]
if VAR=='B':      # a row of small round dials, as on the NH90
    for x,k,nd in((-.275,'spd','needle_spd'),(-.212,'rpm','needle_rpm'),(.212,'spd',None),(.275,'rpm',None)): clock(HF,x,0,.0235,k,nd)
    X0=.160
else: X0=.290
HF.slab(0,0,.002,.346,.0560,.006,.004,.002,'black'); HF.ck(0,0,.005,.334,.0500,.0012,t='dark'); glass(HF.p(0,0,.0076),.330,.0495,TILT,0,(4,250,400,60)); n_=4; HF.slab(-.305,0,.002,.018,.046,.010,.003,.002,'red','red','red'); HF.slab(.305,0,.002,.018,.046,.010,.003,.002,'red','red','red')
for e in(-1,1):
    xs=np.linspace(.190,.280,n_)
    for i,x in enumerate(xs): (HF.kn(e*x,-.008,.0095) if i%2 else [HF.ck(e*x,y_,.002,.020,.014,.005,t='key') for y_ in(-.016,.003)]); HF.ck(e*x,.0205,.002,.020,.009,.003,t='key' if i%3 else 'orange')
for e in(-1,1): slab('dash',at(e*.955,.004,-.045),.022,HI+.03,.125,.020,.005,'panel','panel','edge',tilt=TILT); DF.bolts([(e*.955,y) for y in(-.10,0,.10)],.0185,.0042)
# cables and boxes under the dashboard, open to see as in the real ones
for e in(-1,1):
    for i in range(5): z_=14.90+.022*i; tube('dash',[(e*(.27+.02*i),-2.46,z_),(e*(.36+.03*i),-2.425,z_+.02),(e*(.62+.03*i),-2.43-.006*i,z_+.03),(e*(.86-.01*i),-2.40,z_+.02)],.0065 if i%2 else .009,'rubber' if i!=2 else 'metal',7)
    slab('dash',(e*.40,-2.445,14.93),.13,.050,.12,.006,.003,'metal','black','edge'); slab('dash',(e*.68,-2.440,14.95),.17,.040,.12,.006,.003,'black','black','edge')
for s in(-1,1):      # struts from the back of the slab down to the nose frame, so it hangs on something
    for x in(.20,.50): rod('dash',(s*x,Y-.05,Z+.20),(s*x,-2.50,15.42),.016,t='panel'); slab('dash',(s*x,-2.495,15.42),.06,.05,.05,.01,.004,'metal','metal','edge')
slab('dash',(0,-2.96,14.90),.48,.72,.16,.03,.008,'panel','panel','edge')      # closes the console where the old dashboard stood on it
ST=51.3; SK=Face('stack',(0,(-2.418-2.695)/2,(14.795+14.455)/2),ST); SL=.440
SK.slab(0,0,-.060,.480,SL,.120,.012,.005,'panel','black'); SK.slab(0,0,.0005,.462,SL-.016,.003,.006,.001,'black')
for e in(-1,1): SK.slab(e*.2345,0,.002,.012,SL,.016,.003,.002,'metal')      # edge rails
def cdu(x,y,w=.140):
    SK.slab(x,y+.052,.004,w,.078,.014,.004,.002,'black'); SK.ck(x,y+.055,.011,w*.66,.052,.002,t='dark'); [SK.say(k,x,y+.069-.014*i,w*.52,.012,.0135) for i,k in enumerate(('r1','r2','r5'))]
    [SK.ck(x+q*w*.41,y+.055+(i-1.5)*.014,.011,.010,.009,.0045,t='key') for q in(-1,1) for i in range(4)]; SK.pad(x,y-.032,w,.084,6,5,.002)
if VAR=='A':      # one big display in the middle, keypads under it, radios either side
    SK.mfd(0,.083,.214,.202,(516,250,250,236),0,.0165,6,6,6)
    for e in(-1,1):
        SK.box(e*.1785,.140,.100,.110,.002); SK.win('r1' if e<0 else 'r5',e*.1785,.172,.072,.016,.005); [SK.kn(e*.1785+q,.136,.0100) for q in(-.026,.026)]; [SK.ck(e*.1785+q*.024,.105,.005,.019,.014,.005,t='key') for q in(-1,0,1)]
        SK.box(e*.1785,.030,.100,.100,.002); [SK.ck(e*.1785+q*.024,.060-.019*j,.005,.020,.0145,.005,t='key') for q in(-1,0,1) for j in range(2)]; [SK.kn(e*.1785+q,.005,.0095) for q in(-.030,0,.030)]
        SK.pad(e*.1155,-.098,.222,.118,10,6,.002,0,e<0)
    SK.box(0,-.187,.450,.048,.002); [SK.kn(x,-.187,.0095) for x in np.linspace(-.20,.20,9)[::2]]; [SK.ck(x,-.187,.005,.022,.018,.006,t='key') for x in np.linspace(-.20,.20,9)[1::2]]
elif VAR=='B':      # three packed columns
    for e in(-1,1): cdu(e*.1545,.115); SK.box(e*.1545,-.010,.140,.060,.002); SK.win('r1' if e<0 else 'r5',e*.1545,.006,.100,.014,.005); [SK.kn(e*.1545+q,-.021,.0085) for q in(-.05,-.017,.017,.05)]; SK.pad(e*.1545,-.082,.140,.076,6,4,.002,12); SK.box(e*.1545,-.168,.140,.088,.002); [SK.kn(e*.1545+q,-.150,.0095) for q in(-.045,0,.045)]; [SK.ck(e*.1545+(q-2)*.026,-.190,.005,.021,.016,.005,t='key' if q!=1 else 'orange') for q in range(5)]
    SK.box(0,.165,.160,.090,.002); [SK.ck((i-2.5)*.025,.188-.020*j,.005,.021,.015,.005,t='key') for i in range(6) for j in range(2)]; [SK.kn(q,.140,.0085) for q in(-.055,-.018,.018,.055)]
    SK.box(0,.070,.160,.092,.002); [SK.kn(q,.088-.036*j,.0120) for q in(-.048,0,.048) for j in range(2)]
    SK.box(0,-.022,.160,.086,.002); SK.win('r2',0,.004,.110,.015,.005); [SK.ck((i-2.5)*.025,-.024-.020*j,.005,.021,.015,.005,t='key') for i in range(6) for j in range(2)]
    SK.pad(0,-.108,.160,.078,7,4,.002,5); SK.box(0,-.182,.160,.062,.002); [SK.toggle((i-3)*.021,-.180,1 if i%3 else -1) for i in range(7)]
else:      # two small keypad displays side by side over the radios
    for e in(-1,1): cdu(e*.117,.125,.215); SK.box(e*.117,-.010,.215,.072,.002); SK.win('r1' if e<0 else 'r5',e*.117,.010,.110,.016,.005); [SK.kn(e*.117+q,.010,.0095) for q in(-.085,.085)]; [SK.ck(e*.117+(q-3.5)*.025,-.026,.005,.021,.015,.005,t='key') for q in range(8)]
    SK.box(0,-.100,.450,.092,.002); [SK.kn(q,-.083,.0115) for q in np.linspace(-.19,.19,8)]; [SK.ck(q,-.122,.005,.024,.016,.005,t='key') for q in np.linspace(-.20,.20,13)]
    SK.box(0,-.182,.450,.060,.002); [SK.toggle(q,-.180,1 if i%3 else -1) for i,q in enumerate(np.linspace(-.20,.20,14))]
# panels beside the jet levers and the switches, so no bare deck is left
DK=Face('switches',(0,-2.7155,0),90)
for e in(-1,1):
    for z,h in((14.375,.120),(14.245,.120)): DK.box(e*.1475,z,.094,h,.002); [DK.kn(e*.1475+q,z+.030,.0085) for q in(-.029,0,.029)]; [DK.ck(e*.1475+(q-1.5)*.021,z-.008-.022*j,.005,.0175,.016,.005,t='key' if (q+j)%4 else 'orange') for q in range(4) for j in range(2)]
    DK.pad(e*.1655,13.960,.064,.190,2,8,.002,7)
# ---- centre console top: jet levers in a gate, and the load screen
CT=[q for q in CK if q[0].endswith('cockpit_internal') and len(q[2])>1000][0]; IV,IT=np.asarray(CT[1],float),np.asarray(CT[2]).reshape(-1,3)
def ray(v,T,x,z,lo=-9,hi=9):
    a,b,c=v[T[:,0]],v[T[:,1]],v[T[:,2]]; e=(b[:,2]-c[:,2])*(a[:,0]-c[:,0])+(c[:,0]-b[:,0])*(a[:,2]-c[:,2]); e=np.where(abs(e)<1e-12,1e-12,e); u=((b[:,2]-c[:,2])*(x-c[:,0])+(c[:,0]-b[:,0])*(z-c[:,2]))/e; w=((c[:,2]-a[:,2])*(x-c[:,0])+(a[:,0]-c[:,0])*(z-c[:,2]))/e
    k=(u>=0)&(w>=0)&(u+w<=1); h=(u*a[:,1]+w*b[:,1]+(1-u-w)*c[:,1])[k]; return h[(h>lo)&(h<hi)]
print('console top',{z:np.round(ray(IV,IT,.0,z,-3.2,-2.5),3).tolist() for z in(14.0,14.1,14.2,14.3,14.4,14.5,14.6,14.7,14.8,14.9)})
CX,CZ=0.,14.28; PIV['levers']=np.array([0,-2.86,CZ])
for x in(-.055,.055):      # two yellow jet levers through a slotted plate
    rod('levers',(x,-2.86,CZ),(x,-2.625,CZ),.007,t='metal'); slab('levers',(x,-2.605,CZ),.040,.060,.036,.012,.005,'yellow','yellow','edge')
slab('dash',(0,-2.718,CZ),.19,.34,.012,.012,.003,'panel','panel','edge',tilt=90)
for x in(-.055,.055): slab('dash',(x,-2.7105,CZ),.016,.27,.002,.007,.0005,'dark','dark','dark',tilt=90)
for k,z in(('FWD',.150),('REV',-.150),('JETS',.0)): decal('dash',k,(0,-2.7112,CZ+z),.045,.011,tilt=90)
# the pilot's throttle runs in its own slot on the left of the console, as the copilot's does on the right
TX=-.303; print('console left/right of the middle',np.round(ray(IV,IT,TX,14.3),2),np.round(ray(IV,IT,-TX,14.3),2))
TY=float(ray(IV,IT,-TX,14.3,-3.2,-2.3).max()); slab('dash',(TX,(TY-3.3)/2,14.30),.105,TY+3.3,.86,.012,.006,'panel','panel','edge'); slab('dash',(TX,TY+.0006,14.30),.022,.62,.002,.01,.0005,'dark','dark','dark',tilt=90)
# status lamps on the console's sloped front

# head-up glass for each pilot: a thin pane in a light frame on the hood
for s in(-1,1):
    for e in(-1,1): rod('dash',(s*.655+e*.085,Y+.150,Z+.03),(s*.655+e*.085,Y+.255,Z+.075),.0045,t='black',k=8)
    rod('dash',(s*.655-.085,Y+.255,Z+.075),(s*.655+.085,Y+.255,Z+.075),.0035,t='black',k=8); v=np.array([(s*.655-.083,Y+.155,Z+.032),(s*.655+.083,Y+.155,Z+.032),(s*.655+.083,Y+.253,Z+.074),(s*.655-.083,Y+.253,Z+.074)]); add('hudglass',v,[(0,2,1),(0,3,2)],'metal'); add('hudglass',v,[(0,1,2),(0,2,3)],'metal')
# back wall: fire extinguisher in its clips, spare helmet on a hook
def turn(g,c,prof,t,k=20):
    q=np.linspace(0,2*np.pi,k,endpoint=False); v=np.concatenate([np.c_[c[0]+r*np.cos(q),np.full(k,c[1]+y),c[2]+r*np.sin(q)] for r,y in prof]); i=np.arange(k); j=(i+1)%k
    for a in range(len(prof)-1): add(g,v,facing(v,np.r_[np.c_[a*k+i,a*k+j,a*k+k+j],np.c_[a*k+i,a*k+k+j,a*k+k+i]],np.array([c[0],c[1]+prof[a][1]/2+prof[a+1][1]/2,c[2]])),t)
ex=(1.455,-2.86,12.86); E=np.array(ex); turn('dash',ex,[(.001,-.2),(.055,-.2),(.062,-.19),(.062,.12),(.05,.16),(.02,.18),(.018,.21),(.001,.21)],'red'); rod('dash',E+[0,.20,0],E+[-.07,.185,0],.008,t='black'); slab('dash',E+[-.02,.225,0],.09,.018,.022,.005,.002,'black','black','edge')
for y in(-.13,.07): slab('dash',E+[.03,y,0],.16,.018,.135,.03,.003,'metal','metal','edge')
hl=np.array([1.43,-2.38,12.80]); turn('dash',hl,[(.001,.13),(.05,.122),(.09,.095),(.118,.05),(.125,0),(.122,-.05),(.112,-.09),(.095,-.10)],'cloth'); turn('dash',hl+[-.022,0,0],[(.112,.05),(.119,.03),(.119,-.02),(.112,-.04)],'dark'); rod('dash',hl+[.0,.15,0],hl+[.17,.15,0],.007,t='metal'); rod('dash',hl+[.0,.15,0],hl+[0,.12,0],.006,t='metal')
# the cockpit wall stops short of the bay lining low in the back corners, which let daylight in: a strip carries the wall's own edge back to the lining
for m in(-1,1):
    e=np.array([(1.459,-3.200,12.644),(1.525,-3.116,12.659),(1.577,-3.033,12.668),(1.609,-2.931,12.661),(1.634,-2.79,12.649),(1.663,-2.604,12.633)])*[m,1,1]; k=len(e); v=np.r_[e+[0,0,.004],e*[1,1,0]+[0,0,12.34]]; i=np.arange(k-1)
    add('dash',v,facing(v,np.r_[np.c_[i,i+1,k+i+1],np.c_[i,k+i+1,k+i]],np.array([0,-2.7,12.5]))[:,::-1],'panel')
# ---- side sticks, built around their own pivot; one shape for each side
for s,n in((-1,'stick_L'),(1,'stick_R')):
    p=np.array([s*1.02,-2.622,14.36]); PIV[n]=p; base='arms'
    slab(base,p+[0,-.052,-.10],.15,.52,.075,.03,.006,'rubber','panel','edge',tilt=90); slab(base,p+[0,-.012,.03],.085,.10,.02,.02,.004,'black','black','edge',tilt=90)
    rod(base,p+[0,-.09,-.12],p+[0,-.52,-.12],.030,t='panel'); slab(base,p+[0,-.54,-.12],.12,.14,.03,.02,.004,tilt=90)
    for i in range(3): r=(.030,.024,.018)[i]; rod(n,p+[0,-.004+.012*i,0],p+[0,.008+.012*i,0],r,r-.004,'rubber')
    rod(n,p+[0,.028,0],p+[0,.062,.004],.011,.013,'black'); rod(n,p+[0,.062,.004],p+[0,.142,.022],.0175,.0195,'black'); slab(n,p+[0,.158,.022],.044,.036,.040,.010,.005,'black','black','edge',tilt=-12)
    rod(n,p+[0,.172,.018],p+[0,.183,.016],.006,.005,'red'); rod(n,p+[-.012*s,.160,.0],p+[-.012*s,.163,-.008],.005,.0045,'metal'); slab(n,p+[0,.128,.044],.010,.028,.010,.004,.002,'red','red','red')
# the donor's throttle slot under the pilot's side stick is closed with a plate; the copilot's side gets the same plate
for x in(-1.07,):
    h={round(z,2):ray(IV,IT,x+.055,z,-3.2,-2.2) for z in np.arange(13.7,14.65,.1)}; h={z:float(q.max()) for z,q in h.items() if len(q)}; print('armrest top at',x,h)
    top=float(np.median(list(h.values()))) if h else -2.72; zz=sorted(h) or [13.8,14.5]; slab('arms',(x,top+.004,(zz[0]+zz[-1])/2),.10,zz[-1]-zz[0]+.06,.010,.012,.003,'panel','panel','edge',tilt=90)
    for z in(zz[0]+.02,zz[-1]-.02): [rod('arms',(x+e,top+.008,z),(x+e,top+.012,z),.004,t='metal',k=6) for e in(-.038,.038)]
# centre console, behind the jet levers: engines, hydraulics and the ramp, grouped as they would be used
def deck(x,z): h=ray(IV,IT,x,z,-3.0,-2.5); return float(h.max()) if len(h) else None
print('console deck',{(x,z):deck(x,z) for x in(-.12,.12) for z in(13.70,13.80,13.95,14.08)})
KY=max(q for q in(deck(x,z) for x in(-.11,0,.11) for z in(13.86,13.95,14.04)) if q); KF=Face('switches',(0,KY+.0015,13.945),90); KF.slab(0,0,0,.262,.236,.007,.010,.002,'panel'); KF.bolts([(x,y) for x in(-.122,.122) for y in(-.109,.109)],.0035,.0036)
K=Face('switches',KF.p(0,0,.0035),90)
for x,w,y,h in((-.066,.112,.052,.108),(.066,.112,.052,.108),(-.066,.112,-.060,.088),(.066,.112,-.060,.088)): K.slab(x,y,.0006,w,h,.002,.005,.0008,'black')
for i in range(4): K.toggle(-.105+.026*i,.078); K.lamp(-.105+.026*i,.097,.007,.004)
K.say('ENG 1-4',-.066,.060,.060,.0085,.0022)
for i,k in enumerate(('BATT','APU')): K.guard(-.090+.048*i,.030); K.say(k,-.090+.048*i,.0065,.030,.0070,.0022)
for i,k in enumerate(('PUMPS','HYD','HEAT')): K.toggle(.030+.036*i,.078,(1,1,-1)[i]); K.say(k,.030+.036*i,.060,.030,.0070,.0022)
for i,k in enumerate(('RADIO','CABIN')): K.knob(.042+.050*i,.030,.0125,(35,-50)[i]); K.say(k,.042+.050*i,.0065,.032,.0070,.0022)
for i in range(8): K.key(-.102+.024*(i%4),-.045-.024*(i//4),.018,.015)
K.guard(.096,-.056); K.say('HOIST',.096,-.082,.030,.0070,.0022); K.say('RAMP',.040,-.097,.034,.0075,.0022)
PIV['ramp']=K.p(.040,-.056,0); G_=Face('ramp',PIV['ramp'],0); G_.slab(0,0,.020,.007,.006,.044,.002,.001,'metal'); G_.slab(0,0,.046,.026,.014,.014,.004,.002,'yellow'); [G_.slab(e*.007,0,.046,.004,.0145,.0145,.001,.0005,'dark','dark','dark') for e in(-1,1)]; K.slab(.040,-.056,.0016,.012,.056,.002,.002,.0005,'dark')
# overhead, just behind the donor's own panel: lights, wipers and heating
def roof(z): h=ray(IV,IT,.0,z,-2.0,-.9); return float(h.min())
z0,z1=13.52,13.78; y0,y1=roof(z0),roof(z1); OT=-90+np.degrees(np.arctan2(y1-y0,z1-z0)); print('roof',round(y0,3),round(y1,3),'tilt',round(OT,1)); OF=Face('switches',(0,(y0+y1)/2-.004,(z0+z1)/2),OT); OF.slab(0,0,0,.300,.210,.012,.008,.002,'panel'); OF.bolts([(x,y) for x in(-.140,.140) for y in(-.095,.095)],.006,.0036); O_=Face('switches',OF.p(0,0,.006),OT)
for j in range(2): [O_.toggle(-.110+.0314*i,.060-.058*j,1 if (i+j)%3 else -1) for i in range(8)]
for i in range(0,8,2): O_.lamp(-.110+.0314*i,.0885,.010,.004); O_.lamp(-.110+.0314*i,.0300,.010,.004)
for i in range(4): O_.knob(-.095+.063*i,-.058,.013,-60+40*i)
# throttle box: plain, with a few bolts
B_=Face('dash',(TX-.0530,TY-.20,14.30),0,90); B_.slab(0,0,0,.72,.24,.008,.02,.003,'metal'); B_.bolts([(x,y) for x in(-.33,-.11,.11,.33) for y in(-.095,.095)],.004,.006)
for i in range(6): B_.slab(-.29+.03*i,0,.004,.012,.13,.003,.006,.001,'dark'); B_.slab(-.275+.03*i,0,.006,.006,.14,.006,.002,.0015,'edge')
B_.slab(.150,-.045,.005,.22,.045,.003,.004,.001,'black'); B_.say('VL-85 GOLIATH',.150,-.045,.20,.030,.0072); tube('dash',[B_.p(.05,.040,.004),B_.p(.065,.040,.036),B_.p(.235,.040,.036),B_.p(.25,.040,.004)],.0085,'black')
[Face('dash',(0,-2.712,CZ),90).bolt(x,z,0,.006) for x in(-.082,.082) for z in(-.155,0,.155)]
# armrests: a small panel behind each stick
for s in(-1,1):
    A_=Face('arms',(s*1.02,-2.6360,14.155),90); A_.slab(0,0,.001,.112,.165,.004,.008,.0012,'black','black','panel'); A_.bolts([(x,y) for x in(-.049,.049) for y in(-.075,.075)],.003,.0032); A2=Face('arms',A_.p(0,0,.0035),90)
    [A2.toggle(-.036+.024*i,.048,(1,-1,1,1)[i]) for i in range(4)]; A2.knob(-.026,-.002,.016,20); A2.knob(.026,-.002,.016,-70); A2.guard(-.030,-.052); [A2.key(.008+.024*i,-.044-.021*j) for i in range(2) for j in range(2)]; A2.say('TEST',-.030,-.076,.03,.007)
# frames on the doors and a full hoop behind them, bolted along their flanges
def wide(S,y,z,lo=.6): h=ray(S[0][:,[1,0,2]],S[1],y,z,lo,2.2); return float(h.min()) if len(h) else None
def some(names):
    V,T,o=[],[],0
    for q in CK:
        if q[0].split('/')[-1] in names and len(q[2])>100: V.append(np.asarray(q[1],float)); T.append(np.asarray(q[2]).reshape(-1,3)+o); o+=len(V[-1])
    return np.concatenate(V),np.concatenate(T)
DR,INN=some(('door_FFR_int',)),some(('cockpit_internal',))
for s in(-1,1):
    pts=[(s*wide(INN,y,13.24),y,13.24) for y in(-3.04,-2.88,-2.70,-2.52,-2.34,-2.16,-1.98,-1.80,-1.64) if wide(INN,y,13.24)]; top=[]
    for x in(1.36,1.24,1.10,.95,.80,.65,.52,.43):
        h=ray(*INN,s*x,13.24,-1.9,-.9)
        if len(h): top.append((s*x,float(h.min()),13.24))
    print('hoop',len(pts),len(top)); beam('frames',pts+top,(0,0,1),.055,.032,'panel',(0,-2.1))
    top=[(s*x,float(h.min()),13.86) for x in np.linspace(1.12,.43,7) for h in [ray(*INN,s*x,13.86,-1.9,-.9)] if len(h)]
    if len(top)>3: beam('frames',top,(0,0,1),.042,.024,'panel',(0,-2.1))
    hy=[float(ray(*INN,s*.62,z,-1.9,-.9).min()) for z in(13.36,13.60)]; tube('frames',[(s*.62,hy[0],13.36),(s*.62,hy[0]-.055,13.38),(s*.62,hy[1]-.055,13.58),(s*.62,hy[1],13.60)],.009,'black')      # overhead grab handle
# ---------------------------------------------------------------- floor windows: cut through inner floor and outer skin, framed between the two
def surf(names):
    V,T,o=[],[],0
    for q in CK:
        if q[0].split('/')[-1] in names and len(q[2])>100: V.append(np.asarray(q[1],float)); T.append(np.asarray(q[2]).reshape(-1,3)+o); o+=len(V[-1])
    return np.concatenate(V),np.concatenate(T)
OUTER,INNER=surf(('nose',)),surf(('nose_int',)); WIN=[]
for s in(-1,1):
    p=outline(.44,.88,.09,4)+[s*.655,14.86]; p=p[::s] if s<0 else p; WIN.append(p); n=len(p); j=(np.arange(n)+1)%n
    def hug(S,q,side):
        r=[]
        for x,z in q:
            h=ray(*S,x,z,-4.2,-2.95); r.append(np.nan if len(h)==0 else (h.min() if side<0 else h.max()))
        r=np.array(r); assert np.isfinite(r).all(),('window edge misses the skin',q[~np.isfinite(r)]); return r
    c=p.mean(0); grow=lambda k:c+(p-c)*(1+k/np.linalg.norm(p-c,axis=1,keepdims=True)); yo=hug(OUTER,p,-1); yi=hug(INNER,p,1); o2=grow(.035); y2=hug(INNER,o2,1)
    A,B,C,D=(np.c_[p[:,0],yo-.004,p[:,1]],np.c_[p[:,0],yi+.012,p[:,1]],np.c_[o2[:,0],y2+.012,o2[:,1]],np.c_[o2[:,0],y2-.004,o2[:,1]])
    v=np.r_[A,B,C,D]; i=np.arange(n); mid=np.array([c[0],-3.3,c[1]])
    def band(a,b,want,t):
        T=np.r_[np.c_[a*n+i,a*n+j,b*n+j],np.c_[a*n+i,b*n+j,b*n+i]]; f=v[T]; m=np.cross(f[:,1]-f[:,0],f[:,2]-f[:,0]); k=np.sum(m*want(f.mean(1)),1)<0; T[k]=T[k][:,::-1]; add('floor',v,T,t)
    band(0,1,lambda q:(mid-q)*[1,0,1],'panel'); band(1,2,lambda q:np.tile([0,1.,0],(len(q),1)),'edge'); band(2,3,lambda q:(q-mid)*[1,0,1],'edge')
    for k in range(0,n): rod('floor',(C[k]+B[k])/2+[0,-.002,0],(C[k]+B[k])/2+[0,.003,0],.0045,.004,'metal',6)      # bolts
    # a bar to rest the heels on, and pedals ahead of it
    for g in(-.085,.085): x=s*.655+g; slab('floor',(x,-3.02,15.23),.085,.13,.016,.014,.004,'metal','metal','edge',tilt=-24); [slab('floor',(x,-3.045+.028*q,15.216+.011*q),.07,.006,.006,.002,.001,'rubber','rubber','rubber',tilt=-24) for q in range(4)]; rod('floor',(x,-3.03,15.25),(x,-3.27,15.33),.010,t='metal')
    rod('floor',(s*.655-.13,-3.27,15.33),(s*.655+.13,-3.27,15.33),.014,t='panel')
    slab('floor',(s*.655,hug(INNER,[(s*.655,14.43)],1)[0]+.02,14.40),.40,.05,.03,.01,.004,'floor','floor','edge')
# ---------------------------------------------------------------- what comes out of the donor's cockpit
def groups(v,T):
    k,inv=np.unique(np.round(v,4),axis=0,return_inverse=True); t=inv.reshape(-1)[T]; l=np.arange(len(k))
    while True:
        m=l[t].min(1); o=l.copy(); [np.minimum.at(l,t[:,q],m) for q in range(3)]; l=l[l]
        if (o==l).all(): break
    g=l[t[:,0]]; L=np.full(len(k),9e9)[:,None]*np.ones(3); 
    lo=np.full((len(k),3),9e9); hi=-lo; [np.minimum.at(lo,g,k[t[:,q]]) or np.maximum.at(hi,g,k[t[:,q]]) for q in range(3)]; return lo[g],hi[g]
# boxes: a separate piece of the donor's interior goes when it fits wholly inside one of these
BOX=[((-.70,-2.70,14.78),(.70,-2.05,15.22)),((-.26,-2.80,14.42),(.26,-2.40,15.0)),((-.135,-2.90,14.0),(.135,-2.45,14.52))]
def keep(p,v,T):
    n=p.split('/')[-1]
    if n=='tacScreen': return np.zeros(len(T),bool)
    if n!='cockpit_internal': return np.ones(len(T),bool)
    lo,hi=groups(v,T); k=np.ones(len(T),bool)
    for a,b in BOX: k&=~((lo>=np.array(a)-.005).all(1)&(hi<=np.array(b)+.005).all(1))
    return k
def inside(poly,q):
    a,b=poly,np.roll(poly,-1,0); return ((b[:,0]-a[:,0])*(q[1]-a[:,1])-(b[:,1]-a[:,1])*(q[0]-a[:,0]))
def cut(v,uv,T,poly,lo=-4.3,hi=-2.95):
    """Splits triangles along the window's outline. Returns (outside, inside), each as loose triangles."""
    q=poly if np.sum(poly[:,0]*np.roll(poly[:,1],-1)-np.roll(poly[:,0],-1)*poly[:,1])>0 else poly[::-1]; A=np.c_[v,uv]; O,I=[],[]
    a,b=q.min(0),q.max(0)
    for t in T:
        f=A[t]
        if (f[:,0].max()<a[0] or f[:,0].min()>b[0] or f[:,2].max()<a[1] or f[:,2].min()>b[1] or f[:,1].min()>hi or f[:,1].max()<lo): O.append(f); continue
        p=[r for r in f]
        for i in range(len(q)):
            s,e=q[i],q[(i+1)%len(q)]; dd=[(e[0]-s[0])*(r[2]-s[1])-(e[1]-s[1])*(r[0]-s[0]) for r in p]; inn,out=[],[]
            for k in range(len(p)):
                m=(k+1)%len(p); (inn if dd[k]>=0 else out).append(p[k])
                if (dd[k]>=0)!=(dd[m]>=0): x=p[k]+(p[m]-p[k])*dd[k]/(dd[k]-dd[m]); inn.append(x); out.append(x)
            O+= [np.array([out[0],out[k],out[k+1]]) for k in range(1,len(out)-1)]; p=inn
            if len(p)<3: break
        else: I+=[np.array([p[0],p[k],p[k+1]]) for k in range(1,len(p)-1)]
    return O,I
if __name__=='__main__':
    D={g:tuple(np.concatenate(x) for x in zip(*[(v,n,u,T+o) for (v,n,u,T),o in zip(l,np.r_[0,np.cumsum([len(q[0]) for q in l])[:-1]])])) for g,l in P.items()}
    for g,(v,n,u,T) in D.items(): print(g,len(v),len(T),v.min(0).round(2),v.max(0).round(2)); assert np.isfinite(v).all() and len(v)<65000
    with gzip.open(OUT+'/pit.bin','wb',6) as f:
        st=lambda s:f.write(struct.pack('<i',len(s))+s.encode()); f.write(struct.pack('<i',len(D)))
        for g,(v,n,u,T) in D.items():
            st(g); p=PIV.get(g,np.zeros(3)); f.write(np.asarray(p,'<f4').tobytes()); f.write(struct.pack('<ii',len(v),T.size)); f.write(np.c_[v-p,n,u[:,0],1-u[:,1]].astype('<f4').tobytes()); f.write(T.astype('<i4').tobytes())
        f.write(struct.pack('<i',len(SCR))); [f.write(np.c_[v,uv].astype('<f4').tobytes()) for v,uv in SCR]
        f.write(struct.pack('<i',len(WIN))); [f.write(struct.pack('<i',len(p))+p.astype('<f4').tobytes()) for p in WIN]
        f.write(struct.pack('<i',len(BOX))); [f.write(np.array(b,'<f4').tobytes()) for b in BOX]
    pickle.dump((D,SCR,WIN,BOX),open(OUT+'/preview.pkl','wb')); print('screens',len(SCR),'windows',len(WIN))
