using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Une pièce, dans une boîte (docs/LUMIERE.md, parties 4, 8 et 13) : l'ambiance y descend à 15 %, l'image s'éclaircit un peu, et ses lampes n'éclairent qu'elle. Porte ouverte, la lampe la plus proche éclaire aussi la rue.
/// Ce qui se trouve dans la boîte au départ appartient à la pièce ; les gens et les voitures changent de groupe en passant l'ouverture, sur 1,5 m.
/// </summary>
[DisallowMultipleComponent]
public class ZoneInterieure : MonoBehaviour
{
    public const float Ambiance = 0.15f, Passage = 1.5f;
    private const float Portee = 60f;
    [Tooltip("Taille de la boîte autour de cet objet : l'intérieur seul, avec son doublage, sans les murs de façade.")] public Vector3 taille = new Vector3(5f, 3.2f, 5f);
    [Tooltip("Le milieu de chaque ouverture vers la rue, au bord de la boîte : porte, volet, baie.")] public Transform[] ouvertures = new Transform[0];
    [Tooltip("Les portes de la rue. Fermées, rien ne passe.")] public Porte[] portes = new Porte[0];
    [Tooltip("1 : pièce sombre, l'œil s'y habitue. 0 : déjà bien éclairée.")] [Range(0f, 1f)] public float sombre = 1f;

    public static readonly List<ZoneInterieure> Toutes = new List<ZoneInterieure>();
    /// <summary>À quel point l'œil du joueur est dans une pièce sombre, de 0 à 1.</summary>
    public static float Sombre { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Toutes.Clear(); Sombre = 0f; image = -1; }

    /// <summary>À quel point ce point est dans une pièce, de 0 (la rue) à 1.</summary>
    public static float De(Vector3 p) { float m = 0f; foreach (var z in Toutes) m = Mathf.Max(m, z.Poids(p)); return m; }
    /// <summary>La pièce où se trouve ce point.</summary>
    public static ZoneInterieure Chez(Vector3 p) { foreach (var z in Toutes) if (z.Dedans(p)) return z; return null; }

    public bool Dedans(Vector3 p) { Vector3 l = Quaternion.Inverse(transform.rotation) * (p - transform.position), d = taille * 0.5f; return Mathf.Abs(l.x) <= d.x && Mathf.Abs(l.y) <= d.y && Mathf.Abs(l.z) <= d.z; }

    public float Poids(Vector3 p)
    {
        float loin = float.MaxValue;
        foreach (var o in ouvertures) if (o != null) { Vector3 e = p - o.position; e.y = 0f; loin = Mathf.Min(loin, e.sqrMagnitude); }
        bool dedans = Dedans(p);
        if (loin == float.MaxValue) return dedans ? 1f : 0f;
        loin = Mathf.Sqrt(loin) / Passage;
        return dedans ? Mathf.Clamp01(0.5f + loin) : Mathf.Clamp01(0.5f - loin);
    }

    /// <summary>Une porte de la rue est ouverte, ou il n'y a pas de porte du tout.</summary>
    public bool Ouverte { get { if (portes.Length == 0) return ouvertures.Length > 0; foreach (var p in portes) if (p != null && Mathf.Abs(p.Angle) > 8f) return true; return false; } }
    public IReadOnlyList<Light> Lampes => lampes;

    private readonly List<Light> lampes = new List<Light>();
    private readonly List<Renderer> murs = new List<Renderer>();
    private sealed class Mobile { public Transform racine; public Renderer[] rendus; public LightProbeUsage[] sondes; public uint groupe; public float poids; public bool vu; }
    private readonly Dictionary<Transform, Mobile> mobiles = new Dictionary<Transform, Mobile>();
    private readonly List<Transform> partis = new List<Transform>();
    private readonly SphericalHarmonicsL2[] une = new SphericalHarmonicsL2[1];
    private MaterialPropertyBlock bloc;
    private Color derniere = new Color(-1f, 0f, 0f);
    private float prochain;
    private Light passe;
    private LightShadows ombresAvant;
    private readonly List<LumiereDeNuit.Lampe> villes = new List<LumiereDeNuit.Lampe>();
    private LumiereDeNuit.Lampe passeVille;
    private static readonly Collider[] touches = new Collider[64];
    private static int image = -1;

    private void Awake() { bloc = new MaterialPropertyBlock(); }
    private void OnEnable() => Toutes.Add(this);
    private void OnDisable() { Toutes.Remove(this); foreach (var m in mobiles.Values) Rendre(m); mobiles.Clear(); if (Toutes.Count == 0) Sombre = 0f; }

    private void Start()
    {
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            if (Dedans(r.bounds.center) && r.GetComponentInParent<Rigidbody>() == null && r.GetComponentInParent<CharacterController>() == null) { murs.Add(r); GroupesLumiere.Mettre(r, GroupesLumiere.Interieur); }
        foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include))
            if (l.type != LightType.Directional && Dedans(l.transform.position)) { lampes.Add(l); GroupesLumiere.Mettre(l, GroupesLumiere.Interieur); }
        foreach (var l in LampeVille.Toutes) if (Dedans(l.transform.position)) { villes.Add(l.Lampe); (l.Lampe.zone, l.Lampe.groupe) = (this, GroupesLumiere.Interieur); }
        // Son reflet à elle : sans lui, un objet brillant y montrerait le ciel
        if (GetComponentInChildren<SondeFixe>() == null) { var s = new GameObject("Reflet de la pièce").AddComponent<SondeFixe>(); s.transform.SetParent(transform, false); (s.taille, s.piece) = (taille, true); }
    }

    private void LateUpdate()
    {
        var cam = OeilDuJoueur.Camera;
        if (cam == null) return;
        if (image != Time.frameCount)
        {
            // Une fois par image, pour toutes les pièces
            image = Time.frameCount; float s = 0f; Vector3 o = cam.transform.position;
            foreach (var z in Toutes) s = Mathf.Max(s, z.Poids(o) * z.sombre);
            Sombre = Mathf.SmoothStep(0f, 1f, s);
        }
        if (Time.time < prochain) return;
        bool pres = (cam.transform.position - transform.position).sqrMagnitude < Portee * Portee;
        prochain = Time.time + (pres ? 0.1f : 0.5f);
        Assombrir();
        if (pres) { Suivre(); Ouvrir(); }
    }

    // ------------------------------------------------------------------
    // L'ambiance, objet par objet : la pièce reste sombre même vue depuis la rue
    // ------------------------------------------------------------------

    /// <summary>L'ambiance de la rue, en lumière réelle, vers le haut et vers le bas.</summary>
    private static void Ambiante(float part, ref SphericalHarmonicsL2 s)
    {
        Color c = RenderSettings.ambientSkyColor.linear, h = RenderSettings.ambientEquatorColor.linear, b = RenderSettings.ambientGroundColor.linear;
        s.Clear();
        s.AddAmbientLight((c + h * 2f + b) * (0.25f * part));
        // Un peu plus clair vers le haut qu'en bas, comme dehors
        for (int k = 0; k < 3; k++) s[k, 1] = (c[k] - b[k]) * 0.25f * part;
    }

    private void Assombrir()
    {
        Color c = RenderSettings.ambientSkyColor + RenderSettings.ambientEquatorColor + RenderSettings.ambientGroundColor;
        if (Mathf.Abs(c.r - derniere.r) + Mathf.Abs(c.g - derniere.g) + Mathf.Abs(c.b - derniere.b) < 0.01f) return;
        derniere = c;
        Ambiante(Ambiance, ref une[0]);
        foreach (var r in murs) if (r != null) { r.lightProbeUsage = LightProbeUsage.CustomProvided; Poser(r); }
        foreach (var m in mobiles.Values) m.poids = -1f;
    }
    private void Poser(Renderer r) { r.GetPropertyBlock(bloc); bloc.CopySHCoefficientArraysFrom(une); r.SetPropertyBlock(bloc); }

    // ------------------------------------------------------------------
    // Ceux qui entrent et qui sortent
    // ------------------------------------------------------------------

    private void Suivre()
    {
        foreach (var m in mobiles.Values) m.vu = false;
        int n = Physics.OverlapBoxNonAlloc(transform.position, taille * 0.5f + Vector3.one * (Passage * 0.5f), touches, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var racine = Racine(touches[i]);
            if (racine == null) continue;
            if (!mobiles.TryGetValue(racine, out var m))
            {
                m = new Mobile { racine = racine, rendus = racine.GetComponentsInChildren<Renderer>(), poids = -1f };
                m.sondes = System.Array.ConvertAll(m.rendus, r => r.lightProbeUsage);
                mobiles.Add(racine, m);
            }
            if (m.vu) continue;
            m.vu = true;
            float p = Poids(racine.position + Vector3.up);
            if (Mathf.Abs(p - m.poids) < 0.02f) continue;
            m.poids = p;
            uint g = p >= 0.99f ? GroupesLumiere.Interieur : p <= 0.01f ? GroupesLumiere.Exterieur : GroupesLumiere.Tous;
            Ambiante(Mathf.Lerp(1f, Ambiance, p), ref une[0]);
            for (int k = 0; k < m.rendus.Length; k++)
            {
                var r = m.rendus[k];
                if (r == null) continue;
                GroupesLumiere.Mettre(r, g);
                if (p <= 0.01f) r.lightProbeUsage = m.sondes[k]; else { r.lightProbeUsage = LightProbeUsage.CustomProvided; Poser(r); }
            }
            m.groupe = g;
        }
        foreach (var m in mobiles) if (!m.Value.vu) { Rendre(m.Value); partis.Add(m.Key); }
        foreach (var t in partis) mobiles.Remove(t);
        partis.Clear();
    }

    private static Transform Racine(Collider c)
    {
        var corps = c.attachedRigidbody;
        if (corps == null) return c is CharacterController ? c.transform : null;
        var qui = corps.GetComponentInParent<CharacterController>();
        return qui != null ? qui.transform : corps.transform;
    }

    private static void Rendre(Mobile m)
    {
        for (int k = 0; k < m.rendus.Length; k++) if (m.rendus[k] != null) { GroupesLumiere.Mettre(m.rendus[k], GroupesLumiere.Exterieur); m.rendus[k].lightProbeUsage = m.sondes[k]; }
    }

    // ------------------------------------------------------------------
    // Porte ouverte : la lampe la plus proche éclaire aussi la rue, avec une ombre pour ne pas traverser le mur
    // ------------------------------------------------------------------

    private void Ouvrir()
    {
        Light l = null; LumiereDeNuit.Lampe w = null; float mieux = float.MaxValue;
        if (Ouverte) foreach (var x in villes) foreach (var o in ouvertures) if (o != null && x.allumee) { float d = (x.place - o.position).sqrMagnitude; if (d < mieux) (mieux, w) = (d, x); }
        if (w != passeVille)
        {
            if (passeVille != null) { (passeVille.groupe, passeVille.ombreVoulue) = (GroupesLumiere.Interieur, false); GestionnaireLampes.Regrouper(passeVille); }
            passeVille = w;
            if (w != null) { (w.groupe, w.ombreVoulue) = (GroupesLumiere.Tous, true); GestionnaireLampes.Regrouper(w); }
        }
        if (w == null && Ouverte) foreach (var x in lampes) foreach (var o in ouvertures) if (x != null && o != null && x.isActiveAndEnabled) { float d = (x.transform.position - o.position).sqrMagnitude; if (d < mieux) (mieux, l) = (d, x); }
        if (l == passe) return;
        if (passe != null) { GroupesLumiere.Mettre(passe, GroupesLumiere.Interieur); passe.shadows = ombresAvant; }
        passe = l;
        if (l == null) return;
        ombresAvant = l.shadows; GroupesLumiere.Mettre(l, GroupesLumiere.Tous); l.shadows = LightShadows.Soft;
    }

    private void OnDrawGizmosSelected() { Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one); Gizmos.color = new Color(1f, 0.8f, 0.3f); Gizmos.DrawWireCube(Vector3.zero, taille); }
}
