using UnityEngine;

/// <summary>
/// À l'arrêt, quand on regarde trop sur le côté, tout le corps se tourne, avec de vrais pas, jusqu'à faire face à la caméra.
/// Avancer pendant le pivot l'interrompt tout de suite.
/// </summary>
[DefaultExecutionOrder(45)] // après AnimationCorps, qui avance le temps du geste
[DisallowMultipleComponent]
public class PivotSurPlace : MonoBehaviour
{
    [Tooltip("Au-delà de cet angle, il se tourne.")] [SerializeField] private float seuil = 80f;
    [Tooltip("Seuil avec l'arme levée.")] [SerializeField] private float seuilArme = 60f;
    [Tooltip("Au-delà, un demi-tour au lieu d'un quart de tour.")] [SerializeField] private float seuilDemiTour = 120f;
    [Tooltip("L'angle doit durer ce temps-là, en secondes.")] [SerializeField] private float patience = 0.2f;
    [SerializeField] private float dureeQuart = 0.6f, dureeDemiTour = 0.9f, dureeAccroupi = 0.6f;
    [Tooltip("Si la caméra continue de tourner, la cible suit de cet angle au plus.")] [SerializeField] private float suite = 30f;

    public bool EnCours => etat.EnCours;
    /// <summary>Angle que le corps va parcourir, en degrés.</summary>
    public float AngleVise { get; private set; }

    private Etat etat;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private Regard regard;
    private PoidsIK poids;
    private ThirdPersonController personnage;
    private float attente, angleDepart, fait, yawCamera;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        regard = GetComponent<Regard>();
        poids = GetComponent<PoidsIK>();
        personnage = GetComponent<ThirdPersonController>();
        etat = new Etat("Pivot", Priorites.Pivot) { Melange = 0.12f, Fin = _ => corps.FinirLeGeste(moteur.DirectionVoulue == Vector3.zero ? 0.2f : 0.1f) };
    }

    private bool Regarde => personnage != null && personnage.CameraPied != null && personnage.CameraPied.RegardLibre;
    private bool Arrete => moteur.enabled && moteur.AuSol && !moteur.Glisse && moteur.DirectionVoulue.sqrMagnitude < 0.0001f && moteur.VitesseSol < 0.1f;

    // En photo, ses yeux sont sur l'écran du téléphone, que son bras ne peut pas emmener au-delà de 60° : c'est la caméra qui compte
    private float Angle => personnage != null && personnage.Cadre ? regard.AngleDeLaVue : regard.Angle;

    private void Update()
    {
        if (etat.EnCours) { Tourner(); return; }
        bool cadre = personnage != null && personnage.Cadre;
        if (!Arrete || etats.Corps != null || Regarde && !cadre || corps.GesteEnCours != null || regard.Priorite < (cadre ? 3 : 5)) { attente = 0f; return; }
        float limite = cadre || personnage != null && personnage.FaceALaCamera ? seuilArme : seuil;
        attente = Mathf.Abs(Angle) > limite ? attente + Time.deltaTime : 0f;
        if (attente >= patience) Commencer();
    }

    private void Commencer()
    {
        attente = 0f;
        float angle = Angle;
        bool droite = angle > 0f, demi = Mathf.Abs(angle) > seuilDemiTour;
        Geste g;
        float duree;
        if (moteur.EstAccroupi) // un quart de tour, joué deux fois pour un demi-tour
        {
            g = droite ? Geste.PivotAccroupi90D : Geste.PivotAccroupi90G;
            duree = dureeAccroupi;
            if (demi) angle *= 0.5f;
        }
        else
        {
            g = demi ? (droite ? Geste.Pivot180D : Geste.Pivot180G) : droite ? Geste.Pivot90D : Geste.Pivot90G;
            duree = demi ? dureeDemiTour : dureeQuart;
        }
        etat.Duree = duree;
        etat.IK = new Poids(0.5f, 1f, 0f, poids.Actuel.mainArme);
        if (!etats.Demander(etat)) return;
        angleDepart = AngleVise = angle;
        fait = 0f;
        yawCamera = transform.eulerAngles.y + Angle;
        var m = corps.Catalogue.De(g);
        if (m == null || !corps.Jouer(g, 0.12f, m.mesures.duree / duree)) { etats.Terminer(etat); return; }
    }

    private void Tourner()
    {
        var m = corps.MesuresDuGeste;
        if (!Arrete || m == null) { etats.Terminer(etat); return; }
        // Si la caméra continue, la cible suit, sans dépasser 30° de plus
        float ecart = Mathf.DeltaAngle(yawCamera, transform.eulerAngles.y + Angle);
        if (!moteur.EstAccroupi || Mathf.Abs(Angle) < seuilDemiTour) AngleVise = angleDepart + Mathf.Clamp(ecart, -suite, suite);
        float total = m.Cap(m.duree), part = Mathf.Abs(total) > 1f ? Mathf.Clamp01(m.Cap(corps.TempsDuGeste) / total) : Mathf.Clamp01(corps.TempsDuGeste / m.duree);
        bool fini = corps.TempsDuGeste >= m.duree - 0.001f;
        if (fini) part = 1f;
        float voulu = AngleVise * part;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + voulu - fait, 0f);
        fait = voulu;
        if (fini) etats.Terminer(etat);
    }
}
