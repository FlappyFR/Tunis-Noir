using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Balles dans les jambes, chutes et passants de la ville (docs/ZONES_DU_CORPS.md, étape 6).</summary>
public static class EssaisJambes
{
    private static Vector3 P => GensDEssai.Place;

    // Il marche droit devant lui pendant ce temps : sa plus grande vitesse
    private static async Awaitable<float> Vitesse(Banc b, EtatBlesse e, float voulue, float temps)
    {
        float mieux = 0f;
        for (float t = 0f; t < temps; t += Time.deltaTime)
        {
            e.Corps.Avancer(Vector3.right, voulue);
            await b.Image();
            if (t > 1f) mieux = Mathf.Max(mieux, e.Corps.Moteur.VitesseSol);
        }
        return mieux;
    }

    [Essai("Blesses", 330)]
    public static async Awaitable Jambes(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        // Chaque zone : ce qui se passe, puis la vitesse qui lui reste
        var cuisse = GensDEssai.Blessable(P);
        var mollet = GensDEssai.Blessable(P + Vector3.forward * 4f);
        var pied = GensDEssai.Blessable(P + Vector3.forward * 8f);
        var deux = GensDEssai.Blessable(P + Vector3.forward * 12f);
        await b.Attendre(0.3f);
        GensDEssai.Balle(cuisse.Corps, ZoneDuCorps.Cuisse, 0);
        GensDEssai.Balle(mollet.Corps, ZoneDuCorps.Mollet, 1);
        GensDEssai.Balle(pied.Corps, ZoneDuCorps.Pied, 0);
        GensDEssai.Balle(deux.Corps, ZoneDuCorps.Cuisse, 0);
        GensDEssai.Balle(deux.Corps, ZoneDuCorps.Mollet, 1);
        await b.Image(2);
        b.Vrai("Cuisse : il tombe", cuisse.Corps.Actuelle == CorpsPNJ.Phase.Effondre && cuisse.Actuel == EtatDuCorps.ATerre);
        b.Vrai("Mollet : un genou à terre, sans s'effondrer", mollet.Corps.Debout && mollet.EnDouleur && !mollet.PeutAgir);
        b.Vrai("Pied : il trébuche", pied.Corps.Debout && pied.EnDouleur);
        b.Vrai("Les deux jambes : il tombe et ne se relèvera pas", deux.Corps.Actuelle == CorpsPNJ.Phase.Effondre && deux.Rampe);
        float t0 = Time.time;
        await b.Jusqua(() => mollet.PeutAgir, 3f);
        b.Egal("Mollet : un genou à terre pendant 1,5 à 1,75 s", Time.time - t0, 1.65f, 0.2f);
        await b.Jusqua(() => cuisse.Corps.Actuelle == CorpsPNJ.Phase.SeReleve, 6f);
        b.Egal("Cuisse : au sol pendant 3 s", Time.time - t0, 3f, 0.4f);
        await b.Jusqua(() => cuisse.PeutAgir, 5f);
        b.Vrai("puis il se relève, boiteux", cuisse.Actuel == EtatDuCorps.Boiteux && cuisse.JambeMalade == 0, Time.time - t0);
        b.Vrai("les deux jambes : toujours au sol, conscient", deux.Corps.Allonge && deux.Conscient && deux.Actuel == EtatDuCorps.ATerre);
        float v = await Vitesse(b, cuisse, 5.5f, 3f);
        b.Vrai("Cuisse : 1,2 m/s au maximum", v < 1.26f && v > 1f, v);
        v = await Vitesse(b, mollet, 5.5f, 3f);
        b.Vrai("Mollet : 2,2 m/s au maximum, aucun sprint", v < 2.27f && v > 1.9f && mollet.Corps.Moteur.SprintInterdit, v);
        v = await Vitesse(b, pied, 5.5f, 3f);
        b.Vrai("Pied : 2,8 m/s au maximum", v < 2.87f && v > 2.4f, v);
        Vector3 de = deux.transform.position;
        t0 = Time.time;
        await Vitesse(b, deux, 1f, 5f);
        float moyenne = Vector3.Distance(de, deux.transform.position) / (Time.time - t0);
        b.Vrai("Les deux jambes : il rampe à 0,4 m/s", moyenne > 0.2f && moyenne < 0.45f && deux.Corps.PoseAuSol == Geste.Ramper, moyenne);
        GensDEssai.Vider();
    }

    [Essai("Blesses", 331)]
    public static async Awaitable Genou(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        // À l'arrêt, en marchant, en courant, en sprintant
        var gens = new List<(EtatBlesse e, float v)>();
        int i = 0;
        foreach (float v in new[] { 0f, 1.4f, 4.5f, 7f }) gens.Add((GensDEssai.Blessable(P + Vector3.forward * (3f * i++), 90f), v));
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            foreach (var (e, v) in gens) e.Corps.Avancer(v > 0f ? Vector3.right : Vector3.zero, v);
            await b.Image();
        }
        foreach (var (e, v) in gens) GensDEssai.Balle(e.Corps, ZoneDuCorps.Genou, 1, direction: Vector3.forward);
        await b.Image(2);
        foreach (var (e, v) in gens)
            b.Vrai($"Genou à {v:0.0} m/s : KO, il s'effondre, vivant", e.Actuel == EtatDuCorps.KO && e.Corps.Actuelle == CorpsPNJ.Phase.Effondre && e.Sante.PointsDeVie > 80f && e.HorsDeCombat, $"{e.Actuel}, {e.Sante.PointsDeVie:0.0}");
        await b.Attendre(7f);
        foreach (var (e, v) in gens)
            b.Vrai("il reste au sol, conscient", e.Actuel == EtatDuCorps.KO && e.Corps.Allonge && e.Conscient, e.Corps.PoseAuSol.ToString());
        foreach (var (e, v) in gens) { var m = e.GetComponent<MainPlaie>(); b.Note($"{e.Corps.PoseAuSol} : presse {m.Presse}, hors de portée {m.HorsDePortee}, main {m.Main}, écart {m.Ecart:0.00}"); }
        b.Vrai("une main sur son genou", gens[0].e.GetComponent<MainPlaie>().Presse || gens[1].e.GetComponent<MainPlaie>().Presse);
        GensDEssai.Vider();

        // Un seul plomb : pas de KO. Une balle de Glock à 20 m : KO
        var plomb = GensDEssai.Blessable(P);
        var loin = GensDEssai.Blessable(P + Vector3.forward * 3f);
        await b.Attendre(0.2f);
        GensDEssai.Balle(plomb.Corps, ZoneDuCorps.Genou, 1, 8f);
        GensDEssai.Balle(loin.Corps, ZoneDuCorps.Genou, 1, ConversionStats.DegatsParBalle(GensDEssai.Glock.Degats) * ConversionStats.FacteurDistance(20f, ConversionStats.Portee(GensDEssai.Glock.Portee)));
        await b.Image(2);
        b.Vrai("Un seul plomb au genou : il tombe, sans KO", plomb.Actuel == EtatDuCorps.ATerre && plomb.Corps.Actuelle == CorpsPNJ.Phase.Effondre, plomb.Actuel.ToString());
        b.Vrai("Balle de Glock au genou à 20 m : KO", loin.Actuel == EtatDuCorps.KO, loin.Actuel.ToString());
        await b.Jusqua(() => plomb.PeutAgir, 8f);
        b.Vrai("celui du plomb se relève", plomb.Actuel == EtatDuCorps.Boiteux);
        GensDEssai.Vider();
    }

    [Essai("Blesses", 332)]
    public static async Awaitable DernierSursaut(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        async Awaitable<CombattantPNJ> Tomber(float courage)
        {
            GensDEssai.Vider();
            var q = EssaisBras.Combattant(GensDEssai.PlaceDuTireur + Vector3.forward * 8f, courage: courage);
            q.Attaquer(b.Arme.transform);
            await b.Jusqua(() => q.GetComponent<ArmePNJ>().EstSortie && q.GetComponent<PostureTir>().EstLevee, 4f);
            GensDEssai.Balle(q.GetComponent<CorpsPNJ>(), ZoneDuCorps.Genou, 1);
            await b.Image(2);
            return q;
        }
        var c = await Tomber(0.5f);
        b.Vrai("Genou, courage 0,5 : arme lâchée, KO", c.GetComponent<ArmePNJ>().EnMain == null && c.GetComponent<EtatBlesse>().Actuel == EtatDuCorps.KO);
        await b.Attendre(5f);
        b.Vrai("il ne se bat plus", c.Choix == Decision.HorsCombat && !c.GetComponent<ArmePNJ>().EstSortie, c.Choix.ToString());

        c = await Tomber(0.9f);
        var a = c.GetComponent<ArmePNJ>();
        float t = await b.Jusqua(() => c.Choix == Decision.DernierSursaut, 6f);
        b.Vrai("Courage 0,9 : il rampe vers son arme", c.Choix == Decision.DernierSursaut, t);
        float d = a.Perdue != null ? Vector3.Distance(a.Perdue.transform.position, c.transform.position) : 0f;
        t = await b.Jusqua(() => a.EstSortie, 12f);
        b.Vrai("il la reprend", a.EstSortie, $"arme à {d:0.0} m, {t:0.0} s");
        c.Tire = true;
        t = await b.Jusqua(() => c.Tirs > 0, 6f);
        b.Vrai("et tire du sol", c.Tirs > 0 && !c.GetComponent<CorpsPNJ>().Debout && c.GetComponent<EtatBlesse>().Actuel == EtatDuCorps.KO, t);
        b.Arme.GetComponent<Sante>().RemettreANeuf();

        // La cuisse : il garde son arme et tire par terre
        GensDEssai.Vider();
        c = EssaisBras.Combattant(GensDEssai.PlaceDuTireur + Vector3.forward * 8f, courage: 0.85f, temperament: 0.8f); // moins courageux, il s'assoit et regarde sa plaie
        a = c.GetComponent<ArmePNJ>();
        c.Attaquer(b.Arme.transform);
        await b.Jusqua(() => a.EstSortie && a.Posture.EstLevee, 4f);
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.Cuisse, 1);
        c.GetComponent<EtatBlesse>().ResterAuSol(7f);
        await b.Jusqua(() => !c.GetComponent<CorpsPNJ>().Debout, 2f); // la balle met un instant à le faire tomber
        c.Tire = true;
        await b.Jusqua(() => c.Tirs > 0, 7f);
        b.Vrai("Cuisse : il garde son arme et tire du sol", a.EstSortie && c.Tirs > 0 && !c.GetComponent<CorpsPNJ>().Debout, c.Tirs);
        b.Arme.GetComponent<Sante>().RemettreANeuf();
        GensDEssai.Vider();
    }

    [Essai("Blesses", 333)]
    public static async Awaitable HuitCorps(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var gens = new List<EtatBlesse>();
        for (int i = 0; i < 20; i++) gens.Add(GensDEssai.Blessable(P + new Vector3((i % 5) * 1.6f - 3f, 0f, (i / 5) * 1.8f), nom: "Corps " + i));
        await b.Attendre(0.5f);
        foreach (var g in gens) { g.Sante.Tuer(); await b.Attendre(0.12f); }
        await b.Attendre(3.5f);
        b.Vrai("20 morts au sol : 8 corps physiques au plus", CorpsPNJ.NombreDeCorpsPhysiques <= 8, CorpsPNJ.NombreDeCorpsPhysiques);
        int figes = 0;
        foreach (var g in gens) if (g.Corps.Ragdoll.Fige) figes++;
        b.Vrai("les plus anciens sont figés, pas les derniers", figes >= 12 && gens[0].Corps.Ragdoll.Fige && !gens[19].Corps.Ragdoll.Fige, figes);
        GensDEssai.Balle(gens[0].Corps, ZoneDuCorps.Poumons);
        await b.Image(2);
        b.Vrai("une balle réveille un corps figé", !gens[0].Corps.Ragdoll.Fige);
        float debut = Time.realtimeSinceStartup;
        int images = 0;
        while (Time.realtimeSinceStartup - debut < 2f) { await b.Image(); images++; }
        b.Vrai("le jeu reste fluide (images par seconde)", images / 2f > 40f, images / 2f);
        GensDEssai.Vider();
    }

    [Essai("Blesses", 334)]
    public static async Awaitable PassantsDeLaVille(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var p = GensDEssai.Passant(P);
        FichePNJ.De(p.gameObject).Definir(0.35f, 0.8f, 0.5f, 75f, 1234); // de ceux qui paniquent : les autres se figent, s'accrochent ou serrent les dents
        await b.Image(3);
        b.Vrai("Un passant a le nouveau corps", p.Corps != null && p.Corps.Valide && p.Blesse != null);
        Vector3 de = p.transform.position;
        float v = 0f;
        await b.Jusqua(() => { v = Mathf.Max(v, p.Corps.Moteur.VitesseSol); return Vector3.Distance(p.transform.position, de) > 3f; }, 14f);
        b.Vrai("il se promène à une allure de piéton", Vector3.Distance(p.transform.position, de) > 3f && v > 1.1f && v < 1.75f, v);

        // Touché au bras : il a peur et s'enfuit
        GensDEssai.Balle(p.Corps, ZoneDuCorps.Bras, 0, tireur: b.Arme.gameObject);
        await b.Attendre(0.1f);
        b.Vrai("Touché au bras : il panique", p.CurrentState == PedestrianAI.State.Fleeing, p.CurrentState.ToString());
        b.Vrai("et il a repéré le tireur", p.ARepere(b.Arme.gameObject));
        await b.Attendre(2.5f);
        b.Vrai("il court", p.Corps.Moteur.VitesseSol > 4f, p.Corps.Moteur.VitesseSol);

        // La cuisse : il tombe, se relève et boite
        GensDEssai.Balle(p.Corps, ZoneDuCorps.Cuisse, 1, tireur: b.Arme.gameObject);
        await b.Jusqua(() => p.CurrentState == PedestrianAI.State.Ragdoll, 1.5f); // la balle met un instant à le faire tomber
        b.Vrai("Cuisse en pleine course : il tombe", p.CurrentState == PedestrianAI.State.Ragdoll, p.CurrentState.ToString());
        await b.Jusqua(() => !p.Corps.Debout, 2f);
        float releve = await b.Jusqua(() => p.Corps.Debout, 25f); // il a trop peur pour se relever tout de suite
        await b.Attendre(1.5f);
        float avant = Vector3.Distance(p.transform.position, b.Pos), vite = p.Corps.Moteur.VitesseSol;
        await b.Attendre(1f);
        float loin = Vector3.Distance(p.transform.position, b.Pos) - avant;
        b.Vrai("il se relève et s'éloigne en boitant", releve >= 0f && vite is > 0.8f and < 1.3f && loin > 0.4f, $"relevé en {releve:0.0} s, {vite:0.00} m/s, {loin:0.0} m plus loin, {p.CurrentState}");

        // Le crâne
        GensDEssai.Balle(p.Corps, ZoneDuCorps.Crane, tireur: b.Arme.gameObject);
        await b.Image(3);
        b.Vrai("Crâne : mort", p.IsDead && !p.EstKO, p.CurrentState.ToString());

        // Bousculé en courant, il tombe puis repart
        p = GensDEssai.Passant(P);
        await b.Attendre(0.3f);
        p.KnockDown(Vector3.forward * 4f + Vector3.up * 0.5f, 0.25f, 1f);
        await b.Image(2);
        b.Vrai("Bousculé : il tombe", p.CurrentState == PedestrianAI.State.Ragdoll);
        float t = await b.Jusqua(() => p.CurrentState is PedestrianAI.State.Walking or PedestrianAI.State.Idle, 9f);
        b.Vrai("et reprend sa balade", p.Corps.Debout, t);

        // Un KO reste là, vivant
        GensDEssai.Balle(p.Corps, ZoneDuCorps.Genou, 0, tireur: b.Arme.gameObject);
        await b.Image(3);
        b.Vrai("Genou : KO, vivant", p.EstKO && !p.IsDead);
        GensDEssai.Vider();
    }

    [Essai("PhotosBlesses", 339)]
    public static async Awaitable PhotosJambes(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur + Vector3.back * 6f);
        b.OuvrirPlanche(420, 380, 6, 4);
        void Photo(EtatBlesse q, Vector3 cote, float haut = 0.8f, float champ = 40f)
        {
            Vector3 c = q.Corps.Squelette.Bassin.position;
            c.y = haut;
            b.PhotoMonde(c + cote, c, champ);
        }
        Vector3 profil = new Vector3(0f, 0.3f, -3.6f), biais = new Vector3(-2.4f, 0.8f, -2.4f), haute = new Vector3(-1.4f, 2f, -1.6f);
        // Cuisse : chute, sol, relevé
        var e = GensDEssai.Blessable(P, 180f);
        await b.Attendre(0.3f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Cuisse, 0);
        foreach (float t in new[] { 0.3f, 0.35f, 1.9f }) { await b.Attendre(t); Photo(e, biais, 0.6f); }
        await b.Jusqua(() => e.Corps.Actuelle == CorpsPNJ.Phase.SeReleve, 5f);
        foreach (float t in new[] { 0.6f, 0.7f, 0.7f }) { await b.Attendre(t); Photo(e, biais, 0.7f); }
        await b.Jusqua(() => e.PeutAgir, 4f);
        // Il boite
        for (float t = 0f; t < 1.4f; t += Time.deltaTime) { e.Corps.Avancer(Vector3.right, 3f); await b.Image(); }
        for (int k = 0; k < 6; k++)
        {
            for (float t = 0f; t < 0.2f; t += Time.deltaTime) { e.Corps.Avancer(Vector3.right, 3f); await b.Image(); }
            Photo(e, profil);
        }
        // Mollet, pied
        GensDEssai.Vider();
        e = GensDEssai.Blessable(P, 180f);
        var pied = GensDEssai.Blessable(P + Vector3.forward * 6f, 180f);
        await b.Attendre(0.3f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Mollet, 1);
        await b.Attendre(0.8f);
        Photo(e, biais, 0.6f);
        await b.Attendre(0.4f);
        Photo(e, biais, 0.6f);
        GensDEssai.Balle(pied.Corps, ZoneDuCorps.Pied, 0);
        await b.Attendre(0.35f);
        Photo(pied, biais);
        // Genou : KO, il tient sa jambe
        GensDEssai.Vider();
        e = GensDEssai.Blessable(P, 180f);
        await b.Attendre(0.3f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Genou, 1);
        await b.Attendre(5f);
        Photo(e, biais, 0.3f); Photo(e, haute, 0.2f);
        // Il rampe
        GensDEssai.Vider();
        e = GensDEssai.Blessable(P, 180f);
        await b.Attendre(0.3f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Cuisse, 0);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Mollet, 1);
        await b.Jusqua(() => e.Corps.Allonge, 5f);
        for (float t = 0f; t < 3f; t += Time.deltaTime) { e.Corps.Avancer(Vector3.right, 1f); await b.Image(); }
        Photo(e, profil, 0.2f);
        b.FermerPlanche("blesses_jambes");
        GensDEssai.Vider();
    }

    [Essai("PhotosBlesses", 340)]
    public static async Awaitable PhotosAuSol(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur + Vector3.back * 6f);
        b.OuvrirPlanche(480, 420, 5, 2);
        void Photo(EtatBlesse q, Vector3 cote, float haut = 0.8f, float champ = 32f)
        {
            Vector3 p = q.Corps.Squelette.Bassin.position;
            p.y = haut;
            b.PhotoMonde(p + cote, p, champ);
        }
        Vector3 biais = new Vector3(-2.4f, 0.8f, -2.4f), haute = new Vector3(-1.4f, 2f, -1.6f);
        var e = GensDEssai.Blessable(P, 180f);
        await b.Attendre(0.3f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Genou, 1);
        foreach (float t in new[] { 2.5f, 1f, 1.5f }) { await b.Attendre(t); Photo(e, biais, 0.35f); }
        Photo(e, haute, 0.3f); Photo(e, new Vector3(0.6f, 0.5f, -3f), 0.35f);
        // Le dernier sursaut
        GensDEssai.Vider();
        var c = EssaisBras.Combattant(GensDEssai.PlaceDuTireur, courage: 0.9f);
        c.Attaquer(b.Arme.transform);
        await b.Jusqua(() => c.GetComponent<ArmePNJ>().EstSortie && c.GetComponent<PostureTir>().EstLevee, 4f);
        e = c.GetComponent<EtatBlesse>();
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Genou, 1);
        await b.Jusqua(() => c.Choix == Decision.DernierSursaut, 6f);
        await b.Attendre(0.9f);
        Photo(e, biais, 0.3f);
        float attente = await b.Jusqua(() => c.GetComponent<ArmePNJ>().EstSortie, 14f);
        b.Note($"arme reprise en {attente:0.0} s");
        await b.Attendre(0.1f);
        Photo(e, biais, 0.4f);
        c.Tire = true;
        attente = await b.Jusqua(() => c.Tirs > 0, 6f);
        b.Note($"premier tir {attente:0.0} s plus tard, face à {Vector3.Angle(c.transform.forward, b.Arme.transform.position - c.transform.position):0}°");
        Photo(e, biais, 0.4f); Photo(e, new Vector3(-0.6f, 0.4f, -3f), 0.4f); Photo(e, new Vector3(2.6f, 0.6f, -0.6f), 0.4f);
        b.FermerPlanche("blesses_ausol");
        b.Arme.GetComponent<Sante>().RemettreANeuf();
        GensDEssai.Vider();
    }
}
