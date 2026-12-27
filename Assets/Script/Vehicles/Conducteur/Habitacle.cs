using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les pièces mobiles de la voiture : volant, pédales, aiguilles, levier, vitres... trouvées grâce à sa FicheVehicule.
/// Le volant, les pédales et les compteurs suivent la conduite tout seuls ; le reste bouge quand une main le demande.
/// Aucun effet sur la conduite.
/// </summary>
[DefaultExecutionOrder(10)] // après la conduite, avant le corps
[RequireComponent(typeof(LectureConduite))]
[DisallowMultipleComponent]
public class Habitacle : MonoBehaviour
{
    [SerializeField] private FicheVehicule fiche;

    private class Mobile
    {
        public FicheVehicule.Piece donnees;
        public Transform t, parent;
        public Vector3 position, axe, axe2;      // au repos, dans le repère du parent ; axes dans le repère de la pièce
        public Quaternion rotation;
        public Matrix4x4 versLaPiece;            // du repère de la voiture au repos à celui de la pièce
        public float valeur, valeur2;
        public bool dessinee;                    // elle-même décalée par ReponseCaisse, pas seulement ses enfants
        public bool EnPlace => t != null && t.parent == parent;
    }

    public FicheVehicule Fiche => fiche;
    public LectureConduite Conduite { get; private set; }
    /// <summary>Angle affiché du volant, en degrés (positif = à droite).</summary>
    public float AngleVolant { get; private set; }
    /// <summary>Vitesse de rotation du volant, en degrés par seconde.</summary>
    public float VitesseVolant { get; private set; }
    /// <summary>Vitesse que les mains peuvent suivre, pour cette image seulement.</summary>
    public float VitessePossible { get; set; } = float.PositiveInfinity;
    /// <summary>Enfoncement des pédales, de 0 à 1. L'embrayage est commandé par la boîte de vitesses.</summary>
    public float PedaleAccelerateur { get; private set; }
    public float PedaleFrein { get; private set; }
    public float PedaleEmbrayage { get; set; }
    /// <summary>Niveau d'essence, décoratif.</summary>
    public float Essence { get; set; } = 0.72f;

    private readonly Dictionary<PieceVehicule, Mobile> pieces = new Dictionary<PieceVehicule, Mobile>();
    private readonly Dictionary<ContactVehicule, FicheVehicule.Contact> contacts = new Dictionary<ContactVehicule, FicheVehicule.Contact>();
    private float regimeAffiche, vitesseAffichee, temperature;
    private bool prete;

    /// <summary>
    /// Décalage de la caisse visible à la fin de l'image, dans le repère de la voiture (voir ReponseCaisse). Rien pendant que les scripts calculent :
    /// les mains visent les vraies places, puis tout est décalé d'un bloc.
    /// </summary>
    public Matrix4x4? Affichage { get; set; }
    /// <summary>Du repère de la voiture au monde, pour ce qui est posé sur la caisse visible.</summary>
    public Matrix4x4 VersLeMonde => Affichage.HasValue ? transform.localToWorldMatrix * Affichage.Value : transform.localToWorldMatrix;

    private void Awake()
    {
        Preparer();
        if (fiche != null && !TryGetComponent<ObjetsSuspendus>(out _))
        {
            gameObject.AddComponent<ObjetsSuspendus>();
            gameObject.AddComponent<Ceintures>();
            if (!TryGetComponent<EmetteurRadio>(out _)) gameObject.AddComponent<EmetteurRadio>();
            gameObject.AddComponent<EquipementVoiture>();
            gameObject.AddComponent<LevierVitesse>();
            gameObject.AddComponent<ChocsVehicule>();
            gameObject.AddComponent<SonHabitacle>();
            gameObject.AddComponent<AffichageRadio>();
        }
    }

    private void Preparer()
    {
        if (prete) return;
        prete = true;
        Conduite = GetComponent<LectureConduite>();
        if (fiche == null) return;
        foreach (var c in fiche.contacts) contacts[c.contact] = c;
        var noms = new Dictionary<string, Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true)) noms.TryAdd(t.name, t);
        foreach (var p in fiche.pieces)
        {
            if (!noms.TryGetValue(p.objet, out var t)) { Debug.LogWarning($"Habitacle : « {p.objet} » introuvable dans {name}.", this); continue; }
            Quaternion versVoiture = Quaternion.Inverse(transform.rotation) * t.rotation;
            pieces[p.piece] = new Mobile
            {
                donnees = p, t = t, parent = t.parent, position = t.localPosition, rotation = t.localRotation,
                axe = Quaternion.Inverse(versVoiture) * p.axe.normalized,
                axe2 = p.axe2 == Vector3.zero ? Vector3.zero : Quaternion.Inverse(versVoiture) * p.axe2.normalized,
                versLaPiece = t.worldToLocalMatrix * transform.localToWorldMatrix, dessinee = t.TryGetComponent<MeshRenderer>(out _),
            };
        }
    }

    // ------------------------------------------------------------------
    // Pièces
    // ------------------------------------------------------------------

    /// <summary>La pièce existe et tient encore à la voiture.</summary>
    public bool A(PieceVehicule p) { Preparer(); return pieces.TryGetValue(p, out var m) && m.EnPlace; }
    public Transform Objet(PieceVehicule p) { Preparer(); return pieces.TryGetValue(p, out var m) ? m.t : null; }
    public float Course(PieceVehicule p) { Preparer(); return pieces.TryGetValue(p, out var m) ? m.donnees.course : 0f; }
    /// <summary>Position actuelle : degrés, ou mètres pour une pièce qui glisse.</summary>
    public float Valeur(PieceVehicule p) { Preparer(); return pieces.TryGetValue(p, out var m) ? m.valeur : 0f; }

    /// <summary>Où serait cette pièce si elle était tournée de cet angle (monde).</summary>
    public void PoseDe(PieceVehicule p, float angle, out Vector3 position, out Quaternion rotation)
    {
        Preparer();
        position = transform.position; rotation = transform.rotation;
        if (!pieces.TryGetValue(p, out var m) || m.parent == null) return;
        position = m.parent.TransformPoint(m.position);
        rotation = m.parent.rotation * m.rotation * Quaternion.AngleAxis(angle, m.axe);
    }

    /// <summary>D'un point donné pièce au repos, dans le repère de la voiture, au monde, là où la pièce est maintenant.</summary>
    public Matrix4x4 Matrice(PieceVehicule p)
    {
        Preparer();
        return pieces.TryGetValue(p, out var m) && m.t != null ? m.t.localToWorldMatrix * m.versLaPiece : transform.localToWorldMatrix;
    }

    /// <summary>Tourne la pièce autour de son axe, en degrés depuis sa place d'origine.</summary>
    public void Tourner(PieceVehicule p, float angle, float angle2 = 0f)
    {
        Preparer();
        if (!pieces.TryGetValue(p, out var m) || !m.EnPlace || (m.valeur == angle && m.valeur2 == angle2)) return;
        (m.valeur, m.valeur2) = (angle, angle2);
        Quaternion r = Quaternion.AngleAxis(angle, m.axe);
        if (angle2 != 0f) r = Quaternion.AngleAxis(angle2, m.axe2) * r;
        m.t.localRotation = m.rotation * r;
    }

    /// <summary>Fait glisser la pièce le long de son axe, en mètres. monte : en plus, vers le haut (siège réglable en hauteur).</summary>
    public void Glisser(PieceVehicule p, float distance, float monte = 0f)
    {
        Preparer();
        if (!pieces.TryGetValue(p, out var m) || !m.EnPlace || (m.valeur == distance && m.valeur2 == monte)) return;
        (m.valeur, m.valeur2) = (distance, monte);
        m.t.localPosition = m.position + m.rotation * (m.axe * distance) + Vector3.up * monte;
    }

    /// <summary>Colonne de direction réglable : le volant sort de cette distance vers le conducteur, en mètres.</summary>
    public float ProfondeurVolant
    {
        get => profondeur;
        set
        {
            Preparer();
            value = fiche != null ? Mathf.Clamp(value, 0f, fiche.reglageDuVolant) : 0f;
            if (value == profondeur || !pieces.TryGetValue(PieceVehicule.Volant, out var m) || !m.EnPlace) return;
            m.position += m.rotation * (m.axe * (value - profondeur));
            m.t.localPosition = m.position;
            profondeur = value;
        }
    }
    private float profondeur;

    // ------------------------------------------------------------------
    // Points de contact
    // ------------------------------------------------------------------

    /// <summary>Point de contact dans le monde, à la place actuelle de sa pièce. Faux si la voiture ne l'a pas.</summary>
    public bool Trouver(ContactVehicule c, out Vector3 point, out Vector3 normale, out Vector3 doigts)
    {
        Preparer();
        point = transform.position; normale = transform.up; doigts = transform.forward;
        if (!contacts.TryGetValue(c, out var k)) return false;
        Matrix4x4 m = VersLeMonde;
        if (k.suit != PieceVehicule.Aucune)
        {
            if (!pieces.TryGetValue(k.suit, out var p) || !p.EnPlace) return false;
            m = p.t.localToWorldMatrix * p.versLaPiece;
            if (Affichage.HasValue && !p.dessinee) m = VersLeMonde * transform.worldToLocalMatrix * m;
        }
        point = m.MultiplyPoint3x4(k.point);
        normale = m.MultiplyVector(k.normale).normalized;
        doigts = m.MultiplyVector(k.doigts).normalized;
        return true;
    }

    public Vector3 Point(ContactVehicule c) { Trouver(c, out var p, out _, out _); return p; }

    /// <summary>Le même point quand toutes les pièces sont à leur place (portières fermées), dans le repère de la voiture.</summary>
    public Vector3 PointAuRepos(ContactVehicule c) { Preparer(); return contacts.TryGetValue(c, out var k) ? k.point : Vector3.zero; }
    public bool AContact(ContactVehicule c) => Trouver(c, out _, out _, out _);

    /// <summary>
    /// Point du cercle du volant, dans le monde. cadran : degrés sur l'horloge vue du conducteur, fixe par rapport à la voiture
    /// (0 = midi, 90 = 3 h, -90 = 9 h). tangente : sens des aiguilles d'une montre ; vers : du volant vers le conducteur.
    /// </summary>
    public void PointDuVolant(float cadran, out Vector3 point, out Vector3 dehors, out Vector3 tangente, out Vector3 vers)
    {
        Preparer();
        point = transform.position; dehors = transform.up; tangente = transform.right; vers = -transform.forward;
        if (!pieces.TryGetValue(PieceVehicule.Volant, out var m) || m.t == null) return;
        Transform base_ = m.t.parent;
        Quaternion repos = base_.rotation * m.rotation;
        vers = repos * m.axe;
        Vector3 midi = Vector3.ProjectOnPlane(transform.up, vers).normalized;
        dehors = Quaternion.AngleAxis(cadran, vers) * midi;
        tangente = Vector3.Cross(vers, dehors);
        point = base_.TransformPoint(m.position) + vers * fiche.hauteurDuCercle + dehors * fiche.rayonDuVolant;
        if (!Affichage.HasValue) return;
        Matrix4x4 a = VersLeMonde * transform.worldToLocalMatrix;
        (point, dehors, tangente, vers) = (a.MultiplyPoint3x4(point), a.MultiplyVector(dehors), a.MultiplyVector(tangente), a.MultiplyVector(vers));
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private DefautVehicule defaut;
    private void Update()
    {
        if (fiche == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var c = Conduite;

        // Le volant prend de l'élan, puis ralentit juste assez tôt pour s'arrêter à la bonne place
        float reste = c.AngleRoues * fiche.rapportDeDirection - AngleVolant;
        float voulue = Mathf.Sign(reste) * Mathf.Min(Mathf.Min(fiche.vitesseDuVolant, VitessePossible), Mathf.Sqrt(2f * fiche.elanDuVolant * Mathf.Abs(reste)), Mathf.Abs(reste) / dt);
        VitesseVolant = Mathf.MoveTowards(VitesseVolant, voulue, fiche.elanDuVolant * dt);
        if (Mathf.Abs(VitesseVolant * dt) > Mathf.Abs(reste) && VitesseVolant * reste >= 0f) VitesseVolant = reste / dt;
        AngleVolant += VitesseVolant * dt;
        VitessePossible = float.PositiveInfinity;
        Tourner(PieceVehicule.Volant, AngleVolant);

        // Le pied enfonce la pédale : très vite, mais pas d'un coup
        PedaleAccelerateur = Mathf.MoveTowards(PedaleAccelerateur, c.Accelerateur, dt / 0.09f);
        PedaleFrein = Mathf.MoveTowards(PedaleFrein, c.Frein, dt / 0.09f);
        Tourner(PieceVehicule.Accelerateur, PedaleAccelerateur * Course(PieceVehicule.Accelerateur));
        Tourner(PieceVehicule.Frein, PedaleFrein * Course(PieceVehicule.Frein));
        Tourner(PieceVehicule.Embrayage, PedaleEmbrayage * Course(PieceVehicule.Embrayage));

        // Compteurs : les aiguilles ont un peu d'inertie et tremblent au ralenti
        bool contact = c.MoteurAllume;
        regimeAffiche = Mathf.Lerp(regimeAffiche, contact ? c.Regime : 0f, 1f - Mathf.Exp(-14f * dt));
        vitesseAffichee = Mathf.Lerp(vitesseAffichee, c.VitesseKmh, 1f - Mathf.Exp(-10f * dt));
        temperature = Mathf.MoveTowards(temperature, contact ? 1f : 0f, dt / (contact ? 90f : 240f));
        float tremble = contact && c.Regime < 1300f ? (Mathf.PerlinNoise(Time.time * 17f, 3f) - 0.5f) * 1.6f : 0f;
        Tourner(PieceVehicule.AiguilleRegime, (regimeAffiche - fiche.regimeAuRepos) * 0.001f * fiche.regimeParMille + tremble);
        Tourner(PieceVehicule.AiguilleVitesse, vitesseAffichee * fiche.degresParKmh);
        Tourner(PieceVehicule.AiguilleEssence, (contact ? Essence - 0.72f : -0.72f) * 100f + (defaut != null || TryGetComponent(out defaut) ? defaut.TrembleDeLAiguille : 0f));
        Tourner(PieceVehicule.AiguilleTemperature, (temperature - 1f) * 45f);
    }

    private void OnDrawGizmosSelected()
    {
        if (fiche == null) return;
        foreach (var c in fiche.contacts)
        {
            Vector3 p = Application.isPlaying ? Point(c.contact) : transform.TransformPoint(c.point);
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(p, 0.008f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(p, p + transform.TransformDirection(c.normale) * 0.05f);
        }
    }
}
