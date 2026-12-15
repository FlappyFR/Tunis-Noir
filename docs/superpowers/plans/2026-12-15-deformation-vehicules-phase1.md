# Déformation des véhicules — Phase 1 (carrosserie) — Plan de mise en œuvre

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** La carrosserie de la Lada actuelle se cabosse au point de choc, proportionnellement à la violence du choc, et le reste tant que la voiture existe.

**Architecture:** Trois nouveaux fichiers, sans modifier les scripts existants :
- `MeshTopology` : données de voisinage d'un mesh, calculées une fois et partagées entre les voitures ;
- `DeformableMesh` : la copie déformable d'un mesh d'une voiture, avec l'enfoncement et le recalcul local des normales ;
- `VehicleDeformation` : le composant posé sur la voiture ; il reçoit les chocs et pilote les `DeformableMesh`.

**Tech Stack:** Unity 6000.6.12f1, C# 9, URP, API `Mesh` native (`GetVertices` / `SetVertices` / `SetNormals`).

**Spec:** `docs/superpowers/specs/2026-12-15-deformation-vehicules-design.md` (sections 5.1, 5.3, 6, 8 phase 1)

## Global Constraints

- Ne modifier aucun script existant (`CarController`, `VehicleDamage`, `TrafficCar`, `TrafficSpawner`, …).
- Violence du choc : `impactSpeed = collision.impulse.magnitude / rb.mass`. Seuil par défaut 3 m/s (= `VehicleDamage.impactThreshold`).
- Ignorer : ses propres colliders, `PedestrianAI`, `ThirdPersonController` (même filtre que `VehicleDamage.OnCollisionEnter`).
- Au plus 4 points de contact par choc ; délai minimal de 0,1 s entre deux déformations d'une même voiture.
- Déplacement total plafonné à 0,25 m par sommet, mesuré en mètres monde depuis la forme d'origine.
- Normales lissées seulement avec les faces dont la normale d'origine est à moins de 60° de celle du sommet.
- Copie du mesh seulement au premier choc qui le touche ; copie détruite avec la voiture.
- Mesh non lisible (`!mesh.isReadable`) : un seul `Debug.LogWarning` par mesh d'origine, puis il est ignoré.
- Nouveau Input System uniquement (pas de `UnityEngine.Input`).
- Chaque nouveau fichier sous `Assets/` a son `.meta` commité avec lui.
- Commentaires et textes de l'Inspector en français, comme le reste du projet.
- Pas de framework de tests : chaque tâche se vérifie par la compilation (`python -I Tools/compile_check.py`) puis en Play mode.

## Review Focus

1. **Coutures d'UV / arêtes vives** (sommets dupliqués à la même position) : après un choc, aucune fente ni bord d'éclairage cassé → vérifié à la Tâche 4, étape 4 (regarder de près un coin de capot et une arête de portière après « avant fort »).
2. **Échelle non uniforme ou rotation du modèle** (glTF importé sous `root` / `GLTF_SceneRootNode`) : la bosse doit tomber au point de choc, avec la bonne taille en mètres → Tâche 2, calcul en monde ; vérifié à la Tâche 4, étape 3 (bosse à l'avant après « avant moyen », pas ailleurs).
3. **Chocs répétés au même endroit** : la bosse s'approfondit mais ne dépasse jamais 0,25 m et ne se retourne pas → Tâche 4, étape 5 (« avant fort » ×10).
4. **Frottement prolongé contre un mur** (`OnCollisionEnter` répété, petits chocs) : pas de déformation à chaque pas de physique ni de chute d'images → délai 0,1 s (Tâche 3) ; vérifié à la Tâche 4, étape 6.
5. **Mesh glTFast non lisible** : la voiture roule normalement, un avertissement clair apparaît une seule fois → Tâche 2 ; vérifié à la Tâche 4, étape 2. Si c'est le cas, appliquer la Tâche 5.

---

### Task 1: Topologie partagée d'un mesh + outil de vérification de compilation

**Files:**
- Create: `Assets/Script/MeshTopology.cs` (+ `.meta`)
- Create: `Tools/compile_check.py`

**Interfaces:**
- Produces :
  - `public sealed class MeshTopology`
  - `public static MeshTopology Get(Mesh source)` : résultat en cache, une fois par mesh d'origine (`Dictionary<Mesh, MeshTopology>` statique). Renvoie `null` si `!source.isReadable`.
  - `public readonly Vector3[] originalVertices; public readonly Vector3[] originalNormals; public readonly int[] triangles;`
  - `public readonly int[] weldOf;` : groupe de soudure de chaque sommet (sommets à la même position, arrondie à 1e-4).
  - `public readonly int[][] trianglesOfWeld;` : indices de triangles (index du triangle, pas du sommet) touchant chaque groupe.
  - `public readonly Vector3[] originalFaceNormals;` : normale unitaire de chaque triangle dans la forme d'origine.
  - `public readonly int[][] verticesOfWeld;`
  - Si `source.normals` est vide : normales calculées par `RecalculateNormals` sur une copie temporaire, détruite ensuite.

- [ ] **Step 1: Créer `Tools/compile_check.py`**

Le script lit `Assembly-CSharp.csproj` (références `HintPath` et `DefineConstants`), prend tous les `Assets/**/*.cs` hors des dossiers `Editor`, écrit un fichier `.rsp` dans le dossier temporaire du système, et lance :
`"C:/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Data/NetCoreRuntime/dotnet.exe" ".../Editor/Data/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll" @rsp` avec `-target:library -nostdlib+ -langversion:9.0 -nowarn:0169,0414,0649`, sortie dans le dossier temporaire. Il affiche les erreurs et quitte avec le code de csc. Si le `.csproj` est absent, le message est : « Ouvre le projet une fois dans Unity pour générer Assembly-CSharp.csproj ».

- [ ] **Step 2: Vérifier que l'outil marche sur le projet actuel**

Run: `python -I Tools/compile_check.py`
Expected : code de sortie 0, aucune ligne `error CS`.

- [ ] **Step 3: Écrire `MeshTopology.cs`**

Soudure : clé = position arrondie (`Mathf.RoundToInt(v * 10000)` sur x, y, z) dans un `Dictionary<Vector3Int, int>`. Tout est calculé dans le constructeur privé, à partir de `GetVertices`, `GetNormals` et `triangles`.

- [ ] **Step 4: Compiler**

Run: `python -I Tools/compile_check.py` — Expected : code 0.

- [ ] **Step 5: Créer le `.meta`** (format `MonoImporter` identique à `Assets/Script/HealthBarRenderer.cs.meta`, avec un nouveau GUID `uuid4().hex`).

- [ ] **Step 6: Commit**

```bash
git add Tools/compile_check.py Assets/Script/MeshTopology.cs Assets/Script/MeshTopology.cs.meta
git commit -m "Topologie partagée des meshes pour la déformation + outil de compilation"
```

### Task 2: Mesh déformable

**Files:**
- Create: `Assets/Script/DeformableMesh.cs` (+ `.meta`)

**Interfaces:**
- Consumes : `MeshTopology.Get(Mesh)` et ses champs (Tâche 1).
- Produces :
  - `public sealed class DeformableMesh` (classe C# simple, pas un MonoBehaviour)
  - `public static DeformableMesh TryCreate(MeshFilter filter)` : `null` si pas de mesh ou mesh non lisible (avertissement unique par mesh d'origine : « Déformation : le mesh « X » n'est pas lisible. Sélectionne le modèle dans Assets, coche Read/Write dans l'onglet Model puis Apply. »). Ne copie **pas** encore le mesh.
  - `public Bounds WorldBounds` : `Renderer.bounds` du filtre.
  - `public bool Dent(Vector3 worldPoint, Vector3 worldDirection, float radius, float depth, float maxDisplacement)` : renvoie vrai si au moins un sommet a bougé. Au premier appel qui bouge quelque chose : `filter.sharedMesh = Object.Instantiate(original)` puis `MarkDynamic()`.
  - `public void Dispose()` : détruit la copie si elle existe.

- [ ] **Step 1: Écrire `DeformableMesh.cs`**

Algorithme de `Dent` (tout en monde, pour gérer échelle et rotation) :
```
M = filter.transform.localToWorldMatrix ; Minv = worldToLocalMatrix
dir = worldDirection.normalized
pour chaque groupe de soudure g (un sommet représentant r = verticesOfWeld[g][0]) :
    wOrig = M.MultiplyPoint3x4(originalVertices[r])
    t = |wOrig - worldPoint| / radius ; si t >= 1 → continuer
    f = 1 - t*t*(3 - 2t)                       // smoothstep inversé
    wCur = M.MultiplyPoint3x4(current[r])
    offset = (wCur - wOrig) + dir * depth * f
    si |offset| > maxDisplacement → offset = offset.normalized * maxDisplacement
    nouvelle position locale = Minv.MultiplyPoint3x4(wOrig + offset)
    l'écrire pour TOUS les sommets de verticesOfWeld[g] ; marquer g comme touché
```
On mesure la distance à la position **d'origine**, pour qu'une bosse ne « glisse » pas au fil des chocs.

Normales, seulement autour de la zone touchée :
- triangles concernés = union de `trianglesOfWeld[g]` pour les groupes touchés ;
- sommets concernés = les 3 sommets de chacun de ces triangles ;
- normale de face actuelle (non normalisée, donc pondérée par l'aire) pour chaque triangle des groupes de ces sommets ;
- pour chaque sommet concerné v : somme des faces de `trianglesOfWeld[weldOf[v]]` telles que `Vector3.Dot(originalFaceNormals[t], originalNormals[v]) > 0.5f` (cos 60°). Résultat normalisé ; s'il est nul, on garde l'ancienne normale.

Puis `SetVertices(current)`, `SetNormals(normals)`, `RecalculateBounds()`. Les tableaux `current` et `normals` sont alloués une fois, au premier enfoncement. Les ensembles de groupes et de triangles sont des `HashSet<int>` / `List<int>` réutilisés (pas d'allocation à chaque choc).

- [ ] **Step 2: Compiler**

Run: `python -I Tools/compile_check.py` — Expected : code 0.

- [ ] **Step 3: Créer le `.meta`, puis commit**

```bash
git add Assets/Script/DeformableMesh.cs Assets/Script/DeformableMesh.cs.meta
git commit -m "Mesh déformable : enfoncement localisé et normales recalculées sur place"
```

### Task 3: Composant `VehicleDeformation`

**Files:**
- Create: `Assets/Script/VehicleDeformation.cs` (+ `.meta`)

**Interfaces:**
- Consumes : `DeformableMesh.TryCreate`, `Dent`, `WorldBounds`, `Dispose` (Tâche 2) ; `Health.Normalized` et `Health.IsDead` (existant).
- Produces (pour la phase 2) :
  - `public enum VehicleDamageLevel { Intact, Light, Medium, Heavy }` (dans le même fichier)
  - `[RequireComponent(typeof(Rigidbody))] public class VehicleDeformation : MonoBehaviour`
  - `public bool ApplyImpact(Vector3 worldPoint, Vector3 worldDirection, float impactSpeed)` : déforme les meshes proches ; vrai si quelque chose a bougé.
  - `public VehicleDamageLevel Level { get; }` : d'après le `Health` de la voiture. Intact si `Normalized >= 0.999`, Light si > 0.66, Medium si > 0.33, sinon Heavy. Intact si pas de `Health`.
  - `public event System.Action<Vector3, float> Impacted;` (point monde, impactSpeed), déclenché après chaque `ApplyImpact` qui a déformé.

Champs dans l'Inspector (avec `[Tooltip]` en français) :
- `impactThreshold = 3f`
- `AnimationCurve depthBySpeed` : (3 ; 0), (8 ; 0,03), (15 ; 0,10), (25 ; 0,20), en m/s → mètres
- `AnimationCurve radiusBySpeed` : (3 ; 0,25), (15 ; 0,6), (30 ; 1,0)
- `maxDisplacement = 0.25f`
- `cooldown = 0.1f`
- `Transform[] doNotDeform` (« Ne pas déformer » : roues, freins, intérieur…)

- [ ] **Step 1: Écrire `VehicleDeformation.cs`**

- `Start` (et non `Awake`, pour passer après `CarController.FitCollidersToModel`) : `DeformableMesh.TryCreate` pour chaque `MeshFilter` enfant qui n'est pas sous un élément de `doNotDeform`. Les `SkinnedMeshRenderer` sont ignorés.
- `OnCollisionEnter` : même filtre que `VehicleDamage` ; `impactSpeed` comme dans les Global Constraints ; si `≤ impactThreshold` ou si le délai n'est pas écoulé, on sort. Sinon : `collision.GetContacts(buffer)` (tableau statique de 16), on garde les 4 de plus forte `impulse.magnitude`, et on appelle `ApplyImpact` pour chacun.
- Direction pour un contact :
  ```
  inward = contact.normal ; si Dot(inward, rb.worldCenterOfMass - contact.point) < 0 → inward = -inward
  rel = collision.relativeVelocity
  dir = rel.sqrMagnitude > 1 ? (rel.normalized * 0.6f + inward * 0.4f) : inward
  si Dot(dir, inward) < 0 → dir = inward      // jamais vers l'extérieur
  ```
- `ApplyImpact` : `radius = radiusBySpeed.Evaluate(s)`, `depth = depthBySpeed.Evaluate(s)` ; appelle `Dent` seulement sur les meshes dont `WorldBounds` agrandie de `radius` contient le point.
- `OnDestroy` : `Dispose()` de chaque `DeformableMesh`.
- Test dans l'Inspector, en Play mode seulement (`[ContextMenu]`) : « Simuler un choc/Avant léger | Avant moyen | Avant fort | Arrière moyen | Côté gauche moyen | Côté droit moyen », avec léger = 6, moyen = 12, fort = 22 m/s. Le point est pris sur la face de la `BoxCollider` de la voiture dans cette direction, à mi-hauteur. La direction pointe vers le centre. Le délai est ignoré.

- [ ] **Step 2: Compiler**

Run: `python -I Tools/compile_check.py` — Expected : code 0.

- [ ] **Step 3: Créer le `.meta`, puis commit**

```bash
git add Assets/Script/VehicleDeformation.cs Assets/Script/VehicleDeformation.cs.meta
git commit -m "VehicleDeformation : la carrosserie se cabosse au point de choc"
```

### Task 4: Installation sur la Lada et validation en Play mode (faite avec l'utilisateur)

**Files:**
- Modify (dans l'éditeur, par l'utilisateur) : `Assets/Prefabs/Lada.prefab`

- [ ] **Step 1: Installer le composant (instructions pas à pas à donner à l'utilisateur)**

Ouvrir `Assets/Prefabs/Lada.prefab` (double-clic) ▸ sélectionner la racine `Lada` ▸ Add Component ▸ `VehicleDeformation`. Remplir « Ne pas déformer » en glissant : `KAMA_E224_FL_19`, `KAMA_E224_FR_20`, `KAMA_E224_RL_21`, `KAMA_E224_RR_22`, `Brakes_FL_12`, `Brakes_FR_13`, `Brakes_RL_14`, `Brakes_RR_15`, `INTERIOR_16`, `INTERIOR_2_17`, `INTERIOR_3_18`, `Steering wheel_8`, `Suspension_9`, et les objets roues et étriers du prefab (`FL_Wheel`, `FR_Wheel`, `RL_Wheel`, `RR_Wheel`, `FL_Brake`, `FR_Brake`, `RL_Brake`, `RR_Brake`). Enregistrer le prefab.

- [ ] **Step 2: Lisibilité des meshes**

Play. Expected : aucun avertissement « n'est pas lisible » dans la Console. S'il y en a un → Tâche 5, puis reprendre ici.

- [ ] **Step 3: Bosse localisée**

En Play, sélectionner une Lada ▸ ⋮ du composant ▸ « Simuler un choc/Avant moyen ». Expected : une bosse à l'avant seulement, la taille d'une main ouverte à un bras.

- [ ] **Step 4: Pas de couture**

« Avant fort », puis regarder de près les arêtes du capot et des ailes. Expected : pas de fente, pas de bande d'éclairage cassée.

- [ ] **Step 5: Progressif et plafonné**

« Avant léger » sur une autre Lada : à peine visible. Puis « Avant fort » ×10 sur la même. Expected : la bosse s'approfondit puis se stabilise ; la tôle ne traverse ni le moteur ni l'intérieur.

- [ ] **Step 6: En conduisant**

Conduire contre un mur à 20, 50, puis 90 km/h ; frotter un mur longuement. Expected : dégâts croissants ; pas de saccade (Window ▸ Analysis ▸ Profiler : `VehicleDeformation.OnCollisionEnter` sous 1 ms par choc) ; la conduite, le trafic, la barre de vie, la fumée et le feu fonctionnent comme avant.

- [ ] **Step 7: Plusieurs voitures**

Laisser le trafic tourner (10 voitures) et provoquer des accidents. Expected : pas de chute d'images ; une Lada jamais touchée garde le mesh partagé (dans l'Inspector du MeshFilter, le mesh porte toujours son nom d'origine, sans « (Clone) »).

- [ ] **Step 8: Commit du prefab**

```bash
git add Assets/Prefabs/Lada.prefab
git commit -m "Lada : déformation de la carrosserie activée"
```

### Task 5 (seulement si la Tâche 4, étape 2, échoue) : rendre les meshes lisibles

- [ ] **Step 1:** Sélectionner `Assets/Models/Car/lada_2107.glb` et chercher dans l'Inspector une option de lisibilité des meshes de glTFast. Si elle existe : la cocher, Apply, puis reprendre la Tâche 4 à l'étape 2.
- [ ] **Step 2:** Sinon : Blender ▸ File ▸ Import ▸ glTF ▸ `lada_2107.glb` ▸ export FBX (Apply Scalings = FBX All, Forward = -Z, Up = Y, sans caméras ni lumières) vers `Assets/Models/Car/lada_2107.fbx`. Dans Unity, sur le FBX : onglet Model ▸ cocher **Read/Write** ▸ Apply. Créer le prefab `Lada_Damageable` (copie de `Lada.prefab`) en remplaçant le modèle, réassigner les roues du `CarController`, puis reprendre la Tâche 4 sur ce prefab. Commit du FBX, de son `.meta` et du prefab.
