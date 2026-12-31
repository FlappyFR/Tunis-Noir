"""Mur d'échantillons : des matières de la palette côte à côte, 2 m sur 3 m chacune, dans la lumière de la salle d'examen.

    blender -b --factory-startup -P echantillons.py -- sortie.jpg TN_Wall_Worn TN_Brick_Pink ... [--tex=1024] [--ech=16]
"""
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import matieres_pieces as mp                                            # noqa: E402
import photographier as ph                                              # noqa: E402

(sortie, *cles), o = ph.options()
sc = ph.ouvrir(1000, int(o.get("ech", 16)))
sc.render.use_simplify = True
sc.cycles.texture_limit_render = o.get("tex", "1024")
P, C = 260, 7
W, H = 2.0, 3.0
n = len(cles)
L = min(n, C)
for i, c in enumerate(cles):
    x, z = (i % C) * (W + 0.08), -(i // C) * (H + 0.12)
    me = bpy.data.meshes.new(c)
    me.from_pydata([(x, 0, z), (x + W, 0, z), (x + W, 0, z + H), (x, 0, z + H)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name="UVMap").data
    for q, (u, v) in zip(uv, ((0, 0), (W, 0), (W, H), (0, H))):
        q.uv = (u, v)
    ob = bpy.data.objects.new(c, me)
    sc.collection.objects.link(ob)
    me.materials.append(mp.materiau(c))
    print("ECHANTILLON", i // C + 1, i % C + 1, c)
for k in ("Cube_1m", "Panneau_Gris_18", "Silhouette_175"):
    bpy.data.objects[k].hide_render = True
for x in bpy.data.objects:                                              # le sol cacherait la deuxième rangée
    if x.type == "MESH" and x.name not in cles and x.users_scene and "ol" in x.name:
        x.hide_render = True
lig = (n + C - 1) // C
larg, haut = L * (W + 0.08), lig * (H + 0.12)
cam = bpy.data.objects["Cam_15m"]
v = Vector((larg / 2 - 0.04, 0, H - haut / 2 + 0.06))
cam.location = v + Vector((0, -24, 0))
cam.rotation_euler = (v - cam.location).to_track_quat("-Z", "Y").to_euler()
sc.render.resolution_x, sc.render.resolution_y = int(larg * P / 2.6), int(haut * P / 2.6)
cam.data.sensor_width, cam.data.sensor_fit, cam.data.lens = 36, "HORIZONTAL", 36 * 24 / larg
print("RENDU", ph.rendre(sc, cam, sortie), "s")
