"""Derniers objets relevés sur les photos (docs/OBJETS_DES_PHOTOS.md) et absents des autres modules.

Aucun nom, aucune marque : écrans, panneaux et canette sont livrés vides."""
import math

from mathutils import Vector

from .aides import boule, brut, cadre, cercle, esse, fer, pli, rameaux, rnd_de, toile, tronc
from .g_refaits import hangar_ruine
from .neuf import Atelier, ancre, teintes
import numpy as np
from . import tissu as ts

PI = math.pi
D, G, MUR, TRIM, B = "TN_Metal_Dark", "TN_Metal_Galva", "TN_WallPaint", "TN_Plaster_Trim", "TN_Wood_Planks"


def _texte(x, y, z, w, h):
    return ancre("Texte", "sign_text", (x, y, z), width=w, height=h)


def distributeur(mb):
    """Distributeur de billets de façade."""
    mb.rbox((-0.45, -0.10, 0.55), (0.45, 0.05, 2.05), "TN_Alu_Coffre", r=0.03, seg=2)
    mb.box((-0.36, -0.106, 1.24), (0.42, -0.099, 1.74), "TN_Plastic_Black")                      # façade noire autour de l'écran
    mb.box((-0.40, -0.13, 1.80), (0.40, -0.10, 2.00), "TN_Paint_Blue")
    mb.box((-0.22, -0.112, 1.32), (0.16, -0.10, 1.66), "TN_Plastic_Blue")
    for i in range(4):                                                                            # menu affiché et touches de chaque côté
        z = 1.36 + i * 0.075
        for s in (-1, 1):
            mb.box((-0.03 + s * 0.10 - 0.075, -0.114, z), (-0.03 + s * 0.10 + 0.075, -0.111, z + 0.035), "TN_Light_Emissive")
            mb.box((-0.03 + s * 0.245 - 0.016, -0.120, z + 0.004), (-0.03 + s * 0.245 + 0.016, -0.104, z + 0.030), "TN_Alu_Coffre")
    mb.prism([(-0.30, 0.98), (-0.10, 1.08), (-0.10, 1.16), (-0.30, 1.02)], -0.38, 0.38, "TN_Plastic_Grey", plane="YZ")
    for i in range(4):
        for j in range(3):
            y = -0.275 + i * 0.045
            z = 1.037 + i * 0.0315
            mb.box((-0.28 + j * 0.055, y, z), (-0.24 + j * 0.055, y + 0.032, z + 0.022), "TN_Plastic_White" if i else "TN_Plastic_Yellow")
    mb.box((0.02, -0.112, 1.20), (0.34, -0.10, 1.25), "TN_Plastic_Black")
    mb.box((0.27, -0.125, 1.42), (0.39, -0.10, 1.50), "TN_Plastic_Green")
    mb.box((0.29, -0.1255, 1.455), (0.37, -0.1245, 1.462), "TN_Plastic_Black")                   # fente de la carte
    return [_texte(0, -0.135, 1.90, 0.7, 0.14), ancre("Ecran", "screen", (-0.03, -0.11, 1.49), width=0.38, height=0.34)]


def chassis_lettres(mb, W=4.0):
    """Châssis de toit pour lettres découpées : le jeu y accroche les lettres."""
    for z in (0.35, 1.25):
        mb.beam((-W / 2, 0, z), (W / 2, 0, z), 0.05, 0.05, D)
    for i in range(5):
        x = -W / 2 + W * i / 4
        mb.beam((x, 0, 0), (x, 0, 1.35), 0.05, 0.05, D)
        mb.beam((x, 0, 1.2), (x, 0.9, 0.0), 0.04, 0.04, D)
        mb.box((x - 0.10, 0.80, 0), (x + 0.10, 1.05, 0.12), "TN_Concrete")
    return [_texte(0, -0.06, 0.85, W, 0.95)]


def mange_debout(mb):
    mb.lathe([(0.24, 0), (0.24, 0.02), (0.05, 0.05), (0.035, 0.08), (0.035, 1.05)], D, seg=16)
    mb.cyl((0, 0, 1.05), (0, 0, 1.08), 0.32, "TN_Wood", seg=20)


def pile_chaises(mb):
    for i in range(6):
        with mb.at(0, -0.035 * i, 0.095 * i):
            mb.scan("TN_Scan_chaise_b", (0.5707, 0.5635, 0.8687), fin=int(i not in (0, 5)))


def mannequin(mb):
    """Buste de couture d'une seule peau (cou, épaules, poitrine), robe à godets et bretelles."""
    from .aides import souple
    m, n = "TN_Plastic_White", 28
    mb.lathe([(0.16, 0), (0.16, 0.015), (0.0, 0.02)], G, seg=16, cap0=True, cap1=False)
    mb.cyl((0, 0, 0.02), (0, 0, 0.90), 0.012, G, seg=8)

    def tour(x, y, z, dy=0.0, godet=0.0, ph=0.0, carre=1.0, nn=n):
        L = []
        for k in range(nn + 1):
            a = 2 * PI * (k % nn) / nn
            c, s = math.cos(a), math.sin(a)
            g = godet * math.sin(7 * a + ph)
            L.append(((x + g) * math.copysign(abs(c) ** carre, c), dy + (y + g) * math.copysign(abs(s) ** carre, s), z))
        return L
    # demi-largeur, demi-profondeur, hauteur, avancée : taille, poitrine, aisselles, épaules, cou
    corps = souple([(0.118, 0.088, 1.06, 0.0), (0.150, 0.112, 1.22, -0.012), (0.158, 0.104, 1.30, -0.006), (0.178, 0.080, 1.355, 0.0), (0.150, 0.066, 1.395, 0.006), (0.072, 0.054, 1.425, 0.008), (0.050, 0.050, 1.460, 0.006), (0.052, 0.052, 1.520, 0.0)], 2)
    mb.grid([tour(x, y, z, d, carre=0.9 if 1.25 < z < 1.41 else 1.0) for x, y, z, d in corps], m)
    mb.lathe([(0.052, 1.520), (0.046, 1.530), (0.0, 1.533)], m, seg=16, cap0=False, cap1=False)
    robe = souple([(0.300, 0.270, 0.44, 0.030), (0.255, 0.225, 0.60, 0.022), (0.200, 0.170, 0.78, 0.010), (0.165, 0.135, 0.92, 0.003), (0.123, 0.093, 1.07, 0.0), (0.156, 0.120, 1.22, 0.0), (0.163, 0.110, 1.285, 0.0)], 2)
    mb.grid([tour(x, y, z, -0.012 if z > 1.15 else 0.0, g, 0.25 * i, nn=42) for i, (x, y, z, g) in enumerate(robe)], "TN_Fabric_Red", entier=True)
    for s in (-1, 1):                                                           # bretelles, posées sur l'épaule
        for x in (0.088,):
            B = souple([(s * x, -0.112, 1.270), (s * x, -0.090, 1.345), (s * (x + 0.004), -0.045, 1.408), (s * (x + 0.004), 0.030, 1.414), (s * x, 0.082, 1.345), (s * x, 0.094, 1.270)], 2)
            mb.grid([[(px - 0.013, py, pz) for px, py, pz in B], [(px + 0.013, py, pz) for px, py, pz in B]], "TN_Fabric_Red", thick=0.003)


def oriflamme(mb):
    """Drapeau-plume publicitaire, vide."""
    mb.lathe([(0.22, 0), (0.22, 0.04), (0.04, 0.10), (0.03, 0.25)], "TN_Plastic_Black", seg=14)
    g = lambda z: 0.0 if z < 2.2 else 0.60 * ((z - 2.2) / 1.0) ** 2.2                              # le jonc plie : la toile est enfilée dessus, ils suivent la même courbe
    mb.sweep([(0, 0, 0.2), (0, 0, 1.2)] + [(g(2.2 + i * 0.1), 0, 2.2 + i * 0.1) for i in range(11)], 0.014, G, seg=7, r_end=0.007)
    rows = []
    for i in range(17):
        z = 0.75 + 2.43 * i / 16
        x0, x1 = g(z) + 0.004, 0.62 - 0.12 * max(0, (0.95 - z) / 0.2)
        rows.append([(x0 + (max(x0 + 0.01, x1) - x0) * j / 5, 0.03 * math.sin(j * 1.1 + i * 0.6) * j / 5, z) for j in range(6)])
    mb.grid(rows, "TN_Fabric_White", thick=0.003)
    return [ancre("Texte", "sign_text", (0.32, -0.05, 1.7), width=0.45, height=1.6)]


def canette(mb):
    """Fausse canette géante de devanture, sans marque."""
    mb.lathe([(0.24, 0), (0.30, 0.05), (0.30, 1.25), (0.24, 1.36), (0.25, 1.38), (0.23, 1.39), (0.22, 1.36), (0.0, 1.36)], "TN_Plastic_Red", seg=20, cap1=False)
    mb.lathe([(0.302, 0.12), (0.302, 0.18)], "TN_Plastic_White", seg=20, cap0=False, cap1=False)
    mb.lathe([(0.302, 1.10), (0.302, 1.16)], "TN_Plastic_White", seg=20, cap0=False, cap1=False)
    mb.sweep([(0.05 * math.cos(2 * PI * i / 10) + 0.03, 0.035 * math.sin(2 * PI * i / 10), 1.372) for i in range(10)], 0.008, G, seg=5, closed=True)
    return [_texte(0, -0.31, 0.65, 0.4, 0.8)]


def fagots(mb):
    """Fagots d'olivier devant un four à pain."""
    r = rnd_de("fagots")
    for k, (x, z) in enumerate(((-0.42, 0.17), (0.0, 0.17), (0.42, 0.17), (-0.21, 0.47), (0.21, 0.47))):
        for i in range(21):
            a, q = i * 2.39996, 0.128 * math.sqrt((i + 0.3) / 20.5)
            x0, z0 = x + q * math.cos(a), z + q * math.sin(a)
            mb.sweep([(x0, -0.42 + r.uniform(-0.06, 0.06), z0), (x0 + r.uniform(-0.03, 0.03), 0, z0 + r.uniform(-0.02, 0.02)), (x0 + r.uniform(-0.04, 0.04), 0.42 + r.uniform(-0.06, 0.06), z0)], r.uniform(0.024, 0.033), "TN_Bark", seg=5)
        for y in (-0.2, 0.2):                                                    # la corde serre le fagot : elle suit les bâtons du bord, nœud et bouts dessus
            mb.sweep([(x + (0.152 + 0.007 * math.sin(i * 1.9 + k)) * math.cos(2 * PI * i / 20), y + 0.006 * math.sin(i * 0.8), z + (0.152 + 0.007 * math.sin(i * 1.9 + k)) * math.sin(2 * PI * i / 20)) for i in range(20)], 0.0065, "TN_Rope", seg=5, closed=True)
            mb.dome((x, y - 0.004, z + 0.152), 0.016, "TN_Rope", h=0.013, seg=7, steps=2)
            for s in (-1, 1):
                mb.sweep([(x, y, z + 0.158), (x + s * 0.035, y + 0.012, z + 0.166), (x + s * 0.070, y + 0.020, z + 0.140)], 0.005, "TN_Rope", seg=4, lod_max=1)

def lampadaire_soucoupe(mb, h=3.6):
    mb.lathe([(0.13, 0), (0.13, 0.05), (0.05, 0.10)], "TN_Metal_White", seg=12)
    mb.tube((0, 0, 0.1), (0, 0, h), 0.045, "TN_Metal_White", seg=9, step=0.5)
    mb.lathe([(0.05, h), (0.12, h + 0.04), (0.13, h + 0.22)], "TN_Light_Emissive", seg=16, cap0=False)
    mb.lathe([(0.16, h + 0.20), (0.46, h + 0.24), (0.47, h + 0.26), (0.20, h + 0.36), (0.0, h + 0.40)], "TN_Metal_White", seg=22)
    return [ancre("Lampe0", "light", (0, 0, h + 0.14))]


def mat_projecteurs(mb, h=9.0):
    mb.box((-0.35, -0.35, 0), (0.35, 0.35, 0.25), "TN_Concrete")
    mb.sweep([(0, 0, 0.2), (0, 0, h * 0.35), (0, 0, h * 0.7), (0, 0, h)], 0.12, G, seg=10, r_end=0.06)
    mb.beam((-1.0, 0, h), (1.0, 0, h), 0.08, 0.08, G)
    an = []
    for i in range(4):
        x = -0.9 + 0.6 * i
        mb.box((x - 0.03, -0.03, h + 0.03), (x + 0.03, 0.03, h + 0.15), G)                      # patte soudée sur la barre, puis étrier
        for s in (-1, 1):
            mb.beam((x + s * 0.03, 0, h + 0.10), (x + s * 0.215, -0.01, h + 0.24), 0.025, 0.012, G)
        with mb.at(x, -0.02, h + 0.10, rx=-28):
            mb.box((-0.20, -0.09, 0.0), (0.20, 0.06, 0.32), D)
            mb.box((-0.18, -0.10, 0.02), (0.18, -0.09, 0.30), "TN_Light_Emissive")
        an.append(ancre(f"Lampe{i}", "light", (x, -0.15, h + 0.2)))
    return an


def gaine_zinc(mb, h=4.0):
    """Grande gaine d'extraction de cuisine, contre la façade."""
    y = -0.24
    mb.box((-0.22, y - 0.17, 0.0), (0.22, y + 0.17, 0.42), G)
    n = 5
    for i in range(n):
        z0, z1 = 0.42 + (h - 0.42) * i / n, 0.42 + (h - 0.42) * (i + 1) / n
        mb.cyl((0, y, z0), (0, y, z1 - 0.01), 0.165, G, seg=16)
        with mb.at(0, y, z1 - 0.022):
            mb.lathe([(0.165, 0), (0.180, 0.008), (0.180, 0.016), (0.165, 0.024)], G, seg=16, cap0=False, cap1=False)
        if i % 2 == 0:
            mb.box((-0.20, y + 0.10, (z0 + z1) / 2 - 0.02), (0.20, 0.0, (z0 + z1) / 2 + 0.02), D)
    with mb.at(0, y, h):
        mb.lathe([(0.165, 0), (0.165, 0.10)], G, seg=16, cap0=False, cap1=False)
        mb.lathe([(0.27, 0.20), (0.0, 0.36)], G, seg=16)
        for k in range(3):
            a = 2 * PI * k / 3
            mb.rod((0.155 * math.cos(a), 0.155 * math.sin(a), 0.05), (0.18 * math.cos(a), 0.18 * math.sin(a), 0.22), 0.02, 0.006, G)


def panneau_pub(mb):
    """Panneau d'affichage 4 x 3 m sur deux pieds, vide."""
    for x in (-1.3, 1.3):
        mb.beam((x, 0.08, 0), (x, 0.08, 5.4), 0.14, 0.14, G)
        mb.box((x - 0.25, -0.17, 0), (x + 0.25, 0.33, 0.12), "TN_Concrete")
    for i in range(4):                                                    # quatre tôles laquées, joints verticaux, deux traverses derrière
        mb.box((-2.0 + i + (0.0025 if i else 0), -0.02 - 0.002 * (i % 2), 2.4), (-1.0 + i - (0.0025 if i < 3 else 0), 0.004, 5.4), "TN_Metal_White")
    for z in (3.0, 4.8):
        mb.box((-1.96, 0.004, z - 0.03), (1.96, 0.028, z + 0.03), G)
    cadre(mb, -2.05, 2.35, 2.05, 5.45, -0.06, 0.03, 0.08, D)
    for x in (-1.2, 1.2):
        mb.tube((x, -0.02, 5.45), (x, -0.7, 5.65), 0.016, D, step=0.5)
        mb.box((x - 0.12, -0.78, 5.56), (x + 0.12, -0.64, 5.62), "TN_Light_Emissive")
    return [_texte(0, -0.08, 3.9, 3.9, 2.9), ancre("Lampe0", "light", (-1.2, -0.7, 5.55)), ancre("Lampe1", "light", (1.2, -0.7, 5.55))]


def garde_eau(mb, L=2.0):
    """Garde-corps rouge et blanc au bord de l'eau."""
    for z in (0.55, 1.0):
        for i in range(4):
            mb.cyl((i * L / 4, 0, z), ((i + 1) * L / 4, 0, z), 0.032, "TN_Paint_Red" if i % 2 else "TN_Paint_White", seg=9)
    for x in (0.0, L / 2):
        mb.cyl((x, 0, 0), (x, 0, 1.03), 0.038, "TN_Paint_White", seg=9)
        mb.cyl((x, 0, 0), (x, 0, 0.02), 0.08, "TN_Paint_White", seg=9)


def plot_chapeau(mb):
    """Plot de pierre à chapeau de la place."""
    mb.lathe([(0.20, 0), (0.18, 0.06), (0.15, 0.10), (0.14, 0.52), (0.24, 0.58), (0.24, 0.63), (0.12, 0.74), (0.0, 0.78)], "TN_Marble_White", seg=16)


def mur_etoiles(mb, L=2.0):
    """Muret à blocs de ciment ajourés en étoile."""
    mb.box((0, -0.10, 0), (L, 0.10, 0.8), MUR)
    q = 0.4
    for j in range(2):
        for i in range(5):
            x, z = (i + 0.5) * q, 0.8 + (j + 0.5) * q
            cadre(mb, x - q / 2, z - q / 2, x + q / 2, z + q / 2, -0.06, 0.06, 0.045, "TN_Paint_White")
            for a in range(4):
                c, s = math.cos(a * PI / 4), math.sin(a * PI / 4)
                k = 0.155 if a % 2 == 0 else 0.215
                mb.beam((x - c * k, 0, z - s * k), (x + c * k, 0, z + s * k), 0.10, 0.028, "TN_Paint_White")
    mb.box((0, -0.13, 1.6), (L, 0.13, 1.68), TRIM)


def mur_hublots(mb, L=2.0):
    """Muret de pierre percé de hublots de claustra blancs."""
    r, z = 0.30, 0.95
    for i in range(2):
        cx = L / 4 + i * L / 2
        a, b = i * L / 2, (i + 1) * L / 2
        haut = [(cx + r * math.cos(t), z + r * math.sin(t)) for t in [PI * k / 10 for k in range(11)]]
        bas = [(cx + r * math.cos(t), z + r * math.sin(t)) for t in [PI + PI * k / 10 for k in range(11)]]
        mb.slab([(b, z), (b, 1.5), (a, 1.5), (a, z)] + haut[::-1], -0.14, 0.14, "TN_Stone_Rubble")
        mb.slab([(a, z), (a, 0), (b, 0), (b, z)] + bas[::-1], -0.14, 0.14, "TN_Stone_Rubble")
        mb.sweep([(cx + r * math.cos(2 * PI * k / 20), -0.14, z + r * math.sin(2 * PI * k / 20)) for k in range(20)], 0.035, "TN_Paint_White", seg=6, closed=True)
        for k in (-1, 0, 1):
            q = math.sqrt(r * r - (k * 0.16) ** 2)
            mb.box((cx + k * 0.16 - 0.018, -0.04, z - q), (cx + k * 0.16 + 0.018, 0.04, z + q), "TN_Paint_White")
            mb.box((cx - q, -0.04, z + k * 0.16 - 0.018), (cx + q, 0.04, z + k * 0.16 + 0.018), "TN_Paint_White")
    mb.box((0, -0.18, 1.5), (L, 0.18, 1.58), TRIM)


def cypres(mb, h=6.0):
    r = rnd_de("cypres")
    tronc(mb, [(0, 0, -0.05), (0, 0, 1.2)], 0.11, 0.09, "TN_Bark", seg=7)
    p, d = [], []
    for i in range(560):
        t = (i + 0.5) / 560
        z = 0.7 + (h - 1.0) * t
        q = 0.62 * math.sin(PI * min(1, 0.12 + 0.88 * t) ** 0.8) ** 0.7 * (1 - 0.35 * t) + 0.03
        a = i * 2.4 + r.uniform(-0.2, 0.2)
        p.append((q * 0.8 * math.cos(a), q * 0.8 * math.sin(a), z))
        d.append((math.cos(a), math.sin(a), 0.5))
    rameaux(mb, "TN_Ram_Cypres", p, d, 0.56, r, 1.6, 0.35, centre=(0, 0, 0.0))
    mb.lathe([(0.02, 0.8), (0.34, 1.6), (0.38, 2.6), (0.24, h - 1.6), (0.02, h - 0.5)], "TN_Leaf_Core", seg=8, cap0=False, cap1=False)


def araucaria(mb, h=9.0):
    """Araucaria : étages de branches bien horizontales, très reconnaissable sur le front de mer."""
    r = rnd_de("arau")
    tronc(mb, [(0, 0, -0.05), (0, 0, h * 0.35), (0, 0, h * 0.7), (0, 0, h)], 0.17, 0.02, "TN_Bark", seg=8)
    p, d, v = [], [], []
    for e in range(9):
        z = h * (0.22 + 0.76 * e / 9)
        L = 2.1 * (1 - e / 9.5) ** 0.85 + 0.15
        n = 6 if e < 6 else 5
        for k in range(n):
            a = 2 * PI * k / n + e * 0.5
            b = (L * math.cos(a), L * math.sin(a), z + 0.16 * L)
            mb.sweep([(0, 0, z), (b[0] * 0.5, b[1] * 0.5, z + 0.02), b], 0.028, "TN_Bark", seg=4, r_end=0.008)
            for t in (0.22, 0.40, 0.58, 0.74, 0.88, 1.0):                # la branche est un plumeau : cartes inclinées de part et d'autre
                for s in (-1, 1):
                    p.append((b[0] * t, b[1] * t, z + 0.16 * L * t * t + 0.02))
                    d.append((-math.sin(a) * s * 0.85, math.cos(a) * s * 0.85, 0.8))
                    v.append((math.cos(a), math.sin(a), 0.45))
    rameaux(mb, "TN_Ram_Araucaria", p, d, 0.60, r, 1.5, 0.22, dresse=1.0, vers=v)


def faux_poivrier(mb, h=5.0):
    """Faux-poivrier : houppe ronde et longues mèches qui pendent."""
    from .g_plantes import arbre
    arbre(mb, "poivrier", h, (1.9, 1.9, 1.2), "TN_Ram_Poivrier", 1.4, 420, 0.80, pend=1.2, r0=0.17, branches=5, chaux=True)
    r = rnd_de("meches")
    items = []
    for i in range(170):                                                 # longues mèches : le rameau est posé la tête en bas
        a, q = i * 2.4, 0.9 + 1.0 * r.random()
        x, y, z = q * math.cos(a), q * math.sin(a), h - 0.9 - 0.6 * r.random()
        w, L = r.uniform(0.40, 0.55), r.uniform(0.9, 1.7)
        t = a + PI / 2 + r.uniform(-0.6, 0.6)
        c, s = math.cos(t), math.sin(t)
        R = [[(x + math.cos(a) * 0.10 * k - c * w / 2, y + math.sin(a) * 0.10 * k - s * w / 2, z - L * k), (x + math.cos(a) * 0.10 * k + c * w / 2, y + math.sin(a) * 0.10 * k + s * w / 2, z - L * k)] for k in (0.0, 0.5, 1.0)]
        u, v = r.choice(((0.0, 0.0), (0.5, 0.0), (0.0, 0.5), (0.5, 0.5)))
        n = (math.cos(a) * 0.9, math.sin(a) * 0.9, 0.3)
        items.append((R, (u, v, u + 0.5, v + 0.5), [[n, n]] * 3, r.uniform(0.35, 0.95)))
    mb.nappes(items, "TN_Ram_Poivrier")


def pergola_beton(mb, W=4.0, P=2.6):
    for x in (0.12, W - 0.12):
        for y in (-P + 0.12, -0.12):
            mb.box((x - 0.12, y - 0.12, 0), (x + 0.12, y + 0.12, 2.5), MUR)
    for y in (-P + 0.12, -0.12):
        mb.box((-0.3, y - 0.10, 2.5), (W + 0.3, y + 0.10, 2.78), MUR)
    for i in range(9):
        x = 0.05 + i * (W - 0.1) / 8
        mb.prism([(-P - 0.35, 2.86), (-P - 0.20, 2.78), (0.30, 2.78), (0.30, 2.98), (-P - 0.35, 2.98)], x - 0.05, x + 0.05, MUR, plane="YZ")


def pignon(mb, W=6.0):
    """Mur coupe-feu en pointe entre deux maisons."""
    mb.slab([(0, 0), (W, 0), (W, 0.5), (W / 2, 1.9), (0, 0.5)], 0.0, 0.25, "TN_Wall_Peeling")
    for s in (0, 1):
        x0, x1 = (0, W / 2) if s == 0 else (W, W / 2)
        brut(mb, [(x0, -0.05, 0.5), (x0, 0.30, 0.5), (x1, 0.30, 1.9), (x1, -0.05, 1.9), (x0, -0.05, 0.58), (x0, 0.30, 0.58), (x1, 0.30, 1.98), (x1, -0.05, 1.98)],
             [tuple(f if s == 0 else reversed(f)) for f in ((0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0))], "TN_Terracotta")


def sur_rambarde(mb, kind, W=2.0):
    """Ce que les habitants attachent au garde-corps (haut à z = 1)."""
    if kind == "Canisse":
        mb.sheet(0.0, W, [(-0.05, 0.05), (-0.05, 0.55), (-0.05, 1.05)], "TN_Reed", stepx=0.5, thick=0.015)
        for i in range(5):
            for z in (0.3, 0.9):
                x = 0.1 + i * (W - 0.2) / 4
                mb.sweep([(x, -0.065, z), (x + 0.02, -0.02, z + 0.02), (x, 0.02, z)], 0.004, "TN_Rope", seg=4)
        return
    if kind == "Tapis":
        rows = [[(x, y, z) for x in [0.1 + (W - 0.2) * j / 20 for j in range(21)]] for y, z in ((-0.07 - 0.03, 0.05), (-0.095, 0.25), (-0.09, 0.45), (-0.075, 0.68), (-0.05, 0.92), (0.0, 1.03), (0.05, 0.92), (0.06, 0.55))]
        onde = lambda x, y, z: y + (0.012 * math.sin(x * 7 + z * 3) + (0.016 * max(0.0, 1.0 - z) * (1 + math.sin(x * 10.5 + 1.3 * z)) if y < 0 else 0.0))
        rows = [[(x, onde(x, y, z), z + 0.012 * (z < 0.1) * (1 + math.sin(x * 5))) for x, y, z in q] for q in rows]
        mb.grid(rows, "TN_Rug", thick=0.012)
        for a, b, m in ((0.03, 0.10, "TN_Fabric_Linen"), (0.18, 0.23, "TN_Fabric_Blue"), (0.30, 0.33, "TN_Fabric_Linen"), (0.72, 0.75, "TN_Fabric_Linen"), (0.82, 0.87, "TN_Fabric_Blue")):
            y = lambda x, z: (-0.10 + 0.01 * (z - 0.05) / 0.4 if z < 0.45 else -0.09 + 0.04 * (z - 0.45) / 0.47) + 0.012 * math.sin(x * 7 + z * 3) + 0.016 * (1.0 - z) * (1 + math.sin(x * 10.5 + 1.3 * z)) - 0.010
            mb.grid([[(x, y(x, z), z) for x in [0.1 + (W - 0.2) * j / 20 for j in range(21)]] for z in (a, b)], m, thick=0.003)
        return
    pli(mb, 0.0, W, 0.05, 1.02, -0.05, "TN_Fabric_Green", amp=0.045, pinces=[i / 7 for i in range(8)], jeu=0.066)


def fanions(mb, W=5.0):
    r = rnd_de("fanions")
    z = lambda x: -0.45 * (1 - (2 * x / W) ** 2)
    pts = [(-W / 2 + W * i / 12, 0, z(-W / 2 + W * i / 12)) for i in range(13)]
    mb.sweep(pts, 0.004, "TN_Rope", seg=4)
    for i in range(20):
        x = -W / 2 + (i + 0.5) * W / 20
        m = ("TN_Fabric_Red", "TN_Fabric_White", "TN_Fabric_Blue", "TN_Fabric_White")[i % 4]
        dy = r.uniform(-0.05, 0.05)
        brut(mb, [(x - 0.09, 0, z(x - 0.09)), (x + 0.09, 0, z(x + 0.09)), (x, dy, z(x) - 0.24), (x - 0.09, 0.003, z(x - 0.09)), (x + 0.09, 0.003, z(x + 0.09)), (x, dy + 0.003, z(x) - 0.24)], [(0, 2, 1), (3, 4, 5)], m)


def store_dechire(mb, W=3.0):
    """Vieux store affaissé et déchiré : armature tordue, toile en lambeaux."""
    r = rnd_de("dechire")
    for x, dz in ((0.05, 0.0), (W - 0.05, -0.38)):
        mb.sweep([(x, 0, 0.0), (x, -0.5, -0.32 + dz * 0.4), (x, -0.95, -0.55 + dz)], 0.016, "TN_Rust", seg=6)
    mb.sweep([(0.0, -0.95, -0.55), (W * 0.45, -0.98, -0.66), (W, -0.95, -0.93)], 0.018, "TN_Rust", seg=6)
    mb.cyl((0, -0.03, 0.02), (W, -0.03, 0.02), 0.035, "TN_Rust", seg=8)
    x, L = 0.0, []
    while x < W - 0.1:
        x1 = min(W, x + r.uniform(0.28, 0.55))
        L.append((x, x1, r.choice((1.0, 1.0, 0.45, 0.7)), r.uniform(0, 6)))
        x = x1 + (0.0 if r.random() < 0.55 else 0.05)
    for no, (x, x1, t, g) in enumerate(L):                                # lambeaux : encore tenus à la barre, ou arrachés et pendants
        zb = lambda q: -0.55 - 0.38 * q / W
        def bout(u, v, x=x, x1=x1, t=t, g=g):
            q = x + (x1 - x) * u
            k = v * t * (1.0 if t == 1.0 else 0.82 + 0.10 * math.sin(9 * u + g) + 0.08 * math.sin(23 * u + g))
            return (q, -0.03 - 0.92 * k, 0.03 + (zb(q) - 0.03) * k)
        e = ts.nappe("lambeau", bout, lambda u, v, t=t: v == 0.0 or (t == 1.0 and v == 1.0), ampleur=(1.03, 1.03 if t == 1.0 else 1.0), ourlets="", raideur=0.8,
                     borne=lambda x: np.stack([x[:, 0], np.clip(x[:, 1], -0.95, -0.03), x[:, 2]], 1), souple=0.4 if t == 1.0 else 1.0)
        mb.tissu(e, "TN_Fabric_Stripes", part=(x1 - x) / W, vent=f"lambeau{no}")


def r_croix_cercles(mb, x0, z0, x1, z1, y):
    """Motif du portail : cercles et croix de fer."""
    n = max(2, round((x1 - x0) / 0.34))
    q = (x1 - x0) / n
    m = max(1, round((z1 - z0) / q))
    p = (z1 - z0) / m
    for j in range(m):
        for i in range(n):
            cx, cz = x0 + (i + 0.5) * q, z0 + (j + 0.5) * p
            if (i + j) % 2 == 0:
                R = min(p, q) / 2 - 0.01
                fer(mb, cercle(cx, cz, R, 40), 0.016, "TN_Metal_White", y=y, fin=0.35)
                for dx, dz in ((-1, 0), (1, 0), (0, -1), (0, 1)):                # point de soudure là où le rond touche les barres
                    if mb.lod == 0:
                        mb.dome((cx + dx * (R + 0.006), y - 0.005, cz + dz * (R + 0.006)), 0.0125, "TN_Metal_White", normal=(0, -1, 0), h=0.006, seg=6, steps=1)
            else:
                for s in (-1, 1):
                    mb.rod((x0 + i * q, y, cz - s * p / 2), (x0 + (i + 1) * q, y, cz + s * p / 2), 0.016, 0.016, "TN_Metal_White")
    for i in range(1, n):
        mb.rod((x0 + i * q, y, z0), (x0 + i * q, y, z1), 0.016, 0.016, "TN_Metal_White", step=0.4)


def build(kit):
    from .boundary import GATE_OPENINGS
    from .g_garde import _portail
    from .garages import build_family
    s = Atelier(kit, "StreetFurniture", etages="rue", placement="sidewalk")
    s("ATM_Wall", distributeur, ["atm", "facade", "cabossable"], placement="wall")
    s("Lamp_Saucer_H360", lampadaire_soucoupe, ["lamp", "light", "poteau"], boites=[((-0.08, -0.08, 0), (0.08, 0.08, 3.6))])
    s("Lamp_Floodlights_H900", mat_projecteurs, ["lamp", "light", "stadium", "poteau"], boites=[((-0.35, -0.35, 0), (0.35, 0.35, 0.3)), ((-0.1, -0.1, 0.3), (0.1, 0.1, 9.0))], poids=0.3)
    s("Barrier_Waterfront_W200", garde_eau, ["barrier", "port", "cabossable", "identity"], length=2.0, tileable=True)
    s("Bollard_StoneHat", plot_chapeau, ["bollard", "stone", "identity"])
    s("Bunting_W500", fanions, ["fabric", "party"], collision="none", placement="overhead")
    e = Atelier(kit, "Signs", etages="rue", placement="facade", vide=True)
    e("Roof_LetterFrame_W400", chassis_lettres, ["sign", "roof"], placement="roof_edge")
    e("FeatherFlag", oriflamme, ["sign", "fabric", "ecrasable"], placement="sidewalk", couleurs=teintes("TN_Fabric_White", "TN_Fabric_Red", "TN_Fabric_Blue"))
    e("Billboard_W400", panneau_pub, ["sign", "billboard", "light"], placement="sidewalk", boites=[((x - 0.1, 0, 0), (x + 0.1, 0.16, 5.4)) for x in (-1.3, 1.3)])
    e("GiantCan", canette, ["sign", "shop", "cabossable"], placement="sidewalk", couleurs=teintes("TN_Plastic_Red", "TN_Plastic_Green", "TN_Plastic_Yellow"))
    t = Atelier(kit, "Terrace", etages="rue", placement="terrace")
    t("Table_High", mange_debout, ["table", "ecrasable"])
    t("Seat_PlasticStack", pile_chaises, ["chair", "plastic", "ecrasable", "identity"])
    b = Atelier(kit, "Shops", etages="rdc", placement="shop")
    b("Fixture_Mannequin", mannequin, ["clothes", "ecrasable"], couleurs=teintes("TN_Fabric_Red", "TN_Fabric_Blue", "TN_Fabric_Green", "TN_Fabric_Black"))
    b("Fixture_FirewoodBundles", fagots, ["bakery", "wood", "identity"])
    d = Atelier(kit, "Details", placement="wall")
    d("ExhaustDuct_Zinc_H400", gaine_zinc, ["duct", "kitchen", "cabossable"])
    f = Atelier(kit, "BoundaryWalls", etages="rue", placement="property_line")
    f("StarBlocks", mur_etoiles, ["masonry", "claustra", "identity"], length=2.0, tileable=True)
    f("StonePortholes", mur_hublots, ["masonry", "stone", "claustra"], length=2.0, tileable=True)
    p = Atelier(kit, "Plants", etages="rue", placement="ground")
    tr = lambda q, h: [((-q, -q, 0), (q, q, h))]
    p("Tree_Cypress_H600", cypres, ["plante", "tree"], boites=tr(0.35, 5.0), height=6.0)
    p("Tree_Araucaria_H900", araucaria, ["plante", "tree", "seafront", "identity"], boites=tr(0.2, 8.0), height=9.0, poids=0.4)
    p("Tree_FalsePepper_H500", faux_poivrier, ["plante", "tree"], boites=tr(0.2, 2.5), height=5.0)
    r = Atelier(kit, "RoofStructures", etages="toit", placement="roof")
    r("Pergola_Concrete_W400", pergola_beton, ["pergola", "concrete"], boites=[((x - 0.12, y - 0.12, 0), (x + 0.12, y + 0.12, 2.5)) for x in (0.12, 3.88) for y in (-2.48, -0.12)])
    r("FireWall_Gable_W600", pignon, ["wall", "gable", "old"], length=6.0)
    g = Atelier(kit, "Railings", placement="railing", zone="balcon", collision="none")
    g("Cover_Reed_W200", lambda mb: sur_rambarde(mb, "Canisse"), ["cover", "reed", "nappe", "identity"], length=2.0)
    g("Cover_Rug_W200", lambda mb: sur_rambarde(mb, "Tapis"), ["cover", "rug", "nappe", "identity"], length=2.0)
    g("Cover_Tarp_W200", lambda mb: sur_rambarde(mb, "Bache"), ["cover", "tarp", "nappe"], length=2.0, couleurs=teintes("TN_Fabric_Green", "TN_Fabric_Blue", "TN_Fabric_Beige"))
    a = Atelier(kit, "Awnings", etages="rdc", placement="facade", standing="pauvre")
    a("Torn_W300", store_dechire, ["awning", "old", "ruin"], collision="none", couleurs=teintes("TN_Fabric_Stripes", "TN_Fabric_Red", "TN_Fabric_Beige"))
    u = Atelier(kit, "Ruins", etages="rdc", placement="ruin", standing="pauvre")
    u("ShedFrame_W600", hangar_ruine, ["ruin", "roof"], boites=[((x - 0.12, y - 0.12, 0), (x + 0.12, y + 0.12, 3.2)) for x in (0.0, 6.0) for y in (0.0, 3.0)])
    build_family(kit, "Gates", [("DoubleCircles", _portail(r_croix_cercles, "TN_Metal_White", 2), ["GD300x200"], ["gate", "double", "car", "white", "circles", "identity"])], interior_depth=0.0, openings=GATE_OPENINGS)
