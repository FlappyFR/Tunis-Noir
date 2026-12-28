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

## Où est la vérité

| Ce que tu veux changer | Le fichier | Ensuite |
| --- | --- | --- |
| Un nombre d'étages, un type, une époque, une couleur que tu connais en vrai | `docs/Cartes/corrections.csv` | Générer le bâtiment |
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
- `TypeSol.Sous(place)` : le sol sous un point. Il change le son des pas et la vibration, **jamais l'adhérence**.
- Les flaques de la ville viennent des vrais creux du sol, avec le même calcul que « Mesurer les creux de la route ». Rien à relancer : elles se refont avec le sol.
- `OndeDuSol.Passer(...)` : à appeler par le futur train et les camions. Les flaques tremblent deux secondes avant.
- `NuitDeVille.Match` : à mettre à vrai un soir de match. Les télévisions s'allument.
- `Horizon.Coiffe` : le nuage sur le Boukornine, six heures avant la pluie.
