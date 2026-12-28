using UnityEngine;

/// <summary>
/// Le vent (docs/METEO.md, partie 2) : ses rafales, les murs qui le coupent, et l'arrivée du chéhili. Tout ce qui bat, s'envole, tombe ou pousse demande ici.
/// </summary>
public static class VentMeteo
{
    public static bool Actif { get; set; } = true;
    /// <summary>La rafale de cet instant : 0,6 à 1,3 fois la force annoncée. 1 par temps calme.</summary>
    public static float Moment { get; private set; } = 1f;
    /// <summary>Le vent en plein air à cet instant, en km/h.</summary>
    public static float Force => Meteo.Actif && Actif ? Meteo.Etat.vent * Moment : 0f;
    /// <summary>Sa vitesse et son sens, en m/s, en plein air.</summary>
    public static Vector3 Souffle => Meteo.Etat.VersOu * (Force / 3.6f);

    /// <summary>Secondes réelles avant que le mur de sable n'arrive ici ; négatif : il est passé ; infini : rien en vue.</summary>
    public static float SableDans { get; private set; } = float.PositiveInfinity;
    /// <summary>Les commerçants baissent le rideau, les gens rentrent : il arrive dans moins de deux minutes, ou il est là.</summary>
    public static bool SableArrive => SableDans < 120f;
    /// <summary>L'horizon jaunit au sud, de 0 à 1, dans les cinq minutes avant.</summary>
    public static float Annonce => SableDans <= 0f || float.IsInfinity(SableDans) ? 0f : 1f - EtatMeteo.Passage(120f, 300f, SableDans);
    /// <summary>Tout le monde a un tissu sur le visage : plus personne ne reconnaît personne.</summary>
    public static bool VisagesCouverts => Meteo.Actif && Meteo.Etat.poussiere > SeuilDuSable;
    /// <summary>Le mur est là quand la poussière atteint cette valeur.</summary>
    public const float SeuilDuSable = 0.35f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Actif = true; Moment = 1f; SableDans = float.PositiveInfinity; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => Object.DontDestroyOnLoad(new GameObject("Vent").AddComponent<Battement>().gameObject);

    /// <summary>Une houle lente, et des coups de vent par-dessus. t en secondes. De 0,6 à 1,3.</summary>
    public static float Rafale(float t) => Mathf.Lerp(0.6f, 1.3f, EtatMeteo.Passage(0.28f, 0.72f, 0.6f * Mathf.PerlinNoise(t * 0.12f, 3.7f) + 0.4f * Mathf.PerlinNoise(11.3f, t * 0.6f)));

    /// <summary>Un mur coupe le vent ici, à moins de 16 m.</summary>
    public static bool Coupe(Vector3 place) => Physics.Raycast(place, -Meteo.Etat.VersOu, 16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

    /// <summary>Dans combien de secondes le sable sera là. Cherché dans les trois heures de jeu qui viennent.</summary>
    public static float Chercher(double total)
    {
        const double Pas = 0.05d;
        if (Meteo.A(total).poussiere >= SeuilDuSable) return -1f;
        for (double h = Pas; h <= 3d; h += Pas)
        {
            if (Meteo.A(total + h).poussiere < SeuilDuSable) continue;
            double bas = h - Pas, haut = h;
            for (int i = 0; i < 6; i++) { double m = (bas + haut) * 0.5d; if (Meteo.A(total + m).poussiere < SeuilDuSable) bas = m; else haut = m; }
            return (float)(haut * 3600d / System.Math.Max(0.01d, HeureJeu.Vitesse));
        }
        return float.PositiveInfinity;
    }

    [DefaultExecutionOrder(-900)] // après Meteo, avant tout ce qui bat
    private class Battement : MonoBehaviour
    {
        private float prochain, prochainBruit, prochainChapeau;
        private void Update()
        {
            var e = Meteo.Etat;
            bool souffle = Meteo.Actif && Actif && e.vent > 25f;
            Moment = souffle ? Mathf.Lerp(1f, Rafale(Time.time), EtatMeteo.Passage(25f, 50f, e.vent)) : 1f;
            SonMeteo.VentDuMoment = Moment;
            if (Time.time >= prochain) { prochain = Time.time + 1f; SableDans = Meteo.Actif && Actif ? Chercher(HeureJeu.Total) : float.PositiveInfinity; }
            else if (SableDans > 0f && !float.IsInfinity(SableDans)) SableDans = Mathf.Max(0.01f, SableDans - Time.deltaTime);
            if (Meteo.Actif && Actif && (SableArrive || MurDeSable.Montre)) MurDeSable.Montrer(); else if (Annonce > 0f) MurDeSable.Montrer();
            if (e.poussiere > SeuilDuSable || TissuVisage.Portes > 0) TissuVisage.Distribuer(Meteo.Actif && VisagesCouverts);
            if (!souffle) return;
            if (e.vent > 30f) ReagitAuSillage.Souffler(Souffle);
            PointDeChute.Menacer(Force);
            if (Force > 45f) Entendre();
        }

        // Quelqu'un court après son chapeau ; une poubelle roule quelque part, contre le vent
        private void Entendre()
        {
            var j = JoueurDansLaRue.Lire();
            if (!j.existe) return;
            if (Time.time >= prochainChapeau) { prochainChapeau = Time.time + (ChapeauEnvole.Lancer(j.tete) ? Random.Range(60f, 140f) : 3f); }
            if (Time.time < prochainBruit) return;
            bool premier = prochainBruit <= 0f;
            prochainBruit = Time.time + Random.Range(14f, 40f);
            if (premier || SonMeteo.Interieur) return;
            Vector3 cote = Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * -Meteo.Etat.VersOu;
            SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.poubelle, j.tete + cote * Random.Range(12f, 22f) + Vector3.down * 1.4f, 4f, 45f, 0.55f * SonMeteo.Reglage, null, 1f, RangSon.Vent);
        }
    }
}
