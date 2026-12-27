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
        Ajouter("Casque et gilet", () => Qui == null || !Qui.TryGetComponent<Protection>(out var p) ? "aucun" : $"{p.Casque}{(p.Casque == TypeDeCasque.Aucun ? "" : $" ({p.UsureDuCasque * 100f:0} % usé)")}, {p.Gilet}{(p.Gilet == TypeDeGilet.Aucun ? "" : $" ({p.Solidite:0} points)")}");
        Ajouter("La rue", () => { string q = Quartier.De(Qui != null ? Qui.transform.position : Vector3.zero); var v = LaRue.Reputation(q); return $"{q} : respect {v.x:0}, peur {v.y:0}, signature {SignatureTireur.Active(q)}{(LaRue.Journal.Count == 0 ? "" : ", « " + LaRue.Journal[^1].recit + " »")}"; });
        Ajouter("Saignement", () => Qui == null ? "-" : $"{Qui.Saignement:0.0} point(s) par seconde");
        Ajouter("Issue", () => Qui == null ? "-" : Qui.Sante.Issue + (Qui.TryGetComponent<EtatBlesse>(out var e) ? e.Secouru ? ", soigné" : e.DejaReleve ? ", déjà relevé" : "" : ""));
        Ajouter("État", Etat);
        Ajouter("Il fait", () => Qui != null && Qui.TryGetComponent<CombattantPNJ>(out var c) ? c.Choix.ToString() + (Qui.TryGetComponent<ArmePNJ>(out var a) ? a.EstSortie ? $", arme en main ({a.EnMain.Etat.balles})" : a.Perdue != null ? ", arme au sol" : "" : "") : "-");
        Ajouter("Secousse et délai", () => R == null ? "-" : $"{R.Derniere.secousse:0.0} ({R.Derniere.reaction}), {R.Derniere.delai:0.00} s" + (R.Actuelle != ReactionBalle.Etape.Rien ? $", {R.Actuelle} encore {R.Reste:0.0} s" : ""));
        Ajouter("Adrénaline et douleur", () => Qui != null && Qui.TryGetComponent<Adrenaline>(out var a) ? $"{a.Valeur:0} et {a.Douleur:0}" : "-");
        Ajouter("Chute", Chute);
        Ajouter("Appui", () => Qui != null && Qui.TryGetComponent<AppuiDecor>(out var a) && a.Main >= 0 ? $"{a.Quoi}, main {(a.Main == 0 ? "gauche" : "droite")}" + (a.Tient ? ", tient" : "") : "aucun");
        Ajouter("Suite", () => Qui != null && Qui.TryGetComponent<SuiteBlesse>(out var s) ? s.Actuelle.ToString() + (Qui.TryGetComponent<VoixBlesse>(out var v) && v.Nombre > 0 ? $", voix : {v.Dernier}" : "") : "-");
        Ajouter("Détail", () => R == null ? "-" : $"{R.Niveau}, {DetailReaction.Nombre} réaction(s) complète(s) sur {DetailReaction.Maximum}");
        AjouterInterrupteur("Montrer le sang", () => Sang.Visible, v => Sang.Visible = v);
        AjouterInterrupteur("Dessiner zones, balles, pas et appuis", () => DessinBlessures.Actif, v => DessinBlessures.Actif = v);
        AjouterBouton("Faire venir un passant", () => FaireVenir(false));
        AjouterBouton("Faire venir un adversaire armé", () => FaireVenir(true));
        AjouterBouton("Rejouer la même balle", () => RejouerBalle.MemePersonne());
        AjouterBouton("Personne suivante", () => RejouerBalle.PersonneSuivante());
        AjouterBouton("Remettre à neuf", () => { if (Qui == null) return; if (Qui.TryGetComponent<EtatBlesse>(out var e)) e.RemettreANeuf(); else Qui.RemettreANeuf(); });
    }

    // Pour essayer : quelqu'un devant le joueur. L'adversaire vient de plus loin, et tire
    private static async void FaireVenir(bool ennemi)
    {
        var joueur = Telephone.DuJoueur;
        var modele = ReglagesTelephone.ParDefaut.passant;
        if (joueur == null || modele == null) return;
        Vector3 devant = Vector3.ProjectOnPlane(RepereDeLieu.Oeil != null ? RepereDeLieu.Oeil.transform.forward : joueur.transform.forward, Vector3.up).normalized;
        Vector3 place = joueur.transform.position + devant * (ennemi ? 14f : 5f);
        if (Physics.Raycast(place + Vector3.up * 2f, Vector3.down, out var sol, 6f, ~0, QueryTriggerInteraction.Ignore)) place = sol.point;
        var g = Instantiate(modele, place, Quaternion.LookRotation(-devant));
        g.name = ennemi ? "Adversaire" : "Passant";
        var ia = g.GetComponent<PedestrianAI>();
        for (int i = 0; i < 60 && ia != null && ia.Corps == null; i++) await Awaitable.NextFrameAsync();
        if (!ennemi || ia == null || ia.Corps == null || !ia.Corps.Valide) return;
        ia.enabled = false;
        var arme = g.AddComponent<ArmePNJ>();
        EtatBlesse.Equiper(g);
        var c = g.AddComponent<CombattantPNJ>();
        foreach (var a in Marchand.Articles) if (a.arme != null) { arme.Donner(a.arme); break; }
        c.Attaquer(joueur.transform);
    }

    private static ReactionBalle R => Qui != null && Qui.TryGetComponent<ReactionBalle>(out var r) ? r : null;

    private string Chute()
    {
        if (R == null || R.Derniere.reaction != Reaction.Tombe && R.Notes.Count == 0) return "aucune";
        t.Clear();
        t.Append(R.DerniereChute);
        for (int i = 0; i < R.Notes.Count; i++) t.Append(i == 0 ? " (" : ", ").Append(R.Notes[i].chute).Append(' ').Append(R.Notes[i].note.ToString("0.0"));
        return t.Append(R.Notes.Count > 0 ? ")" : "").ToString();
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

    private static string Resultat(in ResultatImpact r) => r.mort ? "mort immédiate" : r.ko ? "KO" : r.arreteeParLeCasque ? "arrêtée par le casque" : r.retenueParLeGilet ? $"retenue par le gilet, {r.degats:0.0} points" : r.assomme > 0f ? $"assommé {r.assomme:0} s"
        : r.sonne > 0f ? $"sonné {r.sonne:0.0} s" : r.saignement > 0f ? $"saigne de {r.saignement:0.0} par seconde" + (r.dureeSaignement > 0f ? $" pendant {r.dureeSaignement:0} s" : "") : "blessé";

    private string Plaies()
    {
        if (Qui == null || Qui.Plaies.Count == 0) return "aucune";
        t.Clear();
        foreach (var p in Qui.Plaies) t.Append(t.Length > 0 ? ", " : "").Append(p.zone).Append(p.cote == 0 ? " G" : p.cote == 1 ? " D" : "").Append(p.Saigne ? $" ({p.saignement:0.0}/s)" : "");
        return t.ToString();
    }
}
