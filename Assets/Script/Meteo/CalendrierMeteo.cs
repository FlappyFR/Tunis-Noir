using System;
using System.Collections.Generic;

/// <summary>
/// Quel temps, quel jour (docs/METEO.md, partie 1). Chaque saison a un sac de 10 journées, mélangé puis vidé : jamais trente jours sans orage, jamais deux temps
/// spectaculaires de suite, sauf après une canicule. L'histoire seule change la saison. Aucun décor ni Unity ici : tout se teste d'un coup.
/// </summary>
public sealed class CalendrierMeteo
{
    [Serializable] public class Sac { public Ciel[] cartes; public Ciel[] surprises; public float[] chances; }
    [Serializable] public struct Horaire { public Ciel ciel; public float debutMin, debutMax, dureeMin, dureeMax; public bool spectaculaire; }
    /// <summary>Un sac par saison, dans l'ordre de Saison, et les horaires de chaque temps.</summary>
    public class Regles { public Sac[] sacs; public Horaire[] horaires; }

    /// <summary>Une journée tirée. debut et duree en heures ; duree 0 = toute la journée.</summary>
    [Serializable] public struct JourMeteo { public int jour; public Ciel ciel; public float debut, duree; public Saison saison; public int sac; public bool surprise; }
    /// <summary>L'histoire a changé de saison : le temps glisse pendant deux jours à partir de debut (heures, voir HeureJeu.Total).</summary>
    [Serializable] public struct Passage { public double debut; public Saison vers; public string raison; }
    [Serializable] public struct Morceau { public double debut; public Ciel ciel; }

    [Serializable]
    public class Donnees
    {
        public int graine;
        public Saison depart = Saison.Ete, saison = Saison.Ete;
        public List<Passage> passages = new List<Passage>();
        public List<JourMeteo> jours = new List<JourMeteo>();
        public List<JourMeteo> imposes = new List<JourMeteo>();
        public List<int> reste = new List<int>(); // cartes du sac en cours, dans l'ordre : temps + 100 si c'est la surprise
        public int sac, premierJour = 1;
        public bool histoireFinie;
    }

    public Donnees D { get; private set; }
    private readonly Regles r;
    public const int DAvance = 6;

    public CalendrierMeteo(Regles regles, Donnees donnees) { r = regles; D = donnees; }

    private double Tirer(int a, int b)
    {
        unchecked
        {
            ulong h = 1469598103934665603UL ^ (uint)D.graine;
            h = (h ^ (uint)a) * 1099511628211UL; h = (h ^ (uint)b) * 1099511628211UL;
            h ^= h >> 33; h *= 0xff51afd7ed558ccdUL; h ^= h >> 33; h *= 0xc4ceb9fe1a85ec53UL; h ^= h >> 33;
            return (h >> 11) / (double)(1UL << 53);
        }
    }

    private Horaire H(Ciel c) { foreach (var h in r.horaires) if (h.ciel == c) return h; return new Horaire { ciel = c }; }
    public bool Spectaculaire(Ciel c) => H(c).spectaculaire;

    // ------------------------------------------------------------------
    // Les sacs
    // ------------------------------------------------------------------

    private void RemplirLeSac()
    {
        int n = ++D.sac, coup = 0;
        double U() => Tirer(n * 7919 + 13, coup++);
        var s = r.sacs[(int)D.saison];
        // La journée surprise
        double t = U(); int k = 0;
        while (k < s.surprises.Length - 1 && (t -= s.chances[k]) >= 0d) k++;
        // Les deux jours de canicule se suivent : une seule carte pour les mélanger
        var paquet = new List<int>();
        bool canicule = false;
        foreach (var c in s.cartes) { if (c == Ciel.Canicule) { if (!canicule) paquet.Add((int)c); canicule = true; } else paquet.Add((int)c); }
        int surprise = (int)s.surprises[k] + 100;
        int canicules = 0; foreach (var c in s.cartes) if (c == Ciel.Canicule) canicules++;
        // La chaleur finit souvent par éclater : une fois sur deux, l'orage vient juste après la canicule
        bool eclate = canicule && s.surprises[k] == Ciel.Orage && U() < 0.5d;
        if (!eclate) paquet.Add(surprise);
        for (int essai = 0; essai < 400; essai++)
        {
            for (int i = paquet.Count - 1; i > 0; i--) { int j = (int)(U() * (i + 1)); (paquet[i], paquet[j]) = (paquet[j], paquet[i]); }
            var ordre = new List<int>();
            foreach (int c in paquet)
            {
                if (c != (int)Ciel.Canicule) { ordre.Add(c); continue; }
                for (int i = 0; i < canicules; i++) ordre.Add(c);
                if (eclate) ordre.Add(surprise);
            }
            if (!Convient(ordre)) continue;
            D.reste = ordre;
            return;
        }
        throw new InvalidOperationException("Météo : aucun ordre possible pour ce sac.");
    }

    private bool Convient(List<int> ordre)
    {
        int m = D.jours.Count;
        if (m == 0 && ordre[0] % 100 != (int)Ciel.GrandSoleil) return false; // une nouvelle partie commence au soleil
        Ciel A(int i) => i >= 0 ? (Ciel)(ordre[i] % 100) : m + i >= 0 ? D.jours[m + i].ciel : Ciel.GrandSoleil;
        for (int i = 0; i < ordre.Count; i++) if (Spectaculaire(A(i)) && Spectaculaire(A(i - 1)) && A(i - 2) != Ciel.Canicule) return false;
        return true;
    }

    private void Preparer(int jusqua)
    {
        int prochain = D.jours.Count > 0 ? D.jours[D.jours.Count - 1].jour + 1 : D.premierJour;
        for (; prochain <= jusqua; prochain++)
        {
            if (D.reste.Count == 0) RemplirLeSac();
            int carte = D.reste[0];
            D.reste.RemoveAt(0);
            var j = Placer(prochain, (Ciel)(carte % 100));
            (j.sac, j.surprise, j.saison) = (D.sac, carte >= 100, D.saison);
            D.jours.Add(j);
        }
    }

    // À quelle heure, et combien de temps
    private JourMeteo Placer(int jour, Ciel c)
    {
        var h = H(c);
        var j = new JourMeteo { jour = jour, ciel = c, saison = D.saison };
        if (h.dureeMax <= 0f) return j;
        j.duree = h.dureeMin + (float)Tirer(jour, 101) * (h.dureeMax - h.dureeMin);
        j.debut = h.debutMin + (float)Tirer(jour, 102) * Math.Max(0f, Math.Min(h.debutMax, 24f - j.duree) - h.debutMin);
        return j;
    }

    /// <summary>La journée, tirée d'avance. Avant le début de la partie : du soleil.</summary>
    public JourMeteo Jour(int jour)
    {
        foreach (var x in D.imposes) if (x.jour == jour) return x;
        if (jour < D.premierJour || D.jours.Count > 0 && jour < D.jours[0].jour) return new JourMeteo { jour = jour, ciel = Ciel.GrandSoleil, saison = D.depart };
        Preparer(jour);
        return D.jours[jour - D.jours[0].jour];
    }

    /// <summary>Prépare toujours assez de jours pour que l'application ait de vraies prévisions, et oublie les vieux.</summary>
    public void Aujourdhui(int jour)
    {
        if (jour >= D.premierJour) Preparer(jour + DAvance);
        int vieux = D.jours.FindIndex(x => x.jour >= jour - 12);
        if (vieux > 0) D.jours.RemoveRange(0, vieux);
        D.imposes.RemoveAll(x => x.jour < jour - 12);
    }

    public void Imposer(int jour, Ciel c, float debut = -1f, float duree = -1f)
    {
        D.imposes.RemoveAll(x => x.jour == jour);
        var j = Placer(jour, c);
        if (duree >= 0f) j.duree = duree;
        if (debut >= 0f) j.debut = debut;
        D.imposes.Add(j);
    }

    // ------------------------------------------------------------------
    // Les saisons
    // ------------------------------------------------------------------

    /// <summary>L'histoire change de saison. Aujourd'hui et demain sont déjà annoncés : ils ne bougent pas.</summary>
    public void ChangerSaison(int aujourdhui, Saison saison, string raison)
    {
        if (saison == D.saison) return;
        Preparer(aujourdhui + 1);
        D.jours.RemoveAll(x => x.jour > aujourdhui + 1);
        D.reste.Clear();
        D.saison = saison;
        D.passages.Add(new Passage { debut = (aujourdhui + 2) * 24d, vers = saison, raison = raison });
        Preparer(aujourdhui + DAvance);
    }

    public Saison SaisonDu(int jour)
    {
        var s = D.depart;
        foreach (var p in D.passages) if (p.debut <= jour * 24d + 23.99d) s = p.vers;
        return s;
    }

    /// <summary>Une valeur par saison, qui glisse de l'une à l'autre pendant les deux jours d'un passage.</summary>
    public double Glisser(double total, double[] parSaison, double tour = 0d)
    {
        double v = parSaison[(int)D.depart];
        foreach (var p in D.passages)
        {
            double u = Math.Max(0d, Math.Min(1d, (total - p.debut) / 48d)), w = parSaison[(int)p.vers];
            if (tour > 0d) w = v + ((w - v) % tour + tour * 1.5d) % tour - tour * 0.5d; // par le chemin le plus court : de 288 à 15, on passe par 365
            v += (w - v) * u * u * (3d - 2d * u);
        }
        return v;
    }

    // ------------------------------------------------------------------
    // La journée, morceau par morceau
    // ------------------------------------------------------------------

    private static bool Mouille(Ciel c) => c is Ciel.PluieFine or Ciel.Pluie or Ciel.Orage or Ciel.Deluge;

    /// <summary>Les temps qui se suivent ce jour-là, avec leur heure de début.</summary>
    public List<Morceau> Morceaux(int jour)
    {
        var j = Jour(jour);
        var l = new List<Morceau>();
        double z = jour * 24d;
        void M(double h, Ciel c) { if (h >= 24d) return; if (l.Count > 0 && l[l.Count - 1].debut >= z + h) l.RemoveAt(l.Count - 1); if (l.Count == 0 || l[l.Count - 1].ciel != c) l.Add(new Morceau { debut = z + Math.Max(0d, h), ciel = c }); }
        if (j.duree <= 0f) { M(0d, j.ciel); return l; }
        // La brume vient d'une nuit claire. La pluie est entourée de ciel couvert.
        M(0d, j.ciel == Ciel.Brume ? Ciel.GrandSoleil : Ciel.Nuageux);
        if (Mouille(j.ciel)) M(j.debut - 3d, Ciel.Couvert);
        M(j.debut, j.ciel);
        double fin = (double)j.debut + j.duree;
        if (Mouille(j.ciel)) { M(fin, Ciel.Couvert); M(fin + 2d, Ciel.Nuageux); } else M(fin, Ciel.Nuageux);
        return l;
    }
}
