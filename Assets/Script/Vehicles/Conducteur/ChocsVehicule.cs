using System;
using UnityEngine;

/// <summary>
/// Mesure les chocs d'une voiture : impulsion / masse, c'est-à-dire son changement brutal de vitesse en m/s (docs/VOITURE.md, partie 6).
/// Les occupants réagissent dans ReactionChocs ; la tôle, les vitres et les pièces sont dans VehicleDamage. N'agit pas sur la conduite.
/// </summary>
[DefaultExecutionOrder(13)] // après Portiere
[RequireComponent(typeof(Habitacle))]
[DisallowMultipleComponent]
public class ChocsVehicule : MonoBehaviour
{
    /// <summary>Plusieurs contacts en moins de ce temps comptent comme un seul choc : le plus fort.</summary>
    public const float MemeChoc = 0.3f;
    private const int Pas = 5;              // le métal s'écrase sur plusieurs pas de calcul
    private const float Minimum = 0.6f;

    public struct Choc
    {
        /// <summary>Changement de vitesse de la voiture, en m/s : sa longueur, puis sa direction dans le repère de la voiture.</summary>
        public float force;
        public Vector3 elan;
        /// <summary>Endroit touché, repère de la voiture.</summary>
        public Vector3 point;
        /// <summary>Vitesse de la voiture juste avant, repère du monde.</summary>
        public Vector3 vitesseAvant;
        /// <summary>Faux : le même choc vient de devenir plus fort.</summary>
        public bool nouveau;
        /// <summary>Choc simulé par un bouton de test : la voiture n'a pas bougé.</summary>
        public bool simule;
        public bool Frontal => elan.z < 0f && Mathf.Abs(elan.z) > Mathf.Abs(elan.x) && Mathf.Abs(elan.z) > Mathf.Abs(elan.y);
    }

    /// <summary>Ce que la voiture vient de subir, pour d'autres systèmes (garagiste, police, bruit...). Rien ici ne change la conduite.</summary>
    public struct Degats
    {
        public float force;
        public Vector3 point, direction;
        public VehicleDamageLevel niveau;
    }

    /// <summary>Un choc, puis de nouveau si ce même choc devient plus fort.</summary>
    public event Action<Choc> Touchee;
    public event Action<Degats> DegatsVoiture;

    public Choc Dernier { get; private set; }
    public float HeureDuDernier { get; private set; } = float.NegativeInfinity;
    /// <summary>Le capot est décroché : il se relève et cache la route.</summary>
    public bool CapotLeve { get; private set; }

    private Habitacle h;
    private Rigidbody corps;
    private VehicleDamageManager degats;
    private VehicleDeformation tole;
    private readonly Vector3[] elans = new Vector3[Pas], vitesses = new Vector3[Pas]; // contacts de chaque pas, et vitesse juste avant ce pas
    private int pas;
    private Vector3 point, vitesse, avant;
    private float debut = float.NegativeInfinity, annonce = float.NegativeInfinity;
    private bool aAnnoncer;

    private void Awake()
    {
        h = GetComponent<Habitacle>();
        corps = GetComponent<Rigidbody>();
    }

    private void Start()
    {
        TryGetComponent(out tole);
        if (TryGetComponent(out degats) && degats.Parts != null) degats.Parts.PartChanged += SurPiece;
        if (TryGetComponent(out etat)) etat.Repaired += Reparee;
    }
    private VehicleDamage etat;

    // Voiture remise à neuf : portières droites, capot fermé
    private void Reparee()
    {
        CapotLeve = false;
        for (int c = -1; c <= 1; c += 2) { var p = Portiere.De(h, c); if (p != null && (p.Tordue || p.CoupsDEpaule > 0)) p.Remettre(); }
    }

    private void OnDestroy() { if (etat != null) etat.Repaired -= Reparee; if (degats != null && degats.Parts != null) degats.Parts.PartChanged -= SurPiece; }

    private void SurPiece(string nom, VehiclePartState etat) { if (nom == "Hood") CapotLeve = etat == VehiclePartState.Hanging; }

    private void OnCollisionEnter(Collision c) => Ajouter(c);
    private void OnCollisionStay(Collision c) => Ajouter(c);

    private void Ajouter(Collision c)
    {
        if (c.contactCount == 0 || c.collider.transform.IsChildOf(transform)) return;
        var contact = c.GetContact(0);
        Vector3 i = c.impulse;
        if (Vector3.Dot(i, contact.normal) < 0f) i = -i; // le sens de l'impulsion dépend de l'ordre des deux corps
        elans[pas] += i / corps.mass;
        point = contact.point;
    }

    private void FixedUpdate()
    {
        // Ici, les contacts du pas précédent sont tous arrivés
        Vector3 total = Vector3.zero;
        int premier = -1;
        for (int k = Pas - 1; k >= 0; k--)
        {
            int j = (pas - k + Pas) % Pas;
            if (elans[j].sqrMagnitude < 1e-6f) continue;
            if (premier < 0) premier = j;
            total += elans[j];
        }
        // L'impulsion donnée par Unity compte aussi l'effort qui sort la voiture du mur : le vrai choc est le changement de vitesse
        if (premier >= 0)
        {
            Vector3 change = corps.linearVelocity - vitesses[premier];
            if (change.sqrMagnitude < total.sqrMagnitude) total = Vector3.Dot(change, total) > 0f ? change : Vector3.zero;
        }
        float force = total.magnitude;
        bool nouveau = Time.time - debut > MemeChoc;
        if (force > Minimum && force > 0.15f + (nouveau ? 9.81f * Time.fixedDeltaTime * Pas : 0f) && (nouveau || force > Dernier.force * 1.03f))
            Annoncer(new Choc { force = force, elan = transform.InverseTransformDirection(total), point = transform.InverseTransformPoint(point), vitesseAvant = nouveau ? avant : Dernier.vitesseAvant, nouveau = nouveau });
        // Aucun contact depuis quelques pas : la voiture roule normalement
        if (elans[pas].sqrMagnitude < 1e-6f) avant = vitesse;
        vitesse = corps.linearVelocity;
        pas = (pas + 1) % Pas;
        elans[pas] = Vector3.zero;
        vitesses[pas] = vitesse;
        if (aAnnoncer && Time.time >= annonce) { aAnnoncer = false; PublierLesDegats(); }
    }

    private void Annoncer(Choc c)
    {
        if (c.nouveau) debut = Time.time;
        Dernier = c;
        HeureDuDernier = Time.time;
        if (c.force > 2f && OeilDuJoueur.Pres(transform.TransformPoint(c.point), 30f)) Mixage.Choc();
        Touchee?.Invoke(c);
        if (c.force < 1.5f) return;
        // La tôle finit de se froisser quelques images plus tard
        if (!aAnnoncer) annonce = Time.time + MemeChoc;
        aAnnoncer = true;
        Tordre(c);
    }

    private void PublierLesDegats() =>
        DegatsVoiture?.Invoke(new Degats { force = Dernier.force, point = transform.TransformPoint(Dernier.point), direction = transform.TransformDirection(Dernier.elan.normalized), niveau = tole != null ? tole.Level : VehicleDamageLevel.Intact });

    // Touchée sur le côté, la portière ferme mal
    private void Tordre(Choc c)
    {
        if (c.simule || c.force < 4f || Mathf.Abs(c.elan.x) < Mathf.Abs(c.elan.z) * 0.6f || c.point.z < -0.9f || c.point.z > 0.9f) return;
        var p = Portiere.De(h, c.elan.x > 0f ? -1 : 1);
        if (p != null && p.Existe) p.Tordre(c.force);
    }

    /// <summary>Fait réagir les occupants comme à un vrai choc, sans toucher à la voiture (essais). elan : changement de vitesse, repère de la voiture.</summary>
    public void Simuler(Vector3 elan, Vector3 ou)
    {
        bool nouveau = Time.time - debut > MemeChoc;
        if (!nouveau && elan.magnitude <= Dernier.force) return;
        Annoncer(new Choc { force = elan.magnitude, elan = elan, point = ou, vitesseAvant = nouveau ? corps.linearVelocity : Dernier.vitesseAvant, nouveau = nouveau, simule = true });
    }
}
