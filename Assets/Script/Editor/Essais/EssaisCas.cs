using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Les cas précis, un long enchaînement et mille commandes au hasard (docs/DEPLACEMENT.md, partie 12 et tests).</summary>
public static class EssaisCas
{
    private const string G = "Cas";
    private static T Le<T>(Banc b) where T : Component => b.Joueur.GetComponent<T>();
    private static readonly Vector3 Plat = new Vector3(-40f, 0f, 0f);

    // Les lignes du tableau qui ne sont pas déjà dans les essais du saut, du couvert, des portes, de la grimpe et de la nage
    [Essai(G, 390)]
    public static async Awaitable Precis(Banc b)
    {
        // Sprinter en visant
        await b.Armer();
        await b.Placer(Plat);
        b.ClicDroit(true);
        await b.Attendre(0.7f);
        bool visait = b.Posture.Actuelle == Posture.EnVisee;
        b.Appuyer(Key.W, Key.LeftShift);
        b.ClicDroit(false);
        float repos = -1f, sprint = -1f, t0 = Time.time;
        await b.Jusqua(() =>
        {
            if (repos < 0f && b.Posture.Actuelle == Posture.AuRepos) repos = Time.time - t0;
            if (sprint < 0f && b.Moteur.VitesseSol > 4.5f) sprint = Time.time - t0;
            return sprint >= 0f;
        }, 3f);
        b.Vrai("sprinter en visant : l'arme passe au repos, puis le sprint démarre", visait && repos >= 0f && sprint > repos, $"repos à {repos:0.00} s, sprint à {sprint:0.00} s");
        b.ToutRelacher();
        await b.Attendre(1.2f);

        // Tirer pendant une roulade : 0,15 s après la fin, si le clic est encore en mémoire
        var s = Le<SautAgressif>(b);
        foreach (bool tard in new[] { true, false })
        {
            await b.Placer(Plat + new Vector3(0f, 0f, -20f));
            b.Arme.RemplirLesMunitions();
            b.Arme.tirageEnrayage = () => 1f;
            b.Appuyer(Key.W, Key.LeftShift);
            await b.Attendre(1.8f);
            await b.Taper(Key.Space); await b.Image(3); await b.Taper(Key.Space);
            await b.Jusqua(() => s.EnRoulade, 2f);
            b.Relacher(Key.LeftShift);
            if (tard) await b.Jusqua(() => !s.EnRoulade || b.Etats.Corps != null && b.Etats.Corps.Temps > 0.46f, 1f); // juste avant la fin
            int balles = b.Arme.Etat.balles;
            b.ClicGauche(true); await b.Image(2); b.ClicGauche(false);
            bool pendant = false;
            await b.Jusqua(() => { pendant |= s.EnRoulade && b.Arme.Etat.balles < balles; return !s.EnRoulade; }, 1f);
            float fin = Time.time, tir = -1f;
            await b.Jusqua(() => { if (b.Arme.Etat.balles < balles) tir = Time.time - fin; return tir >= 0f; }, 0.8f);
            b.Vrai(tard ? "clic juste avant la fin d'une roulade : tir permis 0,15 s après, puis le temps de lever l'arme" : "clic au début de la roulade : jamais de tir pendant", !pendant && (!tard || (tir > 0.08f && tir < 0.45f)), $"{tir:0.00} s");
            b.ToutRelacher();
            await b.Attendre(0.8f);
        }
        b.Inventaire.Choisir(0);
        await b.Attendre(0.8f);

        // Percuté par une voiture, quel que soit son état
        foreach (string etat in new[] { "debout", "accroupi", "en l'air" })
        {
            await b.Placer(new Vector3(-90f, 0f, -100f), 180f);
            var h = await EssaisVoiture.Auto(b, new Vector3(-90f, 0.05f, -112f));
            if (etat == "accroupi") { await b.Taper(Key.C); await b.Attendre(0.4f); }
            var mou = Le<PlayerRagdoll>(b);
            bool saute = false;
            float t = 0f;
            for (; t < 3f && !mou.Effondre; t += Time.deltaTime)
            {
                h.Conduite.Corps.linearVelocity = h.transform.forward * 9f; // 32 km/h, sans conducteur
                if (etat == "en l'air" && !saute && h.transform.position.z > -105.6f) { saute = true; b.Appuyer(Key.Space); }
                await b.Image();
            }
            b.Relacher(Key.Space);
            b.Vrai($"percuté par une voiture, {etat} : il s'effondre", mou.Effondre, $"après {t:0.0} s");
            EssaisVoiture.Ranger(b, h);
            mou.RemettreDebout();
        }

        // Un choc de voiture dans son couvert : la voiture qui le cache est heurtée de l'autre côté
        foreach (float vitesse in new[] { 4f, 13f })
        {
            await b.Placer(new Vector3(-90f, 0f, -100f), 180f);
            var abri = await EssaisVoiture.Auto(b, new Vector3(-90f, 0.05f, -112f));
            abri.name = "Voiture qui cache"; // une seconde voiture d'essai remplacerait la première
            var autre = await EssaisVoiture.Auto(b, new Vector3(-102f, 0.05f, -112f), 90f);
            var c = Le<ACouvert>(b); var mou = Le<PlayerRagdoll>(b); var d = Le<Desequilibre>(b);
            await b.Placer(new Vector3(-88.3f, 0.02f, -112.3f), 270f);
            await b.Taper(Key.Q);
            await b.Attendre(0.9f);
            bool cache = c.EnCours, trebuche = false, tombe = false;
            float choc = -1f;
            for (float t = 0f; t < 4f && (choc < 0f || Time.time - choc < 0.7f); t += Time.deltaTime)
            {
                if (choc < 0f) autre.Conduite.Corps.linearVelocity = autre.transform.forward * vitesse;
                if (choc < 0f && abri.Conduite.Corps.linearVelocity.magnitude > 0.5f) choc = Time.time;
                trebuche |= d.EnCours; tombe |= mou.Effondre;
                await b.Image();
            }
            b.Vrai($"choc à {vitesse * 3.6f:0} km/h dans la voiture qui le cache : il quitte le mur et {(vitesse > 10f ? "s'effondre" : "trébuche")}", cache && choc > 0f && !c.EnCours && (vitesse > 10f ? tombe : trebuche || tombe), $"caché {cache}, trébuche {trebuche}, tombe {tombe}");
            mou.RemettreDebout();
            EssaisVoiture.Ranger(b, autre);
            EssaisVoiture.Ranger(b, abri);
        }

        // Souffle à 0 en plein sprint
        await b.Placer(Plat);
        b.Appuyer(Key.W, Key.LeftShift);
        await b.Attendre(2f);
        float avant = b.Moteur.VitesseSol;
        b.Souffle.Remettre(0.05f);
        await b.Jusqua(() => b.Moteur.Allure != Allure.Sprint, 1f);
        t0 = Time.time;
        await b.Jusqua(() => b.Moteur.VitesseSol < b.Moteur.Reglages.trot.vitesse + 0.15f, 2f);
        b.Egal("souffle à 0 en plein sprint : il ralentit jusqu'au trot en 0,5 s", Time.time - t0, 0.5f, 0.12f);
        await b.Attendre(0.5f);
        b.Vrai("et il continue au trot", avant > 6f && Mathf.Abs(b.Moteur.VitesseSol - b.Moteur.Reglages.trot.vitesse) < 0.2f, $"{avant:0.0} puis {b.Moteur.VitesseSol:0.0} m/s");
        b.ToutRelacher();
        await b.Attendre(1f);

        // Entrer en voiture en l'air
        await b.Placer(new Vector3(-92f, 0f, -120.5f), 90f);
        var auto = await EssaisVoiture.Auto(b);
        var lien = Le<PlayerVehicleInteraction>(b);
        var geste = Le<EntreeSortie>(b);
        await b.Taper(Key.Space);
        await b.Jusqua(() => !b.Moteur.AuSol, 0.5f);
        bool vole = !b.Moteur.AuSol;
        await b.Taper(Key.E);
        b.Vrai("demander à entrer en voiture en l'air : refusé", vole && !lien.IsInVehicle && !geste.Occupe, $"en l'air {vole}, {geste.EnCours}");
        await b.Jusqua(() => b.Moteur.AuSol, 2f);
        await b.Attendre(0.4f);
        await b.Taper(Key.E);
        b.Vrai("au sol : accepté", geste.Occupe, geste.EnCours.ToString());
        EssaisVoiture.Ranger(b, auto);
    }

    [Essai(G, 391)]
    public static async Awaitable Enchainer(Banc b)
    {
        // Une terrasse avec une porte, une rue de 6 m, une autre terrasse avec un mur
        Vector3 o = new Vector3(-150f, 0f, 40f);
        var decor = SceneEssai.Parcours(o);
        try
        {
            await b.Placer(o + new Vector3(0f, 3f, 2f));
            var saut = Le<SautAgressif>(b); var rattrape = Le<RattrapageBord>(b); var couvert = Le<ACouvert>(b); var grimpe = Le<Grimper>(b);
            var vus = new List<string>();
            void Vu(string n) { if (!vus.Contains(n)) vus.Add(n); }
            float arret = 0f, pireArret = 0f, debut = Time.time;
            string ou = "";
            void Suivre()
            {
                if (saut.EnVol) Vu("saut agressif");
                if (rattrape.EnCours || grimpe.EnCours) Vu("rattrapage");
                if (couvert.EnCours) Vu("couvert");
                // Un arrêt involontaire : presque immobile sans qu'aucun geste ne l'explique
                bool immobile = b.Moteur.AuSol && b.Moteur.VitesseSol < 0.5f && b.Etats.Corps == null && Time.time - debut > 0.5f;
                arret = immobile ? arret + Time.deltaTime : 0f;
                if (arret > pireArret) { pireArret = arret; ou = $"z {b.Pos.z - o.z:0.0}"; }
            }
            b.Appuyer(Key.W, Key.LeftShift);
            await b.Jusqua(() => { Suivre(); if (Le<PasserPorte>(b).EnCours) Vu("porte"); return b.Pos.z > o.z + 30f - 0.35f - b.Moteur.VitesseSol / 60f; }, 12f);
            if (b.Pos.z > o.z + 13f) Vu("porte");
            float vitesse = b.Moteur.VitesseSol;
            await b.Taper(Key.Space); await b.Image(2); await b.Taper(Key.Space);
            b.Appuyer(Key.W, Key.LeftShift);
            await b.Jusqua(() => { Suivre(); return b.Pos.z > o.z + 49.6f && b.Moteur.AuSol; }, 10f);
            float fin = Time.time - debut;
            await b.Taper(Key.Q);
            await b.Jusqua(() => { Suivre(); return couvert.EnCours && couvert.Actuelle == ACouvert.Phase.Colle; }, 3f);
            b.ToutRelacher();
            b.Vrai("sprint, porte, saut agressif, rattrapage et couvert : tout s'enchaîne", vus.Count == 4 && couvert.EnCours && b.Pos.y > o.y + 2.9f, string.Join(", ", vus) + $" ; {fin:0.0} s, élan de {vitesse:0.0} m/s");
            b.Vrai("aucun arrêt involontaire", pireArret < 0.15f, $"{pireArret:0.00} s, {ou}");
            couvert.Quitter();
        }
        finally { Object.Destroy(decor); }
        await b.Placer(Vector3.zero);
    }

    [Essai(G, 392)]
    public static async Awaitable MilleCommandes(Banc b)
    {
        // Mille commandes en dix minutes de jeu, dans vingt endroits : jamais bloqué, jamais hors du décor
        var hasard = new System.Random(20);
        (string nom, Vector3 ou, float yaw)[] zones =
        {
            ("terrain plat", Plat, 0f), ("portes", EssaisPortes.Rangee + new Vector3(0f, 0f, -2f), 0f), ("murs", EssaisGrimper.Mur(2, 2f), 0f), ("toits", EssaisGrimper.Toits + new Vector3(0f, 5f, -6f), 0f),
            ("couverts", EssaisCouvert.Zone + new Vector3(9f, 0f, -2f), 0f), ("piscine", EssaisNage.Bassin + new Vector3(0f, 0f, -14f), 0f), ("ruelles", new Vector3(-59.7f, 0f, 9f), 0f), ("voiture", new Vector3(-12f, 0f, 10f), -90f),
            ("sauts", new Vector3(90f, 0f, -8f), 0f), ("escalier", new Vector3(56f, 0f, -3f), 0f),
        };
        var directions = new[] { Key.W, Key.W, Key.W, Key.A, Key.S, Key.D };
        var actions = new[] { Key.Space, Key.Space, Key.C, Key.Q, Key.E, Key.R, Key.LeftAlt, Key.Digit1, Key.Digit2, Key.F, Key.X };
        var defauts = new List<string>();
        var journal = new Queue<string>();
        void Dire(string s) { journal.Enqueue(s); if (journal.Count > 8) journal.Dequeue(); }
        int commandes = 0, dedans = 0;
        float debut = Time.time;
        await b.Armer();
        for (int tour = 0; tour < 20; tour++)
        {
            var zone = zones[tour % zones.Length];
            await b.Placer(zone.ou, zone.yaw);
            Time.captureDeltaTime = 1f / 30f;
            float yaw = zone.yaw, vitesseYaw = 0f;
            for (int k = 0; k < 50; k++)
            {
                commandes++;
                switch (hasard.Next(9))
                {
                    case 0: case 1: case 2: b.Relacher(directions); var d = directions[hasard.Next(directions.Length)]; b.Appuyer(d); Dire("" + d); break;
                    case 3: if (hasard.Next(2) == 0) { b.Appuyer(Key.LeftShift); Dire("sprint"); } else { b.Relacher(Key.LeftShift); Dire("fin du sprint"); } break;
                    case 4: case 5: case 6: var a = actions[hasard.Next(actions.Length)]; Dire("" + a); await b.Taper(a); if (a == Key.Space && hasard.Next(3) == 0) await b.Taper(a); break;
                    case 7: bool v = hasard.Next(2) == 0; b.ClicDroit(v); Dire(v ? "vise" : "ne vise plus"); break;
                    default: Dire("tire"); b.ClicGauche(true); await b.Image(2); b.ClicGauche(false); break;
                }
                if (hasard.Next(3) == 0) vitesseYaw = (float)(hasard.NextDouble() * 2 - 1) * 200f;
                for (int i = 0; i < 18; i++)
                {
                    yaw += vitesseYaw * Time.deltaTime;
                    b.Vue.Orienter(yaw, 10f);
                    await b.Image();
                    // Hors du décor : sous le sol, ou loin de tout
                    Vector3 p = b.Pos;
                    if (p.y < -5f || Mathf.Abs(p.x) > 201f || Mathf.Abs(p.z) > 201f) { defauts.Add($"{zone.nom} : hors du décor en {p} après {string.Join(", ", journal)}"); await b.Placer(zone.ou, zone.yaw); Time.captureDeltaTime = 1f / 30f; }
                    // Dans un mur : le milieu du corps à l'intérieur d'une collision, plusieurs images de suite
                    bool dans = b.Joueur.enabled && b.Etats.Corps == null && Physics.OverlapSphere(p + Vector3.up * 0.7f, 0.06f, ~0, QueryTriggerInteraction.Ignore).Any(c => !c.transform.IsChildOf(b.Joueur.transform));
                    dedans = dans ? dedans + 1 : 0;
                    if (dedans == 10) defauts.Add($"{zone.nom} : dans le décor en {p} après {string.Join(", ", journal)}");
                }
            }
            string bloque = await Debloquer(b);
            if (bloque != null) defauts.Add($"{zone.nom} : {bloque} après {string.Join(", ", journal)}");
        }
        b.ToutRelacher();
        b.Vrai("1 000 commandes au hasard en 10 minutes : aucun blocage, aucune sortie du décor", defauts.Count == 0 && commandes == 1000 && Time.time - debut >= 600f, defauts.Count == 0 ? $"{commandes} commandes en {(Time.time - debut) / 60f:0.0} minutes de jeu" : string.Join(" | ", defauts));
        await b.Placer(Vector3.zero);
    }

    // Tout est relâché : il doit pouvoir repartir par des commandes normales. Renvoie le problème, ou null.
    private static async Awaitable<string> Debloquer(Banc b)
    {
        b.ToutRelacher();
        var lien = Le<PlayerVehicleInteraction>(b);
        var mou = Le<PlayerRagdoll>(b);
        if (await b.Jusqua(() => !mou.IsDown, 20f) >= 20f) return "toujours au sol";
        if (lien.IsInVehicle || Le<EntreeSortie>(b).Occupe)
        {
            await b.Attendre(3f);
            if (lien.IsInVehicle) { await b.Taper(Key.E); await b.Jusqua(() => !lien.IsInVehicle, 12f); }
            if (lien.IsInVehicle) return "coincé dans la voiture";
        }
        float tenu = await b.Jusqua(() => b.Etats.Corps == null || Le<Suspension>(b).EnCours || Le<ACouvert>(b).EnCours || Le<Nage>(b).EnCours || Le<MonterEchelle>(b).EnCours, 8f);
        if (tenu >= 8f) return $"geste « {b.Etats.Corps?.Nom} » sans fin";
        if (Le<ACouvert>(b).EnCours) { await b.Taper(Key.Q); await b.Attendre(0.6f); }
        if (Le<Suspension>(b).EnCours || Le<MonterEchelle>(b).EnCours) { await b.Taper(Key.C); await b.Jusqua(() => b.Moteur.AuSol || Le<Nage>(b).EnCours, 6f); await b.Jusqua(() => !mou.IsDown && b.Etats.Corps == null, 12f); }
        // Il repart dans au moins une direction
        float mieux = 0f;
        for (int i = 0; i < 4 && mieux < 0.5f; i++)
        {
            Vector3 p = b.Pos;
            b.Vue.Orienter(i * 90f, 10f);
            b.Appuyer(Key.W);
            await b.Attendre(1.2f);
            b.Relacher(Key.W);
            mieux = Mathf.Max(mieux, Vector3.Distance(p, b.Pos));
            await b.Jusqua(() => !mou.IsDown, 15f);
        }
        return mieux >= 0.5f ? null : $"il ne bouge plus ({mieux:0.0} m, geste {b.Etats.Corps?.Nom}, sol {b.Moteur.AuSol}, {b.Pos})";
    }
}
