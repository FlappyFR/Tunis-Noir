"""Plantes de La Goulette : palmiers au tronc chaulé, bougainvillées, agaves, figuiers de Barbarie, ficus, oliviers, pots.

Les feuilles sont des cartes découpées dans de vraies planches de feuilles (CC0). Collision : le tronc seul.
"""
import math

from mathutils import Vector

from .aides import FEUILLES, _base, boule, carte, feuillage, pot, rameaux, rnd_de, tronc
from .neuf import Atelier, teintes

PI = math.pi
LAMES = [q for q in FEUILLES["Leaf_Blade"] if q[3] - q[1] > 0.6]


def _lames(items, r, p, d, h, w):
    uv = r.choice(LAMES)
    items.append((carte(p, _base(r, d), d, w, h), uv))


def palme(mb, r, base, az, elev, L, courbe, mat="TN_Leaf_Blade", n=9, larg=0.42, brise=False, k=6):
    """Palme pennée : une vraie palme photographiée sur une nappe arquée, pliée en V sur la nervure."""
    sec = "Dry" in mat
    ch, sh = math.cos(az), math.sin(az)
    lat = Vector((-sh, ch, 0))
    W = L * 0.36 * (larg / 0.42) ** 0.5
    p = Vector(base)
    A, B, C = [], [], []
    vrille = r.uniform(-0.5, 0.5)
    for i in range(k + 1):
        t = i / k
        a = elev - courbe * t * (1.0 if not brise or i < 3 else 1.9)
        d = Vector((ch * math.cos(a), sh * math.cos(a), math.sin(a)))
        up = d.cross(lat) * -1.0
        if up.z < 0 and abs(a) < 1.5:
            up = -up
        l = (lat * math.cos(vrille * t) + up * math.sin(vrille * t)).normalized()
        u = d.cross(l)
        u = u if u.dot(up) > 0 else -u
        v = 0.30 if not sec else -0.25                                    # folioles relevées en V ; sèches : elles pendent
        A.append(tuple(p - l * W / 2 + u * W * v * 0.5))
        B.append(tuple(p))
        C.append(tuple(p + l * W / 2 + u * W * v * 0.5))
        p = p + d * L / k
    q = 0 if sec else r.choice((1, 2))
    mb.nappes([([A, B, C], (0.0, q / 3 + 0.004, 1.0, (q + 1) / 3 - 0.004), False, r.uniform(0.25, 0.75))], "TN_Ram_Palme")


def ecailles(mb, r, h0, h1, axe, rayon, ecorce="TN_Palm_Bark", chaux=0.0):
    """Restes de palmes coupées, en spirale : le tronc en « écailles » du palmier dattier."""
    z, i = h0, 0
    while z < h1:
        t = z / max(0.01, h1)
        a = i * 2.39996
        cx, cy, R = axe(z)[0], axe(z)[1], rayon(z)
        a += r.uniform(-0.16, 0.16)
        s = r.uniform(0.70, 1.12)
        w, H, e = 0.142 * s * R / 0.21, 0.175 * r.uniform(0.8, 1.15), 0.034 * r.uniform(0.6, 1.35) + 0.030 * max(0.0, t - 0.75) * 4
        b1, b2, pen = r.uniform(-0.022, 0.014), r.uniform(-0.022, 0.014), r.uniform(-0.018, 0.018)      # moignon coupé à la hache : jamais droit, jamais pareil
        mat = "TN_Palm_Chaux" if z + r.uniform(-0.07, 0.07) < chaux else ecorce      # la chaux s'arrête où le pinceau s'est arrêté
        c, q = math.cos(a), math.sin(a)
        P = lambda x, y, zz: (cx + c * y - q * x, cy + q * y + c * x, z + zz)
        # moignon de palme : large et collé au tronc en bas, ventru, lèvre cassée en biais qui recouvre le pied du suivant
        def C(x, y, zz):                                                   # x suit la rondeur du tronc : rien ne flotte
            q_ = x / R
            return P(y * math.sin(q_), y * math.cos(q_), zz)
        U = [-1, -0.62, 0, 0.62, 1] if z < 2.2 else [-1, 0, 1]            # plus fin à hauteur d'yeux ; les joues reviennent toujours au tronc : pas de trou
        B = [math.sqrt(1 - 0.96 * u * u) - 0.2 * abs(u) for u in U]
        mb.grid([[C(w * u, R * 0.96 + 0.012 * k, -0.04) for u, k in zip(U, B)],
                 [C(w * 0.92 * u + pen * 0.4, R * 0.97 + (e * 0.62 + 0.03 * R) * k, H * 0.45) for u, k in zip(U, B)],
                 [C(w * 0.66 * u + pen, R * 0.97 + (e + 0.03 * R) * k, H * (0.80 + 0.20 * k) + (b1 if u < 0 else b2) * abs(u)) for u, k in zip(U, B)],
                 [C(w * 0.60 * u + pen, R * 0.955, H * (0.84 + 0.20 * k) + (b1 if u < 0 else b2) * abs(u)) for u, k in zip(U, B)]], mat, lod_max=0)
        z += 0.0235 * (R / 0.2) ** -0.5 * max(1.0, h1 / 5.5)
        i += 1


def palmier(mb, h=5.0, r0=0.21, n=44, L=2.6, nom="p", chaux=True, sec=9, ecorce="TN_Palm_Bark", penche=0.0, tete=True):
    r = rnd_de(nom)
    k = 6
    ax = [(penche * (i / k) ** 1.6 + 0.04 * math.sin(i * 2.1), 0.03 * math.sin(i * 1.3), h * i / k) for i in range(k + 1)]
    ax[0] = (0, 0, -0.05)
    mb.sweep(ax, r0 * 1.12, ecorce, seg=10, r_end=r0 * 0.92)
    mb.lathe([(r0 * 1.42, -0.04), (r0 * 1.36, 0.03), (r0 * 1.22, 0.11), (r0 * 1.08, 0.24)], "TN_Palm_Chaux" if chaux else ecorce, seg=12, cap0=False, cap1=False)      # le pied s'évase
    zc = min(1.3, h * 0.3) if chaux else 0.10

    def axe(z):
        q = max(0.0, min(k - 1e-6, z / h * k))
        a, b = ax[int(q)], ax[int(q) + 1]
        return tuple(a[j] + (b[j] - a[j]) * (q - int(q)) for j in range(3))
    if chaux:                                                                   # base peinte en blanc, comme sur l'avenue
        mb.sweep([(0, 0, 0), axe(zc * 0.5), axe(zc - 0.05)], r0 * (1.13 if mb.lod == 0 else 1.17), "TN_Palm_Chaux", seg=10, r_end=r0 * (1.10 if mb.lod == 0 else 1.14))
    ecailles(mb, r, 0.12 if chaux else zc, h - 0.05, axe, lambda z: r0 * (1.12 - 0.20 * z / h), ecorce, zc if chaux else 0.0)
    c = ax[-1]
    if not tete:                                                                # palmier mort, étêté
        mb.lathe([(r0 * 0.84, h - 0.02), (r0 * 0.9, h + 0.05), (r0 * 0.4, h + 0.12), (0.0, h + 0.06)], ecorce, seg=10, cap0=False)
        for i in range(7):
            a = 2 * PI * i / 7 + r.uniform(-0.2, 0.2)
            rr = r0 * 0.8
            mb.beam((c[0] + rr * math.cos(a), c[1] + rr * math.sin(a), h - 0.15), (c[0] + rr * 1.8 * math.cos(a), c[1] + rr * 1.8 * math.sin(a), h + 0.12), 0.07, 0.03, ecorce)
        return
    mb.dome((c[0], c[1], h - 0.10), r0 * 1.3, ecorce, normal=(0, 0, 1), h=0.45, seg=10, steps=3)
    for i in range(n):
        t = i / max(1, n - 1)
        az = i * 2.39996 + r.uniform(-0.15, 0.15)
        elev = 1.42 - 1.55 * t ** 0.9 + r.uniform(-0.08, 0.08)
        palme(mb, r, (c[0] + 0.10 * math.cos(az), c[1] + 0.10 * math.sin(az), h + 0.20 - 0.28 * t), az, elev, L * r.uniform(0.88, 1.06) * (0.72 + 0.28 * min(1, t * 2.5)), 0.95 + 0.55 * t)
    for i in range(sec):                                                        # palmes sèches qui pendent sous la couronne
        az = i * 2.39996 + r.uniform(-0.3, 0.3)
        palme(mb, r, (c[0] + 0.15 * math.cos(az), c[1] + 0.15 * math.sin(az), h - 0.12), az, -0.55 - 0.3 * r.random(), L * r.uniform(0.55, 0.75), 0.80, "TN_Leaf_Dry_Palm")


def eventail(mb, r, base, az, elev, q, L, mat="TN_Leaf_Blade", n=11):
    """Feuille en éventail (washingtonia, palmier nain) : une vraie feuille photographiée, pétiole compris, légèrement en cuvette."""
    sec = "Dry" in mat
    d = Vector((math.cos(az) * math.cos(elev), math.sin(az) * math.cos(elev), math.sin(elev)))
    lat = Vector((-math.sin(az), math.cos(az), 0))
    up = lat.cross(d).normalized()
    if up.z < 0:
        up = -up
    S = (q + L * 1.08)                                                          # la case contient le pétiole (36 %) et la feuille
    tw = r.uniform(-0.5, 0.5)
    l = (lat * math.cos(tw) + up * math.sin(tw)).normalized()
    u = l.cross(d)
    u = u if u.dot(up) > 0 else -u
    R = []
    b = Vector(base)
    for t, creux, tombe in ((0.0, 0.0, 0.0), (0.34, 0.0, 0.0), (0.68, 0.10, 0.03), (1.0, 0.04, 0.16 if not sec else 0.35)):
        m = b + d * S * t - Vector((0, 0, tombe * S))
        W = S * 0.98
        R.append([tuple(m - l * W / 2 + u * creux * S), tuple(m), tuple(m + l * W / 2 + u * creux * S)])
    c = (0.0, 0.0) if sec else r.choice(((0.5, 0.0), (0.0, 0.5), (0.5, 0.5)))
    mb.nappes([(R, (c[0], c[1], c[0] + 0.5, c[1] + 0.5), False, r.uniform(0.25, 0.75))], "TN_Ram_Eventail")


def washingtonia(mb, h=7.0, nom="w", jupe=True):
    r = rnd_de(nom)
    mb.sweep([(0, 0, -0.05), (0.03, 0, h * 0.3), (0.0, 0.04, h * 0.65), (0.05, 0.02, h)], 0.24, "TN_Palm_Trunk", seg=10, r_end=0.13)
    mb.sweep([(0, 0, 0), (0.02, 0, 1.3)], 0.25, "TN_Paint_White", seg=10, r_end=0.215)
    for i in range(38):
        az = i * 2.39996
        eventail(mb, r, (0.05, 0.02, h), az, 1.35 - 1.70 * i / 37, 1.05 * r.uniform(0.8, 1.1), 1.0)
    if jupe:
        for i in range(30):
            az = i * 2.39996
            eventail(mb, r, (0.05, 0.02, h - 0.1 - 0.035 * i), az, -0.95 - 0.014 * i, 0.50, 0.75, "TN_Leaf_Dry_Palm", n=7)


def palmier_nain(mb, nom="n"):
    r = rnd_de(nom)
    for i in range(26):
        az = i * 2.39996
        eventail(mb, r, (0.06 * math.cos(az), 0.06 * math.sin(az), 0.05), az, 1.35 - 1.05 * i / 25, r.uniform(0.35, 0.6), 0.42, n=9)
    for i in range(3):
        a = i * 2.1
        mb.sweep([(0, 0, 0), (0.12 * math.cos(a), 0.12 * math.sin(a), 0.22)], 0.07, "TN_Palm_Bark", seg=6, r_end=0.05)


def cycas(mb, nom="cy"):
    r = rnd_de(nom)
    mb.lathe([(0.14, 0), (0.17, 0.12), (0.15, 0.32), (0.05, 0.40), (0.0, 0.41)], "TN_Palm_Bark", seg=9)
    for i in range(34):
        palme(mb, r, (0, 0, 0.36), i * 2.39996, 1.25 - 1.0 * i / 33, 0.95, 1.1, larg=0.55, k=4)


def arbre(mb, nom, h, houppe, feuille, rep, n, taille, r0=0.13, branches=4, ecorce="TN_Bark", chaux=True, fleurs=None, pend=0.0, tordu=0.12):
    """Arbre à houppe : tronc, maîtresses branches, cartes de feuillage en coque."""
    r = rnd_de(nom)
    rx, ry, rz = houppe
    zt = h - rz * 1.5
    tr = [(0, 0, -0.05)] + [(r.uniform(-1, 1) * tordu * i / 3, r.uniform(-1, 1) * tordu * i / 3, zt * i / 3) for i in (1, 2, 3)]
    tronc(mb, tr, r0 * 1.15, r0 * 0.75, ecorce, seg=8)
    if chaux:
        x, y, z = tr[1]
        k = min(1.0, 1.1 / max(0.1, z))
        mb.sweep([(0, 0, 0), (x * k, y * k, z * k)], r0 * 1.22, "TN_Paint_White", seg=8, r_end=r0 * 1.10)
    c = (tr[-1][0], tr[-1][1], h - rz)
    bouts = []
    for i in range(branches):
        a = 2 * PI * i / branches + r.uniform(-0.4, 0.4)
        e = r.uniform(0.60, 0.74)
        b = (c[0] + rx * e * math.cos(a), c[1] + ry * e * math.sin(a), c[2] + r.uniform(-0.62, 0.30) * rz)
        bouts.append(b)
        a += PI / branches + r.uniform(-0.3, 0.3)                               # touffe haute, entre deux branches
        bouts.append((c[0] + rx * 0.40 * math.cos(a), c[1] + ry * 0.40 * math.sin(a), c[2] + r.uniform(0.20, 0.55) * rz))
        m = tuple((tr[-1][j] + b[j]) / 2 + (0.0, 0.0, 0.12)[j] for j in range(3))
        tronc(mb, [tr[-1], m, b], r0 * 0.55, r0 * 0.15, ecorce, seg=5)
    p, d = boule(r, (c[0], c[1], c[2] + 0.18 * rz), rx * 0.45, ry * 0.45, rz * 0.55, n // 6, 0.6)
    for b in bouts:                                                             # une touffe par branche : houppe irrégulière
        s = r.uniform(0.36, 0.54)
        q, e = boule(r, b, rx * s, ry * s, rz * s * 1.05, (n - n // 6) // len(bouts), 0.8)
        p += q
        d += e
    rameaux(mb, feuille, p, d, taille, r, rep, centre=(c[0], c[1], c[2] - 0.35 * rz), pend=pend)
    if fleurs:
        k = r.sample(range(len(p)), fleurs[3])
        feuillage(mb, fleurs[0], [tuple(Vector(p[i]) + Vector(d[i]).normalized() * taille * 0.22) for i in k], fleurs[1], r, FEUILLES[fleurs[2]], [d[i] for i in k])


def taille_boule(mb, nom="ficus", h=2.6, R=0.75, carre=False):
    """Ficus taillé (boule ou cube) des trottoirs."""
    r = rnd_de(nom)
    z = h - R
    tronc(mb, [(0, 0, -0.03), (0.02, 0, z * 0.5), (0, 0, z)], 0.07, 0.05, "TN_Bark", seg=7)
    mb.sweep([(0, 0, 0), (0.01, 0, 0.8)], 0.078, "TN_Paint_White", seg=7, r_end=0.072)
    p, d = [], []
    for i in range(420):
        if carre:
            f = r.randrange(6)
            q = [r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-1, 1)]
            q[f // 2] = 1 if f % 2 else -1
            v = Vector((0, 0, 0))
            v[f // 2] = q[f // 2]
        else:
            zz = 1 - 2 * (i + 0.5) / 420
            a = i * 2.39996
            s = math.sqrt(1 - zz * zz)
            q = [s * math.cos(a), s * math.sin(a), zz]
            v = Vector(q)
        p.append((q[0] * R * 0.86, q[1] * R * 0.86, z + q[2] * R * 0.86))
        d.append(tuple(v))
    rameaux(mb, "TN_Ram_Haie", p, d, 0.36, r, 1.5, 0.45, centre=(0, 0, z))
    if carre:
        mb.box((-R * 0.72, -R * 0.72, z - R * 0.72), (R * 0.72, R * 0.72, z + R * 0.72), "TN_Leaf_Core")
    else:
        mb.dome((0, 0, z), R * 0.74, "TN_Leaf_Core", normal=(0, 0, 1), seg=10, steps=3)
        mb.dome((0, 0, z), R * 0.74, "TN_Leaf_Core", normal=(0, 0, -1), seg=10, steps=3)


def bougainvillee(mb, nom, W=2.4, h=2.6, prof=0.45, fleur="TN_Petal_Pink", mur=True, treille=False):
    """Bougainvillée contre un mur (pivot au pied), retombante ou sur treille."""
    r = rnd_de(nom)
    pts, d, pf, df = [], [], [], []
    k = 1.0 if h < 3.5 else 1.45
    if treille:                                                                 # nappe à poser sur la treille (pivot au centre)
        for i in range(330):
            x, y = r.uniform(-W / 2, W / 2), r.uniform(-1.2, 1.2)
            z = 0.12 + 0.16 * math.sin(x * 2.1) * math.cos(y * 2.6) + r.uniform(-0.1, 0.08)
            (pts if i % 2 else pf).append((x, y, z))
            (d if i % 2 else df).append((r.uniform(-1, 1), r.uniform(-1, 1), 0.7))
        for i in range(36):                                                     # retombées sur les bords
            x = r.uniform(-W / 2, W / 2)
            for j in range(3):
                (pts if (i + j) % 2 else pf).append((x, -1.2 - 0.05 * j, 0.05 - 0.22 * j))
                (d if (i + j) % 2 else df).append((r.uniform(-.4, .4), -0.6, -0.8))
    else:
        for i in range(3):
            x = (i - 1) * 0.14
            tronc(mb, [(x * 0.3, -0.06, -0.03), (x, -0.09, h * 0.25), (x * 3.0, -0.08, h * 0.55), (x * 4.2, -0.08, h * 0.8)], 0.035, 0.012, "TN_Bark", seg=5)
        for i in range(430):
            u, v = r.uniform(-1, 1), r.random() ** 0.6
            l = W / 2 * (0.35 + 0.65 * v) * (1 if v < 0.85 else 0.9)
            x, z = u * l, h * (0.22 + 0.78 * v)
            y = -r.uniform(0.05, prof) * (0.4 + 0.6 * math.cos(u * 1.4)) * (0.5 + 0.5 * v)
            (pts if i % 5 < 2 else pf).append((x, y, z))
            (d if i % 5 < 2 else df).append((u * 0.7 + r.uniform(-.4, .4), -0.9, r.uniform(-0.7, 0.6)))
    rameaux(mb, "TN_Ram_Bougainville_Vert", pts, d, 0.52 * k, r, 1.5, 0.6)
    rameaux(mb, {"TN_Petal_Pink": "TN_Ram_Bougainville"}.get(fleur, fleur), pf, df, 0.50 * k, r, 1.5, 0.6)


def vigne(mb, nom="vigne", W=2.4, h=2.4, nappe=False):
    r = rnd_de(nom)
    pts, d = [], []
    for i in range(290):
        if nappe:
            pts.append((r.uniform(-W / 2, W / 2), r.uniform(-1.2, 1.2), r.uniform(-0.05, 0.12)))
            d.append((r.uniform(-1, 1), r.uniform(-1, 1), 0.35))
        else:
            v = r.random()
            pts.append((r.uniform(-1, 1) * W / 2 * (0.3 + 0.7 * v), -r.uniform(0.02, 0.16), h * (0.12 + 0.86 * v)))
            d.append((r.uniform(-.7, .7), -0.7, r.uniform(-1.0, 0.4)))
    if not nappe:
        tronc(mb, [(0, -0.05, -0.03), (0.08, -0.06, h * 0.4), (-0.1, -0.05, h * 0.8)], 0.03, 0.012, "TN_Bark", seg=5)
        tronc(mb, [(0.05, -0.05, h * 0.3), (0.5, -0.06, h * 0.55), (0.9, -0.05, h * 0.85)], 0.018, 0.008, "TN_Bark", seg=4)
    rameaux(mb, "TN_Ram_Vigne", pts, d, 0.46, r, 1.0, 0.6, pend=0.6)


def agave(mb, nom="agave", R=0.75, mat="TN_Agave", hampe=False, n=20):
    """Agave : feuilles épaisses en rosette ; hampe fleurie en option."""
    r = rnd_de(nom)
    for i in range(n):
        az = i * 2.39996
        t = i / n
        L = R * (1.0 - 0.35 * t) * r.uniform(0.9, 1.1)
        e0 = 0.35 + 1.05 * t
        rows = []
        p = Vector((0.04 * math.cos(az), 0.04 * math.sin(az), 0.06 + 0.12 * t))
        lat = Vector((-math.sin(az), math.cos(az), 0))
        for j in range(5):
            u = j / 4
            a = e0 - 0.35 * u + 0.25 * u * u * (1 - t)
            dirv = Vector((math.cos(az) * math.cos(a), math.sin(az) * math.cos(a), math.sin(a)))
            nv = dirv.cross(lat)
            w = 0.085 * R / 0.75 * (0.75 + 1.4 * u) * (1 - u) ** 0.75 + 0.002
            rows.append([tuple(p - lat * w + nv * w * 0.35 * -1), tuple(p), tuple(p + lat * w - nv * w * 0.35)])
            p = p + dirv * L / 4
        mb.grid(rows, mat, thick=0.014)
    if hampe:
        mb.sweep([(0, 0, 0.1), (0.03, 0, 1.6), (0.0, 0.04, 3.4)], 0.05, "TN_Bark", seg=6, r_end=0.02)
        for i in range(10):
            a, z = i * 2.4, 2.1 + 0.13 * i
            l = 0.45 * (1 - 0.6 * i / 10)
            e = (l * math.cos(a), l * math.sin(a), z + 0.12)
            mb.sweep([(0.01, 0.02, z), e], 0.012, "TN_Bark", seg=4, r_end=0.006)
            q = 0.10 * (1 - 0.05 * i)                                       # bouquet de petites fleurs dressées, posé à plat au bout du rameau
            rameaux(mb, "TN_Ram_Mimosa", [(e[0] + q * 0.45 * math.cos(b), e[1] + q * 0.45 * math.sin(b), e[2]) for b in (a, a + 2.1, a + 4.2)], [(0.5 * math.cos(b), 0.5 * math.sin(b), 1) for b in (a, a + 2.1, a + 4.2)], 0.19 * (1 - 0.05 * i), r, 1.0, 0.25, rangs=2)


def figuier(mb, nom="figuier", h=1.8, n=32):
    """Figuier de Barbarie : raquettes, fruits orange."""
    r = rnd_de(nom)
    tetes = [(Vector((0.18 * math.cos(a), 0.18 * math.sin(a), 0.0)), Vector((0.25 * math.cos(a), 0.25 * math.sin(a), 1)).normalized(), a) for a in (0.3, 1.5, 2.7, 4.0, 5.2)]
    fait = 0
    while tetes and fait < n:
        p, d, a = tetes.pop(0)
        s = 0.40 * r.uniform(0.85, 1.15) * h / 1.8
        larg = Vector((-math.sin(a), math.cos(a), 0))
        nv = d.cross(larg).normalized()
        c = p + d * s * 0.5
        k = 10
        for cote in (-1, 1):
            bord = [c + d * (s * 0.5 * math.cos(2 * PI * i / k)) + larg * (s * 0.33 * math.sin(2 * PI * i / k) * (1 + 0.18 * math.cos(2 * PI * i / k))) for i in range(k + 1)]
            mil = [c + (b - c) * 0.6 + nv * cote * 0.032 for b in bord]
            fin = [c + nv * cote * 0.040 for _ in bord]
            rows = [bord, mil]
            mb.grid(rows if cote > 0 else rows[::-1], "TN_Cactus")
            cv = [tuple(q) for q in mil[:-1]]
            mb.raw(cv, [tuple(range(k)) if cote > 0 else tuple(range(k - 1, -1, -1))], ["TN_Cactus"])
        fait += 1
        haut = p + d * s * 0.94
        if haut.z < h * 0.85:
            for _ in range(r.choice((1, 2, 2))):
                aa = a + r.uniform(-0.9, 0.9)
                dd = (d + larg * r.uniform(-0.75, 0.75) + Vector((math.cos(aa), math.sin(aa), 0)) * r.uniform(-0.35, 0.35)).normalized()
                if dd.z > 0.2:
                    tetes.append((haut + larg * r.uniform(-0.10, 0.10) * s, dd, aa))
        else:
            for i in (-1, 0, 1):
                q = haut + larg * i * 0.06 + d * 0.01
                mb.dome(tuple(q), 0.026, "TN_Food_Orange", normal=tuple(d), h=0.06, seg=6, steps=2)


def touffe(mb, nom, mat, uv, n, taille, R, base=0.0, pend=0.0, mat2=None, uv2=None, t2=0.1, h=None):
    r = rnd_de(nom)
    p = [(r.uniform(-R, R) * 0.6, r.uniform(-R, R) * 0.6, base) for _ in range(n)]
    d = [(q[0] / R + r.uniform(-.4, .4), q[1] / R + r.uniform(-.4, .4), 1.1) for q in p]
    feuillage(mb, mat, p, taille, r, FEUILLES[uv], d, pend)
    if mat2:
        z = base + (h or taille * 0.8)
        p = [(r.uniform(-R, R), r.uniform(-R, R), z + r.uniform(-0.3, 0.12) * taille) for _ in range(max(6, n // 2))]
        feuillage(mb, mat2, p, t2, r, FEUILLES[uv2], [(r.uniform(-.7, .7), r.uniform(-.7, .7), 0.8) for _ in p])


def en_pot(mb, kind):
    """Plantes en pot des seuils et des balcons."""
    r = rnd_de("pot" + kind)
    if kind == "Geranium":
        pot(mb, 0.16, 0.26)
        touffe(mb, kind, "TN_Leaf_Vine", "Leaf_Vine", 64, 0.17, 0.15, 0.22, mat2="TN_Petal_Red", uv2="Leaf_Oval", t2=0.08, h=0.18)
    elif kind == "Basilic":
        mb.lathe([(0.11, 0), (0.115, 0.22), (0.12, 0.23), (0.105, 0.23), (0.10, 0.19)], "TN_Metal_Galva", seg=12, cap1=False)
        mb.lathe([(0.10, 0.19), (0.0, 0.20)], "TN_Soil", seg=10, cap0=False, cap1=False)
        p, d = boule(r, (0, 0, 0.36), 0.16, 0.16, 0.14, 130, 0.4)
        rameaux(mb, "TN_Ram_Haie", p, d, 0.15, r, 1.5, centre=(0, 0, 0.30))
    elif kind == "Jasmin":
        pot(mb, 0.20, 0.32, "TN_Tile_Deco")
        for s in (-1, 1):
            mb.beam((s * 0.14, 0, 0.28), (s * 0.2, 0, 1.5), 0.018, 0.018, "TN_Wood")
        for z in (0.6, 0.95, 1.3):
            mb.beam((-0.2, 0, z), (0.2, 0, z), 0.012, 0.012, "TN_Wood")
        p = [(r.uniform(-0.26, 0.26), r.uniform(-0.1, 0.1), r.uniform(0.35, 1.6)) for _ in range(190)]
        rameaux(mb, "TN_Ram_Haie", p, [(q[0] * 2, 1 if q[1] > 0 else -1, 0.2) for q in p], 0.26, r, 1.5)
        p = [(r.uniform(-0.28, 0.28), r.choice((-1, 1)) * r.uniform(0.08, 0.15), r.uniform(0.5, 1.6)) for _ in range(34)]
        feuillage(mb, "TN_Petal_White", p, 0.05, r, FEUILLES["Flower"])
    elif kind == "Cactus":
        pot(mb, 0.15, 0.22, "TN_Paint_Blue")
        for x, y, h, q in ((0, 0, 0.55, 0.055), (0.07, 0.03, 0.34, 0.045), (-0.06, 0.04, 0.26, 0.04)):
            with mb.at(x, y, 0.18):
                mb.lathe([(q * 0.85, 0), (q, h * 0.4), (q * 0.95, h * 0.85), (q * 0.6, h * 0.97), (0, h)], "TN_Cactus", seg=9, cap0=False)
    elif kind == "Aloes":
        pot(mb, 0.18, 0.24)
        with mb.at(0, 0, 0.18):
            agave(mb, "aloes", 0.36, n=13)
    elif kind == "Palmier":
        pot(mb, 0.24, 0.36, "TN_Terracotta")
        for i in range(20):
            palme(mb, r, (0, 0, 0.33), i * 2.39996, 1.40 - 0.75 * i / 19, 1.15, 1.0, larg=0.6, k=4)
    elif kind == "Olivier":
        pot(mb, 0.26, 0.42, "TN_Terracotta")
        tronc(mb, [(0, 0, 0.36), (0.03, 0.01, 0.8), (0, 0, 1.15)], 0.035, 0.02, "TN_Bark", seg=6)
        p, d = boule(r, (0, 0, 1.45), 0.36, 0.36, 0.34, 220, 0.4)
        rameaux(mb, "TN_Ram_Olivier", p, d, 0.26, r, 1.5, centre=(0, 0, 1.35))
    elif kind == "Bidon":                                                       # bidon récupéré, bougainvillée jeune
        mb.box((-0.12, -0.12, 0), (0.12, 0.12, 0.34), "TN_Metal_Yellow")
        mb.box((-0.105, -0.105, 0.34), (0.105, 0.105, 0.345), "TN_Soil")
        p, d = boule(r, (0, 0, 0.62), 0.29, 0.29, 0.29, 150, 0.3)
        rameaux(mb, "TN_Ram_Bougainville_Vert", p[:60], d[:60], 0.28, r, 1.5, centre=(0, 0, 0.5))
        rameaux(mb, "TN_Ram_Bougainville", p[60:], d[60:], 0.26, r, 1.5, centre=(0, 0, 0.5))
    elif kind == "Suspendu":
        with mb.at(0, 0, -0.55):
            pot(mb, 0.13, 0.17, "TN_Terracotta")
            for i in range(3):
                a = 2 * PI * i / 3
                mb.beam((0.13 * math.cos(a), 0.13 * math.sin(a), 0.15), (0, 0, 0.55), 0.004, 0.004, "TN_Rope")
        p = [(0.16 * math.cos(i * 2.4), 0.16 * math.sin(i * 2.4), -0.40 - 0.02 * (i % 14)) for i in range(44)]
        feuillage(mb, "TN_Leaf_Vine", p, 0.15, r, FEUILLES["Leaf_Vine"], [(q[0] * 4, q[1] * 4, -0.5) for q in p])
    elif kind == "Jardiniere":
        mb.box((-0.4, -0.10, 0), (0.4, 0.10, 0.18), "TN_Terracotta")
        mb.box((-0.38, -0.085, 0.18), (0.38, 0.085, 0.183), "TN_Soil")
        for i in range(4):
            with mb.at(-0.3 + 0.2 * i, 0, 0.16):
                touffe(mb, f"jard{i}", "TN_Leaf_Vine", "Leaf_Vine", 34, 0.16, 0.10, mat2=("TN_Petal_Red", "TN_Petal_Pink", "TN_Petal_White")[i % 3], uv2="Leaf_Oval" if i % 3 < 2 else "Flower", t2=0.07, h=0.16)


def haie(mb, nom, mat="TN_Ram_Haie", fleur=None, W=2.0, h=1.2, e=0.5):
    r = rnd_de(nom)
    p, d = [], []
    for i in range(255):
        f = r.random()
        x = r.uniform(0.02, W - 0.02)
        if f < 0.36:
            q, v = (x, -e / 2 * r.uniform(0.75, 1), 0.05 + (h - 0.05) * r.random() ** 1.35), (0, -1, 0.35)
        elif f < 0.72:
            q, v = (x, e / 2 * r.uniform(0.75, 1), 0.05 + (h - 0.05) * r.random() ** 1.35), (0, 1, 0.35)
        else:
            q, v = (x, r.uniform(-e / 2, e / 2), h * r.uniform(0.92, 1.0)), (0, 0, 1)
        p.append(q)
        d.append(tuple(c + r.uniform(-.5, .5) for c in v))
    rameaux(mb, mat, p, d, 0.42, r, 1.5, 0.45, centre=(W / 2, 0, h * 0.4))
    if fleur:
        k = [i for i in range(len(p)) if i % 4 == 0]
        feuillage(mb, fleur, [tuple(Vector(p[i]) + Vector(d[i]).normalized() * 0.08) for i in k], 0.16, r, FEUILLES["Leaf_Oval"], [d[i] for i in k])
    mb.box((0.04, -e * 0.30, 0.0), (W - 0.04, e * 0.30, h * 0.86), "TN_Leaf_Core")


def herbes(mb, kind):
    r = rnd_de(kind)
    if kind == "Trottoir":
        for i in range(5):
            x = -0.45 + 0.22 * i
            p = [(x + r.uniform(-0.05, 0.05), r.uniform(-0.02, 0.02), 0) for _ in range(22)]
            feuillage(mb, "TN_Leaf_Grass", p, 0.20, r, FEUILLES["Leaf_Grass"], [(r.uniform(-.6, .6), r.uniform(-.6, .6), 1) for _ in p])
    elif kind == "Touffe":
        p = [(r.uniform(-0.12, 0.12), r.uniform(-0.12, 0.12), 0) for _ in range(90)]
        feuillage(mb, "TN_Leaf_Grass", p, 0.45, r, FEUILLES["Leaf_Grass"], [(q[0] * 4, q[1] * 4, 1) for q in p])
    elif kind == "Seche":
        p = [(r.uniform(-0.2, 0.2), r.uniform(-0.2, 0.2), 0) for _ in range(70)]
        feuillage(mb, "TN_Leaf_Dry", p, 0.40, r, FEUILLES["Leaf_Dry"], [(q[0] * 3, q[1] * 3, 0.8) for q in p])
    elif kind == "Roseaux":
        for i in range(26):
            x, y, h = r.uniform(-0.5, 0.5), r.uniform(-0.17, 0.17), r.uniform(1.3, 2.4)
            mb.sweep([(x, y, 0), (x + r.uniform(-.1, .1), y, h)], 0.010, "TN_Reed", seg=4, r_end=0.005)
            p = [(x, y, h * k) for k in (0.22, 0.36, 0.50, 0.62, 0.74, 0.86, 0.95)]
            feuillage(mb, "TN_Leaf_Blade", p, 0.55, r, LAMES, [(r.uniform(-1, 1), r.uniform(-.6, .6), 0.7) for _ in p], pend=0.15)
    elif kind == "Griffes":                                                     # griffes de sorcière, bord de plage
        p = [(r.uniform(-0.7, 0.7), r.uniform(-0.5, 0.5), 0.05) for _ in range(90)]
        rameaux(mb, "TN_Ram_Araucaria", p, [(0, 0, 1)] * len(p), 0.30, r, 1.5, 0.30)
        feuillage(mb, "TN_Petal_Pink", [(q[0], q[1], 0.10) for q in p[:14]], 0.08, r, FEUILLES["Leaf_Oval"])
    elif kind == "Feuilles":                                                    # feuilles mortes au sol
        its = []
        for i in range(90):
            a = r.uniform(0, 2 * PI)
            uv = r.choice(FEUILLES["Leaf_Oval"])
            c = (r.gauss(0, 0.35), r.gauss(0, 0.25), 0.006 + 0.012 * r.random())
            its.append((carte(c, (math.cos(a), math.sin(a), 0.1), (-math.sin(a), math.cos(a), 0.12), 0.05, 0.10), uv))
        mb.cards(its, "TN_Leaf_Dead")


def build(kit):
    t = lambda r, h: [((-r, -r, 0), (r, r, h))]
    p = Atelier(kit, "Plants", etages="rue", placement="ground")
    for nom, h, kw in (("H350", 3.5, dict(L=2.2)), ("H500", 5.0, {}), ("H700", 7.0, dict(L=2.9, r0=0.22)), ("Leaning_H550", 5.5, dict(penche=1.1)), ("Wild_H450", 4.5, dict(chaux=False, sec=9))):
        p(f"Palm_Date_{nom}", lambda mb, h=h, kw=kw, nom=nom: palmier(mb, h, nom=nom, **kw), ["plante", "tree", "palm", "identity"], boites=t(0.25, h), height=h, poids=2.0)
    p("Palm_Headless_H400", lambda mb: palmier(mb, 4.0, nom="mort", tete=False), ["tree", "palm", "dead", "identity"], boites=t(0.25, 4.0), height=4.0, poids=0.6)
    p("Palm_Stump_H090", lambda mb: palmier(mb, 0.9, 0.26, nom="souche", tete=False, chaux=False), ["palm", "dead", "stump"], boites=t(0.28, 0.9), poids=0.3)
    p("Palm_Washingtonia_H700", washingtonia, ["plante", "tree", "palm"], boites=t(0.25, 7.0), height=7.0)
    p("Palm_Washingtonia_H1000", lambda mb: washingtonia(mb, 10.0, "w2"), ["plante", "tree", "palm"], boites=t(0.25, 10.0), height=10.0, poids=0.6)
    p("Palm_Dwarf", palmier_nain, ["plante", "bush", "palm"], collision="none")
    p("Cycas", cycas, ["plante", "bush"], boites=t(0.18, 0.4))
    for en, a in {
        "Ficus_H550": dict(h=5.5, houppe=(1.9, 1.9, 1.5), feuille="TN_Ram_Ficus", rep=2.0, n=760, taille=0.80, r0=0.17),
        "Olive_H380": dict(h=3.8, houppe=(1.4, 1.4, 1.0), feuille="TN_Ram_Olivier", rep=2.0, n=560, taille=0.62, r0=0.17, tordu=0.3, chaux=False),
        "Mimosa_H420": dict(h=4.2, houppe=(1.5, 1.5, 1.1), feuille="TN_Ram_Mimosa", rep=2.0, n=560, taille=0.70),
        "OrangeTree_H280": dict(h=2.8, houppe=(0.95, 0.95, 0.85), feuille="TN_Ram_Oranger", rep=1.5, n=420, taille=0.46, r0=0.08),
        "Oleander_H260": dict(h=2.6, houppe=(0.9, 0.9, 1.0), feuille="TN_Ram_Laurier", rep=1.5, n=360, taille=0.55, r0=0.05, branches=6, chaux=False, fleurs=("TN_Petal_Pink", 0.17, "Leaf_Oval", 70)),
        "Hibiscus_H200": dict(h=2.0, houppe=(0.75, 0.75, 0.75), feuille="TN_Ram_Hibiscus", rep=1.0, n=300, taille=0.42, r0=0.045, branches=5, chaux=False),
        "Fig_H350": dict(h=3.5, houppe=(1.5, 1.4, 1.0), feuille="TN_Ram_Vigne", rep=1.0, n=420, taille=0.66, r0=0.11, tordu=0.3, chaux=False),
    }.items():
        p(f"Tree_{en}", lambda mb, a=a, en=en: arbre(mb, en, **a), ["plante", "tree"], boites=t(max(0.08, a.get("r0", 0.13) * 1.1), a["h"] * 0.5), height=a["h"])
    p("Tree_BareWinter_H400", lambda mb: arbre(mb, "nu", 4.0, (1.2, 1.2, 1.0), "TN_Ram_Sec", 1.0, 46, 0.55, branches=7), ["tree", "dead"], boites=t(0.14, 2.2), height=4.0, poids=0.4)
    p("Tree_FicusBall_H260", taille_boule, ["plante", "tree", "topiary", "identity"], boites=t(0.09, 2.0), height=2.6, poids=1.5)
    p("Tree_FicusCube_H280", lambda mb: taille_boule(mb, "cube", 2.8, 0.75, True), ["plante", "tree", "topiary"], boites=t(0.09, 2.0), height=2.8)
    m = Atelier(kit, "Plants", etages="rdc", placement="facade_foot", collision="none")
    for en, f, W, h in (("W240", "TN_Petal_Pink", 2.4, 2.8), ("W360", "TN_Petal_Pink", 3.6, 4.2)):
        m(f"Bougainvillea_{en}", lambda mb, en=en, f=f, W=W, h=h: bougainvillee(mb, en, W, h, fleur=f), ["plante", "climber", "bougainvillea", "identity"], width=W, height=h, poids=2.0, couleurs=teintes(f, "TN_Petal_Red"))
    m("Bougainvillea_Canopy_W300", lambda mb: bougainvillee(mb, "nappe", 3.0, treille=True), ["plante", "climber", "bougainvillea", "pergola", "identity"], placement="pergola_top")
    m("Vine_Wall_W240", vigne, ["plante", "climber"], width=2.4)
    m("Vine_Canopy_W300", lambda mb: vigne(mb, "vtr", 3.0, nappe=True), ["plante", "climber", "pergola"], placement="pergola_top")
    p("Agave", lambda mb: agave(mb, "ag2", 1.15, n=24), ["plante", "succulent", "identity"], boites=t(0.45, 0.8))
    p("Agave_Flowering_H350", lambda mb: agave(mb, "ag3", 0.95, hampe=True), ["plante", "succulent"], boites=t(0.35, 0.6), poids=0.4)
    p("PricklyPear_H180", figuier, ["plante", "cactus", "identity"], boites=t(0.45, 1.5))
    p("PricklyPear_H120", lambda mb: figuier(mb, "fig2", 1.2, 12), ["plante", "cactus", "identity"], boites=t(0.3, 1.0))
    for en, a in (("Green_W200", dict(nom="h1")), ("Oleander_W200", dict(nom="h2", mat="TN_Ram_Laurier", fleur="TN_Petal_Pink", h=1.6)), ("Low_W200", dict(nom="h3", mat="TN_Ram_Haie", h=0.6, e=0.4))):
        p(f"Hedge_{en}", lambda mb, a=a: haie(mb, **a), ["plante", "hedge"], length=2.0, tileable=True)
    s = Atelier(kit, "Plants", etages="tous", placement="sill_or_step", collision="none")
    for k, en in (("Geranium", "Geranium"), ("Basilic", "Basil"), ("Cactus", "Cactus"), ("Aloes", "Aloe"), ("Bidon", "OilCan"), ("Jardiniere", "WindowBox")):
        s(f"Potted_{en}", lambda mb, k=k: en_pot(mb, k), ["plante", "pot", "ecrasable"] + (["identity"] if k in ("Basilic", "Bidon") else []), poids=1.5)
    s("Potted_Hanging", lambda mb: en_pot(mb, "Suspendu"), ["plante", "pot", "hanging"], placement="ceiling")
    for k, en in (("Jasmin", "Jasmine"), ("Palmier", "Palm"), ("Olivier", "Olive")):
        p(f"Potted_{en}", lambda mb, k=k: en_pot(mb, k), ["plante", "pot"] + (["identity"] if k == "Jasmin" else []), boites=t(0.26, 0.45))
    for k, en in (("Trottoir", "Pavement"), ("Touffe", "Tuft"), ("Seche", "Dry"), ("Roseaux", "Reeds"), ("Griffes", "IcePlant"), ("Feuilles", "DeadLeaves")):
        p(f"Weeds_{en}", lambda mb, k=k: herbes(mb, k), ["plante", "weeds"], collision="none")
