"""Grilles de protection (fer) pour fenêtres et portes.

Pivot = coin bas-gauche de l'OUVERTURE sur la face extérieure (même ancre que les inserts).
- Grilles de fenêtre : posées DEVANT la façade (y < 0), cadre à 9 cm autour de l'ouverture
  pour passer à côté de l'appui (livré avec la fenêtre) et des encadrements.
- Grilles de porte : vantail dans le tableau, devant la porte (y entre 0 et 0.045).
"""
import math
from .core import MB, OPENINGS, arc_points, rim_lock

M = "TN_Metal_Dark"
YG = -0.065          # plan des barreaux des grilles de fenêtre
MARGIN = 0.09
ROD = 0.014


def _frame(mb, x0, z0, x1, z1, y=YG, fw=0.03, fd=0.012):
    for a, b in (((x0, z0), (x1, z0 + fw)), ((x0, z1 - fw), (x1, z1)),
                 ((x0, z0 + fw), (x0 + fw, z1 - fw)), ((x1 - fw, z0 + fw), (x1, z1 - fw))):
        mb.box((a[0], y - fd / 2, a[1]), (b[0], y + fd / 2, b[1]), M)


def _tabs(mb, pts, y=YG):
    """Pattes de scellement du cadre vers le mur."""
    for x, z in pts:
        mb.box((x - 0.015, y + 0.006, z - 0.02), (x + 0.015, 0.0, z + 0.02), M)


def _clip(p, d, x0, z0, x1, z1):
    """Segment de la droite p + t d à l'intérieur du rectangle (Liang-Barsky)."""
    t0, t1 = -1e9, 1e9
    for pc, dc, lo, hi in ((p[0], d[0], x0, x1), (p[1], d[1], z0, z1)):
        if abs(dc) < 1e-9:
            if pc < lo or pc > hi:
                return None
            continue
        a, b = (lo - pc) / dc, (hi - pc) / dc
        t0, t1 = max(t0, min(a, b)), min(t1, max(a, b))
    if t1 - t0 < 1e-3:
        return None
    return (p[0] + d[0] * t0, p[1] + d[1] * t0), (p[0] + d[0] * t1, p[1] + d[1] * t1)


def _box_extent(w, h):
    return -MARGIN, -0.1, w + MARGIN, h + MARGIN


def window_flat(S, I, w, h):
    mb = S
    x0, z0, x1, z1 = _box_extent(w, h)
    _frame(mb, x0, z0, x1, z1)
    n = max(3, round((x1 - x0) / 0.12))
    for i in range(1, n):
        x = x0 + i * (x1 - x0) / n
        I.rod((x, YG, z0 + 0.03), (x, YG, z1 - 0.03), ROD, ROD, M)
    for z in (z0 + (z1 - z0) / 3, z0 + 2 * (z1 - z0) / 3):
        mb.box((x0 + 0.03, YG - 0.018, z - 0.015), (x1 - 0.03, YG - ROD / 2, z + 0.015), M)
    _tabs(mb, [(x0 + 0.015, z0 + 0.1), (x1 - 0.015, z0 + 0.1), (x0 + 0.015, z1 - 0.1), (x1 - 0.015, z1 - 0.1)])
    return dict(projection=0.08)


def window_curved(S, I, w, h):
    mb = S
    """Grille bombée (galbée) : le bas des barreaux s'avance pour poser des pots / du linge."""
    x0, z0, x1, z1 = _box_extent(w, h)
    bulge = 0.28
    prof = [(-0.05, z1), (-0.05, h * 0.62), (-0.09, h * 0.47), (-0.17, h * 0.3),
            (-0.25, h * 0.14), (-bulge, 0.02), (-bulge, -0.04), (-0.05, -0.1)]
    n = max(3, round((x1 - x0) / 0.12))
    from .aides import _lisse
    t = [sum(math.dist(prof[k], prof[k + 1]) for k in range(i)) for i in range(7)]
    N = 26
    ventre = [prof[0]] + [tuple(_lisse(t, [q[c] for q in prof[:7]], t[1] + (t[-1] - t[1]) * i / N) for c in (0, 1)) for i in range(N + 1)] + [prof[-1]]
    for i in range(n + 1):
        x = x0 + i * (x1 - x0) / n
        with I.at(x, 0, 0, rz=90):                           # un seul fer cintré à la forge : un vrai ventre rond, sans coude
            I.ruban(ventre, ROD, M, d=ROD, bouts=False, fin=0.6)
    for k in (0, 2, 4, 5):                                   # lisses horizontales
        y, z = prof[k]
        mb.box((x0, y - 0.012, z - 0.015), (x1, y + 0.012, z + 0.015), M)
        for i in range(n + 1 if k else 0):                        # cordon de soudure noyé sous les couches de peinture, au-dessus de chaque croisement
            x = x0 + i * (x1 - x0) / n
            t = 0.5 * ROD + 0.0045
            c, d = 0.5 * ROD + 0.0005, z + 0.015
            mb.raw([(x - t, y - 0.0115, d), (x + t, y - 0.0115, d), (x + t, y + 0.0115, d), (x - t, y + 0.0115, d), (x - c, y - c, d + 0.008), (x + c, y - c, d + 0.008), (x + c, y + c, d + 0.008), (x - c, y + c, d + 0.008)],
                   [(0, 1, 5, 4), (1, 2, 6, 5), (3, 0, 4, 7)], [M] * 3)
    mb.box((x0, -bulge, -0.06), (x1, -0.05, -0.04), M)        # tablette (fond)
    for x in (x0, x1):                                       # écharpes latérales (raidisseurs)
        mb.beam((x, -bulge, 0.02), (x, -0.05, h * 0.47), 0.012, 0.03, M)
    _tabs(mb, [(x0, z1 - 0.1), (x1, z1 - 0.1), (x0, -0.08), (x1, -0.08)], y=-0.05)
    return dict(projection=bulge + 0.02)


def window_diamond(S, I, w, h):
    mb = S
    """Losanges en fer plat (motif très courant), dans un cadre."""
    x0, z0, x1, z1 = _box_extent(w, h)
    _frame(mb, x0, z0, x1, z1)
    s = 0.22
    ix0, iz0, ix1, iz1 = x0 + 0.03, z0 + 0.03, x1 - 0.03, z1 - 0.03
    cx = (ix0 + ix1) / 2
    k = math.ceil((ix1 - ix0 + iz1 - iz0) / s) + 1
    for d in ((1, 1), (1, -1)):
        for i in range(-k, k + 1):
            p = (cx + i * s, iz0)
            seg = _clip(p, d, ix0, iz0, ix1, iz1)
            if seg:
                (ax, az), (bx, bz) = seg
                I.rod((ax, YG, az), (bx, YG, bz), 0.025, 0.008, M)
    _tabs(mb, [(x0 + 0.015, z0 + 0.1), (x1 - 0.015, z0 + 0.1), (x0 + 0.015, z1 - 0.1), (x1 - 0.015, z1 - 0.1)])
    return dict(projection=0.08)


def window_scrolls(S, I, w, h):
    mb = S
    """Fer forgé : barreaux + volutes en C dans deux registres."""
    x0, z0, x1, z1 = _box_extent(w, h)
    _frame(mb, x0, z0, x1, z1)
    n = max(4, round((x1 - x0) / 0.16))
    xs = [x0 + i * (x1 - x0) / n for i in range(n + 1)]
    for x in xs[1:-1]:
        I.rod((x, YG, z0 + 0.03), (x, YG, z1 - 0.03), ROD, ROD, M)
    zc = z0 + (z1 - z0) * 0.78                              # registre haut : volutes
    for z in (zc - 0.09, zc + 0.09, z0 + (z1 - z0) * 0.3):
        mb.box((x0 + 0.03, YG - 0.01, z - 0.012), (x1 - 0.03, YG + 0.01, z + 0.012), M)
    for a, b in zip(xs, xs[1:]):
        r = min((b - a) / 2 - 0.02, 0.06)
        c = (a + b) / 2
        for side, (s0, s1) in ((-1, (90, 270)), (1, (-90, 90))):   # paire de C dos à dos
            pts = arc_points(c + side * 0.012, zc, r, s0, s1, 4)
            I.polyline([(x, YG, z) for x, z in pts], 0.01, M)
    _tabs(mb, [(x0 + 0.015, z0 + 0.1), (x1 - 0.015, z0 + 0.1), (x0 + 0.015, z1 - 0.1), (x1 - 0.015, z1 - 0.1)])
    return dict(projection=0.08)


def door_grille(asm, w, h, leaves=1, state=None):
    """Porte-grille de sécurité, dans le tableau devant la porte (y 0 à 0.045), ouvrant vers
    l'EXTÉRIEUR (-Y). Pièces : Frame (dormant), Leaf_L / Leaf_R (cadre + tôle basse, sur gonds),
    Bars_L / Bars_R (barreaux subdivisés, enfants de leur vantail), Lock (serrure, enfant du vantail)."""
    y0, y1 = 0.004, 0.04
    yc = (y0 + y1) / 2
    fw = 0.04
    fb = [((0.0, y0, 0.02), (0.03, y1, h)), ((w - 0.03, y0, 0.02), (w, y1, h)),
          ((0.03, y0, h - 0.03), (w - 0.03, y1, h))]
    fr = asm.part("Frame", collision=None)
    for a, b in fb:
        fr.box(a, b, M)
    edges = [0.03, w - 0.03] if leaves == 1 else [0.03, w / 2, w - 0.03]
    poses = {}
    for k, (a, b) in enumerate(zip(edges, edges[1:])):
        a, b = a + 0.005, b - 0.005
        side = "L" if k == 0 else "R"
        hx = a if side == "L" else b
        mo = dict(type="hinge", axis="Z", min=-170, max=0) if side == "L" else \
            dict(type="hinge", axis="Z", min=0, max=170)
        lf = asm.part(f"Leaf_{side}", pivot=(hx, y0 - 0.01, 0.03), motion=mo)
        zt = h - 0.035
        lf.box((a, y0, 0.03), (b, y1, 0.03 + fw), M)
        lf.box((a, y0, zt - fw), (b, y1, zt), M)
        lf.box((a, y0, 0.03), (a + fw, y1, zt), M)
        lf.box((b - fw, y0, 0.03), (b, y1, zt), M)
        lf.box((a + fw, y0, 1.0), (b - fw, y1, 1.04), M)                                 # traverse
        lf.box((a + fw, yc - 0.004, 0.03 + fw), (b - fw, yc + 0.004, 0.45), "TN_Metal_Painted")  # tôle
        for z in (0.35, h - 0.4):                                                        # paumelles
            lf.cyl((hx, y0 - 0.01, z), (hx, y0 - 0.01, z + 0.12), 0.012, M, seg=8)
        bars = asm.part(f"Bars_{side}", pivot=(a + fw, yc, 0.45), parent=f"Leaf_{side}", collision=None)
        n = max(3, round((b - a - 2 * fw) / 0.11))
        for i in range(1, n):
            x = a + fw + i * (b - a - 2 * fw) / n
            for z0, z1 in ((0.45, 1.0), (1.04, zt - fw)):
                bars.rod((x, yc, z0), (x, yc, z1), ROD, ROD, M)
        if state == "Open":
            poses[f"Leaf_{side}"] = _rot((hx, y0 - 0.01, 0), (mo["min"] + mo["max"]) * 0.95)
    lx = edges[1] - 0.06 if leaves == 1 else w / 2 + 0.06
    lk = asm.part("Lock", pivot=(lx, y0, 0.95), parent="Leaf_L" if leaves == 1 else "Leaf_R", collision=None)
    rim_lock(lk, lx - 0.05, lx + 0.05, 0.95, 1.12, y0, -0.03, M)                          # serrure en applique
    return dict(projection=0.03, leaves=leaves, opens="outward (-Y)"), dict(poses=poses)


def _rot(p, deg):
    from mathutils import Matrix, Vector
    import math as _m
    p = Vector(p)
    return Matrix.Translation(p) @ Matrix.Rotation(_m.radians(deg), 4, "Z") @ Matrix.Translation(-p)


WINDOW_STYLES = [
    ("Window_Flat", window_flat, ["WN", "WM", "WL"], ["window", "bars", "security", "typical"]),
    ("Window_Curved", window_curved, ["WN", "WM"], ["window", "bombee", "curved", "security", "typical"]),
    ("Window_Diamond", window_diamond, ["WM", "WL"], ["window", "diamond", "losange", "security"]),
    ("Window_Scrolls", window_scrolls, ["WM"], ["window", "wrought", "scrolls", "decorative"]),
]


def build(kit):
    from .assembly import Assembly, add_assembly, add_parties
    for style, fn, oids, tags in WINDOW_STYLES:
        for oid in oids:
            o = OPENINGS[oid]
            S, I = MB(), MB()
            extra = fn(S, I, o["w"], o["h"]) or {}
            meta = dict(style=style, opening=oid, w=o["w"], h=o["h"], placement="opening_anchor")
            meta.update(extra)
            base = ["grille"] + tags + [f"opening_{oid}"]
            add_parties(kit, "Grilles", f"{style}_{oid}", S, I, "Bars", tags=base, meta=meta)
    for oid, leaves in (("D1", 1), ("D2", 2)):
        o = OPENINGS[oid]
        name = f"Door_{'Single' if leaves == 1 else 'Double'}_{oid}"
        tags = ["grille", "door", "security", "gate", f"opening_{oid}"]
        asm = Assembly()
        extra, _ = door_grille(asm, o["w"], o["h"], leaves)
        meta = dict(style="Door", opening=oid, w=o["w"], h=o["h"], placement="opening_anchor", **extra)
        add_assembly(kit, "Grilles", name, asm, tags=tags, meta=meta)
