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

## Les ombres et le contact (parties 3 et 12)

| Avenue, 9 h, qualité Moyenne | Carte sans → avec | Coût | Budget |
| --- | --- | --- | --- |
| Toutes les ombres du soleil (100 m) | 9,76 → 10,33 ms | **0,5 ms** | 1,5 ms |
| Contact, réglage d'avant (normales, taille entière) | 5,94 → 10,38 ms | 4,4 ms | 0,4 ms |
| **Contact gardé**, demi-taille, points moyens | 6,07 → 6,68 ms | 0,6 ms | 0,4 ms |
| Contact, demi-taille, peu de points (taches noires) | 6,07 → 6,51 ms | 0,44 ms | 0,4 ms |
| Ombres simplifiées des bâtiments | 10,49 → 10,54 ms | aucun écart mesurable | |

L'ancien réglage redessinait toute la ville une fois de plus pour ses normales. À l'œil, les deux images sont presque pareilles.
Les ombres simplifiées ne gagnent rien aujourd'hui : l'avenue est encore en blocs gris, déjà simples. À remesurer quand les façades y seront.

## L'image (partie 8)

| Midi, scène `Essai` | Carte sans → avec | Coût |
| --- | --- | --- |
| Exposition, courbe Neutral, halos, grain et tramage | 6,62 → 7,36 ms | **0,7 ms** |

## Les lampes (partie 6)

| Nuit, 300 lampes dans la scène `Essai` | Carte sans → avec | Coût | Budget |
| --- | --- | --- | --- |
| Vraies lampes, ombres et taches ensemble | 6,99 → 8,58 ms | **1,6 ms** (jusqu'à 3,1 ms selon le passage) | 1 ms |
| 4 ombres au lieu de 0 | | 0,15 à 0,5 ms | |
| 32 vraies au lieu de 16 | | 0 à 0,2 ms | |
| Taches au sol des autres | | 0,3 à 0,6 ms | |

Le budget est **dépassé** sur ce PC (carte graphique intégrée). Le processeur prend aussi 1 à 2 ms de plus. Quand une lampe passe de vraie à simulée, le sol garde sa clarté : 0,178 et 0,168.

## Les reflets et l'air (parties 5 et 7)

| Nuit, scène `Essai` | Carte sans → avec | Coût | Budget |
| --- | --- | --- | --- |
| Sonde de la voiture, une face par image | 21,46 → 21,51 ms | aucun écart mesurable | 0,8 ms |
| Douze cônes | 13,81 → 14,95 ms, puis 17,59 → 15,51 ms | entre 0 et 1,1 ms, mesure trop instable | 0,5 ms |

## L'image réduite puis reconstruite (partie 12) : gardée

| Image à 67 %, STP | Carte sans → avec | Gain |
| --- | --- | --- |
| Avenue de La Goulette, à pied | 6,44 → 4,90 ms | **1,5 ms** |
| Avenue de La Goulette, au volant | 14,07 → 11,29 ms | **2,8 ms** |
| Avenue, à 50 % | 6,27 → 4,81 ms | 1,5 ms, pas mieux qu'à 67 % |
| Scène `Essai` presque vide, au volant | 12,92 → 14,21 ms | perte de 1,3 à 2 ms |

La reconstruction a un prix fixe : elle fait perdre du temps dans une scène vide, et en gagner en ville. À l'œil, l'image à 67 % est plus propre que l'ancienne, sans lissage : le nom sur le coffre redevient lisible.

## Le ciel (CIEL.md), 31 décembre 2026

Mesuré dans l'éditeur, scène `Essai`, temps nuageux à 17 h. Temps de la carte graphique, sans puis avec.

| Qualité | Nuages et leur ombre | Soleil, étoiles, voile, avions | Total | Budget |
| --- | --- | --- | --- | --- |
| Basse | 6,43 → 6,80 (+0,4) puis, refait, −0,1 et −0,2 | +0,0 à +0,2 | −0,1 à +0,6 | 0,3 : à la limite |
| Moyenne | 6,58 → 7,02 (+0,44) | 6,81 → 6,95 (+0,14) | +0,6 | 0,6 : tenu, de justesse |
| Haute | 7,05 → 7,25 (+0,20) | 6,72 → 7,14 (+0,41) | +0,6 | 1,2 : tenu |

D'une mesure à l'autre, l'écart est d'environ 0,3 ms (d'autres programmes tournaient) : en qualité basse, le budget est plus petit que cet écart, on ne peut donc pas dire qu'il est tenu.

## Toute la lumière, avenue, par niveau

| Qualité | 9 h | 22 h | Budget |
| --- | --- | --- | --- |
| Basse | 1,84 | 3,07 | 2,5 : **dépassé la nuit** |
| Moyenne | 1,28 | 5,13 | 5,7 : tenu |
