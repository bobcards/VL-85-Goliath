# Top-view line drawing and one silhouette per part, for the damage picture and cockpit screen. Writes Assets/status.bin
import sys,pickle,struct,io,math,numpy as np
from PIL import Image,ImageDraw,ImageFilter
pk,assets,prev=sys.argv[1:4]; N=1024; SPAN=36.4; ZC=.7   # metres across the picture, z in the middle
F,A,NK,ZE=pickle.load(open(pk+'/final.pkl','rb')); C,_=pickle.load(open(pk+'/cockpit.pkl','rb'))
def fz(v):   # same shift as the mod gives the cockpit
    q=np.array(v,float); q[:,2]+=np.clip(q[:,2],-2.9,3.3)*4/6.2; return q
tri=[]
for k,l in F.items():
    for v,n,uv,T in l: tri.append((k,np.asarray(v,float),np.asarray(T)))
glass=[]
for p,v,T,uv,mat,tex,col,on in C:
    n=p.split('/')[-1].lower()
    if n.endswith('_int'): continue
    if 'glass' in n: glass.append((fz(v),np.asarray(T)))
    if mat=='QuadVTOL1_skin' or 'glass' in n: tri.append(('nose' if '/nose' in p else 'cockpit',fz(v),np.asarray(T)))
names=[]; Z=np.full((N,N),-99.); I=np.full((N,N),-1); 
def px(v): return np.c_[N/2+v[:,0]*N/SPAN,N/2-(v[:,2]-ZC)*N/SPAN]
tri=[q for q in tri if q[0][:4] not in('cap_','gear') or q[0].startswith('gearbox')]
for k,v,T in tri:
    if k not in names: names.append(k)
    i=names.index(k); P=px(v)
    for t in T:
        a,b,c=P[t]; x0,y0=np.floor(np.min([a,b,c],0)).astype(int); x1,y1=np.ceil(np.max([a,b,c],0)).astype(int)
        d=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(d)<1e-9: continue
        x0,y0=max(x0,0),max(y0,0); x1,y1=min(x1,N-1),min(y1,N-1); 
        if x1<x0 or y1<y0: continue
        X,Y=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1))
        w0=((b[1]-c[1])*(X-c[0])+(c[0]-b[0])*(Y-c[1]))/d; w1=((c[1]-a[1])*(X-c[0])+(a[0]-c[0])*(Y-c[1]))/d; w2=1-w0-w1
        h=w0*v[t[0],1]+w1*v[t[1],1]+w2*v[t[2],1]; ok=(w0>=-.001)&(w1>=-.001)&(w2>=-.001)&(h>Z[y0:y1+1,x0:x1+1]); Z[y0:y1+1,x0:x1+1][ok]=h[ok]; I[y0:y1+1,x0:x1+1][ok]=i
def M(v): q=px(np.array([[v[0],0,v[1]]]))[0]; return q[0],q[1]
def shape(fn): im=Image.new('L',(N,N)); fn(ImageDraw.Draw(im)); return np.asarray(im)>127
def poly(pts): return shape(lambda d:d.polygon([M(p) for p in pts],fill=255))
def disc(z,r): x,y=M((0,z)); R=r*N/SPAN; return shape(lambda d:d.ellipse((x-R,y-R,x+R,y+R),fill=255))
part={}
for i,n in enumerate(names): part[n]=I==i
def box(x0,x1,z0,z1): return poly([(x0,z0),(x1,z0),(x1,z1),(x0,z1)])
for s,g in(('L',-1),('R',1)):
    part['jet_'+s]=poly([(g*(3.22+a*.855),-10.2+(z+10.2)*.855) for a,z in((-.7,-8.1),(-.95,-8.9),(-.95,-11.2),(-.5,-12.6),(.5,-12.6),(.95,-11.2),(.95,-8.9),(.7,-8.1))])
    part['engine_F'+s]=box(*sorted((g*.15,g*1.05)),8.3,10.9); part['engine_R'+s]=box(*sorted((g*.15,g*1.15)),-13.0,-10.2)
    # lower and side panels are hidden from above, so they show as strips along the edge
    part['sponson_'+s]=box(*sorted((g*2.45,g*3.8)),-9.9,-0.1); part['cheek_'+s]=box(*sorted((g*2.45,g*3.8)),4.4,11)
    part['wall_'+s]=box(*sorted((g*1.75,g*2.62)),-5.9,5.2); part['wall_R'+s]=box(*sorted((g*1.75,g*2.62)),-14.8,-5.9)
R=4.1; discs={'rotor_F':10.3,'rotor_R':-10.7}
for k,z in discs.items(): part[k]=disc(z,R)&~disc(z,R-.75)|disc(z,.75)
part['HeavyLiftTandem1']=part.pop('ROOT')
part['ramp']=box(-1.7,1.7,-15.6,-13.3); part['floor_FF']=box(-.9,.9,11.2,12.3)
for k in('ramp_upper','floor','floor _F','wing1_RL','wing1_RR'):
    if k in part and k.startswith('wing1_R'): g=-1 if k[-1]=='L' else 1; part[k]=box(*sorted((g*1.2,g*2.5)),-11.6,-9.0)
    elif k in part: part.pop(k)
part={k:v for k,v in sorted(part.items(),key=lambda q:(q[0].startswith('rotor'),-q[1].sum())) if v.sum()>150}
# line drawing: edges between parts and sharp steps in height
hull=I>=0; J=I.copy(); e=np.zeros((N,N),bool); H=np.where(hull,Z,-9)
for ax in(0,1):
    d=np.abs(np.diff(H,axis=ax))>.5; q=np.diff(J,axis=ax)!=0; m=d|q
    if ax==0: e[1:]|=m
    else: e[:,1:]|=m
im=Image.new('L',(N,N)); im.paste(255,mask=Image.fromarray((e*255).astype('u1'))); d=ImageDraw.Draw(im)
def outline(m,w=2):
    global im; a=Image.fromarray((m*255).astype('u1')); ed=np.asarray(a.filter(ImageFilter.MaxFilter(2*w-1)))!=np.asarray(a); b=np.asarray(im).copy(); b[ed]=255; im=Image.fromarray(b)
for s in'LR': outline(part['jet_'+s]); 
d=ImageDraw.Draw(im)
for k,z in discs.items():
    x,y=M((0,z)); r=R*N/SPAN; d.ellipse((x-r,y-r,x+r,y+r),outline=255,width=2); q=.75*N/SPAN; d.ellipse((x-q,y-q,x+q,y+q),outline=255,width=2)
    for a in range(4):
        t=math.radians(a*90+45); c,s=math.cos(t),math.sin(t); wv=.2*N/SPAN
        for o in(-wv,wv): d.line((x+c*q-s*o,y+s*q+c*o,x+c*r-s*o,y+s*r+c*o),fill=255,width=2)
line=im.filter(ImageFilter.MaxFilter(3))
def sil(m): return Image.fromarray((m*255).astype('u1')).resize((256,256),Image.LANCZOS)
allm=np.any([m for m in part.values()],0)|hull
def png(l,bg):   # additive picture for the outline, white with see-through edges for the parts
    b=io.BytesIO(); (Image.merge('RGBA',[l,l,l,Image.new('L',l.size,255)]) if bg else Image.merge('RGBA',[Image.new('L',l.size,255)]*3+[l])).save(b,'PNG',optimize=True); return b.getvalue()
out=[('#outline',png(line,1)),('#shape',png(sil(allm),0))]+[(k,png(sil(v),0)) for k,v in part.items()]
with open(assets+'/status.bin','wb') as f:
    f.write(struct.pack('<i',len(out)))
    for k,b in out: k=k.encode(); f.write(struct.pack('<i',len(k))+k+struct.pack('<i',len(b))+b)
print(sum(len(b) for _,b in out),[k for k,_ in out])
sh=Image.new('RGB',(1640,1024),(30,30,30)); sh.paste(line.convert('RGB'),(0,0)); ov=np.zeros((N,N,3)); rng=np.random.default_rng(4)
for k,v in part.items(): ov[v]=ov[v]*.45+rng.uniform(60,255,3)*.55
sh.paste(Image.fromarray(ov.astype('u1')).resize((600,600)),(1034,0)); sh.paste(sil(allm).convert('RGB'),(1034,640)); sh.save(prev)
# battle-worn paint: soot streaks, holes and bare metal; the swatch strip at the edge is left alone
P=Image.open(assets+'/paint.jpg').convert('RGB'); W,Hh=P.size; a=np.asarray(P).astype(float); r=np.random.default_rng(9)
small=lambda n:np.asarray(Image.fromarray((r.random((n,n))*255).astype('u1')).resize((W,Hh),Image.BICUBIC)).astype(float)/255
n=.5*small(14)+.3*small(40)+.2*small(120); soot=np.clip((n-.40)/.22,0,1)[...,None]*.78; b=a*(1-soot)+np.array([14,12,11])*soot
hi=Image.fromarray(b.astype('u1')); d=ImageDraw.Draw(hi)
for _ in range(900):
    x,y=r.uniform(0,W),r.uniform(0,Hh); q=r.uniform(2,6)*W/4096*1.6; d.ellipse((x-q*2,y-q*2,x+q*2,y+q*2),fill=(120,118,112)); d.ellipse((x-q,y-q,x+q,y+q),fill=(6,6,6))
b=np.asarray(hi).copy(); u=int(Hh*.745); k=int(W*.07); b[u:int(Hh*.775),:k]=np.asarray(P)[u:int(Hh*.775),:k]; Image.fromarray(b).resize((W//2,Hh//2),Image.LANCZOS).save(assets+'/paint_hit.jpg',quality=84); print(W,Hh)
