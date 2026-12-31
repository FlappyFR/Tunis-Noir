"""Façades de La Goulette : baies murées, parements, murs-rideaux, corniches, frises, panneaux de céramique,
frontons, pilastres, colonnes, arcades, bow-windows, auvents de tuiles, brise-soleil, soubassements.

Repère : module le long de +X, nu extérieur du mur à y = 0, rue vers -Y, pivot bas-gauche.
"""
import math

from .aides import brut, cercle, fer, rnd_de, volute
from .core import H, MB
from .neuf import Atelier, ancre, arc, bandeau_arc, corniche, haut_arc, mur_arc, ouv, teintes

PI = math.pi
TRIM, MUR = "TN_Plaster_Trim", "TN_WallPaint"


# --- baies murées ------------------------------------------------------------ #
def muree(mb, oid, kind):
    w, h = ouv(oid)
    r = rnd_de(oid + kind)
    if kind == "Brick":
        mb.box((0, 0.03, 0), (w, 0.13, h - 0.06), "TN_Brick")
        for i in range(max(2, int(w / 0.3))):                                   # dernier rang mal fini
            x = i * w / max(2, int(w / 0.3))
            if r.random() < 0.7:
                mb.box((x, 0.03, h - 0.06), (x + w / max(2, int(w / 0.3)) - 0.012, 0.13, h - r.uniform(0.0, 0.03)), "TN_Brick")
    elif kind == "Block":
        mb.box((0, 0.02, 0), (w, 0.17, h), "TN_Concrete")
        rangs = max(1, round(h / 0.21))
        e = h / rangs
        for i in range(rangs):                                                  # parpaings posés en quinconce : joints couchés, joints debout, mortier qui bave
            if i:
                mb.box((0, 0.010 + r.uniform(0, 0.004), i * e - r.uniform(0.007, 0.012)), (w, 0.02, i * e + r.uniform(0.006, 0.010)), "TN_Plaster_Patch")
            x = 0.20 if i % 2 else 0.40
            while x < w - 0.06:
                l, y = r.uniform(0.006, 0.010), 0.0135 + r.uniform(0, 0.003)
                mb.quads([((x - l, y, i * e + 0.006), (x + l, y, i * e + 0.006), (x + l * r.uniform(0.7, 1.3), y, (i + 1) * e - 0.006), (x - l * r.uniform(0.7, 1.3), y, (i + 1) * e - 0.006))], "TN_Plaster_Patch")
                x += 0.40
    elif kind == "Planks":
        z = 0.02
        while z < h - 0.12:
            e = r.uniform(0.11, 0.17)
            with mb.at(w / 2, -0.012 - 0.004 * r.random(), z + e / 2, ry=r.uniform(-2.5, 2.5)):
                mb.box((-w / 2 - 0.06, -0.012, -e / 2), (w / 2 + r.uniform(0.02, 0.1), 0.012, e / 2), "TN_Wood_Planks")
            z += e + r.uniform(0.02, 0.09)
        for x in (0.05, w - 0.05):
            mb.box((x - 0.035, 0.0, 0), (x + 0.035, 0.03, h), "TN_Wood_Planks")
    elif kind == "Plaster":
        mb.box((0, 0.05, 0), (w, 0.15, h), "TN_Plaster_Patch")
    elif kind == "Sheet":
        mb.sheet(-0.03, w + 0.03, [(-0.012, h * i / 4) for i in range(5)], "TN_Corrugated_Old", stepx=0.4, thick=0.004)
        for x, z in ((0.06, 0.08), (w - 0.06, 0.08), (0.06, h - 0.08), (w - 0.06, h - 0.08)):
            mb.dome((x, -0.016, z), 0.014, "TN_Metal_Galva", seg=6, steps=1)


# --- parements --------------------------------------------------------------- #
def parement(mb, W, Hp, mat, e=0.03, couvre=None, joint=None):
    mb.box((0, -e, 0), (W, 0, Hp), mat)
    if couvre:
        mb.box((0, -e - 0.015, Hp), (W, 0, Hp + 0.05), couvre)
    if joint:
        for x in joint:
            mb.box((x - 0.006, -e - 0.004, 0), (x + 0.006, -e, Hp), TRIM)


def panneaux_bleus(mb, W):
    """Façade de grands panneaux d'aluminium bleus, joints creux."""
    nx, nz = max(1, round(W / 1.0)), 3
    mb.box((0, -0.02, 0), (W, 0, H), "TN_Alu_Dark")
    for i in range(nx):
        for k in range(nz):
            x0, z0 = i * W / nx, k * H / nz
            mb.box((x0 + 0.008, -0.055, z0 + 0.008), (x0 + W / nx - 0.008, -0.02, z0 + H / nz - 0.008), "TN_Alu_Panel_Blue")


# --- murs-rideaux ------------------------------------------------------------ #
def rideau_droit(mb, W, mat="TN_Alu_Dark", nx=3, allege=0.9):
    dx = W / nx
    mb.box((0, -0.02, 0), (W, 0.04, 0.08), mat)
    mb.box((0, -0.02, H - 0.08), (W, 0.04, H), mat)
    mb.box((0, -0.02, allege - 0.03), (W, 0.04, allege + 0.03), mat)
    for i in range(nx + 1):
        x = min(max(i * dx, 0.03), W - 0.03)
        mb.box((x - 0.03, -0.05, 0), (x + 0.03, 0.04, H), mat)
    for i in range(nx):
        mb.box((i * dx + 0.03, 0.0, 0.08), ((i + 1) * dx - 0.03, 0.02, allege - 0.03), "TN_Alu_Panel_Blue")
        mb.box((i * dx + 0.03, 0.006, allege + 0.03), ((i + 1) * dx - 0.03, 0.014, H - 0.08), "TN_Glass")


def rideau_courbe(mb, R=4.0, deg=22.5, n=3):
    """Quartier de mur-rideau cylindrique : pivot au début de l'arc ; 4 modules = un angle droit."""
    a = math.radians(deg)
    P = [(R * math.sin(a * i / n), R - R * math.cos(a * i / n)) for i in range(n + 1)]
    for (x0, y0), (x1, y1) in zip(P, P[1:]):
        L, rz = math.hypot(x1 - x0, y1 - y0), math.degrees(math.atan2(y1 - y0, x1 - x0))
        with mb.at(x0, y0, 0, rz=rz):
            for z in (0.0, 0.87, H - 0.08):
                mb.box((0, -0.02, z), (L, 0.05, z + 0.08), "TN_Alu_Dark")
            mb.box((-0.025, -0.05, 0), (0.025, 0.05, H), "TN_Alu_Dark")
            mb.box((0.025, 0.0, 0.08), (L - 0.025, 0.02, 0.87), "TN_Alu_Panel_Blue")
            mb.box((0.025, 0.006, 0.95), (L - 0.025, 0.014, H - 0.08), "TN_Glass")
    return [ancre("Suivant", "chain", (*P[-1], 0.0), rot_z=deg)]


# --- corniches, frises, créneaux --------------------------------------------- #
def denticules(mb, W):
    corniche(mb, 0, W, [(0.03, 0), (0.03, 0.05), (0.06, 0.06), (0.06, 0.18), (0.17, 0.19), (0.20, 0.22), (0.20, 0.30), (0.17, 0.32)], TRIM)
    n = round(W / 0.15)
    for i in range(n):
        x = (i + 0.5) * W / n
        mb.box((x - 0.04, -0.145, 0.085), (x + 0.04, -0.05, 0.18), TRIM)


def doucine(mb, W):
    corniche(mb, 0, W, [(0.02, 0), (0.04, 0.03), (0.05, 0.08), (0.09, 0.13), (0.16, 0.17), (0.22, 0.19), (0.22, 0.25), (0.20, 0.27)], TRIM)


def gradins(mb, W):
    corniche(mb, 0, W, [(0.05, 0), (0.05, 0.08), (0.10, 0.08), (0.10, 0.16), (0.16, 0.16), (0.16, 0.26)], TRIM)


def bandeau_ceramique(mb, W, tuile="TN_Tile_Blue"):
    corniche(mb, 0, W, [(0.03, 0), (0.05, 0.02), (0.05, 0.05), (0.025, 0.05), (0.025, 0.25), (0.05, 0.25), (0.05, 0.28), (0.03, 0.30)], TRIM)
    mb.box((0, -0.032, 0.052), (W, -0.025, 0.248), tuile)


def modillons(mb, W):
    q = [math.pi / 2 * i / 5 for i in range(6)]
    corniche(mb, 0, W, [(0.030, 0)] + [(0.030 + 0.018 * math.sin(math.pi * k / 8), 0.018 - 0.018 * math.cos(math.pi * k / 8)) for k in range(1, 8)] + [(0.030, 0.036)] + [(0.024 + 0.006 * math.cos(a), 0.038 + 0.014 * math.sin(a)) for a in q[2:]]      # boudin
             + [(0.024, 0.165)] + [(0.048 - 0.024 * math.cos(a), 0.165 + 0.030 * math.sin(a)) for a in q[1:]] + [(0.058, 0.196), (0.058, 0.220), (0.286, 0.220), (0.286, 0.258), (0.292, 0.262)]      # cavet, larmier
             + [(0.292 + 0.019 * (1 - math.cos(a)), 0.262 + 0.020 * math.sin(a)) for a in q[1:]] + [(0.311 + 0.015 * math.sin(a), 0.282 + 0.020 * (1 - math.cos(a))) for a in q[1:]] + [(0.33, 0.312), (0.33, 0.322), (0.322, 0.33)], TRIM)      # doucine
    n = round(W / 0.5)
    S = [(-0.022, 0.22), (-0.262, 0.22), (-0.262, 0.190), (-0.250, 0.172), (-0.226, 0.162), (-0.192, 0.157), (-0.158, 0.146), (-0.130, 0.124), (-0.112, 0.096), (-0.094, 0.070), (-0.066, 0.054), (-0.022, 0.050)]      # console en S
    for i in range(-1, n):
        x = (i + 0.5) * W / n
        if i >= 0:
            mb.prism(S, x - 0.046, x + 0.046, TRIM, plane="YZ")
            mb.box((x - 0.058, -0.272, 0.202), (x + 0.058, -0.03, 0.2195), TRIM)
        for k in range(1, 5):                                             # denticules serrés entre deux modillons, comme sur les vieilles façades
            y = x + (k - 2.5) * 0.084 + 0.5 * W / n
            if 0.02 < y and y + 0.02 < W:                                 # le rang commence aussi au bout gauche : deux corniches se suivent sans trou
                mb.box((y - 0.021, -0.080, 0.166), (y + 0.021, -0.02, 0.2195), TRIM)


def genoise(mb, W):
    """Rangs de tuiles creuses en encorbellement (villas italiennes)."""
    for k, (s, z) in enumerate(((0.10, 0.0), (0.20, 0.10))):
        mb.box((0, -s + 0.03, z + 0.055), (W, 0, z + 0.10), MUR)
        n = round(W / 0.17)
        for i in range(n):
            x = (i + (0.5 if k else 0.25)) * W / n
            A = [(x + 0.066 * math.cos(PI + PI * q / 4), z + 0.060 + 0.060 * math.sin(PI + PI * q / 4)) for q in range(5)]      # tuile canal vue par le bout, bourrée de mortier
            B = [(x + (u - x) * 0.74, z + 0.060 + (v - z - 0.060) * 0.72) for u, v in A]      # l'épaisseur de terre cuite se voit, le mortier est au fond
            mb.raw([(u, -s, v) for u, v in A] + [(u, 0.0, v) for u, v in A] + [(u, -s, v) for u, v in B] + [(u, -s + 0.022, v) for u, v in B],
                   [(q, q + 5, q + 6, q + 1) for q in range(4)] + [(q, q + 1, q + 11, q + 10) for q in range(4)] + [(q + 10, q + 11, q + 16, q + 15) for q in range(4)] + [(15, 16, 17, 18, 19)],
                   ["TN_Terracotta"] * 12 + ["TN_Plaster_Patch"])


def auvent_vert(mb, W):
    """Bandeau de tuiles vertes vernissées couronnant un mur."""
    mb.box((0, -0.10, 0.0), (W, 0, 0.06), TRIM)
    brut(mb, [(0, -0.30, 0.05), (W, -0.30, 0.05), (W, 0, 0.30), (0, 0, 0.30), (0, -0.30, 0.09), (W, -0.30, 0.09), (W, 0, 0.36), (0, 0, 0.36)],
         [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (0, 4, 7, 3)], "TN_Glaze_Green")
    from .aides import tuiles_canal
    tuiles_canal(mb, W, (-0.315, 0.072), (-0.01, 0.335), "TN_Glaze_Green", pas=0.165, rangs=2, R=0.056, graine="vert")


def merlons(mb, kind, frise=True, W=1.0):
    """Créneaux au-dessus d'un acrotère, avec la frise bleue en zigzag des photos 18, 19 et 21."""
    e = 0.18
    z = 0.0
    if frise:
        mb.box((0, -0.02, 0), (W, e, 0.24), MUR)
        mb.box((0, -0.028, 0.03), (W, -0.02, 0.21), "TN_Tile_White")
        n = 8
        for i in range(n):                                                    # zigzag bleu peint dans l'émail : à fleur des carreaux
            x0, x1 = i * W / n, (i + 1) * W / n
            a, b = (0.07, 0.17) if i % 2 == 0 else (0.17, 0.07)
            brut(mb, [(x0, -0.0286, a - 0.025), (x1, -0.0286, b - 0.025), (x1, -0.0286, b + 0.025), (x0, -0.0286, a + 0.025),
                      (x0, -0.027, a - 0.025), (x1, -0.027, b - 0.025), (x1, -0.027, b + 0.025), (x0, -0.027, a + 0.025)],
                 [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (3, 2, 6, 7), (0, 3, 7, 4), (1, 5, 6, 2)], "TN_Tile_Blue")
        z = 0.24
    n = 2
    for i in range(n):
        cx = (i + 0.5) * W / n
        if kind == "Gradins":
            pts = [(-0.20, 0), (0.20, 0), (0.20, 0.12), (0.13, 0.12), (0.13, 0.24), (0.06, 0.24), (0.06, 0.36), (-0.06, 0.36), (-0.06, 0.24), (-0.13, 0.24), (-0.13, 0.12), (-0.20, 0.12)]
        elif kind == "Pointe":
            pts = [(-0.18, 0), (0.18, 0), (0.18, 0.2), (0.0, 0.38), (-0.18, 0.2)]
        elif kind == "Rond":
            pts = [(-0.18, 0), (0.18, 0), (0.18, 0.16)] + [(0.18 * math.cos(PI * k / 16), 0.16 + 0.18 * math.sin(PI * k / 16)) for k in range(1, 16)] + [(-0.18, 0.16)]
        else:                                                                 # Fort : merlon droit de rempart
            pts = [(-0.17, 0), (0.17, 0), (0.17, 0.42), (-0.17, 0.42)]
        if kind == "Gradins" and mb.lod < 2:                                  # maçonnés à la main : gradins inégaux, un coin cassé, jamais deux pareils
            c = 0.020 if i else -0.020
            k = 3 if i else 8                                                 # le coin cassé : à droite sur l'un, à gauche sur l'autre
            pts = [(x + (0.005 if (j * 7 + i * 3) % 5 < 2 else -0.003) * (0 < zz < 0.36), zz + (0.006 if (j + i) % 3 == 0 else -0.004) * (0.0 < zz < 0.36)) for j, (x, zz) in enumerate(pts)]
            k = next(j for j, p in enumerate(pts) if p[1] > 0.2 and p[1] < 0.3 and (p[0] > 0.1 if i else p[0] < -0.1))
            x, zz = pts[k]
            u = 1 if i else -1
            coin = [(x, zz - 0.024), (x - u * 0.007, zz - 0.013), (x - u * 0.022, zz)]
            pts[k:k + 1] = coin if i else coin[::-1]
        elif mb.lod < 2:                                                      # deux merlons jamais pareils : l'un un peu plus bas et de travers, une arête mangée
            pts = [(x + (0.006 * zz / 0.4 if i else -0.004 * zz / 0.4), zz * (0.985 if i else 1.0)) for x, zz in pts]
            if kind == "Fort":
                u = 1 if i else -1
                k = 2 if i else 3
                x, zz = pts[k]
                coin = [(x, zz - 0.045), (x - u * 0.010, zz - 0.020), (x - u * 0.034, zz - 0.006), (x - u * 0.050, zz)]
                pts[k:k + 1] = coin if i else coin[::-1]
        mb.slab([(cx + x, z + zz) for x, zz in pts], 0.0, e - 0.02, MUR)
        w = max(x for x, _ in pts) + 0.012                                    # pied enduit : le merlon sort du mur, il n'est pas posé dessus
        mb.prism([(-0.012, z), (e - 0.008, z), (e - 0.02, z + 0.030), (0.0, z + 0.030)], cx - w, cx + w, MUR, plane="YZ", lod_max=1)


def frise(mb, W, kind):
    mb.box((0, -0.02, 0), (W, 0, 0.30), "TN_Tile_White")
    for z in (0.0, 0.27):
        mb.box((0, -0.035, z), (W, -0.02, z + 0.03), TRIM)
    n = round(W / 0.25)
    for i in range(n):
        cx = (i + 0.5) * W / n
        if kind == "Losanges":
            for r_, m, y in ((0.10, "TN_Tile_Blue", -0.028), (0.05, "TN_Tile_Yellow", -0.034)):
                mb.prism([(cx - r_, 0.15), (cx, 0.15 - r_), (cx + r_, 0.15), (cx, 0.15 + r_)], y, -0.02, m)
        elif kind == "Etoiles":
            p = []
            for k in range(16):
                rr = 0.105 if k % 2 == 0 else 0.066
                p.append((cx + rr * math.cos(PI * k / 8), 0.15 + rr * math.sin(PI * k / 8)))
            mb.slab(p, -0.029, -0.02, "TN_Tile_Green")
            mb.cyl((cx, -0.034, 0.15), (cx, -0.02, 0.15), 0.035, "TN_Tile_Yellow", seg=16)
        else:                                                                 # Vagues
            if i == 0:                                                        # une seule vague d'un bout à l'autre, à fleur des carreaux
                m = 14 * n
                fer(mb, [(W * t / m, 0.15 + 0.06 * math.sin(2 * PI * t / 14)) for t in range(m + 1)], 0.035, "TN_Tile_Blue", y=-0.021, d=0.006)


# --- panneaux de céramique et médaillons -------------------------------------- #
def cadre_carreaux(mb, w, h, bord="TN_Tile_Blue", fond="TN_Tile_White", e=0.09):
    mb.box((0, -0.02, 0), (w, 0, h), bord)
    mb.box((e, -0.026, e), (w - e, -0.02, h - e), fond)
    for a, b in (((0, 0), (w, 0.02)), ((0, h - 0.02), (w, h)), ((0, 0.02), (0.02, h - 0.02)), ((w - 0.02, 0.02), (w, h - 0.02))):
        mb.box((a[0], -0.035, a[1]), (b[0], -0.02, b[1]), TRIM)


def arbre_vase(mb, w=1.2, h=2.0, haut="Rect"):
    """Panneau « arbre dans un vase » (photo du mur de mosaïque), dessiné en éclats de carreaux."""
    if haut == "Arc":
        zi = h - w / 2
        pts = [(0, 0), (w, 0)] + list(reversed(arc("Plein", w / 2, zi, w, 12)))
        mb.slab(pts, -0.02, 0.0, "TN_Tile_Blue")
        k = 0.86
        cx = w / 2
        mb.slab([(cx + (x - cx) * k, 0.08 + z * 0.94 * (h - 0.16) / (h * 0.94)) for x, z in pts], -0.026, -0.02, "TN_Tile_White")
    else:
        cadre_carreaux(mb, w, h)
    cx, y = w / 2, -0.033
    mb.slab([(cx - 0.10, 0.16), (cx + 0.10, 0.16), (cx + 0.06, 0.22), (cx + 0.17, 0.34), (cx + 0.15, 0.46), (cx + 0.10, 0.52), (cx + 0.13, 0.56), (cx - 0.13, 0.56),
             (cx - 0.10, 0.52), (cx - 0.15, 0.46), (cx - 0.17, 0.34), (cx - 0.06, 0.22)], y, -0.026, "TN_Tile_Blue")
    mb.box((cx - 0.15, y - 0.003, 0.36), (cx + 0.15, -0.026, 0.40), "TN_Tile_Yellow")
    from .aides import souple
    fer(mb, souple([(cx, 0.55), (cx + 0.02, 0.9), (cx - 0.01, 1.25), (cx, h * 0.80)], 4), 0.035, "TN_Tile_Brown", y=-0.03, d=0.008)
    r = rnd_de("arbre")
    for i in range(5):
        z = 0.72 + i * (h - 1.15) / 5.2
        for s in (-1, 1):
            L = 0.30 * w * (1 - 0.10 * i)
            pts = [(cx, z), (cx + s * L * 0.5, z + 0.10), (cx + s * L, z + 0.09 + 0.02 * i)]
            fer(mb, souple(pts, 3), 0.018, "TN_Tile_Green", y=-0.03, d=0.008)
            for q, m in ((0.45, "TN_Tile_Green"), (0.72, "TN_Tile_Green"), (1.0, "TN_Tile_Blue" if i % 2 else "TN_Tile_Yellow")):
                x_, z_ = cx + s * L * q, z + 0.10 * min(1, q * 2) + r.uniform(-0.02, 0.03)
                R = 0.045 if q == 1.0 else 0.055
                if q == 1.0:                                                     # fruit rond
                    mb.slab([(x_ + R * math.cos(a), z_ + R * math.sin(a)) for a in [2 * PI * k / 14 for k in range(14)]], y - 0.002, -0.026, m)
                else:                                                            # feuille en amande, tournée vers le dehors
                    t = math.radians(90 - s * (35 if q < 0.6 else 60))
                    f_ = [(-1.0, 0), (-0.55, 0.30), (0.0, 0.42), (0.55, 0.28), (1.0, 0), (0.55, -0.28), (0.0, -0.42), (-0.55, -0.30)]
                    mb.slab([(x_ + R * 1.35 * (a * math.cos(t) - b * math.sin(t)), z_ + R * 1.35 * (a * math.sin(t) + b * math.cos(t))) for a, b in f_][::1], y - 0.002, -0.026, m)


def losange(mb, r=0.45):
    for k, m, y in ((1.0, "TN_Tile_Blue", -0.02), (0.82, "TN_Tile_White", -0.026), (0.55, "TN_Tile_Deco_B", -0.032)):
        q = r * k
        mb.prism([(-q, r), (0, r - q), (q, r), (0, r + q)], y, 0.0 if k == 1.0 else y + 0.006, m)


def medaillon(mb, r, centre="TN_Tile_Deco"):
    with mb.at(0, 0, r, rx=90):
        mb.lathe([(r, 0.0), (r, 0.03), (r * 0.94, 0.05), (r * 0.86, 0.035), (0.0, 0.035)], TRIM, seg=24)
    with mb.at(0, -0.036, r, rx=90):
        mb.lathe([(r * 0.8, 0.0), (r * 0.8, 0.006), (0.0, 0.006)], centre, seg=20, smooth=False)


def fontaine(mb):
    """Fontaine murale de rue : niche en arc, vasque de pierre, bec de laiton, carreaux."""
    w, h, zi = 1.3, 2.1, 1.35
    pts = [(0, 0), (w, 0), (w, h), (0, h)]
    mb.box((0, -0.02, 0), (w, 0, h), "TN_Tile_White")
    mb.slab([(0.2, 0.6)] + arc("Outrepasse", w / 2, zi, w - 0.4, 14) + [(w - 0.2, 0.6)], -0.03, -0.02, "TN_Tile_Deco")
    bandeau_arc(mb, w / 2, zi, w - 0.4, "Outrepasse", 0.09, -0.07, -0.02, "TN_Stone_Cut", z0=0.6, n=14)
    corniche(mb, -0.04, w + 0.04, [(0.05, h), (0.09, h + 0.03), (0.09, h + 0.09)], TRIM)
    mb.box((0.12, -0.42, 0.0), (w - 0.12, 0, 0.42), "TN_Stone_Cut")
    for a, b in (((0.08, -0.46), (w - 0.08, -0.38)), ((0.08, -0.38), (0.16, 0)), ((w - 0.16, -0.38), (w - 0.08, 0))):
        mb.box((a[0], a[1], 0.42), (b[0], b[1], 0.52), "TN_Stone_Cut")
    mb.box((0.16, -0.38, 0.42), (w - 0.16, 0, 0.47), "TN_Water")
    mb.sweep([(w / 2, -0.03, 0.95), (w / 2, -0.14, 0.96), (w / 2, -0.18, 0.93), (w / 2, -0.18, 0.89)], 0.016, "TN_Metal_Brass", seg=8)
    mb.dome((w / 2, -0.03, 0.95), 0.05, "TN_Metal_Brass", seg=10, steps=2)


# --- frontons ------------------------------------------------------------------ #
def fronton(mb, W, kind):
    corniche(mb, 0, W, [(0.04, 0), (0.12, 0.05), (0.12, 0.12)], TRIM)
    e = 0.12
    if kind == "Carre":
        mb.box((W * 0.25, 0, 0.12), (W * 0.75, 0.2, 0.75), MUR)
        corniche(mb, W * 0.25 - 0.05, W * 0.75 + 0.05, [(0.03, 0.75), (0.08, 0.79), (0.08, 0.86)], TRIM)
        mb.box((0, 0, 0.12), (W * 0.25, 0.2, 0.40), MUR)
        mb.box((W * 0.75, 0, 0.12), (W, 0.2, 0.40), MUR)
        mb.box((W * 0.25 + 0.18, -0.015, 0.27), (W * 0.75 - 0.18, 0, 0.62), "TN_Tile_Blue")
    elif kind == "Rond":
        a = arc("Plein", W / 2, 0.34, W * 0.54, 28)                                   # même centre que la moulure : le mur monte jusque sous elle, sans jour
        mb.slab([(0, 0.12), (W, 0.12), (W, 0.34)] + [(x, max(z, 0.34)) for x, z in reversed(a)] + [(0, 0.34)], 0.0, 0.2, MUR)
        bandeau_arc(mb, W / 2, 0.34, W * 0.52, "Plein", 0.07, -0.05, 0.0, TRIM, n=28)
        with mb.at(W / 2, 0, 0.62, rx=90):
            mb.lathe([(0.2, 0.0), (0.2, 0.03), (0.0, 0.03)], "TN_Tile_Deco", seg=36, smooth=False)
    elif kind == "Triangle":
        mb.slab([(0, 0.12), (W, 0.12), (W / 2, 0.12 + W * 0.26)], 0.0, 0.2, MUR)
        t = 0.068                                                              # les deux rampants, d'un seul morceau : ils se rejoignent en onglet au sommet
        for a, b, y0, y1 in ((-t, t, -0.10, 0.0), (t * 0.35, t, -0.13, -0.10)):
            mb.slab([(0, 0.16 + a), (W / 2, 0.16 + W * 0.26 + a), (W, 0.16 + a), (W, 0.16 + b), (W / 2, 0.16 + W * 0.26 + b), (0, 0.16 + b)], y0, y1, TRIM)
    elif kind == "Volutes":
        for s in (1, -1):
            c = W / 2
            pts = [(c - s * (W / 2 - 0.05), 0.12)] + [(c - s * (W * 0.42 - W * 0.32 * t), 0.14 + 0.62 * t ** 1.8) for t in [k / 16 for k in range(17)]]
            fer(mb, pts, 0.10, TRIM, y=0.02, d=0.18)
            fer(mb, volute(c - s * (W * 0.10 + 0.02), 0.70, 0.11, s, 1.4, 90, 24), 0.05, TRIM, y=-0.0, d=0.2)
        mb.slab([(W * 0.08, 0.12), (W * 0.92, 0.12)] + [(W / 2 + (W * 0.42 - W * 0.32 * t), 0.12 + 0.60 * t ** 1.8) for t in [k / 6 for k in range(7)]]
                + [(W / 2 - (W * 0.42 - W * 0.32 * t), 0.12 + 0.60 * t ** 1.8) for t in [k / 6 for k in range(6, -1, -1)]], 0.02, 0.2, MUR)

        with mb.at(W / 2, 0.1, 0.72):
            mb.lathe([(0.10, 0), (0.12, 0.02), (0.12, 0.05), (0.07, 0.075), (0.045, 0.10), (0.055, 0.125), (0.095, 0.16), (0.118, 0.205), (0.120, 0.25), (0.100, 0.295), (0.060, 0.330), (0.028, 0.355), (0.020, 0.385), (0.0, 0.40)], TRIM, seg=24)


# --- pilastres et colonnes ------------------------------------------------------- #
def pilastre(mb, kind, h=H, w=0.3):
    p = 0.08
    mb.box((-w / 2 - 0.03, -p - 0.03, 0), (w / 2 + 0.03, 0, 0.22), TRIM)
    fut = {"Dore": TRIM, "Cannele": TRIM, "Pierre": "TN_Stone_Cut", "Ceramique": "TN_Tile_Deco"}[kind]
    mb.box((-w / 2, -p, 0.22), (w / 2, 0, h - 0.34), fut)
    if kind == "Cannele":
        for i in range(4):
            x = -w / 2 + 0.05 + i * (w - 0.10) / 3
            mb.cyl((x, -p, 0.32), (x, -p, h - 0.44), 0.016, TRIM, seg=6)
    if kind == "Pierre":
        for i in range(int((h - 0.56) / 0.3)):
            if i % 2 == 0:
                mb.box((-w / 2 - 0.025, -p - 0.02, 0.22 + i * 0.3), (w / 2 + 0.025, 0, 0.22 + i * 0.3 + 0.28), "TN_Stone_Cut")
    chap = "TN_Glaze_Yellow" if kind == "Dore" else TRIM
    mb.box((-w / 2 - 0.02, -p - 0.02, h - 0.34), (w / 2 + 0.02, 0, h - 0.30), chap)
    corbeille = [(-w / 2 + 0.01, h - 0.30), (w / 2 - 0.01, h - 0.30), (w / 2 + 0.05, h - 0.07), (-w / 2 - 0.05, h - 0.07)]
    mb.slab(corbeille, -p - 0.02, 0.0, chap)
    if kind == "Dore":                                                        # feuilles et volutes dorées
        for x, k in ((-0.10, 1.0), (0.0, 1.0), (0.10, 1.0), (-0.05, 0.72), (0.05, 0.72)):      # feuilles d'acanthe : nervure creuse, pointe qui s'enroule vers l'avant
            R_ = [(0.0, 0.034, 0.000), (0.25, 0.046, 0.010), (0.5, 0.044, 0.014), (0.75, 0.034, 0.024), (0.92, 0.020, 0.042), (0.98, 0.008, 0.050)]
            mb.grid([[(x + e * b, -p - 0.020 - 0.46 * c * k - 0.004 * (1 - abs(e)), h - 0.295 + 0.19 * t * k) for e in (-1, -0.5, 0, 0.5, 1)] for t, b, c in R_], chap, thick=0.006)
        for s in (-1, 1):
            fer(mb, volute(s * (w / 2 + 0.0), h - 0.12, 0.05, s, 1.3, 90, 10), 0.016, chap, y=-p - 0.03, d=0.03)
    mb.box((-w / 2 - 0.06, -p - 0.05, h - 0.07), (w / 2 + 0.06, 0, h), TRIM)


def colonne(mb, kind, h=3.0, r=0.14):
    """Colonne libre, pivot au centre du pied."""
    pierre = {"Marbre": "TN_Marble_White", "Torse": TRIM, "Jumelle": "TN_Marble_White", "Pilier": MUR, "Beton": "TN_Concrete", "Bleue": "TN_Tile_Blue"}[kind]
    xs = (-0.19, 0.19) if kind == "Jumelle" else (0.0,)
    L = 0.24 if kind != "Jumelle" else 0.40
    mb.box((-L, -0.24, 0), (L, 0.24, 0.12), "TN_Stone_Cut" if kind != "Beton" else "TN_Concrete")
    if kind == "Pilier":
        mb.box((-0.2, -0.2, 0.12), (0.2, 0.2, h - 0.12), pierre)
        mb.box((-0.215, -0.215, 0.12), (0.215, 0.215, 1.0), "TN_Tile_Deco")
        mb.box((-0.225, -0.225, 1.0), (0.225, 0.225, 1.05), TRIM)
    elif kind == "Beton":
        mb.cyl((0, 0, 0.0), (0, 0, h), 0.16, pierre, seg=14)
    else:
        for x in xs:
            with mb.at(x, 0, 0):
                mb.lathe([(r * 1.35, 0.12), (r * 1.4, 0.16), (r * 1.15, 0.19), (r * 1.25, 0.23), (r, 0.26)], "TN_Marble_White", seg=14, cap0=False, cap1=False)
                if kind == "Torse":
                    n, tours = 27, 3
                    m = 40
                    rows = []
                    for i in range(m + 1):
                        z = 0.26 + (h - 0.72) * i / m
                        rows.append([((r * (0.92 + 0.13 * math.cos(3 * (2 * PI * j / n - tours * 2 * PI * i / m)))) * math.cos(2 * PI * j / n),
                                      (r * (0.92 + 0.13 * math.cos(3 * (2 * PI * j / n - tours * 2 * PI * i / m)))) * math.sin(2 * PI * j / n), z) for j in range(n + 1)])
                    mb.grid(rows, pierre)
                else:
                    mb.cyl((0, 0, 0.26), (0, 0, h - 0.46), r, pierre, seg=14)
                mb.lathe([(r, h - 0.46), (r * 1.2, h - 0.44), (r * 1.2, h - 0.41), (r * 1.02, h - 0.38), (r * 1.15, h - 0.28), (r * 1.62, h - 0.16)], TRIM, seg=14, cap0=False, cap1=False)
                from .aides import feuille
                for k in range(8):                                             # chapiteau hafside : quatre grandes feuilles aux angles, quatre petites entre elles
                    g = k % 2 == 1
                    with mb.at(0, 0, 0, rz=45 * k):
                        with mb.at(0, -r * (1.04 if g else 1.02), h - 0.39):
                            feuille(mb, 0.13 if g else 0.10, 0.215 if g else 0.15, 0.115 if g else 0.060, TRIM)
    mb.box((-L, -0.24, h - 0.16), (L, 0.24, h), TRIM if kind != "Beton" else "TN_Concrete")


# --- arcades --------------------------------------------------------------------- #
def arcade(mb, kind, W=3.0, h=4.0, e=0.4, colonnes=False, deco="Trim"):
    w = W - 0.9 if not colonnes else W - 0.8 if kind in ("Outrepasse", "Oignon") else W - 0.5      # un arc à ventre déborde de ses naissances
    ht = haut_arc(kind, w)
    zi = min(2.4, h - ht - 0.45)
    if deco == "Ceramique":                                                     # la bande de carreaux passe tout entière sous la frise
        zi = min(zi, h - 0.33 - ht * (w + 0.36) / w)
    boites = mur_arc(mb, 0, W, zi - 0.02 if colonnes else 0, h, 0, e, w, zi, kind, MUR, n=24)
    if colonnes:
        for x in (0.0, W):
            with mb.at(x, e / 2, 0):
                mb.box((-0.2, -0.2, 0), (0.2, 0.2, 0.1), "TN_Stone_Cut")
                mb.lathe([(0.16, 0.1), (0.17, 0.15), (0.125, 0.2), (0.12, zi - 0.35), (0.14, zi - 0.33), (0.12, zi - 0.28), (0.19, zi - 0.12)], "TN_Marble_White", seg=12, cap0=False, cap1=False)
                mb.box((-0.24, -0.2, zi - 0.12), (0.24, 0.2, zi), TRIM)
        boites = [((-0.15, e / 2 - 0.15, 0), (0.15, e / 2 + 0.15, zi)), ((W - 0.15, e / 2 - 0.15, 0), (W + 0.15, e / 2 + 0.15, zi)), ((0, 0, zi + ht * 0.9), (W, e, h))]
    else:
        for x0, x1 in ((0, W / 2 - w / 2), (W / 2 + w / 2, W)):
            mb.box((x0, -0.03, zi - 0.10), (x1, e + 0.03, zi), TRIM)            # imposte
            mb.box((x0, -0.02, 0), (x1, 0, 0.5), "TN_Stone_Cut")
    if deco == "Trim":
        bandeau_arc(mb, W / 2, zi, w, kind, 0.12, -0.03, 0.0, TRIM, n=24)
    elif deco == "Claveaux":                                                    # claveaux bicolores
        a, b = arc(kind, W / 2, zi, w, 13), None
        k = (w + 0.5) / w
        for i in range(len(a) - 1):
            p, q = a[i], a[i + 1]
            P, Q = [(W / 2 + (x - W / 2) * k, zi + (z - zi) * k) for x, z in (p, q)]
            if max(P[1], Q[1]) < h:
                mb.prism([p, P, Q, q], -0.02, 0.0, "TN_Stone_Cut" if i % 2 else "TN_Tile_Blue")
    elif deco == "Ceramique":
        bandeau_arc(mb, W / 2, zi, w, kind, 0.18, -0.02, 0.0, "TN_Tile_Deco", n=24)
        mb.box((0, -0.02, h - 0.30), (W, 0, h - 0.05), "TN_Tile_Blue")
    corniche(mb, 0, W, [(0.04, h - 0.05), (0.08, h - 0.03), (0.08, h)], TRIM)
    return boites


# --- bow-windows et loggias --------------------------------------------------------- #
def bow_oriental(mb, W=2.0, D=0.7, h=2.6):
    """Encorbellement à moucharabieh (gannaria) : consoles, soubassement plein, claies, toit de tuiles."""
    for x in (0.25, W - 0.25):
        mb.prism([(0, -0.55), (0, 0), (-D, 0), (-D, -0.10), (-D * 0.55, -0.16), (-0.12, -0.5)], x - 0.07, x + 0.07, "TN_Wood_Sky", plane="YZ")
    mb.box((0, -D, 0), (W, 0, 0.08), "TN_Wood_Sky")
    mb.box((0, -D, h - 0.1), (W, 0, h), "TN_Wood_Sky")
    nf, ns = 4, 2
    def pan(x0, y0, x1, y1, n):
        L = math.hypot(x1 - x0, y1 - y0)
        with mb.at(x0, y0, 0, rz=math.degrees(math.atan2(y1 - y0, x1 - x0))):
            for i in range(n + 1):
                x = i * L / n
                mb.box((x - 0.035, 0, 0.08), (x + 0.035, 0.07, h - 0.1), "TN_Wood_Sky")
            mb.box((0, 0.005, 0.80), (L, 0.065, 0.88), "TN_Wood_Sky")
            mb.box((0, 0.025, 0.08), (L, 0.045, 0.80), "TN_Wood_Sky")
            for i in range(n):
                a, b = i * L / n + 0.035, (i + 1) * L / n - 0.035
                m = 5
                for k in range(m):                                             # claie croisée
                    z = 0.88 + (h - 0.98) * (k + 0.5) / m
                    mb.box((a, 0.03, z - 0.012), (b, 0.042, z + 0.012), "TN_Wood_Sky")
                for k in range(3):
                    x = a + (b - a) * (k + 0.5) / 3
                    mb.box((x - 0.012, 0.042, 0.88), (x + 0.012, 0.054, h - 0.1), "TN_Wood_Sky")
                mb.box(((a + b) / 2 - 0.10, 0.018, 0.25), ((a + b) / 2 + 0.10, 0.03, 0.62), "TN_Wood_Sky")
    pan(0, -D, W, -D, nf)
    pan(0, 0, 0, -D + 0.07, ns)
    pan(W, -D + 0.07, W, 0, ns)
    brut(mb, [(-0.08, -D - 0.12, h), (W + 0.08, -D - 0.12, h), (W + 0.08, 0, h), (-0.08, 0, h), (0.15, 0, h + 0.42), (W - 0.15, 0, h + 0.42)],
         [(0, 3, 2, 1), (0, 1, 5, 4), (3, 4, 5, 2), (0, 4, 3), (1, 2, 5)], "TN_Tile_Roof_Green")


def bow_beton(mb, W=2.4, D=0.6, h=2.9):
    """Bow-window à pans coupés des immeubles des années 50 : trois fenêtres, allège et linteau pleins."""
    P = [(0, 0), (0.45, -D), (W - 0.45, -D), (W, 0)]
    base = [(x, y) for x, y in P]
    for z0, z1, m in ((-0.12, 0.0, TRIM), (0.0, 0.85, MUR), (h - 0.5, h, MUR), (h, h + 0.08, TRIM)):
        k = 0.05 if m == TRIM else 0.0
        q = [(x + (-k if x < W / 2 else k), y - (k if y < 0 else 0)) for x, y in base]
        mb.prism(q, z0, z1, m, plane="XY")
    for (x0, y0), (x1, y1) in zip(P, P[1:]):
        L = math.hypot(x1 - x0, y1 - y0)
        with mb.at(x0, y0, 0, rz=math.degrees(math.atan2(y1 - y0, x1 - x0))):
            a = 0.07
            mb.box((0, 0, 0.85), (a, 0.12, h - 0.5), MUR)
            mb.box((L - a, 0, 0.85), (L, 0.12, h - 0.5), MUR)
            for z in (0.85, h - 0.55):
                mb.box((a, 0.03, z), (L - a, 0.08, z + 0.05), "TN_Alu_Frame")
            n = 2 if L > 1 else 1
            for i in range(n + 1):
                x = a + (L - 2 * a) * i / n
                mb.box((x - 0.022, 0.03, 0.9), (x + 0.022, 0.08, h - 0.55), "TN_Alu_Frame")
            mb.box((a, 0.052, 0.9), (L - a, 0.058, h - 0.55), "TN_Glass")
            mb.box((-0.02, -0.04, 0.80), (L + 0.02, 0.04, 0.85), TRIM)


def loggia_vitree(mb, W=3.0, D=1.0, h=2.8, mat="TN_Alu_Brown"):
    """Balcon fermé après coup par des baies d'aluminium brun."""
    mb.box((0, -D, -0.15), (W, 0, 0), "TN_Concrete")
    mb.box((0, -D, 0), (W, -D + 0.1, 0.9), MUR)
    for x in (0, W - 0.1):
        mb.box((x, -D + 0.1, 0), (x + 0.1, 0, 0.9), MUR)
    mb.box((-0.03, -D - 0.03, h), (W + 0.03, 0, h + 0.10), "TN_Concrete")
    def baie(x0, y0, x1, y1, n):
        L = math.hypot(x1 - x0, y1 - y0)
        with mb.at(x0, y0, 0, rz=math.degrees(math.atan2(y1 - y0, x1 - x0))):
            for z in (0.9, h - 0.06, 2.1):
                mb.box((0, 0.02, z), (L, 0.08, z + 0.05), mat)
            for i in range(n + 1):
                x = min(max(i * L / n, 0.025), L - 0.025)
                mb.box((x - 0.025, 0.02, 0.95), (x + 0.025, 0.08, h - 0.06), mat)
            mb.box((0.03, 0.047, 0.95), (L - 0.03, 0.053, h - 0.06), "TN_Glass")
    baie(0, -D, W, -D, 4)
    baie(0.0, 0, 0.0, -D, 2)
    baie(W, -D, W, 0, 2)


def bow_rond(mb, R=1.0, h=2.9):
    """Bow-window arrondi (style paquebot)."""
    n = 16
    P = [(R - R * math.cos(PI * i / n), -R * 0.75 * math.sin(PI * i / n)) for i in range(n + 1)]
    for z0, z1, m, k in ((-0.15, 0.0, TRIM, 0.05), (0.0, 0.9, MUR, 0), (h - 0.45, h, MUR, 0), (h, h + 0.08, TRIM, 0.05)):
        q = [((x - R) * (1 + k / R) + R, y * (1 + k / R)) for x, y in P]
        if m == MUR:                                                            # paroi courbe d'une seule nappe : l'enduit suit l'arrondi sans raccord
            mb.grid([[(x, y, z) for x, y in q] for z in (z0, z1)], m, thick=0.12)
        else:
            mb.prism(q, z0, z1, m, plane="XY")
    for i, ((x0, y0), (x1, y1)) in enumerate(zip(P, P[1:])):
        L = math.hypot(x1 - x0, y1 - y0)
        with mb.at(x0, y0, 0, rz=math.degrees(math.atan2(y1 - y0, x1 - x0))):
            if i % 2 == 0:
                mb.box((-0.025, 0.02, 0.9), (0.025, 0.08, h - 0.45), "TN_Alu_Frame")
            for z in (0.9, h - 0.5):
                mb.box((0.02, 0.02, z), (L - 0.02, 0.08, z + 0.05), "TN_Alu_Frame")
            mb.box((0.02, 0.047, 0.95), (L - 0.02, 0.053, h - 0.5), "TN_Glass")
    for z in (0.30, 0.45, 0.60):                                                 # filets paquebot
        mb.sweep([((x - R) * 1.015 + R, y * 1.015, z) for x, y in P], 0.018, "TN_Paint_Blue", seg=6)


# --- petits toits et auvents maçonnés --------------------------------------------------- #
def casquette(mb, W, D, mat="TN_Roof_Clay", consoles=2, bois=True):
    """Petit auvent de tuiles au-dessus d'une porte ou d'une fenêtre, sur consoles."""
    p = 0.42
    z1 = D * p
    brut(mb, [(0, -D, 0), (W, -D, 0), (W, 0, z1), (0, 0, z1), (0, -D, 0.05), (W, -D, 0.05), (W, 0, z1 + 0.05), (0, 0, z1 + 0.05)],
         [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (0, 4, 7, 3)], "TN_Terracotta" if mat == "TN_Roof_Clay" else "TN_Glaze_Green")
    from .aides import tuiles_canal
    t = "TN_Terracotta" if mat == "TN_Roof_Clay" else "TN_Glaze_Green"
    tuiles_canal(mb, W, (-D - 0.02, 0.048), (-0.005, 0.048 + (D + 0.015) * p), t, pas=0.175, rangs=3 if W < 2.5 else 2, R=0.062, graine=t)
    m = "TN_Wood_Dark" if bois else TRIM
    for i in range(consoles):
        x = 0.12 + (W - 0.24) * i / max(1, consoles - 1)
        if bois:
            mb.beam((x, 0, -0.30), (x, -D * 0.75, -0.02 + D * 0.25 * p - 0.03), 0.06, 0.06, m)
            mb.box((x - 0.03, -0.05, -0.36), (x + 0.03, 0, z1 - 0.02), m)
        else:
            mb.prism([(-D * 0.35, -0.08), (-D * 0.8, D * 0.2 * p - 0.02), (0, z1 - 0.02), (0, -0.32)], x - 0.05, x + 0.05, m, plane="YZ")


def auvent_vague(mb, W=1.6, D=0.7):
    """Auvent de béton ondulé des années 60."""
    n = 14
    rows = []
    for y in (0.0, -D):
        rows.append([(W * j / n, y, 0.09 * math.sin(2 * PI * j / n) + 0.02) for j in range(n + 1)])
    mb.grid(rows, "TN_WallPaint", thick=0.09)


def auvent_arque(mb, W=1.6, D=0.6):
    n = 12
    rows = []
    for y in (0.0, -D):
        rows.append([(W / 2 - W / 2 * math.cos(PI * j / n), y, 0.34 * math.sin(PI * j / n)) for j in range(n + 1)])
    mb.grid(rows, "TN_WallPaint", thick=0.08)
    for x in (0.08, W - 0.08):
        mb.prism([(0, -0.35), (0, 0.0), (-D * 0.8, 0.0), (-0.1, -0.28)], x - 0.05, x + 0.05, TRIM, plane="YZ")


# --- claustras et brise-soleil --------------------------------------------------------- #
def claustra(mb, kind, s=1.0, e=0.12, mat=MUR):
    """Panneau ajouré de 1 m x 1 m en éléments moulés."""
    b = 0.05
    for a, c in (((0, 0), (s, b)), ((0, s - b), (s, s)), ((0, b), (b, s - b)), ((s - b, b), (s, s - b))):
        mb.box((a[0], 0, a[1]), (c[0], e, c[1]), mat)
    i0, i1 = b, s - b
    L = i1 - i0
    if kind == "Cercles":
        n = 3
        r = L / n / 2
        for i in range(n):
            for k in range(n):
                fer(mb, cercle(i0 + r * (2 * i + 1), i0 + r * (2 * k + 1), r - 0.012, 12), 0.030, mat, y=e / 2, d=e * 0.8)
    elif kind == "NidAbeille":
        r = L / 5.2                                                             # vrai nid d'abeille : chaque côté une seule fois, coupé dans le cadre
        dz, vus = r * math.sqrt(3), set()
        for i in range(-1, 5):
            for k in range(-1, 5):
                cx, cz = 0.5 + (i - 1.5) * r * 1.5 - r * 0.75, 0.5 + (k - 1.5) * dz + (dz / 2 if i % 2 else 0)
                S = [(cx + r * math.cos(PI / 3 * j), cz + r * math.sin(PI / 3 * j)) for j in range(6)]
                for p, q in zip(S, S[1:] + S[:1]):
                    m = (round(p[0] + q[0], 3), round(p[1] + q[1], 3))
                    if m in vus:
                        continue
                    vus.add(m)
                    t0, t1 = 0.0, 1.0
                    for o, e_ in ((0, i0 - 0.008), (1, i0 - 0.008)):
                        for sg, lim in ((1, e_), (-1, i1 + 0.008)):               # coupe contre les quatre bords
                            u, v = sg * (p[o] - lim), sg * (q[o] - lim)
                            if u < 0 and v < 0:
                                t0, t1 = 1.0, 0.0
                            elif u * v < 0:
                                t = u / (u - v)
                                t0, t1 = (max(t0, t), t1) if u < 0 else (t0, min(t1, t))
                    if t1 - t0 > 0.02:
                        fer(mb, [(p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t) for t in (t0, t1)], 0.030, mat, y=e / 2, d=e * 0.8)
    elif kind == "Losanges":
        n = 3
        for i in range(-n + 1, n):
            for sgn in (1, -1):
                pts = []
                for t in (0.0, 1.0):
                    pts.append((t * L, t * L * sgn + (0 if sgn > 0 else L) + i * L / n))
                (xa, za), (xb, zb) = pts
                ta = max(0.0, (0 - za) / (zb - za) if sgn > 0 else (L - za) / (zb - za))
                tb = min(1.0, (L - za) / (zb - za) if sgn > 0 else (0 - za) / (zb - za))
                if tb - ta > 0.05:
                    p0, p1 = [(i0 + xa + (xb - xa) * t, i0 + za + (zb - za) * t) for t in (ta, tb)]
                    fer(mb, [p0, p1], 0.034, mat, y=e / 2, d=e * 0.8)
    elif kind == "Etoile":
        n = 2
        r = L / n / 2
        for i in range(n):
            for k in range(n):
                cx, cz = i0 + r * (2 * i + 1), i0 + r * (2 * k + 1)
                p = [(cx + (r if j % 2 == 0 else r * 0.62) * math.cos(PI * j / 8), cz + (r if j % 2 == 0 else r * 0.62) * math.sin(PI * j / 8)) for j in range(17)]
                fer(mb, p, 0.026, mat, y=e / 2, d=e * 0.8)
                fer(mb, cercle(cx, cz, r * 0.34, 8), 0.022, mat, y=e / 2, d=e * 0.8)
    elif kind == "Ecailles":
        n = 4
        r = L / n / 2
        for k in range(5):
            for i in range(n + (k % 2)):
                cx = i0 + r * (2 * i + 1) - (r if k % 2 else 0)
                p = [(min(max(cx - r * math.cos(PI * j / 8), i0), i1), i0 + k * L / 5 + r * 1.35 * math.sin(PI * j / 8)) for j in range(9)]
                fer(mb, p, 0.026, mat, y=e / 2, d=e * 0.8)
    elif kind == "Croix":
        n = 3
        q = L / n
        for i in range(n):
            for k in range(n):
                x, z, c = i0 + q * i, i0 + q * k, q * 0.33                          # chaque case est percée d'une croix : quatre coins pleins, un voile entre les cases
                for a, a_ in ((0, c), (q - c, q)):
                    for g, g_ in ((0, c), (q - c, q)):
                        mb.box((x + a, 0.012, z + g), (x + a_, e - 0.012, z + g_), mat)
                if i:
                    mb.box((x - 0.024, 0.022, z + c), (x + 0.024, e - 0.022, z + q - c), mat)
                if k:
                    mb.box((x + c, 0.022, z - 0.024), (x + q - c, e - 0.022, z + 0.024), mat)


def brise_soleil(mb, kind, W=3.0, h=H):
    if kind == "LamesBleues":
        n = 12
        for i in range(n):
            with mb.at((i + 0.5) * W / n, -0.18, 0, rz=28):
                mb.box((-0.012, -0.12, 0.1), (0.012, 0.12, h - 0.1), "TN_Alu_Panel_Blue")
        for z in (0.06, h - 0.1):
            mb.box((0, -0.24, z), (W, -0.12, z + 0.05), "TN_Alu_Dark")
        for x in (0.2, W - 0.2):
            for z in (0.06, h - 0.1):
                mb.box((x - 0.025, -0.12, z), (x + 0.025, 0, z + 0.05), "TN_Alu_Dark")
    elif kind == "BetonCasiers":
        nx, nz = 5, 4
        for i in range(nx + 1):
            mb.box((min(max(i * W / nx, 0.03), W - 0.03) - 0.03, -0.35, 0), (min(max(i * W / nx, 0.03), W - 0.03) + 0.03, 0, h), MUR)
        for k in range(nz + 1):
            z = min(max(k * h / nz, 0.03), h - 0.03)
            for i in range(nx):
                mb.box((i * W / nx + 0.03, -0.33, z - 0.03), ((i + 1) * W / nx - 0.03, 0, z + 0.03), MUR)
    else:                                                                       # BoisHorizontal
        for x in (0.05, W / 2, W - 0.05):
            mb.box((x - 0.03, -0.16, 0), (x + 0.03, -0.02, h), "TN_Metal_Dark")
        n = 18
        for i in range(n):
            z = 0.08 + i * (h - 0.16) / (n - 1)
            with mb.at(0, -0.17, z, rx=30):
                mb.box((0, -0.045, -0.011), (W, 0.045, 0.011), "TN_Wood_Brown")


def soubassement(mb, W, kind):
    h = {"Bleu": 1.0, "Zellige": 1.2, "Marbre": 0.9, "Ciment": 0.7, "Gres": 1.1, "PierreSeche": 0.8}[kind]
    m = {"Bleu": "TN_Paint_Blue", "Zellige": "TN_Tile_Deco", "Marbre": "TN_Marble_Dark", "Ciment": "TN_Wall_Roughcast", "Gres": "TN_Tile_Brown", "PierreSeche": "TN_Stone_Rubble"}[kind]
    e = {"Bleu": 0.012, "PierreSeche": 0.07}.get(kind, 0.03)
    mb.box((0, -e, 0), (W, 0, h), m)
    if kind == "Zellige":
        mb.box((0, -e - 0.012, h), (W, 0, h + 0.06), "TN_Tile_Blue")
        mb.box((0, -e - 0.006, 0), (W, -e, 0.12), "TN_Tile_Blue")
    elif kind in ("Marbre", "Gres"):
        mb.box((0, -e - 0.012, h), (W, 0, h + 0.03), TRIM)
    elif kind == "Ciment":
        corniche(mb, 0, W, [(e, h), (0.0, h + 0.04)], "TN_Wall_Roughcast")


def encadrement(mb, oid, kind):
    """Encadrements de baies : céramique, bleu peint, pierre à crossettes, clé dorée."""
    w, h = ouv(oid)
    porte = oid[0] in "DPGS"
    z0 = 0.0
    b = 0.16
    if kind == "BleuPeint":
        for a, c in (((-b, z0), (0, h)), ((w, z0), (w + b, h)), ((-b, h), (w + b, h + b))):
            mb.box((a[0], -0.012, a[1]), (c[0], 0, c[1]), "TN_Paint_Blue")
        if not porte:
            mb.box((-b, -0.012, -b), (w + b, 0, 0), "TN_Paint_Blue")
    elif kind == "Zellige":
        for a, c in (((-b, z0), (0, h)), ((w, z0), (w + b, h)), ((-b, h), (w + b, h + b))):
            mb.box((a[0], -0.02, a[1]), (c[0], 0, c[1]), "TN_Tile_Deco")
        c = b + 0.03
        for a, q in (((-c, z0), (-b, h + b)), ((w + b, z0), (w + c, h + b)), ((-c, h + b), (w + c, h + c))):
            mb.box((a[0], -0.035, a[1]), (q[0], 0, q[1]), "TN_Tile_Blue")
        if not porte:
            mb.box((-c, -0.07, -0.05), (w + c, 0, 0), TRIM)
    elif kind == "Crossettes":
        for a, c in (((-b, z0), (0, h)), ((w, z0), (w + b, h)), ((-b - 0.08, h), (w + b + 0.08, h + b))):
            mb.box((a[0], -0.035, a[1]), (c[0], 0, c[1]), "TN_Stone_Cut")
        mb.slab([(w / 2 - 0.07, h - 0.02), (w / 2 + 0.07, h - 0.02), (w / 2 + 0.11, h + b + 0.05), (w / 2 - 0.11, h + b + 0.05)], -0.07, -0.0, "TN_Stone_Cut")
        corniche(mb, -b - 0.12, w + b + 0.12, [(0.04, h + b), (0.12, h + b + 0.05), (0.12, h + b + 0.10)], TRIM)
        if not porte:
            mb.box((-b - 0.05, -0.09, -0.07), (w + b + 0.05, 0, 0), "TN_Stone_Cut")
    elif kind == "Oignon":
        zi = h
        bandeau_arc(mb, w / 2, zi, w + 0.02, "Oignon", 0.10, -0.05, 0.0, TRIM, z0=z0, n=16)
        a = arc("Oignon", w / 2, zi, w, 16)
        mb.slab([(0, h)] + a[1:-1] + [(w, h)], -0.012, 0.0, "TN_Tile_Blue")
        if not porte:
            mb.box((-0.14, -0.08, -0.06), (w + 0.14, 0, 0), TRIM)


def build(kit):
    f = Atelier(kit, "Facades")
    for kind, oids in (("Brick", ("WS", "WM", "WL", "PF", "D1")), ("Block", ("WM", "WL", "D1", "SH")), ("Planks", ("WN", "WM", "WL", "D1")),
                       ("Plaster", ("WM", "D1")), ("Sheet", ("WM", "WL", "D1", "SH"))):
        for oid in oids:
            f(f"Blocked_{kind}_{oid}", lambda mb, o=oid, k=kind: muree(mb, o, k), ["blocked", "infill", f"opening_{oid}"] + (["nappe"] if kind == "Sheet" else []),
              placement="opening_anchor", opening=oid, w=ouv(oid)[0], h=ouv(oid)[1], standing="pauvre", poids=0.5)
    c = Atelier(kit, "Claddings")
    for nom, mat, e, autres in (("Slab", "TN_Stone_Cut", 0.03, ("TN_Granite", "TN_Marble_White", "TN_Marble_Dark", "TN_Stone_Cladding", "TN_Wood_Brown", "TN_Stone_Tile")), ("StoneRubble", "TN_Stone_Rubble", 0.08, ("TN_Brick_Old", "TN_Wall_Stone_Bare", "TN_Wall_Hollow_Block", "TN_Wall_Worn")),
                                ("Tiles", "TN_Tile_Facade", 0.02, ("TN_Tile_Deco", "TN_Tile_Deco_B", "TN_Tile_Deco_C", "TN_Tile_Deco_D", "TN_Tile_Blue", "TN_Tile_White", "TN_Tile_Sky", "TN_Wall_Roughcast", "TN_Tile_Black", "TN_Tile_Mosaic", "TN_Brick_Pink", "TN_Wall_Stucco", "TN_Wall_Ribbed", "TN_Wall_Red_Old"))):
        for W in (1.0, 3.0):
            c(f"{nom}_W{int(W * 100)}", lambda mb, W=W, m=mat, e=e: parement(mb, W, H, m, e), ["cladding", "module"], width=W, height=H, collision="none", couleurs=teintes(mat, *autres))
    for W in (1.0, 3.0):
        c(f"BluePanels_W{int(W * 100)}", lambda mb, W=W: panneaux_bleus(mb, W), ["cladding", "modern"], width=W, height=H, collision="none", style="moderne")
    for W, n in ((1.0, 1), (3.0, 3)):
        c(f"CurtainWall_W{int(W * 100)}", lambda mb, W=W, n=n: rideau_droit(mb, W, nx=n), ["curtain_wall", "modern", "glass"], width=W, height=H, style="moderne", standing="riche")
        c(f"CurtainWallBrown_W{int(W * 100)}", lambda mb, W=W, n=n: rideau_droit(mb, W, "TN_Alu_Brown", n, 0.45), ["curtain_wall", "glass"], width=W, height=H, style="annees80")
    c("CurtainWall_Curved_R400", rideau_courbe, ["curtain_wall", "modern", "corner", "glass"], radius=4.0, angle=22.5, height=H, style="moderne", standing="riche", collision="boxes")
    for k in ("Bleu", "Zellige", "Marbre", "Ciment", "Gres", "PierreSeche"):
        for W in (1.0, 3.0):
            c(f"Base_{ {'Bleu': 'BluePaint', 'Zellige': 'Zellige', 'Marbre': 'Marble', 'Ciment': 'Cement', 'Gres': 'Stoneware', 'PierreSeche': 'DryStone'}[k]}_W{int(W * 100)}",
              lambda mb, k=k, W=W: soubassement(mb, W, k), ["plinth", "ground_only", "cladding"], width=W, etages="rdc", collision="none")
    b = Atelier(kit, "Bands", collision="none")
    for nom, fn in (("Dentils", denticules), ("Ogee", doucine), ("Stepped", gradins), ("Modillions", modillons), ("Genoise", genoise), ("GreenTiles", auvent_vert),
                    ("Ceramic", bandeau_ceramique)):
        for W in (1.0, 3.0):
            b(f"Cornice_{nom}_W{int(W * 100)}", lambda mb, W=W, fn=fn: fn(mb, W), ["cornice", "trim", "band"], width=W, placement="facade_top", **(dict(couleurs=teintes("TN_Tile_Blue", "TN_Tile_Deco", "TN_Tile_Deco_B", "TN_Tile_Green")) if nom == "Ceramic" else {}))
    for k, en in (("Losanges", "Diamonds"), ("Etoiles", "Stars"), ("Vagues", "Waves")):
        for W in (1.0, 3.0):
            b(f"Frieze_{en}_W{int(W * 100)}", lambda mb, W=W, k=k: frise(mb, W, k), ["frieze", "ceramic", "trim"], width=W)
    p = Atelier(kit, "Parapets")
    for k, en in (("Gradins", "Stepped"), ("Pointe", "Pointed"), ("Rond", "Rounded"), ("Fort", "Fortress")):
        p(f"Merlons_{en}_W100", lambda mb, k=k: merlons(mb, k, frise=False), ["parapet", "crenel"], width=1.0, placement="parapet_top")
        p(f"MerlonsFrieze_{en}_W100", lambda mb, k=k: merlons(mb, k, frise=True), ["parapet", "crenel", "ceramic"], width=1.0, placement="parapet_top")
    d = Atelier(kit, "Facades", collision="none")
    d("Panel_TreeVase_W120", lambda mb: arbre_vase(mb), ["panel", "ceramic", "identity"], poids=0.2)
    d("Panel_TreeVase_Arched_W120", lambda mb: arbre_vase(mb, haut="Arc"), ["panel", "ceramic", "identity"], poids=0.2)
    d("Panel_Tiles_W080", lambda mb: cadre_carreaux(mb, 0.8, 1.2, "TN_Tile_Blue", "TN_Tile_Deco"), ["panel", "ceramic"], poids=0.4,
      couleurs=teintes("TN_Tile_Deco", "TN_Tile_Deco_B", "TN_Tile_Deco_C", "TN_Tile_Deco_D", "TN_Tile_White", "TN_Tile_Yellow"))
    d("Ceramic_Lozenge_90", losange, ["ceramic", "medallion"], poids=0.4)
    d("Ceramic_Medallion_60", lambda mb: medaillon(mb, 0.3), ["ceramic", "medallion"], poids=0.4)
    d("Ceramic_Medallion_90", lambda mb: medaillon(mb, 0.45, "TN_Tile_Deco_B"), ["ceramic", "medallion"], poids=0.3)
    f("Wall_Fountain", fontaine, ["fountain", "ceramic", "identity", "ground_only"], poids=0.1)
    for k, en in (("Carre", "Square"), ("Rond", "Round"), ("Triangle", "Triangle"), ("Volutes", "Scroll")):
        for W in (2.0, 3.0):
            f(f"Pediment_Roof{en}_W{int(W * 100)}", lambda mb, k=k, W=W: fronton(mb, W, k), ["pediment", "roof_edge"], width=W, placement="parapet", poids=0.3)
    for k, en in (("Dore", "Gilded"), ("Cannele", "Fluted"), ("Pierre", "Quoined"), ("Ceramique", "Tiled")):
        for h in (3.0, 4.0):
            f(f"Pilaster_{en}_H{int(h * 100)}", lambda mb, k=k, h=h: pilastre(mb, k, h), ["pilaster", "trim"], height=h)
    for k, en in (("Marbre", "Marble"), ("Torse", "Twisted"), ("Jumelle", "Twin"), ("Pilier", "TiledPillar"), ("Beton", "Concrete")):
        for h in (2.6, 3.4):
            f(f"Column_{en}_H{int(h * 100)}", lambda mb, k=k, h=h: colonne(mb, k, h), ["column"], height=h, etages="rdc", **(dict(couleurs=teintes("TN_Marble_White", "TN_Tile_Blue", "TN_Stone_Cut")) if k == "Marbre" else {}))
    a = Atelier(kit, "Arcades")
    for k, en in (("Plein", "Round"), ("Outrepasse", "Horseshoe"), ("Brise", "Pointed"), ("Oignon", "Onion"), ("Segment", "Segmental")):
        for v, (col, deco) in (("Piers", (False, "Trim")), ("Columns", (True, "Trim")), ("Voussoirs", (False, "Claveaux")), ("Ceramic", (True, "Ceramique"))):
            if k in ("Segment", "Oignon") and v == "Voussoirs":
                continue
            mb = MB()
            bx = arcade(mb, k, colonnes=col, deco=deco)
            kit.add("Arcades", f"{en}_{v}_W300", mb, tags=["arcade", "ground_only", "gallery"],
                    meta=dict(width=3.0, height=4.0, collision_boxes=bx, etages="rdc", style="neo-mauresque" if k != "Plein" else "colonial", poids=0.4, standing="moyen"))
    f("Bay_Oriental_W200", bow_oriental, ["bay", "mashrabiya", "upper", "identity"], collision="bbox", etages="etage", style="medina", poids=0.3)
    f("Bay_Canted_W240", bow_beton, ["bay", "upper", "glass"], etages="etage", style="colonial", poids=0.4)
    f("Bay_Rounded_W200", bow_rond, ["bay", "upper", "glass"], etages="etage", style="paquebot", poids=0.3)
    f("Bay_GlazedLoggia_W300", loggia_vitree, ["bay", "loggia", "upper", "glass"], etages="etage", style="annees80", poids=0.5, couleurs=teintes("TN_Alu_Brown", "TN_Alu_Frame", "TN_Alu_Dark"))
    for W in (1.2, 1.8, 3.0):
        f(f"TileHood_Clay_W{int(W * 100)}", lambda mb, W=W: casquette(mb, W, 0.55, consoles=max(2, round(W))), ["hood", "tiles"], width=W, projection=0.55, collision="none")
        f(f"TileHood_Green_W{int(W * 100)}", lambda mb, W=W: casquette(mb, W, 0.5, "TN_Tile_Green", max(2, round(W)), False), ["hood", "tiles"], width=W, projection=0.5, collision="none", style="neo-mauresque")
    f("Hood_Wave_W160", auvent_vague, ["hood", "concrete"], width=1.6, projection=0.7, collision="none", style="annees60")
    f("Hood_Arched_W160", auvent_arque, ["hood", "concrete"], width=1.6, projection=0.6, collision="none")
    for k, en in (("Cercles", "Circles"), ("NidAbeille", "Honeycomb"), ("Losanges", "Diamonds"), ("Etoile", "Stars"), ("Ecailles", "Scales"), ("Croix", "Crosses")):
        f(f"Screen_{en}_100x100", lambda mb, k=k: claustra(mb, k), ["claustra", "perforated", "module"], width=1.0, height=1.0)
    for k, en in (("LamesBleues", "BlueFins"), ("BetonCasiers", "ConcreteGrid"), ("BoisHorizontal", "WoodSlats")):
        f(f"BriseSoleil_{en}_W300", lambda mb, k=k: brise_soleil(mb, k), ["brise_soleil"], width=3.0, height=H, style="moderne", collision="bbox")
    for k, en, oids in (("BleuPeint", "BluePaint", ("WS", "WN", "WM", "WL", "PF", "D1", "D2")), ("Zellige", "Zellige", ("WN", "WM", "WL", "PF", "D1", "D2")),
                        ("Crossettes", "StoneKey", ("WN", "WM", "PF", "D1", "D2")), ("Oignon", "Onion", ("WN", "WM", "D1", "D2"))):
        for oid in oids:
            f(f"Surround_{en}_{oid}", lambda mb, k=k, o=oid: encadrement(mb, o, k), ["surround", "trim", f"opening_{oid}"], placement="opening_anchor", opening=oid, w=ouv(oid)[0], h=ouv(oid)[1], collision="none")
