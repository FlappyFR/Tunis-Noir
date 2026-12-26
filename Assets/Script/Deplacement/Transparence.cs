using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rend un objet peu à peu transparent (le joueur trop près de la caméra, un passant ou un fil devant elle), puis lui rend ses matières.
/// Ajouté tout seul par la caméra sur l'objet concerné.
/// </summary>
[DisallowMultipleComponent]
public class Transparence : MonoBehaviour
{
    private readonly List<(Renderer r, Material[] normales, Material[] claires)> pieces = new List<(Renderer, Material[], Material[])>();
    private float opacite = 1f, voulue = 1f;
    private int derniereDemande;
    private bool automatique;

    public float Opacite => opacite;

    public static Transparence De(GameObject objet) => objet.TryGetComponent<Transparence>(out var t) ? t : objet.AddComponent<Transparence>();

    /// <summary>Opacité voulue tout de suite : 1 = normal, 0 = invisible.</summary>
    public void Imposer(float valeur)
    {
        automatique = false;
        Appliquer(valeur);
    }

    /// <summary>À redemander à chaque image : l'objet redevient normal tout seul quand on ne le demande plus.</summary>
    public void Demander(float valeur)
    {
        automatique = true;
        voulue = valeur;
        derniereDemande = Time.frameCount;
        enabled = true;
    }

    private void Update()
    {
        if (!automatique) return;
        if (Time.frameCount - derniereDemande > 2) voulue = 1f;
        Appliquer(Mathf.MoveTowards(opacite, voulue, Time.deltaTime / 0.15f));
        if (opacite >= 1f && voulue >= 1f) enabled = false;
    }

    private void OnDisable() { if (automatique && opacite < 1f) Appliquer(1f); }

    private void OnDestroy()
    {
        foreach (var (_, _, claires) in pieces) foreach (var m in claires) if (m != null) Destroy(m);
    }

    private void Appliquer(float valeur)
    {
        valeur = Mathf.Clamp01(valeur);
        if (Mathf.Approximately(valeur, opacite)) return;
        if (opacite >= 1f) Preparer();
        opacite = valeur;
        foreach (var (r, normales, claires) in pieces)
        {
            if (r == null) continue;
            if (valeur >= 1f) { r.sharedMaterials = normales; r.forceRenderingOff = false; continue; }
            r.forceRenderingOff = valeur <= 0.01f;
            r.sharedMaterials = claires;
            foreach (var m in claires)
            {
                if (m == null) continue;
                Opacifier(m, "_BaseColor", valeur);
                Opacifier(m, "baseColorFactor", valeur);
            }
        }
    }

    private static void Opacifier(Material m, string propriete, float valeur)
    {
        if (!m.HasProperty(propriete)) return;
        var c = m.GetColor(propriete);
        c.a = valeur;
        m.SetColor(propriete, c);
    }

    // Les pièces peuvent changer (arme prise en main) : relues à chaque fois que l'objet commence à s'effacer
    private void Preparer()
    {
        foreach (var (_, _, claires) in pieces) foreach (var m in claires) if (m != null) Destroy(m);
        pieces.Clear();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            var normales = r.sharedMaterials;
            var claires = new Material[normales.Length];
            for (int i = 0; i < normales.Length; i++) claires[i] = Claire(normales[i]);
            pieces.Add((r, normales, claires));
        }
    }

    // Même matière, en transparent. L'épaisseur reste écrite dans la profondeur : on ne voit pas l'intérieur du corps.
    private static Material Claire(Material m)
    {
        if (m == null) return null;
        var c = new Material(m) { name = m.name + " (transparent)", renderQueue = 3000 };
        c.SetFloat("_Surface", 1f);
        c.SetFloat("_Blend", 0f);
        c.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        c.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        c.SetFloat("_SrcBlendAlpha", 1f);
        c.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        c.SetFloat("_ZWrite", 1f);
        c.SetOverrideTag("RenderType", "Transparent");
        c.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        return c;
    }
}
