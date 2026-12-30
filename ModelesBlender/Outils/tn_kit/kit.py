"""Registre du kit : crée les objets, les ancres, les métadonnées et le manifeste."""
import bpy
import json
import os

from .core import KIT_VERSION, H, T, SEG, OPENINGS, MB, LOD_RULES, COLLISION_MIN_THICK, SLOTS
from . import weathering, deform

# Catégories PUBLIQUES (dossiers Assets/<Catégorie>/, collections Blender, code du nom)
CATEGORIES = [
    ("Walls", "WALL"),
    ("Facades", "FACADE"),
    ("Windows", "WIN"),
    ("Doors", "DOOR"),
    ("GarageDoors", "GARAGE"),
    ("Balconies", "BALC"),
    ("Railings", "RAIL"),
    ("Roofs", "ROOF"),
    ("Details", "DET"),
    ("BuildingShapes", "BLDG"),
    ("Shutters", "SHUT"),
    ("Fences", "FENCE"),
    # --- ajouts La Goulette (2.0) ---
    ("Awnings", "AWN"),
    ("Signs", "SIGN"),
    ("StreetFurniture", "STREET"),
    ("Terrace", "TERR"),
    ("Shops", "SHOP"),
    ("Items", "ITEM"),
    ("Port", "PORT"),
    ("Plants", "PLANT"),
    ("Life", "LIFE"),
    ("Worksite", "SITE"),
    ("Ruins", "RUIN"),
    ("Landmarks", "LAND"),
]
CODES = dict(CATEGORIES)

# Familles INTERNES (règles de LOD / collision, rangées de la galerie)
# famille -> (catégorie publique, préfixe ajouté à la variante)
FAMILIES = {
    "Walls": ("Walls", ""),
    "Facades": ("Facades", ""),
    "Corners": ("Facades", "Corner_"),
    "Bands": ("Facades", "Band_"),
    "Windows": ("Windows", ""),
    "Glass": ("Windows", ""),
    "Doors": ("Doors", ""),
    "Hinges": ("Doors", "Hinge_"),
    "GarageDoors": ("GarageDoors", ""),
    "Balconies": ("Balconies", ""),
    "Railings": ("Railings", ""),
    "Grilles": ("Railings", "Grille_"),
    "RoofSlabs": ("Roofs", ""),
    "Parapets": ("Roofs", "Parapet_"),
    "RoofStructures": ("Roofs", ""),
    "RoofEquipment": ("Roofs", ""),
    "Details": ("Details", ""),
    "BuildingShapes": ("BuildingShapes", ""),
    "Shutters": ("Shutters", ""),
    "Fences": ("Fences", ""),
    "BoundaryWalls": ("Fences", "Wall_"),
    "Gates": ("Fences", "Gate_"),
    "Steps": ("Doors", "Step_"),
    "Arcades": ("Facades", "Arcade_"),
    "Claddings": ("Facades", "Clad_"),
    "ShopFronts": ("GarageDoors", "Front_"),
    "RoofLife": ("Roofs", "Life_"),
    "Awnings": ("Awnings", ""),
    "Signs": ("Signs", ""),
    "StreetFurniture": ("StreetFurniture", ""),
    "Terrace": ("Terrace", ""),
    "Shops": ("Shops", ""),
    "Items": ("Items", ""),
    "Port": ("Port", ""),
    "Plants": ("Plants", ""),
    "Life": ("Life", ""),
    "Worksite": ("Worksite", ""),
    "Ruins": ("Ruins", ""),
    "Landmarks": ("Landmarks", ""),
}
# familles aux assets très grands : rangées en étagères successives vers +Y (et non empilées en Z)
LARGE_FAMILIES = {"BuildingShapes": 70.0}
ROW_SPACING = 10.0
GAP = 0.8
SHELF_WIDTH = 16.0
ROOT = "ArchiLibrary"
CONTROL = "TestBench"


def _purge_collection(coll):
    for child in list(coll.children):
        _purge_collection(child)
        bpy.data.collections.remove(child)
    for obj in list(coll.objects):
        data = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if data is not None and data.users == 0:
            if isinstance(data, bpy.types.Mesh):
                bpy.data.meshes.remove(data)


class Kit:
    def __init__(self, scene_name="Library"):
        self.scene = bpy.data.scenes.get(scene_name) or bpy.data.scenes.new(scene_name)
        self.scene.unit_settings.system = "METRIC"
        # les instances de contrôle référencent les maillages du kit : on les retire d'abord
        for cname in (CONTROL, "TN_FitTest", "Lib_Labels"):
            c = bpy.data.collections.get(cname)
            if c:
                for o in list(c.objects):
                    data = o.data
                    bpy.data.objects.remove(o, do_unlink=True)
                    if isinstance(data, bpy.types.Curve) and data.users == 0:
                        bpy.data.curves.remove(data)
        root = bpy.data.collections.get(ROOT)
        if root:
            _purge_collection(root)
        else:
            root = bpy.data.collections.new(ROOT)
        if root.name not in self.scene.collection.children:
            self.scene.collection.children.link(root)
        self.root = root
        self.colls = {}
        for i, (cat, code) in enumerate(CATEGORIES):
            c = bpy.data.collections.new(f"Lib_{cat}")
            root.children.link(c)
            self.colls[cat] = c
        # LOD1 / LOD2 / collisions : objets cachés, utilisés à l'export
        self.hidden = bpy.data.collections.new("Lib_LODs_Collision")
        root.children.link(self.hidden)
        self.hidden.hide_viewport = True
        self.hidden.hide_render = True
        self.row = {fam: i for i, fam in enumerate(FAMILIES)}
        self.cursor = {fam: (0.0, 0.0, 0.0) for fam in FAMILIES}
        self.entries = []
        self.objects = {}
        self.extra = {}   # sections supplémentaires du manifeste (ex. textures)

    def coll_for(self, cat, subdir=None):
        """Collection de la catégorie, ou de son sous-dossier (Windows/Frames, Windows/Glass...)."""
        if not subdir:
            return self.colls[cat]
        name = f"Lib_{cat}_{subdir}"
        c = bpy.data.collections.get(name)
        if c is None:
            c = bpy.data.collections.new(name)
            self.colls[cat].children.link(c)
        return c

    def place(self, family, x0, x1, z0, z1):
        """Position dans la galerie : un bloc par famille, rangé en étagères."""
        x, zl, lh = self.cursor[family]
        if family in LARGE_FAMILIES:
            # ici zl = décalage en Y de l'étagère, lh = profondeur max de l'étagère (y = z0/z1 donnés)
            if x > 0 and x + (x1 - x0) > LARGE_FAMILIES[family]:
                x, zl, lh = 0.0, zl + lh + 4.0, 0.0
            self.cursor[family] = (x + (x1 - x0) + 4.0, zl, max(lh, self._depth))
            return (x - x0, self.row[family] * ROW_SPACING + zl, -z0)
        if x > 0 and x + (x1 - x0) > SHELF_WIDTH:
            x, zl, lh = 0.0, zl + lh + 1.0, 0.0
        self.cursor[family] = (x + (x1 - x0) + GAP, zl, max(lh, z1 - z0))
        return (x - x0, self.row[family] * ROW_SPACING, zl - z0)

    def add(self, family, variant, mb, tags=(), meta=None, anchors=(), subdir=None, lod_source=None):
        """lod_source : MB dont on tire les LOD1/LOD2 à la place de mb (ex. vitre fendue -> vitre
        pleine au loin ; débris -> rien)."""
        cat, prefix = FAMILIES[family]
        variant = "_".join(opening_token(t) for t in (prefix + variant).split("_"))
        name = f"{CODES[cat]}_{variant}"
        if name in self.objects:
            raise ValueError(f"Module en double : {name}")
        damp = is_damp(family, tags)
        me = mb.to_mesh(name)
        deform_info = mb.deform_info
        anc_pts = [a["pos"] for a in anchors if a["type"] in ("hinge", "fixing")]
        ground = mb.bounds()[0][2] if family in GROUNDED_FAMILIES else None
        deform.anchor(me, pts=anc_pts, plane_z=ground)
        weathering.apply(me, mb.streaks, damp)
        obj = bpy.data.objects.new(name, me)
        coll = self.coll_for(cat, subdir)
        coll.objects.link(obj)
        (x0, y0, z0), (x1, y1, z1) = mb.bounds()
        meta = dict(meta or {})
        obj["tn_category"] = cat
        obj["tn_family"] = family
        obj["tn_variant"] = variant
        obj["tn_tags"] = ",".join(tags)
        obj["tn_size"] = [round(x1 - x0, 4), round(y1 - y0, 4), round(z1 - z0, 4)]
        obj["tn_meta"] = json.dumps(meta, ensure_ascii=False)
        anc_out = []
        for a in anchors:
            e = bpy.data.objects.new(f"{name}.ANC.{a['name']}", None)
            e.empty_display_type = "ARROWS"
            e.empty_display_size = 0.15
            e.parent = obj
            e.location = a["pos"]
            if "rot_z" in a:
                e.rotation_euler[2] = a["rot_z"] * 3.14159265 / 180
            e["tn_anchor"] = a["type"]
            for k, v in a.get("props", {}).items():
                e["tn_" + k] = v
            coll.objects.link(e)
            anc_out.append(dict(name=a["name"], type=a["type"],
                                pos=[round(c, 4) for c in a["pos"]],
                                rot_z=a.get("rot_z", 0.0), props=a.get("props", {})))
        self._depth = y1 - y0
        obj.location = self.place(family, x0, x1, z0, z1)
        # LOD1 / LOD2
        lods = {"LOD0": _tri_count(me), "LOD1": None, "LOD2": None}
        prev_me, prev_raw = me, mb.tri_count()
        (bx0, by0, bz0), (bx1, by1, bz1) = mb.bounds()
        small_prop = family in CULL_FAR_CATEGORIES and max(bx1 - bx0, by1 - by0, bz1 - bz0) < CULL_FAR_SIZE
        for lod in (1, 2):
            facade = family in FRONT_ONLY_LOD2
            m = (lod_source or mb).replay(lod=lod, front_only=(lod == 2 and facade), no_back=(lod == 1 and facade))
            if m.is_empty() or (lod == 2 and small_prop):
                lods[f"LOD{lod}"] = None       # pièce masquée à cette distance
                break
            if m.tri_count() == prev_raw:
                lme = prev_me                  # identique : on réutilise le maillage (pas de doublon)
            else:
                lme = m.to_mesh(f"{name}_LOD{lod}")
                deform.anchor(lme, pts=anc_pts, plane_z=ground)
                weathering.apply(lme, m.streaks, damp)
            prev_me, prev_raw = lme, m.tri_count()
            lo = bpy.data.objects.new(f"{name}.LOD{lod}", lme)
            lo.location = obj.location
            self.hidden.objects.link(lo)
            lods[f"LOD{lod}"] = _tri_count(lme)
        # Collision
        # Collision : pièces CONVEXES séparées, nommées UCX_<asset>_NN à l'export
        cmb, ctype = collision_for(family, tags, meta, mb)
        col_tris, pieces = None, 0
        if cmb is not None and not cmb.is_empty():
            raw = cmb.to_mesh(f"{name}_COL", uv=False, clean=False)
            raw.materials.clear()
            col_tris = 0
            for i, pm in enumerate(split_convex(raw, name)):
                co = bpy.data.objects.new(f"{name}.UCX_{i:02d}", pm)
                co.location = obj.location
                co.display_type = "WIRE"
                self.hidden.objects.link(co)
                col_tris += _tri_count(pm)
                pieces += 1
            bpy.data.meshes.remove(raw)
        else:
            ctype = None
        # bornes réelles du maillage final (les chanfreins rognent de quelques mm les coins biais)
        if me.vertices:
            co = [v.co for v in me.vertices]
            fb0 = [min(c[i] for c in co) for i in range(3)]
            fb1 = [max(c[i] for c in co) for i in range(3)]
        else:
            fb0, fb1 = [x0, y0, z0], [x1, y1, z1]
        entry = dict(
            name=name, category=cat, family=family, variant=variant, tags=list(tags),
            bounds_min=[round(c, 4) for c in fb0],
            bounds_max=[round(c, 4) for c in fb1],
            size=obj["tn_size"].to_list() if hasattr(obj["tn_size"], "to_list") else list(obj["tn_size"]),
            materials=[SLOTS[k] for k in mb.mats], triangles=lods["LOD0"], lods=lods,
            weathering=dict(layer=weathering.LAYER, damp=damp, streaks=len(mb.streaks)),
            collision=dict(type=ctype, pieces=pieces, triangles=col_tris),
            anchors=anc_out, meta=meta, kind="mesh", subdir=subdir,
            deform={"Body": deform_info} if deform_info else {},
            file=f"{cat}/{subdir}/{name}.fbx" if subdir else f"{cat}/{name}.fbx",
        )
        self.entries.append(entry)
        self.objects[name] = obj
        return obj

    def manifest(self):
        return dict(
            kit="ArchiLibrary", version=KIT_VERSION,
            units="meters (1 unit = 1 m, scale 1)",
            uv=dict(UV1="UVMap : textures, 1 UV unit = 1 m, planar per face / continuous on smooth revolved surfaces",
                    UV2="UVLightmap : lightmap, no overlap, 0-1 square, margin 1/128",
                    UV3="reserved for masks (not created yet)"),
            vertex_colors=dict(layer="Col_Weathering", encoding="linear 0-1",
                               R="drip exposure (under sills / overhangs)",
                               G="rising damp (asset base, 0.6 m; multiply by a world-height mask in engine)",
                               B="edge wear (narrow faces <= 0.30 m, convex edges)", A="reserved, 0"),
            conventions=dict(
                floor_height=H, wall_thickness=T, grid=SEG,
                facade="module along +X, outer face at y=0, exterior towards -Y, pivot bottom-left",
                insert="pivot at opening bottom-left, outer face",
            ),
            fbx=dict(
                axis_forward="Z", axis_up="Y", bake_space_transform=True,
                blender_to_unity="Unity (x, y, z) = Blender (x, z, y) : module along +X, "
                                 "height +Y, exterior facing -Z",
                material_slots="M_* names, see material_slots.json (neutral colours only)",
                hierarchy="<Name> (root, custom props) > <Name>_LOD0/_LOD1/_LOD2 (meshes), "
                          "UCX_<Name>_NN (convex collision pieces, no material), <Name>.ANC.* (anchors)",
                lod_rules={str(k): v for k, v in LOD_RULES.items()},
                lod_screen_height_hint={"LOD0": 0.25, "LOD1": 0.08, "LOD2": 0.02, "culled_details": 0.04},
            ),
            openings=OPENINGS,
            **self.extra,
            modules=self.entries,
        )

    def write_manifest(self, path):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(self.manifest(), fh, indent=2, ensure_ascii=False)


def opening_token(t):
    """WM -> WM120x130 : l'identifiant d'ouverture suivi de ses dimensions en cm."""
    o = OPENINGS.get(t)
    return f"{t}{round(o['w'] * 100)}x{round(o['h'] * 100)}" if o else t


def wall_sample_name(oid):
    """Mur d'essai de 3 m portant l'ouverture oid centrée."""
    return f"WALL_{opening_token(oid)}_Center_W300"


# familles scellées au sol (pied de poteau, platine) : souplesse atténuée et zone de rupture au pied
GROUNDED_FAMILIES = {"Fences", "Railings", "BoundaryWalls", "RoofEquipment", "StreetFurniture", "Signs", "Plants"}
HINGE_FORCE = {"Doors": 6000.0, "Gates": 5000.0, "GarageDoors": 5000.0, "Grilles": 3000.0,
               "Shutters": 1500.0, "Windows": 1200.0, "ShopFronts": 5000.0}


def hinge_force(family):
    """Force d'arrachement indicative d'un gond (N), selon la famille."""
    return HINGE_FORCE.get(family, 2000.0)


DAMP_FAMILIES = {"Walls", "Facades", "Corners", "Doors", "GarageDoors", "Railings", "Fences",
                 "Parapets", "RoofStructures", "RoofEquipment", "BuildingShapes", "BoundaryWalls", "Gates",
                 "Arcades", "Claddings", "Steps", "ShopFronts", "Ruins", "Landmarks"}


def is_damp(family, tags):
    """Humidité en pied (G) : familles posées au sol ou sur une terrasse."""
    tags = set(tags)
    if {"trim", "hood", "pediment"} & tags:
        return False
    if "upper" in tags and not ({"ground", "ground_only"} & tags):
        return False                                   # élément uniquement en étage (bow-window...)
    return family in DAMP_FAMILIES or "ground_prop" in tags


def split_convex(me, name):
    """Sépare un maillage de collision en pièces (chaque boîte est convexe)."""
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    parent = list(range(len(bm.verts)))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for f in bm.faces:
        vs = [v.index for v in f.verts]
        for v in vs[1:]:
            parent[find(v)] = find(vs[0])
    groups = {}
    for f in bm.faces:
        groups.setdefault(find(f.verts[0].index), []).append([v.index for v in f.verts])
    out = []
    for k, (root, faces) in enumerate(sorted(groups.items())):
        ids = sorted({i for fc in faces for i in fc})
        remap = {i: j for j, i in enumerate(ids)}
        pm = bpy.data.meshes.new(f"UCX_{name}_{k:02d}")
        pm.from_pydata([tuple(bm.verts[i].co) for i in ids], [], [[remap[i] for i in fc] for fc in faces])
        pm.update()
        out.append(pm)
    bm.free()
    return out


def _tri_count(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


# Éléments plaqués en façade : au LOD2 on ne garde que les faces visibles depuis la rue.
FRONT_ONLY_LOD2 = {"Walls", "Windows", "Doors", "GarageDoors", "Bands"}
CULL_FAR_CATEGORIES = {"Details", "RoofEquipment", "RoofLife", "Terrace", "Shops", "Items", "Port", "Life", "Worksite", "Plants", "Signs"}
CULL_FAR_SIZE = 1.0          # accessoires < 1 m : pas de LOD2, masqués au-delà du LOD1
NO_COLLISION_TAGS = {"antenna", "laundry", "cable", "light", "number", "rebar", "trim"}


def _bbox_mb(mb):
    """Boîte englobante ; épaissie à COLLISION_MIN_THICK si besoin (grilles fines)."""
    lo, hi = [list(p) for p in mb.bounds()]
    for i in range(3):
        if hi[i] - lo[i] < COLLISION_MIN_THICK:
            c = (hi[i] + lo[i]) / 2
            lo[i], hi[i] = c - COLLISION_MIN_THICK / 2, c + COLLISION_MIN_THICK / 2
    c = MB(mode="collision")
    c.box(tuple(lo), tuple(hi), "TN_Concrete")
    return c


def collision_for(cat, tags, meta, mb):
    """Forme de collision simplifiée (boîtes) selon la catégorie. Renvoie (MB, type)."""
    if "fracture" in tags and cat != "Windows":
        return None, None                                  # éclats d'explosion : collision par éclat dans le moteur
    if meta.get("collision") == "none":
        return None, None
    if meta.get("collision") == "boxes":
        c = mb.replay(mode="collision")
        return (c, "boxes") if not c.is_empty() else (_bbox_mb(mb), "bbox")
    if cat == "BuildingShapes" or meta.get("collision_boxes"):
        c = MB(mode="collision")                           # boîtes fournies (volume décomposé, portail ouvert)
        for a, b in meta["collision_boxes"]:
            c.box(tuple(a), tuple(b), "TN_Concrete")
        return c, "boxes"
    if cat == "Corners" or (cat == "Facades" and "trim" in tags):
        return None, None                                  # noyé dans les murs / placage < 8 cm
    if cat in ("Windows", "Doors", "GarageDoors", "Shutters") and "w" in meta and meta.get("projection", 0) <= 0.15:
        c = MB(mode="collision")
        if meta.get("state") == "Open" and meta.get("interior_depth"):
            # porte grande ouverte : on entre ; seul le fond du volume intérieur arrête le joueur
            y1 = T + meta["interior_depth"]
            c.box((0, y1 - 0.1, 0), (meta["w"], y1, meta["h"]), "TN_Concrete")
            return c, "interior_back"
        if cat == "Shutters":
            if meta.get("state") in ("Open", "HalfOpen"):
                return _bbox_mb(mb), "bbox"
            c.box((-0.04, -0.08, 0), (meta["w"] + 0.04, 0.0, meta["h"]), "TN_Concrete")   # devant la fenêtre
            return c, "opening"
        c.box((0, 0, 0), (meta["w"], 0.15, meta["h"]), "TN_Concrete")                   # bouche l'ouverture
        return c, "opening"
    if {"dome", "hip", "column"} & set(tags):
        return _bbox_mb(mb), "bbox"                        # volumes courbes : boîte englobante
    if cat in ("Walls", "Bands", "Facades", "Balconies", "RoofStructures"):
        c = mb.replay(mode="collision")
        return (c, "boxes") if not c.is_empty() else (_bbox_mb(mb), "bbox")
    if cat in ("Details", "Hinges"):
        return None, None                                  # éléments décoratifs : pas de collision dédiée
    if cat == "Glass":
        if meta.get("state") == "Shattered":
            return None, None                              # vitre éclatée : on peut passer un objet
        return _bbox_mb(mb), "bbox"
    if cat == "Grilles" and "door" in tags and meta.get("state") != "Open" and "w" in meta:
        c = MB(mode="collision")                           # porte-grille fermée : bouche le tableau
        c.box((0, -0.04, 0), (meta["w"], 0.04, meta["h"]), "TN_Concrete")
        return c, "opening"
    if cat in ("RoofEquipment", "Grilles"):
        if NO_COLLISION_TAGS & set(tags):
            return None, None
        (x0, y0, z0), (x1, y1, z1) = mb.bounds()
        d = sorted((x1 - x0, y1 - y0, z1 - z0))
        if d[0] < 0.05 or d[0] * d[1] * d[2] < 0.02:
            return None, None                              # trop petit pour gêner le joueur
    return _bbox_mb(mb), "bbox"
