using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>La radio (docs/RADIO.md) : horloge, programmes, volume, son étouffé, voiture, affichage, rythme.</summary>
public static class EssaisRadio
{
    private static readonly List<UnityEngine.Object> fabriques = new List<UnityEngine.Object>();

    private static MorceauRadio Morceau(string artiste, string titre, float duree, float decibels = -18f, string album = "A")
    {
        var m = ScriptableObject.CreateInstance<MorceauRadio>();
        (m.name, m.artiste, m.titre, m.album, m.volumeMesure) = (titre, artiste, titre, album, decibels);
        m.fichier = AudioClip.Create(titre, (int)(duree * 4000f), 1, 4000, true, x => { for (int i = 0; i < x.Length; i++) x[i] = (i / 8) % 2 == 0 ? 0.05f : -0.05f; });
        fabriques.Add(m); fabriques.Add(m.fichier);
        return m;
    }

    private static StationRadio Station(string nom, params MorceauRadio[] musiques)
    {
        var s = ScriptableObject.CreateInstance<StationRadio>();
        (s.name, s.nom) = (nom, nom);
        s.musiques.AddRange(musiques);
        fabriques.Add(s);
        return s;
    }

    private static EmetteurRadio Poste(Vector3 ou, StationRadio s, int cran = 6)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.transform.position = ou;
        o.transform.localScale = Vector3.one * 0.3f;
        fabriques.Add(o);
        var r = o.AddComponent<EmetteurRadio>();
        r.Regler(s, cran, true);
        return r;
    }

    private static void Ranger()
    {
        foreach (var o in fabriques) if (o != null) UnityEngine.Object.DestroyImmediate(o);
        fabriques.Clear();
        Time.timeScale = 1f;
        Time.captureDeltaTime = 1f / 60f;
        EmetteurRadio.Paroles = 0;
    }

    private static Transform Oreille => UnityEngine.Object.FindAnyObjectByType<AudioListener>().transform;

    [Essai("Radio", 200)]
    public static async Awaitable Horloge(Banc b)
    {
        HorlogeRadio.SurLeDisque = false;
        HorlogeRadio.Remettre(12, 0);
        b.Egal("programme 1800 s, heure 4000 s, decalage 300 s : position", (float)HorlogeRadio.Position(4000, 300, 1800), 700f, 0.001f);
        // La meme chose avec une vraie station : trois morceaux de 601,5 s qui se croisent sur 1,5 s
        var s = Station("Essai", Morceau("A", "un", 601.5f), Morceau("B", "deux", 601.5f), Morceau("C", "trois", 601.5f));
        s.decalage = 300f;
        HorlogeRadio.Remettre(12, 4000);
        var l = HorlogeRadio.Lire(s);
        b.Egal("la vraie station y est aussi", (float)l.position, 700f, 0.05f);
        b.Vrai("c'est le deuxieme morceau, a 100 s", l.rang == 1 && Math.Abs(l.temps - 100) < 0.05, (float)l.temps);
        b.Egal("le programme dure", (float)l.duree, 1800f, 0.05f);

        // Quitter une station pendant 60 s
        double avant = l.position;
        await b.Attendre(60f);
        b.Egal("60 s plus tard, elle a avance de", (float)(HorlogeRadio.Lire(s).position - avant), 60f, 0.1f);

        // Fondu : les deux morceaux se croisent, puissance constante
        HorlogeRadio.Avancer(600.75 - HorlogeRadio.Lire(s).temps);
        l = HorlogeRadio.Lire(s);
        b.Vrai("au milieu du fondu, les deux jouent", l.avant != null && Mathf.Abs(l.volume - 0.707f) < 0.05f && Mathf.Abs(l.volumeAvant - 0.707f) < 0.05f, $"{l.volume:0.00} et {l.volumeAvant:0.00}");
        b.Egal("l'ancien finit exactement au bout du fondu", (float)(l.tempsAvant - l.temps), 600f, 0.01f);

        // Pause
        Time.timeScale = 0f;
        double fige = HorlogeRadio.Heure;
        await b.Image(20);
        b.Vrai("en pause, l'heure s'arrete", HorlogeRadio.Heure == fige);
        Time.timeScale = 0.25f;
        float t0 = Time.time;
        await b.Image(60);
        b.Egal("au ralenti, la musique garde sa vitesse", (float)((HorlogeRadio.Heure - fige) / ((Time.time - t0) / 0.25f)), 1f, 0.05f);
        Time.timeScale = 1f;

        // Sauvegarder, tout oublier, recharger
        HorlogeRadio.Avancer(5000);
        HorlogeRadio.Retenir("Ma voiture", s, 8, true);
        l = HorlogeRadio.Lire(s);
        string texte = HorlogeRadio.Exporter();
        HorlogeRadio.Remettre(99, 77);
        b.Vrai("tout est oublie", HorlogeRadio.Dernier("Ma voiture") == null && HorlogeRadio.Heure == 77);
        HorlogeRadio.Importer(texte);
        var r = HorlogeRadio.Lire(s);
        b.Vrai("recharge : meme morceau, meme position", r.morceau == l.morceau && Math.Abs(r.temps - l.temps) < 0.1 && r.numero == l.numero && l.numero > 0, $"{r.morceau.titre} a {r.temps:0.0} s, programme {r.numero}");
        b.Vrai("le dernier reglage de la voiture revient", HorlogeRadio.Dernier("Ma voiture") is { cran: 8, allumee: true, station: "Essai" });
        HorlogeRadio.Importer("{ ceci n'est pas une sauvegarde".Substring(0, 1) + "}");
        b.Vrai("une sauvegarde vide ne casse rien", HorlogeRadio.Lire(s).morceau != null);
        Ranger();
    }

    [Essai("Radio", 201)]
    public static async Awaitable Programmes(Banc b)
    {
        HorlogeRadio.SurLeDisque = false;
        HorlogeRadio.Remettre(5, 0);
        var stations = CatalogueRadio.ParDefaut.stations.Where(x => x != null).ToList();
        int suites = 0, impossibles = 0;
        foreach (var s in stations)
            for (int n = 0; n < 6; n++)
            {
                var o = HorlogeRadio.Ordre(s, n);
                b.Vrai($"{s.Nom}, programme {n} : chaque morceau une fois et une seule", o.Count == s.musiques.Count && o.Distinct().Count() == o.Count, $"{o.Count} pour {s.musiques.Count}");
                bool artistes = o.Select(m => m.Principal).Distinct().Count() > 1;
                Func<MorceauRadio, string> g = m => artistes ? m.Principal : m.album;
                int plus = o.GroupBy(g).Max(x => x.Count()), attendues = Mathf.Max(0, 2 * plus - o.Count - 1), vues = Enumerable.Range(1, o.Count - 1).Count(i => g(o[i]) == g(o[i - 1]));
                suites += vues; impossibles += attendues;
                b.Vrai($"{s.Nom}, programme {n} : pas deux fois de suite le meme, sauf si c'est impossible autrement", attendues == 0 ? vues == 0 : vues <= attendues + 4, $"{vues} suites, au moins {attendues}");
            }
        if (stations.Count > 0)
        {
            var s = stations[0];
            b.Vrai("deux programmes de suite sont differents", !HorlogeRadio.Ordre(s, 0).SequenceEqual(HorlogeRadio.Ordre(s, 1)));
            HorlogeRadio.Remettre(6, 0);
            var autre = HorlogeRadio.Ordre(s, 0);
            HorlogeRadio.Remettre(5, 0);
            b.Vrai("une autre partie, un autre ordre", !autre.SequenceEqual(HorlogeRadio.Ordre(s, 0)));
            b.Vrai("les stations n'ont pas le meme decalage", stations.Select(x => x.decalage).Distinct().Count() == stations.Count);
        }

        // Pauses : jingle, puis voix ou publicite, tous les trois morceaux
        var t = Station("Pauses", Enumerable.Range(0, 10).Select(i => Morceau("Artiste " + i, "Titre " + i, 60f)).ToArray());
        t.jingles.Add(Morceau("", "Jingle", 4f)); t.voix.Add(Morceau("", "Bonsoir Tunis", 6f)); t.publicites.Add(Morceau("", "Pub", 12f));
        HorlogeRadio.Remettre(3, 0);
        var p = HorlogeRadio.Passages(t);
        var places = Enumerable.Range(0, p.Count).Where(i => p[i].morceau.titre == "Jingle").ToList();
        b.Vrai("un jingle tous les trois morceaux", places.Count == 3 && places[0] == 3, string.Join(", ", places));
        b.Vrai("puis une voix ou une publicite", places.All(i => p[i + 1].morceau.titre == "Pub" || p[i + 1].voix != null));
        var parle = p.FirstOrDefault(x => x.voix != null);
        for (int g = 4; parle == null && g < 40; g++) { HorlogeRadio.Remettre(g, 0); parle = HorlogeRadio.Passages(t).FirstOrDefault(x => x.voix != null); }
        HorlogeRadio.Avancer(parle.debut + 3.5 - HorlogeRadio.Heure);
        var l = HorlogeRadio.Lire(t);
        b.Vrai("l'animateur parle sur le debut de la musique, qui baisse de 8 dB", l.voix != null && l.morceau == parle.morceau && Mathf.Abs(l.volume - 0.398f) < 0.02f, l.volume);
        HorlogeRadio.Avancer(6);
        l = HorlogeRadio.Lire(t);
        b.Vrai("puis la musique remonte", l.voix == null && l.volume > 0.99f, l.volume);
        await b.Image();
        Ranger();
    }

    [Essai("Radio", 202)]
    public static async Awaitable Fichiers(Banc b)
    {
        HorlogeRadio.SurLeDisque = false;
        await b.Placer(new Vector3(-20f, 0f, 0f));
        var erreurs = new List<string>();
        Application.LogCallback ecoute = (m, _, type) => { if (type is LogType.Error or LogType.Exception or LogType.Assert) erreurs.Add(m); };
        Application.logMessageReceived += ecoute;
        Vector3 ici = Oreille.position + Vector3.forward * 2f;

        var vide = Station("Vide");
        var r = Poste(ici, vide);
        await b.Attendre(0.6f);
        b.Vrai("dossier vide : les boucles de test passent", r.Joue && r.EnCours.morceau.artiste == "Test" && r.HautParleur != null);
        b.Vrai("trois boucles de 20 s, faciles a distinguer", BouclesDeTest.Morceaux.Count == 3 && BouclesDeTest.Morceaux.All(m => Mathf.Abs(m.Duree - 20f) < 0.01f));
        for (int i = 0; i < 6; i++) { HorlogeRadio.Avancer(17); await b.Image(3); }

        var seul = Station("Seul", Morceau("A", "unique", 30f));
        r.Regler(seul, 6, true);
        for (int i = 0; i < 12; i++) { HorlogeRadio.Avancer(7.3); await b.Image(3); }
        b.Vrai("un seul morceau : il recommence, sans erreur", r.Joue && r.EnCours.morceau.titre == "unique");

        // Un fichier disparait, un autre n'est pas encore telecharge
        var trous = Station("Trous", Morceau("A", "la", 30f), Morceau("B", "parti", 30f), Morceau("C", "aussi la", 30f));
        UnityEngine.Object.DestroyImmediate(trous.musiques[1].fichier);
        trous.musiques.Add(null);
        r.Regler(trous, 6, true);
        var vus = new HashSet<string>();
        for (int i = 0; i < 24; i++) { HorlogeRadio.Avancer(7.3); await b.Image(2); vus.Add(r.EnCours.morceau.titre); }
        b.Vrai("fichier efface : la station joue les autres", vus.SetEquals(new[] { "la", "aussi la" }), string.Join(", ", vus));
        // Et meme pendant qu'il joue
        UnityEngine.Object.DestroyImmediate(r.EnCours.morceau.fichier);
        for (int i = 0; i < 24; i++) { HorlogeRadio.Avancer(7.3); await b.Image(2); }
        b.Vrai("fichier efface pendant qu'il joue : aucune erreur", erreurs.Count == 0, string.Join(" ; ", erreurs.Take(2)));
        Application.logMessageReceived -= ecoute;
        Ranger();
    }

    [Essai("Radio", 203)]
    public static async Awaitable Volumes(Banc b)
    {
        HorlogeRadio.SurLeDisque = false;
        HorlogeRadio.Remettre(1, 100);
        b.Egal("gain a -14 dB", MorceauRadio.GainPour(-14f), 0.63f, 0.005f);
        b.Egal("gain a -10 dB", MorceauRadio.GainPour(-10f), 0.40f, 0.005f);
        b.Egal("gain a -20 dB", MorceauRadio.GainPour(-20f), 1.26f, 0.005f);
        b.Egal("gain a -26 dB, limite a 2", Morceau("A", "faible", 5f, -26f).Gain, 2f, 0.001f);
        b.Egal("bouton a 6", EmetteurRadio.VolumePour(6), 0.36f, 0.001f);
        await b.Placer(new Vector3(-20f, 0f, 0f));
        Vector3 ici = Oreille.position + Vector3.forward * 1.5f;
        foreach (var (db, attendu) in new[] { (-10f, 0.20f), (-14f, 0.315f), (-20f, 0.63f), (-26f, 1f) })
        {
            var r = Poste(ici, Station("Fort", Morceau("A", "x", 400f, db)), 10);
            await b.Attendre(0.8f);
            b.Egal($"radio a fond, morceau a {db} dB : volume", r.HautParleur != null ? r.HautParleur.volume : -1f, attendu, 0.01f);
            UnityEngine.Object.DestroyImmediate(r.gameObject);
        }
        // Un appel : -10 dB en 0,3 s, retour en 1 s
        var p = Poste(ici, Station("Appel", Morceau("A", "x", 400f)), 10);
        await b.Attendre(0.8f);
        float fort = p.HautParleur.volume;
        EmetteurRadio.Paroles++;
        await b.Attendre(0.15f);
        float milieu = p.HautParleur.volume;
        await b.Attendre(0.2f);
        b.Vrai("pendant un appel : 10 dB de moins en 0,3 s", Mathf.Abs(p.HautParleur.volume / fort - 0.316f) < 0.01f && milieu > p.HautParleur.volume + 0.05f, p.HautParleur.volume / fort);
        EmetteurRadio.Paroles--;
        await b.Attendre(0.5f);
        b.Vrai("elle remonte doucement", p.HautParleur.volume < fort * 0.8f && p.HautParleur.volume > fort * 0.5f, p.HautParleur.volume / fort);
        await b.Attendre(0.6f);
        b.Egal("puis retrouve son volume", p.HautParleur.volume, fort, 0.01f);
        // Pause : le son s'arrete et reprend au meme endroit
        Time.timeScale = 0f;
        await b.Image(3);
        b.Vrai("en pause, le son s'arrete", p.HautParleur == null);
        Time.timeScale = 1f;
        await b.Image(5);
        b.Vrai("la pause finie, il reprend", p.HautParleur != null);
        Ranger();
    }

    [Essai("Radio", 204)]
    public static async Awaitable EnVille(Banc b)
    {
        HorlogeRadio.SurLeDisque = false;
        await b.Placer(new Vector3(-20f, 0f, 0f));
        Vector3 ici = Oreille.position;
        var s = Station("Ville", Morceau("A", "x", 900f));
        var tous = new List<EmetteurRadio>();
        for (int i = 0; i < 12; i++) tous.Add(Poste(ici + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * (4f + i * 2f), s));
        await b.Attendre(0.8f);
        b.Egal("douze postes autour de lui : trois jouent", EmetteurRadio.NombreQuiJouent, 3);
        b.Vrai("ce sont les plus proches", tous.Take(3).All(r => r.Joue));
        int pire = 0;
        tous[0].Basculer();
        for (int i = 0; i < 40; i++) { await b.Image(); pire = Mathf.Max(pire, EmetteurRadio.NombreQuiJouent); }
        b.Vrai("l'une s'eteint, la quatrieme prend sa place, jamais plus de trois", pire <= 3 && tous[3].Joue && !tous[0].Joue, pire);
        foreach (var r in tous.Skip(1)) UnityEngine.Object.DestroyImmediate(r.gameObject);
        tous[0].Basculer();
        tous[0].transform.position = ici + Vector3.forward * 36f;
        await b.Attendre(0.6f);
        b.Vrai("a plus de 35 m : silence", !tous[0].Joue);

        Ranger();
    }

    // A vraie vitesse, sinon le son et le jeu n'avancent pas ensemble. Avec de vrais morceaux
    [Essai("Radio", 206)]
    public static async Awaitable Ensemble(Banc b)
    {
        HorlogeRadio.SurLeDisque = false;
        HorlogeRadio.Remettre(8, 1000);
        await b.Placer(new Vector3(-20f, 0f, 0f));
        Vector3 ici = Oreille.position;
        var s = CatalogueRadio.ParDefaut.Stations[0];
        HorlogeRadio.Avancer(30.0 - HorlogeRadio.Lire(s).temps); // loin d'un fondu
        var un = Poste(ici + Vector3.forward * 4f, s);
        Time.captureDeltaTime = 0f;
        async Awaitable Reel(float t) { float fin = Time.realtimeSinceStartup + t; while (Time.realtimeSinceStartup < fin) await b.Image(); }
        await Reel(1.3f);
        var deux = Poste(ici + Vector3.back * 5f, s);
        await Reel(7f);
        float pire = 0f, loin = 0f;
        for (int i = 0; i < 60; i++)
        {
            await b.Image();
            var (x, y) = (un.HautParleur, deux.HautParleur);
            if (x == null || y == null) { pire = 99f; break; }
            pire = Mathf.Max(pire, Mathf.Abs(x.time - y.time));
            loin = Mathf.Max(loin, Mathf.Abs(x.time - (float)un.EnCours.temps));
        }
        b.Vrai("deux radios sur la meme station : meme endroit a 0,1 s", pire < 0.1f, pire);
        b.Vrai("et c'est bien l'endroit calcule (s)", loin < 0.12f, loin);
        float avant = un.HautParleur != null ? un.HautParleur.time : 0f;
        await Reel(3f);
        b.Vrai("le son avance vraiment", un.HautParleur != null && un.HautParleur.time - avant is > 2.7f and < 3.4f, un.HautParleur != null ? un.HautParleur.time - avant : -1f);
        Ranger();
    }

    [Essai("Radio", 207)]
    public static async Awaitable Cafe(Banc b)
    {
        HorlogeRadio.SurLeDisque = false;
        var poste = GameObject.Find("Radio/Poste de radio");
        b.Vrai("un poste de radio dans la scene", poste != null);
        var r = poste.GetComponent<EmetteurRadio>();
        await b.Placer(new Vector3(16f, 0f, -23f));
        await b.Attendre(0.6f);
        b.Vrai("il est allume et on l'entend de pres", r.Joue && r.HautParleur != null && r.HautParleur.spatialBlend > 0.99f && r.Station.name == "Radio Médina");
        b.Vrai("petit haut-parleur : ni graves ni aigus", r.HautParleur.GetComponent<AudioHighPassFilter>() != null && r.HautParleur.GetComponent<AudioLowPassFilter>() is { enabled: true, cutoffFrequency: < 6000f });
        b.OuvrirPlanche(520, 420, 2, 1);
        Vector3 t = poste.transform.position;
        b.PhotoMonde(t + new Vector3(-0.35f, 0.45f, -1.1f), t + Vector3.up * 0.08f, 42f);
        b.PhotoMonde(t + new Vector3(-1.6f, 0.9f, -3.2f), t + new Vector3(0f, -0.1f, -0.8f), 45f);
        b.FermerPlanche("radio_poste");
        await b.Placer(new Vector3(-20f, 0f, 0f));
        await b.Attendre(0.6f);
        b.Vrai("loin, il se tait", !r.Joue);
    }

    [Essai("Radio", 205)]
    public static async Awaitable Titres(Banc b)
    {
        b.Egal("artiste et titre", OutilRadio.Nommer("Destroy Lonely - jumanji (Instrumental)"), ("Destroy Lonely", "jumanji"));
        b.Egal("crochets", OutilRadio.Nommer("A & B - x - y [Instrumental]"), ("A & B", "x - y"));
        b.Egal("sans tiret", OutilRadio.Nommer("Bonsoir"), ("", "Bonsoir"));
        b.Egal("ecran sans accents", AffichageRadio.Sobre("Radio Médina à l’écran"), "RADIO MEDINA A L'ECRAN");
        var catalogue = CatalogueRadio.ParDefaut;
        var tous = catalogue.stations.SelectMany(s => s.musiques).ToList();
        string Compte(string nom) => catalogue.stations.Find(s => s.name == nom)?.musiques.Count.ToString() ?? "absente";
        b.Vrai("113 morceaux : 26, 55 et 32", tous.Count == 113 && Compte("Radio Nuit") == "26" && Compte("Radio Goulette") == "55" && Compte("Radio Médina") == "32", $"{tous.Count} : {Compte("Radio Nuit")}, {Compte("Radio Goulette")}, {Compte("Radio Médina")}");
        b.Vrai("tous se lisent", tous.All(m => m.Jouable), tous.Count(m => !m.Jouable) + " illisibles");
        b.Vrai("aucun titre affiche ne contient « Instrumental »", !tous.Any(m => (m.titre + m.artiste).IndexOf("instrumental", StringComparison.OrdinalIgnoreCase) >= 0));
        b.Vrai("chacun a un artiste et un titre", tous.All(m => m.artiste != "" && m.titre != ""), string.Join(" ; ", tous.Where(m => m.artiste == "" || m.titre == "").Select(m => m.name).Take(3)));
        b.Vrai("tous lus depuis le disque, en continu", tous.All(m => m.fichier.loadType == AudioClipLoadType.Streaming));
        b.Vrai("tous mesures", tous.All(m => !string.IsNullOrEmpty(m.mesure) && m.volumeMesure is > -40f and < 0f), tous.Count > 0 ? $"de {tous.Min(m => m.volumeMesure):0.0} a {tous.Max(m => m.volumeMesure):0.0} dB" : "");
        b.Vrai("tempos plausibles", tous.All(m => m.tempo == 0f || m.tempo is > 55f and < 185f), $"{tous.Count(m => m.tempo > 0f)} connus");

        // Version finale
        bool refuse = false;
        try { ControleRadio.Verifier(BuildOptions.None); } catch (BuildFailedException e) { refuse = e.Message.Contains(tous[0].titre); }
        b.Vrai("une version finale refuse de se construire et donne la liste", refuse && OutilRadio.Provisoires().Count == tous.Count, OutilRadio.Provisoires().Count + " provisoires");
        bool passe = true;
        try { ControleRadio.Verifier(BuildOptions.Development); } catch (BuildFailedException) { passe = false; }
        b.Vrai("une version de test passe", passe);
        await b.Image();
    }
}
