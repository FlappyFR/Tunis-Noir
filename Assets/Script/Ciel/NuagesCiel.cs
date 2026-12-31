using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// L'image ronde de tout le ciel (docs/CIEL.md, partie 4), calculée par petits carreaux répartis également sur deux secondes. Terminée, elle remplace l'ancienne en fondu ; entre deux, les images glissent avec le vent.
/// Quatre valeurs seulement : lumière de l'astre, lumière du ciel, dessous, transparence. Les couleurs sont posées par Ciel.shader, à chaque image.
/// </summary>
public sealed class NuagesCiel : IDisposable
{
    private const int Carreau = 32;
    private struct Vue { public RenderTexture image; public double x, z; public bool vide; }
    private Vue avant, apres, encours;
    private readonly Material matiere; private readonly CommandBuffer ordres;
    private int[] ordre = Array.Empty<int>(); private int taille, fait; private float lisse, reste, fondu = 1f, duree = 2f; private bool commence;
    private static readonly int ImageId = Shader.PropertyToID("_NuagesImage"), AstreId = Shader.PropertyToID("_NuagesAstre"), AvantId = Shader.PropertyToID("_CielAvant"), ApresId = Shader.PropertyToID("_CielApres"), FonduId = Shader.PropertyToID("_CielFondu"), GlisseId = Shader.PropertyToID("_CielGlisse"), NuagesId = Shader.PropertyToID("_CielNuages");

    /// <summary>Carreaux calculés à cette image, et images complètes depuis le début (essais).</summary>
    public int Carreaux { get; private set; } public int Completes { get; private set; }
    public int Taille => taille;

    public NuagesCiel(Material m, CommandBuffer o) => (matiere, ordres) = (m, o);
    public void Dispose() { foreach (var v in new[] { avant, apres, encours }) if (v.image != null) { v.image.Release(); UnityEngine.Object.Destroy(v.image); } }

    private void Retailler(int t)
    {
        if (t == taille && encours.image != null && encours.image.IsCreated()) return;
        taille = t; if (encours.image != null) { encours.image.Release(); UnityEngine.Object.Destroy(encours.image); }
        encours.image = Neuve(t); commence = false;
        // Les coins ne servent à rien ; le reste est mélangé, pour que chaque image coûte pareil
        int n = t / Carreau; var l = new System.Collections.Generic.List<int>(n * n); float c = (n - 1) * 0.5f;
        for (int i = 0; i < n * n; i++) if (new Vector2(i % n - c, i / n - c).magnitude < n * 0.5f + 0.8f) l.Add(i);
        ordre = l.ToArray(); uint h = 7; for (int i = ordre.Length - 1; i > 0; i--) { h = h * 1664525u + 1013904223u; int j = (int)((h >> 8) % (uint)(i + 1)); (ordre[i], ordre[j]) = (ordre[j], ordre[i]); }
    }
    private static RenderTexture Neuve(int t) { var r = new RenderTexture(t, t, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "Nuages", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave }; r.Create(); return r; }

    /// <summary>ici : la tête du joueur ; vers : l'astre qui éclaire.</summary>
    public void Suivre(int t, float duree, int pas, Vector3 ici, Vector3 vers, bool toutDeSuite)
    {
        this.duree = duree; Carreaux = 0; float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        fondu = Mathf.MoveTowards(fondu, 1f, dt / Mathf.Min(1f, duree * 0.8f));
        if (toutDeSuite) { Retailler(t); Commencer(pas, ici, vers); Tout(); Finir(); fondu = 1f; reste = 0f; }
        else
        {
            if (!commence && fondu >= 1f) { Retailler(t); Commencer(pas, ici, vers); }
            if (commence)
            {
                lisse = lisse <= 0f ? dt : Mathf.Lerp(lisse, dt, 0.03f); reste += ordre.Length * lisse / duree; // une image lente ne se rattrape pas : la suivante coûterait plus cher
                int n = Mathf.Min((int)reste, ordre.Length - fait); reste -= (int)reste;
                if (n > 0) { if (!encours.vide) Avancer(n); fait += n; Carreaux = n; }
                if (fait >= ordre.Length) Finir();
            }
        }
        Shader.SetGlobalTexture(AvantId, avant.image != null ? avant.image : Texture2D.blackTexture); Shader.SetGlobalTexture(ApresId, apres.image != null ? apres.image : Texture2D.blackTexture);
        Shader.SetGlobalVector(FonduId, new Vector4(fondu * fondu * (3f - 2f * fondu), 0f, 0f, 0f));
        Vector4 g = default; if (avant.image != null) (g.x, g.y) = Chemin(avant, ici); if (apres.image != null) (g.z, g.w) = Chemin(apres, ici);
        Shader.SetGlobalVector(GlisseId, g); Shader.SetGlobalVector(NuagesId, new Vector4(hauteur, apres.image == null || avant.vide && apres.vide ? 0f : 1f, 0f, 0f));
    }
    private float hauteur = 1200f;
    // Ce que le vent a poussé, moins ce que le joueur a marché
    private static (float, float) Chemin(in Vue v, Vector3 ici) => ((float)(CarteNuages.X - ici.x - v.x), (float)(CarteNuages.Z - ici.z - v.z));

    private void Commencer(int pas, Vector3 ici, Vector3 vers)
    {
        (encours.x, encours.z, encours.vide) = (CarteNuages.X - ici.x, CarteNuages.Z - ici.z, CarteNuages.Vide); fait = 0; commence = true; prochaineHauteur = Mathf.Min(3000f, CarteNuages.Dessous + 300f);
        CarteNuages.Poser(matiere, ici); var h = CarteNuages.SocleEtPlafond;
        matiere.SetVector(ImageId, new Vector4(taille, pas, h.y, h.x)); matiere.SetVector(AstreId, vers);
        if (!encours.vide) return;
        ordres.Clear(); ordres.SetRenderTarget(encours.image); ordres.ClearRenderTarget(false, true, new Color(0f, 0f, 0f, 1f)); Graphics.ExecuteCommandBuffer(ordres);
    }
    private float prochaineHauteur;
    private void Avancer(int n)
    {
        ordres.Clear(); ordres.SetRenderTarget(encours.image); int c = taille / Carreau;
        for (int i = fait; i < fait + n; i++) { ordres.EnableScissorRect(new Rect(ordre[i] % c * Carreau, ordre[i] / c * Carreau, Carreau, Carreau)); ordres.DrawProcedural(Matrix4x4.identity, matiere, 2, MeshTopology.Triangles, 3); }
        ordres.DisableScissorRect(); Graphics.ExecuteCommandBuffer(ordres);
    }
    private void Tout() { if (encours.vide) return; ordres.Clear(); ordres.SetRenderTarget(encours.image); ordres.DrawProcedural(Matrix4x4.identity, matiere, 2, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(ordres); }
    private void Finir()
    {
        (avant, apres, encours) = (apres, encours, avant); commence = false; fondu = 0f; Completes++; hauteur = prochaineHauteur;
        // L'ancienne image change de taille avec la qualité : elle ne sert plus qu'à être refaite
        if (encours.image != null && encours.image.width != taille) { encours.image.Release(); UnityEngine.Object.Destroy(encours.image); encours.image = null; }
        if (encours.image == null) encours.image = Neuve(taille);
    }
}
