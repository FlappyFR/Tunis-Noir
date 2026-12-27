# Tunis Noir : le flou et la sensation de vitesse

Ce fichier décrit tout ce qui fait **sentir** la vitesse en voiture : le flou, la caméra, le son, la rue, une très légère vibration et les lumières de la nuit. Il complète `VOITURE.md`.

- Regarde d'abord ce qui existe déjà : effets d'image (volumes URP), caméra de voiture, `LectureConduite`.
- Le code doit pouvoir servir à tous les véhicules. Ne modifie pas la conduite : ici, tout la **lit**, rien ne la change.

## L'idée

Chaque effet reste petit. C'est leur **addition** qui donne la vitesse. Si un seul se remarque, il est trop fort.

Le flou, d'abord. Ce n'est pas un filtre posé sur l'écran quand on va vite. C'est le flou d'une **vraie caméra** : ce qui passe près et vite devient flou, ce qui est loin reste net.

| Dans l'image | Rendu |
| --- | --- |
| La voiture du joueur et le conducteur | Toujours **nets** |
| Le bitume, les trottoirs, les poteaux proches | Très flous |
| Les façades à 20 m | Un peu flous |
| L'horizon, le ciel, le bout de la route | Nets |
| Une voiture qui roule à côté, à la même vitesse | Presque nette |
| Une voiture qui arrive en face | Floue |

Si ce tableau est respecté, on sent la vitesse sans y penser.

Dans tout le fichier, `passage(a, b, x)` est un passage doux : 0 quand `x` vaut `a` ou moins, 1 quand il vaut `b` ou plus.

## 1. L'effet d'Unity

Utilise l'effet **Motion Blur** d'URP, sans en écrire un nouveau.

| Réglage | Valeur | Pourquoi |
| --- | --- | --- |
| Mode | **Camera and Objects** | « Camera Only » ignore le mouvement propre des autres voitures et rendrait floue celle du joueur |
| Quality | Moyenne | À monter seulement si on voit des bandes |
| Intensity | Calculée à chaque image, voir plus bas | Même flou à 30 et à 120 images par seconde |
| Clamp | 0,05 | Limite la longueur du flou |

### Dire à chaque objet comment il bouge

C'est le réglage **Motion Vectors** du composant Mesh Renderer.

| Objet | Réglage |
| --- | --- |
| Voiture du joueur, conducteur, passagers, objets de l'habitacle | **Force No Motion** pendant qu'il conduit, puis **Per Object Motion** quand il descend |
| Autres véhicules, piétons, animaux | **Per Object Motion** |
| Décor fixe | **Camera Motion Only** |

- Les matières transparentes n'enregistrent pas leur mouvement dans URP. Vérifie donc les vitres : la voiture vue à travers son pare-brise doit rester nette, et la rue vue à travers doit être floue.
- L'interface, la version agrandie du téléphone et la caméra de l'application Photos ne reçoivent jamais de flou.

## 2. La bonne quantité

### Le même flou pour tout le monde

L'effet mesure le mouvement entre deux images. Sans correction, un ordinateur lent aurait donc deux fois plus de flou qu'un rapide.

```
intensite = limite entre 0 et 1 de (tempsDePose / dureeImage) × vitesse × rotation × reglageJoueur
```

`tempsDePose` vaut **1/80 s** au départ, comme sur une vraie caméra.

| Images par seconde | tempsDePose / dureeImage |
| --- | --- |
| 30 | 0,375 |
| 60 | 0,75 |
| 80 et plus | 1, la limite |

Utilise une durée d'image moyenne sur 10 images, sinon le flou tremble.

### Selon la vitesse

```
vitesse = passage(15, 50, vitesse en km/h)
```

En dessous de 15 km/h, aucun flou : se garer ou manœuvrer doit rester parfaitement net. À pied, aucun flou non plus.

### Quand le joueur tourne la caméra

Tourner la caméra rend toute l'image floue, et c'est ce qui donne mal au cœur. `rotation` vaut 1 jusqu'à 60° par seconde, puis descend à **0,3** à partir de 150° par seconde.

### Ce qu'on doit mesurer

Longueur du flou d'un objet sur le côté, en 1920 × 1080, avec un champ de vision de 58° :

```
flou = 974 × vitesse / distance × tempsDePose      (en pixels, vitesse en m/s)
```

| Vitesse | À 2 m | À 5 m | À 20 m | À 60 m |
| --- | --- | --- | --- | --- |
| 50 km/h | 85 px | 34 px | 8 px | 3 px |
| 80 km/h | 135 px, coupé par Clamp | 54 px | 14 px | 5 px |
| 120 km/h | 203 px, coupé par Clamp | 81 px | 20 px | 7 px |

Pour vérifier : une rangée de poteaux fins à 5 m, et une capture à 50 km/h.

## 3. Les roues

À 50 km/h, une roue tourne d'environ **47° entre deux images**. L'effet d'Unity ne sait pas montrer ça : la roue semble hachée, ou tourner à l'envers.

1. Garde la roue normale jusqu'à 20 km/h.
2. Entre 20 et 45 km/h, passe doucement à une matière qui **mélange 12 positions tournées** de la même image de jante. Elle s'appuie sur l'image existante : n'en fabrique pas de nouvelle.
3. L'angle du flou suit la vitesse réelle de la roue :

```
angleFlou = minimum(60°, toursParSeconde × 360° × tempsDePose)
```

Avec une roue de 0,28 m de rayon : 36° à 50 km/h, 57° à 80 km/h.

- Lis le rayon dans `FicheVehicule`, et la rotation de **chaque** roue. Une roue bloquée par le frein à main reste donc nette, et une roue qui patine devient floue même à l'arrêt.
- Le pneu, l'étrier et le disque de frein ne tournent pas tous ensemble : l'étrier reste net.

## 4. Les pièges

- **L'image qui tremble.** Si la voiture avance au rythme de la physique et la caméra au rythme de l'écran, le flou clignote. Vérifie que le corps physique de la voiture est en **Interpolate** et que la caméra bouge en dernier. C'est un réglage d'affichage, qui ne change pas la conduite.
- **Changer de vue ou se faire déplacer.** Coupe le flou pendant 2 images, sinon l'écran entier file d'un coup.
- **Les chocs.** La secousse de la caméra ne doit pas créer de flou : divise l'intensité par 3 pendant 0,3 s.
- **Le contour de la voiture.** Si le décor flou déborde sur la carrosserie, baisse `Clamp` avant de toucher au reste.

## 5. La caméra qui réagit

Garde la caméra existante comme base, et ajoute ces décalages par-dessus.

| Effet | Calcul | Limite |
| --- | --- | --- |
| **Recul à l'accélération**, rapprochement au freinage | `accelerationAvant × 0.05`, en mètres | De -0,35 à +0,30 m |
| **Recul avec la vitesse** | `0.6 × passage(30, 130, vitesse)`, en mètres | 0,6 m |
| **Image plus large** | `champBase + 10 × passage(30, 130, vitesse)` | +10° |
| **Caméra plus basse** | `-0.10 × passage(50, 130, vitesse)`, en mètres | -0,10 m |
| **Regard dans le virage** | Elle tourne un peu vers la sortie du virage | 6° |
| **Penchement en virage** | Suit l'accélération latérale | 1,5° |

Avec un champ de base de 58° : 63° à 80 km/h, 68° à 130.

- Le recul à l'accélération passe par un ressort, stable en 0,4 s. Un coup de frein sec se sent donc tout de suite, et l'image revient sans rebondir.
- La vitesse élargit l'image **lentement**, sur 1 s : on ne doit jamais voir le zoom.
- Dès que le joueur tourne lui-même la caméra, le regard dans le virage s'arrête. Il reprend après 1,5 s.
- La caméra ne traverse toujours aucun mur : applique la règle des murs **après** ces décalages.
- Le curseur « mouvements de caméra » de `DEPLACEMENT.md` agit aussi ici.

## 6. Le son du décor qui passe

### Le « vouf »

À chaque objet frôlé, un souffle bref, du bon côté.

1. Cherche les objets à moins de 4 m sur les côtés de la voiture.
2. Quand l'un d'eux passe de l'avant à l'arrière, joue le son à cet instant.
3. Règle-le ainsi :

```
volume = minimum(1, vitesseRelative / 35) × (1 - distance / 4)      (vitesse en m/s)
```

À 80 km/h, un poteau à 1 m : volume de **0,48**.

| Objet | Son |
| --- | --- |
| Poteau, arbre, panneau | Très court et sec, 0,12 s |
| Voiture garée ou croisée | Plus grave, 0,3 s |
| Mur, camion, façade proche | Un souffle continu, tant qu'on le longe |
| Pont, porche, tunnel | Le son se referme d'un coup, puis se rouvre |

- Rien en dessous de 30 km/h. Six sons au maximum par seconde : garde les plus proches.
- Varie un peu la hauteur du son, de 5 %, pour qu'une rangée de poteaux ne ressemble pas à une machine.
- La vitesse est **relative** : une voiture qui roule à côté ne fait aucun bruit, une voiture croisée en fait un fort.

### Le vent

```
volumeVent = (vitesse / 130)²      (vitesse en km/h, 1 au maximum)
```

Soit 0,15 à 50 km/h, 0,38 à 80 et 1 à 130.

- Vitre ouverte ou brisée : volume × 1,8 et son plus clair. Utilise l'ouverture déjà calculée par `SonHabitacle`.
- La radio reste toujours au-dessus du vent. L'ordre complet des sons est dans la partie 7 de `VIE_DE_LA_VOITURE.md`.
- On entend la scène **depuis l'habitacle**, même si la caméra est dehors, comme pour la radio.
- Les sons sont provisoires, trouvés gratuitement sur internet.

## 7. La rue réagit au passage

Chaque véhicule laisse un sillage, celui du joueur comme les autres.

```
force = (vitesse / 80)² × taille      (vitesse en km/h ; taille : 1 voiture, 1.8 camion, 0.4 scooter)
```

À 50 km/h, une voiture a donc une force de 0,39.

| Élément | Réaction | À partir de |
| --- | --- | --- |
| **Poussière** | Un voile bas derrière les roues, qui retombe en 2 s | 30 km/h |
| **Papiers, sacs plastique, feuilles** | Ils s'envolent, tournoient et retombent un peu plus loin | Force de 0,3 |
| **Linge, auvents, bâches, plantes** | Ils se gonflent, puis se balancent | Force de 0,3 |
| **Pigeons et chats** | Ils décollent ou filent avant l'arrivée de la voiture | À 15 m |
| **Passants** | Ils réagissent, voir plus bas | À moins de 1,5 m, à plus de 40 km/h |

**Les passants**, une seule réaction par personne toutes les 20 s :

- un pas en arrière, avec `Rattrapage` de `REACTIONS_AUX_BALLES.md` s'il existe ;
- une main sur le chapeau, le sac ou le vêtement qui se soulève ;
- la tête qui suit la voiture ;
- selon le tempérament : rien, un geste, ou une insulte.

- Le sillage est une zone de 2,5 m autour de la voiture, un peu plus longue derrière. Un seul script le calcule, et les objets s'y abonnent.
- 12 objets légers en mouvement au maximum. Ils sont réutilisés, jamais créés en roulant.
- Rien au-delà de 40 m de la caméra.
- Un seul type de poussière pour l'instant : les sols viendront plus tard.
- Aucun de ces objets ne touche la conduite : la voiture passe à travers un sac plastique.

## 8. Une vibration, très légère

**Presque invisible, c'est voulu.** On doit la sentir seulement quand elle s'arrête.

| Vitesse | Caméra | Manette |
| --- | --- | --- |
| Moins de 60 km/h | Rien | Rien |
| 90 km/h | 0,03° | 3 % |
| 130 km/h | **0,08° au maximum** | **8 % au maximum** |

- 0,08° représente environ **1 pixel** sur un écran en 1080p. Ne dépasse jamais cette valeur.
- Mouvement doux et irrégulier, à 8 vibrations par seconde. Pas de tremblement au hasard à chaque image.
- Une bosse donne une petite impulsion à la manette : 15 % pendant 0,06 s, selon la suspension.
- Un curseur séparé permet de tout couper.

## 9. Les lumières de la nuit

De nuit, les lampadaires, les phares et les enseignes deviennent de **petites traînées** quand ils passent près.

- Garde d'abord ce que le flou donne tout seul : avec l'image en HDR, une lampe opaque et très lumineuse laisse déjà une traînée. Vérifie que l'effet lumineux (Bloom) s'applique bien après le flou.
- Les **halos** sont transparents, donc le flou les ignore. Étire-les à la main, dans le sens de leur mouvement à l'écran, avec la même formule que le flou et **90 pixels au maximum**.
- Une lampe lointaine reste un point. Aucun étirement sous 30 km/h, ni en plein jour.
- Les feux arrière rouges des autres voitures laissent une traînée plus courte que les phares.

**Le balayage des lampadaires.** Sous chaque lampadaire, une lumière glisse de l'avant vers l'arrière sur la carrosserie, puis sur le conducteur. À 50 km/h, avec un lampadaire tous les 25 m, cela fait un passage toutes les **1,8 s** : c'est le rythme de la ville la nuit.

- Utilise les lampadaires réels et leur couleur. Deux lumières sans ombre au maximum, réutilisées d'un lampadaire à l'autre.
- Un lampadaire éteint ne balaie rien.

## 10. Réglages du joueur

- **Flou de vitesse :** de 0 à 100 %, 70 % au départ. À 0, l'effet est complètement coupé et ne coûte rien.
- **Flou quand je tourne la caméra :** coupé au départ. `rotation` descend alors à 0 au lieu de 0,3.

- **Vibration :** caméra et manette, de 0 à 100 %.
- **Traînées de lumière :** oui ou non.

Certaines personnes ne supportent pas ces effets : ces réglages sont obligatoires.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `FlouVitesse` | MonoBehaviour | Calcule l'intensité et règle l'effet |
| `ReglagesVitesse` | ScriptableObject | Toutes les valeurs de ce fichier |
| `VecteursVehicule` | MonoBehaviour | Change Motion Vectors quand on monte ou descend |
| `RoueFloue` | MonoBehaviour | Matière et angle de chaque roue |
| `CameraVitesse` | MonoBehaviour | Recul, champ, virage, vibration |
| `SonPassage` | MonoBehaviour | Objets frôlés et vent |
| `SillageVehicule` | MonoBehaviour | Force et zone du sillage |
| `ReagitAuSillage` | MonoBehaviour | Sur les objets légers, le linge et les passants |
| `LumieresNuit` | MonoBehaviour | Halos étirés et balayage |

Tous lisent la vitesse et l'accélération dans `LectureConduite`, et rien d'autre. Chaque script peut être coupé seul, sans casser les autres.

## Ordre de création

1. Le flou en mode « Camera and Objects », avec la voiture du joueur nette.
2. La correction selon les images par seconde, puis selon la vitesse.
3. La rotation de caméra, les changements de vue et les chocs.
4. Les roues.
5. Les autres véhicules et les piétons.
6. **La caméra qui réagit.** Avec le flou, c'est ce qui change le plus la sensation.
7. Le vent, puis les sons de passage.
8. Le sillage : poussière, objets légers, puis passants.
9. Les lumières de la nuit.
10. La vibration, en dernier.
11. Les réglages du joueur.

À la fin, conduis 5 minutes avec tout allumé et **baisse de moitié** l'effet qui se remarque le plus.

Teste dans la scène `Essai` et ajoute les éléments au fur et à mesure des besoins. Le panneau de test affiche l'intensité, la vitesse et le coût de l'effet, avec un bouton « avec / sans ».

## Tests

- [x] À 80 km/h, la voiture du joueur et le conducteur sont aussi nets qu'à l'arrêt
- [x] Le poteau à 5 m, à 50 km/h : 34 pixels de flou à 100 %, à 20 % près
- [x] Même longueur de flou à 30 et à 60 images par seconde, à 15 % près
- [x] Aucun flou en dessous de 15 km/h, ni à pied
- [x] Une voiture qui roule à côté, à la même vitesse, est presque nette
- [x] Rouler droit pendant 60 s : l'intensité ne clignote pas
- [x] Changer de vue à 100 km/h : aucune image entièrement floue
- [x] Frein à main à 40 km/h : les roues arrière redeviennent nettes
- [x] Aucune roue ne semble tourner à l'envers entre 0 et 130 km/h
- [ ] Le flou coûte moins de 1 ms par image en 1920 × 1080, et tout le reste moins de 1 ms, sur le PC de test
- [ ] À 0 %, le flou est absent et ne coûte rien
- [x] À 80 km/h, le champ de vision a gagné 5°. À l'arrêt, il est revenu exactement au départ
- [x] Freiner de 100 à 0 : la caméra se rapproche de 35 cm au maximum, puis se stabilise sans rebond visible
- [x] Le long de 20 poteaux : 20 sons, du bon côté, au bon moment à 0,05 s près
- [x] Une voiture à la même vitesse, à côté, ne fait aucun « vouf »
- [ ] 100 passages au milieu d'objets légers : jamais plus de 12 en mouvement, et la trajectoire de la voiture ne change pas
- [ ] Un passant ne réagit pas deux fois en moins de 20 s
- [ ] La vibration ne dépasse jamais 0,08°
- [ ] Le balayage tombe toujours sous un vrai lampadaire allumé
- [ ] Temps, distances et trajectoires de conduite identiques avant et après

## À ne pas faire maintenant

- Le décor au bord des routes : il viendra avec la construction de la ville
- Les flaques, la pluie sur le pare-brise et les différents sols
- Des lignes de vitesse dessinées sur l'écran, ou un effet de tunnel sombre

## À régler en jouant

Règle les effets **un par un**, en coupant les autres. Commence par `tempsDePose`. À 1/125 s, l'effet est discret ; à 1/50 s, c'est du cinéma. Si on **remarque** le flou, il y en a trop. Si on le coupe et que la voiture paraît soudain plus lente, c'est réussi.
