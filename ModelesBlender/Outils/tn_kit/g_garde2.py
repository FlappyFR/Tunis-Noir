"""Garde-corps et balcons du deuxième relevé (docs/VARIETE_BATIMENTS.md)."""
import math

from .aides import fer, volute
from .balconies import RH, SLAB
from .core import SEG, rail_cap

PI = math.pi
D, TRIM, MUR = "TN_Metal_Dark", "TN_Plaster_Trim", "TN_WallPaint"


def r_losanges_longs(S, I, L=SEG):
    """Fers bleus croisés en losanges allongés, bague à chaque croisement."""
    m = "TN_Metal_Painted"
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.05, m)
    S.box((0, -0.012, 0.06), (L, 0.012, 0.09), m)
    n, z0, z1 = 3, 0.09, RH - 0.05
    p = L / n
    for i in range(n):
        x = i * p
        for s, y in ((1, -0.004), (-1, 0.004)):
            a, b = (x, x + p) if s > 0 else (x + p, x)
            fer(I, [(a, z0), (b, (z0 + z1) / 2), (a, z1)], 0.012, m, y=y, d=0.008)
        for z in ((3 * z0 + z1) / 4, (z0 + 3 * z1) / 4):
            I.box((x + p / 2 - 0.012, -0.011, z - 0.016), (x + p / 2 + 0.012, 0.011, z + 0.016), m, lod_max=0)


def r_main_bois(S, I, L=SEG):
    """Barreaux bleus droits, un sur deux torsadé d'une bague, main courante de bois usé."""
    m = "TN_Metal_Painted"
    S.rbox((0, -0.035, RH - 0.045), (L, 0.035, RH), "TN_Wood_Brown", r=0.014)
    S.box((0, -0.016, RH - 0.055), (L, 0.016, RH - 0.045), m)
    S.box((0, -0.012, 0.07), (L, 0.012, 0.095), m)
    for i in range(4):
        x = (i + 0.5) * L / 4
        I.rod((x, 0, 0.0 if i == 0 else 0.095), (x, 0, RH - 0.055), 0.014, 0.014, m)
        if i % 2:
            for z in (0.36, 0.70):
                I.box((x - 0.015, -0.015, z - 0.022), (x + 0.015, 0.015, z + 0.022), m, lod_max=1)


def r_losange_volute(S, I, L=SEG):
    """Grand losange noir, deux volutes affrontées dedans, enroulements dans les angles."""
    rail_cap(S, 0, L, 0.0, RH - 0.05, RH, 0.05, D)
    S.box((0, -0.010, 0.06), (L, 0.010, 0.085), D)
    I.rod((0.007, 0, 0.085), (0.007, 0, RH - 0.05), 0.014, 0.014, D)
    z0, z1, x = 0.085, RH - 0.05, (L + 0.014) / 2
    c, g = (z0 + z1) / 2, (L - 0.014) / 2
    fer(I, [(x, z0), (x + g, c), (x, z1), (x - g, c), (x, z0)], 0.014, D, d=0.010)
    for t in (-1, 1):
        fer(I, volute(x, c + t * 0.115, 0.108, t, 1.6, -90 * t), 0.011, D, d=0.010)
        for s in (-1, 1):
            fer(I, volute(x + s * (g - 0.072), c + t * (z1 - z0) * 0.385, 0.066, s * t, 1.3, 180 if s > 0 else 0), 0.010, D, d=0.010)


def r_croix_disque(S, I, L=SEG):
    """Claustra de béton : un X et son disque au centre, dans un cadre."""
    S.box((0, -0.07, 0), (L, 0.07, 0.20), MUR)
    S.box((0, -0.09, RH - 0.08), (L, 0.09, RH), TRIM)
    z0, z1, e = 0.20, RH - 0.08, 0.030
    for a, b in ((0.0, e), (L - e, L)):
        S.box((a, -0.05, z0), (b, 0.05, z1), TRIM)
    for a, b in ((z0, z0 + e), (z1 - e, z1)):
        S.box((e, -0.05, a), (L - e, 0.05, b), TRIM)
    x, c = L / 2, (z0 + z1) / 2
    I.beam((e, 0, z0 + e), (L - e, 0, z1 - e), 0.080, 0.050, TRIM)
    I.beam((e, 0, z1 - e), (L - e, 0, z0 + e), 0.076, 0.050, TRIM)
    I.cyl((x, -0.052, c), (x, 0.052, c), 0.112, TRIM, seg=24)
    I.dome((x, -0.052, c), 0.070, TRIM, normal=(0, -1, 0), h=0.022, seg=16, steps=2)


def r_brique(S, I, L=SEG):
    """Balustres blancs entre deux rangs de petites briques."""
    S.box((0, -0.08, 0), (L, 0.08, 0.16), "TN_Brick_Pink")
    S.box((0, -0.095, 0.16), (L, 0.095, 0.20), TRIM)
    S.box((0, -0.08, RH - 0.14), (L, 0.08, RH - 0.05), "TN_Brick_Pink")
    S.box((0, -0.10, RH - 0.05), (L, 0.10, RH), TRIM)
    h = RH - 0.34
    for i in range(3):
        with I.at((i + 0.5) * L / 3, 0, 0.20):
            I.lathe([(0.050, 0), (0.050, 0.04), (0.030, 0.07), (0.058, 0.20), (0.054, 0.27), (0.028, h - 0.14), (0.040, h - 0.08), (0.050, h - 0.04), (0.050, h)], TRIM, seg=16, cap0=False, cap1=False)


RAILS = [
    ("LongDiamonds", r_losanges_longs, ["metal", "diamond", "identity"], (0.05, 1.04, "TN_Metal_Painted")),
    ("WoodTop", r_main_bois, ["metal", "bars", "wood_top"], (0.05, 1.04, "TN_Metal_Painted")),
    ("DiamondScroll", r_losange_volute, ["metal", "scrolls", "wrought"], (0.05, 1.04, D)),
    ("DiscClaustra", r_croix_disque, ["masonry", "perforated", "fifties"], (0.2, 1.0, MUR)),
    ("BrickBalusters", r_brique, ["masonry", "balustrade", "brick"], (0.24, 1.1, TRIM)),
]


def _plan(W, D_, n=24):
    """Contour courbe d'un balcon : du mur au mur, ventre vers la rue."""
    return [(W / 2 - W / 2 * math.cos(PI * i / n), -D_ * math.sin(PI * i / n) ** 0.75) for i in range(n + 1)]


def _nez(mb, p, W, D_, prof, mat):
    """Bord mouluré : prof = (débord, z)."""
    k = lambda x, y, e: (W / 2 + (x - W / 2) * (1 + 2 * e / W), y * (1 + e / D_))
    mb.grid([[(*k(x, y, e), z) for x, y in p] for e, z in prof], mat, thick=0.012)


def b_courbe_volutes(mb, W=2.4, D_=0.95):
    """Balcon courbe : dalle moulurée, garde-corps noir ventru à volutes entre les fers."""
    p = _plan(W, D_)
    mb.prism(p, -SLAB, 0.0, "TN_Concrete", plane="XY")
    _nez(mb, p, W, D_, [(0.006, -SLAB - 0.03), (0.020, -SLAB), (0.045, -0.075), (0.050, -0.030), (0.030, 0.004)], TRIM)
    q = [(W / 2 + (x - W / 2) * 0.95, y * 0.94) for x, y in p]
    mb.sweep([(x, y, 1.0) for x, y in q], 0.021, D, seg=8)
    for z in (0.07, 0.80):
        mb.sweep([(x, y, z) for x, y in q], 0.009, D, seg=5)
    for i in range(0, len(q), 2):
        x, y = q[i]
        mb.rod((x, y, 0.0), (x, y, 1.0), 0.014, 0.014, D)
    for i in range(0, len(q) - 2, 2):                                          # une paire de volutes par travée, posée le long de la courbe
        (x0, y0), (x1, y1) = q[i], q[i + 2]
        L = math.hypot(x1 - x0, y1 - y0)
        ux, uy = (x1 - x0) / L, (y1 - y0) / L
        r = min(0.085, L * 0.40)
        for zc, s in ((0.70 - r * 0.2, 1), (0.17 + r * 0.2, -1)):                # deux volutes par travée, reliées par un fer droit
            mb.sweep([(x0 + ux * u, y0 + uy * u, z) for u, z in volute(L / 2, zc, r, s, 1.25, 90 * s, 20)], 0.0065, D, seg=4)
        mb.sweep([(x0 + ux * L / 2, y0 + uy * L / 2, z) for z in (0.17 + r * 0.95, 0.70 - r * 0.95)], 0.0065, D, seg=4)
        if L > 0.12:
            k = min(0.085, L * 0.42)
            mb.sweep([(x0 + ux * (L / 2 + k * math.cos(PI * a / 8)), y0 + uy * (L / 2 + k * math.cos(PI * a / 8)), 0.90 + k * math.sin(PI * a / 8)) for a in range(16)], 0.0060, D, seg=4, closed=True)


def b_colonnes(mb, W=3.0, D_=1.25, h=3.0):
    """Balcon courbe à balustres porté par deux colonnes, au-dessus de l'entrée. z = 0 : dessus de la dalle, le sol est à -h."""
    p = _plan(W, D_)
    mb.prism(p, -SLAB, 0.0, "TN_Concrete", plane="XY")
    _nez(mb, p, W, D_, [(-0.030, -0.34), (-0.030, -0.22), (0.010, -0.20), (0.045, -0.13), (0.060, -0.08), (0.060, -0.02), (0.030, 0.004)], TRIM)
    mb.prism([(W / 2 + (x - W / 2) * 0.97, y * 0.97) for x, y in p], -0.335, -SLAB, TRIM, plane="XY")
    q = [(W / 2 + (x - W / 2) * 0.93, y * 0.92) for x, y in p]
    for z0, z1, e in ((0.0, 0.10, 0.075), (0.88, 0.96, 0.085)):                # plinthe et tablette
        rows = []
        for k, z in ((-e, z0), (-e, z1), (e, z1), (e, z0)):
            rows.append([(W / 2 + (x - W / 2) * (1 - 2 * k / W), y * (1 - k / D_), z) for x, y in q])
        mb.grid(rows + rows[:1], TRIM, smooth=False)
    s = [0.0]
    for a, b in zip(q, q[1:]):
        s.append(s[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    n = 19
    for k in range(n):                                                          # balustres à pas égal le long de la courbe
        d = s[-1] * (k + 0.5) / n
        i = max(j for j in range(len(q)) if s[j] <= d)
        t = (d - s[i]) / (s[i + 1] - s[i])
        with mb.at(q[i][0] + (q[i + 1][0] - q[i][0]) * t, q[i][1] + (q[i + 1][1] - q[i][1]) * t, 0.10):
            mb.lathe([(0.050, 0), (0.050, 0.05), (0.028, 0.09), (0.060, 0.26), (0.050, 0.36), (0.026, 0.60), (0.045, 0.70), (0.050, 0.78)], TRIM, seg=10, cap0=False, cap1=False)
    H = h - 0.335
    for x in (W * 0.17, W * 0.83):
        with mb.at(x, -D_ * 0.62, -h):
            mb.box((-0.19, -0.19, 0), (0.19, 0.19, 0.10), TRIM)
            mb.lathe([(0.185, 0.10), (0.190, 0.13), (0.170, 0.16), (0.150, 0.17), (0.160, 0.20), (0.135, 0.23), (0.138, H * 0.4), (0.118, H - 0.30), (0.135, H - 0.285), (0.120, H - 0.265), (0.120, H - 0.22),
                      (0.160, H - 0.14), (0.175, H - 0.09)], TRIM, seg=20, cap0=False)
            mb.box((-0.19, -0.19, H - 0.09), (0.19, 0.19, H), TRIM)
