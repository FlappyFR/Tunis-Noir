"""Terrasses de café et de restaurant, étals et vitrines, port de pêche de La Goulette.

Pivot : au sol, au centre. Rien n'est écrit ni marqué. Meubles étiquetés « ecrasable » ou « cabossable ».
"""
import math

from mathutils import Vector

from .aides import brut, cadre, cercle, courbe, fer, pli, pot, rnd_de, toile, volute
from . import marchandises as mar
from .marchandises import poisson
from .neuf import Atelier, ancre, teintes
from . import tissu as ts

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


def chaise(mb, kind, mat=None, k=0):
    if kind == "Plastique":                                                    # monobloc blanche
        mb.scan(mat or "TN_Scan_chaise", (0.5707, 0.5635, 0.8687))
    elif kind == "Paille":                                                     # bois peint, assise de paille
        m = mat or "TN_Wood_Sky"
        r = rnd_de("chaise%d" % k)                                             # quatre chaises, quatre vécus : barreaux un peu de travers, paille plus ou moins creusée
        for sx in (-1, 1):
            if mb.lod == 0:                                                    # pied tourné : deux bagues, un renflement
                with mb.at(sx * 0.19, -0.18, 0):
                    mb.lathe([(0.0135, 0.0), (0.0165, 0.07), (0.0185, 0.145), (0.0185, 0.175), (0.0150, 0.19), (0.0190, 0.235), (0.0185, 0.285), (0.0185, 0.315), (0.0145, 0.33), (0.0205, 0.365), (0.0205, 0.45)], m, seg=8)
            else:
                mb.beam((sx * 0.19, -0.18, 0), (sx * 0.19, -0.18, 0.45), 0.035, 0.035, m)
            mb.beam((sx * 0.18, 0.18, 0), (sx * 0.17, 0.24, 0.92), 0.035, 0.035, m)
            for z in (0.16, 0.30):
                mb.beam((sx * 0.19, -0.18, z + r.uniform(-0.006, 0.006)), (sx * 0.18, 0.19, z + r.uniform(-0.006, 0.006)), 0.02, 0.02, m)
        for z in (0.16, 0.30):
            mb.beam((-0.19, -0.18, z), (0.19, -0.18, z), 0.02, 0.02, m)
        for i, z in enumerate((0.58, 0.72, 0.86)):
            if mb.lod == 0:                                                    # traverse cintrée, le haut en accolade
                y0, dz = 0.205 + i * 0.012, r.uniform(-0.004, 0.004)
                X = [-0.178 + 0.356 * j / 8 for j in range(9)]
                C = [1 - (x / 0.178) ** 2 for x in X]
                mb.ruban([(x, z + dz * x / 0.178 + 0.010 * c) for x, c in zip(X, C)], 0.052, m, y=y0, d=0.014)      # planche cintrée : le fil suit la courbe
            else:
                mb.beam((-0.175, 0.205 + i * 0.012, z), (0.175, 0.205 + i * 0.012, z), 0.014, 0.05, m)
        q, h = 0.207, 0.468                                                    # paille tressée : quatre triangles qui se rejoignent au milieu, creusé par l'usage
        creux = r.uniform(0.030, 0.048)
        A = [(q - 0.010, h - 0.040), (q, h - 0.026), (q, h - 0.012), (q - 0.012, h - 0.001), (q * 0.62, h - 0.40 * creux), (q * 0.28, h - 0.88 * creux)]      # le bourrelet passe autour du cadre, le milieu s'est creusé
        if mb.lod:
            A = [A[0], A[2], A[4]]
        n = 32 if mb.lod == 0 else 4                                           # quatre côtés, coins ronds : la paille tourne autour du cadre
        def tour(a, i):
            t = math.radians(-135 + 360 * i / n)                           # carré aux coins ronds ; chaque toron de jonc fait une petite bosse au bord
            c, s_ = math.cos(t), math.sin(t)
            if mb.lod:
                return a * (1 if c > 0 else -1), a * (1 if s_ > 0 else -1)
            k = a / (abs(c) ** 6 + abs(s_) ** 6) ** (1 / 6) * (1 - (0.008 if i % 2 else 0.0) * (a > 0.15))
            return k * c, k * s_
        V = [(*tour(a, i), z) for a, z in A for i in range(n)] + [(0, 0.01, h - creux)]
        long = [0.0]
        for (a, z), (b, w) in zip(A, A[1:]):
            long.append(long[-1] + math.hypot(a - b, z - w))
        F, U = [], []
        def lg(i, j):                                                          # avance le long du côté j
            x, y, _ = V[i]
            return (x, y, -x, -y)[j] + q
        for r_ in range(len(A)):
            for i in range(n):
                j, i2 = i // (n // 4), (i + 1) % n
                p0, p1 = n * r_ + i, n * r_ + i2
                if r_ < len(A) - 1:
                    F.append((p0, p1, p1 + n, p0 + n))
                    U.append([(lg(p0, j), long[r_]), (lg(p1, j), long[r_]), (lg(p1, j), long[r_ + 1]), (lg(p0, j), long[r_ + 1])])
                else:
                    F.append((p0, p1, len(V) - 1))
                    U.append([(lg(p0, j), long[r_]), (lg(p1, j), long[r_]), (q, long[r_] + A[-1][0])])
        fin = 2.0                                                              # torons de 4 à 5 mm, enroulés en travers du cadre : ils passent par-dessus le bord et filent vers le milieu
        mb.image([(V, F, [[(fin * a + 0.31 * (f // (n // 4) % 4), 0.55 * fin * b + 0.13 * k) for a, b in uv] for f, uv in enumerate(U)])], "TN_Thatch", lisse=True)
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
        q = lambda z: 0.12 + 0.03 * (1 - z / 0.42)                               # traverses assemblées dans les pieds, deux hauteurs
        for z, s in ((0.15, 0), (0.21, 1)):
            for t in (-1, 1):
                a, b_ = ((-q(z), t * q(z), z), (q(z), t * q(z), z)) if s else ((t * q(z), -q(z), z), (t * q(z), q(z), z))
                mb.cyl(a, b_, 0.010, m, seg=8)
        for t in (-1, 1):                                                       # ceinture sous l'assise
            mb.box((-0.115, t * 0.115 - 0.010, 0.375), (0.115, t * 0.115 + 0.010, 0.42), m)
            mb.box((t * 0.115 - 0.010, -0.105, 0.375), (t * 0.115 + 0.010, 0.105, 0.42), m)
        mb.lathe([(0.160, 0.42), (0.168, 0.425), (0.17, 0.434), (0.17, 0.446), (0.164, 0.454), (0.150, 0.455), (0.08, 0.451), (0.0, 0.450)], m, seg=36, cap1=False)      # assise tournée, un peu creusée
    elif kind == "TabouretBar":
        m = mat or "TN_Metal_Red"
        mb.lathe([(0.20, 0), (0.20, 0.02), (0.03, 0.05), (0.025, 0.70)], G, seg=14)
        mb.cyl((0, 0, 0.70), (0, 0, 0.78), 0.17, m, seg=16)
        mb.sweep([(0.15 * math.cos(2 * PI * i / 12), 0.15 * math.sin(2 * PI * i / 12), 0.28) for i in range(12)], 0.010, G, seg=5, closed=True)
    else:                                                                       # Banquette maçonnée à coussins (sedari)
        mb.box((-0.9, -0.33, 0), (0.9, 0.33, 0.30), "TN_WallPaint")
        from .aides import coussin
        for i in range(2):                                                     # deux matelas d'assise bombés
            with mb.at(-0.45 + i * 0.9, 0.33, 0.36, rx=90):
                coussin(mb, 0.90, 0.68, 0.125, "TN_Rug_Pattern", k=9.0, n=10, rentre=0.0)
        for i in range(3):
            with mb.at(-0.6 + i * 0.6, 0.22, 0.405, rx=-16, rz=(3, -2, 4)[i]):
                coussin(mb, 0.56, 0.40, 0.19, ("TN_Fabric_Blue", "TN_Fabric_Stripes", "TN_Fabric_Red")[i], n=10)


def table(mb, kind):
    if kind == "Plastique":
        _pieds(mb, 0.52, 0.52, 0.68, 0.025, "TN_Plastic_White", 0.06)
        W_ = "TN_Plastic_White"                                                  # plateau moulé : rebord roulé, gorge, trou du parasol, nervures dessous
        mb.lathe([(0.030, 0.700), (0.030, 0.712), (0.036, 0.714), (0.405, 0.714), (0.412, 0.711), (0.420, 0.711), (0.428, 0.718), (0.440, 0.720), (0.448, 0.714), (0.450, 0.700), (0.448, 0.682), (0.442, 0.682), (0.440, 0.700), (0.030, 0.700)], W_, seg=48, cap0=False, cap1=False)
        for i in range(8):
            with mb.at(rz=45 * i + 22.5):
                mb.box((0.05, -0.003, 0.684), (0.440, 0.003, 0.701), W_, lod_max=0)
        for i in range(12):                                                     # étoile en relief du moule
            with mb.at(rz=30 * i):
                mb.prism([(0.09, 0.714), (0.385, 0.714), (0.375, 0.7165), (0.10, 0.7165)], -0.003, 0.003, W_, lod_max=0)
        for i in range(4):                                                      # manchons où s'emboîtent les pieds
            a = PI / 4 + i * PI / 2
            with mb.at(0.26 * math.sqrt(2) * math.cos(a), 0.26 * math.sqrt(2) * math.sin(a), 0):
                mb.lathe([(0.033, 0.60), (0.036, 0.605), (0.044, 0.700)], W_, seg=14, cap0=False, cap1=False)
    elif kind == "Bleue":
        _pieds(mb, 0.60, 0.60, 0.70, 0.028, "TN_Wood_Sky", 0.0, False)
        mb.box((-0.35, -0.35, 0.70), (0.35, 0.35, 0.74), "TN_Wood_Sky")
        mb.box((-0.32, -0.32, 0.62), (0.32, 0.32, 0.70), "TN_Wood_Sky")
    elif kind == "Marbre":
        mb.lathe([(0.24, 0), (0.24, 0.02), (0.07, 0.06), (0.035, 0.12), (0.035, 0.62), (0.12, 0.69)], D, seg=14)
        mb.cyl((0, 0, 0.69), (0, 0, 0.715), 0.32, "TN_Marble_White", seg=22)
    elif kind == "Nappe":                                                      # restaurant : nappe à carreaux
        _pieds(mb, 0.70, 0.70, 0.70, 0.022, D, 0.0)
        W, h = 0.42, 0.735
        mb.box((-W + 0.006, -W + 0.006, h - 0.03), (W - 0.006, W - 0.006, h - 0.003), "TN_Wood_Planks")
        n, tours = 14, []                                                       # une seule toile : dessus, arête arrondie, retombée à plis et pointes aux coins
        for k, (a, c) in enumerate((((-W, -W), (W, -W)), ((W, -W), (W, W)), ((W, W), (-W, W)), ((-W, W), (-W, -W)))):
            for i in range(n):
                u = i / n
                tours.append((a[0] + (c[0] - a[0]) * u, a[1] + (c[1] - a[1]) * u, u, k))
        def bord(t, x, y, u, k):                                                # t : 0 en haut, 1 en bas
            coin = max(0.0, 1 - min(u, 1 - u) * 5.0)
            pli = 0.016 * math.sin(u * 2 * PI * 3 + k * 1.3) * (1 - coin) + 0.050 * coin
            nx, ny = ((0, -1), (1, 0), (0, 1), (-1, 0))[k]
            if u == 0.0:                                                        # pointe du coin : dans la diagonale
                px, py = ((0, -1), (1, 0), (0, 1), (-1, 0))[k - 1]
                nx, ny = (nx + px) * 0.7071, (ny + py) * 0.7071
            d = 0.005 + (0.010 + pli) * t ** 0.8
            return (x + nx * d, y + ny * d, h - 0.004 - (0.235 + 0.075 * coin ** 1.5 + 0.006 * math.sin(k * 2 + u * 9)) * t)
        T_ = tours + tours[:1]
        for k in range(4):                                                      # un pan par côté : les carreaux tombent droit au lieu de filer en biais autour de la table
            C = T_[k * n:(k + 1) * n + 1]
            lig = [[bord(t, *q) for q in C] for t in (1.0, 0.72, 0.42, 0.18, 0.04)]
            lig.append([(x * 0.992, y * 0.992, h) for x, y, _, _ in C])
            mb.grid(lig, "TN_Fabric_Check", thick=0.0025)
        mb.grid([[(-W * 0.994 + 2 * W * 0.994 * i / 4, -W * 0.994 + 2 * W * 0.994 * j / 4, h) for i in range(5)] for j in range(5)], "TN_Fabric_Check", thick=0.0025)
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
        mb.lathe([(0.0, 0.385), (0.325, 0.385), (0.335, 0.390), (0.352, 0.412), (0.358, 0.418), (0.360, 0.420), (0.356, 0.4235), (0.349, 0.421), (0.332, 0.400), (0.322, 0.395), (0.265, 0.3945), (0.262, 0.3965), (0.256, 0.3965), (0.253, 0.3945), (0.135, 0.3945), (0.132, 0.3965), (0.126, 0.3965), (0.123, 0.3945), (0.0, 0.3945)], "TN_Laiton", seg=48, cap0=False, cap1=False)
        for i in range(24):                                                     # rosace et frise martelées en relief
            with mb.at(rz=15 * i):
                q = (0.292, 0.012, 0.0085) if i % 2 else (0.292, 0.018, 0.0055)
                mb.raw([(q[0] - q[1], 0, 0.3947), (q[0], -q[2], 0.3947), (q[0] + q[1], 0, 0.3947), (q[0], q[2], 0.3947), (q[0], 0, 0.3972)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], ["TN_Laiton"] * 4, lod_max=0)
                if i % 2 == 0:
                    mb.raw([(0.140, 0, 0.3947), (0.190, -0.014, 0.3947), (0.245, 0, 0.3947), (0.190, 0.014, 0.3947), (0.190, 0, 0.3975)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], ["TN_Laiton"] * 4, lod_max=0)
                if i % 3 == 0:
                    mb.raw([(0.020, 0, 0.3947), (0.065, -0.013, 0.3947), (0.115, 0, 0.3947), (0.065, 0.013, 0.3947), (0.065, 0, 0.3975)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], ["TN_Laiton"] * 4, lod_max=0)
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
        r = rnd_de("paillote")
        def rang(q0, z0, q1, z1, frange):                                       # une couche de paille : cône, jupe courte, puis des mèches serrées qui se chevauchent
            mb.lathe([(q1 * 1.004, z1 - 0.035), (q1, z1), (0.5 * (q0 + q1), 0.5 * (z0 + z1) + 0.018), (q0, z0)], "TN_Thatch", seg=32, cap0=False, cap1=False)
            n = max(24, round(q1 * 105))
            for j in range(n):
                c, l = 2 * PI * (j + r.uniform(-0.35, 0.35)) / n, frange * r.choice((0.45, 0.7, 0.85, 1.0, 1.25))
                d, q = PI / n * r.uniform(1.1, 1.7), q1 * 1.004 + r.uniform(0.001, 0.007)
                e, t, dc = q + r.uniform(-0.012, 0.016), d * r.uniform(0.15, 0.55), r.uniform(-0.5, 0.5) * d
                mb.quads([((q * math.cos(c - d), q * math.sin(c - d), z1 - 0.004), (q * math.cos(c + d), q * math.sin(c + d), z1 - 0.004), (e * math.cos(c + dc + t), e * math.sin(c + dc + t), z1 - 0.035 - l), (e * math.cos(c + dc - t), e * math.sin(c + dc - t), z1 - 0.035 - l * r.uniform(0.8, 1.1)))], "TN_Thatch")
        rang(R * 0.60, h - 0.27, R * 0.98, h - 0.60, 0.13)                       # du bas vers le haut : chaque couche recouvre la suivante
        rang(R * 0.24, h - 0.07, R * 0.68, h - 0.305, 0.065)
        rang(0.012, h + 0.05, R * 0.33, h - 0.085, 0.05)
        n = 22                                                                  # dessous, vu de la serviette
        mb.grid([[(q * math.cos(-2 * PI * j / n), q * math.sin(-2 * PI * j / n), z) for j in range(n + 1)] for q, z in ((R * 0.985, h - 0.635), (R * 0.55, h - 0.30), (0.03, h - 0.03))], "TN_Thatch", entier=True)
        for i in range(6):
            a = 2 * PI * i / 6
            mb.cyl((0, 0, h - 0.15), (R * 0.95 * math.cos(a), R * 0.95 * math.sin(a), h - 0.62), 0.02, m, seg=5)
        return
    a0 = PI / k
    c0 = 0.80                                                             # au-delà, la toile dépasse les baleines et pend
    def pan(i):
        def f(u, v):
            t = 0.05 + 0.95 * min(1.0, v / c0)
            a = 2 * PI * (i + u) / k + a0
            s = math.cos(PI / k) / math.cos(PI / k - 2 * PI / k * u) if carre else 1 - 0.045 * math.sin(PI * u)
            z = h - 0.42 * t ** 1.45 - (0.035 * t * math.sin(PI * u) if carre else 0.0)
            return (R * t * s * math.cos(a), R * t * s * math.sin(a), z - max(0.0, v - c0) / (1 - c0) * 0.15)
        return f
    for i in range(k):                                                    # un pan de toile par baleine, cousu au suivant ; trois tirages différents, jamais deux voisins pareils
        e = ts.nappe(f"pan{i % 3}", pan(0), lambda u, v: v == 0.0 or (u in (0.0, 1.0) and v <= c0 + 0.01) or (carre and abs(v - c0) < 0.013), ampleur=(1.012 if carre else 1.02, 1.004), ourlets="bgd", cassure=c0, raideur=1.5)
        with mb.at(rz=360.0 * i / k):
            mb.tissu(e, mat, part=1 / k)
    for i in range(k):
        a = 2 * PI * i / k + a0
        c, s = math.cos(a), math.sin(a)
        mb.rod((0.02 * c, 0.02 * s, h - 0.02), (R * 0.97 * c, R * 0.97 * s, h - 0.44), 0.012, 0.012, m)
        mb.rod((0.02 * c, 0.02 * s, h - 0.62), (R * 0.52 * c, R * 0.52 * s, h - 0.22), 0.010, 0.010, m)
    mb.dome((0, 0, h), 0.03, m, normal=(0, 0, 1), h=0.06, seg=8, steps=2)


def chicha(mb, mat="TN_Glass_Frosted"):
    mb.lathe([(0.075, 0), (0.095, 0.02), (0.10, 0.07), (0.06, 0.16), (0.032, 0.22), (0.035, 0.24)], "TN_Glaze_Blue", seg=14)
    mb.lathe([(0.024, 0.24), (0.034, 0.27), (0.014, 0.30), (0.014, 0.40), (0.026, 0.43), (0.012, 0.47), (0.012, 0.58), (0.022, 0.61), (0.012, 0.63), (0.012, 0.66), (0.075, 0.665), (0.08, 0.675), (0.012, 0.675), (0.014, 0.69)], "TN_Metal_Brass", seg=12, cap0=False)
    mb.lathe([(0.018, 0.69), (0.035, 0.735), (0.03, 0.735)], "TN_Terracotta", seg=10)
    mb.cyl((0.0, 0, 0.735), (0.0, 0, 0.75), 0.022, "TN_Plastic_Black", seg=8)
    P = [(0.02, 0, 0.28), (0.14, -0.02, 0.33), (0.26, -0.08, 0.18), (0.24, -0.20, 0.04), (0.08, -0.26, 0.02), (-0.12, -0.20, 0.02), (-0.18, -0.06, 0.16), (-0.13, 0.0, 0.40), (-0.09, 0.0, 0.62)]
    mb.sweep(courbe(P, 4), 0.010, "TN_Fabric_Red", seg=6)
    mb.beam((-0.09, 0, 0.60), (-0.03, 0.0, 0.76), 0.012, 0.012, "TN_Wood_Brown")


def service(mb, kind):
    if kind == "The":                                                          # plateau, théière, verres à thé
        mb.lathe([(0.0, 0.0), (0.18, 0.0), (0.20, 0.02), (0.19, 0.02), (0.17, 0.008), (0.0, 0.008)], "TN_Metal_Brass", seg=32, cap0=False, cap1=False)
        with mb.at(0.05, 0.04, 0.008):
            mb.lathe([(0.033, 0), (0.044, 0.010), (0.050, 0.030), (0.049, 0.052), (0.042, 0.075), (0.030, 0.095), (0.030, 0.100), (0.026, 0.110), (0.012, 0.122), (0.005, 0.126), (0.008, 0.133), (0.0, 0.14)], "TN_Metal_Painted", seg=20)
            mb.sweep([(-0.045, 0, 0.032), (-0.062, 0, 0.040), (-0.075, 0, 0.058), (-0.083, 0, 0.080), (-0.095, 0, 0.100)], 0.010, "TN_Metal_Painted", seg=8, r_end=0.005)
            mb.sweep([(0.033, 0, 0.090), (0.055, 0, 0.096), (0.073, 0, 0.086), (0.078, 0, 0.064), (0.070, 0, 0.042), (0.047, 0, 0.026)], 0.005, "TN_Metal_Painted", seg=7)
        for x, y in ((-0.09, -0.06), (-0.02, -0.10), (0.07, -0.09)):
            with mb.at(x, y, 0.008):
                mb.lathe([(0.016, 0), (0.0185, 0.02), (0.0165, 0.035), (0.0205, 0.07)], "TN_Glass", seg=16, cap1=False)
                mb.lathe([(0.0145, 0.004), (0.0170, 0.02), (0.0150, 0.035), (0.0170, 0.053)], "TN_The", seg=16)
    elif kind == "Cafe":
        for x in (-0.09, 0.09):
            with mb.at(x, 0, 0):
                mb.lathe([(0.030, 0), (0.034, 0.003), (0.056, 0.010), (0.060, 0.013), (0.054, 0.013), (0.030, 0.007), (0.0, 0.007)], "TN_Ceramic_White", seg=24, cap1=False)      # soucoupe
                mb.lathe([(0.020, 0.007), (0.026, 0.014), (0.032, 0.030), (0.0345, 0.052), (0.035, 0.060), (0.032, 0.060), (0.031, 0.049)], "TN_Ceramic_White", seg=22, cap1=False)
                mb.lathe([(0.0309, 0.0495), (0.0, 0.0495)], "TN_The", seg=22, cap0=False, cap1=False)
                k = 1 if x > 0 else -1
                mb.sweep([(k * 0.032, 0, 0.050), (k * 0.045, 0, 0.052), (k * 0.052, 0, 0.041), (k * 0.046, 0, 0.028), (k * 0.029, 0, 0.022)], 0.0032, "TN_Ceramic_White", seg=7)      # anse
                mb.sweep([(-0.030, -0.040, 0.0135), (0.010, -0.043, 0.0145), (0.032, -0.036, 0.0150)], 0.0022, "TN_Alu_Frame", seg=5)      # petite cuillère
        with mb.at(0, 0.12, 0):
            mb.lathe([(0.040, 0), (0.044, 0.004), (0.044, 0.026), (0.040, 0.030), (0.034, 0.026), (0.032, 0.008), (0.0, 0.007)], "TN_Glaze_Brown", seg=22, cap1=False)      # cendrier, deux mégots
            for a, b in (((-0.018, 0.010), (0.012, 0.016)), ((0.006, -0.018), (0.030, -0.030))):
                mb.cyl((a[0], a[1], 0.011), (b[0], b[1], 0.013 if b[0] < 0.02 else 0.031), 0.0036, "TN_Plastic_White", seg=7)
    else:                                                                       # assiette de poisson, pain, bouteille d'eau
        mb.lathe([(0.09, 0), (0.14, 0.018), (0.135, 0.02), (0.085, 0.008), (0.0, 0.008)], "TN_Ceramic_White", seg=18, cap1=False)
        poisson(mb, (-0.11, 0, 0.016), 0.22, 0.0, "daurade")
        mb.dome((0.04, -0.07, 0.012), 0.025, "TN_Food_Yellow", normal=(0, 0, 1), seg=8, steps=2)
        for i in range(3):
            with mb.at(0.215 + i * 0.024, 0.0, 0.026 - 0.003 * i, rz=8 * i - 6, ry=62):      # tranches de baguette : croûte autour, mie au milieu
                mb.cyl((0, 0, -0.009), (0, 0, 0.009), 0.030, "TN_Croute", seg=14)
                mb.cyl((0, 0, -0.0095), (0, 0, 0.0095), 0.026, "TN_Food_Bread", seg=14)
        for i in range(7):                                                      # salade au bord de l'assiette
            a = 0.5 + i * 0.28
            mb.dome((0.085 * math.cos(a), 0.085 * math.sin(a), 0.010), 0.021, ("TN_Food_Green", "TN_Food_Red")[i % 3 == 1], normal=(math.cos(i * 2.0) * 0.4, math.sin(i * 2.0) * 0.4, 1), h=0.016, seg=7, steps=2)
        with mb.at(-0.2, 0.08, 0):
            mb.lathe([(0.030, 0), (0.035, 0.005), (0.035, 0.055), (0.032, 0.062), (0.035, 0.069), (0.035, 0.16), (0.024, 0.195), (0.013, 0.215), (0.013, 0.23)], "TN_Glass_Edge", seg=14)
            mb.lathe([(0.0355, 0.08), (0.0355, 0.135)], "TN_Plastic_Blue", seg=14, cap0=False, cap1=False)
            mb.cyl((0, 0, 0.23), (0, 0, 0.245), 0.016, "TN_Plastic_Blue", seg=8)


def ensemble(mb, t, c, n=4, R=0.62, dessus="The", haut=0.72):
    table(mb, t)
    r = rnd_de(t + c)
    for i in range(n):
        a = 2 * PI * i / n + PI / 4 * (n == 4 and t in ("Plastique", "Marbre"))
        with mb.at(R * math.sin(a), R * math.cos(a), 0, rz=-math.degrees(a) + r.uniform(-14, 14)):
            chaise(mb, c, "TN_Scan_chaise_b" if c == "Plastique" else None, k=i)
    if dessus:
        with mb.at(0, 0, haut):
            service(mb, dessus)


# --------------------------------------------------------------------------- #
# Étals, caisses, commerces
# --------------------------------------------------------------------------- #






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





def caisse(mb, f):
    r = rnd_de("cp" if f == "Poisson" else f or "vide")
    if f == "Poisson":
        _bac(mb, 0.56, 0.36, 0.14, "TN_Plastic_White")
        mb.grid([[(-0.268 + 0.536 * i / 5, -0.168 + 0.336 * j / 3, 0.092 + r.uniform(-0.008, 0.010)) for i in range(6)] for j in range(4)], "TN_Dirt_Ice")
        for i in range(8):
            g = i % 2
            poisson(mb, (-0.235 + 0.47 * g + r.uniform(-0.012, 0.012), -0.128 + i * 0.036, 0.090 + 0.010 * g), r.uniform(0.38, 0.45), 180 * g + r.uniform(-8, 8))
        return
    cageot(mb)
    if f in ("Melon", "Watermelon"):
        mar.gros_fruits(mb, r, -0.235, -0.155, 0.235, 0.155, 0.015, f, 2 if f == "Melon" else 1)
    elif f:
        mar.tas(mb, r, -0.236, -0.156, 0.236, 0.156, 0.135, f, 0.05, 6, 4, 6, serre=True)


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
                f = ("Orange", "Tomato", "Lemon", "Pepper", "Apple", "Onion", "Pepper", "Orange", "Lemon", "FigueViolette", "Tomato", "Apple")[i * 4 + j]
                with mb.at(-W / 2 + 0.25 + j * 0.5 + (r.uniform(-0.006, 0.006) if 0 < j < 3 else 0.0), y + (r.uniform(-0.016, 0.016) if i == 1 else r.uniform(0.0, 0.014) if i == 0 else r.uniform(-0.014, 0.0)), z, rx=14 + (r.uniform(-1.5, 1.5) if i == 1 else 0.0), rz=r.uniform(-3.2, 3.2) if 0 < j < 3 else 0.0):      # posés à la main
                    p = {(0, 2): "bleue", (1, 0): "plastique", (1, 3): "verte", (2, 2): "bleue"}.get((i, j))      # caisses de plastique dépareillées parmi les cageots de bois
                    if p:
                        mb.scan("TN_Scan_caisse_" + p, (0.47, 0.33, 0.125))
                    else:
                        cageot(mb, 0.47, 0.33, 0.12, lattes=3 if (i + 2 * j) % 5 == 1 else 2)
                    e = {(0, 1): 0.075, (1, 2): 0.080, (2, 1): 0.082}.get((i, j), 0.10)      # certaines sont déjà bien entamées
                    mar.tas(mb, r, -0.225, -0.155, 0.225, 0.155, e, f, 0.045 if e == 0.10 else 0.018, 6, 4, 12 if i else 15, 1 if i else 0, serre=True)      # rangs du fond : fruits un peu plus légers
        for x in (-W / 2 + 0.03, 0, W / 2 - 0.03):
            mb.beam((x, -0.72, 0), (x, -0.72, 0.44), 0.05, 0.05, "TN_Wood_Planks")
            mb.beam((x, 0.36, 0), (x, 0.36, 0.86), 0.05, 0.05, "TN_Wood_Planks")
            mb.beam((x, -0.74, 0.41), (x, 0.38, 0.80), 0.045, 0.05, "TN_Wood_Planks")
            mb.beam((x, -0.70, 0.17), (x, 0.35, 0.185), 0.035, 0.045, "TN_Wood_Planks")
        for y, z in ((-0.70, 0.375), (0.34, 0.215)):                          # traverses clouées aux pieds
            mb.beam((-W / 2 + 0.05, y, z), (W / 2 - 0.05, y, z + 0.006), 0.03, 0.05, "TN_Wood_Planks")
    elif kind == "Poisson":                                                    # table à glace carrelée
        mb.box((-W / 2, -0.40, 0), (W / 2, 0.40, 0.72), "TN_Tile_White")
        with mb.at(0, 0, 0.78, rx=9):
            mb.box((-W / 2 - 0.04, -0.46, -0.06), (W / 2 + 0.04, 0.44, 0.0), "TN_Marble_White")
            b = lambda i, j: 0.0 if i in (0, 14) or j in (0, 5) else 0.052 + r.uniform(-0.012, 0.012)
            mb.grid([[(-W / 2 + 0.03 + (W - 0.06) * i / 14, -0.41 + 0.80 * j / 5, b(i, j)) for i in range(15)] for j in range(6)], "TN_Dirt_Ice")
            E = ("daurade", "loup", "pagre", "maquereau")                       # chaque espèce a son carré de glace
            for i in range(17):
                for j in range(2):
                    e = E[(i * 4 // 17 + 2 * j) % 4]
                    L = {"daurade": 0.30, "loup": 0.37, "pagre": 0.31, "maquereau": 0.33}[e] * r.uniform(0.9, 1.08)
                    poisson(mb, (-W / 2 + 0.14 + i * 0.108, 0.02 - j * 0.385 + 0.33, 0.052 + 0.006 * (i % 2)), L, -90 + r.uniform(-10, 10), e, rx=r.uniform(4, 14))
            for x in (-0.55, 0.30):
                with mb.at(x, 0.33, 0.045, rz=r.uniform(0, 90)):
                    mb.scan("TN_Scan_citron", (0.06, 0.06, 0.08), centre=True)
    elif kind == "Epices":
        M = tuple("TN_Epice_" + k for k in ("Paprika", "Curcuma", "Cumin", "Menthe", "Harissa", "Sel"))
        for i in range(6):
            with mb.at((i % 3 - 1) * 0.42, (i // 3) * 0.42 - 0.2, 0):
                g = r.uniform(0, 6)                                             # sac de toile affaissé, col roulé ; la poudre fait un dôme mou
                def tour(q, z, a=0.05, n=14):
                    return [(q * (1 + a * math.sin(3 * 2 * PI * k / n + g) + a * 0.6 * math.sin(5 * 2 * PI * k / n)) * math.cos(2 * PI * k / n), q * (1 + a * math.sin(3 * 2 * PI * k / n + g)) * math.sin(2 * PI * k / n), z + 0.012 * math.sin(2 * 2 * PI * k / n + g) * (z > 0.2)) for k in range(n + 1)]
                mb.grid([tour(q, z, a) for q, z, a in ((0.165, 0.0, 0.03), (0.200, 0.05, 0.05), (0.198, 0.20, 0.06), (0.182, 0.34, 0.03), (0.202, 0.385, 0.03), (0.212, 0.36, 0.04), (0.216, 0.31, 0.04))], "TN_Fabric_Linen")
                mb.grid([tour(q, z, 0.02) for q, z in ((0.186, 0.350), (0.150, 0.405), (0.098, 0.452), (0.045, 0.482), (0.004, 0.490))], M[i])
    elif kind == "Pain":
        for x in (-0.55, 0.55):
            mb.box((x - 0.02, -0.25, 0), (x + 0.02, 0.25, 1.35), "TN_Wood")
        for k in range(3):
            z = 0.45 + k * 0.38
            mb.box((-0.53, -0.27, z), (0.53, 0.25, z + 0.02), "TN_Wood")
            for i in range(12):
                if k == 1:                                                      # pains ronds, à cheval les uns sur les autres
                    mar.pain_rond(mb, -0.43 + (i % 6) * 0.172, -0.13 + 0.25 * (i // 6), z + 0.02 + 0.004 * (i % 2), 0.19, r)
                elif k == 0 or i < 9:
                    mar.baguette(mb, (-0.45 + i * 0.081 + (0.09 if k else 0), r.uniform(-0.02, 0.02), z + 0.018), 0.50, r, 90 + r.uniform(-4, 4))
    elif kind == "Bambalouni":                                                 # vendeur de beignets : bassine d'huile, comptoir carrelé
        mb.box((-0.8, -0.4, 0), (0.8, 0.4, 0.85), "TN_Tile_Deco")
        mb.box((-0.84, -0.44, 0.85), (0.84, 0.44, 0.90), "TN_Marble_White")
        with mb.at(-0.32, 0, 0.90):
            mb.lathe([(0.24, 0), (0.33, 0.12), (0.35, 0.12), (0.26, -0.0)], D, seg=18, cap0=False, cap1=False)
            mb.lathe([(0.31, 0.09), (0.0, 0.09)], "TN_Huile", seg=16, cap0=False, cap1=False)
            for a in range(4):                                                   # beignets en train de frire
                c = (0.15 * math.cos(a * 1.7), 0.15 * math.sin(a * 1.7), 0.094)
                mb.sweep([(c[0] + 0.045 * math.cos(2 * PI * k / 9), c[1] + 0.045 * math.sin(2 * PI * k / 9), c[2]) for k in range(9)], 0.021, "TN_Croute", seg=6, closed=True)
        for i in range(9):
            c = (0.30 + (i % 3) * 0.13, -0.18 + (i // 3) * 0.14, 0.925 + 0.02 * (i % 2))
            mb.sweep([(c[0] + 0.043 * math.cos(2 * PI * k / 9), c[1] + 0.043 * math.sin(2 * PI * k / 9), c[2]) for k in range(9)], 0.021, "TN_Croute", seg=6, closed=True)
        mb.box((0.22, -0.27, 0.90), (0.66, 0.24, 0.908), "TN_Metal_White")
        mb.sweep([(-0.5, 0.2, 0.95), (-0.62, 0.32, 1.3), (-0.62, 0.32, 1.7)], 0.008, G, seg=5)
    elif kind == "Machmoum":                                                   # plateau du vendeur de jasmin
        mb.lathe([(0.24, 0), (0.26, 0.05), (0.25, 0.05), (0.23, 0.012), (0.0, 0.012)], "TN_Wicker", seg=18, cap1=False)
        for i in range(14):                                                    # machmoum : boutons de jasmin fermés, liés au fil rouge sur une tige d'alfa
            a, q = i * 2.4, 0.195 * math.sqrt((i + 0.5) / 14)
            x, y = q * math.cos(a), q * math.sin(a)
            mb.rod((x, y, 0.012), (x * 1.06, y * 1.06, 0.10), 0.004, 0.004, "TN_Reed")
            mb.cyl((x * 1.05, y * 1.05, 0.088), (x * 1.06, y * 1.06, 0.108), 0.0075, "TN_Fabric_Red", seg=6)
            for j in range(10):
                b, t = j * 2.4 + i, (0.0, 24.0, 24.0, 24.0, 52.0, 52.0, 52.0, 52.0, 52.0, 52.0)[j]
                with mb.at(x * 1.06, y * 1.06, 0.100, rz=math.degrees(b)):
                    with mb.at(0, 0, 0, ry=t):
                        mb.lathe([(0.0024, 0.006), (0.0058, 0.034), (0.0, 0.050)], "TN_Ceramic_White", seg=4, cap0=False, cap1=False)
    elif kind == "Poterie":                                                    # céramiques de Nabeul sur gradins
        for i in range(3):
            mb.box((-0.8, -0.45 + i * 0.28, 0.0), (0.8, -0.17 + i * 0.28, 0.25 + i * 0.25), "TN_Wood")
        T = ("TN_Glaze_Brown", "TN_Glaze_Blue", "TN_Glaze_Green", "TN_Terracotta", "TN_Ceramic_White", "TN_Glaze_Yellow")
        V = (("TN_Scan_pot_bleu", 0.19, 0.32), ("TN_Scan_pot_vert", 0.15, 0.30), ("TN_Scan_pot_ocre", 0.18, 0.26), ("TN_Scan_pot_terre", 0.17, 0.32), ("TN_Scan_pot_ciel", 0.14, 0.27))
        for i in range(3):
            for j in range(5):
                with mb.at(-0.64 + j * 0.32 + r.uniform(-0.02, 0.02), -0.31 + i * 0.28, 0.25 + i * 0.25, rz=r.uniform(0, 360)):
                    k = (i * 5 + j * 2) % 6
                    s = r.uniform(0.90, 1.10)
                    if k == 5 or (i, j) in ((0, 3), (2, 0)):                      # plat creux émaillé
                        mb.lathe([(0.055, 0), (0.06, 0.012), (0.11, 0.038), (0.145, 0.062), (0.150, 0.066), (0.143, 0.066), (0.10, 0.040), (0.05, 0.020), (0.0, 0.018)], T[(i + j) % 6], seg=16, cap1=False)
                    else:
                        q, w, h = V[k]
                        mb.scan(q, (w * s, w * s, h * s), fin=int(i == 2))
    elif kind == "Tapis":
        for x in (-0.9, 0.9):
            mb.beam((x, -0.3, 0), (x, 0.0, 1.6), 0.04, 0.04, "TN_Wood_Planks")
            mb.beam((x, 0.3, 0), (x, 0.0, 1.6), 0.04, 0.04, "TN_Wood_Planks")
        mb.cyl((-1.0, 0, 1.6), (1.0, 0, 1.6), 0.025, "TN_Wood_Planks", seg=8)
        for x0, w, m, g in ((-0.88, 0.84, "TN_Rug_Pattern", 0.0), (0.06, 0.80, "TN_Rug", 2.0)):
            C = [(-0.33, 0.16), (-0.27, 0.42), (-0.20, 0.72), (-0.13, 1.05), (-0.065, 1.38), (-0.030, 1.58), (0.0, 1.637), (0.030, 1.58), (0.065, 1.38), (0.13, 1.05), (0.20, 0.72), (0.27, 0.40)]
            rows = []
            for y, z in C:                                                        # tapis souple : il retombe en grandes ondes, ses bords ne sont pas droits
                k = max(0.0, 1.55 - z)
                rows.append([(x0 + w * j / 10 + 0.012 * k * math.sin(2.5 * z + g), y + (1 if y > 0 else -1) * 0.028 * k * math.sin(PI * 2.4 * j / 10 + g + 0.8 * z), z + 0.012 * k * math.sin(j * 0.9 + g)) for j in range(11)])
            mb.grid(rows, m, thick=0.012)
            for rang, dz in ((rows[0], -1), (rows[-1], -1)):                       # franges nouées
                for j in range(20):
                    u = (j + 0.5) / 2.0
                    a, e = rang[int(u)], rang[min(10, int(u) + 1)]
                    p = [a[q] + (e[q] - a[q]) * (u - int(u)) for q in range(3)]
                    mb.sweep([(p[0], p[1], p[2] + 0.004), (p[0] + r.uniform(-0.006, 0.006), p[1] + r.uniform(-0.006, 0.006), p[2] - 0.065)], 0.0045, "TN_Rope", seg=3, r_end=0.007, lod_max=0)
    elif kind == "Vetements":
        for x in (-0.75, 0.75):
            mb.beam((x, -0.28, 0.02), (x, 0.28, 0.02), 0.03, 0.03, G)
            mb.tube((x, 0, 0), (x, 0, 1.5), 0.016, G, step=0.6)
        mb.tube((-0.75, 0, 1.5), (0.75, 0, 1.5), 0.014, G, step=0.8)
        T = ("TN_Fabric_White", "TN_Fabric_Sky", "TN_Fabric_Red", "TN_Fabric_Stripes", "TN_Fabric_Black", "TN_Fabric_Pink", "TN_Fabric_Beige", "TN_Fabric_Green")
        for i in range(13):
            with mb.at(-0.66 + i * 0.11, 0, 0, rz=r.uniform(-9, 9)):
                k = r.choice(("chemise", "chemise", "robe"))
                mar.habit(mb, r.uniform(0.62, 0.74) if k == "chemise" else r.uniform(0.95, 1.10), T[i % 8] if i < 8 else r.choice(T), r, k)
    elif kind == "Bouees":                                                     # jouets de plage gonflables
        mb.tube((0, 0, 0), (0, 0, 2.1), 0.02, G, step=0.6)
        mb.lathe([(0.25, 0), (0.25, 0.03), (0.03, 0.05)], D, seg=12)
        T = ("TN_Plastic_Orange", "TN_Plastic_Blue", "TN_Plastic_Yellow", "TN_Plastic_Red", "TN_Plastic_Green", "TN_Plastic_White")
        z = 0.10
        for i in range(9):                                                        # bouées enfilées sur le mât, posées l'une sur l'autre, un peu de travers
            R = (0.26, 0.24, 0.26, 0.22, 0.24, 0.20, 0.22, 0.20, 0.18)[i]
            with mb.at(r.uniform(-0.05, 0.05), r.uniform(-0.05, 0.05), z, rx=r.uniform(-5, 5), ry=r.uniform(-5, 5)):
                mb.sweep([(R * math.cos(2 * PI * k / 24), R * math.sin(2 * PI * k / 24), 0) for k in range(24)], 0.058, T[i % 6], seg=10, closed=True)
                mb.cyl((R + 0.050, 0, 0), (R + 0.066, 0, 0.004), 0.007, "TN_Plastic_White", seg=8, lod_max=0)      # valve
            z += 0.108
        mb.tube((-0.27, 0, 2.02), (0.27, 0, 2.02), 0.010, G, step=0.3)                # traverse : deux bouées et un ballon pendus à des ficelles
        for x, R, m in ((-0.22, 0.17, "TN_Plastic_Orange"), (0.22, 0.15, "TN_Plastic_Green")):
            mb.sweep([(x, 0, 2.02), (x, 0, 1.90)], 0.003, "TN_Rope", seg=4)
            with mb.at(x, 0, 1.90 - R - 0.045, rz=r.uniform(50, 70)):
                mb.sweep([(R * math.cos(2 * PI * k / 24), 0, R * math.sin(2 * PI * k / 24)) for k in range(24)], 0.048, m, seg=10, closed=True)
        mb.sweep([(0, -0.03, 2.02), (0, -0.05, 1.45)], 0.003, "TN_Rope", seg=4)
        for k, m in ((1, "TN_Plastic_Yellow"), (-1, "TN_Plastic_Blue")):
            mb.dome((0, -0.14, 1.33), 0.12, m, normal=(0, 0, k), h=0.12, seg=16, steps=5)
    elif kind == "Paniers":
        for i in range(7):
            with mb.at((i % 3 - 1) * 0.40, (i // 3) * 0.36 - 0.3, 0 if i < 6 else 0.0):
                q, h = 0.15 + 0.03 * (i % 3), 0.24 + 0.06 * (i % 2)
                if i % 3 == 1:
                    with mb.at(0, 0, 0, rz=r.uniform(-20, 20)):
                        mb.scan("TN_Scan_panier", (0.40, 0.30, 0.14))
                        if i > 2:
                            with mb.at(0.01, 0, 0.055, rz=4):
                                mb.scan("TN_Scan_panier", (0.39, 0.29, 0.14), fin=1)
                elif i % 3 == 2:
                    with mb.at(0, 0, 0, rz=r.uniform(-40, 40)):
                        mb.scan("TN_Scan_panier_b", (0.29, 0.30, 0.27))
                else:                                                             # couffin à anses
                    mb.lathe([(q * 0.72, 0), (q * 0.90, h * 0.22), (q, h * 0.55), (q * 1.06, h), (q * 1.02, h + 0.008), (q * 0.97, h), (q * 0.88, h * 0.4), (q * 0.6, 0.03), (0.0, 0.03)], "TN_Wicker", seg=16, cap1=False)
                    for s in (-1, 1):
                        mb.sweep([(-q * 0.55, s * q * 0.80, h * 0.86), (-q * 0.42, s * q * 0.72, h + 0.13), (q * 0.42, s * q * 0.72, h + 0.13), (q * 0.55, s * q * 0.80, h * 0.86)], 0.010, "TN_Rope", seg=5)
    elif kind == "Journaux":
        for x in (-0.5, 0.5):
            mb.beam((x, -0.2, 0), (x, 0.12, 1.5), 0.03, 0.03, D)
        for k in range(4):
            z = 0.3 + k * 0.32
            y = -0.2 + 0.32 * z / 1.5
            mb.box((-0.5, y - 0.07, z), (0.5, y, z + 0.015), D)
            for i in range(3):
                with mb.at(-0.33 + i * 0.33 + r.uniform(-0.01, 0.01), y - 0.035, z + 0.015, rx=-12, ry=r.uniform(-1.5, 1.5)):
                    mar.journal(mb, 0, 0, 0, (i + 2 * k + k // 2) % 4, r)
        for i in range(3):
            mar.journal(mb, -0.32 + i * 0.32, -0.095, 0.0, (i * 3 + 1) % 4, r, pile=True)


def charrette(mb, kind):
    """Charrette de vendeur ambulant : figues de Barbarie, maïs, glaces à l'eau."""
    m = "TN_Wood_Sky" if kind != "Mais" else "TN_Wood_Green"
    mb.box((-0.75, -0.42, 0.62), (0.75, 0.42, 0.68), m)
    for a, b in (((-0.75, -0.42), (0.75, -0.39)), ((-0.75, 0.39), (0.75, 0.42)), ((-0.75, -0.39), (-0.72, 0.39)), ((0.72, -0.39), (0.75, 0.39))):
        mb.box((a[0], a[1], 0.68), (b[0], b[1], 0.86), m)
    for s in (-1, 1):
        with mb.at(0.15, s * 0.50, 0.38):
            mb.sweep([(0.36 * math.cos(2 * PI * i / 40), 0, 0.36 * math.sin(2 * PI * i / 40)) for i in range(40)], 0.022, "TN_Rubber", seg=6, closed=True)
            mb.sweep([(0.334 * math.cos(2 * PI * i / 40), 0, 0.334 * math.sin(2 * PI * i / 40)) for i in range(40)], 0.009, G, seg=4, closed=True)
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
        mar.tas(mb, r, -0.715, -0.385, 0.715, 0.385, 0.80, "Fig", 0.13, 11, 6, 44, 1)
    elif kind == "Mais":
        mb.box((-0.65, -0.33, 0.70), (0.10, 0.33, 0.84), D)
        mb.box((-0.62, -0.30, 0.822), (0.07, 0.30, 0.826), "TN_Charbon")
        for i in range(15):                                                      # grille
            mb.rod((-0.62, -0.28 + i * 0.04, 0.848), (0.07, -0.28 + i * 0.04, 0.848), 0.006, 0.006, "TN_Metal_Dark")
        for i in range(12):
            y = -0.235 + (i % 6) * 0.094
            x = -0.50 + (i // 6) * 0.30
            with mb.at(x, y, 0.876, rz=r.uniform(-9, 9), ry=90, rx=0):
                mb.lathe([(0.008, 0.0), (0.021, 0.012), (0.025, 0.06), (0.024, 0.13), (0.017, 0.185), (0.005, 0.21)], "TN_Mais_Grille" if i % 3 else "TN_Mais", seg=8)
        for i in range(5):                                                       # épis crus, encore dans leurs feuilles
            with mb.at(0.22 + 0.10 * i, -0.18 + 0.05 * (i % 2), 0.705 + 0.02 * (i % 2), rz=80 + r.uniform(-9, 9), ry=90):
                mb.lathe([(0.010, 0.0), (0.028, 0.03), (0.031, 0.10), (0.020, 0.20), (0.004, 0.27)], "TN_Leaf_Core", seg=8)
    else:
        for x, q in ((-0.45, "TN_Food_Yellow"), (0.0, "TN_Food_Green"), (0.45, "TN_Food_Red")):
            mb.cyl((x, 0, 0.68), (x, 0, 1.02), 0.18, G, seg=16)
            mb.lathe([(0.185, 1.02), (0.10, 1.06), (0.03, 1.07), (0.03, 1.12), (0.0, 1.12)], G, seg=14)
    for x in (-0.68, 0.68):
        for y in (-0.36, 0.36):
            mb.rod((x, y, 0.86), (x, y, 2.0), 0.025, 0.025, "TN_Wood")
    toile(mb, -0.85, 0.85, [(0.5, 1.95), (0.18, 2.12), (-0.18, 2.12), (-0.5, 1.95)], "TN_Fabric_Stripes", creux=0.02, lambrequin=0.14, feston=6, tenue=True)


def meuble(mb, kind):
    r = rnd_de(kind)
    if kind == "Frigo":                                                        # vitrine à boissons, porte de verre
        cadre(mb, -0.33, 0.12, 0.33, 1.95, -0.32, 0.30, 0.04, "TN_Metal_Red")
        mb.box((-0.33, -0.32, 0), (0.33, 0.30, 0.12), "TN_Plastic_Black")
        mb.box((-0.29, 0.26, 0.16), (0.29, 0.30, 1.91), "TN_Frigo_Fond")
        for s in (-1, 1):                                                       # parois claires et tubes debout de chaque côté de la porte
            mb.box((min(s * 0.286, s * 0.290), -0.28, 0.16), (max(s * 0.286, s * 0.290), 0.26, 1.66), "TN_Frigo_Fond")
            mb.box((min(s * 0.262, s * 0.284), -0.312, 0.18), (max(s * 0.262, s * 0.284), -0.296, 1.64), "TN_Neon")
        mb.box((-0.29, -0.325, 0.16), (0.29, -0.318, 1.66), "TN_Glass")
        mb.box((-0.33, -0.33, 1.70), (0.33, -0.32, 1.93), "TN_Light_Emissive")
        mb.box((0.24, -0.36, 0.8), (0.27, -0.325, 1.2), "TN_Plastic_Black")
        for k in range(4):
            z = 0.20 + k * 0.36
            mb.box((-0.29, -0.28, z), (0.29, 0.26, z + 0.01), G)
            for i in range(7):
                with mb.at(-0.24 + i * 0.08, -0.22, z + 0.01):
                    m = ("TN_Plastic_Red", "TN_Food_Orange", "TN_Plastic_Green", "TN_Food_Yellow")[(k + i // 3) % 4]
                    if k == 3:                                                    # rang de canettes
                        for dz in (0.0, 0.118):
                            mb.lathe([(0.026, dz), (0.032, dz + 0.007), (0.032, dz + 0.106), (0.027, dz + 0.114), (0.0, dz + 0.112)], m, seg=12)
                    else:
                        mb.lathe([(0.030, 0), (0.033, 0.008), (0.033, 0.055), (0.031, 0.075), (0.033, 0.100), (0.033, 0.150), (0.024, 0.190), (0.013, 0.222), (0.013, 0.236)], m, seg=12)
                        mb.lathe([(0.0336, 0.082), (0.0336, 0.142)], "TN_Plastic_White", seg=12, cap0=False, cap1=False, lod_max=0)
                        mb.cyl((0, 0, 0.234), (0, 0, 0.250), 0.0145, "TN_Plastic_White" if m != "TN_Food_Yellow" else "TN_Plastic_Blue", seg=10)
    elif kind == "Congelateur":
        mb.rbox((-0.65, -0.33, 0.08), (0.65, 0.33, 0.82), "TN_Plastic_White", r=0.04, seg=2)
        mb.box((-0.58, -0.26, 0.055), (0.58, 0.26, 0.09), "TN_Plastic_Black")
        mb.box((-0.652, -0.334, 0.66), (0.652, -0.330, 0.72), "TN_Plastic_Blue")
        for i in range(9):                                                       # ouïes du moteur
            mb.box((0.36, -0.336, 0.14 + i * 0.018), (0.58, -0.330, 0.148 + i * 0.018), "TN_Plastic_Black")
        for i, (m, q) in enumerate((("TN_Fabric_Pink", 0.030), ("TN_Croute", 0.026), ("TN_Food_Orange", 0.030), ("TN_Fabric_White", 0.026))):      # décor : cornets et boules découpés, collés sur la cuve
            x, z = -0.50 + i * 0.20, 0.36
            mb.slab([(x, z), (x + 0.038, z + 0.13), (x - 0.038, z + 0.13)], -0.3325, -0.330, "TN_Croute")
            for dx, dz in ((-0.024, 0.145), (0.024, 0.145), (0.0, 0.182)):
                mb.cyl((x + dx, -0.334 + 0.0006 * (dz > 0.15), z + dz), (x + dx, -0.330, z + dz), 0.034, m, seg=14)
        for sx in (-0.55, 0.55):
            for sy in (-0.22, 0.22):
                mb.cyl((sx - 0.015, sy, 0.03), (sx + 0.015, sy, 0.03), 0.03, "TN_Rubber", seg=8)
        mb.box((-0.61, -0.29, 0.56), (0.61, 0.29, 0.60), "TN_Dirt_Ice")
        for i in range(12):                                                        # rangées de pots, d'esquimaux et de cornets, vues à travers les vitres
            for k in range(5):
                x, y = -0.555 + i * 0.101, -0.235 + k * 0.115
                m = ("TN_Plastic_Red", "TN_Fabric_Pink", "TN_Plastic_Yellow", "TN_Plastic_Blue", "TN_Plastic_Green", "TN_Plastic_White")[(i // 2 + k // 2) % 6]
                if (i // 4 + k // 3) % 2:
                    mb.cyl((x, y, 0.60), (x, y, 0.665 + r.uniform(0, 0.012)), 0.040, m, seg=10, lod_max=1)
                    mb.cyl((x, y, 0.668), (x, y, 0.684), 0.043, "TN_Plastic_White", seg=10, lod_max=0)
                else:
                    with mb.at(x, y, 0.60, rz=r.uniform(-14, 14)):
                        mb.box((-0.028, -0.048, 0), (0.028, 0.048, 0.055 + r.uniform(0, 0.02)), m, lod_max=1)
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
        mb.box((-0.73, 0.304, 0.57), (0.73, 0.311, 1.24), "TN_Frigo_Fond")
        mb.box((-0.72, -0.075, 1.226), (0.72, -0.050, 1.246), "TN_Neon")        # tube sous le marbre
        mb.box((-0.75, -0.12, 1.25), (0.75, 0.35, 1.29), "TN_Marble_White")
        q = [(-0.75, -0.35, 0.55), (0.75, -0.35, 0.55), (0.75, -0.12, 1.25), (-0.75, -0.12, 1.25)]
        brut(mb, q + [(x, y + 0.006, z) for x, y, z in q], [(0, 1, 2, 3), (7, 6, 5, 4), (1, 0, 4, 5), (2, 1, 5, 6), (3, 2, 6, 7), (0, 3, 7, 4)], "TN_Glass")
        for k, z in enumerate((0.58, 0.88)):
            mb.box((-0.73, -0.22 + k * 0.08, z), (0.73, 0.30, z + 0.012), G)
            for i in range(9):
                m = ("TN_Croute", "TN_Epice_Curcuma", "TN_Croute", "TN_Epice_Menthe", "TN_Epice_Sel")[(i + k) % 5]
                if (i + k) % 3 == 0:                                             # petits pains dorés
                    for j in range(3):
                        mar.pain_rond(mb, -0.625 + i * 0.152, -0.09 + k * 0.06 + j * 0.135, z + 0.012 + j * 0.05, 0.115, r)
                    continue
                mb.box((-0.695 + i * 0.152, -0.17 + k * 0.06, z + 0.012), (-0.555 + i * 0.152, 0.24 + k * 0.03, z + 0.018), "TN_Metal_Galva")
                for j in range(3):
                    for a in range(2):
                        x, y = -0.659 + i * 0.152 + a * 0.068, -0.100 + k * 0.06 + j * 0.125 + r.uniform(-0.004, 0.004)
                        z1 = z + 0.018
                        if (i + k) % 3 == 1:                                      # baklawa : losange feuilleté, pistache au milieu
                            for q, (h0, h1, m_) in enumerate(((0, 0.012, "TN_Croute"), (0.012, 0.020, "TN_Epice_Menthe"), (0.020, 0.032, "TN_Croute"))):
                                e_ = 0.002 if q == 1 else 0.0
                                mb.prism([(x - 0.030 + e_, y), (x, y - 0.050 + e_), (x + 0.030 - e_, y), (x, y + 0.050 - e_)], z1 + h0, z1 + h1, m_, plane="XY")
                            mb.dome((x, y, z1 + 0.032), 0.009, "TN_Epice_Menthe", h=0.008, seg=7, steps=2, lod_max=0)
                        else:                                                     # tartelette : pâte cannelée, crème, fruit
                            with mb.at(x, y, z1):
                                mb.lathe([(0.022, 0.0), (0.031, 0.020), (0.028, 0.021), (0.0, 0.017)], "TN_Croute", seg=14, cap1=False)
                                mb.lathe([(0.026, 0.019), (0.022, 0.029), (0.012, 0.034), (0.010, 0.040), (0.0, 0.046)], m if m != "TN_Croute" else "TN_Epice_Sel", seg=12, cap0=False, cap1=False)
                                mb.dome((0, 0, 0.043), 0.009, "TN_Food_Red" if j % 2 else "TN_Food_Orange", h=0.010, seg=8, steps=2, lod_max=0)
    elif kind == "Rayonnage":
        for x in (-0.6, 0.6):                                                    # montants percés en cornière
            for y in (-0.18, 0.15):
                mb.box((x - 0.02, y, 0), (x + 0.02, y + 0.03, 2.0), "TN_Metal_Grey")
        for a, b in ((0.1, 0.9), (0.9, 1.7)):
            mb.beam((-0.6, 0.175, a), (0.6, 0.175, b), 0.004, 0.025, "TN_Metal_Grey")
        for k in range(5):
            z = 0.1 + k * 0.4
            mb.box((-0.58, -0.18, z), (0.58, 0.18, z + 0.02), "TN_Metal_Grey")
            x, e = -0.56, z + 0.02
            while x < 0.44:                                                      # chaque produit est rangé par petits groupes, avec des manques
                p, n = r.randrange(16), r.randint(1, 3)
                if (k + int(x * 9)) % 3 == 0 or k == 3:                           # conserves, sur deux étages
                    q = 0.037
                    for i in range(n + 1):
                        if x + 2 * q > 0.56:
                            break
                        mar.conserve(mb, x + q, -0.12 + r.uniform(-0.008, 0.008), e, q, 0.11, p, r.uniform(-25, 25))
                        if r.random() < 0.55:
                            mar.conserve(mb, x + q, -0.12, e + 0.11, q, 0.11, p, r.uniform(-25, 25))
                        x += 2 * q + 0.004
                else:
                    w, h, d = r.uniform(0.09, 0.15), r.uniform(0.17, 0.30), r.uniform(0.05, 0.12)
                    for i in range(n):
                        if x + w > 0.57:
                            break
                        mar.boite(mb, x + w / 2, -0.10 + r.uniform(-0.01, 0.01), e, w, d, h, p, r.uniform(-4, 4))
                        x += w + 0.005
                x += r.uniform(0.006, 0.05)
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
                            mb.lathe([(0.036, 0.0), (0.042, 0.006), (0.042, 0.07), (0.039, 0.078), (0.042, 0.086), (0.042, 0.205), (0.030, 0.245), (0.014, 0.27), (0.014, 0.285)], "TN_Glass_Edge", seg=10)
                            mb.lathe([(0.0425, 0.095), (0.0425, 0.165)], "TN_Plastic_Blue", seg=10, cap0=False, cap1=False)
                            mb.cyl((0, 0, 0.285), (0, 0, 0.305), 0.017, "TN_Plastic_Blue", seg=6)
                q = [(x0 + 0.004, -0.050), (x0 + 0.050, -0.096), (x0 + 0.230, -0.096), (x0 + 0.276, -0.050), (x0 + 0.276, 0.040), (x0 + 0.230, 0.086), (x0 + 0.050, 0.086), (x0 + 0.004, 0.040)]
                mb.sweep([(a, b, k * 0.31 + 0.20) for a, b in q], 0.002, "TN_Plastic_White", seg=4, closed=True)      # liens du pack et poignée
                mb.sweep([(a, b, k * 0.31 + 0.05) for a, b in q], 0.002, "TN_Plastic_White", seg=4, closed=True)
                mb.grid([[(x0 + 0.05 + 0.18 * i / 6, y, k * 0.31 + 0.30 + 0.03 * math.sin(PI * i / 6)) for i in range(7)] for y in (-0.015, 0.010)], "TN_Plastic_White", thick=0.002)
    elif kind == "Balance":
        mb.rbox((-0.15, -0.17, 0.008), (0.15, 0.17, 0.10), "TN_Plastic_White", r=0.018, seg=3)
        for x in (-0.11, 0.11):
            for y in (-0.13, 0.13):
                mb.cyl((x, y, 0.0), (x, y, 0.010), 0.014, "TN_Rubber", seg=10)
        mb.cyl((0, 0, 0.10), (0, 0, 0.12), 0.03, G, seg=14)
        mb.rbox((-0.17, -0.11, 0.12), (0.17, 0.15, 0.126), G, r=0.02, seg=3)      # plateau d'inox à bord relevé
        mb.sweep([(-0.165, -0.105, 0.129), (0.165, -0.105, 0.129), (0.165, 0.145, 0.129), (-0.165, 0.145, 0.129)], 0.005, G, seg=6, closed=True)
        mb.rbox((-0.135, -0.1735, 0.050), (0.020, -0.169, 0.090), "TN_Plastic_Black", r=0.004)      # afficheurs : chiffres lumineux
        S = {"0": "abcdef", "1": "bc", "2": "abged", "4": "fgbc", "5": "afgcd", "7": "abc", "8": "abcdefg"}
        P7 = dict(a=(0, 1, 1, 1), b=(1, 1, 1, .5), c=(1, .5, 1, 0), d=(0, 0, 1, 0), e=(0, .5, 0, 0), f=(0, 1, 0, .5), g=(0, .5, 1, .5))
        for k, c in enumerate("1240850"):
            x = -0.128 + k * 0.0205
            for s in S[c]:
                u0, v0, u1, v1 = P7[s]
                mb.box((x + min(u0, u1) * 0.010, -0.1742, 0.058 + min(v0, v1) * 0.022), (x + max(u0, u1) * 0.010 + 0.0022, -0.1734, 0.058 + max(v0, v1) * 0.022 + 0.0022), "TN_Plastic_Red", lod_max=0)
        for i in range(5):                                                         # touches
            for k in range(3):
                mb.box((0.034 + i * 0.021, -0.1745, 0.030 + k * 0.021), (0.050 + i * 0.021, -0.169, 0.046 + k * 0.021), "TN_Plastic_Red" if (i, k) == (4, 0) else "TN_Plastic_Blue" if i == 4 else "TN_Metal_Grey", lod_max=1)
    elif kind == "Cage":                                                       # cage à oiseaux bleue et blanche en fil de fer
        a, n = 0.15, 11
        for z in (0.02, 0.13, 0.24):
            mb.sweep([(-a, -a, z), (a, -a, z), (a, a, z), (-a, a, z)], 0.0032, "TN_Paint_White", seg=4, closed=True)
        for i in range(n):
            u = -a + 2 * a * i / n
            for p in ((u, -a), (a, u), (-u, a), (-a, -u)):
                mb.rod((p[0], p[1], 0.015), (p[0], p[1], 0.24), 0.0024, 0.0024, "TN_Paint_White")
                if i % 2 == 0:                                                   # le toit : chaque fil se courbe et rejoint le même noyau
                    mb.sweep([(p[0] * k, p[1] * k, z) for k, z in ((1.0, 0.24), (0.90, 0.305), (0.62, 0.365), (0.30, 0.400), (0.05, 0.415))], 0.0016, "TN_Paint_Blue", seg=4)
        mb.sweep([(-a * 0.62, -a * 0.62, 0.365), (a * 0.62, -a * 0.62, 0.365), (a * 0.62, a * 0.62, 0.365), (-a * 0.62, a * 0.62, 0.365)], 0.0022, "TN_Paint_Blue", seg=4, closed=True)
        mb.dome((0, 0, 0.410), 0.014, "TN_Paint_Blue", h=0.014, seg=10, steps=2)
        for x0, y0, x1, y1 in ((-a, -a, a, -a + 0.008), (-a, a - 0.008, a, a), (-a, -a, -a + 0.008, a), (a - 0.008, -a, a, a)):
            mb.box((x0, y0, 0.0), (x1, y1, 0.035), "TN_Wood_Sky")
        mb.box((-a, -a, 0), (a, a, 0.008), "TN_Wood_Sky")
        mb.cyl((-a, 0, 0.12), (a, 0, 0.12), 0.005, "TN_Wood", seg=8)
        mb.lathe([(0.018, 0.015), (0.022, 0.040), (0.020, 0.040), (0.016, 0.018)], "TN_Ceramic_White", seg=12, cap1=False)      # mangeoire
        mb.sweep([(0.03 * math.cos(2 * PI * k / 18), 0, 0.45 + 0.03 * math.sin(2 * PI * k / 18)) for k in range(18)], 0.0035, G, seg=6, closed=True)

def build(kit):
    t = Atelier(kit, "Terrace", etages="rdc", placement="terrace", poids=2.0)
    for k, en, col in (("Plastique", "Plastic", teintes("TN_Scan_chaise", "TN_Scan_chaise_Bleu", "TN_Scan_chaise_Vert", "TN_Scan_chaise_Rouge")), ("Paille", "Straw", teintes("TN_Wood_Sky", "TN_Wood_Brown", "TN_Wood_Green", "TN_Wood_White")),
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
    c("Crate_Fruit", lambda mb: caisse(mb, "Orange"), ["crate", "fruit", "ecrasable"], couleurs=teintes("TN_Tas_Orange", "TN_Tas_Tomate", "TN_Tas_Citron", "TN_Tas_Piment", "TN_Tas_Pomme", "TN_Tas_Oignon"))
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
