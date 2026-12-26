# Tunis Noir : le conducteur et la voiture

Ce fichier décrit tout ce que le personnage fait dans et autour d'une voiture, et comment la voiture lui répond. Il complète `DEPLACEMENT.md`.

- Regarde d'abord ce qui existe déjà : la voiture, ses scripts et ses versions allégées (LOD).
- **La conduite existe déjà.** Ne modifie ni l'accélération, ni le freinage, ni la direction, ni la suspension, ni l'adhérence. Lis leurs valeurs et réagis à elles.
- Le code doit pouvoir servir à toutes les voitures et à tous les personnages, joueur ou PNJ.

## L'idée

La conduite est au cœur du jeu : le joueur y passera des heures. On doit sentir **quelqu'un** qui conduit, et pas une statue posée derrière un volant.

Trois règles :

1. **Conduire répond tout de suite.** Accélérer, freiner et tourner n'attendent jamais une animation. Le corps suit la voiture.
2. **Pour tout le reste, le contact vient d'abord.** La portière bouge quand la main tire la poignée, la radio change quand le doigt touche le bouton. Jamais avant.
3. **La voiture réagit au corps.** Elle s'enfonce quand on s'assoit, tremble quand une portière claque, vibre au démarrage.

## 1. Préparer la voiture

### Pièces nécessaires

| Pièce | Point de rotation ou de contact |
| --- | --- |
| 4 portières, capot, coffre | Sur les charnières |
| Poignées extérieures et intérieures | Point pour la main |
| Volant | Sur son axe, plus un repère tous les 30° sur le cercle |
| Levier de vitesse, frein à main | À la base, plus un point sur le pommeau |
| Pédales | En haut, plus un point pour la semelle |
| Clé ou bouton de contact | Point pour les doigts |
| Autoradio | Un point par bouton : marche, volume, station précédente, station suivante |
| Commodos : clignotants, phares, essuie-glaces | Un point au bout de chaque manette |
| Klaxon | Centre du volant |
| Commandes de vitres, vitres | Point pour le doigt, vitre qui coulisse |
| Rétroviseurs, pare-soleil | Sur leur axe |
| Ceintures | Accroche haute, boucle basse |
| Sièges | Point d'assise, dossier, appui-tête |
| Aiguilles du tableau de bord | Sur leur axe |

- **L'intérieur est déjà modélisé : utilise-le.** Commence par lister ses pièces et vérifie lesquelles sont séparées et bien placées sur leur axe.
- S'il manque quand même une pièce, ajoute une forme simple ou un point vide au bon endroit, et note-la dans `Docs/VOITURE_A_FAIRE.md`.
- Si deux pièces sont collées dans le même maillage, travaille sur une **copie**. Ne modifie jamais le fichier Blender d'origine.
- Ne crée pas de textures.

Toutes ces références sont rangées dans un ScriptableObject `FicheVehicule`. Adapter une nouvelle voiture revient à remplir cette fiche.

### Ce qu'il faut lire dans la conduite existante

Crée une seule passerelle, `LectureConduite`, entre les scripts actuels et tout le reste : vitesse, accélération avant et latérale, angle des roues, accélérateur, frein, frein à main, rapport engagé, régime moteur, contact des roues. Si une valeur n'existe pas, calcule-la à partir du mouvement de la voiture, sans toucher aux scripts de conduite.

## 2. Entrer et sortir

### Choisir la portière

Quand le joueur appuie sur la touche, le jeu note chaque portière avant et prend la meilleure :

```
note = distance + 2 (si passager) + 100 (si bloquée)      (la plus petite gagne)
```

- Le côté conducteur est donc choisi, sauf s'il est à plus de 2 m plus loin que l'autre.
- Une portière est **bloquée** si elle ne peut pas s'ouvrir d'au moins 40°. Vérifie-le en simulant son ouverture contre les murs et les autres voitures.
- Portée maximale : 4 m. La voiture doit rouler à moins de 5 km/h.
- Si les deux portières avant sont bloquées, essaie l'arrière, puis passe entre les sièges. Si tout est bloqué, il essaie la poignée, qui résiste, et recule.

### Entrer, côté conducteur

| Temps | Le personnage | La voiture |
| --- | --- | --- |
| 0 s | Marche jusqu'au point d'entrée et regarde la poignée | – |
| 0,2 s | Pose la main sur la poignée | La poignée bouge |
| 0,4 s | Tire et recule d'un demi-pas | La portière s'ouvre avec le bras, le plafonnier s'allume |
| 0,9 s | Une main sur le toit ou le montant, entre une jambe, baisse la tête | – |
| 1,3 s | S'assoit | La caisse s'enfonce de son côté, le siège s'écrase |
| 1,6 s | Rentre la deuxième jambe | – |
| 1,9 s | Attrape la poignée intérieure | – |
| 2,3 s | Tire | La portière claque, la caisse tremble, le plafonnier baisse |
| 2,6 s | Pose les mains sur le volant | Prêt à démarrer |

Ensuite, si rien ne presse : contact (0,6 s), puis ceinture (1,5 s). La ceinture peut être mise en roulant doucement.

### Entrer vite

En sprint, sous le feu ou poursuivi : la même action en **1,4 s**. Il ouvre d'un coup, se jette sur le siège et démarre avant de fermer. La portière se referme à l'accélération ou d'un geste. Pas de ceinture.

### Entrer par l'autre côté

1. Il ouvre la portière passager et s'assoit.
2. Il ferme la portière, ou la laisse se fermer si ça presse.
3. Il **glisse jusqu'au siège conducteur** : une main sur le dossier, l'autre sur le volant, le bassin passe au-dessus du levier et du frein à main, une jambe après l'autre. Durée : 1,6 s.
4. La caisse penche d'un côté, puis de l'autre, en suivant son poids.

Il peut aussi sortir par le côté passager, avec le geste inverse.

### Sortir

| Vitesse | Sortie |
| --- | --- |
| Moins de 2 km/h | Normale, en 2,2 s : ceinture, contact, regard dans le rétroviseur, portière, jambes, debout, il referme derrière lui |
| Moins de 2 km/h, pressé | En 1,1 s, portière laissée ouverte, moteur allumé |
| 2 à 30 km/h | Il se jette dehors et fait une roulade |
| Plus de 30 km/h | Il se jette dehors et s'effondre, avec des dégâts |

```
degatsSaut = (vitesse en km/h - 30) × 1.5      (au-delà de 30)
```

À 50 km/h : 30 points. Dans tous les cas, le personnage garde la vitesse de la voiture au départ. La voiture sans conducteur continue sur sa lancée.

- Si la portière touche un mur, elle s'arrête au contact. Entre 40 et 55° d'ouverture, il sort de profil.
- S'il n'y a pas la place, il sort de l'autre côté.
- Voiture sur le toit : il détache sa ceinture, tombe sur les épaules, puis rampe par la vitre, en 3 s.

### Interrompre

- Jusqu'à la pose de la main sur la poignée, tout mouvement annule l'action.
- Une fois assis à moitié, il finit son geste.
- Si la voiture bouge de plus de 0,5 m pendant l'entrée, il est repoussé et trébuche.
- Un choc violent pendant l'entrée ou la sortie le fait s'effondrer.

### Collisions

Pendant l'entrée, le personnage devient un enfant de la voiture et ses collisions avec elle sont coupées. Elles reviennent à la sortie, une fois qu'il est vraiment dehors. Vérifie toujours que le point de sortie est libre et que le sol existe.

## 3. Le corps au volant

### Les mains

- Position de repos : à 9 h 15, les pouces sur les branches. En conduite tranquille depuis plus de 10 s : une seule main, à 11 h, le coude sur la portière si la vitre est ouverte.
- Les mains sont **attachées au cercle du volant** et tournent avec lui.

**Tourner beaucoup, sans se croiser les bras**

Chaque main a une zone confortable. Quand elle en sort, elle lâche le volant et le reprend plus loin, pendant que l'autre tient bon :

| Main | Zone confortable, sur le cadran du volant |
| --- | --- |
| Gauche | De 6 h 30 à 12 h 30 |
| Droite | De 11 h 30 à 5 h 30 |

1. La main sort de sa zone : elle s'ouvre et s'écarte de 4 cm.
2. Elle vise un point libre au début de sa zone, en tenant compte de la rotation du volant pendant le geste.
3. Elle se referme en 0,18 s au total.
4. **Les deux mains ne lâchent jamais en même temps**, sauf quand le volant revient seul : il glisse alors entre les doigts.

- Le volant affiché suit l'angle des roues, multiplié par **15** (réglable). Pour 8° aux roues : 120° au volant.
- Sa vitesse de rotation affichée est limitée à 700° par seconde, pour rester crédible au clavier.
- Dans un virage serré, l'épaule extérieure avance et le dos décolle du siège.

### Les pieds

- Le pied droit pivote de l'accélérateur au frein en 0,12 s, le talon au sol. Freinage d'urgence : 0,07 s.
- La pédale s'enfonce selon la commande, et le pied la suit.
- Le pied gauche appuie sur l'embrayage à chaque changement de rapport, puis se repose à côté.

### Changer de vitesse

La voiture a une **boîte manuelle**.

| Temps | Le personnage |
| --- | --- |
| 0 s | L'embrayage descend, la main droite part vers le levier |
| 0,15 s | La main attrape le pommeau |
| 0,20 s | Elle pousse le levier vers le bon rapport |
| 0,35 s | L'embrayage remonte |
| 0,55 s | La main est de retour sur le volant, ou reste sur le levier si on va encore changer |

Positions du levier, à vérifier sur la grille du modèle et à ranger dans `FicheVehicule` :

| | Gauche | Milieu | Droite |
| --- | --- | --- | --- |
| **Haut** | 1 | 3 | 5 |
| **Centre** | – | Point mort | – |
| **Bas** | 2 | 4 | Marche arrière |

- Le levier passe **toujours par le point mort**, jamais en diagonale.
- À l'arrêt plus de 3 s : il se met au point mort et relâche l'embrayage. Il repasse la première dès qu'on accélère, sans retarder le départ.
- En se garant : point mort, frein à main, contact coupé.
- Au démarrage : pied sur l'embrayage, petit mouvement du levier pour vérifier le point mort, puis contact.

Le changement de rapport réel est commandé par la conduite existante. L'animation part au même moment et **ne le retarde pas**. Dans un grand virage, la main reste au volant et l'animation du levier est sautée.

### Le poids du corps

Le corps subit la voiture. Il est lancé vers l'extérieur en virage, vers l'avant au freinage, vers le siège à l'accélération.

```
penchementLateral = accelerationLaterale × 1.2      (degrés, 9 au maximum)
penchementAvant   = -accelerationAvant × 1.0        (degrés, 10 au maximum)
```

Exemple : un virage à 5 m/s² donne 6°, un freinage à 8 m/s² donne 8°.

- Ces mouvements passent par un ressort : il dépasse un peu, puis revient en 0,4 s environ. Le corps a donc toujours un léger retard sur la voiture.
- La **tête compense** à 60 % pour garder les yeux droits.
- La ceinture divise le mouvement vers l'avant par 2 et se bloque au freinage fort.
- Sur une bosse, le bassin quitte un peu le siège et le ventre se contracte.
- Roue sur un trottoir : le corps bascule de ce côté.

### Le regard du conducteur

| Situation | Regard |
| --- | --- |
| Ligne droite | Loin devant, avec de petits mouvements d'yeux |
| Virage | Vers la sortie du virage, 0,5 s **avant** de tourner le volant quand la route le permet |
| Toutes les 6 à 12 s | Rétroviseur intérieur, pendant 0,4 s |
| Avant de changer de file | Rétroviseur du bon côté, puis angle mort |
| Vitesse qui monte | Coup d'œil au compteur |
| Croisement | À gauche, puis à droite |
| Marche arrière | Il se retourne, main droite sur le siège passager |
| Bruit ou choc | Vers sa source |
| Joueur qui tourne la caméra | Vers la caméra, 70° de tête au maximum, si la voiture roule à moins de 60 km/h |

Il ne tourne jamais les yeux plus de 1,5 s loin de la route au-dessus de 30 km/h.

## 4. Les gestes dans la voiture

Tous suivent le même déroulement : **regard, main, contact, effet, retour**. L'effet se produit au contact.

| Geste | Main | Durée | Réponse de la voiture |
| --- | --- | --- | --- |
| Mettre le contact | Droite | 0,6 s, plus si le moteur tousse | Voyants, démarreur, vibration, aiguilles qui montent |
| Mettre la ceinture | Droite, puis gauche | 1,5 s | Sangle qui suit la main, clic, voyant éteint |
| Allumer ou éteindre la radio | Droite | 0,7 s | L'écran s'allume, le son arrive en 0,3 s |
| Changer de station | Droite | 0,7 s | Un bref grésillement, puis la nouvelle station |
| Régler le volume | Droite | 0,6 s, puis continu | Le bouton tourne avec les doigts |
| Klaxonner | Paume droite ou gauche | 0,15 s | Son continu tant qu'on appuie |
| Mettre un clignotant | Doigts de la main gauche | 0,3 s | La manette bouge, tic-tac, lampes ; retour seul après le virage |
| Allumer les phares | Main gauche | 0,4 s | Manette, voyant, phares et tableau de bord |
| Essuie-glaces | Main droite | 0,3 s | Manette, balais |
| Ouvrir ou fermer la vitre | Gauche | 0,3 s, puis maintien | La vitre descend, le bruit extérieur augmente |
| Serrer le frein à main | Droite | 0,3 s | Levier et cliquets |
| Régler le rétroviseur ou le pare-soleil | Droite | 0,8 s | La pièce suit les doigts |

- Les gestes de la main droite attendent la fin d'un changement de vitesse. Au-delà d'un volant tourné de 45°, ils attendent la fin du virage, sauf le klaxon.
- Le **klaxon** et le **frein à main** agissent immédiatement : la main rattrape l'effet.
- Un choc interrompt le geste. La main revient au volant.
- Si le joueur change de station plusieurs fois, la main reste sur la radio au lieu de faire l'aller-retour.

### La radio

Les stations, la musique et le son sont décrits dans `RADIO.md`. Ici, seuls comptent les gestes : au contact du doigt, `GestesHabitacle` prévient `EmetteurRadio`.

### Gestes d'ambiance

Quand il ne se passe rien, toutes les 15 à 40 s, un seul à la fois et jamais en virage : tapoter le volant, s'essuyer le front, se redresser dans le siège, bâiller, s'éventer à l'arrêt, sortir le coude, regarder un passant au feu rouge.

En embouteillage, il souffle, lève une main du volant, puis klaxonne. Ce n'est pas un détail à Tunis.

## 5. Comment la voiture répond au corps

| Le personnage | La voiture |
| --- | --- |
| S'assoit | La caisse s'enfonce d'environ 1 cm de son côté, puis se stabilise en deux petits rebonds |
| Se lève | Elle remonte |
| Glisse d'un siège à l'autre | Elle penche d'un côté, puis de l'autre |
| Claque la portière | Courte secousse, vitres qui vibrent. Plus fort s'il est pressé |
| Démarre | Secousse du moteur, vibration du volant et du levier |
| Tourne le volant à l'arrêt | Les roues tournent, la caisse bouge un peu |
| Se penche par la vitre | Elle penche légèrement |
| Monte sur le capot ou le toit | La tôle s'enfonce, la suspension travaille |
| S'appuie contre la voiture | Très léger mouvement |

**Sans toucher à la conduite :** applique ces mouvements à la partie **visible** de la caisse, avec un ressort séparé qui s'ajoute à la suspension existante.

```
acceleration = -raideur × decalage - amorti × vitesse
raideur = 120      amorti = 7      (par seconde² et par seconde)
```

Il revient en place en moins d'une seconde. Le décalage est limité à 3 cm et 1,5°.

**Le reste de l'habitacle vit aussi :** objet accroché au rétroviseur qui se balance, clés qui oscillent, ceinture passager qui bouge, aiguilles qui tremblent au ralenti. Sers-toi des mêmes accélérations que pour le corps.

## 6. Les chocs

### Mesurer un choc

```
force = impulsion de la collision / masse de la voiture      (en m/s)
```

C'est le changement brutal de vitesse. Un choc à 36 km/h contre un mur donne environ 10 m/s.

| Force | Exemple | Le conducteur | La voiture |
| --- | --- | --- | --- |
| Moins de 1,5 | Frôler un trottoir | Se crispe, regarde | Bruit, secousse, rayure |
| 1,5 à 4 | Se garer trop fort | Projeté de quelques degrés, une main se rattrape | Pare-chocs marqué, phare fendu |
| 4 à 8 | Accrochage en ville | Tête et bras projetés, sonné 0,5 s | Tôle enfoncée, verre brisé, portière qui ferme mal |
| 8 à 12 | Gros accident | Heurte le volant, sonné 1,5 s, vision trouble | Capot plié, fumée, klaxon parfois bloqué |
| Plus de 12 | Choc violent | Inconscient ou éjecté | Très déformée, moteur arrêté |

### Le corps pendant le choc

1. La direction du choc décide du mouvement : avant, arrière, gauche, droite. Le corps part **dans le sens inverse** du choc, puis revient.
2. S'il a vu venir l'obstacle, il se crispe 0,2 s avant : bras tendus, tête rentrée, pied sur le frein. Un rayon devant la voiture sert à le savoir.
3. Les bras et la tête passent quelques instants à la physique, avec un poids de 0,3 à 0,8 selon la force, puis reviennent en 0,5 s.
4. Les mains lâchent le volant au-dessus de 8 m/s.
5. Après le choc : il secoue la tête, touche son front, regarde les dégâts. Puis il s'énerve ou souffle.

### Les blessures

```
degats = 1.2 × (force - 5)²      (à partir de 5 m/s)
avec ceinture : degats × 0.4
```

| Force | Sans ceinture | Avec ceinture |
| --- | --- | --- |
| 8 m/s | 10,8 | 4,3 |
| 10 m/s | 30 | 12 |
| 12 m/s | 58,8 | 23,5 |
| 14 m/s | 97,2 | 38,9 |

- Choc frontal de plus de 12 m/s **sans ceinture** : il passe à travers le pare-brise et s'effondre sur la route, avec la vitesse de la voiture.
- Les dégâts vont au script `Sante` de `BARRE_DE_VIE.md`.
- Plusieurs chocs en moins de 0,3 s comptent comme un seul : le plus fort.
- Tonneau : une main au plafond, l'autre sur le volant. Les objets et la poussière volent dans l'habitacle.

### Les dégâts visibles

- **Tôle :** les points du maillage proches de l'impact s'enfoncent, dans un rayon de 40 cm et de 25 cm au maximum. Travaille sur une copie du maillage, propre à chaque voiture.
- **Vitres :** intactes, fissurées, brisées. Il se protège les yeux quand le pare-brise casse.
- **Pièces :** pare-chocs, rétroviseurs et capot peuvent pendre, puis se détacher.
- **Portière tordue :** elle ferme mal et s'ouvre dans les virages. Il la retient d'une main. Si elle est bloquée, il donne deux coups d'épaule ou sort de l'autre côté.
- **Capot relevé :** il se penche pour voir la route.
- Ces dégâts sont visuels. N'applique aucun effet sur la conduite, mais envoie un événement `DegatsVoiture` pour plus tard.

### Percuter quelqu'un

| Vitesse | Réaction du piéton |
| --- | --- |
| Moins de 10 km/h | Il pose les mains sur le capot, recule, proteste |
| 10 à 30 km/h | Il trébuche et tombe |
| Plus de 30 km/h | Il s'effondre, voir `DEPLACEMENT.md` |

Le conducteur sursaute, freine par réflexe si c'est un PNJ, et regarde dans le rétroviseur.

## 7. Les passagers

- Un passager a son propre corps : mêmes penchements, sans volant. Il se tient à la poignée du toit au-dessus de 5 m/s² en virage.
- Il regarde dehors, le conducteur, la radio. Au freinage fort, il tend les bras vers le tableau de bord.
- Il peut changer la station, et le conducteur peut lui écarter la main.
- Il entre et sort de son côté, avec les mêmes gestes.

Crée un seul passager de test pour l'instant.

## 8. Les caméras

Le jeu reste **à la troisième personne**, à pied comme en voiture. Ne crée pas de vue à la première personne.

| Vue | Description |
| --- | --- |
| Extérieure proche | Derrière la voiture, à hauteur de toit |
| Extérieure éloignée | Plus haute et plus loin |
| De test | Depuis le siège passager, pour vérifier les mains, les pieds et les gestes. Jamais accessible au joueur |

- Le jeu retient la dernière vue choisie pour la voiture suivante.
- La caméra passe doucement de « à pied » à « en voiture » pendant l'entrée, sans coupure.
- Un choc secoue la caméra selon sa force. Une option permet de le désactiver.
- Si une caméra de voiture existe déjà, garde-la et ajoute seulement les vues manquantes.

## 9. Commandes de départ

Garde les commandes de conduite existantes et ajoute seulement celles qui manquent. **Tout doit marcher au clavier et à la manette**, et on peut passer de l'un à l'autre en pleine partie.

| Action | Clavier | Manette |
| --- | --- | --- |
| Entrer ou sortir | E | Y |
| Entrer ou sortir vite | E en sprint, ou E deux fois | Y deux fois |
| Changer de vue | V | Select |
| Klaxon | H | Appui sur le stick gauche |
| Station suivante | R | Flèche droite |
| Station précédente | Maj + R | Flèche gauche |
| Allumer ou éteindre la radio | R maintenu | Flèche droite maintenue |
| Volume | Molette | Flèches haut et bas |
| Ceinture | X | Flèche gauche maintenue |
| Phares | L | Flèche haut maintenue |
| Clignotants | Virgule et point | LB + flèche gauche ou droite |
| Vitre | B maintenu | Flèche bas maintenue |
| Regarder derrière | C maintenu | Appui sur le stick droit |

- « Maintenu » signifie plus de 0,4 s. Une action courte se déclenche donc au relâchement quand la même touche a aussi une action longue.
- À la manette, le volant suit la position du stick. Au clavier, il tourne progressivement, comme les roues.

En cas de conflit avec une touche existante, choisis-en une autre et note-le.

## 10. IK et états

| Partie | Poids au volant | Cible |
| --- | --- | --- |
| Main gauche | 1 | Volant, ou objet du geste en cours |
| Main droite | 1 | Volant, levier, radio ou autre |
| Pied droit | 1 | Accélérateur ou frein |
| Pied gauche | 1 | Embrayage ou repose-pied |
| Bassin | Fixe | Point d'assise du siège |
| Torse | 1 | Penchement calculé |
| Tête | 1 | Regard du conducteur |

- Une main ne se téléporte jamais d'une cible à l'autre : elle suit une courbe, avec la vitesse la plus forte au milieu du trajet.
- Le trajet évite le volant et les genoux.
- Les doigts ont trois poses : ouverts, serrés sur le volant, index tendu.
- Le siège s'avance ou recule selon la taille du personnage, pour que les genoux et les coudes restent pliés.
- « Au volant » a la priorité 50 dans `GestionnaireEtats`, « entrer » et « sortir » la priorité 60, un choc 80. Voir la partie 12 de `DEPLACEMENT.md`.
- L'armement, la roue des armes et le tir en conduisant ne sont pas à coder maintenant.

## 11. Animations nécessaires

| Groupe | Animations | Nombre |
| --- | --- | --- |
| Entrer | Normale et rapide, à gauche et à droite | 4 |
| Changer de siège | Vers le volant, vers le passager | 2 |
| Sortir | Normale et rapide, à gauche et à droite | 4 |
| Sauter en marche | À gauche, à droite | 2 |
| Au volant | Posture de base, virage à fond à gauche et à droite, marche arrière, une main et le coude à la vitre | 5 |
| Gestes | Contact, ceinture mise et enlevée, levier, frein à main, bouton de radio, molette, klaxon, manettes, vitre | 10 |
| Réactions | Chocs avant, arrière, gauche et droit, freinage brusque, sonné, énervé | 7 |
| Passager | Posture, se tenir | 2 |
| **Total** | | **36** |

Les animations de voiture gratuites sont rares et ne tombent jamais juste sur **notre** voiture. Applique donc cette méthode :

1. L'animation donne le mouvement général du corps.
2. L'IK place les mains et les pieds sur les vraies pièces de la voiture.
3. S'il n'existe rien, fabrique le geste avec 3 à 6 poses clés, l'IK et des courbes de vitesse. C'est suffisant pour tous les gestes de la partie 4.

Suis la méthode de recherche et le catalogue de `DEPLACEMENT.md`. Tout est provisoire.

**Repères de contact :** chaque animation contient des événements nommés (`MainPoignee`, `PorteOuverte`, `Assis`, `PorteFermee`, `ContactBouton`, `RetourVolant`). La voiture réagit à ces événements, pas à une durée écrite dans le code.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `FicheVehicule` | ScriptableObject | Pièces, points de contact, réglages propres à la voiture |
| `LectureConduite` | MonoBehaviour | Seul lien avec les scripts de conduite existants, en lecture |
| `EntreeSortie` | MonoBehaviour | Choix de la portière, étapes, interruptions |
| `Portiere` | MonoBehaviour | Angle, poignée, claquement, blocage |
| `CorpsConducteur` | MonoBehaviour | Penchements, posture |
| `MainsVolant` | MonoBehaviour | Zones confortables et reprises |
| `PiedsPedales` | MonoBehaviour | Pédales et embrayage |
| `GestesHabitacle` | MonoBehaviour | File des gestes, contact, effet, retour |
| `EmetteurRadio` | MonoBehaviour | Voir `RADIO.md` |
| `RegardConducteur` | MonoBehaviour | Priorités du regard en voiture |
| `ReponseCaisse` | MonoBehaviour | Ressort visuel de la caisse et objets qui se balancent |
| `ChocsVehicule` | MonoBehaviour | Mesure, réactions, blessures |
| `DegatsVisibles` | MonoBehaviour | Tôle, vitres, pièces |
| `CamerasVehicule` | MonoBehaviour | Vues et transitions |

Performances : corps complet pour le conducteur du joueur ; volant, regard et penchements pour les PNJ à moins de 20 m ; posture fixe au-delà.

## Ordre de création

1. **Préparer la voiture** : pièces, points de contact, `FicheVehicule`, `LectureConduite`.
2. **S'asseoir au volant**, sans animation d'entrée : mains, pieds, posture. Ajoute la caméra de test pour vérifier.
3. **Le volant** et les reprises de mains.
4. **Le poids du corps** et le regard.
5. **Entrer et sortir** côté conducteur, puis vite, puis par l'autre côté.
6. **La réponse de la caisse**.
7. **Les gestes**, en commençant par le contact, le klaxon et la radio.
8. **Changer de vitesse**.
9. **Les chocs** : réactions, blessures, puis dégâts visibles.
10. **Sauter en marche, sortir d'une voiture retournée**.
11. **Le passager et les gestes d'ambiance**.

Ne prépare pas de parking ni de circuit à l'avance. Utilise la scène `Essai` de `DEPLACEMENT.md` et ajoute chaque élément quand une étape en a besoin : un mur contre une portière pour entrer de l'autre côté, un trottoir pour le poids du corps, un mur solide pour les chocs.

Un panneau de test affiche la cible de chaque main, le geste en cours, les penchements, le regard et la force du dernier choc. Ajoute des boutons pour déclencher chaque geste et simuler un choc dans les quatre directions.

## Tests

- [ ] La conduite est identique avant et après ce travail : même trajet enregistré, même temps, même distance de freinage (tolérance de 1 %)
- [ ] Les mains restent à moins de 1,5 cm du volant quand elles le tiennent
- [ ] En tournant le volant d'une butée à l'autre, il y a toujours au moins une main dessus et aucun bras ne se croise
- [ ] La portière ne commence jamais à bouger avant le contact de la main
- [ ] La station ne change jamais avant le contact du doigt
- [ ] Accélérer, freiner, tourner, klaxonner : aucun retard ajouté
- [ ] Chaque commande marche au clavier et à la manette, et une action longue ne déclenche jamais l'action courte
- [x] Le levier affiche toujours le rapport réel et passe par le point mort
- [ ] Voiture collée à un mur à gauche : il entre à droite et glisse jusqu'au volant
- [ ] Voiture bloquée des deux côtés : aucune entrée à travers la tôle
- [ ] Après chaque sortie, il est debout, hors de la voiture, sur un sol réel, avec toutes ses collisions
- [ ] 100 entrées et sorties de suite, avec des interruptions au hasard : aucun blocage
- [ ] Virage à 5 m/s² : corps penché de 6° vers l'extérieur
- [x] Choc de 10 m/s : 30 points sans ceinture, 12 avec
- [x] Choc frontal de 13 m/s : éjecté sans ceinture, il reste assis avec
- [x] Deux chocs en 0,2 s ne comptent qu'une fois
- [ ] Saut à 50 km/h : 30 points de dégâts et corps effondré
- [ ] Caisse de nouveau immobile moins d'une seconde après s'être assis

## À ne pas faire maintenant

- Changer la conduite, le moteur, la direction ou la suspension
- Le tir en voiture et les courses-poursuites
- Voler une voiture occupée
- Les deux-roues, l'essence et les réparations
- La voiture qui coule dans l'eau

## À régler en jouant

Les durées, les angles et les ressorts sont des réglages de départ. En cas de doute, choisis la version la plus **sobre** : un petit mouvement au bon moment paraît plus vrai qu'un grand geste.
