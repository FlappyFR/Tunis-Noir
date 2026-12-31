using System;
using UnityEngine;

/// <summary>
/// Enjamber, monter, se hisser (docs/DEPLACEMENT.md, partie 4). La touche de saut demande ; le jeu mesure l'obstacle et choisit le geste.
/// Le corps suit le chemin de l'animation, corrigé pour finir exactement sur le bord.
/// </summary>
[DefaultExecutionOrder(-7)]
[RequireComponent(typeof(DetecteurObstacle), typeof(GestionnaireEtats), typeof(PrisesAuBord))]
[DisallowMultipleComponent]
public class Grimper : MonoBehaviour
{
    [Header("Hauteurs (mètres)")]
    [SerializeField] private float hauteurPas = 0.6f;
    [SerializeField] private float hauteurMonter = 1f, hauteurHisser = 1.6f, hauteurAttraper = 2.4f;
    [Tooltip("Plus haut que son saut : il pose un pied contre le mur et pousse pour atteindre le bord.")] [SerializeField] private float hauteurAppuiMur = 3.3f;
    [Tooltip("Moins épais que cela : il l'enjambe.")] [SerializeField] private float epaisseurEnjamber = 0.6f;
    [Header("Durées (secondes)")]
    [SerializeField] private float dureeEnjamber = 0.6f;
    [SerializeField] private float dureeMonter = 0.7f, dureeHisser = 1.1f, dureeAttraper = 0.5f, dureeRemonter = 1.3f, dureeAppuiMur = 0.62f;
    [Header("Souffle")]
    [SerializeField] private float souffleHisser = -12f;
    [SerializeField] private float souffleAppuiMur = -18f;
    [Tooltip("Il ne passe pas par-dessus si le vide de l'autre côté est plus profond.")] [SerializeField] private float videMaximum = 3f;

    /// <summary>Un geste commence.</summary>
    public event Action<Geste> GesteGrimper;

    public bool EnCours => etat.EnCours;
    public Geste Actuel { get; private set; }
    /// <summary>L'obstacle du geste en cours, ou du dernier.</summary>
    public Bord Obstacle => bord;

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private DetecteurObstacle detecteur;
    private PrisesAuBord prises;
    private Regard regard;
    private Suspension suspension;
    private Saut saut;
    private Etat etat;
    private Bord bord;
    private readonly TrajetAuBord trajet = new TrajetAuBord();
    private readonly Vector3[] tenues = new Vector3[2];
    private readonly bool[] tenable = new bool[2];
    private MesuresClip mesures;
    private float debut, fin, vitesse, vitesseEntree, sautEnPlus, dureeTotale, yArrivee;
    private bool remonteEnsuite, enjambe, finAccroupi, avanceEnsuite;
    private Vector3 departEnjambee, arriveeEnjambee, elanEnjambee;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        detecteur = GetComponent<DetecteurObstacle>();
        prises = GetComponent<PrisesAuBord>();
        regard = GetComponent<Regard>();
        suspension = GetComponent<Suspension>();
        saut = GetComponent<Saut>();
        etat = new Etat("Grimper", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, DelaiDuHaut = 0.1f, IK = new Poids(0f, 0.4f, 1f, 0f), Fin = Finir };
    }

    /// <summary>Appui sur la touche de saut (ou décision d'un PNJ). Faux : rien à grimper, c'est un saut normal.</summary>
    public bool Demander()
    {
        if (!isActiveAndEnabled || !moteur.enabled || !moteur.AuSol || moteur.Glisse || moteur.EstAccroupi) return false;
        if (!etats.Accepte(etat)) return false;
        Vector3 vers = moteur.DirectionVoulue.sqrMagnitude > 0.01f ? moteur.DirectionVoulue.normalized : transform.forward;
        if (!detecteur.Mesurer(vers, out Bord b)) return false;
        return Choisir(b);
    }

    /// <summary>Même chose dans une direction donnée, même accroupi : sauter par-dessus son couvert.</summary>
    public bool DemanderVers(Vector3 vers) => isActiveAndEnabled && moteur.enabled && moteur.AuSol && etats.Accepte(etat) && detecteur.Mesurer(vers, out Bord b) && Choisir(b);

    private bool Choisir(in Bord b)
    {
        float h = b.hauteur;
        if (h <= moteur.Reglages.marcheMaximum || h > hauteurAppuiMur) return false;
        if (h <= hauteurMonter && b.epaisseur < epaisseurEnjamber && b.placeDerriere && b.derriere.y >= transform.position.y - videMaximum) return Enjamber(b);
        if (!b.accroupi || b.epaisseur < 0.08f) return false;
        if (h <= hauteurPas) return Monter(b, Geste.MonterPas, dureeMonter);
        if (h <= hauteurMonter) return Monter(b, Geste.Monter, dureeMonter);
        if (h <= hauteurHisser) return Monter(b, Geste.SeHisser, dureeHisser);
        if (h <= hauteurAttraper) return Attraper(b);
        // Rien au-dessus de sa tête pendant qu'il monte
        if (moteur.Rayon(transform.position + Vector3.up * 1.4f, Vector3.up, h - 0.9f, out _) || moteur.Rayon(b.point + b.normale * 0.3f + Vector3.down * 0.5f, Vector3.up, 0.9f, out _)) return false;
        return Attraper(b, true);
    }

    // ------------------------------------------------------------------
    // Les gestes
    // ------------------------------------------------------------------

    private bool Preparer(in Bord b, Geste g, float duree, float depuis, float part)
    {
        var m = corps.Catalogue.De(g)?.mesures;
        if (m == null || !m.AUnBord) return false;
        etat.Duree = duree;
        etat.PartEngagee = part;
        if (!etats.Demander(etat)) return false;
        saut.Oublier();
        (bord, mesures, debut, fin, vitesse, Actuel, dureeTotale) = (b, m, depuis, m.duree, (m.duree - depuis) / duree, g, duree);
        vitesseEntree = moteur.VitesseSol;
        remonteEnsuite = enjambe = avanceEnsuite = false;
        finAccroupi = !b.debout;
        for (int c = 0; c < 2; c++) tenable[c] = detecteur.Main(b, (c == 0 ? -1f : 1f) * prises.demiEcart, out tenues[c]);
        if (regard != null) regard.Attirer(3, b.point, 0.4f);
        GesteGrimper?.Invoke(g);
        return true;
    }

    /// <summary>Monte sur ce bord avec ce geste. Sert aussi à RattrapageBord. depuis : moment du clip où commencer.</summary>
    public bool Monter(in Bord b, Geste g, float duree, float depuis = 0f, float melange = 0.12f)
    {
        Vector3 v = moteur.Vitesse;
        if (!Preparer(b, g, duree, depuis, g == Geste.MonterPas ? 0.8f : 0.85f)) return false;
        if (g == Geste.SeHisser || g == Geste.SuspenduRemonter || g == Geste.SortieBord) moteur.Souffle.Changer(souffleHisser * CorpsMeteo.Bord(b.point));
        // Un dessus étroit : il passe de l'autre côté dans l'élan
        avanceEnsuite = b.epaisseur < 0.35f && b.placeDerriere;
        yArrivee = b.point.y;
        trajet.Commencer(transform, v, mesures, b, -b.normale, yArrivee, debut, fin, vitesse);
        corps.Jouer(g, melange, vitesse, debut);
        return true;
    }

    /// <summary>1,6 à 2,4 m : il saute, attrape le bord, puis se hisse sans s'arrêter.</summary>
    private bool Attraper(in Bord b, bool piedAuMur = false)
    {
        var g = piedAuMur ? Geste.AppuiMur : Geste.AttraperBord;
        float dureeAttraper = piedAuMur ? dureeAppuiMur : this.dureeAttraper;
        if (!Preparer(b, g, dureeAttraper + dureeRemonter, 0f, 0.9f)) return false;
        moteur.Souffle.Changer((piedAuMur ? souffleAppuiMur : souffleHisser) * CorpsMeteo.Bord(b.point));
        // Le vrai mur, là où le pied droit va pousser
        Vector3 surLeCote = b.point + b.Droite * 0.1f;
        surLeCote.y = transform.position.y + Mathf.Lerp(0.85f, 1.15f, Mathf.InverseLerp(hauteurAttraper, hauteurAppuiMur, b.hauteur));
        bool touche = moteur.Rayon(surLeCote + b.normale * 0.5f, -b.normale, 0.75f, out var mur);
        aUnAppui = piedAuMur && touche && Mathf.Abs(mur.normal.y) < 0.5f;
        appuiDuPied = mur.point;
        remonteEnsuite = true;
        vitesse = mesures.duree / dureeAttraper;
        yArrivee = Mathf.Max(transform.position.y, b.point.y - suspension.Portee);
        trajet.Commencer(transform, moteur.Vitesse, mesures, b, -b.normale, yArrivee, 0f, fin, vitesse, 0.2f);
        corps.Jouer(g, 0.1f, vitesse, 0f);
        return true;
    }
    private Vector3 appuiDuPied;
    private bool aUnAppui;
    /// <summary>Son pied pousse contre le mur, de 0 à 1.</summary>
    public float PousseeDuPied { get; private set; }

    /// <summary>Suspendu, il remonte sur le bord. elan : d'un seul mouvement, 0,5 s plus vite. g : le même geste depuis l'eau.</summary>
    public bool Remonter(in Bord b, bool elan, Geste g = Geste.SuspenduRemonter)
    {
        if (!b.accroupi) return false;
        float depuis = MomentDe(b, g);
        if (elan) depuis = Mathf.Max(depuis, 0.12f);
        return Monter(b, g, dureeRemonter * (elan ? 0.62f : 1f), depuis, g == Geste.SortieBord ? 0.25f : 0.12f);
    }

    // Moment du geste « remonter » où les pieds sont à cette distance sous le bord
    private float MomentDe(in Bord b, Geste g = Geste.SuspenduRemonter)
    {
        var m = corps.Catalogue.De(g)?.mesures;
        if (m == null) return 0f;
        float sous = b.point.y - transform.position.y, t = 0f;
        while (t < m.duree * 0.45f && m.bord.y - m.Chemin(t).y > sous) t += 1f / 60f;
        return t;
    }

    private bool Enjamber(in Bord b)
    {
        Vector3 v = moteur.Vitesse;
        if (!Preparer(b, Geste.Enjamber, dureeEnjamber, 0f, 2f)) return false; // 2 : jusqu'au sol, il ne s'arrête pas au-dessus du mur
        enjambe = true;
        tenable[1] = false; // une seule main : la gauche, l'arme reste à droite
        Vector3 vers = -b.normale;
        departEnjambee = transform.position;
        // Il garde son côté le long du mur et retombe 45 cm après
        arriveeEnjambee = transform.position + vers * (Vector3.Dot(b.point - transform.position, vers) + b.epaisseur + 0.45f + Mathf.Clamp(vitesseEntree - 2f, 0f, 4.5f) * 0.12f);
        arriveeEnjambee.y = b.derriere.y;
        float distance = Vector3.Dot(arriveeEnjambee - departEnjambee, vers);
        elanEnjambee = Vector3.ClampMagnitude(v, distance / dureeEnjamber * 1.8f);
        // Hauteur du saut : les pieds repliés sur le côté passent à 75 cm au-dessus des appuis du personnage
        sautEnPlus = Mathf.Max(0.08f, b.hauteur + 0.08f - 0.72f);
        // S'il retombe plus bas, la bosse se compte par-dessus la ligne qui joint les deux sols
        trajet.Commencer(transform, v, mesures, b, vers, arriveeEnjambee.y, 0f, fin, vitesse);
        corps.Jouer(Geste.Enjamber, 0.1f, vitesse, 0f);
        return true;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        if (!etat.EnCours) return;
        float t = Mathf.Min(fin, debut + etat.Temps * vitesse);
        if (corps.GesteEnCours == Actuel) { corps.VitesseDuGeste = 0f; corps.TempsDuGeste = Mathf.Min(t, fin - 0.0001f); }
        if (enjambe) AvancerLEnjambee(etat.Progression);
        else
        {
            var (p, r) = trajet.A(t);
            transform.SetPositionAndRotation(p, r);
            PousseeDuPied = Actuel == Geste.AppuiMur && aUnAppui ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.13f, 0.22f, t)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.44f, 0.56f, t)) : 0f;
            if (PousseeDuPied > 0f) prises.PousserDuPied(1, appuiDuPied, PousseeDuPied);
            if (Actuel == Geste.AttraperBord || Actuel == Geste.AppuiMur)
            {
                // Les pieds quittent le sol au moment de la détente
                if (t >= fin - 0.0001f && remonteEnsuite) Enchainer();
            }
        }
        Mains(t);
        prises.Mur(bord, false);
        if (etat.EnCours && etat.Progression >= 0.9999f) etats.Terminer(etat);
    }

    private void Enchainer()
    {
        remonteEnsuite = false;
        float reste = Mathf.Max(0.3f, etat.Duree - etat.Temps), depuis = MomentDe(bord);
        mesures = corps.Catalogue.De(Geste.SuspenduRemonter).mesures;
        (fin, vitesse, Actuel) = (mesures.duree, (mesures.duree - depuis) / reste, Geste.SuspenduRemonter);
        debut = depuis - etat.Temps * vitesse;
        yArrivee = bord.point.y;
        trajet.Commencer(transform, Vector3.zero, mesures, bord, -bord.normale, yArrivee, depuis, fin, vitesse, 0.2f);
        corps.Jouer(Geste.SuspenduRemonter, 0.12f, 0f, depuis);
    }

    private void AvancerLEnjambee(float u)
    {
        Vector3 vers = -bord.normale;
        float distance = Vector3.Dot(arriveeEnjambee - departEnjambee, vers), v0 = Mathf.Max(0f, Vector3.Dot(elanEnjambee, vers)) * etat.Duree, v1 = VitesseDeSortie() * etat.Duree;
        v1 = Mathf.Min(v1, distance * 2f);
        float u2 = u * u, u3 = u2 * u;
        float z = v0 * (u - 2f * u2 + u3) + distance * (3f * u2 - 2f * u3) + v1 * (u3 - u2);
        // En l'air de 12 % à 92 % du geste
        float a = Mathf.Clamp01((u - 0.12f) / 0.8f), bosse = 4f * a * (1f - a) * sautEnPlus;
        Vector3 p = departEnjambee + vers * z;
        // Le sol d'arrivée peut être plus bas ou plus haut : le changement se fait une fois l'obstacle passé
        p.y = Mathf.Lerp(departEnjambee.y, arriveeEnjambee.y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, u))) + bosse;
        transform.SetPositionAndRotation(p, Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(vers), 500f * Time.deltaTime));
    }

    private float VitesseDeSortie() => Mathf.Clamp(vitesseEntree * 0.9f, 1.6f, 5.5f);

    private void Mains(float t)
    {
        for (int c = 0; c < 2; c++)
        {
            Vector2 quand = c == 0 ? mesures.mainGauche : mesures.mainDroite;
            if (tenable[c] && quand.y > quand.x && t >= quand.x && t <= quand.y) prises.Tenir(c, tenues[c], 1f, enjambe ? 0.06f : 0.09f, enjambe ? 0.18f : 0.08f);
        }
    }

    private void Finir(bool interrompu)
    {
        corps.FinirLeGeste(interrompu ? 0.15f : 0.28f);
        if (interrompu)
        {
            // Il lâche prise : il tombe d'où il est
            if (transform.position.y < bord.point.y - 0.05f || enjambe) moteur.QuitterLeSol();
            return;
        }
        moteur.SePoser();
        Vector3 vers = transform.forward;
        if (enjambe)
        {
            moteur.ImposerVitesse(-bord.normale * VitesseDeSortie());
            corps.CalerLaPhase(0.02f);
        }
        else if (avanceEnsuite) moteur.ImposerVitesse(vers * 1.4f);
        else if (moteur.DirectionVoulue.sqrMagnitude > 0.01f) moteur.ImposerVitesse(vers * (Actuel == Geste.MonterPas ? 2.2f : 1.4f));
        if (finAccroupi && !moteur.PlaceDebout()) { moteur.AccroupiVoulu = true; moteur.ChangerHauteur(moteur.Reglages.hauteurAccroupi); }
    }

    /// <summary>20 points de dégâts ou plus : il lâche prise.</summary>
    public void LacherPrise() { if (etat.EnCours) { etats.Interrompre(etat); } }
}
