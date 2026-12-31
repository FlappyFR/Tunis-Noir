"""Enseignes VIERGES (le jeu écrit les noms), panneaux routiers et mobilier de rue de La Goulette.

Pivot : au pied, au centre, face vers -Y (la chaussée). Enseignes murales : milieu, contre le mur.
Étiquettes utiles aux déformations : « poteau » (Plie, Penche), « cabossable » (Choc), « ecrasable » (Ecrase).
"""
import math

from mathutils import Vector

from .aides import brut, cadre, cercle, courbe, fer, pli, rnd_de, volute
from .core import MB, arc_points
from . import g_refaits as ref
from . import marchandises as mar
from .neuf import Atelier, ancre, teintes

PI = math.pi
D, G, TRIM, MUR = "TN_Metal_Dark", "TN_Metal_Galva", "TN_Plaster_Trim", "TN_WallPaint"
FONTE, OCRE, BLANC = "TN_Metal_Dark", "TN_Metal_Gold", "TN_Paint_White"


# --------------------------------------------------------------------------- #
# Enseignes de commerce (surface d'écriture : ancre « Texte », largeur et hauteur utiles)
# --------------------------------------------------------------------------- #
def _texte(x, y, z, w, h, rz=0):
    return ancre("Texte", "sign_text", (x, y, z), rot_z=rz, width=round(w, 3), height=round(h, 3))


def bandeau(mb, W, h, fond, bord, e=0.10):
    n = max(2, round(W / 1.2))                                            # tôles posées bord à bord, joint de 4 mm
    for i in range(n):
        mb.box((-W / 2 + W * i / n + (0.002 if i else 0), -e, 0), (-W / 2 + W * (i + 1) / n - (0.002 if i < n - 1 else 0), 0, h), fond)
    for a, b in (((-W / 2 - 0.02, 0 - 0.02), (W / 2 + 0.02, 0.02)), ((-W / 2 - 0.02, h - 0.02), (W / 2 + 0.02, h + 0.02)), ((-W / 2 - 0.02, 0.02), (-W / 2 + 0.02, h - 0.02)), ((W / 2 - 0.02, 0.02), (W / 2 + 0.02, h - 0.02))):
        mb.box((a[0], -e - 0.015, a[1]), (b[0], 0, b[1]), bord)
    for i in range(n):                                                    # chaque tôle est tenue par des vis à tête ronde, et le cadre par des équerres
        xa, xb = -W / 2 + W * i / n + 0.05, -W / 2 + W * (i + 1) / n - 0.05
        for x in (xa, 0.5 * (xa + xb), xb):
            for z in (0.05, h - 0.05):
                mb.dome((x, -e, z), 0.009, "TN_Metal_Galva", normal=(0, -1, 0), h=0.005, seg=6, steps=1, lod_max=0)
    for x in (-W / 2 - 0.02, W / 2 + 0.02 - 0.09):
        for z in (-0.02, h + 0.02 - 0.09):
            mb.box((x, -e - 0.018, z), (x + 0.09, -e - 0.015, z + 0.09), bord, lod_max=0)
    return [_texte(0, -e - 0.002, h / 2, W - 0.2, h - 0.12)]


def caisson(mb, W, h, e=0.18):
    """Caisson lumineux : façade translucide éclairée."""
    ref.caisson_lumineux(mb, W, h, e)
    return [_texte(0, -e - 0.008, h / 2, W - 0.2, h - 0.15)]


def bois_peint(mb, W, h):
    n = 3
    for i in range(n):
        mb.box((-W / 2, -0.035, i * h / n + 0.004), (W / 2, -0.01, (i + 1) * h / n - 0.004), "TN_Wood_Sky")
    for x in (-W / 2 + 0.15, W / 2 - 0.15):
        mb.box((x - 0.03, -0.01, 0.02), (x + 0.03, 0, h - 0.02), "TN_Wood_Planks")
    return [_texte(0, -0.037, h / 2, W - 0.2, h - 0.1)]


def ceramique(mb, W, h):
    mb.box((-W / 2, -0.02, 0), (W / 2, 0, h), "TN_Tile_White")
    for a, b in (((-W / 2, 0), (W / 2, 0.09)), ((-W / 2, h - 0.09), (W / 2, h)), ((-W / 2, 0.09), (-W / 2 + 0.09, h - 0.09)), ((W / 2 - 0.09, 0.09), (W / 2, h - 0.09))):
        mb.box((a[0], -0.028, a[1]), (b[0], -0.02, b[1]), "TN_Tile_Blue")
    return [_texte(0, -0.022, h / 2, W - 0.3, h - 0.26)]


def drapeau(mb, forme, fond="TN_Metal_White", d=0.7):
    """Enseigne en drapeau sur potence de fer."""
    mb.box((-0.03, -0.01, -0.12), (0.03, 0, 0.45), D)
    mb.beam((0, 0, 0.36), (0, -d - 0.25, 0.36), 0.025, 0.025, D)
    v = volute(0, 0, 0.13, 1, 1.4, 90, 12)
    for (a, b), (c, e) in zip(v, v[1:]):
        mb.beam((0, -0.18 + a, 0.21 + b), (0, -0.18 + c, 0.21 + e), 0.012, 0.012, D)
    cy = -0.2 - d / 2
    for y in (cy - d * 0.3, cy + d * 0.3):
        mb.beam((0, y, 0.36), (0, y, 0.27), 0.008, 0.008, D)
    def jonc(q, m=D, e=0.030, l=0.014):                                   # profilé qui ceinture la tôle et dépasse des deux faces, coupé d'onglet
        cz = sum(b for _, b in q) / len(q)
        k = [(a + (cy - a) * l / (d / 2) * 1.02, b + (cz - b) * l / max(abs(cz - b), 0.12)) for a, b in q]
        for i in range(len(q)):
            j = (i + 1) % len(q)
            p = [q[i], q[j], k[j], k[i]]
            aire = sum(p[n - 1][0] * p[n][1] - p[n][0] * p[n - 1][1] for n in range(4))
            mb.prism(p if aire > 0 else p[::-1], -e, e, m, plane="YZ")
    if forme == "Rond":
        mb.cyl((-0.026, cy, 0.27 - d / 2), (0.026, cy, 0.27 - d / 2), d / 2 - 0.012, fond, seg=20)
        mb.sweep([(0, cy + (d / 2 - 0.016) * math.cos(2 * PI * k / 20), 0.27 - d / 2 + (d / 2 - 0.016) * math.sin(2 * PI * k / 20)) for k in range(21)], 0.016, D, seg=6)
        for s in (-1, 1):
            mb.sweep([(s * 0.026, cy + (d / 2 - 0.016) * math.cos(2 * PI * k / 20), 0.27 - d / 2 + (d / 2 - 0.016) * math.sin(2 * PI * k / 20)) for k in range(21)], 0.009, D, seg=4)
    elif forme == "Ecu":
        q = [(cy - d / 2, 0.27), (cy + d / 2, 0.27), (cy + d / 2, -0.1), (cy, -0.36), (cy - d / 2, -0.1)]
        q = [(cy + (a - cy) * 0.982, 0.262 + (b - 0.27) * 0.985) for a, b in q]
        mb.prism(q, -0.025, 0.025, fond, plane="YZ")
        jonc(q)
    elif forme == "Croix":                                                     # croix de pharmacie, lumineuse
        q = d / 3
        zc = 0.27 - d / 2
        X = [(1, 3), (1, 1), (3, 1), (3, -1), (1, -1), (1, -3), (-1, -3), (-1, -1), (-3, -1), (-3, 1), (-1, 1), (-1, 3)]
        for a, b in (((-3, -1), (3, 1)), ((-1, 1), (1, 3)), ((-1, -3), (1, -1))):      # caisson d'un seul dessin, sans morceaux qui se croisent
            mb.box((-0.08, cy + a[0] * q / 2, zc + a[1] * q / 2), (0.08, cy + b[0] * q / 2, zc + b[1] * q / 2), "TN_Metal_Green")
        for s in (-1, 1):
            e = q / 2 - 0.022
            for a, b in (((-q * 1.5 + 0.022, -e), (q * 1.5 - 0.022, e)), ((-e, e), (e, q * 1.5 - 0.022)), ((-e, -q * 1.5 + 0.022), (e, -e))):
                mb.box((min(s * 0.079, s * 0.083), cy + a[0], zc + a[1]), (max(s * 0.079, s * 0.083), cy + b[0], zc + b[1]), "TN_Plastic_Black")
            for w in (0.040, 0.072):                                           # deux filets de diodes vertes
                f = lambda u: (abs(u) * q / 2 - w) * (1 if u > 0 else -1)
                mb.sweep([(s * 0.085, cy + f(a), zc + f(b)) for a, b in X], 0.0055, "TN_Led_Green", seg=5, closed=True)
        return []
    elif forme == "Barbier":                                                   # bloc cylindrique rayé
        for b in range(6):                                                     # bandes en spirale : rouge, blanc, bleu, blanc…
            m = ("TN_Plastic_Red", "TN_Plastic_White", "TN_Plastic_Blue")[b % 3]
            mb.grid([[(0.088 * math.cos(a), cy + 0.088 * math.sin(a), -0.45 + 0.67 * k / 14) for a in [2 * PI * (b + j / 4) / 6 + 2.2 * PI * k / 14 for j in range(5)]] for k in range(15)], m)
        for z in (-0.49, 0.22):
            mb.cyl((0, cy, z), (0, cy, z + 0.05), 0.105, "TN_Metal_White", seg=22)
        return []
    else:
        mb.box((-0.026, cy - d / 2 + 0.006, 0.276 - d * 0.7), (0.026, cy + d / 2 - 0.006, 0.264), fond)
        jonc([(cy - d / 2 + 0.007, 0.277 - d * 0.7), (cy + d / 2 - 0.007, 0.277 - d * 0.7), (cy + d / 2 - 0.007, 0.263), (cy - d / 2 + 0.007, 0.263)])
    return [_texte(-0.032, cy, 0.27 - d * 0.35, d * 0.75, d * 0.5, rz=-90), ]


def poisson(mb, L=1.6):
    """Grand poisson de tôle découpée (restaurants de poisson de l'avenue)."""
    n = 18
    haut = [(L * (i / n - 0.5) * 0.8 - 0.05, 0.24 * math.sin(PI * (i / n) ** 0.8) ** 0.9 + 0.35) for i in range(n + 1)]
    bas = [(x, 0.70 - z) for x, z in haut]
    corps = haut + bas[::-1][1:-1]
    mb.slab(corps, -0.05, -0.02, "TN_Metal_White")
    xq = haut[-1][0]
    mb.slab([(xq - 0.06, 0.35), (xq + 0.26, 0.60), (xq + 0.18, 0.35), (xq + 0.26, 0.10)], -0.05, -0.02, "TN_Metal_Painted")
    mb.slab([(-0.12, 0.57), (0.28, 0.52), (0.18, 0.72), (0.0, 0.74)], -0.048, -0.022, "TN_Metal_Painted")
    mb.cyl((haut[0][0] + 0.17, -0.058, 0.41), (haut[0][0] + 0.17, -0.05, 0.41), 0.035, "TN_Plastic_Black", seg=10)
    for k in range(3):
        fer(mb, [(haut[0][0] + 0.36 + k * 0.22 + 0.05 * math.cos(a), 0.35 + 0.13 * math.sin(a)) for a in [-1.1 + 2.2 * j / 6 for j in range(7)]], 0.012, "TN_Metal_Painted", y=-0.054, d=0.006)
    for x in (-0.35, 0.3):
        mb.box((x - 0.02, -0.02, 0.3), (x + 0.02, 0, 0.4), D)


def totem(mb, kind):
    if kind == "Rond":
        mb.box((-0.17, -0.085, 0), (0.17, 0.085, 0.02), G)
        for sx in (-0.13, 0.13):
            for sy in (-0.058, 0.058):
                mb.cyl((sx, sy, 0.02), (sx, sy, 0.042), 0.014, G, seg=6, lod_max=1)
        mb.cyl((0, 0, 0), (0, 0, 2.62), 0.05, G, seg=16)
        mb.box((-0.11, -0.05, 2.53), (0.11, 0.05, 2.60), G)
        mb.cyl((0, -0.08, 3.05), (0, 0.08, 3.05), 0.5, "TN_Alu_Frame", seg=40)        # caisson rond : ceinture d'aluminium, deux faces opales, jonc
        mb.cyl((0, -0.085, 3.05), (0, 0.085, 3.05), 0.478, "TN_Light_Emissive", seg=40)
        z = 3.05
    elif kind == "Colonne":
        mb.box((-0.45, -0.12, 0), (0.45, 0.12, 0.15), "TN_Concrete")
        for z0, z1 in ((0.15, 1.098), (1.102, 2.6)):                               # deux tôles laquées, joint creux entre elles, profils d'angle
            mb.box((-0.392, -0.086, z0), (0.392, 0.086, z1), "TN_Alu_Panel_Blue")
        for x in (-0.4, 0.4):
            mb.box((x - 0.014 if x > 0 else x, -0.09, 0.15), (x if x > 0 else x + 0.014, 0.09, 2.6), "TN_Alu_Frame")
        mb.box((-0.41, -0.10, 2.6), (0.41, 0.10, 2.625), "TN_Alu_Frame")
        for s in (-1, 1):                                                         # face d'affichage : plexiglas opale dans son cadre
            y0, y1 = sorted((s * 0.086, s * 0.091))
            mb.box((-0.33, y0, 1.2), (0.33, y1, 2.45), "TN_Light_Emissive")
            for a, b in (((-0.35, 1.18), (0.35, 1.205)), ((-0.35, 2.445), (0.35, 2.47)), ((-0.35, 1.205), (-0.325, 2.445)), ((0.325, 1.205), (0.35, 2.445))):
                y0, y1 = sorted((s * 0.086, s * 0.096))
                mb.box((a[0], y0, a[1]), (b[0], y1, b[1]), "TN_Alu_Frame", lod_max=1)
        z = 1.82
    else:                                                                       # Station-service : prix vierges
        for x in (-0.6, 0.6):
            mb.box((x - 0.06, -0.06, 0), (x + 0.06, 0.06, 4.6), G)
        mb.box((-0.74, -0.13, 3.41), (0.74, 0.13, 4.59), "TN_Light_Emissive")          # grand caisson : faces opales, cadre, montant au milieu, bandeau de couleur
        for a, b in (((-0.75, 3.4), (0.75, 3.45)), ((-0.75, 4.55), (0.75, 4.6)), ((-0.75, 3.45), (-0.70, 4.55)), ((0.70, 3.45), (0.75, 4.55))):
            mb.box((a[0], -0.14, a[1]), (b[0], 0.14, b[1]), "TN_Alu_Frame")
        mb.box((-0.70, -0.134, 3.45), (0.70, 0.134, 3.66), "TN_Alu_Panel_Blue")
        mb.box((-0.70, -0.136, 3.66), (0.70, 0.136, 3.68), "TN_Alu_Frame", lod_max=1)
        for x in (-0.6, 0.6):
            mb.box((x - 0.12, -0.12, 0), (x + 0.12, 0.12, 0.02), G)
        for i in range(4):
            mb.box((-0.62, -0.13, 1.5 + i * 0.45), (0.62, 0.13, 1.88 + i * 0.45), "TN_Plastic_Black")
            mb.box((0.05, -0.136, 1.56 + i * 0.45), (0.56, -0.13, 1.82 + i * 0.45), "TN_Light_Emissive")
        z = 4.0
    return [_texte(0, -0.15, z, 0.7, 0.5)]


def chevalet(mb):
    """Ardoise de trottoir pliante."""
    mb.scan("TN_Scan_ardoise", (0.60, 0.5471, 0.9761))
    return [_texte(0, -0.15, 0.55, 0.45, 0.7)]


def banderole(mb, W=5.0, h=0.7):
    n = 40
    pts = [(-W / 2 + W * i / n, 0.05 * math.sin(i * 0.33), -0.10 * math.sin(PI * i / n)) for i in range(n + 1)]
    rows = []                                                             # toile tendue entre ses quatre cordes : plis en éventail depuis les coins, ventre au milieu, bas qui flotte
    for k in range(7):
        t = k / 6
        l = []
        for i, (x, y, z) in enumerate(pts):
            u = i / n
            c = math.exp(-7 * min(u, 1 - u))
            pl = 0.022 * c * math.sin(16 * t + 26 * min(u, 1 - u)) + 0.014 * math.sin(38 * u + 3 * t) * math.sin(PI * u) * (1.2 - t)
            l.append((x, y * (1.0 + 0.5 * math.sin(PI * t)) + pl * math.sin(PI * (0.15 + 0.7 * t)), z - h * (1 - t) + 0.02 * math.sin(PI * u * 3) * (1 - t) * math.sin(PI * u)))
        rows.append(l)
    mb.grid(rows, "TN_Fabric_White", thick=0.003)
    for dz, s in ((-0.022, 1), (-h + 0.022, -1)):                         # ourlets haut et bas, œillets de laiton
        mb.grid([[(x, y * (1.0 if s > 0 else 1.0) - 0.004, z + dz - 0.018) for x, y, z in pts], [(x, y - 0.0045, z + dz + 0.018) for x, y, z in pts]], "TN_Fabric_White")
        for x in (-W / 2 + 0.03, 0.0, W / 2 - 0.03):
            y = -0.012 + 0.06 * math.sin((x + W / 2) / W * 10 * 1.3)
            z = dz - 0.10 * math.sin(PI * (x + W / 2) / W)
            mb.cyl((x, y, z), (x, y + 0.004, z), 0.013, "TN_Metal_Brass", seg=8)
    for s in (-1, 1):
        for dz in (0.0, -h):
            mb.tube((s * W / 2, 0, dz), (s * (W / 2 + 0.5), 0, dz + 0.1), 0.004, "TN_Rope", seg=4, step=1)
    return [_texte(0, -0.1, -h / 2, W - 0.6, h - 0.15)]


def plaque_rue(mb, kind="Emaillee"):
    if kind == "Emaillee":
        mb.rbox((-0.25, -0.012, 0), (0.25, -0.002, 0.30), "TN_Metal_White", r=0.02, seg=2)
        mb.rbox((-0.235, -0.015, 0.015), (0.235, -0.012, 0.285), "TN_Metal_Painted", r=0.015, seg=2)
    else:
        mb.box((-0.30, -0.02, 0), (0.30, 0, 0.30), "TN_Tile_Blue")
        mb.box((-0.26, -0.026, 0.04), (0.26, -0.02, 0.26), "TN_Tile_White")
    return [_texte(0, -0.028, 0.15, 0.42, 0.2)]


# --------------------------------------------------------------------------- #
# Panneaux routiers (formes et couleurs officielles, aucun texte)
# --------------------------------------------------------------------------- #
def _mat(mb, h, r=0.03, mat=G):
    mb.tube((0, 0.04, 0), (0, 0.04, h), r, mat, seg=8, step=0.35)


def _disque(mb, z, r, mat, y, seg=36, a0=0.0):
    mb.slab([(r * math.cos(2 * PI * i / seg + a0), z + r * math.sin(2 * PI * i / seg + a0)) for i in range(seg)], y - 0.004, y, mat)


def _pieton(mb, x, z, s, mat, y, marche=1.0, sens=1):
    """Silhouette de panneau : tête, buste penché, deux bras, deux jambes pliées. z = sol, s = taille."""
    p = lambda a, b: (x + sens * a * s, z + b * s)
    _disque_x(mb, *p(0.05, 0.90), 0.095 * s, mat, y, 12)
    fer(mb, [p(0.035, 0.74), p(0.0, 0.44)], 0.17 * s, mat, y=y - 0.002, d=0.004)
    for L, w in (([(0.02, 0.45), (0.13 * marche, 0.25), (0.11 * marche, 0.03), (0.20 * marche, 0.02)], 0.085),
                 ([(-0.01, 0.45), (-0.06 * marche, 0.24), (-0.22 * marche, 0.06), (-0.17 * marche, 0.00)], 0.085),
                 ([(0.05, 0.74), (0.17, 0.58), (0.29, 0.62)], 0.060), ([(0.01, 0.74), (-0.13, 0.60), (-0.16, 0.44)], 0.060)):
        fer(mb, [p(*q) for q in L], w * s, mat, y=y - 0.002, d=0.004)


def panneau(mb, kind, h=2.2):
    R, B, W, J, N = "TN_Plastic_Red", "TN_Plastic_Blue", "TN_Plastic_White", "TN_Plastic_Yellow", "TN_Plastic_Black"
    z, r, y = h + 0.33, 0.33, 0.0
    _mat(mb, z + (0.2 if kind != "Double" else 0.5))
    mb.box((-0.12, -0.0, z - 0.05), (0.12, 0.04, z + 0.05), G)
    dos = lambda pts: mb.slab(pts, y, y + 0.026, G)                       # tôle à bord tombé : 2,6 cm d'épaisseur vue de côté
    for q in (-0.13, 0.13):                                               # deux rails au dos, bridés sur le poteau
        mb.box((-0.17, y + 0.026, z + q - 0.014), (0.17, y + 0.042, z + q + 0.014), G)
    cer = lambda q, seg=36, a0=0.0: [(q * math.cos(2 * PI * i / seg + a0), z + q * math.sin(2 * PI * i / seg + a0)) for i in range(seg)]
    if kind == "Stop":
        dos(cer(r, 8, PI / 8))
        _disque(mb, z, r, W, y, 8, PI / 8)
        _disque(mb, z, r * 0.92, R, y - 0.003, 8, PI / 8)
        # pas de barre blanche : ce serait un sens interdit ; le mot sera écrit par le jeu
    elif kind in ("Ceder", "Danger", "Ecole", "Virage"):
        s = -1 if kind == "Ceder" else 1
        t = lambda q: [(q * 0.95 * math.cos(a), z + s * q * math.sin(a)) for a in (PI / 2, PI / 2 + 2 * PI / 3, PI / 2 + 4 * PI / 3)]
        dos(t(r * 1.15))
        mb.slab(t(r * 1.15), y - 0.004, y, R)
        mb.slab(t(r * 0.78), y - 0.007, y - 0.004, W)
        if kind == "Danger":
            mb.box((-0.022, y - 0.010, z - 0.03), (0.022, y - 0.007, z + 0.13), N)
            _disque(mb, z - 0.085, 0.026, N, y - 0.006, 10)
        elif kind == "Virage":
            from .aides import souple
            fer(mb, souple([(-0.035, z - 0.12), (-0.035, z - 0.05), (0.0, z), (0.035, z + 0.045), (0.035, z + 0.075)], 4), 0.03, N, y=y - 0.009, d=0.004)
            mb.slab([(0.0, z + 0.07), (0.07, z + 0.07), (0.035, z + 0.14)], y - 0.011, y - 0.007, N)
        elif kind == "Ecole":                                                  # deux silhouettes schématiques
            _pieton(mb, 0.045, z - 0.125, 0.205, N, y - 0.007)
            _pieton(mb, -0.055, z - 0.125, 0.165, N, y - 0.007)
    elif kind in ("SensInterdit", "Interdit", "Vitesse", "Stationnement", "Arret"):
        dos(cer(r))
        if kind == "SensInterdit":
            _disque(mb, z, r, R, y)
            mb.box((-0.22, y - 0.008, z - 0.045), (0.22, y - 0.004, z + 0.045), W)
        elif kind in ("Interdit", "Vitesse"):
            _disque(mb, z, r, R, y)
            _disque(mb, z, r * 0.78, W, y - 0.003)
        else:
            _disque(mb, z, r, R, y)
            _disque(mb, z, r * 0.84, B, y - 0.003)
            for a in ((45,) if kind == "Stationnement" else (45, 135)):
                c, s_ = math.cos(math.radians(a)), math.sin(math.radians(a))
                q = r * 0.81                                              # la barre s'arrête à l'anneau, elle ne monte pas dessus
                p = [(-q * c - 0.03 * s_, z + q * s_ - 0.03 * c), (-q * c + 0.03 * s_, z + q * s_ + 0.03 * c), (q * c + 0.03 * s_, z - q * s_ + 0.03 * c), (q * c - 0.03 * s_, z - q * s_ - 0.03 * c)]
                mb.slab(p, y - 0.0085, y - 0.006, R)
    elif kind in ("Obligation", "Rondpoint"):
        dos(cer(r))
        _disque(mb, z, r, W, y)
        _disque(mb, z, r * 0.94, B, y - 0.003)
        if kind == "Obligation":
            mb.slab([(-0.18, z - 0.03), (0.04, z - 0.03), (0.04, z - 0.10), (0.20, z), (0.04, z + 0.10), (0.04, z + 0.03), (-0.18, z + 0.03)], y - 0.011, y - 0.007, W)
        else:
            for k in range(3):
                a0 = 2 * PI * k / 3
                p = [(0.17 * math.cos(a0 + t), z + 0.17 * math.sin(a0 + t)) for t in [1.25 * j / 9 for j in range(10)]]
                fer(mb, p, 0.045, W, y=y - 0.009, d=0.004)
                a = a0 + 1.22
                c = (0.17 * math.cos(a), z + 0.17 * math.sin(a))
                tx, tz, nx, nz = -math.sin(a), math.cos(a), math.cos(a), math.sin(a)
                mb.slab([(c[0] + nx * 0.06, c[1] + nz * 0.06), (c[0] - nx * 0.06, c[1] - nz * 0.06), (c[0] + tx * 0.10 - nx * 0.022, c[1] + tz * 0.10 - nz * 0.022)], y - 0.0115, y - 0.007, W)
    elif kind in ("Passage", "Parking", "Hopital", "Direction", "Plage"):
        w, hh, m = (0.6, 0.6, B) if kind != "Direction" else (1.1, 0.34, W)
        pts = [(-w / 2, z - hh / 2), (w / 2, z - hh / 2), (w / 2, z + hh / 2), (-w / 2, z + hh / 2)]
        if kind == "Direction":
            pts = [(-w / 2, z - hh / 2), (w / 2 - 0.15, z - hh / 2), (w / 2, z), (w / 2 - 0.15, z + hh / 2), (-w / 2, z + hh / 2)]
        dos(pts)
        mb.slab(pts, y - 0.004, y, B if kind == "Direction" else W)
        k = 0.94
        mb.slab([(x * k, z + (q - z) * (k if kind != "Direction" else 0.86)) for x, q in pts], y - 0.007, y - 0.004, W if kind == "Direction" else B)
        if kind == "Passage":
            mb.slab([(-0.2, z - 0.18), (0.2, z - 0.18), (0.0, z + 0.2)], y - 0.010, y - 0.007, W)
            for i in range(5):                                                 # bandes du passage, en fuite, et le piéton qui traverse
                q = -0.135 + i * 0.058
                mb.slab([(q, z - 0.165), (q + 0.036, z - 0.165), (q * 0.72 + 0.030, z - 0.118), (q * 0.72 + 0.002, z - 0.118)], y - 0.013, y - 0.010, N)
            _pieton(mb, 0.0, z - 0.135, 0.245, N, y - 0.010)
        elif kind == "Hopital":
            mb.box((-0.04, y - 0.011, z - 0.17), (0.04, y - 0.007, z + 0.17), W)
            mb.box((-0.17, y - 0.011, z - 0.04), (0.17, y - 0.007, z + 0.04), W)
        elif kind == "Parking":
            fer(mb, [(-0.08, z - 0.18), (-0.08, z + 0.18), (0.02, z + 0.18)] + [(0.02 + 0.085 * math.sin(PI * i / 10), z + 0.095 + 0.085 * math.cos(PI * i / 10)) for i in range(1, 10)] + [(0.02, z + 0.01), (-0.08, z + 0.01)], 0.05, W, y=y - 0.009, d=0.004)
        elif kind == "Plage":
            for q in (-0.10, 0.0):
                fer(mb, [(-0.2 + 0.4 * i / 24, z + q + 0.025 * math.sin(2 * PI * i / 12)) for i in range(25)], 0.03, W, y=y - 0.009, d=0.004)
            mb.slab([(-0.12, z + 0.08)] + [(0.12 * -math.cos(PI * i / 14), z + 0.08 + 0.12 * math.sin(PI * i / 14)) for i in range(1, 14)] + [(0.12, z + 0.08)], y - 0.011, y - 0.007, J)
    if kind in ("Ceder", "Danger", "Virage", "Direction"):
        return [_texte(0, y - 0.012, z, 0.8 if kind == "Direction" else 0.3, 0.2)]
    if kind == "Vitesse":
        return [_texte(0, y - 0.012, z, 0.34, 0.26)]


def _disque_x(mb, x, z, r, mat, y, seg=10):
    mb.slab([(x + r * math.cos(2 * PI * i / seg), z + r * math.sin(2 * PI * i / seg)) for i in range(seg)], y - 0.004, y, mat)


def feu(mb, potence=False):
    """Feu tricolore : trois verres éteints séparés par des visières ; ancres pour allumer."""
    J = "TN_Metal_Yellow"
    mb.box((-0.18, -0.10, 0), (0.18, 0.26, 0.05), G)
    mb.tube((0, 0.08, 0), (0, 0.08, 3.2 if not potence else 5.6), 0.055, "TN_Metal_Grey", seg=10, step=0.5)
    anc = []
    pos = [(0.0, -0.06, 2.3)]
    if potence:
        mb.sweep([(0, 0.08, 5.5), (0, -0.3, 5.75), (0, -1.6, 5.85), (0, -3.2, 5.85)], 0.045, "TN_Metal_Grey", seg=8)
        pos.append((0.0, -3.2, 4.9))
    for k, (x, y, z) in enumerate(pos):
        mb.rbox((x - 0.14, y - 0.10, z), (x + 0.14, y + 0.06, z + 0.9), J, r=0.03, seg=2)
        for i, m in enumerate(("TN_Plastic_Green", "TN_Plastic_Orange", "TN_Plastic_Red")):
            c = z + 0.16 + i * 0.29
            mb.cyl((x, y - 0.12, c), (x, y - 0.10, c), 0.10, "TN_Plastic_Black", seg=28)
            mb.dome((x, y - 0.12, c), 0.085, m, h=0.02, seg=28, steps=2)
            v = [(x - 0.102 * math.cos(1.3 * PI * j / 16 - 0.15 * PI), y - 0.10, c + 0.102 * math.sin(1.3 * PI * j / 16 - 0.15 * PI)) for j in range(17)]
            mb.grid([v, [(a, b - 0.15 * (0.55 + 0.45 * max(0.0, (c_ - c) / 0.102)), c_ - 0.01) for a, b, c_ in v]], "TN_Plastic_Black", thick=0.004)
            anc.append(ancre(f"Feu{k}_{('Vert', 'Orange', 'Rouge')[i]}", "light", (x, y - 0.13, c)))
    return anc


# --------------------------------------------------------------------------- #
# Éclairage
# --------------------------------------------------------------------------- #
def _lanterne(mb, x, y, z, mat=OCRE, s=1.0):
    """Lanterne de fonte à quatre pans, verre dépoli, ampoule."""
    with mb.at(x, y, z):
        a, b = 0.10 * s, 0.17 * s
        mb.lathe([(0.03 * s, -0.10 * s), (0.05 * s, -0.05 * s), (a * 1.15, 0.0)], mat, seg=8, cap1=False)
        hl = 0.42 * s
        for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
            mb.beam((sx * a, sy * a, 0), (sx * b, sy * b, hl), 0.018 * s, 0.018 * s, mat)
        for i in range(4):
            c0, s0 = [(1, 1), (-1, 1), (-1, -1), (1, -1)][i], [(1, 1), (-1, 1), (-1, -1), (1, -1)][(i + 1) % 4]
            q = [(c0[0] * a, c0[1] * a, 0.0), (s0[0] * a, s0[1] * a, 0.0), (s0[0] * b, s0[1] * b, hl), (c0[0] * b, c0[1] * b, hl)]
            mb.quads([tuple(q)], "TN_Glass_Frosted")
        mb.box((-a * 1.14, -a * 1.14, -0.018 * s), (a * 1.14, a * 1.14, 0.012 * s), mat)          # cadre du bas
        mb.lathe([(0.018 * s, 0.012 * s), (0.018 * s, 0.10 * s)], mat, seg=6, cap1=False)
        mb.lathe([(0.016 * s, 0.10 * s), (0.034 * s, 0.15 * s), (0.036 * s, 0.18 * s), (0.024 * s, 0.215 * s), (0.0, 0.225 * s)], "TN_Light_Emissive", seg=8, cap0=False)      # ampoule
        with mb.at(0, 0, hl, rz=45):
            mb.lathe([(b * 1.6, 0.0), (b * 1.6, 0.02 * s), (b * 0.85, 0.12 * s), (b * 0.75, 0.13 * s), (0.02, 0.22 * s)], mat, seg=4, smooth=False)
        mb.lathe([(0.025 * s, hl + 0.2 * s), (0.035 * s, hl + 0.24 * s), (0.0, hl + 0.32 * s)], mat, seg=8, cap0=False)


def brut_(mb, V, F, mat):
    from .aides import brut
    brut(mb, V, F, mat)


def _lanterne_ronde(mb, x, y, z, mat=OCRE, s=1.0):
    """Lanterne de l'avenue : coupe de verre évasée tenue par six côtes, couronne et toit à étages."""
    k = lambda L: [(r * s, h * s * 1.12) for r, h in L]
    with mb.at(x, y, z):
        mb.lathe(k([(0.028, -0.12), (0.046, -0.095), (0.030, -0.065), (0.075, -0.015), (0.098, 0.0), (0.098, 0.022)]), mat, seg=32 if mb.lod == 0 else 12, cap0=False)
        mb.lathe(k([(0.090, 0.022), (0.128, 0.15), (0.150, 0.30)]), "TN_Glass_Frosted", seg=40 if mb.lod == 0 else 12, cap0=False, cap1=False)
        for i in range(6):                                                  # côtes de fonte devant le verre
            a = 2 * PI * i / 6
            c, d = math.cos(a), math.sin(a)
            q = k([(0.092 + 0.064 * t + 0.017 * math.sin(PI * t), -0.004 + 0.316 * t) for t in [j / 9 for j in range(10)]] if mb.lod == 0 else [(0.094, 0.015), (0.132, 0.15), (0.154, 0.305)])
            fin = mb.lod == 0
            mb.sweep([(r * c, r * d, h) for r, h in q], 0.0075 * s, mat, seg=6 if fin else 4)
            r = 0.099 * s                                                  # patte plate et vis qui tiennent la côte sur la bague
            mb.beam((r * c, r * d, 0.001 * s), (r * c, r * d, 0.023 * s), 0.020 * s, 0.006 * s, mat, lod_max=0)
            mb.dome((r * c * 1.035, r * d * 1.035, 0.012 * s), 0.006 * s, mat, normal=(c, d, 0), h=0.004 * s, seg=8, steps=1)      # vis qui tient la côte sur la bague
        mb.lathe(k([(0.146, 0.295), (0.184, 0.300), (0.192, 0.312), (0.191, 0.330), (0.180, 0.341), (0.158, 0.345), (0.150, 0.375), (0.159, 0.384), (0.150, 0.402), (0.124, 0.420), (0.100, 0.432), (0.084, 0.442), (0.088, 0.466), (0.076, 0.484), (0.044, 0.505),
                    (0.026, 0.525), (0.037, 0.542), (0.034, 0.558), (0.014, 0.580), (0.0, 0.625)]), mat, seg=52 if mb.lod == 0 else 12)      # bord roulé, gorge, dôme galbé, bouton
        if mb.lod == 0:                                                     # couronne : palmettes de fonte dressées sur le bord du toit
            for i in range(14):
                with mb.at(0, 0, 0, rz=360 * (i + 0.5) / 14):
                    R, z0, e = 0.180 * s, 0.334 * s * 1.12, 0.005 * s
                    D = [(0.019, 0.0), (0.0235, 0.007), (0.0225, 0.015), (0.0155, 0.0205), (0.0150, 0.027), (0.0125, 0.0345), (0.0065, 0.041)]      # feuille moulée : deux lobes, une pointe ronde, le milieu bombé
                    L = D + [(0.0, 0.0445)] + [(-a, b) for a, b in reversed(D)]
                    m = len(L)
                    V = [(R + 0.10 * b * s, a * s, z0 + b * s) for a, b in L] + [(R + e * 0.8 + 0.10 * b * s, a * 0.80 * s, z0 + (0.0 if b == 0 else 0.0015 + b * 0.93) * s) for a, b in L]
                    V += [(R + e * 1.7 + 0.10 * b * s, 0.0, z0 + b * s) for b in (0.0, 0.016, 0.034)]
                    c0, c1, c2 = 2 * m, 2 * m + 1, 2 * m + 2
                    F = [tuple(reversed(range(m)))] + [(j, j + 1, m + j + 1, m + j) for j in range(m - 1)]
                    F += [(m + j, m + j + 1, c0 if j == 0 else c1 if j < 4 else c2) for j in range(m // 2)] + [(m + j, m + j + 1, c2 if j < m - 5 else c1 if j < m - 2 else c0) for j in range(m // 2, m - 1)]
                    F += [(c0, m + 1, c1), (c1, m + 4, c2), (c1, c2, 2 * m - 5), (c0, c1, 2 * m - 2)]
                    brut_(mb, V, F, mat)
        mb.lathe(k([(0.014, 0.0), (0.014, 0.10)]), mat, seg=8, cap0=False)
        mb.lathe(k([(0.014, 0.10), (0.018, 0.112), (0.027, 0.128), (0.033, 0.146), (0.0345, 0.163), (0.032, 0.182), (0.025, 0.199), (0.014, 0.210), (0.0, 0.215)]), "TN_Light_Emissive", seg=20, cap0=False)      # ampoule


def lampadaire_fonte(mb, bras=1, h=3.6, mat=OCRE):
    """Lampadaire de fonte de l'avenue (1, 2 ou 3 lanternes) : pied rond à étages, dé à panneaux, vase, fût bagué."""
    mb.lathe([(0.265, 0), (0.265, 0.07), (0.235, 0.10), (0.235, 0.14), (0.175, 0.20), (0.185, 0.26), (0.135, 0.32), (0.120, 0.35), (0.112, 0.67), (0.150, 0.71), (0.150, 0.75), (0.085, 0.82), (0.075, 0.87),
              (0.108, 0.96), (0.095, 1.03), (0.058, 1.11), (0.078, 1.14), (0.054, 1.18)], mat, seg=16, cap1=False)
    mb.lathe([(0.054, 1.18), (0.047, 1.92), (0.064, 1.95), (0.064, 1.99), (0.044, 2.02), (0.040, h - 0.80), (0.066, h - 0.76), (0.066, h - 0.68), (0.040, h - 0.62), (0.034, h - 0.12)], mat, seg=10, cap0=False, cap1=False)
    for i in range(8):                                                      # baguettes des panneaux, prises dans le dé
        a = 2 * PI * (i + 0.5) / 8
        c, d = math.cos(a), math.sin(a)
        mb.sweep([(0.118 * c, 0.118 * d, 0.37), (0.111 * c, 0.111 * d, 0.655)], 0.011, mat, seg=5)
    if bras in (1, 3):
        _lanterne_ronde(mb, 0, 0, h, mat, 1.1)
    if bras >= 2:
        for s in (-1, 1):
            p = [(s * (0.285 + 0.235 * math.cos(math.radians(t))), 0, h - 0.46 + 0.27 * math.sin(math.radians(t))) for t in range(190, 361, 17)]
            mb.sweep(p + [(s * 0.52, 0, h - 0.32)], 0.021, mat, seg=6)
            fer(mb, volute(s * 0.235, h - 0.53, 0.135, -s, 1.4, 270, 22), 0.017, mat, d=0.017)
            fer(mb, volute(s * 0.42, h - 0.80, 0.060, s, 1.1, 90, 14), 0.013, mat, d=0.013)
            if mb.lod == 0:                                                 # attache : platine boulonnée sur le fût, bague et feuille sur la crosse
                mb.rbox((min(s * 0.030, s * 0.062), -0.022, h - 0.60), (max(s * 0.030, s * 0.062), 0.022, h - 0.45), mat, r=0.008, seg=1)
                for zz in (h - 0.58, h - 0.47):
                    mb.dome((s * 0.046, -0.022, zz), 0.0085, mat, normal=(0, -1, 0), seg=10)
                for t, b in ((250, 0.030), (300, 0.027)):
                    u = math.radians(t)
                    c, d = math.cos(u), math.sin(u)
                    M = Vector((s * (0.285 + 0.235 * c), 0, h - 0.46 + 0.27 * d))
                    T_ = Vector((-s * 0.235 * d, 0, 0.27 * c)).normalized()
                    mb.cyl(tuple(M - T_ * 0.010), tuple(M + T_ * 0.010), b, mat, seg=16)
                    N_ = Vector((T_.z, 0, -T_.x)) * (1 if T_.x * s > 0 else -1)      # feuille d'acanthe, côté bas de la crosse
                    mb.sweep([tuple(M + N_ * 0.016 + T_ * 0.012), tuple(M + N_ * 0.040 + T_ * 0.045), tuple(M + N_ * 0.044 + T_ * 0.080), tuple(M + N_ * 0.030 + T_ * 0.100)], 0.0105, mat, seg=8, r_end=0.004)
            _lanterne_ronde(mb, s * 0.52, 0, h - 0.20, mat)
        if bras == 2:                                                       # deux bras : le fût finit par un vase et une pomme de pin
            mb.lathe([(0.034, h - 0.13), (0.060, h - 0.10), (0.060, h - 0.08), (0.036, h - 0.05), (0.052, h - 0.01), (0.060, h + 0.03), (0.050, h + 0.08), (0.028, h + 0.12), (0.0, h + 0.145)], mat, seg=14, cap0=False, cap1=False)
    return [ancre(f"Lampe{i}", "light", p) for i, p in enumerate({1: [(0, 0, h + 0.2)], 2: [(-0.52, 0, h), (0.52, 0, h)], 3: [(0, 0, h + 0.2), (-0.52, 0, h), (0.52, 0, h)]}[bras])]


def candelabre(mb, h=7.0, double=False, mat=G):
    """Candélabre routier à crosse."""
    mb.box((-0.16, -0.16, 0), (0.16, 0.16, 0.03), mat)
    mb.lathe([(0.105, 0.03), (0.105, 0.10), (0.090, 0.13)], mat, seg=14, cap0=False, cap1=False)      # embase soudée et ses écrous
    for sx in (-0.125, 0.125):
        for sy in (-0.125, 0.125):
            mb.cyl((sx, sy, 0.03), (sx, sy, 0.055), 0.016, mat, seg=6, lod_max=1)
    mb.sweep([(0, 0, 0.0), (0, 0, h * 0.33), (0, 0, h * 0.66), (0, 0, h - 0.6)], 0.085, mat, seg=14, r_end=0.050)
    mb.lathe([(0.052, h - 0.66), (0.058, h - 0.64), (0.058, h - 0.56), (0.044, h - 0.52)], mat, seg=14, cap0=False, cap1=False)      # manchon : la crosse s'emboîte dans le mât
    mb.box((-0.055, -0.092, 0.5), (0.055, -0.05, 0.95), mat)                          # trappe et sa serrure
    mb.cyl((0.035, -0.092, 0.72), (0.035, -0.098, 0.72), 0.010, "TN_Metal_Dark", seg=8, lod_max=0)
    an = []
    for s in ((-1, 1) if double else (-1,)):
        from .aides import souple
        mb.sweep([tuple(q) for q in souple([(0, 0, h - 0.62), (0, s * 0.03, h - 0.42), (0, s * 0.16, h - 0.19), (0, s * 0.48, h - 0.02), (0, s * 0.95, h + 0.055), (0, s * 1.42, h + 0.08)], 3)], 0.044, mat, seg=10, r_end=0.030)
        y = s * 1.7
        L = [(-0.36, 0.030, 0.075, 0.105), (-0.30, 0.055, 0.040, 0.125), (-0.12, 0.105, 0.020, 0.150), (0.12, 0.130, 0.014, 0.150), (0.27, 0.105, 0.020, 0.125), (0.33, 0.050, 0.045, 0.095), (0.345, 0.004, 0.066, 0.074)]
        rows = []                                                                 # tête profilée : du raccord de crosse au nez arrondi
        for v, l, zb, zt in L:
            zm = (zb + zt) / 2
            rows.append([(l * math.cos(a) * (1.0 if math.sin(a) > 0 else 1.0), y + s * v, h + zm + (zt - zb) / 2 * math.sin(a)) for a in [2 * PI * k / 12 * (-s) for k in range(13)]])
        mb.grid(rows, "TN_Metal_Grey")
        mb.rbox((-0.092, y - 0.20 + s * 0.06, h + 0.002), (0.092, y + 0.20 + s * 0.06, h + 0.024), "TN_Light_Emissive", r=0.05, seg=4, plane="XY")      # vasque
        mb.box((-0.060, y - s * 0.335 - 0.05, h + 0.045), (0.060, y - s * 0.335 + 0.05, h + 0.062), mat, lod_max=1)      # bride de serrage
        an.append(ancre(f"Lampe{len(an)}", "light", (0, y, h)))
    return an


def boule(mb, h=3.0):
    mb.lathe([(0.12, 0), (0.12, 0.05), (0.05, 0.10)], "TN_Metal_White", seg=10)
    mb.tube((0, 0, 0.1), (0, 0, h), 0.04, "TN_Metal_White", seg=8, step=0.4)
    mb.lathe([(0.06, h), (0.09, h + 0.04)], "TN_Metal_White", seg=10, cap1=False)
    mb.lathe([(0.08 + 0.0, h + 0.04)] + [(0.2 * math.cos(-PI * 0.38 + PI * 0.88 * i / 8), h + 0.23 + 0.2 * math.sin(-PI * 0.38 + PI * 0.88 * i / 8)) for i in range(9)], "TN_Light_Emissive", seg=16, cap0=False)
    return [ancre("Lampe0", "light", (0, 0, h + 0.23))]


def borne_lumineuse(mb):
    mb.cyl((0, 0, 0), (0, 0, 0.75), 0.07, "TN_Metal_Dark", seg=12)
    mb.cyl((0, 0, 0.75), (0, 0, 0.88), 0.065, "TN_Light_Emissive", seg=12)
    mb.lathe([(0.075, 0.88), (0.075, 0.93), (0.0, 0.96)], "TN_Metal_Dark", seg=12)


def applique(mb, mat=OCRE):
    mb.rbox((-0.05, -0.02, -0.15), (0.05, 0, 0.15), mat, r=0.03, seg=2)
    mb.sweep([(0, -0.02, 0.05), (0, -0.20, 0.16), (0, -0.40, 0.10), (0, -0.44, -0.02)], 0.016, mat, seg=6)
    _lanterne(mb, 0, -0.44, -0.62, mat, 0.95)
    return [ancre("Lampe0", "light", (0, -0.44, -0.4))]


def guirlande(mb, W=5.0):
    pts = [(W * i / 14, 0, -0.45 * math.sin(PI * i / 14)) for i in range(15)]
    mb.sweep(pts, 0.005, "TN_Plastic_Black", seg=4)
    for i in range(1, 14):
        x, y, z = pts[i]
        mb.cyl((x, 0, z - 0.05), (x, 0, z), 0.014, "TN_Plastic_Black", seg=6)
        with mb.at(x, 0, z - 0.13):
            mb.lathe([(0.0, 0.0), (0.024, 0.012), (0.03, 0.04), (0.012, 0.08)], "TN_Light_Emissive", seg=8, cap1=False)


# --------------------------------------------------------------------------- #
# Assises, bacs, bornes, poubelles, coffrets, réseaux
# --------------------------------------------------------------------------- #
def banc(mb, kind, L=1.8):
    if kind == "Lattes":
        for x in (-L / 2 + 0.2, L / 2 - 0.2):
            for a, b in (((x, -0.24, 0), (x, -0.20, 0.42)), ((x, 0.20, 0), (x, 0.16, 0.42)), ((x, -0.24, 0.42), (x, 0.20, 0.40)), ((x, 0.18, 0.40), (x, 0.30, 0.86))):
                mb.beam(a, b, 0.045, 0.03, FONTE)
        for i in range(4):
            mb.box((-L / 2, -0.25 + i * 0.115, 0.435), (L / 2, -0.155 + i * 0.115, 0.465), "TN_Wood_Green")
        for i in range(3):
            y = 0.205 + i * 0.03
            z = 0.53 + i * 0.12
            with mb.at(0, y, z, rx=-14):
                mb.box((-L / 2, -0.028, 0), (L / 2, 0.0, 0.09), "TN_Wood_Green")
    elif kind == "Zellige":
        mb.box((-L / 2, -0.22, 0), (L / 2, 0.22, 0.38), MUR)
        mb.box((-L / 2 + 0.04, -0.232, 0.05), (L / 2 - 0.04, -0.22, 0.33), "TN_Tile_Deco")
        mb.box((-L / 2 - 0.04, -0.27, 0.38), (L / 2 + 0.04, 0.27, 0.45), "TN_Tile_Blue")
    elif kind == "Pierre":
        for x in (-L / 2 + 0.25, L / 2 - 0.25):
            mb.box((x - 0.14, -0.2, 0), (x + 0.14, 0.2, 0.38), "TN_Stone_Cut")
        mb.box((-L / 2, -0.26, 0.38), (L / 2, 0.26, 0.48), "TN_Marble_White")
    elif kind == "Beton":
        mb.box((-L / 2, -0.25, 0.32), (L / 2, 0.25, 0.44), "TN_Concrete")
        for x in (-L / 2 + 0.2, L / 2 - 0.2):
            mb.prism([(-0.18, 0), (0.18, 0), (0.24, 0.32), (-0.24, 0.32)], x - 0.06, x + 0.06, "TN_Concrete", plane="YZ")
    else:                                                                       # Muret-banc arrondi de la promenade
        R, n = 1.8, 28                                                          # assise et muret d'une seule nappe chacun, sans facettes ni joints
        A = [-0.5 + i / n for i in range(n + 1)]
        P = lambda q, a, z: (q * math.sin(a), R - q * math.cos(a), z)
        for q0, q1, z0, z1, m, e in ((R - 0.22, R + 0.22, 0.0, 0.38, MUR, 0.0), (R - 0.26, R + 0.26, 0.38, 0.45, "TN_Paint_Blue", 0.02)):
            B = [-0.5 - e] + A[1:-1] + [0.5 + e]
            b = 0.012 if e else 0.0                                              # arête du dessus arrondie
            prof = [(q1, z0), (q1, z1 - b)] + ([(q1 - b, z1)] if b else []) + ([(q0 + b, z1)] if b else [(q0, z1)]) + ([(q0, z1 - b)] if b else []) + [(q0, z0)]
            mb.grid([[P(q, a, z) for a in B] for q, z in prof], m)
            for a, sens in ((B[0], 1), (B[-1], -1)):
                f = [P(q, a, z) for q, z in prof]
                mb.quads([tuple(f[k] for k in ((0, 1, len(f) - 2, len(f) - 1) if len(f) > 4 else (0, 1, 2, 3))[::sens])], m)
                if len(f) > 4:
                    mb.quads([tuple(f[k] for k in (1, 2, 3, 4)[::sens])], m)


def bac(mb, kind):
    if kind == "Rond":
        mb.lathe([(0.32, 0), (0.42, 0.08), (0.46, 0.42), (0.50, 0.46), (0.50, 0.52), (0.42, 0.52), (0.40, 0.44)], "TN_Concrete", seg=20, cap1=False)
        mb.lathe([(0.41, 0.44), (0.0, 0.46)], "TN_Soil", seg=16, cap0=False, cap1=False)
    elif kind == "Carre":
        mb.box((-0.4, -0.4, 0), (0.4, 0.4, 0.08), MUR)
        for a, b in (((-0.45, -0.45), (0.45, -0.37)), ((-0.45, 0.37), (0.45, 0.45)), ((-0.45, -0.37), (-0.37, 0.37)), ((0.37, -0.37), (0.45, 0.37))):
            mb.box((a[0], a[1], 0.08), (b[0], b[1], 0.55), MUR)
            mb.box((a[0] - 0.01, a[1] - 0.01, 0.55), (b[0] + 0.01, b[1] + 0.01, 0.60), "TN_Paint_Blue")
        mb.box((-0.37, -0.37, 0.08), (0.37, 0.37, 0.50), "TN_Soil")
    elif kind == "Long":
        for a, b in (((-1.0, -0.25), (1.0, -0.17)), ((-1.0, 0.17), (1.0, 0.25)), ((-1.0, -0.17), (-0.92, 0.17)), ((0.92, -0.17), (1.0, 0.17))):
            mb.box((a[0] + 0.012, a[1] + 0.012, 0), (b[0] - 0.012, b[1] - 0.012, 0.5), MUR)      # murets enduits dedans ; dehors, soubassement et frise de carreaux
            mb.box((a[0] - 0.01, a[1] - 0.01, 0.5), (b[0] + 0.01, b[1] + 0.01, 0.55), TRIM)
        for z0, z1, m, e in ((0.0, 0.10, "TN_Stone_Cut", 0.0), (0.10, 0.43, "TN_Tile_Deco_B", 0.004), (0.43, 0.5, "TN_Tile_Blue", 0.0)):
            for a, b in (((-1.0 + e, -0.25 + e), (1.0 - e, -0.236)), ((-1.0 + e, 0.236), (1.0 - e, 0.25 - e)), ((-1.0 + e, -0.236), (-0.986, 0.236)), ((0.986, -0.236), (1.0 - e, 0.236))):
                mb.box((a[0], a[1], z0), (b[0], b[1], z1), m)
        mb.grid([[(-0.92 + 1.84 * i / 12, -0.17 + 0.34 * k / 4, 0.45 + 0.022 * math.sin(i * 2.1 + k * 1.7) * math.sin(PI * k / 4)) for i in range(13)] for k in range(5)], "TN_Soil")
    else:                                                                       # Tour d'arbre : bordure carrée au sol
        for a, b in (((-0.6, -0.6), (0.6, -0.5)), ((-0.6, 0.5), (0.6, 0.6)), ((-0.6, -0.5), (-0.5, 0.5)), ((0.5, -0.5), (0.6, 0.5))):
            mb.box((a[0], a[1], 0), (b[0], b[1], 0.14), "TN_Paint_White")
        mb.box((-0.5, -0.5, 0), (0.5, 0.5, 0.06), "TN_Soil")
    return [ancre("Plante", "plant", (0, 0, 0.45 if kind != "Arbre" else 0.05))]


def borne(mb, kind):
    if kind == "Fonte":
        mb.lathe([(0.13, 0), (0.13, 0.08), (0.08, 0.14), (0.07, 0.62), (0.10, 0.66), (0.07, 0.72), (0.10, 0.80), (0.07, 0.90), (0.0, 0.93)], FONTE, seg=12)
    elif kind == "Beton":
        mb.lathe([(0.17, 0), (0.16, 0.42), (0.152, 0.462), (0.136, 0.505), (0.112, 0.543), (0.080, 0.570), (0.042, 0.585), (0.0, 0.59)], "TN_Concrete", seg=26)
    elif kind == "Sphere":
        mb.lathe([(0.16, 0), (0.16, 0.05), (0.10, 0.07)] + [(0.25 * math.cos(-1.15 + 2.7 * i / 14), 0.30 + 0.25 * math.sin(-1.15 + 2.7 * i / 14)) for i in range(15)], "TN_Paint_White", seg=32)
    elif kind == "Chaine":
        for x in (0.0, 1.5):
            mb.lathe([(0.07, 0), (0.045, 0.06), (0.04, 0.85), (0.06, 0.88), (0.0, 0.95)], "TN_Metal_White", seg=10) if x == 0 else None
        with mb.at(1.5, 0, 0):
            mb.lathe([(0.07, 0), (0.045, 0.06), (0.04, 0.85), (0.06, 0.88), (0.0, 0.95)], "TN_Metal_White", seg=10)
        f = lambda t: (0.045 + 1.41 * t, 0, 0.80 - 0.22 * math.sin(PI * t))
        if mb.lod:
            mb.sweep([f(i / 10) for i in range(11)], 0.010, "TN_Metal_White", seg=4)
        else:                                                                 # vrais maillons, un sur deux tourné d'un quart
            n = 27
            for i in range(n):
                a, b = Vector(f(i / n)), Vector(f((i + 1) / n))
                c, d = (a + b) / 2, (b - a).normalized()
                k = Vector((0, 1, 0)) if i % 2 else d.cross(Vector((0, 1, 0)))
                L = (b - a).length / 2 + 0.006
                P = []
                for j in range(10):
                    t = 2 * PI * j / 10
                    P.append(tuple(c + d * (math.cos(t) * 0.017 + (L - 0.017) * (1 if math.cos(t) > 0 else -1)) + k * (0.016 * math.sin(t))))
                mb.sweep(P, 0.0055, "TN_Metal_White", seg=5, closed=True)
            for x in (0.045, 1.455):
                mb.sweep([(x + (0.022 if x < 1 else -0.022) * math.cos(2 * PI * j / 10), 0, 0.80 + 0.022 * math.sin(2 * PI * j / 10)) for j in range(10)], 0.005, "TN_Metal_White", seg=5, closed=True)
    else:                                                                       # Arceau à vélos ou anti-stationnement
        q = [(0.17 * math.sin(PI / 2 * k / 6), 0.17 * math.cos(PI / 2 * k / 6)) for k in range(7)]      # vrai cintrage de tube
        mb.sweep([(-0.4, 0, 0)] + [(-0.4 + 0.17 - c, 0, 0.65 + s) for s, c in q] + [(0.4 - 0.17 + s, 0, 0.65 + c) for s, c in q] + [(0.4, 0, 0)], 0.024, G, seg=9)


def bordure(mb, a, b, L=2.0):
    """Bordure de trottoir peinte, alternée tous les 50 cm (rouge et blanc, jaune et noir)."""
    n = round(L / 0.5)
    for i in range(n):
        mb.prism([(0.0, 0.0), (0.0, 0.18), (-0.13, 0.18), (-0.15, 0.15), (-0.15, 0.0)], i * 0.5 + 0.002, (i + 1) * 0.5 - 0.002, a if i % 2 == 0 else b, plane="YZ")


def poubelle(mb, kind):
    if kind == "Conteneur":                                                     # grand bac vert à roues
        v = [(-0.55, -0.42, 0.18), (0.55, -0.42, 0.18), (0.55, 0.38, 0.18), (-0.55, 0.38, 0.18), (-0.66, -0.52, 1.12), (0.66, -0.52, 1.12), (0.66, 0.46, 1.12), (-0.66, 0.46, 1.12)]
        f = [(0, 3, 2, 1), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)]
        brut(mb, v, f, "TN_Metal_Green")
        for x in (-0.3, 0.0, 0.3):
            mb.beam((x, -0.435, 0.25), (x * 1.18, -0.525, 1.08), 0.05, 0.02, "TN_Metal_Green")
        n = 8
        rows = [[(-0.68 + 1.36 * j, 0.48 - 1.02 * i / n, 1.14 + 0.24 * math.sin(PI * min(1, i / n * 1.05)) ** 0.8) for j in (0, 0.5, 1)] for i in range(n + 1)]
        mb.grid(rows[::-1], "TN_Metal_Green", thick=0.012)
        for x in (-0.48, 0.48):
            for y in (-0.32, 0.30):
                mb.cyl((x - 0.03, y, 0.09), (x + 0.03, y, 0.09), 0.09, "TN_Rubber", seg=12)
                mb.box((x - 0.045, y - 0.03, 0.09), (x + 0.045, y + 0.03, 0.19), G)
        for s in (-1, 1):
            mb.cyl((s * 0.66, -0.1, 1.0), (s * 0.78, -0.1, 1.0), 0.025, G, seg=8)
    elif kind == "Bac":
        brut(mb, [(-0.21, -0.25, 0.08), (0.21, -0.25, 0.08), (0.21, 0.2, 0.08), (-0.21, 0.2, 0.08), (-0.27, -0.32, 0.95), (0.27, -0.32, 0.95), (0.27, 0.28, 0.95), (-0.27, 0.28, 0.95)],
             [(0, 3, 2, 1), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)], "TN_Plastic_Green")
        with mb.at(0, 0.28, 0.95, rx=6):
            mb.rbox((-0.29, -0.62, 0.0), (0.29, 0.02, 0.05), "TN_Plastic_Green", r=0.04, seg=2, plane="XY")
        for x in (-0.23, 0.23):
            mb.cyl((x - 0.025, 0.22, 0.10), (x + 0.025, 0.22, 0.10), 0.10, "TN_Rubber", seg=20)
            mb.cyl((x - 0.028, 0.22, 0.10), (x + 0.028, 0.22, 0.10), 0.055, "TN_Plastic_Grey", seg=14)
            mb.rbox((x - 0.045, 0.265, 0.905), (x + 0.045, 0.325, 0.985), "TN_Plastic_Green", r=0.012, seg=1)      # charnière
        for x in (-0.13, 0.0, 0.13):                                               # nervures moulées de la face, et bourrelet du bord
            mb.beam((x * 0.84, -0.262, 0.14), (x, -0.316, 0.84), 0.022, 0.014, "TN_Plastic_Green")
        for a, b in (((-0.285, -0.335), (0.285, -0.312)), ((-0.285, -0.312), (-0.262, 0.28)), ((0.262, -0.312), (0.285, 0.28))):
            mb.box((a[0], a[1], 0.895), (b[0], b[1], 0.945), "TN_Plastic_Green")
        mb.rbox((-0.10, -0.362, 0.955), (0.10, -0.325, 0.985), "TN_Plastic_Green", r=0.010, seg=1)      # prise du couvercle
        mb.tube((-0.22, 0.34, 0.93), (0.22, 0.34, 0.93), 0.016, "TN_Plastic_Green", seg=6)
    elif kind == "Corbeille":
        mb.tube((0, 0.18, 0), (0, 0.18, 1.0), 0.03, "TN_Metal_Dark", step=0.4)
        for i in range(14):
            a = 2 * PI * i / 14
            mb.rod((0.16 * math.cos(a), 0.16 * math.sin(a), 0.32), (0.20 * math.cos(a), 0.20 * math.sin(a), 0.82), 0.018, 0.006, "TN_Metal_Green")
        for z, r in ((0.32, 0.165), (0.57, 0.185), (0.82, 0.205)):
            mb.sweep([(r * math.cos(2 * PI * i / 14), r * math.sin(2 * PI * i / 14), z) for i in range(14)], 0.010, "TN_Metal_Green", seg=5, closed=True)
        mb.cyl((0, 0, 0.31), (0, 0, 0.325), 0.16, "TN_Metal_Green", seg=12)
    elif kind == "Fut":
        mb.scan("TN_Scan_fut", (0.60, 0.5909, 0.88))


def sac(mb, n=1):
    r = rnd_de(f"sacs{n}")
    for i in range(n):
        s = r.uniform(0.8, 1.15) if n > 1 else 0.93
        with mb.at(r.uniform(-0.22, 0.22) * (n > 1), r.uniform(-0.22, 0.22) * (n > 1), 0.0 if i < 3 else 0.3, rz=r.uniform(0, 360) * (n > 1)):
            mb.scan("TN_Scan_sac", (0.46 * s, 0.4613 * s, 0.5287 * s), fin=int(n > 1))


def reseau(mb, kind):
    r = rnd_de(kind)
    if kind == "PoteauBeton":                                                   # poteau électrique en béton ajouré
        h = 8.5
        for s in (-1, 1):
            brut(mb, [(s * 0.11 - 0.035, -0.12, 0), (s * 0.11 + 0.035, -0.12, 0), (s * 0.11 + 0.035, 0.12, 0), (s * 0.11 - 0.035, 0.12, 0), (s * 0.06 - 0.03, -0.08, h), (s * 0.06 + 0.03, -0.08, h), (s * 0.06 + 0.03, 0.08, h), (s * 0.06 - 0.03, 0.08, h)],
                 [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "TN_Concrete")
        for i in range(9):
            z = 0.3 + i * 0.95
            w = 0.11 - 0.05 * z / h
            mb.box((-w, -0.08, z), (w, 0.08, z + 0.25), "TN_Concrete")
        mb.box((-0.75, -0.05, h - 0.35), (0.75, 0.05, h - 0.25), G)
        an = []
        for i, x in enumerate((-0.65, -0.25, 0.25, 0.65)):
            with mb.at(x, 0, h - 0.25):
                mb.lathe([(0.012, 0), (0.012, 0.05), (0.040, 0.052), (0.046, 0.060), (0.030, 0.080), (0.030, 0.090), (0.046, 0.105), (0.030, 0.122), (0.030, 0.135), (0.022, 0.155), (0.0, 0.16)], "TN_Ceramic_White", seg=16)
            an.append(ancre(f"Fil{i}", "wire", (x, 0, h - 0.12)))
        return an
    if kind == "PoteauBois":
        mb.sweep([(0, 0, 0), (0.02, 0, 3.5), (0.0, 0.02, 7.0)], 0.13, "TN_Wood_Planks", seg=10, r_end=0.09)
        mb.beam((-0.6, 0.08, 6.6), (0.6, 0.08, 6.6), 0.09, 0.07, "TN_Wood_Planks")
        an = []
        for i, x in enumerate((-0.5, 0.0, 0.5)):
            with mb.at(x, 0.08, 6.65):
                mb.lathe([(0.012, 0), (0.012, 0.030), (0.046, 0.034), (0.048, 0.046), (0.030, 0.062), (0.030, 0.072), (0.043, 0.084), (0.026, 0.100), (0.024, 0.118), (0.0, 0.13)], "TN_Ceramic_White", seg=16)
            an.append(ancre(f"Fil{i}", "wire", (x, 0.08, 6.76)))
        mb.box((-0.10, -0.24, 5.2), (0.10, -0.10, 5.6), "TN_Metal_Grey")
        return an
    if kind == "Transfo":                                                       # cabine de transformateur sur poteau
        for x in (-0.9, 0.9):
            mb.box((x - 0.12, -0.12, 0), (x + 0.12, 0.12, 7.5), "TN_Concrete")
        mb.box((-1.05, -0.2, 4.0), (1.05, 0.2, 4.15), G)
        mb.rbox((-0.5, -0.38, 4.15), (0.5, 0.38, 5.2), "TN_Metal_Grey", r=0.06, seg=2, plane="XY")
        for i in range(8):
            for s in (-1, 1):
                mb.box((-0.42 + i * 0.115, s * 0.38, 4.25), (-0.40 + i * 0.115, s * 0.50, 5.05), "TN_Metal_Grey")
        for x in (-0.3, 0.0, 0.3):
            with mb.at(x, 0, 5.2):
                mb.lathe([(0.05, 0.0)] + [q for k in range(4) for q in ((0.036, 0.018 + k * 0.058), (0.070, 0.030 + k * 0.058), (0.066, 0.040 + k * 0.058), (0.036, 0.050 + k * 0.058))] + [(0.014, 0.26), (0.014, 0.30), (0.0, 0.30)], "TN_Glaze_Brown", seg=16)
        mb.box((-1.1, -0.05, 7.1), (1.1, 0.05, 7.2), G)
        for x, u in ((-0.3, -0.8), (0.0, 0.0), (0.3, 0.8)):                      # un câble par borne, jusqu'à son isolateur sur la traverse
            with mb.at(u, 0, 7.2):
                mb.lathe([(0.012, 0), (0.012, 0.03), (0.046, 0.034), (0.030, 0.062), (0.043, 0.084), (0.024, 0.118), (0.0, 0.13)], "TN_Ceramic_White", seg=12)
            mb.sweep([(x, 0, 5.49), (x, -0.02, 5.62), (x + (u - x) * 0.25, -0.10, 6.0), (x + (u - x) * 0.7, -0.10, 6.7), (u, -0.07, 7.12), (u, -0.045, 7.25)], 0.010, "TN_Plastic_Black", seg=6)
        return [ancre(f"Fil{i}", "wire", (x, 0, 7.3)) for i, x in enumerate((-0.8, 0.0, 0.8))]
    if kind == "Armoire":
        mb.scan("TN_Scan_armoire", (1.04, 0.46, 1.36))
    elif kind == "Telecom":
        mb.scan("TN_Scan_armoire_Creme", (0.72, 0.34, 1.10))
    elif kind == "Hydrant":
        mb.scan("TN_Scan_borne", (0.40, 0.3462, 0.82))
    elif kind == "Boite":                                                       # boîte aux lettres jaune, sans logo
        mb.tube((0, 0.0, 0), (0, 0.0, 0.8), 0.035, "TN_Metal_Dark", step=0.5)
        mb.rbox((-0.22, -0.18, 0.8), (0.22, 0.18, 1.45), "TN_Metal_Yellow", r=0.05, seg=2)
        mb.box((-0.15, -0.1815, 1.285), (0.15, -0.179, 1.325), "TN_Plastic_Black")      # fente sous son auvent
        mb.prism([(-0.180, 1.345), (-0.212, 1.318), (-0.210, 1.312), (-0.180, 1.330)], -0.165, 0.165, "TN_Metal_Yellow", plane="YZ")
        mb.rbox((-0.175, -0.186, 0.85), (0.175, -0.179, 1.255), "TN_Metal_Yellow", r=0.02, seg=2)      # porte : charnières, serrure, plaque des levées
        for z in (0.93, 1.17):
            mb.cyl((-0.178, -0.186, z - 0.025), (-0.178, -0.186, z + 0.025), 0.007, G, seg=8)
        mb.cyl((0.145, -0.185, 1.06), (0.145, -0.193, 1.06), 0.014, G, seg=12)
        mb.box((0.143, -0.1935, 1.052), (0.147, -0.1929, 1.068), "TN_Plastic_Black")
        mb.box((-0.10, -0.1885, 1.02), (0.10, -0.186, 1.20), "TN_Metal_White")
        mb.box((-0.10, -0.1895, 1.165), (0.10, -0.1884, 1.20), "TN_Plastic_Blue")
        for i in range(4):
            mb.box((-0.085, -0.1895, 1.036 + i * 0.030), (0.085 - 0.03 * (i % 2), -0.1884, 1.044 + i * 0.030), "TN_Plastic_Black")
    elif kind == "Cabine":                                                      # taxiphone hors service
        cadre(mb, -0.45, 0, 0.45, 2.2, 0.38, 0.44, 0.06, "TN_Metal_Painted")
        for x in (-0.42, 0.42):
            for y in (-0.42, 0.41):
                mb.box((x - 0.03, y - 0.03, 0), (x + 0.03, y + 0.03, 2.2), "TN_Metal_Painted")
            mb.box((x - 0.004, -0.39, 0.3), (x + 0.004, 0.38, 2.1), "TN_Glass")
            for z in (0.25, 1.2):
                mb.box((x - 0.02, -0.39, z), (x + 0.02, 0.38, z + 0.05), "TN_Metal_Painted")
        mb.rbox((-0.48, -0.48, 2.2), (0.48, 0.48, 2.38), "TN_Metal_Painted", r=0.06, seg=2, plane="XY")
        mb.box((-0.39, 0.372, 0.85), (0.39, 0.40, 1.85), "TN_Metal_Painted")          # fond de tôle qui porte l'appareil, tablette dessous
        mb.box((-0.36, 0.16, 0.86), (0.36, 0.372, 0.885), "TN_Metal_Grey")
        mb.rbox((-0.16, 0.24, 1.0), (0.16, 0.374, 1.6), "TN_Metal_Grey", r=0.02, seg=2)
        mb.box((-0.02, 0.236, 1.48), (0.13, 0.241, 1.55), "TN_Screen_Off")
        for i in range(12):
            mb.box((0.0 + (i % 3) * 0.042, 0.232, 1.26 + (i // 3) * 0.045), (0.032 + (i % 3) * 0.042, 0.241, 1.292 + (i // 3) * 0.045), "TN_Plastic_Black")
        mb.box((0.02, 0.232, 1.06), (0.12, 0.241, 1.12), "TN_Plastic_Black")
        mb.box((-0.12, 0.20, 1.32), (-0.05, 0.24, 1.56), "TN_Plastic_Black")
        mb.sweep([(-0.085, 0.21, 1.32), (-0.10, 0.15, 1.05), (0.0, 0.18, 0.92), (0.08, 0.24, 1.02)], 0.008, D, seg=5)
    elif kind == "Regard":
        mb.cyl((0, 0, -0.02), (0, 0, 0.012), 0.35, "TN_Metal_Dark", seg=22)
        for i in range(5):
            mb.box((-0.22, -0.21 + i * 0.10, 0.012), (0.22, -0.18 + i * 0.10, 0.02), "TN_Metal_Dark")
    elif kind == "Avaloir":
        for a, b in (((-0.35, -0.22), (0.35, -0.17)), ((-0.35, 0.17), (0.35, 0.22)), ((-0.35, -0.17), (-0.30, 0.17)), ((0.30, -0.17), (0.35, 0.17))):
            mb.box((a[0], a[1], -0.03), (b[0], b[1], 0.01), "TN_Metal_Dark")
        for i in range(9):
            x = -0.27 + i * 0.0675
            mb.box((x - 0.012, -0.17, -0.02), (x + 0.012, 0.17, 0.006), "TN_Metal_Dark")


def abribus(mb, kind="Verre", W=3.6):
    m = "TN_Metal_Painted" if kind == "Verre" else MUR
    if kind == "Verre":
        for x in (0.1, W / 2, W - 0.1):
            mb.box((x - 0.04, 1.16, 0), (x + 0.04, 1.24, 2.4), m)
            mb.beam((x, 1.2, 2.35), (x, -0.1, 2.5), 0.06, 0.08, m)
        rows = [[(W * j, 1.35 - 1.6 * i / 6, 2.40 + 0.18 * math.sin(PI * 0.5 * i / 6)) for j in (0, 0.25, 0.5, 0.75, 1)] for i in range(7)]
        mb.grid(rows[::-1], "TN_Metal_White", thick=0.03)
        for a, b in ((0.14, W / 2 - 0.04), (W / 2 + 0.04, W - 0.14)):
            mb.box((a, 1.196, 0.35), (b, 1.204, 2.1), "TN_Glass")
            for z in (0.30, 2.1):
                mb.box((a, 1.17, z), (b, 1.23, z + 0.05), m)
        mb.box((0.5, 0.72, 0.44), (W - 0.5, 1.08, 0.49), "TN_Metal_White")
        for x in (0.8, W - 0.8):
            mb.box((x - 0.03, 0.85, 0), (x + 0.03, 0.95, 0.44), m)
        return [_texte(W / 2, -0.26, 2.5, W - 0.6, 0.16)]
    mb.box((0, 1.2, 0), (W, 1.4, 2.4), MUR)
    for x in (0, W - 0.2):
        mb.box((x, 0.2, 0), (x + 0.2, 1.2, 2.4), MUR)
    mb.box((-0.15, -0.2, 2.4), (W + 0.15, 1.55, 2.55), "TN_Concrete")
    mb.box((-0.16, -0.21, 2.42), (W + 0.16, -0.20, 2.53), "TN_Paint_Blue")
    mb.box((0.2, 0.8, 0.38), (W - 0.2, 1.2, 0.46), "TN_Tile_Blue")
    mb.box((0.2, 0.85, 0), (W - 0.2, 1.2, 0.38), "TN_Tile_White")
    return [_texte(W / 2, -0.22, 2.47, W - 0.6, 0.1)]


def kiosque(mb, kind):
    if kind == "Journaux":                                                      # kiosque hexagonal vert
        R = 1.05
        mb.lathe([(R, 0), (R, 0.95)], "TN_Metal_Green", seg=6, smooth=False)
        for i in range(6):
            a = 2 * PI * i / 6
            mb.beam((R * math.cos(a), R * math.sin(a), 0.95), (R * math.cos(a), R * math.sin(a), 2.3), 0.07, 0.07, "TN_Metal_Green")
        for i in range(6):
            a, b = 2 * PI * i / 6, 2 * PI * (i + 1) / 6
            if i == 4:
                continue
            q = [(R * 0.98 * math.cos(a), R * 0.98 * math.sin(a), 0.95), (R * 0.98 * math.cos(b), R * 0.98 * math.sin(b), 0.95), (R * 0.98 * math.cos(b), R * 0.98 * math.sin(b), 2.1), (R * 0.98 * math.cos(a), R * 0.98 * math.sin(a), 2.1)]
            mb.quads([tuple(q)], "TN_Shutter_Steel_White")
        mb.lathe([(R * 1.02, 2.1), (R * 1.02, 2.3), (R * 1.45, 2.34), (R * 1.45, 2.42), (R * 0.55, 2.85), (R * 0.5, 2.95), (0.12, 3.2), (0.05, 3.4), (0.0, 3.45)], "TN_Metal_Green", seg=6, smooth=False)
        mb.box((-0.6, -R * 0.87 - 0.35, 0.95), (0.6, -R * 0.87 + 0.05, 1.0), "TN_Metal_White")
        A, debut = R * math.cos(PI / 6), len(mb.ops)
        for i in range(6):                                                      # chaque pan : plinthe, corniche, cadre mouluré autour du panneau, tôle rivetée
            with mb.at(0, 0, 0, rz=60 * i + 30 + 90):
                mb.box((-0.545, -A - 0.030, 0), (0.545, -A + 0.02, 0.13), "TN_Metal_Green")
                mb.box((-0.545, -A - 0.034, 0.885), (0.545, -A + 0.02, 0.945), "TN_Metal_Green")
                for a, b in (((-0.47, 0.20), (0.47, 0.235)), ((-0.47, 0.785), (0.47, 0.82)), ((-0.47, 0.235), (-0.435, 0.785)), ((0.435, 0.235), (0.47, 0.785))):
                    mb.box((a[0], -A - 0.014, a[1]), (b[0], -A + 0.005, b[1]), "TN_Metal_Green")
                if i != 4:                                                      # panneau du haut : cadre et traverse
                    for a, b in (((-0.49, 0.95), (0.49, 0.99)), ((-0.49, 2.05), (0.49, 2.10)), ((-0.49, 1.50), (0.49, 1.54))):
                        mb.box((a[0], -A - 0.004, a[1]), (b[0], -A + 0.024, b[1]), "TN_Metal_Green")
        for z in (1.32, 1.66):                                                  # rayons du fond
            mb.box((-0.50, A - 0.30, z), (0.50, A - 0.05, z + 0.02), "TN_Wood_Planks")
        r = rnd_de("kiosque")
        for k, x in enumerate((-0.36, 0.0, 0.36)):                              # piles sur la tablette, journaux debout sur les rayons
            with mb.at(0, 0, 0, rz=0):
                mar.journal(mb, x, -R * 0.87 - 0.16, 1.0, k, r, pile=True)
            for q, z in enumerate((1.34, 1.68)):
                mar.journal(mb, x + r.uniform(-0.02, 0.02), A - 0.17, z, k + q + 1, r)
        for op in mb.ops[debut:]:                                               # de loin, le volume du kiosque suffit
            op[2]["lod_max"] = 0
    elif kind == "Glaces":
        mb.box((-1.0, -0.7, 0.12), (1.0, 0.7, 1.05), "TN_Metal_White")
        mb.box((-1.0, -0.705, 0.3), (1.0, -0.7, 0.85), "TN_Metal_Painted")
        mb.box((-1.05, -0.85, 1.05), (1.05, 0.72, 1.10), "TN_Metal_White")
        for x in (-0.95, 0.95):
            for y in (-0.65, 0.65):
                mb.box((x - 0.03, y - 0.03, 1.1), (x + 0.03, y + 0.03, 2.2), "TN_Metal_White")
        mb.box((-1.0, 0.64, 1.1), (1.0, 0.68, 2.2), "TN_Metal_White")
        from .aides import toile
        toile(mb, -1.2, 1.2, [(0.0, 2.5), (-0.5, 2.36), (-1.0, 2.2)], "TN_Fabric_Stripes", creux=0.03, lambrequin=0.18, feston=8, part=0.66)
        toile(mb, 1.2, -1.2, [(0.0, 2.5), (0.95, 2.2)], "TN_Fabric_Stripes", creux=0.03, part=0.34)
        for i, m in enumerate(("TN_Fabric_Pink", "TN_Fabric_Beige", "TN_Food_Green", "TN_Food_Orange", "TN_Fabric_White", "TN_Food_Bread")):      # bacs d'inox et glaces en vagues
            x0 = -0.93 + i * 0.31
            mb.box((x0, -0.60, 1.10), (x0 + 0.29, -0.12, 1.125), "TN_Metal_Galva")
            mb.grid([[(x0 + 0.015 + 0.26 * u / 6, -0.585 + 0.45 * v / 8, 1.125 + 0.055 * math.sin(PI * u / 6) ** 0.6 * math.sin(PI * v / 8) ** 0.5 + 0.012 * math.sin(v * 2.4 + u) * math.sin(PI * u / 6)) for u in range(7)] for v in range(9)], m)
        mb.grid([[(x, y, z) for x in (-0.95, 0.95)] for y, z in ((-0.72, 1.10), (-0.70, 1.28), (-0.62, 1.42), (-0.50, 1.48))], "TN_Glass", thick=0.006)
        for x in (-0.8, 0.8):
            mb.cyl((x - 0.03, -0.4, 0.16), (x + 0.03, -0.4, 0.16), 0.16, "TN_Rubber", seg=12)
            mb.cyl((x - 0.03, 0.4, 0.16), (x + 0.03, 0.4, 0.16), 0.16, "TN_Rubber", seg=12)
    return [_texte(0, -0.9, 2.2 if kind == "Journaux" else 0.6, 1.2, 0.25)]


def barriere(mb, kind):
    if kind == "Police":                                                        # barrière de foule
        mb.sweep([(-1.1, 0, 0.12), (-1.1, 0, 0.95), (-1.0, 0, 1.05), (1.0, 0, 1.05), (1.1, 0, 0.95), (1.1, 0, 0.12)], 0.019, G, seg=8)
        mb.tube((-1.1, 0, 0.22), (1.1, 0, 0.22), 0.014, G, step=0.6)
        for i in range(17):
            mb.rod((-1.0 + i * 0.125, 0, 0.22), (-1.0 + i * 0.125, 0, 1.04), 0.011, 0.011, G)
        for x in (-0.85, 0.85):
            mb.sweep([(x, -0.3, 0.016), (x, -0.22, 0.05), (x, -0.05, 0.185), (x, 0.0, 0.198), (x, 0.05, 0.185), (x, 0.22, 0.05), (x, 0.3, 0.016)], 0.016, G, seg=8)      # pied cintré, soudé sous la traverse
    elif kind == "Levante":
        mb.box((-0.21, -0.18, 0), (0.21, 0.18, 0.025), "TN_Metal_Dark")              # coffre : socle boulonné, porte à serrure, ouïes, capot en pente, feu
        for x in (-0.19, 0.19):
            for y in (-0.16, 0.16):
                mb.cyl((x, y, 0.025), (x, y, 0.045), 0.011, G, seg=6, lod_max=1)
        mb.box((-0.18, -0.15, 0.025), (0.18, 0.15, 0.965), "TN_Metal_Yellow")
        mb.prism([(-0.165, 0.965), (0.165, 0.965), (0.165, 0.982), (0.0, 1.0), (-0.165, 0.982)], -0.195, 0.195, "TN_Metal_Yellow", plane="YZ")
        mb.box((-0.150, -0.156, 0.075), (0.150, -0.150, 0.70), "TN_Metal_Yellow", lod_max=1)
        mb.cyl((0.115, -0.156, 0.40), (0.115, -0.163, 0.40), 0.014, G, seg=12, lod_max=1)
        for i in range(6):
            mb.box((-0.10, -0.1575, 0.12 + i * 0.022), (0.10, -0.1555, 0.130 + i * 0.022), "TN_Plastic_Black", lod_max=0)
        mb.cyl((0, 0, 1.0), (0, 0, 1.012), 0.045, "TN_Plastic_Black", seg=14)
        mb.dome((0, 0, 1.012), 0.038, "TN_Food_Orange", h=0.055, seg=14, steps=3)
        mb.cyl((0, -0.200, 0.90), (0, -0.150, 0.90), 0.060, G, seg=18)                # axe, moyeu et bride qui tiennent la lisse
        mb.cyl((0, -0.262, 0.90), (0, -0.200, 0.90), 0.034, "TN_Metal_Dark", seg=14)
        mb.box((-0.11, -0.262, 0.845), (0.20, -0.248, 0.955), "TN_Metal_Dark")
        for i in range(8):
            mb.box((0.05 + i * 0.4663, -0.248, 0.862), (0.05 + (i + 1) * 0.4663, -0.196, 0.938), "TN_Metal_Red" if i % 2 else "TN_Metal_White")
        mb.box((3.78, -0.250, 0.858), (3.79, -0.194, 0.942), "TN_Rubber")
        mb.box((-0.55, -0.262, 0.80), (-0.11, -0.196, 1.0), "TN_Metal_Dark")          # contrepoids
        mb.box((3.62, -0.30, 0), (3.82, -0.14, 0.015), G)                            # fourche d'appui
        mb.box((3.695, -0.247, 0.015), (3.745, -0.197, 0.80), G)
        for y in (-0.262, -0.186):
            mb.box((3.695, y - 0.004, 0.77), (3.745, y + 0.004, 0.90), G)
        mb.box((3.695, -0.262, 0.77), (3.745, -0.186, 0.785), G)
    elif kind == "Herse":
        for i in range(12):
            a = PI / 4 + (i % 2) * PI / 2
            mb.beam((-1.0 + i * 0.18, 0.18 * math.cos(a), 0.5 - 0.28), (-1.0 + i * 0.18, -0.18 * math.cos(a), 0.5 + 0.28), 0.02, 0.02, D)
        mb.tube((-1.1, 0, 0.5), (1.1, 0, 0.5), 0.04, D)
        for x in (-1.05, 1.05):
            for s in (-1, 1):
                mb.beam((x, 0, 0.5), (x, s * 0.35, 0), 0.04, 0.04, D)


def fontaine_place(mb):
    """Fontaine de place : bassin octogonal en céramique, vasque de marbre."""
    mb.lathe([(1.5, 0), (1.5, 0.48), (1.58, 0.50), (1.58, 0.58), (1.30, 0.58), (1.30, 0.30)], "TN_Tile_Deco", seg=8, smooth=False, cap1=False)
    mb.lathe([(1.60, 0.50), (1.60, 0.59), (1.28, 0.59), (1.28, 0.50)], "TN_Marble_White", seg=8, smooth=False, cap0=False, cap1=False)
    mb.lathe([(1.32, 0.42), (0.0, 0.42)], "TN_Water", seg=8, smooth=False, cap0=False, cap1=False)
    mb.lathe([(1.32, 0.30), (0.0, 0.30)], "TN_Tile_Blue", seg=8, smooth=False, cap0=False, cap1=False)      # fond, vu à travers l'eau du jeu
    mb.lathe([(0.22, 0.2), (0.22, 0.5), (0.12, 0.58), (0.11, 0.95), (0.20, 1.02), (0.58, 1.12), (0.62, 1.17), (0.55, 1.15), (0.10, 1.08), (0.07, 1.35), (0.13, 1.42), (0.26, 1.48), (0.24, 1.50), (0.04, 1.48), (0.03, 1.62), (0.0, 1.66)], "TN_Marble_White", seg=16, cap0=False)
    mb.lathe([(0.52, 1.145), (0.0, 1.145)], "TN_Water", seg=14, cap0=False, cap1=False)


def horloge(mb, h=3.4):
    mb.lathe([(0.20, 0), (0.20, 0.10), (0.13, 0.18), (0.10, 0.7), (0.12, 0.75), (0.07, 0.85), (0.06, h - 0.3), (0.10, h - 0.22)], FONTE, seg=12)
    mb.cyl((0, -0.12, h + 0.12), (0, 0.12, h + 0.12), 0.34, FONTE, seg=22)
    for s in (-1, 1):
        y = s * 0.12
        mb.cyl((0, y, h + 0.12), (0, y + s * 0.012, h + 0.12), 0.29, "TN_Paint_White", seg=22)
        for i in range(12):
            a = 2 * PI * i / 12
            mb.box((0.25 * math.sin(a) - 0.008, min(y + s * 0.012, y + s * 0.018), h + 0.12 + 0.25 * math.cos(a) - 0.02), (0.25 * math.sin(a) + 0.008, max(y + s * 0.012, y + s * 0.018), h + 0.12 + 0.25 * math.cos(a) + 0.02), "TN_Metal_Black")
        for a, l, w in ((305, 0.155, 0.018), (60, 0.225, 0.012)):                    # dix heures dix ; le jeu peut les cacher et poser les siennes
            c, d = math.sin(math.radians(a)) * s * -1, math.cos(math.radians(a))
            q = lambda t, e: (t * c + e * d, h + 0.12 + t * d - e * c)
            mb.slab([q(-0.04, -w / 2), q(l * 0.8, -w / 2), q(l, 0), q(l * 0.8, w / 2), q(-0.04, w / 2)], min(y + s * 0.019, y + s * 0.023), max(y + s * 0.019, y + s * 0.023), "TN_Metal_Black")
        mb.cyl((0, y + s * 0.012, h + 0.12), (0, y + s * 0.027, h + 0.12), 0.016, "TN_Metal_Black", seg=12)
    return [ancre("Aiguilles_A", "clock", (0, -0.135, h + 0.12)), ancre("Aiguilles_B", "clock", (0, 0.135, h + 0.12), rot_z=180)]


def pompe(mb, kind="Essence"):
    if kind == "Essence":
        mb.box((-0.45, -0.28, 0), (0.45, 0.28, 0.12), "TN_Concrete")
        mb.rbox((-0.36, -0.22, 0.12), (0.36, 0.22, 1.75), "TN_Metal_White", r=0.04, seg=2)
        mb.box((-0.36, -0.225, 1.42), (0.36, 0.225, 1.70), "TN_Metal_Red")
        for s in (-1, 1):
            mb.box((-0.24, s * 0.22, 1.05), (0.24, s * 0.23, 1.36), "TN_Plastic_Black")
            mb.box((-0.20, s * 0.23, 1.10), (0.20, s * 0.233, 1.20), "TN_Light_Emissive")
            x = s * 0.42
            mb.box((x - 0.05, -0.05, 0.85), (x + 0.05, 0.05, 1.15), "TN_Plastic_Black")
            from .aides import souple
            mb.sweep(souple([(x, 0.02, 0.90), (x + s * 0.05, 0.02, 0.62), (x + s * 0.03, 0.02, 0.34), (x - s * 0.01, 0.0, 0.27), (x - s * 0.035, -0.02, 0.40), (s * 0.365, -0.03, 1.00), (s * 0.355, -0.03, 1.34)], 5), 0.014, "TN_Rubber", seg=8)
            c = "TN_Plastic_Green" if s > 0 else "TN_Plastic_Red"      # pistolet dans son berceau : poignée, pontet, canon
            mb.rbox((x - 0.018, -0.09, 0.93), (x + 0.018, -0.05, 1.10), c, r=0.008, plane="XY")
            mb.beam((x, -0.07, 1.09), (x, 0.03, 1.16), 0.036, 0.045, c)
            mb.sweep(souple([(x, 0.03, 1.16), (x, 0.045, 1.19), (x, 0.045, 1.24)], 3), 0.011, "TN_Alu_Coffre", seg=8)
            for i in range(3):                                          # compteurs : prix, litres, prix au litre
                mb.box((-0.20, s * 0.2331, 1.225 + i * 0.042), (0.20, s * 0.2345, 1.255 + i * 0.042), "TN_Screen_Off")
                mb.box((0.02, s * 0.2346, 1.231 + i * 0.042), (0.17, s * 0.2352, 1.249 + i * 0.042), "TN_Led_Green")
    else:                                                                       # Auvent de station (module)
        for x in (0.5, 5.5):
            mb.box((x - 0.24, -0.24, 0), (x + 0.24, 0.24, 0.035), G)     # platine boulonnée
            for i in range(4):
                bx, by = x + (0.21 if i % 2 else -0.21), 0.21 if i > 1 else -0.21
                mb.cyl((bx, by, 0.035), (bx, by, 0.06), 0.014, G, seg=6)
            for a, c in ((0.036, 2.247), (2.253, 4.5)):                   # habillage du poteau en deux tôles, joint à mi-hauteur
                mb.box((x - 0.18, -0.18, a), (x + 0.18, 0.18, c), "TN_Alu_Panel_Blue")
        mb.box((-0.6, -2.4, 4.5), (6.6, 2.4, 5.1), "TN_Metal_White")
        for i in range(3):                                                # bandeau bleu en panneaux rapportés, joints de 6 mm
            for s in (-1, 1):
                mb.box((-0.62 + i * 2.4133 + 0.003, min(s * 2.40, s * 2.42), 4.62), (-0.62 + (i + 1) * 2.4133 - 0.003, max(s * 2.40, s * 2.42), 4.92), "TN_Alu_Panel_Blue")
        for s in (-1, 1):
            x = 3.0 + s * 3.61
            for a, c in ((-2.397, -0.003), (0.003, 2.397)):
                mb.box((x - 0.01, a, 4.62), (x + 0.01, c, 4.92), "TN_Alu_Panel_Blue")
        for x in (1.0, 3.0, 5.0):
            for y in (-1.2, 1.2):
                mb.box((x - 0.3, y - 0.15, 4.485), (x + 0.3, y + 0.15, 4.5), "TN_Light_Emissive")


def build_enseignes(kit):
    s = Atelier(kit, "Signs", etages="rdc", collision="none", placement="shop_top", texte="vierge : le jeu écrit le nom")
    f, b = "TN_Shutter_Steel_Blue", "TN_Metal_White"                       # tôle peinte, pas un mur peint : elle rouille, elle ne montre pas de mortier
    for W in (2.4, 3.6):
        s(f"Fascia_W{int(W * 100)}", lambda mb, W=W: bandeau(mb, W, 0.6, f, b), ["sign", "fascia", "blank"], width=W,
          couleurs=[{f: "TN_Metal_White", b: "TN_Metal_Painted"}, {f: "TN_Plastic_Red"}, {f: "TN_Metal_Dark", b: "TN_Metal_Gold"}, {f: "TN_Metal_Green"}, {f: "TN_Plastic_Yellow"}])
    for W in (1.6, 2.6):
        s(f"LightBox_W{int(W * 100)}", lambda mb, W=W: caisson(mb, W, 0.65), ["sign", "lightbox", "blank", "light"], width=W)
    s("PaintedWood_W200", lambda mb: bois_peint(mb, 2.0, 0.5), ["sign", "wood", "blank", "old"], width=2.0)
    s("Ceramic_W160", lambda mb: ceramique(mb, 1.6, 0.6), ["sign", "ceramic", "blank", "identity"], width=1.6)
    for f, en in (("Rond", "Round"), ("Ecu", "Shield"), ("Rect", "Panel"), ("Croix", "PharmacyCross"), ("Barbier", "BarberPole")):
        s(f"Projecting_{en}", lambda mb, f=f: drapeau(mb, f), ["sign", "projecting", "blank", "cabossable"], placement="facade")
    s("Fish_W160", poisson, ["sign", "fish", "restaurant", "identity"], width=1.6)
    g = Atelier(kit, "Signs", etages="rdc", placement="sidewalk")
    for k, en in (("Rond", "RoundLit"), ("Colonne", "Column"), ("Prix", "FuelPrices")):
        g(f"Totem_{en}", lambda mb, k=k: totem(mb, k), ["sign", "totem", "blank", "ground_prop"])
    g("Chalkboard_ABoard", chevalet, ["sign", "chalkboard", "cafe", "ecrasable", "ground_prop"], poids=1.5)
    s("Banner_W500", banderole, ["sign", "banner", "fabric"], placement="street", width=5.0)
    s("StreetPlate_Enamel", plaque_rue, ["sign", "street_name", "blank"], placement="facade")
    s("StreetPlate_Ceramic", lambda mb: plaque_rue(mb, "Ceramique"), ["sign", "street_name", "blank", "ceramic"], placement="facade")
    t = Atelier(kit, "Signs", etages="rue", placement="sidewalk")
    for k, en in (("Stop", "Stop"), ("Ceder", "GiveWay"), ("Danger", "Danger"), ("Ecole", "School"), ("Virage", "Bend"), ("SensInterdit", "NoEntry"), ("Vitesse", "SpeedLimit"),
                  ("Stationnement", "NoParking"), ("Arret", "NoStopping"), ("Obligation", "MandatoryRight"), ("Rondpoint", "Roundabout"), ("Passage", "Crossing"), ("Parking", "Parking"), ("Hopital", "Hospital"), ("Direction", "Direction"), ("Plage", "Beach")):
        t(f"Road_{en}", lambda mb, k=k: panneau(mb, k), ["sign", "road", "poteau", "ground_prop"], boites=[((-0.06, -0.02, 0), (0.06, 0.10, 2.7))])


def build(kit):
    build_enseignes(kit)
    s = Atelier(kit, "StreetFurniture", etages="rue", placement="sidewalk")
    fin = lambda h, r=0.12: [((-r, -r, 0), (r, r, h))]
    for b in (1, 2, 3):
        s(f"Lamp_CastIron_{b}", lambda mb, b=b: lampadaire_fonte(mb, b), ["lamp", "cast_iron", "light", "poteau", "identity"], boites=fin(3.6), poids=1.5, couleurs=teintes(OCRE, "TN_Metal_Dark", "TN_Metal_Green"))
    s("Lamp_Road_H700", candelabre, ["lamp", "road", "light", "poteau"], boites=fin(7.0))
    s("Lamp_RoadDouble_H800", lambda mb: candelabre(mb, 8.0, True), ["lamp", "road", "light", "poteau"], boites=fin(8.0))
    s("Lamp_Globe_H300", boule, ["lamp", "globe", "light", "poteau"], boites=fin(3.2))
    s("Lamp_Bollard", borne_lumineuse, ["lamp", "bollard", "light", "poteau"])
    s("Lamp_Wall", applique, ["lamp", "wall", "light"], placement="facade", collision="none", couleurs=teintes(OCRE, "TN_Metal_Dark"))
    s("Lamp_StringLights_W500", guirlande, ["lamp", "string", "light"], placement="terrace", collision="none")
    s("TrafficLight", feu, ["traffic_light", "poteau"], boites=fin(3.2, 0.16))
    s("TrafficLight_Mast", lambda mb: feu(mb, True), ["traffic_light", "poteau"], boites=fin(5.6, 0.16))
    for k, en in (("Lattes", "Slats"), ("Zellige", "Zellige"), ("Pierre", "Stone"), ("Beton", "Concrete"), ("Courbe", "CurvedWall")):
        s(f"Bench_{en}", lambda mb, k=k: banc(mb, k), ["bench"] + (["cabossable"] if k == "Lattes" else []) + (["identity"] if k in ("Zellige", "Courbe") else []))
    for k, en in (("Rond", "Round"), ("Carre", "SquareWhiteBlue"), ("Long", "LongZellige"), ("Arbre", "TreeSurround")):
        s(f"Planter_{en}", lambda mb, k=k: bac(mb, k), ["planter"])
    for k, en in (("Fonte", "CastIron"), ("Beton", "Concrete"), ("Sphere", "Sphere"), ("Chaine", "Chain"), ("Arceau", "Hoop")):
        s(f"Bollard_{en}", lambda mb, k=k: borne(mb, k), ["bollard"] + (["poteau"] if k in ("Fonte",) else ["cabossable"] if k in ("Chaine", "Arceau") else []))
    r, w = "TN_Paint_Red", "TN_Paint_White"
    s("Kerb_W200", lambda mb: bordure(mb, r, w), ["kerb", "road", "identity"], length=2.0, tileable=True,
      couleurs=[{r: "TN_Paint_Yellow", w: "TN_Paint_Black"}, {r: "TN_Paint_Blue"}, {r: "TN_Concrete", w: "TN_Concrete"}])
    for k, en in (("Conteneur", "Container"), ("Bac", "WheelieBin"), ("Corbeille", "Basket"), ("Fut", "Drum")):
        s(f"Bin_{en}", lambda mb, k=k: poubelle(mb, k), ["bin", "cabossable" if k != "Bac" else "ecrasable"])
    s("Trash_Bag", sac, ["trash", "ecrasable"], collision="none")
    s("Trash_BagPile", lambda mb: sac(mb, 6), ["trash", "ecrasable"])
    for k, en, tg in (("PoteauBeton", "Pole_Concrete", ["pole", "electric"]), ("PoteauBois", "Pole_Wood", ["pole", "electric", "poteau"]), ("Transfo", "Pole_Transformer", ["pole", "electric"]), ("Armoire", "Cabinet_Electric", ["cabinet", "electric", "cabossable"]),
                      ("Telecom", "Cabinet_Telecom", ["cabinet", "telecom", "cabossable"]), ("Hydrant", "Hydrant", ["hydrant", "cabossable"]), ("Boite", "PostBox", ["postbox", "cabossable"]), ("Cabine", "PhoneBooth", ["phone", "glass", "cabossable"]),
                      ("Regard", "Manhole", ["manhole", "flat"]), ("Avaloir", "Drain", ["drain", "flat"])):
        kw = dict(collision="none") if k in ("Regard", "Avaloir") else dict(boites=fin(7.0, 0.16)) if k.startswith("Poteau") else dict(collision="boxes") if k == "Transfo" else {}
        s(en, lambda mb, k=k: reseau(mb, k), tg, **kw)
    s("BusShelter_Glass", abribus, ["bus_shelter", "glass"], collision="boxes")
    s("BusShelter_Masonry", lambda mb: abribus(mb, "Mur"), ["bus_shelter", "masonry", "identity"], collision="boxes")
    s("Kiosk_News", lambda mb: kiosque(mb, "Journaux"), ["kiosk", "news"])
    s("Kiosk_IceCream", lambda mb: kiosque(mb, "Glaces"), ["kiosk", "ice_cream", "identity"])
    for k, en in (("Police", "Crowd"), ("Levante", "Lifting"), ("Herse", "Chicane")):
        s(f"Barrier_{en}", lambda mb, k=k: barriere(mb, k), ["barrier", "cabossable"])
    s("Fountain_Octagon", fontaine_place, ["fountain", "ceramic", "square", "identity"], poids=0.2)
    s("Clock_Post", horloge, ["clock", "poteau"], boites=fin(3.4), poids=0.2)
    s("Fuel_Pump", pompe, ["fuel", "station", "cabossable"], poids=0.3)
    s("Fuel_Canopy_W720", lambda mb: pompe(mb, "Auvent"), ["fuel", "station", "canopy"], collision="boxes", poids=0.2)
