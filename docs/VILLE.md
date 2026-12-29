# La ville de La Goulette : comment s'en servir

La scène est `Assets/Scenes/LaGoulette.unity`. Les règles viennent de `BATIMENTS.md` et de `TERRAIN.md`.

## Pour l'instant : des blocs gris, et chacun sait ce qu'il est

Toute la ville est en blocs gris, à la bonne place. La hauteur est celle de la carte quand elle la donne, sinon elle est estimée. Le détail des façades viendra plus tard, avec la génération modulaire.

**Seulement La Goulette.** Le sol, les rues et les blocs s'arrêtent à la limite officielle de la commune, plus 12 m pour garder entières les rues posées dessus. Autour, c'est une plaine grise et vide, sur laquelle on peut marcher. La mer et le Boukornine restent visibles.

Chaque bloc porte deux informations : sa **forme** (maison, villa, immeuble, entrepôt, annexe) et ses **lieux** (banque, café, école, douane…). Un bloc peut avoir plusieurs lieux. Chaque information dit d'où elle vient :

| Origine | Ce que ça veut dire |
| --- | --- |
| Equipe | Tu l'as noté toi-même. Passe avant tout le reste |
| Carte | OpenStreetMap le dit pour ce bâtiment |
| Proche | Un point de la carte, à moins de 15 m : c'est sans doute ce bâtiment |
| Terrain | Le bâtiment est posé dans ce terrain : port, usine, école |
| Document | Un document écrit le dit, mais le bâtiment exact reste à confirmer |
| Suppose | **Inventé**, d'après la rue et la taille. À vérifier |

- **Voir :** ouvre `docs/Cartes/LIEUX.svg` dans un navigateur. Passe la souris sur un bloc pour lire ce que c'est. Couleur pâle : supposé.
- **Relire en tableau :** `docs/Cartes/LIEUX_PAR_BATIMENT.csv` (un bloc par ligne) et `docs/Cartes/LIEUX_SPECIAUX.csv` (tout ce que la carte connaît).
- **Corriger :** fenêtre **Tunis Noir → Ville → Bâtiments**, clique sur le bloc, choisis « banque », puis **Noter**. C'est écrit dans `docs/Cartes/corrections.csv`, colonne `usage`, et ça reste même si la ville est refaite.
- Aucun vrai nom de commerce n'est gardé, seulement le genre.

### Pour faire la carte du jeu

`LieuxVille.Actif` connaît toute la ville, même ce qui n'est pas chargé :

- `blocs` : pour chaque bâtiment, le contour au sol, la hauteur, l'adresse, le genre et la famille.
- `lieux` : pour chaque lieu, la place, le genre, la famille, l'origine. Les plages, les parcs et les gares y sont aussi.
- `DuGenre("banque")`, `DeLaFamille(FamilleLieu.Restauration)`, `PlusProche("pharmacie", place, out lieu)`. Mets `sansLesSupposes` à vrai pour ne garder que le sûr.
- `LieuxVille.Couleur(famille)` : la même couleur partout.

Pour ajouter un genre : une ligne dans `Usages.Genres`.

## Les noms des rues, pour les panneaux

Chaque rue a un nom **en français et en arabe**, comme sur les vraies plaques. Chaque nom dit d'où il vient :

| Origine | Ce que ça veut dire |
| --- | --- |
| carte | Le vrai nom, donné par OpenStreetMap. S'il manquait une des deux langues, je l'ai ajoutée |
| document | Le vrai nom, donné par le document PGES |
| prolongement | Un morceau sans nom, tout droit après une rue nommée : il prend le même nom |
| inventé | **Nom de fiction.** À remplacer dès que quelqu'un connaît le vrai |

Les petites allées, les parkings et les passages n'ont pas de nom à eux : ils disent quelle rue ils desservent, et n'ont pas de panneau.

- **Voir :** `docs/Cartes/LIEUX.svg`. En vert, un vrai nom. En violet penché, un nom inventé.
- **Relire en tableau :** `docs/Cartes/RUES.csv` : quartier, longueur, largeur, revêtement, état, nombre de coins.
- **Corriger :** change la ligne dans `docs/Cartes/noms_rues.csv` (`voie` est le numéro OpenStreetMap), mets l'origine à `document`, puis menu **Tunis Noir → Ville → Registre des lieux**.
- **Dans le code :** `LieuxVille.Actif.panneaux` donne chaque plaque posée, `coins` chaque croisement, et `RueEn(place, out rue)` la rue où l'on se trouve : utile aussi pour le téléphone et le GPS.

### Les plaques de rue, et comment mettre la tienne

655 plaques sont posées : au coin des rues, sur le premier mur qui regarde la rue, ou sur un poteau quand il n'y a pas de mur. Elles se montrent à moins de 90 m. **Elles sont provisoires** : une simple boîte bleue.

Pour mettre ton modèle Blender :

1. Dans Blender : la plaque debout, face vers **-Y**, origine au centre de la plaque, dos contre le mur. Taille actuelle : 80 × 32 cm, à changer si tu veux. Exporte en FBX dans `Assets/Ville/Panneaux/`.
2. Dans Unity, ouvre `Plaque au mur` (et `Plaque sur poteau`, où l'origine est au pied du poteau, la plaque à 2,70 m).
3. Mets ton modèle à la place de l'enfant **Modele**. Garde les enfants **Nom** : ce sont les rectangles transparents où le jeu écrit la rue. Cale-les juste devant ta plaque.
4. C'est tout : les 655 plaques changent. L'outil ne refait jamais un prefab qui existe déjà.

N'écris pas de nom sur ton modèle : le jeu écrit le bon. La couleur des lettres est dans la matière `Nom de rue`. Si un nom change dans `noms_rues.csv`, le menu **Tunis Noir → Ville → Redessiner les plaques de rue** refait tout.

## Ce que le document PGES a changé

Source : « PGES du projet de voirie et de drainage, commune de La Goulette », EnviPro 2000, octobre 2017. Il décrit les rues **avant** travaux. Les travaux prévus ne sont pas construits dans le jeu.

| Ce que dit le document | Dans le jeu |
| --- | --- |
| Avenue de la République : 6 m de chaussée, trottoirs de 2 m en pavés, bon état ; bordures rouges et blanches sur la photo | Fait |
| Rues Mohamed Ali et du Docteur Skolly (« Sakali ») : 6 m et 2 m, pavés, bon état | Fait |
| Rue du Bahreïn : 8 m et 2 m, mauvais état, pas de drainage | Fait, avec un point bas où l'eau reste |
| Rue du Travail : 6 m et 2 m, mauvais état | Fait : bitume en écailles, nids-de-poule |
| Rue de Soliman (« Slimen ») : 3,5 m, très étroite, béton abîmé | Fait, sauf là où les murs de la carte laissent moins de place |
| Nids-de-poule et fissures : 1er Juin, Mami, Ali Trad, Ibn El Aghleb, Avicenne, Marrakech, El Kehna | Fait. Le nombre et la place exacte des trous sont choisis par moi |
| La plupart des logements n'ont qu'un rez-de-chaussée | Fait dans les quartiers d'habitation, sur les maisons supposées seulement |
| Une rue sur deux reliée aux égouts de pluie, réseau en mauvais état | L'eau part 30 % moins vite |
| Impasse Sidi Errayesse, rue El Anbar, rue Omar Ibn Khattab | **Pas trouvées sur la carte.** À montrer par quelqu'un qui connaît |
| Un transformateur rue de Marrakech | Un petit bâtiment de la rue, noté « à confirmer » |
| Quartier de l'Aouina, budget, chantier, lois | Ignoré : hors de La Goulette ou sans effet sur la ville |

Pour changer une largeur ou un état : `docs/Cartes/mesures_rues.csv`. Le sol se refait tout seul.

## Les bâtiments manquants et les hauteurs

Suite au dossier `LA_GOULETTE_URBANISME.md`. Le 28 décembre 2026, l'équipe a demandé de tout faire d'un coup, sans valider zone par zone. La carte reste dans `docs/Cartes/CARTE_A_VALIDER.html`.

| Statut | Bâtiments |
| --- | --- |
| Hauteur connue ou mesurée par satellite | 973 |
| Hauteur déduite du quartier : trop petit ou mal vu | 196 |
| Ajoutés, contour vu par satellite. Surtout à Khereddine, dans la zone industrielle et au bord du port | 603 |
| Écartés : contour surtout sur une rue (S084, S269) | 2 |
| Contour inventé | 0 |

- **Hauteurs** : la mesure est bonne à un étage près.
- **Endroits à vérifier** : 56, numérotés sur la carte. Un vide reste vide tant que personne ne l'a confirmé.
- **Canal de Khereddine** : 34 m au plus étroit, 42 m le plus souvent, mesurés sur la carte. Les 28 m cités dans le dossier ne lui correspondent pas.
- **Cité Taïeb Mhiri** : la carte n'a que le secteur administratif de ce nom, à l'ouest et au nord-ouest de la commune, et qui en sort en partie. **Cité Essalama** : introuvable. À montrer par quelqu'un.
- Pour n'activer qu'une partie des ajouts : `docs/Cartes/complements/zones.csv`. Données et licences dans le même dossier.

## Les rues

Suite au dossier `LA_GOULETTE_ROUTES.md` et à l'export OpenStreetMap. L'export a été comparé rue par rue : les 804 rues de La Goulette y sont **identiques** à celles du jeu. Le reste de l'export est hors de la ville (Berges du Lac 2, chaussée vers Tunis) et n'a pas été pris. Le grand pont Radès-La Goulette n'est pas fait non plus : il sort de la ville.

| Ce qui est fait | Règle |
| --- | --- |
| Carrefours | Une seule surface, coins arrondis à 4 m, îlots et terre-pleins gardés |
| Largeurs | Celles de l'étude quand elle les donne, sinon celles du dossier. Jamais plus que la place entre les murs : le trottoir cède d'abord |
| Bordures | Béton de 15 cm de large, 12 à 15 cm de haut, plus basses devant un garage ou un passage piéton, caniveau de 25 cm |
| Ruelles sans trottoir | Elles descendent vers un caniveau de 50 cm au milieu |
| Marquages | Usure différente par rue ; aucun dans les ruelles, presque rien dans les petites rues |
| TGM | Deux voies de 1,435 m, route et rails à la même hauteur, plancher entre les rails |
| Ponts du canal de Khereddine | Cinq pour les voitures, deux pour le TGM, à leur vraie place, canal ouvert dessous. Hauteur, épaisseur et parapets **provisoires** |
| Ralentisseurs | De 4 à 10 cm de haut, sans panneau pour ceux « faits maison » |

**Réel, déduit ou inventé ?** `docs/Cartes/RUES.csv` le dit pour chaque rue : `statut_trace` et `statut_largeur`. Aucune largeur n'est marquée « réelle » si elle ne vient pas d'un document ou de la carte.

### Les panneaux de circulation à faire dans Blender

`docs/Cartes/SIGNALISATION.csv` donne la place, l'angle et l'origine de chacun. Aucun n'est posé en 3D : il manque les modèles.

| Panneau | Réel | Déduit | Inventé |
| --- | --- | --- | --- |
| Passage piéton | 23 | 43 | 0 |
| Stop | 0 | 53 | 0 |
| Cédez le passage | 0 | 74 | 0 |
| Passage à niveau | 6 | 0 | 0 |
| Arrêt de bus | 6 | 0 | 0 |
| Ralentisseur | 0 | 0 | 24 |

Les stops et les cédez le passage sont **déduits** : la petite rue laisse passer la grande. La carte n'en donne aucun.

### La circulation

`Assets/Ville/ReseauVille.asset` contient les mêmes rues pour les voitures : 650 rues, 528 carrefours, avec les sens uniques, les stops et les priorités. Il se refait avec le menu **Tunis Noir → Ville → Refaire le réseau de circulation**. 89 rues n'y sont pas : trop étroites pour deux voitures (parfois à cause d'un seul coin de mur), ou sans issue.

La scène de La Goulette a ce réseau, mais **aucune voiture n'y roule d'office**. Pour en mettre : ajoute un `TrafficSpawner` dans la scène et donne-lui tes voitures.

## Où est la vérité

| Ce que tu veux changer | Le fichier | Ensuite |
| --- | --- | --- |
| Un nombre d'étages, un type, une époque, une couleur que tu connais en vrai | `docs/Cartes/corrections.csv` | Générer le bâtiment |
| Le nom d'une rue | `docs/Cartes/noms_rues.csv` | Menu Ville → Registre des lieux |
| La largeur ou l'état d'une rue | `docs/Cartes/mesures_rues.csv` | Rien : le sol se refait tout seul |
| La hauteur d'une rue, un point bas | `docs/Cartes/points_hauteur.csv` | Rien : le sol se refait tout seul |
| Ce qu'est un bâtiment : banque, café, école… | La fenêtre « Bâtiments », bouton **Noter** | Rien |
| Le style d'un quartier | `Assets/Ville/Quartiers/`, dans l'inspecteur | Générer le quartier |
| Un seul bâtiment | La fenêtre « Bâtiments » | Rien |

Chaque bâtiment a sa **fiche**, en texte, dans `Assets/Ville/Fiches/`. Les maillages n'en sont qu'une copie : on peut les effacer, Unity les refait.

## La fenêtre « Bâtiments »

Menu **Tunis Noir → Ville → Bâtiments**. Clique sur un bâtiment dans la scène, ou tape une rue.

- **Verrouiller** : il ne changera plus jamais, même si toute la ville est refaite.
- **Relancer une seule décision** : d'autres volets, sans toucher à la couleur ni aux voisins.
- **Retoucher** : enlever ou déplacer un climatiseur, changer une porte.
- **Copier le style** d'un bâtiment sur un autre.
- **Fait à la main** : mettre ton propre modèle à la place.
- **Ne plus jamais utiliser** une pièce, dans un quartier ou partout.

## Les autres menus de « Ville »

- **Toute la ville en blocs gris** : refait tous les blocs, avec ce qu'ils sont. Les bâtiments verrouillés ou faits à la main ne bougent pas.
- **Registre des lieux** : refait la carte en couleur, les deux tableaux et l'objet lu par le jeu.
- **Générer la zone de test** : remet en détail l'avenue Roosevelt et la place, pour plus tard.
- **Créer ou mettre à jour la scène** : remet la mer, l'horizon, les points bas et les quartiers. Ne touche pas à la lumière, au joueur, à la voiture, ni à ce que tu as ajouté.
- **Vues de contrôle en couleur** : hauteurs, époques, état, problèmes. Images dans `docs/Cartes/Vues/`.
- **Vérifier la carte et le sol** : coins des bâtiments, côte, pentes, écoulement de l'eau, raccords entre carrés. Le résultat est dans la console.
- **Images des 8 points de vue** : la ville depuis la mer, le lac et le port.
- **Photos de la zone de test** : chaque façade de face et à hauteur d'homme, dans `Logs/Ville/`.

## Ce qui est détaillé, et ce qui ne l'est pas

**Tout est en blocs gris.** Un premier essai de façades détaillées existe pour l'avenue Franklin Roosevelt : voir les images dans `docs/Cartes/Detail/`. Il est mis de côté : ses pièces 3D et ses images de façades (130 Mo) restent sur le PC qui les a faites, elles ne sont pas sur GitHub. Mosquées, églises, forts, gares et port restent des blocs réservés : ils seront faits à la main.

## Comment ça s'affiche

| Distance | Ce qu'on voit |
| --- | --- |
| 0 à 40 m | Toutes les pièces, partagées entre les bâtiments |
| 40 à 150 m | Un seul maillage simplifié |
| 150 à 400 m | Un volume simple |
| Au-delà | Tout le carré de 100 m en un objet |

Les distances sont dans `Assets/Ville/ReglagesVille.asset`.

## Pour les autres systèmes

- `Batiment.De(id)` ou `GetComponent<Batiment>()` sur un mur : ce que c'est (`Genre`, `Forme`, `Lieux`, `Origine`), adresse, quartier, état.
- `LieuxVille.Actif.RueEn(place, out rue)` : le nom de la rue, en français et en arabe.
- `TypeSol.Sous(place)` : le sol sous un point. Il change le son des pas et la vibration, **jamais l'adhérence**.
- Les flaques de la ville viennent des vrais creux du sol, avec le même calcul que « Mesurer les creux de la route ». Rien à relancer : elles se refont avec le sol.
- `OndeDuSol.Passer(...)` : à appeler par le futur train et les camions. Les flaques tremblent deux secondes avant.
- `NuitDeVille.Match` : à mettre à vrai un soir de match. Les télévisions s'allument.
- `Horizon.Coiffe` : le nuage sur le Boukornine, six heures avant la pluie.
