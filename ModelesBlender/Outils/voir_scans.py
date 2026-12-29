"""Les scans allégés : images, puis fil de fer dessous. blender -b --factory-startup -P voir_scans.py -- sortie.jpg nom,nom"""
import os
import sys
import bpy
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import photographier as ph                                              # noqa: E402
import matieres_pieces as mp                                            # noqa: E402
(sortie, noms), o = ph.options()
sc = ph.ouvrir(1000, int(o.get("ech", 24)))
x, H = 0.0, 0.5
for n in noms.split(","):
    with bpy.data.libraries.load(os.path.join(ph.PROJET, "ModelesBlender", "Scans", n + ".blend")) as (a, b):
        b.objects = [n + ".0"]
    q = b.objects[0]
    q.data.materials.append(mp.scan(n))
    for z, fil in ((0.0, False), (0.0, True)):
        p = q if not fil else q.copy()
        if fil:
            p.data = q.data.copy()
            p.data.materials.clear()
            m = p.modifiers.new("f", "WIREFRAME")
            m.thickness = 0.002
        sc.collection.objects.link(p)
        d = q.dimensions
        p.location = (x + d.x / 2 + 0.1, 0, 0)
        p.rotation_euler.z = 0.5
        x += d.x + 0.3
    H = max(H, d.z)
for k in ("Cube_1m", "Panneau_Gris_18", "Silhouette_175"):
    bpy.data.objects[k].hide_render = True
cam = bpy.data.objects["Cam_15m"]
c = Vector((x / 2, 0, H / 2))
cam.location = c + Vector((0, -12, 3))
cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
px = int(o.get("px", 2000))
sc.render.resolution_x, sc.render.resolution_y = px, int(px * (H + 0.35) / (x + 0.2))
cam.data.sensor_width, cam.data.sensor_fit = 36, "HORIZONTAL"
cam.data.lens = 36 * (c - cam.location).length / (x + 0.2)
print("VU", ph.rendre(sc, cam, sortie))
