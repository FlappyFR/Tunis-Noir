using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Passer une porte sans s'arrêter (docs/DEPLACEMENT.md, partie 10). Automatique si le personnage avance vers elle à moins de 45°.
///  - à pousser : la main (marche), l'avant-bras (trot) ou l'épaule (sprint) la guide, et son angle suit le corps ;
///  - à tirer : il la tire en se décalant, contourne le battant, puis passe ;
///  - verrouillée : la poignée résiste, ou il la heurte en courant.
/// Les jambes restent à la marche normale : seuls les bras, le buste et la direction changent.
/// </summary>
[DefaultExecutionOrder(-5)] // après les commandes, avant le moteur
[RequireComponent(typeof(MoteurDeplacement), typeof(GestionnaireEtats), typeof(MainsIK))]
[DisallowMultipleComponent]
public class PasserPorte : MonoBehaviour
{
    public enum Facon { Rien, Main, AvantBras, Epaule, Doucement, Tirer, Resiste }

    [Tooltip("Temps à avancer vers la porte avant de l'ouvrir, en secondes.")] [SerializeField] private float delai = 0.1f;
    [Tooltip("Angle maximal entre la marche et la porte.")] [SerializeField] private float angleMaximum = 45f;
    [Tooltip("Ouverture à partir de laquelle il passe.")] [SerializeField] private float anglePassage = 55f;
    [Tooltip("Vitesse après un coup d'épaule, et sa durée.")] [SerializeField] private float vitesseEpaule = 4f, dureeEpaule = 0.3f;

    public Facon Actuelle { get; private set; }
    public bool EnCours => Actuelle != Facon.Rien;
    public Porte Porte { get; private set; }
    /// <summary>Main posée sur la porte : 0 gauche, 1 droite, -1 aucune.</summary>
    public int MainPosee { get; private set; } = -1;
    /// <summary>Il passe de profil parce qu'elle ne s'ouvre pas assez.</summary>
    public bool DeProfil { get; private set; }
    /// <summary>Durée du dernier passage, du premier contact à une porte assez ouverte (tests).</summary>
    public float DerniereDuree { get; private set; }

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private MainsIK mains;
    private Squelette squelette;
    private Regard regard;
    private SautAgressif agressif;
    private ThirdPersonController personnage;
    private ArmeAFeu arme;
    private PostureTir posture;
    private InventaireArmes inventaire;
    private TelephoneEnMain telephone;
    private PlayerVehicleInteraction vehicules;
    private CommandesJoueur commandes;
    private InputAction fermer;
    private Porte candidate, resistante, enRappel;
    private float vers, debut, ralentiJusqua, rayon, epaule, angleEpaule, blocage, resisteDepuis;
    private Allure allure;
    private int etape, coteEpaule;
    private bool annoncee, ouverte, frappee;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        mains = GetComponent<MainsIK>();
        squelette = GetComponent<Squelette>();
        regard = GetComponent<Regard>();
        agressif = GetComponent<SautAgressif>();
        personnage = GetComponent<ThirdPersonController>();
        fermer = new InputAction("FermerPorte", InputActionType.Button);
        fermer.AddBinding("<Keyboard>/e");
        fermer.AddBinding("<Gamepad>/buttonNorth");
    }

    private void Start()
    {
        arme = GetComponent<ArmeAFeu>();
        posture = GetComponent<PostureTir>();
        inventaire = GetComponent<InventaireArmes>();
        telephone = GetComponent<TelephoneEnMain>();
        vehicules = GetComponent<PlayerVehicleInteraction>();
        commandes = GetComponent<CommandesJoueur>();
    }

    private void OnEnable() => fermer?.Enable();
    private void OnDisable() { fermer?.Disable(); Finir(); }
    private void OnDestroy() => fermer?.Dispose();

    private Parapluie parapluie;
    private int MainDuParapluie => (parapluie != null || TryGetComponent(out parapluie)) && parapluie.EnMain ? parapluie.Main : -1;
    // La main droite est prise, par une arme ou un parapluie : la gauche ouvre
    private bool ArmeEnMain => inventaire != null && inventaire.CaseVoulue != 0 || MainDuParapluie == 1;
    // Téléphone dans la main gauche : la droite ouvre. Avec une arme dans la droite, il pousse de l'épaule.
    private bool TelephoneEnMain => telephone != null && telephone.MainPrise;
    private bool BrasOccupes => (arme != null && arme.Occupee) || !etats.HautLibre || (ArmeEnMain && TelephoneEnMain) || MainDuParapluie == 0;
    private bool Vise => posture != null && posture.Fiche != null && posture.Actuelle != global::Posture.AuRepos;

    private void Update()
    {
        if (!moteur.enabled || moteur.Pilote || !moteur.AuSol || (etats.Corps != null && etats.Corps.Priorite >= Priorites.Geste)) { if (EnCours) Finir(); vers = 0f; return; }
        if (EnCours) { Avancer(); return; }
        FermerDerriere();
        Chercher();
    }

    // ------------------------------------------------------------------
    // Trouver la porte
    // ------------------------------------------------------------------

    private void Chercher()
    {
        Vector3 d = moteur.DirectionVoulue;
        if (d.sqrMagnitude < 0.01f) { vers = 0f; resistante = null; return; }
        d.Normalize();
        float v = moteur.VitesseSol, distance = v > 5f ? 1.75f : v > 2.2f ? 1.25f : 1.05f;
        Porte meilleure = null;
        foreach (var p in Porte.Toutes)
        {
            if (p == null || !p.enabled || p.passeur != null || Mathf.Abs(p.Gonds.y - transform.position.y) > 0.6f) continue;
            Vector2 ici = p.Local(transform.position);
            if (ici.x < -0.15f || ici.x > p.largeur + 0.25f || Mathf.Abs(ici.y) > distance || Mathf.Abs(ici.y) < 0.02f) continue;
            // Déjà ouverte de quoi passer : rien à faire
            if (p.Angle > 80f) continue;
            Vector3 passage = p.Z * -Mathf.Sign(ici.y);
            if (Vector3.Angle(d, passage) > angleMaximum) continue;
            // Il va bien vers l'ouverture, pas vers le mur d'à côté
            float x = ici.x + Vector3.Dot(d, p.X) / Mathf.Max(0.2f, Vector3.Dot(d, passage)) * Mathf.Abs(ici.y);
            if (x < 0.02f || x > p.largeur + (p.jumelle != null ? 0.1f : -0.02f)) continue;
            if (meilleure == null || Mathf.Abs(ici.y) < Mathf.Abs(meilleure.Local(transform.position).y)) meilleure = p;
        }
        if (meilleure == null || meilleure == resistante) { if (meilleure == null) resistante = null; vers = 0f; candidate = meilleure; return; }
        if (meilleure != candidate) { candidate = meilleure; vers = 0f; }
        vers += Time.deltaTime;
        if (vers >= delai) Commencer(meilleure);
    }

    private void Commencer(Porte p)
    {
        vers = 0f;
        Vector2 ici = p.Local(transform.position);
        bool pousse = ici.y < 0f;
        allure = moteur.EstAccroupi ? Allure.Accroupi : moteur.VitesseSol > 5f ? Allure.Sprint : moteur.VitesseSol > 2.2f ? Allure.Trot : Allure.Marche;
        (Porte, debut, etape, annoncee, ouverte, frappee, blocage, DeProfil, MainPosee) = (p, Time.time, 0, false, false, false, 0f, false, -1);
        if (p.Verrouillee && p.Angle < 2f)
        {
            // En courant, il la heurte ; sinon la poignée résiste
            Actuelle = allure == Allure.Sprint && pousse ? Facon.Epaule : Facon.Resiste;
            resisteDepuis = -1f;
        }
        else Actuelle = !pousse ? Facon.Tirer : allure switch { Allure.Sprint => Facon.Epaule, Allure.Trot => Facon.AvantBras, Allure.Accroupi => Facon.Doucement, _ => Facon.Main };
        coteEpaule = LocalDroite(p, ici.y) ? 1 : 0;
        p.passeur = this;
        if (p.jumelle != null && p.jumelle.passeur == null) p.jumelle.passeur = this;
        p.NePasRefermer();
        Ignorer(p, true);
        if (regard != null) regard.Attirer(2, p.Monde(p.largeur * 0.5f, ici.y < 0f ? 2f : -2f) + Vector3.up * 1.5f, 0.6f);
    }

    // La poignée est à sa droite ?
    private bool LocalDroite(Porte p, float cote)
    {
        Vector3 devant = p.Z * -Mathf.Sign(cote);
        return Vector3.Dot(p.X, Vector3.Cross(Vector3.up, devant)) > 0f;
    }

    private void Ignorer(Porte p, bool oui)
    {
        foreach (var x in new[] { p, p.jumelle })
        {
            if (x == null || x.battant == null) continue;
            foreach (var c in x.battant.GetComponentsInChildren<Collider>()) if (moteur.Corps.enabled && c.enabled) Physics.IgnoreCollision(moteur.Corps, c, oui);
        }
    }

    // ------------------------------------------------------------------
    // Pendant le passage : la direction et la vitesse
    // ------------------------------------------------------------------

    private void Avancer()
    {
        var p = Porte;
        Vector2 ici = p.Local(transform.position);
        Vector3 d = moteur.DirectionVoulue;
        bool pousse = Actuelle != Facon.Tirer;
        float sens = Actuelle == Facon.Tirer || (Actuelle == Facon.Resiste && ici.y > 0f) ? -1f : 1f; // sens du passage, le long de Z
        Vector3 passage = p.Z * sens;
        float restant = -ici.y * sens; // positif : pas encore passé

        // Il est passé, il a renoncé, ou ça dure trop
        if (restant < -0.45f || Time.time - debut > 4f || Mathf.Abs(restant) > 2.2f) { Finir(); return; }
        if (d.sqrMagnitude < 0.01f || Vector3.Angle(d, passage) > 100f) { if (restant > 0.25f) { Finir(); return; } }

        if (Actuelle == Facon.Resiste) { Resister(p, ici, restant, passage); return; }
        if (Actuelle == Facon.Tirer) { Contourner(p, ici, passage, d); return; }

        // Vers le milieu du passage, sans changer l'allure du joueur
        float milieu = p.jumelle != null ? p.largeur : p.largeur * 0.52f, ecart = milieu - ici.x;
        Vector3 aide = p.X * Mathf.Clamp(ecart * 1.6f, -0.45f, 0.45f);
        Vector3 cap = passage * Mathf.Max(0.6f, Vector3.Dot(d.normalized, passage)) + aide;
        Allure a = moteur.AllureVoulue;
        float force = d.magnitude < 0.01f ? 0.6f : d.magnitude;
        if (DeProfil) { SeFaufiler(p, ici, passage); return; }
        // Pas encore assez ouverte : il ralentit au lieu de traverser le battant
        float ouvert = p.Angle;
        if (ouvert < anglePassage && restant < 0.42f && restant > -0.1f)
        {
            float frein = Mathf.InverseLerp(0.2f, 0.42f, restant);
            if (p.Bloquee) Limiter(passage, Mathf.Lerp(0f, 2f, frein));
        }
        if (p.Bloquee) { Coince(p, restant); if (!EnCours) return; }
        if (Actuelle == Facon.Doucement) force *= 0.75f;
        moteur.Ordonner(cap.normalized * force, a);
        if (Time.time < ralentiJusqua) Limiter(passage, vitesseEpaule);
    }

    private void Limiter(Vector3 passage, float maximum)
    {
        Vector3 v = moteur.Vitesse;
        float avance = Vector3.Dot(v, passage);
        if (avance > maximum) moteur.ImposerVitesse(v - passage * (avance - maximum));
    }

    // Quelque chose derrière : de profil si l'ouverture suffit, sinon il renonce
    private void Coince(Porte p, float restant)
    {
        blocage += Time.deltaTime;
        if (p.Angle >= 32f)
        {
            DeProfil = true;
            rayonAvant = moteur.Corps.radius;
            moteur.Corps.radius = 0.17f; // de profil, il est plus étroit
            return;
        }
        if (blocage < 0.45f) return;
        resistante = p;
        Finir();
    }

    // De profil entre le bord du battant et le montant
    private void SeFaufiler(Porte p, Vector2 ici, Vector3 passage)
    {
        float a = p.Angle * Mathf.Deg2Rad, bordX = p.largeur * Mathf.Cos(a), bordY = p.largeur * Mathf.Sin(a);
        // D'abord le milieu de l'ouverture, puis assez loin du bord du battant pour le contourner
        float x = ici.y < 0.05f ? Mathf.Min(p.largeur - 0.2f, bordX + 0.24f) : ici.y < bordY + 0.15f ? bordX + 0.27f : ici.x;
        Vector3 cap = p.Monde(x, ici.y + 0.25f) - transform.position;
        cap.y = 0f;
        moteur.Ordonner(cap.normalized * 0.6f, Allure.Marche);
        moteur.FaceVers = passage;
        if (Time.time - debut > 3.5f) { resistante = p; Finir(); }
    }

    private float rayonAvant;

    // Le plus grand angle du battant sans qu'il touche le corps, ici et sur le chemin jusqu'à « but »
    private float LimiteDuBattant(Porte p, Vector2 ici, Vector2 but, float r)
    {
        float limite = float.PositiveInfinity;
        for (int i = 0; i <= 6; i++)
        {
            Vector2 c = Vector2.Lerp(ici, but, i / 6f);
            float R = c.magnitude;
            if (R > p.largeur + r || R <= r) continue;
            float ecart = Mathf.Asin(Mathf.Clamp01(r / R)) * Mathf.Rad2Deg;
            // Le corps dépasse de l'arc : c'est le bout du battant qui le touche
            if (R * R > p.largeur * p.largeur + r * r) ecart = Mathf.Acos(Mathf.Clamp((R * R + p.largeur * p.largeur - r * r) / (2f * R * p.largeur), -1f, 1f)) * Mathf.Rad2Deg;
            limite = Mathf.Min(limite, Mathf.Atan2(c.y, c.x) * Mathf.Rad2Deg - ecart);
        }
        return limite;
    }

    // Il attend ici que le battant passe devant lui
    private static Vector2 Attente(Porte p) => new Vector2(p.largeur + 0.16f, 0.88f);

    // Tirer : la poignée, un pas de côté pendant que le battant passe, puis l'ouverture
    private void Contourner(Porte p, Vector2 ici, Vector3 passage, Vector3 voulu)
    {
        float L = p.largeur;
        Vector2 attente = Attente(p), entree = new Vector2(L * 0.55f, 0.02f), sortie = new Vector2(L * 0.55f, -0.7f);
        if (etape == 0 && ((ici - attente).magnitude < 0.14f || p.Angle > 62f)) etape = 1;
        if (etape == 1 && ici.y < 0.16f) etape = 2;
        Vector2 but = etape == 0 ? attente : etape == 1 ? entree : sortie;
        // Le battant n'est pas encore passé : il attend sur le côté
        bool libre = p.Angle > 60f;
        if (etape == 1 && !libre && ici.y < 0.6f) but = attente;
        Vector3 cap = p.Monde(but.x, but.y) - transform.position;
        cap.y = 0f;
        float force = etape == 0 ? Mathf.Clamp01(cap.magnitude * 3f + 0.35f) : 1f;
        moteur.Ordonner(cap.normalized * force, allure == Allure.Trot || allure == Allure.Sprint ? Allure.Trot : Allure.Marche);
        moteur.FaceVers = etape < 2 && !libre ? passage : Vector3.zero;
        // Il freine, et son élan se reporte sur le pas de côté au lieu de l'emmener dans le battant
        if (etape < 2)
        {
            float v = moteur.VitesseSol, but2 = libre ? 2.8f : 2.2f;
            if (v > but2) v = Mathf.MoveTowards(v, but2, 26f * Time.deltaTime);
            moteur.ImposerVitesse(Vector3.RotateTowards(moteur.Vitesse.normalized, cap.normalized, 14f * Time.deltaTime, 0f) * v);
        }
        if (p.Bloquee) { blocage += Time.deltaTime; if (blocage > 0.5f && p.Angle < anglePassage) { resistante = p; Finir(); } }
    }

    // Verrouillée : la main secoue la poignée, il regarde la serrure
    private void Resister(Porte p, Vector2 ici, float restant, Vector3 passage)
    {
        // Assez près pour que la main arrive à la poignée, et un peu de son côté
        float x = Mathf.Clamp(p.largeur - 0.24f - ici.x, -0.4f, 0.4f);
        if (restant > 0.43f)
        {
            moteur.Ordonner((passage + p.X * x * 1.5f).normalized * Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(0.43f, 0.8f, restant)), Allure.Marche);
            Limiter(passage, Mathf.Lerp(0.5f, 2f, Mathf.InverseLerp(0.43f, 1f, restant)));
            return;
        }
        if (resisteDepuis < 0f) { resisteDepuis = Time.time; p.Resister(); }
        moteur.Ordonner(Vector3.zero, Allure.Marche);
        Limiter(passage, 0f);
        if (regard != null) regard.Attirer(1, p.Point(p.largeur - 0.07f, p.hauteurPoignee, ici.y < 0f ? 1f : -1f), 0.3f);
        if (Time.time - resisteDepuis > 0.55f) { resistante = p; Finir(); }
    }

    // ------------------------------------------------------------------
    // Le contact : appelé par la porte juste après le déplacement du corps
    // ------------------------------------------------------------------

    internal void Contact(Porte p, float dt)
    {
        if (!EnCours || Actuelle == Facon.Resiste) return;
        Vector2 ici = p.Local(transform.position);
        if (Actuelle == Facon.Tirer) { if (p == Porte) Tirer(p, ici, dt); return; }

        rayon = moteur.Corps.radius * (DeProfil ? 0.62f : 1f);
        float restant = -ici.y, avance = Mathf.Max(0.1f, Vector3.Dot(moteur.Vitesse, p.Z));
        // Distance où il la touche, et où elle doit être assez ouverte
        float loin = Actuelle switch { Facon.Epaule => 0.42f, Facon.AvantBras => 0.62f, Facon.Doucement => 0.7f, _ => 0.66f };
        if (p.Verrouillee && p.Angle < 2f)
        {
            if (restant > rayon + 0.12f) return;
            // Coup d'épaule sur une porte fermée à clé
            if (!p.Heurter()) { var recul = -p.Z; Finir(); agressif.Percuter(recul); return; }
        }
        if (restant > loin) return;
        if (!annoncee)
        {
            annoncee = true;
            debut = Time.time;
            p.Annoncer(Actuelle switch { Facon.Epaule => Bruit.Fort, Facon.Doucement => Bruit.Silencieux, _ => Bruit.Normal }, gameObject);
        }
        if (Actuelle == Facon.Epaule && !frappee)
        {
            frappee = true;
            ralentiJusqua = Time.time + dureeEpaule;
            p.Frapper(520f);
            if (p.jumelle != null) p.jumelle.Frapper(520f);
        }
        // La main l'ouvre à mesure que le corps avance, à bout de bras ; le corps, lui, ne la traverse jamais
        float guide = 0f;
        if (Actuelle != Facon.Epaule && ici.y < 0.3f && squelette.Valide)
        {
            var bras = squelette.Bras[MainDe(p)];
            Vector2 e = p.Local(bras.haut.position);
            float dy = bras.haut.position.y - p.Gonds.y - HauteurDeMain, allonge = Mathf.Sqrt(Mathf.Max(0.04f, bras.longueur * bras.longueur * 0.94f - dy * dy)) * (Actuelle == Facon.AvantBras ? 0.8f : 1f);
            // e.y ne recule pas quand le buste tourne : la porte ne revient pas sur la main
            if (e.y + allonge > 0f) guide = Mathf.Atan2(e.y + allonge, Mathf.Clamp(e.x, 0.4f, p.largeur - 0.12f)) * Mathf.Rad2Deg;
        }
        float place = AngleDuCorps(p, ici);
        p.Pousser(Mathf.Max(guide, place));
        // Elle revient sur lui après avoir tapé le mur : son bras ou son épaule l'amortit
        if (p.Vitesse < 0f && p.Angle < Mathf.Max(guide, place) + 6f) p.Retenir();
        // Le geste dure du premier contact au moment où la main la lâche
        if (!ouverte && p.Angle >= anglePassage && ici.y > 0.12f) { ouverte = true; DerniereDuree = Time.time - debut; }
    }

    private float HauteurDeMain => Actuelle == Facon.AvantBras ? 1.25f : Actuelle == Facon.Doucement ? 0.95f : 1.14f;

    // Quelle main pousse ce battant
    private int MainDe(Porte p)
    {
        if (ArmeEnMain) return 0;
        if (TelephoneEnMain) return 1;
        bool droite = LocalDroite(p, -1f);
        return p.jumelle != null ? (droite ? 0 : 1) : droite ? 1 : 0;
    }

    // Plus petit angle qui laisse la place au corps
    private float AngleDuCorps(Porte p, Vector2 ici)
    {
        float R = ici.magnitude, r = rayon + p.epaisseur * 0.5f + 0.015f;
        if (R <= r) return p.ouvertureMaximum;
        float phi = Mathf.Atan2(ici.y, ici.x) * Mathf.Rad2Deg, angle = phi + Mathf.Asin(r / R) * Mathf.Rad2Deg;
        // Le bout du battant est déjà derrière le corps
        if (R * Mathf.Cos((angle - phi) * Mathf.Deg2Rad) > p.largeur + 0.02f && R > p.largeur + r) return 0f;
        return ici.y < -r ? 0f : angle;
    }

    private void Tirer(Porte p, Vector2 ici, float dt)
    {
        float t = Time.time - debut, T = allure == Allure.Marche ? 0.9f : allure == Allure.Accroupi ? 1.2f : 0.6f;
        // Elle n'avance que s'il est à portée de la poignée
        float main = Vector2.Distance(ici, new Vector2(p.largeur, 0f));
        if (!annoncee)
        {
            if (main > 1.15f) { debut = Time.time; return; }
            annoncee = true;
            debut = Time.time;
            t = 0f;
            p.Annoncer(allure == Allure.Accroupi ? Bruit.Silencieux : allure == Allure.Marche ? Bruit.Normal : Bruit.Fort, gameObject);
        }
        float voulu = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f * T, 0.62f * T, t)) * 92f;
        // Le battant ne traverse pas le corps : il attend que celui-ci se soit décalé
        float r = 0.23f + p.epaisseur * 0.5f;
        if (etape == 0) voulu = Mathf.Min(voulu, Mathf.Max(0f, LimiteDuBattant(p, ici, Attente(p), r)));
        p.Pousser(voulu);
        if (!ouverte && p.Angle >= anglePassage) { ouverte = true; DerniereDuree = Time.time - debut; }
    }

    // ------------------------------------------------------------------
    // Les bras et le buste
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        bool pousseEpaule = EnCours && (Actuelle == Facon.Epaule || (BrasOccupes && Actuelle != Facon.Tirer && Actuelle != Facon.Resiste)) && Porte.Local(transform.position).y < 0.35f && Mathf.Abs(Porte.Local(transform.position).y) < 1.1f;
        epaule = Mathf.MoveTowards(epaule, pousseEpaule ? 1f : 0f, dt / (pousseEpaule ? 0.14f : 0.28f));
        if (epaule > 0.001f && squelette.Valide && squelette.Animator.enabled) TournerLEpaule();
        MainPosee = -1;
        if (!EnCours || Vise) return; // il vise : la main lâche la porte et l'arme se lève
        var p = Porte;
        Vector2 ici = p.Local(transform.position);
        if (Actuelle == Facon.Tirer)
        {
            if (BrasOccupes || p.Angle > 66f) return;
            Vector3 poignee = p.Point(p.largeur - 0.07f, p.hauteurPoignee, -1f);
            // La main du côté des gonds : il se place de l'autre côté du battant, qui passe devant lui
            int main = ArmeEnMain ? 0 : TelephoneEnMain ? 1 : LocalDroite(p, 1f) ? 0 : 1;
            Vector3 bras = poignee - squelette.Bras[main].haut.position;
            if (Vector3.Dot(bras, transform.forward) < 0.12f) return; // jamais en travers du corps ni derrière lui
            Poser(main, poignee, -p.FacePoussee, Vector3.up * 0.2f + p.Direction(p.Angle) * (main == 0 ? 1f : -1f) * (LocalDroite(p, 1f) ? 1f : -1f), 0.72f, 0.12f);
            return;
        }
        if (Actuelle == Facon.Resiste)
        {
            if (resisteDepuis < 0f && Mathf.Abs(ici.y) > 0.85f) return;
            float cote = ici.y < 0f ? 1f : -1f;
            float secousse = resisteDepuis < 0f ? 0f : Mathf.Sin((Time.time - resisteDepuis) * 28f) * 0.012f * Mathf.Clamp01(1.4f - (Time.time - resisteDepuis) * 2.2f);
            Poser(ArmeEnMain ? 0 : TelephoneEnMain || LocalDroite(p, ici.y) ? 1 : 0, p.Point(p.largeur - 0.07f, p.hauteurPoignee + secousse, cote) , p.FacePoussee * cote, p.Direction(p.Angle) * -1f + Vector3.up * 0.2f, 0.75f, 0.14f);
            return;
        }
        if (BrasOccupes || epaule > 0.4f || ici.y > 0.15f) return;
        float distance = -ici.y;
        if (distance > 0.95f) return;
        int c = MainDe(p);
        PousserAvec(p, c);
        if (p.jumelle != null && !ArmeEnMain && !TelephoneEnMain) PousserAvec(p.jumelle, 1 - c);
    }

    // La main glisse vers les gonds si le bord s'éloigne trop : elle reste sur le battant tant que le bras y arrive
    private void PousserAvec(Porte p, int c)
    {
        // Droit devant son épaule, puis plus près des gonds si le bras n'y arrive plus
        var bras = squelette.Bras[c];
        float portee = bras.longueur + 0.04f, devant = Mathf.Clamp(p.Local(bras.haut.position).x, 0.4f, p.largeur - 0.12f);
        for (float r = devant; r > 0.3f; r -= 0.05f)
        {
            Vector3 point = p.Point(r, HauteurDeMain, 1f);
            if ((point - bras.haut.position).magnitude > portee) continue;
            Poser(c, point, p.FacePoussee, Vector3.up + p.Direction(p.Angle) * (c == 0 ? 0.25f : -0.25f), 1f, 0.12f);
            return;
        }
    }

    private void Poser(int c, Vector3 point, Vector3 normale, Vector3 doigts, float portee, float duree)
    {
        var bras = squelette.Bras[c];
        if ((point - bras.haut.position).magnitude > bras.longueur + 0.06f * portee) return;
        MainPosee = c;
        mains.Poser(c, point, normale, doigts, 1f, duree);
    }

    // Buste tourné, épaule en avant, bras serré contre la poitrine
    private void TournerLEpaule()
    {
        float w = Mathf.SmoothStep(0f, 1f, epaule);
        angleEpaule = (coteEpaule == 1 ? -1f : 1f) * 42f * w;
        var dos = squelette.Colonne;
        Quaternion q = Quaternion.AngleAxis(angleEpaule / dos.Length, Vector3.up) * Quaternion.AngleAxis(10f * w / dos.Length, transform.right);
        foreach (var os in dos) os.rotation = q * os.rotation;
        squelette.Cou.rotation = Quaternion.AngleAxis(-angleEpaule * 0.8f, Vector3.up) * squelette.Cou.rotation;
        if (!BrasOccupes && dos.Length > 0) mains.PoserSurLeCorps(coteEpaule, dos[dos.Length - 1], new Vector3(coteEpaule == 1 ? 0.02f : -0.02f, 0.02f, 0.17f), Vector3.forward, new Vector3(coteEpaule == 1 ? -1f : 1f, 0.35f, 0f), w, 0.14f);
    }

    // ------------------------------------------------------------------
    // Après
    // ------------------------------------------------------------------

    private void Finir()
    {
        var p = Porte;
        if (p == null) { Actuelle = Facon.Rien; return; }
        Vector2 ici = p.Local(transform.position);
        bool passe = Actuelle == Facon.Tirer ? ici.y < 0f : ici.y > 0f;
        // En marchant, il la laisse se refermer derrière lui ; en courant, elle reste ouverte
        if (passe && moteur.VitesseSol < 2.3f) { p.Refermer(0.35f); if (p.jumelle != null) p.jumelle.Refermer(0.35f); }
        if (p.passeur == this) p.passeur = null;
        if (p.jumelle != null && p.jumelle.passeur == this) p.jumelle.passeur = null;
        enRappel = p;
        Actuelle = Facon.Rien;
        Porte = null;
        if (DeProfil) moteur.Corps.radius = rayonAvant;
        DeProfil = false;
        MainPosee = -1;
        candidate = null;
    }

    // Les collisions reviennent quand le battant et le corps ne se touchent plus. Touche E : fermer la porte.
    private void FermerDerriere()
    {
        if (enRappel != null && !Touche(enRappel) && !(enRappel.jumelle != null && Touche(enRappel.jumelle))) { Ignorer(enRappel, false); enRappel = null; }
        if (fermer == null || !fermer.WasPressedThisFrame() || commandes == null || !commandes.isActiveAndEnabled) return;
        if (vehicules != null && (vehicules.IsInVehicle || vehicules.VoitureProche)) return;
        var proche = OuverteACote();
        if (proche != null) proche.Refermer();
    }

    /// <summary>Une porte ouverte est à côté de lui : la touche E la ferme.</summary>
    public bool AFermer => OuverteACote() != null;

    private Porte OuverteACote()
    {
        Porte proche = null;
        float pres = 1.9f;
        foreach (var p in Porte.Toutes)
        {
            if (p == null || p.Angle < 5f) continue;
            float d = Vector3.Distance(transform.position, p.Monde(p.largeur * 0.5f, 0f));
            if (d < pres) (pres, proche) = (d, p);
        }
        return proche;
    }

    private bool Touche(Porte p)
    {
        Vector2 ici = p.Local(transform.position);
        Vector2 dir = new Vector2(Mathf.Cos(p.Angle * Mathf.Deg2Rad), Mathf.Sin(p.Angle * Mathf.Deg2Rad));
        float le = Mathf.Clamp(Vector2.Dot(ici, dir), 0f, p.largeur);
        return (ici - dir * le).magnitude < moteur.Corps.radius + p.epaisseur + 0.05f;
    }
}
