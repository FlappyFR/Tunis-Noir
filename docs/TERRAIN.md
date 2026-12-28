# Tunis Noir : le sol, la côte et l'horizon

Ce fichier décrit le relief : le sol de La Goulette, ses rues, sa côte, le fond de la mer et les montagnes au loin. Il se fait **en même temps que l'étape 2 de `BATIMENTS.md`**, avant les vraies façades.

- Regarde d'abord ce qui existe déjà : import de la carte, `ZoneEau`, `CarteFlaques`, `ZoneInondable`. Complète, ne recrée pas.
- Le code doit pouvoir servir ensuite aux collines du Grand Tunis.

## L'idée

**La Goulette est plate, mais elle n'est pas lisse.** La ville est à environ 1 m au-dessus de la mer. Aucune colline, donc tout se joue sur **quelques centimètres** : une rue bombée, un trottoir affaissé, un fond de cour. Ce sont eux qui décident où l'eau s'arrête.

La grande hauteur vient de l'horizon : le Boukornine, ses deux cornes, de l'autre côté du golfe.

## 1. D'où viennent les hauteurs

| Zone | Source | Pourquoi |
| --- | --- | --- |
| **La Goulette** | Des points de hauteur placés par l'équipe | Les données gratuites ont un point tous les 30 m **et comptent les toits des maisons** : le sol serait plein de bosses |
| **Grand Tunis, plus tard** | Copernicus DEM GLO-30, gratuit | Bon pour les collines, après avoir retiré les bâtiments |
| **Montagnes au loin** | Copernicus DEM GLO-30 | À cette distance, c'est parfait |
| **Fond de la mer** | EMODnet Bathymetry, gratuit | Un point tous les 115 m : assez pour le large. Près du bord, à la main |

Range les fichiers d'origine dans `Docs/Cartes/Relief/`, avec leur source et leur licence. Utilise la même origine et la même conversion que `BATIMENTS.md`. Le niveau de la mer est à **0**.

## 2. Le sol de la ville

```
hauteur = base + points de l'equipe + profil de la rue + tassement
```

### La base

| Endroit | Hauteur au-dessus de la mer |
| --- | --- |
| Bord du marais | 0,3 m |
| Rues proches du lac | 0,7 m |
| Cœur de la ville | 1 à 1,6 m |
| Avenue principale | 1,6 m |
| Quais du port | 2 m |
| Abords du fort | 2 à 3 m |

Hypothèses de départ, à corriger sur place. L'équipe pose 60 à 100 points dans la ville, et le sol passe doucement de l'un à l'autre. **Aucune rue ne dépasse 2 % de pente**, sauf rampes et ponts.

Marque aussi 2 à 4 **points bas** par quartier : ils deviennent les `ZoneInondable`. Le lit de l'ancien canal est 20 à 40 cm plus bas que ses berges, une fois les vrais plans retrouvés.

### Le profil d'une rue

- Bombée au milieu : 2 % de pente vers les caniveaux.
- Caniveau : 4 cm plus bas que la chaussée. Il descend vers une vraie bouche d'égout.
- Trottoir : 12 à 20 cm plus haut, jamais tout à fait régulier, avec des passages abaissés devant les garages.
- Ralentisseurs, rails du TGM, plaques, réparations de bitume en relief de 1 à 2 cm.
- **Tassement :** ±3 cm, à grandes ondes de 5 à 15 m. Plus fort près du lac et du port.

### La largeur des rues

La carte donne souvent le milieu de la rue, pas sa largeur :

| Type | Chaussée typique |
| --- | --- |
| Avenue principale | 10 à 14 m |
| Rue importante | 8 à 10 m |
| Rue d'habitation | 5 à 7 m |
| Ruelle, accès | 3 à 4 m |

```
chaussee = minimum(largeurTypique, espaceEntreFacades - 2 × trottoir)
```

Le trottoir fait 1,2 m si possible, 60 cm au minimum, sinon il n'y en a pas. **L'espace entre les vraies façades gagne toujours.**

### Comment le fabriquer

- La ville est faite de **maillages** : chaussées, carrefours, trottoirs, places et cours, découpés par carrés de 100 m. Leurs bords se touchent exactement.
- Le Terrain d'Unity sert à la plage, au marais, aux talus et, plus tard, aux collines.
- **Les bâtiments s'adaptent au sol :** le rez-de-chaussée suit le trottoir de la porte principale. Sous le reste, un soubassement descend jusqu'au point le plus bas. Aucun bâtiment ne flotte, aucune porte n'est enterrée.
- Relance l'outil de `CarteFlaques` après chaque changement du sol.

## 3. La côte

| Bord | Forme |
| --- | --- |
| **Plage** | Pente de 3 à 5 %, sable plus foncé et plus dur près de l'eau, petite marche creusée par les vagues |
| **Quai** | Mur vertical, 2 m au-dessus de l'eau, bord arrondi, échelles, pneus |
| **Brise-lames** | Rochers empilés, avec un chemin possible au-dessus |
| **Canal de Khereddine** | Berges droites, trois ponts, courant léger |
| **Marais, lac** | Presque plat, boue, sel, roseaux. Le bord bouge un peu avec la pluie |

La marée est presque nulle : 20 cm au maximum. Une forte houle peut mouiller 5 m de plage en plus.

Sortir de l'eau suit `DEPLACEMENT.md` : place une plage ou une échelle **tous les 80 m au maximum**, pour ne jamais piéger un nageur.

## 4. La mer

On pourra y naviguer. Le sol marin existe donc dès maintenant, même simple :

- à la main jusqu'à 300 m du bord : 0 à 5 m de fond, bancs de sable, herbiers sombres, rochers près des digues ;
- plus loin, les données EMODnet, adoucies ;
- le chenal du port est plus profond, avec ses bouées ;
- la zone navigable a une limite naturelle : gros temps, garde-côtes ou panne d'essence. Jamais un mur invisible.

Les vagues, les bateaux et leur conduite auront leur propre fichier.

## 5. L'horizon

### Le Boukornine

La montagne aux deux cornes : 576 m et 493 m, à **environ 13 km au sud** de La Goulette. On la voit de partout. **Un Tunisien saura où il est grâce à elle.**

- Forme réelle, prise dans les données Copernicus. 20 000 triangles au maximum.
- Vraie position, vraie taille : elle occupe 2,6° de haut dans l'image. Ne la grossis pas.
- Elle change avec le temps : nette après la pluie, bleue le matin, presque effacée par la chaleur, disparue dans le vent de sable. Lis `METEO.md`.
- La nuit, quelques lumières à son sommet et une ligne de villes à ses pieds.

Ajoute aussi, en silhouettes simples : la côte de Radès et ses grues, les immeubles de Tunis au bout du lac, la colline de Sidi Bou Saïd au nord, les autres montagnes du golfe.

### Voir la ville depuis l'eau

**C'est la vue la plus difficile du jeu.** Dans une ruelle, un mur cache presque tout. Depuis la mer, toute la façade de la ville se voit d'un coup, et l'*occlusion culling* n'aide plus.

- Prévois une version d'ensemble du front de mer : îlots en un seul objet dès 400 m, un seul objet pour tout le quartier au-delà de 1 200 m.
- Contrôle la **ligne des toits** : hauteurs variées, deux ou trois repères (fort, église, minaret, grues, cheminée de la centrale), aucun plateau régulier.
- 8 points de vue à tester à chaque étape : 200 m et 1 km au large, digue du port, milieu du golfe, lac, route de Tunis, toit le plus haut, ferry qui arrive.
- La nuit, les lumières de la ville se reflètent dans l'eau. C'est la première image du jeu si l'on arrive par la mer.

## 6. Un sol vivant

**On regarde ses pieds plus souvent qu'on ne le croit.** Le sol doit raconter autant que les murs, et se sentir dans la manette.

### 6.1 Les flaques tremblent quand le train passe

À moins de 25 m du TGM, des ronds apparaissent dans les flaques **deux secondes avant qu'on l'entende**. Les vitres suivent, puis les verres sur les tables. Même chose, plus faible, pour un camion. Presque aucun calcul : une onde dans le shader.

### 6.2 Le bitume se souvient

Une rue est un patchwork. Chaque réparation a son âge, sa couleur et son relief de 1 à 2 cm.

- **Les cicatrices :** une longue ligne au milieu, puis une petite vers chaque maison. L'eau, le gaz, la fibre. On voit laquelle n'a pas été raccordée.

### 6.3 Le trottoir impossible

Marches, rampes, garages, un poteau au milieu, 40 cm de haut ici et 5 là. Personne ne l'utilise : **tout le monde marche sur la route.** Les bords usés le montrent. Chaque propriétaire a refait le sien avec son carrelage, à sa hauteur. On peut lire où finit une maison et où commence la suivante rien qu'en regardant par terre.

### 6.4 Les racines

Un gros arbre soulève les dalles autour de lui, en étoile, jusqu'à 15 cm. On a construit le mur autour du tronc, puis coupé la branche, puis refait le mur. L'arbre a gagné.

### 6.5 Le sable entre en ville

```
sable = 1 - passage(20, 250, distance a la plage)
```

- Il s'amasse au pied des murs, dans les angles, contre les roues des voitures qui ne bougent plus.
- Il garde les empreintes, les traces de pneus et le passage d'un balai, le matin.
- Après un vent fort, il avance de 100 m. Les habitants le repoussent en deux jours, sauf devant les maisons vides.

### 6.6 La plage n'est jamais la même

| Moment | Ce qu'on trouve |
| --- | --- |
| Aube | Du sable lisse, une seule ligne de pas, des pattes d'oiseaux |
| Midi | Des centaines de traces, des trous de parasols, un château |
| Soir | Un château à moitié mangé par l'eau, une serviette oubliée |
| Après la tempête | Des algues en épais tapis, du bois, des filets, **une chose qui n'aurait pas dû être là** |
| Hiver | La plage est plus étroite d'un quart. Des marches mènent directement dans l'eau |

Les empreintes disparaissent sous les vagues, puis avec le vent. 400 au maximum autour du joueur.

### 6.7 Le bitume mou

Au-dessus de 38°, en plein soleil, le goudron fond un peu. Il brille, colle sous les semelles et **garde la marque** des béquilles de scooters, des talons, des pieds de chaise. La nuit, tout durcit. Ces marques restent jusqu'à la prochaine réparation : celles de l'été dernier y sont déjà.

### 6.8 La croûte de sel

Au bord du lac, la terre se fend en plaques et craque sous les pas. Une plaque cède de temps en temps, 3 cm d'eau dessous. En été, le marais recule et découvre une barque, un chariot, des piquets alignés. En hiver, l'eau les reprend.

### 6.9 Ouvrir le sol

Pour réparer un tuyau, des ouvriers creusent un fossé d'un mètre de profondeur dans la rue. Il reste ouvert trois jours, entouré de barrières. En se penchant, le joueur voit les couches du sol, comme les étages d'un gâteau. **C'est la ville en coupe, de la plus récente à la plus ancienne :** bitume, bitume, pavés, remblai, sable, coquillages, une pierre bien taillée, un tesson. Une seule tranchée du jeu coupe le lit de l'ancien canal, et il y a de l'eau au fond.

### 6.10 Les chemins qu'on trace

Une carte d'usure garde les passages, à 1 m près. Dans un terrain vide, l'herbe s'efface là où les gens et le joueur marchent vraiment. Après quelques semaines, **un nouveau sentier existe**. Si une palissade ferme le terrain, le sentier la longe, puis passe par un trou.

### 6.11 La lumière vient aussi d'en bas

Près du canal et des quais, l'eau renvoie des reflets qui dansent **sous les balcons**, sur les plafonds des porches et sur les visages. Le matin d'un côté, le soir de l'autre. Une simple image animée, projetée, suffit.

### 6.12 La montagne et le ciel

Le Boukornine est loin, donc **l'air entre lui et nous change son aspect** :

| Temps | La montagne |
| --- | --- |
| Après la pluie | Très nette, on distingue les arbres |
| Chaleur | Pâle, presque effacée |
| Vent de sable | Invisible |
| **Avant la pluie** | **Un nuage s'accroche au sommet**, 6 h de jeu avant, soit 15 min |

Ce dernier signe est toujours juste : lis-le dans `CalendrierMeteo`. Rien ne l'explique au joueur.

### Sentir le sol

| Sol | Pas | Manette en voiture | Détail |
| --- | --- | --- | --- |
| **Bitume neuf** | Sourd | Presque rien | Rare : on remarque le silence |
| **Bitume usé** | Grain, petits cailloux | Léger, irrégulier | Le plus courant |
| **Pavés, dalles** | Net, creux par endroits | Régulier, plus vite avec la vitesse | *Height map* et parallaxe |
| **Carrelage de trottoir** | Clair, une dalle qui bouge | – | Une dalle sur 40 crache de l'eau après la pluie |
| **Sable** | Étouffé, traînant | Mou | Empreintes |
| **Terre, terrain vide** | Sec, craquant | Fort et désordonné | Poussière |
| **Croûte de sel** | Craquement, puis succion | – | Cède |
| **Plaque de métal** | Une note, toujours la même | Double choc | Le joueur la reconnaît la nuit |
| **Rails** | Tintement | Deux coups secs | Glisse un peu à pied sous la pluie |

- Ces sols changent le son, la vibration, la poussière et l'animation des pieds. **Ils ne changent pas l'adhérence :** seul `EffetsMeteoConduite` en a le droit.
- Chaque matière de sol a couleur, normal map, *height map* et rugosité, comme le demande `BATIMENTS.md`, partie 11.

## Organisation du code

| Élément | Type | Rôle |
| --- | --- | --- |
| `ImportRelief` | Éditeur | Lit Copernicus et EMODnet, convertit, adoucit |
| `PointHauteur` | Éditeur | Points posés par l'équipe |
| `SolVille` | Éditeur | Rues, trottoirs, places, cours |
| `Cote` | Éditeur | Plage, quais, digues, canal |
| `FondMarin` | Éditeur | Profondeurs |
| `Horizon` | MonoBehaviour | Montagnes et côtes lointaines, météo |
| `TypeSol` | ScriptableObject | Son, vibration, poussière, empreintes d'une matière |
| `UsurePassage` | Service | Sentiers tracés par les passages, mis à jour la nuit |
| `SableVille` | Service | Sable selon la distance et le vent |
| `EtapesSol` | MonoBehaviour | Tranchées et réparations, en versions préparées à l'avance |
| `OndeFlaque` | Shader | Ronds au passage du train et des camions |
| `VuesDeControle` | Éditeur | Images des 8 points de vue |

- Tout est calculé dans l'éditeur, puis sauvegardé.
- Les retouches à la main survivent à une nouvelle génération, comme pour les bâtiments.

## Ordre de création

1. Un sol plat à 1 m, avec la vraie côte et le niveau de la mer. Pose les blocs gris dessus.
2. Les rues, les trottoirs et leur largeur, sur la zone de test.
3. Le Boukornine et l'horizon simple. **C'est rapide, et ça donne tout de suite l'impression d'y être.**
4. Les points de hauteur, les points bas, puis les flaques.
5. La plage, les quais et le canal.
6. Le fond de la mer.
7. La vue depuis l'eau et ses versions allégées.
8. **Le sol vivant** (partie 6) : d'abord les types de sol, les flaques qui tremblent et le patchwork du bitume. Ce sont les plus rapides. Les autres une par une, quand un quartier est validé.

## Tests

- [x] La côte du jeu suit celle de la carte, à 2 m près *(menu « Vérifier la carte et le sol »)*
- [x] Aucun trou et aucune marche entre deux carrés de 100 m *(menu « Vérifier la carte et le sol » : 36 raccords mesurés, au centre)*
- [x] Aucune rue à plus de 2 % de pente, sauf rampes et ponts *(menu « Vérifier la carte et le sol » : 1,2 % au plus)*
- [ ] Une bille posée au milieu d'une rue finit dans un caniveau, puis vers une bouche d'égout
- [ ] Aucun bâtiment ne flotte, aucune porte n'est enterrée ou suspendue
- [ ] Une voiture traverse toute la ville sans accrocher un raccord du sol *(`GouletteEnVoiture` : 267 m d'avenue seulement, jusqu'à 121 km/h)*
- [x] Depuis n'importe quel point de l'eau, une sortie existe à moins de 80 m du bord atteint *(menu « Vérifier la carte et le sol » : 70 m de quai au plus sans sortie ; `GouletteEau` : 5 échelles essayées)*
- [ ] Le Boukornine est au sud, avec ses deux sommets, à la bonne taille
- [ ] Les flaques tremblent avant qu'on entende le train, et jamais sans raison
- [ ] Aucun type de sol ne change l'adhérence ni la distance de freinage
- [ ] Une tranchée ou une réparation ne change jamais d'étape sous les yeux du joueur
- [x] Un nuage coiffe le Boukornine avant chaque pluie, et jamais sans pluie ensuite *(`GouletteNuage`)*
- [ ] À 1 km au large, de jour et de nuit : l'objectif de fluidité est tenu

## À ne pas faire maintenant

- Les vagues, les bateaux et la navigation
- Les collines de Carthage et de Sidi Bou Saïd accessibles à pied
- Creuser ou déformer librement le sol pendant le jeu. Les tranchées et les réparations sont des étapes préparées à l'avance

## À régler en jouant

Roule à 40 km/h, les yeux fermés, la manette en main. Si tu ne sens rien, le sol est trop lisse. Ensuite, fais pleuvoir : les flaques doivent tomber là où quelqu'un du quartier les attendrait.
