# Passation : modèles réalistes de La Goulette (Blender)

État au 30 décembre 2026, vers 3 h 15. Pour le Claude qui reprend le travail. **La session précédente est arrêtée : rien ne tourne en fond.**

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
| 21 familles refaites (913 pièces) | Fait |
| Contrôle technique | Toutes les familles sont passées à leur dernière construction, sauf PLANT : pas revérifiée depuis |
| Usure séparée, réglage 0 à 1 | Fait |
| Tissus simulés, épaisseur, vent | Fait, reste à revoir DET_DoorCurtain |
| Modèles témoins à 12 ou plus, règle actuelle | **5 sur 22** |
| Extension, planches, bilan | À faire |

**« Reçu au contrôle » n'est pas « validé »** : le contrôle regarde la technique, le juge regarde le réalisme.

| Modèle témoin | Dernière note | Ce qu'il faut faire |
|---|---|---|
| GARAGE_Front_BlueShutter_SH280x270 | 12 | validé |
| TERR_Set_StrawSky_4 | 12 | validé |
| DET_AC_Split_Large | 12 | retouché depuis (coulures) : renoter, photos déjà refaites |
| FENCE_Gate_DoubleCircles_GD300x200 | 12 | retouché depuis (coulures, métal) : photos + note |
| WIN_TallWhite_WM120x130 | 12 | retouché depuis : photos + note |
| SHUT_PersienneFlap_WM120x130 | 11 | photos + note |
| RAIL_Hearts_Seg050 | 11 | corrigé (métal battu, anneaux) : photos + note |
| STREET_Lamp_CastIron_3 | 11 | corrigé (fonte, couronne, attaches) : photos + note |
| PORT_Gear_Anchor | 11 | corrigé (grain, jonction, pattes), **bon en image d'essai** : photos + note |
| SIGN_LightBox_W260 | 11 | reflets et aluminium corrigés, vus en image. **Reste les taches en nuages bruns** à droite du panneau : à remplacer par des coulures avant de renoter |
| SITE_ConcreteMixer | 9 | corrigé (cuve ronde, volant, ciment, boulons), **bon en image d'essai** : photos + note |
| FACADE_Band_Cornice_Modillions_W300 | 11 (ancienne règle) | corrigé (moulures ondulées, traces d'eau) : photos + note |
| BALC_Corbels_W300_D100 | 12 (ancienne règle) | corrigé de même : photos + note |
| DOOR_ArchedBlue_D2150x240 | 12 (ancienne règle) | photos + note |
| RAIL_Grille_Window_Curved_WM120x130 | 12 (ancienne règle) | photos + note |
| AWN_Folding_W240 | 10 (ancienne règle) | photos + note |
| ROOF_Parapet_MerlonsFrieze_Stepped_W100 | 9 (ancienne règle) | corrigé : photos + note |
| SHOP_Stall_Fruit | jamais noté | **photos prêtes : noter** |
| LIFE_WashBasin | jamais noté | il manque le lot « propre », puis noter |
| LAND_Monument_AnchorFountain | jamais noté | reconstruit après ses photos : photos + note |
| RUIN_CollapsedSlab | jamais noté | bord de dalle corrigé, **pas encore vu en image** : photos + note |
| PLANT_Palm_Date_H500 | 8 | provisoire, on n'y touche pas |

L'historique complet, avec les défauts relevés, est dans `Docs/Preuves/notes.json`.

## 4. Les dernières corrections de matière, à connaître

- **Traînées de pluie** (`groupes.coulures`) : elles dessinaient des bandes verticales trop droites. Maintenant elles ondulent, s'interrompent et ne touchent plus les bandes étroites.
- **Fer battu et fonte** (`FORGE` dans `matieres_pieces.py`) : coups de marteau et grain pour `TN_Metal_Dark`, `TN_Metal_Brown` et `TN_Metal_Gold`. **Ne pas s'en servir pour une pièce d'usine** (volant, moyeu) : prendre `TN_Metal_Black`.
- **Moulures** (`neuf.moulure_main`) : elles flottent de 2 mm. Les bouts restent exacts pour s'enchaîner.
- **Traces d'eau** (`traces.EAU`) : coulures grises posées sur une pièce précise.
- **Corps cintrés** (`core.grid(..., axe=True)`) : le grain suit l'axe au lieu de filer en biais.
- **Rondeurs** (`reglages.ROND`, `core._seg`) : plus de côtés sur les cercles et les volutes.
- **Contrôle** : un tissu n'est plus compté dans les « faces à fusionner », il garde son maillage régulier pour le vent.

**Familles pas encore reconstruites avec le métal battu** : GARAGE, TERR, ROOF, DET, LIFE, FACADE, SHOP, BALC. Les refaire avant l'étape 5 de la liste ci-dessous, ou pendant (elle refait tout).

## 5. Vitesse des photos

Le PC n'a qu'une puce graphique intégrée (AMD). Une photo Cycles prend 13 à 26 s, un modèle environ 3 minutes. Promis à l'utilisateur, **pas encore fait** :
- essayer **EEVEE** pour les photos d'essai (rapide, comme une capture de jeu) ;
- comparer EEVEE et Cycles sur un modèle déjà noté. Si c'est assez proche, passer aussi les photos du juge en EEVEE, mais alors **pour tous**, pour que les notes restent comparables.

## 6. La suite, dans l'ordre

1. Faire noter SHOP_Stall_Fruit et DET_AC_Split_Large (photos prêtes).
2. Finir les photos officielles : `bash $T/lot3.sh 2300`. Le script reprend tout seul là où il en était, d'après `faites.txt`.
3. Faire noter, corriger, renoter jusqu'à 12 sans aucun 0.
4. Donner à l'utilisateur une **nouvelle heure de fin** : promise après ce tour de notes.
5. Couper le réglage d'usure en deux. Cela change `Usure.blend` : relancer `faire_usure.py`, puis **toute** la bibliothèque et le contrôle.
6. Étendre à toutes les familles, planches dans `Docs/Planches_Realistes/`, corriger les plus faibles.
7. Ajouter les **imperfections** décrites dans `Docs/JOURNAL.md` (« Imperfections à ajouter »).
8. **Commerces réels** : `Docs/Cartes/commerces_ouverts.csv` (253 lieux, sans noms) n'est **pas encore lu par Unity**. À brancher dans `Usages.Decider`, après la carte et avant les corrections de l'équipe, en gardant la forme du bâtiment (commerce au rez-de-chaussée, logements au-dessus). Ignorer « faible ». L'utilisateur peut répondre rue par rue à partir de `Docs/Cartes/A_VERIFIER.md` : noter ses réponses dans `Docs/Cartes/corrections.csv`.
9. Finir `Docs/BILAN_MODELES.md` (brouillon ; notes à remplir), lisible en 2 minutes, et le journal.
10. Plus tard, proposé à l'utilisateur : la liste des **lieux spéciaux** et des pièces qui manquent pour chacun (centrale électrique, etc.). Les intérieurs sont la phase 2, seulement sur demande.

Défauts déjà repérés ailleurs : persienne avec trop d'écailles au milieu des lames, porte bleue (courbes à facettes, texture coupée au montant gauche), coussins de terrasse plats, toit de roseaux plat, climatiseur de fenêtre plat.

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
| Mémoire du Claude précédent (à lire si l'autre compte n'y a pas accès) | `C:\Users\alike\.claude-compte2\projects\C--Windows-system32\memory\` |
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

Dans `atelier/` : `fam.sh` (refaire + contrôler), `ph2.sh` (photos d'essai), `lot3.sh` (photos officielles, reprend où il en était), `lotn.sh` (prépare un dossier pour le juge ; le prochain est **c37**), `ajoute_note.py` (enregistre une note).

Lire un script avant de le lancer : `suite1.sh`, `quatre.sh`, `tis1.sh` et `tout2.sh` sont d'anciennes chaînes, à ne pas relancer.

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
