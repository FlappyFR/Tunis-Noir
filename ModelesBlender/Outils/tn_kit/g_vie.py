"""Vie de rue, chantier, ruines et repères de La Goulette (fort de grès, phare, gare, minaret, ancre, kiosque).

Pivot : au sol, au centre (modules de mur : bas-gauche, longueur vers +X). Aucun nom, aucune marque.
"""
import math

from .aides import brut, cadre, cercle, courbe, fer, pli, rnd_de, toile, tole, volute
from . import g_refaits as ref
from .neuf import Atelier, ancre, arc, mur_arc, teintes

PI = math.pi
D, G, MUR, TRIM, B = "TN_Metal_Dark", "TN_Metal_Galva", "TN_WallPaint", "TN_Plaster_Trim", "TN_Wood_Planks"
GRES, PIERRE = "TN_Stone_Cut", "TN_Stone_Rubble"


def pneu(mb, rx=0, rz=0):
    with mb.at(0, 0, 0, rx=rx):
        with mb.at(0, 0, 0, ry=rz):
            mb.scan("TN_Scan_pneu", (0.647, 0.176, 0.647), centre=True)


def anneau(mb, c, R, r, mat, axe="Y", n=18, seg=6):
    f = {"Y": lambda a: (c[0] + R * math.cos(a), c[1], c[2] + R * math.sin(a)), "Z": lambda a: (c[0] + R * math.cos(a), c[1] + R * math.sin(a), c[2])}[axe]
    mb.sweep([f(2 * PI * i / n) for i in range(n)], r, mat, seg=seg, closed=True)


# --------------------------------------------------------------------------- #
# Vie de rue
# --------------------------------------------------------------------------- #
def deux_roues(mb, kind):
    if kind == "Velo":
        m = "TN_Metal_Painted"
        for x in (-0.52, 0.52):
            anneau(mb, (x, 0, 0.33), 0.315, 0.018, "TN_Rubber")
            for i in range(9):
                a = 2 * PI * i / 9
                mb.rod((x, 0, 0.33), (x + 0.30 * math.cos(a), 0, 0.33 + 0.30 * math.sin(a)), 0.004, 0.004, G)
            mb.cyl((x, -0.04, 0.33), (x, 0.04, 0.33), 0.022, G, seg=8)
        P = dict(ar=(-0.52, 0, 0.33), pe=(-0.10, 0, 0.29), se=(-0.24, 0, 0.72), gu=(0.34, 0, 0.74), av=(0.52, 0, 0.33))
        for a, b in (("ar", "pe"), ("pe", "se"), ("ar", "se"), ("se", "gu"), ("pe", "gu"), ("gu", "av")):
            mb.cyl(P[a], P[b], 0.015, m, seg=7)
        mb.cyl((0.34, 0, 0.74), (0.31, 0, 0.92), 0.013, G, seg=7)
        mb.sweep([(0.22, -0.27, 0.92), (0.33, -0.18, 0.94), (0.31, 0, 0.93), (0.33, 0.18, 0.94), (0.22, 0.27, 0.92)], 0.012, G, seg=6)
        mb.cyl((-0.24, 0, 0.72), (-0.27, 0, 0.86), 0.013, G, seg=7)
        mb.prism([(-0.38, -0.08), (-0.38, 0.08), (-0.10, 0.02), (-0.10, -0.02)], 0.86, 0.90, "TN_Plastic_Black", plane="XY")
        mb.cyl((-0.10, -0.03, 0.29), (-0.10, 0.03, 0.29), 0.09, D, seg=12)
        for s in (-1, 1):
            mb.beam((-0.10, s * 0.05, 0.29), (-0.10 + s * 0.12, s * 0.05, 0.29 - s * 0.12), 0.014, 0.014, G)
            mb.box((-0.14 + s * 0.12, s * 0.05 - 0.04 + s * 0.04, 0.27 - s * 0.12), (-0.06 + s * 0.12, s * 0.05 + 0.04 + s * 0.04, 0.29 - s * 0.12), "TN_Plastic_Black")
        mb.beam((-0.15, 0.06, 0.28), (-0.30, 0.20, 0.0), 0.014, 0.014, G)
    else:                                                                       # vieille mobylette
        m = "TN_Metal_Painted"
        for x in (-0.55, 0.60):
            anneau(mb, (x, 0, 0.29), 0.255, 0.035, "TN_Rubber", seg=7)
            for i in range(8):
                a = 2 * PI * i / 8
                mb.rod((x, 0, 0.29), (x + 0.23 * math.cos(a), 0, 0.29 + 0.23 * math.sin(a)), 0.006, 0.006, G)
            mb.sweep([(x + 0.32 * math.cos(a), 0, 0.29 + 0.32 * math.sin(a)) for a in [0.3 + 2.4 * i / 7 for i in range(8)]], 0.045, m, seg=5)
        mb.sweep([(0.45, 0, 0.86), (0.28, 0, 0.45), (0.0, 0, 0.36), (-0.28, 0, 0.44), (-0.32, 0, 0.72)], 0.055, m, seg=8)
        for s in (-1, 1):
            mb.cyl((0.60, s * 0.06, 0.29), (0.44, s * 0.06, 0.88), 0.018, G, seg=7)
            mb.cyl((-0.55, s * 0.07, 0.29), (-0.33, s * 0.07, 0.66), 0.018, G, seg=7)
        mb.rbox((-0.22, -0.10, 0.18), (0.10, 0.10, 0.36), G, r=0.04, seg=2)
        mb.rbox((-0.50, -0.12, 0.72), (-0.08, 0.12, 0.82), "TN_Plastic_Black", r=0.04, seg=2)
        mb.sweep([(0.30, -0.30, 0.97), (0.40, -0.20, 1.0), (0.43, 0, 0.92), (0.40, 0.20, 1.0), (0.30, 0.30, 0.97)], 0.014, G, seg=6)
        mb.cyl((0.50, 0, 0.84), (0.60, 0, 0.84), 0.075, G, seg=12)
        mb.dome((0.60, 0, 0.84), 0.068, "TN_Glass_Frosted", normal=(1, 0, 0), h=0.03, seg=12, steps=2)
        mb.cyl((-0.15, -0.14, 0.20), (-0.62, -0.14, 0.24), 0.032, G, seg=8)
        mb.box((-0.78, -0.12, 0.66), (-0.52, 0.12, 0.68), G)


def objet(mb, kind):
    r = rnd_de(kind)
    if kind == "Ballon":
        ref.ballon(mb)
    elif kind == "But":                                                        # but de foot bricolé
        for x in (-1.2, 1.2):
            mb.cyl((x, 0, 0), (x, 0, 1.6), 0.035, "TN_Metal_White", seg=8)
            mb.cyl((x, 0, 1.6), (x, 0.7, 0), 0.022, "TN_Metal_White", seg=7)
        mb.cyl((-1.235, 0, 1.6), (1.235, 0, 1.6), 0.035, "TN_Metal_White", seg=8)
        def filet(u, t):                                                       # filet noué aux montants : il creuse au milieu et traîne en bas
            x = -1.2 + 2.4 * u
            c = math.sin(PI * u)
            return (x + 0.02 * math.sin(9 * t + 5 * u), 0.02 + 0.68 * t + 0.16 * c * math.sin(PI * min(1, t * 1.15)) + 0.012 * math.sin(14 * u + 6 * t), max(0.006, 1.58 * (1 - t) - 0.13 * c * math.sin(PI * t) + 0.05 * abs(math.sin(PI * 5 * u)) * (t < 0.01) * -1))
        mb.grid([[filet(i / 14, 1 - j / 8) for i in range(15)] for j in range(9)], "TN_Net")
        for x, s in ((-1.2, 1), (1.2, -1)):                                    # côtés
            mb.grid([[(x + s * 0.05 * math.sin(PI * a / 4) * math.sin(PI * j / 6), 0.70 * (1 - j / 6) * a / 4 + 0.0, 1.58 * j / 6) for a in range(5)] for j in range(7)], "TN_Net")
        for i in range(9):                                                     # attaches de ficelle
            mb.sweep([(-1.1 + i * 0.275 + 0.042 * math.cos(q), 0.0 + 0.042 * math.sin(q) * 0.2, 1.6 + 0.042 * math.sin(q)) for q in (0, 1.05, 2.1, 3.14, 4.2, 5.25)], 0.004, "TN_Rope", seg=4, closed=True, lod_max=0)
    elif kind == "Bassine":
        ref.bassine(mb)
    elif kind == "Kanoun":                                                     # brasero de terre et théière
        ref.kanoun(mb)
    elif kind == "Cartons":
        for x, y, z, w, d, h, a in ((-0.3, 0, 0, 0.5, 0.4, 0.4, 5), (0.28, 0.05, 0, 0.45, 0.45, 0.32, -8), (-0.22, 0.02, 0.4, 0.40, 0.32, 0.28, 14)):
            with mb.at(x, y, z, rz=a):
                mb.scan("TN_Scan_carton", (w, d, h))
        for s in (-1, 1):
            with mb.at(0.75, s * 0.12, 0.01, rz=20, rx=s * 5):
                mb.box((-0.25, -0.12, 0), (0.25, 0.12, 0.008), "TN_Cardboard")
    elif kind == "Jerricans":
        ref.jerricans(mb)
    elif kind == "Balai":
        ref.balai(mb)
    elif kind == "Chaussures":
        ref.tongs(mb)
    elif kind == "Canape":                                                     # canapé abandonné
        mb.scan("TN_Scan_canape", (1.90, 0.9223, 0.8555))
    elif kind == "Lave":                                                       # lave-linge hors d'usage
        ref.lave_linge(mb)
    elif kind == "Tele":
        mb.scan("TN_Scan_tele", (0.64, 0.485, 0.49))
        for s in (-1, 1):
            mb.rod((0, 0, 0.48), (s * 0.28, 0.05, 0.95), 0.006, 0.006, G)
    elif kind == "Pneus":
        for i in range(4):
            with mb.at(r.uniform(-0.04, 0.04), r.uniform(-0.04, 0.04), 0.09 + i * 0.176):
                pneu(mb, rx=90, rz=i * 47)
        with mb.at(0.58, 0.0, 0.30, ry=0, rx=-12):
            pneu(mb)
    elif kind == "Palette":
        for k in range(2):
            z = k * 0.145
            with mb.at(0, 0, z, rz=k * 4):
                for y in (-0.36, 0.0, 0.36):
                    mb.box((-0.6, y - 0.045, 0.0), (0.6, y + 0.045, 0.02), "TN_Wood_Raw")
                    for x in (-0.55, 0.0, 0.55):
                        mb.box((x - 0.05, y - 0.045, 0.02), (x + 0.05, y + 0.045, 0.10), "TN_Wood_Raw")
                for i in range(7):
                    x = -0.6 + i * 0.1834
                    mb.box((x, -0.4, 0.10), (x + 0.10, 0.4, 0.122), "TN_Wood_Raw")
    elif kind == "Touret":
        ref.touret(mb)
    elif kind == "Poussette":                                                  # caddie de marché à roulettes
        ref.caddie(mb)
    elif kind == "Cartes":                                                     # partie de cartes sur une caisse
        ref.cartes(mb)
    elif kind == "Jarre":                                                      # jarre à eau sur trépied
        ref.jarre(mb)


# --------------------------------------------------------------------------- #
# Chantier
# --------------------------------------------------------------------------- #
def sac_ciment(mb):
    with mb.at(0, 0, 0, rz=90):
        mb.scan("TN_Scan_ciment", (0.40, 0.54, 0.135))


def chantier(mb, kind):
    r = rnd_de("chantier" + kind)
    if kind == "Echafaudage":                                                  # travée de 2,5 m sur 2 niveaux
        for x in (0.0, 2.5):
            for y in (-0.8, 0.0):
                mb.tube((x, y, 0.05), (x, y, 4.2), 0.024, G, step=1.4)
                mb.box((x - 0.07, y - 0.07, 0), (x + 0.07, y + 0.07, 0.012), D)
            for z in (0.4, 2.0, 4.0):
                mb.tube((x, -0.8, z), (x, 0.0, z), 0.020, G, step=1)
        for z in (2.0, 4.0):
            for i in range(3):
                mb.box((-0.1, -0.78 + i * 0.26, z + 0.02), (2.6, -0.54 + i * 0.26, z + 0.06), B)
            for dz in (0.5, 1.0):
                if z + dz < 4.3:
                    mb.tube((0, -0.8, z + dz), (2.5, -0.8, z + dz), 0.020, G, step=1.3)
        mb.tube((0, -0.8, 0.2), (2.5, -0.8, 1.95), 0.018, G, step=1.5)
        mb.tube((2.5, -0.8, 2.1), (0, -0.8, 3.95), 0.018, G, step=1.5)
    elif kind == "Betonniere":
        ref.betonniere(mb)
    elif kind == "Brouette":
        def tour(x0, x1, ya, yb, za, zb, c):                              # caisse emboutie : coins ronds, plus large en haut ; a : côté poignées, b : côté roue
            out = []
            for cx, cy, sx, sy, sens in ((x0, -ya, 1, 1, 1), (x1, -yb, -1, 1, -1), (x1, yb, -1, -1, 1), (x0, ya, 1, -1, -1)):
                for k in (0, 1, 2, 3) if sens > 0 else (3, 2, 1, 0):
                    t = PI / 6 * k
                    x = cx + sx * c * (1 - math.cos(t))
                    out.append((x, cy + sy * c * (1 - math.sin(t)), za + (zb - za) * (x - x0) / (x1 - x0)))
            return out + out[:1]
        A, C, H = tour(-0.30, 0.28, 0.175, 0.135, 0.300, 0.300, 0.05), tour(-0.325, 0.31, 0.205, 0.165, 0.325, 0.325, 0.07), tour(-0.409, 0.469, 0.309, 0.269, 0.600, 0.626, 0.09)
        mb.grid([A, C, H], "TN_Metal_Green", thick=0.005, entier=True)
        mb.raw([(x, y, 0.3005) for x, y, _ in A[:-1]] + [(x, y, 0.306) for x, y, _ in A[:-1]], [tuple(range(15, -1, -1)), tuple(range(16, 32))], ["TN_Metal_Green"] * 2)
        mb.sweep(H, 0.0095, "TN_Metal_Green", seg=6)                      # bord roulé
        for s in (-1, 1):
            mb.sweep([(0.58, s * 0.062, 0.19)] + courbe([(0.40, s * 0.13, 0.265), (0.25, s * 0.185, 0.284), (-0.33, s * 0.24, 0.286), (-0.62, s * 0.262, 0.41), (-0.95, s * 0.27, 0.565)], 2), 0.016, D, seg=7)
            mb.tube((-0.82, s * 0.267, 0.504), (-0.955, s * 0.27, 0.5675), 0.021, "TN_Rubber", seg=8)      # poignée de caoutchouc
            mb.sweep(courbe([(-0.24, s * 0.232, 0.285), (-0.34, s * 0.238, 0.05), (-0.37, s * 0.238, 0.014), (-0.45, s * 0.238, 0.014)], 2), 0.013, D, seg=6)
        mb.tube((-0.29, -0.235, 0.17), (-0.29, 0.235, 0.17), 0.010, D, seg=6)
        mb.tube((0.58, -0.075, 0.19), (0.58, 0.075, 0.19), 0.011, "TN_Metal_Painted", seg=7)
        with mb.at(0.58, 0, 0.19, rx=90):                                  # pneu gonflé sur jante de tôle, moyeu
            mb.lathe([(0.118, -0.030), (0.142, -0.043), (0.168, -0.040), (0.185, -0.022), (0.19, 0.0), (0.185, 0.022), (0.168, 0.040), (0.142, 0.043), (0.118, 0.030)], "TN_Rubber", seg=22, cap0=False, cap1=False)
            for q in (-1, 1):
                L = [(0.121, 0.032 * q), (0.113, 0.030 * q), (0.105, 0.012 * q), (0.040, 0.010 * q), (0.032, 0.034 * q), (0.0, 0.036 * q)]
                mb.lathe(L if q > 0 else L[::-1], "TN_Metal_White", seg=16, cap0=False, cap1=False)
    elif kind in ("Sable", "Gravier"):
        (ref.tas_sable if kind == "Sable" else ref.tas_gravier)(mb)
    elif kind == "Briques":
        ref.palette_briques(mb, lambda m: objet(m, "Palette"))
    elif kind == "Ciment":
        for k in range(4):                                                     # sacs jetés les uns sur les autres : décalés, retournés, écrasés par ceux du dessus
            for i in range(2):
                with mb.at((i - 0.5) * 0.55 + (0.055 if k % 2 else -0.035) * (1 if i else 0.6) + r.uniform(-0.02, 0.02), r.uniform(-0.045, 0.045), k * 0.126 - 0.004 * k, rz=r.uniform(-9, 9) + 180 * ((i + k) % 2), ry=r.uniform(-2.5, 2.5) + (3.5 if i else -3.5) * (k > 1), rx=r.uniform(-2, 2)):
                    sac_ciment(mb)
        with mb.at(0.75, -0.1, 0, rz=30):
            sac_ciment(mb)
    elif kind == "Fers":
        for i in range(16):
            y, z = (i % 6) * 0.035 - 0.09, 0.02 + (i // 6) * 0.03
            mb.cyl((-1.5 + r.uniform(-0.1, 0.1), y, z), (1.5 + r.uniform(-0.1, 0.1), y + r.uniform(-0.02, 0.02), z), 0.009, "TN_Rust", seg=5)
        for x in (-0.8, 0.8):
            anneau_x = [(x, -0.11, 0.0), (x, -0.11, 0.10), (x, 0.11, 0.10), (x, 0.11, 0.0)]
            mb.sweep(anneau_x, 0.006, G, seg=4, closed=True)
    elif kind == "Etais":
        for i in range(5):
            x = i * 0.35 - 0.7
            with mb.at(x, 0, 0, rx=r.uniform(-9, -6)):
                mb.cyl((0, 0, 0), (0, 0, 1.6), 0.028, "TN_Metal_Red", seg=8)
                mb.cyl((0, 0, 1.6), (0, 0, 2.6), 0.021, G, seg=8)
                mb.box((-0.06, -0.06, 2.6), (0.06, 0.06, 2.61), G)
                mb.box((-0.06, -0.06, 0), (0.06, 0.06, 0.01), "TN_Metal_Red")
    elif kind == "Planches":
        for i in range(12):
            with mb.at(0, (i % 4) * 0.22 - 0.33, (i // 4) * 0.045, rz=r.uniform(-1.5, 1.5)):
                mb.box((-1.25, 0, 0), (1.25, 0.2, 0.04), "TN_Wood_Raw")
    elif kind == "Cone":
        mb.box((-0.18, -0.18, 0), (0.18, 0.18, 0.03), "TN_Plastic_Orange")
        for z0, z1, m in ((0.03, 0.20, "TN_Plastic_Orange"), (0.20, 0.32, "TN_Plastic_White"), (0.32, 0.42, "TN_Plastic_Orange"), (0.42, 0.52, "TN_Plastic_White"), (0.52, 0.68, "TN_Plastic_Orange")):
            q = lambda z: 0.135 - 0.115 * (z - 0.03) / 0.65
            mb.lathe([(q(z0), z0), (q(z1), z1)], m, seg=14, cap0=False, cap1=z1 > 0.6)
    elif kind == "Benne":
        ref.benne(mb)
    elif kind == "Palissade":                                                  # palissade de chantier
        ref.palissade(mb)
    elif kind == "Echelle":
        with mb.at(0, 0, 0, rx=-14):
            for x in (-0.2, 0.2):
                mb.beam((x, 0, 0), (x, 0, 3.0), 0.06, 0.03, "TN_Wood_Raw")
            for i in range(9):
                mb.cyl((-0.2, 0, 0.3 + i * 0.31), (0.2, 0, 0.3 + i * 0.31), 0.015, "TN_Wood_Raw", seg=6)
    elif kind == "Treuil":                                                     # palan de terrasse et seau
        for s in (-1, 1):
            mb.beam((s * 0.35, 0.7, 0), (0, 0.1, 1.5), 0.05, 0.05, G)
        mb.beam((0, 0.9, 1.42), (0, -0.9, 1.55), 0.06, 0.06, G)
        anneau(mb, (0, -0.85, 1.42), 0.09, 0.016, D)
        mb.box((-0.18, 0.62, 1.20), (0.18, 0.92, 1.40), "TN_Concrete")
        mb.tube((0.0, -0.94, 1.42), (0.0, -0.94, -1.2), 0.008, "TN_Rope", seg=5, step=1)
        with mb.at(0, -0.94, -1.62):
            mb.lathe([(0.11, 0), (0.15, 0.28), (0.155, 0.28), (0.14, 0.26), (0.10, 0.02), (0.0, 0.02)], "TN_Rubber", seg=14, cap1=False)
            mb.sweep([(-0.15, 0, 0.27), (0, 0, 0.44), (0.15, 0, 0.27)], 0.006, G, seg=4)


# --------------------------------------------------------------------------- #
# Ruines
# --------------------------------------------------------------------------- #
def _mur_casse(mb, pts, e, mat, r):
    """Mur ruiné : profil supérieur déchiqueté (x, z), épaisseur e, deux couches (enduit écaillé, coeur)."""
    L = pts[-1][0]
    mb.slab([(0, 0), (L, 0)] + pts[::-1], 0.0, e, mat)


def ruine(mb, kind):
    r = rnd_de("ruine" + kind)
    if kind in ("Haut", "Bas"):
        h0 = 2.9 if kind == "Haut" else 1.3
        n = 14
        pts = [(3.0 * i / n, max(0.35, h0 * (1 - 0.55 * (i / n) ** 1.6) + r.uniform(-0.16, 0.16))) for i in range(n + 1)]
        _mur_casse(mb, pts, 0.28, "TN_Wall_Damaged", r)
        for i in range(n):
            x0, z0 = pts[i]
            x1, z1 = pts[i + 1]
            if r.random() < 0.7:
                mb.box((x0 + 0.02, 0.04, min(z0, z1) - 0.05), (x1 - 0.02, 0.24, min(z0, z1) + r.uniform(0.04, 0.16)), "TN_Brick_Old")
    elif kind == "Baie":                                                       # pan de mur avec baie vide
        h = [3.1, 3.2, 2.9, 3.05, 2.7, 2.5, 2.55, 2.1, 1.9]
        haut = [(3.0 * i / 8, z) for i, z in enumerate(h)]
        mb.slab([(0, 0), (0.9, 0), (0.9, 3.0), (0.0, 3.1)], 0, 0.28, "TN_Wall_Damaged")
        mb.slab([(2.1, 0), (3.0, 0), (3.0, 1.9), (2.55, 2.1), (2.1, 2.5)], 0, 0.28, "TN_Wall_Damaged")
        mb.slab([(0.9, 0), (2.1, 0), (2.1, 0.9), (0.9, 0.9)], 0, 0.28, "TN_Wall_Damaged")
        mb.slab([(0.9, 2.2), (2.1, 2.2), (2.1, 2.5), (1.5, 2.72), (0.9, 3.0)], 0, 0.28, "TN_Wall_Damaged")
        mb.box((0.84, -0.03, 0.86), (2.16, 0.31, 0.92), "TN_Concrete")
        mb.box((0.9, 0.08, 2.12), (2.1, 0.20, 2.2), B)
    elif kind in ("GravatsS", "GravatsL"):
        ref.gravats(mb, kind == "GravatsL")
    elif kind == "Dalle":                                                      # dalle effondrée, fers tordus
        ref.dalle_tombee(mb)
    elif kind == "Poteau":
        ref.cale(mb, (0.8094, 0.4585, 2.2532), ref.poteau_casse)
    elif kind == "Charpente":                                                  # poutres et tuiles tombées
        ref.charpente_tombee(mb)
    elif kind == "Arche":                                                      # arc de pierre isolé
        mur_arc(mb, 0.0, 2.6, 0.0, 3.0, 0.055, 0.40, 1.6, 1.7, "Plein", "TN_Stone_Rubble")
        pts = arc("Plein", 1.3, 1.7, 1.6, 13)
        for i, (a, b) in enumerate(zip(pts, pts[1:])):                          # claveaux taillés, un peu inégaux, clé plus haute
            k = 1.36 + (0.10 if i == 6 else 0.03 * ((i * 5) % 3 - 1))
            o = lambda q: (1.3 + (q[0] - 1.3) * k, 1.7 + (q[1] - 1.7) * k)
            e = 0.002
            mb.slab([a, b, o(b), o(a)], 0.024 - 0.008 * (i % 3), 0.43, GRES)
        for s in (0, 1):                                                       # piédroits en besace et sommier
            for k in range(4):
                w = 0.44 if k % 2 else 0.30
                x = (0.5 - w, 0.5) if s == 0 else (2.1, 2.1 + w)
                mb.box((x[0], 0.022, k * 0.40 + 0.004), (x[1], 0.43, k * 0.40 + 0.396), GRES)
            mb.box((0.02 if s == 0 else 2.06, 0.0, 1.60), (0.54 if s == 0 else 2.58, 0.45, 1.70), GRES)
        x = 0.0
        for i, (w, h) in enumerate(((0.34, 0.16), (0.46, 0.24), (0.40, 0.11), (0.52, 0.22), (0.30, 0.08), (0.36, 0.05))):      # arase ruinée : assise brisée, de plus en plus basse
            mb.box((x + 0.004, 0.065 + 0.01 * (i % 2), 3.0), (min(2.6, x + w) - 0.004, 0.395 - 0.012 * (i % 3), 3.0 + h * (0.98 if i != 1 else 1.0)), "TN_Stone_Rubble")
            x += w


# --------------------------------------------------------------------------- #
# Repères de la ville (modules)
# --------------------------------------------------------------------------- #
def fort(mb, kind):
    r = rnd_de("fort" + kind)
    if kind == "Mur":                                                          # rempart en grès, fruit et cordon
        mb.prism([(-0.55, 0), (1.2, 0), (1.2, 6.0), (0.0, 6.0)], 0, 4.0, PIERRE, plane="YZ")
        mb.cyl((0, -0.04, 6.05), (4.0, -0.04, 6.05), 0.12, GRES, seg=8)
        mb.box((0, 0, 6.0), (4.0, 0.6, 7.1), PIERRE)
        mb.box((1.6, -0.02, 6.35), (2.4, 0.62, 7.1), GRES)
    elif kind == "Tour":
        mb.lathe([(3.4, 0), (2.7, 6.0), (2.85, 6.08), (2.85, 6.2), (2.7, 6.28), (2.7, 7.2)], PIERRE, seg=20)
        for i in range(10):
            with mb.at(0, 0, 7.2, rz=36 * i):
                A = [math.radians(-90 - 9.6 + 19.2 * k / 4) for k in range(5)]      # merlon qui suit l'arrondi de la tour
                mb.prism([(2.70 * math.cos(a), 2.70 * math.sin(a)) for a in A] + [(2.2 * math.cos(a), 2.2 * math.sin(a)) for a in A[::-1]], 0, 0.7, PIERRE, plane="XY")
    elif kind == "Porte":                                                      # porte du fort, arc et bossages
        mur_arc(mb, 0.0, 5.0, 0.0, 6.0, 0.0, 1.2, 2.8, 2.6, "Plein", PIERRE, n=21)
        pts = arc("Plein", 2.5, 2.6, 2.8, 21)
        for i, (a, b) in enumerate(zip(pts, pts[1:])):
            k = 1.28
            o = lambda q: (2.5 + (q[0] - 2.5) * k, 2.6 + (q[1] - 2.6) * k)
            mb.slab([a, b, o(b), o(a)], -0.12, 0.05, GRES)                 # même saillie partout : une pierre en retrait ouvrait une fente noire
        for s in (0, 1):
            for k in range(6):
                x0 = 0.72 if s == 0 else 3.9
                w = 0.38 if k % 2 else 0.30
                mb.box(((1.1 - w) if s == 0 else 3.9, -0.09, k * 0.43 + 0.01), (1.1 if s == 0 else 3.9 + w, 0.05, k * 0.43 + 0.42), GRES)
        mb.box((-0.05, -0.12, 5.7), (5.05, 0.0, 5.95), GRES)
        mb.box((1.9, -0.06, 4.75), (3.1, 0.0, 5.5), "TN_Marble_White")
    elif kind == "Echauguette":
        mb.lathe([(0.05, -1.1), (0.55, -0.3), (0.75, 0.0), (0.75, 2.1), (0.85, 2.15), (0.85, 2.25)], PIERRE, seg=28)
        mb.lathe([(0.80 * math.cos(PI / 2 * i / 7), 2.25 + 0.85 * math.sin(PI / 2 * i / 7)) for i in range(8)], PIERRE, seg=28, cap0=False)
        for i in range(3):
            with mb.at(0, 0, 0, rz=-60 + 60 * i):
                mb.box((-0.045, -0.757, 0.98), (0.045, -0.68, 1.55), "TN_Plastic_Black")
                for a, b in (((-0.17, 0.86), (0.17, 0.98)), ((-0.17, 1.55), (0.17, 1.70)), ((-0.17, 0.98), (-0.045, 1.55)), ((0.045, 0.98), (0.17, 1.55))):      # meurtrière : quatre pierres ébrasées autour de la fente
                    mb.box((a[0], -0.80, a[1]), (b[0], -0.66, b[1]), GRES)
    elif kind == "Canon":
        ref.canon(mb)


def phare(mb):
    """Petit phare de jetée blanc à bandes rouges."""
    mb.lathe([(1.5, 0), (1.5, 0.5), (1.3, 0.55)], "TN_Stone_Cut", seg=20)
    q = lambda z: 1.05 - 0.40 * (z - 0.55) / 6.0
    for i in range(6):
        z0, z1 = 0.55 + i, 1.55 + i
        mb.lathe([(q(z0), z0), (q(z1), z1)], "TN_Paint_Red" if i % 2 else "TN_Paint_White", seg=20, cap0=False, cap1=False)
    mb.lathe([(0.65, 6.55), (1.05, 6.70), (1.05, 6.82), (0.0, 6.82)], "TN_Paint_White", seg=20, cap0=False, cap1=False)
    for i in range(12):
        a = 2 * PI * i / 12
        mb.rod((0.98 * math.cos(a), 0.98 * math.sin(a), 6.82), (0.98 * math.cos(a), 0.98 * math.sin(a), 7.75), 0.03, 0.03, "TN_Metal_Red")
        if i % 2 == 0:
            mb.rod((0.55 * math.cos(a), 0.55 * math.sin(a), 6.82), (0.55 * math.cos(a), 0.55 * math.sin(a), 8.1), 0.05, 0.05, "TN_Metal_Red")
    for z in (7.3, 7.75):
        anneau(mb, (0, 0, z), 0.98, 0.022, "TN_Metal_Red", "Z", 20, 6)
    mb.lathe([(0.53, 6.95), (0.53, 8.05)], "TN_Glass", seg=12, smooth=False, cap0=False, cap1=False)
    mb.lathe([(0.12, 6.82), (0.12, 7.2), (0.22, 7.3), (0.24, 7.55), (0.20, 7.75), (0.0, 7.8)], "TN_Light_Emissive", seg=12)
    mb.lathe([(0.72, 8.05), (0.70, 8.14), (0.25, 8.55), (0.10, 8.65), (0.10, 8.78), (0.0, 8.85)], "TN_Paint_Red", seg=16)
    for x in (-0.42, 0.34):                                                # porte en planches dans un cadre de pierre
        mb.box((x, -1.12, 0.55), (x + 0.08, -0.86, 2.42), "TN_Stone_Cut")
    mb.box((-0.42, -1.12, 2.42), (0.42, -0.80, 2.5), "TN_Stone_Cut")
    for i in range(5):
        mb.box((-0.34 + 0.136 * i, -1.075, 0.57), (-0.34 + 0.136 * (i + 1) - 0.004, -0.90, 2.42), "TN_Door_Paint")
    for z in (0.95, 2.0):
        mb.box((-0.33, -1.087, z), (0.18, -1.075, z + 0.05), "TN_Metal_Dark")
    mb.box((0.25, -1.10, 1.42), (0.28, -1.075, 1.56), "TN_Metal_Dark")
    return [ancre("Feu", "light", (0, 0, 7.5))]


def monument(mb, kind):
    if kind == "Ancre":                                                        # ancre dans un bassin rond, rond-point
        mb.lathe([(2.46, 0), (2.46, 0.075), (2.42, 0.09)], "TN_Marble_White", seg=72, cap0=False, cap1=False)      # socle, parement de carreaux, margelle arrondie
        mb.lathe([(2.41, 0.085), (2.41, 0.50)], "TN_Tile_Blue", seg=72, cap0=False, cap1=False)
        mb.lathe([(2.41, 0.495), (2.485, 0.51), (2.50, 0.53), (2.50, 0.60), (2.485, 0.62), (2.17, 0.62), (2.15, 0.60), (2.15, 0.50)], "TN_Marble_White", seg=72, cap0=False, cap1=False)
        mb.lathe([(2.155, 0.505), (2.155, 0.20)], "TN_Tile_Blue", seg=72, cap0=False, cap1=False)
        mb.lathe([(2.16, 0.42), (0.0, 0.42)], "TN_Water", seg=32, cap0=False, cap1=False)
        mb.raw([(2.17 * math.cos(2 * PI * i / 32), 2.17 * math.sin(2 * PI * i / 32), 0.20) for i in range(32)], [tuple(range(32))], ["TN_Tile_Blue"])      # fond du bassin : l'eau du jeu sera transparente
        r = rnd_de("rocher ancre")                                             # rocaille : blocs posés les uns sur les autres
        for i in range(17):
            a, q = 2.39996 * i, (0.78, 0.50, 0.12)[(i > 7) + (i > 13)]
            s = r.uniform(0.62, 0.80)
            with mb.at(q * math.cos(a), q * math.sin(a), (0.20, 0.50, 0.74)[(i > 7) + (i > 13)], rz=r.uniform(0, 360), rx=r.uniform(-12, 12)):
                mb.scan("TN_Scan_rocher", (s, s * r.uniform(0.70, 0.90), r.uniform(0.34, 0.46)))
        import mathutils
        mb.stack.append(mb.stack[-1] @ mathutils.Matrix.Translation((0, 0, 0.85)) @ mathutils.Matrix.Rotation(math.radians(16), 4, "Y") @ mathutils.Matrix.Scale(1.9, 4))
        ref.ancre_marine(mb, 0.135, "TN_Metal_Dark", "TN_Metal_Dark")
        mb.stack.pop()
    elif kind == "Kiosque":                                                    # kiosque à musique
        mb.lathe([(2.6, 0), (2.6, 0.75), (2.7, 0.78), (2.7, 0.88)], "TN_Stone_Cut", seg=8, smooth=False)
        for i in range(8):
            a = 2 * PI * i / 8
            c, s = math.cos(a), math.sin(a)
            with mb.at(2.4 * c, 2.4 * s, 0.88):
                mb.lathe([(0.09, 0), (0.09, 0.12), (0.055, 0.18), (0.045, 2.5), (0.09, 2.62), (0.09, 2.7)], "TN_Metal_White", seg=9)
            b = 2 * PI * (i + 1) / 8
            if i != 5:
                for z in (1.75, 1.1):
                    mb.beam((2.4 * c, 2.4 * s, z), (2.4 * math.cos(b), 2.4 * math.sin(b), z), 0.04, 0.04, "TN_Metal_White")
                for k in range(1, 9):
                    t = k / 9
                    x, y = 2.4 * (c + (math.cos(b) - c) * t), 2.4 * (s + (math.sin(b) - s) * t)
                    mb.rod((x, y, 1.1), (x, y, 1.75), 0.016, 0.016, "TN_Metal_White")
        toit = [(2.55, 3.5), (2.75, 3.58), (2.75, 3.74), (1.4, 4.45), (0.45, 4.9), (0.42, 5.1), (0.0, 5.45)]
        mb.lathe(toit, "TN_Metal_Green", seg=8, smooth=False)
        for i in range(8):                                                      # arêtiers et joints debout du zinc, lambrequin découpé sous la rive
            a, b = 2 * PI * i / 8, 2 * PI * (i + 1) / 8
            for k in range(5):
                t = k / 5
                q = lambda R, z: (R * (math.cos(a) + (math.cos(b) - math.cos(a)) * t), R * (math.sin(a) + (math.sin(b) - math.sin(a)) * t), z + 0.006)
                bout = (0.45, 4.9) if k == 0 else (1.4, 4.45) if k in (1, 4) else (0.95, 4.664)
                P = [q(2.715, 3.745), q(1.4, 4.45)] + ([q(*bout)] if bout != (1.4, 4.45) else [])
                e = 0.045 if k == 0 else 0.022
                for m, n in zip(P, P[1:]):
                    mb.beam(m, n, e, e, "TN_Metal_Green")
                m, n = [tuple(2.70 * (u + (w - u) * (k + d) / 5) for u, w in ((math.cos(a), math.cos(b)), (math.sin(a), math.sin(b)))) for d in (0.04, 0.96)]
                h = tuple((x + y) / 2 for x, y in zip(m, n))
                mb.raw([(m[0], m[1], 3.56), (n[0], n[1], 3.56), (n[0], n[1], 3.46), (h[0], h[1], 3.36), (m[0], m[1], 3.46)], [(0, 4, 3, 2, 1), (0, 1, 2, 3, 4)], ["TN_Metal_White"] * 2, lod_max=1)
        with mb.at(0, -2.75, 0):
            for i in range(4):
                mb.box((-0.8, -1.2 + i * 0.3, 0), (0.8, -0.0, 0.22 * (i + 1)), "TN_Stone_Cut")
    elif kind == "Scene":                                                      # estrade de pierre de l'esplanade
        mb.box((-4.0, -2.5, 0), (4.0, 2.5, 0.75), "TN_Stone_Cladding")
        mb.box((-4.1, -2.6, 0.75), (4.1, 2.6, 0.85), "TN_Marble_White")
        for i in range(3):
            mb.box((-1.5, -2.6 - 0.32 * (3 - i), 0), (1.5, -2.6 - 0.32 * (2 - i), 0.21 * (i + 1)), "TN_Marble_White")
        for s in (-1, 1):
            X = s * 3.7                                                        # piliers de pierre : socle, fût à tables creuses, astragale, corniche à deux ressauts, boule
            for w, z0, z1, m in ((0.32, 0.85, 1.10, GRES), (0.28, 1.10, 1.16, TRIM), (0.23, 1.16, 3.20, "TN_Stone_Cladding"), (0.26, 3.20, 3.27, TRIM), (0.23, 3.27, 3.45, "TN_Stone_Cladding"), (0.28, 3.45, 3.53, TRIM), (0.32, 3.53, 3.62, TRIM)):
                mb.box((X - w, 2.15 - w, z0), (X + w, 2.15 + w, z1), m)
            for z0, z1 in ((1.28, 1.34), (3.02, 3.08)):
                mb.box((X - 0.18, 2.15 - 0.245, z0), (X + 0.18, 2.15 - 0.23, z1), TRIM, lod_max=1)
            for d in (-0.18, 0.13):
                mb.box((X + d, 2.15 - 0.245, 1.34), (X + d + 0.05, 2.15 - 0.23, 3.02), TRIM, lod_max=1)
            brut(mb, [(X - 0.30, 1.85, 3.62), (X + 0.30, 1.85, 3.62), (X + 0.30, 2.45, 3.62), (X - 0.30, 2.45, 3.62), (X, 2.15, 3.72)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (3, 2, 1, 0)], TRIM)
    elif kind == "Mat":                                                        # mât et drapeau rouge au croissant
        mb.lathe([(0.7, 0), (0.7, 0.2), (0.45, 0.22), (0.45, 0.42), (0.12, 0.44), (0.10, 0.9)], "TN_Marble_White", seg=8, smooth=False)
        mb.sweep([(0, 0, 0.4), (0, 0, 4.0), (0, 0, 8.5)], 0.055, "TN_Metal_White", seg=9, r_end=0.03)
        mb.dome((0, 0, 8.49), 0.07, "TN_Metal_Brass", normal=(0, 0, 1), h=0.18, seg=12, steps=3)
        y = lambda x: 0.14 * math.sin(x * 3.6) * min(1.0, x)
        mb.grid([[(0.05 + 1.95 * i / 14, y(1.95 * i / 14), 7.05 + 1.35 * j / 4 - 0.05 * (i / 14)) for i in range(15)] for j in range(5)], "TN_Fabric_Red", thick=0.004)
        noeuds = [0.05 + 1.95 * i / 14 for i in range(15)]                 # plis de la toile : le disque, le croissant et l'étoile sont coupés aux mêmes endroits, ils épousent le tissu
        ys = [y(q - 0.05) for q in noeuds]

        def toile(px):
            i = min(13, max(0, int((px - 0.05) / 1.95 * 14)))
            t = (px - noeuds[i]) / (noeuds[i + 1] - noeuds[i])
            return ys[i] * (1 - t) + ys[i + 1] * t

        def bande(poly, x0, x1):                                           # part d'un contour convexe entre deux plis
            for bord, sens in ((x0, 1), (x1, -1)):
                out = []
                for (ax, az), (bx, bz) in zip(poly, poly[1:] + poly[:1]):
                    da, db = sens * (ax - bord), sens * (bx - bord)
                    if da >= 0:
                        out.append((ax, az))
                    if (da > 1e-9 and db < -1e-9) or (da < -1e-9 and db > 1e-9):
                        t = da / (da - db)
                        out.append((bord, az + (bz - az) * t))
                poly = out
                if len(poly) < 3:
                    return []
            q = [v for i, v in enumerate(poly) if math.hypot(v[0] - poly[i - 1][0], v[1] - poly[i - 1][1]) > 1e-5]
            return q if len(q) > 2 else []
        for s, ecart in ((-1, 0.0), (1, 0.004)):
            def plaque(pts, mat, dy):
                for x0, x1 in zip(noeuds, noeuds[1:]):
                    q = bande(list(pts), x0, x1)
                    if q:
                        n = len(q)
                        aire = sum(q[i - 1][0] * q[i][1] - q[i][0] * q[i - 1][1] for i in range(n))
                        ordre = tuple(range(n)) if (aire > 0) == (s < 0) else tuple(range(n - 1, -1, -1))
                        mb.raw([(px, toile(px) + s * (dy + ecart), pz) for px, pz in q], [ordre], [mat])
            plaque(cercle(1.02, 7.70, 0.34, 28)[:-1], "TN_Fabric_White", 0.003)
            tr = 1.2175                                                    # pointes du croissant : là où les deux cercles se croisent
            a0, a1 = math.acos((tr - 1.0) / 0.25), math.acos((tr - 1.06) / 0.20)
            R = [(1.0 + 0.25 * math.cos(a), 7.70 + 0.25 * math.sin(a)) for a in [a0 + (2 * PI - 2 * a0) * i / 18 for i in range(19)]]
            I = [(1.06 + 0.20 * math.cos(a), 7.70 + 0.20 * math.sin(a)) for a in [a1 + (2 * PI - 2 * a1) * i / 18 for i in range(19)]]
            for i in range(18):
                plaque([R[i], R[i + 1], I[i + 1], I[i]], "TN_Fabric_Red", 0.006)
            st = [(1.09 + (0.13 if i % 2 == 0 else 0.05) * math.cos(PI + PI * i / 5), 7.70 + (0.13 if i % 2 == 0 else 0.05) * math.sin(PI + PI * i / 5)) for i in range(10)]
            for i in range(0, 10, 2):
                plaque([(1.09, 7.70), st[i - 1], st[i], st[(i + 1) % 10]], "TN_Fabric_Red", 0.006)
    elif kind == "Obelisque":
        mb.box((-1.0, -1.0, 0), (1.0, 1.0, 0.25), "TN_Marble_White")
        mb.box((-0.7, -0.7, 0.25), (0.7, 0.7, 1.35), "TN_Marble_White")
        mb.box((-0.55, -0.71, 0.45), (0.55, -0.70, 1.15), "TN_Marble_Dark")
        a, b = 0.42, 0.26
        brut(mb, [(-a, -a, 1.35), (a, -a, 1.35), (a, a, 1.35), (-a, a, 1.35), (-b, -b, 4.6), (b, -b, 4.6), (b, b, 4.6), (-b, b, 4.6), (0, 0, 5.05)],
             [(0, 3, 2, 1), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 8), (5, 6, 8), (6, 7, 8), (7, 4, 8)], "TN_Marble_White")


def gare(mb, kind):
    if kind == "Abri":                                                         # abri de quai bleu et blanc
        for x in (0.4, 3.0, 5.6):
            mb.box((x - 0.07, -0.07, 0), (x + 0.07, 0.07, 2.9), "TN_Metal_Painted")
            for s in (-1, 1):
                mb.beam((x, 0, 2.5), (x, s * 1.3, 3.05), 0.07, 0.07, "TN_Metal_Painted")
        for s in (-1, 1):
            brut(mb, [(0, 0, 2.92), (6.0, 0, 2.92), (6.0, s * 1.6, 3.18), (0, s * 1.6, 3.18), (0, 0, 3.0), (6.0, 0, 3.0), (6.0, s * 1.6, 3.26), (0, s * 1.6, 3.26)],
                 [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "TN_Paint_White")
            mb.box((0, min(s * 1.58, s * 1.62), 3.12), (6.0, max(s * 1.58, s * 1.62), 3.30), "TN_Metal_Painted")
        mb.box((0.9, -0.25, 0.42), (2.5, 0.25, 0.47), "TN_Wood_Sky")
        for x in (1.1, 2.3):
            mb.box((x - 0.04, -0.2, 0), (x + 0.04, 0.2, 0.42), "TN_Metal_Painted")
        return [ancre("Texte", "sign_text", (3.0, -1.63, 3.21), width=3.0, height=0.14)]
    if kind == "Quai":
        mb.box((0, 0, 0), (4.0, 3.0, 0.85), "TN_Concrete")
        mb.box((0, -0.08, 0.85), (4.0, 0.42, 0.95), "TN_Stone_Cut")
        mb.box((0, 0.42, 0.85), (4.0, 3.0, 0.95), "TN_Tile_Floor")
        mb.box((0, 0.55, 0.95), (4.0, 0.65, 0.953), "TN_Paint_Yellow")
        return
    if kind == "Voie":                                                         # 3 m de voie métrique, ballast
        r = rnd_de("ballast")                                                   # ballast bosselé, creusé entre les traverses, pierres libres sur le dessus et les talus
        prof = [(-1.3, -0.25), (-1.12, -0.13), (-0.95, -0.03), (-0.62, -0.02), (-0.30, -0.035), (0.0, -0.045), (0.30, -0.035), (0.62, -0.02), (0.95, -0.03), (1.12, -0.13), (1.3, -0.25)]
        n = 20
        mb.grid([[(3.0 * i / n, y, z + (0.0 if j in (0, 10) else (r.uniform(-0.018, 0.018) if 0 < i < n else 0.0))) for i in range(n + 1)] for j, (y, z) in enumerate(prof)], "TN_Rubble")
        for x in (0.0, 3.0):
            mb.raw([(x, y, z) for y, z in prof], [tuple(range(11))[::1 if x == 0 else -1]], ["TN_Rubble"])
        for i in range(90):
            y = r.uniform(-1.2, 1.2)
            z = -0.035 if abs(y) < 0.95 else -0.03 - (abs(y) - 0.95) * 0.63
            q = r.uniform(0.022, 0.042)
            c = (r.uniform(0.05, 2.95), y, z)
            t = r.uniform(0, 6)
            V = [(c[0] + q * r.uniform(0.7, 1.2) * math.cos(t + PI * k / 2.5), c[1] + q * r.uniform(0.7, 1.2) * math.sin(t + PI * k / 2.5), c[2] - 0.01) for k in range(5)]
            V += [(c[0] + (x - c[0]) * 0.55 + r.uniform(-0.006, 0.006), c[1] + (yy - c[1]) * 0.55, c[2] + q * r.uniform(0.5, 0.95)) for x, yy, _ in V]
            mb.raw(V, [(k, (k + 1) % 5, 5 + (k + 1) % 5, 5 + k) for k in range(5)] + [(5, 6, 7, 8, 9)], ["TN_Rubble"] * 6, lod_max=0)
        for i in range(5):
            mb.box((i * 0.6 + 0.19, -0.85, -0.10), (i * 0.6 + 0.41, 0.85, 0.05), B)
            for s in (-1, 1):                                                   # selles et tirefonds
                y = s * 0.535
                mb.box((i * 0.6 + 0.20, y - 0.13, 0.05), (i * 0.6 + 0.40, y + 0.13, 0.066), "TN_Rust", lod_max=1)
                for d in (-0.095, 0.095):
                    for e in (0.25, 0.35):
                        mb.cyl((i * 0.6 + e, y + d, 0.066), (i * 0.6 + e, y + d, 0.092), 0.014, "TN_Rust", seg=6, lod_max=0)
        for s in (-1, 1):
            y = s * 0.535
            mb.box((0, y - 0.06, 0.05), (3.0, y + 0.06, 0.065), "TN_Rust")
            mb.box((0, y - 0.010, 0.065), (3.0, y + 0.010, 0.15), "TN_Rust")
            mb.box((0, y - 0.032, 0.15), (3.0, y + 0.032, 0.185), G)
        return
    if kind == "Catenaire":
        mb.box((-0.25, -0.25, 0), (0.25, 0.25, 0.3), "TN_Concrete")
        for s in (-1, 1):
            mb.beam((s * 0.12, 0, 0.3), (s * 0.08, 0, 7.0), 0.05, 0.10, G)
        for i in range(12):
            z = 0.5 + i * 0.54
            s = 1 if i % 2 else -1
            mb.beam((s * 0.11, 0, z), (-s * 0.10, 0, z + 0.5), 0.03, 0.02, G)
        mb.beam((0, 0, 6.3), (0, -2.9, 6.5), 0.06, 0.06, G)
        mb.beam((0, 0, 5.4), (0, -2.6, 5.6), 0.05, 0.05, G)
        mb.beam((0, 0, 6.95), (0, -2.0, 6.44), 0.03, 0.03, G)
        for y, z in ((-0.35, 6.32), (-0.35, 5.43)):
            mb.cyl((0, y - 0.12, z), (0, y + 0.12, z), 0.065, "TN_Terracotta", seg=9)
        return [ancre("Fil0", "wire", (0, -2.85, 6.5)), ancre("Fil1", "wire", (0, -2.6, 5.55))]
    mb.box((-0.12, -0.12, 0), (0.12, 0.12, 1.1), "TN_Metal_White")              # Barriere de passage à niveau
    mb.rbox((-0.22, -0.22, 0.75), (0.22, 0.22, 1.2), "TN_Metal_Grey", r=0.03, seg=1)
    for i in range(10):
        mb.box((0.22 + i * 0.45, -0.035, 0.95), (0.22 + (i + 1) * 0.45, 0.035, 1.05), "TN_Metal_Red" if i % 2 else "TN_Metal_White")
    mb.box((-0.85, -0.10, 0.85), (-0.22, 0.10, 1.12), D)
    mb.tube((0, 0.25, 0), (0, 0.25, 2.9), 0.035, G, step=0.8)
    for s in (-1, 1):
        with mb.at(0, 0.20, 2.55, ry=s * 28):
            mb.box((-0.55, -0.02, -0.06), (0.55, 0.0, 0.06), "TN_Metal_White")
        with mb.at(s * 0.20, 0.20, 2.05, rx=90):                                # feu : corps noir, verre bombé strié, visière
            mb.lathe([(0.115, 0.0), (0.115, 0.045), (0.098, 0.050)], "TN_Plastic_Black", seg=20, cap0=False, cap1=False)
            mb.lathe([(0.098, 0.046), (0.088, 0.060), (0.060, 0.072), (0.030, 0.078), (0.0, 0.080)], "TN_Plastic_Red", seg=20, cap0=False, cap1=False)
        mb.grid([[(s * 0.20 + 0.116 * math.cos(a), y, 2.05 + 0.116 * math.sin(a)) for a in [PI * (1.12 - 1.24 * k / 12) for k in range(13)]] for y in (0.05, 0.20)], "TN_Plastic_Black", thick=0.004)
    mb.box((-0.36, 0.20, 1.92), (0.36, 0.24, 2.18), "TN_Plastic_Black")


def minaret(mb, kind):
    """Minaret carré blanc en trois modules empilables (base 3,2 m)."""
    s = 1.6
    if kind == "Fut":
        mb.box((-s, -s, 0), (s, s, 5.0), MUR)
        for k in range(4):
            with mb.at(0, 0, 0, rz=90 * k):
                for x in (-0.72, 0.72):
                    q = [(x - 0.36, 1.0), (x + 0.36, 1.0)] + [(a, b) for a, b in arc("Outrepasse", x, 3.2, 0.62, 10)][::-1]
                    mb.slab(q, -s - 0.03, -s + 0.02, "TN_Tile_Deco_B")
                mb.box((-s - 0.04, -s - 0.05, 4.70), (s + 0.04, -s, 4.92), "TN_Tile_Green")
    elif kind == "Balcon":
        mb.box((-s, -s, 0), (s, s, 0.4), MUR)
        for i in range(3):
            q = s + 0.12 * (i + 1)
            mb.box((-q, -q, 0.4 + i * 0.12), (q, q, 0.52 + i * 0.12), TRIM)
        q = s + 0.36
        for k in range(4):
            with mb.at(0, 0, 0.76, rz=90 * k):
                mb.box((-q, -q, 0), (q, -q + 0.14, 0.85), MUR)
                for i in range(5):
                    x = -q + 0.2 + i * (2 * q - 0.4) / 4
                    mb.prism([(x - 0.17, 0.85), (x + 0.17, 0.85), (x + 0.17, 1.02), (x, 1.22), (x - 0.17, 1.02)], -q, -q + 0.14, MUR)
    else:                                                                       # Lanternon et boule de laiton
        q = 0.95
        mb.box((-q, -q, 0), (q, q, 2.4), MUR)
        for k in range(4):
            with mb.at(0, 0, 0, rz=90 * k):
                mb.slab([(-0.34, 0.3), (0.34, 0.3)] + arc("Outrepasse", 0, 1.35, 0.62, 10)[::-1], -q - 0.02, -q + 0.02, "TN_Plastic_Black")
                mb.box((-q - 0.05, -q - 0.06, 2.15), (q + 0.05, -q, 2.32), "TN_Tile_Green")
        mb.box((-q - 0.12, -q - 0.12, 2.4), (q + 0.12, q + 0.12, 2.52), TRIM)
        a = q + 0.05
        brut(mb, [(-a, -a, 2.52), (a, -a, 2.52), (a, a, 2.52), (-a, a, 2.52), (0, 0, 4.1)], [(3, 2, 1, 0), (0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], "TN_Tile_Roof_Green")
        for z, w in ((4.15, 0.16), (4.42, 0.12), (4.62, 0.08)):
            mb.dome((0, 0, z), w, "TN_Metal_Brass", normal=(0, 0, 1), seg=10, steps=3)
            mb.dome((0, 0, z), w, "TN_Metal_Brass", normal=(0, 0, -1), seg=10, steps=3)
        mb.cyl((0, 0, 4.1), (0, 0, 5.0), 0.02, "TN_Metal_Brass", seg=6)


def clocher(mb):
    """Clocher-mur italien (Petite Sicile) avec deux cloches."""
    mb.box((-1.5, -0.3, 0), (1.5, 0.3, 1.0), MUR)
    for x in (-0.72, 0.72):
        with mb.at(x, 0, 1.0):
            mur_arc(mb, -0.72, 0.72, 0.0, 2.2, -0.3, 0.3, 0.8, 1.2, "Plein", MUR)
            mb.lathe([(0.24, 0.62), (0.20, 0.70), (0.13, 0.95), (0.05, 1.03), (0.0, 1.04)], "TN_Metal_Brass", seg=14)
            mb.box((-0.40, -0.03, 1.05), (0.40, 0.03, 1.12), B)
    mb.box((-1.56, -0.36, 3.2), (1.56, 0.36, 3.36), TRIM)
    mb.prism([(-1.45, 3.36), (1.45, 3.36), (0.0, 4.35)], -0.25, 0.25, MUR)
    for s in (-1, 1):
        with mb.at(0, 0, 0):
            brut(mb, [(s * 1.6, -0.36, 3.34), (s * 1.6, 0.36, 3.34), (0, 0.36, 4.42), (0, -0.36, 4.42), (s * 1.6, -0.36, 3.42), (s * 1.6, 0.36, 3.42), (0, 0.36, 4.50), (0, -0.36, 4.50)],
                 [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "TN_Roof_Clay")


def build(kit):
    v = Atelier(kit, "Life", etages="rue", placement="sidewalk")
    for k, en, tg in (("Ballon", "Football", []), ("But", "StreetGoal", ["net"]), ("Bassine", "WashBasin", ["ecrasable"]), ("Kanoun", "KanounBrazier", ["identity"]), ("Cartons", "CardboardBoxes", ["ecrasable"]), ("Jerricans", "Jerrycans", ["ecrasable"]),
                      ("Balai", "BroomBucket", []), ("Chaussures", "DoorstepShoes", ["identity"]), ("Canape", "OldSofa", ["ecrasable", "trash"]), ("Lave", "OldWashingMachine", ["cabossable", "trash"]), ("Tele", "OldTelevision", ["ecrasable", "trash"]), ("Pneus", "Tyres", ["trash"]),
                      ("Palette", "Pallets", ["ecrasable"]), ("Touret", "CableSpool", ["ecrasable"]), ("Poussette", "MarketTrolley", ["ecrasable"]), ("Cartes", "CardGame", ["cafe", "identity"]), ("Jarre", "WaterJar", ["ecrasable", "identity"])):
        v(en, lambda mb, k=k: objet(mb, k), ["life"] + tg, **(dict(collision="none") if k in ("Chaussures", "Balai", "Ballon") else {}))
    s = Atelier(kit, "Worksite", etages="rue", placement="worksite")
    for k, en, tg, kw in (("Echafaudage", "Scaffold_W250", ["scaffold"], dict(collision="boxes")), ("Betonniere", "ConcreteMixer", ["cabossable"], {}), ("Brouette", "Wheelbarrow", ["cabossable"], {}), ("Sable", "SandPile", ["pile"], {}), ("Gravier", "GravelPile", ["pile"], {}),
                          ("Briques", "BrickPallet", ["identity"], {}), ("Ciment", "CementBags", ["ecrasable"], {}), ("Fers", "RebarBundle", [], dict(collision="none")), ("Etais", "Props", [], {}), ("Planches", "PlankStack", [], {}), ("Cone", "TrafficCone", ["ecrasable"], {}),
                          ("Benne", "Skip", ["cabossable"], {}), ("Palissade", "Hoarding_W200", ["nappe"], dict(length=2.0, tileable=True)), ("Echelle", "Ladder", [], dict(collision="none")), ("Treuil", "RoofHoist", [], dict(placement="roof_edge"))):
        s(en, lambda mb, k=k: chantier(mb, k), ["worksite"] + tg, **kw)
    r = Atelier(kit, "Ruins", etages="rdc", placement="ruin", standing="pauvre")
    for k, en in (("Haut", "Wall_High_W300"), ("Bas", "Wall_Low_W300"), ("Baie", "Wall_Opening_W300"), ("GravatsS", "Rubble_Small"), ("GravatsL", "Rubble_Large"), ("Dalle", "CollapsedSlab"), ("Poteau", "BrokenColumn"), ("Charpente", "FallenBeams"), ("Arche", "StoneArch_W260")):
        r(en, lambda mb, k=k: ruine(mb, k), ["ruin"], **(dict(collision_boxes=[((0, 0, 0), (0.9, 0.28, 3.0)), ((2.1, 0, 0), (3.0, 0.28, 2.1)), ((0.9, 0, 0), (2.1, 0.28, 0.9))]) if k == "Baie" else dict(collision_boxes=[((0, 0, 0), (0.5, 0.45, 3.0)), ((2.1, 0, 0), (2.6, 0.45, 3.0))]) if k == "Arche" else {}))
    m = Atelier(kit, "Landmarks", etages="rue", placement="landmark", poids=0.1)
    for k, en in (("Mur", "Fort_Wall_W400"), ("Tour", "Fort_Tower_R340"), ("Echauguette", "Fort_Turret"), ("Canon", "Fort_Cannon")):
        m(en, lambda mb, k=k: fort(mb, k), ["fort", "stone", "identity"])
    m("Fort_Gate_W500", lambda mb: fort(mb, "Porte"), ["fort", "stone", "gate", "identity"], boites=[((0, 0, 0), (1.1, 1.2, 6.0)), ((3.9, 0, 0), (5.0, 1.2, 6.0)), ((1.1, 0, 4.0), (3.9, 1.2, 6.0))])
    m("Lighthouse_H880", phare, ["lighthouse", "light", "port", "identity"])
    for k, en in (("Ancre", "AnchorFountain"), ("Kiosque", "Bandstand"), ("Scene", "StoneStage"), ("Mat", "FlagMast"), ("Obelisque", "Obelisk")):
        m(f"Monument_{en}", lambda mb, k=k: monument(mb, k), ["monument", "square"] + (["identity"] if k in ("Ancre", "Mat") else []), **(dict(boites=[((-0.7, -0.7, 0), (0.7, 0.7, 0.9))]) if k == "Mat" else dict(boites=[((-2.6, -2.6, 0), (2.6, 2.6, 0.85))]) if k == "Kiosque" else {}))
    for k, en, kw in (("Abri", "Shelter_W600", dict(boites=[((x - 0.1, -0.1, 0), (x + 0.1, 0.1, 2.9)) for x in (0.4, 3.0, 5.6)])), ("Quai", "Platform_W400", {}), ("Voie", "Track_W300", dict(collision="none", tileable=True)), ("Catenaire", "CatenaryPole", dict(boites=[((-0.2, -0.2, 0), (0.2, 0.2, 7.0))])), ("Passage", "LevelCrossing", dict(boites=[((-0.25, -0.25, 0), (0.25, 0.25, 1.2))]))):
        m(f"Station_{en}", lambda mb, k=k: gare(mb, k), ["station", "rail", "identity"], **kw)
    for k, en in (("Fut", "Shaft_H500"), ("Balcon", "Balcony"), ("Lanternon", "Lantern")):
        m(f"Minaret_{en}", lambda mb, k=k: minaret(mb, k), ["minaret", "mosque", "white", "identity"])
    m("BellGable_W300", clocher, ["bell", "church", "italian", "identity"])
