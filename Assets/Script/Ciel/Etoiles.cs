using UnityEngine;

/// <summary>
/// Le soleil, la lune, et 5 000 vraies étoiles (docs/CIEL.md, partie 3). La ville les efface ; une coupure de courant les rend une à une, puis la Voie lactée. Dessinés à part du ciel, jamais dans une sonde.
/// </summary>
[AddComponentMenu("")] // créé avec CielMeteo
public class Etoiles : MonoBehaviour
{
    /// <summary>Celles qu'on voit d'ici en ce moment, sans compter les nuages.</summary>
    public static float Visibles { get; private set; }
    /// <summary>De 0 à 1.</summary>
    public static float VoieLactee { get; private set; }
    /// <summary>La couche des choses du ciel : les sondes de reflet ne la voient pas.</summary>
    public const int Couche = 1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Visibles = VoieLactee = 0f;

    private Material points, disque, face; private MeshRenderer etoiles, soleil, lune; private MaterialPropertyBlock bloc;
    private float lieu = 50f, noirDepuis = -1f, prochaine; private bool neuf = true;
    private static readonly int TourId = Shader.PropertyToID("_EtoilesTour"), ForceId = Shader.PropertyToID("_EtoilesForce"), SensId = Shader.PropertyToID("_AstreSens"), CouleurId = Shader.PropertyToID("_AstreCouleur"), FormeId = Shader.PropertyToID("_AstreForme"), EclaireId = Shader.PropertyToID("_AstreEclaire"), E0 = Shader.PropertyToID("_CielEtoiles0"), E1 = Shader.PropertyToID("_CielEtoiles1"), E2 = Shader.PropertyToID("_CielEtoiles2");

    private void Awake()
    {
        bloc = new MaterialPropertyBlock();
        points = new Material(Resources.Load<Shader>("Meteo/Etoiles")) { hideFlags = HideFlags.HideAndDontSave }; disque = new Material(Resources.Load<Shader>("Meteo/Astre")) { hideFlags = HideFlags.HideAndDontSave }; face = new Material(Resources.Load<Shader>("Meteo/Lune")) { hideFlags = HideFlags.HideAndDontSave };
        face.SetTexture("_LuneImage", Resources.Load<Texture2D>("Meteo/Ciel/Lune"));
        etoiles = Poser("Étoiles", Catalogue(), points); var carre = Carre(); soleil = Poser("Disque du soleil", carre, disque); lune = Poser("Lune", carre, face);
    }
    private void OnDestroy() { if (soleil != null) Destroy(soleil.GetComponent<MeshFilter>().sharedMesh); if (etoiles != null) Destroy(etoiles.GetComponent<MeshFilter>().sharedMesh); Destroy(points); Destroy(disque); Destroy(face); }

    internal static MeshRenderer Rendu(string nom, Transform parent, Mesh m, Material mat)
    {
        var o = new GameObject(nom) { layer = Couche }; o.transform.SetParent(parent, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>();
        (r.sharedMaterial, r.shadowCastingMode, r.receiveShadows, r.lightProbeUsage, r.reflectionProbeUsage, r.motionVectorGenerationMode) = (mat, UnityEngine.Rendering.ShadowCastingMode.Off, false, UnityEngine.Rendering.LightProbeUsage.Off, UnityEngine.Rendering.ReflectionProbeUsage.Off, MotionVectorGenerationMode.Camera);
        return r;
    }
    private MeshRenderer Poser(string nom, Mesh m, Material mat) => Rendu(nom, transform, m, mat);
    private static Mesh Carre() => new Mesh { name = "Carré", hideFlags = HideFlags.HideAndDontSave, vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 1f), new Vector3(1f, 1f), new Vector3(1f, -1f) }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, bounds = new Bounds(Vector3.zero, Vector3.one * 40000f) };

    /// <summary>Le catalogue Yale, des plus brillantes aux plus faibles : ascension, déclinaison, magnitude, couleur. La première case est Vénus, posée à chaque image.</summary>
    private static Mesh Catalogue()
    {
        var octets = Resources.Load<TextAsset>("Meteo/Ciel/Etoiles").bytes; int n = octets.Length / 16; var v = new float[n * 4]; System.Buffer.BlockCopy(octets, 0, v, 0, n * 16);
        var p = new Vector3[n * 4]; var c = new Vector4[n * 4]; var q = new Vector4[n * 4]; var t = new int[n * 6]; var hasard = new System.Random(5);
        for (int i = 0; i < n; i++)
        {
            float a = v[i * 4] * Mathf.Deg2Rad, d = v[i * 4 + 1] * Mathf.Deg2Rad, bv = Mathf.Clamp(v[i * 4 + 3], -0.4f, 2f), k = 4600f * (1f / (0.92f * bv + 1.7f) + 1f / (0.92f * bv + 0.62f)), h = (float)hasard.NextDouble();
            var e = new Vector3(Mathf.Cos(d) * Mathf.Cos(a), Mathf.Cos(d) * Mathf.Sin(a), Mathf.Sin(d)); Color co = Mathf.CorrelatedColorTemperatureToRGB(Mathf.Clamp(k, 2500f, 20000f)); co = Color.Lerp(Color.white, co / Mathf.Max(0.01f, Atmosphere.Clair(co)), 0.75f);
            for (int j = 0; j < 4; j++) { int x = i * 4 + j; p[x] = e; c[x] = new Vector4(co.r, co.g, co.b, v[i * 4 + 2]); q[x] = new Vector4(j is 0 or 1 ? -1f : 1f, j is 1 or 2 ? 1f : -1f, i, h) ; }
            int s = i * 6, b = i * 4; (t[s], t[s + 1], t[s + 2], t[s + 3], t[s + 4], t[s + 5]) = (b, b + 1, b + 2, b, b + 2, b + 3);
        }
        var m = new Mesh { name = "Étoiles", hideFlags = HideFlags.HideAndDontSave }; m.SetVertices(p); m.SetUVs(0, q); m.SetUVs(1, c); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 40000f); return m;
    }

    internal void Montrer(bool oui) { if (gameObject.activeSelf != oui) gameObject.SetActive(oui); if (!oui) { Visibles = VoieLactee = 0f; Shader.SetGlobalVector(E0, Vector4.zero); neuf = true; } }

    internal struct Donnees { public Vector3 oeil; public float soleil, nuit, tremble, sable, brume, clair; public Color auSoleil, aLaLune; public double jour; }
    /// <summary>Du ciel des étoiles à celui de la scène : l'axe passe par l'étoile Polaire.</summary>
    public static Matrix4x4 Tour(double heure, double jour, float nord)
    {
        float t = (float)(Astres.AngleDuCiel(heure, jour) % 360d) * Mathf.Deg2Rad, l = (float)Astres.Latitude * Mathf.Deg2Rad, n = nord * Mathf.Deg2Rad, ct = Mathf.Cos(t), st = Mathf.Sin(t), cl = Mathf.Cos(l), sl = Mathf.Sin(l);
        Vector3 est = new Vector3(-st, ct, 0f), nor = new Vector3(-sl * ct, -sl * st, cl), haut = new Vector3(cl * ct, cl * st, sl), x = est * Mathf.Cos(n) + nor * Mathf.Sin(n), z = -est * Mathf.Sin(n) + nor * Mathf.Cos(n);
        var m = Matrix4x4.identity; m.SetRow(0, x); m.SetRow(1, haut); m.SetRow(2, z); return m;
    }

    internal void Suivre(in Donnees d, JourEtNuit jour)
    {
        transform.position = d.oeil; float dt = neuf ? 100f : Time.deltaTime;
        // Le lieu : combien de lampes autour, et le courant du quartier
        if (neuf || Time.unscaledTime >= prochaine) { prochaine = Time.unscaledTime + 1f; compte = Lampes(d.oeil); }
        bool noir = ReseauElectrique.Coupe(d.oeil) || Panne; noirDepuis = noir ? (neuf ? 60f : Mathf.Max(0f, noirDepuis) + Time.deltaTime) : -1f;
        float voulu = compte >= 3 ? 50f : compte >= 1 ? 300f : 1500f, nuit = noirDepuis < 30f ? 0f : EtatMeteo.Passage(30f, 50f, noirDepuis); lieu = Mathf.Lerp(lieu, voulu, 1f - Mathf.Exp(-dt / 4f)); neuf = false;
        float pleine = Lune.PartEclairee * Mathf.Clamp01(jour.HauteurLune / 15f), n = Mathf.Lerp(lieu, 5000f, nuit) * (1f - 0.67f * pleine), sombre = EtatMeteo.Passage(-4f, -11f, d.soleil);
        Visibles = CouchesCiel.Etoiles ? n * sombre : 0f;
        VoieLactee = CouchesCiel.Etoiles ? sombre * (1f - 0.9f * pleine) * Mathf.Max(nuit, 0.18f * EtatMeteo.Passage(900f, 1500f, lieu)) : 0f;
        var t = Tour(HeureJeu.Heure, d.jour, jour.Nord);
        etoiles.enabled = Visibles > 1f;
        if (etoiles.enabled) { points.SetMatrix(TourId, t); points.SetVector(ForceId, new Vector4(Visibles, Mathf.Lerp(0.34f, 0.60f, nuit), d.tremble, Time.time % 1000f)); }
        Vector4 X = t.transpose.GetRow(0), Y = t.transpose.GetRow(1), Z = t.transpose.GetRow(2); X.w = VoieLactee * 0.20f; Shader.SetGlobalVector(E0, X); Shader.SetGlobalVector(E1, Y); Shader.SetGlobalVector(E2, Z);

        // Le disque : 0,53°, aplati au ras de l'horizon. Le halo grandit avec la poussière
        soleil.enabled = CouchesCiel.Soleil && d.soleil > -1f;
        if (soleil.enabled)
        {
            float a = FicheAerosols; Color c = d.auSoleil; float fort = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); c /= Mathf.Max(0.001f, fort); c.a = Mathf.Lerp(6f, 45f, Mathf.Sqrt(fort));
            Vector3 v = jour.VersLeSoleil; bloc.Clear(); bloc.SetVector(SensId, new Vector4(v.x, v.y, v.z, 0.55f * d.sable * Mathf.Clamp01((d.soleil + 1f) / 6f))); bloc.SetVector(CouleurId, new Vector4(c.r, c.g, c.b, c.a));
            bloc.SetVector(FormeId, new Vector4(0.265f * Mathf.Deg2Rad, Mathf.Lerp(0.84f, 1f, EtatMeteo.Passage(0f, 6f, d.soleil)), 34f + 6f * Mathf.Min(a, 6f), Mathf.Clamp(a, 0.5f, 6f))); soleil.SetPropertyBlock(bloc);
        }
        lune.enabled = CouchesCiel.Lune && jour.HauteurLune > -1f && Lune.PartEclairee > 0.004f;
        if (!lune.enabled) return;
        {
            Vector3 z = jour.VersLaLune, x = Vector3.Cross(Vector3.up, z).normalized, y = Vector3.Cross(z, x), s = jour.VersLeSoleil; Color c = d.aLaLune; float fort = Mathf.Max(0.001f, Mathf.Max(c.r, c.g)); c /= fort;
            bloc.Clear(); bloc.SetVector(SensId, new Vector4(z.x, z.y, z.z, 0f)); bloc.SetVector(CouleurId, new Vector4(c.r, c.g, c.b, (1f - d.clair) * Lune.PartEclairee * Mathf.Sqrt(fort)));
            bloc.SetVector(FormeId, new Vector4(0.265f * Mathf.Deg2Rad, 1f, 16f, sombre)); bloc.SetVector(EclaireId, new Vector4(Vector3.Dot(s, x), Vector3.Dot(s, y), Vector3.Dot(s, z), Mathf.Lerp(2.2f, 0.28f, d.clair) * Mathf.Sqrt(fort))); lune.SetPropertyBlock(bloc);
        }
    }
    /// <summary>Panneau : tout se passe comme si le quartier n'avait plus de courant.</summary>
    public static bool Panne { get; set; }
    internal static float FicheAerosols = 1f;
    private int compte;
    private static int Lampes(Vector3 o)
    {
        int n = 0; foreach (var x in LumiereDeNuit.Allumees) if (x.dehors && !x.Perdue && x.allumee && (x.Place - o).sqrMagnitude < 70f * 70f && ++n >= 3) return n;
        foreach (var l in LampeVille.Toutes) if (l != null && l.fiche != null && l.fiche.publique && l.Allumee && (l.transform.position - o).sqrMagnitude < 70f * 70f && ++n >= 3) return n;
        return n;
    }

    /// <summary>L'étoile du berger, à l'ouest pendant 1 h 30 après le coucher, un cycle de lune sur deux. Direction dans la scène, et éclat.</summary>
    public static (Vector3 sens, float force) Venus(float hauteurSoleil, double jour, float nord)
    {
        if (!Lune.Venus || hauteurSoleil > 0f || HeureJeu.Heure < 12f) return (Vector3.up, 0f);
        // Quarante degrés derrière le soleil, sur le même chemin
        double a = Astres.Ascension(jour) + 34d; var (h, az) = Astres.Placer(a, 23.44 * System.Math.Sin(a * System.Math.PI / 180d), Astres.AngleDuCiel(HeureJeu.Heure, jour));
        float y = (float)az + nord, f = EtatMeteo.Passage(-1.5f, -6f, hauteurSoleil) * EtatMeteo.Passage(1.7f, 1.4f, HeureJeu.Heure - JourEtNuit.LeverEtCoucher(HeureJeu.Jour).coucher);
        return h > 0.5 ? (Quaternion.Euler(-(float)h, y, 0f) * Vector3.forward, f) : (Vector3.up, 0f);
    }
}
