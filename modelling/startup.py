# The aircraft's map icon and its cockpit start-up animation, both drawn from the hull. Adds #icon and #boot to Assets/status.bin
import sys,pickle,struct,io,math,numpy as np
from PIL import Image,ImageDraw,ImageFilter
pk,assets,prev=sys.argv[1:4]
F,_,_,_=pickle.load(open(pk+'/final.pkl','rb')); C,_=pickle.load(open(pk+'/cockpit.pkl','rb'))
def fz(v): q=np.array(v,float); q[:,2]+=np.clip(q[:,2],-2.9,3.3)*4/6.2; return q
tri=[(k,np.asarray(v,float),np.asarray(T)) for k,l in F.items() for v,n,uv,T in l if k[:4] not in('cap_','gear') or k.startswith('gearbox')]
for p,v,T,uv,mat,tex,col,on in C:
    n=p.split('/')[-1].lower()
    if not n.endswith('_int') and (mat=='QuadVTOL1_skin' or 'glass' in n): tri.append(('glass' if 'glass' in n else 'nose',fz(v),np.asarray(T)))
hubs=((2.93,10.3),(4.70,-10.7))
# ---- icon: outline from above, nose up, blades drawn short so the body stays readable
N=1024; SP=37.; Z0=-.2
def M(x,z): return N/2+x*N/SP,N/2-(z-Z0)*N/SP
body=Image.new('L',(N,N)); d=ImageDraw.Draw(body)
for k,v,T in tri:
    q=[M(a[0],a[2]) for a in v]
    for t in T: d.polygon([q[i] for i in t],fill=255)
def blades(im,w,L,fill,grow=0):
    d=ImageDraw.Draw(im)
    for _,z in hubs:
        for a in range(4):
            t=math.radians(a*90+45); c,s=math.cos(t),math.sin(t); g=w/2+grow; e=L+grow
            d.polygon([M(*p) for p in((c*.3-s*g*.7,z+s*.3+c*g*.7),(c*e-s*g,z+s*e+c*g),(c*e+s*g,z+s*e-c*g),(c*.3+s*g*.7,z+s*.3-c*g*.7))],fill=fill)
        x,y=M(0,z); r=(.95+grow)*N/SP; d.ellipse((x-r,y-r,x+r,y+r),fill=fill)
body=body.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.MinFilter(5)); blades(body,.8,9.2,0,.32); blades(body,.8,9.2,255)
icon=body.resize((256,256),Image.LANCZOS); icon=Image.merge('RGBA',[Image.new('L',(256,256),255)]*3+[icon])
# ---- start-up animation: points spread over the skin, turned and drawn as clean outlines
rng=np.random.default_rng(1); P=[];Nn=[];I=[]; ids={}
grp=lambda k:k.split('_')[0]+(k[-2:] if k[:4]!='nose' else '')
def add(k,v,T):
    a,b,c=v[T[:,0]],v[T[:,1]],v[T[:,2]]; cr=np.cross(b-a,c-a); ar=np.linalg.norm(cr,axis=1)/2; ok=ar>1e-7; a,b,c,cr,ar=a[ok],b[ok],c[ok],cr[ok],ar[ok]
    n=rng.poisson(ar*1500)+1; j=np.repeat(np.arange(len(ar)),n); u=rng.random((len(j),2)); f=u.sum(1)>1; u[f]=1-u[f]
    P.append(a[j]+u[:,:1]*(b-a)[j]+u[:,1:]*(c-a)[j]); Nn.append(cr[j]/(2*ar[j,None])); I.append(np.full(len(j),ids.setdefault(k,len(ids)+1)))
for k,v,T in tri: add(k,v,T)
P=np.concatenate(P); Nn=np.concatenate(Nn); I=np.concatenate(I); print(len(P),'points')
def bladepts(turn):
    out=[]
    for h,(y,z) in enumerate(hubs):
        for a in range(4):
            t=math.radians(a*90+(turn if h==0 else -turn)+45); L=np.linspace(.5,13,420); W=np.linspace(-.42,.42,16); l,w=[q.ravel() for q in np.meshgrid(L,W)]
            out.append(np.c_[l*math.cos(t)-w*math.sin(t),np.full(l.size,y+.35),z+l*math.sin(t)+w*math.cos(t)])
    return np.concatenate(out)
W,H=800,400; S=W/52.
def frame(yaw,pit,sweep,turn,blade):
    b=bladepts(turn) if blade else np.zeros((0,3)); keep=P[:,2]<sweep; p=np.r_[P[keep],b]; n=np.r_[Nn[keep],np.tile([0,1.,0],(len(b),1))]; i=np.r_[I[keep],np.full(len(b),999)]
    cy,sy,cp,sp=math.cos(yaw),math.sin(yaw),math.cos(pit),math.sin(pit)
    R=np.array([[cy,0,-sy],[sy*sp,cp,cy*sp],[sy*cp,-sp,cy*cp]]); q=(p-[0,-.4,0])@R.T; m=n@R.T
    x=(W/2+q[:,0]*S).astype(int); y=(H/2-q[:,1]*S).astype(int); ok=(x>=0)&(x<W)&(y>=0)&(y<H); x,y,z,m,i=x[ok],y[ok],q[ok,2],m[ok],i[ok]
    o=np.argsort(-z); k=y[o]*W+x[o]; D=np.full(W*H,1e3); G=np.zeros(W*H,int); V=np.zeros((W*H,3)); D[k]=z[o]; G[k]=i[o]; V[k]=m[o]
    D,G,V=D.reshape(H,W),G.reshape(H,W),V.reshape(H,W,3); f=Image.fromarray(((G>0)*255).astype('u1')).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.MinFilter(3)); full=np.asarray(f)>0
    hole=full&(G==0); 
    for _ in range(3):
        for dy,dx in((0,1),(1,0),(0,-1),(-1,0)):
            s=np.roll(G,(dy,dx),(0,1)); t=hole&(G==0)&(s>0); G[t]=s[t]; D[t]=np.roll(D,(dy,dx),(0,1))[t]; V[t]=np.roll(V,(dy,dx),(0,1))[t]
    e=np.zeros((H,W),bool)
    for ax in(0,1):
        q=(np.diff(G,axis=ax)!=0)&((np.minimum(np.take(G,range(0,G.shape[ax]-1),ax),np.take(G,range(1,G.shape[ax]),ax))==0)|(np.abs(np.diff(D,axis=ax))>.12)|(np.diff(G,axis=ax)!=0))|(np.abs(np.diff(D,axis=ax))>.6)
        if ax==0: e[1:]|=q
        else: e[:,1:]|=q
    e=np.asarray(Image.fromarray((e*255).astype('u1')).filter(ImageFilter.MaxFilter(3)))>0      # lines thick enough to stay bright on the small cockpit screen
    g=np.where(G>0,60,0); g=np.where(e,255,g).astype('u1'); return Image.fromarray(g).resize((400,200),Image.LANCZOS)
FR=60; COL=10; sheet=Image.new('L',(400*COL,200*(FR//COL))); r=math.radians; ez=lambda t:t*t*(3-2*t)
for f in range(FR):
    if f<18: a=(r(90),r(-90),-17+35*ez(f/17),0,False)                 # plan view drawn from tail to nose
    elif f<24: a=(r(90),r(-90),99,(f-18)*4,True)                       # rotors appear
    elif f<42: t=ez((f-24)/18); a=(r(90+90*t),r(-90+72*t),99,24+(f-24)*7,True)   # tips up to face you
    else: t=ez((f-42)/17); a=(r(180+90*t),r(-18+16*t),99,150+(f-42)*9,True)    # and round to the side
    sheet.paste(frame(*a),(f%COL*400,f//COL*200))
def png(im): b=io.BytesIO(); im.save(b,'PNG',optimize=True); return b.getvalue()
p=assets+'/status.bin'; b=open(p,'rb').read(); n,=struct.unpack_from('<i',b); o=4; L=[]
for _ in range(n):
    a,=struct.unpack_from('<i',b,o); k=b[o+4:o+4+a]; o+=4+a; a,=struct.unpack_from('<i',b,o); L.append((k,b[o+4:o+4+a])); o+=4+a
L=[q for q in L if q[0] not in(b'#icon',b'#boot')]+[(b'#icon',png(icon)),(b'#boot',png(sheet))]
with open(p,'wb') as f:
    f.write(struct.pack('<i',len(L)))
    for k,v in L: f.write(struct.pack('<i',len(k))+k+struct.pack('<i',len(v))+v)
print([len(v) for k,v in L[-2:]])
o=Image.new('RGB',(1600,900),(40,44,60)); o.paste((235,235,235),(20,20),icon.split()[3]); small=icon.split()[3].resize((48,48),Image.LANCZOS); o.paste((120,200,255),(300,40),small)
for j,f in enumerate((8,17,23,30,36,41,48,59)): o.paste(sheet.crop((f%COL*400,f//COL*200,f%COL*400+400,f//COL*200+200)).convert('RGB'),(j%4*400,320+j//4*210))
o.save(prev)
