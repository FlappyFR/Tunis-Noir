using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Un marchand de Chut : confiance, stock, affaire en cours (docs/TELEPHONE.md, partie 16). Ses messages et ses délais passent par MessagerieChut.
/// Un sur huit est un piège : il répond trop vite, accepte tous les prix et écrit trop bien.
/// </summary>
[Serializable]
public class Marchand
{
    public enum Etape { Libre, Attend, Offre, Discute, RendezVous }
    public enum Faux { Non, Police, Bande }
    [Serializable] public class Proposition { public string article = ""; public long prix; }

    public string pseudo = "";
    public int numero, couleur;
    public Faux faux;
    public float confiance = 30f;
    /// <summary>Il ne répond plus : il a bloqué le joueur, ou il a disparu.</summary>
    public bool bloque, disparu;
    public Etape etape;
    public List<Proposition> offre = new List<Proposition>();
    public Proposition choix;
    public bool negocie, prevenu;
    /// <summary>L'heure (voir HeureJeu.Total) et l'endroit du rendez-vous.</summary>
    public double heure;
    public Vector3 place;
    public string endroit = "";
    public List<MessagerieChut.Message> messages = new List<MessagerieChut.Message>();
    public int nonLus;

    public const float Seuil = 10f;
    public bool Joignable => !bloque && !disparu;
    public Palier Palier => PalierDe(confiance);
    public static Palier PalierDe(float confiance) => confiance < 45f ? Palier.Debutant : confiance < 65f ? Palier.Connu : confiance < 85f ? Palier.Respecte : Palier.Associe;

    // ------------------------------------------------------------------
    // Le stock : 2 à 4 articles, changé tous les trois jours
    // ------------------------------------------------------------------

    private static ArticleDeMarchand[] articles;
    public static IReadOnlyList<ArticleDeMarchand> Articles => articles ??= Resources.LoadAll<ArticleDeMarchand>("Telephone/Chut/Articles").OrderBy(a => a.cle, StringComparer.Ordinal).ToArray();
    public static ArticleDeMarchand Article(string cle) => Articles.FirstOrDefault(a => a.cle == cle);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => articles = null;

    public static int Periode(int jour) => Mathf.FloorToInt(jour / 3f);

    /// <summary>Ce qu'il a ces jours-ci : jamais au-dessus du palier du joueur.</summary>
    public List<Proposition> Stock(int periode)
    {
        var libres = Articles.Where(a => a.Existe && a.palier <= Palier).ToList();
        int n = Mathf.Min(libres.Count, 2 + Hasard.Entier("chut combien", 3, numero, periode));
        var choisis = new List<Proposition>();
        for (int i = 0; i < n; i++)
        {
            // Plutôt ce qui est à la hauteur du joueur
            int k = i == 0 ? libres.FindIndex(a => a.palier == Palier) : -1;
            if (k < 0) k = Hasard.Entier("chut stock " + i, libres.Count, numero, periode);
            var a = libres[k];
            libres.RemoveAt(k);
            int prix = Mathf.RoundToInt(a.prix * (0.9f + 0.2f * Hasard.De("chut prix " + a.cle, numero, periode)) / 10f) * 10;
            choisis.Add(new Proposition { article = a.cle, prix = prix * Portefeuille.Dinar });
        }
        return choisis;
    }

    /// <summary>Le joueur demande moins cher, une seule fois. Renvoie le nouveau prix, ou l'ancien s'il refuse.</summary>
    public long Negocier(long prix)
    {
        negocie = true;
        if (faux != Faux.Non) return Arrondir(prix * 8 / 10); // il accepte tout
        return Hasard.De("chut negocie", numero, (long)(HeureJeu.Total * 60d)) < 0.3f + confiance / 200f ? Arrondir(prix * 88 / 100) : prix;
    }
    private static long Arrondir(long m) => m / (10 * Portefeuille.Dinar) * (10 * Portefeuille.Dinar);

    /// <summary>Minutes avant sa réponse. La nuit il est réveillé, le matin il dort. Le faux répond trop vite.</summary>
    public float Delai(float heure)
    {
        float h = Hasard.De("chut delai", numero, (long)(HeureJeu.Total * 60d));
        if (faux != Faux.Non) return 0.4f + 0.6f * h;
        return heure >= 21f || heure < 4f ? 5f + 12f * h : heure < 11f ? 90f + 120f * h : 20f + 45f * h;
    }

    /// <summary>Prochain rendez-vous : souvent la nuit, au moins trois heures plus tard.</summary>
    public double ProchaineHeure()
    {
        float[] nuit = { 22.5f, 23f, 23.5f, 0f, 0.5f, 1f }, soir = { 19.5f, 20f, 21f };
        int p = Periode(HeureJeu.Jour);
        var l = Hasard.De("chut nuit", numero, HeureJeu.Jour) < 0.75f ? nuit : soir;
        double a = HeureJeu.Attente(l[Hasard.Entier("chut heure", l.Length, numero, p)]);
        return HeureJeu.Total + (a < 3d ? a + 24d : a);
    }
}
