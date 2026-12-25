# Dégâts avancés des véhicules (Carthago406) — conception

Date : 2026-12-24. Complète `2026-12-15-deformation-vehicules-design.md` (la Lada garde ce système).
Architecture et option de collision B approuvées par l'utilisateur.

## Intention
Accidents crédibles, dans l'esprit des grands jeux en monde ouvert : tôle froissée à l'endroit du choc, pièces
qui se détachent, vitres et pneus destructibles. **Priorité : déformation géométrique, localisée, persistante,
liée aux collisions physiques.** Aucun hasard : deux chocs identiques donnent le même résultat.
Réutilisable sur d'autres voitures sans réécrire les scripts. Ne pas casser la Lada, le trafic ni les piétons.

## Approches de collision
- A. Une boîte pour toute la voiture : simple, mais le contact tombe à côté de la tôle, pièce touchée inconnue.
- **B. Une forme convexe par pièce (choisie)** : contact précis, pièce connue. Inertie fixée à celle de la boîte.
- C. Collision qui suit la tôle déformée : trop coûteuse.

## Architecture
| Script | Rôle | Étape |
|---|---|---|
| `VehicleDeformation` (étendu), `DeformableMesh` | Froissement de la tôle | 1 |
| `VehicleDamageData` (ScriptableObject) | Réglages par modèle : résistances, seuils, masses | 2 |
| `VehicleDamageManager` | État de chaque pièce, distribution des dégâts | 2 |
| `VehicleDetachableParts` | Fixations, pièces qui pendent puis tombent | 2 |
| `VehicleGlassDamage` | Fissures puis casse, vitre par vitre | 3 |
| `VehicleTireDamage` | Crevaison, adhérence et direction par roue | 4 |
| `DebrisPool` | Débris recyclés et limités | 2, complété en 3 et 5 |

`VehicleDamage` garde les points de vie globaux, la fumée et le feu.

## Étape 1 — Collisions par pièce et froissement
- Formes `COL_*` en MeshCollider convexe, enfants de leur pièce. La BoxCollider reste, **désactivée** :
  elle donne encore les dimensions aux autres scripts. `EnterableVehicle.ClosestBodyPoint` remplace
  `Collider.ClosestPoint`, qui rend le point demandé quand le collider est désactivé.
- Avec plusieurs formes, Unity envoie un message par paire de colliders : l'impulsion d'un même pas de physique
  est additionnée avant de calculer la violence du choc (`VehicleDeformation` et `VehicleDamage`).
- Froissement : la tôle est comprimée contre le plan de l'obstacle, sur la largeur de celui-ci. L'enfoncement
  diminue avec la profondeur (jamais de retournement) et sur les bords.
- Zones : avant et arrière souples, habitacle rigide, avec transition douce.
- Durcissement : une tôle déjà enfoncée résiste davantage.
- Plis : petit décalage fixe, qui dépend seulement de la position dans la voiture (continu entre les pièces).
- Tout se calcule dans le repère de la voiture. Mise à jour des meshes étalée sur plusieurs images, visibles d'abord.
- Désactivé par défaut (`advancedCrush`) : la Lada ne change pas.
- Non déformés : roues, intérieur, sièges, volant.

## Étape 2 — Pièces détachables (réalisée le 2026-12-25)
- `VehicleDamageManager` reçoit chaque choc (`VehicleDeformation.Crushed`) et le distribue. Décision immédiate,
  création des pièces et éclats étalée sur plusieurs images (2 ms par image).
- Choc reçu par une pièce = vitesse du choc × part du froissement qui l'atteint. Fatigue : la moitié du pire choc
  passé s'ajoute (`ImpactWear`), donc des petits chocs comptent au plus double.
- Trois états : accrochée → pend (HingeJoint sur la vraie charnière ; pare-chocs par l'extrémité opposée au choc) → arrachée.
- Une pièce décrochée sort de la hiérarchie de la voiture, garde ses bosses, a son propre LODGroup, et traverse la voiture
  tant qu'elle ne s'en est pas éloignée. 32 pièces tombées au plus dans le jeu.
- Rétroviseurs : trigger tant qu'ils sont accrochés, pour qu'un poteau ne stoppe pas la voiture.
- Vent : soulève le capot ouvert, l'arrache au-delà de 100 km/h.

## Étape 3 — Vitres (réalisée le 2026-12-25)
- Pare-brise feuilleté : fissures centrées sur le point le plus proche du choc (3 au plus), puis il cède.
  Autres vitres et phares : verre trempé, éclatent d'un coup.
- Éclats du modèle `Carthago406_Debris`, mouvement calculé sans Rigidbody ni collider (`GlassShards`), 400 au plus.

## Chocs plus réalistes (2026-12-25)
- Violence mesurée sur 3 pas de physique (60 ms), perpendiculairement à l'obstacle, au contact et au centre de la voiture.
- Les formes de collision suivent la tôle froissée (`DeformableCollider`, 16 formes d'environ 200 sommets) :
  l'option C, écartée à l'étape 1 pour son coût sur les vrais meshes, est abordable sur ces formes simples.
- Plis étirés en travers de la voiture.

## Étapes suivantes (chacune validée en jeu avant la suivante)
4. Pneus (fait, voir plus bas). 5. Performances avec beaucoup de trafic.

## Limites acceptées
Formes de collision convexes (un creux en V est rempli) ; ailes non détachables (elles font partie de `Body`) ; frottement prolongé
contre un mur non traité ; pas de sauvegarde entre deux parties.

## Suite du 25/12/2026 : roues, fumée, vitres, peinture

- **Roues** (`VehicleWheelDamage`) : la roue la plus proche d'un choc reçu > 6 m/s garde un décalage (12° max à l'avant, 5° à l'arrière),
  perd jusqu'à 20 % d'adhérence, et le braquage jusqu'à 30 %. Inclinaison visuelle seulement. Pneu crevé à 11 m/s reçus, jante après 500 m.
  La résistance du pneu est une force au contact, jamais un `brakeTorque` : avec le moteur, il bloquerait la roue.
- **Moteur** (`VehicleEngineSmoke`) : dégât seulement si le choc atteint le compartiment moteur ; fumée lente ou brutale selon le choc ; feu si la voiture est détruite et le moteur touché.
- **Verre** (`GlassPane`, `VehicleGlassDamage`, `BreakableGlass`) : trempé, feuilleté, fenêtre ou phare. Grains au sol (`GlassGrains`, 4000 max, simulation figée une fois posés).
- **Peinture** (`PaintDamage.shader`) : rayures par frottement (`VehicleContactFx`), écailles là où la tôle plie.
- **Réparation** : `VehicleDamage.Repair()` remet tout à neuf.
- Matériaux recréables par Tools > Tunis Noir > Créer les effets des véhicules. Sources des textures : `Assets/Textures/VehicleFx/SOURCES.md`.
- Reste à faire : sons.
