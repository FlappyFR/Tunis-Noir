using UnityEngine;

/// <summary>
/// Raccorde les petits moments (docs/LUMIERE.md, partie 10). La coupure de canicule, l'orage et les ombres de nuages existent déjà dans la météo ; ici, le bleu de la télé partagé et ce qui suit une coupure.
/// </summary>
[AddComponentMenu("")] // créé tout seul
public class EvenementsLumiere : MonoBehaviour
{
    public static bool TeleEnsemble { get; set; } = true;
    /// <summary>Tout un quartier vient de s'éteindre (soupir) ou de se rallumer (applaudissements), à portée d'oreille. Les sons restent à trouver.</summary>
    public static event System.Action<string, bool> Reaction;
    private static readonly int TeleId = Shader.PropertyToID("_TeleMatch");
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { TeleEnsemble = true; Reaction = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => DontDestroyOnLoad(new GameObject("Moments de lumière").AddComponent<EvenementsLumiere>().gameObject);
    private void OnEnable() => ReseauElectrique.Change += Coupure;
    private void OnDisable() => ReseauElectrique.Change -= Coupure;
    private void Update() => Shader.SetGlobalFloat(TeleId, NuitDeVille.Match && TeleEnsemble ? LampeVille.Tele(0) : -1f);

    private void Coupure(string quartier, bool coupe)
    {
        var j = JoueurDansLaRue.Lire(); if (!j.existe || Quartier.De(j.tete) != quartier) return;
        Reaction?.Invoke(quartier, coupe);
        PedestrianAI pres = null; float mieux = 12f * 12f; foreach (var p in PedestrianAI.All) if (p != null && p.Corps != null && p.Corps.Debout) { float d = (p.transform.position - j.tete).sqrMagnitude; if (d < mieux) (mieux, pres) = (d, p); }
        if (pres != null) SousTitres.Dire("", coupe ? "Encore une coupure…" : "Ah ! C'est revenu !", 0f, pres.transform);
    }
}
