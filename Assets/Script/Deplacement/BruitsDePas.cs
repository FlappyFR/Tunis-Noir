using UnityEngine;

/// <summary>
/// Le bruit des pas, au moment où chaque pied se pose (docs/DEPLACEMENT.md, partie 13). Dans la ville, le sol change le son (TypeSol).
/// Plus il va vite, plus on l'entend ; accroupi, presque plus. Un PNJ peut écouter « Entendu ».
/// </summary>
[RequireComponent(typeof(AnimationCorps), typeof(MoteurDeplacement), typeof(Squelette))]
[DisallowMultipleComponent]
public class BruitsDePas : MonoBehaviour
{
    [Tooltip("Volume accroupi, en marchant, au trot, en sprint.")] [SerializeField] private Vector4 volumes = new Vector4(0.12f, 0.45f, 0.75f, 1f);

    /// <summary>Un pas a fait du bruit : où, et jusqu'à quelle distance on l'entend.</summary>
    public event System.Action<Vector3, float> Entendu;
    public int Nombre { get; private set; }
    public float DernierVolume { get; private set; }

    private AnimationCorps corps;
    private MoteurDeplacement moteur;
    private Squelette squelette;
    private Nage nage;
    private readonly float[] dernier = new float[2];

    private void Awake()
    {
        corps = GetComponent<AnimationCorps>();
        moteur = GetComponent<MoteurDeplacement>();
        squelette = GetComponent<Squelette>();
    }

    private void Start() => nage = GetComponent<Nage>();
    private void OnEnable() { corps.PiedPose += SurPas; moteur.Reception += SurReception; }
    private void OnDisable() { corps.PiedPose -= SurPas; moteur.Reception -= SurReception; }

    private void SurPas(int pied)
    {
        if (!squelette.Valide || !moteur.enabled || (nage != null && nage.Profondeur > 0.02f) || Time.time - dernier[pied] < 0.18f) return;
        float v = moteur.VitesseSol;
        if (v < 0.25f && corps.Transition == null) return;
        dernier[pied] = Time.time;
        var son = v > 2.4f ? SonsDuCorps.ParDefaut.pasCourse : SonsDuCorps.ParDefaut.pasMarche;
        Vector3 p = squelette.Jambes[pied].bas.position;
        // Dans la neige, il craque et il laisse sa trace
        if (NuitDeNeige.Neige > 0f && EmpreintesNeige.Marcher(moteur, p, squelette.Jambes[pied].pointe.position - p)) son = SonsDeMeteo.ParDefaut.pasDansLaNeige;
        var sol = son == SonsDeMeteo.ParDefaut.pasDansLaNeige ? null : TypeSol.Sous(p); if (sol != null && sol.son.fichiers != null && sol.son.fichiers.Length > 0) son = sol.son;
        DernierVolume = moteur.EstAccroupi ? Selon(volumes, 0f) * Mathf.Lerp(0.7f, 1.6f, v / 2f) : Selon(volumes, Rang(v));
        var l = moteur.Reglages;
        float bruit = moteur.EstAccroupi ? Mathf.Lerp(l.accroupi.bruit, l.accroupiRapide.bruit, Mathf.InverseLerp(l.accroupi.vitesse, l.accroupiRapide.vitesse, v)) : Selon(new Vector4(0f, l.marche.bruit, l.trot.bruit, l.sprint.bruit), Rang(v));
        if (sol != null) DernierVolume *= sol.volume;
        SonsDuJeu.Jouer(son, p, 1.2f, bruit + 8f, DernierVolume, hauteur: sol != null ? sol.hauteur : 1f); // la caméra est à quelques mètres derrière lui
        Nombre++;
        Entendu?.Invoke(p, bruit);
    }

    // Retomber sur ses pieds : les deux à la fois
    private void SurReception(float hauteur)
    {
        if (!squelette.Valide || hauteur < 0.15f || (nage != null && nage.Profondeur > 0.02f)) return;
        DernierVolume = Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(0.2f, 3f, hauteur));
        for (int c = 0; c < 2; c++) { dernier[c] = Time.time; SonsDuJeu.Jouer(SonsDuCorps.ParDefaut.pasCourse, squelette.Jambes[c].bas.position, 1.5f, 25f, DernierVolume); }
        Nombre++;
        Entendu?.Invoke(transform.position, Mathf.Lerp(8f, 25f, DernierVolume));
    }

    // 1 = marche, 2 = trot, 3 = sprint
    private float Rang(float v) => v < moteur.Reglages.trot.vitesse
        ? Mathf.Lerp(1f, 2f, Mathf.InverseLerp(moteur.Reglages.marche.vitesse, moteur.Reglages.trot.vitesse, v))
        : Mathf.Lerp(2f, 3f, Mathf.InverseLerp(moteur.Reglages.trot.vitesse, moteur.Reglages.sprint.vitesse, v));

    private static float Selon(Vector4 l, float rang)
    {
        int i = Mathf.Clamp(Mathf.FloorToInt(rang), 0, 2);
        return Mathf.Lerp(l[i], l[i + 1], rang - i);
    }
}
