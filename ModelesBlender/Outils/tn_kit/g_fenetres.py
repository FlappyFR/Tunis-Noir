"""Nouvelles fenêtres, volets et grilles relevés sur les photos de La Goulette."""
import math

from . import windows
from .aides import cercle, fer, volute
from .core import MB, T, arc_points
from .garages import build_family
from .doors import panneau
from .g_portes import _fleur, _treillis, _volutes
from .neuf import arc, bandeau_arc
from .windows import FY0, FY1, add_frame, add_glass, add_handle, add_sash, add_sill, add_threshold, casement

PI = math.pi
D = "TN_Metal_Dark"
YB = 0.02                                   # plan des barreaux dans le tableau


def _coulissant(asm, w, h, n, mat, z0=0.0):
    """Coulissant à n vantaux dans la teinte voulue (l'aluminium brun des années 80)."""
    fw = 0.055
    add_frame(asm, w, h, fw, mat, bottom=z0 >= 0)
    ov = 0.05
    pw = (w - 2 * fw + (n - 1) * ov) / n
    for i in range(n):
        x0 = fw + i * (pw - ov)
        y0, y1 = ((0.075, 0.098) if i % 2 == 0 else (0.102, 0.125))
        nom = f"Sash_{'LMR'[i] if n == 3 else 'LR'[i]}"
        add_sash(asm, nom, x0, z0 + fw, x0 + pw, h - fw, y0, y1, 0.045, pivot=(x0, y0, z0 + fw), mat=mat,
                 motion=dict(type="slide", axis="X", min=round(fw - x0, 3), max=round(w - fw - x0 - pw, 3)))
        if i % 2 == 1:
            add_handle(asm, nom, x0 + 0.03, z0 + (h - z0) / 2, y1)


def _petits_bois(asm, nom, x0, z0, x1, z1, nx, nz, mat, y0=0.088, y1=0.112, l=0.022):
    """Petits bois posés sur une seule grande vitre (une vitre au lieu de douze : plus léger, même casse)."""
    mb = next(p["mb"] for p in asm.parts if p["name"] == nom)
    for p in asm.parts:
        if p["glass"] and p["parent"] == nom:
            p["carreaux"] = (nx, nz)
    P = lambda c, e: [(c - l / 2, y1 - e), (c - l / 2, y0 + 0.010 + e), (c - l * 0.22, y0 + e), (c + l * 0.22, y0 + e), (c + l / 2, y0 + 0.010 + e), (c + l / 2, y1 - e)]      # petit bois mouluré : deux pentes de mastic, un nez étroit
    for i in range(1, nx):
        x = x0 + (x1 - x0) * i / nx
        mb.prism(P(x, 0.0), z0, z1, mat, plane="XY") if mb.lod == 0 else mb.box((x - l / 2, y0, z0), (x + l / 2, y1, z1), mat)
    for k in range(1, nz):
        z = z0 + (z1 - z0) * k / nz
        mb.prism([(b, a) for a, b in P(z, 0.001)], x0, x1, mat, plane="YZ") if mb.lod == 0 else mb.box((x0, y0 + 0.001, z - l / 2), (x1, y1 - 0.001, z + l / 2), mat)
    if mb.lod == 0:                                                       # mastic en pente autour de la vitre, jet d'eau arrondi sur la traverse du bas
        e, ya, yb = 0.011, y0 - 0.002, (y0 + y1) / 2 - 0.004
        R0 = [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
        R1 = [(x0 + e, z0 + e), (x1 - e, z0 + e), (x1 - e, z1 - e), (x0 + e, z1 - e)]
        mb.raw([(x, ya, z) for x, z in R0] + [(x, yb, z) for x, z in R1], [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)], [mat] * 4)
        q = [PI / 2 * i / 4 for i in range(5)]
        yj = y0 - 0.008
        mb.prism([(yj, z0 - 0.042), (yj - 0.026, z0 - 0.042)] + [(yj - 0.026 * math.cos(a), z0 - 0.034 + 0.026 * math.sin(a)) for a in q], x0 - 0.036, x1 + 0.036, mat, plane="YZ")


def _haute(asm, w, h, mat, nz=4, imposte=True):
    """Fenêtre haute à petits carreaux des maisons italiennes, imposte fixe."""
    fw, sfw = 0.055, 0.05
    add_sill(asm, w, "TN_Marble_White")
    fr = add_frame(asm, w, h, fw, mat)
    zt = h - 0.45 if imposte else h - fw
    if imposte:
        fr.box((fw, FY0, zt), (w - fw, FY1, zt + 0.06), mat)
        add_glass(asm, "Glass_T", fw, zt + 0.06, w - fw, h - fw, 0.10, "Frame")
        asm.parts[-1]["carreaux"] = (4, 1)
        for i in (1, 2, 3):
            x = fw + (w - 2 * fw) * i / 4
            fr.box((x - 0.011, 0.088, zt + 0.06), (x + 0.011, 0.112, h - fw), mat)
    for hx in (fw, w - fw):                                               # paumelles, côté pièce
        for z in (fw + 0.12, zt - 0.2):
            fr.cyl((hx, 0.125, z), (hx, 0.125, z + 0.08), 0.0065, "TN_Metal_Brass", seg=8)
    m = w / 2
    for nom, a, b, piv, mo in (("Sash_L", fw, m, fw, (0, 95)), ("Sash_R", m, w - fw, w - fw, (-95, 0))):
        add_sash(asm, nom, a, fw, b, zt, 0.08, 0.12, sfw, pivot=(piv, 0.12, fw), motion=dict(type="hinge", axis="Z", min=mo[0], max=mo[1]), mat=mat)
        _petits_bois(asm, nom, a + sfw, fw + sfw, b - sfw, zt - sfw, 1 if (b - a) < 0.5 else 2, nz, mat)
    add_handle(asm, "Sash_R", m + 0.035, h * 0.45, 0.12, mat="TN_Metal_Brass")


def st_tall_blue(asm, w, h):
    _haute(asm, w, h, "TN_Wood_Sky")


def st_tall_white(asm, w, h):
    _haute(asm, w, h, "TN_Wood_White", nz=5, imposte=h > 1.6)


def st_wood_green(asm, w, h):
    casement(asm, w, h, 1 if w < 1 else 2, mat="TN_Wood_Green", fw=0.055, sfw=0.055)


def st_wood_blue(asm, w, h):
    casement(asm, w, h, 1 if w < 1 else 2, mat="TN_Wood_Sky", fw=0.055, sfw=0.055)
    for p in [p for p in asm.parts if p["name"].startswith("Sash")]:
        (x0, _, z0), (x1, _, z1) = p["mb"].bounds()
        _petits_bois(asm, p["name"], x0 + 0.055, z0 + 0.055, x1 - 0.055, z1 - 0.055, 1, 3, "TN_Wood_Sky")


def st_low_barred(asm, w, h):
    """Lucarne barreaudée sous plafond (caves, réserves, cages d'escalier)."""
    add_sill(asm, w, "TN_Concrete")
    add_frame(asm, w, h, 0.04, "TN_Metal_Grey")
    add_sash(asm, "Sash_T1", 0.04, 0.04, w - 0.04, h - 0.04, 0.08, 0.12, 0.035, pivot=(0.04, 0.12, 0.04), motion=dict(type="hinge", axis="X", min=0, max=30), mat="TN_Metal_Grey")
    b = asm.part("Bars")
    n = round(w / 0.12)
    for i in range(1, n):
        b.rod((i * w / n, YB, 0), (i * w / n, YB, h), 0.016, 0.016, D)
    b.box((0, YB - 0.008, h / 2 - 0.012), (w, YB + 0.012, h / 2 + 0.012), D)


def _segment(asm, w, h, mat="TN_Alu_Frame"):
    f = w * 0.18
    casement(asm, w, h, 1 if w < 1 else 2, mat=mat)
    inf = asm.part("Infill", collision=None)
    a = arc("Segment", w / 2, h - f, w, 12)
    inf.slab([(0, h)] + a + [(w, h)], -0.001, FY0 - 0.002, "TN_WallPaint")
    bandeau_arc(asm.part("Trim", collision=None), w / 2, h - f, w, "Segment", 0.10, -0.035, 0.0, "TN_Plaster_Trim", n=12)
    return f


def st_segment_barred(asm, w, h):
    """Fenêtre en arc surbaissé à barreaux droits."""
    f = _segment(asm, w, h, "TN_Wood_White")
    b = asm.part("Bars")
    n = max(4, round(w / 0.13))
    a = arc("Segment", w / 2, h - f, w, 24)
    for i in range(1, n):
        x = i * w / n
        z = max(q[1] for q in a if abs(q[0] - x) < w / 18)
        b.rod((x, YB, 0), (x, YB, z - 0.005), 0.016, 0.016, D)
    for z in (0.15, (h - f) * 0.55, h - f - 0.03):
        b.box((0, YB - 0.01, z), (w, YB + 0.012, z + 0.025), D)
    return dict(overhang_x=0.10, overhang_top=0.10)


def st_onion(asm, w, h):
    """Baie en accolade des façades néo-mauresques."""
    zi = h - w * 0.52
    casement(asm, w, h, 2, mat="TN_Wood_Sky")
    H, D1, D2 = w * 0.52, ((1.0, 0.0), (1.0, 0.36), (0.84, 0.60), (0.52, 0.72)), ((0.52, 0.72), (0.27, 0.81), (0.07, 0.86), (0.0, 1.0))      # ventre rond, puis pointe qui se creuse
    bez = lambda q, t: tuple(sum(c * p[k] for c, p in zip(((1 - t) ** 3, 3 * t * (1 - t) ** 2, 3 * t * t * (1 - t), t ** 3), q)) for k in (0, 1))
    g = [bez(D1, i / 8) for i in range(8)] + [bez(D2, i / 6) for i in range(7)]
    a = [(w / 2 * (1 - 0.985 * x), zi + H * z) for x, z in g]
    a += [(w - x, z) for x, z in reversed(a[:-1])]
    inf = asm.part("Infill", collision=None)
    inf.slab([(0, zi)] + a[: len(a) // 2 + 1] + [(w / 2, h), (0, h)], -0.001, FY0 - 0.002, "TN_WallPaint")
    inf.slab([(w, zi), (w, h), (w / 2, h)] + a[len(a) // 2:], -0.001, FY0 - 0.002, "TN_WallPaint")
    tr = asm.part("Trim", collision=None)
    fer(tr, [(0, zi - 0.15)] + a + [(w, zi - 0.15)], 0.05, "TN_Tile_Blue", y=-0.012, d=0.03)
    return dict(overhang_x=0.03)


def st_glass_blocks(asm, w, h, mat="TN_Glass_Frosted"):
    """Pavés de verre (cages d'escalier, salles d'eau) : joints de mortier réels, verre dépoli translucide."""
    fr = asm.part("Frame", collision=lambda: [((0, 0.03, 0), (w, 0.13, h))])
    nx, nz = max(2, round(w / 0.2)), max(2, round(h / 0.2))
    j = 0.012
    for i in range(nx + 1):
        x = min(max(i * w / nx, j / 2), w - j / 2)
        fr.box((x - j / 2, 0.045, 0), (x + j / 2, 0.115, h), "TN_Plaster_Trim")
    for k in range(nz + 1):
        z = min(max(k * h / nz, j / 2), h - j / 2)
        fr.box((0, 0.05, z - j / 2), (w, 0.11, z + j / 2), "TN_Plaster_Trim")
    v = asm.part("Blocks", collision=None)
    v.box((0, 0.092, 0), (w, 0.120, h), "TN_Glass_Edge")               # le fond clair des pavés : il renvoie la lumière
    for i in range(nx):
        for k in range(nz):
            a, b, c, d = i * w / nx + j / 2, (i + 1) * w / nx - j / 2, k * h / nz + j / 2, (k + 1) * h / nz - j / 2
            e = 0.016                                                    # face bombée : bord fondu, creux, puis coussin
            P = [[(a + p, y, c + p), (b - p, y, c + p), (b - p, y, d - p), (a + p, y, d - p)] for p, y in ((0, 0.054), (e * 1.3, 0.040))]
            v.raw([q for r in P for q in r], [(4 * r + s, 4 * r + (s + 1) % 4, 4 * r + 4 + (s + 1) % 4, 4 * r + 4 + s) for r in range(1) for s in range(4)] + [(4, 5, 6, 7)], ["TN_Glass"] * 5)
    return dict(casse="par pavé : remplacer Blocks par un trou local, pas de vitre")


def st_oculus(asm, w, h):
    """Oculus rond (paquebot) dans une ouverture carrée."""
    r = min(w, h) / 2 - 0.01
    inf = asm.part("Infill", collision=lambda: [((0, 0, 0), (w, 0.12, h))])
    n = 20
    cx, cz = w / 2, h / 2
    c = [(cx + r * math.cos(2 * PI * i / n), cz + r * math.sin(2 * PI * i / n)) for i in range(n + 1)]
    q = n // 4
    for i, (px, pz) in enumerate(((w, h), (0, h), (0, 0), (w, 0))):
        inf.slab([(px, pz)] + c[i * q:(i + 1) * q + 1][::-1], 0.0, 0.12, "TN_WallPaint")
    fr = asm.part("Frame", collision=None)
    with fr.at(cx, 0.0, cz, rx=90):
        fr.lathe([(r + 0.05, 0.0), (r + 0.05, 0.03), (r - 0.02, 0.03), (r - 0.02, -0.10), (r + 0.0, -0.10)], "TN_Paint_Blue", seg=20, cap0=False, cap1=False)
    fr.box((cx - 0.012, 0.05, cz - r), (cx + 0.012, 0.07, cz + r), "TN_Paint_White")
    fr.box((cx - r, 0.05, cz - 0.012), (cx + r, 0.07, cz + 0.012), "TN_Paint_White")
    add_glass(asm, "Glass_L", cx - r + 0.03, cz - r + 0.03, cx + r - 0.03, cz + r - 0.03, 0.085, "Frame")


def st_brown_sliding(asm, w, h):
    add_sill(asm, w)
    _coulissant(asm, w, h, 3 if w > 2 else 2, "TN_Alu_Brown")


def st_brown_french(asm, w, h):
    add_threshold(asm, w)
    _coulissant(asm, w, h, 2, "TN_Alu_Brown", z0=-0.035)


def st_sun_barred(asm, w, h):
    """Coulissant protégé par une grille « soleil »."""
    windows.sliding(asm, w, h, 2)
    b = asm.part("Grille")
    for p, q in (((0, 0), (w, 0.025)), ((0, h - 0.025), (w, h)), ((0, 0.025), (0.025, h - 0.025)), ((w - 0.025, 0.025), (w, h - 0.025))):
        b.box((p[0], 0.012, p[1]), (q[0], 0.032, q[1]), D)
    cx, r0 = w / 2, 0.14
    fer(b, arc_points(cx, 0.025, r0, 0, 180, 10), 0.014, D, y=0.022, d=0.012)
    for i in range(1, 12):
        a = PI * i / 12
        dx, dz = math.cos(a), math.sin(a)
        t = min((w / 2 - 0.025) / abs(dx) if abs(dx) > 1e-6 else 9, (h - 0.05) / dz)
        b.beam((cx + r0 * dx, 0.022, 0.025 + r0 * dz), (cx + t * dx, 0.022, 0.025 + t * dz), 0.012, 0.012, D)


STYLES = [
    ("TallBlue", st_tall_blue, ["WT", "PF"], ["casement", "wood", "small_panes", "identity", "italian"], ("Intact",)),
    ("TallWhite", st_tall_white, ["WT", "WM"], ["casement", "wood", "small_panes", "italian"], ("Intact",)),
    ("WoodGreen", st_wood_green, ["WN", "WM", "WT"], ["casement", "wood"], ("Intact",)),
    ("WoodBlue", st_wood_blue, ["WN", "WM", "WL"], ["casement", "wood", "small_panes", "identity"], ("Intact",)),
    ("LowBarred", st_low_barred, ["WB"], ["hopper", "barred", "service", "ground_pref"], ("Intact",)),
    ("SegmentBarred", st_segment_barred, ["WN", "WM", "WL"], ["casement", "arched", "barred", "colonial"], ("Intact",)),
    ("Onion", st_onion, ["WM"], ["casement", "arched", "moorish", "identity"], ("Intact",)),
    ("GlassBlocks", st_glass_blocks, ["WS", "WN", "WB", "WT"], ["glass_blocks", "stairwell", "bathroom"], ("Intact",)),
    ("Oculus", st_oculus, ["WS"], ["round", "fixed", "paquebot"], ("Intact",)),
    ("BrownSliding", st_brown_sliding, ["WM", "WL", "WXL"], ["sliding", "aluminium", "eighties"], ("Intact",)),
    ("BrownFrench", st_brown_french, ["PF"], ["french_window", "sliding", "aluminium", "eighties"], ("Intact",)),
    ("SunBarred", st_sun_barred, ["WM", "WL"], ["sliding", "grille", "sun", "security"], ("Intact",)),
]
from . import g_fenetres2 as _f2                                          # deuxième relevé (photos rapprochées)

STYLES += _f2.STYLES


# --------------------------------------------------------------------------- #
# Volets
# --------------------------------------------------------------------------- #
def _persienne(mat, abattant=True):
    """Persienne bleue à abattant : le bas du vantail se relève (volet « à la niçoise » des photos)."""
    from .shutters import _leaves, louvers

    def remplir(mb, a, b, z0, z1, y1, y0, side, damaged):
        louvers(mb, a, b, z0, z1, y1, y0, side, damaged, mat)
        if abattant:
            za, zb = z0 + (z1 - z0) * 0.12, z0 + (z1 - z0) * 0.44
            c = 0.03
            for p, q in (((a + 0.065, za), (b - 0.065, za + c)), ((a + 0.065, zb - c), (b - 0.065, zb)), ((a + 0.065, za + c), (a + 0.095, zb - c)), ((b - 0.095, za + c), (b - 0.065, zb - c))):
                mb.box((p[0], y1 - 0.012, p[1]), (q[0], y1 + 0.004, q[1]), mat)
            for x in (a + 0.12, b - 0.12):
                mb.cyl((x - 0.02, y1 - 0.012, zb), (x + 0.02, y1 - 0.012, zb), 0.007, D, seg=6)

    def fn(asm, w, h, state=None):
        poses, drop = _leaves(asm, w, h, state, remplir, mat, penture=0.056)            # ferrures sur le montant, jamais sur les lames
        return dict(leaves=2, projection=0.06), dict(poses=poses, drop=drop)
    return fn


def _pleine(mat):
    """Volet plein à cadre et panneaux (maisons italiennes)."""
    from .shutters import _leaves

    def remplir(mb, a, b, z0, z1, y1, y0, side, damaged):
        mb.box((a, y1, z0), (b, y0, z1), mat)
        n = 2 if z1 - z0 < 1.6 else 3
        for i in range(n):
            za, zb = z0 + 0.09 + i * (z1 - z0 - 0.09) / n, z0 + (i + 1) * (z1 - z0 - 0.09) / n
            panneau(mb, a + 0.08, b - 0.08, za, zb, y1, 0.012, mat)

    def fn(asm, w, h, state=None):
        poses, drop = _leaves(asm, w, h, state, remplir, mat)
        return dict(leaves=2, projection=0.06), dict(poses=poses, drop=drop)
    return fn


def _pliante(mat):
    """Persienne métallique repliable en tableau : quatre feuilles en accordéon (immeubles)."""
    from mathutils import Matrix
    from .garages import rot_about

    def fn(asm, w, h, state=None):
        n = 4
        e = w / n
        y = 0.02
        noms = []
        for i in range(n):
            g = i < n / 2
            x0, x1 = i * e, (i + 1) * e
            hx = x0 if g else x1
            nom = f"Leaf_{i + 1}"
            mb = asm.part(nom, pivot=(hx, y, 0), motion=dict(type="hinge", axis="Z", min=0 if g else -85, max=85 if g else 0, coupled="fold"))
            c = 0.03
            for p, q in (((x0 + 0.002, 0), (x0 + c, h)), ((x1 - c, 0), (x1 - 0.002, h)), ((x0 + c, 0), (x1 - c, 0.05)), ((x0 + c, h - 0.05), (x1 - c, h))):
                mb.box((p[0], y - 0.01, p[1]), (q[0], y + 0.01, q[1]), mat)
            z = 0.06
            while z + 0.05 < h - 0.05:
                mb.prism([(y - 0.008, z), (y + 0.006, z + 0.03), (y + 0.006, z + 0.036), (y - 0.008, z + 0.006)], x0 + c, x1 - c, mat, plane="YZ", lod_max=0)
                z += 0.085
            mb.box((x0 + c, y - 0.001, 0.05), (x1 - c, y + 0.003, h - 0.05), mat)
            noms.append((nom, hx, g))
        poses = {}
        if state in ("HalfOpen", "Open"):
            t = 45 if state == "HalfOpen" else 86
            for i, (nom, hx, g) in enumerate(noms):
                a = math.radians(t)
                k = i if g else n - 1 - i                                      # rang depuis le bord
                s = 1 if g else -1
                if k == 0:
                    poses[nom] = rot_about((hx, y, 0), "Z", -t * s)
                else:                                                          # deuxième feuille repliée sur la première
                    bord = 0.0 if g else w
                    p = (bord + s * e * math.cos(a), y - e * math.sin(a), 0)
                    poses[nom] = Matrix.Translation((p[0] - hx, p[1] - y, 0)) @ rot_about((hx, y, 0), "Z", t * s)
        return dict(leaves=n, projection=0.25), dict(poses=poses)
    return fn


def _natte(asm, w, h, state=None):
    """Store en natte de roseau enroulé à la corde (balcons, cafés)."""
    y = -0.04
    b = asm.part("Box", collision=None)
    b.cyl((-0.05, y, h + 0.02), (w + 0.05, y, h + 0.02), 0.02, "TN_Wood_Brown", seg=8)
    t = {"HalfOpen": 0.5, "Open": 0.12}.get(state, 1.0)
    cur = asm.part("Curtain", pivot=(0, y, h), motion=dict(type="scale", axis="Z", min=1.0, max=0.1), collision="bbox")
    z0 = h * (1 - t)
    cur.sheet(-0.03, w + 0.03, [(y, z0 + 0.04 + (h - z0 - 0.04) * i / 6) for i in range(7)], "TN_Reed", stepx=0.25, thick=0.006)
    r = 0.022 + 0.05 * (1 - t)
    cur.cyl((-0.03, y - r * 0.6, z0 + 0.04 + r * 0.4), (w + 0.03, y - r * 0.6, z0 + 0.04 + r * 0.4), r, "TN_Reed", seg=10)
    co = asm.part("Cords", collision=None)
    for x in (w * 0.2, w * 0.8):
        co.tube((x, y - 0.012, z0 + 0.02), (x, y - 0.012, h), 0.004, "TN_Rope", seg=5, step=0.5)
    return dict(projection=0.1), {}


def _toile_store(mat):
    """Store de toile vertical à barre de charge, déroulé devant la fenêtre ou le balcon."""
    def fn(asm, w, h, state=None):
        y = -0.12
        b = asm.part("Box", collision=None)
        b.rbox((-0.06, y - 0.05, h + 0.02), (w + 0.06, y + 0.05, h + 0.12), "TN_Metal_White", r=0.02, seg=2, plane="XZ")
        for x in (0.05, w - 0.05):
            b.box((x - 0.02, y, h + 0.05), (x + 0.02, 0, h + 0.09), "TN_Metal_White")
        t = {"HalfOpen": 0.5, "Open": 0.06}.get(state, 1.0)
        cur = asm.part("Curtain", pivot=(0, y, h + 0.03), motion=dict(type="scale", axis="Z", min=1.0, max=0.05), collision=None)
        z0 = h * (1 - t)
        cur.sheet(0, w, [(y - 0.02 * math.sin(PI * i / 6), z0 + (h + 0.03 - z0) * i / 6) for i in range(7)], mat, stepx=0.3, thick=0.003)
        cur.cyl((-0.02, y, z0), (w + 0.02, y, z0), 0.016, "TN_Metal_White", seg=8)
        return dict(projection=0.18), {}
    return fn


VOLETS = [
    ("PersienneFlap", _persienne("TN_Wood_Sky"), ["WN", "WM", "WT", "PF"], ["shutter", "louvered", "flap", "wood", "identity"]),
    ("PersienneBrown", _persienne("TN_Wood_Brown", False), ["WL", "WT"], ["shutter", "louvered", "wood"]),
    ("PanelledBlue", _pleine("TN_Shutter_Wood"), ["WN", "WM", "WT"], ["shutter", "panelled", "wood", "italian"]),
    ("FoldingSteel", _pliante("TN_Metal_White"), ["WM", "WL", "PF"], ["shutter", "folding", "metal", "fifties"]),
    ("ReedBlind", _natte, ["WM", "WL", "PF"], ["shutter", "blind", "reed", "identity"]),
    ("CanvasBlind", _toile_store("TN_Fabric_Stripes"), ["WM", "WL", "WXL", "PF"], ["shutter", "blind", "canvas", "typical"]),
]


# --------------------------------------------------------------------------- #
# Grilles de fenêtre (cadre + remplissage séparés, comme les existantes)
# --------------------------------------------------------------------------- #
def _cadre(S, w, h, mat=D):
    from . import grilles
    x0, z0, x1, z1 = grilles._box_extent(w, h)
    garde = grilles.M
    grilles.M = mat
    try:
        grilles._frame(S, x0, z0, x1, z1)
        grilles._tabs(S, [(x0 + 0.015, z0 + 0.1), (x1 - 0.015, z0 + 0.1), (x0 + 0.015, z1 - 0.1), (x1 - 0.015, z1 - 0.1)])
    finally:
        grilles.M = garde
    return x0 + 0.03, z0 + 0.03, x1 - 0.03, z1 - 0.03, grilles.YG


def g_soleil(S, I, w, h):
    x0, z0, x1, z1, y = _cadre(S, w, h)
    for cx, sgn in ((x0, 1),):
        for k, r in enumerate((0.16, 0.30)):
            fer(I, arc_points(x0, z0, r, 0, 90, 6), 0.012, D, y=y, d=0.012)
        for i in range(0, 13):
            a = PI / 2 * i / 12
            dx, dz = math.cos(a), math.sin(a)
            t = min((x1 - x0) / dx if dx > 1e-6 else 99, (z1 - z0) / dz if dz > 1e-6 else 99)
            if t > 0.2:
                I.rod((x0 + 0.16 * dx, y, z0 + 0.16 * dz), (x0 + t * dx, y, z0 + t * dz), 0.012, 0.012, D)
    return dict(projection=0.08)


def g_nid(S, I, w, h):
    x0, z0, x1, z1, y = _cadre(S, w, h, "TN_Metal_White")
    r = 0.13
    dx, dz = r * 1.5, r * math.sqrt(3)
    nx, nz = int((x1 - x0) / dx) + 2, int((z1 - z0) / dz) + 2
    borne = lambda p: (min(max(p[0], x0), x1), min(max(p[1], z0), z1))
    for i in range(nx):
        for k in range(nz):
            cx, cz = x0 + i * dx, z0 + k * dz + (dz / 2 if i % 2 else 0)
            p = [borne((cx + r * math.cos(PI / 3 * j), cz + r * math.sin(PI / 3 * j))) for j in range(4)]
            if sum(math.dist(a, b) for a, b in zip(p, p[1:])) > 0.05:
                p = [q for j, q in enumerate(p) if j == 0 or math.dist(q, p[j - 1]) > 1e-4]
                if len(p) > 1:
                    fer(I, p, 0.012, "TN_Metal_White", y=y, d=0.014, bouts=False)
    return dict(projection=0.08)


def g_cercles(S, I, w, h):
    x0, z0, x1, z1, y = _cadre(S, w, h)
    n = max(3, round((x1 - x0) / 0.2))
    r = (x1 - x0) / n / 2
    for zc in (z1 - r, z0 + r):
        for i in range(n):
            fer(I, cercle(x0 + r * (2 * i + 1), zc, r - 0.006, 12), 0.012, D, y=y, d=0.012)
    for z in (z0 + 2 * r, z1 - 2 * r):
        S.box((x0, y - 0.008, z - 0.01), (x1, y + 0.008, z + 0.01), D)
    for i in range(n + 1):
        x = min(max(x0 + 2 * r * i, x0 + 0.01), x1 - 0.01)
        I.rod((x, y, z0 + 2 * r), (x, y, z1 - 2 * r), 0.014, 0.014, D)
        if i < n:
            I.rod((x + r, y, z0 + 2 * r), (x + r, y, z1 - 2 * r), 0.014, 0.014, D)
    return dict(projection=0.08)


def g_ondes(S, I, w, h):
    x0, z0, x1, z1, y = _cadre(S, w, h)
    n = max(4, round((x1 - x0) / 0.13))
    q = (x1 - x0) / n
    for i in range(n):
        cx = x0 + (i + 0.5) * q
        s = 1 if i % 2 else -1
        fer(I, [(cx + s * q * 0.36 * math.sin(2 * PI * k / 24 * (2 if h > 1 else 1)), z0 + (z1 - z0) * k / 48) for k in range(49)], 0.012, D, y=y, d=0.012)
    for z in (z0 + (z1 - z0) / 3, z0 + 2 * (z1 - z0) / 3):
        S.box((x0, y - 0.016, z - 0.012), (x1, y - 0.007, z + 0.012), D)
    return dict(projection=0.08)


def g_fleurs(S, I, w, h):
    x0, z0, x1, z1, y = _cadre(S, w, h)
    n = 1 if w < 1 else 2
    q = (x1 - x0) / n
    for i in range(n + 1):
        x = x0 + i * q
        if 0 < i < n:
            S.box((x - 0.008, y - 0.008, z0), (x + 0.008, y + 0.008, z1), D)
    r = min(q, z1 - z0) * 0.24
    for i in range(n):
        cx, cz = x0 + (i + 0.5) * q, (z0 + z1) / 2
        _fleur(I, cx, cz, r, y)
        fer(I, cercle(cx, cz, r * 1.08, 28), 0.012, D, y=y, d=0.012)
        for sx in (1, -1):
            for sz in (1, -1):
                I.rod((cx + sx * r * 0.77, y, cz + sz * r * 0.77), (cx + sx * q / 2, y, cz + sz * (z1 - z0) / 2), 0.012, 0.012, D)
        for sz in (1, -1):
            I.rod((cx, y, cz + sz * r * 1.08), (cx, y, cz + sz * (z1 - z0) / 2), 0.012, 0.012, D)
            I.rod((cx + sz * r * 1.08, y, cz), (cx + sz * q / 2, y, cz), 0.012, 0.012, D)
    return dict(projection=0.08)


def g_panier(S, I, w, h):
    """Grille en panier : ventre arrondi en bas pour les pots de fleurs."""
    x0, z0, x1, z1, y = _cadre(S, w, h, "TN_Metal_White")
    prof = [(y, z1), (y, z0 + 0.45), (y - 0.12, z0 + 0.32), (y - 0.20, z0 + 0.15), (y - 0.17, z0 + 0.03), (y, z0)]
    n = max(4, round((x1 - x0) / 0.12))
    for i in range(n + 1):
        x = x0 + i * (x1 - x0) / n
        for (ya, za), (yb, zb) in zip(prof, prof[1:]):
            I.rod((x, ya, za), (x, yb, zb), 0.012, 0.012, "TN_Metal_White")
    for yy, z in ((y - 0.20, z0 + 0.15), (y - 0.12, z0 + 0.32), (y, z0 + 0.8)):
        if z < z1 - 0.1:
            S.box((x0, yy - 0.012, z - 0.01), (x1, yy + 0.004, z + 0.01), "TN_Metal_White")
    return dict(projection=0.28)


def g_coeurs(S, I, w, h):
    x0, z0, x1, z1, y = _cadre(S, w, h)
    n = max(2, round((x1 - x0) / 0.55))
    _volutes(I, x0, z0 + (z1 - z0) * 0.28, x1, z1 - (z1 - z0) * 0.28, y, n=n)
    for z in (z0 + (z1 - z0) * 0.28, z1 - (z1 - z0) * 0.28):
        S.box((x0, y - 0.008, z - 0.01), (x1, y + 0.008, z + 0.01), D)
    m = n * 4
    for i in range(1, m):
        x = x0 + i * (x1 - x0) / m
        for a, b in ((z0, z0 + (z1 - z0) * 0.28), (z1 - (z1 - z0) * 0.28, z1)):
            I.rod((x, y, a), (x, y, b), 0.012, 0.012, D)
    return dict(projection=0.08)


def g_maille(S, I, w, h):
    """Cadre et treillis soudé en losanges serrés (ateliers, écoles)."""
    x0, z0, x1, z1, y = _cadre(S, w, h, "TN_Metal_Green")
    _treillis(I, x0, z0, x1, z1, y, pas=0.12, mat="TN_Metal_Green", e=0.008)
    return dict(projection=0.08)


GRILLES = [
    ("Window_Sun", g_soleil, ["WN", "WM", "WL"], ["window", "sun", "wrought", "decorative", "typical"]),
    ("Window_Honeycomb", g_nid, ["WN", "WM"], ["window", "honeycomb", "decorative"]),
    ("Window_Circles", g_cercles, ["WN", "WM", "WL"], ["window", "circles", "decorative"]),
    ("Window_Waves", g_ondes, ["WN", "WM"], ["window", "waves", "decorative"]),
    ("Window_Flowers", g_fleurs, ["WN", "WM", "WL"], ["window", "flowers", "wrought", "identity"]),
    ("Window_Basket", g_panier, ["WN", "WM", "WL"], ["window", "basket", "pots", "identity"]),
    ("Window_Hearts", g_coeurs, ["WM", "WT"], ["window", "scrolls", "wrought", "decorative"]),
    ("Window_MeshGreen", g_maille, ["WM", "WL"], ["window", "mesh", "security"]),
]


def build(kit):
    garde = windows.STYLES
    windows.STYLES = STYLES
    try:
        windows.build(kit)
    finally:
        windows.STYLES = garde
    windows.build_cassees(kit)


def build_volets(kit):
    from .g_volets2 import VOLETS as deux
    from .neuf import teintes
    build_family(kit, "Shutters", VOLETS + deux, interior_depth=0.0, couleurs={
        "PersienneFlap": teintes("TN_Wood_Sky", "TN_Wood_Green", "TN_Wood_White", "TN_Wood_Brown", "TN_Wood_Red"),
        "CanvasBlind": teintes("TN_Fabric_Stripes", "TN_Fabric_Beige", "TN_Fabric_Green", "TN_Fabric_Blue", "TN_Fabric_White")})
    from .assembly import add_parties
    from .core import OPENINGS
    for style, fn, oids, tags in GRILLES:
        for oid in oids:
            o = OPENINGS[oid]
            S, I = MB(), MB()
            extra = fn(S, I, o["w"], o["h"]) or {}
            meta = dict(style=style, opening=oid, w=o["w"], h=o["h"], placement="opening_anchor", **extra)
            base = ["grille"] + tags + [f"opening_{oid}"]
            add_parties(kit, "Grilles", f"{style}_{oid}", S, I, "Bars", tags=base, meta=meta)
