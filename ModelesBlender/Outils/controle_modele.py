"""Contrôle automatique des pièces livrées (MODELES_REALISTES.md, partie 12). Une seule ligne vraie = pièce refusée.

    blender -b --factory-startup -P controle_modele.py -- <CODE|chemin.blend> ...      -> <fichier>.controle.json
    python -I controle_modele.py --bilan                                                -> docs/CONTROLE_MODELES.csv

Le contrôle à l'œil (note sur 16 par un agent séparé) se fait à part, sur les images de docs/Preuves.
"""
import collections
import csv
import glob
import json
import math
import os
import sys
import time

ICI = os.path.dirname(os.path.abspath(__file__))
RACINE = os.path.dirname(ICI)
PROJET = os.path.dirname(RACINE)
CALCULES = {"TEX_NOISE", "TEX_VORONOI", "TEX_WAVE", "TEX_BRICK", "TEX_CHECKER", "TEX_MAGIC", "TEX_GRADIENT", "TEX_WHITE_NOISE", "TEX_GABOR", "DISPLACEMENT", "VECTOR_DISPLACEMENT"}
EXIGEES = {"Couleur", "Normal", "Rugosite", "Occlusion"}
DECOUPES = ("DOOR", "GARAGE", "FENCE_ChainLink_Panel", "FENCE_WeldedMesh_Panel")      # faces coupées exprès : masques d'usure des portes ; pliage du grillage dans le jeu


def bilan():
    L = []
    for p in sorted(glob.glob(os.path.join(RACINE, "Pieces", "*.controle.json"))):
        L += json.load(open(p, encoding="utf-8"))["pieces"]
    with open(os.path.join(PROJET, "docs", "CONTROLE_MODELES.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f, delimiter=";")
        w.writerow(["Modele", "Resultat", "Triangles", "Budget", "Matieres", "Nettete_px_m", "Raisons"])
        for x in L:
            w.writerow([x["nom"], "reçu" if not x["refus"] else "refusé", x["tris"], x["budget"], x["matieres"], x["nettete"], " / ".join(x["refus"])])
    c = collections.Counter(r.split(" :")[0] for x in L for r in x["refus"])
    print(len(L), "pièces,", sum(1 for x in L if not x["refus"]), "reçues", dict(c))


if "--bilan" in sys.argv:
    bilan()
    sys.exit()

import bmesh                                                             # noqa: E402
import bpy                                                               # noqa: E402
import numpy as np                                                       # noqa: E402

IMAGES, MATIERES = {}, {}


def lire(i):
    """Réduit à 512 : assez pour juger l'étendue et les zones brûlées."""
    a = np.empty(i.size[0] * i.size[1] * 4, np.float32)
    i.pixels.foreach_get(a)
    return a.reshape(i.size[1], i.size[0], 4)[::4, ::4, :3]


def image(i, carte):
    k = i.filepath
    if k in IMAGES:
        return IMAGES[k]
    R = []
    carte = carte.replace("Usure ", "")                              # images de la matière d'usure commune
    p = bpy.path.abspath(i.filepath, library=i.library)
    if not os.path.exists(p):
        R.append(f"image introuvable : {os.path.basename(p)}")
    else:
        if carte == "Hauteur":
            a = lire(i)[..., 0]
            e = float(np.percentile(a, 99.7) - np.percentile(a, 0.3))
            if e < 0.5:
                R.append(f"hauteur trop plate : {i.name} {e:.2f}")
        if carte == "Couleur":
            a = lire(i)
            z = float(((a <= 0.002).all(2) | (a >= 0.998).all(2)).mean())
            if z > 0.02:
                R.append(f"couleur brûlée ou bouchée : {i.name} {z:.0%}")
        if (i.colorspace_settings.name == "sRGB") != (carte == "Couleur"):
            R.append(f"espace de couleur faux : {i.name}")
    IMAGES[k] = R
    return R


def noeuds(nt, vus=None):
    vus = vus if vus is not None else set()
    if nt is None or nt in vus:
        return
    vus.add(nt)
    for n in nt.nodes:
        yield nt, n
        if n.type == "GROUP":
            yield from noeuds(n.node_tree, vus)


def matiere(m):
    """(raisons, netteté en pixels par mètre d'UV, genre)"""
    if m.name in MATIERES:
        return MATIERES[m.name]
    R, cartes, px = [], {}, None
    s = m.get("tn_semantic", "")
    genre = "scan" if "Scan_" in s else "verre" if "Glass" in s or s in ("TN_Water", "TN_Water_Soap", "TN_The", "TN_Huile") else "trace" if "trace" in s.lower() or not s else "mur" if m.name.endswith("_Grand") else "normal"
    for nt, n in noeuds(m.node_tree):
        if n.type in CALCULES:
            R.append(f"nœud calculé : {n.type}")
        if n.type == "TEX_IMAGE":
            if n.image is None:
                R.append("image introuvable : nœud vide")
                continue
            c = n.label
            if c:
                cartes.setdefault(c, n)
                R += image(n.image, c)
                if c == "Normal" and not any(l.to_node.type in ("NORMAL_MAP", "MIX", "GROUP") for l in n.outputs[0].links):
                    R.append("normal map hors de son nœud")
                if not any(o.is_linked for o in n.outputs):
                    R.append(f"carte non branchée : {c}")
                if c == "Couleur" and px is None and n.inputs[0].is_linked:
                    q = n.inputs[0].links[0].from_node
                    if q.type == "MAPPING":
                        px = n.image.size[0] * abs(q.inputs["Scale"].default_value[0])
    if s not in ("TN_Water", "TN_Water_Soap", "TN_The", "TN_Huile"):                       # l'usure est à part : réglage de l'objet, lu dans le fichier commun
        G = {n.node_tree.name: n.node_tree for nt, n in noeuds(m.node_tree) if n.type == "GROUP" and n.node_tree}
        if "Intensite" not in G:
            R.append("usure non réglable")
        elif not G["Intensite"].library:
            R.append("usure recopiée au lieu d'être liée")
    b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if b is None:
        R.append("pas de Principled BSDF")
    else:
        if not b.inputs["Roughness"].is_linked:
            R.append("rugosité constante")
        if not b.inputs["Normal"].is_linked:
            R.append("carte non branchée : normale")
    if genre in ("normal", "scan", "mur"):
        for c in EXIGEES - set(cartes):
            R.append(f"carte manquante : {c}")
    MATIERES[m.name] = (sorted(set(R)), px, genre)
    return MATIERES[m.name]


def maillage(o, plante):
    """Raisons propres à la forme : fusion possible, doublons, faces retournées ; et (aire, aire UV) par matière."""
    me = o.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.active
    c = bm.verts.layers.int.get("tn_piece")
    rang = {v.index: (v[c] if c is not None else 0) for v in bm.verts}
    aires = collections.defaultdict(lambda: [0.0, 0.0])
    mats = [m for m in me.materials]
    genres = [matiere(m)[2] if m else "normal" for m in mats]
    for f in bm.faces:
        a = f.calc_area()
        q = [l[uv].uv for l in f.loops]
        u = 0.5 * abs(sum(q[i - 1].x * q[i].y - q[i].x * q[i - 1].y for i in range(len(q))))
        x = aires[mats[f.material_index].name]
        x[0] += a
        x[1] += u
    # doublons : même place, même morceau, même matière
    vus, dbl = set(), 0
    for v in bm.verts:
        k = (rang[v.index], v.link_faces[0].material_index if v.link_faces else -1, round(v.co.x, 5), round(v.co.y, 5), round(v.co.z, 5))
        dbl += k in vus
        vus.add(k)
    seuls = sum(1 for v in bm.verts if not v.link_faces)
    # volumes fermés retournés
    inv = 0
    libre = set(bm.faces)
    while libre:
        pile, comp = [libre.pop()], []
        while pile:
            f = pile.pop()
            comp.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g in libre:
                        libre.discard(g)
                        pile.append(g)
        if len(comp) >= 4 and all(len(e.link_faces) == 2 for f in comp for e in f.edges):
            o0 = comp[0].verts[0].co
            vol = sum((f.verts[0].co - o0).dot((f.verts[i].co - o0).cross(f.verts[i + 1].co - o0)) for f in comp for i in range(1, len(f.verts) - 1))
            if vol < -1e-9:
                inv += len(comp)
    n0 = n1 = 0
    exempt = plante or all(g == "scan" for g in genres)
    if not exempt:
        ut = bm.loops.layers.uv.get("UVTissu")                            # un tissu garde son maillage régulier même là où il est tendu : il doit plier au vent
        toile = {f for f in bm.faces if ut and any(l[ut].uv.length > 1e-6 for l in f.loops)}
        L = [f for f in bm.faces if genres[f.material_index] == "normal" and f not in toile]
        n0 = sum(len(f.verts) - 2 for f in L)
        reste = [f for f in bm.faces if genres[f.material_index] != "normal" or f in toile]
        bmesh.ops.delete(bm, geom=reste, context="FACES")
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.3), use_dissolve_boundaries=False, verts=bm.verts[:], edges=bm.edges[:], delimit={"MATERIAL", "UV"})
        n1 = sum(len(f.verts) - 2 for f in bm.faces)
    bm.free()
    return aires, dbl, seuls, inv, n0, n1


TISSU_MAX = (600, 165, 40)                                                # triangles de tissu par niveau ; au LOD2, deux triangles par morceau au moins
TISSU_ACCORD = ((("LIFE_WashBasin",), (6300, 1800, 120)),                 # accord de l'utilisateur, 30 décembre 2026
                (("AWN_", "SHOP_Cart_", "STREET_Kiosk_IceCream", "DET_Awning_ShopFabric"), (1300, 165, 40)))
PLI_PROFOND = 90                                                          # mm : un vrai pli a une profondeur, la toile plate de la liste n'en avait pas


def tissu(nom, objs):
    """Tissus simulés : nombre de triangles par niveau, couleurs du vent, place dans la carte d'épaisseur. (raisons, vrai si la pièce en a)"""
    R, oui = [], False
    limite = next((m for noms, m in TISSU_ACCORD if nom.startswith(noms)), TISSU_MAX)
    for lod in range(3):
        o = objs.get(nom if lod == 0 else f"{nom}.LOD{lod}")
        L = [x for x in ([o] + list(o.children_recursive) if o else []) if x.type == "MESH" and x.data and ".UCX" not in x.name and (".LOD" in x.name) == (lod > 0)]
        n, haut, bas = 0, 0.0, 1.0
        for x in L:
            u, v = x.data.uv_layers.get("UVTissu"), x.data.color_attributes.get("Vent")
            if u is None:
                continue
            if v is None:
                R.append(f"couleurs du vent absentes : {x.name}")
                continue
            for p in x.data.polygons:
                if any(u.data[i].uv.length > 1e-6 for i in p.loop_indices):
                    n += len(p.vertices) - 2
                    c = [v.data[i].color[0] for i in p.vertices]
                    haut, bas = max(haut, *c), min(bas, *c)
        if n:
            oui = True
            if n > limite[lod]:
                R.append(f"trop de tissu au LOD{lod} : {n}/{limite[lod]}")
            if bas > 0.02 or haut < 0.2 and lod == 0:
                R.append(f"vent : accroche {bas:.2f}, bord libre {haut:.2f} au LOD{lod}")
    return R, oui


def piece(e, b, objs):
    R = []
    nom = e["name"]
    plante = nom.startswith("PLANT_")
    o = objs[nom]
    L = [x for x in [o] + list(o.children_recursive) if x.type == "MESH" and x.data and ".UCX" not in x.name and ".LOD" not in x.name]
    aires = collections.defaultdict(lambda: [0.0, 0.0])
    dbl = seuls = inv = n0 = n1 = 0
    for x in L:
        if not x.data.polygons:
            continue
        k = [x.get(q) for q in ("degradation", "salete")]
        if any(q is None or not 0 <= q <= 1 for q in k):
            R.append(f"réglage de dégradation ou de saleté absent : {x.name}")
        elif x is not o and not (x.animation_data and len(x.animation_data.drivers) >= 2):
            R.append(f"usure qui ne suit pas la pièce : {x.name}")
        if not x.data.uv_layers.active:
            R.append(f"UV absentes : {x.name}")
            continue
        if x.modifiers:
            bad = [m.type for m in x.modifiers if m.type in ("SUBSURF", "MULTIRES", "DISPLACE")]
            if bad:
                R.append(f"subdivision ou déplacement : {bad[0]}")
        for m in x.data.materials:
            if m:
                R += matiere(m)[0]
        a, d, s, i, p, q = maillage(x, plante)
        for k, v in a.items():
            aires[k][0] += v[0]
            aires[k][1] += v[1]
        dbl, seuls, inv, n0, n1 = dbl + d, seuls + s, inv + i, n0 + p, n1 + q
    if dbl or seuls:
        R.append(f"points en double ou perdus : {dbl + seuls}")
    if inv:
        R.append(f"faces inversées : {inv}")
    if n0 and n1 < n0 * 0.9 and n0 - n1 > 4 and not nom.startswith(DECOUPES):                # quatre triangles : le bord ébréché d’une plaque, pas une coupe inutile
        R.append(f"fusion possible : {n0} -> {n1}")
    net = []
    for k, (a, u) in aires.items():
        r, px, g = matiere(bpy.data.materials[k])
        if g in ("verre", "trace") or a < 1e-6 or px is None or k.startswith("M_Leaf_Core"):      # le cœur d'un feuillage reste caché
            continue
        d = px * math.sqrt(u / a)
        net.append((a, d))
        if g == "scan":
            if d < 410:
                R.append(f"netteté trop faible : {k} {d:.0f} px/m")
        elif d < 410 or abs(math.sqrt(u / a) - 1) > 0.2 and a > 0.02 and d < 410:
            R.append(f"netteté trop faible : {k} {d:.0f} px/m")
    t, bud = b["tris"]["LOD0"], b["budget"]
    if t > bud * 1.001:
        R.append(f"budget dépassé : {t}/{bud}")
    r, nappe = tissu(nom, objs)
    R += r
    E = [(abs(x - y) * 1000, abs(x - y) / max(y, 0.05)) for x, y in zip(b["dims"], b["attendu"])]
    if nappe and E[1][0] <= PLI_PROFOND and all(m <= 4 or r <= 0.02 for m, r in (E[0], E[2])):
        pass
    elif b["ecart_rel"] > 0.02 and b["ecart_mm"] > 4:
        R.append(f"dimensions : écart {b['ecart_mm']} mm, {b['ecart_rel']:.0%}")
    n = round(sum(a * d for a, d in net) / max(1e-9, sum(a for a, _ in net))) if net else 0
    return dict(nom=nom, refus=sorted(set(R)), tris=t, budget=bud, matieres=len(aires), nettete=n)


def fichier(p):
    t0 = time.time()
    j = json.load(open(p[:-6] + ".json", encoding="utf-8"))
    bpy.ops.wm.open_mainfile(filepath=p)
    IMAGES.clear()
    MATIERES.clear()
    objs = {o.name: o for o in bpy.data.objects}
    S = [piece(e, j["bilan"][e["name"]], objs) for e in j["pieces"] if e["name"] in j["bilan"]]
    json.dump(dict(pieces=S), open(p[:-6] + ".controle.json", "w", encoding="utf-8"), ensure_ascii=False, indent=0)
    c = collections.Counter(r.split(" :")[0] for x in S for r in x["refus"])
    print("CONTROLE", os.path.basename(p), len(S), "pièces", sum(1 for x in S if not x["refus"]), "reçues", dict(c), round(time.time() - t0), "s", flush=True)
    for x in S:
        if x["refus"]:
            print("REFUS", x["nom"], " / ".join(x["refus"])[:260])


if __name__ == "__main__":
    for a in sys.argv[sys.argv.index("--") + 1:]:
        fichier(a if a.endswith(".blend") else os.path.join(RACINE, "Pieces", a + ".blend"))
