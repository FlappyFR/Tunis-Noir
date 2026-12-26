using UnityEngine;

/// <summary>
/// Le cœur et le foie, de petits volumes à l'intérieur du torse. Après la peau, la balle continue sur 30 cm :
/// on garde l'organe le plus grave qu'elle traverse. De face, de dos ou de côté, le résultat est donc logique sans règle spéciale.
/// </summary>
[RequireComponent(typeof(Squelette))]
[DisallowMultipleComponent]
public class Organes : MonoBehaviour
{
    private Squelette corps;
    private void Awake() => corps = GetComponent<Squelette>();

    /// <summary>Centre du cœur, dans le monde, et son rayon.</summary>
    public (Vector3 centre, float rayon) Coeur()
    {
        var f = ReglagesZones.ParDefaut.formes;
        return (Placer(f.coeur), f.rayonCoeur);
    }

    /// <summary>Centre du foie, rotation du torse, et ses trois demi-tailles (largeur, hauteur, épaisseur).</summary>
    public (Vector3 centre, Quaternion rotation, Vector3 demi) Foie()
    {
        var f = ReglagesZones.ParDefaut.formes;
        return (Placer(f.foie), Torse(), f.tailleFoie * 0.5f);
    }

    private Transform Os => corps.Colonne[corps.Colonne.Length - 1];
    private Quaternion Torse() => Os.rotation * Quaternion.Inverse(corps.Repos(Os));

    // Place d'un organe : x vers sa droite, z devant (en mètres), y = part de la hauteur entre le bassin et le cou
    private Vector3 Placer(Vector3 place)
    {
        Transform cou = corps.Cou != null ? corps.Cou : corps.Tete;
        Quaternion r = Torse();
        return Vector3.Lerp(corps.Bassin.position, cou.position, place.y) + r * new Vector3(place.x, 0f, place.z);
    }

    /// <summary>La zone la plus grave traversée après être entré ici par cette partie du tronc.</summary>
    public ZoneDuCorps Chercher(ZoneDuCorps peau, Vector3 entree, Vector3 direction)
    {
        // Seul le tronc contient des organes ; une balle dans l'épaule peut finir dans le cœur
        if (peau is not (ZoneDuCorps.Poumons or ZoneDuCorps.Ventre or ZoneDuCorps.Bassin or ZoneDuCorps.Epaule or ZoneDuCorps.Cou) || !corps.Valide) return peau;
        float profondeur = ReglagesZones.ParDefaut.formes.profondeur;
        var zone = peau;
        var (c, r) = Coeur();
        if (DistanceAuTrajet(c, entree, direction, profondeur) <= r) zone = CalculImpact.PlusGrave(zone, ZoneDuCorps.Coeur);
        var (f, q, demi) = Foie();
        // Le foie est une boule écrasée : on déforme l'espace pour en faire une boule de rayon 1
        Quaternion i = Quaternion.Inverse(q);
        Vector3 a = Diviser(i * (entree - f), demi), b = Diviser(i * (entree + direction * profondeur - f), demi);
        if (DistanceAuSegment(a, b) <= 1f) zone = CalculImpact.PlusGrave(zone, ZoneDuCorps.Foie);
        return zone;
    }

    private static Vector3 Diviser(Vector3 v, Vector3 d) => new Vector3(v.x / d.x, v.y / d.y, v.z / d.z);

    private static float DistanceAuTrajet(Vector3 centre, Vector3 depart, Vector3 direction, float longueur) =>
        Vector3.Distance(centre, depart + direction * Mathf.Clamp(Vector3.Dot(centre - depart, direction), 0f, longueur));

    // Distance de l'origine au segment ab
    private static float DistanceAuSegment(Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        return (a + ab * Mathf.Clamp01(Vector3.Dot(-a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude))).magnitude;
    }
}
