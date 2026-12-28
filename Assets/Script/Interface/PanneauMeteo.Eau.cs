public partial class PanneauMeteo
{
    private static string Quartier_ { get { var j = JoueurDansLaRue.Lire(); return j.existe ? Quartier.De(j.tete) : Quartier.Ailleurs; } }
    partial void Eau()
    {
        Ajouter("Inondation", () => { string q = Quartier_; return $"{q} : {Inondation.Eau(q):0.0} cm, drainage {Inondation.Drainage(q):0}, {Inondation.NombreDeBouchees(Inondation.De(q).bouchees)} bouches bouchées sur 5"; });
        AjouterBouton("Drainage 25 (abandonné)", () => Inondation.De(Quartier_).drainage = 25f);
        AjouterBouton("Drainage 45 (moyen)", () => Inondation.De(Quartier_).drainage = 45f);
        AjouterBouton("Drainage 80 (entretenu)", () => Inondation.De(Quartier_).drainage = 80f);
        AjouterBouton("Eau + 10 cm", () => { var e = Inondation.De(Quartier_); e.eau = UnityEngine.Mathf.Min(Inondation.Maximum, e.eau + 10f); });
        AjouterBouton("Boucher une bouche", () => { string q = Quartier_; for (int i = 0; i < Inondation.Bouches; i++) if (!Inondation.Bouchee(q, i)) { Inondation.Boucher(q, i, true); return; } });
        AjouterBouton("Tout vider, tout déboucher", Inondation.Vider);
    }
}
