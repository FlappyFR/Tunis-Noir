using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Circulation autour du joueur :
///  - fait apparaître des voitures au hasard sur les routes peintes du Terrain, à moins de "Radius" mètres du joueur ;
///  - après le lancement, elles apparaissent seulement là où le joueur ne les voit pas, et pas trop près de lui ;
///  - une voiture qui s'éloigne au-delà de "Radius" disparaît aussitôt (une autre la remplace ailleurs) ;
///  - une voiture coincée trop longtemps disparaît dès que le joueur ne la regarde plus ;
///  - une voiture prise par le joueur ne fait plus partie de la circulation (elle ne disparaît plus) ;
///  - chaque voiture qui apparaît a "Road Rage Chance" de chances d'avoir un conducteur en Road Rage ;
///  - une voiture cassée reste sur place (épave) et laisse sa place à une nouvelle ; l'épave disparaît
///    quand elle sort du rayon, ou quand le joueur ne la voit plus après "Wreck Lifetime" secondes.
///
/// À placer sur un objet vide, avec un ou plusieurs prefabs de voiture (objets avec CarController, glissés dans Assets/Prefabs).
/// Le RoadNetwork (lecture des routes du Terrain) est ajouté automatiquement s'il n'existe pas dans la scène.
/// </summary>
public class TrafficSpawner : MonoBehaviour
{
    [Tooltip("Prefabs de voitures (avec CarController). Doivent venir du dossier Project, pas de la scène.")]
    [SerializeField] private CarController[] carPrefabs = new CarController[0];
    [Tooltip("Nombre de voitures autour du joueur.")]
    [SerializeField] private int maxCars = 10;
    [Tooltip("Rayon autour du joueur, en mètres : les voitures apparaissent dedans et disparaissent dès qu'elles en sortent.")]
    [SerializeField] private float radius = 100f;
    [Tooltip("Distance minimale au joueur pour faire apparaître une voiture pendant le jeu, en mètres.")]
    [SerializeField] private float minSpawnDistance = 40f;
    [Tooltip("Distance minimale au joueur pour les voitures placées au lancement, en mètres.")]
    [SerializeField] private float minStartDistance = 15f;
    [Tooltip("Distance minimale entre deux voitures à l'apparition, en mètres.")]
    [SerializeField] private float spawnSpacing = 15f;
    [Tooltip("Chance qu'une voiture qui apparaît soit en Road Rage (0.1 = 10 %).")]
    [Range(0f, 1f)]
    [SerializeField] private float roadRageChance = 0.1f;
    [Tooltip("Durée minimale de présence d'une épave, en secondes.")]
    [SerializeField] private float wreckLifetime = 60f;
    [Tooltip("Réseau routier. Vide = celui de la scène, ou un nouveau sur cet objet.")]
    [SerializeField] private RoadNetwork roadNetwork = null;

    private readonly List<TrafficCar> cars = new List<TrafficCar>();
    private readonly List<(GameObject wreck, float time)> wrecks = new List<(GameObject, float)>();
    private Transform player;
    private float nextCheck;
    private GameObject spawnHolder;
    private static readonly RaycastHit[] hits = new RaycastHit[16];
    private static readonly Collider[] overlaps = new Collider[16];

    private void Start()
    {
        var valid = new List<CarController>();
        foreach (var prefab in carPrefabs)
        {
            if (prefab == null) continue;
            if (prefab.gameObject.scene.IsValid())
            {
                Debug.LogWarning($"TrafficSpawner : « {prefab.name} » est un objet de la scène. Glisse la voiture dans Assets/Prefabs, " +
                                 "puis glisse ce prefab dans « Car Prefabs ».", this);
                continue;
            }
            valid.Add(prefab);
        }
        carPrefabs = valid.ToArray();
        if (carPrefabs.Length == 0)
        {
            Debug.LogWarning("TrafficSpawner : aucun prefab de voiture dans « Car Prefabs ».", this);
            enabled = false;
            return;
        }

        if (roadNetwork == null) roadNetwork = FindAnyObjectByType<RoadNetwork>();
        if (roadNetwork == null) roadNetwork = gameObject.AddComponent<RoadNetwork>();
        if (!roadNetwork.IsBuilt)
        {
            Debug.LogWarning("TrafficSpawner : aucune route trouvée sur le Terrain, pas de circulation.", this);
            enabled = false;
            return;
        }

        var controller = FindAnyObjectByType<ThirdPersonController>();
        if (controller != null) player = controller.transform;

        // Au lancement : n'importe où dans le rayon (sauf juste à côté du joueur)
        for (int i = 0; i < maxCars * 3 && cars.Count < maxCars; i++)
            TrySpawn(minStartDistance, false);
    }

    private void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 0.25f;
        Vector3 center = PlayerPosition;

        for (int i = cars.Count - 1; i >= 0; i--)
        {
            var ai = cars[i];
            if (ai == null) { cars.RemoveAt(i); continue; }

            // Cassée : elle devient une épave, une autre voiture la remplacera
            if (ai.IsBroken)
            {
                wrecks.Add((ai.gameObject, Time.time));
                cars.RemoveAt(i);
                continue;
            }

            // Volée par le joueur : elle ne fait plus partie de la circulation
            if (ai.Hijacked || !ai.enabled) { cars.RemoveAt(i); continue; }

            Vector3 p = ai.transform.position;
            float dx = p.x - center.x, dz = p.z - center.z;
            bool tooFar = dx * dx + dz * dz > radius * radius;
            bool stuck = ai.IsStuck && !IsCarVisible(ai.transform);
            bool fellOff = p.y < roadNetwork.HeightAt(p) - 10f;
            if (tooFar || stuck || fellOff)
            {
                Destroy(ai.gameObject);
                cars.RemoveAt(i);
            }
        }

        for (int i = wrecks.Count - 1; i >= 0; i--)
        {
            var (wreck, time) = wrecks[i];
            if (wreck == null) { wrecks.RemoveAt(i); continue; }
            var car = wreck.GetComponent<CarController>();
            if (car != null && car.HasDriver) continue; // le joueur est encore dedans
            Vector3 p = wreck.transform.position;
            float dx = p.x - center.x, dz = p.z - center.z;
            bool tooFar = dx * dx + dz * dz > radius * radius;
            if (tooFar || (Time.time - time > wreckLifetime && !IsCarVisible(wreck.transform)))
            {
                Destroy(wreck);
                wrecks.RemoveAt(i);
            }
        }

        // Une nouvelle voiture par passage, hors de la vue du joueur
        // Par mauvais temps, celles qui partent ne sont pas remplacées
        if (cars.Count < Mathf.RoundToInt(maxCars * FrequentationMeteo.Voitures)) TrySpawn(minSpawnDistance, true);
    }

    private Vector3 PlayerPosition
    {
        get
        {
            if (player != null) return player.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position : transform.position;
        }
    }

    private bool TrySpawn(float minDistance, bool hidden)
    {
        var prefab = carPrefabs[Random.Range(0, carPrefabs.Length)];
        Vector3 center = PlayerPosition;
        if (!roadNetwork.TryGetSpawnPoint(center, minDistance, radius * 0.95f,
                (p, dir) => IsSpawnPointFree(p, dir) && (!hidden || !IsPointVisible(p)),
                out var lane, out float d))
            return false;

        Vector3 point = lane.PointAt(d);
        Vector3 forward = lane.DirectionAt(d);
        Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up);
        // Créée sous un objet désactivé : ses scripts ne démarrent pas encore, on peut la nettoyer d'abord
        if (spawnHolder == null)
        {
            spawnHolder = new GameObject("TrafficSpawner (préparation)");
            spawnHolder.SetActive(false);
        }
        var car = Instantiate(prefab, point, rotation, spawnHolder.transform);
        car.name = prefab.name + " (circulation)";

        // Une voiture de circulation n'a pas de caméra : si le prefab en contient une (caméra de conduite), on la retire
        foreach (var cam in car.GetComponentsInChildren<Camera>(true)) DestroyImmediate(cam.gameObject);
        foreach (var listener in car.GetComponentsInChildren<AudioListener>(true)) DestroyImmediate(listener);

        car.transform.SetParent(null, true); // la voiture s'active ici
        car.HasDriver = false;

        // Pose les roues sur la route : le bas du modèle juste au-dessus du sol
        if (TryGetRendererBounds(car.transform, out Bounds bounds))
            car.transform.position += Vector3.up * (point.y + 0.15f - bounds.min.y);

        var ai = car.GetComponent<TrafficCar>();
        if (ai == null) ai = car.gameObject.AddComponent<TrafficCar>();
        ai.Init(roadNetwork, lane, d);
        if (Random.value < roadRageChance) ai.EnterRoadRage();

        // Elle arrive déjà lancée, comme une voiture qui passait par là
        if (car.Body != null) car.Body.linearVelocity = forward * Random.Range(6f, 10f);

        cars.Add(ai);
        return true;
    }

    // Personne d'autre à cet endroit (voiture, passant, joueur, mur)
    private bool IsSpawnPointFree(Vector3 p, Vector3 dir)
    {
        foreach (var v in EnterableVehicle.All)
            if (v != null && (v.transform.position - p).sqrMagnitude < spawnSpacing * spawnSpacing) return false;
        foreach (var ped in PedestrianAI.All)
            if (ped != null && (ped.transform.position - p).sqrMagnitude < 25f) return false;
        if (player != null && (player.position - p).sqrMagnitude < 25f) return false;

        Vector3 c = p + Vector3.up * 1.2f;
        int count = Physics.OverlapBoxNonAlloc(c, new Vector3(1.1f, 0.8f, 2.6f), overlaps,
                                               Quaternion.LookRotation(dir, Vector3.up), ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!(overlaps[i] is TerrainCollider)) return false;
        return true;
    }

    private bool IsCarVisible(Transform car)
    {
        return IsPointVisible(car.position, car) || IsPointVisible(car.position + Vector3.up * 1.5f, car);
    }

    private bool IsPointVisible(Vector3 point) =>
        IsPointVisible(point + Vector3.up * 0.5f, null) || IsPointVisible(point + Vector3.up * 1.6f, null);

    /// <summary>Le joueur voit-il ce point ? (dans le champ de la caméra et sans obstacle entre les deux)</summary>
    private bool IsPointVisible(Vector3 point, Transform ignore)
    {
        var cam = Camera.main;
        if (cam == null) return false;

        Vector3 viewport = cam.WorldToViewportPoint(point);
        if (viewport.z <= 0f || viewport.x < -0.15f || viewport.x > 1.15f || viewport.y < -0.15f || viewport.y > 1.15f)
            return false;

        Vector3 origin = cam.transform.position;
        Vector3 toPoint = point - origin;
        float distance = toPoint.magnitude;
        int count = Physics.RaycastNonAlloc(origin, toPoint / distance, hits, distance - 0.1f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var t = hits[i].collider.transform;
            if (ignore != null && t.IsChildOf(ignore)) continue;
            if (player != null && (t.IsChildOf(player) || player.IsChildOf(t.root))) continue; // le joueur et sa voiture
            if (t.GetComponentInParent<PedestrianAI>() != null) continue;
            if (t.GetComponentInParent<TrafficCar>() != null) continue;
            return false;
        }
        return true;
    }

    private static bool TryGetRendererBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.8f);
        Vector3 c = Application.isPlaying ? PlayerPosition : transform.position;
        const int steps = 64;
        for (int i = 0; i < steps; i++)
        {
            float a0 = i * Mathf.PI * 2f / steps, a1 = (i + 1) * Mathf.PI * 2f / steps;
            Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius,
                            c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius);
        }
    }
}
