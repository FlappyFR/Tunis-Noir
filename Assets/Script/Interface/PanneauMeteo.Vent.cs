using UnityEngine;

public partial class PanneauMeteo
{
    partial void LeVent()
    {
        Ajouter("Rafale", () => $"{VentMeteo.Force:0} km/h (× {VentMeteo.Moment:0.00}), {ReagitAuSillage.EnMouvement} objets en l'air{(ChapeauEnvole.EnCours != null ? ", un chapeau" : "")}");
        Ajouter("Sable", () => VentMeteo.SableDans <= 0f ? $"il est là, {TissuVisage.Portes} visages couverts" : float.IsInfinity(VentMeteo.SableDans) ? "rien en vue" : $"dans {VentMeteo.SableDans:0} s, le mur est à {MurDeSable.Distance:0} m");
        AjouterBouton("Un chapeau s'envole", () => { var j = JoueurDansLaRue.Lire(); if (j.existe) ChapeauEnvole.Lancer(j.tete); });
        AjouterBouton("Une enseigne tombe", () => { var j = JoueurDansLaRue.Lire(); PointDeChute p = null; foreach (var x in PointDeChute.Tous) if (x.Actuelle == PointDeChute.Phase.EnPlace && (p == null || (x.transform.position - j.tete).sqrMagnitude < (p.transform.position - j.tete).sqrMagnitude)) p = x; if (p != null) p.Grincer(); });
    }
}
