using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Population de passants sur le Terrain, autour d'un bâtiment (par défaut "SM_DemoBuilding_3_C") :
/// - au lancement, fait apparaître des passants au hasard sur le Terrain, à moins de "Radius" mètres du bâtiment
///   (jamais dans le bâtiment ni sur son toit ; les passants déjà placés dans la scène comptent) ;
/// - les passants ne s'approchent pas à moins de "Edge Margin" du bord ;
/// - un mort reste au sol au moins "Corpse Time" secondes ; ensuite, dès que le joueur ne voit plus le corps,
///   il disparaît et un nouveau passant apparaît à un endroit que le joueur ne voit pas.
///
/// À placer sur un objet vide, avec le prefab du passant (glisse ton objet Pedestrian dans Assets/Prefabs pour en faire un prefab).
/// </summary>
public class PedestrianSpawner : MonoBehaviour
{
    [Tooltip("Prefab du passant (avec PedestrianAI). Doit venir du dossier Project, pas de la scène.")]
    [SerializeField] private PedestrianAI pedestrianPrefab = null;
    [Tooltip("Nombre de passants à garder en vie en permanence.")]
    [SerializeField] private int count = 10;
    [Tooltip("Terrain sur lequel vivent les passants. Vide = le Terrain actif de la scène.")]
    [SerializeField] private Terrain terrain = null;
    [Tooltip("Bâtiment autour duquel vivent les passants. Vide = l'objet nommé comme ci-dessous.")]
    [SerializeField] private Transform centerObject = null;
    [Tooltip("Nom de l'objet cherché dans la scène si « Center Object » est vide.")]
    [SerializeField] private string centerObjectName = "SM_DemoBuilding_3_C";
    [Tooltip("Distance maximale entre les passants et les murs du bâtiment, en mètres.")]
    [SerializeField] private float radius = 40f;
    [Tooltip("Distance minimale au bord du Terrain, en mètres.")]
    [SerializeField] private float edgeMargin = 1f;

    [Header("Remplacement des morts")]
    [Tooltip("Temps minimal pendant lequel un corps reste au sol, en secondes.")]
    [SerializeField] private float corpseTime = 10f;
    [Tooltip("Un blessé KO est emmené après ce temps, si le joueur est loin et ne le voit pas, en secondes.")]
    [SerializeField] private float koTime = 180f;
    [Tooltip("Distance minimale du joueur pour qu'un blessé KO soit emmené, en mètres.")]
    [SerializeField] private float koDistance = 40f;
    [Tooltip("Distance minimale au joueur pour faire apparaître un nouveau passant, en mètres.")]
    [SerializeField] private float minSpawnDistance = 12f;

    private class Entry
    {
        public PedestrianAI pedestrian;
        public float deathTime = -1f;
        public Personne qui;
    }

    // Toujours les mêmes habitants : le mauvais temps en garde certains chez eux (docs/METEO.md, partie 3)
    private struct Personne { public int nombre; public bool renfort; }
    private readonly List<Personne> dedans = new List<Personne>();
    private int prochainNombre = 7919;
    private Personne Nouveau(bool renfort = false) => new Personne { nombre = prochainNombre++, renfort = renfort };

    private readonly List<Entry> population = new List<Entry>();
    private Bounds walkArea;
    private Bounds buildingFootprint;
    private Transform player;
    private float nextCheck;
    private static readonly RaycastHit[] hits = new RaycastHit[16];

    private void Start()
    {
        if (!ComputeZone(out walkArea, out buildingFootprint))
        {
            Debug.LogWarning("PedestrianSpawner : pas de Terrain ou pas de bâtiment « " + centerObjectName +
                             " » dans la scène. Assigne « Terrain » et « Center Object ».", this);
            enabled = false;
            return;
        }

        var playerController = FindAnyObjectByType<ThirdPersonController>();
        if (playerController != null) player = playerController.transform;

        if (pedestrianPrefab != null && pedestrianPrefab.gameObject.scene.IsValid())
        {
            Debug.LogWarning("PedestrianSpawner : « Pedestrian Prefab » doit être un prefab du dossier Project (glisse le passant " +
                             "de la scène dans Assets/Prefabs, puis glisse ce prefab ici).", this);
            pedestrianPrefab = null;
        }

        // Les passants déjà dans la scène font partie de la population
        foreach (var existing in FindObjectsByType<PedestrianAI>(FindObjectsInactive.Exclude))
        {
            Register(existing);
            population[^1].qui = new Personne { nombre = FichePNJ.De(existing.gameObject).NombrePersonnel };
        }

        // On complète jusqu'au nombre voulu, n'importe où autour du bâtiment
        for (int i = population.Count; i < count; i++) dedans.Add(Nouveau());
        for (int i = Mathf.CeilToInt(count * 0.3f); i > 0; i--) dedans.Add(Nouveau(true)); // ceux des soirs de canicule
        for (int attempt = 0, tries = dedans.Count * 20, i = 0; attempt < tries && i < dedans.Count; attempt++)
        {
            if (!FrequentationMeteo.Sort(dedans[i].nombre, dedans[i].renfort)) { i++; continue; }
            if (!TryFindSpawnPoint(false, out Vector3 point)) continue;
            Spawn(point, dedans[i]);
            dedans.RemoveAt(i);
        }
    }

    private void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.5f;

        for (int i = population.Count - 1; i >= 0; i--)
        {
            var entry = population[i];
            var pedestrian = entry.pedestrian;

            if (pedestrian == null) // rentré chez lui, ou détruit par autre chose
            {
                population.RemoveAt(i);
                dedans.Add(entry.qui);
                continue;
            }

            // Tombé hors du monde (projeté par-dessus le bord par une voiture, par exemple)
            if (pedestrian.BodyPosition.y < walkArea.min.y - 20f)
            {
                Destroy(pedestrian.gameObject);
                population.RemoveAt(i);
                dedans.Add(Nouveau(entry.qui.renfort));
                continue;
            }

            if (!pedestrian.IsDead && !pedestrian.EstKO) continue;

            if (entry.deathTime < 0f) entry.deathTime = Time.time;
            if (Time.time - entry.deathTime < (pedestrian.IsDead ? corpseTime : koTime)) continue;
            // Un blessé KO est emmené par ses proches, loin des yeux du joueur
            if (!pedestrian.IsDead && player != null && Vector3.Distance(player.position, pedestrian.BodyPosition) < koDistance) continue;
            if (IsVisible(pedestrian.BodyPosition, pedestrian.transform) ||
                IsVisible(pedestrian.BodyPosition + Vector3.up * 0.3f, pedestrian.transform)) continue;

            // Le joueur ne voit plus le corps : il disparaît, un nouveau passant arrivera ailleurs
            Destroy(pedestrian.gameObject);
            population.RemoveAt(i);
            dedans.Add(Nouveau(entry.qui.renfort));
        }

        // Nouveaux passants, uniquement là où le joueur ne regarde pas
        for (int i = dedans.Count - 1; i >= 0 && pedestrianPrefab != null; i--)
        {
            if (!FrequentationMeteo.Sort(dedans[i].nombre, dedans[i].renfort)) continue;
            bool found = false;
            for (int attempt = 0; attempt < 30 && !found; attempt++)
            {
                if (TryFindSpawnPoint(true, out Vector3 point))
                {
                    Spawn(point, dedans[i]);
                    found = true;
                }
            }
            if (!found) break; // on réessaiera au prochain passage
            dedans.RemoveAt(i);
        }
    }

    private void Spawn(Vector3 point, Personne qui)
    {
        if (pedestrianPrefab == null) return;
        var pedestrian = Instantiate(pedestrianPrefab, point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        FichePNJ.De(pedestrian.gameObject).NombrePersonnel = qui.nombre;
        Register(pedestrian);
        population[^1].qui = qui;
    }

    private void Register(PedestrianAI pedestrian)
    {
        pedestrian.SetWalkArea(walkArea);
        pedestrian.CorpseLifetime = 0f; // c'est le spawner qui fait disparaître les corps
        population.Add(new Entry { pedestrian = pedestrian });
    }

    private bool TryFindSpawnPoint(bool hiddenFromPlayer, out Vector3 point)
    {
        // Un point au hasard à moins de "radius" mètres des murs (tirage dans la zone, puis on garde ceux assez proches)
        point = new Vector3(Random.Range(walkArea.min.x, walkArea.max.x), 0f, Random.Range(walkArea.min.z, walkArea.max.z));
        Vector3 closest = buildingFootprint.ClosestPoint(new Vector3(point.x, buildingFootprint.center.y, point.z));
        float dx = point.x - closest.x, dz = point.z - closest.z;
        if (dx * dx + dz * dz > radius * radius) return false;

        // Ni dans le bâtiment, ni sur son toit : à au moins 0.5 m de son emprise au sol
        if (IsInsideFootprint(point, 0.5f)) return false;

        // Le sol = la surface du Terrain à cet endroit
        point.y = terrain.SampleHeight(point) + terrain.transform.position.y;

        // Place libre (pas dans un mur, une voiture ou un autre passant)
        if (Physics.CheckCapsule(point + Vector3.up * 0.4f, point + Vector3.up * 1.5f, 0.35f, ~0, QueryTriggerInteraction.Ignore))
            return false;

        if (!hiddenFromPlayer) return true;

        if (player != null && Vector3.Distance(point, player.position) < minSpawnDistance) return false;

        // Ni les pieds, ni le corps, ni la tête ne doivent être visibles
        return !IsVisible(point + Vector3.up * 0.2f, null)
            && !IsVisible(point + Vector3.up * 1.0f, null)
            && !IsVisible(point + Vector3.up * 1.8f, null);
    }

    /// <summary>Le joueur voit-il ce point ? (dans le champ de la caméra et sans obstacle entre les deux)</summary>
    private static bool IsVisible(Vector3 point, Transform ignore) => VuParLeJoueur(point, ignore);

    /// <summary>Le joueur voit-il ce point ? Sert à ne jamais rien faire disparaître sous ses yeux.</summary>
    public static bool VuParLeJoueur(Vector3 point, Transform ignore)
    {
        var cam = OeilDuJoueur.Camera; // la caméra du joueur n'a pas toujours l'étiquette MainCamera
        if (cam == null) return false;

        Vector3 viewport = cam.WorldToViewportPoint(point);
        // Petite marge autour de l'écran : un corps à moitié visible compte comme visible
        if (viewport.z <= 0f || viewport.x < -0.1f || viewport.x > 1.1f || viewport.y < -0.1f || viewport.y > 1.1f)
            return false;

        var joueur = JoueurDansLaRue.Lire();
        Vector3 origin = cam.transform.position;
        Vector3 toPoint = point - origin;
        float distance = toPoint.magnitude;
        int count = Physics.RaycastNonAlloc(origin, toPoint / distance, hits, distance - 0.1f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var t = hits[i].collider.transform;
            if (ignore != null && t.IsChildOf(ignore)) continue;
            if (joueur.existe && (t.IsChildOf(joueur.racine) || joueur.enVoiture && t.IsChildOf(joueur.vehicule))) continue; // ni le joueur ni sa voiture ne lui cachent la vue
            if (t.GetComponentInParent<PedestrianAI>() != null) continue; // les passants non plus
            return false; // un mur, une voiture... cache le point
        }
        return true;
    }

    private bool IsInsideFootprint(Vector3 p, float margin)
    {
        return p.x > buildingFootprint.min.x - margin && p.x < buildingFootprint.max.x + margin
            && p.z > buildingFootprint.min.z - margin && p.z < buildingFootprint.max.z + margin;
    }

    /// <summary>
    /// Zone de vie des passants : l'emprise du bâtiment agrandie de "radius" de chaque côté, limitée au Terrain.
    /// </summary>
    private bool ComputeZone(out Bounds zone, out Bounds footprint)
    {
        zone = default;
        footprint = default;

        if (terrain == null) terrain = Terrain.activeTerrain;
        if (centerObject == null && !string.IsNullOrEmpty(centerObjectName))
        {
            var go = GameObject.Find(centerObjectName);
            if (go == null) // copie renommée automatiquement, ex. "SM_DemoBuilding_3_C (1)"
                foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                    if (t.name.StartsWith(centerObjectName)) { go = t.gameObject; break; }
            if (go != null) centerObject = go.transform;
        }
        if (terrain == null || centerObject == null || terrain.terrainData == null) return false;

        // Emprise du bâtiment : ses colliders, sinon ses meshes visibles, sinon un point
        bool found = false;
        foreach (var c in centerObject.GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger) continue;
            if (!found) { footprint = c.bounds; found = true; } else footprint.Encapsulate(c.bounds);
        }
        if (!found)
            foreach (var r in centerObject.GetComponentsInChildren<Renderer>())
            {
                if (!found) { footprint = r.bounds; found = true; } else footprint.Encapsulate(r.bounds);
            }
        if (!found) footprint = new Bounds(centerObject.position, Vector3.zero);

        Vector3 tPos = terrain.transform.position;
        Vector3 tSize = terrain.terrainData.size;
        float minX = Mathf.Max(footprint.min.x - radius, tPos.x + edgeMargin);
        float maxX = Mathf.Min(footprint.max.x + radius, tPos.x + tSize.x - edgeMargin);
        float minZ = Mathf.Max(footprint.min.z - radius, tPos.z + edgeMargin);
        float maxZ = Mathf.Min(footprint.max.z + radius, tPos.z + tSize.z - edgeMargin);
        if (maxX <= minX || maxZ <= minZ) return false;

        zone = new Bounds();
        zone.SetMinMax(new Vector3(minX, tPos.y, minZ), new Vector3(maxX, tPos.y + tSize.y, maxZ));
        return true;
    }

    // Zone affichée dans la vue Scene : recalculée deux fois par seconde au plus
    // (la recherche du bâtiment parcourt toute la scène, trop lent pour chaque rafraîchissement de l'éditeur)
    private float gizmoNextCompute;
    private bool gizmoOk;
    private Bounds gizmoZone, gizmoFootprint;

    private void OnDrawGizmos()
    {
        float now = Time.realtimeSinceStartup;
        if (now >= gizmoNextCompute || now < gizmoNextCompute - 1f)
        {
            Terrain savedTerrain = terrain;
            Transform savedCenter = centerObject;
            gizmoOk = ComputeZone(out gizmoZone, out gizmoFootprint);
            if (!Application.isPlaying) { terrain = savedTerrain; centerObject = savedCenter; }
            gizmoNextCompute = now + 0.5f;
        }
        if (!gizmoOk) return;
        Bounds b = gizmoZone, footprint = gizmoFootprint;

        Gizmos.color = new Color(1f, 0.85f, 0f, 0.8f);
        float y = footprint.min.y + 0.1f;
        Gizmos.DrawWireCube(new Vector3(b.center.x, y, b.center.z), new Vector3(b.size.x, 0f, b.size.z));
        // Rayon autour du bâtiment
        Vector3 c = new Vector3(footprint.center.x, y, footprint.center.z);
        Vector3 half = new Vector3(footprint.extents.x + radius, 0f, footprint.extents.z + radius);
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawWireCube(c, new Vector3(footprint.size.x, 0f, footprint.size.z));
        Gizmos.DrawLine(c + new Vector3(-half.x, 0f, 0f), c + new Vector3(half.x, 0f, 0f));
        Gizmos.DrawLine(c + new Vector3(0f, 0f, -half.z), c + new Vector3(0f, 0f, half.z));
    }
}
