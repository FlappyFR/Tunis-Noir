"""Vie de rue, chantier, ruines et repères de La Goulette (fort de grès, phare, gare, minaret, ancre, kiosque).

Pivot : au sol, au centre (modules de mur : bas-gauche, longueur vers +X). Aucun nom, aucune marque.
"""
import math

from .aides import brut, cadre, cercle, fer, pli, rnd_de, toile, tole, volute
from .neuf import Atelier, ancre, arc, mur_arc, teintes

PI = math.pi
D, G, MUR, TRIM, B = "TN_Metal_Dark", "TN_Metal_Galva", "TN_WallPaint", "TN_Plaster_Trim", "TN_Wood_Planks"
GRES, PIERRE = "TN_Stone_Cut", "TN_Stone_Rubble"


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
        for s in (-1, 1):
            mb.dome((0, 0, 0.11), 0.11, "TN_Plastic_White", normal=(0, 0, s), h=0.11, seg=14, steps=5)
        for i in range(6):
            a = i * 2.4
            z = 0.8 - i * 0.32
            s = math.sqrt(max(0, 1 - z * z))
            n = (s * math.cos(a), s * math.sin(a), z)
            mb.dome((n[0] * 0.108, n[1] * 0.108, 0.11 + n[2] * 0.108), 0.034, "TN_Plastic_Black", normal=n, h=0.007, seg=5, steps=1)
    elif kind == "But":                                                        # but de foot bricolé
        for x in (-1.2, 1.2):
            mb.cyl((x, 0, 0), (x, 0, 1.6), 0.035, "TN_Metal_White", seg=8)
            mb.cyl((x, 0, 1.6), (x, 0.7, 0), 0.022, "TN_Metal_White", seg=7)
        mb.cyl((-1.235, 0, 1.6), (1.235, 0, 1.6), 0.035, "TN_Metal_White", seg=8)
        mb.quads([((-1.2, 0.7, 0), (1.2, 0.7, 0), (1.2, 0.02, 1.58), (-1.2, 0.02, 1.58))], "TN_Net")
    elif kind == "Bassine":
        mb.lathe([(0.26, 0), (0.36, 0.20), (0.38, 0.20), (0.35, 0.18), (0.25, 0.015), (0.0, 0.015)], "TN_Plastic_Blue", seg=18, cap1=False)
        mb.lathe([(0.335, 0.15), (0.0, 0.15)], "TN_Water", seg=14, cap0=False, cap1=False)
        with mb.at(0.55, 0.05, 0):
            mb.rbox((-0.09, -0.06, 0), (0.09, 0.06, 0.24), "TN_Plastic_White", r=0.02, seg=2)
            mb.cyl((0.04, 0, 0.24), (0.04, 0, 0.28), 0.025, "TN_Plastic_Red", seg=8)
    elif kind == "Kanoun":                                                     # brasero de terre et théière
        mb.lathe([(0.12, 0), (0.10, 0.06), (0.17, 0.15), (0.19, 0.20), (0.16, 0.20), (0.12, 0.13), (0.0, 0.12)], "TN_Terracotta", seg=16, cap1=False)
        for i in range(9):
            a, q = i * 2.4, 0.09 * math.sqrt((i + 0.5) / 9)
            mb.dome((q * math.cos(a), q * math.sin(a), 0.13), 0.035, "TN_Plastic_Black" if i % 3 else "TN_Food_Orange", normal=(0, 0, 1), h=0.035, seg=5, steps=1)
        with mb.at(0, 0, 0.17):
            mb.lathe([(0.05, 0), (0.07, 0.04), (0.06, 0.09), (0.03, 0.12), (0.035, 0.125), (0.0, 0.16)], "TN_Metal_Painted", seg=12)
            mb.sweep([(-0.06, 0, 0.04), (-0.11, 0, 0.08), (-0.125, 0, 0.13)], 0.010, "TN_Metal_Painted", seg=5)
            mb.sweep([(0.045, 0, 0.11), (0.10, 0, 0.10), (0.09, 0, 0.04), (0.06, 0, 0.03)], 0.007, "TN_Metal_Painted", seg=5)
    elif kind == "Cartons":
        for x, y, z, w, d, h, a in ((-0.3, 0, 0, 0.5, 0.4, 0.4, 5), (0.28, 0.05, 0, 0.45, 0.45, 0.32, -8), (-0.22, 0.02, 0.4, 0.40, 0.32, 0.28, 14)):
            with mb.at(x, y, z, rz=a):
                mb.box((-w / 2, -d / 2, 0), (w / 2, d / 2, h), "TN_Cardboard")
                mb.box((-w / 2 - 0.001, -0.025, h), (w / 2 + 0.001, 0.025, h + 0.002), "TN_Wood_Raw")
        for s in (-1, 1):
            with mb.at(0.75, s * 0.12, 0.01, rz=20, rx=s * 5):
                mb.box((-0.25, -0.12, 0), (0.25, 0.12, 0.008), "TN_Cardboard")
    elif kind == "Jerricans":
        for i, m in enumerate(("TN_Plastic_Blue", "TN_Plastic_White", "TN_Plastic_Yellow")):
            with mb.at(i * 0.30 - 0.3, r.uniform(-0.05, 0.05), 0, rz=r.uniform(-15, 15)):
                mb.rbox((-0.12, -0.08, 0), (0.12, 0.08, 0.36), m, r=0.03, seg=2)
                mb.sweep([(-0.09, 0, 0.35), (-0.06, 0, 0.43), (0.03, 0, 0.43), (0.05, 0, 0.35)], 0.014, m, seg=6)
                mb.cyl((0.08, 0, 0.36), (0.08, 0, 0.40), 0.024, "TN_Plastic_Red", seg=9)
    elif kind == "Balai":
        with mb.at(0, 0, 0, rx=-12):
            mb.cyl((0, 0, 0.22), (0, 0, 1.35), 0.012, "TN_Wood_Raw", seg=6)
            mb.box((-0.14, -0.025, 0.17), (0.14, 0.025, 0.22), "TN_Plastic_Red")
            mb.box((-0.145, -0.03, 0.05), (0.145, 0.03, 0.17), "TN_Rope")
        with mb.at(0.38, -0.05, 0):
            mb.lathe([(0.11, 0), (0.145, 0.27), (0.155, 0.28), (0.135, 0.26), (0.10, 0.02), (0.0, 0.02)], "TN_Plastic_Red", seg=14, cap1=False)
    elif kind == "Chaussures":
        for i, (x, y, a, m) in enumerate(((-0.25, 0, 5, "TN_Plastic_Black"), (-0.13, 0.02, -4, "TN_Plastic_Black"), (0.08, 0, 12, "TN_Plastic_Blue"), (0.22, -0.05, -20, "TN_Plastic_Blue"), (0.42, 0.04, 40, "TN_Plastic_Brown"))):
            with mb.at(x, y, 0, rz=a):
                mb.rbox((-0.045, -0.13, 0), (0.045, 0.13, 0.022), m, r=0.03, seg=2, plane="XY")
                mb.sweep([(-0.045, -0.04, 0.02), (-0.03, -0.045, 0.055), (0.03, -0.045, 0.055), (0.045, -0.04, 0.02)], 0.013, m, seg=5)
    elif kind == "Canape":                                                     # canapé abandonné
        mb.rbox((-0.85, -0.38, 0.10), (0.85, 0.38, 0.42), "TN_Fabric_Beige", r=0.06, seg=2)
        with mb.at(0, 0.30, 0.30, rx=-10):
            mb.rbox((-0.85, -0.08, 0), (0.85, 0.12, 0.55), "TN_Fabric_Beige", r=0.07, seg=2)
        for s in (-1, 1):
            mb.rbox((s * 0.85 - 0.10, -0.40, 0.08), (s * 0.85 + 0.10, 0.40, 0.60), "TN_Fabric_Beige", r=0.07, seg=2)
        with mb.at(0.36, -0.03, 0.42, ry=6, rz=8):
            mb.rbox((-0.38, -0.33, 0), (0.38, 0.33, 0.13), "TN_Fabric_Beige", r=0.05, seg=2)
        for x in (-0.75, 0.75):
            for y in (-0.3, 0.3):
                mb.box((x - 0.03, y - 0.03, 0), (x + 0.03, y + 0.03, 0.10), B)
    elif kind == "Lave":                                                       # lave-linge hors d'usage
        mb.rbox((-0.30, -0.30, 0.02), (0.30, 0.30, 0.86), "TN_Metal_White", r=0.02, seg=1)
        anneau(mb, (0, -0.305, 0.42), 0.18, 0.022, G)
        mb.cyl((0, -0.30, 0.42), (0, -0.315, 0.42), 0.165, "TN_Plastic_Black", seg=18)
        mb.box((-0.28, -0.308, 0.72), (0.28, -0.30, 0.84), "TN_Plastic_White")
        for x in (0.10, 0.20):
            mb.cyl((x, -0.308, 0.78), (x, -0.335, 0.78), 0.022, "TN_Plastic_Black", seg=10)
    elif kind == "Tele":
        mb.rbox((-0.32, -0.20, 0), (0.32, 0.12, 0.48), "TN_Plastic_Black", r=0.03, seg=2)
        mb.rbox((-0.22, 0.12, 0.06), (0.22, 0.28, 0.40), "TN_Plastic_Black", r=0.05, seg=2)
        mb.box((-0.27, -0.205, 0.06), (0.17, -0.20, 0.42), "TN_Screen_Off")
        for s in (-1, 1):
            mb.rod((0, 0, 0.48), (s * 0.28, 0.05, 0.95), 0.006, 0.006, G)
    elif kind == "Pneus":
        for i in range(4):
            with mb.at(r.uniform(-0.04, 0.04), r.uniform(-0.04, 0.04), 0.09 + i * 0.18):
                anneau(mb, (0, 0, 0), 0.235, 0.088, "TN_Rubber", "Z", 16, 8)
        with mb.at(0.58, 0.0, 0.30, ry=0, rx=-12):
            anneau(mb, (0, 0, 0), 0.235, 0.088, "TN_Rubber", "Y", 16, 8)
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
        for z in (0.0, 0.62):
            mb.cyl((0, 0, z), (0, 0, z + 0.05), 0.45, "TN_Wood_Raw", seg=20)
        mb.cyl((0, 0, 0.05), (0, 0, 0.62), 0.20, "TN_Wood_Raw", seg=14)
    elif kind == "Poussette":                                                  # caddie de marché à roulettes
        mb.rbox((-0.17, -0.12, 0.12), (0.17, 0.12, 0.66), "TN_Fabric_Check_Blue", r=0.03, seg=2)
        for s in (-1, 1):
            mb.sweep([(s * 0.15, 0.13, 0.06), (s * 0.15, 0.14, 0.75), (s * 0.12, 0.17, 1.0)], 0.010, G, seg=6)
            mb.cyl((s * 0.19, 0.13, 0.08), (s * 0.22, 0.13, 0.08), 0.08, "TN_Rubber", seg=12)
        mb.cyl((-0.13, 0.17, 1.0), (0.13, 0.17, 1.0), 0.016, "TN_Plastic_Black", seg=7)
    elif kind == "Cartes":                                                     # partie de cartes sur une caisse
        for i in range(3):
            mb.box((-0.26, -0.2 + i * 0.14, 0.42), (0.26, -0.07 + i * 0.14, 0.435), "TN_Wood_Raw")
        for x in (-0.24, 0.24):
            mb.box((x - 0.012, -0.2, 0), (x + 0.012, 0.21, 0.42), "TN_Wood_Raw")
        for i in range(11):
            with mb.at(r.uniform(-0.18, 0.18), r.uniform(-0.13, 0.13), 0.436 + i * 0.0006, rz=r.uniform(0, 180)):
                mb.box((-0.03, -0.045, 0), (0.03, 0.045, 0.0005), "TN_Paint_White" if i % 2 else "TN_Fabric_Red")
    elif kind == "Jarre":                                                      # jarre à eau sur trépied
        for k in range(3):
            a = 2 * PI * k / 3
            mb.beam((0.26 * math.cos(a), 0.26 * math.sin(a), 0), (0.17 * math.cos(a), 0.17 * math.sin(a), 0.42), 0.025, 0.025, D)
        anneau(mb, (0, 0, 0.42), 0.18, 0.012, D, "Z", 14, 5)
        with mb.at(0, 0, 0.24):
            mb.lathe([(0.03, 0), (0.15, 0.14), (0.225, 0.36), (0.20, 0.56), (0.10, 0.70), (0.09, 0.78), (0.13, 0.83), (0.11, 0.83), (0.07, 0.76), (0.0, 0.70)], "TN_Terracotta", seg=18, cap1=False)


# --------------------------------------------------------------------------- #
# Chantier
# --------------------------------------------------------------------------- #
def tas(mb, nom, R, h, mat, n=14, m=6, gros=0.0):
    r = rnd_de(nom)
    ph = [r.uniform(0, 6) for _ in range(4)]
    rows = []
    for i in range(m):
        t = i / (m - 1)
        rows.append([(R * (1 - t) * (1 + 0.10 * math.sin(3 * a + ph[0]) + 0.05 * math.sin(7 * a + ph[1])) * math.cos(a), R * 0.85 * (1 - t) * (1 + 0.09 * math.cos(4 * a + ph[2])) * math.sin(a),
                      h * t ** 0.85 + (0.05 * h * math.sin(5 * a + 3 * t + ph[3]) if 0 < i < m - 1 else 0)) for a in [2 * PI * j / n for j in range(n + 1)]])
    mb.grid(rows, mat)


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
        for s in (-1, 1):
            mb.beam((-0.45, s * 0.30, 0.0), (0.0, s * 0.30, 0.85), 0.05, 0.05, "TN_Metal_Yellow")
            mb.beam((0.45, s * 0.30, 0.0), (0.0, s * 0.30, 0.85), 0.05, 0.05, "TN_Metal_Yellow")
        for x in (-0.45, 0.45):
            mb.beam((x, -0.32, 0.05), (x, 0.32, 0.05), 0.05, 0.05, "TN_Metal_Yellow")
        with mb.at(0, 0, 0.98, ry=-38):
            mb.lathe([(0.14, -0.42), (0.34, -0.28), (0.38, 0.0), (0.36, 0.10), (0.21, 0.46), (0.23, 0.48), (0.19, 0.46), (0.30, 0.05), (0.0, -0.25)], "TN_Metal_Yellow", seg=18, cap1=False)
            anneau(mb, (0, 0, 0.02), 0.385, 0.018, D, "Z", 20, 5)
        mb.rbox((0.12, 0.33, 0.45), (0.50, 0.55, 0.80), "TN_Metal_Yellow", r=0.03, seg=1)
    elif kind == "Brouette":
        v = [(-0.32, -0.20, 0.30), (0.30, -0.16, 0.30), (0.30, 0.16, 0.30), (-0.32, 0.20, 0.30), (-0.42, -0.32, 0.60), (0.48, -0.28, 0.62), (0.48, 0.28, 0.62), (-0.42, 0.32, 0.60)]
        F = [(0, 3, 2, 1), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        brut(mb, v + [(x * 0.96, y * 0.95, z + 0.015) for x, y, z in v], F + [tuple(reversed([i + 8 for i in f])) for f in F] + [(4, 5, 13, 12), (5, 6, 14, 13), (6, 7, 15, 14), (7, 4, 12, 15)], "TN_Metal_Green")
        for s in (-1, 1):
            mb.sweep([(0.58, s * 0.05, 0.19), (0.30, s * 0.17, 0.27), (-0.35, s * 0.24, 0.29), (-0.95, s * 0.27, 0.58)], 0.018, D, seg=6)
            mb.beam((-0.30, s * 0.22, 0.29), (-0.42, s * 0.24, 0.0), 0.025, 0.025, D)
        mb.cyl((0.58, -0.045, 0.19), (0.58, 0.045, 0.19), 0.19, "TN_Rubber", seg=16)
    elif kind in ("Sable", "Gravier"):
        tas(mb, kind, 1.3, 0.75, "TN_Sand" if kind == "Sable" else "TN_Rubble")
        if kind == "Sable":
            mb.cyl((0.25, -0.35, 0.40), (0.62, -0.95, 1.18), 0.016, "TN_Wood_Raw", seg=6)
            mb.slab([(0.10, 0.12), (0.36, 0.12), (0.36, 0.42), (0.23, 0.50), (0.10, 0.42)], -0.30, -0.285, G)
    elif kind == "Briques":
        objet(mb, "Palette")
        for k in range(4):
            for i in range(5):
                for j in range(3):
                    if k == 3 and (i > 2 or j == 2):
                        continue
                    mb.box((-0.58 + i * 0.235, -0.39 + j * 0.262, 0.268 + k * 0.2), (-0.35 + i * 0.235, -0.135 + j * 0.262, 0.466 + k * 0.2), "TN_Terracotta")
                    if j == 0:
                        for a in range(4):
                            mb.box((-0.565 + i * 0.235 + (a % 2) * 0.105, -0.3925, 0.283 + k * 0.2 + (a // 2) * 0.09), (-0.47 + i * 0.235 + (a % 2) * 0.105, -0.39, 0.36 + k * 0.2 + (a // 2) * 0.09), "TN_Plastic_Black")
    elif kind == "Ciment":
        for k in range(4):
            for i in range(2):
                with mb.at((i - 0.5) * 0.55 + r.uniform(-0.03, 0.03), r.uniform(-0.03, 0.03), k * 0.13, rz=r.uniform(-5, 5)):
                    mb.rbox((-0.26, -0.20, 0), (0.26, 0.20, 0.135), "TN_Fabric_Linen", r=0.05, seg=2)
        with mb.at(0.75, -0.1, 0, rz=30):
            mb.rbox((-0.26, -0.20, 0), (0.26, 0.20, 0.135), "TN_Fabric_Linen", r=0.05, seg=2)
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
        v = [(-1.5, -0.8, 0.15), (1.5, -0.8, 0.15), (1.5, 0.8, 0.15), (-1.5, 0.8, 0.15), (-2.0, -0.9, 1.3), (2.0, -0.9, 1.3), (2.0, 0.9, 1.3), (-2.0, 0.9, 1.3)]
        F = [(0, 3, 2, 1), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        brut(mb, v + [(x * 0.97, y * 0.95, z + 0.03) for x, y, z in v], F + [tuple(reversed([i + 8 for i in f])) for f in F] + [(4, 5, 13, 12), (5, 6, 14, 13), (6, 7, 15, 14), (7, 4, 12, 15)], "TN_Metal_Yellow")
        for x in (-1.0, 0.0, 1.0):
            for s in (-1, 1):
                mb.beam((x, s * 0.82, 0.15), (x * 1.2, s * 0.92, 1.28), 0.08, 0.04, "TN_Metal_Yellow")
        for x in (-0.75, 0.7):
            with mb.at(x, 0, 0.60):
                tas(mb, "benne%s" % x, 0.88, 0.62, "TN_Rubble", 14, 5)
        mb.box((-1.6, -0.80, 0.55), (1.6, 0.80, 0.66), "TN_Rubble")
    elif kind == "Palissade":                                                  # palissade de chantier
        for i in range(8):
            tole(mb, i * 0.25, i * 0.25 + 0.25, [(0.0, 0.05), (0.0, 1.0), (0.0, 2.0)], "TN_Corrugated" if i % 3 else "TN_Shutter_Steel_Blue")
        for z in (0.4, 1.6):
            mb.box((0, 0.01, z), (2.0, 0.06, z + 0.07), B)
        for x in (0.05, 1.95):
            mb.beam((x, 0.05, 0), (x, 0.05, 2.0), 0.07, 0.07, B)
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
        R, h, n = (0.7, 0.35, 14) if kind == "GravatsS" else (1.7, 0.85, 34)
        tas(mb, kind, R, h, "TN_Rubble", 14, 5)
        for i in range(n):
            a, q = r.uniform(0, 6.3), R * r.uniform(0.2, 1.0)
            s = r.uniform(0.06, 0.16) * (1 if kind == "GravatsS" else 1.5)
            with mb.at(q * math.cos(a), q * 0.85 * math.sin(a), h * (1 - q / R) ** 0.8, rz=r.uniform(0, 90), rx=r.uniform(-30, 30), ry=r.uniform(-30, 30)):
                mb.box((-s, -s * 0.6, -s * 0.3), (s, s * 0.6, s * 0.5), r.choice(("TN_Concrete", "TN_Brick_Old", "TN_Terracotta", "TN_Wall_Damaged")))
    elif kind == "Dalle":                                                      # dalle effondrée, fers tordus
        with mb.at(0, 0, 0.0, ry=24):
            mb.slab([(0, 0), (2.6, 0), (2.7, 0.18), (0, 0.18)], -1.1, 1.0, "TN_Concrete")
            for i in range(7):
                y = -0.95 + i * 0.3
                mb.sweep([(2.55, y, 0.09), (2.9, y + 0.03, 0.12), (3.15, y + 0.08 * (-1) ** i, 0.3 + 0.12 * (i % 3))], 0.009, "TN_Rust", seg=5)
        with mb.at(-0.1, 0.2, 0):
            tas(mb, "dalle", 0.8, 0.35, "TN_Rubble", 12, 4)
    elif kind == "Poteau":
        mb.box((-0.15, -0.15, 0), (0.15, 0.15, 1.5), "TN_Concrete")
        for i, (x, y) in enumerate(((-0.10, -0.10), (0.10, -0.10), (0.10, 0.10), (-0.10, 0.10))):
            mb.sweep([(x, y, 1.45), (x * 1.1, y * 1.1, 1.9), (x * (1.5 + i), y * 2.2, 2.25 - 0.1 * i)], 0.010, "TN_Rust", seg=5)
        for i in range(5):
            with mb.at(r.uniform(-0.06, 0.06), r.uniform(-0.06, 0.06), 1.5 + r.uniform(0, 0.05), rz=r.uniform(0, 90)):
                mb.box((-0.07, -0.06, -0.03), (0.07, 0.06, 0.05), "TN_Concrete")
    elif kind == "Charpente":                                                  # poutres et tuiles tombées
        for i in range(7):
            with mb.at(r.uniform(-0.5, 0.5), r.uniform(-0.4, 0.4), 0.10 + 0.09 * i, rz=r.uniform(-60, 60), ry=r.uniform(-9, 9)):
                mb.box((-1.2, -0.05, -0.05), (1.2, 0.05, 0.05), B)
        for i in range(16):
            with mb.at(r.uniform(-1.0, 1.0), r.uniform(-0.8, 0.8), r.uniform(0.02, 0.22), rz=r.uniform(0, 180), rx=r.uniform(-15, 15)):
                mb.box((-0.12, -0.18, 0), (0.12, 0.18, 0.018), "TN_Terracotta")
    elif kind == "Arche":                                                      # arc de pierre isolé
        mur_arc(mb, 0.0, 2.6, 0.0, 3.0, 0.0, 0.45, 1.6, 1.7, "Plein", "TN_Stone_Rubble")
        for i in range(5):
            mb.box((0.1 + i * 0.5, 0.05, 3.0), (0.45 + i * 0.5, 0.4, 3.0 + r.uniform(0.05, 0.3)), "TN_Stone_Rubble")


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
                mb.box((-0.45, -2.72, 0), (0.45, -2.2, 0.7), PIERRE)
    elif kind == "Porte":                                                      # porte du fort, arc et bossages
        mur_arc(mb, 0.0, 5.0, 0.0, 6.0, 0.0, 1.2, 2.8, 2.6, "Plein", PIERRE)
        pts = arc("Plein", 2.5, 2.6, 2.8, 14)
        for i, (a, b) in enumerate(zip(pts, pts[1:])):
            k = 1.28
            o = lambda q: (2.5 + (q[0] - 2.5) * k, 2.6 + (q[1] - 2.6) * k)
            mb.slab([a, b, o(b), o(a)], -0.07 if i % 2 else -0.12, 0.05, GRES)
        for s in (0, 1):
            for k in range(6):
                x0 = 0.72 if s == 0 else 3.9
                w = 0.38 if k % 2 else 0.30
                mb.box(((1.1 - w) if s == 0 else 3.9, -0.09, k * 0.43 + 0.01), (1.1 if s == 0 else 3.9 + w, 0.05, k * 0.43 + 0.42), GRES)
        mb.box((-0.05, -0.12, 5.7), (5.05, 0.0, 5.95), GRES)
        mb.box((1.9, -0.06, 4.75), (3.1, 0.0, 5.5), "TN_Marble_White")
    elif kind == "Echauguette":
        mb.lathe([(0.05, -1.1), (0.55, -0.3), (0.75, 0.0), (0.75, 2.1), (0.85, 2.15), (0.85, 2.25)], PIERRE, seg=12)
        mb.lathe([(0.80, 2.25), (0.62, 2.70), (0.30, 3.0), (0.0, 3.1)], PIERRE, seg=12, cap0=False)
        for i in range(3):
            with mb.at(0, 0, 0, rz=-60 + 60 * i):
                mb.box((-0.07, -0.76, 0.9), (0.07, -0.68, 1.6), "TN_Plastic_Black")
    elif kind == "Canon":
        for s in (-1, 1):
            mb.slab([(-0.7, 0.12), (0.7, 0.12), (0.55, 0.62), (0.1, 0.70), (-0.1, 0.52), (-0.7, 0.42)], s * 0.24 - 0.04, s * 0.24 + 0.04, B)
            for x in (-0.45, 0.45):
                mb.cyl((x, s * 0.29, 0.17), (x, s * 0.37, 0.17), 0.17, B, seg=14)
        with mb.at(0.0, 0, 0.72, ry=84):
            mb.lathe([(0.0, -0.78), (0.05, -0.72), (0.04, -0.66), (0.17, -0.62), (0.17, -0.45), (0.15, -0.42), (0.125, 0.60), (0.155, 0.95), (0.15, 1.02), (0.075, 1.02), (0.07, 0.85), (0.0, 0.85)], D, seg=16, cap0=False, cap1=False)
        mb.cyl((0.02, -0.3, 0.72), (0.02, 0.3, 0.72), 0.05, D, seg=10)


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
    mb.box((-0.42, -1.12, 0.55), (0.42, -0.90, 2.5), "TN_Paint_Blue")
    return [ancre("Feu", "light", (0, 0, 7.5))]


def monument(mb, kind):
    if kind == "Ancre":                                                        # ancre dans un bassin rond, rond-point
        from .g_port import materiel
        mb.lathe([(2.4, 0), (2.4, 0.5), (2.5, 0.52), (2.5, 0.62), (2.15, 0.62), (2.15, 0.2)], "TN_Marble_White", seg=28, cap1=False)
        mb.lathe([(2.41, 0.06), (2.41, 0.46)], "TN_Tile_Blue", seg=28, cap0=False, cap1=False)
        mb.lathe([(2.16, 0.42), (0.0, 0.42)], "TN_Water", seg=24, cap0=False, cap1=False)
        mb.lathe([(0.9, 0.2), (0.75, 0.75), (0.7, 0.95), (0.0, 0.98)], "TN_Stone_Cut", seg=12, smooth=False)
        import mathutils
        mb.stack.append(mb.stack[-1] @ mathutils.Matrix.Translation((0, 0, 0.85)) @ mathutils.Matrix.Rotation(math.radians(16), 4, "Y") @ mathutils.Matrix.Scale(1.9, 4))
        materiel(mb, "Ancre")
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
        mb.lathe([(2.55, 3.5), (2.75, 3.58), (2.75, 3.74), (1.4, 4.45), (0.45, 4.9), (0.42, 5.1), (0.0, 5.45)], "TN_Metal_Green", seg=8, smooth=False)
        with mb.at(0, -2.75, 0):
            for i in range(4):
                mb.box((-0.8, -1.2 + i * 0.3, 0), (0.8, -0.0, 0.22 * (i + 1)), "TN_Stone_Cut")
    elif kind == "Scene":                                                      # estrade de pierre de l'esplanade
        mb.box((-4.0, -2.5, 0), (4.0, 2.5, 0.75), "TN_Stone_Cladding")
        mb.box((-4.1, -2.6, 0.75), (4.1, 2.6, 0.85), "TN_Marble_White")
        for i in range(3):
            mb.box((-1.5, -2.6 - 0.32 * (3 - i), 0), (1.5, -2.6 - 0.32 * (2 - i), 0.21 * (i + 1)), "TN_Marble_White")
        for s in (-1, 1):
            mb.box((s * 3.7 - 0.25, 1.9, 0.85), (s * 3.7 + 0.25, 2.4, 3.6), MUR)
            mb.box((s * 3.7 - 0.32, 1.83, 3.6), (s * 3.7 + 0.32, 2.47, 3.72), "TN_Paint_Blue")
    elif kind == "Mat":                                                        # mât et drapeau rouge au croissant
        mb.lathe([(0.7, 0), (0.7, 0.2), (0.45, 0.22), (0.45, 0.42), (0.12, 0.44), (0.10, 0.9)], "TN_Marble_White", seg=8, smooth=False)
        mb.sweep([(0, 0, 0.4), (0, 0, 4.0), (0, 0, 8.5)], 0.055, "TN_Metal_White", seg=9, r_end=0.03)
        mb.dome((0, 0, 8.55), 0.07, "TN_Metal_Brass", normal=(0, 0, 1), h=0.12, seg=9, steps=3)
        y = lambda x: 0.14 * math.sin(x * 3.6) * min(1.0, x)
        mb.grid([[(0.05 + 1.95 * i / 14, y(1.95 * i / 14), 7.05 + 1.35 * j / 4 - 0.05 * (i / 14)) for i in range(15)] for j in range(5)], "TN_Fabric_Red", thick=0.004)
        for s in (-1, 1):
            f = lambda px, pz, dy: (px, y(px - 0.05) + s * dy, pz)
            def plaque(pts, mat, dy):
                q = [f(px, pz, dy) for px, pz in pts]
                mb.raw(q, [tuple(range(len(q))) if s < 0 else tuple(range(len(q) - 1, -1, -1))], [mat])
            plaque(cercle(1.02, 7.70, 0.34, 20)[:-1], "TN_Fabric_White", 0.030)
            R = [(1.0 + 0.25 * math.cos(a), 7.70 + 0.25 * math.sin(a)) for a in [0.62 + (2 * PI - 1.24) * i / 14 for i in range(15)]]
            I = [(1.06 + 0.20 * math.cos(a), 7.70 + 0.20 * math.sin(a)) for a in [0.80 + (2 * PI - 1.6) * i / 14 for i in range(15)]]
            for i in range(14):
                plaque([R[i], R[i + 1], I[i + 1], I[i]], "TN_Fabric_Red", 0.034)
            st = [(1.09 + (0.13 if i % 2 == 0 else 0.05) * math.cos(PI + PI * i / 5), 7.70 + (0.13 if i % 2 == 0 else 0.05) * math.sin(PI + PI * i / 5)) for i in range(10)]
            for i in range(0, 10, 2):
                plaque([(1.09, 7.70), st[i - 1], st[i], st[(i + 1) % 10]], "TN_Fabric_Red", 0.034)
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
        mb.prism([(-1.3, -0.25), (1.3, -0.25), (0.95, 0.0), (-0.95, 0.0)], 0, 3.0, "TN_Rubble", plane="YZ")
        for i in range(5):
            mb.box((i * 0.6 + 0.19, -0.85, -0.10), (i * 0.6 + 0.41, 0.85, 0.05), B)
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
        mb.cyl((s * 0.20, 0.20, 2.05), (s * 0.20, 0.14, 2.05), 0.10, "TN_Plastic_Red", seg=14)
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
        brut(mb, [(-a, -a, 2.52), (a, -a, 2.52), (a, a, 2.52), (-a, a, 2.52), (0, 0, 4.1)], [(3, 2, 1, 0), (0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], "TN_Tile_Green")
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
