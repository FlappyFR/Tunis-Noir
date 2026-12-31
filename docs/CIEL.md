# Tunis Noir : le ciel

Ce fichier décrit tout ce qu'on voit en levant la tête : l'air, le soleil, les nuages, la lune, les étoiles, et la façon dont chaque temps de `METEO.md` se lit dans le ciel.

- Regarde d'abord ce qui existe déjà : `Meteo`, `EtatMeteo`, `CielMeteo`, `CielTunis`, `HeureJeu`, `VentMeteo`, `Foudre`, matière de skybox, réglages URP. Complète, ne recrée pas.
- Le code doit pouvoir servir à toutes les saisons et à tous les temps, sans ciel « fait à la main » pour un cas précis.

## L'idée

**Une photo de ciel est belle une seule fois.** Dès que l'heure ou le temps change, elle devient fausse. Ici, le ciel est donc **calculé** : le bleu, les couchers et l'heure bleue viennent tous du même calcul, avec le vrai soleil.

Quatre règles :

1. **Un seul ciel.** Les nuages qu'on voit sont ceux qui cachent le soleil, font de l'ombre dans la rue et se reflètent sur le capot.
2. **On doit reconnaître le temps sans téléphone.** Un joueur attentif lève la tête et sait ce qui arrive.
3. **Le ciel et la ville se touchent sans couture.** Le dernier immeuble se fond dans l'horizon.
4. **Le lourd se calcule lentement.** Un nuage change en plusieurs secondes : rien n'oblige à le recalculer 60 fois par seconde.

`passage(a, b, x)` est le passage doux de `METEO.md` : 0 quand `x` vaut `a` ou moins, 1 quand il vaut `b` ou plus.

## 1. Qui commande quoi

Trois fichiers parlent du ciel. Voici qui a raison quand ils se contredisent.

| Sujet | Fichier qui décide |
| --- | --- |
| Temps, vent, visibilité, force de la lumière selon le temps, saisons | `METEO.md` |
| Force et couleur du soleil selon sa hauteur, ombres, exposition, qualité | `LUMIERE.md` |
| Coupures de courant, une fois la ville construite | `METEO_2.md`, avec `ReseauElectrique` |
| Tout ce qui se voit dans le ciel | **Ce fichier** |

- **Un seul script : `CielMeteo`.** Si `CielTunis` existe déjà, fusionne les deux sous le nom `CielMeteo`, et garde ce qui marche.
- Les distances de brume et la force de la lumière de `METEO.md` **remplacent** celles de `LUMIERE.md`.
- `ExpositionJeu` reste le seul à toucher `Post Exposure`, s'il existe.
- Si l'un des deux autres systèmes n'est pas encore construit, prends des valeurs de test pour le grand soleil, et note-le.

### Les couches

Du plus loin au plus près :

```
espace  >  étoiles et Voie lactée  >  lune et soleil  >  air  >  voile haut  >  nuages  >  brume d'horizon  >  ville
```

| Couche | Comment | Mise à jour |
| --- | --- | --- |
| Air | Petites tables calculées par la carte graphique | 4 fois par seconde |
| Soleil, lune, étoiles | Vraies positions | À chaque image |
| Voile haut | Vraies photos de nuages fins, prises sur internet | Glisse à chaque image |
| Nuages | Volume calculé dans une image du ciel | Petit à petit, partie 4 |
| Brume d'horizon | Fondu avec le brouillard | À chaque image |

URP n'a ni ciel physique ni nuages en volume. On écrit donc ces deux parties. Tu peux t'inspirer de projets gratuits comme `UnityVolumetricCloudsURP` pour la **forme** des nuages, mais pas pour leur affichage : il recalcule tout à chaque image, ce qui coûte plus cher que la méthode de la partie 4.

## 2. L'air

Utilise la méthode publiée par **Sébastien Hillaire en 2020** (*A Scalable and Production Ready Sky and Atmosphere Rendering Technique*). Elle est connue, rapide, et ne dépend pas de la taille de l'écran.

| Table | Taille | Quand |
| --- | --- | --- |
| Lumière qui traverse l'air | 256 × 64 | Quand la poussière ou l'humidité change |
| Lumière qui rebondit dans l'air | 32 × 32 | Pareil |
| Couleur du ciel autour du joueur | 192 × 108 | 4 fois par seconde |

### Trois ingrédients

| Ingrédient | Hauteur typique | Ce qu'il donne |
| --- | --- | --- |
| **Molécules d'air** | 8 km | Le bleu du jour, le rouge des couchers |
| **Poussière et humidité** | 1,2 km | Le blanc autour du soleil, l'horizon laiteux |
| **Ozone** | De 10 à 40 km | **Le bleu profond de l'heure bleue.** Sans lui, le crépuscule devient jaunâtre : ne l'oublie pas |

Une valeur, `aerosols`, multiplie la poussière et l'humidité. Elle vaut 1 par temps clair et change avec le temps qu'il fait, partie 6. **C'est elle qui rend Tunis crédible :** en été, le ciel n'est jamais d'un bleu parfait jusqu'à l'horizon. Il blanchit sur les 10 derniers degrés, à cause de la mer et de la poussière.

### Ce qu'on doit voir dans la journée

| Moment | Ciel |
| --- | --- |
| **Midi** | Bleu profond au-dessus, blanc laiteux en bas |
| **Une heure avant le coucher** | Doré côté soleil, bleu gris en face |
| **Coucher** | Orange et rouge en bande basse. En face, une ceinture **rose**, avec une bande bleu sombre dessous : l'ombre de la Terre |
| **De 25 à 60 s réelles après** | L'heure bleue, tout est bleu, les lampes paraissent très orange |
| **Nuit** | Bleu presque noir, jamais noir pur, plus clair vers la ville |

- Tout ça doit sortir du calcul. **Ne peins pas ces couleurs à la main** : si la ceinture rose n'apparaît pas, c'est que le calcul est faux.
- Une heure de jeu dure 2 min 30. L'heure bleue, du coucher à la fin des lueurs utiles, dure donc environ **70 s réelles**. Personne ne doit la rater : c'est le plus beau moment du jeu.

## 3. Le soleil, la lune et les étoiles

### Les saisons, sans date

`METEO.md` interdit toute date à l'écran, et c'est l'histoire qui choisit la saison. Le calcul a pourtant besoin d'un jour de l'année : chaque saison en a donc **un seul, fixe et caché**.

| Saison | Jour caché | Lever | Coucher | Soleil à midi |
| --- | --- | --- | --- | --- |
| **Hiver** | 15 | 7 h 22 | 17 h 16 | 32° |
| **Printemps** | 105 | 5 h 46 | 18 h 52 | 63° |
| **Été** | 196 | 5 h 06 | 19 h 32 | 75° |
| **Automne** | 288 | 6 h 44 | 17 h 54 | 44° |

- `ChangerSaison` fait glisser ce jour de l'un à l'autre en deux jours de jeu, par le chemin le plus court : de 288 à 15, on passe par 365.
- L'application Météo affiche ces heures de lever et de coucher.
- Les formules de la course du soleil sont dans la partie 2 de `LUMIERE.md`.
- **Le nord est un réglage** de la scène. Il doit correspondre à la vraie carte : à La Goulette, le soleil se lève sur la mer.

### Le disque du soleil

- Vraie taille : **0,53°**. Ne l'agrandis pas : c'est le halo qui donne l'impression de grandeur, pas le disque.
- Il est un peu plus sombre sur les bords, et s'aplatit légèrement au ras de l'horizon.
- Le halo vient de `aerosols` : petit et net par temps clair, large et blanc en canicule, énorme et pâle dans le sable.
- **Dessine-le à part, jamais dans la matière de skybox.** Sinon, le ray tracing et les sondes compteraient le soleil deux fois.
- Un nuage qui passe devant le cache vraiment, avec un bord brillant.

### La lune

Un cycle dure **29,5 jours de jeu**. `ageLune` avance avec `HeureJeu` et se sauvegarde.

```
phase         = 360° × ageLune / 29.5
partEclairee  = (1 - cosinus(phase)) / 2
retard        = 24 h × ageLune / 29.5        (sur le soleil)
```

| Âge | Lune | Part éclairée | Où la voir |
| --- | --- | --- | --- |
| 0 | Nouvelle | 0 % | Nulle part |
| 3 | Fin croissant | 10 % | À l'ouest, juste après le coucher |
| 7,4 | Premier quartier | 50 % | Haute au coucher, se couche vers minuit |
| 14,8 | **Pleine** | 100 % | Se lève quand le soleil se couche |
| 22 | Dernier quartier | 50 % | Se lève vers minuit |

```
ascensionSoleil = 360° × (jour - 80) / 365
ascensionLune   = ascensionSoleil + phase
declinaisonLune = 23.44° × sinus(ascensionLune)
```

- La pleine lune d'hiver passe donc très haut (74°), celle d'été reste basse et dorée (32°). C'est vrai, et presque aucun jeu ne le fait.
- Taille réelle, 0,53°. Vraies photos de la NASA : cherche **CGI Moon Kit**.
- La partie sombre du croissant reste **à peine visible**, éclairée par la Terre.
- Près de l'horizon, elle devient orangée, comme le soleil. Elle se voit aussi le jour, très pâle.
- **Sa lumière :** 0,05 × `partEclairee`, et 0 si elle est couchée. Une nuit sans lune est donc vraiment plus sombre, et `Eclairement` le sait. La silhouette du joueur reste lisible à 10 m, comme prévu dans `LUMIERE.md`.
- La lumière directionnelle devient la lune entre -1° et -4° de soleil. Si la lune se lève plus tard, sa lumière monte doucement avec elle.
- `VerrouillerLune(age, raison)` permet à une mission de demander une pleine lune ou une nuit noire. Le changement se fait **en plein jour**, quand la lune est couchée ou très pâle.

### Les étoiles

De **vraies étoiles**, à leur vraie place, avec leur vraie couleur. Cherche un catalogue gratuit, **HYG** ou **Yale Bright Star**, et garde les 5 000 plus brillantes. La Voie lactée vient d'une vraie image de la NASA : **Deep Star Maps 2020**, version sans les étoiles brillantes.

```
angleCiel = 15° × (heure - 12.32) + 360° × (jour - 80) / 365
```

Le ciel tourne autour de l'étoile Polaire, à **37°** au-dessus du nord. Pour vérifier : en hiver, à 22 h, Orion est plein sud. En été, à la même heure, c'est le Scorpion, bas au-dessus de l'horizon sud.

**La ville les efface**, et c'est là que ça devient intéressant :

| Endroit | Étoiles visibles | Voie lactée |
| --- | --- | --- |
| Centre, rue éclairée | Une cinquantaine | Non |
| Quartier calme, toit | 300 environ | Non |
| Plage, port, au large | 1 500 environ | À peine |
| **Quartier en coupure de courant**, ciel dégagé | Toutes. Elles apparaissent peu à peu à partir de 30 s, en 20 s | **Oui** |

- La pleine lune en efface les deux tiers. La brume, la poussière et les nuages aussi, naturellement.
- Elles **scintillent** surtout près de l'horizon, presque pas au-dessus de la tête. Très léger.
- Chaque étoile est un petit point toujours net, jamais une image étirée. Un seul dessin pour toutes.
- **L'étoile du berger**, Vénus, brille à l'ouest pendant 1 h 30 après le coucher, un cycle de lune sur deux.

**La coupure de courant est le grand moment du ciel.** Un quartier s'éteint, et la Voie lactée apparaît pour la première fois. Des gens sortent sur les marches et lèvent la tête. Pendant une canicule, ceux qui dorment sur les toits la voient aussi. `CielMeteo` écoute seulement `ReseauElectrique` : il n'éteint jamais rien lui-même. S'il n'existe pas encore, un bouton du panneau de test le remplace.

## 4. Les nuages

### Une seule carte pour tout

`CarteNuages` est une image vue de dessus, de 16 km de côté, qui se répète. Elle dit où sont les nuages, leur type et leur épaisseur. Tout la lit :

- les **nuages** qu'on voit dans le ciel ;
- l'**ombre des nuages** dans la rue (le Light Cookie de `LUMIERE.md`) ;
- la part du soleil et de la lune qui est cachée ;
- l'endroit d'où partent les éclairs.

Quand un nuage passe devant le soleil, la rue s'assombrit **au même instant**. Sans carte commune, les deux seraient décalés, et tout le monde le verrait.

Elle glisse avec `VentMeteo`, à 1,5 fois la vitesse du vent au sol, dans la même direction que le linge et la fumée. Ce mouvement suit les secondes réelles, pas l'heure du jeu.

### Les calculer lentement

Les vrais nuages en volume coûtent cher parce qu'on les refait à chaque image. Or le joueur reste au sol : vus d'en bas, ils changent très peu.

1. Les nuages sont dessinés dans une **image ronde de tout le ciel**, et non sur l'écran.
2. Cette image est découpée en petits carreaux, calculés quelques-uns à la fois.
3. Quand elle est complète, elle remplace l'ancienne avec un fondu, et on recommence.
4. Entre deux, l'image est **décalée dans le sens du vent**, pour que rien ne saute.

| | Basse | Moyenne | Haute |
| --- | --- | --- | --- |
| Taille de l'image | 512 | 1 024 | 2 048 |
| Ciel complet refait en | 4 s | 2 s | 2 s |
| Pas de calcul par rayon | 24 | 40 | 64 |

L'image garde quatre informations séparées : lumière du soleil reçue, lumière du ciel reçue, épaisseur, transparence. **Les couleurs sont appliquées à chaque image**, pas enregistrées. Un éclair ou un coucher de soleil réagit donc tout de suite, même si la forme des nuages a deux secondes.

### Ce qui rend un nuage vrai

| Détail | Effet |
| --- | --- |
| **Base plate, sommet bourgeonnant** | Sans ça, on voit du coton |
| **Bord brillant** vers le soleil | Le liseré doré du soir |
| **Dessous gris**, plus sombre quand il est épais | Un nuage de pluie menace, un nuage de beau temps non |
| **Le sommet reste éclairé** après le coucher | Les nuages hauts rougissent les derniers |
| **Le bas s'éclaire en orange** la nuit | La ville se reflète dessous, partie 5 |
| **Le lointain se tasse** et pâlit | Le ciel paraît immense |

- La forme vient de bruits mathématiques en volume, calculés une fois au lancement. C'est un calcul de forme, comme une formule, et non une texture dessinée : la règle « ne fabrique pas de textures » de `CLAUDE.md` est respectée.
- Pour le **voile haut** (cirrus, traînées fines), prends de vraies photos de ciel gratuites, sans soleil visible.
- Compare toujours avec une vraie photo du même type de nuage, pas avec un autre jeu.

### Les types

| Type | Base | Épaisseur | Allure |
| --- | --- | --- | --- |
| **Beau temps** (cumulus) | 1 200 m | 300 à 800 m | Petites boules séparées, base plate |
| **Couche trouée** (stratocumulus) | 1 000 m | 400 m | Dalles grises, trouées de lumière |
| **Couvercle** (stratus) | 500 m | 400 m | Gris uni, sans relief |
| **Couche de pluie** (nimbostratus) | 600 m | 2 500 m | Sombre, bas déchiqueté qui défile vite |
| **Tour d'orage** (cumulonimbus) | 800 m | 9 000 m | Montagne sombre, sommet aplati en enclume |

## 5. L'horizon et la ville

### Fondre la ville dans le ciel

L'horizon trahit presque tous les ciels de jeu : une ligne nette, avec un immeuble gris devant un ciel bleu.

- À chaque image, la couleur du brouillard d'URP devient **la couleur du ciel à l'horizon, dans la direction où regarde la caméra**. Face au couchant, la brume est orange ; dos au soleil, elle est bleue.
- Lisse ce changement sur 0,3 s, pour qu'un demi-tour ne fasse pas de saut.
- Plus la visibilité est faible, plus la brume **monte** dans le ciel :

```
hauteurVoile = minimum(90°, 12000 / visibilite)
voile(angle) = 1 - passage(0, hauteurVoile, angle)
```

| Visibilité | Le voile monte jusqu'à | Exemple |
| --- | --- | --- |
| 10 km | 1,2° | Grand soleil |
| 3 km | 4° | Pluie fine |
| 1,2 km | 10° | Pluie |
| 500 m | 24° | Orage |
| 250 m | 48° | Brume, déluge |
| 150 m | 80° | Vent de sable |

Dans le sable, on ne distingue donc plus le ciel : on est **dedans**.

### La lueur de la ville

La nuit, Tunis éclaire son propre ciel. `LueurVille` fait un dôme orangé au-dessus de l'horizon, plus fort vers le centre.

| Ciel | Force de la lueur |
| --- | --- |
| Clair | 1 |
| Nuageux | 1,8 |
| Couvert, pluie | 3 : les nuages bas renvoient la lumière, la nuit devient **orange sale** |
| Sable | 2,5 |

- **Une nuit couverte en ville est plus claire qu'une nuit sans lune.** Vrai, et surprenant.
- Un quartier en coupure de courant retire sa part de lueur, dans **sa** direction. Depuis un toit, on voit un trou noir dans la ville. Un quartier qui a un groupe électrogène retrouve la sienne en 10 s.
- La direction du centre est un réglage de la scène. Avec la vraie carte, elle viendra des lampes elles-mêmes.

## 6. Le ciel de chaque temps

Ces douze lignes sont les onze temps de `METEO.md` et sa nuit de neige. `FicheCiel` complète chaque `FicheMeteo`. Le pourcentage de nuages, le vent et la visibilité viennent toujours de `EtatMeteo`.

| Temps | Nuages | Voile haut | `aerosols` | On doit se dire |
| --- | --- | --- | --- | --- |
| **Grand soleil** | Beau temps, rares | 10 % | 1 | « Il fait beau » |
| **Nuageux** | Beau temps, gros | 30 % | 1 | « Ça passe » |
| **Couvert** | Couche trouée, puis couvercle | – | 1,5 | « Il va peut-être pleuvoir » |
| **Brume** | Couvercle au ras du sol | 20 % | 3 | « On ne voit rien, mais il fait bleu au-dessus » |
| **Pluie fine** | Couvercle | – | 1,5 | « Ça va durer » |
| **Pluie** | Couche de pluie | – | 1,5 | « On rentre » |
| **Orage** | Tour d'orage | – | 1,5 | « Vite » |
| **Déluge** | Couche de pluie et tours | – | 2 | « Il fait nuit en plein jour » |
| **Vent fort** | Beau temps, déchirés, rapides | 40 %, étiré | 0,6 | « L'air est lavé » : le bleu le plus pur du jeu |
| **Vent de sable** | Cachés | – | 12, ocre | « On est sur une autre planète » |
| **Canicule** | Aucun | – | 4 | « Le ciel est blanc » |
| **Nuit de neige** | Couvercle bas | – | 1 | « Le ciel est tout près » |

Dans le sable, la poussière est **ocre** : elle absorbe le bleu. Le soleil devient un disque **pâle et légèrement bleuté**, qu'on peut regarder en face. C'est un vrai phénomène.

### Le passage d'un temps à l'autre

- Les durées de `METEO.md` s'appliquent : 60 s au minimum, 90 s pour un orage, 120 s pour le sable.
- **Un ciel ne fond pas d'une image à l'autre.** Les nouveaux nuages **arrivent du côté du vent** et traversent le ciel. Les anciens s'épaississent, se soudent ou se défont.
- Le ciel change **en premier**, avant le vent, la lumière et la pluie.

### Lire l'avenir

| Signe | Annonce | Combien de temps avant |
| --- | --- | --- |
| Voile haut, halo autour du soleil ou de la lune | Pluie | 6 h de jeu |
| Nuages de beau temps qui grossissent en hauteur | Orage | 3 h de jeu |
| **Une enclume blanche à l'horizon** | Orage | 1 h de jeu : elle approche vraiment |
| Horizon jaune au sud | Vent de sable | 1 h de jeu |
| Ciel rouge le soir, sans nuage à l'ouest | Beau temps demain | La veille |
| Étoiles qui scintillent beaucoup | Vent fort | Le soir d'avant |

Ces signes lisent le **vrai** calendrier de `CalendrierMeteo`. Ils ne mentent jamais, contrairement à l'application. C'est ce que regarde le pêcheur : il peut l'expliquer au joueur, une fois.

### Ce qu'on voit de loin

- **Rideaux de pluie :** des traînées grises sous un nuage lointain. On voit pleuvoir ailleurs avant d'être mouillé.
- **Mur de sable :** une masse ocre au sud, de 3° puis 30° de haut, qui avance jusqu'à avaler la rue.
- **Éclairs :** `Foudre` donne la position. Le nuage s'éclaire **de l'intérieur** pendant 0,15 s, dans sa zone seulement. De loin, on voit l'orage battre sans bruit au-dessus de la mer. Jamais plus de 3 flashs par seconde, et le réglage « éclairs réduits » s'applique.
- **Rayons entre les nuages :** le soir, sous une couche trouée. En Haute seulement.
- **Arc-en-ciel :** celui de `METEO.md`, toujours **à l'opposé du soleil**, à 42° autour de ce point. Impossible si le soleil est à plus de 42° de haut.

## 7. Les petits détails

Chacun est petit et peut être coupé seul.

- **Les avions.** L'aéroport est juste à côté. Un avion passe toutes les 3 à 8 min, plus rarement la nuit, avec ses feux qui clignotent et ses phares d'atterrissage visibles de loin. Aucun pendant un orage ou un vent de sable.
- **Les traînées blanches** des avions très hauts, qui s'élargissent et se défont en 2 min. Seulement quand le voile haut dépasse 20 %.
- **Une étoile filante** toutes les 10 min environ, seulement si on voit plus de 300 étoiles.
- **Le ciel dans les flaques.** Les sondes de `LUMIERE.md` et les flaques de `METEO.md` lisent le même ciel : après la pluie, on marche sur des nuages.
- **Le personnage lève les yeux** après 20 s sans bouger, si le ciel vaut le coup : coucher rouge, orage au loin, Voie lactée, neige.

## 8. Ce que le ciel éclaire

Le ciel ne fait pas que décorer : il donne la lumière d'ambiance de toute la ville.

- L'ambiance (ciel, horizon, sol) se lit dans les tables de la partie 2, **sans le disque du soleil**. Moyenne sur 8 directions, 4 fois par seconde.
- **Le ray tracing** remarque un changement de ciel seulement si une **propriété de la matière** change. À chaque mise à jour, écris donc une valeur `versionCiel` dans la matière.
- **Les sondes de reflet** se refont quand le ciel a vraiment changé : 5 % de lumière d'écart, ou un nouveau temps. Une à la fois, jamais plus d'une toutes les 2 s.
- Vérifie le coût du ray tracing quand le soleil bouge à chaque image. S'il monte, limite les mises à jour de l'environnement à 4 par seconde.

### Quand on attend avec Réveil

Le ciel défile, et c'est là qu'il est le plus beau. Pendant `AvancerJusqua` :

- les nuages passent à la taille 512 et se refont toutes les 0,25 s ;
- ils défilent 20 fois plus vite, étoiles et lune à la vitesse exacte de l'heure ;
- tout revient à la normale en 1 s, sans saut.

## 9. Le coût

| Poste, en 1920 × 1080 | Basse | Moyenne | Haute |
| --- | --- | --- | --- |
| Air et tables | 0,05 ms | 0,10 ms | 0,10 ms |
| Nuages, petit à petit | 0,15 ms | 0,35 ms | 0,75 ms |
| Affichage, étoiles, lune, voile | 0,10 ms | 0,15 ms | 0,20 ms |
| Rayons entre les nuages | 0 | 0 | 0,15 ms |
| **Total** | **0,3 ms** | **0,6 ms** | **1,2 ms** |

- Ce sont des **limites à ne pas dépasser**, pas des mesures. Mesure dans un jeu construit, sur le PC de test.
- L'objectif de `CLAUDE.md` passe avant tout : 60 images par seconde, même sur un PC modeste. Ces valeurs s'ajoutent à celles de la lumière et de la météo.
- Le ciel ne coûte rien là où un immeuble le cache : dessine-le **après** la ville.
- S'il dépasse, baisse dans cet ordre : pas de calcul, taille de l'image, puis durée entre deux ciels complets. Ne touche jamais à l'air.
- Aucune image ne doit coûter plus cher que les autres : répartis les carreaux également.

## Réglages du joueur

- Qualité du ciel : suit celle de la lumière, ou réglée à part.
- Éclairs réduits : celui de `METEO.md`.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `CielMeteo` | Service unique | Rassemble tout, donne le ciel aux autres systèmes |
| `Atmosphere` | Classe et shaders | Les trois tables, `aerosols`, l'ambiance |
| `Astres` | Classe C# sans Unity | Positions du soleil, de la lune et des étoiles |
| `Etoiles` | MonoBehaviour | Dessin des étoiles et de la Voie lactée |
| `CarteNuages` | Service | La carte vue de dessus, son glissement, l'ombre au sol |
| `NuagesCiel` | MonoBehaviour et shaders | L'image du ciel, carreau par carreau |
| `HorizonCiel` | MonoBehaviour | Couleur du brouillard, voile |
| `LueurVille` | MonoBehaviour | Dôme orangé, quartiers éteints |
| `PresagesCiel` | MonoBehaviour | Les signes avant le temps |
| `DetailsCiel` | MonoBehaviour | Avions, traînées, étoiles filantes |
| `FicheCiel` | ScriptableObject | Les valeurs d'un temps |
| `QualiteCiel` | ScriptableObject | Une par niveau de qualité |

- `Astres` se teste sans décor ni scène.
- **Sauvegarde :** `ageLune`, position de `CarteNuages`, et rien d'autre. Le reste se recalcule.

## Ordre de création

1. **`Astres`**, avec ses tests. Vérifie les heures du tableau des saisons avant de continuer.
2. **L'air.** Fais défiler une journée entière sans aucun nuage. Le coucher et l'heure bleue doivent déjà être beaux.
3. **L'horizon** et le brouillard. À partir d'ici, la ville et le ciel se fondent.
4. Le soleil, l'ambiance, puis les sondes et le ray tracing s'ils existent.
5. **`CarteNuages`**, avec l'ombre au sol, puis `NuagesCiel` : beau temps d'abord, puis les autres types.
6. **Les douze temps**, puis les passages de l'un à l'autre.
7. La lune, les étoiles, puis la lueur de la ville.
8. Orage : enclume, éclairs dans les nuages, rideaux de pluie. Puis le mur de sable.
9. Les signes, l'attente avec Réveil, puis les petits détails.
10. Les trois niveaux de qualité et la mesure du coût.

Teste dans la scène `Essai` et ajoute les éléments au fur et à mesure des besoins. Quelques blocs posés à 50, 200 et 1 000 m suffisent pour juger l'horizon.

Le panneau de test permet de choisir l'heure, la saison, le temps, l'âge de la lune et la lueur de la ville, et de couper chaque couche. Un bouton enregistre **12 images** du même endroit : une par temps, à 17 h, et la nuit de neige à 23 h. Un autre en enregistre 8 du même jour, toutes les 3 h. Quand une étape change l'image, regarde **celles qu'elle concerne** et compare-les à de vraies photos. Toute la série se vérifie une seule fois, à la fin.

## Tests

- [ ] Lever, coucher et hauteur à midi des quatre saisons : ceux du tableau, à 2 min et 1° près
- [ ] Une journée entière en accéléré : aucun saut de couleur, aucune bande visible dans les dégradés
- [ ] Au coucher, par temps clair, la ceinture rose apparaît **en face** du soleil sans avoir été peinte
- [ ] À l'heure bleue, le ciel au-dessus de la tête est bleu, ni jaune ni gris
- [ ] En tournant sur soi-même au coucher, le dernier immeuble se fond toujours dans l'horizon
- [ ] Quand un nuage cache le soleil, l'ombre arrive sur le joueur au même instant, à 0,5 s près
- [ ] Les nuages, le linge et la fumée vont dans la même direction
- [ ] Aucun carreau, aucune couture et aucun saut dans les nuages, même en les fixant pendant 5 min
- [ ] Le soleil n'est compté qu'une fois : couper son disque ne change pas la lumière de la rue
- [ ] Hiver, 22 h : Orion est au sud. L'étoile Polaire ne bouge pas de la nuit
- [ ] Pleine lune : elle se lève quand le soleil se couche, à 30 min près. Son côté éclairé regarde toujours le soleil
- [ ] Une nuit sans lune est mesurée plus sombre qu'une nuit de pleine lune
- [ ] Couper un quartier fait baisser la lueur dans sa direction et apparaître la Voie lactée
- [ ] Sur les 12 images, 5 personnes reconnaissent au moins 10 temps sans aucune aide
- [ ] Chaque signe est suivi du temps annoncé, à chaque fois
- [ ] Un éclair allume une partie du nuage, jamais tout le ciel
- [ ] Pas d'arc-en-ciel quand le soleil est à plus de 42°
- [ ] Vent de sable : le soleil se regarde en face, et on ne distingue plus l'horizon
- [ ] Aucune date, aucun mois et aucun âge de lune affichés au joueur
- [ ] Attendre 10 h avec Réveil : le ciel défile sans saut, et l'heure, la lune et les étoiles sont justes à la fin
- [ ] Sauvegarder puis recharger : même lune, mêmes nuages au même endroit
- [ ] Chaque niveau de qualité tient son budget, et aucune image ne dépasse la moyenne du ciel de plus de 0,3 ms

## À ne pas faire maintenant

- Traverser les nuages ou voler : ils sont faits pour être vus d'en bas
- La mer et ses reflets
- Les éclipses
- Les oiseaux, sauf ceux de `METEO.md`

## À régler en jouant

Commence par un ciel vide, à 18 h, en été : si tu n'as pas envie de t'arrêter pour regarder, l'air est mal réglé, et aucun nuage ne le sauvera. Ensuite, `aerosols` : trop bas, on se croirait en montagne ; trop haut, dans une ville polluée. Tunis est entre les deux, avec un horizon blanc. Enfin, les nuages : si on les remarque tout le temps, il y en a trop. On doit les oublier, puis lever la tête et être surpris.
