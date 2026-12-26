using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dans chaque quartier, les 12 derniers adversaires mis hors de combat. Une manière qui revient 6 fois devient une signature :
/// le lendemain, un lieutenant ou un garde sur trois s'y prépare, et cela se voit. Oubliée après 10 jours sans la refaire.
/// </summary>
public static class SignatureTireur
{
    private struct Fait { public EtatBlesse qui; public ZoneDuCorps zone; public bool mort; }
    private class Carnet { public readonly List<Fait> faits = new List<Fait>(); public Signature active; public int jourDeNaissance, dernierJour; }

    private static readonly Dictionary<string, Carnet> carnets = new Dictionary<string, Carnet>();
    private static ReglagesRue R => ReglagesRue.ParDefaut;

    public static void Oublier() { carnets.Clear(); choisis.Clear(); vus.Clear(); }

    private static Carnet De(string quartier)
    {
        if (!carnets.TryGetValue(quartier, out var c)) carnets[quartier] = c = new Carnet();
        return c;
    }

    public static void Noter(string quartier, EtatBlesse qui, ZoneDuCorps zone, bool mort)
    {
        var c = De(quartier);
        c.faits.Add(new Fait { qui = qui, zone = zone, mort = mort });
        while (c.faits.Count > R.derniers) c.faits.RemoveAt(0);
        Regarder(c);
    }

    /// <summary>Le même adversaire, plus gravement touché : il ne compte pas deux fois.</summary>
    public static void Corriger(string quartier, EtatBlesse qui, ZoneDuCorps zone, bool mort)
    {
        var c = De(quartier);
        int i = c.faits.FindLastIndex(f => f.qui == qui);
        if (i >= 0) c.faits[i] = new Fait { qui = qui, zone = zone, mort = mort };
        Regarder(c);
    }

    private static bool Correspond(Signature s, in Fait f) => s switch
    {
        Signature.Genoux => f.zone == ZoneDuCorps.Genou, Signature.Bras => CalculImpact.EstUnBras(f.zone) && !f.mort, Signature.Tete => CalculImpact.EstLaTete(f.zone),
        Signature.Coeur => f.zone == ZoneDuCorps.Coeur, Signature.SansTuer => !f.mort, _ => false,
    };

    private static int Compter(Carnet c, Signature s) { int n = 0; foreach (var f in c.faits) if (Correspond(s, f)) n++; return n; }

    private static void Regarder(Carnet c)
    {
        Signature mieux = Signature.Aucune;
        int max = R.seuil - 1;
        // Une zone précise passe avant « sans tuer » : on raconte d'abord ce qui frappe
        foreach (var s in new[] { Signature.Genoux, Signature.Bras, Signature.Tete, Signature.Coeur })
        {
            int n = Compter(c, s);
            if (n > max) (max, mieux) = (n, s);
        }
        if (mieux == Signature.Aucune && Compter(c, Signature.SansTuer) >= R.seuil) mieux = Signature.SansTuer;
        if (mieux != Signature.Aucune && mieux != c.active) (c.active, c.jourDeNaissance, c.dernierJour) = (mieux, HeureJeu.Jour, HeureJeu.Jour);
        else if (c.active != Signature.Aucune && c.faits.Count > 0 && Correspond(c.active, c.faits[^1])) c.dernierJour = HeureJeu.Jour;
    }

    /// <summary>La signature dont on parle dans ce quartier, ou Aucune.</summary>
    public static Signature Active(string quartier)
    {
        if (!carnets.TryGetValue(quartier, out var c) || c.active == Signature.Aucune) return Signature.Aucune;
        if (HeureJeu.Jour - c.dernierJour > R.oubli) { c.active = Signature.Aucune; c.faits.Clear(); }
        return c.active;
    }

    /// <summary>Celle à laquelle les ennemis se préparent : le lendemain seulement.</summary>
    public static Signature Reponse(string quartier)
    {
        var s = Active(quartier);
        return s != Signature.Aucune && HeureJeu.Jour > carnets[quartier].jourDeNaissance ? s : Signature.Aucune;
    }

    /// <summary>Ce qu'on en dit. Seulement pour les répliques, jamais dans un menu.</summary>
    public static string Dire(Signature s) => s switch
    {
        Signature.Genoux => "Celui qui casse les genoux", Signature.Bras => "Il te désarme sans te tuer", Signature.Tete => "Il ne rate jamais la tête",
        Signature.Coeur => "Le chirurgien", Signature.SansTuer => "Il laisse toujours une chance", _ => "",
    };

    private static readonly Dictionary<string, bool> choisis = new Dictionary<string, bool>();
    private static readonly Dictionary<string, int> vus = new Dictionary<string, int>();

    /// <summary>
    /// Cette personne se prépare-t-elle ? Un lieutenant ou un garde sur trois, toujours les mêmes ; jamais un homme de main.
    /// On les prend par groupes, dans l'ordre où on les rencontre : la part est exacte, mais on ne devine pas lequel.
    /// </summary>
    public static bool SePrepare(string quartier, FichePNJ f)
    {
        if (f.Rang is not (RangDeBande.Garde or RangDeBande.Lieutenant) || R.part <= 0f) return false;
        string cle = quartier + "/" + f.name + "#" + f.NombrePersonnel;
        if (choisis.TryGetValue(cle, out bool deja)) return deja;
        int n = vus.TryGetValue(quartier, out int v) ? v : 0, groupe = Mathf.Max(1, Mathf.RoundToInt(1f / R.part));
        vus[quartier] = n + 1;
        unchecked
        {
            uint h = (uint)(n / groupe + 7) * 2654435761u;
            return choisis[cle] = n % groupe == (int)((h >> 13) % (uint)groupe);
        }
    }
}
