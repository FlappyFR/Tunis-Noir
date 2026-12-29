"""Reprend les images déjà téléchargées pour la première bibliothèque (Poly Haven, ambientCG, CC0) et les range comme les autres sources.
python -I anciennes.py <dossier Export de l'ancienne bibliothèque>   ->  Sources/Anc_<Jeu>/{couleur,normale,hauteur,rugosite,occlusion,metal,opacite}.jpg + source.json
"""
import json
import os
import shutil
import sys
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0, os.path.dirname(os.path.abspath(sys.argv[0])))
from compo import *                                                      # noqa: E402,F403
from compo import _ecrire                                                # noqa: E402


def un(a):
    exp, j, s = a
    d = os.path.join(os.path.dirname(ICI), "Sources", "Anc_" + j)
    if os.path.exists(os.path.join(d, "source.json")):
        return j, 0
    os.makedirs(d, exist_ok=True)
    m = {k: os.path.join(exp, p) for k, p in s["maps"].items()}
    def lit(p):
        b = oiio.ImageBuf(p)
        return b.get_pixels(oiio.FLOAT)
    c = lit(m["BaseColor"])
    if c.shape[2] == 4:
        _ecrire(os.path.join(d, "couleur.png"), c[..., :3], 8)
        _ecrire(os.path.join(d, "opacite.png"), c[..., 3], 8)
    else:
        shutil.copy(m["BaseColor"], os.path.join(d, "couleur" + os.path.splitext(m["BaseColor"])[1]))
    shutil.copy(m["Normal"], os.path.join(d, "normale" + os.path.splitext(m["Normal"])[1]))
    if "Height" in m:
        shutil.copy(m["Height"], os.path.join(d, "hauteur" + os.path.splitext(m["Height"])[1]))
    o = lit(m["ORM"])
    for i, r in enumerate(("occlusion", "rugosite", "metal")):
        _ecrire(os.path.join(d, r + ".jpg"), o[..., i], 8)
    json.dump(dict(id=j, taille_m=[s["texture_size_m"]] * 2, licence="CC0", neutre=s["neutral"], profondeur_mm=(s["height_cm"] or 0.1) * 10, pixels=list(c.shape[:2]), cartes=sorted(m)), open(os.path.join(d, "source.json"), "w", encoding="utf-8"), indent=1)
    return j, c.shape


if __name__ == "__main__":
    exp = sys.argv[1]
    M = json.load(open(os.path.join(exp, "materials.json"), encoding="utf-8"))["slots"]
    J = {}
    for s in M.values():
        if s.get("texture"):
            J.setdefault(s["texture"], s)
    with ThreadPoolExecutor(6) as e:
        for r in e.map(un, [(exp, j, s) for j, s in J.items()]):
            print(*r)
