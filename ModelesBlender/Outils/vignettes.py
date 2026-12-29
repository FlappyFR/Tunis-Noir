"""Donne à chaque pièce son image dans l'Asset Browser, découpée dans les planches de la famille.

    blender -b --factory-startup -P vignettes.py -- FAM [FAM ...] [--planches=dossier]
"""
import glob
import json
import os
import sys

import bpy
import numpy as np

ICI = os.path.dirname(os.path.abspath(__file__))
RACINE = os.path.dirname(ICI)
A = sys.argv[sys.argv.index("--") + 1:]
O = {a[2:].split("=")[0]: a.split("=", 1)[1] for a in A if a.startswith("--")}
PL = O.get("planches", os.path.join(os.path.dirname(RACINE), "docs", "Planches_Realistes"))
C = 256
for fam in [a for a in A if not a.startswith("--")]:
    p = os.path.join(RACINE, "Pieces", fam + ".blend")
    bpy.ops.wm.open_mainfile(filepath=p)
    n = 0
    for j in sorted(glob.glob(os.path.join(os.environ["TEMP"], f"planche_{fam}_*.json"))):
        d = json.load(open(j))
        f = os.path.join(PL, os.path.basename(j)[8:-5] + ".jpg")
        if not os.path.exists(f):
            continue
        im = bpy.data.images.load(f)
        W, H = im.size
        a = np.empty(W * H * 4, np.float32)
        im.pixels.foreach_get(a)
        a = a.reshape(H, W, 4)                                            # la ligne 0 est en bas
        for nom, (x0, y0, x1, y1) in zip(d["noms"], d["boites"]):
            c = max(x1 - x0, y1 - y0) * 1.08 + 8                          # carré autour de la pièce
            cx, cy = (x0 + x1) / 2, H - (y0 + y1) / 2
            iy = np.clip((cy - c / 2 + (np.arange(C) + 0.5) * c / C).astype(int), 0, H - 1)
            ix = np.clip((cx - c / 2 + (np.arange(C) + 0.5) * c / C).astype(int), 0, W - 1)
            q = a[iy][:, ix].copy()
            if c > C * 1.5:                                                # réduction douce des grandes pièces
                k = 3
                q = sum(a[np.clip((cy - c / 2 + (np.arange(C) + (s + 0.5) / k) * c / C).astype(int), 0, H - 1)][:, np.clip((cx - c / 2 + (np.arange(C) + (t + 0.5) / k) * c / C).astype(int), 0, W - 1)] for s in range(k) for t in range(k)) / k ** 2
            q[..., 3] = 1
            ids = [x for x in (bpy.data.collections.get(nom), bpy.data.objects.get(nom)) if x is not None and x.asset_data]
            for x in ids:
                v = x.preview_ensure()
                v.image_size = (C, C)
                v.image_pixels_float.foreach_set(q.astype(np.float32).ravel())
                n += 1
        bpy.data.images.remove(im)
    marques = sum(1 for x in [*bpy.data.objects, *bpy.data.collections] if x.asset_data)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=p, compress=True)
    print("VIGNETTES", fam, n, "sur", marques, "pièces de l'Asset Browser", flush=True)
