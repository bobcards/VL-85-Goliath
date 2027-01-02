# Draws the cockpit from a seat, without the game. cockpit_view.py <hull folder> <out.png> [x y z yaw pitch fov] [extra.pkl] ; positions are the donor's (Goliath z is 2.12 further forward)
import sys,pickle,os,numpy as np,moderngl
from PIL import Image
H,out=sys.argv[1:3]; a=[float(q) for q in sys.argv[3:9]] or [-.67,-1.98,14.12,0,-12,75]; extra=sys.argv[9] if len(sys.argv)>9 else None
CK,TX=pickle.load(open(H+'/cockpit.pkl','rb')); W,HH=1600,900
ctx=moderngl.create_standalone_context(); ctx.enable(moderngl.DEPTH_TEST)
pr=ctx.program(vertex_shader='''#version 330
in vec3 p;in vec3 n;in vec2 t;in vec4 c;uniform mat4 M;out vec3 N;out vec2 T;out vec4 C;out vec3 P;void main(){gl_Position=M*vec4(p,1);N=n;T=t;C=c;P=p;}''',fragment_shader='''#version 330
in vec3 N;in vec2 T;in vec4 C;in vec3 P;uniform sampler2D s;uniform int tex;uniform vec3 eye;out vec4 o;void main(){vec3 b=tex==1?texture(s,T).rgb*C.rgb:C.rgb;vec3 n=normalize(N);if(dot(n,eye-P)<0)n=-n;float l=.42+.5*max(0,dot(n,normalize(vec3(.3,.8,.35))))+.18*max(0,dot(n,normalize(eye-P)));o=vec4(pow(b*l*1.25,vec3(.8)),C.a);}''')
def normals(v,T):
    n=np.zeros_like(v); f=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]); [np.add.at(n,T[:,k],f) for k in range(3)]; return n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
eye=np.array(a[:3]); yaw,pit=np.radians(a[3:5]); d=np.array([np.sin(yaw)*np.cos(pit),np.sin(pit),np.cos(yaw)*np.cos(pit)]); r=np.array([np.cos(yaw),0,-np.sin(yaw)]); u=np.cross(d,r)
V=np.eye(4); V[0,:3]=r;V[1,:3]=u;V[2,:3]=-d; V[:3,3]=-V[:3,:3]@eye; f=1/np.tan(np.radians(a[5])/2); n_,f_=.03,400
P=np.array([[f*HH/W,0,0,0],[0,f,0,0],[0,0,(f_+n_)/(n_-f_),2*f_*n_/(n_-f_)],[0,0,-1,0]]); pr['M'].write((P@V).T.astype('f4').tobytes()); pr['eye'].value=tuple(eye)
fb=ctx.framebuffer([ctx.renderbuffer((W,HH),4,samples=4)],ctx.depth_renderbuffer((W,HH),samples=4)); fb.use(); fb.clear(.62,.76,.86,1)
def draw(v,T,uv,tex,col):
    v=np.asarray(v,float);T=np.asarray(T).reshape(-1,3); n=normals(v,T); i=T.reshape(-1); uv=np.zeros((len(v),2)) if uv is None else np.asarray(uv)
    c=np.broadcast_to(np.asarray(col,float),(len(v),4)); D=np.c_[v[i],n[i],uv[i],c[i]].astype('f4'); pr['tex'].value=0
    if tex is not None: tex.use(0); pr['tex'].value=1
    ctx.vertex_array(pr,[(ctx.buffer(D.tobytes()),'3f 3f 2f 4f','p','n','t','c')]).render()
tx={}
for k,im in TX.items():
    im=im if isinstance(im,Image.Image) else Image.fromarray(np.asarray(im)); im=im.convert('RGB').transpose(Image.FLIP_TOP_BOTTOM); t=ctx.texture(im.size,3,im.tobytes()); t.build_mipmaps(); tx[k]=t
g=400.; draw([[-g,-60,-g],[g,-60,-g],[g,-60,g],[-g,-60,g]],[[0,2,1],[0,3,2]],None,None,(.62,.55,.44,1))
glass=[]; pit=None
if extra:
    sys.argv=[sys.argv[0],H,extra]; sys.path.insert(0,os.path.dirname(os.path.abspath(sys.argv[0]))); import cockpit as pit; D,SCR,WIN,BOX=pickle.load(open(extra+'/preview.pkl','rb'))
    im=Image.open(extra+'/pit.png').convert('RGB'); tx['pit']=ctx.texture(im.size,3,im.tobytes()); tx['pit'].build_mipmaps(); tx['pit'].anisotropy=16
for q in CK:
    p,v,T,uv,mat,tex=q[:6]; v=np.asarray(v,float); T=np.asarray(T).reshape(-1,3); n=p.split('/')[-1].lower()
    if pit:
        T=T[pit.keep(p,v,T)]; b=p.split('/')[-1]
        if b in('nose','nose_int') and len(T)>100:
            U=np.zeros((len(v),2)) if uv is None else np.asarray(uv)
            for w in WIN: O,I=pit.cut(v,U,T,w); f=np.concatenate(O); v,U,T=f[:,:3],f[:,3:],np.arange(len(f)).reshape(-1,3); b=='nose' and len(I) and glass.append((np.concatenate(I)[:,:3],np.arange(len(I)*3).reshape(-1,3)))
            uv=U
    if len(T)==0 or 'warning' in n: continue
    if 'glass' in n: glass.append((v,T)); continue
    draw(v,T,uv,tx.get(tex) if tex else None,(.05,.12,.10,1) if 'screen' in (n+mat.lower()) else (tuple(float(q) for q in os.environ.get('WALL','.36,.37,.385').split(','))+(1,) if pit and tex and 'cockpit' in tex else (1,1,1,1)) if tex else (.45,.49,.49,1))
if pit:
    for g in('needle_spd','needle_rpm'): D[g]=(pit.rot(D[g][0],pit.TILT,pit.PIV[g]),)+D[g][1:]
    for g,(v,n,u,T) in D.items(): glass.append((v,T)) if g=='hudglass' else draw(v,T,u,tx['pit'],(1,1,1,1))
    sc=Image.open(os.environ['SCREENS']).convert('RGB'); sc=sc.transpose(Image.FLIP_TOP_BOTTOM); ts=ctx.texture(sc.size,3,sc.tobytes()); ts.build_mipmaps(); ts.anisotropy=16
    for v,uv in SCR: draw(v,[(0,1,2),(0,2,3)],uv,ts,(1.3,1.3,1.3,1))
ctx.enable(moderngl.BLEND); ctx.blend_func=moderngl.SRC_ALPHA,moderngl.ONE_MINUS_SRC_ALPHA; fb.depth_mask=False
for v,T in glass: draw(v,T,None,None,(.5,.7,.75,.06))
o=ctx.framebuffer([ctx.renderbuffer((W,HH),4)]); ctx.copy_framebuffer(o,fb); Image.frombytes('RGB',(W,HH),o.read(components=3)).transpose(Image.FLIP_TOP_BOTTOM).save(out)
