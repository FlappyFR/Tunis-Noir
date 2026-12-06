using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Population de passants sur une zone (par défaut l'objet "Plane" de la scène) :
/// - au lancement, fait apparaître des passants au hasard sur la zone (les passants déjà placés dans la scène comptent) ;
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
    [Tooltip("Sol sur lequel vivent les passants. Vide = l'objet nommé \"Plane\".")]
    [SerializeField] private Collider area = null;
    [Tooltip("Distance minimale au bord de la zone, en mètres.")]
    [SerializeField] private float edgeMargin = 1f;

    [Header("Remplacement des morts")]
    [Tooltip("Temps minimal pendant lequel un corps reste au sol, en secondes.")]
    [SerializeField] private float corpseTime = 10f;
    [Tooltip("Distance minimale au joueur pour faire apparaître un nouveau passant, en mètres.")]
    [SerializeField] private float minSpawnDistance = 12f;

    private class Entry
    {
        public PedestrianAI pedestrian;
        public float deathTime = -1f;
    }

    private readonly List<Entry> population = new List<Entry>();
    private Bounds walkArea;
    private Transform player;
    private int pendingSpawns;
    private float nextCheck;
    private static readonly RaycastHit[] hits = new RaycastHit[16];

    private void Start()
    {
        if (area == null)
        {
            var plane = GameObject.Find("Plane");
            if (plane != null) area = plane.GetComponent<Collider>();
        }
        if (area == null)
        {
            Debug.LogWarning("PedestrianSpawner : aucune zone (pas d'objet \"Plane\" avec un collider). Assigne « Area ».", this);
            enabled = false;
            return;
        }

        walkArea = area.bounds;
        walkArea.Expand(new Vector3(-2f * edgeMargin, 0f, -2f * edgeMargin)); // retire la marge de chaque côté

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
            Register(existing);

        // On complète jusqu'au nombre voulu, n'importe où sur la zone
        int missing = count - population.Count;
        for (int attempt = 0; attempt < missing * 20 && missing > 0; attempt++)
        {
            if (TryFindSpawnPoint(false, out Vector3 point))
            {
                Spawn(point);
                missing--;
            }
        }
        pendingSpawns = Mathf.Max(0, missing);
    }

    private void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.5f;

        for (int i = population.Count - 1; i >= 0; i--)
        {
            var entry = population[i];
            var pedestrian = entry.pedestrian;

            if (pedestrian == null) // détruit par autre chose
            {
                population.RemoveAt(i);
                pendingSpawns++;
                continue;
            }

            // Tombé hors du monde (projeté par-dessus le bord par une voiture, par exemple)
            if (pedestrian.BodyPosition.y < walkArea.min.y - 20f)
            {
                Destroy(pedestrian.gameObject);
                population.RemoveAt(i);
                pendingSpawns++;
                continue;
            }

            if (!pedestrian.IsDead) continue;

            if (entry.deathTime < 0f) entry.deathTime = Time.time;
            if (Time.time - entry.deathTime < corpseTime) continue;
            if (IsVisible(pedestrian.BodyPosition, pedestrian.transform) ||
                IsVisible(pedestrian.BodyPosition + Vector3.up * 0.3f, pedestrian.transform)) continue;

            // Le joueur ne voit plus le corps : il disparaît, un nouveau passant arrivera ailleurs
            Destroy(pedestrian.gameObject);
            population.RemoveAt(i);
            pendingSpawns++;
        }

        // Nouveaux passants, uniquement là où le joueur ne regarde pas
        while (pendingSpawns > 0 && pedestrianPrefab != null)
        {
            bool found = false;
            for (int attempt = 0; attempt < 30 && !found; attempt++)
            {
                if (TryFindSpawnPoint(true, out Vector3 point))
                {
                    Spawn(point);
                    found = true;
                }
            }
            if (!found) break; // on réessaiera au prochain passage
            pendingSpawns--;
        }
    }

    private void Spawn(Vector3 point)
    {
        if (pedestrianPrefab == null) return;
        var pedestrian = Instantiate(pedestrianPrefab, point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        Register(pedestrian);
    }

    private void Register(PedestrianAI pedestrian)
    {
        pedestrian.SetWalkArea(walkArea);
        pedestrian.CorpseLifetime = 0f; // c'est le spawner qui fait disparaître les corps
        population.Add(new Entry { pedestrian = pedestrian });
    }

    private bool TryFindSpawnPoint(bool hiddenFromPlayer, out Vector3 point)
    {
        point = new Vector3(Random.Range(walkArea.min.x, walkArea.max.x), walkArea.max.y, Random.Range(walkArea.min.z, walkArea.max.z));

        // Le sol
        if (!Physics.Raycast(point + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore))
            return false;
        point = hit.point;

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
    private bool IsVisible(Vector3 point, Transform ignore)
    {
        var cam = Camera.main;
        if (cam == null) return false;

        Vector3 viewport = cam.WorldToViewportPoint(point);
        // Petite marge autour de l'écran : un corps à moitié visible compte comme visible
        if (viewport.z <= 0f || viewport.x < -0.1f || viewport.x > 1.1f || viewport.y < -0.1f || viewport.y > 1.1f)
            return false;

        Vector3 origin = cam.transform.position;
        Vector3 toPoint = point - origin;
        float distance = toPoint.magnitude;
        int count = Physics.RaycastNonAlloc(origin, toPoint / distance, hits, distance - 0.1f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var t = hits[i].collider.transform;
            if (ignore != null && t.IsChildOf(ignore)) continue;
            if (player != null && t.IsChildOf(player)) continue;          // le joueur ne se cache pas la vue
            if (t.GetComponentInParent<PedestrianAI>() != null) continue; // les passants non plus
            return false; // un mur, une voiture... cache le point
        }
        return true;
    }

    private void OnDrawGizmos()
    {
        Collider zone = area;
        if (zone == null)
        {
            var plane = GameObject.Find("Plane");
            if (plane != null) zone = plane.GetComponent<Collider>();
        }
        if (zone == null) return;

        Bounds b = zone.bounds;
        b.Expand(new Vector3(-2f * edgeMargin, 0f, -2f * edgeMargin));
        Gizmos.color = new Color(1f, 0.85f, 0f, 0.8f);
        Gizmos.DrawWireCube(new Vector3(b.center.x, b.max.y + 0.05f, b.center.z), new Vector3(b.size.x, 0f, b.size.z));
    }
}
