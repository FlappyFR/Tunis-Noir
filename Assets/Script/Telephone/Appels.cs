using System;
using System.Collections.Generic;
using UnityEngine;

public enum EtapeDAppel { Aucune, Compose, Sonne, EnLigne, Entrant, Fin }
/// <summary>Comment un appel s'est terminé.</summary>
public enum IssueDAppel { Raccroche, SansReponse, RefuseParLui, Indisponible, SansReseau, Manque, RefuseParLeJoueur, Coupe }

/// <summary>
/// Les appels (docs/TELEPHONE.md, partie 3) : composer, attendre, parler, recevoir, refuser. Aucun dialogue ici : une seule phrase provisoire.
/// Un futur système de dialogues écoute Connecte, met Retenir à vrai pour garder la ligne, et appelle Raccrocher à la fin.
/// </summary>
[DefaultExecutionOrder(-23)] // juste après Telephone
[DisallowMultipleComponent]
public class Appels : MonoBehaviour
{
    public enum Sorte { Sortant, Entrant, Manque, Refuse }
    [Serializable] public class Trace { public string contact = "", numero = ""; public Sorte sorte; public double quand; public float duree; }
    [Serializable] private class Prevu { public string contact = ""; public double quand; [NonSerialized] public HeureJeu.RendezVous rendezVous; }
    [Serializable] private class Donnees { public List<Trace> recents = new List<Trace>(); public List<Prevu> prevus = new List<Prevu>(); }
    private const string Cle = "appels";

    public EtapeDAppel Etape { get; private set; }
    public bool EnCours => Etape != EtapeDAppel.Aucune;
    public bool Entrant => Etape == EtapeDAppel.Entrant;
    /// <summary>L'autre. Null : un numéro inconnu.</summary>
    public FicheContact Contact { get; private set; }
    public string Numero { get; private set; } = "";
    public string Nom => NomDe(Contact, Numero);
    /// <summary>Secondes de conversation.</summary>
    public float Duree { get; private set; }
    public IssueDAppel Issue { get; private set; }
    public IReadOnlyList<Trace> Recents => donnees.recents;
    public int Manques { get; private set; }
    /// <summary>Un dialogue tient la ligne : le contact ne raccroche pas tout seul.</summary>
    public bool Retenir { get; set; }

    /// <summary>La conversation commence.</summary>
    public event Action<FicheContact> Connecte;
    public event Action<FicheContact, IssueDAppel> Termine;
    public event Action Change;
    /// <summary>Quelqu'un entend la conversation : qui, et avec qui le joueur parle (null = numéro inconnu). Une fois par personne et par appel.</summary>
    public static event Action<GameObject, FicheContact> Ecoute;
    /// <summary>Le joueur appelle les secours : où, et pour qui (null : personne n'est blessé).</summary>
    public static event Action<Vector3, EtatBlesse> SecoursAppeles;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { Ecoute = null; SecoursAppeles = null; }

    private Telephone telephone;
    private ReglagesTelephone R;
    private MoteurDeplacement moteur;
    private Donnees donnees = new Donnees();
    private readonly List<(FicheContact qui, double limite)> attendentLeCalme = new List<(FicheContact, double)>();
    private readonly HashSet<GameObject> ontEntendu = new HashSet<GameObject>();
    private float depuis, reponse, prochaineVibration, prochaineOreille;
    private bool repond, sortant;
    private IssueDAppel sinon;
    private PersonneAuTelephone enVrai;

    public static string NomDe(FicheContact c, string numero) => c == null ? (string.IsNullOrEmpty(numero) ? "Numéro inconnu" : numero) : Repertoire.Etat(c).connu ? c.nom : c.numero;

    internal void Preparer(Telephone t)
    {
        telephone = t;
        R = ReglagesTelephone.ParDefaut;
        moteur = GetComponent<MoteurDeplacement>();
        EtatTelephone.AvantDEnregistrer += Ecrire;
        EtatTelephone.Charge += Relire;
        Relire();
    }

    private void OnDestroy()
    {
        EtatTelephone.AvantDEnregistrer -= Ecrire;
        EtatTelephone.Charge -= Relire;
        foreach (var p in donnees.prevus) HeureJeu.Annuler(p.rendezVous);
    }

    private void Ecrire() => EtatTelephone.Actuel.Ecrire(Cle, donnees);
    private void Relire()
    {
        foreach (var p in donnees.prevus) HeureJeu.Annuler(p.rendezVous);
        donnees = EtatTelephone.Actuel.Lire<Donnees>(Cle);
        foreach (var p in donnees.prevus.ToArray()) Inscrire(p);
        Manques = 0;
        Change?.Invoke();
    }

    // ------------------------------------------------------------------
    // Appeler
    // ------------------------------------------------------------------

    public bool Appeler(FicheContact c) => c != null && !c.Groupe && Composer(c, c.numero);
    /// <summary>Un numéro tapé au clavier. S'il est à quelqu'un, c'est lui qui répond.</summary>
    public bool Appeler(string numero)
    {
        string n = Chiffres(numero);
        if (n == "") return false;
        foreach (var c in Repertoire.Tous) if (!c.Groupe && Chiffres(c.numero) == n) return Composer(c, c.numero);
        return Composer(null, numero);
    }
    private static string Chiffres(string s) { var b = new System.Text.StringBuilder(); foreach (char c in s ?? "") if (char.IsDigit(c)) b.Append(c); return b.ToString(); }

    private bool Composer(FicheContact c, string numero)
    {
        if (EnCours || !telephone.PorterALOreille()) return false;
        (Contact, Numero, sortant, Duree) = (c, numero, true, 0f);
        ontEntendu.Clear();
        Aller(EtapeDAppel.Compose);
        return true;
    }

    // Chaque contact décide selon sa vie (tableau « Répond-on ? »)
    private void Decider()
    {
        long n = (long)Math.Floor(HeureJeu.Total * 60d); // la minute de jeu : rappeler plus tard peut tout changer
        float a = Hasard.De("appel" + Numero, n), b = Hasard.De("décroche" + Numero, n);
        (repond, sinon) = (false, IssueDAppel.SansReponse);
        if (telephone.Barres == 0) { (sinon, reponse) = (IssueDAppel.SansReseau, 0.4f); return; }
        var vie = Contact == null ? VieDuContact.Absent : Repertoire.Vie(Contact);
        if (vie == VieDuContact.Absent) { (sinon, reponse) = (IssueDAppel.Indisponible, 2.5f); return; }
        float relation = Repertoire.Relation(Contact);
        if (Contact.secours) { (repond, reponse) = (true, 2f); return; }
        if (relation < R.refuseSous || Repertoire.Etat(Contact).bloque) { (sinon, reponse) = (IssueDAppel.RefuseParLui, Mathf.Lerp(2f, 4f, a)); return; }
        bool ami = relation >= 40f;
        (repond, reponse) = vie switch
        {
            VieDuContact.Libre => ami ? (true, Mathf.Lerp(2f, 5f, a)) : (b < 0.7f, Mathf.Lerp(4f, 9f, a)),
            VieDuContact.Travaille => (b < 0.5f, Mathf.Lerp(7f, 12f, a)),
            _ => (b < 0.3f, Mathf.Lerp(8f, 12f, a)),
        };
        if (!repond) { reponse = 12f; return; }
        // Il est tout près : son propre téléphone sonne, il le sort et parle en vrai
        enVrai = PersonneAuTelephone.De(Contact, transform.position);
        if (enVrai != null) { enVrai.Sonner(reponse = Mathf.Max(reponse, 2.6f)); }
    }

    /// <summary>Ce que ce contact ferait maintenant, sans l'appeler (essais).</summary>
    public (bool repond, float delai, IssueDAppel sinon) Essayer(FicheContact c)
    {
        var (avant, numero, r, d, s) = (Contact, Numero, repond, reponse, sinon);
        (Contact, Numero) = (c, c.numero);
        Decider();
        var resultat = (repond, reponse, sinon);
        if (enVrai != null) enVrai.Raccrocher();
        enVrai = null;
        (Contact, Numero, repond, reponse, sinon) = (avant, numero, r, d, s);
        return resultat;
    }
    /// <summary>Il n'a pas répondu (essais).</summary>
    public void EssayerSansReponse(FicheContact c) => Rappeler(c);

    // ------------------------------------------------------------------
    // Recevoir
    // ------------------------------------------------------------------

    /// <summary>Ce contact appelle le joueur, tout de suite. Pendant un combat, il attend 10 s de calme.</summary>
    public void Recevoir(FicheContact c)
    {
        if (c == null || Repertoire.Vie(c) == VieDuContact.Absent || Repertoire.Etat(c).bloque) return;
        if (telephone.Barres == 0 || EnCours) { Rater(c); return; }
        if (!telephone.Notifications.Calme) { attendentLeCalme.Add((c, HeureJeu.Total + 1d)); return; }
        (Contact, Numero, sortant, Duree) = (c, c.numero, false, 0f);
        ontEntendu.Clear();
        prochaineVibration = 0f;
        Aller(EtapeDAppel.Entrant);
        int mode = EtatTelephone.Actuel.reglages.mode, sonnerie = Repertoire.Etat(c).sonnerie;
        if (mode == 0) telephone.HautParleur.Sonner(sonnerie >= 0 ? sonnerie : c.sonnerie, R.dureeDeSonnerie);
        if (mode != 2 && !telephone.Main.MainPrise) telephone.Main.SentirVibrer();
        enVrai = PersonneAuTelephone.De(c, transform.position);
        if (enVrai != null) enVrai.Appeler();
        telephone.MontrerLAppel();
    }

    /// <summary>Ce contact appellera à cette heure du jeu (voir HeureJeu.Total). Sauvegardé. Arrête une attente.</summary>
    public void Programmer(FicheContact c, double quand)
    {
        if (c == null) return;
        var p = new Prevu { contact = c.cle, quand = quand };
        donnees.prevus.Add(p);
        Inscrire(p);
    }

    private void Inscrire(Prevu p)
    {
        var c = Repertoire.Trouver(p.contact);
        p.rendezVous = HeureJeu.Prevoir(p.quand, () => { donnees.prevus.Remove(p); Recevoir(c); }, c != null ? "Appel de " + NomDe(c, "") : null);
    }

    public void Decrocher()
    {
        if (!Entrant) return;
        if (!telephone.PorterALOreille()) return;
        telephone.HautParleur.Arreter();
        Connecter();
    }

    public void Refuser()
    {
        if (!Entrant) return;
        Repertoire.Changer(Contact, R.relationSiRefus);
        Finir(IssueDAppel.RefuseParLeJoueur);
    }

    private void Rater(FicheContact c)
    {
        Noter(c, c.numero, Sorte.Manque, 0f);
        Manques++;
        Repertoire.Changer(c, R.relationSiManque);
        telephone.Notifications.Envoyer("telephone", NomDe(c, ""), "Appel manqué", "recents");
        Termine?.Invoke(c, IssueDAppel.Manque);
        Change?.Invoke();
    }

    /// <summary>Le joueur a vu ses appels manqués.</summary>
    public void VoirLesManques() { if (Manques == 0) return; Manques = 0; Change?.Invoke(); }

    // ------------------------------------------------------------------
    // En ligne
    // ------------------------------------------------------------------

    private void Connecter()
    {
        Aller(EtapeDAppel.EnLigne);
        telephone.HautParleur.Arreter();
        Retenir = false;
        prochaineOreille = 0f;
        if (enVrai != null) enVrai.Parler();
        var vie = Repertoire.Vie(Contact);
        if (vie == VieDuContact.Dort && sortant) Repertoire.Changer(Contact, R.relationSiReveille);
        Dire(Contact.secours ? "Secours, j'écoute." : vie == VieDuContact.Dort ? "Tu as vu l'heure ?" : vie == VieDuContact.Travaille ? "Je travaille, fais vite." : "Allô ?");
        if (Contact.secours && sortant) AppelerLesSecours();
        Connecte?.Invoke(Contact);
    }

    /// <summary>Le contact dit quelque chose au téléphone. Avec peu de réseau, il manque des mots.</summary>
    public void Dire(string phrase, float duree = 0f)
    {
        if (Etape != EtapeDAppel.EnLigne) return;
        SousTitres.Dire(Nom, telephone.Barres <= 2 ? Hacher(phrase, telephone.Barres) : phrase, duree);
    }

    private static string Hacher(string t, int barres)
    {
        var mots = t.Split(' ');
        for (int i = 0; i < mots.Length; i++) if (Hasard.De("haché", t.GetHashCode(), i) < (barres <= 1 ? 0.4f : 0.2f)) mots[i] = "…";
        return string.Join(" ", mots).Replace("… …", "…");
    }

    public void Raccrocher()
    {
        if (Entrant) { Refuser(); return; }
        if (EnCours && Etape != EtapeDAppel.Fin) Finir(IssueDAppel.Raccroche);
    }

    private void Finir(IssueDAppel issue)
    {
        var (c, etait) = (Contact, Etape);
        Issue = issue;
        telephone.HautParleur.Arreter();
        if (enVrai != null) enVrai.Raccrocher();
        enVrai = null;
        if (etait == EtapeDAppel.EnLigne) SousTitres.Effacer();
        if (issue == IssueDAppel.Manque) Rater(c);
        else
        {
            Noter(c, Numero, issue == IssueDAppel.RefuseParLeJoueur ? Sorte.Refuse : sortant ? Sorte.Sortant : Sorte.Entrant, Duree);
            Termine?.Invoke(c, issue);
        }
        if (etait == EtapeDAppel.Entrant) { Aller(EtapeDAppel.Aucune); telephone.AppelFini(false); return; }
        if (issue is IssueDAppel.RefuseParLui or IssueDAppel.SansReponse or IssueDAppel.SansReseau) telephone.HautParleur.Jouer(R.occupe, 0.25f, false);
        else if (issue != IssueDAppel.Indisponible) telephone.HautParleur.Jouer(R.fini, 0.25f, false);
        if (issue == IssueDAppel.Indisponible) SousTitres.Dire("", c == null ? "Ce numéro n'est pas attribué." : "Votre correspondant n'est pas joignable.");
        if (issue == IssueDAppel.SansReponse && sortant) Rappeler(c);
        aParle = etait == EtapeDAppel.EnLigne;
        Aller(EtapeDAppel.Fin);
        telephone.RegarderLaFin();
    }
    private bool aParle;

    // Il n'a pas répondu : dans les deux heures, il rappelle ou il écrit
    private void Rappeler(FicheContact c)
    {
        if (c == null || Repertoire.Relation(c) < 30f) return;
        long n = (long)Math.Floor(HeureJeu.Total);
        if (donnees.prevus.Exists(p => p.contact == c.cle)) return;
        double dans = 0.3d + 1.6d * Hasard.De("rappelle" + c.cle, n);
        if (Repertoire.Vie(c, HeureJeu.Total + dans) == VieDuContact.Libre && Hasard.De("écrit" + c.cle, n) < 0.5f) Programmer(c, HeureJeu.Total + dans);
        else Messagerie.Dire(c, "Tu m'as appelé ?", (float)(dans * 60d));
    }

    private void Noter(FicheContact c, string numero, Sorte sorte, float duree)
    {
        donnees.recents.Insert(0, new Trace { contact = c != null ? c.cle : "", numero = numero, sorte = sorte, quand = HeureJeu.Total, duree = duree });
        if (donnees.recents.Count > 40) donnees.recents.RemoveAt(40);
    }

    // Le blessé le plus grave autour de lui sera soigné, comme prévu dans ZONES_DU_CORPS.md
    private void AppelerLesSecours()
    {
        EtatBlesse pire = null;
        foreach (var c in CorpsPNJ.Tous)
            if (c != null && c.TryGetComponent<EtatBlesse>(out var e) && e.HorsDeCombat && e.EstVivant && (c.transform.position - transform.position).sqrMagnitude < 625f && (pire == null || e.Actuel > pire.Actuel)) pire = e;
        SecoursAppeles?.Invoke(pire != null ? pire.transform.position : transform.position, pire);
        if (pire == null) return;
        LaRue.AppelerLesSecours(pire, gameObject);
        HeureJeu.Prevoir(HeureJeu.Total + R.arriveeDesSecours / 60d, () => { if (pire != null && pire.EstVivant) pire.RecevoirDesSoins(null); });
    }

    private void Aller(EtapeDAppel e) { Etape = e; depuis = 0f; Change?.Invoke(); }

    private void Update()
    {
        if (attendentLeCalme.Count > 0 && !EnCours)
        {
            var (qui, limite) = attendentLeCalme[0];
            if (HeureJeu.Total > limite) { attendentLeCalme.RemoveAt(0); Rater(qui); }
            else if (telephone.Notifications.Calme) { attendentLeCalme.RemoveAt(0); Recevoir(qui); }
        }
        if (!EnCours) return;
        depuis += Time.deltaTime;
        // Un coup, une chute, une visée : le téléphone n'est plus à l'oreille
        if (Etape is EtapeDAppel.Compose or EtapeDAppel.Sonne or EtapeDAppel.EnLigne && !telephone.EnAppel) { Finir(IssueDAppel.Coupe); return; }
        switch (Etape)
        {
            case EtapeDAppel.Compose: if (depuis >= R.composer) { Aller(EtapeDAppel.Sonne); Decider(); } break;
            case EtapeDAppel.Sonne:
                if (sinon != IssueDAppel.SansReseau && !(sinon == IssueDAppel.Indisponible && depuis < 1f)) telephone.HautParleur.Boucler(R.sonne, 0.22f);
                if (depuis < reponse) break;
                if (repond) Connecter(); else Finir(sinon);
                break;
            case EtapeDAppel.EnLigne:
                Duree += Time.deltaTime;
                if (telephone.Barres == 0) { Finir(IssueDAppel.Coupe); break; }
                Oreilles();
                if (!Retenir && depuis > R.ligneSansDialogue) Finir(IssueDAppel.Raccroche);
                break;
            case EtapeDAppel.Entrant:
                if (EtatTelephone.Actuel.reglages.mode == 1 && depuis >= prochaineVibration) { prochaineVibration = depuis + 1.6f; telephone.HautParleur.Vibrer(1); }
                if (depuis >= R.dureeDeSonnerie) Finir(IssueDAppel.Manque);
                break;
            case EtapeDAppel.Fin:
                // Il regarde l'écran, puis il range. Personne n'a répondu : il le garde en main.
                if (depuis >= R.finDAppel + R.changerDeTenue) { Aller(EtapeDAppel.Aucune); telephone.AppelFini(aParle); }
                break;
        }
    }

    // Les gens proches entendent, à 5 m, ou à 2 m s'il parle bas, accroupi
    private void Oreilles()
    {
        if (depuis < prochaineOreille) return;
        prochaineOreille = depuis + 0.5f;
        float portee = moteur.EstAccroupi ? R.voixBasse : R.voix;
        foreach (var c in CorpsPNJ.Tous)
        {
            if (c == null || c.gameObject == gameObject || enVrai != null && c.gameObject == enVrai.gameObject || (c.transform.position - transform.position).sqrMagnitude > portee * portee) continue;
            if (c.TryGetComponent<EtatBlesse>(out var e) && !e.Conscient || !ontEntendu.Add(c.gameObject)) continue;
            c.Regard.Attirer(3, transform.position + Vector3.up * 1.6f, 1.2f);
            Ecoute?.Invoke(c.gameObject, Contact);
        }
    }
}
