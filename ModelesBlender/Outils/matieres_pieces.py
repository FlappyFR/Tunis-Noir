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
from groupes import N, Lecture, bruit, grp, mat, usure
from tn_kit.palette import MATIERES, JEUX, DETOURES

K2 = True                                                                # images 2K dans les fichiers de pièces (les 4K restent à côté)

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
    "TN_Metal_Gold": dict(base="Trim_Metal_Nu"), "TN_Metal_Brass": dict(base="Trim_Metal_Nu", teinte=(0.66, 0.50, 0.27)), "TN_Fish": dict(base="Trim_Lisse", rug=-0.08),
    "TN_Metal_Galva": dict(teinte=(0.80, 0.80, 0.79)), "TN_Alu_Frame": dict(teinte=(0.86, 0.86, 0.84), rug=0.02), "TN_Alu_Dark": dict(teinte=(0.20, 0.20, 0.205)), "TN_Metal_Dark": dict(teinte=(0.075, 0.075, 0.08)),
    "TN_Plaster_Patch": dict(gain=1.18), "TN_Concrete": dict(gain=1.05), "TN_Wood_Dark": dict(gain=0.62), "TN_Wood_Raw": dict(gain=1.25), "TN_Plastic_White": dict(teinte=(0.88, 0.86, 0.80)),
    "TN_Agave": dict(rug=0.12), "TN_Cactus": dict(rug=0.18),
}
FAIT = {}


def info(cle):
    """dict(genre, base, classe, teinte, taille) d'une clé de palette."""
    m = MATIERES[cle]
    j, p = m["jeu"], PLUS.get(cle, {})
    if cle in ("TN_Glass", "TN_Glass_Frosted", "TN_Glass_Edge"):
        g, b, c = "verre", "Verre", "verre"
    elif cle == "TN_Light_Emissive":
        g, b, c = "lumiere", "Trim_Lisse", "lisse"
    elif cle == "TN_Screen_Off":
        g, b, c = "trim", "Trim_Lisse", "lisse"
    elif cle == "TN_Water":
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


def _finir(n, b, L, i, c, force=0.55, poussiere=0.35):
    """Salissure, occlusion et normale communes à toutes les pièces."""
    vc = n._n("ShaderNodeVertexColor")
    vc.layer_name = groupes.COUCHE
    ton = n.mixf(vc.outputs["Alpha"], 0.86, 1.14)                         # chaque morceau a sa propre nuance (alpha des points)
    c = n.mix(1.0, c, groupes.n_gris(n, ton), "MULTIPLY")
    oc = n.mixf(0.45, 1.0, L("Occlusion")) if L("Occlusion") else None
    if oc is not None:
        c = n.mix(1.0, c, groupes.n_gris(n, oc), "MULTIPLY")
        f = n.math("MULTIPLY", oc, 1.0)
        f.node.label = "Occlusion finale"
    u = grp(n, usure())
    n._l(c, u.inputs["Couleur"])
    r = L("Rugosite")
    n._l(n.math("ADD", r, i["rug"], borne=True) if i["rug"] else r, u.inputs["Rugosite"])
    if L("Hauteur"):
        n._l(L("Hauteur"), u.inputs["Hauteur"])
    fil = 7.0 if i["classe"] == "bois" else 1.0                           # bois : écailles longues, dans le sens du fil
    n._l(n.mixf(0.55, bruit(n, 0.9 * (1.6 if fil > 1 else 1), canal=0, fil=fil), bruit(n, 0.17 * (3 if fil > 1 else 1), canal=2, fil=fil)), u.inputs["Bruit"])
    u.inputs["Force"].default_value, u.inputs["Poussiere"].default_value = force, poussiere
    u.inputs["Sel"].default_value = 0.12 if i["classe"] == "mineral" else 0.0
    nue = {"bois": (0.24, 0.20, 0.155), "metal": (0.13, 0.065, 0.035), "lisse": (0.30, 0.27, 0.22)}.get(i["classe"], (0.34, 0.30, 0.245))
    u.inputs["Usure nue"].default_value = (*nue, 1)
    u.inputs["Usure rugosite"].default_value = {"bois": 0.62, "metal": 0.80, "lisse": 0.62}.get(i["classe"], 0.85)
    n._l(u.outputs["Couleur"], b.inputs["Base Color"])
    n._l(u.outputs["Rugosite"], b.inputs["Roughness"])
    x = n._n("ShaderNodeNormalMap")
    n._l(L("Normal"), x.inputs["Color"])
    n._l(x.outputs[0], b.inputs["Normal"])
    if L("Metal"):
        n._l(L("Metal"), b.inputs["Metallic"])


def _teinter(n, L, i):
    c = L("Couleur")
    t = _lin(i["teinte"])
    if L("Teinte"):                                                      # gris clair des trims : 0,64 en moyenne -> la teinte tombe juste
        k = 1.0 / 0.64 if i["genre"] != "tuile" else 1.0 / 0.62
        c = n.mix(L("Teinte"), c, n.mix(1.0, c, tuple(min(4.0, x * k) for x in t), "MULTIPLY"))
    elif i["gain"] != 1.0:
        c = n.mix(1.0, c, (i["gain"],) * 3, "MULTIPLY")
    return c


def materiau(cle):
    if cle in FAIT:
        return FAIT[cle]
    i = info(cle)
    nom = i["slot"]
    g = i["genre"]
    m, n, b, o = mat(nom)
    m["tn_semantic"] = cle
    if g == "verre":
        L = Lecture(n, "Verre", K2)
        sale = L("Salete")
        depoli = cle == "TN_Glass_Frosted"
        n._l(n.mix(sale, (0.93, 0.96, 0.95) if not depoli else (0.86, 0.90, 0.89), (0.52, 0.48, 0.40)), b.inputs["Base Color"])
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
        b.inputs["Base Color"].default_value = (0.02, 0.07, 0.07, 1)
        n._l(L("Rugosite"), b.inputs["Roughness"])
        x = n._n("ShaderNodeNormalMap")
        n._l(L("Normal"), x.inputs["Color"])
        n._l(x.outputs[0], b.inputs["Normal"])
        b.inputs["IOR"].default_value = 1.33
    elif g == "carte":
        plante = "Leaf" in i["base"] or i["base"] == "Flower"
        L = Lecture(n, i["base"], K2, echelle=(i["taille"] or JEUX[i["jeu"]]["taille"]) / groupes.fiche(i["base"])["taille_m"][0])
        c = L("Couleur")
        if JEUX[i["jeu"]]["neutre"] or i["teinte"] != (1, 1, 1):
            c = n.mix(1.0, c, _lin(i["teinte"]) if not plante else tuple(min(4, x) for x in i["teinte"]), "MULTIPLY")
        _finir(n, b, L, i, c, force=0.35, poussiere=0.25 if plante else 0.15)
        n._l(n.math("GREATER_THAN", L("Opacite"), 0.42), b.inputs["Alpha"])
        if plante:                                                       # la lumière traverse un peu la feuille
            b.inputs["Transmission Weight"].default_value = 0.0
            b.inputs["Subsurface Weight"].default_value = 0.12
            b.inputs["Subsurface Radius"].default_value = (0.004, 0.008, 0.002)
        m.use_backface_culling = False
    elif g == "lumiere":
        L = Lecture(n, i["base"], K2, dossier="Trims")
        c = n.mix(1.0, L("Couleur"), (1.25, 1.18, 1.02), "MULTIPLY")
        _finir(n, b, L, i, c, force=0.4)
        n._l(c, b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = 0.0                 # éteint le jour ; le jeu allume
        m["tn_emission"] = i["emit"]
    else:
        trim = g == "trim"
        ech = 1.0
        if not trim:
            ech = (i["taille"] or JEUX[i["jeu"]]["taille"]) / groupes.fiche(i["base"])["taille_m"][0]
        rep = not trim and i["base"] in ("Sand", "Rubble", "Roof_Membrane", "Terracotta", "Granite")
        L = Lecture(n, i["base"], K2, rep, echelle=ech, dossier="Trims" if trim else "Matieres", bruit=n.pas(bruit(n, 5.3), 0.4, 0.6) if rep else None)
        c = _teinter(n, L, i)
        if g == "interieur":
            c = n.mix(1.0, c, (0.75, 0.72, 0.68), "MULTIPLY")
        _finir(n, b, L, i, c, force={"lisse": 0.45, "mineral": 0.75}.get(i["classe"], 0.6), poussiere=0.0 if g == "interieur" else 0.4)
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
