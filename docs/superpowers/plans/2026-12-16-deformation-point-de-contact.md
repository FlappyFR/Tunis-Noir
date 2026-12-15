# Déformation au point de contact réel — Plan de mise en œuvre

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Les bosses suivent le vrai point de contact physique, avec une taille et une intensité qui dépendent de la vitesse, de l'angle et de l'obstacle.

**Architecture:** Modifications de `VehicleDeformation` et `DeformableMesh` uniquement (scripts de la phase 1). Aucun changement de physique.

**Tech Stack:** Unity 6000.6.12f1, C# 9.

**Spec:** `docs/superpowers/specs/2026-12-15-deformation-vehicules-design.md` §5.1 bis

## Global Constraints

- Ne modifier ni la physique (colliders, Rigidbody, WheelColliders) ni les autres scripts.
- Pas d'allocation par choc.
- Recalage : 0,35 m au plus ; contacts ignorés si `Dot(inward, transform.up) > 0.7` ; facteur d'angle entre 0,35 et 1 ;
  rayon ≤ demi-largeur de l'obstacle + 0,15 m, et ≥ 0,15 m ; courbes exactement celles du §5.1 bis, règle 5.
- Vérification : `python -I Tools/compile_check.py` (exit 0), puis Play mode.

## Review Focus

1. Mur long et fin touché de face : la largeur perpendiculaire doit être grande (pas traité comme un poteau).
2. Terrain (boîte englobante immense) : rayon = celui de la courbe.
3. Contact sans tôle proche (ex. sous la boîte, entre les roues) : pas de recalage absurde, point brut conservé.
4. Chocs répétés au même coin : la bosse se creuse au même endroit (centre = position d'origine).
5. Vitesse relative quasi nulle (voiture poussée) : facteur d'angle = 1, pas de division par zéro.

---

### Task 1: Recalage, filtre du sol, angle, taille de l'obstacle, nouvelles courbes

**Files:**
- Modify: `Assets/Script/DeformableMesh.cs`
- Modify: `Assets/Script/VehicleDeformation.cs`

**Interfaces:**
- Produces (DeformableMesh) : `public bool FindSurfacePoint(Vector3 origin, Vector3 inward, float maxDistance, ref float bestScore, ref Vector3 bestOriginalPoint)` :
  parcourt les groupes de soudure (rejet rapide par boîte locale) et garde celui dont la position **actuelle** est
  la plus proche de la droite `origin + t·inward` avec `t ∈ [-0,05 ; maxDistance]`. Score = distance à la droite.
  Si le score est meilleur, il écrit la position **d'origine** (monde) du groupe. Renvoie vrai s'il a amélioré le score.
- `VehicleDeformation` : champs renommés `dentDepthBySpeed`, `dentRadiusBySpeed` ; `ApplyImpact` garde sa signature.

- [ ] **Step 1:** Retirer tous les messages et champs `DIAGNOSTIC`.
- [ ] **Step 2:** `FindSurfacePoint` dans `DeformableMesh`.
- [ ] **Step 3:** Dans `OnCollisionEnter`, pour chaque contact : filtre du dessous, facteur d'angle, recalage
  (sur tous les meshes dont la boîte agrandie de 0,35 m contient le point), demi-largeur de l'obstacle :
  `tangent = Cross(up, inward)` à plat, `halfWidth = |t.x|·e.x + |t.z|·e.z + |t.y|·e.y` avec `e = collider.bounds.extents`.
  Le rayon et la vitesse retenue sont calculés par contact, donc `Deform` reçoit un rayon et une vitesse par point.
- [ ] **Step 4:** `python -I Tools/compile_check.py` → exit 0.
- [ ] **Step 5:** Commit des deux scripts.

### Task 2: Prefab et validation (avec l'utilisateur)

- [ ] **Step 1:** L'utilisateur ajoute `Glass_4` (Lada ▸ lada_2107 ▸ root ▸ GLTF_SceneRootNode) à « Ne pas déformer » dans `Assets/Prefabs/Lada.prefab`.
- [ ] **Step 2:** Play : coin avant gauche contre un mur → bosse au coin avant gauche seulement ; poteau → bosse étroite ;
  rouler sur des bosses de terrain → aucune déformation ; choc arrière → coffre et pare-chocs arrière.
- [ ] **Step 3:** Commit du prefab.
