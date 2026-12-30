# Objets interactifs

Demande de l'utilisateur (30 décembre 2026) : penser chaque nouveau modèle selon ce qu'on pourra faire avec dans le jeu. Exemple donné : braquer et voler les caisses.

Ce document prépare les modèles. Les scripts du jeu viendront après.

## Règles pour chaque modèle

1. **Ce qui bouge est une pièce séparée**, avec son point de rotation ou de glissement au bon endroit et un nom clair : `_Tiroir`, `_Porte`, `_Couvercle`, `_Levier`.
2. **Ce qui s'ouvre a un vrai intérieur** : fond, épaisseur, compartiments.
3. **Ce qui se prend est un objet à part**, avec un point de prise pour la main : liasse, boîte, bouteille, tiroir-caisse.
4. **Le verre est une pièce à part**, pour se briser sans toucher au reste.
5. **Trois états quand c'est utile** : intact, abîmé, vidé. Un rayon vidé doit rester crédible.
6. **Des repères vides** marquent où se placent le vendeur, le client et le joueur, et où apparaît le contenu : `Point_Vendeur`, `Point_Client`, `Point_Joueur`, `Point_Contenu`.
7. **Une taille et un poids notés**, pour savoir si l'objet se porte à une main, à deux mains, ou se pousse.
8. **Une collision simple**, et un avis « couvre des balles » ou non.

## Tirer le plus d'objets possible de chaque image (demande de l'utilisateur)

- Un objet utile repéré en plus sur une photo est fabriqué aussi, même s'il n'est pas dans la liste.
- Des déclinaisons quand elles servent : couleur, usure, taille, plein ou vide, ouvert ou fermé, entier ou cassé.
- Une déclinaison réutilise la forme et les matières du modèle de base, pour rester légère dans le jeu.
- Pas de variante qu'on ne distinguerait pas à 3 mètres.

## Ce que chaque objet permet

| Objet | Dans le jeu | À prévoir sur le modèle |
| --- | --- | --- |
| Caisse enregistreuse | Le vendeur l'ouvre sous la menace ; la forcer ; l'emporter entière et l'ouvrir ailleurs | Tiroir qui glisse, bac à billets et pièces, billets séparés, serrure, câble, dessous modelé, prise à deux mains |
| Coffre-fort, petit coffre | Forcer, percer, faire ouvrir par le gérant, emporter le petit | Porte épaisse, molette, poignée, pênes, étagères, trou de perçage |
| Guichet de banque | Menacer, sauter par-dessus, alarme sous le comptoir | Vitre séparée, passe-documents, bouton d'alarme |
| Caméra, boîtier d'alarme | Repère le joueur ; se casse ou se coupe | Tête orientable, voyant, câble, version cassée |
| Vitrine de comptoir | Casser la vitre, prendre le contenu | Vitres séparées, porte arrière, plateaux et produits séparés |
| Rayonnage de pharmacie | Voler ou acheter des soins, renverser | Boîtes par groupes retirables, étagère pleine et vidée |
| Colonne à tiroirs de pharmacie | Chercher un médicament rare | Tiroirs qui glissent, intérieur garni |
| Médicaments, sirop, tensiomètre | Se soigner, revendre, livrer | Objets de poche, bouchon séparé |
| Réfrigérateur | Ouvrir, prendre à boire | Porte et joint, clayettes, lumière intérieure |
| Machine à expresso | Commander un café ; jet de vapeur si une balle la touche | Porte-filtre séparé, buse, tasse sur la grille |
| Couteau, ciseaux, casserole, bouteille | Arme improvisée, objet à lancer | Point de prise, bouteille intacte et cassée |
| Friteuse, réchaud, grill, bouteille de gaz | Prend feu, explose, brûle | Flamme et huile en repères, robinet séparé |
| Fauteuil de barbier | S'asseoir, changer de coupe | Assise qui tourne et monte, dossier inclinable, repère du siège |
| Miroir de coiffeur | Voir sa nouvelle coupe ; se brise | Verre séparé |
| Chaise, table | S'asseoir, renverser, se mettre à couvert | Repère d'assise, poids, plateau marqué « couvre » ou non |
| Fauteuil roulant | Le conduire assis dedans, le pousser, le tordre, lui arracher un pneu | Voir « Fauteuil roulant » plus bas |
| Armoire à armes | Forcer, ouvrir, prendre une arme | Voir « Armoire à armes » plus bas |
| Conteneur | Grimper, se cacher, fouiller, forcer les portes, charger un butin | Voir « Conteneurs » plus bas |
| Caddie, brancard | Pousser, transporter quelqu'un ou un butin | Roues et roulettes séparées, poignées, repère de charge |
| Distributeur de boissons | Acheter, secouer, forcer | Vitre, trappe, monnayeur, produits séparés |
| Télévision, téléphone, ordinateur | Allumer, infos du jeu, voler, casser | Écran séparé, version cassée, prise à deux mains |
| Ventilateur | Tourne, tombe si on tire dessus | Pales séparées avec axe, fixation |
| Dominos, cartes | S'asseoir et jouer | Pièces séparées, places autour de la table |
| Valise, sac, carton, colis | Ranger un butin, livrer | Couvercle, intérieur, poignée |
| Porte, rideau de fer du commerce | Fermer à clé, crocheter, défoncer | Serrure, poignée, version enfoncée |
| Lampe, néon | S'éteint si on tire dessus | Ampoule et verre séparés |
| Aliments | Acheter, manger, se soigner un peu | Version entière et entamée |
| Plantes | Cachent le joueur, bougent au passage | Zone de cachette notée, pas de couverture contre les balles |

## Fauteuil roulant (demande de l'utilisateur)

Il se conduit comme un petit véhicule, se déforme et perd ses pneus.

- **Roues** : deux grandes roues arrière avec axe de rotation au centre exact, deux petites roues avant avec deux axes, un pour rouler et un pour pivoter.
- **Chaque grande roue en morceaux séparés** : pneu, jante, rayons, main courante. Le pneu s'arrache, et la jante nue dessous est finie, pour rouler dessus.
- **Pneu arraché** : une version à plat et une version déchirée posée au sol.
- **Déformation** : tubes du cadre, jantes et repose-pieds assez découpés pour se plier sans cassure visible ; des formes pliées préparées (cadre tordu, roue voilée, dossier plié).
- **Pièces qui se détachent** : repose-pieds, accoudoirs, roue entière.
- **Toile** de l'assise et du dossier : tendue, creusée sous le poids, déchirée.
- **Repères** : assise, deux mains sur les mains courantes, deux mains sur les poignées pour qui pousse, pieds, centre de gravité.
- **Freins** : deux leviers séparés.
- À relier plus tard au système de roues et de déformation des véhicules, s'il convient à un objet aussi léger.

## Armoire à armes (demande de l'utilisateur)

Elle est fabriquée vide, puis garnie quand les armes seront modélisées.

- **Portes** séparées, serrure et poignée, version forcée.
- **Emplacements réglés par des repères** : râtelier vertical pour les armes longues (`Point_ArmeLongue_1`…), crochets ou étagère pour les pistolets (`Point_Pistolet_1`…), tiroir à munitions et à chargeurs.
- **Chaque arme reste un objet à part**, posé sur son repère : on la prend et l'emplacement reste vide.
- **Taille des emplacements** à vérifier avec les vraies armes du jeu dès qu'elles existent. Le Glock 17 peut servir au premier essai (`docs/GLOCK_17.md`).

## Conteneurs (demande de l'utilisateur)

Trois sortes, pour remplir le port sans ralentir le jeu. Vraies tailles : 6,06 m ou 12,19 m de long, 2,44 m de large, 2,59 m de haut.

1. **Mur de conteneurs** : une pile entière en un seul objet, pour les rangées qu'on longe sans y entrer.
   - Seules les faces visibles existent : devant, dessus et côtés. Rien entre deux conteneurs collés, rien dessous.
   - Modules à assembler : pile de 2, 3 ou 4 de haut, avec un bout de rangée et un coin.
   - Une seule matière pour tout le mur. Les couleurs et la rouille changent d'un conteneur à l'autre.
   - De loin, l'ondulation de la tôle passe dans l'image de relief, plus dans la forme.
   - Une collision en simples boîtes : on peut marcher dessus et s'y mettre à couvert.
2. **Conteneur fermé, sans intérieur** : seul, posé n'importe où. Portes fermées et soudées au modèle, aucun fond caché.
3. **Conteneur ouvrable, avec intérieur** : en petit nombre.
   - Deux portes séparées qui tournent à 270 degrés, barres et poignées mobiles, cadenas ou plomb à part.
   - Intérieur complet : plancher en bois, parois ondulées, plafond, anneaux d'arrimage.
   - Repères pour le contenu : caisses, palettes, voiture, planque.
   - L'intérieur est un objet à part, affiché seulement quand une porte s'ouvre ou que le joueur est tout près.

Le même aspect extérieur pour les trois : on ne doit pas deviner de loin lequel s'ouvre. Seul le cadenas ou une porte entrouverte le dit. Aucun nom de vrai transporteur : des numéros inventés.

## Ce qui existe déjà dans le jeu

- L'argent, la banque et les distributeurs : `Assets/Script/Telephone/Banque`. L'argent volé ira dans `Portefeuille`.
- Les objets touchés par une balle : `IShotReceiver`.
- Le verre : `Assets/Script/Glass`.
- Le registre des lieux dit déjà quel bâtiment est un café, une banque ou une pharmacie.

## Ordre proposé

1. Caisse enregistreuse, complète : c'est l'objet qui sert dans tous les commerces.
2. Pharmacie : comptoir, rayonnage, colonne à tiroirs, réfrigérateur, médicaments.
3. Coiffeur : fauteuil, poste avec miroir, bac, outils.
4. Le reste, après l'avis de l'utilisateur sur ces trois lots.
