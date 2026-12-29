"""Essai de translucidité : la même pièce, soleil devant puis soleil derrière. blender -b --factory-startup -P soleil_derriere.py -- SORTIE PX FAM:NOM ..."""
import math
import os
import sys
import bpy
from mathutils import Euler, Vector
A = sys.argv[sys.argv.index("--") + 1:]
SORTIE, PX, L = A[0], int(A[1]), A[2:]
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.makedirs(SORTIE, exist_ok=True)
for a in L:
    fam, nom = a.split(":")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    with bpy.data.libraries.load(os.path.join(R, "Pieces", fam + ".blend")) as (de, vers):
        vers.objects = [n for n in de.objects if n == nom or n.startswith(nom + ".") and "LOD" not in n and "COL" not in n.upper()]
    for o in vers.objects:
        if o and o.type == "MESH" and not o.hide_render and "Trace" not in o.name:
            s.collection.objects.link(o)
    s.view_layers[0].update()
    P = [o.matrix_world @ Vector(c) for o in s.collection.objects if o.type == "MESH" for c in o.bound_box]
    lo, hi = (Vector([f(p[k] for p in P) for k in range(3)]) for f in (min, max))
    c, d = (lo + hi) / 2, (hi - lo).length
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    s.collection.objects.link(cam)
    s.camera, cam.data.lens = cam, 50
    v = Vector((0.45, -1.0, -0.22 if fam == "AWN" and "Terrace" not in nom or "Parasol" in nom else 0.05)).normalized()
    cam.location = c + v * d * 1.05
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    w = bpy.data.worlds.new("Ciel")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.58, 0.85, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.45
    s.world = w
    sol = bpy.data.objects.new("Soleil", bpy.data.lights.new("Soleil", "SUN"))
    sol.data.energy, sol.data.angle, sol.data.color = 5.0, 0.01, (1, 0.93, 0.82)
    s.collection.objects.link(sol)
    s.render.engine = "CYCLES"
    s.cycles.samples, s.cycles.use_denoising = 48, True
    try:
        p = bpy.context.preferences.addons["cycles"].preferences
        p.compute_device_type = "HIP"
        p.get_devices()
        for q in p.devices:
            q.use = True
        s.cycles.device = "GPU"
    except Exception:
        pass
    s.render.resolution_x = s.render.resolution_y = PX
    s.render.image_settings.file_format = "JPEG"
    s.view_settings.view_transform = "AgX"
    for t, vers_ in (("devant", Vector((-0.5, 0.9, -0.9))), ("derriere", Vector((0.25, -0.9, -0.75)))):
        sol.rotation_euler = vers_.to_track_quat("-Z", "Y").to_euler()
        s.render.filepath = os.path.join(SORTIE, f"{nom}_{t}.jpg")
        bpy.ops.render.render(write_still=True)
    print("SOLEIL", nom, flush=True)
