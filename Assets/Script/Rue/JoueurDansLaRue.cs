using UnityEngine;

/// <summary>Le joueur tel que la rue le voit : à pied ou en voiture, vitre ouverte ou non, calme ou en train de se battre. Lu une fois par image.</summary>
public struct JoueurDansLaRue
{
    public bool existe, enVoiture, combat, sprint, arme, blesse, passagerInconnu;
    public Transform racine, vehicule;
    public Vector3 tete;
    public float vitesse;
    /// <summary>Vitre la plus ouverte, de 0 à 1. À pied : 1.</summary>
    public float vitre;
    /// <summary>Vitres embuées : on ne voit pas qui conduit.</summary>
    public bool embuee;
    /// <summary>Identifiant de la voiture, toujours le même.</summary>
    public string voiture;

    /// <summary>On peut le saluer : ni combat, ni course, ni arme à la main.</summary>
    public bool Tranquille => existe && !combat && !sprint && !arme;
    /// <summary>Il comprend ce qu'on lui dit : à pied, ou vitre à moitié ouverte et sous 20 km/h.</summary>
    public bool Entend => !enVoiture || vitre >= 0.5f && vitesse < 20f / 3.6f;

    private static JoueurDansLaRue lu;
    private static int image = -1;
    private static ThirdPersonController joueur;
    private static Squelette corps;
    private static InventaireArmes armes;
    private static Blessures plaies;
    private static Sante sante;
    private static PlayerVehicleInteraction lien;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { lu = default; image = -1; joueur = null; }

    public static JoueurDansLaRue Lire()
    {
        if (image == Time.frameCount) return lu;
        image = Time.frameCount;
        var j = ThirdPersonControllerCache.Get();
        if (j == null) return lu = default;
        if (j != joueur) { joueur = j; j.TryGetComponent(out corps); j.TryGetComponent(out armes); j.TryGetComponent(out plaies); j.TryGetComponent(out sante); j.TryGetComponent(out lien); }
        var v = lien != null ? lien.CurrentVehicle : null;
        lu = new JoueurDansLaRue
        {
            existe = true, racine = j.transform, enVoiture = v != null, vehicule = v != null ? v.transform : null, combat = Affrontement.EnCours,
            tete = corps != null && corps.Valide ? corps.Tete.position + Vector3.up * 0.08f : j.transform.position + Vector3.up * 1.65f,
            sprint = v == null && j.IsSprinting, arme = v == null && armes != null && armes.ArmeSortie, vitesse = v == null ? j.CurrentSpeed : 0f, vitre = v == null ? 1f : 0f, voiture = "",
            blesse = plaies != null && plaies.Saignement > 0f || sante != null && sante.Proportion < 0.5f,
        };
        if (v != null) LireLaVoiture(v);
        return lu;
    }

    private static void LireLaVoiture(EnterableVehicle v)
    {
        lu.voiture = "v" + IdentiteVehicule.De(v).Numero;
        if (v.TryGetComponent<Rigidbody>(out var r)) lu.vitesse = r.linearVelocity.magnitude;
        if (v.TryGetComponent<EquipementVoiture>(out var e)) lu.vitre = Mathf.Max(e.VitreOuverte(-1), e.VitreOuverte(1));
        // Une vitre cassée ou une portière ouverte comptent aussi
        if (v.TryGetComponent<SonHabitacle>(out var son)) lu.vitre = Mathf.Max(lu.vitre, son.Ouverture >= 0.5f ? 1f : 0f);
        lu.embuee = lu.vitre < 0.3f && v.TryGetComponent<Buee>(out var buee) && buee.Cache;
        var p = PassagerVoiture.De(v);
        lu.passagerInconnu = p != null && p.Assis && !p.TryGetComponent<Reconnaissance>(out _);
    }
}
