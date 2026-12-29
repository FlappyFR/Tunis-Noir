"""Préparation aux DÉFORMATIONS et RUPTURES dans le moteur (rien n'est déformé ici).

Appliqué automatiquement à chaque maillage d'asset (core.MB.to_mesh), sans créer d'états :

1. Densification (LOD0 / LOD1) : les pièces SOUPLES (métal, alu, PVC, plastique, bois) reçoivent
   des boucles d'arêtes régulières (10 cm au LOD0, 20 cm au LOD1 ; bois 15 / 30 cm) pour pouvoir
   plier, se tordre, se cabosser ; et des boucles SUPPLÉMENTAIRES de part et d'autre de chaque
   point de fixation (soudure, scellement, contact entre deux pièces) : c'est là que le métal
   plie et casse en premier.
2. Chanfreins (LOD0) : toutes les arêtes vives (> 50°) sont cassées, largeur selon le matériau
   (enduit 12 mm, pierre 8 mm, bois 3 mm, métal 1.5 mm...). Les faces de chanfrein sont
   marquées pour l'ombrage pondéré (finalize).
3. Données par sommet (écrites à l'export, voir finalize) :
     couleur de sommet A  = SOUPLESSE 0-1 (0 = rigide : maçonnerie, verre ; 1 = tôle, barreau fin)
                            atténuée près des points d'ancrage (sol, gonds, scellements) ;
     UV3 (« UVDeform ») U = numéro de PIÈCE détachable (composante connexe du maillage :
                            un barreau, une lame, un poteau...) ;
                        V = zone de RUPTURE 0-1 (1 au contact d'une autre pièce : soudure,
                            vis, scellement ; c'est là que la pièce se détache).
   Le manifeste (meta « deform ») liste les pièces (matériau, comportement, masse) et les
   liaisons (pièces reliées, position, type, force de rupture indicative en newtons).
"""
import math

import bmesh
from mathutils import Vector

from .palette import MATIERES, PHYS_PAR_JEU

# matériau -> (souplesse, masse volumique kg/m3, comportement, largeur de chanfrein m, pas de densification m)
PHYS = {
    "TN_Metal_Dark":      (1.00, 7850, "bend", 0.0015, 0.10),
    "TN_Metal_Painted":   (1.00, 7850, "bend", 0.0015, 0.10),
    "TN_Metal_Galva":     (1.00, 7850, "bend", 0.0015, 0.10),
    "TN_Fence_Mesh":      (1.00, 7850, "bend", 0.0, 0.25),     # nappe de maille : se plie, se déchire
    "TN_Fence_Welded":    (1.00, 7850, "bend", 0.0, 0.25),
    "TN_Alu_Frame":       (0.90, 2700, "bend", 0.0010, 0.30),
    "TN_Alu_Dark":        (0.90, 2700, "bend", 0.0010, 0.30),
    "TN_Shutter_PVC":     (0.75, 1400, "bend_break", 0.0015, 0.20),
    "TN_Plastic_White":   (0.70, 1300, "bend_break", 0.0015, 0.20),
    "TN_Plastic_Black":   (0.70, 1300, "bend_break", 0.0010, 0.30),
    "TN_Tank_Plastic":    (0.60, 950, "bend_break", 0.0030, 0.15),
    "TN_Sign":            (0.70, 1300, "bend_break", 0.0015, 0.10),
    "TN_Wood":            (0.35, 650, "splinter", 0.0030, 0.25),
    "TN_Wood_Dark":       (0.35, 700, "splinter", 0.0030, 0.25),
    "TN_Shutter_Wood":    (0.35, 600, "splinter", 0.0025, 0.25),
    "TN_Door_Paint":      (0.35, 650, "splinter", 0.0030, 0.25),
    "TN_Solar_Panel":     (0.10, 2500, "shatter", 0.0020, 0.0),
    "TN_Glass":           (0.00, 2500, "shatter", 0.0, 0.0),
    "TN_Glass_Frosted":   (0.00, 2500, "shatter", 0.0, 0.0),
    "TN_Glass_Edge":      (0.00, 2500, "shatter", 0.0, 0.0),
    "TN_Light_Emissive":  (0.00, 1200, "shatter", 0.0, 0.0),
    "TN_Interior":        (0.00, 0, "none", 0.0, 0.0),
    "TN_WallPaint":       (0.00, 1800, "crumble", 0.012, 0.0),
    "TN_WallPaint_Accent": (0.00, 1800, "crumble", 0.012, 0.0),
    "TN_Plaster_Trim":    (0.00, 1800, "crumble", 0.010, 0.0),
    "TN_Plaster_Patch":   (0.00, 1800, "crumble", 0.010, 0.0),
    "TN_Concrete":        (0.00, 2400, "crumble", 0.010, 0.0),
    "TN_Brick":           (0.00, 1900, "crumble", 0.006, 0.0),
    "TN_Stone":           (0.00, 2500, "crumble", 0.008, 0.0),
    "TN_Tile_Deco":       (0.00, 2300, "crumble", 0.002, 0.0),
    "TN_Tile_Floor":      (0.00, 2300, "crumble", 0.002, 0.0),
    "TN_Tile_Roof_Green": (0.00, 2000, "crumble", 0.003, 0.0),
    "TN_Roof_Membrane":   (0.00, 1100, "crumble", 0.002, 0.0),
}
DEFAULT = (0.0, 2000, "crumble", 0.004, 0.0)
# matières ajoutées (palette.py) : valeurs déduites du jeu de textures
_TYPES = {"bend": (1.00, 7850, "bend", 0.0015, 0.15), "alu": (0.90, 2700, "bend", 0.0010, 0.30),
          "bend_break": (0.70, 1300, "bend_break", 0.0015, 0.25), "splinter": (0.35, 650, "splinter", 0.0030, 0.35),
          "cloth": (1.00, 300, "cloth", 0.0, 0.30), "plant": (0.60, 400, "plant", 0.0, 0.0)}
for _k, _v in MATIERES.items():
    if _k in PHYS or not _v["jeu"]:
        continue
    _t = next((t for t, pre in PHYS_PAR_JEU.items() if _v["jeu"].startswith(pre)), None)
    if _t:
        PHYS[_k] = _TYPES["alu" if _v["jeu"].startswith("Aluminium") else _t]
for _k in ("TN_Metal_Dark", "TN_Metal_Painted", "TN_Metal_Galva"):
    PHYS[_k] = PHYS[_k][:4] + (0.15,)
for _k in ("TN_Wood", "TN_Wood_Dark", "TN_Shutter_Wood", "TN_Door_Paint"):
    PHYS[_k] = PHYS[_k][:4] + (0.35,)
PHYS["TN_Shutter_PVC"] = (0.75, 1400, "bend_break", 0.0, 0.25)
for _k in ("TN_Shutter_Steel", "TN_Shutter_Steel_Blue", "TN_Shutter_Steel_White", "TN_Shutter_Rusty", "TN_Shutter_Alu"):
    PHYS[_k] = (1.00, 7850, "bend", 0.0, 0.15)
# force de rupture indicative d'une liaison, N par cm² de contact, selon le comportement le plus faible
JOINT = {"bend": ("weld", 900.0), "bend_break": ("screw", 250.0), "splinter": ("nail", 150.0),
         "shatter": ("glued", 60.0), "cloth": ("sewn", 40.0), "plant": ("stem", 40.0), "crumble": ("mortar", 120.0), "none": ("none", 0.0)}
BEVEL_ANGLE = math.radians(50)
SOFT_MIN = 0.2              # en dessous : pas de densification
JOINT_PAD = 0.015           # boucles de part et d'autre d'un point de fixation
BREAK_RADIUS = 0.05         # zone de rupture autour d'un contact
MAX_PLANES = 60             # par axe et par pièce
MAX_JOINTS = 12             # liaisons renforcées par pièce
THIN_NO_BEVEL = 0.045       # pas de chanfrein sur les faces de moins de 4.5 cm (la normal map suffit)
BARRE = 0.06                # pièce plus fine que 6 cm sur deux axes = barre : boucles tous les 35 cm
BARRE_PAS = 0.35


def phys(mat):
    return PHYS.get(mat, DEFAULT)


# --------------------------------------------------------------------------- #
# Composantes connexes
# --------------------------------------------------------------------------- #
def components(bm):
    """Liste de listes de faces (pièces connexes)."""
    seen, out = set(), []
    for f0 in bm.faces:
        if f0.index in seen:
            continue
        stack, comp = [f0], []
        seen.add(f0.index)
        while stack:
            f = stack.pop()
            comp.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen:
                        seen.add(g.index)
                        stack.append(g)
        out.append(comp)
    return out


def _bbox(faces):
    vs = {v for f in faces for v in f.verts}
    lo = Vector((min(v.co.x for v in vs), min(v.co.y for v in vs), min(v.co.z for v in vs)))
    hi = Vector((max(v.co.x for v in vs), max(v.co.y for v in vs), max(v.co.z for v in vs)))
    return lo, hi, vs


def _main_mat(faces, mats):
    area = {}
    for f in faces:
        m = mats[f.material_index] if f.material_index < len(mats) else ""
        area[m] = area.get(m, 0.0) + f.calc_area()
    return max(area, key=area.get) if area else ""


def _analyse(bm, mats):
    bm.faces.index_update()
    comps = []
    for faces in components(bm):
        lo, hi, vs = _bbox(faces)
        m = _main_mat(faces, mats)
        comps.append(dict(faces=faces, verts=vs, lo=lo, hi=hi, mat=m, phys=phys(m)))
    return comps


def _contacts(comps, pad=0.001):
    """Paires de pièces dont les boîtes se touchent ; renvoie (i, j, lo, hi) de la zone de contact."""
    out = []
    order = sorted(range(len(comps)), key=lambda i: comps[i]["lo"].x)
    for a_i, i in enumerate(order):
        A = comps[i]
        for j in order[a_i + 1:]:
            B = comps[j]
            if B["lo"].x > A["hi"].x + pad:
                break
            lo = Vector([max(A["lo"][k], B["lo"][k]) - pad for k in range(3)])
            hi = Vector([min(A["hi"][k], B["hi"][k]) + pad for k in range(3)])
            if all(lo[k] <= hi[k] for k in range(3)):
                out.append((i, j, lo, hi))
    return out


# --------------------------------------------------------------------------- #
# 1. Densification
# --------------------------------------------------------------------------- #
def _cut(bm, seed, axis, value):
    """Coupe la pièce contenant le sommet seed par le plan axis = value."""
    comp, stack = {seed}, [seed]
    while stack:
        v = stack.pop()
        for e in v.link_edges:
            w = e.other_vert(v)
            if w not in comp:
                comp.add(w)
                stack.append(w)
    edges = {e for v in comp for e in v.link_edges}
    faces = {f for v in comp for f in v.link_faces}
    co = Vector((0.0, 0.0, 0.0))
    co[axis] = value
    no = Vector((0.0, 0.0, 0.0))
    no[axis] = 1.0
    bmesh.ops.bisect_plane(bm, geom=list(comp) + list(edges) + list(faces), dist=1e-5, plane_co=co, plane_no=no)


def densify(bm, mats, lod):
    if lod > 1 or not bm.faces:
        return
    comps = _analyse(bm, mats)
    contacts = _contacts(comps)
    extra = {i: [] for i in range(len(comps))}
    for i, j, lo, hi in contacts:
        for k, o in ((i, j), (j, i)):
            c = comps[k]
            ext = c["hi"] - c["lo"]
            ax = max(range(3), key=lambda a: ext[a])
            if sorted(ext)[1] < BARRE:                 # barre fine : elle plie partout, pas de boucles en plus
                continue
            # liaison STRUCTURELLE seulement : l'autre pièce porte (>= 15 cm) ; clous, vis, rosaces : non
            if ext[ax] < 0.2 or max(comps[o]["hi"] - comps[o]["lo"]) < 0.15:
                continue
            extra[k] += [(ax, lo[ax] - JOINT_PAD), (ax, hi[ax] + JOINT_PAD)]
    for idx, c in enumerate(comps):
        soft, _, _, _, step = c["phys"]
        if soft < SOFT_MIN or step <= 0:
            continue
        step *= (1 if lod == 0 else 2)
        ext = c["hi"] - c["lo"]
        if sorted(ext)[1] < BARRE:
            step = max(step, BARRE_PAS)
        if max(ext) > 2.0:                          # grandes tôles (rideaux, portes de garage)
            step *= 1.5
        seed = next(iter(c["verts"]))
        planes = []
        for ax in range(3):
            if ext[ax] < 2 * step:
                continue
            coords = sorted({round(v.co[ax], 4) for v in c["verts"]})
            for a, b in zip(coords, coords[1:]):
                gap = b - a
                if gap > 1.3 * step:
                    n = min(MAX_PLANES, int(gap / step))
                    planes += [(ax, a + gap * t / (n + 1)) for t in range(1, n + 1)]
        if lod == 0:
            for ax, val in extra[idx][:2 * MAX_JOINTS]:
                if c["lo"][ax] + 0.005 < val < c["hi"][ax] - 0.005 and \
                        all(abs(val - v2) > step / 4 for a2, v2 in planes if a2 == ax):
                    planes.append((ax, val))
        for ax, val in planes:
            if not seed.is_valid:
                break
            _cut(bm, seed, ax, val)


# --------------------------------------------------------------------------- #
# 2. Chanfreins
# --------------------------------------------------------------------------- #
BEV_LAYER = "tn_bev"


def bevel(bm, mats):
    lay = bm.faces.layers.int.get(BEV_LAYER) or bm.faces.layers.int.new(BEV_LAYER)
    groups = {}
    for e in bm.edges:
        if len(e.link_faces) != 2:
            continue
        if e.calc_face_angle(0.0) < BEVEL_ANGLE:
            continue
        w = min(phys(mats[f.material_index] if f.material_index < len(mats) else "")[3] for f in e.link_faces)
        if w <= 0:
            continue
        shortest = min(min(ed.calc_length() for ed in f.edges) for f in e.link_faces)
        if shortest < THIN_NO_BEVEL:               # barreau, fil, lame fine : chanfrein invisible, coûteux
            continue
        w = min(w, shortest * 0.3)
        groups.setdefault(round(w, 4), []).append(e)
    for w, edges in sorted(groups.items(), reverse=True):
        edges = [e for e in edges if e.is_valid]
        if not edges:
            continue
        verts = []
        try:
            res = bmesh.ops.bevel(bm, geom=edges + verts, offset=w, offset_type="OFFSET", segments=1,
                                  profile=0.5, affect="EDGES", clamp_overlap=True)
        except (TypeError, ValueError, RuntimeError):
            continue
        for f in res.get("faces", []):
            f[lay] = 1


# --------------------------------------------------------------------------- #
# 3. Données par sommet
# --------------------------------------------------------------------------- #
def _smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def _dist_box(p, lo, hi):
    d = Vector([max(lo[k] - p[k], 0.0, p[k] - hi[k]) for k in range(3)])
    return d.length


def tag(bm, mats):
    """Écrit tn_soft / tn_piece / tn_break (sommets) ; renvoie le résumé pour le manifeste."""
    if not bm.faces:
        return None
    # calques créés AVANT de garder des références aux sommets (un nouveau calque les invalide)
    ls = bm.verts.layers.float.get("tn_soft") or bm.verts.layers.float.new("tn_soft")
    lp = bm.verts.layers.float.get("tn_piece") or bm.verts.layers.float.new("tn_piece")
    lb = bm.verts.layers.float.get("tn_break") or bm.verts.layers.float.new("tn_break")
    comps = _analyse(bm, mats)
    contacts = _contacts(comps)
    by_comp = {i: [] for i in range(len(comps))}
    for i, j, lo, hi in contacts:
        by_comp[i].append((lo, hi))
        by_comp[j].append((lo, hi))
    pieces = []
    for i, c in enumerate(comps):
        soft, dens, beh, _, _ = c["phys"]
        ext = c["hi"] - c["lo"]
        thin = sorted(ext)[0]
        k_thin = max(0.15, min(1.0, 1.2 - thin / 0.1))
        s = soft * k_thin
        for v in c["verts"]:
            v[lp] = float(i)
            v[ls] = s
            b = 0.0
            for lo, hi in by_comp[i]:
                b = max(b, 1.0 - _smooth(_dist_box(v.co, lo, hi) / BREAK_RADIUS))
            v[lb] = b
        vol = sum(f.calc_area() for f in c["faces"]) * 0.5 * min(thin, 0.02) if beh in ("bend", "bend_break") \
            else ext.x * ext.y * ext.z * 0.6
        pieces.append(dict(id=i, material=c["mat"], behaviour=beh, softness=round(s, 2),
                           mass_kg=round(vol * dens, 2),
                           bounds=[[round(x, 3) for x in c["lo"]], [round(x, 3) for x in c["hi"]]]))
    joints = []
    for i, j, lo, hi in contacts:
        bi, bj = comps[i]["phys"][2], comps[j]["phys"][2]
        weak = min((bi, bj), key=lambda b: JOINT[b][1] if JOINT[b][1] else 1e9)
        kind, npc = JOINT[weak]
        ext = hi - lo
        area_cm2 = max(1.0, sorted(ext)[1] * sorted(ext)[2] * 1e4)
        joints.append(dict(a=i, b=j, pos=[round((lo[k] + hi[k]) / 2, 3) for k in range(3)], type=kind,
                           break_force_N=round(min(npc * area_cm2, 50000.0))))
    return dict(pieces=pieces, joints=joints)


def anchor(me, pts=(), plane_z=None, radius=0.3):
    """Atténue la souplesse près des points d'ancrage (sol si plane_z, gonds/scellements pts) et y met
    une zone de rupture (là où la pièce s'arrache)."""
    if "tn_soft" not in me.attributes:
        return
    soft = me.attributes["tn_soft"].data
    brk = me.attributes["tn_break"].data
    for v, s, b in zip(me.vertices, soft, brk):
        d = 1e9
        if plane_z is not None:
            d = min(d, abs(v.co.z - plane_z))
        for p in pts:
            d = min(d, (v.co - Vector(p)).length)
        if d >= radius:
            continue
        s.value *= 0.2 + 0.8 * _smooth(d / radius)
        b.value = max(b.value, 1.0 - _smooth(d / BREAK_RADIUS))


# --------------------------------------------------------------------------- #
# 4. Finition (après UV2) : UV3 de déformation + normales pondérées
# --------------------------------------------------------------------------- #
UV_DEFORM = "UVDeform"


def finalize(me):
    if not me.polygons:
        return
    if "tn_piece" in me.attributes and UV_DEFORM not in me.uv_layers:
        piece = [d.value for d in me.attributes["tn_piece"].data]
        brk = [d.value for d in me.attributes["tn_break"].data]
        uvl = me.uv_layers.new(name=UV_DEFORM)
        if uvl is not None:
            for li, lp in enumerate(me.loops):
                uvl.data[li].uv = (piece[lp.vertex_index], brk[lp.vertex_index])
    for n in ("tn_piece", "tn_break", "tn_soft"):
        a = me.attributes.get(n)
        if a is not None:
            me.attributes.remove(a)
    weighted_normals(me)


def weighted_normals(me):
    """Normales pondérées par l'aire : grandes faces planes, chanfreins arrondis (effet « bevel +
    weighted normal » des jeux). Lissage seulement entre faces lisses, ou avec une face de chanfrein,
    ou entre faces quasi coplanaires."""
    bev = me.attributes.get(BEV_LAYER)
    bevf = [d.value for d in bev.data] if bev is not None else [0] * len(me.polygons)
    smooth = [p.use_smooth for p in me.polygons]
    fn = [p.normal.copy() for p in me.polygons]
    fa = [p.area for p in me.polygons]
    vfaces = [[] for _ in me.vertices]
    for p in me.polygons:
        for vi in p.vertices:
            vfaces[vi].append(p.index)
    cos_flat, cos_bev, cos_smooth = math.cos(math.radians(15)), math.cos(math.radians(60)), math.cos(math.radians(70))
    normals = [None] * len(me.loops)
    for p in me.polygons:
        n0 = fn[p.index]
        for li in p.loop_indices:
            vi = me.loops[li].vertex_index
            acc = Vector((0.0, 0.0, 0.0))
            for q in vfaces[vi]:
                c = n0.dot(fn[q])
                ok = q == p.index or c > cos_flat or \
                    ((bevf[p.index] or bevf[q]) and c > cos_bev) or \
                    (smooth[p.index] and smooth[q] and c > cos_smooth)
                if ok:
                    acc += fn[q] * max(fa[q], 1e-8)
            normals[li] = (acc.normalized() if acc.length > 1e-12 else n0)[:]
    for p in me.polygons:
        p.use_smooth = True
    me.normals_split_custom_set(normals)
    if bev is not None:
        me.attributes.remove(bev)
