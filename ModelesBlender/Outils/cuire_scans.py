"""Allège un modèle scanné (Poly Haven, CC0) et recopie ses détails dans des images : couleur, normale, rugosité, occlusion, métal.

    blender -b --factory-startup -P cuire_scans.py -- [nom ...]        (TN_GPU=1 : carte graphique)

Résultat : Matieres/Scan_<nom>/2K/... et Scans/<nom>.blend (maillages <nom>.0, .1, .2 ; pied à z = 0, centré).
"""
import json
import math
import os
import re
import sys
import time

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ICI = os.path.dirname(os.path.abspath(__file__))
R = os.path.dirname(ICI)
sys.path.insert(0, ICI)
# sac de ciment : « CEMENT » devient « CIMENT » (les le premier E est recouvert, puis sa barre droite reposée au milieu : 7e nombre = 1, morceau pris dans l'image intacte), nom d'entreprise effacé.
# (x0, y0, x1, y1, xs, ys) en 1932es de l'image d'origine, y vers le bas : le rectangle reçoit le morceau de papier qui commence en (xs, ys)
CIMENT = [(526, 110, 611, 213, 715, 110), (1533, 88, 1623, 191, 1715, 88), (174, 764, 277, 845, 174, 950), (668, 1264, 782, 1363, 505, 1264), (1376, 1225, 1464, 1302, 1262, 1225), (1591, 1289, 1681, 1364, 1760, 1289),
          (558, 110, 579, 213, 589, 110, 1), (1567, 88, 1588, 191, 1600, 88, 1), (174, 799, 277, 825, 174, 821, 1), (668, 1302, 782, 1329, 668, 1275, 1), (1376, 1253, 1464, 1275, 1376, 1234, 1), (1591, 1316, 1681, 1338, 1591, 1335, 1),
          (1355, 853, 1467, 1106, 505, 1400), (1590, 1488, 1702, 1738, 505, 1400), (628, 1172, 656, 1797, 590, 1172), (288, 420, 312, 900, 140, 420), (1346, 1153, 1370, 1612, 1300, 1153), (1684, 978, 1706, 1437, 1712, 978)]
# nom -> objets gardés (expression), triangles, pixels, réglages
S = {
    "clim": dict(src="exterior_aircon_unit", obj=r"^exterior_aircon_unit$", forme="boite", cage=0.06, rayon=7.0, tris=560, px=1024),
    "clim_rouille": dict(src="exterior_aircon_unit", obj=r"rusted", forme="boite", cage=0.06, rayon=7.0, tris=560, px=1024),
    "fut": dict(src="barrel_03", tris=640, px=1024),
    "carton": dict(src="cardboard_box_01", tris=280, px=1024),
    "ciment": dict(src="cement_bag", retouche=CIMENT, cage=0.04, tris=98, px=1024),
    "canape": dict(src="sofa_02", cage=0.03, tris=2900, px=2048, arrondi=2),
    "tele": dict(src="Television_01", effacer=[(.426, .386, .444, .461), (.848, .886, .866, .957), (.152, .288, .183, .352)], cage=0.03, tris=640, px=1024),
    "pneu": dict(src="old_tyre", forme="tore", tris=360, px=1024),
    "ardoise": dict(src="standing_chalkboard_01", tris=440, px=1024),
    "armoire": dict(src="utility_box_02", tris=560, px=1536),
    "sac": dict(src="trashbag", forme="voxel", grain=0.022, cage=0.035, tris=300, px=1024),
    "chaise": dict(src="plastic_monobloc_chair_01", tris=880, px=1024),
    "chaise_b": dict(src="plastic_monobloc_chair_01", tris=440, px=1024),
    "citron": dict(src="lemon", moyen=0.7, tris=160, px=512), "pomme": dict(src="food_apple_01", moyen=0.7, tris=160, px=512), "figue": dict(src="food_avocado_01", obj=r"^food_avocado_01$", moyen=0.7, tris=150, px=512),
    "oignon": dict(src="yellow_onion", moyen=0.7, tris=160, px=512),
    "pasteque": dict(src="food_lime_01", rayures=9, tris=640, px=1024), "pain": dict(src="hamburger_buns", obj=r"_02$", tris=84, px=256),
    "ballon": dict(src="dirty_football", tris=320, px=1024), "pot_a": dict(src="ceramic_vase_01", tris=240, px=512), "pot_b": dict(src="ceramic_vase_02", tris=240, px=512), "pot_c": dict(src="ceramic_vase_04", tris=240, px=512),
    "pot_bleu": dict(src="antique_ceramic_vase_01", tris=360, px=1024), "jerrican": dict(src="plastic_jerrycan", tris=460, px=1024), "balai": dict(src="wooden_broom", obj=r"^wooden_broom(_handle)?$", forme="voxel", grain=0.0045, cage=0.012, miette=0.0, tris=420, px=1024),
    "canon": dict(src="cannon_01", tris=2400, px=2048, miette=0.02), "panier": dict(src="wicker_basket_01", forme="voxel", grain=0.013, cage=0.020, miette=0.0, tris=460, px=1024), "panier_b": dict(src="wicker_basket_02", obj=r"_base$", tris=360, px=1024),
    "pelle": dict(src="rusted_spade_01", tris=260, px=1024), "caillou": dict(src="rock_09", tris=60, px=512), "rocher": dict(src="rock_09", moyen=0.45, tris=300, px=1024), "caillou_b": dict(src="stone_01", tris=60, px=512),
    "caisse_plastique": dict(src="plastic_crate_02", tris=560, px=1024, miette=0.0), "etagere": dict(src="steel_frame_shelves_01", tris=640, px=1024, miette=0.0, cage=0.008),
    "borne": dict(src="fire_hydrant", obj=r"_aged$", forme="voxel", grain=0.010, cage=0.03, tris=800, px=1024),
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


RAYURES = 0


def emission(m, quoi):
    """Copie d'une matière où l'entrée voulue du Principled sort en lumière."""
    m = m.copy()
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL" and n.is_active_output)
    e = nt.nodes.new("ShaderNodeEmission")

    def brancher(ent, vers):
        if ent.is_linked:
            nt.links.new(ent.links[0].from_socket, vers)
        else:
            v = ent.default_value
            vers.default_value = tuple(v) if hasattr(v, "__len__") else ((v, v, v, 1) if vers.type == "RGBA" else v)
    s = b.inputs[quoi]
    brancher(s, e.inputs[0])
    if quoi == "Base Color" and RAYURES:                                 # pastèque : bandes vert sombre aux bords déchirés, d'un pôle à l'autre
        N, L = nt.nodes, nt.links
        tc, sx, at, no = N.new("ShaderNodeTexCoord"), N.new("ShaderNodeSeparateXYZ"), N.new("ShaderNodeMath"), N.new("ShaderNodeTexNoise")
        L.new(tc.outputs["Object"], sx.inputs[0])
        at.operation = "ARCTAN2"
        L.new(sx.outputs[0], at.inputs[0])
        L.new(sx.outputs[1], at.inputs[1])
        no.inputs["Scale"].default_value, no.inputs["Detail"].default_value = 60, 8
        ad = N.new("ShaderNodeMath")
        ad.operation = "MULTIPLY_ADD"
        L.new(no.outputs[0], ad.inputs[0])
        ad.inputs[1].default_value = 0.55
        L.new(at.outputs[0], ad.inputs[2])
        si, mu = N.new("ShaderNodeMath"), N.new("ShaderNodeMath")
        mu.operation, mu.inputs[1].default_value = "MULTIPLY", RAYURES
        si.operation = "SINE"
        L.new(ad.outputs[0], mu.inputs[0])
        L.new(mu.outputs[0], si.inputs[0])
        ra = N.new("ShaderNodeMapRange")
        ra.interpolation_type = "SMOOTHSTEP"
        ra.inputs[1].default_value, ra.inputs[2].default_value = -0.25, 0.35
        L.new(si.outputs[0], ra.inputs[0])
        bw, xx = N.new("ShaderNodeRGBToBW"), N.new("ShaderNodeMix")
        L.new(s.links[0].from_socket, bw.inputs[0])
        xx.data_type = "RGBA"
        q = [i for i in xx.inputs if i.identifier in ("A_Color", "B_Color")]
        q[0].default_value, q[1].default_value = (0.62, 1.05, 0.22, 1), (0.10, 0.24, 0.055, 1)
        L.new(ra.outputs[0], xx.inputs["Factor"])
        vm = N.new("ShaderNodeVectorMath")
        vm.operation = "MULTIPLY"
        L.new(bw.outputs[0], vm.inputs[0])
        L.new(next(o for o in xx.outputs if o.identifier == "Result_Color"), vm.inputs[1])
        L.new(vm.outputs[0], e.inputs[0])
    if quoi == "Base Color" and b.inputs["Alpha"].is_linked:               # un trou de grille est noir
        x = nt.nodes.new("ShaderNodeMix")
        x.data_type, x.blend_type = "RGBA", "MIX"
        A = [i for i in x.inputs if i.identifier in ("A_Color", "B_Color")]
        A[0].default_value = (0.012, 0.012, 0.012, 1)
        brancher(s, A[1])
        nt.links.new(b.inputs["Alpha"].links[0].from_socket, x.inputs["Factor"])
        nt.links.new(next(o for o in x.outputs if o.identifier == "Result_Color"), e.inputs[0])
    nt.links.new(e.outputs[0], out.inputs["Surface"])
    return m


def cacher(me, haut):
    """Retire les faces qu'aucun regard extérieur n'atteint. Prudent : 7 points par face, 160 directions, et la forme d'origine sert d'écran."""
    P = [v.co.copy() for v in me.vertices]
    F = [tuple(p.vertices) for p in me.polygons]
    t = BVHTree.FromPolygons(P, F)
    g = math.pi * (3 - math.sqrt(5))
    D = []
    for i in range(160):
        z = 1 - 2 * (i + 0.5) / 160
        q = math.sqrt(1 - z * z)
        D.append(Vector((q * math.cos(g * i), q * math.sin(g * i), z)))
    morts = []
    for p in me.polygons:
        Q = [P[i] for i in p.vertices]
        c = p.center
        pts = [c] + [c.lerp(q, 0.55) for q in Q] + [c.lerp((Q[k] + Q[(k + 1) % len(Q)]) / 2, 0.8) for k in range(len(Q))]
        vu = False
        for o0 in pts:
            for s in (1, -1):
                o = o0 + p.normal * 0.0004 * s
                for d in D:
                    if d.dot(p.normal) * s > 0.03 and t.ray_cast(o, d)[0] is None:
                        vu = True
                        break
                if vu:
                    break
            if vu:
                break
        if not vu:
            morts.append(p.index)
    return morts


def bords(o):
    import collections
    k = collections.Counter(tuple(sorted(e)) for p in o.data.polygons for e in p.edge_keys)
    return sum(1 for v in k.values() if v == 1)


def blanc():
    m = bpy.data.materials.get("blanc") or bpy.data.materials.new("blanc")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    e, o = nt.nodes.new("ShaderNodeEmission"), nt.nodes.new("ShaderNodeOutputMaterial")
    e.inputs[0].default_value = (1, 1, 1, 1)
    nt.links.new(e.outputs[0], o.inputs[0])
    return m


def simple(forme, haut, nom):
    """Forme de base dessinée à la main, à la taille de l'objet : caisse aux arêtes cassées, ou pneu tourné."""
    P = np.array([v.co for v in haut.data.vertices])
    if forme == "boite":                                                 # le caisson seul : ni pieds, ni tuyau
        g = P[np.abs(P[:, 0]) > np.abs(P[:, 0]).max() * 0.93]
        z0, z1 = np.percentile(g[:, 2], [2, 100])
        k = P[(P[:, 2] > z0 + 0.03) & (P[:, 2] < z1 - 0.03) & (np.abs(P[:, 0]) < np.abs(P[:, 0]).max() * 0.8)]
        y0, y1 = np.percentile(k[:, 1], [1, 99.5])
        x = float(np.percentile(np.abs(g[:, 0]), 60))
        e = 0.012
        V, F = [], []
        A = [(-x, y0), (x, y0), (x, y1), (-x, y1)]
        c8 = [(-x + e, y0), (x - e, y0), (x, y0 + e), (x, y1 - e), (x - e, y1), (-x + e, y1), (-x, y1 - e), (-x, y0 + e)]
        for z, r in ((z0, 1.0), (z1 - e, 1.0), (z1, 0.97)):
            V += [(a * r, (b - (y0 + y1) / 2) * r + (y0 + y1) / 2, z) for a, b in c8]
        for j in range(2):
            for i in range(8):
                F.append((j * 8 + i, j * 8 + (i + 1) % 8, (j + 1) * 8 + (i + 1) % 8, (j + 1) * 8 + i))
        F += [tuple(range(16, 24)), tuple(range(7, -1, -1))]
        print("CAISSON", nom, [round(float(q), 3) for q in (-x, x, y0, y1, z0, z1)])
    else:
        r1 = (P[:, 2].max() - P[:, 2].min()) / 2
        zc, e = r1, (P[:, 1].max() - P[:, 1].min()) / 2
        r0 = float(np.min(np.hypot(P[:, 0], P[:, 2] - zc)))
        prof = [(r0, -e * 0.55), (r0 + (r1 - r0) * 0.45, -e), (r1 * 0.965, -e * 0.86), (r1, -e * 0.35), (r1, e * 0.35), (r1 * 0.965, e * 0.86), (r0 + (r1 - r0) * 0.45, e), (r0, e * 0.55)]
        n = 24
        V = [(r * math.cos(2 * math.pi * i / n), y, zc + r * math.sin(2 * math.pi * i / n)) for i in range(n) for r, y in prof]
        m = len(prof)
        F = [(i * m + j, i * m + j + 1, ((i + 1) % n) * m + j + 1, ((i + 1) % n) * m + j) for i in range(n) for j in range(m - 1)]
        F += [(((i + 1) % n) * m, i * m, i * m + m - 1, ((i + 1) % n) * m + m - 1)[::-1] for i in range(n)]       # intérieur : on le voit par le trou
    me = bpy.data.meshes.new(nom)
    me.from_pydata([tuple(map(float, v)) for v in V], [], F)
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me)
    bm.free()
    return me


def retoucher(L):
    """Recouvre des morceaux de l'image d'origine, en mémoire seulement (le fichier téléchargé ne change pas)."""
    i = next(i for i in bpy.data.images if "diff" in i.name.lower() or "diff" in i.filepath.lower())
    w, h = i.size
    a = np.empty(w * h * 4, np.float32)
    i.pixels.foreach_get(a)
    a = a.reshape(h, w, 4)[::-1].copy()
    a0 = a.copy()
    k = w / 1932
    for q in L:
        x0, y0, x1, y1, xs, ys = [int(round(z * k)) for z in q[:6]]
        l, m = x1 - x0, y1 - y0
        yy, xx = np.mgrid[0:m, 0:l]
        f = np.clip((np.minimum(np.minimum(xx, l - 1 - xx), np.minimum(yy, m - 1 - yy)) + 1) / 4.0, 0, 1)[..., None]
        z = (a0 if len(q) > 6 else a)[ys:ys + m, xs:xs + l].copy()
        a[y0:y1, x0:x1] = a[y0:y1, x0:x1] * (1 - f) + z * f
    i.pixels.foreach_set(a[::-1].astype(np.float32).ravel())
    i.update()
    i.pack()


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def decimer(o, cible):
    for _ in range(4):
        n = tris(o)
        if n <= cible:
            break
        m = o.modifiers.new("d", "DECIMATE")
        m.ratio, m.use_collapse_triangulate = max(0.0005, cible / n * 0.985), True
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier="d")


def ecrire(p, a, q=94):
    import rameaux_photo_ecrire as w
    w.ecrire(p, a, q=q)


def un(nom):
    t0 = time.time()
    c = S[nom]
    global RAYURES
    RAYURES = c.get("rayures", 0)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    p = os.path.join(R, "Sources", "Modeles", c["src"], c["src"] + ".blend")
    with bpy.data.libraries.load(p) as (a, b):
        b.objects = [q for q in a.objects if not q.startswith("wdg") and re.search(c.get("obj", "."), q) and not re.search(r"LOD[1-5]", q)]
    if c.get("retouche"):
        retoucher(c["retouche"])
    L = [o for o in b.objects if o and o.type == "MESH"]
    for o in L:
        sc.collection.objects.link(o)
        if o.parent and o.parent not in L:
            m = o.matrix_world.copy()
            o.parent = None
            o.matrix_world = m
    bpy.context.view_layer.update()
    for o in L:
        o.select_set(True)
    bpy.context.view_layer.objects.active = L[0]
    bpy.ops.object.make_single_user(object=True, obdata=True)
    bpy.ops.object.convert(target="MESH")
    if len(L) > 1:
        bpy.ops.object.join()
    haut = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if c.get("arrondi"):                                                # modèle de départ trop anguleux : arrondi avant de cuire
        m = haut.modifiers.new("arrondi", "SUBSURF")
        m.levels = m.render_levels = c["arrondi"]
        bpy.ops.object.modifier_apply(modifier="arrondi")
    P = np.array([v.co for v in haut.data.vertices])
    d = Vector((-(P[:, 0].min() + P[:, 0].max()) / 2, -(P[:, 1].min() + P[:, 1].max()) / 2, -P[:, 2].min()))
    haut.data.transform(__import__("mathutils").Matrix.Translation(d))
    haut.name = "haut"
    dim = P.max(0) - P.min(0)
    diag = float(np.linalg.norm(dim))
    bas = haut.copy()
    bas.data = haut.data.copy()
    bas.name = nom + ".0"
    sc.collection.objects.link(bas)
    bpy.ops.object.select_all(action="DESELECT")
    bas.select_set(True)
    bpy.context.view_layer.objects.active = bas
    import bmesh
    forme = c.get("forme")
    if forme in ("boite", "tore"):
        bas.data = simple(forme, haut, nom)
    elif forme == "voxel":
        m = bas.modifiers.new("v", "REMESH")
        m.mode, m.voxel_size = "VOXEL", c["grain"]
        bpy.ops.object.modifier_apply(modifier="v")
    bm = bmesh.new()
    bm.from_mesh(bas.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=diag * 0.0008)
    bmesh.ops.dissolve_degenerate(bm, dist=diag * 0.0004, edges=bm.edges[:])
    bm.to_mesh(bas.data)
    b0 = bords(bas)
    morts = cacher(bas.data, haut) if forme not in ("boite", "tore") else []
    bm.free()
    bm = bmesh.new()
    bm.from_mesh(bas.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in morts], context="FACES")
    # miettes : morceaux séparés minuscules (vis, écrous) : ils passent dans l'image
    bm.verts.ensure_lookup_table()
    vus, miettes = set(), []
    for v in bm.verts:
        if v in vus:
            continue
        pile, comp = [v], []
        vus.add(v)
        while pile:
            x = pile.pop()
            comp.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y not in vus:
                    vus.add(y)
                    pile.append(y)
        Q = np.array([x.co for x in comp])
        if np.linalg.norm(Q.max(0) - Q.min(0)) < diag * c.get("miette", 0.045):
            miettes += comp
    bmesh.ops.delete(bm, geom=miettes, context="VERTS")
    bm.to_mesh(bas.data)
    bm.free()
    n0 = tris(haut)
    b1 = bords(bas)
    decimer(bas, c["tris"])
    print("BORDS", nom, "soudé", b0, "caché", b1, "allégé", bords(bas))
    bas.data.materials.clear()
    for x in list(bas.data.uv_layers):
        bas.data.uv_layers.remove(x)
    for x in list(bas.data.color_attributes):
        bas.data.color_attributes.remove(x)
    if bas.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bas.data.uv_layers.new(name="UVMap")
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(180 if "moyen" in c else 38))      # fruit : aucune arête, l'ombrage reste rond
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.006, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(margin=0.006, rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    # cuisson
    gpu(sc)
    px = c["px"]
    m = bpy.data.materials.new("cible")
    m.use_nodes = True
    ti = m.node_tree.nodes.new("ShaderNodeTexImage")
    m.node_tree.nodes.active = ti
    bas.data.materials.append(m)
    bk = sc.render.bake
    bk.use_selected_to_active, bk.cage_extrusion, bk.max_ray_distance, bk.margin = True, diag * c.get("cage", 0.018), diag * c.get("cage", 0.018) * c.get("rayon", 2.6), 24
    bk.margin_type = "EXTEND"
    orig = list(haut.data.materials)
    A = {}
    haut.select_set(True)
    for quoi, typ, ech in (("plein", "EMIT", 4), ("Base Color", "EMIT", 16), ("Roughness", "EMIT", 8), ("Metallic", "EMIT", 8), ("n", "NORMAL", 16), ("o", "AO", 64)):
        sc.cycles.samples = ech
        i = bpy.data.images.new(quoi, px, px, alpha=False, float_buffer=True)
        i.colorspace_settings.name = "Non-Color"
        i.generated_color = (0.5, 0.5, 1, 1) if typ == "NORMAL" else (0, 0, 0, 1)
        ti.image = i
        if typ == "EMIT":
            for k, x in enumerate(orig):
                haut.data.materials[k] = emission(x, quoi) if quoi != "plein" else blanc()
        else:
            for k, x in enumerate(orig):
                haut.data.materials[k] = x
        bpy.ops.object.bake(type=typ)
        a = np.empty(px * px * 4, np.float32)
        i.pixels.foreach_get(a)
        A[quoi] = a.reshape(px, px, 4)[..., :3].copy()
    from rameaux_photo_ecrire import prolonger                              # là où le rayon n'a rien touché : la couleur du bord
    w = (A.pop("plein")[..., 0] > 0.5).astype(np.float32)
    P4 = lambda q: [int(round(z * px)) for z in q]
    for q in c.get("effacer", []):                                       # noms et marques : effacés
        x0, y0, x1, y1 = P4(q)
        w[y0:y1, x0:x1] = 0
    A = {k: prolonger(v, w) for k, v in A.items()}
    for q in c.get("cloner", []):                                        # étiquettes : recouvertes par un morceau de la même surface, bord fondu
        x0, y0, x1, y1, xs, ys = P4(q)
        h, l = y1 - y0, x1 - x0
        yy, xx = np.mgrid[0:h, 0:l]
        f = np.clip(np.minimum(np.minimum(xx, l - 1 - xx), np.minimum(yy, h - 1 - yy)) / 8.0, 0, 1)[..., None].astype(np.float32)
        for k in A:
            z = A[k][ys:ys + h, xs:xs + l].copy()
            A[k][y0:y1, x0:x1] = A[k][y0:y1, x0:x1] * (1 - f) + z * f
    c_ = np.clip(A["Base Color"], 0, 1)
    c_ = np.clip(c_, 0.004, 0.93)
    srgb = np.where(c_ <= 0.0031308, c_ * 12.92, 1.055 * np.maximum(c_, 1e-8) ** (1 / 2.4) - 0.055)
    mat = "Scan_" + nom
    dos = os.path.join(R, "Matieres", mat)
    os.makedirs(os.path.join(dos, "2K"), exist_ok=True)
    e = lambda k, x: os.path.join(dos, "2K", f"{mat}_{k}.{x}")
    met = A["Metallic"][..., 0]
    cartes = ["Couleur", "Normal", "Rugosite", "Occlusion"]
    ecrire(e("Couleur", "jpg"), srgb)
    ecrire(e("Normal", "png"), np.clip(A["n"], 0, 1))
    ecrire(e("Rugosite", "jpg"), np.clip(A["Roughness"][..., 0], 0.06, 0.97))
    ecrire(e("Occlusion", "jpg"), np.clip(A["o"][..., 0], 0.05, 1))
    if met.max() > 0.2:
        ecrire(e("Metal", "jpg"), np.clip(met, 0, 1))
        cartes.append("Metal")
    s = json.load(open(os.path.join(R, "Sources", "Modeles", c["src"], "source.json"), encoding="utf-8"))
    json.dump(dict(nom=mat, taille_m=[1.0, 1.0], pixels=[px, px], profondeur_mm=0.0, cartes=cartes, sources=[s["lien"] + " (" + s["licence"] + ")"], triangles_source=n0, triangles=tris(bas), dims=[round(float(x), 3) for x in dim],
                   note="une image pour l'objet entier, recopiée depuis le modèle scanné"), open(os.path.join(dos, "fiche.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    # niveaux plus légers : mêmes UV
    bas.data.materials.clear()
    haut.select_set(False)
    L = [bas]
    for k, f in ((1, c.get("moyen", 0.5)), (2, 0.18)):
        o = bas.copy()
        o.data = bas.data.copy()
        o.name = f"{nom}.{k}"
        sc.collection.objects.link(o)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        decimer(o, max(24, c["tris"] * f))
        L.append(o)
    for o in L:
        o.data.name = o.name
    os.makedirs(os.path.join(R, "Scans"), exist_ok=True)
    bpy.data.libraries.write(os.path.join(R, "Scans", nom + ".blend"), set(L), compress=True)
    print("SCAN", nom, "triangles", n0, "->", [tris(o) for o in L], "cachées", len(morts), "dims", [round(float(x), 2) for x in dim], "métal", round(float(met.mean()), 2), round(time.time() - t0), "s", flush=True)


a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
for nom in a or list(S):
    un(nom)
