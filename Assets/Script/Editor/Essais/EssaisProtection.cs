using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Casques et gilets (docs/ZONES_DU_CORPS.md, partie 1) : balles arrêtées, dégâts retenus, casque qui s'envole, sons, et ce qu'on en voit.</summary>
public static class EssaisProtection
{
    private const string G = "Protection";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);
    // Points à l'impact, à courte distance, d'après le document
    private const float Glock = 18.49f, Uzi = 22.5f, Ak = 36f, Ssg = 90f;

    private static ResultatImpact Tirer(EtatBlesse e, ZoneDuCorps zone, float degats, Penetration p, TypeDeDegats type = TypeDeDegats.Balle, bool perforante = false)
    {
        FicheArme arme = null;
        if (perforante) { arme = Object.Instantiate(GensDEssai.Glock); var so = new SerializedObject(arme); so.FindProperty("perforante").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
        var i = RejouerBalle.Construire(e.Blessures, zone, -1, degats, -e.transform.forward, null, arme, 10f, 6f, type);
        i.penetration = p;
        return e.Blessures.Recevoir(i);
    }

    // Ce son sort d'un haut-parleur en ce moment (un cri peut suivre aussitôt)
    private static bool Entendu(SonVarie son)
    {
        foreach (var a in Object.FindObjectsByType<AudioSource>()) if (a.isPlaying && a.clip != null && System.Array.IndexOf(son.fichiers, a.clip) >= 0) return true;
        return false;
    }

    private static EtatBlesse Personne(int k, TypeDeCasque c, TypeDeGilet g, string nom)
    {
        var e = GensDEssai.Blessable(B + new Vector3(k % 6 * 3f - 8f, 0f, k / 6 * 4f), 180f, nom, 0.6f);
        Protection.De(e.gameObject).Mettre(c, g);
        return e;
    }

    [Essai(G, 400)]
    public static async Awaitable LesCasques(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -15f));
        GensDEssai.Vider();
        // Nombre de balles pour tuer : arrêtées, plus une
        (string nom, TypeDeCasque casque, ZoneDuCorps zone, float degats, Penetration p, bool perforante, int attendu)[] cas =
        {
            ("Pare-balles, Glock au crâne", TypeDeCasque.PareBalles, ZoneDuCorps.Crane, Glock, Penetration.Faible, false, 3), ("Pare-balles, AK-47 au crâne", TypeDeCasque.PareBalles, ZoneDuCorps.Crane, Ak, Penetration.Assaut, false, 2),
            ("Pare-balles, SSG 69 au crâne", TypeDeCasque.PareBalles, ZoneDuCorps.Crane, Ssg, Penetration.Forte, false, 1), ("Pare-balles, Glock perforant", TypeDeCasque.PareBalles, ZoneDuCorps.Crane, Glock, Penetration.Faible, true, 2),
            ("Pare-balles, AK-47 perforante", TypeDeCasque.PareBalles, ZoneDuCorps.Crane, Ak, Penetration.Assaut, true, 1), ("Sans visière, Glock au visage", TypeDeCasque.PareBalles, ZoneDuCorps.Visage, Glock, Penetration.Faible, false, 1),
            ("Avec visière, Glock au visage", TypeDeCasque.PareBallesVisiere, ZoneDuCorps.Visage, Glock, Penetration.Faible, false, 3), ("Casque de moto, Glock", TypeDeCasque.Moto, ZoneDuCorps.Crane, Glock, Penetration.Faible, false, 1),
            ("Casque de chantier, Glock", TypeDeCasque.Chantier, ZoneDuCorps.Crane, Glock, Penetration.Faible, false, 1), ("Sans casque, Glock", TypeDeCasque.Aucun, ZoneDuCorps.Crane, Glock, Penetration.Faible, false, 1),
        };
        var gens = new List<EtatBlesse>();
        foreach (var c in cas) gens.Add(Personne(gens.Count, c.casque, TypeDeGilet.Aucun, c.nom));
        await b.Attendre(0.5f);
        for (int k = 0; k < cas.Length; k++)
        {
            var c = cas[k];
            var e = gens[k];
            var p = e.GetComponent<Protection>();
            int n = 0;
            bool cinq = true, sonne = true, son = true, dernier = true;
            while (n < 6 && e.Sante.Issue != Issue.Mort)
            {
                float vie = e.Sante.PointsDeVie;
                var r = Tirer(e, c.zone, c.degats, c.p, perforante: c.perforante);
                n++;
                if (!r.arreteeParLeCasque) continue;
                cinq &= Mathf.Abs(vie - e.Sante.PointsDeVie - 5f) < 0.01f;
                sonne &= e.Sonne && Mathf.Abs(r.sonne - 1.5f) < 0.01f;
                son &= Entendu(SonsDuCorps.ParDefaut.impactCasque);
                dernier = n < c.attendu - 1 ? p.Casque != TypeDeCasque.Aucun : p.Casque == TypeDeCasque.Aucun && p.Tombe != null;
                await b.Image();
            }
            b.Egal($"{c.nom} : balles pour tuer", n, c.attendu);
            if (c.attendu > 1) b.Vrai($"{c.nom} : 5 points et sonné 1,5 s par balle arrêtée, claquement, le casque s'envole à la dernière", cinq && sonne && son && dernier, $"5 points {cinq}, sonné {sonne}, son {son}, envolé {dernier}");
        }
        // Une crosse sur la tête
        float Coup(TypeDeCasque c) => Tirer(Personne(12, c, TypeDeGilet.Aucun, "Crosse"), ZoneDuCorps.Crane, 12f, Penetration.Main, TypeDeDegats.Choc).degats;
        float nu = Coup(TypeDeCasque.Aucun), moto = Coup(TypeDeCasque.Moto), balles = Coup(TypeDeCasque.PareBalles);
        b.Vrai("Coup de crosse : divisé par 2 (moto), par 3 (pare-balles)", Mathf.Abs(nu / moto - 2f) < 0.01f && Mathf.Abs(nu / balles - 3f) < 0.01f, $"{nu:0.0}, {moto:0.0}, {balles:0.0}");
        // Le casque envolé : il retombe et reste au sol
        var tombe = gens[0].GetComponent<Protection>().Tombe;
        await b.Attendre(3f);
        float loin = tombe != null ? Vector3.Distance(tombe.transform.position, B + new Vector3(-8f, 0f, 0f)) : 0f;
        b.Vrai("Le casque arraché retombe au sol, à quelques mètres", tombe != null && tombe.transform.position.y is > -0.3f and < 0.4f && tombe.Vitesse.magnitude < 0.6f && loin is > 0.5f and < 7f, tombe == null ? "perdu" : $"à {loin:0.0} m, {tombe.transform.position.y:0.00} m du sol, {tombe.Vitesse.magnitude:0.0} m/s");
        foreach (var t in Object.FindObjectsByType<CasqueTombe>()) Object.Destroy(t.gameObject);
        GensDEssai.Vider();
    }

    [Essai(G, 401)]
    public static async Awaitable LesGilets(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -15f));
        GensDEssai.Vider();
        (string nom, TypeDeGilet gilet, float degats, Penetration p, int attendu)[] cas =
        {
            ("Glock, sans gilet", TypeDeGilet.Aucun, Glock, Penetration.Faible, 1), ("Glock, léger", TypeDeGilet.Leger, Glock, Penetration.Faible, 4), ("Glock, lourd", TypeDeGilet.Lourd, Glock, Penetration.Faible, 6),
            ("Uzi, léger", TypeDeGilet.Leger, Uzi, Penetration.Faible, 3), ("Uzi, lourd", TypeDeGilet.Lourd, Uzi, Penetration.Faible, 5), ("AK-47, léger", TypeDeGilet.Leger, Ak, Penetration.Assaut, 1), ("AK-47, lourd", TypeDeGilet.Lourd, Ak, Penetration.Assaut, 2),
            ("SSG 69, léger", TypeDeGilet.Leger, Ssg, Penetration.Forte, 1), ("SSG 69, lourd", TypeDeGilet.Lourd, Ssg, Penetration.Forte, 1),
        };
        int k = 0;
        foreach (var c in cas)
        {
            var e = Personne(k++, TypeDeCasque.Aucun, c.gilet, c.nom);
            await b.Image(2);
            int n = 0;
            float premiere = 0f;
            bool sourd = true;
            while (n < 9 && e.Sante.Issue is not (Issue.Mort or Issue.Agonie))
            {
                float vie = e.Sante.PointsDeVie;
                var r = Tirer(e, ZoneDuCorps.Coeur, c.degats, c.p);
                if (n++ == 0) premiere = vie - e.Sante.PointsDeVie;
                if (r.retenueParLeGilet) sourd &= Entendu(SonsDuCorps.ParDefaut.impactGilet);
            }
            b.Egal($"{c.nom} : balles au cœur", n, c.attendu);
            if (c.nom == "Glock, léger")
            {
                b.Egal("Glock au cœur, gilet léger : première balle", premiere, 27.74f, 0.02f);
                b.Vrai("Bruit sourd, sans plaie ni sang", sourd && e.Blessures.Plaies.Count == 0 && e.Blessures.Saignement <= 0f);
            }
        }
        var cou = Personne(k++, TypeDeCasque.Aucun, TypeDeGilet.Lourd, "Cou");
        var ventre = Personne(k++, TypeDeCasque.Aucun, TypeDeGilet.Lourd, "Ventre");
        await b.Image(2);
        b.Egal("Le gilet ne protège pas le cou", Tirer(cou, ZoneDuCorps.Cou, Glock, Penetration.Faible).degats, 36.98f, 0.02f);
        b.Egal("ni l'épaule", Tirer(cou, ZoneDuCorps.Epaule, Glock, Penetration.Faible).retenueParLeGilet, false);
        // 180 points de solidité : au bout de dix balles de Glock, il casse
        var g = ventre.GetComponent<Protection>();
        int tirs = 0;
        while (g.GiletSolide && tirs < 20) { ventre.Sante.Soigner(100f); Tirer(ventre, ZoneDuCorps.Ventre, Glock, Penetration.Faible); tirs++; }
        ventre.Sante.Soigner(100f);
        b.Vrai("Usé, il ne protège plus : la balle suivante au cœur tue", tirs == 10 && Tirer(ventre, ZoneDuCorps.Coeur, Glock, Penetration.Faible).mort, $"cassé après {tirs} balles");
        ventre.RemettreANeuf();
        b.Vrai("Remis à neuf, il protège de nouveau", g.GiletSolide && Mathf.Abs(g.Solidite - 180f) < 0.01f, g.Solidite);
        GensDEssai.Vider();
    }

    // Ce qui dépasse à travers : on regarde le corps depuis l'extérieur, chaque sommet du gilet doit être devant la veste
    [Essai(G, 402)]
    public static async Awaitable ToutSeVoit(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -15f));
        GensDEssai.Vider();
        var e = Personne(0, TypeDeCasque.PareBallesVisiere, TypeDeGilet.Lourd, "Équipé");
        await b.Attendre(0.4f);
        await b.FinImage();
        SkinnedMeshRenderer gilet = null;
        MeshRenderer casque = null, visiere = null;
        foreach (var r in e.GetComponentsInChildren<Renderer>()) { if (r.name == "Gilet") gilet = r as SkinnedMeshRenderer; if (r.name == "Casque") casque = r as MeshRenderer; if (r.name == "Visière") visiere = r as MeshRenderer; }
        b.Vrai("Casque, visière et gilet se voient", gilet != null && casque != null && visiere != null && gilet.sharedMaterial != null && casque.sharedMaterials.Length == casque.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
        var s = e.Corps.Squelette;
        b.Vrai("Le casque est sur la tête", casque != null && casque.bounds.Contains(s.Tete.position + Vector3.up * 0.12f) && casque.bounds.size.x < 0.34f, casque == null ? "" : casque.bounds.size.ToString("0.00"));
        b.Vrai("Le gilet entoure le torse", gilet != null && gilet.bounds.Contains(s.Colonne[^1].position));
        GensDEssai.Vider();
    }

    [Essai("Photos Protection", 405)]
    public static async Awaitable PhotosProtection(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -15f));
        GensDEssai.Vider();
        b.OuvrirPlanche(400, 460, 5, 3);
        (TypeDeCasque c, TypeDeGilet g)[] cas = { (TypeDeCasque.PareBalles, TypeDeGilet.Lourd), (TypeDeCasque.PareBallesVisiere, TypeDeGilet.Leger), (TypeDeCasque.Moto, TypeDeGilet.Aucun), (TypeDeCasque.Chantier, TypeDeGilet.Aucun), (TypeDeCasque.Aucun, TypeDeGilet.Leger) };
        var gens = new List<EtatBlesse>();
        for (int i = 0; i < cas.Length; i++) gens.Add(Personne(i, cas[i].c, cas[i].g, "P" + i));
        await b.Attendre(1f);
        foreach (var d in new[] { new Vector3(0.25f, 0.15f, -1.25f), new Vector3(-0.95f, 0.1f, 0.95f) })
            foreach (var e in gens)
            {
                await b.FinImage();
                Vector3 p = e.Corps.Squelette.Tete.position + Vector3.down * 0.14f;
                b.PhotoMonde(p + d, p, 40f);
            }
        // En mouvement, au sol, et le casque qui s'envole
        gens[0].Corps.Avancer(Vector3.back, 3f);
        float t0 = Time.time;
        while (Time.time - t0 < 1f) { gens[0].Corps.Avancer(Vector3.back, 3f); await b.Image(); }
        await b.FinImage();
        Vector3 q = gens[0].Corps.Squelette.Colonne[^1].position;
        b.PhotoMonde(q + new Vector3(1.1f, 0.2f, -1f), q, 50f);
        gens[0].Corps.Avancer(Vector3.zero, 0f);
        await b.Attendre(0.8f);
        Tirer(gens[0], ZoneDuCorps.Crane, Ak, Penetration.Assaut);
        await b.Attendre(0.16f);
        await b.FinImage();
        q = gens[0].Corps.Squelette.Tete.position;
        b.PhotoMonde(q + new Vector3(2.2f, 0f, -0.4f), q, 50f);
        GensDEssai.Balle(gens[4].Corps, ZoneDuCorps.Genou, 0);
        GensDEssai.Balle(gens[1].Corps, ZoneDuCorps.Genou, 1);
        await b.Jusqua(() => gens[4].Corps.AuRepos && gens[1].Corps.AuRepos, 9f);
        await b.Attendre(1.5f);
        foreach (int k in new[] { 4, 1 }) { await b.FinImage(); q = gens[k].Corps.Squelette.Colonne[^1].position; b.PhotoMonde(q + new Vector3(0.7f, 1.4f, -0.9f), q, 46f); }
        var tombe = gens[0].GetComponent<Protection>().Tombe;
        if (tombe != null) b.PhotoMonde(tombe.transform.position + new Vector3(0.4f, 0.45f, -0.5f), tombe.transform.position, 40f);
        b.FermerPlanche("zones_protections");
        foreach (var t in Object.FindObjectsByType<CasqueTombe>()) Object.Destroy(t.gameObject);
        GensDEssai.Vider();
    }
}
