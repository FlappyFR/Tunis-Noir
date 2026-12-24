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

## Étapes suivantes (chacune validée en jeu avant la suivante)
2. État des pièces et détachement. 3. Vitres. 4. Pneus. 5. Débris, performances, trafic.

## Limites acceptées
Formes de collision rigides ; ailes non détachables (elles font partie de `Body`) ; frottement prolongé
contre un mur non traité à l'étape 1 ; pas de sauvegarde entre deux parties.
