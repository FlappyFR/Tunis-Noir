"""Plis de toile : une vraie toile simulée dans Blender (tissu trop grand de quelques % entre deux barres), relevée en relief, normale et creux.
blender -b --factory-startup -P cuire_plis.py      -> Matieres/_Plis/Plis_Hauteur|Normal|Creux (2 x 2 m, répétée en miroir)
"""
import json
import os
import sys
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from compo import F, _ecrire, lisser, normale_de, occlusion                # noqa: E402

COTE, M, N = 2.0, 150, 1024
SORTIE = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Matieres", "_Plis")


def simuler():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    v = [(COTE * i / M, COTE * j / M, 0.004 * np.sin(9.0 * i / M + 3.1 * np.sin(5 * j / M)) + 0.003 * np.sin(23.0 * j / M + 2.0 * np.sin(7 * i / M))) for j in range(M + 1) for i in range(M + 1)]
    f = [(j * (M + 1) + i, j * (M + 1) + i + 1, (j + 1) * (M + 1) + i + 1, (j + 1) * (M + 1) + i) for j in range(M) for i in range(M)]
    me = bpy.data.meshes.new("Toile")
    me.from_pydata(v, [], f)
    o = bpy.data.objects.new("Toile", me)
    bpy.context.scene.collection.objects.link(o)
    g = o.vertex_groups.new(name="Tenue")
    g.add([j * (M + 1) + i for j in (0, M) for i in range(M + 1)], 1.0, "REPLACE")
    # au repos la toile est plate ; ses deux bords sont tenus un peu de biais et pas partout pareil : les plis naissent en travers, jamais réguliers
    o.shape_key_add(name="Tendue")
    k = o.shape_key_add(name="Repos")
    for i, q in enumerate(k.data):
        q.co = me.vertices[i].co.copy()
    for i, q in enumerate(o.data.shape_keys.key_blocks["Tendue"].data):
        x, y, z = q.co
        t = y / COTE
        q.co = (x + (0.050 * np.sin(2.3 * x + 0.5) + 0.022 * np.sin(6.1 * x + 2.0)) * t - 0.030 * np.sin(4.0 * x) * (1 - t), y * (1 - 0.006 - 0.010 * np.sin(1.7 * x + 0.4) ** 2), z)
    m = o.modifiers.new("Tissu", "CLOTH")
    s = m.settings
    s.effector_weights.gravity = 0.25
    s.quality, s.mass = 8, 0.35                                           # coton enduit, 350 g/m2
    s.tension_stiffness = s.compression_stiffness = 40
    s.shear_stiffness, s.bending_stiffness = 20, 3.0
    s.tension_damping = s.compression_damping = s.shear_damping = 12
    s.bending_damping, s.air_damping = 1.0, 2.5
    s.vertex_group_mass, s.pin_stiffness = "Tenue", 4.0
    s.rest_shape_key = o.data.shape_keys.key_blocks["Repos"]
    s.shrink_min = s.shrink_max = -0.010
    e = bpy.data.objects.new("Vent", None)                                # souffle qui casse la symétrie, coupé avant la fin
    bpy.context.scene.collection.objects.link(e)
    e.location = (0.7, 0.9, -1.0)
    with bpy.context.temp_override(object=e, active_object=e, selected_objects=[e]):
        bpy.ops.object.forcefield_toggle()
    e.field.type, e.field.strength, e.field.size, e.field.seed = "TURBULENCE", 9.0, 0.45, 7
    e.field.keyframe_insert("strength", frame=30)
    e.field.strength = 0.0
    e.field.keyframe_insert("strength", frame=45)
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 1, 110
    for k in range(1, 111):
        sc.frame_set(k)
    d = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    P = np.empty(len(d.data.vertices) * 3, np.float32)
    d.data.vertices.foreach_get("co", P)
    P = P.reshape(-1, 3)
    print("toile : z", P[:, 2].min().round(3), P[:, 2].max().round(3))
    return P, f


def relever(P, f):
    a = BVHTree.FromPolygons([Vector(p) for p in P], f)
    bas = Vector((0, 0, -1))
    n = 512
    Z = np.zeros((n, n), F)
    for y in range(n):
        for x in range(n):
            q = a.ray_cast(Vector(((x + 0.5) / n * COTE * 0.84 + 0.16, (1 - (y + 0.5) / n) * COTE * 0.72 + 0.28, 5.0)), bas)
            Z[y, x] = q[0].z if q[0] else np.nan
    print("trous", int(np.isnan(Z).sum()))
    Z = np.where(np.isnan(Z), np.nanmean(Z), Z)
    b = np.pad(Z, n // 2, "reflect")
    h = (Z - lisser(b, 0.11 / (COTE / n))[n // 2:-n // 2 or None, n // 2:-n // 2 or None]) * 1000        # mm, sans le grand creux (il est dans la géométrie)
    h = np.repeat(np.repeat(h, N // n, 0), N // n, 1)
    h = lisser(np.pad(h, 32, "reflect"), 2.0)[32:-32, 32:-32]
    y, x = np.meshgrid(np.arange(N), np.arange(N), indexing="ij")          # pente nulle aux quatre bords : la répétition en miroir ne fait aucun pli cassé
    w = np.clip(1 - np.minimum(np.minimum(x, N - 1 - x), np.minimum(y, N - 1 - y)) / 80.0, 0, 1)
    w = (w * w * (3 - 2 * w)).astype(F)
    h = h * (1 - w) + lisser(np.pad(h, 128, "reflect"), 30.0)[128:-128, 128:-128] * w
    print("plis mm : p1", np.percentile(h, 1).round(1), "p99", np.percentile(h, 99).round(1))
    return h


h = relever(*simuler())
os.makedirs(SORTIE, exist_ok=True)
px = N / COTE
b = np.pad(h, 64, "reflect")
n = normale_de(b, px, 1.0)[64:-64, 64:-64]
o = occlusion(b, px, 1.0)[64:-64, 64:-64]
lo, hi = np.percentile(h, 0.2), np.percentile(h, 99.8)
_ecrire(os.path.join(SORTIE, "Plis_Hauteur.png"), np.clip((h - lo) / (hi - lo), 0, 1), 16)
_ecrire(os.path.join(SORTIE, "Plis_Normal.png"), n * 0.5 + 0.5, 8)
_ecrire(os.path.join(SORTIE, "Plis_Creux.jpg"), np.clip(o, 0, 1), 8, 93)
json.dump(dict(nom="_Plis", taille_m=[COTE, COTE], profondeur_mm=round(float(hi - lo), 1), sources=["simulation de tissu Blender (cuire_plis.py)"], note="répétée en miroir"), open(os.path.join(SORTIE, "fiche.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("PLIS", round(float(hi - lo), 1), "mm")
