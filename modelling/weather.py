# Ages the outside paint: darker and flatter, soot behind engines and jets, grease under the rotor heads, dirt on the belly, rain streaks, scuffs.
# weather.py <clean paint.jpg> <clean relief.png> <hull.bin> <out folder>
import sys,os,numpy as np,moderngl; from PIL import Image,ImageFilter
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import body
src,rel,hullbin,out,hitsrc=sys.argv[1:6]; N=2048; P=body.load(hullbin); os.makedirs(out,exist_ok=True)
ctx=moderngl.create_standalone_context(); pr=ctx.program(vertex_shader='#version 330\nin vec3 p;in vec3 n;in vec2 t;out vec3 A;out vec3 B;void main(){gl_Position=vec4(t*2-1,0,1);A=p;B=n;}',
 fragment_shader='#version 330\nin vec3 A;in vec3 B;layout(location=0) out vec4 a;layout(location=1) out vec4 b;void main(){a=vec4(A,1);b=vec4(B,1);}')
ta,tb=ctx.texture((N,N),4,dtype='f4'),ctx.texture((N,N),4,dtype='f4'); fb=ctx.framebuffer([ta,tb]); fb.use(); fb.clear(0,0,0,0)
for k,(v,n,u,t) in P.items():
    i=t.reshape(-1); ctx.vertex_array(pr,[(ctx.buffer(np.c_[v[i],n[i],u[i]].astype('f4').tobytes()),'3f 3f 2f','p','n','t')]).render()
def grab(t): return np.frombuffer(t.read(),'f4').reshape(N,N,4)[::-1]        # picture rows run top down
A,B=grab(ta),grab(tb); on=A[...,3]>.5; x,y,z=A[...,0],A[...,1],A[...,2]; ny=B[...,1]
# The nose belongs to the game's own cockpit shell and is not in hull.bin. It uses the same wrap-around paint, so carry the last row of the body forward over it.
A=A.copy(); B=B.copy(); on=on.copy(); body_=np.arange(N)<int(N*.75); full=on[:,int(N*.55):int(N*.90)].any(1); last=int(N*.90)
for r in np.where(body_&full)[0]:
    c=np.where(on[r,:last])[0]
    if len(c)<20: continue
    e=c[-1]; k=np.arange(e+1,N); k=k[~on[r,k]]; A[r,k]=A[r,e]; B[r,k]=B[r,e]; A[r,k,2]=-16.7+(k+.5)/N*35.; on[r,k]=True
x,y,z=A[...,0],A[...,1],A[...,2]; ny=B[...,1]
def noise(q,seed):
    f=np.floor(q).astype(np.int64); r=(q-f); r=r*r*(3-2*r); s=0
    def h(a,b,c): v=(a*73856093^b*19349663^c*83492791^seed*2654435761)&0xffffffff; v=((v^(v>>13))*1274126177)&0xffffffff; return ((v^(v>>16))&0xffff)/65535.
    for a in(0,1):
        for b in(0,1):
            for c in(0,1): s=s+h(f[...,0]+a,f[...,1]+b,f[...,2]+c)*(r[...,0] if a else 1-r[...,0])*(r[...,1] if b else 1-r[...,1])*(r[...,2] if c else 1-r[...,2])
    return s
def cloud(k,seed,o=3): q=np.stack([x*k[0],y*k[1],z*k[2]],-1); return sum(noise(q*2**i,seed+i)*.5**i for i in range(o))/sum(.5**i for i in range(o))
S=lambda a,b,v: np.clip((v-a)/(b-a),0,1)**2*(3-2*np.clip((v-a)/(b-a),0,1))
big=cloud((.5,.5,.35),1); fine=cloud((3,3,3),5); wind=cloud((2.2,2.2,.28),9); rain=cloud((2.,.22,5.),13)
def plume(cx,cy,cz,length,wide):      # hot gas from a pipe at (|x|,y,z), blown back along the body
    back=cz-z; r=np.sqrt((np.abs(x)-cx)**2+(y-cy)**2); w=wide*(1+back/length*1.4); return S(-.15,.5,back)*(1-S(length*.35,length,back))*np.exp(-(r/w)**2)
soot=np.maximum.reduce([plume(.45,1.1,8.5,5.5,.75),plume(.5,1.5,-11.4,4.5,.8),plume(2.3,1.4,-12.2,4.,1.)])*(.45+.85*wind)
hub=lambda cz,top: np.exp(-((z-cz)/1.0)**2)*S(top-2.6,top-.1,y)
grease=np.maximum(hub(10.3,2.7),hub(-10.7,4.5))*S(.42,.72,rain)
dirt=(1-S(-4.7,-3.2,y))*(.35+.9*big)+S(.2,-.8,ny)*.25
streak=S(.55,.8,rain)*S(-.15,.35,1-np.abs(ny))*S(-4.6,-1.,y)*.55
fade=S(.5,.95,ny)*S(.4,.75,big)       # sun on the top
f=np.ones((N,N,3)); mix=lambda f,c,a: f*(1-a[...,None])+np.array(c)*a[...,None]
f*=(.93+.14*big+.05*(fine-.5))[...,None]
f=mix(f,(1.1,1.09,1.05),fade*.35); f=mix(f,(.72,.66,.57),np.clip(dirt,0,1)*.55); f=mix(f,(.62,.60,.56),np.clip(streak,0,1)*.6)
f=mix(f,(.42,.36,.29),np.clip(grease,0,1)*.7); f=mix(f,(.17,.16,.15),np.clip(soot*1.05,0,1)*.78)
f[~on]=1; f*=.74
# spread each edge outwards a little so no clean rim shows at the seams
m=on.copy(); g=np.where(on[...,None],f,0)
for _ in range(6):
    c=sum(np.roll(m,s,a).astype(float) for s,a in((1,0),(-1,0),(1,1),(-1,1))); t=sum(np.roll(g,s,a) for s,a in((1,0),(-1,0),(1,1),(-1,1))); w=(~m)&(c>0); g[w]=t[w]/c[w][:,None]; m|=w
f=np.where(m[...,None],g,.74)
def up(q,W): return np.stack([np.asarray(Image.fromarray(q[...,k].astype('f4')).resize((W,W),Image.BILINEAR)) for k in range(q.shape[2])],-1)
def save(a,n,q=88): Image.fromarray(np.clip(a,0,255).astype('u1')).save(out+'/'+n,quality=q)
clean=np.asarray(Image.open(src).convert('RGB')).astype(float); W=clean.shape[0]; F=up(f,W); save(clean*F,'paint.jpg',90)
h=np.asarray(Image.open(hitsrc).convert('RGB')).astype(float); save(h*up(f,h.shape[0]),'paint_hit.jpg',88)
r=np.asarray(Image.open(rel).convert('RGB')).astype(float); d=up((np.clip(soot+dirt*.5+grease*.3,0,1)*on)[...,None],r.shape[0])[...,0]; r[...,2]*=.72*(1-.55*d); Image.fromarray(np.clip(r,0,255).astype('u1')).save(out+'/relief.png')
INK=np.zeros((W,W))
# ---- liveries: the clean paint recoloured where it is bare grey skin (writing, warnings, windows and metal keep their own colour), then aged the same way
H=lambda c: np.array([int(c[i:i+2],16) for i in(1,3,5)],float)
def blobs(k,seed,cut,soft=.012): n=cloud((k,k,k*.7),seed,3); return S(cut-soft,cut+soft,n)
def shards(k,seed,cut):       # straight-edged splinter: cells cut by slanted planes
    q=np.stack([(z+.6*y)*k,(y*.9-z*.45+np.abs(x)*.5)*k,np.zeros_like(z)],-1); g=np.floor(q).astype(np.int64); v=(g[...,0]*73856093^g[...,1]*19349663^seed*83492791)&0xffffffff; v=((v^(v>>13))*1274126177)&0xffffffff; tri=(q[...,0]%1+q[...,1]%1>1); return ((((v^(v>>16))&0xffff)/65535.+tri*.37)%1>cut).astype(float)
lay=lambda base,*l: [base:=mix(base,H(c),m) for c,m in l][-1]
flat=lambda c: np.ones((N,N,3))*H(c); belly=1-S(-3.3,-2.9,y+.25*(big-.5)); top=S(-.35,.05,y+.3*(big-.5))
SCHEMES={'gunship':lay(flat('#717880'),('#4e545b',top),('#858b91',belly)),
 'olive':lay(flat('#4b4f3c'),('#53563f',blobs(.5,71,.6,.1))),
 'woodland':lay(flat('#55603f'),('#5d4b38',blobs(.42,31,.55)),('#2b2d29',blobs(.5,47,.62))),
 'desert':lay(flat('#ad9673'),('#84694b',blobs(.40,53,.57)),('#c0ad8b',belly*.7)),
 'arctic':lay(flat('#cfd4d6'),('#8d979e',shards(.55,5,.62)),('#5f6970',shards(.55,9,.86))),
 'night':lay(flat('#2b2e32'),('#232629',blobs(.4,61,.55,.05)))}
lum=clean.mean(2); sat=clean.max(2)-clean.min(2); skin=np.median(lum[up(on[...,None].astype(float),W)[...,0]>.99]); ok=(1-S(38,70,sat))
bare=S(.30,.55,lum/skin)*ok; k_=W/1932; bare[int(1525*k_):int(1669*k_),int(658*k_):int(1233*k_)]=0; bare[int(1455*k_):int(1523*k_),int(936*k_):int(1233*k_)]=0; ageing=F/.74
for n,c in SCHEMES.items():
    if len(sys.argv)>6 and n not in sys.argv[6:]: continue
    C=up(c,W); shade=np.clip(lum/skin,0,1.12)[...,None]; a=C*shade; keep=clean*(.55 if n=='night' else .9); light=np.asarray(H('#8f959a') if n in('night',) else H('#1e2022'))
    a=a*bare[...,None]+keep*(1-bare[...,None])
    if n in('night','woodland','olive','gunship'):      # dark writing would vanish on dark paint: turn it light grey
        ink=(1-S(.18,.42,lum/skin))*ok*up((B[...,3:4]>.5).astype(float),W)[...,0]; mark=INK*ink; a=a*(1-mark[...,None])+np.array([128,132,130.])*(.62 if n=='night' else .95)*mark[...,None]
    door=np.s_[int(.90*W)-24:int(.90*W)+24,int(.91*W)-24:int(.91*W)+24]; a[door]=C[int(.88*W) if False else 0,0]*0+np.array(H({'gunship':'#858b91','olive':'#4b4f3c','woodland':'#55603f','desert':'#b9a581','arctic':'#cfd4d6','night':'#2b2e32','rescue':'#d3d6d6'}[n]))
    save(a*np.where(on.any(),ageing,1),'livery_'+n+'.jpg',84)
print('covered %.0f%% of the paint, skin level %.0f'%(on.mean()*100,skin))
