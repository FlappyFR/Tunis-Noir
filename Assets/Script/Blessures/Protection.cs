using System;
using UnityEngine;

/// <summary>
/// Le casque et le gilet que porte quelqu'un (docs/ZONES_DU_CORPS.md, partie 1). On les voit avant de tirer, on les entend à l'impact.
/// Le casque pare-balles arrête quelques balles puis s'envole ; le gilet retient une part des dégâts tant qu'il est solide.
/// </summary>
[DisallowMultipleComponent]
public class Protection : MonoBehaviour
{
    [SerializeField] private TypeDeCasque casque = TypeDeCasque.Aucun;
    [SerializeField] private TypeDeGilet gilet = TypeDeGilet.Aucun;

    public TypeDeCasque Casque => casque;
    public TypeDeGilet Gilet => gilet;
    /// <summary>Usure du casque, de 0 (neuf) à 1 (il s'envole).</summary>
    public float UsureDuCasque { get; private set; }
    /// <summary>Points de dégâts que le gilet peut encore encaisser.</summary>
    public float Solidite { get; private set; }
    public int BallesArretees { get; private set; }
    public bool GiletSolide => gilet != TypeDeGilet.Aucun && Solidite > 0f;
    /// <summary>L'objet du casque tombé, une fois arraché.</summary>
    public CasqueTombe Tombe { get; private set; }

    /// <summary>Le casque vient d'arrêter une balle ; vrai : il s'envole.</summary>
    public event Action<bool> CasqueTouche;
    /// <summary>Le gilet vient de prendre une balle ; vrai : il ne protège plus.</summary>
    public event Action<bool> GiletTouche;

    private static ReglagesProtections R => ReglagesProtections.ParDefaut;
    private TypeDeCasque casqueNeuf;
    private GameObject objetCasque, objetGilet;
    private Squelette corps;
    private bool commence;

    private void Start() { if (!commence) Mettre(casque, gilet); }

    /// <summary>Il met ce casque et ce gilet, neufs.</summary>
    public void Mettre(TypeDeCasque c, TypeDeGilet g)
    {
        commence = true;
        (casque, casqueNeuf, gilet, UsureDuCasque, Solidite, BallesArretees) = (c, c, g, 0f, g == TypeDeGilet.Aucun ? 0f : R.De(g).solidite, 0);
        Tombe = null;
        if (corps == null) TryGetComponent(out corps);
        if (objetCasque != null) Destroy(objetCasque);
        if (objetGilet != null) Destroy(objetGilet);
        if (corps == null || corps.Tete == null) return;
        objetCasque = MontrerLeCasque();
        objetGilet = MontrerLeGilet();
    }

    /// <summary>Tout est de nouveau neuf (essais, réapparition).</summary>
    public void RemettreANeuf() { if (commence) Mettre(casqueNeuf, gilet); }

    public static Protection De(GameObject qui) => qui.TryGetComponent<Protection>(out var p) ? p : qui.AddComponent<Protection>();

    // ------------------------------------------------------------------
    // Calcul
    // ------------------------------------------------------------------

    private bool Couvre(ZoneDuCorps z) => z == ZoneDuCorps.Crane && casque != TypeDeCasque.Aucun || z == ZoneDuCorps.Visage && casque is TypeDeCasque.Moto or TypeDeCasque.PareBallesVisiere && CalculImpact.EstLaTete(z);

    /// <summary>Nombre de balles de cette arme que ce casque arrête, neuf.</summary>
    public static int BallesDuCasque(TypeDeCasque c, Penetration p, bool perforante)
    {
        if (c is not (TypeDeCasque.PareBalles or TypeDeCasque.PareBallesVisiere)) return 0;
        int n = p switch { Penetration.Faible => R.faible, Penetration.Assaut => R.assaut, Penetration.Forte => R.forte, _ => 0 };
        return Mathf.Max(0, n - (perforante ? 1 : 0));
    }

    /// <summary>Ce que ce gilet, encore solide, retient contre cette arme, en pourcentage.</summary>
    public static float Retient(TypeDeGilet g, Penetration p, TypeDeDegats type)
    {
        if (g == TypeDeGilet.Aucun || type is TypeDeDegats.Feu or TypeDeDegats.Explosion) return 0f;
        var v = R.De(g).retient;
        if (type is TypeDeDegats.Lame or TypeDeDegats.Choc) return v.w;
        return p switch { Penetration.Faible => v.x, Penetration.Assaut => v.y, Penetration.Forte => v.z, _ => v.w };
    }

    /// <summary>Ajoute au calcul ce que retiennent le casque et le gilet.</summary>
    public void Completer(ref DonneesImpact d, in ImpactBalle i)
    {
        if (Couvre(d.zone))
        {
            int n = BallesDuCasque(casque, i.penetration, i.arme != null && i.arme.Perforante);
            d.casqueArrete = n > 0 && UsureDuCasque < 0.999f;
            d.diviseurCasque = casque is TypeDeCasque.PareBalles or TypeDeCasque.PareBallesVisiere ? R.diviseurPareBalles : R.diviseurAutres;
        }
        if (GiletSolide && CalculImpact.SousLeGilet(d.zone)) d.protection = Retient(gilet, i.penetration, d.type);
    }

    /// <summary>Le casque et le gilet s'usent.</summary>
    public void Encaisser(in DonneesImpact d, in ResultatImpact r, in ImpactBalle i)
    {
        if (r.arreteeParLeCasque)
        {
            BallesArretees++;
            UsureDuCasque += 1f / Mathf.Max(1, BallesDuCasque(casque, i.penetration, i.arme != null && i.arme.Perforante));
            bool parti = UsureDuCasque >= 0.999f;
            if (parti) Envoler(i.direction, i.point);
            CasqueTouche?.Invoke(parti);
        }
        else if (d.protection > 0f)
        {
            Solidite = Mathf.Max(0f, Solidite - d.degatsImpact);
            GiletTouche?.Invoke(Solidite <= 0f);
        }
    }

    // Au dernier coup absorbé, le casque s'envole
    private void Envoler(Vector3 direction, Vector3 point)
    {
        casque = TypeDeCasque.Aucun;
        if (objetCasque == null) return;
        Tombe = CasqueTombe.Detacher(objetCasque, transform, direction, point);
        objetCasque = null;
    }

    // ------------------------------------------------------------------
    // Montrer
    // ------------------------------------------------------------------

    private GameObject MontrerLeCasque()
    {
        var (forme, matieres) = casque switch
        {
            TypeDeCasque.PareBalles or TypeDeCasque.PareBallesVisiere => (R.casquePareBalles, R.matieresPareBalles),
            TypeDeCasque.Moto => (R.casqueMoto, R.matieresMoto), TypeDeCasque.Chantier => (R.casqueChantier, R.matieresChantier), _ => (null, null),
        };
        if (forme == null) return null;
        var g = Piece("Casque", forme, matieres, corps.Tete);
        if (casque == TypeDeCasque.PareBallesVisiere && R.visiere != null) Piece("Visière", R.visiere, R.matieresVisiere, g.transform);
        var couleurs = casque == TypeDeCasque.Chantier ? R.couleursChantier : casque == TypeDeCasque.Moto ? R.couleursMoto : null;
        if (couleurs != null && couleurs.Length > 0)
        {
            var bloc = new MaterialPropertyBlock();
            bloc.SetColor("_BaseColor", couleurs[Mathf.Min(couleurs.Length - 1, (int)(FichePNJ.De(gameObject).Hasard(43) * couleurs.Length))]);
            g.GetComponent<Renderer>().SetPropertyBlock(bloc, 0);
        }
        return g;
    }

    private static GameObject Piece(string nom, Mesh forme, Material[] matieres, Transform parent)
    {
        var g = new GameObject(nom);
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = forme;
        g.AddComponent<MeshRenderer>().sharedMaterials = matieres;
        return g;
    }

    // Le gilet suit les os de la veste : il est taillé dessus
    private GameObject MontrerLeGilet()
    {
        var forme = gilet == TypeDeGilet.Lourd ? R.giletLourd : gilet == TypeDeGilet.Leger ? R.giletLeger : null;
        if (forme == null) return null;
        SkinnedMeshRenderer veste = null;
        foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.name == "Tops" && s.bones.Length == forme.bindposeCount) veste = s;
        if (veste == null) { Debug.LogWarning($"[Protection] {name} : ce gilet n'est pas taillé pour ce modèle. Il protège quand même, mais on ne le voit pas.", this); return null; }
        var g = new GameObject("Gilet");
        g.layer = veste.gameObject.layer;
        g.transform.SetParent(veste.transform.parent, false);
        var r = g.AddComponent<SkinnedMeshRenderer>();
        (r.sharedMesh, r.bones, r.rootBone, r.sharedMaterials) = (forme, veste.bones, veste.rootBone, gilet == TypeDeGilet.Lourd ? R.matieresLourd : R.matieresLeger);
        (r.localBounds, r.updateWhenOffscreen, r.quality) = (veste.localBounds, veste.updateWhenOffscreen, SkinQuality.Bone4);
        return g;
    }
}
