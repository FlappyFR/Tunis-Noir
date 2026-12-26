using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Tient docs/ANIMATIONS.md à jour et empêche de sortir une version publique du jeu tant qu'il reste une animation ou un modèle provisoire.
/// Une « Development Build » reste possible : la liste est seulement affichée.
/// </summary>
public class RegistreProvisoire : IPreprocessBuildWithReport
{
    public const string Fichier = "docs/ANIMATIONS.md";
    private const string Debut = "<!-- LISTE AUTOMATIQUE : ne pas modifier entre ces deux lignes -->", Fin = "<!-- FIN DE LA LISTE AUTOMATIQUE -->";

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        var l = Provisoires();
        if (l.Count == 0) return;
        string texte = $"{l.Count} éléments provisoires à remplacer avant la sortie :\n- " + string.Join("\n- ", l);
        if (Autorise(report.summary.options, l.Count)) { Debug.LogWarning(texte); return; }
        Debug.LogError(texte);
        throw new BuildFailedException("Version publique refusée : il reste des animations ou des modèles provisoires (liste dans la Console et dans docs/ANIMATIONS.md). " +
                                       "Pour une version de test, coche « Development Build ».");
    }

    public static bool Autorise(BuildOptions options, int provisoires) => provisoires == 0 || (options & BuildOptions.Development) != 0;

    public static List<string> Provisoires()
    {
        var l = new List<string>();
        foreach (var e in FabriqueAnimations.Catalogue().entrees)
            if (e.actuel.clip != null && e.actuel.provisoire) l.Add($"Animation « {e.geste} » : {e.actuel.clip.name}");
        foreach (var (nom, a) in Modeles()) if (a == null || a.provisoire) l.Add($"Modèle « {nom} »");
        return l;
    }

    // Modèles réellement utilisés par le joueur
    private static IEnumerable<(string, ApparencePersonnage)> Modeles()
    {
        var joueur = AssetDatabase.LoadAssetAtPath<GameObject>(OutilApparence.CheminJoueur);
        if (joueur == null) yield break;
        foreach (var a in joueur.GetComponentsInChildren<Animator>()) yield return (a.name, a.GetComponent<ApparencePersonnage>());
    }

    [MenuItem("Tunis Noir/Animations/Mettre à jour docs ANIMATIONS.md")]
    public static string Ecrire()
    {
        var s = new StringBuilder(Debut + "\n\n");
        var c = FabriqueAnimations.Catalogue();
        int remplis = c.entrees.Count(e => e.actuel.clip != null);
        s.AppendLine($"{remplis} gestes ont une animation.\n");
        s.AppendLine("| Geste | Animation | Origine | Durée | Vitesse d'origine | Statut | Autre possibilité |");
        s.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        foreach (var e in c.entrees.OrderBy(e => (int)e.geste))
        {
            if (e.actuel.clip == null) continue;
            var m = e.actuel;
            string origine = string.IsNullOrEmpty(m.lien) ? m.source : $"[{m.source}]({m.lien})";
            string autre = e.autre.clip == null ? "" : string.IsNullOrEmpty(e.autre.lien) ? e.autre.source : $"[{e.autre.source}]({e.autre.lien})";
            s.AppendLine($"| {e.geste} | {m.clip.name} | {origine} | {m.mesures.duree:0.00} s | {(m.mesures.vitesse > 0.05f ? m.mesures.vitesse.ToString("0.00") + " m/s" : "")} | {(m.provisoire ? "provisoire" : "définitive")} | {autre} |");
        }
        s.Append("\n" + Fin);
        string texte = File.Exists(Fichier) ? File.ReadAllText(Fichier) : Debut + Fin;
        int a = texte.IndexOf(Debut), b = texte.IndexOf(Fin);
        if (a < 0 || b < 0) return "marques introuvables dans " + Fichier;
        File.WriteAllText(Fichier, (texte.Substring(0, a) + s + texte.Substring(b + Fin.Length)).Replace("\r\n", "\n"));
        return remplis + " gestes écrits";
    }
}
