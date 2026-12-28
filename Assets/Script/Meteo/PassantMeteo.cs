using UnityEngine;

/// <summary>
/// Un passant surpris par le temps (docs/METEO.md, partie 3). Dans l'ordre : il s'abrite à moins de 25 m, sinon il rentre par une porte ou une ruelle, sinon il continue. Les têtus et ceux qui sont déjà trempés continuent aussi.
/// Ajouté par FrequentationMeteo quand le temps se gâte. La peur, une blessure ou une conversation passent avant.
/// </summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(-25)] // avant PedestrianAI : il demande où aller
public class PassantMeteo : MonoBehaviour
{
    public enum Phase { Dehors, VaSAbriter, Abrite, Rentre, SEnVa }
    public Phase Actuelle { get; private set; }
    public PedestrianAI Ia { get; private set; }
    public PointAbri Abri { get; private set; }
    /// <summary>0 à 1.</summary>
    public float Trempe { get; private set; }
    /// <summary>Combien de passants font autre chose que se promener.</summary>
    public static int Occupes { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Occupes = 0;

    private FichePNJ fiche;
    private CorpsPNJ corps;
    private PointSortie sortie;
    private bool compte;
    private int place, etape;
    private float vu, depuis, repart, patience, prochainRegard;

    private void Awake() { Ia = GetComponent<PedestrianAI>(); fiche = FichePNJ.De(gameObject); vu = Time.time; }
    private void OnDestroy() { Passer(Phase.Dehors); if (corps != null && pas) corps.Animation.PiedPose -= Marcher; }

    private void Passer(Phase p)
    {
        if (Abri != null && p != Phase.VaSAbriter && p != Phase.Abrite) { Abri.Liberer(gameObject); Abri = null; }
        (Actuelle, depuis, etape, repart) = (p, Time.time, 0, 0f);
        bool occupe = p != Phase.Dehors || Trempe > 0f;
        if (occupe != compte) { compte = occupe; Occupes += occupe ? 1 : -1; }
    }

    /// <summary>Une fois par seconde environ : la pluie sur lui, et ce qu'il décide.</summary>
    public void Regarder()
    {
        float dt = Mathf.Min(5f, Time.time - vu);
        vu = Time.time;
        var e = Meteo.Etat;
        if (TryGetComponent<Parapluie>(out var toile) && toile.Protege) dt *= 1f - Parapluie.Protection;
        bool dessous = CarteAbri.Abrite(transform.position + Vector3.up * 1.75f);
        Trempe = Mathf.MoveTowards(Trempe, dessous || e.pluie < 0.1f ? 0f : 1f, dt * (dessous || e.pluie < 0.1f ? 1f / 120f : e.pluie / 600f));
        LaisserDesTraces();
        bool fuir = Meteo.Actif && !FrequentationMeteo.OnReste && FrequentationMeteo.SeGate(e) && !FrequentationMeteo.Sort(fiche, e) && Ia.CurrentState is PedestrianAI.State.Walking or PedestrianAI.State.Idle;
        if (TryGetComponent<CartonPareBrise>(out _)) { Passer(Phase.Dehors); return; } // il protège une voiture
        switch (Actuelle)
        {
            case Phase.Dehors:
                if (fuir && Trempe < 0.95f) Choisir();
                else Passer(Phase.Dehors);
                break;
            case Phase.VaSAbriter: if (!fuir) Passer(Phase.Dehors); break;
            case Phase.Abrite:
                // Ça se lève : ils ne repartent pas tous ensemble
                if (!fuir) { if (repart <= 0f) repart = Time.time + 1f + 9f * fiche.Hasard(31); else if (Time.time > repart) Passer(Phase.Dehors); }
                else if (Time.time - depuis > patience) Rentrer(); // ça dure trop
                break;
            case Phase.Rentre: if (!fuir && etape == 0) Passer(Phase.Dehors); break;
            case Phase.SEnVa: if (!fuir) Passer(Phase.Dehors); else if (Invisible) FrequentationMeteo.Partir(this); break;
        }
    }

    // Personne ne disparaît sous les yeux du joueur
    private bool Invisible
    {
        get
        {
            var j = JoueurDansLaRue.Lire();
            Vector3 p = transform.position;
            return (!j.existe || (j.racine.position - p).sqrMagnitude > 64f) && !PedestrianSpawner.VuParLeJoueur(p + Vector3.up * 0.2f, transform) && !PedestrianSpawner.VuParLeJoueur(p + Vector3.up, transform)
                   && !PedestrianSpawner.VuParLeJoueur(p + Vector3.up * 1.75f, transform);
        }
    }

    private void Choisir()
    {
        var a = PointAbri.PlusProche(transform.position, 25f);
        // Le sable passe sous un auvent : on rentre
        if (a != null && Meteo.Etat.poussiere < 0.3f && (place = a.Reserver(gameObject)) >= 0) { Passer(Phase.VaSAbriter); Abri = a; patience = 60f + 150f * fiche.Hasard(32); return; }
        Rentrer();
    }

    private void Rentrer()
    {
        sortie = PointSortie.PlusProche(transform.position, 90f);
        Passer(sortie != null ? Phase.Rentre : Phase.SEnVa); // sans sortie, il continue son chemin, et on ne le remplace pas
    }

    private void Update()
    {
        if (Actuelle is Phase.Dehors or Phase.SEnVa || TryGetComponent<CartonPareBrise>(out _) || ChapeauEnvole.EnCours != null && ChapeauEnvole.EnCours.gameObject == gameObject) return; // il court après son chapeau
        float vitesse = Meteo.Etat.pluie > 5f || Meteo.Etat.poussiere > 0.3f ? 3.1f : 1.9f;
        switch (Actuelle)
        {
            case Phase.VaSAbriter:
                if (Abri == null) { Passer(Phase.Dehors); break; }
                if (Ia.Aller(Abri.Place(place), vitesse, 0.3f)) Passer(Phase.Abrite);
                else if (Time.time - depuis > 40f) Rentrer(); // il n'arrive pas à passer
                break;
            case Phase.Abrite:
                if (Abri == null) { Passer(Phase.Dehors); break; }
                Ia.Aller(Abri.Place(place), 1.2f, 0.45f, Abri.transform.forward);
                // Il regarde la pluie, puis son voisin
                if (Time.time < prochainRegard) break;
                prochainRegard = Time.time + Random.Range(3f, 8f);
                if (corps == null) TryGetComponent(out corps);
                var v = Abri.Voisin(gameObject);
                if (corps != null && corps.Valide && v != null) corps.Regard.Attirer(1, v.transform.position + Vector3.up * 1.6f, Random.Range(1.5f, 3f));
                break;
            case Phase.Rentre:
                if (sortie == null) { Passer(Phase.SEnVa); break; }
                if (etape < sortie.chemin.Length) { if (sortie.chemin[etape] == null || Ia.Aller(sortie.chemin[etape].position, vitesse, 0.6f)) etape++; }
                else if (Ia.Aller(sortie.transform.position, 1.6f, 0.5f) && Invisible) { FrequentationMeteo.Partir(this); break; }
                if (Time.time - depuis > 90f) Passer(Phase.SEnVa);
                break;
        }
    }

    // ------------------------------------------------------------------
    // Ses pas mouillés, sur un sol sec : on peut le suivre jusque dans une cage d'escalier
    // ------------------------------------------------------------------

    private bool pas;
    private void LaisserDesTraces()
    {
        if (corps == null) TryGetComponent(out corps);
        if (corps == null || !corps.Valide || pas == Trempe > 0.08f) return;
        pas = !pas;
        if (pas) corps.Animation.PiedPose += Marcher; else corps.Animation.PiedPose -= Marcher;
    }
    private void Marcher(int pied)
    {
        if (!corps.Squelette.Valide) return;
        var j = corps.Squelette.Jambes[pied];
        TracesMouillees.Marcher(corps.Moteur, j.bas.position, j.pointe.position - j.bas.position, Trempe);
    }
}
