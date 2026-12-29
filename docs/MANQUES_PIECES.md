# Ce que contient la bibliothèque de façades, et ce qui manque

> Cette page décrit l'**ancienne** bibliothèque, celle que le jeu utilise encore. La nouvelle, faite pour La Goulette, comble presque tous ces manques : `INVENTAIRE_GOULETTE.csv` et `Planches_Goulette/`.

Bibliothèque de l'équipe, lue sur une copie, jamais modifiée. Liste complète : `INVENTAIRE_PIECES.csv`. Images : `Planches/`, 24 pièces par planche.

- **906 pièces** : murs 37, décors de façade 73, fenêtres 402 (dont 352 vitres, entières ou cassées), portes 53, garages 32, volets 82, clôtures 43, garde-corps et grilles 73, balcons 19, toits 46, détails 31, gabarits 15.
- **Origine et licence** : modèles fabriqués par l'équipe avec des scripts. Images : Poly Haven (CC0) ou calculées. Rien de provisoire.
- **Dans le jeu aujourd'hui** : les pièces choisies pour la zone de test, notées « oui » dans la colonne `dans_le_jeu`.

Une même forme en plusieurs tailles compte ici pour **un seul modèle**.

| Catégorie | Modèles | Minimum | Il manque |
| --- | --- | --- | --- |
| Cadres de fenêtre | 12 (50 tailles) | 20 | Ronde, bandeau, soupirail, arc brisé, arc outrepassé |
| Volets | 6 (82 états) | 12 | Volets cassés, battant pendant, volet plein moderne |
| Grilles de fenêtre | 4 (24 tailles) | 15 | Géométriques, soudées simples, à cœurs et volutes anciennes |
| Moucharabiehs et claustras | 6 | 8 | Plâtre ajouré, briques ajourées |
| Portes d'entrée | 13 (50 tailles) | 20 | Portes cloutées à motifs, portes d'immeuble avec imposte |
| Encadrements | 6 | 10 | Carreaux émaillés, enduit mouluré |
| Garages et portails | 11 | 8 | Rien d'urgent |
| Rez-de-chaussée commerciaux | 3 | 12 | **Vitrines, comptoirs, terrasses fermées** |
| Balcons et loggias | 16 | 10 | Rien d'urgent |
| Garde-corps | 11 | 15 | Quelques fers forgés anciens |
| Consoles et corbeaux | 3 | 6 | Fer forgé, bois |
| Corniches et bandeaux | 7 | 12 | Denticules, art déco |
| Décors de façade | 8 | 15 | Frises, date de construction |
| Angles | 4 | 6 | Coupé, arrondi |
| Colonnes et arcs | 6 | 8 | Arcs |
| Auvents | 6 | 10 | Toile à rayures, tôle longue |
| Bords de toit | 8 | 8 | Rien |
| Sur le toit | 17 | 15 | Pigeonnier, poulailler |
| Technique | 18 | 25 | Caméra, gaines, compteurs groupés |
| Chantier | 3 | 15 | **Parpaings, coffrage, échafaudage, bétonnière, sacs** |
| Entrées | 5 | 20 | **Sonnettes, marche, paillasson, heurtoir** |
| Clôtures et jardins | 14 | 15 | **Toutes les plantes** : bougainvillier, citronnier, jasmin, palmier |
| Vie | 4 | 30 | **Linge, vélo, chaises, tapis, cage à oiseaux, parasol, bassines** |
| Enseignes | 1 | 20 | Caissons, néons, bâches |
| Traces | 0 | 40 | Faites par la matière des murs, pas par des pièces. Aucun tag, aucune affiche : `LES_MURS_PARLENT.md` |

## Comment on fait sans

- **Vie, plantes, chantier** : l'outil réserve déjà la place (type, position, taille) dans la fiche du bâtiment. Le jour où la pièce arrive, elle se pose toute seule.
- **Vitrines** : une vitrine simple, dessinée par l'outil, derrière le rideau de fer ou la grille de l'équipe.
- **Angles coupés** : le volume est coupé, sans décor.

## Pièces à corriger dans la bibliothèque

| Pièce | Problème | Dans le jeu |
| --- | --- | --- |
| `DET_Awning_Tiled`, `DET_Awning_Metal`, `DET_Awning_ShopFabric` | La toile, la tôle et les tuiles **montent** vers la rue, alors que les supports descendent | Redressées à l'import. Le fichier de l'équipe n'est pas modifié |
| `DOOR_StuddedKhoukha_D2150x240`, `GARAGE_Swing_G1260x240`, plusieurs `WIN_…_Static` | Quelques faces noires : normale nulle | Recalculées à l'import |
| `BALC_MuretSolid_W300_D100`, `BALC_MuretClaustra_W300_D100` | Une face noire en bas : normale à l'envers | Non utilisées |
