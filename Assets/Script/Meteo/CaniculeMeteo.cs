using UnityEngine;

/// <summary>La canicule (docs/METEO.md, partie 2) : les gens nerveux, le courant qui saute l'après-midi, l'eau qui manque dans les quartiers mal entretenus, les rideaux à demi baissés.</summary>
public static class CaniculeMeteo
{
    public const float ChanceDePanne = 0.25f, DrainageSansEau = 35f;
    public static bool EnCours => Meteo.Actif && Meteo.Etat.ciel == Ciel.Canicule;
    /// <summary>S'ajoute au tempérament de tout le monde, de 11 h à 17 h.</summary>
    public static float Nerfs => EnCours && HeureJeu.Heure is >= 11f and < 17f ? 0.15f : 0f;
    public static bool MiClos => Nerfs > 0f;
    /// <summary>Rien ne sort du robinet dans ce quartier, de 10 h à 20 h.</summary>
    public static bool EauCoupee(string quartier) => EnCours && HeureJeu.Heure is >= 10f and < 20f && Quartier.DrainageDe(quartier) < DrainageSansEau;

    /// <summary>La panne de ce jour dans ce quartier : une chance sur quatre, entre 14 h et 18 h. debut : voir HeureJeu.Total ; minutes : réelles.</summary>
    public static bool Panne(int jour, string quartier, out double debut, out float minutes)
    {
        debut = jour * 24d + 14d + 4d * Hasard.De("canicule quand " + quartier, jour);
        minutes = 2f + 4f * Hasard.De("canicule duree " + quartier, jour);
        return Hasard.De("canicule panne " + quartier, jour) < ChanceDePanne;
    }

    /// <summary>Prévoit les pannes de cette journée. Rien n'est prévu deux fois, même après un rechargement. Renvoie leur nombre.</summary>
    public static int Prevoir(int jour)
    {
        int n = 0;
        var tous = new System.Collections.Generic.List<string>(Quartier.Noms); if (!tous.Contains(Quartier.Ailleurs)) tous.Add(Quartier.Ailleurs);
        foreach (var q in tous)
        {
            if (!Panne(jour, q, out double debut, out float minutes) || debut + minutes * 60d / 150d <= HeureJeu.Total) continue;
            bool deja = false; foreach (var p in ReseauElectrique.Pannes) deja |= p.quartier == q && System.Math.Abs(p.de - debut) < 0.001d;
            if (!deja) { ReseauElectrique.Couper(q, debut, minutes, "trop de climatiseurs").cote = -1; n++; } // toujours du même côté de l'avenue
        }
        return n;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => Object.DontDestroyOnLoad(new GameObject("Canicule").AddComponent<Veille>().gameObject);
    private class Veille : MonoBehaviour
    {
        private int vu = int.MinValue;
        private float prochain;
        private void Update()
        {
            if (Time.time < prochain) return;
            prochain = Time.time + 2f;
            if (!EnCours || Meteo.Verrouillee || HeureJeu.Jour == vu || HeureJeu.Heure is < 8f or >= 19f) return;
            vu = HeureJeu.Jour; Prevoir(vu);
        }
    }
}
