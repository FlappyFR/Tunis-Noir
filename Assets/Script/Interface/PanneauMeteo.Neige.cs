public partial class PanneauMeteo
{
    partial void Neige()
    {
        Ajouter("La nuit de la neige", () => NuitDeNeige.EnCours ? $"depuis {NuitDeNeige.Depuis:0.0} h, {NuitDeNeige.Neige * NuitDeNeige.Epaisseur:0.0} cm, trêve : {(NuitDeNeige.Treve ? "oui" : "rompue")}, {EmpreintesNeige.Nombre} pas, {JeuxDeNeige.Lancees} boules" : NuitDeNeige.DejaTombee ? $"déjà tombée, une fois pour toutes{(NuitDeNeige.Neige > 0f ? $" ; elle fond ({NuitDeNeige.Neige * NuitDeNeige.Epaisseur:0.0} cm)" : "")}" : NuitDeNeige.CeSoir ? "ce soir, et personne ne le sait" : "pas encore");
        Ajouter("Route", () => $"adhérence {NuitDeNeige.Adherence:0.00}");
        AjouterBouton("Lancer la neige (en hiver, ce soir)", () => NuitDeNeige.LancerNeige("panneau F9"));
        AjouterBouton("Il neige maintenant", NuitDeNeige.Forcer);
        AjouterBouton("Oublier la neige", NuitDeNeige.Oublier);
    }
}
