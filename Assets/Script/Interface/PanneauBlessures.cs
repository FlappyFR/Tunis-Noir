using System.Text;
using UnityEngine;

/// <summary>
/// Panneau de test des blessures (touche F4) : dernière zone touchée, dégâts à l'impact, résultat, plaies, saignement et état.
/// Un deuxième appui libère la souris et montre les options, dont le dessin des zones, des organes et des 5 dernières balles.
/// </summary>
[DisallowMultipleComponent]
public class PanneauBlessures : PanneauBase
{
    protected override string Touche => "f4";
    private readonly StringBuilder t = new StringBuilder();

    protected override void Awake()
    {
        base.Awake();
        Ajouter("Dernière personne", () => Qui == null ? "aucune" : $"{Qui.name}, {Qui.Sante.PointsDeVie:0.0} / {Qui.Sante.Maximum:0} points" + (Qui.Surpris ? ", surprise" : ""));
        Ajouter("Zone", () => Qui == null ? "-" : Zone(Qui.DernierImpact.touche));
        Ajouter("Dégâts", () => Qui == null ? "-" : $"{Qui.DernierImpact.degatsImpact:0.00} à l'impact, {Qui.Dernier.degats:0.00} retirés, à {Qui.DernierImpact.distance:0.0} m");
        Ajouter("Résultat", () => Qui == null ? "-" : Resultat(Qui.Dernier));
        Ajouter("Plaies", Plaies);
        Ajouter("Issue", () => Qui == null ? "-" : Qui.Sante.Issue.ToString());
        AjouterInterrupteur("Dessiner zones, organes et balles", () => DessinBlessures.Actif, v => DessinBlessures.Actif = v);
        AjouterBouton("Remettre à neuf", () => { if (Qui != null) Qui.RemettreANeuf(); });
    }

    private static Blessures Qui => Blessures.DerniereVictime;

    private static string Zone(in ZonesDuCorps.Touche z) => z.arme ? "l'arme qu'il tient" : z.zone + (z.cote == 0 ? " gauche" : z.cote == 1 ? " droite" : "") + (z.peau != z.zone ? $" (entrée : {z.peau})" : "") + (z.derriere != ZoneDuCorps.Aucune ? $", derrière : {z.derriere}" : "");

    private static string Resultat(in ResultatImpact r) => r.mort ? "mort immédiate" : r.ko ? "KO" : r.arreteeParLeCasque ? "arrêtée par le casque" : r.assomme > 0f ? $"assommé {r.assomme:0} s"
        : r.sonne > 0f ? $"sonné {r.sonne:0.0} s" : r.saignement > 0f ? $"saigne de {r.saignement:0.0} par seconde" + (r.dureeSaignement > 0f ? $" pendant {r.dureeSaignement:0} s" : "") : "blessé";

    private string Plaies()
    {
        if (Qui == null || Qui.Plaies.Count == 0) return "aucune";
        t.Clear();
        foreach (var p in Qui.Plaies) t.Append(t.Length > 0 ? ", " : "").Append(p.zone).Append(p.cote == 0 ? " G" : p.cote == 1 ? " D" : "").Append(p.Saigne ? $" ({p.saignement:0.0}/s)" : "");
        return t.ToString();
    }
}
