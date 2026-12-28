using System.Linq;

public partial class PanneauMeteo
{
    partial void LesSuites()
    {
        Ajouter("Suites", () => { var d = ConsequencesMeteo.D; return d.suites.Count == 0 ? $"aucune{(d.enCours != 0 ? $" ; en cours : {d.enCours}" : "")}" : string.Join(", ", d.suites.Select(s => $"{s.quoi}{(s.quartier != "" ? " à " + s.quartier : "")} ({(s.debut > HeureJeu.Total ? $"dans {s.debut - HeureJeu.Total:0} h" : $"encore {s.fin - HeureJeu.Total:0} h")})")); });
        Ajouter("Boutiques fermées", () => string.Join(", ", ConsequencesMeteo.D.fermetures.Select(f => f.boutique)) is { Length: > 0 } s ? s : "aucune");
        Ajouter("Souvenirs", () => string.Join(" ; ", ConsequencesMeteo.Souvenirs.Select(s => s.nom)) is { Length: > 0 } s ? s : "aucun");
        Ajouter("La mer", () => $"houle {ConsequencesMeteo.Houle:0.00}{(ConsequencesMeteo.PecheursAQuai ? ", personne ne sort en mer" : ConsequencesMeteo.BaigneursDehors ? ", pas de baignade" : "")}");
        Ajouter("Services", () => { var e = Meteo.Etat; return $"réseau - {ConsequencesMeteo.BarresEnMoins}, taxi × {ConsequencesMeteo.AttenteTaxi(e):0.0}, livraison × {ConsequencesMeteo.DelaiLivraison(e):0.0}, monde dehors × {ConsequencesMeteo.MondeDehors:0.0}"; });
        AjouterBouton("Une crue de 60 cm, puis la suite", () => { ConsequencesMeteo.D.crues.Add(new ConsequencesMeteo.Crue { quartier = Quartier_, pic = 60f }); Inondation.De(Quartier_).eau = 0f; });
        AjouterBouton("Oublier toutes les suites", ConsequencesMeteo.Oublier);
        AjouterBouton("Travaux : drainage + 20", () => ConsequencesMeteo.ChangerDrainage(Quartier_, 20f, "panneau F9"));
    }
}
