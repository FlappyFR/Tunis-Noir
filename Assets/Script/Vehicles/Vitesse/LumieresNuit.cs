using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// La nuit en roulant (docs/FLOU_DE_VITESSE.md, partie 9) : les halos des lampes s'étirent dans le sens de leur mouvement à l'écran, et sous chaque lampadaire allumé
/// une lumière glisse de l'avant vers l'arrière sur la voiture du joueur, puis sur le conducteur.
/// </summary>
[DefaultExecutionOrder(150)] // avant HalosFeux
[AddComponentMenu("")] // créé tout seul
public class LumieresNuit : MonoBehaviour
{
    /// <summary>Halos étirés (le joueur peut aussi les couper dans ses réglages).</summary>
    public static bool Trainees { get; set; } = true;
    /// <summary>Lumière des lampadaires qui glisse sur la carrosserie.</summary>
    public static bool Balayage { get; set; } = true;
    private static LumieresNuit instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Remettre() { instance = null; Trainees = Balayage = true; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { instance = new GameObject("Lumières de la nuit").AddComponent<LumieresNuit>(); DontDestroyOnLoad(instance.gameObject); }

    private class Passage { public Light lumiere; public LumiereDeNuit.Lampe lampe; public float part; }
    private readonly Passage[] passages = new Passage[2];
    private CarCamera voiture;
    private CarController derniereVoiture;
    private AffichageFluide fluide;
    private Camera vue;
    private Matrix4x4 derniere, avant, ici;
    private int image = -9;

    /// <summary>Part du mouvement à l'écran qui s'étire, à cette image (0 = des points).</summary>
    public static float Etire { get; private set; }
    /// <summary>Lumières de balayage allumées (tests).</summary>
    public static int Allumees { get { int n = 0; if (instance != null) foreach (var p in instance.passages) if (p.lumiere.enabled) n++; return n; } }
    /// <summary>Le lampadaire de chaque lumière, et sa force de 0 à 1 (tests).</summary>
    public static (LumiereDeNuit.Lampe lampe, float part, Vector3 place) Lire(int i) => instance == null || !instance.passages[i].lumiere.enabled ? default : (instance.passages[i].lampe, instance.passages[i].part, instance.passages[i].lumiere.transform.position);

    private void Awake()
    {
        for (int i = 0; i < passages.Length; i++)
        {
            var l = GestionnaireLampes.Prioritaire("Balayage " + (i + 1), transform);
            (l.type, l.spotAngle, l.innerSpotAngle, l.shadows, l.enabled) = (LightType.Spot, 78f, 30f, LightShadows.None, false);
            passages[i] = new Passage { lumiere = l };
        }
    }
    private void OnEnable() => RenderPipelineManager.beginCameraRendering += AvantLImage;
    private void OnDisable() { RenderPipelineManager.beginCameraRendering -= AvantLImage; Shader.SetGlobalFloat(EtireId, 0f); }

    private static readonly int EtireId = Shader.PropertyToID("_HaloEtire"), VueId = Shader.PropertyToID("_HaloVue"), AvantId = Shader.PropertyToID("_HaloVueAvant");

    // Après toutes les caméras et le calcul du flou : la même part que lui
    private void AvantLImage(ScriptableRenderContext contexte, Camera c)
    {
        if (c != OeilDuJoueur.Camera) { Shader.SetGlobalFloat(EtireId, 0f); return; } // rétroviseurs, photos
        Matrix4x4 m = c.nonJitteredProjectionMatrix * c.worldToCameraMatrix;
        if (Time.frameCount != image)
        {
            var r = ReglagesVitesse.ParDefaut;
            bool suite = image == Time.frameCount - 1 && c == vue;
            var flou = FlouVitesse.DuJoueur;
            Etire = suite && Trainees && OptionsDuJoueur.Actuelles.trainees && flou != null ? flou.Intensite * HalosFeux.Nuit * ReglagesVitesse.Passage(r.vitesseDesTrainees.x, r.vitesseDesTrainees.y, flou.Kmh) : 0f;
            Shader.SetGlobalMatrix(AvantId, suite ? derniere : m);
            Shader.SetGlobalMatrix(VueId, m);
            Shader.SetGlobalVector("_HaloBornes", new Vector4(r.trainee, r.traineeRouge, 0f, 0f));
            (avant, ici) = (suite ? derniere : m, m);
            (derniere, image, vue) = (m, Time.frameCount, c);
        }
        Shader.SetGlobalFloat(EtireId, Etire);
    }

    /// <summary>Longueur en pixels (1080 lignes) de la traînée d'un point qui a bougé de tant à l'écran : la formule de l'image, pour les tests.</summary>
    public static float Longueur(float pixels, bool rouge) { var r = ReglagesVitesse.ParDefaut; return Mathf.Min(pixels * Etire * (rouge ? r.traineeRouge : 1f), r.trainee); }

    /// <summary>Déplacement à l'écran d'un point depuis l'image d'avant, en pixels (1080 lignes), calculé comme dans le shader (tests).</summary>
    public static float Mouvement(Vector3 place, Vector3 vitesse)
    {
        if (instance == null || instance.vue == null) return 0f;
        Vector4 a = instance.ici * new Vector4(place.x, place.y, place.z, 1f);
        place -= vitesse * Time.deltaTime;
        Vector4 z = instance.avant * new Vector4(place.x, place.y, place.z, 1f);
        if (a.w <= 0.05f || z.w <= 0.05f) return 0f;
        return new Vector2((a.x / a.w - z.x / z.w) * 540f * instance.vue.aspect, (a.y / a.w - z.y / z.w) * 540f).magnitude;
    }

    private void LateUpdate()
    {
        var r = ReglagesVitesse.ParDefaut;
        var cam = OeilDuJoueur.Camera;
        LesLampes(cam);
        if (voiture == null || cam == null || voiture.gameObject != cam.gameObject) voiture = cam != null ? cam.GetComponent<CarCamera>() : null;
        var c = voiture != null && voiture.isActiveAndEnabled ? voiture.Car : null;
        bool nuit = Balayage && c != null && HalosFeux.Nuit > 0.05f;
        if (c != derniereVoiture) { derniereVoiture = c; fluide = c != null ? c.GetComponent<AffichageFluide>() : null; }
        Vector3 toit = c != null ? c.transform.TransformPoint(0f, 1.1f, 0f) : Vector3.zero;
        if (fluide != null) toit = fluide.Decalage.MultiplyPoint3x4(toit); // là où elle sera dessinée
        // Les deux lampadaires allumés les plus proches : celui qu'on quitte, celui qui arrive
        LumiereDeNuit.Lampe a = null, b = null; float da = r.porteeDuBalayage, db = da;
        if (nuit)
            foreach (var l in LumiereDeNuit.Allumees)
            {
                float d = Proche(l, toit);
                if (d < da) { (b, db) = (a, da); (a, da) = (l, d); } else if (d < db) (b, db) = (l, d);
            }
        foreach (var p in passages) if (p.lampe != a && p.lampe != b) p.lampe = null;
        foreach (var l in new Paire(a, b))
        {
            if (l == null || passages[0].lampe == l || passages[1].lampe == l) continue;
            var libre = passages[0].lampe == null ? passages[0] : passages[1];
            (libre.lampe, libre.part) = (l, 0f);
        }
        foreach (var p in passages)
        {
            if (p.lampe == null || p.lampe.Perdue || !p.lampe.allumee) { p.lumiere.enabled = false; p.part = 0f; continue; }
            float d = Proche(p.lampe, toit);
            p.part = Mathf.SmoothStep(0f, 1f, 1f - d / r.porteeDuBalayage) * HalosFeux.Nuit;
            // Posée tout près, sur la ligne entre la lampe et le toit : elle n'éclaire que la voiture, et glisse quand la voiture avance
            Vector3 vers = p.lampe.Place - toit;
            float loin = vers.magnitude, pres = Mathf.Min(loin, 2.7f);
            vers /= Mathf.Max(0.01f, loin);
            p.lumiere.transform.SetPositionAndRotation(toit + vers * pres, Quaternion.LookRotation(-vers, c.transform.forward));
            // La même lumière au toit que la vraie lampe, ramenée à cette distance
            float force = Mathf.Min(p.lampe.Intensite, 60f) * pres * pres / Mathf.Max(16f, loin * loin);
            (p.lumiere.color, p.lumiere.range, p.lumiere.intensity, p.lumiere.enabled) = (p.lampe.Couleur, 4.6f, force * p.part * r.forceDuBalayage, p.part > 0.01f);
        }
    }

    private readonly struct Paire
    {
        private readonly LumiereDeNuit.Lampe a, b;
        public Paire(LumiereDeNuit.Lampe a, LumiereDeNuit.Lampe b) => (this.a, this.b) = (a, b);
        public Suite GetEnumerator() => new Suite { a = a, b = b, i = -1 };
        public struct Suite { public LumiereDeNuit.Lampe a, b; public int i; public LumiereDeNuit.Lampe Current => i == 0 ? a : b; public bool MoveNext() => ++i < 2; }
    }

    // Vue de dessus ; une lampe trop haute ou plus basse que le toit n'éclaire pas la voiture
    private static float Proche(LumiereDeNuit.Lampe l, Vector3 toit)
    {
        if (l.Perdue || !l.dehors) return float.MaxValue;
        Vector3 e = l.Place - toit;
        if (e.y < 1f || e.y > 12f) return float.MaxValue;
        e.y = 0f;
        return e.magnitude;
    }

    private const float Lointaine = 900f;
    // Les halos des lampadaires et des enseignes : l'œil les voit comme ceux des phares
    private void LesLampes(Camera cam)
    {
        if (cam == null || HalosFeux.Nuit < 0.05f) return;
        var r = ReglagesVitesse.ParDefaut;
        Vector3 ici = cam.transform.position;
        foreach (var l in LumiereDeNuit.Allumees)
        {
            if (l.Perdue || !l.dehors || l.zone != null) continue;
            Vector3 p = l.Place;
            float d = (p - ici).sqrMagnitude, max = r.porteeDesLampes * r.porteeDesLampes;
            if (d > Lointaine * Lointaine) continue;
            // Au-delà de la portée des halos, il reste un simple point lumineux
            float n = Mathf.Max(1f - d / max, 0.22f * (1f - d / (Lointaine * Lointaine))) * (l.ville != null ? l.ville.Niveau : 1f);
            HalosFeux.Ajouter(p, Vector3.down, l.Couleur * (0.9f * HalosFeux.Nuit * n), r.haloDesLampes, -1f);
        }
    }
}
