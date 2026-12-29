"""Ensembles articulés : un asset fait de PIÈCES séparées, chacune avec son pivot réel.

Une pièce est modélisée dans le repère de l'asset (pivot de l'asset = bas-gauche de l'ouverture,
face extérieure), puis ramenée dans le repère de SON pivot (gond, axe de coulisse, coin de vitre).

Deux versions sortent du même modèle :
  <NOM>   UNE seule pièce par modèle : parties mobiles séparées et hiérarchisées. Ouvert, fermé, entrouvert,
          cassé : c'est le moteur qui bouge les parties (tn_motion) ou joue les shape keys (etats.py).

Dans Blender, l'ensemble est une COLLECTION (marquée comme asset) : racine (Empty)
+ objets-pièces parentés ; LOD et collisions des pièces sont rangés dans la collection masquée.
Dans le FBX :
  <NOM>                    racine
    <NOM>_<Pièce>          pivot (Empty, propriétés tn_part / tn_motion)
      <NOM>_<Pièce>_LOD0/1/2
      UCX_<NOM>_<Pièce>_NN collision convexe de la pièce (suit son mouvement)
      <NOM>_<Pièce_enfant>  ...
"""
import json
import math

import bpy
from mathutils import Euler, Matrix, Vector

from .core import MB, SLOTS, transformed
from . import glazing, weathering


class Assembly:
    def __init__(self):
        self.parts = []

    def part(self, name, pivot=(0.0, 0.0, 0.0), parent=None, motion=None, collision="bbox"):
        """Nouvelle pièce ; renvoie son MB (coordonnées dans le repère de l'ASSET)."""
        mb = MB()
        self.parts.append(dict(name=name, mb=mb, pivot=Vector(pivot), parent=parent,
                               motion=motion, collision=collision, glass=None, shared=None, rot_z=0.0))
        return mb

    def shared(self, name, src, build, pivot, parent=None, rot_z=0.0, collision=None):
        """Pièce RÉUTILISÉE : le maillage de l'asset src (ex. DOOR_Hinge_Butt_H100), posé sur pivot
        et tourné de rot_z degrés. build(mb) reconstruit sa géométrie dans son propre repère
        (pour la version _Static fusionnée)."""
        self.parts.append(dict(name=name, mb=None, pivot=Vector(pivot), parent=parent, motion=None,
                               collision=collision, glass=None, shared=(src, build), rot_z=rot_z))

    def glass(self, name, x0, z0, w, h, y, parent):
        """Vitre de w x h (arrondis au cm) : pivot au coin bas-gauche, milieu de l'épaisseur."""
        w, h = round(w, 2), round(h, 2)
        self.parts.append(dict(name=name, mb=None, pivot=Vector((x0, y, z0)), parent=parent,
                               motion=None, collision="bbox", glass=(w, h), shared=None, rot_z=0.0, carreaux=(1, 1)))
        return w, h

    def glass_sizes(self):
        return sorted({p["glass"] for p in self.parts if p["glass"]})

    def has_glass(self):
        return any(p["glass"] for p in self.parts)

    def hinge_anchors(self, poses=None, force=2000.0):
        """Points d'ancrage « hinge » de chaque pièce qui pivote : sur les vrais gonds/paumelles
        (pièces Hinge_* posées sur l'axe) s'il y en a, sinon 2 (ou 3 si > 1.4 m) nœuds répartis sur
        l'axe. Positions dans le repère de l'asset, pose de l'état appliquée. Props : pièce,
        axe, limites, pièce parente (où le gond est fixé), force d'arrachement indicative (N)."""
        poses = poses or {}
        out = []
        for p in self.parts:
            mo = p["motion"]
            if not mo or mo.get("type") != "hinge" or mo.get("coupled") or p["mb"] is None:
                continue
            if p["name"].startswith(("Handle", "Louvre", "Arms")) or p["mb"].is_empty():
                continue
            ax = "XYZ".index(mo["axis"])
            piv = p["pivot"]
            lo, hi = p["mb"].bounds()
            pts = []
            for q in self.parts:
                if not (q["shared"] and q["name"].startswith("Hinge")):
                    continue
                hp = q["pivot"]
                if all(abs(hp[k] - piv[k]) < 0.05 for k in range(3) if k != ax) and \
                        lo[ax] - 0.05 <= hp[ax] <= hi[ax] + 0.05:
                    g = MB()
                    q["shared"][1](g)
                    (_, _, a), (_, _, b) = g.bounds()
                    c = Vector(hp)
                    c[ax] += (a + b) / 2 if ax == 2 else 0.0
                    pts.append(c)
            if not pts:
                L = hi[ax] - lo[ax]
                e = min(0.18, 0.15 * L)
                ts = [lo[ax] + e, hi[ax] - e] + ([(lo[ax] + hi[ax]) / 2] if L > 1.4 else [])
                for t in sorted(ts):
                    c = Vector(piv)
                    c[ax] = t
                    pts.append(c)
            M = Matrix.Identity(4)
            for q in self._chain(p):
                if q["name"] in poses:
                    M = M @ poses[q["name"]]
            for i, c in enumerate(sorted(pts, key=lambda v: v[ax]), start=1):
                # nom court : Blender tronque les noms d'objets à 63 octets (« <asset>.ANC.<nom> »)
                short = p["name"].replace("Leaf_", "L").replace("Leaf", "L").replace("Wicket", "W") \
                    .replace("Panel_", "P").replace("_", "")
                out.append(dict(name=f"H{short}{i}", type="hinge", pos=tuple(M @ c),
                                props=dict(part=p["name"], axis=mo["axis"], min=mo["min"], max=mo["max"],
                                           fixed_to=p["parent"] or "Frame", break_force_N=force)))
        return out

    def _chain(self, p):
        """Ancêtres de la pièce p, du plus haut à p lui-même."""
        by = {q["name"]: q for q in self.parts}
        out = [p]
        while out[0]["parent"]:
            out.insert(0, by[out[0]["parent"]])
        return out

    def static_mb(self, state="Intact", poses=None, drop=()):
        """Toutes les pièces fusionnées, vitres intactes (state=None : sans vitre).
        poses : {pièce: Matrix dans le repère de l'asset}, appliquée à la pièce et à ses enfants
                (ex. vantail affaissé) ;
        drop : pièces retirées avec leurs enfants (ex. poignée arrachée).
        Sert aux assets SANS vitre et aux fenêtres incrustées (édicules de toit) ; les fenêtres,
        portes et vitrines utilisent static_assembly (vitres séparées, cassables)."""
        poses = poses or {}
        items = []
        for p in self.parts:
            chain = self._chain(p)
            if any(q["name"] in drop for q in chain):
                continue
            M = Matrix.Identity(4)
            for q in chain:
                if q["name"] in poses:
                    M = M @ poses[q["name"]]
            if p["glass"]:
                if state is None:
                    continue
                g = MB()
                glazing.pane(g, *p["glass"], "Intact")
                items.append((g, M @ Matrix.Translation(p["pivot"])))
            elif p["shared"]:
                g = MB()
                p["shared"][1](g)
                items.append((g, M @ Matrix.Translation(p["pivot"]) @ Matrix.Rotation(math.radians(p["rot_z"]), 4, "Z")))
            else:
                items.append((p["mb"], M))
        return transformed(items)


# --------------------------------------------------------------------------- #
def add_assembly(kit, family, variant, asm, tags=(), meta=None, anchors=(), subdir="Frames",
                 suffix="", kind="interactive"):
    """Crée l'ensemble dans Blender et l'entrée du manifeste : racine + une partie par élément mobile."""
    from .kit import FAMILIES, CODES, opening_token, _tri_count, _bbox_mb, split_convex, hinge_force
    from . import deform
    cat, prefix = FAMILIES[family]
    if kind == "interactive":
        anchors = list(anchors) + asm.hinge_anchors(force=hinge_force(family))
    hinge_pts = {}
    for a in anchors:
        if a["type"] == "hinge":
            hinge_pts.setdefault(a["props"]["part"], []).append(Vector(a["pos"]))
    deform_parts = {}
    variant = "_".join(opening_token(t) for t in (prefix + variant).split("_")) + suffix
    name = f"{CODES[cat]}_{variant}"
    if name in kit.objects:
        raise ValueError(f"Asset en double : {name}")
    coll = bpy.data.collections.new(name)
    kit.coll_for(cat, subdir).children.link(coll)
    root = bpy.data.objects.new(name, None)
    root.empty_display_type = "PLAIN_AXES"
    root.empty_display_size = 0.2
    coll.objects.link(root)
    by = {}
    out_parts = []
    lo, hi = Vector((1e9, 1e9, 1e9)), Vector((-1e9, -1e9, -1e9))
    mats = []
    tris = {"LOD0": 0, "LOD1": 0, "LOD2": 0}
    ucx_total = 0
    for p in asm.parts:
        pn = p["name"]
        piv = p["pivot"]
        parent = by.get(p["parent"]) if p["parent"] else None
        if p["glass"]:
            w, h = p["glass"]
            gname = "WIN_" + glazing.glass_name(w, h, "Intact")     # vitres partagées (Windows/Glass)
            src = kit.objects[gname]
            meshes = [src.data] + [bpy.data.objects[f"{gname}.LOD{i}"].data
                                   for i in (1, 2) if bpy.data.objects.get(f"{gname}.LOD{i}")]
            if p.get("carreaux", (1, 1)) != (1, 1):
                meshes[0] = glazing.carreaux(src.data, w, h, *p["carreaux"])
            local = None
            blo, bhi = Vector((0, -glazing.GLASS_T / 2, 0)), Vector((w, glazing.GLASS_T / 2, h))
            if p.get("rot"):                                 # vitre orientée (version statique posée)
                R = Euler(p["rot"]).to_matrix().to_4x4()
                cs = [R @ Vector((x, y, z)) for x in (blo.x, bhi.x) for y in (blo.y, bhi.y) for z in (blo.z, bhi.z)]
                blo = Vector([min(c[i] for c in cs) for i in range(3)])
                bhi = Vector([max(c[i] for c in cs) for i in range(3)])
            pmats = [SLOTS["TN_Glass"]]
        elif p["shared"]:
            sname = p["shared"][0]
            src = kit.objects[sname]
            meshes = [src.data] + [bpy.data.objects[f"{sname}.LOD{i}"].data
                                   for i in (1, 2) if bpy.data.objects.get(f"{sname}.LOD{i}")]
            g = MB()
            p["shared"][1](g)
            R = Matrix.Rotation(math.radians(p["rot_z"]), 4, "Z")
            pts = [R @ v.co for v in src.data.vertices] or [R @ Vector(v) for v in g.v]   # maillage final
            blo = Vector([min(q[i] for q in pts) for i in range(3)])
            bhi = Vector([max(q[i] for q in pts) for i in range(3)])
            pmats = [SLOTS[k] for k in g.mats]
        else:
            local = transformed([(p["mb"], Matrix.Translation(-piv))])
            me = local.to_mesh(f"{name}_{pn}")
            hp = [tuple(c - piv) for c in hinge_pts.get(pn, [])]
            deform.anchor(me, pts=hp)
            weathering.apply(me, [], False)
            if local.deform_info:
                deform_parts[pn] = local.deform_info
            meshes = [me]
            for lod in (1, 2):
                m = local.replay(lod=lod)
                if m.is_empty():
                    break
                lme = m.to_mesh(f"{name}_{pn}_LOD{lod}")
                deform.anchor(lme, pts=hp)
                weathering.apply(lme, [], False)
                meshes.append(lme)
            if me.vertices:                                  # bornes du maillage final (chanfreins compris)
                blo = Vector([min(v.co[i] for v in me.vertices) for i in range(3)])
                bhi = Vector([max(v.co[i] for v in me.vertices) for i in range(3)])
            else:
                (a0, a1, a2), (b0, b1, b2) = local.bounds()
                blo, bhi = Vector((a0, a1, a2)), Vector((b0, b1, b2))
            pmats = [SLOTS[k] for k in local.mats]
        o = bpy.data.objects.new(f"{name}.{pn}", meshes[0])
        o.parent = parent or root
        ppiv = next(q["pivot"] for q in asm.parts if q["name"] == p["parent"]) if p["parent"] else Vector()
        o.location = piv - ppiv
        o.rotation_euler[2] = math.radians(p["rot_z"])
        if p.get("rot"):
            o.rotation_euler = p["rot"]
        o["tn_part"] = pn
        if p["shared"]:
            o["tn_shared"] = p["shared"][0]
        if p["motion"]:
            o["tn_motion"] = json.dumps(p["motion"])
        coll.objects.link(o)
        by[pn] = o
        for i, lme in enumerate(meshes[1:], start=1):
            lo_ = bpy.data.objects.new(f"{name}.{pn}.LOD{i}", lme)
            lo_.parent = o
            kit.hidden.objects.link(lo_)
        # collision de la pièce (convexe, suit le mouvement de la pièce)
        pieces = 0
        if p["collision"] == "bbox":
            tmp = MB()
            tmp.box(tuple(blo), tuple(bhi), "TN_Concrete")
            cmb = _bbox_mb(tmp)                        # boîte englobante, épaissie à 8 cm minimum
        elif callable(p["collision"]):
            cmb = MB()                                 # boîtes fournies telles quelles (déjà convexes)
            for a, b in p["collision"]():
                cmb.box(tuple(Vector(a) - piv), tuple(Vector(b) - piv), "TN_Concrete")
        else:
            cmb = None
        if cmb is not None and not cmb.is_empty():
            raw = cmb.to_mesh(f"{name}_{pn}_COL", uv=False, clean=False)
            raw.materials.clear()
            for i, pm in enumerate(split_convex(raw, f"{name}_{pn}")):
                co = bpy.data.objects.new(f"{name}.{pn}.UCX_{i:02d}", pm)
                co.parent = o
                co.display_type = "WIRE"
                kit.hidden.objects.link(co)
                pieces += 1
            bpy.data.meshes.remove(raw)
        ucx_total += pieces
        for i in range(3):
            if pn == "Interior":                            # la boîte sombre derrière l'ouverture ne compte pas dans la taille
                break
            lo[i] = min(lo[i], blo[i] + piv[i])
            hi[i] = max(hi[i], bhi[i] + piv[i])
        for m in pmats:
            if m not in mats:
                mats.append(m)
        ptri = [_tri_count(m) for m in meshes] + [None] * (3 - len(meshes))
        for i, t in enumerate(ptri):
            if t:
                tris[f"LOD{i}"] += t
        out_parts.append(dict(name=pn, parent=p["parent"], pivot=[round(c, 4) for c in piv],
                              local_pivot=[round(c, 4) for c in o.location],
                              rot_z=p["rot_z"], rot=[round(c, 6) for c in p["rot"]] if p.get("rot") else None,
                              shared=p["shared"][0] if p["shared"] else None,
                              motion=p["motion"], glass=list(p["glass"]) if p["glass"] else None,
                              triangles=ptri, collision_pieces=pieces, materials=pmats))
    # galerie
    root.location = kit.place(family, lo.x, hi.x, lo.z, hi.z)
    coll.instance_offset = root.location
    meta = dict(meta or {})
    size = [round(hi[i] - lo[i], 4) for i in range(3)]
    root["tn_category"] = cat
    root["tn_family"] = family
    root["tn_variant"] = variant
    root["tn_tags"] = ",".join(tags)
    root["tn_size"] = size
    root["tn_meta"] = json.dumps(meta, ensure_ascii=False)
    root["tn_assembly"] = coll.name
    anc_out = []
    for a in anchors:
        e = bpy.data.objects.new(f"{name}.ANC.{a['name']}", None)
        e.empty_display_type = "ARROWS"
        e.empty_display_size = 0.15
        e.parent = root
        e.location = a["pos"]
        e["tn_anchor"] = a["type"]
        for k_, v_ in a.get("props", {}).items():
            e["tn_" + k_] = v_
        coll.objects.link(e)
        anc_out.append(dict(name=a["name"], type=a["type"], pos=[round(c, 4) for c in a["pos"]],
                            rot_z=0.0, props=a.get("props", {})))
    entry = dict(
        name=name, category=cat, family=family, variant=variant, tags=list(tags), kind=kind,
        bounds_min=[round(c, 4) for c in lo], bounds_max=[round(c, 4) for c in hi], size=size,
        materials=mats, triangles=tris["LOD0"], lods=tris,
        weathering=dict(layer=weathering.LAYER, damp=False, streaks=0),
        collision=dict(type="per_part", pieces=ucx_total, triangles=None),
        parts=out_parts, anchors=anc_out, meta=meta, subdir=subdir, deform=deform_parts,
        file=f"{cat}/{subdir}/{name}.fbx",
    )
    kit.entries.append(entry)
    kit.objects[name] = root
    return root


def add_parties(kit, family, variant, S, I, nom="Infill", tags=(), meta=None, anchors=()):
    """UN modèle en deux parties : Structure (fixe) et sa partie fragile (barreaux, maille, remplage), que le
    moteur déforme ou retire seule. Sans partie fragile : maillage simple."""
    if I.is_empty():
        return kit.add(family, variant, S, tags=tags, meta=meta, anchors=anchors)
    asm = Assembly()
    asm.part("Structure")
    asm.parts[-1]["mb"] = S
    asm.part(nom, parent="Structure", collision=None)
    asm.parts[-1]["mb"] = I
    return add_assembly(kit, family, variant, asm, tags=tags, meta=meta, anchors=anchors)


def spawn(coll, src, M, name=None):
    """Instance d'un asset dans une scène de contrôle : maillage partagé, ou instance de
    collection pour un ensemble articulé."""
    if src.get("tn_assembly"):
        o = bpy.data.objects.new(name or (src.name + "_i"), None)
        o.instance_type = "COLLECTION"
        o.instance_collection = bpy.data.collections[src["tn_assembly"]]
    else:
        o = bpy.data.objects.new(name or (src.name + "_i"), src.data)
    o.matrix_world = M
    coll.objects.link(o)
    return o
