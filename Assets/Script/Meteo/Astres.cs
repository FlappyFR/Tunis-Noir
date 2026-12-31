using System;

/// <summary>
/// La course du soleil, de la lune et des étoiles à Tunis (docs/CIEL.md, partie 3), la force et la couleur du soleil (docs/LUMIERE.md, partie 2). Que des calculs : JourEtNuit place la lumière, CielMeteo le reste du ciel.
/// </summary>
public static class Astres
{
    public const double Latitude = 36.8, Midi = 12.32;
    /// <summary>Le bord du soleil touche l'horizon, déviation de l'air comprise.</summary>
    public const double Bord = -0.83;
    /// <summary>Entre les deux, aucune lumière : elle change de côté sans que personne ne le voie.</summary>
    public const float FinDuSoleil = -1f, DebutDeLaLune = -4f, PleineLune = -8f;
    /// <summary>Un cycle de lune, en jours de jeu.</summary>
    public const double Lunaison = 29.5;
    public const float ForceDeLaLune = 0.05f, CouleurDeLaLune = 7500f;

    private const double R = Math.PI / 180.0;

    // Hauteur, force, température
    private static readonly float[] hauteurs = { -1f, 2f, 8f, 20f, 40f }, forces = { 0f, 0.4f, 1f, 1.6f, 2f }, couleurs = { 2000f, 2400f, 3600f, 5000f, 5800f };

    /// <summary>jour : de 1 à 365.</summary>
    public static double Declinaison(int jour) => 23.44 * Math.Sin(2.0 * Math.PI * (284 + jour) / 365.0);

    /// <summary>Hauteur, et azimut depuis le nord, en degrés, à l'heure de la montre.</summary>
    public static (double hauteur, double azimut) Place(double heure, int jour)
    {
        double d = Declinaison(jour) * R, h = 15.0 * (heure - Midi) * R, l = Latitude * R;
        double s = Math.Sin(l) * Math.Sin(d) + Math.Cos(l) * Math.Cos(d) * Math.Cos(h);
        return (Math.Asin(Math.Max(-1.0, Math.Min(1.0, s))) / R, Math.Atan2(-Math.Sin(h) * Math.Cos(d), Math.Sin(d) * Math.Cos(l) - Math.Cos(d) * Math.Sin(l) * Math.Cos(h)) / R);
    }

    public static (double lever, double coucher) LeverEtCoucher(int jour)
    {
        double d = Declinaison(jour) * R, l = Latitude * R;
        double demi = Math.Acos((Math.Sin(Bord * R) - Math.Sin(l) * Math.Sin(d)) / (Math.Cos(l) * Math.Cos(d))) / R / 15.0;
        return (Midi - demi, Midi + demi);
    }

    // ------------------------------------------------------------------
    // La lune et les étoiles. ageLune : jours depuis la nouvelle lune
    // ------------------------------------------------------------------

    public static double Phase(double ageLune) => 360.0 * ageLune / Lunaison;
    /// <summary>De 0 (nouvelle) à 1 (pleine).</summary>
    public static double PartEclairee(double ageLune) => (1.0 - Math.Cos(Phase(ageLune) * R)) / 2.0;
    /// <summary>Place du soleil parmi les étoiles, en degrés.</summary>
    public static double Ascension(double jour) => 360.0 * (jour - 80.0) / 365.0;
    /// <summary>De combien le ciel a tourné autour de l'étoile Polaire, en degrés.</summary>
    public static double AngleDuCiel(double heure, double jour) => 15.0 * (heure - Midi) + Ascension(jour);

    /// <summary>Hauteur, et azimut depuis le nord, d'un point du ciel, en degrés.</summary>
    public static (double hauteur, double azimut) Placer(double ascension, double declinaison, double angleDuCiel)
    {
        double d = declinaison * R, h = (angleDuCiel - ascension) * R, l = Latitude * R;
        double s = Math.Sin(l) * Math.Sin(d) + Math.Cos(l) * Math.Cos(d) * Math.Cos(h);
        return (Math.Asin(Math.Max(-1.0, Math.Min(1.0, s))) / R, Math.Atan2(-Math.Sin(h) * Math.Cos(d), Math.Sin(d) * Math.Cos(l) - Math.Cos(d) * Math.Sin(l) * Math.Cos(h)) / R);
    }

    /// <summary>La lune prend du retard sur le soleil, et passe haut en hiver, bas en été quand elle est pleine.</summary>
    public static (double hauteur, double azimut) Lune(double heure, double jour, double ageLune)
    {
        double a = Ascension(jour) + Phase(ageLune);
        return Placer(a, 23.44 * Math.Sin(a * R), AngleDuCiel(heure, jour));
    }

    /// <summary>Force de la lune : sa part éclairée, 0 couchée, et elle attend la fin du crépuscule.</summary>
    public static float ClairDeLune(float hauteurSoleil, float hauteurLune, double ageLune) => ForceDeLaLune * (float)PartEclairee(ageLune) * Doux((DebutDeLaLune - hauteurSoleil) / (DebutDeLaLune - PleineLune)) * Doux((hauteurLune + 0.5f) / 10f);

    /// <summary>Force de l'astre qui éclaire, soleil ou pleine lune haute.</summary>
    public static float Force(float hauteur) => hauteur <= DebutDeLaLune ? ForceDeLaLune * Doux((DebutDeLaLune - hauteur) / (DebutDeLaLune - PleineLune)) : Lire(forces, hauteur);

    /// <summary>Température de sa couleur, en kelvins.</summary>
    public static float Couleur(float hauteur) => hauteur <= DebutDeLaLune ? CouleurDeLaLune : Lire(couleurs, hauteur);

    public static bool Lune(float hauteur) => hauteur <= DebutDeLaLune;

    /// <summary>Longueur de l'ombre au sol de quelque chose de cette taille.</summary>
    public static double Ombre(double taille, double hauteur) => taille / Math.Tan(hauteur * R);

    private static float Doux(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }

    // Une courbe qui passe par chaque ligne du tableau sans cassure et sans jamais dépasser
    private static float Lire(float[] v, float h)
    {
        int n = hauteurs.Length;
        if (h <= hauteurs[0]) return v[0];
        if (h >= hauteurs[n - 1]) return v[n - 1];
        int i = 0; while (h > hauteurs[i + 1]) i++;
        float l = hauteurs[i + 1] - hauteurs[i], t = (h - hauteurs[i]) / l, a = Pente(v, i) * l, b = Pente(v, i + 1) * l, t2 = t * t, t3 = t2 * t;
        return (2f * t3 - 3f * t2 + 1f) * v[i] + (t3 - 2f * t2 + t) * a + (3f * t2 - 2f * t3) * v[i + 1] + (t3 - t2) * b;
    }
    private static float Pente(float[] v, int i)
    {
        if (i == 0 || i == v.Length - 1) return 0f;
        float avant = (v[i] - v[i - 1]) / (hauteurs[i] - hauteurs[i - 1]), apres = (v[i + 1] - v[i]) / (hauteurs[i + 1] - hauteurs[i]);
        return avant * apres <= 0f ? 0f : 2f * avant * apres / (avant + apres);
    }
}
