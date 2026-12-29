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
