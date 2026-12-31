# Tunis Noir : la lumière

Ce fichier décrit toute la lumière du jeu : le soleil, les ombres, la lumière qui rebondit (ray tracing), les reflets, les lampes de la ville, l'air, et ce que la lumière change pour le joueur et les PNJ.

- Regarde d'abord ce qui existe déjà : version d'Unity, fichiers de réglage URP, volumes, lumières de la scène, `HeureJeu`, `Meteo`, `FeuxVehicule`, `LumieresNuit`, `LumiereConduite`.
- `METEO.md` décide du temps, de la visibilité et de la force de la lumière selon le temps : ses valeurs remplacent celles d'ici. `CIEL.md` décide de ce qu'on voit dans le ciel, et du jour caché de chaque saison.
- Le code doit pouvoir servir à toute la ville et à tous les véhicules. Une lampe se règle dans une fiche, pas dans le code.

## L'idée

La lumière de Tunis, c'est quatre choses. Tout le budget va là.

| Moment | Ce qu'on doit voir |
| --- | --- |
| **Plein jour** | Un soleil dur, des ombres nettes, et des murs blancs qui éclairent la ruelle d'en face |
| **Fin de journée** | Des ombres très longues, la poussière dorée, un côté de la rue qui s'éteint avant l'autre |
| **Nuit** | Des flaques orange sous les lampadaires, le blanc froid des épiceries, et du **vrai noir** entre les deux |
| **Intérieur** | Une seule fenêtre qui éclaire toute la pièce |

Un effet qui ne sert aucune de ces quatre images ne vaut pas son prix.

## 1. Les rayons : lesquels, et pour quoi

Le jeu lance quatre sortes de rayons. Ils n'ont ni le même coût, ni le même rôle.

| Rayons | À quoi ils servent | Coût |
| --- | --- | --- |
| **Ray tracing** (rebonds) | La lumière du soleil et des lampes rebondit sur les murs | Élevé, partie 4 |
| **Rayons dans l'image** (reflets) | Carrosseries, vitrines, carrelage | Moyen, partie 5 |
| **Rayons dans l'image** (contact) | L'ombre fine sous les objets et dans les coins | Faible, partie 3 |
| **Raycasts** du moteur physique | Savoir si le joueur est dans la lumière ou dans l'ombre | Presque rien, partie 9 |

Pas de ray tracing pour les ombres ni pour les reflets : le gain se voit peu, et le prix double.

### La version d'Unity

Lis `ProjectSettings/ProjectVersion.txt` avant tout.

| Version | Ce que tu fais |
| --- | --- |
| **6000.7 ou plus** | Tout ce fichier |
| **6000.3 à 6000.6** | Tout, **sauf** la partie 4 et les reflets dans l'image de la partie 5. Ils n'existent pas dans ces versions d'URP |

- **Ne change jamais la version toi-même.** Toute l'équipe doit avoir la même : c'est à elle de décider. Écris simplement dans ton compte rendu ce qui attend la 6.7.
- N'installe aucune extension pour remplacer ce qui manque, et ne passe pas à HDRP.
- Écris le code de façon que ces deux parties s'activent ensuite sans rien réécrire. Une classe `CapacitesRendu` dit ce qui est disponible, et le reste du code ne pose la question qu'à elle.

### Les réglages de base

- Rendu en **Forward+** : aucune limite de lampes par objet, 256 lampes visibles au maximum par caméra.
- Image en **HDR**, espace de couleur **Linear**.
- **DirectX 12** en premier sous Windows : c'est la seule interface où Unity utilise les cartes prévues pour le ray tracing.

## 2. Le soleil et le ciel

### Sa vraie course

Le soleil suit celle de Tunis, à 36,8° de latitude. `jour` va de 1 à 365, et `heure` est l'heure de la montre.

```
declinaison = 23.44 × sinus(360° × (284 + jour) / 365)
angleHoraire = 15° × (heure - 12.32)
hauteur = arcsinus(sin(36.8°) × sin(declinaison) + cos(36.8°) × cos(declinaison) × cos(angleHoraire))
```

À Tunis, le soleil est au plus haut vers 12 h 19, d'où le 12,32.

| Date | Lever | Coucher | Hauteur à midi |
| --- | --- | --- | --- |
| 21 mars | 6 h 16 | 18 h 22 | 53° |
| 21 juin | 4 h 59 | 19 h 40 | 77° |
| 21 décembre | 7 h 30 | 17 h 08 | 30° |

- L'heure vient de `HeureJeu`, et d'elle seule. Une journée dure une heure réelle : le soleil tourne donc de 0,1° par seconde.
- Le soleil bouge à chaque image. Le ciel, l'ambiance et les couleurs se mettent à jour **4 fois par seconde**, ça suffit.
- L'application Météo du téléphone affiche ces mêmes heures de lever et de coucher.

### Sa couleur et sa force

Valeurs de départ, avec un passage doux entre deux lignes :

| Hauteur du soleil | Force | Couleur | Ciel |
| --- | --- | --- | --- |
| Plus de 40° | 2,0 | 5 800 K, presque blanc | Bleu profond en haut, blanchâtre à l'horizon |
| 20° | 1,6 | 5 000 K | Bleu |
| 8° | 1,0 | 3 600 K, doré | Orangé du côté du soleil |
| 2° | 0,4 | 2 400 K, rouge orangé | Rose, puis violet en face |
| -1° | 0 | – | Bleu foncé |
| Moins de -8° | Lune : 0,05 | 7 500 K | Presque noir, orangé vers la ville |

- **Une seule lumière directionnelle.** Elle devient la lune quand le soleil est à 0, entre -1° et -4° : personne ne voit le changement de côté.
- Le ciel change par les **propriétés de sa matière**, jamais seulement par le temps qui passe dans le shader. Sinon, le ray tracing ne voit pas le changement.
- N'utilise pas une photo de ciel avec un soleil déjà dessiné dedans : il éclairerait deux fois.

### La météo

`Meteo` donne le temps qu'il fait, et la lumière suit en 30 s.

| Temps | Soleil | Ombres | Ciel |
| --- | --- | --- | --- |
| Grand soleil | × 1 | Nettes | Normal |
| Nuages épars | × 1, avec ombres de nuages | Nettes | Quelques nuages |
| Couvert | × 0,25 | Très douces | Gris clair, ambiance × 1,3 |
| Vent de sable | × 0,4 | Presque effacées | Ocre, voir partie 7 |

**Les ombres de nuages :** une image douce de nuages, posée sur le soleil avec un **Light Cookie**, qui glisse à la vitesse du vent. Toute la rue s'assombrit pendant 5 à 10 s, puis se rallume. C'est un des effets les moins chers et les plus vivants de ce fichier.

## 3. Les ombres

### Celles du soleil

| | Basse | Moyenne | Haute |
| --- | --- | --- | --- |
| Distance | 60 m | 100 m | 150 m |
| Cascades | 2 | 4 | 4 |
| Taille de l'image d'ombre | 2 048 | 2 048 | 4 096 |
| Bords doux | Faible | Moyen | Élevé |

- À 10° de hauteur, un mur de 6 m projette une ombre de **34 m**. Un immeuble hors de l'image doit donc continuer à projeter la sienne.
- Les objets de moins de 30 cm ne projettent plus d'ombre au-delà de 25 m.
- Au-delà de 40 m, un PNJ ou une voiture projette l'ombre de sa version allégée.
- La fin de la distance s'efface sur les 15 derniers mètres, sans ligne visible.

### Le contact

Ce qui « pose » les objets au sol : le dessous des voitures, les pieds, les coins de mur.

- Unity 6.7 : **Ground Truth Ambient Occlusion**. Avant : **Screen Space Ambient Occlusion**.
- Rayon de 0,4 m, intensité modérée. Un trait noir autour des personnages veut dire que c'est trop fort.

## 4. La lumière qui rebondit : le ray tracing

C'est la partie qui change le plus l'image. L'effet s'appelle **Surface Cache Global Illumination**, dans URP à partir de la 6.7. Il lance des rayons depuis les surfaces, garde le résultat en mémoire et le répartit sur l'image. Rien n'est précalculé : on peut déplacer un mur, l'heure ou une lampe.

**Il marche aussi sans carte RTX,** par un calcul plus lent. Sur une carte prévue pour ça, il est bien plus rapide.

### Ce qu'on doit voir

- Un mur blanc au soleil éclaire toute la ruelle à l'ombre.
- Un store rouge teinte légèrement le mur et les visages dessous.
- Ouvrir la porte d'une pièce sombre l'éclaire jusqu'au fond.
- La nuit, les phares sur une façade éclairent aussi le trottoir d'en face.

### L'installer

1. Coupe **Static Batching** pour tout le projet : l'effet ne le supporte pas.
2. Mets **Default Mesh Buffer Target** sur **Raw**, dans les réglages graphiques.
3. Ajoute la Renderer Feature, puis la fonction au volume global.

### Le régler

| Réglage | Basse | Moyenne | Haute |
| --- | --- | --- | --- |
| State | **Disabled** | Enabled | Enabled |
| Quality | – | Medium | High |
| Zone couverte (`Size`) | – | 80 m | 120 m |
| Cascade Count | – | 4 | 4 |
| Distance Fallback | – | Oui | Oui |

- Choisis `Quality` **en premier** : elle remplace les autres valeurs.
- Vise des cases de 0,25 à 0,5 m autour du joueur, visibles dans le Rendering Debugger.
- Pour le couper, utilise **State**. Avec Intensity à 0, l'effet ne se voit plus mais coûte presque autant.
- Si la qualité Medium dépasse le budget sur le PC de test, passe à Low avant de toucher au reste.

### Les pièges

| Problème | Solution |
| --- | --- |
| La lumière traverse un mur | Murs d'au moins **20 cm** d'épaisseur, jamais un simple plan |
| Le feuillage bloque la lumière comme un mur plein | Exclus-le avec Rendering Layer Mask |
| Des surfaces noires en roulant vite | Augmente Defrag Count, puis réduis la zone |
| Les vitres et les fumées ne reçoivent pas les rebonds | Normal : elles utilisent l'ambiance de la partie 2, garde-la donc réglée |
| Les personnages reçoivent les rebonds, mais n'en renvoient pas | Normal, et ça ne se voit pas |
| Le temps accéléré du réveil laisse des traînées de lumière | Baisse Temporal Smoothing pendant `AvancerJusqua`, puis remets-le |
| Beaucoup de lampes font monter le coût | **8 lampes** au maximum comptent pour les rebonds : les plus fortes de la partie 6 |

Pour cette limite de 8, vérifie dans la documentation de la version installée comment exclure une lampe des rebonds. S'il n'y a aucun moyen, réduis le nombre de lampes réelles jusqu'à tenir le budget, et note-le.

### Sans ray tracing

En qualité Basse, ou avant la 6.7, la lumière indirecte vient de trois couleurs : ciel, horizon et sol. Le sol reprend la teinte claire des murs, avec 60 % de la force du ciel.

`ZoneInterieure` évite les pièces trop claires : une boîte posée dans chaque intérieur, qui descend l'ambiance à **15 %**, avec un passage doux de 1,5 m à la porte.

**Ne précalcule pas la lumière de la ville** (lightmaps ou Adaptive Probe Volumes). La carte va changer sans arrêt, et tout serait à refaire à chaque rue.

## 5. Les reflets

Du moins cher au plus cher :

1. **Sondes de reflet fixes :** une par rue ou place, une par intérieur. Mises à jour quand le moment de la journée change, une à la fois, jamais toutes ensemble.
2. **La sonde de la voiture :** une seule, qui suit celle du joueur. 128 pixels, **une face par image**, seulement les immeubles et les lampes à moins de 60 m. Les lampadaires glissent alors vraiment sur le capot. Coupée à pied et en qualité Basse.
3. **Reflets dans l'image** (Screen Space Reflection, à partir de la 6.7) : préréglage **Balanced** en Moyenne, le suivant en Haute, coupés en Basse.

- Seules les matières lisses en profitent : `Minimum Smoothness` à 0,6. Un mur ou du bitume sec ne reflète rien.
- Les reflets dans l'image ignorent ce qui est hors de l'écran. Les sondes bouchent les trous : ne les enlève pas.

## 6. Les lampes de la ville

Une ville de nuit compte des centaines de lampes, et la carte graphique ne peut pas toutes les calculer. Il y a donc **trois niveaux** de lampe.

| Niveau | Ce que c'est | Distance |
| --- | --- | --- |
| **Vraie** | Une lumière d'Unity, qui éclaire tout | Les mieux notées |
| **Simulée** | L'ampoule brille, un halo, et une tache claire posée au sol | Jusqu'à 150 m |
| **Lointaine** | Un simple point lumineux | Au-delà |

### Qui a droit à une vraie lumière

Quatre fois par seconde, `GestionnaireLampes` note chaque lampe allumée :

```
note = force × portee / maximum(distance, 5)
```

| Exemple | Note |
| --- | --- |
| Lampadaire (force 1, portée 15) à 10 m | 1,50 |
| Le même à 60 m | 0,25 |
| Enseigne (force 0,4, portée 6) à 8 m | 0,30 |

Les meilleures notes gagnent. Divise la note par 3 pour une lampe hors de l'image, et ajoute 20 % à celles qui sont déjà vraies, sinon elles clignotent entre deux niveaux. Passage d'un niveau à l'autre en 0,5 s.

| | Basse | Moyenne | Haute |
| --- | --- | --- | --- |
| Vraies lumières | 16 | 32 | 64 |
| Dont avec ombres | 2 | 4 | 6 |

- Les phares du joueur et la lampe du téléphone sont **toujours** vrais, et leurs ombres sont comptées en premier.
- `LumieresNuit` et `FeuxVehicule` demandent désormais leurs lumières à `GestionnaireLampes`. Leurs propres limites restent valables, à l'intérieur de ce total.
- Une seule réserve de lumières, réutilisées. On n'en crée jamais en jouant.

### Les types

| Lampe | Couleur | Portée | Particularité |
| --- | --- | --- | --- |
| **Lampadaire ancien** | 2 000 K, orange | 15 m | Met 40 s à chauffer, du rose sombre à l'orange |
| **Lampadaire récent** | 4 000 K, blanc | 18 m | S'allume d'un coup |
| **Épicerie, taxiphone** | 5 500 K, néon froid | 8 m | Un léger tremblement, jamais plus de 3 fois par seconde |
| **Café** | 2 700 K | 8 m | La télé ajoute du bleu qui change avec l'image |
| **Enseigne** | La sienne | 6 m | Une seule grande surface lumineuse, pas cent petites |
| **Fenêtre** | 2 700 à 5 000 K | Aucune | Jamais une vraie lumière |
| **Phare ancien / récent** | 3 200 / 5 500 K | 40 m | Voir `VIE_DE_LA_VOITURE.md` |

### Quand elles s'allument

- **Lampadaires :** quand le soleil passe sous -2°. Chacun a son décalage, jusqu'à 15 s réelles, tiré de son nombre personnel. La rue s'allume donc par morceaux.
- Un sur 25 est éteint, un sur 60 hésite. **Toujours les mêmes :** on finit par connaître le coin sombre.
- **Commerces :** selon leurs horaires.
- **Fenêtres :** un seul shader pour toute la façade. Chaque fenêtre a son heure de coucher et de lever. À 21 h, environ 60 % sont allumées ; à 1 h, 10 % ; à 5 h, 15 %.

### Casser une lampe

Une balle ou une pierre sur une ampoule l'éteint pour **3 jours de jeu**. Le coin devient vraiment sombre, et la partie 9 en tient compte. Envoie `LampeCassee` avec la position : les PNJ proches lèvent la tête, et un habitant s'en plaint le lendemain.

### La lumière arrive avant

On voit la lumière d'un véhicule sur les murs **avant** de voir le véhicule. C'est l'annonce la plus naturelle du jeu.

- **Les phares au coin de la rue.** Pour chaque voiture à moins de 60 m, phares allumés, un rayon part vers l'avant. S'il touche un mur que la caméra voit, ce phare devient une vraie lumière avec ombres, même si la voiture est encore cachée. Sa note n'est donc pas divisée par 3.
- **Le gyrophare.** Une lumière bleue tourne sur les façades, portée de 25 m, **un tour par seconde**. Elle passe **avant** la sirène : environ 3 s d'avance, le temps que la voiture arrive au coin.
- Deux gyrophares réels au maximum. Les autres brillent sans éclairer.
- C'est un des signes qu'on est recherché, à la place des étoiles. Il ne ment jamais : une lueur bleue veut toujours dire qu'une voiture de police est vraiment là.
- **La police peut être discrète.** Pour une arrestation préparée, elle arrive gyrophare éteint. Seuls ses phares la trahissent.
- En plein jour, l'effet est presque invisible : la sirène prend le relais.

## 7. L'air

### La brume

Utilise le brouillard d'URP en mode **Exponential Squared**, avec la couleur du ciel à l'horizon.

```
densite = 1.978 / visibilite      (visibilité en mètres, il reste alors 2 % de l'image)
```

| Situation | Visibilité | Densité |
| --- | --- | --- |
| Temps clair | 8 000 m | 0,00025 |
| Canicule, fin de journée | 3 000 m | 0,00066 |
| Brume du matin au port | 1 500 m | 0,00132 |
| **Vent de sable** | 300 m | 0,00659 |

La brume **éclaircit et décolore** ce qui est loin : c'est elle qui donne sa taille à la ville. Un immeuble à 1 km ne doit jamais être aussi contrasté qu'un immeuble à 50 m.

Pendant un vent de sable, on voit encore 90 % de l'image à 50 m, mais seulement 38 % à 150 m. Tout devient ocre, et les lampadaires s'allument en plein jour.

### Les rayons visibles

Le vrai brouillard en volume coûte trop cher ici. On triche avec des **cônes transparents**, qui s'effacent près de la caméra et contre les murs.

| Où | Quand |
| --- | --- |
| Phares | La nuit, plus forts dans la brume ou le sable |
| Lampadaires anciens | La nuit, à peine visibles |
| Fenêtre, porte, trou dans une tôle | Le jour, en intérieur, avec quelques grains de poussière |
| Ruelle couverte du souk | Vers midi, quand le soleil passe entre les planches |

- **Reflets d'objectif** (Lens Flare) : le soleil et les pleins phares de face seulement, très légers. Ils disparaissent dès que la source est cachée.
- 12 cônes au maximum, celui du phare compris. Force de 0,05 à 0,15 : on doit les deviner.
- **Persiennes et moucharabiehs :** une image à trous dans la lampe (Light Cookie) dessine leur motif au sol, sans aucun rayon de plus.

## 8. L'exposition et les couleurs

URP n'a pas de réglage automatique de la luminosité. Un seul script, `ExpositionJeu`, possède donc `Post Exposure`, et **aucun autre n'y touche**.

```
exposition = base + lieu + yeux + reglageJoueur
```

| Terme | Valeur |
| --- | --- |
| `base` | 0 le jour, +0,6 au crépuscule, +1,0 la nuit |
| `lieu` | +0,8 dans un intérieur sombre, avec `ZoneInterieure` |
| `yeux` | De -1,2 à +1,2 : c'est l'adaptation de `VIE_DE_LA_VOITURE.md`, qui passe maintenant par ici |

- L'adaptation sert aussi **à pied** : sortir d'une ruelle sombre éblouit un court instant.
- **Tonemapping :** AgX à partir de la 6.7, sinon Neutral. Un seul pour tout le jeu.
- **Bloom :** seuil de 1,1, intensité de 0,25. Seuls les lampes, le soleil et ses reflets brillent, jamais un mur blanc.
- **Mur blanc à midi :** il doit garder sa matière. S'il devient une tache blanche, baisse la force du soleil, pas l'exposition.
- **Pas de filtre jaune** sur toute l'image. La chaleur vient du soleil et des murs, et l'ombre reste **bleutée**.
- **Nuit :** on distingue toujours une silhouette à 10 m, même sans lampe.

## 9. La lumière compte dans le jeu

C'est ici que servent les **raycasts**. La même mesure sert à tout, et elle ne coûte presque rien.

### Mesurer

Cinq fois par seconde, `Eclairement` donne au joueur une valeur de 0 (noir) à 1 (plein jour) :

```
eclairement = minimum(1, ambiance + soleil × partSoleil + lampes)
```

- **`ambiance` :** 0,5 en plein jour, 0,05 la nuit. Multipliée par 0,15 dans une `ZoneInterieure`.
- **`partSoleil` :** 3 rayons vers le soleil, depuis la tête, le torse et les genoux. La part qui passe va de 0 à 1.
- **`soleil` :** la force de la partie 2 divisée par 2.
- **`lampes` :** les 4 vraies lampes les mieux notées, avec un rayon chacune. Si rien ne le bloque, ajoute `force × (1 - distance / portee)²`.

Utilise `RaycastCommand` pour tout lancer d'un coup. Cela fait 7 rayons par mesure, pas plus.

### Ce que ça change

| Système | Effet |
| --- | --- |
| **Être reconnu** | Distance × `(0.4 + 0.6 × eclairement)`. **Remplace** la division par 2 de la nuit dans `LA_RUE_REAGIT.md`, ne cumule pas |
| **Témoins** | Certitude × le même facteur |
| **Gardes** | Même facteur sur leur distance de vue. La lampe du téléphone allumée l'annule : le joueur se voit à 40 m |
| **Sortir du noir** | Un PNJ qui passe de l'ombre au soleil plisse les yeux 1 s |

Pour quelqu'un du quartier, qui te reconnaît à 12 m : 12 m au soleil, 8,4 m à mi-lumière, **5,2 m** dans le noir. S'arrêter sous un lampadaire ou à côté devient un choix.

Aucune jauge à l'écran : le joueur le voit déjà dans l'image.

### Ton ombre te trahit

Au soleil bas, l'ombre dépasse du mur avant le personnage.

```
longueurOmbre = taille / tangente(hauteurSoleil)
```

Pour une personne de 1,75 m : 2,5 m d'ombre à 35°, 4,8 m à 20°, **9,9 m** à 10°.

1. Un rayon part de la tête, à l'opposé du soleil. Là où il touche un mur ou le sol, c'est l'ombre de la tête. Un deuxième part du bassin.
2. Un garde à moins de 15 m la remarque s'il voit l'un de ces deux points, **sans** voir le joueur.
3. Après 1 s, il s'arrête, regarde l'ombre, puis vient vérifier. Il sait que quelqu'un est là, pas **qui** : aucune identification possible.

- Valable seulement si `partSoleil` dépasse 0,5 et si l'ombre mesure au moins 2,5 m.
- La nuit, même règle avec la vraie lampe la plus forte à moins de 6 m, dans le dos du joueur.
- Il n'y réagit pas dans une rue passante : au-delà de 4 personnes à moins de 10 m, une ombre de plus ne veut rien dire.
- **Ça marche dans les deux sens.** L'ombre d'un ennemi caché est visible aussi. Ne la cache jamais. Seul un rival **rusé** évite de se poster dos au soleil.
- Un seul calcul pour le joueur, partagé par tous les gardes, cinq fois par seconde.

### Éblouir quelqu'un

| Source | Distance | Condition |
| --- | --- | --- |
| Pleins phares | 30 m | `eclairement` de la personne sous 0,3 |
| Lampe du téléphone | 5 m | Pareil |
| **Soleil dans le dos** | Sans limite | Soleil entre 2° et 20°, sans obstacle |

La personne doit regarder vers la lumière, à moins de 30° pour une lampe et de 20° pour le soleil.

- Elle lève la main ou plisse les yeux pendant **2 s**. Son bloom est multiplié par **1,5**, et elle ne reconnaît personne.
- Face au soleil, l'effet dure tant qu'elle regarde dans cette direction, et elle cherche à se décaler.
- Après un éblouissement par une lampe, elle y est insensible pendant 6 s. On ne peut donc pas la bloquer.
- Pour une lampe tenue à moins de 5 m, garde la suite de `TELEPHONE.md` : elle s'énerve.
- **Un conducteur** en face ralentit et répond par un appel de phares. Il ne quitte jamais la route.
- **Le joueur aussi** peut être ébloui : utilise l'effet de `VIE_DE_LA_VOITURE.md`, sans changer sa précision.

### Le disjoncteur

Chaque immeuble a son compteur, dans l'entrée ou sur la façade. `CompteurElectrique` connaît toutes les lampes et les fenêtres de cet immeuble.

1. Le joueur s'approche et maintient le bouton d'action 1 s. Un claquement, et tout s'éteint.
2. Des voix : « Encore ? » Selon l'heure, quelqu'un se met en route après **20 à 60 s**, avec une lampe.
3. Il remet le courant, regarde autour de lui et remonte.

| Combien de fois, la même nuit | Réaction |
| --- | --- |
| 1 | Il râle et remonte |
| 2 | Il attend 30 s en bas, à écouter |
| 3 | Il reste devant le compteur, un manche à la main, ou il appelle la police |

- La personne qui descend est un vrai habitant : elle peut reconnaître le joueur, avec l'éclairement du moment.
- Un commerce éteint ferme son rideau s'il reste plus de 2 minutes réelles sans courant.
- Immeuble vide : rien ne se passe, et tout reste éteint.
- Il passe par `ReseauElectrique`, avec une demande pour **un seul immeuble**. Si ce service de `METEO_2.md` n'existe pas encore, crée seulement cette fonction. Aucun autre script n'éteint les lumières de la ville.
- Pendant une coupure de quartier, le compteur ne fait plus rien.
- L'éclairage public ne dépend d'aucun immeuble : pour lui, il faut casser la lampe.

### Les gens cherchent l'ombre

Quand il fait plus de 30 °C, les PNJ marchent du côté **ombragé** de la rue, les vieux déplacent leur chaise, et les chats dorment sous les voitures.

- Pour chaque trottoir, 5 points lancent un rayon vers le soleil, toutes les 30 s. Un résultat par trottoir, partagé par tous.
- Un PNJ change de côté s'il gagne au moins 40 % d'ombre et si la traversée n'allonge pas trop son trajet.
- En hiver, sous 14 °C, c'est l'inverse : ils cherchent le soleil.

## 10. Les moments

Chacun est petit, indépendant, et peut être coupé seul.

- **La coupure de courant.** `METEO.md` décide quand elle arrive et combien de temps elle dure, `METEO_2.md` décrit ce qu'on vit. Ici, une seule chose : `GestionnaireLampes` éteint et rallume les lampes d'un quartier quand `ReseauElectrique` le dit.
- **La rue de mariage.** Des guirlandes au-dessus de la chaussée, une seule vraie lumière chaude tous les 10 m.
- **Le bleu de la télé.** Un soir de match, le même bleu change au même instant dans tous les cafés et toutes les fenêtres de la rue.
- **Les yeux des chats.** Ils brillent dans les phares ou la lampe, quand le chat regarde la lumière.
- **Le port la nuit.** Le phare de La Goulette balaie la ville, un passage toutes les **10 s** : un long cône pâle, et une lueur très faible sur les toits. Ce n'est jamais une vraie lumière. Au large, les lamparos des pêcheurs font une ligne de 8 à 15 points qui bougent à peine. Ils partent au coucher du soleil, rentrent avant l'aube, et restent au port quand la mer est agitée dans `Meteo`.
- **L'orage au loin.** Un éclair allume le ciel et les façades 0,15 s, puis le tonnerre arrive : 3 s par kilomètre. Deux éclairs au maximum par seconde.

## 11. La qualité et le budget

| Poste, en 1920 × 1080 | Basse | Moyenne | Haute |
| --- | --- | --- | --- |
| Ombres du soleil | 1,2 ms | 1,5 ms | 2,0 ms |
| Lampes et leurs ombres | 0,6 ms | 1,0 ms | 1,3 ms |
| Rebonds (ray tracing) | 0 | 1,5 ms | 2,0 ms |
| Reflets | 0 | 0,8 ms | 1,2 ms |
| Contact | 0,4 ms | 0,4 ms | 0,6 ms |
| Air, halos, cônes | 0,3 ms | 0,5 ms | 0,7 ms |
| **Total** | **2,5 ms** | **5,7 ms** | **7,8 ms** |

L'objectif de `CLAUDE.md` est de **60 images par seconde, même sur un PC modeste**, soit 16,7 ms par image pour tout le jeu. Ce sont des **limites à ne pas dépasser**, pas des mesures : mesure sur le PC de test, dans un jeu construit, pas dans l'éditeur, **sans** la réduction de taille de la partie 12. Ce qu'elle fait gagner vient en plus.

Au premier lancement, le jeu choisit seul :

- **Haute** si `SystemInfo.supportsRayTracing` répond oui et que 20 s de scène de nuit tiennent 75 images par seconde, donc avec de la marge ;
- **Moyenne** si elles en tiennent 60 ;
- **Basse** sinon, avec la réduction de taille de la partie 12 jusqu'à retrouver 60.

Quand le budget est dépassé, coupe dans cet ordre : taille de l'image jusqu'à 50 %, cônes, reflets dans l'image, nombre de lampes, qualité des rebonds. **Les ombres du soleil partent en dernier.**

### Réglages du joueur

- Qualité de la lumière : Basse, Moyenne, Haute ou Automatique.
- Ray tracing, reflets : oui ou non, séparément.
- Reconstruction de l'image : Automatique, taille choisie, ou coupée.
- Luminosité, avec une image de contrôle : « ce chat doit être à peine visible ».
- Lumières qui clignotent : normales ou fixes.

## 12. Gagner des images par seconde

Ces trois techniques paient le reste du fichier. Mesure chacune **avec et sans**, et garde seulement ce qui fait vraiment gagner.

### Moins de pixels, puis reconstruire

Le jeu calcule une image plus petite, et Unity reconstruit la taille normale.

| | Basse | Moyenne | Haute |
| --- | --- | --- | --- |
| Taille calculée (`Render Scale`) | 60 % | 67 % | 77 % |
| Part des pixels à calculer | 36 % | **45 %** | 59 % |
| En 1920 × 1080 | 1152 × 648 | 1286 × 724 | 1478 × 832 |

- **STP** partout. DLSS en option, sur carte RTX et à partir de la 6.7. Ces techniques lissent aussi les bords : coupe le MSAA.
- L'interface et le téléphone agrandi restent toujours en pleine taille.
- **La taille s'adapte.** Si la moyenne sur 1 s dépasse la durée voulue de 10 %, baisse de 5 points. Si elle est 15 % en dessous pendant 5 s, remonte de 5. Un changement toutes les 2 s au plus, jamais sous 50 %, jamais au-dessus de la valeur du niveau.
- Si la carte graphique n'est pas en cause, ne baisse rien : ça ne servirait à rien. Compare d'abord le temps du processeur et celui de la carte.

**Le piège : les traînées.** La reconstruction utilise le mouvement de chaque objet. Or `FLOU_DE_VITESSE.md` met la voiture du joueur en **Force No Motion**, ce qui cache son mouvement. Vérifie donc sa silhouette quand la caméra tourne. S'il y a des traînées, repasse la voiture en **Per Object Motion** dès que la caméra tourne à plus de 30° par seconde, puis reviens au réglage d'avant.

### Des ombres simplifiées

- Chaque immeuble a une version très simple, réglée sur **Shadows Only**, et son vrai modèle ne projette plus d'ombre. 500 triangles au maximum, avec des murs d'au moins 20 cm.
- Un outil la crée à partir de la version la plus légère du modèle. Il signale celles dont la silhouette s'écarte de plus de 15 cm.
- Garde le vrai modèle pour les balcons, les stores et les escaliers : leur ombre se voit.
- Pour le ray tracing, un seul des deux doit compter, jamais les deux ensemble. Règle-le avec Rendering Layer Mask.

### La carte graphique fait le tri

Active **GPU Resident Drawer** et **GPU Occlusion Culling**. Le premier dessine la ville par gros paquets, le second ignore ce qui est caché derrière un immeuble.

- Il faut Forward+, le **SRP Batcher** actif, et **BatchRendererGroup Variants** sur **Keep All**. La construction du jeu devient plus longue : c'est normal.
- Il soulage le **processeur**, mais charge un peu plus la carte graphique. Si c'est elle qui limite déjà le jeu, il peut ralentir : garde-le seulement si la mesure est bonne.
- Pour exclure un objet, ajoute-lui **Disallow GPU Driven Rendering**.
- Un objet qui utilise un `MaterialPropertyBlock` sort du système. Pour les variations (saleté, fenêtres allumées), utilise plutôt la valeur par objet `SetShaderUserValue`, présente depuis la 6.3. **Ne casse pas** la saleté existante des véhicules : change-la seulement si le résultat est identique.
- Vérifie qu'il cohabite avec le ray tracing. En cas d'erreur, garde-le en qualité Basse seulement, et note-le.

## 13. Une image juste

### La clarté des matières

La lumière qui rebondit dépend de ce que renvoie chaque surface. Une matière fausse donne donc une lumière fausse, même avec le meilleur ray tracing.

| Matière | Lumière renvoyée | Valeur dans la texture (0 à 255) | `Smoothness` |
| --- | --- | --- | --- |
| Mur à la chaux | 80 % | 231 | 0,10 |
| Sable, pierre claire | 45 % | 179 | 0,15 |
| Béton | 35 % | 160 | 0,20 |
| Bois | 20 % | 124 | 0,30 |
| Feuillage | 15 % | 108 | 0,35 |
| Bitume sec | 8 % | 80 | 0,20 |
| Pneu | 4 % | 56 | 0,15 |
| Peinture de voiture | Selon la couleur | Selon la couleur | 0,85, moins si elle est sale |
| Carrelage, vitrine | Selon la couleur | Selon la couleur | 0,90 |

- Rien sous 3 % ni au-dessus de 85 %, sauf les lampes et les métaux.
- **`Metallic` vaut 0 ou 1**, jamais entre les deux : un objet est en métal ou il ne l'est pas. Une carrosserie peinte vaut 0.
- `ControleMatieres`, un outil de l'éditeur, affiche en **rouge** ce qui est trop clair et en **bleu** ce qui est trop sombre.
- Corrige avec la **teinte de la matière**, jamais en modifiant ou en fabriquant une texture.

### Des forces comparables

En vrai, l'écart est immense : environ 100 000 lux sous le soleil de midi, quelques centaines dans un café, une quinzaine sous un lampadaire. Une image ne peut pas montrer tout ça, donc les valeurs de ce fichier sont **resserrées**. Ce qui doit rester vrai, c'est l'**ordre** : soleil, phares, vitrine, café, lampadaire, fenêtre, lune.

- Garde la baisse naturelle d'URP avec la distance : deux fois plus loin, quatre fois moins de lumière. Aucune lampe avec une baisse inventée.
- Une lampe trop faible se corrige par sa force, jamais par une portée géante : c'est la portée qui coûte cher.
- En plein jour, une lampe allumée se voit, mais n'éclaire presque rien.

### Des lampes qui restent chez elles

Active **Rendering Layers** dans URP. `ZoneInterieure` met ses murs, ses meubles et ses lampes dans le groupe « intérieur » ; la rue est dans « extérieur ».

- Une lampe n'éclaire que son groupe. Elle ne traverse donc plus le mur, même sans ombre calculée.
- Porte ou volet ouvert : la lampe la plus proche éclaire **les deux groupes**, avec une ombre.
- Le soleil, les phares et la lampe du téléphone éclairent toujours tout.
- Un personnage ou une voiture change de groupe en passant la porte, et reçoit les deux pendant 1,5 m.

### Les matières qui laissent passer la lumière

Quand le soleil est derrière un store, du linge ou une feuille, la matière s'illumine.

```
lumiereTraversante = passage × maximum(0, -(normale · versLumiere)) × couleur × lumiere
```

| Matière | `passage` |
| --- | --- |
| Rideau fin | 0,50 |
| Linge | 0,40 |
| Store, bâche | 0,35 |
| Feuille | 0,30 |

- L'ombre du tissu **sur lui-même** ne compte pas, sinon il reste noir. Celle d'un mur ou d'une personne compte : on voit alors une silhouette à travers un rideau.
- Un seul shader pour toutes ces matières. Le soleil et une seule lampe, pas plus.

### Des dégradés propres

Le ciel de nuit et la brume font facilement des bandes. Active **Dithering** sur la caméra, garde l'image HDR en 64 bits en Moyenne et en Haute, et ajoute un grain de film de **0,08**. Si on voit le grain, c'est trop.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `CapacitesRendu` | Service | Version, carte graphique, ce qui est disponible |
| `QualiteLumiere` | ScriptableObject | Un par niveau : toutes les valeurs des tableaux |
| `TailleImage` | Service unique | Taille calculée, reconstruction, adaptation |
| `ControleMatieres` | Éditeur | Clarté des matières |
| `OutilOmbreSimple` | Éditeur | Version simplifiée pour les ombres |
| `CielMeteo` | Service unique, partagé | Course du soleil, lune, couleurs, ambiance, brume. Voir `CIEL.md` |
| `FicheLampe` | ScriptableObject | Couleur, force, portée, horaires, particularité |
| `LampeVille` | MonoBehaviour | Une lampe : allumée, éteinte, cassée |
| `GestionnaireLampes` | Service unique | Notes, niveaux, réserve de lumières |
| `FenetresFacade` | MonoBehaviour et shader | Les fenêtres d'un immeuble |
| `ZoneInterieure` | MonoBehaviour | Ambiance et exposition d'une pièce |
| `SondeVoiture` | MonoBehaviour | Le reflet qui suit la voiture |
| `ExpositionJeu` | Service unique | Le seul à toucher `Post Exposure` |
| `Eclairement` | Service | Les raycasts, la valeur de 0 à 1 |
| `OmbrePortee` | Service | Où tombe l'ombre du joueur, et qui la voit |
| `Eblouissement` | MonoBehaviour | Sur chaque personne : source, durée, repos de 6 s |
| `CompteurElectrique` | MonoBehaviour | Les lampes d'un immeuble, et qui vient le remettre |
| `Gyrophare` | MonoBehaviour | La lumière bleue d'un véhicule |
| `PhareEtLamparos` | MonoBehaviour | Le port la nuit, à placer dans la ville |
| `OmbreTrottoir` | Service | Le côté à l'ombre de chaque rue |
| `EvenementsLumiere` | Service | Les moments de la partie 10 |

## Ordre de création

1. `CapacitesRendu`, les trois fiches de qualité et le rendu Forward+.
2. Le tri par la carte graphique, avec une mesure avant et après.
3. **La clarté des matières.** À faire avant toute lumière, sinon tout sera à régler deux fois.
4. Le soleil, sa course et ses couleurs. **Vérifie les heures du tableau avant de continuer.**
5. Les ombres, leurs versions simplifiées et le contact.
6. L'exposition, les couleurs et les dégradés. À ce stade, le jour doit déjà être beau.
7. L'ambiance simple et `ZoneInterieure`, avec les groupes de lumière.
8. **Les lampes de la ville**, puis les fenêtres, les phares au coin de la rue et le gyrophare.
9. Raccorde `LumieresNuit`, `FeuxVehicule`, `LumiereConduite` et la lampe du téléphone.
10. **Le ray tracing**, si la version le permet.
11. Les reflets : sondes fixes, voiture, puis dans l'image.
12. La brume, les nuages, les cônes et les matières qui laissent passer la lumière.
13. La reconstruction de l'image, avec le test des traînées.
14. `Eclairement`, puis la reconnaissance, les témoins et les gardes.
15. L'ombre du joueur, l'éblouissement, puis le disjoncteur.
16. Le côté à l'ombre, puis les moments.
17. Le choix automatique de la qualité.

Teste dans la scène `Essai` et ajoute les éléments au fur et à mesure des besoins : une ruelle étroite aux murs blancs, un store rouge et une pièce avec une porte suffisent pour commencer. Tout est provisoire et trouvé gratuitement sur internet ; ne fabrique aucune texture.

Le panneau de test affiche l'heure, la hauteur du soleil, le nombre de lampes par niveau, l'éclairement du joueur et le coût de chaque poste. Un curseur change l'heure, et chaque effet a son bouton « avec / sans ».

Si un système décrit dans un autre fichier n'existe pas encore, envoie seulement l'événement, ne le crée pas en entier, et note-le.

## Tests

- [ ] Le 21 juin : lever à 4 h 59, coucher à 19 h 40, soleil à 77° à 12 h 19. Le 21 décembre : 7 h 30, 17 h 08 et 30°, à 2 minutes et 1° près
- [ ] Une journée complète en accéléré : aucun saut de lumière, aucun moment avec deux soleils
- [ ] À 10° de hauteur, un mur de 6 m donne une ombre de 34 m
- [ ] À midi, on voit encore la matière d'un mur blanc au soleil **et** celle du mur à l'ombre en face
- [ ] Ouvrir une porte éclaire la pièce en moins d'une seconde (avec ray tracing)
- [ ] Aucune lumière ne traverse un mur de 20 cm
- [ ] Rouler à 100 km/h pendant 60 s : aucune surface noire, aucun clignotement
- [ ] 300 lampes dans la scène : jamais plus de 32 vraies en Moyenne, et aucun changement de niveau visible en marchant
- [ ] Les mêmes lampadaires sont en panne après une sauvegarde
- [ ] Une lampe cassée reste éteinte 3 jours de jeu
- [ ] L'éclairement passe sous 0,1 dans un coin sans lampe, la nuit, et dépasse 0,8 au soleil
- [ ] Une personne de familiarité 40 reconnaît le joueur à 12 m au soleil, et à environ 5 m dans le noir
- [ ] À 67 %, l'image en mouvement garde des bords nets, et le gain est mesuré et noté
- [ ] Tourner la caméra autour de la voiture à 100 km/h : aucune traînée visible derrière elle
- [ ] La taille de l'image ne change jamais plus d'une fois toutes les 2 s, et ne descend jamais sous 50 %
- [ ] Ombres simplifiées : aucune différence visible à 20 m, et moins de temps passé qu'avant
- [ ] La saleté de chaque véhicule est identique avant et après
- [ ] `ControleMatieres` ne signale plus rien dans la scène `Essai`, et aucune matière n'a un `Metallic` entre 0 et 1
- [ ] Aucune lampe d'intérieur n'éclaire la rue, porte fermée
- [ ] On voit une silhouette à travers un rideau au soleil
- [ ] Aucune bande de couleur dans le ciel de nuit
- [ ] Une voiture cachée derrière un coin éclaire le mur d'en face avant d'apparaître
- [ ] La lueur bleue se voit avant que la sirène s'entende, et jamais sans voiture de police
- [ ] Soleil à 10° : l'ombre du joueur mesure 9,9 m, à 5 % près. Un garde qui la voit vient vérifier, sans l'identifier
- [ ] Le même garde ne réagit pas dans une rue passante, ni si l'ombre tombe hors de sa vue
- [ ] Un ennemi caché dos au soleil est trahi par son ombre
- [ ] Un PNJ ébloui l'est pendant 2 s, puis pas une deuxième fois avant 6 s
- [ ] Couper le compteur éteint tout l'immeuble et rien d'autre. Un habitant le remet en 20 à 60 s, plus le trajet
- [ ] Le phare passe toutes les 10 s, et n'utilise aucune vraie lumière
- [ ] Par 35 °C, au moins 7 PNJ sur 10 marchent du côté à l'ombre
- [ ] Après 20 passages intérieur et extérieur, l'exposition revient exactement au départ
- [ ] Aucune lumière ne clignote plus de 3 fois par seconde
- [ ] Chaque niveau de qualité tient son budget en 1920 × 1080, sur le PC de test
- [ ] En qualité Basse, aucun rayon de ray tracing n'est lancé
- [ ] Le projet se lance sans erreur dans la version d'Unity installée, même avant la 6.7
- [ ] Temps, distances et trajectoires de conduite identiques avant et après

## À ne pas faire maintenant

- La pluie, les flaques et les sols mouillés. Ce seront les plus beaux reflets du jeu : la partie 5 est prête pour eux
- L'éclairage définitif des vraies rues, qui viendra avec la carte
- Les ombres et les reflets en ray tracing
- L'eau : les lamparos flottent sur l'horizon en attendant
- Le vrai emplacement du phare et des compteurs, qui viendra avec la carte

## À régler en jouant

Commence par midi, sans aucune lampe : si le jour n'est pas beau avec un seul soleil, rien d'autre ne le sauvera. Ensuite, la nuit : arrête-toi entre deux lampadaires. Si tu vois tout, il fait trop clair ; si tu cherches ton personnage, trop sombre. Enfin, coupe le ray tracing : si personne ne remarque la différence dans la ruelle blanche, il est mal réglé.
