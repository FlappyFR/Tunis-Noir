"""Planches d'une famille : les pièces côte à côte, à la même échelle, dans la lumière de la salle d'examen.

    blender -b --factory-startup -P planche.py -- <Pieces/FAM.blend> [--noms=expression] [--sortie=dossier] [--pxm=150] [--ech=40] [--part=1/3] [--usure=0.4]

Une image par rangée (16 m de large au plus). --part : ne faire qu'une rangée sur n (plusieurs processus en même temps).
"""
import json
import math
import os
import re
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import photographier as ph                                              # noqa: E402

(fichier,), o = ph.options()
FAM = os.path.basename(fichier)[:-6]
F = {p["name"]: p for p in json.load(open(fichier[:-6] + ".json", encoding="utf-8"))["pieces"]}
noms = [n for n in sorted(F) if re.search(o.get("noms", ""), n)]
PXM = float(o.get("pxm", 150))
LARG = float(o.get("larg", 2400)) / PXM
sortie = o.get("sortie", os.path.join(ph.PROJET, "docs", "Planches_Realistes"))
JEU = 0.55


def rangees():
    R, L = [[]], 1.2
    for n in noms:
        w = F[n]["size"][0] + JEU
        if R[-1] and L + w > LARG:
            R.append([])
            L = 1.2
        R[-1].append(n)
        L += w
    return R


def rangee(i, L):
    sc = ph.ouvrir(1000, int(o.get("ech", 40)))
    racines = ph.charger(fichier, L)
    tous = [m for r in racines.values() for m in ph.membres(r)]
    niveaux = [float(k) for k in o.get("usure", "0.4").split(",")]        # toute la rangée à 0, 0,4 ou 1 ; plusieurs valeurs : une image, un étage par valeur
    ph.regler(tous, niveaux[0])
    x, places, haut = -LARG / 2 + 0.05, [], 2.2
    for n in L:
        w = F[n]["size"][0]
        r = racines[n]
        objs, mur = ph.poser(r, n, F[n]["meta"], False)
        lo, hi = ph.boite([m for m in objs if not m.name.endswith((".Traces", ".Interior"))])
        cx = x + JEU / 2 + w / 2
        dx = cx - (lo.x + hi.x) / 2
        r.location.x += dx
        bpy.context.view_layer.update()
        if ph.murale(n):
            meta = F[n]["meta"]
            trou = None
            if meta.get("w") and FAM in ("WIN", "DOOR", "GARAGE", "SHUT"):
                trou = (r.location.x - cx, r.location.x - cx + meta["w"], r.location.z, r.location.z + meta["h"])
            m = ph.fond(trou, larg=w + JEU, haut=max(3.4, hi.z + 0.3))
            uv = m.data.uv_layers[0].data
            for q in uv:
                q.uv.x += cx
            m.location.x = cx
        places.append((n, cx, lo.z, hi.z, w, lo.y))
        haut = max(haut, hi.z)
        x += w + JEU
    fin = x
    mural = any(ph.murale(n) for n in L)
    H = max(3.4 if mural else haut + 0.4, haut + 0.3)
    s = bpy.data.objects["Silhouette_175"]
    s.location = (fin + 0.45, -0.3, 0)
    for k in ("Cube_1m", "Panneau_Gris_18"):
        bpy.data.objects[k].hide_render = True
    cam = bpy.data.objects["Cam_15m"]
    d = 24.0
    larg = fin + LARG / 2 + 0.95
    cam.location = (-LARG / 2 + larg / 2, -d, H / 2 - 0.1 + (1.2 if not mural else 0.0))
    cible = Vector((-LARG / 2 + larg / 2, 0, H / 2 - 0.1))
    cam.rotation_euler = (cible - cam.location).to_track_quat("-Z", "Y").to_euler()
    W, Hp = int(larg * PXM), int((H + 0.2) * PXM)
    sc.render.resolution_x, sc.render.resolution_y = W, Hp
    cam.data.sensor_width, cam.data.sensor_fit = 36, "HORIZONTAL"
    cam.data.lens = 36 * d / larg
    os.makedirs(sortie, exist_ok=True)
    p = image(i)
    if len(niveaux) == 1:
        t = ph.rendre(sc, cam, p)
    else:
        sc.render.use_persistent_data = True                              # même scène, seul le réglage change
        t, P = 0, []
        for k in niveaux:
            ph.regler(tous, k)
            for m in tous:
                m.update_tag()
            bpy.context.view_layer.update()
            P.append(p[:-4] + f"_tmp{k}.jpg")
            t += ph.rendre(sc, cam, P[-1])
        ph.assembler(P, 1, p)
    json.dump(dict(noms=[q[0] for q in places], larg=W, haut=Hp, boites=[[int((q[1] - q[4] / 2 + LARG / 2) * PXM), int(Hp - (q[3] + 0.2) * PXM), int((q[1] + q[4] / 2 + LARG / 2) * PXM), int(Hp - (q[2] + 0.2) * PXM)] for q in places]),
              open(os.path.join(os.environ.get("TEMP", sortie), f"planche_{FAM}_{i + 1:02d}.json"), "w"))
    print("PLANCHE", p, t, "s :", ", ".join(L), flush=True)


def image(i):
    u = o.get("usure", "0.4")
    return os.path.join(sortie, f"{FAM}_{i + 1:02d}" + (f"_usure_{u}" if u not in ("0.4", "0,0.4,1") else "") + ".jpg")


R = rangees()
a, n = (int(v) for v in o.get("part", "1/1").split("/"))
for i, L in enumerate(R):
    if i % n == a - 1 and not ("suite" in o and os.path.exists(image(i)) and os.path.getmtime(image(i)) > os.path.getmtime(fichier)):      # --suite=1 : reprend là où ça s'est arrêté
        rangee(i, L)
        if "suite" in o:                                                  # une rangée par processus : la mémoire est rendue à chaque fois
            break
print("PLANCHES", FAM, len(R), "rangées", len(noms), "pièces")
