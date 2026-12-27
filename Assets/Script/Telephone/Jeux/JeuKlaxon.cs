using System;
using UnityEngine;

/// <summary>
/// Les règles du mini-jeu Klaxon (docs/TELEPHONE.md, partie 11) : le feu passe au vert, il faut klaxonner avant la voiture de derrière.
/// Tout est mesuré en temps réel, en secondes : la difficulté ne dépend pas du nombre d'images. L'écran est dessiné par ApplicationKlaxon.
/// </summary>
public class JeuKlaxon
{
    public enum Etape { Attente, Rouge, Vert, Gagne, TropTot, TropTard, Fini }
    public enum Piege { Aucun, Vendeur, Clignote, KlaxonAuLoin, Chat, KlaxonDevant }

    public const int ViesDeDepart = 3, PremierPiege = 3;
    public const double DureeMaximum = 110d;
    /// <summary>Sous ce temps : « Roi du rond-point ».</summary>
    public const double TempsParfait = 0.2d;

    /// <summary>Temps pour klaxonner : maximum(0,18, 0,6 × 0,93 ^ manches gagnées).</summary>
    public static float Fenetre(int gagnees) => Mathf.Max(0.18f, 0.6f * Mathf.Pow(0.93f, gagnees));

    public Etape Actuelle { get; private set; } = Etape.Attente;
    public Piege PiegeActuel { get; private set; }
    public int Manches { get; private set; }
    public int Vies { get; private set; } = ViesDeDepart;
    /// <summary>Temps de réaction de la dernière manche gagnée.</summary>
    public double Reaction { get; private set; }
    public bool Parfait => Actuelle == Etape.Gagne && Reaction < TempsParfait;
    public bool Roi { get; private set; }
    /// <summary>Moment où l'étape a commencé, et moment du piège (-1 : pas encore).</summary>
    public double Depuis { get; private set; }
    public double PiegeDepuis { get; private set; } = -1d;
    public bool EnPause { get; private set; }
    /// <summary>Le piège de la prochaine manche, au lieu du hasard (essais).</summary>
    public Piege Prochain { get; set; }

    /// <summary>Une étape commence.</summary>
    public event Action<Etape> Change;
    public event Action<Piege> PiegeTendu;

    private readonly System.Random hasard;
    private double vertA, piegeA, jouees, dernier = -1d;

    public JeuKlaxon(int graine) => hasard = new System.Random(graine);

    private double Entre(double a, double b) => a + (b - a) * hasard.NextDouble();
    private void Passer(Etape e, double t) { (Actuelle, Depuis) = (e, t); Change?.Invoke(e); }

    /// <summary>Durée d'un piège à l'écran.</summary>
    public static double Duree(Piege p) => p switch { Piege.Vendeur => 1.5d, Piege.Clignote => 0.7d, Piege.Chat => 1.9d, _ => 0.4d };

    public void Commencer(double t) { (Manches, Vies, jouees, dernier, Roi, EnPause) = (0, ViesDeDepart, 0d, t, false, false); Manche(t); }

    private void Manche(double t)
    {
        double attente = Entre(1d, Manches < 10 ? 4d : 2.6d);
        (PiegeActuel, PiegeDepuis) = (Piege.Aucun, -1d);
        if (Prochain != Piege.Aucun || Manches >= PremierPiege && hasard.NextDouble() < 0.5d)
        {
            PiegeActuel = Prochain != Piege.Aucun ? Prochain : (Piege)(1 + hasard.Next(5));
            Prochain = Piege.Aucun;
            // Le piège tient en entier avant le vert ; le chat, tout le monde l'attend
            piegeA = t + Entre(0.5d, 1.2d);
            attente = Math.Max(attente, piegeA - t + Duree(PiegeActuel) + Entre(0.25d, 0.9d));
        }
        vertA = t + attente;
        Passer(Etape.Rouge, t);
    }

    /// <summary>t : temps réel, au moment où cette image est dessinée. Le vert compte à partir de l'image qui le montre.</summary>
    public void Avancer(double t, bool appuiEnRoute = false)
    {
        if (EnPause || Actuelle is Etape.Attente or Etape.Fini) return;
        jouees += Math.Min(0.25d, Math.Max(0d, t - dernier));
        dernier = t;
        switch (Actuelle)
        {
            case Etape.Rouge:
                if (PiegeActuel != Piege.Aucun && PiegeDepuis < 0d && t >= piegeA) { PiegeDepuis = t; PiegeTendu?.Invoke(PiegeActuel); }
                if (t >= vertA) Passer(Etape.Vert, t);
                break;
            case Etape.Vert:
                if (t - Depuis > Fenetre(Manches) && !appuiEnRoute) { Vies--; Passer(Etape.TropTard, t); }
                break;
            case Etape.Gagne: if (t - Depuis > 0.95d) Suite(t); break;
            case Etape.TropTot: if (t - Depuis > 1.35d) Suite(t); break;
            case Etape.TropTard: if (t - Depuis > 1.2d) Suite(t); break;
        }
    }

    private void Suite(double t) { if (Vies <= 0 || jouees > DureeMaximum) Passer(Etape.Fini, t); else Manche(t); }

    /// <summary>quand : moment exact de l'appui, en temps réel.</summary>
    public void Klaxonner(double quand)
    {
        if (EnPause) return;
        if (Actuelle == Etape.Rouge) { Vies--; Passer(Etape.TropTot, Math.Max(quand, Depuis)); return; }
        if (Actuelle != Etape.Vert) return;
        // Appuyé avant que le vert se voie : trop tôt, même si l'appui arrive après
        if (quand < Depuis) { Vies--; Passer(Etape.TropTot, Depuis); return; }
        Reaction = quand - Depuis;
        if (Reaction > Fenetre(Manches)) { Vies--; Passer(Etape.TropTard, quand); return; }
        Manches++;
        Roi |= Reaction < TempsParfait;
        Passer(Etape.Gagne, quand);
    }

    /// <summary>Le téléphone est rangé. Au retour, la manche recommence.</summary>
    public void Pause(bool oui, double t)
    {
        if (EnPause == oui) return;
        EnPause = oui;
        if (oui) return;
        dernier = t;
        if (Actuelle is Etape.Rouge or Etape.Vert) Manche(t);
        else if (Actuelle is not (Etape.Attente or Etape.Fini)) Depuis = t;
    }
}
