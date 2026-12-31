"""Port de pêche et plage de La Goulette : barques, filets, gargoulettes à poulpes, quais, bouées.

Pivot : au sol (ou à la flottaison pour ce qui flotte), au centre. Aucune immatriculation, aucun nom de bateau.
"""
import math

from mathutils import Vector

from .aides import brut, cercle, fer, rnd_de, toile
from . import g_refaits as ref
from .neuf import Atelier, ancre, teintes

PI = math.pi
D, G, B = "TN_Metal_Dark", "TN_Metal_Galva", "TN_Wood_Planks"


def coque(mb, L, W, H, ext="TN_Paint_White", bas="TN_Paint_Blue", lisse="TN_Paint_Blue", inte="TN_Wood_Planks", arriere=0.62, relev=0.35, n=12):
    """Coque de barque : étrave à gauche (-X), tableau à droite ; bande peinte sous la flottaison."""
    def section(t, k=1.0):
        # t : 0 étrave, 1 tableau ; largeur, hauteur du plat-bord, hauteur de quille
        w = W / 2 * (math.sin(PI * min(1.0, 0.02 + t * 0.62)) ** 0.75 if t < 0.8 else 1.0)
        w *= 1 - (1 - arriere) * max(0.0, (t - 0.55) / 0.45) ** 2
        zb = H + relev * (1 - t) ** 2.4 + 0.06 * t ** 3
        zq = 0.06 * (1 - t) ** 6 * 6
        out = []
        for i in range(9):
            a = -1 + 2 * i / 8                                                  # -1 bâbord, 0 quille, 1 tribord
            y = w * k * (abs(a) ** 0.55) * (1 if a > 0 else -1)
            z = zq + (zb - zq) * abs(a) ** 2.1
            out.append((y, z))
        return out
    xs = [-L / 2 + L * i / n for i in range(n + 1)]
    S = [section(i / n) for i in range(n + 1)]
    def nappe(j0, j1, mat, ech=1.0, dz=0.0):
        rows = [[(x, S[i][j][0] * ech, S[i][j][1] + dz) for i, x in enumerate(xs)] for j in range(j0, j1 + 1)]
        mb.grid(rows, mat, thick=0.0)
    for j0, j1, m in ((0, 1, ext), (1, 4, bas), (4, 7, bas), (7, 8, ext)):
        nappe(j0, j1, m)
    si = [[(x, S[i][j][0] * 0.955, S[i][j][1] + (0.035 if 0 < j < 8 else 0.0)) for i, x in enumerate(xs)] for j in range(9)]
    mb.grid(si[::-1], inte, thick=0.0)
    for c in (0, 8):                                                            # plat-bord
        mb.sweep([(x, S[i][c][0], S[i][c][1] + 0.01) for i, x in enumerate(xs)], 0.032, lisse, seg=6)
    t = [(xs[-1], y, z) for y, z in S[-1]]                                       # tableau arrière
    brut(mb, t + [(x - 0.04, y * 0.98, z) for x, y, z in t], [tuple(range(9)), tuple(range(17, 8, -1))] + [(i, i + 9, (i + 1) % 9 + 9, (i + 1) % 9) for i in range(9)], ext)
    mb.sweep([(-L / 2 - 0.02, 0, H + relev + 0.10), (-L / 2 - 0.01, 0, H * 0.7), (-L / 2 + 0.05, 0, 0.30), (-L / 2 + L * 0.16, 0, 0.03), (0, 0, -0.03), (L / 2, 0, -0.01)], 0.035, bas, seg=6)
    return xs, S


def barque(mb, L=5.2, W=1.9, H=0.78, moteur=True, cabine=False):
    xs, S = coque(mb, L, W, H)
    k = L / 5.2
    n = len(xs) - 1
    for t in (0.32, 0.56, 0.80):                                                # bancs
        i = round(t * n)
        w = abs(S[i][0][0]) * 0.82
        mb.box((xs[i] - 0.13, -w, H * 0.62), (xs[i] + 0.13, w, H * 0.62 + 0.04), "TN_Wood_Sky")
    i = round(0.12 * n)
    mb.prism([(xs[0] + 0.10, 0.0), (xs[i + 2], -abs(S[i + 2][0][0]) * 0.93), (xs[i + 2], abs(S[i + 2][0][0]) * 0.93)], S[i + 2][0][1] - 0.09, S[i + 2][0][1] - 0.05, "TN_Wood_Sky", plane="XY")
    mb.box((xs[3], -0.20, 0.17), (xs[-1] - 0.15, 0.20, 0.20), B)                # plancher
    for s in (-1, 1):                                                           # tolets et rames
        x = xs[round(0.5 * n)]
        w = abs(S[round(0.5 * n)][0][0])
        mb.cyl((x, s * w, H), (x, s * w, H + 0.12), 0.012, G, seg=6)
        mb.sweep([(x - 1.0 * k, s * w * 0.30, H * 0.72), (x + 0.9 * k, s * w * 0.46, H * 0.75)], 0.022, "TN_Wood_Raw", seg=6)
        mb.box((x + 0.85 * k, s * w * 0.46 - 0.07, H * 0.75 - 0.01), (x + 1.35 * k, s * w * 0.46 + 0.07, H * 0.75 + 0.012), "TN_Wood_Raw")
    if moteur:
        with mb.at(L / 2 + 0.02, 0, H - 0.02):
            mb.rbox((-0.02, -0.13, 0.10), (0.34, 0.13, 0.46), "TN_Plastic_Black", r=0.06, seg=2)
            mb.box((0.06, -0.06, -0.62), (0.20, 0.06, 0.12), D)
            mb.cyl((0.02, 0, -0.60), (0.30, 0, -0.60), 0.05, D, seg=8)
            mb.box((-0.08, -0.09, -0.12), (0.04, 0.09, 0.10), G)
            mb.sweep([(0.0, 0, 0.28), (-0.35, 0.02, 0.34)], 0.018, "TN_Plastic_Black", seg=6)
    if cabine:                                                                  # petite timonerie de chalutier côtier
        z0 = H * 0.55
        mb.box((0.35, -0.55, z0), (1.65, 0.55, z0 + 0.95), "TN_Paint_White")
        for a, b in (((0.35, -0.55), (0.42, -0.48)), ((0.35, 0.48), (0.42, 0.55)), ((1.58, -0.55), (1.65, -0.48)), ((1.58, 0.48), (1.65, 0.55))):
            mb.box((a[0], a[1], z0 + 0.95), (b[0], b[1], z0 + 1.6), "TN_Paint_White")
        mb.box((0.37, -0.48, z0 + 0.95), (0.38, 0.48, z0 + 1.6), "TN_Glass")
        for y in (-0.54, 0.53):
            mb.box((0.42, y, z0 + 0.95), (1.58, y + 0.01, z0 + 1.6), "TN_Glass")
        mb.box((0.20, -0.65, z0 + 1.6), (1.75, 0.65, z0 + 1.68), "TN_Paint_Blue")
        mb.tube((1.2, 0, z0 + 1.68), (1.2, 0, z0 + 3.4), 0.03, "TN_Metal_White", step=0.8)
        for s in (-1, 1):
            mb.tube((1.2, 0, z0 + 3.3), (xs[-2], s * 0.6, H), 0.004, G, seg=4, step=2)
        mb.tube((1.2, 0, z0 + 3.3), (xs[1], 0, H + 0.4), 0.004, G, seg=4, step=2)
        mb.cyl((1.2, -0.04, z0 + 2.6), (1.2, 0.04, z0 + 2.6), 0.07, "TN_Plastic_Orange", seg=10)
    return [ancre("Amarre", "rope", (-L / 2 + 0.15, 0, H + 0.25))]


def barque_retournee(mb):
    with mb.at(0, 0, 0.95, rx=180):
        coque(mb, 4.2, 1.5, 0.6, "TN_Paint_White", "TN_Paint_Red", "TN_Paint_Red")


def voilier(mb):
    """Barque à voile latine repliée sur l'antenne."""
    barque(mb, 5.8, 2.0, 0.8, moteur=False)
    mb.sweep([(-0.6, 0, 0.2), (-0.7, 0, 3.6)], 0.055, "TN_Wood_Raw", seg=8, r_end=0.04)
    mb.sweep([(-3.1, 0.06, 1.5), (-0.7, 0.06, 3.3), (2.6, 0.06, 4.6)], 0.035, "TN_Wood_Raw", seg=6, r_end=0.02)
    pts = [(-2.9 + 5.3 * i / 10, 0.10, 1.62 + 2.85 * (i / 10) ** 0.92 - 0.02) for i in range(11)]
    mb.sweep(pts, 0.085, "TN_Fabric_Linen", seg=8, r_end=0.03)
    for i in range(1, 10, 2):
        x, y, z = pts[i]
        mb.sweep([(x - 0.02, y + 0.10 * math.cos(a), z + 0.10 * math.sin(a)) for a in [2 * PI * k / 8 for k in range(8)]], 0.008, "TN_Rope", seg=4, closed=True)


def filet(mb, kind):
    if kind == "Tas":                                                          # filet en tas, flotteurs
        ref.filet_tas(mb)
    elif kind == "Pendu":                                                      # filet qui sèche sur perches
        ref.filet_pendu(mb)
    else:                                                                       # nasse grillagée
        for z in (0.02, 0.34):
            mb.sweep([(-0.4, -0.25, z), (0.4, -0.25, z), (0.4, 0.25, z), (-0.4, 0.25, z)], 0.010, G, seg=5, closed=True)
        for x, y in ((-0.4, -0.25), (0.4, -0.25), (0.4, 0.25), (-0.4, 0.25)):
            mb.rod((x, y, 0.02), (x, y, 0.34), 0.012, 0.012, G)
        for a, b in (((-0.4, -0.25), (0.4, -0.25)), ((0.4, -0.25), (0.4, 0.25)), ((0.4, 0.25), (-0.4, 0.25)), ((-0.4, 0.25), (-0.4, -0.25))):
            mb.quads([((a[0], a[1], 0.02), (b[0], b[1], 0.02), (b[0], b[1], 0.34), (a[0], a[1], 0.34))], "TN_Net")
        mb.quads([((-0.4, -0.25, 0.34), (0.4, -0.25, 0.34), (0.4, 0.25, 0.34), (-0.4, 0.25, 0.34))], "TN_Net")


def gargoulettes(mb):
    """Jarres de terre à poulpes, enfilées sur une corde et empilées (pêche tunisienne)."""
    ref.gargoulettes(mb)


def quai(mb, kind):
    if kind == "Pierre":                                                       # module de quai de 2 m
        mb.box((0, -0.5, -1.6), (2.0, 0, -0.18), "TN_Stone_Rubble")
        for i in range(2):
            mb.box((i * 1.0 + 0.004, -0.58, -0.18), (i * 1.0 + 0.996, 0.12, 0.0), "TN_Stone_Cut")
        return
    if kind == "Ponton":
        for i in range(10):
            mb.box((0.0 + i * 0.2 + 0.005, -0.75, 0.0), (i * 0.2 + 0.19, 0.75, 0.045), B)
        for y in (-0.6, 0.6):
            mb.box((0, y - 0.06, -0.14), (2.0, y + 0.06, 0.0), B)
        for y in (-0.68, 0.68):
            mb.cyl((1.0, y, -2.2), (1.0, y, 0.55), 0.10, B, seg=9)
        return
    if kind == "Bitte":
        ref.bitte(mb)
        return
    if kind == "Echelle":
        for x in (-0.2, 0.2):
            mb.sweep([(x, 0.25, 0.0), (x, 0.05, 0.02), (x, -0.02, -0.10), (x, -0.02, -2.0)], 0.022, G, seg=7)
        for i in range(7):
            mb.cyl((-0.2, -0.02, -0.28 - 0.27 * i), (0.2, -0.02, -0.28 - 0.27 * i), 0.014, G, seg=6)
        return
    if kind == "Pneu":                                                         # pneu de défense sur le quai
        ref.pneu_quai(mb)


def flotte(mb, kind):
    if kind == "Chenal":                                                       # bouée de chenal
        ref.bouee_chenal(mb)
        return [ancre("Feu", "light", (0, 0, 1.58))]
    if kind == "Bouees":                                                       # flotteurs de casier et drapeau
        ref.flotteurs(mb)
        return
    if kind == "Sauvetage":                                                    # poste de bouée de sauvetage
        ref.cale(mb, (0.84, 0.1586, 1.9), ref.poste_sauvetage, bas=(None, -0.1036, 0.0))
        return
    rows, m = [], 10                                                            # kayak de plage à coque ronde
    for i in range(13):
        t = -1 + 2 * i / 12
        w, h, z = 0.36 * max(0.02, 1 - abs(t) ** 2.6) ** 0.7, 0.15 * max(0.08, 1 - abs(t) ** 4), 0.16 + 0.13 * abs(t) ** 3
        rows.append([(1.45 * t, w * math.cos(2 * PI * j / m), z + h * math.sin(2 * PI * j / m)) for j in range(m)] + [(1.45 * t, w, z)])
    mb.grid(rows, "TN_Plastic_Yellow", thick=0.0)
    mb.sweep([(0.42 * math.cos(2 * PI * i / 14) - 0.05, 0.21 * math.sin(2 * PI * i / 14), 0.31) for i in range(14)], 0.018, "TN_Plastic_Black", seg=5, closed=True)
    brut(mb, [(0.42 * math.cos(2 * PI * i / 14) - 0.05, 0.21 * math.sin(2 * PI * i / 14), 0.318) for i in range(14)], [tuple(range(14))], "TN_Plastic_Black")
    mb.sweep([(-0.9, -0.42, 0.33), (0.9, 0.38, 0.35)], 0.014, "TN_Metal_Galva", seg=6)
    for x, y, z in ((-0.9, -0.42, 0.33), (0.9, 0.38, 0.35)):
        mb.box((x - 0.20, y - 0.08, z - 0.012), (x + 0.20, y + 0.08, z + 0.012), "TN_Plastic_Black")


def materiel(mb, kind):
    if kind == "Ancre":
        ref.ancre_port(mb)
    elif kind == "Cordage":
        ref.cordage(mb)
    elif kind == "Caisses":                                                    # caisses de criée empilées
        from .g_boutique import _bac
        r = rnd_de("criee")
        for i, (x, y, z) in enumerate(((-0.32, 0, 0), (0.32, 0, 0), (-0.32, 0, 0.16), (0.32, 0, 0.16), (-0.30, 0, 0.32), (0.32, 0, 0.32), (-0.31, 0, 0.48))):
            with mb.at(x, y, z, rz=r.uniform(-4, 4)):
                _bac(mb, 0.58, 0.38, 0.155, ("TN_Plastic_Blue", "TN_Plastic_White", "TN_Plastic_Green")[i % 3])
                m = ("TN_Plastic_Blue", "TN_Plastic_White", "TN_Plastic_Green")[i % 3]
                for s in (-1, 1):                                               # poignées ajourées, fentes d'égouttage, raidisseurs
                    mb.box((min(s * 0.288, s * 0.2912), -0.055, 0.094), (max(s * 0.288, s * 0.2912), 0.055, 0.122), "TN_Plastic_Black", lod_max=1)
                    for k in range(7):
                        x = -0.24 + k * 0.08
                        mb.box((x - 0.026, min(s * 0.188, s * 0.1912), 0.030), (x + 0.026, max(s * 0.188, s * 0.1912), 0.042), "TN_Plastic_Black", lod_max=0)
                        mb.box((x + 0.036, min(s * 0.190, s * 0.198), 0.004), (x + 0.044, max(s * 0.190, s * 0.198), 0.130), m, lod_max=0)
    elif kind == "Chariot":                                                    # remorque à bateau
        for s in (-1, 1):
            mb.beam((-1.7, s * 0.08, 0.38), (0.4, s * 0.55, 0.38), 0.06, 0.06, G)
            mb.beam((0.4, s * 0.55, 0.38), (1.6, s * 0.55, 0.38), 0.06, 0.06, G)
            mb.cyl((0.6, s * 0.68, 0.28), (0.6, s * 0.84, 0.28), 0.28, "TN_Rubber", seg=16)
            mb.cyl((0.6, s * 0.83, 0.28), (0.6, s * 0.85, 0.28), 0.15, G, seg=12)
        for x in (0.0, 0.8, 1.55):
            mb.beam((x, -0.5, 0.38), (x, 0.5, 0.38), 0.05, 0.05, G)
        for x in (0.1, 1.4):
            for s in (-1, 1):
                mb.beam((x, s * 0.25, 0.40), (x, s * 0.52, 0.62), 0.09, 0.05, "TN_Rubber")
        mb.beam((-1.65, 0, 0.38), (-1.65, 0, 0.02), 0.05, 0.05, G)
        mb.cyl((-1.78, 0, 0.42), (-1.62, 0, 0.42), 0.045, D, seg=8)
    elif kind == "Potence":                                                    # petite grue de quai
        ref.grue_quai(mb)
    elif kind == "Cannes":                                                     # cannes à pêche appuyées, seau
        for x in (-0.40, 0.40):                                                 # râtelier de bois où les cannes sont calées
            mb.beam((x, 0.12, 0.0), (x, -0.30, 0.95), 0.045, 0.035, "TN_Wood_Raw")
            mb.beam((x, -0.42, 0.0), (x, -0.27, 0.90), 0.045, 0.035, "TN_Wood_Raw")
        mb.box((-0.44, -0.315, 0.86), (0.44, -0.265, 0.90), "TN_Wood_Raw")
        mb.box((-0.44, 0.02, 0.10), (0.44, 0.06, 0.15), "TN_Wood_Raw")
        for i, x in enumerate((-0.28, 0.0, 0.26)):
            m = ("TN_Plastic_Black", "TN_Wood_Raw", "TN_Plastic_Blue")[i]
            C = [(x, 0.05, 0.0), (x + 0.018, -0.17, 0.50), (x + 0.042, -0.43, 1.10), (x + 0.070, -0.75, 1.72), (x + 0.10, -1.35, 2.5)]
            mb.sweep(C, 0.013, m, seg=8, r_end=0.0025)
            mb.sweep([(x, 0.05, 0.0), (x + 0.007, -0.04, 0.20)], 0.019, "TN_Rubber" if i != 1 else "TN_Rope", seg=8)      # poignée
            mb.sweep([(x + 0.012, -0.10, 0.345), (x + 0.016, -0.145, 0.445)], 0.018, "TN_Rubber" if i != 1 else "TN_Rope", seg=8)
            with mb.at(x + 0.014, -0.045, 0.40):                                  # moulinet : pied, bâti, bobine et fil, pick-up, manivelle
                mb.beam((0, -0.07, 0.0), (0, 0.0, -0.01), 0.014, 0.008, G)
                mb.cyl((-0.018, 0.012, -0.012), (0.018, 0.012, -0.012), 0.026, D, seg=12)
                with mb.at(0, 0.012, 0.014):
                    mb.lathe([(0.0, 0.0), (0.027, 0.0), (0.027, 0.005), (0.021, 0.008), (0.021, 0.030), (0.027, 0.033), (0.027, 0.038), (0.0, 0.040)], G if i else D, seg=14)
                mb.sweep([(-0.031, 0.012, 0.010), (-0.028, 0.040, 0.034), (0.0, 0.050, 0.040), (0.028, 0.040, 0.034), (0.031, 0.012, 0.010)], 0.0018, G, seg=4, lod_max=0)
                mb.sweep([(0.018, 0.012, -0.012), (0.045, 0.012, -0.012), (0.050, 0.020, -0.050)], 0.0035, G, seg=5, lod_max=1)
                mb.cyl((0.050, 0.020, -0.052), (0.072, 0.020, -0.052), 0.008, "TN_Plastic_Black", seg=8, lod_max=1)
            for a, b, t, q in ((1, 2, 0.35, 0.015), (2, 3, 0.05, 0.012), (2, 3, 0.75, 0.009), (3, 4, 0.40, 0.007), (3, 4, 0.98, 0.005)):      # anneaux et fil
                c = [C[a][k] + (C[b][k] - C[a][k]) * t for k in range(3)]
                mb.sweep([(c[0] + q * math.cos(w), c[1] + 0.012 + q * 0.6 + q * 0.75 * math.sin(w), c[2] + 0.006 + q * 0.6 * math.sin(w)) for w in [2 * PI * k / 8 for k in range(8)]], 0.0012, G, seg=3, closed=True, lod_max=0)
        with mb.at(0.62, 0.0, 0):
            mb.lathe([(0.11, 0), (0.145, 0.28), (0.15, 0.28), (0.135, 0.26), (0.105, 0.02), (0.0, 0.02)], "TN_Plastic_Blue", seg=14, cap1=False)
            mb.sweep([(-0.145, 0, 0.27), (-0.10, 0.02, 0.42), (0.10, 0.02, 0.42), (0.145, 0, 0.27)], 0.005, G, seg=4)


def plage(mb, kind):
    if kind == "Transat":
        for s in (-1, 1):
            mb.beam((-0.55, s * 0.28, 0.02), (0.50, s * 0.28, 0.80), 0.035, 0.035, "TN_Wood_Raw")
            mb.beam((0.45, s * 0.25, 0.02), (-0.45, s * 0.25, 0.50), 0.035, 0.035, "TN_Wood_Raw")
        for x, z in ((0.50, 0.80), (-0.45, 0.50)):
            mb.beam((x, -0.30, z), (x, 0.30, z), 0.035, 0.035, "TN_Wood_Raw")
        rows = [[(x, y, z) for y in (-0.23, -0.08, 0.08, 0.23)] for x, z in ((-0.45, 0.52), (-0.25, 0.32), (0.0, 0.28), (0.25, 0.48), (0.50, 0.82))]
        mb.grid(rows, "TN_Fabric_Stripes", thick=0.006)
    elif kind == "Maitre":                                                     # chaise de maître-nageur
        for x in (-0.42, 0.42):
            mb.beam((x, -0.55, 0), (x * 0.75, -0.28, 1.75), 0.07, 0.07, "TN_Wood_White")
            mb.beam((x, 0.55, 0), (x * 0.75, 0.28, 2.45), 0.07, 0.07, "TN_Wood_White")
        for i in range(5):
            z = 0.30 + i * 0.30
            mb.beam((-0.40, -0.55 + z * 0.154, z), (0.40, -0.55 + z * 0.154, z), 0.05, 0.05, "TN_Wood_White")
        for i in range(4):
            mb.box((-0.36, -0.30 + i * 0.15, 1.72), (0.36, -0.17 + i * 0.15, 1.76), "TN_Wood_White")
        for i in range(3):
            mb.box((-0.34, 0.30, 1.92 + i * 0.17), (0.34, 0.33, 2.05 + i * 0.17), "TN_Wood_Red")
        for x in (-0.34, 0.34):
            mb.beam((x, -0.30, 2.02), (x, 0.32, 2.02), 0.06, 0.04, "TN_Wood_White")
    elif kind == "Cabine":                                                     # cabine de bain rayée bleu et blanc
        for i in range(12):
            m = "TN_Wood_Sky" if i % 2 else "TN_Wood_White"
            x = -0.6 + i * 0.1
            if not 3 <= i <= 8:
                mb.box((x, -0.60, 0.12), (x + 0.1, -0.57, 2.1), m)
            else:
                mb.box((x, -0.60, 1.95), (x + 0.1, -0.57, 2.1), m)
                mb.box((x + 0.004, -0.59, 0.14), (x + 0.096, -0.565, 1.93), m)
            mb.box((x, 0.57, 0.12), (x + 0.1, 0.60, 2.1), m)
            for sx in (-1, 1):
                mb.box((min(sx * 0.60, sx * 0.57), -0.57 + i * 0.095, 0.12), (max(sx * 0.60, sx * 0.57), -0.475 + i * 0.095, 2.1), m)
        mb.box((-0.65, -0.65, 0), (0.65, 0.65, 0.12), B)
        for y0, y1 in ((-0.60, -0.57), (0.57, 0.60)):
            mb.prism([(-0.60, 2.1), (0.60, 2.1), (0.0, 2.6)], y0, y1, "TN_Wood_White")
        for s in (-1, 1):
            brut(mb, [(s * 0.72, -0.72, 2.0), (s * 0.72, 0.72, 2.0), (0, 0.72, 2.62), (0, -0.72, 2.62), (s * 0.72, -0.72, 2.04), (s * 0.72, 0.72, 2.04), (0, 0.72, 2.66), (0, -0.72, 2.66)],
                 [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "TN_Wood_Sky")
        mb.dome((0.22, -0.605, 1.05), 0.025, "TN_Metal_Brass", normal=(0, -1, 0), seg=8, steps=2)
    elif kind == "Douche":
        mb.box((-0.5, -0.5, 0), (0.5, 0.5, 0.06), "TN_Concrete")
        mb.sweep([(0, 0.2, 0.06), (0, 0.2, 2.1), (0, 0.12, 2.25), (0, -0.12, 2.28)], 0.03, G, seg=8)
        with mb.at(0, -0.14, 2.18):
            mb.lathe([(0.10, 0), (0.10, 0.02), (0.02, 0.08)], G, seg=12)
        mb.cyl((0, 0.17, 1.1), (0, 0.10, 1.1), 0.035, "TN_Metal_Brass", seg=8)
    elif kind == "Serviette":
        rows = [[(-0.45 + 0.9 * j / 6, -0.9 + 1.8 * i / 6, 0.012 + 0.012 * math.sin(j * 2.1 + i * 1.7)) for j in range(7)] for i in range(7)]
        mb.grid(rows, "TN_Fabric_Stripes", thick=0.006)
        mb.rbox((-0.20, 0.62, 0.02), (0.22, 0.88, 0.30), "TN_Wicker", r=0.05, seg=2)
        mb.sweep([(-0.12, 0.75, 0.29), (-0.08, 0.75, 0.46), (0.10, 0.75, 0.46), (0.14, 0.75, 0.29)], 0.010, "TN_Rope", seg=5)
    elif kind == "Paillote":                                                   # buvette de plage en canisse
        ref.paillote(mb)


def build(kit):
    p = Atelier(kit, "Port", etages="rue", placement="quay", zone="port")
    T = [{"TN_Paint_Blue": "TN_Paint_Red"}, {"TN_Paint_Blue": "TN_Metal_Green"}, {"TN_Paint_White": "TN_Wood_Sky", "TN_Paint_Blue": "TN_Paint_Red"}]
    eau = lambda L, W: [((-L / 2, -W / 2, 0), (L / 2, W / 2, 0.8))]
    for k, en in (("Tas", "Pile"), ("Pendu", "Drying"), ("Nasse", "Trap")):
        p(f"Net_{en}", lambda mb, k=k: filet(mb, k), ["net", "fishing"] + (["ecrasable"] if k != "Pendu" else []) + (["identity"] if k == "Tas" else []))
    p("OctopusPots", gargoulettes, ["pots", "fishing", "ecrasable", "identity"])
    p("Quay_Stone_W200", lambda mb: quai(mb, "Pierre"), ["quay", "stone"], length=2.0, tileable=True)
    p("Pontoon_W200", lambda mb: quai(mb, "Ponton"), ["pontoon", "wood"], length=2.0, tileable=True)
    for k, en in (("Bitte", "Bollard"), ("Echelle", "Ladder"), ("Pneu", "TyreFender")):
        p(f"Quay_{en}", lambda mb, k=k: quai(mb, k), ["quay"], **(dict(collision="none") if k != "Bitte" else {}))
    for k, en in (("Chenal", "ChannelBuoy"), ("Bouees", "Floats"), ("Sauvetage", "LifeRing")):
        p(f"Float_{en}", lambda mb, k=k: flotte(mb, k), ["float"] + (["light"] if k == "Chenal" else []), placement="water" if k == "Chenal" else "quay", **(dict(couleurs=teintes("TN_Plastic_Red", "TN_Plastic_Green")) if k == "Chenal" else {}))
    for k, en in (("Ancre", "Anchor"), ("Cordage", "RopeCoil"), ("Caisses", "FishBoxes"), ("Potence", "QuayCrane"), ("Cannes", "FishingRods")):
        p(f"Gear_{en}", lambda mb, k=k: materiel(mb, k), ["gear", "port"] + (["ecrasable"] if k in ("Caisses", "Cannes") else ["cabossable"] if k == "Chariot" else []))
    b = Atelier(kit, "Port", etages="rue", placement="beach", zone="plage")
    for k, en, tg, kw in (("Transat", "Deckchair", ["ecrasable"], dict(couleurs=teintes("TN_Fabric_Stripes", "TN_Fabric_Red", "TN_Fabric_Blue"))), ("Maitre", "LifeguardChair", ["wood"], {}), ("Cabine", "BathHut", ["wood", "identity"], {}),
                          ("Douche", "Shower", ["metal", "poteau"], {}), ("Serviette", "TowelBag", ["fabric"], dict(collision="none", couleurs=teintes("TN_Fabric_Stripes", "TN_Fabric_Red", "TN_Fabric_Sky", "TN_Towel"))), ("Paillote", "ReedBar", ["reed", "identity"], dict(collision="boxes"))):
        b(f"Beach_{en}", lambda mb, k=k: plage(mb, k), ["beach"] + tg, **kw)
