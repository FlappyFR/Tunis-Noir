using UnityEngine;

public partial class PanneauMeteo
{
    partial void Corps()
    {
        Ajouter("Le corps", () => { var c = CorpsMeteo.DuJoueur; return c == null ? "–" : $"{(c.Chaud ? "a chaud (souffle × 1,25 et × 0,8)" : "à l'aise")}{(c.ABu ? ", a bu" : "")}, mouillé {c.GetComponent<Mouille>().Valeur:0.00}, propreté {c.Proprete:0}, contre le vent {c.FaceAuVent:0.00}"; });
        Ajouter("Buée", () => { var b = LaVoiture(); return b == null ? $"vapeur {(Meteo.Actif ? VapeurBouche.Force(Meteo.Etat.temperature) : 0f):0.00}, {VapeurBouche.Suivies} bouches" : $"{b.Valeur:0.00}, {b.Personnes} à bord{(b.Ventilation ? ", ventilation" : "")}{(b.Cache ? ", on ne voit plus qui est dedans" : "")}"; });
        AjouterBouton("Boire", () => { if (CorpsMeteo.DuJoueur != null) CorpsMeteo.DuJoueur.Boire(); });
        AjouterBouton("Embuer la voiture", () => { var b = LaVoiture(); if (b != null) { b.Valeur = 0.49f; b.Ventilation = false; } });
        AjouterBouton("Panne de canicule", () => { var j = JoueurDansLaRue.Lire(); if (j.existe) ReseauElectrique.Couper(Quartier.De(j.tete), HeureJeu.Total, 2f, "trop de climatiseurs"); });
    }
    private static Buee LaVoiture() { var j = JoueurDansLaRue.Lire(); return j.existe && j.enVoiture ? j.vehicule.GetComponent<Buee>() : null; }
}
