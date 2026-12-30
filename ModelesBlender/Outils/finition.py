"""Finition des pièces : remplace la fabrication des maillages de tn_kit (core.MB.to_mesh).

Chaque morceau dessiné par les anciens générateurs garde sa place et sa taille, puis reçoit :
  - une vraie arête cassée sur les gros morceaux (un segment, normales pondérées), dans la limite du budget ;
  - des UV posées sur la bande de trim sheet de sa largeur (longueur le long de U, départ différent pour chaque morceau) ;
  - un très petit désordre (une fraction de millimètre, une lame de travers), jamais sur les bords de raccord ;
  - les faces cachées retirées (dans un autre morceau, contre le mur, sous le sol) ;
  - la couleur des points « Masques » : R usure, G creux, B humidité, A nuance du morceau (A = enduit tombé sur les grandes faces de mur).
CTX est rempli par refaire.py avant chaque pièce.
"""
import math
import random
import re
import zlib

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import bandes
import groupes
import matieres_pieces as mp

CTX = dict(coups=set(), nom="", cat="", mur=False, sol=False, ouverture=None, reste=0, piece="", chanfrein=True, tableau=0.25, pivot=(0, 0, 0), pivots={}, raccord=False, bas_mur=False, coupe=0.0, lames=set(), lame_cassee=None, poignee=None)
BILAN = dict(cachees=0, chanfreins=0)
H_PLEIN = bandes.PLEIN[1] - bandes.PLEIN[0]
CHANFREIN = {"mineral": 0.008, "bois": 0.0035, "metal": 0.0025, "lisse": 0.003}
PETITE = bandes.BANDES[0]
# morceaux d'une boîte, dans l'ordre des sommets de MB.box
BOITE = ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))


def _rnd(*a):
    return random.Random(zlib.crc32("|".join(map(str, a)).encode()))


class Face:
    __slots__ = ("p", "m", "uv", "n", "c", "lisse", "grand", "dec", "ruban", "profil")

    def __init__(self, p, m, c, uv=None, n=None, lisse=False):
        self.p, self.m, self.c, self.uv, self.n, self.lisse, self.grand, self.ruban = p, m, c, uv, n, lisse, False, None
        self.dec, self.profil = 0, False


def _normale(P):
    n = np.zeros(3)
    for i in range(len(P)):
        a, b = P[i - 1], P[i]
        n += np.cross(a, b)
    l = np.linalg.norm(n)
    return n / l if l > 1e-12 else n


def _axe(P):
    """Direction de la plus longue arête ; une arête droite (x, y ou z) passe avant une coupe en biais."""
    d = [P[i] - P[i - 1] for i in range(len(P))]
    l = [float(x @ x) * (1.0 if np.abs(x).max() ** 2 > 0.995 * float(x @ x) else 0.25) for x in d]
    k = int(np.argmax(l))
    return d[k] / math.sqrt(float(d[k] @ d[k]) + 1e-18)


def _uv_bande(P, n, axe, r, larg_uv=None):
    """UV d'une face plane sur la bande de sa largeur ; None si elle est trop large pour le plein."""
    a = axe - n * float(axe @ n)
    l = np.linalg.norm(a)
    a = _axe(P) if l < 0.2 else a / l
    b = np.cross(n, a)
    u, v = P @ a, P @ b
    lu, lv = u.max() - u.min(), v.max() - v.min()
    if lv > lu * 1.02 and l < 0.2:
        a, b, u, v, lu, lv = b, -a, v, -u, lv, lu
    q = bandes.choisir(lv)
    if q is None:
        if lv > H_PLEIN * 1.03:
            return None
        lib = max(0.0, H_PLEIN - lv)
        v0 = bandes.PLEIN[0] + r["v"] * lib
        k = min(1.0, H_PLEIN / lv)
        V = v0 + (v - v.min()) * k
    else:
        V = q[1] + (v - v.min()) / max(lv, 1e-6) * (q[2] - q[1])
    return np.stack([u + r["u"], V], 1)


def _plan(n):
    """Repère (droite, haut) d'une face, vu de l'extérieur : même règle que l'ancienne bibliothèque."""
    up = np.array([0, 0, 1.0]) - n * n[2]
    l = np.linalg.norm(up)
    if l < 1e-3:
        up = np.array([0, 1.0 if n[2] > 0 else -1.0, 0])
        l = 1.0
    up = up / l
    return np.cross(up, n), up


def _couper(f, nu, nv, a, b):
    """Coupe un rectangle en nu x nv."""
    P = f.p
    out = []
    A, B, C, D = P
    pt = lambda s, t: (A * (1 - s) + B * s) * (1 - t) + (D * (1 - s) + C * s) * t
    for i in range(nu):
        for j in range(nv):
            q = np.array([pt(i / nu, j / nv), pt((i + 1) / nu, j / nv), pt((i + 1) / nu, (j + 1) / nv), pt(i / nu, (j + 1) / nv)])
            out.append(q)
    return out


def _rectangle(P):
    if len(P) != 4:
        return False
    return np.linalg.norm(P[0] + P[2] - P[1] - P[3]) < 1e-4 and abs((P[1] - P[0]) @ (P[3] - P[0])) < 1e-3 * (np.linalg.norm(P[1] - P[0]) * np.linalg.norm(P[3] - P[0]) + 1e-9)


def _barre(P, c):
    """Boîte aux quatre longues arêtes cassées (largeur c) : 8 pans le long de l'axe, 2 bouts. Rend [(points, normales des coins, genre)]."""
    o = P[0]
    e = [P[1] - o, P[3] - o, P[4] - o]
    L = [np.linalg.norm(x) for x in e]
    k = int(np.argmax(L))
    i, j = (k + 1) % 3, (k + 2) % 3
    ui, uj, uk = e[i] / L[i], e[j] / L[j], e[k]
    if np.cross(ui, uj) @ uk < 0:
        i, j, ui, uj = j, i, uj, ui
    a, b = L[i], L[j]
    c = min(c, a * 0.3, b * 0.3)
    S = [(c, 0), (a - c, 0), (a, c), (a, b - c), (a - c, b), (c, b), (0, b - c), (0, c)]
    pts0 = [o + ui * x + uj * y for x, y in S]
    pts1 = [p + uk for p in pts0]
    N = [-uj, ui, uj, -ui]
    out = []
    for q in range(8):
        r = (q + 1) % 8
        F = np.array([pts0[q], pts0[r], pts1[r], pts1[q]])
        if q % 2 == 0:
            n = N[q // 2]
            out.append((F, np.array([n] * 4), "pan"))
        else:
            n0, n1 = N[q // 2], N[(q // 2 + 1) % 4]
            out.append((F, np.array([n0, n1, n1, n0]), "arete"))
    d = uk / L[k]
    out.append((np.array(pts0[::-1]), np.array([-d] * 8), "bout"))
    out.append((np.array(pts1), np.array([d] * 8), "bout"))
    return out, d


def _desordre(nom, rang, forme, P, cls, lames, bbox):
    """Petit déplacement d'un morceau : jamais visible comme une erreur, seulement comme une main humaine."""
    r = _rnd(nom, rang, "d")
    c = (P.max(0) + P.min(0)) / 2
    ext = P.max(0) - P.min(0)
    L = float(ext.max())
    if cls in ("verre", "tuile", "carte") or L > 6:
        return P
    # morceau qui touche le bord de la pièce sur toute sa longueur : il se raccorde, on n'y touche pas
    if CTX["raccord"] and (abs(P[:, 0].min() - bbox[0][0]) < 1e-3 and abs(P[:, 0].max() - bbox[1][0]) < 1e-3):
        return P
    if rang in lames:                                                    # lames de persienne : chacune un peu de travers
        t, tr, dep = math.radians(r.uniform(-2.2, 2.2)), math.radians(r.uniform(-0.25, 0.25)), 0.0012
        if (CTX["piece"], rang) == CTX["lame_cassee"]:
            t, tr = math.radians(r.uniform(9, 16)), math.radians(r.choice((-1, 1)) * r.uniform(2.0, 3.2))
        M = Matrix.Rotation(tr, 3, "Y") @ Matrix.Rotation(t, 3, "X")
    else:
        m = 0.0009 / max(L, 0.05)
        M = Matrix.Rotation(r.uniform(-m, m), 3, "X") @ Matrix.Rotation(r.uniform(-m, m), 3, "Y") @ Matrix.Rotation(r.uniform(-m, m), 3, "Z")
        dep = 0.0004
        if forme == "dome":
            dep = 0.0014
    A = np.array(M)
    return (P - c) @ A.T + c + np.array([r.uniform(-dep, dep) for _ in range(3)])


def _lames(mb):
    """Rangs des lames : prismes longs et minces, au moins six de même longueur."""
    G = {}
    for rang, forme, a, f0, f1, v0, v1 in mb.morceaux:
        if forme not in ("prism", "box", "beam"):
            continue
        P = np.array(mb.v[v0:v1])
        e = P.max(0) - P.min(0)
        if e[0] > 0.15 and e[2] < 0.09 and e[1] < 0.09:
            G.setdefault(round(float(e[0]), 2), []).append(rang)
    return {r for L in G.values() if len(L) >= 6 for r in L}


def _faces(mb, nom):
    lames = _lames(mb) if CTX["cat"] in ("SHUT", "DOOR", "WIN", "DET", "GARAGE") else set()
    CTX["lames"] = lames
    if lames and CTX["cat"] == "SHUT" and CTX["lame_cassee"] is None and CTX["piece"].startswith("Leaf"):
        CTX["lame_cassee"] = (CTX["piece"], _rnd(CTX["nom"], "cassee").choice(sorted(lames)))
    V = np.array(mb.v, float) if mb.v else np.zeros((0, 3))
    bbox = (V.min(0), V.max(0)) if len(V) else None
    M = mb.morceaux
    # chanfreins : les plus gros morceaux d'abord, tant que le budget le permet
    cand = []
    boites = {}
    for q in M:
        rang, forme, a, f0, f1, v0, v1 = q
        if f1 - f0 == 6 and v1 - v0 == 8 and forme in ("box", "beam", "rbox", "rod") and all(len(f) == 4 for f in mb.f[f0:f1]):
            P = V[v0:v1]
            if np.linalg.norm(P[0] + (P[1] - P[0]) + (P[3] - P[0]) + (P[4] - P[0]) - P[6]) > 1e-3:
                continue
            L = sorted((np.linalg.norm(P[1] - P[0]), np.linalg.norm(P[3] - P[0]), np.linalg.norm(P[4] - P[0])))
            boites[rang] = L
            i = mp.info(mb.mats[mb.fm[f0]])
            if i["genre"] == "trim" and L[0] >= (0.020 if i["classe"] != "metal" else 0.028) and L[2] > 0.10:
                cand.append((-(L[1] * L[2]), rang))
    choisis = set()
    if CTX["chanfrein"] and mb.lod == 0:
        for _, rang in sorted(cand):
            if CTX["reste"] < 24:
                break
            CTX["reste"] -= 24
            choisis.add(rang)
    BILAN["chanfreins"] += len(choisis)
    lisses = set()
    F, vol = [], []
    auto = set(mb.auto_faces)
    CTX["tissu"] = {}
    for rang, forme, a, f0, f1, v0, v1 in M:
        cle = mb.mats[mb.fm[f0]]
        inf = mp.info(cle)
        P0 = V[v0:v1]
        P = P0 if forme in ("nappes", "cards", "scan", "tissu") else _desordre(CTX["nom"] + CTX["piece"], rang, forme, P0, inf["classe"], lames, bbox)
        if forme == "tissu":
            CTX["tissu"].update({(rang, *np.round(P0[i - v0], 5)): mb.tis[i] for i in range(v0, v1)})
        r = _rnd(CTX["nom"], CTX["piece"], rang, "uv")
        vantail = _rnd(CTX["nom"], CTX["piece"], "vantail").uniform(-0.17, 0.17) if CTX["piece"].startswith("Leaf") else 0.0      # deux vantaux n'ont jamais vieilli pareil
        rr = dict(u=r.uniform(0, 4), v=r.random(), ton=0.5 + vantail + r.uniform(-1, 1) * (0.12 if inf["classe"] == "mineral" or vantail else 0.26), use=r.random())
        if rang in boites:
            vol.append((len(vol), rang, P0))
        c = dict(rang=rang, forme=forme, r=rr, axe=None, inf=inf)
        if f0 in mb.fseg:
            c["cotes"] = mb.fseg[f0]
        if rang in choisis:
            L, d = _barre(P, CHANFREIN[inf["classe"]])
            c["axe"] = d
            for Q, N, g in L:
                f = Face(Q, cle, c, n=N)
                if g == "arete":                                         # l'arête cassée prend la bande la plus fine, tout usée
                    u = Q @ d + rr["u"]
                    f.uv = np.stack([u, np.array([PETITE[1], PETITE[2], PETITE[2], PETITE[1]])], 1)
                F.append(f)
            continue
        if rang in boites:
            e = [P[1] - P[0], P[3] - P[0], P[4] - P[0]]
            k = int(np.argmax([x @ x for x in e]))
            c["axe"] = e[k] / np.linalg.norm(e[k])
        elif forme in ("prism", "slab"):
            e = P.max(0) - P.min(0)
            d = P[len(P) // 2] - P[0]
            if np.linalg.norm(d) > max(0.12, 0.5 * float(np.linalg.norm(e))):
                c["axe"] = d / np.linalg.norm(d)
        nappes = {}
        for fi in range(f0, f1):
            idx = mb.f[fi]
            Q = P[[i - v0 for i in idx]]
            if forme == "nappes":
                k, ton = mb.fton[fi]
                if k not in nappes:
                    nappes[k] = dict(c, rang=rang * 100000 + k, r=dict(rr, ton=ton))
                c = nappes[k]
            uv = mb.fuv.get(fi)
            f = Face(Q, mb.mats[mb.fm[fi]], c, uv=("brut", np.array(uv, float)) if uv is not None else None, lisse=mb.fs[fi])
            f.n = ("auto" if fi in auto else None)
            if fi in mb.fnor:
                f.n = np.array(mb.fnor[fi], float)
            F.append(f)
        if any(mb.fs[f0:f1]):
            lisses.add(rang)
        if inf["genre"] == "trim" and forme not in ("nappes", "cards", "scan", "tissu"):   # pièce agrandie ou réduite : le dessin garde sa vraie taille
            L = [f for f in F[-(f1 - f0):] if isinstance(f.uv, tuple)]
            a3 = sum(_aire(f.p) for f in L)
            a2 = sum(0.5 * abs(float(np.dot(q[:, 0], np.roll(q[:, 1], -1)) - np.dot(q[:, 1], np.roll(q[:, 0], -1)))) for q in (f.uv[1] for f in L))
            if a2 > 1e-9 and not 0.75 < a3 / a2 < 1.33:
                for f in L:
                    f.uv = ("brut", f.uv[1] * math.sqrt(a3 / a2))
    # sens des faces des prismes : vers l'extérieur du morceau
    parc = {}
    for f in F:
        parc.setdefault(f.c["rang"], []).append(f)
    for rang, L in parc.items():
        if any(isinstance(f.n, str) for f in L):
            vtot = sum(float(np.dot(f.p[0], np.cross(f.p[i], f.p[i + 1]))) for f in L for i in range(1, len(f.p) - 1))
            _orienter(L)
    return F, vol, lisses


def _orienter(L):
    """Oriente ensemble les faces d'un morceau fermé (comme recalc_face_normals)."""
    bm = bmesh.new()
    cle = {}
    fs = []
    for f in L:
        vs = []
        for p in f.p:
            k = tuple(np.round(p, 6))
            if k not in cle:
                cle[k] = bm.verts.new(p)
            vs.append(cle[k])
        try:
            fs.append((f, bm.faces.new(vs)))
        except ValueError:
            fs.append((f, None))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f, b in fs:
        if b is not None and _normale(f.p) @ np.array(b.normal) < 0:
            f.p = f.p[::-1]
            if isinstance(f.uv, tuple):
                f.uv = (f.uv[0], f.uv[1][::-1])
        if isinstance(f.n, str):
            f.n = None
    bm.free()


def _cacher(F, vol):
    """Retire les faces que personne ne peut voir."""
    if not F:
        return F
    C = np.array([f.p.mean(0) for f in F])
    N = np.array([_normale(f.p) for f in F])
    lo = np.array([f.p.min(0) for f in F])
    hi = np.array([f.p.max(0) for f in F])
    pv = np.array(CTX["pivot"], float)
    aire = np.array([_aire(f.p) for f in F])
    mort = aire < 1e-9
    genre = [f.c["inf"]["genre"] for f in F]
    fixe = np.array([mp.info(f.m)["genre"] in ("verre", "carte", "interieur", "scan") for f in F])
    rang = np.array([f.c["rang"] for f in F])
    e = 0.0011
    for _, rv, P in vol:
        gv = next((g for g, r in zip(genre, rang) if r == rv), "trim")
        if gv in ("verre", "carte", "interieur"):
            continue
        o = P[0]
        ax = [P[1] - o, P[3] - o, P[4] - o]
        L = [np.linalg.norm(x) for x in ax]
        if min(L) < 1e-6:
            continue
        A = np.array([x / l for x, l in zip(ax, L)])
        mi, ma = P.min(0) - e, P.max(0) + e
        S = np.where(((lo >= mi) & (hi <= ma)).all(1) & (rang != rv) & ~mort & ~fixe)[0]
        for s in S:
            q = (F[s].p - o) @ A.T
            if (q < -e).any() or (q > np.array(L) + e).any():
                continue
            t = (C[s] + N[s] * 0.0016 - o) @ A.T                         # juste devant la face : dans l'autre volume ?
            if (t > 0.0002).all() and (t < np.array(L) - 0.0002).all():
                mort[s] = True
    if CTX["mur"]:                                                       # contre le mur ou contre les bords du trou
        la, ha = lo + pv, hi + pv
        mort |= (la[:, 1] > -0.0015) & (ha[:, 1] < 0.0015) & (N[:, 1] > 0.99) & ~fixe
        if CTX["ouverture"] and not CTX["piece"].startswith(("Sash", "Leaf", "Wicket", "Panel", "Handle")):
            w, h = CTX["ouverture"]
            dedans = (la[:, 1] > -0.001) & (ha[:, 1] < CTX["tableau"] + 0.002)
            for k, v, s in ((0, 0.0, -1), (0, w, 1), (2, 0.0, -1), (2, h, 1)):
                mort |= dedans & (np.abs(la[:, k] - v) < 0.002) & (np.abs(ha[:, k] - v) < 0.002) & (N[:, k] * s > 0.99) & ~fixe
    if CTX["sol"]:
        z0 = lo[:, 2].min()
        mort |= (hi[:, 2] < z0 + 0.0015) & (N[:, 2] < -0.99) & ~fixe
    if CTX["lames"] and CTX.get("niveau", 0) >= 5:                       # lames : la tranche arrière ne se voit jamais
        ep = np.array([_mince(f.p) for f in F])
        mort |= np.isin(rang, list(CTX["lames"])) & (ep < 0.012) & (N[:, 1] > 0.5)
    BILAN["cachees"] += int(mort.sum())
    return [f for f, m in zip(F, mort) if not m]


def _mince(P):
    """Petite dimension d'une face."""
    a = _aire(P)
    return a / max(np.linalg.norm(P[i] - P[i - 1]) for i in range(len(P)))


def _aire(P):
    return 0.5 * float(np.linalg.norm(sum(np.cross(P[i] - P[0], P[i + 1] - P[0]) for i in range(1, len(P) - 1))))


def _decaler(F):
    """Faces de même sens d'un même morceau mais séparées (lames d'une porte taillées ensemble) : chacune lit la planche ailleurs, un éclat ne se répète plus à la même hauteur."""
    parc = {}
    for f in F:
        f.dec = 0
        if f.c["forme"] not in ("nappes", "cards", "scan", "card", "tissu") and not f.lisse and f.uv is None:
            parc.setdefault((f.c["rang"], *np.round(_normale(f.p), 1) + 0.0), []).append(f)
    for L in parc.values():
        if len(L) < 2:
            continue
        lot, g = {}, list(range(len(L)))

        def tete(i):
            while g[i] != i:
                i = g[i]
            return i
        for i, f in enumerate(L):
            S = [tuple(np.round(p, 4) + 0.0) for p in f.p]
            for a, b in zip(S, S[1:] + S[:1]):
                k = (min(a, b), max(a, b))
                if k in lot:
                    g[tete(i)] = tete(lot[k])
                lot[k] = i
        no = {}
        for i, f in enumerate(L):
            f.dec = no.setdefault(tete(i), len(no))


def _profils(F):
    """Moulure droite à profil courbe (doucine, boudin, cavet) : ses facettes étroites se suivent autour du profil. Une seule bande de la planche couvre tout le galbe et la lumière y glisse ; sinon chaque facette aurait ses propres bords usés, comme une tôle ondulée."""
    parc, neuf, pris = {}, [], set()
    for no, f in enumerate(F):
        if f.uv is None and not f.lisse and f.n is None and len(f.p) == 4 and f.c["forme"] in ("raw", "brut", "quads", "prism") and mp.info(f.m)["genre"] == "trim" and not (mp.info(f.m)["jeu"] or "").startswith("Wall_"):
            l = [np.linalg.norm(f.p[(e + 1) % 4] - f.p[e]) for e in range(4)]
            e = 0 if l[0] + l[2] > l[1] + l[3] else 1
            if min(l[e], l[e + 2]) > 0.30 and max(l[(e + 1) % 4], l[(e + 3) % 4]) < 0.16 and min(l[e], l[e + 2]) > 2.5 * max(l[(e + 1) % 4], l[(e + 3) % 4]):
                parc.setdefault((f.c["rang"], f.m), {})[no] = e
    for L in parc.values():
        if len(L) < 3:
            continue
        N, ar = {k: _normale(F[k].p) for k in L}, {}
        cle = lambda k, e: frozenset((tuple(np.round(F[k].p[e % 4], 4) + 0.0), tuple(np.round(F[k].p[(e + 1) % 4], 4) + 0.0)))
        for k, e in L.items():
            for x in (e, e + 2):
                ar.setdefault(cle(k, x), []).append((k, x % 4))

        def voisin(k, e):
            v = [q for q in ar[cle(k, e)] if q[0] != k]
            return v[0] if len(v) == 1 and float(N[k] @ N[v[0][0]]) > 0.80 else None
        for k0, e0 in L.items():
            if k0 in pris:
                continue
            suite, vus = [(k0, e0)], {k0}                                 # (quad, grande arête d'entrée)
            for sens in (1, -1):
                k, e = k0, (e0 + 2) % 4 if sens > 0 else e0
                while True:
                    j = voisin(k, e)
                    if j is None or j[0] in vus or j[0] in pris:
                        break
                    k = j[0]
                    vus.add(k)
                    suite.append((k, j[1])) if sens > 0 else suite.insert(0, (k, (j[1] + 2) % 4))
                    e = (j[1] + 2) % 4
            if len(suite) < 3:
                continue
            C = [np.roll(F[k].p, -e, axis=0) for k, e in suite]           # A B sur l'arête d'entrée, C D sur celle de sortie
            a = C[0][1] - C[0][0]
            a = a / np.linalg.norm(a)
            w = [float(np.linalg.norm((c[2] + c[3] - c[0] - c[1]) / 2)) for c in C]
            lar = sum(w)
            r, dec = F[suite[0][0]].c["r"], F[suite[0][0]].dec
            q = bandes.choisir(lar)
            v0, v1 = (q[1], q[2]) if q else (bandes.PLEIN[0] + (r["v"] + 0.37 * dec) % 1 * (H_PLEIN - min(lar, H_PLEIN)),) * 2
            v1 = v1 if q else v0 + min(lar, H_PLEIN)
            n = [N[k] for k, _ in suite]
            j = [n[0]] + [(x + y) / np.linalg.norm(x + y) for x, y in zip(n, n[1:])] + [n[-1]]
            u0, s, no = r["u"] + 1.37 * dec, 0.0, len(pris)
            for m, ((k, _), c) in enumerate(zip(suite, C)):
                pris.add(k)
                t0, t1 = s, s + w[m]
                s = t1
                u = c @ a
                v = lambda t: v1 + (v0 - v1) * t / lar
                g = Face(c, F[k].m, F[k].c, uv=np.stack([u + u0, np.array([v(t0), v(t0), v(t1), v(t1)])], 1), n=np.array([j[m], j[m], j[m + 1], j[m + 1]]))
                g.ruban = np.stack([u, np.array([t0, t0, t1, t1]) + 0.61 * no], 1)
                g.profil = True
                neuf.append(g)
    return [f for no, f in enumerate(F) if no not in pris] + neuf


def _rubans(F):
    """Suites de quads qui tournent (arc, console, encadrement cintré) : la planche se lit d'un trait le long de la courbe et la lumière glisse, au lieu de recommencer à chaque facette."""
    parc, neuf, pris = {}, [], set()
    for no, f in enumerate(F):
        i = f.c["inf"]
        if f.uv is None and not f.lisse and len(f.p) == 4 and i["genre"] == "trim" and mp.info(f.m)["genre"] == "trim" and f.c["forme"] not in ("nappes", "cards", "scan", "card", "tissu") and not ((mp.info(f.m)["jeu"] or "").startswith("Wall_") and CTX["mur"]):
            parc.setdefault((f.c["rang"], f.m), []).append(no)
    for L in parc.values():
        if len(L) < 4:
            continue
        N = {k: _normale(F[k].p) for k in L}
        ar = {}
        for k in L:
            S = [tuple(np.round(p, 4) + 0.0) for p in F[k].p]
            for e in range(4):
                ar.setdefault(frozenset((S[e], S[(e + 1) % 4])), []).append((k, e))

        def lien(k, e):
            P = F[k].p
            if np.linalg.norm(P[(e + 1) % 4] - P[e]) > H_PLEIN:
                return None
            v = ar[frozenset((tuple(np.round(P[e], 4) + 0.0), tuple(np.round(P[(e + 1) % 4], 4) + 0.0)))]
            if len(v) != 2 or v[0][0] == v[1][0]:
                return None
            j = v[0] if v[1][0] == k else v[1]
            return j if float(N[k] @ N[j[0]]) > 0.80 else None
        for k0 in L:
            if k0 in pris:
                continue
            P = F[k0].p
            l = [np.linalg.norm(P[(e + 1) % 4] - P[e]) for e in range(4)]
            e0 = max((0, 1), key=lambda e: ((lien(k0, e) is not None) + (lien(k0, e + 2) is not None), -(l[e] + l[e + 2])))
            suite, vus = [(k0, e0)], {k0}                                 # (quad, arête d'entrée)
            for sens in (1, -1):
                k, e = k0, (e0 + 2) % 4 if sens > 0 else e0
                while True:
                    j = lien(k, e)
                    if j is None or j[0] in vus or j[0] in pris:
                        break
                    k = j[0]
                    vus.add(k)
                    suite.append((k, j[1])) if sens > 0 else suite.insert(0, (k, (j[1] + 2) % 4))
                    e = (j[1] + 2) % 4
            if len(suite) < 4:
                continue
            C = [np.roll(F[k].p, -e, axis=0) for k, e in suite]           # coins A B (entrée) C D (sortie)
            M = [(c[0] + c[1]) / 2 for c in C] + [(C[-1][2] + C[-1][3]) / 2]
            D = [b - a for a, b in zip(M, M[1:])]
            lg = [float(np.linalg.norm(d)) for d in D]
            w = [float(np.linalg.norm(c[1] - c[0])) for c in C] + [float(np.linalg.norm(C[-1][3] - C[-1][2]))]
            if min(lg) < 1e-5 or min(w) < 1e-4 or max(w) > 1.6 * min(w):
                continue
            tour = sum(math.acos(max(-1.0, min(1.0, float(a @ b) / (x * y)))) for a, b, x, y in zip(D, D[1:], lg, lg[1:]))
            lar = sum(w) / len(w)
            if tour < 0.26 or sum(lg) < 1.2 * lar or (lar > 0.5 and mp.info(F[k0].m)["base"] == "Trim_Enduit"):
                continue
            r, dec = F[suite[0][0]].c["r"], F[suite[0][0]].dec
            q = bandes.choisir(lar)
            v0, v1 = (q[1], q[2]) if q else (bandes.PLEIN[0] + (r["v"] + 0.37 * dec) % 1 * (H_PLEIN - min(lar, H_PLEIN)),) * 2
            v1 = v1 if q else v0 + min(lar, H_PLEIN)
            n = [N[k] for k, _ in suite]
            j = [n[0]] + [(a + b) / np.linalg.norm(a + b) for a, b in zip(n, n[1:])] + [n[-1]]
            u, no = r["u"] + 1.37 * dec, len(pris)
            for m, ((k, _), c) in enumerate(zip(suite, C)):
                pris.add(k)
                nb = max(1, round(lg[m] / CTX["coupe"])) if CTX["coupe"] and lg[m] > CTX["coupe"] * 1.6 else 1
                for x in range(nb):
                    s, t = x / nb, (x + 1) / nb
                    A, B, C2, D2 = c[0] * (1 - s) + c[3] * s, c[1] * (1 - s) + c[2] * s, c[1] * (1 - t) + c[2] * t, c[0] * (1 - t) + c[3] * t
                    na, nc = j[m] * (1 - s) + j[m + 1] * s, j[m] * (1 - t) + j[m + 1] * t
                    na, nc = na / np.linalg.norm(na), nc / np.linalg.norm(nc)
                    a, b = u + lg[m] * s, u + lg[m] * t
                    g = Face(np.array([A, B, C2, D2]), F[k].m, F[k].c, uv=np.array([(a, v1), (a, v0), (b, v0), (b, v1)]), n=np.array([na, na, nc, nc]))
                    g.dec = 0
                    g.ruban = np.array([(a, lar), (a, 0.0), (b, 0.0), (b, lar)]) + np.array([0.0, 0.61 * no])
                    neuf.append(g)
                u += lg[m]
    return [f for no, f in enumerate(F) if no not in pris] + neuf


def _plats(F):
    """Plaque découpée (façade percée d'un rond, tympan) : ses faces sont dans le même plan, elles lisent la même image d'un seul tenant, sans couture en étoile."""
    G = {}
    for f in F:
        if f.uv is None and f.n is None and not f.lisse and f.c["forme"] in ("raw", "brut", "quads", "prism") and mp.info(f.m)["genre"] == "trim" and not (mp.info(f.m)["jeu"] or "").startswith("Wall_"):
            n = _normale(f.p)
            G.setdefault((f.c["rang"], f.m, tuple(np.round(n, 2) + 0.0), round(float(f.p[0] @ n), 3)), []).append(f)
    for (rang, m, n, d), L in G.items():
        if len(L) < 5:
            continue
        P = np.concatenate([f.p for f in L])
        a, b = _plan(np.array(n))
        if np.ptp(P @ a) < np.ptp(P @ b) and mp.info(m)["classe"] != "bois":
            a, b = b, -a
        t = P @ b
        h = float(np.ptp(t))
        if h > H_PLEIN * 1.25 or h < 0.10:
            continue
        r = L[0].c["r"]
        k = min(1.0, H_PLEIN / h)
        for f in L:
            f.uv = np.stack([f.p @ a * k + r["u"], bandes.PLEIN[0] + r["v"] * max(0.0, H_PLEIN - h) + (f.p @ b - t.min()) * k], 1)


def _deplier(F):
    """UV de chaque face ; coupe celles qui dépassent le plein, et tous les 60 cm les grandes faces (pour les masques)."""
    out = []
    _decaler(F)
    F = _rubans(_profils(F))
    _plats(F)
    nus = {}                                                             # plans qui portent un grand pan d'enduit : ce qui affleure dans le même plan prend la même matière, sinon un linteau ou un angle fait un rectangle collé
    plan = lambda f, n: (f.m, *np.round(n, 2).tolist(), round(float(f.p[0] @ n) / 0.002))
    for f in F:
        if f.uv is None and len(f.p) == 4 and mp.info(f.m)["base"] == "Trim_Enduit" and _rectangle(f.p) and min(np.linalg.norm(f.p[1] - f.p[0]), np.linalg.norm(f.p[2] - f.p[1])) > 0.5:
            n = _normale(f.p)
            if abs(n[2]) < 0.05:
                k = plan(f, n)
                for j in range(-3, 4):                                    # à 6 mm près : _decaler bouge chaque bloc d'un ou deux millimètres
                    nus.setdefault(k[:-1] + (k[-1] + j,), []).append(f.c["rang"])
    perces = {}                                                          # mur percé (claustra, meneaux) : des bandes étroites, mais un seul enduit ; lues à part, elles montraient une fente à chaque trou
    for f in F:
        if f.uv is None and not f.lisse and len(f.p) == 4 and f.c["forme"] == "wall" and mp.info(f.m)["base"] == "Trim_Enduit":
            n = _normale(f.p)
            if abs(n[2]) < 0.05:
                perces.setdefault((f.c["rang"], plan(f, n)), []).append(f)
    for (rg, k), L in perces.items():
        Q = np.concatenate([f.p for f in L])
        if len(L) > 2 and np.ptp(Q[:, 2]) > 0.5 and np.hypot(np.ptp(Q[:, 0]), np.ptp(Q[:, 1])) > 0.5:
            for j in range(-3, 4):
                nus.setdefault(k[:-1] + (k[-1] + j,), []).append(rg)
    eclats = [f.p for f in F if f.m == "TN_Glass" and f.c["forme"] == "slab"] if any(f.m == "TN_Glass_Edge" and f.c["forme"] == "slab" for f in F) else []
    casse = (np.concatenate(eclats).min(0), np.concatenate(eclats).max(0)) if len(eclats) > 11 else None
    for f in F:
        i = mp.info(f.m)
        g = i["genre"]
        r = f.c["r"]
        if f.dec:
            r = dict(r, u=r["u"] + 1.37 * f.dec, v=(r["v"] + 0.37 * f.dec) % 1)
        P = f.p
        n = _normale(P)
        if f.uv is not None and not isinstance(f.uv, tuple):
            out.append(f)
            continue
        if g in ("carte", "scan") or (g in ("tuile", "interieur") and isinstance(f.uv, tuple)):
            if isinstance(f.uv, tuple):
                f.uv = f.uv[1] if f.m not in ("TN_Bark", "TN_Palm_Bark", "TN_Palm_Trunk") and not (f.m == "TN_Reed" and f.c["forme"] in ("tube", "sweep", "rod")) else f.uv[1][:, ::-1] * np.array([1, 1])      # écorce : le haut de la photo suit le tronc
            else:
                a, b = _plan(n)
                f.uv = np.stack([P @ a, P @ b], 1)
            out.append(f)
            continue
        if g == "verre" and isinstance(f.uv, tuple):                      # verre rond (lanterne, globe) : une seule image fait le tour
            q, (u0, v0, lu, lv) = f.uv[1], f.c.setdefault("rond", _etendue(F, f.c["rang"]))
            f.uv = np.stack([(q[:, 0] - u0) / max(lu, 1e-5) * (2 if lu > 1.6 * lv else 1), (q[:, 1] - v0) / max(lv, 1e-5) * (2 if lv > 1.6 * lu else 1)], 1)
            out.append(f)
            continue
        if g == "verre" or g == "eau":                                   # une image par vitre
            a, b = _plan(n)
            u, v = P @ a, P @ b
            if casse is not None:                                        # vitre brisée : une seule image pour toute la vitre, pas une par éclat
                q = [(P[:, k] - casse[0][k]) / max(casse[1][k] - casse[0][k], 1e-5) for k in np.sort(np.argsort(casse[1] - casse[0])[1:])]
                f.uv = np.clip(np.stack(q, 1), 0, 1)
                out.append(f)
                continue
            f.uv = np.stack([(u - u.min()) / max(np.ptp(u), 1e-5), (v - v.min()) / max(np.ptp(v), 1e-5)], 1)
            c = P.mean(0)
            if int(np.floor(abs(c[0]) * 7.3 + abs(c[1]) * 5.1 + abs(c[2]) * 3.7)) % 2:      # un vantail sur deux retourné : jamais deux fois la même crasse côte à côte
                f.uv[:, 0] = 1 - f.uv[:, 0]
            if min(np.ptp(u), np.ptp(v)) < 0.02:
                f.uv = f.uv * 0.02 + 0.49
            out.append(f)
            continue
        if isinstance(f.uv, tuple) and f.c["forme"] in ("slab", "prism") and not f.lisse and _rectangle(P) and min(np.linalg.norm(P[1] - P[0]), np.linalg.norm(P[2] - P[1])) > H_PLEIN:
            f.uv = None                                                  # grande dalle : coupée au plein comme une boîte
        if isinstance(f.uv, tuple):                                      # forme ronde : le long, puis autour, dans le plein
            q = f.uv[1]
            L = f.c.setdefault("rond", _etendue(F, f.c["rang"]))
            (u0, v0, lu, lv) = L
            if min(lu, lv) > H_PLEIN and i["classe"] == "mineral" and i["base"] == "Trim_Enduit":      # coupole, gros fût : la matière de mur, qui se répète dans les deux sens
                f.uv, f.m, f.grand = np.array(q, float), "MUR:" + f.m, True
                out.append(f)
                continue
            u, v = q[:, 0] - u0, q[:, 1] - v0
            if lv > H_PLEIN and lu < lv or (lv > lu and lv > 0.3):
                u, v, lu, lv = v, u, lv, lu
            k = min(1.0, H_PLEIN / max(lv, 1e-6))
            v = v * k + bandes.PLEIN[0] + r["v"] * max(0.0, H_PLEIN - lv)
            if f.lisse and lv > H_PLEIN:                                 # très gros : aller et retour dans le plein
                v = v
            f.uv = np.stack([u + r["u"], v], 1)
            out.append(f)
            continue
        if g in ("tuile", "interieur", "mur"):
            a, b = _plan(n)
            f.uv = np.stack([P @ a, P @ b], 1)
            if g == "tuile" and f.c["axe"] is not None and abs(f.c["axe"][2]) < 0.5 and f.m in ("TN_Reed",):
                f.uv = f.uv[:, ::-1] * np.array([1, -1])
            out.append(f)
            continue
        # trim sheet
        if f.c["forme"] == "slab" and i["classe"] in ("mineral", "lisse", "metal") and len(P) == 3:      # plaque découpée (merlon à gradins) : une seule nappe d'enduit, jamais une bande par triangle
            a, b = _plan(n)
            v = P @ b
            if "bas_plaque" not in f.c:
                L = np.concatenate([g2.p for g2 in F if g2.c["rang"] == f.c["rang"]])
                f.c["bas_plaque"] = float(L[:, 2].min()), float(np.ptp(L[:, 2]))
            if abs(n[2]) < 0.05 and f.c["bas_plaque"][1] < H_PLEIN:
                f.uv = np.stack([P @ a + r["u"], bandes.PLEIN[0] + r["v"] * (H_PLEIN - f.c["bas_plaque"][1]) + v - f.c["bas_plaque"][0]], 1)
                out.append(f)
                continue
            if abs(n[2]) < 0.05 and i["base"] == "Trim_Enduit":          # plus haute que le plein (mur percé d'un arc) : la matière de mur, d'un seul tenant
                f.uv, f.m, f.grand = np.stack([P @ a, P @ b], 1), "MUR:" + f.m, True
                out.append(f)
                continue
        axe = f.c["axe"] if f.c["axe"] is not None else _axe(P)
        if len(P) == 4 and f.c["axe"] is None:
            axe = _axe(P)
        rect = _rectangle(P)
        d1, d2 = (np.linalg.norm(P[1] - P[0]), np.linalg.norm(P[2] - P[1])) if len(P) == 4 else (0, 0)
        if (i["jeu"] or "").startswith("Wall_") and CTX["mur"]:                  # coins d'arc : la même matière que le mur autour
            a, b = _plan(n)
            f.uv, f.m, f.grand = np.stack([P @ a, P @ b], 1), "MUR:" + f.m, True
            out.append(f)
            continue
        grand = i["classe"] == "mineral" and i["base"] == "Trim_Enduit" and rect and (min(d1, d2) > 0.5 or f.uv is None and plan(f, n) in nus)
        if grand:                                                        # grande face d'enduit : la matière de mur du palier 1
            nu, nv = max(1, round(d1 / 0.6)), max(1, round(d2 / 0.6))
            a, b = _plan(n)
            for Q in _couper(f, nu, nv, None, None):
                h = Face(Q, "MUR:" + f.m, f.c, uv=np.stack([Q @ a, Q @ b], 1), lisse=f.lisse)
                h.grand = True
                out.append(h)
            continue
        uv = _uv_bande(P, n, axe, r)
        gros = CTX["coupe"] and rect and max(d1, d2) > CTX["coupe"] * 1.6 and min(d1, d2) > 0.07
        if (uv is None or gros) and rect:
            nu = nv = 1
            if d1 >= d2:
                nv = math.ceil(d2 / H_PLEIN)
            else:
                nu = math.ceil(d1 / H_PLEIN)
            if uv is None:                                               # les bandes suivent le grand côté, quel que soit l'axe de la pièce
                axe = (P[1] - P[0]) / d1 if d1 >= d2 else (P[2] - P[1]) / d2
            if gros:
                nu, nv = max(nu, round(d1 / CTX["coupe"])), max(nv, round(d2 / CTX["coupe"]))
                f.c["bloc"] = (uv, P, n)
            for Q in _couper(f, nu, nv, None, None):
                h = Face(Q, f.m, f.c, uv=_uv_bande(Q, n, axe, r) if uv is None else _uv_dans(Q, P, uv), n=None, lisse=f.lisse)
                if h.uv is None:
                    a, b = _plan(n)
                    h.uv = np.stack([Q @ a, (Q @ b) % 1.0 + bandes.PLEIN[0]], 1)
                out.append(h)
            continue
        if uv is None:                                                   # grand polygone quelconque : réduit au plein
            a = axe - n * float(axe @ n)
            a = _axe(P) if np.linalg.norm(a) < 0.2 else a / np.linalg.norm(a)      # bout d'une barre : son axe est perpendiculaire à la face
            b = np.cross(n, a)
            if np.ptp(P @ b) > np.ptp(P @ a):
                a, b = b, -a
            if i["classe"] == "mineral" and i["base"] == "Trim_Enduit" and np.ptp(P @ b) > 0.5:
                a, b = _plan(n)
                f.uv, f.m, f.grand = np.stack([P @ a, P @ b], 1), "MUR:" + f.m, True
                out.append(f)
                continue
            v0 = float((P @ b).min())
            f.c["tranche"] = True
            for k, Q in enumerate(_tranches(P, b, v0, H_PLEIN)):              # tranches retournées une fois sur deux : le dessin se suit sans couture
                t = (Q @ b) - v0
                t = np.abs((t + H_PLEIN) % (2 * H_PLEIN) - H_PLEIN)
                out.append(Face(Q, f.m, f.c, uv=np.stack([Q @ a + r["u"], bandes.PLEIN[0] + t], 1), n=f.n if isinstance(f.n, str) else None, lisse=f.lisse))
            continue
        f.uv = uv
        out.append(f)
    return out


def _tranches(P, b, v0, pas):
    """Coupe un polygone plat, même creux, par des plans espacés de `pas` le long de b."""
    if np.ptp(P @ b) <= pas * 1.001:
        return [P]
    bm = bmesh.new()
    bm.faces.new([bm.verts.new(p) for p in P])
    z = v0 + pas
    while z < (P @ b).max() - 1e-4:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=b * z, plane_no=b)
        z += pas
    L = [np.array([v.co for v in f.verts], float) for f in bm.faces]
    bm.free()
    return L


def _fondre(F):
    """Réunit les faces plates voisines d'un même morceau quand leurs UV se suivent : aucune découpe inutile. Les découpes des masques restent."""
    parc, ordre = {}, []
    for f in F:
        k = f.c["rang"]
        if k not in parc:
            parc[k] = []
            ordre.append(k)
        parc[k].append(f)
    out = []
    for k in ordre:
        L = parc[k]
        c = L[0].c
        if len(L) < 2 or c["forme"] in ("nappes", "cards", "scan", "card", "tissu") or (c["forme"] == "grid" and any(f.lisse for f in L)) or c["inf"]["genre"] not in ("trim", "tuile", "interieur") or "bloc" in c or "tranche" in c or any(f.grand or f.n is not None for f in L):
            out += L
            continue
        vus, double = set(), False
        for f in L:                                                      # deux faces dans le même plan ?
            n = _normale(f.p)
            q = (f.m, *np.round(n, 2), round(float(n @ f.p[0]), 3))
            if q in vus:
                double = True
                break
            vus.add(q)
        if not double:
            out += L
            continue
        bm = bmesh.new()
        lu, li = bm.loops.layers.uv.new("u"), bm.faces.layers.int.new("i")
        cle, ms, ok = {}, sorted({f.m for f in L}), True
        for no, f in enumerate(L):
            vs = []
            for p in f.p:
                q = tuple(np.round(p, 5))
                if q not in cle:
                    cle[q] = bm.verts.new(p)
                vs.append(cle[q])
            try:
                b = bm.faces.new(vs)
            except ValueError:
                ok = False
                break
            b[li], b.material_index, b.smooth = no, ms.index(f.m), f.lisse
            for l, u in zip(b.loops, f.uv):
                l[lu].uv = u
        if ok:
            bm.normal_update()                                           # sans cela, aucune face n’est reconnue plate
            bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.3), use_dissolve_boundaries=False, verts=bm.verts[:], edges=bm.edges[:], delimit={"MATERIAL", "UV"})
            for b in bm.faces:
                g = L[b[li]]
                out.append(Face(np.array([v.co for v in b.verts], float), ms[b.material_index], g.c, uv=np.array([l[lu].uv for l in b.loops], float), lisse=g.lisse))
        else:
            out += L
        bm.free()
    return out


def _biseauter(F):
    """Arrondit les arêtes vives des formes qui ne sont pas des boîtes simples (moulures, consoles, arcs, panneaux), et grignote un peu les longs bords d'enduit et de pierre : le contour n'est plus tiré à la règle.
    Les faces gardent leur lumière plate, seul le petit pan cassé tourne d'une face à l'autre."""
    parc, ordre = {}, []
    for f in F:
        k = f.c["rang"]
        if k not in parc:
            parc[k] = []
            ordre.append(k)
        parc[k].append(f)
    if not F:
        return F
    X = np.concatenate([f.p[:, 0] for f in F])
    x0, x1 = X.min(), X.max()

    def poids(k):
        Q = np.concatenate([f.p for f in parc[k]])
        e = np.sort(np.ptp(Q, axis=0))
        return -float(e[2] * e[1])
    fait = {}
    for k in sorted(ordre, key=poids):
        L = parc[k]
        c = L[0].c
        cl = c["inf"]["classe"]
        if CTX["reste"] < 12:
            break
        if cl not in CHANFREIN or k in CTX.get("lames", ()) or c["forme"] in ("nappes", "cards", "scan", "card", "dome", "tissu") or any(f.lisse or (isinstance(f.n, np.ndarray) and f.ruban is None) or not (f.m.startswith("MUR:") or mp.info(f.m)["genre"] == "trim") for f in L):
            continue
        Q = np.concatenate([f.p for f in L])
        e = np.sort(np.ptp(Q, axis=0))
        if e[0] < {"mineral": 0.018, "bois": 0.010, "metal": 0.012}.get(cl, 0.012) or e[2] < 0.06:
            continue
        w = min(CHANFREIN[cl], 0.22 * float(e[0]))
        r = _rnd(CTX["nom"], CTX["piece"], k, "biseau")
        bm = bmesh.new()
        for q, w_ in (("u", 0), ("r", 0), ("i", 1), ("p", 1)):            # toutes les couches d'abord : en créer une plus tard périme les faces déjà lues
            (bm.faces.layers.int if w_ else bm.loops.layers.uv).new(q)
        lu, lr, li, lp = bm.loops.layers.uv["u"], bm.loops.layers.uv["r"], bm.faces.layers.int["i"], bm.faces.layers.int["p"]
        cle, ok = {}, True
        for no, f in enumerate(L):
            vs = []
            for p in f.p:
                q = tuple(np.round(p, 5) + 0.0)
                if q not in cle:
                    cle[q] = bm.verts.new(p)
                vs.append(cle[q])
            try:
                b = bm.faces.new(vs)
            except ValueError:
                ok = False
                break
            b[li] = no
            for j, l in enumerate(b.loops):
                l[lu].uv = f.uv[j]
                l[lr].uv = f.ruban[j] if f.ruban is not None else (0.0, 0.0)
        if not ok:
            bm.free()
            continue
        t0 = sum(len(f.p) - 2 for f in L)
        ronge = cl == "mineral" and e[2] > 0.7 and not any(f.ruban is not None and not f.profil for f in L) and CTX["reste"] > 60
        coups = []                                                       # vrais éclats : trois coupes serrées, la pointe du milieu rentre dans la matière
        courbe = any(f.ruban is not None and not f.profil for f in L)
        if ronge:                                                        # coupes à pas irrégulier : le bord pourra bouger entre deux
            ax = int(np.argmax(np.ptp(Q, axis=0)))
            n = np.zeros(3)
            n[ax] = 1.0
            bm.normal_update()

            def vives():                                                 # seules les faces qui bordent une arête vive sont coupées
                S = {b for a in bm.edges if len(a.link_faces) == 2 and a.is_convex and a.calc_face_angle(0.0) > 0.61 and abs((a.verts[0].co - a.verts[1].co)[ax]) > 0.01 for b in a.link_faces}
                return list({v for b in S for v in b.verts}) + list({a for b in S for a in b.edges}) + list(S), len(S)
            nv = max(4, vives()[1])
            z = Q[:, ax].min() + r.uniform(0.15, 0.4)
            nb = max(1, min(int(e[2] / 0.24), int(CTX["reste"] / (4.0 * nv))))
            zs = []
            while z < Q[:, ax].max() - 0.12:
                bmesh.ops.bisect_plane(bm, geom=vives()[0], dist=1e-5, plane_co=n * z, plane_no=n)
                zs.append(z)
                z += r.uniform(0.6, 1.4) * e[2] / nb
            for _ in range(min(5, int(e[2] / 0.45) + 1, int(CTX["reste"] / (10.0 * nv)))):
                c0 = r.uniform(Q[:, ax].min() + 0.08, Q[:, ax].max() - 0.08)
                if any(abs(c0 - x) < 0.14 for x, _, _ in coups):
                    continue
                g_, d_ = r.uniform(0.014, 0.045), r.uniform(0.014, 0.045)
                if any(abs(z - q) < 0.013 for z in (c0 - g_, c0, c0 + d_) for q in zs):      # deux coupes presque au même endroit : une lamelle sans chanfrein
                    continue
                coups.append((c0, g_, d_))
                for z in (c0 - g_, c0, c0 + d_):
                    bmesh.ops.bisect_plane(bm, geom=vives()[0], dist=1e-5, plane_co=n * z, plane_no=n)
        bm.normal_update()
        bout = lambda v: CTX["raccord"] and (abs(v.co.x - x0) < 2e-3 or abs(v.co.x - x1) < 2e-3)
        A = [a for a in bm.edges if len(a.link_faces) == 2 and a.is_convex and a.calc_length() > 0.012 and a.calc_face_angle(0.0) > 0.61 and not (bout(a.verts[0]) and bout(a.verts[1]))]
        if not A:
            bm.free()
            continue
        R = bmesh.ops.bevel(bm, geom=A, offset=w, offset_type="OFFSET", segments=1, profile=0.5, affect="EDGES", clamp_overlap=True, material=-1)
        pans = set(R["faces"])
        t1 = sum(len(b.verts) - 2 for b in bm.faces)
        if t1 - t0 > CTX["reste"] or not pans or any(b.calc_area() < 1e-10 for b in bm.faces):
            bm.free()
            continue
        bm.normal_update()
        nor = {b: np.array(b.normal) for b in bm.faces}
        if cl == "mineral":                                              # bord grignoté : chaque point du pan recule un peu dans sa face, parfois d'un vrai éclat
            plan = {}
            etroit = {b: b.calc_area() / max(a.calc_length() for a in b.edges) for b in bm.faces}      # largeur de chaque face
            for b in bm.faces:
                if b not in pans:
                    P = np.array([v.co for v in b.verts])
                    M = np.c_[P - P[0], np.ones(len(P))]
                    plan[b] = (P[0], np.linalg.lstsq(M, np.array([l[lu].uv for l in b.loops]), rcond=None)[0])
            for v in bm.verts:
                gr = [b for b in v.link_faces if b not in pans]
                pe = [b for b in v.link_faces if b in pans]
                if not gr or not pe or bout(v) or any(float(nor[gr[0]] @ nor[g]) < 0.999 for g in gr[1:]):
                    continue
                n, p = nor[gr[0]], np.array(v.co)
                d = sum((p - np.array(b.calc_center_median()) for b in pe), np.zeros(3))
                d = d - n * float(d @ n)
                l = np.linalg.norm(d)
                if l < 1e-6:
                    continue
                s = min(abs(r.gauss(0, 1)) * (0.52 if float(e[0]) > 0.04 else 0.36) * w, 0.12 * float(e[0]) + 0.3 * w)
                if float(e[1]) < 0.075:                                  # petite pièce (denticule) : à peine ébréchée, sinon elle perd sa forme
                    s *= 0.35
                if courbe:                                               # sur une courbe, un point qui recule fait un angle : on y touche à peine
                    s *= 0.25
                for c0, g_, d_ in coups:
                    if abs(p[ax] - c0) < 1e-3 and r.random() < 0.55:
                        s = min(r.uniform(1.3, 2.9) * w, 0.20 * float(e[0]) + 0.5 * w)
                        CTX["coups"].add(tuple(np.round(p + d / l * s, 3) + 0.0))
                    elif c0 - g_ - 1e-3 < p[ax] < c0 + d_ + 1e-3:
                        s = 0.0
                s = min(s, 0.30 * min(etroit[g] for g in gr))            # filet étroit : ses deux bords ne se croisent jamais, sinon la face se retourne et devient noire
                v.co = p + d / l * s
            for b, (o, M) in plan.items():
                for l in b.loops:
                    l[lu].uv = np.r_[np.array(l.vert.co) - o, 1.0] @ M
            # coupes devenues inutiles : là où un seul côté est grignoté (ou aucun), les tranches se recollent
            for b in pans:
                b[lp] = 1
            G = {}
            for a in bm.edges:
                if len(a.link_faces) == 2 and not a.link_faces[0][lp] and not a.link_faces[1][lp] and a.link_faces[0][li] == a.link_faces[1][li]:
                    G.setdefault(a.link_faces[0][li], []).append(a)
            D = [a for A in G.values() if any(not any(q[lp] for q in v.link_faces) for a in A for v in a.verts) for a in A]
            if D:
                bmesh.ops.dissolve_edges(bm, edges=D, use_verts=True, use_face_split=False)
                bm.normal_update()
                t1 = sum(len(b.verts) - 2 for b in bm.faces)
            # les points qui n'ont presque pas reculé ne servent à rien : on recolle, si le gain en vaut la peine
            for a in bm.edges:
                q = a.link_faces
                a.seam = len(q) != 2 or (q[0][li] != q[1][li] or q[0][lp] != q[1][lp]) and a.calc_face_angle(0.0) < 0.35      # une vraie arête ne se recolle pas, inutile de la protéger
            c = bm.copy()
            bmesh.ops.dissolve_limit(c, angle_limit=math.radians(0.3), use_dissolve_boundaries=False, verts=c.verts[:], edges=c.edges[:], delimit={"SEAM", "UV"})
            gain = t1 - sum(len(b.verts) - 2 for b in c.faces)
            c.free()
            if gain > 2:
                bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.3), use_dissolve_boundaries=False, verts=bm.verts[:], edges=bm.edges[:], delimit={"SEAM", "UV"})
                bm.normal_update()
                t1 -= gain
            pans = {b for b in bm.faces if b[lp]}
            nor = {b: np.array(b.normal) for b in bm.faces}
        propre = {}                                                      # lumière de chaque coin : celle de sa grande face, ou la moyenne le long d'une courbe

        def coin(v, b):
            if (v, b) not in propre:
                n = nor[b]
                if L[b[li]].ruban is not None:
                    n = sum((nor[g] for g in v.link_faces if g not in pans and L[g[li]].ruban is not None and float(nor[g] @ n) > 0.80), np.zeros(3))
                    n = n / (np.linalg.norm(n) + 1e-12)
                propre[v, b] = n
            return propre[v, b]
        S = []
        for b in bm.faces:
            f = L[b[li]]
            P = np.array([v.co for v in b.verts], float)
            if b not in pans:
                g = Face(P, f.m, f.c, uv=np.array([l[lu].uv for l in b.loops], float), n=np.array([coin(v, b) for v in b.verts]))
                g.grand = f.grand
                if f.ruban is not None:
                    g.ruban = np.array([l[lr].uv for l in b.loops], float)
            else:
                N = []
                for v in b.verts:
                    gr = [q for q in v.link_faces if q not in pans]
                    q = max(gr, key=lambda q: float(nor[q] @ nor[b])) if gr else None
                    N.append(coin(v, q) if q and float(nor[q] @ nor[b]) > 0.2 else nor[b])
                m = f.m[4:] if f.m.startswith("MUR:") else f.m
                a = _axe(P)
                h = np.cross(nor[b], a)
                u, t = P @ a, P @ h
                q = bandes.choisir(float(np.ptp(t))) if len(P) == 4 else None
                rr = f.c["r"]
                vv = q[1] + (t - t.min()) / max(float(np.ptp(t)), 1e-6) * (q[2] - q[1]) if q else bandes.PLEIN[0] + 0.2 + rr["v"] * 0.5 + t - t.min()
                g = Face(P, m, f.c, uv=np.stack([u + rr["u"], vv], 1), n=np.array(N))
            g.dec = 0
            S.append(g)
        bm.free()
        CTX["reste"] -= t1 - t0
        BILAN["chanfreins"] += 1
        fait[k] = S
    out = []
    for k in ordre:
        out += fait.get(k, parc[k])
    return out


def _uv_dans(Q, P, uv):
    """UV d'un morceau de rectangle : les mêmes que celles du rectangle entier."""
    e1, e2 = P[1] - P[0], P[3] - P[0]
    s, t = (Q - P[0]) @ e1 / (e1 @ e1), (Q - P[0]) @ e2 / (e2 @ e2)
    return uv[0] + s[:, None] * (uv[1] - uv[0]) + t[:, None] * (uv[3] - uv[0])


def _etendue(F, rang):
    Q = np.concatenate([f.uv[1] for f in F if f.c["rang"] == rang and isinstance(f.uv, tuple)])
    return Q[:, 0].min(), Q[:, 1].min(), np.ptp(Q[:, 0]), np.ptp(Q[:, 1])


def _vers_le_haut(V, idx, U):
    """Par face : de combien la carte d'usure avance quand on monte d'un mètre. Une coulure cherche ainsi la tache qui est au-dessus d'elle ; face couchée : zéro, l'eau n'y file pas."""
    P = np.array([tuple(v) for v in V], float).reshape(-1, 3)
    n = np.array([len(I) for I in idx])
    G = np.zeros((len(idx), 2))
    for k in np.unique(n):
        q = np.nonzero(n == k)[0]
        A = P[np.array([idx[i] for i in q])]
        B = np.array([np.asarray(U[i], float) for i in q])
        A, B = A - A.mean(1, keepdims=True), B - B.mean(1, keepdims=True)
        J = np.linalg.pinv(A, rcond=1e-3) @ B                              # dU = dP . J, dans le plan de la face
        G[q] = J[:, 2]
    l = np.linalg.norm(G, axis=1, keepdims=True)
    G *= np.minimum(1.0, 1.2 / np.maximum(l, 1e-9))
    return np.repeat(G, n, axis=0)


def _uv_usure(F):
    """Seconde carte UV, en mètres : u le long du fil, v autour du morceau, sans saut d'une face à l'autre. La peinture écaillée tourne donc avec l'arête."""
    parc, out = {}, []
    for f in F:
        parc.setdefault(f.c["rang"], []).append(f)
    rep = {}
    for k, L in parc.items():
        c = L[0].c
        r = _rnd(CTX["nom"], CTX["piece"], k, "usure")
        d = np.array([r.uniform(0, 3), r.uniform(0, 3)])
        if c.get("rond") is not None and c["forme"] not in ("prism", "slab"):
            rep[k] = (None, None, d)                                     # forme ronde : ses propres UV se suivent déjà
            continue
        Q = np.concatenate([f.p for f in L])
        a = c["axe"]
        if a is None:
            e = Q.max(0) - Q.min(0)
            a = np.eye(3)[int(np.argmax(e))]
        a = np.asarray(a, float) / (np.linalg.norm(a) + 1e-12)
        x = np.eye(3)[int(np.argmin(np.abs(a)))]
        b = np.cross(a, x)
        b /= np.linalg.norm(b)
        rep[k] = (a, b, d)
    for f in F:
        a, b, d = rep[f.c["rang"]]
        if f.ruban is not None or a is None:
            out.append((f.ruban if f.ruban is not None else f.uv) + d)
            continue
        c2, n = np.cross(a, b), _normale(f.p)
        if abs(float(n @ a)) > 0.75:                                     # bout du morceau : ses deux directions à plat, sinon les écailles s'étirent en rayures
            out.append(np.stack([f.p @ b, f.p @ c2], 1) + d + 0.37)
            continue
        t = np.cross(a, n)
        s = 0.93 if abs(float(t @ (b + 0.93 * c2))) >= abs(float(t @ (b - 0.93 * c2))) or abs(float(t @ (b + 0.93 * c2))) > 0.5 else -0.93      # face en biais : on prend la diagonale qui ne l'écrase pas
        out.append(np.stack([f.p @ a, f.p @ (b + s * c2)], 1) + d)
    return out


def _masques(V, N, F, idx, lod):
    """Couleur des points : R usure, G creux (rayons), B humidité, A nuance."""
    m = len(V)
    C = np.zeros((m, 4), np.float32)
    C[:, 3] = 0.5
    ref = [None] * m
    for f, I in zip(F, idx):
        for i in I:
            ref[i] = f
    polys = [tuple(int(i) for i in I) for f, I in zip(F, idx) if mp_genre(f.m) not in ("verre", "carte")]
    arbre = BVHTree.FromPolygons([tuple(v) for v in V], polys) if polys else None
    nr = 12 if lod == 0 else 6
    dirs = []
    g = math.pi * (3 - math.sqrt(5))
    for k in range(nr):
        z = math.sqrt(1 - (k + 0.5) / nr)
        r = math.sqrt(1 - z * z)
        dirs.append((r * math.cos(g * k), r * math.sin(g * k), z))
    z0 = V[:, 2].min() if m else 0
    zh = -CTX["pivot"][2] if CTX["sol"] else z0
    D = 0.22
    for i in range(m):
        f = ref[i]
        if f is None:
            continue
        r = f.c["r"]
        n = Vector(N[i])
        if n.length < 0.5:
            continue
        q = n.to_track_quat("Z", "Y")
        o = Vector(V[i]) + n * 0.004
        s = 0.0
        for d in dirs:
            w = q @ Vector(d)
            t = 1.0
            if arbre:
                h = arbre.ray_cast(o, w, D)
                if h[0] is not None:
                    t = h[3] / D
            oy = o.y + CTX["pivot"][1]
            if CTX["mur"] and w.y > 1e-3 and oy < 0:                     # le mur, derrière la pièce
                k = -oy / w.y
                if k < D and not _dans_trou(o + w * k):
                    t = min(t, k / D)
            s += 1 - t
        s /= nr
        C[i, 1] = min(1.0, max(0.0, (s - 0.10) * 1.75))
        C[i, 3] = r["ton"]
        z = V[i, 2]
        if CTX["sol"]:
            C[i, 2] = max(0.0, 1 - (z - zh) / 0.45) * 0.75
        elif N[i][2] < -0.5 and CTX["mur"]:
            C[i, 2] = 0.40
        if f.c["inf"]["classe"] in ("metal", "lisse"):                   # l'eau file sur le métal et le plastique
            C[i, 2] *= 0.35
        u = 0.12 + 0.26 * r["use"]
        if f.c["inf"]["classe"] == "metal" and CTX["sol"]:               # la rouille monte du sol
            u = max(u, 0.95 * max(0.0, 1 - (z - zh) / 0.32))
        if f.c["forme"] == "ruban" and f.c["inf"]["classe"] == "metal":  # fer cintré à chaud : la peinture y tient moins bien que sur une barre droite
            u = max(u, 0.40 + 0.26 * r["use"])
        if CTX["cat"] == "SHUT" and f.c["inf"]["classe"] == "bois":      # volet : l'eau descend de lame en lame, la peinture lâche surtout en bas
            u = 0.05 + 0.14 * r["use"] + 0.42 * max(0.0, 1 - (z - z0) / 0.55)
        if CTX["cat"] == "TERR" and f.c["inf"]["classe"] == "bois" and z - zh > 0.52:      # dossier : les mains et les vestes polissent les traverses
            u = max(u, 0.46 + 0.30 * r["use"])
        if CTX["vif"][i] and f.c["inf"]["classe"] in ("metal", "bois", "mineral"):
            u = max(u, 0.56 + 0.12 * r["use"])
        if f.c["inf"]["classe"] == "bois" and CTX["sol"]:               # pieds de meuble : la serpillière et les chaussures mangent le bas
            u = max(u, 0.78 * max(0.0, 1 - (z - zh) / 0.20))
        if f.c["forme"] == "dome" and f.c["inf"]["classe"] == "metal":   # têtes de vis et rivets : la rouille commence là
            u = max(u, 0.86)
        if CTX["cat"] == "DOOR" and CTX["piece"].startswith(("Leaf", "Wicket")):
            zb = z + CTX["pivot"][2]
            if zb < 0.62:
                u = max(u, 0.72 * (1 - max(zb, 0) / 0.62) + 0.24)                  # coups de pied, serpillière : panneaux et montants s'abîment ensemble
            p = CTX.get("poignee")
            if p is not None:
                dd = math.hypot(V[i, 0] + CTX["pivot"][0] - p[0], z + CTX["pivot"][2] - p[2])
                u = max(u, 0.80 * max(0.0, 1 - dd / 0.32))
        if CTX["coups"] and tuple(np.round(V[i], 3) + 0.0) in CTX["coups"]:      # éclat : la matière du dessous est à nu
            u = 1.0
        C[i, 0] = min(1.0, u)
        if f.grand:                                                      # grandes faces de mur : A = enduit tombé
            C[i, 0] = 0.0
            bas = max(0.0, 1 - (z - z0) / 0.7) if CTX["bas_mur"] else 0.0
            x = _rnd(round(float(V[i, 0]), 2), round(float(z), 2)).random() if len(f.p) == 4 else 0.5      # pan découpé d'un arc : une valeur par point dessinerait des rayons jusqu'aux coins
            C[i, 3] = min(0.8, 0.55 * bas * (0.3 + x) + (0.25 if x > 0.88 else 0.0))
            C[i, 2] = max(C[i, 2], bas * 0.8)
    for f, I in zip(F, idx):                                              # grande face sans point au milieu : la crasse et la rouille des bords ne doivent pas la remplir
        if not f.grand and not f.lisse and len(f.p) > 2:
            e = [np.linalg.norm(f.p[q] - f.p[q - 1]) for q in range(len(f.p))]
            if sorted(e)[-2] > 0.30 and _aire(f.p) > 0.09:
                C[I, 1] = np.minimum(C[I, 1], 0.30)
                C[I, 0] = np.minimum(C[I, 0], 0.66)
    return C


def _dans_trou(p):
    o = CTX["ouverture"]
    return bool(o) and 0 < p.x + CTX["pivot"][0] < o[0] and 0 < p.z + CTX["pivot"][2] < o[1]


def mp_genre(m):
    return "mur" if m.startswith("MUR:") else mp.info(m)["genre"]


def compter(mbs, pivots=None):
    """Triangles d'une pièce avant les arêtes cassées (pour choisir la finesse)."""
    t, c, r = 0, CTX["chanfrein"], CTX["reste"]
    CTX["chanfrein"] = False
    for nom, mb in mbs:
        _placer(nom)
        F, vol, _ = _faces(mb, nom)
        t += sum(len(f.p) - 2 for f in _fondre(_deplier(_cacher(F, vol))))
    CTX["chanfrein"], CTX["reste"] = c, r
    return t


def _placer(nom):
    base = re.sub(r"_LOD\d$", "", nom)
    CTX["pivot"], CTX["piece"] = CTX["pivots"].get(base, ((0, 0, 0), ""))


def maillage(mb, nom):
    _placer(nom)
    F, vol, lisses = _faces(mb, nom)
    F = _cacher(F, vol)
    F = _fondre(_deplier(F))
    if CTX["chanfrein"] and mb.lod == 0:
        F = _biseauter(F)
    # sommets : partagés à l'intérieur d'un morceau, jamais entre deux morceaux
    V, idx, cle = [], [], {}
    for f in F:
        I = []
        for p in f.p:
            k = (f.c["rang"], f.m, *np.round(p, 5))
            if k not in cle:
                cle[k] = len(V)
                V.append(p)
            I.append(cle[k])
        garde = [q for q in range(len(I)) if I[q] != I[q - 1]]           # bout d'une nappe refermée en un point : le quad devient un triangle
        if 3 <= len(garde) < len(I):
            f.p, f.uv, I = f.p[garde], f.uv[garde], [I[q] for q in garde]
            if f.ruban is not None:
                f.ruban = f.ruban[garde]
            if isinstance(f.n, np.ndarray):
                f.n = f.n[garde]
        idx.append(I)
    bons = [(f, I) for f, I in zip(F, idx) if len(set(I)) == len(I)]
    vus = set()
    F, idx = [], []
    for f, I in bons:                                                    # deux fois la même face : une seule reste
        k = frozenset(I)
        if k not in vus:
            vus.add(k)
            F.append(f)
            idx.append(I)
    V = np.array(V, np.float64) if V else np.zeros((0, 3))
    # normales : pondérées par la surface sur les formes rondes et les arêtes cassées, plates ailleurs
    NV = np.zeros((len(V), 3))
    NL = np.zeros((len(V), 3))
    nf = [_normale(f.p) for f in F]
    for f, I, n in zip(F, idx, nf):
        a = _aire(f.p)
        for i in I:
            NV[i] += n * (a + 1e-9)
            if f.lisse:
                NL[i] += n * (a + 1e-9)
    # forme tournée (pied de lampe, balustre, lanterne) : la lumière tourne sans facette, mais une arête du profil reste une arête
    autour = {}
    for k, (f, I) in enumerate(zip(F, idx)):
        if f.lisse and "cotes" in f.c:
            for i in I:
                autour.setdefault(i, []).append(k)
    aire = {k: _aire(F[k].p) for L in autour.values() for k in L}
    vif = np.zeros(len(V))
    tourne = {}
    for i, L in autour.items():
        s = math.cos(math.radians(max(48.0, 1.15 * 360.0 / F[L[0]].c["cotes"])))
        for k in L:
            n = sum((nf[q] * aire[q] for q in L if float(nf[q] @ nf[k]) > s), np.zeros(3))
            l = np.linalg.norm(n)
            tourne[k, i] = tuple(n / l) if l > 1e-12 else tuple(nf[k])
            for q in L:                                                  # arête qui dépasse : c'est elle qui s'use
                if float(nf[q] @ nf[k]) < 0.82 and float((F[q].p.mean(0) - V[i]) @ nf[k]) < -1e-4:
                    vif[i] = 1.0
    NV /= np.linalg.norm(NV, axis=1, keepdims=True) + 1e-12
    NL /= np.linalg.norm(NL, axis=1, keepdims=True) + 1e-12
    loops = []
    faits = []
    for f, I, n in zip(F, idx, nf):
        if isinstance(f.n, np.ndarray):
            loops += [tuple(x) for x in f.n]
        elif f.lisse and "cotes" in f.c:
            k = len(faits)
            loops += [tourne[k, i] for i in I]
        elif f.lisse:
            loops += [tuple(NL[i]) if NL[i] @ n > 0.5 else tuple(n) for i in I]
        else:
            loops += [tuple(n)] * len(I)
        faits.append(None)
    me = bpy.data.meshes.new(nom)
    me.from_pydata([tuple(v) for v in V], [], idx)
    mats = {}
    for f in F:
        if f.m not in mats:
            mats[f.m] = len(mats)
            me.materials.append(mp.mur_facade(f.m[4:]) if f.m.startswith("MUR:") else mp.materiau(f.m))
    me.polygons.foreach_set("material_index", [mats[f.m] for f in F])
    uv = me.uv_layers.new(name="UVMap")
    if F:
        uv.data.foreach_set("uv", np.concatenate([f.uv for f in F]).astype(np.float32).ravel())
        u2 = me.uv_layers.new(name=groupes.UV2)
        u2.data.foreach_set("uv", np.concatenate(_uv_usure(F)).astype(np.float32).ravel())
        u3 = me.uv_layers.new(name=groupes.UVHAUT)
        u3.data.foreach_set("uv", _vers_le_haut(V, idx, _uv_usure(F)).astype(np.float32).ravel())
        me.uv_layers["UVMap"].active = True
        me.uv_layers["UVMap"].active_render = True
    CTX["vif"] = vif
    C = _masques(V, NV, F, idx, mb.lod)
    a = me.color_attributes.new(groupes.COUCHE, "FLOAT_COLOR", "POINT")
    if len(V):
        a.data.foreach_set("color", C.ravel())
        # numéro du morceau : le jeu pourra le détacher (barreau, lame, panneau)
        p = me.attributes.new("tn_piece", "INT", "POINT")
        num = {}
        t = np.zeros(len(V), np.int32)
        for f, I in zip(F, idx):
            t[I] = num.setdefault(f.c["rang"], len(num))
        p.data.foreach_set("value", t)
        if CTX["tissu"]:                                                 # tissus : couleurs réservées au vent, et place dans la carte d'épaisseur ; le reste de la pièce ne bouge pas
            D = [None] * len(V)
            for f, I in zip(F, idx):
                for i in I:
                    D[i] = D[i] or CTX["tissu"].get((f.c["rang"], *np.round(V[i], 5)))
            a = me.color_attributes.new(groupes.VENT, "FLOAT_COLOR", "POINT")
            a.data.foreach_set("color", np.array([(d[2], d[3], 0, 1) if d else (0, 0, 0, 1) for d in D], np.float32).ravel())
            u4 = me.uv_layers.new(name=groupes.UVTISSU)
            u4.data.foreach_set("uv", np.array([D[i][:2] if D[i] else (0, 0) for I in idx for i in I], np.float32).ravel())
            me.color_attributes.active_color = me.color_attributes[groupes.COUCHE]
            me.uv_layers["UVMap"].active = True
            me.uv_layers["UVMap"].active_render = True
    me.polygons.foreach_set("use_smooth", [True] * len(F))
    if loops:
        for f, p in zip(F, me.polygons):                                  # une lumière tournée à l'envers de sa face fait une fente noire : on reprend celle de la face
            if f.c["forme"] not in ("nappes", "cards", "card", "scan", "tissu"):
                for i in p.loop_indices:
                    if float(np.dot(loops[i], p.normal)) < 0.08:
                        loops[i] = tuple(p.normal)
        me.normals_split_custom_set(loops)
    me.update()
    return me
