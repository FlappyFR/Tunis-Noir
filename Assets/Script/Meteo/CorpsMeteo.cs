using UnityEngine;

/// <summary>
/// Ce que le temps fait au corps du joueur (docs/METEO.md, partie 6) : la chaleur coûte du souffle, le sable ralentit et salit, l'eau colle aux vêtements et rend les bords glissants.
/// Aucun dégât, aucune jauge. L'eau elle-même est dans Mouille ; les gestes (col, front, bras devant le visage) sont dans CorpsEtMeteo.
/// </summary>
[RequireComponent(typeof(MoteurDeplacement), typeof(Mouille))]
[DisallowMultipleComponent]
public class CorpsMeteo : MonoBehaviour
{
    // ------------------------------------------------------------------
    // Les calculs, sans Unity
    // ------------------------------------------------------------------

    /// <summary>Dépenses, puis récupération, en pleine chaleur.</summary>
    public static readonly Vector2 EnPleineChaleur = new Vector2(1.25f, 0.8f);
    public const float DureeDUneBoisson = 300f, SaleteParMinute = 10f, FaceAuSable = 0.85f, EnrayageDansLeSable = 5f, BordMouille = 1.5f;
    /// <summary>Il a chaud : plus de 35°, en plein soleil, ni au vent, ni mouillé, ni désaltéré.</summary>
    public static bool AChaud(float temperature, bool soleil, float vent, float mouille, bool aBu) => temperature > 35f && soleil && vent < 25f && mouille < 0.3f && !aBu;
    /// <summary>Marcher contre le vent, de 0 à 1. marche et vent : sens, à plat.</summary>
    public static float Contre(Vector3 marche, Vector3 vent) => marche.sqrMagnitude < 0.001f ? 0f : EtatMeteo.Passage(0.35f, 0.75f, -Vector3.Dot(marche.normalized, vent.normalized));

    // ------------------------------------------------------------------
    // Pour les autres
    // ------------------------------------------------------------------

    /// <summary>Le sable vole ici : risque d'enrayage × 5. Sinon 1.</summary>
    public static float Enrayage(Vector3 place) => VentMeteo.VisagesCouverts && !CarteAbri.Abrite(place) ? EnrayageDansLeSable : 1f;
    /// <summary>Ce que coûte ce bord en souffle : 1,5 s'il est mouillé.</summary>
    public static float Bord(Vector3 point) => SolMouille.Humidite > 0.3f && !CarteAbri.Abrite(point + Vector3.up * 0.3f) ? BordMouille : 1f;
    /// <summary>Le joueur, s'il existe.</summary>
    public static CorpsMeteo DuJoueur { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => DuJoueur = null;

    public bool Chaud { get; private set; }
    /// <summary>De 0 à 1 : il marche contre le vent de sable.</summary>
    public float FaceAuVent { get; private set; }
    public bool DansLeSable { get; private set; }
    /// <summary>De 100 (propre) à 0.</summary>
    public float Proprete { get; set; } = 100f;
    public bool ABu => Time.time < finBoisson;
    /// <summary>Quintes de toux dans le sable (essais).</summary>
    public int Quintes { get; private set; }
    /// <summary>Le buste secoué par la toux, de 0 à 1.</summary>
    public float Secousse { get; private set; }
    public void Boire() => finBoisson = Time.time + DureeDUneBoisson;

    private MoteurDeplacement moteur;
    private Mouille mouille;
    private Squelette squelette;
    private Nage nage;
    private float prochain, finBoisson = -1f, prochaineToux, debutToux = -10f;
    private bool coupe;

    private void Awake() { moteur = GetComponent<MoteurDeplacement>(); mouille = GetComponent<Mouille>(); squelette = GetComponent<Squelette>(); DuJoueur = this; }
    private void Start() => nage = GetComponent<Nage>();
    private void OnEnable() { EtatTelephone.AvantDEnregistrer += Ecrire; EtatTelephone.Charge += Relire; Relire(); }
    private void OnDisable() { EtatTelephone.AvantDEnregistrer -= Ecrire; EtatTelephone.Charge -= Relire; Rendre(); }
    [System.Serializable] private class Donnees { public float salete; }
    private void Ecrire() => EtatTelephone.Actuel.Ecrire("corps et météo", new Donnees { salete = 100f - Proprete });
    private void Relire() => Proprete = 100f - Mathf.Clamp(EtatTelephone.Actuel.Lire<Donnees>("corps et météo").salete, 0f, 100f);

    private void Update()
    {
        float dt = Time.deltaTime;
        if (!Meteo.Actif) { if (Chaud || DansLeSable || FaceAuVent > 0f) Calmer(); Teindre(); return; }
        if (Time.time >= prochain) { prochain = Time.time + 0.5f; Lire(); }
        float but = DansLeSable && !coupe && moteur.AuSol && !moteur.Pilote ? Contre(moteur.DirectionVoulue, Meteo.Etat.VersOu) : 0f;
        FaceAuVent = Mathf.MoveTowards(FaceAuVent, but, dt / 0.6f);
        moteur.FacteurMeteo = Mathf.Lerp(1f, FaceAuSable, FaceAuVent);
        if (DansLeSable) { Proprete = Mathf.Max(0f, Proprete - SaleteParMinute * dt / 60f); Tousser(); }
        else if (mouille.Valeur > 0.5f) Proprete = Mathf.Min(100f, Proprete + 30f * dt / 60f); // l'eau emporte la poussière
        float x = Time.time - debutToux;
        Secousse = x < 1.1f ? Mathf.Max(0f, Mathf.Sin(x * Mathf.PI * 2f * 1.9f)) * (1f - x / 1.1f) : 0f;
        Teindre();
    }

    private void Lire()
    {
        Vector3 tete = transform.position + Vector3.up * 1.75f;
        var e = Meteo.Etat;
        bool dehors = moteur.enabled && !CarteAbri.Abrite(tete);
        DansLeSable = dehors && VentMeteo.VisagesCouverts && (nage == null || !nage.EnCours);
        bool venteux = VentMeteo.Force >= 25f;
        coupe = (DansLeSable || venteux) && VentMeteo.Coupe(tete);
        bool soleil = e.temperature > 35f && dehors && CielMeteo.Direct * CielMeteo.Clarte > 0.5f && !HabitantMeteo.ALOmbre(transform.position + Vector3.up * 0.4f);
        Chaud = AChaud(e.temperature, soleil, coupe ? 0f : VentMeteo.Force, mouille.Valeur, ABu);
        if (moteur.Souffle != null) moteur.Souffle.Chaleur = Chaud ? EnPleineChaleur : Vector2.one;
    }

    private void Calmer()
    {
        Chaud = DansLeSable = false; FaceAuVent = Secousse = 0f; moteur.FacteurMeteo = 1f;
        if (moteur.Souffle != null) moteur.Souffle.Chaleur = Vector2.one;
    }

    private void Tousser()
    {
        if (prochaineToux <= 0f || Time.time > prochaineToux + 60f) prochaineToux = Time.time + Random.Range(6f, 14f);
        if (Time.time < prochaineToux) return;
        prochaineToux = Time.time + Random.Range(22f, 50f); debutToux = Time.time; Quintes++;
        SonsDuJeu.Jouer(SonsDuCorps.ParDefaut.toux, squelette != null && squelette.Valide ? squelette.Tete.position : transform.position + Vector3.up * 1.6f, 1.2f, 14f, 0.4f, transform);
    }
    /// <summary>La prochaine quinte vient tout de suite (essais).</summary>
    public void TousserMaintenant() => prochaineToux = Time.time;

    // ------------------------------------------------------------------
    // Vêtements trempés, vêtements couverts de sable
    // ------------------------------------------------------------------

    private static readonly int Couleur = Shader.PropertyToID("_BaseColor"), Lisse = Shader.PropertyToID("_Smoothness");
    private static readonly Color Poussiere = new Color(0.80f, 0.66f, 0.46f);
    private SkinnedMeshRenderer[] peaux;
    private MaterialPropertyBlock bloc;
    private Vector2 pose = Vector2.zero;
    /// <summary>Assombri par l'eau, puis recouvert de poussière, de 0 à 1.</summary>
    public Vector2 Aspect => pose;

    private void Teindre()
    {
        var but = new Vector2(EtatMeteo.Passage(0.05f, 0.9f, mouille.Valeur), Mathf.Clamp01(1f - Proprete / 100f));
        if ((but - pose).sqrMagnitude < 0.0002f && (but != Vector2.zero || pose == Vector2.zero)) return;
        pose = but;
        if (peaux == null) { var a = GetComponentInChildren<Animator>(); peaux = a != null ? a.GetComponentsInChildren<SkinnedMeshRenderer>(true) : new SkinnedMeshRenderer[0]; bloc = new MaterialPropertyBlock(); }
        foreach (var r in peaux)
        {
            if (r == null) continue;
            var m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++)
            {
                if (m[i] == null || !m[i].HasProperty(Couleur)) continue;
                if (pose == Vector2.zero) { r.SetPropertyBlock(null, i); continue; }
                Color c = m[i].GetColor(Couleur);
                Color v = Color.Lerp(c, new Color(c.r * Poussiere.r * 1.25f, c.g * Poussiere.g * 1.25f, c.b * Poussiere.b * 1.25f, c.a), pose.y) * Mathf.Lerp(1f, 0.6f, pose.x); v.a = c.a;
                bloc.Clear(); bloc.SetColor(Couleur, v);
                if (m[i].HasProperty(Lisse)) bloc.SetFloat(Lisse, Mathf.Lerp(m[i].GetFloat(Lisse), 0.72f, pose.x * 0.8f));
                r.SetPropertyBlock(bloc, i);
            }
        }
    }
    private void Rendre() { if (moteur != null) Calmer(); if (peaux == null || pose == Vector2.zero) return; pose = Vector2.zero; foreach (var r in peaux) if (r != null) for (int i = 0; i < r.sharedMaterials.Length; i++) r.SetPropertyBlock(null, i); }
}
