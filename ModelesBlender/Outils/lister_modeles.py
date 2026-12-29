"""Mesure chaque modèle scanné de Sources/Modeles : objets, triangles, dimensions, images. blender -b -P lister_modeles.py -> Sources/Modeles/liste.json"""
import glob, json, os, sys
import bpy
from mathutils import Vector
S = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Sources", "Modeles")
out = {}
for p in sorted(glob.glob(os.path.join(S, "*", "*.blend"))):
    n = os.path.basename(os.path.dirname(p))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(p, link=False) as (a, b):
        b.objects = a.objects
    L = []
    for o in b.objects:
        if o and o.type == "MESH":
            bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.update()
    for o in b.objects:
        if o and o.type == "MESH":
            C = [o.matrix_world @ Vector(c) for c in o.bound_box]
            lo, hi = [min(c[i] for c in C) for i in range(3)], [max(c[i] for c in C) for i in range(3)]
            L.append(dict(nom=o.name, tris=sum(len(f.vertices) - 2 for f in o.data.polygons), lo=[round(x, 3) for x in lo], hi=[round(x, 3) for x in hi], mats=[m.name for m in o.data.materials if m], mod=[m.type for m in o.modifiers]))
    out[n] = dict(objets=L, images=sorted({i.name for i in bpy.data.images if i.type == "IMAGE"}))
json.dump(out, open(os.path.join(S, "liste.json"), "w", encoding="utf-8"), indent=1)
for n, d in out.items():
    print("M", n, len(d["images"]), [(o["nom"][:26], o["tris"], [round(b - a, 2) for a, b in zip(o["lo"], o["hi"])]) for o in d["objets"][:9]])
