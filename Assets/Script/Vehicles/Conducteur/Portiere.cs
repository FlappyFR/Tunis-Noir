using System;
using UnityEngine;

/// <summary>
/// Une portière avant : angle, poignée, loquet, claquement, plafonnier. Une main la tient, ou bien elle bat toute seule :
/// elle se referme quand la voiture accélère et s'arrête contre un mur. Visuelle : n'agit pas sur la conduite.
/// </summary>
[DefaultExecutionOrder(12)] // après Habitacle
public class Portiere : MonoBehaviour
{
    private const float Reste = 2.2f;          // en dessous de cette poussée (m/s²), les charnières la retiennent
    private static readonly Collider[] touches = new Collider[32];

    /// <summary>-1 = gauche, 1 = droite.</summary>
    public int Cote { get; private set; }
    public float Angle { get; private set; }
    public float VitesseAngulaire { get; private set; }
    public float Maximum => habitacle.Course(piece);
    /// <summary>La portière est là, à sa place, et peut s'ouvrir.</summary>
    public bool Existe => habitacle.A(piece);
    public bool Fermee => Angle <= 0.01f;
    /// <summary>Une main la tient pendant cette image.</summary>
    public bool Tenue => Time.frameCount - imageTenue <= 1;

    public ContactVehicule Poignee => Cote < 0 ? ContactVehicule.PoigneeGauche : ContactVehicule.PoigneeDroite;
    public ContactVehicule Loquet => Cote < 0 ? ContactVehicule.LoquetGauche : ContactVehicule.LoquetDroit;
    public ContactVehicule Tirage => Cote < 0 ? ContactVehicule.TirageGauche : ContactVehicule.TirageDroit;
    public ContactVehicule Toit => Cote < 0 ? ContactVehicule.ToitGauche : ContactVehicule.ToitDroit;

    /// <summary>Elle vient de se fermer : vitesse au moment du choc, en degrés par seconde.</summary>
    public event Action<Portiere, float> Claquee;
    public event Action<Portiere> Ouverte;

    private Habitacle habitacle;
    private PieceVehicule piece, poignee, loquet;
    private Bounds boite;
    private int imageTenue = -10;
    private float butee = float.PositiveInfinity, prochaineButee, poigneeVoulue, loquetVoulu, poigneeActuelle, loquetActuel;
    private Light plafonnier;
    private float lumiere;

    /// <summary>La portière de ce côté de la voiture (-1 = gauche), créée au besoin.</summary>
    public static Portiere De(Habitacle h, int cote)
    {
        if (h == null) return null;
        foreach (var p in h.GetComponents<Portiere>()) if (p.Cote == cote) return p;
        var nouvelle = h.gameObject.AddComponent<Portiere>();
        nouvelle.Preparer(h, cote);
        return nouvelle;
    }

    private void Preparer(Habitacle h, int cote)
    {
        habitacle = h;
        Cote = cote;
        piece = cote < 0 ? PieceVehicule.PortiereGauche : PieceVehicule.PortiereDroite;
        poignee = cote < 0 ? PieceVehicule.PoigneeGauche : PieceVehicule.PoigneeDroite;
        loquet = cote < 0 ? PieceVehicule.LoquetGauche : PieceVehicule.LoquetDroit;
        var t = h.Objet(piece);
        if (t == null) return;
        // Volume du panneau et de sa vitre, dans le repère de la portière. Sans le rétroviseur : il dépasse, mais près de la charnière
        bool premier = true;
        var meshes = t.GetComponentsInChildren<MeshFilter>();
        float longueur = 0f;
        foreach (var f in meshes) if (f.sharedMesh != null) longueur = Mathf.Max(longueur, f.sharedMesh.bounds.size.magnitude);
        foreach (var f in meshes)
        {
            if (f.sharedMesh == null || f.sharedMesh.bounds.size.magnitude < longueur * 0.5f) continue;
            var b = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = t.InverseTransformPoint(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                if (premier) { boite = new Bounds(p, Vector3.zero); premier = false; } else boite.Encapsulate(p);
            }
        }
    }

    // ------------------------------------------------------------------
    // Commandes
    // ------------------------------------------------------------------

    /// <summary>Une main la tient à cet angle (à redonner à chaque image).</summary>
    public void Tenir(float angle)
    {
        if (!Existe) return;
        imageTenue = Time.frameCount;
        angle = Mathf.Clamp(angle, 0f, Mathf.Min(Maximum, Butee()));
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        VitesseAngulaire = (angle - Angle) / dt;
        Poser(angle);
    }

    /// <summary>La pousse et la lâche : elle continue sur son élan, en degrés par seconde (négatif = se ferme).</summary>
    public void Lancer(float vitesse)
    {
        if (!Existe) return;
        if (Fermee && vitesse > 0f && CoupsDEpaule == 0) Poser(1.5f); // le loquet est tiré : elle se décroche
        VitesseAngulaire = vitesse;
    }

    /// <summary>Soulève la poignée extérieure, de 0 à 1 (à redonner à chaque image).</summary>
    public void TirerPoignee(float part) => poigneeVoulue = part;
    /// <summary>Tire le loquet intérieur, de 0 à 1 (à redonner à chaque image).</summary>
    public void TirerLoquet(float part) => loquetVoulu = part;

    /// <summary>Tordue par un choc : elle ne s'enclenche plus et s'ouvre dans les virages.</summary>
    public bool Tordue { get; private set; }
    /// <summary>Coincée dans son cadre : il faut encore tant de coups d'épaule pour l'ouvrir.</summary>
    public int CoupsDEpaule { get; private set; }

    /// <summary>Un choc de cette force (m/s) l'a enfoncée.</summary>
    public void Tordre(float force)
    {
        if (!Existe) return;
        Tordue = true;
        if (force > 6f && Angle < 4f) CoupsDEpaule = 2;
        else if (Fermee) Poser(1.5f);
    }

    /// <summary>Un coup d'épaule : elle bouge un peu, puis cède.</summary>
    public void Forcer() { if (CoupsDEpaule > 0 && --CoupsDEpaule == 0 && Fermee) Poser(1.5f); }

    /// <summary>Fermée tout de suite, sans bruit (tests, voiture remise en place).</summary>
    public void Remettre() { Tordue = false; CoupsDEpaule = 0; VitesseAngulaire = 0f; if (Existe) { Angle = 0f; habitacle.Tourner(piece, 0f); } }

    private void Poser(float angle)
    {
        bool etaitFermee = Fermee;
        float vitesse = VitesseAngulaire;
        Angle = angle;
        habitacle.Tourner(piece, angle);
        if (etaitFermee && !Fermee) Ouverte?.Invoke(this);
        else if (!etaitFermee && Fermee) { VitesseAngulaire = 0f; Claquee?.Invoke(this, Mathf.Abs(vitesse)); }
    }

    // ------------------------------------------------------------------
    // Place autour
    // ------------------------------------------------------------------

    /// <summary>Jusqu'où elle peut s'ouvrir avant de toucher un mur ou une autre voiture, en degrés.</summary>
    public float AngleLibre()
    {
        if (!Existe) return 90f; // plus de portière : on passe
        float libre = Angle;
        for (float a = Mathf.Max(6f, Mathf.Ceil(Angle / 3f) * 3f); a <= Maximum + 0.1f; a += 3f)
        {
            if (Touche(a)) break;
            libre = a;
        }
        return Mathf.Min(libre, Maximum);
    }

    private bool Touche(float angle)
    {
        habitacle.PoseDe(piece, angle, out Vector3 position, out Quaternion rotation);
        Vector3 echelle = habitacle.Objet(piece).lossyScale;
        // Un peu plus petite : ni le sol, ni la voiture contre laquelle elle est posée
        Vector3 demi = Vector3.Max(Vector3.Scale(boite.extents, echelle) - new Vector3(0.02f, 0.06f, 0.02f), Vector3.one * 0.02f);
        int n = Physics.OverlapBoxNonAlloc(position + rotation * Vector3.Scale(boite.center, echelle), demi, touches, rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = touches[i];
            if (c.transform.IsChildOf(transform) || c is CharacterController) continue;
            if (c.GetComponentInParent<ThirdPersonController>() != null || c.GetComponentInParent<PedestrianAI>() != null || c.GetComponentInParent<PassagerVoiture>() != null || c.GetComponentInParent<DetachedPart>() != null) continue;
            return true;
        }
        return false;
    }

    // Le mur le plus proche, remesuré de temps en temps : la voiture bouge peut-être
    private float Butee()
    {
        if (Time.time >= prochaineButee) { prochaineButee = Time.time + 0.12f; butee = AngleLibre(); }
        return butee;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || habitacle == null) return;
        Battre(dt);
        Ecarter(dt);

        poigneeActuelle = Mathf.MoveTowards(poigneeActuelle, poigneeVoulue, dt / 0.06f);
        loquetActuel = Mathf.MoveTowards(loquetActuel, loquetVoulu, dt / 0.06f);
        habitacle.Tourner(poignee, poigneeActuelle * habitacle.Course(poignee));
        habitacle.Tourner(loquet, loquetActuel * habitacle.Course(loquet));
        poigneeVoulue = loquetVoulu = 0f;
        Eclairer(dt);
    }

    private void Battre(float dt)
    {
        if (!Existe || Tenue || CoupsDEpaule > 0 || (Fermee && !Tordue)) { if (Fermee && !Tenue) VitesseAngulaire = 0f; return; }
        // Le poids de la portière la tire à l'opposé de l'accélération de la voiture ; une pente aussi
        Vector3 a = habitacle.Conduite.Acceleration - transform.InverseTransformDirection(Physics.gravity);
        float r = Angle * Mathf.Deg2Rad, poussee = -Cote * a.x * Mathf.Cos(r) - a.z * Mathf.Sin(r);
        if (Mathf.Abs(poussee) < Reste && Mathf.Abs(VitesseAngulaire) < 6f) { VitesseAngulaire = 0f; return; }
        VitesseAngulaire += poussee * 1.4f * Mathf.Rad2Deg * dt;
        // Charnières faussées par un choc : elle frotte
        VitesseAngulaire *= Mathf.Exp(-(Tordue ? 6f : 0.9f) * dt);
        VitesseAngulaire = Mathf.MoveTowards(VitesseAngulaire, 0f, (Tordue ? 230f : 25f) * dt);
        float haut = Mathf.Min(Maximum, Butee()), suivant = Angle + VitesseAngulaire * dt;
        if (suivant >= haut && VitesseAngulaire > 0f) { suivant = Mathf.Max(haut, 0f); VitesseAngulaire *= -0.18f; }
        // Trop doucement, elle ne s'enclenche pas : elle reste entrebâillée
        if (suivant <= 0f && Mathf.Abs(VitesseAngulaire) < (Tordue ? 160f : 18f)) { suivant = Tordue ? 1.5f : 2.5f; VitesseAngulaire = Tordue ? -VitesseAngulaire * 0.12f : 0f; }
        Poser(Mathf.Max(0f, suivant));
    }

    // Quelqu'un dans le passage : elle l'écarte. Pour Unity, un personnage est aussi solide qu'un mur :
    // sans cela, une portière qui bouge contre lui projette la voiture à un mètre.
    private void Ecarter(float dt)
    {
        bool bouge = Existe && (Tenue || Mathf.Abs(VitesseAngulaire) > 1f) && habitacle.Conduite.Corps.linearVelocity.sqrMagnitude < 4f;
        if (!bouge && gens.Count == 0) return;
        if (tole == null) tole = Array.FindAll(GetComponentsInChildren<Collider>(true), c => !c.isTrigger && c is not WheelCollider && c.attachedRigidbody == habitacle.Conduite.Corps);
        Vector3 dehors = Vector3.ProjectOnPlane(transform.right * Cote, Vector3.up).normalized;
        if (bouge)
        {
            habitacle.PoseDe(piece, Angle, out Vector3 position, out Quaternion rotation);
            Vector3 echelle = habitacle.Objet(piece).lossyScale;
            int n = Physics.OverlapBoxNonAlloc(position + rotation * Vector3.Scale(boite.center, echelle), Vector3.Scale(boite.extents, echelle) + new Vector3(0.12f, 0.02f, 0.12f), touches, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var qui = touches[i];
                if (gens.Contains(qui) || !(qui is CharacterController || qui.GetComponentInParent<PassagerVoiture>() != null)) continue;
                gens.Add(qui);
                Traverser(qui, true);
            }
        }
        for (int i = gens.Count - 1; i >= 0; i--)
        {
            var qui = gens[i];
            if (qui == null) { gens.RemoveAt(i); continue; }
            bool dedans = false;
            foreach (var c in tole)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy || !qui.enabled || !c.transform.IsChildOf(transform) || c is MeshCollider { convex: false }) continue;
                if (!Physics.ComputePenetration(qui, qui.transform.position, qui.transform.rotation, c, c.transform.position, c.transform.rotation, out _, out float fond) || fond < 0.002f) continue;
                dedans = true;
                break;
            }
            // Toujours vers l'extérieur : poussé vers l'habitacle, il serait coincé contre la caisse
            if (dedans && qui is CharacterController marcheur) marcheur.Move(dehors * (1.6f * dt));
            else if (dedans) qui.GetComponentInParent<PassagerVoiture>().transform.position += dehors * (1.6f * dt);
            else if (!bouge) { Traverser(qui, false); gens.RemoveAt(i); }
        }
    }
    private readonly System.Collections.Generic.List<Collider> gens = new System.Collections.Generic.List<Collider>();
    private Collider[] tole;

    private void Traverser(Collider qui, bool oui) { foreach (var c in tole) if (c != null && qui != null) Physics.IgnoreCollision(qui, c, oui); }
    private void OnDisable() { if (tole != null) foreach (var qui in gens) Traverser(qui, false); gens.Clear(); }

    // Plafonnier : s'allume d'un coup, baisse doucement une fois tout fermé
    private void Eclairer(float dt)
    {
        if (Cote > 0) return; // un seul pour les deux portières
        var autre = De(habitacle, 1);
        bool ouvert = !Fermee || (autre != null && !autre.Fermee);
        lumiere = Mathf.MoveTowards(lumiere, ouvert ? 1f : 0f, ouvert ? dt / 0.08f : dt / 1.6f);
        if (plafonnier == null)
        {
            if (!ouvert) return;
            var o = new GameObject("Plafonnier") { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(transform, false);
            o.transform.localPosition = new Vector3(0f, 1.24f, -0.15f);
            plafonnier = o.AddComponent<Light>();
            plafonnier.type = LightType.Point;
            plafonnier.range = 1.7f;
            plafonnier.color = new Color(1f, 0.83f, 0.6f);
            plafonnier.shadows = LightShadows.None;
        }
        plafonnier.intensity = 1.1f * lumiere;
        plafonnier.enabled = lumiere > 0.01f;
    }
}
