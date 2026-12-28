using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>« On te reconnaît » (docs/LA_RUE_REAGIT.md, partie 5) : familiarité, saluts à pied, réponses, respect et peur.</summary>
public static class EssaisHabitants
{
    private const string G = "Habitants";
    private static Vector3 Rue => SceneEssai.RueDesHabitants;
    private static string Q => Quartier.De(Rue);

    internal static Reconnaissance Qui(string cle) => Reconnaissance.Tous.FirstOrDefault(r => r.Cle == cle);
    private static Reconnaissance Moncef => Qui("epicier_moncef");
    private static Reconnaissance Walid => Qui("serveur_walid");
    private static Reconnaissance Salah => Qui("pecheur_salah");

    /// <summary>Une rue neuve, à midi. Les autres habitants sont mis de côté, pour n'en regarder qu'un.</summary>
    internal static async Awaitable Preparer(Banc b, Reconnaissance seul, float familiarite, float respect = 0f, float peur = 0f)
    {
        GensDEssai.Vider();
        ApparenceDuJoueur.Oublier();
        HeureJeu.Regler(HeureJeu.Jour, 12f);
        foreach (var r in autres) if (r != null) r.gameObject.SetActive(true);
        autres.Clear();
        await b.Placer(Rue + new Vector3(0f, 0.05f, -40f));
        Affrontement.Oublier();
        if (seul != null) foreach (var r in Reconnaissance.Tous.ToArray()) if (r != seul) { autres.Add(r); r.gameObject.SetActive(false); }
        Reconnaissance.OublierLaRue();
        if (seul != null) Valeur(seul, familiarite);
        LaRue.Ajouter(Q, respect, peur);
    }
    private static readonly List<Reconnaissance> autres = new List<Reconnaissance>();
    internal static void Tous() { foreach (var r in autres) if (r != null) r.gameObject.SetActive(true); autres.Clear(); ApparenceDuJoueur.Oublier(); LaRue.Oublier(); }

    internal static void Valeur(Reconnaissance r, float v) { var l = r.Lien; (l.valeur, l.sommet, l.ignores, l.boude, l.absence) = (v, v, 0, false, 0); }

    // Devant lui, à cette distance, tourné vers lui
    internal static async Awaitable Devant(Banc b, Reconnaissance r, float loin, float cote = 0f)
    {
        Vector3 p = r.transform.position + r.transform.forward * loin + r.transform.right * cote;
        p.y = 0.2f;
        Vector3 d = r.transform.position - p;
        await b.Placer(p, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
    }

    [Essai(G, 700)]
    public static async Awaitable LesTableaux(Banc b)
    {
        await b.Image();
        b.Egal("14 : inconnu", Familiarite.Niveau(14f), NiveauDeLien.Inconnu);
        b.Egal("15 : une tête connue", Familiarite.Niveau(15f), NiveauDeLien.TeteConnue);
        b.Egal("40 : quelqu'un du quartier", Familiarite.Niveau(40f), NiveauDeLien.DuQuartier);
        b.Egal("70 : un proche", Familiarite.Niveau(70f), NiveauDeLien.Proche);
        b.Egal("40 : reconnu à 12 m", Familiarite.Distance(40f), 12f, 0.01f);
        b.Egal("100 : reconnu à 24 m", Familiarite.Distance(100f), 24f, 0.01f);
        b.Egal("Voiture connue : 10 m de plus", Familiarite.Distance(40f, true), 22f, 0.01f);
        b.Egal("La nuit : la moitié", Familiarite.Distance(40f, false, true), 6f, 0.01f);
        var n = NiveauDeLien.DuQuartier;
        b.Egal("Respecté : grand salut", Reconnaissance.Choisir(n, 20f, 0f), Maniere.GrandSalut);
        b.Egal("Respecté et craint : rapide et poli", Reconnaissance.Choisir(n, 20f, 50f), Maniere.Poli);
        b.Egal("Neutre : signe de la main", Reconnaissance.Choisir(n, 0f, 49f), Maniere.Signe);
        b.Egal("Craint : les yeux baissés", Reconnaissance.Choisir(n, -19f, 50f), Maniere.YeuxBaisses);
        b.Egal("Mal vu : il détourne la tête", Reconnaissance.Choisir(n, -20f, 0f), Maniere.SeDetourne);
        b.Egal("Mal vu et craint : il rentre", Reconnaissance.Choisir(n, -20f, 50f), Maniere.Rentre);
        b.Egal("Un inconnu ne salue pas", Reconnaissance.Choisir(NiveauDeLien.Inconnu, 80f, 0f), Maniere.Regard);
        b.Vrai("Les trois habitants sont là", Moncef != null && Walid != null && Salah != null);
        // L'autre côté de la médaille
        Valeur(Moncef, 40f); Valeur(Walid, 39f);
        b.Vrai("À 40, 55 de certitude suffisent pour nommer le joueur", Familiarite.PeutNommer(new Temoin { qui = Moncef.gameObject, certitude = 55f }) && !Familiarite.PeutNommer(new Temoin { qui = Moncef.gameObject, certitude = 54f }));
        b.Vrai("Sinon, il en faut 70", Familiarite.PeutNommer(new Temoin { qui = Walid.gameObject, certitude = 70f }) && !Familiarite.PeutNommer(new Temoin { qui = Walid.gameObject, certitude = 69f }));
        // Un moment fort, un service, et la moitié du plus haut niveau
        var l = Familiarite.De("essai");
        Familiarite.RendreService("essai"); Familiarite.MomentFort("essai");
        b.Egal("Service et moment fort", l.valeur, 18f, 0.01f);
        Familiarite.Ajouter(l, 42f); Familiarite.Ajouter(l, -100f);
        b.Egal("Jamais sous la moitié de son plus haut niveau", l.valeur, 30f, 0.01f);
    }

    [Essai(G, 701)]
    public static async Awaitable SeptJours(Banc b)
    {
        await Preparer(b, Walid, 0f);
        Portefeuille.RecevoirDesEspeces(20 * Portefeuille.Dinar);
        long avant = Portefeuille.Especes;
        float sixieme = 0f;
        for (int jour = 1; jour <= 7; jour++)
        {
            await Devant(b, Walid, 1.8f);
            await b.Attendre(0.4f);
            await b.Taper(Key.G);
            await b.Attendre(1.2f);
            await b.Taper(Key.E);
            await b.Attendre(0.4f);
            if (jour == 6) sixieme = Walid.Lien.valeur;
            if (jour < 7) { await b.Placer(Rue + new Vector3(0f, 0.05f, -40f)); HeureJeu.Avancer(24d); }
        }
        b.Vrai("Sept jours à passer, saluer et acheter : quelqu'un du quartier", Walid.Niveau == NiveauDeLien.DuQuartier && sixieme < 40f, $"{sixieme:0} au sixième jour, {Walid.Lien.valeur:0} au septième");
        b.Egal("Sept cafés payés", avant - Portefeuille.Especes, 7L * Portefeuille.Dinar);
        await b.Taper(Key.E);
        await b.Attendre(0.3f);
        b.Egal("Un deuxième café le même jour ne compte pas", Walid.Lien.valeur, 42f, 0.01f);
        // Il l'oublie peu à peu
        await b.Placer(Rue + new Vector3(0f, 0.05f, -40f));
        for (int j = 0; j < 4; j++) HeureJeu.Avancer(24d);
        b.Egal("Quatre jours sans le voir : rien ne change", Walid.Lien.valeur, 42f, 0.01f);
        for (int j = 0; j < 3; j++) HeureJeu.Avancer(24d);
        b.Egal("Puis -1 par jour", Walid.Lien.valeur, 39f, 0.01f);
        HeureJeu.Regler(HeureJeu.Jour, 12f);
        Valeur(Walid, 50f); Walid.Lien.absence = 0;
        await Devant(b, Walid, 5f);
        await b.Attendre(0.6f);
        b.Vrai("Il remarque l'absence", Walid.DernierePhrase.Contains("passé où") || Walid.DernierePhrase.Contains("des jours"), Walid.DernierePhrase);
        Tous();
    }

    // Le joueur marche vers lui : à quelle distance l'habitant réagit-il ?
    private static async Awaitable<float> Approche(Banc b, Reconnaissance r, float depuis, float jusque)
    {
        float vu = -1f;
        void Note(Reconnaissance x, Maniere m) { if (x == r && vu < 0f) vu = Vector3.Distance(b.Joueur.GetComponent<Squelette>().Tete.position, r.transform.position + Vector3.up * 1.6f); }
        await Devant(b, r, depuis);
        Reconnaissance.Accueille += Note;
        for (float t = 0f; t < 12f && vu < 0f; t += Time.deltaTime) { if (Vector3.Distance(b.Pos, r.transform.position) < jusque) break; b.Appuyer(Key.W); await b.Image(); }
        Reconnaissance.Accueille -= Note;
        b.ToutRelacher();
        return vu;
    }

    [Essai(G, 702)]
    public static async Awaitable ADistance(Banc b)
    {
        await Preparer(b, Salah, 40f);
        float d = await Approche(b, Salah, 16f, 3f);
        b.Egal("À 40, il le reconnaît à 12 m", d, 12f, 0.7f);
        await Preparer(b, Salah, 20f);
        d = await Approche(b, Salah, 13f, 3f);
        b.Egal("À 20, à 8 m", d, 8f, 0.7f);
        b.Egal("Une tête connue : un signe de tête", Salah.DerniereManiere, Maniere.SigneDeTete);
        await Preparer(b, Salah, 40f);
        HeureJeu.Regler(HeureJeu.Jour, 23f);
        d = await Approche(b, Salah, 10f, 2f);
        b.Egal("La nuit, à 6 m", d, 6f, 0.7f);
        await Preparer(b, Salah, 100f);
        ApparenceDuJoueur.VisageCache = true;
        d = await Approche(b, Salah, 9f, 2f);
        b.Vrai("Cagoule : il ne salue pas", d < 0f, d);
        await b.Taper(Key.G);
        await b.Attendre(0.5f);
        b.Vrai("Même si le joueur le salue", !Salah.Gestes.EnCours && Salah.Lien.valeur == 100f);
        // Une autre tenue : il regarde deux fois
        await Preparer(b, Salah, 45f);
        Salah.Lien.tenue = "une autre tenue";
        await Devant(b, Salah, 7f);
        float hesite = await b.Jusqua(() => Salah.Actuelle == Reconnaissance.Phase.Hesite, 2f), salue = await b.Jusqua(() => Salah.AttendUneReponse, 3f);
        b.Vrai("Autre tenue : il salue avec une seconde de retard", hesite >= 0f && salue is > 0.85f and < 1.15f, salue);
        // Pas de salut à travers un mur
        await Preparer(b, Moncef, 60f);
        await b.Placer(Rue + new Vector3(-12f, 0.2f, 17f), 180f);
        await b.Attendre(1f);
        b.Vrai("Derrière un mur : il ne le voit pas", !Moncef.AttendUneReponse && !Moncef.Gestes.EnCours);
        Tous();
    }

    [Essai(G, 703)]
    public static async Awaitable RepondreOuIgnorer(Banc b)
    {
        await Preparer(b, Walid, 50f);
        await Devant(b, Walid, 6f);
        await b.Jusqua(() => Walid.AttendUneReponse, 2f);
        b.Vrai("Il lève la main et dit le nom du joueur", Walid.Gestes.Actuel == GesteDeRue.MainLevee && Walid.DerniereManiere == Maniere.Signe && Walid.DernierePhrase.ToLower().Contains("champion") || Walid.DernierePhrase.StartsWith("Bonjour"), Walid.DernierePhrase);
        await b.Attendre(0.6f); await b.FinImage();
        var s = Walid.Corps.Squelette;
        float haut = s.Bras[1].bas.position.y - s.Bras[1].haut.position.y;
        b.Vrai("Sa main est à la hauteur de l'épaule", haut > -0.02f, haut);
        await b.Taper(Key.G);
        await b.Image(2);
        b.Vrai("Le joueur répond avec G", !Walid.AttendUneReponse && b.Joueur.GetComponent<GesteSocial>().EnCours);
        b.Egal("+2", Walid.Lien.valeur, 53f, 0.01f); // +1 vu, +2 répondu
        // Ignoré une fois, puis trois, puis six
        await Preparer(b, Walid, 60f);
        int saluts = 0;
        float salue = 0f;
        void Compter(Reconnaissance r, Maniere m) { saluts++; salue = Time.time; }
        Reconnaissance.Accueille += Compter;
        var gestes = new List<GesteDeRue>();
        Walid.Gestes.Commence += gestes.Add;
        string grosseTete = "";
        float apresTrois = 0f;
        for (int i = 1; i <= 6; i++)
        {
            Reconnaissance.OublierLaRue();
            await Devant(b, Walid, 6f);
            await b.Jusqua(() => Walid.AttendUneReponse, 2f);
            await b.Jusqua(() => !Walid.AttendUneReponse, 6f);
            if (i == 1) { b.Egal("Il attend 4 s", Time.time - salue, 4f, 0.05f); b.Egal("Ignoré une fois : il hausse les épaules", gestes[^1], GesteDeRue.HausserLesEpaules); }
            if (i == 3) { grosseTete = Walid.DernierePhrase; apresTrois = Walid.Lien.valeur; }
            await b.Attendre(0.3f);
        }
        b.Vrai("Trois fois : il le dit", grosseTete.Contains("grosse tête") || grosseTete.Contains("je te parle"), grosseTete);
        b.Egal("Trois fois : -5", apresTrois, 55f, 0.01f); // déjà vu aujourd'hui : 60 - 5
        b.Vrai("Six saluts", saluts == 6 && Walid.Lien.boude, saluts);
        Reconnaissance.OublierLaRue();
        await b.Placer(Rue + new Vector3(0f, 0.05f, -40f));
        await Devant(b, Walid, 6f);
        await b.Attendre(2f);
        b.Vrai("Après six, il ne salue plus", saluts == 6 && !Walid.AttendUneReponse, saluts);
        await b.Taper(Key.G);
        await b.Attendre(0.3f);
        b.Vrai("Le joueur salue le premier : il répond", !Walid.Lien.boude && Walid.Gestes.EnCours);
        await b.Placer(Rue + new Vector3(0f, 0.05f, -40f));
        Reconnaissance.OublierLaRue();
        await Devant(b, Walid, 6f);
        await b.Attendre(1f);
        b.Vrai("Et il recommence à saluer", saluts == 7, saluts);
        Reconnaissance.Accueille -= Compter;
        Tous();
    }

    [Essai(G, 704)]
    public static async Awaitable RespectEtPeur(Banc b)
    {
        await Preparer(b, Moncef, 60f, -40f);
        await Devant(b, Moncef, 5f);
        await b.Jusqua(() => Moncef.Gestes.EnCours, 2f);
        await b.Attendre(0.9f); await b.FinImage();
        var s = Moncef.Corps.Squelette;
        Vector3 nez = s.Tete.rotation * Quaternion.Inverse(s.ReposTete) * Vector3.forward, vers = b.Pos - Moncef.transform.position;
        float a = Vector3.Angle(Vector3.ProjectOnPlane(nez, Vector3.up), Vector3.ProjectOnPlane(vers, Vector3.up));
        b.Vrai("Respect de -40 : l'épicier qui le connaît détourne la tête", Moncef.DerniereManiere == Maniere.SeDetourne && a > 50f, a);
        b.Cliche("rue_detourne", Moncef.transform.position + Moncef.transform.forward * 2.2f + Vector3.up * 1.6f, Moncef.transform.position + Vector3.up * 1.45f, 34f);
        await Preparer(b, Moncef, 60f, -40f, 60f);
        await Devant(b, Moncef, 5f);
        Vector3 avant = Moncef.transform.position;
        await b.Attendre(7f);
        b.Vrai("Craint aussi : il rentre dans sa boutique, sans un mot", Moncef.DerniereManiere == Maniere.Rentre && Moncef.transform.position.z - avant.z > 2.5f, Moncef.transform.position.z - avant.z);
        await b.Placer(Rue + new Vector3(25f, 0.05f, -60f));
        float retour = await b.Jusqua(() => Vector3.Distance(Moncef.transform.position, avant) < 0.8f, 40f);
        b.Vrai("Puis il revient à son poste", retour >= 0f, retour);
        await Preparer(b, Moncef, 60f, 0f, 60f);
        await Devant(b, Moncef, 5f);
        await b.Attendre(1f);
        b.Vrai("Seulement craint : les yeux baissés, sans attendre de réponse", Moncef.DerniereManiere == Maniere.YeuxBaisses && !Moncef.AttendUneReponse);
        await Preparer(b, Moncef, 60f, 30f);
        await Devant(b, Moncef, 3f);
        await b.Attendre(0.9f);
        b.Vrai("Respecté : grand salut, la main sur le cœur de près", Moncef.DerniereManiere == Maniere.GrandSalut && Moncef.Gestes.Actuel == GesteDeRue.MainSurLeCoeur);
        await b.FinImage();
        s = Moncef.Corps.Squelette;
        float main = Vector3.Distance(Moncef.Corps.Mains.PaumeReelle(1), s.Colonne[^1].position);
        b.Vrai("Sa paume est sur sa poitrine", main < 0.26f, main);
        Tous();
    }

    [Essai(G, 705)]
    public static async Awaitable PasTrop(Banc b)
    {
        await Preparer(b, null, 0f);
        foreach (var r in Reconnaissance.Tous) Valeur(r, 60f);
        var quand = new List<float>();
        void Noter(Reconnaissance r, Maniere m) => quand.Add(Time.time);
        Reconnaissance.Accueille += Noter;
        await b.Placer(Rue + new Vector3(0f, 0.05f, -3f));
        await b.Attendre(17f);
        float ecart = quand.Count > 1 ? Enumerable.Range(1, quand.Count - 1).Min(i => quand[i] - quand[i - 1]) : 0f;
        b.Vrai("Trois habitants dans la même rue : un salut toutes les 8 s", quand.Count == 3 && ecart >= 7.9f, $"{quand.Count} saluts, {ecart:0.0} s au moins");
        await b.Attendre(9f);
        b.Vrai("Pas deux fois la même personne en 10 minutes", quand.Count == 3, quand.Count);
        // Ni en combat, ni en courant
        await Preparer(b, Walid, 60f);
        quand.Clear();
        Affrontement.Signaler();
        await Devant(b, Walid, 6f);
        Affrontement.Signaler();
        await b.Attendre(1f);
        b.Vrai("Aucun salut en combat", quand.Count == 0, quand.Count);
        await Preparer(b, Walid, 60f);
        quand.Clear();
        await b.Placer(Walid.transform.position + new Vector3(-14f, 0f, -6f), 90f);
        b.Appuyer(Key.LeftShift, Key.W);
        await b.Jusqua(() => b.Joueur.IsSprinting, 2f);
        int avant = quand.Count;
        for (float t = 0f; t < 3f && b.Joueur.IsSprinting; t += Time.deltaTime) await b.Image();
        b.ToutRelacher();
        b.Vrai("Aucun salut quand le joueur sprinte", quand.Count == avant, quand.Count - avant);
        Reconnaissance.Accueille -= Noter;
        Tous();
    }

    [Essai(G, 706)]
    public static async Awaitable UnProche(Banc b)
    {
        await Preparer(b, Salah, 80f, 30f);
        await Devant(b, Salah, 14f);
        await b.Jusqua(() => Salah.AttendUneReponse, 2f);
        b.Vrai("Il l'appelle de loin, le bras en l'air", Salah.Gestes.Actuel == GesteDeRue.Appeler, Salah.DernierePhrase);
        await b.Attendre(0.7f); await b.FinImage();
        var s = Salah.Corps.Squelette;
        b.Vrai("La main plus haut que la tête", s.Bras[1].bas.position.y > s.Tete.position.y + 0.05f, s.Bras[1].bas.position.y - s.Tete.position.y);
        await b.Taper(Key.G);
        float arrive = await b.Jusqua(() => Salah.Actuelle == Reconnaissance.Phase.Discute, 20f);
        b.Vrai("Il traverse la rue et vient lui parler", arrive > 0f && Vector3.Distance(Salah.transform.position, b.Pos) < 2.2f, arrive);
        await b.Attendre(1.5f);
        b.Vrai("Il parle", Salah.DernierePhrase != "", Salah.DernierePhrase);
        b.Egal("Parler compte : +1, +2, +3", Salah.Lien.valeur, 86f, 0.01f);
        await b.Attendre(8f);
        b.Egal("Il le retient", Salah.Actuelle, Reconnaissance.Phase.Discute);
        b.Appuyer(Key.S);
        await b.Jusqua(() => Salah.Actuelle != Reconnaissance.Phase.Discute, 8f);
        b.ToutRelacher();
        b.Egal("Le joueur s'en va : il le laisse", Salah.Actuelle, Reconnaissance.Phase.Tranquille);
        Tous();
    }

    [Essai(G, 707)]
    public static async Awaitable EntreEuxEtSauvegarde(Banc b)
    {
        await Preparer(b, null, 0f);
        int avant = Reconnaissance.SalutsEntreEux;
        // Un ami passe devant l'épicier
        var c = GensDEssai.Creer(Moncef.transform.position + new Vector3(0.4f, 0.1f, -3.5f), 0f, "Voisin");
        for (int n = 1; n < 200; n++) { FichePNJ.De(c.gameObject).NombrePersonnel = n; if (FichePNJ.De(c.gameObject).Hasard(80) < 0.3f) break; }
        await b.Attendre(2f);
        b.Vrai("Les habitants se saluent aussi entre eux", Reconnaissance.SalutsEntreEux > avant, Reconnaissance.SalutsEntreEux - avant);
        avant = Reconnaissance.SalutsEntreEux;
        await b.Attendre(3f);
        b.Egal("Une seule fois", Reconnaissance.SalutsEntreEux, avant);
        // Tout revient après un rechargement
        var l = Walid.Lien;
        Valeur(Walid, 47f);
        (l.ignores, l.absence, l.tenue) = (2, 3, "veste");
        for (int i = 0; i < 5; i++) { Familiarite.VoirLaVoiture(l, "v1"); HeureJeu.Avancer(24d); Familiarite.Voir(l); }
        float v = l.valeur; int heure = Familiarite.Habitude(l);
        b.Vrai("Cinq jours dans la même voiture : il la connaît", Familiarite.ConnaitLaVoiture(l, "v1") && !Familiarite.ConnaitLaVoiture(l, "v2"));
        b.Vrai("Il sait à quelle heure le joueur passe", heure >= 0, heure);
        LaRue.Ajouter(Q, -30f, 0f);
        b.Egal("Et le dit à un rival s'il ne l'aime pas", Familiarite.DemanderSesHabitudes(Q), heure);
        EtatTelephone.Enregistrer();
        l.valeur = 3f;
        EtatTelephone.Charger();
        var r = Walid.Lien;
        b.Vrai("Familiarité identique après un rechargement", r != l && r.valeur == v && r.sommet == v && r.ignores == 2 && r.absence == 3 && r.tenue == "veste" && Familiarite.ConnaitLaVoiture(r, "v1") && Familiarite.Habitude(r) == heure, $"{r.valeur} et {v}");
        Tous();
    }

    [Essai("PhotosRue", 790)]
    public static async Awaitable PhotosDesGestes(Banc b)
    {
        await Preparer(b, Moncef, 60f);
        await b.Placer(Moncef.transform.position + Moncef.transform.forward * 9f, 0f);
        ApparenceDuJoueur.VisageCache = true;
        b.OuvrirPlanche(360, 480, 7, 3);
        foreach (var r in autres) r.gameObject.SetActive(true);
        foreach (var q in new[] { Moncef, Walid, Salah })
            foreach (var g in new[] { GesteDeRue.Aucun, GesteDeRue.SigneDeTete, GesteDeRue.MainLevee, GesteDeRue.MainSurLeCoeur, GesteDeRue.Appeler, GesteDeRue.BaisserLesYeux, GesteDeRue.HausserLesEpaules })
            {
                Vector3 oeil = q.transform.position + q.transform.forward * 2.9f + q.transform.right * 0.7f + Vector3.up * 1.6f;
                q.Gestes.Jouer(g, () => oeil);
                await b.Attendre(g == GesteDeRue.SigneDeTete ? 0.42f : 0.6f); await b.FinImage();
                b.PhotoMonde(oeil, q.transform.position + Vector3.up * 1.25f, 36f);
                await b.Attendre(1.2f); q.Gestes.Arreter(); await b.Attendre(0.4f);
            }
        b.FermerPlanche("rue_gestes");
        b.Cliche("rue_ensemble", Rue + new Vector3(-6f, 3.2f, -8f), Rue + new Vector3(0f, 1.2f, 6f), 62f, 1280, 640);
        Tous();
    }
}
