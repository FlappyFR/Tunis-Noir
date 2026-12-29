"""Petites aides communes aux nouveaux modules : tubes, cadres, volutes, toiles, feuillages."""
import json
import math
import os
import random

from mathutils import Matrix, Vector

from .core import _droits, MB, arc_points, d_handle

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


def toile(mb, x0, x1, prof, mat, creux=0.0, vagues=0, n=8, thick=0.004, lambrequin=0.0, feston=0, decal=None, coutures=True):
    """Toile tendue : profil (y, z) du mur vers l'avant. creux : affaissement au milieu (m) ;
    vagues : plis en largeur ; lambrequin : bande verticale au bord avant, festonnée au besoin."""
    P = list(prof)
    if len(P) < 9:                                                        # profil repris en courbe : au moins neuf rangs, la toile tombe sans cassure
        t = [sum(math.dist(P[k], P[k + 1]) for k in range(i)) for i in range(len(P))]
        P = [tuple(_lisse(t, [q[c] for q in prof], t[-1] * i / 8) for c in (0, 1)) for i in range(9)]
    rows = []
    m = len(P)
    for i, (y, z) in enumerate(P):
        t = i / (m - 1)
        r = []
        for j in range(n + 1):
            u = j / n
            s = creux * (1 + 0.30 * math.sin(5 * PI * u + 0.8) + 0.18 * math.sin(11 * PI * u)) * math.sin(PI * u) * math.sin(PI * min(1.0, t * 1.0)) if creux else 0.0
            w = 0.012 * vagues * math.sin(2 * PI * u * max(1, vagues)) * t if vagues else 0.0
            dz = decal(u, t) if decal else 0.0
            r.append((x0 + (x1 - x0) * u, y, z - s + w + dz))
        rows.append(r)
    if lambrequin:
        yb = P[-1][0]
        gros = 2 * feston if feston else n                                # rangs du haut : deux points par feston suffisent, seul le bord du bas est découpé fin
        nn = gros * (5 if feston and mb.lod == 0 else 1) if feston else n
        haut = [(x0 + (x1 - x0) * j / nn, yb, _interp(rows[-1], j / nn)) for j in range(nn + 1)]
        bas = []
        for j in range(nn + 1):
            u = j / nn
            d = lambrequin * (1.0 if not feston else 0.72 + 0.28 * abs(math.sin(PI * u * feston)))
            bas.append((haut[j][0], yb - 0.012 + 0.016 * math.sin(2 * PI * u * max(3, feston) * 0.62 + 1.1) + 0.007 * math.sin(2 * PI * u * max(3, feston) * 1.9), haut[j][2] - d))      # le bas flotte un peu
        s_ = nn // gros
        zm = lambda j: haut[j][2] - 0.5 * lambrequin
        cle = {j: (haut[j][0], yb - 0.006 + 0.010 * math.sin(2 * PI * 1.7 * j / nn + 0.6) + 0.5 * (bas[j][1] - yb + 0.012), zm(j)) for j in range(0, nn + 1, s_)}
        mil = [tuple(cle[j - j % s_][c] + (cle[min(nn, j - j % s_ + s_)][c] - cle[j - j % s_][c]) * (j % s_) / s_ for c in range(3)) for j in range(nn + 1)]
        mb.grid([bas, mil], mat, thick=thick, entier=True)
        mb.grid([mil[::s_], haut[::s_]], mat, thick=thick, entier=True)
        if feston:                                                        # galon cousu qui suit chaque feston, d'une autre toile
            g = "TN_Fabric_White" if mat != "TN_Fabric_White" else "TN_Fabric_Beige"
            mb.grid([[(x, y - 0.0012, z - 0.0015) for x, y, z in bas], [(x, y - 0.0040, z + 0.002) for x, y, z in bas], [(x, y - 0.0040, z + 0.018) for x, y, z in bas], [(x, y - 0.0008, z + 0.020) for x, y, z in bas]], g, lod_max=0, entier=True)
        else:
            mb.grid([[(x, y - 0.0035, z + d) for x, y, z in bas] for d in (0.002, 0.026)], mat, lod_max=0)
        hg = haut[::s_]
        mb.grid([[(x, y - 0.005, z - 0.030) for x, y, z in hg], [(x, y - 0.010, z - 0.006) for x, y, z in hg], [(x, y + 0.004, z + 0.008) for x, y, z in hg], [(x, y + 0.040, z + 0.004 + 0.04 * _pente(P)) for x, y, z in hg]], mat, lod_max=1)      # fourreau de la barre : il passe par-dessus le bord
    rows = _droits(rows)                                                  # même découpe pour la toile et ses coutures : elles restent posées dessus
    rows = [list(c) for c in zip(*_droits([list(c) for c in zip(*rows)]))]
    mb.grid(list(reversed(rows)), mat, thick=thick, entier=True)
    if coutures and x1 - x0 > 1.0:                                        # lés cousus l'un sur l'autre tous les 80 cm environ, bords ourlés
        k = max(2, round((x1 - x0) / 0.8))
        for u in [0.5 * 0.022 / (x1 - x0)] + [round(q / k * n) / n for q in range(1, k)] + [1 - 0.5 * 0.022 / (x1 - x0)]:
            l = 0.011 / (x1 - x0)
            u = min([(q[0] - x0) / (x1 - x0) for q in rows[0]], key=lambda q: abs(q - u)) if 0.02 < u < 0.98 else u      # sur une colonne de la toile
            mb.grid([[(x0 + (x1 - x0) * v, r[0][1], _interp(r, v) + 0.0030) for v in (u - l, u, u + l)] for r in reversed(rows)], mat, lod_max=0, entier=True)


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


def pli(mb, x0, x1, z0, z1, y, mat, n=8, amp=0.03, lignes=4, bas=None, thick=0.0):
    """Rideau de tissu pendu : plis verticaux qui s'ouvrent vers le bas."""
    rows = []
    for i in range(lignes + 1):
        t = i / lignes
        z = z0 + (z1 - z0) * t
        r = []
        for j in range(n * 2 + 1):
            u = j / (n * 2)
            a = amp * (0.55 + 0.45 * (1 - t))
            r.append((x0 + (x1 - x0) * u, y + (a if j % 2 else -a), z + (bas(u) * (1 - t) if bas else 0.0)))
        rows.append(r)
    mb.grid(rows, mat, thick=thick)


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
