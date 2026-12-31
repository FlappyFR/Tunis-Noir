"""Clôtures et petits éléments de rue du deuxième relevé (docs/VARIETE_BATIMENTS.md, section 9)."""
import math

from .aides import fer, rnd_de, tuiles_canal, volute
from .boundary import SEGL, WT, _coping
from .neuf import Atelier, ancre, teintes

PI = math.pi
MUR, TRIM, D, BL = "TN_WallPaint", "TN_Plaster_Trim", "TN_Metal_Dark", "TN_Paint_White"
J, G = "TN_Metal_Yellow", "TN_Metal_Galva"


def mur_croix(mb):
    """Muret portant deux panneaux de béton moulé : un X et son disque dans un cadre."""
    mb.box((0, -WT / 2, 0), (SEGL, WT / 2, 0.62), MUR)
    n, z0, z1 = 2, 0.62, 1.46
    e = SEGL / n
    for i in range(n):
        a, b = i * e, (i + 1) * e
        cx, cz = (a + b) / 2, (z0 + z1) / 2
        for g, d in (((a, z0), (a + 0.07, z1)), ((b - 0.07, z0), (b, z1)), ((a + 0.07, z0), (b - 0.07, z0 + 0.06)), ((a + 0.07, z1 - 0.06), (b - 0.07, z1))):
            mb.box((g[0], -0.07, g[1]), (d[0], 0.07, d[1]), BL)
        for sx in (-1, 1):
            for sz in (-1, 1):
                u, v = cx + sx * (e / 2 - 0.075), cz + sz * ((z1 - z0) / 2 - 0.065)
                L = math.hypot(u - cx, v - cz)
                k = 0.125 / L
                mb.beam((cx + (u - cx) * k, 0, cz + (v - cz) * k), (u, 0, v), 0.065, 0.085, BL)
        mb.cyl((cx, -0.055, cz), (cx, 0.055, cz), 0.150, BL, seg=28)
        for s in (-1, 1):
            mb.dome((cx, s * 0.055, cz), 0.085, BL, normal=(0, s, 0), h=0.030, seg=18, steps=3)
    _coping(mb, SEGL, z1)


def mur_grille_volutes(mb):
    """Muret bas et grille noire : volutes adossées en S entre des barreaux droits à pointe."""
    mb.box((0, -WT / 2, 0), (SEGL, WT / 2, 0.55), MUR)
    _coping(mb, SEGL, 0.55)
    z0, z1 = 0.61, 1.36
    for z in (z0 + 0.07, z1 - 0.12):
        mb.box((0, -0.018, z), (SEGL, 0.018, z + 0.012), D)
    n = 5
    e = SEGL / n
    b, h = z0 + 0.082, z1 - 0.12
    for i in range(n):
        for x in (i * e + 0.007, (i + 0.5) * e + 0.007):                        # un barreau à pointe par travée, un court entre deux S
            haut = z1 if x < i * e + 0.1 else h
            mb.rod((x, 0, z0), (x, 0, haut), 0.014, 0.014, D)
            if haut == z1:
                mb.prism([(x - 0.015, z1), (x + 0.015, z1), (x, z1 + 0.080)], -0.007, 0.007, D, plane="XZ")
        c, m = (b + h) / 2, (h - b) / 2
        for k, s in ((0.25, 1), (0.75, -1)):                                    # deux S en miroir de part et d'autre du barreau court
            x, r = (i + k) * e + 0.007, 0.062
            P = []
            for q in range(27):                                                 # demi-S : enroulement serré au bout, qui se détend vers le milieu
                u = q / 26
                a, rr = PI * (2.25 - 2.25 * u), r * (0.30 + 0.70 * u)
                P.append((x + s * rr * math.cos(a), c + m - r - 0.004 + rr * math.sin(a)))
            S = P + [(x + s * r * (1 - 0.6 * w), c + (m - r - 0.004) * (1 - w)) for w in (0.45, 0.8)]
            S = S + [(2 * x - px, 2 * c - pz) for px, pz in reversed(S)]
            fer(mb, S, 0.011, D, y=-0.006, d=0.012)


def mur_crete_tuiles(mb, H=1.75):
    """Mur enduit à crête de tuiles vertes sur deux pentes, bande de faïence à hauteur des yeux."""
    mb.box((0, -WT / 2, 0), (SEGL, WT / 2, H), MUR)
    for s in (-1, 1):
        mb.box((0, min(s * WT / 2, s * (WT / 2 + 0.012)), H - 0.52), (SEGL, max(s * WT / 2, s * (WT / 2 + 0.012)), H - 0.28), "TN_Tile_Deco")
    mb.prism([(-WT / 2 - 0.10, H), (WT / 2 + 0.10, H), (WT / 2 + 0.10, H + 0.025), (0.0, H + 0.135), (-WT / 2 - 0.10, H + 0.025)], 0.0, SEGL, TRIM, plane="YZ")
    for s in (-1, 1):
        tuiles_canal(mb, SEGL, (s * (WT / 2 + 0.13), H + 0.018), (0.0, H + 0.150), "TN_Tile_Green", pas=0.20, rangs=1, R=0.058, graine=f"crete{s}", arc=11)
    mb.sweep([(SEGL * i / 8, 0, H + 0.158) for i in range(9)], 0.045, "TN_Tile_Green", seg=16)


def arceau(mb):
    """Arceau de trottoir contre le stationnement : tube cintré peint, traverse, platines boulonnées."""
    r, w, h = 0.13, 0.80, 0.80
    P = [(-w / 2, 0, 0.0), (-w / 2, 0, h - r)] + [(-w / 2 + r - r * math.cos(PI / 2 * k / 7), 0, h - r + r * math.sin(PI / 2 * k / 7)) for k in range(1, 7)]
    P += [(-w / 2 + r, 0, h), (w / 2 - r, 0, h)] + [(w / 2 - r + r * math.sin(PI / 2 * k / 7), 0, h - r + r * math.cos(PI / 2 * k / 7)) for k in range(1, 7)] + [(w / 2, 0, h - r), (w / 2, 0, 0.0)]
    mb.sweep(P, 0.024, J, seg=14)
    mb.cyl((-w / 2, 0, 0.38), (w / 2, 0, 0.38), 0.015, J, seg=10)
    for s in (-1, 1):
        x = s * w / 2
        mb.box((x - 0.065, -0.065, 0.0), (x + 0.065, 0.065, 0.010), G)
        for u in (-1, 1):
            mb.cyl((x + u * 0.046, u * 0.046, 0.010), (x + u * 0.046, u * 0.046, 0.022), 0.010, G, seg=6)


def borne_jaune(mb):
    """Borne d'acier jaune à bandes noires, remplie de béton, platine au pied."""
    r = 0.070
    mb.cyl((0, 0, 0), (0, 0, 0.012), 0.12, G, seg=20)
    for z0, z1, m in ((0.012, 0.42, J), (0.42, 0.52, "TN_Plastic_Black"), (0.52, 0.66, J), (0.66, 0.76, "TN_Plastic_Black"), (0.76, 0.90, J)):
        mb.lathe([(r + (0.0008 if m != J else 0), z0), (r + (0.0008 if m != J else 0), z1)], m, seg=22, cap0=False, cap1=False)
    mb.dome((0, 0, 0.90), r, J, normal=(0, 0, 1), h=0.035, seg=22, steps=4)


def avaloir(mb):
    """Avaloir de caniveau : bouche ouverte sous une dalle de béton et grille de fonte à barreaux, dans son cadre."""
    W, B = 0.90, "TN_Concrete"
    mb.box((0, 0.02, 0.02), (W, 0.42, 0.16), B)                                 # dalle du trottoir
    mb.box((0, 0.02, -0.16), (0.10, 0.42, 0.02), B)
    mb.box((W - 0.10, 0.02, -0.16), (W, 0.42, 0.02), B)
    mb.box((0.10, 0.34, -0.16), (W - 0.10, 0.42, 0.02), "TN_Plastic_Black")
    a, b, y0, y1 = 0.10, W - 0.10, -0.42, 0.02
    for g, d in (((a, y0), (b, y0 + 0.035)), ((a, y1 - 0.035), (b, y1)), ((a, y0 + 0.035), (a + 0.035, y1 - 0.035)), ((b - 0.035, y0 + 0.035), (b, y1 - 0.035))):
        mb.box((g[0], g[1], -0.05), (d[0], d[1], 0.0), "TN_Metal_Dark")
    n = 12
    for i in range(n):
        x = a + 0.035 + (b - a - 0.07) * (i + 0.5) / n
        mb.box((x - 0.013, y0 + 0.035, -0.040), (x + 0.013, y1 - 0.035, -0.004), "TN_Metal_Dark")
    mb.box((a + 0.035, (y0 + y1) / 2 - 0.014, -0.045), (b - 0.035, (y0 + y1) / 2 + 0.014, -0.012), "TN_Metal_Dark")
    mb.box((a, y0, -0.16), (b, y1, -0.15), "TN_Plastic_Black")
    for g, d in (((a - 0.06, y0 - 0.06), (b + 0.06, y0)), ((a - 0.06, y0), (a, y1)), ((b, y0), (b + 0.06, y1))):      # parois de la fosse et margelle à fleur de chaussée
        mb.box((g[0], g[1], -0.16), (d[0], d[1], 0.0), B)


def bordure_peinte(mb, L=2.0):
    """Bordure de trottoir rouge et blanche : pierres d'un demi-mètre, un peu décalées."""
    r = rnd_de("bordure")
    for i in range(4):
        a, b, d = i * L / 4, (i + 1) * L / 4, r.uniform(-0.004, 0.004)
        mb.prism([(0.075 + d, 0.0), (0.075 + d, 0.15), (-0.045 + d, 0.15), (-0.066 + d, 0.142), (-0.075 + d, 0.120), (-0.080 + d, 0.0)], a + 0.003, b - 0.003, "TN_Paint_Red" if i % 2 else BL, plane="YZ")


def panneau_direction(mb):
    """Panneau de direction en flèche, deux lames vierges sur un mât : le jeu y écrit les lieux."""
    mb.cyl((0, 0, 0), (0, 0, 2.95), 0.030, G, seg=14)
    mb.dome((0, 0, 2.95), 0.030, G, normal=(0, 0, 1), h=0.012, seg=14, steps=2)
    A = []
    for k, (z, s, m) in enumerate(((2.62, 1, "TN_Paint_Blue"), (2.26, -1, "TN_Paint_White"))):
        F = lambda x0, x1, p, h: [(x0, z - h), (x1, z - h), (x1 + p, z), (x1, z + h), (x0, z + h)]
        fx = lambda P: [(s * x, q) for x, q in P][::s]
        mb.prism(fx(F(-0.22, 0.98, 0.16, 0.145)), -0.050, -0.044, "TN_Paint_White" if k == 0 else "TN_Paint_Blue", plane="XZ")
        mb.prism(fx(F(-0.205, 0.974, 0.142, 0.130)), -0.0525, -0.050, m, plane="XZ")
        for q in (-0.08, 0.08):                                                 # rails et colliers derrière la lame
            mb.box((-0.045, -0.044, z + q - 0.014), (0.045, 0.034, z + q + 0.014), G)
        A.append(ancre(f"Texte_{k + 1}", "sign_text", (s * 0.40, -0.054, z), width=1.05, height=0.20))
    return A


def build(kit):
    m = Atelier(kit, "BoundaryWalls", etages="rue", placement="property_line")
    m("DiscCross_H152_W200", mur_croix, ["boundary", "wall", "claustra", "identity"], length=2.0, tileable=True)
    m("LowScrollGrille_W200", mur_grille_volutes, ["boundary", "railing", "scroll"], length=2.0, tileable=True)
    m("GreenRidge_H190_W200", mur_crete_tuiles, ["boundary", "wall", "tiles", "ceramic", "identity"], length=2.0, tileable=True)
    s = Atelier(kit, "StreetFurniture", etages="rue", placement="sidewalk")
    s("Barrier_SidewalkHoop", arceau, ["barrier", "cabossable"], couleurs=teintes(J, "TN_Metal_White", "TN_Metal_Dark", "TN_Metal_Red"))
    s("Bollard_Yellow", borne_jaune, ["bollard", "steel", "cabossable"])
    s("Drain_KerbInlet", avaloir, ["drain", "gutter", "concrete"], placement="kerb")
    s("Kerb_RedWhite_W200", bordure_peinte, ["kerb", "painted", "identity"], placement="kerb", length=2.0, tileable=True)
    s("Sign_Direction", panneau_direction, ["sign", "road", "poteau", "cabossable"], vide=True)
