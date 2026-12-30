"""Ajoute à docs/TRI_MODELES.csv les nouveaux objets (famille ITEM) avec leurs dimensions dessinées.

    blender -b --factory-startup -P Outils/mesurer_objets.py
Une ligne déjà présente n'est jamais changée : ses dimensions servent ensuite de référence au contrôle.
"""
import csv, os, sys
ICI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, ICI)
import trier                                                                    # noqa: E402
from tn_kit import g_objets, g_pharmacie, kit as K                                           # noqa: E402
F = os.path.join(ICI, "..", "..", "docs", "TRI_MODELES.csv")
deja = {r["Modele"] for r in csv.DictReader(open(F, encoding="utf-8-sig"), delimiter=";")}
fr = lambda v: f"{v:.4f}".rstrip("0").rstrip(".").replace(".", ",")


class Mesure:
    def add(self, family, variant, mb, **k):
        nom = K.CODES[K.FAMILIES[family][0]] + "_" + variant
        lo, hi = mb.bounds(); d = [b - a for a, b in zip(lo, hi)]
        print("MESURE", nom, *map(fr, d), mb.tri_count(), "budget", trier.budget(nom), "" if nom in deja else "ajouté")
        if nom not in deja:
            with open(F, "a", encoding="utf-8", newline="") as f: f.write(";".join([nom, "ITEM", "Nouveau", *map(fr, d), "0", str(trier.budget(nom)), "objet utilisable dans le jeu"]) + "\r\n")


for g in (g_objets, g_pharmacie):
    g.build(Mesure())
