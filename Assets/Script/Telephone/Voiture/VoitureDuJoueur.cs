using UnityEngine;

/// <summary>
/// Posé sur une voiture : elle est au joueur. Prévient MesVoitures quand il se gare, règle la radio au démarrage, répond aux commandes à distance,
/// et part avec la dépanneuse quand personne ne regarde. Ajouté tout seul à la voiture de la scène s'il n'y en a aucune.
/// </summary>
[RequireComponent(typeof(Habitacle), typeof(EnterableVehicle))]
[DisallowMultipleComponent]
public class VoitureDuJoueur : MonoBehaviour
{
    [Tooltip("Identifiant dans la sauvegarde. Ne plus changer après une première sauvegarde.")] [SerializeField] private string cle = "voiture";
    [Tooltip("Vide : le nom du modèle. Le joueur peut le changer.")] [SerializeField] private string nom = "";
    [SerializeField] private string plaque = "214 TUN 3075";

    public string Cle => cle;
    public string Nom => nom;
    public string Plaque => plaque;
    public MesVoitures.Voiture Fiche { get; internal set; }
    public bool AuVolant { get; private set; }

    private EnterableVehicle voiture;
    private Habitacle h;
    private EquipementVoiture equipement;
    private Rigidbody corps;
    private Vector3 placeDeDepart;
    private Quaternion directionDeDepart;
    private float prochain;

    public bool Connectee => h.Fiche != null && h.Fiche.connectee;

    private void Awake()
    {
        voiture = GetComponent<EnterableVehicle>();
        h = GetComponent<Habitacle>();
        corps = GetComponent<Rigidbody>();
        (placeDeDepart, directionDeDepart) = (transform.position, transform.rotation);
    }

    /// <summary>Pour une voiture créée en cours de partie (achat, essai) : à appeler juste après AddComponent.</summary>
    public void Nommer(string identifiant, string nouveauNom, string nouvellePlaque)
    {
        if (Fiche != null) MesVoitures.Oublier(Fiche);
        (cle, nom, plaque) = (identifiant, nouveauNom, nouvellePlaque);
        if (isActiveAndEnabled) MesVoitures.Arriver(this);
    }

    private void OnEnable() => MesVoitures.Arriver(this);
    private void OnDisable() { if (Fiche != null && Fiche.objet == this) Fiche.objet = null; }

    private EquipementVoiture Equipement => equipement != null || TryGetComponent(out equipement) ? equipement : null;

    private void Update()
    {
        var t = Telephone.DuJoueur;
        if (Fiche == null || t == null) return;
        bool conduit = t.AuVolant.Voiture == voiture.Car;
        if (conduit != AuVolant)
        {
            AuVolant = conduit;
            if (conduit) { MesVoitures.Annuler(Fiche); ReglerLaRadio(); MesVoitures.Prevenir(); }
            else MesVoitures.Garer(Fiche);
        }
        // Il va monter : elle s'ouvre toute seule, comme avec une clé dans la poche
        if (Fiche.verrouillee && t.AuVolant.Vers(this)) Verrouiller(false);
        if (Time.time < prochain) return;
        prochain = Time.time + 0.5f;
        if (Fiche.depannage >= 0d && HeureJeu.Total >= Fiche.depannage && !conduit) Emporter(t.transform);
    }

    private void ReglerLaRadio()
    {
        var l = CatalogueRadio.ParDefaut.Stations;
        if (Fiche.station >= 0 && Fiche.station < l.Count && TryGetComponent<EmetteurRadio>(out var r)) r.Regler(l[Fiche.station], Fiche.volume, true);
    }

    public void Verrouiller(bool oui)
    {
        Fiche.verrouillee = oui;
        if (Equipement != null) Equipement.Signaler(oui ? 1 : 2);
    }

    public void Sonner() { if (Equipement != null) Equipement.Appeler(3f); }

    // ------------------------------------------------------------------
    // Son état, écrit dans la fiche
    // ------------------------------------------------------------------

    /// <summary>Regarde dans quel état elle est.</summary>
    public void Relever()
    {
        if (Fiche == null) return;
        var degats = GetComponent<VehicleDamage>();
        float s = Fiche.sante = degats != null && degats.Sante != null ? degats.Sante.Proportion : 1f;
        bool brule = degats != null && degats.Fire != null && degats.Fire.HasCaughtFire;
        Fiche.carrosserie = brule ? "Brûlée" : s <= 0f ? "Hors d'usage" : s < 0.45f ? "Très abîmée" : s < 0.8f ? "Cabossée" : s < 0.995f ? "Rayée" : "Intacte";
        int casses = 0, fissures = 0;
        if (TryGetComponent<VehicleGlassDamage>(out var verre)) verre.Compter(out casses, out fissures);
        Fiche.vitres = Compter(casses, "cassée") + (casses > 0 && fissures > 0 ? ", " : "") + Compter(fissures, "fissurée");
        if (Fiche.vitres == "") Fiche.vitres = "Intactes";
        int arrachees = 0, tordues = 0;
        foreach (int c in new[] { -1, 1 })
        {
            var p = Portiere.De(h, c);
            if (p == null || !p.Existe) arrachees++;
            else if (p.Tordue) tordues++;
        }
        Fiche.portieres = Compter(arrachees, "arrachée") + (arrachees > 0 && tordues > 0 ? ", " : "") + Compter(tordues, "tordue");
        if (Fiche.portieres == "") Fiche.portieres = "En état";
        int plats = 0;
        if (degats != null && degats.Wheels != null) for (int i = 0; i < voiture.Car.WheelCount; i++) if (degats.Wheels.Tyre(i) != TyreState.Inflated) plats++;
        Fiche.pneus = plats == 0 ? "Gonflés" : $"{plats} à plat";
    }

    private static string Compter(int n, string quoi) => n == 0 ? "" : $"{n} {quoi}{(n > 1 ? "s" : "")}";

    // ------------------------------------------------------------------
    // La dépanneuse
    // ------------------------------------------------------------------

    private void Emporter(Transform joueur)
    {
        // Volée ou poussée loin de là : le dépanneur ne la trouve pas
        if ((transform.position - Fiche.place).sqrMagnitude > 25f * 25f) { MesVoitures.Introuvable(Fiche); return; }
        if (voiture.Car.HasDriver || voiture.Car.AIControlled) return;
        var g = Garage.PlusProche(transform.position);
        Vector3 la = g != null ? g.transform.position : placeDeDepart;
        Quaternion sens = g != null ? g.transform.rotation : directionDeDepart;
        // Jamais sous les yeux du joueur, ni au départ ni à l'arrivée
        if (Vue(transform.position, joueur) || Vue(la, joueur)) return;
        corps.linearVelocity = corps.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(la + Vector3.up * 0.06f, sens);
        (corps.position, corps.rotation) = (transform.position, transform.rotation);
        if (TryGetComponent<VehicleDamage>(out var degats)) degats.Repair();
        Physics.SyncTransforms();
        MesVoitures.Finir(Fiche, g != null ? $"Réparée. Elle vous attend : {g.Nom}." : "Réparée et ramenée à sa place.");
    }

    private bool Vue(Vector3 place, Transform joueur)
    {
        float d = Vector3.Distance(place, joueur.position);
        if (d < 18f) return true;
        if (d > 300f) return false;
        var oeil = RepereDeLieu.Oeil;
        if (oeil == null) return true;
        var cadre = GeometryUtility.CalculateFrustumPlanes(oeil);
        if (!GeometryUtility.TestPlanesAABB(cadre, new Bounds(place + Vector3.up * 0.8f, new Vector3(5f, 2f, 5f)))) return false;
        // Dans l'image : cachée seulement si un mur est devant, à trois endroits
        foreach (var p in new[] { new Vector3(0f, 1.3f, 0f), new Vector3(2f, 0.9f, 0f), new Vector3(-2f, 0.9f, 0f) })
        {
            Vector3 vers = place + p - oeil.transform.position;
            bool cache = false;
            foreach (var t in Physics.RaycastAll(oeil.transform.position, vers.normalized, vers.magnitude - 0.5f, ~0, QueryTriggerInteraction.Ignore))
                if (!t.transform.IsChildOf(transform) && !t.transform.IsChildOf(joueur)) { cache = true; break; }
            if (!cache) return true;
        }
        return false;
    }
}
