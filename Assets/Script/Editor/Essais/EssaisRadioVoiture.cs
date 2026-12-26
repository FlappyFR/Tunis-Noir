using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>La radio dans la voiture : son étouffé, contact, démarreur, chocs, écran, rythme.</summary>
public static class EssaisRadioVoiture
{
    private static async Awaitable<(Habitacle h, CorpsConducteur c, GestesHabitacle g, EmetteurRadio r, SonHabitacle s, AffichageRadio a)> AuVolant(Banc b, bool allumee = true)
    {
        HorlogeRadio.SurLeDisque = false;
        HorlogeRadio.Remettre(21, 3000);
        var (h, c) = await EssaisVoiture.AuVolant(b);
        var r = h.GetComponent<EmetteurRadio>();
        r.Regler(CatalogueRadio.ParDefaut.Stations[0], 6, allumee);
        await b.Attendre(0.8f);
        return (h, c, b.Joueur.GetComponent<GestesHabitacle>(), r, h.GetComponent<SonHabitacle>(), h.GetComponent<AffichageRadio>());
    }

    [Essai("Radio", 210)]
    public static async Awaitable Etouffe(Banc b)
    {
        b.Egal("tout ferme (Hz)", SonHabitacle.Frequence(0f), 700f, 1f);
        b.Egal("vitre a moitie (Hz)", SonHabitacle.Frequence(0.25f), 1287f, 2f);
        b.Egal("vitre ouverte (Hz)", SonHabitacle.Frequence(0.5f), 2366f, 2f);
        b.Egal("portiere ouverte (Hz)", SonHabitacle.Frequence(1f), 8000f, 1f);
        var (h, c, g, r, s, a) = await AuVolant(b);
        b.Vrai("dedans : clair, en stereo, sans distance", r.HautParleur != null && r.HautParleur.spatialBlend < 0.01f && r.FrequenceMax > 21000f && !r.HautParleur.GetComponent<AudioLowPassFilter>().enabled);
        b.Vrai("la camera est pourtant dehors", !h.GetComponentInChildren<Renderer>().bounds.Contains(b.Oeil.transform.position) && b.Oeil.transform.position.y > 1.3f);

        // Il descend en laissant tourner : la musique continue, etouffee une fois la portiere fermee
        var geste = b.Joueur.GetComponent<EntreeSortie>();
        h.Conduite.PrendreLeContact(true);
        string journalDroite = "";
        var droite = Portiere.De(h, 1);
        droite.Ouverte += _ => journalDroite += $"ouverte à {Time.time:0.00} ({geste.EnCours}) ; ";
        droite.Claquee += (_, v) => journalDroite += $"claquée à {Time.time:0.00} ({v:0}°/s) ; ";
        journalDroite += $"E à {Time.time:0.00}, angle {droite.Angle:0.0}, autour : " + string.Join(",", Physics.OverlapSphere(h.transform.position, 4f, ~0, QueryTriggerInteraction.Ignore).Where(x => !x.transform.IsChildOf(h.transform) && !x.transform.IsChildOf(b.Joueur.transform)).Select(x => x.name).Distinct().Take(8)) + " ; ";
        await b.Taper(Key.E); await b.Taper(Key.E);
        await b.Jusqua(() => !c.Assis && !geste.Occupe, 8f);
        await b.Attendre(0.6f);
        var porte = Portiere.De(h, -1);
        b.Vrai("moteur laisse allume : la radio continue", r.Joue && h.Conduite.MoteurAllume);
        b.Vrai("dehors, le son part de la voiture", !r.DuJoueur && r.HautParleur.spatialBlend > 0.99f && Vector3.Distance(r.HautParleur.transform.position, h.transform.position) < 2f);
        // Une main la tient ouverte puis la referme
        for (float t = 0f; t < 1f; t += Time.deltaTime) { porte.Tenir(porte.Maximum); await b.Image(); }
        b.Vrai("portiere ouverte : presque complet (Hz)", r.FrequenceMax > 7000f, r.FrequenceMax);
        var suite = new List<float>();
        for (float t = 0f; t < 0.8f && !porte.Fermee; t += Time.deltaTime) { porte.Tenir(Mathf.Lerp(porte.Maximum, 0f, t / 0.6f)); await b.Image(); suite.Add(r.FrequenceMax); }
        int baisses = Enumerable.Range(1, suite.Count - 1).Count(i => suite[i] < suite[i - 1] - 1f);
        bool jamais = Enumerable.Range(1, suite.Count - 1).All(i => suite[i] <= suite[i - 1] + 1f);
        await b.Attendre(0.3f);
        b.Vrai("la portiere qui se ferme etouffe le son progressivement", jamais && baisses > 15, $"{baisses} images, de {suite[0]:0} a {r.FrequenceMax:0} Hz");
        b.Note($"il est en {h.transform.InverseTransformPoint(b.Pos):0.0}, la droite a bougé : {journalDroite}");
        b.Note($"portières {porte.Angle:0.000}° et {Portiere.De(h, 1).Angle:0.000}°, tordue {porte.Tordue}, vitres {h.GetComponent<EquipementVoiture>().VitreOuverte(-1):0.000} et {h.GetComponent<EquipementVoiture>().VitreOuverte(1):0.000}, ouverture {s.Ouverture:0.000}");
        b.Egal("fermee (Hz)", r.FrequenceMax, 700f, 20f);
        h.Glisser(PieceVehicule.VitreGauche, h.Course(PieceVehicule.VitreGauche));
        await b.Attendre(0.2f);
        b.Egal("vitre baissee (Hz)", r.FrequenceMax, 2366f, 30f);

        // Il remonte : de dehors a dedans en 0,4 s
        b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>());
        await b.Attendre(0.2f);
        b.Vrai("de dehors a dedans : a mi-chemin apres 0,2 s", r.Dedans is > 0.3f and < 0.75f, r.Dedans);
        await b.Attendre(0.3f);
        b.Egal("puis tout a fait dedans", r.Dedans, 1f, 0.001f);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Radio", 211)]
    public static async Awaitable ContactEtChocs(Banc b)
    {
        var (h, c, g, r, s, a) = await AuVolant(b);
        var e = h.GetComponent<EquipementVoiture>();
        var station = r.Station;
        double avant = r.EnCours.position;
        h.Conduite.PrendreLeContact(false);
        await b.Attendre(0.4f);
        b.Vrai("contact coupe : la radio s'arrete, l'ecran aussi", !r.Joue && !a.EcranAllume && r.Allumee);
        await b.Attendre(2f);
        h.Conduite.PrendreLeContact(true);
        e.Demarrer(true);
        await b.Attendre(0.12f);
        b.Vrai("pendant le demarreur : muette", r.HautParleur == null || r.HautParleur.volume < 0.01f);
        await b.Attendre(0.6f);
        b.Vrai("contact remis : meme station, meme volume, 2 a 4 s plus loin", r.Joue && r.Station == station && r.Cran == 6 && r.EnCours.position - avant is > 2.5 and < 4.0, (float)(r.EnCours.position - avant));

        // Changer de station : gresillement au contact du doigt, puis elle monte
        float volume = r.HautParleur.volume;
        await b.Taper(Key.R);
        await b.Jusqua(() => r.Station != station, 1.5f);
        await b.Image(3);
        b.Vrai("elle gresille d'abord", r.EntreDeuxStations && (r.HautParleur == null || r.HautParleur.volume < 0.01f) && h.GetComponentsInChildren<AudioSource>().Any(x => x.name.Contains("grésillement") && x.isPlaying));
        await b.Attendre(0.28f);
        float monte = r.HautParleur != null ? r.HautParleur.volume / (r.EnCours.morceau.Gain * 0.18f) : -1f;
        await b.Attendre(0.2f);
        b.Vrai("puis la nouvelle station monte en 0,2 s", monte is > 0.05f and < 0.8f && r.HautParleur.volume / (r.EnCours.morceau.Gain * 0.18f) > 0.95f, monte);
        b.Vrai("le bandeau montre la station, l'artiste et le titre", BandeauRadio.Visible && BandeauRadio.Texte == $"{r.Station.Nom}|{r.EnCours.morceau.artiste}|{r.EnCours.morceau.titre}", BandeauRadio.Texte);
        b.Vrai("l'autoradio aussi", a.EcranAllume && a.Ligne1 == AffichageRadio.Sobre(r.Station.Nom) && a.Ligne2.Contains(AffichageRadio.Sobre(r.EnCours.morceau.titre)), a.Ligne1 + " / " + a.Ligne2);
        await b.Attendre(3f);
        b.Vrai("trois secondes plus tard, le bandeau s'en va", !BandeauRadio.Visible);
        b.Souris(default, 120f); await b.Image(2); b.Souris();
        await b.Jusqua(() => r.Cran == 7, 1.5f); await b.Image(2);
        b.Egal("l'ecran montre le volume", a.Ligne2, "VOLUME 7");

        // Chocs
        r.Choc(3f); await b.Image(3);
        b.Vrai("petit choc : rien", !r.Coupee);
        r.Choc(6f); await b.Image(4);
        b.Vrai("choc de plus de 4 m/s : le son saute", r.Coupee && r.HautParleur.volume < 0.01f);
        await b.Attendre(0.25f);
        b.Vrai("0,2 s plus tard, il est revenu", !r.Coupee && r.HautParleur.volume > r.EnCours.morceau.Gain * 0.5f * r.Volume * 0.95f, r.HautParleur.volume);
        int pannes = 0;
        for (int i = 0; i < 200; i++) { r.Choc(14f); if (r.EnPanne) { pannes++; r.Reparer(); } }
        b.Vrai("plus de 12 m/s : une fois sur deux elle se coupe", pannes is > 70 and < 130, pannes + " sur 200");
        await b.Attendre(0.3f);
        while (!r.EnPanne) r.Choc(14f);
        await b.Attendre(0.3f);
        b.Vrai("en panne : muette, ecran eteint", !r.Joue && !a.EcranAllume);
        b.Appuyer(Key.R); await b.Attendre(0.45f); b.Relacher(Key.R);
        await b.Jusqua(() => !r.EnPanne, 1.5f);
        await b.FinImage();
        b.Vrai("un coup sur le tableau de bord la rallume", !r.EnPanne && r.Allumee && g.EnCours(1) == "coup sur la radio" && g.Touche(1));
        await b.Attendre(0.5f);
        b.Vrai("elle repart", r.Joue);

        // Un vrai mur : la collision suffit
        b.ToutRelacher();
        await b.Attendre(0.6f);
        Vector3 mur = h.transform.TransformPoint(0f, 1f, 24f);
        EssaisVoiture.Bloc(mur, new Vector3(6f, 3f, 1f), h.transform.rotation);
        bool saute = false;
        b.Appuyer(Key.W);
        for (float t = 0f; t < 9f && !saute; t += Time.deltaTime) { await b.Image(); saute = r.Coupee; }
        b.Relacher(Key.W);
        b.Vrai("contre un vrai mur, le son saute", saute, $"{h.Conduite.VitesseKmh:0} km/h, mur à {h.transform.InverseTransformPoint(mur).z:0.0} m, allumée {r.Allumee}, en panne {r.EnPanne}, joue {r.Joue}, choc {h.GetComponent<ChocsVehicule>().Dernier.force:0.0} m/s il y a {Time.time - h.GetComponent<ChocsVehicule>().HeureDuDernier:0.0} s");
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Radio", 212)]
    public static async Awaitable VingtVoitures(Banc b)
    {
        var (h, c, g, r, s, a) = await AuVolant(b);
        var autres = new List<GameObject>();
        for (int i = 0; i < 20; i++)
        {
            var o = Object.Instantiate(h.gameObject.scene.IsValid() ? UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vehicles/Carthago406/Carthago406.prefab") : null,
                                       h.transform.position + new Vector3((i % 5 - 2) * 5f + (i % 5 >= 2 ? 3f : 0f), 0f, (i / 5 - 2) * 8f + 4f), Quaternion.identity);
            autres.Add(o);
            o.GetComponent<LectureConduite>().PrendreLeContact(true);
            o.GetComponent<EmetteurRadio>().Regler(CatalogueRadio.ParDefaut.Stations[i % CatalogueRadio.ParDefaut.Stations.Count], 6, true);
            await b.Image();
        }
        int pire = 0;
        for (float t = 0f; t < 3f; t += Time.deltaTime) { await b.Image(); pire = Mathf.Max(pire, EmetteurRadio.NombreQuiJouent); }
        b.Vrai("vingt voitures avec la radio : pas plus de quatre lectures a la fois", pire == 4 && r.Joue, pire);
        b.Vrai("celles qui se taisent savent ou elles en sont", autres.All(x => x.GetComponent<EmetteurRadio>().EnCours.morceau != null));
        // Deux voitures sur la meme station
        var meme = autres.Select(x => x.GetComponent<EmetteurRadio>()).Where(x => x.Station == r.Station).Take(2).ToList();
        b.Vrai("deux voitures sur la meme station : meme morceau, meme endroit", meme.Count == 2 && meme.All(x => x.EnCours.morceau == r.EnCours.morceau && System.Math.Abs(x.EnCours.temps - r.EnCours.temps) < 0.1));
        foreach (var o in autres) Object.Destroy(o);
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Radio", 213)]
    public static async Awaitable Rythme(Banc b)
    {
        var (h, c, g, r, s, a) = await AuVolant(b);
        var rythme = b.Joueur.GetComponent<RythmeConducteur>();
        var m = r.EnCours.morceau;
        float tempo = m.tempo, premier = m.premierTemps;
        (m.tempo, m.premierTemps) = (90f, 0.2f);
        HorlogeRadio.Avancer(20.0 - r.EnCours.temps); // loin des fondus
        await b.Attendre(0.3f);
        try
        {
            Transform Index(int main) => c.Corps.Doigts[main].Bout(1);
            b.Vrai("il commence", rythme.Commencer(false, 8f));
            await b.Attendre(1f);
            // Les doigts touchent-ils au bon moment ? On releve la hauteur du bout de l'index autour de chaque temps
            var releves = new List<(float ecart, float haut)>();
            int main = -1;
            Vector3 repos0 = c.Local(Index(0).position), repos1 = c.Local(Index(1).position);
            float bouge0 = 0f, bouge1 = 0f;
            var suite = new List<(double temps, Vector3 g, Vector3 d)>();
            for (float t = 0f; t < 4f; t += Time.deltaTime)
            {
                await b.FinImage();
                suite.Add((r.EnCours.temps, c.Local(Index(0).position), c.Local(Index(1).position)));
                bouge0 = Mathf.Max(bouge0, Vector3.Distance(repos0, suite[^1].g)); bouge1 = Mathf.Max(bouge1, Vector3.Distance(repos1, suite[^1].d));
            }
            main = bouge0 > bouge1 ? 0 : 1;
            Vector3 P(int i) => main == 0 ? suite[i].g : suite[i].d;
            float ample = Mathf.Max(bouge0, bouge1) * 100f;
            b.Vrai("les doigts battent vraiment (cm)", ample is > 0.8f and < 6f, ample);
            b.Vrai("une seule main bat", Mathf.Min(bouge0, bouge1) * 100f < 0.5f, Mathf.Min(bouge0, bouge1) * 100f);
            // La frappe : le moment ou le doigt s'arrete net apres etre redescendu
            Vector3 pose = Vector3.zero; int poses = 0;
            for (int i = 0; i < suite.Count; i++) { double u = (suite[i].temps - 0.2) * 1.5; u -= System.Math.Floor(u); if (u < 0.15) { pose += P(i); poses++; } }
            pose /= Mathf.Max(1, poses);
            var ecarts = new List<float>();
            for (int i = 1; i < suite.Count; i++)
                if (Vector3.Distance(P(i), pose) < 0.0015f && Vector3.Distance(P(i - 1), pose) >= 0.0015f)
                {
                    double u = (suite[i].temps - 0.2) * 1.5;
                    ecarts.Add((float)((u - System.Math.Round(u)) / 1.5));
                }
            b.Vrai("chaque frappe tombe sur le temps (s)", ecarts.Count >= 5 && ecarts.All(x => Mathf.Abs(x) < 0.05f), $"{ecarts.Count} frappes, pire {(ecarts.Count == 0 ? 0f : ecarts.Max(Mathf.Abs)):0.000}");
            await b.Attendre(4.5f);
            b.Vrai("puis il s'arrete", !rythme.Bat);

            b.Vrai("de la tete", rythme.Commencer(true, 8f));
            await b.Attendre(0.8f);
            float bas = 90f, haut = -90f;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { await b.FinImage(); float p = c.Regard.y; bas = Mathf.Min(bas, p); haut = Mathf.Max(haut, p); }
            b.Vrai("la tete bat la mesure (degres)", haut - bas is > 3f and < 12f, haut - bas);
            b.Appuyer(Key.A);
            await b.Attendre(0.6f);
            b.Vrai("en virage : il arrete tout de suite", !rythme.Bat);
            b.Relacher(Key.A);
            await b.Attendre(1.2f);
            rythme.Commencer(false, 8f);
            await b.Attendre(0.6f);
            await b.Taper(Key.R);
            await b.Jusqua(() => g.EnCours(1) == "station", 1f);
            await b.Attendre(0.25f);
            b.Vrai("jamais pendant un geste", !rythme.Bat);
            await b.Attendre(1.5f);
            r.EnCours.morceau.tempo = 0f;
            b.Vrai("sans tempo connu, il n'essaie pas", !rythme.Commencer(false, 8f));
        }
        finally { (m.tempo, m.premierTemps) = (tempo, premier); }
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("PhotosRadio", 560)]
    public static async Awaitable EcranEnPhotos(Banc b)
    {
        var (h, c, g, r, s, a) = await AuVolant(b);
        EssaisPhotosVoiture.Eclairer(h);
        await b.Attendre(0.4f);
        void Vue(Vector3 de, Vector3 vers, float champ) => b.PhotoMonde(h.transform.TransformPoint(de), h.transform.TransformPoint(vers), champ);
        b.OuvrirPlanche(560, 380, 3, 3);
        void Trois() { Vue(new Vector3(0f, 0.86f, 0.12f), new Vector3(0f, 0.70f, 0.47f), 40f); Vue(new Vector3(-0.30f, 1.12f, -0.10f), new Vector3(-0.05f, 0.75f, 0.47f), 50f); }
        await b.FinImage(); Trois(); b.PhotoVue();
        await b.Taper(Key.R); await b.Attendre(1.1f); await b.FinImage(); Trois(); b.PhotoVue();
        while (!r.EnPanne) r.Choc(14f);
        b.Appuyer(Key.R); await b.Attendre(0.45f); b.Relacher(Key.R);
        await b.Jusqua(() => g.Touche(1), 1.5f); await b.FinImage(); Trois();
        Vue(new Vector3(0.5f, 1.15f, 0.1f), new Vector3(-0.2f, 0.85f, 0.3f), 60f);
        b.FermerPlanche("radio_ecran");
        await b.Attendre(1f);
        await b.Taper(Key.R);
        await b.Attendre(1.2f);
        b.Ecran("radio_bandeau");
        await b.Image(3);
        EssaisVoiture.Ranger(b, h);
    }
}
