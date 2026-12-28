using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// La mer, les côtes voisines et le Boukornine, tels que l'air du moment les laisse voir (docs/TERRAIN.md, parties 4, 5 et 6.12).
/// Un nuage s'accroche au sommet six heures de jeu avant la pluie : c'est lu dans le calendrier, donc toujours vrai.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent]
public class Horizon : MonoBehaviour
{
    [SerializeField] private AlentoursVille alentours; [SerializeField] private Material montagne, mer, nuage, fond, vide;
    [Tooltip("Combien de fois plus loin que la visibilité de la météo on devine une montagne.")] [SerializeField, Range(1f, 6f)] private float portee = 3.4f;
    public AlentoursVille Alentours { get => alentours; set { alentours = value; Refaire(); } }
    public void Matieres(Material montagne, Material mer, Material nuage, Material fond, Material vide) { this.vide = vide; this.montagne = montagne; this.mer = mer; this.nuage = nuage; this.fond = fond; Refaire(); }
    private static readonly int AirId = Shader.PropertyToID("_HorizonAir"), SommetId = Shader.PropertyToID("_HorizonSommet"), VentId = Shader.PropertyToID("_MerVent");
    public const float HeuresAvant = 6f;
    /// <summary>La caméra du jeu voit jusque-là : toute la ville, même du milieu du golfe (m).</summary>
    public const float Portee = 10000f;
    /// <summary>Le nuage sur la montagne, de 0 à 1.</summary>
    public static float Coiffe { get; private set; }
    /// <summary>Part de lumière qui arrive de la montagne : 0 si elle a disparu.</summary>
    public static float Nettete { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Coiffe = Nettete = 0f; Actif = null; }

    private readonly List<Mesh> aMoi = new List<Mesh>(); private Transform surface; private MeshRenderer rendNuage; private float prochain, voulue; private double lavee = -100d;

    public static Horizon Actif { get; private set; }
    private void OnEnable() { Actif = this; Refaire(); }
    private void OnDisable() { Nettoyer(); if (Actif == this) Actif = null; }
    private void Nettoyer() { for (int i = transform.childCount - 1; i >= 0; i--) { var o = transform.GetChild(i).gameObject; if (o.hideFlags == HideFlags.DontSave) Jeter(o); } foreach (var m in aMoi) Jeter(m); aMoi.Clear(); surface = null; rendNuage = null; }
    private static void Jeter(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

    private void Refaire()
    {
        Nettoyer(); if (!isActiveAndEnabled || alentours == null || montagne == null || mer == null || fond == null || nuage == null) return;
        Poser("Terres voisines", alentours.terres, montagne); Poser("Boukornine", alentours.boukornine, montagne);
        foreach (var f in alentours.fonds) { var r = Poser(f.name, f, fond); if (Application.isPlaying) r.gameObject.AddComponent<MeshCollider>().sharedMesh = f; }
        if (alentours.dehors != null && vide != null) { var r = Poser("Hors de la ville", alentours.dehors, vide); if (Application.isPlaying) r.gameObject.AddComponent<MeshCollider>().sharedMesh = alentours.dehors; }
        surface = Poser("Mer", Nappe(), mer).transform; var q = new Mesh { name = "Panneau", hideFlags = HideFlags.DontSave }; q.SetVertices(new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(1, 1), new Vector3(-1, 1) }); q.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0); q.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f); aMoi.Add(q); rendNuage = Poser("Nuage du sommet", q, nuage);
        foreach (var e in alentours.echelles) { var o = new GameObject("Échelle de quai") { hideFlags = HideFlags.DontSave }; o.transform.SetParent(transform, false); o.transform.SetPositionAndRotation(e.pied, Quaternion.LookRotation(e.versLEau)); if (Application.isPlaying) o.AddComponent<Echelle>().hauteur = e.hauteur; }
        prochain = 0f; Regler(Time.realtimeSinceStartup);
    }
    private MeshRenderer Poser(string nom, Mesh m, Material mat) { var o = new GameObject(nom) { hideFlags = HideFlags.DontSave, isStatic = false }; o.transform.SetParent(transform, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = mat == mer || mat == fond || mat == vide; r.lightProbeUsage = LightProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera; return r; }

    /// <summary>Une nappe ronde qui suit la caméra : des mailles fines près d'elle, immenses au loin.</summary>
    private Mesh Nappe()
    {
        const int tours = 40, parts = 72; var p = new List<Vector3> { Vector3.zero }; var t = new List<int>(); for (int i = 0; i < tours; i++) { float r = 4f * Mathf.Pow(60000f / 4f, i / (tours - 1f)); for (int k = 0; k < parts; k++) { float a = k * Mathf.PI * 2f / parts; p.Add(new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r)); } }
        for (int k = 0; k < parts; k++) { t.Add(0); t.Add(1 + k); t.Add(1 + (k + 1) % parts); } for (int i = 1; i < tours; i++) for (int k = 0; k < parts; k++) { int a = 1 + (i - 1) * parts + k, b = 1 + (i - 1) * parts + (k + 1) % parts, c = a + parts, d = b + parts; t.Add(a); t.Add(c); t.Add(d); t.Add(a); t.Add(d); t.Add(b); }
        var m = new Mesh { name = "Nappe", hideFlags = HideFlags.DontSave }; m.SetVertices(p); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 130000f); aMoi.Add(m); return m;
    }

    private void LateUpdate()
    {
        if (!Application.isPlaying) return; var c = OeilDuJoueur.Camera; if (c != null) { if (c.farClipPlane < Portee) c.farClipPlane = Portee; Suivre(c.transform.position); } Regler(Time.unscaledTime);
    }
    /// <summary>La nappe d'eau sous cette caméra, par pas : les rides ne glissent jamais.</summary>
    public void Suivre(Vector3 oeil) { if (surface != null) surface.position = new Vector3(Mathf.Round(oeil.x / 8f) * 8f, 0f, Mathf.Round(oeil.z / 8f) * 8f); }

    public void Regler(float temps)
    {
        if (alentours == null) return; bool jeu = Application.isPlaying; var e = jeu ? Meteo.Etat : Meteo.Neutre; double total = jeu ? HeureJeu.Total : 0d;
        if (temps >= prochain) { prochain = temps + 5f; voulue = jeu ? Avant(total) : 0f; if (e.pluie > 1f) lavee = total; }
        if (!jeu) { Coiffe = 0f; } else Coiffe = Mathf.MoveTowards(Coiffe, voulue, Time.deltaTime / 40f);
        // L'air : lavé par la pluie, trouble sous la chaleur, opaque dans le sable
        float vue = Mathf.Max(20f, e.visibilite) * portee, propre = jeu ? 1f - Mathf.Clamp01((float)(total - lavee) / 10f) : 0f; if (e.pluie < 0.2f && e.poussiere < 0.05f) vue *= 1f + 1.8f * propre; vue *= Mathf.Lerp(1f, 0.42f, Mathf.InverseLerp(32f, 40f, e.temperature)) * Mathf.Lerp(1f, 0.05f, Mathf.Clamp01(e.poussiere * 2f));
        Color air = jeu && CielMeteo.Instance != null ? CielMeteo.Brouillard : new Color(0.50f, 0.64f, 0.80f); float perte = 3.912f / vue; Nettete = Mathf.Exp(-perte * new Vector2(alentours.sommet.x, alentours.sommet.z).magnitude); Shader.SetGlobalVector(AirId, new Vector4(air.r, air.g, air.b, perte));
        Shader.SetGlobalVector(SommetId, new Vector4(alentours.sommet.x, alentours.sommet.z, alentours.sommet.y, Coiffe)); if (rendNuage != null) rendNuage.enabled = Coiffe > 0.01f;
        float a = e.direction * Mathf.Deg2Rad; Shader.SetGlobalVector(VentId, new Vector4(-Mathf.Sin(a), -Mathf.Cos(a), Mathf.Clamp01(e.vent / 60f), Mathf.Clamp01(e.pluie / 25f)));
    }
    /// <summary>1 s'il pleut dans les six prochaines heures de jeu, ou en ce moment.</summary>
    public static float Avant(double total) { for (float h = 0f; h <= HeuresAvant; h += 0.25f) if (Meteo.A(total + h).pluie > 0.1f) return 1f; return 0f; }
}
