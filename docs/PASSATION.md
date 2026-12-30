# Passation : modèles réalistes de La Goulette (Blender)

État au 30 décembre 2026, vers 1 h. Pour le Claude qui reprend le travail.

## 1. Le projet et la demande

- **Projet** : jeu Unity « Tunis Noir », `C:\Users\alike\Documents\GitHub\Tunis-Noir`, branche `gameplay-personnage-pietons-armes`.
- **Demande en cours** : refaire **tous** les modèles Blender de La Goulette. La première série a été refusée : plate, « cartoon », sans vrai relief. Niveau visé : GTA VI.
- **Le document qui fait foi** : `Docs/MODELES_REALISTES.md`. À lire en entier avant de toucher à quoi que ce soit.
- **Les règles ajoutées ensuite** : `Docs/JOURNAL.md` (usure, notation, tissus, tôle peinte).
- On travaille **dans Blender seulement**. Unity n'est pas touché pour l'instant.

## 2. Ce que l'utilisateur a décidé

Façon de travailler :
- Répondre en **français simple**.
- Travailler seul, sans arrêt de validation et sans questions inutiles. Il a dit de prendre le temps qu'il faut, « même 3 jours ».
- Lui dire honnêtement ce qui marche et ce qui ne marche pas. Ne pas confondre « passe le contrôle technique » et « validé par le juge ».
- Commit et push sur GitHub toutes les 2 étapes environ.
- Couper le son d'Unity pendant les essais, si Unity sert un jour.

Modèles :
- Mêmes pièces, **mêmes noms (en anglais)**, mêmes dimensions. Aucun nouvel asset.
- **Tous les véhicules supprimés** (bateaux compris).
- Commencer par les façades.
- **Garder les plantes** : 52 modèles provisoires, à remplacer plus tard. Le palmier n'est pas renoté.
- Une seule version ouvrable par modèle : pas de copies ouvert / fermé.
- Les **gros fichiers restent sur le PC**. GitHub reçoit les scripts, les fiches, les listes et les images de contrôle.
- Textures : photos ou scans trouvés sur internet, avec licence notée, 2K au minimum. Aucune texture générée.

Usure :
- Jamais de rouille ni de saleté peinte dans la base. Trois parties : base propre un peu vécue, matière d'usure commune, masque.
- Un réglage de **0 à 1**, images de contrôle à **0, 0,4 et 1**.
- Exception : les objets rouillés par nature.
- Accepté, **pas encore fait** : couper le réglage en deux, **dégradation** (peinture écaillée, rouille, coulures) et **saleté** (poussière, crasse, eau).

Notes :
- Un agent séparé note chaque modèle témoin sur 16. Il faut **12 et aucun 0** (abaissé de 13 à 12 par l'utilisateur le 30 décembre 2026).
- « Usure » se juge à 0,4. Les sept autres critères se jugent sur la version propre et sur celle à 0,4 ; la plus basse compte.
- Un modèle refusé est **corrigé puis renoté**. La limite de 3 essais du document est levée. On garde toutes les notes.

Tissus (linge, rideaux, bâches, auvents, parasols) :
- Carte d'épaisseur, couleurs de points pour le vent (rouge = liberté, vert = décalage), plis simulés puis figés, une seule épaisseur, tissu opaque.
- Moins de 2,5 m : un point tous les 10 cm. Plus grand : tous les 20 cm, plus serré près du bord libre.
- Triangles : 600 au maximum en LOD0, environ 150 en LOD1, une dizaine en LOD2.

## 3. Où on en est

| Étape | État |
|---|---|
| 913 pièces refaites, 21 familles | Fait. Elles passaient toutes le contrôle technique avant les tissus et les dernières corrections |
| Usure séparée, réglage 0 à 1 | Fait |
| Tissus simulés, épaisseur, vent | Codé. Reste à reconstruire ROOF, AWN, WIN, DOOR et SHOP avec la dernière version |
| Modèles témoins validés par le juge | **5** avec la règle actuelle (12 sur 16) : GARAGE, DET_AC, FENCE, TERR, WIN |
| Extension aux autres pièces, planches, bilan | À faire |

Dernière note de chaque modèle témoin :

| Modèle | Note | Règle |
|---|---|---|
| GARAGE_Front_BlueShutter_SH280x270 | 12 | actuelle |
| DET_AC_Split_Large | 12 | actuelle |
| FENCE_Gate_DoubleCircles_GD300x200 | 12 | actuelle |
| TERR_Set_StrawSky_4 | 12 | actuelle |
| WIN_TallWhite_WM120x130 | 12 | actuelle |
| SHUT_PersienneFlap_WM120x130 | 11 | actuelle |
| RAIL_Hearts_Seg050 | 11 | actuelle |
| STREET_Lamp_CastIron_3 | 10 | actuelle |
| DOOR_ArchedBlue_D2150x240 | 12 | ancienne |
| RAIL_Grille_Window_Curved_WM120x130 | 12 | ancienne |
| BALC_Corbels_W300_D100 | 12 | ancienne |
| FACADE_Band_Cornice_Modillions_W300 | 11 | ancienne |
| AWN_Folding_W240 | 10 | ancienne |
| ROOF_Parapet_MerlonsFrieze_Stepped_W100 | 9 | ancienne |
| PLANT_Palm_Date_H500 | 8 | provisoire, on n'y touche pas |

Jamais notés : SIGN_LightBox_W260, SHOP_Stall_Fruit, PORT_Gear_Anchor, LAND_Monument_AnchorFountain, LIFE_WashBasin, SITE_ConcreteMixer, RUIN_CollapsedSlab.

L'historique complet, avec les défauts relevés, est dans `Docs/Preuves/notes.json`.

## 4. Corrections écrites après ces notes, pas encore renotées

- **Tôle peinte** (`trims.py`) : coups de pinceau enlevés, laque lisse et brillance plus variée. Ils faisaient « bois peint ».
- **Bois peint** (`trims.py`) : fil plus fin, bosses molles enlevées.
- **Rideau de garage** (`garages.py`) : chaque lame vrillée à sa façon, bord roulé entre les lames.
- **Fenêtres** (`windows.py`, `g_fenetres.py`) : vide noir autour des vantaux comblé, paumelles, coulures de vitre qui partent du haut. Vu en image d'essai : bon.
- **Persienne** (`shutters.py`) : vrai collier et bouts arrondis sur la tringle. Reste un défaut : trop d'écailles au milieu des lames.
- **Portail** (`g_garde.py`) : cordons de soudure en vaguelettes, coulures qui partent des soudures.
- **Climatiseur** (`details.py`) : coulure du panneau déplacée sous ses coins.
- **Table et chaises** (`g_boutique.py`) : assise plus ronde et plus creusée. Reste à voir : petites stries verticales sur le chant des traverses du dossier.
- **Lampadaire** (`g_rue.py`, `matieres_pieces.py`) : rondeurs plus lisses, verre translucide, pattes vissées. Reste : grain de fonte et bras trop simples.
- **Garde-corps à cœurs** (`g_portes.py`, `g_garde.py`) : volutes et rivets plus ronds. Reste : rouille coupée net au bout droit de la lisse.
- **GARAGE_RollUp_G1260x240 et GARAGE_ShopShutter_SH280x270** : refusés, trop de triangles. Leur limite vient d'être relevée dans `trier.py` ; il faut **reconstruire GARAGE** et contrôler.

## 5. Ce qui tourne au moment où j'écris

Une chaîne de fond (`suite1.sh`), un seul Blender à la fois :
1. reconstruction et contrôle de GARAGE, FENCE, DET, TERR, RAIL, STREET (faits), puis WIN, SHUT, ROOF, AWN, DOOR, SHOP, BALC ;
2. `tissus_composer.py`, qui refait la carte d'épaisseur ;
3. les photos officielles des modèles témoins (`lot3.sh`).

Résultats déjà connus : FENCE, DET, TERR, RAIL et STREET passent en entier ; GARAGE 18 sur 20.

**Avant de relancer quoi que ce soit**, vérifier qu'aucun Blender ne tourne. Deux chaînes en même temps se gêneraient. Si la session d'origine est fermée, la chaîne a pu s'arrêter : regarder la date des fichiers dans `ModelesBlender/Pieces/` (`.blend` et `.log.txt`).

## 6. La suite, dans l'ordre

1. Finir la chaîne ci-dessus. Reconstruire GARAGE.
2. Regarder les photos, faire noter, corriger, renoter jusqu'à 12. Remettre AWN_Folding_W240 dans la file de photos : il en a été retiré.
3. Regarder les tissus soleil derrière (`soleil_derriere.py`). Vu : linge, bâche, parasols, corbeille et store pliant, corrects. À revoir : DET_DoorCurtain.
4. Faire noter les 7 modèles jamais notés.
5. Couper le réglage d'usure en deux. Cela change `Usure.blend` : relancer `faire_usure.py`, puis **toute** la bibliothèque.
6. Étendre à toutes les familles, planches dans `Docs/Planches_Realistes/`, corriger les plus faibles.
7. Après la validation des modèles témoins : ajouter les **imperfections** décrites dans `Docs/JOURNAL.md` (« Imperfections à ajouter »).
8. **Commerces réels** : `Docs/Cartes/commerces_ouverts.csv` (253 lieux, sans noms) n'est **pas encore lu par Unity**. À brancher dans `Usages.Decider`, après la carte et avant les corrections de l'équipe, en gardant la forme du bâtiment (commerce au rez-de-chaussée, logements au-dessus). Ignorer « faible ». Reste à vérifier à la main : `Docs/Cartes/A_VERIFIER.md`.
9. Finir `Docs/BILAN_MODELES.md` (brouillon ; notes à remplir), lisible en 2 minutes, et le journal.

Défauts déjà repérés ailleurs : DOOR_ArchedBlue (courbes à facettes, texture coupée au montant gauche), caisson lumineux trop simple, tas de fruits plats, joint visible sur l'ancre, volant de la bétonnière, coussins de terrasse plats, toit de roseaux plat, rouille trop lisse à l'intérieur des taches.

## 7. Où sont les choses

| Quoi | Où |
|---|---|
| Scripts de construction | `ModelesBlender/Outils/` (formes dans `tn_kit/`) |
| Limites de triangles | `ModelesBlender/Outils/trier.py` |
| Matières et bandes de texture | `ModelesBlender/Matieres/`, `ModelesBlender/Trims/` (images sur le PC seulement) |
| Usure commune | `ModelesBlender/Matieres/Usure.blend`, faite par `faire_usure.py` |
| Pièces finies | `ModelesBlender/Pieces/<FAMILLE>.blend` (PC seulement) |
| Photos et notes | `Docs/Preuves/` |
| Copie de mes petits scripts de travail et de la consigne du juge | `ModelesBlender/Outils/atelier/` |
| Dossier de travail d'origine (temporaire, peut disparaître) | `C:\Users\alike\AppData\Local\Temp\claude\s\432029106130\scratchpad` |

Les scripts de `atelier/` sont une copie telle quelle. Ils contiennent en dur le chemin du dossier de travail (`T=...`) : le remplacer si ce dossier n'existe plus. Les photos de référence du juge (`noter/ref_*.jpg`) ne sont pas copiées : elles ne doivent pas aller dans le dépôt.

## 8. Commandes utiles (Git Bash)

```bash
B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"
PY="/c/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe"
cd /c/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender

# refaire une famille, puis la contrôler
"$B" -b --factory-startup -P Outils/refaire.py -- GARAGE > Pieces/GARAGE.log.txt 2>&1
"$B" -b --factory-startup -P Outils/controle_modele.py -- GARAGE

# refaire une matière commune
cd Outils
"$PY" -X utf8 trims.py metal_peint
"$PY" -X utf8 matieres_tuiles.py Verre

# carte d'épaisseur des tissus, après une construction
"$PY" -X utf8 tissus_composer.py

# essai soleil devant / derrière
"$B" -b --factory-startup -P soleil_derriere.py -- SORTIE 480 DET:DET_DoorCurtain
```

Dans `atelier/` : `fam.sh` (refaire + contrôler), `ph2.sh` (photos d'essai), `lot3.sh` (photos officielles, reprend où il en était), `lotn.sh` (prépare un dossier pour le juge ; le prochain est **c30**), `ajoute_note.py` (enregistre une note).

**Faire noter** : lancer un agent séparé avec la consigne (`consigne.txt`), le dossier et une phrase factuelle sur la pièce. Ne lui dire ni le seuil ni les anciennes notes.

## 9. Pièges à éviter

- **Mémoire** : 14 Go. Des travaux ont déjà été tués faute de mémoire. **Un seul Blender à la fois.**
- Ne jamais fermer un programme lancé par l'utilisateur (Blender, Unity, jeu, Photos).
- Ne jamais modifier les fichiers d'origine `ArchiLibrary_Blender`, `ArchiLibrary_All.blend`, `ArchiLibrary_Goulette`.
- Le contrôle refuse plus de 2 % (et 4 mm) d'écart avec les dimensions de la liste. Un tissu a droit à 9 cm en profondeur.
- Changer les entrées du groupe `UsurePiece` oblige à refaire toute la bibliothèque.
- Quand une pièce dépasse sa limite de triangles, les petits détails sautent tout seuls. C'est ce qui avait effacé le bord des fenêtres.
- Pas de vraie marque, d'enseigne ni de nom de commerce. Les photos de référence servent à regarder, jamais de texture.
- Ne pas réécrire l'historique Git déjà envoyé, ne pas effacer un changement qu'on n'a pas fait.
- Ne pas mettre dans le jeu ni dans les documents les noms et téléphones du PDF d'urbanisme.
