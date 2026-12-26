using UnityEngine;

/// <summary>
/// La voix d'un blessé (docs/REACTIONS_AUX_BALLES.md, partie 6) : souffle coupé à l'impact, rien pendant le flottement, un « ah » quand il comprend,
/// puis selon la suite. Un cri sur trois au maximum est fort, toutes personnes confondues. Souvent, le silence suffit.
/// </summary>
[RequireComponent(typeof(ReactionImpact), typeof(EtatBlesse), typeof(ReactionBalle))]
[DisallowMultipleComponent]
public class VoixBlesse : MonoBehaviour
{
    public enum Son { Rien, Souffle, Ah, Fort, Juron, Gemit, Serre }

    /// <summary>Le dernier son sorti de sa bouche, quand, et combien depuis le début.</summary>
    public Son Dernier { get; private set; }
    public float DernierA { get; private set; } = -99f;
    public int Nombre { get; private set; }
    /// <summary>Cris de tout le monde, et cris forts (essais).</summary>
    public static int Cris { get; private set; }
    public static int CrisForts { get; private set; }
    private static int depuisUnFort;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Oublier() { Cris = CrisForts = depuisUnFort = 0; }

    private ReactionImpact bouche;
    private EtatBlesse etat;
    private ReactionBalle reaction;
    private SuiteBlesse suite;
    private FichePNJ fiche;
    private AudioSource source;
    private AudioClip fichier;
    private float prochain = -1f;
    private int fois;
    private Suite laquelle;

    private void Awake()
    {
        bouche = GetComponent<ReactionImpact>();
        etat = GetComponent<EtatBlesse>();
        reaction = GetComponent<ReactionBalle>();
        fiche = FichePNJ.De(gameObject);
    }

    private void OnEnable() { if (TryGetComponent(out suite)) suite.Commence += Apres; }
    private void OnDisable() { if (suite != null) suite.Commence -= Apres; prochain = -1f; }

    /// <summary>La balle vient d'entrer : il perd son souffle, et ce qu'il disait s'arrête.</summary>
    public void Impact() { prochain = -1f; Couper(); Dire(Son.Souffle, 0.7f); }

    /// <summary>Il comprend. Un « ah » de surprise plus que de douleur.</summary>
    public void Comprendre() => Dire(Son.Ah);

    /// <summary>Il se tait, au milieu d'un cri s'il le faut (KO, mort).</summary>
    public void Couper()
    {
        if (source != null && source.isPlaying && source.clip == fichier) source.Stop();
        source = null;
    }

    private void Apres(Suite s)
    {
        (laquelle, fois) = (s, 0);
        prochain = s switch
        {
            Suite.Panique => 0.15f, Suite.Rage => 0.1f, Suite.SAccroche => 0.35f,
            Suite.SeProtege => 1f, Suite.SerreLesDents => 1.2f,
            _ => -1f, // il se fige : rien. C'est ce qui fait le plus mal
        };
        if (prochain >= 0f) prochain += Time.time + 0.25f * fiche.Hasard(42);
    }

    // KO ou en agonie, il gémit, de moins en moins fort, puis plus rien. Soigné, il se calme
    private float prochainRale = -1f, horsDepuis;
    private void Raler()
    {
        if (!etat.HorsDeCombat || !etat.Conscient || etat.Secouru) { prochainRale = -1f; return; }
        if (prochainRale < 0f) { horsDepuis = Time.time; prochainRale = Time.time + Mathf.Lerp(1.6f, 3f, fiche.Hasard(43)); return; }
        if (Time.time < prochainRale) return;
        float t = Time.time - horsDepuis;
        prochainRale = Time.time + Mathf.Lerp(3.2f, 8f, t / 40f) * Random.Range(0.8f, 1.3f);
        if (t < 60f) Dire(Son.Gemit, Mathf.Lerp(1f, 0.35f, t / 40f));
    }

    private void Update()
    {
        Raler();
        if (prochain < 0f || Time.time < prochain) return;
        if (!etat.Conscient || etat.HorsDeCombat || suite == null || suite.Actuelle != laquelle) { prochain = -1f; return; }
        float h = fiche.Hasard(42), pause;
        switch (laquelle)
        {
            case Suite.Panique: Dire(fois % 2 == 0 ? Son.Fort : Son.Ah); pause = fois < 3 ? Mathf.Lerp(1.8f, 3.2f, h) : -1f; break;
            case Suite.Rage: Dire(fois == 0 ? Son.Fort : Son.Juron); pause = fois < 1 ? Mathf.Lerp(1.6f, 2.4f, h) : -1f; break;
            case Suite.SAccroche: Dire(Son.Juron, 0.9f); pause = fois < 2 ? Mathf.Lerp(2.4f, 4f, h) : -1f; break;
            case Suite.SeProtege: Dire(fois % 3 == 1 ? Son.Gemit : Son.Serre, 0.8f); pause = Mathf.Lerp(1.8f, 2.8f, h); break;
            default: Dire(Son.Serre, 0.7f); pause = Mathf.Lerp(2f, 3f, h); break; // il serre les dents : seulement sa respiration
        }
        fois++;
        prochain = pause < 0f ? -1f : Time.time + pause;
    }

    /// <summary>Un son de sa bouche. Un cri fort de trop devient un simple « ah ».</summary>
    public void Dire(Son quoi, float volume = 1f)
    {
        if (quoi == Son.Rien || quoi != Son.Souffle && reaction.Actuelle == ReactionBalle.Etape.Flottement) return;
        if (quoi == Son.Fort && depuisUnFort < 2) quoi = Son.Ah;
        if (quoi is Son.Ah or Son.Fort or Son.Juron)
        {
            Cris++;
            if (quoi == Son.Fort) { CrisForts++; depuisUnFort = 0; } else depuisUnFort++;
        }
        var s = SonsDuCorps.ParDefaut;
        Couper();
        var avant = SonsDuJeu.NombreJoues;
        switch (quoi)
        {
            case Son.Souffle: bouche.Crier(s.criBref, volume); break;
            case Son.Ah: bouche.Crier(s.criAh, volume); break;
            case Son.Fort: bouche.Crier(s.criFort, volume); break;
            case Son.Gemit: bouche.Crier(s.gemissement, volume); break;
            // Pas encore de vraies paroles : un grognement bref à la place
            case Son.Juron: if (s.juron.fichiers.Length > 0) bouche.Crier(s.juron, volume); else bouche.Crier(s.criBref, volume); break;
            case Son.Serre: if (s.souffleSerre.fichiers.Length > 0) bouche.Crier(s.souffleSerre, volume); else bouche.Crier(s.inspiration, volume * 0.35f); break;
        }
        if (SonsDuJeu.NombreJoues != avant) (source, fichier) = (SonsDuJeu.Derniere, SonsDuJeu.Derniere.clip);
        (Dernier, DernierA) = (quoi, Time.time);
        Nombre++;
    }

    public void RemettreANeuf() { prochain = -1f; Couper(); (Dernier, DernierA, Nombre) = (Son.Rien, -99f, 0); }
}
