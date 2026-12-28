using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les creux de la route, mesurés dans l'éditeur tous les 50 cm (docs/METEO.md, partie 4). Une flaque visible est une vraie flaque : l'image et la conduite lisent la même carte.
/// À poser au coin de la zone mesurée, menu « Tunis Noir → Météo → Mesurer les creux de la route ».
/// </summary>
[DisallowMultipleComponent]
public class CarteFlaques : MonoBehaviour
{
    public const float Case = 0.5f;

    [Tooltip("Nombre de cases en largeur (x) et en longueur (z).")] public Vector2Int cases;
    [Tooltip("Profondeur du creux dans chaque case, en mm. Mesurée, jamais dessinée.")] [HideInInspector] public float[] creux = new float[0];
    [Tooltip("Hauteur de l'eau pleine dans chaque case, en m. Facultatif : la ville s'en sert pour arrêter l'eau au pied des trottoirs.")] [HideInInspector] public float[] niveaux = new float[0];

    private static readonly List<CarteFlaques> toutes = new List<CarteFlaques>();
    public static IReadOnlyList<CarteFlaques> Toutes => toutes;
    /// <summary>Il reste de l'eau dans un creux au moins.</summary>
    public static bool Eau => toutes.Count > 0 && Meteo.Actif && SolMouille.D.plein > 0f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { toutes.Clear(); Shader.SetGlobalVector(InfoId, Vector4.zero); }

    private static readonly int CarteId = Shader.PropertyToID("_CarteFlaques"), InfoId = Shader.PropertyToID("_CarteFlaquesInfo"), NiveauId = Shader.PropertyToID("_NiveauFlaques"), HauteurId = Shader.PropertyToID("_CarteNiveaux");
    private Texture2D image, hauteurs;
    internal static void Vides() => Shader.SetGlobalVector(NiveauId, Vector4.zero);

    private void OnEnable() => toutes.Add(this);
    private void OnDisable() { toutes.Remove(this); if (toutes.Count == 0) Shader.SetGlobalVector(InfoId, Vector4.zero); }
    private void OnDestroy() => Redessiner();

    /// <summary>Profondeur du creux ici, en mm, lissée entre les cases comme à l'image.</summary>
    public float Creux(Vector3 p)
    {
        if (creux.Length == 0) return 0f;
        float x = (p.x - transform.position.x) / Case - 0.5f, z = (p.z - transform.position.z) / Case - 0.5f;
        if (x < 0f || z < 0f || x >= cases.x - 1 || z >= cases.y - 1) return 0f;
        int i = (int)x, j = (int)z;
        float a = x - i, b = z - j; int k = j * cases.x + i;
        return Mathf.Lerp(Mathf.Lerp(creux[k], creux[k + 1], a), Mathf.Lerp(creux[k + cases.x], creux[k + cases.x + 1], a), b);
    }

    /// <summary>Eau à cet endroit, en mm : la flaque, ou la nappe sur toute la route. Rien sous un toit.</summary>
    public static float Profondeur(Vector3 p)
    {
        if (!Meteo.Actif) return 0f;
        float nappe = SolMouille.EauSurLaRoute, eau = 0f;
        if (SolMouille.D.plein > 0f) foreach (var c in toutes) eau = Mathf.Max(eau, SolMouille.DansUnCreux(c.Creux(p)));
        eau = Mathf.Max(eau, nappe);
        return eau > 0f && CarteAbri.Abrite(p + Vector3.up * 0.3f) ? 0f : eau;
    }

    private void LateUpdate()
    {
        if (!Eau || creux.Length == 0) return;
        // Une seule carte à l'image : la plus proche
        var cam = OeilDuJoueur.Camera;
        if (cam == null || toutes.Count > 1 && Plus(cam.transform.position) != this) return;
        if (image == null)
        {
            image = new Texture2D(cases.x, cases.y, TextureFormat.RFloat, false, true) { name = "Creux de la route", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            image.SetPixelData(creux, 0);
            image.Apply(false);
            if (niveaux.Length == creux.Length) { hauteurs = new Texture2D(cases.x, cases.y, TextureFormat.RFloat, false, true) { name = "Hauteur des flaques", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave }; hauteurs.SetPixelData(niveaux, 0); hauteurs.Apply(false); }
        }
        if (hauteurs != null) Shader.SetGlobalTexture(HauteurId, hauteurs);
        Shader.SetGlobalTexture(CarteId, image);
        Shader.SetGlobalVector(InfoId, new Vector4(transform.position.x, transform.position.z, 1f / (cases.x * Case), 1f / (cases.y * Case)));
        Shader.SetGlobalVector(NiveauId, new Vector4(SolMouille.D.plein, SolMouille.D.evapore, hauteurs != null ? 1f : 0f, 0f));
    }

    private static CarteFlaques Plus(Vector3 o)
    {
        CarteFlaques m = null; float d = float.MaxValue;
        foreach (var c in toutes) { float x = (c.transform.position + new Vector3(c.cases.x, 0f, c.cases.y) * Case * 0.5f - o).sqrMagnitude; if (x < d) (m, d) = (c, x); }
        return m;
    }

    /// <summary>Le relief a changé (essais, outil).</summary>
    public void Redessiner() { if (image != null) Destroy(image); if (hauteurs != null) Destroy(hauteurs); image = hauteurs = null; }
}
