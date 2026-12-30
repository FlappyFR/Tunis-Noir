# Journal : règles de travail

Règles demandées pour le jeu, avec leur date. Le détail des nuits de travail est dans `JOURNAL_NUIT.md`.

## 29 décembre 2026 : l'usure est séparée de la matière de base

On ne peint plus la rouille ni la saleté dans la texture de base. Chaque asset sépare trois choses :

1. **La base** : une matière propre, mais un peu vécue (nuances de ton, traces de pinceau, fines rayures). Ni rouille, ni crasse, ni éclat de peinture.
2. **L'usure** : une matière à part (rouille, saleté, peinture écaillée), la même pour tous les assets.
3. **Le masque** : il dit où l'usure apparaît. Soudures, bas de la pièce, vis, bords.

**Intensité** : un seul réglage par objet, de 0 (propre) à 1 (très abîmé).

**Images de contrôle** : toujours à 0, à 0,4 et à 1.

**Exception** : les objets rouillés par nature (vieille tôle, fers à béton) gardent leur rouille dans la base.

La règle vaut aussi pour les assets déjà faits : on corrige leurs matières, on ne refait pas leur forme.

### Comment c'est fait

- **Un seul fichier pour l'usure** : `ModelesBlender/Matieres/Usure.blend` (fabriqué par `Outils/faire_usure.py`). Il contient la rouille, le bois nu, le mortier et la terre cuite. Les fichiers de pièces le **lient** : corriger la rouille là-bas la corrige partout.
- **Un seul nombre par pièce** : la propriété `usure` de l'objet racine (0,4 par défaut). Les morceaux, les versions allégées et les traces sur le mur la suivent.
- **Masque** : la couleur des points `Masques` (rouge : arêtes, bas, vis ; vert : creux et soudures ; bleu : eau), plus la carte `_Usure` pour les carreaux, les grilles soudées et les objets scannés.
- **Objets scannés** (borne à incendie, fût, jerrican, armoire électrique) : la rouille et les éclats de la photo sont retirés de la base et mis dans le masque (`Outils/separer_scans.py`).
- **Contrôle automatique** : une pièce sans réglage, ou qui recopie l'usure au lieu de la lier, est refusée.

### Rouillés, bruts ou ruinés par nature (l'exception)

Vieille tôle ondulée, rideau de fer « Rusty », fers à béton, rails, ancres, canon, armature du store déchiré, murs des ruines. Le réglage n'y change que la saleté.

### Coulures de rouille (29 décembre 2026)

Une coulure part toujours d'une vraie tache placée au-dessus d'elle, jusqu'à 24 cm, et s'efface en descendant. Chaque pièce porte pour cela une carte UV de plus, `UVHaut` (où est le haut dans la carte d'usure). **Si on change les entrées du groupe `UsurePiece`, il faut refaire toute la bibliothèque**, sinon des pièces s'affichent blanches.

Décidé, pas encore fait : séparer le réglage en deux, **dégradation** (peinture écaillée, rouille, coulures) et **saleté** (poussière, crasse, eau).

### Notation des pièces (règle du 29 décembre 2026)

- **Note minimum : 12 sur 16, aucun 0** (abaissée de 13 à 12 le 30 décembre 2026). Une note obtenue avec l'ancienne règle, sans les photos propres, ne suffit pas : le modèle est renoté.
- Le critère **Usure** se juge sur l'image à **0,4**, jamais sur la version propre à 0.
- Les **sept autres critères** se jugent sur les deux versions, à 0 et à 0,4. Si elles diffèrent, la plus basse compte.
- Le juge reçoit donc deux photos de plus : `11_propre_50cm.jpg` et `11_propre_3m.jpg`.

### Tissus : linge, rideaux, bâches, auvents, parasols (règle du 29 décembre 2026)

Seulement les pièces déjà dans la liste, aucun nouvel asset.

- **Carte d'épaisseur** : claire où la lumière passe, sombre sur les coutures, les ourlets et les plis.
- **Couleurs de points réservées au vent**, dans une couche à part : rouge = liberté de mouvement (0 aux accroches, 1 au bord libre), vert = décalage propre à chaque morceau.
- **Maillage régulier**, selon la taille : moins de 2,5 m, un point tous les 10 cm ; plus grand, un point tous les 20 cm, plus serré seulement près du bord libre.
- **Triangles de tissu** : 600 au maximum en `_LOD0`, environ 150 en `_LOD1`, une dizaine en `_LOD2`.
- **Plis au repos** issus d'une simulation, puis figés. Les petits plis passent dans la normal map.
- **Une seule épaisseur**, visible des deux côtés. Le tissu reste **opaque** : pas de vraie transparence.
- **Essai de translucidité** dans Blender, soleil derrière.

Comment c'est fait (`tn_kit/tissu.py`) :

- chaque nappe est simulée une fois (poids, souffle au début, accroches), figée dans `Matieres/_Tissus/`, puis relue ;
- une seule image d'épaisseur pour tous les tissus, `Tissus_Epaisseur.png`, lue par la couche `UVTissu` : aucune matière en plus. Après une construction : `tissus_composer.py` ;
- la couche de couleurs s'appelle `Vent`. Elle est à part : les couleurs de l'usure ne changent pas ;
- le plafond de triangles passe avant l'espacement des points : une toile de 6 m a des points un peu plus écartés que 20 cm ;
- au LOD2, une corde à linge compte deux triangles par vêtement : elle dépasse un peu la dizaine ;
- un tissu peut s'écarter de la liste de 9 cm au plus en **profondeur** : un vrai pli a une profondeur, l'ancienne toile plate n'en avait pas. Largeur et hauteur restent tenues ;
- `soleil_derriere.py` fait l'essai de translucidité, soleil devant puis derrière ;
- le tapis, la nappe de table, les drapeaux et les vêtements des étals ne sont pas dans la règle : inchangés.

### Tôle peinte : rien de peint dans la couleur (29 décembre 2026)

La matière commune du fer peint gardait des piqûres et des traînées du scan dans sa couleur : une tôle propre faisait plâtre. Elles sont retirées à la source. La tôle a maintenant des creux très larges, visibles seulement au reflet.

### Imperfections à ajouter (décidé le 30 décembre 2026, pas encore fait)

À faire après la validation des modèles témoins. Photos sous licence libre, aucun nouveau modèle. Garder des murs calmes : pas tout partout.

**Dans la matière, sous Blender** (dépend de la forme de la pièce) :
- air marin : métal piqué, sel dans les creux, peinture cloquée ;
- soleil : couleurs passées ;
- mains et passage : crasse autour des poignées, bas de porte noirci.

**Images posées dans Unity** (dépend du lieu ; ici on prépare seulement les images) :
- dégâts des eaux : auréoles de plafond, moisissures, algues et mousse ;
- réparations : raccords de peinture et de ciment ;
- restes d'affiches et de colle, graffitis inventés, sans marque ni vrai nom ;
- sols : huile, chewing-gums, traces de pneus, eau sale ;
- fumée et graisse, traces de feu.

Les impacts de balles existent déjà dans Unity : on n'y touche pas.
