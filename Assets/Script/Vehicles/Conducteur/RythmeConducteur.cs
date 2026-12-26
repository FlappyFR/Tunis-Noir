using UnityEngine;

/// <summary>
/// La radio lui plaît : il bat la mesure du bout des doigts sur le volant, ou de la tête, quelques secondes, puis s'arrête.
/// Seulement en ligne droite, jamais pendant un geste, plus souvent quand la musique est forte. Sans tempo connu, il n'essaie pas.
/// </summary>
[DefaultExecutionOrder(66)] // après RegardConducteur, avant MainsVolant
[RequireComponent(typeof(CorpsConducteur), typeof(MainsVolant), typeof(GestesHabitacle))]
[DisallowMultipleComponent]
public class RythmeConducteur : MonoBehaviour
{
    [Tooltip("Il bat la mesure pendant une durée au hasard entre x et y, en secondes.")] [SerializeField] private Vector2 duree = new Vector2(8f, 20f);
    [Tooltip("Attente moyenne entre deux fois, en secondes : volume au minimum (x), à fond (y).")] [SerializeField] private Vector2 attente = new Vector2(75f, 18f);
    [Tooltip("Volant à moins de tant de degrés.")] [SerializeField] private float toutDroit = 15f;
    [Tooltip("Hochement de tête, en degrés.")] [SerializeField] private float tete = 4.5f;
    [Tooltip("Au-dessus de ce tempo, la tête ne marque qu'un temps sur deux.")] [SerializeField] private float tropVite = 105f;

    private CorpsConducteur corps;
    private MainsVolant mains;
    private GestesHabitacle gestes;
    private Habitacle h;
    private EmetteurRadio radio;
    private float fin, poids, vide;
    private bool parLaTete;
    private int main;

    /// <summary>Il bat la mesure en ce moment.</summary>
    public bool Bat => poids > 0.01f;
    /// <summary>1 au moment exact du temps, 0 au milieu (tests).</summary>
    public float Appui { get; private set; }
    public bool ParLaTete => parLaTete;

    private void Awake()
    {
        corps = GetComponent<CorpsConducteur>();
        mains = GetComponent<MainsVolant>();
        gestes = GetComponent<GestesHabitacle>();
    }

    private void OnDisable() { poids = fin = 0f; if (mains != null) mains.LeverLesDoigts(0f, 0f); }

    /// <summary>Commence tout de suite, si tout s'y prête.</summary>
    public bool Commencer(bool avecLaTete, float secondes)
    {
        if (!Possible(out _)) return false;
        parLaTete = avecLaTete;
        // La main qui tient le volant ; à deux mains, n'importe laquelle
        main = mains.Etat(1) == MainsVolant.EtatMain.Tient && Random.value < 0.5f ? 1 : 0;
        fin = Time.time + secondes;
        return true;
    }

    private bool Possible(out MorceauRadio m)
    {
        m = null;
        if (!corps.Assis || !corps.Conduit || corps.Libre.HasValue || corps.Voiture == null) return false;
        if (h != corps.Voiture) { h = corps.Voiture; h.TryGetComponent(out radio); }
        if (radio == null || !radio.Marche || radio.Cran < 2 || radio.EntreDeuxStations) return false;
        var l = radio.EnCours;
        m = l.morceau;
        if (m == null || m.genre != GenreRadio.Musique || m.DureeDuTemps <= 0f || l.avant != null || l.voix != null) return false;
        var c = h.Conduite;
        return Mathf.Abs(h.AngleVolant) < toutDroit && gestes.EnCours(0) == null && gestes.EnCours(1) == null && gestes.EnAttente(0) + gestes.EnAttente(1) == 0
               && !c.FreinAMain && c.Rapport >= 0 && c.Acceleration.magnitude < 5f;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool possible = Possible(out var m);
        if (!possible) fin = 0f;
        else if (Time.time > fin && poids <= 0f)
        {
            vide += dt;
            float moyenne = Mathf.Lerp(attente.x, attente.y, radio.Cran / (float)EmetteurRadio.CranMaximum);
            if (vide > 4f && Random.value < dt / moyenne) { vide = 0f; Commencer(Random.value < 0.45f, Random.Range(duree.x, duree.y)); }
        }
        poids = Mathf.MoveTowards(poids, possible && Time.time < fin ? 1f : 0f, dt / (possible ? 0.5f : 0.15f));
        if (poids <= 0f || m == null) { if (Appui != 0f) { Appui = 0f; mains.LeverLesDoigts(0f, 0f); } return; }

        // Où on en est entre deux temps : 0 = pile dessus
        double temps = (radio.EnCours.temps - m.premierTemps) / m.DureeDuTemps;
        if (parLaTete && m.tempo > tropVite) temps *= 0.5;
        float u = (float)(temps - System.Math.Floor(temps));
        if (parLaTete)
        {
            // La tête tombe sur le temps et remonte plus doucement
            Appui = u < 0.45f ? 1f - Mathf.SmoothStep(0f, 1f, u / 0.45f) : u > 0.72f ? Mathf.SmoothStep(0f, 1f, (u - 0.72f) / 0.28f) : 0f;
            corps.Regard += new Vector2(0f, -tete * Appui * poids);
        }
        else
        {
            // Les doigts se lèvent, puis retombent d'un coup sur le temps
            float leve = u < 0.22f ? 0f : u < 0.75f ? Mathf.SmoothStep(0f, 1f, (u - 0.22f) / 0.53f) : 1f - Mathf.Pow((u - 0.75f) / 0.25f, 2f);
            Appui = 1f - leve;
            mains.LeverLesDoigts(main == 0 ? leve * poids : 0f, main == 1 ? leve * poids : 0f);
        }
    }
}
