"""Toits et terrasses : édicules, coupoles, pergolas, lanterneaux, réservoirs, linge, cheminées ; auvents de toile."""
import math
from mathutils import Vector

from . import roofs
from .aides import brut, cadre, fer, pli, rnd_de, toile, tole
from .core import MB
from .neuf import Atelier, ancre, teintes
import numpy as np
from . import tissu as ts

PI = math.pi
D, G, TRIM, MUR = "TN_Metal_Dark", "TN_Metal_Galva", "TN_Plaster_Trim", "TN_WallPaint"


def toit_pans(mb, W, D_, h, mat="TN_Roof_Clay", deb=0.3, pignon=False):
    """Toit de tuiles mécaniques à deux ou quatre pans, posé à z = 0 sur W x D (pivot bas-gauche avant)."""
    x0, x1, y0, y1 = -deb, W + deb, -deb, D_ + deb
    ym = (y0 + y1) / 2
    e = 0.06
    f0 = (y1 - y0) / 2 if not pignon else 0.0
    A, B = (x0 + f0, ym, h), (x1 - f0, ym, h)
    v = [(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0), A, B]
    for q in ((v[0], v[1], v[5], v[4]), (v[2], v[3], v[4], v[5])):
        _pan(mb, q, e, mat)
    if pignon:
        for x in (0.0, W - 0.15):
            mb.prism([(0, 0), (D_, 0), (D_ / 2, h * D_ / (y1 - y0))], x, x + 0.15, MUR, plane="YZ")
    else:
        _pan(mb, (v[1], v[2], v[5]), e, mat)
        _pan(mb, (v[3], v[0], v[4]), e, mat)
    t = "TN_Terracotta" if mat == "TN_Roof_Clay" else mat
    _faitage(mb, (A[0], ym, h + 0.02), (B[0], ym, h + 0.02), 0.09, t)
    if not pignon:
        for c, s in ((v[0], A), (v[1], B), (v[2], B), (v[3], A)):
            _faitage(mb, (c[0], c[1], 0.04), (s[0], s[1], h + 0.02), 0.075, t)
    mb.box((x0 + 0.05, y0 + 0.05, -0.10), (x1 - 0.05, y1 - 0.05, -0.0), "TN_Wood_Brown")


def _faitage(mb, a, b, r, mat):
    """Faîtière ou arêtier : tuiles rondes posées l'une sur l'autre, du bas vers le haut ; le premier bout est plein, scellé au mortier."""
    a, b = Vector(a), Vector(b)
    L = (b - a).length
    d = (b - a) / L
    dr = d.cross(Vector((0, 0, 1))).normalized()
    u = dr.cross(d)
    n = max(2, round(L / 0.40))
    if mb.mode == "collision":
        mb.cyl(tuple(a), tuple(b), r, mat, seg=8)
        return
    mb.cyl(tuple(a), tuple(a + d * L / n), r, mat, seg=8)
    mb.cyl(tuple(b - d * L / n), tuple(b), r * 0.86, mat, seg=8)
    for i in range(1, n):
        R = []
        for t, k in ((-0.05, 1.0), (L / n, 0.86)):
            c = a + d * min(L, L * i / n + t)
            R.append([tuple(c + (dr * -math.cos(q) + u * math.sin(q)) * r * k) for q in [math.radians(-15 + 210 * j / 6) for j in range(7)]])
        mb.grid(R, mat)


def _pan(mb, q, e, mat):
    """Pan incliné d'épaisseur e, UV réels grâce à la normale."""
    n = len(q)
    v = [tuple(p) for p in q] + [(p[0], p[1], p[2] + e) for p in q]
    f = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    brut(mb, v, f, mat)


def coupole(mb, r, h, base="Carre", mat=MUR, cotes=0):
    """Coupole blanche ou verte sur tambour, croissant exclu : boule de laiton simple."""
    s = r + 0.12
    if base == "Carre":
        mb.box((-s, -s, 0), (s, s, 0.6), MUR)
        mb.box((-s - 0.05, -s - 0.05, 0.6), (s + 0.05, s + 0.05, 0.68), TRIM)
    else:
        mb.lathe([(s, 0), (s, 0.6)], MUR, seg=8, smooth=False, cap0=False, cap1=False)
        mb.lathe([(s - 0.02, 0.6), (s + 0.06, 0.6), (s + 0.06, 0.68), (r - 0.12, 0.68)], TRIM, seg=8, smooth=False, cap0=False, cap1=False)
    prof = [(r * math.cos(PI / 2 * i / 12), 0.68 + h * math.sin(PI / 2 * i / 12)) for i in range(13)]
    mb.lathe(prof, mat, seg=32, cap0=False)
    if cotes:
        for k in range(cotes):
            a = 2 * PI * k / cotes
            mb.sweep([(x * 1.01 * math.cos(a), x * 1.01 * math.sin(a), z) for x, z in prof[:-1]] + [(0, 0, prof[-1][1])], 0.025, mat, seg=5)
    z = 0.68 + h
    for rr, dz in ((0.07, 0.05), (0.05, 0.16), (0.03, 0.24)):
        mb.dome((0, 0, z + dz - rr), rr, "TN_Metal_Brass", normal=(0, 0, 1), h=rr * 2, seg=8, steps=3)


def pergola(mb, W=3.0, D_=2.5, h=2.4, couverture=None, mat="TN_Wood_White"):
    for x in (0.08, W - 0.08):
        for y in (-D_ + 0.08, -0.08):
            mb.box((x - 0.05, y - 0.05, 0), (x + 0.05, y + 0.05, h), mat)
    for y in (-D_ + 0.08, -0.08):
        mb.box((-0.2, y - 0.04, h), (W + 0.2, y + 0.04, h + 0.14), mat)
    n = round(W / 0.45)
    for i in range(n + 1):
        x = 0.05 + (W - 0.10) * i / n
        mb.box((x - 0.025, -D_ - 0.2, h + 0.14), (x + 0.025, 0.1, h + 0.24), mat)
    if couverture == "Reed":
        mb.sheet(-0.1, W + 0.1, [(-D_ - 0.1 + (D_ + 0.15) * i / 5, h + 0.25) for i in range(6)], "TN_Reed", stepx=0.5, thick=0.022)
        r = rnd_de("cannes")                                                     # cannes qui dépassent, ligatures, quelques-unes soulevées
        for i in range(56):
            x = -0.08 + (W + 0.16) * i / 55 + r.uniform(-0.012, 0.012)
            q = r.uniform(0.0, 0.10)
            mb.cyl((x, -D_ - 0.10 - q, h + 0.262 - 0.25 * q), (x + r.uniform(-0.02, 0.02), -D_ + 0.05, h + 0.272), 0.0065, "TN_Reed", seg=5, lod_max=1)
            if i % 7 == 3:
                mb.cyl((x, -D_ * r.uniform(0.5, 0.9), h + 0.280), (x + r.uniform(-0.12, 0.12), 0.03, h + 0.285 + r.uniform(0, 0.02)), 0.007, "TN_Reed", seg=5, lod_max=1)
        for k in range(4):
            y = -D_ + 0.05 + k * (D_ - 0.1) / 3
            mb.box((-0.1, y - 0.012, h + 0.274), (W + 0.1, y + 0.012, h + 0.284), "TN_Rope", lod_max=1)
    elif couverture == "Toile":
        toile(mb, 0.0, W, [(0.05, h + 0.27), (-D_ * 0.33, h + 0.25), (-D_ * 0.66, h + 0.25), (-D_ - 0.1, h + 0.27)], "TN_Fabric_White", creux=0.05, appuis=[i / n for i in range(n + 1)])


def treille(mb, W=3.0, D_=2.5, h=2.3):
    """Treille : tubes d'acier et fils, prête pour la vigne ou la bougainvillée."""
    for x in (0.03, W - 0.03):
        for y in (-D_ + 0.03, -0.03):
            mb.tube((x, y, 0), (x, y, h), 0.025, "TN_Metal_Green", step=0.6)
    for y in (-D_ + 0.03, -0.03):
        mb.tube((0, y, h), (W, y, h), 0.02, "TN_Metal_Green", step=0.6)
    for x in (0.03, W - 0.03):                                                 # longerons, contrefiches, platines : la treille se tient
        mb.tube((x, -D_, h - 0.03), (x, 0, h - 0.03), 0.018, "TN_Metal_Green", step=0.6)
        for y, s in ((-D_ + 0.03, 1), (-0.03, -1)):
            mb.tube((x, y, h - 0.38), (x, y + s * 0.34, h - 0.03), 0.012, "TN_Metal_Green", step=0.8)
            mb.box((x - 0.03 if x > 0.1 else 0.0, y - 0.03, 0), (x + 0.03 if x < W - 0.1 else W, y + 0.03, 0.008), "TN_Metal_Green", lod_max=1)
    r = rnd_de("treille")
    for i in range(7):                                                         # fils tendus, un peu détendus, tourillonnés au bout
        x = i * W / 6
        c = r.uniform(0.004, 0.022)
        mb.sweep([(x, -D_ * (1 - j / 6), h + 0.024 - c * math.sin(PI * j / 6)) for j in range(7)], 0.005, G, seg=4)
    for i in range(1, 6):
        y = -D_ * i / 6
        c = r.uniform(0.004, 0.026)
        mb.sweep([(W * j / 8, y, h + 0.030 - c * math.sin(PI * j / 8)) for j in range(9)], 0.004, G, seg=4)
    return [ancre("Vigne", "plant", (W / 2, -D_ / 2, h))]


def edicule(mb, W=2.4, D_=2.6, h=2.5, toit="Plat", porte="PlankOld"):
    """Sortie d'escalier en terrasse, mur blanc, porte de 80 x 200."""
    from . import doors
    from .g_portes import STYLES
    x = (W - 0.8) / 2
    mb.slab([(0, 0), (x, 0), (x, 2.0), (x + 0.8, 2.0), (x + 0.8, 0), (W, 0), (W, h), (0, h)], 0.0, 0.2, MUR)      # une seule façade percée : plus de joint de part et d'autre de la porte
    mb.box((0, 0.2, 0), (0.2, D_, h), MUR)
    mb.box((W - 0.2, 0.2, 0), (W, D_, h), MUR)
    mb.box((0.2, D_ - 0.2, 0), (W - 0.2, D_, h), MUR)
    garde = doors.STYLES
    doors.STYLES = STYLES
    try:
        with mb.at(x, 0, 0):
            doors.embed(mb, porte, 0.8, 2.0)
    finally:
        doors.STYLES = garde
    if toit == "Plat":
        mb.box((-0.08, -0.08, h), (W + 0.08, D_ + 0.08, h + 0.12), "TN_Concrete")
    elif toit == "Pente":
        mb.prism([(0.0, h), (D_, h), (D_, h + 0.55)], 0, W, MUR, plane="YZ")
        with mb.at(0, 0, h + 0.02, rx=math.degrees(math.atan2(0.55, D_))):
            mb.box((-0.12, -0.2, 0), (W + 0.12, D_ * 1.03, 0.05), "TN_Roof_Clay")
    else:
        mb.box((-0.05, -0.05, h), (W + 0.05, D_ + 0.05, h + 0.08), TRIM)
        with mb.at(W / 2, D_ / 2, h + 0.08):
            mb.lathe([(W * 0.42 * math.cos(PI / 2 * i / 10), W * 0.42 * math.sin(PI / 2 * i / 10)) for i in range(11)], MUR, seg=32, cap0=False)


def chateau_eau(mb, mat="TN_Tank_Plastic", n=1, pied=True):
    """Réservoirs de terrasse sur support maçonné ou fer."""
    for i in range(n):
        x = i * 1.25
        z = 0.0
        if pied:
            z = 0.9
            for sx in (-0.42, 0.42):
                for sy in (-0.42, 0.42):
                    mb.box((x + sx - 0.025, sy - 0.025, 0), (x + sx + 0.025, sy + 0.025, z), D)
            for a, b in (((x - 0.48, -0.46), (x + 0.48, -0.40)), ((x - 0.48, 0.40), (x + 0.48, 0.46)), ((x - 0.48, -0.03), (x + 0.48, 0.03))):
                mb.box((a[0], a[1], z), (b[0], b[1], z + 0.05), D)
            z += 0.05
        with mb.at(x, 0, z):
            mb.lathe([(0.50, 0), (0.52, 0.05), (0.52, 0.35), (0.50, 0.37), (0.52, 0.39), (0.52, 0.72), (0.50, 0.74), (0.52, 0.76), (0.505, 0.98), (0.485, 1.03), (0.44, 1.075), (0.36, 1.115), (0.27, 1.14), (0.22, 1.15), (0.22, 1.155), (0.235, 1.157), (0.235, 1.185), (0.225, 1.195), (0.0, 1.20)], mat, seg=32)
        q = -0.012 if i else 0.010                                                # sortie d'eau : écrou, vanne à papillon, coude, descente bridée ; jamais deux pareilles
        mb.cyl((x + 0.50, 0, z + 0.08), (x + 0.545, 0, z + 0.08), 0.030, "TN_Plastic_Black", seg=6)
        mb.sweep([(x + 0.52, 0, z + 0.08), (x + 0.625, 0, z + 0.08), (x + 0.652, 0, z + 0.068), (x + 0.660, 0, z + 0.040), (x + 0.660, q, (z + 0.04) * 0.5), (x + 0.660, 0, 0.0)], 0.016, "TN_Plastic_White", seg=8)
        mb.cyl((x + 0.565, 0, z + 0.08), (x + 0.60, 0, z + 0.08), 0.022, "TN_Metal_Brass", seg=10)
        mb.box((x + 0.560, -0.006, z + 0.104), (x + 0.606, 0.006, z + 0.110), "TN_Plastic_Red")
        mb.sweep([(x - 0.12, -0.44, z + 1.02), (x - 0.12, -0.545, z + 1.02), (x - 0.12, -0.56, z + 0.99), (x - 0.12, -0.545, z + 0.45), (x - 0.12, -0.55, 0.02)], 0.010, "TN_Plastic_Black", seg=6)      # arrivée


def cuve_beton(mb):
    mb.box((-0.9, -0.7, 0), (0.9, 0.7, 0.25), MUR)
    mb.box((-0.8, -0.6, 0.25), (0.8, 0.6, 1.25), "TN_Wall_Roughcast")
    mb.box((-0.86, -0.66, 1.25), (0.86, 0.66, 1.35), "TN_Concrete")
    mb.box((-0.3, -0.3, 1.35), (0.3, 0.3, 1.41), "TN_Metal_Grey")
    mb.tube((0.84, 0, 0.35), (0.84, 0, 0.0), 0.02, G, seg=6)


def chauffe_eau_solaire(mb):
    """Capteur plan et ballon horizontal, très courant sur les toits."""
    a = math.radians(38)
    with mb.at(0, 0, 0.12, rx=38):
        mb.box((-0.95, 0, 0), (0.95, 1.9, 0.09), "TN_Alu_Frame")
        roofs.capteur(mb, -0.95, 0.0, 0.0, 1.9, 0.09)                              # deux capteurs d'eau chaude, sans cellules
        roofs.capteur(mb, 0.0, 0.95, 0.0, 1.9, 0.09)
    zt = 0.12 + 1.9 * math.sin(a)
    yt = 1.9 * math.cos(a)
    mb.cyl((-0.85, yt + 0.12, zt + 0.22), (0.85, yt + 0.12, zt + 0.22), 0.27, "TN_Metal_White", seg=16)
    for x in (-0.86, 0.80):
        mb.cyl((x, yt + 0.12, zt + 0.22), (x + 0.06, yt + 0.12, zt + 0.22), 0.28, "TN_Metal_Grey", seg=16)
    for x in (-0.7, 0.7):
        mb.beam((x, yt + 0.12, zt - 0.05), (x, yt + 0.12, 0), 0.04, 0.04, G)
        mb.beam((x, 0.02, 0.03), (x, yt + 0.12, 0.03), 0.04, 0.03, G)
        mb.beam((x, yt + 0.12, 0.05), (x, yt * 0.6, zt * 0.62), 0.03, 0.03, G)
    mb.sweep([(0.93, yt, zt), (1.0, yt + 0.05, zt + 0.1), (0.95, yt + 0.12, zt + 0.2)], 0.014, D, seg=6)


def cheminee(mb, kind):
    if kind == "Four":                                                          # conduit de four ou de restaurant
        mb.cyl((0, 0, 0), (0, 0, 2.2), 0.16, G, seg=12)
        for z in (0.7, 1.45):
            mb.cyl((0, 0, z), (0, 0, z + 0.05), 0.172, G, seg=12)
        mb.lathe([(0.17, 2.26), (0.30, 2.28), (0.02, 2.48)], G, seg=12)
        for k in range(3):
            a = 2 * PI * k / 3
            mb.beam((0.14 * math.cos(a), 0.14 * math.sin(a), 2.18), (0.2 * math.cos(a), 0.2 * math.sin(a), 2.29), 0.015, 0.006, G)
    elif kind == "Maconnee":
        mb.box((-0.3, -0.25, 0), (0.3, 0.25, 1.0), MUR)
        mb.box((-0.36, -0.31, 1.0), (0.36, 0.31, 1.08), TRIM)
        for x in (-0.14, 0.14):
            with mb.at(x, 0, 1.08):
                mb.lathe([(0.10, 0), (0.09, 0.30), (0.11, 0.33), (0.09, 0.34)], "TN_Terracotta", seg=10)
    else:                                                                       # Mitre à lames : ventilation de cage d'escalier
        mb.box((-0.3, -0.3, 0), (0.3, 0.3, 0.7), MUR)
        for i in range(4):
            z = 0.75 + i * 0.09
            mb.box((-0.33, -0.33, z), (0.33, 0.33, z + 0.025), "TN_Concrete")
        for sx in (-0.26, 0.26):
            for sy in (-0.26, 0.26):
                mb.box((sx - 0.03, sy - 0.03, 0.7), (sx + 0.03, sy + 0.03, 1.1), "TN_Concrete")
        mb.box((-0.38, -0.38, 1.1), (0.38, 0.38, 1.18), "TN_Concrete")


def lanterneau(mb, W=1.6, D_=2.2):
    mb.box((0, 0, 0), (W, 0.12, 0.35), MUR)
    mb.box((0, D_ - 0.12, 0), (W, D_, 0.35), MUR)
    mb.box((0, 0.12, 0), (0.12, D_ - 0.12, 0.35), MUR)
    mb.box((W - 0.12, 0.12, 0), (W, D_ - 0.12, 0.35), MUR)
    h = 0.55
    for i in range(5):
        y = 0.03 + (D_ - 0.06) * i / 4
        for s in (0, 1):
            a, b = ((0.02, y, 0.36), (W / 2, y, 0.36 + h)) if s == 0 else ((W - 0.02, y, 0.36), (W / 2, y, 0.36 + h))
            mb.beam(a, b, 0.035, 0.035, "TN_Metal_White")
    mb.box((W / 2 - 0.03, 0, 0.36 + h - 0.02), (W / 2 + 0.03, D_, 0.36 + h + 0.03), "TN_Metal_White")
    for s in (0, 1):
        x0, x1 = (0.0, W / 2) if s == 0 else (W, W / 2)
        q = [(x0, 0, 0.375), (x0, D_, 0.375), (x1, D_, 0.375 + h), (x1, 0, 0.375 + h)]
        brut(mb, q + [(a, b, c + 0.006) for a, b, c in q], [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "TN_Glass")
    for y in (0.012, D_ - 0.018):                                              # pignons vitrés, montant au milieu
        mb.slab([(0.03, 0.375), (W - 0.03, 0.375), (W / 2, 0.355 + h)], y, y + 0.006, "TN_Glass")
        mb.box((W / 2 - 0.015, y - 0.01, 0.36), (W / 2 + 0.015, y + 0.016, 0.36 + h), "TN_Metal_White")
        mb.box((0.02, y - 0.01, 0.35), (W - 0.02, y + 0.016, 0.38), "TN_Metal_White")


def linge(mb, W=3.0, pieces=("Drap", "Chemise", "Serviette", "Drap"), h=1.75, poteaux=True):
    """Linge qui sèche : drap, serviettes, maillots pendus à un fil."""
    r = rnd_de("linge" + "".join(pieces))
    if poteaux:
        for x in (0.0, W):
            mb.tube((x, 0, 0), (x, 0, h + 0.05), 0.02, G, step=0.6)
            mb.beam((x, -0.25, h + 0.03), (x, 0.25, h + 0.03), 0.03, 0.03, G)
    ys = (-0.2, 0.2) if poteaux else (0.0,)
    for y in ys:
        mb.sweep([(W * i / 6, y, h + 0.02 - 0.05 * math.sin(PI * i / 6)) for i in range(7)], 0.003, "TN_Plastic_White", seg=4)
    x = 0.12
    T = ("TN_Fabric_White", "TN_Fabric_Sky", "TN_Fabric_Stripes", "TN_Fabric_Pink", "TN_Towel", "TN_Fabric_Beige")
    TAILLE = {"Drap": (0.85, 1.15), "Serviette": (0.45, 0.75), "Chemise": (0.5, 0.62), "Pantalon": (0.36, 0.85), "Maillot": (0.5, 0.6)}
    L = []
    for i, p in enumerate(pieces):
        w, hh = TAILLE[p]
        if x + w > W - 0.05:
            break
        m = r.choice(T)
        L.append((i, p, x, w, hh, m))
        x += w + r.uniform(0.08, 0.2)
    total = sum(w * hh + 0.12 for _, _, _, w, hh, _ in L)                 # chacun reçoit sa part de triangles, selon sa surface
    for i, p, x, w, hh, m in L:
        y, zt, q = ys[i % len(ys)], h - 0.04, (w * hh + 0.12) / total
        v = f"linge{i}"
        if p in ("Chemise", "Maillot"):
            haut(mb, x, w, hh, y, zt, m, q, v, 0.46 if p == "Chemise" else 0.30)
        elif p == "Pantalon":
            for s in (0, 1):                                              # deux jambes, réunies à la ceinture
                e = ts.nappe("jambe", lambda u, t: (x + (0.02 + 0.16 * (u + s)) * (1 - t) + (0.15 * u + 0.21 * s) * t, y + 0.022 * min(1.0, 2 * t) * math.sin(5 * u + 4 * t + 2 * s), zt - hh * t), lambda u, t: t == 0.0,
                             ampleur=(1.02, 1.0), borne=_entre(y, 0.05), bas=zt - hh, raideur=1.5)
                mb.tissu(e, "TN_Fabric_Blue", part=q / 2, vent=v)
        else:
            pli(mb, x, x + w, zt - hh, zt, y, m, amp=0.018, part=q, pinces=(0.08 / w, 0.5, 1 - 0.08 / w) if w > 0.6 else (0.06 / w, 1 - 0.06 / w), jeu=0.06, vent=v)
        for xx in (x + 0.08, x + w - 0.08) if p not in ("Chemise", "Maillot") else (x + 0.16, x + w - 0.16):
            mb.box((xx - 0.006, y - 0.012, zt - 0.03), (xx + 0.006, y + 0.012, zt + 0.05), "TN_Wood")


def _entre(y, jeu, x0=-1e9, x1=1e9):
    return lambda x: np.stack([np.clip(x[:, 0], x0, x1), np.clip(x[:, 1], y - jeu, y + jeu), x[:, 2]], 1)


def haut(mb, x, w, hh, y, zt, m, part, vent, manche):
    """Chemise ou maillot pendu par les épaules : corps et deux manches, l'encolure pend entre les pinces."""
    a, b = x + 0.12, x + w - 0.12
    l = b - a
    c = ts.nappe("corps", lambda u, t: (a + l * u, y + 0.030 * min(1.0, 2 * t) * math.sin(11 * u + 1.5 * t + 9 * x), zt - hh * t), lambda u, t: t == 0.0 and (u <= 0.27 or u >= 0.73),
                 ampleur=(1.05, 1.0), borne=_entre(y, 0.06, a, b), bas=zt - hh, raideur=1.2)
    mb.tissu(c, m, part=0.66 * part, vent=vent)
    for s in (-1, 1):                                                     # de l'emmanchure au poignet
        o = a if s < 0 else b
        bout = x if s < 0 else x + w
        A = [(o, zt), (o, zt - 0.20)]
        B = [(bout, zt - manche + 0.04), (bout - s * 0.11, zt - manche)]
        if s > 0:
            A, B = A[::-1], B[::-1]
        e = ts.nappe("manche", lambda u, t: tuple((A[0][k] * (1 - u) + A[1][k] * u) * (1 - t) + (B[0][k] * (1 - u) + B[1][k] * u) * t if k < 2 else 0 for k in (0,)) + (y - 0.004 + 0.006 * math.sin(6 * t + 3 * u),)
                     + ((A[0][1] * (1 - u) + A[1][1] * u) * (1 - t) + (B[0][1] * (1 - u) + B[1][1] * u) * t,),
                     lambda u, t: t == 0.0, ampleur=(1.02, 1.0), borne=_entre(y, 0.05), raideur=1.5, ourlets="bgd")
        mb.tissu(e, m, part=0.17 * part, vent=vent, lod_max=1)


def linge_fenetre(mb, w=1.6):
    """Étendoir de fenêtre : deux bras et quatre fils, quelques pièces."""
    for x in (0.0, w):
        mb.beam((x, 0, 0), (x, -0.55, 0.0), 0.02, 0.02, G)
        mb.beam((x, 0, -0.25), (x, -0.45, 0.0), 0.012, 0.012, G)
    for i in range(4):
        y = -0.14 - i * 0.13
        mb.tube((0, y, 0), (w, y, 0), 0.003, "TN_Plastic_White", seg=4, step=0.8)
    for x0, ww, hh, y, m in ((0.08, 0.5, 0.8, -0.53, "TN_Fabric_Sky"), (0.72, 0.42, 0.6, -0.40, "TN_Towel"), (1.18, 0.34, 0.55, -0.53, "TN_Fabric_Pink")):
        pli(mb, x0, x0 + ww, -hh, 0.0, y, m, amp=0.010, part=ww * hh / 0.84, pinces=(0.1, 0.9), jeu=0.02)


def pigeonnier(mb):
    r = rnd_de("pigeonnier")
    B_ = "TN_Wood_Planks"
    mb.box((0.03, 0.03, 0.5), (1.57, 0.97, 1.68), "TN_Plastic_Black")            # l'ombre de l'intérieur, derrière les planches
    trous = [(0.2 + i * 0.4, 0.8 + k * 0.45) for k in range(2) for i in range(4)]
    z = 0.5
    while z < 1.69:                                                             # planches clouées à la main : largeurs inégales, jours, bouts de travers
        h = min(1.70, z + r.uniform(0.085, 0.125))
        a, b, y = r.uniform(-0.012, 0.004), 1.6 - r.uniform(-0.012, 0.004), r.uniform(0.0, 0.007)
        coupes = [(x - 0.075, x + 0.075) for x, zt in trous if zt < h - 0.01 and zt + 0.17 > z + 0.01]
        x = a
        for c, d in sorted(coupes) + [(b, b)]:
            if c > x:
                mb.box((x, y, z + 0.004), (c, y + 0.03, h), B_)
            x = max(x, d)
        for X in (0.0, 1.57):
            mb.box((X + r.uniform(0, 0.004), 0.03 + r.uniform(-0.01, 0.01), z + 0.004), (X + 0.03, 0.97 + r.uniform(-0.01, 0.01), h), B_)
        mb.box((a, 0.97, z + 0.004), (b, 1.0, h), B_)
        z = h
    for x in (0.08, 1.52):
        for y in (0.08, 0.92):
            mb.box((x - 0.04, y - 0.04, 0), (x + 0.04, y + 0.04, 0.5), B_)
    mb.box((0.0, 0.0, 0.46), (1.6, 1.0, 0.50), B_)
    for n, (x, z) in enumerate(trous):                                          # planche d'envol sur deux tasseaux
        mb.box((x - 0.11 + r.uniform(-0.01, 0.01), -0.12, z - 0.03), (x + 0.11, 0.0, z - 0.01), B_)
        for s in (-0.07, 0.07):
            mb.prism([(0.0, z - 0.03), (-0.09, z - 0.03), (0.0, z - 0.10)], x + s - 0.009, x + s + 0.009, B_, plane="YZ", lod_max=1)
    with mb.at(0, 0, 1.7, rx=8):
        mb.box((-0.1, -0.15, 0), (1.7, 1.15, 0.03), "TN_Corrugated_Old")


def antennes(mb):
    """Mât d'antennes râteau et vieux câbles."""
    mb.tube((0, 0, 0), (0, 0, 3.2), 0.02, G, step=0.8)
    mb.lathe([(0.14, 0), (0.12, 0.03), (0.03, 0.05)], G, seg=8)
    for z, L, rz in ((3.0, 1.3, 20), (2.3, 1.0, 140)):
        with mb.at(0, 0, z, rz=rz):
            mb.beam((-0.2, 0, 0), (L - 0.2, 0, 0), 0.02, 0.02, "TN_Alu_Frame")
            mb.box((0.03, -0.045, -0.05), (0.13, 0.045, -0.012), "TN_Plastic_Black")                     # boîtier et câble
            mb.sweep([(0.08, 0, -0.05), (0.05, 0.01, -0.12), (0.024, 0, -0.22), (0.022, 0, -0.75)], 0.004, "TN_Plastic_Black", seg=5)
            mb.sweep([(0.08, -0.17, 0.012), (0.08, 0.17, 0.012), (0.08, 0.17, 0.045), (0.08, -0.17, 0.045)], 0.006, "TN_Alu_Frame", seg=5, closed=True)
            n = 9
            for i in range(n):
                x = -0.15 + i * (L - 0.1) / n
                q = 0.36 - 0.018 * i
                mb.cyl((x, -q, 0.012), (x + (0.03 if i == 6 else 0), q, 0.012 - (0.05 if i == 6 else 0)), 0.0065, "TN_Alu_Frame", seg=6)
    for k in range(3):
        a = 2 * PI * k / 3
        mb.tube((0, 0, 2.0), (0.9 * math.cos(a), 0.9 * math.sin(a), 0.02), 0.003, G, seg=4, step=2)


def bassine_terrasse(mb, kind):
    r = rnd_de(kind)
    if kind == "Parpaings":
        for i in range(9):                                                       # vrais parpaings creux : deux alvéoles traversantes, un cassé en haut
            k = i // 3
            casse = i == 8
            with mb.at((i % 3) * 0.42 + r.uniform(-0.025, 0.025) + (0.05 if k == 1 else 0.0) * (i % 3 != 2), r.uniform(-0.012, 0.012), k * 0.2, rz=r.uniform(-5, 5)):
                L = 0.27 if casse else 0.4
                mb.box((0, 0, 0), (L, 0.2, 0.034), "TN_Concrete")
                mb.box((0, 0, 0.166), (L - (0.05 if casse else 0), 0.2, 0.2), "TN_Concrete")
                for a, b in ((0, 0.034), (0.183, 0.217)) + (() if casse else ((0.366, 0.4),)):
                    mb.box((a, 0, 0.034), (b, 0.2, 0.166), "TN_Concrete")
                mb.box((0.034, 0.15, 0.034), (L - 0.034, 0.165, 0.166), "TN_Concrete")
    elif kind == "Carreaux":
        for i in range(4):
            h = 0.08 + 0.09 * r.random() * 3
            n = max(3, round(h / 0.024))
            for j in range(n):                                                 # carreaux empilés un à un, un peu de travers, quelques-uns d'une autre couleur
                with mb.at(i * 0.32 + 0.15 + r.uniform(-0.006, 0.006) * (j > 0), 0.15 + r.uniform(-0.006, 0.006) * (j > 0), j * h / n, rz=r.uniform(-3, 3) * (0 < j)):
                    mb.box((-0.147, -0.147, 0.0015), (0.147, 0.147, h / n - 0.0015), ("TN_Tile_Floor", "TN_Terracotta", "TN_Tile_Floor", "TN_Tile_White")[i])
    else:                                                                       # vieux matelas roulé, cageots
        L = []
        for i in range(9):                                                     # la toile s'enroule sur elle-même ; les liens la serrent, elle gonfle entre eux
            x = 1.1 * i / 8
            serre = 1 - 0.13 * max(math.exp(-((x - 0.3) / 0.07) ** 2), math.exp(-((x - 0.8) / 0.07) ** 2))
            R = []
            for j in range(41):
                t = j / 40
                a, q = 2 * PI * 2.6 * t + 0.4, (0.035 + 0.180 * t) * serre + 0.004 * math.sin(9 * t + 4 * x)
                R.append((x + 0.02 * math.sin(a) * (i in (0, 8)), 0.22 + 0.95 * q * math.cos(a), max(0.030, 0.205 + q * math.sin(a) * (1.0 if math.sin(a) > 0 else 0.92))))
            L.append(R)
        mb.grid(L, "TN_Fabric_Stripes", thick=0.052)
        for x in (0.3, 0.8):
            mb.sweep([(x, 0.22 + 0.200 * math.cos(2 * PI * k / 18), 0.214 + 0.206 * math.sin(2 * PI * k / 18)) for k in range(18)], 0.007, "TN_Rope", seg=6, closed=True)


# --------------------------------------------------------------------------- #
# Auvents de toile (rue commerçante) : pivot au milieu, contre le mur
# --------------------------------------------------------------------------- #
def store_banne(mb, W, av, mat, feston=True, coffre=True):
    x0, x1 = -W / 2, W / 2
    p = [(-0.06, 0.02), (-av * 0.35, -0.02 - av * 0.12), (-av * 0.7, -0.02 - av * 0.27), (-av, -0.02 - av * 0.42)]
    a = toile(mb, x0, x1, p, mat, creux=0.028, lambrequin=0.22, feston=round(W * 3) if feston else 0)      # vrais plis : la toile est simulée entre le coffre et la barre
    zb = p[-1][1]
    mb.sweep([(x0 + W * i / 6, -av + 0.058, zb - 0.030 - 0.014 * math.sin(PI * i / 6)) for i in range(7)], 0.018, "TN_Alu_Frame", seg=6)      # barre de charge glissée dans l'ourlet : on n'en voit que les bouts
    if coffre:                                                            # coffre d'aluminium laqué : tube, joues, gouttière au-dessus de la toile, vis
        mb.cyl((x0 - 0.024, -0.07, 0.05), (x1 + 0.024, -0.07, 0.05), 0.056, "TN_Alu_Coffre", seg=16)
        for s, q in ((-1, x0 - 0.03), (1, x1 + 0.03)):
            mb.cyl((q, -0.07, 0.05), (q - s * 0.012, -0.07, 0.05), 0.060, "TN_Plastic_Black", seg=16)
        mb.box((x0 - 0.018, -0.118, 0.020), (x1 + 0.018, -0.100, 0.030), "TN_Alu_Coffre", lod_max=0)
        for k in range(max(2, round(W / 1.2)) + 1):                        # colliers de fixation vissés
            q = x0 + 0.10 + (W - 0.20) * k / max(2, round(W / 1.2))
            mb.cyl((q - 0.020, -0.07, 0.05), (q + 0.020, -0.07, 0.05), 0.0595, "TN_Alu_Coffre", seg=16, lod_max=0)
    for x in (x0 + 0.12, x1 - 0.12):                                            # bras articulés
        s = 1 if x < 0 else -1
        T = a.P.reshape(-1, 3)
        dessous = lambda q: min([z for u, v, z in T if abs(u - q[0]) < 0.06 and abs(v - q[1]) < 0.06] or [9.0])      # la toile est mesurée : les bras passent toujours dessous
        A, B = (x, -0.04, -0.15), (x, -av + 0.058, zb - 0.095)
        zc = -0.40
        while zc > -0.80:
            c = (x + s * 0.45, -av * 0.5, zc)
            if all(P0[2] + (P1[2] - P0[2]) * t < dessous([P0[k] + (P1[k] - P0[k]) * t for k in range(3)]) - 0.030 for P0, P1 in ((A, c), (c, B)) for t in (0.2, 0.4, 0.6, 0.8, 1.0) if not (P1 is B and t > 0.7)):
                break
            zc -= 0.02
        mb.beam(A, c, 0.03, 0.03, "TN_Metal_White")
        mb.beam(c, B, 0.026, 0.026, "TN_Metal_White")
        mb.cyl((c[0], c[1], c[2] - 0.026), (c[0], c[1], c[2] + 0.024), 0.021, "TN_Metal_White", seg=12)      # coude articulé
        mb.beam(B, (B[0], B[1], zb - 0.036), 0.030, 0.022, "TN_Metal_White")      # chape qui tient la barre
        mb.box((x - 0.04, -0.05, -0.2), (x + 0.04, 0, 0.06), "TN_Metal_White")


def corbeille(mb, W, mat, av=0.8, h=0.7):
    """Corbeille (capote en quart de sphère) au-dessus d'une vitrine ou d'une porte."""
    def forme(u, v):                                                      # u : tour de la capote, v : du mur vers le bord
        a, s_ = PI / 2 * (1 - v), math.sin(PI * u)
        return (-W / 2 * math.cos(PI * u), -av * s_ * math.cos(a), h * math.sin(a) * (0.25 + 0.75 * s_))
    c = ts.nappe("corbeille", forme, lambda u, v: not 0.09 < u < 0.91 or v in (0.0, 1.0) or min(abs(u - q) for q in (0.25, 0.5, 0.75)) < 0.011, ampleur=(1.002, 1.002), coutures=(0.25, 0.5, 0.75), ourlets="gd", souple=0.3, raideur=3.0)
    mb.tissu(c, mat, part=0.7)
    nn = 24
    haut = [(-W / 2 * math.cos(PI * j / nn), -av * math.sin(PI * j / nn), 0.0) for j in range(nn + 1)]
    f = ts.nappe("lambrequin", lambda u, v: (-W / 2 * math.cos(PI * u) * (1 - 0.01 * v), -av * math.sin(PI * u) * (1 - 0.01 * v), -0.16 * (0.75 + 0.25 * abs(math.sin(u * 8 * PI))) * v),
                 lambda u, v: v == 0.0, ampleur=(1.02, 1.0), raideur=2.0, pas=0.10)
    mb.tissu(f, mat, part=0.3, colonnes=32, rangs=2)
    mb.sweep(haut, 0.012, "TN_Metal_White", seg=6)


def auvent_poteaux(mb, W, av, mat, h=2.6, pente=0.35, cotes=False):
    """Grande toile de café sur poteaux, pivot au pied du mur (photos des terrasses)."""
    n = max(6, round(W * 2.5))
    p = [(0.0, h + pente), (-av * 0.33, h + pente * 0.66), (-av * 0.66, h + pente * 0.33), (-av, h)]
    k = max(2, round(W / 2.2) + 1)
    toile(mb, 0, W, p, mat, creux=0.05, lambrequin=0.28, feston=round(W * 2), part=(1.1 if W < 5 else 0.98) if mb.lod == 0 else (0.62 if W < 5 else 0.95), appuis=[(0.05 + (W - 0.1) * i / (k - 1)) / W for i in range(k)])
    for i in range(k):
        x = 0.05 + (W - 0.1) * i / (k - 1)
        mb.tube((x, -av + 0.115, 0), (x, -av + 0.115, h), 0.025, "TN_Metal_White", step=0.6)
        mb.box((x - 0.08, -av + 0.035, 0), (x + 0.08, -av + 0.195, 0.012), "TN_Metal_White")
        mb.tube((x, -av + 0.02, h - 0.02), (x, 0, h + pente - 0.03), 0.016, "TN_Metal_White", step=0.9)
    mb.tube((0, -av + 0.02, h), (W, -av + 0.02, h), 0.02, "TN_Metal_White", step=0.9)
    mb.tube((0, -0.02, h + pente - 0.02), (W, -0.02, h + pente - 0.02), 0.02, "TN_Metal_White", step=0.9)
    if cotes:                                                                   # bâche transparente d'hiver
        for i in range(k - 1):
            a, b = 0.05 + (W - 0.1) * i / (k - 1), 0.05 + (W - 0.1) * (i + 1) / (k - 1)
            mb.sheet(a + 0.03, b - 0.03, [(-av + 0.02, 0.05), (-av + 0.0, h * 0.5), (-av + 0.02, h - 0.05)], "TN_Glass_Frosted", stepx=0.6, thick=0.003)
    return [((x - 0.05, -av - 0.03, 0), (x + 0.05, -av + 0.07, h)) for x in [0.05 + (W - 0.1) * i / (k - 1) for i in range(k)]]


def voile(mb, W=4.0, L=3.0, mat="TN_Fabric_White"):
    """Voile d'ombrage tendue entre deux façades (ruelles)."""
    v_ = ts.nappe("voile", lambda u, v: (W * u + 0.12 * W * math.sin(PI * v) * (1 - 2 * u), -L * v + 0.12 * L * math.sin(PI * u) * (2 * v - 1), 0.35 * (1 - 2 * v) * (2 * u - 1)),
                  lambda u, v: u in (0.0, 1.0) and v in (0.0, 1.0), ampleur=(0.93, 0.93), coutures=(0.25, 0.5, 0.75), souple=0.8, gravite=1.5)      # tendue par ses quatre coins : le poids compte peu
    mb.tissu(v_, mat)
    for x, y, z, dx, dy in ((0, 0, -0.35, -0.3, 0.2), (W, 0, 0.35, 0.3, 0.2), (0, -L, 0.35, -0.3, -0.2), (W, -L, -0.35, 0.3, -0.2)):
        mb.tube((x, y, z), (x + dx, y + dy, z + 0.12), 0.004, G, seg=4, step=1)


def auvent_natte(mb, W=2.4, av=1.3):
    """Auvent de canisse sur perches."""
    with mb.at(0, 0, 0, rx=14):
        mb.sheet(-W / 2, W / 2, [(-av + av * i / 4, 0.02) for i in range(5)], "TN_Reed", stepx=0.4, thick=0.014)
        for x in (-W / 2 + 0.1, 0, W / 2 - 0.1):
            mb.cyl((x, -av - 0.05, 0), (x, 0, 0), 0.022, "TN_Wood_Planks", seg=6)
        for y in (-av + 0.08, -av * 0.45):
            mb.cyl((-W / 2 - 0.05, y, -0.03), (W / 2 + 0.05, y, -0.03), 0.02, "TN_Wood_Planks", seg=6)
    for x in (-W / 2 + 0.1, W / 2 - 0.1):
        mb.beam((x, -0.02, -0.85), (x, -av * 0.85, -0.26), 0.035, 0.035, "TN_Wood_Planks")


def auvent_verre(mb, W=2.0, av=1.1):
    """Marquise de fer et de verre (villas italiennes)."""
    n = 4
    for i in range(n + 1):
        x = -W / 2 + W * i / n
        mb.beam((x, 0, 0.30), (x, -av, 0.0), 0.03, 0.03, D)
    for y, z in ((0.0, 0.30), (-av, 0.0), (-av * 0.5, 0.15)):
        mb.box((-W / 2 - 0.015, y - 0.015, z - 0.015), (W / 2 + 0.015, y + 0.015, z + 0.015), D)
    q = [(-W / 2, 0, 0.318), (-W / 2, -av, 0.018), (W / 2, -av, 0.018), (W / 2, 0, 0.318)]
    brut(mb, q + [(a, b, c + 0.006) for a, b, c in q], [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "TN_Glass")
    from .aides import volute
    for s in (-1, 1):
        x = s * (W / 2 - 0.05)
        v = volute(0, 0, 0.16, 1, 1.4, 90, 12)
        for (a, b), (c, d) in zip(v, v[1:]):
            mb.beam((x, -0.30 + a, -0.06 + b), (x, -0.30 + c, -0.06 + d), 0.014, 0.014, D)
        mb.beam((x, 0, -0.45), (x, -av * 0.75, 0.05), 0.02, 0.02, D)
    for i in range(round(W / 0.12)):
        x = -W / 2 + 0.06 + i * 0.12
        mb.prism([(x - 0.05, -0.015), (x + 0.05, -0.015), (x, -0.10)], -av - 0.012, -av - 0.004, D)


def tonnelle_tole(mb, W=3.0, av=1.6):
    """Avancée de tôle sur cornières (garages, ateliers)."""
    tole_y = [(-av + av * i / 4, 0.0 - 0.0 + 0.28 * i / 4) for i in range(5)]
    tole(mb, 0, W, tole_y, "TN_Corrugated", thick=0.004)
    for x in (0.05, W / 2, W - 0.05):
        mb.beam((x, 0, 0.25), (x, -av + 0.05, -0.03), 0.04, 0.04, G)
        mb.beam((x, 0, -0.55), (x, -av * 0.8, 0.0), 0.035, 0.035, G)


def build(kit):
    r = Atelier(kit, "RoofStructures", etages="toit")
    for W, D_, h in ((4.0, 3.0, 1.1), (6.0, 4.0, 1.5), (8.0, 5.0, 1.9)):
        r(f"HipRoof_Clay_W{int(W * 100)}", lambda mb, W=W, D_=D_, h=h: toit_pans(mb, W, D_, h), ["roof", "hip", "tiles", "italian", "identity"], width=W, depth=D_, height=h, couleurs=teintes("TN_Roof_Clay", "TN_Tile_Green"))
        r(f"GableRoof_Clay_W{int(W * 100)}", lambda mb, W=W, D_=D_, h=h: toit_pans(mb, W, D_, h, pignon=True), ["roof", "gable", "tiles"], width=W, depth=D_, height=h, collision="bbox")
    r("Dome_Drum_R110", lambda mb: coupole(mb, 1.1, 1.0, "Octo"), ["dome", "white"], radius=1.1)
    r("Dome_Ribbed_Green_R140", lambda mb: coupole(mb, 1.4, 1.5, "Octo", "TN_Tile_Green", 16), ["dome", "green"], radius=1.4, poids=0.2)
    r("Dome_Square_R160", lambda mb: coupole(mb, 1.6, 1.35, "Carre"), ["dome", "white"], radius=1.6)
    r("Pergola_White_W300", pergola, ["pergola", "wood"], width=3.0, depth=2.5, collision="boxes")
    r("Pergola_Reed_W300", lambda mb: pergola(mb, couverture="Reed", mat="TN_Wood_Brown"), ["pergola", "reed", "identity"], width=3.0, depth=2.5, collision="boxes")
    r("Pergola_Canvas_W300", lambda mb: pergola(mb, couverture="Toile"), ["pergola", "canvas"], width=3.0, depth=2.5, collision="boxes")
    r("Trellis_W300", treille, ["pergola", "trellis"], width=3.0, depth=2.5, collision="none")
    for t, en, p in (("Plat", "Flat", "PlankOld"), ("Pente", "Tiled", "PlankOld"), ("Coupole", "Domed", "TechLouvre")):
        r(f"StairHead_{en}", lambda mb, t=t, p=p: edicule(mb, toit=t, porte=p), ["stair_head", "roof_access"], width=2.4, depth=2.6, collision="boxes")
    r("Skylight_Gabled_W160", lanterneau, ["skylight", "glass"], width=1.6, depth=2.2, collision="bbox")
    e = Atelier(kit, "RoofEquipment", etages="toit")
    e("Tank_Stand", lambda mb: chateau_eau(mb, "TN_Plastic_White"), ["tank", "water", "typical"], couleurs=teintes("TN_Plastic_White", "TN_Plastic_Blue", "TN_Plastic_Black"))
    e("Tank_Pair", lambda mb: chateau_eau(mb, n=2, pied=False), ["tank", "water"])
    e("Tank_Concrete", cuve_beton, ["tank", "water", "old"])
    e("SolarHeater", chauffe_eau_solaire, ["solar", "water_heater", "typical"])
    for k, en in (("Four", "Flue"), ("Maconnee", "Masonry"), ("Mitre", "Vent")):
        e(f"Chimney_{en}", lambda mb, k=k: cheminee(mb, k), ["chimney"])
    e("AerialMast", antennes, ["antenna", "mast"])
    e("PigeonLoft", pigeonnier, ["pigeon", "loft", "identity"])
    v = Atelier(kit, "RoofLife", etages="toit", collision="none")
    v("Laundry_Sheets_W300", linge, ["laundry", "fabric", "identity"])
    v("Laundry_Clothes_W300", lambda mb: linge(mb, pieces=("Chemise", "Pantalon", "Maillot", "Serviette", "Chemise")), ["laundry", "fabric", "identity"])
    v("Laundry_Street_W400", lambda mb: linge(mb, 4.0, ("Serviette", "Drap", "Maillot", "Pantalon", "Drap", "Serviette"), h=0.0, poteaux=False), ["laundry", "fabric", "alley", "identity"])
    v("Laundry_Window_W160", linge_fenetre, ["laundry", "window"], opening="WL")
    for k, en in (("Parpaings", "BlockPile"), ("Carreaux", "TilePile"), ("Matelas", "Mattress")):
        v(f"Clutter_{en}", lambda mb, k=k: bassine_terrasse(mb, k), ["clutter", "roof"])
    a = Atelier(kit, "Awnings", etages="rdc", collision="none", placement="shop_top")
    T = ("TN_Fabric_Red", "TN_Fabric_Blue", "TN_Fabric_Green", "TN_Fabric_Stripes", "TN_Fabric_Beige", "TN_Fabric_White")
    for W in (2.4, 3.6):
        a(f"Folding_W{int(W * 100)}", lambda mb, W=W: store_banne(mb, W, 1.3, T[0]), ["awning", "toile", "folding", "identity"], width=W, projection=1.3, couleurs=teintes(*T))
    a("Basket_W160", lambda mb: corbeille(mb, 1.6, T[0]), ["awning", "basket", "toile"], width=1.6, projection=0.8, couleurs=teintes(*T))
    for en, W, av, cot in (("W400", 4.0, 2.6, False), ("W600", 6.0, 3.0, False), ("Winter_W400", 4.0, 2.6, True)):
        mb = MB()
        b = auvent_poteaux(mb, W, av, T[5], cotes=cot)
        kit.add("Awnings", f"Terrace_{en}", mb, tags=["awning", "terrace", "toile", "cafe", "identity"],
                meta=dict(width=W, projection=av, collision_boxes=b, etages="rdc", placement="facade_foot", style="goulette", standing="moyen", poids=1.0, couleurs=teintes(T[5], *T[:5])))
    a("ShadeSail_W400", voile, ["shade_sail", "toile", "alley"], width=4.0, placement="alley", couleurs=teintes(T[5], T[1], T[4]))
    a("Reed_W240", auvent_natte, ["awning", "reed", "identity"], width=2.4, projection=1.3)
    a("GlassMarquee_W200", auvent_verre, ["awning", "marquee", "glass", "wrought"], width=2.0, projection=1.1, style="italien")
    a("SheetLeanTo_W300", tonnelle_tole, ["awning", "sheet", "workshop"], width=3.0, projection=1.6)
