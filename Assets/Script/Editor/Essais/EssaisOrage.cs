using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>L'orage : éclairs, tonnerre, coupures, grêle (docs/METEO.md, parties 2 et 10).</summary>
public static class EssaisOrage
{
    private const string G = "Orage";
    private static Vector3 Ici(float x, float y, float z) => EssaisPluie.Ici(x, y, z);
    private static void Rendre() { foreach (var p in ReseauElectrique.Pannes.ToArray()) ReseauElectrique.Retablir(p.quartier); EssaisPluie.Rendre(); }

    [Essai(G, 570)]
    public static async Awaitable GreleEtCoupures(Banc b)
    {
        await b.Placer(Ici(2f, 0.05f, 20f), 0f);
        try
        {
            int n = 1000, greles = 0, coupures = 0; float court = 99f, longue = 0f; bool pareil = true, tot = true;
            for (int i = 0; i < n; i++)
            {
                double debut = 24d * i + 13d + i % 8;
                Foudre.Commencer(debut); var g = Foudre.D.greleDe; var p = ReseauElectrique.Pannes.LastOrDefault(x => x.de > debut);
                if (g >= 0d) { greles++; tot &= g > debut && g < debut + 1d; }
                if (p != null) { coupures++; float m = (float)((p.fin - p.de) * 150d / 60d); (court, longue) = (Mathf.Min(court, m), Mathf.Max(longue, m)); }
                double fin = p?.fin ?? 0d; ReseauElectrique.Retablir(p?.quartier ?? "");
                if (i % 50 == 0) { Foudre.Commencer(debut); var q = ReseauElectrique.Pannes.LastOrDefault(x => x.de > debut); pareil &= Foudre.D.greleDe == g && (q?.fin ?? 0d) == fin; ReseauElectrique.Retablir(q?.quartier ?? ""); }
            }
            b.Egal("il grêle une fois sur quatre", greles * 100f / n, 25f, 3.5f);
            b.Egal("35 orages sur cent coupent le courant", coupures * 100f / n, 35f, 4f);
            b.Vrai("pendant 3 à 8 minutes", court >= 3f && longue <= 8.001f && longue > 7f, $"{court:0.0} à {longue:0.0}");
            b.Vrai("même orage, même tirage", pareil && tot);
        }
        finally { Rendre(); }
    }

    [Essai(G, 571)]
    public static async Awaitable EclairsEtTonnerre(Banc b)
    {
        var flashs = new List<float>(); var tonnerres = new List<(float t, float km)>(); int eclairs = 0;
        void F() => flashs.Add(Time.time); void T(float km) => tonnerres.Add((Time.time, km)); void E(Vector3 p, float km) => eclairs++;
        Foudre.Flash += F; Foudre.Tonnerre += T; Foudre.EclairVu += E;
        int ParSeconde() { int pire = 0; for (int i = 0; i < flashs.Count; i++) pire = Mathf.Max(pire, flashs.Count(x => x >= flashs[i] - 0.001f && x < flashs[i] + 1f)); return pire; }
        try
        {
            await b.Placer(Ici(2f, 0.05f, 20f), 0f);
            await EssaisPluie.Temps(b, Ciel.Orage);
            float debut = Time.time, retard = Foudre.Declencher(1f, 40f);
            b.Egal("à 1 km, le tonnerre arrive 2,9 s après", retard, 2.94f, 0.02f);
            await b.Jusqua(() => tonnerres.Count > 0, 4f);
            b.Egal("on l'entend à ce moment-là", tonnerres.Count > 0 ? tonnerres[0].t - debut : 0f, retard, 0.04f);
            b.Vrai("il couvre les bruits", SensMeteo.TonnerreEnCours);
            // Vingt éclairs d'un coup : les flashs s'espacent quand même
            await b.Attendre(1.5f); flashs.Clear();
            for (int i = 0; i < 6; i++) { Foudre.Declencher(2f); await b.Attendre(0.2f); }
            await b.Attendre(6f);
            b.Vrai("jamais plus de trois flashs par seconde", flashs.Count >= 6 && ParSeconde() <= 3, $"{ParSeconde()} au pire, {flashs.Count} flashs");
            // Trois minutes d'orage, en accéléré
            eclairs = 0; flashs.Clear(); float t0 = Time.time; Time.timeScale = 8f;
            await b.Jusqua(() => Time.time - t0 > 240f, 260f); Time.timeScale = 1f;
            float parMinute = eclairs / ((Time.time - t0) / 60f);
            b.Vrai("un à trois éclairs par minute", parMinute is >= 1f and <= 3f, parMinute);
            b.Vrai("et toujours trois flashs par seconde au plus", ParSeconde() <= 3, ParSeconde());
        }
        finally { Time.timeScale = 1f; Foudre.Flash -= F; Foudre.Tonnerre -= T; Foudre.EclairVu -= E; Rendre(); }
    }

    [Essai(G, 572)]
    public static async Awaitable LOrageArrive(Banc b)
    {
        float entendu = -1f; float gouttes = -1f; void T(float km) { if (entendu < 0f) entendu = (float)HeureJeu.Total; }
        try
        {
            await b.Placer(Ici(2f, 0.05f, 20f), 0f);
            EssaisCiel.Mettre(Ciel.GrandSoleil, 12f); SolMouille.Secher();
            Climat.Imposer(HeureJeu.Jour, Ciel.Orage, 14f, 2f);
            // Le moment exact des premières gouttes, lu dans le calendrier
            double pluie = HeureJeu.Total; while (Meteo.A(pluie).pluie < 0.3f && pluie < HeureJeu.Total + 6d) pluie += 0.005d;
            HeureJeu.Regler(HeureJeu.Jour, (float)(pluie % 24d) - 1.3f); await b.Attendre(1.2f);
            b.Egal("trois minutes avant, rien", Foudre.Approche, 0f, 0.01f);
            HeureJeu.Regler(HeureJeu.Jour, (float)(pluie % 24d) - 75f / 150f); await b.Attendre(1.2f);
            b.Vrai("puis le ciel vire au violet", Foudre.Approche > 0.5f && Meteo.Etat.pluie < 0.1f, Foudre.Approche);
            b.PhotoVue();
            double attendu = pluie - 60d / 150d;
            Foudre.Tonnerre += T;
            await b.Jusqua(() => entendu >= 0f, 20f);
            b.Egal("premier grondement 60 s avant la pluie", (float)((pluie - entendu) * 150d), 60f, 4f);
            HeureJeu.Regler(HeureJeu.Jour, (float)(pluie % 24d) + 0.8f); await b.Attendre(0.5f);
            b.Vrai("l'orage est là", Meteo.Etat.orage && Foudre.D.enCours);
            // Sauvegarder en plein orage
            var d = Foudre.D; ReseauElectrique.Couper("la ville", HeureJeu.Total, 5f, "essai"); await b.Image(2);
            string avant = $"{d.debut:0.000000} {d.greleDe:0.000000} {d.eclairs} {ReseauElectrique.Coupee("la ville")} {SolMouille.D.humidite:0.000} {SolMouille.D.plein:0.00}";
            EtatTelephone.Enregistrer(); Foudre.D.debut = 0d; ReseauElectrique.Retablir("la ville"); SolMouille.Secher(); EtatTelephone.Charger(); await b.Image(2);
            d = Foudre.D; string apres = $"{d.debut:0.000000} {d.greleDe:0.000000} {d.eclairs} {ReseauElectrique.Coupee("la ville")} {SolMouille.D.humidite:0.000} {SolMouille.D.plein:0.00}";
            b.Vrai("recharger en plein orage : même orage, même coupure, même eau", avant == apres, $"{avant} | {apres}");
        }
        finally { Foudre.Tonnerre -= T; Rendre(); }
    }

    [Essai(G, 573)]
    public static async Awaitable LaRueSansCourant(Banc b)
    {
        try
        {
            await b.Placer(Ici(2f, 0.05f, 12f), 0f);
            await EssaisPluie.Temps(b, Ciel.Orage, 22f);
            string q = Quartier.De(Ici(4.6f, 6f, 12f));
            foreach (var x in ReseauElectrique.Pannes.ToArray()) ReseauElectrique.Retablir(x.quartier); // celle que cet orage a peut-être tirée au sort
            List<LumiereDeNuit> rue = Object.FindObjectsByType<LumiereDeNuit>(FindObjectsInactive.Exclude).Where(l => Quartier.De(l.transform.position) == q && l.name != "Fenêtre de chambre").ToList(); // les chambres dorment dès 20 h 30
            await b.Attendre(1.2f);
            b.Vrai("la nuit, les lampadaires éclairent", rue.Count > 3 && rue.All(l => l.Allumee), rue.Count);
            b.OuvrirPlanche(560, 420, 3, 1); b.PhotoVue();
            ReseauElectrique.Couper(q, HeureJeu.Total, 3f, "essai"); await b.Image(3);
            b.Egal("coupure : tout s'éteint d'un coup", rue.Count(l => l.Allumee), 0);
            b.PhotoVue();
            Foudre.Declencher(0.7f, 20f); await b.Image(2);
            b.Vrai("un éclair", CielMeteo.Eclair > 0.5f, CielMeteo.Eclair);
            b.PhotoVue(); b.FermerPlanche("orage_coupure");
            HeureJeu.Avancer(3.2d * 60d / 150d); await b.Attendre(1.2f);
            b.Vrai("trois minutes plus tard, il revient", rue.All(l => l.Allumee), rue.Count(l => l.Allumee));
        }
        finally { Rendre(); }
    }

    [Essai(G, 574)]
    public static async Awaitable JamaisSurQuelquun(Banc b)
    {
        int touches = 0; void Sur(PointDeFoudre p) => touches++;
        Foudre.Tombee += Sur; var ailleurs = new List<GameObject>();
        try
        {
            var p = PointDeFoudre.Tous.First();
            foreach (var r in Reconnaissance.Tous.ToArray()) if (Vector3.ProjectOnPlane(r.transform.position - p.transform.position, Vector3.up).magnitude < 32f) { r.gameObject.SetActive(false); ailleurs.Add(r.gameObject); } // le vendeur du carrefour la retient, comme prévu
            await b.Placer(Ici(-20f, 0.2f, 80f), 0f);
            await EssaisPluie.Temps(b, Ciel.Orage);
            b.Vrai("quelqu'un à 25 m : interdit", !p.Libre); Foudre.Declencher(-1f, -1f, p); await b.Image();
            b.Egal("elle ne tombe pas là", touches, 0);
            await b.Placer(Ici(-3f, 0.2f, 60f), -20f); await b.Attendre(0.3f);
            b.Vrai("personne à 30 m : permis", p.Libre, string.Join(", ", PedestrianAI.All.Select(x => (x.name, x.BodyPosition)).Concat(CorpsPNJ.Tous.Select(x => (x.name, x.transform.position))).Concat(EnterableVehicle.All.Select(x => (x.name, x.transform.position))).Where(x => Vector3.ProjectOnPlane(x.Item2 - p.transform.position, Vector3.up).magnitude < 30f).Select(x => $"{x.name} {x.Item2 - Ici(0f, 0f, 0f)}").Distinct())); Foudre.Declencher(-1f, -1f, p); await b.FinImage();
            b.Egal("elle tombe sur le pylône", touches, 1);
            b.OuvrirPlanche(560, 420, 2, 1); b.PhotoMonde(Ici(-3f, 1.7f, 60f), Ici(-20f, 14f, 105f), 60f);
            await b.Attendre(2f); await EssaisPluie.Temps(b, Ciel.Orage, 22f); Foudre.Declencher(1.5f, -15f); await b.FinImage(); b.PhotoMonde(Ici(-3f, 1.7f, 10f), Ici(-20f, 12f, 70f), 60f); b.FermerPlanche("orage_eclair");
            // Éclairs réduits : une lueur, jamais un coup
            OptionsDuJoueur.Actuelles.eclairsReduits = true; await b.Attendre(1.5f);
            Foudre.Declencher(0.5f); float haut = 0f, saut = 0f, avant = CielMeteo.Eclair;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { await b.Image(); haut = Mathf.Max(haut, CielMeteo.Eclair); saut = Mathf.Max(saut, CielMeteo.Eclair - avant); avant = CielMeteo.Eclair; }
            b.Vrai("éclairs réduits : trois fois plus faible, sans à-coup", haut is > 0.05f and <= 0.31f && saut < 0.02f, $"{haut:0.00}, {saut:0.000} par image");
        }
        finally { OptionsDuJoueur.Actuelles.eclairsReduits = false; Foudre.Tombee -= Sur; foreach (var o in ailleurs) if (o != null) o.SetActive(true); Rendre(); }
    }

    [Essai(G, 575)]
    public static async Awaitable IlGrele(Banc b)
    {
        EnterableVehicle v = null;
        try
        {
            await b.Placer(Ici(-1f, 0.05f, 66f), 25f);
            await EssaisPluie.Temps(b, Ciel.Orage);
            v = EssaisVie.Voiture("Carthago406/Carthago406", Ici(2.4f, 0.1f, 72f)).GetComponent<EnterableVehicle>();
            var qui = GensDEssai.Passant(Ici(5.4f, 0.2f, 76f), 180f, 20f); FichePNJ.De(qui.gameObject).NombrePersonnel = 5;
            CarteAbri.Refaire(); await b.Attendre(1f);
            double de = HeureJeu.Total; Foudre.Greler();
            await b.Jusqua(() => CartonPareBrise.Tous.Any(c => c.Pose), 12f);
            b.Vrai("quelqu'un protège le pare-brise avec un carton", CartonPareBrise.Tous.Any(c => c.Pose));
            await b.Attendre(5f);
            b.OuvrirPlanche(620, 480, 2, 1); b.PhotoMonde(Ici(-0.8f, 1.8f, 77f), Ici(2.6f, 0.9f, 72.6f), 48f); b.PhotoMonde(Ici(-3f, 1.7f, 64f), Ici(2.4f, 0.4f, 73f), 55f); b.FermerPlanche("orage_grele");
            await b.Attendre(6f);
            b.Vrai("les voitures dehors gardent de petites bosses", v.GetComponent<VehicleDeformation>().Grelons > 3 && v.GetComponent<VehicleDeformation>().Level == VehicleDamageLevel.Intact, v.GetComponent<VehicleDeformation>().Grelons);
            b.Vrai("la grêle blanchit le sol", SolMouille.Grele > 0.35f, SolMouille.Grele);
            HeureJeu.Regler(HeureJeu.Jour, (float)((de + 39d / 150d) % 24d)); await b.Image(2); bool encore = Foudre.Grele;
            HeureJeu.Regler(HeureJeu.Jour, (float)((de + 41d / 150d) % 24d)); await b.Image(2);
            b.Vrai("elle dure 40 s", encore && !Foudre.Grele);
            await b.Attendre(0.5f); b.Egal("il lâche son carton", CartonPareBrise.Tous.Count, 0);
        }
        finally { GensDEssai.Vider(); foreach (var o in Object.FindObjectsByType<ObjetOublie>(FindObjectsInactive.Exclude)) Object.DestroyImmediate(o.gameObject); if (v != null) Object.DestroyImmediate(v.gameObject); Rendre(); }
    }
}
