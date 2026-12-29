# Compléments de la carte : d'où ça vient

Le jeu lit ces fichiers dans les zones écrites dans `zones.csv` : toute La Goulette depuis le 28 décembre 2026. Carte : `docs/Cartes/CARTE_A_VALIDER.html`.

| Fichier | Contenu |
| --- | --- |
| `batiments_manquants.geojson` | 605 contours absents d'OpenStreetMap |
| `hauteurs.csv` | Pour chaque bâtiment : étages actuels, étages proposés, hauteur mesurée, origine |
| `zones.csv` | Où les ajouts et les hauteurs s'appliquent |
| `a_verifier.csv` | Les endroits à montrer à quelqu'un qui connaît |

- **Contours** : Overture Maps, version 2026-12-16.0, d'après Microsoft ML Buildings et Google Open Buildings. Licence [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). Seulement ceux qui ne recouvrent aucun bâtiment d'OpenStreetMap.
- **Hauteurs** : Google Open Buildings 2.5D Temporal, 30 juin 2023, licence [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). À citer dans les crédits du jeu, comme OpenStreetMap.
- **Calcul** : la hauteur dépassée par 20 % de la surface du bâtiment, puis (hauteur − 1 m) ÷ 3,3 m par niveau. Image recalée de 2 m vers l'est et 3 m vers le nord. Contrôle sur les 15 bâtiments dont la carte donne les étages : 9 exacts, 14 à un étage près.
- **Laissés de côté** : 345 contours trop petits, sur une rue, sur les rails, ou que le satellite ne confirme pas.
