using UnityEngine;

// La suite du panneau F8 : la ville, puis chaque partie de docs/LA_RUE_REAGIT.md.
public partial class PanneauRue
{
    partial void Suite()
    {
        Ajouter("Ville", () => { var v = VitreEtVille.DuJoueur; return v == null ? "—" : $"présence {v.Presence:0.00}, jusqu'à {v.Frequence:0} Hz, {v.Actives} sources"; });
        Ajouter("Sources", () =>
        {
            s.Clear();
            foreach (var x in SourceVille.Toutes) if (x.Joue) s.Append($"\n  {x.name} à {Vector3.Distance(x.transform.position, transform.position):0} m, volume {x.Volume:0.00}");
            return s.Length == 0 ? "aucune" : s.ToString();
        });
        AjouterBouton("Une heure plus tard", () => HeureJeu.Avancer(1d));
    }
}
