using UnityEngine;

/// <summary>
/// Vitre fermée, la voiture est une bulle ; vitre ouverte, la ville entre (docs/LA_RUE_REAGIT.md, partie 1). Sur le joueur.
/// Calcule la présence de la ville et choisit les 8 sources qu'on entend. À pied, la ville est à pleine présence.
/// </summary>
[DefaultExecutionOrder(15)] // après SonHabitacle
[DisallowMultipleComponent]
public class VitreEtVille : MonoBehaviour
{
    private static ReglagesRue R => ReglagesRue.ParDefaut;
    public static VitreEtVille DuJoueur { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => DuJoueur = null;

    /// <summary>De 0, on n'entend rien, à 1, on y est. Un peu plus pendant le sursaut.</summary>
    public float Presence { get; private set; } = 1f;
    /// <summary>Rien au-dessus de cette fréquence, en Hz.</summary>
    public float Frequence { get; private set; } = 22000f;
    /// <summary>1, ou un peu plus pendant une seconde quand on ouvre après un long moment fermé.</summary>
    public float Sursaut { get; private set; } = 1f;
    public int Actives { get; private set; }

    private float dedans, fermeeDepuis = -1f, debutDuSursaut = -10f, prochainChoix;

    /// <summary>presenceVille = (0,12 + 0,88 × ouverture) × (1 - passage(20, 60, km/h))</summary>
    public static float PresenceDe(float ouverture, float kmh) => (R.villeFermee + (1f - R.villeFermee) * Mathf.Clamp01(ouverture)) * (1f - ReglagesRue.Passage(R.vitesseVille.x, R.vitesseVille.y, kmh));

    private void Awake() => DuJoueur = this;
    private void OnDisable() { foreach (var s in SourceVille.Toutes) s.Retenue = false; }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var j = JoueurDansLaRue.Lire();
        if (!j.existe) return;
        dedans = Mathf.MoveTowards(dedans, j.enVoiture ? 1f : 0f, dt / 0.4f);
        // Fermée depuis plus d'une minute, puis ouverte : la ville paraît plus forte, puis s'installe
        if (!j.enVoiture) fermeeDepuis = -1f;
        else if (j.vitre < 0.02f) { if (fermeeDepuis < 0f) fermeeDepuis = Time.time; }
        else if (fermeeDepuis >= 0f) { if (Time.time - fermeeDepuis > R.bulle) debutDuSursaut = Time.time; fermeeDepuis = -1f; }
        float t = Time.time - debutDuSursaut;
        Sursaut = t < 1f ? 1f + R.sursaut * Mathf.Sin(Mathf.PI * Mathf.Sqrt(Mathf.Clamp01(t))) : 1f;

        float ouvert = j.enVoiture ? j.vitre : 1f, kmh = j.enVoiture ? j.vitesse * 3.6f : 0f;
        Presence = Mathf.Lerp(1f, PresenceDe(ouvert, kmh), dedans) * Sursaut;
        Frequence = Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(SonHabitacle.Frequence(ouvert)), dedans));

        if (Time.time >= prochainChoix) { prochainChoix = Time.time + 0.25f; ciel = Climat.Maintenant; Choisir(j.tete); }
        foreach (var s in SourceVille.Toutes) if (s.Retenue || s.Joue) s.Entendre(s.Retenue ? s.Force(HeureJeu.Jour, HeureJeu.Heure, ciel.ciel, ciel.mer) : 0f, Presence, Frequence, dt);
    }
    private Releve ciel;

    // Les plus proches, comparées à leur portée : un café à 5 m passe avant un chantier à 55 m
    private void Choisir(Vector3 oreille)
    {
        var toutes = SourceVille.Toutes;
        foreach (var s in toutes) s.Retenue = false;
        Actives = 0;
        while (Actives < R.sourcesMaximum)
        {
            SourceVille choix = null;
            float mieux = 1.05f;
            foreach (var s in toutes)
            {
                if (s.Retenue) continue;
                float d = Vector3.Distance(s.transform.position, oreille) / s.Portee;
                if (d < mieux && s.Force(HeureJeu.Jour, HeureJeu.Heure, ciel.ciel, ciel.mer) > 0f) (mieux, choix) = (d, s);
            }
            if (choix == null) return;
            choix.Retenue = true;
            Actives++;
        }
    }
}
