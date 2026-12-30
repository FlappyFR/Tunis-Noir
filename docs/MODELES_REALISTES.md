# Tunis Noir : des modèles réalistes

Ce fichier fixe **la qualité de chaque modèle et de chaque matière du jeu** : fenêtres, portes, balcons, mobilier, objets. Une première série a été refusée par l'équipe : modèles plats, sans matière, briques modélisées une par une. Ce fichier existe pour que cela n'arrive plus.

- **Il passe avant les autres documents** pour tout ce qui touche à l'aspect d'un modèle ou d'une matière.
- `BATIMENTS.md` dit **quoi** fabriquer et où le poser. Ce fichier dit **comment**.
- **Tout se fait dans Blender, et seulement dans Blender.** N'ouvre pas Unity, n'y importe rien, n'écris aucun shader ni script pour lui. Son tour viendra sur demande, une fois les modèles acceptés.
- **Le but est une bibliothèque de pièces séparées.** N'assemble aucune façade ni aucun bâtiment : la génération modulaire s'en chargera.
- **Le travail : refaire les modèles déjà créés, tous, et seulement ceux-là.** Même liste, mêmes noms, mêmes dimensions. N'ajoute aucune nouvelle pièce : le tableau « Min. / Idéal » de `BATIMENTS.md` ne s'applique pas ici.
- **Aucun mur n'est modélisé.** La génération crée les murs aux dimensions de la carte. Ici, on prépare seulement leurs **matières** : enduit, brique, pierre, béton. Pour les juger, on les pose sur un panneau d'essai qui n'est jamais livré.
- **Un modèle sans matière complète n'existe pas.** On ne fait jamais « la forme d'abord, les textures plus tard ».

| Partie | Sujet | Partie | Sujet |
| --- | --- | --- | --- |
| 1 | Les sept règles | 8 | Usure et saleté |
| 2 | Trier l'existant | 9 | Les recettes, pièce par pièce |
| 3 | D'où vient un modèle | 10 | Le fichier Blender et la salle d'examen |
| 4 | Géométrie ou relief dessiné | 11 | Le poids |
| 5 | Les cartes d'une matière | 12 | Le contrôle |
| 6 | La hauteur | 13 | L'ordre, avec deux paliers |
| 7 | La forme | 14 | Si c'est encore raté |
| | | 15 | Pour aller plus loin |

## 1. Les sept règles

1. **Une photo avant un modèle.** Aucune pièce ne se fait de mémoire.
2. **Le relief fin est dessiné, pas modélisé.** Joints de briques, grain, fissures : normal map et height map.
3. **La silhouette est modélisée, pas dessinée.** Embrasure, appui, volet, barreau : vraie géométrie.
4. **Toute matière a au moins quatre cartes :** couleur, normal, rugosité, occlusion. Une cinquième, la hauteur, dès qu'il y a un creux.
5. **Aucune arête parfaitement vive, aucune surface parfaitement propre, aucune rugosité constante.** Ce sont les trois signes d'un objet faux.
6. **On juge sur une image rendue, sous un soleil rasant.** Un script qui se termine sans erreur ne prouve rien sur la beauté.
7. **Une pièce validée avant de passer aux autres.** Voir la partie 13.

**Interdits**

- Une couleur unie à la place d'une texture.
- Des briques, pavés, carreaux ou lattes fines modélisés un par un sur une surface plane.
- Une matière faite de nœuds calculés (bruit, briques, Voronoï) : elle sera perdue à l'export. Seules des **images** donnent la matière. Un effet calculé est enregistré en image avant d'être gardé.
- Une normal map devinée à partir d'une photo en couleur, sauf dernier recours noté.
- Un modèle complexe (visage, ferronnerie à volutes, sculpture, plante) écrit point par point dans un script. Cherche un scan ou un modèle existant.
- Annoncer « réaliste » ou « terminé » sans avoir ouvert et regardé les images de contrôle.

## 2. Trier l'existant

**N'efface rien.** Fais un enregistrement Git, puis classe chaque modèle déjà créé dans `Docs/TRI_MODELES.csv` :

| Classe | Quand | Quoi faire |
| --- | --- | --- |
| **À habiller** | Bonne forme, bonnes dimensions, pas de matière | Garder la forme, refaire UV et matière |
| **À simplifier** | Relief fin en géométrie | Remplacer par une surface plane avec normal et hauteur |
| **À refaire** | Silhouette ou proportions fausses | Repartir de la partie 3 |
| **À remplacer** | La bibliothèque ou un scan gratuit fait mieux | Prendre l'autre modèle |

Dans le doute entre deux classes, prends la seconde. Les anciens fichiers vont dans `Rebut/`, hors du jeu, jusqu'à ce que l'équipe accepte leur suppression.

**Cherche aussi pourquoi c'était plat.** Vérifie dans cet ordre et note la réponse dans `Docs/JOURNAL.md` :

1. Les matières sont-elles vraiment assignées, et leurs images trouvées ?
2. La normal map passe-t-elle par un nœud *Normal Map*, avec l'image en « Non-Color » ?
3. Les UV existent-elles, à la bonne échelle ?
4. La hauteur est-elle branchée, ou oubliée ?
5. La scène a-t-elle un soleil, un ciel, des reflets et de l'occlusion ambiante ? Une belle matière dans une lumière plate reste plate.

## 3. D'où vient un modèle

Descends cette liste et **arrête-toi à la première ligne qui convient** :

1. **La bibliothèque de l'équipe**, sur une copie (`BATIMENTS.md`, partie 2).
2. **Un modèle scanné ou soigné, gratuit** : Poly Haven d'abord, puis Sketchfab et l'Asset Store gratuit. Licence notée.
3. **Un modèle existant modifié** : autres dimensions, autre matière, pièces recombinées.
4. **Une forme simple habillée par une *trim sheet*** ou une matière scannée. C'est le cas de la plupart des cadres, portes et appuis.
5. **Un modèle très détaillé, dont on enregistre le relief sur un modèle léger** (*bake*, partie 5).

Utilise le skill Blender adapté s'il est installé. Fabriquer de zéro par script marche bien pour ce qui est **droit et régulier**. Pour le reste, cherche. Si un compte est nécessaire, note le lien dans `Docs/A_TELECHARGER.md` et continue avec une autre pièce.

### La fiche avant le modèle

Avant d'ouvrir Blender, écris cinq lignes dans `Docs/Preuves/<nom>/fiche.md` :

- **photo de référence** : fichier ou lien, avec la licence. Photos de l'équipe d'abord ;
- **dimensions réelles** en cm ;
- **trois détails qui la rendent vraie** (« le bas du volet est gonflé par l'eau ») ;
- **ce qui sera géométrie, hauteur, normal map ou décalcomanie** ;
- **matières utilisées** et budget de triangles.

Google Street View sert seulement à regarder. N'en tire aucune image.

## 4. Géométrie ou relief dessiné

La question à poser : **« Est-ce que ça change le contour vu de côté, ou l'ombre portée à 5 m ? »**

| Détail | Profondeur | Méthode |
| --- | --- | --- |
| Grain, pores, coups de pinceau, fissure fine | Moins de 3 mm | Normal map, avec grain de près |
| Joint de brique, de carrelage, de pavé, lattes, enduit écaillé | 3 mm à 3 cm | **Height map + normal map** |
| Moulure, cadre, lame de volet, appui, tôle ondulée au bord | 1 à 5 cm, visible de profil | Géométrie simple + *trim sheet* |
| Embrasure, balcon, corniche, marche, barreau, gros trou | Plus de 5 cm | Géométrie |
| Coulure, tache, affiche, tag, petite réparation | Presque rien | Décalcomanie ou masque |
| Grillage fin, feuillage, linge usé, papier déchiré | Contour découpé | Plan avec découpe nette (*alpha clipping*) |

### Le mur de briques : l'exemple à ne plus rater

Un mur de 10 × 3 m contient environ 1 700 briques.

| Méthode | Triangles | Résultat |
| --- | --- | --- |
| Briques modélisées | **Plus de 20 000** | Arêtes de plastique, scintillement au loin. Un seul mur dépasse le budget moyen d'un bâtiment entier |
| Un plan sans relief | 2 | Papier peint |
| **Plan + couleur + normal + hauteur + rugosité + occlusion** | **2** | Joints creux, ombres qui bougent avec le soleil |

**La bonne version, dans l'ordre :**

1. Le mur est un simple plan, créé par la génération avec ses trous de fenêtres. Ici, on prépare la suite.
2. Une matière de briques scannée, en 4K sinon 2K, avec ses cinq cartes.
3. Échelle réelle : compte les rangées. Avec des briques de 6,5 cm et des joints de 1 cm, il y a **13 rangées par mètre**.
4. Hauteur : joints creusés de 8 à 12 mm.
5. **Aux angles et autour des ouvertures, vraie géométrie :** la hauteur dessinée ne change pas le contour, et un angle reste plat. Prépare des pièces séparées pour les cacher : chaînage, encadrement, petits groupes de briques qui dépassent de 5 à 15 mm. Entre 10 et 30 briques modélisées par bâtiment, là où l'œil regarde, pas 1 700.
6. Variation de teinte sur 5 à 15 m, saleté en bas, coulures sous les appuis.

À La Goulette, la brique est souvent **cachée sous l'enduit**. Elle se voit surtout là où l'enduit est tombé, sur les murs mitoyens et les étages inachevés. Vérifie sur les photos avant d'en mettre partout.

## 5. Les cartes d'une matière

| Carte | Rôle | Exigée |
| --- | --- | --- |
| **Couleur** (*albedo*) | La teinte, sans ombre ni lumière peinte | Toujours |
| **Normal map** | Comment la lumière accroche | Toujours |
| **Rugosité** | Mat ou brillant, point par point | Toujours |
| **Occlusion** | Les creux que la lumière atteint mal | Toujours ; calcule-la depuis la hauteur si elle manque |
| **Hauteur** | Les vrais creux | Dès 3 mm de creux |
| **Métal** | Métal nu ou non | Fer, aluminium, tôle. La peinture et la rouille ne sont **pas** du métal |
| **Normal map de détail** | Grain visible à moins de 3 m | Toutes les grandes surfaces |
| **Opacité** | Contour découpé | Grillage, feuilles, papier |
| **Émission** | Lumière propre | Néons, enseignes, écrans |
| **Transmission** | La lumière qui traverse | Feuilles, linge, rideaux, toile |

### Choisir une texture

Suis la méthode de `BATIMENTS.md`, partie 11 : 4K d'abord, 2K sinon, cartes complètes avant tout. Prends-la dans la rubrique des **matières photographiées ou scannées**, pas dans celle des matières calculées, quand le site fait la différence. Compare trois candidates à la photo de référence et choisis sur image, pas sur le nom.

### Des valeurs crédibles

| Matière | Clarté de la couleur (0 à 255, sRGB) | Rugosité |
| --- | --- | --- |
| Enduit blanc usé | 185 à 230 | 0,80 à 0,95 |
| Brique | 90 à 150 | 0,75 à 0,90 |
| Béton | 110 à 160 | 0,70 à 0,90 |
| Bitume sec | 50 à 80 | 0,75 à 0,95 |
| Bois peint usé | selon la teinte | 0,45 à 0,75 |
| Fer peint | selon la teinte | 0,35 à 0,60 |
| Rouille | 60 à 110 | 0,80 à 0,95 |
| Aluminium | 170 à 210, métal | 0,30 à 0,45 |
| Carreau émaillé | selon la teinte | 0,08 à 0,25 |
| Verre | presque noir ou transparent | 0,02 à 0,08 |

- Repères de départ, à corriger d'après les photos. Jamais de blanc à 255 ni de noir à 0.
- **La rugosité varie toujours** à l'intérieur d'une matière : plus lisse là où l'on touche, plus mate là où il y a de la poussière. C'est ce que l'on oublie le plus, et ce qui fait le plus de bien.

### Netteté

512 pixels par mètre près du joueur : une image 2K couvre 4 m, une 4K couvre 8 m. Tous les éléments d'une même pièce ont la même netteté, à 20 % près. Une poignée ou une sonnette, vue de très près, peut monter à 1024.

### Enregistrer le relief d'un modèle détaillé (*bake*)

Pour une porte à clous, une moulure, une bande de *trim sheet* :

1. Modèle détaillé : autant de triangles que nécessaire, il ne va jamais dans le jeu. Arêtes arrondies, coups, fentes, clous.
2. Modèle léger : même silhouette, UV dépliées, coutures cachées dans les angles.
3. Triangule le modèle léger **avant** l'enregistrement, et exporte exactement cette version.
4. Enregistre normal (16 bits, format OpenGL, espace tangent), occlusion, courbure et hauteur, avec une cage pour éviter les trous.
5. Marge de 16 pixels en 2K autour de chaque morceau d'UV, 32 en 4K.
6. UV : une coupure franche d'arête demande aussi une coupure d'UV, sinon un dégradé sombre apparaît.
7. Utilise l'occlusion et la courbure comme **masques** pour la saleté et l'usure (partie 8).

C'est permis malgré la règle « ne fabrique pas de textures » : on enregistre une forme. La couleur, elle, vient toujours d'une matière photographiée.

### Les *trim sheets*

Les six bandes de `BATIMENTS.md`, partie 11, se fabriquent ainsi : chaque moulure, cadre ou latte est modélisé en détail sur un plan, puis enregistré, puis couvert de matières scannées. **Fais-les avant les pièces qui s'en servent.** Les bords de bande contiennent un arrondi dans la normal map : posé sur une arête, il la fait paraître usée sans un triangle de plus.

## 6. La hauteur

La hauteur est une **image** livrée avec la matière. Le modèle du jeu, lui, **reste plat et léger**.

| Matière | Profondeur |
| --- | --- |
| Enduit écaillé | 3 à 6 mm |
| Briques | 8 à 12 mm |
| Pavés, moellons | 15 à 30 mm |
| Maximum | 30 mm. Au-delà : géométrie |

- L'image utilise toute l'échelle, du noir au blanc. Trop grise, elle donne un mur plat.
- Lisse légèrement une hauteur trop dure : les pentes verticales se déforment.
- Garde-la en 16 bits, en « Non-Color », et note sa profondeur réelle en mm dans la fiche.

**Pour la voir dans Blender**, sur une **copie** réservée à l'image :

1. Subdivise la copie et branche la hauteur sur un vrai déplacement (*Displacement*, rendu Cycles), à la profondeur de la fiche.
2. Fais aussi la même image **sans déplacement**, avec la normal map seule.
3. **Les deux doivent être belles.** La première montre l'objectif, la seconde le minimum garanti. Une pièce belle seulement avec le déplacement est refusée.
4. Supprime la copie. Aucune subdivision, aucun déplacement ne reste sur le modèle livré.

### Mélanger deux matières par la hauteur

C'est **la technique la plus utile pour La Goulette**. Un seul mur porte deux matières, par exemple brique dessous et enduit dessus. Un masque dit où l'enduit est tombé, et la hauteur décide du bord : l'enduit reste dans les creux et casse net sur les briques.

- Même principe pour peinture sur bois, peinture sur métal rouillé, sable sur trottoir, mousse sur pierre.
- L'épaisseur de l'enduit (10 à 20 mm) se lit grâce à une ombre fine sur le bord.
- Aucun triangle de plus, et chaque mur s'abîme à un endroit différent.
- Un seul groupe de nœuds, `MelangeHauteur`, sert à toutes les pièces : deux matières en images, un masque, une netteté de bord. Il doit rester simple, pour être refait ailleurs plus tard.

## 7. La forme

1. **Dimensions réelles, transformations appliquées.** Compare toujours à la silhouette de 1,75 m.
2. **Arêtes cassées.** Toute arête visible à moins de 5 m est arrondie : 2 à 4 mm pour le métal et le bois, 5 à 15 mm pour la pierre et l'enduit. Un seul segment suffit avec des **normales pondérées** par la surface (*Weighted Normal*).
3. **Ombrage :** lisse, avec coupure selon l'angle (30 à 40°). Aucune facette visible sur une courbe, aucune tache grise sur un plan.
4. **Une courbe a assez de points pour sa taille :** barreau, 6 côtés ; tuyau, 8 à 10 ; colonne, 20 à 24 ; arc de porte, 16 segments au moins.
5. **Rien n'est parfaitement droit.** Vieux mur : 5 à 15 mm d'écart. Volet qui pend de 1 à 2°. Barreau légèrement plié. Jamais sur les bords qui se raccordent à une autre pièce.
6. **L'épaisseur se voit.** Une planche a une tranche, une tôle un bord replié, une vitre se trouve en retrait dans son cadre.
7. **Les assemblages existent :** charnières, vis, soudures, joints, silicone, cales. Ce sont eux qui disent « quelqu'un a fabriqué ça ».
8. **Pas de face cachée**, pas de face à l'intérieur d'un mur, pas de points en double, normales vers l'extérieur.
9. **Pas de découpe inutile :** un plan reste un plan. Si on peut fusionner des faces planes voisines sans rien changer, il faut le faire.

## 8. Usure et saleté

Une matière neuve partout, c'est la deuxième cause d'un rendu faux. L'usure suit une cause :

| Cause | Où | Technique |
| --- | --- | --- |
| **La main** | Poignée, bord de porte, rampe | Plus lisse, plus sombre, peinture partie |
| **Le pied** | Seuil, marche, bas de porte | Creux, éraflures |
| **L'eau** | Sous les appuis, balcons, clous, climatiseurs | Coulures verticales, qui démarrent à la source |
| **Le sol** | 30 à 60 premiers cm du mur | Éclaboussures, salpêtre, enduit gonflé |
| **Le sel et le vent** | Côté mer | Rouille, peinture cloquée, enduit rongé |
| **Le soleil** | Face sud et ouest, volets | Teinte passée, bois gris et fendu |
| **La poussière** | Dessus horizontaux, creux | Voile clair et mat |

**Les masques sont dans les couleurs des points**, sans texture en plus : rouge pour l'usure des arêtes, vert pour la saleté des creux, bleu pour l'humidité, alpha pour l'enduit tombé. Ils viennent de la courbure et de l'occlusion, puis on y mêle une image de bruit. Un mur a donc besoin de quelques découpes régulières, environ une tous les 50 cm : c'est la seule raison valable de découper un plan. Pour un bord plus fin, utilise un petit masque répété.

**Décalcomanies :** fissures, coulures, tags, affiches et réparations viennent d'un atlas commun, avec couleur, opacité, normal et rugosité. Un plan découpé au plus près, à 2 mm du mur. Pas de grand rectangle transparent.

**Dose :** suis la biographie du bâtiment (`BATIMENTS.md`, partie 10). Garde 60 % de surface calme. L'œil a besoin de repos pour voir les détails.

## 9. Les recettes, pièce par pièce

| Pièce | Géométrie | Dessiné | Ce qui la rend vraie |
| --- | --- | --- | --- |
| **Matière : mur enduit** | Aucune, panneau d'essai | Enduit + brique dessous, mélangés par la hauteur | Réparation d'une autre teinte, bas de mur abîmé |
| **Matière : mur de pierre** | Aucune. Pierres d'angle : pièces séparées | Hauteur 15 à 30 mm | Joints refaits au ciment par endroits |
| **Fenêtre** | Embrasure de 12 à 25 cm, cadre, appui, vitre en retrait | Bois ou aluminium sur *trim sheet* | Mastic fendu, coulure sous l'appui, vitre un peu sale |
| **Volet à persiennes** | Cadre et lames réelles à moins de 15 m, plan avec normal map au-delà | Peinture écaillée sur bois gris | Une lame cassée ou manquante, bas gonflé |
| **Porte à clous** | Panneaux, clous en vrais petits dômes de 8 côtés, heurtoir | Bois peint en couches | Peinture usée autour de la poignée, seuil creusé |
| **Rideau de fer** | Plan, glissières, caisson, barre basse, cadenas | Lames en normal map et hauteur | Bosse, tags superposés, rouille en bas |
| **Grille** | Barreaux à 6 côtés, soudures ; volutes tirées d'un modèle existant | Peinture sur rouille | Couches de peinture épaisses, rouille au point de scellement |
| **Balcon** | Dalle, nez de dalle, garde-corps, support | Béton, carrelage | Fer apparent sous la dalle, coulure sous l'évacuation |
| **Corniche** | Profil simple extrudé | *Trim sheet* | Morceau manquant, traces d'oiseaux |
| **Tôle ondulée** | Bord ondulé réel sur les 10 derniers cm | Ondes en hauteur ailleurs | Vis avec auréole de rouille |
| **Climatiseur, parabole** | Modèle scanné ou soigné | Grille en découpe nette | Plastique jauni, tuyau, eau qui goutte |
| **Trottoir, rue** | Bordure, marches, vrais trous | Bitume et pavés en hauteur | Raccords de bitume, plaques, sable |
| **Palmier, bougainvillier** | Tronc, palmes en plans découpés de 8 à 12 points | Couleur, normal, opacité, transmission | Palmes sèches qui pendent, tronc penché |

**Les vitres :** reflets du ciel, légère saleté sur les bords, et derrière, un rideau ou un store, puis un fond sombre en retrait. Une vitre bleue unie est refusée.

## 10. Le fichier Blender et la salle d'examen

### Rangement

Tout est dans `ModelesBlender/`, à la racine du projet, **hors** du dossier `Assets/` :

| Dossier | Contenu |
| --- | --- |
| `Pieces/` | Un fichier `.blend` par famille : fenêtres, portes, balcons… |
| `Matieres/` | Un dossier par matière, avec ses images |
| `Trims/` | Les *trim sheets* et leurs modèles détaillés |
| `Examen/` | La salle d'examen |
| `Rebut/` | Les modèles refusés |

- Noms français sans accents : `Fenetre_Bois_90x120_A`. Versions allégées : `_LOD0`, `_LOD1`, `_LOD2`.
- Une collection par pièce, rangée dans la bibliothèque d'assets de Blender (*Asset Browser*), avec une vignette.
- 1 unité = 1 m, transformations appliquées, origine et orientation de `BATIMENTS.md`, partie 2.
- Chemins d'images **relatifs**. Ouvre le fichier depuis un autre dossier : aucune image rose.
- Un matériau par famille, partagé. Dans le fichier final, rien que des images, *Principled BSDF* et les groupes communs.

### Les images d'une matière

- **Couleur** en sRGB. **Normal, rugosité, occlusion, métal, hauteur** en « Non-Color ».
- Normal map au format OpenGL, vert vers le haut.
- Garde chaque carte dans son propre fichier, en pleine qualité : `Brique_01_Couleur`, `_Normal`, `_Rugosite`, `_Occlusion`, `_Metal`, `_Hauteur`.
- Pour casser la répétition : deux tirages décalés de la même image, mélangés par une image de bruit.
- Combine normal map et grain fin avec un vrai mélange de normales, pas une moyenne, qui aplatit le relief.

### La salle d'examen

Un fichier `Examen/Examen.blend`, toujours identique :

- ciel HDRI de fin d'après-midi méditerranéenne, soleil à **15°** de hauteur, ombres nettes ;
- rendu **Cycles** avec réduction du bruit, vue *AgX* ou *Filmic*, exposition fixe ;
- sol de bitume, silhouette de 1,75 m, cube de 1 m, panneau de gris moyen ;
- quatre caméras fixes, avec un objectif proche de l'œil : 50 cm, 3 m, 15 m et 60 m ;
- la même lumière pour toutes les pièces. **Ne l'embellis jamais pour sauver un modèle.**

Un script `photographier.py`, lancé sans fenêtre, y pose une pièce et enregistre toutes les images d'un coup.

## 11. Le poids

Un modèle beau et un modèle léger ne s'opposent pas : on dépense les triangles sur le contour, et les pixels sur la matière.

| Pièce complète, vue de près | Triangles |
| --- | --- |
| Fenêtre avec volets et grille | 500 à 900 |
| Porte d'entrée | 800 à 1 500 |
| Balcon avec garde-corps | 1 000 à 1 500 |
| Corniche, par mètre | 20 à 60 |
| Climatiseur, parabole | 400 à 800 |
| Petit objet | 100 à 600 |

Exemple : 12 fenêtres, une porte, 3 balcons et les accessoires font environ 15 000 triangles, soit la moyenne permise par bâtiment.

**Matières :** une 4K pèse quatre fois plus qu'une 2K. Garde l'original en 4K, travaille à la netteté de la partie 5, et partage les matières : 12 au maximum pour toutes les façades.

| Technique | Quand |
| --- | --- |
| **Versions allégées** | Trois par pièce. À la deuxième, le relief fin est déjà dans la normal map |
| ***Trim sheets*, matières partagées** | Dès la création |
| **Découpes serrées** | Tout ce qui est transparent ou découpé : contour de 8 à 12 points, jamais un grand rectangle vide |
| **Découpe nette plutôt que transparence** | Feuilles, grilles, linge. Transparence seulement pour le verre et la fumée |
| **Imposteurs** | Arbres au-delà de 100 à 150 m : une image avec sa normal map, plusieurs angles, fondu. Essaie un seul palmier à 50, 150 et 300 m d'abord. Pour les bâtiments, suis `BATIMENTS.md`, partie 17 |

## 12. Le contrôle

### Les images obligatoires

Dans `Docs/Preuves/<nom>/`, faites dans la salle d'examen :

1. la **photo de référence**, si sa licence le permet, sinon son lien ;
2. **50 cm**, soleil rasant ;
3. **3 m**, même angle que la photo ;
4. **15 m**, seule devant un fond d'enduit neutre ;
5. **matière grise** : couleur remplacée par un gris uni, tout le reste gardé ;
6. **fil de fer** du modèle livré ;
7. **sans relief** : normal map et hauteur coupées, même vue que la deuxième ;
8. **avec déplacement**, même vue, si la matière a une hauteur (partie 6).

**L'image 5 est la plus sévère :** si on ne reconnaît plus la matière sans sa couleur, le relief et la rugosité sont mauvais. Si les images 2 et 7 se ressemblent, le relief ne fonctionne pas. **L'agent note l'image 2, jamais la 8.**

### Le contrôle automatique

Un script Blender `controle_modele.py` refuse la pièce si une seule ligne est vraie :

- [ ] une carte exigée manque, n'est pas branchée, ou son image est introuvable ;
- [ ] une carte autre que la couleur est en sRGB, ou la normal map ne passe pas par son nœud ;
- [ ] il reste un nœud calculé, une subdivision ou un déplacement sur le modèle livré ;
- [ ] la rugosité est constante ;
- [ ] la hauteur utilise moins de la moitié de l'échelle de gris ;
- [ ] le budget de triangles est dépassé ;
- [ ] fusionner les faces planes voisines enlève plus de 10 % des triangles, hors découpes prévues pour les masques ;
- [ ] il reste des points en double, des faces inversées ou des UV qui se chevauchent sans raison ;
- [ ] la netteté s'écarte de plus de 20 % de la cible ;
- [ ] les dimensions s'écartent de plus de 2 % de la fiche ;
- [ ] une couleur contient de grandes zones à 0 ou à 255.

### Le contrôle à l'œil

**Ouvre vraiment chaque image.** Note de 0 à 2 chaque ligne, en comparant à la photo :

| Critère | 0 | 2 |
| --- | --- | --- |
| Silhouette | Boîte | Contour de la photo |
| Matière | Plastique, carton | On devine le toucher |
| Relief | Plat | Ombres justes dans les creux |
| Arêtes | Lame de rasoir | Usées, accrochent la lumière |
| Brillance | Uniforme | Varie avec l'usage |
| Usure | Absente, ou partout pareille | Chaque trace a une cause |
| Échelle | Jouet | Juste à côté de la silhouette |
| Répétition | Motif visible | Invisible à 15 m |

**L'usure se juge sur l'image à 0,4**, pas sur la version propre à 0. Les autres critères se jugent sur les deux.

**Il faut 12 sur 16, et aucun 0** (13 jusqu'au 30 décembre 2026). Écris en une phrase ce qui manque encore.

Fais noter la pièce par **un agent séparé**, qui reçoit seulement les images, la photo et ce tableau, pas ton travail ni ton avis. Sa note compte, pas la tienne.

**Trois essais au maximum.** Au troisième refus, ne t'acharne pas : change de source (partie 3), ou note la pièce dans `Docs/A_TELECHARGER.md` et passe à la suivante.

Ce contrôle porte sur la pièce qui vient d'être créée. Il respecte donc la partie 2 de `CLAUDE.md` : ne recontrôle jamais une pièce déjà acceptée.

## 13. L'ordre, avec deux paliers

**Travaille seul, sans attendre l'équipe.** Un palier se franchit par la note de l'agent séparé (partie 12), jamais par une question.

1. Trie l'existant et trouve pourquoi c'était plat (partie 2). **Ce tri est la liste complète du travail.** S'il contient des murs, garde seulement leur matière.
2. Crée le rangement, la salle d'examen, `photographier.py` et `controle_modele.py`.
3. Crée le groupe `MelangeHauteur` et les premières matières : enduit, brique, bitume.
4. **Une matière de mur, sur le panneau d'essai** de 4 × 3 m : enduit abîmé, brique visible dessous. Le panneau reste dans `Examen/`, il ne rejoint pas la bibliothèque.
5. **PALIER 1.** La matière obtient 12 sur 16, sans aucun 0 : continue. Sinon, corrige avec la partie 14, puis change de texture ou de source, jusqu'à **trois sources différentes**. Tant qu'elle est refusée, ne fabrique aucune pièce.
6. Les autres matières de murs, puis les *trim sheets* : enduit, bois, métal, béton.
7. **Un premier modèle de chaque famille déjà créée** (une fenêtre, une porte, un balcon…), refait et contrôlé seul.
8. **PALIER 2.** Presque tous ces premiers modèles sont acceptés : continue. Sinon, corrige la cause commune avant la suite.
9. **Tous les autres modèles déjà créés**, famille par famille, jusqu'au bout de `Docs/TRI_MODELES.csv`. Chaque famille passe les contrôles, puis donne une planche dans `Docs/Planches/`. Si les refus s'accumulent dans une famille, cherche la cause commune et corrige-la avant de continuer.
10. **Les planches finales :** toutes les pièces acceptées, séparées, rangées par catégorie et à la même échelle.
11. **Arrête le travail ici.** Rien n'est exporté ni importé dans le jeu.

**Si un palier reste infranchissable** après trois sources, ne refais pas tout le reste : des pièces ratées en série ne servent à rien. Garde le meilleur essai, écris la cause, puis avance sur ce qui reste utile : tri, matières complètes, *trim sheets*, liste des modèles à télécharger.

**À la fin**, écris `Docs/BILAN_MODELES.md`, lisible en deux minutes : l'image du panneau d'essai et les planches de pièces, les notes, les pièces acceptées et refusées, les choix faits à la place de l'équipe, ce qui manque.

## 14. Si c'est encore raté

| On voit | Cause probable | Correction |
| --- | --- | --- |
| **Tout est plat** | Lumière de face, normal map mal branchée | Soleil rasant, nœud *Normal Map*, image en « Non-Color » |
| **Plastique** | Rugosité constante ou trop basse | Vraie carte de rugosité, valeurs de la partie 5 |
| **Carton** | Arêtes vives, pas d'épaisseur | Arrondis, normales pondérées, embrasure |
| **Papier peint** | Relief absent ou trop faible | Parties 5 et 6 |
| **Creux en bosses** | Vert de la normal map inversé | Inverser ce canal |
| **Relief exagéré** | Normal map ou hauteur trop forte | 70 % de la valeur, image lissée |
| **Jouet** | Texture trop grande, détails trop gros | Compter les rangées, comparer aux 1,75 m |
| **Flou** | Moins de 512 pixels par mètre | Revoir l'échelle des UV |
| **Carrelage visible** | Une seule texture répétée | Deux tirages mélangés, variation à grande échelle |
| **Taches sombres aux arêtes** | Tangentes ou coutures d'UV | Trianguler avant l'enregistrement, couper les UV |
| **Trop neuf** | Aucune cause d'usure | Partie 8 |
| **Trop sale** | Usure partout | 60 % de surface calme |
| **Scintille au loin** | Relief fin en géométrie, trop de triangles au loin | Relief dessiné, versions allégées |

## 15. Pour aller plus loin

La ligne ★ se fait dès le panneau d'essai. **Le reste vient après le palier 2**, une technique à la fois, avec une image avant et après. Si on ne voit aucune différence, retire-la.

| Technique | Ce que ça apporte |
| --- | --- |
| ★ **Raccord avec le sol** | Le bas d'un mur ne s'arrête pas net sur le trottoir : prépare des bandes séparées de sable, de poussière et d'herbe, et une version plus sombre du bas de l'enduit |
| **Clous, vis et soudures flottants** | Petits reliefs posés sur la surface du modèle détaillé avant l'enregistrement : beaucoup de détail, aucun triangle |
| **Sculpture légère** | Éclats, bosses et coups sculptés sur le modèle détaillé, puis enregistrés dans la normal map |
| **Accidents simulés** | Tissu pour les linges, auvents et bâches, avec la simulation de Blender, puis forme figée et allégée |
| **Couleurs réglées sur photo** | Modèle et photo côte à côte, même heure. Corrige la clarté, puis la teinte |
| **Matières prises sur place** | Vrais murs de La Goulette photographiés à l'ombre, avec une feuille grise et une règle dans le champ |
| **Moins de coutures** | Chaque coupure d'UV ou d'arête double des points. Place-les ensemble, dans les angles |
| **Pas de triangles longs et fins** | Ils coûtent cher et s'éclairent mal. Répartis-les |
| **L'effort là où l'on passe** | Rez-de-chaussée et objets touchés : qualité maximale. Étages hauts : pièces communes |

## À ne pas faire maintenant

- Créer des modèles qui n'existaient pas déjà
- Modéliser des murs, assembler des façades ou des bâtiments
- **Unity :** import, shader, matériaux, scène, script. Rien, même « pour tester »
- Personnages et visages : voir le guide PNJ
- Intérieurs, sauf demande
- Destruction des murs
- Une texture 8K, ou une nouvelle matière quand une matière partagée convient
