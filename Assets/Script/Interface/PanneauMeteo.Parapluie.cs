public partial class PanneauMeteo
{
    partial void LeParapluie()
    {
        Ajouter("Parapluie", () => { var j = ParapluieDuJoueur.DuJoueur; if (j == null) return "–"; var p = j.P; return !p.Possede ? (j.Oublie ? "oublié quelque part" : $"aucun ; {ParapluiePNJ.Nombre} chez les passants") : $"{p.Actuelle}, main {(p.Main == 1 ? "droite" : "gauche")}, penché {p.Angle:0}°, retourné {p.Retournements} fois{(p.Tordu ? ", tordu" : "")}{(ParapluieDuJoueur.Avec != null ? $", avec {ParapluieDuJoueur.Avec.Nom}" : "")}"; });
        AjouterBouton("Donner un parapluie", () => { if (ParapluieDuJoueur.DuJoueur != null) ParapluieDuJoueur.DuJoueur.Recevoir(); });
        AjouterBouton("Tordre le parapluie", () => { if (ParapluieDuJoueur.DuJoueur != null) ParapluieDuJoueur.DuJoueur.P.Tordre(); });
    }
}
