"""Fabrique des images de tas (fruits, briques creuses, épis) : on range de vrais objets scannés (Poly Haven, CC0) côte à côte, on les photographie
droit du dessus et on garde couleur, relief, normale, creux et rugosité. Les bords se rejoignent : l'image se répète.

    blender -b --factory-startup -P cuire_tas.py -- [nom ...]        (TN_GPU=1 : carte graphique)

Résultat : Sources/Tas_<nom>/ (mêmes fichiers qu'une matière téléchargée), repris ensuite par matieres_tuiles.py.
"""
import json
import math
import os
import random
import sys
import time

import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

ICI = os.path.dirname(os.path.abspath(__file__))
R = os.path.dirname(ICI)
S = os.path.join(R, "Sources")
sys.path.insert(0, ICI)
import OpenImageIO as oiio                                              # noqa: E402

# nom -> source, taille de l'image (m), diamètre du fruit (m), étirement (x long, y, z), teinte (linéaire) ou None, part de teinte, pixels
T = {
    "Orange": dict(src="lemon", m=0.50, q=0.074, forme=(0.80, 1.0, 1.0), teinte=(1.10, 0.33, 0.022), part=1.0, px=1024),
    "Citron": dict(src="lemon", m=0.48, q=0.056, forme=(1.0, 1.0, 1.0), teinte=(0.78, 0.50, 0.035), part=0.7, px=1024),
    "Tomate": dict(src="food_apple_01", m=0.50, q=0.070, forme=(1.0, 1.0, 0.78), teinte=(0.60, 0.036, 0.014), part=1.0, px=1024, lisse=0.75, contraste=0.16),
    "Pomme": dict(src="food_apple_01", m=0.50, q=0.072, forme=(1.0, 1.0, 1.0), teinte=None, part=0.0, px=1024),
    "Piment": dict(src="food_lime_01", m=0.45, q=0.044, forme=(2.1, 1.0, 0.85), teinte=(0.075, 0.17, 0.018), part=0.75, px=1024, cotes=3, lisse=0.6),
    "Figue": dict(src="food_avocado_01", m=0.45, q=0.050, forme=(1.0, 1.0, 1.0), teinte=(0.95, 0.30, 0.055), part=1.0, px=1024, vert=(0.36, 0.42, 0.06)),
    "Oignon": dict(src="yellow_onion", m=0.55, q=0.075, forme=(1.0, 1.0, 1.0), teinte=None, part=0.0, px=1024),
}


def gpu(sc):
    sc.render.engine = "CYCLES"
    if os.environ.get("TN_GPU"):
        p = bpy.context.preferences.addons["cycles"].preferences
        p.compute_device_type = "HIP"
        p.get_devices()
        for d in p.devices:
            d.use = d.type == "HIP"
        sc.cycles.device = "GPU"


def aov(nt, nom, sortie=None, val=None):
    a = nt.nodes.new("ShaderNodeOutputAOV")
    a.aov_name = nom
    if sortie is not None:
        nt.links.new(sortie, a.inputs[0 if nom == "Coul" else 1])
    else:
        a.inputs[0 if nom == "Coul" else 1].default_value = val if nom != "Coul" else (*val[:3], 1)


def moyenne(img):
    """Clarté linéaire moyenne des pixels utiles d'une image."""
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32)
    img.pixels.foreach_get(a)
    a = a.reshape(-1, 4)[::7, :3]
    l = a @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    return float(np.mean(l[l > 0.004]))


def matiere(m, c, coul=None):
    """Sorties « couleur » et « rugosité » d'une matière téléchargée, avec une teinte de remplacement qui garde le dessin de la peau."""
    m = m.copy()
    nt = m.node_tree
    N, L = nt.nodes, nt.links
    b = next(n for n in N if n.type == "BSDF_PRINCIPLED")
    s = b.inputs["Base Color"].links[0].from_socket if b.inputs["Base Color"].is_linked else None
    if c.get("teinte") and s:
        im = next(n.image for n in N if n.type == "TEX_IMAGE" and "diff" in (n.image.name + n.image.filepath).lower())
        bw = N.new("ShaderNodeRGBToBW")
        L.new(s, bw.inputs[0])
        d = N.new("ShaderNodeMath")
        d.operation = "DIVIDE"
        d.inputs[1].default_value = moyenne(im)
        L.new(bw.outputs[0], d.inputs[0])
        g = N.new("ShaderNodeGamma")
        g.inputs[1].default_value = c.get("contraste", 0.8)
        L.new(d.outputs[0], g.inputs[0])
        t = N.new("ShaderNodeVectorMath")
        t.operation = "MULTIPLY"
        L.new(g.outputs[0], t.inputs[0])
        t.inputs[1].default_value = coul or c["teinte"]
        if c.get("vert"):                                                # figue de Barbarie : un bout encore vert
            o = N.new("ShaderNodeObjectInfo")
            x = N.new("ShaderNodeMix")
            x.data_type = "RGBA"
            q = [i for i in x.inputs if i.identifier in ("A_Color", "B_Color")]
            q[0].default_value, q[1].default_value = (*c["teinte"], 1), (*c["vert"], 1)
            tc = N.new("ShaderNodeTexCoord")
            sx = N.new("ShaderNodeSeparateXYZ")
            L.new(tc.outputs["Generated"], sx.inputs[0])
            ma = N.new("ShaderNodeMapRange")
            ma.interpolation_type = "SMOOTHSTEP"
            ad = N.new("ShaderNodeMath")
            ad.operation = "MULTIPLY_ADD"
            L.new(o.outputs["Random"], ad.inputs[0])
            ad.inputs[1].default_value = 0.9
            L.new(sx.outputs[2], ad.inputs[2])
            L.new(ad.outputs[0], ma.inputs[0])
            ma.inputs[1].default_value, ma.inputs[2].default_value = 0.85, 1.45
            L.new(ma.outputs[0], x.inputs["Factor"])
            L.new(next(z for z in x.outputs if z.identifier == "Result_Color"), t.inputs[1])
        f = N.new("ShaderNodeMix")
        f.data_type = "RGBA"
        f.inputs["Factor"].default_value = c["part"]
        q = [i for i in f.inputs if i.identifier in ("A_Color", "B_Color")]
        L.new(s, q[0])
        L.new(t.outputs[0], q[1])
        s = next(z for z in f.outputs if z.identifier == "Result_Color")
    aov(nt, "Coul", s, tuple(b.inputs["Base Color"].default_value))
    r = b.inputs["Roughness"]
    rs = r.links[0].from_socket if r.is_linked else None
    if rs and c.get("lisse"):
        k = N.new("ShaderNodeMath")
        k.operation = "MULTIPLY"
        k.inputs[1].default_value = c["lisse"]
        L.new(rs, k.inputs[0])
        rs = k.outputs[0]
    aov(nt, "Rug", rs, r.default_value)
    return m


def charger(src):
    p = os.path.join(S, "Modeles", src, src + ".blend")
    with bpy.data.libraries.load(p) as (a, b):
        b.objects = [q for q in a.objects if not q.startswith("wdg") and "LOD1" not in q and "LOD2" not in q]
    L = [o for o in b.objects if o and o.type == "MESH"]
    return L


def fruit(c):
    """Une ou plusieurs formes du fruit, long côté sur x, centrées, de diamètre 1."""
    out = []
    for o in charger(c["src"]):
        me = o.data.copy()
        me.transform(o.matrix_world)
        P = np.array([v.co for v in me.vertices])
        if len(P) < 60 or len(P) > 20000:
            continue
        P -= (P.max(0) + P.min(0)) / 2
        d = P.max(0) - P.min(0)
        i = int(np.argmax(d))
        P = np.roll(P, -i, axis=1)
        d = np.sort(P.max(0) - P.min(0))
        P /= (d[0] + d[1]) / 2
        if c["src"] == "food_apple_01":                                   # la queue vers le haut
            P = np.roll(P, 0, axis=1)
        if c.get("cotes"):
            a = np.arctan2(P[:, 2], P[:, 1])
            P[:, 1:] *= (1 + 0.10 * np.cos(c["cotes"] * a) - 0.05)[:, None] * (1.05 - 0.55 * np.clip(P[:, 0] / P[:, 0].max(), -0.2, 1) ** 2)[:, None]
        P *= np.array(c["forme"])
        me.vertices.foreach_set("co", P.astype(np.float32).ravel())
        me.update()
        for p in me.polygons:
            p.use_smooth = True
        if me.has_custom_normals:
            me.free_normals_split() if hasattr(me, "free_normals_split") else None
        for k, m in enumerate(me.materials):
            me.materials[k] = matiere(m, c)
        out.append(me)
        print("FORME", o.name, len(P), [round(float(x), 2) for x in P.max(0) - P.min(0)])
    return out


def scene(W, H, px):
    sc = bpy.context.scene
    gpu(sc)
    sc.cycles.samples, sc.cycles.use_denoising, sc.cycles.max_bounces = 48, False, 1
    sc.render.resolution_x, sc.render.resolution_y = px, int(round(px * H / W))
    sc.render.film_transparent = False
    w = sc.world or bpy.data.worlds.new("w")
    sc.world = w
    w.light_settings.distance = 0.06
    vl = sc.view_layers[0]
    vl.use_pass_normal = vl.use_pass_position = vl.use_pass_ambient_occlusion = True
    for n, t in (("Coul", "COLOR"), ("Rug", "VALUE")):
        a = vl.aovs.add()
        a.name, a.type = n, t
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    cam.data.type, cam.data.ortho_scale = "ORTHO", max(W, H)
    cam.location = (W / 2, H / 2, 2.0)
    sc.camera = cam
    im = sc.render.image_settings
    if hasattr(im, "media_type"):
        im.media_type = "MULTI_LAYER_IMAGE"
    im.file_format, im.color_depth = "OPEN_EXR_MULTILAYER", "32"
    return sc


def uni(nom, col, rug=0.9):
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    aov(m.node_tree, "Coul", None, col)
    aov(m.node_tree, "Rug", None, rug)
    return m


def poser(sc, me, M, W, H, marge):
    """Pose l'objet, et le répète de l'autre côté s'il touche un bord."""
    p = M.translation
    for dx in (-W, 0, W):
        for dy in (-H, 0, H):
            x, y = p.x + dx, p.y + dy
            if -marge < x < W + marge and -marge < y < H + marge:
                o = bpy.data.objects.new("f", me)
                sc.collection.objects.link(o)
                o.matrix_world = Matrix.Translation((dx, dy, 0)) @ M


def finir(sc, nom, W, H, prof, z1, src, noir=0.0):
    """Rend les cartes et les écrit comme une matière téléchargée. prof : hauteur (m) gardée sous le point le plus haut z1."""
    p = os.path.join(bpy.app.tempdir, "tas.exr")
    sc.render.filepath = p
    bpy.ops.render.render(write_still=True)
    i = oiio.ImageInput.open(p)
    C, k = {}, 0
    while i.seek_subimage(k, 0):
        s = i.spec()
        a = i.read_image(k, 0, 0, s.nchannels, "float")
        for j, n in enumerate(s.channelnames):
            C[n.split(".", 1)[-1] if n.count(".") > 1 else n] = a[..., j]
        k += 1
    i.close()
    f = lambda q, x: next(v for n, v in C.items() if n.lower().startswith(q.lower()) and n.endswith("." + x))
    col = np.stack([f("Coul", c) for c in "RGB"], -1)
    nor = np.stack([f("Normal", c) for c in "XYZ"], -1)
    z = f("Position", "Z")
    rug = next(v for n, v in C.items() if n.lower().startswith("rug"))
    ao = next(v for n, v in C.items() if "ambient" in n.lower() or n.lower().startswith("ao"))
    h = np.clip((z - (z1 - prof)) / prof, 0, 1)
    nor[..., 2] = np.maximum(nor[..., 2], 0.12)
    nor /= np.linalg.norm(nor, axis=-1, keepdims=True)
    ao = np.clip(ao, 0, 1)
    col = np.clip(col, 0.003, 0.93) * (1 - noir + noir * np.clip(h * 1.6, 0, 1))[..., None]
    srgb = np.where(col <= 0.0031308, col * 12.92, 1.055 * np.maximum(col, 1e-8) ** (1 / 2.4) - 0.055)
    d = os.path.join(S, "Tas_" + nom)
    os.makedirs(d, exist_ok=True)

    def ecrire(n, a, t, q=None):
        a = a if a.ndim == 3 else a[..., None]
        o = oiio.ImageOutput.create(os.path.join(d, n))
        s = oiio.ImageSpec(a.shape[1], a.shape[0], a.shape[2], t)
        if q:
            s.attribute("Compression", f"jpeg:{q}")
        o.open(os.path.join(d, n), s)
        o.write_image(a.astype(np.float32))
        o.close()
    ecrire("couleur.jpg", srgb, "uint8", 95)
    ecrire("normale.exr", nor * 0.5 + 0.5, "half")
    ecrire("hauteur.png", h, "uint16")
    ecrire("occlusion.jpg", ao, "uint8", 95)
    ecrire("rugosite.jpg", np.clip(rug, 0.05, 0.97), "uint8", 95)
    json.dump(dict(site="Poly Haven", id="Tas_" + nom, lien=" + ".join("https://polyhaven.com/a/" + x for x in src), licence="CC0", type="tas photographié dans Blender", taille_m=[W, H], profondeur_mm=round(prof * 1000)), open(os.path.join(d, "source.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("TAS", nom, srgb.shape, "relief", round(prof * 1000), "mm, creux moyen", round(float(ao.mean()), 2), "rugosité", round(float(rug.mean()), 2), "couleur", [round(float(x), 2) for x in col.mean((0, 1))], flush=True)


def tas(nom):
    c = T[nom]
    W = H = c["m"]
    sc = scene(W, H, c["px"])
    r = random.Random(nom)
    F = fruit(c)
    q = c["q"]
    long_ = max(c["forme"][0], 1.0) * (F[0].vertices and max(v.co.x for v in F[0].vertices) * 2) / max(c["forme"][0], 1e-3)
    ax, ay = q * 0.93 * max(1.0, long_ * 0.94), q * 0.84
    nx, ny = max(2, round(W / ax)), max(2, 2 * round(H / ay / 2))
    top = 0
    for couche in range(3):
        for j in range(ny):
            for i in range(nx):
                x = (i + 0.5 * (j % 2) + 0.5 * (couche % 2) + r.uniform(-0.14, 0.14)) * W / nx
                y = (j + 0.5 * (couche % 2) + r.uniform(-0.14, 0.14)) * H / ny
                if couche == 2 and r.random() < 0.45:                    # le dessus n'est pas complet : le tas n'est pas un dallage
                    continue
                z = couche * q * 0.62 + r.uniform(-0.10, 0.10) * q
                s = q * r.uniform(0.90, 1.08)
                if long_ > 1.3:
                    e = Euler((r.uniform(0, 6.28), r.uniform(-0.35, 0.35), r.uniform(-0.6, 0.6) + (math.pi if r.random() < 0.5 else 0)))
                else:
                    e = Euler((r.uniform(0, 6.28), r.uniform(0, 6.28), r.uniform(0, 6.28)))
                poser(sc, r.choice(F), Matrix.LocRotScale(Vector((x % W, y % H, z)), e, Vector((s, s, s))), W, H, q * max(1.2, long_))
                top = max(top, z + s / 2)
    me = bpy.data.meshes.new("fond")
    me.from_pydata([(-1, -1, -q), (2, -1, -q), (2, 2, -q), (-1, 2, -q)], [], [(0, 1, 2, 3)])
    me.materials.append(uni("fond", (0.02, 0.015, 0.01)))
    sc.collection.objects.link(bpy.data.objects.new("fond", me))
    finir(sc, nom, W, H, q * 1.45, top, [c["src"]], noir=0.25)


def image(nom_src, taille, teinte, ecart=0.12):
    """Matière « objet du bâtiment » pour les cuissons : image de terre cuite projetée en boîte, teinte qui varie d'un objet à l'autre."""
    m = bpy.data.materials.new("terre")
    m.use_nodes = True
    nt = m.node_tree
    N, L = nt.nodes, nt.links
    d = os.path.join(S, nom_src)
    f = lambda k: next(os.path.join(d, x) for x in os.listdir(d) if x.startswith(k))
    g, mp, ob = N.new("ShaderNodeNewGeometry"), N.new("ShaderNodeMapping"), N.new("ShaderNodeObjectInfo")
    L.new(g.outputs["Position"], mp.inputs[0])
    mp.inputs["Scale"].default_value = (1 / taille,) * 3
    v = N.new("ShaderNodeVectorMath")
    v.operation = "SCALE"
    v.inputs[0].default_value = (7.3, 3.1, 5.7)
    L.new(ob.outputs["Random"], v.inputs["Scale"])
    L.new(v.outputs[0], mp.inputs["Location"])
    S_ = {}
    for k in ("couleur", "rugosite"):
        t = N.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(f(k))
        t.projection, t.projection_blend = "BOX", 0.2
        if k != "couleur":
            t.image.colorspace_settings.name = "Non-Color"
        L.new(mp.outputs[0], t.inputs[0])
        S_[k] = t.outputs[0]
    bw = N.new("ShaderNodeRGBToBW")
    L.new(S_["couleur"], bw.inputs[0])
    di = N.new("ShaderNodeMath")
    di.operation = "DIVIDE"
    di.inputs[1].default_value = moyenne(bpy.data.images[-1] if False else next(n.image for n in N if n.type == "TEX_IMAGE" and "couleur" in n.image.filepath))
    L.new(bw.outputs[0], di.inputs[0])
    va = N.new("ShaderNodeMath")                                         # chaque brique a sa cuisson
    va.operation = "MULTIPLY_ADD"
    va.inputs[1].default_value, va.inputs[2].default_value = 2.6 * ecart, 1 - 1.3 * ecart
    L.new(ob.outputs["Random"], va.inputs[0])
    mu = N.new("ShaderNodeMath")
    mu.operation = "MULTIPLY"
    L.new(di.outputs[0], mu.inputs[0])
    L.new(va.outputs[0], mu.inputs[1])
    vm = N.new("ShaderNodeVectorMath")
    vm.operation = "MULTIPLY"
    L.new(mu.outputs[0], vm.inputs[0])
    vm.inputs[1].default_value = teinte
    aov(nt, "Coul", vm.outputs[0])
    aov(nt, "Rug", S_["rugosite"])
    return m


def _brique(bout, w, h, r):
    """Brique creuse vue de face (z = vers l'œil). bout : les trous ; sinon la face striée."""
    import bmesh
    e, nx, nz = 0.009, 4 if w > 0.17 else 3, 3
    V, F = [], []

    def boite(x0, x1, y0, y1, z0, z1):
        k = len(V)
        V.extend([(x, y, z) for z in (z0, z1) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))])
        F.extend([tuple(k + i for i in f) for f in ((3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))])
    if bout:
        for i in range(nx + 1):                                          # cloisons
            x = -w / 2 + e / 2 + i * (w - e) / nx
            boite(x - e / 2, x + e / 2, -h / 2, h / 2, -0.12, -0.0007 * (i % 2))
        for j in range(nz + 1):
            y = -h / 2 + e / 2 + j * (h - e) / nz
            boite(-w / 2, w / 2, y - e / 2, y + e / 2, -0.12, -0.0004 * (j % 2))
    else:
        n = 14                                                           # stries d'accrochage
        boite(-w / 2, w / 2, -h / 2, h / 2, -0.05, -0.0025)
        for j in range(n):
            y0, y1 = -h / 2 + j * h / n, -h / 2 + (j + 1) * h / n
            if j in (0, n - 1):
                boite(-w / 2, w / 2, y0, y1, -0.01, 0.0)
            else:
                boite(-w / 2, w / 2, y0 + 0.0012, y1 - 0.0012, -0.01, 0.0 - 0.0006 * (j % 2))
    me = bpy.data.meshes.new("b")
    me.from_pydata(V, [], F)
    o = bpy.data.objects.new("b", me)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    m = o.modifiers.new("c", "BEVEL")
    m.width, m.segments = 0.0012, 2
    m = o.modifiers.new("s", "REMESH") if bout else None                  # les cloisons ne font qu'un seul corps, aux arêtes molles
    if m:
        m.mode, m.voxel_size, m.use_smooth_shade = "VOXEL", 0.0013, True
        q = o.modifiers.new("l", "SMOOTH")
        q.factor, q.iterations = 0.5, 3
    d = o.modifiers.new("d", "DISPLACE")
    t = bpy.data.textures.new("d", "CLOUDS")
    t.noise_scale = 0.02
    d.texture, d.strength, d.mid_level = t, 0.0022, 0.5
    for m in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)
    me = o.data
    for p in me.polygons:
        p.use_smooth = bout
    bpy.data.objects.remove(o)
    return me


def briques(bout):
    nom = "Brique_Trous" if bout else "Brique_Stries"
    w, h = (0.20, 0.15) if bout else (0.30, 0.15)
    nx, ny = (4, 4) if bout else (3, 4)
    W, H = nx * w, ny * h
    sc = scene(W, H, 1536)
    r = random.Random(nom)
    m = image("Anc_Terracotta", 0.45, (0.50, 0.185, 0.085), 0.16)
    F = [_brique(bout, w - 0.004, h - 0.004, r) for _ in range(1)]
    for f in F:
        f.materials.clear()
        f.materials.append(m)
    for j in range(ny):
        for i in range(nx):
            e = Euler((r.uniform(-0.008, 0.008), r.uniform(-0.008, 0.008), r.uniform(-0.007, 0.007) + (math.pi if r.random() < 0.5 else 0)))
            M = Matrix.LocRotScale(Vector(((i + 0.5) * w, (j + 0.5) * h, r.uniform(-0.006, 0.006))), e, Vector((1, 1, 1)))
            # chaque brique et ses répétitions gardent le même tirage de teinte : un objet par pose, même nom de graine
            for dx in (-W, 0, W):
                for dy in (-H, 0, H):
                    x, y = M.translation.x + dx, M.translation.y + dy
                    if -w < x < W + w and -h < y < H + h:
                        o = bpy.data.objects.new(f"b{i}_{j}_{dx > 0}_{dx < 0}_{dy > 0}_{dy < 0}", F[0])
                        sc.collection.objects.link(o)
                        o.matrix_world = Matrix.Translation((dx, dy, 0)) @ M
    me = bpy.data.meshes.new("fond")
    me.from_pydata([(-1, -1, -0.11), (2, -1, -0.11), (2, 2, -0.11), (-1, 2, -0.11)], [], [(0, 1, 2, 3)])
    me.materials.append(uni("fond", (0.03, 0.014, 0.008)))
    sc.collection.objects.link(bpy.data.objects.new("fond", me))
    finir(sc, nom, W, H, 0.030 if bout else 0.012, 0.008, ["Anc_Terracotta"], noir=0.80 if bout else 0.1)


def mais():
    """Grains d'un épi, à dérouler autour d'un cylindre : rangs dans le sens de l'épi."""
    W = H = 0.080
    sc = scene(W, H, 512)
    r = random.Random("mais")
    c = dict(src="lemon", teinte=(0.72, 0.40, 0.05), part=1.0, forme=(1, 1, 1), contraste=0.5)
    F = fruit(c)
    nx, ny = 10, 16
    for j in range(ny):
        for i in range(nx):
            z = r.uniform(-0.0006, 0.0006)
            s = Vector((W / nx * 1.02, H / ny * 1.10, 0.009)) * r.uniform(0.94, 1.04)
            poser(sc, F[0], Matrix.LocRotScale(Vector(((i + 0.5) * W / nx, (j + 0.5 * (i % 2) + r.uniform(-0.1, 0.1)) * H / ny, z)), Euler((0, 0, r.uniform(-0.12, 0.12))), s), W, H, 0.02)
    me = bpy.data.meshes.new("fond")
    me.from_pydata([(-1, -1, -0.003), (2, -1, -0.003), (2, 2, -0.003), (-1, 2, -0.003)], [], [(0, 1, 2, 3)])
    me.materials.append(uni("fond", (0.25, 0.12, 0.02)))
    sc.collection.objects.link(bpy.data.objects.new("fond", me))
    finir(sc, "Mais", W, H, 0.0045, 0.0050, ["lemon"], noir=0.45)


a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
for n in a or list(T) + ["Brique_Trous", "Brique_Stries", "Mais"]:
    t0 = time.time()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if n == "Mais":
        mais()
    elif n.startswith("Brique"):
        briques(n == "Brique_Trous")
    else:
        tas(n)
    print("DUREE", n, round(time.time() - t0), "s", flush=True)
