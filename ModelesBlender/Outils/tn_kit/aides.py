"""Petites aides communes aux nouveaux modules : tubes, cadres, volutes, toiles, feuillages."""
import json
import math
import os
import random

from mathutils import Matrix, Vector

from .core import _droits, MB, arc_points, d_handle
import numpy as np
from . import tissu as ts

PI = math.pi


def tole(mb, x0, x1, prof, mat="TN_Corrugated", thick=0.004, pas=0.5):
    """Tôle ondulée : nappe plate, les ondes viennent de la normal map et de la height map."""
    mb.sheet(x0, x1, prof, mat, stepx=pas, thick=thick)


def tubes(mb, segs, r, mat, seg=8):
    for a, b in segs:
        mb.tube(a, b, r, mat, seg=seg)


def cadre(mb, x0, z0, x1, z1, y0, y1, l, mat, bas=True):
    """Cadre rectangulaire vertical (plan XZ), montants pleine hauteur."""
    mb.box((x0, y0, z0), (x0 + l, y1, z1), mat)
    mb.box((x1 - l, y0, z0), (x1, y1, z1), mat)
    mb.box((x0 + l, y0, z1 - l), (x1 - l, y1, z1), mat)
    if bas:
        mb.box((x0 + l, y0, z0), (x1 - l, y1, z0 + l), mat)


def fer(mb, pts, w, mat="TN_Metal_Dark", y=0.0, d=None, bouts=True, fin=1.0):
    """Fer plat ou carré qui suit des points (x, z) dans le plan y ; section constante, angles raccordés."""
    if len(pts) > 1:
        mb.ruban([(p[0], p[1]) for p in pts], w, mat, y=y, d=d, bouts=bouts, fin=fin)


def brut(mb, v, f, mat, lod_max=2):
    """Géométrie libre, faces réorientées vers l'extérieur par le volume signé."""
    vol = 0.0
    for q in f:
        a = Vector(v[q[0]])
        for i in range(1, len(q) - 1):
            vol += a.dot(Vector(v[q[i]]).cross(Vector(v[q[i + 1]])))
    if vol < 0:
        f = [tuple(reversed(q)) for q in f]
    mb.raw(v, f, [mat] * len(f), lod_max=lod_max)


def cercle(cx, cz, r, n=12, a0=0, a1=360):
    return arc_points(cx, cz, r, a0, a1, n)


def volute(cx, cz, r, sens=1, tours=1.25, a0=0, n=12, r1=0.25):
    """Spirale (fer forgé) : du rayon r vers r * r1."""
    n = max(n, math.ceil(26 * abs(tours)))                               # de quoi faire une vraie courbe : ruban() enlève ensuite les points inutiles
    out = []
    for i in range(n + 1):
        t = i / n
        a = math.radians(a0) + sens * 2 * PI * tours * t
        rr = r * (1 - (1 - r1) * t)
        out.append((cx + rr * math.cos(a), cz + rr * math.sin(a)))
    return out


def esse(x0, z0, x1, z1, r, n=7):
    """Volute en S entre deux points d'une verticale."""
    a = volute(x0 + r, z0, r, -1, 0.75, 180, n)
    b = volute(x1 - r, z1, r, -1, 0.75, 0, n)
    return list(reversed(a)) + b


def toile(mb, x0, x1, prof, mat, creux=0.0, lambrequin=0.0, feston=0, part=1.0, tenue=False, appuis=(), **_):
    """Toile tendue, simulée puis figée : profil (y, z) du mur vers l'avant. creux : ventre voulu au milieu (m) ; lambrequin : bande pendue au bord avant, festonnée au besoin.
    tenue : chaque point du profil est une barre ; appuis : positions u des chevrons qui portent la toile. x0 > x1 : pan arrière."""
    P = list(prof)
    t = [sum(math.dist(P[k], P[k + 1]) for k in range(i)) for i in range(len(P))]
    L, W = t[-1], abs(x1 - x0)
    fin = 0.034 if max(W, L) < 2.5 else 0.066
    r = rnd_de("toile%.2f%.2f" % (W, L))
    ph = [r.uniform(0, 6.28) for _ in range(3)]
    mou = (8 / 3) * (1.5 * max(creux, 0.02) / L) ** 2                    # ce qu'il faut de toile en trop pour ce ventre
    if tenue:
        def profil(v):                                                   # lignes droites d'une barre à l'autre
            k = max(0, min(len(t) - 2, next((i for i in range(len(t) - 1) if v * L <= t[i + 1] + 1e-9), len(t) - 2)))
            f = (v * L - t[k]) / (t[k + 1] - t[k])
            return tuple(P[k][c] * (1 - f) + P[k + 1][c] * f for c in (0, 1))
        rangs = [q / L for q in t]
    else:
        def profil(v):
            return tuple(_lisse(t, [q[c] for q in P], L * v) for c in (0, 1))
        rangs = [0.0, 1.0]
    a = ts.nappe("toile", lambda u, v: (x0 + (x1 - x0) * u, *profil(v)),
                 lambda u, v: any(abs(v - q) < 0.51 * fin / L for q in rangs) or any(abs(u - q) < 0.51 * fin / W for q in appuis),
                 ampleur=(1.010 if W > 1 else 1.004, lambda u: 1.001 + mou * (0.75 + 0.35 * math.sin(7 * u + ph[0]) + 0.30 * math.sin(17 * u + ph[1]) + 0.2 * math.sin(31 * u + ph[2]))),
                 coutures=[q / max(2, round(W / 0.8)) for q in range(1, max(2, round(W / 0.8)))] if W > 1.0 else (), ourlets="gd", souple=0.35)
    if not lambrequin:
        mb.tissu(a, mat, part=part)
        return
    yb, zb = P[-1]
    d = lambda u: lambrequin * (1.0 if not feston else 0.72 + 0.28 * abs(math.sin(PI * u * feston)) ** 0.62)
    s = 1 if P[0][0] >= yb else -1                                       # le bord avant regarde du côté de la rue
    b = ts.nappe("lambrequin", lambda u, v: (x0 + (x1 - x0) * u, yb - s * (0.012 * v + 0.012 * v * math.sin(2 * PI * u * W / 0.42 + ph[0] + 0.8 * math.sin(5 * u))), zb - d(u) * v),
                 lambda u, v: v == 0.0, ampleur=(1.025, 1.0), ourlets="hbgd", borne=lambda x: np.stack([x[:, 0], np.clip(x[:, 1], yb - 0.034, yb + 0.034), x[:, 2]], 1), raideur=1.6, pas=0.10, fin=0.006 if feston else None)
    if mb.lod == 0:
        nc = feston * 10 if feston else max(6, round(W / 0.1))
        while nc * 4 + (nc * 2 if feston else 0) > (0.75 if feston else 0.42) * 600 * part and nc > feston * 2:
            nc -= feston or 1
        pris = nc * 4 + (nc * 2 if feston else 0)
        mb.tissu(b, mat, part=0.2 * part, colonnes=nc, rangs=2, vent="lambrequin")
        if feston:                                                        # galon cousu qui suit chaque feston, d'une autre toile
            mb.tissu(ts.bande(b, lambda u: 1 - 0.018 / d(u), 0.0055), "TN_Fabric_White" if mat != "TN_Fabric_White" else "TN_Fabric_Beige", part=0.05, colonnes=nc, rangs=1, vent="lambrequin", lod_max=0)
        pa = 0.8 * part if feston else min(0.8 * part, part - pris / 600)
        mb.tissu(a, mat, part=pa, vent="toile")
        if W > 1.0 and lambrequin:                                        # ourlets des côtés et recouvrement des lés : ce qui dit que la toile est cousue
            nl = max(2, round(W / 0.8))
            for u0, u1 in [(0.0, 0.038 / W), (1 - 0.038 / W, 1.0)] + [(k / nl - 0.011 / W, k / nl + 0.011 / W) for k in range(1, nl)]:
                mb.tissu(ts.couture(a, u0, u1), mat, part=0.05, colonnes=2, rangs=ts.decoupe(a, 0, pa)[1], vent="toile", lod_max=0)
    else:
        mb.tissu(b, mat, part=0.2 * part, vent="lambrequin")
        mb.tissu(a, mat, part=0.8 * part)
    return a


def _pente(P):
    (a, b), (c, d) = P[-2], P[-1]
    return (b - d) / max(1e-6, abs(c - a))


def _lisse(T, V, t):
    """Courbe douce qui passe par les points (T, V)."""
    k = max(0, min(len(T) - 2, next((i for i in range(len(T) - 1) if t <= T[i + 1] + 1e-9), len(T) - 2)))
    d = lambda i: (V[min(i + 1, len(V) - 1)] - V[max(i - 1, 0)]) / (T[min(i + 1, len(T) - 1)] - T[max(i - 1, 0)])
    h = T[k + 1] - T[k]
    s = (t - T[k]) / h
    return V[k] * (1 + 2 * s) * (1 - s) ** 2 + d(k) * h * s * (1 - s) ** 2 + V[k + 1] * s * s * (3 - 2 * s) + d(k + 1) * h * s * s * (s - 1)


def _interp(row, u):
    """Hauteur du rang à la fraction u de sa largeur (points à pas quelconque)."""
    x = row[0][0] + (row[-1][0] - row[0][0]) * u
    k = max([i for i in range(len(row) - 1) if (x - row[i][0]) * (1 if row[-1][0] > row[0][0] else -1) >= -1e-9] or [0])
    f = (x - row[k][0]) / (row[k + 1][0] - row[k][0])
    return row[k][2] * (1 - f) + row[k + 1][2] * f


def pli(mb, x0, x1, z0, z1, y, mat, n=8, amp=0.03, lignes=4, bas=None, thick=0.0, part=1.0, pinces=None, jeu=None, vent=None):
    """Tissu pendu, simulé puis figé. Rideau : froncé sur toute sa tringle. pinces : positions u des pinces ou des attaches, le reste du bord du haut pend. jeu : écart permis en profondeur."""
    W, H = x1 - x0, z1 - z0
    r = rnd_de("pli%.2f%.2f%.2f" % (x0, W, H))
    ph = r.uniform(0, 6.28)
    jeu = jeu or amp * 1.7
    tol = 0.51 * (0.034 if max(W, H) < 2.4 else 0.066) / W
    fronce = pinces is None
    ondes = max(1.0, W / (0.24 if fronce else 0.36))
    trop = 1.0 if fronce else 1.0 + min(0.10, 2.4 * (0.8 * jeu * PI * ondes / W) ** 2)      # tissu en trop entre les pinces : c'est lui qui fait les plis, dans la profondeur permise
    if not fronce:
        amp = max(amp, 0.75 * jeu)
    a = ts.nappe("rideau" if fronce else "linge",
                 lambda u, v: (x0 + W * u, y + amp * (0.8 + 0.2 * v if fronce else min(1.0, 2.5 * v)) * math.sin(2 * PI * ondes * (u + 0.05 * math.sin(6 * u + ph)) + ph + (0.0 if fronce else 0.5 * v)), z1 - H * v),
                 lambda u, v: v == 0.0 and (fronce or any(abs(u - q) <= tol for q in pinces)),
                 ampleur=(trop, 1.0), borne=lambda x: np.stack([np.clip(x[:, 0], x0, x1), np.clip(x[:, 1], y - jeu, y + jeu), x[:, 2]], 1), bas=z0)
    mb.tissu(a, mat, part=part, vent=vent)


def carte(c, droite, haut, w, h):
    """4 points d'une carte centrée en bas sur c."""
    c, d, u = Vector(c), Vector(droite).normalized(), Vector(haut).normalized()
    return [tuple(c - d * w / 2), tuple(c + d * w / 2), tuple(c + d * w / 2 + u * h), tuple(c - d * w / 2 + u * h)]


def _base(rnd, d):
    """Repère (droite) perpendiculaire à d, tourné au hasard."""
    d = Vector(d).normalized()
    r = d.cross(Vector((0, 0, 1)))
    if r.length < 0.1:
        r = Vector((1, 0, 0))
    r.normalize()
    return (Matrix.Rotation(rnd.uniform(0, 2 * PI), 3, d) @ r).normalized()


# rectangles de chaque feuille dans les planches (mesurés par feuilles.py) : (u0, v0, u1, v1), v = 0 en bas
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "feuilles.json"), encoding="utf-8") as _f:
    FEUILLES = {k: [tuple(r) for r in v] for k, v in json.load(_f).items()}


def feuillage(mb, mat, points, taille, rnd, uvs, dirs=None, pend=0.0):
    """Nuage de cartes : une carte par point ; dirs : direction de pousse (défaut : hasard vers le haut)."""
    items = []
    for i, p in enumerate(points):
        d = Vector(dirs[i]) if dirs else Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.3, 1)))
        d = d.normalized() - Vector((0, 0, pend))
        if d.length < 1e-3:
            d = Vector((0, 0, 1))
        s = taille * rnd.uniform(0.75, 1.25)
        uv = rnd.choice(uvs)
        asp = (uv[2] - uv[0]) / max(1e-4, uv[3] - uv[1])
        items.append((carte(p, _base(rnd, d), d, s * asp, s), uv))
    mb.cards(items, mat)


def boule(rnd, c, rx, ry, rz, n, creux=0.55):
    """n points dans la coque d'un ellipsoïde + directions vers l'extérieur."""
    pts, dirs = [], []
    for _ in range(n):
        z = rnd.uniform(-1, 1)
        a = rnd.uniform(0, 2 * PI)
        s = math.sqrt(max(0.0, 1 - z * z))
        d = Vector((s * math.cos(a), s * math.sin(a), z))
        k = rnd.uniform(creux, 1.0)
        pts.append((c[0] + d.x * rx * k, c[1] + d.y * ry * k, c[2] + d.z * rz * k))
        dirs.append((d.x, d.y, d.z + 0.35))
    return pts, dirs


def tronc(mb, pts, r0, r1, mat, seg=8, cap=True):
    """Tronc ou branche conique qui suit des points."""
    mb.sweep(pts, r0, mat, seg=seg, r_end=r1)


def pot(mb, r=0.18, h=0.3, mat="TN_Terracotta", x=0.0, y=0.0, z=0.0, terre=True, seg=14):
    with mb.at(x, y, z):
        mb.lathe([(r * 0.72, 0.0), (r * 0.95, h * 0.82), (r * 1.06, h * 0.82), (r * 1.06, h), (r * 0.92, h), (r * 0.9, h * 0.88)], mat, seg=seg, cap1=False)
        if terre:
            mb.lathe([(r * 0.9, h * 0.88), (0.0, h * 0.9)], "TN_Soil", seg=seg, cap0=False, cap1=False)


def rnd_de(nom):
    return random.Random("goulette-" + nom)


CASES = [(0.0, 0.0), (0.5, 0.0), (0.0, 0.5), (0.5, 0.5)]


def rameaux(mb, mat, points, normales, taille, rnd, rep=1.0, desordre=0.5, centre=None, pend=0.0, cases=CASES, plie=0.22, rangs=3, dresse=0.3, vers=None):
    """Feuillage : chaque carte porte un vrai rameau (une des 4 cases de la planche), qui pousse vers l'extérieur et vers le haut, un peu courbé.

    La lumière voit la houppe comme un volume (normales vers l'extérieur) ; les rameaux du fond sont plus sombres."""
    items = []
    lon = [Vector(q).length for q in points] if centre is None else [(Vector(q) - Vector(centre)).length for q in points]
    lm = max(lon) if lon else 1.0
    for no, (p, n, l) in enumerate(zip(points, normales, lon)):
        n = Vector(n)
        n = n.normalized() if n.length > 1e-6 else Vector((0, 0, 1))
        al = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1)))
        cote = Vector((n.x, n.y, n.z * dresse))                          # dresse < 1 : même au sommet, les rameaux restent debout
        cote = cote.normalized() if cote.length > 0.35 else Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0.15)).normalized()
        face = (cote + al * desordre).normalized()                       # la carte regarde dehors
        h = Vector(vers[no]) * 1.6 if vers else Vector((0, 0, 1.0 - pend)) + n * 0.45 + Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-0.6, 0.6))) * 0.75
        h = h - face * h.dot(face)
        h = h.normalized() if h.length > 0.05 else face.orthogonal().normalized()
        d = h.cross(face).normalized()
        if d.cross(h).dot(n) < 0:
            d = -d
        s = taille * rnd.uniform(0.8, 1.2)
        c = Vector(p) - h * s * 0.45
        R = []
        for i in range(rangs):
            t = i / (rangs - 1)
            q = c + h * s * t - face * (plie * s * (t - 0.4) ** 2 * 2.0)
            R.append([tuple(q - d * s / 2), tuple(q + d * s / 2)])
        nn = (n * 0.60 + face * 0.30 + Vector((0, 0, 0.35))).normalized()
        N = [[tuple((nn - d * 0.35).normalized()), tuple((nn + d * 0.35).normalized())]] * rangs
        u, v = rnd.choice(cases)
        uv = (u, v, u + 0.5, v + 0.5) if rnd.random() < 0.5 else (u + 0.5, v, u, v + 0.5)
        items.append((R, uv, N, min(1.0, max(0.0, 0.10 + 0.75 * (l / lm) ** 1.5 + rnd.uniform(-0.18, 0.18)))))
    mb.nappes(items, mat)


def courbe(P, n=4):
    """Tuyau, corde, tube cintré : une courbe douce qui passe par tous les points (n pas entre deux points)."""
    P = [tuple(p) for p in P]
    Q = [P[0]] + P + [P[-1]]
    out = []
    for a, b, c, d in zip(Q, Q[1:], Q[2:], Q[3:]):
        for k in range(n):
            t = k / n
            out.append(tuple(0.5 * (2 * y + (z - x) * t + (2 * x - 5 * y + 4 * z - w) * t * t + (3 * y - x - 3 * z + w) * t ** 3) for x, y, z, w in zip(a, b, c, d)))
    return out + [P[-1]]


def coussin(mb, w, h, e, mat, k=2.6, n=8, rentre=0.05):
    """Coussin rembourré, debout dans le plan XZ, posé sur z = 0 : bombé au milieu, couture au bord, coins qui pointent."""
    def f(s):
        L = []
        for j in range(n + 1):
            v = -math.cos(math.pi * j / n)
            R = []
            for i in range(n + 1):
                u = -math.cos(math.pi * i / n)
                q = max(0.0, 1 - abs(u) ** k) ** 0.5 * max(0.0, 1 - abs(v) ** k) ** 0.5
                R.append((w / 2 * u * (1 - rentre * (1 - v * v)), s * e / 2 * q, h / 2 + h / 2 * v * (1 - rentre * (1 - u * u))))
            L.append(R if s < 0 else R[::-1])
        return L
    mb.grid(f(-1), mat)
    mb.grid(f(1), mat)


def feuille(mb, w, h, avance, mat, thick=0.008):
    """Feuille d'acanthe debout devant y = 0, pied en z = 0 : nervure, bords ondulés, pointe qui s'enroule vers l'avant."""
    R = [(0.0, 0.80, 0.0), (0.22, 1.0, 0.12), (0.45, 0.88, 0.20), (0.66, 0.96, 0.38), (0.84, 0.66, 0.66), (0.96, 0.36, 0.92), (0.93, 0.12, 1.0)]
    mb.grid([[(w / 2 * b * e, -avance * c - 0.12 * w * (1 - abs(e)), h * t) for e in (-1, -0.5, 0, 0.5, 1)] for t, b, c in R], mat, thick=thick)


def tuiles_canal(mb, W, bas, haut, mat, pas=0.19, rangs=2, R=0.066, graine="tuiles", arc=5):
    """Vraies tuiles creuses en rangs qui se recouvrent, de bas = (y, z) à haut = (y, z), sur la largeur W."""
    r = rnd_de(f"{graine}{W}")
    n = max(3, round(W / pas))
    dy, dz = haut[0] - bas[0], haut[1] - bas[1]
    L = math.hypot(dy, dz)
    ny, nz = -dz / L, dy / L                                              # perpendiculaire au pan, vers le haut
    if nz < 0:
        ny, nz = -ny, -nz
    for k in range(rangs):
        a, b = max(0.0, k / rangs - (0.05 / L if k else 0)), (k + 1) / rangs
        for i in range(n):
            x, d, s = (i + 0.5) * W / n, r.uniform(-0.012, 0.012) * (k > 0), r.uniform(-0.005, 0.005) * (0 < i < n - 1)
            q = min(R, W / n * 0.42)
            rows = []
            for t, q_, e in ((a + d / L, q, 0.014), (b, q * 0.82, 0.002)):
                rows.append([(x + s * (t - a) + q_ * math.cos(math.pi * j / arc), bas[0] + dy * t + ny * (e + q_ * 0.85 * math.sin(math.pi * j / arc)), bas[1] + dz * t + nz * (e + q_ * 0.85 * math.sin(math.pi * j / arc))) for j in range(arc + 1)])
            mb.grid(rows, mat, thick=0.010 if k == 0 else 0.0)


def souple(pts, n=6):
    """Courbe sans coude qui passe par tous les points (tuyau, câble, profil)."""
    P = [tuple(2 * a - b for a, b in zip(pts[0], pts[1]))] + [tuple(p) for p in pts] + [tuple(2 * a - b for a, b in zip(pts[-1], pts[-2]))]
    out = []
    for a, b, c, d in zip(P, P[1:], P[2:], P[3:]):
        for i in range(n):
            t = i / n
            out.append(tuple(0.5 * (2 * q + (r - p) * t + (2 * p - 5 * q + 4 * r - s) * t * t + (3 * q - p - 3 * r + s) * t ** 3) for p, q, r, s in zip(a, b, c, d)))
    return out + [tuple(pts[-1])]


def echarpe(mb, bas, haut, l, y0, y1, mat):
    """Écharpe de porte ou de portail : planche diagonale coupée à plat contre les traverses. bas, haut : coins (x, z) ; l : largeur vue."""
    (xa, za), (xb, zb) = bas, haut
    k = l * math.hypot(xb - xa, zb - za) / abs(zb - za) * (1 if xb > xa else -1)
    P = [(xa, za), (xa + k, za), (xb, zb), (xb - k, zb)]
    mb.slab(P if k > 0 else P[::-1], y0, y1, mat)


def c_forge(mb, cx, zb, zt, r, s, w, mat, y=0.0, tours=1.1):
    """Fer en C : dos droit contre cx, une volute en haut et une en bas, posées sur les lisses zb et zt."""
    x = cx + s * (r + w / 2)
    d = 180 if s > 0 else 0
    H = volute(x, zt - r - w / 2, r, -s, tours, d, 24)[::2]
    B = volute(x, zb + r + w / 2, r, s, tours, d, 24)[::2]
    fer(mb, H[::-1] + B, w, mat, y=y, d=w)
