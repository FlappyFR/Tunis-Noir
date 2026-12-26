using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les armes portées, l'arme en main, et le passage de l'une à l'autre. À placer sur le Player.
///
/// Les armes sont rangées dans des cases, dans l'ordre de la roue : la case 0 est toujours « mains nues »,
/// la case 1 est la première arme (le Glock 17), etc. Une case peut être vide.
/// Chaque arme garde son chargeur, sa réserve et son enrayage quand elle est rangée.
///
/// Ajoute tout seul les autres composants du système d'armes s'ils manquent sur le personnage.
/// </summary>
[DefaultExecutionOrder(-18)]
[RequireComponent(typeof(ThirdPersonController))]
[DisallowMultipleComponent]
public class InventaireArmes : MonoBehaviour, IPorteurArme
{
    bool IPorteurArme.MaitreDeSesGestes => personnage.isActiveAndEnabled;
    float IPorteurArme.Vitesse => personnage.CurrentSpeed;
    Vector3 IPorteurArme.Direction => personnage.DirectionDeplacement;
    bool IPorteurArme.MainGauche => false;
    bool IPorteurArme.UneSeuleMain => false;

    [Tooltip("Armes portées au début du jeu, dans l'ordre des cases de la roue (la première va dans la case 1).")]
    [SerializeField] private List<FicheArme> armesDeDepart = new List<FicheArme>();
    [Tooltip("Nombre maximal d'armes portées (les mains nues ne comptent pas).")]
    [Min(1)] [SerializeField] private int armesMaximum = 7;
    [Tooltip("Distance à laquelle on peut ramasser une arme, en mètres.")]
    [SerializeField] private float distanceRamassage = 1.5f;

    /// <summary>Une arme portée.</summary>
    public class ArmePortee
    {
        public FicheArme Fiche;
        public EtatArme Etat;
        public ModeleArme Modele;
    }

    public enum EtapeChangement { Aucune, Rangement, Sortie }

    /// <summary>Nombre de cases utilisées, mains nues comprises.</summary>
    public int NombreDeCases => armes.Count + 1;
    /// <summary>Case de l'arme en main : 0 = mains nues.</summary>
    public int CaseEnMain { get; private set; }
    /// <summary>Case où l'on va quand un changement est en cours, sinon la case en main.</summary>
    public int CaseVoulue => Etape == EtapeChangement.Aucune ? CaseEnMain : caseVoulue;
    public ArmePortee EnMain => Case(CaseEnMain);
    public EtapeChangement Etape { get; private set; }
    /// <summary>Avancement de l'étape en cours, de 0 à 1.</summary>
    public float ProgressionEtape { get; private set; }
    /// <summary>Arme qu'on est en train de ranger ou de sortir (null sinon).</summary>
    public ArmePortee EnMouvement { get; private set; }
    /// <summary>Une arme est à la main (ou en train d'en sortir / d'y entrer).</summary>
    public bool ArmeSortie => aPied && (CaseEnMain != 0 || Etape != EtapeChangement.Aucune);
    /// <summary>Le personnage est debout et maître de ses mouvements (ni en voiture, ni au sol).</summary>
    public bool APied => aPied;

    public bool ArmeAPortee => armeProche != null;
    public ModeleArme ArmeProche => armeProche;
    /// <summary>Image où E a servi à ramasser une arme (pour ne pas monter en voiture en même temps).</summary>
    public int ImageDuRamassage { get; private set; } = -1;

    /// <summary>L'arme en main a changé (début ou fin d'un changement, voiture...).</summary>
    public event Action ArmeChangee;
    /// <summary>Le contenu des cases a changé (arme ramassée ou lâchée).</summary>
    public event Action ContenuChange;

    private readonly List<ArmePortee> armes = new List<ArmePortee>(); // armes[i] est dans la case i + 1 ; null = case vide
    private int caseVoulue, derniereArme;
    private float tempsEtape;
    private bool aPied = true;
    private ModeleArme armeProche;

    private ThirdPersonController personnage;
    private PlayerVehicleInteraction vehicules;
    private GestionnaireEtats etats;
    private ArmeAFeu armeAFeu;
    private PostureTir posture;
    private TenueArme tenue;

    private ReglagesTir Reglages => posture.Reglages;

    private void Awake()
    {
        personnage = GetComponent<ThirdPersonController>();
        vehicules = GetComponent<PlayerVehicleInteraction>();
        posture = Obtenir<PostureTir>();
        Obtenir<BloomEtRecul>();
        armeAFeu = Obtenir<ArmeAFeu>();
        tenue = Obtenir<TenueArme>();
        Obtenir<CommandesArmes>();
        Obtenir<RoueDesArmes>();
        Obtenir<AffichageArmes>();
        Obtenir<AimThreat>();
    }

    private T Obtenir<T>() where T : Component => TryGetComponent(out T composant) ? composant : gameObject.AddComponent<T>();

    private void Start()
    {
        foreach (var fiche in armesDeDepart)
            if (fiche != null) Ajouter(fiche, EtatArme.Neuf(fiche), null);
        // L'arme de départ est « la dernière utilisée » : un appui court la sort dès le début
        if (derniereArme == 0 && armes.Count > 0) derniereArme = 1;
    }

    /// <summary>Contenu d'une case : null pour les mains nues et pour une case vide.</summary>
    public ArmePortee Case(int numero) => numero >= 1 && numero <= armes.Count ? armes[numero - 1] : null;

    /// <summary>Vrai si on peut choisir cette case (les mains nues sont toujours disponibles).</summary>
    public bool CaseDisponible(int numero) => numero == 0 || Case(numero) != null;

    // ------------------------------------------------------------------
    // Changer d'arme
    // ------------------------------------------------------------------

    /// <summary>Prend l'arme de cette case (0 = mains nues). Renvoie faux si ça ne change rien.</summary>
    public bool Choisir(int numero)
    {
        if (!aPied || !CaseDisponible(numero) || numero == CaseVoulue) return false;
        caseVoulue = numero;
        switch (Etape)
        {
            case EtapeChangement.Aucune:
                if (CaseEnMain != 0) CommencerARanger(EnMain);
                else CommencerASortir();
                break;
            case EtapeChangement.Sortie:
                // L'arme qu'on sortait n'est plus la bonne : on la range d'abord
                CommencerARanger(EnMouvement);
                break;
            // Pendant le rangement, il suffit de changer la suite
        }
        ArmeChangee?.Invoke();
        return true;
    }

    private bool BrasLibres => etats == null && !TryGetComponent(out etats) || etats.HautLibre;

    /// <summary>Alterne entre la dernière arme utilisée et les mains nues.</summary>
    public bool Alterner()
    {
        if (CaseVoulue != 0) return Choisir(0);
        return Case(derniereArme) != null && Choisir(derniereArme);
    }

    private void CommencerARanger(ArmePortee arme)
    {
        int numero = armes.IndexOf(arme) + 1;
        if (numero > 0) derniereArme = numero;
        armeAFeu.Interrompre();         // une recharge en cours est annulée : ses balles restent dans la réserve
        armeAFeu.Equiper(null, null, null);
        CaseEnMain = 0;
        EnMouvement = arme;
        Etape = EtapeChangement.Rangement;
        tempsEtape = 0f;
        ProgressionEtape = 0f;
        if (arme != null && arme.Modele != null) arme.Modele.JouerRanger();
    }

    private void CommencerASortir()
    {
        EnMouvement = Case(caseVoulue);
        if (EnMouvement == null) { TerminerLeChangement(); return; }
        Etape = EtapeChangement.Sortie;
        tempsEtape = 0f;
        ProgressionEtape = 0f;
        if (EnMouvement.Modele != null) EnMouvement.Modele.JouerSortir();
    }

    private void TerminerLeChangement()
    {
        Etape = EtapeChangement.Aucune;
        ProgressionEtape = 0f;
        EnMouvement = null;
        CaseEnMain = CaseDisponible(caseVoulue) ? caseVoulue : 0;
        var arme = EnMain;
        if (arme != null)
        {
            derniereArme = CaseEnMain;
            armeAFeu.Equiper(arme.Fiche, arme.Etat, arme.Modele);
        }
        ArmeChangee?.Invoke();
    }

    private void Update()
    {
        MettreAJourAPied();
        AvancerLeChangement(Time.deltaTime);
        MontrerLesModeles();
        armeProche = aPied && armeAFeu != null && !posture.ViseeActive ? ChercherArmeAuSol() : null;
    }

    private void AvancerLeChangement(float dt)
    {
        if (Etape == EtapeChangement.Aucune) return;
        // Les bras sont pris (il grimpe, il nage) : l'arme sort quand ils sont de nouveau libres
        if (Etape == EtapeChangement.Sortie && tempsEtape == 0f && !BrasLibres) return;
        tempsEtape += dt;
        float duree = Etape == EtapeChangement.Rangement ? Reglages.dureeRanger : Reglages.dureeSortir;
        ProgressionEtape = duree <= 0f ? 1f : Mathf.Clamp01(tempsEtape / duree);
        if (tempsEtape < duree) return;
        if (Etape == EtapeChangement.Rangement && caseVoulue != 0) CommencerASortir();
        else TerminerLeChangement();
    }

    // En voiture ou au sol : plus de changement en cours, l'arme est au repos
    private void MettreAJourAPied()
    {
        bool maintenant = personnage.isActiveAndEnabled;
        if (maintenant == aPied) return;
        aPied = maintenant;
        if (!aPied)
        {
            armeAFeu.Interrompre();
            posture.MettreAuRepos();
            if (Etape != EtapeChangement.Aucune) TerminerLeChangement();
        }
        ArmeChangee?.Invoke();
    }

    private void MontrerLesModeles()
    {
        // En voiture, l'arme est rangée. Au sol (renversé), elle reste dans la main.
        bool enVoiture = vehicules != null && vehicules.IsInVehicle;
        foreach (var arme in armes)
        {
            if (arme == null || arme.Modele == null) continue;
            bool visible = arme == EnMain
                || (arme == EnMouvement && (Etape == EtapeChangement.Rangement ? ProgressionEtape < 0.7f : ProgressionEtape > 0.4f));
            visible &= !enVoiture;
            if (arme.Modele.gameObject.activeSelf != visible) arme.Modele.gameObject.SetActive(visible);
        }
    }

    // ------------------------------------------------------------------
    // Ramasser / lâcher
    // ------------------------------------------------------------------

    /// <summary>
    /// Ajoute une arme dans la première case libre. modele : l'objet 3D ramassé (null = créé depuis la fiche).
    /// Renvoie le numéro de la case, ou -1 si l'inventaire est plein.
    /// </summary>
    public int Ajouter(FicheArme fiche, EtatArme etat, ModeleArme modele)
    {
        int place = armes.IndexOf(null);
        if (place < 0)
        {
            if (armes.Count >= armesMaximum) return -1;
            armes.Add(null);
            place = armes.Count - 1;
        }
        if (modele == null && fiche.Modele != null) modele = Instantiate(fiche.Modele, transform.position, transform.rotation);
        if (modele != null)
        {
            modele.name = fiche.Nom;
            modele.Prendre(tenue.MainDroite, etat);
            modele.gameObject.SetActive(false);
        }
        armes[place] = new ArmePortee { Fiche = fiche, Etat = etat, Modele = modele };
        ContenuChange?.Invoke();
        return place + 1;
    }

    /// <summary>Ramasse l'arme à portée. Renvoie vrai si quelque chose a été ramassé.</summary>
    public bool Ramasser()
    {
        var modele = armeProche;
        if (!aPied || modele == null || modele.Fiche == null) return false;
        armeProche = null;

        // Même arme déjà portée : on récupère seulement ses munitions
        foreach (var portee in armes)
        {
            if (portee == null || portee.Fiche != modele.Fiche) continue;
            portee.Etat.reserve += modele.Etat.balles + modele.Etat.reserve;
            Destroy(modele.gameObject);
            ImageDuRamassage = Time.frameCount;
            ContenuChange?.Invoke();
            return true;
        }

        if (armes.IndexOf(null) < 0 && armes.Count >= armesMaximum)
        {
            // Inventaire plein : on échange avec l'arme en main
            if (EnMain == null || Etape != EtapeChangement.Aucune) return false;
            Lacher();
        }

        int place = Ajouter(modele.Fiche, modele.Etat, modele);
        ImageDuRamassage = Time.frameCount;
        Choisir(place);
        return true;
    }

    /// <summary>Lâche l'arme en main : elle tombe au sol avec ses munitions.</summary>
    public bool Lacher()
    {
        var arme = EnMain;
        if (arme == null || Etape != EtapeChangement.Aucune || !aPied) return false;
        int numero = CaseEnMain;
        armeAFeu.Equiper(null, null, null);
        armes[numero - 1] = null;
        if (derniereArme == numero)
        {
            derniereArme = 0;
            for (int i = 1; i <= armes.Count && derniereArme == 0; i++) if (Case(i) != null) derniereArme = i;
        }
        CaseEnMain = caseVoulue = 0;
        if (arme.Modele != null)
            arme.Modele.Lacher(transform.position + Vector3.up * 1.1f + transform.forward * 0.45f, transform.forward * 1.6f + Vector3.up * 1f);
        ContenuChange?.Invoke();
        ArmeChangee?.Invoke();
        return true;
    }

    private ModeleArme ChercherArmeAuSol()
    {
        ModeleArme meilleure = null;
        float plusProche = distanceRamassage;
        foreach (var arme in ModeleArme.AuSol)
        {
            Vector3 d = arme.transform.position - transform.position;
            if (d.y < -1f || d.y > 2f || arme.Fiche == null) continue;
            d.y = 0f;
            if (d.magnitude > plusProche) continue;
            meilleure = arme;
            plusProche = d.magnitude;
        }
        return meilleure;
    }
}
