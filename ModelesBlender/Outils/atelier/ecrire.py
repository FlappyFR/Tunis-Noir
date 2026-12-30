import csv,collections,re,sys
D="C:/Users/alike/Documents/GitHub/Tunis-Noir/docs/Cartes/"; S=sys.argv[1]
J=list(csv.DictReader(open(S+"/joints.csv",encoding="utf8"))); B={b["batiment"]:b for b in csv.DictReader(open(D+"LIEUX_PAR_BATIMENT.csv",encoding="utf-8-sig"))}
def sur(r): d,c=float(r["distance"]),float(r["confiance"]); return "bon" if d<8 and c>=.6 else "moyen" if d<15 else "faible"
with open(D+"commerces_ouverts.csv","w",newline="",encoding="utf-8") as f:
    w=csv.writer(f); w.writerow("batiment,genre,surete,distance_m,confiance,effet,source,latitude,longitude,adresse,quartier".split(","))
    for r in J: b=B[r["batiment"]]; w.writerow([r["batiment"],r["genre"],sur(r),r["distance"],r["confiance"],r["etat"],r["source"],r["latitude"],r["longitude"],b["adresse"],b["quartier"]])
print(collections.Counter(sur(r) for r in J))
pris={r["batiment"] for r in J if r["etat"]=="remplace un supposé"}
LOG={"maison","immeuble","villa","annexe","abri","entrepôt"}
inv=[b for b in B.values() if b["certitude"]=="supposé" and b["c_est"] not in LOG]; reste=[b for b in inv if b["batiment"] not in pris]
print("commerces inventés",len(inv),"résolus",len(inv)-len(reste),"reste",len(reste),"batiments logement devenus commerce",len(pris)-(len(inv)-len(reste)))
G=collections.defaultdict(list)
for b in reste:
    m=re.match(r"(\d+)\S*, (.*)",b["adresse"]); G[m.group(2) if m else "Sans adresse"].append((int(m.group(1)) if m else 0,b))
O=sorted(G.items(),key=lambda x:(x[0]=="Sans adresse",-len(x[1])))
s=f"""# Commerces à vérifier

**{len(reste)} commerces du jeu sont encore inventés.** Voici où regarder, rue par rue, en commençant par les rues qui en ont le plus.

- Clique sur « voir » : la carte s'ouvre au bon endroit. Passe ensuite en vue de la rue.
- Regarde surtout le **rez-de-chaussée** : les étages sont presque toujours des logements.
- Réponds simplement, par exemple : « Rue Mohamed Ali, 12 : pharmacie, pas café ». S'il n'y a pas de commerce, écris « rien ».
- Les numéros sont ceux du jeu. Ils ne sont pas toujours les vrais : fie-toi au lien.
- N'écris pas le nom du commerce, seulement son genre.

"""
for r,l in O:
    s+=f"## {r} ({len(l)})\n\n| N° | Dans le jeu | Carte |\n| --- | --- | --- |\n"
    for n,b in sorted(l,key=lambda x:x[0]): s+=f"| {n or '-'} | {b['c_est']} | [voir](https://www.google.com/maps/search/?api=1&query={b['latitude']},{b['longitude']}) |\n"
    s+="\n"
s+="""## Sûrs, mais bâtiment à trouver

Trouvés dans des annuaires publics. La rue est connue, pas le bâtiment exact.

| Rue | Numéro réel | Genre |
| --- | --- | --- |
| Avenue Franklin Roosevelt | 3 | pharmacie |
| Avenue Habib Bourguiba | 61 ou 62 | pharmacie |
| Avenue Habib Bourguiba | 116 | pharmacie |
| Avenue Habib Bourguiba | 194 | pharmacie |
| Avenue Habib Bourguiba | 28 | banque |
| Avenue Habib Bourguiba | 75 | banque |
"""
open(D+"A_VERIFIER.md","w",encoding="utf-8",newline="\n").write(s)
open(D+"commerces_ouverts_LICENCE.md","w",encoding="utf-8",newline="\n").write("""# Source de `commerces_ouverts.csv`

- **Overture Maps Foundation**, thème « places », version 2026-12-16.0 : https://docs.overturemaps.org/guides/places
- Licences selon la colonne `source` : Meta, Microsoft et Uberall en CDLA-Permissive-2.0 ; Foursquare en Apache-2.0 ; AllThePlaces en CC0-1.0.
- À citer dans les crédits du jeu : « Overture Maps Foundation, overturemaps.org ».
- Gardé : le genre et la place. **Aucun nom, téléphone ni adresse** n'est copié.
- `surete` : « bon » = à moins de 8 m du bâtiment et confiance d'au moins 0,6 ; « moyen » = moins de 15 m ; « faible » = jusqu'à 25 m.
""")
print([(r,len(l)) for r,l in O][:12])
