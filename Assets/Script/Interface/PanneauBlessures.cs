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
        Ajouter("État", Etat);
        Ajouter("Il fait", () => Qui != null && Qui.TryGetComponent<CombattantPNJ>(out var c) ? c.Choix.ToString() + (Qui.TryGetComponent<ArmePNJ>(out var a) ? a.EstSortie ? $", arme en main ({a.EnMain.Etat.balles})" : a.Perdue != null ? ", arme au sol" : "" : "") : "-");
        AjouterInterrupteur("Montrer le sang", () => Sang.Visible, v => Sang.Visible = v);
        AjouterInterrupteur("Dessiner zones, organes et balles", () => DessinBlessures.Actif, v => DessinBlessures.Actif = v);
        AjouterBouton("Remettre à neuf", () => { if (Qui == null) return; if (Qui.TryGetComponent<EtatBlesse>(out var e)) e.RemettreANeuf(); else Qui.RemettreANeuf(); });
    }

    private static string Etat()
    {
        if (Qui == null || !Qui.TryGetComponent<EtatBlesse>(out var e)) return "-";
        string s = e.Actuel.ToString();
        if (e.Sonne) s += ", sonné";
        if (e.Assomme) s += ", assommé";
        if (e.Actuel == EtatDuCorps.Agonie) s += $", {e.ResteDAgonie:0} s avant la mort";
        if (e.Rampe) s += ", rampe";
        else if (!float.IsInfinity(e.Corps.VitesseMaximum)) s += $", {e.Corps.VitesseMaximum:0.0} m/s au maximum";
        return s;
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
