# Decoupe les prises LAFAN1 (BVH) et prepare les gestes pour Unity (menu Tunis Noir > Animations > Fabriquer).
# Usage : python -I exporter.py <dossier des .npz> <recettes.json> <sortie.bin> [noms...]
import sys, os, json, struct
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bvh import qm, qr, qi, lisser
from cles import Corps, composer, appliquer, pchip

def norm(q): return q/np.linalg.norm(q, axis=-1, keepdims=True)
def continu(q):
    q=q.copy()
    for i in range(1,len(q)):
        s=(q[i]*q[i-1]).sum(-1,keepdims=True)<0; q[i]=np.where(s,-q[i],q[i])
    return q
def cubique(x,t):                       # Catmull-Rom : x (n, ...), t en images (reel)
    n=len(x); i=np.clip(np.floor(t).astype(int),0,n-2); f=(t-i).reshape((-1,)+(1,)*(x.ndim-1))
    g=lambda k: x[np.clip(i+k,0,n-1)]
    a,b,c,d=g(-1),g(0),g(1),g(2)
    return .5*((2*b)+(c-a)*f+(2*a-5*b+4*c-d)*f*f+(3*b-a-3*c+d)*f**3)
def yq(a):
    q=np.zeros(np.shape(a)+(4,)); q[...,1]=np.sin(np.asarray(a)/2); q[...,3]=np.cos(np.asarray(a)/2); return q
def puiss(q,w):                         # q^w, w (n,)
    q=np.where(q[...,3:4]<0,-q,q); ang=2*np.arctan2(np.linalg.norm(q[...,:3],axis=-1),q[...,3]); s=np.sin(ang/2)
    ax=np.where(s[...,None]>1e-8,q[...,:3]/np.maximum(s[...,None],1e-8),0); h=ang[None]*w.reshape((-1,)+(1,)*ang.ndim)/2
    return np.concatenate([ax[None]*np.sin(h)[...,None],np.cos(h)[...,None]],-1)
GD=None
def miroir(L,P,noms):                   # symetrie gauche/droite
    idx=[noms.index(n.replace('Left','§').replace('Right','Left').replace('§','Right')) for n in noms]
    L=L[:,idx].copy(); P=P.copy(); P[:,0]*=-1
    # tous les reperes de LAFAN ont Z dans le plan de symetrie oppose : la symetrie locale inverse x et y (voir verification)
    return L,P
def cap_de(X,noms):
    I=noms.index; lat=X[:,I('LeftUpLeg')]-X[:,I('RightUpLeg')]+X[:,I('LeftArm')]-X[:,I('RightArm')]
    return np.unwrap(np.arctan2(np.cross(lat,[0,1,0])[:,0],np.cross(lat,[0,1,0])[:,2]))

class Prises:
    def __init__(s,d): s.d=d; s.c={}
    def __call__(s,n):
        if n not in s.c:
            z=np.load(os.path.join(s.d,n+'.npz')); s.c[n]={k:(z[k].astype(np.float64) if z[k].dtype.kind=='f' else z[k]) for k in ('L','W','X','off','par')}; s.c[n]['noms']=[str(x) for x in z['noms']]
        return s.c[n]

def pose_de(P):
    # Une pose d'une prise, tournee vers l'avant et recentree sous le bassin : pose([prise, image]) ou pose([prise, image, "miroir"])
    memo={}
    def pose(k):
        k=tuple(k)
        if k not in memo:
            p=P(k[0]); f=k[1]; i=int(f); u=f-i; j=min(i+1,len(p['L'])-1); a,b=p['L'][i],p['L'][j]; b=np.where((a*b).sum(-1,keepdims=True)<0,-b,b); q=norm(a*(1-u)+b*u)
            X=p['X'][i:i+1]; c=cap_de(X,p['noms'])[0]; q=q.copy(); q[0]=qm(yq(-c),q[0]); h=np.array([0,p['X'][i][0,1]*(1-u)+p['X'][j][0,1]*u,0.])
            if len(k)>2: q,h,_=symetrie(q[None],h[None],np.zeros((1,4)),p['noms']); q,h=q[0],h[0]
            memo[k]=(q,h)
        return memo[k]
    return pose

def fabriquer(r,P,fps=60):
    if 'cles' in r:
        q,h,traj=composer(r,Corps(P('walk1_subject5')['noms'],PAR,OFF),pose_de(P),fps)
        h=h.copy(); h[:,1]-=float(r.get('sol',0))
        if r.get('miroir'): q,h,traj=symetrie(q,h,traj,P('walk1_subject5')['noms'])
        return continu(norm(q)),h,traj
    p=P(r['prise']); noms=p['noms']; a,b=float(r['debut']),float(r['fin']); src=30.
    m0,m1=max(0,int(a)-20),min(len(p['L'])-1,int(np.ceil(max([b]+r.get('cap_entre',[]))))+20)
    L=continu(p['L'][m0:m1+1]); X=p['X'][m0:m1+1]; H=X[:,0].copy(); cap=cap_de(X,noms)
    if 'cap_entre' in r:                # roulade : entre ces deux images, hanches et epaules tournent dans tous les sens ; le cap passe doucement de l'un a l'autre
        i0,i1=[int(v)-m0 for v in r['cap_entre']]; c0_=cap[max(0,i0-2):i0+1].mean(); c1_=cap[i1:i1+3].mean(); c1_=c0_+(c1_-c0_+np.pi)%(2*np.pi)-np.pi
        u=np.clip((np.arange(len(X))-i0)/(i1-i0),0,1); u=u*u*(3-2*u); e=cap.copy(); e[:i0]=cap[:i0]; e[i1:]=cap[i1:]-cap[i1:i1+3].mean()+c1_; e[i0:i1]=(c0_+(c1_-c0_)*u)[i0:i1]; cap=e
    vitesse=float(r.get('vitesse',1)); n=max(2,int(round((b-a)/src*fps/vitesse))+1); t=np.linspace(a-m0,b-m0,n); w=np.linspace(0,1,n)
    if 'rythme' in r:                   # [[image, seconde], ...] : le geste est joue plus vite ou plus lentement par endroits
        im,se=np.array(r['rythme'],float).T; a,b=im[0],im[-1]; n=int(round((se[-1]-se[0])*fps))+1; w=np.linspace(0,1,n); t=pchip(se,(im-m0)[:,None],np.linspace(se[0],se[-1],n))[:,0]
    capl=lisser(cap[:,None],int(r.get('lissage',9)))[:,0]; Hl=lisser(H,int(r.get('lissage',9)))
    q=norm(cubique(L,t)); h=cubique(H,t); c=cubique(capl[:,None],t)[:,0]; hl=cubique(Hl,t)
    traj=np.zeros((n,4))                # x, y, z, cap (radians)
    if r.get('boucle'):
        d=h[-1]-h[0]; long=np.hypot(d[0],d[2])
        # direction : celle du deplacement (moins l'angle voulu), ou celle du corps s'il ne bouge pas
        dirc=np.arctan2(d[0],d[2])-np.radians(r.get('cote',0)) if long>.25 and not r.get('surplace') else c.mean()
        derive=(c[-1]-c[0])*(w-.5); rot=yq(-(dirc+derive))
        base=h[0]+(h[-1]-h[0])*w[:,None]; e=h-base; e[:,1]=h[:,1]
        h2=qr(yq(-np.full(n,dirc)),e); h2[:,[0,2]]-=h2[:,[0,2]].mean(0)*(0 if r.get('garder') else 1)
        q[:,0]=qm(rot,q[:,0]); q=continu(norm(q))
        ferm=qm(qi(q[-1]),q[0]); ferm=np.where(ferm[...,3:4]<0,-ferm,ferm)
        q=norm(qm(q,puiss(ferm,w)))    # le dernier instant rejoint exactement le premier
        h2=h2-(h2[-1]-h2[0])*w[:,None]; h=h2
    else:
        c0=c[0] if 'cap0' not in r else np.radians(r['cap0']); o=np.array([hl[0,0],0,hl[0,2]])
        R=yq(-np.full(n,c0)); h=qr(R,h-o); q[:,0]=qm(R,q[:,0])
        if r.get('trajet','oui')=='oui':
            tl=qr(R,hl-o); traj[:,0]=tl[:,0]; traj[:,2]=tl[:,2]; traj[:,3]=c-c0
            if r.get('droit'):          # le geste file tout droit : on retire la courbe de l'acteur
                dd=traj[-1,[0,2]]; al=np.arctan2(dd[0],dd[1]); R2=yq(np.full(n,-al)); h=qr(R2,h); q[:,0]=qm(R2,q[:,0]); tl=qr(R2,np.stack([traj[:,0],0*w,traj[:,2]],1))
                traj[:,0]=0; h[:,0]-=tl[:,0]; traj[:,2]=tl[:,2]; k=traj[:,3]-al; traj[:,3]=0; q[:,0]=qm(yq(-k*float(r['droit'])),q[:,0])
            ro=yq(-traj[:,3]); h=qr(ro,h-np.stack([traj[:,0],0*w,traj[:,2]],1)); q[:,0]=qm(ro,q[:,0])
        q=continu(norm(q))
    if 'monte' in r:                    # [[image, hauteur], ...] : c'est le personnage qui monte ou descend, pas son bassin (grimper, descendre)
        im,yy=np.array(r['monte'],float).T; traj[:,1]=pchip(im-m0,yy[:,None],np.clip(t,im[0]-m0,im[-1]-m0))[:,0]; h[:,1]-=traj[:,1]
    if 'vol' in r:                      # [decollage, reception] : pendant le vol, c'est le personnage qui monte et descend, pas son bassin
        va,vb=[float(v)-m0 for v in r['vol']]; T=(vb-va)/src; u=np.clip((t-va)/src,0,T); h[:,1]-=4.905*u*(T-u)
    if 'corrections' in r:              # [{"img":..,"rot":{..}}, ...] : rotations ajoutees, melangees d'une image a l'autre
        c2=Corps(noms,PAR,OFF); im=np.array([float(k['img'])-m0 for k in r['corrections']]); os_=sorted({o for k in r['corrections'] for o in k.get('rot',{})})
        val=np.array([[k.get('rot',{}).get(o,[0,0,0]) for o in os_] for k in r['corrections']],float); bas=np.array([k.get('bassin',[0,0,0]) for k in r['corrections']],float)
        for i in range(n):
            k=int(np.clip(np.searchsorted(im,t[i],side='right')-1,0,len(im)-2)); f=np.clip((t[i]-im[k])/(im[k+1]-im[k]),0,1); f=f*f*(3-2*f)
            q[i],h[i]=appliquer(c2,q[i],h[i],dict(libre=True,bassin=list(bas[k]*(1-f)+bas[k+1]*f),rot={o:list(val[k,j]*(1-f)+val[k+1,j]*f) for j,o in enumerate(os_)}))
        q=continu(norm(q))
    if 'bras' in r:                     # bras et epaules pris a un autre moment (prise, image)
        a2=P(r['bras'][0])['L'][int(r['bras'][1])]
        for j,nj in enumerate(noms):
            if any(k in nj for k in ('Shoulder','Arm','Hand')): q[:,j]=a2[j]/np.linalg.norm(a2[j])
    if 'bras_boucle' in r:              # balancement des bras pris a une autre boucle : [prise, debut, fin, decalage de phase]
        pr,ba,bb,dec=r['bras_boucle']; A=continu(P(pr)['L'][int(ba)-2:int(bb)+3]); u=((w+dec)%1)*(bb-ba)+2; A=norm(cubique(A,u))
        for j,nj in enumerate(noms):
            if any(k in nj for k in ('Shoulder','Arm','Hand')): q[:,j]=A[:,j]
    if 'rot' in r or 'mains' in r:      # correction ajoutee a toutes les images
        c2=Corps(noms,PAR,OFF)
        for i in range(n): q[i],h[i]=appliquer(c2,q[i],h[i],dict(r,libre=True))
        q=continu(norm(q))
    if r.get('racine')=='pieds':        # saut sur place : l'acteur avancait, on garde les pieds sous le personnage et le corps se penche un peu a la place
        c2=Corps(noms,PAR,OFF); G,D=noms.index('LeftFoot'),noms.index('RightFoot'); garde=float(r.get('recul',.45)); zf=np.zeros(n); av=traj[:,2]+h[:,2]
        for i in range(n):
            _,Xc=c2.fk(q[i],np.zeros(3)); f=(Xc[G]+Xc[D])/2; fy,fz=f[1],f[2]; vz=garde*fz+float(r.get('avance',0)); vy=-np.sqrt(max(1e-6,fy*fy+fz*fz-vz*vz)); a=np.arctan2(vz,-vy)-np.arctan2(fz,-fy)
            q[i,0]=qm(np.array([np.sin(-a/2),0,0,np.cos(-a/2)]),q[i,0]); h[i,1]+=fy-vy; zf[i]=av[i]+fz; h[i,2]=-vz
        dec,con=[(float(v)-m0) for v in r.get('au_sol',[0,1e9])]; sol=(t>=dec)&(t<=con); z=lisser(zf[:,None],7)[:,0]; k=np.where(sol)[0]
        traj[:,2]=np.interp(np.arange(n),k,z[k])-z[k[0]]; traj[:,0]=0
    h[:,1]-=float(r.get('sol',0))
    if r.get('miroir'): q,h,traj=symetrie(q,h,traj,noms)
    return q,h,traj

def symetrie(q,h,traj,noms):
    # Passe par les rotations monde : la symetrie x -> -x garde gauche/droite des os en les echangeant
    idx=[noms.index(n.replace('Left','§').replace('Right','Left').replace('§','Right')) for n in noms]
    par=PAR; W=np.zeros_like(q)
    for j,p in enumerate(par): W[:,j]=q[:,j] if p<0 else qm(W[:,p],q[:,j])
    M=W[:,idx]*np.array([1,-1,-1,1.])   # reflexion du repere monde
    # le repere local de chaque os est lui aussi refletc : on compense avec la pose en T (symetrique)
    T=TW; C=[qm(qi(T[idx[j]]*np.array([1,-1,-1,1.])),T[j]) for j in range(len(noms))]
    for j in range(len(noms)): M[:,j]=qm(M[:,j],np.broadcast_to(C[j],M[:,j].shape))
    o=q.copy()
    for j,p in enumerate(par): o[:,j]=M[:,j] if p<0 else qm(qi(M[:,p]),M[:,j])
    h=h*np.array([-1,1,1.]); traj=traj*np.array([-1,1,1,-1.]); return continu(norm(o)),h,traj

def pose_t(P):
    p=P('walk1_subject5'); L=norm(continu(p['L'][:4]).mean(0)); X=p['X'][:4].mean(0); c=cap_de(X[None],p['noms'])[0]; L[0]=qm(yq(-c),L[0]); return L
def vers_unity(q): return q*np.array([1,-1,-1,1.])      # repere droitier -> gaucher (x inverse)

def preparer(d):
    # squelette de reference et sa pose en T, communs a toutes les prises
    global PRISES,PAR,LT,TW,OFF
    PRISES=Prises(d); p=PRISES('walk1_subject5'); PAR=[int(x) for x in p['par']]; LT=pose_t(PRISES); TW=np.zeros_like(LT)
    for j,k in enumerate(PAR): TW[j]=LT[j] if k<0 else qm(TW[k],LT[j])
    OFF=p['off'].copy()/100; OFF[0]=[0,p['X'][0,0,1],0]
    return p

if __name__=='__main__':
    R=json.load(open(sys.argv[2],encoding='utf-8')); choix=set(sys.argv[4:])
    p=preparer(sys.argv[1]); P=PRISES; noms=p['noms']; off=OFF
    entetes=[]; blocs=[(off*np.array([-1,1,1])).astype('<f4').tobytes(), vers_unity(LT).astype('<f4').tobytes()]
    for r in R:
        if choix and r['geste'] not in choix: continue
        q,h,tr=fabriquer(r,P)
        entetes.append(dict(geste=r['geste'],nom=r.get('nom',r['geste']),boucle=bool(r.get('boucle')),n=len(q),fps=60,source=("Poses clés faites pour le projet, départ LAFAN1 "+r['base'][0] if 'cles' in r else (f"Quaternius UAL {r['prise'].split('_',1)[1]}" if r['prise'].startswith('ual') else f"CMU {r['prise'][4:]}" if r['prise'].startswith('cmu_') else f"LAFAN1 {r['prise']}")+f" {r['debut']}-{r['fin']}")+(' en miroir' if r.get('miroir') else ''),autre=bool(r.get('autre')),
            # grimper et descendre : place du bord (z, y) dans le trajet, et moments ou chaque main est posee dessus
            bord=r.get('bord',[]),mainGauche=r.get('appuis',{}).get('G',[]),mainDroite=r.get('appuis',{}).get('D',[])))
        tr=tr.copy(); tr[:,0]*=-1; tr[:,3]=-np.degrees(tr[:,3])
        blocs.append(np.concatenate([h*np.array([-1,1,1]),vers_unity(q).reshape(len(q),-1),tr],1).astype('<f4').tobytes())
    e=json.dumps(dict(os=noms,parents=PAR,clips=entetes)).encode()
    open(sys.argv[3],'wb').write(struct.pack('<i',len(e))+e+b''.join(blocs)); print(len(entetes),'gestes')
