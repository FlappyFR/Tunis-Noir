using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Les discussions privées de Chut (docs/TELEPHONE.md, partie 16). Tout s'efface après 24 h de jeu, pour de bon : même en sautant le temps, même dans la sauvegarde.
/// Les phrases sont provisoires. L'écran est dans ApplicationChut, la rencontre dans ChutDansLaRue.
/// </summary>
public static class MessagerieChut
{
    public const double Duree = 24d;
    /// <summary>Il attend trois heures, pas plus.</summary>
    public const double Patience = 3d;

    [Serializable] public class Message
    {
        public bool moi;
        public string texte = "";
        public double quand;
        /// <summary>« rdv » : le message donne une heure et un lieu.</summary>
        public string lien = "";
    }
    public enum Quoi { Repond, Propose, Prix, Lieu, Fini }
    [Serializable] private class Prevu { public double quand; public int qui; public Quoi quoi; public double affaire; }
    [Serializable] public class Achat { public string article = ""; public long prix; public double quand; }
    [Serializable] private class Donnees
    {
        public List<Marchand> marchands = new List<Marchand>();
        public List<Prevu> prevus = new List<Prevu>();
        public List<Achat> achats = new List<Achat>();
        public int numeros;
        /// <summary>Balles achetées sans arme pour les mettre.</summary>
        public int balles;
    }

    private static Donnees d = new Donnees();
    private static HeureJeu.RendezVous prochain;
    public static event Action Change;
    /// <summary>Un message arrive.</summary>
    public static event Action<Marchand, Message> Recu;
    /// <summary>Le joueur a rencontré un faux marchand : la police ou une bande.</summary>
    public static event Action<Marchand> Piege;
    /// <summary>La police est-elle sur les talons du joueur ? À remplir quand elle saura le suivre.</summary>
    public static Func<bool> SuiviParLaPolice;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { d = new Donnees(); Change = null; Recu = null; Piege = null; SuiviParLaPolice = null; prochain = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Brancher()
    {
        EtatTelephone.AvantDEnregistrer += () => { Effacer(); EtatTelephone.Actuel.Ecrire("chut", d); };
        EtatTelephone.Charge += Relire;
        Relire();
    }
    private static void Relire() { d = EtatTelephone.Actuel.Lire<Donnees>("chut"); Effacer(); Recaler(); Change?.Invoke(); }

    /// <summary>Le dernier ajouté en premier. Ceux qui ont disparu n'y sont plus.</summary>
    public static IEnumerable<Marchand> Contacts => d.marchands.Where(m => !m.disparu).OrderByDescending(m => m.messages.Count > 0 ? m.messages[^1].quand : 0d).ThenByDescending(m => m.numero);
    public static IReadOnlyList<Achat> Achats => d.achats;
    /// <summary>Des balles gardées en attendant une arme.</summary>
    public static int Balles { get => d.balles; set => d.balles = value; }
    public static int NonLus => d.marchands.Sum(m => m.disparu ? 0 : m.nonLus);

    // ------------------------------------------------------------------
    // Trouver quelqu'un : un papier, une rencontre, un service
    // ------------------------------------------------------------------

    private static readonly string[] pseudos = { "abou_cles", "le_menuisier", "z9_silence", "khal_tonneau", "monsieur_non", "sardine22", "personne.ici", "le_cousin_dun_ami", "rideau_ferme", "tournevis" };

    /// <summary>Quelqu'un vient de donner ce contact au joueur. Un sur huit est un piège.</summary>
    public static Marchand Ajouter()
    {
        int n = ++d.numeros;
        var m = new Marchand { numero = n, pseudo = pseudos[(n * 7 + EtatTelephone.Actuel.graine % 10) % pseudos.Length] + (n > pseudos.Length ? n.ToString() : ""), couleur = Hasard.Entier("chut couleur", 6, n) };
        if (Hasard.De("chut faux", n) < 0.125f) m.faux = Hasard.De("chut piege", n) < 0.5f ? Marchand.Faux.Police : Marchand.Faux.Bande;
        d.marchands.Add(m);
        Change?.Invoke();
        return m;
    }

    // ------------------------------------------------------------------
    // Les messages
    // ------------------------------------------------------------------

    /// <summary>Heures avant qu'il s'efface.</summary>
    public static double Reste(Message m) => m.quand + Duree - HeureJeu.Total;

    /// <summary>Enlève pour de bon ce qui a plus de 24 heures.</summary>
    public static bool Effacer()
    {
        int n = 0;
        foreach (var m in d.marchands)
        {
            n += m.messages.RemoveAll(x => Reste(x) <= 0d);
            m.nonLus = Mathf.Min(m.nonLus, m.messages.Count(x => !x.moi));
        }
        return n > 0;
    }

    private static Message Ecrire(Marchand m, bool moi, string texte, string lien = "")
    {
        var x = new Message { moi = moi, texte = texte, quand = HeureJeu.Total, lien = lien };
        m.messages.Add(x);
        if (!moi) { m.nonLus++; Recu?.Invoke(m, x); }
        return x;
    }

    public static void Lire(Marchand m) { if (m.nonLus == 0) return; m.nonLus = 0; Change?.Invoke(); }

    // Une seule prochaine chose à la fois : un message qui arrive, ou un message qui s'efface
    public static void Recaler()
    {
        HeureJeu.Annuler(prochain);
        prochain = null;
        double t = double.PositiveInfinity;
        foreach (var p in d.prevus) t = Math.Min(t, p.quand);
        foreach (var m in d.marchands) foreach (var x in m.messages) t = Math.Min(t, x.quand + Duree);
        if (!double.IsInfinity(t)) prochain = HeureJeu.Prevoir(t, () => { prochain = null; Traiter(); });
    }

    private static void Traiter()
    {
        bool bouge = Effacer();
        foreach (var p in d.prevus.Where(p => p.quand <= HeureJeu.Total + 1e-6).OrderBy(p => p.quand).ToArray())
        {
            d.prevus.Remove(p);
            var m = d.marchands.Find(x => x.numero == p.qui);
            if (m != null && m.Joignable) Faire(m, p);
            bouge = true;
        }
        Recaler();
        if (bouge) Change?.Invoke();
    }

    private static void Prevoir(Marchand m, Quoi quoi, double heures) => d.prevus.Add(new Prevu { quand = HeureJeu.Total + heures, qui = m.numero, quoi = quoi, affaire = m.heure });
    private static bool Bon(Marchand m) => m.faux != Marchand.Faux.Non; // il écrit trop bien

    private static void Faire(Marchand m, Prevu p)
    {
        switch (p.quoi)
        {
            case Quoi.Propose:
                m.offre = m.Stock(Marchand.Periode(HeureJeu.Jour));
                m.etape = Marchand.Etape.Offre;
                Ecrire(m, false, (Bon(m) ? "Bonjour. Voici ce que je peux vous proposer :" : "jai sa la") + string.Concat(m.offre.Select(o => $"\n{Marchand.Article(o.article)?.nomDeCode}, {Prix(o.prix)}")));
                break;
            case Quoi.Prix:
            {
                long avant = m.choix.prix;
                m.choix.prix = m.Negocier(avant);
                m.etape = Marchand.Etape.Discute;
                Ecrire(m, false, m.choix.prix < avant ? (Bon(m) ? $"Bien sûr, {Prix(m.choix.prix)}, c'est parfait." : $"{Prix(m.choix.prix)}. pa moin") : "non. mm prix");
                break;
            }
            case Quoi.Lieu:
                m.heure = m.ProchaineHeure();
                (m.place, m.endroit) = LieuDeRendezVous.Choisir(m.numero, Marchand.Periode(HeureJeu.Jour));
                (m.etape, m.prevenu) = (Marchand.Etape.RendezVous, false);
                string h = HeureJeu.Ecrire((float)(m.heure % 24d));
                Ecrire(m, false, Bon(m) ? $"Rendez-vous à {h}, {m.endroit}. Venez avec {Prix(m.choix.prix)} en espèces." : $"{h}. {m.endroit}. {Prix(m.choix.prix)} en main. seul", "rdv");
                Prevoir(m, Quoi.Fini, m.heure + Patience - HeureJeu.Total);
                break;
            case Quoi.Fini:
                // L'affaire est toujours ouverte : le joueur n'est pas venu
                if (m.etape != Marchand.Etape.RendezVous || Math.Abs(p.affaire - m.heure) > 0.001d) break;
                Clore(m);
                Ecrire(m, false, Bon(m) ? "Vous n'êtes pas venu. C'est regrettable." : "g atendu. mersi");
                Confiance(m, -20f);
                break;
        }
    }

    // ------------------------------------------------------------------
    // Ce que fait le joueur
    // ------------------------------------------------------------------

    public static void Demander(Marchand m)
    {
        if (!m.Joignable || m.etape != Marchand.Etape.Libre) return;
        Ecrire(m, true, "T'as quoi en ce moment ?");
        m.etape = Marchand.Etape.Attend;
        Suite(m, Quoi.Propose);
    }

    public static void Choisir(Marchand m, int i)
    {
        if (!m.Joignable || m.etape != Marchand.Etape.Offre || i < 0 || i >= m.offre.Count) return;
        (m.choix, m.negocie, m.etape) = (new Marchand.Proposition { article = m.offre[i].article, prix = m.offre[i].prix }, false, Marchand.Etape.Discute);
        Change?.Invoke();
    }

    /// <summary>Une seule fois par affaire.</summary>
    public static bool Negocier(Marchand m)
    {
        if (!m.Joignable || m.etape != Marchand.Etape.Discute || m.negocie) return false;
        m.negocie = true;
        Ecrire(m, true, $"{Nom(m)} : trop cher.");
        m.etape = Marchand.Etape.Attend;
        Suite(m, Quoi.Prix);
        return true;
    }

    public static void Accepter(Marchand m)
    {
        if (!m.Joignable || m.etape != Marchand.Etape.Discute) return;
        Ecrire(m, true, $"{Nom(m)}, {Prix(m.choix.prix)}. Je prends.");
        m.etape = Marchand.Etape.Attend;
        Suite(m, Quoi.Lieu);
    }

    /// <summary>Rien n'est promis tant qu'il n'y a pas de rendez-vous.</summary>
    public static void Renoncer(Marchand m)
    {
        if (m.etape is not (Marchand.Etape.Offre or Marchand.Etape.Discute)) return;
        Ecrire(m, true, "Laisse tomber.");
        Clore(m);
        Recaler();
        Change?.Invoke();
    }

    /// <summary>Il l'apprend toujours.</summary>
    public static void Capturer(Marchand m)
    {
        Ecrire(m, false, Bon(m) ? "Vous avez fait une capture d'écran. Pourquoi ?" : "tu fé des photo ???");
        Confiance(m, -15f);
        Recaler();
        Change?.Invoke();
    }

    /// <summary>Le joueur a parlé de lui à quelqu'un : il disparaît.</summary>
    public static void EnParler(Marchand m) { Confiance(m, -40f); Disparaitre(m); Recaler(); Change?.Invoke(); }

    // Le prix ne se coupe pas en deux lignes
    private static string Prix(long m) => Portefeuille.Court(m).Replace(' ', '\u00a0');
    private static string Nom(Marchand m) => Marchand.Article(m.choix.article)?.nomDeCode ?? "";
    private static void Suite(Marchand m, Quoi quoi) { Prevoir(m, quoi, m.Delai(HeureJeu.Heure) / 60d); Recaler(); Change?.Invoke(); }
    private static void Clore(Marchand m) { RepereDeLieu.Retirer("chut"); m.etape = Marchand.Etape.Libre; m.choix = null; m.offre.Clear(); }
    private static void Disparaitre(Marchand m) { m.disparu = true; m.messages.Clear(); m.nonLus = 0; Clore(m); d.prevus.RemoveAll(p => p.qui == m.numero); }

    /// <summary>Entre 0 et 100. Sous 10, il bloque le joueur.</summary>
    public static void Confiance(Marchand m, float combien)
    {
        m.confiance = Mathf.Clamp(m.confiance + combien, 0f, 100f);
        if (m.confiance >= Marchand.Seuil || m.bloque) return;
        m.bloque = true;
        Clore(m);
        d.prevus.RemoveAll(p => p.qui == m.numero);
    }

    // ------------------------------------------------------------------
    // La rencontre (appelé par ChutDansLaRue)
    // ------------------------------------------------------------------

    /// <summary>Celui qui attend le joueur en ce moment, ou null. avance : heures avant l'heure dite.</summary>
    public static Marchand QuiAttend(double avance = 0.25d) => d.marchands.Find(m => m.Joignable && m.etape == Marchand.Etape.RendezVous && HeureJeu.Total >= m.heure - avance && HeureJeu.Total < m.heure + Patience);

    /// <summary>Le joueur est là : l'heure compte une seule fois. Faux : le marchand s'en va.</summary>
    public static bool Arriver(Marchand m)
    {
        if (m.prevenu) return true;
        m.prevenu = true;
        double retard = HeureJeu.Total - m.heure;
        if (SuiviParLaPolice != null && SuiviParLaPolice()) { Confiance(m, -30f); if (m.Joignable) Clore(m); Recaler(); Change?.Invoke(); return false; }
        if (retard <= 0.5d) Confiance(m, 3f); else if (retard > 2d) Confiance(m, -10f);
        Change?.Invoke();
        return m.Joignable;
    }

    /// <summary>L'échange, en espèces. Rend l'article vendu, ou null s'il n'y a pas assez d'argent.</summary>
    public static ArticleDeMarchand Acheter(Marchand m)
    {
        if (m.etape != Marchand.Etape.RendezVous || m.faux != Marchand.Faux.Non || !Portefeuille.PayerEnEspeces(m.choix.prix)) return null;
        var a = Marchand.Article(m.choix.article);
        d.achats.Add(new Achat { article = m.choix.article, prix = m.choix.prix, quand = HeureJeu.Total });
        Clore(m);
        Confiance(m, 8f);
        Recaler();
        Change?.Invoke();
        return a;
    }

    /// <summary>C'était un piège. La police saisit la somme prévue, la bande vide la moitié des poches. Renvoie ce qui est perdu.</summary>
    public static long Tomber(Marchand m)
    {
        long perdu = m.faux == Marchand.Faux.Police ? Math.Min(Portefeuille.Especes, m.choix != null ? m.choix.prix : 0) : 0;
        if (perdu > 0) Portefeuille.PayerEnEspeces(perdu); else if (m.faux == Marchand.Faux.Bande) perdu = Portefeuille.PerdreDesEspeces(0.5f);
        Piege?.Invoke(m);
        Disparaitre(m);
        Recaler();
        Change?.Invoke();
        return perdu;
    }
}
