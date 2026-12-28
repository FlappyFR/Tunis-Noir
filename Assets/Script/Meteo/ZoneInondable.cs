using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un point noir : passage sous un pont, fond de rue, cour, parking (docs/METEO.md, partie 5). À poser au point le plus bas ; deux à quatre par quartier. Réutilise ZoneEau : patauger, nager et plonger marchent déjà.
/// Menu « Tunis Noir → Météo → Poser une zone inondable ici ».
/// </summary>
[RequireComponent(typeof(ZoneEau))]
[DisallowMultipleComponent]
public class ZoneInondable : MonoBehaviour
{
    [Tooltip("Part de l'eau du quartier qui arrive ici : 1 = le pire endroit.")] [Range(0.2f, 1f)] public float part = 1f;
    [Tooltip("Le léger courant, en m/s, quand l'eau est haute.")] public Vector3 courant = new Vector3(0f, 0f, 0.15f);

    private static readonly List<ZoneInondable> toutes = new List<ZoneInondable>(), pleines = new List<ZoneInondable>();
    public static IReadOnlyList<ZoneInondable> Toutes => toutes;
    public static List<ZoneInondable> Pleines => pleines;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { toutes.Clear(); pleines.Clear(); matiere = null; System.Array.Clear(ondes, 0, ondes.Length); }

    /// <summary>Hauteur du point le plus bas, sans eau.</summary>
    public float Fond => fond;
    public Vector2 Taille => eau.taille;
    public bool Couvre(Vector3 p) => eau.Couvre(p);
    /// <summary>Hauteur d'eau au point le plus bas, en mètres.</summary>
    public float Hauteur { get; private set; }
    /// <summary>Dernière voiture ressortie de l'autre côté sans caler : les autres osent.</summary>
    public float DernierPassage { get; internal set; } = -100f;
    public string Quartier { get; private set; }

    private ZoneEau eau;
    private float fond;
    private Transform surface;
    private Renderer rendu;
    private static Material matiere;

    private void Awake()
    {
        eau = GetComponent<ZoneEau>();
        fond = transform.position.y;
        Quartier = global::Quartier.De(transform.position + Vector3.up);
        eau.enabled = false;
        eau.profondeurMaximum = 1.6f;
    }
    private void OnEnable() => toutes.Add(this);
    private void OnDisable() { toutes.Remove(this); pleines.Remove(this); eau.enabled = false; if (rendu != null) rendu.enabled = false; }

    /// <summary>Profondeur au-dessus de ce point du sol, en mètres.</summary>
    public static float A(Vector3 sol, out ZoneInondable zone)
    {
        zone = null; float p = 0f;
        foreach (var z in pleines)
        {
            float h = z.fond + z.Hauteur - sol.y;
            if (h > p && h < 2f && z.eau.Couvre(sol)) (p, zone) = (h, z);
        }
        return p;
    }

    private void Update()
    {
        float but = Inondation.Eau(Quartier) * 0.01f * part;
        // Le niveau glisse entre deux pas de calcul
        Hauteur = Mathf.Abs(but - Hauteur) > 0.06f ? but : Mathf.MoveTowards(Hauteur, but, Time.deltaTime * 0.02f);
        bool oui = Hauteur > 0.02f;
        if (oui != eau.enabled)
        {
            eau.enabled = oui;
            if (oui) pleines.Add(this); else pleines.Remove(this);
        }
        if (!oui) { if (rendu != null && rendu.enabled) rendu.enabled = false; return; }
        transform.position = new Vector3(transform.position.x, fond + Hauteur, transform.position.z);
        eau.courant = courant * Mathf.Clamp01(Hauteur / 0.5f);
        Montrer();
    }

    // ------------------------------------------------------------------
    // La surface
    // ------------------------------------------------------------------

    private static readonly Vector4[] ondes = new Vector4[12];
    private static int prochaineOnde;
    /// <summary>Une vague part d'ici : une voiture, quelqu'un qui marche. force de 0 à 1.</summary>
    public static void Onde(Vector3 p, float force) { ondes[prochaineOnde] = new Vector4(p.x, p.z, Time.time, force); prochaineOnde = (prochaineOnde + 1) % ondes.Length; }

    private void Montrer()
    {
        if (surface == null)
        {
            if (matiere == null) matiere = new Material(Resources.Load<Shader>("Meteo/Crue")) { hideFlags = HideFlags.HideAndDontSave };
            var o = GameObject.CreatePrimitive(PrimitiveType.Quad);
            o.name = "Surface de la crue";
            Destroy(o.GetComponent<Collider>());
            surface = o.transform;
            surface.SetParent(transform, false);
            surface.localRotation = Quaternion.Euler(90f, 0f, 0f);
            surface.localScale = new Vector3(eau.taille.x, eau.taille.y, 1f);
            rendu = o.GetComponent<Renderer>();
            (rendu.sharedMaterial, rendu.shadowCastingMode, rendu.receiveShadows) = (matiere, UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }
        if (!rendu.enabled) rendu.enabled = true;
        if (pleines.Count == 0 || pleines[0] != this) return; // une fois par image
        matiere.SetVectorArray("_Ondes", ondes);
        matiere.SetVector("_Temps", new Vector4(Time.time, Mathf.Clamp01(Meteo.Etat.pluie / 30f), transform.forward.x * courant.z, transform.forward.z * courant.z));
        matiere.SetColor("_CielCrue", CielMeteo.Brouillard + new Color(0.6f, 0.65f, 0.8f) * (CielMeteo.Eclair * 0.6f));
    }

    private void OnDrawGizmosSelected() { Gizmos.color = new Color(0.5f, 0.35f, 0.2f, 0.4f); var z = GetComponent<ZoneEau>(); Gizmos.matrix = transform.localToWorldMatrix; Gizmos.DrawCube(Vector3.up * 0.4f, new Vector3(z.taille.x, 0.8f, z.taille.y)); }
}
