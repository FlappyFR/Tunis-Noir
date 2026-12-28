using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Météo (docs/TELEPHONE.md, partie 10).</summary>
public static class EssaisMeteo
{
    private const string G = "Météo";

    // Le vrai calendrier, dans la saison voulue
    private static void Calendrier(Saison s = Saison.Ete)
    {
        Climat.ToujoursCalme = false;
        var d = Climat.Calendrier.D;
        (d.depart, d.saison) = (s, s);
        Climat.Oublier(); Climat.Recaler();
    }

    private static CalendrierMeteo Neuf(int graine, Saison s) => new CalendrierMeteo(ReglagesMeteo.ParDefaut.Regles(), new CalendrierMeteo.Donnees { graine = graine, depart = s, saison = s });

    [Essai(G, 518)]
    public static async Awaitable SacsDeMeteo(Banc b)
    {
        await b.Image();
        var r = ReglagesMeteo.ParDefaut;
        int faux = 0, collees = 0, eclate = 0, canicules = 0; string exemple = "";
        var surprises = new Dictionary<Ciel, int>[4];
        for (int s = 0; s < 4; s++)
        {
            surprises[s] = new Dictionary<Ciel, int>();
            for (int g = 1; g <= 25; g++) // 25 parties × 4 sacs de suite, par saison : 400 sacs
            {
                var c = Neuf(g * 31, (Saison)s);
                var j = Enumerable.Range(1, 40).Select(c.Jour).ToArray();
                for (int k = 0; k < 4; k++)
                {
                    var sac = j.Skip(k * 10).Take(10).ToArray();
                    var sans = sac.Where(x => !x.surprise).Select(x => x.ciel).OrderBy(x => x);
                    if (!sans.SequenceEqual(r.sacs[s].cartes.OrderBy(x => x)) || sac.Count(x => x.surprise) != 1 || !r.sacs[s].surprises.Contains(sac.First(x => x.surprise).ciel) || sac.Any(x => x.sac != k + 1)) { faux++; exemple = string.Join(", ", sac.Select(x => x.ciel)); }
                    var su = sac.First(x => x.surprise).ciel; surprises[s][su] = surprises[s].GetValueOrDefault(su) + 1;
                }
                for (int i = 1; i < 40; i++) if (c.Spectaculaire(j[i].ciel) && c.Spectaculaire(j[i - 1].ciel) && (i < 2 || j[i - 2].ciel != Ciel.Canicule)) collees++;
                for (int i = 1; i < 39; i++) if (j[i].ciel == Ciel.Canicule && j[i - 1].ciel == Ciel.Canicule) { canicules++; if (j[i + 1].ciel == Ciel.Orage) eclate++; }
                if (j[0].ciel != Ciel.GrandSoleil) faux++;
                foreach (var x in j) if (x.duree > 0f && (x.debut < r.Regles().horaires.First(h => h.ciel == x.ciel).debutMin - 0.01f || x.debut + x.duree > 24.01f)) { faux++; exemple = $"{x.ciel} à {x.debut:0.0} h pendant {x.duree:0.0} h"; }
            }
        }
        b.Vrai("400 sacs : chacun contient exactement ses 10 journées, la première au soleil", faux == 0, exemple);
        b.Vrai("jamais deux temps spectaculaires de suite, sauf après une canicule", collees == 0, $"{collees} fautes");
        b.Vrai("la canicule dure deux jours et finit souvent en orage", canicules >= 90 && eclate > 10, $"{canicules} canicules, {eclate} éclatent");
        b.Note(string.Join(" ; ", surprises.Select((d, i) => (Saison)i + " : " + string.Join(", ", d.Select(x => $"{x.Key} {x.Value}")))));
    }

    [Essai(G, 519)]
    public static async Awaitable SaisonsEtTemperatures(Banc b)
    {
        await b.Image();
        Calendrier();
        float T(float h) => Climat.DeSaison(24d + h);
        b.Vrai("été, grand soleil : 22° à 6 h, 27,5° à 10 h 30, 33° à 15 h", Mathf.Abs(T(6f) - 22f) < 0.01f && Mathf.Abs(T(10.5f) - 27.5f) < 0.01f && Mathf.Abs(T(15f) - 33f) < 0.01f, $"{T(6f):0.00}, {T(10.5f):0.00}, {T(15f):0.00}");
        Climat.Imposer(3, Ciel.Canicule);
        b.Egal("canicule : 42° à 15 h", Climat.Etat(3 * 24d + 15d).temperature, 42f, 0.01f);
        b.Egal("33° avec 70 % d'humidité : 36° ressentis", new EtatMeteo { temperature = 33f, humidite = 70f }.Ressenti, 36f, 0.01f);
        b.Egal("10° avec 40 km/h de vent : 6°", new EtatMeteo { temperature = 10f, vent = 40f }.Ressenti, 6f, 0.01f);

        // Rien ne saute, nulle part : cent jours, toutes les 6 s réelles
        Calendrier(Saison.Automne);
        EtatMeteo x = Climat.Etat(24d); double saut = 0d; string pire = "", vite = "";
        float maxPluie = 0f, maxNuages = 0f, maxTemp = 0f, maxVent = 0f;
        for (double t = 24d; t < 24d * 101d; t += 0.04d)
        {
            var y = Climat.Etat(t);
            if (Mathf.Abs(y.temperature - x.temperature) > maxTemp) { maxTemp = Mathf.Abs(y.temperature - x.temperature); pire = $"{x.ciel} → {y.ciel} à {t % 24d:0.0} h"; }
            maxPluie = Mathf.Max(maxPluie, Mathf.Abs(y.pluie - x.pluie)); maxNuages = Mathf.Max(maxNuages, Mathf.Abs(y.nuages - x.nuages)); maxVent = Mathf.Max(maxVent, Mathf.Abs(y.vent - x.vent));
            x = y;
            if (((int)(t * 25d)) % 5000 == 0) await b.Image();
        }
        b.Vrai("cent jours sans un saut : en 6 s, au plus 20 mm/h, 35 % de nuages, 1,7°", maxPluie < 21f && maxNuages < 36f && maxTemp < 1.8f && maxVent < 20f, $"pluie {maxPluie:0.0}, nuages {maxNuages:0.0}, vent {maxVent:0.0}, température {maxTemp:0.00} ({pire}){vite} {saut:0}");
        // Un passage dure au moins 60 s
        float court = 999f;
        foreach (Ciel p in System.Enum.GetValues(typeof(Ciel))) foreach (Ciel q in System.Enum.GetValues(typeof(Ciel))) court = Mathf.Min(court, (float)Climat.DureeDuPassage(p, q) * 150f);
        b.Vrai("aucun changement en moins de 60 s ; 90 pour un orage, 120 pour le sable", court >= 59.99f && Mathf.Abs((float)Climat.DureeDuPassage(Ciel.Nuageux, Ciel.Orage) * 150f - 90f) < 0.01f && Mathf.Abs((float)Climat.DureeDuPassage(Ciel.Nuageux, Ciel.VentDeSable) * 150f - 120f) < 0.01f, $"{court:0} s");

        // La saison
        Calendrier();
        HeureJeu.Regler(1, 10f);
        var ete = Climat.SaisonDu(1);
        for (int i = 0; i < 60; i++) HeureJeu.Avancer(24d);
        b.Vrai("60 jours passent : toujours l'été", ete == Saison.Ete && Climat.SaisonDu(HeureJeu.Jour) == Saison.Ete && Climat.Calendrier.D.saison == Saison.Ete);
        int ici = HeureJeu.Jour;
        var avant = Enumerable.Range(0, 5).Select(k => Climat.Jour(ici + k)).ToArray();
        Climat.ChangerSaison(Saison.Hiver, "essai");
        var apres = Enumerable.Range(0, 5).Select(k => Climat.Jour(ici + k)).ToArray();
        b.Vrai("changer de saison ne touche ni aujourd'hui ni demain", Enumerable.Range(0, 2).All(k => avant[k].ciel == apres[k].ciel && Mathf.Abs(avant[k].maximum - apres[k].maximum) < 0.01f));
        float d2 = Climat.DeSaison((ici + 2) * 24d + 15d), d3 = Climat.DeSaison((ici + 3) * 24d + 15d), d5 = Climat.DeSaison((ici + 5) * 24d + 15d);
        b.Vrai("puis la température glisse en deux jours, de 33° à 16°", d2 is > 22f and < 33f && d3 < d2 && Mathf.Abs(d5 - 16f) < 0.01f, $"{d2:0.0}, {d3:0.0}, {d5:0.0}");
        b.Vrai("le soleil suit la saison", Climat.JourDeLAnnee(ici) == 196 && Climat.JourDeLAnnee(ici + 6) == 15, $"{Climat.JourDeLAnnee(ici)} puis {Climat.JourDeLAnnee(ici + 6)}");
        HeureJeu.Regler(1, 10f);
    }

    [Essai(G, 520)]
    public static async Awaitable MilleJoursDeMeteo(Banc b)
    {
        await EssaisNotifications.Poche(b);
        Calendrier();
        int[] justes = new int[5];
        bool unCran = true;
        for (int j = 1; j <= 1000; j++)
        {
            for (int k = 0; k < 5; k++)
            {
                var p = Climat.Prevision(j, k);
                var vrai = Climat.CielDu(j + k);
                if (p.ciel == vrai) justes[k]++;
                else unCran &= p.ciel == Climat.Voisin(vrai, true, Saison.Ete) || p.ciel == Climat.Voisin(vrai, false, Saison.Ete);
            }
            if (j % 50 == 0) await b.Image();
        }
        b.Vrai("la prévision du lendemain est juste entre 82 et 88 %", justes[1] >= 820 && justes[1] <= 880, $"{justes[1] / 10f:0.0} %");
        b.Vrai("aujourd'hui 95, puis 75, 65 et 55 %", Mathf.Abs(justes[0] - 950) < 30 && Mathf.Abs(justes[2] - 750) < 45 && Mathf.Abs(justes[3] - 650) < 45 && Mathf.Abs(justes[4] - 550) < 48, string.Join(", ", justes.Select(x => (x / 10f).ToString("0.0"))));
        b.Vrai("fausse, elle se trompe d'un cran", unCran);
        b.Vrai("aucun nom de jour, de mois ni numéro dans l'application", ApplicationMeteo.NomsDesJours.SequenceEqual(new[] { "Aujourd'hui", "Demain", "Après-demain", "Dans 3 jours", "Dans 4 jours" }));
    }

    [Essai(G, 524)]
    public static async Awaitable MissionEtSauvegarde(Banc b)
    {
        await EssaisNotifications.Poche(b);
        Calendrier();
        Meteo.Actif = true;
        HeureJeu.Regler(1, 12f);
        // La météo ne dépend que de l'horloge : dix images par seconde de jeu suffisent, et l'essai va six fois plus vite
        Time.captureDeltaTime = 0.1f;
        await b.Image(2);
        b.Vrai("jour 1 au soleil", Meteo.Etat.pluie == 0f && Meteo.Etat.nuages < 10f);
        Meteo.VerrouillerMeteo(Ciel.Orage, "essai");
        float debut = Time.time, lue = 0f, nuages = 0f, plein = 0f;
        while (Time.time - debut < 100f) { await b.Image(); if (lue == 0f && Meteo.Etat.pluie > 0.5f) lue = Time.time - debut; if (nuages == 0f && Meteo.Etat.nuages > 50f) nuages = Time.time - debut; if (plein == 0f && Meteo.Etat.pluie >= 39.99f) plein = Time.time - debut; }
        b.Vrai("une mission amène l'orage : les nuages d'abord, la pluie en dernier, en 90 s", nuages > 5f && lue > nuages + 10f && plein is > 80f and < 92f, $"nuages {nuages:0} s, première pluie {lue:0} s, plein orage {plein:0} s");
        b.Vrai("le téléphone lit la même météo", Climat.Maintenant.ciel == Ciel.Orage);
        EtatTelephone.Enregistrer();
        var avant = Meteo.Etat; double heure = HeureJeu.Total; var jours = Enumerable.Range(1, 6).Select(Climat.CielDu).ToArray();
        Meteo.LibererMeteo(); Climat.Imposer(2, Ciel.Neige);
        EtatTelephone.Charger(); HeureJeu.Regler((int)(heure / 24d), (float)(heure % 24d)); Climat.Recaler();
        await b.Image(2);
        b.Vrai("sauvegarder en plein orage, recharger : même temps, mêmes jours", Meteo.Etat.ciel == Ciel.Orage && Mathf.Abs(Meteo.Etat.pluie - avant.pluie) < 0.01f && Meteo.Verrouillee && Enumerable.Range(1, 6).Select(Climat.CielDu).SequenceEqual(jours));
        Meteo.LibererMeteo();
        await b.Attendre(95f);
        b.Vrai("libérée, la météo revient au calendrier", Meteo.Etat.pluie == 0f && !Meteo.Verrouillee, $"{Meteo.Etat.ciel}, {Meteo.Etat.pluie:0.0} mm/h");
        Time.captureDeltaTime = 1f / 60f;
        Meteo.Actif = false; HeureJeu.Regler(1, 10f);
    }

    [Essai(G, 521)]
    public static async Awaitable AlertesDeMeteo(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        Calendrier(Saison.Automne);
        HeureJeu.Regler(200, 0.5f); Climat.Recaler();
        var recues = new List<(double quand, Climat.Evenement e)>();
        void Noter(Climat.Evenement e) => recues.Add((HeureJeu.Total, e));
        Climat.Alerte += Noter;
        // Un an, par bonds irréguliers : chaque alerte arrive trois heures avant, une seule fois
        var r = new System.Random(3);
        double fin = HeureJeu.Total + 365d * 24d;
        var prevus = new HashSet<double>();
        for (int j = 200; j < 200 + 365; j++) { var e = Climat.EvenementDu(j); if (e != null && e.Value.Debut - 3d > 200 * 24d + 0.5d) prevus.Add(e.Value.Debut); }
        while (HeureJeu.Total < fin) HeureJeu.Avancer(r.NextDouble() * 30d);
        await b.Image();
        int attendues = prevus.Count, nettes = recues.Count(x => x.e.Debut < (200 + 365) * 24d);
        b.Vrai("trois heures avant, à la minute", recues.Count > 20 && recues.All(x => System.Math.Abs(x.e.Debut - x.quand - 3d) < 0.001d), $"{recues.Count} alertes en un an");
        b.Vrai("aucune oubliée, aucune en double", nettes == attendues && recues.Select(x => x.e.Debut).Distinct().Count() == recues.Count, $"{nettes} sur {attendues} ; " + string.Join(", ", recues.GroupBy(x => x.e.Quoi).Select(g => $"{Climat.Nom(g.Key)} {g.Count()}")));
        Climat.Alerte -= Noter;
        t.Notifications.ToutEffacer();
        Climat.Imposer(HeureJeu.Jour + 1, Ciel.Canicule);
        HeureJeu.Regler(HeureJeu.Jour + 1, 7.9f); Climat.Recaler();
        HeureJeu.Avancer(0.2d); await b.Attendre(0.2f);
        b.Vrai("le téléphone prévient", t.Notifications.EnAttente.Any(n => n.titre == "Alerte : canicule"), string.Join(", ", t.Notifications.EnAttente.Select(n => n.titre + " " + n.texte)));
        b.Vrai("rien ne change à l'image", Meteo.Actuel == Temps.Doux);
    }

    [Essai(G, 522)]
    public static async Awaitable EcransDeMeteo(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        HeureJeu.Regler(20, 14f);
        var vus = new[] { (Ciel.GrandSoleil, 14f), (Ciel.Nuageux, 21f), (Ciel.Pluie, 12f), (Ciel.Orage, 0f), (Ciel.VentDeSable, 14f), (Ciel.Canicule, 13f), (Ciel.Brume, 7f), (Ciel.Deluge, 0f) };
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f);
        int i = 0;
        foreach (var (ciel, heure) in vus)
        {
            int jour = 20 + i * 7;
            Climat.Imposer(jour, ciel, ciel == Ciel.Pluie ? 11f : ciel == Ciel.VentDeSable ? 12f : ciel == Ciel.Brume ? 5f : -1f, ciel is Ciel.Pluie or Ciel.VentDeSable or Ciel.Brume ? 4f : -1f);
            HeureJeu.Regler(jour, heure > 0f ? heure : (float)(Climat.EvenementDu(jour).Value.Debut % 24d) + 0.8f); Climat.Recaler();
            t.Ouvrir("meteo"); t.Trouver<ApplicationMeteo>().Redessiner(); await b.Attendre(0.5f);
            await EssaisEcranTelephone.Copier(b, t, "meteo_" + i);
            i++;
        }
        b.Ecran("meteo_en_main"); await b.Attendre(0.2f);
        var page = t.Ecran.Page;
        // Les heures avancent aux flèches
        var heures = page.Elements.First(e => e.zone.name == "Heures");
        heures.regler(1); await b.Attendre(0.1f); heures = t.Ecran.Page.Elements.First(e => e.zone.name == "Heures"); heures.regler(1); await b.Attendre(0.2f);
        for (int k = 0; k < 6; k++) { await b.Taper(Key.DownArrow); await b.Attendre(0.08f); }
        await b.Attendre(0.6f);
        await EssaisEcranTelephone.Copier(b, t, "meteo_bas");
        b.Vrai("les écrans sont là", i == 8);
        t.RangerTout(true); await b.Attendre(0.2f);
    }

    // Attendre 10 heures d'un coup, ou les laisser passer : la même chose, factures et prévisions
    [Essai(G, 523)]
    public static async Awaitable DixHeuresPareilles(Banc b)
    {
        await EssaisNotifications.Poche(b);
        string Faire(bool dUnCoup, int jour)
        {
            EtatTelephone.Charger(); Climat.ToujoursCalme = false;
            HeureJeu.Regler(jour, 21.5f); Climat.Recaler(); Portefeuille.Recaler();
            var alertes = new List<string>();
            void Noter(Climat.Evenement e) => alertes.Add($"{e.Quoi}@{HeureJeu.Total:0.000}");
            void Dire(string a, string c) => alertes.Add($"{a} {c}@{HeureJeu.Total:0.000}");
            Climat.Alerte += Noter; Portefeuille.Avis += Dire;
            Portefeuille.Facturer("Garage", 90000, Portefeuille.Categorie.Garage, 2.6d);
            Portefeuille.Emprunter(500000);
            Portefeuille.Credit.prochain = jour + 1;
            if (dUnCoup) HeureJeu.Avancer(10d); else for (int i = 0; i < 6000; i++) HeureJeu.Avancer(10d / 6000d);
            Climat.Alerte -= Noter; Portefeuille.Avis -= Dire;
            var m = Climat.Maintenant;
            return $"{HeureJeu.Total:0.000} | {Portefeuille.Compte} {Portefeuille.Especes} {Portefeuille.Credit?.reste} | {string.Join(";", Portefeuille.Factures.Select(f => f.nom + f.montant + f.rappelee))} | {m.ciel} {m.temperature:0.00} | {string.Join(",", Enumerable.Range(0, 5).Select(k => Climat.Prevision(HeureJeu.Jour, k).ciel))} | {string.Join(";", alertes)}";
        }
        EtatTelephone.Enregistrer();
        int differents = 0; string exemple = "";
        for (int j = 30; j < 42; j++)
        {
            string x = Faire(true, j), y = Faire(false, j);
            if (x != y) { differents++; exemple = x + "\n" + y; } else if (exemple == "") exemple = x;
            await b.Image();
        }
        EtatTelephone.Charger();
        b.Vrai("dix heures d'un coup ou petit à petit : mêmes factures, mêmes prévisions", differents == 0, exemple);
    }
}
