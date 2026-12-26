using UnityEngine;

/// <summary>
/// Les pieds du conducteur : le droit pivote de l'accélérateur au frein, talon au sol ; le gauche appuie sur l'embrayage puis se repose à côté.
/// Ils suivent les pédales, elles-mêmes commandées par la conduite : aucun retard ajouté.
/// </summary>
[DefaultExecutionOrder(68)]
[RequireComponent(typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public class PiedsPedales : MonoBehaviour
{
    [Tooltip("De l'accélérateur au frein, en secondes.")] [SerializeField] private float passage = 0.12f;
    [Tooltip("Même chose au freinage d'urgence.")] [SerializeField] private float passageUrgent = 0.07f;
    [Tooltip("Épaisseur de la semelle entre l'os du pied et la pédale.")] [SerializeField] private float semelle = 0.004f;

    /// <summary>Pédale sous le pied droit.</summary>
    public PieceVehicule PiedDroit { get; private set; } = PieceVehicule.Accelerateur;
    public PieceVehicule PiedGauche { get; private set; }
    /// <summary>Le choc arrive : le pied droit va sur le frein, sans appuyer à la place du joueur (donné par ReactionChocs).</summary>
    public bool Freiner { get; set; }

    private CorpsConducteur corps;
    private Habitacle connu;
    private Vector3 talonDroit, talonGauche;
    private float longueur = 0.18f, sol;
    private float freinAvant;

    private void Awake() => corps = GetComponent<CorpsConducteur>();

    /// <summary>Place les deux pieds tout de suite.</summary>
    public void Placer() { connu = null; Suivre(true); }

    private void LateUpdate()
    {
        if (!corps.Assis || corps.Libre.HasValue) { connu = null; return; }
        bool nouveau = corps.Voiture != connu;
        if (nouveau) Mesurer(corps.Voiture);
        connu = corps.Voiture;
        Suivre(nouveau && corps.Pieds[1].Cible == null); // assis d'un coup : pieds déjà en place
    }

    /// <summary>Calcule la place des talons pour ce corps et cette voiture.</summary>
    public void Preparer(Habitacle h) => Mesurer(h);

    /// <summary>Où poser ce pied en s'asseyant au volant, dans le repère de la voiture (après Preparer).</summary>
    public void Repos(int pied, out Vector3 talon, out Vector3 direction)
    {
        talon = pied == 0 ? talonGauche : talonDroit;
        direction = Pedale(pied == 0 ? ContactVehicule.ReposePied : ContactVehicule.Accelerateur) - talon;
    }

    private void Suivre(bool tout)
    {
        var h = corps.Voiture;
        if (h == null) return;
        if (tout) Mesurer(h);
        connu = h;
        if (!corps.Conduit) { Passager(tout); return; }

        // Pied droit : le frein dès qu'on freine, sinon l'accélérateur
        bool frein = Freiner || h.Conduite.Frein > 0.02f || (PiedDroit == PieceVehicule.Frein && h.PedaleFrein > 0.05f);
        PiedDroit = frein ? PieceVehicule.Frein : PieceVehicule.Accelerateur;
        var contact = frein ? ContactVehicule.Frein : ContactVehicule.Accelerateur;
        bool urgence = h.Conduite.Frein > 0.9f && freinAvant < 0.1f && Mathf.Abs(h.Conduite.Vitesse) > 8f;
        freinAvant = h.Conduite.Frein;
        Vector3 pedale = Pedale(contact);
        // Pédale relâchée : le pied l'effleure
        if (!frein && h.PedaleAccelerateur < 0.02f) pedale += new Vector3(0f, 0.004f, -0.008f);
        Donner(1, PiedDroit, talonDroit, pedale - talonDroit, urgence ? passageUrgent : passage, tout);

        // Pied gauche : embrayage, sinon repose-pied
        bool embraye = h.PedaleEmbrayage > 0.02f;
        PiedGauche = embraye ? PieceVehicule.Embrayage : PieceVehicule.Aucune;
        if (embraye)
        {
            Vector3 p = Pedale(ContactVehicule.Embrayage), dir = new Vector3(0.02f, 0.62f, 0.78f).normalized;
            Donner(0, PiedGauche, p - dir * longueur, dir, 0.1f, tout);
        }
        else
        {
            Vector3 p = Pedale(ContactVehicule.ReposePied);
            Donner(0, PiedGauche, talonGauche, p - talonGauche, 0.22f, tout);
        }
    }

    private void Passager(bool tout)
    {
        for (int c = 0; c < 2; c++)
        {
            Vector3 p = corps.Local(corps.Voiture.Point(c == 0 ? ContactVehicule.PiedPassagerGauche : ContactVehicule.PiedPassagerDroit));
            Donner(c, "sol", p, new Vector3(c == 0 ? -0.10f : 0.12f, 0.02f, 1f), 0.3f, tout);
        }
    }

    private void Donner(int cote, object cible, Vector3 talon, Vector3 direction, float duree, bool tout)
    {
        if (tout) corps.Pieds[cote].Placer(cible, talon, direction);
        else corps.Pieds[cote].Viser(cible, talon, direction, duree);
    }

    private Vector3 Pedale(ContactVehicule c)
    {
        corps.Voiture.Trouver(c, out var p, out var n, out _);
        return corps.Local(p + n * semelle);
    }

    private void Mesurer(Habitacle h)
    {
        // Du talon à la plante, sous la base des orteils
        var j = corps.Corps.Jambes[1];
        if (j.pointe != null)
        {
            Vector3 d = Quaternion.Inverse(j.bas.rotation * Quaternion.Inverse(j.reposBas)) * (j.pointe.position - j.bas.TransformPoint(j.talon));
            longueur = Mathf.Clamp(new Vector2(d.x, d.z).magnitude, 0.12f, 0.24f);
        }
        sol = h.Fiche.plancher;
        // Le talon droit reste entre les deux pédales, à la distance d'un pied
        Vector3 a = Pedale(ContactVehicule.Accelerateur), f = Pedale(ContactVehicule.Frein);
        float x = Mathf.Lerp(a.x, f.x, 0.42f);
        talonDroit = Talon((a + f) * 0.5f, x);
        Vector3 r = Pedale(ContactVehicule.ReposePied);
        talonGauche = Talon(r, r.x + 0.03f);
    }

    private Vector3 Talon(Vector3 pedale, float x)
    {
        float haut = pedale.y - sol, cote = pedale.x - x;
        return new Vector3(x, sol, pedale.z - Mathf.Sqrt(Mathf.Max(0.0025f, longueur * longueur - haut * haut - cote * cote)));
    }
}
