"""Groupes de nœuds communs et matières Blender : rien que des images, un Principled BSDF et ces groupes.

MelangeHauteur : deux matières en images, un masque, une netteté de bord (murs : enduit tombé sur brique).
Usure          : lit la couleur des points (R usure des arêtes, G saleté des creux, B humidité) et salit couleur + rugosité.
Repetition     : deux tirages décalés de la même image, mélangés par une image de bruit (rien ne se répète à l'œil).
"""
import json
import os

import bpy

ICI = os.path.dirname(os.path.abspath(__file__))
RACINE = os.path.dirname(ICI)
COUCHE = "Masques"                      # nom de la couleur de points, sur toutes les pièces


def _groupe(nom, entrees, sorties):
    g = bpy.data.node_groups.new(nom, "ShaderNodeTree")
    for n, t, v in entrees:
        s = g.interface.new_socket(n, in_out="INPUT", socket_type="NodeSocket" + t)
        if v is not None:
            s.default_value = v
    for n, t in sorties:
        g.interface.new_socket(n, in_out="OUTPUT", socket_type="NodeSocket" + t)
    a, z = g.nodes.new("NodeGroupInput"), g.nodes.new("NodeGroupOutput")
    return g, a, z


class N:
    """Petite écriture des nœuds : n.math('ADD', a, b), n.mix(fac, a, b, 'MULTIPLY')."""

    def __init__(self, nt):
        self.nt, self.k = nt, 0

    def _n(self, t):
        n = self.nt.nodes.new(t)
        self.k += 1
        n.location = (self.k * 40 % 1600 - 800, 300 - self.k * 60 % 900)
        return n

    def _l(self, v, s):
        if isinstance(v, (int, float)):
            s.default_value = v
        elif isinstance(v, (tuple, list)):
            s.default_value = (*v, 1) if len(v) == 3 and len(s.default_value) == 4 else v
        elif v is not None:
            self.nt.links.new(v, s)

    def math(self, op, a, b=None, c=None, borne=False):
        n = self._n("ShaderNodeMath")
        n.operation, n.use_clamp = op, borne
        for i, v in enumerate((a, b, c)):
            self._l(v, n.inputs[i])
        return n.outputs[0]

    def mix(self, fac, a, b, mode="MIX"):
        n = self._n("ShaderNodeMix")
        n.data_type, n.blend_type = "RGBA", mode
        self._l(fac, n.inputs["Factor"])
        self._l(a, next(s for s in n.inputs if s.identifier == "A_Color"))
        self._l(b, next(s for s in n.inputs if s.identifier == "B_Color"))
        return next(s for s in n.outputs if s.identifier == "Result_Color")

    def mixf(self, fac, a, b):
        n = self._n("ShaderNodeMix")
        n.data_type = "FLOAT"
        self._l(fac, n.inputs["Factor"])
        self._l(a, next(s for s in n.inputs if s.identifier == "A_Float"))
        self._l(b, next(s for s in n.inputs if s.identifier == "B_Float"))
        return next(s for s in n.outputs if s.identifier == "Result_Float")

    def pas(self, x, a, b):
        n = self._n("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        self._l(x, n.inputs["Value"])
        self._l(a, n.inputs["From Min"])
        self._l(b, n.inputs["From Max"])
        return n.outputs["Result"]


def melange_hauteur():
    """Distance mm : au bord de la couche du haut (positif = elle est là). Une tranche claire de quelques mm, une ombre à son pied."""
    g = bpy.data.node_groups.get("MelangeHauteur")
    if g:
        return g
    E = []
    for m, c in (("Haut", 1.0), ("Bas", 1.0)):
        E += [(f"{m} Couleur", "Color", (0.5, 0.5, 0.5, 1)), (f"{m} Normal", "Color", (0.5, 0.5, 1, 1)), (f"{m} Rugosite", "Float", 0.8), (f"{m} Occlusion", "Float", c), (f"{m} Hauteur", "Float", 0.5), (f"{m} Profondeur mm", "Float", 6.0)]
    E += [("Distance mm", "Float", 100.0), ("Epaisseur mm", "Float", 16.0), ("Tranche mm", "Float", 7.0), ("Tranche couleur", "Color", (0.42, 0.34, 0.25, 1)), ("Bruit", "Float", 0.5)]
    g, a, z = _groupe("MelangeHauteur", E, [("Couleur", "Color"), ("Normal", "Vector"), ("Rugosite", "Float"), ("Hauteur m", "Float"), ("Haut visible", "Float"), ("Occlusion", "Float")])
    n, i = N(g), a.outputs
    hh = n.math("MULTIPLY", n.math("SUBTRACT", i["Haut Hauteur"], 0.5), i["Haut Profondeur mm"])
    hb = n.math("MULTIPLY", n.math("SUBTRACT", i["Bas Hauteur"], 0.5), i["Bas Profondeur mm"])
    # la hauteur du dessous pousse un peu le bord : l'enduit tient mieux dans les creux
    d = n.math("SUBTRACT", i["Distance mm"], n.math("MULTIPLY", hb, 0.45))
    w = n.math("MULTIPLY", i["Tranche mm"], n.math("ADD", 0.75, n.math("MULTIPLY", n.pas(i["Bruit"], 0.25, 0.75), 1.25)))      # cassure plus ou moins inclinée : 10 à 26 mm
    dessus = n.pas(d, n.math("MULTIPLY", w, 0.75), n.math("MULTIPLY", w, 1.15))        # surface peinte
    t = n.pas(d, -0.6, 0.6)                                                             # enduit présent, tranche comprise
    pied = n.math("MULTIPLY", n.pas(d, n.math("MULTIPLY", i["Epaisseur mm"], n.math("SUBTRACT", -0.5, n.math("MULTIPLY", i["Bruit"], 3.2))), 0.0), n.math("SUBTRACT", 1.0, t))
    ombre = n.math("MULTIPLY", n.math("POWER", pied, 2.0), 0.42, borne=True)
    tr = n.mix(1.0, i["Tranche couleur"], n.mix(i["Bas Hauteur"], (0.72, 0.72, 0.72), (1.18, 1.18, 1.18)), "MULTIPLY")
    haut = n.mix(dessus, tr, i["Haut Couleur"])
    c = n.mix(t, i["Bas Couleur"], haut)
    oc = n.mixf(t, i["Bas Occlusion"], i["Haut Occlusion"])
    k = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, ombre), n.mixf(0.40, 1.0, oc))
    n._l(n.mix(1.0, c, n_gris(n, k), "MULTIPLY"), z.inputs["Couleur"])
    n._l(k, z.inputs["Occlusion"])
    nm = n._n("ShaderNodeNormalMap")
    n._l(n.mix(dessus, i["Bas Normal"], i["Haut Normal"]), nm.inputs["Color"])       # la tranche a le grain du mortier
    pente = n.pas(d, -0.8, n.math("MULTIPLY", w, 1.1))
    # le bord se décolle un peu : une lèvre de 1 à 3 mm, par endroits
    levre = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(d, w, n.math("MULTIPLY", w, 1.5)), n.math("SUBTRACT", 1.0, n.pas(d, n.math("MULTIPLY", w, 1.5), n.math("MULTIPLY", w, 4.0)))), n.math("MULTIPLY", n.pas(i["Bruit"], 0.45, 0.8), 2.0))
    marche = n.math("MULTIPLY", n.math("ADD", n.math("MULTIPLY", pente, i["Epaisseur mm"]), levre), 0.001)
    b = n._n("ShaderNodeBump")                                                         # la tranche penche : claire vers le soleil, sombre à l'opposé
    b.inputs["Strength"].default_value, b.inputs["Distance"].default_value = 0.85, 1.0
    n._l(marche, b.inputs["Height"])
    n._l(nm.outputs[0], b.inputs["Normal"])
    n._l(b.outputs[0], z.inputs["Normal"])
    n._l(n.mixf(t, i["Bas Rugosite"], n.mixf(dessus, 0.93, i["Haut Rugosite"])), z.inputs["Rugosite"])
    n._l(n.math("MULTIPLY", n.math("ADD", n.mixf(t, hb, hh), n.math("MULTIPLY", pente, i["Epaisseur mm"])), 0.001), z.inputs["Hauteur m"])
    n._l(t, z.inputs["Haut visible"])
    return g


# --------------------------------------------------------------------------- #
# L'usure est une matière à part, commune à toutes les pièces : Matieres/Usure.blend (faire_usure.py). Les fichiers de pièces la lient, ils n'en
# gardent pas de copie : corriger la rouille là-bas la corrige partout. Chaque objet porte un nombre « usure » de 0 (propre) à 1 (abandonné) ; 0,4 = normal.
USURE = os.path.join(RACINE, "Matieres", "Usure.blend")
CREER = False                                                            # vrai seulement dans faire_usure.py
NORMALE = 0.4


def commun(nom, faire):
    g = bpy.data.node_groups.get(nom)
    if g:
        return g
    if not CREER:
        with bpy.data.libraries.load(USURE, link=True) as (a, b):
            if nom not in a.node_groups:
                raise RuntimeError(f"{nom} absent de Usure.blend : lancer faire_usure.py")
            b.node_groups = [nom]
        return b.node_groups[0]
    return faire()


def intensite():
    """Le nombre « usure » de l'objet -> Force (0 ; 1 à 0,4 ; 2,2 à 1), Douce (0 ; 1 ; 1,6 : coulures, taches), Base (0 ; 1 ; 1), Plus (0 ; 0 ; 1), Seuil (cartes _Usure : ce qui est au-dessus part)."""
    return commun("Intensite", _intensite)


REGLAGES = {"degradation": "Peinture écaillée, rouille, coulures. 0 : propre. 0,4 : normal. 1 : abandonné", "salete": "Poussière, crasse, eau. 0 : propre. 0,4 : normal. 1 : abandonné"}


def regler(o, k=None, salete=None):
    """Pose les deux réglages d'un objet (0 à 1). Un seul nombre : le même pour les deux."""
    k = NORMALE if k is None else float(k)
    o["degradation"], o["salete"] = k, k if salete is None else float(salete)


def _intensite():
    """Dégradation : Force, Douce, Base, Plus, Seuil. Saleté : Sale (0 ; 1,35 à 0,4 ; 2,2 à 1), Sale douce (0 ; 1,25 ; 1,6)."""
    g, a, z = _groupe("Intensite", [], [(k, "Float") for k in ("Force", "Douce", "Base", "Plus", "Seuil", "Sale", "Sale douce")])
    n = N(g)
    t = n._n("ShaderNodeAttribute")
    t.attribute_type, t.attribute_name = "OBJECT", "salete"
    s = n.math("ADD", t.outputs["Fac"], 0.0, borne=True)
    b, q = n.math("MULTIPLY", s, 1 / NORMALE, borne=True), n.math("DIVIDE", n.math("SUBTRACT", s, NORMALE), 1 - NORMALE, borne=True)
    n._l(n.math("MULTIPLY_ADD", q, 0.85, n.math("MULTIPLY", b, 1.35)), z.inputs["Sale"])
    n._l(n.math("MULTIPLY_ADD", q, 0.35, n.math("MULTIPLY", b, 1.25)), z.inputs["Sale douce"])
    t = n._n("ShaderNodeAttribute")
    t.attribute_type, t.attribute_name = "OBJECT", "degradation"
    i = n.math("ADD", t.outputs["Fac"], 0.0, borne=True)
    base = n.math("MULTIPLY", i, 1 / NORMALE, borne=True)
    plus = n.math("DIVIDE", n.math("SUBTRACT", i, NORMALE), 1 - NORMALE, borne=True)
    for k, v in (("Base", base), ("Plus", plus), ("Force", n.math("MULTIPLY_ADD", plus, 0.9, n.math("MULTIPLY", base, 1.3))), ("Douce", n.math("MULTIPLY_ADD", plus, 0.4, n.math("MULTIPLY", base, 1.2))),
                 ("Seuil", n.math("MAXIMUM", n.math("MULTIPLY_ADD", i, -1.38, 1.02), n.math("MULTIPLY_ADD", i, -0.3633, 0.6133)))):
        n._l(v, z.inputs[k])
    return g


DESSOUS = {"Rouille": (0.70, 0.59, 0.61), "Bois": (0.95, 0.97, 1.0), "Mortier": (0.95, 0.93, 0.90), "Terre_Cuite": (0.76, 0.70, 0.68)}


def matiere_usure(nom):
    """Rouille, bois nu, mortier ou terre cuite : la photo commune, lue sur UVUsure (ou sur un autre vecteur en mètres)."""
    def faire():
        g, a, z = _groupe("Usure_" + nom, [("Vecteur", "Vector", None)], [("Couleur", "Color"), ("Rugosite", "Float"), ("Normal", "Vector")])
        n, f = N(g), fiche("Usure_" + nom)
        m = n._n("ShaderNodeMapping")
        m.inputs["Scale"].default_value = (1 / f["taille_m"][0], 1 / f["taille_m"][1], 1)
        n._l(a.outputs["Vecteur"], m.inputs[0])
        s = {}
        for k in ("Couleur", "Rugosite", "Normal"):
            t = n._n("ShaderNodeTexImage")
            t.image, t.label = img("Usure_" + nom, k, True), "Usure " + k
            n._l(m.outputs[0], t.inputs[0])
            s[k] = t.outputs[0]
        x = n._n("ShaderNodeNormalMap")
        x.uv_map = UV2
        n._l(s["Normal"], x.inputs["Color"])
        n._l(n.mix(1.0, s["Couleur"], DESSOUS[nom], "MULTIPLY"), z.inputs["Couleur"])
        n._l(s["Rugosite"], z.inputs["Rugosite"])
        n._l(x.outputs[0], z.inputs["Normal"])
        return g
    return commun("Usure_" + nom, faire)


def dessous(n, nom, vecteur=None):
    x = grp(n, matiere_usure(nom))
    if vecteur is None:
        uv = n._n("ShaderNodeUVMap")
        uv.uv_map = UV2
        vecteur = uv.outputs[0]
    n._l(vecteur, x.inputs["Vecteur"])
    return x


def n_gris(n, v):
    c = n._n("ShaderNodeCombineColor")
    for k in range(3):
        n._l(v, c.inputs[k])
    return c.outputs[0]


def usure():
    """Saleté et usure pilotées par la couleur des points, cassées par une image de bruit et par la hauteur de la matière."""
    return commun("Usure", _usure)


def _usure():
    g, a, z = _groupe("Usure", [("Couleur", "Color", (0.5, 0.5, 0.5, 1)), ("Rugosite", "Float", 0.7), ("Hauteur", "Float", 0.5), ("Bruit", "Float", 0.5), ("Force", "Float", 1.0), ("Usure nue", "Color", (0.30, 0.24, 0.18, 1)), ("Usure rugosite", "Float", 0.55), ("Poussiere", "Float", 0.0), ("Sel", "Float", 1.0)],
                      [("Couleur", "Color"), ("Rugosite", "Float")])
    n, i = N(g), a.outputs
    I = grp(n, intensite()).outputs
    force = n.math("MULTIPLY", i["Force"], I["Force"])
    sale = n.math("MULTIPLY", i["Force"], I["Sale"])
    vc = n._n("ShaderNodeVertexColor")
    vc.layer_name = COUCHE
    sep = n._n("ShaderNodeSeparateColor")
    n._l(vc.outputs["Color"], sep.inputs[0])
    grain = n.math("ADD", n.math("MULTIPLY", i["Bruit"], 0.75), n.math("MULTIPLY", n.math("SUBTRACT", 1.0, i["Hauteur"]), 0.25))
    prev, rug = i["Couleur"], i["Rugosite"]
    # G saleté des creux : brune, mate ; B humidité : plus sombre, un peu plus lisse ; R usure : la matière nue apparaît
    for canal, teinte, part, dr, lo in ((1, (0.42, 0.38, 0.32), 0.85, 0.12, 0.30), (2, (0.40, 0.385, 0.36), 0.88, -0.36, 0.42)):
        m = n.math("MULTIPLY", sep.outputs[canal], n.math("MULTIPLY", sale, part))
        x = n.math("ADD", m, n.math("MULTIPLY", n.math("SUBTRACT", grain, 0.5), 0.55 if canal == 1 else 0.62))      # la hauteur d'eau commande, le bruit ne fait qu'onduler son bord
        f = n.math("MULTIPLY", n.pas(x, lo, 0.95 if canal == 1 else 0.80), n.math("MULTIPLY", n.pas(m, 0.03, 0.35), part))
        if canal == 2:                                                   # auréole de sel au bord de la tache humide
            sel = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(x, 0.26, 0.40), n.math("SUBTRACT", 1.0, n.pas(x, 0.40, 0.56))), n.math("MULTIPLY", m, i["Sel"]), borne=True)
            prev = n.mix(sel, prev, (0.70, 0.67, 0.60))
        prev = n.mix(f, prev, n.mix(1.0, prev, teinte, "MULTIPLY"))
        rug = n.math("ADD", rug, n.math("MULTIPLY", f, dr), borne=True)
    m = n.math("MULTIPLY", sep.outputs[0], force)
    # la peinture s'écaille net : bord franc, tenu par le relief de la matière
    f = n.pas(n.math("ADD", n.math("ADD", m, n.math("MULTIPLY", n.math("SUBTRACT", i["Bruit"], 0.5), 1.1)), n.math("MULTIPLY", n.math("SUBTRACT", 0.5, i["Hauteur"]), 0.35)), 0.74, 0.79)
    prev = n.mix(f, prev, i["Usure nue"])
    rug = n.mixf(f, rug, i["Usure rugosite"])
    # poussière claire et mate sur ce qui regarde le ciel
    geo = n._n("ShaderNodeNewGeometry")
    xyz = n._n("ShaderNodeSeparateXYZ")
    n._l(geo.outputs["Normal"], xyz.inputs[0])
    d = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(xyz.outputs[2], 0.35, 0.95), n.pas(i["Bruit"], 0.25, 0.70)), n.math("MULTIPLY", i["Poussiere"], I["Sale douce"]))
    prev = n.mix(d, prev, (0.46, 0.40, 0.31))
    rug = n.mixf(d, rug, 0.92)
    n._l(prev, z.inputs["Couleur"])
    n._l(rug, z.inputs["Rugosite"])
    return g


def usure_piece():
    """Usure des pièces (le mur garde la sienne). Chaque effet a une cause et son réglage par sorte de matière.

    R usure -> la peinture part net et montre la photo du dessous (rouille, bois gris, mortier), cernée d'une tache ; G creux -> crasse brune ;
    B eau -> matière plus sombre, bord fondu ; ce qui regarde le ciel -> film de poussière presque uni, jamais en taches.
    """
    return commun("UsurePiece", _usure_piece)


def _usure_piece():
    g, a, z = _groupe("UsurePiece", [("Couleur", "Color", (0.5, 0.5, 0.5, 1)), ("Rugosite", "Float", 0.7), ("Hauteur", "Float", 0.5), ("Bruit", "Float", 0.5), ("Grain", "Float", 0.5), ("Voile", "Float", 0.5), ("Dessous", "Color", (0.30, 0.24, 0.18, 1)), ("Dessous rugosite", "Float", 0.8),
                                     ("Plaques", "Float", 0.0), ("Plaques douces", "Float", 0.0), ("Craquelures", "Float", 0.0), ("Arete", "Float", 0.0), ("Arete large", "Float", 0.0), ("Frotte", "Float", 0.0), ("Sous-couche", "Color", (0.5, 0.5, 0.5, 1)), ("Part sous-couche", "Float", 0.0), ("Satine", "Float", 0.0), ("Jonction", "Float", 0.0), ("Bas", "Float", 1.0), ("Trace", "Float", 0.0), ("Place", "Float", 0.0), ("Trainee", "Float", 0.0),
                                     ("Ecaille", "Float", 0.6), ("Halo", "Float", 0.0), ("Crasse", "Float", 0.6), ("Humide", "Float", 0.6), ("Poussiere", "Float", 0.2)], [("Couleur", "Color"), ("Rugosite", "Float"), ("Peinture", "Float"), ("Epaisseur", "Float")])
    n, i = N(g), a.outputs
    I = grp(n, intensite()).outputs                                        # réglage de l'objet, de 0 à 1
    ecaille = n.math("MULTIPLY", i["Ecaille"], I["Force"])
    vc = n._n("ShaderNodeVertexColor")
    vc.layer_name = COUCHE
    sep = n._n("ShaderNodeSeparateColor")
    n._l(vc.outputs["Color"], sep.inputs[0])
    prev, rug = i["Couleur"], i["Rugosite"]
    br = n.mixf(0.45, i["Bruit"], i["Grain"])
    geo = n._n("ShaderNodeNewGeometry")
    xyz = n._n("ShaderNodeSeparateXYZ")
    n._l(geo.outputs["Normal"], xyz.inputs[0])
    ciel = n.pas(xyz.outputs[2], 0.15, 0.85)
    # part de la surface où la peinture est partie : les arêtes d'abord, puis là où la main, le pied et l'eau passent (R des points), quelques zones fatiguées
    zone, use = n.pas(i["Bruit"], 0.34, 0.72), sep.outputs[0]
    p = n.math("ADD", n.math("MULTIPLY", i["Arete"], n.math("ADD", 0.20, n.math("MULTIPLY", zone, 0.75))), n.math("MULTIPLY", i["Arete large"], n.math("MULTIPLY", zone, 0.38)))
    # chaque trace a une cause : rien ou presque au milieu d'une face saine ; l'eau du bas et les angles où elle dort (jonctions du fer) attaquent d'abord
    p = n.math("ADD", p, n.math("MULTIPLY", n.pas(i["Bruit"], 0.80, 1.0), 0.02))
    p = n.math("ADD", p, n.math("MULTIPLY", i["Trace"], n.mixf(zone, 0.02, 0.15)))      # là où l'eau file toujours, la peinture lâche : la tache et sa coulure vont ensemble
    p = n.math("ADD", p, n.math("MULTIPLY", n.math("MULTIPLY", n.pas(sep.outputs[2], 0.30, 0.95), i["Bas"]), n.mixf(zone, 0.08, 0.42)))
    p = n.math("ADD", p, n.math("MULTIPLY", n.math("MULTIPLY", n.pas(sep.outputs[1], 0.28, 0.85), n.mixf(zone, 0.35, 1.0)), i["Jonction"]))
    p = n.math("ADD", p, n.math("MULTIPLY", n.pas(use, 0.40, 0.95), n.mixf(zone, 0.30, 0.75)))
    p = n.math("ADD", p, n.math("MULTIPLY", ciel, n.math("MULTIPLY", zone, 0.16)))
    p = n.math("ADD", p, n.math("MULTIPLY", I["Plus"], n.mixf(zone, 0.0, 0.20)))      # très usé : les zones fatiguées gagnent le milieu des faces
    p = n.math("MULTIPLY", p, ecaille, borne=True)
    # bord franc à toute distance : on compare l'image des plaques à la part voulue, on n'agrandit jamais un dessin de peinture
    dur = n.math("ADD", i["Plaques"], n.math("MULTIPLY", n.math("SUBTRACT", 0.5, i["Hauteur"]), 0.05))
    s0 = n.math("SUBTRACT", 1.004, p)
    f = n.pas(dur, s0, n.math("ADD", s0, 0.012))
    fp = n.pas(i["Place"], I["Seuil"], n.math("ADD", I["Seuil"], 0.05))      # carte _Usure de la matière : carreaux, soudures, objets scannés
    f = n.math("MAXIMUM", f, fp)
    ps = n.math("ADD", p, n.math("MULTIPLY", n.pas(p, 0.02, 0.25), n.mixf(i["Grain"], 0.03, 0.20)))
    s1 = n.math("SUBTRACT", 1.004, ps)
    f2 = n.math("MULTIPLY", n.pas(dur, s1, n.math("ADD", s1, 0.012)), i["Part sous-couche"])
    h = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(i["Plaques douces"], n.math("SUBTRACT", s0, 0.30), s0), n.pas(p, 0.03, 0.22)), n.math("MULTIPLY", i["Halo"], n.math("SUBTRACT", 1.0, f)))
    h = n.math("POWER", h, 0.62)                                         # la tache s'étale à deux ou trois centimètres, puis s'efface
    prev = n.mix(h, prev, n.mix(0.42, n.mix(1.0, prev, (0.80, 0.52, 0.32), "MULTIPLY"), (0.150, 0.078, 0.040)))      # tache brune autour de l'éclat : elle se voit aussi sur du fer noir
    rug = n.math("ADD", rug, n.math("MULTIPLY", h, 0.22), borne=True)
    # la peinture elle-même : satinée à l'abri, farineuse et pâlie au soleil, lustrée où l'on touche, craquelée près des éclats
    farine = n.math("MULTIPLY", n.math("ADD", n.pas(n.mixf(0.18, i["Voile"], i["Grain"]), 0.0, 1.0), n.math("MULTIPLY", ciel, 0.4)), i["Satine"], borne=True)
    vecu = n.mixf(I["Base"], 0.40, 1.0)                                  # à 0 : propre, mais pas neuf      # voile flou : jamais de taches à bord net
    prev = n.mix(n.math("MULTIPLY", farine, n.math("MULTIPLY", vecu, 0.07)), prev, n.mix(0.16, n.mix(1.0, prev, (1.22, 1.20, 1.16), "MULTIPLY"), (0.60, 0.60, 0.58)))
    rug = n.math("MAXIMUM", n.math("ADD", rug, n.math("MULTIPLY", n.math("SUBTRACT", farine, 0.46), n.math("MULTIPLY", vecu, 0.16)), borne=True), n.mixf(i["Satine"], 0.0, 0.20))      # du satiné encore brillant au mat brûlé par le soleil
    main = n.math("MULTIPLY", n.math("ADD", n.pas(use, 0.45, 0.80), n.math("MULTIPLY", i["Frotte"], 0.6)), i["Satine"], borne=True)
    rug = n.math("SUBTRACT", rug, n.math("MULTIPLY", main, 0.26), borne=True)
    prev = n.mix(n.math("MULTIPLY", n.math("MULTIPLY", i["Craquelures"], n.pas(p, 0.04, 0.30)), 0.55), prev, n.mix(1.0, prev, (0.42, 0.38, 0.34), "MULTIPLY"))
    # coulure : elle part toujours d'une plaque de rouille placée au-dessus, l'eau l'a tirée vers le bas en filets
    dessus = n.pas(i["Trainee"], n.math("SUBTRACT", s0, 0.13), n.math("ADD", s0, 0.03))      # bord fondu : une teinte lavée, pas une écaille
    file = n.mixf(n.pas(i["Trace"], 0.05, 0.55), 0.16, 1.0)                # l'eau suit ses filets
    tr = n.math("MULTIPLY", n.math("MULTIPLY", dessus, n.pas(p, 0.02, 0.16)), n.math("MULTIPLY", file, n.math("MULTIPLY", n.math("SUBTRACT", 1.0, f), 0.85)), borne=True)
    prev = n.mix(tr, prev, n.mix(0.55, n.mix(1.0, prev, (0.62, 0.36, 0.19), "MULTIPLY"), (0.165, 0.070, 0.028)))
    rug = n.math("ADD", rug, n.math("MULTIPLY", tr, 0.20), borne=True)
    prev = n.mix(f2, prev, i["Sous-couche"])
    rug = n.mixf(f2, rug, 0.80)
    coeur = n.math("MULTIPLY", n.pas(i["Plaques douces"], n.mixf(0.08, s0, 1.0), n.mixf(0.62, s0, 1.0)), n.math("MULTIPLY", i["Halo"], 0.85), borne=True)      # rouille ancienne au cœur de la plaque : brun sombre ; fraîche au bord : orangée
    prev = n.mix(f, prev, n.mix(coeur, i["Dessous"], n.mix(1.0, i["Dessous"], (0.52, 0.47, 0.50), "MULTIPLY")))
    rug = n.mixf(f, rug, n.math("SUBTRACT", i["Dessous rugosite"], n.math("MULTIPLY", i["Frotte"], 0.22)))
    # crasse des creux
    m = n.math("MULTIPLY", sep.outputs[1], n.math("MULTIPLY", i["Crasse"], I["Sale"]))
    c = n.math("MULTIPLY", n.pas(n.math("ADD", m, n.math("MULTIPLY", n.math("SUBTRACT", br, 0.5), 0.26)), 0.05, 0.95), n.pas(m, 0.02, 0.30))
    prev = n.mix(c, prev, n.mix(1.0, prev, (0.36, 0.32, 0.26), "MULTIPLY"))
    rug = n.math("ADD", rug, n.math("MULTIPLY", c, 0.14), borne=True)
    # eau et éclaboussures en bas
    m = n.math("MULTIPLY", sep.outputs[2], n.math("MULTIPLY", i["Humide"], I["Sale"]))
    c = n.math("MULTIPLY", n.pas(n.math("ADD", m, n.math("MULTIPLY", n.math("SUBTRACT", br, 0.5), 0.34)), 0.16, 0.95), n.pas(m, 0.02, 0.30))      # une bande qui monte du sol, à peine ondulée : trop de bruit la découpait en nuages
    prev = n.mix(c, prev, n.mix(1.0, prev, (0.44, 0.40, 0.34), "MULTIPLY"))
    # film de poussière
    d = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(xyz.outputs[2], 0.30, 0.95), n.mixf(i["Bruit"], 0.6, 1.0)), n.math("MULTIPLY", i["Poussiere"], I["Sale"]))
    prev = n.mix(d, prev, (0.33, 0.285, 0.215))
    rug = n.mixf(n.math("MULTIPLY", d, 1.8, borne=True), rug, 0.92)
    n._l(prev, z.inputs["Couleur"])
    n._l(rug, z.inputs["Rugosite"])
    n._l(n.math("SUBTRACT", 1.0, f), z.inputs["Peinture"])
    # épaisseur de la peinture : elle se soulève un peu au bord de l'éclat, puis tombe sur la matière du dessous
    pd = i["Plaques douces"]
    marche = lambda s: n.pas(pd, n.math("SUBTRACT", s, 0.020), n.math("ADD", s, 0.045))
    levre = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(pd, n.math("SUBTRACT", s0, 0.13), n.math("SUBTRACT", s0, 0.02)), n.pas(p, 0.03, 0.15)), n.mixf(i["Grain"], 0.0, 0.55))
    e = n.math("SUBTRACT", n.math("ADD", 0.70, n.math("MULTIPLY", levre, 0.6)), n.math("ADD", n.math("MULTIPLY", marche(s0), 0.70), n.math("MULTIPLY", n.math("MULTIPLY", marche(s1), i["Part sous-couche"]), 0.30)))
    e = n.math("SUBTRACT", e, n.math("MULTIPLY", n.math("MULTIPLY", i["Craquelures"], n.pas(p, 0.04, 0.30)), 0.22))
    e = n.math("SUBTRACT", e, n.math("MULTIPLY", fp, 0.70))
    n._l(n.math("MULTIPLY", e, n.pas(ecaille, 0.0, 0.15)), z.inputs["Epaisseur"])
    return g


# --------------------------------------------------------------------------- #
def fiche(nom, dossier="Matieres"):
    return json.load(open(os.path.join(RACINE, dossier, nom, "fiche.json"), encoding="utf-8"))


def img(nom, carte, k2=False, dossier="Matieres"):
    d = os.path.join(RACINE, dossier, nom, "2K" if k2 else "")
    for e in ("jpg", "png", "2.jpg", "2.png"):
        p = os.path.join(d, f"{nom}_{carte}.{e}") if len(e) == 3 else os.path.join(RACINE, dossier, nom, "2K", f"{nom}_{carte}.{e[2:]}")    # matière livrée seulement en 2K
        if os.path.exists(p):
            i = bpy.data.images.load(p, check_existing=True)
            i.colorspace_settings.name = "sRGB" if carte == "Couleur" else "Non-Color"
            return i


class Lecture:
    """Les cartes d'une matière, posées sur l'UV en mètres. repete=True : deux tirages mélangés par une image de bruit."""

    def __init__(self, n, nom, k2=False, repete=False, echelle=1.0, dossier="Matieres", bruit=None, decal=(0.0, 0.0)):
        f = fiche(nom, dossier)
        self.f, self.n, t = f, n, f["taille_m"][0] * echelle
        ty = f["taille_m"][1] * echelle
        uv = n._n("ShaderNodeUVMap")
        uv.uv_map = "UVMap"
        self.t, self.v = {}, []
        for dx, dy in ((decal[0], decal[1]),) + (((decal[0] + 0.37, decal[1] + 0.61),) if repete else ()):
            m = n._n("ShaderNodeMapping")
            m.inputs["Scale"].default_value = (1 / t, 1 / ty, 1)
            m.inputs["Location"].default_value = (dx, dy, 0)
            n._l(uv.outputs[0], m.inputs[0])
            self.v.append(m.outputs[0])
        self.bruit, self.k2, self.nom, self.dossier = bruit, k2, nom, dossier

    def _tex(self, carte, v):
        i = img(self.nom, carte, self.k2, self.dossier)
        if i is None:
            return None
        t = self.n._n("ShaderNodeTexImage")
        t.image, t.label = i, carte
        self.n._l(v, t.inputs[0])
        return t.outputs[0]

    def __call__(self, carte):
        if carte not in self.t:
            a = self._tex(carte, self.v[0])
            if a is not None and len(self.v) > 1:
                a = self.n.mix(self.bruit, a, self._tex(carte, self.v[1]))
            self.t[carte] = a
        return self.t[carte]


def bruit(n, echelle=6.0, k2=True, canal=0, fil=1.0, carte="UVMap"):
    """Image de bruit commune (masque de mélange), en Non-Color."""
    uv = n._n("ShaderNodeUVMap")
    uv.uv_map = carte
    m = n._n("ShaderNodeMapping")
    m.inputs["Scale"].default_value = (1 / echelle, fil / echelle, 1)
    n._l(uv.outputs[0], m.inputs[0])
    t = n._n("ShaderNodeTexImage")
    p = os.path.join(RACINE, "Matieres", "_Bruit", "Bruit.png")
    t.image = bpy.data.images.load(p, check_existing=True)
    t.image.colorspace_settings.name = "Non-Color"
    n._l(m.outputs[0], t.inputs[0])
    s = n._n("ShaderNodeSeparateColor")
    n._l(t.outputs[0], s.inputs[0])
    return s.outputs[canal]


UV2 = "UVUsure"                                                          # le long du fil, puis autour : la peinture écaillée passe d'une face à l'autre sans coupure


def champ(n, fil=1.0, taille=0.5):
    """(plaques de peinture qui tombent, les mêmes adoucies, craquelures) : image commune, lue sur la seconde carte UV. fil : allongé dans le sens du bois."""
    uv = n._n("ShaderNodeUVMap")
    uv.uv_map = UV2
    m = n._n("ShaderNodeMapping")
    m.inputs["Scale"].default_value = (1 / (taille * fil), 1 / taille, 1)
    n._l(uv.outputs[0], m.inputs[0])
    t = n._n("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(RACINE, "Matieres", "_Bruit", "Ecaille.png"), check_existing=True)
    t.image.colorspace_settings.name = "Non-Color"
    n._l(m.outputs[0], t.inputs[0])
    s = n._n("ShaderNodeSeparateColor")
    n._l(t.outputs[0], s.inputs[0])
    return tuple(s.outputs[k] for k in range(3))


UVHAUT = "UVHaut"                                                        # où monter, dans la carte d'usure, pour trouver ce qui est au-dessus
VENT = "Vent"                                                             # couleurs réservées au vent : rouge = liberté de mouvement, vert = décalage du morceau
UVTISSU = "UVTissu"                                                       # place de la toile dans la carte d'épaisseur commune


def trainees(n, taille):
    """Coulure de rouille : la plus forte plaque au-dessus de ce point, jusqu'à 24 cm. Elle faiblit en descendant, donc une petite tache coule peu et une grosse coule loin."""
    a, b = n._n("ShaderNodeUVMap"), n._n("ShaderNodeUVMap")
    a.uv_map, b.uv_map = UV2, UVHAUT
    r = None
    for d in (0.012, 0.028, 0.048, 0.074, 0.106, 0.146, 0.192, 0.240):
        s, o = n._n("ShaderNodeVectorMath"), n._n("ShaderNodeVectorMath")
        s.operation, o.operation = "MULTIPLY_ADD", "SCALE"
        n._l(b.outputs[0], s.inputs[0])
        s.inputs[1].default_value = (d, d, 0)
        n._l(a.outputs[0], s.inputs[2])
        n._l(s.outputs[0], o.inputs[0])
        o.inputs["Scale"].default_value = 1 / taille
        t = n._n("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(RACINE, "Matieres", "_Bruit", "Ecaille.png"), check_existing=True)
        t.image.colorspace_settings.name = "Non-Color"
        n._l(o.outputs[0], t.inputs[0])
        c = n._n("ShaderNodeSeparateColor")
        n._l(t.outputs[0], c.inputs[0])
        v = n.math("SUBTRACT", c.outputs[1], 0.36 * d)
        r = v if r is None else n.math("MAXIMUM", r, v)
    return r


def bords(n):
    """(tout près de l'arête, large, frottée) : une image pour toutes les trim sheets, même grille."""
    uv = n._n("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    m = n._n("ShaderNodeMapping")
    m.inputs["Scale"].default_value = (0.25, 0.25, 1)
    n._l(uv.outputs[0], m.inputs[0])
    t = n._n("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(RACINE, "Trims", "_Bord", "Bord.png"), check_existing=True)
    t.image.colorspace_settings.name = "Non-Color"
    n._l(m.outputs[0], t.inputs[0])
    s = n._n("ShaderNodeSeparateColor")
    n._l(t.outputs[0], s.inputs[0])
    return tuple(s.outputs[k] for k in range(3))


def coulures(n, trim=False, vitre=False):
    """Traînées de pluie et salissures larges des grands panneaux lisses : image de bruit étirée vers le bas, prise dans le repère de l'objet (un panneau plat n'a pas de points où peindre un masque)."""
    tc, sp = n._n("ShaderNodeTexCoord"), n._n("ShaderNodeSeparateXYZ")
    n._l(tc.outputs["Object"], sp.inputs[0])
    x = n.math("ADD", sp.outputs[0], n.math("MULTIPLY", sp.outputs[1], 0.83))
    co = n._n("ShaderNodeCombineXYZ")                                    # l'eau dévie en descendant : les filets ondulent, jamais une bande tracée à la règle
    n._l(n.math("DIVIDE", x, 0.55), co.inputs[0])
    n._l(n.math("DIVIDE", sp.outputs[2], 3.6 if vitre else 1.9), co.inputs[1])      # la déviation change lentement en descendant : trop vive, le filet se replie en nuage
    t = n._n("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(RACINE, "Matieres", "_Bruit", "Bruit.png"), check_existing=True)
    t.image.colorspace_settings.name = "Non-Color"
    n._l(co.outputs[0], t.inputs[0])
    devie = n._n("ShaderNodeSeparateColor")
    n._l(t.outputs[0], devie.inputs[0])
    x = n.math("ADD", x, n.math("MULTIPLY", n.math("SUBTRACT", devie.outputs[0], 0.5), 0.022 if vitre else 0.055))
    r = []
    for e, fil, canal in ((0.62, 0.30, 1), (0.40 if vitre else 0.85, 0.045, 0), (0.17 if vitre else 0.34, 0.030, 2)):
        co = n._n("ShaderNodeCombineXYZ")
        n._l(n.math("DIVIDE", x, e), co.inputs[0])
        n._l(n.math("MULTIPLY", sp.outputs[2], fil / e), co.inputs[1])
        t = n._n("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(RACINE, "Matieres", "_Bruit", "Bruit.png"), check_existing=True)
        t.image.colorspace_settings.name = "Non-Color"
        n._l(co.outputs[0], t.inputs[0])
        s = n._n("ShaderNodeSeparateColor")
        n._l(t.outputs[0], s.inputs[0])
        r.append(s.outputs[canal])
    geo, nz = n._n("ShaderNodeNewGeometry"), n._n("ShaderNodeSeparateXYZ")
    n._l(geo.outputs["Normal"], nz.inputs[0])
    droit = n.math("SUBTRACT", 1.0, n.pas(n.math("ABSOLUTE", nz.outputs[2]), 0.25, 0.75))
    voile = n.math("MULTIPLY", n.pas(r[0], 0.15, 1.0), droit)              # voile large, sans bord
    filets = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(n.mixf(0.45, r[1], r[2]), 0.42, 0.95), n.mixf(voile, 0.25, 1.0)), droit)      # filets fins, plus ou moins longs
    filets = n.math("MULTIPLY", filets, n.mixf(n.pas(devie.outputs[2], 0.30, 0.68), 0.25, 1.0))      # et ils s'interrompent
    if trim:                                                              # bandes étroites d'une trim sheet (barreau, lisse, rebord) : trop fines pour porter un filet
        import bandes
        uv, su = n._n("ShaderNodeUVMap"), n._n("ShaderNodeSeparateXYZ")
        uv.uv_map = "UVMap"
        n._l(uv.outputs[0], su.inputs[0])
        v = n.math("MULTIPLY", n.math("FRACT", n.math("MULTIPLY", su.outputs[1], 0.25)), 4.0)
        large = n.math("GREATER_THAN", v, bandes.PLEIN[0] - 0.004)
        voile, filets = n.math("MULTIPLY", voile, large), n.math("MULTIPLY", filets, large)
    return voile, filets


def mat(nom):
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    nt = m.node_tree
    b = next(x for x in nt.nodes if x.type == "BSDF_PRINCIPLED")
    o = next(x for x in nt.nodes if x.type == "OUTPUT_MATERIAL")
    b.location, o.location = (1000, 0), (1300, 0)
    return m, N(nt), b, o


def grp(n, g):
    x = n._n("ShaderNodeGroup")
    x.node_tree = g
    return x


def chute(n, alpha, k2=False):
    """Distance (mm) au bord des plaques tombées, depuis l'alpha des points et le champ de cassure."""
    uv = n._n("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    m = n._n("ShaderNodeMapping")
    m.inputs["Scale"].default_value = (0.5, 0.5, 1)
    n._l(uv.outputs[0], m.inputs[0])
    t = n._n("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(RACINE, "Matieres", "_Bruit", "Cassure.png"), check_existing=True)
    t.image.colorspace_settings.name = "Non-Color"
    n._l(m.outputs[0], t.inputs[0])
    s = n._n("ShaderNodeSeparateColor")
    n._l(t.outputs[0], s.inputs[0])
    grand = n.math("SUBTRACT", n.math("MULTIPLY", s.outputs[0], 300.0), n.math("SUBTRACT", n.math("MULTIPLY", alpha, 290.0), 30.0))
    # petits éclats autour des plaques, seulement là où l'enduit fatigue
    pres = n.math("SUBTRACT", 1.0, n.pas(grand, 8.0, 75.0))              # à moins de 7 cm d'une plaque tombée
    r = n.math("MULTIPLY", n.math("MULTIPLY", pres, n.pas(s.outputs[2], 0.50, 0.75)), 52.0)
    petit = n.math("ADD", n.math("SUBTRACT", n.math("MULTIPLY", s.outputs[1], 60.0), r), 38.0)      # sans rayon : jamais sous la tranche
    return n.math("MINIMUM", grand, petit)


def mur(nom, haut, bas, teinte=None, epaisseur=16.0, tranche=13.0, tranche_teinte=(0.64, 0.60, 0.53), deplacement=False, k2=False, force=1.0):
    """Mur de La Goulette : `haut` tombe par endroits et laisse voir `bas`. Alpha des points = enduit tombé, affiné par une image de bruit."""
    m, n, b, o = mat(nom)
    br = bruit(n, 7.3)
    rep = n.pas(br, 0.38, 0.62)
    H, B = Lecture(n, haut, k2, True, bruit=rep), Lecture(n, bas, k2, False)
    g = grp(n, melange_hauteur())
    I = grp(n, intensite()).outputs
    q = Lecture(n, "Enduit_Propre", True)                                 # à 0 l'enduit est entier et propre ; l'enduit fatigué est son usure
    fatigue = n.pas(n.math("SUBTRACT", n.math("MULTIPLY", I["Base"], 1.6), br), 0.0, 0.6)
    hc = {k: n.mix(fatigue, q(k), H(k)) for k in ("Couleur", "Normal", "Rugosite", "Occlusion")}
    c = hc["Couleur"]
    if teinte:
        l = n.mix(1.0, c, teinte, "MULTIPLY")
        c = n.mix(H("Teinte"), c, l) if H("Teinte") else l
    # variation de teinte sur 5 à 15 m
    v = bruit(n, 13.0, canal=1)
    c = n.mix(1.0, c, n.mix(v, (0.86, 0.84, 0.80), (1.08, 1.07, 1.05)), "MULTIPLY")
    for p, L, col in (("Haut", H, c), ("Bas", B, B("Couleur"))):
        n._l(col, g.inputs[p + " Couleur"])
        for k in ("Normal", "Rugosite", "Occlusion", "Hauteur"):
            n._l(hc[k] if p == "Haut" and k in hc else L(k), g.inputs[f"{p} {k}"])
        g.inputs[p + " Profondeur mm"].default_value = L.f["profondeur_mm"]
    vc = n._n("ShaderNodeVertexColor")
    vc.layer_name = COUCHE
    n._l(chute(n, n.math("MULTIPLY", vc.outputs["Alpha"], n.math("MULTIPLY_ADD", I["Plus"], 0.35, I["Base"]), borne=True), k2), g.inputs["Distance mm"])
    g.inputs["Epaisseur mm"].default_value, g.inputs["Tranche mm"].default_value = epaisseur, tranche
    g.inputs["Tranche couleur"].default_value = (*tranche_teinte, 1)
    n._l(bruit(n, 1.9, canal=2), g.inputs["Bruit"])
    oc = n.math("MULTIPLY", g.outputs["Occlusion"], 1.0)
    oc.node.label = "Occlusion finale"
    u = grp(n, usure())
    n._l(g.outputs["Couleur"], u.inputs["Couleur"])
    n._l(g.outputs["Rugosite"], u.inputs["Rugosite"])
    n._l(H("Hauteur"), u.inputs["Hauteur"])
    n._l(n.mixf(0.52, bruit(n, 2.1, canal=0), bruit(n, 0.53, canal=2)), u.inputs["Bruit"])       # grandes taches cassées par un grain fin
    u.inputs["Force"].default_value = force
    n._l(u.outputs["Couleur"], b.inputs["Base Color"])
    n._l(u.outputs["Rugosite"], b.inputs["Roughness"])
    n._l(g.outputs["Normal"], b.inputs["Normal"])
    if deplacement:
        d = n._n("ShaderNodeDisplacement")
        d.inputs["Midlevel"].default_value, d.inputs["Scale"].default_value = 0.0, 1.0
        n._l(g.outputs["Hauteur m"], d.inputs["Height"])
        n._l(d.outputs[0], o.inputs["Displacement"])
        m.displacement_method = "BOTH"
        # la vraie géométrie porte déjà la tranche : la normale d'image reste pour le grain
    return m


# --------------------------------------------------------------------------- #
def matiere_decals(k2=True, fort=False):
    """Une seule matière pour toutes les décalcomanies de mur (atlas commun)."""
    nom = "Decals_Tole" if fort else "Decals_Mur"                          # sur la tôle, les coulures sont petites : même image, opacité relevée
    m = bpy.data.materials.get(nom)
    if m:
        return m
    m, n, b, o = mat(nom)
    L = Lecture(n, "Decals_Mur", k2, dossier="Trims")
    n._l(L("Couleur"), b.inputs["Base Color"])
    n._l(L("Rugosite"), b.inputs["Roughness"])
    op = n.math("MULTIPLY", n.math("POWER", L("Opacite"), 0.80), 1.25, borne=True) if fort else L("Opacite")
    n._l(n.math("MULTIPLY", op, grp(n, intensite()).outputs["Douce"], borne=True), b.inputs["Alpha"])      # traces sur le mur : elles suivent l'usure de la pièce
    x = n._n("ShaderNodeNormalMap")
    x.inputs["Strength"].default_value = 0.12 if fort else 1.0            # une coulure de rouille est une tache : pas d'épaisseur sur la tôle
    n._l(L("Normal"), x.inputs["Color"])
    n._l(x.outputs[0], b.inputs["Normal"])
    return m


def decal(zone, origine, axe_u=(1, 0, 0), axe_v=(0, 0, 1), ech=1.0, longueur=None, miroir=False, dec_u=0.0, nom=None, largeur=None, hauteur=None, gauche=0.0, etire=1.0, etire_v=1.0):
    """Quadrilatère d'une décalcomanie. origine : coin bas gauche. longueur : pour les bandes sans fin (éclaboussures, sable).
    largeur, hauteur : ne garder qu'un morceau (depuis la gauche et le haut)."""
    import decals_zones as dz
    from mathutils import Vector
    x0, y0, x1, y1 = dz.ZONES[zone]
    e = 0.003
    w = longueur if longueur else (largeur or (x1 - x0) - 2 * e)
    h = hauteur or (y1 - y0) - 2 * e
    u0, u1 = (dec_u, dec_u + w) if longueur else (x0 + e + gauche, x0 + e + gauche + w)
    v1 = dz.TAILLE - y0 - e
    v0 = v1 - h
    if miroir:
        u0, u1 = u1, u0
    O, U, V = Vector(origine), Vector(axe_u), Vector(axe_v)
    P = [O, O + U * w * ech * etire, O + U * w * ech * etire + V * h * ech * etire_v, O + V * h * ech * etire_v]
    me = bpy.data.meshes.new(nom or "Decal_" + zone)
    me.from_pydata(P, [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(name="UVMap")
    for i, c in enumerate(((u0, v0), (u1, v0), (u1, v1), (u0, v1))):
        uv.data[i].uv = c
    me.materials.append(matiere_decals())
    o = bpy.data.objects.new(me.name, me)
    regler(o)
    return o
