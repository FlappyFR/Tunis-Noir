using UnityEngine;

/// <summary>
/// Le levier de vitesse affiché. Il montre toujours le rapport réel de LectureConduite et passe toujours par le point mort, jamais en diagonale.
/// Une main peut le retenir un instant, le temps de l'attraper ; sans personne, il suit tout seul. Aucun effet sur la conduite.
/// </summary>
[DefaultExecutionOrder(11)] // juste après Habitacle
[RequireComponent(typeof(Habitacle))]
[DisallowMultipleComponent]
public class LevierVitesse : MonoBehaviour
{
    [Tooltip("Durée du mouvement d'un rapport à l'autre, en secondes.")] [SerializeField] private float duree = 0.15f;

    /// <summary>Rapport où il est enclenché : -1 à 5, 0 = point mort ou en chemin.</summary>
    public int Affiche { get; private set; }
    /// <summary>Inclinaison actuelle, en degrés : droite, avant.</summary>
    public Vector2 Position { get; private set; }
    public bool EnPlace => u >= 1f && !change;
    /// <summary>Il attend une main jusqu'à cette heure (Time.time).</summary>
    public float RetenuJusqua { get; set; }
    /// <summary>Jeu du levier au point mort, quand quelqu'un vérifie qu'il est libre.</summary>
    public Vector2 Jeu { get; set; }
    /// <summary>Appelé quand il s'enclenche.</summary>
    public event System.Action<int> Enclenche;

    private Habitacle h;
    private int vers;
    private bool change;
    private float u = 1f, longueur;
    private readonly Vector2[] chemin = new Vector2[4];

    private void Awake() => h = GetComponent<Habitacle>();
    private void Start() => h.Conduite.RapportChange += Changer;
    private void OnDestroy() { if (h != null && h.Conduite != null) h.Conduite.RapportChange -= Changer; }

    private void Changer(int ancien, int nouveau) { vers = nouveau; change = true; }

    /// <summary>Place du levier pour ce rapport, en degrés.</summary>
    public Vector2 Place(int rapport)
    {
        var f = h.Fiche;
        return rapport == 0 ? Vector2.zero : rapport < 0 ? f.grilleArriere : f.grille[Mathf.Clamp(rapport, 1, f.grille.Length) - 1];
    }

    private void Update()
    {
        if (h.Fiche == null) return;
        if (change && Time.time >= RetenuJusqua)
        {
            change = false;
            Affiche = 0;
            // Tout droit jusqu'au point mort, de côté, puis tout droit dans le rapport
            Vector2 but = Place(vers);
            (chemin[0], chemin[1], chemin[2], chemin[3]) = (Position, new Vector2(Position.x, 0f), new Vector2(but.x, 0f), but);
            longueur = 0f;
            for (int i = 1; i < 4; i++) longueur += Vector2.Distance(chemin[i - 1], chemin[i]);
            u = longueur > 0.01f ? 0f : 1f;
            if (u >= 1f) Affiche = vers;
        }
        if (u < 1f)
        {
            u = Mathf.Min(1f, u + Time.deltaTime / duree);
            float reste = Mathf.SmoothStep(0f, 1f, u) * longueur;
            Position = chemin[3];
            for (int i = 1; i < 4; i++)
            {
                float d = Vector2.Distance(chemin[i - 1], chemin[i]);
                if (reste <= d) { Position = d < 0.001f ? chemin[i] : Vector2.Lerp(chemin[i - 1], chemin[i], reste / d); break; }
                reste -= d;
            }
            if (u >= 1f) { Affiche = vers; Enclenche?.Invoke(vers); }
        }
        Vector2 p = Position + (Affiche == 0 && u >= 1f ? Jeu : Vector2.zero);
        h.Tourner(PieceVehicule.Levier, p.x, p.y);
        h.Tourner(PieceVehicule.SouffletDuLevier, p.x * 0.75f, p.y * 0.75f);
    }
}
