using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Un vrai téléphone, tenu de la main gauche (docs/TELEPHONE.md, partie 1) : la main va à la poche, le lève devant le visage,
/// le pouce suit l'endroit touché, la tête regarde l'écran. Aucune touche et aucune application ici : un PNJ peut s'en servir aussi.
/// </summary>
[DefaultExecutionOrder(58)] // après tous ceux qui demandent une main, juste avant MainsIK
[RequireComponent(typeof(MainsIK), typeof(Squelette))]
[DisallowMultipleComponent]
public class TelephoneEnMain : MonoBehaviour
{
    public enum Etape { Range, Sort, EnMain, Rentre }
    /// <summary>Façon de le tenir : devant les yeux, en lampe devant la poitrine, contre la main qui tient l'arme, à l'oreille, en train de cadrer.</summary>
    public enum Maniere { Ecran, Lampe, Arme, Oreille, Photo, Selfie }
    /// <summary>Il a l'écran sous les yeux.</summary>
    public bool FaceALEcran => Tenu is Maniere.Ecran or Maniere.Photo or Maniere.Selfie;

    public Etape Actuelle { get; private set; }
    public Maniere Tenu { get; private set; }
    /// <summary>Où l'arrière du téléphone doit regarder (lampe), dans le monde.</summary>
    public Vector3 Vise { get; set; }
    /// <summary>L'objet est visible.</summary>
    public bool Visible => objet != null && objet.activeSelf;
    /// <summary>Le pouce est prêt : on peut toucher l'écran.</summary>
    public bool Pret => Actuelle == Etape.EnMain && FaceALEcran && pret >= R.pouce;
    /// <summary>Main gauche prise par le téléphone, même pendant qu'il le range.</summary>
    public bool MainPrise => Actuelle != Etape.Range;
    /// <summary>L'écran éclaire. Allumé en levant le téléphone, éteint dès qu'il le range.</summary>
    public bool EcranAllume => Actuelle == Etape.EnMain && FaceALEcran;
    /// <summary>0 = dans la poche, 1 = devant les yeux.</summary>
    public float Lever => leve;
    /// <summary>Il regarde devant lui, ou quelqu'un, au lieu de l'écran.</summary>
    public bool LeveLesYeux { get; private set; }
    public GameObject Objet => objet;
    /// <summary>Distance entre le bout du pouce et l'endroit touché, en mètres.</summary>
    public float EcartDuPouce { get; private set; }

    /// <summary>Le téléphone est entièrement rangé.</summary>
    public event Action EstRange;
    /// <summary>Un geste plus important a pris les bras.</summary>
    public event Action Coupe;

    private ReglagesTelephone R;
    private MainsIK mains;
    private Squelette corps;
    private Regard regard;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private TenueArme tenue;
    private Etat etat;
    private GameObject objet;
    private Renderer ecran;
    private Light lueur;
    private MaterialPropertyBlock bloc;
    private Texture image;

    private float main, leve, pret, dureeRangement;   // main : 0 = libre, 1 = dans la poche ; leve : 0 = poche, 1 = devant les yeux
    private Vector3 tete;                              // tête, lissée, dans le repère du personnage
    private bool teteConnue;
    private float prochainCoupDOeil, finCoupDOeil, prochaineVigilance;
    private static readonly Collider[] autour = new Collider[32];

    private readonly float[] doigts = new float[16], prise = new float[16];
    private readonly List<(float[] pose, Vector3 bout, float cout)> pouces = new List<(float[], Vector3, float)>(); // bout du pouce, dans le repère du téléphone
    /// <summary>De combien les doigts entrent dans le téléphone, en mètres (essais).</summary>
    public float DoigtsDedans { get; private set; }
    private readonly float[] pouce = new float[4], pouceVoulu = new float[4];
    private Vector2 touche = new Vector2(0.6f, 0.45f);
    private bool appuie;

    private void Awake()
    {
        R = ReglagesTelephone.ParDefaut;
        mains = GetComponent<MainsIK>();
        corps = GetComponent<Squelette>();
        regard = GetComponent<Regard>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        etat = new Etat("Téléphone", Priorites.Geste) { Canal = Canal.Haut, Fin = coupe => { if (coupe) Lacher(); } };
        bloc = new MaterialPropertyBlock();
        if (!TryGetComponent<PoseDuTelephone>(out _)) gameObject.AddComponent<PoseDuTelephone>();
    }

    private void OnDisable() => Lacher();
    private void OnDestroy() { if (objet != null) Destroy(objet); }

    // ------------------------------------------------------------------
    // Ordres
    // ------------------------------------------------------------------

    private float ecrit = -1f;
    /// <summary>Il écrit un message : la main droite vient tenir l'autre bord, si elle est libre.</summary>
    public void EcrireADeuxMains(float duree) { if (Tenu == Maniere.Ecran) ecrit = duree; }
    /// <summary>La main droite tient le téléphone (essais).</summary>
    public bool ADeuxMains { get; private set; }

    private void DeuxMains(float dt)
    {
        ecrit -= dt;
        bool voulu = ecrit > 0f && Actuelle != Etape.Rentre && Tenu == Maniere.Ecran && !Arme && (etats == null || etats.Haut == null || etats.Haut == etat) && (moteur == null || moteur.VitesseSol < 2.5f) && (ADeuxMains || !mains.EstReservee(1));
        if (!voulu) { if (ADeuxMains) mains.Relacher(1); ADeuxMains = false; return; }
        ADeuxMains = true;
        mains.Reserver(1);
        // Le bord droit repose sur les doigts, le pouce passe devant l'écran
        Quaternion q = Quaternion.Euler(0f, transform.eulerAngles.y + (regard != null ? regard.Torse * 0.7f : 0f), 0f);
        Vector3 centre = transform.position + q * derniere.position;
        Quaternion tel = q * derniere.rotation;
        mains.Poser(1, centre + tel * R.mainDroite, tel * R.paumeDroite.normalized, tel * R.doigtsDroite.normalized, 1f, 0.22f, Doigts.Detendus);
    }

    private float sent = -1f;
    /// <summary>Il a senti le téléphone vibrer : il touche sa poche, s'il ne fait rien d'important. Sinon il baisse à peine la tête.</summary>
    public void SentirVibrer() { if (Actuelle == Etape.Range && !Affrontement.EnCours) sent = 0f; }
    /// <summary>Sa main est sur sa poche (essais).</summary>
    public bool ToucheSaPoche { get; private set; }

    private void Poche(float dt)
    {
        ToucheSaPoche = false;
        if (sent < 0f) return;
        sent += dt;
        if (sent > 1.15f || Actuelle != Etape.Range || !corps.Valide) { if (Actuelle == Etape.Range) mains.Relacher(0); sent = -1f; return; }
        if (sent < 0.3f) return;
        bool libre = etats.Corps == null && etats.HautLibre && etats.Haut == null && (tenue == null || !Arme) && (moteur == null || moteur.VitesseSol < 3f) && !mains.EstReservee(0);
        if (regard != null && sent < 0.9f) regard.Attirer(5, corps.Bassin.position + transform.forward * 0.7f - transform.right * 0.45f, 0.1f);
        if (!libre || sent > 0.85f) { mains.Relacher(0); return; }
        Vector3 cote = -transform.right, poche = corps.Jambes[0].haut.position + cote * 0.085f + transform.forward * 0.045f - transform.up * 0.05f;
        mains.Poser(0, poche, (cote + transform.forward * 0.35f).normalized, (-transform.up + transform.forward * 0.25f).normalized, 1f, 0.2f, Doigts.Detendus);
        ToucheSaPoche = true;
    }
    private bool Arme => TryGetComponent<InventaireArmes>(out var i) && i.CaseEnMain != 0;

    /// <summary>Change sa façon de le tenir, sans le ranger. Le bras y va en douceur.</summary>
    public void Tenir(Maniere maniere)
    {
        if (maniere == Tenu) return;
        Tenu = maniere;
        pret = 0f;
        appuie = false;
        if (placeConnue) passage = 0f;
        prochainCoupDOeil = Time.time + 2f;
    }

    /// <summary>Couleur de la coque.</summary>
    public Color Coque { get => coque; set { coque = value; Colorer(); } }
    private Color coque = ThemeTelephone.Coques[0].couleur;

    private void Colorer()
    {
        if (objet == null || !objet.TryGetComponent<Renderer>(out var r) || R.modele == null) return;
        var b = new MaterialPropertyBlock();
        b.SetColor("_BaseColor", coque);
        r.SetPropertyBlock(b, 2);
        b.SetColor("_BaseColor", Color.Lerp(coque, Color.black, 0.25f));
        b.SetFloat("_Metallic", 0.25f);
        r.SetPropertyBlock(b, 0);
        LampeVisible(ledAllumee);
    }

    private bool ledAllumee;
    /// <summary>La petite lampe au dos brille.</summary>
    internal void LampeVisible(bool oui)
    {
        ledAllumee = oui;
        if (objet == null || !objet.TryGetComponent<Renderer>(out var r) || R.modele == null) return;
        var b = new MaterialPropertyBlock();
        b.SetColor("_EmissionColor", oui ? new Color(1f, 0.98f, 0.94f) * 6f : Color.black);
        r.SetPropertyBlock(b, 4);
    }

    /// <summary>Commence à le sortir. Repart de là où est la main s'il était en train de le ranger. Faux si les bras sont pris.</summary>
    public bool Sortir()
    {
        if (!isActiveAndEnabled || !corps.Valide) return false;
        if (Actuelle is Etape.Sort or Etape.EnMain) return true;
        if (etats != null && !etat.EnCours && (!etats.HautLibre || !etats.Demander(etat))) return false;
        if (Actuelle == Etape.Range) { main = leve = 0f; teteConnue = false; PreparerLObjet(); }
        Actuelle = Etape.Sort;
        pret = 0f;
        prochainCoupDOeil = 0f;
        return true;
    }

    /// <summary>Le remet dans la poche. vite : il vise, court ou reçoit un coup.</summary>
    public void Ranger(bool vite = false)
    {
        if (Actuelle == Etape.Range) return;
        dureeRangement = Actuelle == Etape.Rentre && !vite ? dureeRangement : vite ? R.rangerVite : R.ranger;
        Actuelle = Etape.Rentre;
        appuie = false;
    }

    /// <summary>Endroit de l'écran sous le pouce (0 à 1, depuis le coin en bas à gauche), et s'il appuie.</summary>
    public void Toucher(Vector2 endroit, bool appuyer) => (touche, appuie) = (new Vector2(Mathf.Clamp01(endroit.x), Mathf.Clamp01(endroit.y)), appuyer);

    /// <summary>L'image affichée sur l'objet.</summary>
    public void Afficher(Texture texture) => image = texture;

    // Tout de suite, sans geste : le corps fait autre chose de plus important
    private void Lacher()
    {
        if (Actuelle == Etape.Range) return;
        Ranger(true);
        Finir();
        Coupe?.Invoke();
    }

    private void Finir()
    {
        Actuelle = Etape.Range;
        Tenu = Maniere.Ecran;
        (passage, placeConnue) = (1f, false);
        main = leve = pret = 0f;
        appuie = LeveLesYeux = false;
        if (objet != null) objet.SetActive(false);
        if (tenue != null) tenue.SoutienRetenu = 0f;
        if (etat.EnCours) etats.Terminer(etat);
        EstRange?.Invoke();
    }

    // ------------------------------------------------------------------
    // Temps, regard
    // ------------------------------------------------------------------

    private void Update()
    {
        if (Actuelle == Etape.Range) return;
        float dt = Time.deltaTime;
        switch (Actuelle)
        {
            case Etape.Sort:
                if (main < 1f) { float reste = main * R.versLaPoche + dt - R.versLaPoche; main = Mathf.Min(1f, main + dt / R.versLaPoche); if (main < 1f) break; dt = Mathf.Max(0f, reste); objet.SetActive(true); }
                leve = Mathf.Min(1f, leve + dt / R.lever);
                if (leve >= 1f) { Actuelle = Etape.EnMain; prochainCoupDOeil = Time.time + UnityEngine.Random.Range(R.leveLesYeux.x, R.leveLesYeux.y); }
                break;
            case Etape.EnMain: if (passage > 0.85f) pret += dt; break;
            case Etape.Rentre:
                // Deux tiers du temps pour descendre, un tiers pour ressortir la main vide
                if (leve > 0f) { leve -= dt / (dureeRangement * 0.65f); if (leve > 0f) break; leve = 0f; objet.SetActive(false); }
                else main -= dt / (dureeRangement * 0.35f);
                if (main <= 0f) { Finir(); return; }
                break;
        }
        Regarder();
    }

    private void Regarder()
    {
        if (regard == null || Actuelle == Etape.Rentre || leve < 0.35f || !FaceALEcran) { LeveLesYeux = false; return; }
        if (Time.time > prochaineVigilance) { prochaineVigilance = Time.time + 0.25f; Vigilance(); }
        // En marchant, il vérifie de temps en temps où il va
        bool marche = moteur != null && moteur.VitesseSol > 0.3f;
        if (marche && Actuelle == Etape.EnMain && Time.time > prochainCoupDOeil)
        {
            finCoupDOeil = Time.time + R.dureeDuCoupDOeil;
            prochainCoupDOeil = finCoupDOeil + UnityEngine.Random.Range(R.leveLesYeux.x, R.leveLesYeux.y);
        }
        bool devant = marche && Time.time < finCoupDOeil;
        LeveLesYeux = devant || regard.Priorite < 3;
        if (devant) regard.Attirer(3, transform.position + moteur.Vitesse.normalized * 7f + Vector3.up * 1.3f, 0.15f);
        else if (objet != null) regard.Attirer(3, objet.transform.position, 0.15f);
    }

    // Quelqu'un vient vers lui, ou une voiture approche : il lève les yeux
    private void Vigilance()
    {
        int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, 16f, autour, ~0, QueryTriggerInteraction.Ignore);
        float mieux = 2.2f; // secondes avant qu'il soit sur lui
        Transform danger = null;
        bool voiture = false;
        for (int i = 0; i < n; i++)
        {
            var c = autour[i];
            if (c.transform.IsChildOf(transform)) continue;
            var corpsRigide = c.attachedRigidbody;
            bool auto = corpsRigide != null && !corpsRigide.isKinematic && corpsRigide.mass > 300f;
            Vector3 v = auto ? corpsRigide.linearVelocity : c is CharacterController p ? p.velocity : Vector3.zero;
            if (v.sqrMagnitude < 0.25f) continue;
            Vector3 vers = Vector3.ProjectOnPlane(transform.position - c.transform.position, Vector3.up);
            float d = vers.magnitude - (auto ? 2.2f : 0.5f);
            if (!auto && d > 4f || Vector3.Angle(v, vers) > (auto ? 14f : 25f)) continue;
            float t = Mathf.Max(0f, d) / v.magnitude;
            if (t >= mieux && (!auto || voiture)) continue;
            if (t < mieux || auto && t < 3f) (mieux, danger, voiture) = (t, c.transform, auto);
        }
        if (danger == null) return;
        if (!voiture && danger.GetComponentInChildren<Animator>() is { isHuman: true } a) danger = a.GetBoneTransform(HumanBodyBones.Head);
        regard.Attirer(voiture ? 1 : 2, danger, 0.6f);
    }

    // ------------------------------------------------------------------
    // La main
    // ------------------------------------------------------------------

    // Place du téléphone dans la main. x = côté paume, y = pouce, z = doigts. L'écran regarde à l'opposé de la paume.
    private Quaternion DansLaMain()
    {
        float a = R.angle * Mathf.Deg2Rad;
        Vector3 haut = Vector3.forward * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
        return Quaternion.AngleAxis(R.penche, haut) * Quaternion.LookRotation(Vector3.left, haut);
    }

    private void LateUpdate()
    {
        Poche(Time.deltaTime);
        if (Actuelle == Etape.Range || !corps.Valide) return;
        if (!corps.Animator.enabled) { Lacher(); return; }
        float dt = Time.deltaTime;
        Quaternion repere = Quaternion.Euler(0f, transform.eulerAngles.y + (regard != null ? regard.Torse * 0.7f : 0f), 0f);

        // Devant les yeux : il suit la tête avec un peu de retard
        Vector3 t = Quaternion.Inverse(repere) * (corps.Tete.position - transform.position);
        tete = teteConnue ? Vector3.Lerp(tete, t, 1f - Mathf.Exp(-dt / R.retard)) : t;
        teteConnue = true;
        Vector3 place = tete + R.place, yeux = tete + R.yeux, vue = (place - yeux).normalized, versLeCoude = R.coude;
        Quaternion telephone = Quaternion.LookRotation(vue, Vector3.ProjectOnPlane(Vector3.up, vue));
        EnLampe(repere, dt, out var placeLampe, out var telephoneLampe);
        if (Tenu == Maniere.Lampe) (place, telephone, versLeCoude) = (placeLampe, telephoneLampe, R.coudeLampe);
        else if (Tenu == Maniere.Oreille)
        {
            // Contre l'oreille : il suit la tête exactement, l'écran contre la joue
            Quaternion q = Quaternion.Inverse(repere) * corps.Tete.rotation * Quaternion.Inverse(corps.ReposTete);
            (place, telephone, versLeCoude) = (t + q * R.placeOreille, Quaternion.LookRotation(q * R.dosOreille, q * R.hautOreille), R.coudeOreille);
        }
        else if (Tenu == Maniere.Arme) (place, telephone, versLeCoude) = (contreLArme.position, contreLArme.rotation, R.coudeLampe);
        else if (Tenu == Maniere.Photo)
        {
            // Devant ses yeux, l'objectif dans la direction de la caméra du jeu
            place = tete + Quaternion.Euler(0f, vers.x * 0.85f, 0f) * R.placePhoto + Vector3.up * (vers.y * 0.004f);
            telephone = Quaternion.Euler(-vers.y, vers.x, 0f);
        }
        else if (Tenu == Maniere.Selfie)
        {
            // Bras tendu : le téléphone tourne autour de sa tête et la regarde toujours
            place = tete + Quaternion.Euler(0f, Mathf.Clamp(vers.x, -40f, 25f), 0f) * R.placeSelfie + Vector3.up * (Mathf.Clamp(vers.y, -20f, 20f) * -0.006f);
            vue = (place - tete - new Vector3(0f, 0.045f, 0.02f)).normalized;
            telephone = Quaternion.LookRotation(vue, Vector3.ProjectOnPlane(Vector3.up, vue));
        }
        // Il change de façon de le tenir : l'écart avec l'ancienne place se referme en douceur
        if (passage <= 0f) (ecartDePlace, ecartDeRotation) = (derniere.position - place, derniere.rotation * Quaternion.Inverse(telephone));
        passage = Mathf.MoveTowards(passage, 1f, dt / R.changerDeTenue);
        float reste = 1f - Mathf.SmoothStep(0f, 1f, passage);
        if (reste > 0f) (place, telephone) = (place + ecartDePlace * reste, Quaternion.Slerp(Quaternion.identity, ecartDeRotation, reste) * telephone);
        derniere = new Pose(place, telephone);
        placeConnue = true;
        Quaternion dansLaMain = DansLaMain();
        Quaternion mainHaut = telephone * Quaternion.Inverse(dansLaMain);
        Vector3 poignetHaut = place - mainHaut * R.dansLaMain;

        // Dans la poche : la paume contre la cuisse, les doigts vers le bas
        Quaternion os = Quaternion.Inverse(repere) * corps.Bassin.rotation * Quaternion.Inverse(corps.Repos(corps.Bassin));
        Vector3 doigtsBas = os * new Vector3(0.16f, -1f, 0.16f).normalized, normale = Vector3.ProjectOnPlane(os * new Vector3(-0.93f, 0.1f, 0.34f), doigtsBas).normalized;
        Quaternion mainBas = Quaternion.LookRotation(doigtsBas, Vector3.Cross(doigtsBas, -normale));
        // Elle s'enfonce, puis elle ressort avec le téléphone
        float dedans = leve > 0f ? Mathf.Clamp01(1f - leve * 5f) : Mathf.SmoothStep(0f, 1f, (main - 0.55f) / 0.45f);
        Vector3 poignetBas = Quaternion.Inverse(repere) * (corps.Bassin.position - transform.position) + os * new Vector3(-0.142f, -0.005f + 0.05f * (1f - dedans), 0.05f) - doigtsBas * 0.0f + normale * 0.03f;

        // Le chemin passe devant le ventre, pas à travers
        float s = Mathf.SmoothStep(0f, 1f, leve);
        Vector3 milieu = Vector3.Lerp(poignetBas, poignetHaut, 0.4f) + new Vector3(-0.09f, 0f, 0.13f);
        Vector3 poignet = Vector3.Lerp(Vector3.Lerp(poignetBas, milieu, s), Vector3.Lerp(milieu, poignetHaut, s), s);
        Quaternion rotation = Quaternion.Slerp(mainBas, mainHaut, Mathf.SmoothStep(0f, 1f, leve * 1.15f));

        AvancerLePouce(dt);
        float serre = Actuelle == Etape.Sort && main < 1f ? 0f : 1f;
        for (int i = 0; i < 16; i++) doigts[i] = Mathf.Lerp(Doigts.Plats[i], i < 3 ? pouce[i] : i == 15 ? pouce[3] : prise[i], serre);

        DeuxMains(dt);
        mains.Reserver(0);
        float duree = Actuelle == Etape.Rentre && leve <= 0f ? dureeRangement * 0.35f : R.versLaPoche * 0.8f;
        mains.PoserLePoignet(0, transform.position + repere * poignet, repere * rotation, Actuelle == Etape.Rentre && leve <= 0f ? 0f : 1f, duree, doigts, Vector3.Lerp(new Vector3(-0.5f, -0.2f, -1f), versLeCoude, s));
        if (tenue != null || TryGetComponent(out tenue)) tenue.SoutienRetenu = Mathf.Clamp01(main * 1.5f);
        Eclairer();
    }

    // ------------------------------------------------------------------
    // En lampe
    // ------------------------------------------------------------------

    private Pose derniere, contreLArme = new Pose(new Vector3(-0.05f, 1.4f, 0.4f), Quaternion.identity);
    private Vector3 ecartDePlace, poitrine, brasLent;
    private Quaternion ecartDeRotation = Quaternion.identity;
    private Vector2 vers;
    private float passage = 1f, sprint;
    private bool placeConnue, lampeConnue;

    /// <summary>Angle entre l'avant du corps et la lampe (gauche-droite), avant la limite du bras.</summary>
    public float AngleDeLampe { get; private set; }

    // Devant la poitrine, l'arrière vers l'avant. Suit Vise avec 0,1 s de retard, et bouge avec les bras de la marche.
    private void EnLampe(Quaternion repere, float dt, out Vector3 place, out Quaternion telephone)
    {
        Vector3 d = Quaternion.Inverse(repere) * (Vise.sqrMagnitude > 0.01f ? Vise.normalized : transform.forward);
        float cote = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, haut = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;
        AngleDeLampe = Mathf.DeltaAngle(transform.eulerAngles.y, repere.eulerAngles.y + cote);
        var voulu = new Vector2(Mathf.Clamp(cote, -R.angleLampe.x, R.angleLampe.x), Mathf.Clamp(haut, -R.angleLampe.y, R.angleLampe.y));
        // Derrière lui : la lampe ne saute pas d'un côté à l'autre
        if (Mathf.Abs(cote) > 140f && Mathf.Sign(cote) != Mathf.Sign(vers.x) && lampeConnue) voulu.x = Mathf.Sign(vers.x) * R.angleLampe.x;
        Vector3 t = Quaternion.Inverse(repere) * (corps.Colonne[^1].position - transform.position), bras = Quaternion.Inverse(repere) * (corps.Bras[0].bas.position - corps.Bras[0].haut.position);
        bool suit = Tenu is Maniere.Lampe or Maniere.Photo or Maniere.Selfie;
        if (!suit || !lampeConnue) (vers, poitrine, brasLent) = (voulu, t, bras);
        lampeConnue = suit;
        vers = Vector2.Lerp(vers, voulu, 1f - Mathf.Exp(-dt / R.retardLampe));
        poitrine = Vector3.Lerp(poitrine, t, 1f - Mathf.Exp(-dt / 0.06f));
        brasLent = Vector3.Lerp(brasLent, bras, 1f - Mathf.Exp(-dt / 0.5f));
        // Le bras de l'animation : à peine en marchant, beaucoup en sprintant
        sprint = Mathf.MoveTowards(sprint, moteur != null && moteur.Allure == Allure.Sprint ? 1f : 0f, dt / 0.25f);
        Vector3 balance = (bras - brasLent) * Mathf.Lerp(0.14f, 0.75f, sprint);
        place = poitrine + Quaternion.Euler(0f, vers.x * 0.7f, 0f) * R.placeLampe + Vector3.up * (vers.y * 0.0022f - 0.06f * sprint) + balance * 0.5f;
        telephone = Quaternion.Euler(-vers.y - balance.z * 70f + balance.y * 40f, vers.x + balance.x * 60f, 0f);
    }

    /// <summary>Contre la main droite, une fois l'arme à sa place définitive : le poignet gauche passe sous le poignet droit.</summary>
    internal void ContreLArme(Vector3 poignetDroit, Vector3 canon)
    {
        if (!Visible || !corps.Valide) return;
        Quaternion repere = Quaternion.Euler(0f, transform.eulerAngles.y + (regard != null ? regard.Torse * 0.7f : 0f), 0f);
        Quaternion q = Quaternion.LookRotation(canon, Vector3.up) * Quaternion.Euler(0f, 0f, R.pencheArme);
        Vector3 centre = poignetDroit + Quaternion.LookRotation(canon, Vector3.up) * R.placeArme;
        contreLArme = new Pose(Quaternion.Inverse(repere) * (centre - transform.position), Quaternion.Inverse(repere) * q);
        if (Tenu != Maniere.Arme || Actuelle != Etape.EnMain) return;
        // MainsIK a déjà amené la main à la place de l'image d'avant : il ne reste que l'écart de cette image
        float w = Mathf.SmoothStep(0f, 1f, passage);
        Quaternion main = q * Quaternion.Inverse(DansLaMain());
        var bras = corps.Bras[0];
        Vector3 poignet = Vector3.Lerp(bras.bas.position, centre - main * R.dansLaMain, w);
        Quaternion tourne = Quaternion.Slerp(bras.bas.rotation, main * Quaternion.Inverse(corps.Doigts[0].Repere), w);
        Squelette.DeuxOs(bras, poignet, bras.milieu.position - (bras.haut.position + bras.bas.position) * 0.5f);
        bras.bas.rotation = tourne;
    }

    // ------------------------------------------------------------------
    // Le pouce
    // ------------------------------------------------------------------

    private static readonly Vector3 boite = new Vector3(0.0359f, 0.0751f, 0.0041f);

    // De combien ce doigt entre dans le téléphone, chair comprise. p : base, articulations et bout, dans le repère du téléphone.
    private float Dedans(Vector3[] p)
    {
        float pire = 0f;
        for (int k = 0; k < 3; k++)
            for (int j = 1; j <= 4; j++)
            {
                Vector3 q = Vector3.Lerp(p[k], p[k + 1], j / 4f);
                var dehors = new Vector3(Mathf.Abs(q.x) - boite.x, Mathf.Abs(q.y) - boite.y, Mathf.Abs(q.z) - boite.z);
                float d = Vector3.Max(dehors, Vector3.zero).magnitude + Mathf.Min(0f, Mathf.Max(dehors.x, Mathf.Max(dehors.y, dehors.z)));
                pire = Mathf.Max(pire, R.chair - d);
            }
        return pire;
    }

    // Une fois pour toutes : les quatre doigts entourent le bord droit, et toutes les places que le pouce peut atteindre
    private void ChercherLaPrise()
    {
        var d = corps.Doigts[0];
        Quaternion versLeTelephone = Quaternion.Inverse(DansLaMain());
        var p = new Vector3[4];
        bool Lire(int doigt, float a, float b, float c, float o)
        {
            if (!d.Points(doigt, a, b, c, o, p)) return false;
            for (int k = 0; k < 4; k++) p[k] = versLeTelephone * (p[k] - R.dansLaMain);
            return true;
        }
        Doigts.Pommeau.CopyTo(prise, 0);
        DoigtsDedans = 0f;
        for (int i = 1; i < 5; i++)
        {
            float mieux = float.PositiveInfinity, dedans = 0f;
            for (float a = 0f; a <= 84f; a += 6f)
                for (float b = 0f; b <= 96f; b += 6f)
                    for (float c = 6f; c <= 60f; c += 9f)
                    {
                        if (!Lire(i, a, b, c, 0f)) return;
                        float entre = Dedans(p);
                        // Le bout du doigt sur la tranche droite, à peine au-dessus de l'écran ; les phalanges se plient ensemble
                        float cout = Mathf.Abs(p[3].x - (boite.x + R.chair)) * 1.2f + Mathf.Abs(p[3].z + 0.001f) + entre * 9f + Mathf.Abs(c - b * 0.6f) * 0.00012f + a * 0.00003f;
                        if (cout >= mieux) continue;
                        (mieux, dedans) = (cout, entre);
                        (prise[i * 3], prise[i * 3 + 1], prise[i * 3 + 2]) = (a, b, c);
                    }
            DoigtsDedans = Mathf.Max(DoigtsDedans, dedans);
        }
        for (float o = -30f; o <= 60f; o += 10f)
            for (float a = -20f; a <= 44f; a += 8f)
                for (float b = 0f; b <= 60f; b += 12f)
                    for (float c = 0f; c <= 48f; c += 16f)
                    {
                        if (!Lire(0, a, b, c, o)) return;
                        float entre = Dedans(p);
                        // Il passe devant l'écran, jamais derrière le téléphone
                        if (entre > 0.004f || p[3].z > -boite.z - 0.006f || p[2].z > 0f) continue;
                        pouces.Add((new[] { a, b, c, o }, p[3], entre * 0.02f + (Mathf.Abs(o) + Mathf.Abs(a)) * 0.0000004f));
                    }
    }

    private void AvancerLePouce(float dt)
    {
        // L'écran : 67,6 × 146,5 mm, à 4,1 mm devant le centre. Le bout du pouce fait 8 mm d'épaisseur.
        var cible = new Vector3((touche.x - 0.5f) * 0.0676f, (touche.y - 0.5f) * 0.1465f, -0.0041f - (appuie ? 0.0075f : 0.017f));
        float mieux = float.PositiveInfinity;
        foreach (var (pose, bout, dedans) in pouces)
        {
            Vector3 e = bout - cible;
            float cout = e.sqrMagnitude + dedans * 0.1f;
            if (cout >= mieux) continue;
            mieux = cout;
            pose.CopyTo(pouceVoulu, 0);
            EcartDuPouce = new Vector2(e.x, e.y).magnitude;
        }
        float k = 1f - Mathf.Exp(-dt / 0.035f);
        for (int i = 0; i < 4; i++) pouce[i] = Mathf.Lerp(pouce[i], pouceVoulu[i], k);
    }

    // ------------------------------------------------------------------
    // L'objet
    // ------------------------------------------------------------------

    private void PreparerLObjet()
    {
        if (objet != null) return;
        objet = R.modele != null ? Instantiate(R.modele) : GameObject.CreatePrimitive(PrimitiveType.Cube);
        objet.name = "Téléphone de " + name;
        if (R.modele == null) { Destroy(objet.GetComponent<Collider>()); objet.transform.localScale = new Vector3(0.0718f, 0.1502f, 0.0082f); }
        var e = objet.transform.Find("Ecran");
        ecran = e != null ? e.GetComponent<Renderer>() : null;
        lueur = objet.GetComponentInChildren<Light>(true);
        objet.SetActive(false);
        Colorer();
        ChercherLaPrise();
        pouceVoulu.CopyTo(pouce, 0);
    }

    private void Eclairer()
    {
        float force = EcranAllume ? 1f : 0f;
        if (ecran != null)
        {
            bloc.SetColor("_EmissionColor", Color.white * (force * R.luminosite));
            if (image != null) bloc.SetTexture("_EmissionMap", image);
            ecran.SetPropertyBlock(bloc);
        }
        if (lueur != null) { lueur.enabled = force > 0f; lueur.intensity = R.lueur * force; }
    }

    /// <summary>Appelé par PoseDuTelephone, quand la main est à sa place définitive.</summary>
    internal void PlacerLObjet()
    {
        if (!Visible || !corps.Valide) return;
        var main = corps.Bras[0].bas;
        Quaternion q = main.rotation * corps.Doigts[0].Repere;
        objet.transform.SetPositionAndRotation(main.position + q * R.dansLaMain, q * DansLaMain());
    }
}

/// <summary>Garde le téléphone dans la main, une fois la main à sa place définitive.</summary>
[DefaultExecutionOrder(101)] // après MainsIK, AdoucirMembres et TenueArme
[DisallowMultipleComponent]
public class PoseDuTelephone : MonoBehaviour
{
    private TelephoneEnMain main;
    private ArmeAFeu arme;
    private Squelette corps;
    private void Awake() => (main, corps) = (GetComponent<TelephoneEnMain>(), GetComponent<Squelette>());
    private void LateUpdate()
    {
        if (arme == null) arme = GetComponent<ArmeAFeu>();
        if (arme != null && arme.Modele != null && arme.Modele.EstTenue && main.Visible) main.ContreLArme(corps.Bras[1].bas.position, arme.Modele.Bouche.forward);
        main.PlacerLObjet();
    }
}
