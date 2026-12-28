using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Réseau routier lu directement sur le Terrain : les zones peintes avec les textures de route
/// (par défaut Soil_Rocks_TerrainLayer et Rock_TerrainLayer) deviennent des rues.
///
/// Au lancement :
///  1. la peinture du Terrain est lue (là où les couches de route dépassent "Road Threshold") ;
///  2. les routes sont "amincies" jusqu'à leur ligne centrale (squelette) et leur largeur est mesurée ;
///  3. on en tire un graphe : des carrefours (nœuds) reliés par des tronçons, lissés ;
///  4. chaque tronçon reçoit deux voies, une par sens, décalées du bon côté (à droite par défaut).
///
/// Les voitures de TrafficCar suivent ces voies. Le TrafficSpawner ajoute ce composant tout seul s'il manque.
/// Astuce : menu ⋮ du composant → "Analyser les routes (aperçu)" pour voir le résultat dans la vue Scene sans lancer le jeu
/// (jaune = axe des routes, rouge = carrefours, bleu = culs-de-sac, cyan = voies quand l'objet est sélectionné).
///
/// Dans la ville, « Donnees » remplace tout cela : le réseau vient alors de la carte, avec les sens uniques et les priorités.
/// </summary>
[DefaultExecutionOrder(-100)]
public class RoadNetwork : MonoBehaviour
{
    [Header("Ville")]
    [Tooltip("Le réseau écrit par l'outil de la ville. Vide = les routes sont lues sur le Terrain.")]
    [SerializeField] private ReseauVille donnees = null;
    public ReseauVille Donnees { get => donnees; set => donnees = value; }

    [Header("Terrain")]
    [Tooltip("Terrain où sont peintes les routes. Vide = le Terrain actif de la scène.")]
    [SerializeField] private Terrain terrain = null;
    [Tooltip("Noms (ou morceaux de noms) des Terrain Layers utilisés pour peindre les routes.")]
    [SerializeField] private string[] roadLayers = { "Soil_Rocks_TerrainLayer", "Rock_TerrainLayer" };
    [Tooltip("Proportion minimale de peinture de route pour qu'un point compte comme route (0 à 1).")]
    [Range(0.05f, 0.95f)]
    [SerializeField] private float roadThreshold = 0.4f;
    [Tooltip("Taille des cases d'analyse, en mètres. Plus petit = plus précis mais plus long au lancement.")]
    [SerializeField] private float analysisCellSize = 1f;

    [Header("Nettoyage de la peinture")]
    [Tooltip("Largeur minimale d'une route, en mètres. Les traits plus fins sont ignorés.")]
    [SerializeField] private float minRoadWidth = 2.5f;
    [Tooltip("Les petites branches mortes plus courtes que ça (bavures de peinture) sont supprimées, en mètres.")]
    [SerializeField] private float spurLength = 12f;
    [Tooltip("Les trous non peints plus petits que ça au milieu d'une route sont bouchés, en m².")]
    [SerializeField] private float maxHoleArea = 60f;
    [Tooltip("Les bouts de route isolés plus courts que ça sont ignorés, en mètres.")]
    [SerializeField] private float minRoadLength = 25f;
    [Tooltip("Deux carrefours plus proches que ça n'en font qu'un, en mètres.")]
    [SerializeField] private float junctionMergeDistance = 7f;

    [Header("Voies")]
    [Tooltip("Coché : on roule à droite (France, Tunisie). Décoché : à gauche.")]
    [SerializeField] private bool driveOnRight = true;
    [Tooltip("Position de la voie entre l'axe (0) et le bord (1) de la route.")]
    [Range(0.2f, 0.8f)]
    [SerializeField] private float laneOffsetRatio = 0.5f;
    [Tooltip("Décalage minimal de la voie par rapport à l'axe, en mètres (assez pour croiser une voiture).")]
    [SerializeField] private float minLaneOffset = 1.4f;
    [Tooltip("Décalage maximal de la voie par rapport à l'axe, en mètres.")]
    [SerializeField] private float maxLaneOffset = 3.5f;

    [Header("Debug")]
    [SerializeField] private bool drawGizmos = true;

    // ------------------------------------------------------------------
    // Graphe
    // ------------------------------------------------------------------

    public class Node
    {
        public int id;
        public Vector3 position;
        /// <summary>Rayon du carrefour : les voies s'arrêtent à cette distance du centre et sont reliées par des courbes.</summary>
        public float radius;
        public readonly List<Edge> edges = new List<Edge>();
        // Gestion de la priorité au carrefour (utilisée par TrafficCar)
        public readonly List<TrafficCar.Passage> inside = new List<TrafficCar.Passage>();
        public readonly List<TrafficCar.Passage> waiting = new List<TrafficCar.Passage>();

        public int Degree => edges.Count;
        public bool IsJunction => edges.Count >= 3;
        public bool IsDeadEnd => edges.Count == 1;
    }

    public class Edge
    {
        public int id;
        public Node a, b;
        public List<Vector3> points = new List<Vector3>();
        public List<float> halfWidths = new List<float>();
        public float length;
        public Lane forwardLane, backwardLane;
        /// <summary>Sens unique, de a vers b : il n'y a pas de voie de retour.</summary>
        public bool oneWay;
        public RegleCarrefour ruleAtA, ruleAtB;

        public Node StartNode(bool forward) => forward ? a : b;
        public Node EndNode(bool forward) => forward ? b : a;
        public Lane GetLane(bool forward) => forward ? forwardLane : backwardLane;
        public bool IsLoop => a == b;
    }

    /// <summary>Une voie = un tronçon parcouru dans un sens, décalée sur le côté.</summary>
    public class Lane
    {
        public Edge edge;
        public bool forward;
        public readonly List<Vector3> points = new List<Vector3>();
        public readonly List<float> distances = new List<float>();

        public float Length => distances.Count > 0 ? distances[distances.Count - 1] : 0f;
        public Node StartNode => edge.StartNode(forward);
        public Node EndNode => edge.EndNode(forward);
        public Lane Opposite => edge.GetLane(!forward);
        /// <summary>Stop, cédez le passage ou priorité au bout de cette voie.</summary>
        public RegleCarrefour RuleAtEnd => forward ? edge.ruleAtB : edge.ruleAtA;

        public Vector3 PointAt(float d)
        {
            int i = SegmentAt(d);
            if (i < 0) return points.Count > 0 ? points[0] : Vector3.zero;
            float len = distances[i + 1] - distances[i];
            float t = len > 1e-4f ? Mathf.Clamp01((d - distances[i]) / len) : 0f;
            return Vector3.Lerp(points[i], points[i + 1], t);
        }

        /// <summary>Direction de la voie (à plat) à cette distance du début.</summary>
        public Vector3 DirectionAt(float d)
        {
            int i = SegmentAt(d);
            if (i < 0) return Vector3.forward;
            Vector3 dir = points[i + 1] - points[i];
            dir.y = 0f;
            return dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
        }

        private int SegmentAt(float d)
        {
            if (points.Count < 2) return -1;
            // recherche dichotomique du segment qui contient d
            int lo = 0, hi = distances.Count - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (distances[mid] <= d) lo = mid; else hi = mid - 1;
            }
            return lo;
        }
    }

    public static RoadNetwork Instance { get; private set; }
    public IReadOnlyList<Node> Nodes => nodes;
    public IReadOnlyList<Edge> Edges => edges;
    public bool IsBuilt { get; private set; }
    public bool DriveOnRight => driveOnRight;

    private readonly List<Node> nodes = new List<Node>();
    private readonly List<Edge> edges = new List<Edge>();
    private readonly List<(Lane lane, float d)> spawnSamples = new List<(Lane, float)>();

    private void Awake()
    {
        Instance = this;
        Build();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Hauteur du Terrain (en coordonnées monde) sous ce point.</summary>
    public float HeightAt(Vector3 p)
    {
        return terrain != null ? terrain.SampleHeight(p) + terrain.transform.position.y : p.y;
    }

    // ------------------------------------------------------------------
    // Points d'apparition
    // ------------------------------------------------------------------

    /// <summary>
    /// Cherche un point au hasard sur une voie, entre minDistance et maxDistance (à plat) de "center",
    /// loin des carrefours, et accepté par "accept" (visibilité, place libre...).
    /// </summary>
    public bool TryGetSpawnPoint(Vector3 center, float minDistance, float maxDistance, Func<Vector3, Vector3, bool> accept,
                                 out Lane lane, out float distanceOnLane)
    {
        lane = null;
        distanceOnLane = 0f;
        var candidates = new List<int>();
        float min2 = minDistance * minDistance, max2 = maxDistance * maxDistance;
        for (int i = 0; i < spawnSamples.Count; i++)
        {
            Vector3 p = spawnSamples[i].lane.PointAt(spawnSamples[i].d);
            float dx = p.x - center.x, dz = p.z - center.z;
            float d2 = dx * dx + dz * dz;
            if (d2 >= min2 && d2 <= max2) candidates.Add(i);
        }

        for (int attempt = 0; attempt < 25 && candidates.Count > 0; attempt++)
        {
            int k = UnityEngine.Random.Range(0, candidates.Count);
            var sample = spawnSamples[candidates[k]];
            candidates.RemoveAt(k);
            Vector3 p = sample.lane.PointAt(sample.d);
            Vector3 dir = sample.lane.DirectionAt(sample.d);
            if (accept != null && !accept(p, dir)) continue;
            lane = sample.lane;
            distanceOnLane = sample.d;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Voie la plus proche d'un point (à moins de maxDistance), qui va dans le sens de "heading" si possible.
    /// distanceOnLane = quelques mètres devant le point le plus proche.
    /// </summary>
    public bool TryFindNearestLane(Vector3 position, Vector3 heading, float maxDistance, out Lane lane, out float distanceOnLane)
    {
        lane = null;
        distanceOnLane = 0f;
        heading.y = 0f;
        heading = heading.sqrMagnitude > 1e-4f ? heading.normalized : Vector3.zero;
        float best = float.MaxValue;
        float max2 = maxDistance * maxDistance;
        foreach (var e in edges)
            foreach (var l in new[] { e.forwardLane, e.backwardLane })
            {
                if (l == null) continue;
                for (int i = 0; i < l.points.Count; i++)
                {
                    Vector3 off = l.points[i] - position;
                    off.y = 0f;
                    float d2 = off.sqrMagnitude;
                    if (d2 > max2) continue;
                    // Une voie à contresens compte comme beaucoup plus loin
                    float alignment = heading == Vector3.zero ? 1f : Vector3.Dot(l.DirectionAt(l.distances[i]), heading);
                    float score = d2 + (alignment < 0.2f ? 400f : 0f);
                    if (score < best)
                    {
                        best = score;
                        lane = l;
                        distanceOnLane = l.distances[i];
                    }
                }
            }
        if (lane == null) return false;
        distanceOnLane = Mathf.Min(distanceOnLane + 3f, lane.Length);
        return true;
    }

    // ------------------------------------------------------------------
    // Construction
    // ------------------------------------------------------------------

    private static readonly int[] DX = { 0, 1, 1, 1, 0, -1, -1, -1 }; // N, NE, E, SE, S, SW, W, NW (N = +z)
    private static readonly int[] DY = { 1, 1, 0, -1, -1, -1, 0, 1 };

    private int gw, gh;
    private float cellX, cellZ;
    private Vector3 terrainPos;

    [ContextMenu("Analyser les routes (aperçu)")]
    public void Build()
    {
        IsBuilt = false;
        nodes.Clear();
        edges.Clear();
        spawnSamples.Clear();

        if (donnees != null) { BuildFromData(); return; }
        if (terrain == null) terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogWarning("RoadNetwork : aucun Terrain dans la scène.", this);
            return;
        }
        terrainPos = terrain.transform.position;

        var watch = System.Diagnostics.Stopwatch.StartNew();
        if (!ReadRoadMask(out bool[] road)) return;
        CleanMask(road);
        int[] dist = DistanceTransform(road);   // distance au bord de la route, en tiers de case
        bool[] skeleton = (bool[])road.Clone();
        Thin(skeleton);
        RemoveStaircases(skeleton);
        ExtractGraph(skeleton, dist);
        SimplifyGraph();
        FinalizeGeometry();
        IsBuilt = edges.Count > 0;

        float total = 0f;
        int junctions = 0;
        foreach (var e in edges) total += e.length;
        foreach (var n in nodes) if (n.IsJunction) junctions++;
        Debug.Log($"RoadNetwork : {edges.Count} tronçons, {junctions} carrefours, {total / 1000f:0.00} km de route " +
                  $"(analyse en {watch.ElapsedMilliseconds} ms).", this);
        if (!IsBuilt)
            Debug.LogWarning("RoadNetwork : aucune route trouvée. Vérifie « Road Layers » et baisse « Road Threshold ».", this);
    }

    // Le réseau de la ville : tout est déjà mesuré, il reste à lisser et à poser les voies
    private void BuildFromData()
    {
        terrain = null;
        foreach (var p in donnees.noeuds) nodes.Add(new Node { id = nodes.Count, position = p });
        foreach (var r in donnees.rues)
        {
            var e = new Edge { id = edges.Count, a = nodes[r.a], b = nodes[r.b], oneWay = r.sensUnique, ruleAtA = r.versA, ruleAtB = r.versB };
            e.points.AddRange(r.points);
            for (int i = 0; i < r.points.Length; i++) e.halfWidths.Add(r.largeur * 0.5f);
            edges.Add(e);
            e.a.edges.Add(e);
            e.b.edges.Add(e);
        }
        FinalizeGeometry();
        IsBuilt = edges.Count > 0;
    }

    // Lit la peinture du Terrain, case par case
    private bool ReadRoadMask(out bool[] road)
    {
        road = null;
        var data = terrain.terrainData;
        var layers = data.terrainLayers;
        var roadIndices = new List<int>();
        for (int i = 0; i < layers.Length; i++)
        {
            if (layers[i] == null) continue;
            foreach (var n in roadLayers)
                if (!string.IsNullOrEmpty(n) && layers[i].name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    roadIndices.Add(i);
                    break;
                }
        }
        if (roadIndices.Count == 0)
        {
            var names = new List<string>();
            foreach (var l in layers) if (l != null) names.Add(l.name);
            Debug.LogWarning("RoadNetwork : aucune couche de route trouvée sur le Terrain. Couches disponibles : " +
                             string.Join(", ", names), this);
            return false;
        }

        int aw = data.alphamapWidth, ah = data.alphamapHeight;
        float texel = data.size.x / aw;
        int f = Mathf.Max(1, Mathf.RoundToInt(analysisCellSize / texel));
        gw = aw / f;
        gh = ah / f;
        cellX = data.size.x / aw * f;
        cellZ = data.size.z / ah * f;
        road = new bool[gw * gh];

        var acc = new float[gw];
        for (int gy = 0; gy < gh; gy++)
        {
            float[,,] strip = data.GetAlphamaps(0, gy * f, gw * f, f); // [lignes, colonnes, couches]
            Array.Clear(acc, 0, gw);
            for (int r = 0; r < f; r++)
                for (int x = 0; x < gw * f; x++)
                {
                    float w = 0f;
                    foreach (int idx in roadIndices) w += strip[r, x, idx];
                    acc[x / f] += w;
                }
            float norm = 1f / (f * f);
            for (int gx = 0; gx < gw; gx++)
                road[gy * gw + gx] = acc[gx] * norm >= roadThreshold;
        }
        return true;
    }

    private Vector3 CellToWorld(int index)
    {
        int x = index % gw, y = index / gw;
        var p = new Vector3(terrainPos.x + (x + 0.5f) * cellX, 0f, terrainPos.z + (y + 0.5f) * cellZ);
        p.y = HeightAt(p);
        return p;
    }

    private int Neighbor(int index, int k)
    {
        int x = index % gw + DX[k], y = index / gw + DY[k];
        if (x < 0 || y < 0 || x >= gw || y >= gh) return -1;
        return y * gw + x;
    }

    // Bouche les petits trous, ferme les petites coupures et supprime les taches isolées
    private void CleanMask(bool[] road)
    {
        // Fermeture (dilatation puis érosion) : recolle les coups de pinceau légèrement séparés
        bool[] tmp = new bool[road.Length];
        for (int i = 0; i < road.Length; i++)
        {
            bool v = road[i];
            for (int k = 0; k < 8 && !v; k++) { int q = Neighbor(i, k); v = q >= 0 && road[q]; }
            tmp[i] = v;
        }
        for (int i = 0; i < road.Length; i++)
        {
            bool v = tmp[i];
            for (int k = 0; k < 8 && v; k++) { int q = Neighbor(i, k); v = q < 0 || tmp[q]; }
            road[i] = v;
        }

        float cellArea = cellX * cellZ;
        int[] label = new int[road.Length];
        var queue = new Queue<int>();
        var comp = new List<int>();

        // Trous : zones non peintes qui ne touchent pas le bord du Terrain et sont petites
        for (int start = 0; start < road.Length; start++)
        {
            if (road[start] || label[start] != 0) continue;
            comp.Clear();
            bool touchesBorder = false;
            label[start] = 1;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                comp.Add(c);
                int x = c % gw, y = c / gw;
                if (x == 0 || y == 0 || x == gw - 1 || y == gh - 1) touchesBorder = true;
                for (int k = 0; k < 8; k += 2) // 4-voisins
                {
                    int q = Neighbor(c, k);
                    if (q < 0 || road[q] || label[q] != 0) continue;
                    label[q] = 1;
                    queue.Enqueue(q);
                }
            }
            if (!touchesBorder && comp.Count * cellArea <= maxHoleArea)
                foreach (int c in comp) road[c] = true;
        }

        // Taches de route trop petites pour être une vraie route
        Array.Clear(label, 0, label.Length);
        float minArea = minRoadLength * minRoadWidth;
        for (int start = 0; start < road.Length; start++)
        {
            if (!road[start] || label[start] != 0) continue;
            comp.Clear();
            label[start] = 1;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                comp.Add(c);
                for (int k = 0; k < 8; k++)
                {
                    int q = Neighbor(c, k);
                    if (q < 0 || !road[q] || label[q] != 0) continue;
                    label[q] = 1;
                    queue.Enqueue(q);
                }
            }
            if (comp.Count * cellArea < minArea)
                foreach (int c in comp) road[c] = false;
        }
    }

    // Distance de chaque case de route au bord le plus proche (chanfrein 3-4 : 3 = une case)
    private int[] DistanceTransform(bool[] road)
    {
        const int INF = 1 << 28;
        int[] d = new int[road.Length];
        for (int i = 0; i < road.Length; i++) d[i] = road[i] ? INF : 0;
        for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                int i = y * gw + x;
                if (d[i] == 0) continue;
                int v = d[i];
                v = Mathf.Min(v, x > 0 ? d[i - 1] + 3 : 3);
                v = Mathf.Min(v, y > 0 ? d[i - gw] + 3 : 3);
                v = Mathf.Min(v, x > 0 && y > 0 ? d[i - gw - 1] + 4 : 4);
                v = Mathf.Min(v, x < gw - 1 && y > 0 ? d[i - gw + 1] + 4 : 4);
                d[i] = v;
            }
        for (int y = gh - 1; y >= 0; y--)
            for (int x = gw - 1; x >= 0; x--)
            {
                int i = y * gw + x;
                if (d[i] == 0) continue;
                int v = d[i];
                v = Mathf.Min(v, x < gw - 1 ? d[i + 1] + 3 : 3);
                v = Mathf.Min(v, y < gh - 1 ? d[i + gw] + 3 : 3);
                v = Mathf.Min(v, x < gw - 1 && y < gh - 1 ? d[i + gw + 1] + 4 : 4);
                v = Mathf.Min(v, x > 0 && y < gh - 1 ? d[i + gw - 1] + 4 : 4);
                d[i] = v;
            }
        return d;
    }

    // Amincissement de Zhang-Suen : réduit chaque route à une ligne d'une case de large au milieu
    private void Thin(bool[] img)
    {
        var active = new List<int>();
        for (int i = 0; i < img.Length; i++) if (img[i]) active.Add(i);
        var toRemove = new List<int>();
        var p = new bool[8];

        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int step = 0; step < 2; step++)
            {
                toRemove.Clear();
                foreach (int i in active)
                {
                    if (!img[i]) continue;
                    int b = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        int q = Neighbor(i, k);
                        p[k] = q >= 0 && img[q];
                        if (p[k]) b++;
                    }
                    if (b < 2 || b > 6) continue;
                    int a = 0;
                    for (int k = 0; k < 8; k++) if (!p[k] && p[(k + 1) % 8]) a++;
                    if (a != 1) continue;
                    // p[0]=N(P2) p[2]=E(P4) p[4]=S(P6) p[6]=W(P8)
                    if (step == 0)
                    {
                        if (p[0] && p[2] && p[4]) continue;
                        if (p[2] && p[4] && p[6]) continue;
                    }
                    else
                    {
                        if (p[0] && p[2] && p[6]) continue;
                        if (p[0] && p[4] && p[6]) continue;
                    }
                    toRemove.Add(i);
                }
                foreach (int i in toRemove) img[i] = false;
                if (toRemove.Count > 0) changed = true;
            }
            active.RemoveAll(i => !img[i]);
        }
    }

    // Retire les coins en escalier pour que chaque case de ligne n'ait que deux voisines
    private void RemoveStaircases(bool[] img)
    {
        for (int i = 0; i < img.Length; i++)
        {
            if (!img[i]) continue;
            bool n = Is(img, i, 0), ne = Is(img, i, 1), e = Is(img, i, 2), se = Is(img, i, 3);
            bool s = Is(img, i, 4), sw = Is(img, i, 5), w = Is(img, i, 6), nw = Is(img, i, 7);
            if ((n && e && !s && !sw && !w) || (e && s && !w && !nw && !n) ||
                (s && w && !n && !ne && !e) || (w && n && !e && !se && !s))
                img[i] = false;
        }
    }

    private bool Is(bool[] img, int i, int k)
    {
        int q = Neighbor(i, k);
        return q >= 0 && img[q];
    }

    // Transforme le squelette en graphe : carrefours/culs-de-sac = nœuds, lignes entre eux = tronçons
    private void ExtractGraph(bool[] skel, int[] dist)
    {
        int n = skel.Length;
        int[] degree = new int[n];
        for (int i = 0; i < n; i++)
        {
            if (!skel[i]) continue;
            for (int k = 0; k < 8; k++) if (Is(skel, i, k)) degree[i]++;
        }

        // Regroupe les cases "nœud" voisines (un carrefour peut faire plusieurs cases)
        int[] cluster = new int[n];
        for (int i = 0; i < n; i++) cluster[i] = -1;
        var clusters = new List<List<int>>();
        var queue = new Queue<int>();
        for (int i = 0; i < n; i++)
        {
            if (!skel[i] || degree[i] == 2 || cluster[i] >= 0) continue;
            var list = new List<int>();
            cluster[i] = clusters.Count;
            queue.Enqueue(i);
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                list.Add(c);
                for (int k = 0; k < 8; k++)
                {
                    int q = Neighbor(c, k);
                    if (q < 0 || !skel[q] || degree[q] == 2 || cluster[q] >= 0) continue;
                    cluster[q] = clusters.Count;
                    queue.Enqueue(q);
                }
            }
            clusters.Add(list);
        }

        var visitedStep = new HashSet<long>();
        var visitedPixel = new bool[n];
        var rawEdges = new List<(int ca, int cb, List<int> path)>();

        void Walk(int start, int first)
        {
            long key = (long)start * n + first;
            if (visitedStep.Contains(key)) return;
            visitedStep.Add(key);
            var path = new List<int> { start, first };
            int prev = start, cur = first, guard = 0;
            while (cluster[cur] < 0 && guard++ < n)
            {
                visitedPixel[cur] = true;
                int next = -1;
                for (int k = 0; k < 8; k++)
                {
                    int q = Neighbor(cur, k);
                    if (q < 0 || !skel[q] || q == prev) continue;
                    next = q;
                    break;
                }
                if (next < 0) return;
                path.Add(next);
                prev = cur;
                cur = next;
            }
            if (cluster[cur] < 0) return;
            visitedStep.Add((long)cur * n + path[path.Count - 2]);
            rawEdges.Add((cluster[start], cluster[cur], path));
        }

        for (int c = 0; c < clusters.Count; c++)
            foreach (int p in clusters[c])
                for (int k = 0; k < 8; k++)
                {
                    int q = Neighbor(p, k);
                    if (q < 0 || !skel[q] || cluster[q] >= 0) continue;
                    Walk(p, q);
                }

        // Boucles fermées sans aucun carrefour (rond-point isolé...) : on y crée un nœud
        for (int i = 0; i < n; i++)
        {
            if (!skel[i] || cluster[i] >= 0 || visitedPixel[i]) continue;
            cluster[i] = clusters.Count;
            clusters.Add(new List<int> { i });
            for (int k = 0; k < 8; k++)
            {
                int q = Neighbor(i, k);
                if (q >= 0 && skel[q] && cluster[q] < 0) Walk(i, q);
            }
        }

        // Nœuds
        foreach (var list in clusters)
        {
            Vector3 sum = Vector3.zero;
            foreach (int p in list) sum += CellToWorld(p);
            var node = new Node { position = sum / list.Count };
            node.position.y = HeightAt(node.position);
            nodes.Add(node);
        }

        // Tronçons
        float cell = (cellX + cellZ) * 0.5f;
        foreach (var (ca, cb, path) in rawEdges)
        {
            var e = new Edge { a = nodes[ca], b = nodes[cb] };
            foreach (int p in path)
            {
                e.points.Add(CellToWorld(p));
                e.halfWidths.Add(dist[p] / 3f * cell);
            }
            e.points[0] = e.a.position;
            e.points[e.points.Count - 1] = e.b.position;
            e.length = PolylineLength(e.points);
            edges.Add(e);
            e.a.edges.Add(e);
            e.b.edges.Add(e);
        }
    }

    // ------------------------------------------------------------------
    // Simplification du graphe
    // ------------------------------------------------------------------

    private void SimplifyGraph()
    {
        for (int pass = 0; pass < 4; pass++)
        {
            bool changed = PruneSpurs();
            changed |= MergeDegreeTwoNodes();
            changed |= CollapseShortJunctionEdges();
            if (!changed) break;
        }

        // Routes trop étroites (traits fins, bords de peinture)
        foreach (var e in edges.ToArray())
            if (Median(e.halfWidths) * 2f < minRoadWidth) RemoveEdge(e);
        for (int pass = 0; pass < 4; pass++)
        {
            bool changed = PruneSpurs();
            changed |= MergeDegreeTwoNodes();
            if (!changed) break;
        }

        nodes.RemoveAll(nd => nd.Degree == 0);
        for (int i = 0; i < nodes.Count; i++) nodes[i].id = i;
        for (int i = 0; i < edges.Count; i++) edges[i].id = i;
    }

    private bool PruneSpurs()
    {
        bool changed = false;
        foreach (var e in edges.ToArray())
        {
            if (e.IsLoop)
            {
                if (e.length < Mathf.Max(minRoadLength, 20f)) { RemoveEdge(e); changed = true; }
                continue;
            }
            int da = e.a.Degree, db = e.b.Degree;
            bool spur = (da == 1 && db >= 3) || (db == 1 && da >= 3);
            bool isolated = da == 1 && db == 1;
            if ((spur && e.length < spurLength) || (isolated && e.length < minRoadLength))
            {
                RemoveEdge(e);
                changed = true;
            }
        }
        return changed;
    }

    // Un nœud avec seulement deux tronçons n'est pas un carrefour : on fusionne les deux tronçons
    private bool MergeDegreeTwoNodes()
    {
        bool changed = false;
        foreach (var node in nodes)
        {
            if (node.Degree != 2) continue;
            Edge e1 = node.edges[0], e2 = node.edges[1];
            if (e1 == e2) continue; // boucle

            var pts = new List<Vector3>();
            var widths = new List<float>();
            // e1 parcouru vers le nœud, puis e2 depuis le nœud
            AppendOriented(e1, toward: node, pts, widths);
            var p2 = new List<Vector3>();
            var w2 = new List<float>();
            AppendOriented(e2, toward: node, p2, w2);
            p2.Reverse();
            w2.Reverse();
            for (int i = 1; i < p2.Count; i++) { pts.Add(p2[i]); widths.Add(w2[i]); }

            Node start = e1.a == node ? e1.b : e1.a;
            Node end = e2.a == node ? e2.b : e2.a;
            RemoveEdge(e1);
            RemoveEdge(e2);
            var merged = new Edge { a = start, b = end, points = pts, halfWidths = widths, length = PolylineLength(pts) };
            edges.Add(merged);
            start.edges.Add(merged);
            end.edges.Add(merged);
            changed = true;
        }
        return changed;
    }

    // Deux carrefours collés (souvent un seul carrefour en X coupé en deux T) : on les réunit
    private bool CollapseShortJunctionEdges()
    {
        bool changed = false;
        foreach (var e in edges.ToArray())
        {
            if (!edges.Contains(e) || e.IsLoop) continue;
            if (e.length > junctionMergeDistance || e.a.Degree < 3 || e.b.Degree < 3) continue;

            Node keep = e.a, gone = e.b;
            RemoveEdge(e);
            keep.position = (keep.position + gone.position) * 0.5f;
            keep.position.y = HeightAt(keep.position);
            foreach (var other in gone.edges.ToArray())
            {
                if (other.a == gone) other.a = keep;
                if (other.b == gone) other.b = keep;
                keep.edges.Add(other);
            }
            gone.edges.Clear();
            foreach (var other in keep.edges)
            {
                if (other.a == keep) other.points[0] = keep.position;
                if (other.b == keep) other.points[other.points.Count - 1] = keep.position;
                other.length = PolylineLength(other.points);
            }
            changed = true;
        }
        return changed;
    }

    private static void AppendOriented(Edge e, Node toward, List<Vector3> pts, List<float> widths)
    {
        bool forward = e.b == toward;
        int count = e.points.Count;
        for (int i = 0; i < count; i++)
        {
            int idx = forward ? i : count - 1 - i;
            pts.Add(e.points[idx]);
            widths.Add(e.halfWidths[idx]);
        }
    }

    private void RemoveEdge(Edge e)
    {
        edges.Remove(e);
        e.a.edges.Remove(e);
        e.b.edges.Remove(e); // pour une boucle, retire la deuxième entrée
    }

    // ------------------------------------------------------------------
    // Géométrie finale : lissage, voies, points d'apparition
    // ------------------------------------------------------------------

    private void FinalizeGeometry()
    {
        foreach (var e in edges)
        {
            Resample(e, 2f);
            for (int it = 0; it < 4; it++)
                for (int i = 1; i < e.points.Count - 1; i++)
                    e.points[i] = (e.points[i - 1] + 2f * e.points[i] + e.points[i + 1]) * 0.25f;
            for (int it = 0; it < 3; it++)
            {
                var w = new List<float>(e.halfWidths);
                for (int i = 0; i < w.Count; i++)
                {
                    float sum = 0f;
                    int c = 0;
                    for (int j = Mathf.Max(0, i - 2); j <= Mathf.Min(w.Count - 1, i + 2); j++) { sum += w[j]; c++; }
                    e.halfWidths[i] = sum / c;
                }
            }
            for (int i = 0; i < e.points.Count; i++)
            {
                Vector3 p = e.points[i];
                p.y = HeightAt(p);
                e.points[i] = p;
            }
            e.length = PolylineLength(e.points);
        }

        // Taille des carrefours : un peu plus que la demi-largeur de la plus large route qui y arrive
        foreach (var node in nodes)
        {
            if (!node.IsJunction) { node.radius = 0f; continue; }
            float r = 0f;
            foreach (var e in node.edges)
            {
                if (e.a == node) r = Mathf.Max(r, e.halfWidths[0]);
                if (e.b == node) r = Mathf.Max(r, e.halfWidths[e.halfWidths.Count - 1]);
            }
            node.radius = Mathf.Clamp(r + 1.5f, 4f, 12f);
            // En ville, deux carrefours peuvent être tout proches : chacun laisse un bout de rue à l'autre
            if (donnees != null) foreach (var e in node.edges) node.radius = Mathf.Min(node.radius, e.length * 0.42f);
        }

        foreach (var e in edges)
        {
            e.forwardLane = BuildLane(e, true);
            e.backwardLane = e.oneWay ? null : BuildLane(e, false);
        }

        // Points d'apparition tous les 6 m, loin des carrefours et des culs-de-sac
        foreach (var e in edges)
            foreach (var lane in new[] { e.forwardLane, e.backwardLane })
            {
                if (lane == null) continue;
                float from = lane.StartNode.radius + 8f;
                float to = lane.Length - lane.EndNode.radius - 8f;
                if (lane.EndNode.IsDeadEnd) to -= 10f;
                for (float d = from; d <= to; d += 6f) spawnSamples.Add((lane, d));
            }
    }

    private Lane BuildLane(Edge e, bool forward)
    {
        var lane = new Lane { edge = e, forward = forward };
        int count = e.points.Count;
        float side = driveOnRight ? 1f : -1f;
        float total = 0f;
        for (int i = 0; i < count; i++)
        {
            int idx = forward ? i : count - 1 - i;
            int prev = forward ? Mathf.Max(0, idx - 1) : Mathf.Min(count - 1, idx + 1);
            int next = forward ? Mathf.Min(count - 1, idx + 1) : Mathf.Max(0, idx - 1);
            Vector3 t = e.points[next] - e.points[prev];
            t.y = 0f;
            t = t.sqrMagnitude > 1e-6f ? t.normalized : Vector3.forward;
            Vector3 right = new Vector3(t.z, 0f, -t.x);
            float offset = Mathf.Clamp(e.halfWidths[idx] * laneOffsetRatio, minLaneOffset, maxLaneOffset);
            // Une rue étroite à sens unique se prend au milieu ; ailleurs, la voiture reste entre les bordures
            if (donnees != null) offset = e.oneWay && e.halfWidths[idx] < 2.7f ? 0f : Mathf.Min(offset, e.halfWidths[idx] - 1.05f);
            Vector3 p = e.points[idx] + right * (offset * side);
            p.y = HeightAt(p);
            if (lane.points.Count > 0) total += Vector3.Distance(lane.points[lane.points.Count - 1], p);
            lane.points.Add(p);
            lane.distances.Add(total);
        }
        return lane;
    }

    private static void Resample(Edge e, float spacing)
    {
        float length = PolylineLength(e.points);
        int segments = Mathf.Max(1, Mathf.RoundToInt(length / spacing));
        var pts = new List<Vector3>();
        var widths = new List<float>();
        int i = 0;
        float walked = 0f;
        for (int s = 0; s <= segments; s++)
        {
            float target = length * s / segments;
            while (i < e.points.Count - 2 && walked + Vector3.Distance(e.points[i], e.points[i + 1]) < target)
            {
                walked += Vector3.Distance(e.points[i], e.points[i + 1]);
                i++;
            }
            float seg = Vector3.Distance(e.points[i], e.points[i + 1]);
            float t = seg > 1e-4f ? Mathf.Clamp01((target - walked) / seg) : 0f;
            pts.Add(Vector3.Lerp(e.points[i], e.points[i + 1], t));
            widths.Add(Mathf.Lerp(e.halfWidths[i], e.halfWidths[i + 1], t));
        }
        e.points = pts;
        e.halfWidths = widths;
    }

    private static float PolylineLength(List<Vector3> pts)
    {
        float l = 0f;
        for (int i = 1; i < pts.Count; i++) l += Vector3.Distance(pts[i - 1], pts[i]);
        return l;
    }

    private static float Median(List<float> values)
    {
        if (values.Count == 0) return 0f;
        var sorted = new List<float>(values);
        sorted.Sort();
        return sorted[sorted.Count / 2];
    }

    // ------------------------------------------------------------------
    // Gizmos
    // ------------------------------------------------------------------

    private void OnDrawGizmos()
    {
        if (!drawGizmos) return;
        Gizmos.color = Color.yellow;
        foreach (var e in edges)
            for (int i = 1; i < e.points.Count; i++)
                Gizmos.DrawLine(e.points[i - 1] + Vector3.up * 0.3f, e.points[i] + Vector3.up * 0.3f);
        foreach (var n in nodes)
        {
            Gizmos.color = n.IsJunction ? Color.red : n.IsDeadEnd ? Color.blue : Color.white;
            Gizmos.DrawWireSphere(n.position + Vector3.up * 0.3f, n.IsJunction ? n.radius : 1f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawGizmos) return;
        Gizmos.color = Color.cyan;
        foreach (var e in edges)
            foreach (var lane in new[] { e.forwardLane, e.backwardLane })
            {
                if (lane == null) continue;
                for (int i = 1; i < lane.points.Count; i++)
                    Gizmos.DrawLine(lane.points[i - 1] + Vector3.up * 0.3f, lane.points[i] + Vector3.up * 0.3f);
                // flèche de sens au milieu
                float mid = lane.Length * 0.5f;
                Vector3 p = lane.PointAt(mid) + Vector3.up * 0.3f;
                Vector3 d = lane.DirectionAt(mid);
                Vector3 r = new Vector3(d.z, 0f, -d.x);
                Gizmos.DrawLine(p, p - d * 1.5f + r * 0.8f);
                Gizmos.DrawLine(p, p - d * 1.5f - r * 0.8f);
            }
    }
}
