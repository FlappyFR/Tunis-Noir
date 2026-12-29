using System;
using UnityEngine;

/// <summary>Ce que fait le nageur.</summary>
public enum PhaseNage { Aucune, Entree, Surface, Canard, Dessous }

/// <summary>
/// Patauger, nager, plonger et sortir de l'eau (docs/DEPLACEMENT.md, partie 5).
/// Déplace le corps ; PoseNage l'incline, Apnee compte l'air, EffetsEau fait les éclaboussures et les sons.
/// L'eau est épaisse : on met du temps à partir et on continue de glisser.
/// </summary>
[DefaultExecutionOrder(-5)] // après les commandes et les sauts, avant le moteur
[RequireComponent(typeof(MoteurDeplacement), typeof(GestionnaireEtats), typeof(Saut))]
[DisallowMultipleComponent]
public class Nage : MonoBehaviour
{
    [Header("Profondeurs (mètres)")]
    [Tooltip("Au-delà, il nage.")] public float seuilNage = 1.35f;
    [Tooltip("En dessous, il reprend pied.")] public float seuilPied = 1.2f;
    [Tooltip("Pieds sous la surface quand il flotte : le menton est hors de l'eau.")] public float flottaison = 1.45f;
    [SerializeField] private float sansSprint = 0.5f, profondeurPlongeon = 2f, profondeurSansDegats = 1.5f;
    [Header("Vitesses (m/s)")]
    public float surfaceLente = 0.8f;
    public float surfaceRapide = 1.5f, dessousLente = 0.9f, dessousRapide = 1.4f, verticale = 0.8f;
    [Header("Eau épaisse")]
    [SerializeField] private float acceleration = 2.5f;
    [Tooltip("Sans nager, la vitesse baisse de cette part par seconde.")] [SerializeField] private float freinage = 1.2f;
    [Tooltip("Rotation maximale, en degrés par seconde.")] [SerializeField] private float rotation = 120f;
    [Header("Souffle, par seconde")]
    [SerializeField] private float souffleLent = 2f;
    [SerializeField] private float souffleRapide = -5f;
    [Header("Bord")]
    [Tooltip("Un bord plus haut au-dessus de l'eau : il faut une échelle ou une plage.")] [SerializeField] private float bordMaximum = 0.5f;
    [Header("Entrer")]
    [Tooltip("Chute dans l'eau sans dégâts, en mètres.")] [SerializeField] private float chuteSansDegats = 10f;
    [Tooltip("Part des dégâts d'une chute dans moins de 1,5 m d'eau.")] [SerializeField] private float partEauBasse = 0.6f;

    public PhaseNage Phase { get; private set; }
    public bool EnCours => etat.EnCours;
    /// <summary>En l'air après avoir plongé d'un bord, la tête la première.</summary>
    public bool EnPlongeon => plongeon.EnCours;
    /// <summary>L'eau autour de lui, ou null.</summary>
    public ZoneEau Eau { get; private set; }
    /// <summary>Hauteur d'eau au-dessus des pieds, en mètres.</summary>
    public float Profondeur { get; private set; }
    /// <summary>Profondeur de l'eau à cet endroit, jusqu'au fond.</summary>
    public float Fond { get; private set; }
    public Vector3 Vitesse => vitesse;
    /// <summary>La tête est sous l'eau : il retient son souffle.</summary>
    public bool TeteSousLEau => etat.EnCours && (Phase == PhaseNage.Dessous || (Phase == PhaseNage.Canard && etatTemps > 0.35f) || (Phase == PhaseNage.Entree && Eau != null && Milieu.y + 0.6f < Eau.Surface));
    /// <summary>Il nage vite (crawl, ou battements sous l'eau).</summary>
    public bool Rapide { get; private set; }
    /// <summary>Il donne une direction, au lieu de se laisser glisser.</summary>
    public bool Avance { get; private set; }
    /// <summary>Angle du corps : 0 = droit, 90 = allongé sur le ventre, 180 = la tête en bas.</summary>
    public float AssietteVoulue { get; private set; }
    /// <summary>Rotation en cours, en degrés par seconde (positive vers la droite).</summary>
    public float Rotation { get; private set; }
    /// <summary>Milieu du corps (le bassin).</summary>
    public Vector3 Milieu => transform.position + Vector3.up * HauteurDuBassin;
    public const float HauteurDuBassin = 0.95f;
    /// <summary>Il vient de plonger trop essoufflé, ou tousse : il ne peut pas replonger (géré par Apnee).</summary>
    public bool PlongeeInterdite { get; set; }
    /// <summary>En l'air, il va tomber dans une eau assez profonde.</summary>
    public bool TombeDansLEau { get; private set; }

    /// <summary>Il entre dans l'eau : hauteur de la chute, en mètres (0 en marchant).</summary>
    public event Action<float> EntreeEau;
    public event Action SortieEau;
    /// <summary>La tête sort de l'eau.</summary>
    public event Action Emerge;

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private Saut saut;
    private SautAgressif agressif;
    private Sante sante;
    private Grimper grimper;
    private DetecteurObstacle detecteur;
    private MonterEchelle echelle;
    private ThirdPersonController personnage;
    private InventaireArmes inventaire;
    private Etat etat, plongeon;
    private Vector3 vitesse, voulue;
    private float montee, etatTemps, frein, lacet, decalageCamera, marcheEnVol, tempsDeVol;
    private bool rapideVoulu, dirigee, patauge, dansLEau, remonteSeul, remonteEnsuite, gardePourLaSuite, detente, touche;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        saut = GetComponent<Saut>();
        detecteur = GetComponent<DetecteurObstacle>();
        personnage = GetComponent<ThirdPersonController>();
        etat = new Etat("Nager", Priorites.EnLAir) { PiloteLeCorps = true, PrendLeHaut = true, Melange = 0.2f, IK = new Poids(0f, 0f, 1f, 0f), Fin = Finir };
        plongeon = new Etat("Plongeon", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, PartEngagee = 2f, IK = new Poids(0f, 0f, 0f, 0f), Fin = FinirLePlongeon };
    }

    private void Start()
    {
        agressif = GetComponent<SautAgressif>();
        grimper = GetComponent<Grimper>();
        echelle = GetComponent<MonterEchelle>();
        sante = GetComponent<Sante>();
        inventaire = GetComponent<InventaireArmes>();
    }

    // L'arme est rangée dès qu'il nage ou plonge
    private void RangerLArme() { if (inventaire != null && inventaire.CaseVoulue != 0) inventaire.Choisir(0); }

    private void OnDisable() { SortirDuPataugeage(); TombeDansLEau = false; }

    // ------------------------------------------------------------------
    // Ordres
    // ------------------------------------------------------------------

    /// <summary>Direction voulue dans le monde (haut et bas compris sous l'eau), de longueur 0 à 1. montee : 1 = monter, -1 = descendre. À redonner à chaque image.</summary>
    public void Diriger(Vector3 direction, bool rapide, float monter)
    {
        (voulue, rapideVoulu, montee, dirigee) = (Vector3.ClampMagnitude(direction, 1f), rapide, Mathf.Clamp(monter, -1f, 1f), true);
    }

    /// <summary>Depuis la surface : plongeon canard.</summary>
    public bool Plonger()
    {
        if (!etat.EnCours || Phase != PhaseNage.Surface || PlongeeInterdite || Fond < profondeurPlongeon - 0.1f) return false;
        Changer(PhaseNage.Canard);
        corps.Jouer(Geste.PlongeonCanard, 0.25f);
        return true;
    }

    /// <summary>Touche de saut dans l'eau : une échelle, ou un bord assez bas pour s'y hisser.</summary>
    public bool Sortir()
    {
        if (!etat.EnCours || Phase != PhaseNage.Surface) return false;
        Vector3 vers = Vector3.ProjectOnPlane(voulue, Vector3.up);
        vers = vers.sqrMagnitude > 0.04f ? vers.normalized : transform.forward;
        if (Echelle.Proche(transform.position, vers, 1.4f) is Echelle e && e != null)
        {
            gardePourLaSuite = true;
            etats.Terminer(etat);
            if (echelle.Commencer(e)) return true;
            Commencer(PhaseNage.Surface);
            return false;
        }
        if (!detecteur.Mesurer(vers, 1.35f, out var b) || !b.accroupi || b.point.y - Eau.Surface > bordMaximum) return false;
        gardePourLaSuite = true; // si Grimper prend le corps, Finir ne doit pas le faire tomber
        if (grimper.Remonter(b, false, Geste.SortieBord)) return true;
        gardePourLaSuite = false;
        return false;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (!dirigee) (voulue, rapideVoulu, montee) = (moteur.DirectionVoulue, moteur.AllureVoulue == Allure.Sprint, 0f);
        dirigee = false;
        Mesurer();
        SuivreLaCamera(dt);
        if (!moteur.enabled || !moteur.Corps.enabled) { SortirDuPataugeage(); TombeDansLEau = false; return; }
        if (plongeon.EnCours) { Voler(dt); return; }
        if (etat.EnCours) { etatTemps += dt; Nager(dt); return; }
        Patauger();
        SurveillerLEntree();
    }

    private void Mesurer()
    {
        Eau = ZoneEau.Au(transform.position);
        Profondeur = Eau != null ? Mathf.Max(0f, Eau.Surface - transform.position.y) : 0f;
        Fond = Eau != null ? Eau.Profondeur(transform.position, moteur) : 0f;
        bool dedans = Profondeur > 0.02f;
        if (dedans == dansLEau) return;
        dansLEau = dedans;
        if (!dedans) SortieEau?.Invoke();
        else if (moteur.AuSol) EntreeEau?.Invoke(0f);
    }

    // ------------------------------------------------------------------
    // Marcher dans l'eau
    // ------------------------------------------------------------------

    private void Patauger()
    {
        // Moins de 1,5 m d'eau n'arrête pas une chute, elle l'amortit seulement
        saut.PartDesDegats = Fond > 0.3f && Fond < profondeurSansDegats ? partEauBasse : 1f;
        if (Profondeur <= 0.02f || !moteur.AuSol) { if (moteur.AuSol) SortirDuPataugeage(); return; }
        patauge = true;
        moteur.FacteurMilieu = FacteurEau(Profondeur);
        moteur.SprintInterdit = Profondeur > sansSprint;
        saut.FacteurHauteur = Profondeur > sansSprint ? 0.5f : 1f;
    }

    /// <summary>Part de la vitesse normale qu'il garde en marchant dans cette profondeur d'eau.</summary>
    public static float FacteurEau(float profondeur) => 1f - 0.5f * Mathf.Clamp(profondeur, 0f, 1.3f);

    private void SortirDuPataugeage()
    {
        if (!patauge) return;
        patauge = false;
        moteur.FacteurMilieu = 1f;
        moteur.SprintInterdit = false;
        saut.FacteurHauteur = 1f;
    }

    private void SurveillerLEntree()
    {
        TombeDansLEau = false;
        if (moteur.AuSol)
        {
            if (Profondeur > seuilNage && !moteur.Pilote) { vitesse = moteur.Vitesse; Commencer(PhaseNage.Surface); }
            return;
        }
        if (moteur.Pilote) return;
        if (Eau != null && Fond >= profondeurSansDegats) { if (Profondeur > 0.15f) TomberDedans(); return; }
        // Où va-t-il tomber ?
        if (moteur.VitesseVerticale < 1f && moteur.PrevoirReception(out Vector3 sol) && ZoneEau.Au(sol) is ZoneEau z && z != null)
            TombeDansLEau = z.Surface - sol.y >= profondeurSansDegats && transform.position.y > z.Surface;
    }

    /// <summary>Dégâts d'une chute de cette hauteur dans une eau assez profonde.</summary>
    public float DegatsDansLEau(float hauteur) => hauteur <= chuteSansDegats ? 0f : 4f * (hauteur - chuteSansDegats) * (hauteur - chuteSansDegats);

    // Les pieds en avant : il s'enfonce de 0,5 à 3 m selon la hauteur
    private void TomberDedans()
    {
        float hauteur = Mathf.Max(0f, moteur.HauteurDeDepart - Eau.Surface), vy = Mathf.Min(moteur.VitesseVerticale, -0.5f);
        Vector3 v = moteur.Vitesse;
        if (agressif != null) agressif.Annuler();
        if (!Commencer(PhaseNage.Entree)) return;
        float bas = Mathf.Max(Eau.Surface - flottaison - Mathf.Lerp(0.5f, 3f, Mathf.InverseLerp(0.5f, 12f, hauteur)), Eau.Surface - Fond + 0.15f);
        vitesse = v * 0.6f + Vector3.up * vy;
        frein = -vy / Mathf.Max(0.3f, transform.position.y - bas);
        remonteSeul = true;
        corps.Jouer(Geste.SautPieds, 0.1f, 1f, 0.35f);
        Blesser(hauteur);
        EntreeEau?.Invoke(hauteur);
    }

    private void Blesser(float hauteur)
    {
        float degats = DegatsDansLEau(hauteur);
        if (degats > 0f && sante != null) sante.RecevoirDegats(degats);
    }

    // ------------------------------------------------------------------
    // Commencer et finir
    // ------------------------------------------------------------------

    private bool Commencer(PhaseNage phase)
    {
        saut.Oublier();
        // Un geste du haut ou une course ne retient pas dans l'eau
        if (etats.Corps != null && etats.Corps != etat && etats.Corps.Priorite < Priorites.SeRelever) etats.Interrompre(etats.Corps);
        if (!etats.Demander(etat)) return false;
        SortirDuPataugeage();
        RangerLArme();
        TombeDansLEau = false;
        moteur.AccroupiVoulu = false;
        moteur.QuitterLeSol();
        // Le corps allongé tient dans une boule autour du bassin ; la tête et les pieds sont surveillés à part
        moteur.Corps.stepOffset = 0f;
        moteur.Corps.height = 0.6f;
        moteur.Corps.center = Vector3.up * HauteurDuBassin;
        touche = false;
        Changer(phase);
        if (phase == PhaseNage.Surface) { AssietteVoulue = 0f; corps.Jouer(Geste.Surplace, 0.4f); }
        return true;
    }

    private void Changer(PhaseNage phase)
    {
        Phase = phase;
        etatTemps = 0f;
        remonteSeul = remonteEnsuite = false;
    }

    private void Finir(bool interrompu)
    {
        Phase = PhaseNage.Aucune;
        Rapide = Avance = false;
        Rotation = lacet = 0f;
        AssietteVoulue = 0f;
        moteur.Souffle.ParSeconde = 0f;
        moteur.Corps.stepOffset = moteur.Reglages.marcheMaximum;
        moteur.ChangerHauteur(moteur.Reglages.hauteurDebout);
        if (personnage != null && personnage.CameraPied != null) { personnage.CameraPied.SituationImposee = null; personnage.CameraPied.HauteurImposee = 0f; }
        if (gardePourLaSuite) { gardePourLaSuite = false; return; }
        if (interrompu) return; // un choc ou un corps effondré prend la suite
        corps.FinirLeGeste(0.35f);
    }

    private void ReprendrePied()
    {
        etats.Terminer(etat);
        transform.position = new Vector3(transform.position.x, Eau.Surface - Fond, transform.position.z);
        moteur.SePoser();
        moteur.ImposerVitesse(Vector3.ProjectOnPlane(vitesse, Vector3.up));
        vitesse = Vector3.zero;
    }

    // ------------------------------------------------------------------
    // Nager
    // ------------------------------------------------------------------

    private void Nager(float dt)
    {
        if (Eau == null) { moteur.QuitterLeSol(); etats.Terminer(etat); return; } // l'eau a disparu
        Vector3 avant = vitesse;
        float remonteAvant = transform.position.y;
        switch (Phase)
        {
            case PhaseNage.Entree: Senfoncer(dt); break;
            case PhaseNage.Surface: EnSurface(dt); break;
            case PhaseNage.Canard: Basculer(dt); break;
            default: SousLEau(dt); break;
        }
        if (!etat.EnCours) return;
        SEloignerDesMurs(dt);
        Vector3 pas = (avant + vitesse) * (0.5f * dt) + Eau.courant * dt;
        moteur.Pousser(pas);
        // Un mur arrête la vitesse au lieu de la garder
        if (moteur.MurTouche != Vector3.zero && Vector3.Dot(vitesse, moteur.MurTouche) < 0f) vitesse = Vector3.ProjectOnPlane(vitesse, moteur.MurTouche);
        if (Phase == PhaseNage.Surface && Fond < seuilPied) { ReprendrePied(); return; }
        moteur.ImposerVitesse(vitesse, Mathf.Min(vitesse.y, 0f));
        Gestes();
    }

    private Vector3 Aplat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private void Tourner(Vector3 vers, float maximum, float dt)
    {
        float ecart = vers.sqrMagnitude > 0.0025f ? Vector3.SignedAngle(transform.forward, vers, Vector3.up) : 0f;
        lacet = Mathf.MoveTowards(lacet, Mathf.Clamp(ecart * 4f, -maximum, maximum), maximum * 4f * dt);
        float pas = Mathf.Abs(lacet * dt) > Mathf.Abs(ecart) && Mathf.Sign(lacet) == Mathf.Sign(ecart) ? ecart : lacet * dt;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + pas, 0f);
        Rotation = pas / dt;
    }

    private void EnSurface(float dt)
    {
        Vector3 vers = Aplat(voulue);
        Avance = vers.sqrMagnitude > 0.01f;
        Rapide = Avance && rapideVoulu && moteur.Souffle.PeutSprinter;
        moteur.Souffle.ParSeconde = Rapide ? souffleRapide : souffleLent;
        Tourner(Avance ? vers : Vector3.zero, rotation, dt);
        // Il pousse dans l'axe du corps ; de travers, l'eau l'arrête vite
        Vector3 plat = Aplat(vitesse), axe = transform.forward;
        float long_ = Vector3.Dot(plat, axe);
        Vector3 travers = (plat - axe * long_) * Mathf.Exp(-3f * dt);
        float cible = Avance ? (Rapide ? surfaceRapide : surfaceLente) * vers.magnitude * Mathf.Clamp01(Vector3.Dot(axe, vers.normalized) * 1.6f - 0.2f) : 0f;
        long_ = Avance && cible >= long_ ? Mathf.MoveTowards(long_, cible, acceleration * dt) : Mathf.Max(cible, long_ * Mathf.Exp(-freinage * dt));
        // Flotter : le menton hors de l'eau, sans jamais enfoncer les pieds dans le fond
        float pieds = Mathf.Max(Eau.Surface - flottaison, Eau.Surface - Fond + 0.02f), ecart = pieds - transform.position.y;
        float vy = Mathf.Clamp(ecart * 3f, -1f, 1f);
        vitesse = axe * long_ + travers + Vector3.up * Mathf.MoveTowards(vitesse.y, vy, 8f * dt);
        AssietteVoulue = Avance || plat.magnitude > 0.45f ? 90f : 0f;
    }

    private void Basculer(float dt)
    {
        // Le buste bascule, les jambes sortent de l'eau, puis il s'enfonce
        float t = etatTemps;
        AssietteVoulue = 172f;
        Rapide = false;
        Avance = true;
        moteur.Souffle.ParSeconde = 0f;
        Tourner(Vector3.zero, rotation, dt);
        Vector3 plat = Aplat(vitesse) * Mathf.Exp(-1.6f * dt);
        float vy = t < 0.3f ? 0f : Mathf.Lerp(0f, -1.7f, (t - 0.3f) / 0.45f);
        if (Milieu.y - 1.15f < Eau.Surface - Fond) vy = Mathf.Max(vy, -0.2f); // le fond est tout près
        vitesse = plat + Vector3.up * Mathf.MoveTowards(vitesse.y, vy, 6f * dt);
        if (t >= 1f) { Changer(PhaseNage.Dessous); }
    }

    private void Senfoncer(float dt)
    {
        AssietteVoulue = 0f;
        moteur.Souffle.ParSeconde = 0f;
        vitesse.y *= Mathf.Exp(-frein * dt);
        Vector3 plat = Aplat(vitesse) * Mathf.Exp(-2.5f * dt);
        vitesse = plat + Vector3.up * vitesse.y;
        Tourner(Vector3.zero, rotation, dt);
        if (vitesse.y > -0.45f) { Changer(PhaseNage.Dessous); remonteSeul = true; }
    }

    private void SousLEau(float dt)
    {
        Vector3 vers = voulue + Vector3.up * montee;
        bool ordre = vers.sqrMagnitude > 0.01f;
        if (ordre) remonteSeul = remonteEnsuite = false;
        // Après un plongeon, il file sur son élan, puis se laisse remonter
        else if (remonteEnsuite && vitesse.magnitude < 0.55f) (remonteEnsuite, remonteSeul) = (false, true);
        if (remonteSeul) vers = Vector3.up;
        bool vertical = Aplat(vers).sqrMagnitude < 0.02f;
        Avance = ordre || remonteSeul;
        Rapide = ordre && rapideVoulu && !vertical && moteur.Souffle.PeutSprinter;
        moteur.Souffle.ParSeconde = Rapide ? souffleRapide : 0f; // sous l'eau, il ne reprend pas son souffle
        Tourner(vertical ? Vector3.zero : Aplat(vers), rotation, dt);

        Vector3 but = Vector3.zero;
        if (Avance)
        {
            Vector3 d = vers.normalized;
            float v = vertical ? verticale : (Rapide ? dessousRapide : dessousLente) * Mathf.Clamp01(vers.magnitude);
            // Le temps de s'orienter, il avance moins
            float face = vertical ? 1f : Mathf.Clamp01(Vector3.Dot(transform.forward, Aplat(d).normalized) * 1.4f);
            but = d * (v * face);
            if (remonteSeul) AssietteVoulue = 0f;
            else AssietteVoulue = Mathf.Clamp(90f - Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg, 8f, 172f);
        }
        else if (vitesse.magnitude < 0.4f)
            // À l'arrêt : presque droit, ou allongé près du fond pour ne pas y planter les pieds
            AssietteVoulue = Mathf.Lerp(80f, 16f, Mathf.InverseLerp(0.4f, 1.1f, Milieu.y - (Eau.Surface - Fond) - 0.1f));

        float force = vitesse.magnitude;
        if (Avance && force <= but.magnitude + 0.05f) vitesse = Vector3.MoveTowards(vitesse, but, acceleration * dt);
        else
        {
            // Il glisse : plus il va vite, plus l'eau le freine, et le corps guide la trajectoire
            Vector3 axe = Axe(corpsIncline);
            Vector3 sens = force > 0.6f ? Vector3.Slerp(vitesse / force, axe, Mathf.Clamp01(3f * dt)) : force > 0.001f ? vitesse / force : axe;
            force = force * Mathf.Exp(-freinage * dt) - (force > 1.5f ? 0.45f * force * force * dt : 0f);
            vitesse = sens * Mathf.Max(0f, force);
            if (Avance) vitesse = Vector3.MoveTowards(vitesse, but, acceleration * dt);
        }
        // Le bassin ne descend pas dans le fond
        float haut = Eau.Surface - flottaison;
        if (transform.position.y >= haut - 0.04f && etatTemps > 0.4f && vitesse.y > -0.05f && (Avance ? vers.y > -0.15f : true)) Emerger();
        else if (transform.position.y > haut && vitesse.y > 0f) vitesse.y *= Mathf.Exp(-6f * dt);
    }

    private void Emerger()
    {
        Changer(PhaseNage.Surface);
        Emerge?.Invoke();
    }

    /// <summary>Inclinaison réelle du corps, donnée par PoseNage.</summary>
    public float CorpsIncline { set => corpsIncline = value; }
    private float corpsIncline;

    /// <summary>Direction de la tête, pour cette inclinaison.</summary>
    public Vector3 Axe(float assiette) => Quaternion.AngleAxis(assiette, transform.right) * Vector3.up;

    /// <summary>Une main repousse doucement le corps d'un mur ou du fond.</summary>
    public void Repousser(Vector3 normale) => vitesse += normale * 0.25f;

    // La tête et les pieds dépassent de la boule qui touche les murs : ils sont surveillés à part
    private void SEloignerDesMurs(float dt)
    {
        if (corpsIncline < 30f) return;
        Vector3 axe = Axe(corpsIncline), milieu = Milieu + Vector3.up * (Phase == PhaseNage.Surface ? 0.25f : 0f), correction = Vector3.zero;
        for (int s = 0; s < 2; s++)
        {
            Vector3 d = s == 0 ? axe : -axe;
            float portee = s == 0 ? 0.92f : 0.85f;
            if (!moteur.Sphere(milieu, 0.13f, d, portee, out var h)) continue;
            Vector3 n = h.normal;
            if (Vector3.Dot(vitesse, n) < 0f) vitesse = Vector3.ProjectOnPlane(vitesse, n);
            correction += n * Mathf.Min((portee - h.distance) * 4f, 1.4f);
        }
        if (correction != Vector3.zero) moteur.Pousser(correction * dt);
    }

    // ------------------------------------------------------------------
    // Gestes
    // ------------------------------------------------------------------

    private void Gestes()
    {
        float v = vitesse.magnitude;
        if (Phase == PhaseNage.Surface)
        {
            var g = Avance && Aplat(vitesse).magnitude > 0.12f || Aplat(vitesse).magnitude > 0.45f ? Rapide ? Geste.Crawl : Geste.Brasse : Geste.Surplace;
            float voulu = g == Geste.Crawl ? 1.35f * Mathf.Clamp(v / surfaceRapide, 0.6f, 1.1f) : g == Geste.Brasse ? Mathf.Clamp(v / surfaceLente, 0.6f, 1.15f) : 1f;
            Jouer(g, 0.5f, voulu);
            return;
        }
        if (Phase != PhaseNage.Dessous) return;
        if (Etouffe) { Jouer(Geste.ManqueAir, 0.35f, 1f); return; }
        if (remonteSeul) { Jouer(Geste.SurplaceDessous, 0.4f, 1.6f); return; }
        if (Avance && Aplat(voulue).sqrMagnitude < 0.02f && montee > 0f && corpsIncline < 40f) { Jouer(Geste.SurplaceDessous, 0.4f, 1.7f); return; }
        if (Avance) { Jouer(Rapide ? Geste.NageRapide : Geste.NageLente, 0.4f, Rapide ? 1.5f : 1f); return; }
        if (v < 0.4f) { Jouer(Geste.SurplaceDessous, 0.6f, 1f); return; }
        // Il glisse, les bras devant : la brasse finit son geste puis s'arrête allongée
        if (corps.GesteEnCours == Geste.NageLente) corps.VitesseDuGeste = corps.TempsDuGeste > 0.78f && corps.TempsDuGeste < 0.95f ? 0f : 1f;
        else if (corps.GesteEnCours != Geste.PlongeonTete && corps.GesteEnCours != Geste.PlongeonCanard && corps.GesteEnCours != Geste.NageRapide) Jouer(Geste.NageLente, 0.4f, 0f, 0.86f);
        else if (corps.GesteEnCours == Geste.NageRapide) corps.VitesseDuGeste = 0.5f;
    }

    /// <summary>Il n'a presque plus d'air : ses gestes se désordonnent (réglé par Apnee).</summary>
    public bool Etouffe { get; set; }

    private void Jouer(Geste g, float melange, float vitesseDuGeste, float debut = 0f)
    {
        if (corps.GesteEnCours != g) corps.Jouer(g, melange, vitesseDuGeste, debut);
        else corps.VitesseDuGeste = Mathf.MoveTowards(corps.VitesseDuGeste, vitesseDuGeste, 2f * Time.deltaTime);
    }

    // ------------------------------------------------------------------
    // Plongeon depuis un bord
    // ------------------------------------------------------------------

    private const float dureeDetente = 0.2f;

    /// <summary>Touche de saut au trot ou en sprint : s'il doit tomber dans au moins 2 m d'eau, il plonge la tête la première.</summary>
    public bool DemanderPlongeon()
    {
        if (!isActiveAndEnabled || !moteur.AuSol || moteur.EstAccroupi || moteur.VitesseSol < 2.4f || Profondeur > 0.3f || Vector3.Angle(moteur.Vitesse, transform.forward) > 40f) return false;
        if (!Tombe(transform.position + moteur.Vitesse * dureeDetente, moteur.Vitesse, Impulsion, out var z, out Vector3 la) || z.Profondeur(la, moteur) < profondeurPlongeon) return false;
        // La place de s'allonger devant : pas de mur juste après
        if (moteur.Rayon(new Vector3(la.x, z.Surface - 0.4f, la.z), transform.forward, 1.6f, out _)) return false;
        Vector3 v = moteur.Vitesse;
        if (!etats.Demander(plongeon)) return false;
        RangerLArme();
        vitesse = v;
        detente = true;
        tempsDeVol = 0f;
        saut.Oublier();
        moteur.Souffle.Changer(moteur.Reglages.souffleSaut);
        corps.Jouer(Geste.PlongeonTete, 0.12f);
        AssietteVoulue = 14f;
        return true;
    }

    private float Impulsion => Mathf.Sqrt(2f * moteur.Reglages.gravite * 0.45f);

    // Suit la courbe du saut : arrive-t-il sur l'eau avant de toucher autre chose ?
    private bool Tombe(Vector3 p, Vector3 v, float vy, out ZoneEau zone, out Vector3 la)
    {
        zone = null;
        la = p;
        p += Vector3.up * 0.35f;
        for (float t = 0f; t < 3f; t += 0.03f)
        {
            Vector3 d = v * 0.03f + Vector3.up * (vy * 0.03f);
            vy -= moteur.Reglages.gravite * 0.03f;
            if (moteur.Rayon(p, d.normalized, d.magnitude, out _)) return false;
            p += d;
            zone = ZoneEau.Au(p);
            if (zone != null) { la = p; return true; }
        }
        return false;
    }

    private void Voler(float dt)
    {
        tempsDeVol += dt;
        if (detente)
        {
            moteur.AvancerAuSol(vitesse * dt);
            AssietteVoulue = Mathf.Lerp(14f, 40f, tempsDeVol / dureeDetente);
            if (tempsDeVol < dureeDetente && moteur.AuSol) return;
            detente = false;
            float depart = transform.position.y;
            moteur.QuitterLeSol();
            marcheEnVol = depart;
            vitesse += Vector3.up * Impulsion;
            return;
        }
        float vy = vitesse.y;
        vitesse.y = Mathf.Max(vy - moteur.Reglages.gravite * dt, -moteur.Reglages.vitesseChuteMaximum);
        marcheEnVol = Mathf.Max(marcheEnVol, transform.position.y);
        var contacts = moteur.Pousser(Aplat(vitesse) * dt + Vector3.up * ((vy + vitesse.y) * 0.5f * dt));
        // Le corps suit sa trajectoire : il se tend vers l'avant, puis pique
        float pente = 90f + Mathf.Atan2(-vitesse.y, Aplat(vitesse).magnitude) * Mathf.Rad2Deg;
        AssietteVoulue = Mathf.Clamp(pente + 12f, 50f, 165f);
        if ((contacts & CollisionFlags.Below) != 0 || tempsDeVol > 4f) { etats.Interrompre(plongeon); return; } // raté : il retombe sur le bord
        var z = ZoneEau.Au(transform.position + Vector3.up * HauteurDuBassin, 0.35f);
        Vector3 mains = Milieu + Axe(corpsIncline) * 1.05f;
        if (!touche && ZoneEau.Au(mains) != null) { touche = true; EntreeEau?.Invoke(Mathf.Max(0f, marcheEnVol - ZoneEau.Au(mains).Surface)); }
        if (z == null || Milieu.y > z.Surface - 0.05f) return;
        // Le bassin est entré : il file sous l'eau
        Vector3 v = vitesse;
        float hauteur = Mathf.Max(0f, marcheEnVol - z.Surface), incline = corpsIncline;
        gardePourLaSuite = true;
        Eau = z;
        dansLEau = true;
        etats.Terminer(plongeon);
        Mesurer();
        if (!Commencer(PhaseNage.Dessous)) return;
        remonteEnsuite = true;
        vitesse = v * 0.85f;
        AssietteVoulue = Mathf.Min(incline, 128f);
        Blesser(hauteur);
    }

    private void FinirLePlongeon(bool interrompu)
    {
        touche = false;
        AssietteVoulue = 0f;
        if (gardePourLaSuite) { gardePourLaSuite = false; return; }
        moteur.QuitterLeSol();
        moteur.ImposerVitesse(Aplat(vitesse) * 0.6f, Mathf.Min(0f, vitesse.y));
        corps.FinirLeGeste(0.2f);
    }

    // ------------------------------------------------------------------
    // Caméra
    // ------------------------------------------------------------------

    private void SuivreLaCamera(float dt)
    {
        if (personnage == null) return;
        bool nage = etat.EnCours;
        decalageCamera = Mathf.MoveTowards(decalageCamera, nage ? HauteurDuBassin : 0f, 2.2f * dt);
        personnage.DecalageCamera = Vector3.up * decalageCamera;
        var vue = personnage.CameraPied;
        if (vue == null || !nage) return;
        bool dessous = TeteSousLEau;
        vue.SituationImposee = dessous ? SituationCamera.SousLEau : SituationCamera.Nage;
        // Le point suivi est 60 cm au-dessus de l'eau en surface, 60 cm au-dessus du corps en dessous
        vue.HauteurImposee = dessous ? 0f : Mathf.Max(0.3f, Eau != null ? Eau.Surface + 0.6f - Milieu.y : 1.1f);
    }
}
