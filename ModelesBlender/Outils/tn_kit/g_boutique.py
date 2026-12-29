"""Terrasses de café et de restaurant, étals et vitrines, port de pêche de La Goulette.

Pivot : au sol, au centre. Rien n'est écrit ni marqué. Meubles étiquetés « ecrasable » ou « cabossable ».
"""
import math

from mathutils import Vector

from .aides import brut, cadre, cercle, fer, pli, pot, rnd_de, toile, volute
from .neuf import Atelier, ancre, teintes

PI = math.pi
D, G = "TN_Metal_Dark", "TN_Metal_Galva"


# --------------------------------------------------------------------------- #
# Chaises, tables, parasols
# --------------------------------------------------------------------------- #
def _pieds(mb, w, d, h, r, mat, ecart=0.03, rond=True):
    for sx in (-1, 1):
        for sy in (-1, 1):
            a, b = (sx * (w / 2 + ecart), sy * (d / 2 + ecart), 0), (sx * w / 2, sy * d / 2, h)
            if rond:
                mb.cyl(a, b, r, mat, seg=6)
            else:
                mb.beam(a, b, r * 2, r * 2, mat)


def chaise(mb, kind, mat=None):
    if kind == "Plastique":                                                    # monobloc blanche
        m = mat or "TN_Plastic_White"
        _pieds(mb, 0.40, 0.38, 0.42, 0.018, m, 0.04)
        mb.rbox((-0.23, -0.22, 0.41), (0.23, 0.22, 0.435), m, r=0.04, seg=2, plane="XY")
        for i in range(5):
            x = -0.16 + i * 0.08
            mb.beam((x, 0.21, 0.43), (x * 1.05, 0.29, 0.80), 0.045, 0.012, m)
        mb.sweep([(-0.22, 0.21, 0.43), (-0.23, 0.27, 0.72), (-0.15, 0.295, 0.83), (0.0, 0.30, 0.85), (0.15, 0.295, 0.83), (0.23, 0.27, 0.72), (0.22, 0.21, 0.43)], 0.017, m, seg=6)
        for s in (-1, 1):
            mb.sweep([(s * 0.235, 0.26, 0.64), (s * 0.27, 0.05, 0.655), (s * 0.27, -0.17, 0.64), (s * 0.24, -0.20, 0.42)], 0.017, m, seg=6)
    elif kind == "Paille":                                                     # bois peint, assise de paille
        m = mat or "TN_Wood_Sky"
        for sx in (-1, 1):
            mb.beam((sx * 0.19, -0.18, 0), (sx * 0.19, -0.18, 0.45), 0.035, 0.035, m)
            mb.beam((sx * 0.18, 0.18, 0), (sx * 0.17, 0.24, 0.92), 0.035, 0.035, m)
            for z in (0.16, 0.30):
                mb.beam((sx * 0.19, -0.18, z), (sx * 0.18, 0.19, z), 0.02, 0.02, m)
        for z in (0.16, 0.30):
            mb.beam((-0.19, -0.18, z), (0.19, -0.18, z), 0.02, 0.02, m)
        for i, z in enumerate((0.58, 0.72, 0.86)):
            mb.beam((-0.175, 0.205 + i * 0.012, z), (0.175, 0.205 + i * 0.012, z), 0.014, 0.05, m)
        mb.box((-0.205, -0.2, 0.43), (0.205, 0.2, 0.465), "TN_Wicker")
    elif kind == "Bistrot":                                                    # fer noir, dossier en volutes
        m = mat or D
        for a in (45, 135, 225, 315):
            c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
            mb.rod((c * 0.22, s * 0.22, 0), (c * 0.17, s * 0.17, 0.44), 0.016, 0.016, m)
        mb.cyl((0, 0, 0.44), (0, 0, 0.465), 0.20, mat or "TN_Wood_Brown", seg=16)
        P = [(-0.17, 0.44), (-0.19, 0.72), (-0.12, 0.86), (0.0, 0.90), (0.12, 0.86), (0.19, 0.72), (0.17, 0.44)]
        fer(mb, P, 0.016, m, y=0.18)
        for s in (-1, 1):
            fer(mb, volute(s * 0.07, 0.66, 0.062, s, 1.3, 90, 10), 0.010, m, y=0.18)
        fer(mb, [(0, 0.45), (0, 0.88)], 0.010, m, y=0.18)
    elif kind == "Rotin":
        m = mat or "TN_Wicker"
        _pieds(mb, 0.38, 0.38, 0.42, 0.016, "TN_Wood_Brown")
        mb.rbox((-0.23, -0.22, 0.40), (0.23, 0.22, 0.45), m, r=0.05, seg=2, plane="XY")
        rows = [[(0.25 * math.sin(a), 0.03 + 0.21 * math.cos(a), z + (0.10 * math.cos(a) if z > 0.7 else 0)) for a in [-1.9 + 3.8 * j / 10 for j in range(11)]] for z in (0.44, 0.60, 0.74)]
        mb.grid(rows, m, thick=0.025)
    elif kind == "Pliante":
        m = mat or "TN_Metal_Painted"
        for s in (-1, 1):
            mb.beam((s * 0.20, -0.20, 0), (s * 0.20, 0.19, 0.85), 0.022, 0.012, m)
            mb.beam((s * 0.18, 0.22, 0), (s * 0.18, -0.17, 0.45), 0.022, 0.012, m)
        for i in range(6):
            mb.box((-0.19, -0.19 + i * 0.058, 0.445), (0.19, -0.145 + i * 0.058, 0.457), m)
        for z in (0.64, 0.74):
            mb.beam((-0.20, 0.19 * (z / 0.85) * 2.05 - 0.2, z), (0.20, 0.19 * (z / 0.85) * 2.05 - 0.2, z), 0.012, 0.06, m)
    elif kind == "Tabouret":
        m = mat or "TN_Wood_Planks"
        _pieds(mb, 0.24, 0.24, 0.42, 0.016, m, 0.03, False)
        mb.cyl((0, 0, 0.42), (0, 0, 0.455), 0.17, m, seg=14)
    elif kind == "TabouretBar":
        m = mat or "TN_Metal_Red"
        mb.lathe([(0.20, 0), (0.20, 0.02), (0.03, 0.05), (0.025, 0.70)], G, seg=14)
        mb.cyl((0, 0, 0.70), (0, 0, 0.78), 0.17, m, seg=16)
        mb.sweep([(0.15 * math.cos(2 * PI * i / 12), 0.15 * math.sin(2 * PI * i / 12), 0.28) for i in range(12)], 0.010, G, seg=5, closed=True)
    else:                                                                       # Banquette maçonnée à coussins (sedari)
        mb.box((-0.9, -0.33, 0), (0.9, 0.33, 0.30), "TN_WallPaint")
        mb.rbox((-0.9, -0.35, 0.30), (0.9, 0.33, 0.42), "TN_Rug_Pattern", r=0.05, seg=2)
        for i in range(3):
            with mb.at(-0.6 + i * 0.6, 0.24, 0.42, rx=-14):
                mb.rbox((-0.27, -0.07, 0), (0.27, 0.07, 0.36), ("TN_Fabric_Blue", "TN_Fabric_Stripes", "TN_Fabric_Red")[i], r=0.06, seg=2)


def table(mb, kind):
    if kind == "Plastique":
        _pieds(mb, 0.52, 0.52, 0.68, 0.025, "TN_Plastic_White", 0.06)
        mb.cyl((0, 0, 0.68), (0, 0, 0.72), 0.45, "TN_Plastic_White", seg=22)
    elif kind == "Bleue":
        _pieds(mb, 0.60, 0.60, 0.70, 0.028, "TN_Wood_Sky", 0.0, False)
        mb.box((-0.35, -0.35, 0.70), (0.35, 0.35, 0.74), "TN_Wood_Sky")
        mb.box((-0.32, -0.32, 0.62), (0.32, 0.32, 0.70), "TN_Wood_Sky")
    elif kind == "Marbre":
        mb.lathe([(0.24, 0), (0.24, 0.02), (0.07, 0.06), (0.035, 0.12), (0.035, 0.62), (0.12, 0.69)], D, seg=14)
        mb.cyl((0, 0, 0.69), (0, 0, 0.715), 0.32, "TN_Marble_White", seg=22)
    elif kind == "Nappe":                                                      # restaurant : nappe à carreaux
        _pieds(mb, 0.70, 0.70, 0.70, 0.022, D, 0.0)
        W, n, h = 0.42, 6, 0.735
        mb.box((-W, -W, h - 0.03), (W, W, h), "TN_Fabric_Check")
        r = rnd_de("nappe")
        t = []
        for k, (a, b) in enumerate((((-W, -W), (W, -W)), ((W, -W), (W, W)), ((W, W), (-W, W)), ((-W, W), (-W, -W)))):
            for i in range(n):
                u = i / n
                t.append((a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u))
        t.append(t[0])
        haut = [(x, y, h - 0.004) for x, y in t]
        bas = [(x * (1.05 + 0.05 * math.sin(i * 2.2)), y * (1.05 + 0.05 * math.sin(i * 2.2)), h - 0.24 - 0.05 * (i % n == 0)) for i, (x, y) in enumerate(t)]
        mb.grid([bas, haut], "TN_Fabric_Check", thick=0.003, smooth=False)
    elif kind == "Longue":
        for x in (-0.75, 0.75):
            for s in (-1, 1):
                mb.beam((x, s * 0.34, 0), (x, -s * 0.10, 0.70), 0.05, 0.05, "TN_Wood_Planks")
        for i in range(4):
            mb.box((-0.95, -0.38 + i * 0.192, 0.70), (0.95, -0.20 + i * 0.192, 0.74), "TN_Wood_Planks")
    elif kind == "Plateau":                                                    # plateau de cuivre sur piétement
        for a in range(4):
            c, s = math.cos(a * PI / 2 + PI / 4), math.sin(a * PI / 2 + PI / 4)
            mb.beam((c * 0.22, s * 0.22, 0), (-c * 0.16, -s * 0.16, 0.38), 0.022, 0.022, "TN_Wood_Brown")
        mb.lathe([(0.0, 0.385), (0.33, 0.385), (0.36, 0.42), (0.35, 0.42), (0.32, 0.395), (0.0, 0.395)], "TN_Metal_Brass", seg=22, cap0=False, cap1=False)
    elif kind == "Pique":                                                      # table de pique-nique, bancs liés
        for x in (-0.65, 0.65):
            mb.beam((x, -0.70, 0), (x, -0.25, 0.72), 0.09, 0.045, "TN_Wood_Planks")
            mb.beam((x, 0.70, 0), (x, 0.25, 0.72), 0.09, 0.045, "TN_Wood_Planks")
            mb.beam((x, -0.78, 0.40), (x, 0.78, 0.40), 0.045, 0.09, "TN_Wood_Planks")
            mb.beam((x, -0.36, 0.69), (x, 0.36, 0.69), 0.045, 0.07, "TN_Wood_Planks")
        for y in (-0.36, -0.18, 0.0, 0.18):
            mb.box((-0.9, y, 0.725), (0.9, y + 0.165, 0.76), "TN_Wood_Planks")
        for y in (-0.80, 0.60):
            mb.box((-0.9, y, 0.445), (0.9, y + 0.20, 0.48), "TN_Wood_Planks")


def parasol(mb, mat, R=1.25, h=2.35, carre=False, pied=True, paille=False):
    m = "TN_Wood_Planks" if paille else "TN_Metal_White"
    if pied:
        mb.lathe([(0.26, 0), (0.27, 0.05), (0.10, 0.10), (0.035, 0.12), (0.035, 0.40)], "TN_Concrete", seg=14)
    mb.tube((0, 0, 0 if not pied else 0.1), (0, 0, h), 0.02 if not paille else 0.045, m, step=0.6)
    k = 8 if not carre else 4
    if paille:                                                                  # paillote de plage
        mb.lathe([(R, h - 0.62), (R * 0.55, h - 0.24), (0.0, h + 0.05)], "TN_Thatch", seg=14, cap0=False)
        mb.lathe([(0.0, h - 0.03), (R * 0.55, h - 0.30), (R, h - 0.66), (R * 0.99, h - 0.80), (R * 1.03, h - 0.80), (R, h - 0.62)], "TN_Thatch", seg=14, cap0=False, cap1=False)
        for i in range(6):
            a = 2 * PI * i / 6
            mb.cyl((0, 0, h - 0.15), (R * 0.95 * math.cos(a), R * 0.95 * math.sin(a), h - 0.62), 0.02, m, seg=5)
        return
    n = k * 3
    a0 = PI / k
    def bord(j):
        a = 2 * PI * j / n + a0
        q = (j % 3) / 3
        s = math.cos(PI / k) / math.cos(PI / k - 2 * PI / k * q) if carre else 1 - 0.045 * math.sin(PI * q)
        return a, s
    rows = []
    for t, z in ((1.0, h - 0.42), (0.55, h - 0.17), (0.06, h + 0.0)):
        rows.append([(R * t * bord(j)[1] * math.cos(bord(j)[0]), R * t * bord(j)[1] * math.sin(bord(j)[0]), z - (0.035 * math.sin(PI * (j % 3) / 3)) * t) for j in range(n + 1)])
    vol = [(x * 1.0, y * 1.0, z - 0.15 - 0.03 * math.sin(PI * (j % 3) / 3)) for j, (x, y, z) in enumerate(rows[0])]
    mb.grid(rows, mat, thick=0.004)
    mb.grid([vol, rows[0]], mat, thick=0.003, smooth=False)
    for i in range(k):
        a = 2 * PI * i / k + a0
        c, s = math.cos(a), math.sin(a)
        mb.rod((0.02 * c, 0.02 * s, h - 0.02), (R * 0.97 * c, R * 0.97 * s, h - 0.44), 0.012, 0.012, m)
        mb.rod((0.02 * c, 0.02 * s, h - 0.62), (R * 0.52 * c, R * 0.52 * s, h - 0.22), 0.010, 0.010, m)
    mb.dome((0, 0, h), 0.03, m, normal=(0, 0, 1), h=0.06, seg=8, steps=2)


def chicha(mb, mat="TN_Glass_Frosted"):
    mb.lathe([(0.075, 0), (0.095, 0.02), (0.10, 0.07), (0.06, 0.16), (0.032, 0.22), (0.035, 0.24)], "TN_Tile_Blue", seg=14)
    mb.lathe([(0.024, 0.24), (0.034, 0.27), (0.014, 0.30), (0.014, 0.40), (0.026, 0.43), (0.012, 0.47), (0.012, 0.58), (0.022, 0.61), (0.012, 0.63), (0.012, 0.66), (0.075, 0.665), (0.08, 0.675), (0.012, 0.675), (0.014, 0.69)], "TN_Metal_Brass", seg=12, cap0=False)
    mb.lathe([(0.018, 0.69), (0.035, 0.735), (0.03, 0.735)], "TN_Terracotta", seg=10)
    mb.cyl((0.0, 0, 0.735), (0.0, 0, 0.75), 0.022, "TN_Plastic_Black", seg=8)
    P = [(0.02, 0, 0.28), (0.14, -0.02, 0.33), (0.26, -0.08, 0.18), (0.24, -0.20, 0.04), (0.08, -0.26, 0.02), (-0.12, -0.20, 0.02), (-0.18, -0.06, 0.16), (-0.13, 0.0, 0.40), (-0.09, 0.0, 0.62)]
    mb.sweep(P, 0.010, "TN_Fabric_Red", seg=6)
    mb.beam((-0.09, 0, 0.60), (-0.03, 0.0, 0.76), 0.012, 0.012, "TN_Wood_Brown")


def service(mb, kind):
    if kind == "The":                                                          # plateau, théière, verres à thé
        mb.lathe([(0.0, 0.0), (0.18, 0.0), (0.20, 0.02), (0.19, 0.02), (0.17, 0.008), (0.0, 0.008)], "TN_Metal_Brass", seg=18, cap0=False, cap1=False)
        with mb.at(0.05, 0.04, 0.008):
            mb.lathe([(0.035, 0), (0.05, 0.03), (0.045, 0.07), (0.025, 0.10), (0.03, 0.105), (0.0, 0.14)], "TN_Metal_Painted", seg=12)
            mb.sweep([(-0.045, 0, 0.03), (-0.08, 0, 0.06), (-0.095, 0, 0.10)], 0.008, "TN_Metal_Painted", seg=5)
            mb.sweep([(0.035, 0, 0.09), (0.075, 0, 0.08), (0.07, 0, 0.03), (0.045, 0, 0.025)], 0.005, "TN_Metal_Painted", seg=5)
        for x, y in ((-0.09, -0.06), (-0.02, -0.10), (0.07, -0.09)):
            with mb.at(x, y, 0.008):
                mb.lathe([(0.017, 0), (0.02, 0.07)], "TN_Glass_Frosted", seg=9)
                mb.cyl((0, 0, 0.004), (0, 0, 0.05), 0.0165, "TN_Food_Green", seg=9)
    elif kind == "Cafe":
        for x in (-0.09, 0.09):
            with mb.at(x, 0, 0):
                mb.lathe([(0.055, 0), (0.06, 0.012), (0.02, 0.012), (0.03, 0.03), (0.035, 0.06), (0.03, 0.06), (0.028, 0.05), (0.0, 0.05)], "TN_Ceramic_White", seg=14, cap1=False)
        with mb.at(0, 0.12, 0):
            mb.lathe([(0.035, 0), (0.04, 0.03), (0.03, 0.03), (0.028, 0.012), (0.0, 0.012)], "TN_Glass_Frosted", seg=10, cap1=False)
    else:                                                                       # assiette de poisson, pain, bouteille d'eau
        mb.lathe([(0.09, 0), (0.14, 0.018), (0.135, 0.02), (0.085, 0.008), (0.0, 0.008)], "TN_Ceramic_White", seg=18, cap1=False)
        poisson(mb, (-0.10, 0, 0.022), 0.20)
        mb.dome((0.04, -0.07, 0.012), 0.025, "TN_Food_Yellow", normal=(0, 0, 1), seg=8, steps=2)
        for i in range(3):
            mb.rbox((0.18 + i * 0.035, -0.03, 0.0), (0.21 + i * 0.035, 0.05, 0.05), "TN_Food_Bread", r=0.015, seg=2)
        with mb.at(-0.2, 0.08, 0):
            mb.lathe([(0.035, 0), (0.035, 0.16), (0.014, 0.21), (0.014, 0.23)], "TN_Glass_Frosted", seg=10)
            mb.cyl((0, 0, 0.23), (0, 0, 0.245), 0.016, "TN_Plastic_Blue", seg=8)


def ensemble(mb, t, c, n=4, R=0.62, dessus="The", haut=0.72):
    table(mb, t)
    r = rnd_de(t + c)
    for i in range(n):
        a = 2 * PI * i / n + PI / 4 * (n == 4 and t in ("Plastique", "Marbre"))
        with mb.at(R * math.sin(a), R * math.cos(a), 0, rz=-math.degrees(a) + r.uniform(-14, 14)):
            chaise(mb, c)
    if dessus:
        with mb.at(0, 0, haut):
            service(mb, dessus)


# --------------------------------------------------------------------------- #
# Étals, caisses, commerces
# --------------------------------------------------------------------------- #
def poisson(mb, p, L, rz=0.0, mat="TN_Fish"):
    with mb.at(p[0], p[1], p[2], rz=rz):
        n = 5
        v, f = [], []
        S = [(0.0, 0.01, 0.01), (0.16, 0.10, 0.055), (0.42, 0.14, 0.07), (0.72, 0.075, 0.04), (0.86, 0.03, 0.02), (1.0, 0.13, 0.008)]
        for x, h, w in S:
            for a in range(6):
                v.append((x * L, h * L * math.cos(a * PI / 3), max(0.002, w * L * (0.9 + math.sin(a * PI / 3) * 0.9))))
        for i in range(n):
            for a in range(6):
                f.append((i * 6 + a, i * 6 + (a + 1) % 6, i * 6 + 6 + (a + 1) % 6, i * 6 + 6 + a))
        f += [tuple(range(5, -1, -1)), tuple(n * 6 + a for a in range(6))]
        brut(mb, v, f, mat)


def _tas(mb, r, x0, y0, x1, y1, z, q, mat, rangs=1, bombe=0.05):
    """Fruits rangés en quinconce (demi-sphères)."""
    nx, ny = max(1, int((x1 - x0) / (q * 1.9))), max(1, int((y1 - y0) / (q * 1.9)))
    for i in range(nx):
        for j in range(ny):
            x = x0 + (i + 0.5 + 0.25 * (j % 2)) * (x1 - x0) / (nx + 0.25)
            y = y0 + (j + 0.5) * (y1 - y0) / ny
            d = 1 - max(abs(2 * (x - x0) / (x1 - x0) - 1), abs(2 * (y - y0) / (y1 - y0) - 1)) ** 2
            mb.dome((x, y, z + bombe * d), q * r.uniform(0.92, 1.06), mat, normal=(0, 0, 1), seg=6, steps=2)
    mb.box((x0, y0, z - 0.04), (x1, y1, z + bombe * 0.4), mat)


def cageot(mb, L=0.5, W=0.33, H=0.16, mat="TN_Wood_Raw", lattes=2):
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.box((sx * (L / 2 - 0.012) - 0.012, sy * (W / 2 - 0.012) - 0.012, 0), (sx * (L / 2 - 0.012) + 0.012, sy * (W / 2 - 0.012) + 0.012, H + 0.03), mat)
    for i in range(lattes):
        z = 0.015 + i * H / lattes
        zz = z + H / lattes - 0.02
        for sy in (-1, 1):
            mb.box((-L / 2, sy * W / 2 - 0.003, z), (L / 2, sy * W / 2 + 0.003, zz), mat)
        for sx in (-1, 1):
            mb.box((sx * L / 2 - 0.003, -W / 2, z), (sx * L / 2 + 0.003, W / 2, zz), mat)
    mb.box((-L / 2, -W / 2, 0.005), (L / 2, W / 2, 0.012), mat)


FRUITS = {"Orange": ("TN_Food_Orange", 0.04), "Tomato": ("TN_Food_Red", 0.036), "Lemon": ("TN_Food_Yellow", 0.032), "Pepper": ("TN_Food_Green", 0.036), "Melon": ("TN_Food_Yellow", 0.075), "Watermelon": ("TN_Food_Green", 0.11)}


def caisse(mb, f):
    if f == "Poisson":
        r = rnd_de("cp")
        _bac(mb, 0.56, 0.36, 0.14, "TN_Plastic_White")
        mb.box((-0.26, -0.16, 0.02), (0.26, 0.16, 0.09), "TN_Dirt_Ice")
        for i in range(9):
            poisson(mb, (-0.22 + r.uniform(0, 0.10), -0.14 + i * 0.033, 0.092), r.uniform(0.24, 0.32), r.uniform(-6, 6))
        return
    cageot(mb)
    if f:
        m, q = FRUITS[f]
        _tas(mb, rnd_de(f), -0.235, -0.15, 0.235, 0.15, 0.13, q, m)


def _bac(mb, L, W, H, mat, e=0.01):
    mb.box((-L / 2, -W / 2, 0), (L / 2, W / 2, 0.012), mat)
    for a, b in (((-L / 2, -W / 2), (L / 2, -W / 2 + e)), ((-L / 2, W / 2 - e), (L / 2, W / 2)), ((-L / 2, -W / 2 + e), (-L / 2 + e, W / 2 - e)), ((L / 2 - e, -W / 2 + e), (L / 2, W / 2 - e))):
        mb.box((a[0], a[1], 0.012), (b[0], b[1], H), mat)
    mb.box((-L / 2 - 0.012, -W / 2 - 0.012, H - 0.025), (-L / 2, W / 2 + 0.012, H), mat)
    mb.box((L / 2, -W / 2 - 0.012, H - 0.025), (L / 2 + 0.012, W / 2 + 0.012, H), mat)


def etal(mb, kind, W=2.0):
    r = rnd_de(kind)
    if kind == "Fruits":                                                       # étal en gradins sous toile
        for i in range(3):
            y, z = -0.55 + i * 0.36, 0.45 + i * 0.18
            for j in range(4):
                f = ("Orange", "Tomato", "Lemon", "Pepper", "Tomato", "Orange", "Pepper", "Lemon", "Lemon", "Pepper", "Orange", "Tomato")[i * 4 + j]
                with mb.at(-W / 2 + 0.25 + j * 0.5, y, z, rx=14):
                    cageot(mb, 0.47, 0.33, 0.12)
                    m, q = FRUITS[f]
                    mb.box((-0.225, -0.155, 0.02), (0.225, 0.155, 0.10), m)
                    for a in range(4):
                        for b in range(3):
                            mb.dome((-0.17 + a * 0.113 + 0.03 * (b % 2), -0.105 + b * 0.105, 0.09), q * 1.25, m, normal=(0, 0, 1), seg=6, steps=2)
        for x in (-W / 2 + 0.03, 0, W / 2 - 0.03):
            mb.beam((x, -0.72, 0), (x, -0.72, 0.44), 0.05, 0.05, "TN_Wood_Planks")
            mb.beam((x, 0.36, 0), (x, 0.36, 0.86), 0.05, 0.05, "TN_Wood_Planks")
            mb.beam((x, -0.74, 0.41), (x, 0.38, 0.80), 0.045, 0.05, "TN_Wood_Planks")
    elif kind == "Poisson":                                                    # table à glace carrelée
        mb.box((-W / 2, -0.40, 0), (W / 2, 0.40, 0.72), "TN_Tile_White")
        with mb.at(0, 0, 0.78, rx=9):
            mb.box((-W / 2 - 0.04, -0.46, -0.06), (W / 2 + 0.04, 0.44, 0.0), "TN_Marble_White")
            mb.box((-W / 2 + 0.04, -0.40, 0.0), (W / 2 - 0.04, 0.38, 0.05), "TN_Dirt_Ice")
            for i in range(17):
                for j in range(2):
                    poisson(mb, (-W / 2 + 0.12 + i * 0.105, -0.34 + j * 0.36, 0.052), r.uniform(0.24, 0.34), 90 + r.uniform(-9, 9), "TN_Fish" if (i // 5 + j) % 2 else "TN_Food_Red" if (i // 5) == 1 else "TN_Fish")
    elif kind == "Epices":
        M = ("TN_Food_Red", "TN_Food_Yellow", "TN_Food_Orange", "TN_Food_Green", "TN_Soil", "TN_Food_Bread")
        for i in range(6):
            with mb.at((i % 3 - 1) * 0.42, (i // 3) * 0.42 - 0.2, 0):
                mb.lathe([(0.17, 0), (0.19, 0.12), (0.185, 0.36), (0.20, 0.40), (0.21, 0.37)], "TN_Fabric_Linen", seg=12, cap1=False)
                mb.lathe([(0.185, 0.36), (0.09, 0.45), (0.0, 0.52)], M[i], seg=12, cap0=False)
    elif kind == "Pain":
        for x in (-0.55, 0.55):
            mb.box((x - 0.02, -0.25, 0), (x + 0.02, 0.25, 1.35), "TN_Wood")
        for k in range(3):
            z = 0.45 + k * 0.38
            mb.box((-0.53, -0.27, z), (0.53, 0.25, z + 0.02), "TN_Wood")
            for i in range(8 if k else 6):
                if k == 1:
                    mb.dome((-0.42 + i * 0.12, -0.02 + 0.1 * (i % 2), z + 0.02), 0.085, "TN_Food_Bread", normal=(0, 0, 1), h=0.05, seg=9, steps=2)
                else:
                    with mb.at(-0.44 + i * 0.12, 0, z + 0.05, rz=90 + r.uniform(-5, 5)):
                        mb.sweep([(-0.24, 0, 0), (-0.12, 0, 0.004), (0.12, 0, 0.004), (0.24, 0, 0)], 0.035, "TN_Food_Bread", seg=6)
    elif kind == "Bambalouni":                                                 # vendeur de beignets : bassine d'huile, comptoir carrelé
        mb.box((-0.8, -0.4, 0), (0.8, 0.4, 0.85), "TN_Tile_Deco")
        mb.box((-0.84, -0.44, 0.85), (0.84, 0.44, 0.90), "TN_Marble_White")
        with mb.at(-0.32, 0, 0.90):
            mb.lathe([(0.24, 0), (0.33, 0.12), (0.35, 0.12), (0.26, -0.0)], D, seg=18, cap0=False, cap1=False)
            mb.lathe([(0.31, 0.09), (0.0, 0.09)], "TN_Food_Yellow", seg=16, cap0=False, cap1=False)
        for i in range(9):
            c = (0.30 + (i % 3) * 0.13, -0.18 + (i // 3) * 0.14, 0.925 + 0.02 * (i % 2))
            mb.sweep([(c[0] + 0.043 * math.cos(2 * PI * k / 9), c[1] + 0.043 * math.sin(2 * PI * k / 9), c[2]) for k in range(9)], 0.021, "TN_Food_Bread", seg=6, closed=True)
        mb.box((0.22, -0.27, 0.90), (0.66, 0.24, 0.908), "TN_Metal_White")
        mb.sweep([(-0.5, 0.2, 0.95), (-0.62, 0.32, 1.3), (-0.62, 0.32, 1.7)], 0.008, G, seg=5)
    elif kind == "Machmoum":                                                   # plateau du vendeur de jasmin
        mb.lathe([(0.24, 0), (0.26, 0.05), (0.25, 0.05), (0.23, 0.012), (0.0, 0.012)], "TN_Wicker", seg=18, cap1=False)
        for i in range(24):
            a, q = i * 2.4, 0.20 * math.sqrt((i + 0.5) / 24)
            x, y = q * math.cos(a), q * math.sin(a)
            mb.rod((x, y, 0.012), (x * 1.06, y * 1.06, 0.12), 0.004, 0.004, "TN_Reed")
            mb.dome((x * 1.06, y * 1.06, 0.115), 0.020, "TN_Fabric_White", normal=(0, 0, 1), h=0.035, seg=7, steps=2)
            mb.cyl((x * 1.05, y * 1.05, 0.10), (x * 1.06, y * 1.06, 0.117), 0.012, "TN_Fabric_Red", seg=6)
    elif kind == "Poterie":                                                    # céramiques de Nabeul sur gradins
        for i in range(3):
            mb.box((-0.8, -0.45 + i * 0.28, 0.0), (0.8, -0.17 + i * 0.28, 0.25 + i * 0.25), "TN_Wood")
        T = ("TN_Tile_Deco", "TN_Tile_Blue", "TN_Tile_Green", "TN_Terracotta", "TN_Tile_Deco_B", "TN_Tile_Yellow")
        P = ([(0.05, 0), (0.09, 0.07), (0.085, 0.16), (0.04, 0.21), (0.055, 0.25)], [(0.05, 0), (0.14, 0.06), (0.15, 0.065), (0.13, 0.055), (0.0, 0.012)], [(0.06, 0), (0.11, 0.10), (0.05, 0.22), (0.035, 0.28), (0.05, 0.31)], [(0.10, 0), (0.10, 0.02), (0.02, 0.16), (0.03, 0.18), (0.0, 0.20)])
        for i in range(3):
            for j in range(5):
                with mb.at(-0.64 + j * 0.32, -0.31 + i * 0.28, 0.25 + i * 0.25):
                    mb.lathe(P[(i * 2 + j) % 4], T[(i * 5 + j * 2) % 6], seg=12)
    elif kind == "Tapis":
        for x in (-0.9, 0.9):
            mb.beam((x, -0.3, 0), (x, 0.0, 1.6), 0.04, 0.04, "TN_Wood_Planks")
            mb.beam((x, 0.3, 0), (x, 0.0, 1.6), 0.04, 0.04, "TN_Wood_Planks")
        mb.cyl((-1.0, 0, 1.6), (1.0, 0, 1.6), 0.025, "TN_Wood_Planks", seg=8)
        for x0, m in ((-0.85, "TN_Rug_Pattern"), (0.05, "TN_Rug")):
            rows = [[(x0 + 0.8 * j / 3, y, z) for j in range(4)] for y, z in ((-0.30, 0.25), (-0.16, 0.95), (-0.03, 1.60), (0.0, 1.635), (0.03, 1.60), (0.14, 1.0), (0.26, 0.35))]
            mb.grid(rows, m, thick=0.012)
    elif kind == "Vetements":
        for x in (-0.75, 0.75):
            mb.beam((x, -0.28, 0.02), (x, 0.28, 0.02), 0.03, 0.03, G)
            mb.tube((x, 0, 0), (x, 0, 1.5), 0.016, G, step=0.6)
        mb.tube((-0.75, 0, 1.5), (0.75, 0, 1.5), 0.014, G, step=0.8)
        T = ("TN_Fabric_White", "TN_Fabric_Sky", "TN_Fabric_Red", "TN_Fabric_Stripes", "TN_Fabric_Black", "TN_Fabric_Pink", "TN_Fabric_Beige", "TN_Fabric_Green")
        for i in range(12):
            with mb.at(-0.66 + i * 0.12, 0, 0, rz=r.uniform(-8, 8)):
                h = r.choice((0.62, 0.70, 1.0))
                mb.prism([(-0.17, 1.42 - h), (0.17, 1.42 - h), (0.20, 1.36), (0.03, 1.44), (-0.03, 1.44), (-0.20, 1.36)], -0.015, 0.015, r.choice(T), plane="YZ")
                mb.sweep([(0, 0, 1.43), (0, 0, 1.49), (0, 0.02, 1.515)], 0.003, G, seg=4)
    elif kind == "Bouees":                                                     # jouets de plage gonflables
        mb.tube((0, 0, 0), (0, 0, 2.1), 0.02, G, step=0.6)
        mb.lathe([(0.25, 0), (0.25, 0.03), (0.03, 0.05)], D, seg=12)
        T = ("TN_Plastic_Orange", "TN_Plastic_Blue", "TN_Plastic_Yellow", "TN_Plastic_Red", "TN_Plastic_Green", "TN_Plastic_White")
        for i in range(8):
            a, z, R = i * 2.4, 0.6 + 0.19 * i, 0.20 if i % 3 else 0.26
            with mb.at(0.13 * math.cos(a), 0.13 * math.sin(a), z, rz=math.degrees(a)):
                mb.sweep([(0.05, R * math.cos(2 * PI * k / 12), R * math.sin(2 * PI * k / 12) - R * 0.6) for k in range(12)], 0.06, T[i % 6], seg=7, closed=True)
    elif kind == "Paniers":
        for i in range(7):
            with mb.at((i % 3 - 1) * 0.40, (i // 3) * 0.36 - 0.3, 0 if i < 6 else 0.0):
                q, h = 0.15 + 0.03 * (i % 3), 0.24 + 0.06 * (i % 2)
                mb.lathe([(q * 0.8, 0), (q, h * 0.5), (q * 1.06, h), (q, h), (q * 0.75, 0.03)], "TN_Wicker", seg=12, cap1=False)
                mb.sweep([(-q, 0, h), (-q * 0.6, 0, h + 0.16), (q * 0.6, 0, h + 0.16), (q, 0, h)], 0.012, "TN_Rope", seg=5)
    elif kind == "Journaux":
        for x in (-0.5, 0.5):
            mb.beam((x, -0.2, 0), (x, 0.12, 1.5), 0.03, 0.03, D)
        for k in range(4):
            z = 0.3 + k * 0.32
            y = -0.2 + 0.32 * z / 1.5
            mb.box((-0.5, y - 0.07, z), (0.5, y, z + 0.015), D)
            for i in range(5):
                with mb.at(-0.4 + i * 0.2, y - 0.035, z + 0.015, rx=-12):
                    mb.box((-0.085, -0.01, 0), (0.085, 0.012, 0.25), ("TN_Paint_White", "TN_Cardboard", "TN_Fabric_Sky", "TN_Fabric_Red")[(i + k) % 4])


def charrette(mb, kind):
    """Charrette de vendeur ambulant : figues de Barbarie, maïs, glaces à l'eau."""
    m = "TN_Wood_Sky" if kind != "Mais" else "TN_Wood_Green"
    mb.box((-0.75, -0.42, 0.62), (0.75, 0.42, 0.68), m)
    for a, b in (((-0.75, -0.42), (0.75, -0.39)), ((-0.75, 0.39), (0.75, 0.42)), ((-0.75, -0.39), (-0.72, 0.39)), ((0.72, -0.39), (0.75, 0.39))):
        mb.box((a[0], a[1], 0.68), (b[0], b[1], 0.86), m)
    for s in (-1, 1):
        with mb.at(0.15, s * 0.50, 0.38):
            mb.sweep([(0.36 * math.cos(2 * PI * i / 18), 0, 0.36 * math.sin(2 * PI * i / 18)) for i in range(18)], 0.022, "TN_Rubber", seg=6, closed=True)
            for i in range(8):
                a = 2 * PI * i / 8
                mb.rod((0, 0, 0), (0.35 * math.cos(a), 0, 0.35 * math.sin(a)), 0.012, 0.012, G)
            mb.cyl((0, -0.04, 0), (0, 0.04, 0), 0.05, G, seg=8)
        mb.beam((-0.7, s * 0.34, 0.65), (-1.35, s * 0.34, 0.82), 0.04, 0.04, m)
        mb.beam((-0.62, s * 0.34, 0.62), (-0.66, s * 0.34, 0.0), 0.04, 0.04, m)
    mb.cyl((0.15, -0.5, 0.38), (0.15, 0.5, 0.38), 0.02, D, seg=6)
    mb.box((0.10, -0.38, 0.38), (0.20, 0.38, 0.62), m)
    r = rnd_de(kind)
    if kind == "Figues":
        _tas(mb, r, -0.70, -0.37, 0.70, 0.37, 0.76, 0.05, "TN_Food_Orange", bombe=0.12)
    elif kind == "Mais":
        mb.box((-0.65, -0.33, 0.70), (0.10, 0.33, 0.84), D)
        mb.box((-0.62, -0.30, 0.84), (0.07, 0.30, 0.85), "TN_Rust")
        for i in range(9):
            y = -0.25 + (i % 5) * 0.12
            x = -0.45 + (i // 5) * 0.28
            mb.cyl((x, y, 0.875), (x + 0.2, y, 0.875), 0.024, "TN_Food_Yellow", seg=7)
    else:
        for x, q in ((-0.45, "TN_Food_Yellow"), (0.0, "TN_Food_Green"), (0.45, "TN_Food_Red")):
            mb.cyl((x, 0, 0.68), (x, 0, 1.02), 0.18, G, seg=16)
            mb.lathe([(0.185, 1.02), (0.10, 1.06), (0.03, 1.07), (0.03, 1.12), (0.0, 1.12)], G, seg=14)
    for x in (-0.68, 0.68):
        for y in (-0.36, 0.36):
            mb.rod((x, y, 0.86), (x, y, 2.0), 0.025, 0.025, "TN_Wood")
    toile(mb, -0.85, 0.85, [(0.5, 1.95), (0.18, 2.12), (-0.18, 2.12), (-0.5, 1.95)], "TN_Fabric_Stripes", n=8, lambrequin=0.14, feston=6)


def meuble(mb, kind):
    r = rnd_de(kind)
    if kind == "Frigo":                                                        # vitrine à boissons, porte de verre
        cadre(mb, -0.33, 0.12, 0.33, 1.95, -0.32, 0.30, 0.04, "TN_Metal_Red")
        mb.box((-0.33, -0.32, 0), (0.33, 0.30, 0.12), "TN_Plastic_Black")
        mb.box((-0.29, 0.26, 0.16), (0.29, 0.30, 1.91), "TN_Plastic_White")
        mb.box((-0.29, -0.325, 0.16), (0.29, -0.318, 1.66), "TN_Glass")
        mb.box((-0.33, -0.33, 1.70), (0.33, -0.32, 1.93), "TN_Light_Emissive")
        mb.box((0.24, -0.36, 0.8), (0.27, -0.325, 1.2), "TN_Plastic_Black")
        for k in range(4):
            z = 0.20 + k * 0.36
            mb.box((-0.29, -0.28, z), (0.29, 0.26, z + 0.01), G)
            for i in range(7):
                with mb.at(-0.24 + i * 0.08, -0.22, z + 0.01):
                    mb.lathe([(0.03, 0), (0.032, 0.15), (0.013, 0.21), (0.013, 0.24)], ("TN_Plastic_Red", "TN_Plastic_Orange", "TN_Plastic_Green", "TN_Plastic_Yellow")[(k + i // 3) % 4], seg=8)
    elif kind == "Congelateur":
        mb.rbox((-0.65, -0.33, 0.08), (0.65, 0.33, 0.82), "TN_Plastic_White", r=0.04, seg=2)
        mb.box((-0.60, -0.28, 0.0), (0.60, 0.28, 0.08), "TN_Plastic_Black")
        mb.box((-0.65, -0.335, 0.20), (0.65, -0.33, 0.62), "TN_Plastic_Blue")
        with mb.at(0, 0, 0.83, rx=4):
            for x in (-0.31, 0.31):
                mb.box((x - 0.30, -0.30, 0.0 + 0.012 * (x > 0)), (x + 0.30, 0.30, 0.008 + 0.012 * (x > 0)), "TN_Glass")
                mb.box((x - 0.30, -0.31, 0.0 + 0.012 * (x > 0)), (x + 0.30, -0.29, 0.02 + 0.012 * (x > 0)), "TN_Plastic_Black")
    elif kind == "Comptoir":
        mb.box((-1.0, -0.30, 0), (1.0, 0.30, 0.95), "TN_Wood_Brown")
        for i in range(4):
            cadre(mb, -0.97 + i * 0.49, 0.10, -0.50 + i * 0.49, 0.88, -0.32, -0.30, 0.05, "TN_Wood_Brown")
        mb.box((-1.06, -0.38, 0.95), (1.06, 0.34, 1.0), "TN_Marble_White")
    elif kind == "ComptoirZinc":
        mb.box((-1.0, -0.30, 0), (1.0, 0.30, 1.05), "TN_Tile_Deco_C")
        mb.rbox((-1.06, -0.40, 1.05), (1.06, 0.34, 1.10), G, r=0.02, seg=2)
        mb.tube((-1.0, -0.42, 0.18), (1.0, -0.42, 0.18), 0.02, "TN_Metal_Brass", step=0.8)
    elif kind == "Vitrine":                                                    # vitrine à gâteaux
        mb.box((-0.75, -0.35, 0), (0.75, 0.35, 0.55), "TN_Metal_White")
        mb.box((-0.75, 0.31, 0.55), (0.75, 0.35, 1.25), "TN_Metal_White")
        mb.box((-0.75, -0.12, 1.25), (0.75, 0.35, 1.29), "TN_Marble_White")
        q = [(-0.75, -0.35, 0.55), (0.75, -0.35, 0.55), (0.75, -0.12, 1.25), (-0.75, -0.12, 1.25)]
        brut(mb, q + [(x, y + 0.006, z) for x, y, z in q], [(0, 1, 2, 3), (7, 6, 5, 4), (1, 0, 4, 5), (2, 1, 5, 6), (3, 2, 6, 7), (0, 3, 7, 4)], "TN_Glass")
        for k, z in enumerate((0.58, 0.88)):
            mb.box((-0.73, -0.22 + k * 0.08, z), (0.73, 0.30, z + 0.012), G)
            for i in range(10):
                m = ("TN_Food_Bread", "TN_Food_Yellow", "TN_Food_Green", "TN_Food_Red", "TN_Fabric_White")[(i + k) % 5]
                for j in range(3):
                    mb.rbox((-0.68 + i * 0.137, -0.15 + k * 0.06 + j * 0.13, z + 0.012), (-0.58 + i * 0.137, -0.05 + k * 0.06 + j * 0.13, z + 0.055), m, r=0.01, seg=1)
    elif kind == "Rayonnage":
        for x in (-0.6, 0.6):
            mb.box((x - 0.02, -0.18, 0), (x + 0.02, 0.18, 2.0), "TN_Metal_Grey")
        T = ("TN_Plastic_Yellow", "TN_Plastic_Red", "TN_Plastic_Blue", "TN_Cardboard", "TN_Plastic_Green", "TN_Plastic_White")
        for k in range(5):
            z = 0.1 + k * 0.4
            mb.box((-0.58, -0.18, z), (0.58, 0.18, z + 0.02), "TN_Metal_Grey")
            x = -0.55
            while x < 0.48 and k < 5:
                w, h = r.uniform(0.07, 0.16), r.uniform(0.15, 0.30)
                m = r.choice(T)
                if r.random() < 0.5:
                    mb.box((x, -0.15, z + 0.02), (x + w, 0.05, z + 0.02 + h), m)
                else:
                    mb.cyl((x + w / 2, -0.08, z + 0.02), (x + w / 2, -0.08, z + 0.02 + h * 0.7), w / 2, m, seg=9)
                x += w + 0.012
    elif kind == "Gaz":                                                        # cage de bouteilles de gaz
        for i in range(6):
            with mb.at(-0.38 + (i % 3) * 0.36, -0.16 + (i // 3) * 0.34, 0.05):
                mb.lathe([(0.12, 0), (0.15, 0.04), (0.155, 0.36), (0.12, 0.46), (0.045, 0.50), (0.04, 0.55)], "TN_Metal_Painted" if i % 2 else "TN_Metal_Green", seg=14)
                mb.sweep([(0.09 * math.cos(2 * PI * k / 10), 0.09 * math.sin(2 * PI * k / 10), 0.60) for k in range(10)], 0.010, "TN_Metal_Painted" if i % 2 else "TN_Metal_Green", seg=5, closed=True)
                for a in (0, 2.1, 4.2):
                    mb.rod((0.10 * math.cos(a), 0.10 * math.sin(a), 0.44), (0.09 * math.cos(a), 0.09 * math.sin(a), 0.60), 0.012, 0.012, "TN_Metal_Painted" if i % 2 else "TN_Metal_Green")
        for sx in (-0.58, 0.54):
            for sy in (-0.36, 0.36):
                mb.beam((sx, sy, 0), (sx, sy, 0.95), 0.03, 0.03, D)
        for z in (0.05, 0.5, 0.93):
            for sy in (-0.36, 0.36):
                mb.beam((-0.58, sy, z), (0.54, sy, z), 0.02, 0.02, D)
            for sx in (-0.58, 0.54):
                mb.beam((sx, -0.36, z), (sx, 0.36, z), 0.02, 0.02, D)
    elif kind == "Eau":                                                        # packs d'eau empilés
        for k in range(2):
            for i in range(3 - k):
                x0 = -0.45 + i * 0.30 + k * 0.15
                for a in range(3):
                    for b in range(2):
                        with mb.at(x0 + 0.05 + a * 0.09, -0.05 + b * 0.09, k * 0.31):
                            mb.lathe([(0.042, 0), (0.042, 0.21), (0.015, 0.27), (0.015, 0.30)], "TN_Glass_Frosted", seg=8)
                            mb.cyl((0, 0, 0.285), (0, 0, 0.305), 0.017, "TN_Plastic_Blue", seg=6)
                mb.box((x0, -0.095, k * 0.31 + 0.09), (x0 + 0.28, 0.09, k * 0.31 + 0.16), "TN_Plastic_Blue")
    elif kind == "Balance":
        mb.rbox((-0.15, -0.17, 0), (0.15, 0.17, 0.10), "TN_Metal_White", r=0.02, seg=1)
        mb.box((-0.17, -0.13, 0.12), (0.17, 0.15, 0.135), G)
        mb.cyl((0, 0, 0.10), (0, 0, 0.12), 0.03, G, seg=8)
        mb.box((-0.07, -0.175, 0.03), (0.07, -0.17, 0.08), "TN_Plastic_Black")
    elif kind == "Cage":                                                       # cage à oiseaux bleue et blanche en fil de fer
        a = 0.15
        for z in (0.02, 0.24):
            mb.sweep([(-a, -a, z), (a, -a, z), (a, a, z), (-a, a, z)], 0.006, "TN_Paint_White", seg=4, closed=True)
        n = 7
        for i in range(n):
            u = -a + 2 * a * i / n
            for p in ((u, -a), (a, u), (-u, a), (-a, -u)):
                k = 1 - max(0, 0)
                mb.rod((p[0], p[1], 0.02), (p[0], p[1], 0.24), 0.0035, 0.0035, "TN_Paint_White")
                mb.rod((p[0], p[1], 0.24), (p[0] * 0.45, p[1] * 0.45, 0.36), 0.0035, 0.0035, "TN_Paint_Blue")
                if i % 2 == 0:
                    mb.rod((p[0] * 0.45, p[1] * 0.45, 0.36), (0, 0, 0.42), 0.0035, 0.0035, "TN_Paint_Blue")
        mb.box((-a, -a, 0), (a, a, 0.015), "TN_Wood_Sky")
        mb.cyl((-a, 0, 0.12), (a, 0, 0.12), 0.005, "TN_Wood", seg=5)
        mb.sweep([(0.03 * math.cos(2 * PI * k / 8), 0, 0.45 + 0.03 * math.sin(2 * PI * k / 8)) for k in range(8)], 0.004, G, seg=4, closed=True)


def build(kit):
    t = Atelier(kit, "Terrace", etages="rdc", placement="terrace", poids=2.0)
    for k, en, col in (("Plastique", "Plastic", teintes("TN_Plastic_White", "TN_Plastic_Blue", "TN_Plastic_Green", "TN_Plastic_Red")), ("Paille", "Straw", teintes("TN_Wood_Sky", "TN_Wood_Brown", "TN_Wood_Green", "TN_Wood_White")),
                       ("Bistrot", "Bistro", teintes(D, "TN_Metal_White", "TN_Metal_Green")), ("Rotin", "Wicker", None), ("Pliante", "Folding", teintes("TN_Metal_Painted", "TN_Metal_Green", "TN_Metal_Red")),
                       ("Tabouret", "Stool", teintes("TN_Wood_Planks", "TN_Wood_Sky")), ("TabouretBar", "BarStool", None), ("Banquette", "Sedari", None)):
        t(f"Seat_{en}", lambda mb, k=k: chaise(mb, k), ["seat", "ecrasable" if k != "Banquette" else "masonry"] + (["identity"] if k in ("Paille", "Banquette") else []), **(dict(couleurs=col) if col else {}))
    for k, en in (("Plastique", "PlasticRound"), ("Bleue", "WoodSky"), ("Marbre", "MarbleBistro"), ("Nappe", "Tablecloth"), ("Longue", "LongWood"), ("Plateau", "BrassTray"), ("Pique", "Picnic")):
        t(f"Table_{en}", lambda mb, k=k: table(mb, k), ["table", "ecrasable"] + (["identity"] if k == "Plateau" else []))
    P = ("TN_Fabric_White", "TN_Fabric_Red", "TN_Fabric_Blue", "TN_Fabric_Stripes", "TN_Fabric_Green", "TN_Fabric_Beige")
    pb = [((-0.05, -0.05, 0), (0.05, 0.05, 2.3))]
    t("Parasol_Round", lambda mb: parasol(mb, P[0]), ["parasol", "poteau"], boites=pb, couleurs=teintes(*P))
    t("Parasol_Square", lambda mb: parasol(mb, P[5], R=1.9, h=2.6, carre=True), ["parasol", "poteau"], boites=pb, couleurs=teintes(P[5], P[0], P[1]))
    t("Parasol_Thatch_Beach", lambda mb: parasol(mb, "TN_Thatch", R=1.35, pied=False, paille=True), ["parasol", "beach", "identity"], boites=pb, placement="beach")
    t("Parasol_Beach", lambda mb: parasol(mb, "TN_Fabric_Stripes", R=0.95, h=1.95, pied=False), ["parasol", "beach", "poteau"], boites=pb, placement="beach", couleurs=teintes(P[3], P[1], P[2], P[4]))
    d = Atelier(kit, "Terrace", etages="rdc", placement="table_top", collision="none")
    d("Chicha", chicha, ["shisha", "cafe", "identity"])
    for k, en in (("The", "TeaTray"), ("Cafe", "Coffee"), ("Repas", "FishMeal")):
        d(f"Service_{en}", lambda mb, k=k: service(mb, k), ["service", "cafe"])
    s = Atelier(kit, "Terrace", etages="rdc", placement="terrace", collision="boxes", poids=2.0)
    s("Set_PlasticRound_4", lambda mb: ensemble(mb, "Plastique", "Plastique", 4, 0.66, "The"), ["set", "cafe", "ecrasable"])
    s("Set_StrawSky_4", lambda mb: ensemble(mb, "Bleue", "Paille", 4, 0.58, "The", 0.74), ["set", "cafe", "ecrasable", "identity"])
    s("Set_Bistro_2", lambda mb: ensemble(mb, "Marbre", "Bistrot", 2, 0.55, "Cafe", 0.715), ["set", "cafe", "ecrasable"])
    s("Set_Restaurant_4", lambda mb: ensemble(mb, "Nappe", "Paille", 4, 0.66, "Repas", 0.735), ["set", "restaurant", "ecrasable", "identity"])
    c = Atelier(kit, "Shops", etages="rdc", placement="shop_front", poids=1.5)
    c("Crate_Wood_Empty", lambda mb: caisse(mb, None), ["crate", "ecrasable"])
    c("Crate_Fruit", lambda mb: caisse(mb, "Orange"), ["crate", "fruit", "ecrasable"], couleurs=teintes("TN_Food_Orange", "TN_Food_Red", "TN_Food_Yellow", "TN_Food_Green"))
    for f in ("Melon", "Watermelon"):
        c(f"Crate_{f}", lambda mb, f=f: caisse(mb, f), ["crate", "fruit", "ecrasable"])
    c("Crate_FishIce", lambda mb: caisse(mb, "Poisson"), ["crate", "fish", "identity"])
    for k, en in (("Fruits", "Fruit"), ("Poisson", "Fish"), ("Epices", "Spices"), ("Pain", "Bread"), ("Bambalouni", "Bambalouni"), ("Poterie", "Pottery"), ("Tapis", "Rugs"), ("Vetements", "Clothes"), ("Bouees", "BeachToys"), ("Paniers", "Baskets"), ("Journaux", "Newspapers")):
        c(f"Stall_{en}", lambda mb, k=k: etal(mb, k), ["stall", "ecrasable" if k not in ("Poisson", "Bambalouni") else "masonry"] + (["identity"] if k in ("Poisson", "Bambalouni", "Poterie") else []))
    c("Tray_JasmineSeller", lambda mb: etal(mb, "Machmoum"), ["jasmine", "identity"], placement="hand", collision="none")
    for k, en in (("Figues", "PricklyPear"), ("Mais", "Corn"), ("Glace", "Lemonade")):
        c(f"Cart_{en}", lambda mb, k=k: charrette(mb, k), ["cart", "vendor", "ecrasable", "identity"])
    for k, en in (("Frigo", "DrinksFridge"), ("Congelateur", "IceCreamFreezer"), ("Comptoir", "CounterWood"), ("ComptoirZinc", "CounterCafe"), ("Vitrine", "PastryCase"), ("Rayonnage", "Shelves"), ("Gaz", "GasBottles"), ("Eau", "WaterPacks"), ("Balance", "Scale"), ("Cage", "BirdCage")):
        c(f"Fixture_{en}", lambda mb, k=k: meuble(mb, k), ["fixture", "cabossable" if k in ("Frigo", "Congelateur", "Gaz") else "ecrasable"] + (["identity"] if k == "Cage" else []))
