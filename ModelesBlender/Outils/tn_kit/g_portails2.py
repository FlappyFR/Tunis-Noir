"""Portails du deuxième relevé (docs/VARIETE_BATIMENTS.md) : dessus bombé, portillon plein cintré, losanges allongés sur tôle claire."""
import math

from .aides import cercle, fer, volute
from .garages import rot_about
from .g_garde import _gonds

PI = math.pi
D = "TN_Metal_Dark"


def _bombe(leaves, mat, decor, fleche=0.24, plein=0.62):
    """Vantaux dont la traverse haute suit une courbe ; decor(mb, a, b, z0, haut) remplit le dessus."""
    def fn(asm, w, h, state=None):
        _gonds(asm, (0.0, w) if leaves == 2 else (0.0,), (0.3, h - 0.62))
        m = w / 2
        haut = lambda x: h - 0.02 - fleche + fleche * math.sin(PI * min(1.0, max(0.0, x / w))) ** 0.8
        noms = [("Leaf_L", 0.01, m - 0.005, 0.0, 1), ("Leaf_R", m + 0.005, w - 0.01, w, -1)] if leaves == 2 else [("Leaf", 0.01, w - 0.01, 0.0, 1)]
        for nom, a, b, hx, s in noms:
            lf = asm.part(nom, pivot=(hx, 0.0, 0.05), motion=dict(type="hinge", axis="Z", min=0 if s > 0 else -100, max=100 if s > 0 else 0))
            c, n = 0.05, 12
            for u, v in ((a, a + c), (b - c, b)):
                lf.slab([(u, 0.05), (v, 0.05), (v, haut(v)), (u, haut(u))], -0.02, 0.02, mat)
            X = [a + c + (b - a - 2 * c) * i / n for i in range(n + 1)]
            lf.grid([[(x, -0.02, haut(x) - c) for x in X], [(x, -0.02, haut(x)) for x in X]], mat, thick=0.04)
            for z in (0.05, plein):
                lf.box((a + c, -0.018, z), (b - c, 0.018, z + 0.045), mat)
            lf.box((a + c, -0.004, 0.095), (b - c, 0.004, plein), mat)
            decor(lf, a + c, b - c, plein + 0.045, lambda x: haut(x) - c, mat, 0.095, plein)
            for z in (0.3, h - 0.62):
                lf.cyl((hx, 0.0, z), (hx, 0.0, z + 0.1), 0.016, mat, seg=8)
        x = m + 0.06 if leaves == 2 else w - 0.08
        lk = asm.part("Lock", pivot=(x, -0.02, 1.0), parent=noms[-1][0], collision=None)
        lk.rbox((x - 0.05, -0.05, 0.94), (x + 0.05, -0.02, 1.08), D, r=0.01, seg=1)
        lk.rod((x, -0.072, 1.02), (x - 0.12, -0.072, 1.02), 0.016, 0.016, D, step=0.5)
        lk.cyl((x, -0.05, 1.02), (x, -0.066, 1.02), 0.009, D, seg=8)
        t = {"HalfOpen": 45, "Open": 95}.get(state)
        poses, boxes = {}, [((0.0, -0.04, 0.0), (w, 0.04, h))]
        if t:
            boxes = []
            for nom, a, b, hx, s in noms:
                poses[nom] = rot_about((hx, 0, 0), "Z", s * t)
                ex, ey = hx + s * (b - a) * math.cos(math.radians(t)), (b - a) * math.sin(math.radians(t))
                boxes.append(((min(hx, ex) - 0.04, -0.03, 0.0), (max(hx, ex) + 0.04, ey + 0.03, h)))
        return dict(leaves=leaves, opens="toward +Y (property side)"), dict(poses=poses, collision_boxes=boxes)
    return fn


def _volutes_bleues(mb, a, b, z0, haut, mat, p0, p1):
    """Tôle découpée : quatre volutes autour d'un losange, barreaux courts sous la courbe ; table en relief en bas."""
    cx, L = (a + b) / 2, b - a
    zs = min(haut(a), haut(b)) - 0.06
    zs = z0 + (zs - z0) * 0.80
    mb.box((a, -0.012, zs), (b, 0.012, zs + 0.022), mat)
    cz, r = (z0 + zs) / 2, min(L / 4, (zs - z0) / 4) * 0.94
    for s in (-1, 1):
        for t in (-1, 1):
            fer(mb, volute(cx + s * L * 0.25, cz + t * r * 1.03, r, s * t, 1.7, 90 * t, 48), 0.024, mat, y=0.0, d=0.010, fin=0.35)
        mb.beam((cx + s * L * 0.25 + s * r, 0, cz), (b if s > 0 else a, 0, cz), 0.018, 0.012, mat)
        mb.beam((cx + s * (L * 0.25 - r), 0, cz), (cx + s * 0.06, 0, cz), 0.018, 0.012, mat)
    mb.slab([(cx - 0.075, cz), (cx, cz - 0.13), (cx + 0.075, cz), (cx, cz + 0.13)], -0.010, 0.010, mat)
    for s in (-1, 1):
        mb.beam((cx, 0, cz + s * 0.12), (cx, 0, z0 if s < 0 else zs), 0.016, 0.012, mat)
    n = max(4, round(L / 0.13))
    for i in range(1, n):
        x = a + L * i / n
        mb.beam((x, 0, zs + 0.02), (x, 0, haut(x) + 0.01), 0.016, 0.012, mat)
    e = 0.024
    for q in (0.07, 0.15):
        u, v, z, k = a + q, b - q, p0 + q * 0.8, p1 - q * 0.8
        for g, d in (((u, z), (v, z + e)), ((u, k - e), (v, k)), ((u, z + e), (u + e, k - e)), ((v - e, z + e), (v, k - e))):
            mb.box((g[0], -0.012, g[1]), (d[0], -0.004, d[1]), mat)


def _feuille(mb, a, b, z0, haut, y, e, mat):
    """Tôle d'une seule pièce sous la courbe. Des sommets à l'intérieur : sinon tout est « bord » pour l'usure et la tôle rouille en entier."""
    X = [a, a + 0.05] + [a + 0.05 + (b - a - 0.10) * i / 6 for i in range(1, 6)] + [b - 0.05, b]
    mb.grid([[(x, y, z0) for x in X], [(x, y, z0 + 0.05) for x in X]] + [[(x, y, z0 + 0.05 + (haut(x) - z0 - 0.10) * k) for x in X] for k in (0.5, 1.0)] + [[(x, y, haut(x) + 0.004) for x in X]], mat, thick=e, entier=True)


def _losanges(mb, a, b, z0, haut, mat, p0, p1):
    """Tôle claire derrière des losanges allongés de fer noir."""
    N = 10
    X = [a + (b - a) * i / N for i in range(N + 1)]
    _feuille(mb, a, b, z0, haut, 0.008, 0.004, "TN_Metal_White")
    n = max(2, round((b - a) / 0.24))
    g = (b - a) / n
    for i in range(n):
        x = a + (i + 0.5) * g
        z1 = min(haut(x - g / 2), haut(x + g / 2)) - 0.01
        c = (z0 + z1) / 2
        fer(mb, [(x, z0), (x + g / 2, c), (x, z1), (x - g / 2, c), (x, z0)], 0.016, mat, y=-0.004, d=0.012)
        fer(mb, cercle(x, c, g * 0.20, 14), 0.014, mat, y=-0.004, d=0.012)
        mb.beam((x, -0.004, z1), (x, -0.004, haut(x) + 0.01), 0.014, 0.012, mat)
    for i in range(1, n):
        mb.beam((a + i * g, -0.012, z0), (a + i * g, -0.012, haut(a + i * g) + 0.01), 0.014, 0.010, mat)


def _tole(mb, a, b, z0, haut, mat, p0, p1):
    """Portillon plein : tôle pliée en deux tables, trou de boîte aux lettres."""
    N = 10
    X = [a + (b - a) * i / N for i in range(N + 1)]
    _feuille(mb, a, b, z0, haut, -0.004, 0.008, mat)
    q, e = 0.09, 0.020
    Y = [a + q + (b - a - 2 * q) * i / 8 for i in range(9)]
    fer(mb, [(a + q, z0 + q), (b - q, z0 + q)] + [(x, haut(x) - q) for x in Y[::-1]] + [(a + q, z0 + q)], e, mat, y=-0.009, d=0.010)
    fer(mb, [(a + q, p0 + q), (b - q, p0 + q), (b - q, p1 - q), (a + q, p1 - q), (a + q, p0 + q)], e, mat, y=-0.009, d=0.010)
    c = (a + b) / 2
    mb.rbox((c - 0.13, -0.014, z0 + 0.20), (c + 0.13, -0.004, z0 + 0.27), "TN_Metal_Brass", r=0.008)
    mb.box((c - 0.105, -0.016, z0 + 0.225), (c + 0.105, -0.0135, z0 + 0.248), D)


PORTAILS = [
    ("DoubleArchedScroll", _bombe(2, "TN_Metal_Painted", _volutes_bleues), ["GD300x200"], ["gate", "double", "car", "arched", "wrought", "identity"]),
    ("DoubleDiamond", _bombe(2, "TN_Metal_Black", _losanges, 0.16, 0.50), ["GD300x200"], ["gate", "double", "car", "sheet", "privacy"]),
    ("PedestrianArched", _bombe(1, "TN_Metal_Green", _tole, 0.20, 0.70), ["GP100x200"], ["gate", "pedestrian", "portillon", "sheet", "privacy"]),
]
