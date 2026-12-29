"""Écrit docs/TEXTURES_REALISTES.csv : chaque matière livrée, d'où viennent ses images et sous quelle licence. python -I liste_textures.py"""
import csv
import glob
import json
import os
import sys

R = os.path.dirname(os.path.dirname(os.path.abspath(sys.argv[0])))
SITES = {"polyhaven": "https://polyhaven.com/a/", "ambientcg": "https://ambientcg.com/a/"}


A = {r["texture"]: r for r in csv.DictReader(open(os.path.join(os.path.dirname(R), "docs", "TEXTURES_GOULETTE.csv"), encoding="utf-8-sig"), delimiter=";")}


def source(s):
    """(nom, lien, licence)"""
    if "(" in s or " " in s or s.startswith("http"):
        lien = s.split(" ")[0] if s.startswith("http") else SITES["ambientcg"] + s.split()[1] if s.startswith("ambientCG L") else ""
        return s, lien, "domaine public" if "domaine public" in s else "CC0"
    if s.startswith("Anc_") and s[4:] in A:                               # image déjà choisie pour la première série
        a = A[s[4:]]
        return f"{a['source']} ({s[4:]})", a["lien"], a["licence"]
    p = os.path.join(R, "Sources", s, "source.json")
    d = json.load(open(p, encoding="utf-8")) if os.path.exists(p) else {}
    lien = d.get("lien") or d.get("url") or d.get("page") or ""
    if not lien and not s.startswith(("Anc_", "Tas_", "Croute")):
        lien = SITES["ambientcg" if s[0].isupper() else "polyhaven"] + s
    return " ".join(x for x in (d.get("site"), d.get("id") or s) if x), lien, d.get("licence") or "CC0"


L = []
for f in sorted(glob.glob(os.path.join(R, "Matieres", "*", "fiche.json")) + glob.glob(os.path.join(R, "Trims", "*", "fiche.json"))):
    d = json.load(open(f, encoding="utf-8"))
    n = d.get("nom") or os.path.basename(os.path.dirname(f))
    S = [source(str(s)) for s in d.get("sources") or []]
    t = d.get("taille_m")
    L.append([n, "bande" if os.sep + "Trims" + os.sep in f else "usure commune" if n.startswith("Usure_") else "matière", " + ".join(str(s[0]) for s in S), " ".join(dict.fromkeys(s[1] for s in S if s[1])), " / ".join(dict.fromkeys(s[2] for s in S)),
              " x ".join(str(x) for x in t) if isinstance(t, list) else t or "", " ".join(d.get("cartes") or [])])
with open(os.path.join(os.path.dirname(R), "docs", "TEXTURES_REALISTES.csv"), "w", encoding="utf-8-sig", newline="") as f:
    w = csv.writer(f, delimiter=";")
    w.writerow(["matiere", "genre", "sources", "liens", "licence", "taille_m", "cartes"])
    w.writerows(L)
print(len(L), "matières ; sans lien :", [x[0] for x in L if not x[3]])
