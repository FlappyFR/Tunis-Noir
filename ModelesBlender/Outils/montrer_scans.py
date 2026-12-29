"""Aligne les modèles scannés dans la salle d'examen, à la même échelle. blender -b --factory-startup -P montrer_scans.py -- sortie.jpg nom,nom,... [--px=2200] [--ech=20]"""
import os
import sys
import bpy
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import photographier as ph                                              # noqa: E402
(sortie, noms), o = ph.options()
S = os.path.join(ph.PROJET, "ModelesBlender", "Sources", "Modeles")
sc = ph.ouvrir(1000, int(o.get("ech", 20)))
x = 0.0
haut = 0.5
for n in noms.split(","):
    n, _, filtre = n.partition(":")
    with bpy.data.libraries.load(os.path.join(S, n, n + ".blend")) as (a, b):
        b.objects = [q for q in a.objects if not q.startswith("wdg") and (not filtre or filtre in q) and not any(k in q for k in ("LOD1", "LOD2", "LOD3", "LOD4", "LOD5"))]
    L = [q for q in b.objects if q and q.type == "MESH"]
    for q in L:
        sc.collection.objects.link(q)
    bpy.context.view_layer.update()
    P = [q.matrix_world @ Vector(c) for q in L for c in q.bound_box]
    lo, hi = Vector([min(p[i] for p in P) for i in range(3)]), Vector([max(p[i] for p in P) for i in range(3)])
    d = Vector((x - lo.x + 0.15, -(lo.y + hi.y) / 2, -lo.z))
    for q in L:
        if q.parent not in L:
            q.location += d
    x += hi.x - lo.x + 0.25
    haut = max(haut, hi.z - lo.z)
    print("SCAN", n, len(L), [round(v, 2) for v in hi - lo], round(x, 2))
for k in ("Cube_1m", "Panneau_Gris_18", "Silhouette_175"):
    bpy.data.objects[k].hide_render = True
cam = bpy.data.objects["Cam_15m"]
c = Vector((x / 2, 0, haut / 2))
cam.location = c + Vector((-x * 0.15, -20, 5))
cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
px = int(o.get("px", 2200))
sc.render.resolution_x, sc.render.resolution_y = px, int(px * (haut + 0.35) / (x + 0.2))
cam.data.sensor_width, cam.data.sensor_fit = 36, "HORIZONTAL"
cam.data.lens = 36 * (c - cam.location).length / (x + 0.2)
print("VU", ph.rendre(sc, cam, sortie))
