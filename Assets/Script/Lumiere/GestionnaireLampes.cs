using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Partage les vraies lumières entre toutes les lampes (docs/LUMIERE.md, partie 6). Quatre fois par seconde, les mieux notées gagnent ; les autres brillent, ont un halo, et une tache claire au sol jusqu'à 150 m.
/// Une seule réserve, jamais agrandie en jouant. Les phares, la lampe du téléphone et les autres lumières prioritaires sont comptés en premier.
/// </summary>
[DefaultExecutionOrder(170)] // après tout ce qui éclaire
[AddComponentMenu("")] // créé tout seul
public class GestionnaireLampes : MonoBehaviour
{
    public const float Simulee = 150f, Passage = 0.5f, Avantage = 1.2f, HorsImage = 1f / 3f;
    /// <summary>Lampes de la rue : coupées, il ne reste que les ampoules.</summary>
    public static bool Actif { get; set; } = true;
    public static bool Taches { get; set; } = true;
    private static GestionnaireLampes instance;
    private static readonly List<Light> prioritaires = new List<Light>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { instance = null; Actif = Taches = true; prioritaires.Clear(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { if (instance == null) { instance = new GameObject("Lampes").AddComponent<GestionnaireLampes>(); DontDestroyOnLoad(instance.gameObject); } }

    private sealed class Pret { public Light lumiere; public LumiereDeNuit.Lampe a; }
    private readonly List<Pret> reserve = new List<Pret>();
    private readonly List<LumiereDeNuit.Lampe> rang = new List<LumiereDeNuit.Lampe>(), reelles = new List<LumiereDeNuit.Lampe>();
    private readonly Plane[] cadre = new Plane[6];
    private float prochain;
    private static bool toutDeSuite;

    // Pour le panneau et les essais
    public static int Reelles => instance != null ? instance.reelles.Count : 0;
    public static int Simulees { get; private set; }
    public static int Lointaines { get; private set; }
    public static int Prioritaires { get { int n = 0; foreach (var l in prioritaires) if (l != null && l.isActiveAndEnabled) n++; return n; } }
    public static int AvecOmbres { get { int n = 0; foreach (var l in prioritaires) if (l != null && l.isActiveAndEnabled && l.shadows != LightShadows.None) n++; if (instance != null) foreach (var l in instance.reelles) if (l.reelle != null && l.reelle.shadows != LightShadows.None) n++; return n; } }
    /// <summary>Les vraies lampes de la rue, les mieux notées d'abord.</summary>
    public static IReadOnlyList<LumiereDeNuit.Lampe> LesMieuxNotees => instance != null ? instance.reelles : (IReadOnlyList<LumiereDeNuit.Lampe>)Array.Empty<LumiereDeNuit.Lampe>();

    public static float Note(float force, float portee, float distance) => force * portee / Mathf.Max(distance, 5f);

    /// <summary>Une lumière toujours vraie, comptée avant les lampes : phares, téléphone, gyrophare.</summary>
    public static Light Prioritaire(string nom, Transform parent)
    {
        var l = new GameObject(nom).AddComponent<Light>();
        l.transform.SetParent(parent, false);
        (l.enabled, l.shadows) = (false, LightShadows.None);
        GroupesLumiere.Mettre(l, GroupesLumiere.Tous);
        prioritaires.RemoveAll(x => x == null);
        prioritaires.Add(l);
        return l;
    }
    internal static void ToutDeSuite() => toutDeSuite = true;

    private void Awake()
    {
        for (int i = 0; i < 64; i++)
        {
            var l = new GameObject("Vraie " + (i + 1)).AddComponent<Light>();
            l.transform.SetParent(transform, false);
            (l.enabled, l.shadows) = (false, LightShadows.None);
            reserve.Add(new Pret { lumiere = l });
        }
        Monter();
    }
    private void OnDestroy() { Destroy(mesh); Destroy(matiere); }

    private void LateUpdate()
    {
        var cam = OeilDuJoueur.Camera;
        if (cam == null) return;
        if (toutDeSuite || Time.unscaledTime >= prochain) { prochain = Time.unscaledTime + 0.25f; toutDeSuite = false; Noter(cam); LampeVille.SePlaindre(cam.transform.position); }
        Eclairer(Time.deltaTime);
        Dessiner(cam.transform.position);
    }

    // ------------------------------------------------------------------
    // Qui a droit à une vraie lumière
    // ------------------------------------------------------------------

    private void Noter(Camera cam)
    {
        rang.Clear();
        Vector3 o = cam.transform.position;
        GeometryUtility.CalculateFrustumPlanes(cam, cadre);
        int rayons = 8; Simulees = Lointaines = 0;
        foreach (var l in LumiereDeNuit.Allumees)
        {
            if (l.Perdue) continue;
            Vector3 p = l.Place; float loin = (p - o).magnitude;
            l.loin = loin;
            if (loin < Simulee) Simulees++; else Lointaines++;
            if (!l.solConnu && loin < Simulee + 20f && rayons > 0) { rayons--; ChercherLeSol(l, p); }
            bool enferme = l.zone != null && !l.zone.Ouverte && !l.zone.Dedans(o);
            l.note = enferme || loin > Simulee ? 0f : Note(l.Force, l.Portee, loin) * (Voit(p, l.Portee) ? 1f : HorsImage) * (l.choisie ? Avantage : 1f);
            if (l.note > 0f) rang.Add(l);
            l.choisie = l.ombre = false;
        }
        rang.Sort((a, b) => b.note.CompareTo(a.note));
        var q = LumiereDuJeu.Qualite;
        int place = Actif ? Mathf.Max(0, q.vraies - Prioritaires) : 0, ombres = q.avecOmbres;
        foreach (var l in prioritaires) if (l != null && l.isActiveAndEnabled && l.shadows != LightShadows.None) ombres--;
        for (int i = 0; i < rang.Count && i < place; i++) rang[i].choisie = true;
        // D'abord celles dont l'ombre est obligatoire : une pièce ouverte sur la rue
        foreach (var l in rang) if (l.choisie && l.OmbreVoulue && ombres > 0) { l.ombre = true; ombres--; }
        foreach (var l in rang) if (l.choisie && !l.ombre && l.Angle > 0f && l.loin < 40f && ombres > 0) { l.ombre = true; ombres--; }
        // Une remplaçante attend que l'ancienne ait fini de s'éteindre : jamais plus que le total, même le temps d'un fondu
        foreach (var l in rang) if (l.choisie && l.part <= 0f && reelles.Count < place && !reelles.Contains(l)) reelles.Add(l);
        reelles.Sort((a, b) => b.note.CompareTo(a.note));
        // Des phares viennent de s'allumer : il faut leur laisser la place tout de suite
        for (int i = reelles.Count - 1; i >= 0 && reelles.Count > place; i--) if (!reelles[i].choisie) { Rendre(reelles[i]); reelles.RemoveAt(i); }
        Simulees = Mathf.Max(0, Simulees - reelles.Count);
    }

    private bool Voit(Vector3 p, float r) { foreach (var x in cadre) if (x.GetDistanceToPoint(p) < -r * 0.6f) return false; return true; }

    private static readonly RaycastHit[] touches = new RaycastHit[8];
    private static void ChercherLeSol(LumiereDeNuit.Lampe l, Vector3 p)
    {
        // Sous l'ampoule, un peu à côté du mât, sans compter les gens ni les voitures
        int n = Physics.RaycastNonAlloc(p + Vector3.down * 0.3f, Vector3.down, touches, 25f, ~0, QueryTriggerInteraction.Ignore); float mieux = float.MaxValue;
        for (int i = 0; i < n; i++) if (touches[i].rigidbody == null && !(touches[i].collider is CharacterController) && touches[i].distance < mieux) { mieux = touches[i].distance; (l.sol, l.normale, l.solConnu) = (touches[i].point, touches[i].normal, true); }
    }

    // ------------------------------------------------------------------
    // Le passage d'un niveau à l'autre, en une demi-seconde
    // ------------------------------------------------------------------

    private void Eclairer(float dt)
    {
        for (int i = reelles.Count - 1; i >= 0; i--)
        {
            var l = reelles[i];
            if (l.Perdue || !l.allumee) { Rendre(l); reelles.RemoveAt(i); continue; }
            if (l.reelle == null && !Preter(l)) continue;
            // À peine allumée : elle s'allume d'un coup, sans passer par la tache
            l.part = l.neuve && l.choisie ? 1f : Mathf.MoveTowards(l.part, l.choisie ? 1f : 0f, dt / Passage);
            l.neuve = false;
            if (l.part <= 0f && !l.choisie) { Rendre(l); reelles.RemoveAt(i); continue; }
            var v = l.reelle;
            v.enabled = true;
            l.dose = Mathf.MoveTowards(l.dose, l.ombre ? 1f : 0f, dt / Passage);
            bool ombre = l.dose > 0f;
            if (v.shadows != LightShadows.None != ombre) v.shadows = ombre ? LightShadows.Soft : LightShadows.None;
            if (ombre) v.shadowStrength = l.dose;
            v.intensity = l.Intensite * l.part;
            if (l.lumiere != null) continue;
            v.transform.SetPositionAndRotation(l.place, l.sens);
            (v.color, v.range) = (l.couleur, l.portee);
        }
        foreach (var l in LumiereDeNuit.Allumees) if (!l.choisie) l.neuve = false;
        // Un cône qu'on devine sous les vieux lampadaires
        float air = HalosFeux.Nuit * ConesDeLumiere.Air;
        if (air > 0.05f) foreach (var l in reelles) if (l.ville != null && l.ville.fiche.cone > 0f && l.lumiere == null && l.part > 0f && l.solConnu) { float haut = Mathf.Max(1f, l.Place.y - l.sol.y); ConesDeLumiere.Ajouter(l.Place, Quaternion.LookRotation(Vector3.down, Vector3.forward), haut, 0.12f, haut * 0.6f, l.Couleur, l.ville.fiche.cone * l.part * air); }
    }

    private bool Preter(LumiereDeNuit.Lampe l)
    {
        if (l.lumiere != null) { l.reelle = l.lumiere; return true; }
        foreach (var p in reserve)
        {
            if (p.a != null) continue;
            p.a = l; l.reelle = p.lumiere;
            var v = p.lumiere;
            v.type = l.angle > 0f ? LightType.Spot : LightType.Point;
            if (l.angle > 0f) { v.spotAngle = l.angle; v.innerSpotAngle = l.angle * 0.5f; }
            (v.shadowNearPlane, v.shadowBias, v.shadowNormalBias) = (0.35f, 0.05f, 0.3f);
            GroupesLumiere.Mettre(v, l.Groupe);
            return true;
        }
        return false;
    }

    private void Rendre(LumiereDeNuit.Lampe l)
    {
        (l.part, l.dose, l.choisie, l.ombre) = (0f, 0f, false, false);
        if (l.reelle != null) { l.reelle.enabled = false; l.reelle.shadows = LightShadows.None; }
        if (l.lumiere == null) foreach (var p in reserve) if (p.a == l) p.a = null;
        l.reelle = null;
    }
    /// <summary>Son groupe vient de changer : une porte s'est ouverte.</summary>
    internal static void Regrouper(LumiereDeNuit.Lampe l) { if (l.reelle != null) GroupesLumiere.Mettre(l.reelle, l.Groupe); toutDeSuite = true; }

    // ------------------------------------------------------------------
    // Les taches au sol : la même lumière, calculée pour le sol seulement, en un seul dessin
    // ------------------------------------------------------------------

    private Mesh mesh;
    private Material matiere;
    private MeshRenderer rendu;
    private readonly List<Vector3> points = new List<Vector3>();
    private readonly List<Vector4> coins = new List<Vector4>(), formes = new List<Vector4>(), teintes = new List<Vector4>();
    private readonly List<int> faces = new List<int>();

    private void Monter()
    {
        mesh = new Mesh { name = "Taches de lampes" };
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        rendu = gameObject.AddComponent<MeshRenderer>();
        rendu.sharedMaterial = matiere = new Material(Resources.Load<Shader>("Lumiere/TacheDeLampe"));
        (rendu.shadowCastingMode, rendu.receiveShadows, rendu.enabled) = (ShadowCastingMode.Off, false, false);
        rendu.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
    }

    private void Dessiner(Vector3 o)
    {
        points.Clear(); coins.Clear(); formes.Clear(); teintes.Clear();
        if (Actif && Taches)
        {
            matiere.SetVector("_BrumeDensite", new Vector4(RenderSettings.fog ? RenderSettings.fogDensity : 0f, 0f, 0f, 0f));
            Color c = RenderSettings.ambientSkyColor.linear; var astre = RenderSettings.sun;
            if (astre != null && astre.isActiveAndEnabled) c += astre.color.linear * (astre.useColorTemperature ? Mathf.CorrelatedColorTemperatureToRGB(astre.colorTemperature) : Color.white) * (astre.intensity * Mathf.Max(0f, -astre.transform.forward.y));
            Vector3 ambiante = new Vector3(Mathf.Max(0.003f, c.r), Mathf.Max(0.003f, c.g), Mathf.Max(0.003f, c.b)); // ce qui éclaire déjà le sol
            foreach (var l in LumiereDeNuit.Allumees)
            {
                if (l.Perdue || !l.solConnu || l.part >= 1f || l.zone != null || !l.dehors) continue;
                Vector3 p = l.Place; float loin = (p - o).magnitude;
                float n = (1f - l.part) * Mathf.Clamp01((Simulee - loin) / 25f);
                if (n <= 0f || points.Count >= 4 * 300) continue;
                float h = Mathf.Max(0.5f, p.y - l.sol.y), angle = l.Angle * 0.5f * Mathf.Deg2Rad, portee = l.Portee;
                float r = Mathf.Min(angle > 0f ? h * Mathf.Tan(Mathf.Min(angle, 1.4f)) : portee, Mathf.Sqrt(Mathf.Max(0.1f, portee * portee - h * h)));
                Vector3 x = Vector3.Cross(l.normale, Vector3.forward).normalized * r, z = Vector3.Cross(x, l.normale).normalized * r;
                Color t = l.Couleur.linear * (l.Intensite * n); t = new Color(t.r / ambiante.x, t.g / ambiante.y, t.b / ambiante.z);
                for (int i = 0; i < 4; i++)
                {
                    float u = i % 2 * 2 - 1, v = i / 2 * 2 - 1;
                    points.Add(l.sol + l.normale * 0.04f + x * u + z * v);
                    coins.Add(new Vector4(u * r, v * r, 0f, 0f));
                    formes.Add(new Vector4(h, portee, angle > 0f ? Mathf.Cos(angle) : -1f, angle > 0f ? Mathf.Cos(angle * 0.5f) : -0.9f));
                    teintes.Add(t);
                }
            }
        }
        int k = points.Count / 4;
        if (rendu.enabled != k > 0) rendu.enabled = k > 0;
        if (k == 0) return;
        for (int i = faces.Count / 6; i < k; i++) { int j = i * 4; faces.Add(j); faces.Add(j + 2); faces.Add(j + 1); faces.Add(j + 1); faces.Add(j + 2); faces.Add(j + 3); }
        mesh.Clear();
        mesh.SetVertices(points); mesh.SetUVs(0, coins); mesh.SetUVs(1, formes); mesh.SetUVs(2, teintes);
        mesh.SetTriangles(faces, 0, k * 6, 0, false);
        mesh.bounds = new Bounds(o, Vector3.one * 600f);
    }
}
