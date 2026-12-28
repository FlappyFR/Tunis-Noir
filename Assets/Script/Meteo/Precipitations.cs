using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tout ce qui tombe ou vole autour de la caméra : pluie, grêle, neige, sable (docs/METEO.md, partie 10). Calculé par la carte graphique dans un volume de 15 m ; plus loin, le voile du brouillard suffit.
/// Rien sous un toit (CarteAbri) ni dans une voiture. Le joueur règle la densité : l'image change, jamais la conduite ni ce que voient les PNJ.
/// </summary>
[AddComponentMenu("")] // créé tout seul
[DefaultExecutionOrder(320)] // après la caméra
public class Precipitations : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    public static Precipitations Instance { get; private set; }
    /// <summary>Intensité de la grêle en ce moment, de 0 à 1 (voir Foudre).</summary>
    public static float Grele { get; set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Actif = true; Instance = null; Grele = 0f; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() { Instance = new GameObject("Précipitations").AddComponent<Precipitations>(); DontDestroyOnLoad(Instance.gameObject); }

    private static readonly int DecalageId = Shader.PropertyToID("_Decalage"), VolumeId = Shader.PropertyToID("_Volume"), VitesseId = Shader.PropertyToID("_Vitesse"), FormeId = Shader.PropertyToID("_Forme"), TeinteId = Shader.PropertyToID("_Teinte"), VoituresId = Shader.PropertyToID("_Voitures"), NombreId = Shader.PropertyToID("_NombreDeVoitures");

    private class Couche
    {
        public MeshRenderer rendu; public Vector3 volume, decalage; public MaterialPropertyBlock bloc = new MaterialPropertyBlock();
        /// <summary>Part des grains montrés, de 0 à 1.</summary>
        public float part;
    }
    private Couche pluiePres, pluieLoin, eclats, grele, neige, sable;
    private Mesh grains;
    private Material tombe, touche;
    private readonly Matrix4x4[] voitures = new Matrix4x4[4];
    private int nombreDeVoitures;

    /// <summary>Part des gouttes montrées en ce moment (essais).</summary>
    public float Gouttes => pluiePres != null && pluiePres.rendu.enabled ? pluiePres.part : 0f;
    public float Flocons => neige != null && neige.rendu.enabled ? neige.part : 0f;
    public float Grains => sable != null && sable.rendu.enabled ? sable.part : 0f;

    private const int Maximum = 5000;

    // Un seul maillage de petits carrés ; tout le reste se calcule dans le shader
    private void Preparer()
    {
        var points = new Vector3[Maximum * 4]; var coins = new Vector3[Maximum * 4]; var t = new int[Maximum * 6];
        var hasard = new System.Random(4);
        for (int i = 0; i < Maximum; i++)
        {
            var p = new Vector3((float)hasard.NextDouble(), (float)hasard.NextDouble(), (float)hasard.NextDouble());
            for (int k = 0; k < 4; k++) { points[i * 4 + k] = p; coins[i * 4 + k] = new Vector3(k % 2 == 0 ? -1f : 1f, k < 2 ? 0f : 1f, (i + 0.5f) / Maximum); }
            int a = i * 4, j = i * 6;
            (t[j], t[j + 1], t[j + 2], t[j + 3], t[j + 4], t[j + 5]) = (a, a + 2, a + 1, a + 1, a + 2, a + 3);
        }
        grains = new Mesh { name = "Grains", indexFormat = IndexFormat.UInt32 };
        grains.SetVertices(points); grains.SetUVs(0, coins); grains.SetTriangles(t, 0, false);
        grains.bounds = new Bounds(Vector3.zero, Vector3.one * 20000f);
        grains.UploadMeshData(true);
        tombe = new Material(Resources.Load<Shader>("Meteo/Precipitations")) { hideFlags = HideFlags.HideAndDontSave };
        touche = new Material(Resources.Load<Shader>("Meteo/Eclats")) { hideFlags = HideFlags.HideAndDontSave };
        pluiePres = Creer("Pluie, près", new Vector3(12f, 9f, 12f), tombe);
        pluieLoin = Creer("Pluie, loin", new Vector3(30f, 16f, 30f), tombe);
        eclats = Creer("Éclats de pluie", new Vector3(24f, 1f, 24f), touche);
        grele = Creer("Grêle", new Vector3(18f, 10f, 18f), tombe);
        neige = Creer("Neige", new Vector3(24f, 12f, 24f), tombe);
        sable = Creer("Sable", new Vector3(26f, 9f, 26f), tombe);
    }

    private Couche Creer(string nom, Vector3 volume, Material m)
    {
        var o = new GameObject(nom);
        o.transform.SetParent(transform, false);
        o.AddComponent<MeshFilter>().sharedMesh = grains;
        var r = o.AddComponent<MeshRenderer>();
        (r.sharedMaterial, r.shadowCastingMode, r.receiveShadows, r.enabled, r.motionVectorGenerationMode) = (m, ShadowCastingMode.Off, false, false, MotionVectorGenerationMode.Camera);
        return new Couche { rendu = r, volume = volume };
    }

    private void OnDestroy() { if (grains != null) Destroy(grains); if (tombe != null) Destroy(tombe); if (touche != null) Destroy(touche); }

    private void LateUpdate()
    {
        var e = Meteo.Etat;
        bool oui = Actif && Meteo.Actif && (e.pluie > 0.05f || e.neige > 0.01f || e.poussiere > 0.05f || Grele > 0.01f) && !EffetsEau.CameraDansLEau && OeilDuJoueur.Camera != null;
        if (!oui) { if (grains != null) foreach (var c in new[] { pluiePres, pluieLoin, eclats, grele, neige, sable }) if (c.rendu.enabled) c.rendu.enabled = false; return; }
        if (grains == null) Preparer();
        float dt = Time.deltaTime, densite = Mathf.Clamp(OptionsDuJoueur.Actuelles.densiteMeteo, 30, 100) * 0.01f;
        Vector3 vent = e.VersOu * (e.vent / 3.6f);
        Voitures();
        // Lumière : celle du ciel et du brouillard ; les lampes s'ajoutent dans le shader
        Color ciel = CielMeteo.Actif && JourEtNuit.Actif ? CielMeteo.Brouillard : new Color(0.5f, 0.55f, 0.6f);
        Color eau = ciel * 1.5f + new Color(0.02f, 0.022f, 0.025f) + new Color(0.6f, 0.65f, 0.8f) * CielMeteo.Eclair;
        float p = e.pluie <= 0.05f ? 0f : Mathf.Clamp01(0.10f + 0.9f * Mathf.Pow(e.pluie / 80f, 0.6f));
        // Taille de la goutte : la bruine tombe lentement, l'averse vite et droit
        float chute = Mathf.Lerp(4.5f, 9.5f, EtatMeteo.Passage(1f, 25f, e.pluie)), longueur = Mathf.Lerp(0.010f, 0.028f, EtatMeteo.Passage(1f, 40f, e.pluie));
        Vector3 v = Vector3.down * chute + vent * 0.45f;
        Montrer(pluiePres, p * densite, v, new Vector4(0.0016f, longueur, 0f, 0f), eau, 0.58f, dt);
        Montrer(pluieLoin, p * densite, v * 1.06f, new Vector4(0.0032f, longueur * 1.5f, 0f, 0f), eau, 0.44f, dt);
        Montrer(eclats, p * densite * 0.5f, Vector3.zero, new Vector4(0.035f, 0.05f, 0f, 0f), eau, 0.5f, dt);
        Montrer(grele, Grele * densite * 0.25f, Vector3.down * 14f + vent * 0.3f, new Vector4(0.007f, 0.006f, 1f, 0f), eau * 1.7f, 0.9f, dt);
        Montrer(neige, e.neige * densite, Vector3.down * 1.05f + vent * 0.5f, new Vector4(0.010f, 0f, 1f, 0.35f), eau * 1.9f, 0.85f, dt);
        Montrer(sable, e.poussiere * densite * 0.8f, Vector3.down * 0.4f + vent * 0.8f, new Vector4(0.006f, 0.022f, 0.5f, 0.5f), ciel * 1.25f, 0.30f, dt);
    }

    private void Montrer(Couche c, float part, Vector3 v, Vector4 forme, Color teinte, float force, float dt)
    {
        c.part = part;
        bool oui = part > 0.004f;
        if (c.rendu.enabled != oui) c.rendu.enabled = oui;
        // Le décalage s'additionne : un coup de vent ne fait jamais sauter les gouttes
        c.decalage += v * dt;
        for (int i = 0; i < 3; i++) c.decalage[i] = Mathf.Repeat(c.decalage[i], c.volume[i]);
        if (!oui) return;
        teinte.a = force;
        c.bloc.SetVector(DecalageId, c.decalage); c.bloc.SetVector(VolumeId, new Vector4(c.volume.x, c.volume.y, c.volume.z, part)); c.bloc.SetVector(VitesseId, v); c.bloc.SetVector(FormeId, forme); c.bloc.SetVector(TeinteId, teinte);
        c.bloc.SetMatrixArray(VoituresId, voitures); c.bloc.SetInt(NombreId, nombreDeVoitures);
        c.rendu.SetPropertyBlock(c.bloc);
    }

    // Les quatre voitures les plus proches : il ne pleut pas dedans
    private void Voitures()
    {
        nombreDeVoitures = 0;
        Vector3 o = OeilDuJoueur.Camera.transform.position;
        foreach (var c in LectureConduite.Toutes)
        {
            if (nombreDeVoitures >= 4) break;
            if (c == null || (c.transform.position - o).sqrMagnitude > 200f || !c.TryGetComponent<BoxCollider>(out var b)) continue;
            // Un peu plus petite que la caisse : les gouttes touchent la tôle
            voitures[nombreDeVoitures++] = Matrix4x4.TRS(c.transform.TransformPoint(b.center), c.transform.rotation, b.size * 0.48f).inverse;
        }
    }
}
