"""Nouveaux garde-corps, balcons, devantures, clôtures et portails de La Goulette."""
import math
import random

from mathutils import Matrix, Vector

from . import balconies, garages, windows
from .aides import brut, c_forge, cadre, cercle, echarpe, fer, pot, rnd_de, volute
from .balconies import INSET, RH, SLAB, drip_edge, rail_anchor, slab_rect, std_anchors
from .boundary import DARK, SEGL, WT, _coping, _gonds, _pyramid
from .core import MB, SEG, arc_points, rail_cap, transformed
from .garages import build_family, roller_parts, rot_about
from .g_portes import _fleur, _soleil, _treillis, _volutes
from .neuf import Atelier, ancre, arc, bandeau_arc, corniche

PI = math.pi
D, G, TRIM, MUR = "TN_Metal_Dark", "TN_Metal_Galva", "TN_Plaster_Trim", "TN_WallPaint"


# --------------------------------------------------------------------------- #
# Garde-corps : segment de 0.5 m, structure S + remplissage I
# --------------------------------------------------------------------------- #
def r_cercles(S, I, L=SEG):
    """Barreaux bleus sous une frise de cercles (photo du balcon bleu)."""
    m = "TN_Metal_Painted"
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.05, m)
    S.box((0, -0.01, RH - 0.25), (L, 0.01, RH - 0.23), m)
    S.box((0, -0.012, 0.06), (L, 0.012, 0.09), m)
    for i in range(3):
        fer(I, cercle((i + 0.5) * L / 3, RH - 0.14, 0.078, 12), 0.011, m, d=0.012)
    for i in range(5):
        x = (i + 0.5) * L / 5
        I.rod((x, 0, 0.0), (x, 0, RH - 0.25), 0.015, 0.015, m)


def r_soleil(S, I, L=SEG):
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.04, D)
    S.box((0, -0.012, 0.06), (L, 0.012, 0.09), D)
    fer(I, arc_points(L / 2, 0.09, 0.10, 0, 180, 6), 0.012, D, d=0.012)
    for i in range(1, 8):
        a = PI * i / 8
        dx, dz = math.cos(a), math.sin(a)
        t = min(L / 2 / abs(dx) if abs(dx) > 1e-6 else 9, (RH - 0.14) / dz)
        I.rod((L / 2 + 0.10 * dx, 0, 0.09 + 0.10 * dz), (L / 2 + t * dx, 0, 0.09 + t * dz), 0.012, 0.012, D)
    I.rod((0, 0, 0.09), (0, 0, RH - 0.05), 0.014, 0.014, D)


def r_vague(S, I, L=SEG):
    """Muret à découpe en vague, chaperon bleu (photo du balcon ondulé)."""
    n = 28
    haut = [(L * i / n, 0.82 + 0.09 * math.cos(2 * PI * i / n)) for i in range(n + 1)]
    S.slab([(0, 0), (L, 0)] + haut[::-1], -0.07, 0.07, MUR)
    v, f = [], []
    for x, z in haut:
        v += [(x, -0.09, z), (x, 0.09, z), (x, 0.09, z + 0.045), (x, -0.09, z + 0.045)]
    for i in range(n):
        a, b = 4 * i, 4 * i + 4
        f += [(a + k, b + k, b + (k + 1) % 4, a + (k + 1) % 4) for k in range(4)]
    f += [(0, 1, 2, 3), (4 * n + 3, 4 * n + 2, 4 * n + 1, 4 * n)]
    brut(S, v, f, "TN_Paint_Blue")


def r_tubes_blancs(S, I, L=SEG):
    m = "TN_Metal_White"
    S.box((0, -0.018, 0), (0.036, 0.018, RH), m)
    S.tube((0, 0, RH - 0.02), (L, 0, RH - 0.02), 0.022, m, seg=8)
    S.tube((0.036, 0, 0.12), (L, 0, 0.12), 0.013, m, seg=6)
    for i in range(4):
        x = 0.036 + (i + 0.7) * (L - 0.036) / 4.4
        I.rod((x, 0, 0.12), (x, 0, RH - 0.03), 0.014, 0.014, m)


def r_zellige(S, I, L=SEG):
    S.box((0, -0.07, 0), (L, 0.07, 0.88), MUR)
    S.box((0, -0.080, 0.20), (L, -0.07, 0.80), "TN_Tile_Deco_B")               # carreaux de 10 cm entiers, d'un poteau à l'autre
    for z in (0.17, 0.80):
        S.box((0, -0.084, z), (L, -0.07, z + 0.03), "TN_Tile_Blue")           # listel qui ferme le panneau
    S.box((0, -0.10, 0.88), (L, 0.10, 0.95), TRIM)
    S.box((0, -0.075, 0.95), (L, 0.075, RH), "TN_Tile_Blue")


def r_croix(S, I, L=SEG):
    """Croix de Saint-André en bois peint."""
    m = "TN_Wood_Sky"
    rail_cap(S, 0, L, 0.0, RH - 0.06, RH, 0.07, m)
    S.box((0, -0.03, 0.08), (L, 0.03, 0.14), m)
    S.box((0, -0.035, 0), (0.07, 0.035, RH - 0.06), m)
    I.rod((0.07, 0, 0.14), (L, 0, RH - 0.06), 0.035, 0.03, m, step=0.3)
    I.rod((0.07, 0.002, RH - 0.06), (L, 0.002, 0.14), 0.035, 0.026, m, step=0.3)


def r_coeur(S, I, L=SEG):
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.05, D)
    for z in (0.05, 0.80):
        S.box((0, -0.01, z), (L, 0.01, z + 0.022), D)
    _volutes(I, 0.0, 0.072, L, 0.80, 0.0, n=1, soin=True)
    I.beam((0.004, 0, 0.072), (0.004, 0, 0.80), 0.014, 0.012, D)
    for i in range(3):                                                    # ronds serrés entre les deux lisses
        x = (i + 0.5) * L / 3
        fer(I, cercle(x, 0.906, 0.0775, 40), 0.010, D, d=0.012, fin=0.4)      # le bord du dernier rond reste dans le segment : sinon il serait coupé à plat
        for z in (0.8235, 0.9875):                                        # soudures en haut et en bas
            I.dome((x, -0.004, z), 0.010, D, normal=(0, -1, 0), h=0.005, seg=12, steps=2)
        if i:
            I.box((x - L / 6 - 0.011, -0.0085, 0.899), (x - L / 6 + 0.011, 0.0085, 0.913), D, lod_max=0)      # bague entre deux ronds


def r_ecailles(S, I, L=SEG):
    """Tuiles creuses superposées en claustra (terrasses)."""
    S.box((0, -0.08, 0), (L, 0.08, 0.30), MUR)
    S.box((0, -0.10, RH - 0.06), (L, 0.10, RH), TRIM)
    n, r = 3, L / 6
    for k in range(4):
        for i in range(n + (k % 2)):
            cx = r * (2 * i + 1) - (r if k % 2 else 0)
            p = [(min(max(cx - r * math.cos(PI * j / 12), 0), L), 0.30 + k * 0.16 + 0.15 * math.sin(PI * j / 12)) for j in range(13)]
            fer(I, p, 0.018, "TN_Terracotta", d=0.13)


def r_vases(S, I, L=SEG):
    """Attique à balustres et dé central portant un vase (villas)."""
    S.box((0, -0.09, 0), (L, 0.09, 0.14), TRIM)
    S.box((0, -0.10, RH - 0.12), (L, 0.10, RH - 0.02), TRIM)
    S.box((L / 2 - 0.10, -0.095, 0.14), (L / 2 + 0.10, 0.095, RH - 0.12), MUR)
    S.box((L / 2 - 0.12, -0.115, RH - 0.02), (L / 2 + 0.12, 0.115, RH + 0.03), TRIM)
    with S.at(L / 2, 0, RH + 0.03):
        S.lathe([(0.05, 0), (0.06, 0.03), (0.025, 0.07), (0.05, 0.11), (0.10, 0.20), (0.105, 0.28), (0.075, 0.33), (0.10, 0.37), (0.085, 0.38), (0.0, 0.34)], TRIM, seg=24, cap1=False)
    for x in (0.07, L - 0.07):
        with I.at(x, 0, 0.14):
            I.lathe([(0.045, 0), (0.045, 0.05), (0.03, 0.08), (0.055, 0.28), (0.03, 0.52), (0.045, 0.62), (0.045, RH - 0.26)], TRIM, seg=20, cap0=False, cap1=False)


RAILS = [
    ("BlueCircles", r_cercles, ["metal", "circles", "identity"], (0.05, 1.04, "TN_Metal_Painted")),
    ("Sun", r_soleil, ["metal", "sun", "wrought"], (0.04, 1.0, D)),
    ("Wave", r_vague, ["masonry", "wave", "identity"], (0.2, 1.0, MUR)),
    ("WhiteTubes", r_tubes_blancs, ["metal", "bars", "typical"], (0.05, 1.0, "TN_Metal_White")),
    ("Zellige", r_zellige, ["masonry", "ceramic", "identity"], (0.2, 1.08, MUR)),
    ("WoodCross", r_croix, ["wood", "cross"], (0.09, 1.05, "TN_Wood_Sky")),
    ("Hearts", r_coeur, ["metal", "scrolls", "wrought"], (0.05, 1.04, D)),
    ("TileClaustra", r_ecailles, ["masonry", "tiles", "perforated"], (0.2, 1.05, MUR)),
    ("AtticVases", r_vases, ["masonry", "balustrade", "vases", "roof_edge"], (0.24, 1.1, TRIM)),
]


# --------------------------------------------------------------------------- #
# Balcons
# --------------------------------------------------------------------------- #
def _dalle(mb, pts, z0=-SLAB, z1=0.0, mat="TN_Concrete"):
    mb.prism(pts, z0, z1, mat, plane="XY")


def b_consoles(mb, W=3.0, D_=1.0):
    slab_rect(mb, W, D_, TRIM, 0.12)
    n = max(2, round(W / 1.2) + 1)
    for i in range(n):
        x = 0.18 + (W - 0.36) * i / (n - 1)
        mb.prism([(0, -0.62), (0, -0.12), (-D_ * 0.86, -0.12), (-D_ * 0.86, -0.20), (-D_ * 0.6, -0.26), (-D_ * 0.36, -0.44), (-0.12, -0.60)], x - 0.08, x + 0.08, TRIM, plane="YZ")
    mb.box((-0.02, -D_ - 0.03, -0.05), (W + 0.02, -D_, 0.0), TRIM)
    return std_anchors(W, D_)


def b_arrondi(mb, W=3.0, D_=1.1, r=0.55):
    """Balcon aux angles arrondis, trois filets (paquebot)."""
    p = [(0, 0), (0, -D_ + r)] + [(r - r * math.cos(PI / 2 * i / 6), -D_ + r - r * math.sin(PI / 2 * i / 6)) for i in range(1, 6)] + [(r, -D_), (W - r, -D_)] + \
        [(W - r + r * math.sin(PI / 2 * i / 6), -D_ + r - r * math.cos(PI / 2 * i / 6)) for i in range(1, 6)] + [(W, -D_ + r), (W, 0)]
    e, m = 0.10, 14
    _dalle(mb, [(W / 2 + (x - W / 2) * (1 - 0.03 / W), y * (1 - 0.015 / D_)) for x, y in p], mat=MUR)
    def tour(d):                                                               # le contour, rentré de d : un seul muret lisse, plus de pans raccordés
        c = lambda i: PI / 2 * i / m
        return [(d, 0.0), (d, -D_ * 0.25), (d, -D_ + r)] + [(r - (r - d) * math.cos(c(i)), -D_ + r - (r - d) * math.sin(c(i))) for i in range(1, m)] + [(r, -D_ + d), (W / 2, -D_ + d), (W - r, -D_ + d)] + \
            [(W - r + (r - d) * math.sin(c(i)), -D_ + r - (r - d) * math.cos(c(i))) for i in range(1, m)] + [(W - d, -D_ + r), (W - d, -D_ * 0.25), (W - d, 0.0)]
    mb.grid([[(x, y, z) for x, y in tour(0.012)] for z in (-SLAB, 0.0)], MUR, thick=0.024)      # nez de dalle lisse : les pans du polygone ne se voient plus
    mb.grid([[(x, y, z) for x, y in tour(e / 2)] for z in (0.0, 0.38, 0.75)], MUR, thick=e)
    mb.grid([[(x, y, 0.775) for x, y in tour(d)] for d in (-0.02, e / 2, e + 0.02)], TRIM, thick=0.05)
    p = tour(0.0)
    for z in (0.25, 0.40, 0.55):
        mb.sweep([(x, y, z) for x, y in p[1:-1]], 0.016, "TN_Paint_Blue", seg=6)
    mb.sweep([(x, y, 1.0) for x, y in tour(0.05)], 0.02, "TN_Metal_White", seg=8)
    q_ = tour(0.05)
    for x, y in q_[1:2] + q_[2:-2:5] + q_[-2:-1]:
        mb.tube((x, y, 0.8), (x, y, 1.0), 0.012, "TN_Metal_White", seg=6)


def b_demi_lune(mb, R=0.95):
    """Balconnet en demi-lune à barreaux bombés."""
    n = 24
    p = [(R - R * math.cos(PI * i / n), -R * 0.85 * math.sin(PI * i / n)) for i in range(n + 1)]
    _dalle(mb, [((x - R) * 0.985 + R, y * 0.985) for x, y in p], -0.05, 0.0, TRIM)
    prof = [(0.975, -0.004), (1.0, -0.012), (1.0, -0.045), (0.985, -0.058), (0.955, -0.066), (0.95, -0.085), (0.955, -0.110), (0.935, -0.140), (0.89, -0.180), (0.80, -0.228), (0.67, -0.272), (0.50, -0.306), (0.36, -0.318), (0.34, -0.330), (0.18, -0.340)]
    mb.grid([[((x - R) * k + R, y * k, z) for x, y in p] for k, z in prof], TRIM, thick=0.010)      # cul-de-lampe mouluré d'une seule courbe : plus de disques empilés
    c = [((x - R) * 0.95 + R, y * 0.95) for x, y in p]
    mb.sweep([(x, y, 1.0) for x, y in c], 0.022, D, seg=8)
    mb.sweep([(x, y, 0.06) for x, y in c], 0.010, D, seg=6)
    for x, y in c:
        dx, dy = (x - R) * 0.10, y * 0.13
        ventre = [math.sin(PI * (i / 9) ** 0.75) ** 1.4 for i in range(10)]                # ventre cintré d'un seul fer, plus de coudes
        mb.sweep([(x + dx * v, y + dy * v, i / 9) for i, v in enumerate(ventre)], 0.0085, D, seg=6)


def b_loggia(mb, W=3.0, D_=1.2, h=3.0):
    """Balcon entre deux joues pleines, arc surbaissé en façade."""
    slab_rect(mb, W, D_, MUR)
    for x in (0, W - 0.15):
        mb.box((x, -D_ + 0.15, 0), (x + 0.15, 0, h), MUR)
    zi = h - 0.75
    a = arc("Segment", W / 2, zi, W - 0.30, 20)
    mb.slab([(0, 0), (0.15, 0), (0.15, zi - 0.01)] + a[1:-1] + [(W - 0.15, zi - 0.01), (W - 0.15, 0), (W, 0), (W, h + 0.12), (0, h + 0.12)], -D_, -D_ + 0.15, MUR)      # façade d'un seul tenant : montants, arc et rive sans joint
    mb.box((0, -D_ + 0.15, h), (W, 0, h + 0.12), MUR)
    return [rail_anchor("RailFront", (0.15, -D_ + INSET, 0.015), "+X", W - 0.3)]


def b_filant(mb, W=6.0, D_=0.9):
    slab_rect(mb, W, D_)
    drip_edge(mb, W, D_)
    n = max(2, round(W / 1.0))
    for i in range(n + 1):                                                     # une console par mètre, dessous en quart de rond
        x = i * (W - 0.15) / n
        q, b = D_ * 0.8, -0.26
        mb.prism([(0, -SLAB), (-q, -SLAB), (-q, b)] + [(-q + 0.05 + (q - 0.12) * math.sin(PI / 2 * k / 6), -0.53 + (0.53 + b) * math.cos(PI / 2 * k / 6)) for k in range(7)] + [(-0.07, -0.6), (0, -0.6)], x, x + 0.15, MUR, plane="YZ")
        mb.box((x - 0.0 if i == 0 else x - 0.012, -q - 0.012, -SLAB - 0.035), (x + 0.15 + (0.012 if i < n else 0.0), 0, -SLAB), TRIM)
    return std_anchors(W, D_)


def b_equerre(mb, W=2.4, D_=0.9):
    """Balcon de bois sur équerres de fer (vieilles maisons)."""
    n = round(W / 0.14)
    for i in range(n):
        mb.box((i * W / n + 0.004, -D_, -0.03), ((i + 1) * W / n - 0.004, 0, 0.0), "TN_Wood_Planks")
    for x in (0.15, W / 2, W - 0.15):
        mb.box((x - 0.035, -D_, -0.14), (x + 0.035, 0, -0.03), "TN_Wood_Brown")
        mb.beam((x, -0.01, -0.65), (x, -D_ * 0.85, -0.14), 0.05, 0.05, "TN_Wood_Brown")
    return std_anchors(W, D_)


def b_francais(mb, w=1.4):
    """Garde-corps de porte-fenêtre à la française, bombé, sans dalle."""
    for x in (0.0, w):
        for z in (0.05, 0.98):
            mb.box((x - 0.012, -0.16, z - 0.012), (x + 0.012, 0, z + 0.012), D)
    for z in (0.05, 0.98):
        mb.box((-0.02, -0.17, z - 0.015), (w + 0.02, -0.14, z + 0.015), D)
    n = 11
    for i in range(n + 1):
        x = i * w / n
        for (ya, za), (yb, zb) in zip(((-0.155, 0.05), (-0.24, 0.22), (-0.26, 0.40), (-0.18, 0.72)), ((-0.24, 0.22), (-0.26, 0.40), (-0.18, 0.72), (-0.155, 0.98))):
            mb.rod((x, ya, za), (x, yb, zb), 0.012, 0.012, D)


def b_angle(mb, L=2.0, D_=1.0):
    """Balcon d'angle en L ; pivot au coin saillant du mur, le second côté longe +Y."""
    p = [(0, 0), (-0, -D_), (-0, -D_)]
    mb.box((-L, -D_, -SLAB), (D_, 0, 0), "TN_Concrete")
    mb.box((0, 0, -SLAB), (D_, L, 0), "TN_Concrete")
    mb.box((-L + 0.02, -D_ + 0.02, 0.0), (D_ - 0.02, 0, 0.015), "TN_Tile_Floor")
    mb.box((0, 0, 0.0), (D_ - 0.02, L - 0.02, 0.015), "TN_Tile_Floor")
    mb.box((-L, -D_ - 0.03, -SLAB), (D_ + 0.03, -D_, 0.0), TRIM)
    mb.box((D_, -D_, -SLAB), (D_ + 0.03, L, 0.0), TRIM)
    return [rail_anchor("RailLeft", (-L + INSET, 0, 0.015), "-Y", D_ - INSET), rail_anchor("RailFront", (-L + INSET, -D_ + INSET, 0.015), "+X", L + D_ - 2 * INSET),
            rail_anchor("RailRight", (D_ - INSET, -D_ + INSET, 0.015), "+Y", L + D_ - 2 * INSET)]


def b_jardiniere(mb, W=2.4, D_=1.0):
    slab_rect(mb, W, D_, MUR)
    mb.box((-0.03, -D_ - 0.32, -0.20), (W + 0.03, -D_ - 0.0, -0.12), MUR)
    for a, b in (((-0.03, -D_ - 0.32), (W + 0.03, -D_ - 0.24)), ((-0.03, -D_ - 0.08), (W + 0.03, -D_)), ((-0.03, -D_ - 0.24), (0.05, -D_ - 0.08)), ((W - 0.05, -D_ - 0.24), (W + 0.03, -D_ - 0.08))):
        mb.box((a[0], a[1], -0.12), (b[0], b[1], 0.30), MUR)
    mb.box((0.05, -D_ - 0.24, -0.12), (W - 0.05, -D_ - 0.08, 0.22), "TN_Soil")
    r = rnd_de("terreau")
    mb.grid([[(0.05 + (W - 0.10) * k / 24, y, 0.235 + h_ * 0.05 + r.uniform(-0.012, 0.012)) for k in range(25)] for y, h_ in ((-D_ - 0.24, 0), (-D_ - 0.19, 1), (-D_ - 0.13, 1), (-D_ - 0.08, 0))], "TN_Soil")      # terreau bombé
    for k in range(4):                                                         # tables en relief et trous d'écoulement : le bac se détache du mur
        a, b = 0.08 + k * (W - 0.10) / 4, (k + 1) * (W - 0.10) / 4 - 0.02 + 0.06
        for (u, v), (s, t) in (((a, -0.05), (b, -0.03)), ((a, 0.20), (b, 0.22)), ((a, -0.03), (a + 0.02, 0.20)), ((b - 0.02, -0.03), (b, 0.20))):
            mb.box((u, -D_ - 0.3215, v), (s, -D_ - 0.315, t), TRIM, lod_max=1)
        mb.cyl(((a + b) / 2, -D_ - 0.321, -0.085), ((a + b) / 2, -D_ - 0.312, -0.085), 0.011, "TN_Plastic_Black", seg=8, lod_max=0)
    return std_anchors(W, D_) + [ancre("Plantes", "planter", (0.05, -D_ - 0.16, 0.24), length=W - 0.1)]


# --------------------------------------------------------------------------- #
# Devantures (rez-de-chaussée commerçant) : vitrine + rideau dans plusieurs états
# --------------------------------------------------------------------------- #
def _vitrine(asm, w, top, mat, allege, amat, bandeau=None, porte="R"):
    """Vitrine à allège, porte vitrée d'un côté, imposte si la hauteur le permet."""
    zt = min(top, 2.25)
    lp = 0.95
    f = asm.part("ShopFront", collision=lambda: [((0, 0.05, 0), (w - lp, 0.17, max(0.1, allege))), ((0, 0.05, 0), (0.06, 0.17, top)), ((w - 0.06, 0.05, 0), (w, 0.17, top))])
    if allege > 0.05:
        f.box((0, 0.05, 0), (w - lp, 0.17, allege), amat)
        f.box((0, 0.03, allege), (w - lp, 0.18, allege + 0.04), mat)
    f.box((0, 0.06, zt - 0.05), (w, 0.16, zt), mat)
    f.box((0, 0.06, top - 0.05), (w, 0.16, top), mat)
    n = max(1, round((w - lp) / 1.2))
    xs = [i * (w - lp) / n for i in range(n + 1)] + [w]
    for x in xs:
        f.box((max(0, x - 0.03), 0.06, 0), (min(w, x + 0.03), 0.16, top - 0.05), mat)
    z0 = allege + 0.04 if allege > 0.05 else 0.03
    for i in range(n):
        windows.add_glass(asm, f"Glass_{i + 1}", xs[i] + 0.03, z0, xs[i + 1] - 0.03, zt - 0.05, 0.11, "ShopFront")
    if top - zt > 0.15:
        for i in range(n + 1):
            windows.add_glass(asm, f"Glass_T{i + 1}", xs[i] + 0.03, zt, xs[i + 1] - 0.03, top - 0.05, 0.11, "ShopFront")
    x0, x1 = w - lp + 0.03, w - 0.03
    d = asm.part("Door", pivot=(x1, 0.13, 0.0), motion=dict(type="hinge", axis="Z", min=-95, max=0))
    windows.sash_geo(d, x0, 0.01, x1, zt - 0.05, 0.09, 0.13, 0.07, mat)
    windows.add_glass(asm, "Glass_D", x0 + 0.07, 0.08, x1 - 0.07, zt - 0.12, 0.11, "Door")
    d.cyl((x0 + 0.06, 0.05, 0.9), (x0 + 0.06, 0.05, 1.35), 0.014, G, seg=8)
    for z in (0.95, 1.30):
        d.cyl((x0 + 0.06, 0.05, z), (x0 + 0.06, 0.09, z), 0.008, G, seg=6)
    return f


def _devanture(mat="TN_Alu_Dark", allege=0.45, amat=None, rideau="TN_Shutter_Steel", grille=False):
    def fn(asm, w, h, state=None):
        bh = 0.32
        top = h - bh
        _vitrine(asm, w, top, mat, allege, amat or mat)
        roller_parts(asm, 0.04, w - 0.04, top, 0.0, -0.005 if not grille else -0.01, (0, -0.04 if grille else -0.02, top, w, 0.04 if grille else 0.3, h),
                     [(0.0, 0.05), (w - 0.05, w)], slat_mat=rideau, state=state, grille=grille, lock=not grille)
        return dict(curtain="grille" if grille else "slats"), {}
    return fn


def d_bois_ancien(asm, w, h, state=None):
    """Vieille devanture de bois peint : soubassements à panneaux, volets de bois amovibles."""
    m = "TN_Wood_Green"
    zt = h - 0.45
    f = _vitrine(asm, w, zt, m, 0.62, m)
    for i in range(3):
        a, b = 0.08 + i * (w - 1.05) / 3, (i + 1) * (w - 1.05) / 3
        f.box((a, 0.035, 0.1), (b, 0.05, 0.54), m)
    f.box((0, 0.0, zt), (w, 0.17, h), m)
    f.box((-0.0, -0.05, h - 0.09), (w, 0.0, h), m)
    f.box((0.12, -0.012, zt + 0.06), (w - 0.12, 0.0, h - 0.12), "TN_Paint_White")           # bandeau d'enseigne vierge
    n = 4
    q = asm.part("Curtain", pivot=(0, 0.02, 0), collision="bbox", motion=dict(type="remove", note="volets de bois amovibles posés le soir"))
    for i in range(n):
        a, b = i * w / n + 0.01, (i + 1) * w / n - 0.01
        q.box((a, -0.005, 0.03), (b, 0.03, zt - 0.02), m)
        for z0, z1 in ((0.15, zt * 0.48), (zt * 0.54, zt - 0.15)):
            q.box((a + 0.10, -0.018, z0), (b - 0.10, -0.005, z1), m)
    drop = {"Curtain"} if state == "Open" else set()
    poses = {"Curtain": Matrix.Translation((0, 0, 0))}
    return dict(curtain="planches", states_note="HalfOpen = fermé"), dict(poses=poses, drop=drop)


def d_kiosque(asm, w, h, state=None):
    """Guichet de hanout : comptoir maçonné, ouverture de vente, porte pleine à deux vantaux bleus."""
    f = asm.part("ShopFront", collision=lambda: [((0, 0.0, 0), (w - 0.9, 0.2, 1.0))])
    f.box((0, 0.02, 0), (w - 0.9, 0.2, 0.95), "TN_Tile_Deco")
    f.box((-0.0, -0.22, 0.95), (w - 0.9, 0.2, 1.01), "TN_Marble_White")
    f.box((w - 0.9, 0.0, 0), (w - 0.82, 0.2, h - 0.3), MUR)
    f.box((0, 0.0, h - 0.3), (w, 0.2, h), MUR)
    for s, a, b, hx, z0 in (("L", 0.0, (w - 0.9) / 2, 0.0, 1.03), ("R", (w - 0.9) / 2, w - 0.9, w - 0.9, 1.03), ("D", w - 0.82, w, w, 0.02)):
        L = s == "L"
        lf = asm.part(f"Leaf_{s}", pivot=(hx, 0.02, z0), motion=dict(type="hinge", axis="Z", min=-170 if L else 0, max=0 if L else 170))
        lf.box((a + 0.005, -0.02, z0), (b - 0.005, 0.02, h - 0.31), "TN_Door_Paint")
        for z in (z0 + 0.12, h - 0.55):
            lf.box((a + 0.05, -0.035, z), (b - 0.05, -0.02, z + 0.09), "TN_Door_Paint")
        for z in (z0 + 0.15, h - 0.52):
            lf.cyl((hx, -0.02, z), (hx, -0.02, z + 0.08), 0.012, D, seg=6)
    t = {"HalfOpen": 80, "Open": 168}.get(state, 0)
    poses = {"Leaf_L": rot_about((0, -0.02, 0), "Z", -t), "Leaf_R": rot_about((w - 0.9, -0.02, 0), "Z", min(t, 100)), "Leaf_D": rot_about((w, -0.02, 0), "Z", t)} if t else {}
    return dict(leaves=3, comptoir=1.01), dict(poses=poses)


def d_cafe(asm, w, h, state=None):
    """Café ouvert sur la rue : panneaux vitrés repliables bois et verre, imposte."""
    m = "TN_Wood_Brown"
    zt = h - 0.55
    f = asm.part("ShopFront", collision=lambda: [((0, 0, 0), (0.08, 0.2, h)), ((w - 0.08, 0, 0), (w, 0.2, h))])
    cadre(f, 0, 0, w, h, 0.02, 0.16, 0.08, m, bas=False)
    f.box((0.08, 0.02, zt), (w - 0.08, 0.16, zt + 0.08), m)
    n = 4
    for i in range(1, n):
        x = i * w / n
        f.box((x - 0.02, 0.04, zt + 0.08), (x + 0.02, 0.14, h - 0.08), m)
    for i in range(n):
        windows.add_glass(asm, f"Glass_T{i + 1}", max(0.08, i * w / n + 0.02), zt + 0.08, min(w - 0.08, (i + 1) * w / n - 0.02), h - 0.08, 0.09, "ShopFront")
    e = (w - 0.16) / n
    poses = {}
    t = {"HalfOpen": 45, "Open": 86}.get(state, 0)
    for i in range(n):
        g = i < n / 2
        a, b = 0.08 + i * e, 0.08 + (i + 1) * e
        hx = a if g else b
        nom = f"Panel_{i + 1}"
        p = asm.part(nom, pivot=(hx, 0.10, 0.02), motion=dict(type="hinge", axis="Z", min=0 if g else -88, max=88 if g else 0, coupled="fold"))
        cadre(p, a + 0.004, 0.02, b - 0.004, zt - 0.01, 0.075, 0.12, 0.08, m)
        p.box((a + 0.084, 0.08, 0.10), (b - 0.084, 0.115, 0.55), m)
        p.box((a + 0.084, 0.075, 0.55), (b - 0.084, 0.12, 0.62), m)
        windows.add_glass(asm, f"Glass_{i + 1}", a + 0.084, 0.62, b - 0.084, zt - 0.09, 0.098, nom)
        if t:
            k = i if g else n - 1 - i
            s = 1 if g else -1
            r = math.radians(t)
            bord = 0.08 if g else w - 0.08
            poses[nom] = rot_about((hx, 0.10, 0), "Z", t * s) if k == 0 else \
                Matrix.Translation((bord + s * e * math.cos(r) - hx, e * math.sin(r), 0)) @ rot_about((hx, 0.10, 0), "Z", -t * s)
    return dict(leaves=n, curtain="panneaux"), dict(poses=poses)


def d_arcade_magasin(asm, w, h, state=None):
    """Boutique voûtée : arc plein cintre en pierre, deux grands vantaux de bois cintrés."""
    r = w / 2 - 0.25
    zi = h - r - 0.12
    zi = max(1.2, zi)
    rr = h - 0.12 - zi
    k = rr / r
    pts = [(w / 2 - r * math.cos(PI * i / 14), zi + rr * math.sin(PI * i / 14)) for i in range(15)]
    f = asm.part("ShopFront", collision=lambda: [((0, 0, 0), (0.25, 0.25, h)), ((w - 0.25, 0, 0), (w, 0.25, h))])
    c = Vector((w / 2, zi))                                               # vraies pierres d'arc, taillées jusqu'au bord du cadre : une plaque découpée en triangles montrait des traits en éventail
    n = 13

    def bord(q):
        d = Vector(q) - c
        t = min((w / 2) / abs(d.x) if abs(d.x) > 1e-6 else 1e9, (h - zi) / d.y if d.y > 1e-6 else 1e9)
        return c + d * t
    A = [(w / 2 - r * math.cos(PI * i / n), zi + rr * math.sin(PI * i / n)) for i in range(n + 1)]
    B = [bord(q) for q in A]
    for a, b, bo, ao in zip(A, A[1:], B[1:], B):
        coin = [(0.0, h)] if ao.x < 1e-4 and bo.y > h - 1e-4 else [(w, h)] if ao.y > h - 1e-4 and bo.x > w - 1e-4 else []
        f.prism([a, b, tuple(bo)] + coin + [tuple(ao)], 0.0, 0.25, "TN_Stone_Cut")
    k_ = max(2, round(zi / 0.42))
    for x in (0.0, w - 0.25):
        for i in range(k_):
            f.box((x, 0.0, zi * i / k_), (x + 0.25, 0.25, zi * (i + 1) / k_), "TN_Stone_Cut")
    m = "TN_Door_Paint"
    for s, a, b, hx in (("L", 0.26, w / 2 - 0.004, 0.26), ("R", w / 2 + 0.004, w - 0.26, w - 0.26)):
        L = s == "L"
        lf = asm.part(f"Leaf_{s}", pivot=(hx, 0.16, 0.02), motion=dict(type="hinge", axis="Z", min=0 if L else -95, max=95 if L else 0))
        n = 5
        for i in range(n):
            xa, xb = a + i * (b - a) / n + 0.003, a + (i + 1) * (b - a) / n - 0.003
            haut = []
            for j in range(5):
                x = xb - (xb - xa) * j / 4
                haut.append((x, zi - 0.01 + rr * math.sqrt(max(0.0, 1 - ((x - w / 2) / r) ** 2))))
            lf.prism([(xa, 0.02), (xb, 0.02)] + haut, 0.12, 0.16, m)
        for z in (0.3, 1.2):
            lf.box((a + 0.02, 0.16, z), (b - 0.02, 0.185, z + 0.12), m)
            lf.box((a if L else b - (b - a) * 0.7, 0.112, z + 0.04), (a + (b - a) * 0.7 if L else b, 0.12, z + 0.09), D)
    t = {"HalfOpen": 45, "Open": 92}.get(state, 0)
    poses = {"Leaf_L": rot_about((0.26, 0.16, 0), "Z", t), "Leaf_R": rot_about((w - 0.26, 0.16, 0), "Z", -t)} if t else {}
    return dict(leaves=2, curtain="vantaux"), dict(poses=poses)


DEVANTURES = [
    ("BlueShutter", _devanture("TN_Alu_Dark", 0.45, "TN_Tile_White", "TN_Shutter_Steel_Blue"), ["SH", "SW"], ["shop", "shopfront", "rideau_metallique", "typical", "identity"]),
    ("RustyShutter", _devanture("TN_Metal_Grey", 0.6, "TN_Tile_Brown", "TN_Shutter_Rusty"), ["SH"], ["shop", "shopfront", "rideau_metallique", "old"]),
    ("WhiteShutter", _devanture("TN_Alu_Frame", 0.0, None, "TN_Shutter_Steel_White"), ["SH", "SW"], ["shop", "shopfront", "rideau_metallique", "modern"]),
    ("BrownGrille", _devanture("TN_Alu_Brown", 0.3, "TN_Marble_Dark", grille=True), ["SH", "SW"], ["shop", "shopfront", "grille", "jewellery", "bank"]),
    ("OldWood", d_bois_ancien, ["SH"], ["shop", "shopfront", "wood", "old"]),
    ("Hanout", d_kiosque, ["SH"], ["shop", "hanout", "counter", "identity"]),
    ("CafeFolding", d_cafe, ["SH", "SW"], ["shop", "cafe", "folding", "wood"]),
    ("StoneVault", d_arcade_magasin, ["SH"], ["shop", "vault", "stone", "arched", "old"]),
]


# --------------------------------------------------------------------------- #
# Clôtures et portails
# --------------------------------------------------------------------------- #
def m_bleu(mb, h=1.6):
    mb.box((0, -WT / 2, 0), (SEGL, WT / 2, h), MUR)
    mb.box((0, -WT / 2 - 0.02, h), (SEGL, WT / 2 + 0.02, h + 0.08), "TN_Paint_Blue")
    mb.box((0, -WT / 2 - 0.012, 0), (SEGL, WT / 2 + 0.012, 0.35), "TN_Paint_Blue")


def m_vague(mb, h=1.5):
    n = 14
    haut = [(SEGL * i / n, h + 0.18 * math.cos(2 * PI * i / n)) for i in range(n + 1)]
    mb.slab([(0, 0), (SEGL, 0)] + haut[::-1], -WT / 2, WT / 2, MUR)
    v, f = [], []
    for x, z in haut:
        v += [(x, -WT / 2 - 0.03, z), (x, WT / 2 + 0.03, z), (x, WT / 2 + 0.03, z + 0.05), (x, -WT / 2 - 0.03, z + 0.05)]
    for i in range(n):
        a, b = 4 * i, 4 * i + 4
        f += [(a + k, b + k, b + (k + 1) % 4, a + (k + 1) % 4) for k in range(4)]
    f += [(0, 1, 2, 3), (4 * n + 3, 4 * n + 2, 4 * n + 1, 4 * n)]
    brut(mb, v, f, TRIM)


def m_brique(mb, h=1.8):
    mb.box((0, -0.10, 0), (SEGL, 0.10, h), "TN_Brick")
    for x in (0.0, SEGL - 0.22):
        mb.box((x, -0.13, 0), (x + 0.22, 0.13, h + 0.05), "TN_Concrete")
    mb.box((0, -0.12, 0), (SEGL, 0.12, 0.22), "TN_Concrete")


def m_ruine(mb, h=1.6):
    r = rnd_de("murruine")
    n = 10
    haut = [(SEGL * i / n, h * (0.45 + 0.5 * abs(math.sin(i * 0.9))) + r.uniform(-0.12, 0.1)) for i in range(n + 1)]
    mb.slab([(0, 0), (SEGL, 0)] + haut[::-1], -WT / 2, WT / 2, "TN_Wall_Damaged")
    for i in range(9):
        x, y, s = r.uniform(0.1, 1.9), r.choice((-1, 1)) * r.uniform(0.18, 0.55), r.uniform(0.06, 0.16)
        with mb.at(x, y, s * 0.35, rz=r.uniform(0, 90), rx=r.uniform(-25, 25)):
            mb.box((-s, -s * 0.7, -s * 0.4), (s, s * 0.7, s * 0.4), "TN_Stone_Rubble")


def m_claustra(mb, h=1.7):
    mb.box((0, -WT / 2, 0), (SEGL, WT / 2, 0.8), MUR)
    n = 5
    q = SEGL / n
    for i in range(n):
        fer(mb, cercle((i + 0.5) * q, 0.8 + q / 2, q / 2 - 0.016, 12), 0.032, MUR, d=0.12)
        fer(mb, cercle((i + 0.5) * q, 0.8 + 1.5 * q, q / 2 - 0.016, 12), 0.032, MUR, d=0.12)
    mb.box((0, -WT / 2 - 0.02, 0.8 + 2 * q), (SEGL, WT / 2 + 0.02, 0.8 + 2 * q + 0.08), TRIM)
    for x in (0.0, SEGL - 0.1):
        mb.box((x, -0.08, 0.8), (x + 0.1, 0.08, 0.8 + 2 * q), MUR)


def m_zellige(mb, h=1.5):
    mb.box((0, -WT / 2, 0), (SEGL, WT / 2, h), MUR)
    mb.box((0, -WT / 2 - 0.012, h - 0.42), (SEGL, -WT / 2, h - 0.10), "TN_Tile_Deco")
    _coping(mb, SEGL, h)


def m_beton(mb, h=2.0):
    """Clôture de plaques de béton préfabriquées (friches, chantiers, voie du TGM)."""
    mb.box((0, -0.06, 0), (0.12, 0.06, h + 0.05), "TN_Concrete")
    n = 4
    for i in range(n):
        mb.box((0.12, -0.02, i * h / n), (SEGL, 0.02, (i + 1) * h / n - 0.012), "TN_Concrete")
        mb.box((0.25, -0.032, i * h / n + 0.08), (SEGL - 0.12, -0.02, (i + 1) * h / n - 0.09), "TN_Concrete")


def c_canisse(mb, h=1.8):
    mb.sheet(0, SEGL, [(0.0, 0.03 + (h - 0.11) * i / 5) for i in range(6)], "TN_Reed", stepx=0.3, thick=0.012)
    r = rnd_de("canisse")
    n = 40
    for i in range(n):                                                    # cannes entières devant la nappe : bouts inégaux, un peu de travers
        x = 0.012 + (SEGL - 0.024) * (i + 0.5) / n + r.uniform(-0.012, 0.012)
        t = min(SEGL - 0.008, max(0.008, x + r.uniform(-0.022, 0.022)))
        mb.tube((x, -0.004, 0.03 + r.uniform(0, 0.03)), (t, -0.004, h if i == 17 else h - r.uniform(0.0, 0.13)), r.uniform(0.0045, 0.0065), "TN_Reed", seg=4, lod_max=0)
    for z in (0.3, h - 0.25):
        mb.tube((0, 0.016, z), (SEGL, 0.016, z), 0.006, "TN_Metal_Galva", seg=5, step=0.6)


def c_tole(mb, h=2.0):
    mb.sheet(0, SEGL, [(0.0, h * i / 5) for i in range(6)], "TN_Corrugated_Old", stepx=0.35, thick=0.005)


def c_poteau_bois(mb, h=2.1):
    mb.cyl((0, 0.05, 0), (0.0, 0.05, h), 0.045, "TN_Wood_Planks", seg=8)


def c_palme(mb, h=1.7):
    """Clôture de palmes sèches des paillotes de plage."""
    from .g_refaits import cale

    def f(mb):
        r = rnd_de("palmes")
        n = 26
        for i in range(n):                                                # vraies palmes sèches photographiées, debout, serrées entre deux perches
            x = SEGL * (i + 0.5) / n + r.uniform(-0.04, 0.04)
            y = (-0.03, 0.0, 0.03)[i % 3] + r.uniform(-0.008, 0.008)
            L = h * r.uniform(0.94, 1.08)
            W, t, co, v = L * r.uniform(0.27, 0.34), r.uniform(-0.16, 0.16), r.uniform(-0.05, 0.05), r.uniform(0.012, 0.03)
            R = []
            for j in range(5):
                q = j / 4
                cx, z = x + t * q * q + co * math.sin(PI * q), L * q
                R.append([(cx - W / 2, y + v, z), (cx, y, z), (cx + W / 2, y + v, z)])
            mb.nappes([([list(c) for c in zip(*R)], (0.0, 0.004, 1.0, 1 / 3 - 0.004), False, r.uniform(0.25, 0.75))], "TN_Ram_Palme")
        for z in (0.35, 1.2):
            mb.tube((0, -0.05, z), (SEGL, -0.05, z), 0.014, "TN_Wood_Planks", seg=6, step=0.7)
    cale(mb, (2.4015, 0.1173, 1.8101), f, bas=(-0.2007, -0.0587, 0.0))


def c_piquets(mb, h=1.0):
    """Barrière basse de bois blanc."""
    m = "TN_Wood_White"
    n = 14
    for i in range(n):
        x = (i + 0.5) * SEGL / n
        mb.prism([(x - 0.04, 0.05), (x + 0.04, 0.05), (x + 0.04, h - 0.06), (x, h), (x - 0.04, h - 0.06)], -0.03, -0.012, m)
    for z in (0.25, h - 0.28):
        mb.box((0, -0.012, z), (SEGL, 0.025, z + 0.07), m)
    mb.box((0, -0.03, 0), (0.08, 0.05, h - 0.1), m)


def _portail(motif, mat, leaves, plein=0.55):
    """Portail de fer battant à motif ; vantaux nommés Leaf_L / Leaf_R ou Leaf."""
    def fn(asm, w, h, state=None):
        coulures = []                                                     # filets de rouille posés sur la tôle (traces.py)
        _gonds(asm, (0.0, w) if leaves == 2 else (0.0,), (0.3, h - 0.35))
        m = w / 2
        noms = [("Leaf_L", 0.01, m - 0.005, 0.0, 1), ("Leaf_R", m + 0.005, w - 0.01, w, -1)] if leaves == 2 else [("Leaf", 0.01, w - 0.01, 0.0, 1)]
        for nom, a, b, hx, s in noms:
            lf = asm.part(nom, pivot=(hx, 0.0, 0.05), motion=dict(type="hinge", axis="Z", min=0 if s > 0 else -100, max=100 if s > 0 else 0))
            cadre(lf, a, 0.05, b, h - 0.02, -0.02, 0.02, 0.05, mat)
            lf.box((a + 0.05, -0.018, plein), (b - 0.05, 0.018, plein + 0.04), mat)
            lf.box((a + 0.05, -0.004, 0.10), (b - 0.05, 0.004, plein), mat)
            if b - a > 0.7 and plein > 0.4:                                    # tôle renforcée : panneau embouti et fer plat en croix soudé, comme chez le forgeron
                x0, x1, z0, z1 = a + 0.12, b - 0.12, 0.165, plein - 0.065
                for u0, v0, u1, v1 in ((x0, z0, x1, z0 + 0.022), (x0, z1 - 0.022, x1, z1), (x0, z0 + 0.022, x0 + 0.022, z1 - 0.022), (x1 - 0.022, z0 + 0.022, x1, z1 - 0.022)):
                    lf.box((u0, -0.011, v0), (u1, 0.011, v1), mat, lod_max=1)
                xm, zm, d = (x0 + x1) / 2, (z0 + z1) / 2, 0.45 * (z1 - z0 - 0.044)
                lf.raw([(xm - 1.7 * d, -0.004, zm), (xm, -0.004, zm - d), (xm + 1.7 * d, -0.004, zm), (xm, -0.004, zm + d), (xm, -0.022, zm)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], [mat] * 4, lod_max=1)      # pointe de diamant
                soudures = []
                r = random.Random(f"soudure{nom}{w:.2f}")
                bx0, bx1, bz0, bz1 = a + 0.05, b - 0.05, 0.10, plein               # cordons de soudure : par points le long du cadre, pleins aux coins des fers plats
                for (xa, za), (xb, zb) in (((bx0, bz0), (bx1, bz0)), ((bx0, bz1), (bx1, bz1)), ((bx0, bz0), (bx0, bz1)), ((bx1, bz0), (bx1, bz1))):
                    L = math.hypot(xb - xa, zb - za)
                    for k in range(max(2, round(L / 0.22))):
                        t, l = (k + r.uniform(0.25, 0.75)) / max(2, round(L / 0.22)), r.uniform(0.022, 0.045) / L
                        P = [(xa + (xb - xa) * u, -0.0055 + r.uniform(-0.0008, 0.0008), za + (zb - za) * u) for u in (t - l, t - l / 3, t + l / 3, t + l)]
                        if za == zb == bz1 and x0 < P[1][0] < x1:       # la coulure part de la soudure : c'est là que la peinture lâche et que l'eau s'arrête
                            soudures.append(xa + (xb - xa) * t)
                        for u in (-0.75, -0.25, 0.25, 0.75):              # vaguelettes du cordon
                            lf.dome((xa + (xb - xa) * (t + u * l), -0.0050, za + (zb - za) * (t + u * l)), 0.0062, mat, h=0.0046, seg=6, steps=1)
                        lf.sweep(P, 0.0040, mat, seg=5, lod_max=0)
                for xa, za, sx, sz in ((x0, z0, 1, 1), (x1, z0, -1, 1), (x0, z1, 1, -1), (x1, z1, -1, -1)):
                    lf.sweep([(xa + sx * 0.022 * u, -0.0112, za + sz * 0.022 * u + r.uniform(-0.001, 0.001)) for u in (0.20, 0.4, 0.6, 0.80)], 0.0030, mat, seg=5, lod_max=0)
                # coulures de rouille : sous la traverse et sous les fers plats
                coulures.extend([(x, -0.0052, plein - 0.002, r.uniform(0.018, 0.036), r.uniform(0.09, 0.22)) for x in soudures]
                                                             + [(r.uniform(x0 + 0.03, x1 - 0.03), -0.0052, z1 - 0.023, r.uniform(0.014, 0.026), r.uniform(0.06, 0.15)) for _ in range(2)])
            motif(lf, a + 0.05, plein + 0.04, b - 0.05, h - 0.07, 0.0)
            for z in (0.3, h - 0.35):
                lf.cyl((hx, 0.0, z), (hx, 0.0, z + 0.1), 0.016, mat, seg=8)
        x = m + 0.06 if leaves == 2 else w - 0.08
        lk = asm.part("Lock", pivot=(x, -0.02, 1.0), parent=noms[-1][0], collision=None)
        lk.rbox((x - 0.05, -0.05, 0.94), (x + 0.05, -0.02, 1.08), D, r=0.01, seg=1)
        lk.rod((x, -0.072, 1.02), (x - 0.12, -0.072, 1.02), 0.016, 0.016, D, step=0.5)                    # béquille
        lk.cyl((x, -0.05, 1.02), (x, -0.066, 1.02), 0.009, D, seg=8)
        t = {"HalfOpen": 45, "Open": 95}.get(state)
        poses, boxes = {}, [((0.0, -0.04, 0.0), (w, 0.04, h))]
        if t:
            boxes = []
            for nom, a, b, hx, s in noms:
                poses[nom] = rot_about((hx, 0, 0), "Z", s * t)
                L = b - a
                ex, ey = hx + s * L * math.cos(math.radians(t)), L * math.sin(math.radians(t))
                boxes.append(((min(hx, ex) - 0.03, -0.03, 0.0), (max(hx, ex) + 0.03, ey + 0.03, h)))
        return dict(leaves=leaves, opens="toward +Y (property side)", coulures=coulures if not t else []), dict(poses=poses, collision_boxes=boxes)
    return fn


def _motif_barres_vague(mb, x0, z0, x1, z1, y):
    n = max(3, round((x1 - x0) / 0.12))
    for i in range(1, n):
        x = x0 + i * (x1 - x0) / n
        mb.rod((x, y, z0), (x, y, z1), 0.016, 0.016, "TN_Metal_White", step=0.35)
    fer(mb, [(x0 + (x1 - x0) * k / 10, (z0 + z1) / 2 + 0.16 * math.sin(2 * PI * k / 10)) for k in range(11)], 0.022, "TN_Metal_White", y=y - 0.014, d=0.01)


def _portail_volutes(mb, x0, z0, x1, z1, y):
    """Grille de portail : barreaux, frise de fers en C entre deux lisses, anneaux sous la traverse haute. Tout se touche."""
    w = 0.014
    n = max(2, round((x1 - x0) / 0.30))
    q = (x1 - x0) / n
    r = q / 4 - w * 0.75
    zb, zt = z0 + 0.34 * (z1 - z0), z0 + 0.70 * (z1 - z0)
    za = z1 - q / 2 - w
    for z in (zb, zt, za):
        mb.beam((x0, y, z), (x1, y, z), 0.022, 0.016, D)
    for i in range(1, n):
        mb.beam((x0 + i * q, y, z0), (x0 + i * q, y, z1), w, w, D)
    for i in range(n):
        cx = x0 + (i + 0.5) * q
        for a, b in ((z0, zb), (zt, za)):
            mb.beam((cx, y, a), (cx, y, b), w, w, D)
        for s in (1, -1):
            c_forge(mb, cx, zb + 0.011, zt - 0.011, r, s, w * 0.85, D, y)
            fer(mb, cercle(cx + s * q / 4, (za + z1) / 2, q / 4 - w / 2, 14), 0.012, D, y=y, d=0.012)
        mb.box((cx - 0.016, y - 0.012, (zb + zt) / 2 - 0.018), (cx + 0.016, y + 0.012, (zb + zt) / 2 + 0.018), D, lod_max=1)


def _portail_soleil(mb, x0, z0, x1, z1, y):
    """Soleil levant en bas, soleil renversé en haut, disque au milieu relié aux montants."""
    from mathutils import Matrix as M
    _soleil(mb, x0, z0, x1, z1, y, 9)
    cx, zm, R = (x0 + x1) / 2, (z0 + z1) / 2, (x1 - x0) / 2 * 0.96
    with mb.xf(M.Translation((cx, 0, z1)) @ M.Rotation(math.pi, 4, "Y") @ M.Translation((-cx, 0, -z0))):
        _soleil(mb, x0, z0, x1, z1, y, 9)
    q = max(0.10, (z1 - z0) / 2 - R - 0.006)
    fer(mb, cercle(cx, zm, q, 18), 0.014, D, y=y, d=0.012)
    fer(mb, cercle(cx, zm, q * 0.45, 12), 0.012, D, y=y, d=0.012)
    for k in range(8):
        a = math.pi * k / 4 + math.pi / 8
        mb.beam((cx + q * 0.45 * math.cos(a), y, zm + q * 0.45 * math.sin(a)), (cx + q * math.cos(a), y, zm + q * math.sin(a)), 0.010, 0.010, D)
    for s in (1, -1):
        mb.beam((cx + s * q, y, zm), (x1 if s > 0 else x0, y, zm), 0.014, 0.012, D)


def g_bois_bleu(asm, w, h, state=None):
    """Portail de bois plein bleu à écharpes (cours, entrepôts, garages de pêcheurs)."""
    m = w / 2
    _gonds(asm, (0.0, w), (0.3, h - 0.35))
    p = "TN_Door_Paint"
    for nom, a, b, hx, s in (("Leaf_L", 0.01, m - 0.005, 0.0, 1), ("Leaf_R", m + 0.005, w - 0.01, w, -1)):
        lf = asm.part(nom, pivot=(hx, 0.0, 0.05), motion=dict(type="hinge", axis="Z", min=0 if s > 0 else -100, max=100 if s > 0 else 0))
        n = 8
        for i in range(n):
            lf.box((a + i * (b - a) / n + 0.004, -0.02, 0.05), (a + (i + 1) * (b - a) / n - 0.004, 0.005, h - 0.02), p)
        for z in (0.2, h * 0.5, h - 0.3):
            lf.box((a + 0.02, 0.005, z), (b - 0.02, 0.035, z + 0.11), p)
        for za, zb in ((0.31, h * 0.5), (h * 0.5 + 0.11, h - 0.3)):             # une écharpe par panneau, du bas côté gonds vers le haut
            echarpe(lf, (a + 0.05 if s > 0 else b - 0.05, za), (b - 0.05 if s > 0 else a + 0.05, zb), 0.10, 0.005, 0.034, p)
        for z in (0.3, h - 0.35):
            lf.box((a if s > 0 else b - 0.6, -0.028, z), (a + 0.6 if s > 0 else b, -0.02, z + 0.05), D)
        if s > 0:                                                               # anneau de tirage côté rue, barre de fermeture côté cour
            lf.cyl((b - 0.10, -0.02, 1.08), (b - 0.10, -0.030, 1.08), 0.035, D, seg=14)
            lf.sweep([(b - 0.10 + 0.045 * math.cos(PI * k / 8), -0.040, 1.04 + 0.045 * math.sin(PI * k / 8)) for k in range(16)], 0.006, D, seg=6, closed=True)
            lf.beam((b - 0.10, -0.028, 1.085), (b - 0.10, -0.046, 1.085), 0.014, 0.014, D)
            lf.box((b - 0.55, 0.036, 1.115), (b + 0.02, 0.050, 1.155), D)
            for x in (b - 0.45, b - 0.12):
                lf.box((x - 0.02, 0.005, 1.10), (x + 0.02, 0.054, 1.17), D)
    t = {"HalfOpen": 45, "Open": 95}.get(state)
    poses, boxes = {}, [((0.0, -0.04, 0.0), (w, 0.04, h))]
    if t:
        boxes = []
        for nom, hx, s in (("Leaf_L", 0.0, 1), ("Leaf_R", w, -1)):
            poses[nom] = rot_about((hx, 0, 0), "Z", s * t)
            ex, ey = hx + s * m * math.cos(math.radians(t)), m * math.sin(math.radians(t))
            boxes.append(((min(hx, ex) - 0.04, -0.03, 0.0), (max(hx, ex) + 0.04, ey + 0.03, h)))
    return dict(leaves=2, opens="toward +Y (property side)"), dict(poses=poses, collision_boxes=boxes)


PORTAILS = [
    ("PedestrianSun", _portail(_portail_soleil, D, 1), ["GP100x200"], ["gate", "pedestrian", "portillon", "sun"]),
    ("PedestrianScroll", _portail(_portail_volutes, D, 1), ["GP100x200"], ["gate", "pedestrian", "portillon", "wrought"]),
    ("DoubleScroll", _portail(_portail_volutes, D, 2), ["GD300x200"], ["gate", "double", "car", "wrought"]),
    ("DoubleWhiteWave", _portail(_motif_barres_vague, "TN_Metal_White", 2), ["GD300x200"], ["gate", "double", "car", "bars", "identity"]),
    ("DoubleGreenLattice", _portail(lambda mb, *a: _treillis(mb, *a, pas=0.2, mat="TN_Metal_Green"), "TN_Metal_Green", 2), ["GD300x200"], ["gate", "double", "car", "lattice"]),
    ("DoubleWoodBlue", g_bois_bleu, ["GD300x200"], ["gate", "double", "car", "wood", "identity"]),
]


def build(kit):
    from .assembly import add_parties
    from .balconies import poteau
    from . import g_garde2 as g2
    for style, fn, tags, (s, hh, mat) in RAILS + g2.RAILS:
        S, I = MB(), MB()
        fn(S, I)
        meta = dict(style=style, length=SEG, height=RH, tileable=True, max_stretch=0.2)
        add_parties(kit, "Railings", f"{style}_Seg050", S, I, tags=["railing", "segment"] + tags,
                    meta=dict(meta, post=poteau(kit, s, hh, mat), post_material=mat))
    b = Atelier(kit, "Balconies", etages="etage")
    for W in (1.8, 3.0):
        b(f"Consoles_W{int(W * 100)}_D100", lambda mb, W=W: b_consoles(mb, W), ["balcony", "consoles", "colonial", "identity"], width=W, depth=1.0)
    b("Rounded_W300_D110", b_arrondi, ["balcony", "paquebot", "rounded"], width=3.0, depth=1.1, style="paquebot")
    b("HalfMoon_W190", b_demi_lune, ["balcony", "half_moon", "wrought"], width=1.9, depth=0.8)
    b("Loggia_W300_D120", b_loggia, ["balcony", "loggia", "arched"], width=3.0, depth=1.2)
    b("Continuous_W600_D090", b_filant, ["balcony", "continuous"], width=6.0, depth=0.9)
    b("WoodBrackets_W240_D090", b_equerre, ["balcony", "wood", "old"], width=2.4, depth=0.9)
    b("French_PF", b_francais, ["balcony", "french", "wrought"], opening="PF", w=1.4, h=2.2, collision="none")
    b("Corner_L200_D100", b_angle, ["balcony", "corner"], width=2.0, depth=1.0)
    b("Planter_W240_D100", b_jardiniere, ["balcony", "planter"], width=2.4, depth=1.0)
    b("CurvedScroll_W240_D095", g2.b_courbe_volutes, ["balcony", "curved", "wrought", "identity"], width=2.4, depth=0.95)
    b("TwinColumns_W300_D125", g2.b_colonnes, ["balcony", "curved", "balustrade", "columns", "entrance"], width=3.0, depth=1.25)
    m = Atelier(kit, "BoundaryWalls", etages="rdc")
    for nom, fn, tags in (("WhiteBlue_H160", m_bleu, ["identity"]), ("WaveTop_H150", m_vague, ["wave"]), ("BrickRaw_H180", m_brique, ["raw", "brick"]), ("Collapsed_H160", m_ruine, ["ruin"]),
                          ("Circles_H170", m_claustra, ["claustra"]), ("Zellige_H150", m_zellige, ["ceramic"]), ("ConcretePanels_H200", m_beton, ["precast", "tgm"])):
        m(f"{nom}_W200", fn, ["boundary", "wall", "cloture"] + tags, length=SEGL, thickness=WT, tileable=True, street_side="-Y")
    c = Atelier(kit, "Fences", etages="rdc")
    c("Reed_Panel_W200", c_canisse, ["nappe", "reed", "beach"], length=SEGL, tileable=True)
    c("CorrugatedOld_Panel_W200", c_tole, ["nappe", "sheet", "worksite"], length=SEGL, tileable=True)
    c("PalmFronds_W200", c_palme, ["palm", "beach"], length=SEGL, tileable=True)
    c("WhitePickets_W200", c_piquets, ["wood", "low"], length=SEGL, tileable=True)
    c("WoodPost_H210", c_poteau_bois, ["post", "wood"])


def build_portes(kit):
    from .boundary import GATE_OPENINGS
    from .g_portails2 import PORTAILS as deux
    build_family(kit, "Gates", PORTAILS + deux, interior_depth=0.0, openings=GATE_OPENINGS)
    from .g_devantures2 import DEVANTURES as front2
    build_family(kit, "ShopFronts", DEVANTURES + front2)
