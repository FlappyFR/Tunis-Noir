using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Force d'un bruit, pour les PNJ.</summary>
public enum Bruit { Silencieux, Normal, Fort }

/// <summary>
/// Une porte battante, avec une masse (docs/DEPLACEMENT.md, partie 10). À placer en bas, sur les gonds : l'axe rouge va vers la poignée,
/// l'axe bleu montre le côté où elle s'ouvre (ou l'inverse si « ouvreVersLAvant » est décoché).
/// Son angle suit ce qui la pousse, jamais une durée. Elle s'arrête contre ce qu'elle rencontre : c'est toujours elle qui cède.
/// </summary>
[DefaultExecutionOrder(20)] // après le moteur du personnage
[DisallowMultipleComponent]
public class Porte : MonoBehaviour
{
    public enum Verrou { Aucun, Ferme, Fragile }

    [Tooltip("Le panneau qui tourne. Son origine est sur les gonds.")] public Transform battant;
    public float largeur = 0.9f, hauteur = 2.05f, epaisseur = 0.045f, hauteurPoignee = 1.02f;
    public bool ouvreVersLAvant = true;
    [Tooltip("Angle où elle tape le mur, en degrés.")] public float ouvertureMaximum = 105f;
    [Tooltip("Ralentissement dans les gonds, en degrés par seconde².")] [SerializeField] private float frottement = 90f;
    public Verrou verrou;
    [Tooltip("Coups d'épaule avant qu'un verrou fragile cède.")] [SerializeField] private int coupsAvantDeCeder = 3;
    [Tooltip("L'autre battant d'une double porte.")] public Porte jumelle;
    [Header("Sons (facultatifs)")]
    [SerializeField] private AudioClip poignee;
    [SerializeField] private AudioClip claque, ferme, bloquee;

    /// <summary>Une porte s'ouvre : laquelle, avec quel bruit, par qui. Pour que les PNJ puissent l'entendre.</summary>
    public static event Action<Porte, Bruit, GameObject> PorteOuverte;
    public static readonly List<Porte> Toutes = new List<Porte>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Toutes.Clear(); PorteOuverte = null; }

    /// <summary>Ouverture en degrés : 0 = fermée.</summary>
    public float Angle { get; private set; }
    /// <summary>Vitesse du battant, en degrés par seconde (positive : elle s'ouvre).</summary>
    public float Vitesse { get; private set; }
    /// <summary>Quelque chose l'empêche de tourner en ce moment.</summary>
    public bool Bloquee { get; private set; }
    public int Coups { get; private set; }
    public bool Verrouillee => verrou != Verrou.Aucun;
    /// <summary>Dernier retour après avoir tapé le mur, en degrés (tests).</summary>
    public float DernierRebond { get; private set; }

    /// <summary>Celui qui passe : elle ne s'arrête pas contre lui, c'est lui qui la guide.</summary>
    internal PasserPorte passeur;

    private Collider panneau;
    private readonly HashSet<Collider> voisins = new HashSet<Collider>();
    private readonly Collider[] touches = new Collider[16];
    private float demande = -1f, vitesseMaximum = 600f, refermeA = float.PositiveInfinity, sommetApresChoc = -1f, retentative;
    private bool fermeture, retenue;
    private AudioSource source;

    public Vector3 Gonds => transform.position;
    public Vector3 X => transform.right;
    /// <summary>Côté où elle s'ouvre.</summary>
    public Vector3 Z => ouvreVersLAvant ? transform.forward : -transform.forward;
    private Quaternion Tour(float angle) => Quaternion.AngleAxis(ouvreVersLAvant ? -angle : angle, Vector3.up);
    public Vector3 Direction(float angle) => Tour(angle) * X;
    /// <summary>Perpendiculaire au battant, du côté où on le pousse.</summary>
    public Vector3 FacePoussee => Tour(Angle) * -Z;
    /// <summary>Place d'un point du monde : distance le long du mur depuis les gonds, et distance du côté où elle s'ouvre.</summary>
    public Vector2 Local(Vector3 p) => new Vector2(Vector3.Dot(p - Gonds, X), Vector3.Dot(p - Gonds, Z));
    public Vector3 Monde(float x, float z) => Gonds + X * x + Z * z;
    /// <summary>Point du battant. cote : 1 = face que l'on pousse, -1 = face que l'on tire.</summary>
    public Vector3 Point(float rayon, float h, float cote) => Gonds + Direction(Angle) * rayon + Vector3.up * h + FacePoussee * (cote * epaisseur * 0.5f);

    private void OnEnable() { if (!Toutes.Contains(this)) Toutes.Add(this); }
    private void OnDisable() => Toutes.Remove(this);

    private void Start()
    {
        if (battant == null) { enabled = false; Debug.LogWarning($"Porte ({name}) : aucun battant.", this); return; }
        panneau = battant.GetComponentInChildren<Collider>();
        // Ce qui la touche déjà fermée (cadre, sol, mur) ne compte pas comme un obstacle
        foreach (var c in Physics.OverlapBox(Centre(0f), Taille(0.03f), Orientation(0f), ~0, QueryTriggerInteraction.Ignore)) voisins.Add(c);
    }

    // Les 12 premiers centimètres, côté gonds, ne comptent pas : ils tournent dans le montant
    private const float CoteGonds = 0.12f;
    private Vector3 Centre(float angle) => Gonds + Direction(angle) * ((largeur + CoteGonds) * 0.5f) + Vector3.up * (hauteur * 0.5f + 0.02f);
    private Vector3 Taille(float marge) => new Vector3((largeur - CoteGonds) * 0.5f - 0.02f, hauteur * 0.5f - 0.03f, epaisseur * 0.5f + marge);
    private Quaternion Orientation(float angle) => Quaternion.LookRotation(Tour(angle) * Z, Vector3.up);

    // ------------------------------------------------------------------
    // Ce qu'on lui fait
    // ------------------------------------------------------------------

    /// <summary>Un corps ou une main la tient au moins ouverte à cet angle. À redemander à chaque image.</summary>
    public void Pousser(float angle) => demande = Mathf.Max(demande, Mathf.Min(angle, ouvertureMaximum));

    /// <summary>Un coup : elle part à cette vitesse, en degrés par seconde.</summary>
    public void Frapper(float vitesse) { if (vitesse > Vitesse) Vitesse = vitesse; fermeture = false; }

    /// <summary>Une main ou une épaule amortit son retour.</summary>
    public void Retenir() => retenue = true;

    public void Refermer(float delai = 0f) => refermeA = Time.time + delai;
    public void NePasRefermer() { refermeA = float.PositiveInfinity; fermeture = false; }

    /// <summary>Prévient qu'elle vient d'être ouverte.</summary>
    public void Annoncer(Bruit bruit, GameObject auteur)
    {
        PorteOuverte?.Invoke(this, bruit, auteur);
        if (bruit == Bruit.Silencieux) return;
        Jouer(poignee, SonsDuCorps.ParDefaut.poignee, bruit == Bruit.Fort ? 1f : 0.45f);
        if (bruit != Bruit.Fort) Jouer(null, SonsDuCorps.ParDefaut.porteGrince, 0.5f);
    }

    public void Resister() => Jouer(bloquee, SonsDuCorps.ParDefaut.porteVerrouillee, 0.6f);

    /// <summary>Coup d'épaule sur une porte verrouillée. Vrai : le verrou a cédé.</summary>
    public bool Heurter()
    {
        Coups++;
        Jouer(claque, SonsDuCorps.ParDefaut.porteChoc, 0.9f);
        if (verrou != Verrou.Fragile || Coups < coupsAvantDeCeder) return false;
        verrou = Verrou.Aucun;
        return true;
    }

    /// <summary>Remet la porte fermée tout de suite.</summary>
    public void Remettre(Verrou v = Verrou.Aucun)
    {
        (Angle, Vitesse, demande, Coups, fermeture, refermeA, DernierRebond, sommetApresChoc, verrou) = (0f, 0f, -1f, 0, false, float.PositiveInfinity, 0f, -1f, v);
        Tourner();
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (passeur != null) passeur.Contact(this, dt);
        Bloquee = false;
        if (Time.time >= refermeA && Angle > 0.5f) { refermeA = float.PositiveInfinity; fermeture = true; }
        float avant = Angle, nouveau;
        // Lancée d'un coup d'épaule, elle va plus vite que le corps : il ne la ralentit pas
        if (demande > Angle && demande > Angle + Mathf.Max(0f, Vitesse) * dt)
        {
            nouveau = Mathf.Min(demande, Angle + vitesseMaximum * dt);
            Vitesse = Mathf.Lerp(Vitesse, (nouveau - Angle) / dt, 0.5f);
            fermeture = false;
        }
        else
        {
            if (fermeture)
            {
                // Elle se referme lentement et finit en douceur
                if (Time.time < retentative) Vitesse = 0f;
                else Vitesse = Mathf.MoveTowards(Vitesse, -Mathf.Lerp(25f, 85f, Mathf.InverseLerp(0f, 40f, Angle)), 160f * dt);
            }
            else Vitesse = Mathf.MoveTowards(Vitesse, 0f, (retenue ? 900f : frottement + Mathf.Abs(Vitesse) * 0.5f) * dt);
            nouveau = Angle + Vitesse * dt;
            if (demande >= 0f) nouveau = Mathf.Max(nouveau, demande);
        }
        demande = -1f;
        retenue = false;

        if (nouveau >= ouvertureMaximum && Vitesse > 0f)
        {
            // Elle tape le mur et revient de 10 à 20 degrés si elle arrive fort
            float retour = Mathf.Lerp(0f, 18f, Mathf.InverseLerp(40f, 260f, Vitesse));
            if (Vitesse > 80f) Jouer(claque, SonsDuCorps.ParDefaut.porteChoc, Mathf.InverseLerp(40f, 400f, Vitesse));
            nouveau = ouvertureMaximum;
            sommetApresChoc = nouveau;
            Vitesse = retour > 0.5f ? -VitessePourRevenir(retour) : 0f;
        }
        if (nouveau <= 0f)
        {
            if (Angle > 0f) Jouer(ferme, SonsDuCorps.ParDefaut.porteFerme, 0.35f);
            (nouveau, Vitesse, fermeture) = (0f, 0f, false);
        }
        if (Mathf.Abs(nouveau - Angle) > 0.001f && !Libre(nouveau, nouveau > Angle))
        {
            Bloquee = true;
            nouveau = Angle;
            Vitesse = 0f;
            retentative = Time.time + 0.4f;
        }
        Angle = nouveau;
        if (sommetApresChoc > 0f && Vitesse <= 0f && Angle < sommetApresChoc) DernierRebond = ouvertureMaximum - Angle;
        if (sommetApresChoc > 0f && Vitesse == 0f) sommetApresChoc = -1f;
        if (Angle != avant) Tourner();
    }

    // Vitesse de départ pour s'arrêter après cet angle, avec le frottement des gonds
    private float VitessePourRevenir(float degres)
    {
        float v = 0f, loin = 0f;
        while (loin < degres) { loin += v * 0.01f; v += (frottement + v * 0.5f) * 0.01f; }
        return v;
    }

    private void Tourner()
    {
        battant.localRotation = Quaternion.AngleAxis(ouvreVersLAvant ? -Angle : Angle, Vector3.up);
        if (panneau != null && panneau.attachedRigidbody != null) panneau.attachedRigidbody.transform.SetPositionAndRotation(battant.position, battant.rotation);
    }

    // Y a-t-il la place de tourner jusque-là ? Sinon elle s'arrête au contact, et pousse ce qui peut bouger.
    private bool Libre(float angle, bool ouvre)
    {
        int n = Physics.OverlapBoxNonAlloc(Centre(angle), Taille(0f), touches, Orientation(angle), ~0, QueryTriggerInteraction.Ignore);
        bool libre = true;
        Vector3 vers = Tour(angle) * Z * (ouvre ? 1f : -1f);
        for (int i = 0; i < n; i++)
        {
            var c = touches[i];
            if (c.transform.IsChildOf(transform) || voisins.Contains(c) || (jumelle != null && c.transform.IsChildOf(jumelle.transform))) continue;
            if (passeur != null && c.transform.IsChildOf(passeur.transform)) continue;
            var corps = c.attachedRigidbody;
            // Déjà touché avant de bouger : elle ne s'enfonce pas plus, mais elle peut s'en éloigner
            libre = false;
            if (corps != null && !corps.isKinematic) { corps.AddForce(vers * Mathf.Min(1.2f, Mathf.Abs(Vitesse) * 0.01f), ForceMode.VelocityChange); continue; }
            Bousculer(c, vers);
        }
        return libre;
    }

    // Quelqu'un derrière : elle le pousse. Ouverte d'un coup d'épaule, elle le renverse ou le fait reculer.
    private void Bousculer(Collider c, Vector3 vers)
    {
        float force = Mathf.Abs(Vitesse);
        var pieton = c.GetComponentInParent<PedestrianAI>();
        if (pieton != null)
        {
            if (force > 260f && pieton.CurrentState != PedestrianAI.State.Ragdoll) { pieton.KnockDown(vers * 3f, 0.4f, 1f); return; }
            var agent = pieton.GetComponent<CharacterController>();
            if (agent != null && agent.enabled) agent.Move(vers * (1.2f * Time.deltaTime));
            return;
        }
        var moteur = c.GetComponentInParent<MoteurDeplacement>();
        if (moteur == null || !moteur.enabled) return;
        if (force > 260f && moteur.TryGetComponent<PlayerRagdoll>(out var mou) && !mou.IsDown) mou.KnockDown(vers * 2.5f, 0.4f, 1f);
        else moteur.Pousser(vers * (1.2f * Time.deltaTime));
    }

    // Le son réglé sur cette porte ; sinon celui de toutes les portes (SonsDuCorps)
    private void Jouer(AudioClip clip, SonVarie commun, float volume)
    {
        if (volume <= 0.01f) return;
        if (clip == null) { SonsDuJeu.Jouer(commun, Centre(Angle), 1.5f, 30f, volume); return; }
        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = 30f;
        }
        source.pitch = UnityEngine.Random.Range(0.95f, 1.06f);
        source.PlayOneShot(clip, volume);
    }
}
