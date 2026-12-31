"""Les matières des pièces : une clé de l'ancienne palette (TN_*) -> une matière Blender faite d'images.

Une trim sheet ou une matière répétée sert à toutes les teintes : les images ne sont en mémoire qu'une fois.
genre  trim  : bandes communes (Trims/), UV posées par finition.py
       tuile : matière répétée (Matieres/), UV en mètres
       mur   : l'enduit accepté au palier 1 (MelangeHauteur), pour les grandes faces de façade
       carte : image détourée (feuilles, grillage), UV 0 à 1 ou en mètres
"""
import os

import bpy

import groupes
from groupes import N, Lecture, bruit, grp, mat
from tn_kit.palette import MATIERES, JEUX, DETOURES, SCANS

K2 = True                                                                # images 2K dans les fichiers de pièces
K2_TRIM = False                                                          # bandes à bords usés en 4K : 1024 px/m, portes et fenêtres se regardent de tout près

# ancien jeu -> (genre, base, classe)   classe : sert aux arêtes et aux budgets
J = {}
for j in ("Plaster_Trim", "Wall_Plaster", "Wall_Plaster_Accent", "Wall_Roughcast"):
    J[j] = ("trim", "Trim_Enduit", "mineral")
J.update({"Concrete": ("trim", "Trim_Beton", "mineral"), "Plaster_Patch": ("trim", "Trim_Beton", "mineral"), "Stone": ("trim", "Trim_Pierre", "mineral"), "Stone_Cut": ("trim", "Trim_Pierre", "mineral"),
          "Marble_White": ("trim", "Trim_Marbre", "mineral"), "Metal_Dark": ("trim", "Trim_Metal_Peint", "metal"), "Metal_Painted": ("trim", "Trim_Metal_Peint", "metal"),
          "Metal_Galvanized": ("trim", "Trim_Metal_Nu", "metal"), "Rust": ("trim", "Trim_Rouille", "metal"), "Aluminium": ("trim", "Trim_Lisse", "lisse"), "Aluminium_Dark": ("trim", "Trim_Lisse", "lisse"),
          "Plastic": ("trim", "Trim_Lisse", "lisse"), "Plastic_Dark": ("trim", "Trim_Lisse", "lisse"), "Plastic_Tank": ("trim", "Trim_Lisse", "lisse"),
          "Paint_Door": ("trim", "Trim_Bois_Peint", "bois"), "Wood_Shutter": ("trim", "Trim_Bois_Peint", "bois"), "Wood_White": ("trim", "Trim_Bois_Peint", "bois"),
          "Wood": ("trim", "Trim_Bois_Verni", "bois"), "Wood_Dark": ("trim", "Trim_Bois_Verni", "bois"), "Wood_Planks": ("trim", "Trim_Bois_Brut", "bois")})
# réglages propres à une clé : base, teinte, rugosité ajoutée, force de salissure
PLUS = {
    "TN_Charbon": dict(rug=0.55), "TN_Metal_Gold": dict(teinte=(0.275, 0.212, 0.140), rug=0.10), "TN_Metal_Brass": dict(base="Trim_Metal_Nu", teinte=(0.66, 0.50, 0.27)), "TN_Fish": dict(base="Trim_Lisse", rug=-0.08),
    "TN_Metal_Galva": dict(teinte=(0.80, 0.80, 0.79)), "TN_Alu_Frame": dict(teinte=(0.86, 0.86, 0.84), rug=0.02), "TN_Alu_Anodized": dict(base="Trim_Metal_Nu", teinte=(0.13, 0.13, 0.135)), "TN_Alu_Dark": dict(teinte=(0.20, 0.20, 0.205)), "TN_Metal_Dark": dict(teinte=(0.075, 0.075, 0.08)),
    "TN_Plaster_Patch": dict(gain=1.18), "TN_Concrete": dict(gain=1.05), "TN_Wood_Dark": dict(gain=0.62), "TN_Wood_Raw": dict(gain=1.25), "TN_Plastic_White": dict(teinte=(0.88, 0.86, 0.80)),
    # rideaux et volets roulants : les lames sont de vraies tôles bombées, elles prennent la bande de leur matière (rouille aux creux, reflets le long de la lame)
    "TN_Shutter_Steel": dict(base="Trim_Metal_Nu"), "TN_Shutter_Steel_Yellow": dict(base="Trim_Metal_Peint", teinte=(0.78, 0.56, 0.18)), "TN_Shutter_Steel_Blue": dict(base="Trim_Metal_Peint", teinte=(0.20, 0.36, 0.55)), "TN_Shutter_Steel_White": dict(base="Trim_Metal_Peint"), "TN_Shutter_Rusty": dict(base="Trim_Rouille"),
    "TN_Alu_Coffre": dict(base="Trim_Metal_Nu", classe="lisse", teinte=(0.84, 0.85, 0.86), rug=0.05),
    "TN_Shutter_Alu": dict(base="Trim_Metal_Peint"), "TN_Shutter_PVC": dict(base="Trim_Lisse", classe="lisse"),
    "TN_Metal_Clim": dict(rug=-0.17),                                     # laque d'usine : satinée, elle garde un reflet
    "TN_Plastic_Blue": dict(rug=-0.13), "TN_Linen_White": dict(rug=-0.08), "TN_Linen_Red": dict(rug=-0.08), "TN_Linen_Stripes": dict(rug=-0.08), "TN_Linen_Check": dict(rug=-0.08), "TN_Soap_Foam": dict(rug=-0.15),      # linge mouillé : plus foncé, il luit
    "TN_Agave": dict(rug=0.12), "TN_Cactus": dict(rug=0.18),
}
FAIT = {}


def info(cle):
    """dict(genre, base, classe, teinte, taille) d'une clé de palette."""
    m = MATIERES[cle]
    j, p = m["jeu"], PLUS.get(cle, {})
    if cle.startswith("TN_Scan_"):
        g, b, c = "scan", "Scan", "scan"
    elif cle in ("TN_Glass", "TN_Glass_Frosted", "TN_Glass_Edge"):
        g, b, c = "verre", "Verre", "verre"
    elif cle in ("TN_Light_Emissive", "TN_Led_Green", "TN_Neon", "TN_Frigo_Fond"):
        g, b, c = "lumiere", "Trim_Lisse", "lisse"
    elif cle == "TN_Screen_Off":
        g, b, c = "trim", "Trim_Lisse", "lisse"
    elif cle in LIQUIDES:
        g, b, c = "eau", "Verre", "verre"
    elif cle == "TN_Interior":
        g, b, c = "interieur", "Interior", "tuile"
    elif cle in DETOURES:
        g, b, c = "carte", j, "metal" if j.startswith(("Fence", "Grille")) else "carte"
    elif j in J:
        g, b, c = J[j]
    else:
        g, b, c = "tuile", j, "metal" if j.startswith(("Shutter_", "Corrugated", "Grille", "Fence")) else "tuile"
    b = p.get("base", b)
    if b.startswith("Trim_") and g == "tuile":
        g = "trim"
    c = p.get("classe", c)
    return dict(cle=cle, genre=g, base=b, classe=c, teinte=p.get("teinte", m["teinte"]), jeu=j, gain=p.get("gain", 1.0), rug=p.get("rug", 0.0), taille=m["taille"], slot=m["slot"], emit=m["emit"])


def _lin(c):
    return tuple((x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4) if x <= 1 else x for x in c)


# sorte de matière -> (dessous : matière d'usure commune, gain, rugosité ; écailles, halo, crasse, eau, poussière)
USE = {
    "metal": ("Rouille", 1.0, 0.90, 0.46, 0.45, 0.55, 0.14, 0.16), "bois": ("Bois", 1.0, 0.93, 0.50, 0.0, 0.60, 0.45, 0.16),
    "mineral": ("Mortier", 1.0, 0.90, 0.34, 0.0, 0.38, 0.55, 0.22), "lisse": (None, 1.0, 0.7, 0.0, 0.0, 0.60, 0.18, 0.18),
    "carreau": (None, 1.0, 0.85, 0.30, 0.0, 0.42, 0.10, 0.14), "tissu": (None, 1.0, 0.95, 0.0, 0.0, 0.50, 0.25, 0.14),
    "plante": (None, 1.0, 0.9, 0.0, 0.0, 0.70, 0.0, 0.05), "brut": (None, 1.0, 0.9, 0.0, 0.0, 0.65, 0.40, 0.18),
}
EPAISSEUR = {"metal": 0.0010, "bois": 0.0015, "mineral": 0.0030}            # mètres : plusieurs couches de peinture, un enduit de 3 mm
LIQUIDES = {"TN_Water": (0.02, 0.07, 0.07), "TN_Water_Soap": (0.23, 0.30, 0.31), "TN_Huile": (0.34, 0.15, 0.02), "TN_The": (0.25, 0.13, 0.02)}
SANS_PEINTURE = {"Trim_Metal_Nu", "Trim_Rouille", "Trim_Bois_Brut", "Trim_Beton", "Trim_Pierre", "Trim_Marbre"}
PAR_NATURE = {"Trim_Rouille", "Trim_Bois_Brut", "Trim_Beton", "Trim_Pierre", "Trim_Marbre", "Shutter_Rusty", "Corrugated_Old"}      # rien dessous : rouillé, brut ou massif par nature
SANS_ROUILLE = {"TN_Metal_Brass", "TN_Net"}


def sorte(i):
    b = i["base"]
    if b.startswith(("Tile_", "Glaze", "Granite", "Marble", "Solar")):
        return "carreau"
    if b.startswith(("Fabric_", "Rug", "Thatch", "Rope", "Wicker", "Cardboard")):
        return "tissu"
    if "Leaf" in b or b.startswith("Ram_") or b == "Flower" or i["cle"] in ("TN_Agave", "TN_Cactus", "TN_Leaf_Core"):
        return "plante"
    return i["classe"] if i["classe"] in USE else "brut"


PLIS = 0.90                                                              # taille des plis par rapport à la toile simulée de 2 m


def _plis(n, carte, ext, k=1.0):
    """Carte des plis de toile, répétée en miroir : le raccord ne se voit pas."""
    uv, m, t = n._n("ShaderNodeUVMap"), n._n("ShaderNodeMapping"), n._n("ShaderNodeTexImage")
    uv.uv_map = "UVMap"
    e = 1.0 / (groupes.fiche("_Plis")["taille_m"][0] * PLIS * k)
    m.inputs["Scale"].default_value = (e, e * 0.55, 1)
    n._l(uv.outputs[0], m.inputs[0])
    t.image = bpy.data.images.load(os.path.join(groupes.RACINE, "Matieres", "_Plis", f"Plis_{carte}.{ext}"), check_existing=True)
    t.image.colorspace_settings.name = "Non-Color"
    t.extension = "MIRROR"
    n._l(m.outputs[0], t.inputs[0])
    return t.outputs[0]


FORGE = {"TN_Metal_Dark": (0.105, 0.031, 0.00058), "TN_Metal_Brown": (0.075, 0.022, 0.00070), "TN_Metal_Gold": (0.045, 0.014, 0.00026)}      # taille des creux et du grain (m, pour une image), profondeur (m)


def _finir(n, b, L, i, c, fort=1.0, poussiere=None):
    """Usure, saleté, occlusion et normale communes à toutes les pièces."""
    vc = n._n("ShaderNodeVertexColor")
    vc.layer_name = groupes.COUCHE
    ton = n.mixf(vc.outputs["Alpha"], *((0.50, 1.22) if sorte(i) == "plante" else (0.88, 1.12)))                         # chaque morceau a sa propre nuance (alpha des points)
    c = n.mix(1.0, c, groupes.n_gris(n, ton), "MULTIPLY")
    if L("Occlusion"):
        oc = n.mixf(0.85 if i["base"].startswith("Tas_") else 0.45, 1.0, L("Occlusion"))
        c = n.mix(1.0, c, groupes.n_gris(n, oc), "MULTIPLY")
        f = n.math("MULTIPLY", oc, 1.0)
        f.node.label = "Occlusion finale"
    s = sorte(i)
    I = grp(n, groupes.intensite()).outputs                               # usure de l'objet, de 0 (propre) à 1
    toile = s == "tissu" and i["base"].startswith("Fabric_") and i["base"] != "Fabric_Towel" and "Linen" not in i["cle"]
    if toile:                                                            # toile dehors : passée au soleil par plages, coulures de pluie dans la pente
        geo, xyz = n._n("ShaderNodeNewGeometry"), n._n("ShaderNodeSeparateXYZ")
        n._l(geo.outputs["Normal"], xyz.inputs[0])
        pale = n.math("ADD", n.math("ADD", 0.20, n.math("MULTIPLY", n.pas(xyz.outputs[2], 0.05, 0.80), 0.09)), n.math("MULTIPLY", bruit(n, 2.3, canal=1), 0.12))      # le dessus pâlit, ce qui pend reste vif ; jamais de taches à bord net
        c = n.mix(n.math("MULTIPLY", pale, n.mixf(I["Base"], 0.35, 1.0)), c, n.mix(1.0, n.mix(0.18, c, (0.62, 0.58, 0.52)), (1.18, 1.14, 1.08), "MULTIPLY"))
        c = n.mix(n.math("MULTIPLY", n.pas(bruit(n, 0.42, canal=1, fil=0.13), 0.47, 0.80), n.math("MULTIPLY", I["Sale douce"], 0.42)), c, n.mix(1.0, c, (0.50, 0.45, 0.37), "MULTIPLY"))
        creux = _plis(n, "Creux", "jpg")                                 # la poussière et l'eau sale restent au fond des plis, la crête passe au soleil
        tendu = n.pas(bruit(n, 1.9, canal=1), 0.10, 0.95)                # ici la toile est tendue, là elle fait des plis : jamais une tôle ondulée
        c = n.mix(n.math("MULTIPLY", n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.pas(creux, 0.80, 1.0)), n.mixf(tendu, 0.03, 0.13)), I["Sale douce"]), c, n.mix(1.0, c, (0.62, 0.58, 0.52), "MULTIPLY"))
        tache = bruit(n, 1.15, canal=2)                                  # auréoles de pluie : un bord brun net, l'intérieur à peine plus sombre
        bord_ = n.math("SUBTRACT", 1.0, n.pas(n.math("ABSOLUTE", n.math("SUBTRACT", tache, 0.66)), 0.004, 0.022))
        aur = n.math("ADD", n.math("MULTIPLY", bord_, 0.34), n.math("MULTIPLY", n.pas(tache, 0.655, 0.675), 0.13))
        c = n.mix(n.math("MULTIPLY", aur, I["Sale douce"], borne=True), c, n.mix(1.0, c, (0.52, 0.44, 0.35), "MULTIPLY"))
        fond_ = n.math("SUBTRACT", 1.0, n.pas(_plis(n, "Froisse", "png", 0.60), 0.18, 0.46))      # crasse au creux des plis cassés
        c = n.mix(n.math("MULTIPLY", n.math("MULTIPLY", fond_, n.mixf(tendu, 0.12, 0.34)), I["Sale douce"]), c, n.mix(1.0, c, (0.60, 0.55, 0.48), "MULTIPLY"))
    lin = s == "tissu" and i["cle"].startswith("TN_Linen_")
    if lin:                                                              # linge de lessive : gorgé d'eau en bas, plus foncé et luisant ; il sèche vers le haut
        tc, xyz = n._n("ShaderNodeTexCoord"), n._n("ShaderNodeSeparateXYZ")
        n._l(tc.outputs["Object"], xyz.inputs[0])
        h_ = n.math("ADD", xyz.outputs[2], n.math("MULTIPLY", n.math("SUBTRACT", bruit(n, 0.35, canal=1), 0.5), 0.05))
        mouille = n.math("SUBTRACT", 1.0, n.pas(h_, 0.158, 0.215))
        if "Stripes" in i["cle"]:                                         # torchon sorti de l'eau : trempé partout, un peu moins par plages
            mouille = n.math("SUBTRACT", 0.95, n.math("MULTIPLY", n.pas(bruit(n, 0.45, canal=1), 0.40, 0.80), 0.50))
        c = n.mix(mouille, c, n.mix(1.0, c, (0.43, 0.43, 0.46), "MULTIPLY"))
        casse = _plis(n, "Froisse", "png", 0.22)                          # petits plis cassés du linge essoré
        c = n.mix(n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.pas(casse, 0.20, 0.50)), 0.30), c, n.mix(1.0, c, (0.66, 0.66, 0.68), "MULTIPLY"))
    des, gain, dr, eca, halo, cra, eau, pou = USE[s]
    trace = filets = None
    if s in ("metal", "lisse") and i["cle"] not in ("TN_Screen_Off",):       # panneaux lisses dehors : traînées de pluie
        voile, filets = groupes.coulures(n, i["genre"] == "trim", i["genre"] == "lumiere")
        trace = n.math("MULTIPLY", I["Douce"], n.math("MULTIPLY", n.math("ADD", n.math("MULTIPLY", voile, 0.08 if i["genre"] == "lumiere" else 0.25), n.math("MULTIPLY", filets, 0.75)), {"lumiere": 1.15}.get(i["genre"], 0.26 if "Shutter" in i["cle"] else 0.62 if max(i["teinte"]) > 0.3 else 0.30)), borne=True)      # lames bombées : la coulure s'y casse en carrés, on la garde légère
        c = n.mix(trace, c, n.mix(1.0, n.mix(0.10 if s == "lisse" else 0.24, c, (0.42, 0.33, 0.22) if s == "lisse" else (0.40, 0.21, 0.10)), (0.56, 0.50, 0.41), "MULTIPLY"))      # sur le fer peint, l'eau descend avec de la rouille
    elif s == "mineral" and i["genre"] == "trim":                         # enduit et pierre : filets d'eau sale sous les saillies
        voile, filets = groupes.coulures(n)
        eau_ = n.math("ADD", n.math("MULTIPLY", filets, 0.80), n.math("MULTIPLY", voile, 0.24))      # filets nets, dans un voile gris plus large
        trace = n.math("MULTIPLY", I["Sale douce"], eau_, borne=True)
        c = n.mix(trace, c, n.mix(1.0, c, (0.52, 0.48, 0.42), "MULTIPLY"))
    u = grp(n, groupes.usure_piece())
    n._l(c, u.inputs["Couleur"])
    r = L("Rugosite")
    if i["cle"] == "TN_Alu_Coffre":
        r = n.mixf(0.60, r, 0.50)
    r = n.math("ADD", r, i["rug"], borne=True) if i["rug"] else r
    if i["genre"] == "lumiere":                                          # essuyé par endroits, voilé de poussière ailleurs
        r = n.math("ADD", r, n.math("MULTIPLY", n.math("SUBTRACT", bruit(n, 1.3, canal=1), 0.4), 0.30), borne=True)
    if i["base"].startswith("Tas_") and "Brique" not in i["base"]:        # peau de fruit : satinée, pas vernie
        r = n.math("ADD", n.math("MULTIPLY", r, 0.6), 0.40, borne=True)
    n._l(n.math("ADD", r, n.math("MULTIPLY", trace, 0.45), borne=True) if trace else r, u.inputs["Rugosite"])
    if L("Hauteur"):
        n._l(L("Hauteur"), u.inputs["Hauteur"])
    if s == "metal":
        n._l(filets, u.inputs["Trace"])
        n._l(groupes.trainees(n, 0.36), u.inputs["Trainee"])
    fond = None                                                           # relief de la matière mise à nu
    bois = s == "bois"                                                    # bois : écailles longues, dans le sens du fil
    n._l(bruit(n, 1.1 if bois else 0.9, canal=0, fil=3.0 if bois else 1.0, carte=groupes.UV2), u.inputs["Bruit"])
    n._l(bruit(n, 0.30 if bois else 0.17, canal=2, fil=3.0 if bois else 1.0, carte=groupes.UV2), u.inputs["Grain"])
    n._l(bruit(n, 1.3, canal=1, fil=1.6 if bois else 1.0, carte=groupes.UV2), u.inputs["Voile"])
    for k, v in zip(("Plaques", "Plaques douces", "Craquelures"), groupes.champ(n, 2.8 if bois else 1.0, {"bois": 0.5, "metal": 0.36, "mineral": 0.9}.get(s, 0.5))):
        n._l(v, u.inputs[k])
    if i["genre"] == "trim":
        for k, v in zip(("Arete", "Arete large", "Frotte"), groupes.bords(n)):
            n._l(v, u.inputs[k])
    u.inputs["Bas"].default_value = {"metal": 2.1, "mineral": 1.3}.get(s, 1.0)      # le fer rouille d'abord en bas, là où l'eau stagne
    u.inputs["Jonction"].default_value = {"metal": 0.50, "bois": 0.16, "mineral": 0.08}.get(s, 0.0)
    if s in ("bois", "metal", "lisse", "mineral") and i["base"] not in SANS_PEINTURE:
        u.inputs["Satine"].default_value = {"lisse": 0.45, "mineral": 0.85}.get(s, 1.0)
        u.inputs["Craquelures"].default_value = 0.0
        if bois:                                                         # l'ancienne couche, plus pâle, borde le bois nu
            u.inputs["Part sous-couche"].default_value = 1.0
            n._l(n.mix(1.0, n.mix(0.72, c, (0.52, 0.52, 0.49)), (0.92, 0.95, 0.94), "MULTIPLY"), u.inputs["Sous-couche"])
    nu = None if s in ("metal", "bois") and i["cle"] in SANS_ROUILLE or i["base"] in PAR_NATURE else des
    if s == "carreau" and i["base"].startswith(("Tile_", "Glaze")) and i["base"] not in ("Tile_Floor", "Tile_Cement", "Tile_Checker"):
        nu = "Terre_Cuite"                                                # sous l'émail
    if nu:                                                                # matière d'usure commune : la même rouille, le même bois nu pour toutes les pièces
        D = groupes.dessous(n, nu)
        fond = D.outputs["Normal"]
        n._l(D.outputs["Couleur"], u.inputs["Dessous"])
        n._l(D.outputs["Rugosite"], u.inputs["Dessous rugosite"])
        eca *= 0.34 if s == "metal" and i["genre"] != "trim" else 0.55 if i["base"] in ("Trim_Metal_Nu", "Trim_Bois_Verni") or s == "carreau" else 1.0
        if L("Usure"):
            place = L("Usure")
            if s == "carreau":                                            # un carreau sur trois s'ébrèche, pas tous de la même façon
                place = n.math("MULTIPLY", place, n.mixf(n.pas(bruit(n, 1.1, canal=0, carte=groupes.UV2), 0.42, 0.68), 0.52, 1.0))
            n._l(place, u.inputs["Place"])
    else:                                                                # pas de peinture : l'usure éclaircit ou noircit un peu la matière elle-même
        n._l(n.mix(1.0, c, (0.62, 0.58, 0.52) if s != "metal" or i["cle"] == "TN_Metal_Brass" else (0.55, 0.38, 0.26), "MULTIPLY"), u.inputs["Dessous"])
        eca *= 0.7
    marbre = i["base"] == "Trim_Marbre"                                   # le marbre ne s'écaille pas : il se tache, et la crasse reste dans les joints
    if marbre:
        eca, cra, pou = eca * 0.35, 0.72, 0.26
        u.inputs["Jonction"].default_value = 0.10
    if i["base"].startswith("Tas_") and "Brique" not in i["base"]:
        pou, eau = 0.015, 0.0
    if i["genre"] == "lumiere":                                           # la pluie lave le plexiglas : peu de crasse au milieu
        cra, eau, pou = cra * 0.45, 0.0, pou * 0.4                  # pas de nuages bruns : la crasse tient dans les joints et descend en filets
    for k, v in (("Dessous rugosite", dr), ("Ecaille", eca * fort), ("Halo", halo if i["base"] not in SANS_PEINTURE else 0.2), ("Crasse", cra), ("Humide", eau), ("Poussiere", pou if poussiere is None else poussiere)):
        u.inputs[k].default_value = v
    n._l(u.outputs["Couleur"], b.inputs["Base Color"])
    n._l(u.outputs["Rugosite"], b.inputs["Roughness"])
    x = n._n("ShaderNodeNormalMap")
    fruit = i["base"].startswith("Tas_") and "Brique" not in i["base"]
    x.inputs["Strength"].default_value = 0.72 if fruit else 1.0
    relief = n.mix(0.72, L("Normal"), (0.5, 0.5, 1.0)) if i["genre"] == "lumiere" else n.mix(0.45, L("Normal"), (0.5, 0.5, 1.0)) if i["cle"] == "TN_Metal_Clim" else n.mix(0.60, L("Normal"), (0.5, 0.5, 1.0)) if i["cle"].startswith("TN_Plastic_") else n.mix(0.82, L("Normal"), (0.5, 0.5, 1.0)) if i["cle"] == "TN_Alu_Coffre" else L("Normal")      # plexiglas et tôle laquée d'usine : plaques lisses
    n._l(relief, x.inputs["Color"])
    if fond is not None:                                                  # sous l'écaille, on touche la rouille, le bois ou le mortier : deux repères différents, on mélange les directions
        y = n._n("ShaderNodeMix")
        y.data_type = "VECTOR"
        n._l(u.outputs["Peinture"], y.inputs["Factor"])
        n._l(fond, next(q for q in y.inputs if q.identifier == "A_Vector"))
        n._l(x.outputs[0], next(q for q in y.inputs if q.identifier == "B_Vector"))
        x = y
        x_sortie = next(q for q in y.outputs if q.identifier == "Result_Vector")
    else:
        x_sortie = x.outputs[0]
    if EPAISSEUR.get(s) and eca > 0:                                      # l'écaille de peinture a une épaisseur : la lumière rasante accroche son bord
        y = n._n("ShaderNodeBump")
        y.inputs["Strength"].default_value = 1.0
        y.inputs["Distance"].default_value = EPAISSEUR[s] * (1.0 if i["base"] not in SANS_PEINTURE else 0.06 if marbre else 0.35)
        n._l(u.outputs["Epaisseur"], y.inputs["Height"])
        n._l(x_sortie, y.inputs["Normal"])
        x_sortie = y.outputs[0]
    if i["cle"] in FORGE and i["genre"] == "trim":                       # fer battu et fonte de sable : la peinture n'efface ni les coups de marteau ni le grain du moule
        coup, grain, prof = FORGE[i["cle"]]
        y = n._n("ShaderNodeBump")
        y.inputs["Strength"].default_value, y.inputs["Distance"].default_value = 1.0, prof
        n._l(n.math("ADD", bruit(n, coup, canal=0, carte=groupes.UV2), n.math("MULTIPLY", bruit(n, grain, canal=2, carte=groupes.UV2), 0.30)), y.inputs["Height"])
        n._l(x_sortie, y.inputs["Normal"])
        x_sortie = y.outputs[0]
        lustre = n.math("SUBTRACT", bruit(n, 0.62, canal=0, carte=groupes.UV2), 0.5)      # peinture ternie par plaques, lustrée ailleurs
        n._l(n.math("ADD", u.outputs["Rugosite"], n.math("MULTIPLY", lustre, 0.34), borne=True), b.inputs["Roughness"])
    if lin:
        y = n._n("ShaderNodeBump")
        y.inputs["Strength"].default_value, y.inputs["Distance"].default_value = 1.0, 0.0045
        n._l(casse, y.inputs["Height"])
        n._l(x_sortie, y.inputs["Normal"])
        x_sortie = y.outputs[0]
        n._l(n.math("SUBTRACT", u.outputs["Rugosite"], n.math("MULTIPLY", mouille, 0.36), borne=True), b.inputs["Roughness"])
    if toile:                                                            # vrais plis, relevés sur une toile simulée
        y = n._n("ShaderNodeBump")
        y.inputs["Strength"].default_value, y.inputs["Distance"].default_value = 1.0, groupes.fiche("_Plis")["profondeur_mm"] / 1000 * PLIS
        n._l(n.math("ADD", n.math("ADD", n.math("MULTIPLY", n.math("SUBTRACT", _plis(n, "Hauteur", "png"), 0.35), n.mixf(tendu, 0.18, 0.60)), n.math("MULTIPLY", n.math("SUBTRACT", _plis(n, "Froisse", "png", 0.60), 0.5), n.mixf(tendu, 0.55, 1.15))), n.math("MULTIPLY", bruit(n, 0.62, canal=1, fil=0.8), 0.40)), y.inputs["Height"])      # grands plis mous, et plis cassés à arêtes
        n._l(x_sortie, y.inputs["Normal"])
        x_sortie = y.outputs[0]
    n._l(x_sortie, b.inputs["Normal"])
    if fruit:                                                             # au fond du tas, un fruit reflète ses voisins, pas le ciel
        n._l(n.math("MULTIPLY", n.math("MULTIPLY", L("Occlusion"), L("Occlusion")), 0.42), b.inputs["Specular IOR Level"])
    if s == "carreau" and i["base"].startswith(("Tile_", "Glaze")):       # émail au plomb : plus brillant que la pierre (indice 1,7)
        n._l(n.mixf(u.outputs["Peinture"], 0.4, 0.85), b.inputs["Specular IOR Level"])
    if L("Metal"):
        n._l(n.math("MULTIPLY", L("Metal"), u.outputs["Peinture"]), b.inputs["Metallic"])


def _traverser(n, b, o, part=0.50):
    """Toile : la lumière passe à travers, sans rien laisser voir derrière. Carte d'épaisseur commune : claire où elle passe, sombre sur les ourlets, les coutures et les plis."""
    uv, t = n._n("ShaderNodeUVMap"), n._n("ShaderNodeTexImage")
    uv.uv_map = groupes.UVTISSU
    t.image = bpy.data.images.load(os.path.join(groupes.RACINE, "Matieres", "_Tissus", "Tissus_Epaisseur.png"), check_existing=True)
    t.image.colorspace_settings.name = "Non-Color"
    t.extension, t.label = "EXTEND", "Epaisseur"
    n._l(uv.outputs[0], t.inputs[0])
    y = n._n("ShaderNodeBump")                                           # un ourlet est plus épais : il ressort d'un bon millimètre
    y.invert = True
    y.inputs["Strength"].default_value, y.inputs["Distance"].default_value = 0.8, 0.0022
    n._l(t.outputs[0], y.inputs["Height"])
    n._l(b.inputs["Normal"].links[0].from_socket, y.inputs["Normal"])
    n._l(y.outputs[0], b.inputs["Normal"])
    c = b.inputs["Base Color"].links[0].from_socket                       # la crasse reste dans les ourlets et les coutures, là où la toile est double
    q = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.pas(t.outputs[0], 0.30, 0.75)), n.math("MULTIPLY", grp(n, groupes.intensite()).outputs["Sale douce"], n.mixf(bruit(n, 0.5, canal=2), 0.10, 0.60)), borne=True)
    n._l(n.mix(q, c, n.mix(1.0, c, (0.56, 0.50, 0.42), "MULTIPLY")), b.inputs["Base Color"])
    d, m = n._n("ShaderNodeBsdfTranslucent"), n._n("ShaderNodeMixShader")
    n._l(b.inputs["Base Color"].links[0].from_socket, d.inputs["Color"])
    n._l(y.outputs[0], d.inputs["Normal"])
    n._l(n.math("MULTIPLY", t.outputs[0], part), m.inputs[0])
    n._l(b.outputs[0], m.inputs[1])
    n._l(d.outputs[0], m.inputs[2])
    n._l(m.outputs[0], o.inputs["Surface"])


def _teinter(n, L, i):
    c = L("Couleur")
    if i["cle"] == "TN_Alu_Coffre":                                       # profilé d'aluminium anodisé : le métal nu photographié est trop taché, on n'en garde que des nuances
        c = n.mix(0.80, c, (0.62, 0.62, 0.62))
    t = _lin(i["teinte"])
    if i["cle"] == "TN_Metal_Brass":                                      # laiton terni : le scan de métal nu, jauni
        c = n.mix(1.0, c, (0.50, 0.375, 0.19), "MULTIPLY")
    elif L("Teinte"):                                                      # gris clair des trims : 0,64 en moyenne -> la teinte tombe juste
        k = 1.0 / 0.64 if i["genre"] != "tuile" else 1.0 / 0.62
        c = n.mix(L("Teinte"), c, n.mix(1.0, c, tuple(min(4.0, x * k) for x in t), "MULTIPLY"))
    elif i["gain"] != 1.0:
        c = n.mix(1.0, c, (i["gain"],) * 3, "MULTIPLY")
    return c


def materiau(cle):
    if cle in FAIT:
        return FAIT[cle]
    if cle.startswith("TN_Scan_"):
        return scan(cle)
    i = info(cle)
    nom = i["slot"]
    g = i["genre"]
    m, n, b, o = mat(nom)
    m["tn_semantic"] = cle
    if g == "verre":
        L = Lecture(n, "Verre", K2)
        sale = n.math("MULTIPLY", L("Salete"), grp(n, groupes.intensite()).outputs["Sale douce"], borne=True)      # crasse et pluie sèche : carte à part, réglée par l'usure de l'objet
        depoli = cle == "TN_Glass_Frosted"
        if depoli:                                                       # verre de lanterne : la pluie ne laisse qu'un voile
            sale = n.math("MULTIPLY", sale, 0.28)
        n._l(n.mix(sale, (0.93, 0.96, 0.95) if not depoli else (0.92, 0.89, 0.80), (0.52, 0.48, 0.40)), b.inputs["Base Color"])
        n._l(n.math("ADD", n.math("MULTIPLY_ADD", sale, 0.75, L("Rugosite")), 0.07 if depoli else 0.0, borne=True), b.inputs["Roughness"])
        n._l(n.math("SUBTRACT", 0.90 if depoli else 1.0, n.math("MULTIPLY", sale, 0.90), borne=True), b.inputs["Transmission Weight"])      # verre opale : blanc laiteux, l'ampoule se devine
        b.inputs["IOR"].default_value = 1.5
        x = n._n("ShaderNodeNormalMap")
        x.inputs["Strength"].default_value = 0.35 if not depoli else 0.25   # vieux verre étiré : le reflet ondule à peine
        n._l(L("Normal"), x.inputs["Color"])
        n._l(x.outputs[0], b.inputs["Normal"])
        f = n.math("MULTIPLY", L("Occlusion"), 1.0)
        f.node.label = "Occlusion finale"
    elif g == "eau":
        L = Lecture(n, "Verre", K2)
        b.inputs["Base Color"].default_value = (*LIQUIDES[cle], 1)
        n._l(L("Rugosite"), b.inputs["Roughness"])
        x = n._n("ShaderNodeNormalMap")
        n._l(L("Normal"), x.inputs["Color"])
        n._l(x.outputs[0], b.inputs["Normal"])
        b.inputs["IOR"].default_value = 1.33
        if cle == "TN_Water_Soap":                                       # eau de lessive : claire ; la mousse est en vraies bulles
            n._l(n.math("MULTIPLY", L("Rugosite"), 0.12, borne=True), b.inputs["Roughness"])      # surface lisse qui reflète, à peine ridée
            x.inputs["Strength"].default_value = 0.06
            b.inputs["Alpha"].default_value = 0.46                        # à peine laiteuse : on voit le fond et le linge sous l'eau
            b.inputs["Specular IOR Level"].default_value = 1.0
    elif g == "carte":
        plante = "Leaf" in i["base"] or i["base"].startswith("Ram_") or i["base"] == "Flower"
        L = Lecture(n, i["base"], K2, echelle=(i["taille"] or JEUX[i["jeu"]]["taille"]) / groupes.fiche(i["base"])["taille_m"][0])
        c = L("Couleur")
        if JEUX[i["jeu"]]["neutre"] or i["teinte"] != (1, 1, 1):
            c = n.mix(1.0, c, _lin(i["teinte"]) if not plante else tuple(min(4, x) for x in i["teinte"]), "MULTIPLY")
        _finir(n, b, L, i, c)
        n._l(n.math("GREATER_THAN", L("Opacite"), 0.42), b.inputs["Alpha"])
        if plante:                                                       # la lumière traverse un peu la feuille ; poussière et cire : un reflet doux, jamais bleu de ciel
            b.inputs["Specular IOR Level"].default_value = 0.22
            b.inputs["Transmission Weight"].default_value = 0.0
            b.inputs["Thin Wall"].default_value = True
            b.inputs["Subsurface Weight"].default_value = 0.75
            b.inputs["Subsurface Radius"].default_value = (0.8, 1.0, 0.4)
        m.use_backface_culling = False
    elif g == "lumiere":
        L = Lecture(n, i["base"], K2_TRIM, dossier="Trims")
        c = n.mix(1.0, n.mix(0.65, L("Couleur"), (0.64, 0.64, 0.64)), (1.33, 1.32, 1.26), "MULTIPLY")                  # plexiglas à peine jauni par le soleil
        _finir(n, b, L, i, c)
        b.inputs["Coat Weight"].default_value, b.inputs["Coat Roughness"].default_value = 1.0, 0.045      # surface lisse et brillante : elle reflète la rue
        b.inputs["Subsurface Weight"].default_value, b.inputs["Subsurface Radius"].default_value, b.inputs["Subsurface Scale"].default_value = 0.35, (1.0, 0.95, 0.85), 0.004      # et la lumière y entre un peu
        led = i["cle"] == "TN_Led_Green"                                  # chiffres d'un afficheur : toujours allumés
        if led:
            n._l(n.mix(1.0, c, (0.03, 0.30, 0.06), "MULTIPLY"), b.inputs["Base Color"])
        n._l(n.mix(1.0, c, (0.05, 1.0, 0.20), "MULTIPLY") if led else c, b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = 2.0 if led else {"TN_Neon": 9.0, "TN_Frigo_Fond": 0.45}.get(i["cle"], 0.0)                 # éteint le jour ; le jeu allume
        m["tn_emission"] = i["emit"]
    else:
        trim = g == "trim"
        ech = 1.0
        if not trim:
            ech = (i["taille"] or JEUX[i["jeu"]]["taille"]) / groupes.fiche(i["base"])["taille_m"][0]
        rep = not trim and i["base"] in ("Sand", "Rubble", "Roof_Membrane", "Terracotta", "Granite")
        L = Lecture(n, i["base"], K2_TRIM if trim else K2, rep, echelle=ech, dossier="Trims" if trim else "Matieres", bruit=n.pas(bruit(n, 5.3), 0.4, 0.6) if rep else None)
        c = _teinter(n, L, i)
        if g == "interieur":
            c = n.mix(1.0, c, (0.75, 0.72, 0.68), "MULTIPLY")
        _finir(n, b, L, i, c, poussiere=0.0 if g == "interieur" else None)
        if i["base"].startswith("Fabric_"):
            _traverser(n, b, o, 0.10 if "Linen" in cle and "Fabric" not in cle else 0.50)      # linge mouillé et double : presque rien ne passe
    FAIT[cle] = m
    return m


def mur_facade(cle):
    """Grandes faces d'enduit : la matière de mur acceptée (enduit cassé sur mortier et brique), dans la teinte de la clé."""
    k = "MUR_" + cle
    if k not in FAIT:
        t = MATIERES[cle]["teinte"]
        blanc = min(t) > 0.8
        FAIT[k] = groupes.mur(MATIERES[cle]["slot"] + "_Grand", "Enduit_Casse", "Brique_Restes", teinte=None if blanc else tuple(min(1.6, x * 1.5) for x in _lin(t)), k2=K2)
        FAIT[k]["tn_semantic"] = cle
    return FAIT[k]


CLARTE_SCAN = {"chaise": 0.60, "chaise_b": 0.60, "canape": 0.0052, "armoire": 0.23}       # clarté moyenne de la surface d'origine


def _clarte(nom):
    """Clarté moyenne (linéaire) de l'image couleur d'un objet scanné."""
    if nom not in CLARTE_SCAN:
        import numpy as np
        i = groupes.img("Scan_" + nom, "Couleur", K2, "Matieres")
        a = np.empty(i.size[0] * i.size[1] * 4, np.float32)
        i.pixels.foreach_get(a)
        a = a.reshape(-1, 4)[::11, :3]
        a = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
        CLARTE_SCAN[nom] = max(0.01, float((a @ np.array([0.2126, 0.7152, 0.0722])).mean()))
    return CLARTE_SCAN[nom]


def scan(cle):
    """Matière d'un objet scanné : ses propres images, posées sur l'objet entier. Une couleur de remplacement garde le dessin (salissures, rayures) et change la teinte."""
    if not cle.startswith("TN_Scan_"):
        cle = "TN_Scan_" + cle
    if cle in FAIT:
        return FAIT[cle]
    nom, teinte, vert = SCANS[cle]
    m, n, b, o = mat("M" + cle[2:])
    L = Lecture(n, "Scan_" + nom, K2)
    c = L("Couleur")
    if teinte:
        bw = n._n("ShaderNodeRGBToBW")
        n._l(c, bw.inputs[0])
        gris = n.math("MINIMUM", n.math("DIVIDE", bw.outputs[0], _clarte(nom)), 1.45)
        if nom == "canape":                                              # cuir uni : la poussière et les frottements viennent de l'image de bruit
            gris = n.mixf(bruit(n, 0.55, canal=0), 0.55, 1.5)
        if cle == "TN_Scan_tomate":                                      # peau de tomate : unie, sans les points ni les stries de la pomme scannée
            gris = n.mixf(0.28, 1.0, gris)
        d = n.mix(1.0, groupes.n_gris(n, gris), _lin(teinte), "MULTIPLY")
        if vert:                                                         # seule la peinture verte change : autocollants et rouille restent
            q = n._n("ShaderNodeSeparateColor")
            n._l(c, q.inputs[0])
            d = n.mix(n.math("MULTIPLY", n.math("SUBTRACT", q.outputs[1], q.outputs[0]), 14.0, borne=True), c, d)
        c = d
    oc = n.mixf(0.55, 1.0, L("Occlusion"))
    c = n.mix(1.0, c, groupes.n_gris(n, oc), "MULTIPLY")
    I = grp(n, groupes.intensite()).outputs
    r, me = L("Rugosite"), L("Metal")
    if nom in ("citron", "pomme", "figue", "oignon"):                     # chaque fruit a sa nuance : plus mûr, plus pâle, plus ou moins luisant
        vc = n._n("ShaderNodeVertexColor")
        vc.layer_name = groupes.COUCHE
        c = n.mix(1.0, c, n.mix(n.pas(vc.outputs["Alpha"], 0.15, 0.85), *(((0.80, 0.46, 0.50), (1.06, 1.24, 1.0)) if nom == "citron" else ((0.52, 0.46, 0.50), (1.14, 1.26, 1.10)))), "MULTIPLY")
        r = n.math("ADD", r, n.math("ADD", 0.0 if nom == "oignon" else 0.13, n.math("MULTIPLY", n.math("SUBTRACT", bruit(n, 0.21, canal=0), 0.5), 0.34)), borne=True)
        b.inputs["Specular IOR Level"].default_value = 0.36               # peau cireuse, pas vernie
    if cle == "TN_Scan_rocher":                                                  # rocaille d'une fontaine (eau à 42 cm du sol) : pierre mouillée, voile d'algues, dépôt de calcaire au-dessus
        tc, xyz = n._n("ShaderNodeTexCoord"), n._n("ShaderNodeSeparateXYZ")
        n._l(tc.outputs["Object"], xyz.inputs[0])
        h = n.math("ADD", xyz.outputs[2], n.math("MULTIPLY", n.math("SUBTRACT", bruit(n, 0.5, canal=1), 0.5), 0.12))
        mouille = n.math("SUBTRACT", 1.0, n.pas(h, 0.47, 0.53))
        algue = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.pas(h, 0.43, 0.49)), n.math("MULTIPLY", I["Sale douce"], 0.55), borne=True)
        sel = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(h, 0.51, 0.54), n.math("SUBTRACT", 1.0, n.pas(h, 0.55, 0.61))), n.math("MULTIPLY", I["Sale douce"], 0.35), borne=True)
        c = n.mix(sel, c, (0.58, 0.56, 0.52))
        c = n.mix(mouille, c, n.mix(1.0, c, (0.46, 0.45, 0.43), "MULTIPLY"))
        c = n.mix(algue, c, (0.050, 0.070, 0.022))
        r = n.mixf(mouille, r, 0.22)
    if nom == "jerrican":                                                # bidon et bouchon de plastique : rien de métallique
        me = None
        r = n.math("ADD", r, 0.10, borne=True)
    if nom == "oignon":                                                  # pelure sèche et fine : elle luit un peu
        r = n.math("ADD", n.math("MULTIPLY", r, 0.5), 0.24, borne=True)
    if cle == "TN_Scan_tomate":                                          # une tomate essuyée brille, sa voisine garde de la poussière
        r = n.math("ADD", r, n.math("MULTIPLY", bruit(n, 0.33, canal=1), 0.30), borne=True)
    if L("Usure"):                                                       # rouille et éclats sortis de la photo (separer_scans.py) : la rouille commune, là où le masque le dit
        tc, xyz, co = n._n("ShaderNodeTexCoord"), n._n("ShaderNodeSeparateXYZ"), n._n("ShaderNodeCombineXYZ")
        n._l(tc.outputs["Object"], xyz.inputs[0])
        n._l(n.math("ADD", xyz.outputs[0], xyz.outputs[1]), co.inputs[0])
        n._l(xyz.outputs[2], co.inputs[1])
        D = groupes.dessous(n, "Rouille", co.outputs[0])
        f = n.pas(L("Usure"), I["Seuil"], n.math("ADD", I["Seuil"], 0.10))
        c, r = n.mix(f, c, D.outputs["Couleur"]), n.mixf(f, r, D.outputs["Rugosite"])
        me = n.math("MULTIPLY", me, n.math("SUBTRACT", 1.0, f)) if me else None
    if nom not in ("canon", "citron", "pomme", "figue", "pasteque", "pain"):      # poussière sur ce qui regarde le ciel, crasse par plages : rien à 0
        geo, nz = n._n("ShaderNodeNewGeometry"), n._n("ShaderNodeSeparateXYZ")
        n._l(geo.outputs["Normal"], nz.inputs[0])
        br = bruit(n, 0.7, canal=1)
        c = n.mix(n.math("MULTIPLY", n.pas(br, 0.35, 0.95), n.math("MULTIPLY", I["Sale"], 0.22), borne=True), c, n.mix(1.0, c, (0.50, 0.44, 0.35), "MULTIPLY"))
        d = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(nz.outputs[2], 0.30, 0.95), n.mixf(br, 0.6, 1.0)), n.math("MULTIPLY", I["Sale"], 0.15))
        c, r = n.mix(d, c, (0.33, 0.285, 0.215)), n.mixf(n.math("MULTIPLY", d, 1.8, borne=True), r, 0.92)
    n._l(c, b.inputs["Base Color"])
    n._l(r, b.inputs["Roughness"])
    if me:
        n._l(me, b.inputs["Metallic"])
    x = n._n("ShaderNodeNormalMap")
    n._l(L("Normal"), x.inputs["Color"])
    n._l(x.outputs[0], b.inputs["Normal"])
    if L("Opacite"):
        n._l(n.math("GREATER_THAN", L("Opacite"), 0.5), b.inputs["Alpha"])
    m["tn_semantic"] = cle
    FAIT[cle] = m
    return m
