using System.Text;
using UnityEngine;

/// <summary>
/// À quoi ressemble le joueur en ce moment : visage caché, tenue, coupe de cheveux. Les habitants s'en servent pour le reconnaître.
/// Le jeu n'a pas encore de cagoule ni de coiffeur : ils n'auront qu'à changer ces valeurs.
/// </summary>
public static class ApparenceDuJoueur
{
    /// <summary>Cagoule, casque intégral : personne ne le reconnaît.</summary>
    public static bool VisageCache { get; set; }
    /// <summary>À changer quand il passe chez le coiffeur.</summary>
    public static string Coupe { get; set; } = "";
    /// <summary>Vide : d'après le modèle affiché.</summary>
    public static string TenueImposee { get; set; } = "";

    private static ThirdPersonController joueur;
    private static string tenue = "";
    private static float prochaine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Oublier() => (VisageCache, Coupe, TenueImposee, joueur, tenue, prochaine) = (false, "", "", null, "", 0f);

    public static string Tenue
    {
        get
        {
            if (TenueImposee != "") return TenueImposee;
            if (Time.time < prochaine && joueur != null) return tenue;
            prochaine = Time.time + 2f;
            joueur = ThirdPersonControllerCache.Get();
            if (joueur == null || joueur.Animator == null) return tenue;
            var s = new StringBuilder(joueur.Animator.name);
            foreach (var r in joueur.Animator.GetComponentsInChildren<SkinnedMeshRenderer>()) s.Append('/').Append(r.sharedMaterial != null ? r.sharedMaterial.name : "");
            return tenue = s.ToString();
        }
    }
}
