"""Panneau d'essai de 4 x 3 m : une matière de mur jugée seule. Il reste dans Examen/, il n'est jamais livré.

    blender -b --factory-startup -P panneau.py -- <Nom> <haut> <bas> [--vues=...] [--px=] [--ech=] [--k2]
"""
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import groupes                                                          # noqa: E402
import photographier as ph                                              # noqa: E402

(nom, haut, bas), o = ph.options()
vues = o.get("vues", "50cm,3m,15m,gris,sans,depl").split(",")
sc = ph.ouvrir(int(o.get("px", 1000)), int(o.get("ech", 48)))
import json                                                             # noqa: E402
P = json.loads(o["reglage"]) if "reglage" in o else {}


def bosse(p, c, r, f=1.0):
    d = ((p.x - c[0]) / r[0]) ** 2 + ((p.z - c[1]) / r[1]) ** 2
    return f * max(0.0, 1 - d) ** 0.6


def masque(p):
    tombe = max(bosse(p, (0.95, 0.75), (1.05, 0.95)), bosse(p, (-0.2, 0.15), (0.9, 0.55), 0.9), bosse(p, (-1.55, 2.35), (0.55, 0.62), 0.85))
    return (0.0, 0.10 + 0.20 * max(0, 1 - p.z / 0.8), max(0.0, 1 - p.z / 1.1) * 0.85, tombe)


def grille(pas):
    nx, nz = round(4 / pas), round(3 / pas)
    me = bpy.data.meshes.new("Panneau")
    me.from_pydata([(-2 + 4 * i / nx, 0, 3 * j / nz) for j in range(nz + 1) for i in range(nx + 1)], [], [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(nz) for i in range(nx)])
    uv = me.uv_layers.new(name="UVMap")
    for l in me.loops:
        v = me.vertices[l.vertex_index].co
        uv.data[l.index].uv = (v.x, v.z)
    ob = bpy.data.objects.new("Panneau", me)
    sc.collection.objects.link(ob)
    return ob


pan = grille(0.5)
ph.masques(pan.data, masque)
pan.data.materials.append(groupes.mur("Panneau_" + nom, haut, bas, k2="k2" in o, **P))

# décalcomanies : réparation au ciment, saignée de câble, fissure, coulures depuis le haut, éclaboussures et sable au pied
D = []
if o.get("decals") != "non":
    for z, x, h, e, mi in (("ciment_a", 0.78, 1.70, 0.90, False), ("ciment_saignee", 1.62, 0.55, 1.1, False), ("fissure_b", -0.62, 1.06, 1.0, False), ("coulures_a", -0.75, 1.80, 1.02, False), ("coulure_fine", 1.0, 2.36, 0.98, False), ("coulures_b", 0.60, 1.95, 0.88, True)):
        D.append(groupes.decal(z, (x, -0.002 - 0.0004 * len(D), h), ech=e, miroir=mi))
    D.append(groupes.decal("eclaboussures", (-2, -0.0052, 0), longueur=4.0, dec_u=0.6))
    D.append(groupes.decal("sable", (-2, 0, 0.003), axe_v=(0, -1, 0), longueur=4.0, ech=1.0))
    for d in D:
        sc.collection.objects.link(d)


def depl():
    """Copie très découpée avec un vrai déplacement, seulement pour l'image 8."""
    pan.hide_render = True
    for d in D:
        d.location.y -= 0.016 if d.name != "Decal_sable" else 0
    f = grille(0.004)
    a = pan.data.color_attributes[groupes.COUCHE].data
    n = 9
    d = f.data.color_attributes.new(groupes.COUCHE, "FLOAT_COLOR", "POINT")
    for v, c in zip(f.data.vertices, d.data):                             # mêmes masques que le panneau livré (interpolés)
        u, w = min(7.999, (v.co.x + 2) / 0.5), min(5.999, v.co.z / 0.5)
        i, j, x, y = int(u), int(w), u % 1, w % 1
        q = [a[(j + dj) * n + i + di].color for dj in (0, 1) for di in (0, 1)]
        c.color = [(q[0][k] * (1 - x) + q[1][k] * x) * (1 - y) + (q[2][k] * (1 - x) + q[3][k] * x) * y for k in range(4)]
    f.data.materials.append(groupes.mur("Panneau_Depl", haut, bas, deplacement=True, k2="k2" in o, **P))

    def fin():
        bpy.data.objects.remove(f, do_unlink=True)
        pan.hide_render = False
        for d in D:
            d.location.y = 0
    return fin


sortie = os.path.join(ph.PROJET, o.get("sortie", "docs/Preuves"), nom)
ph.photographier(sc, nom, [pan] + D, sortie, vues, vise=tuple(float(x) for x in o["vise"].split(",")) if "vise" in o else (0.35, 1.25), depl=depl)
