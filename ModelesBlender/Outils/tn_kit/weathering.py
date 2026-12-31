"""Couleurs de sommets de préparation au vieillissement (calque « Col_Weathering », coins de faces).

Convention (identique pour tous les assets, valeurs linéaires de 0 à 1) :
  R = exposition aux COULURES : sous les appuis de fenêtre (zone mémorisée par le mur),
      et sous tout débord de l'asset lui-même (corniche, dalle, casquette, coffre...).
  G = HUMIDITÉ / remontées : pied de l'asset, sur 0.6 m, pour les familles posées au sol
      ou sur une terrasse. Le moteur la module par la hauteur réelle dans le monde
      (un mur du 3e étage ne touche pas le sol).
  B = USURE DES ARÊTES : faces étroites (<= 30 cm : encadrements, tableaux, nez de dalle,
      lames, barreaux) le long de leurs arêtes saillantes ; les grandes faces restent à 0.
  A = SOUPLESSE pour les déformations du moteur (0 = rigide, 1 = tôle / barreau fin), voir deform.py.

Les dégradés suivent les sommets : les murs reçoivent des découpes de support
(core.DAMP_CUT, core.STREAK_LEN) pour que ces dégradés soient doux.
"""
import math

import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from .core import face_basis
from .palette import DETOURES

LAYER = "Col_Weathering"
G_HEIGHT = 0.6
R_OVERHANG = 0.8
EDGE_FACE_MAX = 0.30
NO_WEATHER = {"TN_Led_Green", "TN_Neon", "TN_Frigo_Fond", "TN_Glass", "TN_Glass_Frosted", "TN_Glass_Edge", "TN_Light_Emissive", "TN_Interior"} | DETOURES


def _smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def _face_min_extent(f):
    right, up = face_basis(f.normal)
    us = [v.co.dot(right) for v in f.verts]
    vs = [v.co.dot(up) for v in f.verts]
    return min(max(us) - min(us), max(vs) - min(vs))


def _edge_convexity(e):
    if len(e.link_faces) != 2:
        return 1.0                      # arête libre (bord de pièce) : exposée
    a = e.calc_face_angle_signed(0.0)   # positif = saillant, négatif = rentrant
    return max(0.0, min(1.0, a / (math.pi / 2)))


def apply(me, streaks=(), damp=False):
    bm = bmesh.new()
    bm.from_mesh(me)
    if not bm.faces:
        bm.free()
        return
    bm.faces.ensure_lookup_table()
    bvh = BVHTree.FromBMesh(bm)
    zmin = min(v.co.z for v in bm.verts)
    col = bm.loops.layers.float_color.new(LAYER)
    soft = bm.verts.layers.float.get("tn_soft")          # A = souplesse (deform.py)
    up = Vector((0.0, 0.0, 1.0))
    # vitrages et surfaces émissives : aucun vieillissement (géré par leur propre matériau)
    skip = {i for i, m in enumerate(me.materials)
            if m is not None and m.get("tn_semantic", "") in NO_WEATHER}
    for f in bm.faces:
        if f.material_index in skip:
            for loop in f.loops:
                loop[col] = (0.0, 0.0, 0.0, 0.0)
            continue
        n = f.normal
        vertical = abs(n.z) < 0.7
        narrow = _face_min_extent(f) <= EDGE_FACE_MAX
        cen = f.calc_center_median()
        in_streak = [s for s in streaks
                     if vertical and n.y < -0.5 and abs(cen.y - s[4]) < 0.02
                     and s[0] - 1e-4 <= cen.x <= s[1] + 1e-4 and s[2] - s[3] - 1e-4 <= cen.z <= s[2] + 1e-4]
        for loop in f.loops:
            c = loop.vert.co
            # R : coulures
            r = 0.0
            for x0, x1, ztop, L, _ in in_streak:
                r = max(r, _smooth((c.z - (ztop - L)) / L))
            if vertical:
                o = c + n * 0.004
                hit, hn, _, d = bvh.ray_cast(o, up, R_OVERHANG)
                if hit is not None and hit.z < zmin + 1e-3:
                    # face de pose de l'asset (dessous au sol) touchée par la tangente : ce n'est pas un débord
                    hit, hn, _, d = bvh.ray_cast(o + up * 0.002, up, R_OVERHANG)
                if hit is not None and hn.z < -0.3:
                    r = max(r, (1.0 - d / R_OVERHANG) ** 1.5)
            # G : humidité en pied
            g = (1.0 - _smooth((c.z - zmin) / G_HEIGHT)) if (damp and n.z > -0.5) else 0.0
            # B : usure des arêtes
            b = 0.0
            if narrow:
                b = max(_edge_convexity(loop.edge), _edge_convexity(loop.link_loop_prev.edge))
            loop[col] = (r, g, b, loop.vert[soft] if soft is not None else 0.0)
    bm.to_mesh(me)
    bm.free()
    attr = me.color_attributes.get(LAYER)
    if attr is not None:
        me.color_attributes.active_color = attr
        try:
            me.color_attributes.render_color_index = me.color_attributes.find(LAYER)
        except AttributeError:
            pass
