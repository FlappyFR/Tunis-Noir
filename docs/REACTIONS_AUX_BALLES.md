# Tunis Noir : personne ne tombe pareil

Ce fichier décrit **comment** quelqu'un réagit à une balle : quand il la sent, s'il reste debout, comment il tombe et ce qu'il fait ensuite. Il complète `ZONES_DU_CORPS.md`, qui décide de la gravité, et `DEPLACEMENT.md`, qui fournit l'IK et le corps physique.

- Regarde d'abord ce qui existe déjà : `CorpsPhysique`, `PiedsIK`, `MainsIK`, `Regard`, `GestionnaireEtats`, `FichePNJ`. Complète, ne recrée pas.
- Si `FichePNJ` n'existe pas encore, crée seulement une version minimale avec le courage et le tempérament, facile à remplacer.
- Le code doit pouvoir servir à tous les PNJ et à toutes les armes. Le joueur n'est pas concerné pour l'instant.

## L'idée

Un docker en pleine bagarre prend une balle dans le ventre et avance encore deux secondes avant de baisser les yeux. Un adolescent surpris s'écroule pour une balle dans le pied. **Même arme, deux personnes, deux scènes.**

Quatre règles :

1. **Rien n'est tiré au sort au hasard.** La réaction se calcule à partir de la personne, de la zone et du moment. Le hasard ajoute seulement une petite variation de 15 %.
2. **Le corps lâche tout de suite, la douleur arrive après.** Un genou cassé plie aussitôt, même chez un héros. Mais il peut mettre deux secondes à crier.
3. **Un vivant se protège en tombant, un mort non.** C'est ce qui permet de comprendre la scène sans aucun message.
4. **`ZONES_DU_CORPS.md` garde le dernier mot.** La mort, le KO, l'arme lâchée et les points de vie ne changent jamais. Ce fichier décide seulement quand et comment on le voit.

## 1. Qui est touché

### Le profil du corps

| Valeur | De | À | Origine |
| --- | --- | --- | --- |
| Courage | 0 | 1 | `FichePNJ`, existe déjà |
| Tempérament | 0 | 1 | `FichePNJ`, existe déjà |
| Solidité | 0 | 1 | Nouvelle. Selon le métier, l'âge et la corpulence |
| Poids | 45 kg | 120 kg | Nouvelle. Selon le modèle 3D |

Solidité de départ, à compléter seule si la fiche ne dit rien :

| Personne | Solidité |
| --- | --- |
| Personne âgée | 0,2 |
| Adolescent, employé | 0,3 à 0,4 |
| Adulte en forme, garde | 0,5 à 0,6 |
| Docker, pêcheur, maçon | 0,8 à 0,9 |

```
resistance = 0.6 × courage + 0.4 × solidite
```

Chaque personne a aussi un **nombre personnel**, fixé une fois pour toutes. Il choisit ses petites préférences : la main qu'elle porte à la plaie, sa façon de tomber favorite, sa voix. La même personne réagit donc toujours à sa manière, même trois semaines plus tard.

### L'adrénaline

Une valeur de 0 à 100, propre à chaque PNJ.

| Situation | Adrénaline |
| --- | --- |
| Il ne se doutait de rien | 0 |
| Il entend un coup de feu | +20 |
| Il entre dans le combat | +30 |
| Il est touché | +25, **après** le calcul de la réaction |
| Un ami tombe à côté de lui | +15 |
| Plus de danger pendant 10 s | -5 par seconde |

Surprendre quelqu'un change donc tout : à 0 d'adrénaline, la douleur est immédiate.

### La douleur

Une valeur de 0 à 100. Elle s'additionne à chaque balle et baisse de 1 par seconde. C'est elle qui empêche un PNJ de tenir éternellement.

## 2. Les deux calculs

### La secousse : à quel point le corps est ébranlé

```
secousse = degatsImpact × zone × (1.3 - 0.6 × resistance)
         × (1 - 0.4 × adrenaline / 100) × 70 / poids
```

| Secousse | Réaction |
| --- | --- |
| Moins de 10 | **Encaisse** : un sursaut, il continue |
| 10 à 18 | **Recule** : un ou deux pas pour se rattraper |
| 18 à 28 | **Vacille** : jusqu'à trois pas, les bras cherchent un appui |
| 28 et plus | **Tombe** |

Pour les PNJ touchés par une balle, ce tableau **remplace** la règle « plus de 40 points de dégâts d'un coup » de `DEPLACEMENT.md`.

### Le délai : combien de temps avant d'avoir mal

```
delai = 3 × adrenaline / 100 × (0.5 + 0.5 × courage)
      × zoneDelai × (1 - douleur / 100)
```

- 3 s au maximum par balle et 5 s en tout pour un même combat.
- Au-delà de 60 de douleur, le délai est toujours de 0.
- Ensuite, la douleur augmente : `douleur = douleur + degatsImpact × zone`. L'adrénaline et la résistance la cachent, elles ne l'effacent pas. Pour le genou, la zone vaut 1,5.

### Les valeurs par zone

| Zone | Secousse | Délai | Ce qui lâche tout de suite, sans délai |
| --- | --- | --- | --- |
| Crâne, cœur | – | 0 | Tout |
| Cou | 2 | 0 | Les deux mains |
| Foie | 1,8 | 0,3 | Le souffle |
| Poumons | 1 | 0,8 | Rien, la respiration change |
| Ventre | 1,1 | 1 | Rien |
| Bassin | 1,4 | 0,3 | La hanche |
| Cuisse | 1,3 | 0,5 | La jambe fléchit |
| Genou | – | 0 | La jambe, complètement |
| Mollet | 1,1 | 0,8 | Le pied n'accroche plus |
| Pied | 1,1 | 1 | Rien |
| Épaule | 0,8 | 0,9 | Le bras descend |
| Bras | 0,6 | 1 | Selon `ZONES_DU_CORPS.md` |
| Main | 0,7 | 1 | L'arme tombe |

Pour le genou, le cri et le regard suivent quand même un délai, comme si `zoneDelai` valait 0,5.

### Cinq personnes, la même balle

Une balle de Glock (18,49) dans le ventre :

| Personne | Courage, solidité, poids | Adrénaline | Secousse | Délai |
| --- | --- | --- | --- | --- |
| Jeune guetteur surpris | 0,2 · 0,3 · 58 kg | 0 | 28,4 : **tombe** | 0 s |
| Passant qui a entendu un tir | 0,4 · 0,5 · 72 kg | 20 | 18,8 : **vacille** | 0,4 s |
| Garde en plein combat | 0,5 · 0,6 · 90 kg | 50 | 12,4 : **recule** | 1,1 s |
| Docker en pleine bagarre | 0,6 · 0,9 · 95 kg | 70 | 9,4 : **encaisse** | 1,7 s |
| Chef au milieu d'une fusillade | 0,9 · 0,6 · 80 kg | 90 | 9,5 : **encaisse** | 2,6 s |

Tous perdent exactement les mêmes points de vie.

## 3. Le déroulé

| Phase | Durée | Ce qu'on voit |
| --- | --- | --- |
| 1. **L'impact** | 0,15 s | L'os touché part dans le sens de la balle. Ce qui doit lâcher lâche |
| 2. **Le flottement** | De 0 à 3 s, c'est le délai | Il continue ce qu'il faisait, mais quelque chose cloche |
| 3. **La découverte** | 0,3 à 0,6 s | Il baisse les yeux, sa main trouve la plaie |
| 4. **La réaction** | 0,5 à 2,5 s | Il encaisse, recule, vacille ou tombe |
| 5. **La suite** | Le reste du combat | Il se bat autrement, fuit, se rend ou reste au sol |

### Le flottement

C'est le cœur du système. Il court, tire ou crie encore, mais le joueur doit pouvoir le lire :

- la tache grandit déjà sur le vêtement ;
- un pas sur trois est trop court ou mal posé ;
- le bras touché descend de quelques degrés ;
- son tir est moins précis : bloom × 1,4 ;
- sa phrase s'arrête au milieu.

Avec une secousse de 28 ou plus, il ne finit pas forcément son délai debout : les jambes cèdent au bout de **0,5 s au maximum**. Il comprend alors une fois au sol. Si ses points de vie tombent à 0, il s'effondre aussitôt.

### La découverte

L'ordre du regard dépend de la personne :

| Courage | Il regarde d'abord | Puis |
| --- | --- | --- |
| Moins de 0,4 | Sa plaie, longtemps | Une sortie |
| 0,4 à 0,7 | Sa plaie, 0,4 s | Le tireur |
| Plus de 0,7 | Le tireur | Sa plaie, d'un coup d'œil |

S'il a été désarmé, il regarde d'abord **sa main vide**.

## 4. Rester debout grâce à l'IK

### Les pas de rattrapage

Quand on est poussé, on pose le pied là où le corps est en train de tomber. Le jeu calcule ce point :

```
pointDeRattrapage = positionBassin + vitesseBassin × racine(hauteurBassin / gravite)
vitesseBassin     = vitesseActuelle + directionBalle × secousse / 20
```

Avec un bassin à 0,9 m et une gravité de 14, la racine vaut 0,25 s. Une secousse de 18 pousse à 0,9 m/s : le pied se pose donc **23 cm** plus loin.

1. Choisis le pied le moins chargé, en évitant la jambe blessée si possible.
2. Lève-le de 6 à 10 cm et amène-le au point en 0,22 s, avec `PrevisionPieds`. Il se pose sur le **vrai** sol : marche, trottoir, pente.
3. Le bassin suit et descend de 4 à 8 cm, comme quelqu'un qui se rattrape.
4. Recalcule après chaque pas. Il est stable quand le point est à moins de 10 cm entre ses pieds.

**Il tombe quand même si :**

- le point est à plus de 70 cm ;
- le pied ne peut pas se poser : vide, mur, corps au sol ;
- il a déjà fait trois pas ;
- il doit s'appuyer sur une jambe touchée au genou ou à la cuisse.

Un homme poussé vers un bord de toit sans pouvoir poser son pied tombe donc du toit, sans règle spéciale.

### Le dos, la tête et le bassin

- Le dos se courbe **autour de la plaie** : 25° vers l'avant pour le ventre ou le foie, 12° sur le côté pour les côtes.
- L'épaule touchée part en arrière, l'autre avance.
- La tête résiste au mouvement pendant 0,1 s, puis suit.
- Le bassin descend du côté blessé.
- La respiration devient visible : rapide et haute pour les poumons, bloquée 1,5 s pour le foie.

### La main sur la plaie

1. Le **point d'impact réel** est enregistré sur l'os touché. La main vise ce point, pas le centre de la zone.
2. Elle part au début de la découverte et arrive en 0,25 à 0,45 s, selon une courbe. La paume se pose à plat, les doigts se referment.
3. Le poids de l'IK monte de 0 à 0,8. La main garde un petit retard quand le corps bouge.
4. Choix de la main : celle qui est libre, sinon la plus proche. Il ne lâche une arme à deux mains que si le courage est sous 0,4.
5. Une plaie impossible à atteindre, dans le dos par exemple : la main cherche, n'y arrive pas et s'arrête sur la hanche.
6. Toutes les 3 à 6 s, il décolle un peu la main, la regarde et la repose.

### S'appuyer sur le décor

- Dès qu'il vacille, cherche un appui à moins de 0,9 m, entre 0,6 et 1,4 m de haut : mur, table, voiture, étal, poteau, rambarde.
- La main libre s'y pose en 0,2 s, coude un peu plié. Un bon appui compte comme un pied de plus : il annule une chute si la secousse est sous 35.
- S'il finit par tomber, la main **glisse** le long du mur avec lui, jusqu'à 60 cm du sol, puis lâche. Elle peut laisser une trace.
- Un objet léger (chaise, étagère, plateau) cède : il l'entraîne dans sa chute.
- Une personne à moins de 0,7 m peut servir d'appui. Selon son courage, elle le retient ou s'écarte.

## 5. Les huit façons de tomber

| Chute | Quand | Durée |
| --- | --- | --- |
| **Coupé net** | Crâne, cœur, cou | 0,5 s |
| **À genoux, puis en avant** | Poumons, dos, fatigue | 1,6 s |
| **Assis** | Bassin, ou poussé en arrière avec peu d'élan | 1 s |
| **Plié sur le côté** | Ventre, foie | 1,4 s |
| **En tournant** | Épaule, ou tir de côté | 0,9 s |
| **Emporté** | Il courait à plus de 3 m/s | Selon l'élan |
| **Le long du mur** | Mur à moins de 0,6 m derrière ou à côté | 1,8 s |
| **Retenu** | Il tient un appui, qui finit par lâcher | 2 s |

### Choisir la chute

```
note = 3 (zone correspondante) + 3 (vitesse correspondante) + 2 (decor correspondant)
     + 1 (chute favorite de la personne) - 4 (deja vue parmi les 3 dernieres chutes)
```

- La meilleure note gagne. En cas d'égalité, le nombre personnel tranche.
- « Coupé net » et « emporté » passent avant toutes les autres quand leur condition est remplie.
- Si la chute choisie n'a pas la place, prends la suivante.
- Deux personnes à moins de 20 m ne tombent **jamais** de la même façon à la suite, sauf pour « coupé net ».

### Mélanger l'animation, l'IK et la physique

| Moment | Animation | IK | Physique |
| --- | --- | --- | --- |
| Impact | 100 % | Pieds 1 | 30 % sur l'os touché seulement |
| Flottement | 100 % | Pieds 1, mains selon l'action | 0 |
| Il vacille | 60 % | Pieds 1, mains 1 | 20 % sur le haut du corps |
| Début de chute | 50 % | Mains 1, pieds de 1 à 0 | 50 % |
| Contact avec le sol | 15 % | Mains 1 si conscient | 85 % |
| Au sol, vivant | De 0 à 60 % | Main sur la plaie 0,8 | De 100 à 40 % |
| Au sol, mort | 0 | 0 | 100 % |

Les changements se font en 0,1 à 0,3 s, jamais d'un coup.

### Se protéger en tombant

Si la personne est **consciente** :

1. Un rayon prévoit où le torse va toucher le sol, 0,3 s à l'avance.
2. La main la plus proche s'y pose 0,1 s **avant** le torse. Le coude plie pour amortir.
3. La tête se rentre et se tourne sur le côté.
4. Avec un seul bras valide, l'épaule prend le choc : il tombe plus lourdement.

Si elle est **morte ou inconsciente**, il ne se passe rien de tout cela. Les bras suivent, la tête touche le sol, le corps rebondit à peine.

### Le cœur

La mort est immédiate dans les règles : il ne tire plus et ne parle plus. Mais le corps peut rester debout **0,2 à 0,6 s**, faire un dernier pas, puis tomber « coupé net ». Au crâne, c'est toujours instantané.

## 6. La suite

Une fois la douleur arrivée, courage et tempérament décident :

| | Tempérament faible (moins de 0,5) | Tempérament fort (0,5 ou plus) |
| --- | --- | --- |
| **Courage faible** (moins de 0,4) | **Se fige** : assis, il regarde sa plaie | **Panique** : il crie, rampe, s'enfuit sans regarder |
| **Courage moyen** (0,4 à 0,7) | **Se protège** : il cherche un abri et presse sa plaie | **S'accroche** : il tire encore, mal, en reculant |
| **Courage fort** (plus de 0,7) | **Serre les dents** : il change de position, en silence | **Rage** : il avance encore 3 à 5 s, puis s'arrête net |

- À 0 de vie, au KO ou sans arme, `ZONES_DU_CORPS.md` passe avant.
- **Rester au sol est un choix.** Sous 0,3 de courage, il ne se relève pas même s'il le peut : il attend que ça s'arrête.
- **Se relever aussi est personnel :** une main au mur, en deux fois, en repoussant l'aide d'un ami, ou d'un seul coup avec une grimace.
- La **deuxième balle** ne ressemble pas à la première : moins de délai, plus de douleur, des pas plus lourds. Au ventre, avec un Glock, un chef qui a tenu 2,6 s à la première balle tient 2,3 s à la deuxième et 0,2 s à la troisième.

### La voix

| Moment | Son |
| --- | --- |
| Impact | Souffle coupé, bref |
| Flottement | Rien, ou une phrase interrompue |
| Découverte | Un « ah » de surprise plus que de douleur |
| Après | Selon la suite : silence, cris, jurons, respiration serrée |

Le silence d'un homme qui vient de comprendre vaut mieux qu'un hurlement. Un cri sur trois au maximum est fort.

## 7. Garder ça crédible et léger

- **Sobre :** en cas de doute, prends le plus petit mouvement. Personne ne vole en arrière à cause d'une balle.
- **Aucun ralenti et aucun message.**
- Les chutes ne durent jamais plus de 2,5 s, pour ne pas casser le rythme du combat.
- Les enfants ne sont jamais concernés.

| Distance de la caméra | Ce qui est calculé |
| --- | --- |
| Moins de 25 m | Tout, pour **4 personnes** au maximum en même temps |
| 25 à 60 m | Secousse, délai, choix de la chute, sans IK des mains |
| Plus de 60 m | Secousse et délai, avec une animation simple |

Si une cinquième personne est touchée de près, la plus ancienne finit sa réaction en version simple.

## 8. Animations nécessaires

L'IK et le calcul font l'essentiel de la variété : il faut donc **peu d'animations**, mais bonnes. Provisoires, à chercher ou à fabriquer comme dans `DEPLACEMENT.md`.

| Groupe | Animations | Nombre |
| --- | --- | --- |
| Chutes | Genoux puis avant, assis, plié sur le côté, en tournant, emporté, le long du mur, retenu | 7 |
| Vaciller | Avant, arrière, gauche, droite | 4 |
| Découvrir | Regarder sa plaie, regarder sa main vide | 2 |
| Au sol, vivant | Assis, sur le côté | 2 |
| Se fige | Debout, le regard perdu | 1 |
| **Total** | | **16** |

- « Coupé net » est entièrement physique.
- Chaque animation est jouée avec une vitesse de 90 à 110 % et une version en miroir. Le miroir s'arrête au bassin si une arme est en main.
- Une animation utilisée par deux PNJ proches ne démarre jamais à la même image.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `ReglagesReactions` | ScriptableObject | Tous les tableaux de ce fichier |
| `ProfilCorps` | Classe | Résistance, poids, nombre personnel, lus dans `FichePNJ` |
| `Adrenaline` | MonoBehaviour | Adrénaline et douleur |
| `CalculReaction` | Classe C# sans Unity | Une fonction : profil, zone, dégâts, adrénaline, douleur → secousse, délai, réaction |
| `ReactionBalle` | MonoBehaviour | Les cinq phases, dans l'ordre |
| `Rattrapage` | MonoBehaviour | Point de rattrapage et pas |
| `MainPlaie` | MonoBehaviour | Choix de la main, cible sur la plaie |
| `AppuiDecor` | MonoBehaviour | Recherche d'un mur ou d'un meuble |
| `ChoixChute` | Service | Notes et mémoire des dernières chutes |
| `ProtectionChute` | MonoBehaviour | Mains et tête avant le contact |
| `SuiteBlesse` | MonoBehaviour | Les six comportements |

- `Rattrapage`, `MainPlaie` et `AppuiDecor` donnent des **cibles** à `PiedsIK` et `MainsIK`. Ils ne bougent aucun os eux-mêmes.
- `AppuiDecor` pourra servir ailleurs : ivresse, fatigue, bousculade.
- Le flottement n'est pas un état de `GestionnaireEtats`. Vaciller a la priorité 80, tomber la priorité 90.
- `ReactionImpact` de `ZONES_DU_CORPS.md` garde seulement les sons et le sang.

## Ordre de création

À faire après l'étape 6 de `ZONES_DU_CORPS.md`.

1. **`CalculReaction`** et ses tests, sans décor.
2. **L'adrénaline et la douleur.**
3. **Le délai et le flottement**, avec une simple chute physique à la fin.
4. **Les pas de rattrapage.** C'est l'étape la plus difficile : prends le temps qu'il faut.
5. **La main sur la plaie et le regard.**
6. **Les chutes**, une par une, avec la protection.
7. **S'appuyer sur le décor.**
8. **La suite** : les six comportements.
9. **La voix** et les niveaux de détail.

Pour tester, continue dans la scène `Essai` et ajoute les éléments au fur et à mesure des besoins. Le panneau de test affiche la secousse, le délai, l'adrénaline, la douleur, la chute choisie et ses notes. Il dessine le point de rattrapage, la plaie et l'appui trouvé. Ajoute un bouton « rejouer la même balle » et un autre « même balle, personne suivante », pour comparer.

## Tests

- [x] Les cinq personnes du tableau : bonnes secousses et bons délais (tolérance de 1 %, sans la variation)
- [x] Une cible surprise a toujours un délai de 0
- [x] Le chef, trois balles de Glock au ventre : 2,6 s, 2,3 s, puis 0,2 s (tolérance de 0,1 s, sans la variation)
- [x] Aucun délai de plus de 3 s, et jamais plus de 5 s en tout par combat
- [x] Le délai ne change jamais les points de vie perdus ni une mort
- [x] Une balle au genou fait plier la jambe tout de suite, même à 100 d'adrénaline
- [x] Secousse de 18 : premier pas à 23 cm (tolérance de 3 cm)
- [x] Un pied de rattrapage se pose à moins de 2 cm du sol réel, y compris sur un escalier
- [x] Poussé vers un vide sans appui possible : il tombe dans le vide
- [x] La main arrive à moins de 3 cm de la plaie réelle
- [x] Conscient : une main touche le sol avant le torse. Mort : jamais
- [x] 30 chutes à la suite dans un groupe : jamais deux fois la même à la suite, hors « coupé net »
- [x] La même personne, dans la même situation, choisit la même chute après une sauvegarde
- [x] Aucun membre ne traverse un mur ou le sol de plus de 3 cm pendant une chute
- [x] Six personnes touchées en même temps à moins de 25 m : le jeu reste fluide
- [ ] Sur captures d'écran, une personne qui ne connaît pas les règles distingue un blessé d'un mort

## À ne pas faire maintenant

- Les réactions du joueur
- Les réactions aux coups de poing, aux lames et aux voitures
- Les visages : grimaces et larmes, seulement si le modèle le permet déjà

## À régler en jouant

Commence par le délai maximum : à 3 s, un chef impressionne ; au-delà, on croit à un bug. Ensuite, règle les limites 10, 18 et 28. Le bon dosage : sur dix personnes touchées au hasard, quatre ou cinq encaissent ou reculent, trois vacillent et deux ou trois tombent.
