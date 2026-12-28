# The Goliath's own cockpit pieces: slim dashboard, two wide screens, backup dials, jet levers, side sticks and floor windows.
# cockpit.py <hull folder> <out folder>  ->  pit.bin (shapes + cuts), pit.png (paint), preview.pkl. Positions are the donor's cockpit; the mod moves them.
import sys,pickle,struct,gzip,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
H,OUT=sys.argv[1:3]; CK=pickle.load(open(H+'/cockpit.pkl','rb'))[0]; rng=np.random.default_rng(7); N=1024
# ---------------------------------------------------------------- paint sheet: 4 x 4 tiles of 256 px, each tile is half a metre
TILE={'panel':(0,0),'edge':(1,0),'black':(2,0),'metal':(3,0),'yellow':(0,1),'rubber':(1,1),'floor':(2,1),'red':(3,1),'cloth':(0,2),'dark':(1,2)}
def noise(n,o):
    a=np.zeros((n,n))
    for k in o: q=rng.random((max(2,n//k),)*2); a+=np.asarray(Image.fromarray((q*255).astype('u1')).resize((n,n),3),float)/255
    return a/len(o)
im=np.zeros((N,N,3)); 
def tile(name,col,var,wear=None,much=0):
    x,y=[q*256 for q in TILE[name]]; a=np.array(col,float)[None,None]*(1+var*(noise(256,(2,8,40))-.5)[...,None]*2)
    if wear is not None: m=np.clip((noise(256,(3,9,30))-(1-much))*9,0,1)[...,None]; a=a*(1-m)+np.array(wear,float)*(.85+.3*noise(256,(2,5)))[...,None]*m
    im[y:y+256,x:x+256]=a
tile('panel',(66,69,72),.07,(84,86,87),.26); tile('edge',(74,77,79),.10,(124,125,123),.34); tile('black',(20,21,22),.12,(38,38,38),.36); tile('metal',(104,106,106),.10,(132,133,131),.34)
tile('yellow',(205,158,28),.08,(120,112,90),.40); tile('rubber',(27,27,28),.14,(50,48,45),.38); tile('floor',(52,54,55),.12,(100,99,95),.40); tile('red',(150,28,22),.08,(110,60,55),.36); tile('cloth',(66,70,58),.14); tile('dark',(12,13,14),.1)
img=Image.fromarray(np.clip(im,0,255).astype('u1')); d=ImageDraw.Draw(img)
for _ in range(34):      # boot scuffs
    x,y=512+rng.integers(4,220),256+rng.integers(4,240); l,a=rng.integers(8,34),rng.normal(1.5,.4); d.line([x,y,min(766,x+l*np.cos(a)),min(510,y+l*np.sin(a))],fill=tuple([int(rng.integers(64,120))]*3),width=1)
def font(s):
    for f in('C:/Windows/Fonts/bahnschrift.ttf','C:/Windows/Fonts/arialbd.ttf'):
        try: return ImageFont.truetype(f,s)
        except OSError: pass
LAB={}; cur=[0,768,0]
def label(key,w,h,draw):      # a small picture for the bottom quarter of the sheet
    if cur[0]+w+4>N: cur[0]=0; cur[1]+=cur[2]+4; cur[2]=0
    x,y=cur[0],cur[1]; assert y+h<=N,'paint sheet full'; t=Image.new('RGB',(w*4,h*4),(24,25,26)); draw(ImageDraw.Draw(t),w*4,h*4); img.paste(t.resize((w,h),3),(x,y)); LAB[key]=(x+.5,y+.5,x+w-.5,y+h-.5); cur[0]+=w+4; cur[2]=max(cur[2],h)
def words(s,size=30,col=(205,205,195)): return lambda D,w,h:D.text((w/2,h/2),s,fill=col,font=font(size),anchor='mm')
for k in('HOOK CAM','LAND CAM','SCREEN LOCK','JETS','FWD','REV','ENG 1-4','LIGHTS','FUEL','ROTOR BRAKE','RAMP','VL-85 GOLIATH'): label(k,84 if len(k)<9 else 112,16,words(k,46))
def dial(kind):
    def f(D,w,h):
        c=w/2; D.rectangle([0,0,w,h],fill=(14,14,15)); D.ellipse([6,6,w-6,h-6],outline=(120,120,118),width=5)
        if kind=='att': D.pieslice([22,22,w-22,h-22],180,360,fill=(58,106,146)); D.pieslice([22,22,w-22,h-22],0,180,fill=(104,72,42)); D.line([22,c,w-22,c],fill=(235,235,230),width=6); [D.line([c-e,c+y,c+e,c+y],fill=(235,235,230),width=4) for y,e in((-60,30),(-110,50),(60,30),(110,50))]; D.line([c-120,c,c-46,c,c-20,c+26],fill=(236,170,30),width=11); D.line([c+120,c,c+46,c,c+20,c+26],fill=(236,170,30),width=11)
        else:
            for i in range(41):
                a=np.radians(-220+i*6.5); r=c-(70 if i%4==0 else 46); D.line([c+np.cos(a)*(c-24),c+np.sin(a)*(c-24),c+np.cos(a)*r,c+np.sin(a)*r],fill=(225,225,218),width=6 if i%4==0 else 3)
                if i%8==0: D.text((c+np.cos(a)*(c-108),c+np.sin(a)*(c-108)),str(i//8),fill=(225,225,218),font=font(50),anchor='mm')
            D.text((c,c+80),'KM/H x100',fill=(170,170,165),font=font(34),anchor='mm')
    return f
label('att',128,128,dial('att')); label('spd',128,128,dial('spd'))
label('stripes',128,24,lambda D,w,h:[D.polygon([(x,h),(x+48,h),(x+48+h,0),(x+h,0)],fill=(214,166,30)) for x in range(-h,w,96)])
img.save(OUT+'/pit.png')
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
SCR=[]
def glass(c,w,h,tilt,yaw,rect):      # a screen face; rect is its place in the 1024 x 512 picture, from the top left
    v=rot(rot(np.array([(-w/2,-h/2,0),(w/2,-h/2,0),(w/2,h/2,0),(-w/2,h/2,0)]),tilt,0,0),yaw,0,1)+c; x,y,a,b=rect; SCR.append((v,np.array([(x,y+b),(x+a,y+b),(x+a,y),(x,y)])/[1024,512]*[1,-1]+[0,1]))
# ---- dashboard: one slim slab across, a hood over it, two wide screens, dials between and outside
TILT=-11.; Y,Z=-2.30,14.82; W,HI=1.86,.250
at=lambda x,y,out=0:rot(np.array([[x,y,-out]]),TILT,0,0)[0]+[0,Y,Z]
slab('dash',(0,Y,Z+.045),W,HI,.09,.035,.006,tilt=TILT)
slab('dash',at(0,HI/2+.014,-.03),W+.05,.018,.14,.008,.004,'black','black','edge',tilt=TILT)      # hood lip
slab('dash',(0,Y-.01,Z+.17),1.36,HI-.09,.2,.03,.006,'black','black','black',tilt=TILT)            # boxes behind it
SW_,SH=.415,.194
# four screens: each pilot has the flight page straight ahead and the second page beside it; the copilot's are copies
for s in(-1,1):
    for x,rc in((s*.700,(4,4,504,236)),(s*.267,(516,4,504,236))):
        slab('dash',at(x,.006,.006),SW_+.014,SH+.026,.014,.010,.004,'black','black','edge',tilt=TILT); glass(at(x,.006,.0145),SW_,SH,TILT,0,rc)
        slab('dash',at(x,.006,.015),.004,SH,.002,.001,.0005,'black','black','black',tilt=TILT)
        for i in range(8): slab('dash',at(x+(i-3.5)*.046,-SH/2-.0035,.016),.022,.008,.006,.002,.001,'panel','panel','edge',tilt=TILT)
# middle column: warning handle, the two backup dials, screen lock
decal('dash','stripes',at(0,.106,.0022),.052,.010,TILT); slab('dash',at(0,.080,.010),.044,.030,.02,.004,.002,'red','red','red',tilt=TILT)
for y,k in((.026,'att'),(-.040,'spd')):
    decal('dash',k,at(0,y,.012),.054,.054,TILT)
    for q in np.linspace(0,2*np.pi,24,endpoint=False): q2=q+2*np.pi/24; rod('dash',at(.029*np.cos(q),y+.029*np.sin(q),.010),at(.029*np.cos(q2),y+.029*np.sin(q2),.010),.004,t='edge',k=6,cap=False)
slab('dash',at(0,-.086,.007),.036,.018,.014,.004,.002,'black','black','edge',tilt=TILT); decal('dash','SCREEN LOCK',at(0,-.104,.0022),.058,.0095,TILT)
for s in(-1,1):      # struts from the back of the slab down to the nose frame, so it hangs on something
    for x in(.20,.50): rod('dash',(s*x,Y-.05,Z+.20),(s*x,-2.50,15.42),.016,t='panel'); slab('dash',(s*x,-2.495,15.42),.06,.05,.05,.01,.004,'metal','metal','edge')
slab('dash',(0,-2.93,14.93),.50,.74,.16,.03,.008,'panel','panel','edge')      # closes the console where the old dashboard stood on it
slab('dash',(0,-2.60,14.90),.44,.10,.14,.02,.006,'black','panel','edge',tilt=-20)
# ---- centre console top: jet levers in a gate, and the load screen
CT=[q for q in CK if q[0].endswith('cockpit_internal') and len(q[2])>1000][0]; IV,IT=np.asarray(CT[1],float),np.asarray(CT[2]).reshape(-1,3)
def ray(v,T,x,z,lo=-9,hi=9):
    a,b,c=v[T[:,0]],v[T[:,1]],v[T[:,2]]; e=(b[:,2]-c[:,2])*(a[:,0]-c[:,0])+(c[:,0]-b[:,0])*(a[:,2]-c[:,2]); e=np.where(abs(e)<1e-12,1e-12,e); u=((b[:,2]-c[:,2])*(x-c[:,0])+(c[:,0]-b[:,0])*(z-c[:,2]))/e; w=((c[:,2]-a[:,2])*(x-c[:,0])+(a[:,0]-c[:,0])*(z-c[:,2]))/e
    k=(u>=0)&(w>=0)&(u+w<=1); h=(u*a[:,1]+w*b[:,1]+(1-u-w)*c[:,1])[k]; return h[(h>lo)&(h<hi)]
print('console top',{z:np.round(ray(IV,IT,.0,z,-3.2,-2.5),3).tolist() for z in(14.0,14.1,14.2,14.3,14.4,14.5,14.6,14.7,14.8,14.9)})
CX,CZ=0.,14.28; PIV={'levers':np.array([0,-2.86,CZ])}
for x in(-.055,.055):      # two yellow jet levers through a slotted plate
    rod('levers',(x,-2.86,CZ),(x,-2.625,CZ),.007,t='metal'); slab('levers',(x,-2.605,CZ),.040,.060,.036,.012,.005,'yellow','yellow','edge')
slab('dash',(0,-2.718,CZ),.19,.34,.012,.012,.003,'panel','panel','edge',tilt=90)
for x in(-.055,.055): slab('dash',(x,-2.7105,CZ),.016,.27,.002,.007,.0005,'dark','dark','dark',tilt=90)
for k,z in(('FWD',.150),('REV',-.150),('JETS',.0)): decal('dash',k,(0,-2.7112,CZ+z),.045,.011,tilt=90)
# the pilot's throttle runs in its own slot on the left of the console, as the copilot's does on the right
TX=-.303; print('console left/right of the middle',np.round(ray(IV,IT,TX,14.3),2),np.round(ray(IV,IT,-TX,14.3),2))
TY=float(ray(IV,IT,-TX,14.3,-3.2,-2.3).max()); slab('dash',(TX,(TY-3.3)/2,14.30),.105,TY+3.3,.86,.012,.006,'panel','panel','edge'); slab('dash',(TX,TY+.0006,14.30),.022,.62,.002,.01,.0005,'dark','dark','dark',tilt=90)
# status lamps on the console's sloped front
glass(rot(np.array([[0,0,-.0715]]),-20,np.zeros(3))[0]+[0,-2.60,14.90],.40,.060,-20,0,(4,250,400,60))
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
BOX=[((-.70,-2.70,14.78),(.70,-2.05,15.22)),((-.135,-2.90,14.0),(.135,-2.45,14.52))]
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
