"""Volets (phase 5) : pièces séparées, gonds et axes, états _Closed / _HalfOpen / _Open / _Damaged.

Repère : celui des fenêtres (pivot = bas-gauche de l'ouverture, face extérieure du mur y = 0, mur
vers +Y). Le volet se pose sur la MÊME ancre d'ouverture que la fenêtre ; il ne la touche pas :
  - volet roulant : coffre au-dessus de l'ouverture, coulisses et tablier dans le tableau
    (y 0 à 0.05, devant le dormant de fenêtre qui commence à y = 0.07) ;
  - volets battants (persiennes, volets pleins) : posés sur la façade (y < 0), gonds scellés
    dans le mur (pièce Gonds), vantaux ouvrant vers l'EXTÉRIEUR et rabattus contre la façade ;
  - moucharabieh : caisson en saillie (0.3 m) devant l'ouverture, guichet basculant.

Mouvements (tn_motion) : hinge autour de Z, négatif = vers l'extérieur (-Y) pour le vantail gauche ;
roulant : voir garages.py (scale / spin / slide couplés).
"""
from mathutils import Matrix, Vector

from .core import MB, OPENINGS, latch
from .garages import roller_parts, rot_about, build_family, STATE_T

PVC, WOOD, DARK = "TN_Shutter_PVC", "TN_Shutter_Wood", "TN_Metal_Dark"
HY = -0.04                       # plan des gonds (face avant des vantaux)
LT = 0.03                        # épaisseur d'un vantail


# --------------------------------------------------------------------------- #
# Volet roulant
# --------------------------------------------------------------------------- #
def _roller(asm, w, h, state, mat, pitch):
    roller_parts(asm, 0.02, w - 0.02, h, 0.0, 0.015, (-0.03, -0.14, h, w + 0.03, 0.05, h + 0.2),
                 [(0.0, 0.035), (w - 0.035, w)], slat_mat=mat, depth=0.012, pitch=pitch,
                 state=state, lock=False)
    return dict(projection=0.14, box_height=0.2), {}


def st_roller_pvc(asm, w, h, state=None):
    return _roller(asm, w, h, state, PVC, 0.045)


def st_roller_alu(asm, w, h, state=None):
    return _roller(asm, w, h, state, "TN_Shutter_Alu", 0.04)


# --------------------------------------------------------------------------- #
# Volets battants
# --------------------------------------------------------------------------- #
def _leaves(asm, w, h, state, fill, mat, penture=0.3):
    """Deux vantaux sur gonds aux bords de l'ouverture. fill(mb, a, b, z0, z1, y0, y1, side, damaged)
    dessine le remplissage d'un vantail."""
    y1, y0 = HY, HY + LT                      # le vantail occupe [HY, HY + LT] = [-0.04, -0.01]
    m = w / 2
    cad = asm.part("Cadre", collision=None)   # dormant de bois scellé au mur : les vantaux ferment dedans
    cad.box((-0.024, -0.026, 0.0), (0.012, 0.0, h), mat)
    cad.box((w - 0.012, -0.026, 0.0), (w + 0.024, 0.0, h), mat)
    cad.box((0.012, -0.026, h - 0.034), (w - 0.012, 0.0, h), mat)
    gz = (0.2, h - 0.25) if h < 1.8 else (0.2, h / 2, h - 0.25)
    g = asm.part("Gonds", collision=None)
    for hx in (-0.015, w + 0.015):
        for z in gz:
            g.box((hx - 0.008, HY, z - 0.03), (hx + 0.008, 0.0, z - 0.015), DARK)      # patte scellée
            g.cyl((hx, HY, z - 0.015), (hx, HY, z + 0.03), 0.006, DARK, seg=6)      # gond
    damaged = state == "Damaged"
    for side, a, b, hx in (("L", 0.0145, m - 0.002, -0.015), ("R", m + 0.002, w - 0.0145, w + 0.015)):
        mo = dict(type="hinge", axis="Z", min=-175, max=0) if side == "L" else \
            dict(type="hinge", axis="Z", min=0, max=175)
        lf = asm.part(f"Leaf_{side}", pivot=(hx, HY, 0.0), motion=mo)
        fill(lf, a, b, 0.004, h - 0.0375, y1, y0, side, damaged)
        for z in gz:                                                                   # pentures
            xa, xb = (hx + 0.004, a + min(penture, (b - a) * 0.6)) if side == "L" else (b - min(penture, (b - a) * 0.6), hx - 0.004)
            lf.rbox((xa, HY - 0.006, z), (xb, HY, z + 0.03), DARK, r=0.012)
            lf.cyl((hx, HY, z), (hx, HY, z + 0.03), 0.009, DARK, seg=10)
            for k_ in (0.3, 0.7):                                                      # rivets
                lf.dome((xa + (xb - xa) * k_, HY - 0.006, z + 0.015), 0.004, DARK, seg=6, steps=1)
    lq = asm.parts[-1]["mb"]                                                           # loquet (espagnolette)
    lq.cyl((m + 0.02, HY - 0.012, h * 0.08), (m + 0.02, HY - 0.012, h * 0.92), 0.006, DARK, seg=8)
    lq.sweep([(m + 0.02, HY - 0.012, h * 0.45), (m + 0.02, HY - 0.03, h * 0.45 + 0.01),
              (m + 0.02, HY - 0.036, h * 0.45 + 0.09)], 0.006, DARK, seg=8, r_end=0.005)
    for zz, s_ in ((h * 0.08, -1), (h * 0.92, 1)):                         # bouts de tringle arrondis
        lq.dome((m + 0.02, HY - 0.012, zz), 0.006, DARK, normal=(0, 0, s_), seg=8, steps=2)
    for zz in (h * 0.2, h * 0.7):                                          # guides : platine vissée et collier autour de la tringle
        lq.box((m + 0.004, HY - 0.004, zz - 0.012), (m + 0.036, HY, zz + 0.042), DARK)
        lq.cyl((m + 0.02, HY - 0.012, zz), (m + 0.02, HY - 0.012, zz + 0.03), 0.0095, DARK, seg=12)
        for d_ in (-0.004, 0.034):
            lq.dome((m + 0.020, HY - 0.004, zz + d_), 0.0035, DARK, seg=6, steps=1)
    poses = {}
    if state in ("HalfOpen", "Open"):
        ang = 90 if state == "HalfOpen" else 172
        poses = {"Leaf_L": rot_about((-0.015, HY, 0), "Z", -ang), "Leaf_R": rot_about((w + 0.015, HY, 0), "Z", ang)}
    elif damaged:
        # vantail gauche sorti du gond haut : entrouvert et basculé ; vantail droit arraché (absent)
        poses = {"Leaf_L": rot_about((-0.015, HY, 0.2), "Z", -35) @ rot_about((-0.015, HY, 0.2), "Y", -4)}
        return poses, {"Leaf_R"}
    return poses, set()


def louvers(mb, a, b, z0, z1, y1, y0, side, damaged, mat=WOOD):
    """Persienne : cadre + lames inclinées fixes (lames absentes si endommagé)."""
    s, r = 0.06, 0.08
    mb.box((a, y1, z0), (a + s, y0, z1), mat)
    mb.box((b - s, y1, z0), (b, y0, z1), mat)
    mb.box((a + s, y1, z0), (b - s, y0, z0 + r), mat)
    mb.box((a + s, y1, z1 - r), (b - s, y0, z1), mat)
    rails = [z0 + r, z1 - r]
    if z1 - z0 > 1.6:
        zm = (z0 + z1) / 2
        mb.box((a + s, y1, zm - r / 2), (b - s, y0, zm + r / 2), mat)
        rails = [z0 + r, zm - r / 2, zm + r / 2, z1 - r]
    k = 0
    for lo, hi in zip(rails[::2], rails[1::2]):
        nl = max(2, round((hi - lo - 0.004) / 0.042))                      # les lames vont d'une traverse à l'autre, sans jour en haut
        for i in range(nl):
            z = lo + 0.002 + i * (hi - lo - 0.045) / (nl - 1)
            if not (damaged and k % 7 in (2, 3)):
                mb.prism([(y1 + 0.003, z), (y0 - 0.003, z + 0.035), (y0 - 0.003, z + 0.043), (y1 + 0.003, z + 0.008)],
                         a + s, b - s, mat, plane="YZ", lod_max=1)
            k += 1
        mb.box((a + s, y1 + 0.008, lo), (b - s, y0 - 0.008, hi), mat, lod_min=2)       # LOD2 : panneau plein


def boards(mb, a, b, z0, z1, y1, y0, side, damaged, mat=WOOD):
    """Volet plein : planches verticales + deux barres et une écharpe (en Z) côté rue."""
    n = max(2, round((b - a) / 0.12))
    pw = (b - a) / n
    for i in range(n):
        if damaged and i == n - 2:
            mb.box((a + i * pw + 0.002, y1 + 0.004, z0 + 0.35), (a + (i + 1) * pw - 0.002, y0, z1 - 0.1), mat)
            continue
        mb.box((a + i * pw + 0.002, y1 + 0.004, z0), (a + (i + 1) * pw - 0.002, y0, z1), mat)
    ze = (z0 + 0.15, z1 - 0.15)
    for z in ze:
        mb.box((a + 0.02, y1 - 0.02, z - 0.06), (b - 0.02, y1 + 0.004, z + 0.06), mat)
    xa, xb = (a + 0.06, b - 0.06) if side == "L" else (b - 0.06, a + 0.06)
    mb.beam((xa, y1 - 0.008, ze[0] + 0.06), (xb, y1 - 0.008, ze[1] - 0.06), 0.1, 0.024, mat)


def st_persiennes(asm, w, h, state=None):
    poses, drop = _leaves(asm, w, h, state, louvers, WOOD, penture=0.056)
    return dict(leaves=2, projection=0.05), dict(poses=poses, drop=drop)


def st_board(asm, w, h, state=None):
    poses, drop = _leaves(asm, w, h, state, boards, WOOD)
    return dict(leaves=2, projection=0.07), dict(poses=poses, drop=drop)


# --------------------------------------------------------------------------- #
# Moucharabieh en saillie
# --------------------------------------------------------------------------- #
def lattice(mb, u0, u1, v0, v1, put, step=0.07, bar=0.018, damaged=False, perle=None):
    """Treillis à mailles carrées dans le rectangle (u, v) ; put(u, v) -> point 3D.
    Barreaux SUBDIVISÉS (déformables). Endommagé : un tiers des barreaux bas absents."""
    nu = max(2, round((u1 - u0) / step))
    if lattice.engage:                                             # bouts encastrés dans le cadre
        e = 0.006
        met = put
        put = lambda u, v: met(u0 - e if u == u0 else u1 + e if u == u1 else u, v0 - e if v == v0 else v1 + e if v == v1 else v)
    nv = max(2, round((v1 - v0) / step))
    for i in range(1, nu):
        u = u0 + (u1 - u0) * i / nu
        if damaged and i % 3 == 0:
            mb.rod(put(u, v0 + (v1 - v0) * 0.45), put(u, v1), bar, bar, "TN_Wood_Dark", step=0.2, lod_max=1, bouts=False)
            continue
        mb.rod(put(u, v0), put(u, v1), bar, bar, "TN_Wood_Dark", step=0.2, lod_max=1, bouts=False)
    for j in range(1, nv):
        v = v0 + (v1 - v0) * j / nv
        mb.rod(put(u0, v), put(u1, v), bar, bar * 0.8, "TN_Wood_Dark", step=0.2, lod_max=1, bouts=False)
    if perle:                                                      # bois tourné : une perle à chaque croisement, une olive au milieu des barreaux debout
        for i in range(1, nu):
            for j in range(1, nv):
                u, v = u0 + (u1 - u0) * i / nu, v0 + (v1 - v0) * j / nv
                if not (damaged and i % 3 == 0 and v < v0 + (v1 - v0) * 0.45):
                    c = Vector(put(u, v)) + Vector(perle) * bar * 0.35
                    mb.dome(tuple(c), step * 0.27, "TN_Wood_Dark", normal=perle, h=step * 0.20, seg=8, steps=2, lod_max=0)
    # LOD2 : le treillis devient une plaque mince
    p0, p1 = put(u0, v0), put(u1, v1)
    lo = [min(a, b) for a, b in zip(p0, p1)]
    hi = [max(a, b) for a, b in zip(p0, p1)]
    for i in range(3):
        if hi[i] - lo[i] < bar:
            c = (hi[i] + lo[i]) / 2
            lo[i], hi[i] = c - bar / 2, c + bar / 2
    mb.box(tuple(lo), tuple(hi), "TN_Wood_Dark", lod_min=2)


lattice.engage = True


def st_mashrabiya(asm, w, h, state=None):
    D = 0.3
    W_ = "TN_Wood_Dark"
    x0, x1 = -0.08, w + 0.08
    fr = asm.part("Frame", collision="bbox")
    fr.box((x0 - 0.04, -D - 0.06, -0.12), (x1 + 0.04, 0.0, 0.0), W_)                    # tablette
    fr.box((x0 - 0.06, -D - 0.08, h), (x1 + 0.06, 0.0, h + 0.14), W_)                    # corniche
    for x in (x0, x1 - 0.05):
        for y in (-D, -0.05):
            fr.box((x, y, 0.0), (x + 0.05, y + 0.05, h), W_)                               # montants
    for z in (0.0, h - 0.05):
        fr.box((x0, -D, z), (x1, -D + 0.05, z + 0.05), W_)
    # guichet basculant au centre de la face avant
    gw = min(0.5, w * 0.4)
    gx0, gx1 = w / 2 - gw / 2, w / 2 + gw / 2
    gz0, gz1 = h * 0.45, min(h - 0.12, h * 0.45 + 0.45)
    fr.box((gx0 - 0.03, -D, gz0 - 0.03), (gx1 + 0.03, -D + 0.04, gz0), W_)
    fr.box((gx0 - 0.03, -D, gz1), (gx1 + 0.03, -D + 0.04, gz1 + 0.03), W_)
    fr.box((gx0 - 0.03, -D, gz0), (gx0, -D + 0.04, gz1), W_)
    fr.box((gx1, -D, gz0), (gx1 + 0.03, -D + 0.04, gz1), W_)
    dam = state == "Damaged"
    yf = -D + 0.025
    lf = asm.part("Lattice_Front", collision=None)
    for (a, b) in ((x0 + 0.05, gx0 - 0.03), (gx1 + 0.03, x1 - 0.05)):
        lattice(lf, a, b, 0.05, h - 0.05, lambda u, v: (u, yf, v), damaged=dam, bar=0.012, perle=(0, -1, 0))
    lattice(lf, gx0 - 0.03, gx1 + 0.03, 0.05, gz0 - 0.03, lambda u, v: (u, yf, v), damaged=dam, bar=0.012, perle=(0, -1, 0))
    lattice(lf, gx0 - 0.03, gx1 + 0.03, gz1 + 0.03, h - 0.05, lambda u, v: (u, yf, v), bar=0.012, perle=(0, -1, 0))
    for side, xs in (("L", x0 + 0.025), ("R", x1 - 0.025)):
        ls = asm.part(f"Lattice_{side}", collision=None)
        lattice(ls, -D + 0.05, -0.05, 0.05, h - 0.05, lambda u, v, xs=xs: (xs, u, v),
                damaged=dam and side == "L", bar=0.012, perle=(-1 if side == "L" else 1, 0, 0))
    pv = (gx0, -D + 0.02, gz1)
    g = asm.part("Wicket", pivot=pv, motion=dict(type="hinge", axis="X", min=-70, max=0,
                                                 note="top-hung flap, opens outward"))
    g.box((gx0, -D + 0.005, gz0), (gx1, -D + 0.035, gz0 + 0.03), W_)
    g.box((gx0, -D + 0.005, gz1 - 0.03), (gx1, -D + 0.035, gz1), W_)
    g.box((gx0, -D + 0.005, gz0 + 0.03), (gx0 + 0.03, -D + 0.035, gz1 - 0.03), W_)
    g.box((gx1 - 0.03, -D + 0.005, gz0 + 0.03), (gx1, -D + 0.035, gz1 - 0.03), W_)
    lattice(g, gx0 + 0.03, gx1 - 0.03, gz0 + 0.03, gz1 - 0.03, lambda u, v: (u, -D + 0.02, v), step=0.06, bar=0.012, perle=(0, -1, 0))
    poses, drop = {}, set()
    t = STATE_T.get(state, 0.0)
    if t:
        poses["Wicket"] = rot_about(pv, "X", -70 * t)
    if dam:
        poses["Wicket"] = rot_about((gx1, -D + 0.02, gz1), "Y", -25)                     # pend sur un gond
    return dict(projection=D + 0.08), dict(poses=poses, drop=drop)


# --------------------------------------------------------------------------- #
# Store à l'italienne (photos de référence) : volet roulant dont la partie basse se projette
# vers l'extérieur sur deux bras (ombre + ventilation).
# --------------------------------------------------------------------------- #
def st_italian(asm, w, h, state=None):
    from .garages import roller_slats
    zp = round(h * 0.55, 3)                    # articulation des bras
    y, depth, pitch, x0, x1 = 0.015, 0.012, 0.045, 0.02, w - 0.02
    bx = asm.part("Box", collision="bbox")
    bx.box((-0.03, -0.14, h), (w + 0.03, 0.05, h + 0.2), WOOD)
    g = asm.part("Guides", collision=None)
    for gx0, gx1 in ((0.0, 0.035), (w - 0.035, w)):
        g.box((gx0, y - 0.02, zp), (gx1, y + depth + 0.02, h), DARK)
        g.cyl((gx0, y + depth / 2, zp), (gx1, y + depth / 2, zp), 0.012, DARK, seg=8)   # axe d'articulation
    cur = asm.part("Curtain", pivot=(x0, y, h), collision="bbox",
                   motion=dict(type="scale", axis="Z", min=1.0, max=0.03,
                               note="upper curtain rolls up into the box (only when Panel is back at 0)"))
    roller_slats(cur, x0, x1, zp, h, y, pitch, depth, "TN_Shutter_Steel_Blue")
    dam = state == "Damaged"
    pv = (0.0, y + depth / 2, zp)
    pan = asm.part("Panel", pivot=pv, collision="bbox",
                   motion=dict(type="hinge", axis="X", min=-60, max=0, note="lower part tilts outward (-Y)"))
    roller_slats(pan, x0, x1, 0.05, zp, y, pitch, depth, "TN_Shutter_Steel_Blue")
    pan.box((x0, y - 0.005, 0.0), (x1, y + depth + 0.01, 0.05), DARK)                     # lame finale
    arms = asm.part("Arms", pivot=pv, collision=None,
                    motion=dict(type="hinge", axis="X", min=-60, max=0, coupled="Panel"))
    for ax0, ax1 in ((0.0, 0.018), (w - 0.018, w)):
        arms.box((ax0, y - 0.012, 0.02), (ax1, y + depth + 0.012, zp), DARK)
    poses, drop = {}, set()
    if state == "HalfOpen":
        poses = {"Panel": rot_about(pv, "X", -40), "Arms": rot_about(pv, "X", -40)}
    elif state == "Open":
        drop = {"Curtain", "Panel"}                                                        # enroulé dans le coffre
    elif dam:
        poses = {"Panel": rot_about((w, y, zp), "Y", 5) @ rot_about(pv, "X", -22)}
        drop = {"Arms"}                                                                    # bras arrachés
    return dict(projection=0.14, box_height=0.2, tilt_max=60, articulation_z=zp), dict(poses=poses, drop=drop)


STYLES = [
    ("RollerPVC", st_roller_pvc, ["WN", "WM", "WL", "PF"], ["shutter", "roller", "pvc", "typical"]),
    ("RollerAlu", st_roller_alu, ["WM", "WXL"], ["shutter", "roller", "aluminium", "modern"]),
    ("Persiennes", st_persiennes, ["WN", "WM", "PF"], ["shutter", "louvered", "wood", "traditional", "typical"]),
    ("Board", st_board, ["WN", "WM"], ["shutter", "board", "wood", "old"]),
    ("Mashrabiya", st_mashrabiya, ["WM"], ["shutter", "mashrabiya", "moucharabieh", "wood", "traditional"]),
    ("Italian", st_italian, ["WM", "WL", "PF"], ["shutter", "store", "italian", "projecting", "wood"]),
]


def build(kit):
    build_family(kit, "Shutters", STYLES, interior_depth=0.0)
