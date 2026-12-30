"""Objets remodelés d'après des photos : bétonnière, tas, gravats, dalle effondrée, ancre, grue de quai, caisson lumineux.

Même nom, mêmes dimensions que l'ancienne pièce (cale) ; les pièces cassées ont de vraies cassures, jamais de boîtes.
"""
import math

from mathutils import Matrix, Vector

from .aides import brut, cercle, fer, rnd_de
from . import tissu as ts
from .core import MB

PI = math.pi
D, G = "TN_Metal_Dark", "TN_Metal_Galva"


def cale(mb, dims, fn, bas=(None, None, 0.0), libre=()):
    """Dessine fn(mb), puis l'étire légèrement pour retomber sur les dimensions demandées. bas : minimum voulu par axe (None = centré). libre : axes laissés tels quels."""
    m = MB()
    fn(m)
    lo, hi = m.bounds()
    e, t = [], []
    for k in range(3):
        s = 1.0 if k in libre or dims[k] is None else dims[k] / max(1e-6, hi[k] - lo[k])
        e.append(s)
        t.append(-s * (lo[k] + hi[k]) / 2 if bas[k] is None else bas[k] - s * lo[k])
    mb.stack.append(mb.stack[-1] @ Matrix.Translation(t) @ Matrix.Diagonal((*e, 1.0)))
    fn(mb)
    mb.stack.pop()


def loft(mb, secs, mat, pans=8, ferme=(True, True), lisse=True):
    """Corps de section arrondie qui change le long d'un chemin. secs = [(centre, axe u, axe v, demi-largeur, demi-épaisseur)]."""
    rows = []
    for c, u, v, a, b in secs:
        c, u, v = Vector(c), Vector(u).normalized(), Vector(v).normalized()
        r = []
        for k in range(pans):
            t = 2 * PI * (k + 0.5) / pans
            x, y = math.cos(t), math.sin(t)
            q = max(abs(x), abs(y)) if pans == 8 else 1.0                          # huit pans : un carré aux angles abattus
            r.append(tuple(c + u * a * x / q * (1.0 if pans == 8 else 1) + v * b * y / q))
        if pans == 8:                                                              # angles abattus de 30 %
            r = []
            for sx, sy, w in ((1, 1, 0), (1, 1, 1), (-1, 1, 1), (-1, 1, 0), (-1, -1, 0), (-1, -1, 1), (1, -1, 1), (1, -1, 0)):
                f = 0.68
                r.append(tuple(c + u * a * sx * (1 if not w else f) + v * b * sy * (f if not w else 1)))
        rows.append(r + [r[0]])
    mb.grid(rows, mat, smooth=lisse, axe=True)
    for q, i, s in ((ferme[0], 0, -1), (ferme[1], -1, 1)):
        if q:
            p = rows[i][:-1]
            mb.raw(p, [tuple(range(len(p))) if s > 0 else tuple(reversed(range(len(p))))], [mat])


def _n2(r):
    """Petit bruit doux 2D, tiré une fois : somme de sinus."""
    L = [(r.uniform(-1, 1) * f, r.uniform(-1, 1) * f, r.uniform(0, 6.3), a) for f, a in ((3, 1.0), (5, 0.8), (9, 0.5), (15, 0.35), (24, 0.22)) for _ in range(3)]
    s = sum(a for *_, a in L) * 0.42
    return lambda x, y: sum(a * math.sin(x * p + y * q + d) for p, q, d, a in L) / s


def monticule(mb, nom, RX, RY, h, mat, n=26, m=8, rude=0.06, pointe=1.0, z0=0.0, crete=0.0, dechire=0.0):
    """Tas de matière : pente régulière, sommet arrondi, pied qui s'étale, bords et surface irréguliers. Image posée vue de dessus, en mètres."""
    r = rnd_de("mont" + nom)
    b, c = _n2(r), _n2(r)
    pied = [1 + 0.09 * b(math.cos(a), math.sin(a)) for a in [2 * PI * j / n for j in range(n)]]
    niveaux = []
    for nn, mm in ((n, m), (max(10, n // 2), max(4, m // 2)), (8, 3)):
        P, F, U = [], [], []
        def pt(i, j):
            t = i / mm
            a = 2 * PI * j / nn
            q = t ** 0.92 * (1 + (pied[(j * (n // nn)) % n] - 1) * t)
            q *= 1 + dechire * max(0.0, t - 0.45) / 0.55 * c(5.1 * math.cos(a) + 2.0 * t, 5.1 * math.sin(a))      # pied qui s'éparpille : jamais un disque
            x, y = RX * q * math.cos(a), RY * q * math.sin(a)
            dx = crete * RX * (1 - t)
            z = h * (1 - math.sqrt(t * t + 0.018) / math.sqrt(1.018)) ** (1.18 * pointe) * (1 + 0.10 * c(x * 0.9, y * 0.9) * (1 - t))
            z += rude * h * b(x * 2.1 / max(RX, 0.4), y * 2.1 / max(RX, 0.4)) * min(1.0, 2.2 * (1 - t)) if i < mm else 0.0
            return (x + dx, y, z0 + (max(0.004, z) if i < mm else -0.004))
        P.append(pt(0, 0))
        for i in range(1, mm + 1):
            P += [pt(i, j) for j in range(nn)]
        for j in range(nn):
            F.append((0, 1 + j, 1 + (j + 1) % nn))
        for i in range(mm - 1):
            for j in range(nn):
                a, b_ = 1 + i * nn + j, 1 + i * nn + (j + 1) % nn
                F.append((a, a + nn, b_ + nn, b_))
        E = [1.0] * len(P)                                                    # image déroulée le long de la pente : les cailloux ne s'étirent plus dans le raide
        for j in range(nn):
            lg, av = 0.0, P[0]
            for i in range(1, mm + 1):
                p = P[1 + (i - 1) * nn + j]
                lg += math.dist(p, av)
                av = p
                E[1 + (i - 1) * nn + j] = lg / max(1e-6, math.hypot(p[0] - P[0][0], p[1] - P[0][1]))
        U = [[((P[k][0] - P[0][0]) * E[k], (P[k][1] - P[0][1]) * E[k]) for k in f] for f in F]
        niveaux.append((P, F, U))
    mb.image(niveaux, mat)


def tesson(mb, r, L, l, e, mat, pans=6, pente=0.75, sol=True, brique=False):
    """Morceau cassé : contour à cinq ou six pans, dessus plus petit et penché. Posé à plat, centré. brique : trois côtés d'usine bien droits, un bout cassé en dents."""
    A = sorted(r.uniform(0, 2 * PI / pans * 0.7) + 2 * PI * k / pans for k in range(pans))
    bas = [(L / 2 * math.cos(a) * r.uniform(0.8, 1.05), l / 2 * math.sin(a) * r.uniform(0.8, 1.05)) for a in A]
    if brique:                                                                # bout cassé en dents courtes, jamais en pointe
        t = r.uniform(-0.10, 0.10)
        bas = [(-L / 2, -l / 2)] + [(L * (0.40 + t * q + r.uniform(-0.07, 0.05)), l * q / 2) for q in (-1, -0.45, 0.05, 0.55, 1)] + [(-L / 2, l / 2)]
        pans, pente = 7, 0.965
    c = mb.stack[-1]                                                               # un morceau penché ne passe pas sous le sol
    zb = min((c @ Vector((x, y, 0))).z for x, y in bas)
    if zb < -0.012 and sol:
        mb.stack.append(Matrix.Translation((0, 0, -zb - 0.008)) @ c)
        try:
            return _tesson(mb, r, bas, L, l, e, mat, pans, pente)
        finally:
            mb.stack.pop()
    return _tesson(mb, r, bas, L, l, e, mat, pans, pente)


def _tesson(mb, r, bas, L, l, e, mat, pans, pente):
    k, dx, dy, px, py = r.uniform(pente, 0.97), r.uniform(-0.1, 0.1) * L, r.uniform(-0.1, 0.1) * l, r.uniform(-0.3, 0.3), r.uniform(-0.3, 0.3)
    haut = [(x * k + dx, y * k + dy, e * (1 + px * x / L + py * y / l)) for x, y in bas]
    n = pans
    if mb.lod == 0 and max(L, l) > 0.10 and pans < 7 and mb.mode != "collision":      # gros morceau : une cassure à mi-hauteur, des angles entamés
        B = []
        for i in range(n):                                                    # un point de plus au milieu de chaque côté
            (x0, y0, z0), (x1, y1, z1) = haut[i], haut[(i + 1) % n]
            (u0, v0), (u1, v1) = bas[i], bas[(i + 1) % n]
            q, s = r.uniform(0.3, 0.7), r.uniform(0.93, 1.05)
            B.append(((u0, v0), haut[i], r.uniform(0.94, 1.05)))
            B.append((((u0 + (u1 - u0) * q) * s, (v0 + (v1 - v0) * q) * s), ((x0 + (x1 - x0) * q) * s * 0.985, (y0 + (y1 - y0) * q) * s * 0.985, (z0 + (z1 - z0) * q) * r.uniform(0.90, 1.02)), r.uniform(0.96, 1.07)))
        m = len(B)
        V = [(a[0], a[1], 0) for a, _, _ in B]
        for a, h, s in B:
            f = r.uniform(0.45, 0.72)
            V.append(((a[0] + (h[0] - a[0]) * f) * s, (a[1] + (h[1] - a[1]) * f) * s, h[2] * f))
        V += [h for _, h, _ in B]
        c = [sum(h[k] for _, h, _ in B) / m for k in range(3)]
        V.append((c[0], c[1], c[2] * r.uniform(0.97, 1.06)))
        F = [tuple(reversed(range(m)))] + [(g * m + i, g * m + (i + 1) % m, (g + 1) * m + (i + 1) % m, (g + 1) * m + i) for g in range(2) for i in range(m)] + [(2 * m + i, 2 * m + (i + 1) % m, 3 * m) for i in range(m)]
        mb.raw(V, F, [mat] * len(F))
        return
    mb.raw([(x, y, 0) for x, y in bas] + haut, [tuple(reversed(range(n))), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], [mat] * (n + 2))


def eparpille(mb, nom, RX, RY, h, n, t0, t1, mats, plat=0.45, bord=0.15):
    """Morceaux posés sur un tas (hauteur h au centre) et autour."""
    r = rnd_de("ep" + nom)
    for i in range(n):
        a, q = 2.39996 * i + r.uniform(-0.3, 0.3), math.sqrt((i + 0.6) / n) * (1 + bord)
        s = r.uniform(t0, t1) * r.choice((0.5, 0.7, 1.0, 1.15)) * (1.15 - 0.35 * q)
        z = max(0.0, h * (1 - q) - 0.25 * s) if q < 1 else 0.0
        m = mats[i % len(mats)]
        if m.startswith("TN_Scan_"):                                          # vraie pierre scannée, posée à plat : rien ne descend sous le sol
            with mb.at(RX * q * math.cos(a), RY * q * math.sin(a), z, rz=r.uniform(0, 360)):
                mb.scan(m, (s, s * r.uniform(0.65, 0.95), s * r.uniform(0.45, 0.70)), fin=1 if s > 0.11 else 2)
            continue
        with mb.at(RX * q * math.cos(a), RY * q * math.sin(a), z, rz=r.uniform(0, 360), rx=r.uniform(-24, 24) * (q < 1), ry=r.uniform(-24, 24) * (q < 1)):
            if m in ("TN_Brique_Stries", "TN_Brick_Old") and s > 0.05:    # demi-brique : on reconnaît ses faces d'usine
                k = max(s, 0.09)
                tesson(mb, r, k, min(0.105, k * 0.62), min(0.062, k * 0.42), m, brique=True)
                continue
            tesson(mb, r, s, s * r.uniform(0.55, 0.9), s * r.uniform(0.25, plat), m, pans=r.choice((5, 6)))


# --------------------------------------------------------------------------- #
# Chantier
# --------------------------------------------------------------------------- #
def betonniere(mb):
    J = "TN_Metal_Yellow"
    D = "TN_Metal_Black"                                                       # pièces d'usine : peintes au pistolet, pas battues au marteau

    def rond(P, r=0.075, k=7):
        """Tube passé à la cintreuse : chaque coude devient un arc."""
        out = [Vector(P[0])]
        for a, b, c in zip(P, P[1:], P[2:]):
            a, b, c = Vector(a), Vector(b), Vector(c)
            u, v = (a - b), (c - b)
            d = min(r, u.length * 0.42, v.length * 0.42)
            p, q = b + u.normalized() * d, b + v.normalized() * d
            out += [p * (1 - t) ** 2 + b * 2 * t * (1 - t) + q * t * t for t in [i / k for i in range(k + 1)]]
        return [tuple(p) for p in out + [Vector(P[-1])]]

    def corps(mb):
        for s in (-1, 1):                                                    # deux pieds en A de tube cintré, croisillon
            mb.sweep(rond([(-0.46, s * 0.30, 0.10), (-0.10, s * 0.335, 0.80), (0.10, s * 0.335, 0.80), (0.44, s * 0.30, 0.02)]), 0.021, J, seg=12)
            for x in (-0.055, 0.055):                                        # boulons du palier
                mb.cyl((x, s * 0.352, 0.80), (x, s * 0.368, 0.80), 0.0105, G, seg=6, lod_max=0)
            mb.cyl((0, s * 0.315, 0.80), (0, s * 0.415, 0.80), 0.045, D, seg=36)      # palier
            roue(mb, -0.46, s * 0.355, 0.11, 0.11, 0.045)
        mb.cyl((-0.46, -0.38, 0.11), (-0.46, 0.38, 0.11), 0.014, G, seg=6)
        mb.sweep([(0.44, -0.30, 0.02), (0.45, -0.26, 0.018), (0.45, 0.26, 0.018), (0.44, 0.30, 0.02)], 0.021, J, seg=8)
        mb.cyl((-0.27, -0.32, 0.45), (-0.27, 0.32, 0.45), 0.016, J, seg=7)
        with mb.at(0, 0, 0.80, ry=-34):
            # berceau : fer plat épais qui passe sous la cuve
            q = [(-0.335, 0.0), (-0.335, -0.20), (-0.26, -0.375), (-0.10, -0.445), (0.10, -0.445), (0.26, -0.375), (0.335, -0.20), (0.335, 0.0)]
            with mb.at(0, 0, 0, rz=90):
                mb.ruban(q, 0.022, J, y=0.0, d=0.085)
            mb.cyl((0, 0, -0.47), (0, 0, -0.40), 0.05, D, seg=10)
            with mb.at(0, 0, 0.0):
                mb.lathe([(0.06, -0.415), (0.150, -0.410), (0.186, -0.398), (0.210, -0.376), (0.226, -0.345), (0.284, -0.182), (0.296, -0.138), (0.302, -0.090), (0.302, -0.012), (0.318, -0.012), (0.318, 0.012), (0.300, 0.014), (0.292, 0.10), (0.262, 0.20), (0.196, 0.395), (0.190, 0.435), (0.200, 0.446), (0.200, 0.456), (0.184, 0.456)],
                         J, seg=56, cap1=False)
                for i in range(10):                                           # boulons qui serrent les deux moitiés de la cuve
                    a = 2 * PI * (i + 0.5) / 10
                    mb.cyl((0.311 * math.cos(a), 0.311 * math.sin(a), 0.010), (0.311 * math.cos(a), 0.311 * math.sin(a), 0.021), 0.0085, G, seg=6, lod_max=0)
                mb.lathe([(0.184, 0.456), (0.178, 0.40), (0.248, 0.19), (0.284, 0.02), (0.270, -0.16), (0.195, -0.36), (0.0, -0.385)], "TN_Concrete", seg=20, cap0=False, cap1=False)      # dedans : ciment séché
                for a in (20, 200):                                           # pales
                    with mb.at(0, 0, 0, rz=a):
                        mb.box((0.10, -0.012, -0.30), (0.262, 0.0, 0.10), "TN_Concrete")
                couronne(mb, 0.300, 0.3225, -0.075, -0.030, 76, D)      # elle passe sous le berceau sans le toucher
                coulees(mb, "betonniere", [(0.201, 0.454), (0.191, 0.425), (0.197, 0.392), (0.263, 0.20), (0.293, 0.10)], n=56)
                r = rnd_de("giclures")
                for i in range(26 if mb.lod == 0 else 0):                     # giclures de ciment séchées, plus nombreuses près du col
                    t, a = r.random() ** 1.7, r.uniform(0, 2 * PI)
                    z = 0.36 - 0.42 * t
                    q = 0.196 + (0.395 - z) * 0.338 if z > 0.20 else 0.262 + (0.20 - z) * 0.30 if z > 0.10 else 0.302
                    c, s = math.cos(a), math.sin(a)
                    if abs(z) > 0.03:
                        mb.dome((q * c, q * s, z), r.uniform(0.004, 0.013), "TN_Concrete", normal=(c, s, 0.3 if z > 0.1 else 0), h=r.uniform(0.0015, 0.0035), seg=8)
        # capot du moteur, ses ouïes, le câble
        with mb.at(0.0, 0.46, 0.62):
            mb.rbox((-0.15, -0.055, -0.22), (0.17, 0.10, 0.20), J, r=0.035, seg=2)
            for k in range(5):
                mb.box((-0.10, 0.098, -0.15 + k * 0.035), (0.12, 0.106, -0.133 + k * 0.035), D)
            mb.box((-0.06, 0.10, 0.07), (0.02, 0.122, 0.13), "TN_Plastic_Black")
            mb.sweep([(0.10, 0.06, -0.22), (0.12, 0.06, -0.34), (0.20, 0.04, -0.52), (0.30, -0.02, -0.605), (0.40, -0.10, -0.61)], 0.007, "TN_Rubber", seg=5)
        # volant de basculement
        with mb.at(0, -0.44, 0.80, rx=90):
            mb.sweep([(0.17 * math.cos(2 * PI * i / 60), 0.17 * math.sin(2 * PI * i / 60), 0) for i in range(60)], 0.011, D, seg=10, closed=True)
            mb.lathe([(0.026, -0.016), (0.030, -0.012), (0.030, 0.010), (0.022, 0.018), (0.014, 0.020), (0.0, 0.020)], D, seg=20, cap0=True, cap1=False)      # moyeu
            for a in range(3):
                mb.cyl((0, 0, 0), (0.17 * math.cos(2 * PI * a / 3 + 0.5), 0.17 * math.sin(2 * PI * a / 3 + 0.5), 0), 0.009, D, seg=9)
                for t in (0.034, 0.160):                                      # cordons de soudure au moyeu et à la jante
                    c, s = math.cos(2 * PI * a / 3 + 0.5), math.sin(2 * PI * a / 3 + 0.5)
                    mb.cyl((t * c - 0.003 * c, t * s - 0.003 * s, 0), (t * c + 0.003 * c, t * s + 0.003 * s, 0), 0.0125, D, seg=9, lod_max=0)
    cale(mb, (0.9768, 0.9521, 1.5115), corps)


def roue(mb, x, y, z, r, e, mat="TN_Rubber", jante=G):
    """Petite roue à bandage plein, axe suivant Y."""
    with mb.at(x, y, z, rx=90):
        mb.lathe([(r * 0.52, -e / 2), (r * 0.92, -e / 2), (r, -e * 0.28), (r, e * 0.28), (r * 0.92, e / 2), (r * 0.52, e / 2)], mat, seg=16, cap0=False, cap1=False)
        mb.lathe([(0.0, -e * 0.30), (r * 0.18, -e * 0.30), (r * 0.24, -e * 0.10), (r * 0.52, -e * 0.16), (r * 0.54, -e * 0.5)], jante, seg=14, cap0=False, cap1=False)
        mb.lathe([(r * 0.54, e * 0.5), (r * 0.52, e * 0.16), (r * 0.24, e * 0.10), (r * 0.18, e * 0.30), (0.0, e * 0.30)], jante, seg=14, cap0=False, cap1=False)


def couronne(mb, r0, r1, z0, z1, dents, mat="TN_Metal_Dark"):
    """Couronne dentée de fonte."""

    P, F = [], []
    n = dents * 2
    for z in (z0, z1):
        for i in range(n):
            a = 2 * PI * (i + (0.18 if i % 2 else -0.18)) / n
            r = r1 if (i // 1) % 2 else r0 + 0.008
            P.append((r * math.cos(a), r * math.sin(a), z))
    for i in range(n):
        j = (i + 1) % n
        F.append((i, j, n + j, n + i))
    m = dents
    for z in (z0, z1):
        P += [(r0 * 0.95 * math.cos(2 * PI * k / m), r0 * 0.95 * math.sin(2 * PI * k / m), z) for k in range(m)]
    for k in range(m):
        a, b, c, d = 2 * k, (2 * k + 1), (2 * k + 2) % n, 2 * n + k
        e = 2 * n + (k + 1) % m
        F += [(d, b, a), (d, e, b), (e, c, b)]
        F += [(d + m, n + a, n + b), (d + m, n + b, e + m), (e + m, n + b, n + c)]
    mb.raw(P, F, [mat] * len(F), lod_max=1)


def coulees(mb, nom, prof, n=26, mat="TN_Concrete"):
    """Ciment qui a débordé et séché : une croûte sur le col, qui descend en langues inégales."""
    r = rnd_de("coul" + nom)
    b = _n2(r)
    S = [0.0]
    for (a, z), (c, w) in zip(prof, prof[1:]):
        S.append(S[-1] + math.hypot(c - a, w - z))

    def long(s):
        for i in range(len(prof) - 1):
            if s <= S[i + 1] or i == len(prof) - 2:
                t = min(1.0, (s - S[i]) / (S[i + 1] - S[i]))
                return prof[i][0] + (prof[i + 1][0] - prof[i][0]) * t, prof[i][1] + (prof[i + 1][1] - prof[i][1]) * t
    rows = []
    m = 6 if n > 40 else 4
    for i in range(m + 1):
        row = []
        for j in range(n + 1):
            a = 2 * PI * j / n
            g = b(1.7 * math.cos(a), 1.7 * math.sin(a)) if n <= 40 else 0.55 * b(0.8 * math.cos(a), 0.8 * math.sin(a)) + 0.30 * max(0.0, math.sin(7 * a + 1.3 * math.sin(3 * a))) ** 3      # langues larges et douces
            L = S[-1] * min(1.0, max(0.16, 0.42 + 0.42 * g + 0.25 * math.cos(a - PI)))
            t = 1 - i / m
            q, z = long(L * t)
            e = 0.0065 * (1 - (2 * t - 1) ** 6) + 0.0006 if 0 < i else -0.004
            row.append(((q + e) * math.cos(a), (q + e) * math.sin(a), z))
        rows.append(row)
    mb.grid(rows, mat)





def palette_briques(mb, palette):
    """Briques creuses rangées sur leur palette : trous visibles sur les grands côtés, stries aux bouts, rangs décalés, dernier rang entamé."""
    palette(mb)
    r = rnd_de("briques creuses")
    W, H, P = 0.20, 0.15, 0.30                                                # largeur, hauteur, longueur d'une brique
    for k in range(5):
        for j in range(3 if k < 4 else 2):                                    # rangées en profondeur
            y0 = -0.405 + j * 0.27
            n = 6 if k < 4 else (4 if j == 0 else 2)
            z0 = 0.268 + k * (H + 0.006)
            dx, dy = r.uniform(-0.008, 0.008), r.uniform(-0.009, 0.009)
            x0 = -0.612 + dx
            L = n * (W + 0.003)
            if j == 1 and k < 3:                                              # cœur de la pile : caché
                continue
            V = [(x0, y0 + dy, z0), (x0 + L, y0 + dy, z0), (x0 + L, y0 + 0.264 + dy, z0), (x0, y0 + 0.264 + dy, z0)]
            V += [(a, b, z0 + H) for a, b, _ in V]
            ka, kb = r.randrange(4), r.randrange(4)
            u0, v0 = ka * 0.2, kb * 0.15
            T, S = "TN_Brique_Trous", "TN_Brique_Stries"
            uvT = lambda a, b: [(a, b), (a + n * W, b), (a + n * W, b + H), (a, b + H)]
            FT, UT = [(0, 1, 5, 4)], [uvT(u0, v0)]
            if j == 2 or k == 4:
                FT.append((2, 3, 7, 6))
                UT.append(uvT(u0 + 0.2, v0))
            mb.image([(V, FT, UT)], T, lisse=False)
            FS = [(1, 2, 6, 5), (3, 0, 4, 7)]
            US = [[(0.0, v0), (P, v0), (P, v0 + H), (0.0, v0 + H)]] * 2
            if k >= 3:                                                        # dessus visible
                FS.append((4, 5, 6, 7))
                US.append([(0, 0), (0, L), (P, L), (P, 0)])
            mb.image([(V, FS, US)], S, lisse=False)
    with mb.at(0.35, -0.24, 0.268 + 4 * (H + 0.006), rz=24):                  # brique posée de travers
        V = [(-0.10, -0.15, 0), (0.10, -0.15, 0), (0.10, 0.15, 0), (-0.10, 0.15, 0)]
        V += [(a, b, H) for a, b, _ in V]
        mb.image([(V, [(0, 1, 5, 4), (2, 3, 7, 6)], [[(0.2, 0.15), (0.4, 0.15), (0.4, 0.30), (0.2, 0.30)]] * 2)], "TN_Brique_Trous", lisse=False)
        mb.image([(V, [(1, 2, 6, 5), (3, 0, 4, 7), (4, 5, 6, 7)], [[(0, 0), (0.3, 0), (0.3, H), (0, H)]] * 2 + [[(0, 0), (0, 0.2), (0.3, 0.2), (0.3, 0)]])], "TN_Brique_Stries", lisse=False)


def tas_sable(mb):
    def f(mb):
        monticule(mb, "sable", 1.30, 1.10, 0.74, "TN_Sable_Tas", 30, 9, rude=0.05, crete=0.06)
        with mb.at(0.42, -0.42, 0.18, rx=26, ry=-9, rz=20):                   # pelle plantée
            mb.scan("TN_Scan_pelle", None)
    cale(mb, (2.6692, 2.2069, 1.1893), f)


def tas_gravier(mb):
    def f(mb):
        monticule(mb, "gravier", 1.22, 1.08, 0.75, "TN_Gravel", 30, 8, rude=0.05, crete=-0.05)
        r = rnd_de("graviers")
        for i in range(16):                                                   # cailloux qui ont roulé
            a, q = 2.39996 * i, r.uniform(0.98, 1.10)
            s = r.uniform(0.03, 0.06)
            with mb.at(1.22 * q * math.cos(a), 1.08 * q * math.sin(a), 0, rz=r.uniform(0, 360)):
                tesson(mb, r, s, s * 0.8, s * 0.6, "TN_Gravel", 5, 0.6)
    cale(mb, (2.616, 2.3339, 0.75), f)


# --------------------------------------------------------------------------- #
# Ruines
# --------------------------------------------------------------------------- #
CASSE = ("TN_Concrete", "TN_Brique_Stries", "TN_Rubble", "TN_Concrete", "TN_Brick_Old", "TN_Stone_Cut", "TN_Concrete", "TN_Terracotta")


def gravats(mb, grand):
    R, Q, h, n = (0.66, 0.54, 0.40, 22) if not grand else (1.65, 1.40, 0.82, 44)

    def f(mb):
        monticule(mb, "gravats%d" % grand, R, Q, h, "TN_Rubble", 24 if not grand else 30, 6 if not grand else 8, rude=0.19, dechire=0.16)
        eparpille(mb, "gravats%d" % grand, R, Q, h * 0.92, n, 0.13 if not grand else 0.20, 0.26 if not grand else 0.46, CASSE)
    cale(mb, (3.6067, 3.0509, 0.913) if grand else (1.482, 1.2537, 0.4572), f)


def tranche(mb, contour, e, dessus, coeur, nom, casse, pas=0.16, rude=0.035):
    """Dalle de béton : contour [(x, y)], casse[i] vrai si le côté i est une cassure (bord déchiqueté sur trois rangs de points)."""
    # la tranche est une seule nappe continue, image comprise : plus de panneaux collés
    r = rnd_de("tranche" + nom)
    g, h = _n2(r), _n2(r)
    pas = (0.075, 0.15, 0.30)[mb.lod]
    H = ((1.0, 0.925, 0.80, 0.52, 0.24, 0.0), (1.0, 0.92, 0.45, 0.0), (1.0, 0.0))[mb.lod]      # chape sous les carreaux, puis béton
    S, s = [], 0.0
    N = len(contour)
    nor = []
    for i in range(N):
        a, b = contour[i], contour[(i + 1) % N]
        L = math.hypot(b[0] - a[0], b[1] - a[1])
        nor.append(((b[1] - a[1]) / L, -(b[0] - a[0]) / L, L))
    for i in range(N):
        a, b = contour[i], contour[(i + 1) % N]
        nx, ny, L = nor[i]
        n = max(1, round(L / pas)) if casse[i] else max(1, round(L / (3 * pas)))
        for k in range(n):
            t = k / n
            S.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, nx, ny, s + L * t, 1.0 if casse[i] or (k == 0 and casse[i - 1]) else 0.0))
        s += L
    S.append(S[0][:4] + (s,) + S[0][5:])
    rangs = []
    for q in H:
        l = []
        for x, y, nx, ny, u, c in S:
            w = 0.0 if u >= s else u                                          # la boucle se referme sur elle-même
            z = q * e
            d = 1.5 * g(w * 2.3, 1.7) + 0.8 * h(w * 7.0, z * 9.0) + 0.55 * g(w * 17.0, z * 21.0 + 5.0)      # grandes morsures, creux moyens, grain
            d = (d * rude - (0.030 if q < 0.82 else 0.012 if q < 0.95 else 0.0) * (0.6 + 0.8 * abs(h(w * 3.1, 4.0)))) * c      # le béton a lâché sous la chape
            dz = c * 0.05 * e * h(w * 9.0, q * 3.0) if 0 < q < 1 else c * 0.38 * e * max(0.0, h(w * 4.3, 2.0) + 0.35 * g(w * 13.0, 3.0) - 0.10) if q == 0 else 0.0      # le dessous a sauté par plaques
            l.append((x + nx * d, y + ny * d, z + dz))
        rangs.append(l)
    n = len(S) - 1
    V = [p for l in rangs for p in l]
    for g_ in range(len(H) - 1):
        F = [(g_ * (n + 1) + i + 1, g_ * (n + 1) + i, (g_ + 1) * (n + 1) + i, (g_ + 1) * (n + 1) + i + 1) for i in range(n)]
        U = [[(S[k % (n + 1)][4], V[k][2] * 1.15) for k in f] for f in F]
        for m in sorted({coeur, "TN_Concrete"}):
            Q = [i for i in range(n) if (coeur if S[i][5] and H[g_] < 0.95 else "TN_Concrete") == m]
            if Q:
                pris = sorted({k for i in Q for k in F[i]})
                num = {k: q for q, k in enumerate(pris)}
                niv = ([V[k] for k in pris], [tuple(num[k] for k in F[i]) for i in Q], [U[i] for i in Q])
                mb.image([niv, niv, niv], m)
    P = [p[:2] for p in rangs[0][:-1]]
    mb.raw([(x, y, e) for x, y in P], [tuple(range(n))], [dessus])
    mb.raw(rangs[-1][:-1], [tuple(reversed(range(n)))], ["TN_Concrete"])
    return P


def dalle_tombee(mb):
    """Plancher effondré : un grand pan appuyé sur ses gravats, un morceau brisé devant, fers à béton tordus."""
    def f(mb):
        r = rnd_de("dalle tombée")
        monticule(mb, "dalle", 0.95, 1.0, 0.62, "TN_Rubble", 48, 10, rude=0.30, dechire=0.20)
        D = ("TN_Scan_gravat", "TN_Scan_gravat", "TN_Scan_gravat", "TN_Scan_gravat", "TN_Scan_gravat", "TN_Brick_Old", "TN_Scan_gravat")
        eparpille(mb, "dalle", 1.0, 1.0, 0.45, 26, 0.14, 0.30, D)
        eparpille(mb, "dalle pied", 1.00, 1.04, 0.03, 44, 0.035, 0.10, ("TN_Scan_gravat",) * 7 + ("TN_Brick_Old",), bord=0.26)      # menus débris : le tas ne s'arrête pas net
        for i in range(90 if mb.lod == 0 else 0):                             # miettes au ras du sol, tout autour du pied
            a, q, s = r.uniform(0, 2 * PI), 0.90 + abs(r.gauss(0, 0.17)), r.uniform(0.018, 0.050)
            with mb.at(0.95 * q * math.cos(a), q * math.sin(a), 0.0, rz=r.uniform(0, 360)):
                tesson(mb, r, s, s * r.uniform(0.6, 0.9), s * r.uniform(0.45, 0.8), "TN_Rubble", pans=5)
        with mb.at(-0.75, 0.05, 0.05, ry=-23):                                # grand pan, un bord au sol
            c = [(0.0, -0.95), (2.35, -0.92), (2.62, -0.35), (2.30, 0.20), (2.55, 0.90), (0.9, 1.0), (0.0, 0.92)]
            tranche(mb, c, 0.17, "TN_Tile_Cement", "TN_Rubble", "grande", (True, True, True, True, True, False, False))
            for i in range(8):                                                # fers : droits dans le béton, tordus dehors
                y = -0.78 + i * 0.21
                x = 2.30 + 0.12 * math.sin(i * 1.9)
                a, b = r.uniform(-0.10, 0.10), r.uniform(-0.05, 0.28)
                mb.sweep([(x - 0.10, y, 0.05), (x + 0.16, y + a * 0.2, 0.055), (x + 0.34, y + a * 0.8, 0.02 + b * 0.35), (x + r.uniform(0.44, 0.62), y + a * 2.0, b)], 0.0075, "TN_Rust", seg=5)
        with mb.at(-1.62, -0.10, 0.062, rx=2, ry=3, rz=8):                    # morceau brisé
            c = [(-0.45, -0.62), (0.40, -0.70), (0.52, 0.05), (0.30, 0.66), (-0.38, 0.52), (-0.56, 0.0)]
            tranche(mb, c, 0.17, "TN_Tile_Cement", "TN_Rubble", "petite", (True,) * 6)
            for i in range(3):
                y = -0.35 + i * 0.33
                mb.sweep([(0.35, y, 0.05), (0.62, y + 0.03, 0.07), (0.78, y + 0.10, 0.16 + 0.05 * i)], 0.0075, "TN_Rust", seg=5)
    cale(mb, (3.9481, 2.1, 1.4274), f)


def _poutre(mb, L, a, b, r, mat="TN_Wood_Planks"):
    """Poutre ancienne : un peu courbe, un bout scié, un bout cassé en échardes."""
    f, g = r.uniform(-0.02, 0.02) * L, r.uniform(-0.012, 0.012) * L
    P = []
    n = 4
    for i in range(n + 1):
        t = i / n
        x = -L / 2 + L * t
        y, z = f * math.sin(PI * t), g * math.sin(PI * t)
        k = 1 + r.uniform(-0.05, 0.05)
        P.append([(x + (r.uniform(-0.09, 0.03) if i == n else 0), y + s * a / 2 * k, z + u * b / 2 * k) for s, u in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    V = [p for q in P for p in q]
    F = [(0, 1, 2, 3)] + [(4 * i + k, 4 * i + 4 + k, 4 * i + 4 + (k + 1) % 4, 4 * i + (k + 1) % 4) for i in range(n) for k in range(4)]
    F.append((4 * n + 3, 4 * n + 2, 4 * n + 1, 4 * n))
    from .aides import brut
    brut(mb, V, F, mat)
    for k in range(3):                                                        # échardes : le bois a cassé dans le sens du fil
        y, z, w, h = r.uniform(-0.30, 0.30) * a, (k - 1) * 0.30 * b, a * r.uniform(0.18, 0.30), b * r.uniform(0.10, 0.16)
        q = L / 2 + r.uniform(0.08, 0.20) * min(1.0, a / 0.11)
        x = L / 2 - 0.16
        brut(mb, [(x, y - w, z - h), (x, y + w, z - h), (x, y + w, z + h), (x, y - w, z + h), (q, y - w * 0.35, z - h * 0.3), (q + 0.02, y + w * 0.2, z + h * 0.2)],
             [(0, 3, 2, 1), (0, 1, 5, 4), (3, 4, 5, 2), (0, 4, 3), (1, 2, 5)], mat)


def tuile_canal(mb, r, L=0.36, mat="TN_Roof_Clay"):
    """Tuile canal tombée, parfois cassée."""
    q, n = r.uniform(0.55, 1.0), 5
    rows = [[((R_ := 0.085 - 0.012 * t) * math.cos(PI * j / n), -L / 2 + L * q * t + (r.uniform(-0.03, 0.03) if t and q < 0.95 else 0), R_ * math.sin(PI * j / n)) for j in range(n + 1)] for t in (0.0, 1.0)]
    mb.grid(rows, mat, thick=0.011)


def charpente_tombee(mb):
    def f(mb):
        r = rnd_de("charpente tombée")
        monticule(mb, "charpente", 0.95, 0.80, 0.24, "TN_Rubble", 20, 5, rude=0.16)
        for i, (x, y, z, a, b, L) in enumerate(((0.0, -0.55, 0.13, 4, 2, 2.5), (0.15, 0.35, 0.15, -9, -3, 2.6), (-0.1, 0.05, 0.30, 38, 4, 2.3), (0.25, -0.1, 0.36, -48, -6, 2.4), (-0.2, 0.0, 0.50, 12, 8, 2.5), (0.0, 0.1, 0.62, 74, -5, 2.0))):
            with mb.at(x, y, z, rz=a, ry=b):
                _poutre(mb, L, 0.11, 0.13, r)
        for i in range(16):
            a, q = 2.39996 * i, 0.35 + 0.75 * math.sqrt(i / 16)
            z = max(0.0, 0.20 * (1 - q))
            with mb.at(1.05 * q * math.cos(a), 0.85 * q * math.sin(a), z + (0.02 if i % 4 else 0.105), rz=r.uniform(0, 360), rx=r.uniform(-4, 4), ry=r.uniform(-5, 5) + (180 if i % 4 == 0 else 0)):
                tuile_canal(mb, r)
        for i in range(4):                                                    # chevrons
            with mb.at(r.uniform(-0.4, 0.4), r.uniform(-0.5, 0.5), 0.20 + 0.1 * i, rz=r.uniform(-90, 90), ry=r.uniform(-8, 8)):
                _poutre(mb, 1.5, 0.055, 0.07, r)
    cale(mb, (2.9367, 2.2111, 0.8095), f)


def hangar_ruine(mb):
    """Charpente nue d'un hangar : poteaux de béton éclatés en pied, deux fermes assemblées, pannes, une panne tombée d'un bout, tuiles qui restent."""
    B = "TN_Wood_Planks"
    r = rnd_de("hangar")
    for y in (0.0, 3.0):
        for x in (0.0, 6.0):
            loft(mb, [((x, y, z), (1, 0, 0), (0, 1, 0), a, a) for z, a in ((0.0, 0.12), (0.10, 0.112), (0.34, 0.116), (0.9, 0.12), (3.2, 0.12))], "TN_Concrete", ferme=(False, True), lisse=False)
            for k in range(2):                                                # fers mis à nu en pied
                s = 1 if k else -1
                mb.sweep([(x + s * 0.085, y - 0.116, 0.02), (x + s * 0.088, y - 0.124, 0.20), (x + s * 0.085, y - 0.112, 0.40)], 0.007, "TN_Rust", seg=5)
        for a, b, w in (((0, 3.27), (6, 3.27), 0.14), ((-0.10, 3.27), (3.03, 4.72), 0.13), ((6.10, 3.27), (2.97, 4.72), 0.13), ((3, 3.30), (3, 4.66), 0.12), ((1.5, 3.97), (2.95, 3.33), 0.09), ((4.5, 3.97), (3.05, 3.33), 0.09)):
            mb.rod((a[0], y, a[1]), (b[0], y, b[1]), 0.10, w, B, step=1.2)
        for x, z in ((3.0, 4.60), (3.0, 3.34), (0.12, 3.30), (5.88, 3.30)):   # plaques d'assemblage
            for s in (-1, 1):
                mb.box((x - 0.11, y + s * 0.052 - 0.003, z - 0.09), (x + 0.11, y + s * 0.052 + 0.003, z + 0.09), "TN_Metal_Grey")
    pente = 1.45 / 3.13
    for i, x in enumerate((0.25, 1.45, 2.70, 3.30, 5.75)):
        z = 3.27 + 0.105 + pente * ((x + 0.10) if x < 3 else (6.10 - x))
        mb.rod((x, -0.40, z), (x, 3.40, z + r.uniform(-0.01, 0.01)), 0.075, 0.09, B, step=1.2)
    mb.rod((4.55, 3.05, 3.27 + 0.10 + pente * 1.55), (4.75, -0.10, 0.05), 0.075, 0.09, B, step=1.2)      # panne tombée : un bout encore posé sur la ferme du fond, l'autre au sol
    for k in range(9):                                                        # chevrons du pan qui a tenu
        y = -0.32 + k * 0.45
        if k not in (3, 6):
            mb.rod((0.02, y, 3.27 + 0.165 + pente * 0.12), (3.0, y, 3.27 + 0.165 + pente * 3.10), 0.05, 0.05, B, step=1.6)
    for i in range(30):                                                       # tuiles restées
        c, l = i % 10, i // 10
        if r.random() < 0.28:
            continue
        x = 0.25 + l * 0.33
        with mb.at(x, -0.32 + c * 0.19, 3.27 + 0.19 + pente * (x + 0.10), ry=-math.degrees(math.atan(pente))):
            with mb.at(0, 0, 0, rz=-90 + r.uniform(-4, 4)):
                tuile_canal(mb, r)


# --------------------------------------------------------------------------- #
# Port
# --------------------------------------------------------------------------- #
def ancre_marine(mb, patte=0.056, mat="TN_Rust", jas="TN_Rust"):
    """Ancre à jas : verge effilée, bras en arc qui s'amincit, pattes en écusson, becs, organeau. patte : demi-largeur des pattes."""
    X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
    loft(mb, [((0, 0, z), X, Y, a, b) for z, a, b in ((0.005, 0.128, 0.055), (0.085, 0.112, 0.055), (0.115, 0.088, 0.054), (0.155, 0.067, 0.050), (0.215, 0.054, 0.045), (0.60, 0.043, 0.037), (1.05, 0.036, 0.032), (1.08, 0.050, 0.042), (1.18, 0.050, 0.042), (1.21, 0.036, 0.032), (1.33, 0.034, 0.030), (1.365, 0.026, 0.022))], mat)
    S = []
    R, zc = 0.66, 0.695
    for i in range(-10, 11):                                                  # les deux bras forgés d'une seule pièce : pas de joint sous la verge
        t = abs(i) / 10
        a = math.radians(-90 + 58 * i / 10)
        c = (R * math.cos(a), 0, zc + R * math.sin(a))
        S.append((c, (math.cos(a), 0, math.sin(a)), Y, 0.072 * (1 - t) ** 0.8 + 0.020, 0.046 * (1 - t) + 0.016))
    loft(mb, S, mat)
    for s in (-1, 1):
        # patte : écusson bombé posé sur la face interne du bras
        a = math.radians(-90 + s * 43)
        u = Vector((-math.sin(a) * s, 0, math.cos(a) * s))                    # vers le bec
        n = Vector((-math.cos(a), 0, -math.sin(a)))                           # vers la verge
        c = Vector((R * math.cos(a), 0, zc + R * math.sin(a))) + n * 0.044
        q = [(-0.185, 0.16), (-0.170, 0.62), (-0.135, 0.92), (-0.075, 1.0), (0.0, 0.97), (0.065, 0.80), (0.120, 0.52), (0.165, 0.24), (0.195, 0.07)]      # écusson large, qui déborde du bras et finit en bec
        q = [(-0.200, 0.04)] + q + [(0.206, 0.02)]                            # le fer s'amincit aux deux bouts : il naît du bras et y revient
        g = [q[0]]
        for i in range(len(q) - 1):                                           # contour lissé : aucune cassure entre deux points
            p0, p1, p2, p3 = q[max(0, i - 1)], q[i], q[i + 1], q[min(len(q) - 1, i + 2)]
            g += [tuple(0.5 * (2 * p1[c_] + (p2[c_] - p0[c_]) * e + (2 * p0[c_] - 5 * p1[c_] + 4 * p2[c_] - p3[c_]) * e * e + (3 * p1[c_] - p0[c_] - 3 * p2[c_] + p3[c_]) * e ** 3) for c_ in (0, 1)) for e in (0.5, 1.0)]
        rows = []
        for t, k in g:
            k = max(0.015, k)
            w = patte * k
            b = 0.024 * k + 0.004 * min(1.0, 6 * k) - 0.012 * max(0.0, 1 - 5 * k)
            rows.append([tuple(c + u * t + Vector((0, y, 0)) + n * h) for y, h in ((-w, 0.0), (-w * 0.5, b * 0.8), (0, b), (w * 0.5, b * 0.8), (w, 0.0), (w * 0.97, -0.017), (0, -0.020), (-w * 0.97, -0.017), (-w, 0.0))])
        if s < 0:
            rows = [list(reversed(q_)) for q_ in rows]
        mb.grid(rows, mat)
    # jas de fer rond, renflé au milieu, boules aux bouts, clavette
    mb.sweep([(-0.43, 0, 1.13), (-0.40, 0, 1.13), (-0.10, 0, 1.13), (0.10, 0, 1.13), (0.40, 0, 1.13), (0.43, 0, 1.13)], 0.024, jas, seg=9)
    for s in (-1, 1):
        for q in (-1, 1):
            mb.dome((s * 0.445, 0, 1.13), 0.040, jas, normal=(q * s, 0, 0), h=0.040, seg=10, steps=3)
    mb.cyl((0.075, -0.045, 1.13), (0.075, 0.045, 1.13), 0.010, jas, seg=6)
    # organeau pris dans un œil
    mb.cyl((0, -0.044, 1.36), (0, 0.044, 1.36), 0.016, jas, seg=8)
    mb.sweep([(0.082 * math.sin(2 * PI * i / 16), 0.0, 1.445 + 0.092 * math.cos(2 * PI * i / 16)) for i in range(16)], 0.0165, jas, seg=8, closed=True)


def ancre_port(mb):
    cale(mb, (1.2, 0.12, 1.5659), ancre_marine)


def bitte(mb):
    """Bitte d'amarrage en fonte : pied évasé, fût cintré, tête en champignon, amarre tournée autour."""
    mb.lathe([(0.24, 0.0), (0.24, 0.028), (0.228, 0.042), (0.165, 0.058), (0.135, 0.085), (0.122, 0.14), (0.118, 0.22), (0.124, 0.285), (0.150, 0.325), (0.190, 0.345), (0.203, 0.372), (0.200, 0.405), (0.180, 0.432), (0.135, 0.455), (0.07, 0.470), (0.0, 0.474)], D, seg=24, cap0=False, cap1=False)
    for i in range(4):
        a = PI / 4 + PI / 2 * i
        mb.cyl((0.20 * math.cos(a), 0.20 * math.sin(a), 0.044), (0.20 * math.cos(a), 0.20 * math.sin(a), 0.066), 0.018, "TN_Metal_Galva", seg=6, smooth=False)
    n = 40
    P = [((0.139 + 0.004 * math.sin(i)) * math.cos(2 * PI * i / 16), (0.139 + 0.004 * math.sin(i)) * math.sin(2 * PI * i / 16), 0.125 + 0.0024 * i + 0.004 * math.sin(i * 0.9)) for i in range(n)]
    mb.sweep(P + [(0.17, 0.10, 0.15), (0.235, 0.05, 0.075), (0.238, -0.02, 0.055)], 0.0165, "TN_Rope", seg=7)


def cordage(mb):
    """Cordage lové à la main : tours inégaux, un bout qui traîne."""
    def f(mb):
        r = rnd_de("cordage")
        P = []
        for k in range(5):
            q, dx, dy = 0.30 - 0.012 * (k % 2) + r.uniform(-0.012, 0.012), r.uniform(-0.016, 0.016), r.uniform(-0.016, 0.016)
            for i in range(18):
                a = 2 * PI * i / 18
                P.append((dx + q * math.cos(a) * (1 + 0.03 * math.sin(2 * a + k)), dy + q * math.sin(a), 0.028 + (k + i / 18) * 0.047 + 0.005 * math.sin(3 * a + k)))
        P += [(0.31, 0.02, 0.262), (0.37, 0.07, 0.20), (0.41, 0.11, 0.07), (0.50, 0.12, 0.03), (0.60, 0.05, 0.028), (0.70, 0.02, 0.028), (0.80, 0.10, 0.028), (0.84, 0.17, 0.028)]
        mb.sweep(P, 0.0265, "TN_Rope", seg=7)
    cale(mb, (1.1395, 0.6485, 0.256), f)


def poste_sauvetage(mb):
    """Poste de bouée : panneau de planches peintes, bouée à quatre secteurs, corde tenue par des sangles, crochet."""
    mb.beam((0, 0.03, 0), (0, 0.03, 1.9), 0.08, 0.05, "TN_Wood_White")
    for i in range(6):
        mb.box((-0.42 + i * 0.14 + 0.0015, 0.0, 0.95), (-0.28 + i * 0.14 - 0.0015, 0.022, 1.80), "TN_Wood_White")
    for z in (1.10, 1.62):
        mb.box((-0.40, 0.022, z), (0.40, 0.045, z + 0.08), "TN_Wood_White")
    c, R = 1.38, 0.27
    for k in range(4):
        a0 = k * PI / 2 + 0.30
        q = lambda i, n: a0 + (PI / 2) * i / n
        mb.sweep([(R * math.cos(q(i, 7)), -0.052, c + R * math.sin(q(i, 7))) for i in range(8)], 0.054, "TN_Plastic_Red" if k % 2 else "TN_Plastic_White", seg=10)
        for a in (a0,):                                                       # sangle
            u, w = math.cos(a), math.sin(a)
            mb.sweep([((R - 0.016 * s) * u - 0.018 * s * w, -0.052, c + (R - 0.0 * s) * w + 0.018 * s * u) for s in (-1, 1)], 0.0565, "TN_Fabric_Black", seg=10)
        P = []
        for i in range(9):                                                    # corde qui pend entre deux sangles
            a = q(i, 8)
            d = 0.055 + 0.030 * math.sin(PI * i / 8)
            P.append(((R + d) * math.cos(a), -0.062, c + (R + d) * math.sin(a) - 0.012 * math.sin(PI * i / 8)))
        mb.sweep(P, 0.0065, "TN_Rope", seg=5)
    mb.sweep([(0, 0.0, c + 0.235), (0, -0.05, c + 0.200), (0, -0.115, c + 0.205), (0, -0.125, c + 0.235)], 0.008, G, seg=6)


def olive(mb, p, d, L, q, mat):
    """Flotteur de ralingue : petite olive percée, enfilée sur la corde."""
    d = Vector(d).normalized()
    m = d.to_track_quat("Z", "Y").to_matrix().to_4x4()
    m.translation = Vector(p)
    mb.stack.append(mb.stack[-1] @ m)
    mb.lathe([(0.012, -L / 2), (q * 0.62, -L * 0.47), (q * 0.94, -L * 0.26), (q, 0), (q * 0.94, L * 0.26), (q * 0.62, L * 0.47), (0.012, L / 2)], mat, seg=12)
    mb.stack.pop()


def filet_tas(mb):
    """Filet en tas : masse tassée à gros plis, une nappe de mailles par-dessus, la ralingue et ses flotteurs qui serpentent."""
    def f(mb):
        r = rnd_de("filet tas")
        b = _n2(r)
        n, m = 60, 11

        def z(x, y, t):                                                          # gros plis qui se chevauchent : crêtes rondes, creux pincés
            a = math.atan2(y, x)
            p = abs(math.sin(4.5 * a + 5.5 * t + 1.6 * b(x * 2.2, y * 2.2))) ** 0.6 - 0.55
            q = abs(math.sin(7.0 * t + 2.0 * a + 1.3 * b(x * 1.7 + 5, y * 1.7))) ** 0.7 - 0.55
            return max(0.0, 0.36 * (1 - t ** 2.4) + 0.060 * b(x * 1.9, y * 1.9) * (1 - t ** 4) + (0.085 * p * min(1, 2.2 * t) + 0.050 * q) * (1 - t ** 8))
        def nappe(k, dz, mat):
            rows = []
            for i in range(m + 1):
                t = 1 - i / m
                row = []
                for j in range(n + 1):
                    a = 2 * PI * j / n
                    x, y = (0.80 + 0.07 * math.sin(3 * a + 1) + 0.035 * math.sin(11 * a)) * t * math.cos(a) * k, (0.60 + 0.06 * math.cos(4 * a) + 0.03 * math.sin(9 * a + 2)) * t * math.sin(a) * k
                    row.append((x, y, max(0.0, z(x, y, t) + dz) if t < 1 else 0.0))
                rows.append(row)
            mb.grid(rows, mat)
        nappe(0.95, -0.012, "TN_Net_Core")
        nappe(1.0, 0.006, "TN_Net")
        P = []
        for i in range(44):                                                   # ralingue
            a, q = 0.42 * i, 0.10 + 0.74 * (i / 43) ** 0.75 + 0.06 * math.sin(i * 1.7)
            x, y = 0.80 * q * math.cos(a), 0.60 * q * math.sin(a)
            P.append((x, y, max(0.012, z(x, y, q) + 0.018)))
        mb.sweep(P, 0.0075, "TN_Rope", seg=5)
        for i in range(2, 43, 3):
            d = Vector(P[i + 1]) - Vector(P[i - 1])
            olive(mb, Vector(P[i]) + Vector((0, 0, 0.022)), d, 0.105, 0.036, "TN_Plastic_Orange" if i % 4 else "TN_Plastic_White")
    cale(mb, (1.6049, 1.2342, 0.4435), f)


def filet_pendu(mb):
    """Filet mis à sécher sur une perche : une grande nappe qui retombe des deux côtés en gros plis, ralingue festonnée et flotteurs."""
    def f(mb):
        _filet_pendu(mb)
    cale(mb, (3.2, 0.4991, 1.9849), f)


def _filet_pendu(mb):
    B = "TN_Wood_Planks"
    r = rnd_de("filet pendu")
    for x in (-1.5, 0.0, 1.5):
        mb.cyl((x, 0, 0), (x + r.uniform(-0.015, 0.015), 0, 1.88), 0.034, B, seg=8)
    mb.cyl((-1.6, 0, 1.9), (1.6, 0, 1.9), 0.03, B, seg=8)
    n = 34
    h = [1.38 + 0.13 * math.sin(j * 0.62 + 0.5) + 0.06 * math.sin(j * 1.7) for j in range(n + 1)]
    pl = [math.sin(j * 1.45) * (0.7 + 0.3 * math.sin(j * 0.37)) for j in range(n + 1)]
    X = [-1.46 + 2.92 * j / n + 0.02 * math.sin(j * 2.3) for j in range(n + 1)]
    rows = [[(X[j] * (1 - 0.03 * t), -0.035 - 0.10 * t - 0.055 * pl[j] * min(1, 3 * t), 1.935 - h[j] * t) for j in range(n + 1)] for t in (1.0, 0.72, 0.42, 0.15, 0.03, 0.0)]
    mb.grid(rows, "TN_Net")
    H = [0.95 + 0.20 * math.sin(j * 0.45 + 2.0) for j in range(n + 1)]
    mb.grid([[(X[j], 0.035 + 0.09 * t + 0.05 * pl[-1 - j] * min(1, 3 * t), 1.935 - H[j] * t) for j in range(n + 1)] for t in (0.0, 0.15, 0.55, 1.0)], "TN_Net")
    # le haut, où les mailles se serrent en paquet autour de la perche
    mb.grid([[(X[j], (-0.030 - 0.028 * abs(pl[j])) * s if s else 0.0, 1.935 - d - (0.05 * (1 + math.sin(j * 0.9)) if d > 0.1 else 0) + 0.012 * pl[j] * (d < 0.02)) for j in range(n + 1)] for d, s in ((0.17, 1.0), (0.07, 1.25), (0.004, 0.75), (-0.012, 0.0), (0.004, -0.75), (0.07, -1.25), (0.15, -1.0))], "TN_Net_Core")
    bas = [(x, y - 0.012, z) for x, y, z in rows[0]]
    mb.sweep(bas, 0.0085, "TN_Rope", seg=6)
    for j in range(1, n, 3):
        olive(mb, bas[j], Vector(bas[j + 1]) - Vector(bas[j - 1]), 0.12, 0.040, "TN_Plastic_Orange" if j % 4 else "TN_Plastic_White")


def gargoulettes(mb):
    """Gargoulettes de terre à poulpes, enfilées sur une corde et empilées : tailles et inclinaisons inégales, un pot cassé, calcaire de mer."""
    def f(mb):
        r = rnd_de("gargoulette")
        k = 0
        for rang, nb in enumerate((5, 4, 3)):
            for i in range(nb):
                x = (i - (nb - 1) / 2) * 0.232 + r.uniform(-0.006, 0.006)
                e = r.uniform(0.95, 1.03)
                with mb.at(x, -0.16 + 0.05 * rang + r.uniform(-0.02, 0.02), 0.115 + rang * 0.196, rz=r.uniform(-7, 7), rx=90 + r.uniform(-4, 4)):
                    P = [(0.0, -0.172), (0.040, -0.170), (0.082, -0.140), (0.106, -0.080), (0.114, -0.010), (0.108, 0.055), (0.086, 0.108), (0.060, 0.136), (0.056, 0.150), (0.066, 0.166), (0.069, 0.174), (0.062, 0.177), (0.050, 0.160), (0.047, 0.135), (0.076, 0.085), (0.092, 0.0), (0.0, -0.05)]
                    mb.lathe([(a * e, z * e) for a, z in P], "TN_Terracotta", seg=16, cap0=False, cap1=False)
                k += 1
        mb.sweep([(-0.62, -0.38, 0.012), (-0.46, -0.405, 0.05), (-0.34, -0.40, 0.10), (-0.22, -0.40, 0.045), (-0.10, -0.405, 0.055), (0.0, -0.40, 0.10), (0.13, -0.405, 0.045), (0.24, -0.40, 0.09), (0.36, -0.40, 0.10), (0.48, -0.40, 0.03), (0.62, -0.38, 0.012), (0.72, -0.30, 0.012), (0.80, -0.2, 0.012)], 0.0115, "TN_Rope", seg=6)
    cale(mb, (1.4311, 0.5454, 0.5966), f, bas=(-0.62, None, 0.0))


def chaume(mb, x0, x1, bas, haut, e, nom, mat="TN_Thatch"):
    """Pan de chaume : dessus bosselé, bord du bas effrangé en mèches inégales. bas, haut : (y, z) de l'égout et du faîte."""
    r = rnd_de("chaume" + nom)
    n = 30
    b = _n2(r)
    (y0, z0), (y1, z1) = bas, haut
    dy, dz = y1 - y0, z1 - z0
    L = math.hypot(dy, dz)
    s = 1 if dy > 0 else -1
    X = [x0 + (x1 - x0) * j / n + (r.uniform(-0.02, 0.02) if 0 < j < n else 0) for j in range(n + 1)]
    m = [r.uniform(0.0, 0.11) if j % 2 else r.uniform(-0.05, 0.03) for j in range(n + 1)]
    ligne = lambda t, h, f: [(X[j], y0 + dy * t - dy / L * f[j], z0 + dz * t - dz / L * f[j] * 1.6 + h + (0.020 * b(j * 0.35, t * 3) if 0 < t < 1 else 0.0)) for j in range(n + 1)]
    o = [0.0] * (n + 1)
    rows = [ligne(1.0, 0.0, o), ligne(0.0, 0.0, [q * 0.3 for q in m]), ligne(0.0, e * 0.35, m), ligne(0.0, e, [q * 0.55 for q in m]), ligne(0.33, e * 1.04, o), ligne(0.66, e * 1.02, o), ligne(1.0, e, o)]
    if s < 0:
        rows = [q[::-1] for q in rows]
    mb.grid(rows, mat)
    for j in (0, n):                                                          # rives
        P = [q[j if s > 0 else n - j] for q in rows]
        mb.raw(P, [tuple(range(len(P)))[::1 if (j == n) == (s > 0) else -1]], [mat])


def paillote(mb):
    """Buvette de plage : poteaux de bois rond, canisses, comptoir de planches peintes, toit de chaume effrangé, faîtière liée."""
    B = "TN_Wood_Planks"

    def f(mb):
        r = rnd_de("paillote")
        for x in (0.1, 3.4):
            for y in (-2.4, -0.1):
                mb.sweep([(x, y, 0), (x + r.uniform(-0.02, 0.02), y, 1.1), (x, y, 2.32)], 0.058, B, seg=9)
        for y in (-2.4, -0.1):
            mb.cyl((-0.12, y, 2.27), (3.62, y, 2.27), 0.042, B, seg=8)
        mb.sheet(0.0, 3.5, [(-0.08, 0.1), (-0.08, 1.2), (-0.08, 2.2)], "TN_Reed", stepx=0.8, thick=0.02)
        for x in (0.1, 3.4):
            mb.grid([[(x, y, z) for y in (-2.36, -1.6, -0.8, -0.12)] for z in (0.1, 1.2, 2.25)], "TN_Reed", thick=0.02)
        for i in range(16):                                                   # comptoir : planches debout
            w = 2.3 / 16
            mb.box((0.2 + i * w + 0.002, -2.5 - r.uniform(0, 0.004), r.uniform(0.0, 0.012)), (0.2 + (i + 1) * w - 0.002, -2.476, 0.995), "TN_Wood_Sky")
        for x in (0.2, 2.476):
            for i in range(2):
                mb.box((x, -2.476 + i * 0.138, 0), (x + 0.024, -2.342 + i * 0.138, 0.995), "TN_Wood_Sky")
        for i in range(3):
            mb.box((0.1 + r.uniform(-0.012, 0.012), -2.65 + i * 0.184, 1.0), (2.6 + r.uniform(-0.012, 0.012), -2.47 + i * 0.184, 1.045), B)
        chaume(mb, -0.3, 3.8, (-3.0, 2.15), (-1.25, 3.05), 0.15, "a")
        chaume(mb, -0.3, 3.8, (0.5, 2.15), (-1.25, 3.05), 0.15, "b")
        P = [(-0.33 + 4.16 * i / 6, -1.25 + 0.015 * (-1) ** i, 3.195 + 0.012 * (i % 2)) for i in range(7)]
        mb.sweep(P, 0.075, "TN_Thatch", seg=8)
        for i in range(1, 6):
            x = -0.33 + 4.16 * i / 6 + 0.1
            mb.sweep([(x, -1.25 - 0.085, 3.15), (x, -1.25 - 0.06, 3.265), (x, -1.25 + 0.06, 3.265), (x, -1.25 + 0.085, 3.15)], 0.009, "TN_Rope", seg=5)
    cale(mb, (4.1, 3.5, 3.2), f, bas=(-0.3, -3.0, 0.0))


def benne(mb):
    """Benne à gravats : cuve à flancs inclinés, bourrelet carré, raidisseurs, tourillons de levage, patins, tôle cabossée, gravats dedans."""
    J = "TN_Metal_Yellow"

    def f(mb):
        r = rnd_de("benne")
        b = _n2(r)
        zb, zh = 0.09, 1.24
        dedans = lambda x, y, z: (x * 0.985, y * 0.965, z)
        # flancs : nappes un peu gondolées
        def flanc(A, C, n, nm):
            rows = []
            for i in range(4):
                t = i / 3
                rows.append([tuple(A[0][k] + (A[1][k] - A[0][k]) * j / n + (C[0][k] + (C[1][k] - C[0][k]) * j / n - A[0][k] - (A[1][k] - A[0][k]) * j / n) * t + nm[k] * 0.016 * b(j * 0.9 + k, t * 3 + 7 * nm[1]) * (0 < i < 3) * (0 < j < n) for k in range(3)) for j in range(n + 1)])
            mb.grid(rows, J, thick=0.012)
        a, c, w, v = 1.45, 1.93, 0.78, 0.86
        flanc(((-a, -w, zb), (a, -w, zb)), ((-c, -v, zh), (c, -v, zh)), 8, (0, -1, 0))
        flanc(((a, w, zb), (-a, w, zb)), ((c, v, zh), (-c, v, zh)), 8, (0, 1, 0))
        flanc(((a, -w, zb), (a, w, zb)), ((c, -v, zh), (c, v, zh)), 4, (1, 0, 0))
        flanc(((-a, w, zb), (-a, -w, zb)), ((-c, v, zh), (-c, -v, zh)), 4, (-1, 0, 0))
        mb.box((-a, -w, zb - 0.01), (a, w, zb + 0.005), J)
        for q in (((-c, -v), (c, -v)), ((c, -v), (c, v)), ((c, v), (-c, v)), ((-c, v), (-c, -v))):      # bourrelet
            p0, p1 = Vector((*q[0], zh)), Vector((*q[1], zh))
            d = (p1 - p0).normalized() * 0.035
            mb.beam(tuple(p0 - d), tuple(p1 + d), 0.07, 0.06, J)
        for s in (-1, 1):
            for x in (-1.05, 0.0, 1.05):
                mb.beam((x * 0.96, s * (w + 0.030), zb), (x * 1.12, s * (v + 0.022), zh - 0.03), 0.075, 0.06, J)
            for x in (-0.62, 0.62):                                          # tourillons
                mb.cyl((x, s * (v - 0.02), 0.93), (x, s * (v + 0.10), 0.93), 0.036, "TN_Metal_Dark", seg=10)
                mb.cyl((x, s * (v + 0.09), 0.93), (x, s * (v + 0.105), 0.93), 0.055, "TN_Metal_Dark", seg=10)
            mb.box((-1.3, s * 0.52 - 0.05, 0.0), (1.3, s * 0.52 + 0.05, zb), J)      # patins
        monticule(mb, "benne1", 1.05, 0.80, 0.42, "TN_Rubble", 22, 5, rude=0.16, z0=0.80)
        mb.grid([[(x, y, 0.80 + 0.03 * b(x, y)) for x in (-1.74, -0.9, 0.0, 0.9, 1.74)] for y in (-0.80, 0.0, 0.80)], "TN_Rubble")
        for i in range(11):
            x, y = r.uniform(-1.5, 1.5), r.uniform(-0.6, 0.6)
            with mb.at(x, y, 0.80 + 0.38 * max(0, 1 - math.hypot(x / 1.05, y / 0.8)), rz=r.uniform(0, 360), rx=r.uniform(-18, 18), ry=r.uniform(-18, 18)):
                q = r.uniform(0.16, 0.34)
                tesson(mb, r, q, q * 0.7, q * 0.4, CASSE[i % len(CASSE)], 6, sol=False)
    cale(mb, (4.0, 1.9291, 1.1839), f)


def palissade(mb):
    """Palissade de chantier : tôles de récupération posées bout à bout, hauteurs et rouilles inégales, lisses et poteaux de bois, une tôle pliée au coin."""
    B = "TN_Wood_Planks"

    def f(mb):
        r = rnd_de("palissade")
        x = 0.0
        for i, (w, m) in enumerate(((0.46, "TN_Corrugated"), (0.42, "TN_Corrugated_Old"), (0.44, "TN_Corrugated"), (0.40, "TN_Corrugated_Old"), (0.40, "TN_Corrugated"))):
            y = 0.0 if i % 2 else -0.012
            z0, z1 = r.uniform(0.02, 0.07), r.uniform(1.86, 1.96) if i != 2 else 2.0
            t = r.uniform(-0.012, 0.012)
            n = 4
            rows = []
            for k in range(5):
                q = k / 4
                z = z0 + (z1 - z0) * q
                rows.append([(min(2.0, max(0.0, x + (w + 0.03) * j / n + t * q)), y - 0.010 * math.sin(PI * q) * math.sin(PI * j / n) - (0.09 * max(0, q - 0.7) / 0.3 * max(0, j / n - 0.6) / 0.4 if i == 3 else 0), z) for j in range(n + 1)])
            mb.grid(rows, m, thick=0.004)
            x += w
        for z in (0.36, 1.58):
            mb.box((0, 0.006, z), (2.0, 0.045, z + 0.09), B)
        for x in (0.05, 1.95):
            mb.beam((x, 0.08, 0), (x, 0.08, 1.95), 0.075, 0.075, B)
        for x in (0.45, 0.88, 1.34, 1.72):                                    # clous
            for z in (0.40, 1.62):
                mb.dome((x, -0.014, z), 0.012, "TN_Metal_Galva", normal=(0, -1, 0), h=0.004, seg=6, steps=1)
    cale(mb, (2.0, 0.087, 2.0), f, bas=(0.0, -0.006, 0.0))


def poteau_casse(mb):
    """Poteau de béton rompu : tête éclatée, béton rongé en pied, quatre fers tordus et un cadre."""
    r = rnd_de("poteau cassé")
    with mb.at(0, 0, 0):
        tranche_poteau(mb, r)
    P = ((-0.095, -0.095), (0.095, -0.095), (0.095, 0.095), (-0.095, 0.095))
    F = (((-0.02, -0.02, 1.86), (-0.16, -0.06, 2.12), (-0.30, -0.10, 2.20)), ((0.02, -0.03, 1.80), (0.10, -0.10, 2.02), (0.30, -0.20, 2.22), ), ((0.01, 0.0, 1.88), (0.02, 0.06, 2.12), (-0.03, 0.10, 2.25)), ((-0.02, 0.02, 1.78), (-0.09, 0.09, 1.98), (-0.26, 0.20, 2.02)))
    for (x, y), q in zip(P, F):
        mb.sweep([(x, y, 1.20), (x, y, 1.62)] + [(x + a, y + b, z) for a, b, z in q], 0.0085, "TN_Rust", seg=6)
    mb.sweep([(-0.112, -0.108, 1.60), (0.106, -0.112, 1.585), (0.112, 0.106, 1.60), (-0.106, 0.112, 1.62)], 0.0045, "TN_Rust", seg=5, closed=True)


def tranche_poteau(mb, r):
    k = 6                                                                     # six points par côté : la cassure est en éclats, pas en pointes
    n = 4 * k
    A = [(-0.15, -0.15), (0.15, -0.15), (0.15, 0.15), (-0.15, 0.15)]
    c = [(A[e][0] + (A[(e + 1) % 4][0] - A[e][0]) * i / k, A[e][1] + (A[(e + 1) % 4][1] - A[e][1]) * i / k) for e in range(4) for i in range(k)]
    casse = [1.36 + 0.11 * math.sin(2 * PI * j / n + 0.6) + 0.05 * math.sin(6 * PI * j / n + 2) + r.uniform(-0.035, 0.035) for j in range(n)]      # la rupture est de biais
    rows = [[(x, y, 0.0) for x, y in c], [(x, y, 0.95) for x, y in c]]
    rows.append([(x, y, z - 0.05) for (x, y), z in zip(c, casse)])
    for q0, q1, dz, e in ((0.90, 0.99, 0.0, 0.012), (0.66, 0.84, 0.035, 0.030), (0.40, 0.56, 0.060, 0.034), (0.16, 0.28, 0.070, 0.026)):
        L = []
        for (x, y), z in zip(c, casse):
            q = r.uniform(q0, q1)
            L.append((x * q, y * q, 1.36 + (z - 1.36) * q + dz + r.uniform(-e, e)))
        rows.append(L)
    V = [p for q in rows for p in q] + [(0.0, 0.0, 1.44)]
    h = len(rows) - 1
    F = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(h) for j in range(n)]
    F += [(h * n + j, h * n + (j + 1) % n, (h + 1) * n) for j in range(n)] + [tuple(reversed(range(n)))]
    mb.raw(V, F, ["TN_Concrete"] * len(F))


def pneu_quai(mb):
    """Pneu de défense pendu au quai par deux bouts de cordage noués."""
    with mb.at(0, -0.09, -0.565, rz=0):
        mb.scan("TN_Scan_pneu", (0.67, 0.182, 0.67), centre=True)
    for s in (-1, 1):
        mb.sweep([(s * 0.13, 0.0905, 0.004), (s * 0.12, 0.03, 0.012), (s * 0.11, -0.035, -0.03), (s * 0.095, -0.075, -0.16), (s * 0.085, -0.093, -0.235), (s * 0.08, -0.085, -0.33), (s * 0.08, -0.03, -0.355)], 0.0125, "TN_Rope", seg=6)
        mb.dome((s * 0.098, -0.083, -0.185), 0.024, "TN_Rope", normal=(0, -1, 0), h=0.020, seg=7, steps=2)


def bouee_chenal(mb):
    """Bouée d'acier peinte en rouge : flotteur soudé, bourrelet, trois pieds entretoisés, plateau, fanal protégé."""
    R = "TN_Metal_Red"
    mb.lathe([(0.0, -0.35), (0.20, -0.335), (0.46, -0.235), (0.535, -0.05), (0.548, 0.02), (0.548, 0.20), (0.50, 0.275), (0.30, 0.318), (0.0, 0.33)], R, seg=24, cap0=False, cap1=False)
    mb.lathe([(0.540, 0.055), (0.550, 0.060), (0.550, 0.125), (0.540, 0.130)], "TN_Rubber", seg=24, cap0=False, cap1=False)
    for a in range(4):                                                        # oreilles de levage
        c, s = math.cos(a * PI / 2 + 0.4), math.sin(a * PI / 2 + 0.4)
        mb.sweep([(0.38 * c - 0.05 * s, 0.38 * s + 0.05 * c, 0.29), (0.385 * c - 0.04 * s, 0.385 * s + 0.04 * c, 0.37), (0.385 * c + 0.04 * s, 0.385 * s - 0.04 * c, 0.37), (0.38 * c + 0.05 * s, 0.38 * s - 0.05 * c, 0.29)], 0.011, R, seg=6)
    q = lambda z: 0.33 - 0.205 * (z - 0.30) / 1.15
    for a in range(4):
        c, s = math.cos(a * PI / 2 + PI / 4), math.sin(a * PI / 2 + PI / 4)
        mb.sweep([(q(0.30) * c, q(0.30) * s, 0.29), (q(1.45) * c, q(1.45) * s, 1.45)], 0.019, R, seg=8)
        c2, s2 = math.cos(a * PI / 2 + 3 * PI / 4), math.sin(a * PI / 2 + 3 * PI / 4)
        for z0, z1 in ((0.72, 1.12), (0.34, 0.72)):
            mb.sweep([(q(z0) * c, q(z0) * s, z0), (q(z1) * c2, q(z1) * s2, z1)], 0.009, R, seg=5)
        for z in (0.72, 1.12):
            mb.sweep([(q(z) * c, q(z) * s, z), (q(z) * c2, q(z) * s2, z)], 0.012, R, seg=6)
    mb.lathe([(0.0, 1.44), (0.165, 1.44), (0.170, 1.452), (0.170, 1.475), (0.06, 1.482)], R, seg=16, cap0=False, cap1=False)
    mb.lathe([(0.075, 1.48), (0.075, 1.50), (0.060, 1.512)], D, seg=12, cap0=False, cap1=False)
    mb.lathe([(0.056, 1.505), (0.060, 1.53), (0.060, 1.60), (0.045, 1.635), (0.0, 1.648)], "TN_Glass_Frosted", seg=12, cap0=False, cap1=False)
    for a in range(3):
        c, s = math.cos(2 * PI * a / 3), math.sin(2 * PI * a / 3)
        mb.sweep([(0.085 * c, 0.085 * s, 1.475), (0.082 * c, 0.082 * s, 1.60), (0.045 * c, 0.045 * s, 1.652), (0, 0, 1.655)], 0.005, D, seg=5)


def flotteurs(mb):
    """Flotteurs de filet en plastique : boules à deux œillets, marques de moule, bout de cordage qui les relie."""
    def f(mb):
        for i, (x, y, q, m, a) in enumerate(((0, 0, 0.16, "TN_Plastic_Orange", 20), (0.33, 0.09, 0.14, "TN_Plastic_White", 80), (0.13, -0.29, 0.12, "TN_Plastic_Orange", -35))):
            with mb.at(x, y, q, rz=a, rx=70):
                P = [(0.022, -1.12), (0.20, -1.10), (0.26, -0.99)] + [(math.cos(math.radians(t)), math.sin(math.radians(t))) for t in (-68, -46, -23, -3)] + [(1.012, -0.02), (1.012, 0.02)] + [(math.cos(math.radians(t)), math.sin(math.radians(t))) for t in (3, 23, 46, 68)] + [(0.26, 0.99), (0.20, 1.10), (0.022, 1.12)]
                mb.lathe([(u * q if u > 0.03 else u, w * q * 0.9) for u, w in P], m, seg=18)
        mb.sweep([(0.02, 0.17, 0.05), (0.10, 0.30, 0.012), (0.30, 0.36, 0.012), (0.50, 0.26, 0.012), (0.50, 0.02, 0.012), (0.42, -0.16, 0.012), (0.26, -0.20, 0.03), (0.20, -0.22, 0.10)], 0.009, "TN_Rope", seg=6)
        mb.sweep([(-0.05, -0.17, 0.10), (-0.10, -0.26, 0.012), (-0.02, -0.40, 0.012), (0.08, -0.38, 0.05)], 0.009, "TN_Rope", seg=6)
    cale(mb, (0.7171, 0.7593, 0.32), f)


def grue_quai(mb):
    """Potence de quai : semelle boulonnée, fût à collier, flèche en profilé, tirant, poulie, câble, treuil à manivelle, moufle et croc."""
    J = "TN_Metal_Yellow"

    def f(mb):
        mb.lathe([(0.30, 0.0), (0.30, 0.03), (0.285, 0.035), (0.13, 0.04)], J, seg=20, cap1=False)
        for i in range(8):
            a = 2 * PI * i / 8
            mb.cyl((0.245 * math.cos(a), 0.245 * math.sin(a), 0.034), (0.245 * math.cos(a), 0.245 * math.sin(a), 0.066), 0.019, "TN_Metal_Galva", seg=6, smooth=False)
        for i in range(4):                                                    # goussets
            with mb.at(0, 0, 0, rz=45 + 90 * i):
                mb.prism([(0.10, 0.035), (0.225, 0.035), (0.225, 0.06), (0.125, 0.26), (0.10, 0.26)], -0.006, 0.006, J)
        mb.lathe([(0.118, 0.03), (0.112, 2.28), (0.130, 2.29), (0.130, 2.36), (0.110, 2.37), (0.108, 2.50), (0.0, 2.52)], J, seg=16, cap0=False, cap1=False)
        mb.lathe([(0.128, 1.42), (0.136, 1.43), (0.136, 1.52), (0.128, 1.53)], J, seg=16, cap0=False, cap1=False)
        a, b = Vector((0, 0.18, 2.36)), Vector((0, -1.93, 2.93))              # flèche : profilé en I
        d = (b - a).normalized()
        n = Vector((0, -d.z, d.y)) if d.y < 0 else Vector((0, d.z, -d.y))
        n = n if n.z > 0 else -n
        for o, w, e in ((0.062, 0.10, 0.012), (-0.062, 0.10, 0.012), (0.0, 0.010, 0.118)):
            mb.beam(tuple(a + n * o), tuple(b + n * o), w, e, J)
        mb.sweep([(0, -0.12, 1.47), (0, -1.02, 2.60)], 0.030, J, seg=8)       # jambe de force
        for q in ((0, -0.13, 1.47), (0, -1.02, 2.60)):
            mb.cyl((-0.045, q[1], q[2]), (0.045, q[1], q[2]), 0.026, D, seg=8)
        for s in (-1, 1):                                                     # chape et poulie de tête
            mb.box((s * 0.036 - 0.005, -2.0, 2.80), (s * 0.036 + 0.005, -1.80, 3.0), J)
        with mb.at(0, -1.90, 2.90, ry=90):
            mb.lathe([(0.0, -0.022), (0.082, -0.022), (0.082, -0.014), (0.064, -0.004), (0.064, 0.004), (0.082, 0.014), (0.082, 0.022), (0.0, 0.022)], D, seg=16, cap0=False, cap1=False)
        mb.sweep([(0, -1.968, 2.90), (0, -1.968, 1.48)], 0.0065, D, seg=6)
        mb.sweep([(0, -1.90, 2.968), (0, -0.10, 2.555), (0, 0.155, 1.12)], 0.0065, D, seg=6)
        with mb.at(0, -1.968, 1.34):                                          # moufle et croc
            mb.rbox((-0.045, -0.035, -0.08), (0.045, 0.035, 0.10), "TN_Metal_Red", r=0.022, seg=2)
            mb.cyl((0, 0, -0.13), (0, 0, -0.07), 0.016, D, seg=8)
            C = [(0.0, -0.12), (0.0, -0.165), (0.035, -0.20), (0.052, -0.245), (0.036, -0.292), (-0.006, -0.310), (-0.046, -0.290), (-0.060, -0.245), (-0.052, -0.215)]
            loft(mb, [((x, 0, z), (C[min(i + 1, 8)][1] - C[max(i - 1, 0)][1], 0, -(C[min(i + 1, 8)][0] - C[max(i - 1, 0)][0])), (0, 1, 0), w, w * 0.8) for i, ((x, z), w) in enumerate(zip(C, (0.014, 0.015, 0.018, 0.021, 0.022, 0.020, 0.016, 0.011, 0.005)))], D, pans=6)
        for s in (-1, 1):                                                     # treuil
            mb.prism([(0.10, 0.86), (0.30, 0.94), (0.30, 1.14), (0.10, 1.24)], s * 0.125 - 0.005, s * 0.125 + 0.005, J, plane="YZ")
        with mb.at(0, 0.215, 1.04, ry=90):
            mb.lathe([(0.085, -0.115), (0.085, -0.105), (0.050, -0.10), (0.058, -0.05), (0.058, 0.05), (0.050, 0.10), (0.085, 0.105), (0.085, 0.115)], D, seg=14)
            couronne(mb, 0.085, 0.105, 0.128, 0.146, 22, D)
        mb.sweep([(0.12, 0.215, 1.04), (0.20, 0.215, 1.04), (0.205, 0.215, 1.05), (0.215, 0.215, 1.27), (0.225, 0.215, 1.28), (0.30, 0.215, 1.28)], 0.011, D, seg=6)
        mb.cyl((0.225, 0.215, 1.28), (0.298, 0.215, 1.28), 0.019, "TN_Wood_Raw", seg=8)
    cale(mb, (0.6, 2.2165, 3.0077), f, bas=(None, -2.2165 + 0.30, 0.0))


# --------------------------------------------------------------------------- #
# Vie de rue
# --------------------------------------------------------------------------- #
def linge(mb, nom, RX, RY, h, mat, z):
    """Linge froissé en tas : plis serrés."""
    r = rnd_de("linge" + nom)
    b, c = _n2(r), _n2(r)
    n, m = 20, 7
    rows = []
    for i in range(m + 1):
        t = i / m
        row = []
        for j in range(n + 1):
            a = 2 * PI * j / n
            x, y = t * math.cos(a), t * math.sin(a)
            p = b(1.4 * x, 1.4 * y) * 0.5 + 0.5 * abs(math.sin(5 * a + 2.5 * c(x, y) + 3 * t))
            row.append((RX * x * (1 + 0.08 * c(x * 2, y * 2)), RY * y * (1 + 0.08 * b(x * 2, y * 2)), z + h * (1 - t ** 2.4) * (0.72 + 0.30 * p) + (0.0 if i < m else -0.03)))
        rows.append(row)
    mb.grid(list(reversed(rows)), mat)


def bassine(mb):
    def f(mb):
        mb.lathe([(0.250, 0.006), (0.256, 0.0), (0.262, 0.001), (0.267, 0.006), (0.270, 0.014), (0.296, 0.070), (0.302, 0.073), (0.305, 0.080), (0.327, 0.128), (0.333, 0.131), (0.336, 0.138), (0.343, 0.160),      # deux jonctions moulées
                  (0.350, 0.182), (0.360, 0.1835), (0.371, 0.183), (0.379, 0.1865), (0.383, 0.194), (0.380, 0.2015), (0.371, 0.2055), (0.360, 0.2055), (0.350, 0.201), (0.341, 0.188), (0.326, 0.158), (0.262, 0.022), (0.0, 0.016)], "TN_Plastic_Blue", seg=80, cap0=True, cap1=False)
        m, n = ((9, 40), (4, 24), (1, 14))[mb.lod]                       # eau savonneuse : à peine ridée, plus haute contre le plastique
        O = [[(0.322 * i / m * math.cos(2 * PI * j / n), 0.322 * i / m * math.sin(2 * PI * j / n), 0.150 + (0.0011 * math.sin(38 * i / m + 3 * math.sin(2 * PI * j / n)) + 0.0009 * math.sin(6 * PI * j / n + 9 * i / m)) * (0 < i < m) + 0.0015 * (i == m)) for j in range(n + 1)] for i in range(m + 1)]
        mb.grid(O[::-1], "TN_Water_Soap")
        with mb.at(0.015, 0.0, 0.0, rz=-40):
            mb.tissu(ts.froisse("e", 0.55, 0.80, 0.25), "TN_Linen_Check", part=8.0, colonnes=(46, 22, 9)[mb.lod], rangs=(46, 22, 9)[mb.lod])
        a = ts.sur_bord("bassine bord", -0.98, 0.30, 0.17)                 # torchon : il sort de l'eau, passe sur le bord roulé, puis pend
        mb.tissu(a, "TN_Linen_Stripes", part=4.0)
        for u0, u1 in ((0.0, 0.045), (0.955, 1.0)):
            mb.tissu(ts.couture(a, u0, u1, 0.0030), "TN_Linen_Stripes", part=0.1, colonnes=2, rangs=26, lod_max=0)
        mb.tissu(ts.bande(a, lambda u: 0.945, 0.0030), "TN_Linen_Stripes", part=0.1, colonnes=30, rangs=2, lod_max=0)
        if mb.lod < 2:                                                    # mousse : grappes de bulles contre le plastique et le long du linge
            r = rnd_de("bulles bassine")
            b_ = _n2(r)
            amas = []                                                      # amas de mousse : contre le plastique, et autour du linge
            for k in range(26):
                a_ = r.uniform(0, 2 * PI)
                amas.append((0.305 if k % 3 else r.uniform(0.255, 0.285), a_, r.uniform(0.004, 0.009), r.uniform(0.03, 0.11)))
            for k in range(1100 if mb.lod == 0 else 90):
                gq, ga, lq, la = r.choice(amas)
                x_, y_ = r.gauss(0, 1), r.gauss(0, 1)
                q, a_ = min(0.3205, gq + lq * x_), ga + la * y_
                t = min(0.0030, 0.0009 * math.exp(abs(r.gauss(0, 0.55)))) * (1.0 if mb.lod == 0 else 2.6)      # beaucoup de très fines, quelques grosses
                z = 0.1494 + 0.006 * math.exp(-(x_ * x_ + y_ * y_)) * r.random()
                gros = t > 0.0021 and mb.lod == 0
                m = 6 if gros else 5
                V = [(t * math.cos(2 * PI * i / m) * e, t * math.sin(2 * PI * i / m) * e, t * h) for e, h in (((1.0, 0.0), (0.72, 0.62)) if gros else ((1.0, 0.0),)) for i in range(m)] + [(0, 0, 0.86 * t)]
                h = len(V) - 1 - m
                with mb.at(q * math.cos(a_), q * math.sin(a_), z, rz=r.uniform(0, 72)):
                    brut(mb, V, ([(i, (i + 1) % m, m + (i + 1) % m, m + i) for i in range(m)] if gros else []) + [(h + i, h + (i + 1) % m, h + m) for i in range(m)], "TN_Soap_Foam", lod_max=0)
        with mb.at(0.52, 0.10, 0, rz=25):
            mb.scan("TN_Scan_jerrican", (0.225, 0.29, 0.28))
        with mb.at(0.47, -0.16, 0, rz=-30):
            P = [(math.copysign(abs(math.cos(2 * PI * (i + 0.5) / 20)) ** 0.45, math.cos(2 * PI * (i + 0.5) / 20)), math.copysign(abs(math.sin(2 * PI * (i + 0.5) / 20)) ** 0.45, math.sin(2 * PI * (i + 0.5) / 20))) for i in range(20)]
            C = ((0.0, 0.93), (0.004, 0.985), (0.011, 1.0), (0.018, 0.985), (0.024, 0.94), (0.0285, 0.85), (0.0305, 0.70), (0.0300, 0.42), (0.0290, 0.02))      # savon à l'huile d'olive, usé : bords fondus, dessus creusé
            mb.grid([[(0.045 * k * x * (1 + 0.03 * y), 0.032 * k * y * (1 - 0.05 * x), z * (1 + 0.07 * x)) for x, y in P + P[:1]] for z, k in C], "TN_Soap_Olive")
            for x, y, l, k in ((0, 0.0115, 0.024, 0), (0, -0.0115, 0.024, 0), (-0.024, 0, 0.0115, 1), (0.024, 0, 0.0115, 1)):      # cadre moulé, à demi fondu
                dx, dy = (0.0006, l) if k else (l, 0.0006)
                mb.box((x - dx, y - dy, 0.0285), (x + dx, y + dy, 0.0306), "TN_Soap_Olive")
    cale(mb, (1.02, 0.7485, 0.28), f)


def jerricans(mb):
    def f(mb):
        for m, x, z, a in (("TN_Scan_jerrican_Bleu", -0.255, 0.0, 93), ("TN_Scan_jerrican", 0.255, 0.0, 86), ("TN_Scan_jerrican_Jaune", -0.02, 0.222, 91)):      # deux au sol, un posé dessus
            with mb.at(x, 0, z, rz=a):
                mb.scan(m, (0.232, 0.335, 0.222 if z else 0.226))
    cale(mb, (0.8582, 0.243, 0.4416), f)


def balai(mb):
    def f(mb):
        with mb.at(0, 0.06, 0, rx=-12):
            mb.scan("TN_Scan_balai", None)
        with mb.at(0.36, -0.06, 0):
            mb.lathe([(0.100, 0.004), (0.106, 0.0), (0.112, 0.012), (0.138, 0.215), (0.144, 0.222), (0.147, 0.262), (0.156, 0.268), (0.156, 0.276), (0.148, 0.278), (0.140, 0.262), (0.106, 0.018), (0.0, 0.014)], "TN_Plastic_Red", seg=20, cap1=False)
            mb.lathe([(0.128, 0.165), (0.0, 0.165)], "TN_Water", seg=16, cap0=False, cap1=False)
            mb.sweep([(-0.150, 0, 0.262), (-0.158, 0.02, 0.22), (-0.13, 0.11, 0.13), (-0.02, 0.165, 0.075), (0.11, 0.125, 0.12), (0.155, 0.03, 0.21), (0.150, 0, 0.262)], 0.0045, G, seg=5)
    cale(mb, (0.68, 0.492, 1.3227), f)


def canon(mb):
    """Canon ancien sur son affût, posé sur deux dalles de grès."""
    def f(mb):
        r = rnd_de("dalles canon")
        for x in (-0.36, 0.36):
            with mb.at(x, 0, 0):
                tesson(mb, r, 0.86, 0.86, 0.17, "TN_Stone_Cut", 6, 0.93)
        with mb.at(0, 0, 0.155, rz=90):
            mb.scan("TN_Scan_canon", (0.74, 1.8058, 0.82))
    cale(mb, (1.8058, 0.74, 0.9758), f)


def ballon(mb):
    mb.scan("TN_Scan_ballon", (0.22, 0.2216, 0.22))


# --------------------------------------------------------------------------- #
# Enseignes
# --------------------------------------------------------------------------- #
def caisson_lumineux(mb, W, h, e=0.18):
    """Caisson lumineux ancien : tôle laquée, cadre d'aluminium rapporté, plexiglas un peu bombé en plusieurs plaques, équerres et câble."""
    A = "TN_Alu_Coffre"
    mb.rbox((-W / 2 + 0.004, -e + 0.012, 0.004), (W / 2 - 0.004, -0.02, h - 0.004), A, r=0.012, seg=1)
    c, y0 = 0.034, -e
    for x0, x1, z0, z1 in ((-W / 2, W / 2, h - c, h), (-W / 2, W / 2, 0, c), (-W / 2, -W / 2 + c, c, h - c), (W / 2 - c, W / 2, c, h - c)):      # cadre en saillie
        mb.box((x0, y0 - 0.006, z0), (x1, y0 + 0.030, z1), A)
    n = max(1, round(W / 1.3))
    q = (W - 2 * c) / n
    for k in range(n):                                                        # plaques bombées, chacune un peu différente
        x0 = -W / 2 + c + k * q
        r = rnd_de("plexi%d%s" % (k, W))
        b = r.uniform(0.004, 0.009)
        # des points près du cadre : la crasse reste dans l'angle et ne monte pas au milieu
        rows = [[(x0 + q * j, y0 + 0.010 - b * math.sin(PI * j) * math.sin(PI * i) - 0.002 * (k % 2), c + (h - 2 * c) * i) for j in (0, 0.035, 0.22, 0.5, 0.78, 0.965, 1)] for i in (0, 0.07, 0.24, 0.6, 0.94, 1)]
        mb.grid(rows, "TN_Light_Emissive")
        if k:
            mb.box((x0 - 0.011, y0 + 0.001, c), (x0 + 0.011, y0 + 0.012, h - c), A)
    for z in (c, h - c - 0.007):                                          # parclose : le joint qui tient le plexiglas
        mb.box((-W / 2 + c, y0 - 0.001, z), (W / 2 - c, y0 + 0.010, z + 0.007), "TN_Rubber")
    for x in [-W / 2 + c / 2, W / 2 - c / 2] + [-W / 2 + c + k * q for k in range(1, n)]:      # vis du cadre
        for z in (c / 2, h - c / 2):
            mb.dome((x, y0 - 0.0075, z), 0.0065, "TN_Metal_Galva", normal=(0, -1, 0), seg=12)
    if mb.lod == 0:
        for sx in (-1, 1):                                                # équerres d'angle vissées, un peu de travers
            for z, sz in ((0.0, 1), (h, -1)):
                x, d = sx * W / 2, 0.0012 * sx * sz
                L = [(0.003, 0.003), (0.092 + d * 3, 0.003), (0.092 + d * 3, 0.030), (0.030, 0.030), (0.030, 0.088 - d * 3), (0.003, 0.088 - d * 3)]
                P = [(x - sx * a, z + sz * b) for a, b in L]
                V = [(a, y0 - 0.0078, b) for a, b in P] + [(a, y0 - 0.0058, b) for a, b in P]
                brut(mb, V, [(0, 1, 2, 3), (0, 3, 4, 5), (6, 9, 8, 7), (6, 11, 10, 9)] + [(i, 6 + i, 6 + (i + 1) % 6, (i + 1) % 6) for i in range(6)], "TN_Metal_Galva")
                mb.dome((x - sx * 0.078, y0 - 0.0078, z + sz * 0.0165), 0.0055, "TN_Metal_Galva", normal=(0, -1, 0), seg=10)
        for k in range(n):                                                # trous d'aération en bas de la tôle de dessous, et leur grille
            mb.box((-W / 2 + c + (k + 0.5) * q - 0.05, -e * 0.62, -0.003), (-W / 2 + c + (k + 0.5) * q + 0.05, -e * 0.38, 0.006), "TN_Metal_Galva")
    import traces
    r = rnd_de("eau_caisson%s" % W)                                       # l'eau passe le cadre aux vis, aux joints et aux angles, puis descend sur le plexiglas
    X = [-W / 2 + c + 0.05, W / 2 - c - 0.06] + [-W / 2 + c + k * q + s * 0.045 for k in range(1, n) for s in (-1, 1)] + [-W / 2 + c + (k + r.uniform(0.25, 0.75)) * q for k in range(n)]
    traces.EAU["SIGN_LightBox_W%d" % int(W * 100)] = [(x, y0 - 0.0016, h - c - 0.007, r.uniform(0.05, 0.10), (h - 2 * c) * r.uniform(0.35, 0.90)) for x in X]
    for x in (-W / 2 + 0.2, W / 2 - 0.2):
        mb.box((x - 0.022, -0.024, -0.0), (x + 0.022, 0, h), D)
    mb.sweep([(W / 2 - 0.32, -0.012, h * 0.5), (W / 2 - 0.33, -0.010, h - 0.004)], 0.007, "TN_Rubber", seg=5)


def jarre(mb):
    """Grande jarre à eau tournée à la main : anses, col à lèvre roulée, traces de tour, posée dans un trépied de fer."""
    def f(mb):
        for k in range(3):
            a = 2 * PI * k / 3 + 0.3
            mb.sweep([(0.275 * math.cos(a), 0.275 * math.sin(a), 0.010), (0.262 * math.cos(a), 0.262 * math.sin(a), 0.012), (0.232 * math.cos(a), 0.232 * math.sin(a), 0.22), (0.196 * math.cos(a), 0.196 * math.sin(a), 0.42)], 0.0105, D, seg=6)
        mb.sweep([(0.192 * math.cos(2 * PI * i / 24), 0.192 * math.sin(2 * PI * i / 24), 0.424) for i in range(24)], 0.0105, D, seg=6, closed=True)
        with mb.at(0.006, 0, 0.215, rx=1.6):
            P = [(0.030, 0.0), (0.062, 0.030), (0.108, 0.092), (0.150, 0.155), (0.186, 0.220), (0.212, 0.290), (0.226, 0.360), (0.224, 0.425), (0.204, 0.490), (0.170, 0.548), (0.132, 0.596), (0.108, 0.640), (0.098, 0.690), (0.096, 0.735), (0.104, 0.775), (0.124, 0.800), (0.133, 0.818), (0.131, 0.834), (0.118, 0.842), (0.104, 0.832), (0.090, 0.790), (0.082, 0.730), (0.0, 0.690)]
            mb.lathe([(q * (1 + 0.006 * math.sin(i * 2.6)), z) for i, (q, z) in enumerate(P)], "TN_Terracotta", seg=28, cap1=False)
            for s in (-1, 1):                                                 # anses
                A = [(0.094, 0.745), (0.150, 0.762), (0.196, 0.730), (0.208, 0.665), (0.196, 0.590), (0.176, 0.535)]
                mb.sweep([(s * x, 0.006 * s, z) for x, z in A], 0.0155, "TN_Terracotta", seg=8)
    cale(mb, (0.4972, 0.484, 1.0726), f)


def kanoun(mb):
    """Kanoun : brasero de terre cuite à bord dentelé, braises sous la cendre, théière émaillée."""
    E = "TN_Metal_Painted"

    def f(mb):
        r = rnd_de("kanoun")
        n = 42
        P = [(0.0, 0.004), (0.118, 0.0), (0.126, 0.010), (0.118, 0.030), (0.098, 0.062), (0.104, 0.086), (0.142, 0.130), (0.174, 0.172), (0.190, 0.205), (0.187, 0.216), (0.174, 0.216), (0.158, 0.186), (0.128, 0.150), (0.0, 0.140)]
        mb.grid([[(q * math.cos(2 * PI * j / n), q * math.sin(2 * PI * j / n), z + (0.0022 * (1 + math.sin(6 * PI * j / n + 0.7)) if 8 <= i <= 10 else 0.0)) for j in range(n + 1)] for i, (q, z) in enumerate(P[:11])], "TN_Terracotta", entier=True)       # bord ondulé au doigt
        mb.grid([[(q * math.cos(2 * PI * j / n), q * math.sin(2 * PI * j / n), z + b * 0.0022 * (1 + math.sin(6 * PI * j / n + 0.7))) for j in range(n + 1)] for q, z, b in ((0.174, 0.216, 1), (0.167, 0.203, 0.5), (0.156, 0.182, 0))], "TN_Charbon", entier=True)      # paroi noircie par le feu
        mb.grid([[(q * math.cos(2 * PI * j / 21), q * math.sin(2 * PI * j / 21), z + (r.uniform(-0.004, 0.005) if 0 < i < 4 and j else 0.0)) for j in range(21)] + [(q, 0.0, z)] for i, (q, z) in enumerate([(0.160, 0.188), (0.146, 0.168), (0.120, 0.154), (0.060, 0.150), (0.0, 0.149)])], "TN_Concrete", entier=True)      # lit de cendre
        for i in range(24):                                                   # morceaux de charbon
            a, q = 2.39996 * i, 0.128 * math.sqrt((i + 0.4) / 24)
            s = r.uniform(0.022, 0.050)
            with mb.at(q * math.cos(a), q * math.sin(a), 0.143 + 0.012 * (1 - q / 0.13), rz=r.uniform(0, 360), rx=r.uniform(-25, 25), ry=r.uniform(-25, 25)):
                tesson(mb, r, s, s * 0.75, s * 0.7, "TN_Charbon" if i % 4 else "TN_Concrete", 7, 0.72, sol=False)
        with mb.at(0.0, 0.0, 0.176, rz=-14):                                   # théière
            mb.lathe([(0.0, 0.002), (0.046, 0.0), (0.056, 0.008), (0.068, 0.028), (0.071, 0.050), (0.064, 0.076), (0.048, 0.098), (0.038, 0.106), (0.041, 0.110), (0.039, 0.114), (0.024, 0.127), (0.010, 0.133), (0.007, 0.138), (0.012, 0.146), (0.010, 0.153), (0.0, 0.156)], E, seg=20, cap0=False, cap1=False)
            bec = [(-0.056, 0.036, 0.018), (-0.074, 0.043, 0.0155), (-0.088, 0.056, 0.0125), (-0.098, 0.074, 0.0105), (-0.107, 0.095, 0.0088), (-0.120, 0.116, 0.0075)]       # bec en col de cygne, rond
            A = []
            for i, (x, z, q) in enumerate(bec):
                (x0, z0, _), (x1, z1, _) = bec[max(0, i - 1)], bec[min(5, i + 1)]
                l = math.hypot(x1 - x0, z1 - z0)
                A.append([(x + q * math.cos(2 * PI * k / 10) * (z1 - z0) / l, -q * math.sin(2 * PI * k / 10), z - q * math.cos(2 * PI * k / 10) * (x1 - x0) / l) for k in range(11)])
            mb.grid(A, E, entier=True)
            mb.sweep([(0.040, 0, 0.098), (0.052, 0, 0.107), (0.067, 0, 0.112), (0.083, 0, 0.111), (0.097, 0, 0.104), (0.105, 0, 0.091), (0.107, 0, 0.075), (0.103, 0, 0.058), (0.094, 0, 0.045), (0.081, 0, 0.037), (0.066, 0, 0.034)], 0.0058, E, seg=8)
    cale(mb, (0.38, 0.38, 0.33), f)


def tongs(mb):
    """Trois paires laissées sur un pas de porte : semelles cambrées, brides en Y ou larges, usées et de travers."""
    B, Bl, Br = "TN_Plastic_Black", "TN_Plastic_Blue", "TN_Plastic_Brown"
    demi = lambda t: 0.030 + 0.0165 * math.sin(PI * min(1, t * 1.05)) ** 0.8 * (0.55 + 0.75 * t) - 0.004 * math.sin(2 * PI * t)

    def semelle(mb, s, m, e):
        L, n = 0.262, 12
        z = lambda t: 0.010 * (1 - t) ** 2 + (0.012 * (t - 0.8) / 0.2 if t > 0.8 else 0)
        rows = [[], [], [], []]
        bord = []
        for i in range(n + 1):
            t = i / n
            q = demi(t) * (math.sin(PI * (0.10 + 0.80 * t)) ** 0.35 if 0 < t < 1 else 0.55)
            c = s * 0.010 * math.sin(PI * t)
            bord.append((q, c, -L / 2 + L * t, z(t)))
        tour = [(c + q, y, h) for q, c, y, h in bord] + [(c - q, y, h) for q, c, y, h in reversed(bord)]
        lo = lambda f, dz: [(x * f, y * (0.5 + f / 2) if f < 1 else y, h + dz) for x, y, h in tour + tour[:1]]
        mb.grid([lo(0.97, 0.0), lo(1.0, e * 0.35), lo(1.0, e * 0.75), lo(0.95, e)][::1], m)
        k = 2 * (n + 1)
        g = [(c - q * 0.95, y * 0.975, h + e) for q, c, y, h in bord]
        d = [(c + q * 0.95, y * 0.975, h + e) for q, c, y, h in bord]
        mb.grid([[a, tuple((u + v) / 2 - (0.0025 if j == 2 else 0) for j, (u, v) in enumerate(zip(a, b))), b] for a, b in zip(g, d)], m)
        return z

    def f(mb):
        for i, (x, y, a, m, b, s, dos) in enumerate(((-0.300, 0.0, 6, B, 0, -1, 0), (-0.185, 0.020, -5, B, 0, 1, 0), (0.010, 0.010, 14, Bl, 1, -1, 0), (0.150, -0.045, -24, Bl, 1, 1, 0), (0.355, 0.050, 52, Br, 1, -1, 0), (0.300, -0.075, 12, Br, 1, 1, 0))):
            with mb.at(x, y, 0, rz=a):
                e = 0.017 if b else 0.021
                semelle(mb, s, m, e)
                if b:                                                         # bride en Y
                    for w in (-1, 1):
                        mb.sweep([(0.004 * s, 0.072, e - 0.002), (0.004 * s + w * 0.006, 0.066, e + 0.016), (w * 0.026, 0.030, e + 0.036), (w * 0.040, -0.010, e + 0.024), (w * 0.0425, -0.030, e - 0.004)], 0.0048, m, seg=6)
                else:                                                         # large bride de cuir
                    mb.grid([[(0.048 * math.cos(t) * k, yy, e - 0.004 + (0.043 + dz) * math.sin(t)) for t in [PI * j / 9 for j in range(10)]] for yy, k, dz in ((-0.012, 1.0, 0.010), (0.022, 1.02, 0.004), (0.060, 0.96, -0.008))], m, thick=0.004)
    cale(mb, (0.8292, 0.3334, 0.0655), f)


def caddie(mb):
    """Caddie de marché : sac de toile qui se tient mal, rabat, poche, châssis de tube plié, roues à moyeu."""
    T, N = "TN_Fabric_Check_Blue", "TN_Plastic_Black"

    def f(mb):
        r = rnd_de("caddie")
        b = _n2(r)
        n = 20
        rows = []
        for i, (z, kx, ky) in enumerate(((0.135, 0.86, 0.84), (0.142, 0.97, 0.95), (0.24, 1.02, 1.04), (0.36, 1.03, 1.07), (0.48, 1.0, 1.0), (0.57, 0.97, 0.92), (0.635, 0.95, 0.84), (0.660, 0.90, 0.78))):
            row = []
            for j in range(n):
                t = 2 * PI * (j + 0.5) / n
                c, s = math.cos(t), math.sin(t)
                q = (abs(c) ** 5 + abs(s) ** 5) ** (-1 / 5)
                g = 0.007 * b(j * 0.5, z * 6) * (0 < i < 7)
                row.append((0.166 * kx * q * c + g * c, 0.112 * ky * q * s + g * s - 0.006 * math.sin(PI * i / 7), z + 0.004 * math.sin(j * 1.3) * (i > 5)))
            rows.append(row + row[:1])
        mb.grid(rows, T)
        mb.raw([p for p in rows[0][:-1]], [tuple(reversed(range(n)))], [N])
        mb.grid([[(-0.163 + 0.326 * j / 8, y, z + 0.005 * math.sin(j * 1.9 + y * 30)) for j in range(9)] for y, z in ((0.105, 0.655), (0.02, 0.683), (-0.07, 0.676), (-0.118, 0.640), (-0.126, 0.560), (-0.128, 0.505))][::-1], T, thick=0.004)
        mb.grid([[(-0.110 + 0.22 * j / 6, -0.128 - 0.012 * math.sin(PI * j / 6) * k, z) for j in range(7)] for z, k in ((0.20, 0.3), (0.28, 1.2), (0.37, 1.0), (0.40, 0.6))], T, thick=0.004)
        for x in (-0.07, 0.07):                                               # sangles du rabat
            mb.box((x - 0.011, -0.137, 0.47), (x + 0.011, -0.128, 0.56), N)
        P = [(-0.15, -0.115, 0.020), (-0.15, -0.105, 0.12), (-0.15, 0.10, 0.125), (-0.15, 0.128, 0.17), (-0.15, 0.135, 0.74), (-0.135, 0.150, 0.88), (-0.125, 0.165, 0.985), (-0.105, 0.169, 1.003), (0.105, 0.169, 1.003), (0.125, 0.165, 0.985), (0.135, 0.150, 0.88), (0.15, 0.135, 0.74), (0.15, 0.128, 0.17), (0.15, 0.10, 0.125), (0.15, -0.105, 0.12), (0.15, -0.115, 0.020)]
        mb.sweep(P, 0.0088, G, seg=8)
        mb.cyl((-0.095, 0.169, 1.003), (0.095, 0.169, 1.003), 0.0150, N, seg=10)
        mb.cyl((-0.212, 0.10, 0.080), (0.212, 0.10, 0.080), 0.0065, G, seg=6)
        for s in (-1, 1):
            mb.sweep([(s * 0.15, 0.10, 0.125), (s * 0.15, 0.10, 0.078)], 0.0088, G, seg=6)
            with mb.at(s * 0.198, 0.10, 0.080, rz=90 * s):
                with mb.at(0, 0, 0, rx=90):
                    mb.lathe([(0.030, -0.011), (0.060, -0.009), (0.063, -0.014), (0.076, -0.012), (0.080, -0.005), (0.080, 0.005), (0.076, 0.012), (0.063, 0.014), (0.060, 0.009), (0.030, 0.011)], "TN_Rubber", seg=20, cap0=False, cap1=False)
                    mb.lathe([(0.0, -0.016), (0.014, -0.016), (0.016, -0.010), (0.031, -0.007), (0.061, -0.0095)], "TN_Plastic_White", seg=14, cap0=False, cap1=False)
                    mb.lathe([(0.061, 0.0095), (0.031, 0.007), (0.016, 0.010), (0.014, 0.016), (0.0, 0.016)], "TN_Plastic_White", seg=14, cap0=False, cap1=False)
    cale(mb, (0.44, 0.33, 1.0156), f)


def lave_linge(mb):
    """Lave-linge abandonné : tôle cabossée, hublot bombé dans son cadre, bac à lessive, boutons, trappe, pieds vissés."""
    W = "TN_Metal_White"

    def f(mb):
        r = rnd_de("lave linge")
        mb.rbox((-0.298, -0.285, 0.022), (0.298, 0.29, 0.840), W, r=0.014, seg=2, plane="XY")
        mb.rbox((-0.300, -0.300, 0.838), (0.300, 0.300, 0.862), W, r=0.010, seg=2, plane="XY")
        for x in (-0.25, 0.25):
            for y in (-0.24, 0.24):
                mb.cyl((x, y, 0.0), (x, y, 0.024), 0.020, "TN_Plastic_Black", seg=8)
        n = 28
        mb.box((-0.290, -0.298, 0.728), (0.290, -0.284, 0.834), "TN_Plastic_White")
        mb.box((-0.278, -0.306, 0.742), (-0.105, -0.297, 0.822), "TN_Plastic_White")      # bac à lessive
        mb.box((-0.235, -0.3085, 0.752), (-0.148, -0.3055, 0.768), "TN_Plastic_Black")
        for x, q in ((0.075, 0.026), (0.205, 0.031)):
            with mb.at(x, -0.297, 0.781, rx=90):
                mb.lathe([(q * 1.18, 0.0), (q * 1.18, 0.003), (q, 0.004), (q * 0.93, 0.021), (q * 0.86, 0.024), (0.0, 0.024)], "TN_Plastic_White", seg=18, cap0=False, cap1=False)
            mb.box((x - 0.0035, -0.330, 0.781 - q * 0.8), (x + 0.0035, -0.318, 0.781 + q * 0.8), "TN_Plastic_Black")
        for i in range(3):
            mb.cyl((0.125 + i * 0.016, -0.297, 0.748), (0.125 + i * 0.016, -0.302, 0.748), 0.005, "TN_Plastic_Black", seg=8)
        with mb.at(0, -0.285, 0.405, rx=90):                                    # hublot
            mb.lathe([(0.214, 0.0), (0.212, 0.010), (0.200, 0.018), (0.190, 0.017), (0.186, 0.026), (0.176, 0.033), (0.152, 0.035), (0.144, 0.030)], "TN_Plastic_White", seg=n, cap0=False, cap1=False)
            mb.lathe([(0.144, 0.030), (0.140, 0.010), (0.132, -0.030)], "TN_Rubber", seg=n, cap0=False, cap1=False)
            mb.lathe([(0.142, 0.022), (0.118, 0.034), (0.070, 0.044), (0.0, 0.047)], "TN_Plastic_Black", seg=n, cap0=False, cap1=False)
        mb.rbox((0.168, -0.326, 0.372), (0.192, -0.312, 0.438), "TN_Plastic_White", r=0.006, seg=2)
        mb.rbox((0.150, -0.292, 0.060), (0.262, -0.284, 0.150), "TN_Plastic_White", r=0.008, seg=2)      # trappe du filtre
        mb.box((-0.29, -0.2865, 0.180), (0.29, -0.2845, 0.1835), "TN_Plastic_Black")
        mb.sweep([(0.18, 0.29, 0.70), (0.19, 0.325, 0.55), (0.14, 0.330, 0.20), (0.02, 0.325, 0.03), (-0.10, 0.31, 0.02)], 0.015, "TN_Rubber", seg=7)       # tuyau
    cale(mb, (0.6, 0.635, 0.84), f)


def cartes(mb):
    """Partie de cartes sur une caisse de bois retournée : planches clouées, cartes cornées, verre de thé, jetons."""
    B = "TN_Wood_Raw"

    def f(mb):
        r = rnd_de("cartes")
        for i in range(4):
            mb.box((-0.26 + r.uniform(0, 0.004), -0.205 + i * 0.1035, 0.415), (0.26 - r.uniform(0, 0.005), -0.205 + i * 0.1035 + 0.099, 0.429 + r.uniform(0, 0.002)), B)
        for s in (-1, 1):
            for i in range(3):                                                # côtés à claire-voie
                z = 0.015 + i * 0.138
                mb.box((-0.25, s * 0.196 - 0.006, z), (0.25, s * 0.196 + 0.006, z + 0.105 + r.uniform(-0.006, 0.006)), B)
                mb.box((s * 0.250 - 0.006, -0.19, z), (s * 0.250 + 0.006, 0.19, z + 0.105 + r.uniform(-0.006, 0.006)), B)
        for x in (-1, 1):
            for y in (-1, 1):
                mb.box((x * 0.227 - 0.016, y * 0.173 - 0.016, 0.0), (x * 0.227 + 0.016, y * 0.173 + 0.016, 0.414), B)
        def carte(x, y, z, a, k, c):
            u0, v0 = (k % 4) / 4 + 0.004, 0.5 * (1 - k // 4) + 0.004
            V = [(-0.0285 + 0.057 * i / 2, -0.0435 + 0.087 * j / 2, c * (abs(i - 1) + abs(j - 1)) * 0.0016) for j in range(3) for i in range(3)]
            q = [(j * 3 + i, j * 3 + i + 1, j * 3 + i + 4, j * 3 + i + 3) for j in range(2) for i in range(2)]
            with mb.at(x, y, z, rz=a):
                mb.image([(V, q, [[(u0 + 0.242 * (n % 3) / 2, v0 + 0.492 * (n // 3) / 2) for n in t] for t in q])], "TN_Scan_cartes")
        for i, (x, y, a) in enumerate(((-0.02, 0.01, 12), (0.03, -0.015, -28), (0.005, 0.045, 65), (-0.065, -0.03, 100), (0.07, 0.035, 8))):
            carte(x, y, 0.4318 + i * 0.0012, a, i, r.uniform(0.2, 1))
        for k, (x, y, a) in enumerate(((-0.17, -0.12, 20), (0.17, 0.115, 200), (0.165, -0.125, 95))):      # mains posées en éventail, dos visible
            for i in range(4):
                carte(x + 0.011 * i * math.cos(math.radians(a)), y + 0.011 * i * math.sin(math.radians(a)), 0.4318 + i * 0.0012, a + i * 9 - 14, 7, r.uniform(0, 1))
        for x, y in ((-0.185, 0.115), (0.075, 0.150)):                         # verres de thé
            with mb.at(x, y, 0.431):
                mb.lathe([(0.0, 0.004), (0.017, 0.0), (0.019, 0.003), (0.0215, 0.052), (0.0195, 0.052), (0.0175, 0.006), (0.0, 0.006)], "TN_Glass", seg=14, cap0=False, cap1=False)
                mb.lathe([(0.0175, 0.007), (0.0188, 0.036), (0.0, 0.036)], "TN_The", seg=12, cap0=False, cap1=False)
    cale(mb, (0.52, 0.41, None), f)


def touret(mb):
    """Touret de câble : joues en planches jointives cerclées, fût en douves, tirants boulonnés, reste de câble."""
    B = "TN_Wood_Raw"

    def f(mb):
        r = rnd_de("touret")
        for z, h in ((0.0, 0.046), (0.624, 0.046)):
            for i in range(7):                                                # planches de la joue, arrondies au bout
                w = 0.90 / 7
                y0, y1 = -0.45 + i * w + 0.0016, -0.45 + (i + 1) * w - 0.0016
                X = lambda y: math.sqrt(max(0.0, 0.45 ** 2 - y * y))
                m = [y0 + (y1 - y0) * k / 4 for k in range(5)]
                e = r.uniform(-0.0015, 0.0015)
                pts = [(X(y), y) for y in m] + [(-X(y), y) for y in reversed(m)]
                q = [p for k, p in enumerate(pts) if math.dist(p, pts[k - 1]) > 0.002]
                mb.prism(q, z + e, z + h + e, B, plane="XY")
        for i in range(16):                                                   # douves
            a = 2 * PI * i / 16
            with mb.at(0.192 * math.cos(a), 0.192 * math.sin(a), 0, rz=math.degrees(a)):
                mb.box((-0.009, -0.0362, 0.044), (0.009 + r.uniform(0, 0.003), 0.0362, 0.627), B)
        for i in range(3):
            a = 2 * PI * i / 3 + 0.5
            x, y = 0.145 * math.cos(a), 0.145 * math.sin(a)
            mb.cyl((x, y, 0.668), (x, y, 0.6725), 0.024, "TN_Metal_Galva", seg=12)
            mb.cyl((x, y, 0.6725), (x, y, 0.682), 0.0115, "TN_Metal_Galva", seg=6, smooth=False)
        with mb.at(0, 0, 0.6705):
            mb.lathe([(0.052, 0.0), (0.052, 0.003), (0.036, 0.003), (0.034, -0.02)], "TN_Metal_Galva", seg=16, cap0=False, cap1=False)
            mb.lathe([(0.035, 0.0008), (0.0, 0.0008)], "TN_Plastic_Black", seg=12, cap0=False, cap1=False)
        P = [(0.214 * math.cos(0.42 * i), 0.214 * math.sin(0.42 * i), 0.062 + 0.0021 * i) for i in range(46)]
        mb.sweep(P + [(0.24, 0.12, 0.13), (0.31, 0.19, 0.062), (0.36, 0.20, 0.058)], 0.0145, "TN_Plastic_Black", seg=6)
    cale(mb, (0.9, 0.9, 0.67), f)
