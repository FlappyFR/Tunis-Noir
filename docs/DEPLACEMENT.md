# Tunis Noir : le système de déplacement

Ce fichier décrit comment le personnage se déplace, à pied et dans l'eau, comment la caméra le suit, et comment son corps réagit à ce qui l'entoure. La conduite et tous les gestes en voiture sont dans `VOITURE.md`.

- Regarde d'abord ce qui existe déjà dans le projet (joueur, caméra, Animator, contrôles) et adapte-toi.
- Le code doit pouvoir servir à tous les personnages : le joueur et les PNJ utilisent le même corps, seuls les ordres changent.

## L'idée

Le mouvement se construit en trois couches, dans cet ordre :

1. **Le déplacement** décide où va le personnage : vitesse, sauts, obstacles.
2. **L'animation** joue le geste correspondant : marche, trot, sprint, escalade.
3. **La cinématique inverse (IK)** corrige le geste pour coller au décor : pieds sur les marches, main sur le mur, tête vers ce qu'on regarde.

L'IK ajuste une bonne animation, elle ne remplace pas une animation manquante.

## 1. Les allures

| Allure | Vitesse | Demi-tour (rotation maximale) | Quand |
| --- | --- | --- | --- |
| Immobile | 0 | Sur place | Aucune commande |
| Marche | 1,4 m/s | 540° par seconde | Stick à moitié, ou touche de marche |
| Trot | 4 m/s | 400° par seconde | Allure par défaut |
| Sprint | 6,5 m/s | 220° par seconde | Touche maintenue, limité par le souffle |
| Accroupi | 1,2 m/s | 400° par seconde | Bascule |
| Accroupi rapide | 2,4 m/s | 300° par seconde | Accroupi, avec la touche de sprint maintenue |

Dans `GLOCK_17.md`, « course » correspond ici au **trot** et à l'**accroupi rapide**, et « sprint » au **sprint**.

### Commandes de départ

| Action | Clavier et souris | Manette |
| --- | --- | --- |
| Se déplacer | ZQSD | Stick gauche |
| Marcher | Alt (bascule) | Pousser le stick à moitié |
| Sprinter | Maj maintenu | Appui sur le stick gauche |
| S'accroupir | Ctrl (bascule) | Appui sur le stick droit |
| Avancer vite accroupi | Maj maintenu, une fois accroupi | Appui sur le stick gauche, une fois accroupi |
| Regarder autour sans tourner le corps | Clic molette maintenu | Flèche du haut maintenue |
| Sauter, enjamber ou grimper | Espace | A |
| Se mettre à couvert, en sortir | A | RB |
| Changer la caméra d'épaule | T | Flèche du bas |
| Fermer une porte | E | Y |
| Saut agressif avec roulade | Espace deux fois de suite, en sprint | A deux fois de suite, en sprint |
| Dans l'eau : plonger ou descendre | Ctrl maintenu | Appui sur le stick droit, maintenu |
| Dans l'eau : remonter | Espace maintenu | A maintenu |
| Suspendu : lâcher | Ctrl | B |
| Suspendu : remonter | Espace | A |

Une seule touche suffit pour sauter et grimper : le jeu choisit selon l'obstacle. Si une touche est déjà prise, choisis-en une autre et note-le.

### Accroupi rapide

Le personnage reste baissé, mais avance à grands pas, le buste penché et une main parfois près du sol. C'est un choix entre vitesse et discrétion :

| | Accroupi | Accroupi rapide | Marche debout |
| --- | --- | --- | --- |
| Vitesse | 1,2 m/s | 2,4 m/s | 1,4 m/s |
| Bruit des pas, entendu à | 2 m | 6 m | 5 m |
| Souffle | +12 par seconde | -4 par seconde, soit 25 s | +12 par seconde |
| Hauteur du corps | 1,1 m | 1,2 m | 1,8 m |

- La touche de sprint **ne relève pas** le personnage : il faut appuyer sur la touche « s'accroupir » pour se redresser.
- Il ne se redresse que s'il y a 1,8 m de place au-dessus de lui.
- Quand le souffle tombe à 0, il revient à l'accroupi normal. L'accroupi rapide redevient possible à partir de 30, comme le sprint.

### Accélérer et s'arrêter

Un corps a un poids : il ne change pas de vitesse d'un coup.

```
vitesse            = se rapproche de vitesseCible de (acceleration × dt)
acceleration       = 10 m/s²
freinage           = 14 m/s²
distanceArret (m)  = vitesse² / (2 × freinage)
```

| Allure | Temps pour l'atteindre | Distance d'arrêt |
| --- | --- | --- |
| Marche | 0,14 s | 0,07 m |
| Trot | 0,40 s | 0,57 m |
| Sprint | 0,65 s | 1,51 m |

### Tourner

- Le personnage tourne vers sa direction à la vitesse du tableau des allures. En sprint, il décrit donc une courbe d'environ 1,7 m de rayon.
- Si la nouvelle direction est à plus de 135° pendant un sprint, il freine, pivote et repart, avec une animation dédiée.
- Le corps se penche vers l'intérieur du virage :

```
inclinaison (degrés) = min(12, 0.25 × atan(vitesse × rotation / 9.81))
```

`rotation` est en radians par seconde. En sprint, en tournant à 90° par seconde : 11,5°.

### Pentes et escaliers

```
facteurMontee = 1 - pente / 90      (pente en degrés)
```

| Situation | Effet |
| --- | --- |
| Montée de 20° | Vitesse × 0,78, buste penché vers l'avant |
| Montée de 30° | Vitesse × 0,67 |
| Descente | Vitesse normale, petits pas, buste en arrière |
| Plus de 45° | Le personnage glisse, il ne peut pas monter |
| Escalier | 3 m/s au maximum, marches de 35 cm au maximum |

### Avec une arme

Les pourcentages de vitesse de l'arme multiplient l'allure :

- au repos ou au jugé, trot avec un Glock : 4 × 95,8 % = 3,83 m/s ;
- en visée, marche avec un Glock : 1,4 × 63,04 % = 0,88 m/s.

En visée, le corps reste tourné vers le point visé et se déplace de côté ou en arrière. Sprinter, sauter ou grimper remet l'arme au repos.

## 2. Le souffle

Le souffle va de 0 à 100. **Il n'a pas de jauge à l'écran** : on l'entend et on le voit.

| Action | Effet |
| --- | --- |
| Sprint | -8 par seconde, soit 12,5 s au départ de 100 |
| Accroupi rapide | -4 par seconde, soit 25 s au départ de 100 |
| Saut | -6 |
| Se hisser | -12 |
| Saut agressif | -18 au total, saut compris |
| Suspendu à un bord | -4 par seconde |
| Nage lente | +2 par seconde |
| Nage rapide | -5 par seconde |
| Trot | +3 par seconde |
| Marche ou arrêt | +12 par seconde |

- À 0, le sprint s'arrête. Il redevient possible à partir de 30.
- Sous 40 : respiration audible, épaules qui se soulèvent. Sous 15 : le personnage s'arrête mains sur les genoux si on le laisse immobile.
- Prévois un multiplicateur, à 1 pour l'instant, pour les gilets, la corpulence et la chaleur.

## 3. Sauter et tomber

```
vitesseDepart = racine(2 × gravite × hauteurSaut)
tempsEnLair   = 2 × vitesseDepart / gravite
distance      = vitesseHorizontale × tempsEnLair
```

Avec une gravité de jeu de 14 m/s² et une hauteur de 0,6 m : départ à 4,10 m/s, 0,59 s en l'air.

| Allure au départ | Distance franchie |
| --- | --- |
| Marche | 0,82 m |
| Trot | 2,34 m |
| Sprint | 3,81 m |

- Le personnage fléchit les jambes 0,08 s avant de décoller.
- Un saut demandé jusqu'à 0,12 s après avoir quitté un bord, ou 0,12 s avant de toucher le sol, est accepté.
- En l'air, on peut corriger sa trajectoire un peu, pas faire demi-tour.

### Le saut agressif

En sprint, appuyer **deux fois de suite** sur la touche de saut lance le personnage vers l'avant. Il se réceptionne par une roulade et **continue sa course** sans s'arrêter.

1. Le premier appui déclenche le saut normal, tout de suite. On n'attend jamais de savoir s'il y en aura un deuxième.
2. Si le deuxième appui arrive dans les **0,30 s**, le saut devient agressif : le corps s'allonge vers l'avant, les bras partent devant, la vitesse passe à 7 m/s.
3. Les mains touchent le sol en premier, puis une épaule, le dos en diagonale et la hanche opposée. Ce n'est pas une galipette de gymnaste.
4. Le personnage sort de la roulade sur un pied, à 5,5 m/s, et retrouve son sprint en 0,1 s.

| Valeur | Réglage |
| --- | --- |
| Conditions | 5,5 m/s au minimum et souffle de 20 au minimum |
| Distance en l'air | Environ 4 m |
| Roulade | 3,2 m en 0,55 s |
| Hauteur du corps pendant la roulade | 1 m |
| Délai avant d'en refaire un | 1 s |
| Chute de 3 à 5 m à la réception | Dégâts divisés par 2, comme une roulade normale |

- La direction peut être corrigée de 15° au maximum pendant le vol, et de 30° à la sortie de la roulade.
- L'arme passe au repos. On peut tirer ou viser 0,15 s après la fin de la roulade.
- **Obstacle à la réception :** s'il est bas, le personnage s'arrête en appui dessus. S'il est haut, il le percute de l'épaule et trébuche.
- **Pas assez de place** pour rouler : réception normale, jambes fléchies.
- Le personnage n'est pas invincible pendant la roulade. Il est seulement plus bas, donc plus dur à toucher.
- L'IK des mains place chaque main sur le vrai sol au premier contact, y compris sur une pente.

### Réception

| Hauteur de chute | Réception | Dégâts |
| --- | --- | --- |
| Moins de 1 m | Genoux souples, on continue | 0 |
| 1 à 3 m | Jambes fléchies, court ralentissement | 0 |
| 3 à 5 m, en sprint | Roulade automatique | Divisés par 2 |
| 3 à 5 m, sans élan | Chute lourde, une main au sol | Complets |
| Plus de 5 m | Le corps s'effondre | Complets |

```
degatsChute = 12 × (hauteur - 3)²      (à partir de 3 m)
```

Soit 12 points à 4 m, 48 à 5 m et une chute mortelle à partir de 5,9 m environ.

### S'effondrer et se relever

Quand le choc est trop fort, le corps n'est plus animé : il tombe selon la physique (*ragdoll*), puis se relève.

**Quand il s'effondre :** chute de plus de 5 m, percuté par une voiture à plus de 30 km/h, éjecté d'un véhicule, explosion, ou plus de 40 points de dégâts d'un coup.

**Passer de l'animation à la physique**

1. Chaque os garde la vitesse qu'il avait à l'image précédente. Sinon, le corps tombe tout droit comme un sac.
2. L'impact est appliqué à l'os touché, pas au centre du corps.
3. Pendant 0,4 s, les muscles résistent encore un peu : les bras cherchent à protéger la tête, puis tout se relâche.
4. Les articulations ont des limites réalistes : un genou et un coude ne plient que dans un sens, la tête ne tourne pas de plus de 80°.

**Se relever**

1. On attend que le bassin aille à moins de 0,3 m/s pendant 0,5 s, avec un minimum de 0,8 s au sol.
2. La direction du bassin indique s'il est **sur le dos** ou **sur le ventre**. S'il est sur le côté, il bascule vers le plus proche.
3. L'objet du joueur est replacé sous le bassin, à la hauteur du sol.
4. La pose au sol est enregistrée, puis mélangée en 0,3 s avec la première image de l'animation « se relever ». Aucun saut ne doit se voir.
5. Il se relève en 1,2 s depuis le ventre et 1,4 s depuis le dos, une main posée au sol grâce à l'IK.

| Points de vie restants | Façon de se relever |
| --- | --- |
| Plus de 50 | Vitesse normale |
| 25 à 50 | 30 % plus lent, une main sur la zone touchée |
| Moins de 25 | 60 % plus lent, il vacille pendant 1 s |
| 0 | Il ne se relève pas |

- S'il n'y a pas la place de se redresser, il se relève accroupi.
- Bouger le stick permet de se relever dès que le minimum de 0,8 s est passé.
- Au sol dans l'eau peu profonde, il se relève immédiatement.

**Trébucher** est la version légère : le haut du corps part en avant, les bras battent, deux ou trois pas de rattrapage, sans perdre la main plus de 0,5 s.

## 4. Grimper

Le jeu mesure l'obstacle devant le personnage et choisit le geste.

| Hauteur de l'obstacle | Geste | Durée |
| --- | --- | --- |
| Jusqu'à 0,35 m | Simple pas, sans animation spéciale | – |
| 0,35 à 1 m, épaisseur de moins de 0,6 m | Enjamber, une main posée dessus | 0,6 s |
| 0,35 à 1 m, plus épais | Monter dessus | 0,7 s |
| 1 à 1,6 m | Se hisser avec les deux mains | 1,1 s |
| 1,6 à 2,4 m | Sauter, attraper le bord, se hisser | 1,8 s |
| Plus de 2,4 m | Impossible, sauf échelle ou grille | – |

### Mesurer l'obstacle

1. Un rayon part du personnage vers l'avant, à 0,3 m puis à 1 m et 1,6 m de haut, sur 0,8 m (1,5 m en sprint).
2. S'il touche, un rayon descend depuis 2,6 m de haut, 0,2 m derrière la surface touchée. Il donne la **hauteur du bord**.
3. Le même rayon, 0,6 m plus loin, donne l'**épaisseur**.
4. Vérifie qu'il y a la place : 1,8 m de haut debout, sinon 1,1 m accroupi. Sinon, pas de geste.

### Poser les mains

- Les deux mains visent le bord trouvé, à 25 cm de part et d'autre du corps. Si le bord est absent sous une main, elle glisse vers l'intérieur.
- Le corps est amené en 0,15 s à la bonne distance du mur, pour que les bras ne soient ni tendus ni écrasés.
- Le geste se joue avec le déplacement de l'animation (*root motion*), corrigé pour finir exactement sur le bord.
- Sauter puis attraper un bord ne marche que si le bord est à moins de 60° de face.

### Échelles et grilles

Montée à 1 m/s, mains et pieds posés sur les barreaux réels grâce à l'IK. On peut redescendre, ou se laisser glisser.

### Descendre d'un bord

**En marchant** vers un bord, le personnage descend tout seul, avec le bon geste. **À partir du trot, il tombe**, tout simplement.

| Hauteur du vide | En marchant | Au trot ou en sprint |
| --- | --- | --- |
| Jusqu'à 0,35 m | Simple pas | Simple pas |
| 0,35 à 1 m | Il descend en appui sur une main, en 0,7 s | Il tombe |
| 1 à 1,6 m | Il s'assoit au bord et se laisse glisser, en 1 s | Il tombe |
| 1,6 à 4 m | Il se retourne, s'accroche, se suspend, puis se lâche, en 1,8 s | Il tombe |
| Plus de 4 m | Même geste, mais il **reste suspendu** et attend | Il tombe |

**Détecter le bord**

1. Un rayon descend 0,35 m devant les pieds. S'il ne touche rien à moins de 0,35 m de profondeur, il y a un vide.
2. Un rayon plus long mesure la hauteur du vide.
3. Un rayon horizontal, juste sous le bord et dirigé vers le personnage, donne la **direction exacte du bord**. Le personnage se place face à lui avant de descendre.
4. Le geste part seulement si le joueur pousse vers le vide, à moins de 45°, pendant **0,15 s**. Longer un toit ne doit jamais déclencher de descente.

**Une fois suspendu**

```
chuteRestante = hauteurDuVide - 2.1      (longueur du corps, bras tendus)
```

- Les dégâts de chute se calculent avec cette valeur. Un vide de 5 m devient une chute de 2,9 m, donc sans dégât.
- Il peut remonter, se déplacer de côté à 0,5 m/s, ou se lâcher.
- Les mains restent collées au bord réel, une main après l'autre pendant les déplacements. Les pieds cherchent le mur, s'il y en a un.
- À 0 de souffle, ses doigts glissent : il a 1,5 s pour remonter avant de tomber.

**Exceptions**

- Accroupi, il descend comme en marchant.
- En visée ou au jugé, il s'arrête au bord : on ne lâche pas son arme par accident.
- Un escalier ou une pente ne sont jamais des bords.
- Si l'eau est à moins de 1 m sous le bord, il s'assoit et se laisse glisser dedans.

### Se rattraper à un bord

Un saut un peu court n'est plus une chute : le personnage attrape le bord du toit. Avec le saut agressif, c'est ce qui rend possibles les poursuites sur les toits de la médina.

**Arriver contre un mur, en l'air**

| Hauteur du bord, mesurée depuis les pieds | Ce qui se passe |
| --- | --- |
| Jusqu'à 0,35 m | Il pose un pied dessus, trébuche un peu et continue |
| 0,35 à 1 m | Les mains et le ventre arrivent sur le bord, il se hisse, en 0,8 s |
| 1 à 1,6 m | Il s'accroche haut et se hisse avec les deux mains, en 1,1 s |
| **1,6 à 2,1 m** | **Il attrape le bord du bout des doigts et reste suspendu** |
| Plus de 2,1 m | Trop haut : il heurte le mur et tombe |

**Conditions**

- Bord à moins de 0,4 m devant lui, à moins de 60° de face, avec au moins 10 cm de profondeur pour les doigts.
- Le joueur dirige vers le mur, ou ne touche à rien. S'il tire dans l'autre sens ou appuie sur la touche pour lâcher, il ne s'accroche pas.
- Souffle de 10 au minimum. Le geste en coûte 8.
- Vitesse de chute de 9 m/s au maximum, soit environ 2,9 m de chute.

**Portée**

```
temps  = 4.1 / 14 + racine(2 × (0.6 + hauteurDuBord) / 14)
portee = vitesse × temps + 0.4
```

| Allure | Saut simple | Avec rattrapage, bord à 1,6 m | Bord à 2,1 m |
| --- | --- | --- | --- |
| Trot | 2,34 m | 3,81 m | 4,06 m |
| Sprint | 3,81 m | 5,95 m | 6,34 m |

**Le geste**

1. Les bras se lèvent 0,15 s avant le contact, le regard se fixe sur le bord.
2. Les deux mains se posent sur le **vrai** bord grâce à l'IK. En sprint, une main peut arriver 0,08 s après l'autre.
3. Le corps continue sur son élan : les jambes se balancent, puis les pieds amortissent contre le mur. Plus il arrive vite, plus le balancement est grand.
4. Il se stabilise en 0,4 s, dans l'état « suspendu » décrit plus haut : remonter, se déplacer de côté ou lâcher.

- **Remonter d'un seul élan :** si le joueur appuie sur saut pendant l'arrivée, il enchaîne directement et gagne 0,5 s.
- **Trop vite :** au-dessus de 9 m/s, les doigts glissent. Sa vitesse est divisée par 2 et il continue de tomber. La hauteur de chute déjà parcourue est alors divisée par 4 dans le calcul des dégâts.
- **De balcon en balcon :** après avoir lâché, il ne peut rattraper qu'un autre bord situé au moins 1 m plus bas.
- **Pendant un saut agressif :** les bras sont déjà devant, donc il s'accroche aussi. La roulade est annulée.
- **Bord occupé** par une personne ou un objet : une main cherche une place à 40 cm de chaque côté. Sinon, il tombe.

## 5. Nager et plonger

L'eau n'existe pas encore dans le jeu. **Il faut donc créer un bassin d'essai**, même très simple, au moment de commencer la nage.

### Le bassin d'essai

Commence par le bassin seul. Ajoute les plongeoirs, le tunnel et l'échelle quand tu en arrives à la mécanique correspondante.

- 25 m sur 10 m, avec une pente douce de 0 à 1,3 m sur les dix premiers mètres, puis un grand bain de 4 m de profondeur.
- Bords verticaux à 0,3 m au-dessus de l'eau, une échelle, une plage d'entrée du côté peu profond.
- Plongeoirs à 1, 3, 5 et 12 m.
- Un tunnel immergé de 5 m de long et 1 m de large, à 3 m de fond, pour tester l'apnée. Un objet à ramasser au fond.
- Une surface transparente toute simple suffit. Pas de vagues, ni de rendu réaliste.

L'eau est décrite par un composant `ZoneEau` : hauteur de la surface, fond, courant (0 pour l'instant). La mer, plus tard, utilisera le même.

### Entrer dans l'eau

| Profondeur | Ce qui se passe |
| --- | --- |
| Moins de 0,3 m | Marche normale, éclaboussures |
| 0,3 à 1,3 m | Il avance de plus en plus lentement, bras levés au-dessus de l'eau à partir de la taille |
| Plus de 1,35 m | Il nage |
| Retour à moins de 1,2 m | Il reprend pied |

```
facteurEau = 1 - 0.5 × profondeur      (en mètres, jusqu'à 1,3 m)
```

À 0,5 m : vitesse × 0,75. À 1 m : × 0,5. Le sprint est impossible au-delà de 0,5 m, et la hauteur de saut est divisée par 2.

Les deux seuils différents, 1,35 et 1,2 m, évitent d'hésiter entre nager et marcher.

### Se déplacer dans l'eau

| Mouvement | Vitesse | Geste |
| --- | --- | --- |
| Surplace en surface | 0 | Bras et jambes en rond, menton hors de l'eau |
| Nage lente en surface | 0,8 m/s | Brasse |
| Nage rapide en surface | 1,5 m/s | Crawl, la tête tourne pour respirer |
| Nage lente sous l'eau | 0,9 m/s | Brasse sous-marine |
| Nage rapide sous l'eau | 1,4 m/s | Battements de jambes, bras tendus |
| Montée et descente | 0,8 m/s | Le corps s'oriente dans la direction |

L'eau est épaisse : on met du temps à partir, et on continue de glisser.

```
acceleration = 2.5 m/s²
glisse       = vitesse × exp(-1.2 × temps)      (sans nager)
```

- Le corps tourne au maximum à 120° par seconde, et s'incline dans les virages.
- Il s'oriente entièrement dans le sens du mouvement : à l'horizontale en avançant, la tête en bas en descendant.
- Sous l'eau, la direction suit la caméra, vers le haut comme vers le bas.
- **Flotter :** en surface et sans rien faire, le corps remonte ou redescend doucement jusqu'à avoir le menton hors de l'eau.

```
ecart            = hauteurSurface - 1.45 - hauteurDesPieds
vitesseVerticale = ecart × 3      (entre -1 et +1 m/s)
```

### Plonger

- **Depuis la surface :** plongeon canard. Le buste bascule, les jambes sortent de l'eau, puis il s'enfonce.
- **Depuis un bord, au trot ou en sprint :** la touche de saut lance un plongeon tête la première, si l'eau fait au moins 2 m de profondeur. Sinon, il saute les pieds en avant.
- **Tomber dans l'eau :** aucun dégât jusqu'à 10 m, puis `4 × (hauteur - 10)²`, soit 16 points à 12 m. Il s'enfonce de 0,5 à 3 m selon la hauteur, avec un nuage de bulles.
- **Eau de moins de 1,5 m :** dégâts de chute normaux, multipliés par 0,6.

### L'apnée

L'air est différent du souffle, mais les deux sont liés : plonger essoufflé, c'est plonger avec peu d'air.

```
airDeDepart = 40 + 0.6 × souffle
```

| Sous l'eau | Air dépensé | Durée avec 100 d'air |
| --- | --- | --- |
| Immobile | 1,2 par seconde | 83 s |
| Nage lente | 2 par seconde | 50 s |
| Nage rapide | 4 par seconde | 25 s |

Pas de jauge à l'écran. Le joueur le comprend par le corps et le son :

| Air restant | Signes |
| --- | --- |
| Plus de 50 | Petites bulles régulières |
| 30 à 50 | Moins de bulles, battement de cœur au loin |
| 15 à 30 | Bords de l'écran sombres, cœur rapide, regard qui cherche la surface |
| Moins de 15 | Spasmes du ventre, main à la gorge, gestes désordonnés |
| 0 | Il avale de l'eau : 10 points de vie perdus par seconde |

- En remontant, il prend une grande inspiration, d'autant plus forte qu'il manquait d'air. L'air revient de 25 par seconde.
- Sous 15 d'air, il tousse pendant 2 s à la surface et ne peut pas replonger tout de suite.
- La vie perdue par noyade suit les règles de `BARRE_DE_VIE.md`.

### Sortir de l'eau

- Bord à moins de 0,5 m : il pose les deux mains, pousse, monte un genou, puis se redresse, en 1,3 s.
- Bord plus haut : il faut une échelle ou une plage.
- **Mouillé** pendant 2 minutes : des gouttes tombent, il s'essuie le visage, laisse des traces humides. Prévois une valeur `Mouille` de 0 à 1, que les matériaux utiliseront plus tard.

### Sons et caméra

- Sous l'eau, tous les sons sont étouffés. En surface, la tête à moitié dans l'eau, le son change à chaque mouvement.
- La caméra ne reste jamais coupée en deux par la surface : elle est soit au-dessus, soit en dessous.
- Sous l'eau, elle est plus proche et un peu plus lente.

### L'IK dans l'eau

- L'IK des pieds est coupée dès qu'il nage, et revient quand il reprend pied.
- Sous l'eau, à moins de 50 cm du fond ou d'un mur, une main vient le toucher et repousse légèrement le corps.
- Le regard cherche la surface quand l'air manque, sinon la direction de la nage.
- Dans l'eau peu profonde, les pieds se posent sur le vrai fond.

Les armes sont rangées dès qu'il nage. Prévois un cas pour le gilet lourd, qui fera couler : il n'est pas à coder maintenant.

## 6. Le regard

Quand on tourne la caméra, le personnage regarde dans cette direction, avec les yeux d'abord, puis la tête, puis le haut du corps.

`θ` est l'angle entre l'avant du corps et la caméra.

| Partie | Part de l'angle | Limite | Temps de réaction |
| --- | --- | --- | --- |
| Yeux | 15 % | 15° | 0,05 s |
| Tête et cou | 60 % | 60° | 0,15 s |
| Haut du torse | 25 % | 25° | 0,30 s |

Exemple : caméra à 40° sur la droite, soit 6° pour les yeux, 24° pour la tête et 10° pour le torse.

- Au-delà de **100°**, la tête et le torse sont à leur limite : ils ne se tordent pas davantage. À l'arrêt, le corps entier se tourne avant d'en arriver là.
- De haut en bas : de -40° à +50°, réparti de la même façon.
- En sprint, l'effet est réduit à 40 % : on regarde où on court.
- En visée, le torse et les bras suivent complètement le point visé. À l'arrêt, le corps se tourne dès 60° au lieu de 80°.

### Se retourner pour voir derrière soi

À l'arrêt, si on regarde trop sur le côté, le personnage tourne **tout son corps**, avec de vrais pas, jusqu'à faire face à ce qu'on regarde.

| Angle `θ` | Animation | Durée |
| --- | --- | --- |
| Moins de 80° | Aucune : les yeux, la tête et le torse suffisent | – |
| 80 à 120° | Pivot de 90°, à gauche ou à droite | 0,6 s |
| Plus de 120° | Demi-tour de 180°, à gauche ou à droite | 0,9 s |

1. L'angle doit rester au-dessus de 80° pendant **0,2 s**. Un simple coup de caméra ne fait pas bouger les pieds.
2. Le sens suit celui de la caméra : si on a tourné par la droite, le corps tourne par la droite.
3. Les yeux et la tête partent en premier, puis les épaules, puis les pieds.
4. Le pivot s'arrête exactement face à la caméra, même si l'angle n'est pas de 90 ou 180° :

```
correction = θ / angleAnimation      (90 ou 180)
rotation   = rotationAnimation × correction
```

Exemple : caméra à 110°, pivot de 90°, correction de 1,22. Le corps tourne bien de 110°.

- Si la caméra continue de tourner pendant le pivot, la cible suit, jusqu'à 30° de plus. Au-delà, un deuxième pivot s'enchaîne.
- Si le joueur avance pendant le pivot, celui-ci s'interrompt en 0,1 s et le personnage part tout de suite.
- Accroupi, le personnage utilise un pivot accroupi de 90°, joué deux fois pour un demi-tour.
- Pendant un pivot, les pieds ne sont plus verrouillés au sol : ils suivent les pas de l'animation.
- Tant que la touche « regarder autour » est maintenue, aucun pivot ne se déclenche. Elle permet de voir le personnage de face.

**En mouvement**, le corps reste tourné vers sa direction. Sinon, marcher vers la caméra ferait toujours reculer le personnage. Si on tourne la caméra derrière lui en marchant ou au trot, il jette un coup d'œil par-dessus l'épaule, jusqu'à 100°, pendant 1 s, puis regarde de nouveau devant lui.

### Regarder ce qui compte

Le regard peut quitter la caméra quelques secondes pour quelque chose d'intéressant :

| Priorité | Cible | Durée |
| --- | --- | --- |
| 1 | Danger : coup de feu, voiture qui arrive, cri | 1 à 2 s |
| 2 | Personne qui parle au joueur | Toute la conversation |
| 3 | Bord à attraper, objet à ramasser, poignée | Pendant l'approche |
| 4 | Passant ou détail du décor, à moins de 6 m | 1 s, toutes les 8 à 15 s |
| 5 | Direction de la caméra | Le reste du temps |

Dès que le joueur bouge la caméra, les priorités 4 et 5 lui laissent la main immédiatement.

## 7. La caméra à pied

La caméra fait la moitié des sensations. On ne doit jamais penser à elle : elle montre ce qu'il faut, au bon moment, sans traverser un mur.

Si une caméra existe déjà, garde sa base et ajoute ce qui manque. Le jeu reste toujours à la troisième personne.

### Position

Elle tourne autour d'un point placé près de l'épaule droite. Ce point suit la **capsule** du personnage, pas sa tête : sinon, chaque pas et chaque roulade secoueraient l'image.

| Situation | Distance | Hauteur du point | Décalage sur le côté | Champ de vision |
| --- | --- | --- | --- | --- |
| Immobile, marche | 2,6 m | 1,55 m | 0,45 m | 55° |
| Trot | 3 m | 1,55 m | 0,40 m | 58° |
| Sprint | 3,6 m | 1,50 m | 0,30 m | 64° |
| Accroupi | 2,3 m | 1,10 m | 0,45 m | 55° |
| Au jugé | 2,2 m | 1,55 m | 0,50 m | 55° |
| En visée | 1,4 m | 1,60 m | 0,50 m | 40° |
| À couvert | 2,2 m | Selon le mur | 0,60 m, du côté libre | 52° |
| Suspendu, grimper | 3,2 m | 1,40 m | 0 | 58° |
| Nager | 3,4 m | 0,60 m | 0 | 58° |

- La **rotation** répond tout de suite, sans aucun lissage.
- La **position** suit en 0,08 s à l'horizontale et en 0,20 s à la verticale, pour gommer les marches.
- Passer d'une ligne à l'autre prend 0,4 s en s'éloignant et 0,2 s en se rapprochant. La visée prend le même temps que lever l'arme.
- Limites : 70° vers le haut et 60° vers le bas.

### Murs et ruelles

```
distance = minimum(distanceVoulue, distanceLibre)
```

1. Une sphère de 0,2 m de rayon part de la tête vers l'épaule, puis de l'épaule vers la caméra. Elle donne la `distanceLibre`.
2. Si un mur gêne, la caméra se rapproche **immédiatement**. Elle recule ensuite à 2 m/s, après 0,3 s sans obstacle, pour ne pas faire l'accordéon devant une série de poteaux.
3. À moins de 0,8 m, le personnage devient peu à peu transparent. Il disparaît à 0,4 m.
4. **Dans une ruelle** de moins de 1,8 m de large, le décalage sur le côté passe à 0,15 m et la distance à 1,9 m. La mesure se fait 2 m à l'avance, pour que le changement soit terminé en y entrant.
5. Les petits objets, les passants et les fils ne bloquent pas la caméra : ils deviennent transparents s'ils passent devant.
6. Si le mur est du côté de l'épaule, la caméra change d'épaule toute seule, en 0,25 s. Elle ne revient qu'après 1 s de place libre.

### Vie de la caméra

- **Course :** léger mouvement de 1,5 cm au rythme des pas, seulement en sprint.
- **Réception :** elle descend de 4 cm par mètre de chute, 12 cm au maximum, puis remonte en 0,25 s.
- **Roulade :** elle avance avec le corps, mais ne tourne jamais avec lui.
- **Corps effondré :** elle suit le bassin en 0,25 s, sans tourner.
- **Longue chute :** le champ de vision s'ouvre jusqu'à 68°.
- **Bord d'un toit :** à moins de 1 m du vide en marchant, elle s'élève de 20 cm pour montrer le bas.
- Un réglage de 0 à 100 % diminue tous ces mouvements d'un coup.

### Souris et manette

- **Souris :** aucune accélération. Ne multiplie pas son mouvement par la durée de l'image.
- **Stick :** zone morte de 0,12, courbe d'exposant 1,8, 240° par seconde à l'horizontale et 150 à la verticale.
- **En visée**, la vitesse baisse avec le champ de vision, pour garder la même sensation :

```
sensibiliteVisee = sensibilite × tan(champVisee / 2) / tan(champNormal / 2)
```

Avec 40° et 55° : **0,70 fois** la sensibilité normale.

- **À la manette**, après 1,5 s de course sans toucher au stick droit, la caméra revient doucement derrière le personnage, à 60° par seconde au maximum. À la souris, jamais.

## 8. Se mettre à couvert

Le personnage se colle à un mur, se déplace le long de celui-ci et se penche pour regarder ou tirer. C'est **toujours le joueur qui décide** : il ne se colle jamais tout seul.

### Choisir le mur

| Hauteur du mur | Position |
| --- | --- |
| Moins de 0,8 m | Aucun couvert |
| 0,8 à 1,6 m | Accroupi derrière |
| Plus de 1,6 m | Debout, dos au mur |

- Mur à moins de 1,2 m, large d'au moins 0,6 m et à moins de 45° de la direction du personnage ou de la caméra.
- S'il y en a plusieurs, prends celui que le joueur regarde.
- Mesure les murs avec `DetecteurObstacle`, sans rien poser à la main dans le décor. Voitures, étals, poteaux et angles de rue servent donc aussi de couvert.

### Entrer et se déplacer

- En marchant ou au trot, il se retourne et pose le dos au mur en 0,35 s. Une main touche le mur la première.
- En sprint, à moins de 3 m, il finit sa course et amortit de l'épaule, en 0,5 s. Il ne glisse pas au sol.
- Il avance de côté à 1,1 m/s debout et 0,9 m/s accroupi.
- Il s'arrête tout seul à 20 cm du coin. Un petit coup d'œil suit, de la tête seulement.
- Si le mur devient plus bas, il s'accroupit en continuant. S'il redevient haut, il se redresse, sauf si le joueur était déjà accroupi.
- **Tourner au coin :** au bord, pousser encore la direction pendant 0,3 s le fait passer sur l'autre face du mur.

### Regarder et tirer

| Action | Geste | Partie du corps exposée |
| --- | --- | --- |
| Ne rien faire près du coin | La caméra se décale, le corps reste caché | Rien |
| Viser au coin | Il sort une épaule et la tête, en 0,25 s | Tête, épaule, bras |
| Viser au-dessus d'un mur bas | Il se redresse juste assez, en 0,25 s | Tête, épaules, bras |
| Tirer sans viser | Il sort seulement l'arme : tir à l'aveugle | Main et avant-bras |
| Relâcher | Il se cache en 0,20 s | Rien |

- **Tir à l'aveugle :** bloom au jugé de l'arme multiplié par 2. Pour le Glock : 2,965 × 2 = 5,93°. C'est fait pour couvrir, pas pour toucher.
- Il n'y a **aucune protection magique**. Une balle touche la partie du corps qui dépasse vraiment, et rien d'autre.
- Un tir part toujours du canon. Si le mur bloque le canon, affiche une petite croix à l'endroit touché et décale un peu plus le corps, de 10 cm au maximum.
- Il recharge en restant caché.
- Un tir qui touche le mur à moins de 50 cm de lui le fait se crisper et rentrer la tête.

### Changer de couvert et sortir

- Viser un autre mur à moins de 8 m et appuyer sur la touche : il y court penché, à 4 m/s, puis s'y colle. Toute autre direction annule le trajet.
- Il sort du couvert avec la même touche, en sprintant, ou en s'éloignant du mur pendant 0,2 s.
- Sauter derrière un mur bas l'enjambe, s'il fait moins de 1 m.
- S'il est touché par derrière ou sur le côté, le couvert ne change rien aux dégâts.

### IK et PNJ

- Le dos reste à 3 cm du mur. Les deux pieds sont au sol, une main libre est à plat sur le mur, sauf avec une arme longue.
- L'arme reste contre la poitrine, canon vers le bas ou vers le haut selon la place. Elle ne traverse jamais le mur.
- Les PNJ utilisent exactement les mêmes gestes. `ACouvert` reçoit seulement « va à ce mur », « penche-toi », « cache-toi ».

## 9. Les pieds

Sans IK, un pied traverse la marche et l'autre flotte. Pour chaque pied :

1. Un rayon descend de 0,5 m au-dessus du pied jusqu'à 0,6 m en dessous. Il donne la hauteur et l'inclinaison du sol.
2. Le bassin descend pour que le pied le plus bas atteigne le sol.
3. Chaque pied se place à la bonne hauteur et s'incline comme le sol.

```
ecartPied      = hauteurDuSol - hauteurDuPersonnage
decalageBassin = max(-0.35, min(ecartGauche, ecartDroit, 0))
ciblePied      = positionAnimation + ecartPied
```

Exemple sur un escalier : pied gauche une marche plus bas (-0,18 m), pied droit à niveau (0). Le bassin descend de 0,18 m : la jambe gauche se tend et le genou droit se plie.

- L'inclinaison du pied est limitée à 30°.
- Le bassin bouge en douceur, en 0,1 s environ.
- **Pied verrouillé :** tant qu'un pied est posé, il reste fixé à sa place dans le monde. Il se libère quand l'animation le lève, ou s'il s'éloigne de plus de 15 cm.
- Chaque animation contient deux courbes, `PoidsPiedGauche` et `PoidsPiedDroit` : 1 quand le pied touche le sol, 0 quand il est levé. L'IK suit ces courbes.
- L'IK des pieds est coupée en l'air et reprend en 0,1 s à la réception.

### Adapter la foulée à la vitesse

Accélérer ou ralentir l'animation ne suffit pas : on obtient des petits pas nerveux ou un ralenti étrange. Un vrai marcheur change surtout la **longueur de ses pas**, et un peu leur rythme. C'est l'IK qui allonge ou raccourcit la foulée.

```
facteur = vitesseReelle / vitesseDuClip
rythme  = facteur ^ 0.35      (vitesse de lecture, entre 0.8 et 1.2)
foulee  = facteur ^ 0.65      (longueur des pas, entre 0.6 et 1.25)
```

`rythme × foulee` redonne toujours `facteur` : le pied avance exactement comme le sol, donc il ne glisse pas.

Exemple : marche en visée à 0,88 m/s avec un clip à 1,4 m/s. Facteur de 0,63 : rythme de 0,85 et pas raccourcis à 74 %.

Pour chaque pied, à chaque image :

1. Mesure la position du pied par rapport à la hanche, dans la direction du mouvement.
2. Multiplie cette distance par `foulee`. La hauteur et l'écart entre les pieds ne changent pas.
3. Donne ce point à l'IK de la jambe.
4. Si une jambe devrait s'étirer à plus de 98 % de sa longueur, baisse le bassin de ce qui manque. Un genou n'est jamais complètement tendu.

Quand le facteur sort des limites, mélange avec le clip de l'allure voisine.

**Le reste du corps suit**

- **Direction :** pour marcher de biais, le bassin et les jambes tournent vers la direction, jusqu'à 45°, et le torse compense dans l'autre sens. Au-delà, on utilise un autre clip.
- **Bassin :** il monte, descend et tourne un peu plus quand la foulée est longue.
- **Bras :** leur balancement est multiplié par `foulee`.
- **Pente :** pas raccourcis de 1 % par degré en montée, et de 0,7 % en descente.
- **Escalier :** la foulée s'ajuste pour qu'un pas corresponde à une marche, ou à deux au trot.
- **Asymétrie :** chaque personnage a un décalage fixe de 2 à 4 % entre ses deux jambes. Personne ne marche de façon parfaitement régulière.

### Prévoir où le pied va se poser

Un vrai pied vise la marche **avant** de l'atteindre. Dès que le pied quitte le sol, on calcule son point d'arrivée :

```
pointPrevu = positionHanche + vitesse × tempsAvantPose + decalageDuPied
```

`tempsAvantPose` vient d'une courbe ajoutée à chaque clip. En marchant à 1,4 m/s, avec 0,35 s restantes, le pied vise 0,49 m plus loin que la hanche actuelle.

1. **Chercher le sol** au point prévu, avec un rayon vers le bas.
2. **Éviter les arêtes :** si le pied tombe à moins de 8 cm du bord d'une marche, son point d'arrivée est déplacé de 12 cm au maximum, pour poser une bonne partie de la semelle.
3. **Passer au-dessus :** cherche l'obstacle le plus haut entre le départ et l'arrivée. Le pied monte de cette hauteur, plus 3 cm.
4. **Préparer l'inclinaison :** le pied prend l'angle du sol dans le dernier tiers du mouvement, talon d'abord.
5. **Corriger :** si la vitesse ou la direction change de plus de 15 %, recalcule. Dans les 0,08 dernières secondes, on ne change plus rien.

- Le bassin commence à monter ou descendre un pas à l'avance, au lieu de réagir après coup.
- Le regard descend brièvement vers les marches à l'approche d'un escalier.
- Si aucun point n'est valable, il fait un pas plus court. En dernier recours, il trébuche.
- Un affichage de test montre le point prévu, le point réel et le chemin du pied, en trois couleurs.

## 10. Les mains

| Situation | Ce que fait la main |
| --- | --- |
| Arme levée | La main gauche rejoint la crosse, avec un poids de 0 à 1 pendant que l'arme se lève |
| Mur à moins de 40 cm, en marchant | La main du côté du mur l'effleure |
| Ruelle de moins d'1 m | Le corps se met légèrement de profil |
| Rampe d'escalier | La main la suit, puis la lâche au bout |
| Porte | La main se pose sur la poignée ou pousse le battant |
| Mur face à une arme levée, à moins de 60 cm | L'arme se redresse contre le corps au lieu de traverser le mur |

La main ne cherche un contact que si elle est libre, et jamais deux fois de suite en moins de 3 s sur un mur.

### Passer une porte sans s'arrêter

La porte s'ouvre parce que le corps ou la main la pousse. Son angle suit le contact, pas une durée fixe.

| Allure | Porte à pousser | Porte à tirer |
| --- | --- | --- |
| Accroupi | Il l'entrouvre lentement, en 1,2 s, sans bruit | Pareil, en se décalant |
| Marche | Une main sur la poignée ou le battant, 0,6 s, sans s'arrêter | Il ralentit, tire, contourne le battant, en 0,9 s |
| Trot | Il pousse de l'avant-bras, 0,35 s | Il tire d'un coup sec, en 0,6 s |
| Sprint | Coup d'épaule : la porte claque, sa vitesse baisse à 4 m/s pendant 0,3 s, puis repart | Il freine et tire, en 0,6 s |

- **Automatique** si le joueur avance vers la porte à moins de 45°, pendant 0,1 s. Longer une porte ne l'ouvre pas.
- Il commence à passer quand elle est ouverte de 55°.
- Une porte a une masse : poussée fort, elle tape contre le mur et revient de 10 à 20°. Une main ou une épaule la retient au passage.
- Elle se referme derrière lui s'il marche, ou reste ouverte s'il court. Le joueur peut la fermer avec une touche.
- Avec une arme, il ouvre de la main gauche et garde l'arme dans la droite.

**Cas particuliers**

| Situation | Résultat |
| --- | --- |
| Verrouillée, en marchant | La poignée résiste, il regarde la serrure, 0,4 s |
| Verrouillée, en sprint | Il la heurte et trébuche. Aucun dégât |
| Verrou fragile | Il cède au troisième coup d'épaule |
| Quelqu'un derrière | La porte s'arrête contre lui et le pousse. En sprint, il recule ou tombe |
| Objet derrière | La porte s'arrête au contact. À moins de 55°, il passe de profil si c'est possible, sinon il renonce |
| Double porte | Un bras de chaque côté, ou les deux épaules en sprint |
| Porte à moitié ouverte | Il la pousse simplement au passage |

- Le corps ne peut jamais être coincé ou projeté par une porte. En cas de conflit, c'est la porte qui cède.
- Le bruit dépend de la force : silencieux, normal ou fort. Envoie cette valeur dans l'événement `PorteOuverte`, pour que les PNJ puissent l'entendre plus tard.

## 11. Ordre et poids de l'IK

L'ordre compte : chaque correction s'appuie sur la précédente.

1. Animation de base
2. Style et inclinaison (calque additif)
3. Bassin
4. Torse
5. Tête et yeux
6. Bras et mains
7. Pieds

| État | Pieds | Regard | Mains sur le décor | Main gauche sur l'arme |
| --- | --- | --- | --- | --- |
| Immobile | 1 | 1 | 0 | 0 |
| Marche | 1 | 1 | 1 | 0 |
| Trot | 0,8 | 0,8 | 0 | 0 |
| Sprint | 0,4 | 0,4 | 0 | 0 |
| Accroupi | 1 | 0,8 | 1 | 0 |
| Accroupi rapide | 0,8 | 0,6 | 0 | 0 |
| Pivot sur place | 0,5 | 1 | 0 | Selon l'arme |
| En l'air | 0 | 0,6 | 0 | 0 |
| Grimper ou descendre | Selon le geste | Vers le bord | 1 | 0 |
| Suspendu | 1, contre le mur | Vers le bas ou le bord | 1, fixé au bord | 0 |
| À couvert | 1 | Vers la caméra ou le coin | 1, main libre | Selon l'arme |
| Pousser une porte | Selon l'allure | Vers le passage | 1, main ou épaule | 0 |
| Roulade | 0, puis 1 à la sortie | 0 | 1 au premier contact | 0 |
| Nager | 0 | 1 | 0,5 près du fond ou d'un mur | 0 |
| Corps effondré | 0 | 0 | 0 | 0 |
| Se relever | 1 | 0,5 | 1, main au sol | 0 |
| En voiture | Pédales | Voir `VOITURE.md` | Volant | 0 |
| Au jugé ou en visée | 1 | Vers la cible | 0 | 1 |

Un poids ne saute jamais de 0 à 1 : il change en 0,2 s.

## 12. Qui interrompt quoi

Un seul script, `GestionnaireEtats`, décide de l'état du corps. Tous les autres lui **demandent** la permission : aucun ne change l'état lui-même. C'est ce qui évite les bugs quand deux choses arrivent en même temps.

### Trois canaux

Le corps peut faire plusieurs choses à la fois, si elles n'utilisent pas la même partie :

| Canal | Exemples |
| --- | --- |
| Corps entier | Marcher, sauter, grimper, nager, tomber, conduire |
| Haut du corps | Viser, tirer, recharger, pousser une porte en marchant, téléphoner, changer la radio |
| Regard | Caméra, danger, personne qui parle |

### Priorités du corps entier

| Priorité | État |
| --- | --- |
| 100 | Hors de combat |
| 90 | Corps effondré |
| 80 | Choc, trébuchement |
| 70 | Se relever |
| 60 | Geste engagé : grimper, descendre, se rattraper, roulade, plongeon, coup d'épaule dans une porte, entrer ou sortir d'une voiture |
| 50 | En l'air, nager, suspendu, au volant |
| 40 | À couvert |
| 30 | Marche, trot, sprint, accroupi |
| 20 | Pivot sur place |
| 10 | Attente, gestes d'ambiance |

### Règles

1. Une priorité **plus haute** interrompt tout de suite. Une priorité **égale ou plus basse** attend ou est refusée.
2. Un geste engagé (60) va jusqu'au bout, mais le joueur peut reprendre la main pendant ses **30 derniers pour cent**.
3. Une commande refusée est gardée en mémoire **0,15 s**, puis oubliée.
4. Une interruption se fait toujours par un mélange de 0,1 à 0,2 s, sauf pour s'effondrer, qui est immédiat.
5. Quand un état se termine ou est interrompu, il **nettoie derrière lui** : poids d'IK, collisions, arme, caméra.
6. Si un état dure plus de deux fois sa durée prévue, le gestionnaire revient à « immobile » et écrit une alerte. Le joueur ne doit jamais rester bloqué.

### Cas précis

| Situation | Résultat |
| --- | --- |
| Sauter pendant une recharge | Le saut part, la recharge est annulée |
| Viser en sprintant | Le sprint s'arrête, puis l'arme se lève |
| Sprinter en visant | L'arme passe au repos, puis le sprint démarre |
| Cliquer pour tirer pendant une roulade | Le tir part 0,15 s après la fin, si le clic est encore en mémoire |
| Sauter en étant accroupi | Il se redresse, sans sauter |
| S'accroupir en l'air | Il atterrit accroupi |
| Moins de 20 points de dégâts en grimpant | Il encaisse et continue |
| 20 points de dégâts ou plus en grimpant | Il lâche prise |
| Changer d'arme en grimpant | Le changement attend la fin du geste |
| Percuté par une voiture | Il s'effondre, quel que soit son état |
| Tomber dans l'eau l'arme à la main | L'arme est rangée automatiquement |
| Souffle à 0 en plein sprint | Il ralentit jusqu'au trot en 0,5 s |
| Se retourner et marcher en même temps | Le pivot s'arrête, il part |
| Demander à entrer en voiture en l'air | Refusé |
| Attraper un bord l'arme à la main | L'arme est rangée, puis il s'accroche |
| Être touché en étant suspendu, 20 points ou plus | Il lâche prise |
| Appuyer sur saut juste avant d'attraper un bord | Il s'accroche et remonte d'un seul élan |
| Se mettre à couvert pendant une recharge | Il se colle au mur et la recharge continue |
| Sprinter à couvert | Il quitte le mur et part |
| Un choc de voiture dans son couvert | Il quitte le mur et trébuche, ou s'effondre |
| Pousser une porte pendant une recharge | L'épaule pousse la porte, la recharge continue |
| Viser en passant une porte | La main lâche la porte, l'arme se lève |

Écris un test automatique pour **chaque ligne** de ce tableau.

## 13. Pour rendre le corps vivant

Ces idées sont classées par effet obtenu pour le travail demandé.

### À faire en premier

- **Démarrages et arrêts :** un vrai premier pas et un vrai dernier pas, au lieu de passer d'« immobile » à « marche ».
- **Respiration :** le torse bouge toujours un peu, plus vite quand le souffle est bas.
- **Attentes variées :** changer d'appui, se gratter le bras, regarder autour. Toutes les 6 à 15 s, jamais deux fois la même à la suite.
- **Clignement des yeux :** toutes les 3 à 6 s, et presque toujours quand la tête tourne vite.
- **Bruits de pas :** un seul type de sol pour l'instant, avec plusieurs sons en rotation et un volume lié à l'allure.

### Ensuite

- **Santé visible :** à 2 segments ou moins, il boite ; à 1 segment, une main sur la blessure.
- **Foule :** il tourne l'épaule pour passer entre deux personnes. En sprint, un choc le déséquilibre et fait réagir le passant.
- **Trébucher :** rare, seulement en sprint sur un obstacle de 10 à 35 cm ou dans un virage trop serré. Le geste est décrit dans la partie 3.
- **Équilibre :** à l'arrêt à moins de 20 cm d'un vide, il écarte un peu les bras et regarde en bas.
- **Marcher avec quelqu'un :** pendant une conversation, il cale son allure sur l'autre personne, entre 0,9 et 1,6 m/s.
- **Mains occupées :** dans les poches, au téléphone, avec un café.
- **Objets qui suivent :** veste, sac et chaîne bougent avec un léger retard.
- **Météo :** main en visière au soleil, front essuyé en pleine canicule, épaules rentrées sous la pluie.

### Plus tard

- **S'adosser et s'asseoir** sur un muret ou une rambarde quand on ne touche à rien pendant 20 s.
- **Impacts :** le corps réagit à l'endroit touché, puis revient à son animation.
- **Sols différents :** sable, carrelage mouillé, bruits de pas et traces. À ne pas coder maintenant.
- **Démarche personnelle** selon la tenue, la corpulence et la fatigue, avec le calque additif « Style » du guide PNJ.

## 14. Animations nécessaires

Format Humanoid, boucles « In Place », sauf pour les gestes marqués (RM), qui utilisent le déplacement de l'animation.

| Groupe | Animations | Nombre |
| --- | --- | --- |
| Immobile | Attente, 4 variantes | 5 |
| Se retourner | 90° et 180°, à gauche et à droite (RM) ; 90° accroupi, à gauche et à droite (RM) | 6 |
| Marche | Avant, départ, arrêt | 3 |
| Trot | Avant, départ, arrêt | 3 |
| Sprint | Avant, arrêt, demi-tour (RM) | 3 |
| Accroupi | Attente, marche, marche rapide, entrer, sortir | 5 |
| Marche en visée | 8 directions | 8 |
| Saut | Départ, en l'air, 3 réceptions, roulade (RM) | 6 |
| Grimper | Enjamber, monter, se hisser, attraper le bord (RM) | 4 |
| Échelle | Monter, descendre, entrer, sortir | 4 |
| Saut agressif | Vol allongé, roulade avec reprise de course (RM) | 2 |
| Descendre | Appui sur une main, assis puis glisser, se retourner et s'accrocher (RM) | 3 |
| Suspendu | Attente, gauche, droite, remonter (RM) | 4 |
| Se relever | Depuis le dos, depuis le ventre, trébucher | 3 |
| Eau, surface | Marche dans l'eau, surplace, brasse, crawl | 4 |
| Eau, dessous | Surplace, nage lente, nage rapide, manque d'air | 4 |
| Eau, transitions | Plongeon canard, plongeon tête la première, saut pieds en avant, grande inspiration, toux, sortie sur un bord (RM) | 6 |
| Se rattraper | Attraper le bord avec l'élan (RM), doigts qui glissent, remonter d'un élan (RM) | 3 |
| À couvert, debout | Entrer, attente, déplacement, se pencher, tir à l'aveugle | 5 |
| À couvert, accroupi | Entrer, attente, déplacement, se redresser pour viser, tir à l'aveugle | 5 |
| Portes | Pousser en marchant, pousser au trot, coup d'épaule, tirer, poignée bloquée, rebond contre une porte fermée | 6 |
| **Total à pied et dans l'eau** | | **92** |

Pour le couvert, l'autre côté s'obtient en miroir. Attention : le miroir change l'arme de main. Applique-le seulement aux jambes et au bassin, et laisse l'IK placer les bras.

Les 36 animations en voiture sont listées dans `VOITURE.md`.

### Trouver de nouvelles animations

**Toutes ces animations sont provisoires : elles seront remplacées avant la sortie du jeu.** La licence n'est donc pas un critère de choix pour l'instant. Il faut chercher sur internet de nouvelles animations **gratuites** et **les plus réalistes possible** pour les 92 gestes du tableau, et pour ceux de `VOITURE.md`.

Ne garde pas une animation existante seulement parce qu'elle est déjà là : si tu en trouves une plus réaliste, prends-la.

#### Critères de choix

1. **Réalisme d'abord :** préfère la capture de mouvement (*mocap*) à l'animation faite à la main. Le poids doit se sentir : bassin qui bouge, talon qui se pose avant la pointe, bras qui balancent naturellement.
2. **Pas de style exagéré :** aucune démarche de dessin animé, de super-héros ou de soldat.
3. **Cohérence :** prends si possible toute une allure (départ, boucle, arrêt) chez le même acteur ou dans le même pack.
4. **Technique :** format FBX ou BVH, 30 images par seconde ou plus, compatible Humanoid.

#### Où chercher

| Source | Intérêt | À savoir |
| --- | --- | --- |
| [Mixamo](https://www.mixamo.com) | Très grand choix, bon point de départ | Compte Adobe gratuit. Qualité inégale : trier |
| [Rokoko, 263 animations gratuites](https://www.rokoko.com/resources/download-263-rokoko-motion-capture-assets) | Vraie capture de mouvement | Très varié, à trier |
| [Rokoko, 16 marches et courses](https://www.rokoko.com/es/resources/rokoko-mocap-16-free-walk-and-run-cycle-animations) | Marche et course, doigts compris | Bon choix pour les allures de base |
| [ActorCore](https://actorcore.reallusion.com) | Mocap propre | Seulement les animations marquées gratuites |
| [CMU](http://mocap.cs.cmu.edu) | Plus de 2 000 mouvements réels | Souvent à nettoyer : tremblements, pieds qui glissent |
| [LAFAN1](https://github.com/ubisoft/ubisoft-laforge-animation-dataset) (Ubisoft) | Mocap de studio : marche, course, sprint, sauts, accroupi, visée, obstacles | À essayer en premier. 77 longues prises en BVH, à découper. Git LFS nécessaire. Prototype seulement |
| [Bandai Namco Research](https://github.com/BandaiNamcoResearchInc/Bandai-Namco-Research-Motiondataset) | Marches et courses dans plusieurs styles | Format BVH. Prototype seulement |
| Unity Asset Store, filtre « Free » | Packs déjà prêts pour Unity | Vérifier la page de chaque pack |

Ne télécharge rien sur les sites qui copient des packs payants : en plus d'être illégaux, leurs fichiers peuvent contenir des virus.

#### Méthode

1. Commence par les sources **sans compte** : LAFAN1, Rocketbox, CMU, Bandai Namco. Regarde aussi dans `Assets/Animations/A_trier` : j'y aurai peut-être déposé des fichiers.
2. Pour chaque geste, choisis la plus réaliste et installe-la. Note les autres possibilités.
3. S'il faut un compte, ne bloque pas : note le geste, le nom de l'animation et le lien dans `Docs/A_TELECHARGER.md`.
4. Importe-les en Humanoid, règle les boucles et ajoute les courbes `PoidsPiedGauche`, `PoidsPiedDroit` et `TempsAvantPose`. Écris un outil qui les calcule tout seul à partir de la hauteur et de la vitesse des pieds.
5. Garde l'ancienne et la nouvelle dans le catalogue, avec un bouton pour passer de l'une à l'autre dans la scène d'essai. Je trancherai plus tard.
6. Note chaque animation gardée dans `Docs/ANIMATIONS.md` : geste, nom, lien, statut (provisoire ou définitive). Cette liste servira à n'en oublier aucune au moment du remplacement.

**S'il manque un geste**, fabrique une version provisoire : quelques poses clés, complétées par l'IK et la physique. Un geste simple mais qui fonctionne vaut mieux qu'un trou. Signale-le dans la liste.

#### Pouvoir tout remplacer facilement

- Le code n'utilise jamais le nom d'un fichier. Il passe par un ScriptableObject `CatalogueAnimations`, qui associe chaque geste à une animation.
- Remplacer une animation se fait en glissant la nouvelle dans ce catalogue, sans toucher au code ni à l'Animator.
- Chaque entrée a une case « provisoire ». L'outil de création du jeu affiche la liste des animations provisoires restantes.
- La vitesse d'origine de chaque clip est notée dans le catalogue, pour que les pieds ne glissent pas après un remplacement.
- Range les fichiers dans `Assets/Animations/Base`. N'envoie pas les fichiers bruts sur un dépôt Git public.

Certaines pourront plus tard laisser la place à nos propres captures : le système doit donc accepter n'importe quelle source.

### Changer de personnage si son squelette bloque

Le modèle actuel est lui aussi **provisoire**. Si son squelette (*rig*) empêche les animations ou l'IK de bien fonctionner, cherche sur internet un autre modèle **gratuit** et **le plus réaliste possible**. Comme pour les animations, il servira seulement en attendant le vrai personnage.

#### Vérifier d'abord le modèle actuel

| À vérifier | Pourquoi |
| --- | --- |
| Il est accepté en Humanoid, sans os manquant | Sans cela, aucune animation ne s'adapte |
| Bras, avant-bras, mains, cuisses, tibias et pieds séparés | L'IK plie les coudes et les genoux |
| Cou, tête et au moins deux os de colonne | Le regard se répartit entre la tête et le torse |
| Os des yeux | Les yeux partent avant la tête. S'ils manquent, reporte leur part sur la tête |
| Os des doigts | Tenir une arme, attraper un bord |
| Épaules, coudes et genoux qui se plient sans se déformer | Visible accroupi et en escalade |

Essaie d'abord de corriger la configuration Humanoid. Ne change de modèle que si le problème vient vraiment du squelette, et note lequel.

#### Choisir un remplaçant

1. **Proportions humaines réelles**, entre 1,70 et 1,85 m. Pas de style dessin animé, pas de carrure de super-héros.
2. **Tenue simple** : jean, t-shirt ou veste, chaussures. Pas d'armure, de cape ou de robe, qui cachent les défauts des jambes.
3. **Visage et peau crédibles**, avec leurs textures d'origine.
4. **Léger** : moins de 60 000 triangles, avec des versions allégées si possible.

| Source | Intérêt | À savoir |
| --- | --- | --- |
| [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox) | 115 personnages avec squelette, et 417 animations compatibles | À essayer en premier. Un script d'import pour Unity est fourni |
| [Mixamo](https://www.mixamo.com) | Personnages déjà prêts pour ses animations | Choisir seulement les plus réalistes |
| MPFB, dans Blender | Corps réglable, déjà prévu dans le guide PNJ | Demande plus de préparation |
| [MetaHuman](https://www.metahuman.com) | Le plus réaliste | Lourd et long à adapter à Unity : pas pour un simple modèle provisoire |

Choisis le meilleur, installe-le à côté de l'ancien et note deux autres possibilités avec un lien. Je trancherai plus tard.

#### Rendre le personnage remplaçable

- Le joueur est séparé en deux : un objet **Logique** (déplacement, commandes, santé) et un objet **Apparence** (modèle, Animator, IK).
- Changer de personnage revient à changer l'objet Apparence. Les scripts retrouvent les os grâce au système Humanoid, jamais par leur nom.
- Les réglages propres au corps sont dans un ScriptableObject `ReglagesCorps` : taille, longueur des jambes, hauteur des yeux, hauteur de cheville, écart des mains.
- Garde l'ancien modèle dans le projet tant que je n'ai pas validé le nouveau.
- Note le modèle utilisé dans `Docs/ANIMATIONS.md`, avec le statut « provisoire ».

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `ReglagesDeplacement` | ScriptableObject | Toutes les valeurs de ce fichier |
| `CommandesJoueur` | MonoBehaviour | Lit le clavier et la manette, envoie des ordres |
| `MoteurDeplacement` | MonoBehaviour | Vitesse, rotation, pentes, saut, chute (avec un `CharacterController`) |
| `DetecteurObstacle` | MonoBehaviour | Mesure hauteur, épaisseur et place libre |
| `Grimper` | MonoBehaviour | Choisit et joue le geste |
| `Souffle` | MonoBehaviour | Valeur, dépenses et récupération |
| `GestionnaireEtats` | MonoBehaviour | Priorités, canaux et commandes gardées en mémoire. Le seul à changer l'état du corps |
| `SautAgressif` | MonoBehaviour | Deuxième appui, vol, roulade et reprise |
| `Descendre` | MonoBehaviour | Bords, suspension, descente |
| `CorpsPhysique` | MonoBehaviour | S'effondrer, repérer la position, se relever |
| `RattrapageBord` | MonoBehaviour | Bord à portée en l'air, prise, balancement |
| `ACouvert` | MonoBehaviour | Choix du mur, déplacement, coins, se pencher |
| `PasserPorte` | MonoBehaviour | Choix du geste selon l'allure et le sens |
| `Porte` | MonoBehaviour | Angle, masse, verrou, bruit. Posé sur la porte |
| `CameraPied` | MonoBehaviour | Position, murs, ruelles, épaule |
| `ReglagesCamera` | ScriptableObject | Une ligne par situation |
| `Nage` | MonoBehaviour | Surface, plongée, flottaison |
| `Apnee` | MonoBehaviour | Air, signes et noyade |
| `ZoneEau` | MonoBehaviour | Surface, fond, courant |
| `Foulee` | MonoBehaviour | Longueur des pas, rythme, bassin |
| `PrevisionPieds` | MonoBehaviour | Point d'arrivée et chemin du pied |
| `AnimationCorps` | MonoBehaviour | Transmet l'état à l'Animator |
| `CatalogueAnimations` | ScriptableObject | Associe chaque geste à une animation, avec sa vitesse d'origine |
| `ReglagesCorps` | ScriptableObject | Mesures du modèle utilisé |
| `Regard` | MonoBehaviour | Yeux, tête, torse et priorités |
| `PivotSurPlace` | MonoBehaviour | Décide quand le corps se retourne et corrige l'angle final |
| `PiedsIK` | MonoBehaviour | Bassin, pieds, verrouillage |
| `MainsIK` | MonoBehaviour | Murs, rampes, portes, arme |
| `PoidsIK` | MonoBehaviour | Applique le tableau des poids, avec les transitions |

- L'IK utilise le package **Animation Rigging** : Two Bone IK pour les bras et les jambes, Multi-Aim pour la tête et le torse.
- `MoteurDeplacement` ne lit jamais le clavier et ne connaît pas l'IK. Les PNJ lui envoient les ordres de leur navigation.
- Les scripts d'IK lisent l'état du corps, mais ne déplacent jamais le personnage. Seul `PivotSurPlace` peut demander une rotation à `MoteurDeplacement`.
- La physique du corps utilise un squelette préparé à l'avance, désactivé tant qu'il ne sert pas.
- Performances : IK complète pour le joueur, pieds et regard pour les PNJ à moins de 15 m, rien au-delà.

### Événements

`AllureChangee`, `Saut`, `Reception` (hauteur), `PiedPose` (pied), `GesteGrimper`, `SouffleBas`, `CorpsEffondre`, `Releve`, `EntreeEau`, `SortieEau`, `AirBas`, `BordAttrape`, `CouvertPris`, `CouvertQuitte`, `PorteOuverte` (bruit).

`Reception` envoie ses dégâts au script `Sante` de `BARRE_DE_VIE.md`.

## Ordre de création

1. **La scène d'essai**, décrite juste après : un simple sol plat, que tu complètes ensuite à chaque étape selon les besoins.
2. **Les allures**, avec une simple capsule : vitesse, rotation, pentes, souffle, accroupi normal et rapide.
3. **La caméra**. Tout le reste se juge à travers elle.
4. **Le gestionnaire d'états** et ses tests. Tout le reste s'appuie dessus.
5. **Le modèle et les animations** : vérification du squelette, recherche, catalogue, puis les allures de base.
6. **La foulée et les pieds** : longueur des pas, pose au sol, prévision, dans cet ordre.
7. **Le regard**, puis se retourner sur place.
8. **Sauter, tomber**, puis le saut agressif.
9. **S'effondrer et se relever**.
10. **Grimper**, puis **descendre**, puis **se rattraper à un bord**, un geste à la fois.
11. **Les mains**, puis **les portes**.
12. **Se mettre à couvert**.
13. **Nager** : entrer, surface, plongée, apnée, sortie.
14. **Le corps vivant**, dans l'ordre de la partie 13.

Après chaque étape, relance tous les tests précédents : une nouveauté ne doit rien casser.

Un panneau de test affiche l'état actuel et sa priorité, l'allure, la vitesse, la foulée, le rythme, la pente, le souffle, l'air, l'obstacle ou le vide mesuré, la cible du regard et tous les poids d'IK. Chaque IK peut être coupée séparément pour comparer.

## La scène d'essai

Crée une scène `Essai`, séparée de la ville, avec **seulement un sol plat** au départ. **Ne prépare aucun parcours à l'avance.** La scène grandit avec le travail : quand une mécanique a besoin de quelque chose pour être essayée, ajoute-le à ce moment-là.

**À chaque nouvelle mécanique**

1. Demande-toi ce qu'il faut pour l'essayer : le cas normal, le cas limite et le cas qui doit échouer.
2. Regarde d'abord si un élément déjà présent dans la scène suffit.
3. Sinon, ajoute **le strict nécessaire** : décor, objet, personnage, animation ou son.
4. Essaie, corrige, puis passe à la suite. Garde l'élément s'il sert à un test automatique, sinon supprime-le.

Exemple : pour se rattraper à un bord, deux toits suffisent, avec un écart réglable. Pas besoin d'un quartier entier.

- Si un problème apparaît, reproduis-le avec un petit élément fait pour lui. Il servira ensuite de test, pour que le problème ne revienne pas.
- Préfère un élément **réglable** (hauteur d'un mur, largeur d'une ruelle, écart entre deux toits) à dix copies.
- Des formes simples suffisent pour le décor. Range chaque élément sous un objet qui porte le nom de sa mécanique.
- Ce qui vient d'internet est provisoire : note-le dans `Docs/ANIMATIONS.md` ou `Docs/OBJETS_PROVISOIRES.md`.
- `VOITURE.md` et `RADIO.md` utilisent la même scène et la même méthode.

## Tests

- [ ] Marche à 1,4 m/s, trot à 4 m/s, sprint à 6,5 m/s sur sol plat
- [ ] Arrêt en 1,51 m après un sprint et en 0,57 m après un trot (tolérance de 5 cm)
- [ ] Vitesse de 3,11 m/s au trot sur une montée de 20°
- [ ] Impossible de monter la pente de 50°
- [ ] Sprint de 12,5 s avec un souffle de 100, puis bloqué jusqu'à 30
- [ ] Saut de 0,6 m de haut, et de 3,81 m de long en sprint (tolérance de 5 %)
- [ ] Chute de 4 m : 12 points sans élan, 6 avec une roulade
- [ ] Murs de 0,3, 0,5, 0,9, 1,4 et 2,2 m : le bon geste à chaque fois. Mur de 2,8 m : aucun
- [ ] Aucun geste s'il n'y a pas la place derrière l'obstacle
- [ ] Caméra à 40° : 6° pour les yeux, 24° pour la tête, 10° pour le torse
- [ ] Accroupi rapide à 2,4 m/s pendant 25 s, puis retour à 1,2 m/s
- [ ] Impossible de se redresser sous un plafond de 1,5 m
- [ ] À l'arrêt, caméra à 70° : les pieds ne bougent pas
- [ ] À l'arrêt, caméra à 110° puis à 170° : le corps finit face à la caméra (tolérance de 2°)
- [ ] Un coup de caméra de moins de 0,2 s ne déclenche aucun pivot
- [ ] En marchant, caméra derrière : coup d'œil de 1 s, sans changer de direction
- [ ] Un pied posé ne glisse pas de plus de 2 cm, à toutes les vitesses entre 0,8 et 6,5 m/s
- [ ] Marche en visée à 0,88 m/s : rythme de 0,85 et foulée de 0,74
- [ ] Sur l'escalier, au moins 90 % des pas se posent à plus de 8 cm du bord des marches
- [ ] Double appui en sprint : environ 4 m en l'air, 3,2 m de roulade, reprise à 5,5 m/s ou plus
- [ ] Double appui en 0,35 s : saut normal
- [ ] En marchant vers un vide de 3 m : descente sans dégât. Au trot : chute
- [ ] En marchant vers un vide de 7 m : il reste suspendu
- [ ] Longer un bord pendant 20 m ne déclenche aucune descente
- [ ] Après une chute de 5,5 m, il se relève depuis le dos et depuis le ventre, sans saut visible (moins de 5 cm entre deux images)
- [ ] Toits séparés de 3 m : saut simple. De 5 m : il arrive sur le bord et se hisse. De 6 m : il reste suspendu. De 8 m : il tombe
- [ ] Attraper un bord : les deux mains à moins de 2 cm du vrai bord
- [ ] Tomber à plus de 9 m/s devant un bord : les doigts glissent, la vitesse est divisée par 2
- [ ] Descendre de balcon en balcon, sur trois étages, sans dégât
- [ ] La caméra ne traverse aucun mur pendant 10 minutes de déplacement au hasard dans les ruelles
- [ ] Devant plusieurs poteaux à la suite, la distance de la caméra ne fait pas d'allers-retours
- [ ] Tourner la souris de la même distance donne le même angle à 30, 60 et 120 images par seconde
- [ ] En visée : sensibilité de 0,70 fois la normale
- [ ] Caché derrière un mur de 2 m, puis de 0,9 m : un tir venant d'en face ne touche jamais le joueur. Penché : il ne touche que ce qui dépasse
- [ ] Il ne se met jamais à couvert sans appui sur la touche
- [ ] Le canon ne tire jamais à travers le couvert
- [ ] Chaque porte, à chaque allure, dans les deux sens : aucun blocage, aucun corps à travers le battant
- [ ] Longer une porte pendant 5 m ne l'ouvre pas
- [ ] Enchaîner sprint, porte, saut agressif, rattrapage et couvert : aucun arrêt involontaire
- [ ] Nage à 0,8 et 1,5 m/s en surface, 0,9 et 1,4 m/s sous l'eau
- [ ] Apnée de 50 s en nage lente avec un souffle de 100, et de 35 s avec un souffle de 50
- [ ] Traverser le tunnel, ramasser l'objet, sortir par le bord et par l'échelle
- [ ] Chute de 12 m dans le grand bain : 16 points
- [ ] Chaque ligne du tableau « Cas précis » de la partie 12
- [ ] 1 000 commandes au hasard pendant 10 minutes : aucun blocage, aucune sortie du décor
- [ ] Les deux pieds touchent le sol à l'arrêt, sur l'escalier et sur la pente de 20°
- [ ] Remplacer une animation dans le catalogue ne demande aucune modification du code
- [ ] Chaque animation utilisée figure dans `ANIMATIONS.md` avec son statut
- [ ] Une version publique du jeu ne peut pas être créée s'il reste une animation ou un modèle provisoire
- [ ] Changer l'objet Apparence ne demande aucune modification du code, et l'IK fonctionne avec les deux modèles

## À régler en jouant

Toutes les valeurs de ce fichier sont des réglages de départ. Les plus sensibles sont l'accélération, le freinage, la vitesse de rotation en sprint et le temps de réaction de la tête. Le personnage doit paraître lourd, mais répondre tout de suite : en cas de conflit, **la réactivité passe avant le réalisme**.
