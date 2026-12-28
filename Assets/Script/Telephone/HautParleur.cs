using UnityEngine;

/// <summary>Le haut-parleur et le vibreur du téléphone. Le son vient de l'objet : de la main, ou de la poche.</summary>
[DefaultExecutionOrder(103)] // l'objet est à sa place définitive
[RequireComponent(typeof(TelephoneEnMain))]
[DisallowMultipleComponent]
public class HautParleur : MonoBehaviour
{
    private TelephoneEnMain main;
    private Squelette corps;
    private ReglagesTelephone R;
    private AudioSource sonnerie, court;
    private float finDeSonnerie, prochaineVibration;
    private int vibrations;

    /// <summary>Une sonnerie est en cours.</summary>
    public bool Sonne => sonnerie != null && sonnerie.isPlaying;
    public bool Vibre => vibrations > 0 || court != null && court.isPlaying && (court.clip == R.vibreurMain || court.clip == R.vibreurPoche);
    /// <summary>Dernier son court joué, et nombre de sons joués (essais).</summary>
    public AudioClip Dernier { get; private set; }
    public int Joues { get; private set; }

    public AudioClip ClipDeSonnerie => sonnerie != null ? sonnerie.clip : null;

    private Telephone telephone;
    private Transform Objet => (telephone != null || TryGetComponent(out telephone)) ? telephone.Objet : main.Visible ? main.Objet.transform : null;

    private static float Volume => Mathf.Clamp01(EtatTelephone.Actuel.reglages.volume * 0.1f);

    private void Awake()
    {
        R = ReglagesTelephone.ParDefaut;
        main = GetComponent<TelephoneEnMain>();
        corps = GetComponent<Squelette>();
        sonnerie = SonsDuJeu.Boucle(transform, Vector3.up, null, 0.7f, 14f, "Sonnerie du téléphone");
        court = SonsDuJeu.Boucle(transform, Vector3.up, null, 0.6f, 10f, "Haut-parleur du téléphone");
        court.loop = false;
    }

    /// <summary>Un son court. force : indépendante du volume choisi si tresBas (vibreur, tonalités à l'oreille).</summary>
    public void Jouer(AudioClip son, float force = 1f, bool selonLeVolume = true)
    {
        if (son == null) return;
        court.Stop();
        (court.clip, court.loop, court.volume, court.pitch) = (son, false, force * (selonLeVolume ? Volume : 1f), 1f);
        court.Play();
        Dernier = son;
        Joues++;
    }

    /// <summary>Une tonalité d'appel, en boucle, tout près de l'oreille.</summary>
    public void Boucler(AudioClip son, float force)
    {
        if (court.isPlaying && court.clip == son && court.loop) return;
        Jouer(son, force, false);
        court.loop = true;
    }

    /// <summary>Fait sonner. numero : une des sonneries fournies, ou -1 pour celle des réglages.</summary>
    public void Sonner(int numero, float duree)
    {
        if (R.sonneries == null || R.sonneries.Length == 0) return;
        if (numero < 0 || numero >= R.sonneries.Length) numero = Mathf.Clamp(EtatTelephone.Actuel.reglages.sonnerie, 0, R.sonneries.Length - 1);
        sonnerie.clip = R.sonneries[numero].son;
        sonnerie.volume = Volume;
        sonnerie.Play();
        finDeSonnerie = Time.time + duree;
        prochainBruit = 0f;
    }
    private float prochainBruit;

    /// <summary>La sonnerie s'entend autour de lui : où, jusqu'où, et le téléphone de qui. Peut trahir quelqu'un de caché.</summary>
    public static event System.Action<Vector3, float, GameObject> Entendu;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Entendu = null;

    /// <summary>Les gens proches entendent le téléphone et tournent la tête. portee : 0 = celle de la sonnerie.</summary>
    public void SeFaireEntendre(float portee = 0f)
    {
        if (Volume <= 0f) return;
        if (portee <= 0f) portee = R.sonnerieEntendueA;
        portee *= SensMeteo.Ouie;
        Vector3 ici = transform.position + Vector3.up;
        Entendu?.Invoke(ici, portee, gameObject);
        foreach (var c in CorpsPNJ.Tous)
            if (c != null && c.gameObject != gameObject && c.Debout && c.Valide && (c.transform.position - transform.position).sqrMagnitude < portee * portee) c.Regard.Attirer(4, ici + Vector3.up * 0.3f, 1.4f);
    }

    /// <summary>Vibre plusieurs fois, dans la poche ou dans la main.</summary>
    public void Vibrer(int fois) { vibrations = Mathf.Max(vibrations, fois); prochaineVibration = Mathf.Max(prochaineVibration, Time.time); }

    public void Arreter()
    {
        sonnerie.Stop();
        court.loop = false;
        if (court.isPlaying) court.Stop();
        vibrations = 0;
    }

    private void Update()
    {
        if (sonnerie.isPlaying)
        {
            sonnerie.volume = Volume;
            if (Time.time > finDeSonnerie) sonnerie.Stop();
            else if (Time.time > prochainBruit) { prochainBruit = Time.time + 1f; SeFaireEntendre(); }
        }
        if (vibrations <= 0 || Time.time < prochaineVibration) return;
        vibrations--;
        bool enMain = Objet != null;
        var son = enMain ? R.vibreurMain : R.vibreurPoche;
        Jouer(son, enMain ? 0.5f : 0.35f, false);
        prochaineVibration = Time.time + (son != null ? son.length : 0.5f) + 0.25f;
    }

    private void LateUpdate()
    {
        if (!sonnerie.isPlaying && !court.isPlaying) return;
        Vector3 ici = Objet != null ? Objet.position : corps.Valide ? corps.Bassin.position - transform.right * 0.15f : transform.position + Vector3.up;
        sonnerie.transform.position = court.transform.position = ici;
    }

    private void OnDisable() => Arreter();
}
