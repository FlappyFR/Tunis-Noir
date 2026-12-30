"""La liste des bâtiments spéciaux et des commerces, par genre (docs/BATIMENTS_SPECIAUX.html). À relancer après chaque calcul de la ville."""
import collections, csv, html, os
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "docs"); C = os.path.join(D, "Cartes")
lire = lambda f: list(csv.DictReader(open(os.path.join(C, f), encoding="utf-8-sig")))
B, S, V = lire("LIEUX_PAR_BATIMENT.csv"), lire("LIEUX_SPECIAUX.csv"), lire("commerces_ouverts.csv")
vrai, sup, hors, ou = (collections.defaultdict(set) for _ in range(4)); connus = {b["batiment"]: b for b in B}
for b in B:
    for g in {x.strip() for x in b["lieux"].split("+") if x.strip()} | {b["c_est"]}: (sup if b["certitude"] == "supposé" else vrai)[g].add(b["batiment"])
for r in V:
    if r["surete"] != "faible" and r["batiment"] in connus: vrai[r["genre"]].add(r["batiment"])
for i, r in enumerate(S):
    if r["traitement"] != "écarté":
        if r["batiment"] in connus: vrai[r["genre"]].add(r["batiment"])
        elif not r["batiment"]: hors[r["genre"]].add(i)
F = {"Manger et boire": "restaurant,café,restauration rapide,bar,glacier,pâtisserie,boulangerie",
"Commerces": "magasin,épicerie,supermarché,centre commercial,marché,boucherie,poissonnerie,marchand de légumes,vêtements,téléphonie,tabac,quincaillerie,coiffeur,laverie",
"Argent et services": "banque,bureau de change,poste,agence de voyages,agence immobilière,bureau,point d'information",
"Santé": "hôpital,médecin,dentiste,pharmacie", "Écoles": "jardin d'enfants,école,collège,université",
"État et sécurité": "mairie,administration,bâtiment public,police,douane,zone militaire",
"Religion": "mosquée,église,synagogue", "Culture, histoire et fêtes": "fort,rempart,phare,monument,lieu historique,site à voir,centre culturel,salle des fêtes",
"Hôtels": "hôtel,maison d'hôtes", "Sport et loisirs": "stade,centre sportif,salle de sport,plage,parc,jardin",
"Voiture": "station-service,garage automobile,vente de voitures,lavage auto", "Port, train et industrie": "gare maritime,gare,port,port de plaisance,ponton,bâtiment du port,entrepôt,usine,centrale électrique,transformateur,antenne,chantier"}
NOTE = {"administration": "dont l'agence de la STEG, 16 Rue du Travail", "centrale électrique": "la centrale de la STEG", "transformateur": "poste électrique, bâtiment à confirmer"}
rang = lambda g: (len(vrai[g]), len(sup[g] - vrai[g]), len(hors[g])); corps = ""; tot = 0
for nom, gs in F.items():
    gs = [g for g in gs.split(",") if sum(rang(g))]; tot += len(gs); print(nom, ":", ", ".join(f"{g} {'/'.join(map(str, rang(g)))}" for g in gs)); corps += f"<h2>{nom}</h2><table><tr><th>Genre</th><th>Vrais, d'après la carte ou la liste</th><th>Supposés</th><th>Lieux sans bâtiment</th><th>Quelques adresses</th></tr>"
    for g in gs:
        a = [connus[i]["adresse"] for i in sorted(vrai[g])] or [connus[i]["adresse"] for i in sorted(sup[g])]; v, s, h = rang(g); corps += f"<tr><td>{html.escape(g)}{" (" + html.escape(NOTE[g]) + ")" if g in NOTE else ""}</td><td>{v or ''}</td><td>{s or ''}</td><td>{h or ''}</td><td>{html.escape(' ; '.join(list(dict.fromkeys(x for x in a if x))[:3]))}</td></tr>"
    corps += "</table>"
reste = sorted(g for g in set(vrai) | set(sup) | set(hors) if g not in ",".join(F.values()).split(",")); print("hors liste", [(g, rang(g)) for g in reste]); print(tot, "genres")
open(os.path.join(D, "BATIMENTS_SPECIAUX.html"), "w", encoding="utf-8", newline="\n").write(f'<!doctype html><html lang="fr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Bâtiments spéciaux</title><style>body{{font:16px/1.5 system-ui,sans-serif;max-width:1000px;margin:0 auto;padding:24px 16px 60px;background:#faf8f4;color:#24211d}}table{{width:100%;border-collapse:collapse;background:#fff}}td,th{{text-align:left;padding:7px 10px;border-bottom:1px solid #e4ded4}}th{{font-size:14px;color:#6a6258}}h2{{margin:36px 0 8px}}</style><h1>Bâtiments spéciaux et commerces de La Goulette</h1><p>{tot} genres de lieux, sur {len(B)} bâtiments. « Vrai » : il vient de la carte ou de la liste des commerces ouverts. « Supposé » : placé par le jeu pour remplir les rues. Un bâtiment peut compter dans deux genres.</p>{corps}</html>')
