using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// La seule carte des nuages, 16 km de côté, qui glisse avec le vent (docs/CIEL.md, partie 4). Le ciel, l'ombre dans la rue et la part cachée du soleil la lisent tous : quand un nuage passe, tout change au même instant.
/// </summary>
public static class CarteNuages
{
    public const double Cote = 16000.0;
    /// <summary>Fois la vitesse du vent au sol.</summary>
    public const float Allure = 1.5f;
    public const float CoteDeLOmbre = 1600f;
    [Serializable] private class Donnees { public double x, z; }
    private static Donnees d = new Donnees();
    /// <summary>Chemin fait par la carte, en mètres. Sauvegardé.</summary>
    public static double X => d.x; public static double Z => d.z;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); Passe = 1f; carte = forme = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("nuages", new Donnees { x = Reste(d.x), z = Reste(d.z) });
        EtatTelephone.Charge += () => { d = EtatTelephone.Actuel.Lire<Donnees>("nuages"); Charge?.Invoke(); };
        d = EtatTelephone.Actuel.Lire<Donnees>("nuages");
    }
    internal static event Action Charge;
    private static double Reste(double v) => (v % Cote + Cote) % Cote;

    // ------------------------------------------------------------------
    // Le temps qu'il fait, tel que la carte le voit
    // ------------------------------------------------------------------

    private static Vector4 a, b, a2, b2, front, enclume;
    /// <summary>Où en est l'arrivée des nouveaux nuages, de 0 à 1.</summary>
    public static float Arrivee { get; private set; }
    public static bool Vide => a.z <= 0f && b.z <= 0f && a2.y <= 0f && b2.y <= 0f && enclume.w <= 0f;
    public static float Dessous => Mathf.Min(a.x, b.x);
    private static float Plafond => Mathf.Max(a2.y > 0f || b2.y > 0f || enclume.w > 0f ? 9900f : 0f, Mathf.Max(a.x + a.y, b.x + b.y));

    /// <summary>grossir : les nuages de beau temps montent avant un orage. orage : place (x, z), rayon, force de celui qui approche.</summary>
    internal static void Regler(in EtatMeteo e, float grossir, Vector4 orage)
    {
        (a, a2) = Lire(e.de, grossir); (b, b2) = Lire(e.vers, grossir); enclume = orage;
        // Quand ça se gâte, le ciel change en premier ; quand ça se lève, il s'ouvre en dernier
        bool pire = FicheMeteo.De(e.vers).pluie + b.z * 10f >= FicheMeteo.De(e.de).pluie + a.z * 10f;
        Arrivee = e.de == e.vers ? 1f : pire ? Mathf.Clamp01(e.passage / 0.6f) : Mathf.Clamp01((e.passage - 0.35f) / 0.65f);
        Vector3 v = e.VersOu; front = new Vector4(v.x, v.z, Mathf.Lerp(-17000f, 17000f, Arrivee), 4000f);
        if (e.de == e.vers) front.z = 1e6f;
    }
    private static (Vector4, Vector4) Lire(Ciel c, float grossir)
    {
        var f = FicheCiel.De(c); float part = f.Part(FicheMeteo.De(c).nuages), g = f.relief > 0.8f ? grossir : 0f;
        return (new Vector4(f.dessous, f.epaisseur * (1f + 2.6f * g), part > 0f ? Mathf.Min(1f, part + 0.10f * g) : 0f, f.densite), new Vector4(f.relief, f.tours, f.dechire, 0f));
    }

    /// <summary>Le vent pousse la carte, en secondes réelles.</summary>
    internal static void Avancer(in EtatMeteo e, float dt, float fois) { Vector3 v = e.VersOu * (Mathf.Max(3f, e.vent) / 3.6f * Allure * dt * fois); d.x += v.x; d.z += v.z; }

    private static readonly int CarteId = Shader.PropertyToID("_CarteNuages"), FormeId = Shader.PropertyToID("_FormeNuages"), AId = Shader.PropertyToID("_NuagesA"), BId = Shader.PropertyToID("_NuagesB"), A2Id = Shader.PropertyToID("_NuagesA2"), B2Id = Shader.PropertyToID("_NuagesB2"), FrontId = Shader.PropertyToID("_NuagesFront"), GlisseId = Shader.PropertyToID("_NuagesGlisse"), EnclumeId = Shader.PropertyToID("_Enclume");
    /// <summary>Pose sur cette matière la carte de cet instant, vue d'ici.</summary>
    internal static void Poser(Material m, Vector3 ici)
    {
        m.SetTexture(CarteId, carte); m.SetTexture(FormeId, forme); m.SetVector(AId, a); m.SetVector(BId, b); m.SetVector(A2Id, a2); m.SetVector(B2Id, b2); m.SetVector(FrontId, front); m.SetVector(EnclumeId, enclume);
        m.SetVector(GlisseId, new Vector4((float)Reste(d.x), (float)Reste(d.z), ici.x, ici.z));
    }
    internal static Vector2 SocleEtPlafond => new Vector2(Dessous, Mathf.Max(Dessous + 200f, Plafond));

    // ------------------------------------------------------------------
    // Les bruits, calculés une fois au lancement
    // ------------------------------------------------------------------

    private static RenderTexture carte, forme;
    internal static void Calculer(Material m, CommandBuffer o)
    {
        if (carte != null && carte.IsCreated() && forme.IsCreated()) return;
        if (carte == null)
        {
            carte = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "Carte des nuages", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            forme = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "Forme des nuages", dimension = TextureDimension.Tex3D, volumeDepth = 64, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        }
        carte.Create(); forme.Create();
        o.Clear();
        for (int i = 0; i < 64; i++) { o.SetGlobalFloat("_Tranche", (i + 0.5f) / 64f); o.SetRenderTarget(forme, 0, CubemapFace.Unknown, i); o.DrawProcedural(Matrix4x4.identity, m, 0, MeshTopology.Triangles, 3); }
        o.SetRenderTarget(carte); o.DrawProcedural(Matrix4x4.identity, m, 1, MeshTopology.Triangles, 3);
        Graphics.ExecuteCommandBuffer(o); Shader.SetGlobalTexture(CarteId, carte); // le voile haut s'en sert pour se plisser
    }
    internal static void Jeter() { foreach (var r in new[] { carte, forme, ombre, point }) if (r != null) { r.Release(); UnityEngine.Object.Destroy(r); } carte = forme = ombre = point = null; }

    // ------------------------------------------------------------------
    // L'ombre dans la rue, et ce que le joueur reçoit
    // ------------------------------------------------------------------

    private static RenderTexture ombre, point;
    private static double faiteX, faiteZ; private static Vector3 centre; private static float prochaine;
    /// <summary>Part de la lumière de l'astre qui arrive jusqu'au joueur à travers les nuages, de 0 à 1.</summary>
    public static float Passe { get; private set; } = 1f;
    private static bool attend;
    private static readonly int RepereId = Shader.PropertyToID("_OmbreRepere"), OmbreId = Shader.PropertyToID("_OmbreForme"), JoueurId = Shader.PropertyToID("_AuJoueur"), VersId = Shader.PropertyToID("_AuSoleil");

    /// <summary>force : 0 sans ombre de nuage.</summary>
    internal static void Ombrer(Light soleil, Material m, CommandBuffer o, Vector3 ici, float force, bool toutDeSuite)
    {
        if (force < 0.02f || Vide) { if (soleil.cookie != null) soleil.cookie = null; Passe = 1f; prochaine = 0f; return; }
        if (ombre == null)
        {
            ombre = new RenderTexture(512, 512, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear) { name = "Ombre des nuages", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            point = new RenderTexture(1, 1, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear) { name = "Soleil sur le joueur", hideFlags = HideFlags.HideAndDontSave };
        }
        var plus = soleil.GetUniversalAdditionalLightData();
        if (toutDeSuite || Time.unscaledTime >= prochaine || !ombre.IsCreated())
        {
            prochaine = Time.unscaledTime + 0.25f; (faiteX, faiteZ, centre) = (d.x, d.z, ici); Poser(m, ici);
            var t = soleil.transform; Vector3 v = -t.forward;
            m.SetMatrix(RepereId, Matrix4x4.TRS(ici, t.rotation, Vector3.one)); m.SetVector(OmbreId, new Vector4(CoteDeLOmbre, force, 512f, 0f)); m.SetVector(JoueurId, ici); m.SetVector(VersId, v);
            o.Clear(); o.SetRenderTarget(ombre); o.DrawProcedural(Matrix4x4.identity, m, 3, MeshTopology.Triangles, 3); o.SetRenderTarget(point); o.DrawProcedural(Matrix4x4.identity, m, 4, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(o);
            if (toutDeSuite) { var q = AsyncGPUReadback.Request(point, 0, TextureFormat.RFloat); q.WaitForCompletion(); if (!q.hasError) Passe = Mathf.Lerp(1f, q.GetData<float>()[0], force); }
            else if (!attend) { attend = true; AsyncGPUReadback.Request(point, 0, TextureFormat.RFloat, q => { attend = false; if (!q.hasError) Passe = Mathf.Lerp(1f, q.GetData<float>()[0], force); }); }
        }
        if (soleil.cookie != ombre) soleil.cookie = ombre;
        plus.lightCookieSize = new Vector2(CoteDeLOmbre, CoteDeLOmbre);
        // Entre deux calculs, l'ombre avance avec la carte
        Vector3 c = soleil.transform.InverseTransformPoint(centre + new Vector3((float)(d.x - faiteX), 0f, (float)(d.z - faiteZ)));
        plus.lightCookieOffset = new Vector2(c.x, c.y);
    }
}
