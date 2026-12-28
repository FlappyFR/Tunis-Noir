using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Le joueur salue (G, ou flèche gauche de la manette), et parle aux habitants (E). Rien ne s'affiche pour un salut : on le voit à leur réaction.
/// G lâche déjà l'arme et la flèche change d'épaule : arme sortie, ces touches gardent leur rôle ; les mains vides, elles saluent.
/// </summary>
[DisallowMultipleComponent]
public class SalutDuJoueur : MonoBehaviour
{
    private InputAction saluer, parler;
    private ThirdPersonController personnage;
    private GestionnaireEtats etats;
    private InventaireArmes armes;
    private Telephone telephone;
    private PlayerVehicleInteraction voiture;
    private AuDistributeur billets;
    private GesteSocial gestes;
    private GestesHabitacle habitacle;
    private float prochain, prochaineRecherche;

    /// <summary>L'habitant à qui on peut parler maintenant, ou null.</summary>
    public Reconnaissance APortee { get; private set; }
    /// <summary>Le dernier geste choisi (essais).</summary>
    public GesteDeRue DernierGeste { get; private set; }

    private static SalutDuJoueur instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => instance = null;
    /// <summary>La flèche de la manette sert à saluer en ce moment : elle ne change pas d'épaule.</summary>
    public static bool Garde(InputAction a) => instance != null && instance.MainsVides && a.activeControl != null && a.activeControl.device is Gamepad;

    /// <summary>Une arme est sortie : la flèche change d'épaule.</summary>
    public static bool ArmeSortie => instance != null && !instance.MainsVides;
    private bool MainsVides => armes == null || !armes.ArmeSortie;

    private void Awake()
    {
        instance = this;
        personnage = GetComponent<ThirdPersonController>();
        TryGetComponent(out etats); TryGetComponent(out armes); TryGetComponent(out voiture);
        saluer = new InputAction("Saluer", InputActionType.Button);
        saluer.AddBinding("<Keyboard>/g");
        saluer.AddBinding("<Gamepad>/dpad/left");
        parler = new InputAction("Parler", InputActionType.Button);
        parler.AddBinding("<Keyboard>/e");
        parler.AddBinding("<Gamepad>/buttonNorth");
    }

    private void OnEnable() { saluer.Enable(); parler.Enable(); }
    private void OnDisable() { saluer.Disable(); parler.Disable(); }
    private void OnDestroy() { saluer.Dispose(); parler.Dispose(); }

    private void Start()
    {
        TryGetComponent(out telephone); TryGetComponent(out billets);
        gestes = GesteSocial.De(gameObject);
    }

    private bool APied => personnage.isActiveAndEnabled && etats.Corps == null && MainsVides && (voiture == null || !voiture.IsInVehicle);

    private void Update()
    {
        if (voiture != null && voiture.IsInVehicle)
        {
            // Au volant, la flèche de la manette est à la radio : deux coups de klaxon courts saluent aussi (LangageKlaxon)
            APortee = null;
            if (saluer.WasPressedThisFrame() && saluer.activeControl?.device is Keyboard && Time.time >= prochain && (habitacle != null || TryGetComponent(out habitacle))) habitacle.SaluerLaRue(() => Saluer());
            return;
        }
        if (!APied) { APortee = null; return; }
        if (Time.time >= prochaineRecherche) { prochaineRecherche = Time.time + 0.15f; APortee = QuelquUnATable(); }
        if ((saluer.WasPressedThisFrame() && !CommandesTelephone.Garde(saluer) && !ParapluieDuJoueur.Garde(saluer) || ParapluieDuJoueur.AppuiCourt) && Time.time >= prochain) Saluer();
        if (APortee != null && parler.WasPressedThisFrame()) APortee.Aborder();
    }

    // Juste devant lui, et rien d'autre à faire avec cette touche
    private Reconnaissance QuelquUnATable()
    {
        if (armes != null && armes.ArmeAPortee || voiture != null && voiture.VoitureProche || telephone != null && telephone.Ouvert || billets != null && billets.APortee != null) return null;
        Reconnaissance choix = null;
        float mieux = 2.3f;
        foreach (var r in Reconnaissance.Tous)
        {
            Vector3 d = Vector3.ProjectOnPlane(r.transform.position - transform.position, Vector3.up);
            if (d.magnitude >= mieux || Vector3.Angle(transform.forward, d) > 70f || !r.PeutParler) continue;
            (mieux, choix) = (d.magnitude, r);
        }
        return choix;
    }

    /// <summary>Salue ceux qui attendent une réponse, sinon la personne la plus proche devant lui, sinon la rue. Renvoie combien ont vu.</summary>
    public int Saluer()
    {
        prochain = Time.time + 0.8f;
        var j = JoueurDansLaRue.Lire();
        Reconnaissance cible = null;
        int vus = 0;
        float mieux = float.PositiveInfinity;
        foreach (var r in Reconnaissance.Tous)
        {
            if (!r.PeutParler) continue;
            float loin = Vector3.Distance(r.transform.position, transform.position);
            // Plus loin que ça, il ne verrait pas le geste
            if (loin > Mathf.Max(10f, r.DistanceDeReconnaissance + 5f)) continue;
            if (r.AttendUneReponse && r.RecevoirUnSalut()) { vus++; if (loin < mieux) (mieux, cible) = (loin, r); continue; }
            if (vus > 0 || Vector3.Angle(j.enVoiture ? r.transform.position - transform.position : AvantDeLaVue, r.transform.position - transform.position) > 80f || loin >= mieux) continue;
            (mieux, cible) = (loin, r);
        }
        if (vus == 0 && cible != null && cible.RecevoirUnSalut()) vus = 1;
        DernierGeste = cible == null || mieux > 4f ? GesteDeRue.MainLevee : cible.Niveau == NiveauDeLien.Proche ? GesteDeRue.MainSurLeCoeur : mieux < 2.5f || cible.Niveau <= NiveauDeLien.TeteConnue ? GesteDeRue.SigneDeTete : GesteDeRue.MainLevee;
        if (!j.enVoiture)
        {
            Transform tete = cible != null ? cible.Corps.Squelette.Tete : null;
            Vector3 devant = AvantDeLaVue;
            gestes.Jouer(DernierGeste, () => tete != null ? tete.position : transform.position + Vector3.up * 1.6f + devant * 5f);
        }
        return vus;
    }

    private Vector3 AvantDeLaVue { get { var v = personnage.Vue; Vector3 d = v != null ? Vector3.ProjectOnPlane(v.forward, Vector3.up) : transform.forward; return d.sqrMagnitude > 0.01f ? d.normalized : transform.forward; } }
}
