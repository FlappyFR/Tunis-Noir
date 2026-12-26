# Gestes fabriques a la main : quelques poses cles, completees par l'IK, avec un peu de vie prise a une vraie capture.
# Une cle : {"t": secondes, "pose": [prise, image] (defaut : la cle precedente ou "base"), "bassin": [x,y,z], "rot": {os: [x,y,z]},
#            "mains": {"G": [x,y,z], "D": ...}, "coudes": {"G": [x,y,z]}, "paumes": {"G": [x,y,z,w en degres]}, "pieds": {"G": [x,y,z,cap]}, "genoux": {...}, "traj": [x,z,cap] ou [x,z,cap,y]}
# Tout est dans le repere Unity du personnage : x droite, y haut, z devant ; angles en degres comme dans l'inspecteur.
# "rot" s'ajoute a la pose de depart. Les pieds restent ou ils sont si on ne les deplace pas.
import numpy as np
from bvh import qm, qr, qi

def norm(q): return q/np.linalg.norm(q,axis=-1,keepdims=True)
def axe(v,a):
    v=np.asarray(v,float); v=v/max(np.linalg.norm(v),1e-9); return np.r_[v*np.sin(a/2),np.cos(a/2)]
def euler(e):                           # ordre d'Unity : z, puis x, puis y
    x,y,z=np.radians(e); q=qm(axe([0,1,0],y),qm(axe([1,0,0],x),axe([0,0,1],z))); return q*np.array([1,-1,-1,1.])
def V(p): return np.asarray(p,float)*np.array([-1,1,1.])
def entre(a,b):
    a=a/np.linalg.norm(a); b=b/np.linalg.norm(b); w=1+a@b
    if w<1e-6: return axe(np.cross(a,[0,1,0.1]),np.pi)
    return norm(np.r_[np.cross(a,b),w])

class Corps:
    def __init__(s,noms,par,off): s.noms=noms; s.par=par; s.off=off; s.i={n:k for k,n in enumerate(noms)}
    def fk(s,q,h):
        W=np.zeros_like(q); X=np.zeros((len(q),3))
        for j,p in enumerate(s.par):
            if p<0: W[j]=q[j]; X[j]=h
            else: W[j]=qm(W[p],q[j]); X[j]=X[p]+qr(W[p],s.off[j])
        return W,X
    def tourner(s,q,h,os,r):            # rotation dans le repere du personnage, autour de l'os
        W,_=s.fk(q,h); j=s.i[os]; p=s.par[j]; w=qm(r,W[j]); q[j]=w if p<0 else qm(qi(W[p]),w)
    def orienter(s,q,h,os,w):
        W,_=s.fk(q,h); j=s.i[os]; q[j]=qm(qi(W[s.par[j]]),w)
    def deux_os(s,q,h,a,b,c,cible,pli=None,ext=.995):
        W,X=s.fk(q,h); A,B,C=X[s.i[a]],X[s.i[b]],X[s.i[c]]; ab=np.linalg.norm(B-A); bc=np.linalg.norm(C-B)
        v=cible-A; d=np.clip(np.linalg.norm(v),abs(ab-bc)+.01,(ab+bc)*ext); v=v/max(np.linalg.norm(v),1e-9)
        g=(B-A)-v*((B-A)@v) if pli is None else pli-v*(pli@v); g=g/max(np.linalg.norm(g),1e-9)
        k=np.clip((ab*ab+d*d-bc*bc)/(2*ab*d),-1,1); nb=A+v*ab*k+g*ab*np.sqrt(max(0,1-k*k))
        s.tourner(q,h,a,entre(B-A,nb-A)); W,X=s.fk(q,h); s.tourner(q,h,b,entre(X[s.i[c]]-X[s.i[b]],A+v*d-X[s.i[b]]))

COTE={'G':'Left','D':'Right'}
def appliquer(c,q,h,k):
    q=q.copy(); h=h.copy(); W0,X0=c.fk(q,h); pieds=k.get('pieds',{})
    if 'bassin' in k: h=h+V(k['bassin'])
    for os,e in k.get('rot',{}).items():
        for o in (['Left'+os[1:],'Right'+os[1:]] if os[0]=='*' else [os]): 
            ee=np.array(e,float)*(np.array([1,-1,-1]) if os[0]=='*' and o.startswith('Left') else 1); c.tourner(q,h,o,euler(ee))
    if k.get('libre'): return main(c,q,h,k)
    for s,n in COTE.items():            # les pieds
        cible=X0[c.i[n+'Foot']].copy(); w=W0[c.i[n+'Foot']]
        if s in pieds:
            p=pieds[s]; 
            if len(p)>4: cible=V(p[:3]); 
            else: cible=cible+V(p[:3])
            if len(p)>3: w=qm(euler([p[4] if len(p)>4 else 0,p[3],0]),w)
        pli=V(k['genoux'][s]) if s in k.get('genoux',{}) else None
        c.deux_os(q,h,n+'UpLeg',n+'Leg',n+'Foot',cible,pli,.99); c.orienter(q,h,n+'Foot',w)
    return main(c,q,h,k)
def main(c,q,h,k):
    for s,p in k.get('mains',{}).items():
        n=COTE[s]; W,X=c.fk(q,h); rel=k.get('mains_relatives'); cible=X[c.i[n+'Hand']]+V(p) if rel else V(p)
        if len(k.get('par_rapport',''))>0: cible=X[c.i[k['par_rapport']]]+V(p)
        w=W[c.i[n+'Hand']]; pli=V(k['coudes'][s]) if s in k.get('coudes',{}) else None
        c.deux_os(q,h,n+'Arm',n+'ForeArm',n+'Hand',cible,pli)
        if k.get('mains_fixes'): c.orienter(q,h,n+'Hand',w)
    for s,e in k.get('poignets',{}).items(): c.tourner(q,h,COTE[s]+'Hand',euler(e))
    return q,h

def pchip(t,y,x):                       # interpolation sans depassement : le mouvement ralentit sur les poses extremes
    t=np.asarray(t,float); d=np.diff(t); s=np.diff(y,axis=0)/d.reshape((-1,)+(1,)*(y.ndim-1)); m=np.zeros_like(y)
    for i in range(1,len(t)-1):
        a,b=s[i-1],s[i]; w1=2*d[i]+d[i-1]; w2=d[i]+2*d[i-1]
        with np.errstate(divide='ignore',invalid='ignore'): v=(w1+w2)/(w1/a+w2/b)
        m[i]=np.where(a*b>0,np.nan_to_num(v),0)
    k=np.clip(np.searchsorted(t,x,side='right')-1,0,len(t)-2); f=((x-t[k])/d[k]).reshape((-1,)+(1,)*(y.ndim-1)); D=d[k].reshape(f.shape)
    return (1+2*f)*(1-f)**2*y[k]+f*(1-f)**2*D*m[k]+f*f*(3-2*f)*y[k+1]+f*f*(f-1)*D*m[k+1]

def bras_de(c,q,pose,b):                # bras et epaules pris dans une autre pose
    q=q.copy(); a=pose(b)[0]
    for j,n in enumerate(c.noms):
        if any(k in n for k in ('Shoulder','Arm','Hand')): q[j]=a[j]
    return q

def composer(r,c,pose,fps=60):
    base=pose(r['base'])
    if 'bras' in r: base=(bras_de(c,base[0],pose,r['bras']),base[1])
    if 'rot_base' in r: base=appliquer(c,base[0],base[1],{'rot':r['rot_base'],'libre':True})
    av=(base[0].copy(),base[1].copy()); poses={}; Q=[];Hs=[];T=[];J=[]; tr=[0,0,0]
    for k in r['cles']:
        if 'comme' in k: q,h=poses[k['comme']]; q,h=q.copy(),h.copy()
        else:
            src=pose(k['pose']) if 'pose' in k else (av if k.get('suite') else base)
            if 'bras' in k: src=(bras_de(c,src[0],pose,k['bras']),src[1])
            q,h=appliquer(c,src[0],src[1],k)
        if 'nom' in k: poses[k['nom']]=(q,h)
        av=(q,h); tr=k.get('traj',tr); Q.append(q);Hs.append(h);T.append(k['t']);J.append([-tr[0],tr[3] if len(tr)>3 else 0,tr[1],-np.radians(tr[2])])
    Q=np.array(Q)
    for i in range(1,len(Q)): Q[i]*=np.where((Q[i]*Q[i-1]).sum(-1,keepdims=True)<0,-1,1)
    n=int(round(T[-1]*fps))+1; t=np.linspace(0,T[-1],n)
    q=norm(pchip(T,Q,t)); h=pchip(T,np.array(Hs),t); traj=pchip(T,np.array(J,float),t)
    if r.get('vie',1):                  # tremblements et respiration d'une vraie attente
        va,vb=r.get('vie_de',[['sprint1_subject4',1712],['sprint1_subject4',1940]]); m=pose(va); N=vb[1]-va[1]
        for i in range(n):
            f=va[1]+(i*30/fps)%N; b=pose([va[0],f]); e=qm(qi(m[0]),b[0]); e=np.where(e[...,3:4]<0,-e,e); w=float(r.get('vie',1))*min(1,min(i,n-1-i)/(0.25*fps)); e=norm(np.concatenate([e[...,:3]*w,e[...,3:4]],-1))
            for os in ('Spine','Spine1','Spine2','Neck','Head','LeftShoulder','RightShoulder'): j=c.i[os]; q[i,j]=qm(q[i,j],e[j])
    return q,h,traj
