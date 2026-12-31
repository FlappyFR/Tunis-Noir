public static partial class FabriqueLumiere
{
    static partial void Suite()
    {
        var noms = new[] { "Lampadaire ancien", "Lampadaire récent", "Néon", "Café", "Enseigne" };
        for (int i = 0; i < noms.Length; i++) { int g = i; Fiche<FicheLampe>(noms[i], f => f.Regler((GenreDeLampe)g)); }
    }
}
