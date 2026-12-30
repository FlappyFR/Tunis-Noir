# La lumière : ce que chaque effet coûte

Mesuré dans l'éditeur, en 1920 × 1080, sur un Ryzen 7 170 et sa puce graphique AMD Radeon intégrée. « Avec » et « sans » alternent trois fois, et on garde la valeur du milieu.
L'éditeur ajoute son propre travail : l'**écart** est utile, la valeur absolue est trop haute. À refaire dans un jeu construit. Outil : `MesureLumiere`, essais dont le nom commence par `Lum`.

## Le tri par la carte graphique (partie 12) : refusé

| Avenue de La Goulette, 14 h | Carte sans → avec | Processeur sans → avec |
| --- | --- | --- |
| Tri, vers le nord | 10,53 → 11,55 ms | 7,62 → 9,95 ms |
| Tri et objets cachés, vers le nord | 10,43 → 11,84 ms | 7,66 → 9,43 ms |
| Tri, vers le sud | 14,95 → 16,01 ms | 11,41 → 12,48 ms |
| Tri et objets cachés, vers le sud | 14,97 → 16,10 ms | 11,34 → 12,52 ms |

Il ralentit tout sur ce PC : il reste coupé. Pour l'essayer sur une autre carte, il faut **BatchRendererGroup Variants** sur Keep All **et** le rendu du téléphone (`Telephone_Renderer`) en Forward+. S'il en manque un, Unity l'ignore sans prévenir, et la mesure ne veut rien dire.
