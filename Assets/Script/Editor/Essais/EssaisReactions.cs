using System.Collections.Generic;
using UnityEngine;

/// <summary>Personne ne tombe pareil (docs/REACTIONS_AUX_BALLES.md) : calcul, adrénaline, délai, pas, chutes, suite.</summary>
public static class EssaisReactions
{
    private const string G = "Reactions";
    private static TableDesReactions T => ReglagesReactions.ParDefaut.table;
    private const float Glock = 18.49f;

    [Essai(G, 340)]
    public static async Awaitable CinqPersonnes(Banc b)
    {
        // Le tableau du document : une balle de Glock dans le ventre
        foreach (var (nom, p, adrenaline, secousse, delai, reaction) in new[]
        {
            ("Jeune guetteur surpris", new ProfilCorps(0.2f, 0.3f, 58f), 0f, 28.4f, 0f, Reaction.Tombe),
            ("Passant qui a entendu un tir", new ProfilCorps(0.4f, 0.5f, 72f), 20f, 18.8f, 0.42f, Reaction.Vacille),
            ("Garde en plein combat", new ProfilCorps(0.5f, 0.6f, 90f), 50f, 12.4f, 1.125f, Reaction.Recule),
            ("Docker en pleine bagarre", new ProfilCorps(0.6f, 0.9f, 95f), 70f, 9.4f, 1.68f, Reaction.Encaisse),
            ("Chef au milieu d'une fusillade", new ProfilCorps(0.9f, 0.6f, 80f), 90f, 9.5f, 2.565f, Reaction.Encaisse),
        })
        {
            var r = CalculReaction.Calculer(p, ZoneDuCorps.Ventre, Glock, adrenaline, 0f, T);
            b.Egal(nom + " : secousse", r.secousse, secousse, secousse * 0.01f);
            b.Egal(nom + " : délai", r.delai, delai, Mathf.Max(0.001f, delai * 0.01f));
            b.Egal(nom + " : réaction", r.reaction, reaction);
        }

        // Surpris : aucun délai, où que ce soit
        bool zero = true;
        foreach (ZoneDuCorps z in System.Enum.GetValues(typeof(ZoneDuCorps)))
            for (float c = 0f; c <= 1f; c += 0.1f) zero &= CalculReaction.Calculer(new ProfilCorps(c, c, 75f), z, 30f, 0f, 0f, T).delai == 0f;
        b.Vrai("Une cible surprise a toujours un délai de 0", zero);

        // Le chef, trois balles au ventre à la suite
        var chef = new ProfilCorps(0.9f, 0.6f, 80f);
        float a = 90f, douleur = 0f, pris = 0f;
        foreach (float attendu in new[] { 2.6f, 2.3f, 0.2f })
        {
            var r = CalculReaction.Calculer(chef, ZoneDuCorps.Ventre, Glock, a, douleur, T, 1f, pris);
            b.Egal("Le chef, délai de cette balle", r.delai, attendu, 0.1f);
            a = Mathf.Min(100f, a + 25f);
            douleur += r.douleurEnPlus;
            pris += r.delai;
        }

        // Aucune limite dépassée, quels que soient la personne, la zone et le moment
        float plusLong = 0f, plusLongEnTout = 0f, chuteLente = 0f;
        for (int i = 0; i < 3000; i++)
        {
            var p = new ProfilCorps(Random.value, Random.value, Random.Range(45f, 120f));
            float total = 0f, mal = 0f, adr = Random.Range(0f, 100f);
            for (int k = 0; k < 6; k++)
            {
                var r = CalculReaction.Calculer(p, (ZoneDuCorps)Random.Range(1, 17), Random.Range(2f, 60f), adr, mal, T, Random.Range(0.85f, 1.15f), total);
                total += r.delaiDuCri;
                plusLong = Mathf.Max(plusLong, r.delaiDuCri);
                if (r.reaction == Reaction.Tombe) chuteLente = Mathf.Max(chuteLente, r.delai);
                mal = Mathf.Min(100f, mal + r.douleurEnPlus);
                adr = Mathf.Min(100f, adr + 25f);
            }
            plusLongEnTout = Mathf.Max(plusLongEnTout, total);
        }
        b.Vrai("Aucun délai de plus de 3 s", plusLong <= 3f && plusLong > 2f, plusLong);
        b.Vrai("Jamais plus de 5 s en tout", plusLongEnTout <= 5.001f, plusLongEnTout);
        b.Vrai("Quand il doit tomber, ses jambes cèdent en 0,5 s au plus", chuteLente <= 0.5f, chuteLente);
        b.Vrai("Au-delà de 60 de douleur, plus aucun délai", CalculReaction.Calculer(chef, ZoneDuCorps.Ventre, Glock, 100f, 61f, T).delai == 0f);
        var genou = CalculReaction.Calculer(chef, ZoneDuCorps.Genou, Glock, 100f, 0f, T);
        b.Vrai("Genou à 100 d'adrénaline : la jambe lâche tout de suite, le cri attend", genou.delai == 0f && genou.reaction == Reaction.Tombe && genou.delaiDuCri > 1f, genou.delaiDuCri);

        // Dix personnes de la rue touchées au hasard : le bon dosage
        var compte = new Dictionary<Reaction, int>();
        var zones = new[] { ZoneDuCorps.Poumons, ZoneDuCorps.Ventre, ZoneDuCorps.Ventre, ZoneDuCorps.Poumons, ZoneDuCorps.Bras, ZoneDuCorps.Bassin, ZoneDuCorps.Cuisse, ZoneDuCorps.Epaule, ZoneDuCorps.Mollet, ZoneDuCorps.Main };
        var o = new GameObject("Fiche");
        var f = o.AddComponent<FichePNJ>();
        for (int i = 0; i < 4000; i++)
        {
            f.NombrePersonnel = i + 1;
            var r = CalculReaction.Calculer(ProfilCorps.De(f), zones[i % zones.Length], Glock, (i / 7 % 4) * 25f, 0f, T, Random.Range(0.85f, 1.15f)).reaction;
            compte[r] = compte.TryGetValue(r, out int n) ? n + 1 : 1;
        }
        Object.Destroy(o);
        float Part(Reaction r) => (compte.TryGetValue(r, out int n) ? n : 0) / 400f;
        b.Note($"sur dix personnes : {Part(Reaction.Encaisse):0.0} encaissent, {Part(Reaction.Recule):0.0} reculent, {Part(Reaction.Vacille):0.0} vacillent, {Part(Reaction.Tombe):0.0} tombent");
        await b.Image();
    }

    private static Adrenaline Adr(EtatBlesse e, float valeur, float douleur = 0f)
    {
        var a = e.GetComponent<Adrenaline>();
        a.RemettreANeuf();
        (a.Valeur, a.Douleur) = (valeur, douleur);
        return a;
    }

    [Essai(G, 342)]
    public static async Awaitable Flottement(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        ReactionBalle.VariationImposee = 1f;
        // Le chef de l'exemple : il encaisse, mais n'a mal que 2,6 s plus tard
        var e = GensDEssai.Blessable(GensDEssai.Place, courage: 0.9f, solidite: 0.6f, poids: 80f);
        var r = e.GetComponent<ReactionBalle>();
        await b.Attendre(0.3f);
        Adr(e, 90f);
        int compris = 0;
        r.Decouvre += () => compris++;
        float vie = e.Sante.PointsDeVie;
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Ventre);
        float perdu = vie - e.Sante.PointsDeVie;
        await b.Image(2);
        b.Vrai("Il continue comme si de rien n'était", r.Actuelle == ReactionBalle.Etape.Flottement && e.PeutAgir && !e.SaitQuIlEstTouche && compris == 0);
        float t0 = Time.time;
        bool marche = true, main = false;
        while (r.Actuelle == ReactionBalle.Etape.Flottement && Time.time - t0 < 4f)
        {
            e.Corps.Avancer(Vector3.right, 1.4f);
            await b.Image();
            if (Time.time - t0 is > 1f and < 2.2f) marche &= e.Corps.Moteur.VitesseSol > 1.1f;
            main |= e.GetComponent<MainPlaie>().Main >= 0;
        }
        b.Egal("Puis il comprend, 2,6 s après", Time.time - t0, 2.55f, 0.1f);
        b.Vrai("pendant ce temps il marchait, sans tenir sa plaie", marche && !main);
        b.Vrai("Decouvre est envoyé une fois", compris == 1);
        await b.Attendre(0.9f);
        b.Vrai("sa main trouve la plaie", e.GetComponent<MainPlaie>().Presse);

        // Le même calcul pour quelqu'un de surpris : mêmes points de vie, aucun délai
        var s = GensDEssai.Blessable(GensDEssai.Place + Vector3.forward * 4f, courage: 0.4f, solidite: 0.5f, poids: 72f);
        await b.Attendre(0.3f);
        vie = s.Sante.PointsDeVie;
        GensDEssai.Balle(s.Corps, ZoneDuCorps.Ventre);
        b.Egal("Surpris : exactement les mêmes points de vie perdus", vie - s.Sante.PointsDeVie, perdu, 0.001f);
        b.Vrai("et il comprend tout de suite", s.GetComponent<ReactionBalle>().Actuelle != ReactionBalle.Etape.Flottement && s.SaitQuIlEstTouche);

        // Mort et genou : le délai ne change rien
        GensDEssai.Vider();
        e = GensDEssai.Blessable(GensDEssai.Place, courage: 1f, solidite: 1f, poids: 110f);
        s = GensDEssai.Blessable(GensDEssai.Place + Vector3.forward * 4f, courage: 1f, solidite: 1f, poids: 110f);
        var m = GensDEssai.Blessable(GensDEssai.Place + Vector3.forward * 8f, courage: 1f, solidite: 1f, poids: 110f);
        await b.Attendre(0.3f);
        Adr(e, 100f); Adr(s, 100f); Adr(m, 100f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Crane);
        GensDEssai.Balle(s.Corps, ZoneDuCorps.Genou, 1);
        GensDEssai.Balle(m.Corps, ZoneDuCorps.Ventre);
        m.Sante.RecevoirDegats(m.Sante.PointsDeVie - 5f);
        await b.Image(2);
        b.Vrai("Crâne : mort tout de suite, même à 100 d'adrénaline", e.Actuel == EtatDuCorps.Mort && !e.Corps.Debout);
        b.Vrai("Genou : la jambe lâche tout de suite, même à 100 d'adrénaline", s.Actuel == EtatDuCorps.KO && !s.Corps.Debout);
        b.Vrai("Ventre : encore debout", m.Corps.Debout && m.GetComponent<ReactionBalle>().Actuelle == ReactionBalle.Etape.Flottement);
        GensDEssai.Balle(m.Corps, ZoneDuCorps.Ventre);
        await b.Image(2);
        b.Vrai("À 0 point de vie il s'effondre aussitôt, sans finir son délai", m.Actuel == EtatDuCorps.Agonie && !m.Corps.Debout, m.Actuel.ToString());

        // Le cœur : debout un court instant
        GensDEssai.Vider();
        e = GensDEssai.Blessable(GensDEssai.Place);
        await b.Attendre(0.3f);
        GensDEssai.Balle(e.Corps, ZoneDuCorps.Coeur);
        t0 = Time.time;
        await b.Image(1);
        b.Vrai("Cœur : mort, mais encore debout", e.Actuel == EtatDuCorps.Mort && e.Corps.Debout && !e.PeutAgir);
        await b.Jusqua(() => !e.Corps.Debout, 2f);
        b.Vrai("puis il tombe, 0,2 à 0,6 s après", Time.time - t0 is > 0.17f and < 0.66f, Time.time - t0);

        // Une arme en main : moins précis pendant le flottement
        GensDEssai.Vider();
        var c = EssaisBras.Combattant(GensDEssai.Place, courage: 0.9f);
        c.Attaquer(b.Arme.transform);
        var arme = c.GetComponent<ArmePNJ>();
        await b.Jusqua(() => arme.EstSortie, 3f);
        Adr(c.GetComponent<EtatBlesse>(), 90f);
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.Ventre);
        await b.Image(2);
        b.Egal("Armé : bloom × 1,4 pendant le flottement", arme.Bloom.Gene, 1.4f, 0.001f);
        await b.Jusqua(() => c.GetComponent<ReactionBalle>().Actuelle == ReactionBalle.Etape.Rien, 5f);
        b.Egal("puis normal", arme.GeneDuBloom, 1f, 0.001f);
        ReactionBalle.VariationImposee = -1f;
        GensDEssai.Vider();
    }

    [Essai(G, 343)]
    public static async Awaitable PasDeRattrapage(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        ReactionBalle.VariationImposee = 1f;
        // Les quatre directions, sur le plat, à 18 de secousse
        foreach (var (nom, d) in new[] { ("de face", Vector3.forward), ("dans le dos", Vector3.back), ("de gauche", Vector3.right), ("de droite", Vector3.left) })
        {
            GensDEssai.Vider();
            var e = GensDEssai.Blessable(GensDEssai.Place, 180f);
            var p = e.GetComponent<Rattrapage>();
            await b.Attendre(0.4f);
            bool? fini = null;
            p.Fini += x => fini = x;
            Vector3 de = e.transform.position;
            p.Commencer(d, 18f);
            await b.Jusqua(() => fini.HasValue, 3f);
            b.Egal($"Poussé {nom} à 18 : premier pas (m)", p.PremierPas, 0.23f, 0.03f);
            b.Vrai("un ou deux pas, et il reste debout", fini == true && p.Pas is 1 or 2, p.Pas);
            b.Vrai("pied au sol, à moins de 2 cm", p.EcartAuSol < 0.02f, p.EcartAuSol);
            await b.Attendre(0.5f);
            Vector3 alle = e.transform.position - de;
            b.Vrai("il a reculé dans le bon sens, un peu", Vector3.Dot(alle, d) is > 0.15f and < 0.8f && Vector3.ProjectOnPlane(alle, d).magnitude < 0.12f, alle.ToString("F2"));
        }
        // Plus fort : jusqu'à trois pas
        var f = GensDEssai.Blessable(GensDEssai.Place + Vector3.forward * 5f, 180f);
        var pf = f.GetComponent<Rattrapage>();
        await b.Attendre(0.4f);
        bool? issue = null;
        pf.Fini += x => issue = x;
        pf.Commencer(Vector3.forward, 27f);
        await b.Jusqua(() => issue.HasValue, 3f);
        b.Vrai("À 27 : deux ou trois pas", pf.Pas is 2 or 3 && issue.HasValue, $"{pf.Pas} pas, {(issue == true ? "debout" : pf.Cause)}");
        // Une cuisse blessée ne porte plus
        issue = null;
        pf.Commencer(Vector3.forward, 14f, 0);
        b.Vrai("Sur une jambe blessée : il tombe", issue == false && pf.Cause == "jambe blessée");

        // Dans l'escalier et sur la pente
        GensDEssai.Vider();
        // Hauteur de l'os de la pointe au-dessus du vrai sol, mesurée sur le corps affiché
        float Semelle(EtatBlesse qui, int c)
        {
            Vector3 pointe = qui.Corps.Squelette.Jambes[c].pointe.position;
            return qui.Corps.Moteur.Rayon(pointe + Vector3.up * 0.3f, Vector3.down, 0.9f, out var h) ? Vector3.Dot(pointe - h.point, h.normal) : 9f;
        }
        var plat = GensDEssai.Blessable(GensDEssai.Place, 180f);
        await b.Attendre(0.6f);
        await b.FinImage();
        float debout = (Semelle(plat, 0) + Semelle(plat, 1)) * 0.5f;
        GensDEssai.Vider();
        foreach (var (ou, place) in new[] { ("sol plat", GensDEssai.Place), ("escalier", b.SurEscalier()), ("pente de 20°", b.SurPente20()) })
        {
            var e = GensDEssai.Blessable(place, 180f);
            var p = e.GetComponent<Rattrapage>();
            await b.Attendre(0.5f);
            issue = null;
            p.Fini += x => issue = x;
            foreach (var sens in new[] { Vector3.forward, Vector3.back })
            {
                issue = null;
                p.Commencer(sens, 17f);
                float pire = 0f;
                float t0 = Time.time;
                while (issue == null && Time.time - t0 < 3f)
                {
                    await b.FinImage();
                    // Le vrai pied affiché, quand il porte le corps
                    if (p.EnCours) for (int c = 0; c < 2; c++) if (e.Corps.Pieds.Pieds[c].Impose && e.Corps.Pieds.Pieds[c].pose) pire = Mathf.Max(pire, Mathf.Abs(Semelle(e, c) - debout));
                }
                b.Vrai($"{ou}, poussé {(sens.z > 0f ? "vers le haut" : "vers le bas")} : pied à moins de 2 cm du vrai sol", issue.HasValue && p.EcartAuSol < 0.02f && pire < 0.02f, $"cible {p.EcartAuSol * 100f:0.0} cm, pied affiché {pire * 100f:0.0} cm, {p.Pas} pas, {(issue == true ? "debout" : p.Cause)}");
                if (!e.Corps.Debout) { e.RemettreANeuf(); }
                await b.Attendre(0.4f);
            }
            GensDEssai.Vider();
        }

        // Au bord d'un toit, poussé vers le vide
        var bloc = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bloc.transform.SetPositionAndRotation(GensDEssai.Place + new Vector3(0f, 2f, 0f), Quaternion.identity);
        bloc.transform.localScale = new Vector3(4f, 4f, 4f);
        Physics.SyncTransforms();
        var v = GensDEssai.Blessable(GensDEssai.Place + new Vector3(0f, 4.02f, 1.75f), 180f, courage: 0.4f, solidite: 0.4f, poids: 72f);
        await b.Attendre(0.5f);
        GensDEssai.Balle(v.Corps, ZoneDuCorps.Ventre, direction: Vector3.forward);
        await b.Attendre(2.2f);
        b.Vrai("Poussé vers un vide : il tombe du toit", v.Corps.Ragdoll.Hips.position.y < 1.2f && !v.Corps.Debout, $"{v.Corps.Ragdoll.Hips.position.y:0.0} m, cause : {v.GetComponent<Rattrapage>().Cause}");
        Object.Destroy(bloc);
        ReactionBalle.VariationImposee = -1f;
        GensDEssai.Vider();
    }

    [Essai(G, 344)]
    public static async Awaitable MainEtRegard(Banc b)
    {
        await b.Placer(GensDEssai.PlaceDuTireur);
        ReactionBalle.VariationImposee = 0.5f; // il reste debout
        foreach (var (zone, cote) in new[] { (ZoneDuCorps.Ventre, -1), (ZoneDuCorps.Poumons, -1), (ZoneDuCorps.Foie, -1), (ZoneDuCorps.Epaule, 0), (ZoneDuCorps.Bras, 1), (ZoneDuCorps.AvantBras, 0) })
        {
            GensDEssai.Vider();
            var e = GensDEssai.Blessable(GensDEssai.Place, courage: 0.6f, solidite: 1f, poids: 110f);
            var m = e.GetComponent<MainPlaie>();
            await b.Attendre(0.3f);
            GensDEssai.Balle(e.Corps, zone, cote);
            float t0 = Time.time, t = -1f;
            while (Time.time - t0 < 3f) { await b.FinImage(); if (m.Presse && m.Ecart < 0.03f) { t = Time.time - t0; break; } }
            float pire = 0f;
            t0 = Time.time;
            while (Time.time - t0 < 1f) { await b.FinImage(); if (m.Presse && !m.RegardeSaMain) pire = Mathf.Max(pire, m.Ecart); }
            b.Vrai($"{zone} : la main arrive en moins de 0,7 s et reste à moins de 3 cm de la vraie plaie", m.Plaie != null && t is > 0f and < 0.7f && pire is > 0f and < 0.03f, $"{t:0.00} s, {pire * 100f:0.0} cm");
        }
        // L'ordre du regard
        foreach (var (courage, premier, second, nom) in new[] { (0.2f, 0, 2, "peureux : sa plaie, puis une sortie"), (0.55f, 0, 1, "moyen : sa plaie, puis le tireur"), (0.9f, 1, 0, "courageux : le tireur, puis sa plaie") })
        {
            GensDEssai.Vider();
            var e = GensDEssai.Blessable(GensDEssai.Place, courage: courage, solidite: 1f, poids: 110f);
            var r = e.GetComponent<ReactionBalle>();
            await b.Attendre(0.3f);
            GensDEssai.Balle(e.Corps, ZoneDuCorps.Ventre, tireur: b.Arme.gameObject);
            var ordre = new List<int>();
            float bas = 0f, t0 = Time.time;
            while (Time.time - t0 < 3f)
            {
                await b.FinImage();
                if (r.Regarde >= 0 && (ordre.Count == 0 || ordre[^1] != r.Regarde)) ordre.Add(r.Regarde);
                var s = e.Corps.Squelette;
                Vector3 devant = s.Tete.rotation * Quaternion.Inverse(s.ReposTete) * Vector3.forward;
                if (r.Regarde == 0) bas = Mathf.Max(bas, -Mathf.Asin(Mathf.Clamp(devant.y, -1f, 1f)) * Mathf.Rad2Deg);
            }
            b.Vrai(nom, ordre.Count >= 2 && ordre[0] == premier && ordre[1] == second, string.Join(" ", ordre));
            b.Vrai("quand il regarde sa plaie, sa tête descend, sans se casser", bas is > 25f and < 75f, bas);
        }
        // Désarmé : sa main vide d'abord
        GensDEssai.Vider();
        var c = EssaisBras.Combattant(GensDEssai.Place, courage: 0.9f);
        c.Attaquer(b.Arme.transform);
        var arme = c.GetComponent<ArmePNJ>();
        await b.Jusqua(() => arme.EstSortie, 3f);
        await b.Attendre(0.3f);
        int vu = -1;
        GensDEssai.Balle(c.GetComponent<CorpsPNJ>(), ZoneDuCorps.Main, 1);
        await b.Jusqua(() => (vu = c.GetComponent<ReactionBalle>().Regarde) >= 0, 4f);
        b.Vrai("Désarmé : il regarde d'abord sa main vide", vu == 3, vu);
        ReactionBalle.VariationImposee = -1f;
        GensDEssai.Vider();
    }

    // Une vignette tous les « pas » secondes
    private static async Awaitable Sequence(Banc b, EtatBlesse e, Vector3 cote, int combien, float pas, float champ = 40f, float haut = 0.95f)
    {
        Vector3 base_ = e.transform.position;
        Quaternion q = e.transform.rotation;
        for (int i = 0; i < combien; i++)
        {
            Vector3 p = e.Corps.Debout || e.Corps.Allonge ? e.transform.position : e.Corps.Ragdoll.Hips.position;
            Vector3 vers = new Vector3(Mathf.Lerp(base_.x, p.x, 0.7f), base_.y + haut, Mathf.Lerp(base_.z, p.z, 0.7f));
            b.PhotoMonde(vers + q * cote + Vector3.up * 0.35f, vers, champ);
            await b.Attendre(pas);
        }
    }

    [Essai("PhotosReactions", 349)]
    public static async Awaitable PhotosPas(Banc b)
    {
        await b.Placer(GensDEssai.PlaceDuTireur);
        b.OuvrirPlanche(300, 420, 8, 4);
        Vector3 profil = new Vector3(3.3f, 0f, 0.4f), biais = new Vector3(1.8f, 0f, 2.8f);
        foreach (var (v, zone, adr, vue) in new[] { (1f, ZoneDuCorps.Ventre, 20f, profil), (0.75f, ZoneDuCorps.Poumons, 0f, biais), (0.45f, ZoneDuCorps.Ventre, 0f, biais) })
        {
            GensDEssai.Vider();
            ReactionBalle.VariationImposee = v;
            var e = GensDEssai.Blessable(GensDEssai.Place, courage: 0.4f, solidite: 0.5f, poids: 72f);
            await b.Attendre(0.4f);
            Adr(e, adr);
            GensDEssai.Balle(e.Corps, zone, tireur: b.Arme.gameObject);
            if (adr > 0f) await b.Jusqua(() => e.GetComponent<ReactionBalle>().Actuelle != ReactionBalle.Etape.Flottement, 3f);
            await b.Attendre(0.04f);
            await Sequence(b, e, vue, 8, 0.11f);
        }
        // Dans l'escalier, de profil
        GensDEssai.Vider();
        ReactionBalle.VariationImposee = 1f;
        var s = GensDEssai.Blessable(b.SurEscalier(), 180f);
        await b.Attendre(0.4f);
        s.GetComponent<Rattrapage>().Commencer(Vector3.forward, 18f);
        await Sequence(b, s, profil, 8, 0.08f);
        b.FermerPlanche("reaction_pas");
        ReactionBalle.VariationImposee = -1f;
        GensDEssai.Vider();
    }

    [Essai(G, 341)]
    public static async Awaitable MonteeDAdrenaline(Banc b)
    {
        GensDEssai.Vider();
        await b.Placer(GensDEssai.PlaceDuTireur);
        var e = GensDEssai.Blessable(GensDEssai.Place);
        var ami = GensDEssai.Blessable(GensDEssai.Place + Vector3.right * 3f, nom: "Ami");
        var autre = GensDEssai.Blessable(GensDEssai.Place + Vector3.right * 6f, nom: "Autre");
        e.GetComponent<FichePNJ>().Bande = ami.GetComponent<FichePNJ>().Bande = 3;
        await b.Image(2);
        var a = e.GetComponent<Adrenaline>();
        b.Vrai("Il ne se doute de rien : 0", a.Valeur == 0f && a.Douleur == 0f);
        Adrenaline.Tirer(GensDEssai.PlaceDuTireur, 150f, b.Arme.gameObject);
        b.Egal("Il entend un coup de feu : + 20", a.Valeur, 20f, 0.01f);
        Adrenaline.Tirer(GensDEssai.PlaceDuTireur, 150f, b.Arme.gameObject);
        b.Egal("La rafale ne compte qu'une fois", a.Valeur, 20f, 0.01f);
        Adrenaline.Tirer(GensDEssai.PlaceDuTireur, 5f, b.Arme.gameObject);
        a.EntrerDansLeCombat();
        b.Egal("Il entre dans le combat : + 30", a.Valeur, 50f, 0.01f);
        autre.Sante.Tuer();
        await b.Image(2);
        b.Egal("Un inconnu tombe à côté : rien", a.Valeur, 50f, 0.01f);
        ami.Sante.Tuer();
        await b.Image(2);
        b.Egal("Quelqu'un de sa bande tombe : + 15", a.Valeur, 65f, 0.01f);
        a.EtreTouche(20.3f);
        b.Vrai("Il est touché : + 25, et la douleur monte", a.Valeur == 90f && Mathf.Abs(a.Douleur - 20.3f) < 0.01f);
        a.EtreTouche(0f);
        b.Vrai("Jamais plus de 100", a.Valeur == 100f);
        a.DelaiPris = 4f;
        float d = a.Douleur;
        a.Avancer(4f, 5f);
        b.Vrai("Avant 10 s de calme elle ne baisse pas, la douleur si", a.Valeur == 100f && Mathf.Abs(d - 4f - a.Douleur) < 0.01f);
        a.Avancer(4f, 11f);
        b.Egal("Après 10 s sans danger : - 5 par seconde", a.Valeur, 80f, 0.01f);
        a.Avancer(20f, 11f);
        b.Vrai("À 0, ce combat est oublié", a.Valeur == 0f && a.DelaiPris == 0f);
        GensDEssai.Vider();
    }
}
