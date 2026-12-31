"""Détails de façade. Pivot : point de contact avec le mur (x centré, y = 0, z = bas),
l'objet s'étend vers -Y (extérieur). Exceptions notées dans les métadonnées."""
import math
import random

import traces
from .core import MB, arc_points
from .roofs import dish


def groupe_clim(mb, w, h, d, fer):
    """Groupe extérieur : caisson de tôle peinte aux coins ronds, capot rapporté, bouche ronde avec son hélice au fond et sa grille de fils devant, équerres boulonnées, tuyaux isolés tenus au mur."""
    B, G, N = "TN_Metal_Clim", "TN_Metal_Galva", "TN_Plastic_Black"
    y1, y0 = -0.12, -0.12 - d                                              # dos, face
    z0, z1 = 0.066, 0.04 + h
    X, r = w / 2, 0.028
    yf = y0 + 0.004                                                        # la tôle est en retrait sous le capot
    zc = z0 + (z1 - z0) * 0.49
    R = min(0.235, (z1 - z0) / 2 - 0.055)
    xc = -X + R + 0.055
    # flancs : du dos au bord de la face, coin rond compris
    for s in (-1, 1):
        prof = [(s * (X - 0.003), y1)] + [(s * (X - 0.003 - r + r * math.cos(a)), yf + r - r * math.sin(a)) for a in [math.pi / 2 * i / 4 for i in range(5)]]
        rg = prof if s > 0 else prof
        rg = rg[::-1] if s > 0 else rg
        mb.grid([[(x, y, z) for x, y in rg] for z in (z0, z1 - 0.024)], B)
    a0, a1, b0, b1 = -X + 0.003 + r, X - 0.003 - r, z0, z1 - 0.024
    # face percée d'un rond : l'anneau rejoint le rectangle, sans coupe inutile
    n = 88 if mb.lod == 0 else 20
    C = [(xc + R * math.cos(2 * math.pi * i / n), zc + R * math.sin(2 * math.pi * i / n)) for i in range(n)]
    x2 = xc + R + 0.030

    def bord(i):
        a = 2 * math.pi * i / n
        c, s = math.cos(a), math.sin(a)
        t = min([((x2 if c > 0 else a0) - xc) / c] if abs(c) > 1e-6 else [9e9])
        u = ((b1 if s > 0 else b0) - zc) / s if abs(s) > 1e-6 else 9e9
        k = min(t, u)
        return (xc + c * k, zc + s * k)
    V, F4 = [(x, yf, z) for x, z in C] + [(*(bord(i)[0:1]), yf, bord(i)[1]) for i in range(n)], []
    for i in range(n):
        F4.append((n + i, n + (i + 1) % n, (i + 1) % n, i))
    coins = {}
    for cx, cz in ((x2, b1), (a0, b1), (a0, b0), (x2, b0)):               # les quatre coins du rectangle
        a = math.atan2(cz - zc, cx - xc) % (2 * math.pi)
        i = int(a / (2 * math.pi) * n) % n
        V.append((cx, yf, cz))
        F4.append((n + i, len(V) - 1, n + (i + 1) % n))
    mb.raw(V, F4, [B] * len(F4))
    mb.box((x2, yf, b0), (a1, yf + 0.012, b1), B)                          # panneau de droite, emboîté : il se démonte pour l'entretien
    mb.box((x2 + 0.030, yf - 0.004, b0 + (b1 - b0) * 0.52), (a1 - 0.012, yf, b1 - 0.045), B)
    for i in range(5):                                                     # ouïes embouties
        z = b0 + 0.075 + i * 0.036
        mb.box((x2 + 0.036, yf - 0.0012, z - 0.012), (a1 - 0.018, yf, z), N, lod_max=0)      # la fente, noire
        mb.prism([(x2 + 0.034, z), (a1 - 0.016, z), (a1 - 0.022, z + 0.013), (x2 + 0.040, z + 0.013)], yf - 0.009, yf, B, lod_max=0)      # la lèvre emboutie qui la couvre
    # bouche : lèvre roulée, fourreau, fond noir, hélice, grille
    L = lambda q, y: [(xc + q * math.cos(2 * math.pi * i / n), y, zc + q * math.sin(2 * math.pi * i / n)) for i in range(n + 1)]
    mb.grid([L(R + 0.016, yf), L(R + 0.010, yf - 0.007), L(R + 0.001, yf - 0.006), L(R - 0.004, yf + 0.010), L(R - 0.004, yf + 0.095)], B)
    yb = yf + 0.095
    mb.raw(L(R - 0.004, yb)[:n], [tuple(range(n - 1, -1, -1))], ["TN_Metal_Dark"])
    mb.cyl((xc, yb, zc), (xc, yf + 0.030, zc), 0.048, N, seg=12)
    for k in range(3):                                                     # pales vrillées
        P = []
        for i, q in enumerate((0.045, 0.45 * R, 0.80 * R, 0.93 * R)):
            m, o = math.radians(120 * k + 18), (0.42, 0.46, 0.44, 0.34)[i]
            P.append([(xc + q * math.cos(m + o * t), yf + 0.060 - 0.026 * t, zc + q * math.sin(m + o * t)) for t in (-1, 0, 1)])
        mb.grid(P, N, thick=0.003, lod_max=0)
        mb.grid([[p[0], p[0], p[2]] for p in (P[0], P[0], P[-1], P[-1])], N, lod_min=1)
    g = R + 0.002
    q = 8 if mb.lod == 0 else 2                                            # fils soudés en coupole : la grille a du ventre, même vue de côté
    mb.nappes([([[(xc + g * (2 * i / q - 1), yf - 0.012 - 0.008 * max(0.0, 1 - (2 * i / q - 1) ** 2 - (2 * j / q - 1) ** 2), zc + g * (2 * j / q - 1)) for i in range(q + 1)] for j in range(q + 1)], (0.012, 0.012, 0.988, 0.988), False, 0.5)], "TN_Grille_Ventilo")
    mb.box((-X, y0, z1 - 0.026), (X, y1, z1), B)                           # capot, il déborde de la tôle
    mb.box((-X + 0.004, y0 + 0.002, z0 - 0.022), (X - 0.004, y1, z0 + 0.004), B)      # bac
    mb.box((-X + 0.012, y1 - 0.010, z0), (X - 0.012, y1 - 0.004, z1 - 0.026), "TN_Metal_Dark")      # serpentin, côté mur
    for x, z in ((a0 + 0.012, b0 + 0.014), (a0 + 0.012, b1 - 0.014), (x2 + 0.014, b1 - 0.014), (x2 + 0.014, b0 + 0.014), (a1 - 0.010, b1 - 0.014), (a1 - 0.010, b0 + 0.014)):
        mb.cyl((x, yf + 0.001, z), (x, yf - 0.0035, z), 0.006, G, seg=6, lod_max=0)
    # équerres : bras, montant, jambe de force, boulons, patins
    for x in (-X + 0.12, X - 0.12):
        mb.box((x - 0.021, y0 - 0.02, 0.0), (x + 0.021, 0.0, 0.034), fer)
        mb.box((x - 0.021, -0.034, -0.30), (x + 0.021, 0.0, 0.0), fer)
        mb.beam((x, -0.020, -0.25), (x, y0 + 0.055, 0.004), 0.030, 0.026, fer)
        for y in (y0 + 0.045, y1 - 0.045):
            mb.box((x - 0.030, y - 0.026, 0.034), (x + 0.030, y + 0.026, z0 - 0.022), "TN_Rubber", lod_max=1)
        for z in (-0.265, -0.06):
            mb.cyl((x, -0.034, z), (x, -0.045, z), 0.010, G, seg=6, lod_max=0)
    # liaisons : deux tubes sous mousse et un câble, du robinet au mur, puis le long du mur sous des colliers
    xt = X - 0.055
    for k, (q, e, mat) in enumerate(((0.0, 0.0185, "TN_Plastic_White"), (0.038, 0.0135, "TN_Plastic_White"), (-0.028, 0.006, N))):
        x = xt - q
        o = [0.004 * math.sin(2.1 * i + 1.7 * k) for i in range(9)]
        P = [(x, y1 + 0.004, 0.185 + 0.045 * k), (x, -0.075, 0.180 + 0.040 * k), (x + 0.004, -0.042, 0.150 + 0.03 * k), (x, -0.004 - e, 0.085 + 0.02 * k)]
        P += [(x + o[i], -0.003 - e, z) for i, z in enumerate((-0.10, -0.33, -0.56, -0.72))]
        P += [(x + o[5], -0.020 - e, -0.80), (x + o[5], -0.040 - e, -0.86), (x + o[5], -0.036 - e, -0.905), (x + o[5], -0.012, -0.922), (x + o[5], 0.0, -0.924)]      # coude bien visible : les tubes rentrent dans le mur
        mb.sweep(P, e, mat, seg=8)
    for z in (-0.06, -0.40, -0.72):
        mb.box((xt - 0.062, -0.046, z), (xt + 0.040, 0.0, z + 0.018), G, lod_max=1)
    c, q = xt - 0.010, 0.085                                               # trou rebouché au mortier : une galette irrégulière, bombée là où les tubes entrent
    A = [(c + q * (0.86 + 0.14 * math.sin(2.3 * i + 0.7)) * math.cos(2 * math.pi * i / 14), -0.918 + 0.079 * (0.88 + 0.12 * math.sin(3.1 * i)) * math.sin(2 * math.pi * i / 14)) for i in range(14)]
    mb.raw([(x, 0.0, z) for x, z in A] + [(c + 0.62 * (x - c), -0.020, -0.918 + 0.62 * (z + 0.918)) for x, z in A] + [(c, -0.026, -0.918)],
           [(i, (i + 1) % 14, 14 + (i + 1) % 14, 14 + i) for i in range(14)] + [(14 + i, 14 + (i + 1) % 14, 28) for i in range(14)], ["TN_Concrete"] * 28, lod_max=1)
    r = random.Random("clim%.2f" % w)                                      # coulures posées sur la tôle : sous les ouïes, le panneau et les vis, là où l'eau s'arrête puis repart
    mb.box((xt - 0.060, y1 - 0.006, 0.150), (xt + 0.030, y1 + 0.006, 0.310), G, lod_max=0)      # platine des robinets
    mb.box((a1 - 0.105, yf - 0.0046, b1 - 0.150), (a1 - 0.030, yf - 0.0036, b1 - 0.075), "TN_Alu_Frame", lod_max=0)      # plaque du fabricant, muette : un bandeau bleu, aucun nom
    mb.box((a1 - 0.101, yf - 0.0052, b1 - 0.106), (a1 - 0.034, yf - 0.0045, b1 - 0.080), "TN_Plastic_Blue", lod_max=0)
    S = [(x2 + 0.034 + (a1 - x2 - 0.050) * u, yf - 0.0008, b0 + 0.075 + i * 0.036, r.uniform(0.010, 0.019), r.uniform(0.09, 0.15)) for i, u in ((4, 0.55), (3, 0.80), (1, 0.38), (1, 0.62), (0, 0.86), (0, 0.22))]
    S += [(x2 + 0.030 + (a1 - x2 - 0.042) * u, yf - 0.0008, b0 + (b1 - b0) * 0.52, r.uniform(0.016, 0.026), r.uniform(0.09, 0.15)) for u in (0.105, 0.44, 0.93)]      # sous les deux coins du panneau, où l'eau s'accroche
    S += [(x, yf - 0.0008, z, 0.016, r.uniform(0.06, 0.13)) for x, z in ((a0 + 0.012, b1 - 0.018), (x2 + 0.014, b1 - 0.018), (a1 - 0.010, b1 - 0.018))]
    S += [(xc + R * 0.5, yf - 0.0008, zc - R * 0.90, 0.026, 0.11)]
    return S


def build(kit):
    add = lambda v, mb, tags, meta=None: kit.add("Details", v, mb, tags=["detail"] + tags, meta=meta or {})

    # --- Climatiseurs (unités extérieures split) -------------------------- #
    for name, (w, h, d) in (("AC_Split_Small", (0.78, 0.55, 0.28)), ("AC_Split_Large", (0.95, 0.7, 0.34))):
        mb = MB()
        S = groupe_clim(mb, w, h, d, "TN_Metal_Galva" if "Small" in name else "TN_Metal_Grey")
        traces.SUR_PIECE["DET_" + name] = S
        add(name, mb, ["ac", "split", "wall_mounted"], dict(min_height=1.8, needs_clear_width=w + 0.2))

    # Climatiseur de fenêtre (caisson traversant, posé sur l'appui)
    mb = MB()
    mb.box((-0.325, -0.425, 0.0), (0.325, 0.1, 0.415), "TN_Metal_White")                 # caisson de tôle
    mb.rbox((-0.33, -0.45, 0), (0.33, -0.42, 0.42), "TN_Plastic_White", r=0.018, seg=4)     # façade moulée
    mb.box((-0.30, -0.4515, 0.045), (0.155, -0.4485, 0.30), "TN_Plastic_Black")           # reprise d'air : ailettes inclinées devant un fond noir
    for i in range(12):
        z = 0.052 + i * 0.0205
        mb.prism([(-0.452, z), (-0.459, z + 0.003), (-0.459, z + 0.012), (-0.452, z + 0.015)], -0.30, 0.155, "TN_Plastic_White", plane="YZ", lod_max=1)
    mb.box((-0.30, -0.4515, 0.325), (0.155, -0.4485, 0.39), "TN_Plastic_Black")           # soufflage : volets debout
    for i in range(9):
        x = -0.285 + i * 0.053
        mb.box((x, -0.460, 0.325), (x + 0.006, -0.451, 0.39), "TN_Plastic_White", lod_max=1)
    mb.box((-0.30, -0.459, 0.354), (0.155, -0.455, 0.360), "TN_Plastic_White", lod_max=1)
    mb.rbox((0.18, -0.4545, 0.05), (0.305, -0.449, 0.385), "TN_Metal_Grey", r=0.008)       # commandes : deux boutons crantés et leur index, voyant
    for z in (0.305, 0.205):
        mb.cyl((0.2425, -0.4545, z), (0.2425, -0.472, z), 0.026, "TN_Plastic_Black", seg=16)
        mb.box((0.2395, -0.4745, z - 0.004), (0.2455, -0.471, z + 0.024), "TN_Plastic_White", lod_max=0)
        for k in range(7):
            a = math.pi * (k / 6 * 1.4 - 0.2)
            mb.box((0.2425 + 0.036 * math.cos(a) - 0.0015, -0.4552, z + 0.036 * math.sin(a) - 0.0015), (0.2425 + 0.036 * math.cos(a) + 0.0015, -0.4545, z + 0.036 * math.sin(a) + 0.0015), "TN_Plastic_White", lod_max=0)
    mb.cyl((0.2425, -0.4545, 0.10), (0.2425, -0.457, 0.10), 0.005, "TN_Plastic_Red", seg=8, lod_max=0)
    for s in (-1, 1):                                                                  # ouïes de côté et vis du caisson
        for i in range(8):
            mb.box((s * 0.325 - 0.0015, -0.33 + i * 0.03, 0.12), (s * 0.325 + 0.0015, -0.318 + i * 0.03, 0.30), "TN_Plastic_Black", lod_max=0)
    mb.sweep([(-0.20, -0.36, 0.0), (-0.20, -0.36, -0.05), (-0.20, -0.30, -0.10), (-0.20, -0.08, -0.13), (-0.20, -0.02, -0.33)], 0.007, "TN_Plastic_White", seg=8)      # évacuation d'eau
    mb.beam((-0.25, -0.02, -0.35), (-0.25, -0.43, 0.0), 0.03, 0.03, "TN_Metal_Galva")
    mb.beam((0.25, -0.02, -0.35), (0.25, -0.43, 0.0), 0.03, 0.03, "TN_Metal_Galva")
    add("AC_Window", mb, ["ac", "window_unit", "old"], dict(placement="window_sill", min_wear=0.3))

    # --- Paraboles / antennes murales ------------------------------------ #
    for name, r in (("Dish_Wall_Small", 0.3), ("Dish_Wall_Large", 0.42)):
        mb = MB()
        mb.rbox((-0.08, -0.02, -0.08), (0.08, 0.0, 0.08), "TN_Metal_Galva", r=0.015)
        mb.cyl((0, -0.01, 0.0), (0, -0.35, 0.0), 0.022, "TN_Metal_Galva", seg=12)
        for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):                  # chevilles
            mb.dome((sx * 0.06, -0.02, sz * 0.06), 0.008, "TN_Metal_Galva", seg=6, steps=1)
        dish(mb, (0, -0.45, 0.05), r)
        add(name, mb, ["satellite", "dish", "wall_mounted"], dict(pivot="center_of_bracket"))

    # --- Câbles ---------------------------------------------------------- #
    mb = MB()
    for i, dx in enumerate((-0.02, 0.0, 0.022)):
        mb.cyl((dx, -0.02 - 0.004 * i, 0.0), (dx, -0.02 - 0.004 * i, 3.0), 0.006, "TN_Plastic_Black", seg=6)
    for z in (0.3, 1.3, 2.3):
        mb.box((-0.04, -0.035, z), (0.045, 0.0, z + 0.02), "TN_Plastic_Black")
    add("Cable_Vertical_3m", mb, ["cable", "electric", "tileable"], dict(length=3.0, axis="Z"))

    mb = MB()
    for i, dz in enumerate((0.0, 0.02, 0.038)):
        mb.cyl((0.0, -0.02, dz), (3.0, -0.02, dz), 0.006, "TN_Plastic_Black", seg=6)
    for x in (0.4, 1.4, 2.4):
        mb.box((x, -0.035, -0.015), (x + 0.02, 0.0, 0.055), "TN_Plastic_Black")
    add("Cable_Horizontal_3m", mb, ["cable", "electric", "tileable"], dict(length=3.0, axis="X", pivot="start"))

    mb = MB()
    pts = [(x, -0.3, -0.45 * (1 - ((x - 1.5) / 1.5) ** 2)) for x in [i * 0.125 for i in range(25)]]
    mb.polyline(pts, 0.012, "TN_Plastic_Black")
    pts2 = [(x, -0.33, 0.05 - 0.35 * (1 - ((x - 1.5) / 1.5) ** 2)) for x in [i * 0.125 for i in range(25)]]
    mb.polyline(pts2, 0.01, "TN_Plastic_Black")
    for x in (0.0, 3.0):
        s = 1 if x == 0 else -1
        mb.box((x - 0.03, -0.008, -0.05), (x + 0.03, 0.0, 0.09), "TN_Metal_Galva")      # platine vissée, bras cintré, deux isolateurs
        mb.sweep([(x, -0.006, -0.03), (x, -0.16, -0.028), (x, -0.30, -0.010), (x, -0.335, 0.03), (x, -0.33, 0.07)], 0.009, "TN_Metal_Galva", seg=8)
        for y, z in ((-0.30, -0.012), (-0.33, 0.045)):
            with mb.at(x, y, z, ry=90 * s):
                mb.lathe([(0.010, -0.022), (0.021, -0.018), (0.021, -0.006), (0.013, 0.0), (0.021, 0.006), (0.021, 0.018), (0.010, 0.022)], "TN_Ceramic_White", seg=12)
    add("Cable_Sagging_3m", mb, ["cable", "electric", "sag"], dict(length=3.0, pivot="start"))

    # --- Tuyaux / gaines ------------------------------------------------- #
    mb = MB()
    mb.cyl((0, -0.07, 0), (0, -0.07, 3.0), 0.05, "TN_Plastic_White", seg=12)
    for z in (0.5, 2.0):
        mb.box((-0.06, -0.025, z), (0.06, 0.0, z + 0.03), "TN_Metal_Galva")
        mb.box((-0.055, -0.13, z), (0.055, -0.02, z + 0.03), "TN_Metal_Galva")
    add("DrainPipe_3m", mb, ["pipe", "drain", "tileable"], dict(length=3.0, axis="Z"))

    mb = MB()
    mb.sweep([(0, -0.07, 0.0), (0, -0.07, 0.13), (0, -0.078, 0.175), (0, -0.105, 0.215), (0, -0.365, 0.435), (0, -0.392, 0.475), (0, -0.4, 0.52), (0, -0.4, 0.8)], 0.05, "TN_Plastic_White", seg=12)      # un seul tube, coudes arrondis
    add("DrainPipe_Offset", mb, ["pipe", "drain", "elbow"], dict(height=0.8))

    mb = MB()
    with mb.at(0, 0, 0, rx=97.6):                                          # tube creux : l'eau en sort
        mb.lathe([(0.045, 0.0), (0.045, 0.454), (0.038, 0.454), (0.038, 0.16)], "TN_Plastic_White", seg=16, cap1=False)
        mb.lathe([(0.0379, 0.17), (0.0, 0.171)], "TN_Plastic_Black", seg=16, cap0=False, cap1=False)
    add("Gargoyle_Spout", mb, ["pipe", "roof_drain", "spout"], dict(placement="parapet_base"))

    mb = MB()
    mb.box((-0.06, -0.042, 0), (0.06, 0.0, 3.0), "TN_Plastic_White")                       # goulotte : corps, couvercle clipsé en deux longueurs, joint
    for z0, z1 in ((0.0, 1.499), (1.501, 3.0)):
        mb.box((-0.052, -0.05, z0), (0.052, -0.042, z1), "TN_Plastic_White")
    for z in (0.02, 1.47, 2.92):
        mb.box((-0.065, -0.055, z), (0.065, 0.0, z + 0.06), "TN_Plastic_White")
    for z in (0.75, 2.25):                                                             # colliers métalliques vissés
        mb.box((-0.064, -0.0535, z), (0.064, 0.0, z + 0.022), "TN_Metal_Galva")
        mb.dome((0.0, -0.0535, z + 0.011), 0.006, "TN_Metal_Galva", normal=(0, -1, 0), h=0.0015, seg=6, steps=1, lod_max=0)
    mb.rbox((-0.045, -0.055, 1.10), (0.045, -0.048, 1.24), "TN_Plastic_White", r=0.008)       # boîte de dérivation, câble qui en sort
    add("Conduit_3m", mb, ["conduit", "gaine", "electric", "tileable"], dict(length=3.0, axis="Z"))

    mb = MB()
    mb.cyl((0, -0.04, 0), (0, -0.04, 1.165), 0.0145, "TN_Metal_Galva", seg=12)
    mb.sweep([(0, -0.04, 1.145), (0, -0.04, 1.170), (0.009, -0.04, 1.191), (0.030, -0.04, 1.2), (0.055, -0.04, 1.2)], 0.0205, "TN_Metal_Galva", seg=12)      # coude vissé
    mb.cyl((0.04, -0.04, 1.2), (0.6, -0.04, 1.2), 0.0145, "TN_Metal_Galva", seg=12)
    for x, z in ((0, 0.25), (0, 0.85), (0.50, 1.2)):                       # colliers et pattes au mur
        a, b = ((x, -0.04, z - 0.009), (x, -0.04, z + 0.009)) if x == 0 else ((x - 0.009, -0.04, z), (x + 0.009, -0.04, z))
        mb.cyl(a, b, 0.0185, "TN_Metal_Dark", seg=12)
        mb.box((x - 0.012, -0.026, z - 0.009), (x + 0.012, 0.0, z + 0.009), "TN_Metal_Dark")
    with mb.at(0.3, -0.04, 1.2):
        mb.lathe([(0.018, -0.05), (0.022, -0.045), (0.03, -0.02), (0.03, 0.02), (0.022, 0.045), (0.018, 0.05)],
                 "TN_Metal_Dark", seg=12)                                      # corps de vanne
        mb.cyl((0, 0, 0.02), (0, 0, 0.1), 0.006, "TN_Metal_Dark", seg=8)
        wheel = [(0.04 * math.cos(2 * math.pi * i / 16), 0.04 * math.sin(2 * math.pi * i / 16), 0.1) for i in range(16)]
        mb.sweep(wheel, 0.005, "TN_Sign", seg=6, closed=True)                    # volant
        mb.cyl((-0.04, 0, 0.1), (0.04, 0, 0.1), 0.004, "TN_Sign", seg=6)
        mb.cyl((0, -0.04, 0.1), (0, 0.04, 0.1), 0.004, "TN_Sign", seg=6)
    add("WaterPipe_Valve", mb, ["pipe", "plumbing", "water"])

    # --- Compteurs / coffrets -------------------------------------------- #
    mb = MB()
    mb.rbox((-0.25, -0.2, 0), (0.25, 0.0, 0.6), "TN_Plastic_White", r=0.025, seg=4)
    mb.rbox((-0.22, -0.205, 0.05), (0.22, -0.2, 0.55), "TN_Plastic_White", r=0.02, seg=4)
    mb.rbox((-0.09, -0.212, 0.29), (0.09, -0.2, 0.44), "TN_Metal_Dark", r=0.012)      # hublot : cadran, chiffres, disque rouge
    mb.box((-0.076, -0.2135, 0.304), (0.076, -0.212, 0.426), "TN_Plastic_White")
    for i in range(6):
        mb.box((-0.062 + i * 0.021, -0.2150, 0.372), (-0.045 + i * 0.021, -0.2135, 0.402), "TN_Plastic_Red" if i == 5 else "TN_Plastic_Black")
        mb.box((-0.0565 + i * 0.021, -0.2154, 0.379), (-0.0525 + i * 0.021, -0.2150, 0.395), "TN_Plastic_White")
    mb.box((-0.050, -0.2150, 0.326), (0.050, -0.2135, 0.334), "TN_Metal_Galva")
    mb.box((0.006, -0.2154, 0.326), (0.016, -0.2150, 0.334), "TN_Plastic_Red")
    mb.cyl((-0.17, -0.205, 0.11), (-0.17, -0.214, 0.11), 0.02, "TN_Metal_Dark", seg=14)   # serrure triangle
    add("ElectricMeterBox", mb, ["meter", "electric", "ground_only"], dict(z_default=1.2))

    mb = MB()
    mb.rbox((-0.2, -0.15, 0), (0.2, 0.0, 0.3), "TN_Metal_Painted", r=0.02, seg=4)
    mb.rbox((-0.17, -0.155, 0.03), (0.17, -0.15, 0.27), "TN_Metal_Painted", r=0.015, seg=4)
    mb.cyl((0.14, -0.155, 0.15), (0.14, -0.163, 0.15), 0.012, "TN_Metal_Dark", seg=12)
    add("WaterMeterBox", mb, ["meter", "water", "ground_only"], dict(z_default=0.3))

    # Bouteille de gaz butane
    mb = MB()
    with mb.at(0, -0.25, 0):
        rond = lambda pr, n, m: mb.grid([[(q * math.cos(2 * math.pi * j / n), q * math.sin(2 * math.pi * j / n), z) for j in range(n + 1)] for q, z in pr], m, entier=True)
        rond([(0.128, 0.0), (0.138, 0.004), (0.138, 0.046), (0.132, 0.052), (0.137, 0.062), (0.147, 0.078), (0.15, 0.10), (0.15, 0.262), (0.1535, 0.266), (0.1535, 0.274), (0.15, 0.278), (0.15, 0.40), (0.146, 0.436), (0.133, 0.470), (0.111, 0.498), (0.082, 0.518), (0.05, 0.530), (0.026, 0.534)], 28, "TN_Metal_Painted")   # pied, corps soudé en deux moitiés, dôme embouti
        rond([(0.026, 0.530), (0.026, 0.585), (0.018, 0.590), (0.0005, 0.590)], 12, "TN_Metal_Galva")           # robinet
        for a0 in (20, 200):                                              # collerette en deux arceaux : on y passe la main, le robinet se voit
            A = [math.radians(a0 + 140 * j / 10) for j in range(11)]
            mb.grid([[(q * math.cos(a), q * math.sin(a), z) for a in A] for q, z in ((0.092, 0.508), (0.094, 0.53), (0.094, 0.645), (0.090, 0.66), (0.084, 0.645), (0.084, 0.53))], "TN_Metal_Painted", entier=True)
        mb.cyl((0.0, 0.0, 0.565), (0.052, 0.0, 0.565), 0.011, "TN_Metal_Brass", seg=8)
        mb.cyl((0.0, 0.0, 0.588), (0.0, 0.0, 0.612), 0.026, "TN_Metal_Dark", seg=10)      # volant du robinet
    add("GasBottle", mb, ["gas", "balcony_prop", "ground_prop"], dict(placement="floor"))

    # --- Éclairage / boîtes / numéros ------------------------------------ #
    mb = MB()
    mb.rbox((-0.06, -0.02, -0.08), (0.06, 0.0, 0.08), "TN_Metal_Dark", r=0.025, seg=4)
    mb.sweep([(0, -0.02, 0.0), (0, -0.1, 0.01), (0, -0.17, 0.0), (0, -0.21, -0.03), (0, -0.22, -0.01)],
             0.012, "TN_Metal_Dark", seg=10)                                    # crosse cintrée
    with mb.at(0, -0.22, -0.18):
        mb.lathe([(0.058, 0.004), (0.078, 0.152)], "TN_Glass", seg=6, cap0=False, cap1=False, smooth=False)
        mb.lathe([(0.0, -0.012), (0.030, -0.006), (0.063, 0.0), (0.063, 0.008), (0.0, 0.008)], "TN_Metal_Dark", seg=6, smooth=False)
        for i in range(6):                                                    # six montants tiennent les verres et portent le chapeau
            a = math.pi / 3 * i
            mb.rod((0.060 * math.cos(a), 0.060 * math.sin(a), 0.0), (0.081 * math.cos(a), 0.081 * math.sin(a), 0.158), 0.006, 0.006, "TN_Metal_Dark")
        mb.lathe([(0.084, 0.150), (0.084, 0.160), (0.0, 0.162)], "TN_Metal_Dark", seg=6, smooth=False)
        mb.lathe([(0.0, 0.040), (0.024, 0.050), (0.029, 0.072), (0.024, 0.095), (0.013, 0.120), (0.012, 0.150)], "TN_Light_Emissive", seg=12)      # ampoule
        mb.lathe([(0.1, 0.160), (0.098, 0.168), (0.055, 0.205), (0.030, 0.218), (0.012, 0.226), (0.012, 0.24)], "TN_Metal_Dark", seg=6, smooth=False)
    add("WallLight_Lantern", mb, ["light", "entrance"], dict(z_default=2.3, emissive=True))

    mb = MB()
    mb.rbox((-0.045, -0.018, -0.006), (0.045, 0.0, 0.06), "TN_Metal_Dark", r=0.008)          # platine, bras, réglette à diffuseur opale
    mb.box((-0.012, -0.045, 0.004), (0.012, -0.018, 0.022), "TN_Metal_Dark")
    mb.box((-0.15, -0.060, 0.026), (0.15, -0.026, 0.042), "TN_Metal_Dark")
    mb.sweep([(-0.142, -0.043, 0.0125), (0.142, -0.043, 0.0125)], 0.016, "TN_Light_Emissive", seg=14)
    for s in (-1, 1):
        mb.cyl((s * 0.142, -0.043, 0.0125), (s * 0.150, -0.043, 0.0125), 0.017, "TN_Metal_Dark", seg=14)
    add("WallLight_Bar", mb, ["light", "modern"], dict(z_default=2.5, emissive=True))

    mb = MB()
    mb.rbox((-0.18, -0.1, 0), (0.18, 0.0, 0.3), "TN_Metal_Painted", r=0.02, seg=4)
    mb.box((-0.135, -0.1012, 0.205), (0.135, -0.0995, 0.238), "TN_Plastic_Black")   # fente, et son volet entrouvert
    mb.beam((-0.14, -0.104, 0.240), (0.14, -0.104, 0.240), 0.006, 0.006, "TN_Metal_Galva")
    mb.quads([((-0.138, -0.124, 0.212), (0.138, -0.124, 0.212), (0.138, -0.103, 0.243), (-0.138, -0.103, 0.243))], "TN_Metal_Painted")
    mb.rbox((-0.15, -0.1035, 0.025), (0.15, -0.1, 0.185), "TN_Metal_Painted", r=0.012)   # porte
    mb.box((-0.07, -0.1055, 0.125), (0.05, -0.1035, 0.160), "TN_Plastic_White")   # étiquette du nom
    mb.rbox((-0.19, -0.11, 0.3), (0.19, 0.01, 0.32), "TN_Metal_Painted", r=0.01, plane="XY")
    mb.cyl((0.12, -0.1, 0.08), (0.12, -0.108, 0.08), 0.011, "TN_Metal_Galva", seg=12)  # serrure
    add("Mailbox", mb, ["mailbox", "entrance", "ground_only"], dict(z_default=1.1))

    mb = MB()
    mb.rbox((-0.11, -0.01, 0), (0.11, 0.0, 0.16), "TN_Plastic_White", r=0.03, seg=4)
    mb.rbox((-0.1, -0.012, 0.01), (0.1, -0.01, 0.15), "TN_Tile_Deco", r=0.025, seg=4)
    mb.rbox((-0.068, -0.014, 0.030), (0.068, -0.012, 0.130), "TN_Plastic_White", r=0.012)
    from .aides import fer, souple
    B = "TN_Plastic_Blue"                                                  # 27, peint à la main
    fer(mb, souple([(-0.050, 0.098), (-0.044, 0.111), (-0.028, 0.115), (-0.013, 0.107), (-0.011, 0.093), (-0.022, 0.075), (-0.040, 0.057), (-0.050, 0.047)], 3) + [(-0.008, 0.047)], 0.010, B, y=-0.0145, d=0.0015)
    fer(mb, [(0.008, 0.112), (0.050, 0.112)] + souple([(0.050, 0.112), (0.036, 0.088), (0.027, 0.066), (0.023, 0.043)], 3)[1:], 0.010, B, y=-0.0145, d=0.0015)
    add("HouseNumber_Plate", mb, ["number", "entrance", "ground_only"], dict(z_default=2.0, text_slot=True))

    # --- Auvents --------------------------------------------------------- #
    mb = MB()
    mb.box((-0.75, -0.6, 0.0), (0.75, 0.0, 0.1), "TN_WallPaint")
    mb.box((-0.77, -0.62, 0.08), (0.77, 0.0, 0.14), "TN_Plaster_Trim")
    add("Awning_Concrete", mb, ["awning", "casquette", "entrance"], dict(width=1.5, placement="above_door"))

    mb = MB()
    with mb.at(0, 0, 0, rx=18):
        mb.box((-0.85, -0.75, 0.0), (0.85, 0.0, 0.05), "TN_Wood_Dark")
        mb.box((-0.87, -0.765, 0.05), (0.87, 0.0, 0.062), "TN_Terracotta")               # fond : les tuiles de courant
        r = random.Random("auvent tuiles")
        for y0, y1 in ((-0.29, 0.0), (-0.56, -0.26), (-0.83, -0.53)):                   # vraies tuiles creuses, trois rangs qui se recouvrent
            for i in range(9):
                x, d, s = -0.78 + i * 0.195, r.uniform(-0.006, 0.006), r.uniform(-0.007, 0.007)
                u = y0 if y0 < -0.8 else y0 + d
                mb.grid([[(x + s * (1 - t) + R_ * math.cos(math.pi * j / 6), y, z + R_ * math.sin(math.pi * j / 6)) for j in range(7)]
                         for t, y, R_, z in ((0.0, u, 0.066, 0.034), (1.0, y1, 0.052, 0.048))], "TN_Terracotta", thick=0.011)
    for x in (-0.7, 0.7):
        mb.beam((x, -0.01, -0.5), (x, -0.68, -0.22), 0.04, 0.04, "TN_Wood_Dark")
    add("Awning_Tiled", mb, ["awning", "tile", "traditional"], dict(width=1.7, placement="above_door"))

    mb = MB()
    with mb.at(0, 0, 0, rx=12):
        mb.sheet(-0.9, 0.9, [(-0.8, 0.006), (-0.4, 0.006), (0.0, 0.006)], "TN_Corrugated_Old", stepx=0.45, thick=0.006)
    for x in (-0.85, 0.85):
        mb.beam((x, -0.01, -0.45), (x, -0.75, -0.16), 0.03, 0.03, "TN_Metal_Dark")
    add("Awning_Metal", mb, ["awning", "metal", "makeshift"], dict(width=1.8, min_wear=0.3))

    mb = MB()
    mb.box((-1.4, -0.06, -0.05), (1.4, 0.0, 0.05), "TN_Metal_Dark")
    from .aides import toile
    toile(mb, -1.4, 1.4, [(-0.03, 0.03), (-0.35, -0.13), (-0.68, -0.29), (-1.0, -0.44)], "TN_Fabric_Red", creux=0.03,
          n=10, lambrequin=0.22, feston=10)
    mb.tube((-1.4, -1.0, -0.45), (1.4, -1.0, -0.45), 0.014, "TN_Metal_Galva", seg=8)     # barre de charge
    for x in (-1.36, 1.36):
        mb.tube((x, -0.02, -0.55), (x, -1.0, -0.46), 0.012, "TN_Metal_Galva", seg=6)
    add("Awning_ShopFabric", mb, ["awning", "shop", "fabric", "commercial"], dict(width=2.8))

    # --- Grilles / divers ------------------------------------------------- #
    mb = MB()
    w, h = 1.4, 1.5
    mb.box((-w / 2, -0.15, 0), (w / 2, -0.13, 0.03), "TN_Metal_Dark")
    mb.box((-w / 2, -0.15, h - 0.03), (w / 2, -0.13, h), "TN_Metal_Dark")
    for side in (-1, 1):
        mb.box((side * w / 2 - 0.015, -0.15, 0), (side * w / 2 + 0.015, 0.0, 0.03), "TN_Metal_Dark")
        mb.box((side * w / 2 - 0.015, -0.15, h - 0.03), (side * w / 2 + 0.015, 0.0, h), "TN_Metal_Dark")
    for i in range(1, 11):
        x = -w / 2 + i * w / 11
        mb.box((x - 0.008, -0.148, 0.03), (x + 0.008, -0.132, h - 0.03), "TN_Metal_Dark")
    mb.box((-w / 2, -0.15, h / 2 - 0.015), (w / 2, -0.13, h / 2 + 0.015), "TN_Metal_Dark")
    add("WindowCage", mb, ["grille", "security", "projecting"], dict(width=w, height=h, placement="around_window_WM"))

    mb = MB()
    mb.box((-0.6, -0.1, 0), (0.6, 0.0, 0.5), "TN_Metal_Painted")
    for a, b in (((-0.62, -0.12), (0.62, -0.09)), ((-0.62, -0.02), (0.62, 0.0)), ((-0.62, -0.09), (-0.59, -0.02)), ((0.59, -0.09), (0.62, -0.02))):
        mb.box((a[0], a[1], 0.5), (b[0], b[1], 0.53), "TN_Metal_Painted")
    mb.grid([[(-0.59 + 1.18 * i / 10, y, 0.508 + 0.008 * math.sin(i * 2.3 + y * 40)) for i in range(11)] for y in (-0.09, -0.055, -0.02)], "TN_Soil")      # terre
    add("Planter_Box", mb, ["planter", "balcony_prop"], dict(placement="railing_or_sill"))

    mb = MB()
    mb.box((-1.0, -0.036, 0), (1.0, 0.0, 0.6), "TN_Metal_White")                           # panneau de tôle dans un cadre d'aluminium, filet peint, vis ; le texte est posé par le jeu
    for a, b in (((-1.03, -0.03), (1.03, 0.012)), ((-1.03, 0.588), (1.03, 0.63)), ((-1.03, 0.012), (-0.988, 0.588)), ((0.988, 0.012), (1.03, 0.588))):
        mb.box((a[0], -0.05, a[1]), (b[0], 0.0, b[1]), "TN_Alu_Frame")
    for a, b in (((-0.94, 0.055), (0.94, 0.072)), ((-0.94, 0.528), (0.94, 0.545)), ((-0.94, 0.072), (-0.923, 0.528)), ((0.923, 0.072), (0.94, 0.528))):
        mb.box((a[0], -0.0372, a[1]), (b[0], -0.036, b[1]), "TN_Paint_Blue", lod_max=1)
    for x in (-1.009, -0.35, 0.35, 1.009):
        for z in (-0.009, 0.609):
            mb.dome((x, -0.05, z), 0.008, "TN_Metal_Galva", normal=(0, -1, 0), h=0.004, seg=6, steps=1, lod_max=0)
    add("ShopSign_Board", mb, ["sign", "shop", "commercial"], dict(width=2.0, text_slot=True))

    # --- ajouts v0.2 ------------------------------------------------------- #
    # Chauffe-eau à gaz mural (avec ventouse / conduit d'évacuation)
    mb = MB()
    mb.rbox((-0.18, -0.22, 0.0), (0.18, -0.02, 0.62), "TN_Plastic_White", r=0.04, seg=4)
    mb.rbox((-0.18, -0.02, 0.05), (0.18, 0.0, 0.57), "TN_Metal_Galva", r=0.01)      # dosseret
    mb.rbox((-0.1, -0.225, 0.12), (0.1, -0.22, 0.2), "TN_Plastic_Black", r=0.012)  # afficheur
    for x_ in (-0.05, 0.05):
        mb.cyl((x_, -0.22, 0.07), (x_, -0.235, 0.07), 0.012, "TN_Plastic_Black", seg=12)  # boutons
    mb.cyl((0.0, -0.12, 0.62), (0.0, -0.12, 0.9), 0.065, "TN_Metal_Galva", seg=12)
    mb.cyl((0.0, -0.12, 0.9), (0.0, -0.12, 1.05), 0.075, "TN_Metal_Galva", seg=12)
    with mb.at(0.0, -0.12, 1.05):
        mb.lathe([(0.12, 0.0), (0.12, 0.03), (0.02, 0.09)], "TN_Metal_Galva", seg=12, cap1=False)
    for x in (-0.08, 0.0, 0.08):
        m_ = "TN_Metal_Brass" if x else "TN_Metal_Painted"                            # tuyaux qui rentrent dans le mur, écrous, robinet de gaz
        mb.sweep([(x, -0.08, 0.0), (x, -0.08, -0.30), (x, -0.074, -0.325), (x, -0.055, -0.338), (x, 0.0, -0.339)], 0.011, m_, seg=10)
        mb.cyl((x, -0.08, -0.028), (x, -0.08, 0.0), 0.017, "TN_Metal_Brass", seg=6)
        mb.cyl((x, -0.006, -0.339), (x, 0.0, -0.339), 0.024, "TN_Metal_Galva", seg=14)
    mb.cyl((0.0, -0.08, -0.17), (0.0, -0.08, -0.12), 0.018, "TN_Metal_Brass", seg=10)
    mb.box((-0.006, -0.112, -0.151), (0.006, -0.098, -0.095), "TN_Plastic_Red")
    mb.rbox((-0.155, -0.2255, 0.24), (0.155, -0.2195, 0.585), "TN_Plastic_White", r=0.02)      # capot embouti, fenêtre de flamme, ouïes hautes et basses
    mb.rbox((-0.035, -0.2275, 0.30), (0.035, -0.2250, 0.335), "TN_Plastic_Black", r=0.008)
    for i in range(9):
        for z in (0.025, 0.545):
            mb.box((-0.10 + i * 0.024, -0.2272 if z > 0.1 else -0.2212, z), (-0.092 + i * 0.024, -0.2190, z + 0.022), "TN_Plastic_Black", lod_max=0)
    add("GasWaterHeater", mb, ["water_heater", "gas", "plumbing", "balcony_prop"],
        dict(z_default=1.4, flue_top=1.14))

    # Interphone / platine de rue
    mb = MB()
    mb.rbox((-0.07, -0.03, 0.0), (0.07, 0.0, 0.26), "TN_Alu_Dark", r=0.012)
    for i in range(7):                                                                # haut-parleur : trous percés dans la platine, œil de caméra
        for k in range(4):
            if (i + k) % 2 == 0:
                mb.cyl((-0.024 + i * 0.008, -0.0306, 0.175 + k * 0.008), (-0.024 + i * 0.008, -0.029, 0.175 + k * 0.008), 0.0026, "TN_Plastic_Black", seg=6, lod_max=0)
    mb.cyl((0.0, -0.030, 0.226), (0.0, -0.034, 0.226), 0.013, "TN_Metal_Galva", seg=14)
    mb.dome((0.0, -0.034, 0.226), 0.009, "TN_Plastic_Black", normal=(0, -1, 0), h=0.004, seg=10, steps=2)
    for x in (-0.058, 0.058):
        for z in (0.012, 0.248):
            mb.dome((x, -0.03, z), 0.004, "TN_Metal_Galva", normal=(0, -1, 0), h=0.002, seg=6, steps=1, lod_max=0)
    for i in range(4):
        z = 0.03 + i * 0.035
        mb.rbox((-0.05, -0.034, z), (0.03, -0.031, z + 0.025), "TN_Plastic_White", r=0.004)  # étiquette
        r_ = random.Random(i)                                                         # nom écrit à la main, illisible exprès
        mb.sweep([(-0.043 + 0.0052 * q, -0.0341, z + 0.0125 + r_.uniform(-0.0045, 0.0045)) for q in range(12 - i % 3 * 2)], 0.0006, "TN_Plastic_Blue", seg=3, lod_max=0)
        mb.cyl((0.042, -0.03, z + 0.0125), (0.042, -0.037, z + 0.0125), 0.008, "TN_Metal_Galva", seg=10)
    add("Intercom_Panel", mb, ["intercom", "entrance", "ground_only", "number"], dict(z_default=1.3))

    # Extracteur d'air (cuisine) : caisson + grille à lames
    mb = MB()
    mb.rbox((-0.17, -0.05, 0.0), (0.17, 0.0, 0.34), "TN_Plastic_White", r=0.02, seg=4)
    for k in range(6):
        z = 0.04 + k * 0.05
        mb.prism([(-0.05, z), (-0.09, z), (-0.05, z + 0.04)], -0.15, 0.15, "TN_Plastic_White", plane="YZ")
    add("ExhaustVent_Kitchen", mb, ["vent", "kitchen", "plastic"], dict(z_default=2.1))

    # Lampadaire public en applique (bras + lanterne)
    mb = MB()
    mb.rbox((-0.06, -0.03, 0.0), (0.06, 0.0, 0.25), "TN_Metal_Dark", r=0.02)        # platine
    mb.sweep([(0.0, -0.03, 0.12), (0.0, -0.2, 0.2), (0.0, -0.5, 0.31), (0.0, -0.75, 0.37), (0.0, -0.95, 0.40),
              (0.0, -1.11, 0.388)], 0.02, "TN_Metal_Dark", seg=10)              # crosse cintrée
    mb.sweep([(0.0, -0.03, 0.02), (0.0, -0.25, 0.14), (0.0, -0.5, 0.3)], 0.012, "TN_Metal_Dark", seg=8)  # jambe de force
    with mb.at(0.0, -1.11, 0.0):                                                      # réflecteur émaillé en cloche : blanc dedans, ampoule nue visible dessous
        mb.lathe([(0.0, 0.392), (0.030, 0.392), (0.040, 0.360), (0.048, 0.335), (0.083, 0.312), (0.118, 0.272), (0.137, 0.243), (0.140, 0.236)], "TN_Metal_Dark", seg=24, cap0=False, cap1=False)
        mb.lathe([(0.140, 0.236), (0.133, 0.240), (0.114, 0.268), (0.080, 0.305), (0.030, 0.320), (0.0, 0.321)], "TN_Metal_White", seg=24, cap0=False, cap1=False)
        mb.cyl((0.0, 0.0, 0.285), (0.0, 0.0, 0.322), 0.018, "TN_Ceramic_White", seg=12)
        mb.lathe([(0.013, 0.286), (0.018, 0.272), (0.033, 0.248), (0.035, 0.232), (0.027, 0.213), (0.0, 0.203)], "TN_Light_Emissive", seg=14, cap0=False)
    add("StreetLamp_Wall", mb, ["light", "street", "public"], dict(z_default=4.5, emissive=True))

