"""Poissons de l'étal : détourés dans des photos du domaine public (FDA), rangés dans une seule image. python -I poissons.py

Résultat : Matieres/Scan_poissons/ (couleur, normale, rugosité, occlusion, opacité) et Matieres/Scan_poissons/poissons.json : contour et place de chaque poisson dans l'image.
"""
import json
import os
import sys
from collections import deque
sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
from compo import *                                                      # noqa: E402,F403
from compo import _ecrire                                                # noqa: E402
R = os.path.dirname(ICI)
D = os.path.join(R, "Sources", "Poissons_FDA")
# nom -> (photo, zone x0 y0 x1 y1 en 1/1000, longueur réelle m, tête à gauche)
P = {"loup": ("Dicentrarchus_labrax", (20, 235, 975, 620), 0.34, 1), "pagre": ("Pagrus_pagrus", (15, 200, 990, 700), 0.30, 1),
     "maquereau": ("Scomber_colias", (55, 250, 960, 540), 0.28, 1), "daurade": ("Sparus_aurata", (75, 150, 940, 620), 0.27, 1)}
TW, TH = 1024, 1024


def tache(m):
    """Plus grande tache d'un seul tenant, trous bouchés."""
    h, w = m.shape
    vu, best = np.zeros((h, w), bool), None
    for y0 in range(0, h, 6):
        for x0 in range(0, w, 6):
            if m[y0, x0] and not vu[y0, x0]:
                q, L = deque([(y0, x0)]), []
                vu[y0, x0] = True
                while q:
                    y, x = q.popleft()
                    L.append((y, x))
                    for a, b in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                        if 0 <= a < h and 0 <= b < w and m[a, b] and not vu[a, b]:
                            vu[a, b] = True
                            q.append((a, b))
                if best is None or len(L) > len(best):
                    best = L
    o = np.zeros((h, w), bool)
    yy, xx = zip(*best)
    o[list(yy), list(xx)] = True
    dehors, q = np.zeros((h, w), bool), deque()
    for y in range(h):
        for x in (0, w - 1):
            if not o[y, x] and not dehors[y, x]:
                dehors[y, x] = True
                q.append((y, x))
    for x in range(w):
        for y in (0, h - 1):
            if not o[y, x] and not dehors[y, x]:
                dehors[y, x] = True
                q.append((y, x))
    while q:
        y, x = q.popleft()
        for a, b in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
            if 0 <= a < h and 0 <= b < w and not o[a, b] and not dehors[a, b]:
                dehors[a, b] = True
                q.append((a, b))
    return ~dehors


def flou_(a, s):
    return lisser(np.asarray(a, F), s)


def un(nom):
    f, (x0, y0, x1, y1), L, g = P[nom]
    p = os.path.join(D, f + ".jpg")
    s = oiio.ImageBuf(p).spec()
    a = lire(p, s.width, s.height)[..., :3]
    a = a[int(y0 * s.height / 1000):int(y1 * s.height / 1000), int(x0 * s.width / 1000):int(x1 * s.width / 1000)]
    h, w = a.shape[:2]
    # fond : plan de couleur ajusté sur le pourtour (éclairage inégal)
    yy, xx = np.mgrid[0:h, 0:w].astype(F)
    b = np.zeros((h, w), bool)
    e = 10
    b[:e] = b[-e:] = True
    b[:, :3] = b[:, -3:] = True
    A = np.stack([np.ones_like(xx), xx / w, yy / h, (xx / w) ** 2, (yy / h) ** 2, xx * yy / w / h], -1)
    fond = np.stack([A @ np.linalg.lstsq(A[b], a[..., k][b], rcond=None)[0] for k in range(3)], -1)
    d = np.abs(a - fond)
    lum = a.mean(-1)
    loc = np.sqrt(np.maximum(flou_(lum ** 2, 3) - flou_(lum, 3) ** 2, 0))
    m = (flou_(d.max(-1), 1.2) > 0.13) | (flou_(loc, 2.0) > 0.035)
    m = flou_(m, 3.0) > 0.42
    m[:5] = m[-5:] = False
    m[:, :5] = m[:, -5:] = False
    m = tache(m)
    m = flou_(m, 5.0) > 0.76                                             # rogne le liseré clair du fond
    m[:3] = m[-3:] = False
    m[:, :3] = m[:, -3:] = False
    m = tache(m)
    ys, xs = np.where(m)
    y0, y1, x0, x1 = max(0, ys.min() - 3), ys.max() + 4, max(0, xs.min() - 3), xs.max() + 4
    a, m = a[y0:y1, x0:x1], m[y0:y1, x0:x1]
    if not g:
        a, m = a[:, ::-1], m[:, ::-1]
    return a, m, L


def reduire(a, w, h):
    b = oiio.ImageBuf(np.ascontiguousarray((a if a.ndim == 3 else a[..., None]).astype(F)))
    r = oiio.ImageBufAlgo.resize(b, roi=oiio.ROI(0, w, 0, h)).get_pixels(oiio.FLOAT)
    return r if a.ndim == 3 else r[..., 0]


if __name__ == "__main__":
    out = {k: un(k) for k in P}
    C, A_, H, O = np.zeros((TH, TW, 3), F) + 0.2, np.zeros((TH, TW), F), np.zeros((TH, TW), F), np.ones((TH, TW), F)
    W = np.zeros((TH, TW), F)
    y = 6
    place = {}
    ech = min((TW - 12) / a.shape[1] for a, m, L in out.values())
    tot = sum(a.shape[0] * (TW - 12) / a.shape[1] for a, m, L in out.values())
    k_ = min(1.0, (TH - 8 * len(P) - 6) / tot)
    for nom, (a, m, L) in out.items():
        w = int((TW - 12) * k_)
        h = int(a.shape[0] * w / a.shape[1])
        c, mm = reduire(a, w, h), reduire(m.astype(F), w, h)
        # épaisseur : le milieu du corps est bombé, les nageoires restent plates
        corps = flou_(mm, w / 90) > 0.75
        dist = np.zeros((h, w), F)
        for r in (2, 4, 7, 11, 16, 22, 30, 40):
            dist += (flou_(corps, r) > 0.80).astype(F) / 8
        bombe = np.sqrt(np.clip(flou_(dist, w / 80), 0, 1))
        l = c.mean(-1)
        fin = np.clip(l - flou_(l, 4), -0.12, 0.12)
        C[y:y + h, 6:6 + w], A_[y:y + h, 6:6 + w] = c, mm
        H[y:y + h, 6:6 + w] = bombe * 24.0
        W[y:y + h, 6:6 + w] = fin
        # contour : ordonnées haute et basse du corps (sans les nageoires fines) et de tout le poisson, tous les 1/12 de la longueur
        col = [np.where(mm[:, min(w - 1, max(0, int(t * w)))] > 0.5)[0] for t in np.linspace(0.004, 0.996, 13)]
        ct = [[round(float(q.min() / h), 3), round(float(q.max() / h), 3)] if len(q) else [0.5, 0.5] for q in col]
        ep = [round(float(bombe[:, min(w - 1, max(0, int(t * w)))].max()), 2) for t in np.linspace(0.004, 0.996, 13)]
        place[nom] = dict(uv=[6 / TW, 1 - (y + h) / TH, (6 + w) / TW, 1 - y / TH], longueur=L, hauteur=round(L * h / w, 3), contour=ct, epais=ep)
        print("POISSON", nom, w, h, "haut", place[nom]["hauteur"], ct[::3])
        y += h + 8
    # couleur prolongée hors du contour, pour que le bord reste propre de loin
    m = (A_ > 0.6).astype(F)[..., None]
    D_, B_ = C * m, m.copy()
    for r in (2, 5, 12, 30, 80):
        v = flou_(D_, r) / np.maximum(flou_(B_[..., 0], r)[..., None], 1e-4)
        t = (B_ < 0.5) & (flou_(B_[..., 0], r)[..., None] > 0.02)
        D_, B_ = np.where(t, v, D_).astype(F), np.where(t, 1, B_).astype(F)
    C = np.clip(np.where(B_ > 0.5, D_, 0.3), 0, 1).astype(F)
    lin = np.where(C <= 0.04045, C / 12.92, ((C + 0.055) / 1.055) ** 2.4).astype(F)
    n = joindre(normale_de(lisser(H, 3), TW / 0.55, 0.55), normale_de(W * 9.0, TW / 0.55, 0.8))
    l = C.mean(-1)
    rug = np.clip(0.30 - 0.18 * np.clip(l - flou_(l, 9), -0.3, 0.6) + 0.10 * (bruit(TH, TW, 40, 5, 4) - 0.5), 0.12, 0.6)
    oc = np.clip(0.55 + 0.45 * (H / (H.max() + 1e-6)) ** 0.4 + 1.2 * W, 0.3, 1)
    d = os.path.join(R, "Matieres", "Scan_poissons")
    os.makedirs(os.path.join(d, "2K"), exist_ok=True)
    e = lambda k, x: os.path.join(d, "2K", f"Scan_poissons_{k}.{x}")
    _ecrire(e("Couleur", "jpg"), C, 8, 94)
    _ecrire(e("Normal", "png"), n * 0.5 + 0.5, 8, 94)
    _ecrire(e("Rugosite", "jpg"), rug, 8, 94)
    _ecrire(e("Occlusion", "jpg"), oc, 8, 94)
    _ecrire(e("Opacite", "png"), A_, 8, 94)
    json.dump(place, open(os.path.join(d, "poissons.json"), "w"), indent=1)
    json.dump(dict(nom="Scan_poissons", taille_m=[1.0, 1.0], pixels=[TW, TH], profondeur_mm=0.0, cartes=["Couleur", "Normal", "Occlusion", "Opacite", "Rugosite"], sources=["Wikimedia Commons, photos FDA (domaine public)"], note="cinq poissons détourés dans des photos"), open(os.path.join(d, "fiche.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
