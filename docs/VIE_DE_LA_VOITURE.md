# Tunis Noir : la vie de la voiture

Ce fichier décrit ce qui rend une voiture vivante : le moteur, les pneus, les feux, la lumière du soleil, la chaleur, et de minuscules défauts. Il complète `VOITURE.md` et `FLOU_DE_VITESSE.md`.

- Regarde d'abord ce qui existe déjà : son du moteur, feux, saleté, heure, météo. Améliore, ne recrée pas.
- Le code doit pouvoir servir à tous les véhicules, joueur et PNJ. **Ne modifie pas la conduite** : tout la lit dans `LectureConduite`, rien ne la change.

## L'idée

Le joueur doit **entendre** ce que fait la voiture avant de le voir. Le moteur lui dit quand il force, les pneus lui disent quand il va trop loin.

Comme dans les autres fichiers, `passage(a, b, x)` est un passage doux : 0 quand `x` vaut `a` ou moins, 1 quand il vaut `b` ou plus. Tous les sons et images trouvés sur internet sont provisoires. Ne fabrique pas de textures.

## 1. Le moteur

### Le son de base

Cinq enregistrements en boucle, à cinq régimes, chacun en deux versions : **en charge** (on accélère) et **relâché** (on lève le pied).

| Boucle | Part du régime maximum | Exemple, pour 6 200 tours |
| --- | --- | --- |
| Ralenti | 13 % | 800 |
| Bas | 25 % | 1 550 |
| Moyen | 40 % | 2 480 |
| Haut | 65 % | 4 030 |
| Très haut | 95 % | 5 890 |

1. Trouve les deux boucles qui entourent le régime actuel.
2. Accorde chacune : `hauteur = regimeActuel / regimeDeLaBoucle`.
3. Passe de l'une à l'autre sans creux :

```
t = (regime - regimeBas) / (regimeHaut - regimeBas)
volumeBas = cos(t × 90°)        volumeHaut = sin(t × 90°)
```

4. Mélange ensuite « en charge » et « relâché » selon l'accélérateur, en 0,1 s.

À mi-chemin entre deux boucles, chacune joue donc à 71 %. S'il manque des enregistrements, commence avec trois boucles et note-le.

### Les moments

| Moment | Ce qu'on entend |
| --- | --- |
| Démarrer | Démarreur, le moteur accroche, monte un peu, puis se pose au ralenti en 1 s |
| Accélérer fort | Plus grave et plus plein, le son force avant que la vitesse monte |
| Lever le pied | Le son se vide, puis le frein moteur ronronne |
| Changer de vitesse | Le pied se lève, un petit « clac » du levier, puis le son reprend plus bas |
| Marche arrière | Un léger sifflement aigu qui monte avec la vitesse |
| Couper le contact | Deux ou trois tours irréguliers, puis le silence |

Si le régime n'est pas fourni par la conduite, calcule-le pour le son seulement, avec la vitesse et le rapport.

### D'où vient le son

- Deux sources : le moteur à l'avant, l'échappement à l'arrière.
- Le joueur l'entend **depuis l'habitacle**, comme la radio et le vent : assourdi, vitres fermées, au-dessus de 2 500 Hz. Une vitre ou une portière ouverte l'éclaircit, avec l'ouverture de `SonHabitacle`.
- Une voiture croisée change de hauteur en passant (effet Doppler).

### Les rues qui résonnent

Quatre rayons de 12 m sur les côtés et un vers le haut mesurent à quel point l'endroit est fermé.

| Endroit | Résonance |
| --- | --- |
| Avenue, bord de mer | 0 |
| Rue avec des façades des deux côtés | 0,12 |
| Ruelle étroite | 0,22 |
| Porche, tunnel, parking couvert | 0,35 |

Elle change en 0,3 s. Elle s'applique aussi au klaxon et aux pneus.

### Quand elle refroidit

Après au moins 3 minutes de conduite, moteur coupé, le métal fait **« tic… tic… tic »**, de plus en plus lentement :

```
attente avant le tic numero n = 0.8 × 1.12 ^ n      (en secondes)
```

25 tics, soit environ 1 min 45, audibles à 3 m. S'il fait très chaud, le ventilateur tourne encore 20 s.

### Combien de moteurs à la fois

Son complet pour le joueur et les **3** voitures les plus proches, deux boucles seulement pour les **6** suivantes, rien au-delà de 60 m.

## 2. Les pneus

### Entendre la limite

`glissement` mesure à quel point un pneu est proche de décrocher : **1 est la limite**. Prends-le dans la conduite existante, roue par roue, et ajoute-le à `LectureConduite`. Si elle ne le fournit pas, estime-le en comparant la vitesse réelle de la roue au sol avec sa rotation et sa direction, sans rien changer à la conduite.

| Glissement | Ce qu'on entend | Ce qu'on voit |
| --- | --- | --- |
| Moins de 0,6 | Le roulement normal | – |
| 0,6 à 0,8 | Le pneu **murmure** : c'est l'avertissement | – |
| 0,8 à 1 | Il chante, de plus en plus fort | – |
| 1 à 1,3 | Il crisse | Une trace noire |
| Plus de 1,3, pendant 0,3 s | Il hurle | Trace et fumée |

```
volume = passage(0.6, 1.2, glissement) × passage(5, 25, vitesse en km/h)
```

- Exception à l'arrêt : une roue motrice qui patine crisse même à 0 km/h.
- Chaque roue a son propre son, de son côté. Un virage à gauche s'entend donc surtout à droite.
- La hauteur du son varie de 8 % selon la charge de la roue et n'est jamais tout à fait stable.

### Les traces

- Un ruban sombre, de la largeur du pneu, posé 1 cm au-dessus de la route. Un point tous les 25 cm.
- Plus le pneu glisse, plus la trace est foncée. Elle commence et finit en fondu.
- Elle reste **5 minutes**, puis s'efface en 1 minute. 600 morceaux au maximum : les plus anciens partent d'abord.
- Aucune trace quand la roue ne touche pas le sol.

### La fumée

Blanche, légère, au ras du sol. Elle suit le vent de la voiture et disparaît en 1,5 s. Une dizaine de bouffées par roue au maximum.

## 3. Les défauts, minuscules

Chaque voiture a une petite manie. **Le joueur ne doit jamais penser à un bug, ni même à un effet.** S'il le remarque sans chercher, c'est trop fort.

### Les limites, à ne jamais dépasser

- **Un seul défaut** pour une voiture ordinaire, deux pour une très vieille, aucun pour une neuve.
- Son : **8 % du volume du moteur au ralenti** au maximum. Couvert par la radio, le vent ou la circulation, on ne l'entend plus, et c'est normal.
- Mouvement : 1 mm ou 0,5° au maximum.
- Lumière : 6 % de différence au maximum.
- Les défauts sonores ne se manifestent qu'une fois toutes les 30 à 90 s, jamais en rythme.
- **Aucun effet** sur la conduite, les dégâts, les missions ou le prix. Aucun message, aucune icône.

### La liste

| Défaut | Ce que c'est exactement |
| --- | --- |
| Portière | Un grincement de 0,2 s, sur les derniers degrés d'ouverture |
| Tableau de bord | Un plastique qui frémit, seulement dans une bande de 200 tours |
| Siège | Un petit bruit de ressort quand on s'assoit |
| Boîte à gants | Un « toc » étouffé sur une grosse bosse |
| Aiguille | Celle de l'essence tremble de 0,5° au ralenti |
| Phare | Le gauche éclaire 6 % de moins que le droit |
| Clignotant | Il bat 4 % plus vite que la normale |
| Ventilateur | Un souffle à peine plus rauque |

- Le défaut est choisi avec le **nombre personnel** du véhicule, comme la saleté et la rouille : la même voiture garde toujours le même.
- Un réglage général, `ForceDefauts`, part de 1 et permet de tout baisser d'un coup. Si on hésite, baisse.

## 4. Les feux

| Feu | Quand | Détail |
| --- | --- | --- |
| **Feux stop** | Dès que le frein dépasse 5 % | S'allument en 0,08 s, s'éteignent en 0,2 s, comme une ampoule |
| **Feux de recul** | Marche arrière engagée | Blancs, avec une petite lumière au sol |
| **Croisement et route** | Commande des phares | Le faisceau suit les mouvements visibles de la caisse : il plonge au freinage |
| **Clignotants** | Commande, puis arrêt après le virage | 85 battements par minute |
| **Feux de détresse** | Voiture en panne ou après un choc fort | Les quatre ensemble |
| **Tableau de bord** | Avec les phares | Éclaire faiblement les mains et le menton du conducteur |

- **Au démarrage,** les phares et le tableau de bord baissent de 15 % pendant 0,6 s.
- **Ampoule grillée :** une voiture PNJ sur 40, et sur un feu seulement. Un clignotant grillé bat **deux fois plus vite** de ce côté, comme en vrai.
- **Ampoule qui hésite :** après un choc de plus de 4 m/s, un phare peut clignoter 2 ou 3 fois sur une bosse, puis se reprendre. Jamais plus de 3 clignotements par seconde, pour les personnes sensibles.
- Un phare cassé dans `DegatsVisibles` n'éclaire plus.
- Les PNJ utilisent les mêmes feux. Leurs feux stop permettent au joueur de **prévoir**.

**Lumières réelles :** les deux phares du joueur, dont un seul avec des ombres, et 4 pour les autres voitures. Au-delà, les feux brillent sans éclairer. Un feu stop se voit à 150 m, même de jour.

## 5. Le soleil et la lumière

### L'éblouissement

Quand le soleil est à moins de 20° de haut et à moins de 25° de la direction de la voiture, sans obstacle devant :

1. L'image s'éclaircit autour du soleil. **La route reste toujours lisible.**
2. Le conducteur plisse les yeux et penche un peu la tête.
3. Au bout de 2 s, il baisse le pare-soleil, avec le geste de `VOITURE.md`. Si ses mains sont prises, il se protège d'une main dès qu'il peut.
4. Il le remonte 5 s après être sorti du soleil.

### Le pare-brise sale

La saleté se voit surtout à contre-jour :

```
visibilite = salete × (0.15 + 0.85 × contreJour)
```

- Les essuie-glaces ne nettoient que **leur arc** : la poussière reste dans les coins.
- Utilise le système de saleté existant. S'il n'y en a pas, prends une image de poussière sur internet, provisoire.

### Les yeux qui s'habituent

| Passage | Durée | Limite |
| --- | --- | --- |
| Sortir d'un tunnel ou d'un parking | 1 s, trop clair | +1,2 de luminosité |
| Y entrer | 1,5 s, trop sombre | -1,2 |

- Mesure la part de ciel visible au-dessus de la caméra avec 9 rayons, cinq fois par seconde.
- Règle ensuite `Post Exposure`, dans l'effet Color Adjustments d'URP. L'image revient toujours exactement à sa valeur normale.
- Si l'heure ne fait pas encore bouger le soleil, utilise celui de la scène, sans créer de cycle jour et nuit.

## 6. La chaleur

L'air tremble quand il fait **33° ou plus** et que le soleil est haut.

| Où | Force | Quand |
| --- | --- | --- |
| Sur la route, entre 40 et 150 m | 2 pixels au maximum | Canicule, entre 11 h et 17 h |
| Au-dessus du capot | 1 pixel | Après 5 minutes de conduite, moteur chaud |
| Derrière l'échappement | 1 pixel | Moteur allumé, voiture à moins de 10 km/h |

- Une ondulation lente et verticale. Jamais au premier plan, jamais sur l'interface.
- Lis la température dans `Meteo` et l'heure dans `HeureJeu`. S'ils n'existent pas encore, utilise un simple réglage de test.
- Coupé au-delà de 90 km/h : le flou prend déjà le relais.

## 7. Le mélange des sons

Moteur, pneus, vent, « voufs », radio, klaxon, voix : tout joue en même temps. Sans ordre, on n'entend plus rien. Ce tableau vaut aussi pour `FLOU_DE_VITESSE.md` et `RADIO.md`.

| Rang | Son | Règle |
| --- | --- | --- |
| 1 | Voix et appels | Tout le reste baisse de 6 dB, et la radio de 10 dB |
| 2 | Chocs et klaxon | Le moteur et le vent baissent de 4 dB pendant 0,5 s |
| 3 | **Pneus qui crissent** | Toujours audibles : c'est une information. La radio baisse de 3 dB |
| 4 | Moteur | La base, toujours présente |
| 5 | Radio | Au niveau choisi par le joueur |
| 6 | Vent et passages | Jamais plus forts que le moteur |
| 7 | Défauts, refroidissement | Les premiers à disparaître |

- Un seul mixeur audio, avec un groupe par ligne. Complète celui qui existe.
- 32 sons en même temps au maximum pour toute la conduite. Quand il y en a trop, les derniers rangs s'arrêtent d'abord.
- Le volume total ne sature jamais, même pendant un accident avec la radio à fond.
- Si `SonHabitacle` n'existe pas encore, crée-le comme décrit dans `RADIO.md`, en une seule fois pour tous les sons.

## Réglages du joueur

- Volume du moteur et volume des pneus, séparés.
- Éblouissement : normal ou réduit.
- Tremblement de l'air : oui ou non.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `SonMoteur` | MonoBehaviour | Boucles, charge, moments, refroidissement |
| `FicheSonMoteur` | ScriptableObject | Les enregistrements d'un type de moteur |
| `ResonanceRue` | MonoBehaviour | Mesure de l'endroit, partagée par tous les sons |
| `SonPneus` | MonoBehaviour | Glissement et son par roue |
| `TracesPneus` | Service unique | Rubans, durée, limite |
| `FeuxVehicule` | MonoBehaviour | Tous les feux et leurs ampoules |
| `DefautVehicule` | MonoBehaviour | Le défaut choisi et ses limites |
| `LumiereConduite` | MonoBehaviour | Éblouissement, adaptation, pare-brise |
| `AirChaud` | MonoBehaviour | Tremblement de l'air |
| `ReglagesVieVoiture` | ScriptableObject | Toutes les valeurs de ce fichier |

Chaque script peut être coupé seul, sans casser les autres.

## Ordre de création

1. **Le mixeur et ses groupes**, puis **le moteur**, à l'arrêt d'abord, puis en conduite, puis la résonance.
2. **Les pneus** : le son, puis les traces, puis la fumée.
3. **Les feux.**
4. **Le soleil** et l'adaptation, puis le pare-brise.
5. **La chaleur.**
6. **Les défauts, en dernier** : on ne peut juger leur taille qu'une fois tout le reste en place.

Teste dans la scène `Essai` et ajoute les éléments au fur et à mesure des besoins. Le panneau de test affiche le régime, les boucles actives, le glissement des quatre roues, la résonance, la luminosité et le défaut de la voiture. Un bouton multiplie le défaut par 10, **pour les tests seulement**.

## Tests

- [x] Monter de 800 à 6 000 tours : aucun creux de volume, aucun clic entre deux boucles
- [x] Le son suit le régime avec moins de 0,1 s de retard
- [x] Lever le pied puis accélérer s'entend, à régime égal
- [x] À 0,7 de glissement, le murmure s'entend **avant** toute trace
- [x] Freiner roues bloquées : quatre traces, à la bonne largeur, qui s'arrêtent avec les roues
- [x] 10 minutes de dérapage : jamais plus de 600 morceaux de trace
- [x] Feux stop allumés en moins de 0,1 s, y compris sur les PNJ
- [x] Un clignotant grillé bat deux fois plus vite, d'un seul côté
- [x] Face au soleil couchant, on distingue toujours une voiture arrêtée à 50 m
- [x] Après 20 tunnels, la luminosité est exactement celle du départ
- [x] Aucun tremblement de l'air la nuit, ni sous 33°
- [ ] Une voiture garde le même défaut après une sauvegarde
- [ ] Aucun défaut ne dépasse 8 % de volume, 1 mm, 0,5° ou 6 % de lumière
- [ ] Sur 5 personnes qui conduisent 5 minutes sans être prévenues, une seule au plus remarque le défaut
- [ ] À 100 km/h, vitre ouverte et radio à 6 : on entend encore les pneus murmurer
- [ ] Accident, klaxon, radio à fond et appel en même temps : aucune saturation, et la voix reste compréhensible
- [ ] Moins de 1,5 ms par image pour l'ensemble, en 1920 × 1080, sur le PC de test
- [ ] Temps, distances et trajectoires de conduite identiques avant et après

## À ne pas faire maintenant

- Les pannes, l'essence, l'usure et les réparations
- Les différents sols, les flaques et la pluie
- Un cycle jour et nuit complet
- La conduite des PNJ

## À régler en jouant

Commence par le moteur, les yeux fermés : on doit deviner si la voiture accélère, ralentit ou change de vitesse. Ensuite, les pneus : si on perd la voiture sans avoir été prévenu, le murmure commence trop tard. Pour les défauts, une seule question : est-ce que quelqu'un l'a remarqué ? Si oui, baisse.
