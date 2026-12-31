"""Volets du deuxième relevé (docs/VARIETE_BATIMENTS.md) : six feuilles, projection, roulant de travers, cintré."""
import math

from .garages import rot_about
from .shutters import DARK, HY, LT, louvers

PI = math.pi
W_, PVC = "TN_Shutter_Wood", "TN_Metal_White"


def _pentures(mb, hx, s, zs, L=0.16):
    for z in zs:
        a, b = sorted((hx, hx + s * L))
        mb.rbox((a, HY - 0.006, z), (b, HY, z + 0.03), DARK, r=0.010)
        mb.cyl((hx, HY, z - 0.012), (hx, HY, z + 0.042), 0.009, DARK, seg=8)


def st_six(asm, w, h, state=None):
    """Persienne bleue de six feuilles : trois de chaque côté, qui se replient en accordéon."""
    cad = asm.part("Cadre", collision=None)
    for a, c in (((-0.024, 0.0), (0.004, h)), ((w - 0.004, 0.0), (w + 0.024, h)), ((0.004, h - 0.024), (w - 0.004, h))):
        cad.box((a[0], -0.026, a[1]), (c[0], 0.0, c[1]), W_)
    n, e = 6, w / 6
    r = rot = None
    noms = []
    for i in range(n):
        g = i < 3
        a, b = i * e + 0.003, (i + 1) * e - 0.003
        hx = a if g else b
        mb = asm.part(f"Leaf_{i + 1}", pivot=(hx, HY + LT / 2, 0.0), motion=dict(type="hinge", axis="Z", min=-90 if g else 0, max=0 if g else 90, coupled="fold"))
        louvers(mb, a, b, 0.006, h - 0.028, HY, HY + LT, "L" if g else "R", state == "Damaged" and i == 4, W_)
        for z in (0.16, h - 0.22):                                              # paumelles entre feuilles
            mb.cyl((hx, HY - 0.004, z), (hx, HY - 0.004, z + 0.06), 0.007, DARK, seg=8)
        noms.append((f"Leaf_{i + 1}", hx, g, i if g else n - 1 - i))
    lq = asm.parts[-3]["mb"]
    lq.box((w / 2 + 0.010, HY - 0.012, h * 0.46), (w / 2 + 0.034, HY, h * 0.46 + 0.11), DARK)
    poses = {}
    if state in ("HalfOpen", "Open"):
        from mathutils import Matrix
        t = 50 if state == "HalfOpen" else 84
        A = math.radians(t)
        y = HY + LT / 2
        for nom, hx, g, k in noms:
            s = 1 if g else -1
            bord = 0.0 if g else w
            x_ = bord + s * k * e * math.cos(A)
            y_ = y - (e * math.sin(A) if k == 1 else 0.0)
            poses[nom] = Matrix.Translation((x_ - hx, y_ - y, 0)) @ rot_about((hx, y, 0), "Z", s * t * (1 if k == 1 else -1))
    return dict(leaves=6, projection=0.06), dict(poses=poses)


def st_lift(asm, w, h, state=None):
    """Persienne à projection : la moitié basse se pousse vers la rue et tient sur deux bras de fer."""
    from .shutters import _leaves
    M = "TN_Wood_Green"
    zs = 0.004 + (h - 0.04) * 0.46

    def remplir(mb, a, b, z0, z1, y1, y0, side, damaged):
        s = 0.055
        mb.box((a, y1, z0), (a + s, y0, zs), M)                                 # le vantail garde ses montants, le bas est un panneau à part
        mb.box((b - s, y1, z0), (b, y0, zs), M)
        mb.box((a + s, y1, z0), (b - s, y0, z0 + 0.04), M)
        louvers(mb, a, b, zs, z1, y1, y0, side, damaged, M)
        t = 0 if state in ("HalfOpen", "Open", "Damaged") else {"L": 34, "R": 26}[side]      # jamais poussés pareil
        f = asm.part(f"Flap_{side}", pivot=((a + b) / 2, y1, zs), parent=f"Leaf_{side}", collision=None, motion=dict(type="hinge", axis="X", min=t - 45, max=t))
        with f.at(0, y1, zs, rx=-t):
            louvers(f, a + s + 0.003, b - s - 0.003, z0 + 0.045 - zs, -0.004, 0.0, y0 - y1, side, damaged, M)
            for x in (a + s + 0.05, b - s - 0.05):
                f.cyl((x - 0.03, -0.004, -0.004), (x + 0.03, -0.004, -0.004), 0.007, DARK, seg=8)
        if t:                                                                   # bras à crans, du montant au bas du panneau
            u, L = math.radians(t), (zs - z0) * 0.72
            for x in (a + s + 0.05, b - s - 0.05):
                f.beam((x, y0, z0 + 0.06), (x, y1 - L * math.sin(u), zs - L * math.cos(u)), 0.012, 0.005, DARK)

    poses, drop = _leaves(asm, w, h, state, remplir, M, penture=0.054)
    return dict(leaves=2, projection=0.40), dict(poses=poses, drop=drop)


def st_crooked(asm, w, h, state=None):
    """Volet roulant blanc coincé de travers : une coulisse arrachée, lames du bas déboîtées."""
    b = asm.part("Box")
    b.box((-0.03, -0.14, h), (w + 0.03, 0.05, h + 0.19), PVC)
    b.box((-0.034, -0.144, h + 0.182), (w + 0.034, 0.05, h + 0.194), PVC)
    b.box((0.0, -0.02, 0.0), (0.032, 0.012, h), PVC)
    with b.at(w - 0.016, 0, h, ry=-2.6):                                        # la coulisse de droite pend
        b.box((-0.016, -0.026, -h * 0.80), (0.016, 0.006, 0.0), PVC)
    c = asm.part("Curtain", pivot=(0, 0, h), motion=dict(type="scale", axis="Z", min=0.3, max=1.0), collision=None)
    p, z = 0.048, h - 0.002
    n = int(h * 0.62 / p)
    for i in range(n):
        t = i / n
        dz = 0.105 * t ** 1.4                                                    # le côté droit descend plus que le gauche
        x0, x1 = 0.034, w - 0.036
        if i >= n - 3:
            x0 += 0.010 * (i - n + 4)
        A, B = z - i * p, z - i * p - dz
        y = -0.004 - (0.016 * (i - n + 4) if i >= n - 3 else 0.0)
        prof = ((0.0, -p + 0.004), (-0.009, -p * 0.62), (-0.009, -p * 0.32), (0.0, 0.0))
        c.grid([[(x0, y + u, A + v), (x1, y + u, B + v)] for u, v in prof], PVC, thick=0.004, lod_max=1)
    c.grid([[(0.034, -0.008, z - n * p), (w - 0.036, -0.008, z - n * p - 0.105)], [(0.034, -0.008, z), (w - 0.036, -0.008, z)]], PVC, thick=0.008, lod_min=2)
    c.beam((0.066, -0.052, z - n * p - 0.012), (w - 0.036, -0.052, z - n * p - 0.115), 0.036, 0.014, "TN_Metal_Galva")
    s = asm.part("Strap", collision=None)
    s.box((w - 0.09, -0.012, h * 0.10), (w - 0.072, -0.010, h * 0.34), "TN_Fabric_Beige")
    return dict(projection=0.14, box_height=0.2), {}


def st_curved(asm, w, h, state=None):
    """Volets pleins à cadre sous un arc surbaissé : la traverse haute suit la courbe."""
    M, f = "TN_Wood_Brown", min(0.24, w * 0.18)
    R = (w * w / 4 + f * f) / (2 * f)
    haut = lambda x: h - R + math.sqrt(max(0.0, R * R - (x - w / 2) ** 2))
    N = 12
    A = [(w * i / N, haut(w * i / N)) for i in range(N + 1)]
    asm.part("Infill", collision=None).slab(A + [(w, h), (w / 2, h + 0.001), (0, h)], -0.002, 0.22, "TN_WallPaint")
    tr = asm.part("Trim", collision=None)
    k = (R + 0.07) / R
    c = h - R
    ext = [(w / 2 + (x - w / 2) * k, c + (z - c) * k) for x, z in A]
    tr.grid([[(x, -0.03, z) for x, z in A], [(x, -0.03, z) for x, z in ext]], "TN_Plaster_Trim", thick=0.03)      # une seule moulure continue
    m, y1, y0 = w / 2, HY, HY + LT
    poses = {}
    for side, a, b, hx, s in (("L", 0.006, m - 0.002, 0.0, 1), ("R", m + 0.002, w - 0.006, w, -1)):
        mb = asm.part(f"Leaf_{side}", pivot=(hx, HY, 0.0), motion=dict(type="hinge", axis="Z", min=-175 if s > 0 else 0, max=0 if s > 0 else 175))
        q = 0.085
        bord = lambda x: haut(x) - 0.008
        X = [a + q + (b - a - 2 * q) * i / 5 for i in range(6)]
        for u, v in ((a, a + q), (b - q, b)):
            mb.slab([(u, 0.006), (v, 0.006), (v, bord(v)), (u, bord(u))], y1, y0, M)
        for z, e in ((0.006, 0.11), (h * 0.43, 0.09)):
            mb.box((a + q, y1, z), (b - q, y0, z + e), M)
        mb.grid([[(x, y1, bord(x) - 0.10) for x in X], [(x, y1, bord(x)) for x in X]], M, thick=LT)      # en bande : pas d'arêtes en éventail où la peinture sauterait
        mb.grid([[(x, y1 + 0.012, 0.10) for x in X], [(x, y1 + 0.012, bord(x) - 0.06) for x in X]], M, thick=0.014)
        g, d = a + q + 0.035, b - q - 0.035                                     # tables en relief dans les deux panneaux
        for zz in ((0.15, h * 0.43 - 0.035), (h * 0.43 + 0.125, None)):
            if zz[1] is None:
                Y = [g + (d - g) * i / 5 for i in range(6)]
                mb.grid([[(x, y1 + 0.003, zz[0]) for x in Y], [(x, y1 + 0.003, bord(x) - 0.135) for x in Y]], M, thick=0.010)
            else:
                mb.box((g, y1 + 0.003, zz[0]), (d, y1 + 0.013, zz[1]), M)
        _pentures(mb, hx, s, (0.22, h * 0.70), L=(b - a) * 0.5)
        if state in ("HalfOpen", "Open"):
            poses[f"Leaf_{side}"] = rot_about((hx, HY, 0), "Z", -s * (90 if state == "HalfOpen" else 172))
    return dict(leaves=2, projection=0.06, overhang_top=0.07), dict(poses=poses)


VOLETS = [
    ("SixLeaf", st_six, ["WL", "PF"], ["shutter", "louvered", "folding", "wood", "identity"]),
    ("LiftFlap", st_lift, ["WM", "WT"], ["shutter", "louvered", "flap", "wood", "identity"]),
    ("RollerCrooked", st_crooked, ["WM", "PF"], ["shutter", "roller", "broken", "cheap"]),
    ("Curved", st_curved, ["WM"], ["shutter", "panelled", "arched", "wood"]),
]
