using System;
using UnityEngine;

/// <summary>
/// Ce que le temps laisse par terre : humidité, eau dans les creux, sable, première pluie (docs/METEO.md, partie 4). Calculé par petits pas de temps de jeu, toujours aux mêmes instants :
/// attendre dix heures donne exactement le même sol que les laisser passer. Affiché par SolAffiche, lu par la conduite et par les gens.
/// </summary>
public static class SolMouille
{
    /// <summary>Un pas de calcul, en heures de jeu : 1,5 seconde réelle.</summary>
    public const double Pas = 0.01d;
    /// <summary>Une seconde réelle, en heures de jeu.</summary>
    public const float Seconde = 1f / 150f;

    [Serializable]
    public class Donnees
    {
        /// <summary>Numéro du dernier pas calculé. -1 : jamais.</summary>
        public long pas = -1;
        public float humidite, sable, grele;
        /// <summary>Heures de jeu depuis la dernière pluie, et heures restantes de route savonneuse.</summary>
        public float secDepuis = 24f, savon;
        /// <summary>Plus haut niveau atteint dans les creux et part déjà évaporée, en mm.</summary>
        public float plein, evapore;
    }

    public static Donnees D { get; private set; } = new Donnees();
    /// <summary>Un pas vient d'être calculé : l'heure et le temps qu'il faisait. Les inondations et les conséquences suivent le même rythme.</summary>
    public static event Action<double, EtatMeteo> APas;

    /// <summary>0 = sec, 1 = trempé, en plein air.</summary>
    public static float Humidite => Meteo.Actif ? D.humidite : 0f;
    /// <summary>Sable déposé, de 0 à 1.</summary>
    public static float Sable => Meteo.Actif ? D.sable : 0f;
    public static float Grele => Meteo.Actif ? D.grele : 0f;
    /// <summary>La première pluie après cinq jours secs fait remonter l'huile et la poussière.</summary>
    public static bool Savonneux => Meteo.Actif && D.savon > 0f && D.humidite > 0.02f;
    /// <summary>Eau sur toute la route, en mm.</summary>
    public static float EauSurLaRoute => Meteo.Actif ? NappeDe(Meteo.Etat.pluie) * D.humidite : 0f;

    public static float HumiditeA(Vector3 p) => Humidite <= 0f || CarteAbri.Abrite(p) ? 0f : Humidite;

    /// <summary>Eau dans un creux de cette profondeur, en mm : les bords sèchent d'abord, le fond en dernier.</summary>
    public static float DansUnCreux(float creux) => Meteo.Actif ? Mathf.Max(0f, Mathf.Min(creux, D.plein) - D.evapore) : 0f;

    // Tableaux de la partie 4, selon la pluie en mm/h
    private static float Table(float pluie, float a, float b, float c, float d) =>
        pluie <= 2f ? Mathf.Lerp(0f, a, pluie / 2f) : pluie <= 10f ? Mathf.Lerp(a, b, (pluie - 2f) / 8f) : pluie <= 40f ? Mathf.Lerp(b, c, (pluie - 10f) / 30f) : Mathf.Lerp(c, d, (pluie - 40f) / 40f);
    public static float NappeDe(float pluie) => Table(pluie, 0f, 1f, 3f, 5f);
    public static float NiveauDe(float pluie) => pluie < 0.1f ? 0f : Table(pluie, 5f, 15f, 40f, 60f);

    /// <summary>Ce que le soleil sèche, de 0 à 1 : ni la nuit, ni sous les nuages, ni par grand froid.</summary>
    public static float Soleil(in EtatMeteo e, float heure) => Mathf.Clamp01(e.lumiere * (1f - EtatMeteo.Passage(20f, 80f, e.nuages)) * Mathf.Clamp01(e.temperature / 12f) * EtatMeteo.Passage(6f, 8f, heure) * (1f - EtatMeteo.Passage(17.5f, 19f, heure)));
    private static long PasDe(double total) => (long)Math.Floor(total / Pas + 1e-6d);

    /// <summary>Un pas de temps, avec ce que le soleil sèche. Fonction pure : ne lit que ses arguments.</summary>
    public static void Avancer(Donnees d, in EtatMeteo e, float heures, float soleil)
    {
        float s = heures / Seconde; // secondes réelles
        if (e.pluie > 0.2f)
        {
            if (d.secDepuis >= 120f && d.savon <= 0f) d.savon = 120f * Seconde;
            d.secDepuis = 0f;
            d.humidite = Mathf.Min(1f, d.humidite + e.pluie / 10f * s / 60f);
            float niveau = NiveauDe(e.pluie), monte = e.pluie * 0.5f * s / 60f;
            float rendu = Mathf.Min(d.evapore, monte);
            d.evapore -= rendu; monte -= rendu;
            if (d.plein < niveau) d.plein = Mathf.Min(niveau, d.plein + monte);
            d.sable = Mathf.Max(0f, d.sable - e.pluie / 10f * s / 90f); // la pluie lave le sable
        }
        else
        {
            d.secDepuis += heures;
            // Quatre minutes au soleil, dix sinon. Les creux, trois fois plus lentement
            float duree = Mathf.Lerp(600f, 240f, soleil);
            d.humidite = Mathf.Max(0f, d.humidite - s / duree);
            if (d.plein > 0f) { d.evapore += d.plein * s / (3f * duree); if (d.evapore >= d.plein) d.plein = d.evapore = 0f; }
        }
        if (d.savon > 0f && d.secDepuis <= 0f) d.savon = Mathf.Max(0f, d.savon - heures);
        // Le sable se dépose en deux minutes de tempête, puis on balaie pendant une journée
        d.sable = e.poussiere > 0.3f ? Mathf.Min(1f, d.sable + e.poussiere * s / 120f) : Mathf.Max(0f, d.sable - heures / 24f);
        d.grele = Mathf.Max(0f, d.grele - s / 180f);
    }

    /// <summary>De la grêle tombe : elle couvre le sol en une vingtaine de secondes.</summary>
    public static void Greler(float heures) => D.grele = Mathf.Min(1f, D.grele + heures / Seconde / 20f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { D = new Donnees(); APas = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => EtatTelephone.Actuel.Ecrire("sol", D);
        EtatTelephone.Charge += () => D = EtatTelephone.Actuel.Lire<Donnees>("sol");
        D = EtatTelephone.Actuel.Lire<Donnees>("sol");
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Lancer() { var g = new GameObject("Sol et pluie"); UnityEngine.Object.DontDestroyOnLoad(g); g.AddComponent<Battement>(); }

    /// <summary>Un sol sec, comme neuf (essais).</summary>
    public static void Secher() => D = new Donnees { pas = PasDe(HeureJeu.Total) };

    /// <summary>Rattrape l'heure du jeu. L'ambiance d'il y a plus de quatre jours ne compte plus.</summary>
    public static void Rattraper()
    {
        long but = PasDe(HeureJeu.Total);
        if (D.pas < 0 || but < D.pas) { D.pas = but; return; }
        if (but - D.pas > 9600) { D.secDepuis += (float)((but - 9600 - D.pas) * Pas); D.pas = but - 9600; }
        while (D.pas < but)
        {
            D.pas++;
            double t = D.pas * Pas;
            var e = Meteo.A(t);
            Avancer(D, e, (float)Pas, Soleil(e, (float)(t % 24d)));
            APas?.Invoke(t, e);
        }
    }

    [DefaultExecutionOrder(-994)] // juste après la météo
    private class Battement : MonoBehaviour { private void Update() { if (Meteo.Actif) Rattraper(); } }
}
