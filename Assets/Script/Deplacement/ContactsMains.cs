using UnityEngine;

/// <summary>
/// Les mains vont au contact du décor quand elles sont libres (docs/DEPLACEMENT.md, partie 10) : effleurer un mur tout proche,
/// suivre une rampe, et se mettre un peu de profil dans une ruelle étroite. Jamais deux fois de suite un mur en moins de 3 s.
/// </summary>
[DefaultExecutionOrder(57)] // après l'animation et le regard, avant MainsIK
[RequireComponent(typeof(MoteurDeplacement), typeof(MainsIK), typeof(Squelette))]
[DisallowMultipleComponent]
public class ContactsMains : MonoBehaviour
{
    [Tooltip("Distance entre l'épaule et le mur pour l'effleurer, en mètres.")] [SerializeField] private float distanceMur = 0.4f;
    [Tooltip("Temps entre deux contacts avec un mur, en secondes.")] [SerializeField] private float repos = 3f;
    [Tooltip("Durée d'un contact, au moins et au plus.")] [SerializeField] private Vector2 duree = new Vector2(1.2f, 2.6f);
    [Tooltip("Distance entre le corps et une rampe pour y poser la main.")] [SerializeField] private float distanceRampe = 0.75f;
    [Tooltip("Largeur d'une ruelle où il se met de profil, et angle du buste.")] [SerializeField] private float ruelle = 1f, angleProfil = 26f;

    public enum Contact { Rien, Mur, Rampe }
    public readonly Contact[] Mains = new Contact[2];
    /// <summary>Moment où la main a quitté un mur pour la dernière fois.</summary>
    public float DernierMur { get; private set; } = float.NegativeInfinity;
    /// <summary>De profil dans une ruelle, de 0 à 1.</summary>
    public float Profil { get; private set; }

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private MainsIK ik;
    private Squelette squelette;
    private PasserPorte porte;
    private ArmeAFeu arme;
    private PostureTir posture;
    private InventaireArmes inventaire;
    private readonly float[] fin = new float[2];
    private readonly Vector3[] points = new Vector3[2], normales = new Vector3[2];
    private Rampe rampe;
    private float coteProfil = 1f;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        ik = GetComponent<MainsIK>();
        squelette = GetComponent<Squelette>();
    }

    private void Start()
    {
        porte = GetComponent<PasserPorte>();
        arme = GetComponent<ArmeAFeu>();
        posture = GetComponent<PostureTir>();
        inventaire = GetComponent<InventaireArmes>();
    }

    private bool Libre(int c)
    {
        if (ik.EstReservee(c) || etats.Corps != null || !etats.HautLibre || (arme != null && arme.Occupee) || (porte != null && porte.EnCours)) return false;
        if (inventaire != null && (inventaire.CaseVoulue != 0 || inventaire.CaseEnMain != 0))
            // L'arme reste dans la main droite ; levée, elle occupe les deux
            if (c == 1 || (posture != null && posture.Actuelle != Posture.AuRepos)) return false;
        return true;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        bool possible = moteur.enabled && !moteur.Pilote && moteur.AuSol && squelette.Valide && squelette.Animator.enabled;
        bool marche = possible && moteur.VitesseSol > 0.4f && moteur.VitesseSol < 2.3f && moteur.FaceVers == Vector3.zero;
        DeProfil(possible && moteur.VitesseSol > 0.2f && moteur.VitesseSol < 4.5f && etats.Corps == null && moteur.FaceVers == Vector3.zero, dt);
        for (int c = 0; c < 2; c++)
        {
            if (!marche || !Libre(c)) { Quitter(c); continue; }
            if (Main(c)) continue;
            Mur(c, dt);
        }
    }

    // La rampe : la main la suit, un peu en avant du corps, et la lâche au bout
    private bool Main(int c)
    {
        Vector3 cote = transform.right * (c == 0 ? -1f : 1f);
        Rampe trouvee = null;
        Vector3 ou = default, sens = default;
        foreach (var r in Rampe.Toutes)
        {
            if (r == null || !r.Suivre(transform.position, transform.forward, 0.24f, out Vector3 p, out Vector3 s)) continue;
            Vector3 ecart = p - transform.position;
            float lateral = Vector3.Dot(ecart, cote), h = p.y - transform.position.y;
            if (lateral < 0.18f || lateral > distanceRampe || h < 0.65f || h > 1.35f || Mathf.Abs(Vector3.Dot(transform.forward, new Vector3(s.x, 0f, s.z).normalized)) < 0.8f) continue;
            (trouvee, ou, sens) = (r, p, s);
            break;
        }
        if (trouvee == null) { if (Mains[c] == Contact.Rampe) Mains[c] = Contact.Rien; return false; }
        Mains[c] = Contact.Rampe;
        rampe = trouvee;
        Vector3 dessus = Vector3.Cross(sens, Vector3.Cross(Vector3.up, sens)).normalized;
        ik.Poser(c, ou + dessus * rampe.rayon, dessus - cote * 0.25f, sens, 1f, 0.22f);
        return true;
    }

    private void Mur(int c, float dt)
    {
        Vector3 cote = transform.right * (c == 0 ? -1f : 1f);
        var bras = squelette.Bras[c];
        Vector3 epaule = new Vector3(bras.haut.position.x, transform.position.y + moteur.Hauteur * 0.62f, bras.haut.position.z);
        bool touche = moteur.Rayon(epaule - cote * 0.1f + transform.forward * 0.16f, cote, distanceMur + 0.1f, out var mur)
                      && Mathf.Abs(mur.normal.y) < 0.3f && Mathf.Abs(Vector3.Dot(mur.normal, transform.forward)) < 0.35f;
        if (Mains[c] == Contact.Rien)
        {
            if (!touche || Time.time - DernierMur < repos || Mains[1 - c] == Contact.Mur) return;
            Mains[c] = Contact.Mur;
            fin[c] = Time.time + Random.Range(duree.x, duree.y);
            (points[c], normales[c]) = (mur.point, mur.normal);
        }
        if (!touche || Time.time > fin[c]) { Quitter(c); return; }
        // Le bout des doigts glisse sur le mur avec la marche
        points[c] = Vector3.Lerp(points[c] + moteur.Vitesse * dt, mur.point, 1f - Mathf.Exp(-10f * dt));
        normales[c] = Vector3.Slerp(normales[c], mur.normal, 1f - Mathf.Exp(-10f * dt));
        ik.Poser(c, points[c] + normales[c] * 0.004f, normales[c], transform.forward * 0.8f + Vector3.up * 0.55f, 1f, 0.35f);
    }

    private void Quitter(int c)
    {
        if (Mains[c] == Contact.Mur) DernierMur = Time.time;
        Mains[c] = Contact.Rien;
    }

    /// <summary>Il tourne l'épaule pour passer entre des gens, ou au ras de quelqu'un.</summary>
    public bool EntreDesGens { get; private set; }

    // Quelqu'un tout près, devant ou à côté : il recule l'épaule de ce côté. cote : 1 = droite.
    private bool Foule(out float cote)
    {
        cote = 1f;
        float gauche = 9f, droite = 9f;
        foreach (var p in PedestrianAI.All)
        {
            if (p == null || p.CurrentState is PedestrianAI.State.Ragdoll or PedestrianAI.State.Dead) continue;
            Vector3 v = transform.InverseTransformPoint(p.transform.position);
            float x = Mathf.Abs(v.x);
            if (Mathf.Abs(v.y) > 1.2f || v.z < -0.3f || v.z > 1.5f || x > 1f) continue;
            if (v.x < 0f) gauche = Mathf.Min(gauche, x); else droite = Mathf.Min(droite, x);
        }
        cote = droite < gauche ? 1f : -1f;
        return Mathf.Min(gauche, droite) < 0.75f;
    }

    // Moins d'1 m entre les deux murs : le buste tourne un peu, la tête reste vers l'avant
    private void DeProfil(bool possible, float dt)
    {
        bool etroit = false;
        if (possible)
        {
            Vector3 o = transform.position + Vector3.up * (moteur.Hauteur * 0.65f);
            if (moteur.Rayon(o, transform.right, ruelle, out var d) && moteur.Rayon(o, -transform.right, ruelle, out var g) && d.distance + g.distance < ruelle)
            {
                etroit = true;
                if (Profil <= 0f) coteProfil = d.distance > g.distance ? 1f : -1f;
            }
        }
        if (porte != null && porte.DeProfil) etroit = true;
        float cotePersonne = 0f;
        EntreDesGens = possible && !etroit && Foule(out cotePersonne);
        if (EntreDesGens) { etroit = true; if (Profil <= 0f) coteProfil = cotePersonne; }
        Profil = Mathf.MoveTowards(Profil, etroit ? 1f : 0f, dt / 0.35f);
        if (Profil <= 0f || !squelette.Valide) return;
        float angle = Mathf.SmoothStep(0f, 1f, Profil) * angleProfil * coteProfil;
        var dos = squelette.Colonne;
        foreach (var os in dos) os.rotation = Quaternion.AngleAxis(angle / dos.Length, Vector3.up) * os.rotation;
        squelette.Cou.rotation = Quaternion.AngleAxis(-angle * 0.85f, Vector3.up) * squelette.Cou.rotation;
    }
}
