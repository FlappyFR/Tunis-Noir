"""Page de vérification de toutes les pièces : les planches de planche.py, un numéro sur chaque pièce. python planche_toutes.py [dossier des planches] -> docs/Planches_Realistes/TOUTES_LES_PIECES.html
Les numéros ne changent jamais : famille par famille, par ordre alphabétique."""
import glob
import html
import json
import os
import sys

R = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
S = os.path.join(R, "docs", "Planches_Realistes")
D = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else S
FAM = {"WIN": "Fenêtres", "DOOR": "Portes", "SHUT": "Volets", "FACADE": "Façades et décors", "BALC": "Balcons", "RAIL": "Garde-corps et grilles", "ROOF": "Toits", "AWN": "Auvents", "GARAGE": "Garages", "SIGN": "Enseignes",
       "SHOP": "Commerces", "ITEM": "Objets utilisables dans le jeu", "TERR": "Terrasses de café", "STREET": "Rue", "DET": "Détails de façade", "LIFE": "Vie de rue", "PLANT": "Plantes", "FENCE": "Clôtures et portails", "PORT": "Port", "LAND": "Monuments", "SITE": "Chantier", "RUIN": "Ruines"}
num, corps, sommaire, fait, prets = 0, [], [], set(), []
for f, nom in FAM.items():
    noms = sorted(p["name"] for p in json.load(open(os.path.join(R, "ModelesBlender", "Pieces", f + ".json"), encoding="utf-8"))["pieces"])
    n = {k: num + i + 1 for i, k in enumerate(noms)}
    num += len(noms)
    rangs, date, retard = [], os.path.getmtime(os.path.join(R, "ModelesBlender", "Pieces", f + ".blend")), 0
    for j in sorted(glob.glob(os.path.join(os.environ["TEMP"], f"planche_{f}_*.json"))):
        im = os.path.join(D, os.path.basename(j)[8:-5] + ".jpg")
        if not os.path.exists(im):
            continue
        if os.path.getmtime(im) < date:                                   # photo plus vieille que le modèle
            if os.path.basename(im).startswith(f + "_P"):
                continue
            retard += 1
        d = json.load(open(j))
        if any(k not in n for k in d["noms"]):
            continue
        fait |= set(d["noms"])
        src = os.path.relpath(im, S).replace(os.sep, "/") + f"?{int(os.path.getmtime(im))}"
        b = "".join(f'<b style="left:{(x0 + x1) / 2 / d["larg"] * 100:.2f}%;top:{min(97.0, y1 / d["haut"] * 100 + 1.5):.2f}%" title="{html.escape(k)}">{n[k]}</b>' for k, (x0, y0, x1, y1) in zip(d["noms"], d["boites"]))
        rangs.append(f'<a href="{src}"><img src="{src}" alt="{html.escape(nom)}, pièces {n[d["noms"][0]]} à {n[d["noms"][-1]]}" loading="lazy" width="{d["larg"]}" height="{d["haut"]}">{b}</a>')
    if rangs:
        etat = f'<i class="non">à refaire : {retard} images</i>' if retard else '<i>prêt</i>'
        prets.append((nom, not retard))
        sommaire.append(f'<a href="#{f}">{nom} <small>{n[noms[0]]} à {n[noms[-1]]}</small> {etat}</a>')
        corps.append(f'<section id="{f}"><h2>{nom} <small>{len(noms)} pièces</small> {etat}</h2>{"".join(rangs)}</section>')
os.makedirs(S, exist_ok=True)
open(os.path.join(S, "TOUTES_LES_PIECES.html"), "w", encoding="utf-8", newline="\n").write("""<!DOCTYPE html><html lang="fr"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Toutes les pièces</title><style>
html{scroll-behavior:smooth;scroll-padding-top:16px}body{margin:0;padding:28px;background:#1d2023;color:#e9e6df;font:16px/1.5 system-ui,sans-serif}h1{margin:0 0 4px;font-size:28px}body>p{margin:0 0 18px;max-width:70ch;color:#b9b5ab}
nav{display:flex;flex-wrap:wrap;gap:8px;margin-bottom:28px}nav a{color:#e9e6df;background:#2f3439;border-radius:6px;padding:6px 12px;text-decoration:none}nav a:hover,nav a:focus-visible{background:#435059}small{color:#a9b4bb;font-weight:400;font-size:13px}
i{font:600 12px system-ui;background:#2e6b47;color:#fff;border-radius:4px;padding:2px 7px;vertical-align:middle}i.non{background:#8a5a1c}h2{margin:36px 0 10px;font-size:22px}section>a{position:relative;display:block;margin-bottom:14px}img{display:block;width:100%;height:auto;border-radius:6px}section b{position:absolute;transform:translate(-50%,0);background:#14181bd9;color:#fff;font-size:14px;line-height:1;padding:4px 7px;border-radius:4px}
</style><h1>Toutes les pièces</h1><p>Dis-moi les numéros qui ne vont pas et pourquoi : ton avis passe avant la note. Un clic ouvre l'image en grand. En passant la souris sur un numéro, tu vois le nom de la pièce.</p><p>« Prêt » : les photos montrent le modèle actuel, tu peux vérifier. « À refaire » : nouvelles photos en cours. Recharge la page (F5) pour voir la suite.</p><nav>""" + "".join(sommaire) + "</nav>" + "".join(corps) + "</html>\n")
print("PAGE", len(fait), "pièces montrées sur", num)
print("PRETS", ", ".join(k for k, v in prets if v), "| A REFAIRE", ", ".join(k for k, v in prets if not v))
