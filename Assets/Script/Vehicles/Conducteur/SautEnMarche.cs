using UnityEngine;

/// <summary>
/// Quitter une voiture qui roule (docs/VOITURE.md, partie 4) : il ouvre, se jette dehors et garde la vitesse de la voiture.
///  - de 2 à 30 km/h : il se reçoit en roulade ;
///  - plus vite : il s'effondre, avec (vitesse - 30) × 1,5 points de dégâts.
/// La voiture continue sur sa lancée (VoitureAbandonnee). Ajouté tout seul par PlayerVehicleInteraction.
/// </summary>
[DefaultExecutionOrder(-4)] // juste après EntreeSortie, avant CorpsConducteur
[RequireComponent(typeof(EntreeSortie), typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public class SautEnMarche : MonoBehaviour
{
    [Tooltip("Au-delà de cette vitesse, en km/h, il s'effondre au lieu de rouler.")] [SerializeField] private float vitesseDeRoulade = 30f;
    [Tooltip("Points de dégâts par km/h au-delà.")] [SerializeField] private float degatsParKmh = 1.5f;
    [Tooltip("Vitesse à laquelle il s'écarte de la voiture, en m/s.")] [SerializeField] private float elanDeCote = 2.4f;
    [Tooltip("Durée du geste, du premier mouvement au saut, en secondes.")] [SerializeField] private float duree = 0.62f;

    /// <summary>Il est en train de se jeter dehors.</summary>
    public bool EnCours { get; private set; }
    public float Temps => t;
    /// <summary>Vitesse de la voiture au moment du dernier saut, en km/h.</summary>
    public float DerniereVitesse { get; private set; }
    /// <summary>Il a quitté la voiture : vrai = en roulade, faux = effondré.</summary>
    public event System.Action<bool> Dehors;

    private EntreeSortie geste;
    private CorpsConducteur corps;
    private MainsVolant mains;
    private GestesHabitacle gestes;
    private PlayerVehicleInteraction lien;
    private ThirdPersonController personnage;
    private Etat etat;

    private Habitacle h;
    private Portiere porte;
    private float t;
    private Vector3 assise;
    private float dossier;
    private bool ouverte;
    private System.Action suite;

    private void Awake()
    {
        geste = GetComponent<EntreeSortie>();
        corps = GetComponent<CorpsConducteur>();
        mains = GetComponent<MainsVolant>();
        gestes = GetComponent<GestesHabitacle>();
        lien = GetComponent<PlayerVehicleInteraction>();
        personnage = GetComponent<ThirdPersonController>();
        etat = new Etat("Se jeter dehors", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, Duree = 1.5f, PartEngagee = 2f, IK = new Poids(), Fin = Interrompu };
    }

    /// <summary>Points de dégâts d'un saut à cette vitesse.</summary>
    public float Degats(float kmh) => Mathf.Max(0f, kmh - vitesseDeRoulade) * degatsParKmh;

    /// <summary>Se jette dehors, du côté du conducteur. Faux si la portière ne s'ouvre pas assez ou si quelque chose est tout contre la voiture.</summary>
    public bool Sauter()
    {
        if (EnCours || geste.Occupe || !corps.Assis || !corps.Conduit || corps.Libre.HasValue) return false;
        h = corps.Voiture;
        porte = Portiere.De(h, -1);
        if (porte.Existe && porte.AngleLibre() < 45f) return false;
        // Un mur ou une voiture juste à côté : sauter serait se jeter dessus
        Vector3 v = h.Conduite.Corps.linearVelocity, dehors = -h.transform.right;
        if (Physics.SphereCast(h.transform.TransformPoint(new Vector3(-0.95f, 0.75f, -0.2f)), 0.3f, dehors + v * 0.12f, out var mur, 1.1f, ~0, QueryTriggerInteraction.Ignore) && !mur.collider.transform.IsChildOf(h.transform)) return false;
        if (!geste.Confier(this)) return false;
        EnCours = true;
        t = 0f;
        ouverte = false;
        suite = null;
        assise = corps.PostureAssise().bassin;
        dossier = corps.Dossier;
        if (gestes != null) gestes.Partir(true);
        return true;
    }

    // La portière qu'il vient d'ouvrir est juste devant lui : sans cela il bute dedans et perd tout son élan
    private void Traverser(Habitacle voiture)
    {
        Degager();
        var sien = GetComponent<CharacterController>();
        foreach (var c in voiture.GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger || !c.enabled || c is WheelCollider || c.transform.IsChildOf(transform)) continue;
            Physics.IgnoreCollision(sien, c, true);
            traverses.Add(c);
        }
        GetComponent<MoteurDeplacement>().Quittee = voiture.transform;
        debutTraversee = Time.time;
    }
    private readonly System.Collections.Generic.List<Collider> traverses = new System.Collections.Generic.List<Collider>();
    private static readonly Collider[] autour = new Collider[32];
    private float debutTraversee;

    // La voiture redevient solide pour lui dès qu'il ne la touche plus
    private void FixedUpdate()
    {
        if (traverses.Count == 0 || Time.time - debutTraversee < 0.25f) return;
        if (Time.time - debutTraversee < 2.5f)
        {
            int n = Physics.OverlapCapsuleNonAlloc(transform.position + Vector3.up * 0.35f, transform.position + Vector3.up * 1.4f, 0.36f, autour, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (traverses.Contains(autour[i])) return;
        }
        Degager();
    }

    private void Degager()
    {
        if (traverses.Count == 0) return;
        var sien = GetComponent<CharacterController>();
        foreach (var c in traverses) if (c != null && sien != null) Physics.IgnoreCollision(sien, c, false);
        traverses.Clear();
        if (TryGetComponent(out MoteurDeplacement moteur)) moteur.Quittee = null;
    }
    private void OnDisable() => Degager();

    private void Update()
    {
        if (suite == null) return;
        var s = suite; suite = null; s();
    }

    private void LateUpdate()
    {
        if (!EnCours || suite != null) return;
        if (!corps.Assis || h == null || !geste.EstConfieA(this)) { Arreter(); return; }
        t += Time.deltaTime;
        // Encore attaché : la main droite défait la boucle pendant que la gauche va au loquet
        if (t > 0.20f && t < 0.6f && gestes != null && !gestes.PretASortir && attendu < 0.7f) { attendu += Time.deltaTime; t = 0.20f; }

        float u = Mathf.InverseLerp(0.20f, duree, t), s = u * u * (3f - 2f * u);
        if (t < 0.20f || !ouverte)
        {
            if (mains.Preter(0, this) && h.Trouver(porte.Loquet, out var p, out var n, out var d) && porte.Existe)
                corps.Mains[0].Viser("loquet", Prise.Sur(0, corps.Local(p), -h.transform.InverseTransformDirection(n), h.transform.InverseTransformDirection(d), 0.016f, corps.Corps.Doigts[0].LongueurPaume * 0.95f, Doigts.Pince), 0.15f, new Vector3(0.3f, 0.2f, 0f), 0.03f);
        }
        if (porte.Existe)
        {
            porte.TirerLoquet(t is > 0.12f and < 0.35f ? 1f : 0f);
            if (!ouverte && t >= 0.20f) { ouverte = true; porte.Lancer(330f); }
        }
        else ouverte = true;
        if (t < 0.20f) return;
        // Sa main la garde en butée jusqu'à ce qu'il soit passé
        if (porte.Existe && s < 0.75f && porte.Angle > porte.Maximum - 4f) porte.Tenir(porte.Maximum);

        if (!corps.Libre.HasValue)
        {
            // Il quitte le volant : la voiture n'a plus de conducteur, et continue seule
            if (gestes != null) gestes.Quitter();
            mains.Rendre(0, this);
            corps.Libre = corps.PostureAssise();
            corps.Raccorder(0.12f);
            personnage.Etats.Demander(etat);
            lien.LacherLeVolant();
            VoitureAbandonnee.Laisser(h);
        }
        // Le bassin passe le seuil, l'épaule d'abord, le dos rond
        corps.Libre = new CorpsConducteur.Posture
        {
            bassin = Vector3.Lerp(assise, new Vector3(-1.12f, assise.y + 0.08f, assise.z - 0.10f), s * s * 0.55f + s * 0.45f) + Vector3.up * (0.06f * Mathf.Sin(s * Mathf.PI)),
            lacet = -80f * s, // face au dehors : plus en avant, sa tête passerait à travers la portière
            dos = Mathf.Lerp(dossier, -34f, s), cote = -30f * Mathf.Sin(Mathf.Min(1f, s * 1.25f) * Mathf.PI * 0.75f), courbe = 30f * s, assise = Mathf.Lerp(1f, 0.55f, s),
        };
        corps.Regard = Vector2.Lerp(corps.Regard, new Vector2(-46f, -26f), 1f - Mathf.Exp(-14f * Time.deltaTime));
        // La main gauche pousse la portière, la droite s'arrache au volant ; au bout, les deux bras passent devant lui
        if (s < 0.55f && porte.Existe && h.Trouver(porte.Tirage, out var tp, out var tn, out var td))
            corps.Mains[0].Viser("pousse", Prise.Sur(0, corps.Local(tp), -h.transform.InverseTransformDirection(tn), h.transform.InverseTransformDirection(td), 0.03f, 0.08f, Doigts.Plats), 0.10f);
        else Devant(0);
        if (s < 0.35f) corps.Mains[1].Viser(MainsVolant.Cercle, mains.SurLeVolant(1, 60f + h.AngleVolant, mains.Serres(1, h)), 0.12f);
        else Devant(1);
        // Le pied gauche trouve le bas de caisse et pousse, l'autre suit
        corps.Pieds[0].Viser("seuil", new Vector3(-0.80f, 0.30f, assise.z + 0.38f), new Vector3(-0.8f, -0.2f, 0.6f), 0.20f, 0.10f);
        if (s > 0.3f) corps.Pieds[1].Viser("suit", new Vector3(-0.55f, 0.33f, assise.z + 0.42f), new Vector3(-0.5f, -0.3f, 0.7f), 0.20f, 0.10f);
        transform.SetPositionAndRotation(h.transform.TransformPoint(new Vector3(corps.Libre.Value.bassin.x, 0f, corps.Libre.Value.bassin.z)), h.transform.rotation);
        if (t >= duree) suite = Lacher; // au début de l'image suivante : la pose se raccorde
    }
    private float attendu;

    // Les bras se ramènent devant la tête
    private void Devant(int c)
    {
        var l = corps.Libre.Value;
        Quaternion r = Quaternion.Euler(0f, l.lacet, 0f);
        float cote = c == 0 ? -1f : 1f;
        Vector3 point = l.bassin + r * new Vector3(cote * 0.17f, 0.42f, 0.46f);
        corps.Mains[c].Viser("devant", new Prise { poignet = point, rotation = r * Quaternion.LookRotation(new Vector3(-cote * 0.35f, 0.25f, 1f), Vector3.up), doigts = Doigts.Detendus }, 0.16f);
    }

    // Il n'est plus dans la voiture : il garde sa vitesse, plus l'élan de son saut
    private void Lacher()
    {
        var voiture = h;
        Vector3 v = voiture.Conduite.Corps.linearVelocity, cote = Vector3.ProjectOnPlane(-voiture.transform.right, Vector3.up).normalized;
        float kmh = DerniereVitesse = Vector3.ProjectOnPlane(v, Vector3.up).magnitude * 3.6f;
        Vector3 depart = v + cote * elanDeCote;
        var passager = voiture.GetComponent<EnterableVehicle>();
        Vector3 bassin = corps.Monde(corps.Libre.Value.bassin);
        bool roule = kmh <= vitesseDeRoulade;
        // Debout à côté, sur le vrai sol : assez loin pour que la caisse ne le touche plus
        Vector3 pieds = bassin + cote * (roule ? 0.42f : 0f);
        pieds.y = lien.SolSous(pieds, passager, out float y) ? y : voiture.transform.position.y;
        Finir();
        lien.Debarquer(pieds, Quaternion.LookRotation(Vector3.ProjectOnPlane(depart, Vector3.up)));
        var mou = GetComponent<PlayerRagdoll>();
        mou.EviterLaVoiture(passager, 1.2f);
        if (roule)
        {
            Traverser(voiture);
            GetComponent<MoteurDeplacement>().ImposerVitesse(Vector3.ProjectOnPlane(depart, Vector3.up), -1f);
            if (TryGetComponent(out SautAgressif roulade) && roulade.RoulerDehors(depart)) { Dehors?.Invoke(true); return; }
        }
        // Trop vite pour rouler (ou pas la place) : il part comme il est
        if (!mou.KnockDown(depart + Vector3.up * 0.6f, 0.96f, 1.03f)) return;
        mou.SortirDe(voiture.gameObject);
        mou.IgnorerLesChocs(1.5f); // la blessure du saut est déjà comptée
        float degats = Degats(kmh);
        if (degats > 0f && TryGetComponent(out Sante sante)) sante.RecevoirDegats(degats, voiture.gameObject);
        Dehors?.Invoke(false);
    }

    private void Finir()
    {
        EnCours = false;
        attendu = 0f;
        geste.Reprendre(this);
        personnage.Etats.Terminer(etat);
    }

    /// <summary>Abandonne le geste (tests, téléportation).</summary>
    public void Arreter() { if (!EnCours) return; suite = null; mains.Rendre(0, this); Finir(); }

    // Un choc violent pendant le saut : il tombe dehors
    private void Interrompu(bool interrompu) { if (interrompu && EnCours && suite == null) suite = Lacher; }
}
