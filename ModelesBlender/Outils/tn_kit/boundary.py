"""Clôtures maçonnées et portails (ajout d'après les photos de référence : villas et immeubles tunisiens).

Murs de clôture (famille BoundaryWalls, catégorie Fences, préfixe Wall_) :
  segment de 2 m le long de +X, centré sur y = 0 (épaisseur 0.2 m), posé sur z = 0, pivot bas-gauche.
  Côté rue = -Y, côté parcelle = +Y. Muret + grille : structure (muret, poteaux, lisses) séparée du
  remplissage (barreaux subdivisés), comme les garde-corps.
Piliers (famille BoundaryWalls, préfixe Pillar_) : pivot au centre de la base ; ils encadrent les portails
  et terminent les murs.
Portails (famille Gates, catégorie Fences, préfixe Gate_) : pivot = bas-gauche de l'ouverture entre deux
  piliers, dans l'axe du mur (y = 0). Ils ouvrent vers la parcelle (+Y). Une seule version, ouverte par le moteur.
"""
import math

from .core import MB, rim_lock
from .garages import rot_about, build_family

WT = 0.2                 # épaisseur des murs de clôture
SEGL = 2.0               # longueur d'un segment
PLASTER, TRIM, STONE = "TN_WallPaint", "TN_Plaster_Trim", "TN_Stone"
TILE, DARK, PAINT, GALVA = "TN_Tile_Roof_Green", "TN_Metal_Dark", "TN_Metal_Painted", "TN_Metal_Galva"

# Ouvertures des portails (largeur entre piliers x hauteur)
GATE_OPENINGS = {
    "GP100x200": dict(w=1.0, h=2.0),     # portillon piéton
    "GD300x200": dict(w=3.0, h=2.0),     # portail double (voiture)
    "GS350x180": dict(w=3.5, h=1.8),     # portail coulissant
}


# --------------------------------------------------------------------------- #
# Murs de clôture
# --------------------------------------------------------------------------- #
def _coping(mb, L, z, over=0.03, hh=0.06):
    mb.box((0, -WT / 2 - over, z), (L, WT / 2 + over, z + hh), TRIM)


def wall_plaster(mb, h, L=SEGL):
    mb.box((0, -WT / 2, 0), (L, WT / 2, h), PLASTER)
    mb.box((0, -WT / 2 - 0.015, 0), (L, WT / 2 + 0.015, 0.25), PLASTER)        # soubassement
    _coping(mb, L, h)


def wall_tile_coping(mb, h=1.9, L=SEGL):
    """Mur enduit à chaperon de tuiles canal (deux versants) : très courant autour des villas."""
    mb.box((0, -WT / 2, 0), (L, WT / 2, h), PLASTER)
    ov, rise = 0.07, 0.12
    mb.prism([(-WT / 2 - ov, h), (WT / 2 + ov, h), (0.0, h + rise)], 0.0, L, TILE, plane="YZ")
    n = max(2, round(L / 0.13))
    for i in range(n):
        x = (i + 0.5) * L / n
        for s in (-1, 1):                                                         # tuiles des deux versants
            mb.cyl((x, s * (WT / 2 + ov), h + 0.01), (x, 0.0, h + rise + 0.01), 0.065, TILE, seg=6)
    mb.cyl((0, 0, h + rise + 0.03), (L, 0, h + rise + 0.03), 0.06, TILE, seg=6)  # faîtière


def wall_stone(mb, h=1.2, L=SEGL):
    """Muret à parement de moellons (les deux faces), couvertine enduite."""
    mb.box((0, -WT / 2 + 0.03, 0), (L, WT / 2 - 0.03, h), "TN_Concrete")
    widths = [(0.42, 0.55, 0.38, 0.6), (0.5, 0.36, 0.62, 0.45), (0.35, 0.58, 0.47, 0.52), (0.6, 0.4, 0.5, 0.44)]
    rows = max(1, round(h / 0.3))
    rh = h / rows
    for side in (-1, 1):
        for r in range(rows):
            row = widths[(r + (side > 0)) % len(widths)]
            x, k = 0.0, 0
            while x < L - 1e-6:
                x1 = min(L, x + row[k % len(row)])
                if L - x1 < 0.15:
                    x1 = L
                proud = 0.03 + 0.01 * ((k + r) % 3)
                y0, y1 = (-WT / 2 - proud + 0.03, -WT / 2 + 0.03) if side < 0 else (WT / 2 - 0.03, WT / 2 + proud - 0.03)
                mb.box((x + 0.008, y0, r * rh + 0.008), (x1 - 0.008, y1, (r + 1) * rh - 0.008), STONE)
                x, k = x1, k + 1
    _coping(mb, L, h, over=0.05, hh=0.07)


def lowwall_rail(S, I, L=SEGL, hw=0.8, hr=1.0):
    """Muret enduit surmonté d'une grille : S = muret, poteaux, lisses ; I = barreaux."""
    S.box((0, -WT / 2, 0), (L, WT / 2, hw), PLASTER)
    _coping(S, L, hw)
    zt = hw + 0.06
    for x in (0.0, L - 0.04):                                                    # poteaux
        S.box((x, -0.02, zt), (x + 0.04, 0.02, zt + hr), DARK)
    S.box((0, -0.02, zt + hr - 0.04), (L, 0.02, zt + hr), DARK)                  # lisse haute
    S.box((0, -0.015, zt + 0.06), (L, 0.015, zt + 0.1), DARK)                    # lisse basse
    n = round((L - 0.04) / 0.12)
    for i in range(1, n):
        x = 0.02 + i * (L - 0.04) / n
        I.rod((x, 0, zt), (x, 0, zt + hr - 0.04), 0.016, 0.016, DARK)
        I.cyl((x, 0, zt + hr), (x, 0, zt + hr + 0.08), 0.012, DARK, seg=6)        # pointe de lance


# --------------------------------------------------------------------------- #
# Piliers
# --------------------------------------------------------------------------- #
def pillar(mb, kind, h):
    s = 0.4
    if kind == "Stone":
        mb.box((-s / 2 + 0.03, -s / 2 + 0.03, 0), (s / 2 - 0.03, s / 2 - 0.03, h), "TN_Concrete")
        n = round(h / 0.25)
        for r in range(n):
            z0, z1 = r * h / n + 0.008, (r + 1) * h / n - 0.008
            e = 0.0 if r % 2 else 0.02
            mb.box((-s / 2 - e, -s / 2 - e, z0), (s / 2 + e, s / 2 + e, z1), STONE)
    else:
        mb.box((-s / 2, -s / 2, 0), (s / 2, s / 2, h), PLASTER)
    c = s / 2 + 0.05
    mb.box((-c, -c, h), (c, c, h + 0.08), TRIM)                                   # chapeau
    if kind == "TileCap":
        r = c + 0.04
        mb.prism([(-r, -r), (r, -r), (r, r), (-r, r)], h + 0.08, h + 0.1, TILE, plane="XY")
        _pyramid(mb, r, h + 0.1, 0.28, TILE)                                     # toiture de tuiles
    elif kind == "Plaster":
        _pyramid(mb, c - 0.06, h + 0.08, 0.1, TRIM)
    elif kind == "Lamp":
        mb.box((-0.12, -0.12, h + 0.08), (0.12, 0.12, h + 0.12), DARK)
        mb.box((-0.1, -0.1, h + 0.12), (0.1, 0.1, h + 0.4), "TN_Light_Emissive")
        _pyramid(mb, 0.14, h + 0.4, 0.12, DARK)


def _pyramid(mb, r, z0, hh, mat):
    """Pyramide à base carrée (côté 2r) posée en z0 : révolution à 4 segments tournée de 45°."""
    with mb.at(rz=45):
        mb.lathe([(r * math.sqrt(2), z0), (1e-4, z0 + hh)], mat, seg=4, smooth=False, cap1=False)


# --------------------------------------------------------------------------- #
# Portails
# --------------------------------------------------------------------------- #
def _gonds(asm, xs, zs):
    g = asm.part("Gonds", collision=None)
    for x in xs:
        for z in zs:
            g.box((x - 0.01, -0.03, z - 0.04), (x + 0.01, 0.03, z - 0.02), DARK)
            g.cyl((x, 0.0, z - 0.02), (x, 0.0, z + 0.04), 0.008, DARK, seg=6)


def _leaf(asm, name, a, b, h, hinge_x, side, style, damaged=False, parent=None):
    """Vantail de portail entre x = a et x = b, épaisseur centrée sur y = 0.
    style : Bars (barreaux + tôle basse), Sheet (tôle pleine + frise de barreaux), Pattern (losanges)."""
    mo = dict(type="hinge", axis="Z", min=0, max=100) if side == "L" else \
        dict(type="hinge", axis="Z", min=-100, max=0)
    lf = asm.part(name, pivot=(hinge_x, 0.0, 0.05), motion=mo, parent=parent)
    fw, z0, z1 = 0.05, 0.05, h - 0.02
    for c in (((a, -0.02, z0), (b, 0.02, z0 + fw)), ((a, -0.02, z1 - fw), (b, 0.02, z1)),
              ((a, -0.02, z0), (a + fw, 0.02, z1)), ((b - fw, -0.02, z0), (b, 0.02, z1))):
        lf.box(*c, DARK)
    for z in (0.3, h - 0.35):                                                     # paumelles
        lf.cyl((hinge_x, 0.0, z), (hinge_x, 0.0, z + 0.1), 0.016, DARK, seg=8)
    inf = asm.part(name.replace("Leaf", "Infill"), pivot=(a + fw, 0.0, z0 + fw), parent=name, collision=None)
    xa, xb = a + fw, b - fw
    if style in ("Bars", "Sheet"):
        zs = 0.75 if style == "Bars" else h - 0.45
        inf.box((xa, -0.004, z0 + fw), (xb, 0.004, zs), PAINT)                    # tôle
        lf.box((xa, -0.018, zs), (xb, 0.018, zs + 0.04), DARK)                    # traverse
        n = max(2, round((xb - xa) / 0.11))
        for i in range(1, n):
            if damaged and i % 4 == 1:
                continue
            x = xa + i * (xb - xa) / n
            inf.rod((x, 0, zs + 0.04), (x, 0, z1 - fw), 0.016, 0.016, DARK, step=0.25)
    else:  # Pattern : losanges en fer plat sur toute la hauteur
        nx = max(2, round((xb - xa) / 0.3))
        dx = (xb - xa) / nx
        nz = max(2, round((z1 - fw - z0 - fw) / 0.4))
        dz = (z1 - fw - z0 - fw) / nz
        for i in range(nx):
            for j in range(nz):
                cx, cz = xa + (i + 0.5) * dx, z0 + fw + (j + 0.5) * dz
                pts = [(cx - dx / 2, cz), (cx, cz + dz / 2), (cx + dx / 2, cz), (cx, cz - dz / 2), (cx - dx / 2, cz)]
                for p, q in zip(pts, pts[1:]):
                    inf.rod((p[0], 0, p[1]), (q[0], 0, q[1]), 0.022, 0.008, DARK)
        inf.box((xa, -0.004, z0 + fw), (xb, 0.004, z0 + 0.35), PAINT)
    return lf


def _swing_gate(asm, w, h, state, style, leaves):
    _gonds(asm, (0.0, w) if leaves == 2 else (0.0,), (0.3, h - 0.35))
    dam = state == "Damaged"
    if leaves == 1:
        _leaf(asm, "Leaf", 0.01, w - 0.01, h, 0.0, "L", style, dam)
        lk = asm.part("Lock", pivot=(w - 0.08, -0.02, 1.0), parent="Leaf", collision=None)
        rim_lock(lk, w - 0.14, w - 0.03, 0.95, 1.12, -0.02, -0.05, DARK)
        names = [("Leaf", 0.0, 1, w)]
    else:
        m = w / 2
        _leaf(asm, "Leaf_L", 0.01, m - 0.005, h, 0.0, "L", style, dam)
        _leaf(asm, "Leaf_R", m + 0.005, w - 0.01, h, w, "R", style, dam)
        lk = asm.part("Lock", pivot=(m + 0.05, -0.02, 1.0), parent="Leaf_R", collision=None)
        rim_lock(lk, m + 0.02, m + 0.12, 0.95, 1.12, -0.02, -0.05, DARK, lever_dir=1)
        sb = asm.part("DropBolt", pivot=(m - 0.06, -0.03, 0.05), parent="Leaf_L", collision=None,
                      motion=dict(type="slide", axis="Z", min=0, max=0.08, note="verrou de sol"))
        sb.cyl((m - 0.06, -0.03, 0.02), (m - 0.06, -0.03, 0.6), 0.008, GALVA, seg=10)
        sb.sweep([(m - 0.06, -0.03, 0.5), (m - 0.06, -0.05, 0.5), (m - 0.045, -0.06, 0.5)], 0.006, GALVA, seg=8)
        names = [("Leaf_L", 0.0, 1, w / 2), ("Leaf_R", w, -1, w / 2)]
    poses, drop = {}, set()
    ang = {"HalfOpen": 45, "Open": 95}.get(state)
    boxes = [((0.0, -0.04, 0.0), (w, 0.04, h))]                     # fermé : bouche l'ouverture
    if ang:
        boxes = []
        for n, hx, s, L in names:
            poses[n] = rot_about((hx, 0, 0), "Z", s * ang)
            ex, ey = hx + s * L * math.cos(math.radians(ang)), L * math.sin(math.radians(ang))
            boxes.append(((min(hx, ex) - 0.03, -0.03, 0.0), (max(hx, ex) + 0.03, ey + 0.03, h)))
    if dam:
        n, hx, s, L = names[0]
        poses[n] = rot_about((hx, 0, h - 0.35), "Y", s * 1.8) @ rot_about((hx, 0, 0), "Z", s * 12)   # affaissé
        drop = {"Lock"}
        boxes = [((0.0, -0.04, 0.0), (w, 0.04 + L * math.sin(math.radians(12)), h))]
    return (dict(leaves=leaves, infill=style, opens="toward +Y (property side)"),
            dict(poses=poses, drop=drop, collision_boxes=boxes))


def st_pedestrian_bars(asm, w, h, state=None):
    return _swing_gate(asm, w, h, state, "Bars", 1)


def st_pedestrian_pattern(asm, w, h, state=None):
    return _swing_gate(asm, w, h, state, "Pattern", 1)


def st_double_bars(asm, w, h, state=None):
    return _swing_gate(asm, w, h, state, "Bars", 2)


def st_double_sheet(asm, w, h, state=None):
    return _swing_gate(asm, w, h, state, "Sheet", 2)


def st_sliding(asm, w, h, state=None):
    """Portail coulissant sur rail au sol : il glisse vers -X derrière le mur (côté parcelle, y = +0.18)."""
    y = 0.18
    r = asm.part("Rail", collision=None)
    r.box((-w - 0.2, y - 0.02, 0), (w + 0.1, y + 0.02, 0.025), GALVA)
    gd = asm.part("Guide", collision=None)                                       # guide haut sur le pilier
    gd.box((-0.25, y - 0.06, h - 0.05), (0.0, y + 0.06, h + 0.05), DARK)
    lf = asm.part("Leaf", pivot=(0.0, y, 0.05), motion=dict(type="slide", axis="X", min=-w, max=0))
    fw, z0, z1 = 0.06, 0.06, h - 0.02
    for c in (((0.0, y - 0.025, z0), (w, y + 0.025, z0 + fw)), ((0.0, y - 0.025, z1 - fw), (w, y + 0.025, z1)),
              ((0.0, y - 0.025, z0), (fw, y + 0.025, z1)), ((w - fw, y - 0.025, z0), (w, y + 0.025, z1))):
        lf.box(*c, DARK)
    for x in (0.4, w - 0.4):                                                      # galets
        lf.cyl((x, y - 0.03, 0.04), (x, y + 0.03, 0.04), 0.035, GALVA, seg=10)
    inf = asm.part("Infill", pivot=(fw, y, z0 + fw), parent="Leaf", collision=None)
    n = round((w - 2 * fw) / 0.12)
    dam = state == "Damaged"
    for i in range(1, n):
        if dam and i % 5 == 2:
            continue
        x = fw + i * (w - 2 * fw) / n
        inf.rod((x, y, z0 + fw), (x, y, z1 - fw), 0.02, 0.02, DARK, step=0.25)
    poses = {}
    t = {"HalfOpen": 0.5, "Open": 0.95}.get(state, 0.0)
    if t:
        from mathutils import Matrix
        poses["Leaf"] = Matrix.Translation((-w * t, 0, 0))
    if dam:
        poses["Leaf"] = rot_about((w, y, 0.05), "Y", -0.8)                        # sorti du rail
    boxes = [((-w * t, y - 0.05, 0.0), (w * (1 - t), y + 0.05, h))]
    return (dict(leaves=1, infill="Bars", opens="slides toward -X, behind the wall"),
            dict(poses=poses, collision_boxes=boxes))


GATE_STYLES = [
    ("PedestrianBars", st_pedestrian_bars, ["GP100x200"], ["gate", "pedestrian", "portillon", "bars"]),
    ("PedestrianPattern", st_pedestrian_pattern, ["GP100x200"], ["gate", "pedestrian", "portillon", "pattern"]),
    ("DoubleBars", st_double_bars, ["GD300x200"], ["gate", "double", "car", "bars", "typical"]),
    ("DoubleSheet", st_double_sheet, ["GD300x200"], ["gate", "double", "car", "sheet", "privacy"]),
    ("Sliding", st_sliding, ["GS350x180"], ["gate", "sliding", "car", "coulissant"]),
]


def build(kit):
    from .assembly import add_parties
    for name, fn, h in (("Plaster_H180", lambda mb: wall_plaster(mb, 1.8), 1.86),
                        ("Plaster_H120", lambda mb: wall_plaster(mb, 1.2), 1.26),
                        ("TileCoping_H200", wall_tile_coping, 2.05),
                        ("Stone_H120", wall_stone, 1.27)):
        mb = MB()
        fn(mb)
        kit.add("BoundaryWalls", f"{name}_W200", mb, tags=["boundary", "wall", "cloture", name.split("_")[0].lower()],
                meta=dict(length=SEGL, thickness=WT, height=h, tileable=True, street_side="-Y"))
    S, I = MB(), MB()
    lowwall_rail(S, I)
    meta = dict(length=SEGL, thickness=WT, height=1.94, tileable=True, street_side="-Y")
    add_parties(kit, "BoundaryWalls", "LowWallRail_W200", S, I, tags=["boundary", "railing"], meta=meta)
    for kind, h in (("Plaster", 2.0), ("Stone", 1.4), ("TileCap", 2.1), ("Lamp", 1.9)):
        mb = MB()
        pillar(mb, kind, h)
        kit.add("BoundaryWalls", f"Pillar_{kind}_H{round(h * 100)}", mb,
                tags=["boundary", "pillar", "gate_post", kind.lower()],
                meta=dict(size=0.4, height=h, pivot="center of base"))
    build_family(kit, "Gates", GATE_STYLES, interior_depth=0.0, openings=GATE_OPENINGS)
