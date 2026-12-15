# Dégâts et déformation des véhicules — conception

Date : 2026-12-15
Projet : Tunis Noir (Unity 6000.6.12f1, URP, nouveau Input System)

## 1. Intention

Rendre les accidents spectaculaires et crédibles, dans l'esprit de GTA V : la carrosserie se cabosse
à l'endroit du choc, d'autant plus que le choc est violent, et ces dégâts restent jusqu'à la fin de la
partie. Les pièces (capot, pare-chocs, portières, coffre, ailes, phares, feux, vitres) s'abîment
individuellement et certaines se détachent dans les gros accidents.

Le but est **visuel**. La conduite, la collision et les points de vie actuels ne changent pas.

## 2. Objectifs, non-objectifs, anti-objectifs

**Objectifs**
- Déformation des sommets (mesh) localisée au point d'impact, proportionnelle à la violence du choc.
- Dégâts progressifs et cumulatifs, conservés tant que la voiture existe.
- Pièces endommageables individuellement, avec 3 niveaux : Léger, Moyen, Important.
- Pièces qui pendent (charnière) puis se détachent ; vitres et phares qui se brisent.
- Réutilisable sur n'importe quel modèle de voiture préparé selon les règles de la section 7.
- Assez léger pour les 10 voitures du trafic, plus celle du joueur.

**Non-objectifs (pour cette version)**
- Physique de déformation réaliste type BeamNG (pas de structure, pas de tôle simulée).
- Collision déformée : la BoxCollider de la caisse reste une boîte (comme dans GTA).
- Influence des dégâts sur la conduite (direction faussée, moteur, etc.).
- Dégâts par balles sur les vitres et les phares : les balles touchent aujourd'hui la BoxCollider
  de la caisse (`PlayerWeapons.ApplyHit`). À voir plus tard.
- Réparation des voitures.
- Sauvegarde des dégâts entre deux parties.

**Anti-objectifs (ce qui serait un échec même si « ça marche »)**
- Casser la conduite ou le trafic actuels (CarController, TrafficCar, TrafficSpawner, VehicleDamage).
- Des chutes d'images visibles lors des chocs, ou une mémoire qui explose avec 10 voitures.
- Une carrosserie qui se retourne, traverse l'habitacle ou fait des pics absurdes.
- Des coutures visibles (fentes, éclairage cassé) qui apparaissent dans la tôle après une déformation.
- Un système qui ne marche que sur la Lada.

## 3. État actuel (vérifié)

- Une seule vraie voiture : `Assets/Prefabs/Lada.prefab`. C'est elle que le `TrafficSpawner` de la
  scène fait apparaître. `Assets/Car/Car.prefab` est un prototype en cubes.
- Modèle : `Assets/Models/Car/lada_2107.glb` (Sketchfab), importé par **glTFast** (`com.unity.cloud.gltfast` 6.21.0).
- Hiérarchie du modèle (groupes → meshes) : `Body_0` (carrosserie entière, **un seul mesh de 8 581 sommets** :
  capot, 4 portières, coffre, ailes et toit soudés), `Bumper_3` (les deux pare-chocs en un objet),
  `Glass_4` (toutes les vitres en un mesh), `Lights_5` (phares avant et feux arrière séparés par matériau),
  ainsi que les roues, l'intérieur, les freins, etc. 88 435 sommets au total.
- Physique sur la racine : Rigidbody, BoxCollider de caisse (ajustée au modèle au lancement par
  `CarController.FitCollidersToModel`), 4 WheelColliders.
- Scripts déjà présents :
  - `CarController` : la conduite ;
  - `EnterableVehicle` : monter dans la voiture ;
  - `VehicleDamage` : points de vie (via `Health`), dégâts de choc = (impulsion / masse − seuil) × facteur,
    fumée, feu et carrosserie noircie à 0 PV. Il ignore les passants et le joueur.
  - `TrafficCar` / `TrafficSpawner` : le trafic.
- Pas de framework de tests installé.
- L'éditeur Unity est utilisé ouvert. Les scènes et prefabs se modifient dans l'éditeur.

## 4. Approches envisagées

| Approche | Principe | Pour | Contre |
|---|---|---|---|
| **A. Déformation des sommets en C# (choisie)** | Au choc, on déplace les sommets proches du point d'impact | 100 % natif, localisé, marche sur tout modèle, calcul seulement au moment du choc | Demande des meshes lisibles (Read/Write) et une copie de mesh par voiture abîmée |
| B. Blend shapes sculptées dans Blender | Formes « avant enfoncé », etc., mélangées selon le choc | Rendu très contrôlé | Jamais exactement au point d'impact, travail de sculpture pour chaque voiture |
| C. Déformation dans le shader (GPU) | Les points d'impact sont envoyés au shader, qui déplace les sommets | La plus performante | Modifier chaque matériau dans Shader Graph, difficile à déboguer pour un débutant, invisible pour le code |

**Choix de l'utilisateur : A.**

## 5. Architecture

Uniquement de **nouveaux scripts**, posés à côté des scripts existants. Les scripts existants ne sont pas modifiés.

```
Voiture (racine : Rigidbody, BoxCollider, CarController, VehicleDamage…)
├── VehicleDeformation         ← NOUVEAU : reçoit les chocs, déforme, distribue les dégâts aux pièces
├── Carrosserie (mesh)         ← déformée
├── Capot      + VehiclePart   ← NOUVEAU : vie de la pièce, niveaux, charnière, détachement
├── Portière AVG + VehiclePart
├── Pare-chocs AV + VehiclePart
├── Phare G    + VehiclePart (type Phare : se brise)
├── Vitre …    + VehiclePart (type Vitre : se brise)
└── Roues, intérieur…          ← jamais déformés (liste « Ne pas déformer »)
```

### 5.1 `VehicleDeformation` (sur la racine de la voiture)

- **Écoute les chocs** avec `OnCollisionEnter`, sur l'objet qui porte le Rigidbody (Unity y envoie les
  chocs de tous les colliders enfants).
- **Ignore** les mêmes choses que `VehicleDamage` : ses propres colliders, les passants (`PedestrianAI`),
  le joueur à pied (`ThirdPersonController`). Il ignore aussi les pièces détachées de la voiture.
- **Violence du choc** : `impactSpeed = collision.impulse.magnitude / rb.mass` (même formule que `VehicleDamage`,
  pour que dégâts et déformation restent cohérents). Sous le seuil, il ne se passe rien.
- **Déformation** pour chaque point de contact (au plus 4 par choc, ceux de plus grande impulsion) :
  - rayon d'influence et profondeur qui grandissent avec `impactSpeed` (courbes réglables dans l'Inspector) ;
  - direction de l'enfoncement : celle de `collision.relativeVelocity`, ramenée vers l'intérieur de la voiture ;
    si elle est trop faible, la normale du contact ;
  - atténuation douce du centre vers le bord (smoothstep) : une bosse, pas un trou ;
  - **déplacement total plafonné** par sommet (par défaut 0,25 m depuis la forme d'origine), pour que la tôle
    ne traverse jamais l'habitacle ni les roues ;
  - les sommets qui ont la même position (coutures d'UV, arêtes vives) bougent exactement pareil,
    donc la tôle ne se fend pas.
- **Meshes déformés** : tous les `MeshFilter` sous la voiture, sauf :
  - ceux de la liste « Ne pas déformer » (roues, freins, intérieur, glissés dans l'Inspector) ;
  - ceux des pièces de type Vitre / Phare / Feu (elles se brisent au lieu de se déformer) ;
  - les `SkinnedMeshRenderer`.
- **Copie paresseuse** : un mesh n'est copié (`Instantiate(sharedMesh)`) qu'au premier choc qui le touche.
  Une voiture jamais touchée ne coûte rien. La copie est marquée dynamique (`MarkDynamic`) et détruite avec la voiture.
- **Normales** : recalculées seulement autour de la zone touchée, en gardant les arêtes vives d'origine. Une
  normale n'est lissée qu'avec les faces voisines proches de son orientation d'origine (moins de 60°). Les coutures
  restent invisibles. Les tangentes ne sont pas recalculées (écart négligeable sur une carrosserie).
- **Performance** :
  - seules les pièces dont la boîte englobante (agrandie du rayon) contient le point de contact sont parcourues ;
  - un délai minimal par voiture entre deux déformations (0,1 s) évite qu'un frottement contre un mur
    déforme à chaque pas de physique ;
  - les tables de voisinage (sommets à la même position, faces par sommet) sont construites une fois par mesh
    et partagées entre toutes les voitures qui utilisent le même mesh d'origine.
  - Le calcul reste sur le thread principal. Le passer en Jobs + Burst est une évolution possible, pas nécessaire au départ.
- **Mesh non lisible** (Read/Write désactivé à l'import) : un avertissement clair, une seule fois, qui explique
  quoi cocher, puis ce mesh est ignoré. Le jeu continue normalement.
- **Outil de test** : menu contextuel de l'Inspector « Simuler un choc » (avant / arrière / côté, léger / moyen / fort),
  pour essayer sans conduire.

### 5.1 bis Précision au point de contact réel (ajout du 2026-12-16)

Demande de l'utilisateur : la déformation doit suivre le **vrai point de contact physique** (coin avant gauche
→ coin avant gauche, poteau → bosse très localisée), sans déformer le reste de la carrosserie.

Constat (mesuré sur le modèle) : la voiture n'a qu'une BoxCollider (ajustée par `CarController`). Ses flancs
sont à environ 7 cm des portières (elle englobe les rétroviseurs) et ses angles sont carrés alors que la caisse
est arrondie. Un point de contact peut donc tomber 10 à 20 cm à côté de la tôle.

Approches : A) garder la boîte et recaler chaque contact sur la vraie tôle ; B) plusieurs boîtes (change
l'inertie, donc la conduite) ; C) coque convexe modélisée dans Blender (change la conduite, travail Blender).
**Choix de l'utilisateur : A.** C reste possible en phase 2.

Règles :
1. **Recalage sur la tôle** : depuis le point de contact, on cherche le point de carrosserie (forme actuelle,
   bosses comprises) le plus proche de la droite qui part du contact vers l'intérieur de la voiture, au plus
   à 0,35 m. La bosse est centrée sur la position **d'origine** de ce point, pour que les chocs répétés
   s'additionnent au même endroit. Si rien n'est trouvé, on garde le point de contact brut.
2. **Contacts par le dessous ignorés** : si la direction vers l'intérieur pointe vers le haut de la voiture
   (produit scalaire avec l'axe vertical de la voiture > 0,7), c'est le sol, une bordure ou un atterrissage :
   pas de déformation. Un atterrissage sur le toit, lui, déforme.
3. **Angle d'impact** : la vitesse de choc est multipliée par un facteur entre 0,35 (choc rasant) et 1 (choc de face),
   d'après l'angle entre la vitesse relative et la direction vers l'intérieur.
4. **Taille de l'obstacle** : le rayon de la bosse est limité à la demi-largeur de l'obstacle, mesurée
   perpendiculairement au choc (d'après la boîte englobante du collider touché), plus 0,15 m. Il ne descend
   jamais sous 0,15 m. Un poteau donne une bosse étroite, un mur une bosse large.
5. **Bosses visibles** : courbes plus fortes. Enfoncement (m) selon la vitesse (m/s) : (3 ; 0), (6 ; 0,04),
   (10 ; 0,09), (15 ; 0,15), (25 ; 0,25). Rayon (m) : (3 ; 0,3), (10 ; 0,5), (20 ; 0,8), (30 ; 1,0).
   Les champs sont renommés pour que ces valeurs remplacent celles déjà enregistrées dans le prefab.
6. **Vitres non déformées** : ajoutées à « Ne pas déformer » sur la Lada (`Glass_4`). En phase 2, elles se briseront.
7. Les messages de diagnostic temporaires sont retirés.

### 5.2 `VehiclePart` (sur chaque pièce découpée)

Réglages dans l'Inspector :
- **Type** : Capot, Coffre, Portière, Aile, Pare-chocs avant, Pare-chocs arrière, Phare, Feu arrière, Vitre ;
- **Points de vie de la pièce** ;
- **Peut se détacher** (oui / non) ;
- **Axe de charnière** (pour Capot, Coffre, Portière) : l'axe local de la pièce autour duquel elle pivote.
  Le pivot de la pièce doit être placé sur la charnière dans Blender.

Des valeurs par défaut sensées sont choisies selon le Type : on peut poser le composant sans rien régler.

**Dégâts reçus** : à chaque choc, `VehicleDeformation` donne des dégâts aux pièces proches du point de contact.
La quantité vient de la violence du choc et diminue avec la distance.

**Niveaux** (selon la vie restante de la pièce, seuils réglables) :

| Niveau | Vie restante | Tôles (capot, coffre, portières, ailes, pare-chocs) | Vitres / phares / feux |
|---|---|---|---|
| Intact | 100 % | — | — |
| **Léger** | 66 – 100 % | petites bosses (venues de la déformation) | rien |
| **Moyen** | 33 – 66 % | enfoncements visibles ; le capot et le coffre se soulèvent un peu ; le pare-chocs pend d'un côté | brisé : le mesh disparaît, éclats en particules, la lumière enfant s'éteint |
| **Important** | 0 – 33 % | la portière, le capot ou le coffre s'ouvre et bat sur sa charnière (`HingeJoint` limité) ; à 0 PV, la pièce se détache si elle en a le droit | — |

**Détachement** :
- la pièce quitte la voiture (`SetParent(null)`) ;
- elle reçoit un Rigidbody (masse selon le type) et une BoxCollider à la taille de son mesh ;
- elle part avec la vitesse de la voiture au point de choc ;
- ses collisions avec la voiture d'origine sont ignorées (`Physics.IgnoreCollision`) ;
- elle disparaît au bout de 60 s, ou quand la voiture d'origine est détruite.

**Événements** (pour la suite) : `LevelChanged`, `Detached`, `Broken`.

### 5.3 Niveau global de la voiture

`VehicleDeformation.Level` (Intact / Léger / Moyen / Important) est lu à partir du `Health` déjà géré
par `VehicleDamage`. On ne le modifie pas, on le lit seulement. Ça servira plus tard (affichage, IA, son).

### 5.4 Rayures (phase 3, optionnelle)

Décalques URP (Decal Projector) posés au point d'impact, au niveau Léger et plus. Il faut ajouter la
fonctionnalité « Decal » aux deux renderers (`PC_Renderer` et `Mobile_Renderer`) et créer une texture de rayures.
Nombre de décalques limité par voiture. Phase séparée, faite seulement si les phases 1 et 2 sont validées.

## 6. Compatibilité avec l'existant

- `CarController.FitCollidersToModel` ajuste la BoxCollider au lancement, d'après les meshes visibles.
  Les déformations arrivent plus tard : aucun effet.
- `VehicleDamage` : inchangé. Il garde les points de vie, la fumée et le feu. `Blacken` passe par des
  MaterialPropertyBlock, ce qui marche aussi sur les meshes copiés.
- `TrafficSpawner.TryGetRendererBounds` est utilisé à l'apparition, quand la voiture est encore intacte : aucun effet.
- Les pièces détachées ne sont plus des enfants de la voiture : elles ne sont pas noircies si la voiture brûle ensuite.
  C'est accepté.
- `TrafficSpawner` détruit les voitures trop loin du joueur : leurs dégâts disparaissent avec elles.
  « Durée de la partie » = tant que la voiture existe.

## 7. Préparation des modèles (Blender)

Le modèle de la Lada doit être découpé, puis réexporté en **FBX**. Unity règle la lecture des meshes (case
**Read/Write**) de façon simple et fiable pour un FBX, alors que l'import glTFast actuel n'a pas été vérifié sur ce point.

Règles pour toute voiture endommageable :
1. **Une pièce = un objet** : Carrosserie (caisse + toit), Capot, Coffre, Portière ×4, Aile AV gauche / droite
   (si on veut qu'elles soient séparées ; sinon elles restent dans la caisse), Pare-chocs AV, Pare-chocs AR,
   Phare G / D, Feu AR G / D, Pare-brise, Lunette arrière, vitres latérales (chacune rattachée à sa portière).
2. **Origine (pivot) sur la charnière** : bord avant de la portière, bord arrière du capot, bord avant
   (haut) du coffre. Pour les autres pièces, au centre.
3. **Nommage clair** (`Hood`, `Door_FL`, `Bumper_F`, `Headlight_L`…). Les roues, freins et intérieur gardent
   leurs noms actuels.
4. **Assez de sommets dans les grands panneaux plats** (capot, toit, portières) : sans sommets à l'intérieur
   d'un panneau, aucune bosse n'est possible. Ajouter quelques coupes (loop cuts) si un panneau n'a que ses bords.
5. **Appliquer l'échelle et la rotation** (Apply ▸ All Transforms), axe avant de la voiture cohérent avec le prefab actuel.
6. Export FBX : Apply Scalings = FBX All, Forward = -Z, Up = Y, sans caméras ni lumières.

Côté Unity : cocher **Read/Write** dans les réglages d'import du FBX, puis construire un **nouveau prefab**
`Lada_Damageable` à partir d'une copie de `Lada.prefab`. L'ancien prefab reste intact tant que le nouveau
n'est pas validé. Ensuite, on remplace la voiture dans le `TrafficSpawner`. Les références de roues du
`CarController` (mesh, étrier, WheelCollider) devront être réassignées dans le nouveau prefab.

## 8. Livraison par phases

1. **Phase 1 — Déformation de la carrosserie, sans Blender.** `VehicleDeformation` sur la Lada actuelle.
   La carrosserie d'un seul bloc peut déjà se cabosser. On vérifie d'abord si les meshes glTFast sont lisibles ;
   sinon, on fait l'export FBX dès cette phase.
   Validation : bosses visibles, localisées et progressives ; pas de fente ; pas de chute d'images avec 10 voitures.
2. **Phase 2 — Pièces.** Découpe Blender, export FBX, nouveau prefab, `VehiclePart` : niveaux, charnières,
   détachement, vitres et phares brisés.
3. **Phase 3 — Rayures (optionnelle).** Décalques URP.

Tests : pas de framework de tests dans le projet. Chaque phase est validée en Play mode avec une liste de
vérifications écrite et l'outil « Simuler un choc ». Le Profiler sert à mesurer le coût d'un choc.

## 9. Laissé à l'appréciation de celui qui construit

- Valeurs par défaut exactes des courbes (rayon, profondeur), des seuils et des masses des pièces ; elles
  seront ajustées en jeu.
- Organisation interne du code (classes utilitaires pour les tables de voisinage, etc.).
- Forme exacte des éclats de vitre et de phare (particules simples, sans asset externe).
