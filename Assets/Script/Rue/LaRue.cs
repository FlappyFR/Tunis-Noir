using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Quelqu'un qui a vu. Un survivant connaît en plus le visage, la voix et l'arme.</summary>
public struct Temoin { public GameObject qui; public float certitude; public bool visage, voix, arme; }

/// <summary>Ce que quelqu'un a fait à quelqu'un d'autre, avec la manière. Un futur journal, la réputation et les rivaux le liront.</summary>
public class ActeDeRue
{
    public Acte acte;
    public GameObject auteur;
    public EtatBlesse victime;
    public string nomVictime, quartier, recit;
    public ZoneDuCorps zone;
    public FicheArme arme;
    public ResultatImpact resultat;
    public List<Temoin> temoins = new List<Temoin>();
    /// <summary>Valeurs du tableau multipliées par la visibilité.</summary>
    public float respect, peur;
    public int gravite;
    public bool positif;
    public Vector3 lieu;
    public double heure;
    /// <summary>0 : personne ne le sait. 1 : toute la rue le sait.</summary>
    public float visibilite;
}

/// <summary>
/// Ce que la rue pense du joueur (docs/ZONES_DU_CORPS.md, partie 5). Écoute chaque balle, chaque soin et chaque reddition, et n'en retient
/// qu'un acte par personne : le plus grave. Version simple, en attendant un vrai journal du monde et une vraie réputation.
/// </summary>
public static class LaRue
{
    /// <summary>Une balle, un coup ou un soin vient de changer quelque chose pour quelqu'un. Envoyé pour tout le monde, pas seulement pour le joueur.</summary>
    public static event Action<ActeDeRue> PersonneTouchee;

    private class Dossier
    {
        public ActeDeRue acte;
        public bool habitantSansArme, touche, soigne, parti, avantHors, avantMort, compte, balleEnCours;
    }

    private static readonly Dictionary<EtatBlesse, Dossier> dossiers = new Dictionary<EtatBlesse, Dossier>();
    private static readonly Dictionary<string, Vector2> reputations = new Dictionary<string, Vector2>();
    private static readonly List<ActeDeRue> journal = new List<ActeDeRue>();
    private const int Memoire = 200;

    private static ReglagesRue R => ReglagesRue.ParDefaut;

    /// <summary>Les derniers actes du joueur, du plus vieux au plus récent.</summary>
    public static IReadOnlyList<ActeDeRue> Journal => journal;
    /// <summary>Respect (x) et peur (y) du joueur dans ce quartier.</summary>
    public static Vector2 Reputation(string quartier) => reputations.TryGetValue(quartier, out var v) ? v : Vector2.zero;
    public static void Ajouter(string quartier, float respect, float peur) => reputations[quartier] = Reputation(quartier) + new Vector2(respect, peur);
    public static bool EstLeJoueur(GameObject qui) => qui != null && qui.TryGetComponent<ThirdPersonController>(out _);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Demarrer()
    {
        PersonneTouchee = null;
        Oublier();
        // Les statiques de Blessures sont vidées au même moment : l'écoute commence juste après
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Ecouter()
    {
        Blessures.AvantLaBalle += Avant;
        Blessures.ApresLaBalle += Apres;
        EtatBlesse.UnSoin += Soin;
        EtatBlesse.UnePerte += Perte;
    }

    /// <summary>Ajoute un acte au journal, d'où qu'il vienne (une mission, un essai).</summary>
    public static void Noter(ActeDeRue a)
    {
        journal.Add(a);
        if (journal.Count > Memoire) journal.RemoveAt(0);
    }

    /// <summary>La rue oublie tout (essais, nouvelle partie).</summary>
    public static void Oublier() { dossiers.Clear(); reputations.Clear(); journal.Clear(); SignatureTireur.Oublier(); Rancunes.Oublier(); }

    private static Dossier De(EtatBlesse e)
    {
        if (dossiers.TryGetValue(e, out var d)) return d;
        if (dossiers.Count > 300) // ceux qui ont disparu de la scène
        {
            var partis = new List<EtatBlesse>();
            foreach (var k in dossiers.Keys) if (k == null) partis.Add(k);
            foreach (var k in partis) dossiers.Remove(k);
        }
        return dossiers[e] = new Dossier();
    }

    // Avant que la vie change : était-il déjà à terre, ou les mains en l'air ?
    private static void Avant(Blessures b, ImpactBalle i)
    {
        if (!b.TryGetComponent<EtatBlesse>(out var e)) return;
        var d = De(e);
        d.balleEnCours = true;
        d.avantMort = e.Sante.Issue == Issue.Mort;
        d.avantHors = e.HorsDeCombat || e.Actuel == EtatDuCorps.ATerre || e.TryGetComponent<CombattantPNJ>(out var c) && c.Choix == Decision.SeRend;
        if (!d.touche) d.habitantSansArme = !e.TryGetComponent<ArmePNJ>(out var a) || !a.EstArme && a.Perdue == null;
        d.touche = true;
    }

    private static void Apres(Blessures b, ImpactBalle i, ResultatImpact r)
    {
        if (!b.TryGetComponent<EtatBlesse>(out var e)) return;
        var d = De(e);
        d.balleEnCours = false;
        if (i.tireur == null) return;
        if (d.avantMort) return; // tirer sur un mort ne change plus rien
        var acte = Juger(e, d, i, r);
        var a = Decrire(acte, i.tireur, e, r.zone == ZoneDuCorps.Aucune ? i.touche.zone : r.zone, i.arme);
        a.resultat = r;
        if (EstLeJoueur(i.tireur)) Retenir(d, a);
        PersonneTouchee?.Invoke(a);
    }

    // Vidé de son sang un peu plus tard : c'est toujours la balle du joueur qui l'a tué
    private static void Perte(EtatBlesse e)
    {
        if (e.Sante.Issue != Issue.Mort || !dossiers.TryGetValue(e, out var d) || d.balleEnCours || d.acte == null || d.acte.auteur == null) return;
        var a = Decrire(d.habitantSansArme ? Acte.TuerHabitant : Acte.TuerAdversaire, d.acte.auteur, e, d.acte.zone, d.acte.arme);
        a.resultat = d.acte.resultat;
        Retenir(d, a);
    }

    private static Acte Juger(EtatBlesse e, Dossier d, in ImpactBalle i, in ResultatImpact r)
    {
        bool mort = e.Sante.Issue == Issue.Mort; // en agonie, on peut encore le sauver : Perte() corrigera s'il meurt
        if (d.habitantSansArme && mort) return Acte.TuerHabitant;
        if (d.avantHors) return Acte.Achever; // même sans le tuer : tirer sur quelqu'un à terre ou qui se rend
        if (d.habitantSansArme) return Acte.BlesserHabitant;
        if (mort) return Acte.TuerAdversaire;
        if (r.ko) return Acte.KOGenou;
        bool main = (i.touche.arme || CalculImpact.EstUnBras(r.zone)) && e.TryGetComponent<ArmePNJ>(out var a) && a.EnMain == null && a.Perdue != null;
        return main ? Acte.Desarmer : Acte.BlesserAdversaire;
    }

    private static ActeDeRue Decrire(Acte acte, GameObject auteur, EtatBlesse victime, ZoneDuCorps zone, FicheArme arme)
    {
        var a = new ActeDeRue
        {
            acte = acte, auteur = auteur, victime = victime, nomVictime = victime.name, zone = zone, arme = arme, lieu = victime.transform.position, heure = HeureJeu.Total,
            quartier = Quartier.De(victime.transform.position), recit = Recit(acte, zone),
        };
        ChercherLesTemoins(a);
        var l = R.De(acte);
        a.visibilite = 1f - Mathf.Pow(0.5f, a.temoins.Count);
        (a.respect, a.peur, a.gravite, a.positif) = (l.respect * a.visibilite, l.peur * a.visibilite, l.gravite, l.positif);
        if (NuitDeNeige.EnCours && EstLeJoueur(auteur) && a.respect < 0f) a.respect *= 2f; // cette nuit-là, on ne le lui pardonnera jamais
        return a;
    }

    // Une manière, pas un chiffre : c'est ce que les gens racontent
    private static string Recit(Acte a, ZoneDuCorps z) => a switch
    {
        Acte.Soigner => "il l'a soigné par terre, de ses mains", Acte.LaisserPartir => "l'autre avait les mains en l'air, il l'a laissé partir", Acte.Desarmer => "il l'a désarmé d'une balle",
        Acte.Achever => "il a tiré sur un homme qui ne se battait plus", Acte.KOGenou => "il lui a tiré dans le genou",
        _ => z switch
        {
            ZoneDuCorps.Crane or ZoneDuCorps.Visage => "il lui a tiré dans la tête", ZoneDuCorps.Coeur => "une seule balle, en plein cœur", ZoneDuCorps.Cou => "il l'a touché à la gorge",
            ZoneDuCorps.Genou or ZoneDuCorps.Cuisse or ZoneDuCorps.Mollet or ZoneDuCorps.Pied => "il lui a tiré dans les jambes", ZoneDuCorps.Main => "il lui a tiré dans la main",
            ZoneDuCorps.Bras or ZoneDuCorps.AvantBras or ZoneDuCorps.Epaule => "il lui a tiré dans le bras", ZoneDuCorps.Ventre or ZoneDuCorps.Foie or ZoneDuCorps.Bassin => "il lui a tiré dans le ventre", _ => "il lui a tiré dessus",
        },
    };

    private static void ChercherLesTemoins(ActeDeRue a)
    {
        // Le joueur : son éclairement remplace la règle de la nuit
        bool mesure = Eclairement.EnMarche && EstLeJoueur(a.auteur), nuit = !mesure && Reconnaissance.FaitNuit;
        float lumiere = mesure ? Eclairement.Facteur : 1f;
        float vue = R.vue * SensMeteo.Vue; // pluie, brume et sable rapprochent tout le monde
        Vector3 fait = a.lieu + Vector3.up * 1.2f, auteur = a.auteur.transform.position + Vector3.up * 1.5f;
        foreach (var z in ZonesDuCorps.Tous)
        {
            if (z == null || z.gameObject == a.auteur || z.gameObject == a.victime.gameObject || z.TryGetComponent<EtatBlesse>(out var e) && !e.Conscient) continue;
            Vector3 oeil = z.transform.position + Vector3.up * 1.6f;
            float loin = Vector3.Distance(oeil, auteur);
            if (Mathf.Min(loin, Vector3.Distance(oeil, fait)) > vue || !Voit(z.transform, oeil, auteur, a) && !Voit(z.transform, oeil, fait, a)) continue;
            if (z.TryGetComponent<Ebloui>(out var yeux) && yeux.NeVoitRien) continue;
            a.temoins.Add(new Temoin { qui = z.gameObject, certitude = SensMeteo.Certitude(loin, R.vue, nuit, 0f, Mathf.Max(Buee.GeneDe(a.auteur), Parapluie.GeneDe(a.auteur, oeil)), lumiere), visage = loin < 15f * SensMeteo.Vue, arme = loin < 25f * SensMeteo.Vue });
        }
        // La victime encore consciente a tout vu, et de près
        if (a.victime.EstVivant && a.victime.Sante.Issue != Issue.Mort && a.acte != Acte.LaisserPartir)
        {
            float loin = Vector3.Distance(a.lieu, a.auteur.transform.position);
            a.temoins.Add(new Temoin { qui = a.victime.gameObject, certitude = SensMeteo.Certitude(loin, R.vue, nuit, R.certitudeDuSurvivant, 0f, lumiere), visage = true, voix = true, arme = true });
        }
    }

    private static readonly RaycastHit[] vus = new RaycastHit[16];
    private static bool Voit(Transform qui, Vector3 de, Vector3 vers, ActeDeRue a)
    {
        Vector3 d = vers - de;
        if (Vector3.Dot(d, qui.forward) < 0f && d.sqrMagnitude > 36f) return false; // dans son dos, il n'a rien vu, sauf tout près
        int n = Physics.RaycastNonAlloc(de, d.normalized, vus, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (vus[i].collider.GetComponentInParent<HumanoidRagdoll>() == null && vus[i].collider is not CharacterController) return false;
        return true;
    }

    // Un seul acte par personne : le plus grave remplace le précédent, il ne s'ajoute pas
    private static int Rang(Acte a) => a switch
    {
        Acte.BlesserAdversaire => 1, Acte.Desarmer => 2, Acte.KOGenou => 3, Acte.BlesserHabitant => 4, Acte.TuerAdversaire => 5, Acte.Achever => 6, Acte.TuerHabitant => 7, _ => 0,
    };

    private static void Retenir(Dossier d, ActeDeRue a)
    {
        if (d.acte != null && Rang(a.acte) <= Rang(d.acte.acte)) return;
        if (d.acte != null) { Ajouter(d.acte.quartier, -d.acte.respect, -d.acte.peur); journal.Remove(d.acte); }
        d.acte = a;
        Ajouter(a.quartier, a.respect, a.peur);
        Ecrire(a);
        // La signature : un adversaire hors de combat, ou désarmé, compte une fois
        if (!d.habitantSansArme && (a.acte is Acte.Desarmer or Acte.KOGenou or Acte.TuerAdversaire or Acte.Achever || a.victime.HorsDeCombat))
        {
            // Une balle dans l'arme désarme aussi : on la raconte comme une balle dans la main
            var zone = a.acte == Acte.Desarmer && !CalculImpact.EstUnBras(a.zone) ? ZoneDuCorps.Main : a.zone;
            bool mort = a.victime.Sante.Issue == Issue.Mort;
            if (d.compte) SignatureTireur.Corriger(a.quartier, a.victime, zone, mort); else SignatureTireur.Noter(a.quartier, a.victime, zone, mort);
            d.compte = true;
        }
        if (!d.habitantSansArme) Rancunes.Noter(a);
    }

    private static void Ecrire(ActeDeRue a)
    {
        Noter(a);
    }

    /// <summary>Appeler les secours pour quelqu'un compte comme le soigner.</summary>
    public static void AppelerLesSecours(EtatBlesse e, GameObject joueur) => Soin(e, joueur);

    private static void Soin(EtatBlesse e, GameObject par)
    {
        if (par == null) return;
        var d = De(e);
        var a = Decrire(Acte.Soigner, par, e, ZoneDuCorps.Aucune, null);
        if (EstLeJoueur(par) && !d.soigne)
        {
            d.soigne = true;
            // Il a lui-même tiré sur cet habitant sans arme : il ne rachète que la moitié
            if (d.habitantSansArme && d.acte != null) { a.respect *= 0.5f; a.peur *= 0.5f; }
            Ajouter(a.quartier, a.respect, a.peur);
            Ecrire(a);
            Rancunes.Noter(a);
        }
        PersonneTouchee?.Invoke(a);
    }

    /// <summary>Ce qu'un inconnu de ce quartier pense du joueur en le voyant pour la première fois : respect (x) et peur (y), signature comprise.</summary>
    public static Vector2 PremiereImpression(string quartier) => Reputation(quartier) + SignatureTireur.Active(quartier) switch
    {
        Signature.Bras => new Vector2(R.respectDesBras, 0f), Signature.Tete or Signature.Coeur => new Vector2(0f, R.peurDesTueurs), _ => Vector2.zero,
    };

    /// <summary>Quelqu'un qui se rendait au joueur est reparti vivant (appelé par CombattantPNJ).</summary>
    public static void EstReparti(EtatBlesse e, GameObject joueur)
    {
        var d = De(e);
        if (d.parti || !EstLeJoueur(joueur)) return;
        d.parti = true;
        var a = Decrire(Acte.LaisserPartir, joueur, e, ZoneDuCorps.Aucune, null);
        // C'est lui qui raconte
        a.temoins.Add(new Temoin { qui = e.gameObject, certitude = 100f, visage = true, voix = true, arme = true });
        a.visibilite = 1f - Mathf.Pow(0.5f, a.temoins.Count);
        var l = R.De(Acte.LaisserPartir);
        (a.respect, a.peur) = (l.respect * a.visibilite, l.peur * a.visibilite);
        Ajouter(a.quartier, a.respect, a.peur);
        Ecrire(a);
        PersonneTouchee?.Invoke(a);
    }
}
