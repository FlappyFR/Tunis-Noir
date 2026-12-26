import numpy as np, os, sys
D=os.environ.get('LAFAN','./')
def lire(p):
    noms=[];par=[];off=[];can=[];pile=[];fin=False
    with open(p) as f:
        for l in f:
            w=l.split()
            if not w: continue
            if w[0] in('ROOT','JOINT'): noms.append(w[1]);par.append(pile[-1] if pile else -1);off.append(None);can.append(None)
            elif w[0]=='End': fin=True
            elif w[0]=='{': pile.append(-2 if fin else len(noms)-1)
            elif w[0]=='}':
                if pile.pop()==-2: fin=False
            elif w[0]=='OFFSET' and not fin: off[-1]=[float(x) for x in w[1:]]
            elif w[0]=='CHANNELS': can[-1]=w[2:]
            elif w[0]=='Frames:': n=int(w[1])
            elif w[0]=='Frame': dt=float(w[2]); break
        d=np.fromstring(f.read(),sep=' ',dtype=np.float64) if False else np.array(f.read().split(),dtype=np.float64)
    d=d.reshape(n,-1)
    return noms,par,np.array(off),can,d,dt
def qaxe(ax,a):
    h=np.radians(a)*.5; q=np.zeros(a.shape+(4,)); q[...,'XYZ'.index(ax)]=np.sin(h); q[...,3]=np.cos(h); return q   # xyzw
def qm(a,b):
    ax,ay,az,aw=[a[...,i] for i in range(4)]; bx,by,bz,bw=[b[...,i] for i in range(4)]
    return np.stack([aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz],-1)
def qr(q,v):
    u=q[...,:3]; t=2*np.cross(u,v); return v+q[...,3:4]*t+np.cross(u,t)
def qi(q): return q*np.array([-1,-1,-1,1.])
def fk(noms,par,off,can,d):
    n=len(d); c=0; L=np.zeros((n,len(noms),4)); P=None
    for j,ch in enumerate(can):
        q=np.zeros((n,4)); q[:,3]=1; pos=np.zeros((n,3)); ap=False
        for k in ch:
            v=d[:,c]; c+=1
            if k.endswith('position'): pos[:,'XYZ'.index(k[0])]=v; ap=True
            else: q=qm(q,qaxe(k[0],v))
        L[:,j]=q
        if ap and par[j]<0: P=pos
    W=np.zeros_like(L); X=np.zeros((n,len(noms),3))
    for j,p in enumerate(par):
        if p<0: W[:,j]=L[:,j]; X[:,j]=P
        else: W[:,j]=qm(W[:,p],L[:,j]); X[:,j]=X[:,p]+qr(W[:,p],np.broadcast_to(off[j],(n,3)))
    return L,W,X
def lisser(x,k):
    if k<2: return x
    n=np.ones(k)/k; p=k//2
    y=np.pad(x,[(p,k-1-p)]+[(0,0)]*(x.ndim-1),mode='edge')
    return np.apply_along_axis(lambda a:np.convolve(a,n,'valid'),0,y)
if __name__=='__main__':
    os.makedirs(D+'npz',exist_ok=True)
    fs=sorted(os.listdir(D+'bvh')); i,m=int(sys.argv[1]),int(sys.argv[2])
    for f in fs[i::m]:
        noms,par,off,can,d,dt=lire(D+'/bvh/'+f); L,W,X=fk(noms,par,off,can,d)
        np.savez(D+'npz/'+f[:-4],noms=noms,par=par,off=off,L=L.astype('f4'),W=W.astype('f4'),X=(X/100).astype('f4'),dt=dt)
