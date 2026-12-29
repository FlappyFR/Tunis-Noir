"""Écrit la fiche d'un premier modèle dans docs/Preuves/<nom>/fiche.md. python -I fiches.py

Les dimensions, les triangles et les matières sont lus dans Pieces/ : la fiche dit toujours vrai. Les notes de l'agent séparé sont dans docs/Preuves/notes.json.
"""
import csv
import json
import os
import sys

ICI = os.path.dirname(os.path.abspath(sys.argv[0]))
RACINE = os.path.dirname(ICI)
PROJET = os.path.dirname(RACINE)
P = os.path.join(PROJET, "docs", "Preuves")
# nom : (photos, trois détails vrais, géométrie, hauteur, normal map, décalcomanies)
F = {
    "SHUT_PersienneFlap_WM120x130": ("10, 16, 20, 34", ["peinture bleue partie sur le bas des lames et sur les montants, bois gris dessous", "une lame de travers", "ferrures noires posées sur les montants seulement"], "cadre, lames inclinées, petit volet qui se lève, ferrures", "écailles de peinture", "veines du bois, coups de pinceau", "aucune"),
    "DOOR_ArchedBlue_D2150x240": ("10, 16, 25", ["peinture partie en longues écailles, dans le sens du bois", "bas de porte plus abîmé que le haut", "imposte en éventail de fer, vitre sale derrière"], "arc de 16 segments, panneaux à bords en pente, éventail, heurtoir, béquille", "écailles, enduit de l'encadrement", "veines, grain", "coulures sous le seuil"),
    "WIN_TallWhite_WM120x130": ("10, 26, 34", ["petits bois fins, peinture blanche craquelée", "crasse et filets de pluie au bas des carreaux", "voilage et fond sombre derrière la vitre"], "cadre, deux ouvrants, petits bois, appui", "écailles", "veines, verre un peu ondulé", "coulures sous l'appui"),
    "RAIL_Grille_Window_Curved_WM120x130": ("2, 26, 52", ["le bas de la grille avance pour laisser la place d'un pot", "rouille par plaques sur les barreaux, jamais partout", "pattes scellées dans le mur"], "barreaux, lisses, tablette, pattes", "aucune (moins de 3 mm)", "peinture épaisse, piqûres", "coulures de rouille sous les pattes"),
    "GARAGE_Front_BlueShutter_SH280x270": ("16, 19, 25, 28", ["tôle à lames, joints sombres entre les lames", "bas du rideau plus rouillé que le haut", "caisson et glissières de fer"], "rideau, caisson, glissières, sous-face", "ondulation des lames", "petites bosses, coulures", "coulures sous le caisson"),
    "FACADE_Band_Cornice_Modillions_W300": ("17, 24, 34", ["arêtes ébréchées qui montrent le mortier", "dessous plus sale et plus sombre que le dessus", "petites consoles régulières, jamais identiques"], "bandeau, larmier, consoles", "éclats de l'enduit", "grain, fissures", "coulures sous la saillie"),
    "DET_AC_Split_Large": ("10 et presque toutes", ["tôle jaunie, rouille aux angles", "équerres de fer et tuyau d'évacuation", "coulure sous l'appareil"], "coffre scanné, équerres, tuyau", "grille du ventilateur", "grille, vis, bosses", "coulure sous l'appareil"),
    "AWN_Folding_W240": ("8, 13, 15, 18", ["toile rouge passée au soleil, plus sale vers l'avant", "lambrequin à festons", "barre de charge et coffre de tôle rouillés"], "toile un peu creuse, festons, bras, coffre", "aucune (tissu)", "trame de la toile", "aucune"),
    "BALC_Corbels_W300_D100": ("16, 17, 34", ["dessous de dalle taché par l'eau", "nez de dalle ébréché", "consoles massives sous la dalle"], "dalle, nez, consoles", "éclats de béton", "grain, fissures", "coulures sous la dalle"),
}


def main():
    if os.path.exists(os.path.join(ICI, "fiches_suite.json")):
        F.update({k: tuple(v) for k, v in json.load(open(os.path.join(ICI, "fiches_suite.json"), encoding="utf-8")).items()})
    N = json.load(open(os.path.join(P, "notes.json"), encoding="utf-8")) if os.path.exists(os.path.join(P, "notes.json")) else {}
    tri = {r["Nom"] if "Nom" in r else r[list(r)[0]]: r for r in csv.DictReader(open(os.path.join(PROJET, "docs", "TRI_MODELES.csv"), encoding="utf-8-sig"), delimiter=";")}
    C = {}
    for n, (photos, vrais, geo, haut, norm, dec) in F.items():
        fam = n.split("_")[0]
        if fam not in C:
            C[fam] = json.load(open(os.path.join(RACINE, "Pieces", fam + ".json"), encoding="utf-8"))
        b = C[fam]["bilan"][n]
        e = next(p for p in C[fam]["pieces"] if p["name"] == n)
        t = b["tris"]
        L = [f"# {n}", "", f"- **Photos de référence** (vues de rue, regardées seulement, non copiées ici) : dossier `References/Batiments/la goulette`, images {photos}",
             "- **Dimensions** : " + " x ".join(f"{x * 100:.0f}" for x in b["dims"]) + " cm (largeur, profondeur, hauteur)", "- **Trois détails vrais** : " + " ; ".join(vrais) + ".",
             f"- **Géométrie** : {geo}. **Hauteur** : {haut}. **Normal map** : {norm}. **Décalcomanies** : {dec}.",
             "- **Matières** : " + ", ".join(f"`{m}`" for m in e["materials"]) + ".",
             f"- **Triangles** : {t['LOD0']} (budget {b['budget']}), puis {t.get('LOD1')} et {t.get('LOD2')} pour les versions allégées.", ""]
        if n in N:
            L += ["## Notes de l'agent séparé", "", "| Essai | Note | Ce qui n'allait pas |", "| --- | --- | --- |"] + [f"| {i} | {x['note']}/16{' **reçu**' if x['recu'] else ''} | {x['manque']} |" for i, x in enumerate(N[n], 1)] + [""]
        os.makedirs(os.path.join(P, n), exist_ok=True)
        open(os.path.join(P, n, "fiche.md"), "w", encoding="utf-8", newline="\n").write("\n".join(L))
    print(len(F), "fiches")


if __name__ == "__main__":
    main()
