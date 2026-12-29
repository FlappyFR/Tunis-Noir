"""Fabrique Matieres/Usure.blend : l'usure de toutes les pièces, à un seul endroit.

    blender -b --factory-startup -P faire_usure.py

Groupes  Intensite (lit le nombre « usure » de l'objet), UsurePiece, Usure (murs), Usure_Rouille, Usure_Bois, Usure_Mortier, Usure_Terre_Cuite.
Les fichiers de Pieces/ LIENT ces groupes : après une correction ici, il suffit de relancer ce script, sans refaire les pièces.
"""
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import groupes                                                          # noqa: E402

groupes.CREER = True
for m in list(bpy.data.materials):
    bpy.data.materials.remove(m)
G = [groupes.intensite(), groupes.usure_piece(), groupes.usure()]
M = []
for nom in groupes.DESSOUS:
    g = groupes.matiere_usure(nom)
    G.append(g)
    m, n, b, o = groupes.mat("Usure_" + nom + "_Seule")                    # la même matière, à voir ou à poser seule
    x = groupes.dessous(n, nom)
    for a, c in (("Couleur", "Base Color"), ("Rugosite", "Roughness"), ("Normal", "Normal")):
        n._l(x.outputs[a], b.inputs[c])
    M.append(m)
for x in G + M:
    x.use_fake_user = True
bpy.data.libraries.write(groupes.USURE, set(G) | set(M), path_remap="RELATIVE_ALL", fake_user=True, compress=True)
print("USURE", groupes.USURE, [g.name for g in G])
