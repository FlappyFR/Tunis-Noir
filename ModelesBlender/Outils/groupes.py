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


def n_gris(n, v):
    c = n._n("ShaderNodeCombineColor")
    for k in range(3):
        n._l(v, c.inputs[k])
    return c.outputs[0]


def usure():
    """Saleté et usure pilotées par la couleur des points, cassées par une image de bruit et par la hauteur de la matière."""
    g = bpy.data.node_groups.get("Usure")
    if g:
        return g
    g, a, z = _groupe("Usure", [("Couleur", "Color", (0.5, 0.5, 0.5, 1)), ("Rugosite", "Float", 0.7), ("Hauteur", "Float", 0.5), ("Bruit", "Float", 0.5), ("Force", "Float", 1.0), ("Usure nue", "Color", (0.30, 0.24, 0.18, 1)), ("Usure rugosite", "Float", 0.55), ("Poussiere", "Float", 0.0), ("Sel", "Float", 1.0)],
                      [("Couleur", "Color"), ("Rugosite", "Float")])
    n, i = N(g), a.outputs
    vc = n._n("ShaderNodeVertexColor")
    vc.layer_name = COUCHE
    sep = n._n("ShaderNodeSeparateColor")
    n._l(vc.outputs["Color"], sep.inputs[0])
    grain = n.math("ADD", n.math("MULTIPLY", i["Bruit"], 0.75), n.math("MULTIPLY", n.math("SUBTRACT", 1.0, i["Hauteur"]), 0.25))
    prev, rug = i["Couleur"], i["Rugosite"]
    # G saleté des creux : brune, mate ; B humidité : plus sombre, un peu plus lisse ; R usure : la matière nue apparaît
    for canal, teinte, force, dr, lo in ((1, (0.42, 0.38, 0.32), 0.85, 0.12, 0.30), (2, (0.40, 0.385, 0.36), 0.88, -0.36, 0.42)):
        m = n.math("MULTIPLY", sep.outputs[canal], i["Force"])
        x = n.math("ADD", m, n.math("MULTIPLY", n.math("SUBTRACT", grain, 0.5), 1.0 if canal == 1 else 1.9))
        f = n.math("MULTIPLY", n.pas(x, lo, 0.95 if canal == 1 else 0.80), n.math("MULTIPLY", n.pas(m, 0.03, 0.35), force))
        if canal == 2:                                                   # auréole de sel au bord de la tache humide
            sel = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(x, 0.26, 0.40), n.math("SUBTRACT", 1.0, n.pas(x, 0.40, 0.56))), n.math("MULTIPLY", m, i["Sel"]), borne=True)
            prev = n.mix(sel, prev, (0.70, 0.67, 0.60))
        prev = n.mix(f, prev, n.mix(1.0, prev, teinte, "MULTIPLY"))
        rug = n.math("ADD", rug, n.math("MULTIPLY", f, dr), borne=True)
    m = n.math("MULTIPLY", sep.outputs[0], i["Force"])
    # la peinture s'écaille net : bord franc, tenu par le relief de la matière
    f = n.pas(n.math("ADD", n.math("ADD", m, n.math("MULTIPLY", n.math("SUBTRACT", i["Bruit"], 0.5), 1.1)), n.math("MULTIPLY", n.math("SUBTRACT", 0.5, i["Hauteur"]), 0.35)), 0.74, 0.79)
    prev = n.mix(f, prev, i["Usure nue"])
    rug = n.mixf(f, rug, i["Usure rugosite"])
    # poussière claire et mate sur ce qui regarde le ciel
    geo = n._n("ShaderNodeNewGeometry")
    xyz = n._n("ShaderNodeSeparateXYZ")
    n._l(geo.outputs["Normal"], xyz.inputs[0])
    d = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(xyz.outputs[2], 0.35, 0.95), n.pas(i["Bruit"], 0.25, 0.70)), i["Poussiere"])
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
    g = bpy.data.node_groups.get("UsurePiece")
    if g:
        return g
    g, a, z = _groupe("UsurePiece", [("Couleur", "Color", (0.5, 0.5, 0.5, 1)), ("Rugosite", "Float", 0.7), ("Hauteur", "Float", 0.5), ("Bruit", "Float", 0.5), ("Grain", "Float", 0.5), ("Voile", "Float", 0.5), ("Dessous", "Color", (0.30, 0.24, 0.18, 1)), ("Dessous rugosite", "Float", 0.8),
                                     ("Plaques", "Float", 0.0), ("Plaques douces", "Float", 0.0), ("Craquelures", "Float", 0.0), ("Arete", "Float", 0.0), ("Arete large", "Float", 0.0), ("Frotte", "Float", 0.0), ("Sous-couche", "Color", (0.5, 0.5, 0.5, 1)), ("Part sous-couche", "Float", 0.0), ("Satine", "Float", 0.0),
                                     ("Ecaille", "Float", 0.6), ("Halo", "Float", 0.0), ("Crasse", "Float", 0.6), ("Humide", "Float", 0.6), ("Poussiere", "Float", 0.2)], [("Couleur", "Color"), ("Rugosite", "Float"), ("Peinture", "Float"), ("Epaisseur", "Float")])
    n, i = N(g), a.outputs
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
    p = n.math("ADD", p, n.math("MULTIPLY", n.pas(i["Bruit"], 0.66, 0.92), 0.34))
    p = n.math("ADD", p, n.math("MULTIPLY", n.pas(use, 0.40, 0.95), n.mixf(zone, 0.30, 0.75)))
    p = n.math("ADD", p, n.math("MULTIPLY", ciel, n.math("MULTIPLY", zone, 0.16)))
    p = n.math("MULTIPLY", p, i["Ecaille"], borne=True)
    # bord franc à toute distance : on compare l'image des plaques à la part voulue, on n'agrandit jamais un dessin de peinture
    dur = n.math("ADD", i["Plaques"], n.math("MULTIPLY", n.math("SUBTRACT", 0.5, i["Hauteur"]), 0.05))
    s0 = n.math("SUBTRACT", 1.004, p)
    f = n.pas(dur, s0, n.math("ADD", s0, 0.012))
    ps = n.math("ADD", p, n.math("MULTIPLY", n.pas(p, 0.02, 0.25), n.mixf(i["Grain"], 0.03, 0.20)))
    s1 = n.math("SUBTRACT", 1.004, ps)
    f2 = n.math("MULTIPLY", n.pas(dur, s1, n.math("ADD", s1, 0.012)), i["Part sous-couche"])
    h = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(i["Plaques douces"], n.math("SUBTRACT", s0, 0.30), s0), n.pas(p, 0.03, 0.22)), n.math("MULTIPLY", i["Halo"], n.math("SUBTRACT", 1.0, f)))
    prev = n.mix(h, prev, n.mix(1.0, prev, (0.80, 0.52, 0.32), "MULTIPLY"))
    # la peinture elle-même : satinée à l'abri, farineuse et pâlie au soleil, lustrée où l'on touche, craquelée près des éclats
    farine = n.math("MULTIPLY", n.math("ADD", n.pas(n.mixf(0.18, i["Voile"], i["Grain"]), 0.0, 1.0), n.math("MULTIPLY", ciel, 0.4)), i["Satine"], borne=True)      # voile flou : jamais de taches à bord net
    prev = n.mix(n.math("MULTIPLY", farine, 0.17), prev, n.mix(0.16, n.mix(1.0, prev, (1.22, 1.20, 1.16), "MULTIPLY"), (0.60, 0.60, 0.58)))
    rug = n.math("ADD", rug, n.math("MULTIPLY", n.math("SUBTRACT", farine, 0.42), 0.38), borne=True)
    main = n.math("MULTIPLY", n.math("ADD", n.pas(use, 0.45, 0.80), n.math("MULTIPLY", i["Frotte"], 0.6)), i["Satine"], borne=True)
    rug = n.math("SUBTRACT", rug, n.math("MULTIPLY", main, 0.20), borne=True)
    prev = n.mix(n.math("MULTIPLY", n.math("MULTIPLY", i["Craquelures"], n.pas(p, 0.04, 0.30)), 0.55), prev, n.mix(1.0, prev, (0.42, 0.38, 0.34), "MULTIPLY"))
    prev = n.mix(f2, prev, i["Sous-couche"])
    rug = n.mixf(f2, rug, 0.80)
    prev = n.mix(f, prev, i["Dessous"])
    rug = n.mixf(f, rug, n.math("SUBTRACT", i["Dessous rugosite"], n.math("MULTIPLY", i["Frotte"], 0.22)))
    # crasse des creux
    m = n.math("MULTIPLY", sep.outputs[1], i["Crasse"])
    c = n.math("MULTIPLY", n.pas(n.math("ADD", m, n.math("MULTIPLY", n.math("SUBTRACT", br, 0.5), 0.45)), 0.05, 0.95), n.pas(m, 0.02, 0.30))
    prev = n.mix(c, prev, n.mix(1.0, prev, (0.36, 0.32, 0.26), "MULTIPLY"))
    rug = n.math("ADD", rug, n.math("MULTIPLY", c, 0.14), borne=True)
    # eau et éclaboussures en bas
    m = n.math("MULTIPLY", sep.outputs[2], i["Humide"])
    c = n.math("MULTIPLY", n.pas(n.math("ADD", m, n.math("MULTIPLY", n.math("SUBTRACT", br, 0.5), 0.9)), 0.12, 0.95), n.pas(m, 0.02, 0.30))
    prev = n.mix(c, prev, n.mix(1.0, prev, (0.44, 0.40, 0.34), "MULTIPLY"))
    # film de poussière
    d = n.math("MULTIPLY", n.math("MULTIPLY", n.pas(xyz.outputs[2], 0.30, 0.95), n.mixf(i["Bruit"], 0.6, 1.0)), i["Poussiere"])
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
    n._l(n.math("MULTIPLY", e, n.pas(i["Ecaille"], 0.0, 0.15)), z.inputs["Epaisseur"])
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


def coulures(n):
    """Traînées de pluie et salissures larges des grands panneaux lisses : image de bruit étirée vers le bas, prise dans le repère de l'objet (un panneau plat n'a pas de points où peindre un masque)."""
    tc, sp = n._n("ShaderNodeTexCoord"), n._n("ShaderNodeSeparateXYZ")
    n._l(tc.outputs["Object"], sp.inputs[0])
    x = n.math("ADD", sp.outputs[0], n.math("MULTIPLY", sp.outputs[1], 0.83))
    r = []
    for e, fil, canal in ((0.50, 0.11, 1), (1.30, 0.55, 0)):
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
    return n.math("MULTIPLY", n.math("MULTIPLY", n.pas(r[0], 0.44, 0.78), n.mixf(n.pas(r[1], 0.35, 0.70), 0.35, 1.0)), droit)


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
    c = H("Couleur")
    if teinte:
        l = n.mix(1.0, c, teinte, "MULTIPLY")
        c = n.mix(H("Teinte"), c, l) if H("Teinte") else l
    # variation de teinte sur 5 à 15 m
    v = bruit(n, 13.0, canal=1)
    c = n.mix(1.0, c, n.mix(v, (0.86, 0.84, 0.80), (1.08, 1.07, 1.05)), "MULTIPLY")
    for p, L, col in (("Haut", H, c), ("Bas", B, B("Couleur"))):
        n._l(col, g.inputs[p + " Couleur"])
        for k in ("Normal", "Rugosite", "Occlusion", "Hauteur"):
            n._l(L(k), g.inputs[f"{p} {k}"])
        g.inputs[p + " Profondeur mm"].default_value = L.f["profondeur_mm"]
    vc = n._n("ShaderNodeVertexColor")
    vc.layer_name = COUCHE
    n._l(chute(n, vc.outputs["Alpha"], k2), g.inputs["Distance mm"])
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
def matiere_decals(k2=True):
    """Une seule matière pour toutes les décalcomanies de mur (atlas commun)."""
    m = bpy.data.materials.get("Decals_Mur")
    if m:
        return m
    m, n, b, o = mat("Decals_Mur")
    L = Lecture(n, "Decals_Mur", k2, dossier="Trims")
    n._l(L("Couleur"), b.inputs["Base Color"])
    n._l(L("Rugosite"), b.inputs["Roughness"])
    n._l(L("Opacite"), b.inputs["Alpha"])
    x = n._n("ShaderNodeNormalMap")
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
    return bpy.data.objects.new(me.name, me)
