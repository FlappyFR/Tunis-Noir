# Tunis Noir : la rue te répond

Ce fichier décrit cinq façons dont la ville répond au joueur : le son qui entre par la vitre, les gens qui entendent ta musique, le langage du klaxon, un passager vivant, et surtout **les gens du quartier qui te reconnaissent**.

- Regarde d'abord ce qui existe déjà : `SonHabitacle`, `EmetteurRadio`, `FichePNJ`, réputation, témoins, passager. Complète, ne recrée pas.
- Le code doit pouvoir servir à tous les PNJ et à tous les véhicules. Ne modifie pas la conduite.

## L'idée

Le joueur ne traverse pas un décor : il traverse **la vie des autres**. Ils l'entendent, le voient passer, et finissent par le connaître.

Dans tout le fichier, `passage(a, b, x)` vaut 0 quand `x` est à `a` ou moins, 1 quand il est à `b` ou plus, avec un passage doux entre les deux.

## 1. La vitre et la ville

Vitre fermée, la voiture est une bulle. Vitre ouverte, la ville entre.

### Ce qu'on entend

```
presenceVille = (0.12 + 0.88 × ouvertureVitre) × (1 - passage(20, 60, vitesse en km/h))
```

`ouvertureVitre` va de 0, fermée, à 1, grande ouverte. Compte la vitre la plus ouverte.

| Situation | Présence de la ville |
| --- | --- |
| Fermée, à l'arrêt | 0,12 : une rumeur étouffée |
| À moitié ouverte, à l'arrêt | 0,56 |
| Ouverte, à l'arrêt | 1 |
| Ouverte, à 40 km/h | 0,5 |
| Ouverte, à 60 km/h et plus | 0 : le vent a tout pris |

- Le son change **pendant** que la vitre bouge, pas à la fin.
- Vitre fermée, il ne reste que les graves. Reprends les fréquences de `RADIO.md`.
- Après une minute vitre fermée, ouvrir la vitre donne un léger sursaut : la ville paraît plus forte pendant 1 s, puis s'installe.

### Les sons de la ville

Un composant `SourceVille` se pose dans le décor : son, portée, heures, jours, météo.

| Source | Portée | Quand |
| --- | --- | --- |
| Café : tasses, cartes, match à la télé | 20 m | Matin et soir, plus fort les jours de match |
| Souk : vendeurs, chariots | 30 m | Matin et journée |
| Dispute ou rires au balcon | 25 m | Soir, au hasard |
| Friture, grillades | 12 m | Midi et soir |
| Appel à la prière, au loin | 150 m | Aux heures prévues |
| Sortie d'école | 40 m | Midi et fin d'après-midi |
| Chantier | 60 m | Journée |
| Mer, mouettes, bateaux | 80 m | Toujours, près de l'eau |

8 sources actives au maximum autour de la voiture. Ces sons servent aussi à pied, à pleine présence.

### Parler par la vitre

- **Vitre fermée, on ne se comprend pas.** Un PNJ qui veut parler se penche et toque à la vitre. Le joueur ouvre, et la conversation commence.
- On comprend les paroles à partir d'une vitre à moitié ouverte et sous 20 km/h.
- Fermer la vitre au milieu d'une phrase est une réponse : le PNJ le prend mal, sauf s'il pleut.
- Un gardien, un policier ou un vendeur au feu rouge utilisent la même règle.

## 2. Ils entendent ta musique

### Jusqu'où elle s'entend

```
portee = volumeRadio × (3 + 22 × ouverture)      (en mètres)
```

`volumeRadio` et `ouverture` sont ceux de `RADIO.md` : 0 fermé, 0,5 vitre ouverte, 1 portière ouverte.

| Radio au cran 8 (volume 0,64) | Portée |
| --- | --- |
| Tout fermé | 2 m |
| Vitre ouverte | 9 m |
| Portière ouverte | 16 m |

### Les goûts

Ajoute à chaque `StationRadio` un **genre**, et à chaque `FichePNJ` un ou deux genres aimés et un genre détesté. Si la fiche ne dit rien, choisis selon l'âge, puis avec le nombre personnel.

| La personne | Sa réaction |
| --- | --- |
| Aime ce genre | Hoche la tête en rythme, sourit, lève le pouce, demande de monter le son. Les plus sociables dansent deux secondes |
| Est indifférente | Rien, ou un coup d'œil si c'est fort |
| Déteste ce genre | Grimace, geste de la main, une remarque |
| Est âgée, et le son est fort | « Baisse-moi ça ! », quel que soit le genre |
| Est au feu rouge à côté | S'il aime, il met la même station. Sinon, il remonte sa vitre |

### Les moments

| Moment | Ce qui se passe |
| --- | --- |
| Après 23 h, cran 7 ou plus, vitre ouverte | Une lumière s'allume. Puis une voix au balcon. À la troisième fois au même endroit, **un seau d'eau** |
| Un enterrement passe | Garder la musique forte : respect -5. L'éteindre : +3 |
| Un mariage | Les invités approuvent, quelle que soit la musique |
| Près d'un policier, la nuit, cran 9 ou 10 | Il fait signe de baisser. Insister mène au contrôle |

- Une seule remarque toutes les 90 s dans la même rue, et rien au-dessus de 30 km/h.
- Les gestes en rythme utilisent le tempo de `MorceauRadio`. Sans tempo, la personne ne danse pas.

## 3. Le langage du klaxon

### Ce que dit le joueur

| Klaxon | Sens | Réponse possible |
| --- | --- | --- |
| Un coup bref, moins de 0,25 s | « Attention », « avance » | Le piéton regarde et s'écarte |
| **Deux coups brefs** en moins de 0,6 s | « Salut ! » | Ceux qui te connaissent saluent |
| Un coup long, plus de 1 s | « Bouge ! » | Insulte si le tempérament dépasse 0,6. Sinon, il se presse |
| Plusieurs coups longs | Énervement | Le conducteur peut descendre |

Le klaxon part toujours immédiatement : le jeu comprend le sens juste après.

### Quand on bloque la route

**C'est obligatoire : on ne bloque pas une route à Tunis en silence.** Cela vaut pour une voiture arrêtée, un piéton au milieu ou un PNJ qui traîne.

```
patience = 3 + 9 × (1 - temperament)      (en secondes)
```

Un tempérament de 0,8 attend 4,8 s ; un tempérament de 0,2 attend 10,2 s.

| Étape | Quand | Ce qu'il fait |
| --- | --- | --- |
| 1 | Fin de la patience | Un coup bref |
| 2 | 4 s plus tard | Deux ou trois coups, et un geste de la main |
| 3 | 5 s plus tard | Un coup long, la tête par la vitre, une phrase |
| 4 | 8 s plus tard | Selon le caractère : il contourne, fait demi-tour, ou descend |

- **La contagion :** chaque voiture bloquée derrière perd 1 s de patience par klaxon entendu. 4 klaxons en même temps au maximum.
- **Les exceptions :** peur du joueur à 50 ou plus, arme visible, enterrement, accident avec blessé. On attend alors en silence, ou on fait demi-tour. Ce silence se remarque.
- **Une connaissance** donne un petit coup amical, puis demande ce qui se passe.
- Dès que la route se libère, tout s'arrête en 1 s. Un dernier coup rageur est permis au plus nerveux.
- Chaque voiture a **sa note et son rythme**, choisis avec son nombre personnel.
- **Le mariage :** pendant un cortège, les voitures klaxonnent toutes le même rythme. Si le joueur le reprend, on l'applaudit.

Si les PNJ ne savent pas encore conduire, teste avec des voitures arrêtées et leurs conducteurs.

## 4. Un passager vivant

Il utilise le corps, l'IK et les penchements de `VOITURE.md`. Ici, on lui donne une tête.

### Son confort

De 0 à 100. Il part de 70, ou de 50 s'il garde un mauvais souvenir de ta conduite.

| Événement | Confort |
| --- | --- |
| Freinage brusque, plus de 6 m/s² | -6 |
| Virage serré, plus de 6 m/s² | -4 |
| Choc de plus de 1,5 m/s | -20 |
| Frôler un piéton ou une voiture à moins de 0,5 m | -8 |
| Conduite calme | +2 par minute |
| Musique qu'il aime, conversation agréable | +2 par minute |

```
perte = valeur × (1.4 - 0.8 × courage)
```

Une personne peu courageuse (0,2) perd 7,4 points à un freinage brusque, une très courageuse (0,9) en perd 4,1.

### Ce qu'on voit

| Confort | Attitude |
| --- | --- |
| **70 et plus** : détendu | Coude à la fenêtre, il chantonne, montre des choses du doigt, raconte |
| **40 à 69** : attentif | Une main vers la poignée, il regarde la route : « doucement, quand même » |
| **15 à 39** : tendu | Une main sur la poignée, l'autre sur le tableau de bord. **Son pied droit freine dans le vide**. Il ne parle plus |
| **Moins de 15** : il veut descendre | Il le demande, puis descend au prochain arrêt et claque la portière |

### Les petites choses

- **Il anticipe.** S'il regarde la route, il se penche et s'accroche **avant** le virage. S'il regarde son téléphone, il est surpris, et râle.
- **Il s'endort** après 4 minutes calmes, la nuit ou s'il est fatigué. Sa tête glisse vers la vitre, grâce à l'IK, et une bosse le réveille.
- **Il touche à tout :** il change la station si elle ne lui plaît pas, ouvre sa vitre s'il fait chaud, baisse le pare-soleil.
- **Il montre :** une personne connue, un accident, un joli coin. Son bras vise le vrai endroit, et le joueur peut regarder.
- **Il réagit à ce que tu fais.** Après un délit, il se tait, panique, ou t'encourage, selon son caractère et sa relation avec toi.
- **Il s'en souvient.** Après un mauvais trajet, il met sa ceinture avant même que tu démarres. Après deux, il préfère marcher. Après un bon, il s'assoit devant sans demander.

Une réplique toutes les 20 à 60 s au maximum. Les bons silences comptent autant que les phrases. Un seul passager complet, à l'avant ; ceux de l'arrière gardent une version simple.

## 5. On te reconnaît

**Le cœur du fichier.** À force de passer dans une rue, tu n'es plus un inconnu.

### La familiarité

Une valeur de 0 à 100 entre le joueur et **chaque habitant composé à la main** : l'épicier, le serveur, le pêcheur, la voisine. Les passants de la foule n'en ont pas. Commence avec 12 personnes dans une seule rue.

| Ce qui se passe | Familiarité |
| --- | --- |
| Il te voit passer | +1, une fois par jour |
| Tu réponds à son salut | +2, une fois par jour |
| Tu lui parles ou tu lui achètes quelque chose | +3, une fois par jour |
| Tu lui rends service | +10 |
| Vous vivez un moment fort ensemble | +8 |
| Tu l'ignores trois fois de suite | -5 |
| Il ne t'a pas vu depuis 5 jours | -1 par jour |

Elle ne redescend jamais sous la moitié de son plus haut niveau : on ne redevient pas un inconnu.

### Les quatre niveaux

| Familiarité | Niveau | Quand tu passes |
| --- | --- | --- |
| 0 à 14 | **Inconnu** | Rien, ou un regard |
| 15 à 39 | **Une tête connue** | Un signe de tête |
| 40 à 69 | **Quelqu'un du quartier** | Il lève la main et dit ton prénom ou ton surnom |
| 70 et plus | **Un proche** | Il t'appelle de loin, traverse la rue, te retient deux minutes |

En passant tous les jours, en saluant et en achetant un café, on devient « quelqu'un du quartier » en **7 jours de jeu**.

### Connu ne veut pas dire aimé

La familiarité dit s'il te connaît. Le respect et la peur du quartier disent **comment** il te salue.

| | Peur sous 50 | Peur de 50 ou plus |
| --- | --- | --- |
| **Respect de 20 ou plus** | Grand salut, sourire, prénom | Salut rapide et poli, il se redresse |
| **Respect de -19 à 19** | Signe de la main, politesse | Salut les yeux baissés |
| **Respect de -20 ou moins** | Il te voit, et il détourne la tête | Il se tait quand tu passes et rentre dans sa boutique |

### À quelle distance

```
distance = 4 + 0.2 × familiarite      (en mètres)
```

Quelqu'un du quartier (40) te reconnaît à 12 m, un proche (100) à 24 m.

- **Ta voiture aussi se reconnaît.** Après t'y avoir vu 5 fois, il la repère 10 m plus loin. Avec une nouvelle voiture, il hésite, puis comprend et commente.
- La nuit, divise la distance par 2. Visage caché : il ne te reconnaît pas. Tenue très différente : il regarde deux fois, avec 1 s de retard.
- Vitre ouverte, il peut t'appeler et te parler. Vitre fermée, seulement un geste.

### Répondre

| Action | Clavier | Manette |
| --- | --- | --- |
| Saluer, à pied | G | Flèche gauche |
| Saluer, en voiture | G, ou deux coups de klaxon brefs | Deux coups de klaxon brefs |

- À pied : signe de tête, main levée ou main sur le cœur, selon la distance et la familiarité.
- En voiture : la main sort par la vitre ouverte. Vitre fermée, elle se lève derrière le pare-brise. Le geste attend la fin d'un virage serré.
- Le joueur a 4 s pour répondre. Rien ne s'affiche à l'écran.
- **L'ignorer a un effet.** Une fois, il hausse les épaules. Trois fois : « T'as pris la grosse tête ? ». Six fois, il ne salue plus, jusqu'à ce que le joueur salue le premier.

### Ce que ça change

- **Il remarque.** Une absence de plus de 5 jours (« t'étais passé où ? »), une blessure, une nouvelle voiture, une coupe de cheveux, un passager inconnu.
- **Il prévient.** « Quelqu'un te cherchait ce matin. » Seulement s'il est proche, et que le quartier te respecte.
- **Il te garde quelque chose :** une place, un journal, le dernier poisson.
- **L'autre côté de la médaille :** quelqu'un qui te connaît peut te **nommer**. Pour un témoin de familiarité 40 ou plus, 55 de certitude suffisent pour t'identifier, au lieu de 70. Il choisit ensuite de parler ou non, comme prévu dans le système des témoins.
- **Tes habitudes se savent.** Un rival peut demander à quelle heure tu passes. Un voisin qui ne t'aime pas lui répondra.

### Ne pas en faire trop

- Un seul salut par personne toutes les 10 minutes, et un toutes les 8 s dans une même rue.
- Aucun salut en combat, en poursuite, ou si le joueur sprinte.
- La même phrase ne revient pas avant 10 minutes, comme dans le gestionnaire de voix du guide PNJ.
- Les PNJ se saluent **aussi entre eux**. Le joueur n'est pas le centre du monde.

## 6. Animations nécessaires

Provisoires, à chercher ou à fabriquer comme dans `DEPLACEMENT.md`.

| Groupe | Animations | Nombre |
| --- | --- | --- |
| Saluer | Signe de tête, main levée, main sur le cœur, appeler de loin, détourner la tête | 5 |
| Musique | Hocher en rythme, danser sur place, se boucher les oreilles, faire signe de baisser | 4 |
| Vitre | Toquer, se pencher pour parler, vider un seau | 3 |
| Route bloquée | Geste d'agacement, tête par la vitre, descendre et râler | 3 |
| Passager | S'accrocher, freiner dans le vide, dormir, montrer du doigt, chantonner | 5 |
| **Total** | | **20** |

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `SourceVille` | MonoBehaviour | Un son du décor, ses heures, sa portée |
| `VitreEtVille` | MonoBehaviour | Présence de la ville dans l'habitacle |
| `EcouteMusique` | MonoBehaviour | Sur le PNJ : goûts et réaction |
| `LangageKlaxon` | MonoBehaviour | Comprend les coups du joueur |
| `PatienceRoute` | MonoBehaviour | Étapes, contagion, exceptions |
| `PassagerVivant` | MonoBehaviour | Confort, attitude, souvenirs |
| `Familiarite` | Service | Une valeur par habitant, sauvegardée |
| `Reconnaissance` | MonoBehaviour | Distance, salut, réponse du joueur |
| `ReglagesRue` | ScriptableObject | Tous les tableaux de ce fichier |

- `Familiarite` se range **à côté** de la fiche, jamais dans le ScriptableObject.
- Si la réputation, les témoins ou le journal n'existent pas encore, utilise un respect et une peur de 0, et note-le.

## Ordre de création

1. **La familiarité et les saluts à pied**, avec trois habitants.
2. Répondre, ignorer, et le lien avec le respect et la peur.
3. **La vitre et la ville.**
4. Les saluts en voiture, puis parler par la vitre.
5. **Le klaxon** : le langage, puis la route bloquée.
6. **La musique.**
7. **Le passager.**

Teste dans la scène `Essai` et ajoute les éléments au fur et à mesure des besoins. Le panneau de test affiche la familiarité, la distance de reconnaissance, la patience, la présence de la ville et le confort du passager. Des boutons font passer un jour ou changent une valeur.

## Tests

- [ ] Vitre qui s'ouvre : le son de la ville monte pendant toute l'ouverture, sans à-coup
- [ ] À 60 km/h, vitre ouverte : plus aucune voix de la rue
- [ ] Radio au cran 8, vitre ouverte : un PNJ réagit à 8 m, pas à 12 m
- [ ] Une personne qui déteste le genre joué ne danse jamais, et une autre danse en rythme
- [ ] Deux coups brefs sont compris comme un salut, un coup bref comme un avertissement, sans aucun retard du son
- [ ] Bloquer une rue : premier klaxon entre 3 et 12 s, et silence 1 s après s'être écarté
- [ ] Bloquer une rue avec une arme visible : aucun klaxon
- [ ] Dix voitures bloquées : jamais plus de 4 klaxons en même temps
- [ ] Freinage brusque : 7,4 points de confort perdus à 0,2 de courage, 4,1 à 0,9
- [ ] Un passager sur son téléphone ne se penche pas avant un virage
- [ ] Sept jours à passer, saluer et acheter : niveau « quelqu'un du quartier »
- [ ] Respect de -40 : l'épicier qui te connaît détourne la tête
- [ ] Cagoule : personne ne salue
- [ ] Six saluts ignorés : il ne salue plus. Le joueur salue, et il recommence
- [ ] Familiarité et souvenirs du passager identiques après un rechargement

## À ne pas faire maintenant

- La conduite complète des PNJ
- Une familiarité pour chaque passant de la foule
- Une page du téléphone qui liste les gens que tu connais

## À régler en jouant

Commence par la fréquence des saluts. Trop rares, on ne les remarque pas ; trop fréquents, la rue devient une haie d'honneur. Le bon signe : un jour, le joueur salue **le premier**, sans y penser.
