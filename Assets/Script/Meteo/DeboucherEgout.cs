using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Le joueur débouche une bouche d'égout à la main (docs/METEO.md, partie 5) : E (triangle), un genou à terre, 5 secondes. Bouger l'arrête. Si le quartier le respecte, un ou deux voisins viennent aider.
/// </summary>
[DefaultExecutionOrder(56)]
[RequireComponent(typeof(ThirdPersonController))]
[DisallowMultipleComponent]
public class DeboucherEgout : MonoBehaviour
{
    public const float Duree = 5f;
    private const float Portee = 1.1f, RespectQuiAide = 15f;

    public bool EnCours { get; private set; }
    public float Progression => EnCours ? Mathf.Clamp01(avance / Duree) : 0f;
    public BoucheEgout APortee { get; private set; }
    public string Message => EnCours || APortee == null ? "" : "E : déboucher l'égout";
    public int Voisins => aides.Count;

    private ThirdPersonController personnage;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private CommandesJoueur commandes;
    private InventaireArmes armes;
    private SoignerBlesse soin;
    private PlayerVehicleInteraction voiture;
    private Sante sante;
    private GesteDeSoin geste;
    private InputAction touche;
    private BoucheEgout quoi;
    private float avance, prochain, coupAvant;
    private bool toucheTenue;
    private readonly List<PedestrianAI> aides = new List<PedestrianAI>();

    private void Awake()
    {
        personnage = GetComponent<ThirdPersonController>(); moteur = GetComponent<MoteurDeplacement>(); etats = GetComponent<GestionnaireEtats>(); sante = GetComponent<Sante>();
        touche = new InputAction("Déboucher un égout", InputActionType.Button);
        touche.AddBinding("<Keyboard>/e");
        touche.AddBinding("<Gamepad>/buttonNorth");
    }
    private void Start() { TryGetComponent(out commandes); TryGetComponent(out armes); TryGetComponent(out soin); TryGetComponent(out voiture); }
    private void OnEnable() => touche.Enable();
    private void OnDisable() { touche.Disable(); if (EnCours) Terminer(); APortee = null; }
    private void OnDestroy() => touche.Dispose();

    private void Update()
    {
        if (EnCours) { Continuer(); return; }
        if (BoucheEgout.Toutes.Count == 0 || !Meteo.Actif) { APortee = null; return; }
        if (Time.time >= prochain) { prochain = Time.time + 0.2f; APortee = Chercher(); }
        if (APortee != null && touche.WasPressedThisFrame()) Commencer(APortee);
    }

    private BoucheEgout Chercher()
    {
        if (!personnage.isActiveAndEnabled || !moteur.enabled || !moteur.AuSol || etats.Corps != null || armes != null && armes.ArmeAPortee || soin != null && soin.APortee != null || voiture != null && voiture.VoitureProche) return null;
        foreach (var b in BoucheEgout.Toutes)
        {
            Vector3 v = b.transform.position - transform.position;
            if (Mathf.Abs(v.y) < 0.8f && new Vector2(v.x, v.z).sqrMagnitude < Portee * Portee && b.Bouchee) return b;
        }
        return null;
    }

    public bool Commencer(BoucheEgout b)
    {
        if (EnCours || b == null || !b.Bouchee) return false;
        geste = GesteDeSoin.De(gameObject);
        if (!geste.Fouiller(b.transform.position)) return false;
        (quoi, avance, coupAvant, APortee, EnCours) = (b, -0.5f, sante.DernierDegat, null, true);
        toucheTenue = commandes != null && commandes.VeutBouger();
        // On vient aider quelqu'un qu'on respecte
        if (LaRue.Reputation(b.Quartier).x >= RespectQuiAide)
            foreach (var p in PedestrianAI.All)
            {
                if (aides.Count >= 2) break;
                if (p == null || p.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle) || (p.transform.position - transform.position).sqrMagnitude > 15f * 15f || p.TryGetComponent<Reconnaissance>(out _) && !p.TryGetComponent<PassantMeteo>(out _)) continue;
                aides.Add(p); Inondation.Accepter(p.transform, true);
            }
        return true;
    }

    private void Continuer()
    {
        bool bouge = commandes != null && commandes.VeutBouger();
        if (!bouge) toucheTenue = false;
        if (!geste.AGenou || quoi == null || bouge && !toucheTenue || sante.DernierDegat > coupAvant) { Terminer(); return; }
        Vector3 v = Vector3.ProjectOnPlane(quoi.transform.position - transform.position, Vector3.up);
        if (v.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(v), 200f * Time.deltaTime);
        int presents = 0;
        for (int i = 0; i < aides.Count; i++)
        {
            var p = aides[i];
            if (p == null) continue;
            Vector3 place = quoi.transform.position + Quaternion.Euler(0f, 110f + 140f * i, 0f) * -v.normalized * 0.75f; place.y = p.transform.position.y;
            var g = GesteDeSoin.De(p.gameObject);
            if (g.AGenou) { presents++; continue; }
            if (p.Aller(place, 2.4f, 0.45f, quoi.transform.position - p.transform.position)) g.Fouiller(quoi.transform.position);
        }
        avance += Time.deltaTime * (1f + 0.5f * presents);
        if (avance < Duree) return;
        var b = quoi;
        b.Bouchee = false;
        LaRue.Ajouter(b.Quartier, 5f, 0f);
        Inondation.Annoncer(b, presents);
        Terminer();
    }

    private void Terminer()
    {
        EnCours = false;
        if (geste != null) geste.Arreter();
        foreach (var p in aides) if (p != null) { Inondation.Accepter(p.transform, false); if (p.TryGetComponent<GesteDeSoin>(out var g)) g.Arreter(); }
        aides.Clear();
        quoi = null;
        prochain = Time.time + 0.4f;
    }
}
