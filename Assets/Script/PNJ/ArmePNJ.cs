using System;
using UnityEngine;

/// <summary>
/// L'arme d'un PNJ. Il la sort, la lève, vise et tire avec les mêmes composants que le joueur : PostureTir, BloomEtRecul, ArmeAFeu et TenueArme.
/// Le script qui le dirige (CombattantPNJ) donne une cible et des ordres ; celui-ci s'occupe des mains et des yeux.
/// Blessé au bras, il peut lâcher son arme, puis tirer de l'autre main.
/// </summary>
[DefaultExecutionOrder(-18)]
[RequireComponent(typeof(CorpsPNJ))]
[DisallowMultipleComponent]
public class ArmePNJ : MonoBehaviour, IPorteurArme
{
    [Tooltip("Arme portée au départ. Vide = aucune.")] [SerializeField] private FicheArme arme = null;
    [Tooltip("Deuxième arme, sortie de l'autre main s'il perd la première. Vide = aucune.")] [SerializeField] private FicheArme deuxiemeArme = null;
    [Tooltip("Il commence avec l'arme déjà en main.")] [SerializeField] private bool dejaSortie = false;

    public InventaireArmes.ArmePortee EnMain { get; private set; }
    public InventaireArmes.ArmePortee EnMouvement { get; private set; }
    public InventaireArmes.EtapeChangement Etape { get; private set; }
    public float ProgressionEtape { get; private set; }
    public bool MaitreDeSesGestes => corps.Debout && corps.Etats.HautLibre || PeutTirerAuSol;
    public float Vitesse => corps.Moteur.VitesseSol;
    public Vector3 Direction => corps.Moteur.DirectionVoulue;
    public bool MainGauche { get; private set; }
    public bool UneSeuleMain { get; private set; }

    /// <summary>Assis ou couché, il tient encore son arme et peut tirer.</summary>
    public bool PeutTirerAuSol { get; set; }

    /// <summary>L'arme portée, en main ou rangée.</summary>
    public InventaireArmes.ArmePortee Portee { get; private set; }
    public InventaireArmes.ArmePortee Deuxieme { get; private set; }
    public bool EstArme => Portee != null;
    public bool EstSortie => EnMain != null;
    /// <summary>L'arme qu'il vient de perdre, tant qu'elle est au sol.</summary>
    public ModeleArme Perdue { get; private set; }

    public ArmeAFeu Tir { get; private set; }
    public PostureTir Posture { get; private set; }
    public BloomEtRecul Bloom { get; private set; }

    /// <summary>Ce qu'il vise. Vide = devant lui.</summary>
    public Vector3? Cible { get; set; }

    /// <summary>L'arme vient de quitter sa main (lâchée, arrachée).</summary>
    public event Action<ModeleArme> ArmeLachee;

    private CorpsPNJ corps;
    private TenueArme tenue;
    private Transform oeil; // les yeux : c'est de là que part la visée
    private float tempsEtape;

    private void Awake() => corps = GetComponent<CorpsPNJ>();

    private void Start()
    {
        if (arme != null && Portee == null) Donner(arme);
        if (deuxiemeArme != null && Deuxieme == null) Deuxieme = Fabriquer(deuxiemeArme, null, null);
        if (dejaSortie && Portee != null) PrendreEnMain(Portee);
    }

    private T Composant<T>() where T : Component => TryGetComponent<T>(out var c) ? c : gameObject.AddComponent<T>();

    private void Preparer()
    {
        if (Tir != null) return;
        Posture = Composant<PostureTir>();
        Bloom = Composant<BloomEtRecul>();
        Tir = Composant<ArmeAFeu>();
        tenue = Composant<TenueArme>();
        oeil = new GameObject("Regard (visée)").transform;
        oeil.SetParent(transform, false);
        oeil.localPosition = new Vector3(0f, 1.62f, 0.08f);
        Tir.Regard = oeil;
        Tir.tirageEnrayage = null;
    }

    // ------------------------------------------------------------------
    // Avoir une arme
    // ------------------------------------------------------------------

    /// <summary>Lui donne une arme, rangée à la ceinture.</summary>
    public void Donner(FicheArme fiche, EtatArme etat = null) => Portee = Fabriquer(fiche, etat, null);
    public void DonnerLaDeuxieme(FicheArme fiche, EtatArme etat = null) => Deuxieme = Fabriquer(fiche, etat, null);

    /// <summary>Il laisse sa deuxième arme chez lui.</summary>
    public void RetirerLaDeuxieme()
    {
        if (Deuxieme == null || EnMain == Deuxieme || EnMouvement == Deuxieme) return;
        if (Deuxieme.Modele != null) Destroy(Deuxieme.Modele.gameObject);
        Deuxieme = null;
    }

    private InventaireArmes.ArmePortee Fabriquer(FicheArme fiche, EtatArme etat, ModeleArme modele)
    {
        Preparer();
        etat ??= EtatArme.Neuf(fiche);
        if (modele == null && fiche.Modele != null) modele = Instantiate(fiche.Modele, transform.position, transform.rotation);
        if (modele != null)
        {
            modele.name = fiche.Nom;
            modele.Prendre(tenue.MainDroite, etat);
            modele.gameObject.SetActive(false);
        }
        return new InventaireArmes.ArmePortee { Fiche = fiche, Etat = etat, Modele = modele };
    }

    /// <summary>Sort l'arme de son étui.</summary>
    public bool Sortir()
    {
        if (Portee == null || EnMain != null || Etape != InventaireArmes.EtapeChangement.Aucune || !MaitreDeSesGestes) return false;
        (EnMouvement, Etape, tempsEtape, ProgressionEtape) = (Portee, InventaireArmes.EtapeChangement.Sortie, 0f, 0f);
        if (Portee.Modele != null) Portee.Modele.JouerSortir();
        return true;
    }

    public bool Ranger()
    {
        if (EnMain == null || Etape != InventaireArmes.EtapeChangement.Aucune) return false;
        (EnMouvement, Etape, tempsEtape, ProgressionEtape) = (EnMain, InventaireArmes.EtapeChangement.Rangement, 0f, 0f);
        EnMain = null;
        Tir.Interrompre();
        Tir.Equiper(null, null, null);
        if (EnMouvement.Modele != null) EnMouvement.Modele.JouerRanger();
        return true;
    }

    private void PrendreEnMain(InventaireArmes.ArmePortee a)
    {
        (EnMain, EnMouvement, Etape, ProgressionEtape) = (a, null, InventaireArmes.EtapeChangement.Aucune, 0f);
        if (a.Modele != null) a.Modele.gameObject.SetActive(true);
        Tir.Equiper(a.Fiche, a.Etat, a.Modele);
        AppliquerLaGene();
    }

    // ------------------------------------------------------------------
    // Perdre et reprendre son arme
    // ------------------------------------------------------------------

    /// <summary>L'arme quitte sa main et tombe un peu plus loin, avec ses balles. Aucun coup ne part.</summary>
    public ModeleArme Lacher(Vector3 vitesse)
    {
        var a = EnMain ?? (Etape == InventaireArmes.EtapeChangement.Sortie ? EnMouvement : null);
        if (a == null) return null;
        Tir.Interrompre();
        Tir.Equiper(null, null, null);
        (EnMain, EnMouvement, Etape, ProgressionEtape) = (null, null, InventaireArmes.EtapeChangement.Aucune, 0f);
        if (Portee == a) Portee = null;
        Cible = null;
        var modele = a.Modele;
        if (modele == null) return null;
        modele.gameObject.SetActive(true);
        modele.Lacher(modele.transform.position, vitesse);
        Perdue = modele;
        ArmeLachee?.Invoke(modele);
        return modele;
    }

    /// <summary>Ramasse cette arme et la garde en main.</summary>
    public bool Reprendre(ModeleArme modele)
    {
        if (modele == null || modele.EstTenue || modele.Fiche == null || EnMain != null) return false;
        Portee = Fabriquer(modele.Fiche, modele.Etat, modele);
        if (Perdue == modele) Perdue = null;
        PrendreEnMain(Portee);
        return true;
    }

    /// <summary>Sort sa deuxième arme, de la main encore valide.</summary>
    public bool SortirLaDeuxieme()
    {
        if (Deuxieme == null || EnMain != null) return false;
        if (Portee == null) (Portee, Deuxieme) = (Deuxieme, null);
        return Sortir();
    }

    private bool droiteBlessee, gaucheBlessee;

    /// <summary>Ses bras blessés : l'arme passe dans l'autre main, ou n'est plus tenue du tout.</summary>
    public void Blesser(bool droite, bool gauche)
    {
        (droiteBlessee, gaucheBlessee) = (droite, gauche);
        bool main = droite && !gauche;
        if (main != MainGauche && EnMain == null)
        {
            MainGauche = main;
            // L'arme rangée suit la main qui la sortira
            foreach (var a in new[] { Portee, Deuxieme }) if (a != null && a.Modele != null && a.Modele.EstTenue) a.Modele.transform.SetParent(corps.Squelette.Bras[main ? 0 : 1].bas, true);
        }
        AppliquerLaGene();
    }

    /// <summary>Son autre main sert à autre chose : elle presse une plaie.</summary>
    public bool MainPrise { get => mainPrise; set { if (mainPrise == value) return; mainPrise = value; AppliquerLaGene(); } }
    private bool mainPrise;

    /// <summary>Les deux bras sont blessés : il ne peut plus se servir d'une arme.</summary>
    public bool PlusDeBras => droiteBlessee && gaucheBlessee;

    /// <summary>Gêne en plus, donnée par la douleur : 1 = aucune.</summary>
    public float GeneDuBloom { get => geneDuBloom; set { geneDuBloom = value; AppliquerLaGene(); } }
    private float geneDuBloom = 1f;

    private void AppliquerLaGene()
    {
        if (Tir == null) return;
        var t = ReglagesZones.ParDefaut.bras;
        float bloom = 1f, recharge = 1f;
        UneSeuleMain = droiteBlessee || gaucheBlessee || mainPrise;
        if (MainGauche) (bloom, recharge) = (t.bloomMauvaiseMain, t.rechargeMauvaiseMain);
        // L'autre bras ne gêne que pour une arme à deux mains
        else if (UneSeuleMain && Portee != null && Portee.Fiche.ADeuxMains) (bloom, recharge) = (t.bloomAutreBras, t.rechargeAutreBras);
        Bloom.Gene = bloom * geneDuBloom;
        Tir.LenteurRecharge = recharge;
    }

    // ------------------------------------------------------------------
    // Tirer
    // ------------------------------------------------------------------

    public bool DroiteBlessee => droiteBlessee;
    public bool GaucheBlessee => gaucheBlessee;

    private float baisseeJusqua = -1f;
    /// <summary>Une balle trop faible dans le bras : l'arme se baisse pendant ce temps, sans tomber.</summary>
    public void Baisser(float secondes) { baisseeJusqua = Time.time + secondes; if (Tir != null) Tir.Viser(false); }
    public bool EstBaissee => Time.time < baisseeJusqua;

    /// <summary>Lève l'arme et vise ce point, ou la baisse (null).</summary>
    public void Viser(Vector3? point)
    {
        if (EstBaissee) point = null;
        Cible = point;
        if (Tir != null) Tir.Viser(point.HasValue);
        corps.FaceVers = point.HasValue && corps.Debout ? point.Value - transform.position : Vector3.zero;
    }

    /// <summary>Presse la détente. Vrai si un coup est parti.</summary>
    public bool Tirer() => EnMain != null && !EstBaissee && Tir.Tirer();

    private void LateUpdate()
    {
        // La balle peut toucher l'arme qu'il tient
        if (zones == null && !TryGetComponent(out zones)) return;
        zones.ArmeTenue = EnMain?.Modele;
    }
    private ZonesDuCorps zones;

    private void Update()
    {
        if (Tir == null) return;
        float v = corps.Moteur.VitesseSol;
        Posture.Mouvement = v < 0.3f ? Mouvement.Immobile : v < 2.1f ? Mouvement.Marche : corps.Moteur.Allure == Allure.Sprint ? Mouvement.Sprint : Mouvement.Course;
        if (EnMain != null && !MaitreDeSesGestes) { Tir.Interrompre(); Posture.MettreAuRepos(); }
        AvancerLeChangement(Time.deltaTime);
        PlacerLOeil();
    }

    private void AvancerLeChangement(float dt)
    {
        if (Etape == InventaireArmes.EtapeChangement.Aucune) return;
        bool sort = Etape == InventaireArmes.EtapeChangement.Sortie;
        tempsEtape += dt;
        float duree = sort ? Posture.Reglages.dureeSortir : Posture.Reglages.dureeRanger;
        ProgressionEtape = duree <= 0f ? 1f : Mathf.Clamp01(tempsEtape / duree);
        var modele = EnMouvement?.Modele;
        if (modele != null)
        {
            bool visible = sort ? ProgressionEtape > 0.4f : ProgressionEtape < 0.7f;
            if (modele.gameObject.activeSelf != visible) modele.gameObject.SetActive(visible);
        }
        if (tempsEtape < duree) return;
        if (sort) { PrendreEnMain(EnMouvement); return; }
        if (modele != null) modele.gameObject.SetActive(false);
        (EnMouvement, Etape, ProgressionEtape) = (null, InventaireArmes.EtapeChangement.Aucune, 0f);
    }

    // Les yeux suivent la tête, sans ses secousses, et regardent la cible
    private void PlacerLOeil()
    {
        Vector3 place = corps.Squelette.Valide ? corps.Squelette.Tete.position + Vector3.up * 0.08f : transform.position + Vector3.up * 1.62f;
        oeil.position = Vector3.Lerp(oeil.position, place, 1f - Mathf.Exp(-14f * Time.deltaTime));
        if ((oeil.position - place).sqrMagnitude > 0.25f) oeil.position = place;
        Vector3 vers = Cible.HasValue ? Cible.Value - oeil.position : transform.forward;
        if (vers.sqrMagnitude > 0.01f) oeil.rotation = Quaternion.LookRotation(vers);
    }

    private void OnDestroy()
    {
        if (Portee?.Modele != null && Portee.Modele.EstTenue) Destroy(Portee.Modele.gameObject);
        if (Deuxieme?.Modele != null && Deuxieme.Modele.EstTenue) Destroy(Deuxieme.Modele.gameObject);
    }
}
