using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Des personnes pour les essais : un passant du jeu, avec le corps des PNJ et ses blessures, sans rien dans la tête.</summary>
public static class GensDEssai
{
    private static readonly List<GameObject> gens = new List<GameObject>();
    private static readonly HashSet<ModeleArme> armesDEssai = new HashSet<ModeleArme>();

    /// <summary>Cette arme part avec les gens d'essai.</summary>
    public static void Suivre(ArmePNJ a) => a.ArmeLachee += m => armesDEssai.Add(m);

    public static readonly Vector3 Place = new Vector3(-20f, 0f, 10f);
    public static readonly Vector3 PlaceDuTireur = new Vector3(-20f, 0f, 0f);

    public static FicheArme Glock => AssetDatabase.LoadAssetAtPath<FicheArme>("Assets/Weapons/Glock17/FicheGlock17.asset");
    // Une copie de la fiche : l'essai distingue ainsi la deuxième arme de celle qui est tombée
    private static FicheArme second;
    public static FicheArme SecondGlock { get { if (second == null) { second = Object.Instantiate(Glock); second.name = "Second Glock"; } return second; } }

    /// <summary>Fait partir tout le monde. oublier : la rue oublie aussi ce qui s'est passé.</summary>
    public static void Vider(bool oublier = true)
    {
        if (oublier) LaRue.Oublier();
        foreach (var g in gens) if (g != null) Object.DestroyImmediate(g);
        gens.Clear();
        // Les armes tombées aussi, sauf celles de la scène
        foreach (var m in new List<ModeleArme>(ModeleArme.AuSol)) if (m != null && armesDEssai.Contains(m)) Object.DestroyImmediate(m.gameObject);
        armesDEssai.Clear();
        Sang.ToutEffacer();
        DessinBlessures.Actif = false;
    }

    /// <summary>Une personne debout, immobile. yaw 180 : elle regarde le tireur.</summary>
    public static CorpsPNJ Creer(Vector3 place, float yaw = 180f, string nom = "Personne")
    {
        // Fabriqué sous un objet éteint : le passant n'a pas le temps de s'équiper tout seul
        var coulisse = new GameObject("Coulisse");
        coulisse.SetActive(false);
        var g = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Pedestrian.prefab"), place, Quaternion.Euler(0f, yaw, 0f), coulisse.transform);
        g.name = nom;
        var passant = g.GetComponent<PedestrianAI>();
        var so = new SerializedObject(passant);
        so.FindProperty("corpsRealiste").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        passant.enabled = false;
        g.transform.SetParent(null, true);
        Object.DestroyImmediate(coulisse);
        gens.Add(g);
        var corps = g.AddComponent<CorpsPNJ>();
        g.AddComponent<Blessures>();
        return corps;
    }

    /// <summary>La même personne, qui réagit à ses blessures : elle tombe, boite, se tient la plaie, meurt.</summary>
    public static EtatBlesse Blessable(Vector3 place, float yaw = 180f, string nom = "Personne", float courage = 0.5f, float temperament = 0.3f, float solidite = 0.5f, float poids = 75f)
    {
        var corps = Creer(place, yaw, nom);
        FichePNJ.De(corps.gameObject).Definir(courage, temperament, solidite, poids, 1234);
        return EtatBlesse.Equiper(corps.gameObject);
    }

    /// <summary>Un vrai passant de la ville, avec sa tête : il marche, a peur, tombe et repart.</summary>
    public static PedestrianAI Passant(Vector3 place, float yaw = 180f, float rayon = 30f)
    {
        var g = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Pedestrian.prefab"), place, Quaternion.Euler(0f, yaw, 0f));
        gens.Add(g);
        var p = g.GetComponent<PedestrianAI>();
        p.SetWalkArea(new Bounds(place, new Vector3(rayon * 2f, 10f, rayon * 2f)));
        return p;
    }

    /// <summary>Oriente la caméra pour que la balle du joueur passe exactement par ce point (sans bloom). L'arme doit être levée.</summary>
    public static async Awaitable Viser(Banc b, System.Func<Vector3> point, int images = 25)
    {
        for (int i = 0; i < images; i++)
        {
            Vector3 d = point() - b.Oeil.transform.position;
            b.Vue.Orienter(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
            await b.Image();
        }
    }

    /// <summary>Une balle de Glock dans cette zone, à cette distance, sans passer par l'arme.</summary>
    public static ResultatImpact Balle(CorpsPNJ qui, ZoneDuCorps zone, int cote = -1, float degats = 18.49f, Vector3? direction = null, GameObject tireur = null, FicheArme arme = null)
    {
        var blessures = qui.GetComponent<Blessures>();
        Vector3 d = (direction ?? -qui.transform.forward).normalized;
        ZoneDuCorps peau = zone is ZoneDuCorps.Coeur ? ZoneDuCorps.Poumons : zone is ZoneDuCorps.Foie ? ZoneDuCorps.Ventre : zone;
        Vector3 point = qui.transform.position;
        Transform os = qui.Squelette.Bassin;
        Vector3 organe = zone == ZoneDuCorps.Coeur ? qui.GetComponent<Organes>().Coeur().centre : zone == ZoneDuCorps.Foie ? qui.GetComponent<Organes>().Foie().centre : default;
        float mieux = float.PositiveInfinity;
        foreach (var z in blessures.Zones.Zones)
        {
            if (z.zone != peau || (cote >= 0 && z.cote != cote)) continue;
            z.Forme(out Vector3 a, out Vector3 c, out float r);
            Vector3 m = (a + c) * 0.5f, vers = organe != default ? organe : m;
            float e = (m - vers).sqrMagnitude;
            if (e >= mieux) continue;
            (mieux, os) = (e, z.os);
            point = z.Traverse(vers - d * 1f, d, out float loin, out _) ? vers - d * (1f - loin) : vers - d * r;
        }
        return blessures.Recevoir(new ImpactBalle
        {
            degats = degats, zone = CalculImpact.EstLaTete(zone) ? ZoneTouchee.Tete : ZoneTouchee.Corps, distance = 10f, point = point, direction = d, poussee = 6f, tireur = tireur, degatsImpact = degats, arme = arme,
            touche = new ZonesDuCorps.Touche { corps = blessures.Zones, distance = 10f, point = point, normale = -d, zone = zone, peau = peau, cote = cote, os = os, derriere = ZoneDuCorps.Aucune, coteDerriere = -1, direction = d },
        });
    }
}
