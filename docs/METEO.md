# Tunis Noir : la météo

Ce fichier décrit chaque temps qu'il fait, ce qu'on voit, ce qu'on entend, et surtout **ce que ça change** : la rue, la conduite, la police, l'argent, les quartiers. L'application Météo existe déjà dans `TELEPHONE.md`. Ici, on crée le vrai temps qu'elle affiche.

- Regarde d'abord ce qui existe déjà : `Meteo`, `HeureJeu`, le soleil, le ciel, le brouillard, les volumes URP. Complète, ne recrée pas.
- Le code doit pouvoir servir à toute la ville et à toutes les saisons.
- Ce fichier **remplace** les lignes « à ne pas faire maintenant » des autres documents sur la pluie, les flaques et les effets visuels de la météo.

## L'idée

**La météo n'est pas un décor, c'est un personnage.** Elle ferme des rues, vide des terrasses, couvre un coup de feu, noie une boutique, et donne au joueur une raison de changer de plan.

Quatre règles :

1. **Une cause, dix effets.** La pluie n'est calculée qu'une fois. La route, les gens, les sons et la police la lisent tous au même endroit.
2. **Elle s'annonce toujours.** Le ciel, le vent, les gens et le téléphone préviennent avant.
3. **Elle laisse des traces.** Une heure après l'orage, la rue le raconte encore.
4. **Le même orage ne fait pas les mêmes dégâts partout.** C'est là que se trouve la critique politique.

Comme dans les autres fichiers, `passage(a, b, x)` est un passage doux : 0 quand `x` vaut `a` ou moins, 1 quand il vaut `b` ou plus. Les secondes et les minutes sont réelles. Les heures et les jours suivent `HeureJeu` : 1 h de jeu dure 2 min 30.

## 1. Comment ça marche

### Des valeurs, pas des noms

`Meteo` donne à chaque instant un `EtatMeteo` :

| Valeur | Unité |
| --- | --- |
| Nuages | 0 à 100 % |
| Pluie | Millimètres par heure |
| Vent et direction | km/h, degrés |
| Poussière, brume | 0 à 1 |
| Température, humidité | °C, % |
| Orage | Vrai ou faux |

**Aucun système ne demande « est-ce qu'il pleut ? » par le nom du temps.** Il lit la valeur. Une averse qui faiblit agit donc naturellement moins, sans règle spéciale. Un temps nommé est une simple fiche `FicheMeteo` qui donne les valeurs à atteindre.

### Les onze temps

| Temps | Nuages | Pluie | Vent | Visibilité | Température | Lumière | Durée |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Grand soleil** | 5 % | 0 | 10 | 10 km | 0 | × 1 | La journée |
| **Nuageux** | 50 % | 0 | 15 | 8 km | -1° | × 0,85 | La journée |
| **Couvert** | 95 % | 0 | 20 | 5 km | -3° | × 0,55 | La journée |
| **Brume** | 40 % | 0 | 3 | 250 m | -2° | × 0,6 | 2 à 4 h, le matin |
| **Pluie fine** | 95 % | 2 | 20 | 3 km | -4° | × 0,5 | 2 à 8 h |
| **Pluie** | 100 % | 10 | 30 | 1,2 km | -6° | × 0,4 | 2 à 6 h |
| **Orage** | 100 % | 40 | 60 | 500 m | -9° | × 0,25 | 1 à 3 h |
| **Déluge** | 100 % | 80 | 45 | 250 m | -8° | × 0,2 | 1 à 2 h |
| **Vent fort** | 30 % | 0 | 70 | 8 km | -3° | × 0,95 | 4 à 12 h |
| **Vent de sable** (chéhili) | 40 % | 0 | 65 | 150 m | +7° | × 0,45, ocre | 2 à 5 h |
| **Canicule** | 0 % | 0 | 8 | 6 km | +9° | × 1,05 | 2 jours |

La lumière multiplie celle du soleil ou de la lune. La nuit reste donc plus sombre que le jour.

### La température

`tempMin` et `tempMax` viennent du tableau des saisons de `TELEPHONE.md`.

```
de 6 h à 15 h  : courbe = 0.5 - 0.5 × cos(180° × (heure - 6) / 9)
de 15 h à 6 h  : courbe = 0.5 + 0.5 × cos(180° × heuresDepuis15h / 15)
temperature    = tempMin + (tempMax - tempMin) × courbe + ecartDuTemps
```

En été, par grand soleil : 22° à 6 h, 27,5° à 10 h 30, 33° à 15 h. En canicule : **42°** à 15 h.

```
ressenti, à 26° ou plus  : temperature + 0.1 × (humidite - 40)
ressenti, à 14° ou moins : temperature - 0.1 × vent
```

33° avec 70 % d'humidité : 36° ressentis. 10° avec un vent de 40 km/h : 6°.

### Les saisons suivent l'histoire

**L'histoire décide de la saison**, avec `ChangerSaison(saison, raison)`. Elle dure aussi longtemps qu'il le faut : aucun compteur de jours ne la fait changer.

- Le passage se fait sur **deux jours de jeu**, avec des températures qui glissent de l'une à l'autre. Les jours déjà annoncés pour aujourd'hui et demain ne changent pas. Les suivants sont préparés à nouveau.
- Les gens le disent avant le ciel : on sort les couvertures, on range les parasols, un marchand change d'étal.
- **Aucune date à l'écran.** L'application Météo affiche : *Aujourd'hui, Demain, Après-demain, Dans 3 jours, Dans 4 jours*. Jamais « jeudi », jamais un mois. La règle complète est dans la partie 5 de `CLAUDE.md`.
- Une fois l'histoire terminée, les saisons se suivent tous les 10 jours de jeu. C'est un réglage.
- Tant qu'aucune histoire n'existe, la partie commence en été et le panneau de test permet de changer de saison.

### Le sac de la saison

Un tirage au hasard pourrait donner trente jours sans un seul orage. Chaque saison a donc un **sac de 10 journées**, mélangé puis vidé, comme les morceaux de `RADIO.md`. Quand il est vide et que la saison continue, on le remplit et on le mélange autrement :

| Saison | Contenu du sac | Journée surprise |
| --- | --- | --- |
| **Hiver** | Soleil 2, nuageux 1, couvert 1, brume 1, pluie fine 1, pluie 2, vent fort 1 | Orage 60 %, déluge 25 %, vent fort 15 % |
| **Printemps** | Soleil 4, nuageux 2, pluie fine 1, pluie 1, vent fort 1 | Orage 40 %, vent de sable 40 %, brume 20 % |
| **Été** | Soleil 5, nuageux 1, canicule 2 (à la suite), vent de sable 1 | Orage 50 %, vent fort 30 %, brume 20 % |
| **Automne** | Soleil 3, nuageux 2, couvert 1, pluie fine 1, pluie 1, orage 1 | Déluge 50 %, vent de sable 25 %, vent fort 25 % |

- **Temps spectaculaires :** orage, déluge et vent de sable. Jamais deux jours de suite, sauf juste après une canicule : la chaleur finit souvent par éclater.
- Un temps qui ne dure pas toute la journée arrive à une heure choisie : brume entre 5 h et 7 h, orage entre 13 h et 21 h, vent de sable entre 11 h et 16 h, les autres à toute heure. Le reste de la journée est nuageux, ou couvert avant et après la pluie.
- La première journée d'une nouvelle partie est ensoleillée.
- Prépare toujours 6 jours d'avance, pour que l'application ait de vraies prévisions à montrer. Ses erreurs restent celles de `TELEPHONE.md` : la prévision se trompe, jamais le ciel.

### Changer de temps

- Un changement dure **60 s au minimum**, 90 s pour un orage, 120 s pour un vent de sable. Rien ne saute d'un coup.
- Ordre normal : les nuages, puis le vent, puis la lumière, puis la pluie.
- **Missions :** `VerrouillerMeteo(fiche, raison)` amène un temps précis en 60 s, puis `LibererMeteo()` rend la main au calendrier.
- **Metteur en scène :** il ne décide pas du temps. Ses cartes « climat » se déclenchent quand le vrai temps arrive. Un temps spectaculaire compte comme le gros événement du jour.
- **Réveil :** quand le joueur attend, le ciel défile, et le sol, les inondations et les dépôts avancent de la durée réelle équivalente (10 h de jeu = 25 min).

## 2. Chaque temps, en détail

### Grand soleil

- **On voit :** ombres nettes, façades blanches, linge qui sèche.
- **La rue :** la base de tout. Les horaires du guide PNJ s'appliquent tels quels. En été, de 13 h à 17 h, les gens cherchent **le côté à l'ombre** du trottoir.
- **Voiture :** éblouissement le matin et le soir, voir `VIE_DE_LA_VOITURE.md`.

### Nuageux et couvert

- **On voit :** des ombres de nuages qui glissent sur la rue quand c'est nuageux. Aucune ombre nette quand c'est couvert.
- **La rue :** normale. Couvert, une personne sur cinq lève les yeux vers le ciel, et certains commerçants avancent leur bâche.
- **À quoi ça sert :** ce sont les respirations. Sans elles, l'orage n'impressionne personne.

### Brume

- **Annonce :** une nuit claire, sans vent.
- **On voit :** une nappe plus épaisse près du sol et de l'eau. Les lampadaires font des boules de lumière. Le TGM sort du blanc au dernier moment.
- **On entend :** des sons feutrés, une corne de bateau au loin.
- **La rue :** calme. Pêcheurs, premiers cafés. Les voitures roulent phares allumés.
- **Occasion :** le meilleur temps pour suivre quelqu'un, ou pour semer quelqu'un.
- **Fin :** elle se déchire vers 9 ou 10 h, d'abord en hauteur.

### Pluie fine

- **On voit :** le sol qui fonce par taches, puis brille. Peu de gouttes visibles.
- **La rue :** on presse le pas, on relève un col. Personne ne court.
- **Voiture :** essuie-glaces lents. La route est **plus glissante au tout début** après une longue sécheresse, voir partie 4.

### Pluie

- **On voit :** gouttières qui coulent, flaques, reflets des enseignes, vapeur des bouches.
- **On entend :** la tôle, les bâches, les parasols, les pneus sur l'eau. Chaque surface a son bruit.
- **La rue :** les gens courent s'abriter, les terrasses se vident en 30 s, les étals se couvrent. Des **vendeurs de parapluies** apparaissent aux carrefours, on ne sait jamais d'où.
- **Occasion :** les traces de sang s'effacent, les bruits sont couverts, un capuchon n'étonne plus personne.

### Orage

- **Annonce :** 3 h avant sur le téléphone. Puis un ciel violet, un coup de vent froid, les hirondelles basses, et le premier grondement 60 s avant la pluie.
- **On voit :** des éclairs qui découpent la rue une fraction de seconde. **Le joueur peut apercevoir quelqu'un dans une ruelle, puis plus rien.**
- **On entend :** le tonnerre arrive après l'éclair : `retard = distance / 340`. À 1 km : 2,9 s.
- **La rue :** presque vide. Les gens se serrent sous les porches et se parlent.
- **Grêle :** une fois sur quatre, pendant 40 s. Les gens protègent leur pare-brise avec un carton ou une couverture. Les voitures dehors gardent de minuscules bosses.
- **Coupure de courant :** 35 % de chances par orage, dans un seul quartier, pendant 3 à 8 min. Enseignes, feux, caméras et rideaux électriques s'arrêtent.

### Déluge

- **Annonce :** une alerte sur tous les téléphones en même temps, dans toute la rue.
- **On voit :** un mur d'eau. Les caniveaux débordent, puis la rue devient une rivière brune, avec des cageots, une chaise, une roue de secours.
- **La rue :** personne, sauf ceux qui aident. On monte les marchandises sur des tables, on pousse des voitures, on met des sacs devant les portes.
- **Voiture :** aquaplaning, passages noyés, moteurs coupés. Voir parties 4 et 5.
- **Après :** de la boue, des matelas sur les trottoirs, des photos de famille qui sèchent sur un fil.

### Vent fort

- **On voit :** linge, palmiers, auvents, enseignes qui battent, sacs plastique en l'air, mer blanche.
- **On entend :** des volets qui claquent, un sifflement dans les ruelles, des poubelles qui roulent.
- **La rue :** les terrasses rangent les parasols. Quelqu'un court après son chapeau. Les cigarettes ne s'allument plus.
- **Dégâts :** une ou deux branches ou enseignes tombées par quartier, dans des endroits prévus. Un grincement prévient 3 s avant.

### Vent de sable, le chéhili

Un vent chaud et sec du Sahara. L'air devient orange, puis épais.

- **Annonce :** la chaleur monte d'un coup, l'horizon jaunit au sud, les chiens se taisent, les commerçants baissent le rideau **avant** que ça arrive.
- **On voit :** un mur ocre qui avance rue par rue, un soleil pâle qu'on peut regarder en face, des phares en plein jour, des rubans de sable au ras du sol.
- **On entend :** un souffle continu, des grains sur les vitres, presque aucune voix.
- **La rue :** un habitant sur dix. Ceux qui restent marchent de profil, un tissu sur le visage, les yeux plissés.
- **À pied :** le joueur se protège avec le bras face au vent, tousse parfois, et devient sale.
- **Occasion :** **tout le monde a le visage couvert.** Une cagoule n'attire plus l'attention, et les témoins ne reconnaissent plus personne.
- **Après :** une pellicule de sable sur les voitures et les étals. Pendant une journée, on balaie partout. Les enfants écrivent sur les pare-brise.

### Canicule

- **Annonce :** la veille au soir, il fait encore chaud à minuit.
- **On voit :** une lumière blanche, l'air qui tremble, des chats sous les voitures, des rideaux à demi baissés.
- **On entend :** des cigales, des climatiseurs qui gouttent, et presque personne.
- **La rue :** vide de 11 h à 17 h, **pleine de 20 h à 2 h**. On sort les chaises et les matelas sur les toits, les enfants jouent tard, la plage déborde.
- **Les gens :** plus nerveux. Tempérament + 0,15 de 11 h à 17 h, donc plus de klaxons et de disputes.
- **Pannes :** trop de climatiseurs. 25 % de chances de coupure de courant entre 14 h et 18 h. L'eau manque dans les quartiers mal entretenus.
- **Occasion :** à 14 h, il n'y a aucun témoin. Mais une silhouette seule dans une rue vide se remarque de loin.

## 3. La rue

### Combien de monde

| Temps | Piétons | Voitures |
| --- | --- | --- |
| Soleil, nuageux | × 1 | × 1 |
| Couvert | × 0,95 | × 1 |
| Brume | × 0,8 | × 0,9 |
| Pluie fine | × 0,75 | × 1,05 |
| Pluie | × 0,4 | × 1,1 |
| Orage | × 0,15 | × 0,6 |
| Déluge | × 0,05 | × 0,25 |
| Vent fort | × 0,7 | × 0,95 |
| Vent de sable | × 0,1 | × 0,4 |
| Canicule, 11 h à 17 h | × 0,25 | × 0,7 |
| Canicule, 20 h à 2 h | × 1,3 | × 1 |

Pendant un changement, ces valeurs se mélangent comme le reste. Elles multiplient les horaires du guide PNJ.

**Qui reste ?** Rien au hasard. Chaque habitant a un rang fixe entre 0 et 1, tiré de son nombre personnel :

```
il sort si : rang < frequentation + metier + situation
```

| Situation | Valeur |
| --- | --- |
| Métier obligé : livreur, taxi, policier, secours | + 0,4 |
| Pêcheur, docker, maçon | + 0,15 |
| Plus de 65 ans, par canicule, orage ou vent de sable | - 0,2 |
| Avec un enfant, par temps spectaculaire | - 0,3 |

C'est donc toujours le même voisin têtu qu'on croise sous l'orage. Le joueur finira par le remarquer.

### Personne ne disparaît

Quand le temps se gâte, chaque PNJ choisit une sortie logique, dans cet ordre :

1. **S'abriter** à moins de 25 m : porche, auvent, arrêt, café, arcade.
2. **Rentrer**, par une vraie porte ou une bouche de rue hors de vue.
3. **Courir** jusqu'à sa voiture.
4. **Continuer**, s'il est têtu, obligé ou déjà trempé.

Pose des points d'activité `Abri` de 2 à 6 places. S'ils sont pleins, les suivants discutent ou courent plus loin. La foule baisse surtout parce que personne ne la remplace.

**L'abri est une scène.** Des inconnus se retrouvent à quatre sous un porche. Ils parlent plus facilement : sociabilité + 0,2, et la familiarité gagnée avec le joueur est doublée. Un témoin, un rival ou un policier peut se trouver sous le même porche.

### Les habitants de la rue de La Goulette

| PNJ | Pluie, orage | Vent de sable | Canicule |
| --- | --- | --- | --- |
| Vieux monsieur | Rentre sa chaise d'un mètre, pas plus | « J'en ai vu des pires », puis rentre | Déplace sa chaise avec l'ombre, toute la journée |
| Son ami | Compte les secondes avant le tonnerre | Couvre les cartes de la main | S'endort pendant la partie |
| Serveur | Sauve les nappes, puis les clients | Retourne les verres | Arrose le trottoir |
| Vendeur de poisson | Se réjouit : il a de la glace gratuite, dit-il | Bâche tout et part le premier | Vend tout avant 10 h, brade à 11 h |
| Cliente | Négocie quand même, sous l'auvent | N'est pas là | Vient à l'aube |
| Jeune en scooter | Roule avec un sac plastique sur la tête | Lunettes de plongée | Verse de l'eau sur son casque |
| Deux adolescents | Courent exprès sous la pluie | Filment | Vivent la nuit |
| Mère de famille | Rappelle tout le monde à l'intérieur | Mouille les rideaux | Donne de l'eau aux passants |
| Pêcheur | Regarde la mer et annonce la fin, sans se tromper | Rentre les filets la veille | Sort en mer à 3 h du matin |

**Le pêcheur est meilleur que l'application** : son annonce est toujours juste. Le joueur attentif apprendra à l'écouter.

### Ce qu'ils voient et entendent

Ces valeurs multiplient les distances du système 2 du guide PNJ. La gêne remplace la ligne « pluie 10 ».

| Temps | Voir | Entendre | Gêne sur la certitude |
| --- | --- | --- | --- |
| Pluie fine | × 0,9 | × 0,95 | 5 |
| Pluie | × 0,75 | × 0,8 | 10 |
| Orage | × 0,5 | × 0,5 | 20 |
| Déluge | × 0,35 | × 0,4 | 30 |
| Brume | × 0,5 | × 0,9 | 20 |
| Vent fort | × 1 | × 0,7 | 0 |
| Vent de sable | × 0,35 | × 0,5 | 40 |

- **Le tonnerre couvre un tir.** Pendant 1,5 s après un tonnerre proche, à moins de 3 km, le bruit porte encore × 0,3. Un pistolet s'entend à 150 m par beau temps, 75 m sous l'orage et **23 m pendant le tonnerre**. Le joueur voit l'éclair d'abord : il peut donc compter et tirer au bon moment.
- **Visage couvert :** dans le vent de sable, la cagoule n'ajoute plus 15 à l'alarme. Capuche et parapluie sont normaux sous la pluie.
- **La police cherche moins bien** avec les mêmes chiffres. Sous un orage, un déluge ou un vent de sable, son cercle de recherche grandit de 30 m toutes les 30 s, au lieu de 50, et elle arrive 40 % plus tard.
- **Mais les traces changent :** des pas mouillés ou boueux restent visibles 60 s sur un sol sec et couvert. On peut suivre quelqu'un jusque dans une cage d'escalier.

## 4. La route

### La seule porte vers la conduite

`EffetsMeteoConduite` est le **seul** script autorisé à agir sur la conduite. Il donne trois valeurs, roue par roue ou pour la voiture :

| Valeur | Par temps sec |
| --- | --- |
| `adherence`, multiplie l'adhérence de chaque roue | 1 |
| `resistanceEau`, ralentit la voiture | 0 |
| `pousseeVent`, pousse sur le côté | 0 |

1. Trouve l'endroit où la conduite calcule l'adhérence d'une roue. Ajoute **une seule multiplication**, et rien d'autre.
2. Avec des `WheelCollider`, garde les valeurs d'origine en mémoire et pars toujours d'elles. Ne multiplie jamais une valeur déjà multipliée.
3. **Par temps sec, la conduite doit rester exactement la même qu'avant.**
4. Les PNJ utilisent les mêmes valeurs.

### L'adhérence

`humiditeSol` va de 0 à 1. Sous une pluie de 10 mm/h, elle passe de 0 à 1 en 60 s, plus vite s'il pleut plus fort. Elle redescend en 4 min au soleil, 10 min sinon.

| Sol | Adhérence | Distance de freinage |
| --- | --- | --- |
| Sec | 1 | × 1 |
| Humide (0,5) | 0,85 | × 1,18 |
| Mouillé (1) | 0,7 | × 1,43 |
| Sable déposé | 0,75 | × 1,33 |
| **Première pluie** après 5 jours secs, pendant 2 min | 0,6 | × 1,67 |
| Grêle au sol | 0,5 | × 2 |
| Aquaplaning complet | 0,15 | × 6,7 |

```
adherenceMouillee = 1 - 0.3 × humiditeSol
```

Garde **la plus petite** valeur du tableau, ne les multiplie pas entre elles.

La première pluie fait remonter l'huile et la poussière. Une réplique de chauffeur de taxi l'explique une fois, jamais un message.

### Les flaques

**Une flaque visible est une vraie flaque.** L'image et la conduite lisent la même `CarteFlaques`.

1. Un outil d'éditeur mesure les creux de la route avec des rayons, tous les 50 cm, et enregistre leur profondeur. C'est une mesure, pas une texture dessinée.
2. La pluie remplit ces creux. Les plus profonds se vident en dernier, trois fois plus lentement que la route ne sèche.
3. Le shader affiche l'eau là où la carte en contient. Chaque roue lit la profondeur sous elle.

| Pluie | Eau sur toute la route | Dans les flaques |
| --- | --- | --- |
| Pluie fine | 0 mm | 0 à 5 mm |
| Pluie | 1 mm | 5 à 15 mm |
| Orage | 3 mm | 10 à 40 mm |
| Déluge | 5 mm | 20 mm et plus |

### L'aquaplaning

À partir de 3 mm d'eau, le pneu peut flotter :

```
seuil     = 95 - 5 × (profondeur - 3)      (km/h, entre 55 et 95)
flottement = passage(seuil, seuil + 15, vitesse)
adherence = adherence + (0.15 - adherence) × flottement
```

| Profondeur | Commence à | Complet à |
| --- | --- | --- |
| 3 mm | 95 km/h | 110 km/h |
| 5 mm | 85 km/h | 100 km/h |
| 8 mm | 70 km/h | 85 km/h |
| 11 mm et plus | 55 km/h | 70 km/h |

**Le calcul se fait par roue.** Deux roues dans une flaque et deux sur la route : la voiture tire du côté de l'eau. C'est la situation la plus fréquente, et la plus réaliste.

**Ce que le joueur sent, dans l'ordre**

1. L'avertissement : la flaque reflète le ciel ou les enseignes, on la voit à 40 m au moins, même de nuit avec les phares.
2. Le bruit des pneus **s'arrête**. Le silence prévient mieux qu'un crissement.
3. Le volant devient léger, le moteur monte dans les tours.
4. La voiture continue tout droit, quoi qu'il fasse.
5. En levant le pied, l'adhérence revient avec une petite secousse.

- Freiner fort ou braquer pendant le flottement laisse les roues tournées. Quand l'adhérence revient, la voiture part de ce côté. Lever le pied est donc la bonne réponse, sans que le jeu ait à le dire.
- Le conducteur se crispe, un passager perd 6 de confort.

### Le reste de la voiture

- **Pneus sur l'eau :** un chuintement remplace le crissement. Ni fumée ni trace noire. `glissement` atteint 1 plus tôt : le murmure prévient donc plus tôt.
- **Gerbes d'eau :** à partir de 30 km/h, hauteur selon la vitesse et la profondeur. **Elles mouillent les passants** : insulte, geste, ou poing levé selon le tempérament. -2 de respect, une fois par personne et par jour.
- **Projections :** suivre une voiture de près sous la pluie bouche le pare-brise.
- **Essuie-glaces :** utilise ceux qui existent déjà dans le jeu, avec le geste de `VOITURE.md`.
  - Trois vitesses, selon la pluie : lente jusqu'à 5 mm/h, moyenne jusqu'à 30, rapide au-delà.
  - Le conducteur les met tout seul après 3 s de pluie et les coupe 5 s après la fin. Le joueur peut changer à tout moment avec **la touche qui existe déjà dans le jeu** : trouve-la, garde-la et n'en ajoute pas d'autre. Chaque appui passe à la vitesse suivante (arrêt, lente, moyenne, rapide). Son choix est gardé jusqu'à la fin de la pluie.
  - Ils chassent les gouttes et la boue, seulement dans **leur arc**. Sur une vitre sèche et sableuse, ils grincent et étalent la saleté.
  - Sans eux, l'image derrière le pare-brise se brouille. Les PNJ les utilisent aussi.
  - **Ils n'enlèvent pas la buée :** elle est à l'intérieur, voir partie 6.
- **Phares :** les PNJ les allument sous 0,6 de lumière.
- **Rafales de côté**, à partir de 50 km/h de vent :

```
pousseeVent = 0.4 × (vent / 70)² × passage(60, 120, vitesse) × sin(angle)      (m/s²)
```

Le volant corrige avec de petits mouvements. Entre deux immeubles, la poussée s'arrête, puis revient.

- **PNJ au volant :** vitesse × 0,85 sous la pluie, × 0,65 sous l'orage, × 0,5 dans le sable, distances de sécurité × 1,5. Un conducteur sur dix, au tempérament de plus de 0,8, ne ralentit pas. **C'est lui qui provoque les accidents.** Un accrochage au maximum par temps spectaculaire et par quartier.

## 5. Les inondations

### Pourquoi ici, et pas là-bas

Chaque quartier a une valeur `drainage`, de 0 à 100 : l'état réel de ses égouts et de ses canalisations.

```
montee   = pluie / 80 × 20 × (1 - drainage / 100)      (cm par minute, à partir de 30 mm/h)
descente = 2 + drainage / 10                           (cm par minute, sous 30 mm/h)
```

| Même déluge de 5 min | Drainage 25 | Drainage 80 |
| --- | --- | --- |
| Hauteur d'eau | **75 cm** | **20 cm** |
| Temps pour s'évacuer | 17 min, soit presque 7 h de jeu | 2 min |

80 cm au maximum. Valeurs de départ : 25 pour un quartier populaire, 45 pour le centre, 80 pour un quartier riche. Ce sont des réglages de fiction, pas des mesures de vrais quartiers.

- L'eau monte dans des `ZoneInondable` posées aux points bas : passage sous un pont, fond de rue, cour, parking. Elles réutilisent `ZoneEau`, avec un niveau variable et un léger courant.
- **Deux à quatre points noirs par quartier.** Les habitants les connaissent et les évitent. Le joueur doit l'apprendre.

### Les bouches d'égout

- Chaque quartier a 5 bouches. Une bouche bouchée retire 8 au drainage.
- Elles se bouchent avec les déchets, les chantiers et le sable. Un vent de sable suivi d'un orage est donc la pire combinaison.
- Le joueur peut en déboucher une à la main, en 5 s. Des voisins viennent aider si le quartier le respecte. +5 de respect, +2 d'entraide.
- Sous plus de 30 cm d'eau, une bouche sans plaque est dangereuse : un tourbillon et une chaise plantée dedans par un voisin la signalent.

### La voiture dans l'eau

| Profondeur | Effet |
| --- | --- |
| Moins de 10 cm | Grandes gerbes, `resistanceEau` faible |
| 10 à 25 cm | Ralentit nettement, vagues contre les vitrines. Les riverains hurlent |
| 25 à 40 cm | Le moteur hésite, 15 km/h au maximum |
| Plus de 40 cm, pendant 5 s | **Le moteur se coupe.** Il redémarre 60 s après être sorti de l'eau |

- La voiture ne flotte pas et ne coule pas.
- Un PNJ refuse d'entrer dans plus de 20 cm : il s'arrête, regarde, fait demi-tour, ou attend que quelqu'un d'autre essaie.
- Des voisins poussent une voiture calée. Le joueur peut pousser, ou être poussé.

### À pied dans l'eau

`DEPLACEMENT.md` s'applique déjà : à 50 cm, la vitesse est de × 0,75, et le sprint devient impossible au-delà. Les gens relèvent leur pantalon, tiennent leurs chaussures à la main, portent un ancien sur leur dos.

**Personne ne se noie dans une rue**, ni PNJ ni mineur. Le joueur suit les règles normales de la nage.

## 6. Le corps

### Mouillé

```
Mouille augmente de pluie / 10 par minute      (hors d'un abri)
```

Trempé en 60 s sous la pluie, en 15 s sous l'orage. Il sèche en 2 min à l'abri, 1 min en plein soleil.

- Vêtements plus sombres, cheveux plaqués, gouttes. L'eau enlève le sang et la poussière, mais la boue éclabousse le bas du pantalon.
- Un café ou une boutique remarque quelqu'un de trempé : il goutte partout. Ça amuse ou ça agace.
- **Bord mouillé :** se suspendre et se hisser coûte 1,5 fois plus de souffle. Les doigts glissent un peu à la prise.
- **Sprint sur carrelage mouillé :** un virage de plus de 90° peut faire trébucher, une fois toutes les 60 s au maximum, avec un petit dérapage d'avertissement.

### Chaleur

Au-dessus de 35° et en plein soleil, utilise le multiplicateur de souffle prévu dans `DEPLACEMENT.md` :

- dépenses × 1,25, récupération × 0,8 ;
- à l'ombre, au vent, mouillé ou après avoir bu : retour à la normale ;
- front essuyé, col ouvert, démarche plus lente à l'arrêt ;
- **aucun dégât et aucune jauge.** La chaleur fatigue, elle ne tue pas le joueur.

### Sable

- Propreté : -10 par minute dehors.
- Marcher face au vent : vitesse × 0,85, buste penché, bras devant le visage. Dos au vent : normal.
- **Armes :** risque d'enrayage × 5. Pour le Glock, 0,6 % par tir au lieu de 0,12 %.

### La buée

**Sur les vitres de la voiture**

`buee` va de 0 à 1. Elle monte quand il fait moins de 15° dehors et que les vitres sont fermées :

```
montee = 0.10 × nombre de personnes + 0.25 × Mouille du conducteur      (par minute)
```

Seul et sec : 10 min pour tout couvrir. Seul et trempé : un peu moins de 3 min.

- Elle part des bords et des coins, puis avance vers le centre.
- À 0,5, en ligne droite ou à l'arrêt, le conducteur **essuie le pare-brise de la main**, en 0,8 s, puis met la ventilation : -0,5 par minute. Une vitre à moitié ouverte : -1 par minute. Aucune touche à ajouter.
- La trace de la main reste visible et se rembue en 45 s. Un passager dessine du bout du doigt sur sa vitre. Le dessin réapparaît à la buée suivante.
- **Elle cache qui est dedans :** au-dessus de 0,5, la gêne sur la certitude d'un témoin est de 20. Une voiture garée, vitres embuées, montre aussi que quelqu'un attend à l'intérieur.
- La route reste toujours lisible pour le joueur.

**Devant la bouche**

```
vapeur = 1 - passage(4, 12, temperature)      (0 à 12° et plus, 1 à 4° et moins)
```

- Un petit nuage à chaque expiration, au rythme du vrai `Souffle` : lent au repos, rapide après un sprint, coupé pendant une phrase.
- Le joueur et les PNJ à moins de 15 m en ont un. Le vent l'emporte.
- **Se cacher par grand froid :** derrière un couvert, un garde à moins de 6 m peut voir la vapeur si une lumière l'éclaire. Rester accroupi et immobile 3 s la rend presque invisible.
- Sous la neige, on la voit partout.

**Ailleurs :** les vitres d'un café plein sont embuées l'hiver. On ne devine que des silhouettes.

### Feu, traces et objets

| Élément | Pluie | Orage, déluge | Vent fort, sable |
| --- | --- | --- | --- |
| Feu et molotov | Durée × 0,5 | × 0,2 | × 1,3, le feu penche avec le vent |
| Sang et traces de pneus | Effacés en 60 s | En 20 s | Couverts par le sable en 2 min |
| Papiers, affiches | Collés au sol | Emportés | S'envolent |
| Scooters garés | – | – | Un ou deux tombent |

## 7. Les conséquences

### Le lendemain, on en parle

Chaque temps spectaculaire écrit dans `JournalMonde`, puis laisse des suites :

| Après | Pendant | Ce qui change |
| --- | --- | --- |
| Orage, déluge | 1 à 3 jours | Boue, meubles dehors, rideaux tordus. Un commerce inondé de plus de 25 cm perd son stock et ferme 1 jour |
| Vent de sable | 1 jour | Sable partout, on balaie, on lave les voitures. Le laveur fait sa meilleure journée |
| Vent fort | 1 jour | Mer agitée, pêcheurs à quai, poisson × 1,5 |
| Canicule | Pendant, et le soir | Eau × 1,5, glace introuvable, coupures, disputes |
| Pluie après 5 jours secs | 1 h | Tout le monde sort sur les balcons. Un moment calme et heureux |

- **Forces du quartier :** commerce inondé, argent local -3. Voisins qui s'aident, entraide +5. Coupure de plus de 5 min, entraide +2, tout le monde se retrouve dehors.
- **Les gens datent leur vie avec :** « c'était la nuit de l'inondation ». Garde les 5 temps les plus marquants de la partie, avec leur nom, jamais avec une date.
- **Avant et après :** une photo de la rue inondée se compare plus tard, avec la galerie de `TELEPHONE.md`.

### La mer

```
houle = passage(15, 70, vent moyen des 6 dernières heures)
```

Au-dessus de 0,3, les baigneurs sortent. Au-dessus de 0,5, les pêcheurs restent à quai. Donne seulement cette valeur : la mer visible viendra avec la ville.

### Le téléphone et les services

- Réseau : -1 barre sous l'orage, le déluge et le vent de sable.
- Taxi : attente × 1,5 sous la pluie, × 2 sous l'orage. Aucun pendant un déluge ou un vent de sable : le chauffeur appelle pour s'excuser, ou ne s'excuse pas.
- Livraison : délai × 1,5 sous la pluie. Sous l'orage, le livreur arrive trempé et attend clairement un pourboire.
- Alertes : celles de `TELEPHONE.md`, 3 h de jeu avant.

### Quand la météo parle de politique

Tout passe par ce qu'on voit. Aucune vraie institution n'est nommée.

- **Le budget :** les canalisations du quartier populaire ont été payées, sur le papier. Un panneau de chantier annonce la fin des travaux depuis trois ans. Il flotte pendant l'inondation.
- **Les trottoirs repeints :** une visite officielle est prévue. On débouche les bouches d'une seule rue, celle du cortège.
- **Le responsable en bottes neuves :** il vient se faire filmer dans la boue, 20 min, puis repart. Les habitants regardent ses bottes.
- **La coupure choisie :** pendant la canicule, le courant saute toujours du même côté de l'avenue.
- **L'après :** un promoteur achète les boutiques inondées, à bas prix. Pression immobilière +5.

`drainage` peut monter de 20 si le joueur aide à dénoncer, réparer ou forcer les travaux. **L'orage suivant montre le résultat**, sans aucun texte. Laisse seulement la fonction `ChangerDrainage(quartier, valeur, raison)` : les missions viendront plus tard.

## 8. La nuit de neige

Un événement **unique dans toute la partie**, lancé par l'histoire avec `LancerNeige(raison)`, en hiver. Il ne fait partie d'aucun sac et ne peut pas revenir.

**L'idée :** pendant une nuit, la ville oublie ses problèmes. C'est le seul temps qui ne menace personne.

| Valeur | Réglage |
| --- | --- |
| Moment | De 21 h à 8 h, soit 27 min réelles |
| Température | -1° au plus froid |
| Vent, visibilité | 5 km/h, 600 m |
| Lumière | Nuit plus claire : × 1,4, bleutée, avec des halos orange sous les lampadaires |
| Neige au sol | 0 à 4 cm en 10 min, puis elle tient jusqu'au matin |
| Fonte | De 8 h à 12 h, d'abord sur les routes, en dernier sur les toits et à l'ombre |

**Le déroulé**

1. **Avant.** L'application annonce une pluie fine. Le pêcheur, lui, regarde le ciel et dit pour la première fois : « ce soir, je ne sais pas ».
2. **Les premiers flocons.** Le son de la ville baisse. Quelqu'un s'arrête au milieu de la rue, la main ouverte. Une fenêtre s'allume, puis dix.
3. **Tout le monde descend**, en pyjama, en manteau, en claquettes. On réveille les enfants et les anciens. Les téléphones se lèvent.
4. **Le milieu de la nuit.** Boules de neige, bonhomme sur un capot, thé offert à n'importe qui. Des gens fâchés depuis des mois se parlent.
5. **Le matin.** Un silence blanc, puis des gouttes partout. À midi, il ne reste qu'un tas sale au coin d'une rue, et un enfant qui le garde.

**Ce que ça change**

- **Une trêve.** Le metteur en scène reste en phase de repos. Aucun rival n'attaque. Si le joueur en croise un, ils se regardent et passent leur chemin. Si le joueur tire, la trêve se termine, et **la rue ne le lui pardonnera jamais** : effet sur le respect × 2.
- **Piétons :** × 1,3, même à 3 h du matin. **Voitures :** × 0,3, à 20 km/h au maximum.
- **Route :** adhérence de 0,35, donc distance de freinage × 2,9. Presque personne ici n'a déjà conduit sur la neige.
- **Son :** les bruits portent × 0,6. Les pas craquent.
- **Empreintes :** elles restent toute la nuit, celles du joueur aussi. 500 au maximum autour de lui, les plus anciennes s'effacent d'abord.
- **Le quartier :** entraide +10. On fait entrer ceux qui dorment dehors. Le réseau sature : -2 barres.
- **Après :** « la nuit de la neige » devient le premier souvenir cité par les habitants. Une photo prise cette nuit-là reste sur le mur du café.

| Habitant de La Goulette | Cette nuit-là |
| --- | --- |
| Vieux monsieur | Dit qu'il a déjà vu ça, et raconte. Personne ne le croit, mais tout le monde écoute |
| Son ami | Lui lance une boule de neige |
| Serveur | Rouvre le café à minuit |
| Vendeur de poisson | Remplit ses caisses de neige, très sérieusement |
| Jeune en scooter | Tombe trois fois en dix mètres, sans se faire mal |
| Mère de famille | Joue plus longtemps que ses enfants |
| Pêcheur | Regarde la neige disparaître dans la mer |

- Si le joueur attend avec Réveil, l'attente **s'arrête aux premiers flocons**.
- L'événement ne commence pas pendant une mission ou un combat : il attend.
- La neige utilise `Precipitations`, `CarteAbri` et `SolMouille`, avec une valeur `neigeAuSol` lue par les shaders. Pas de système à part.

## 9. Le parapluie

### L'avoir et l'ouvrir

- Les vendeurs des carrefours en proposent dès qu'il pleut, à 8 dinars (provisoire). Un seul à la fois. Trois couleurs, dont une voyante.
- **Ouvrir ou fermer :** `P` au clavier, flèche gauche à la manette, à pied seulement. 0,5 s. Le contact vient d'abord : la main pousse, puis la toile s'ouvre.
- Il se ferme tout seul en entrant quelque part, en voiture, en grimpant, en nageant ou en sprintant. Il se rouvre seulement si le joueur le demande.

### Le tenir

| Situation | Mains |
| --- | --- |
| Normal | Main droite, incliné vers la pluie et le vent |
| Téléphone sorti | Parapluie à droite, téléphone à gauche |
| Arme de poing ou mêlée à une main | Il passe à gauche. Bloom × 1,15, comme avec la lampe |
| Téléphone ou lampe en main, **et** arme à une main | Il n'a plus de main libre : il lâche le parapluie |
| Arme à deux mains, bagarre | Il le lâche. Il peut le ramasser |
| Ruelle de moins de 1 m, foule | Il le lève et l'incline |

Marche, trot et portes restent possibles. L'IK garde la main fixe et la toile suit avec un léger retard.

### Ce qu'il change

- **Au sec :** `Mouille` monte 6 fois moins vite. Le bas du pantalon reste mouillé.
- **Visage caché** pour ceux qui regardent d'en haut (balcon, toit, caméra) ou du côté où il penche : gêne de 40. De face, à hauteur d'homme, il ne cache rien.
- **Par temps sec,** il attire l'œil au lieu de cacher : on se demande ce qu'il fait là.
- **Le vent le casse.** Au-dessus de 50 km/h, il se retourne au bout de 5 s. Au troisième retournement, il est cassé. Sous un orage, il ne dure donc pas.
- **Le partager :** approcher d'une connaissance sous la pluie l'abrite aussi. Familiarité +3, une fois par jour. Ils marchent au même pas et peuvent parler.
- **Fermé, il peut frapper** comme un objet du décor, puis il se tord.
- **L'oublier :** posé dans un café ou un taxi, il y reste. Quelqu'un qui connaît le joueur peut le lui rapporter.
- Le bruit des gouttes sur la toile remplace celui de la pluie autour de la tête.
- La toile devient transparente si elle passe devant la caméra.
- Les PNJ utilisent le même objet, avec les mêmes règles.

## 10. L'image

### Le ciel et la lumière

- **Un seul script, `CielMeteo`**, règle le soleil, le ciel, le brouillard et la couleur. `LumiereConduite` ajoute ses décalages par-dessus et revient toujours à la valeur **du temps actuel**.
- Si le soleil ne suit pas encore l'heure, fais-le tourner avec `HeureJeu`. Lune et étoiles simples.
- Couleurs : gris bleuté sous la pluie, violet avant l'orage, ocre dans le sable, blanc délavé en canicule. L'image reste toujours lisible : une personne se distingue à 15 m, même dans le sable la nuit.
- **Arc-en-ciel :** si le soleil revient moins de 5 min après la pluie, le matin ou le soir, une fois sur quatre.

### La pluie et le sable

- Les gouttes existent seulement autour de la caméra, dans un volume de 15 m. Au-delà, un voile suffit.
- **Il ne pleut jamais sous un toit.** Une `CarteAbri`, mesure de hauteur vue du ciel sur 100 m autour du joueur, dit où l'eau tombe. Mets-la à jour seulement quand il se déplace de 10 m. Elle sert aux gouttes, au sol mouillé, à `Mouille` et aux PNJ.
- Les matières deviennent plus sombres et plus brillantes avec `humiditeSol`. Un seul réglage global, lu par tous les shaders.
- Reflets : sondes de réflexion, sans calcul supplémentaire à chaque image.
- Pas de gouttes ni de sable sur l'écran du joueur : la caméra n'est pas une vitre.
- `VentMeteo` donne la direction au linge, aux palmiers, à la fumée, à la pluie et aux papiers. `SillageVehicule` s'ajoute à lui.

### La foudre

- 1 à 3 éclairs par minute sous l'orage. **Jamais plus de 3 flashs par seconde**, pour les personnes sensibles.
- Elle peut tomber sur un pylône, une antenne ou un arbre prévus, à plus de 30 m de toute personne. Elle ne touche jamais quelqu'un.

## 11. Le son

- **Dehors :** pluie en couches (air, sol, tôle, bâche, eau), choisies selon ce qui se trouve à moins de 10 m.
- **Sous un abri :** les couches proches s'étouffent, la pluie reste autour.
- **En voiture :** les gouttes sur le toit, par `SonHabitacle`. Sous un pont, **le silence tombe d'un coup**, puis la pluie revient. C'est l'un des plus beaux sons du jeu.
- **À l'intérieur :** la pluie sur les vitres, et le tonnerre plus grave.
- Dans l'ordre de `VIE_DE_LA_VOITURE.md`, la pluie et le vent prennent le rang 6, le tonnerre le rang 2. Une voix reste toujours compréhensible : près du joueur, les PNJ parlent plus fort.

8 répliques par voix : annonce, pluie, orage, sable, chaleur, coupure, inondation, le lendemain.

## Réglages du joueur

- **Éclairs réduits :** une lueur douce remplace le flash.
- **Densité de la pluie et du sable :** 30 à 100 %. L'image change, jamais la conduite ni la visibilité des PNJ.
- Volume de la météo.

## Modèles, textures et animations à trouver

Suis la partie 9 de `CLAUDE.md`. Tout est provisoire.

| Besoin | Quoi |
| --- | --- |
| **Modèles** | Parapluie ouvert, fermé et retourné ; chaise longue, matelas, sacs de sable, cageots, branche tombée, plaque d'égout, bonhomme de neige |
| **Textures** | Bitume mouillé, boue, sable déposé, neige fraîche et fondue, gouttes, ondes de flaque, ciels |
| **Animations** | S'abriter en courant, tenir et ouvrir un parapluie, se protéger du sable, s'éventer, essorer un vêtement, pousser une voiture, monter un meuble, lancer une boule de neige, ouvrir la main sous les flocons |
| **Sons** | Pluie sur chaque surface, tonnerre proche et lointain, vent, sable, volets, eau qui coule, pas dans la neige |

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `Meteo` | Service existant, à compléter | État actuel, verrouillage pour les missions |
| `EtatMeteo` | Structure | Toutes les valeurs, à chaque instant |
| `FicheMeteo` | ScriptableObject | Un temps et ses valeurs à atteindre |
| `CalendrierMeteo` | Classe C# sans Unity | Saison donnée par l'histoire, sacs, heures, 6 jours d'avance |
| `ReglagesMeteo` | ScriptableObject | Tous les tableaux de ce fichier |
| `CielMeteo` | MonoBehaviour | Soleil, ciel, brouillard, couleurs |
| `Precipitations` | MonoBehaviour | Pluie, grêle, sable autour de la caméra |
| `CarteAbri` | Service | Où l'eau tombe |
| `SolMouille` | Service | Humidité, sable déposé, traces effacées |
| `CarteFlaques` | Service et outil d'éditeur | Creux mesurés, profondeur en un point |
| `EffetsMeteoConduite` | MonoBehaviour | Adhérence, résistance, vent. **Seule porte vers la conduite** |
| `ZoneInondable` | MonoBehaviour | Niveau d'eau, avec `ZoneEau` |
| `Foudre` | MonoBehaviour | Éclairs, retard du tonnerre, coupures |
| `VentMeteo` | Service | Direction et force, rafales |
| `CorpsMeteo` | MonoBehaviour | Mouillé, chaleur, sable |
| `Buee` | MonoBehaviour | Vitres, main qui essuie, souffle visible |
| `FrequentationMeteo` | Service | Qui sort, qui s'abrite |
| `NuitDeNeige` | MonoBehaviour | Déroulé de l'événement, trêve, fonte |
| `Parapluie` | MonoBehaviour | Ouvrir, tenir, vent, partage. Joueur et PNJ |
| `SonMeteo` | MonoBehaviour | Couches de sons |
| `ConsequencesMeteo` | Service | Journal, commerces, prix, forces du quartier |

- `CalendrierMeteo` et les calculs d'adhérence, de température et d'inondation se testent sans décor.
- Si `JournalMonde`, les forces du quartier ou la circulation n'existent pas encore, envoie seulement l'événement `MeteoChangee` ou `ConsequenceMeteo`, et note-le.
- **Sauvegarde :** saison, sacs, jour, temps en cours, humidité, sable, niveaux d'eau, bouches, drainage, parapluie, neige déjà vécue ou non.
- **Performances :** 1,5 ms par image au maximum pour toute la météo, sous un déluge. Aucun coût par beau temps, hors ciel. Les PNJ relisent la météo une fois par seconde.

## Ordre de création

1. **`CalendrierMeteo`, `EtatMeteo` et les fiches**, avec leurs tests. L'application du téléphone doit déjà afficher le bon temps.
2. **Le ciel** : soleil, couvert, brume, et les passages de l'un à l'autre.
3. **La pluie** : gouttes, abris, sol mouillé, son.
4. **L'adhérence**, puis les flaques, puis l'aquaplaning.
5. **La rue** : fréquentation, abris, ce que les PNJ voient et entendent.
6. **L'orage** : éclairs, tonnerre, coupures, grêle.
7. **Les inondations** : zones, bouches, voitures calées.
8. **Le vent**, puis le vent de sable.
9. **La canicule**, le corps, puis la buée.
10. **Le parapluie.**
11. **Les conséquences** : journal, commerces, prix, lendemains.
12. **La nuit de neige**, en dernier : elle réutilise tout le reste.

**La ville n'est pas encore construite.** Fais tout dans la scène `Essai`, avec un faux quartier minuscule : un bout de rue, un abri, un point bas, une bouche d'égout, trois habitants. Les valeurs par quartier existent déjà dans le code, mais avec deux quartiers de test seulement. La pose dans la vraie ville et la suite sont dans `METEO_2.md`.

Pour l'étape 4, une ligne droite de 200 m avec trois flaques de profondeur réglable suffit. Le panneau de test permet de choisir un temps, de passer un jour, de remplir une flaque, de changer le drainage et de déclencher un éclair. Il affiche toutes les valeurs de `EtatMeteo`, l'adhérence des quatre roues et la profondeur sous chacune.

## Tests

- [x] Sur 100 sacs simulés, chacun contient exactement les 10 journées prévues — *SacsDeMeteo, 400 sacs*
- [x] Jamais deux temps spectaculaires deux jours de suite, sauf après une canicule — *SacsDeMeteo*
- [x] Été, grand soleil : 22° à 6 h, 27,5° à 10 h 30, 33° à 15 h. Canicule : 42° à 15 h — *SaisonsEtTemperatures*
- [x] Aucun changement de temps en moins de 60 s, sauf pendant une attente avec Réveil — *SaisonsEtTemperatures*
- [x] Attendre 10 h donne le même temps, le même sol et le même niveau d'eau que laisser tourner 10 h — *LeSolSeMouilleEtSeche, LeTableauDesEaux, DixHeuresPareilles*
- [x] **Par temps sec, même trajet, même temps et même distance de freinage qu'avant**, à 1 % près — *ConduiteIdentique : 0,000 m d'écart*
- [x] Sol mouillé : distance de freinage × 1,43, à 5 % près — *FreinerSurLeMouille : × 1,435*
- [x] Flaque de 8 mm : aucun flottement à 65 km/h, complet à 85 km/h — *Aquaplaning*
- [x] Deux roues dans l'eau à 80 km/h : la voiture tire du côté de la flaque — *Aquaplaning*
- [x] Chaque flaque visible a une profondeur, et chaque profondeur de 3 mm ou plus se voit — *ChaqueFlaqueSeVoit*
- [x] Après 50 averses, l'adhérence sur sol sec est revenue exactement à 1 — *LeSolSeMouilleEtSeche*
- [x] Il ne pleut jamais sous un toit, un pont ou un auvent — *JamaisSousUnToit*
- [x] 100 habitants sans métier obligé, sous la pluie : 40 dehors, à 5 près, et toujours les mêmes — *QuiSort : 41, et LaFouleBaisse*
- [x] Aucun PNJ ne disparaît sous les yeux du joueur — *ChacunSonAbri, LaFouleBaisse*
- [x] Un tir s'entend à 150 m par beau temps, 75 m sous l'orage, 23 m pendant le tonnerre — *CeQuIlsVoientEtEntendent*
- [x] Témoin à 10 m, la nuit, sous l'orage : certitude de 40 — *CeQuIlsVoientEtEntendent*
- [x] Déluge de 5 min : 75 cm avec un drainage de 25, 20 cm avec 80 — *LeTableauDesEaux*
- [x] Moteur coupé après 5 s dans plus de 40 cm d'eau, et redémarrage possible 60 s après la sortie — *LaVoitureDansLEau*
- [x] Essuie-glaces : les gouttes disparaissent dans leur arc, la buée reste — *BalaisEtPareBrise, IlEssuieLaBuee*
- [x] Buée : vitres couvertes en 10 min seul et sec, en un peu moins de 3 min trempé. Aucune au-dessus de 15° — *LaBueeSeCalcule*
- [x] Aucune vapeur devant la bouche à 12° et plus — *LaBueeSeCalcule*
- [x] La saison ne change jamais sans `ChangerSaison`, même après 60 jours — *SaisonsEtTemperatures*
- [x] Aucun nom de jour, aucun mois et aucun numéro de jour dans l'application Météo — *MilleJoursDeMeteo*
- [x] Changer de saison ne modifie ni aujourd'hui ni demain — *SaisonsEtTemperatures*
- [x] La neige tombe une seule fois par partie, même après un rechargement ou une attente avec Réveil — *UneSeuleNuit*
- [ ] Pendant la neige, aucun rival n'attaque et aucune carte dangereuse ne sort — *moitié prouvée : LaTreve, aucun rival n'attaque. Les cartes d'événements n'existent pas encore dans le jeu : le jour venu, elles devront lire `NuitDeNeige.Treve`*
- [x] À midi, le lendemain, l'adhérence est revenue à celle d'un sol normal — *FreinerSurLaNeige*
- [x] Parapluie : téléphone, pistolet, porte, voiture et escalade, sans main fantôme ni objet bloqué — *ParapluieEtLesAutresGestes et le groupe Parapluie*
- [x] Vent de 60 km/h : il se retourne en 5 s, et casse au troisième retournement — *LeVent*
- [x] Jamais plus de 3 flashs par seconde — *EclairsEtTonnerre*
- [x] Vent de sable la nuit : une personne reste visible à 15 m — *QuelquUnAQuinzeMetres*
- [x] Sauvegarder en plein orage puis recharger : même temps, mêmes flaques, même niveau d'eau — *LOrageArrive, MissionEtSauvegarde*
- [ ] Un déluge, 25 PNJ proches et la voiture du joueur : l'objectif de fluidité de `CLAUDE.md` est tenu — *pas tenu sur ce PC (puce AMD intégrée, 1920 × 1080, dans l'éditeur) : 18 à 22 ms selon la mesure, contre 32 avant correction. Par beau temps, au même endroit : 17 à 18 ms. Essai : DelugeVingtCinqPassants*

## À ne pas faire maintenant

- La mer visible et ses vagues
- Les missions sur les égouts ou le budget : seulement les fonctions et les événements
- La voiture qui flotte ou qui coule
- Le moment exact de la neige : l'histoire le choisira

## À régler en jouant

Commence par l'aquaplaning : si le joueur se sent puni, monte tous les seuils de 10 km/h. S'il ne ralentit jamais sous la pluie, baisse-les. Ensuite, la fréquence : un joueur doit se souvenir de **chaque** orage. S'il soupire quand la pluie arrive, il y en a trop. S'il change son plan à cause d'elle, c'est réussi.
