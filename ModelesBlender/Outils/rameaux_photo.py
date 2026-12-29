"""Images de rameaux et de palmes : de vraies feuilles photographiées (ambientCG, CC0) montées sur une tige, puis prises de face sur fond transparent.

    blender -b --factory-startup -P rameaux_photo.py -- [nom ...] [--px=2048]

Une planche = 4 rameaux (2 x 2), ou 3 palmes l'une au-dessus de l'autre. Cartes : couleur, normale (de face), rugosité, occlusion, opacité.
Les bords sont prolongés sous le détourage : aucun liseré clair ou noir au loin.
"""
import json
import math
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, ICI)
from rameaux_photo_ecrire import ecrire, prolonger                           # noqa: E402
R = os.path.dirname(ICI)
FEU = json.load(open(os.path.join(ICI, "tn_kit", "feuilles.json"), encoding="utf-8"))
TMP = os.path.join(bpy.app.tempdir, "rameaux")
os.makedirs(TMP, exist_ok=True)
PI = math.pi


class Monteur:
    """Accumule des feuilles et des tiges dans un seul maillage par planche de feuilles."""

    def __init__(self):
        self.L = {}

    def lot(self, k):
        return self.L.setdefault(k, dict(v=[], f=[], uv=[], c=[]))

    def feuille(self, r, planche, p, dirv, face, long, larg=1.0, teinte=(1, 1, 1), choix=None, creux=0.18, tombe=0.25):
        """Une feuille : 4 rangs de 3 points, pliée sur la nervure et courbée. larg : rapport de largeur sur celui de la photo."""
        uvs = FEU[planche]
        u0, v0, u1, v1 = uvs[r.choice(choix or range(len(uvs)))]
        d = Vector(dirv).normalized()
        n = Vector(face)
        n = (n - d * n.dot(d))
        n = n.normalized() if n.length > 1e-4 else d.orthogonal().normalized()
        lat = d.cross(n).normalized()
        w = long * (u1 - u0) / (v1 - v0) * larg
        q = self.lot(planche)
        b = len(q["v"])
        t = [c * r.uniform(0.86, 1.12) for c in teinte]
        k = r.uniform(0.9, 1.1)
        t = (t[0] * k, t[1] * k, t[2] * k)
        P, dd = Vector(p), d.copy()
        for i in range(4):
            for j in (-1, 0, 1):
                q["v"].append(tuple(P + lat * (j * w / 2) + n * (abs(j) * w * creux)))
                q["uv"].append((u0 + (u1 - u0) * (j + 1) / 2, v0 + (v1 - v0) * i / 3))
                q["c"].append(t)
            dd = (dd - n * tombe * 0.5).normalized()
            P = P + dd * long / 3
        for i in range(3):
            for j in range(2):
                a = b + i * 3 + j
                q["f"].append((a, a + 1, a + 4, a + 3))

    def tige(self, pts, r0, r1, couleur):
        q = self.lot("tige")
        n = 6
        b = len(q["v"])
        for i, p in enumerate(pts):
            a = Vector(pts[max(0, i - 1)])
            z = Vector(pts[min(len(pts) - 1, i + 1)])
            d = (z - a).normalized()
            x = d.orthogonal().normalized()
            y = d.cross(x)
            e = r0 + (r1 - r0) * i / max(1, len(pts) - 1)
            for k in range(n):
                q["v"].append(tuple(Vector(p) + (x * math.cos(2 * PI * k / n) + y * math.sin(2 * PI * k / n)) * e))
                q["uv"].append((k / n, i * 0.3))
                q["c"].append(couleur)
        for i in range(len(pts) - 1):
            for k in range(n):
                q["f"].append((b + i * n + k, b + i * n + (k + 1) % n, b + (i + 1) * n + (k + 1) % n, b + (i + 1) * n + k))


def courbe(r, p, d, L, n=6, plie=0.15, chute=0.0):
    """Points d'une tige qui part de p vers d ; chute : tirée vers le bas (-y de la carte)."""
    out, q, e = [Vector(p)], Vector(p), Vector(d).normalized()
    for _ in range(n):
        q = q + e * L / n
        out.append(q.copy())
        e = (e + Vector((r.uniform(-1, 1) * plie, r.uniform(-1, 1) * plie - chute, r.uniform(-1, 1) * plie * 0.8))).normalized()
    return out


def rameau(m, r, ox, oy, S, cfg):
    """Un rameau dans la case (ox, oy) de côté S : une tige, des rameaux latéraux, des feuilles tout le long."""
    z0 = Vector((0, 0, 1))
    pied = Vector((ox + S * 0.5, oy + S * 0.03, 0))
    axe = courbe(r, pied, (r.uniform(-0.18, 0.18), 1, r.uniform(-0.05, 0.1)), S * 0.84, 9, 0.10)
    m.tige([tuple(p) for p in axe], S * 0.010, S * 0.003, cfg["tige"])
    ll = cfg["long"] * S
    rails = [(axe, 0.10)]
    nb = cfg["cotes"]
    for i in range(nb):
        t = 0.10 + 0.80 * (i + r.random() * 0.6) / nb
        k = min(len(axe) - 2, int(t * (len(axe) - 1)))
        p = axe[k].lerp(axe[k + 1], t * (len(axe) - 1) - k)
        s = 1 if i % 2 else -1
        env = math.sin(PI * min(1, 0.22 + 0.74 * t)) ** 0.8                 # silhouette en œuf
        L = S * cfg["ampleur"] * env * r.uniform(0.85, 1.1)
        a = r.uniform(0.55, 1.05)
        c = courbe(r, p, (s * math.sin(a) , math.cos(a), r.uniform(-0.55, 0.55)), L, 6, 0.14, cfg.get("chute", 0) * 0.3)
        m.tige([tuple(q) for q in c], S * 0.0055, S * 0.002, cfg["tige"])
        rails.append((c, 0.04))
        if cfg.get("fin"):                                                # troisième niveau pour les feuillages fins
            for j in range(cfg["fin"]):
                q = c[1 + int((len(c) - 2) * (j + 0.5) / cfg["fin"])]
                b = r.uniform(0.4, 1.0) * (1 if j % 2 else -1)
                e = (c[-1] - c[0]).normalized()
                e = Matrix.Rotation(b, 3, "Z") @ e
                g = courbe(r, q, e + Vector((0, 0, r.uniform(-0.4, 0.4))), L * 0.45, 4, 0.12)
                m.tige([tuple(x) for x in g], S * 0.003, S * 0.0015, cfg["tige"])
                rails.append((g, 0.0))
    pas = cfg["pas"] * S
    for c, debut in rails:
        Lc = sum((c[i + 1] - c[i]).length for i in range(len(c) - 1))
        n = max(2, int(Lc / pas))
        for i in range(n + 1):
            t = debut + (1 - debut) * i / n
            x = t * (len(c) - 1)
            k = min(len(c) - 2, int(x))
            p = c[k].lerp(c[k + 1], x - k)
            d = (c[k + 1] - c[k]).normalized()
            cote = (1 if i % 2 else -1)
            for s in ((cote, -cote) if cfg.get("oppose") else (cote,)):
                b = cfg.get("angle", 0.85) * r.uniform(0.7, 1.25) * s * (0.25 if i == n else 1)
                dl = Matrix.Rotation(b, 3, z0) @ d + Vector((0, -cfg.get("pend", 0.0), r.uniform(-0.45, 0.45)))
                f = z0 + Vector((r.uniform(-1, 1), r.uniform(-1, 1), 0)) * cfg.get("roulis", 0.55)
                e = r.choices(cfg["especes"], [q.get("part", 1) for q in cfg["especes"]])[0]
                q = p + dl.normalized() * ll * 0.06
                m.feuille(r, e["planche"], q, dl, f, ll * e.get("k", 1.0) * r.uniform(0.7, 1.15), e.get("larg", 1.0), e["teinte"], e.get("choix"), tombe=cfg.get("tombe", 0.25))


def bouquet_bract(m, r, ox, oy, S, cfg):
    rameau(m, r, ox, oy, S, cfg)


def palme(m, r, oy, H, cfg, sec=False):
    """Une palme pennée couchée sur la longueur (u : pied vers pointe), dans une bande de hauteur H."""
    y0 = oy + H / 2
    n = cfg["folioles"]
    ner = [Vector((0.005 + 0.985 * i / 14, y0 + 0.004 * math.sin(i), 0.0)) for i in range(15)]
    m.tige([tuple(p) for p in ner], 0.0085, 0.0015, (0.50, 0.42, 0.24) if sec else (0.42, 0.44, 0.20))
    for i in range(n):
        t = 0.10 + 0.885 * i / (n - 1)
        x = 0.005 + 0.985 * t
        ep = math.sin(PI * (0.13 + 0.80 * t)) ** 0.75
        for s in (-1, 1):
            if sec and r.random() < 0.28:
                continue
            a = (1.02 - 0.72 * t) * r.uniform(0.88, 1.12)
            L = min(H * 0.50 / max(0.35, math.sin(a)), cfg["long"] * ep * r.uniform(0.86, 1.06))
            d = Vector((math.cos(a), s * math.sin(a), r.uniform(-0.10, 0.45)))
            f = Vector((r.uniform(-0.5, 0.5), -s * 0.5, 1))
            m.feuille(r, "Leaf_Blade", (x, y0, 0), d, f, L, cfg.get("larg", 0.62), cfg["sec" if sec else "vert"], cfg["lames"], creux=0.35, tombe=0.10 if not sec else 0.35)


def eventail(m, r, ox, oy, S, cfg, sec=False):
    """Feuille en éventail : pétiole en bas, 34 segments soudés à la base puis libres et retombants."""
    c = Vector((ox + S * 0.5, oy + S * 0.36, 0))
    t = cfg["sec" if sec else "vert"]
    m.tige([(ox + S * 0.5, oy + S * 0.01, 0), tuple(c)], S * 0.010, S * 0.007, (0.42, 0.44, 0.20) if not sec else (0.45, 0.36, 0.22))
    n = 34
    for i in range(n):
        a = (i / (n - 1) - 0.5) * 4.3 + r.uniform(-0.03, 0.03)
        if sec and r.random() < 0.2:
            continue
        d = Vector((math.sin(a), math.cos(a), r.uniform(-0.05, 0.16)))
        L = S * (0.46 + 0.14 * math.cos(a)) * r.uniform(0.86, 1.05)
        f = Vector((r.uniform(-0.5, 0.5), 0, 1))
        m.feuille(r, "Leaf_Blade", c + d * S * 0.004, d, f, L, 1.75, t, cfg["lames"], creux=0.30, tombe=0.16 if not sec else 0.6)


def rang(p, k=1.0, larg=1.0, teinte=(1, 1, 1), part=1, choix=None):
    return dict(planche=p, k=k, larg=larg, teinte=teinte, part=part, choix=choix)


OV, OVJ = [1, 2, 3, 5], [0, 1, 2, 3, 4, 5]                                  # feuilles saines ; feuilles saines et jaunies
BR, BG = (0.23, 0.17, 0.11), (0.30, 0.31, 0.17)
ESP = {
    "Ram_Ficus": dict(long=0.115, pas=0.040, cotes=15, ampleur=0.42, fin=2, tige=BR, especes=[rang("Leaf_Oval", 1, 0.95, (0.30, 0.42, 0.30), 12, OV), rang("Leaf_Oval", 0.8, 0.95, (0.62, 0.78, 0.50), 2, OV), rang("Leaf_Oval", 1, 0.95, (0.75, 0.62, 0.42), 0.4)]),
    "Ram_Olivier": dict(long=0.125, pas=0.034, cotes=14, ampleur=0.42, fin=1, oppose=True, angle=0.70, tige=(0.36, 0.32, 0.26), especes=[rang("Leaf_Oval", 1, 0.46, (0.60, 0.44, 0.95), 7, OV), rang("Leaf_Oval", 1, 0.46, (1.35, 0.86, 2.6), 4, OV)]),
    "Ram_Oranger": dict(long=0.165, pas=0.052, cotes=13, ampleur=0.42, fin=1, tige=BG, especes=[rang("Leaf_Oval", 1, 0.95, (0.36, 0.50, 0.34), 10, OV), rang("Leaf_Oval", 0.8, 0.95, (0.80, 0.90, 0.62), 2, OV)]),
    "Ram_Laurier": dict(long=0.25, pas=0.055, cotes=10, ampleur=0.34, oppose=True, angle=0.55, tige=BG, especes=[rang("Leaf_Oval", 1, 0.42, (0.40, 0.50, 0.46), 1, OV)]),
    "Ram_Bougainville": dict(long=0.092, pas=0.026, cotes=15, ampleur=0.42, fin=2, roulis=0.8, tige=BR, especes=[rang("Leaf_Oval", 1, 1.35, (2.05, 0.20, 3.3), 9, OV), rang("Leaf_Oval", 1.05, 1.35, (1.55, 0.13, 2.5), 5, OV), rang("Leaf_Oval", 1.1, 1.1, (0.50, 0.62, 0.45), 2, OV)]),
    "Ram_Bougainville_Vert": dict(long=0.105, pas=0.036, cotes=14, ampleur=0.42, fin=1, tige=BR, especes=[rang("Leaf_Oval", 1, 1.15, (0.48, 0.60, 0.42), 9, OV), rang("Leaf_Oval", 0.9, 1.35, (1.9, 0.18, 3.0), 2, OV)]),
    "Ram_Haie": dict(long=0.085, pas=0.026, cotes=16, ampleur=0.42, fin=2, tige=BR, especes=[rang("Leaf_Small", 1, 0.9, (0.55, 0.72, 0.52), 9), rang("Leaf_Small", 0.8, 0.9, (0.95, 1.15, 0.72), 2)]),
    "Ram_Vigne": dict(long=0.20, pas=0.075, cotes=9, ampleur=0.40, angle=1.0, roulis=0.7, tige=BR, especes=[rang("Leaf_Vine", 1, 1.0, (0.62, 0.74, 0.50), 8), rang("Leaf_Vine", 0.7, 1.0, (0.85, 0.95, 0.60), 2)]),
    "Ram_Cypres": dict(long=0.050, pas=0.0125, cotes=20, ampleur=0.36, fin=5, angle=0.42, roulis=1.0, tige=BR, especes=[rang("Leaf_Oval", 1, 0.55, (0.20, 0.30, 0.24), 6, OV), rang("Leaf_Oval", 1, 0.55, (0.34, 0.46, 0.32), 2, OV)]),
    "Ram_Araucaria": dict(long=0.060, pas=0.011, cotes=18, ampleur=0.44, angle=0.55, roulis=1.0, oppose=True, tige=BR, especes=[rang("Leaf_Oval", 1, 0.40, (0.22, 0.34, 0.26), 6, OV), rang("Leaf_Oval", 1, 0.40, (0.36, 0.50, 0.34), 2, OV)]),
    "Ram_Poivrier": dict(long=0.105, pas=0.0165, cotes=9, ampleur=0.62, chute=0.0, angle=0.95, oppose=True, roulis=0.5, tige=BG, especes=[rang("Leaf_Oval", 1, 0.26, (0.52, 0.66, 0.42), 8, OV), rang("Leaf_Oval", 1, 0.26, (0.82, 0.92, 0.55), 2, OV)]),
    "Ram_Mimosa": dict(long=0.052, pas=0.0145, cotes=14, ampleur=0.42, fin=3, angle=0.9, oppose=True, tige=BG, especes=[rang("Leaf_Oval", 1, 0.36, (0.46, 0.60, 0.46), 10, OV), rang("Flower", 0.55, 1.0, (1.4, 0.95, 0.10), 2.2)]),
    "Ram_Hibiscus": dict(long=0.165, pas=0.058, cotes=12, ampleur=0.42, fin=1, tige=BG, especes=[rang("Leaf_Small", 1, 1.15, (0.55, 0.78, 0.45), 9), rang("Leaf_Oval", 0.9, 1.5, (2.0, 0.10, 0.30), 0.5, OV)]),
    "Ram_Sec": dict(long=0.13, pas=0.10, cotes=9, ampleur=0.42, fin=1, tige=(0.32, 0.26, 0.20), especes=[rang("Leaf_Oval", 1, 0.9, (1.05, 0.52, 0.45), 1, OVJ)]),
}
LAMES = [i for i, q in enumerate(FEU["Leaf_Blade"]) if q[3] - q[1] > 0.6]
PALMES = {"Ram_Palme": dict(folioles=84, long=0.30, larg=0.80, vert=(0.95, 0.72, 1.15), sec=(2.8, 1.10, 1.9), lames=LAMES)}
EVENTAILS = {"Ram_Eventail": dict(vert=(0.95, 0.80, 0.80), sec=(2.7, 1.12, 1.9), lames=LAMES)}


def matiere(planche, passe):
    m = bpy.data.materials.new(planche + passe)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out, em = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeEmission")
    L = nt.links.new
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Teinte"

    def tex(carte, ext, nc=True):
        t = nt.nodes.new("ShaderNodeTexImage")
        for e in ext:
            p = os.path.join(R, "Matieres", planche, "2K", f"{planche}_{carte}.{e}")
            if os.path.exists(p):
                t.image = bpy.data.images.load(p, check_existing=True)
        t.image.colorspace_settings.name = "Non-Color" if nc else "sRGB"
        return t.outputs[0]

    def mul(a, b):
        x = nt.nodes.new("ShaderNodeVectorMath")
        x.operation = "MULTIPLY"
        L(a, x.inputs[0])
        L(b, x.inputs[1])
        return x.outputs[0]
    tige = planche == "tige"
    if passe == "Couleur":
        L(vc.outputs[0] if tige else mul(tex("Couleur", ("jpg",), False), vc.outputs[0]), em.inputs[0])
    elif passe == "Normal":
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        src = geo.outputs["Normal"]
        if not tige:
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nm.uv_map = "UVMap"
            L(tex("Normal", ("png",)), nm.inputs["Color"])
            src = nm.outputs[0]
        x = nt.nodes.new("ShaderNodeVectorMath")
        x.operation = "MULTIPLY_ADD"
        L(src, x.inputs[0])
        x.inputs[1].default_value, x.inputs[2].default_value = (0.5,) * 3, (0.5,) * 3
        L(x.outputs[0], em.inputs[0])
    elif passe == "Occlusion":
        ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
        ao.samples, ao.inputs["Distance"].default_value = 12, 0.10
        L(ao.outputs["AO"], em.inputs[0])
    else:
        if tige:
            em.inputs[0].default_value = (0.8, 0.8, 0.8, 1)
        else:
            L(tex("Rugosite", ("jpg",)), em.inputs[0])
    if tige:
        L(em.outputs[0], out.inputs[0])
    else:
        mx, tr, gt = nt.nodes.new("ShaderNodeMixShader"), nt.nodes.new("ShaderNodeBsdfTransparent"), nt.nodes.new("ShaderNodeMath")
        gt.operation, gt.inputs[1].default_value = "GREATER_THAN", 0.5
        L(tex("Opacite", ("png",)), gt.inputs[0])
        L(gt.outputs[0], mx.inputs[0])
        L(tr.outputs[0], mx.inputs[1])
        L(em.outputs[0], mx.inputs[2])
        L(mx.outputs[0], out.inputs[0])
    return m


def lire(p, W, H):
    i = bpy.data.images.load(p)
    a = np.empty(W * H * 4, np.float32)
    i.pixels.foreach_get(a)
    bpy.data.images.remove(i)
    return a.reshape(H, W, 4)


def planche(nom, px):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    m, r = Monteur(), random.Random("rameau" + nom)
    haut = 1.0
    if nom in ESP:
        for i in range(4):
            rameau(m, r, 0.5 * (i % 2) + 0.006, 0.5 * (i // 2) + 0.006, 0.488, ESP[nom])
    elif nom in PALMES:
        for i in range(3):
            palme(m, r, i / 3 + 0.006, 1 / 3 - 0.012, PALMES[nom], sec=i == 0)
    else:
        for i in range(4):
            eventail(m, r, 0.5 * (i % 2) + 0.006, 0.5 * (i // 2) + 0.006, 0.488, EVENTAILS[nom], sec=i == 0)
    objs = []
    for k, q in m.L.items():
        me = bpy.data.meshes.new(k)
        me.from_pydata(q["v"], [], q["f"])
        uv = me.uv_layers.new(name="UVMap")
        idx = np.empty(len(me.loops), np.int32)
        me.loops.foreach_get("vertex_index", idx)
        uv.data.foreach_set("uv", np.array(q["uv"], np.float32)[idx].ravel())
        c = me.color_attributes.new("Teinte", "FLOAT_COLOR", "POINT")
        c.data.foreach_set("color", np.concatenate([np.array(q["c"], np.float32), np.ones((len(q["c"]), 1), np.float32)], 1).ravel())
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        o = bpy.data.objects.new(k, me)
        sc.collection.objects.link(o)
        objs.append(o)
    cam = bpy.data.objects.new("c", bpy.data.cameras.new("c"))
    sc.collection.objects.link(cam)
    cam.data.type, cam.data.ortho_scale = "ORTHO", 1.0
    cam.location = (0.5, 0.5, 5)
    sc.camera = cam
    sc.render.engine = "CYCLES"
    if os.environ.get("TN_GPU"):
        p = bpy.context.preferences.addons["cycles"].preferences
        p.compute_device_type = "HIP"
        p.get_devices()
        for d in p.devices:
            d.use = d.type == "HIP"
        sc.cycles.device = "GPU"
    sc.cycles.use_denoising = False
    sc.cycles.use_adaptive_sampling = False
    sc.cycles.transparent_max_bounces = 64
    sc.cycles.pixel_filter_type, sc.cycles.filter_width = "BOX", 1.0
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Raw"
    sc.render.resolution_x = sc.render.resolution_y = px
    sc.render.image_settings.file_format, sc.render.image_settings.color_mode, sc.render.image_settings.color_depth = "OPEN_EXR", "RGBA", "32"
    A = {}
    for passe, ech in (("Couleur", 32), ("Normal", 16), ("Rugosite", 8), ("Occlusion", 24)):
        sc.cycles.samples = ech
        for o in objs:
            o.data.materials.clear()
            o.data.materials.append(matiere(o.name.split(".")[0], passe))
        sc.render.filepath = os.path.join(TMP, passe + ".exr")
        bpy.ops.render.render(write_still=True)
        A[passe] = lire(sc.render.filepath, px, px)
    al = np.clip(A["Couleur"][..., 3], 0, 1)
    dep = {k: v[..., :3] / np.maximum(v[..., 3:], 1e-4) * (v[..., 3:] > 1e-3) for k, v in A.items()}
    c = prolonger(np.clip(dep["Couleur"], 0, 1), al)
    n = dep["Normal"] * 2 - 1
    n = np.where(n[..., 2:] < 0, -n, n)                                   # feuille vue de dos : la normale revient vers nous
    n = prolonger(n * 0.5 + 0.5, al) * 2 - 1
    n[..., 2] = np.maximum(n[..., 2], 0.25)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    oc = prolonger(dep["Occlusion"][..., :1], al)[..., 0]
    ru = np.clip(prolonger(dep["Rugosite"][..., :1], al)[..., 0], 0.35, 0.9)
    srgb = np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-8) ** (1 / 2.4) - 0.055)
    d = os.path.join(R, "Matieres", nom)
    os.makedirs(os.path.join(d, "2K"), exist_ok=True)
    e = lambda k, x: os.path.join(d, "2K", f"{nom}_{k}.{x}")
    ecrire(e("Couleur", "jpg"), np.clip(srgb, 0, 1))
    ecrire(e("Normal", "png"), n * 0.5 + 0.5)
    ecrire(e("Rugosite", "jpg"), ru)
    ecrire(e("Occlusion", "jpg"), np.clip(oc, 0, 1))
    ecrire(e("Opacite", "png"), al)
    plein = [round(float(al[j * px // 2:(j + 1) * px // 2, i * px // 2:(i + 1) * px // 2].mean()), 2) for j in (0, 1) for i in (0, 1)]
    lum = float((np.clip(srgb, 0, 1) @ np.array([0.2126, 0.7152, 0.0722]))[al > 0.5].mean() * 255)
    f = dict(nom=nom, taille_m=[1.0, 1.0], pixels=[px, px], pixels_par_m_2k=px, profondeur_mm=0.0, clarte=dict(moyenne=round(lum)), rugosite=dict(moyenne=round(float(ru[al > 0.5].mean()), 2)),
             cartes=["Couleur", "Normal", "Occlusion", "Opacite", "Rugosite"], sources=sorted({"ambientCG " + s for s in ("LeafSet022", "LeafSet001")}), note="rameaux montés à partir de feuilles photographiées ; pas de carte de hauteur : une feuille n'a pas 3 mm de relief")
    json.dump(f, open(os.path.join(d, "fiche.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("RAMEAU", nom, "feuilles", sum(len(q["f"]) for k, q in m.L.items() if k != "tige") // 6, "remplissage", plein, "clarté", round(lum), flush=True)


a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
px = int(next((x.split("=")[1] for x in a if x.startswith("--px=")), 2048))
noms = [x for x in a if not x.startswith("--")] or [*ESP, *PALMES, *EVENTAILS]
for nom in noms:
    planche(nom, px)
