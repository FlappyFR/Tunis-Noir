using System.Collections.Generic;
using UnityEngine;

/// <summary>Les gens de la rue de La Goulette (docs/METEO.md, partie 3).</summary>
public enum RoleDeRue { VieuxMonsieur, SonAmi, Serveur, VendeurDePoisson, Cliente, JeuneEnScooter, Adolescent, MereDeFamille, Pecheur }

/// <summary>
/// Ce qu'un habitant fait du temps qu'il fait : le vieux monsieur rentre sa chaise d'un mètre, pas plus ; le serveur sauve les nappes ; le pêcheur annonce la fin de la pluie, sans se tromper.
/// Il lit la météo une fois par seconde et donne un autre poste à Reconnaissance. Saluts et conversations passent avant. Textes provisoires, à réécrire par l'équipe.
/// </summary>
[RequireComponent(typeof(Reconnaissance))]
[DisallowMultipleComponent]
public partial class HabitantMeteo : MonoBehaviour
{
    public enum Famille { Beau, Pluie, Sable, Chaleur, Neige }
    private enum Lieu { Poste, Abri, Dedans }

    public RoleDeRue role;
    [Tooltip("Où il attend la fin de la pluie. L'axe bleu regarde la rue.")] public Transform abri;
    [Tooltip("Chez lui, hors de vue.")] public Transform dedans;
    [Tooltip("La chaise du vieux monsieur.")] public Transform chaise;
    [Tooltip("Ce qu'il range sous la pluie ou dans le sable : nappes, filets, étal.")] public Transform[] aRanger = new Transform[0];
    [Tooltip("Les parasols que le serveur ferme quand le vent se lève.")] public Parasol[] parasols = new Parasol[0];
    [Tooltip("Les verres que le serveur retourne contre le sable.")] public Transform[] verres = new Transform[0];

    public Famille Actuelle { get; private set; }
    public string DernierePhrase { get; private set; } = "";
    /// <summary>Le moment annoncé par le pêcheur (voir HeureJeu.Total). Infini : il ne voit pas la fin.</summary>
    public double FinAnnoncee { get; private set; } = double.PositiveInfinity;
    public int Ranges { get; private set; }

    private Reconnaissance lui;
    private FichePNJ fiche;
    private Vector3 chaise0, poste0;
    private Quaternion[] verres0;
    private float prochain, depuis, parler, prochaineOmbre, prochainArrosage;
    private int arrose;
    private bool parle;
    private int doute = int.MinValue;
    private Vector3 ombre;

    private static readonly Dictionary<(RoleDeRue, Famille), string[]> phrases = new Dictionary<(RoleDeRue, Famille), string[]>
    {
        [(RoleDeRue.VieuxMonsieur, Famille.Pluie)] = new[] { "Un mètre. Pas plus. J'ai jamais reculé devant la pluie." },
        [(RoleDeRue.VieuxMonsieur, Famille.Sable)] = new[] { "J'en ai vu des pires." },
        [(RoleDeRue.VieuxMonsieur, Famille.Chaleur)] = new[] { "L'ombre tourne, moi aussi." },
        [(RoleDeRue.SonAmi, Famille.Pluie)] = new[] { "Chut. Je compte." },
        [(RoleDeRue.SonAmi, Famille.Sable)] = new[] { "Touche pas aux cartes, je les tiens." },
        [(RoleDeRue.SonAmi, Famille.Chaleur)] = new[] { "Hein ? Non, non, je réfléchis. À toi de jouer." },
        [(RoleDeRue.Serveur, Famille.Pluie)] = new[] { "Les nappes d'abord ! Les clients, ça sèche.", "Rentrez, rentrez, je m'occupe des tables !" },
        [(RoleDeRue.Serveur, Famille.Sable)] = new[] { "Aujourd'hui, le café est croquant. Je retourne les verres." },
        [(RoleDeRue.Serveur, Famille.Chaleur)] = new[] { "J'arrose, j'arrose. Dans dix minutes c'est sec." },
        [(RoleDeRue.VendeurDePoisson, Famille.Pluie)] = new[] { "De la glace gratuite, mon ami ! Elle est juste un peu liquide." },
        [(RoleDeRue.VendeurDePoisson, Famille.Sable)] = new[] { "Du poisson pané, j'en vends pas. Je ferme." },
        [(RoleDeRue.VendeurDePoisson, Famille.Chaleur)] = new[] { "À dix heures j'ai tout vendu. À onze, je brade." },
        [(RoleDeRue.Cliente, Famille.Pluie)] = new[] { "Et mouillé, tu me le fais à combien ?" },
        [(RoleDeRue.Cliente, Famille.Chaleur)] = new[] { "À cette heure-ci, au moins, on respire." },
        [(RoleDeRue.JeuneEnScooter, Famille.Pluie)] = new[] { "C'est pas un sac plastique, c'est un casque étanche." },
        [(RoleDeRue.JeuneEnScooter, Famille.Sable)] = new[] { "Lunettes de plongée. Vas-y, rigole." },
        [(RoleDeRue.JeuneEnScooter, Famille.Chaleur)] = new[] { "Une bouteille pour moi, une pour le casque." },
        [(RoleDeRue.Adolescent, Famille.Pluie)] = new[] { "Viens ! Elle est chaude !" },
        [(RoleDeRue.Adolescent, Famille.Sable)] = new[] { "Bouge pas, je filme." },
        [(RoleDeRue.Adolescent, Famille.Chaleur)] = new[] { "Le jour, on dort. C'est plus malin." },
        [(RoleDeRue.MereDeFamille, Famille.Pluie)] = new[] { "Tout le monde à la maison ! Tout de suite !" },
        [(RoleDeRue.MereDeFamille, Famille.Sable)] = new[] { "Fermez tout, je mouille les rideaux." },
        [(RoleDeRue.MereDeFamille, Famille.Chaleur)] = new[] { "Tiens, bois. Et reste pas au soleil." },
        [(RoleDeRue.VieuxMonsieur, Famille.Neige)] = new[] { "Je l'ai déjà vue, moi. J'avais six ans, et personne m'a cru non plus." },
        [(RoleDeRue.SonAmi, Famille.Neige)] = new[] { "Il raconte, il raconte… attends, tiens-moi ça, je fais une boule." },
        [(RoleDeRue.Serveur, Famille.Neige)] = new[] { "Café ouvert ! À minuit, oui ! Et c'est gratuit, oui ! Demain je serai ruiné." },
        [(RoleDeRue.VendeurDePoisson, Famille.Neige)] = new[] { "Toute ma vie j'achète la glace. Là, elle tombe. Passe-moi une caisse." },
        [(RoleDeRue.Cliente, Famille.Neige)] = new[] { "Celle-là, au moins, tu peux pas me dire qu'elle a augmenté." },
        [(RoleDeRue.JeuneEnScooter, Famille.Neige)] = new[] { "Trois fois. En dix mètres. Et je recommence." },
        [(RoleDeRue.Adolescent, Famille.Neige)] = new[] { "J'ai plus de batterie. J'ai jamais été aussi content de plus avoir de batterie." },
        [(RoleDeRue.MereDeFamille, Famille.Neige)] = new[] { "Les enfants veulent rentrer. Moi, non." },
        [(RoleDeRue.Pecheur, Famille.Neige)] = new[] { "Regarde comme elle tombe dans la mer. Pas un bruit. La mer dit rien." },
        [(RoleDeRue.Pecheur, Famille.Sable)] = new[] { "Les filets sont rentrés depuis hier soir. Elle sentait le sud, la mer." },
        [(RoleDeRue.Pecheur, Famille.Chaleur)] = new[] { "Je sors à trois heures. Après, même le poisson dort." },
    };

    private void Awake() { lui = GetComponent<Reconnaissance>(); fiche = FichePNJ.De(gameObject); }
    private void Start()
    {
        poste0 = transform.position;
        if (chaise != null) chaise0 = ombre = chaise.position;
        verres0 = System.Array.ConvertAll(verres, v => v != null ? v.localRotation : Quaternion.identity);
        prochain = Time.time + fiche.Hasard(41);
    }
    // L'ami du vieux monsieur compte entre l'éclair et le tonnerre
    private void OnEnable() => Foudre.EclairVu += Compter;
    private void Compter(Vector3 ou, float km)
    {
        var j = JoueurDansLaRue.Lire();
        if (role != RoleDeRue.SonAmi || km > 4f || !j.existe || !j.Entend || (j.tete - transform.position).sqrMagnitude > 64f || !lui.Disponible) return;
        int s = Mathf.RoundToInt(km * 1000f / 340f);
        Dire(s <= 1 ? "Oh ! Elle est là." : string.Join("… ", System.Linq.Enumerable.Range(1, Mathf.Min(s, 6))) + (s > 6 ? "… et cætera." : "."));
    }
    private void OnDisable() { Foudre.EclairVu -= Compter; if (lui != null) lui.PosteImpose = null; }

    public static Famille De(in EtatMeteo e) => e.poussiere > 0.3f ? Famille.Sable : e.pluie > 0.5f ? Famille.Pluie : e.temperature >= 36f ? Famille.Chaleur : Famille.Beau;

    private void Update()
    {
        if (!Meteo.Actif && Actuelle == Famille.Beau) return;
        Deplacer();
        NuitBlanche();
        if (Time.time < prochain || ParapluieDuJoueur.Avec == lui) return; // il marche sous le parapluie du joueur
        prochain = Time.time + 1f;
        var f = Meteo.Actif ? De(Meteo.Etat) : Famille.Beau;
        if (NuitDeNeige.EnCours) f = Famille.Neige;
        // La seule fois où il ne sait pas
        if (role == RoleDeRue.Pecheur && NuitDeNeige.CeSoir && doute != HeureJeu.Jour) { var j = JoueurDansLaRue.Lire(); if (j.existe && j.Entend && (j.tete - transform.position).sqrMagnitude < 64f && lui.Disponible && lui.Actuelle == Reconnaissance.Phase.Tranquille) { doute = HeureJeu.Jour; Dire("Ce soir… ce soir, je ne sais pas."); } }
        if (f == Famille.Pluie && FrequentationMeteo.OnReste) f = Famille.Beau; // la première pluie : on la prend sur la tête
        // Ceux qui tiennent boutique n'attendent pas qu'il soit là
        if (Meteo.Actif && role is RoleDeRue.VendeurDePoisson or RoleDeRue.Serveur && VentMeteo.SableArrive) f = Famille.Sable;
        if (f != Actuelle) (Actuelle, depuis, parler, parle) = (f, Time.time, Time.time + 1f + 3f * fiche.Hasard(42), false);
        if (!parle && Time.time > parler && Parler()) parle = true;
        Placer();
    }

    // ------------------------------------------------------------------
    // Où il se met
    // ------------------------------------------------------------------

    private Lieu Ou()
    {
        float h = HeureJeu.Heure;
        bool attend = Time.time - depuis < 9f; // il dit d'abord ce qu'il en pense
        return (role, Actuelle) switch
        {
            (_, Famille.Beau or Famille.Neige) => Lieu.Poste, // cette nuit-là, tout le monde descend
            (RoleDeRue.VieuxMonsieur, Famille.Sable) or (RoleDeRue.VendeurDePoisson, Famille.Sable) or (RoleDeRue.MereDeFamille, Famille.Sable or Famille.Pluie) => attend ? Lieu.Poste : Lieu.Dedans,
            (RoleDeRue.Cliente, Famille.Sable) => Lieu.Dedans,
            (RoleDeRue.Cliente, Famille.Chaleur) => h is >= 5f and < 9f ? Lieu.Poste : Lieu.Dedans,
            (RoleDeRue.VendeurDePoisson, Famille.Chaleur) => h is >= 5f and < 12f ? Lieu.Poste : Lieu.Dedans,
            (RoleDeRue.Adolescent, Famille.Chaleur) => h is >= 19f or < 4f ? Lieu.Poste : Lieu.Dedans,
            (RoleDeRue.Pecheur, Famille.Chaleur) => h is >= 3f and < 9f ? Lieu.Dedans : Lieu.Poste, // en mer
            (RoleDeRue.VieuxMonsieur, _) or (RoleDeRue.Adolescent, _) or (RoleDeRue.JeuneEnScooter, _) or (_, Famille.Chaleur) => Lieu.Poste,
            _ => Lieu.Abri,
        };
    }

    private void Placer()
    {
        var lieu = Ou();
        if (role == RoleDeRue.JeuneEnScooter && NuitDeNeige.EnCours && Chutes < ChutesDuJeune) return;
        if (Ranger()) return;
        if (role == RoleDeRue.Serveur && Actuelle == Famille.Chaleur && Arroser()) return;
        if (lieu == Lieu.Dedans && dedans != null) { lui.PosteImpose = (dedans.position, dedans.forward, 1.5f); return; }
        if (lieu == Lieu.Abri && abri != null) { lui.PosteImpose = (abri.position, abri.forward, 1.8f); return; }
        if (chaise != null) { Vector3 c = ButDeLaChaise(); lui.PosteImpose = c == chaise0 ? null : (c + (poste0 - chaise0), transform.forward, 1f); return; }
        // Les adolescents courent exprès sous la pluie
        if (role == RoleDeRue.Adolescent && Actuelle == Famille.Pluie) { Vector3 v = Quaternion.Euler(0f, (int)(Time.time / 4f) * 137f, 0f) * Vector3.forward * 4f; lui.PosteImpose = (poste0 + v, v, 3.4f); return; }
        lui.PosteImpose = null;
    }

    // Une chose à la fois : il va jusqu'à elle, puis la prend, ou la remet quand il fait beau
    private bool Ranger()
    {
        bool range = role switch
        {
            RoleDeRue.Serveur => Actuelle is Famille.Pluie or Famille.Sable,
            RoleDeRue.Pecheur => Actuelle == Famille.Sable || SableDemain(),
            RoleDeRue.VendeurDePoisson => Actuelle == Famille.Sable,
            _ => false,
        };
        Ranges = 0;
        for (int i = 0; i < aRanger.Length; i++) if (aRanger[i] != null && !aRanger[i].gameObject.activeSelf) Ranges++;
        for (int i = 0; i < aRanger.Length; i++)
        {
            var o = aRanger[i];
            if (o == null || o.gameObject.activeSelf != range) continue;
            if (!Atteindre(o.position)) return true;
            o.gameObject.SetActive(!range);
        }
        bool vent = Meteo.Actif && (Meteo.Etat.vent > Parasol.VentMaximum || Actuelle == Famille.Sable);
        foreach (var p in parasols)
        {
            if (p == null || p.Ferme == vent) continue;
            if (!Atteindre(p.transform.position)) return true;
            p.Ferme = vent;
        }
        for (int i = 0; i < verres.Length; i++)
        {
            if (verres[i] == null) continue;
            var but = Actuelle == Famille.Sable ? verres0[i] * Quaternion.Euler(180f, 0f, 0f) : verres0[i];
            if (Quaternion.Angle(verres[i].localRotation, but) < 1f) continue;
            if (!Atteindre(verres[i].position)) return true;
            verres[i].localRotation = but;
        }
        return false;
    }

    private bool Atteindre(Vector3 o)
    {
        Vector3 d = Vector3.ProjectOnPlane(transform.position - o, Vector3.up);
        if (d.magnitude < 1.3f) return true;
        // À portée de bras, du côté où il est. Il s'arrête jusqu'à 0,75 m avant ce point : 0,5 + 0,75 doit rester sous 1,3
        lui.PosteImpose = (o + d.normalized * 0.5f, -d, Actuelle == Famille.Beau ? 1.4f : 2.2f);
        return false;
    }

    // Le pêcheur sent venir le chéhili la veille
    private static bool SableDemain()
    {
        if (!Meteo.Actif) return false;
        for (int h = 1; h <= 14; h++) if (Meteo.A(HeureJeu.Total + h).poussiere > 0.3f) return true;
        return false;
    }

    // Deux fois par heure de jeu, une traînée d'eau sur le trottoir, sèche en 40 s
    private bool Arroser()
    {
        if (Time.time < prochainArrosage || CaniculeMeteo.EauCoupee(Quartier.De(poste0))) return false;
        Vector3 cote = transform.parent != null ? transform.parent.forward : Vector3.forward, p = poste0 + cote * (arrose * 0.8f - 1.6f);
        if (Vector3.ProjectOnPlane(p - transform.position, Vector3.up).magnitude > 0.6f) { lui.PosteImpose = (p, cote, 1.1f); return true; }
        Vector3 devant = Vector3.Cross(Vector3.up, cote) * 0.9f;
        for (int i = -1; i <= 1; i += 2) if (Physics.Raycast(p + devant * i + Vector3.up, Vector3.down, out var sol, 2f, ~0, QueryTriggerInteraction.Ignore)) TracesMouillees.Poser(sol.point, cote, 0.8f, 40f, new Vector2(1.3f, 1.5f));
        if (++arrose >= 5) (arrose, prochainArrosage) = (0, Time.time + 75f);
        return true;
    }

    // ------------------------------------------------------------------
    // La chaise du vieux monsieur
    // ------------------------------------------------------------------

    private Vector3 ButDeLaChaise()
    {
        if (Actuelle == Famille.Pluie && abri != null) return chaise0 + Vector3.ProjectOnPlane(abri.position - chaise0, Vector3.up).normalized; // un mètre, pas plus
        if (Actuelle != Famille.Chaleur) return chaise0;
        if (Time.time < prochaineOmbre) return ombre;
        prochaineOmbre = Time.time + 5f;
        if (ALOmbre(ombre)) return ombre;
        if (ALOmbre(chaise0)) return ombre = chaise0;
        for (float r = 0.75f; r <= 3f; r += 0.75f)
            for (int a = 0; a < 360; a += 30)
            {
                Vector3 p = chaise0 + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r, h = p + poste0 - chaise0;
                if (!ALOmbre(p) || !Physics.Raycast(p + Vector3.up, Vector3.down, out var sol, 1.3f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(sol.point.y - chaise0.y) > 0.08f) continue;
                if (!Physics.CheckCapsule(h + Vector3.up * 0.5f, h + Vector3.up * 1.6f, 0.28f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || (h - transform.position).sqrMagnitude < 0.5f) return ombre = p;
            }
        return ombre;
    }

    /// <summary>Quelque chose cache le soleil ici, à hauteur d'épaules.</summary>
    public static bool ALOmbre(Vector3 p)
    {
        var s = RenderSettings.sun;
        return s == null || s.transform.forward.y > -0.02f || Physics.Raycast(p + Vector3.up * 1.1f, -s.transform.forward, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    private void Deplacer()
    {
        if (chaise == null) return;
        Vector3 but = ButDeLaChaise(), d = but - chaise.position;
        // Il la tire avec lui : pas de chaise qui marche toute seule
        if (d.sqrMagnitude > 0.0001f && Vector3.ProjectOnPlane(transform.position - chaise.position, Vector3.up).magnitude < 1.4f) chaise.position = Vector3.MoveTowards(chaise.position, but, Time.deltaTime * 0.7f);
    }

    // ------------------------------------------------------------------
    // Ce qu'il en dit
    // ------------------------------------------------------------------

    private bool Parler()
    {
        var j = JoueurDansLaRue.Lire();
        if (!j.existe || !j.Entend || (j.tete - transform.position).sqrMagnitude > 100f || !lui.Disponible || lui.Actuelle != Reconnaissance.Phase.Tranquille) return false;
        if (Actuelle == Famille.Neige && (role == RoleDeRue.Serveur && HeureJeu.Heure > 12f || role == RoleDeRue.JeuneEnScooter && Chutes < ChutesDuJeune)) return false; // il rouvre à minuit ; lui, il tombe d'abord
        if (role == RoleDeRue.Pecheur && Actuelle == Famille.Pluie) { Annoncer(); return true; }
        if (role == RoleDeRue.Serveur && Actuelle == Famille.Chaleur && CaniculeMeteo.EauCoupee(Quartier.De(poste0))) { Dire("Plus une goutte au robinet depuis ce matin. Le café, tu le veux en poudre ?"); return true; }
        // Elle tend une bouteille à qui passe devant elle
        if (role == RoleDeRue.MereDeFamille && Actuelle == Famille.Chaleur) { if (j.enVoiture || (j.tete - transform.position).sqrMagnitude > 16f) return false; if (CorpsMeteo.DuJoueur != null) CorpsMeteo.DuJoueur.Boire(); }
        if (!phrases.TryGetValue((role, Actuelle), out var l)) return true;
        Dire(l[Mathf.Min(l.Length - 1, (int)(fiche.Hasard(43 + HeureJeu.Jour) * l.Length))]);
        return true;
    }

    /// <summary>Le pêcheur regarde la mer et annonce la fin de la pluie. Il est meilleur que l'application : il ne se trompe jamais.</summary>
    public void Annoncer()
    {
        FinAnnoncee = double.PositiveInfinity;
        if (NuitDeNeige.CeSoir) { Dire("Ce soir… ce soir, je ne sais pas."); return; }
        for (double h = 0.02d; h <= 12d && double.IsInfinity(FinAnnoncee); h += 0.02d) if (Meteo.A(HeureJeu.Total + h).pluie < 0.1f) FinAnnoncee = HeureJeu.Total + h;
        if (double.IsInfinity(FinAnnoncee)) { Dire("Celle-là, elle est venue pour rester. Rentre chez toi."); return; }
        double rond = System.Math.Ceiling(FinAnnoncee * 12d - 0.01d) / 12d; // cinq minutes de marge au plus, jamais trop tôt
        int heure = (int)(rond - System.Math.Floor(rond / 24d) * 24d + 0.001d), minutes = Mathf.RoundToInt((float)((rond - System.Math.Floor(rond + 0.001d)) * 60d));
        string quand = minutes == 0 ? $"{heure} heure{(heure > 1 ? "s" : "")}" : $"{heure} heure{(heure > 1 ? "s" : "")} {minutes:00}";
        Dire($"Regarde la mer. À {quand}, c'est fini. Ton téléphone dira ce qu'il voudra.");
    }

    private void Dire(string phrase) { DernierePhrase = phrase; SousTitres.Dire(lui.Nom, phrase, 0f, transform); }
}
