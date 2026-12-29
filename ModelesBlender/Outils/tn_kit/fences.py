"""Grillages et clôtures (phase 5) : STRUCTURE (poteaux, jambes de force, fils de tension, cadres)
séparée du REMPLISSAGE (nappe de maille, fils barbelés).

La maille (simple torsion, panneau soudé) est une NAPPE MINCE subdivisée (MB.sheet) portant le slot
M_Fence_Mesh : la maille elle-même viendra d'une texture détourée (alpha) dans le moteur. La nappe est
subdivisée tous les 25 cm : elle peut être pliée, enfoncée ou déchirée sans être refaite.
Les fils (tension, barbelés) sont des tubes subdivisés tous les 10 cm.

Pivot : bas-gauche, au sol, dans l'axe de la clôture (y = 0) ; la clôture court le long de +X.
Les poteaux sont des assets séparés, posés aux ancres 'fence_post' des panneaux.
"""
import math

from .core import MB

MG, MD = "TN_Metal_Galva", "TN_Metal_Dark"
MESH = "TN_Fence_Mesh"          # maille simple torsion galvanisée (texture détourée)
WELDED = "TN_Fence_Welded"      # panneau soudé plastifié vert (texture détourée)
W = 2.5                     # entraxe des poteaux


def _post_anchors(w, h):
    return [dict(name="Post_Start", type="fence_post", pos=(0.0, 0.0, 0.0), props=dict(height=h)),
            dict(name="Post_End", type="fence_post", pos=(w, 0.0, 0.0), props=dict(height=h))]


def _vprof(z0, z1, step=0.25):
    n = max(1, round((z1 - z0) / step))
    return [(0.0, z0 + (z1 - z0) * i / n) for i in range(n + 1)]


# --------------------------------------------------------------------------- #
# Simple torsion (grillage souple sur fils de tension)
# --------------------------------------------------------------------------- #
def chainlink_mesh(mb, w=W, h=1.8):
    mb.sheet(0.03, w - 0.03, _vprof(0.05, h - 0.03), MESH, stepx=0.25)


def chainlink_wires(mb, w=W, h=1.8):
    for z in (0.08, h / 2, h - 0.05):                               # fils de tension
        mb.tube((0.0, 0.006, z), (w, 0.006, z), 0.0018, MG, seg=4, step=0.25)


def chainlink_post(mb, h=2.0):
    mb.tube((0, 0, -0.0), (0, 0, h), 0.024, MG, seg=10, step=0.5)
    mb.cyl((0, 0, h), (0, 0, h + 0.03), 0.028, MD, seg=10)                          # chapeau
    for z in (0.08, h * 0.45, h - 0.15):                                             # colliers
        mb.box((-0.012, -0.03, z - 0.01), (0.012, -0.02, z + 0.01), MG)


def chainlink_post_corner(mb, h=2.0):
    chainlink_post(mb, h)
    for d in ((1, 0), (0, 1)):                                                       # jambes de force
        mb.tube((0, 0, h * 0.62), (d[0] * 0.9, d[1] * 0.9, 0.0), 0.017, MG, seg=8, step=0.25)


# --------------------------------------------------------------------------- #
# Panneau rigide soudé (plis en V de raidissement), sur poteaux à platine
# --------------------------------------------------------------------------- #
def welded_profile(h=1.5):
    """Profil d'un panneau rigide : trois plis en V de 4 cm de profondeur."""
    pts = []
    folds = [0.2, h / 2, h - 0.2]
    z = 0.05
    step = 0.1
    while z < h - 0.02:
        y = 0.0
        for f in folds:
            if abs(z - f) < 0.06:
                y = 0.04 * (1 - abs(z - f) / 0.06)
        pts.append((y, z))
        z += step if not any(abs(z - f) < 0.08 for f in folds) else 0.02
    pts.append((0.0, h - 0.02))
    return pts


def welded_mesh(mb, w=W, h=1.5):
    mb.sheet(0.04, w - 0.04, welded_profile(h), WELDED, stepx=0.25)


def welded_frame(mb, w=W, h=1.5):
    """Fils de rive (haut et bas) soudés au panneau : structure du panneau."""
    for z in (0.05, h - 0.02):
        mb.rod((0.04, 0, z), (w - 0.04, 0, z), 0.006, 0.006, MD, step=0.25)


def welded_post(mb, h=1.6):
    mb.rod((0, 0, 0), (0, 0, h), 0.06, 0.04, MD, step=0.5)
    mb.box((-0.1, -0.1, 0.0), (0.1, 0.1, 0.008), MD)                                # platine
    for z in (0.25, h / 2, h - 0.2):                                                 # attaches
        mb.box((-0.035, -0.035, z - 0.02), (0.035, -0.02, z + 0.02), MD)


# --------------------------------------------------------------------------- #
# Barbelé sur crête de mur
# --------------------------------------------------------------------------- #
def barbed_brackets(mb, w=W):
    for x in (0.05, w / 2, w - 0.05):
        mb.rod((x, 0, 0), (x, 0, 0.12), 0.03, 0.005, MD, step=0.12)
        mb.rod((x, 0, 0.12), (x, -0.2, 0.35), 0.03, 0.005, MD, step=0.1)


def barbed_wires(mb, w=W):
    for k in range(3):
        t = (k + 1) / 3
        y, z = -0.2 * t * 0.95, 0.12 + 0.23 * t * 0.95
        mb.tube((0.0, y, z), (w, y, z), 0.0016, MG, seg=4, step=0.1)
        x = 0.06
        while x < w - 0.04:                                                          # ardillons
            mb.beam((x - 0.012, y - 0.008, z), (x + 0.012, y + 0.008, z), 0.002, 0.002, MG)
            mb.beam((x - 0.012, y + 0.008, z), (x + 0.012, y - 0.008, z), 0.002, 0.002, MG)
            x += 0.12


# --------------------------------------------------------------------------- #
def build(kit):
    from mathutils import Matrix
    from .core import transformed

    from .assembly import add_parties

    def add(variant, mb, tags, meta, anchors=(), role=None):
        kit.add("Fences", variant, mb, tags=["fence"] + tags + ([role] if role else []),
                meta=dict(meta, role=role) if role else meta, anchors=anchors)

    # simple torsion
    h = 1.8
    S, I = MB(), MB()
    chainlink_wires(S, W, h)
    chainlink_mesh(I, W, h)
    meta = dict(style="ChainLink", length=W, height=h, post_spacing=W,
                mesh_texture="alpha-cutout chain-link texture on M_Fence_Mesh, 1 UV unit = 1 m")
    add_parties(kit, "Fences", "ChainLink_Panel_W250_H180", S, I, "Mesh", tags=["fence", "chainlink"], meta=meta, anchors=_post_anchors(W, h))
    mb = MB()
    chainlink_post(mb, 2.0)
    add("ChainLink_Post_H200", mb, ["chainlink", "post"], dict(style="ChainLink", height=2.0), (), "structure")
    mb = MB()
    chainlink_post_corner(mb, 2.0)
    add("ChainLink_PostCorner_H200", mb, ["chainlink", "post", "corner"],
        dict(style="ChainLink", height=2.0, struts="+X and +Y"), (), "structure")
    # panneau rigide
    h = 1.5
    S, I = MB(), MB()
    welded_frame(S, W, h)
    welded_mesh(I, W, h)
    meta = dict(style="WeldedMesh", length=W, height=h, post_spacing=W,
                mesh_texture="alpha-cutout welded mesh texture (5 x 20 cm) on M_Fence_Welded")
    add_parties(kit, "Fences", "WeldedMesh_Panel_W250_H150", S, I, "Mesh", tags=["fence", "welded", "rigid"], meta=meta, anchors=_post_anchors(W, h))
    mb = MB()
    welded_post(mb, 1.6)
    add("WeldedMesh_Post_H160", mb, ["welded", "post"], dict(style="WeldedMesh", height=1.6), (), "structure")
    # barbelé de crête de mur
    S, I = MB(), MB()
    barbed_brackets(S, W)
    barbed_wires(I, W)
    meta = dict(style="BarbedWire", length=W, placement="top of a wall, outer face toward -Y")
    add_parties(kit, "Fences", "BarbedWire_W250", S, I, "Wires", tags=["fence", "barbed", "wall_top"], meta=meta)
