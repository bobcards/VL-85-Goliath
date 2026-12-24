# Second version of each part with skin torn away, shown once that part is badly hit. Frames, tanks and machinery stay.
import numpy as np
HOLES={'wall_L':[((-2.5,-1.5,1.4),(9,1.0,1.35)),((-2.5,-2.7,-4.5),(9,.55,.7))],'wall_R':[((2.5,-1.7,-1.6),(9,1.0,1.4)),((2.5,-.8,3.9),(9,.55,.7))],
 'wall_RL':[((-2.5,-1.3,-8.7),(9,.9,1.2))],'wall_RR':[((2.5,-1.1,-9.6),(9,.9,1.2))],'ROOT':[((.2,.8,-1.2),(1.0,9,1.4)),((-.6,.8,3.2),(.6,9,.7))],
 'gearbox_F':[((-1.0,1.05,9.3),(.95,.75,1.5)),((1.0,1.2,8.6),(.95,.55,.8))],'gearbox_R':[((1.0,1.45,-11.6),(.95,.85,1.6)),((-1.0,1.3,-12.4),(.95,.6,.9))],
 'sponson_L':[((-3.6,-3.3,-1.9),(1.1,.95,1.3)),((-3.6,-3.6,1.7),(1.1,.6,.7))],'sponson_R':[((3.6,-3.3,1.1),(1.1,.95,1.3)),((3.6,-3.6,-2.8),(1.1,.6,.7))],
 'cheek_L':[((-3.5,-3.4,5.9),(1.1,.8,1.1))],'cheek_R':[((3.5,-3.4,6.6),(1.1,.8,1.1))],
 'wing1_FL':[((-3.8,-1.1,2.5),(.95,.32,.85)),((-5.9,-1.2,1.6),(.45,.32,.5))],'wing1_FR':[((4.6,-1.1,2.2),(1.0,.32,.85))],
 'wing1_RL':[((-1.9,1.8,-10.2),(.4,.25,.8))],'wing1_RR':[((1.9,1.8,-10.4),(.4,.25,.8))],'tail':[((-1.6,-.1,-14.9),(.9,.7,.8))],
 'floor _F':[((2.5,-1.7,7.4),(.9,.95,1.2)),((-2.5,-2.6,6.6),(.9,.6,.8))],'roof_F':[((.3,.5,11.0),(.8,9,.6))],'floor_FF':[((-2.3,-1.9,10.6),(.9,.6,.35))]}
def split(v,n,u,T,near):
    """Cut the triangles close to a hole into small ones, so the edge can be ragged."""
    q=np.stack([np.c_[v,n,u][T[:,k]] for k in range(3)],1); done=[]
    for _ in range(5):
        L=np.max([np.linalg.norm(q[:,i,:3]-q[:,(i+1)%3,:3],axis=1) for i in range(3)],0); e=np.stack([near(q[:,k,:3]) for k in range(3)]+[near(q[:,:,:3].mean(1))]); far=e.max(0)<.6; q,L,e=q[~far],L[~far],e[:,~far]; m=(L>np.where(e.min(0)<1.25,.13,.3))&(e.min(0)<1.45)
        done.append(q[~m]); q=q[m]
        if not len(q): break
        a,b,c=q[:,0],q[:,1],q[:,2]; ab,bc,ca=(a+b)/2,(b+c)/2,(c+a)/2; q=np.concatenate([np.stack(k,1) for k in((a,ab,ca),(ab,b,bc),(ca,bc,c),(ab,bc,ca))])
    q=np.concatenate(done+[q]); return q
def build(P,KEEP):
    out={}
    for name,holes in HOLES.items():
        def near(p):
            d=np.full(len(p),9.)
            for k,(c,r) in enumerate(holes):
                e=(p-np.array(c))/np.array(r); s=k*2.1+c[2]
                rag=1+.13*np.sin(p[:,2]*7.3+s)*np.sin(p[:,1]*8.1+p[:,0]*6+s)+.08*np.sin(p[:,2]*17+p[:,1]*13+s)+.05*np.sin(p[:,2]*31-p[:,0]*23+s); d=np.minimum(d,np.linalg.norm(e,axis=1)/rag)
            return d
        L=[]
        for (v,n,u,T),k in zip(P[name],KEEP[name]):
            if k!='skin' or near(v).min()>4 : L.append((v,n,u,T)); continue
            q=split(v,n,u,np.asarray(T),near); q=q[near(q[:,:,:3].mean(1))>1]
            if not len(q): continue
            w=q.reshape(-1,8); d=near(w[:,:3]); h=np.clip(1-(d-1)/.35,0,1)**2; nn=w[:,3:6]/(np.linalg.norm(w[:,3:6],axis=1,keepdims=True)+1e-9)
            p=w[:,:3]; lift=.07*np.sin(p[:,2]*9+p[:,1]*11+p[:,0]*7)+.02      # the edge curls in and out
            key,i=np.unique(np.round(np.c_[p,nn,w[:,6:8]],5),axis=0,return_inverse=True); i=np.asarray(i).reshape(-1)
            f=np.zeros((len(key),4)); np.add.at(f,i,np.c_[nn*(h*lift)[:,None],np.ones(len(i))]); f=f[:,:3]/f[:,3:]
            L.append((key[:,:3]+f,key[:,3:6],key[:,6:8],i.reshape(-1,3)))
        out[name]=L
    return out
