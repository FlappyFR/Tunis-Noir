"""Nouvelles portes de La Goulette (photos) : arquée bleue à imposte de fer, haute à volutes, fer à fleurs,
treillis blanc, soleil, planches, tôle de terrasse, persienne, hall vitré, fer à cheval, local technique..."""
import math

from . import doors
from .aides import cercle, fer, volute
from .core import MB, T, arc_points, arch_infill
from .doors import DY0, DY1, LY0, LY1, LYM, Z0, arch_top, arched_planks, frame, glass_in, knocker, leaf, lever, metal_leaf, panneau, raised_panels, sash_rails, studs
from .neuf import arc, bandeau_arc

PI = math.pi
D = "TN_Metal_Dark"


def _vantail(asm, nom):
    return next(p["mb"] for p in asm.parts if p["name"] == nom)


def _deux(asm, w, top, fw, dessin, hinge="Butt_H100"):
    m = w / 2
    for side, a, b in (("L", fw, m - 0.003), ("R", m + 0.003, w - fw)):
        dessin(leaf(asm, side, a, b, hinge, top), side, a, b, f"Leaf_{side}")


def _imposte(asm, w, zi, h, fw, mat, motif, frosted=False):
    """Imposte fixe vitrée au-dessus des vantaux, avec son dessin de fer."""
    tr = asm.part("Transom", collision=lambda: [((fw, DY0, zi - 0.06), (w - fw, DY1, h - fw))])
    tr.box((fw, DY0, zi - 0.06), (w - fw, DY1, zi), mat)
    glass_in(asm, "Glass_T", fw, zi, w - fw, h - fw, "Transom", y=0.12)
    motif(tr, fw, zi, w - fw, h - fw, 0.09)
    return tr


def _soleil(mb, x0, z0, x1, z1, y, n=9, mat=D):
    cx, R = (x0 + x1) / 2, min((x1 - x0) / 2, z1 - z0) * 0.96
    fer(mb, arc_points(cx, z0, R * 0.28, 0, 180, 8), 0.014, mat, y=y, d=0.012)
    fer(mb, arc_points(cx, z0, R, 0, 180, 14), 0.014, mat, y=y, d=0.012)
    for i in range(1, n):
        a = PI * i / n
        mb.beam((cx + R * 0.28 * math.cos(a), y, z0 + R * 0.28 * math.sin(a)), (cx + R * math.cos(a), y, z0 + R * math.sin(a)), 0.012, 0.012, mat)


def _volutes(mb, x0, z0, x1, z1, y, n=2, mat=D, bas=True, rond=True):
    """Volutes affrontées, réparties sur la largeur."""
    L, H = x1 - x0, z1 - z0
    q = L / n
    r = min(q * 0.23, H * 0.24)
    for i in range(n):
        cx = x0 + (i + 0.5) * q
        for s in (1, -1):
            fer(mb, volute(cx + s * (r + 0.01), z1 - r - 0.004, r, s, 1.25, 90, 18), 0.012, mat, y=y, d=0.012)
            if bas:
                fer(mb, volute(cx + s * (r + 0.01), z0 + r + 0.004, r, -s, 1.25, 270, 18), 0.012, mat, y=y, d=0.012)
        mb.beam((cx, y, z0), (cx, y, z1), 0.014, 0.012, mat)
        if n > 1 and rond:
            fer(mb, cercle(cx, (z0 + z1) / 2, min(r * 0.55, 0.06), 14), 0.012, mat, y=y - 0.002, d=0.014)


def _fleur(mb, cx, cz, r, y, mat=D, n=6):
    for i in range(n):
        a = 2 * PI * i / n
        c = (cx + r * 0.55 * math.cos(a), cz + r * 0.55 * math.sin(a))
        p = [(c[0] + r * 0.45 * math.cos(t) * math.cos(a) - r * 0.2 * math.sin(t) * math.sin(a),
              c[1] + r * 0.45 * math.cos(t) * math.sin(a) + r * 0.2 * math.sin(t) * math.cos(a)) for t in [2 * PI * k / 8 for k in range(9)]]
        fer(mb, p, 0.010, mat, y=y, d=0.012)
    with mb.at(cx, y + 0.006, cz, rx=90):
        mb.lathe([(r * 0.16, 0.0), (r * 0.12, 0.016), (0.0, 0.02)], mat, seg=8)


def _treillis(mb, x0, z0, x1, z1, y, pas=0.13, mat=D, e=0.012):
    from .grilles import _clip
    c = x0 - (z1 - z0)
    while c < x1 + (z1 - z0):
        for d in ((1, 1), (1, -1)):
            s = _clip((c, z0 if d[1] > 0 else z1), d, x0, z0, x1, z1)
            if s:
                mb.beam((s[0][0], y, s[0][1]), (s[1][0], y, s[1][1]), e, 0.008, mat)
        c += pas * math.sqrt(2)


def st_arched_blue(asm, w, h):
    """Double porte bleue cintrée, cloutée, éventail de fer dans l'arc (photos des vieilles maisons)."""
    fw = 0.055
    r = w / 2
    zi = max(h - r, 2.04)                                                 # naissance de l'arc : on passe toujours debout, même sous une petite baie
    f = h - zi                                                            # flèche : plein cintre si la place le permet, sinon anse de panier
    E = lambda k, a: (r + (r - k) * math.cos(a), zi + (f - k) * math.sin(a))
    fr = frame(asm, w, zi, fw, "TN_Door_Paint", head=False)
    n = 20
    for i in range(n):                                                    # dormant cintré, d'un seul morceau de bois à l'œil
        a, b = math.pi * i / n, math.pi * (i + 1) / n
        p, q, s, t = E(0, a), E(0, b), E(fw, b), E(fw, a)
        fr.raw([(x, y, z) for y in (DY0, DY1) for x, z in (p, q, s, t)], [(0, 1, 2, 3), (7, 6, 5, 4), (3, 2, 6, 7)], ["TN_Door_Paint"] * 3)
    inf = asm.part("Infill", collision=None)
    for s in (0, 1):
        c = [E(0, math.pi * (i / 10 / 2 + 0.5 * s)) for i in range(11)]
        inf.prism(([(w, h)] + c[::-1] if s == 0 else [(0.0, h)] + c[::-1]), 0.0, T, "TN_WallPaint")
    tr = asm.part("Transom", collision=lambda: [((fw, DY0, zi - 0.06), (w - fw, DY1, h - 0.15))])
    tr.box((fw, DY0, zi - 0.06), (w - fw, DY1, zi), "TN_Door_Paint")
    tr.box((fw, DY0 - 0.018, zi - 0.012), (w - fw, DY0, zi + 0.012), "TN_Door_Paint")
    fer(tr, [E(fw + 0.014, math.pi * i / 24) for i in range(25)], 0.013, D, y=0.09, d=0.012)
    k0 = 0.30
    P = lambda k, a: (r + (r - fw - 0.014) * k * math.cos(a), zi + (f - fw - 0.014) * k * math.sin(a))
    fer(tr, [P(k0, math.pi * i / 16) for i in range(17)], 0.013, D, y=0.09, d=0.012)
    m = 14
    for i in range(1, m):                                                 # rayons, reliés deux à deux par de petits arcs près du bord
        a = math.pi * i / m
        p, q = P(k0, a), P(0.99, a)
        tr.beam((p[0], 0.09, p[1]), (q[0], 0.09, q[1]), 0.010, 0.010, D)
    for i in range(m):
        a = math.pi * i / m
        fer(tr, [P(0.80 + 0.12 * math.sin(math.pi * j / 5), a + math.pi / m * j / 5) for j in range(6)], 0.008, D, y=0.09, d=0.008)
    v = asm.part("Glass_T", pivot=(r, 0.12, zi), parent="Transom", collision=None)           # une seule vitre en demi-lune
    v.prism([E(fw - 0.004, math.pi * i / 16) for i in range(17)], 0.118, 0.122, "TN_Glass")
    bandeau_arc(asm.part("Surround", collision=None), r, zi, w, f"Anse{f:.4f}", 0.14, -0.04, 0.0, "TN_Plaster_Trim", z0=0.0, n=24)

    def dessin(mb, side, a, b, nom):
        mb.box((a, LY0, Z0), (b, LY1, zi - 0.06), "TN_Door_Paint")
        zt = zi - 0.06
        zm = 0.14 + max(0.50, b - a - 0.20 + 0.03)                        # panneau du bas plus haut que large : le fil du bois reste debout
        for z0, z1 in ((0.14, zm), (zm + 0.12, zt - 0.14)):
            panneau(mb, a + 0.10, b - 0.10, z0, z1, LY0, 0.014, "TN_Door_Paint")
            studs(mb, [(a + 0.05, z0), (a + 0.05, z1)], step=0.12)
            studs(mb, [(b - 0.05, z0), (b - 0.05, z1)], step=0.12)
        studs(mb, [(a + 0.05, zm + 0.06), (b - 0.05, zm + 0.06)], step=0.1)
    _deux(asm, w, zi - 0.06, fw, dessin, "Heavy_H140")
    knocker(_vantail(asm, "Leaf_R"), w / 2 + 0.17, 1.42, mat="TN_Metal_Brass")
    lever(asm, "Leaf_R", w / 2 + 0.07, toward=1, mat=D)
    return dict(leaves=2, overhang_x=0.14, overhang_top=0.14, locale="maison ancienne")


def st_tall_scroll(asm, w, h):
    """Porte haute à deux vantaux panneautés, imposte de fer à volutes."""
    fw = 0.07
    zi = h - 0.62
    frame(asm, w, h, fw, "TN_Wood_Brown")
    _imposte(asm, w, zi, h, fw, "TN_Wood_Brown", lambda m, *a: _volutes(m, *a, n=2))

    def dessin(mb, side, a, b, nom):
        mb.box((a, LY0, Z0), (b, LY1, zi - 0.06), "TN_Wood_Brown")
        raised_panels(mb, a, b, Z0, zi - 0.06, 1, 3, "TN_Wood_Brown", margin=0.11, gap=0.13)
    _deux(asm, w, zi - 0.06, fw, dessin, "Heavy_H140")
    _vantail(asm, "Leaf_R").box((w / 2 - 0.02, LY0 - 0.018, Z0), (w / 2 + 0.028, LY0, zi - 0.06), "TN_Wood_Brown")
    lever(asm, "Leaf_R", w / 2 + 0.08, toward=1, mat="TN_Metal_Brass")
    return dict(leaves=2)


def _fer_plein(asm, w, h, mat, motif, z0v=1.0, double=False, imposte=None):
    """Porte d'acier : bas en tôle à cadre, haut vitré protégé par un motif de fer."""
    fw = 0.055
    zt = h - fw
    frame(asm, w, h, fw, mat)
    if imposte:
        zt = h - 0.45
        _imposte(asm, w, zt, h, fw, mat, imposte)
        zt -= 0.06

    def dessin(mb, side, a, b, nom):
        c = 0.055
        for p, q in (((a, Z0), (b, Z0 + c)), ((a, zt - c), (b, zt)), ((a, Z0 + c), (a + c, zt - c)), ((b - c, Z0 + c), (b, zt - c)), ((a + c, z0v - 0.03), (b - c, z0v + 0.03))):
            mb.box((p[0], LY0, p[1]), (q[0], LY1, q[1]), mat)
        mb.box((a + c, LY0 + 0.016, Z0 + c), (b - c, LY1 - 0.016, z0v - 0.03), mat)
        panneau(mb, a + c + 0.05, b - c - 0.05, Z0 + c + 0.05, z0v - 0.08, LY0 + 0.016, 0.012, mat)
        glass_in(asm, "Glass_" + side, a + c, z0v + 0.03, b - c, zt - c, nom)
        motif(mb, a + c, z0v + 0.03, b - c, zt - c, LY0 - 0.008)
    if double:
        _deux(asm, w, zt, fw, dessin)
        lever(asm, "Leaf_R", w / 2 + 0.075, toward=1)
    else:
        dessin(leaf(asm, "L", fw, w - fw, "Butt_H100", zt), "L", fw, w - fw, "Leaf_L")
        lever(asm, "Leaf_L", w - fw - 0.03)
    return dict(leaves=2 if double else 1)


def _motif_fleurs(mb, x0, z0, x1, z1, y):
    cx = (x0 + x1) / 2
    n = max(2, round((z1 - z0) / 0.36))
    r = min((x1 - x0) * 0.32, (z1 - z0) / n * 0.42)
    for i in range(n):
        _fleur(mb, cx, z0 + (i + 0.5) * (z1 - z0) / n, r, y)
    for x in (x0 + 0.05, x1 - 0.05):
        mb.beam((x, y, z0), (x, y, z1), 0.012, 0.012, D)


def _motif_soleil(mb, x0, z0, x1, z1, y):
    cx, cz = (x0 + x1) / 2, z0 + (z1 - z0) * 0.42
    r = min(x1 - x0, z1 - z0) * 0.2
    fer(mb, cercle(cx, cz, r, 14), 0.014, D, y=y, d=0.012)
    for i in range(16):
        a = 2 * PI * i / 16
        dx, dz = math.cos(a), math.sin(a)
        t = min([(x1 - cx) / dx if dx > 1e-6 else ((x0 - cx) / dx if dx < -1e-6 else 9), (z1 - cz) / dz if dz > 1e-6 else ((z0 - cz) / dz if dz < -1e-6 else 9)])
        mb.beam((cx + r * dx, y, cz + r * dz), (cx + t * dx, y, cz + t * dz), 0.011, 0.011, D)


def st_iron_flower(asm, w, h):
    return _fer_plein(asm, w, h, "TN_Metal_Brown", _motif_fleurs, imposte=lambda m, *a: _volutes(m, *a, n=2) if h > 2.1 else None)


def st_white_lattice(asm, w, h):
    return _fer_plein(asm, w, h, "TN_Metal_White", lambda m, *a: _treillis(m, *a, pas=0.11, mat="TN_Metal_White"), z0v=0.75)


def st_sun_gate(asm, w, h):
    return _fer_plein(asm, w, h, "TN_Metal_Green", _motif_soleil, double=True, imposte=_soleil)


def st_scroll_double(asm, w, h):
    return _fer_plein(asm, w, h, "TN_Metal_Black", lambda m, *a: _volutes(m, *a, n=1, bas=False), z0v=1.32, double=True, imposte=lambda m, *a: _volutes(m, *a, n=2, rond=False))


def st_plank_old(asm, w, h):
    """Vieille porte de planches à barres et écharpe, disjointe en bas."""
    fw = 0.06
    frame(asm, w, h, fw, "TN_Wood_Planks")
    x0, x1, zt = fw, w - fw, h - fw
    mb = leaf(asm, "L", x0, x1, "Heavy_H140", zt)
    n = max(4, round((x1 - x0) / 0.14))
    e = (x1 - x0) / n
    for i in range(n):
        mb.box((x0 + i * e + 0.003, LY0 + 0.01, Z0 + (0.035 if i % 3 == 1 else 0.0)), (x0 + (i + 1) * e - 0.003, LY1 - 0.01, zt - 0.003), "TN_Wood_Planks")
    for z in (0.25, zt - 0.3):
        mb.box((x0 + 0.03, LY1 - 0.01, z), (x1 - 0.03, LY1 + 0.012, z + 0.12), "TN_Wood_Planks")
        mb.box((x0 + 0.01, LY0 - 0.002, z + 0.03), (x0 + (x1 - x0) * 0.72, LY0 + 0.01, z + 0.085), D)
    mb.beam((x0 + 0.08, LY1, 0.37), (x1 - 0.08, LY1, zt - 0.3), 0.11, 0.022, "TN_Wood_Planks")
    mb.box((x1 - 0.2, LY0 - 0.01, 1.0), (x1 - 0.02, LY0 + 0.01, 1.05), D)               # verrou à cadenas
    mb.rbox((x1 - 0.13, LY0 - 0.04, 0.90), (x1 - 0.07, LY0 - 0.012, 0.97), "TN_Metal_Brass", r=0.01, seg=2)
    mb.sweep([(x1 - 0.12, LY0 - 0.026, 0.965), (x1 - 0.12, LY0 - 0.026, 1.01), (x1 - 0.10, LY0 - 0.026, 1.03), (x1 - 0.08, LY0 - 0.026, 1.01), (x1 - 0.08, LY0 - 0.026, 0.965)], 0.005, "TN_Metal_Galva", seg=6)
    return dict(leaves=1, verrou="cadenas")


def st_roof_sheet(asm, w, h):
    """Porte de terrasse : cadre d'acier et tôle ondulée."""
    fw = 0.05
    frame(asm, w, h, fw, "TN_Metal_Grey", sill=False)
    x0, x1, zt = fw, w - fw, h - fw
    mb = leaf(asm, "L", x0, x1, "Butt_H100", zt)
    c = 0.04
    for p, q in (((x0, Z0), (x1, Z0 + c)), ((x0, zt - c), (x1, zt)), ((x0, Z0 + c), (x0 + c, zt - c)), ((x1 - c, Z0 + c), (x1, zt - c)), ((x0 + c, 1.0), (x1 - c, 1.0 + c))):
        mb.box((p[0], LY0 + 0.01, p[1]), (q[0], LY1, q[1]), "TN_Metal_Grey")
    mb.sheet(x0 + 0.01, x1 - 0.01, [(LY0, Z0 + 0.01 + (zt - Z0 - 0.02) * i / 4) for i in range(5)], "TN_Corrugated_Old", stepx=0.35, thick=0.005)
    lever(asm, "Leaf_L", x1 - 0.06, mat=D)
    return dict(leaves=1, usage="terrasse")


def _lames(mb, a, b, z0, z1, mat, y0=LY0 + 0.008, y1=LY1 - 0.008):
    z = z0 + 0.008
    while z + 0.05 < z1:
        mb.prism([(y0, z), (y1, z + 0.036), (y1, z + 0.046), (y0, z + 0.010)], a, b, mat, plane="YZ", lod_max=0)
        z += 0.055
    mb.box((a, (y0 + y1) / 2 - 0.004, z0), (b, (y0 + y1) / 2 + 0.004, z1), mat)


def st_louvred(asm, w, h, mat="TN_Wood_Sky"):
    """Double porte persienne bleue des cafés et maisons de vacances."""
    fw = 0.06
    zt = h - fw
    frame(asm, w, h, fw, mat)

    def dessin(mb, side, a, b, nom):
        c = 0.08
        for p, q in (((a, Z0), (b, 0.18)), ((a, zt - c), (b, zt)), ((a, 0.18), (a + c, zt - c)), ((b - c, 0.18), (b, zt - c)), ((a + c, 1.05), (b - c, 1.15))):
            mb.box((p[0], LY0, p[1]), (q[0], LY1, q[1]), mat)
        _lames(mb, a + c, b - c, 0.18, 1.05, mat)
        _lames(mb, a + c, b - c, 1.15, zt - c, mat)
    _deux(asm, w, zt, fw, dessin)
    lever(asm, "Leaf_R", w / 2 + 0.05, toward=1, mat=D)
    return dict(leaves=2)


def st_hall_glazed(asm, w, h):
    """Hall d'immeuble : aluminium brun, deux vantaux vitrés, bâtons de maréchal, imposte."""
    m_ = "TN_Alu_Brown"
    fw = 0.06
    zt = h - 0.5
    frame(asm, w, h, fw, m_)
    _imposte(asm, w, zt, h, fw, m_, lambda *a: None)
    zt -= 0.06

    def dessin(mb, side, a, b, nom):
        sash_rails(mb, a, Z0, b, zt, 0.075, m_)
        glass_in(asm, "Glass_" + side, a + 0.075, Z0 + 0.075, b - 0.075, zt - 0.075, nom)
        x = b - 0.04 if side == "L" else a + 0.04
        for y in (LY0 - 0.055, LY1 + 0.055):
            mb.cyl((x, y, 0.75), (x, y, 1.45), 0.014, "TN_Metal_Galva", seg=8)
        for z in (0.82, 1.38):
            mb.cyl((x, LY0 - 0.055, z), (x, LY1 + 0.055, z), 0.008, "TN_Metal_Galva", seg=6)
    _deux(asm, w, zt, fw, dessin)
    return dict(leaves=2, usage="hall")


def st_keyhole(asm, w, h):
    """Porte bleue sous arc outrepassé, tympan et encadrement de céramique (maisons néo-mauresques)."""
    fw = 0.06
    zi = 1.72
    la = w * 0.80
    x0 = (w - la) / 2
    inf = asm.part("Infill", collision=lambda: [((0, 0, 0), (x0, T, h)), ((w - x0, 0, 0), (w, T, h))])
    pts = [(0, 0), (x0, 0), (x0, zi)] + arc("Outrepasse", w / 2, zi, la, 16)[1:-1] + [(w - x0, zi), (w - x0, 0), (w, 0), (w, h), (0, h)]
    inf.slab(pts, 0.0, T, "TN_WallPaint")
    sur = asm.part("Surround", collision=None)
    bandeau_arc(sur, w / 2, zi, la, "Outrepasse", 0.11, -0.035, 0.0, "TN_Stone_Cut", z0=0.0, n=16)
    for a, b in (((-0.16, 0), (0.0, h + 0.16)), ((w, 0), (w + 0.16, h + 0.16)), ((0.0, h), (w, h + 0.16))):
        sur.box((a[0], -0.02, a[1]), (b[0], 0, b[1]), "TN_Tile_Deco")
    fr = asm.part("Frame", collision=lambda: [((x0, DY0, zi), (w - x0, DY1, h - 0.1))])
    fr.box((x0, DY0, zi - 0.03), (w - x0, DY1, zi + 0.05), "TN_Wood_Dark")
    fr.slab([(x0, zi + 0.05)] + [p for p in arc("Outrepasse", w / 2, zi, la, 16) if p[1] > zi + 0.06] + [(w - x0, zi + 0.05)], DY0 + 0.03, DY1 - 0.03, "TN_Tile_Deco_B")
    doors.threshold(asm, w)
    m = w / 2
    for side, a, b in (("L", x0 + 0.004, m - 0.003), ("R", m + 0.003, w - x0 - 0.004)):
        mb = leaf(asm, side, a, b, "Heavy_H140", zi - 0.03)
        mb.box((a, LY0, Z0), (b, LY1, zi - 0.035), "TN_Door_Paint")
        cx, cz, r = (a + b) / 2, 1.05, (b - a) * 0.3
        studs(mb, [(a + 0.05, 0.1), (b - 0.05, 0.1), (b - 0.05, zi - 0.12), (a + 0.05, zi - 0.12), (a + 0.05, 0.1)], step=0.12)
        studs(mb, [(cx - r, cz), (cx, cz + r * 1.6), (cx + r, cz), (cx, cz - r * 1.6), (cx - r, cz)], step=0.08)
    knocker(_vantail(asm, "Leaf_R"), m + 0.15, 1.1, mat="TN_Metal_Brass")
    lever(asm, "Leaf_R", m + 0.06, toward=1, mat=D)
    return dict(leaves=2, overhang_x=0.16, overhang_top=0.16, passage=round(la, 2))


def st_tech_louvre(asm, w, h):
    """Local technique : tôle grise à grilles de ventilation, serrure à carré."""
    fw = 0.05
    frame(asm, w, h, fw, "TN_Metal_Grey", sill=False)
    x0, x1, zt = fw, w - fw, h - fw
    mb = leaf(asm, "L", x0, x1, "Butt_H100", zt)
    mb.box((x0, LY0, Z0), (x1, LY1, zt), "TN_Metal_Grey")
    for z0, z1 in ((0.2, 0.55), (zt - 0.5, zt - 0.15)):
        n = 7
        for i in range(n):
            z = z0 + (z1 - z0) * i / n
            mb.prism([(LY0 - 0.018, z), (LY0, z), (LY0, z + 0.035)], x0 + 0.1, x1 - 0.1, "TN_Metal_Grey", plane="YZ")
    mb.rbox((x1 - 0.14, LY0 - 0.012, 0.95), (x1 - 0.05, LY0, 1.10), D, r=0.01, seg=1)
    mb.box(((x0 + x1) / 2 - 0.1, LY0 - 0.003, 1.35), ((x0 + x1) / 2 + 0.1, LY0, 1.52), "TN_Metal_Yellow")   # plaque danger, vierge
    return dict(leaves=1, usage="technique")


def st_armored(asm, w, h):
    """Porte blindée plaquée bois : judas, cornières, poignée longue."""
    fw = 0.07
    frame(asm, w, h, fw, "TN_Metal_Brown")
    x0, x1, zt = fw, w - fw, h - fw
    mb = leaf(asm, "L", x0, x1, "Butt_H100", zt)
    mb.box((x0, LY0, Z0), (x1, LY1, zt), "TN_Wood_Brown")
    for z in (0.35, 0.75, 1.15, 1.55, 1.95):
        if z < zt - 0.1:
            mb.box((x0 + 0.03, LY0 - 0.002, z), (x1 - 0.03, LY0 + 0.004, z + 0.01), "TN_Metal_Galva")
    mb.box((x1 - 0.045, LY0 - 0.012, Z0), (x1, LY0, zt), "TN_Metal_Brown")
    mb.dome(((x0 + x1) / 2, LY0, 1.52), 0.016, "TN_Metal_Brass", seg=8, steps=1)
    lever(asm, "Leaf_L", x1 - 0.09, mat="TN_Metal_Brass")
    mb.rbox((x1 - 0.115, LY0 - 0.012, 1.18), (x1 - 0.065, LY0, 1.28), "TN_Metal_Brass", r=0.012, seg=2)
    return dict(leaves=1, verrou="blinde")


def st_half_glazed(asm, w, h):
    """Porte de cuisine ou de cour : bois vert, petits carreaux en haut."""
    m_ = "TN_Wood_Green"
    fw = 0.06
    frame(asm, w, h, fw, m_)
    x0, x1, zt = fw, w - fw, h - fw
    mb = leaf(asm, "L", x0, x1, "Butt_H100", zt)
    c = 0.10
    for p, q in (((x0, Z0), (x1, 0.2)), ((x0, zt - c), (x1, zt)), ((x0, 0.2), (x0 + c, zt - c)), ((x1 - c, 0.2), (x1, zt - c)), ((x0 + c, 0.95), (x1 - c, 1.05))):
        mb.box((p[0], LY0, p[1]), (q[0], LY1, q[1]), m_)
    mb.box((x0 + c, LY0 + 0.015, 0.2), (x1 - c, LY1 - 0.015, 0.95), m_)
    mb.box((x0 + c + 0.05, LY0 + 0.003, 0.25), (x1 - c - 0.05, LY0 + 0.015, 0.90), m_)
    glass_in(asm, "Glass_L", x0 + c, 1.05, x1 - c, zt - c, "Leaf_L")
    for i in (1, 2):
        z = 1.05 + (zt - c - 1.05) * i / 3
        mb.box((x0 + c, LY0 + 0.004, z - 0.012), (x1 - c, LY1 - 0.004, z + 0.012), m_)
    mb.box((w / 2 - 0.012, LY0 + 0.005, 1.05), (w / 2 + 0.012, LY1 - 0.005, zt - c), m_)
    lever(asm, "Leaf_L", x1 - 0.05, mat=D)
    return dict(leaves=1)


STYLES = [
    ("ArchedBlue", st_arched_blue, ["D2", "D3"], ["entrance", "wood", "arched", "double", "studded", "identity"]),
    ("TallScroll", st_tall_scroll, ["D3"], ["entrance", "wood", "double", "wrought", "transom"]),
    ("IronFlower", st_iron_flower, ["D1"], ["entrance", "metal", "wrought", "glazed", "typical"]),
    ("WhiteLattice", st_white_lattice, ["D1"], ["entrance", "metal", "lattice", "glazed", "typical"]),
    ("SunDouble", st_sun_gate, ["D2"], ["entrance", "metal", "double", "wrought", "sun"]),
    ("ScrollDouble", st_scroll_double, ["D2", "D3"], ["entrance", "metal", "double", "wrought"]),
    ("PlankOld", st_plank_old, ["D1", "DR"], ["service", "wood", "old", "cheap"]),
    ("RoofSheet", st_roof_sheet, ["DR"], ["service", "metal", "roof_access", "cheap"]),
    ("LouvredBlue", st_louvred, ["D1", "D2"], ["entrance", "wood", "louvered", "double"]),
    ("HallGlazed", st_hall_glazed, ["D2", "D3"], ["entrance", "aluminium", "glazed", "double", "hall"]),
    ("Keyhole", st_keyhole, ["D2"], ["entrance", "wood", "horseshoe", "ceramic", "double", "identity"]),
    ("TechLouvre", st_tech_louvre, ["DR"], ["service", "metal", "technical"]),
    ("Armored", st_armored, ["D1"], ["entrance", "security", "wood"]),
    ("HalfGlazed", st_half_glazed, ["D1"], ["service", "wood", "glazed", "kitchen"]),
]


# --------------------------------------------------------------------------- #
# Seuils, marches, rampes, rideaux de porte, petits accessoires
# --------------------------------------------------------------------------- #
def marches(mb, W, n, mat, nez="TN_Marble_White", g=0.30, c=0.165, cotes=False, bleu=False):
    """n marches devant une porte ; pivot au pied du mur, sous le seuil fini à z = n * c."""
    for i in range(n):
        d = (n - i) * g
        e = (n - 1 - i) * g if cotes else 0.0
        mb.box((-e, -d, i * c), (W + e, 0 if i == n - 1 or cotes else -(n - i - 1) * g, (i + 1) * c - 0.03), mat)
        mb.box((-e - 0.015, -d - 0.02, (i + 1) * c - 0.03), (W + e + 0.015, 0 if i == n - 1 or cotes else -(n - i - 1) * g + 0.01, (i + 1) * c), nez)
        if bleu:
            mb.box((-e + 0.01, -d - 0.008, i * c + 0.01), (W + e - 0.01, -d, (i + 1) * c - 0.035), "TN_Tile_Deco")


def marches_rondes(mb, R, n, mat="TN_Tile_Cement"):
    c = 0.165
    for i in range(n):
        r = R + (n - 1 - i) * 0.3
        p = [(r * math.cos(PI + PI * k / 14), r * math.sin(PI + PI * k / 14)) for k in range(15)]
        mb.prism([(0, 0)] + p, i * c, (i + 1) * c, mat, plane="XY")


def rampe(mb, W=1.2, L=1.6, h=0.32):
    mb.prism([(0, 0), (0, h), (-0.3, h), (-0.3 - L, 0.0)], 0, W, "TN_Concrete", plane="YZ")
    for x in (0.04, W - 0.04):
        for y, z in ((-0.15, h), (-0.3 - L * 0.9, h * 0.1)):
            mb.tube((x, y, z), (x, y, z + 0.9), 0.02, "TN_Metal_Galva", step=0.4)
        mb.sweep([(x, 0.0, h + 0.9), (x, -0.2, h + 0.9), (x, -0.3 - L * 0.9, h * 0.1 + 0.9), (x, -0.3 - L * 1.02, h * 0.1 + 0.86)], 0.022, "TN_Metal_Galva", seg=8)


def escalier(mb, W=1.0, n=17, g=0.27, c=0.1765, rail=True):
    """Escalier droit extérieur le long d'un mur, monte vers +X, limon plein."""
    for i in range(n):
        x = i * g
        mb.box((x, -W, i * c + 0.0), (x + g + 0.02, 0, (i + 1) * c), "TN_Concrete")
        mb.box((x - 0.02, -W - 0.01, (i + 1) * c), (x + g, 0, (i + 1) * c + 0.02), "TN_Tile_Cement")
    L = n * g
    H = n * c
    mb.prism([(g, 0.0), (L, 0.0), (L, H - c), (g, 0.02)], -W + 0.03, -0.0, "TN_WallPaint")          # massif plein sous les marches
    if rail:
        for i in range(0, n + 1, 4):
            x = min(i, n - 1) * g + g / 2
            z = (min(i, n - 1) + 1) * c
            mb.tube((x, -W + 0.05, z), (x, -W + 0.05, z + 0.95), 0.016, "TN_Metal_Painted", step=0.5)
        a, b = (g / 2, -W + 0.05, c + 0.95), ((n - 1) * g + g / 2, -W + 0.05, H + 0.95)
        mb.tube(a, b, 0.022, "TN_Metal_Painted", step=0.6)
        mb.tube((a[0], a[1], a[2] - 0.45), (b[0], b[1], b[2] - 0.45), 0.012, "TN_Metal_Painted", step=0.6)


def rideau_tissu(mb, w=1.0, h=2.15, mat="TN_Fabric_Stripes"):
    from .aides import pli
    mb.cyl((-0.06, -0.05, h), (w + 0.06, -0.05, h), 0.012, "TN_Metal_Galva", seg=8)
    for x in (-0.04, w + 0.04):
        mb.box((x - 0.012, -0.06, h - 0.02), (x + 0.012, 0, h + 0.02), "TN_Metal_Galva")
    pli(mb, 0.0, w, 0.06, h, -0.05, mat, n=9, amp=0.025, lignes=5)


def rideau_perles(mb, w=0.9, h=2.1):
    """Rideau de lanières de plastique multicolores (épiceries, cafés)."""
    mb.box((-0.03, -0.05, h), (w + 0.03, -0.01, h + 0.04), "TN_Wood_Brown")
    mats = ("TN_Plastic_Blue", "TN_Plastic_White", "TN_Plastic_Red", "TN_Plastic_Yellow", "TN_Plastic_Green")
    n = 22
    for i in range(n):
        x = (i + 0.5) * w / n
        dy = 0.008 * math.sin(i * 2.4)
        mb.sheet(x - 0.014, x + 0.014, [(-0.03 + dy, h - (h - 0.06) * k / 4) for k in range(5)][::-1], mats[i % 5], stepx=0.05, thick=0.002)


def paillasson(mb, w=0.6, d=0.4):
    mb.box((-w / 2, -d, 0), (w / 2, 0, 0.018), "TN_Thatch")


def judas_sonnette(mb):
    mb.rbox((-0.03, -0.012, -0.045), (0.03, 0, 0.045), "TN_Plastic_White", r=0.012, seg=2)
    mb.dome((0, -0.012, 0), 0.012, "TN_Plastic_Black", h=0.006, seg=8, steps=1)


def build(kit):
    garde, ho = doors.STYLES, doors.build
    doors.STYLES = STYLES
    try:
        doors.build(kit)
    finally:
        doors.STYLES = garde
    from .neuf import Atelier, teintes
    s = Atelier(kit, "Steps", etages="rdc", collision="boxes")
    for n in (1, 2, 3, 4):
        for nom, m, kw in (("Plain", "TN_Concrete", dict(nez="TN_Concrete")), ("Zellige", "TN_Concrete", dict(nez="TN_Tile_Cement", bleu=True)), ("Terrazzo", "TN_Tile_Cement", dict(cotes=True))):
            for W in (1.2, 2.0):
                if (n == 4 and nom != "Plain") or (n == 1 and nom == "Terrazzo"):
                    continue
                s(f"{nom}_N{n}_W{int(W * 100)}", lambda mb, W=W, n=n, m=m, kw=kw: marches(mb, W, n, m, **kw), ["steps", "ground_only", "ground_prop"], width=W, steps=n, height=round(n * 0.165, 3), **(dict(couleurs=teintes("TN_Concrete", "TN_Marble_White", "TN_Stone_Cut", "TN_Granite", "TN_Tile_White")) if nom == "Plain" else {}))
    for n in (2, 3):
        s(f"Round_N{n}_R090", lambda mb, n=n: marches_rondes(mb, 0.9, n), ["steps", "round", "ground_only"], steps=n)
    s("Ramp_W120", rampe, ["ramp", "access", "ground_only"], collision="none")
    s("Stair_Straight_H300", escalier, ["stair", "exterior"], height=3.0, width=1.0)
    d = Atelier(kit, "Details", collision="none", etages="rdc")
    d("DoorCurtain", rideau_tissu, ["door_curtain", "fabric", "identity"], opening="D1", couleurs=teintes("TN_Fabric_Stripes", "TN_Fabric_Check", "TN_Fabric_Beige", "TN_Fabric_Blue", "TN_Fabric_Green"))
    d("DoorCurtain_Strips", rideau_perles, ["door_curtain", "plastic"], opening="D1")
    d("DoorMat", paillasson, ["doormat"])
    d("DoorBell", judas_sonnette, ["doorbell"])
