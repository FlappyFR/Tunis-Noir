"""Portes du deuxième relevé (docs/VARIETE_BATIMENTS.md) : une composition par modèle."""
import math

from .aides import fer, volute
from .doors import DY0, DY1, LY0, LY1, Z0, frame, glass_in, knocker, leaf, lever, panneau
from .g_portes import D, _deux, _imposte, _vantail

PI = math.pi


def _cadre(mb, a, b, z0, z1, c, y0, y1, mat):
    for p, q in (((a, z0), (a + c, z1)), ((b - c, z0), (b, z1)), ((a + c, z0), (b - c, z0 + c)), ((a + c, z1 - c), (b - c, z1))):
        mb.box((p[0], y0, p[1]), (q[0], y1, q[1]), mat)


def _cache(mb, w, zt, mat):
    mb.box((w / 2 - 0.022, LY0 - 0.016, Z0), (w / 2 + 0.026, LY0, zt), mat)


def st_twin_glass(asm, w, h):
    """Double, une vitre étroite par vantail derrière un fer à volutes, imposte à deux spirales, bas mouluré."""
    M, fw, zi = "TN_Wood_Green", 0.065, h - 0.50
    frame(asm, w, h, fw, M)

    def spirales(mb, x0, z0, x1, z1, y):
        cx, cz, r = (x0 + x1) / 2, (z0 + z1) / 2, (z1 - z0) * 0.40
        for s in (-1, 1):
            fer(mb, volute(cx + s * r * 1.12, cz, r, s, 2.1, 180 if s > 0 else 0), 0.013, D, y=y, d=0.012)
            mb.beam((cx + s * r * 2.12, y, cz), (x1 if s > 0 else x0, y, cz), 0.012, 0.012, D)
        mb.beam((cx, y, z0), (cx, y, z1), 0.014, 0.014, D)
    _imposte(asm, w, zi, h, fw, M, spirales)

    def dessin(mb, side, a, b, nom):
        zt, zv, c = zi - 0.064, 0.92, 0.13
        for p, q in (((a, Z0), (a + c, zt)), ((b - c, Z0), (b, zt)), ((a + c, Z0), (b - c, zv)), ((a + c, zt - 0.13), (b - c, zt))):
            mb.box((p[0], LY0, p[1]), (q[0], LY1, q[1]), M)
        glass_in(asm, "Glass_" + side, a + c, zv, b - c, zt - 0.13, nom)
        x, y = (a + b) / 2, LY0 + 0.008
        g = (b - a - 2 * c) / 2
        mb.beam((x, y, zv), (x, y, zt - 0.13), 0.012, 0.012, D)
        n = 3
        H = (zt - 0.13 - zv) / n
        for i in range(n):
            z = zv + (i + 0.5) * H
            for s in (-1, 1):
                for t in (-1, 1):
                    fer(mb, volute(x + s * g * 0.50, z + t * H * 0.23, g * 0.44, s * t, 1.2, 90 * t), 0.009, D, y=y, d=0.009)
        for za, zb in ((0.12, 0.30), (0.36, 0.84)):                              # deux tables moulurées à double cadre
            panneau(mb, a + 0.09, b - 0.09, za, zb, LY0, 0.012, M)
            panneau(mb, a + 0.135, b - 0.135, za + 0.045, zb - 0.045, LY0 - 0.012, 0.010, M)
    _deux(asm, w, zi - 0.064, fw, dessin, "Heavy_H140")
    _cache(_vantail(asm, "Leaf_R"), w, zi - 0.064, M)
    lever(asm, "Leaf_R", w / 2 + 0.075, toward=1, mat="TN_Metal_Brass")
    return dict(leaves=2)


def st_coffers(asm, w, h):
    """Bois sombre à petits caissons carrés, bouton central de laiton."""
    M, fw = "TN_Wood_Dark", 0.07
    frame(asm, w, h, fw, M)
    zt = h - fw
    mb = leaf(asm, "L", fw, w - fw, "Heavy_H140", zt)
    mb.box((fw, LY0, Z0), (w - fw, LY1, zt), M)
    n, m = 4, 8
    p, q = (w - 2 * fw - 0.08) / n, (zt - Z0 - 0.10) / m
    for i in range(n):
        for k in range(m):
            x, z = fw + 0.04 + i * p, Z0 + 0.05 + k * q
            panneau(mb, x + 0.014, x + p - 0.014, z + 0.014, z + q - 0.014, LY0, 0.022, M, biais=0.045)
    lever(asm, "Leaf_L", w - fw - 0.045, mat="TN_Metal_Brass")
    knocker(mb, w / 2, 1.42, mat="TN_Metal_Brass")
    return dict(leaves=1)


def st_ribbon(asm, w, h):
    """Turquoise à rubans croisés en relief, encadrement de pierre à crossettes."""
    M, fw = "TN_Wood_Sky", 0.06
    frame(asm, w, h, fw, M)
    sur = asm.part("Surround", collision=None)
    for a, c in (((-0.17, 0), (0, h)), ((w, 0), (w + 0.17, h)), ((-0.22, h), (w + 0.22, h + 0.19))):
        sur.box((a[0], -0.035, a[1]), (c[0], 0, c[1]), "TN_Stone_Cut")
    sur.box((-0.26, -0.075, h + 0.19), (w + 0.26, 0, h + 0.235), "TN_Stone_Cut")
    for x in (-0.19, w - 0.02):
        sur.box((x, -0.05, 0), (x + 0.21, 0, 0.20), "TN_Stone_Cut")
    zt = h - fw
    mb = leaf(asm, "L", fw, w - fw, "Heavy_H140", zt)
    mb.box((fw, LY0, Z0), (w - fw, LY1, zt), M)
    a, b, z0, z1 = fw + 0.07, w - fw - 0.07, 0.10, zt - 0.08
    _cadre(mb, a, b, z0, z1, 0.030, LY0 - 0.012, LY0, M)
    a, b, z0, z1 = a + 0.030, b - 0.030, z0 + 0.030, z1 - 0.030
    N, k = 5, 40
    for s in (-1, 1):                                                           # deux rubans qui s'entrelacent
        P = [((a + b) / 2 + s * (b - a) * 0.36 * math.sin(PI * N * i / k), z0 + (z1 - z0) * i / k) for i in range(k + 1)]
        fer(mb, P, 0.048, M, y=LY0 - (0.007 if s > 0 else 0.005), d=0.014 if s > 0 else 0.010)
    for i in range(N):
        z = z0 + (z1 - z0) * (i + 0.5) / N
        mb.dome(((a + b) / 2, LY0, z), 0.040, M, normal=(0, -1, 0), h=0.020, seg=12, steps=2)
        for s in (-1, 1):
            if 0 < i:
                mb.dome(((a + b) / 2 + s * (b - a) * 0.36, LY0, z0 + (z1 - z0) * i / N), 0.022, M, normal=(0, -1, 0), h=0.012, seg=8, steps=1)
    lever(asm, "Leaf_L", w - fw - 0.045, mat=D)
    return dict(leaves=1, overhang_x=0.26, overhang_top=0.235)


def st_two_tone(asm, w, h):
    """Brune et orange : croix, losange et tables géométriques en deux bois (années 60)."""
    M, O, fw = "TN_Wood_Brown", "TN_Wood_Raw", 0.06
    frame(asm, w, h, fw, M)
    zt = h - fw
    mb = leaf(asm, "L", fw, w - fw, "Butt_H100", zt)
    mb.box((fw, LY0, Z0), (w - fw, LY1, zt), M)
    a, b, y = fw + 0.075, w - fw - 0.075, LY0
    cx = (a + b) / 2
    H = (zt - 0.10 - 0.10) / 3
    for i in range(3):
        z0, z1 = 0.10 + i * H, 0.10 + (i + 1) * H - 0.05
        cz = (z0 + z1) / 2
        g, k = (b - a) / 2, (z1 - z0) / 2
        e = 0.030
        for s in (-1, 1):                                                       # quatre triangles clairs autour d'un losange sombre bordé
            for t in (-1, 1):
                P = [(cx + s * g, cz + t * k), (cx + s * g, cz + t * e * 1.4), (cx + s * e, cz + t * k)]
                mb.slab(P if s * t > 0 else P[::-1], y - 0.013, y, O)
        q = 0.62
        P = [(cx - g * q, cz), (cx, cz - k * q), (cx + g * q, cz), (cx, cz + k * q)]
        mb.slab(P, y - 0.010, y, M)
        mb.slab([(cx + (x - cx) * 0.55, cz + (z - cz) * 0.55) for x, z in P], y - 0.024, y - 0.010, O)
    lever(asm, "Leaf_L", w - fw - 0.036, mat="TN_Metal_Brass")
    return dict(leaves=1)


def st_fan(asm, w, h):
    """Étroite sous un arc plein : imposte en éventail de bois et vitres, vantail à quatre tables."""
    from .neuf import arc, bandeau_arc
    from .windows import arch_infill
    M, fw = "TN_Wood_Red", 0.055
    r = w / 2
    zi = h - r
    arch_infill(asm.part("Infill", collision=None), w, h, -0.001, 0.22)
    bandeau_arc(asm.part("Surround", collision=None), r, zi, w, "Plein", 0.10, -0.035, 0.0, "TN_Plaster_Trim", z0=0.0, n=18)
    frame(asm, w, zi, fw, M, head=False)
    tr = asm.part("Transom", collision=lambda: [((0, DY0, zi - 0.03), (w, DY1, h - 0.1))])
    tr.box((0, DY0 - 0.012, zi - 0.03), (w, DY1, zi + 0.035), M)
    ex = [q for q in arc("Plein", r, zi, w - 0.004, 18)]
    ra = (r - 0.055) / (r - 0.002)
    inn = [(r + (x - r) * ra, zi + (z - zi) * ra) for x, z in ex]
    for i in range(len(ex) - 1):
        tr.slab([ex[i], inn[i], inn[i + 1], ex[i + 1]][::-1], DY0, DY1, M)
    glass_in(asm, "Glass_T", 0.05, zi + 0.03, w - 0.05, h - 0.05, "Transom", y=0.13)
    c = 0.13
    tr.slab([(r - c, zi + 0.03)] + [(r + c * math.cos(PI - PI * i / 10), zi + 0.03 + c * math.sin(PI * i / 10)) for i in range(1, 10)] + [(r + c, zi + 0.03)], DY0 + 0.01, DY1 - 0.01, M)
    for i in range(1, 8):
        a = PI * i / 8
        tr.beam((r + c * 0.9 * math.cos(a), 0.10, zi + 0.03 + c * 0.9 * math.sin(a)), (r + (r - 0.05) * math.cos(a), 0.10, zi + (r - 0.05) * math.sin(a)), 0.024, 0.040, M)
    zt = zi - 0.034
    mb = leaf(asm, "L", fw, w - fw, "Heavy_H140", zt)
    mb.box((fw, LY0, Z0), (w - fw, LY1, zt), M)
    m = w / 2
    for x0, x1 in ((fw + 0.08, m - 0.035), (m + 0.035, w - fw - 0.08)):
        for z0, z1 in ((0.12, 0.62), (0.72, zt - 0.10)):
            panneau(mb, x0, x1, z0, z1, LY0, 0.016, M, biais=0.03)
    lever(asm, "Leaf_L", w - fw - 0.040, mat=D)
    return dict(leaves=1, overhang_x=0.10, overhang_top=0.10)


def st_service_wave(asm, w, h):
    """Service : tôle grise à deux cadres soudés, imposte barrée de fers ondulés."""
    M, fw, zi = "TN_Metal_Grey", 0.05, h - 0.42
    frame(asm, w, h, fw, M, sill=False)

    def ondes(mb, x0, z0, x1, z1, y):
        n = 7
        for i in range(n):
            x = x0 + (x1 - x0) * (i + 0.5) / n
            fer(mb, [(x + 0.020 * math.sin(2 * PI * k / 10), z0 + (z1 - z0) * k / 10) for k in range(11)], 0.012, D, y=y, d=0.010)
    _imposte(asm, w, zi, h, fw, M, ondes)
    zt = zi - 0.064
    a, b = fw, w - fw
    mb = leaf(asm, "L", a, b, "Butt_H100", zt)
    mb.box((a, LY0 + 0.012, Z0), (b, LY1 - 0.010, zt), M)
    _cadre(mb, a, b, Z0, zt, 0.040, LY0, LY0 + 0.012, M)
    mb.box((a + 0.04, LY0, zt * 0.50), (b - 0.04, LY0 + 0.012, zt * 0.50 + 0.04), M)
    for z0, z1 in ((Z0 + 0.04, zt * 0.50), (zt * 0.50 + 0.04, zt - 0.04)):      # diagonales pliées dans la tôle
        g, k = (a + b) / 2, (z0 + z1) / 2
        mb.raw([(a + 0.04, LY0 + 0.012, z0), (b - 0.04, LY0 + 0.012, z0), (b - 0.04, LY0 + 0.012, z1), (a + 0.04, LY0 + 0.012, z1), (g, LY0 - 0.004, k)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], [M] * 4)
    mb.box((b - 0.10, LY0 - 0.030, 0.98), (b - 0.03, LY0, 1.12), D)              # serrure en applique et cadenas de renfort
    mb.sweep([(b - 0.13, LY0, 1.30), (b - 0.13, LY0 - 0.04, 1.30), (b - 0.13, LY0 - 0.04, 1.44), (b - 0.13, LY0, 1.44)], 0.007, D, seg=6)
    return dict(leaves=1)


STYLES = [
    ("TwinGlass", st_twin_glass, ["D2"], ["entrance", "wood", "double", "glazed", "wrought"]),
    ("Coffers", st_coffers, ["D1"], ["entrance", "wood", "panelled"]),
    ("Ribbon", st_ribbon, ["D1"], ["entrance", "wood", "carved", "identity"]),
    ("TwoTone", st_two_tone, ["D1"], ["entrance", "wood", "sixties"]),
    ("FanArch", st_fan, ["D1"], ["entrance", "wood", "arched", "transom", "colonial"]),
    ("ServiceWave", st_service_wave, ["D1"], ["service", "metal", "transom"]),
]
