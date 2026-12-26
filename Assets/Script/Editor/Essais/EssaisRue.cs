using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Ce que la rue en pense (docs/ZONES_DU_CORPS.md, partie 5) : actes, témoins, signature du tireur, réponse des ennemis, rivaux qui reviennent marqués.</summary>
public static class EssaisRue
{
    private const string G = "Rue";
    private static readonly Vector3 B = new Vector3(-140f, 0f, -140f);

    private static GameObject Joueur => Object.FindAnyObjectByType<ThirdPersonController>().gameObject;

    private static EtatBlesse Adversaire(Vector3 place, string nom, RangDeBande rang = RangDeBande.HommeDeMain, FicheArme deuxieme = null)
    {
        var c = EssaisBras.Combattant(place, 180f, 0.55f, 0.3f, null, deuxieme, false, nom);
        var f = FichePNJ.De(c.gameObject);
        (f.Rang, f.Bande) = (rang, 3);
        return c.GetComponent<EtatBlesse>();
    }

    private static ResultatImpact Tirer(EtatBlesse e, ZoneDuCorps z, int cote = -1, float degats = 18.49f) => GensDEssai.Balle(e.Corps, z, cote, degats, null, Joueur, GensDEssai.Glock);
    private static bool Pres(float a, float b) => Mathf.Abs(a - b) < 0.02f;

    [Essai(G, 410)]
    public static async Awaitable LesActes(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -9f));
        GensDEssai.Vider();
        var recus = new List<ActeDeRue>();
        void Noter(ActeDeRue a) => recus.Add(a);
        LaRue.PersonneTouchee += Noter;
        try
        {
            // Un cas à la fois, sans témoin : la victime vivante est le seul (visibilité 0,5)
            async Awaitable<ActeDeRue> Cas(string nom, bool arme, System.Action<EtatBlesse> faire, Acte attendu, float respect, float peur)
            {
                GensDEssai.Vider();
                recus.Clear();
                var e = arme ? Adversaire(B, nom) : GensDEssai.Blessable(B, 180f, nom);
                if (arme) { e.GetComponent<CombattantPNJ>().Attaquer(Joueur.transform); await b.Jusqua(() => e.GetComponent<ArmePNJ>().EstSortie, 4f); }
                await b.Attendre(0.3f);
                faire(e);
                var a = LaRue.Journal.Count > 0 ? LaRue.Journal[^1] : null;
                var r = LaRue.Reputation(Quartier.Ailleurs);
                float v = a?.visibilite ?? -1f;
                b.Vrai($"{nom} : {attendu}, respect {respect:+0;-0}, peur {peur:+0;-0} × visibilité", a != null && a.acte == attendu && Pres(r.x, respect * v) && Pres(r.y, peur * v), a == null ? "rien" : $"{a.acte}, {r.x:0.0} et {r.y:0.0}, visibilité {v:0.00}, « {a.recit} »");
                return a;
            }

            var main = await Cas("Désarmé", true, e => Tirer(e, ZoneDuCorps.Main, 1), Acte.Desarmer, 8f, 15f);
            b.Vrai("L'événement donne l'auteur, la victime, la zone, l'arme, le résultat et les témoins", recus.Count == 1 && main.auteur == Joueur && main.victime != null && main.zone == ZoneDuCorps.Main && main.arme == GensDEssai.Glock && main.resultat.degats > 0f && main.temoins.Count == 1);
            b.Vrai("Le survivant connaît le visage, la voix et l'arme", main.temoins[0] is { visage: true, voix: true, arme: true, certitude: > 90f }, main.temoins[0].certitude);
            await Cas("Genou", true, e => Tirer(e, ZoneDuCorps.Genou, 0), Acte.KOGenou, -3f, 20f);
            await Cas("Tué", true, e => Tirer(e, ZoneDuCorps.Coeur), Acte.TuerAdversaire, -10f, 20f);
            b.Egal("Sans aucun témoin, la rue n'en sait rien", LaRue.Journal[^1].temoins.Count, 0);
            await Cas("Achevé au sol", true, e => { Tirer(e, ZoneDuCorps.Genou, 0); Tirer(e, ZoneDuCorps.Crane); }, Acte.Achever, -35f, 35f);
            b.Egal("Un seul acte par personne : le plus grave", LaRue.Journal.Count, 1);
            await Cas("Achevé, les mains en l'air", true, e => { e.GetComponent<CombattantPNJ>().SeRendre(); Tirer(e, ZoneDuCorps.Cuisse, 0); }, Acte.Achever, -35f, 35f);
            await Cas("Habitant blessé", false, e => Tirer(e, ZoneDuCorps.Cuisse, 0), Acte.BlesserHabitant, -25f, 20f);
            await Cas("Habitant tué", false, e => { Tirer(e, ZoneDuCorps.Cuisse, 0); Tirer(e, ZoneDuCorps.Crane); }, Acte.TuerHabitant, -40f, 30f);
            await Cas("Soigné", false, e => { GensDEssai.Balle(e.Corps, ZoneDuCorps.Ventre); e.RecevoirDesSoins(Joueur); }, Acte.Soigner, 10f, -5f);

            // Il soigne celui qu'il a blessé : la moitié seulement
            GensDEssai.Vider();
            var h = GensDEssai.Blessable(B, 180f, "Racheté");
            await b.Attendre(0.3f);
            Tirer(h, ZoneDuCorps.Cuisse, 0);
            float avant = LaRue.Reputation(Quartier.Ailleurs).x;
            h.RecevoirDesSoins(Joueur);
            b.Egal("Soigner l'habitant qu'on a blessé ne rachète que la moitié", LaRue.Reputation(Quartier.Ailleurs).x - avant, 5f * LaRue.Journal[^1].visibilite, 0.02f);

            // Vidé de son sang plus tard
            GensDEssai.Vider();
            var s = Adversaire(B, "Saigné");
            await b.Attendre(0.4f);
            Tirer(s, ZoneDuCorps.Cou);
            var blesse = LaRue.Journal[^1].acte;
            s.Sante.Tuer(null);
            await b.Image(2);
            b.Vrai("Mort plus tard de sa blessure : c'est le joueur qui l'a tué", blesse == Acte.BlesserAdversaire && LaRue.Journal.Count == 1 && LaRue.Journal[0].acte == Acte.TuerAdversaire, $"{blesse}, puis {LaRue.Journal[0].acte}");

            // Les témoins
            GensDEssai.Vider();
            GensDEssai.Blessable(B + new Vector3(6f, 0f, 2f), 250f, "Voit");
            GensDEssai.Blessable(B + new Vector3(-12f, 0f, 14f), 0f, "Tourne le dos");
            GensDEssai.Blessable(B + new Vector3(0f, 0f, 60f), 180f, "Trop loin");
            var cache = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cache.transform.SetPositionAndRotation(B + new Vector3(-9f, 1.5f, -3f), Quaternion.identity);
            cache.transform.localScale = new Vector3(0.4f, 3f, 16f);
            GensDEssai.Blessable(B + new Vector3(-14f, 0f, -3f), 90f, "Derrière un mur");
            var v2 = Adversaire(B, "Vu");
            await b.Attendre(0.4f);
            Tirer(v2, ZoneDuCorps.Coeur);
            var t = LaRue.Journal[^1].temoins;
            b.Vrai("Témoins : celui qui regarde, pas celui de dos, ni trop loin, ni derrière un mur", t.Count == 1 && t[0].qui.name == "Voit" && Pres(LaRue.Journal[^1].visibilite, 0.5f), string.Join(", ", t.ConvertAll(x => x.qui.name)));
            Object.DestroyImmediate(cache);
        }
        finally { LaRue.PersonneTouchee -= Noter; }
        GensDEssai.Vider();
    }

    [Essai(G, 411)]
    public static async Awaitable LaSignature(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -9f));
        GensDEssai.Vider();
        HeureJeu.Regler(5, 10f);
        string q = Quartier.Ailleurs;
        var gens = new List<EtatBlesse>();
        for (int i = 0; i < 12; i++) gens.Add(Adversaire(B + new Vector3(i % 6 * 3f - 8f, 0f, i / 6 * 4f), "Homme " + i));
        await b.Attendre(0.4f);
        // 12 adversaires : 6 au genou, 3 à la tête, 3 au bras
        for (int i = 0; i < 12; i++)
        {
            Tirer(gens[i], i % 2 == 0 ? ZoneDuCorps.Genou : i % 4 == 1 ? ZoneDuCorps.Crane : ZoneDuCorps.Main, i % 2 == 0 ? 0 : 1);
            if (i == 8) b.Egal("Cinq genoux : pas encore de signature", SignatureTireur.Active(q), Signature.Aucune);
        }
        b.Egal("6 adversaires sur 12 touchés au genou : signature active", SignatureTireur.Active(q), Signature.Genoux);
        b.Egal("Le jour même, personne ne s'y prépare", SignatureTireur.Reponse(q), Signature.Aucune);
        GensDEssai.Vider(false);
        // Le lendemain : six gardes, trois lieutenants, trois hommes de main
        var bande = new List<EtatBlesse>();
        for (int i = 0; i < 12; i++) bande.Add(Adversaire(B + new Vector3(i % 6 * 3f - 8f, 0f, i / 6 * 4f), "Bande " + i, i < 6 ? RangDeBande.Garde : i < 9 ? RangDeBande.Lieutenant : RangDeBande.HommeDeMain));
        await b.Image(3);
        int Prets(int de, int a) { int n = 0; for (int i = de; i < a; i++) if (bande[i].GetComponent<ReponseDeRue>().Prepare != Signature.Aucune) n++; return n; }
        b.Egal("Avant minuit : aucun", Prets(0, 12), 0);
        HeureJeu.Avancer(20d);
        await b.Image(3);
        b.Egal("Le lendemain : deux gardes sur six", Prets(0, 6), 2);
        b.Egal("Un lieutenant sur trois", Prets(6, 9), 1);
        b.Egal("Jamais un homme de main", Prets(9, 12), 0);
        HeureJeu.Avancer(24d * 9d);
        await b.Image(3);
        b.Egal("Dix jours plus tard, on en parle encore", SignatureTireur.Active(q), Signature.Genoux);
        HeureJeu.Avancer(24d);
        await b.Image(3);
        b.Vrai("Puis on oublie : plus personne ne s'y prépare", SignatureTireur.Active(q) == Signature.Aucune && Prets(0, 12) == 0);

        // Chaque manière et sa réponse
        foreach (var (zone, cote, attendue) in new[] { (ZoneDuCorps.Crane, -1, Signature.Tete), (ZoneDuCorps.Coeur, -1, Signature.Coeur), (ZoneDuCorps.Main, 1, Signature.Bras) })
        {
            GensDEssai.Vider();
            HeureJeu.Regler(5, 10f);
            var cibles = new List<EtatBlesse>();
            for (int i = 0; i < 6; i++) cibles.Add(Adversaire(B + new Vector3(i * 3f - 8f, 0f, 0f), "Cible " + i));
            foreach (var c in cibles) c.GetComponent<CombattantPNJ>().Attaquer(Joueur.transform);
            await b.Jusqua(() => cibles.TrueForAll(c => c.GetComponent<ArmePNJ>().EstSortie), 4f);
            foreach (var c in cibles) Tirer(c, zone, cote);
            GensDEssai.Vider(false);
            HeureJeu.Avancer(24d);
            var trois = new List<EtatBlesse>();
            for (int i = 0; i < 3; i++) trois.Add(Adversaire(B + new Vector3(i * 3f - 3f, 0f, 0f), "Lieutenant " + i, RangDeBande.Lieutenant));
            await b.Image(4);
            int n = 0;
            foreach (var l in trois)
            {
                l.TryGetComponent<Protection>(out var p);
                bool pret = attendue switch { Signature.Tete => p != null && p.Casque == TypeDeCasque.PareBalles && l.GetComponent<CombattantPNJ>().Mobile, Signature.Coeur => p != null && p.Gilet == TypeDeGilet.Lourd, _ => l.GetComponent<ArmePNJ>().Deuxieme != null };
                if (pret) n++;
            }
            var avis = LaRue.PremiereImpression(q) - LaRue.Reputation(q);
            b.Vrai($"{attendue} : un lieutenant sur trois est équipé, et la première rencontre en tient compte", SignatureTireur.Active(q) == attendue && n == 1 && (attendue == Signature.Bras ? avis == new Vector2(5f, 0f) : avis == new Vector2(0f, 10f)), $"{SignatureTireur.Active(q)}, {n} équipé, {avis}");
        }
        HeureJeu.Regler(1, 10f);
        GensDEssai.Vider();
    }

    [Essai(G, 412)]
    public static async Awaitable LaReponseAuCombat(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -11f));
        GensDEssai.Vider();
        // Un mur bas de 1,1 m, entre lui et le joueur
        var mur = GameObject.CreatePrimitive(PrimitiveType.Cube);
        mur.transform.position = B + new Vector3(3f, 0.55f, 1f);
        mur.transform.localScale = new Vector3(3f, 1.1f, 0.3f);
        var prudent = Adversaire(B + new Vector3(0f, 0f, 3f), "Prudent").GetComponent<CombattantPNJ>();
        var mobile = Adversaire(B + new Vector3(-7f, 0f, 0f), "Mobile").GetComponent<CombattantPNJ>();
        var fixe = Adversaire(B + new Vector3(-13f, 0f, 0f), "Fixe").GetComponent<CombattantPNJ>();
        await b.Attendre(0.3f);
        (prudent.Prudent, mobile.Mobile) = (true, true);
        foreach (var c in new[] { prudent, mobile, fixe }) c.Attaquer(Joueur.transform);
        await b.Jusqua(() => prudent.GetComponent<ArmePNJ>().EstSortie && prudent.GetComponent<CorpsPNJ>().Moteur.VitesseSol > 0.8f, 5f);
        b.OuvrirPlanche(300, 360, 6, 2);
        for (int k = 0; k < 12; k++) { await b.FinImage(); b.PhotoMonde(prudent.transform.position + new Vector3(-0.5f, 1.4f, -2.5f), prudent.transform.position + Vector3.up * 0.95f, 46f); await b.Attendre(0.16f); }
        b.FermerPlanche("rue_vers_le_mur");
        float t0 = Time.time, cachee = 0f, levee = 0f, haut = 9f, m0 = 0f, f0 = 0f;
        Vector3 pm = mobile.transform.position, pf = fixe.transform.position;
        bool derriere = false;
        while (Time.time - t0 < 14f)
        {
            await b.Image();
            m0 += Vector3.Distance(mobile.transform.position, pm);
            f0 += Vector3.Distance(fixe.transform.position, pf);
            (pm, pf) = (mobile.transform.position, fixe.transform.position);
            if (Time.time - t0 < 6f) continue;
            Vector3 p = prudent.transform.position - mur.transform.position;
            derriere = p.z is > 0.2f and < 2.4f && Mathf.Abs(p.x) < 1.6f;
            if (prudent.EstCache) { cachee += Time.deltaTime; haut = Mathf.Min(haut, prudent.GetComponent<CorpsPNJ>().Squelette.Tete.position.y); } else levee += Time.deltaTime;
        }
        b.Vrai("« Genoux » : il se bat derrière le mur bas, tantôt caché, tantôt levé", derriere && cachee > 1.5f && levee > 1.5f, $"caché {cachee:0.0} s, levé {levee:0.0} s, tête à {haut:0.00} m quand il se cache, à {prudent.transform.position - mur.transform.position}");
        b.Vrai("« Tête » : il bouge bien plus que les autres", m0 > 3f && m0 > f0 * 3f, $"{m0:0.0} m contre {f0:0.0} m");
        b.OuvrirPlanche(300, 360, 6, 3);
        for (int i = 0; i < 2; i++)
        {
            bool voulu = i == 0;
            await b.Jusqua(() => prudent.EstCache != voulu, 4f);
            await b.Jusqua(() => prudent.EstCache == voulu, 4f);
            for (int k = 0; k < 8; k++)
            {
                await b.FinImage();
                b.PhotoMonde(prudent.transform.position + new Vector3(-1.6f, 1.3f, -2.1f), prudent.transform.position + Vector3.up * 0.95f, 46f);
                await b.Attendre(0.16f);
            }
        }
        b.PhotoMonde(prudent.transform.position + new Vector3(3f, 1.4f, 0.4f), prudent.transform.position + Vector3.up * 0.8f, 46f);
        b.PhotoMonde(Joueur.transform.position + new Vector3(0.6f, 1.9f, -1.5f), mur.transform.position + Vector3.up * 0.6f, 30f);
        b.FermerPlanche("rue_mur_bas");
        Object.DestroyImmediate(mur);
        GensDEssai.Vider();
    }

    [Essai(G, 413)]
    public static async Awaitable LesRivaux(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -9f));
        GensDEssai.Vider();
        (string nom, ZoneDuCorps z, int cote, float rancune, float peur)[] cas = { ("Rival genou", ZoneDuCorps.Genou, 0, 45f, 30f), ("Rival main", ZoneDuCorps.Main, 1, 20f, 15f), ("Rival bras", ZoneDuCorps.Bras, 0, 30f, 20f), ("Rival casque", ZoneDuCorps.Crane, -1, 30f, 25f) };
        async Awaitable<List<EtatBlesse>> Venir()
        {
            var l = new List<EtatBlesse>();
            for (int i = 0; i < cas.Length; i++) l.Add(Adversaire(B + new Vector3(i * 3f - 5f, 0f, 0f), cas[i].nom));
            await b.Attendre(0.4f);
            return l;
        }
        var avant = await Venir();
        Protection.De(avant[3].gameObject).Mettre(TypeDeCasque.PareBalles, TypeDeGilet.Aucun);
        avant[1].GetComponent<CombattantPNJ>().Attaquer(Joueur.transform);
        await b.Jusqua(() => avant[1].GetComponent<ArmePNJ>().EstSortie, 4f);
        for (int i = 0; i < cas.Length; i++)
        {
            Tirer(avant[i], cas[i].z, cas[i].cote);
            var r = Rancunes.De(FichePNJ.De(avant[i].gameObject));
            b.Vrai($"{cas[i].nom} : rancune {cas[i].rancune}, peur {cas[i].peur}", r != null && r.rancune == cas[i].rancune && r.peur == cas[i].peur, r == null ? "oublié" : $"{r.rancune}, {r.peur}");
        }
        avant[2].RecevoirDesSoins(Joueur);
        var soigne = Rancunes.De(FichePNJ.De(avant[2].gameObject));
        b.Vrai("Soigné par le joueur : rancune -20, peur +10", soigne.rancune == 10f && soigne.peur == 30f, $"{soigne.rancune}, {soigne.peur}");
        GensDEssai.Vider(false);
        var retour = await Venir();
        await b.Image(3);
        b.Vrai("Le genou : il revient en boitant, du même côté", retour[0].JambeMalade == 0 && retour[0].Actuel == EtatDuCorps.Boiteux && retour[0].Blessures.Plaies.Count == 0, $"{retour[0].Actuel}, jambe {retour[0].JambeMalade}");
        b.Vrai("La main : bandée, et il tire de l'autre main", Bandage.Nombre(retour[1]) == 1 && retour[1].GetComponent<ArmePNJ>().MainGauche);
        b.Vrai("Le bras : bandé", Bandage.Nombre(retour[2]) == 1);
        b.Vrai("Sauvé par son casque : il le garde", retour[3].TryGetComponent<Protection>(out var p) && p.Casque == TypeDeCasque.PareBalles);
        // Photos : les bandages, et la main gauche qui tient l'arme
        foreach (var e in retour) e.GetComponent<CombattantPNJ>().Attaquer(Joueur.transform);
        await b.Jusqua(() => retour[1].GetComponent<ArmePNJ>().EstSortie, 4f);
        await b.Attendre(1.2f);
        b.OuvrirPlanche(480, 420, 3, 2);
        async Awaitable Photo(Transform os, Vector3 d, float fov) { await b.FinImage(); b.PhotoMonde(os.position + d, os.position, fov); }
        var brasMain = retour[1].Corps.Squelette.Bras[1];
        await Photo(brasMain.bas, new Vector3(-0.35f, 0.2f, -0.55f), 32f);
        await Photo(brasMain.bas, new Vector3(-0.7f, 0.15f, 0.2f), 30f);
        await Photo(retour[2].Corps.Squelette.Bras[0].milieu, new Vector3(0.6f, 0.25f, -0.6f), 36f);
        await Photo(retour[1].Corps.Squelette.Bras[0].bas, new Vector3(0.9f, 0.3f, -1.3f), 45f);
        b.Vrai("Un genou brisé un jour cède à une balle deux fois plus faible", !Tirer(retour[1], ZoneDuCorps.Genou, 0, 8f).ko && Tirer(retour[0], ZoneDuCorps.Genou, 0, 8f).ko);
        // Une jambe soignée porte aussi son bandage
        var jambe = GensDEssai.Blessable(B + new Vector3(8f, 0f, 0f), 180f, "Jambe");
        await b.Attendre(0.3f);
        GensDEssai.Balle(jambe.Corps, ZoneDuCorps.Mollet, 0, 8f);
        await b.Attendre(0.5f);
        jambe.RecevoirDesSoins(Joueur);
        await b.Attendre(1f);
        await Photo(jambe.Corps.Squelette.Jambes[0].milieu, new Vector3(0.5f, 0.2f, -1f), 40f);
        await Photo(jambe.Corps.Squelette.Jambes[0].milieu, new Vector3(-0.8f, 0.3f, -1.4f), 60f);
        b.FermerPlanche("rue_bandages");
        GensDEssai.Vider();
    }

    [Essai(G, 414)]
    public static async Awaitable IlLeLaissePartir(Banc b)
    {
        await b.Placer(B + new Vector3(0f, 0f, -9.6f));
        GensDEssai.Vider();
        var e = Adversaire(B, "Rendu");
        var c = e.GetComponent<CombattantPNJ>();
        await b.Attendre(0.3f);
        c.Attaquer(Joueur.transform);
        c.SeRendre();
        await b.Attendre(3f);
        b.Egal("Trois secondes : il garde les mains en l'air", c.Choix, Decision.SeRend);
        await b.Jusqua(() => c.Choix == Decision.Fuit, 5f);
        await b.Attendre(1.5f);
        var a = LaRue.Journal.Count > 0 ? LaRue.Journal[^1] : null;
        var r = LaRue.Reputation(Quartier.Ailleurs);
        b.Vrai("Le joueur le laisse : il s'en va, et la rue le sait (respect +6, peur +5)", c.Choix == Decision.Fuit && a != null && a.acte == Acte.LaisserPartir && Pres(r.x, 6f * a.visibilite) && Pres(r.y, 5f * a.visibilite) && Vector3.Distance(e.transform.position, B) > 2f, $"{c.Choix}, {r}, à {Vector3.Distance(e.transform.position, B):0.0} m");
        GensDEssai.Vider();
    }

    [Essai(G, 415)]
    public static async Awaitable LHorlogeDuJeu(Banc b)
    {
        await b.Image();
        HeureJeu.Regler(3, 23.5f);
        int jours = 0;
        void Jour(int j) => jours++;
        HeureJeu.NouveauJour += Jour;
        try
        {
            double t = HeureJeu.Total;
            float t0 = Time.time;
            await b.Attendre(2f);
            b.Egal("1 minute réelle = 24 minutes de jeu", (float)((HeureJeu.Total - t) * 60d / ((Time.time - t0) / 60d)), 24f, 0.3f);
            b.Egal("Attendre 7 h depuis 23 h 30 : 7 h 30", (float)HeureJeu.AvancerJusqua(7f), 7.5f, 0.02f);
            b.Vrai("Le lendemain, 7 h, matin", HeureJeu.Jour == 4 && HeureJeu.Texte == "07:00" && HeureJeu.Moment == MomentDuJour.Matin && jours == 1, $"jour {HeureJeu.Jour}, {HeureJeu.Texte}, {HeureJeu.Moment}, {jours} nouveau jour");
            HeureJeu.Avancer(72d);
            b.Egal("Trois jours d'un coup : trois nouveaux jours", jours, 4);
        }
        finally { HeureJeu.NouveauJour -= Jour; HeureJeu.Regler(1, 10f); }
    }
}
