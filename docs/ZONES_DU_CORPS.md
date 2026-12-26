# Tunis Noir : les zones du corps

Ce fichier décrit ce qui se passe selon l'endroit touché : mort, KO, chute, boitement, arme lâchée, et ce que la ville en pense. Il complète `GLOCK_17.md`, `BARRE_DE_VIE.md` et `DEPLACEMENT.md`.

- Regarde d'abord ce qui existe déjà : `Sante`, le tir, le corps physique, `GestionnaireEtats`. Complète, ne recrée pas.
- Le code doit pouvoir servir à toutes les armes et à tous les personnages. Pour l'instant, active-le seulement sur les PNJ.

Quand ce fichier contredit la règle « tête × 2,5 » de `GLOCK_17.md`, **c'est lui qui a raison**.

## L'idée

Viser devient un choix. Tuer est rapide et se paie dans la rue. Neutraliser demande plus d'adresse, mais laisse un homme vivant, qui parlera.

Trois règles :

1. **La zone décide de l'effet**, l'arme décide de sa force.
2. **Tout se voit sur le corps.** Le joueur doit comprendre ce qu'il a touché sans aucun message.
3. **Le réalisme reste sobre.** Une réaction juste vaut mieux que du sang partout.

## 1. Les zones

### Classées par mortalité

| Rang | Zone | Dégâts | Saignement | Effet |
| --- | --- | --- | --- | --- |
| 1 | **Crâne** | Mort | – | Immédiat, sauf casque ou balle très faible |
| 2 | **Cœur** | Mort | – | Immédiat, sauf gilet ou balle très faible |
| 3 | **Cou** | × 2 | 5 par seconde | Lâche tout, les mains à la gorge |
| 4 | **Foie** | × 1,25 | 2 par seconde | Plié en deux pendant 2 s |
| 5 | **Poumons** | × 1 | 1 par seconde | Souffle divisé par 2, ne peut plus sprinter |
| 6 | **Ventre** | × 0,9 | 0,5 par seconde | Une main sur la plaie, trot au maximum |
| 7 | **Bassin** | × 0,9 | 0,5 par seconde | Tombe, puis marche seulement |
| 8 | **Cuisse** | × 0,6 | 0,5 par seconde, 20 s | Tombe, puis boite fort |
| 9 | **Épaule** | × 0,6 | 0,2 par seconde, 20 s | Bras affaibli, peut lâcher l'arme |
| 10 | **Genou** | × 0,5 | 0,2 par seconde, 20 s | **KO** |
| 11 | **Bras, mollet** | × 0,4 | 0,2 par seconde, 20 s | Lâche l'arme, ou boite |
| 12 | **Main, pied** | × 0,25 | – | Lâche l'arme, ou boite un peu |

- « Poumons » désigne le reste de la poitrine. C'est la zone de référence : × 1.
- Le saignement des zones 3 à 7 continue jusqu'aux soins. Celui des membres s'arrête seul.
- Plusieurs plaies s'additionnent, jusqu'à 6 points par seconde.

Temps avant de tomber à 0 après **une** balle de Glock, sans aucun soin : cou 13 s, foie 38 s, poumons 1 min 20, ventre 2 min 45.

### Le calcul

```
degatsImpact = degatsArme × facteurDistance

si zone = crane ou coeur, et rien ne la protege :
    si degatsImpact >= 17                    : mort
    sinon, premiere balle dans cette zone    : degatsImpact × 2.5, et sonne 3 s
    sinon                                    : mort

sinon : degatsFinaux = degatsImpact × zone × (1 - protection / 100)
```

`facteurDistance` est celui de `GLOCK_17.md`. `Sante` reçoit le résultat final.

### Les armes trop faibles

Il faut **deux balles** dans le crâne ou le cœur quand la balle fait moins de **17 points** à l'impact :

| Arme | Une seule balle suffit jusqu'à |
| --- | --- |
| HK MP5 (15,21), Beretta M12 (16,81) | Jamais : toujours deux |
| Ruger LCR | 29 m |
| Glock 17 | 56 m |
| Uzi | 57 m |
| Smith & Wesson Model 10 | 78 m |
| M4 | 232 m |
| AK-47, fusils à pompe, fusils de précision | Toutes les distances utiles |

- Une modification qui baisse les dégâts compte aussi. Un Glock avec silencieux passe à 14,44 points : deux balles.
- **Exception :** une cible qui n'a pas repéré le joueur meurt d'une seule balle dans la tête, quelle que soit l'arme. C'est la récompense du style discret.

### Selon le type d'arme

| Type | Règle |
| --- | --- |
| Balles, harpons | Tout ce fichier s'applique |
| Fusil à pompe | Les plombs d'un même tir s'additionnent **par zone**, puis le calcul se fait une fois |
| Lames | Crâne, cœur et cou : mort si la cible est surprise. Sinon, × 2 |
| Armes de choc, crosse | Crâne : × 2 et **assommé** 20 s, jamais mort sur le coup. Pas de saignement. Genou : il tombe |
| Balles en caoutchouc | Aucune mort possible. Crâne ou cœur : assommé 20 s |
| Feu, explosion | Pas de zone : dégâts sur tout le corps |

### Les casques et les gilets

| Protection | Arme de poing, mitraillette, pompe | Assaut, Draco, ARP | Tactique, précision, lourde | Lames et chocs |
| --- | --- | --- | --- | --- |
| Casquette, cagoule | Rien | Rien | Rien | Rien |
| Casque de moto ou de chantier | Rien | Rien | Rien | Dégâts divisés par 2 |
| Casque pare-balles | Arrête **2** balles | Arrête **1** balle | Rien | Dégâts divisés par 3 |

- Une balle arrêtée fait 5 points et sonne pendant 1,5 s. Au dernier coup absorbé, le casque **s'envole**.
- Un casque sans visière ne couvre pas le **visage**. De face, une balle bien placée passe.
- Les munitions perforantes retirent une balle à chaque case.
- **Le gilet** protège le cœur, les poumons, le foie et le ventre. Il ne protège ni le cou, ni les épaules, ni le bassin.
- Un gilet encore solide, qui protège contre l'arme utilisée, empêche la mort immédiate au cœur. Le tir compte alors × 2,5, puis la protection s'applique.

| Balles au cœur pour tuer | Sans gilet | Léger | Lourd |
| --- | --- | --- | --- |
| Glock 17 | 1 | 4 | 6 |
| Uzi | 1 | 3 | 5 |
| AK-47 | 1 | 1 | 2 |
| Steyr SSG 69 | 1 | 1 | 1 |

Ce calcul suppose que le gilet tient jusqu'au bout. S'il casse avant, la balle suivante au cœur tue.

Un casque et un gilet doivent toujours **se voir** avant de tirer, et **s'entendre** à l'impact : claquement métallique pour le casque, bruit sourd pour le gilet.

## 2. Détecter la zone

- Pose un collider par partie du corps, attaché aux os : crâne, visage, cou, poitrine, ventre, bassin, puis, de chaque côté, épaule, bras, avant-bras, main, cuisse, genou, mollet, pied. Ils suivent l'animation, donc la vraie position du corps.
- Réutilise ceux du corps physique (`CorpsPhysique`) si leur forme convient.
- **Les organes** sont de petits volumes à l'intérieur du torse. La balle continue sur 30 cm après la peau : le jeu regarde ce qu'elle traverse et garde l'organe le plus grave.

| Organe | Forme | Taille |
| --- | --- | --- |
| Cœur | Sphère, un peu à gauche du centre | 5 cm de rayon |
| Foie | Ellipse, à droite, sous les côtes | 16 × 9 cm |
| Genou | Sphère | 7 cm de rayon |

- Tirer de côté ou de dos donne donc un résultat logique, sans règle spéciale.
- Une main ou un bras devant le torse prend la balle à sa place. Seuls les dégâts de 40 ou plus traversent, divisés par 2.
- Une seule zone par balle : la plus grave.
- La zone s'applique à la balle réelle, après le bloom, jamais à ce que montre le réticule.
- L'aide à la visée de la manette attire vers le **torse**, jamais vers la tête ou le cœur.

**Le cœur est petit exprès.** Avec un Glock en visée, immobile, si les balles se répartissent également dans le cône :

| Distance | Largeur du cône | Chance de toucher le cœur visé | Chance de toucher la tête visée |
| --- | --- | --- | --- |
| 5 m | 11 cm | 82 % | 100 % |
| 10 m | 22 cm | 21 % | 82 % |
| 20 m | 44 cm | 5 % | 21 % |

## 3. Les effets

Cette partie dit **ce qui arrive**. La façon de réagir, le temps avant d'avoir mal et la manière de tomber dépendent de la personne : voir `REACTIONS_AUX_BALLES.md`. Les durées ci-dessous sont des moyennes.

### Les six états

| État | Ce qu'il peut faire | Comment il en sort |
| --- | --- | --- |
| **Debout** | Tout | – |
| **Boiteux** | Marcher, trotter mal, tirer | Soins, ou 3 nuits |
| **À terre** | Tomber, ramper, tirer du sol | Se relève en 2 à 4 s |
| **KO** | Gémir, parler, ramper un peu. Il ne se bat plus | Secours, ou fin de la scène |
| **Agonie** | Rien. Il peut être sauvé | Soigné à temps, sinon il meurt |
| **Mort** | – | Définitif |

- **À 0 point de vie**, on ne meurt pas tout de suite, sauf par le crâne ou le cœur : on entre en agonie pendant **60 s**. Un soin ou les secours sauvent la personne.
- Une nouvelle balle pendant l'agonie tue.
- `HorsDeCombat` part une seule fois, dès le KO, l'agonie ou la mort. Il précise lequel des trois.

**Que deviennent les corps ?**

- Une personne KO est emmenée par des proches, des passants ou les secours. Si le joueur est à plus de 40 m et ne la voit pas, elle disparaît après 3 minutes.
- Un mort reste sur place jusqu'à la fin de la scène, puis disparaît de la même façon.
- **8 corps au maximum** utilisent la physique en même temps. Les plus anciens se figent dans leur dernière position dès qu'ils ne bougent plus.
- Marcher contre un corps au sol ne le fait pas voler : il bouge à peine.

### Les jambes

| Touché | Tout de suite | Ensuite |
| --- | --- | --- |
| **Genou** | Il s'effondre, lâche son arme et tient sa jambe | **KO** pour le reste du combat |
| Cuisse | Il tombe, au sol 3 s | 1,2 m/s au maximum, en traînant la jambe |
| Mollet | Un genou à terre, 1,5 s | Trot boité à 2,2 m/s au maximum |
| Pied | Il trébuche | Trot boité à 2,8 m/s au maximum |
| Les deux jambes | Il tombe | Il rampe à 0,4 m/s |

- Le genou met KO à partir de **12 points à l'impact**, avant le × 0,5. En dessous, par exemple avec un seul plomb de fusil à pompe ou une balle tirée de très loin, il compte comme une cuisse.
- Plus de sprint, de saut agressif ni d'escalade avec une jambe blessée. Il descend un trottoir avec la bonne jambe d'abord.
- S'il courait, il tombe **dans son élan** : c'est `CorpsPhysique` qui s'en charge.
- Il cherche un mur ou un meuble pour se tenir, grâce à l'IK des mains.
- **Exception au genou :** un chef, ou quelqu'un de très courageux (0,8 ou plus), rampe vers son arme si elle est à moins de 3 m, puis tire du sol. On le voit et on l'entend venir : le joueur a environ 5 s.

### Les bras

| Touché | Effet |
| --- | --- |
| **Main ou avant-bras qui tient l'arme** | L'arme tombe, toujours |
| Bras ou épaule du même côté | L'arme tombe à partir de 17 points à l'impact. Sinon, elle se baisse pendant 1,5 s |
| L'autre bras | Bloom × 1,5 et recharge × 1,5 avec une arme à deux mains |
| Les deux bras | Il ne peut plus se servir d'une arme |
| L'arme elle-même | Elle saute des mains et perd 20 points de fiabilité |

- L'arme lâchée devient un vrai objet : elle tombe entre 0,5 et 2 m plus loin, avec les balles qui lui restent. Le joueur peut la prendre. Un tir ne part jamais tout seul.
- Désarmé, le PNJ réagit selon son courage :

| Courage | Réaction |
| --- | --- |
| Moins de 0,4 | Il lève les mains ou s'enfuit |
| 0,4 à 0,7 | Il court vers l'arme, ou sort sa deuxième, de l'autre main |
| Plus de 0,7 | Il attaque à mains nues, un bras contre lui |

- De la mauvaise main : bloom × 1,6 et recharge × 1,8.

### Saigner

- Il appuie sur la plaie avec une main libre. Le saignement baisse alors de moitié, mais il tire moins bien.
- Il laisse des traces légères tous les 2 à 4 m. On peut **suivre** un blessé en fuite, et la police aussi.
- Sous 40 points de vie, un PNJ de courage moyen cherche à fuir ou à se rendre.
- Un allié à moins de 10 m peut venir le tirer à couvert et le soigner en 5 s. Il est vulnérable pendant ce temps. Un blessé **à terre** peut alors revenir au combat, boiteux, avec 25 points de vie, mais **une seule fois**. Une personne **KO ou en agonie** est seulement sauvée : elle ne se bat plus de tout le combat.

### Se rendre

Un ennemi désarmé, KO ou entouré peut se rendre : arme au sol, mains visibles, il parle. Le joueur peut l'ignorer, le fouiller, l'interroger ou le chasser. **Lui tirer dessus compte comme une exécution.**

## 4. Le joueur, plus tard

**Pour l'instant, tout ce fichier concerne seulement les PNJ.** Quand le joueur est touché, garde le calcul simple : tête × 2,5, reste du corps × 1. Pas de mort immédiate, de blessure, de saignement ni d'arme lâchée. La règle « plus de 40 points de dégâts d'un coup » de `DEPLACEMENT.md` ne s'applique plus aux balles : une balle ne fait pas s'effondrer le joueur tant qu'il lui reste des points de vie.

- Une case `UtiliseLesZones`, décochée sur le joueur, permettra d'activer le système plus tard sans le réécrire.
- Les PNJ visent le torse : 75 % torse, 15 % jambes, 7 % bras, 3 % tête.

## 5. Ce que la rue en pense

### Selon l'acte

Ces valeurs se multiplient par la visibilité du guide PNJ, comme les autres actes.

| Acte | Respect | Peur | Gravité au journal |
| --- | --- | --- | --- |
| Désarmer un adversaire d'une balle, sans le tuer | +8 | +15 | 5, positif |
| Mettre KO un adversaire au genou | -3 | +20 | 8 |
| Tuer un adversaire armé | -10 | +20 | 10 |
| Achever quelqu'un à terre ou qui se rend | -35 | +35 | 10 |
| Blesser un habitant sans arme | -25 | +20 | 8 |
| Tuer un habitant (déjà prévu) | -40 | +30 | 10 |
| Soigner un blessé ou appeler les secours | +10 | -5 | 4, positif |
| Laisser partir quelqu'un qui se rend | +6 | +5 | 3, positif |

- Un seul acte est compté par personne : le plus grave. Le soin s'ajoute, sauf si le joueur est lui-même l'auteur d'un tir sur un habitant sans arme. Il ne rachète alors que la moitié.
- Un témoin raconte **la manière** : « il lui a tiré dans les genoux », « il l'a désarmé d'une balle ». Range la zone dans l'événement du journal.
- Un survivant est aussi un témoin. Il connaît le visage, la voix et l'arme du joueur, avec 30 points de certitude en plus.

### La signature

Au bout d'un moment, un quartier donne une réputation de tireur. Regarde les **12 derniers** adversaires mis hors de combat dans ce quartier. Une manière devient une signature à partir de **6**.

| Signature | Ce qu'on dit | Avantage | Réponse des ennemis |
| --- | --- | --- | --- |
| Genoux | « Celui qui casse les genoux » | Les moins courageux se rendent plus tôt | Ils restent à couvert, derrière des murs bas |
| Bras | « Il te désarme sans te tuer » | Respect +5 à la première rencontre | Ils portent une deuxième arme |
| Tête | « Il ne rate jamais la tête » | Peur +10 à la première rencontre | Casques, et ils bougent davantage |
| Cœur | « Le chirurgien » | Peur +10 à la première rencontre | Gilets |
| Sans tuer | « Il laisse toujours une chance » | Les blessés parlent plus facilement | Ils tentent leur chance plus souvent |

- La réponse touche **un lieutenant ou un garde sur trois**, jamais les hommes de main. L'équipement est visible.
- Elle apparaît le lendemain et disparaît après 10 jours sans la signature.
- Les noms sont provisoires. Affiche-les seulement dans les répliques, jamais dans un menu.

### Les rivaux de Nemesis

| Ce que tu lui as fait | Rancune | Peur | Ce qui reste |
| --- | --- | --- | --- |
| Désarmé d'une balle | +20 | +15 | Main bandée, puis cicatrice. Il tire de l'autre main |
| Genou | +45 | +30 | Il boite **pour toujours**. Il vient en voiture ou entouré |
| Épaule ou bras | +30 | +20 | Un bras plus faible, arme plus légère |
| Tête, sauvé par son casque | +30 | +25 | Cicatrice, et il garde le casque |
| Soigné par toi | -20 | +10 | Il te doit quelque chose, et le déteste |

- Ces lignes **remplacent** « battu et laissé en vie » du guide. L'humiliation devant témoins garde sa propre valeur : prends la plus forte des deux, ne les additionne pas.
- La blessure devient sa faiblesse : un genou touché une fois cède plus vite la suivante.

## 6. Montrer sans expliquer

- **Réaction du corps :** voir `REACTIONS_AUX_BALLES.md`. En attendant, l'os touché part dans le sens de la balle, puis revient en 0,3 s.
- **Voix :** un cri par famille de zones (torse, jambe, bras), jamais deux fois le même à la suite.
- **Sons d'impact :** corps, gilet, casque, arme. Le joueur doit les reconnaître les yeux fermés.
- **Sang :** une tache qui s'agrandit doucement sur le vêtement, quelques traces au sol. Aucun membre arraché. Une option le retire.
- **Aucun chiffre et aucune croix** à l'écran.
- La caméra ne ralentit pas et ne zoome pas sur les morts.
- **Les enfants ne sont jamais des cibles** : les tirs ne les visent pas, les balles ne les touchent pas et ils quittent la scène.

## 7. Les états et l'IK

Ajoute ces lignes à `GestionnaireEtats` :

| Priorité | État |
| --- | --- |
| 100 | Mort, agonie |
| 95 | KO |
| 90 | À terre |
| 80 | Réaction à une balle au bras ou au torse |

- « Boiteux » n'est pas un état du corps entier : c'est une **limite** de vitesse et un calque ajouté à la marche. Il se combine donc avec viser, parler ou ouvrir une porte.
- Du côté blessé, le pied reste moins longtemps au sol : 35 % du cycle au lieu de 50. Le bassin descend de 3 cm sur l'autre jambe.
- La main qui presse une plaie la suit grâce à l'IK, avec un poids de 0,8.
- Touché en grimpant ou suspendu : il lâche prise si c'est un bras, ou à partir de 20 points.
- Touché au volant : une main quitte le volant et la voiture dévie un peu. Une balle au crâne ou au cœur : le corps tombe sur le volant et le klaxon sonne.

## 8. Animations nécessaires

Provisoires, à chercher ou à fabriquer comme dans `DEPLACEMENT.md`.

| Groupe | Animations | Nombre |
| --- | --- | --- |
| Impacts, ajoutés à l'animation en cours | Casque, torse avant, torse arrière, épaule gauche, épaule droite, ventre | 6 |
| Chutes | Jambe gauche, jambe droite, genou | 3 |
| Au sol | Tenir son genou, agonie, ramper | 3 |
| Se relever blessé | Une jambe tendue | 1 |
| Boiter | Marche, trot | 2 |
| Bras | Lâcher l'arme, tenir son bras | 2 |
| Plaie | La presser en marchant | 1 |
| Se rendre | Debout, à genoux | 2 |
| Secours | Soigner quelqu'un au sol, le tirer à couvert | 2 |
| **Total** | | **22** |

La mort au crâne ou au cœur n'a pas d'animation : le corps passe directement à la physique.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `ReglagesZones` | ScriptableObject | Tous les tableaux de ce fichier |
| `ZoneCorps` | MonoBehaviour | Sur chaque collider : quelle zone, quel côté |
| `Organes` | MonoBehaviour | Volumes internes et trajet de la balle |
| `CalculImpact` | Classe C# sans Unity | Une fonction : arme, distance, zone, protection → résultat |
| `Blessures` | MonoBehaviour | Plaies, saignement, membres touchés, soins |
| `EtatBlesse` | MonoBehaviour | Debout, boiteux, à terre, KO, agonie, mort |
| `Protection` | MonoBehaviour | Casque et gilet portés, balles arrêtées |
| `LacherArme` | MonoBehaviour | Arme au sol, reprise, deuxième arme |
| `ReactionImpact` | MonoBehaviour | Mouvement, voix, sons, sang |
| `SignatureTireur` | Service par quartier | 12 derniers adversaires, signature, réponse |

- `CalculImpact` ne connaît ni les animations ni les PNJ. Les tests automatiques l'utilisent directement.
- `Sante` continue de recevoir un nombre. Pour une mort immédiate, il reçoit `Tuer()`.
- Si `JournalMonde`, la réputation ou Nemesis n'existent pas encore, envoie seulement l'événement `PersonneTouchee` (auteur, victime, zone, arme, résultat, témoins). Ils le liront plus tard.
- Performances : pour chaque tir, teste d'abord la capsule du personnage, puis ses zones seulement si elle est touchée.

## Ordre de création

1. **`CalculImpact`** et tous ses tests, sans décor.
2. **Les zones** sur un mannequin immobile, avec l'affichage de la zone touchée.
3. **Les organes**, de face, de dos et de côté.
4. **Crâne et cœur**, puis les armes faibles.
5. **Les bras** : lâcher l'arme, la ramasser, réagir.
6. **Les jambes** : tomber, boiter, ramper, KO au genou. Passe ensuite à `REACTIONS_AUX_BALLES.md`, puis reviens ici.
7. **Saignement, agonie et soins.**
8. **Casque et gilet.**
9. **La rue** : événement, réputation, signature, rivaux, selon ce qui existe déjà.

Pour tester, continue dans la scène `Essai` et ajoute les éléments au fur et à mesure des besoins. Le panneau de test affiche la dernière zone touchée, les dégâts à l'impact, le résultat, les plaies, le saignement et l'état. Une option dessine les zones, les organes et le trajet des 5 dernières balles.

## Tests

- [x] Glock à 10 m, crâne ou cœur : mort en une balle. À 60 m : deux balles
- [x] MP5 à 5 m, crâne : 38,03 points et sonné, puis mort à la deuxième balle
- [x] MP5, cible qui n'a rien vu : mort en une balle dans la tête
- [x] Glock à 10 m : 36,98 au cou, 23,11 au foie, 18,49 aux poumons, 9,25 au genou (arrondi), 4,62 à la main
- [x] Sans soin, une balle de Glock au foie amène à 0 en 38 s, puis l'agonie dure 60 s
- [x] Un soin pendant l'agonie sauve la personne
- [x] Une balle au genou met KO, à toutes les vitesses, sans jamais tuer une personne en pleine santé
- [x] Une balle au mollet : 2,2 m/s au maximum et aucun sprint
- [x] Une balle dans la main armée fait toujours tomber l'arme, avec le bon nombre de balles
- [x] Une balle dans l'autre main ne la fait pas tomber
- [x] Casque pare-balles : deux balles de Glock arrêtées, la troisième tue. Une balle d'AK-47 arrêtée, la deuxième tue
- [x] Casque sans visière : une balle de Glock en plein visage tue
- [x] Gilet léger, Glock au cœur : 27,74 points à la première balle
- [x] Tir de dos aligné avec le cœur : mort. Tir de côté qui passe derrière lui : poumons
- [x] Le joueur touché à la tête, au genou ou au bras : dégâts simples, aucun autre effet
- [x] Un seul plomb au genou : il tombe, sans KO. Une balle de Glock à 20 m : KO
- [x] Un blessé relevé par un allié ne peut pas l'être une deuxième fois
- [x] Une personne KO ou en agonie soignée par un allié survit, mais ne reprend jamais le combat
- [x] 20 PNJ à terre : 8 corps physiques au maximum, et le jeu reste fluide
- [x] Deux balles dans la même image n'envoient qu'un seul `HorsDeCombat`
- [x] Fusil à pompe : les plombs d'un même tir s'additionnent par zone
- [x] Balles en caoutchouc : aucune mort en 200 tirs
- [x] Un enfant n'est jamais touché, même placé devant le canon
- [ ] 6 adversaires sur 12 touchés au genou : signature active, un lieutenant sur trois réagit le lendemain

## À ne pas faire maintenant

- Les blessures du joueur
- L'hôpital, les ambulances et l'opération
- Les prothèses et les séquelles visibles autres que boiter, cicatrice et bandage
- Les zones pour les animaux et les véhicules

## À régler en jouant

Commence par le seuil de 17 points, la taille du cœur et la durée au sol. Si tout le monde vise le cœur, réduis son rayon à 4 cm. Si personne ne vise les bras, agrandis un peu la zone de l'avant-bras.
