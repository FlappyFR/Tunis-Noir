using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Le joueur soigne quelqu'un par terre : E (triangle), 5 secondes accroupi, un bandage. Bouger, viser ou prendre un coup l'arrête, sans perdre le bandage.
/// Une personne en agonie est sauvée, une personne à terre se relève.
/// </summary>
[DefaultExecutionOrder(56)]
[RequireComponent(typeof(ThirdPersonController))]
[DisallowMultipleComponent]
public class SoignerBlesse : MonoBehaviour
{
    [SerializeField] private float duree = 5f;
    [Tooltip("Distance de la plaie, en mètres.")] [SerializeField] private float portee = 1.2f;

    public bool EnCours { get; private set; }
    public float Progression => EnCours ? Mathf.Clamp01(avance / duree) : 0f;
    /// <summary>Celui qu'il peut soigner d'ici, ou null.</summary>
    public EtatBlesse APortee { get; private set; }
    /// <summary>Quelqu'un vient d'être soigné par le joueur.</summary>
    public event Action<EtatBlesse> Soigne;
    /// <summary>Ce que la touche E ferait ici, ou vide.</summary>
    public string Message => EnCours ? "" : APortee == null ? "" : soins != null && soins.Bandages <= 0 ? "Il faut un bandage pour le soigner" : "E : soigner";

    private ThirdPersonController personnage;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private CommandesJoueur commandes;
    private SoinsJoueur soins;
    private Sante sante;
    private PostureTir posture;
    private InventaireArmes armes;
    private GesteDeSoin geste;
    private InputAction touche;
    private EtatBlesse qui;
    private float avance, prochain, coupAvant;
    private bool toucheTenue;

    private void Awake()
    {
        personnage = GetComponent<ThirdPersonController>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        sante = GetComponent<Sante>();
        touche = new InputAction("Soigner quelqu'un", InputActionType.Button);
        touche.AddBinding("<Keyboard>/e");
        touche.AddBinding("<Gamepad>/buttonNorth");
    }

    private void Start()
    {
        TryGetComponent(out commandes);
        TryGetComponent(out soins);
        TryGetComponent(out posture);
        TryGetComponent(out armes);
    }

    private void OnEnable() => touche.Enable();
    private void OnDisable() { touche.Disable(); if (EnCours) Terminer(); APortee = null; }
    private void OnDestroy() => touche.Dispose();

    private static bool ABesoin(EtatBlesse b) => b != null && !b.Secouru && b.Corps.AuRepos && b.Aide == null
        && (b.Actuel is EtatDuCorps.KO or EtatDuCorps.Agonie || b.Actuel == EtatDuCorps.ATerre && !b.DejaReleve && (b.Rampe || b.ResteAuSol));

    private void Update()
    {
        if (EnCours) { Continuer(); return; }
        if (Time.time >= prochain) { prochain = Time.time + 0.15f; APortee = Chercher(); }
        if (APortee != null && touche.WasPressedThisFrame()) Commencer(APortee);
    }

    private EtatBlesse Chercher()
    {
        if (!personnage.isActiveAndEnabled || !moteur.enabled || !moteur.AuSol || etats.Corps != null) return null;
        if (armes != null && armes.ArmeAPortee) return null; // une arme juste là passe avant
        EtatBlesse choix = null;
        float mieux = portee;
        foreach (var z in ZonesDuCorps.Tous)
        {
            if (z == null || z.gameObject == gameObject || (z.transform.position - transform.position).sqrMagnitude > 16f || !z.TryGetComponent<EtatBlesse>(out var b) || !ABesoin(b)) continue;
            Vector3 v = GesteDeSoin.PointASoigner(b) - transform.position;
            if (Mathf.Abs(v.y) > 1f) continue;
            v.y = 0f;
            if (v.magnitude < mieux && (v.magnitude < 0.7f || Vector3.Dot(v.normalized, transform.forward) > 0.2f)) (mieux, choix) = (v.magnitude, b);
        }
        return choix;
    }

    /// <summary>Commence le soin. Faux : pas de bandage, ou déjà occupé.</summary>
    public bool Commencer(EtatBlesse b)
    {
        if (EnCours || b == null || soins != null && soins.Bandages <= 0) return false;
        geste = GesteDeSoin.De(gameObject);
        if (!geste.SAgenouiller(b)) return false;
        (qui, avance, coupAvant, APortee, EnCours) = (b, -0.5f, sante.DernierDegat, null, true);
        toucheTenue = commandes != null && commandes.VeutBouger();
        return true;
    }

    private void Continuer()
    {
        bool bouge = commandes != null && commandes.VeutBouger();
        if (!bouge) toucheTenue = false;
        bool vise = posture != null && posture.Actuelle != Posture.AuRepos;
        if (!geste.AGenou || qui == null || !qui.EstVivant || qui.Secouru || !qui.Corps.AuRepos || bouge && !toucheTenue || sante.DernierDegat > coupAvant || vise && avance > 0.3f) { Terminer(); return; }
        geste.SePlacer();
        avance += Time.deltaTime;
        if (avance < duree) return;
        var b = qui;
        if (soins != null) soins.Bandages--;
        b.RecevoirDesSoins(gameObject);
        Terminer();
        Soigne?.Invoke(b);
    }

    private void Terminer()
    {
        EnCours = false;
        if (geste != null) geste.Arreter();
        qui = null;
        prochain = Time.time + 0.4f;
    }
}
