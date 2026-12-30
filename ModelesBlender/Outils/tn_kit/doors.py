"""Portes d'entrée (phase 4) : pièces séparées, pivots sur les gonds, charnières réutilisables.

Repère commun (identique aux fenêtres) : pivot de l'asset = bas-gauche de l'ouverture, sur la face
extérieure du mur (y = 0) ; le mur s'étend vers +Y (intérieur) jusqu'à T = 0.25 m.

Pièces (selon le style) :
  Sill        seuil en pierre (fixe)
  Frame       dormant (fixe) ; montants, traverse haute ou arc
  Leaf_L/_R   vantaux : pivot sur l'AXE DES GONDS (face intérieure du vantail, en bas)
  Wicket      portillon (khoukha) dans un vantail : enfant du vantail, ses propres gonds
  Hinge_*     charnières : maillages PARTAGÉS des assets DOOR_Hinge_* (enfants du dormant)
  Handle_*    béquilles (enfants de leur vantail), mouvement : appui sur la béquille
  Glass_*     vitres (maillages partagés WIN_Glass_*), enfants de leur vantail ou du châssis fixe
  Transom / Sidelight  imposte et panneau latéral fixes
  Surround / Infill    encadrement mouluré ou en pierre, écoinçons d'arc (décor fixe, sans collision)
  Interior    petite boîte de fond intérieure (M_Interior), derrière le mur

Mouvements (tn_motion, repère Blender, degrés) : + autour de Z = ouverture vers l'intérieur (+Y).
"""
import math

from mathutils import Matrix

from .core import MB, OPENINGS, T, arc_points, arch_infill
from .assembly import Assembly, add_assembly
from . import glazing, windows

DY0, DY1 = 0.05, 0.17      # profondeur du dormant
LY0, LY1 = 0.09, 0.14      # épaisseur des vantaux
LYM = (LY0 + LY1) / 2
Z0 = 0.025                 # dessous des vantaux (jeu au-dessus du seuil)
OPEN = 95                  # ouverture maximale des vantaux (degrés)
SAG = 1.5                  # affaissement d'un vantail endommagé (degrés, autour du gond haut)
AJAR = 16                  # vantail endommagé resté entrouvert (serrure arrachée), degrés

# Charnières réutilisables : (hauteur, rayon du nœud, matériau)
HINGES = {
    "Butt_H100": (0.10, 0.008, "TN_Metal_Galva"),
    "Heavy_H140": (0.14, 0.012, "TN_Metal_Dark"),
    "Small_H080": (0.08, 0.006, "TN_Metal_Dark"),
}


# --------------------------------------------------------------------------- #
# Charnières
# --------------------------------------------------------------------------- #
def hinge_geo(mb, kind):
    """Charnière à nœud : pivot sur l'axe, en bas. Aile du vantail vers +X, aile du dormant vers -X
    (pour un vantail ferré à droite, la pièce est tournée de 180° autour de Z)."""
    hh, r, mat = HINGES[kind]
    mb.cyl((0, 0, 0.0), (0, 0, hh), r, mat, seg=8)
    pl = 0.03 + 2 * r
    mb.box((r * 0.6, -0.002, 0.006), (r * 0.6 + pl, 0.002, hh - 0.006), mat)
    mb.box((-r * 0.6 - pl, -0.002, 0.006), (-r * 0.6, 0.002, hh - 0.006), mat)


def add_hinges(asm, side, x_axis, z0, z1, kind="Butt_H100", parent="Frame", prefix=""):
    hh = HINGES[kind][0]
    zs = [z0 + 0.18, z1 - 0.18 - hh]
    if z1 - z0 > 1.4:
        zs.insert(1, (z0 + z1) / 2 - hh / 2)
    for i, z in enumerate(zs, start=1):
        asm.shared(f"Hinge_{prefix}{side}{i}", f"DOOR_Hinge_{kind}", lambda g, k=kind: hinge_geo(g, k),
                   pivot=(x_axis, LY1, z), parent=parent, rot_z=0.0 if side == "L" else 180.0)


# --------------------------------------------------------------------------- #
# Pièces de base
# --------------------------------------------------------------------------- #
def threshold(asm, w):
    asm.part("Sill").box((-0.05, -0.08, -0.02), (w + 0.05, DY1, 0.02), "TN_Stone")


def frame(asm, w, h, fw, mat, sill=True, head=True, arch=None):
    """Dormant : deux montants + traverse haute, ou arc (arch = (centre_x, naissance, rayon))."""
    if sill:
        threshold(asm, w)
    top = h - fw if head and not arch else (arch[1] if arch else h)
    boxes = [((0, DY0 - 0.01, 0), (fw, DY1 + 0.01, top)), ((w - fw, DY0 - 0.01, 0), (w, DY1 + 0.01, top))]
    if head and not arch:
        boxes.append(((0, DY0 - 0.01, h - fw), (w, DY1 + 0.01, h)))
    mb = asm.part("Frame", collision=lambda b=boxes: b)
    mb.box((0, DY0, 0), (fw, DY1, top), mat)
    mb.box((w - fw, DY0, 0), (w, DY1, top), mat)
    if head and not arch:
        mb.box((0, DY0, h - fw), (w, DY1, h), mat)
    if arch:
        cx, spring, r = arch
        pts = arc_points(cx, spring, r - fw / 2, 180, 0, 16)
        for a, b in zip(pts, pts[1:]):
            mb.beam((a[0], (DY0 + DY1) / 2, a[1]), (b[0], (DY0 + DY1) / 2, b[1]), fw, DY1 - DY0, mat)
    return mb


def leaf(asm, side, x0, x1, hinge="Butt_H100", top=None, parent=None, name=None, z0=Z0):
    """Nouveau vantail ferré côté side ('L' : gond en x0 ; 'R' : gond en x1)."""
    name = name or f"Leaf_{side}"
    hx = x0 if side == "L" else x1
    motion = dict(type="hinge", axis="Z", min=0, max=OPEN) if side == "L" else \
        dict(type="hinge", axis="Z", min=-OPEN, max=0)
    mb = asm.part(name, pivot=(hx, LY1, z0), parent=parent, motion=motion)
    if hinge and top is not None:
        add_hinges(asm, side, hx, z0, top, hinge, parent=parent or "Frame",
                   prefix="" if name.startswith("Leaf") else name + "_")
    return mb


def lever(asm, leaf_name, x, z=1.0, toward=-1, mat="TN_Metal_Galva", suffix=None):
    """Béquilles intérieure et extérieure sur un même carré, rosaces, entrée de clé.
    toward : sens de la béquille (-1 = vers -X). Mouvement : appui (rotation autour de Y)."""
    rng = (-40, 0) if toward < 0 else (0, 40)
    name = "Handle_" + (suffix or leaf_name.split("_", 1)[1])
    mb = asm.part(name, pivot=(x, LYM, z), parent=leaf_name, collision=None,
                  motion=dict(type="hinge", axis="Y", min=rng[0], max=rng[1]))
    t = toward
    for yf, s in ((LY0, -1), (LY1, 1)):
        # rosace ronde à bord adouci, col, béquille cintrée à bout retourné, entrée de clé arrondie
        with mb.xf(mb._frame_to((x, yf, z), (x, yf + s, z))[0]):
            mb.lathe([(0.026, 0.0), (0.026, 0.004), (0.022, 0.008), (0.010, 0.009)], mat, seg=12)
            mb.lathe([(0.0085, 0.009), (0.0085, 0.036), (0.0105, 0.040), (0.0105, 0.046)], mat, seg=8,
                     cap0=False)
        yc = yf + s * 0.044
        mb.sweep([(x, yc, z), (x + t * 0.015, yc + s * 0.002, z), (x + t * 0.05, yc + s * 0.001, z - 0.001),
                  (x + t * 0.095, yc - s * 0.003, z - 0.003), (x + t * 0.125, yc - s * 0.010, z - 0.005),
                  (x + t * 0.137, yc - s * 0.020, z - 0.006)], 0.0095, mat, seg=7, r_end=0.0085)
        a4, b4 = sorted((yf, yf + s * 0.005))
        mb.rbox((x - 0.013, a4, z - 0.115), (x + 0.013, b4, z - 0.055), mat, r=0.012, seg=4)
        mb.rbox((x - 0.0025, yf + s * 0.0055, z - 0.095), (x + 0.0025, yf + s * 0.006, z - 0.075),
                "TN_Metal_Dark", r=0.0024, seg=2)                                   # trou de serrure
    return name


def knocker(mb, x, z, y=LY0, r=0.06, mat="TN_Metal_Dark"):
    """Heurtoir : anneau torique suspendu à un piton sur platine ronde, butoir bombé en bas."""
    rc = 0.007
    ring = [(x + r * math.sin(2 * math.pi * i / 24), y - 0.03, z + r * math.cos(2 * math.pi * i / 24))
            for i in range(24)]
    mb.sweep(ring, rc, mat, seg=6, closed=True)
    with mb.xf(mb._frame_to((x, y, z + r), (x, y - 1, z + r))[0]):
        mb.lathe([(0.03, 0.0), (0.03, 0.004), (0.024, 0.008), (0.012, 0.010)], mat, seg=10)
    mb.cyl((x, y - 0.008, z + r), (x, y - 0.03, z + r), 0.008, mat, seg=10)          # piton
    mb.cyl((x - 0.016, y - 0.03, z + r), (x + 0.016, y - 0.03, z + r), 0.009, mat, seg=10)  # axe
    mb.dome((x, y, z - r - 0.005), 0.014, mat, normal=(0, -1, 0), h=0.012, seg=10)  # butoir


def studs(mb, pts, step=0.14, s=0.03, y=LY0, mat="TN_Metal_Dark"):
    """Clous décoratifs (têtes rondes bombées) le long d'une ligne brisée."""
    for (ax, az), (bx, bz) in zip(pts, pts[1:]):
        L = ((bx - ax) ** 2 + (bz - az) ** 2) ** 0.5
        n = max(1, round(L / step))
        for i in range(n):
            t = i / n
            x, z = ax + (bx - ax) * t, az + (bz - az) * t
            mb.dome((x, y, z), s * 0.55, mat, normal=(0, -1, 0), h=0.014, seg=6, steps=1)  # clou à tête bombée, léger : une porte en porte cent trente


def panneau(mb, x0, x1, z0, z1, y, e, mat, biais=0.016):
    """Panneau en relief à plate-bande : la face avant est plus petite, les quatre bords descendent en pente et accrochent la lumière."""
    b = min(biais, (x1 - x0) * 0.2, (z1 - z0) * 0.2)
    mb.raw([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1), (x0 + b, y - e, z0 + b), (x1 - b, y - e, z0 + b), (x1 - b, y - e, z1 - b), (x0 + b, y - e, z1 - b)],
           [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], [mat] * 5)


def raised_panels(mb, x0, x1, z0, z1, cols, rows, mat, margin=0.1, gap=0.12, both=True):
    pw = (x1 - x0 - margin * (cols + 1)) / cols
    ph = (z1 - z0 - gap * (rows + 1)) / rows
    for c in range(cols):
        for r in range(rows):
            px = x0 + margin + c * (pw + margin)
            pz = z0 + gap + r * (ph + gap)
            panneau(mb, px, px + pw, pz, pz + ph, LY0, 0.012, mat)
            if both:
                mb.box((px, LY1, pz), (px + pw, LY1 + 0.01, pz + ph), mat)


def arch_top(x, cx, spring, r):
    return spring + math.sqrt(max(0.0, r * r - (x - cx) ** 2))


def arched_planks(mb, x0, x1, z0, cx, spring, r, n, mat, gap=0.004):
    """Planches verticales dont le haut suit l'arc (prismes convexes, sans dépasser l'arc)."""
    pw = (x1 - x0) / n
    for i in range(n):
        a, b = x0 + i * pw + gap / 2, x0 + (i + 1) * pw - gap / 2
        k = 4
        top = [(b - (b - a) * j / k, arch_top(b - (b - a) * j / k, cx, spring, r)) for j in range(k + 1)]
        mb.prism([(a, z0), (b, z0)] + top, LY0, LY1, mat)


def sash_rails(mb, x0, z0, x1, z1, fw, mat):
    windows.sash_geo(mb, x0, z0, x1, z1, LY0, LY1, fw, mat)


def glass_in(asm, name, x0, z0, x1, z1, parent, y=LYM):
    windows.add_glass(asm, name, x0, z0, x1, z1, y, parent)


# --------------------------------------------------------------------------- #
# Vantaux types
# --------------------------------------------------------------------------- #
def metal_leaf(asm, side, x0, x1, top, glazed_from=1.1, hinge="Butt_H100"):
    """Vantail en acier : soubassement nervuré, partie haute vitrée protégée par un barreaudage."""
    m = "TN_Metal_Painted"
    fw = 0.06
    name = f"Leaf_{side}"
    mb = leaf(asm, side, x0, x1, hinge, top)
    mb.box((x0, LY0, Z0), (x1, LY1, Z0 + fw), m)
    mb.box((x0, LY0, top - fw), (x1, LY1, top), m)
    mb.box((x0, LY0, Z0 + fw), (x0 + fw, LY1, top - fw), m)
    mb.box((x1 - fw, LY0, Z0 + fw), (x1, LY1, top - fw), m)
    mb.box((x0 + fw, LY0, glazed_from - 0.03), (x1 - fw, LY1, glazed_from + 0.03), m)
    mb.box((x0 + fw, LY0 + 0.015, Z0 + fw), (x1 - fw, LY1 - 0.015, glazed_from - 0.03), m)
    z = 0.16
    while z < glazed_from - 0.1:
        mb.box((x0 + fw + 0.03, LY0 - 0.012, z), (x1 - fw - 0.03, LY0 + 0.016, z + 0.03), m)
        mb.box((x0 + fw + 0.03, LY1 - 0.016, z), (x1 - fw - 0.03, LY1 + 0.012, z + 0.03), m)
        z += 0.14
    gx0, gx1, gz0, gz1 = x0 + fw, x1 - fw, glazed_from + 0.03, top - fw
    glass_in(asm, "Glass_" + side, gx0, gz0, gx1, gz1, name)
    n = max(3, int((gx1 - gx0) / 0.1))
    for i in range(1, n):
        x = gx0 + i * (gx1 - gx0) / n
        mb.box((x - 0.007, LY0 - 0.02, gz0), (x + 0.007, LY0 - 0.006, gz1), "TN_Metal_Dark")
    cx, cz = (gx0 + gx1) / 2, (gz0 + gz1) / 2
    rx, rz = (gx1 - gx0) * 0.35, (gz1 - gz0) * 0.3
    pts = [(cx - rx, cz), (cx, cz + rz), (cx + rx, cz), (cx, cz - rz), (cx - rx, cz)]
    for a, b in zip(pts, pts[1:]):
        mb.beam((a[0], LY0 - 0.025, a[1]), (b[0], LY0 - 0.025, b[1]), 0.016, 0.012, "TN_Metal_Dark")
    return name


def wood_panel_leaf(asm, side, x0, x1, top, cols=2, rows=3, hinge="Butt_H100", mat="TN_Wood"):
    mb = leaf(asm, side, x0, x1, hinge, top)
    mb.box((x0, LY0, Z0), (x1, LY1, top), mat)
    raised_panels(mb, x0, x1, Z0, top, cols, rows, mat)
    return f"Leaf_{side}"


# --------------------------------------------------------------------------- #
# Styles (asm, w, h) -> méta supplémentaires
# --------------------------------------------------------------------------- #
def st_panel_wood(asm, w, h):
    fw = 0.06
    frame(asm, w, h, fw, "TN_Wood_Dark")
    wood_panel_leaf(asm, "L", fw, w - fw, h - fw)
    lever(asm, "Leaf_L", w - fw - 0.08)
    return dict(leaves=1)


def st_metal_grille(asm, w, h):
    fw = 0.06
    frame(asm, w, h, fw, "TN_Metal_Painted")
    metal_leaf(asm, "L", fw, w - fw, h - fw)
    lever(asm, "Leaf_L", w - fw - 0.08)
    return dict(leaves=1)


def st_metal_double(asm, w, h):
    fw = 0.06
    frame(asm, w, h, fw, "TN_Metal_Painted")
    zt = h - 0.42
    tr = asm.part("Transom", collision=lambda: [((fw, DY0, zt - 0.04), (w - fw, DY1, h - fw))])
    tr.box((fw, DY0, zt - 0.04), (w - fw, DY1, zt), "TN_Metal_Painted")
    glass_in(asm, "Glass_T", fw, zt, w - fw, h - fw, "Transom", y=0.11)
    n = int((w - 2 * fw) / 0.1)
    for i in range(1, n):
        x = fw + i * (w - 2 * fw) / n
        tr.box((x - 0.007, 0.07, zt), (x + 0.007, 0.085, h - fw), "TN_Metal_Dark")
    m = w / 2
    metal_leaf(asm, "L", fw, m - 0.003, zt - 0.04, glazed_from=1.0)
    metal_leaf(asm, "R", m + 0.003, w - fw, zt - 0.04, glazed_from=1.0)
    lever(asm, "Leaf_R", m + 0.08, toward=1)
    return dict(leaves=2)


def st_glazed_alu(asm, w, h):
    fw, sfw = 0.06, 0.08
    frame(asm, w, h, fw, "TN_Alu_Frame")
    x0, x1, top = fw, w - fw, h - fw
    mb = leaf(asm, "L", x0, x1, "Butt_H100", top)
    sash_rails(mb, x0, Z0, x1, top, sfw, "TN_Alu_Frame")
    mb.box((x0 + sfw, LY0, 0.95), (x1 - sfw, LY1, 1.05), "TN_Alu_Frame")
    glass_in(asm, "Glass_L", x0 + sfw, Z0 + sfw, x1 - sfw, 0.95, "Leaf_L")
    glass_in(asm, "Glass_L2", x0 + sfw, 1.05, x1 - sfw, top - sfw, "Leaf_L")
    lever(asm, "Leaf_L", x1 - 0.05, mat="TN_Alu_Frame")
    return dict(leaves=1)


def surround_classic(asm, w, h):
    s = asm.part("Surround", collision=None)
    st = "TN_Stone"
    s.box((-0.25, -0.05, 0), (0, 0, h), st)
    s.box((w, -0.05, 0), (w + 0.25, 0, h), st)
    s.box((-0.32, -0.06, h), (w + 0.32, 0, h + 0.28), st)
    s.box((-0.38, -0.11, h + 0.28), (w + 0.38, 0, h + 0.36), st)


def st_deco_surround(asm, w, h):
    st_panel_wood(asm, w, h)
    surround_classic(asm, w, h)
    return dict(leaves=1, overhang_x=0.38, overhang_top=0.36)


def st_traditional(asm, w, h):
    """Porte traditionnelle cintrée à deux vantaux, cloutée, encadrement en pierre."""
    fw = 0.06
    r = w / 2
    spring = h - r
    frame(asm, w, h, fw, "TN_Wood_Dark", arch=(r, spring, r))
    inf = asm.part("Infill", collision=None)
    arch_infill(inf, w, h, DY0 - 0.04, T, mat="TN_Stone")             # écoinçons sur toute l'épaisseur
    sur = asm.part("Surround", collision=None)
    pts = arc_points(r, spring, r + 0.12, 180, 0, 18)
    for a, b in zip(pts, pts[1:]):
        sur.beam((a[0], -0.03, a[1]), (b[0], -0.03, b[1]), 0.24, 0.06, "TN_Stone")
    sur.box((-0.24, -0.06, 0), (0, 0, spring), "TN_Stone")
    sur.box((w, -0.06, 0), (w + 0.24, 0, spring), "TN_Stone")
    rl = r - fw
    m = w / 2
    for side, a, b in (("L", fw, m - 0.003), ("R", m + 0.003, w - fw)):
        mb = leaf(asm, side, a, b, "Heavy_H140", spring)
        arched_planks(mb, a, b, Z0, r, spring, rl, 4, "TN_Door_Paint")
        i = 0.09
        e0, e1 = a + i, b - i
        outline = [(e0, 0.12), (e1, 0.12)]
        outline += [(x, arch_top(x, r, spring, rl - i)) for x in
                    [e1 - (e1 - e0) * j / 6 for j in range(7)]]
        outline.append((e0, 0.12))
        studs(mb, outline, step=0.13)
        studs(mb, [(e0, 0.75), (e1, 0.75)], step=0.13)
        mb.box((a, LY0 - 0.01, 0.72), (b, LY0, 0.78), "TN_Wood_Dark")                # traverse
    knocker(mb, m + 0.2, 1.35)                                                         # vantail droit
    lever(asm, "Leaf_R", m + 0.08, toward=1, mat="TN_Metal_Dark")
    return dict(leaves=2, overhang_x=0.24, overhang_top=0.24)


def st_modern_flush(asm, w, h):
    fw = 0.06
    f = frame(asm, w, h, fw, "TN_Alu_Dark")
    lx1 = w - 0.3
    f.box((lx1, DY0, 0), (lx1 + 0.04, DY1, h - fw), "TN_Alu_Dark")                     # meneau fixe
    f.box((lx1 + 0.04, DY0, 0), (w - fw, DY1, 0.04), "TN_Alu_Dark")                    # traverse basse
    glass_in(asm, "Glass_S", lx1 + 0.04, 0.04, w - fw, h - fw, "Frame", y=0.12)
    mb = leaf(asm, "L", fw, lx1, "Butt_H100", h - fw)
    mb.box((fw, LY0, Z0), (lx1, LY1, h - fw), "TN_Wood_Dark")
    for z in (0.55, 1.65):
        mb.box((fw + 0.05, LY0 - 0.004, z), (lx1 - 0.05, LY0, z + 0.012), "TN_Alu_Dark")  # filets
    mb.cyl((lx1 - 0.1, LY0 - 0.07, 0.6), (lx1 - 0.1, LY0 - 0.07, 1.6), 0.018, "TN_Metal_Galva", seg=8)
    for z in (0.7, 1.5):
        mb.box((lx1 - 0.11, LY0 - 0.07, z - 0.01), (lx1 - 0.09, LY0, z + 0.01), "TN_Metal_Galva")
    lever(asm, "Leaf_L", lx1 - 0.06)
    return dict(leaves=1, glass_type=dict(Glass_S="frosted"))


def st_studded_khoukha(asm, w, h):
    """Grande porte cloutée à deux vantaux avec portillon (khoukha) dans le vantail droit."""
    fw = 0.07
    frame(asm, w, h, fw, "TN_Wood_Dark")
    m = w / 2
    x0, x1, zt = fw, w - fw, h - fw
    p = "TN_Door_Paint"
    L = leaf(asm, "L", x0, m - 0.004, "Heavy_H140", zt)
    L.box((x0, LY0, Z0), (m - 0.004, LY1, zt), p)
    L.box((m - 0.03, LY0 - 0.02, Z0), (m + 0.026, LY0, zt), "TN_Wood_Dark")              # battement
    i = 0.09
    studs(L, [(x0 + i, 0.12), (m - i, 0.12), (m - i, zt - i), (x0 + i, zt - i), (x0 + i, 0.12)], step=0.15)
    cx, cz, r = (x0 + m) / 2, 1.2, 0.22
    studs(L, [(cx - r, cz), (cx, cz + r * 1.4), (cx + r, cz), (cx, cz - r * 1.4), (cx - r, cz)], step=0.09)
    studs(L, arc_points(cx, 1.75, 0.2, 180, 0, 6), step=0.09)
    knocker(L, m - 0.12, 1.1)
    # vantail droit, ajouré pour le portillon
    kx0, kx1, kz0, kz = m + 0.12, x1 - 0.12, 0.1, 1.65
    R = leaf(asm, "R", m + 0.004, x1, "Heavy_H140", zt)
    for a, b, c, d in ((m + 0.004, kx0, Z0, zt), (kx1, x1, Z0, zt), (kx0, kx1, Z0, kz0), (kx0, kx1, kz, zt)):
        R.box((a, LY0, c), (b, LY1, d), p)
    studs(R, [(m + i, 0.12), (m + i, zt - i), (x1 - i, zt - i), (x1 - i, 0.12)], step=0.15)
    studs(R, arc_points((kx0 + kx1) / 2, 1.85, 0.16, 180, 0, 5), step=0.09)
    # portillon (khoukha) : enfant du vantail droit, ferré sur son bord droit
    K = leaf(asm, "R", kx0 + 0.003, kx1 - 0.003, "Small_H080", kz - 0.003, parent="Leaf_R",
             name="Wicket", z0=kz0 + 0.003)
    K.box((kx0 + 0.003, LY0, kz0 + 0.003), (kx1 - 0.003, LY1, kz - 0.003), p)
    for x in (kx0 + 0.003, kx1 - 0.033):
        K.box((x, LY0 - 0.012, kz0 + 0.003), (x + 0.03, LY0, kz - 0.003), "TN_Wood_Dark")
    K.box((kx0 + 0.003, LY0 - 0.012, kz - 0.033), (kx1 - 0.003, LY0, kz - 0.003), "TN_Wood_Dark")
    studs(K, [(kx0 + 0.07, 0.25), (kx1 - 0.07, 0.25), (kx1 - 0.07, kz - 0.1), (kx0 + 0.07, kz - 0.1),
              (kx0 + 0.07, 0.25)], step=0.12)
    knocker(K, kx1 - 0.1, 1.0)
    lever(asm, "Wicket", kx0 + 0.07, z=0.95, toward=1, mat="TN_Metal_Dark", suffix="W")
    sur = asm.part("Surround", collision=None)
    sur.box((-0.3, -0.06, 0), (0, 0, h + 0.3), "TN_Stone")
    sur.box((w, -0.06, 0), (w + 0.3, 0, h + 0.3), "TN_Stone")
    sur.box((0, -0.06, h), (w, 0, h + 0.3), "TN_Stone")
    return dict(leaves=2, wicket=True, overhang_x=0.3, overhang_top=0.3)


def st_wrought_iron(asm, w, h):
    """Porte métallique vitrée, ferronnerie à volutes, imposte fixe en éventail."""
    fw = 0.06
    frame(asm, w, h, fw, "TN_Metal_Dark")
    zi = h - 0.42
    tr = asm.part("Transom", collision=lambda: [((fw, DY0, zi - 0.05), (w - fw, DY1, h - fw))])
    tr.box((fw, DY0, zi - 0.05), (w - fw, DY1, zi), "TN_Metal_Dark")
    glass_in(asm, "Glass_T", fw, zi, w - fw, h - fw, "Transom", y=0.11)
    cx = w / 2
    for a in range(0, 181, 30):
        q = arc_points(cx, zi, min(cx - 0.08, 0.34), a, a, 1)[0]
        tr.beam((cx, 0.09, zi), (q[0], 0.09, q[1]), 0.014, 0.012, "TN_Metal_Dark")
    tr.polyline([(x, 0.09, z) for x, z in arc_points(cx, zi, 0.1, 0, 180, 6)], 0.014, "TN_Metal_Dark")
    x0, x1, zt = fw, w - fw, zi - 0.05
    m = "TN_Metal_Painted"
    mb = leaf(asm, "L", x0, x1, "Butt_H100", zt)
    mb.box((x0, LY0, Z0), (x1, LY1, 0.1), m)
    mb.box((x0, LY0, zt - 0.06), (x1, LY1, zt), m)
    mb.box((x0, LY0, 0.1), (x0 + 0.06, LY1, zt - 0.06), m)
    mb.box((x1 - 0.06, LY0, 0.1), (x1, LY1, zt - 0.06), m)
    mb.box((x0 + 0.06, LY0 + 0.015, 0.1), (x1 - 0.06, LY1 - 0.015, 0.75), m)
    for z in (0.22, 0.45):
        mb.box((x0 + 0.12, LY0 + 0.005, z - 0.08), (x1 - 0.12, LY0 + 0.015, z + 0.08), m)
    mb.box((x0 + 0.06, LY0, 0.75), (x1 - 0.06, LY1, 0.8), m)
    gx0, gx1, gz0, gz1 = x0 + 0.06, x1 - 0.06, 0.8, zt - 0.06
    glass_in(asm, "Glass_L", gx0, gz0, gx1, gz1, "Leaf_L")
    for x in (gx0 + (gx1 - gx0) * k / 4 for k in range(1, 4)):
        mb.box((x - 0.008, LY0 - 0.02, gz0), (x + 0.008, LY0 - 0.004, gz1), "TN_Metal_Dark")
    for zc in (gz0 + (gz1 - gz0) * 0.3, gz0 + (gz1 - gz0) * 0.72):
        for k in range(4):
            a = gx0 + (gx1 - gx0) * k / 4
            b = a + (gx1 - gx0) / 4
            c = (a + b) / 2
            r = (b - a) / 4
            pts = arc_points(c - r, zc, r, 0, 180, 4) + arc_points(c + r, zc, r, 180, 360, 4)[1:]
            mb.polyline([(x, LY0 - 0.012, z) for x, z in pts], 0.01, "TN_Metal_Dark")
    lever(asm, "Leaf_L", x1 - 0.09)
    return dict(leaves=1)


def st_double_wood_glazed(asm, w, h):
    """Porte double en bois : panneaux bas en relief, vitrage haut à petits bois."""
    fw = 0.06
    frame(asm, w, h, fw, "TN_Wood_Dark")
    m = w / 2
    zt = h - fw
    for side, a, b in (("L", fw, m - 0.003), ("R", m + 0.003, w - fw)):
        mb = leaf(asm, side, a, b, "Butt_H100", zt)
        for box in (((a, LY0, Z0), (b, LY1, 0.16)), ((a, LY0, 0.9), (b, LY1, 1.0)),
                    ((a, LY0, zt - 0.1), (b, LY1, zt)), ((a, LY0, 0.16), (a + 0.1, LY1, zt - 0.1)),
                    ((b - 0.1, LY0, 0.16), (b, LY1, zt - 0.1))):
            mb.box(*box, "TN_Wood")
        mb.box((a + 0.1, LY0 + 0.02, 0.16), (b - 0.1, LY1 - 0.02, 0.9), "TN_Wood")
        mb.box((a + 0.16, LY0 + 0.005, 0.24), (b - 0.16, LY0 + 0.02, 0.82), "TN_Wood")
        mb.box((a + 0.16, LY1 - 0.02, 0.24), (b - 0.16, LY1 - 0.005, 0.82), "TN_Wood")
        gx0, gx1, gz0, gz1 = a + 0.1, b - 0.1, 1.0, zt - 0.1
        glass_in(asm, "Glass_" + side, gx0, gz0, gx1, gz1, "Leaf_" + side)
        mb.box(((gx0 + gx1) / 2 - 0.015, LY0 + 0.01, gz0), ((gx0 + gx1) / 2 + 0.015, LY1 - 0.01, gz1), "TN_Wood")
        for k in (1, 2):
            z = gz0 + (gz1 - gz0) * k / 3
            mb.box((gx0, LY0 + 0.01, z - 0.015), (gx1, LY1 - 0.01, z + 0.015), "TN_Wood")
    lever(asm, "Leaf_R", m + 0.08, toward=1)
    return dict(leaves=2)


def st_sheet_metal(asm, w, h):
    """Porte de service en tôle (accès terrasse, local technique) : nervures, grille d'aération."""
    fw = 0.05
    frame(asm, w, h, fw, "TN_Metal_Dark", sill=False)
    m = "TN_Metal_Painted"
    x0, x1, zt = fw, w - fw, h - fw
    mb = leaf(asm, "L", x0, x1, "Butt_H100", zt)
    mb.box((x0, LY0, Z0), (x1, LY0 + 0.012, zt), m)
    mb.box((x0, LY1 - 0.03, Z0), (x0 + 0.03, LY1, zt), m)                              # cadre arrière
    mb.box((x1 - 0.03, LY1 - 0.03, Z0), (x1, LY1, zt), m)
    mb.box((x0 + 0.03, LY1 - 0.03, Z0), (x1 - 0.03, LY1, Z0 + 0.03), m)
    mb.box((x0 + 0.03, LY1 - 0.03, zt - 0.03), (x1 - 0.03, LY1, zt), m)
    mb.box((x0 + 0.03, LY0 + 0.012, Z0), (x1 - 0.03, LY1 - 0.03, zt), m)
    for z in (0.5, 1.1, 1.7):
        mb.box((x0 + 0.03, LY0 - 0.012, z - 0.025), (x1 - 0.03, LY0, z + 0.025), m)
    for x in (x0 + 0.025, x1 - 0.025):
        mb.box((x - 0.02, LY0 - 0.012, 0.05), (x + 0.02, LY0, zt - 0.03), m)
    vx0, vx1 = w / 2 - 0.2, w / 2 + 0.2
    mb.box((vx0, LY0 - 0.008, 0.1), (vx1, LY0, 0.36), "TN_Metal_Dark")
    for k in range(5):
        z = 0.13 + k * 0.045
        mb.box((vx0 + 0.02, LY0 - 0.03, z), (vx1 - 0.02, LY0 - 0.008, z + 0.02), m)
    mb.rbox((x1 - 0.15, LY0 - 0.05, 1.25), (x1 - 0.07, LY0, 1.31), "TN_Metal_Galva", r=0.012, plane="XZ")  # verrou
    mb.cyl((x1 - 0.23, LY0 - 0.03, 1.28), (x1 - 0.07, LY0 - 0.03, 1.28), 0.01, "TN_Metal_Galva", seg=10)
    mb.sweep([(x1 - 0.2, LY0 - 0.03, 1.28), (x1 - 0.2, LY0 - 0.045, 1.30), (x1 - 0.2, LY0 - 0.05, 1.33)],
             0.006, "TN_Metal_Galva", seg=8)                                              # queue du verrou
    lever(asm, "Leaf_L", x1 - 0.07)
    return dict(leaves=1)


def st_arched_wood(asm, w, h):
    """Porte en bois à lames verticales, cintrée en plein cintre (écoinçons enduits)."""
    fw = 0.06
    r = w / 2
    spring = h - r
    frame(asm, w, h, fw, "TN_Wood_Dark", arch=(r, spring, r))
    inf = asm.part("Infill", collision=None)
    arch_infill(inf, w, h, 0.0, T, mat="TN_WallPaint")
    tr = asm.part("Trim", collision=None)
    pts = arc_points(r, spring, r + 0.1, 180, 0, 16)
    for a, b in zip(pts, pts[1:]):
        tr.beam((a[0], -0.025, a[1]), (b[0], -0.025, b[1]), 0.2, 0.05, "TN_Plaster_Trim")
    rl = r - fw
    mb = leaf(asm, "L", fw, w - fw, "Heavy_H140", spring)
    arched_planks(mb, fw, w - fw, Z0, r, spring, rl, 6, "TN_Wood")
    for z in (0.35, spring - 0.1):                                                      # pentures
        mb.box((fw, LY0 - 0.012, z - 0.03), (w * 0.75, LY0, z + 0.03), "TN_Metal_Dark")
        mb.box((fw, LY1, z - 0.03), (w * 0.6, LY1 + 0.008, z + 0.03), "TN_Wood_Dark")     # barres intérieures
    knocker(mb, w - 0.2, 1.25, r=0.05)
    lever(asm, "Leaf_L", w - fw - 0.08, mat="TN_Metal_Dark")
    return dict(leaves=1, overhang_x=0.1, overhang_top=0.2)


def st_panel_fanlight(asm, w, h):
    """Porte large : vantail bois + panneau latéral vitré fixe + imposte en éventail."""
    fw = 0.06
    f = frame(asm, w, h, fw, "TN_Wood_Dark")
    zi = h - 0.45
    tr = asm.part("Transom", collision=lambda: [((fw, DY0, zi - 0.06), (w - fw, DY1, h - fw))])
    tr.box((fw, DY0, zi - 0.06), (w - fw, DY1, zi), "TN_Wood_Dark")
    glass_in(asm, "Glass_T", fw, zi, w - fw, h - fw, "Transom", y=0.11)
    cx, r = w / 2, min(w / 2 - 0.1, 0.36)
    for a in range(15, 180, 25):
        q = arc_points(cx, zi, r, a, a, 1)[0]
        tr.beam((cx, 0.085, zi), (q[0], 0.085, q[1]), 0.016, 0.014, "TN_Wood_Dark")
    tr.polyline([(x, 0.085, z) for x, z in arc_points(cx, zi, r, 0, 180, 10)], 0.02, "TN_Wood_Dark")
    xs = w - 0.42
    f.box((xs, DY0, 0), (xs + 0.05, DY1, zi - 0.06), "TN_Wood_Dark")                     # montant fixe
    sl = asm.part("Sidelight", collision=lambda: [((xs + 0.05, DY0, 0.02), (w - fw, DY1, zi - 0.06))])
    windows.sash_geo(sl, xs + 0.05, 0.02, w - fw, zi - 0.06, 0.09, 0.13, 0.06, "TN_Wood")
    glass_in(asm, "Glass_S", xs + 0.11, 0.08, w - fw - 0.06, zi - 0.12, "Sidelight", y=0.11)
    x0, x1, zt = fw, xs, zi - 0.06
    mb = leaf(asm, "L", x0, x1, "Butt_H100", zt)
    mb.box((x0, LY0, Z0), (x1, LY1, zt), "TN_Wood")
    for z0, z1 in ((0.15, 0.85), (1.0, zt - 0.12)):
        mb.box((x0 + 0.12, LY0 - 0.015, z0), (x1 - 0.12, LY0, z1), "TN_Wood")
        mb.box((x0 + 0.12, LY1, z0), (x1 - 0.12, LY1 + 0.012, z1), "TN_Wood")
    lever(asm, "Leaf_L", x1 - 0.08)
    return dict(leaves=1, glass_type=dict(Glass_S="frosted"))


STYLES = [
    ("PanelWood", st_panel_wood, ["D1"], ["entrance", "wood", "classic"]),
    ("MetalGrille", st_metal_grille, ["D1"], ["entrance", "metal", "security", "typical"]),
    ("MetalDouble", st_metal_double, ["D2"], ["entrance", "metal", "double", "typical"]),
    ("GlazedAlu", st_glazed_alu, ["D1"], ["entrance", "aluminium", "glazed", "modern"]),
    ("DecoSurround", st_deco_surround, ["D1"], ["entrance", "wood", "decorative"]),
    ("Traditional", st_traditional, ["D2"], ["entrance", "traditional", "studded", "arched", "double"]),
    ("ModernFlush", st_modern_flush, ["D1"], ["entrance", "modern"]),
    ("StuddedKhoukha", st_studded_khoukha, ["D2"], ["entrance", "traditional", "studded", "khoukha", "double"]),
    ("WroughtIron", st_wrought_iron, ["D1"], ["entrance", "metal", "glazed", "wrought", "decorative"]),
    ("DoubleWoodGlazed", st_double_wood_glazed, ["D2"], ["entrance", "wood", "double", "glazed"]),
    ("SheetMetal", st_sheet_metal, ["D1"], ["service", "metal", "roof_access", "cheap"]),
    ("ArchedWood", st_arched_wood, ["D1"], ["entrance", "wood", "arched", "traditional"]),
    ("PanelFanlight", st_panel_fanlight, ["D2"], ["entrance", "wood", "fanlight", "sidelight"]),
]
STATES = ("Intact",)      # pas d'état endommagé : les dégâts se font dans le moteur
PROTOTYPE = None


# --------------------------------------------------------------------------- #
# Endommagement
# --------------------------------------------------------------------------- #
def _leaves(asm):
    return [p for p in asm.parts if p["name"].startswith("Leaf_") or p["name"] == "Wicket"]


def damage(asm):
    """État _Damaged : serrure arrachée, le premier vantail est resté entrouvert ; vantaux affaissés
    (gond haut desserré) ; béquilles arrachées ; vitres des vantaux brisées, vitres fixes fendues.
    Renvoie les arguments de Assembly.static_mb."""
    poses = {}
    first = True
    for p in _leaves(asm):
        if p["name"] == "Wicket":
            continue
        (x0, _, _), (x1, _, z1) = p["mb"].bounds()
        piv = p["pivot"]
        sign = 1 if abs(piv.x - x0) < abs(piv.x - x1) else -1             # gond à gauche : +
        axis = piv.copy()
        axis.z = z1
        sag = (Matrix.Translation(axis) @ Matrix.Rotation(math.radians(sign * SAG), 4, "Y")
               @ Matrix.Translation(-axis))
        if first:                                                         # entrouvert vers l'intérieur
            sag = (Matrix.Translation(piv) @ Matrix.Rotation(math.radians(sign * AJAR), 4, "Z")
                   @ Matrix.Translation(-piv)) @ sag
            first = False
        poses[p["name"]] = sag
    drop = {p["name"] for p in asm.parts if p["name"].startswith("Handle_")}
    # les vitres restent intactes (objets séparés) : c'est le moteur qui les casse
    return dict(poses=poses, drop=drop)


def embed(mb, style, w, h):
    """Insère dans mb la version STATIQUE intacte d'une porte (sans boîte intérieure) :
    pour les assets qui contiennent une porte (édicules de toit)."""
    fn = next(s[1] for s in STYLES if s[0] == style)
    asm = Assembly()
    fn(asm, w, h)
    for name, a, k, M in asm.static_mb("Intact").ops:
        with mb.xf(M):
            getattr(mb, name)(*a, **k)


# --------------------------------------------------------------------------- #
def build_hinges(kit):
    for kind, (hh, r, mat) in HINGES.items():
        mb = MB()
        hinge_geo(mb, kind)
        kit.add("Hinges", kind, mb, tags=["hinge", "reusable"], subdir="Hinges",
                meta=dict(height=hh, knuckle_radius=r,
                          pivot="axis of rotation, bottom of the hinge; leaf wing toward +X",
                          usage="rotate 180 deg about Z for a right-hand leaf"))


def _assemblies():
    for style, fn, oids, tags in STYLES:
        for oid in oids:
            if PROTOTYPE and (style, oid) not in PROTOTYPE:
                continue
            o = OPENINGS[oid]
            asm = Assembly()
            extra = fn(asm, o["w"], o["h"]) or {}
            windows.add_interior(asm, o["w"], o["h"], z0=0.0)
            meta = dict(style=style, opening=oid, w=o["w"], h=o["h"], **extra)
            yield style, oid, tags, asm, meta


def build(kit):
    build_hinges(kit)
    items = list(_assemblies())
    windows.make_glass(kit, {s for *_, asm, _m in items for s in asm.glass_sizes()})
    for style, oid, tags, asm, meta in items:
        meta = dict(meta, glass=[list(s) for s in asm.glass_sizes()])
        add_assembly(kit, "Doors", f"{style}_{oid}", asm, tags=tags + [f"opening_{oid}"], meta=meta)
