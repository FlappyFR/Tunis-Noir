using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Klaxon et Horoscope (docs/TELEPHONE.md, parties 11 et 15).</summary>
public static class EssaisKlaxonHoroscope
{
    private const string K = "Klaxon", H = "Horoscope";

    // Un joueur simulé : il réagit en 0,27 s environ, et l'écran se dessine à tant d'images par seconde
    private static (double manches, double duree) Simuler(int images, int parties, double reaction, double ecart)
    {
        double manches = 0d, duree = 0d, pas = 1d / images;
        for (int g = 0; g < parties; g++)
        {
            var jeu = new JeuKlaxon(1000 + g);
            var r = new System.Random(77 + g);
            double t = r.NextDouble() * pas, appui = double.PositiveInfinity;
            jeu.Change += e => { if (e == JeuKlaxon.Etape.Vert) appui = t + reaction + ecart * (r.NextDouble() * 2d - 1d); };
            jeu.Commencer(t);
            double debut = t;
            while (jeu.Actuelle != JeuKlaxon.Etape.Fini && t - debut < 300d)
            {
                t += pas;
                // L'appui est lu au début de l'image, avec son moment exact
                if (appui <= t) { double q = appui; appui = double.PositiveInfinity; jeu.Klaxonner(q); }
                jeu.Avancer(t);
            }
            manches += jeu.Manches; duree = System.Math.Max(duree, t - debut);
        }
        return (manches / parties, duree);
    }

    [Essai(K, 500)]
    public static async Awaitable ReglesDuKlaxon(Banc b)
    {
        b.Vrai("0,60 s au début, 0,29 après 10 manches, 0,18 dès 17", Mathf.Abs(JeuKlaxon.Fenetre(0) - 0.6f) < 0.001f && Mathf.Abs(JeuKlaxon.Fenetre(10) - 0.29f) < 0.005f && JeuKlaxon.Fenetre(16) > 0.18f && JeuKlaxon.Fenetre(17) == 0.18f);
        var a = Simuler(30, 300, 0.27, 0.06); await b.Image();
        var c = Simuler(60, 300, 0.27, 0.06); await b.Image();
        var d = Simuler(120, 300, 0.27, 0.06); await b.Image();
        b.Vrai("même difficulté à 30, 60 et 120 images par seconde", Mathf.Abs((float)(a.manches - d.manches)) < 0.35f && Mathf.Abs((float)(c.manches - d.manches)) < 0.35f, $"{a.manches:0.00}, {c.manches:0.00}, {d.manches:0.00} manches");
        var parfait = Simuler(60, 20, 0.1, 0.02);
        b.Vrai("un joueur parfait finit quand même en moins de 2 minutes", parfait.duree < 120d, $"{parfait.duree:0} s, {parfait.manches:0} manches");
        // Avant le vert : jamais une victoire
        int gagnees = 0, perdues = 0;
        for (int g = 0; g < 500; g++)
        {
            var jeu = new JeuKlaxon(g);
            jeu.Commencer(0d);
            double t = 0d, quand = 0.02d + g * 0.0045d;
            while (jeu.Actuelle == JeuKlaxon.Etape.Rouge && t < quand) { t += 1d / 60d; jeu.Avancer(t); }
            if (jeu.Actuelle != JeuKlaxon.Etape.Rouge) { jeu.Klaxonner(jeu.Depuis - 0.001d); }
            else jeu.Klaxonner(quand);
            if (jeu.Manches > 0) gagnees++; else if (jeu.Vies == 2) perdues++;
        }
        b.Vrai("klaxonner avant le vert ne gagne jamais", gagnees == 0 && perdues == 500, $"{perdues} vies perdues sur 500");
        // Les pièges : à partir de la 4e manche, tous finissent par venir, et le vert attend qu'ils soient passés
        var vus = new HashSet<JeuKlaxon.Piege>(); bool tot = false, pendant = false;
        for (int g = 0; g < 60; g++)
        {
            var jeu = new JeuKlaxon(g);
            double t = 0d, appui = double.PositiveInfinity;
            jeu.PiegeTendu += x => { vus.Add(x); tot |= jeu.Manches < 3; };
            jeu.Change += e => { if (e != JeuKlaxon.Etape.Vert) return; appui = t + 0.15d; pendant |= jeu.PiegeActuel != JeuKlaxon.Piege.Aucun && t - jeu.PiegeDepuis < JeuKlaxon.Duree(jeu.PiegeActuel); };
            jeu.Commencer(0d);
            while (jeu.Actuelle != JeuKlaxon.Etape.Fini && t < 60d) { t += 1d / 60d; if (appui <= t) { double q = appui; appui = double.PositiveInfinity; jeu.Klaxonner(q); } jeu.Avancer(t); }
        }
        b.Vrai("cinq pièges, jamais avant la 4e manche, jamais pendant le vert", vus.Count == 5 && !tot && !pendant, string.Join(", ", vus));
    }

    [Essai(K, 501)]
    public static async Awaitable JouerAuKlaxon(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        EtatTelephone.Actuel.reglages.mode = 0;
        var voisin = GensDEssai.Creer(b.Pos + b.Joueur.transform.right * 3.5f, b.Yaw, "Voisin");
        await b.Attendre(0.3f);
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f);
        t.Ouvrir("klaxon"); await b.Attendre(0.4f);
        var app = t.Trouver<ApplicationKlaxon>();
        await EssaisEcranTelephone.Copier(b, t, "klaxon_accueil");
        await b.Taper(Key.UpArrow); await b.Attendre(0.15f);
        // Le jeu compte en temps réel et l'essai tourne plus vite : les attentes sont larges
        float debut = Time.time;
        await b.Taper(Key.Enter);
        await b.Jusqua(() => app.Jeu != null && app.Jeu.Actuelle == JeuKlaxon.Etape.Rouge, 40f);
        b.Vrai("une partie démarre en moins d'une seconde", app.Jeu != null && Time.time - debut < 1f, $"{Time.time - debut:0.00} s");
        await b.Attendre(0.5f);
        await EssaisEcranTelephone.Copier(b, t, "klaxon_rouge");
        for (int i = 0; i < 2; i++)
        {
            await b.Jusqua(() => app.Jeu.Actuelle == JeuKlaxon.Etape.Vert, 40f);
            double vert = Time.realtimeSinceStartupAsDouble; // les réflexes se mesurent en temps réel, l'essai tourne plus vite
            await b.Jusqua(() => Time.realtimeSinceStartupAsDouble - vert > 0.2d, 6f);
            await b.Taper(Key.Enter);
            if (i == 0) { await b.Attendre(0.12f); b.Ecran("klaxon_ecran"); await EssaisEcranTelephone.Copier(b, t, "klaxon_gagne"); }
            await b.Jusqua(() => app.Jeu.Actuelle == JeuKlaxon.Etape.Rouge, 40f);
        }
        b.Vrai("deux manches gagnées à la touche Entrée", app.Jeu.Manches == 2 && app.Jeu.Vies == 3, $"{app.Jeu.Manches} manches, dernière en {app.Jeu.Reaction * 1000d:0} ms");
        Vector3 regard = voisin.Squelette.Tete.forward; float vers = Vector3.Angle(Vector3.ProjectOnPlane(regard, Vector3.up), b.Pos - voisin.transform.position);
        await b.Attendre(0.3f);
        await b.Taper(Key.Enter); await b.Attendre(0.35f);
        b.Vrai("trop tôt : une vie en moins", app.Jeu.Vies == 2 && app.Jeu.Actuelle == JeuKlaxon.Etape.TropTot);
        await EssaisEcranTelephone.Copier(b, t, "klaxon_trop_tot");
        float apres = 180f;
        for (int i = 0; i < 12; i++) { await b.Attendre(0.1f); apres = Mathf.Min(apres, Vector3.Angle(Vector3.ProjectOnPlane(voisin.Squelette.Tete.forward, Vector3.up), b.Pos - voisin.transform.position)); }
        b.Vrai("à moins de 5 m, on se retourne", apres < 45f, $"{vers:0}° puis {apres:0}°");
        // Rangé : pause
        await b.Jusqua(() => app.Jeu.Actuelle == JeuKlaxon.Etape.Rouge, 40f);
        t.Ranger(); await b.Attendre(5f);
        b.Vrai("rangé : la partie attend", app.Jeu.EnPause && app.Jeu.Vies == 2 && app.Jeu.Manches == 2);
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f); await b.Attendre(0.2f);
        b.Vrai("ressorti : elle reprend, manche recommencée", !app.Jeu.EnPause && app.Jeu.Actuelle == JeuKlaxon.Etape.Rouge);
        // Il laisse passer deux verts : fini
        await b.Jusqua(() => app.Jeu.Actuelle == JeuKlaxon.Etape.TropTard, 40f); await b.Attendre(0.3f);
        await EssaisEcranTelephone.Copier(b, t, "klaxon_trop_tard");
        await b.Jusqua(() => app.Jeu.Actuelle == JeuKlaxon.Etape.Fini, 40f); await b.Attendre(0.4f);
        b.Vrai("trois vies perdues : la partie est finie, le record est gardé", app.Jeu.Actuelle == JeuKlaxon.Etape.Fini && app.MonRecord >= 2 && app.Contacts.Count == 3, $"record {app.MonRecord}");
        await EssaisEcranTelephone.Copier(b, t, "klaxon_fini");
        t.RangerTout(true); GensDEssai.Vider(); await b.Attendre(0.2f);
    }

    // À regarder : le vendeur, le chat et le feu qui clignote
    [Essai(K, 502)]
    public static async Awaitable PiegesDuKlaxon(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f);
        t.Ouvrir("klaxon"); await b.Attendre(0.4f);
        var app = t.Trouver<ApplicationKlaxon>();
        await b.Taper(Key.UpArrow); await b.Attendre(0.15f);
        await b.Taper(Key.Enter); await b.Attendre(0.2f);
        int vus = 0;
        foreach (var piege in new[] { JeuKlaxon.Piege.Vendeur, JeuKlaxon.Piege.Chat, JeuKlaxon.Piege.Clignote })
        {
            var j = app.Jeu;
            j.Prochain = piege;
            await b.Jusqua(() => j.Actuelle == JeuKlaxon.Etape.Vert, 7f);
            j.Klaxonner(j.Depuis + 0.17d);
            await b.Jusqua(() => j.PiegeActuel == piege && j.PiegeDepuis > 0d, 5f);
            if (j.PiegeActuel == piege) vus++;
            // Copier attend déjà 0,35 s
            if (piege != JeuKlaxon.Piege.Clignote) await b.Attendre(0.4f);
            await EssaisEcranTelephone.Copier(b, t, "klaxon_piege_" + piege);
        }
        b.Vrai("les trois pièges visibles sont passés", vus == 3);
        t.RangerTout(true); await b.Attendre(0.2f);
    }

    [Essai(H, 505)]
    public static async Awaitable MilleJoursDHoroscope(Banc b)
    {
        int n = Horoscope.Fiches.Count;
        b.Vrai("douze phrases au moins", n >= 12, n.ToString());
        var passees = new List<Horoscope.Passee>();
        int[] suites = new int[3];
        bool toutes = true, deSuite = false;
        for (int j = 0; j < 1000; j++) { Horoscope.Choisir(Horoscope.Fiches, passees, j); suites[(int)Horoscope.SuiteDe(j)]++; }
        for (int i = 0; i + n <= 1000; i += n) toutes &= passees.Skip(i).Take(n).Select(p => p.cle).Distinct().Count() == n;
        for (int i = 1; i < 1000; i++) deSuite |= passees[i].cle == passees[i - 1].cle;
        b.Vrai("elles passent toutes avant qu'une seule ne revienne", toutes && !deSuite);
        b.Vrai("environ 70, 20 et 10 %", Mathf.Abs(suites[0] - 700) < 45 && Mathf.Abs(suites[1] - 200) < 40 && Mathf.Abs(suites[2] - 100) < 30, string.Join(", ", suites));
        // Avec quarante phrases : 30 jours entre deux passages
        var quarante = new List<FichePrediction>();
        for (int i = 0; i < 40; i++) { var f = ScriptableObject.CreateInstance<FichePrediction>(); f.cle = "p" + i; quarante.Add(f); }
        passees.Clear();
        var vue = new Dictionary<string, int>(); int plusCourt = 999;
        for (int j = 0; j < 600; j++) { var f = Horoscope.Choisir(quarante, passees, j); if (vue.TryGetValue(f.cle, out int a)) plusCourt = Mathf.Min(plusCourt, j - a); vue[f.cle] = j; }
        b.Vrai("avec quarante phrases, aucune ne revient avant 30 jours", plusCourt > 30, $"{plusCourt} jours");
        foreach (var f in quarante) Object.DestroyImmediate(f);
        b.Vrai("signes", Horoscope.Signes[Horoscope.SigneDe(1, 1)] == "Capricorne" && Horoscope.Signes[Horoscope.SigneDe(25, 12)] == "Capricorne" && Horoscope.Signes[Horoscope.SigneDe(15, 8)] == "Lion" && Horoscope.Signes[Horoscope.SigneDe(21, 3)] == "Bélier" && Horoscope.Signes[Horoscope.SigneDe(30, 11)] == "Sagittaire");
        await b.Image();
    }

    [Essai(H, 506)]
    public static async Awaitable LaPhraseDuJour(Banc b)
    {
        HeureJeu.Regler(4, 5.5f); Messagerie.Recaler();
        var t = await EssaisNotifications.Poche(b);
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f);
        t.Ouvrir("horoscope"); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, t, "horoscope_naissance");
        Horoscope.Naitre(15, 8); await b.Attendre(0.4f);
        await EssaisEcranTelephone.Copier(b, t, "horoscope_jour");
        string hier = Horoscope.Aujourdhui.cle;
        b.Vrai("une phrase, lue", Horoscope.Lu && hier != "");
        EtatTelephone.Enregistrer(); EtatTelephone.Charger(); await b.Attendre(0.2f);
        b.Vrai("la même après un rechargement", Horoscope.Aujourdhui.cle == hier && Horoscope.Naissance == (15, 8));
        HeureJeu.Avancer(0.6d); await b.Image();
        b.Vrai("à 6 h, une autre", Horoscope.Aujourdhui.cle != hier);
        // Envoyée à un contact
        HeureJeu.Regler(4, 12f); Messagerie.Recaler();
        Messagerie.EnvoyerTexte(Repertoire.Trouver("slim"), "Mon horoscope", Horoscope.DuContact(Repertoire.Trouver("slim")));
        for (int i = 0; i < 12; i++) { HeureJeu.Avancer(0.05d); await b.Attendre(0.1f); }
        var c = Messagerie.De(Repertoire.Trouver("slim"));
        b.Vrai("il répond avec le sien", c.messages.Last().auteur == "slim" && c.messages.Last().texte.Contains("«"), c.messages.Last().texte);
        t.RangerTout(true); await b.Attendre(0.2f);
    }

    [Essai(H, 507)]
    public static async Awaitable LaChaiseSeule(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        await b.Placer(new Vector3(-140f, 0f, -140f));
        var s = b.Joueur.GetComponent<ScenesDHoroscope>();
        var chaise = Horoscope.Fiches.First(f => f.cle == "chaise").clinDOeil;
        b.Vrai("la chaise est prête", chaise != null && s != null);
        bool pose = false;
        for (int i = 0; i < 6 && !pose; i++) { pose = s.Poser(chaise); await b.Attendre(0.1f); }
        b.Vrai("posée hors de sa vue", pose && !Discretion.Vue(s.Pose.transform.position, b.Joueur.transform, s.Pose.transform, 0.4f), pose ? $"{Vector3.Distance(s.Pose.transform.position, b.Pos):0} m" : "aucune place");
        if (!pose) return;
        await b.Attendre(0.8f);
        var c = s.Pose.transform;
        b.Vrai("elle tient debout", Vector3.Angle(c.up, Vector3.up) < 2f && Mathf.Abs(c.position.y - b.Pos.y) < 0.05f, $"{Vector3.Angle(c.up, Vector3.up):0.0}°, {c.position.y - b.Pos.y:0.000} m");
        b.Cliche("horoscope_chaise", c.position + c.forward * 1.9f + Vector3.up * 1.2f + c.right * 0.9f, c.position + Vector3.up * 0.42f, 42f);
        Object.Destroy(s.Pose);
        await b.Attendre(0.1f);
    }

    [Essai(H, 508)]
    public static async Awaitable LHommeEnClaquettes(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        await b.Placer(new Vector3(-140f, 0f, -140f), 0f);
        var qui = GensDEssai.Creer(b.Pos + new Vector3(0f, 0f, -16f), 0f, "Homme en claquettes");
        await b.Attendre(0.3f);
        var h = HommeEnClaquettes.Suivre(qui, b.Joueur.gameObject);
        int sons = SonsDuJeu.NombreJoues;
        SousTitres.Effacer();
        float plusPres = 99f, plusLoin = 0f; bool semblant = false;
        // Trois rues : tout droit, puis trois virages
        float[] caps = { 0f, 90f, 180f, 90f };
        for (int i = 0; i < 4 && h != null && h.Actuelle != HommeEnClaquettes.Etape.SApproche; i++)
        {
            b.Vue.Orienter(caps[i], 6f);
            b.Appuyer(Key.W);
            float fin = Time.time + (i == 3 ? 3f : 6.2f);
            while (Time.time < fin && h != null && h.Actuelle != HommeEnClaquettes.Etape.SApproche)
            {
                await b.Image();
                float d = Vector3.Distance(qui.transform.position, b.Pos);
                if (h != null && h.Actuelle == HommeEnClaquettes.Etape.Suit) { plusPres = Mathf.Min(plusPres, d); plusLoin = Mathf.Max(plusLoin, d); }
            }
            if (i == 0)
            {
                // Il se retourne : l'homme regarde ailleurs
                b.Relacher(Key.W); b.Vue.Orienter(180f, 6f);
                await b.Jusqua(() => h.Actuelle == HommeEnClaquettes.Etape.FaitSemblant, 3f);
                semblant = h.Actuelle == HommeEnClaquettes.Etape.FaitSemblant;
                await b.Attendre(0.9f); await b.FinImage(); b.Ecran("horoscope_homme_regarde"); await b.Attendre(0.2f);
            }
        }
        b.Relacher(Key.W);
        b.Vrai("il suit à distance", plusPres > 7f && plusLoin < 26f, $"de {plusPres:0.0} à {plusLoin:0.0} m");
        b.Vrai("regardé, il fait semblant de rien", semblant);
        b.Vrai("ses claquettes s'entendent", SonsDuJeu.NombreJoues > sons + 10, $"{SonsDuJeu.NombreJoues - sons} sons");
        b.Vrai("trois rues, puis il s'approche", h.Rues >= 3 && h.Actuelle is HommeEnClaquettes.Etape.SApproche or HommeEnClaquettes.Etape.Attend, $"{h.Rues} rues, {h.Actuelle}");
        await b.Jusqua(() => SousTitres.Actuel != "", 14f);
        b.Vrai("il demande l'heure", SousTitres.Actuel.Contains("l'heure"), SousTitres.Actuel);
        b.Vue.Orienter(Quaternion.LookRotation(qui.transform.position - b.Pos).eulerAngles.y + 25f, 8f);
        await b.Attendre(1.2f); await b.FinImage(); b.Ecran("horoscope_homme_heure"); await b.Attendre(0.2f);
        await b.Jusqua(() => h.Actuelle == HommeEnClaquettes.Etape.SEnVa, 6f);
        await b.Attendre(5f);
        b.Vrai("puis s'en va, le joueur n'a rien", Vector3.Distance(qui.transform.position, b.Pos) > 4.5f && b.Sante.Proportion > 0.99f, $"{Vector3.Distance(qui.transform.position, b.Pos):0.0} m");
        GensDEssai.Vider(); await b.Attendre(0.2f);
    }
}
