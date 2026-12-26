using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>S'effondrer et se relever (docs/DEPLACEMENT.md, partie 3).</summary>
public static class EssaisChute
{
    private const string G = "Chute";

    private static string plusBas;
    private static float rapide;
    private static PlayerRagdoll Mou(Banc b) => b.Joueur.GetComponent<PlayerRagdoll>();

    private static Transform[] OsSuivis(Banc b)
    {
        var a = b.Joueur.Animator;
        return new[] { HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
                       HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }.Select(o => a.GetBoneTransform(o)).Where(t => t != null).ToArray();
    }

    // Suit le corps du sol jusqu'à la fin du relevé. Renvoie le plus grand à-coup d'un os : de combien son déplacement change
    // d'une image à la suivante (une main peut aller vite, elle ne doit pas sauter). La première image compte en entier.
    private static async Awaitable<(float saut, string ou, float duree, float main, float bas)> SuivreLeReleve(Banc b)
    {
        var mou = Mou(b);
        var os = OsSuivis(b);
        var mains = b.Joueur.GetComponent<MainsIK>().Mains;
        var q = b.Joueur.GetComponent<Squelette>();
        var avant = new Vector3[os.Length];
        var pasAvant = new Vector3[os.Length];
        rapide = 0f;
        // La dernière image au sol sert de départ
        for (int n = 0; n < 60 * 12 && !mou.SeReleve; n++)
        {
            for (int i = 0; i < os.Length; i++) avant[i] = os[i].position;
            await b.FinImage();
        }
        float pire = 0f, debut = Time.time, main = 0f, bas = 1f;
        string ou = "";
        for (int n = 0; n < 60 * 4 && (mou.IsDown || b.Etats.Corps != null); n++)
        {
            if (n > 0) await b.FinImage();
            for (int i = 0; i < os.Length; i++)
            {
                Vector3 pas = os[i].position - avant[i];
                float d = (pas - pasAvant[i]).magnitude;
                pasAvant[i] = pas;
                rapide = Mathf.Max(rapide, pas.magnitude);
                if (d > pire) (pire, ou) = (d, $"{os[i].name} à {Time.time - debut:0.00} s");
                avant[i] = os[i].position;
                if (os[i].position.y - b.Pos.y < bas) (bas, plusBas) = (os[i].position.y - b.Pos.y, $"{os[i].name} à {Time.time - debut:0.00} s");
            }
            for (int c = 0; c < 2; c++)
                if (mains[c].Poids > 0.6f && mains[c].Manque < 0.05f && q.Bras[c].pointe.position.y - b.Pos.y < 0.11f) main += Time.deltaTime;
        }
        return (pire, ou, Time.time - debut, main, bas);
    }

    [Essai(G, 90)]
    public static async Awaitable SEffondrer(Banc b)
    {
        // 5,5 m en marchant : il tombe, puis se relève
        var mou = Mou(b);
        await b.Placer(EssaisSaut.Bord(4, 0.6f));
        b.Appuyer(Key.W); await b.Jusqua(() => !b.Moteur.AuSol, 2f); b.ToutRelacher();
        await b.Jusqua(() => mou.IsDown, 2f);
        await b.Image();
        b.Vrai("il s'effondre à l'arrivée", mou.Effondre);
        b.Vrai("l'état du corps le dit", b.Etats.Priorite == Priorites.CorpsEffondre, b.Etats.Nom);
        float t0 = Time.time;
        mou.IgnorerLesChocs(0f);
        await b.Attendre(0.7f);
        b.Vrai("au moins 0,8 s au sol", mou.Effondre, Time.time - t0);
        var r = await SuivreLeReleve(b);
        b.Vrai($"il se relève {(mou.DepuisLeDos ? "du dos" : "du ventre")} sans saut visible (cm entre deux images)", r.saut < 0.065f, $"{r.saut * 100f:0.0} : {r.ou}");
        b.Vrai("debout, il a repris la main", b.Joueur.enabled && b.Etats.Corps == null && b.Moteur.AuSol);
    }

    [Essai(G, 91)]
    public static async Awaitable SeRelever(Banc b)
    {
        var mou = Mou(b);
        int dos = 0, ventre = 0;
        foreach (var (nom, pousse, duDos) in new[] { ("poussé en arrière", new Vector3(0f, 0.5f, -3.5f), true), ("poussé en avant", new Vector3(0f, 0.5f, 3.5f), false), ("poussé de côté", new Vector3(3.5f, 0.5f, 0f), true) })
        {
            await b.Placer(Vector3.zero);
            await b.Attendre(0.3f);
            mou.KnockDown(pousse, 0.1f, 1f);
            var r = await SuivreLeReleve(b);
            if (mou.DepuisLeDos) dos++; else ventre++;
            if (nom != "poussé de côté") b.Egal(nom + " : il se relève du dos", mou.DepuisLeDos, duDos);
            b.Vrai(nom + " : aucun saut visible (cm)", r.saut < 0.065f, $"{r.saut * 100f:0.0} : {r.ou}");
            b.Vrai(nom + " : aucun geste trop rapide (cm par image)", rapide < 0.11f, rapide * 100f);
            b.Egal(nom + " : durée", mou.DureeDuReleve, mou.DepuisLeDos ? 1.4f : 1.2f, 0.01f);
            b.Vrai(nom + " : une main posée au sol", r.main > 0.15f, $"{r.main:0.00} s");
            b.Vrai(nom + " : rien ne passe sous le sol (cm)", r.bas > -0.03f, $"{r.bas * 100f:0.0} {plusBas}");
            b.Vrai(nom + " : debout", b.Moteur.PlaceDebout() && b.Moteur.Hauteur > 1.7f && !b.Moteur.EstAccroupi, b.Moteur.Hauteur);
        }
        b.Vrai("les deux façons ont servi", dos > 0 && ventre > 0, $"{dos} du dos, {ventre} du ventre");
    }

    [Essai(G, 92)]
    public static async Awaitable Articulations(Banc b)
    {
        var mou = Mou(b);
        float coudeMax = -99f, genouMax = -99f, tete = 0f, pire = 0f, durable = 0f, longtemps = 0f;
        string ou = "", ouLongtemps = "";
        for (int n = 0; n < 24; n++)
        {
            if (n % 12 == 0) Random.InitState(4 + n);
            await b.Placer(new Vector3(0f, n % 3 == 0 ? 2.5f : 0f, 0f), n * 30f);
            Vector2 d = Random.insideUnitCircle.normalized * Random.Range(3f, 9f);
            mou.KnockDown(new Vector3(d.x, Random.Range(0f, 3f), d.y), Random.Range(0.1f, 1f), Random.Range(0.1f, 1f));
            for (int i = 0; i < 90; i++)
            {
                await b.FinImage(); // la pose vue à l'écran
                if (!mou.Effondre) break;
                if (i < 8) continue; // le geste interrompu peut commencer un peu hors limites
                for (int k = 0; k < 4; k++) if (k < 2) coudeMax = Mathf.Max(coudeMax, mou.Corps.Flexion(k)); else genouMax = Mathf.Max(genouMax, mou.Corps.Flexion(k));
                tete = Mathf.Max(tete, mou.Corps.RotationDeLaTete);
                float trop = mou.Corps.Depassement(out string os);
                if (trop > pire) (pire, ou) = (trop, $"chute {n}, image {i}, {os}");
                durable = trop > 12f ? durable + Time.deltaTime : 0f;
                if (durable > longtemps) (longtemps, ouLongtemps) = (durable, $"chute {n}, {os}");
            }
            durable = 0f;
        }
        b.Vrai("coudes et genoux ne se plient pas trop (degrés)", coudeMax < 155f && genouMax < 155f, $"{coudeMax:0} et {genouMax:0}");
        b.Vrai("la tête ne tourne pas de plus de 80 degrés", tete < 80f, tete);
        b.Vrai("aucune articulation ne se retourne, même au moment d'un choc (degrés au-delà de la limite)", pire < 45f, $"{pire:0} : {ou}");
        b.Vrai("et un dépassement ne dure jamais plus de 0,2 s", longtemps < 0.2f, $"{longtemps:0.00} s, {ouLongtemps}");
    }

    [Essai(G, 93)]
    public static async Awaitable Physique(Banc b)
    {
        var mou = Mou(b);
        var a = b.Joueur.Animator;
        Transform tete = a.GetBoneTransform(HumanBodyBones.Head), mainG = a.GetBoneTransform(HumanBodyBones.LeftHand), mainD = a.GetBoneTransform(HumanBodyBones.RightHand);

        // Chaque os garde sa vitesse : en plein sprint, la jambe qui avance va plus vite que le bassin
        await b.Placer(Vector3.zero);
        b.Appuyer(Key.W, Key.LeftShift); await b.Attendre(2f);
        Transform pG = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg), pD = a.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        Vector3 vg = default, vd = default, vh = default;
        // Au moment où une jambe avance et l'autre recule (deux fois par foulée, les deux genoux vont à la même vitesse)
        for (int i = 0; i < 40 && Mathf.Abs(vg.z - vd.z) < 4f; i++)
        {
            await b.FinImage(); Vector3 g0 = pG.position, d0 = pD.position, h0 = mou.Corps.Hips.position;
            await b.FinImage(); (vg, vd, vh) = ((pG.position - g0) * 60f, (pD.position - d0) * 60f, (mou.Corps.Hips.position - h0) * 60f);
        }
        await b.Image();
        mou.KnockDown(Vector3.zero, 1f, 1f); b.ToutRelacher();
        Vector3 rg = pG.GetComponent<Rigidbody>().GetPointVelocity(pG.position), rd = pD.GetComponent<Rigidbody>().GetPointVelocity(pD.position), rh = mou.Corps.HipsBody.linearVelocity;
        b.Vrai("chaque os garde sa vitesse (m/s d'écart)", (rg - vg).magnitude < 2f && (rd - vd).magnitude < 2f && (rh - vh).magnitude < 1.5f, $"genoux {(rg - vg).magnitude:0.0} et {(rd - vd).magnitude:0.0}, bassin {(rh - vh).magnitude:0.0} ; les deux genoux vont à {rg.z:0.0} et {rd.z:0.0}");
        b.Vrai("les deux jambes n'ont pas la même", Mathf.Abs(rg.z - rd.z) > 1.5f, $"{Mathf.Abs(rg.z - rd.z):0.0} ; {b.Moteur.VitesseSol:0.0} m/s, z {b.Pos.z:0.0}, souffle {b.Moteur.Souffle.Valeur:0}, {b.Etats.Nom}, {b.Moteur.Allure}");
        await b.Jusqua(() => !mou.IsDown, 12f);

        // Les bras protègent la tête
        await b.Placer(Vector3.zero);
        await b.FinImage();
        float loinAvant = Mathf.Min(Vector3.Distance(mainG.position, tete.position), Vector3.Distance(mainD.position, tete.position));
        mou.KnockDown(new Vector3(0f, 0f, 3f), 0.1f, 1f);
        await b.Attendre(0.3f); await b.FinImage();
        float pres = Mathf.Max(Vector3.Distance(mainG.position, tete.position), Vector3.Distance(mainD.position, tete.position));
        b.Vrai("0,3 s plus tard, les deux mains sont près de la tête (m)", pres < 0.53f && pres < loinAvant - 0.1f, $"{loinAvant:0.00} avant, {pres:0.00} après");
        await b.Jusqua(() => !mou.IsDown, 12f);

        // L'impact va à l'os touché
        await b.Placer(Vector3.zero);
        await b.FinImage();
        var torse = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        mou.Effondrer(torse.position + Vector3.forward * 0.1f, new Vector3(0f, 0f, -30f));
        await b.Attendre(0.03f);
        float vEpaule = torse.GetComponent<Rigidbody>().linearVelocity.z, vBassin = mou.Corps.HipsBody.linearVelocity.z;
        b.Vrai("touché à l'épaule : elle part avant le bassin (m/s)", vEpaule < vBassin - 0.6f, $"{vEpaule:0.0} contre {vBassin:0.0}");
        await b.Jusqua(() => !mou.IsDown, 12f);
    }

    [Essai(G, 94)]
    public static async Awaitable SelonLaVie(Banc b)
    {
        var mou = Mou(b);
        foreach (var (vie, facteur, main, vacille) in new[] { (100f, 1f, false, false), (40f, 1.3f, true, false), (20f, 1.6f, true, true) })
        {
            await b.Placer(Vector3.zero);
            await b.Attendre(0.2f);
            // En plusieurs fois : plus de 40 d'un coup le ferait déjà tomber
            while (b.Sante.PointsDeVie > vie + 0.1f) b.Sante.RecevoirDegats(Mathf.Min(25f, b.Sante.PointsDeVie - vie));
            mou.KnockDown(new Vector3(0f, 0.5f, -3f), 0.1f, 1f);
            mou.IgnorerLesChocs(5f);
            await b.Jusqua(() => mou.SeReleve, 10f);
            float t0 = Time.time;
            bool tenue = false, tangue = false;
            var ik = b.Joueur.GetComponent<MainsIK>().Mains[1];
            var ventre = b.Joueur.GetComponent<Squelette>().Colonne[0];
            await b.Jusqua(() => { tenue |= ik.Poids > 0.95f && Vector3.Distance(ik.Point, ventre.position) < 0.3f; return !mou.IsDown; }, 8f);
            float duree = Time.time - t0;
            await b.Jusqua(() => { tangue |= b.Etats.Nom == "Vacille"; tenue |= ik.Poids > 0.95f && Vector3.Distance(ik.Point, ventre.position) < 0.3f; return false; }, 1.6f);
            b.Egal($"{vie:0} PV : il se relève en", duree, (mou.DepuisLeDos ? 1.4f : 1.2f) * facteur, 0.08f);
            b.Egal($"{vie:0} PV : une main sur la blessure", tenue, main);
            b.Egal($"{vie:0} PV : il vacille", tangue, vacille);
            b.Vrai($"{vie:0} PV : puis il est libre", b.Etats.Corps == null, b.Etats.Nom);
        }
        // 0 PV
        await b.Placer(Vector3.zero);
        for (int i = 0; i < 5; i++) b.Sante.RecevoirDegats(25f);
        await b.Image(2);
        b.Vrai("0 PV : hors de combat, il s'effondre", mou.Effondre && b.Etats.Priorite == Priorites.HorsDeCombat, b.Etats.Nom);
        await b.Attendre(4.5f);
        b.Vrai("il ne se relève pas", mou.Effondre && b.Sante.EstHorsDeCombat);
        await b.Jusqua(() => !mou.IsDown, 6f);
        b.Vrai("puis il revient avec toute sa vie", !mou.IsDown && b.Sante.PointsDeVie > 99f);
    }

    [Essai(G, 95)]
    public static async Awaitable CasDeChute(Banc b)
    {
        int alertes = b.Etats.Alertes;
        var mou = Mou(b);
        // Plus de 40 points d'un coup
        await b.Placer(Vector3.zero);
        b.Sante.RecevoirDegats(35f); await b.Image(2);
        b.Vrai("35 points d'un coup : il encaisse", !mou.IsDown);
        await b.Placer(Vector3.zero);
        b.Sante.RecevoirDegats(45f); await b.Image(2);
        b.Vrai("45 points d'un coup : il s'effondre", mou.Effondre);

        // Le stick permet de se relever plus tôt
        await b.Placer(Vector3.zero);
        float[] temps = new float[2], ralenti = new float[2], contact = new float[2];
        for (int i = 0; i < 2; i++)
        {
            await b.Placer(Vector3.zero);
            mou.KnockDown(new Vector3(0f, 1.5f, -9f), 0.8f, 1f); // il glisse et roule encore un peu au sol
            if (i == 1) b.Appuyer(Key.W);
            float t0 = Time.time;
            // Moment où le bassin s'est assez calmé : moins de 1 m/s s'il pousse le stick, moins de 0,3 m/s sinon
            temps[i] = await b.Jusqua(() => { if (ralenti[i] == 0f && mou.Corps.HipsSpeed < (i == 1 ? 1f : 0.3f) && Time.time - t0 > 0.3f) ralenti[i] = Time.time - t0; if (contact[i] == 0f && mou.Corps.Hips.position.y < 0.5f) contact[i] = Time.time - t0; return mou.SeReleve; }, 10f);
            b.ToutRelacher();
            await b.Jusqua(() => !mou.IsDown, 5f);
        }
        b.Vrai("sans rien toucher : il attend d'être immobile une demi-seconde", temps[0] >= ralenti[0] + 0.45f && temps[0] >= contact[0] + 0.78f, $"au sol à {contact[0]:0.00} s, calme à {ralenti[0]:0.00} s, se relève à {temps[0]:0.00} s");
        b.Vrai("bouger le stick : il se relève dès qu'il a fini de glisser, jamais avant 0,8 s au sol", temps[1] <= Mathf.Max(contact[1] + 0.8f, ralenti[1]) + 0.1f && temps[1] >= contact[1] + 0.78f, $"au sol à {contact[1]:0.00} s, calme à {ralenti[1]:0.00} s, se relève à {temps[1]:0.00} s");

        // Sous un plafond bas
        await b.Placer(Vector3.zero);
        mou.KnockDown(new Vector3(0f, 0.5f, -3f), 0.1f, 1f);
        await b.Attendre(0.7f);
        var plafond = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plafond.transform.localScale = new Vector3(8f, 0.2f, 8f);
        plafond.transform.position = new Vector3(0f, 1.45f, 0f);
        Physics.SyncTransforms();
        await b.Jusqua(() => !mou.IsDown, 10f);
        await b.Attendre(0.6f); await b.FinImage();
        float tete = b.Joueur.GetComponent<Squelette>().Tete.position.y + 0.12f;
        b.Vrai("plafond à 1,35 m : il se relève accroupi", b.Moteur.EstAccroupi && b.Moteur.Hauteur < 1.3f && tete < 1.4f, $"tête à {tete:0.00} m");
        Object.Destroy(plafond);
        b.Moteur.AccroupiVoulu = false;
        await b.Attendre(0.5f);

        // Retomber en se relevant
        await b.Placer(Vector3.zero);
        mou.KnockDown(new Vector3(0f, 0.5f, -3f), 0.1f, 1f);
        await b.Jusqua(() => mou.SeReleve, 10f); await b.Attendre(0.5f);
        b.Vrai("percuté pendant qu'il se relève : il retombe", mou.KnockDown(new Vector3(3f, 1f, 0f), 1f, 0.4f) && mou.Effondre);
        await b.Jusqua(() => !mou.IsDown, 12f);
        b.Vrai("et finit debout, libre", b.Joueur.enabled && b.Etats.Corps == null && b.Moteur.Corps.enabled);

        // Sur une pente
        await b.Placer(b.SurPente20(5f));
        mou.KnockDown(new Vector3(0f, 0.5f, -2f), 0.1f, 1f);
        var pente = await SuivreLeReleve(b);
        b.Vrai("sur une pente de 20 degrés : sans saut visible (cm)", pente.saut < 0.065f && !mou.IsDown, $"{pente.saut * 100f:0.0} : {pente.ou}");
        b.Egal("aucun état bloqué", b.Etats.Alertes, alertes);
    }

    [Essai(G, 96)]
    public static async Awaitable ParUneVoiture(Banc b)
    {
        // « Percuté par une voiture : il s'effondre, quel que soit son état »
        var mou = Mou(b);
        foreach (var (nom, kmh) in new[] { ("debout", 20f), ("en sprint", 40f), ("accroupi", 40f), ("en l'air", 40f) })
        {
            await b.Placer(new Vector3(-90f, 0f, 0f), 90f);
            var h = await EssaisVoiture.Auto(b, new Vector3(-90f, 0.05f, -14f));
            await b.Placer(new Vector3(-90f + (nom == "en sprint" ? -4f : 0f), 0f, 0f), 90f);
            var corps = h.GetComponentInParent<Rigidbody>();
            if (nom == "accroupi") { await b.Taper(Key.C); await b.Attendre(0.4f); }
            if (nom == "en sprint") b.Appuyer(Key.W, Key.LeftShift);
            float v = kmh / 3.6f;
            bool saute = false;
            float vie = b.Sante.PointsDeVie;
            for (int i = 0; i < 240 && !mou.IsDown; i++)
            {
                float distance = b.Pos.z - corps.position.z;
                if (nom == "en sprint") corps.position = new Vector3(Mathf.Max(corps.position.x, b.Pos.x), corps.position.y, corps.position.z);
                corps.linearVelocity = new Vector3(0f, corps.linearVelocity.y, v);
                if (nom == "en l'air" && !saute && distance < v * 0.32f + 2f) { saute = true; b.Appuyer(Key.Space); }
                await b.Image();
            }
            b.ToutRelacher();
            b.Vrai($"{nom}, à {kmh:0} km/h : il s'effondre", mou.Effondre);
            b.Vrai($"{nom} : blessé", b.Sante.PointsDeVie < vie, vie - b.Sante.PointsDeVie);
            corps.linearVelocity = Vector3.zero;
            await b.Jusqua(() => !mou.IsDown, 14f);
            b.Vrai($"{nom} : puis debout", !mou.IsDown && b.Joueur.enabled);
            EssaisVoiture.Ranger(b, h);
            await b.Image(3);
        }
    }

    // ------------------------------------------------------------------
    // Photos
    // ------------------------------------------------------------------

    [Essai("PhotosChute", 570)]
    public static async Awaitable ChutesEnPhotos(Banc b)
    {
        var mou = Mou(b);
        await b.Placer(Vector3.zero);
        await b.Attendre(0.3f);
        async Awaitable Filmer(string nom, int images, float pas, Vector3 vers, float distance = 4.2f)
        {
            b.OuvrirPlanche(230, 230, 8, (images + 7) / 8);
            for (int i = 0; i < images; i++)
            {
                await b.FinImage();
                Vector3 c = mou.Effondre ? mou.Corps.Hips.position : b.Pos + Vector3.up * 0.8f;
                c.y = Mathf.Max(0.6f, c.y * 0.6f);
                b.PhotoMonde(c + vers.normalized * distance + Vector3.up * 0.7f, c, 34f);
                if (i < images - 1) await b.Attendre(pas);
            }
            b.FermerPlanche(nom);
        }
        foreach (var (nom, pousse) in new[] { ("arriere", new Vector3(0f, 0.3f, -3.5f)), ("avant", new Vector3(0f, 0.3f, 3.5f)) })
        {
            await b.Placer(Vector3.zero); await b.Attendre(0.3f);
            mou.KnockDown(pousse, 0.1f, 1f);
            await Filmer("chute_" + nom, 16, 0.05f, Vector3.right);
            await b.Jusqua(() => mou.SeReleve, 10f);
            await Filmer("releve_" + nom, 24, 0.055f, Vector3.right);
        }
        await b.Placer(EssaisSaut.Bord(4, 0.6f)); b.Appuyer(Key.W); await b.Jusqua(() => !b.Moteur.AuSol, 2f); b.ToutRelacher();
        await b.Jusqua(() => b.Moteur.VitesseVerticale < -10f || mou.IsDown, 2f);
        await Filmer("chute_5m", 16, 0.05f, new Vector3(1f, 0f, 0.4f));
        await b.Placer(Vector3.zero);
        while (b.Sante.PointsDeVie > 20.1f) b.Sante.RecevoirDegats(Mathf.Min(25f, b.Sante.PointsDeVie - 20f));
        mou.KnockDown(new Vector3(0f, 0.3f, -3f), 0.1f, 1f); mou.IgnorerLesChocs(5f);
        await b.Jusqua(() => mou.SeReleve, 10f);
        await Filmer("releve_blesse", 32, 0.11f, new Vector3(1f, 0f, 0.7f));
    }
}
