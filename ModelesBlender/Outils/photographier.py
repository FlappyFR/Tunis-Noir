"""Pose une pièce dans la salle d'examen et enregistre toutes les images de contrôle d'un coup.

    blender -b --factory-startup -P photographier.py -- <fichier.blend> <nom[,nom...]> [--sortie=docs/Preuves] [--vues=50cm,3m,15m,gris,fil,sans,depl]
            [--px=1000] [--ech=48] [--mur=non] [--vise=x,z] [--dist=3]

Les pièces de façade (origine sur le nu du mur) sont posées dans un trou d'un fond d'enduit neutre, jamais livré.
"""
import json
import math
import os
import sys
import time

import bpy
import bmesh
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import groupes                                                          # noqa: E402
import salle                                                            # noqa: E402

RACINE = groupes.RACINE
PROJET = os.path.dirname(RACINE)
TOUTES = ["50cm", "3m", "15m", "gris", "fil", "sans", "depl"]


def options():
    a = sys.argv[sys.argv.index("--") + 1:]
    o = {x[2:].split("=")[0]: (x.split("=", 1) + ["oui"])[1] for x in a if x.startswith("--")}
    return [x for x in a if not x.startswith("--")], o


def ouvrir(px=1000, ech=48):
    bpy.ops.wm.open_mainfile(filepath=os.path.join(RACINE, "Examen", "Examen.blend"))
    sc = bpy.context.scene
    salle.reglages(sc)
    sc.cycles.samples = ech
    sc.render.resolution_x = sc.render.resolution_y = px
    sc.render.threads_mode, sc.render.threads = "FIXED", 14
    p = bpy.context.preferences.addons["cycles"].preferences
    if os.environ.get("TN_GPU") == "1":
        p.compute_device_type = "HIP"
        p.refresh_devices()
        for d in p.devices:
            d.use = d.type == "HIP"
        sc.cycles.device = "GPU"
    else:
        p.compute_device_type = "NONE"
        sc.cycles.device = "CPU"
    return sc


def cadrer(cam, cible, dist, lens=None):
    cam.location = Vector((cible[0], cible[1] - dist, cible[2]))
    cam.rotation_euler = (math.radians(90), 0, 0)
    if lens:
        cam.data.lens = lens


def boite(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    P = [o.evaluated_get(dg).matrix_world @ Vector(c) for o in objs if o.type == "MESH" for c in o.evaluated_get(dg).bound_box]
    return Vector([min(p[i] for p in P) for i in range(3)]), Vector([max(p[i] for p in P) for i in range(3)])


def tous_noeuds(objs):
    vus = set()

    def arbre(nt):
        if nt in vus:
            return
        vus.add(nt)
        for n in nt.nodes:
            yield n
            if n.type == "GROUP" and n.node_tree:
                yield from arbre(n.node_tree)
    for o in objs:
        for s in o.material_slots:
            if s.material and s.material.use_nodes:
                yield from arbre(s.material.node_tree)


class Gris:
    """Image 5 : la couleur devient un gris uni, tout le reste est gardé."""

    def __init__(self, objs):
        self.objs, self.l = objs, []

    def __enter__(self):
        for n in list(tous_noeuds(self.objs)):
            if n.type == "BSDF_PRINCIPLED":
                s = n.inputs["Base Color"]
                self.l.append((n, s.links[0].from_socket if s.links else None, tuple(s.default_value)))
                for x in list(s.links):
                    n.id_data.links.remove(x)
                s.default_value = (0.42, 0.42, 0.42, 1)
                oc = next((x for x in n.id_data.nodes if x.label == "Occlusion finale"), None)     # l'ombre des creux fait partie du relief
                if oc:
                    m = n.id_data.nodes.new("ShaderNodeMix")
                    m.data_type, m.blend_type = "RGBA", "MULTIPLY"
                    m.inputs["Factor"].default_value = 1.0
                    e = {k.identifier: k for k in m.inputs}
                    e["A_Color"].default_value = (0.42, 0.42, 0.42, 1)
                    n.id_data.links.new(oc.outputs[0], e["B_Color"])
                    n.id_data.links.new(next(k for k in m.outputs if k.identifier == "Result_Color"), s)
                    self.mix = getattr(self, "mix", []) + [(n.id_data, m)]

    def __exit__(self, *a):
        for n, s, v in self.l:
            n.inputs["Base Color"].default_value = v
            if s:
                n.id_data.links.new(s, n.inputs["Base Color"])
        for nt, m in getattr(self, "mix", []):
            nt.nodes.remove(m)


class SansRelief:
    """Image 7 : normal map et hauteur coupées."""

    def __init__(self, objs):
        self.objs, self.l = objs, []

    def __enter__(self):
        for n in tous_noeuds(self.objs):
            if n.type in ("NORMAL_MAP", "BUMP"):
                self.l.append((n, n.inputs["Strength"].default_value))
                n.inputs["Strength"].default_value = 0

    def __exit__(self, *a):
        for n, v in self.l:
            n.inputs["Strength"].default_value = v


class Fil:
    """Image 6 : fil de fer du modèle livré (triangles) sur une matière d'argile."""

    def __init__(self, objs, ep):
        self.objs, self.ep, self.c, self.m = objs, ep, [], []

    def __enter__(self):
        arg, noir = salle.gris("Examen_Argile", 0.62, 0.7), salle.gris("Examen_Fil", 0.01, 0.9)
        for o in self.objs:
            if o.type != "MESH":
                continue
            me = o.data.copy()
            bm = bmesh.new()
            bm.from_mesh(me)
            bmesh.ops.triangulate(bm, faces=bm.faces[:])
            bm.to_mesh(me)
            bm.free()
            me.materials.clear()
            me.materials.append(noir)
            w = bpy.data.objects.new(o.name + "_fil", me)
            w.matrix_world = o.matrix_world
            k = w.modifiers.new("Fil", "WIREFRAME")
            k.thickness, k.use_replace, k.use_even_offset, k.offset = self.ep, True, False, 1.0
            bpy.context.scene.collection.objects.link(w)
            self.c.append(w)
            self.m.append((o, [s.material for s in o.material_slots]))
            for s in o.material_slots:
                s.material = arg

    def __exit__(self, *a):
        for w in self.c:
            bpy.data.objects.remove(w, do_unlink=True)
        for o, L in self.m:
            for s, m in zip(o.material_slots, L):
                s.material = m


def rendre(sc, cam, chemin):
    sc.camera = cam
    sc.render.filepath = chemin
    t = time.time()
    bpy.ops.render.render(write_still=True)
    return round(time.time() - t, 1)


def fond(trou, larg=7.0, haut=4.2, ep=0.25):
    """Mur d'essai (jamais livré) percé à la taille de la pièce. trou = (x0, x1, z0, z1) ou None."""
    bm = bmesh.new()
    xs = [-larg / 2, larg / 2]
    zs = [0.0, haut]
    if trou:
        xs, zs = sorted(xs + list(trou[:2])), sorted(set([0.0, haut, max(0, trou[2]), trou[3]]))
    fin = lambda v: [a + (b - a) * i / max(1, math.ceil((b - a) / 0.5)) for a, b in zip(v, v[1:]) for i in range(max(1, math.ceil((b - a) / 0.5)))] + [v[-1]]
    X, Z = fin(xs), fin(zs)
    dans = lambda x, z: trou and trou[0] < x < trou[1] and trou[2] < z < trou[3]
    uv = bm.loops.layers.uv.new("UVMap")

    def q(p, u):
        f = bm.faces.new([bm.verts.new(v) for v in p])
        for l, c in zip(f.loops, u):
            l[uv].uv = c
    for a, b in zip(X, X[1:]):
        for c, d in zip(Z, Z[1:]):
            if not dans((a + b) / 2, (c + d) / 2):
                q([(a, 0, c), (b, 0, c), (b, 0, d), (a, 0, d)], [(a, c), (b, c), (b, d), (a, d)])
    if trou:
        x0, x1, z0, z1 = trou
        q([(x0, 0, z0), (x0, ep, z0), (x0, ep, z1), (x0, 0, z1)][::-1], [(x0, z0), (x0 + ep, z0), (x0 + ep, z1), (x0, z1)][::-1])
        q([(x1, 0, z0), (x1, ep, z0), (x1, ep, z1), (x1, 0, z1)], [(x1, z0), (x1 + ep, z0), (x1 + ep, z1), (x1, z1)])
        q([(x0, 0, z1), (x0, ep, z1), (x1, ep, z1), (x1, 0, z1)][::-1], [(x0, z1), (x0, z1 + ep), (x1, z1 + ep), (x1, z1)][::-1])
        if z0 > 0.02:
            q([(x0, 0, z0), (x0, ep, z0), (x1, ep, z0), (x1, 0, z0)], [(x0, z0), (x0, z0 - ep), (x1, z0 - ep), (x1, z0)])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("Fond_Enduit")
    bm.to_mesh(me)
    bm.free()
    masques(me, lambda p: (0, 0, max(0.0, 1 - p.z / 0.55) * 0.75, 0))
    me.materials.append(groupes.mur("Examen_Enduit", "Enduit_Casse", "Brique_Restes", k2=True))
    o = bpy.data.objects.new("Fond_Enduit", me)
    bpy.context.scene.collection.objects.link(o)
    return o


def masques(me, f):
    a = me.color_attributes.get(groupes.COUCHE) or me.color_attributes.new(groupes.COUCHE, "FLOAT_COLOR", "POINT")
    for v, d in zip(me.vertices, a.data):
        d.color = f(v.co)


def photographier(sc, nom, objs, sortie, vues, mur=True, vise=None, dist=3.0, meta=None, depl=None, corps=None):
    """Toutes les images d'une pièce. depl : fonction qui prépare la copie avec déplacement et la rend à la fin."""
    lo, hi = boite(corps or objs)
    L, H = hi.x - lo.x, hi.z - lo.z
    cx, cz = (lo.x + hi.x) / 2, (lo.z + hi.z) / 2
    avant = lo.y
    cams = {k: bpy.data.objects["Cam_" + k] for k in ("50cm", "3m", "15m", "60m")}
    d3 = max(dist, 1.12 * max(L, H) * 35 / 36)                             # une grande pièce : on recule, l'objectif ne change pas
    cadrer(cams["3m"], (cx, avant, max(0.6, cz)), d3)
    vx, vz = vise if vise else (lo.x + L * 0.28, lo.z + H * 0.22)
    cadrer(cams["50cm"], (vx, avant, vz), 0.5)
    cadrer(cams["15m"], (cx, 0, 1.7 if hi.z < 4 else cz), 15.0)
    cadrer(cams["60m"], (cx, 0, 1.7 if hi.z < 4 else cz), 60.0)
    os.makedirs(sortie, exist_ok=True)
    temps = {}
    R = bpy.data.collections["Reperes"]
    demi = d3 * 36 / 35 / 2                                                # repères à droite : leur ombre part loin de la pièce
    xs = min(hi.x + 0.42, cx + demi - 0.30)
    bpy.data.objects["Silhouette_175"].location = (xs, avant - 0.25, 0)
    bpy.data.objects["Cube_1m"].location = (max(xs + 0.45, hi.x + 0.9), avant - 1.1, 0)
    bpy.data.objects["Panneau_Gris_18"].location = (xs - 0.05, avant - 0.62, 0.22)
    for v in vues:
        ch = os.path.join(sortie, {"50cm": "2_50cm", "3m": "3_3m", "15m": "4_15m", "gris": "5_gris", "fil": "6_fil_de_fer", "sans": "7_sans_relief", "depl": "8_deplacement", "60m": "9_60m"}[v] + ".jpg")
        R.hide_render = v not in ("3m", "15m", "60m")
        if v in ("50cm", "3m", "15m", "60m"):
            temps[v] = rendre(sc, cams[v], ch)
        elif v == "gris":
            with Gris(objs):
                temps[v] = rendre(sc, cams["50cm"], ch)
        elif v == "sans":
            with SansRelief(objs):
                temps[v] = rendre(sc, cams["50cm"], ch)
        elif v == "fil":
            with Fil(corps or objs, 0.0016 * d3):
                temps[v] = rendre(sc, cams["3m"], ch)
        elif v == "depl" and depl:
            fin = depl()
            temps[v] = rendre(sc, cams["50cm"], ch)
            fin()
    R.hide_render = False
    print("PHOTO", nom, temps, flush=True)
    return temps


# --------------------------------------------------------------------------- #
APPUI = {"WS": 1.6, "WN": 0.9, "WM": 0.9, "WL": 0.9, "WXL": 0.9, "WT": 0.5, "WB": 1.9}


def charger(chemin, noms):
    """{nom: racine} : pièces simples (objet) ou articulées (collection), posées dans la scène."""
    with bpy.data.libraries.load(chemin, link=False) as (src, dst):
        ens = [n for n in noms if n in src.collections]
        dst.collections = ens
        dst.objects = [n for n in noms if n in src.objects and n not in ens] + [n + ".Traces" for n in noms if n not in ens and n + ".Traces" in src.objects]
    sc = bpy.context.scene
    out = {}
    for c in dst.collections:
        sc.collection.children.link(c)
        out[c.name] = next(o for o in c.objects if o.parent is None and o.type == "EMPTY")
    for o in dst.objects:
        if o.name not in sc.collection.objects:
            sc.collection.objects.link(o)
        if o.name in noms:
            out[o.name] = o
    return out


def membres(o):
    return [x for x in [o, *o.children_recursive] if x.type == "MESH"]


def murale(nom):
    """Pièce accrochée à un mur (les autres sont posées au sol)."""
    return nom.split("_")[0] in ("WIN", "SHUT", "DOOR", "GARAGE", "BALC", "DET", "AWN", "FACADE") or nom.startswith(("RAIL_Grille", "SIGN_Wall", "SIGN_Shop"))


def poser(o, nom, meta, fond_mur=True):
    """Met la pièce à sa vraie place devant un mur d'essai ; rend (objets, mur)."""
    lo, hi = None, None
    o.location = (0, 0, 0)
    o.rotation_euler = (0, 0, 0)
    bpy.context.view_layer.update()
    M = [x for x in membres(o) if not x.name.endswith((".Traces", ".Interior"))]
    lo, hi = boite(M)
    cat = nom.split("_")[0]
    z = 0.0
    trou = None
    ouvre = meta.get("w") and meta.get("h") and cat in ("WIN", "DOOR", "GARAGE", "SHUT")
    if ouvre:
        z = next((v for k, v in APPUI.items() if meta.get("opening") == k), 0.9 if cat in ("WIN", "SHUT") else 0.0)
        if cat == "SHUT" and meta["h"] > 1.9:
            z = 0.3
        trou = (-meta["w"] / 2, meta["w"] / 2, z, z + meta["h"])
        o.location = (-meta["w"] / 2, 0, z)
    else:
        H = hi.z - lo.z
        z = {"BALC": 1.7, "AWN": 2.3 - lo.z, "SIGN": -lo.z if "ABoard" in nom else 2.2 - lo.z, "FACADE": max(0.0, 1.4 - H / 2) - lo.z if H < 1.5 else -lo.z, "RAIL": 0.9 if "Grille" in nom else 0.0}.get(cat, 1.3 - H / 2 - lo.z if cat == "DET" else 0.0)
        o.location = (-(lo.x + hi.x) / 2, 0, max(z, -lo.z))
    bpy.context.view_layer.update()
    mur = None
    if fond_mur and murale(nom):
        mur = fond(trou, larg=max(7.0, hi.x - lo.x + 4), haut=max(4.2, o.location.z + hi.z + 0.8))
    return membres(o), mur


def main():
    (fichier, noms), o = options()
    noms = noms.split(",")
    vues = o.get("vues", ",".join(TOUTES[:-1])).split(",")
    sortie = o.get("sortie", os.path.join(PROJET, "docs", "Preuves"))
    F = {p["name"]: p for p in json.load(open(fichier[:-6] + ".json", encoding="utf-8"))["pieces"]}
    for nom in noms:
        sc = ouvrir(int(o.get("px", 1000)), int(o.get("ech", 48)))
        R = charger(fichier, [nom])
        objs, mur = poser(R[nom], nom, F[nom]["meta"], o.get("mur") != "non")
        corps = [x for x in objs if not x.name.endswith((".Traces", ".Interior"))]
        photographier(sc, nom, objs, os.path.join(sortie, nom), vues, vise=tuple(float(x) for x in o["vise"].split(",")) if "vise" in o else None, dist=float(o.get("dist", 3.0)), corps=corps)


if __name__ == "__main__":
    main()
