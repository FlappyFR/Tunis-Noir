using System;
using UnityEngine;

/// <summary>
/// Adrénaline et douleur d'une personne, de 0 à 100 (docs/REACTIONS_AUX_BALLES.md, partie 1). L'adrénaline retarde la douleur,
/// la douleur s'additionne à chaque balle et empêche de tenir éternellement.
/// </summary>
[DisallowMultipleComponent]
public class Adrenaline : MonoBehaviour
{
    /// <summary>Quelqu'un vient de tirer : d'où, jusqu'où on l'entend (m), et qui.</summary>
    public static event Action<Vector3, float, GameObject> CoupDeFeu;
    /// <summary>Quelqu'un vient de tomber pour de bon : KO, agonie ou mort.</summary>
    public static event Action<EtatBlesse> QuelquUnTombe;

    public static void Tirer(Vector3 place, float portee, GameObject qui) => CoupDeFeu?.Invoke(place, portee, qui);
    public static void SignalerLaChute(EtatBlesse qui) => QuelquUnTombe?.Invoke(qui);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Oublier() { CoupDeFeu = null; QuelquUnTombe = null; }

    [SerializeField, Range(0f, 100f)] private float valeur;
    [SerializeField, Range(0f, 100f)] private float douleur;

    public float Valeur { get => valeur; set => valeur = Mathf.Clamp(value, 0f, 100f); }
    public float Douleur { get => douleur; set => douleur = Mathf.Clamp(value, 0f, 100f); }
    /// <summary>Temps déjà pris par ses délais dans ce combat, en secondes.</summary>
    public float DelaiPris { get; set; }
    /// <summary>Dernier danger : coup de feu, balle, combat.</summary>
    public float DernierDanger { get; private set; } = float.NegativeInfinity;

    private float dernierCoup = float.NegativeInfinity;
    private FichePNJ fiche;

    private static ReglagesReactions.Montee R => ReglagesReactions.ParDefaut.adrenaline;

    private void OnEnable() { CoupDeFeu += Entendre; QuelquUnTombe += VoirTomber; }
    private void OnDisable() { CoupDeFeu -= Entendre; QuelquUnTombe -= VoirTomber; }

    private void Entendre(Vector3 place, float portee, GameObject qui)
    {
        if (qui == gameObject || (place - transform.position).sqrMagnitude > portee * portee) return;
        DernierDanger = Time.time;
        if (Time.time - dernierCoup < R.entreDeuxCoups) return;
        dernierCoup = Time.time;
        Valeur += R.coupDeFeu;
    }

    private void VoirTomber(EtatBlesse qui)
    {
        if (qui == null || qui.gameObject == gameObject || (qui.transform.position - transform.position).sqrMagnitude > R.distanceAmi * R.distanceAmi) return;
        DernierDanger = Time.time;
        if (fiche == null) fiche = FichePNJ.De(gameObject);
        if (fiche.Bande != 0 && FichePNJ.De(qui.gameObject).Bande == fiche.Bande) Valeur += R.ami;
    }

    /// <summary>Il entre dans le combat.</summary>
    public void EntrerDansLeCombat() { DernierDanger = Time.time; Valeur += R.combat; }

    /// <summary>Il est touché. À appeler après le calcul de sa réaction.</summary>
    public void EtreTouche(float douleurEnPlus) { DernierDanger = Time.time; Valeur += R.touche; Douleur += douleurEnPlus; }

    private void Update() => Avancer(Time.deltaTime, Time.time - DernierDanger);

    /// <summary>Fait passer le temps (appelé à chaque image, et par les essais).</summary>
    public void Avancer(float dt, float sansDanger)
    {
        Douleur -= R.baisseDeLaDouleur * dt;
        if (sansDanger < R.calme) return;
        Valeur -= R.baisse * dt;
        if (valeur <= 0f) DelaiPris = 0f; // ce combat est fini
    }

    public void RemettreANeuf() { valeur = douleur = DelaiPris = 0f; DernierDanger = dernierCoup = float.NegativeInfinity; }
}
