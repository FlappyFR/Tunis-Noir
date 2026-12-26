using UnityEngine;

/// <summary>
/// Le torse respire toujours un peu : lentement au repos, vite et fort quand le souffle est bas (docs/DEPLACEMENT.md, partie 13).
/// Sous l'eau, il retient son air.
/// </summary>
[DefaultExecutionOrder(54)] // après les pieds, avant le regard : la tête reste stable
[RequireComponent(typeof(Squelette), typeof(Souffle))]
[DisallowMultipleComponent]
public class Respiration : MonoBehaviour
{
    [Tooltip("Respirations par seconde : au repos, puis à bout de souffle.")] [SerializeField] private Vector2 rythme = new Vector2(0.25f, 0.72f);
    [Tooltip("Le buste se redresse de cet angle à chaque inspiration : au repos, puis à bout de souffle.")] [SerializeField] private Vector2 buste = new Vector2(1.1f, 4.2f);
    [Tooltip("Les épaules se soulèvent de cet angle : au repos, puis à bout de souffle.")] [SerializeField] private Vector2 epaules = new Vector2(0.9f, 5.5f);
    [Tooltip("On l'entend respirer quand il reste moins de souffle que cela.")] [SerializeField] private float seuilAudible = 40f;

    /// <summary>Effort, de 0 (repos) à 1 (à bout de souffle).</summary>
    public float Effort { get; private set; }
    /// <summary>Poumons : -1 vides, 1 pleins.</summary>
    public float Poumons { get; private set; }
    /// <summary>Respirations par minute en ce moment.</summary>
    public float ParMinute { get; private set; }
    /// <summary>Volume de la respiration entendue, de 0 à 1.</summary>
    public float Audible { get; private set; }

    /// <summary>Le souffle est coupé : il ne respire plus pour l'instant (une balle au foie).</summary>
    public bool Bloquee { get; set; }
    /// <summary>Il respire au moins à cet effort (0 à 1), même reposé : poumon touché, douleur.</summary>
    public float EffortMinimum { get; set; }

    private Squelette corps;
    private Souffle souffle;
    private MoteurDeplacement moteur;
    private PostureTir posture;
    private Nage nage;
    private AudioSource source;
    private float phase, ampleur = 1f;

    private void Awake()
    {
        corps = GetComponent<Squelette>();
        souffle = GetComponent<Souffle>();
        moteur = GetComponent<MoteurDeplacement>();
        phase = Random.value;
    }

    private void Start() { posture = GetComponent<PostureTir>(); nage = GetComponent<Nage>(); }

    private void OnDisable() { if (source != null) source.Stop(); }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool vivant = corps.Valide && corps.Animator.enabled, sousLEau = nage != null && nage.TeteSousLEau;
        // L'effort monte vite et redescend lentement : on halète encore un moment après la course
        float voulu = Mathf.Max(EffortMinimum, Mathf.InverseLerp(85f, 5f, souffle.Valeur));
        Effort = Mathf.MoveTowards(Effort, voulu, dt / (voulu > Effort ? 1.5f : 5f));
        ParMinute = Mathf.Lerp(rythme.x, rythme.y, Effort) * 60f;
        if (!sousLEau && !Bloquee) phase = Mathf.Repeat(phase + ParMinute / 60f * dt, 1f);
        // Il inspire plus vite qu'il n'expire
        Poumons = phase < 0.42f ? Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, phase / 0.42f)) : Mathf.Lerp(1f, -1f, Mathf.SmoothStep(0f, 1f, (phase - 0.42f) / 0.58f));
        // Il retient presque son souffle pour viser ; à terre ou dans l'eau, un autre geste s'en charge
        ampleur = Mathf.MoveTowards(ampleur, !vivant || sousLEau ? 0f : posture != null && posture.Actuelle != Posture.AuRepos ? 0.35f : 1f, dt / 0.4f);
        Entendre(vivant && !sousLEau, dt);
        if (!vivant || ampleur <= 0f) return;
        float angle = Mathf.Lerp(buste.x, buste.y, Effort) * ampleur * Poumons * 0.5f;
        var dos = corps.Colonne;
        // Le haut du dos s'ouvre surtout ; le bas ne bouge presque pas
        for (int i = 0; i < dos.Length; i++) dos[i].rotation = Quaternion.AngleAxis(-angle * (i + 1f) * 2f / (dos.Length * (dos.Length + 1f)), transform.right) * dos[i].rotation;
        if (corps.Cou != null) corps.Cou.rotation = Quaternion.AngleAxis(angle * 0.8f, transform.right) * corps.Cou.rotation;
        float leve = Mathf.Lerp(epaules.x, epaules.y, Effort) * ampleur * (Poumons * 0.5f + 0.5f);
        for (int c = 0; c < 2; c++)
            if (corps.Epaules[c] != null)
            {
                Quaternion bras = corps.Bras[c].haut.rotation;
                corps.Epaules[c].rotation = Quaternion.AngleAxis(c == 0 ? -leve : leve, transform.forward) * corps.Epaules[c].rotation;
                corps.Bras[c].haut.rotation = bras; // l'épaule monte, le bras garde son angle
            }
    }

    private void Entendre(bool possible, float dt)
    {
        float voulu = possible && moteur.enabled ? Mathf.InverseLerp(seuilAudible, seuilAudible * 0.25f, souffle.Valeur) * 0.6f + (souffle.Valeur < seuilAudible ? 0.25f : 0f) : 0f;
        Audible = Mathf.MoveTowards(Audible, voulu, dt / 0.8f);
        var clip = SonsDuCorps.ParDefaut.essouffle;
        if (clip == null) return;
        if (source == null)
        {
            if (Audible <= 0f || corps.Tete == null) return;
            source = SonsDuJeu.Boucle(corps.Tete, corps.Tete.position, clip, 0.8f, 14f, "Respiration");
        }
        source.volume = Audible;
        source.pitch = Mathf.Lerp(0.9f, 1.12f, Effort);
        if (Audible > 0f && !source.isPlaying) source.Play();
        else if (Audible <= 0f && source.isPlaying) source.Stop();
    }
}
