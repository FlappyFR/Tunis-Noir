using System;
using UnityEngine;

/// <summary>Une personne pas encore au courant du danger, pour les essais.</summary>
public class GuetteurDEssai : IGuetteur { public bool repere; public bool ARepere(GameObject q) => repere; }

/// <summary>Ce qui arrive à une vraie personne touchée (docs/ZONES_DU_CORPS.md, étapes 4 à 6).</summary>
public static class EssaisBlesses
{
    private static Vector3 P => GensDEssai.Place;

    [Essai("Blesses", 310)]
    public static async Awaitable CraneEtCoeur(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Blessable(P);
        await b.Attendre(0.6f);
        int fini = 0;
        qui.Sante.HorsDeCombat += (s, a) => fini++;

        foreach (var z in new[] { ZoneDuCorps.Crane, ZoneDuCorps.Visage, ZoneDuCorps.Coeur })
        {
            qui.RemettreANeuf();
            await b.Attendre(0.4f);
            fini = 0;
            int sons = SonsDuJeu.NombreJoues;
            GensDEssai.Balle(qui.Corps, z);
            await b.Image(2);
            if (z == ZoneDuCorps.Coeur) { b.Vrai("Coeur : mort dans la même image", qui.Actuel == EtatDuCorps.Mort && fini == 1); await b.Jusqua(() => qui.Corps.Ragdoll.IsRagdoll, 1.5f); } // le corps met un instant à le savoir
            b.Vrai($"Glock, {z} : mort tout de suite, une seule annonce", qui.Actuel == EtatDuCorps.Mort && fini == 1 && !qui.Corps.Debout && qui.Corps.Ragdoll.IsRagdoll, $"{qui.Actuel}, {fini}");
            b.Vrai($"{z} : pas un cri, seulement l'impact", SonsDuJeu.NombreJoues - sons == 1, SonsDuJeu.NombreJoues - sons);
            b.Vrai($"{z} : état « Mort », priorité 100", qui.Corps.Etats.Corps != null && qui.Corps.Etats.Corps.Priorite == Priorites.HorsDeCombat, qui.Corps.Etats.Corps?.Nom);
            float t = await b.Jusqua(() => qui.Corps.Squelette.Tete.position.y < 0.45f, 3f);
            b.Vrai($"{z} : le corps est au sol en moins de 1,6 s", t < 1.6f, t);
            await b.Attendre(0.8f);
            b.Vrai($"{z} : il ne vole pas (moins de 1,6 m)", Vector3.Distance(Plat(qui.Corps.Squelette.Bassin.position), Plat(P)) < 1.6f, Vector3.Distance(Plat(qui.Corps.Squelette.Bassin.position), Plat(P)));
            b.Vrai($"{z} : les morts ne se tiennent pas la plaie", !qui.GetComponent<MainPlaie>().Presse && qui.Corps.Mains.Mains[0].Poids < 0.01f && qui.Corps.Mains.Mains[1].Poids < 0.01f);
        }

        // Arme trop faible : sonné, puis la deuxième tue
        qui.RemettreANeuf();
        await b.Attendre(0.4f);
        fini = 0;
        GensDEssai.Balle(qui.Corps, ZoneDuCorps.Crane, degats: EssaisZones.MP5);
        await b.Image(2);
        b.Vrai("MP5 au crâne : debout et sonné", qui.Corps.Debout && qui.Sonne && !qui.PeutAgir && qui.Actuel != EtatDuCorps.Mort, $"{qui.Sante.PointsDeVie:0.00}");
        Vector3 avant = qui.transform.position;
        float debut = Time.time;
        while (qui.Sonne && Time.time - debut < 4f) { qui.Corps.Avancer(Vector3.right, 3f); await b.Image(); }
        b.Egal("il l'est pendant 3 s", Time.time - debut, 3f, 0.15f);
        b.Vrai("et n'obéit à rien pendant ce temps", Vector3.Distance(avant, qui.transform.position) < 0.35f, Vector3.Distance(avant, qui.transform.position));
        for (float t = 0f; t < 1f; t += Time.deltaTime) { qui.Corps.Avancer(Vector3.right, 1.4f); await b.Image(); }
        b.Vrai("puis il repart", qui.Corps.Moteur.VitesseSol > 0.8f, qui.Corps.Moteur.VitesseSol);
        GensDEssai.Balle(qui.Corps, ZoneDuCorps.Crane, degats: EssaisZones.MP5);
        await b.Image(2);
        b.Vrai("La deuxième balle de MP5 tue", qui.Actuel == EtatDuCorps.Mort && fini == 1);

        // Surprise
        var e = qui;
        var seul = qui.Corps;
        var guet = new GuetteurDEssai();
        e.RemettreANeuf();
        e.Blessures.Guetteur = guet;
        await b.Attendre(0.4f);
        GensDEssai.Balle(seul, ZoneDuCorps.Crane, degats: EssaisZones.MP5, tireur: b.Arme.gameObject);
        await b.Image(2);
        b.Vrai("MP5, il n'a rien vu venir : mort d'une balle dans la tête", e.Actuel == EtatDuCorps.Mort && e.Blessures.Surpris);
        e.RemettreANeuf();
        guet.repere = true;
        await b.Attendre(0.3f);
        GensDEssai.Balle(seul, ZoneDuCorps.Crane, degats: EssaisZones.MP5, tireur: b.Arme.gameObject);
        await b.Image(2);
        b.Vrai("Il l'avait repéré : sonné seulement", e.Actuel != EtatDuCorps.Mort && e.Sonne);
        GensDEssai.Vider();
    }

    [Essai("Blesses", 311)]
    public static async Awaitable ReglesDImpact(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Blessable(P);
        await b.Attendre(0.6f);
        int fini = 0;
        qui.Sante.HorsDeCombat += (s, a) => fini++;

        // Deux balles dans la même image
        GensDEssai.Balle(qui.Corps, ZoneDuCorps.Poumons, degats: 60f);
        GensDEssai.Balle(qui.Corps, ZoneDuCorps.Poumons, degats: 60f);
        await b.Image(3);
        b.Vrai("Deux balles dans la même image : une seule annonce", fini == 1, fini);
        b.Vrai("À zéro point : agonie, pas la mort", qui.Actuel == EtatDuCorps.Agonie, qui.Actuel.ToString());
        b.Egal("Il lui reste 60 s", qui.ResteDAgonie, 60f, 0.5f);
        await b.Attendre(0.5f);
        GensDEssai.Balle(qui.Corps, ZoneDuCorps.Cuisse, 0);
        await b.Image(2);
        b.Vrai("Une balle pendant l'agonie tue, sans deuxième annonce", qui.Actuel == EtatDuCorps.Mort && fini == 1, $"{qui.Actuel}, {fini}");

        // 200 balles en caoutchouc
        qui.RemettreANeuf();
        await b.Attendre(0.3f);
        fini = 0;
        var zones = new[] { ZoneDuCorps.Crane, ZoneDuCorps.Visage, ZoneDuCorps.Coeur, ZoneDuCorps.Cou, ZoneDuCorps.Foie, ZoneDuCorps.Poumons, ZoneDuCorps.Ventre, ZoneDuCorps.Bassin, ZoneDuCorps.Cuisse, ZoneDuCorps.Genou };
        bool vivant = true;
        for (int i = 0; i < 200; i++)
        {
            var z = zones[i % zones.Length];
            qui.Blessures.Recevoir(new ImpactBalle
            {
                degatsImpact = 20f, type = TypeDeDegats.BalleCaoutchouc, point = P + Vector3.up, direction = Vector3.forward, poussee = 3f,
                touche = new ZonesDuCorps.Touche { corps = qui.Blessures.Zones, zone = z, peau = z, cote = 0, os = qui.Corps.Squelette.Bassin, derriere = ZoneDuCorps.Aucune },
            });
            vivant &= qui.EstVivant && qui.Sante.PointsDeVie >= 1f;
            if (i % 10 == 9) await b.Image();
        }
        b.Vrai("200 balles en caoutchouc : aucune mort", vivant && fini == 0, qui.Sante.PointsDeVie);
        b.Vrai("mais il est assommé, au sol", qui.Assomme && !qui.Corps.Debout);

        // Un enfant
        GensDEssai.Vider();
        var petit = GensDEssai.Blessable(P, nom: "Enfant");
        var fiche = petit.GetComponent<FichePNJ>();
        var champ = new UnityEditor.SerializedObject(fiche);
        champ.FindProperty("enfant").boolValue = true;
        champ.ApplyModifiedPropertiesWithoutUndo();
        await b.Attendre(0.4f);
        int touches = 0;
        for (int i = 0; i < 40; i++)
        {
            Vector3 vers = P + new Vector3(UnityEngine.Random.Range(-0.2f, 0.2f), UnityEngine.Random.Range(0.2f, 1.7f), 0f), de = P + new Vector3(0f, 1.4f, -1.2f);
            if (ArmeAFeu.Tracer(de, (vers - de).normalized, 20f, ~0, b.Arme.transform, out var h, out _, out _, out var t) && (t.corps != null || (h.collider != null && h.collider.transform.IsChildOf(petit.transform)))) touches++;
        }
        b.Vrai("Un enfant devant le canon n'est jamais touché", touches == 0, touches);
        champ.FindProperty("enfant").boolValue = false;
        champ.ApplyModifiedPropertiesWithoutUndo();
        touches = 0;
        for (int i = 0; i < 40; i++)
        {
            Vector3 vers = P + new Vector3(0f, UnityEngine.Random.Range(0.9f, 1.4f), 0f), de = P + new Vector3(0f, 1.4f, -1.2f);
            if (ArmeAFeu.Tracer(de, (vers - de).normalized, 20f, ~0, b.Arme.transform, out _, out _, out _, out var t) && t.corps != null) touches++;
        }
        b.Vrai("(un adulte au même endroit, toujours)", touches == 40, touches);
        GensDEssai.Vider();
    }

    [Essai("Blesses", 312)]
    public static async Awaitable ChocEtSang(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Blessable(P);
        var r = qui.GetComponent<ReactionImpact>();
        await b.Attendre(0.6f);
        foreach (var (z, c) in new[] { (ZoneDuCorps.Poumons, -1), (ZoneDuCorps.Epaule, 0), (ZoneDuCorps.Bras, 1) })
        {
            qui.RemettreANeuf();
            await b.Attendre(0.4f);
            GensDEssai.Balle(qui.Corps, z, c);
            float fort = 0f, debut = Time.time;
            while (Time.time - debut < 0.29f) { await b.Image(); fort = Mathf.Max(fort, r.Sursaut); }
            await b.Attendre(0.06f);
            b.Vrai($"{z} : l'os part avec la balle (2 à 15 cm)", r.Ecart > 0.02f && r.Ecart < 0.15f, r.Ecart);
            b.Vrai($"{z} : revenu en 0,3 s", r.Sursaut < 0.05f && fort > 0.7f, r.Sursaut);
            float l0 = Sang.LargeurDe(qui.Blessures.DernierePlaie);
            await b.Attendre(1.5f);
            float l1 = Sang.LargeurDe(qui.Blessures.DernierePlaie);
            b.Vrai($"{z} : la tache grandit doucement", l0 > 0f && l1 > l0 + 0.004f && l1 < 0.2f, $"{l0 * 100f:0.0} puis {l1 * 100f:0.0} cm");
        }
        Sang.Visible = false;
        GensDEssai.Balle(qui.Corps, ZoneDuCorps.Ventre);
        await b.Image(2);
        b.Vrai("Option sans sang : plus aucune tache", Sang.NombreSurLesCorps == 0, Sang.NombreSurLesCorps);
        Sang.Visible = true;
        GensDEssai.Vider();
    }

    private static Vector3 Plat(Vector3 v) { v.y = 0f; return v; }

    [Essai("PhotosBlesses", 318)]
    public static async Awaitable PhotosMain(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Blessable(P);
        await b.Attendre(0.6f);
        b.OuvrirPlanche(420, 420, 5, 4);
        foreach (var (z, c) in new[] { (ZoneDuCorps.Ventre, -1), (ZoneDuCorps.Poumons, -1), (ZoneDuCorps.Epaule, 0), (ZoneDuCorps.Cou, -1) })
        {
            qui.RemettreANeuf();
            await b.Attendre(0.5f);
            GensDEssai.Balle(qui.Corps, z, c);
            var p = qui.Blessures.DernierePlaie;
            float debut = Time.time;
            foreach (float t in new[] { 0.12f, 1.2f, 2.4f, 5f })
            {
                bool regarde = false;
                while (Time.time - debut < t && !regarde) { await b.Image(); regarde = t > 4f && qui.GetComponent<MainPlaie>().RegardeSaMain && qui.GetComponent<MainPlaie>().TempsDuRegard > 0.45f; }
                if (z == ZoneDuCorps.Epaule)
                {
                    string L(Transform o) => qui.transform.InverseTransformPoint(o.position).ToString("0.00");
                    var br = qui.Corps.Squelette.Bras[1];
                    b.Note($"t {t} main {qui.GetComponent<MainPlaie>().Main} épaule {L(br.haut)} coude {L(br.milieu)} poignet {L(br.bas)} plaie {qui.transform.InverseTransformPoint(p.Point):0.00} poids {qui.Corps.Mains.Mains[1].Poids:0.00} manque {qui.Corps.Mains.Mains[1].Manque:0.00}");
                }
                b.PhotoMonde(p.Point + new Vector3(0.35f, 0.15f, -1.15f), p.Point + (regarde ? Vector3.up * 0.15f : Vector3.zero), 34f);
            }
            b.PhotoMonde(p.Point + new Vector3(-0.9f, 0.1f, -0.75f), p.Point, 34f);
        }
        b.FermerPlanche("blesses_main");
        GensDEssai.Vider();
    }

    [Essai("PhotosBlesses", 319)]
    public static async Awaitable PhotosCrane(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var qui = GensDEssai.Blessable(P);
        await b.Attendre(0.6f);
        Vector3 c = P + Vector3.up * 0.85f;
        b.OuvrirPlanche(420, 420, 5, 4);
        async Awaitable Suite(ZoneDuCorps z, float degats, float[] temps, int cote = -1)
        {
            qui.RemettreANeuf();
            await b.Attendre(0.5f);
            GensDEssai.Balle(qui.Corps, z, cote, degats);
            float debut = Time.time;
            foreach (float t in temps)
            {
                while (Time.time - debut < t) await b.Image();
                b.PhotoMonde(c + new Vector3(2.6f, 0.5f, -2.4f), c - Vector3.up * 0.1f, 36f);
            }
        }
        await Suite(ZoneDuCorps.Crane, 18.49f, new[] { 0.05f, 0.25f, 0.5f, 0.9f, 1.8f });
        await Suite(ZoneDuCorps.Crane, 15.21f, new[] { 0.05f, 0.4f, 1f, 1.8f, 2.6f });
        await Suite(ZoneDuCorps.Ventre, 18.49f, new[] { 0.05f, 0.5f, 1.5f, 6f, 12f });
        await Suite(ZoneDuCorps.Poumons, 70f, new[] { 0.1f, 0.6f, 1.5f, 3f, 5f }); 
        b.FermerPlanche("blesses_crane");
        GensDEssai.Vider();
    }
}
