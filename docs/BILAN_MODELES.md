# Bilan des modèles réalistes

*À lire en deux minutes. Brouillon : les notes et les planches sont complétées au fur et à mesure.*

## En bref

- **913 pièces** refaites dans Blender, rangées en 21 familles, dans `ModelesBlender/Pieces/`. Mêmes noms, mêmes tailles qu'avant.
- **Les 84 murs** ne sont plus des modèles : il n'y a que leurs matières, essayées sur un panneau.
- **Tous les véhicules sont supprimés** (bateaux, vélo, cyclomoteur). Restent quatre objets à roues qui ne sont pas des véhicules : charrettes de vendeur, poussette de marché, brouette, benne.
- **Aucun modèle n'est encore dans Unity**, et tes fichiers Blender d'origine n'ont pas été touchés. Seul le code de la ville a changé : il place 228 commerces réels dans leur bâtiment.

## L'usure

La rouille, la saleté et la peinture écaillée ne sont plus peintes dans les textures. Chaque pièce a deux réglages, de 0 à 1 :

- `degradation` : peinture écaillée, rouille, éclats ;
- `salete` : poussière, coulures, taches.

0 = neuf, 0,4 = normal, 1 = abandonné. Corriger la rouille à un seul endroit la corrige partout (`Matieres/Usure.blend`).

Ne changent pas avec ces réglages, parce qu'ils sont vieux par nature : vieille tôle ondulée, volet rouillé, fers à béton, rails, ancres, canon, store déchiré, murs en ruine.

Quelques objets scannés gardent un peu de leur vieillissement dans la photo : pelle, chaise de jardin, pots, télévision.

## Notes du juge séparé

Note demandée : 11 sur 16, sans aucun 0 (13 au départ, puis 12, puis 11 le 30 décembre 2026 pour aller plus vite). Le juge ne connaît ni la note demandée, ni les notes d'avant. **L'utilisateur a ensuite regardé les 21 témoins et les a tous acceptés.** Les autres pièces n'ont pas été notées une par une : elles sont contrôlées par l'ordinateur, puis vérifiées à l'œil sur la page des 913 pièces.

| Modèle | Notes successives | Dernière |
| --- | --- | --- |
| AWN_Folding_W240 | 8, 8, 10, 9, 10, 9, 11 | **11** |
| BALC_Corbels_W300_D100 | 9, 9, 12, 11 | **11** |
| DET_AC_Split_Large | 9, 11, 12, 11, 11, 12, 11, 11, 12 | **12** |
| DOOR_ArchedBlue_D2150x240 | 9, 12, 12, 13 | **13** |
| FACADE_Band_Cornice_Modillions_W300 | 9, 9, 11, 12 | **12** |
| FENCE_Gate_DoubleCircles_GD300x200 | 12, 10, 12, 11 | **11** |
| GARAGE_Front_BlueShutter_SH280x270 | 9, 12, 12, 13, 12, 11, 12 | **12** |
| LAND_Monument_AnchorFountain | 11, 11 | **11** |
| LIFE_WashBasin | 10, 10, 9, 8, 10, 10, 10, 10, 11 | **11** |
| PLANT_Palm_Date_H500 | 8 | **8** (non reçu) |
| PORT_Gear_Anchor | 11, 12 | **12** |
| RAIL_Grille_Window_Curved_WM120x130 | 12, 11, 12, 13 | **13** |
| RAIL_Hearts_Seg050 | 11, 11, 11, 11, 12 | **12** |
| ROOF_Parapet_MerlonsFrieze_Stepped_W100 | 9, 11 | **11** |
| RUIN_CollapsedSlab | 8, 10, 11 | **11** |
| SHOP_Stall_Fruit | 8, 10, 10, 9, 10, 9, 11 | **11** |
| SHUT_PersienneFlap_WM120x130 | 10, 13, 11, 13 | **13** |
| SIGN_LightBox_W260 | 11, 11, 11 | **11** |
| SITE_ConcreteMixer | 9, 11, 11 | **11** |
| STREET_Lamp_CastIron_3 | 10, 10, 11, 11, 10, 11 | **11** |
| TERR_Set_StrawSky_4 | 10, 10, 11, 12 | **12** |
| WIN_TallWhite_WM120x130 | 12, 11, 13, 12, 13 | **13** |

## Ce qui ne respecte pas tout à fait le document

- **Limites de triangles relevées** pour une soixantaine de modèles : grilles en fer, étals, plantes, lampadaires, stores. La liste est dans `Outils/trier.py`, et le nombre de triangles de chaque pièce dans `docs/CONTROLE_MODELES.csv`.
- **Tissu, limite relevée avec l'accord de l'utilisateur** : 1 300 triangles de près pour les auvents, charrettes, kiosque et store ; 6 300 pour la bassine (1 800 puis 120 plus loin). Les autres tissus restent à 600.
- **Bandes de texture en 4K** au lieu de 2K, pour rester nettes à 50 cm.
- **Eau, thé, huile** : pas de carte de couleur ni d'occlusion, comme le verre.
- **Fruits** : la photo d'un fruit a parfois été reteintée pour en faire un autre.
- **Plis des tissus** : ils viennent d'une simulation de tissu dans Blender, pas d'une photo.

## Où regarder

- `docs/Preuves/` : les modèles témoins, de près, de loin et en gris.
- `docs/Planches_Realistes/TOUTES_LES_PIECES.html` : les 913 pièces, numérotées, famille par famille.
- `docs/TEXTURES_REALISTES.csv` : d'où vient chaque texture, et sa licence.
- `docs/A_TELECHARGER.md` : les pièces restées sous la note, et les photos qui aideraient.
