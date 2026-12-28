using UnityEngine;

/// <summary>Ce que fait celui qui aide un blessé.</summary>
public enum GesteDAide { Aucun, Soigner, Tirer, SeCacher, Fouiller }

/// <summary>
/// Le corps de celui qui aide : il se penche juste assez, ses mains vont à la plaie, ou sous les bras du blessé pour le tirer
/// (docs/ZONES_DU_CORPS.md, partie 3). Le même pour un allié et pour le joueur. Provisoire : pas encore d'animation, l'accroupi et l'IK suffisent.
/// </summary>
[DefaultExecutionOrder(44)] // après l'animation et la main sur sa propre plaie, avant les pieds et MainsIK
[RequireComponent(typeof(Squelette), typeof(MainsIK))]
[DisallowMultipleComponent]
public class GesteDeSoin : MonoBehaviour
{
    [Tooltip("Il ne se penche pas plus que cet angle, en degrés.")] [SerializeField] private float pencheMaximum = 58f;

    public GesteDAide Quoi { get; private set; }
    public EtatBlesse Blesse { get; private set; }
    /// <summary>Ses mains touchent le blessé : distance entre la paume la plus proche et sa place, en mètres, une fois l'image finie (essais).</summary>
    public float Ecart => Quoi is GesteDAide.Aucun or GesteDAide.SeCacher or GesteDAide.Fouiller ? 1f : Mathf.Min(Vector3.Distance(mains.PaumeReelle(0), mains.Mains[0].Point), Vector3.Distance(mains.PaumeReelle(1), mains.Mains[1].Point));

    /// <summary>Il a un genou à terre et soigne. Devient faux tout seul si autre chose l'interrompt (une balle, un choc).</summary>
    public bool AGenou => aGenou != null && aGenou.EnCours;

    private Squelette corps;
    private MainsIK mains;
    private Regard regard;
    private AnimationCorps animations;
    private GestionnaireEtats etats;
    private MoteurDeplacement moteur;
    private Etat aGenou;
    private float penche, depuis;

    private void Awake()
    {
        corps = GetComponent<Squelette>();
        mains = GetComponent<MainsIK>();
        TryGetComponent(out regard);
        TryGetComponent(out animations);
        TryGetComponent(out etats);
        TryGetComponent(out moteur);
        aGenou = new Etat("Soigner", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, DelaiDuHaut = 0.3f, IK = new Poids(1f, 0f, 1f, 0f), Fin = _ => SeRedresser() };
    }

    /// <summary>Il pose un genou à terre devant cette personne et s'occupe de sa plaie, jusqu'à Arreter. Faux : son corps est déjà pris.</summary>
    public bool SAgenouiller(EtatBlesse qui)
    {
        if (AGenou || !etats.Demander(aGenou)) return false;
        moteur.Arreter();
        animations.Jouer(Geste.Soigner, 0.45f);
        Commencer(GesteDAide.Soigner, qui);
        return true;
    }

    /// <summary>Un genou à terre, ramassé derrière un mur bas, jusqu'à Arreter. Faux : son corps est déjà pris.</summary>
    public bool SeCacher()
    {
        if (AGenou || !etats.Demander(aGenou)) return false;
        moteur.Arreter();
        animations.Jouer(Geste.Soigner, 0.35f);
        (Quoi, Blesse, depuis) = (GesteDAide.SeCacher, null, Time.time);
        return true;
    }

    /// <summary>Un genou à terre, les deux mains dans quelque chose au sol (une bouche d'égout), jusqu'à Arreter. Faux : son corps est déjà pris.</summary>
    public bool Fouiller(Vector3 ou)
    {
        if (AGenou || !etats.Demander(aGenou)) return false;
        moteur.Arreter();
        animations.Jouer(Geste.Soigner, 0.45f);
        (Quoi, Blesse, depuis, fouille) = (GesteDAide.Fouiller, null, Time.time, ou);
        return true;
    }
    private Vector3 fouille;

    // Une main racle pendant que l'autre tire
    private float Fouiller()
    {
        float t = Time.time - depuis;
        if (regard != null) regard.Attirer(1, fouille, 0.3f);
        for (int c = 0; c < 2; c++)
        {
            float a = t * 4.2f + c * Mathf.PI;
            Vector3 p = fouille + transform.right * ((c == 0 ? -0.12f : 0.12f) + 0.03f * Mathf.Cos(a)) + transform.forward * (0.09f * Mathf.Sin(a)) + Vector3.up * (0.06f + 0.05f * Mathf.Max(0f, Mathf.Cos(a)));
            mains.Poser(c, p, Vector3.up, transform.forward, 1f, 0.3f, Doigts.Detendus);
            mains.Reserver(c);
        }
        return Mathf.Max(Manque(0, fouille), Manque(1, fouille));
    }

    private void SeRedresser()
    {
        Quoi = GesteDAide.Aucun;
        Blesse = null;
        if (animations.GesteEnCours == Geste.Soigner) animations.FinirLeGeste(0.45f);
        moteur.Arreter();
        if (regard != null) regard.YawVoulu = transform.eulerAngles.y;
    }

    /// <summary>À genou : il se tourne vers la plaie et vient à la bonne distance, sans marcher. À rappeler à chaque image.</summary>
    public void SePlacer(float distance = 0.5f)
    {
        if (!AGenou || Blesse == null) return;
        Vector3 v = Vector3.ProjectOnPlane(PointASoigner(Blesse) - transform.position, Vector3.up);
        if (v.sqrMagnitude < 0.0025f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(v), 200f * Time.deltaTime);
        float ecart = v.magnitude - distance;
        if (Mathf.Abs(ecart) > 0.04f && aGenou.Temps < 1f) moteur.AvancerAuSol(v.normalized * (Mathf.Clamp(ecart * 4f, -1f, 1f) * Time.deltaTime));
    }

    public static GesteDeSoin De(GameObject qui) => qui.TryGetComponent<GesteDeSoin>(out var g) ? g : qui.AddComponent<GesteDeSoin>();

    public void Commencer(GesteDAide quoi, EtatBlesse qui)
    {
        if (Quoi == quoi && Blesse == qui) return;
        (Quoi, Blesse, depuis) = (quoi, qui, Time.time);
    }

    public void Arreter() { Quoi = GesteDAide.Aucun; Blesse = null; if (AGenou) etats.Terminer(aGenou); }

    /// <summary>L'endroit à soigner : la plaie la plus grave, sinon la poitrine.</summary>
    public static Vector3 PointASoigner(EtatBlesse qui)
    {
        Blessures.Plaie pire = null;
        foreach (var p in qui.Blessures.Plaies) if (p.os != null && !p.soignee && (pire == null || CalculImpact.Rang(p.zone) < CalculImpact.Rang(pire.zone))) pire = p;
        return pire != null ? pire.Point : qui.Corps.Squelette.Colonne[^1].position;
    }

    private void OnDisable() { Arreter(); penche = 0f; }

    private void LateUpdate()
    {
        if (Quoi == GesteDAide.Aucun && penche <= 0f || !corps.Valide || !corps.Animator.enabled) return;
        Vector3 droite = transform.right;
        if (penche > 0f)
        {
            foreach (var os in corps.Colonne) os.rotation = Quaternion.AngleAxis(penche / corps.Colonne.Length, droite) * os.rotation;
            corps.Tete.rotation = Quaternion.AngleAxis(-penche * 0.25f, droite) * corps.Tete.rotation;
        }
        float manque = -1f;
        if (Quoi != GesteDAide.Aucun && Blesse != null && Blesse.Corps.Squelette.Valide)
            manque = Quoi == GesteDAide.Tirer ? Attraper() : Soigner();
        else if (Quoi == GesteDAide.Fouiller) manque = Fouiller();
        penche = Quoi == GesteDAide.Aucun ? Mathf.MoveTowards(penche, 0f, 90f * Time.deltaTime) : Quoi == GesteDAide.SeCacher ? Mathf.MoveTowards(penche, 34f, 100f * Time.deltaTime) : Mathf.Clamp(penche + Mathf.Clamp(manque * 500f, -40f, 110f) * Time.deltaTime, 0f, pencheMaximum);
    }

    // Une main presse la plaie, l'autre travaille autour : elle essuie, puis enroule le bandage
    private float Soigner()
    {
        Vector3 p = PointASoigner(Blesse);
        float t = Time.time - depuis;
        int presse = Vector3.Dot(p - transform.position, transform.right) > 0f ? 0 : 1; // celle de l'autre côté : les bras ne se croisent pas
        Vector3 devant = transform.forward, haut = Vector3.up;
        if (regard != null) regard.Attirer(1, p, 0.3f);
        mains.Poser(presse, p + haut * (0.012f + 0.008f * Mathf.Sin(t * 5f)), haut, devant + transform.right * (presse == 0 ? 0.5f : -0.5f), 1f, 0.35f);
        float angle = t * (t < 2f ? 3.2f : 5.5f), r = t < 2f ? 0.05f : 0.085f;
        Vector3 autour = transform.right * (Mathf.Cos(angle) * r) + devant * (Mathf.Sin(angle) * r) + haut * (0.05f + 0.025f * Mathf.Sin(angle * 0.5f));
        mains.Poser(1 - presse, p + autour, haut, devant + transform.right * (presse == 0 ? -0.4f : 0.4f), 1f, 0.5f, Doigts.Detendus);
        mains.Reserver(0);
        mains.Reserver(1);
        return Mathf.Max(Manque(0, p), Manque(1, p));
    }

    // Sous les bras, pour le tirer en reculant
    private float Attraper()
    {
        var b = Blesse.Corps.Squelette.Bras;
        bool croise = Vector3.Dot(b[0].haut.position - b[1].haut.position, transform.right) > 0f;
        float manque = -1f;
        for (int c = 0; c < 2; c++)
        {
            Vector3 p = b[croise ? 1 - c : c].haut.position, versLui = Vector3.ProjectOnPlane(transform.position - p, Vector3.up).normalized;
            p += versLui * 0.05f + Vector3.up * 0.02f;
            mains.Poser(c, p, (versLui * 0.5f + Vector3.up).normalized, Vector3.down + transform.right * (c == 0 ? 0.4f : -0.4f), 1f, 0.3f, Doigts.Detendus);
            mains.Reserver(c);
            manque = Mathf.Max(manque, Manque(c, p));
        }
        if (regard != null) regard.Attirer(1, Blesse.Corps.Squelette.Tete.position, 0.3f);
        return manque;
    }

    private float Manque(int c, Vector3 p) => Vector3.Distance(corps.Bras[c].haut.position, p) - corps.Bras[c].longueur * 0.9f;
}
