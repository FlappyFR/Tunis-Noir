using UnityEngine;

/// <summary>
/// À l'arrêt, il ne reste jamais figé : il change d'appui, se gratte le bras, regarde autour, roule les épaules (docs/DEPLACEMENT.md, partie 13).
/// Toutes les 6 à 15 s, jamais deux fois le même geste. Essoufflé, il reprend son souffle, penché en avant.
/// </summary>
[RequireComponent(typeof(AnimationCorps), typeof(MoteurDeplacement), typeof(GestionnaireEtats))]
[DisallowMultipleComponent]
public class AttentesVariees : MonoBehaviour
{
    [Tooltip("Temps entre deux gestes, en secondes.")] public Vector2 intervalle = new Vector2(6f, 15f);
    [Tooltip("Essoufflé en dessous de cette valeur, remis au-dessus de l'autre.")] [SerializeField] private Vector2 essouffle = new Vector2(30f, 65f);

    public Geste Dernier { get; private set; } = Geste.Attente;
    public int Nombre { get; private set; }

    private static readonly Geste[] gestes = { Geste.AttenteAppui, Geste.AttenteBras, Geste.AttenteRegard, Geste.AttenteEpaules };
    private AnimationCorps corps;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private Souffle souffle;
    private InventaireArmes inventaire;
    private MainsOccupees mains;
    private PivotSurPlace pivot;
    private float prochain;

    private void Awake()
    {
        corps = GetComponent<AnimationCorps>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        souffle = GetComponent<Souffle>();
    }

    private void Start()
    {
        inventaire = GetComponent<InventaireArmes>();
        mains = GetComponent<MainsOccupees>();
        pivot = GetComponent<PivotSurPlace>();
    }

    private bool Tranquille => moteur.enabled && !moteur.Pilote && moteur.AuSol && moteur.Allure == Allure.Immobile && moteur.VitesseSol < 0.02f && !moteur.EstAccroupi && moteur.FaceVers == Vector3.zero
                               && etats.Corps == null && etats.Haut == null && etats.HautLibre && corps.isActiveAndEnabled && corps.GesteEnCours == null && corps.PartEnMarche <= 0f
                               && (inventaire == null || (inventaire.CaseEnMain == 0 && inventaire.CaseVoulue == 0)) && (pivot == null || !pivot.EnCours);

    private void Update()
    {
        if (!Tranquille)
        {
            if (corps.AttenteEnCours != Geste.Attente && moteur.Allure == Allure.Immobile) corps.FinirLAttente();
            Attendre();
            return;
        }
        if (corps.AttenteEnCours == Geste.AttenteEssouffle)
        {
            if (souffle.Valeur > essouffle.y) { corps.FinirLAttente(0.9f); Attendre(); }
            return;
        }
        if (souffle.Valeur < essouffle.x)
        {
            if (corps.AttenteEnCours != Geste.Attente) corps.FinirLAttente(0.4f); // reprendre son souffle passe avant
            else corps.JouerAttente(Geste.AttenteEssouffle, 0.8f);
            return;
        }
        if (corps.AttenteEnCours != Geste.Attente) { Attendre(); return; } // le temps compte à partir de la fin du geste
        if (Time.time < prochain) return;
        Geste g;
        do g = gestes[Random.Range(0, gestes.Length)]; while (g == Dernier || (mains != null && mains.Actuelle != MainsOccupees.Occupation.Aucune && g == Geste.AttenteBras));
        Attendre();
        if (!corps.JouerAttente(g)) return;
        Dernier = g;
        Nombre++;
    }

    private void Attendre() => prochain = Time.time + Random.Range(intervalle.x, intervalle.y);
}
