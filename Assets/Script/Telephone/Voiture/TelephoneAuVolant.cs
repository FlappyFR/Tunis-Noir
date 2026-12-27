using System;
using UnityEngine;

/// <summary>
/// Le téléphone de celui qui conduit (docs/TELEPHONE.md, « En voiture ») : posé sur son support, touché de la main droite. Au-dessus de 10 km/h,
/// seuls les appels marchent, en mains libres ; le reste attend l'arrêt. Un passager n'est pas concerné. Ajouté par Telephone, qui le fait avancer.
/// </summary>
[DefaultExecutionOrder(71)] // LateUpdate : le corps assis est à sa place
[DisallowMultipleComponent]
public class TelephoneAuVolant : MonoBehaviour
{
    private Telephone telephone;
    private ReglagesTelephone R;
    private PlayerVehicleInteraction joueur;
    private EntreeSortie entree;
    private GestesHabitacle gestes;
    private EnterableVehicle voiture;

    public SupportTelephone Support { get; private set; }
    /// <summary>Il est dans une voiture, au volant ou en train d'entrer ou de sortir.</summary>
    public bool Dedans => joueur != null && joueur.IsInVehicle;
    public bool Monte => Dedans || entree != null && entree.Occupe;
    /// <summary>Il est en train d'ouvrir une portière de cette voiture.</summary>
    public bool Vers(Component v) => entree != null && entree.EnCours is EntreeSortie.Phase.Approche or EntreeSortie.Phase.Entrer && entree.Porte != null && entree.Porte.transform.IsChildOf(v.transform);
    /// <summary>Il conduit : le téléphone est sur le support, pas dans sa main.</summary>
    public bool Conduit => Dedans && joueur.CurrentVehicle.Car.HasDriver;
    public CarController Voiture => Dedans ? joueur.CurrentVehicle.Car : null;
    /// <summary>La voiture roule : appels seulement.</summary>
    public bool Roule { get; private set; }
    /// <summary>Il s'en sert. L'écran s'allume quand son doigt arrive.</summary>
    public bool Ouvert { get; private set; }
    public bool Allume { get; private set; }
    /// <summary>Un appel en mains libres.</summary>
    public bool EnLigne { get; set; }
    /// <summary>L'écran éclaire, sur son support.</summary>
    public bool EcranAllume => Conduit && (Allume || Support != null && Support.Pose && telephone.Appels.EnCours);
    /// <summary>L'écran répond.</summary>
    public bool Pret => Allume && !ToucheEnAttente;
    public bool ToucheEnAttente => gestes != null && gestes.ToucheEnAttente;

    internal void Preparer(Telephone t) => (telephone, R) = (t, ReglagesTelephone.ParDefaut);

    private void Start()
    {
        joueur = GetComponent<PlayerVehicleInteraction>();
        entree = GetComponent<EntreeSortie>();
        gestes = GetComponent<GestesHabitacle>();
        if (gestes != null) gestes.TelephoneInterrompu += Fermer;
    }

    private void OnDestroy() { if (gestes != null) gestes.TelephoneInterrompu -= Fermer; }

    /// <summary>Peut-il s'en servir maintenant ? Sinon, dit pourquoi.</summary>
    public bool Peut(out string raison)
    {
        raison = "";
        if (Support != null && !gestes.Possible) raison = "les mains sont prises";
        else if (Affrontement.EnCours) raison = "pas pendant un combat";
        return raison == "";
    }

    public void Ouvrir()
    {
        if (Ouvert) return;
        (Ouvert, Allume) = (true, false);
        Toucher(() => Allume = Ouvert);
    }

    /// <summary>Un appui sur l'écran : l'action part quand le doigt touche.</summary>
    public void Toucher(Action action)
    {
        // Pas de support dans cette voiture, ou mains prises : tout de suite
        if (Support == null || !gestes.ToucherLeTelephone(Support, () => Ouvert && !Roule && !EnLigne, action)) action();
    }

    public void Fermer()
    {
        if (!Ouvert && !Allume) return;
        Ouvert = Allume = false;
        if (gestes != null) gestes.LaisserLeTelephone();
    }

    /// <summary>Appelé par Telephone, une fois par image.</summary>
    internal void Avancer()
    {
        var ici = Conduit ? joueur.CurrentVehicle : null;
        if (ici != voiture)
        {
            if (Support != null) Support.Retirer();
            Fermer();
            voiture = ici;
            Support = ici != null && ici.TryGetComponent<Habitacle>(out var h) ? SupportTelephone.De(h) : null;
        }
        float v = ici != null ? ici.Car.SpeedKmh : 0f;
        Roule = ici != null && (Roule ? v > R.arretEnVoiture * 0.8f : v > R.arretEnVoiture);
    }

    /// <summary>Où est le doigt sur l'écran, et s'il appuie.</summary>
    internal void Viser(Vector2 endroit, bool appuie) { if (gestes != null) gestes.ViserLeTelephone(endroit, appuie); }

    /// <summary>Il a vibré : un coup d'œil vers le support.</summary>
    internal void SentirVibrer()
    {
        if (Support != null && Support.Pose && TryGetComponent<RegardConducteur>(out var r)) r.Attirer(Support.transform.TransformPoint(Support.Place.position), 0.5f, Support.transform);
    }

    private void LateUpdate()
    {
        if (Support == null) return;
        gestes.SuivreLaMain();
        Support.Eclairer(telephone.Ecran.Image, EcranAllume);
    }
}
