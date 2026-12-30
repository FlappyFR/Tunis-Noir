"""Portes de garage et rideaux de boutique (phase 5) : pièces séparées, axes et états.

Repère commun (portes, fenêtres) : pivot = bas-gauche de l'ouverture, face extérieure du mur (y = 0),
mur vers +Y. Chaque style existe en :
  <NOM>   pièces séparées, mouvements dans tn_motion (ouvert, entrouvert, fermé : par code)

Mouvements particuliers (en plus de hinge / slide) :
  scale : le rideau s'ENROULE ; échelle sur l'axe depuis le pivot (haut du rideau), de 1 (fermé)
          à min (enroulé dans le coffre). La lame finale (BottomBar) suit en slide (coupled).
  spin  : rotation continue de l'axe d'enroulement (Axle) pendant la montée du rideau.
  track : panneaux de porte sectionnelle sur rails : montée verticale puis rail horizontal sous le
          plafond, vers +Y (description dans tn_motion ; les états statiques en donnent la géométrie).
"""
import math

from mathutils import Matrix, Vector

from .core import MB, OPENINGS, T, d_handle
from .assembly import Assembly, add_assembly
from . import glazing, windows

STATES = ("Closed", "HalfOpen", "Open")      # pas d'état endommagé : les dégâts se font dans le moteur
GALVA, DARK, PAINT = "TN_Metal_Galva", "TN_Metal_Dark", "TN_Metal_Painted"
GARAGE_DEPTH = 2.6                  # volume intérieur derrière une porte de garage (rails de la sectionnelle)
STATE_T = {"Closed": 0.0, "HalfOpen": 0.5, "Open": 1.0}


def rot_about(p, axis, deg):
    p = Vector(p)
    return Matrix.Translation(p) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-p)


def jamb_frame(asm, w, h, fw, mat, y0=0.06, y1=0.17, head=True):
    boxes = [((0, y0, 0), (fw, y1, h)), ((w - fw, y0, 0), (w, y1, h))]
    if head:
        boxes.append(((fw, y0, h - fw), (w - fw, y1, h)))
    mb = asm.part("Frame", collision=lambda b=boxes: b)
    for a, b in boxes:
        mb.box(a, b, mat)
    return mb


# --------------------------------------------------------------------------- #
# Rideau à lames enroulable (garages, boutiques, volets roulants)
# --------------------------------------------------------------------------- #
# Le relief des lames vient de la normal map et de la height map (slot M_Shutter_*, M_PVC_Shutter) :
# une seule plaque souple au lieu de 30 lames modelées, donc 6 à 10 fois moins de triangles et un
# rideau qui se cabosse d'un bloc quand une voiture le percute.
CAISSON = {"TN_Shutter_Steel": GALVA, "TN_Shutter_Steel_Blue": PAINT, "TN_Shutter_Steel_White": "TN_Metal_White",
           "TN_Shutter_Rusty": "TN_Rust", "TN_Shutter_Alu": "TN_Alu_Dark", "TN_Shutter_PVC": "TN_Plastic_White"}


def roller_slats(mb, x0, x1, z0, z1, y, pitch=0.08, depth=0.02, mat="TN_Shutter_Steel", bottom=None, missing=()):
    """Tablier de z1 (sous le coffre) à z0 : de vraies lames bombées, agrafées l'une à l'autre. De loin, moins de lames et moins de pans. bottom(x) : bord bas oblique (rideau sorti de son guide)."""
    if mb.mode == "collision":
        return
    if bottom is not None:
        mb.prism([(x0, bottom(x0)), (x1, bottom(x1)), (x1, z1), (x0, z1)], y, y + depth, mat)
        return
    H = z1 - z0
    n = max(3, round(H / max(pitch, 0.04)))
    f = depth * 0.95                                                      # la lame reste dans l'épaisseur du tablier : la pièce garde ses dimensions
    if pitch < 0.06:
        P = [(0.0, 1.0), (0.10, 0.36), (0.50, 0.0), (0.90, 0.36), (1.0, 1.0)]
    else:
        P = [(0.0, 1.0), (0.025, 0.50), (0.085, 0.42), (0.115, 0.58), (0.32, 0.06), (0.66, 0.0), (0.92, 0.36), (1.0, 1.0)]
    import random
    r = random.Random(f"{x0:.3f}|{x1:.3f}|{z0:.3f}|{mat}")
    choc = (z0 + r.uniform(0.35, 0.75), x0 + (x1 - x0) * r.uniform(0.22, 0.78), 0.16, 0.24)      # un coup de pied ancien : trois ou quatre lames enfoncées au même endroit
    xs = [0.0, 0.16, 0.34, 0.5, 0.66, 0.84, 1.0]
    coude = (r.uniform(0.62, 0.80) * H + z0, x0 + (x1 - x0) * r.uniform(0.15, 0.85), 0.05, 0.13)      # et une lame pliée, plus haut
    chocs = ((choc, 1.9), (coude, 1.1))
    for nv, m, prof in ((0, n, P), (1, n, [P[0], P[len(P) // 2], P[-1]]), (2, max(2, n // 3), [P[0], P[len(P) // 2], P[-1]])):
        p = H / m
        for i in range(m):
            za = z0 + i * p
            jx, jy, jz = ((r.gauss(0, 0.0036), r.uniform(-0.0040, 0.0040), r.gauss(0, 0.0022)) if nv == 0 and 0 < i < m - 1 else (0.0, 0.0, 0.0))      # lames fatiguées : l'une pend d'un côté, l'autre sort un peu de l'alignement
            coup = next(((c_, k_) for c_, k_ in chocs if abs(za + p / 2 - c_[0]) < 2.1 * c_[2] + 0.02), None)
            touche = nv == 0 and pitch >= 0.06 and x1 - x0 > 1.2 and coup is not None
            ch, prf = coup or (choc, 0.0)
            rangs = []
            ga, dr = (r.uniform(-0.0065, 0.0065), r.uniform(-0.0065, 0.0065)) if nv == 0 and not touche else (0.0, 0.0)      # chaque lame est vrillée à sa façon : les reflets ne s'alignent plus
            for t, d in prof:
                z = za + t * p
                if touche:
                    c = [ch[1] + (u - 0.5) * 3.6 * ch[3] for u in xs]
                    c = [x0] + [min(x1 - 0.02, max(x0 + 0.02, q)) for q in c] + [x1]
                    rangs.append([(q, y + f * d + depth * prf * math.exp(-((q - ch[1]) / ch[3]) ** 2 - ((z - ch[0]) / ch[2]) ** 2), z - 0.012 * math.exp(-((q - ch[1]) / ch[3]) ** 2 - ((z - ch[0]) / ch[2]) ** 2)) for q in c])
                else:
                    rangs.append([(x0, y + f * d + (max(-f * d, jy + ga * (t - 0.5)) if 0 < t < 1 else 0), z + (jz + jx if 0 < t < 1 else 0)), (x1, y + f * d + (max(-f * d, jy + dr * (t - 0.5)) if 0 < t < 1 else 0), z + (jz - jx if 0 < t < 1 else 0))])
            if nv:                                                        # le niveau allégé garde un rang sur (nv + 1) : on répète pour garder le bombé
                rangs = [q for q in rangs[:-1] for _ in range(nv + 1)] + [rangs[-1]]
            mb.grid(rangs, mat, lod_min=nv, lod_max=nv)


def roller_parts(asm, x0, x1, ztop, zbot, y, box, guides, slat_mat="TN_Shutter_Steel", depth=0.02, pitch=0.08,
                 state=None, grille=False, lock=True):
    """Coffre + guides + axe + rideau + lame finale. state=None : version interactive (rideau fermé,
    mouvements) ; sinon géométrie de l'état demandé."""
    bx0, by0, bz0, bx1, by1, bz1 = box
    b = asm.part("Box", collision="bbox")
    cm = CAISSON.get(slat_mat, slat_mat) if not grille else GALVA
    if bx1 - bx0 > 1.6 and bz1 - bz0 > 0.2:                               # caisson de tôle : deux flancs, tôles rapportées, joint couvert, plis haut et bas, vis
        e = 0.008
        b.box((bx0, by0 + e, bz0 + 0.004), (bx1, by1, bz1 - 0.004), cm)
        b.box((bx0, by0, bz0), (bx1, by0 + e + 0.004, bz0 + 0.028), cm)
        b.box((bx0, by0, bz1 - 0.024), (bx1, by0 + e + 0.004, bz1), cm)
        xm = bx0 + (bx1 - bx0) * 0.46
        for q, l in ((bx0 + 0.022, 0.022), (xm, 0.026), (bx1 - 0.022, 0.022)):
            b.box((q - l, by0 + 0.002, bz0 + 0.028), (q + l, by0 + e + 0.004, bz1 - 0.024), cm, lod_max=1)
        for q in (bx0 + 0.022, xm - 0.014, xm + 0.014, bx1 - 0.022):
            for z in (bz0 + 0.055, (bz0 + bz1) / 2, bz1 - 0.055):
                b.cyl((q, by0 - 0.0015, z), (q, by0 + 0.003, z), 0.0055, GALVA, seg=6, lod_max=0)
    else:
        b.box((bx0, by0, bz0), (bx1, by1, bz1), cm)
    g = asm.part("Guides", collision=None)
    for gx0, gx1 in guides:
        g.box((gx0, y - 0.02, zbot), (gx1, y + depth + 0.02, ztop), slat_mat if slat_mat == "TN_Shutter_PVC" else DARK)
    ax_y, ax_z = (by0 + by1) / 2, (bz0 + bz1) / 2
    L = x1 - x0
    run = ztop - zbot - 0.05
    ax = asm.part("Axle", pivot=(x0, ax_y, ax_z), collision=None,
                  motion=dict(type="spin", axis="X", turns_per_meter=round(1 / (2 * math.pi * 0.06), 3),
                              coupled="Curtain"))
    ax.cyl((x0, ax_y, ax_z), (x1, ax_y, ax_z), 0.03, DARK, seg=10)
    roll = 0.035 + 0.05 * (STATE_T.get(state, 0.0) if state != "Damaged" else 0.4)
    ax.cyl((x0 + 0.05, ax_y, ax_z), (x1 - 0.05, ax_y, ax_z), roll, CAISSON.get(slat_mat, slat_mat), seg=10)    # rideau enroulé
    # rideau
    bottom_fn, missing = None, ()
    if state in (None, "Closed"):
        zb = zbot + 0.05
    elif state == "Damaged":
        zb = zbot + 0.05
        bottom_fn = lambda x: zbot + 0.25 + 0.55 * (x - x0) / L                     # sorti du guide droit
        missing = (9, 10) if not grille else ()
    else:
        zb = zbot + 0.05 + run * STATE_T[state]
    cur = asm.part("Curtain", pivot=(x0, y, ztop), collision="bbox",
                   motion=dict(type="scale", axis="Z", min=1.0, max=0.03,
                               note="rolls up into the box: scale Z from the pivot (top of the curtain)"))
    if ztop - zb > 0.02:
        if grille:
            # maille de tubes : nappe détourée (alpha) + trois barres réelles pour la silhouette
            nz = max(2, round((ztop - zb) / 0.3))
            zlo = zb if bottom_fn is None else bottom_fn(x1)
            cur.sheet(x0, x1, [(y + 0.006, zlo + (ztop - zlo) * i / nz) for i in range(nz + 1)], "TN_Grille_Curtain",
                      stepx=0.3, thick=0.008)
            for t in (0.25, 0.5, 0.75):
                z = zlo + (ztop - zlo) * t
                cur.rod((x0, y - 0.004, z), (x1, y - 0.004, z), 0.025, 0.008, GALVA, step=0.4)
        else:
            roller_slats(cur, x0, x1, zb, ztop, y, pitch, depth, slat_mat, bottom=bottom_fn, missing=missing)
    # lame finale + serrure
    zfinal = zb - 0.05
    bar = asm.part("BottomBar", pivot=(x0, y, zfinal), collision=None,
                   motion=dict(type="slide", axis="Z", min=0, max=round(run, 3), coupled="Curtain"))
    if bottom_fn is None:
        bar.box((x0, y - 0.005, zfinal), (x1, y + depth + 0.01, zfinal + 0.05), slat_mat if slat_mat == "TN_Shutter_PVC" else DARK)
        if lock:
            cx = (x0 + x1) / 2
            bar.box((cx - 0.05, y - 0.015, zfinal + 0.01), (cx + 0.05, y - 0.005, zfinal + 0.04), DARK)
            bar.cyl((cx, y - 0.019, zfinal + 0.025), (cx, y - 0.014, zfinal + 0.025), 0.0105, "TN_Metal_Brass", seg=10, lod_max=0)      # barillet
            for s in (-1, 1):                                             # verrous de côté et poignées de tirage
                q = cx + s * (L / 2 - 0.16)
                bar.box((q - 0.045, y - 0.013, zfinal + 0.014), (q + 0.045, y - 0.005, zfinal + 0.036), GALVA, lod_max=1)
                q = cx + s * 0.42
                bar.box((q - 0.055, y - 0.016, zfinal + 0.030), (q + 0.055, y - 0.004, zfinal + 0.046), DARK, lod_max=1)
    else:
        bar.rod((x0, y + depth / 2, bottom_fn(x0) + 0.025), (x1, y + depth / 2, bottom_fn(x1) + 0.025),
                0.05, depth + 0.015, DARK, step=0.5)
    return cur


# --------------------------------------------------------------------------- #
# Styles : fn(asm, w, h, state) -> (méta, arguments de static_mb pour cet état)
# --------------------------------------------------------------------------- #
def st_rollup(asm, w, h, state=None):
    bh = 0.32
    roller_parts(asm, 0.04, w - 0.04, h - bh, 0.0, 0.045, (0, -0.02, h - bh, w, 0.3, h),
                 [(0.0, 0.05), (w - 0.05, w)], state=state)
    return dict(curtain="slats"), {}


def _sectional_pose(zb, zt, d, h, yp):
    """Panneau [zb, zt] avancé de d le long des rails : vertical tant qu'il passe sous la traverse
    (Zt = h - 0.08), sinon couché sur le rail horizontal, vers +Y (intérieur)."""
    Zt = h - 0.08
    p = zb + d
    if p + (zt - zb) <= Zt + 0.05:
        return Matrix.Translation((0, 0, d))
    s = max(0.0, p - Zt)
    return (Matrix.Translation((0, yp + s, h - 0.08)) @ Matrix.Rotation(math.radians(-90), 4, "X")
            @ Matrix.Translation((0, -yp, -zb)))


def st_sectional(asm, w, h, state=None):
    fw = 0.08
    jamb_frame(asm, w, h, fw, "TN_Alu_Frame")
    tr = asm.part("Tracks", collision=None)                  # rails verticaux + horizontaux
    for x in (fw - 0.03, w - fw - 0.01):
        tr.box((x, 0.17, 0.0), (x + 0.04, 0.21, h - 0.08), DARK)
        tr.box((x, 0.17, h - 0.12), (x + 0.04, 0.17 + 2.5, h - 0.08), DARK)
    n, ph = 4, h / 4
    yp = 0.1
    poses, drop = {}, set()
    d = {"HalfOpen": h - 0.08 - ph, "Open": h - 0.08 + 0.003}.get(state, 0.0)
    for i in range(n):
        z0, z1 = i * ph + 0.003, min((i + 1) * ph - 0.003, h - fw)
        name = f"Panel_{i + 1}"
        p = asm.part(name, pivot=(fw, yp, z0),
                     motion=dict(type="track", axis="Z", travel=round(h - 0.08, 3),
                                 path="vertical, then horizontal under the head toward +Y (inside)"))
        p.box((fw, yp, z0), (w - fw, yp + 0.04, z1), "TN_Plastic_White")
        for zz in (z0 + ph * 0.33, z0 + ph * 0.66):
            p.box((fw + 0.02, yp - 0.006, zz - 0.008), (w - fw - 0.02, yp, zz + 0.008), "TN_Plastic_White")
        if i == 0:
            d_handle(p, (w / 2 - 0.12, yp, 0.32), (w / 2 + 0.12, yp, 0.32), GALVA, standoff=0.035)  # poignée
        if d:
            poses[name] = _sectional_pose(z0, z1, d, h, yp)
    if state == "Damaged":
        poses["Panel_1"] = rot_about((0, yp + 0.04, ph), "X", 14)       # panneau bas enfoncé vers l'intérieur
        poses["Panel_2"] = rot_about((w / 2, yp, ph), "Y", 1.2)
    return dict(panels=n), dict(poses=poses, drop=drop)


def _swing_leaves(asm, w, h, fw, wicket=False):
    m = w / 2
    leaves = []
    for side, a, b in (("L", fw, m - 0.004), ("R", m + 0.004, w - fw)):
        hx = a if side == "L" else b
        mo = dict(type="hinge", axis="Z", min=0, max=95) if side == "L" else dict(type="hinge", axis="Z", min=-95, max=0)
        mb = asm.part(f"Leaf_{side}", pivot=(hx, 0.15, 0.02), motion=mo)
        leaves.append((side, a, b, mb))
        for z in (0.3, h - 0.45):                                           # paumelles
            mb.cyl((hx, 0.155, z), (hx, 0.155, z + 0.14), 0.014, DARK, seg=8)
    return leaves


def st_swing(asm, w, h, state=None, wicket=False):
    fw = 0.07
    jamb_frame(asm, w, h, fw, DARK)
    p = PAINT
    leaves = _swing_leaves(asm, w, h, fw)
    m = w / 2
    for side, a, b, mb in leaves:
        if side == "L" and wicket:
            wx0, wx1, wz = 0.15, m - 0.12, 1.95
            for c in ((a, 0.11, 0.02, wx0, 0.14, h - fw), (wx1, 0.11, 0.02, b, 0.14, h - fw),
                      (wx0, 0.11, wz, wx1, 0.14, h - fw)):
                mb.box(c[:3], c[3:], p)
        else:
            mb.box((a, 0.11, 0.02), (b, 0.14, h - fw), p)
        for z0, z1 in ((0.12, 0.95), (1.05, h - 0.17)):
            for xa, xb in ((a + 0.08, b - 0.08),):
                if side == "L" and wicket:
                    continue
                mb.box((xa, 0.098, z0), (xb, 0.11, z1), p)
        x = a + 0.06
        if not wicket:
            while x < b - 0.06:
                mb.box((x, 0.088, 0.12), (x + 0.04, 0.098, h - 0.17), p)
                x += 0.1
    leaves[1][3].rbox((m + 0.004, 0.095, 1.0), (m + 0.06, 0.11, 1.3), DARK, r=0.015)  # verrou : platine
    leaves[1][3].cyl((m + 0.032, 0.083, 0.97), (m + 0.032, 0.083, 1.33), 0.009, DARK, seg=10)
    leaves[1][3].sweep([(m + 0.032, 0.083, 1.2), (m + 0.032, 0.06, 1.2), (m + 0.045, 0.05, 1.2)], 0.006, DARK, seg=8)
    if wicket:
        wx0, wx1, wz = 0.15, m - 0.12, 1.95
        k = asm.part("Wicket", pivot=(wx0 + 0.003, 0.14, 0.05), parent="Leaf_L",
                     motion=dict(type="hinge", axis="Z", min=0, max=95))
        k.box((wx0 + 0.003, 0.11, 0.05), (wx1 - 0.003, 0.14, wz - 0.003), p)
        k.box((wx0 + 0.12, 0.098, wz - 0.45), (wx1 - 0.12, 0.11, wz - 0.15), DARK)  # judas
        d_handle(k, (wx1 - 0.09, 0.11, 0.94), (wx1 - 0.09, 0.11, 1.10), GALVA, standoff=0.035)  # poignée
    kw = {}
    if state in ("HalfOpen", "Open"):
        ang = 45 if state == "HalfOpen" else 90
        kw = dict(poses={"Leaf_L": rot_about((leaves[0][1], 0.15, 0), "Z", ang),
                         "Leaf_R": rot_about((leaves[1][2], 0.15, 0), "Z", -ang if state == "Open" else -15)})
    elif state == "Damaged":
        kw = dict(poses={"Leaf_L": rot_about((leaves[0][1], 0.15, 0), "Z", 12)
                         @ rot_about((leaves[0][1], 0.15, h - 0.3), "Y", 2.0),
                         "Leaf_R": rot_about((leaves[1][2], 0.15, h - 0.3), "Y", -1.2)})
    return dict(leaves=2, wicket=wicket), kw


def st_swing_wicket(asm, w, h, state=None):
    return st_swing(asm, w, h, state, wicket=True)


def st_tilting(asm, w, h, state=None):
    """Porte basculante d'une pièce : pivot sur la traverse haute, le bas part vers l'intérieur."""
    fw = 0.08
    jamb_frame(asm, w, h, fw, DARK)
    x0, x1, zt = fw, w - fw, h - fw
    pv = (x0, 0.15, zt)
    mb = asm.part("Panel", pivot=pv, motion=dict(type="hinge", axis="X", min=0, max=88,
                                                  note="simplified up-and-over: rotation about the head"))
    mb.box((x0, 0.12, 0.02), (x1, 0.15, zt), PAINT)
    x = x0 + 0.08
    while x < x1 - 0.1:
        mb.box((x, 0.105, 0.05), (x + 0.05, 0.12, zt - 0.03), PAINT)
        x += 0.16
    mb.box((x0, 0.1, 0.02), (x1, 0.12, 0.1), PAINT)
    mb.box((x0, 0.15, 0.3), (x1, 0.17, 0.36), DARK)                                 # raidisseur intérieur
    h_ = asm.part("Handle", pivot=(w / 2, 0.1, 0.92), parent="Panel", collision=None,
                  motion=dict(type="hinge", axis="Y", min=0, max=90))
    d_handle(h_, (w / 2 - 0.14, 0.1, 0.92), (w / 2 + 0.14, 0.1, 0.92), GALVA, standoff=0.04, r=0.009)
    h_.cyl((w / 2, 0.1, 1.0), (w / 2, 0.088, 1.0), 0.02, GALVA, seg=16)              # barillet de serrure
    h_.cyl((w / 2, 0.088, 1.0), (w / 2, 0.085, 1.0), 0.013, "TN_Metal_Dark", seg=12)
    kw = {}
    if state in ("HalfOpen", "Open"):
        kw = dict(poses={"Panel": rot_about(pv, "X", 45 if state == "HalfOpen" else 86)})
    elif state == "Damaged":
        kw = dict(poses={"Panel": rot_about(pv, "X", 9) @ rot_about((x0, 0.15, zt), "Y", 1.5)},
                  drop={"Handle"})
    return dict(leaves=1), kw


def st_folding(asm, w, h, state=None):
    """Porte accordéon : 6 panneaux articulés en chaîne, repliés contre le montant gauche."""
    fw = 0.06
    jamb_frame(asm, w, h, fw, DARK)
    n = 6
    pw = (w - 2 * fw) / n
    parent = None
    t = STATE_T.get(state, 0.0) if state != "Damaged" else 0.25
    poses = {}
    for i in range(n):
        a = fw + i * pw
        ya, yb = (0.08, 0.14) if i % 2 == 0 else (0.14, 0.08)
        rng = (0, 80) if i == 0 else ((-160, 0) if i % 2 == 1 else (0, 160))
        name = f"Panel_{i + 1}"
        mb = asm.part(name, pivot=(a, ya, 0.02), parent=parent,
                      motion=dict(type="hinge", axis="Z", min=rng[0], max=rng[1], coupled="accordion"))
        mb.prism([(a, ya), (a + pw, yb), (a + pw, yb + 0.02), (a, ya + 0.02)], 0.02, h - fw, PAINT, plane="XY")
        yy = lambda x, a=a, ya=ya, yb=yb: ya + (yb - ya) * (x - a) / pw
        g0, g1 = a + 0.06, a + pw - 0.06
        mb.prism([(g0, yy(g0) - 0.004), (g1, yy(g1) - 0.004), (g1, yy(g1) + 0.024), (g0, yy(g0) + 0.024)],
                 h - 0.55, h - 0.25, "TN_Glass_Frosted", plane="XY")
        end = rng[1] if abs(rng[1]) >= abs(rng[0]) else rng[0]
        if t:
            poses[name] = rot_about((a, ya, 0), "Z", end * t)
        parent = name
    d_handle(asm.parts[-1]["mb"], (w - fw - 0.04, 0.08, 0.98), (w - fw - 0.04, 0.08, 1.16), GALVA)  # poignée
    kw = dict(poses=poses)
    if state == "Damaged":
        kw["poses"]["Panel_1"] = kw["poses"]["Panel_1"] @ rot_about((fw, 0.08, h - 0.2), "Y", 1.5)
    return dict(panels=n), kw


# --------------------------------------------------------------------------- #
# Boutiques : devanture vitrée + rideau (lames ou grille)
# --------------------------------------------------------------------------- #
def shopfront(asm, w, h, top):
    f = asm.part("ShopFront", collision=lambda: [((0, 0.05, 0), (w, 0.17, 0.25)),
                                                  ((0, 0.05, 0), (0.06, 0.17, top)),
                                                  ((w - 0.06, 0.05, 0), (w, 0.17, top))])
    D = "TN_Alu_Dark"
    zt = min(top, 2.25)
    f.box((0, 0.05, 0), (w - 1.0, 0.17, 0.25), D)                                   # allège
    f.box((0, 0.05, zt - 0.05), (w, 0.17, zt), D)
    for x in (0.0, 1.0, w - 1.0, w):
        f.box((max(0, x - 0.03), 0.05, 0), (min(w, x + 0.03), 0.17, top), D)
    windows.add_glass(asm, "Glass_1", 0.03, 0.25, 0.97, zt - 0.05, 0.11, "ShopFront")
    windows.add_glass(asm, "Glass_2", 1.03, 0.25, w - 1.03, zt - 0.05, 0.11, "ShopFront")
    if top - zt > 0.1:
        windows.add_glass(asm, "Glass_T", 0.03, zt, w - 0.03, top, 0.11, "ShopFront")
    # porte vitrée de la boutique (ouvre vers l'intérieur)
    x0, x1 = w - 0.97, w - 0.03
    d = asm.part("Door", pivot=(x1, 0.13, 0.0), motion=dict(type="hinge", axis="Z", min=-95, max=0))
    windows.sash_geo(d, x0, 0.0, x1, zt - 0.05, 0.09, 0.13, 0.06, D)
    windows.add_glass(asm, "Glass_D", x0 + 0.06, 0.06, x1 - 0.06, zt - 0.11, 0.11, "Door")
    d.box((x0 + 0.05, 0.05, 0.9), (x0 + 0.07, 0.09, 1.4), "TN_Metal_Galva")         # bâton de maréchal


def _shop(asm, w, h, state, grille):
    bh = 0.32
    top = h - bh
    shopfront(asm, w, h, min(2.3, top))
    roller_parts(asm, 0.04, w - 0.04, top, 0.0, -0.005 if not grille else -0.01,
                 (0, -0.04 if grille else -0.02, top, w, 0.04 if grille else 0.3, h),
                 [(0.0, 0.05), (w - 0.05, w)], state=state, grille=grille, lock=not grille)
    return dict(curtain="grille" if grille else "slats"), {}


def st_shop_shutter(asm, w, h, state=None):
    return _shop(asm, w, h, state, grille=False)


def st_shop_grille(asm, w, h, state=None):
    return _shop(asm, w, h, state, grille=True)


STYLES = [
    ("RollUp", st_rollup, ["G1"], ["garage", "rollup", "metal"]),
    ("Sectional", st_sectional, ["G1"], ["garage", "sectional", "modern"]),
    ("Swing", st_swing, ["G1"], ["garage", "swing", "metal", "old"]),
    ("SwingWicket", st_swing_wicket, ["G1"], ["garage", "swing", "wicket", "metal", "typical"]),
    ("Folding", st_folding, ["G1"], ["garage", "folding", "accordion", "metal"]),
    ("Tilting", st_tilting, ["G1"], ["garage", "tilting", "basculante", "metal", "typical"]),
    ("ShopShutter", st_shop_shutter, ["SH"], ["shop", "rideau_metallique", "shopfront"]),
    ("ShopGrille", st_shop_grille, ["SH"], ["shop", "rideau_metallique", "grille", "shopfront"]),
]


def build_family(kit, family, styles, interior_depth=GARAGE_DEPTH, interior_z0=0.0, openings=None, couleurs=None):
    """Commun aux portes de garage, volets et portails : une pièce par modèle, le moteur l'ouvre.
    couleurs : {style: [{matière: autre matière}]}, les autres teintes possibles.
    openings : dictionnaire d'ouvertures propre à la famille (défaut : OPENINGS des murs)."""
    built = []
    for style, fn, oids, tags in styles:
        for oid in oids:
            o = (openings or OPENINGS)[oid]
            asm = Assembly()
            meta, _ = fn(asm, o["w"], o["h"], None)
            if interior_depth:
                windows.add_interior(asm, o["w"], o["h"], z0=interior_z0, depth=interior_depth)
            built.append((style, oid, tags, asm, dict(style=style, opening=oid, w=o["w"], h=o["h"],
                                                      interior_depth=interior_depth, **meta)))
    windows.make_glass(kit, {s for *_, asm, _m in built for s in asm.glass_sizes()})
    for style, oid, tags, asm, meta in built:
        meta = dict(meta, glass=[list(s) for s in asm.glass_sizes()])
        if couleurs and style in couleurs:
            meta["couleurs"] = couleurs[style]
        add_assembly(kit, family, f"{style}_{oid}", asm, tags=tags + [f"opening_{oid}"], meta=meta)


def build(kit):
    build_family(kit, "GarageDoors", STYLES)
