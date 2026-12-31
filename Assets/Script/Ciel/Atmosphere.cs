using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// L'air de Tunis (docs/CIEL.md, partie 2) : trois petites tables calculées par la carte graphique, méthode de Sébastien Hillaire. Les couleurs viennent toutes du calcul ; seule la clarté générale suit une courbe,
/// comme le fait l'œil. La table du ciel est relue pour donner l'ambiance et le brouillard : la rue et le ciel ne peuvent pas se contredire.
/// </summary>
public sealed class Atmosphere : IDisposable
{
    private const int L = 192, H = 108;
    private static readonly int PoussiereId = Shader.PropertyToID("_AirPoussiere"), NoirId = Shader.PropertyToID("_AirNoir"), SoleilId = Shader.PropertyToID("_AirSoleil"), TraverseId = Shader.PropertyToID("_AirTraverse"), RebondsId = Shader.PropertyToID("_AirRebonds"), CielId = Shader.PropertyToID("_AirCiel"), AvantId = Shader.PropertyToID("_AirCielAvant"), GainId = Shader.PropertyToID("_AirGain");
    // Ce que la poussière renvoie et absorbe quand aerosols vaut 1, par kilomètre
    private const float Renvoie = 0.024f, Absorbe = 0.0024f;

    private readonly Material matiere;
    private readonly CommandBuffer ordres = new CommandBuffer { name = "Air" };
    private readonly RenderTexture traverse, rebonds;
    private struct Table { public RenderTexture image; public Color[] lu; public float gain, hauteur; public bool prete; }
    private Table avant, apres, suivante;
    private bool attend; private float fondu = 1f, derniere = -9f, aerosols = -1f, ocre = -1f; private int demande; private float vue = -99f;

    /// <summary>Monte à chaque nouvelle table : une matière qui change se remarque.</summary>
    public int Version { get; private set; }
    /// <summary>Moyenne du ciel entier, prête à montrer.</summary>
    public Color Moyenne { get; private set; }
    /// <summary>Le haut du ciel, l'horizon : moyennes sur huit directions, sans le disque du soleil.</summary>
    public Color Haut { get; private set; } public Color Bas { get; private set; }
    public bool Prete => apres.prete;
    public float Gain => Mathf.Lerp(avant.gain, apres.gain, fondu);

    public Atmosphere()
    {
        matiere = new Material(Resources.Load<Shader>("Meteo/TablesAir")) { hideFlags = HideFlags.HideAndDontSave };
        traverse = Image(256, 64, "Ce qui traverse l'air"); rebonds = Image(32, 32, "Ce qui rebondit dans l'air");
        avant = Neuve("Ciel, avant"); apres = Neuve("Ciel, après"); suivante = Neuve("Ciel, suivant");
    }
    private static RenderTexture Image(int l, int h, string nom) { var r = new RenderTexture(l, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = nom, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave }; r.Create(); return r; }
    private static Table Neuve(string nom) => new Table { image = Image(L, H, nom), lu = new Color[L * H] };
    public void Dispose()
    {
        demande++; ordres.Release(); UnityEngine.Object.Destroy(matiere);
        foreach (var r in new[] { traverse, rebonds, avant.image, apres.image, suivante.image }) { r.Release(); UnityEngine.Object.Destroy(r); }
    }

    /// <summary>À chaque image. La table du ciel se refait quatre fois par seconde, ou plus tôt si le soleil court.</summary>
    public void Suivre(float hauteur, float aerosols, float ocre)
    {
        if (!traverse.IsCreated() || !apres.image.IsCreated()) this.aerosols = -1f; // la carte graphique a perdu ses images
        bool air = Mathf.Abs(aerosols - this.aerosols) > 0.02f * Mathf.Max(1f, aerosols) || Mathf.Abs(ocre - this.ocre) > 0.01f, court = Mathf.Abs(hauteur - vue) > 0.12f, saut = !apres.prete || court || Mathf.Abs(hauteur - apres.hauteur) > 4f; vue = hauteur; // les heures filent : une table par image, sans fondu
        fondu = Mathf.MoveTowards(fondu, 1f, Time.unscaledDeltaTime / 0.25f);
        if (saut || !attend && (Time.unscaledTime - derniere >= 0.25f || Mathf.Abs(hauteur - apres.hauteur) > 0.5f)) { if (saut || air) { (this.aerosols, this.ocre) = (aerosols, ocre); Preparer(); } Calculer(hauteur, saut); }
        Shader.SetGlobalTexture(CielId, apres.image); Shader.SetGlobalTexture(AvantId, avant.prete ? avant.image : apres.image);
        Shader.SetGlobalVector(GainId, new Vector4(avant.gain * (1f - fondu), apres.gain * fondu, 0f, 0f));
        Moyenne = Color.Lerp(moyenneAvant, moyenneApres, fondu); Haut = Color.Lerp(hautAvant, hautApres, fondu); Bas = Color.Lerp(basAvant, basApres, fondu);
    }

    private void Preparer()
    {
        // Le sable absorbe le bleu ; il renvoie de l'ocre
        Color c = Color.Lerp(Color.white, new Color(1f, 0.80f, 0.52f), ocre) * (Renvoie * aerosols);
        Shader.SetGlobalVector(PoussiereId, new Vector4(c.r, c.g, c.b, 0f)); Shader.SetGlobalVector(NoirId, Noir(aerosols, ocre));
        ordres.Clear(); Dessiner(traverse, 0); ordres.SetGlobalTexture(TraverseId, traverse); Dessiner(rebonds, 1); ordres.SetGlobalTexture(RebondsId, rebonds);
        Graphics.ExecuteCommandBuffer(ordres);
    }
    private static Vector3 Noir(float a, float o) => Vector3.Lerp(Vector3.one, new Vector3(0.55f, 1f, 1.9f) * 3.5f, o) * (Absorbe * a);
    private void Dessiner(RenderTexture ou, int passe) { ordres.SetRenderTarget(ou); ordres.DrawProcedural(Matrix4x4.identity, matiere, passe, MeshTopology.Triangles, 3); }

    private void Calculer(float hauteur, bool toutDeSuite)
    {
        derniere = Time.unscaledTime; suivante.hauteur = hauteur; float r = hauteur * Mathf.Deg2Rad;
        Shader.SetGlobalTexture(TraverseId, traverse); Shader.SetGlobalTexture(RebondsId, rebonds); matiere.SetVector(SoleilId, new Vector4(Mathf.Sin(r), Mathf.Cos(r), 0.3f, 0f));
        ordres.Clear(); Dessiner(suivante.image, 2); Graphics.ExecuteCommandBuffer(ordres);
        int n = ++demande; attend = true;
        if (toutDeSuite) { var q = AsyncGPUReadback.Request(suivante.image, 0, TextureFormat.RGBAFloat); q.WaitForCompletion(); Recevoir(q, n, true); }
        else AsyncGPUReadback.Request(suivante.image, 0, TextureFormat.RGBAFloat, q => Recevoir(q, n, false));
    }

    private Color moyenneAvant, moyenneApres, hautAvant, hautApres, basAvant, basApres;
    private void Recevoir(AsyncGPUReadbackRequest q, int n, bool toutDeSuite)
    {
        if (n != demande) return;
        attend = false;
        if (q.hasError) return;
        q.GetData<Color>().CopyTo(suivante.lu);
        suivante.gain = Clarte(suivante.hauteur) / Mathf.Max(1e-7f, Clair(Mesurer(suivante.lu))) * (1f + 0.50f * Mathf.Log(Mathf.Clamp(aerosols, 0.5f, 6f), 2f)); suivante.prete = true;
        // Le fondu en cours se termine d'abord : ce qu'on montre ne saute jamais
        (avant, apres, suivante) = (apres, suivante, avant); (moyenneAvant, hautAvant, basAvant) = (Moyenne, Haut, Bas);
        fondu = toutDeSuite ? 1f : 0f; Version++;
        (moyenneApres, hautApres, basApres) = (Mesurer(apres.lu) * apres.gain, Huit(apres, 55f), Huit(apres, 7f));
        if (toutDeSuite) (Moyenne, Haut, Bas) = (moyenneApres, hautApres, basApres);
    }

    private static readonly float[] hauteurs = { -16f, -12f, -9f, -6f, -4f, -2f, 0f, 4f, 10f, 25f, 60f }, clartes = { 0f, 0.0012f, 0.0060f, 0.024f, 0.052f, 0.092f, 0.140f, 0.190f, 0.225f, 0.250f, 0.260f };
    /// <summary>Clarté moyenne du ciel montré, selon la hauteur du soleil. C'est l'œil qui s'habitue, pas une couleur choisie.</summary>
    public static float Clarte(float h) { if (h <= hauteurs[0]) return 0f; for (int i = 1; i < hauteurs.Length; i++) if (h < hauteurs[i]) return Mathf.Lerp(clartes[i - 1], clartes[i], (h - hauteurs[i - 1]) / (hauteurs[i] - hauteurs[i - 1])); return clartes[clartes.Length - 1]; }
    public static float Clair(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

    private static Color Mesurer(Color[] lu)
    {
        Color s = default; float poids = 0f;
        for (int y = H / 2 + 1; y < H; y += 3) { float v = (y + 0.5f) / H * 2f - 1f, e = v * v * Mathf.PI * 0.5f, p = Mathf.Cos(e) * v; for (int x = 4; x < L; x += 8) { s += lu[y * L + x] * p; poids += p; } }
        return s / poids;
    }
    private static Color Huit(in Table t, float degres) { Color s = default; for (int i = 0; i < 8; i++) s += Lire(t, (i + 0.5f) * Mathf.PI / 4f, degres * Mathf.Deg2Rad); return s / 8f; }

    /// <summary>Le ciel clair dans cette direction : azimut depuis le soleil et hauteur, en radians. Le même calcul que CielCommun.hlsl.</summary>
    public Color Lire(float azimut, float hauteur) => apres.prete ? (avant.prete && fondu < 1f ? Color.Lerp(Lire(avant, azimut, hauteur), Lire(apres, azimut, hauteur), fondu) : Lire(apres, azimut, hauteur)) : Color.black;
    private static Color Lire(in Table t, float azimut, float hauteur)
    {
        float u = Mathf.Repeat(azimut / (Mathf.PI * 2f), 1f) * L - 0.5f, v = Mathf.Max(0.5f + 0.5f * Mathf.Sqrt(Mathf.Max(0f, hauteur) / (Mathf.PI * 0.5f)), 0.5f + 0.75f / H) * H - 0.5f;
        int x = Mathf.FloorToInt(u), y = Mathf.Clamp(Mathf.FloorToInt(v), 0, H - 2); float a = u - x, b = Mathf.Clamp01(v - y); int x0 = (x + L) % L, x1 = (x + 1) % L; var l = t.lu;
        return Color.Lerp(Color.Lerp(l[y * L + x0], l[y * L + x1], a), Color.Lerp(l[(y + 1) * L + x0], l[(y + 1) * L + x1], a), b) * t.gain;
    }

    /// <summary>Ce qui reste de la lumière d'un astre à cette altitude (m) : de presque blanc à midi à rouge, puis rien. Le même air que les tables.</summary>
    public Color Traverse(float degres, float altitude)
    {
        const double Sol = 6360.0, Fin = 6460.0; double r = Sol + altitude * 0.001, mu = Math.Sin(degres * Mathf.Deg2Rad), bord = -Math.Sqrt(Math.Max(0.0, 1.0 - Sol / r * (Sol / r))), ombre = (mu - bord + 0.005) / 0.01;
        if (ombre <= 0.0) return Color.black;
        mu = Math.Max(mu, bord); double t = -r * mu + Math.Sqrt(r * r * (mu * mu - 1.0) + Fin * Fin), dt = t / 40.0; Vector3 od = default;
        float a = Mathf.Max(0.1f, aerosols), o = Mathf.Max(0f, ocre); Vector3 noir = Noir(a, o); Color c = Color.Lerp(Color.white, new Color(1f, 0.80f, 0.52f), o) * (Renvoie * a);
        for (int i = 0; i < 40; i++)
        {
            double s = (i + 0.5) * dt, h = Math.Max(0.0, Math.Sqrt(r * r + s * s + 2.0 * r * mu * s) - Sol); float ray = (float)Math.Exp(-h / 8.0), pou = (float)Math.Exp(-h / 1.2), oz = Mathf.Max(0f, 1f - Mathf.Abs((float)h - 25f) / 15f);
            od += new Vector3(0.005802f * ray + (c.r + noir.x) * pou + 0.00255f * oz, 0.013558f * ray + (c.g + noir.y) * pou + 0.001881f * oz, 0.0331f * ray + (c.b + noir.z) * pou + 0.000085f * oz) * (float)dt;
        }
        return new Color(Mathf.Exp(-od.x), Mathf.Exp(-od.y), Mathf.Exp(-od.z)) * Mathf.Clamp01((float)ombre);
    }
}
