using System;
using UnityEngine;

/// <summary>
/// Qui sort par ce temps, et qui rentre (docs/METEO.md, partie 3). Rien au hasard : chaque personne a un rang fixe, donc c'est toujours le même voisin têtu qu'on croise sous l'orage.
/// Personne ne disparaît : ceux qui rentrent marchent jusqu'à une sortie, et la foule baisse surtout parce que personne ne les remplace.
/// </summary>
public static class FrequentationMeteo
{
    /// <summary>Un passant vient de rentrer chez lui : qui, et si le joueur pouvait le voir (toujours faux).</summary>
    public static event Action<PedestrianAI, bool> Rentre;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Rentre = null;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Creer() => UnityEngine.Object.DontDestroyOnLoad(new GameObject("Fréquentation").AddComponent<Battement>().gameObject);

    public static float Pietons => !Meteo.Actif ? 1f : OnReste ? Mathf.Max(1f, Meteo.Etat.pietons) * ConsequencesMeteo.MondeDehors : Meteo.Etat.pietons;
    /// <summary>La première pluie depuis cinq jours, ou une longue coupure : tout le monde sort, personne ne court.</summary>
    public static bool OnReste => ConsequencesMeteo.MondeDehors > 1f;
    public static float Voitures => Meteo.Actif ? Meteo.Etat.voitures : 1f;

    /// <summary>Un temps qu'on fuit. Sous un ciel gris, il y a un peu moins de monde, mais personne ne court.</summary>
    public static bool SeGate(in EtatMeteo e) => e.pluie > 0.5f || e.poussiere > 0.3f || e.vent > 55f || e.temperature >= 36f;
    private static bool Spectaculaire(in EtatMeteo e) => e.orage || e.pluie > 50f || e.poussiere > 0.5f;

    /// <summary>Le rang de cette personne, entre 0 et 1, toujours le même. Des numéros qui se suivent se répartissent bien : dix voisins ne sont jamais tous têtus.</summary>
    public static float Rang(int nombrePersonnel) { unchecked { return ((uint)nombrePersonnel * 2654435769u) / 4294967296f; } }

    public static float DuMetier(FichePNJ f) => f.Policier ? 0.4f : f.Metier switch
    {
        Metier.Livreur or Metier.Taxi or Metier.Secours or Metier.Policier => 0.4f, Metier.Pecheur or Metier.Docker or Metier.Macon => 0.15f, _ => 0f,
    };
    public static float DeLaSituation(FichePNJ f, in EtatMeteo e) =>
        (f.Genre == TypeDePersonne.PersonneAgee && (e.orage || e.poussiere > 0.5f || e.temperature >= 36f) ? -0.2f : 0f) + (f.AvecEnfant && Spectaculaire(e) ? -0.3f : 0f);

    public static bool Sort(FichePNJ f, in EtatMeteo e) => Rang(f.NombrePersonnel) < e.pietons + DuMetier(f) + DeLaSituation(f, e);
    public static bool Sort(FichePNJ f) => !Meteo.Actif || Sort(f, Meteo.Etat);
    /// <summary>Quelqu'un qui n'est pas dans la rue pour l'instant. renfort : il ne sort que s'il y a plus de monde que d'habitude.</summary>
    public static bool Sort(int nombrePersonnel, bool renfort) => (renfort ? 1f + 0.3f * Rang(nombrePersonnel) : Rang(nombrePersonnel)) < Pietons;

    /// <summary>Ils attendent la fin de la pluie côte à côte : on se parle plus facilement, la familiarité gagnée est doublée.</summary>
    public static float Rapprochement(Familiarite.Lien l)
    {
        if (!Meteo.Actif || !SeGate(Meteo.Etat)) return 1f;
        var j = JoueurDansLaRue.Lire();
        if (!j.existe || j.enVoiture || !CarteAbri.Abrite(j.tete)) return 1f;
        foreach (var r in Reconnaissance.Tous)
            if (r.Lien == l) return (r.transform.position - j.racine.position).sqrMagnitude < 36f && CarteAbri.Abrite(r.transform.position + Vector3.up * 1.75f) ? 2f : 1f;
        return 1f;
    }

    internal static void Partir(PassantMeteo p)
    {
        Rentre?.Invoke(p.Ia, PedestrianSpawner.VuParLeJoueur(p.Ia.BodyPosition, p.transform));
        UnityEngine.Object.Destroy(p.gameObject);
    }

    // Chacun relit la météo une fois par seconde, à tour de rôle. Rien par beau temps
    [DefaultExecutionOrder(-30)]
    private class Battement : MonoBehaviour
    {
        private int suivant;
        private float reste;
        private void Update()
        {
            var tous = PedestrianAI.All;
            if (tous.Count == 0 || PassantMeteo.Occupes == 0 && !(Meteo.Actif && SeGate(Meteo.Etat))) return;
            for (reste += tous.Count * Time.deltaTime; reste >= 1f; reste--)
            {
                suivant = (suivant + 1) % tous.Count;
                var ia = tous[suivant];
                if (ia == null || ia.TryGetComponent<Reconnaissance>(out _)) continue; // les habitants ont leur propre façon de faire
                if (!ia.TryGetComponent<PassantMeteo>(out var p)) p = ia.gameObject.AddComponent<PassantMeteo>();
                p.Regarder();
            }
        }
    }
}
