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
    "TN_Charbon": dict(rug=0.55), "TN_Metal_Gold": dict(teinte=(0.345, 0.265, 0.175), rug=0.05), "TN_Metal_Brass": dict(base="Trim_Metal_Nu", teinte=(0.66, 0.50, 0.27)), "TN_Fish": dict(base="Trim_Lisse", rug=-0.08),
    "TN_Metal_Galva": dict(teinte=(0.80, 0.80, 0.79)), "TN_Alu_Frame": dict(teinte=(0.86, 0.86, 0.84), rug=0.02), "TN_Alu_Dark": dict(teinte=(0.20, 0.20, 0.205)), "TN_Metal_Dark": dict(teinte=(0.075, 0.075, 0.08)),
    "TN_Plaster_Patch": dict(gain=1.18), "TN_Concrete": dict(gain=1.05), "TN_Wood_Dark": dict(gain=0.62), "TN_Wood_Raw": dict(gain=1.25), "TN_Plastic_White": dict(teinte=(0.88, 0.86, 0.80)),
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
    elif cle == "TN_Light_Emissive":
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
    return dict(cle=cle, genre=g, base=b, classe=c, teinte=p.get("teinte", m["teinte"]), jeu=j, gain=p.get("gain", 1.0), rug=p.get("rug", 0.0), taille=m["taille"], slot=m["slot"], emit=m["emit"])


def _lin(c):
    return tuple((x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4) if x <= 1 else x for x in c)


# sorte de matière -> (dessous : image, gain, rugosité ; écailles, halo, crasse, eau, poussière)
USE = {
    "metal": ("Trim_Rouille", 0.66, 0.90, 0.46, 0.45, 0.55, 0.25, 0.16), "bois": ("Trim_Bois_Brut", 0.92, 0.93, 0.50, 0.0, 0.60, 0.45, 0.16),
    "mineral": ("Trim_Beton", 0.95, 0.90, 0.34, 0.0, 0.65, 0.85, 0.22), "lisse": (None, 1.0, 0.7, 0.0, 0.0, 0.60, 0.18, 0.18),
    "carreau": (None, 1.0, 0.85, 0.30, 0.0, 0.75, 0.10, 0.14), "tissu": (None, 1.0, 0.95, 0.0, 0.0, 0.50, 0.25, 0.14),
    "plante": (None, 1.0, 0.9, 0.0, 0.0, 0.70, 0.0, 0.05), "brut": (None, 1.0, 0.9, 0.0, 0.0, 0.65, 0.40, 0.18),
}
EPAISSEUR = {"metal": 0.0006, "bois": 0.0009, "mineral": 0.0020}            # mètres
LIQUIDES = {"TN_Water": (0.02, 0.07, 0.07), "TN_Huile": (0.34, 0.15, 0.02), "TN_The": (0.25, 0.13, 0.02)}
SANS_PEINTURE = {"Trim_Metal_Nu", "Trim_Rouille", "Trim_Bois_Brut", "Trim_Beton", "Trim_Pierre", "Trim_Marbre", "Trim_Bois_Verni"}


def sorte(i):
    b = i["base"]
    if b.startswith(("Tile_", "Glaze", "Granite", "Marble", "Solar")):
        return "carreau"
    if b.startswith(("Fabric_", "Rug", "Thatch", "Rope", "Wicker", "Cardboard")):
        return "tissu"
    if "Leaf" in b or b.startswith("Ram_") or b == "Flower" or i["cle"] in ("TN_Agave", "TN_Cactus", "TN_Leaf_Core"):
        return "plante"
    return i["classe"] if i["classe"] in USE else "brut"


def _finir(n, b, L, i, c, fort=1.0, poussiere=None):
    """Usure, saleté, occlusion et normale communes à toutes les pièces."""
    vc = n._n("ShaderNodeVertexColor")
    vc.layer_name = groupes.COUCHE
    ton = n.mixf(vc.outputs["Alpha"], *((0.50, 1.22) if sorte(i) == "plante" else (0.88, 1.12)))                         # chaque morceau a sa propre nuance (alpha des points)
    c = n.mix(1.0, c, groupes.n_gris(n, ton), "MULTIPLY")
    if L("Occlusion"):
        oc = n.mixf(0.45, 1.0, L("Occlusion"))
        c = n.mix(1.0, c, groupes.n_gris(n, oc), "MULTIPLY")
        f = n.math("MULTIPLY", oc, 1.0)
        f.node.label = "Occlusion finale"
    s = sorte(i)
    toile = s == "tissu" and i["base"].startswith("Fabric_") and i["base"] != "Fabric_Towel"
    if toile:                                                            # toile dehors : passée au soleil par plages, coulures de pluie dans la pente
        geo, xyz = n._n("ShaderNodeNewGeometry"), n._n("ShaderNodeSeparateXYZ")
        n._l(geo.outputs["Normal"], xyz.inputs[0])
        pale = n.math("ADD", n.math("MULTIPLY", n.pas(xyz.outputs[2], 0.05, 0.80), 0.26), n.math("MULTIPLY", bruit(n, 2.3, canal=1), 0.12))      # le dessus pâlit, ce qui pend reste vif ; jamais de taches à bord net
        c = n.mix(pale, c, n.mix(1.0, n.mix(0.18, c, (0.62, 0.58, 0.52)), (1.18, 1.14, 1.08), "MULTIPLY"))
        c = n.mix(n.math("MULTIPLY", n.pas(bruit(n, 0.42, canal=1, fil=0.13), 0.47, 0.80), 0.42), c, n.mix(1.0, c, (0.50, 0.45, 0.37), "MULTIPLY"))
    des, gain, dr, eca, halo, cra, eau, pou = USE[s]
    trace = None
    if s in ("metal", "lisse") and i["cle"] not in ("TN_Screen_Off",):       # panneaux lisses dehors : traînées de pluie
        trace = n.math("MULTIPLY", groupes.coulures(n), {"lumiere": 0.62}.get(i["genre"], 0.40 if max(i["teinte"]) > 0.3 else 0.22))
        c = n.mix(trace, c, n.mix(1.0, n.mix(0.10, c, (0.42, 0.33, 0.22)), (0.56, 0.50, 0.41), "MULTIPLY"))
    u = grp(n, groupes.usure_piece())
    n._l(c, u.inputs["Couleur"])
    r = L("Rugosite")
    r = n.math("ADD", r, i["rug"], borne=True) if i["rug"] else r
    n._l(n.math("ADD", r, n.math("MULTIPLY", trace, 0.45), borne=True) if trace else r, u.inputs["Rugosite"])
    if L("Hauteur"):
        n._l(L("Hauteur"), u.inputs["Hauteur"])
    bois = s == "bois"                                                    # bois : écailles longues, dans le sens du fil
    n._l(bruit(n, 1.1 if bois else 0.9, canal=0, fil=3.0 if bois else 1.0, carte=groupes.UV2), u.inputs["Bruit"])
    n._l(bruit(n, 0.30 if bois else 0.17, canal=2, fil=3.0 if bois else 1.0, carte=groupes.UV2), u.inputs["Grain"])
    n._l(bruit(n, 1.3, canal=1, fil=1.6 if bois else 1.0, carte=groupes.UV2), u.inputs["Voile"])
    for k, v in zip(("Plaques", "Plaques douces", "Craquelures"), groupes.champ(n, 2.8 if bois else 1.0, {"bois": 0.5, "metal": 0.36, "mineral": 0.9}.get(s, 0.5))):
        n._l(v, u.inputs[k])
    if i["genre"] == "trim":
        for k, v in zip(("Arete", "Arete large", "Frotte"), groupes.bords(n)):
            n._l(v, u.inputs[k])
    if s in ("bois", "metal", "lisse") and i["base"] not in SANS_PEINTURE:
        u.inputs["Satine"].default_value = {"lisse": 0.45}.get(s, 1.0)
        u.inputs["Craquelures"].default_value = 0.0
        if bois:                                                         # l'ancienne couche, plus pâle, borde le bois nu
            u.inputs["Part sous-couche"].default_value = 1.0
            n._l(n.mix(1.0, n.mix(0.72, c, (0.52, 0.52, 0.49)), (0.92, 0.95, 0.94), "MULTIPLY"), u.inputs["Sous-couche"])
    if des and i["genre"] == "trim" and i["base"] not in SANS_PEINTURE:   # sous la peinture : la photo de la vraie matière, mêmes UV
        D = Lecture(n, des, K2_TRIM, dossier="Trims")
        n._l(n.mix(1.0, D("Couleur"), (gain * 0.70, gain * 0.62, gain * 0.58) if s == "metal" else (gain * 0.94, gain, gain * 1.05) if s == "bois" else (gain,) * 3, "MULTIPLY"), u.inputs["Dessous"])      # rouille brune ; bois grisé par le soleil
    elif s == "metal" and i["genre"] == "tuile" and JEUX[i["jeu"]]["neutre"] and max(i["teinte"]) > 0:      # tôle peinte (rideau de fer) : de la rouille sous les éclats, et peu d'éclats
        n._l(n.mix(1.0, L("Couleur"), (0.215, 0.095, 0.050), "MULTIPLY"), u.inputs["Dessous"])
        eca *= 0.34
    else:                                                                # pas de peinture : l'usure éclaircit ou noircit un peu la matière elle-même
        n._l(n.mix(1.0, c, (0.62, 0.58, 0.52) if s != "metal" or i["cle"] == "TN_Metal_Brass" else (0.55, 0.38, 0.26), "MULTIPLY"), u.inputs["Dessous"])
        eca *= 0.7
    if i["base"].startswith("Tas_") and "Brique" not in i["base"]:
        pou, eau = 0.015, 0.0
    for k, v in (("Dessous rugosite", dr), ("Ecaille", eca * fort), ("Halo", halo if i["base"] not in SANS_PEINTURE else 0.2), ("Crasse", cra), ("Humide", eau), ("Poussiere", pou if poussiere is None else poussiere)):
        u.inputs[k].default_value = v
    n._l(u.outputs["Couleur"], b.inputs["Base Color"])
    n._l(u.outputs["Rugosite"], b.inputs["Roughness"])
    x = n._n("ShaderNodeNormalMap")
    n._l(L("Normal"), x.inputs["Color"])
    if EPAISSEUR.get(s) and eca > 0:                                      # l'écaille de peinture a une épaisseur : la lumière rasante accroche son bord
        y = n._n("ShaderNodeBump")
        y.inputs["Strength"].default_value = 1.0
        y.inputs["Distance"].default_value = EPAISSEUR[s] * (1.0 if i["base"] not in SANS_PEINTURE else 0.35)
        n._l(u.outputs["Epaisseur"], y.inputs["Height"])
        n._l(x.outputs[0], y.inputs["Normal"])
        x = y
    if toile:                                                            # petits plis de la toile
        y = n._n("ShaderNodeBump")
        y.inputs["Strength"].default_value, y.inputs["Distance"].default_value = 0.55, 0.0045
        n._l(bruit(n, 0.75, canal=1, fil=0.30), y.inputs["Height"])
        n._l(x.outputs[0], y.inputs["Normal"])
        x = y
    n._l(x.outputs[0], b.inputs["Normal"])
    if L("Metal"):
        n._l(n.math("MULTIPLY", L("Metal"), u.outputs["Peinture"]), b.inputs["Metallic"])


def _teinter(n, L, i):
    c = L("Couleur")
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
        sale = L("Salete")
        depoli = cle == "TN_Glass_Frosted"
        n._l(n.mix(sale, (0.93, 0.96, 0.95) if not depoli else (0.92, 0.89, 0.80), (0.52, 0.48, 0.40)), b.inputs["Base Color"])
        n._l(n.math("ADD", L("Rugosite"), 0.38 if depoli else 0.0, borne=True), b.inputs["Roughness"])
        n._l(n.math("SUBTRACT", 1.0, n.math("MULTIPLY", sale, 0.90)), b.inputs["Transmission Weight"])
        b.inputs["IOR"].default_value = 1.5
        x = n._n("ShaderNodeNormalMap")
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
    elif g == "carte":
        plante = "Leaf" in i["base"] or i["base"].startswith("Ram_") or i["base"] == "Flower"
        L = Lecture(n, i["base"], K2, echelle=(i["taille"] or JEUX[i["jeu"]]["taille"]) / groupes.fiche(i["base"])["taille_m"][0])
        c = L("Couleur")
        if JEUX[i["jeu"]]["neutre"] or i["teinte"] != (1, 1, 1):
            c = n.mix(1.0, c, _lin(i["teinte"]) if not plante else tuple(min(4, x) for x in i["teinte"]), "MULTIPLY")
        _finir(n, b, L, i, c)
        n._l(n.math("GREATER_THAN", L("Opacite"), 0.42), b.inputs["Alpha"])
        if plante:                                                       # la lumière traverse un peu la feuille
            b.inputs["Transmission Weight"].default_value = 0.0
            b.inputs["Thin Wall"].default_value = True
            b.inputs["Subsurface Weight"].default_value = 0.75
            b.inputs["Subsurface Radius"].default_value = (0.8, 1.0, 0.4)
        m.use_backface_culling = False
    elif g == "lumiere":
        L = Lecture(n, i["base"], K2_TRIM, dossier="Trims")
        c = n.mix(1.0, L("Couleur"), (1.25, 1.17, 0.98), "MULTIPLY")                  # plexiglas jauni par le soleil
        _finir(n, b, L, i, c)
        n._l(c, b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = 0.0                 # éteint le jour ; le jeu allume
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
        d = n.mix(1.0, groupes.n_gris(n, gris), _lin(teinte), "MULTIPLY")
        if vert:                                                         # seule la peinture verte change : autocollants et rouille restent
            q = n._n("ShaderNodeSeparateColor")
            n._l(c, q.inputs[0])
            d = n.mix(n.math("MULTIPLY", n.math("SUBTRACT", q.outputs[1], q.outputs[0]), 14.0, borne=True), c, d)
        c = d
    oc = n.mixf(0.55, 1.0, L("Occlusion"))
    c = n.mix(1.0, c, groupes.n_gris(n, oc), "MULTIPLY")
    n._l(c, b.inputs["Base Color"])
    n._l(L("Rugosite"), b.inputs["Roughness"])
    if L("Metal"):
        n._l(L("Metal"), b.inputs["Metallic"])
    x = n._n("ShaderNodeNormalMap")
    n._l(L("Normal"), x.inputs["Color"])
    n._l(x.outputs[0], b.inputs["Normal"])
    if L("Opacite"):
        n._l(n.math("GREATER_THAN", L("Opacite"), 0.5), b.inputs["Alpha"])
    m["tn_semantic"] = cle
    FAIT[cle] = m
    return m
