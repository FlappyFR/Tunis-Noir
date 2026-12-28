using UnityEngine;
using UnityEngine.UI;

/// <summary>Ce que quelqu'un dit, écrit en bas de l'écran, avec son nom. Une phrase remplace la précédente.</summary>
[DisallowMultipleComponent]
public class SousTitres : MonoBehaviour
{
    private static SousTitres instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => (instance, Actuel, qui_) = (null, "", null);

    /// <summary>La phrase affichée, ou vide.</summary>
    public static string Actuel { get; private set; } = "";

    /// <summary>Cette personne est en train de parler.</summary>
    public static bool Parle(Transform qui) => qui_ != null && Actuel != "" && (qui_ == qui || qui_.IsChildOf(qui));
    private static Transform qui_;

    private Text texte;
    private CanvasGroup groupe;
    private float fin;

    /// <summary>
    /// qui : le nom affiché (vide = aucun). duree : 0 = le temps de lire. source : celui qui parle ; trop loin du joueur, on ne l'entend pas.
    /// </summary>
    public static void Dire(string qui, string phrase, float duree = 0f, Transform source = null, float portee = 12f)
    {
        if (string.IsNullOrEmpty(phrase)) return;
        if (source != null && Telephone.DuJoueur != null && (source.position - Telephone.DuJoueur.transform.position).sqrMagnitude > portee * portee) return;
        if (instance == null) Creer();
        if (duree <= 0f) duree = Duree(phrase);
        instance.texte.text = string.IsNullOrEmpty(qui) ? phrase : $"<color=#F2C66D>{qui} :</color> {phrase}";
        instance.fin = Time.time + duree;
        Actuel = phrase; qui_ = source;
    }

    /// <summary>Le temps de lire cette phrase, en secondes.</summary>
    public static float Duree(string phrase) => Mathf.Clamp(1.2f + phrase.Length * 0.055f, 1.8f, 7f);

    public static void Effacer() { if (instance != null) instance.fin = 0f; Actuel = ""; }

    private static void Creer()
    {
        var cadre = InterfaceJeu.Cadre("Sous-titres", InterfaceJeu.Racine, new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(1060f, 110f));
        instance = cadre.gameObject.AddComponent<SousTitres>();
        instance.groupe = cadre.gameObject.AddComponent<CanvasGroup>();
        instance.groupe.alpha = 0f;
        var t = instance.texte = InterfaceJeu.Texte("Phrase", cadre, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1060f, 110f), 32, TextAnchor.LowerCenter, Color.white);
        t.font = ReglagesTelephone.ParDefaut.Police(2);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.supportRichText = true;
        var o = t.gameObject.AddComponent<Outline>();
        (o.effectColor, o.effectDistance) = (new Color(0f, 0f, 0f, 0.75f), new Vector2(1.6f, 1.6f));
    }

    private void Update()
    {
        bool voir = Time.time < fin;
        groupe.alpha = Mathf.MoveTowards(groupe.alpha, voir ? 1f : 0f, Time.unscaledDeltaTime / 0.15f);
        if (!voir) Actuel = "";
    }
}
