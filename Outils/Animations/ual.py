# Convertit un clip de la Universal Animation Library de Quaternius (CC0, fichier .glb) vers le squelette de LAFAN1, pour exporter.py.
# Usage : python -I ual.py <fichier.glb> <dossier des .npz> <prefixe> <clip> [clips...]   -> <prefixe>_<clip>.npz, a 30 images par seconde
import sys, os, json, struct
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bvh import qm, qr, qi
import exporter as E
OS = {'Hips':'pelvis','Spine':'spine_01','Spine1':'spine_02','Spine2':'spine_03','Neck':'neck_01','Head':'Head'}
for s,c in (('Left','_l'),('Right','_r')):
    OS.update({s+'UpLeg':'thigh'+c, s+'Leg':'calf'+c, s+'Foot':'foot'+c, s+'Toe':'ball'+c, s+'Shoulder':'clavicle'+c, s+'Arm':'upperarm'+c, s+'ForeArm':'lowerarm'+c, s+'Hand':'hand'+c})
OS1 = {'Hips':'DEF-hips','Spine':'DEF-spine.001','Spine1':'DEF-spine.002','Spine2':'DEF-spine.003','Neck':'DEF-neck','Head':'DEF-head'}   # noms de la premiere bibliotheque
for s,c in (('Left','.L'),('Right','.R')):
    OS1.update({s+a:'DEF-'+b+c for a,b in (('UpLeg','thigh'),('Leg','shin'),('Foot','foot'),('Toe','toe'),('Shoulder','shoulder'),('Arm','upper_arm'),('ForeArm','forearm'),('Hand','hand'))})
class Glb:
    def __init__(s, f):
        b=open(f,'rb').read(); n=struct.unpack('<I',b[12:16])[0]; s.j=json.loads(b[20:20+n]); s.b=b[28+n:]; s.noeuds=s.j['nodes']; s.par=[-1]*len(s.noeuds)
        for i,x in enumerate(s.noeuds):
            for e in x.get('children',[]): s.par[e]=i
        s.nom={x.get('name','').lower():i for i,x in enumerate(s.noeuds)}
    def lire(s, i):
        a=s.j['accessors'][i]; v=s.j['bufferViews'][a['bufferView']]; k={'SCALAR':1,'VEC3':3,'VEC4':4}[a['type']]; assert a['componentType']==5126
        return np.frombuffer(s.b,'<f4',a['count']*k,v.get('byteOffset',0)+a.get('byteOffset',0)).reshape(-1,k).astype(float)
    def monde(s, clip, fps=30):         # rotations et places de tous les noeuds dans le monde
        a=next(x for x in s.j['animations'] if x['name']==clip); fin=max(s.j['accessors'][q['input']]['max'][0] for q in a['samplers']); n=int(round(fin*fps))+1; t=np.arange(n)/fps
        T=[np.tile(x.get('translation',[0,0,0]),(n,1)).astype(float) for x in s.noeuds]; R=[np.tile(x.get('rotation',[0,0,0,1]),(n,1)).astype(float) for x in s.noeuds]; K=[np.array(x.get('scale',[1,1,1]),float) for x in s.noeuds]
        for c in a['channels']:
            q=a['samplers'][c['sampler']]; te=s.lire(q['input'])[:,0]; v=s.lire(q['output']); i=c['target']['node']; p=c['target']['path']
            if q.get('interpolation')=='CUBICSPLINE': v=v[1::3]
            if p=='rotation':
                v=v.copy()
                for m in range(1,len(v)):
                    if v[m]@v[m-1]<0: v[m]*=-1
            if p in('rotation','translation'):
                y=np.stack([np.interp(t,te,v[:,m]) for m in range(v.shape[1])],1)
                if p=='rotation': R[i]=y/np.linalg.norm(y,axis=1,keepdims=True)
                else: T[i]=y
        W=[None]*len(T); X=[None]*len(T); Z=[None]*len(T)
        def va(i):
            if W[i] is not None: return
            p=s.par[i]
            if p<0: W[i],X[i],Z[i]=R[i],T[i],K[i]
            else: va(p); W[i]=qm(W[p],R[i]); X[i]=X[p]+qr(W[p],T[i]*Z[p]); Z[i]=Z[p]*K[i]
        for i in range(len(T)): va(i)
        return W,X
def aligner(a,b):                       # la plus petite rotation qui amene a sur b
    a=a/np.linalg.norm(a); b=b/np.linalg.norm(b); q=np.r_[np.cross(a,b),1+a@b]; return q/np.linalg.norm(q)
SUITE={'Spine':'Spine1','Spine1':'Spine2','Spine2':'Neck','Neck':'Head'}
for s in ('Left','Right'): SUITE.update({s+a:s+b for a,b in (('UpLeg','Leg'),('Leg','Foot'),('Foot','Toe'),('Shoulder','Arm'),('Arm','ForeArm'),('ForeArm','Hand'))})
def convertir(g, dst, prefixe, clip, ref):
    N=ref['noms']; O=OS if 'pelvis' in g.nom else OS1; ix=[g.nom[O[k].lower()] for k in N]; Wt,Xt=g.monde('A_TPose'); W,X=g.monde(clip); n=len(W[0]); w=np.zeros((n,len(N),4))
    # la pose de repos des deux squelettes differe un peu : chaque os est d'abord amene sur la direction de celui de LAFAN
    Xr=np.zeros((len(N),3)); 
    for j,p in enumerate(E.PAR):
        if p>=0: Xr[j]=Xr[p]+qr(E.TW[p],E.OFF[j])
    cor=[]
    for j,k in enumerate(N):
        q=np.array([0,0,0,1.])
        if k in SUITE: m=N.index(SUITE[k]); q=aligner(Xt[ix[m]][0]-Xt[ix[j]][0], Xr[m]-Xr[j])
        elif k[-4:]=='Hand' or k[-3:]=='Toe': q=cor[E.PAR[j]]
        cor.append(q); repos=qm(q,Wt[ix[j]][0]); w[:,j]=qm(qm(W[ix[j]],np.broadcast_to(qi(repos),(n,4))),np.broadcast_to(E.TW[j],(n,4)))
    l=np.zeros_like(w)
    for j,p in enumerate(E.PAR): l[:,j]=w[:,j] if p<0 else qm(qi(w[:,p]),w[:,j])
    I=N.index; d=lambda a,b: np.linalg.norm(Xt[ix[I(a)]][0]-Xt[ix[I(b)]][0]); jambe=d('LeftUpLeg','LeftLeg')+d('LeftLeg','LeftFoot')
    x=np.zeros((n,len(N),3)); x[:,0]=X[ix[0]]*(np.linalg.norm(E.OFF[I('LeftLeg')])+np.linalg.norm(E.OFF[I('LeftFoot')]))/jambe
    for j,p in enumerate(E.PAR):
        if p>=0: x[:,j]=x[:,p]+qr(w[:,p],np.broadcast_to(E.OFF[j],(n,3)))
    np.savez(os.path.join(dst,prefixe+'_'+clip),noms=N,par=E.PAR,off=E.OFF,L=l.astype('f4'),W=w.astype('f4'),X=x.astype('f4'),dt=1/30); return n,x
if __name__=='__main__':
    f,dst,prefixe=sys.argv[1:4]; ref=E.preparer(dst); g=Glb(f)
    for c in sys.argv[4:]:
        n,x=convertir(g,dst,prefixe,c,ref); print(c,n,'images, bassin de',x[0,0].round(2),'a',x[-1,0].round(2),'hauteur min',x[:,0,1].min().round(2))
