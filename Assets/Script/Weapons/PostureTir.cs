using System;
using UnityEngine;

public enum Posture
{
    /// <summary>L'arme est baissée le long du corps. Tir impossible.</summary>
    AuRepos,
    /// <summary>L'arme est levée à la hanche.</summary>
    AuJuge,
    /// <summary>L'arme est tenue à deux mains devant les yeux.</summary>
    EnVisee,
}

public enum Mouvement { Immobile, Marche, Course, Sprint }

/// <summary>
/// Les trois postures de tir (au repos, au jugé, en visée) et les passages de l'une à l'autre.
///
/// Ne lit ni le clavier ni la souris : reçoit des ordres (Viser, LeverPourTirer...) et le mouvement du personnage.
/// ArmeAFeu lui demande si l'arme est levée ; TenueArme anime les bras d'après Niveau et ProgressionVisee.
/// </summary>
[DefaultExecutionOrder(-15)]
[DisallowMultipleComponent]
public class PostureTir : MonoBehaviour
{
    [Tooltip("Réglages utilisés. Vide = Assets/Resources/Reglages/ReglagesTir.")]
    [SerializeField] private ReglagesTir reglages;

    public ReglagesTir Reglages => reglages != null ? reglages : ReglagesTir.ParDefaut;

    /// <summary>Arme dont la mobilité règle les temps (null = mains nues).</summary>
    public FicheArme Fiche { get; private set; }
    /// <summary>Façon de se déplacer du personnage, donnée par celui qui le pilote.</summary>
    public Mouvement Mouvement { get; set; }
    /// <summary>Posture en cours. Pendant que l'arme se baisse, c'est déjà « au repos ».</summary>
    public Posture Actuelle => voulue == Posture.EnVisee && ProgressionVisee < 1f ? Posture.AuJuge : voulue;
    /// <summary>Hauteur de l'arme : 0 = baissée, 1 = levée.</summary>
    public float Niveau { get; private set; }
    /// <summary>0 = au jugé, 1 = en visée.</summary>
    public float ProgressionVisee { get; private set; }
    /// <summary>L'arme est levée : un tir peut partir tout de suite.</summary>
    public bool EstLevee => Fiche != null && voulue != Posture.AuRepos && Niveau >= 1f;
    /// <summary>Le joueur garde la visée et rien ne l'en empêche.</summary>
    public bool ViseeActive => Fiche != null && voulue == Posture.EnVisee;
    /// <summary>Le joueur garde la touche de visée et ses mains sont libres, même si l'arme n'est pas encore sortie du couvert.</summary>
    public bool VeutViser => Fiche != null && viseeDemandee && !viseeBloquee && Mouvement != Mouvement.Course && Mouvement != Mouvement.Sprint;
    /// <summary>À couvert, caché : l'arme ne passe pas en visée tant que le corps ne sort pas.</summary>
    public bool ViseeInterdite { get; set; }
    /// <summary>Temps passé au jugé sans tirer, et temps de marche sans tirer, en secondes.</summary>
    public float TempsSansTirer { get; private set; }
    public float TempsDeMarche { get; private set; }
    /// <summary>Vitesse du personnage, en proportion de sa vitesse sans arme (0,958 au jugé avec un Glock 17).</summary>
    public float MultiplicateurVitesse => Fiche == null ? 1f
        : ConversionStats.Transition(ConversionStats.VitesseAuJuge(Fiche.Mobilite), ConversionStats.VitesseEnVisee(Fiche.Mobilite),
                                     ProgressionVisee * Niveau) / 100f;

    /// <summary>La posture demandée vient de changer.</summary>
    public event Action<Posture> PostureChangee;

    private Posture voulue = Posture.AuRepos;
    private bool viseeDemandee;
    private bool viseeBloquee;
    private bool maintenue;      // recharge ou déblocage : l'arme reste levée, sans visée
    private bool tirAttendu;     // un clic est en mémoire : l'arme ne se rebaisse pas avant
    private int imageDuDebut = -1;

    /// <summary>Change d'arme : la nouvelle arrive toujours au repos. null = mains nues.</summary>
    public void Equiper(FicheArme fiche)
    {
        Fiche = fiche;
        maintenue = tirAttendu = false;
        RemettreLesCompteurs();
        Niveau = 0f;
        ProgressionVisee = 0f;
        Vouloir(Posture.AuRepos);
    }

    /// <summary>Le joueur garde (vrai) ou relâche (faux) la touche de visée.</summary>
    public void Viser(bool demande) => viseeDemandee = demande;

    /// <summary>Interdit la visée (roue des armes ouverte par exemple), même si la touche est maintenue.</summary>
    public void BloquerLaVisee(bool bloquer) => viseeBloquee = bloquer;

    /// <summary>Clic alors que l'arme est baissée (ou se baisse) : elle se lève. Sans effet en sprint.</summary>
    public void LeverPourTirer()
    {
        if (Fiche == null || Mouvement == Mouvement.Sprint) return;
        tirAttendu = true;
        RemettreLesCompteurs();
        if (voulue == Posture.AuRepos) Vouloir(VisePossible ? Posture.EnVisee : Posture.AuJuge);
    }

    /// <summary>Un coup vient de partir : les deux compteurs du retour au repos repartent de zéro.</summary>
    public void SignalerTir()
    {
        tirAttendu = false;
        RemettreLesCompteurs();
    }

    /// <summary>Le clic en mémoire est oublié.</summary>
    public void OublierLeTir() => tirAttendu = false;

    /// <summary>Recharge ou déblocage : l'arme reste levée tant que c'est vrai. À la fin, elle est au jugé, compteurs à zéro.</summary>
    public void Maintenir(bool vrai)
    {
        if (maintenue == vrai) return;
        maintenue = vrai;
        RemettreLesCompteurs();
        if (Fiche != null && Mouvement != Mouvement.Sprint) Vouloir(Posture.AuJuge);
    }

    /// <summary>Baisse l'arme tout de suite (sprint, chute, arme rangée).</summary>
    public void MettreAuRepos()
    {
        tirAttendu = false;
        RemettreLesCompteurs();
        Vouloir(Posture.AuRepos);
    }

    private bool VisePossible => viseeDemandee && !viseeBloquee && !maintenue && !ViseeInterdite
                                 && Mouvement != Mouvement.Course && Mouvement != Mouvement.Sprint;

    private void RemettreLesCompteurs() => TempsSansTirer = TempsDeMarche = 0f;

    private void Vouloir(Posture posture)
    {
        if (voulue == posture) return;
        // Le temps de lever compte à partir de maintenant, pas depuis le début de l'image
        if (voulue == Posture.AuRepos) imageDuDebut = Time.frameCount;
        voulue = posture;
        PostureChangee?.Invoke(posture);
    }

    private void OnDisable()
    {
        viseeDemandee = viseeBloquee = maintenue = tirAttendu = false;
        RemettreLesCompteurs();
        Niveau = ProgressionVisee = 0f;
        Vouloir(Posture.AuRepos);
    }

    private void Update()
    {
        if (Fiche == null) return;
        float dt = Time.deltaTime;

        // --- Ce que le joueur veut ---
        if (Mouvement == Mouvement.Sprint)
        {
            if (voulue != Posture.AuRepos) MettreAuRepos();
        }
        else if (VisePossible)
        {
            if (voulue != Posture.EnVisee) RemettreLesCompteurs();
            Vouloir(Posture.EnVisee);
        }
        else if (voulue == Posture.EnVisee)
        {
            // Visée relâchée, ou course : l'arme repasse au jugé, puis au repos selon les mêmes règles
            RemettreLesCompteurs();
            Vouloir(Posture.AuJuge);
        }

        // --- L'arme monte ou descend ---
        float leverVisee = Mathf.Max(0.001f, ConversionStats.LeverEnVisee(Fiche.Mobilite));
        float pasVisee = dt / Mathf.Max(0.001f, ConversionStats.DuJugeALaVisee(Fiche.Mobilite));
        bool premiereImage = imageDuDebut == Time.frameCount;
        switch (voulue)
        {
            case Posture.AuRepos:
                Niveau = Mathf.Max(0f, Niveau - dt / Reglages.dureeBaisser);
                if (Niveau <= 0f) ProgressionVisee = 0f;
                break;
            case Posture.EnVisee:
                if (Niveau <= 0f) ProgressionVisee = 1f; // depuis le repos, on vise directement
                else ProgressionVisee = Mathf.Min(1f, ProgressionVisee + pasVisee);
                if (!premiereImage) Niveau = Mathf.Min(1f, Niveau + dt / leverVisee);
                break;
            case Posture.AuJuge:
                ProgressionVisee = Niveau <= 0f ? 0f : Mathf.Max(0f, ProgressionVisee - pasVisee);
                if (!premiereImage) Niveau = Mathf.Min(1f, Niveau + dt / Mathf.Max(0.001f, ConversionStats.LeverAuJuge(Fiche.Mobilite)));
                break;
        }

        // --- Retour au repos ---
        if (voulue != Posture.AuJuge || Niveau < 1f || maintenue || tirAttendu) return;
        TempsSansTirer += dt;
        TempsDeMarche = Mouvement == Mouvement.Immobile ? 0f : TempsDeMarche + dt;
        if (TempsSansTirer >= Reglages.reposSansTirer || TempsDeMarche >= Reglages.reposEnMarchant) MettreAuRepos();
    }
}
