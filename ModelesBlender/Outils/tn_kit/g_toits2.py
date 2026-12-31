"""Finitions de toit et de façade du deuxième relevé (docs/VARIETE_BATIMENTS.md, section 7)."""
import math

from .aides import fer, rnd_de, tuiles_canal
from .g_toits import MUR
from .neuf import Atelier, corniche, teintes

BL, F = "TN_Paint_White", "TN_Metal_Dark"
BALUSTRE = [(0.050, 0), (0.050, 0.05), (0.030, 0.08), (0.052, 0.20), (0.050, 0.27), (0.026, 0.42), (0.024, 0.47), (0.040, 0.52), (0.048, 0.55), (0.048, 0.60)]


def attique(mb, W=2.0, H=1.25):
    """Acrotère haut percé d'une fenêtre à balustres : le mur continue de chaque côté, la pièce se répète."""
    e, p, zb, zt = 0.20, 0.28, 0.28, 0.98                                       # épaisseur, trumeau, appui, linteau
    mb.box((0, -e, 0), (W, 0, zb), MUR)
    mb.box((0, -e, zt), (W, 0, H - 0.07), MUR)
    for a, b in ((0, p), (W - p, W)):
        mb.box((a, -e, zb), (b, 0, zt), MUR)
    mb.box((0, -e - 0.04, H - 0.07), (W, 0.04, H), BL)                          # couronnement
    mb.box((p - 0.03, -e - 0.025, zb - 0.045), (W - p + 0.03, 0.025, zb), BL)
    L = W - 2 * p
    n = max(3, round(L / 0.17))
    for i in range(n):
        with mb.at(p + L * (i + 0.5) / n, -e / 2, zb):
            mb.lathe([(r, z * (zt - zb) / 0.60) for r, z in BALUSTRE], BL, seg=12, cap0=False, cap1=False)
    for y in (-e - 0.012, 0.0):                                                 # encadrement des deux côtés
        for g, d in (((p - 0.06, zb), (p, zt + 0.06)), ((W - p, zb), (W - p + 0.06, zt + 0.06)), ((p, zt), (W - p, zt + 0.06))):
            mb.box((g[0], y, g[1]), (d[0], y + 0.012, d[1]), BL)


def bande_tuiles(mb, W):
    """Bande de tuiles creuses en saillie, sous un balcon ou en haut d'un mur : une planche de rive, une moulure dessous."""
    corniche(mb, 0, W, [(0.05, 0.0), (0.05, 0.03), (0.10, 0.07), (0.10, 0.09)], BL)
    mb.prism([(0.0, 0.09), (-0.34, 0.09), (-0.34, 0.115), (0.0, 0.285)], 0.0, W, BL, plane="YZ")
    tuiles_canal(mb, W, (-0.40, 0.112), (0.0, 0.312), "TN_Roof_Clay", pas=0.20, rangs=2, graine="bande")


def pergola_beton(mb, W=3.6, D_=2.6, h=2.5):
    """Pergola de béton peint : deux poutres sur quatre poteaux, traverses à bouts taillés en gradins."""
    for x in (0.12, W - 0.12):
        for y in (-D_ + 0.12, -0.12):
            mb.box((x - 0.12, y - 0.12, 0), (x + 0.12, y + 0.12, h), BL)
            mb.box((x - 0.15, y - 0.15, 0), (x + 0.15, y + 0.15, 0.10), BL)
            mb.box((x - 0.15, y - 0.15, h - 0.07), (x + 0.15, y + 0.15, h), BL)

    for y in (-D_ + 0.12, -0.12):                                               # chaque marche est un lit de la poutre : trois longueurs empilées
        for k in range(3):
            mb.box((-0.11 - 0.12 * k, y - 0.08, h + 0.08 * k), (W + 0.11 + 0.12 * k, y + 0.08, h + 0.08 * (k + 1)), BL)
    n = 7
    for i in range(n):
        x = 0.06 + (W - 0.12) * i / (n - 1)
        for k in range(3):
            mb.box((x - 0.045, -D_ - 0.08 - 0.12 * k, h + 0.24 + 0.066 * k), (x + 0.045, 0.08 + 0.12 * k, h + 0.24 + 0.066 * (k + 1)), BL)


def balcon_minaret(mb, R=1.55, r=0.95):
    """Balcon octogonal de minaret : encorbellement en trois rangs, dalle, garde-corps à panneaux ajourés. Fût de rayon r au centre."""
    O = lambda q: [(q * math.cos(math.radians(22.5 + 45 * i)), q * math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]
    a, b = r + 0.10, R - 0.16
    prof = [(r + 0.05, 0.0), (r + 0.05, 0.045), (r + 0.085, 0.060), (r + 0.085, 0.085), (a, 0.095)]
    prof += [(a + (b - a) * (1 - math.cos(math.pi / 2 * k / 7)), 0.095 + 0.245 * math.sin(math.pi / 2 * k / 7)) for k in range(1, 8)]      # gorge qui s'évase
    prof += [(b + 0.03, 0.345), (b + 0.03, 0.375)] + [(b + 0.03 + 0.09 * math.sin(math.pi / 2 * k / 4), 0.465 - 0.09 * math.cos(math.pi / 2 * k / 4)) for k in range(1, 5)]
    prof += [(R + 0.030, 0.470), (R + 0.040, 0.480), (R + 0.040, 0.585), (R + 0.028, 0.600)]
    with mb.at(0, 0, 0, rz=22.5):
        mb.lathe(prof, MUR, seg=8, smooth=False)
    cc = math.cos(math.radians(22.5))
    for i in range(8):                                                          # trois corbeaux par face, sous la gorge
        with mb.at(0, 0, 0, rz=45 * i):
            for k in (-1, 0, 1):
                x, d = k * 0.27, a * cc
                mb.prism([(-d, 0.11), (-d - 0.03, 0.11), (-d - 0.05, 0.16), (-d - 0.12, 0.215), (-d - 0.22, 0.27), (-(b + 0.02) * cc, 0.315), (-(b + 0.02) * cc, 0.345), (-d, 0.345)], x - 0.045, x + 0.045, BL, plane="YZ")
    z0, z1 = 0.60, 1.55
    co = math.cos(math.radians(22.5))
    for i in range(8):
        x, y = O(R - 0.06)[i]
        with mb.at(x, y, z0, rz=22.5 + 45 * i):
            mb.box((-0.075, -0.075, 0), (0.075, 0.075, z1 - z0 + 0.10), BL)
            mb.dome((0, 0, z1 - z0 + 0.10), 0.075, "TN_Tile_Green", normal=(0, 0, 1), h=0.13, seg=10, steps=3)
        L = 2 * (R - 0.06) * math.sin(math.radians(22.5)) - 0.15
        with mb.at(0, 0, z0, rz=45 * i + 135):                                  # panneau : la face est tournée vers -Y
            d = -(R - 0.06) * co
            mb.box((-L / 2, d - 0.05, 0), (L / 2, d + 0.05, 0.16), MUR)
            mb.box((-L / 2, d - 0.065, 0.84), (L / 2, d + 0.065, 0.93), BL)
            c, z, q = 0.0, 0.50, 0.24
            for t in (0, 45):                                                   # étoile à huit branches ajourée
                P = [(c + q * math.cos(math.radians(t + 90 * j)), z + q * math.sin(math.radians(t + 90 * j))) for j in range(4)]
                fer(mb, P + P[:1], 0.045, BL, y=d - 0.03, d=0.06)
            for s in (-1, 1):
                mb.box((s * (L / 2 - 0.02) - 0.02, d - 0.03, 0.16), (s * (L / 2 - 0.02) + 0.02, d + 0.03, 0.84), BL)
                mb.box((s * (0.24 + L / 2 - 0.04) / 2 - (L / 2 - 0.28) / 2, d - 0.025, 0.478), (s * (0.24 + L / 2 - 0.04) / 2 + (L / 2 - 0.28) / 2, d + 0.025, 0.522), BL)
            for a, b in ((0.16, 0.265), (0.735, 0.84)):
                mb.box((-0.022, d - 0.025, a), (0.022, d + 0.025, b), BL)


def attentes(mb, W=3.0):
    """Étage jamais fini : deux amorces de poteaux sur une poutre, fers à béton tordus et rouillés qui dépassent."""
    B, R = "TN_Concrete", "TN_Rust"
    mb.box((0, -0.25, 0), (W, 0, 0.22), B)
    r = rnd_de("attentes")
    for k, x in enumerate((0.16, W - 0.16)):
        h = 0.55 if k == 0 else 0.34
        mb.box((x - 0.125, -0.25, 0.22), (x + 0.125, 0.0, h), B)
        for sx in (-1, 1):
            for sy in (-1, 1):
                a, b = x + sx * 0.085, -0.125 + sy * 0.085
                t = r.uniform(0.55, 0.95)
                u, v = r.uniform(-0.07, 0.07), r.uniform(-0.07, 0.07)
                mb.sweep([(a, b, h - 0.03), (a + u * 0.15, b + v * 0.15, h + t * 0.4), (a + u * 0.6, b + v * 0.6, h + t * 0.75), (a + u * 1.6, b + v * 1.6, h + t)], 0.007, R, seg=6)
        z = h + 0.14
        mb.sweep([(x - 0.094, -0.219, z), (x + 0.094, -0.219, z), (x + 0.094, -0.031, z), (x - 0.094, -0.031, z)], 0.004, R, seg=4, closed=True)
    for i in range(7):                                                          # attentes de la poutre
        x = 0.55 + (W - 1.1) * i / 6
        mb.sweep([(x, -0.125, 0.20), (x + r.uniform(-0.02, 0.02), -0.125, 0.40), (x + r.uniform(-0.08, 0.08), -0.125 + r.uniform(-0.05, 0.05), r.uniform(0.46, 0.60))], 0.005, R, seg=5)


def auvent_beton(mb, W=1.8, av=0.75):
    """Auvent de béton incliné, posé sur deux jambes de force, larmier dessous."""
    mb.prism([(0.0, 0.42), (-av, 0.10), (-av, 0.0), (-av + 0.05, 0.0), (0.0, 0.32)], 0.0, W, BL, plane="YZ")
    for x in (0.14, W - 0.14):
        mb.prism([(0.0, -0.18), (0.0, 0.33), (-av * 0.72, 0.33 - 0.32 * 0.72), (-av * 0.66, -0.02 + 0.06), (-0.10, -0.12)], x - 0.05, x + 0.05, BL, plane="YZ")


def descente_coffret(mb, H=3.0):
    """Descente d'eau peinte avec le mur, colliers, coude au pied, et coffret de compteur au portillon tordu."""
    x, y, r = 0.09, -0.075, 0.05
    mb.sweep([(x, y, H), (x, y, 0.24), (x, y - 0.03, 0.15), (x, y - 0.13, 0.10)], r, BL, seg=12)
    for z in (0.45, 1.45, 2.45):
        mb.cyl((x, y, z), (x, y, z + 0.035), r + 0.006, F, seg=12)
        mb.box((x - 0.012, y + r - 0.005, z + 0.004), (x + 0.012, 0.0, z + 0.031), F)
    a, b, z0, z1 = 0.24, 0.70, 0.95, 1.60
    mb.box((a, -0.13, z0), (b, 0.0, z1), BL)
    mb.box((a - 0.02, -0.16, z1), (b + 0.02, 0.0, z1 + 0.025), BL)
    with mb.at(a + 0.02, -0.132, 0, rz=-7):
        mb.box((0, -0.006, z0 + 0.025), (b - a - 0.04, 0, z1 - 0.025), BL)
        mb.cyl((b - a - 0.08, -0.006, 1.27), (b - a - 0.08, -0.016, 1.27), 0.014, F, seg=10)
    mb.sweep([(a + 0.12, -0.05, z0), (a + 0.12, -0.05, 0.0)], 0.016, "TN_Plastic_Grey", seg=8)
    mb.sweep([(b - 0.10, -0.04, z1 + 0.02), (b - 0.10, -0.04, H)], 0.012, "TN_Plastic_Grey", seg=8)


def build(kit):
    p = Atelier(kit, "Parapets")
    p("BalusterWindow_W200", attique, ["parapet", "balusters", "identity"], width=2.0, placement="parapet_top")
    b = Atelier(kit, "Bands", collision="none")
    for W in (1.0, 3.0):
        b(f"Cornice_RedTiles_W{int(W * 100)}", lambda mb, W=W: bande_tuiles(mb, W), ["cornice", "tiles", "band"], width=W, placement="facade_top", couleurs=teintes("TN_Roof_Clay", "TN_Tile_Green", "TN_Tile_Blue"))
    r = Atelier(kit, "RoofStructures", etages="toit")
    r("Pergola_ConcreteStepped_W360", pergola_beton, ["pergola", "concrete"], width=3.6, depth=2.6, collision="boxes")
    r("MinaretBalcony_R155", balcon_minaret, ["minaret", "balcony", "octagonal"], radius=1.55, inner_radius=0.95, poids=0.05)
    r("RebarStarters_W300", attentes, ["unfinished", "rebar", "identity"], width=3.0, standing="pauvre")
    d = Atelier(kit, "Details", placement="wall")
    d("Awning_ConcreteSloped_W180", auvent_beton, ["awning", "concrete"], width=1.8)
    d("Downpipe_MeterBox_H300", descente_coffret, ["pipe", "meter", "painted"], height=3.0, collision="none")
