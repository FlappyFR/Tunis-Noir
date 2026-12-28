using System;
using UnityEngine;

/// <summary>
/// Le corps réagit au temps (docs/DEPLACEMENT.md, partie 13) : main en visière face au soleil, front essuyé en pleine canicule, épaules rentrées et tête basse sous la pluie,
/// col ouvert et dos rond quand il a chaud, buste penché et bras devant le visage contre le vent de sable (docs/METEO.md, partie 6).
/// À l'abri d'un toit, il ne fait rien.
/// </summary>
[DefaultExecutionOrder(56)] // après le regard, avant les mains
[RequireComponent(typeof(MainsIK), typeof(Squelette), typeof(MoteurDeplacement))]
[DisallowMultipleComponent]
public class CorpsEtMeteo : MonoBehaviour
{
    public enum Reaction { Aucune, Visiere, Front, Col, Bras }

    [Tooltip("Temps entre deux gestes, en secondes.")] public Vector2 intervalle = new Vector2(20f, 45f);
    [Tooltip("Durée de la main en visière, puis du front essuyé.")] [SerializeField] private Vector2 durees = new Vector2(2.6f, 1.6f);
    [Tooltip("Épaules rentrées sous la pluie, en degrés.")] [SerializeField] private float epaules = 9f;

    public Reaction EnCours { get; private set; }
    /// <summary>Épaules rentrées, de 0 à 1.</summary>
    public float Rentre { get; private set; }
    public bool Abrite { get; private set; }

    private MainsIK mains;
    private Squelette corps;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private InventaireArmes inventaire;
    private MainsOccupees occupees;
    private Nage nage;
    private float prochain, debut, prochainAbri, accable;
    private CorpsMeteo meteo;
    /// <summary>Le dos rond de celui qui a trop chaud, de 0 à 1.</summary>
    public float Accable => accable;

    private void Awake()
    {
        mains = GetComponent<MainsIK>();
        corps = GetComponent<Squelette>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        prochain = UnityEngine.Random.Range(2f, 6f);
    }

    private void Start()
    {
        inventaire = GetComponent<InventaireArmes>();
        occupees = GetComponent<MainsOccupees>();
        nage = GetComponent<Nage>();
        meteo = GetComponent<CorpsMeteo>();
    }

    // Contre le sable, il marche ou trotte le bras levé : seulement les mains vides
    private bool BrasLibre => moteur.enabled && !moteur.Pilote && moteur.AuSol && etats.Corps == null && etats.HautLibre && moteur.Allure != Allure.Sprint && moteur.FaceVers == Vector3.zero
                              && (inventaire == null || (inventaire.CaseEnMain == 0 && inventaire.CaseVoulue == 0)) && (occupees == null || occupees.Actuelle == MainsOccupees.Occupation.Aucune);

    private bool Libre => moteur.enabled && !moteur.Pilote && moteur.AuSol && etats.Corps == null && etats.HautLibre && moteur.VitesseSol < 2.3f && moteur.FaceVers == Vector3.zero
                          && (inventaire == null || (inventaire.CaseEnMain == 0 && inventaire.CaseVoulue == 0)) && (occupees == null || occupees.Actuelle == MainsOccupees.Occupation.Aucune) && (nage == null || !nage.EnCours);

    // Il regarde vers le soleil, et le soleil n'est ni couché ni juste au-dessus
    private bool FaceAuSoleil
    {
        get
        {
            var s = RenderSettings.sun;
            if (s == null || !s.isActiveAndEnabled) return false;
            Vector3 vers = -s.transform.forward;
            float h = Mathf.Asin(Mathf.Clamp(vers.y, -1f, 1f)) * Mathf.Rad2Deg;
            return h > 3f && h < 62f && Vector3.Angle(Vector3.ProjectOnPlane(corps.Tete.rotation * Quaternion.Inverse(corps.ReposTete) * Vector3.forward, Vector3.up), Vector3.ProjectOnPlane(vers, Vector3.up)) < 42f;
        }
    }

    private void Update()
    {
        if (!corps.Valide) return;
        if (Time.time >= prochainAbri) { prochainAbri = Time.time + 0.5f; Abrite = Meteo.Actif && Meteo.Etat.pluie > 0.1f ? CarteAbri.Abrite(transform.position + Vector3.up * 1.75f) : moteur.Rayon(transform.position + Vector3.up * 1.9f, Vector3.up, 25f, out _); }
        float face = meteo != null ? meteo.FaceAuVent : 0f;
        if (EnCours == Reaction.Bras) { if (face < 0.3f || !BrasLibre) Finir(); return; }
        if (face > 0.5f && BrasLibre) { EnCours = Reaction.Bras; debut = Time.time; return; }
        if (EnCours != Reaction.Aucune)
        {
            if (!Libre || Time.time - debut > (EnCours == Reaction.Visiere ? durees.x : durees.y)) Finir();
            return;
        }
        if (Meteo.Actuel is Temps.Doux or Temps.Pluie || Abrite || !Libre || Time.time < prochain || SousParapluie) return;
        if (Meteo.Actuel == Temps.Canicule && (UnityEngine.Random.value < 0.6f || !FaceAuSoleil)) EnCours = Derniere == Reaction.Front ? Reaction.Col : Reaction.Front; // le front, puis le col
        else if (FaceAuSoleil) EnCours = Reaction.Visiere;
        else return;
        debut = Time.time;
    }

    private Parapluie parapluie;
    private bool SousParapluie => (parapluie != null || TryGetComponent(out parapluie)) && parapluie.EnMain;

    /// <summary>Le prochain geste peut venir tout de suite (tests).</summary>
    public void Maintenant() => prochain = 0f;

    /// <summary>Le dernier geste fait.</summary>
    public Reaction Derniere { get; private set; }

    private void Finir()
    {
        if (EnCours != Reaction.Bras) Derniere = EnCours;
        EnCours = Reaction.Aucune;
        prochain = Time.time + UnityEngine.Random.Range(intervalle.x, intervalle.y);
    }

    private void LateUpdate()
    {
        bool present = corps.Valide && corps.Animator.enabled;
        Rentre = Mathf.MoveTowards(Rentre, present && Meteo.Actuel == Temps.Pluie && !Abrite && !SousParapluie && moteur.enabled && (nage == null || !nage.EnCours) ? 1f : 0f, Time.deltaTime / 1.2f);
        if (!present) return;
        if (Rentre > 0f)
        {
            float w = Mathf.SmoothStep(0f, 1f, Rentre);
            foreach (var os in corps.Colonne) os.rotation = Quaternion.AngleAxis(5f * w / corps.Colonne.Length, transform.right) * os.rotation;
            for (int c = 0; c < 2; c++) if (corps.Epaules[c] != null) corps.Epaules[c].rotation = Quaternion.AngleAxis((c == 0 ? -1f : 1f) * epaules * w, transform.forward) * Quaternion.AngleAxis((c == 0 ? 1f : -1f) * epaules * 0.8f * w, Vector3.up) * corps.Epaules[c].rotation;
            if (corps.Cou != null) corps.Cou.rotation = Quaternion.AngleAxis(9f * w, transform.right) * corps.Cou.rotation;
        }
        // Accablé par la chaleur quand il ne bouge pas ; penché contre le sable ; secoué par la toux
        accable = Mathf.MoveTowards(accable, meteo != null && meteo.Chaud && moteur.enabled && moteur.VitesseSol < 0.3f && moteur.FaceVers == Vector3.zero ? 1f : 0f, Time.deltaTime / 2.5f);
        if (meteo != null && accable + meteo.FaceAuVent + meteo.Secousse > 0.001f)
        {
            float chaud = Mathf.SmoothStep(0f, 1f, accable), penche = 4f * chaud + 15f * Mathf.SmoothStep(0f, 1f, meteo.FaceAuVent) + 7f * meteo.Secousse;
            foreach (var os in corps.Colonne) os.rotation = Quaternion.AngleAxis(penche / corps.Colonne.Length, transform.right) * os.rotation;
            for (int c = 0; c < 2; c++) if (corps.Epaules[c] != null) corps.Epaules[c].rotation = Quaternion.AngleAxis((c == 0 ? 1f : -1f) * 5f * chaud, transform.forward) * corps.Epaules[c].rotation; // elles tombent
            if (corps.Cou != null) corps.Cou.rotation = Quaternion.AngleAxis(7f * chaud + 6f * meteo.FaceAuVent + 9f * meteo.Secousse, transform.right) * corps.Cou.rotation;
        }
        float t = Time.time - debut;
        if (EnCours == Reaction.Bras)
        {
            mains.Reserver(0);
            // L'avant-bras en travers, devant les yeux
            mains.PoserSurLeCorps(0, corps.Tete, new Vector3(0.05f, 0.125f, 0.20f), new Vector3(0.1f, 0.15f, 1f), new Vector3(1f, 0.28f, -0.1f), 1f, 0.35f);
        }
        else if (EnCours == Reaction.Col)
        {
            mains.Reserver(1);
            // Deux doigts dans le col : il tire, deux fois, pour faire passer l'air
            float tire = Mathf.Max(0f, Mathf.Sin(Mathf.InverseLerp(0.4f, 1.25f, t) * Mathf.PI * 4f)) * 0.025f;
            if (t < durees.y - 0.3f) mains.PoserSurLeCorps(1, corps.Tete, new Vector3(0.02f, -0.115f, 0.115f + tire), new Vector3(0.1f, 0.35f, 1f), new Vector3(-0.8f, 0.55f, -0.1f), 1f, 0.35f);
        }
        else if (EnCours == Reaction.Visiere)
        {
            mains.Reserver(0);
            // Paume vers le bas, l'index contre le front
            mains.PoserSurLeCorps(0, corps.Tete, new Vector3(-0.005f, 0.115f, 0.145f), new Vector3(0f, 0.94f, 0.34f), new Vector3(1f, -0.05f, 0.12f), 1f, 0.4f);
        }
        else if (EnCours == Reaction.Front)
        {
            mains.Reserver(1);
            // Le dos de la main passe sur le front, de gauche à droite
            float p = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.1f, t));
            if (t < durees.y - 0.35f) mains.PoserSurLeCorps(1, corps.Tete, new Vector3(Mathf.Lerp(-0.045f, 0.075f, p), 0.115f, Mathf.Lerp(0.125f, 0.095f, p)), new Vector3(Mathf.Lerp(-0.1f, 0.5f, p), 0.25f, 1f), new Vector3(-1f, 0.18f, Mathf.Lerp(0f, 0.5f, p)), 1f, 0.35f);
        }
    }
}
