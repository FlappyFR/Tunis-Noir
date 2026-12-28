using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

/// <summary>
/// Où l'eau tombe : la hauteur du premier obstacle vu du ciel, sur 100 m autour du joueur (docs/METEO.md, partie 10). Refaite par bandes quand il se déplace de 10 m, sur les autres cœurs du processeur.
/// Les gouttes, le sol mouillé, Mouille et les PNJ lisent la même carte : il ne pleut jamais sous un toit. Voitures et passants n'y sont pas.
/// </summary>
[AddComponentMenu("")] // créée toute seule
[DefaultExecutionOrder(-988)]
public class CarteAbri : MonoBehaviour
{
    public const int N = 256;
    public const float Case = 0.4f, Taille = N * Case;
    private const float Vide = -10000f, Haut = 90f, Bas = 60f;

    private static CarteAbri instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { instance = null; voulue = false; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Carte des abris").AddComponent<CarteAbri>(); DontDestroyOnLoad(instance.gameObject); }

    private static readonly int CarteId = Shader.PropertyToID("_CarteAbri"), InfoId = Shader.PropertyToID("_CarteAbriInfo");
    private static readonly RaycastHit[] touches = new RaycastHit[24];
    private static bool voulue;

    private readonly float[] haut = new float[N * N];
    private readonly int[] places = new int[N * N];
    private NativeArray<RaycastCommand> rayons;
    private NativeArray<RaycastHit> trouves;
    private JobHandle travail;
    private bool enCours, prete;
    private int nombre, cx, cz, vx, vz;
    private Texture2D image;
    private Transform monde;

    /// <summary>Nombre de mesures faites (essais).</summary>
    public static int Mesures { get; private set; }
    public static bool Prete => instance != null && instance.prete;

    private void Awake()
    {
        image = new Texture2D(N, N, TextureFormat.RFloat, false, true) { name = "Carte des abris", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
        Shader.SetGlobalVector(InfoId, Vector4.zero);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += SurScene;
    }
    private void OnDestroy() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= SurScene; Finir(false); Destroy(image); Shader.SetGlobalVector(InfoId, Vector4.zero); }
    private void SurScene(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => prete = false;

    /// <summary>Le décor a changé (essais, chantier) : tout mesurer de nouveau.</summary>
    public static void Refaire() { if (instance != null) { instance.Finir(false); instance.prete = false; instance.Suivre(true); } }

    private void Update()
    {
        // Par beau temps et sol sec, personne n'en a besoin
        bool utile = Meteo.Actif && (Meteo.Etat.pluie > 0f || Meteo.Etat.neige > 0f || SolMouille.Humidite > 0f || SolMouille.Sable > 0f || SolMouille.Grele > 0f || SolAffiche.Neige > 0f || SolAffiche.BoueVisible || voulue);
        voulue = false;
        if (enCours && travail.IsCompleted) Finir(true);
        if (utile) Suivre(false);
    }

    private void Suivre(bool toutDeSuite)
    {
        var cam = OeilDuJoueur.Camera;
        if (cam == null || enCours) return;
        Vector3 o = cam.transform.position;
        int x = Mathf.FloorToInt(o.x / Case), z = Mathf.FloorToInt(o.z / Case);
        if (prete && Mathf.Abs(x - cx) < 25 && Mathf.Abs(z - cz) < 25) return;
        // Seulement les cases qui viennent d'entrer ; la carte s'enroule sur elle-même
        nombre = 0;
        const int d = N / 2;
        for (int j = z - d; j < z + d; j++)
            for (int i = x - d; i < x + d; i++)
                if (!prete || i < cx - d || i >= cx + d || j < cz - d || j >= cz + d) places[nombre++] = (j & (N - 1)) * N + (i & (N - 1));
        bool toute = !prete;
        if (rayons.IsCreated) { rayons.Dispose(); trouves.Dispose(); }
        rayons = new NativeArray<RaycastCommand>(nombre, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        trouves = new NativeArray<RaycastHit>(nombre, Allocator.Persistent);
        var regle = new QueryParameters(Physics.DefaultRaycastLayers, false, QueryTriggerInteraction.Ignore, false);
        int n = 0;
        for (int j = z - d; j < z + d; j++)
            for (int i = x - d; i < x + d; i++)
                if (toute || i < cx - d || i >= cx + d || j < cz - d || j >= cz + d) rayons[n++] = new RaycastCommand(new Vector3((i + 0.5f) * Case, o.y + Haut, (j + 0.5f) * Case), Vector3.down, regle, Haut + Bas);
        (vx, vz) = (x, z);
        travail = RaycastCommand.ScheduleBatch(rayons, trouves, 256);
        JobHandle.ScheduleBatchedJobs();
        enCours = true;
        // La première fois, on ne peut pas attendre : il pleuvrait dans les maisons
        if (toute || toutDeSuite) Finir(true);
    }

    private void Finir(bool garder)
    {
        if (enCours)
        {
            travail.Complete();
            enCours = false;
            if (garder)
            {
                Collider dernier = null; bool fixe = false;
                for (int k = 0; k < nombre; k++)
                {
                    var t = trouves[k];
                    float y = Vide;
                    var c = t.collider;
                    if (c != null)
                    {
                        if (c != dernier) (dernier, fixe) = (c, Fixe(c));
                        y = fixe ? t.point.y : Dessous(rayons[k].from);
                    }
                    haut[places[k]] = y;
                }
                (cx, cz, prete) = (vx, vz, true);
                Mesures++;
                image.SetPixelData(haut, 0);
                image.Apply(false);
                Shader.SetGlobalTexture(CarteId, image);
                Shader.SetGlobalVector(InfoId, new Vector4(1f / Taille, (cx + 0.5f) * Case, (cz + 0.5f) * Case, Taille * 0.5f - 1f));
            }
        }
        if (rayons.IsCreated) { rayons.Dispose(); trouves.Dispose(); }
    }

    // Une voiture ou un passant : on regarde dessous
    private static bool Fixe(Collider c) => c.attachedRigidbody == null && !(c is CharacterController) && c.GetComponentInParent<CarController>() == null && c.GetComponentInParent<PedestrianAI>() == null;
    private static float Dessous(Vector3 o)
    {
        int n = Physics.RaycastNonAlloc(o, Vector3.down, touches, Haut + Bas, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float y = Vide;
        for (int i = 0; i < n; i++) if (touches[i].point.y > y && Fixe(touches[i].collider)) y = touches[i].point.y;
        return y;
    }

    /// <summary>Hauteur du premier obstacle vu du ciel au-dessus de ce point. Faux si on ne sait pas encore, ou si c'est trop loin.</summary>
    public static bool Sommet(Vector3 p, out float y)
    {
        y = Vide;
        voulue = true;
        if (instance == null || !instance.prete) return false;
        int i = Mathf.FloorToInt(p.x / Case), j = Mathf.FloorToInt(p.z / Case);
        if (Mathf.Abs(i - instance.cx) >= N / 2 - 1 || Mathf.Abs(j - instance.cz) >= N / 2 - 1) return false;
        y = instance.haut[(j & (N - 1)) * N + (i & (N - 1))];
        return true;
    }

    /// <summary>Quelque chose protège ce point de la pluie. p : le haut de ce qu'on veut abriter.</summary>
    public static bool Abrite(Vector3 p)
    {
        if (Sommet(p, out float y)) return y > p.y + 0.25f;
        int n = Physics.RaycastNonAlloc(p, Vector3.up, touches, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (Fixe(touches[i].collider)) return true;
        return false;
    }

    /// <summary>L'abri le plus proche de ce point, à moins de tant de mètres : une case couverte où l'on tient debout.</summary>
    public static bool PlusProche(Vector3 pieds, float loin, out Vector3 abri)
    {
        abri = pieds;
        voulue = true;
        if (instance == null || !instance.prete) return false;
        float mieux = loin * loin;
        bool oui = false;
        int r = Mathf.CeilToInt(loin / Case), i0 = Mathf.FloorToInt(pieds.x / Case), j0 = Mathf.FloorToInt(pieds.z / Case);
        for (int j = -r; j <= r; j += 2)
            for (int i = -r; i <= r; i += 2)
            {
                float d = (i * i + j * j) * Case * Case;
                if (d >= mieux) continue;
                var p = new Vector3((i0 + i + 0.5f) * Case, pieds.y, (j0 + j + 0.5f) * Case);
                if (!Sommet(p, out float y) || y < pieds.y + 2.1f || y > pieds.y + 14f) continue;
                // Assez profond, et rien dans la place : un mur épais aussi est « couvert »
                if (!Sommet(p + Vector3.right * Case, out float y1) || y1 < pieds.y + 2.1f || !Sommet(p - Vector3.right * Case, out y1) || y1 < pieds.y + 2.1f) continue;
                if (Physics.CheckCapsule(p + Vector3.up * 0.55f, p + Vector3.up * 1.6f, 0.28f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                (mieux, abri, oui) = (d, p, true);
            }
        return oui;
    }
}
