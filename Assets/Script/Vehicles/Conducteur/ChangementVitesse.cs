using UnityEngine;

/// <summary>
/// Le conducteur change de vitesse : pied gauche sur l'embrayage, main droite sur le pommeau, puis retour au volant.
/// Le rapport change tout seul dans LectureConduite ; ce geste part au même moment et ne le retarde jamais.
/// Dans un grand virage, ou si sa main est prise, il ne lâche pas le volant : le levier suit tout seul.
/// </summary>
[DefaultExecutionOrder(63)] // avant GestesHabitacle : la main droite est d'abord au levier
[RequireComponent(typeof(CorpsConducteur), typeof(MainsVolant), typeof(GestesHabitacle))]
[DisallowMultipleComponent]
public class ChangementVitesse : MonoBehaviour
{
    [Tooltip("Volant tourné de plus que ça : la main reste dessus, en degrés.")] [SerializeField] private float volantMaximum = 60f;
    [Tooltip("De l'instant du changement à la main sur le pommeau, en secondes.")] [SerializeField] private float aller = 0.15f;
    [Tooltip("Il pousse le levier à partir de cet instant.")] [SerializeField] private float pousse = 0.20f;
    [Tooltip("L'embrayage remonte à partir de cet instant.")] [SerializeField] private float relache = 0.35f;
    [Tooltip("Il garde la main sur le levier si le prochain changement arrive dans moins de tant de secondes.")] [SerializeField] private float encore = 0.8f;

    private static readonly object Pommeau = "pommeau";
    private CorpsConducteur corps;
    private MainsVolant volant;
    private GestesHabitacle gestes;
    private RegardConducteur regard;
    private Habitacle h;
    private LevierVitesse levier;
    private float debut = -10f, embrayage, demande = -10f;
    private bool aLaMain, veut;

    /// <summary>La main droite est au levier, ou y va.</summary>
    public bool AuLevier => aLaMain;
    /// <summary>Temps depuis le début du changement, en secondes.</summary>
    public float Temps => Time.time - debut;
    public LevierVitesse Levier => levier;
    /// <summary>Changements faits avec la main depuis qu'il est assis, et changements sans la main.</summary>
    public int AvecLaMain { get; private set; }
    public int SansLaMain { get; private set; }

    private void Awake()
    {
        corps = GetComponent<CorpsConducteur>();
        volant = GetComponent<MainsVolant>();
        gestes = GetComponent<GestesHabitacle>();
        regard = GetComponent<RegardConducteur>();
    }

    private void OnDisable() => Quitter();

    private void Quitter()
    {
        if (h is null) return;
        if (h != null) { h.Conduite.RapportChange -= Changer; h.PedaleEmbrayage = 0f; }
        h = null; levier = null;
        if (aLaMain) volant.Rendre(1, this);
        aLaMain = veut = gestes.ChangeDeVitesse = false;
        embrayage = 0f;
        debut = -10f;
    }

    private void Connaitre()
    {
        if (h == corps.Voiture && h != null) return;
        Quitter();
        h = corps.Voiture;
        if (h == null) return;
        h.TryGetComponent(out levier);
        h.Conduite.RapportChange += Changer;
        AvecLaMain = SansLaMain = 0;
    }

    private void Changer(int ancien, int nouveau)
    {
        debut = Time.time;
        // Il coupe le moteur, ou recule en regardant derrière : rien à faire au pommeau
        bool possible = levier != null && !corps.Libre.HasValue && !h.Conduite.FreinAMain && !Tourne && (h.Conduite.MoteurAllume || aLaMain)
                        && gestes.EnCours(1) == null && (regard == null || !regard.SeRetourne);
        veut = possible;
        demande = Time.time;
        if (possible) { levier.RetenuJusqua = Time.time + pousse; AvecLaMain++; }
        else SansLaMain++;
    }

    private void LateUpdate()
    {
        if (!corps.Assis || !corps.Conduit) { Quitter(); return; }
        Connaitre();
        if (h == null || levier == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Embrayer(dt);
        if (corps.Libre.HasValue) { if (aLaMain) Lacher(); return; }

        if (veut && !aLaMain)
        {
            if (volant.Emprunter(1, this)) aLaMain = true;
            else if (Time.time - demande > 0.12f) { veut = false; levier.RetenuJusqua = 0f; AvecLaMain--; SansLaMain++; } // l'autre main n'est pas prête : tant pis
        }
        gestes.ChangeDeVitesse = aLaMain;
        if (!aLaMain) return;
        // Un grand virage commence : la main revient au volant
        // ou il tire le frein à main : elle y va directement
        if (Tourne || h.Conduite.FreinAMain) { levier.RetenuJusqua = 0f; Lacher(); return; }
        corps.Mains[1].Viser(Pommeau, SurLePommeau(), aller, new Vector3(0.1f, 0.5f, -0.6f), 0.035f);
        corps.Coudes[1] = Vector3.zero;
        if (levier.EnPlace && Temps > relache - 0.02f && Temps > aller && !h.Conduite.ChangeraDans(encore)) Lacher();
    }

    // Il braque : ses deux mains sont sur le volant dès le début du geste, pas une fois le volant tourné
    private bool Tourne => Mathf.Abs(h.AngleVolant) > volantMaximum || Mathf.Abs(h.AngleVolant + h.VitesseVolant * 0.25f) > volantMaximum + 10f;

    /// <summary>Un choc : la main quitte le levier tout de suite.</summary>
    public void Interrompre() { if (!aLaMain) return; if (levier != null) levier.RetenuJusqua = 0f; Lacher(); }

    private void Lacher()
    {
        aLaMain = veut = gestes.ChangeDeVitesse = false;
        volant.Rendre(1, this);
    }

    // Pédale enfoncée pendant le changement, et à l'arrêt tant qu'un rapport est engagé ; elle remonte en patinant au départ
    private void Embrayer(float dt)
    {
        var c = h.Conduite;
        float v = Mathf.Abs(c.Vitesse), voulu = 0f;
        if (Temps < relache || (aLaMain && !levier.EnPlace)) voulu = 1f;
        else if (Verifie) voulu = 1f;
        else if (c.MoteurAllume && c.Rapport != 0 && v < 2.2f) voulu = c.Accelerateur > 0.05f ? Mathf.Lerp(0.55f, 0f, v / 2.2f) : v < 1.4f ? 1f : 0f;
        embrayage = Mathf.MoveTowards(embrayage, voulu, dt / (voulu > embrayage ? 0.10f : 0.16f));
        h.PedaleEmbrayage = embrayage;
    }

    /// <summary>Il vérifie le point mort avant de démarrer : pied sur l'embrayage (donné par GestesHabitacle).</summary>
    public bool Verifie { get; set; }

    /// <summary>La paume sur le pommeau, là où il est maintenant. Repère de la voiture.</summary>
    public Prise SurLePommeau()
    {
        h.Trouver(ContactVehicule.Pommeau, out var p, out var n, out var d);
        Matrix4x4 m = corps.Voiture.VersLeMonde.inverse;
        // La main coiffe la boule : creux de la paume dessus, doigts qui descendent devant
        Vector3 paume = (-m.MultiplyVector(n) + new Vector3(0.22f, 0f, -0.30f)).normalized;
        return Prise.Sur(1, m.MultiplyPoint3x4(p), paume, new Vector3(0.05f, -0.4f, 1f), 0.012f, corps.Corps.Doigts[1].LongueurPaume * 0.86f, Doigts.Levier);
    }
}
