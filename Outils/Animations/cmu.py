# Convertit une prise CMU (BVH, http://mocap.cs.cmu.edu) vers le squelette de LAFAN1, pour exporter.py.
# Usage : python -I cmu.py <dossier des .bvh> <dossier des .npz> [prises...]
import sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bvh import lire, fk, qm, qr, qi
import exporter as E
OS = {'Hips':'Hips','Spine':'LowerBack','Spine1':'Spine','Spine2':'Spine1','Neck':'Neck1','Head':'Head'}
for s in ('Left','Right'):
    OS.update({s+'UpLeg':s+'UpLeg', s+'Leg':s+'Leg', s+'Foot':s+'Foot', s+'Toe':s+'ToeBase', s+'Shoulder':s+'Shoulder', s+'Arm':s+'Arm', s+'ForeArm':s+'ForeArm', s+'Hand':s+'Hand'})
def convertir(src, dst, nom, ref):
    noms, par, off, can, d, dt = lire(os.path.join(src, nom+'.bvh'))
    L, W, X = fk(noms, par, off, can, d)
    T = W[0]                                                   # la premiere image est la pose en T
    W, X = W[1:], X[1:]; pas = max(1, int(round(1/30/dt))); W, X = W[::pas], X[::pas]
    n = len(W); N = ref['noms']; w = np.zeros((n, len(N), 4))
    for j, k in enumerate(N):
        c = noms.index(OS[k]); w[:, j] = qm(qm(W[:, c], np.broadcast_to(qi(T[c]), (n, 4))), np.broadcast_to(E.TW[j], (n, 4)))
    l = np.zeros_like(w)
    for j, p in enumerate(E.PAR): l[:, j] = w[:, j] if p < 0 else qm(qi(w[:, p]), w[:, j])
    # echelle : la longueur des jambes de LAFAN
    I, J = noms.index, N.index
    jc = sum(np.linalg.norm(off[I(a)]) for a in ('LeftLeg', 'LeftFoot')); jl = sum(np.linalg.norm(E.OFF[J(a)]) for a in ('LeftLeg', 'LeftFoot'))
    x = np.zeros((n, len(N), 3)); x[:, 0] = X[:, 0]*jl/jc
    for j, p in enumerate(E.PAR):
        if p >= 0: x[:, j] = x[:, p]+qr(w[:, p], np.broadcast_to(E.OFF[j], (n, 3)))
    np.savez(os.path.join(dst, 'cmu_'+nom), noms=N, par=E.PAR, off=E.OFF, L=l.astype('f4'), W=w.astype('f4'), X=x.astype('f4'), dt=1/30)
    return n, x
if __name__ == '__main__':
    src, dst = sys.argv[1:3]; ref = E.preparer(dst)
    for nom in sys.argv[3:]:
        n, x = convertir(src, dst, nom, ref); print(nom, n, 'images', 'bassin', x[:, 0].min(0).round(2), x[:, 0].max(0).round(2))
