# Stencils on the skin, and sharp little service placards, caps and sockets for the ground crew.
import numpy as np, hull
from PIL import Image,ImageDraw,ImageFont
BAHN='C:/Windows/Fonts/bahnschrift.ttf'; BOLD='C:/Windows/Fonts/arialbd.ttf'
WHITE=(214,216,208); BLACK=(30,32,33); RED=(150,40,34); YELLOW=(196,164,48); GREEN=(58,92,66); BLUE=(48,76,112); GREY=(150,156,152)
def font(h,f=BAHN):
    q=ImageFont.truetype(f,int(h))
    if f==BAHN: q.set_variation_by_name('Bold SemiCondensed')
    return q
def stencil(text,h=200):
    """Text mask with the little bridges a cut stencil leaves."""
    f=font(h); w=int(f.getlength(text))+h; m=Image.new('L',(w,int(h*1.3)),0); d=ImageDraw.Draw(m); x=h/2
    for c in text:
        d.text((x,0),c,font=f,fill=255); l=f.getlength(c)
        if c in 'OD0QABPR4689': d.rectangle([x+l*.5-h*.028,0,x+l*.5+h*.028,h*1.3],fill=0)
        x+=l
    return m.crop(m.getbbox())
def on_skin(im,z,y,h,mask,col,fr=None,k=.86):
    """Paints a mask on both sides of the body, reading the right way round on each. z,y = middle, h = height in metres."""
    B=hull.TS*.75; ppm=hull.TS/(hull.ZB-hull.ZA); w=h*mask.size[0]/mask.size[1]
    f0,f1=fr if fr else (hull.frac(z,y-h/2),hull.frac(z,y+h/2)); a=f0*B; b=f1*B; W=max(1,round(w*ppm)); H=max(1,round(b-a)); x=round((z-hull.ZA)*ppm-W/2); q=mask.resize((W,H),Image.LANCZOS).point(lambda v:int(v*k))
    ink=Image.new('RGB',(W,H),col); r=q.transpose(Image.FLIP_TOP_BOTTOM); l=q.transpose(Image.FLIP_LEFT_RIGHT); im.paste(ink,(x,round(a)),r); im.paste(ink,(x,round(B-b)),l)
def arrow(h=200):
    m=Image.new('L',(int(h*1.6),h),0); d=ImageDraw.Draw(m); d.rectangle([0,h*.32,h*.95,h*.68],fill=255); d.polygon([(h*.85,0),(h*1.6,h/2),(h*.85,h)],fill=255); return m
SPOTS={}      # where each stencil ended up after looking for clean skin
WORDS={'GOLIATH':('GOLIATH',-9.6,.02,.40),'85-0417':('85-0417',6.45,-.52,.36),'MAX LOAD':('MAX LOAD 45,000 KG',-.55,-.50,.19)}
def skin(im):
    s=stencil
    for k,(z,y,h) in SPOTS.items(): on_skin(im,z,y,h,s(WORDS[k][0]),BLACK)
    for z in(-5.0,0.,6.6): on_skin(im,z,0,.24,s('NO STEP'),BLACK,(.452,.452+.24/17.4))
    ppm=hull.TS/(hull.ZB-hull.ZA); d=ImageDraw.Draw(im); B=hull.TS*.75      # walkway edges along the roof, broken where a tower stands
    for z in np.arange(-5.4,4.8,.6):
        for f in(.425,.575): x=(z-hull.ZA)*ppm; d.rectangle([x,f*B-3,x+.36*ppm,f*B+3],fill=(44,47,48))
# ---- placards: name -> (width m, height m, background, lines, symbol)
HULL=(121,129,129); INK=(44,48,49); DRED=(112,44,38); OCHRE=(128,108,48)      # quiet: dark lettering on hull grey, colour only for fuel and rescue
CARDS={
 'fuel':(.62,.36,DRED,['FUEL','JET A-1'],'pump'),
 'ground':(.40,.20,INK,['GROUND'],'earth'),
 'power':(.40,.20,INK,['28 V DC'],None),
 'jack':(.26,.26,INK,['JACK'],'jack'),
 'h1':(.62,.42,WHITE,['ENGINE','OIL'],'drop'),
 'h2':(.62,.42,WHITE,['HYD','PUMP'],'wrench'),
 'h3':(.62,.42,WHITE,['MAIN','FUSES'],'bolt'),
 'h4':(.62,.42,WHITE,['FLIGHT','COMPUTER'],'wrench'),
 'rescue':(.66,.42,YELLOW,['RESCUE','DOOR'],'arrow'),
 'rescueL':(.66,.42,YELLOW,['RESCUE','DOOR'],'arrowL'),
 'danger':(.95,.42,RED,['DANGER','ROTORS'],'tri'),
 'xmsn':(.66,.42,WHITE,['GEARBOX','OIL 38 L'],'drop'),
 'ramp':(.86,.46,YELLOW,['RAMP','MAX 45 T'],'tri'),
 'fire':(.46,.40,RED,['FIRE','ACCESS'],None),
}
PPM=330; UVS={}
def symbol(d,k,x,y,s,c):
    if k=='pump': d.rectangle([x+s*.12,y+s*.08,x+s*.6,y+s*.95],fill=c); d.rectangle([x+s*.2,y+s*.18,x+s*.52,y+s*.4],fill=HULL); d.line([x+s*.6,y+s*.5,x+s*.78,y+s*.5,x+s*.78,y+s*.8,x+s*.92,y+s*.8,x+s*.92,y+s*.35,x+s*.74,y+s*.15],fill=c,width=max(3,int(s*.07)))
    if k=='earth':
        w=max(3,int(s*.08)); d.line([x+s*.5,y+s*.05,x+s*.5,y+s*.5],fill=c,width=w); [d.line([x+s*a,y+s*b,x+s*(1-a),y+s*b],fill=c,width=w) for a,b in((.08,.5),(.24,.69),(.4,.88))]
    if k=='bolt': d.polygon([(x+s*.6,y),(x+s*.15,y+s*.58),(x+s*.45,y+s*.58),(x+s*.35,y+s),(x+s*.85,y+s*.38),(x+s*.54,y+s*.38)],fill=c)
    if k=='drop': d.polygon([(x+s*.5,y+s*.02),(x+s*.2,y+s*.55),(x+s*.8,y+s*.55)],fill=c); d.ellipse([x+s*.17,y+s*.33,x+s*.83,y+s*.98],fill=c)
    if k=='jack': d.polygon([(x+s*.5,y+s*.05),(x+s*.05,y+s*.95),(x+s*.95,y+s*.95)],fill=c)
    if k=='tri': d.polygon([(x+s*.5,y+s*.03),(x,y+s*.95),(x+s,y+s*.95)],outline=c,width=max(3,int(s*.09))); d.rectangle([x+s*.45,y+s*.34,x+s*.55,y+s*.66],fill=c); d.rectangle([x+s*.45,y+s*.74,x+s*.55,y+s*.84],fill=c)
    if k=='wrench': w=int(s*.17); d.line([x+s*.24,y+s*.78,x+s*.68,y+s*.32],fill=c,width=w); d.ellipse([x+s*.52,y+s*.04,x+s*.96,y+s*.48],fill=c); d.ellipse([x+s*.68,y-s*.02,x+s*.98,y+s*.26],fill=WHITE); d.ellipse([x+s*.12,y+s*.66,x+s*.36,y+s*.9],fill=c)
    if k=='arrowL': d.rectangle([x+s*.45,y+s*.34,x+s,y+s*.66],fill=c); d.polygon([(x+s*.5,y+s*.08),(x,y+s*.5),(x+s*.5,y+s*.92)],fill=c)
    if k=='arrow': d.rectangle([x,y+s*.34,x+s*.55,y+s*.66],fill=c); d.polygon([(x+s*.5,y+s*.08),(x+s,y+s*.5),(x+s*.5,y+s*.92)],fill=c)
def cards(im=None):
    """Packs every placard into a spare corner of the paint; draws them when given the picture."""
    x0,y0,x1=1400,3090,2660; x,y,row=x0,y0,0
    for k,(w,h,bg,lines,sy) in CARDS.items():
        W,H=int(w*PPM),int(h*PPM)
        if x+W>x1: x=x0; y+=row+8; row=0
        UVS[k]=(x+2,y+2,x+W-2,y+H-2); row=max(row,H)
        if im is not None:
            quiet=k in('fuel','ground','power','jack'); fg=bg if quiet else BLACK if bg in(WHITE,YELLOW) else WHITE; q=Image.new('RGB',(W,H),HULL if quiet else bg); d=ImageDraw.Draw(q); m=8 if quiet else 16; tx=m; tw=W-2*m
            if not quiet:
                d.rounded_rectangle([5,5,W-6,H-6],10,outline=fg,width=4)
                for cx,cy in((12,12),(W-13,12),(12,H-13),(W-13,H-13)): d.ellipse([cx-4,cy-4,cx+4,cy+4],fill=(96,100,100))
            if k=='jack': s=int(H*.56); symbol(d,sy,(W-s)//2,16,s,fg); ty=16+s+4; th=H-ty-14
            else:
                ty=m-2; th=H-2*m+4
                if sy: s=int(min(H*.62,W*.27)); symbol(d,sy,m,(H-s)//2,s,fg); tx+=s+12; tw-=s+12
            big=1.7 if len(lines)>2 else 1.15 if len(lines)>1 else 1; unit=th/(big+len(lines)-1) if len(lines)>1 else th
            for i,t in enumerate(lines):
                hh=unit*(big if i==0 else 1); f=font(hh*.82); l=f.getlength(t); f=font(hh*.82*min(1,tw/l)); b=d.textbbox((0,0),t,font=f); d.text((tx+(tw-(b[2]-b[0]))/2-b[0],ty+(hh-(b[3]-b[1]))/2-b[1]),t,font=f,fill=fg); ty+=hh
            im.paste(q,(x,y))
        x+=W+8
    assert y+row<3828,(y+row)
class Side:
    """Looks at the finished right side straight on: how far out the surface is, what is painted there, and where nothing may be placed."""
    Z0,Y0,Q=-17.,-5.,100      # 1 cm squares
    def __init__(o,P):
        import moderngl,detail
        global ON; ON=False; n=len(detail.LINES); pic=np.asarray(hull.paint().convert('L')).astype(float); del detail.LINES[n:]; ON=True
        o.names=[n for n in P if not n.startswith('gearDoor')]; D=[]
        for k,n in enumerate(o.names):
            for v,_,uv,t in P[n]:
                t=np.asarray(t).reshape(-1); uv=np.broadcast_to(np.asarray(uv,float),(len(v),2)); D.append(np.c_[np.asarray(v)[t],uv[t],np.full(len(t),k+1.)])
        D=np.concatenate(D).astype('f4'); W,H=3500,950; c=moderngl.create_standalone_context(); c.enable(moderngl.DEPTH_TEST)
        g=c.program(vertex_shader='#version 330\nin vec3 p;in vec2 t;in float k;out vec4 o_;out float x;void main(){gl_Position=vec4((p.z+17.)/17.5-1.,(p.y+5.)/4.75-1.,-p.x/12.,1);o_=vec4(p.x,t,k);}',fragment_shader='#version 330\nin vec4 o_;out vec4 f;void main(){f=o_;}')
        fb=c.framebuffer(c.texture((W,H),4,dtype='f4'),c.depth_renderbuffer((W,H))); fb.use(); fb.clear(0,0,0,0); c.vertex_array(g,[(c.buffer(D.tobytes()),'3f 2f 1f','p','t','k')]).render(); a=np.frombuffer(fb.read(components=4,dtype='f4'),'f4').reshape(H,W,4).astype(float); c.release()
        o.x=a[...,0]; o.k=np.rint(a[...,3]).astype(int); T=hull.TS; L=pic[np.clip((a[...,2]*T).astype(int),0,T-1),np.clip((a[...,1]*T).astype(int),0,T-1)]
        step=np.zeros((H,W),bool)
        for ax in(0,1):
            q=np.moveaxis(o.x,ax,0); e=np.zeros_like(q); e[2:-2]=abs(q[4:]-2*q[2:-2]+q[:-4]); step|=np.moveaxis(e>.007,0,ax)
            m=np.moveaxis(o.k,ax,0); f=np.zeros(m.shape,bool); f[1:]=m[1:]!=m[:-1]; step|=np.moveaxis(f,0,ax)
        step|=o.k==0; o.hard=o.sum(o.grow(step|(L<70),3)); o.soft=o.sum(o.grow(step|(L<96),2))      # hard: edges, bolts, plates, glass; soft: painted joints as well
        o.taken=np.zeros((H,W),bool)
    @staticmethod
    def grow(m,n):
        for _ in range(n): q=m.copy(); q[1:]|=m[:-1]; q[:-1]|=m[1:]; q[:,1:]|=m[:,:-1]; q[:,:-1]|=m[:,1:]; m=q
        return m
    @staticmethod
    def sum(m): return np.pad(np.cumsum(np.cumsum(m.astype(np.int64),0),1),((1,0),(1,0)))
    def find(o,name,z,y,w,h,reach=(1.,.5),sizes=(1.,.85,.7,.6),seams=False):
        """Closest clean spot to z,y; shrinks the label only if nothing fits."""
        T=o.sum(o.taken); bad=o.hard if seams else o.soft
        for f in sizes:
            a,b=int(w*f*o.Q/2)+2,int(h*f*o.Q/2)+2; ci,cj=int((y-o.Y0)*o.Q),int((z-o.Z0)*o.Q); ry,rz=int(reach[1]*o.Q),int(reach[0]*o.Q); I,J=np.meshgrid(np.arange(max(b,ci-ry),min(949-b,ci+ry)),np.arange(max(a,cj-rz),min(3499-a,cj+rz)),indexing='ij')
            R=lambda S:S[I+b,J+a]-S[I-b,J+a]-S[I+b,J-a]+S[I-b,J-a]; ok=(R(bad)==0)&(R(T)==0)
            if not ok.any(): continue
            d=np.where(ok,(I-ci)**2+(J-cj)**2,1<<40) if not seams else np.where(ok,(I-ci)**2+(J-cj)**2+R(o.soft)*4,1<<40); n=np.unravel_index(np.argmin(d),d.shape); i,j=I[n],J[n]; o.taken[i-b-4:i+b+4,j-a-4:j+a+4]=True
            print('MARK %-9s at z=%.2f y=%.2f size %.2f, moved %.2f m'%(name,j/o.Q+o.Z0,i/o.Q+o.Y0,f,np.hypot(i-ci,j-cj)/o.Q)); return j/o.Q+o.Z0,i/o.Q+o.Y0,f
        print('MARK NO CLEAN SPOT for',name,'- left off'); return None
ON=True
def fit(E,tube,box):
    """Fixes the placards, filler caps and sockets to the outside of the aircraft, both sides, on clean skin only."""
    cards(); put,P=E['put'],E['P']; T=hull.TS; S=Side(P); SPOTS.clear()
    def out(z,y): i,j=int((y-S.Y0)*S.Q),int((z-S.Z0)*S.Q); k=S.k[i,j]; return (S.x[i,j],S.names[k-1]) if k else (None,None)
    for k,(t,z,y,h) in WORDS.items():
        m=stencil(t); r=S.find(k,z,y,h*m.size[0]/m.size[1],h,(1.8,.6),(1.,.9,.8),seams=k!='MAX LOAD')
        if r: SPOTS[k]=(r[0],r[1],h*r[2])
    other=lambda n:n[:-1]+'L' if n[-1]=='R' and n not in('gearbox_R','cap_R') else {'wall_RR':'wall_RL'}.get(n,n)
    def card(k,z,y,lift=.006,reach=(.9,.5)):
        w,h=CARDS[k][:2]; r=S.find(k,z,y,w,h,reach)
        if r is None: return
        z,y,f=r; w*=f; h*=f; zs=np.linspace(z-w/2,z+w/2,5); ys=np.linspace(y-h/2,y+h/2,5); part=out(z,y)[1]; X=np.array([[out(a,b)[0] or np.nan for b in ys] for a in zs]).astype(float)
        if part is None or np.isnan(X).any(): print('MARK no skin for',k,z,y); return
        if np.ptp(X)>.45: print('MARK uneven spot for',k,'%.2f'%np.ptp(X)); return
        # one flat-ish sheet: best straight plane, pushed out until nothing pokes through
        A=np.c_[np.repeat(zs-z,5),np.tile(ys-y,5),np.ones(25)]; r=X.ravel(); c=np.linalg.lstsq(A,r,rcond=None)[0]; res=(r-A@c).max(); X=(A@c).reshape(5,5)+res+lift if res<.03 else X+lift
        g=np.stack([X,np.tile(ys,(5,1)),np.repeat(zs[:,None],5,1)],2); v,t=hull.grid(g,closed=False); n=np.tile([1,-c[1],-c[0]],(25,1)); n=n/np.linalg.norm(n,axis=1,keepdims=True); x0,y0,x1,y1=UVS[k]; a=(v[:,2]-zs[0])/w; b=1-(v[:,1]-ys[0])/h
        put(part,v,t,np.c_[x0+a*(x1-x0),y0+b*(y1-y0)]/T,n=n); x0,y0,x1,y1=UVS.get(k+'L',UVS[k]); put(other(part),v*[-1,1,1],t,np.c_[x1-a*(x1-x0),y0+b*(y1-y0)]/T,n=n*[-1,1,1])
    def cap(z,y,r,uv,rim,proud=.05):
        q=S.find('cap',z,y,r*2.7,r*2.7,(.6,.3),(1.,))
        if q is None: return
        z,y=q[:2]; x,part=out(z,y)
        if x is None: print('MARK no skin for cap',z,y); return
        for g in(1,-1):
            n=part if g>0 else other(part); tube(n,[(g*(x-.12),y,z),(g*(x+proud*.5),y,z)],r*1.28,rim,22); tube(n,[(g*x,y,z),(g*(x+proud),y,z)],r,uv,22); box(n,(g*(x+proud+.012),y,z),(.024,r*.34,r*1.5),rim)
    return card,cap
