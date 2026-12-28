# Tunis Noir : les bâtiments générés

Ce fichier décrit comment fabriquer **toute la ville de La Goulette**, bâtiment par bâtiment, à partir du vrai plan et d'une bibliothèque de pièces. Chaque bâtiment est généré **une seule fois**, puis sauvegardé. Le Grand Tunis viendra plus tard, avec le même système.

- Regarde d'abord ce qui existe déjà : l'outil « Générer depuis la carte », les blocs gris, la bibliothèque Blender, les shaders. Complète, ne recrée pas.
- Le code doit pouvoir servir à toutes les villes. **Rien n'est propre à La Goulette**, sauf ses fiches.
- Il y a deux phases. **La phase 1** fait les extérieurs, déjà prêts à être ouverts. **La phase 2** (partie 14) fait les intérieurs : ne la commence pas sans demande.

| Partie | Sujet | Partie | Sujet |
| --- | --- | --- | --- |
| 1 | L'emplacement et le plan | 10 | Le temps qui passe |
| 2 | La bibliothèque de pièces | 11 | Matières et relief |
| 3 | Un hasard qui se contrôle | 12 | Les fenêtres et la nuit |
| 4 | Lire la parcelle | 13 | Commerces et enseignes |
| 5 | Les types de bâtiments | 14 | **Phase 2 :** les intérieurs |
| 6 | La cohérence | 15 | Le lien avec le reste du jeu |
| 7 | Volumes et toits | 16 | L'outil, la sauvegarde |
| 8 | La façade | 17 | La fluidité |
| 9 | Fenêtres, portes, balcons | 18 | Les idées en plus |

## L'idée

**On ne tire pas des pièces au sort. On raconte la vie d'un bâtiment.** Quelqu'un l'a construit, à une époque, avec un budget. Puis un fils a ajouté un étage, un voisin a fermé son balcon, un commerce s'est installé, la pluie a taché le mur. Le résultat paraît vrai parce que **chaque détail a une raison**.

Cinq règles :

1. **La vraie carte commande.** Position, contour, orientation et hauteur connue ne sont jamais changés par le hasard.
2. **Du grand vers le petit.** La ville décide du quartier, le quartier de la rue, la rue du bâtiment, le bâtiment de la fenêtre. Jamais l'inverse.
3. **Généré une fois, gardé pour toujours.** Le joueur retrouve la même porte bleue à chaque partie, sur chaque ordinateur.
4. **La main de l'humain gagne toujours.** Un bâtiment retouché ou fait à la main n'est jamais écrasé.
5. **Pas de faux qu'on touche.** Ce que le joueur peut toucher, escalader ou ouvrir est de la vraie géométrie. Le reste peut être du relief dessiné.

**Vocabulaire :** ici, un **niveau** est un plancher habité, rez-de-chaussée compris. Un « R+2 » a 3 niveaux.

## 1. L'emplacement et le plan

### La zone

**La Goulette (Halq el Oued) en entier** : de la Karraka au sud jusqu'à la limite du Kram au nord, donc avec Khereddine, le Casino, La Goulette Neuve, la Petite Sicile, Le Bac et le bord du port. Prends la limite communale dans OpenStreetMap et garde seulement **la bande de ville entre le lac et la mer**. Le Kram, Radès et les quartiers du lac n'en font pas partie pour l'instant.

Télécharge en quatre morceaux, puis fusionne-les par identifiant. Un bâtiment présent dans deux morceaux ne compte qu'une fois.

| Morceau | Longitude | Latitude |
| --- | --- | --- |
| Sud-ouest | 10.290 à 10.306 | 36.803 à 36.819 |
| Sud-est | 10.306 à 10.322 | 36.803 à 36.819 |
| Nord-ouest | 10.290 à 10.306 | 36.819 à 36.835 |
| Nord-est | 10.306 à 10.322 | 36.819 à 36.835 |

Adresse : `https://api.openstreetmap.org/api/0.6/map?bbox=ouest,sud,est,nord`. Range les fichiers dans `Docs/Cartes/`. Si la limite communale dépasse, ajoute un morceau.

### Convertir en mètres

```
x = (longitude - 10.3065) × 89223
z = (latitude  - 36.8180) × 110974
```

1 unité = 1 m. Cette origine ne change **jamais**. Range les objets par carrés de 100 m, chacun avec sa propre origine locale, pour garder la précision loin du centre.

### Nettoyer les contours

1. Retire les points alignés (moins de 5 cm d'écart) et les côtés de moins de 20 cm.
2. Redresse les angles entre 85 et 95° à 90°, si aucun point ne bouge de plus de 30 cm.
3. Colle deux bâtiments voisins séparés de moins de 40 cm : ils partagent alors un **mur mitoyen**.
4. Deux contours qui se chevauchent : garde le plus précis, coupe l'autre, et note-le.
5. Un contour impossible à lire devient un bloc gris signalé. L'outil ne s'arrête jamais pour un seul bâtiment.
6. Moins de 8 m² : abri ou local technique, avec une fiche simple.

### Ce que la carte dit, ce qu'elle ne dit pas

| Information | D'où elle vient |
| --- | --- |
| Contour, position, cour intérieure | La carte, toujours |
| Hauteur, nombre de niveaux | La carte si elle le dit, sinon les photos de l'équipe, sinon la partie 6 |
| Type : école, hôtel, commerce, lieu de culte | La carte si elle le dit, sinon la partie 5 |
| Style, façade, couleurs, état | Ce fichier |

`Docs/Cartes/corrections.csv` contient les corrections de l'équipe : identifiant, niveaux, type, époque, couleur, remarque. **Elles passent avant tout le reste.**

- **Vrais noms de commerces :** utilise seulement leur type. Tous les noms du jeu sont inventés.
- **Maisons privées :** on garde l'emplacement, jamais la copie fidèle de la maison d'un particulier.

## 2. La bibliothèque de pièces

### Ce qui existe déjà

La bibliothèque de l'équipe est ici : `C:\Users\alike\Modeles 3D\ArchiLibrary_Blender\Source\ArchiLibrary_All.blend`

**Ne modifie jamais ce fichier.** Travaille sur une copie.

### Étape zéro : l'inventaire

Avant d'écrire la moindre règle, regarde ce qu'elle contient. Ouvre la copie avec Blender en ligne de commande et un script Python, sans fenêtre, et produis :

1. `Docs/INVENTAIRE_PIECES.csv` : nom, collection, dimensions, triangles, matériaux, point d'origine, orientation, échelle appliquée ou non, problème éventuel.
2. **Des planches d'images** : 24 pièces par planche, numérotées, à la même échelle, avec une silhouette de 1,75 m. Une par catégorie, dans `Docs/Planches/`.
3. Un résumé : combien de pièces par catégorie, et **ce qui manque** par rapport au tableau plus bas.
4. L'origine et la licence de la bibliothèque, si on les trouve. Sinon, statut provisoire.

### Préparer une pièce

| Règle | Valeur |
| --- | --- |
| Échelle | 1 unité = 1 m, transformations appliquées |
| Origine d'une fenêtre ou d'une porte | Au milieu, en bas, sur le nu **extérieur** du mur |
| Orientation dans Unity | Y vers le haut, Z vers la rue |
| Élément qui s'ouvre | Objet séparé, origine sur sa charnière ou son rail |
| Vitre, volet, grille, rideau | Objets séparés du cadre |
| Grille de placement | 10 cm |
| Étirement permis | 8 % au maximum. Au-delà, prends une autre taille |
| Versions allégées | 3, voir partie 17 |

- **Matériaux Blender faits de nœuds :** Unity ne les lit pas. Convertis-les en images (couleur, relief, hauteur, rugosité, occlusion). C'est une conversion, donc permise malgré la règle « ne fabrique pas de textures ».
- **Relief :** Unity attend des normal maps au format OpenGL (vert vers le haut). Inverse le canal vert des images DirectX, sinon les creux deviennent des bosses.
- Une pièce mal faite est corrigée si c'est simple, sinon écartée et notée.

Chaque pièce devient une fiche `PieceArchi` : catégorie, styles, époques, standing, dimensions, étages permis, poids, points d'accroche, états (neuf, usé, cassé), provisoire ou non, et la liste des pièces incompatibles.

### Tout ce qu'il faut

« Minimum » permet de commencer. « Idéal » est ce qu'on vise : **le nombre de pièces n'est pas un problème.** Ce qui manque se cherche gratuitement, comme le dit la partie 9 de `CLAUDE.md`.

| Catégorie | Contenu | Min. | Idéal |
| --- | --- | --- | --- |
| **Cadres de fenêtre** | Bois à deux battants, métal, aluminium coulissant, haute, carrée, bandeau, ronde, arc outrepassé, arc brisé, soupirail | 20 | 60 |
| **Volets** | Persiennes, volets pleins, roulants, à moitié ouverts, cassés | 12 | 30 |
| **Grilles de fenêtre** | Droites, ventrues, à volutes, géométriques, soudées simples | 15 | 40 |
| **Moucharabiehs et claustras** | Bois, plâtre, briques ajourées, béton moulé | 8 | 25 |
| **Portes d'entrée** | Bois à clous, bois vitré, métal, immeuble avec imposte, récente | 20 | 60 |
| **Encadrements** | Pierre, enduit, carreaux, linteau simple | 10 | 30 |
| **Garages et portails** | Basculant, battant, coulissant, tôle | 8 | 20 |
| **Rez-de-chaussée commerciaux** | Rideau de fer, vitrine, comptoir, terrasse fermée | 12 | 35 |
| **Balcons et loggias** | Droit, arrondi, filant, d'angle, profond | 10 | 25 |
| **Garde-corps** | Fer forgé, maçonné, balustres, tubes, verre | 15 | 40 |
| **Consoles et corbeaux** | Sous les balcons et les corniches | 6 | 20 |
| **Corniches et bandeaux** | Simple, à denticules, art déco, moderne | 12 | 30 |
| **Décors de façade** | Frises, médaillons, carreaux émaillés, motifs géométriques, date de construction | 15 | 50 |
| **Angles** | Droit, coupé, arrondi, chaînage | 6 | 15 |
| **Colonnes et arcs** | Porches, galeries, arcades | 8 | 20 |
| **Auvents** | Béton, tôle, tuiles vertes, toile | 10 | 25 |
| **Bords de toit** | Muret, balustrade, tuiles, grille | 8 | 20 |
| **Sur le toit** | Cage d'escalier, buanderie, citerne, abri, pergola, cheminée, évent, trappe | 15 | 40 |
| **Technique** | Climatiseur, parabole, antenne, compteur, gaine, câble, gouttière, chauffe-eau, panneau solaire, caméra | 25 | 60 |
| **Chantier** | Fers en attente, parpaings, coffrage, échafaudage, bétonnière, sacs | 15 | 35 |
| **Entrées** | Interphone, sonnettes, boîtes aux lettres, numéro, marche, paillasson, heurtoir, lampe | 20 | 50 |
| **Clôtures et jardins** | Murs, grilles, bougainvilliers, citronniers, jasmin, palmiers | 15 | 40 |
| **Vie** | Linge, pots, vélo, chaise, cage à oiseaux, tapis, parasol, bassines | 30 | 80 |
| **Enseignes** | Supports, caissons, néons, bâches, peintes à la main | 20 | 60 |
| **Traces** | Coulures, fissures, réparations, tags, affiches, marques d'eau | 40 | 120 |

Une seule fenêtre combine cadre, volet, grille et couleur : 20 cadres × 15 volets × 20 grilles × 12 couleurs = **72 000 fenêtres possibles**, avec 55 pièces. Exclus les mauvaises combinaisons.

## 3. Un hasard qui se contrôle

### Toujours le même résultat

```
choix = hasard(identifiantBatiment, nomDeLaDecision, versionDesRegles)
```

- **Chaque décision a son propre tirage**, avec son nom : « couleur », « volets », « toit ». Changer les volets d'un immeuble ne change donc pas sa couleur.
- N'utilise jamais `Random` sans graine, ni l'heure, ni l'ordre de traitement. Générer la rue A avant la rue B donne la même chose que l'inverse.

### Choisir une pièce

```
poids = frequence × accordStyle × accordStanding × accordRue × nouveaute
```

| Facteur | Valeur |
| --- | --- |
| Fréquence | 1 (rare) à 5 (courante), dans la fiche de la pièce |
| Accord de style | 1 si le style correspond, 0,3 s'il est voisin, **0 s'il est incompatible** |
| Accord de standing | 1 au même niveau, 0,4 à un cran d'écart, 0 au-delà |
| Accord de rue | 1,5 si un voisin proche a la même famille |
| Nouveauté | 0,2 si la même pièce est à moins de 30 m, 0 sur le bâtiment d'à côté |

« Accord de rue » et « nouveauté » se complètent : la rue a un air de famille, sans jamais avoir deux fois la même porte côte à côte.

### L'ordre des décisions

1. Destination : logement, commerce, hôtel…
2. Époque et style.
3. Propriétaire et standing, de 0 à 100.
4. Nombre de niveaux, puis règle des voisins.
5. Volumes et toit.
6. Rez-de-chaussée et accès.
7. Travées.
8. **Famille de pièces** du bâtiment : un seul modèle de fenêtre principale, une ou deux variantes, un garde-corps, une corniche.
9. Couleurs.
10. **Biographie** : ce qui est arrivé depuis, partie 10.
11. Habitants, lumières, enseignes.
12. Contrôles, puis sauvegarde.

Chaque étape ne lit que les précédentes. Un contrôle raté relance **la décision fautive**, 10 fois au maximum, puis utilise une version simple et le note.

## 4. Lire la parcelle

### Classer chaque mur

| Mur | Comment le reconnaître | Traitement |
| --- | --- | --- |
| **Façade principale** | Face à la rue la plus importante, à moins de 12 m | Entrée, commerces, balcons, décors |
| **Façade secondaire** | Face à une autre rue | Fenêtres régulières, moins de décor |
| **Ruelle** | Passage de moins de 4 m | Petites ouvertures hautes, grilles, tuyaux |
| **Cour** | Contour intérieur | Fenêtres simples, linge, cuisines, escalier |
| **Mitoyen** | Collé à un voisin | **Aveugle**, aucune fenêtre |
| **Pignon** | Partie d'un mitoyen qui dépasse le voisin | Aveugle le plus souvent, traces, publicité peinte |
| **Arrière** | Jardin, terrain, voie ferrée | Pauvre, technique, extensions |

Une façade vers la mer ou une place gagne des balcons plus profonds et des ouvertures plus larges.

### Règles de bon sens

- **Au moins une porte** donne sur un vrai trottoir ou une vraie rue, sans obstacle.
- Aucune fenêtre à moins de 1,5 m en face d'un mur, sauf petite et haute.
- Le rez-de-chaussée suit la hauteur du trottoir : une à trois marches si besoin, jamais une porte enterrée ou suspendue.
- Un angle de deux rues commerçantes : porte **dans l'angle coupé**, une fois sur deux.
- Un balcon laisse 2,5 m au-dessus d'un trottoir et 4,5 m au-dessus d'une route. Il reste à 0,5 m du voisin.
- Une cour de moins de 9 m² est un puits de lumière, sans porte au-dessus du rez-de-chaussée.

## 5. Les types de bâtiments

### Générés

| Type | Reconnaître | Niveaux | Particularités |
| --- | --- | --- | --- |
| **Maison à patio** | Tissu ancien, contour profond, petite cour | 1 à 2 | Peu de fenêtres sur rue, belle porte, décor vers l'intérieur |
| **Maison de ville italienne** | Petite Sicile, mitoyenne | 1 à 3 | Balcons, moulures, volets, corniche |
| **Villa balnéaire** | Près de la mer, terrain autour | 1 à 2 | Art déco et orientaliste mêlés, véranda, jardin |
| **Immeuble ancien** | Axes, 3 niveaux et plus | 3 à 5 | Commerces en bas, étages réguliers, décor en haut |
| **Immeuble moderne** | Années 1950 à 1980 | 3 à 7 | Lignes simples, loggias, claustras |
| **Maison construite par étapes** | Tissu serré, petites parcelles | 1 à 4 | Chaque étage est différent, fers sur le toit |
| **Logement collectif** | Grand contour répété | 4 à 6 | Même plan, balcons tous transformés |
| **Immeuble récent** | Front de mer, axes | 4 à 8 | Verre, enduit clair, parking, gardien |
| **Commerce ou restaurant** | Carte, ou avenue animée | 1 à 3 | Terrasse, enseigne, cuisine à l'arrière |
| **Hôtel** | Carte | 3 à 8 | Hall, enseigne sur le toit, service |
| **Atelier, garage, entrepôt** | Bords du port, grandes formes simples | 1 | Grande porte, tôle, sheds |
| **Bâtiment public ordinaire** | Carte | 1 à 4 | Clôture, drapeau, façade répétitive |
| **Ruine** | Correction de l'équipe, ou Petite Sicile | 1 à 3 | Toit effondré, plantes, étais |
| **Chantier arrêté** | Correction de l'équipe | 2 à 6 | Ossature, panneau délavé |

### Repérer les lieux spéciaux

La carte ne donne pas seulement des formes : elle dit souvent **ce qu'il y a là**. Avant de générer quoi que ce soit, lis les étiquettes des bâtiments, des terrains et des points, et crée un `LieuSpecial` pour chacun.

| Étiquettes à lire | Lieu |
| --- | --- |
| `landuse=port`, `industrial=port`, `harbour`, `seamark:*` | Port, quais, terminaux |
| `amenity=customs`, `government=customs`, `office=government` | Douane, administration |
| `power=plant`, `power=substation`, `man_made=*` | Centrale, cheminée, réservoir, antenne |
| `landuse=industrial`, `building=industrial` ou `warehouse`, `craft=*` | Usine, entrepôt, atelier |
| `amenity=recycling`, `waste_disposal`, `waste_transfer_station`, `landuse=landfill` | Déchets |
| `railway=station`, `halt`, `level_crossing` | Gares du TGM, passages à niveau |
| `amenity=school`, `college`, `kindergarten` | Écoles |
| `amenity=hospital`, `clinic`, `pharmacy`, `doctors` | Santé |
| `amenity=place_of_worship`, `building=mosque`, `church`, `synagogue` | Lieux de culte |
| `historic=*`, `building=fort` | Fort, vestiges |
| `amenity=police`, `landuse=military`, `barrier=*` | Zones fermées |
| `shop=*`, `amenity=cafe`, `restaurant`, `bank`, `fuel`, `post_office`, `marketplace` | Commerces et services |
| `leisure=*`, `club=*`, `tourism=*` | Sport, clubs, hôtels, plages |
| `landuse=construction`, `brownfield`, `building=construction`, `ruins`, `abandoned:*` | Chantiers, ruines, terrains vides |
| `natural=wetland`, `beach`, `landuse=cemetery` | Marais, plage, cimetière |

1. Une étiquette sur un **terrain** s'applique à tous les bâtiments à l'intérieur.
2. Une étiquette sur un **point** s'applique au bâtiment qui le contient, sinon au plus proche à moins de 15 m.
3. En cas de doute entre deux lieux, garde le plus précis.
4. Écris `Docs/Cartes/LIEUX_SPECIAUX.csv` : identifiant, type, position, étiquettes d'origine, sûr ou deviné. **L'équipe le relit** et complète ce qui manque.
5. Produis une carte en couleur de tous les lieux.

**Déjà vu sur la carte de La Goulette :** le port de commerce et ses quais numérotés, plusieurs postes de douane, un dépôt de voitures de la douane, la gare maritime, une centrale électrique, le fort, une église, une mosquée, une synagogue, des écoles, un établissement de santé à Khereddine, cinq arrêts du TGM, des banques, des stations-service, un club nautique, un club de sport, les plages, le marais côté lac et des zones fermées. La grande zone d'usines visible au nord-ouest appartient surtout au Kram. **Aucune déchèterie repérée** : si le fichier n'en contient pas, l'équipe décide d'en inventer une ou non.

**Un lieu change ses voisins.** Garage, école, port, centrale : chacun marque les murs autour de lui. Voir `LES_MURS_PARLENT.md`, partie 14. Le générateur donne à chaque bâtiment la liste des lieux spéciaux proches, avec leur distance.

### Toujours faits à la main

La Karraka, les lieux de culte, les gares du TGM, les ponts, les bâtiments historiques et la dizaine de lieux que tout le monde reconnaît. Le générateur pose un bloc gris réservé et n'y touche plus.

- **Lieux de culte :** jamais générés au hasard, jamais abîmés pour décorer.
- **Police, garde nationale, port, centrale électrique :** forme générale seulement, aspect inventé.

## 6. La cohérence

### La fiche de quartier

Chaque `FicheQuartierArchi` est une zone dessinée à la main sur la carte. Voici le point de départ pour La Goulette. **Ce sont des hypothèses : l'équipe les corrige avec ses photos.**

| Quartier | Ancien italien | Art déco, orientaliste | Moderne 50-80 | Par étapes | Récent | Ruine | Niveaux typiques | État |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **Petite Sicile** | 40 % | 10 % | 10 % | 10 % | 20 % | 10 % | 2 | 35 |
| **Centre, avenue Habib-Bourguiba** | 15 % | 20 % | 35 % | 15 % | 15 % | 0 | 4 | 55 |
| **Avenue Franklin-Roosevelt** | 15 % | 25 % | 25 % | 15 % | 20 % | 0 | 3 | 60 |
| **Front de mer** | 5 % | 20 % | 25 % | 15 % | 35 % | 0 | 4 | 70 |
| **La Goulette Neuve** | 5 % | 15 % | 35 % | 35 % | 10 % | 0 | 2 | 50 |
| **Casino** | 10 % | 25 % | 30 % | 20 % | 15 % | 0 | 3 | 60 |
| **Khereddine** | 10 % | 25 % | 25 % | 25 % | 15 % | 0 | 2 | 60 |
| **Le Bac et bord du port** | 5 % | 0 | 30 % | 45 % | 5 % | 15 % | 1 | 30 |

La fiche contient aussi : palette, part de commerces, écart de hauteur permis, familles de pièces préférées, densité de linge, de paraboles et d'enseignes, arbres.

- **La Petite Sicile** mélange immeubles neufs, bâtisses fanées et terrains vides qui attendent un promoteur. C'est un lieu central pour l'histoire : soigne-la.
- À la frontière de deux quartiers, les règles se mélangent sur **60 m**. Aucune ligne nette ne doit se voir.

### La hauteur

Quand la vraie hauteur est inconnue :

```
niveaux = arrondi(0.5 × mediane de la rue + 0.3 × typique du quartier + 0.2 × choix personnel)
```

Rue à 3, quartier à 2, choix de 5 : 3,1, donc **3 niveaux**.

Puis la règle des voisins. Un voisin est un bâtiment collé, ou à moins de 12 m du même côté de la rue :

```
niveaux = minimum(niveaux, niveaux du voisin + ecartMax)      répété jusqu'à ce que rien ne change
```

- `ecartMax` vaut 1 dans le tissu ancien et les maisons, 2 sur les avenues et le front de mer.
- On baisse seulement les hauteurs **inventées**. Une hauteur réelle ne change jamais, même surprenante : c'est la vraie ville.
- **Exceptions :** une tous les trois îlots au maximum, et toujours justifiée : hôtel, immeuble récent, chantier. Son voisin en parle : façade à l'ombre, pignon nu, panneau.
- En face, de l'autre côté de la rue : 3 niveaux d'écart au maximum.

### La rue

| Élément | Règle |
| --- | --- |
| **Lignes horizontales** | Deux voisins de la même époque alignent leurs planchers, à 30 cm près, dans 70 % des cas |
| **Groupes** | 2 à 5 bâtiments d'affilée peuvent avoir le même constructeur : même plan, mêmes balcons, couleurs et histoire différentes |
| **Couleurs** | Une teinte dominante par rue, deux secondaires, un accent. Jamais la même couleur exacte sur deux voisins |
| **Menuiseries** | Bleu, vert, blanc, brun ou bois selon le quartier. Deux couleurs dominantes par rue |
| **Répétition** | Aucune façade identique à moins de 60 m. Aucune porte identique parmi les 6 plus proches |
| **Rythme** | Pas plus de 4 bâtiments ordinaires sans un petit événement : arbre, commerce, passage, ruine, détail rare |
| **État** | Deux voisins ont au maximum 35 points d'écart, sauf ruine, chantier ou rénovation |

### Une ville qui se lit

Marcher de la mer vers le lac doit raconter quelque chose : façades soignées et rongées par le sel, puis avenue commerçante, puis rues d'habitation, puis arrière des maisons, voie ferrée et terrains. Fais varier `standing`, `etat` et `commerce` selon la distance à la mer, à l'avenue et au TGM, en plus du quartier.

## 7. Volumes et toits

### Hauteurs

| Partie | Ancien | Par étapes | Moderne | Récent |
| --- | --- | --- | --- | --- |
| Rez-de-chaussée commerce | 4,5 m | 3,8 m | 4 m | 4,2 m |
| Rez-de-chaussée logement | 4 m | 3,1 m | 3,2 m | 3,2 m |
| Étage courant | 3,8 m | 3,1 m | 3,2 m | 3 m |
| Muret du toit | 0,9 m | 1 m | 1 m | 1,1 m |

Immeuble moderne de 3 niveaux avec commerce : 4 + 3,2 × 2 + 1 = **11,4 m**.

Une hauteur réelle connue en mètres fixe le total : répartis alors la différence entre les étages.

### Formes

- **De base :** extrusion du contour exact, avec épaisseur de mur de 25 cm (40 cm pour l'ancien).
- **Variations :** dernier niveau en retrait de 1,5 à 3 m, loggia creusée, porche, galerie, angle coupé, avancée au-dessus du rez-de-chaussée (90 cm au maximum), cour couverte, annexe basse, étage ajouté sur une partie seulement.
- Un volume ne sort jamais de la parcelle, sauf balcon, corniche et avancée.
- Le système accepte les contours en L, en U, courbes, avec cour, et les murs qui ne sont pas à angle droit.

### Les toits

À La Goulette, presque tous les toits sont des **terrasses où l'on vit**. Le joueur y passera beaucoup de temps : ils comptent autant que les façades.

| Élément | Présence |
| --- | --- |
| Cage d'escalier avec porte | Toujours, à partir de 2 niveaux |
| Cordes à linge | 60 %, 85 % dans les quartiers populaires |
| Paraboles | 70 % des immeubles, une par foyer environ |
| Citerne | 45 % |
| Chauffe-eau solaire | 15 % |
| Fers en attente | 70 % des maisons par étapes |
| Pièce ajoutée | 25 % |
| Poulailler, pigeonnier, jardin en bidons | 8 % |
| Mobilier, matelas, parasol | 30 % |
| Ballon perdu, vieux vélo, poupée | 20 % |
| Enseigne au dos visible | Hôtels et commerces |

- **Les paraboles regardent toutes au même endroit.** Oriente-les vers **207°** (sud-sud-ouest), inclinées de 44°, ou vers **175°**, inclinées de 47°, avec 2° d'erreur. Personne ne saura dire pourquoi, mais des paraboles au hasard sonnent faux.
- Pente de 1 à 2 % vers une évacuation, traces d'eau autour, étanchéité rouge, grise ou argentée.
- Deux terrasses voisines sont séparées par un muret, parfois par un passage.

### Les toits et le déplacement

Les hauteurs de murets, d'annexes et d'écarts utilisent les seuils de `DEPLACEMENT.md` : 0,35, 1, 1,6 et 2,4 m. **Évite la zone floue** à moins de 5 cm d'un seuil.

- Chaque îlot a au moins **un accès au toit** depuis la rue : escalier, échelle, annexe, auvent.
- 40 % des îlots forment un chemin continu par les toits. L'outil le calcule avec les vraies portées de saut et le dessine en vert.
- Un cul-de-sac laisse toujours une façon de redescendre.

## 8. La façade

### Les travées

Une façade se découpe en colonnes régulières, les travées, puis en niveaux.

```
utile  = longueur - 2 × margeAngle                 (0.6 m)
nombre = arrondi(utile / largeurCible)             (3.2 m, selon le style)
largeur = utile / nombre                           (entre 2.4 et 4.2 m)
```

| Longueur | Travées | Largeur |
| --- | --- | --- |
| 3 m | 0 | Mur plein, ou une petite ouverture |
| 5 m | 1 | 3,8 m |
| 9 m | 2 | 3,9 m |
| 14,3 m | 4 | 3,28 m |
| 22 m | 6 | 3,47 m |

- Travée trop étroite : une de moins. Trop large pour une seule : bloque-la à 4,2 m et agrandis les marges.
- Les ouvertures s'alignent **verticalement**. C'est la règle qui fait qu'une façade paraît construite. Seules exceptions : l'escalier, les petites pièces d'eau et les étages ajoutés par la suite.
- Une façade courbe ou de biais se découpe de la même façon, le long de sa longueur.

### Les rythmes

| Style | Rythme fréquent |
| --- | --- |
| Ancien italien | Symétrique, travée centrale avec balcon |
| Art déco | Travée centrale en avancée, lignes verticales, angle arrondi |
| Maison à patio | Très irrégulier, grande porte décalée |
| Moderne | Répétition stricte, bandes, loggias |
| Par étapes | Chaque niveau a son rythme, **aucun n'est tout à fait aligné** |
| Récent | Grandes ouvertures, balcons filants décalés |

### De bas en haut

1. **Pied de mur :** soubassement de 40 à 90 cm, souvent plus foncé, carrelé ou repeint. C'est la partie la plus abîmée.
2. **Rez-de-chaussée :** commerces, porte, garage ou fenêtres hautes à grille.
3. **Bandeau** ou auvent.
4. **Étages courants.**
5. **Dernier niveau :** plus simple, plus décoré ou plus récent.
6. **Corniche, muret, silhouette du toit.**

### Mal faire, exprès

La perfection trahit l'ordinateur :

- 1 ouverture sur 15 est murée, réduite, remplacée ou décalée, **avec une raison** dans la biographie ;
- écarts de pose : ±2 cm et ±0,5° pour l'ancien et les maisons par étapes, presque rien pour le récent ;
- un mur ancien n'est pas tout à fait plat : 1 à 3 cm d'ondulation sur 3 m ;
- une seule bizarrerie par bâtiment. Deux, c'est un bug.

## 9. Fenêtres, portes, balcons

### Une fenêtre complète

1. **Un vrai trou** dans le mur, avec 12 à 25 cm de profondeur. L'ombre de l'embrasure fait la moitié du réalisme.
2. Encadrement, appui en pente avec goutte d'eau.
3. Cadre et vitrage.
4. Rideau, store ou carton, puis l'intérieur (partie 12).
5. Volet, avec son **état** : ouvert, entrouvert, fermé.
6. Grille, au rez-de-chaussée dans 85 % des cas, au premier dans 40 %.
7. Accessoires : pot, linge, climatiseur, cage à oiseaux.

Dimensions courantes, en cm : 60 × 60, 90 × 120, 120 × 120, 120 × 140, 140 × 210 (porte-fenêtre), 240 × 140. Appui à 90 cm, sauf porte-fenêtre et salle d'eau (150 cm).

**La fenêtre dit la pièce :** séjour large ou avec balcon, chambre moyenne, cuisine petite avec évacuation, salle d'eau haute et opaque, escalier décalé d'un demi-niveau. Le plan intérieur (partie 14) s'en servira.

### Les portes

| Porte | Dimensions minimales |
| --- | --- |
| Entrée de maison | 90 × 210 cm |
| Entrée d'immeuble | 120 × 230 cm |
| Commerce | 100 × 220 cm |
| Garage | 240 × 210 cm |
| Porte de toit | 80 × 200 cm |

- Elles utilisent le script `Porte` de `DEPLACEMENT.md`. **Toutes ont une vraie charnière**, même celles qui restent fermées pour l'instant.
- Une porte fermée **le montre** : cadenas, rideau baissé, poignée qui résiste. Jamais une fausse porte peinte à hauteur du joueur.
- Les belles portes bleues à clous, les heurtoirs et les encadrements de pierre restent pour les maisons anciennes et quelques villas. **Leur rareté fait leur beauté :** pas une carte postale à chaque coin.
- Autour : numéro, sonnette, compteur, marche usée, lampe, plante, chaise du voisin.

### Balcons

- Profondeur de 0,8 à 1,5 m. Garde-corps de 1 m. Toujours une porte-fenêtre derrière.
- Porteur visible : console, dalle ou poteau. Un balcon ne flotte pas.
- **Il sert :** 85 % ont quelque chose dessus. Linge, chaises, plantes, vélo, climatiseur, bouteille de gaz, tapis qui sèche.
- Vraie collision : on peut s'y accrocher, y tomber et descendre de l'un à l'autre.

### Les incompatibilités

`DictionnaireStyles` dit ce qui va ensemble. Trois exemples :

- cadre en aluminium coulissant sur une façade italienne : seulement si la biographie contient « fenêtres remplacées » ;
- garde-corps en verre : immeuble récent uniquement ;
- moucharabieh de bois : maison ancienne ou villa, jamais en série sur un immeuble.

## 10. Le temps qui passe

### La biographie

Chaque bâtiment reçoit 2 à 6 événements, **appliqués dans l'ordre** :

| Événement | Ce qu'il change |
| --- | --- |
| Construit | L'état de départ, l'époque |
| Étage ajouté | Autres fenêtres, autre enduit, raccord visible |
| Balcon fermé | Aluminium, vitres, briques ou canisses |
| Fenêtres remplacées | Une seule, un étage ou toutes |
| Rez-de-chaussée transformé | Porte murée, vitrine percée, linteau en béton |
| Repeint | Toute la façade, **un seul étage**, ou jusqu'où montait l'échelle |
| Réparé | Plaque d'enduit neuve, tuyau extérieur, câble ajouté |
| Inondé | Marque d'eau, enduit gonflé. Voir `METEO_2.md` |
| Partagé entre héritiers | Deux portes, deux couleurs, une cloison au milieu du balcon |
| Laissé vide | Volets fermés, courrier, plantes dans les fissures |
| Racheté | Panneau, palissade, chantier |

*Exemple : construite vers 1925 avec un balcon en fer. Partagée entre deux frères : une moitié ocre, une moitié blanche. Étage ajouté par le plus jeune, en briques jamais enduites. Rez-de-chaussée transformé en salon de coiffure. Inondée deux fois.* On doit pouvoir **deviner cette histoire** en regardant la façade.

La biographie est gardée en texte dans la fiche. Les habitants pourront un jour la raconter.

### L'usure

```
usure = age × 0.5 + (100 - etat) × 0.5 + 15 × sel
sel   = 1 - passage(50, 400, distance à la mer en m)
```

`age` va de 0 (neuf) à 100. `passage` est le passage doux des autres fichiers. Résultat limité entre 0 et 100.

**L'usure suit l'eau et la main**, jamais le hasard :

| Trace | Où elle apparaît |
| --- | --- |
| Coulures noires | Sous les appuis de fenêtre, les bords de toit, les évacuations |
| Rouille | Sous les fixations, les climatiseurs, les fers. Plus forte côté mer |
| Humidité, sel, enduit qui cloque | Bas des murs, façades vers la mer |
| Mousse et taches vertes | Au nord et à l'ombre |
| Couleur délavée | Au sud et à l'ouest |
| Peinture usée | Autour des poignées, à hauteur d'épaule, aux angles de rue |
| Fissures | Angles des ouvertures, raccords entre deux époques |
| Briques visibles | Là où l'enduit est tombé, étages jamais finis |
| Gomme et traces de pare-chocs | Garages, angles étroits |

### Les câbles et les tuyaux

Ils relient de **vrais points** : poteau, compteur, climatiseur, parabole. Un câble pend selon sa longueur, traverse la rue à 5 m de haut au minimum et entre dans le mur quelque part. Un tuyau descend jusqu'au sol. Rien ne s'arrête dans le vide.

## 11. Matières et relief

### Ce qui est vrai, ce qui est dessiné

| Détail | Méthode |
| --- | --- |
| Embrasure, balcon, corniche, volet, grille, marche, auvent | **Géométrie** |
| Moulure de plus de 2 cm, carreau décollé, gros trou d'enduit | Géométrie de près, relief dessiné au loin |
| Joints de briques et de pierres, carrelage, pavés, tôle ondulée | **Hauteur** (parallaxe) à moins de 8 m, normal map au-delà |
| Grain d'enduit, bois, fissures fines, coups de pinceau, écailles | **Normal map** |
| Zones brillantes, polies, humides | Rugosité |
| Coulures, réparations, tags, affiches, marques d'eau | **Décalcomanies** ou masque |
| Variations de teinte sur plusieurs mètres | Couleur, à grande échelle |

Règle simple : ce qui change **la silhouette ou l'ombre** est de la géométrie. Ce qui accroche la lumière est du relief dessiné.

### Trois échelles à la fois

Un mur crédible se lit à 50 m, à 5 m et à 50 cm :

1. **Grande :** taches et variations sur 5 à 15 m, pour casser la répétition.
2. **Moyenne :** la matière elle-même, avec son relief.
3. **Petite :** grain fin ajouté à moins de 3 m (*detail normal map*).

Le shader mélange aussi **deux versions** de la même matière avec un masque, pour qu'on ne voie jamais le motif se répéter.

### Les matières à prévoir

Enduit lisse, taloché, projeté, à la chaux en couches ; peinture écaillée ; brique creuse, brique pleine ; parpaing ; pierre de taille, moellons ; béton brut, béton éclaté avec fer visible ; carreaux émaillés ; mosaïque ; marbre usé ; carreaux de ciment ; bois peint, bois brut ; fer forgé, métal rouillé, tôle, aluminium ; verre clair, dépoli, armé, cassé ; tuiles vertes vernissées ; étanchéité de toit ; toile et canisses.

Pour chacune : couleur, normal, hauteur, rugosité, occlusion, et métal si besoin. Trois états : neuf, usé, abîmé.

### Choisir une texture

Pour **chaque** matière, dans cet ordre :

1. **La bibliothèque de l'équipe**, puis les sources de `CLAUDE.md`.
2. **4K d'abord, 2K sinon.** En dessous, seulement pour un petit objet.
3. **Regarde ses cartes avant de la télécharger.** C'est le critère le plus important :

| Carte | Quand l'exiger |
| --- | --- |
| **Normal map** | **Toujours**, pour toute surface qu'on voit à moins de 20 m |
| **Height map** | Dès que la matière a un vrai creux : briques, pierres, pavés, carrelage, tôle ondulée, enduit cassé, tuiles, bois à lattes |
| **Rugosité** | Toujours. Sans elle, un mur mouillé ne se voit pas |
| **Occlusion** | Si elle existe |

4. **Une 2K complète vaut mieux qu'une 4K avec seulement la couleur.** À qualité égale, prends celle qui a le plus de cartes.
5. Vérifie aussi : elle se répète sans raccord visible, aucune ombre n'est peinte dedans, sa taille réelle en mètres est connue, et sa licence est notée.
6. **Il manque une carte ?** Cherche une autre texture. Si rien ne convient, calcule la normal map à partir de la height map. Ne la devine pas à partir d'une photo en couleur, sauf en dernier recours, et note-le.
7. Dans Unity : couleur en sRGB, toutes les autres cartes en linéaire, normal map déclarée comme telle, vert vers le haut.
8. Essaie-la sous un **soleil rasant**, à 50 cm, 5 m et 50 m. Un relief trop fort fait plastique : commence à 70 % et ajuste.

Range le résultat dans `Docs/TEXTURES.csv` : matière, source, lien, taille, cartes présentes, licence, provisoire ou non.

### Le shader des façades

Un seul shader, `FacadeTunis`, reçoit pour chaque bâtiment :

| Information | Bits |
| --- | --- |
| Teinte dans la palette | 8 |
| Usure | 6 |
| Saleté | 6 |
| Variante de décor | 4 |
| Décalage personnel | 8 |
| **Total** | **32** |

- Passe-les avec **`SetShaderUserValue`** (Unity 6.3), qui accepte justement 32 bits par objet. **N'utilise pas `MaterialPropertyBlock`** : il désactive le GPU Resident Drawer. Vérifie dans la documentation de la version installée.
- La couleur vient de la **palette**, pas de la texture. Les images de couleur restent claires et neutres : une seule sert à toutes les teintes.
- Le shader lit `humiditeSol`, le sable, la neige et les marques d'eau de `METEO.md` et `METEO_2.md`. Un mur mouillé fonce d'abord en haut des surfaces exposées et sous les gouttières.
- Pas d'ombre ni de lumière peinte dans la couleur.
- **Réglage de relief** du joueur : la parallaxe se coupe sur les PC modestes, sans changer le reste.

### Netteté

512 pixels par mètre pour ce qu'on voit de près, 256 à partir du premier étage, 128 pour les toits lointains. Deux matières côte à côte ont la même netteté. Pour les sources en 4K, suis la partie 9 de `CLAUDE.md`.

### Les *trim sheets*

C'est **la** technique de base des façades. Une grande image contient des bandes horizontales : moulure, plinthe, cadre, latte, bord de béton. Chaque pièce pose ses faces sur la bande dont elle a besoin. Cent pièces différentes partagent alors une seule matière, avec couleur, normal, hauteur et rugosité.

| Bande | Sujet |
| --- | --- |
| 1 | Enduit et moulures : corniches, bandeaux, encadrements |
| 2 | Bois : cadres, volets, portes |
| 3 | Métal : ferronneries, grilles, rideaux de fer |
| 4 | Béton et ciment : dalles, appuis, balcons, murets |
| 5 | Carreaux et mosaïques |
| 6 | Bâtiments récents : aluminium, verre, joints, pierre mince |

- À 512 pixels par mètre, une image de 4096 pixels couvre 8 m avant de se répéter. Une bande de 128 pixels donne 25 cm, une de 256 donne 50 cm. Garde 8 pixels de marge entre deux bandes.
- L'image reste **neutre** : la teinte vient de la palette du shader.
- **Pièces de la bibliothèque :** pendant l'inventaire, note lesquelles ont leur propre texture. Replace leurs UV sur une bande avec un script Blender quand la forme s'y prête. Les pièces uniques et précieuses gardent la leur.
- Les grandes surfaces planes utilisent une matière qui se répète, pas une bande.

## 12. Les fenêtres et la nuit

### Derrière la vitre

Aucun trou noir et aucun miroir vide. Chaque fenêtre montre une **fausse pièce en profondeur**, calculée par le shader (*interior mapping*) : murs, plafond, fond, un meuble en silhouette. Elle bouge correctement quand on marche.

- 20 pièces types : séjour, chambre, cuisine, cage d'escalier, pièce vide, bureau, commerce fermé. Le type suit la partie 9.
- La plupart du temps, un rideau ou un volet en cache une partie : c'est plus vrai, et plus léger.
- Elle est remplacée par la vraie pièce dès que le bâtiment s'ouvre (partie 14).

### Les lumières racontent les gens

Une fenêtre s'allume parce que **quelqu'un est là**. Chaque logement a un foyer : couple, famille, personne âgée, étudiant, vide.

| Heure | Fenêtres allumées |
| --- | --- |
| 6 h à 8 h | 35 % |
| 8 h à 18 h | 5 %, plus par temps très sombre |
| 18 h à 23 h | 70 % |
| 23 h à 1 h | 25 % |
| 1 h à 6 h | 4 % : l'insomniaque, toujours le même |

- Teintes : jaune chaud, blanc, blanc froid, bleu mouvant d'une télé. Pendant un match, **beaucoup de télés bougent ensemble**.
- Les lumières changent une par une, au fil de l'heure, jamais toutes à la minute pile.
- Parfois une silhouette passe derrière un rideau, à moins de 40 m.
- Volets : fermés contre la chaleur l'après-midi en été, ouverts le matin, fermés la nuit au rez-de-chaussée.
- Coupure : `ReseauElectrique` éteint tout. Aucune fenêtre n'a sa propre règle.
- Au loin, l'éclairage est dans le shader. Les vraies lumières restent rares : entrées, enseignes, commerces.

**Presque aucun calcul.** Un foyer n'est **pas** un PNJ simulé derrière un mur : c'est quelques chiffres dans la fiche du bâtiment.

- Le shader décide seul si une fenêtre est allumée, avec l'heure et le numéro du logement. Aucun script ne tourne par fenêtre, et rien ne se met à jour à chaque image.
- Seuls les habitants composés à la main ont une vraie adresse suivie : leur fenêtre s'allume quand leur horaire les met chez eux. Un petit tableau, mis à jour quand ils entrent ou sortent.
- Un passant de la foule sort d'une porte plausible, choisie parmi les plus proches hors de vue. Il n'a pas de logement à lui.
- Un PNJ qui rentre chez lui disparaît de la scène : il ne coûte plus rien.

## 13. Commerces et enseignes

### Les placer

La carte d'abord. Sinon, selon la rue :

| Rue | Part de rez-de-chaussée commerciaux |
| --- | --- |
| Avenue principale, avenue des restaurants | 75 % |
| Rue proche d'une gare ou d'une place | 45 % |
| Rue d'habitation | 10 %, surtout aux angles |
| Ruelle | 3 % |

Types : café, restaurant de poisson, casse-croûte, épicerie, boulangerie, pâtisserie, pharmacie, coiffeur, barbier, téléphonie, quincaillerie, vêtements, boucherie, légumes, poissonnerie, garage, laverie, tabac, banque, agence immobilière, bureau, salle de sport, salle de mariage, dépôt.

- Jamais deux commerces identiques collés, **sauf les restaurants** et les garages, qui se regroupent.
- Une épicerie tous les 150 m environ : un vrai quartier en a une au coin.
- 12 % de rideaux baissés en permanence. Chacun a eu un métier : l'ancienne enseigne se devine encore.

### Les enseignes

- Noms **inventés**, écrits par l'équipe. Une fiche par nom : arabe, français, ou les deux.
- **L'arabe :** les lettres se lient et se lisent de droite à gauche. Unity ne le fait pas toujours tout seul. Vérifie, ou transforme le texte en image. **Un Tunisien relit chaque enseigne avant de la valider.** Aucun faux texte, même provisoire : laisse l'enseigne vide.
- Peintes à la main, caissons lumineux, lettres découpées, néons à moitié éteints, bâches imprimées.
- Horaires, rideau qui se lève, lumière, terrasse : liés à `HeureJeu` et au patron.

### Devant le bâtiment

Chaises et tables, présentoirs, congélateur, étal, parasol, poubelle, scooters, plantes, plots contre le stationnement. Laisse toujours **1,2 m de passage**, et pose des points d'activité pour les PNJ.

## 14. Phase 2 : les intérieurs

**Ne commence pas cette partie sans demande.** Mais la phase 1 doit déjà la rendre possible, sans refaire une seule façade.

### Ce que la phase 1 prépare tout de suite

- **Le plan** de chaque bâtiment est enregistré : niveaux, cage d'escalier, logements, position de chaque ouverture et type de pièce derrière.
- Les planchers sont à leur vraie hauteur, avec 25 cm de dalle.
- Les portes ont une charnière, un vrai trou et un seuil praticable.
- Chaque bâtiment a un champ `Ouverture` : fermé, rez-de-chaussée, entier.
- Un commerce fait au moins 3 × 4 m à l'intérieur, une fois les murs retirés. Sinon, il reste fermé ou se fond avec son voisin.

### Trois degrés

| Degré | Exemple | Contenu |
| --- | --- | --- |
| **0. Fermé** | La plupart des logements | Fausse pièce derrière la vitre |
| **1. Rez-de-chaussée** | Café, épicerie, coiffeur | Salle, comptoir, arrière-boutique, toilettes, sortie arrière une fois sur deux |
| **2. Entier** | Hôtel, planque, immeuble de mission | Hall, escaliers, couloirs, chambres, cave, toit |

### Les règles du plan

1. Commence par l'escalier et les murs porteurs, alignés sur tous les niveaux.
2. Relie chaque pièce à un couloir ou à une autre pièce. Aucune pièce sans porte.
3. **Les fenêtres existent déjà** : les cloisons s'adaptent à elles. Une cloison ne coupe jamais une fenêtre.
4. Une salle d'eau est contre une autre, d'un étage à l'autre.
5. Depuis l'intérieur, on voit **la vraie rue**, avec la vraie météo. Depuis la rue, on voit la vraie pièce.

### Des pièces faites pour une caméra à la troisième personne

| Élément | Minimum |
| --- | --- |
| Pièce principale | 3 × 3 m |
| Plafond | 2,7 m, 3,2 m dans un commerce |
| Couloir | 1,3 m |
| Porte intérieure | 90 × 210 cm |
| Escalier | 1,1 m de large, marches de 17 cm de haut et 28 de profondeur |
| Passage entre deux meubles | 90 cm |

### Meubler

Chaque type de pièce a un **programme** : meubles obligatoires, fréquents, rares, et leurs relations.

1. Place d'abord ce qui est lié à un mur : comptoir, lit, évier, étagères.
2. Puis les ensembles : table et chaises, canapé et télé.
3. Puis les petits objets, posés sur de vraies surfaces : tasses, facture, cendrier, photo de famille.
4. Enfin le désordre, selon le foyer et le standing.
5. Vérifie : un chemin de 90 cm relie toutes les portes, chaque chaise est accessible, rien ne bloque une fenêtre ou une prise de couvert.

**Une pièce appartient à quelqu'un.** Le foyer décide des objets : filets de pêche, trophée de foot, livres de classe, médicaments, valise jamais défaite. Trois objets personnels au minimum.

### Programmes à prévoir

| Lieu | Contenu particulier |
| --- | --- |
| **Café** | Salle, comptoir, chicha, télé du match, terrasse, arrière-salle de cartes |
| **Épicerie** | Rayons serrés, comptoir, **carnet de crédit** (réputation du guide PNJ), réserve |
| **Restaurant** | Salle, cuisine en service, vivier, passage du serveur, sortie de livraison |
| **Hôtel** | Réception, casier à clés, ascenseur en panne ou non, couloirs, 4 types de chambres, buanderie, cuisine, locaux du personnel, toit |
| **Planque** | Entrée discrète, guetteur, au moins **deux sorties**, passage par le toit, cachettes, table, matelas, cartes, argent |
| **Appartement** | Entrée, séjour, cuisine, chambres, balcon réel |
| **Autres** | Pharmacie, coiffeur, atelier, bureau, poste, hammam, salle de mariage |

### Entrer sans écran de chargement

1. À 25 m, la pièce se prépare en silence. Elle doit être prête avant 5 m.
2. La main pousse la porte. L'œil s'habitue, comme dans `VIE_DE_LA_VOITURE.md`.
3. Les sons de la rue s'étouffent, ceux de la pièce apparaissent.
4. À 60 m après la sortie, la pièce se range, mais **son état est gardé** : objets déplacés, vitres cassées, taches, tiroirs vides.
5. Si elle n'est pas prête, la porte résiste un peu : quelqu'un la retient, le verrou tourne. Jamais d'écran noir.

8 intérieurs chargés en même temps au maximum, et 1 seul détaillé en entier.

### Vie et règles

- Horaires d'ouverture, patron, clients avec points d'activité. Fermé, on peut toquer, attendre ou entrer par effraction.
- PNJ, police, témoins, couvert, bruit et météo fonctionnent à l'intérieur comme dehors. La pluie n'y entre que par une fenêtre ouverte ou une fuite.
- Une poursuite peut traverser un commerce, de la rue à la cour.
- Un intérieur se génère une fois, puis se sauvegarde, comme une façade. Les lieux importants sont faits à la main.

## 15. Le lien avec le reste du jeu

Le générateur connaît déjà la forme de tout. Il pose donc lui-même ce que les autres systèmes attendent :

| Système | Ce que le bâtiment fournit |
| --- | --- |
| **Déplacement** | Collisions simples, bords à attraper, murets, échelles, portes |
| **Couvert** | Angles, murets et poteaux, mesurés comme dans `DEPLACEMENT.md` |
| **Tir** | Type de matière pour l'impact, le son et ce qui traverse |
| **Météo** | Points `Abri` sous auvents et porches, `CarteAbri`, gouttières, fuites, marques d'eau, linge, toits habités |
| **Résonance** | Rue ouverte, rue étroite, porche, selon `VIE_DE_LA_VOITURE.md` |
| **PNJ** | **Une adresse pour chaque habitant composé à la main** : bâtiment, étage, fenêtre, porte. On peut voir sa lumière et le voir sortir |
| **Points d'activité** | Seuils, bancs, terrasses, balcons, murs où s'adosser |
| **Quartier** | Argent local, entraide, police, pression immobilière du guide PNJ |
| **Téléphone et taxi** | Adresses et lieux avec un nom |
| **Murs qui parlent** | Des candidats pour `MurExpressif` : aveugles, visibles, bien placés. Voir `LES_MURS_PARLENT.md` |
| **Places** | Un endroit devant sa porte pour la chaise ou l'objet de chaque habitant composé à la main |
| **Carte** | Contour, nom et type de chaque bâtiment |

### Un quartier qui change

Le guide PNJ prévoit des lieux qui évoluent. Chaque bâtiment accepte donc des états : **habité, à vendre, vide, inondé, en travaux, rénové, muré, démoli.** Changer d'état modifie seulement les pièces concernées et garde le reste.

- Quand la pression immobilière monte, les façades sont repeintes une à une, les enseignes changent de langue et de style, le linge disparaît des balcons.
- Un changement se fait hors de vue ou la nuit, avec un signe avant et une trace après.
- 30 bâtiments au maximum changent pendant une partie, choisis par l'histoire et les règles. La fiche de départ n'est jamais modifiée : l'évolution se range dans la partie du joueur.

## 16. L'outil et la sauvegarde

### Deux fichiers pour un bâtiment

- **`FicheBatiment`** : toutes les décisions, la biographie, la liste des pièces avec leur position, le plan, les retouches. C'est **la vérité**. Un fichier texte lisible par carré de 100 m, suivi par Git.
- **Les maillages** : fabriqués à partir de la fiche. On peut les effacer et les refaire à l'identique.

La génération se fait **dans l'éditeur, jamais pendant le jeu**.

### La fenêtre « Tunis Noir > Ville > Bâtiments »

| Bouton | Effet |
| --- | --- |
| Générer | Un bâtiment, une rue, un îlot, un quartier, toute la ville |
| **Relancer une seule décision** | « Autre couleur », « autres fenêtres », sans toucher au reste |
| **Verrouiller** | Le bâtiment ne changera plus jamais |
| Retoucher | Remplacer, déplacer ou retirer une pièce. La retouche survit à une nouvelle génération |
| Fait à la main | Remplace le bâtiment par un modèle, à la même place |
| Copier le style | Applique la famille d'un bâtiment à un autre |
| Bannir une pièce | Ici, dans ce quartier ou partout |
| Vues de contrôle | Colorie la ville par hauteur, époque, état, type ou problème |
| Comparer | Affiche une photo de l'équipe à côté du bâtiment |
| Rapport | Compte les bâtiments, les pièces les plus vues, les erreurs |

- La génération peut s'arrêter, reprendre et s'annuler. Un bâtiment raté n'arrête pas les autres.
- Changer les règles ne modifie **rien** de déjà sauvegardé. L'outil propose les bâtiments à refaire, et montre avant et après.
- **Relis ton travail en images :** pour chaque rue, produis une élévation de face et une vue depuis le trottoir, à 1,60 m de haut. Regarde-les vraiment avant de continuer.

### Le bâtiment étalon

L'équipe fait **un bâtiment à la main**, aussi beau que possible, dans la zone de test. C'est le niveau à atteindre. Un par grand style, si possible.

Après chaque série générée, l'outil compare :

| Mesure | Ce qu'on compare |
| --- | --- |
| Densité de détails | Pièces et traces par mètre carré, au rez-de-chaussée, au milieu et en haut |
| Profondeur | Part de la façade en vraie géométrie, épaisseur des ombres à midi et le soir |
| Couleurs | Nombre de teintes, contraste, usure |
| Répétition | Pièces identiques visibles en même temps |
| Coût | Triangles, matières, mémoire |

1. Il produit des images côte à côte : même heure, même angle, même distance (3, 15 et 60 m).
2. Il signale les bâtiments à plus de 25 % de l'étalon, avec la mesure en cause.
3. Regarde vraiment les images et écris **ce qui manque**, en une phrase par bâtiment.
4. **L'équipe garde le dernier mot**, à l'œil. Une ruelle pauvre n'a pas à être aussi riche que l'avenue : compare toujours au même type de quartier.

### Les références de l'équipe

- **Photos et vidéos prises sur place :** la meilleure source, pour les textures comme pour les proportions. Range-les par rue dans `Docs/References/`.
- **Ce qui décide du style est l'atmosphère du quartier**, mesurée sur ces photos : couleurs, volets, étages, paraboles, état. Compte sur au moins 30 façades par quartier, puis corrige les fiches de la partie 6.
- **Google Maps et Street View :** seulement pour regarder et comprendre. N'en tire ni texture, ni modèle, ni tracé, et ne télécharge pas ses images en série. Les formes viennent d'OpenStreetMap.

## 17. La fluidité

L'objectif reste celui de `CLAUDE.md`. Une ville entière ne tient que si **la même pièce sert partout**.

| Distance | Ce qu'on dessine | Triangles par bâtiment |
| --- | --- | --- |
| 0 à 40 m | Pièces complètes, partagées entre tous les bâtiments | 15 000 en moyenne, 40 000 au maximum |
| 40 à 150 m | Un seul maillage simplifié, relief en normal map | 2 500 |
| Plus de 150 m | Volume simple, façade réduite à une image | 200 |
| Plus de 400 m | L'îlot entier en un seul objet | 1 500 pour l'îlot |

- **GPU Resident Drawer**, rendu Forward+ et *GPU occlusion culling* activés : une ruelle cache presque toute la ville.
- **Depuis la mer et le lac**, toute la ville se voit d'un coup et rien ne se cache : voir la partie 5 de `TERRAIN.md`.
- 12 matières partagées au maximum pour les façades. Une nouvelle matière demande une bonne raison.
- Les petits objets disparaissent à 30 m, les câbles à 80 m, avec un fondu.
- Passage d'une version à l'autre en fondu de points, jamais d'un coup.
- Ombres : pièces détaillées jusqu'à 40 m, volumes simples ensuite.
- Carrés de 100 m chargés avec Addressables, dans le sens du déplacement. À 130 km/h, on parcourt 36 m par seconde : garde **250 m d'avance**.
- Collisions : volumes simples pour les murs, précises pour les balcons, murets et bords. Aucune collision sur le décor de plus de 40 m.
### Les techniques, et qui s'en occupe

| Technique | À quoi elle sert | Travail à faire |
| --- | --- | --- |
| ***Frustum culling*** | Ne pas dessiner ce qui est hors du champ de la caméra | Unity le fait seul. Il faut des objets de taille raisonnable : **un objet géant pour toute la ville l'annule** |
| ***Occlusion culling*** | Ne pas dessiner ce qui est caché derrière un mur | Version GPU, sans calcul préparé. Une ville de ruelles en profite énormément. Ajoute l'occlusion préparée seulement si une mesure la justifie |
| ***Object pooling*** | Réutiliser au lieu de créer et de détruire | Pour ce qui **apparaît et disparaît** : PNJ, voitures, sons, impacts, papiers. Les bâtiments, fixes, se chargent par carrés |
| ***Mesh quantization*** | Alléger les points des modèles | Voir plus bas |
| ***Trim sheets*, matières partagées** | Moins de matières, moins de mémoire | Partie 11 |
| **Dessin par lots** | Dessiner mille fois la même fenêtre d'un coup | GPU Resident Drawer |
| **Versions allégées** | Moins de triangles au loin | Tableau plus haut. Regarde aussi *Mesh LOD* si la version d'Unity le propose |
| **Compression des textures** | Quatre à huit fois moins de mémoire | BC7 pour la couleur, BC5 pour les normal maps. Rugosité, occlusion et hauteur dans **une seule image**, une par canal |
| ***Mipmap streaming*** | Ne charger en 4K que ce qu'on voit de près | Activé, avec un budget |

**Alléger les points sans casser les joints**

- Dans Unity, `Vertex Compression` réduit la mémoire de la carte graphique. `Mesh Compression`, sur l'import, réduit surtout la place sur le disque. **Les deux ne s'additionnent pas :** `Mesh Compression` doit rester sur « Off » pour que `Vertex Compression` fonctionne. Il faut aussi `Read/Write` décoché et un modèle sans squelette.
- Compresse les **normales, tangentes, couleurs et UV**. **Garde les positions en pleine précision** sur les pièces modulaires : sinon, des fentes d'un pixel apparaissent entre deux murs.
- Décoche `Read/Write` sur tout ce que le code ne modifie pas. Attention : `DegatsVisibles` de la voiture, lui, en a besoin.

**Mesurer avant d'optimiser :** regarde d'abord le Profiler et le Frame Debugger. Une technique ajoutée sans mesure complique le code pour rien.

- Budget sous 1080p sur un PC modeste : 4 ms de carte graphique et 1 ms de processeur pour tous les bâtiments. Textures de bâtiments : 900 Mo de mémoire vidéo au maximum.

## 18. Les idées en plus

Classées par effet obtenu pour le travail demandé. Les six premières font partie de la phase 1.

1. **La maison disparue.** Deux maisons étaient collées, l'une a été démolie. Sur le mur de celle qui reste, à côté du terrain vide, on voit encore l'empreinte des pièces de l'autre, étage par étage : carreaux de cuisine, ligne d'un escalier, papier peint, conduit noirci. Une histoire entière sans un mot.
2. **L'enseigne fantôme.** Sous la peinture d'un commerce, on lit encore l'ancien nom.
3. **Le repeint du candidat.** Une façade fraîche, avec la forme d'une affiche électorale restée dessous.
4. **La ligne du partage.** Deux héritiers, deux couleurs, et une limite tracée au millimètre au milieu d'une corniche.
5. **Le propriétaire patient.** Dans la Petite Sicile, un immeuble habité laissé sans entretien, exprès, à côté d'une affiche « résidence de standing ». La critique est dans la rue.
6. **Les bruits derrière les murs.** Selon l'heure : vaisselle, télé, dispute, bébé, radio, prière au loin, perceuse. Chaque fenêtre ouverte est un petit haut-parleur, 4 au maximum à la fois.
7. **Les odeurs qui se voient :** fumée de grillades, vapeur d'une cuisine, buée d'un hammam, linge propre.
8. **Le voisin en travaux.** Une maison avance pendant toute la partie : parpaings, coffrage, enduit, puis fenêtres. Ou s'arrête faute d'argent.
9. **Les sonnettes.** Des prénoms effacés, ajoutés, collés. Le joueur peut sonner et partir. Quelqu'un finira par reconnaître sa voix.
10. **Les chats ont leurs toits.** Quelques passages trop étroits pour le joueur, mais pas pour eux. Les suivre montre parfois un vrai raccourci.
11. **La fenêtre du joueur.** Il peut reconnaître la sienne depuis la rue, avec sa lumière et ses volets comme il les a laissés.
12. **Le détail signé.** Chaque membre de l'équipe cache un carreau à ses initiales. Une chasse au trésor pour plus tard.

### Fabriquer une maison disparue

1. **L'endroit :** un mur mitoyen devenu visible, à côté d'un terrain vide de la carte ou d'une ruine enlevée. **3 ou 4 dans toute La Goulette**, à plus de 200 m l'une de l'autre, dont au moins une dans la Petite Sicile.
2. **La maison absente existe dans les données.** Génère sa fiche normalement : niveaux, pièces, escalier, époque, foyer. Ne construis pas ses murs : garde seulement son plan.
3. **Projette ce plan sur le mur qui reste**, étage par étage :

| Trace | Méthode |
| --- | --- |
| Contour de la façade et du toit | Changement net d'enduit, cicatrice de briques arrachées |
| Planchers | Ligne horizontale, trous de poutres tous les 60 cm, bouts de poutres sciés |
| Chambre | Papier peint ou peinture d'une couleur vive, protégée du soleil |
| Cuisine, salle d'eau | Carreaux jusqu'à 1,50 m, tuyau coupé, forme de l'évier |
| Escalier | Ligne en dents de scie, marques de marches |
| Cheminée ou four | Bande noire qui monte |
| Vie | Rectangle plus clair d'un cadre, clou encore planté, interrupteur, traits de la taille d'un enfant |

4. **Un vrai relief là où ça se voit :** bouts de poutres, briques arrachées et carreaux à moitié tombés, en géométrie sur 5 à 15 cm. Le reste en couleur, normal map et hauteur.
5. **Au sol :** gravats, seuil de porte qui ne mène nulle part, herbes, chat, voiture garée là où était le salon.
6. **Autour :** palissade, panneau de promoteur délavé, ou rien du tout.
7. Le papier peint se décolle et pâlit au fil de la partie. La pluie fait couler ses couleurs.
8. **Quelqu'un s'en souvient.** Un ancien peut s'arrêter devant et montrer « sa » chambre. Prévois seulement le point d'activité et le nom du foyer disparu.

### Et la suite

L'art urbain, le mur des enfants, l'usure, les papiers et tout ce qui se lit sur les murs ont leur propre fichier : `LES_MURS_PARLENT.md`. Garde les motifs de carreaux des maisons disparues **uniques** : ce fichier s'en sert. Ici, prépare seulement les emplacements. **N'ajoute aucun tag ni aucune affiche au hasard** sur les murs réservés.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `InventairePieces` | Script Blender (Python) | Liste, planches, export de la bibliothèque |
| `PieceArchi` | ScriptableObject | Une pièce et ses règles |
| `CataloguePieces` | ScriptableObject | Recherche par catégorie, style, taille |
| `DictionnaireStyles` | ScriptableObject | Familles, accords, incompatibilités |
| `FicheQuartierArchi` | ScriptableObject | Proportions, palette, hauteurs d'un quartier |
| `ImportCarte` | Éditeur | OpenStreetMap, conversion, nettoyage, corrections |
| `HasardStable` | Classe C# sans Unity | Un tirage par décision, toujours le même |
| `LieuSpecial` | Données | Type, zone, rayon d'influence, sûr ou deviné |
| `AnalyseParcelle` | Classe C# sans Unity | Murs, rues, mitoyens, cours |
| `CoherenceVille` | Classe C# sans Unity | Hauteurs, voisins, groupes, répétitions |
| `GrammaireFacade` | Classe C# sans Unity | Travées, niveaux, ouvertures |
| `BiographieBatiment` | Classe C# sans Unity | Événements et usure |
| `ConstructeurBatiment` | Éditeur | Volumes, trous, pièces, toits |
| `ConstructeurVersions` | Éditeur | Versions allégées, îlots |
| `FicheBatiment` | Données | Tout ce qui est sauvegardé |
| `FenetreBatiments` | Éditeur | L'outil de la partie 16 |
| `ControleVille` | Éditeur | Contrôles, rapport, images |
| `Batiment` | MonoBehaviour | Adresse, état, ouverture, lien avec les autres systèmes |
| `FenetresVivantes` | Service | Lumières, volets, silhouettes |
| `EnseigneCommerce` | MonoBehaviour | Nom, horaires, rideau |
| `PlanInterieur`, `ProgrammePiece`, `PieceMobilier` | Phase 2 | Plans, meubles, objets |

- Les décisions ne connaissent ni les maillages ni la scène. On peut tester **toute la ville en chiffres**, sans rien afficher.
- Si un système voisin n'existe pas encore, pose le point vide et note-le.

## Ordre de création

1. **L'inventaire** de la bibliothèque et ses planches. Fais aussi la liste des manques.
2. **La carte** de toute La Goulette, nettoyée, en blocs gris à la bonne place, puis **la liste des lieux spéciaux**.
3. **`HasardStable`, les fiches de quartier et les hauteurs**, avec la vue de contrôle en couleur.
4. **La façade** en pièces grises sur la zone de test : avenue Roosevelt et la place à côté, latitude 36.8165 à 36.8195, longitude 10.3045 à 10.3085.
5. **Volumes et toits**, puis les chemins par les toits.
6. **Les vraies pièces**, la sauvegarde, le verrou et les retouches.
7. **Les matières et le relief.**
8. **La biographie et l'usure.**
9. **Les fenêtres, la nuit, les commerces.**
10. **Les versions allégées** et le chargement par carrés.
11. **Arrête-toi ici et montre la zone de test** : 10 images, le rapport et les chiffres de fluidité. **Attends la validation de l'équipe.**
12. Après validation : **toute La Goulette**, un quartier à la fois. Une série d'images par quartier.
13. Le lien avec les autres systèmes (partie 15).

La phase 2 viendra sur demande, en commençant par un café, une épicerie, un hôtel et une planque.

## Tests

- [x] Le nombre de bâtiments de la scène est celui de la carte, moins les cas notés dans le rapport *(`GouletteCarte` : 1169 sur 1170)*
- [x] Chaque étiquette du tableau trouvée dans le fichier donne un `LieuSpecial`, ou une ligne expliquant pourquoi non *(`GouletteCeQueCest` : 244 lieux, 0 perdu)*
- [x] Aucun coin de bâtiment ne s'écarte de plus de 30 cm de la carte *(menu « Vérifier la carte et le sol » : 29 cm au pire. 76 bâtiments mis à part : ils se chevauchent dans la carte, donc coupés)*
- [x] Une rue mesurée dans le jeu a la bonne longueur, à 1 % près *(`GouletteCarte`)*
- [ ] Générer deux fois, dans deux ordres différents, sur deux ordinateurs : fiches identiques
- [ ] Changer les volets d'un bâtiment ne change ni sa couleur, ni ses portes, ni ses voisins
- [ ] Ajouter 50 pièces au catalogue ne modifie aucun bâtiment déjà sauvegardé
- [ ] Un bâtiment verrouillé ou fait à la main survit à une génération complète de la ville
- [ ] Effacer tous les maillages, puis les refaire depuis les fiches : résultat identique
- [ ] Aucune hauteur réelle modifiée. Entre deux voisins inventés, l'écart permis est toujours respecté
- [ ] Façades de 5, 9, 14,3 et 22 m : 1, 2, 4 et 6 travées
- [ ] Aucune fenêtre sur un mur mitoyen, aucune fenêtre coupée par un plancher ou un angle
- [ ] Chaque bâtiment a une porte accessible depuis la rue, et le personnage passe
- [ ] Chaque balcon a une porte-fenêtre, un support et une collision
- [ ] Aucune façade identique à moins de 60 m, aucune porte identique parmi les 6 plus proches
- [ ] Aucune pièce ne dépasse sur la route à moins de 4,5 m de haut
- [ ] Toutes les paraboles regardent dans l'une des deux directions
- [ ] Chaque îlot a un accès au toit et une façon d'en redescendre
- [ ] Chaque matière vue à moins de 20 m a une normal map et une rugosité. Chaque matière à creux a une height map
- [ ] Maison disparue : les traces d'escalier, de planchers et de pièces correspondent au même plan
- [ ] Éteindre ou allumer toutes les fenêtres de la ville ne change pas le temps processeur de façon mesurable
- [ ] Aucun câble ni tuyau ne s'arrête dans le vide
- [ ] Deux heures de soleil rasant : les reliefs s'éclairent du bon côté
- [ ] Collé à un mur modulaire, à toutes les distances : aucune fente visible entre deux pièces
- [ ] Aucun vrai nom de commerce, et aucune enseigne en arabe non relue
- [ ] Zone de test, de nuit, sous la pluie, avec 25 PNJ : l'objectif de fluidité est tenu
- [x] Traverser la ville à 130 km/h : aucun bâtiment n'apparaît sous les yeux du joueur *(`GouletteA130`, en blocs gris : à refaire avec les façades)*
- [ ] Une personne qui connaît La Goulette reconnaît le quartier sur 7 images sur 10, sans légende

## À ne pas faire maintenant

- Le reste du Grand Tunis
- Les intérieurs, sauf ce qui les prépare
- La destruction complète d'un bâtiment
- Acheter ou aménager un logement
- Générer un lieu de culte ou un monument

## À régler en jouant

Mets la caméra à hauteur d'homme et marche 5 minutes sans but. Commence par les **hauteurs et les largeurs de rue** : si elles sont fausses, aucun détail ne sauvera la ville. Ensuite, les répétitions : dès que tu reconnais une fenêtre, baisse son poids. Enfin, l'usure : partout au même niveau, elle ne raconte plus rien. Si quelqu'un s'arrête devant une façade banale et se demande qui habite là, c'est réussi.
