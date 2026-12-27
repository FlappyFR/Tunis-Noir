using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Météo (docs/TELEPHONE.md, partie 10).</summary>
public static class EssaisMeteo
{
    private const string G = "Météo";

    [Essai(G, 520)]
    public static async Awaitable MilleJoursDeMeteo(Banc b)
    {
        await EssaisNotifications.Poche(b);
        int[] justes = new int[5];
        bool unCran = true;
        for (int j = 1; j <= 1000; j++)
            for (int k = 0; k < 5; k++)
            {
                var p = Climat.Prevision(j, k);
                var vrai = Climat.Jour(j + k);
                if (p.ciel == vrai.ciel) justes[k]++;
                else unCran &= p.ciel == Climat.Voisin(vrai.ciel, true, Calendrier.SaisonDe(j + k)) || p.ciel == Climat.Voisin(vrai.ciel, false, Calendrier.SaisonDe(j + k));
            }
        await b.Image();
        b.Vrai("la prévision du lendemain est juste entre 82 et 88 %", justes[1] >= 820 && justes[1] <= 880, $"{justes[1] / 10f:0.0} %");
        b.Vrai("aujourd'hui 95, puis 75, 65 et 55 %", Mathf.Abs(justes[0] - 950) < 30 && Mathf.Abs(justes[2] - 750) < 45 && Mathf.Abs(justes[3] - 650) < 45 && Mathf.Abs(justes[4] - 550) < 48, string.Join(", ", justes.Select(x => (x / 10f).ToString("0.0"))));
        b.Vrai("fausse, elle se trompe d'un cran", unCran);
        // Les températures de chaque saison, sur trois ans
        var attendu = new[] { (8f, 16f), (12f, 22f), (22f, 33f), (16f, 26f) };
        var s = new (float bas, float haut, int n)[4];
        var ciels = new Dictionary<Ciel, int>[4];
        for (int i = 0; i < 4; i++) ciels[i] = new Dictionary<Ciel, int>();
        float saut = 0f;
        for (int j = 1; j <= 1096; j++)
        {
            int k = (int)Calendrier.SaisonDe(j); var d = Climat.Jour(j);
            s[k] = (s[k].bas + d.minimum, s[k].haut + d.maximum, s[k].n + 1);
            ciels[k][d.ciel] = ciels[k].GetValueOrDefault(d.ciel) + 1;
        }
        for (double t = 24d; t < 24d * 365d; t += 0.25d) if (Climat.A(t).ciel != Ciel.Orage && Climat.A(t + 0.25d).ciel != Ciel.Orage) saut = Mathf.Max(saut, Mathf.Abs(Climat.A(t).temperature - Climat.A(t + 0.25d).temperature));
        for (int i = 0; i < 4; i++)
        {
            float bas = s[i].bas / s[i].n, haut = s[i].haut / s[i].n;
            b.Vrai($"{(Saison)i} : proche de {attendu[i].Item1:0}° et {attendu[i].Item2:0}°", Mathf.Abs(bas - attendu[i].Item1) < 2.6f && Mathf.Abs(haut - attendu[i].Item2) < 2.6f, $"{bas:0.0}° et {haut:0.0}° ; " + string.Join(", ", ciels[i].OrderByDescending(x => x.Value).Take(4).Select(x => $"{Climat.Nom(x.Key)} {x.Value * 100 / s[i].n} %")));
        }
        b.Vrai("la température ne saute pas d'un quart d'heure à l'autre", saut < 1.2f, $"{saut:0.00}° au plus");
    }

    [Essai(G, 521)]
    public static async Awaitable AlertesDeMeteo(Banc b)
    {
        var t = await EssaisNotifications.Poche(b);
        HeureJeu.Regler(200, 0.5f); Climat.Recaler();
        var recues = new List<(double quand, Climat.Evenement e)>();
        void Noter(Climat.Evenement e) => recues.Add((HeureJeu.Total, e));
        Climat.Alerte += Noter;
        // Un an, par bonds irréguliers : chaque alerte arrive trois heures avant, une seule fois
        var r = new System.Random(3);
        double fin = HeureJeu.Total + 365d * 24d;
        while (HeureJeu.Total < fin) HeureJeu.Avancer(r.NextDouble() * 30d);
        await b.Image();
        int attendues = 0;
        for (int j = 200; j < 200 + 365; j++) { var e = Climat.EvenementDu(j); if (e != null && e.Value.Quoi != Climat.Genre.MerAgitee && e.Value.Debut - 3d > 200 * 24d + 0.5d) attendues++; }
        int nettes = recues.Count(x => x.e.Quoi != Climat.Genre.MerAgitee && x.e.Debut < (200 + 365) * 24d);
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
        var vus = new[] { (Ciel.GrandSoleil, 14f), (Ciel.Eclaircies, 21f), (Ciel.Pluie, 12f), (Ciel.Orage, 0f), (Ciel.VentDeSable, 14f), (Ciel.Canicule, 9f) };
        t.Sortir(); await b.Jusqua(() => t.Pret, 2f);
        int i = 0;
        foreach (var (ciel, heure) in vus)
        {
            int jour = 20 + i * 7;
            Climat.Imposer(jour, ciel);
            HeureJeu.Regler(jour, heure > 0f ? heure : (float)(Climat.EvenementDu(jour).Value.Debut % 24d) + 0.5f); Climat.Recaler();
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
        b.Vrai("les écrans sont là", i == 6);
        t.RangerTout(true); await b.Attendre(0.2f);
    }

    // Attendre 10 heures d'un coup, ou les laisser passer : la même chose, factures et prévisions
    [Essai(G, 523)]
    public static async Awaitable DixHeuresPareilles(Banc b)
    {
        await EssaisNotifications.Poche(b);
        string Faire(bool dUnCoup, int jour)
        {
            EtatTelephone.Charger();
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
