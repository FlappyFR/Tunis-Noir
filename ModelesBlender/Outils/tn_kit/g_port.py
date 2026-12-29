"""Port de pêche et plage de La Goulette : barques, filets, gargoulettes à poulpes, quais, bouées.

Pivot : au sol (ou à la flottaison pour ce qui flotte), au centre. Aucune immatriculation, aucun nom de bateau.
"""
import math

from mathutils import Vector

from .aides import brut, cercle, fer, rnd_de, toile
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
    r = rnd_de("filet" + kind)
    if kind == "Tas":                                                          # filet en tas, flotteurs
        n, m = 18, 8
        rows = []
        for i in range(m):
            t = i / (m - 1)
            rows.append([((1 - t) * (0.75 + 0.12 * math.sin(3 * a + i)) * math.cos(a), (1 - t) * (0.55 + 0.10 * math.cos(4 * a - i)) * math.sin(a), 0.40 * (1 - (1 - t) ** 2.2) + (0.045 * math.sin(4 * a + 2 * i) if 0 < i < m - 1 else 0)) for a in [2 * PI * j / n for j in range(n + 1)]])
        mb.grid(rows, "TN_Net")
        mb.grid([[(x * 0.93, y * 0.93, z * 0.93) for x, y, z in q] for q in rows], "TN_Net_Core")
        for i in range(16):
            a, q = i * 2.4, r.uniform(0.25, 0.72)
            z = 0.40 * (1 - (q / 0.78) ** 2.2) + 0.02
            mb.dome((q * math.cos(a), q * 0.72 * math.sin(a), z), 0.05, "TN_Plastic_Orange" if i % 3 else "TN_Plastic_White", normal=(0, 0, 1), h=0.06, seg=7, steps=2)
    elif kind == "Pendu":                                                      # filet qui sèche sur perches
        for x in (-1.5, 0.0, 1.5):
            mb.beam((x, 0, 0), (x, 0, 1.9), 0.06, 0.06, B)
        mb.cyl((-1.6, 0, 1.9), (1.6, 0, 1.9), 0.03, B, seg=7)
        n = 14
        rows = [[(-1.5 + 3.0 * j / n, -0.05 - 0.10 * t * (1 + math.sin(j * 1.9)), 1.9 - (1.45 + 0.18 * math.sin(j * 1.3)) * t) for j in range(n + 1)] for t in (1.0, 0.5, 0.0)]
        mb.grid(rows, "TN_Net")
        mb.grid([[(x, 0.05 + 0.6 * abs(y), 0.35 + 0.82 * z) for x, y, z in q] for q in rows], "TN_Net")
        mb.sweep([(-1.5 + 3.0 * j / n, -0.02 + 0.03 * (j % 2), 1.90 - 0.02 * (j % 3)) for j in range(n + 1)], 0.085, "TN_Net_Core", seg=7)
        for x, z in ((-0.95, 0.9), (0.55, 0.7), (1.15, 1.1)):
            mb.sweep([(x - 0.10, -0.06, 1.88), (x, -0.10, 1.88 - z * 0.5), (x + 0.04, -0.08, 1.88 - z)], 0.05, "TN_Net_Core", seg=6, r_end=0.02)
        mb.sweep([(x, y - 0.01, z) for x, y, z in rows[0]], 0.012, "TN_Rope", seg=5)
        for j in range(0, n + 1, 2):
            mb.dome(rows[0][j], 0.045, "TN_Plastic_Orange", normal=(0, -1, 0), h=0.05, seg=7, steps=2)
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
    r = rnd_de("gargoulette")
    k = 0
    for rang, nb in enumerate((5, 4, 3)):
        for i in range(nb):
            x = (i - (nb - 1) / 2) * 0.23
            with mb.at(x, -0.16 + 0.05 * rang, 0.115 + rang * 0.19, rz=r.uniform(-6, 6), rx=90):
                mb.lathe([(0.05, -0.17), (0.10, -0.10), (0.112, 0.0), (0.09, 0.10), (0.055, 0.14), (0.07, 0.17), (0.058, 0.16), (0.045, 0.12), (0.0, 0.05)], "TN_Terracotta", seg=10, cap1=False)
            k += 1
    mb.sweep([(-0.62, -0.38, 0.02), (-0.3, -0.42, 0.10), (0.0, -0.40, 0.05), (0.3, -0.42, 0.10), (0.62, -0.38, 0.02), (0.8, -0.2, 0.015)], 0.012, "TN_Rope", seg=5)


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
        mb.lathe([(0.24, 0), (0.24, 0.04), (0.13, 0.06), (0.12, 0.30), (0.20, 0.36), (0.20, 0.42), (0.10, 0.47), (0.0, 0.48)], D, seg=14)
        mb.sweep([(0.145 * math.cos(2 * PI * i / 10), 0.145 * math.sin(2 * PI * i / 10), 0.12 + 0.006 * i) for i in range(21)], 0.018, "TN_Rope", seg=5)
        return
    if kind == "Echelle":
        for x in (-0.2, 0.2):
            mb.sweep([(x, 0.25, 0.0), (x, 0.05, 0.02), (x, -0.02, -0.10), (x, -0.02, -2.0)], 0.022, G, seg=7)
        for i in range(7):
            mb.cyl((-0.2, -0.02, -0.28 - 0.27 * i), (0.2, -0.02, -0.28 - 0.27 * i), 0.014, G, seg=6)
        return
    if kind == "Pneu":                                                         # pneu de défense sur le quai
        mb.sweep([(0.25 * math.cos(2 * PI * i / 16), -0.09, -0.55 + 0.25 * math.sin(2 * PI * i / 16)) for i in range(16)], 0.085, "TN_Rubber", seg=8, closed=True)
        for s in (-1, 1):
            mb.sweep([(s * 0.10, 0.10, 0.01), (s * 0.08, -0.05, -0.02), (s * 0.05, -0.09, -0.24)], 0.010, "TN_Rope", seg=5)


def flotte(mb, kind):
    if kind == "Chenal":                                                       # bouée de chenal
        mb.lathe([(0.0, -0.35), (0.45, -0.25), (0.55, 0.0), (0.55, 0.22), (0.42, 0.32)], "TN_Plastic_Red", seg=16, cap0=False)
        for a in range(4):
            c, s = math.cos(a * PI / 2 + PI / 4), math.sin(a * PI / 2 + PI / 4)
            mb.rod((0.34 * c, 0.34 * s, 0.30), (0.13 * c, 0.13 * s, 1.45), 0.03, 0.03, "TN_Plastic_Red")
        for z, q in ((0.75, 0.255), (1.15, 0.18)):
            mb.sweep([(q * math.cos(2 * PI * i / 12), q * math.sin(2 * PI * i / 12), z) for i in range(12)], 0.012, "TN_Plastic_Red", seg=5, closed=True)
        mb.cyl((0, 0, 1.45), (0, 0, 1.5), 0.17, "TN_Plastic_Red", seg=12)
        mb.cyl((0, 0, 1.5), (0, 0, 1.66), 0.06, "TN_Light_Emissive", seg=9)
        return [ancre("Feu", "light", (0, 0, 1.58))]
    if kind == "Bouees":                                                       # flotteurs de casier et drapeau
        for i, (x, y, q, m) in enumerate(((0, 0, 0.16, "TN_Plastic_Orange"), (0.32, 0.08, 0.14, "TN_Plastic_White"), (0.12, -0.28, 0.12, "TN_Plastic_Orange"))):
            for s in (-1, 1):
                mb.dome((x, y, q), q, m, normal=(0, 0, s), h=q, seg=12, steps=4)
        mb.sweep([(0, 0, 0.02), (0.2, -0.2, 0.012), (0.5, -0.1, 0.012), (0.55, 0.25, 0.012), (0.1, 0.35, 0.012)], 0.010, "TN_Rope", seg=5)
        return
    if kind == "Sauvetage":                                                    # poste de bouée de sauvetage
        mb.beam((0, 0.03, 0), (0, 0.03, 1.9), 0.08, 0.05, "TN_Wood_White")
        mb.box((-0.42, 0.0, 0.95), (0.42, 0.03, 1.80), "TN_Paint_White")
        for k in range(4):
            a0 = k * PI / 2
            p = [(0.27 * math.cos(a0 + PI / 2 * i / 5), -0.05, 1.38 + 0.27 * math.sin(a0 + PI / 2 * i / 5)) for i in range(6)]
            mb.sweep(p, 0.055, "TN_Plastic_Red" if k % 2 else "TN_Plastic_White", seg=7)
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
        fer(mb, [(0, 0.05), (0, 1.35)], 0.09, D, d=0.07)
        fer(mb, [(-0.42, 1.12), (0.42, 1.12)], 0.06, "TN_Wood_Planks", d=0.06)
        fer(mb, [(-0.50, 0.42), (-0.40, 0.20), (-0.20, 0.07), (0.0, 0.03), (0.20, 0.07), (0.40, 0.20), (0.50, 0.42)], 0.09, D, d=0.07)
        for s in (-1, 1):
            mb.slab([(s * 0.50, 0.56), (s * 0.60, 0.34), (s * 0.36, 0.40)][::s], -0.06, 0.06, D)
        mb.sweep([(0.09 * math.cos(2 * PI * i / 12), 0, 1.44 + 0.09 * math.sin(2 * PI * i / 12)) for i in range(12)], 0.020, D, seg=6, closed=True)
    elif kind == "Cordage":
        for k in range(5):
            q = 0.30 - 0.02 * (k % 2)
            mb.sweep([(q * math.cos(2 * PI * i / 16), q * math.sin(2 * PI * i / 16), 0.03 + k * 0.05) for i in range(16)], 0.028, "TN_Rope", seg=6, closed=True)
        mb.sweep([(0.30, 0, 0.23), (0.42, 0.10, 0.03), (0.62, 0.02, 0.028), (0.80, 0.15, 0.028)], 0.026, "TN_Rope", seg=6)
    elif kind == "Caisses":                                                    # caisses de criée empilées
        from .g_boutique import _bac
        r = rnd_de("criee")
        for i, (x, y, z) in enumerate(((-0.32, 0, 0), (0.32, 0, 0), (-0.32, 0, 0.16), (0.32, 0, 0.16), (-0.30, 0, 0.32), (0.32, 0, 0.32), (-0.31, 0, 0.48))):
            with mb.at(x, y, z, rz=r.uniform(-4, 4)):
                _bac(mb, 0.58, 0.38, 0.155, ("TN_Plastic_Blue", "TN_Plastic_White", "TN_Plastic_Green")[i % 3])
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
        mb.lathe([(0.30, 0), (0.30, 0.10), (0.14, 0.14), (0.12, 2.4), (0.10, 2.5)], "TN_Metal_Yellow", seg=12)
        mb.beam((0, 0.2, 2.35), (0, -1.9, 2.95), 0.14, 0.12, "TN_Metal_Yellow")
        mb.beam((0, -0.05, 1.5), (0, -1.0, 2.62), 0.08, 0.08, "TN_Metal_Yellow")
        mb.tube((0, -1.85, 2.9), (0, -1.85, 1.35), 0.008, D, seg=5, step=1)
        mb.box((-0.06, -1.91, 1.20), (0.06, -1.79, 1.38), "TN_Metal_Red")
        fer(mb, [(0.0, 1.20), (0.0, 1.10), (0.05, 1.04), (0.01, 0.98), (-0.05, 1.02)], 0.022, D, y=-1.85)
        mb.cyl((-0.16, 0.0, 1.0), (0.16, 0.0, 1.0), 0.16, D, seg=12)
    elif kind == "Cannes":                                                     # cannes à pêche appuyées, seau
        for i, x in enumerate((-0.28, 0.0, 0.26)):
            mb.sweep([(x, 0.05, 0.0), (x + 0.05, -0.55, 1.3), (x + 0.10, -1.35, 2.5)], 0.016, ("TN_Plastic_Black", "TN_Wood_Raw", "TN_Plastic_Blue")[i], seg=5, r_end=0.004)
            mb.cyl((x - 0.03, -0.12, 0.42), (x + 0.05, -0.12, 0.42), 0.04, D, seg=8)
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
        for x in (0.1, 3.4):
            for y in (-2.4, -0.1):
                mb.cyl((x, y, 0), (x, y, 2.3), 0.06, B, seg=7)
        mb.sheet(0.0, 3.5, [(-0.08, 0.1), (-0.08, 1.2), (-0.08, 2.2)], "TN_Reed", stepx=0.8, thick=0.02)
        for x in (0.1, 3.4):
            brut(mb, [(x, -2.4, 0.1), (x, -0.1, 0.1), (x, -0.1, 2.25), (x, -2.4, 2.25), (x + 0.02, -2.4, 0.1), (x + 0.02, -0.1, 0.1), (x + 0.02, -0.1, 2.25), (x + 0.02, -2.4, 2.25)],
                 [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "TN_Reed")
        mb.box((0.2, -2.5, 0), (2.5, -2.2, 1.0), "TN_Wood_Sky")
        mb.box((0.1, -2.65, 1.0), (2.6, -2.1, 1.05), B)
        for s in (-1, 1):
            y0, y1 = (-3.0, -1.25) if s < 0 else (0.5, -1.25)
            brut(mb, [(-0.3, y0, 2.15), (3.8, y0, 2.15), (3.8, y1, 3.05), (-0.3, y1, 3.05), (-0.3, y0, 2.30), (3.8, y0, 2.30), (3.8, y1, 3.20), (-0.3, y1, 3.20)],
                 [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "TN_Thatch")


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
