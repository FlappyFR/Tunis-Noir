public partial class PanneauMeteo
{
    partial void Orage()
    {
        Ajouter("Orage", () => $"approche {Foudre.Approche:0.00}, {Foudre.D.eclairs} éclairs{(Foudre.Grele ? ", grêle" : "")}{(SensMeteo.TonnerreEnCours ? ", le tonnerre couvre les bruits" : "")}");
        Ajouter("Courant", () => { var j = JoueurDansLaRue.Lire(); return j.existe && Courant.Coupe(j.tete) ? "coupé ici" : Courant.Pannes.Count > 0 ? $"coupure à {Courant.Pannes[0].quartier}" : "partout"; });
        AjouterBouton("Un éclair", () => Foudre.Declencher());
        AjouterBouton("Un éclair à 500 m", () => Foudre.Declencher(0.5f));
        AjouterBouton("La grêle", Foudre.Greler);
        AjouterBouton("Couper / rendre le courant ici", () => { var j = JoueurDansLaRue.Lire(); if (!j.existe) return; string q = Quartier.De(j.tete); if (Courant.Coupee(q)) Courant.Retablir(q); else Courant.Couper(q, HeureJeu.Total, 5f, "panneau F9"); });
    }
}
