using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Grimper, descendre, se suspendre, se rattraper, échelle (docs/DEPLACEMENT.md, partie 4).</summary>
public static class EssaisGrimper
{
    private const string G = "Grimper", D = "Descendre", R = "Rattraper";
    public static readonly Vector3 Murs = new Vector3(40f, 0f, 100f), Vides = new Vector3(40f, 0f, 130f), Toits = new Vector3(40f, 0f, 165f), Balcons = new Vector3(130f, 0f, 100f), Maison = new Vector3(150f, 0f, 100f);
    /// <summary>Devant le mur numéro i, à « recul » mètres, tourné vers lui.</summary>
    public static Vector3 Mur(int i, float recul) => Murs + new Vector3(i * 8f, 0f, -recul);
    /// <summary>Sur un toit, à « recul » mètres du bord ; il regarde vers le vide avec un yaw de 180.</summary>
    public static Vector3 Bord(float x, float h, float recul) => Vides + new Vector3(x, h, recul);

    public static T Le<T>(Banc b) where T : Component => b.Joueur.GetComponent<T>();

    /// <summary>Écart le plus grand entre chaque main posée et la vraie arête (hauteur y, profondeur z), en mètres. Seulement quand la main tient.</summary>
    public static string detail = "";
    public static float EcartDesMains(Banc b, float y, float z, out int posees)
    {
        float pire = 0f;
        posees = 0;
        var mains = Le<MainsIK>(b);
        for (int c = 0; c < 2; c++)
        {
            if (mains.Mains[c].Poids < 0.95f) continue;
            posees++;
            // La base des doigts est sur l'arête (4 cm d'épaisseur de main), et le bras arrive jusque-là
            float e = Mathf.Max(Le<PrisesAuBord>(b).Ecart(c), mains.Mains[c].Manque);
            if (e > pire) { pire = e; detail = $"main {c} : arête {Le<PrisesAuBord>(b).Ecart(c) * 100f:0.0}, bras {mains.Mains[c].Manque * 100f:0.0}, poids {mains.Mains[c].Poids:0.00}, corps {Le<PrisesAuBord>(b).Decalage.magnitude * 100f:0}, à {Le<GestionnaireEtats>(b).Corps?.Temps:0.00} s"; }
        }
        return pire;
    }

    /// <summary>Avance en marchant (touche Alt), quelle que soit l'allure choisie avant.</summary>
    public static async Awaitable Marcher(Banc b) { if (!Le<CommandesJoueur>(b).MarcheChoisie) await b.Taper(Key.LeftAlt); b.Appuyer(Key.W); }

    [Essai(G, 300)]
    public static async Awaitable Hauteurs(Banc b)
    {
        var g = Le<Grimper>(b);
        (int mur, float h, Geste geste, float duree, float z)[] liste = { (2, 0.9f, Geste.Enjamber, 0.6f, 0.4f), (3, 0.9f, Geste.Monter, 0.7f, 0f), (4, 1.4f, Geste.SeHisser, 1.1f, 0f), (5, 2.2f, Geste.AttraperBord, 1.8f, 0f) };
        // 0,3 m : un simple pas, sans geste
        await b.Placer(Mur(0, 1f));
        b.Appuyer(Key.W);
        bool geste = false;
        await b.Jusqua(() => { geste |= g.EnCours; return b.Pos.z > Murs.z + 0.6f; }, 4f);
        b.ToutRelacher();
        b.Vrai("0,3 m : il monte d'un simple pas, sans geste", !geste && Mathf.Abs(b.Pos.y - 0.3f) < 0.03f, $"hauteur {b.Pos.y:0.00} m");
        // 0,5 m, mince : enjamber
        await b.Placer(Mur(1, 0.8f));
        b.Appuyer(Key.W); await b.Image(3); await b.Taper(Key.Space);
        b.Egal("0,5 m, mince : il enjambe", g.EnCours ? g.Actuel : (Geste)(-1), Geste.Enjamber);
        b.Appuyer(Key.W);
        await b.Jusqua(() => !g.EnCours, 3f);
        b.Vrai("0,5 m : il arrive de l'autre côté, au sol", b.Pos.z > Murs.z + 0.3f && b.Pos.y < 0.05f, $"z {b.Pos.z - Murs.z:0.00} m, hauteur {b.Pos.y:0.00} m");
        b.ToutRelacher();
        foreach (var l in liste)
        {
            await b.Placer(Mur(l.mur, 0.7f));
            await b.Taper(Key.Space);
            bool bon = g.EnCours && g.Actuel == l.geste;
            float t0 = Time.time, pire = 0f;
            int tenu = 0;
            b.Vrai($"{l.h} m : {l.geste}", bon, g.EnCours ? g.Actuel.ToString() : "aucun geste");
            if (!bon) continue;
            await b.Jusqua(() => { pire = Mathf.Max(pire, EcartDesMains(b, l.h, Murs.z, out int n)); if (n > 0) tenu++; return !g.EnCours; }, 4f);
            b.Egal($"{l.h} m : durée du geste", Time.time - t0, l.duree, 0.15f);
            float attendu = l.geste == Geste.Enjamber ? 0f : l.h;
            b.Vrai($"{l.h} m : il finit au bon endroit", Mathf.Abs(b.Pos.y - attendu) < 0.04f && b.Pos.z > Murs.z + l.z, $"hauteur {b.Pos.y:0.00} m, z {b.Pos.z - Murs.z:0.00} m");
            b.Vrai($"{l.h} m : les mains sur le bord, à moins de 2 cm", tenu > 5 && pire < 0.02f, $"{pire * 100f:0.0} cm, {tenu} images, {detail}");
        }
        // La place derrière
        await b.Placer(Mur(8, 0.7f));
        await b.Taper(Key.Space);
        b.Vrai("plafond trop bas : aucun geste", !g.EnCours);
        await b.Placer(Mur(7, 0.7f));
        await b.Taper(Key.Space);
        b.Vrai("plafond bas : il se hisse", g.EnCours);
        await b.Jusqua(() => !g.EnCours, 3f);
        await b.Attendre(0.4f);
        b.Vrai("plafond bas : il finit accroupi", b.Moteur.EstAccroupi && Mathf.Abs(b.Pos.y - 1.4f) < 0.04f, $"hauteur {b.Pos.y:0.00} m");
    }

    /// <summary>Un mur provisoire, à l'écart, dont l'arête est en z = 0 ; il le regarde.</summary>
    private static GameObject MurProvisoire(float h, float x)
    {
        var m = GameObject.CreatePrimitive(PrimitiveType.Cube);
        m.transform.position = new Vector3(x, h * 0.5f, 101.5f);
        m.transform.localScale = new Vector3(4f, h, 3f);
        Physics.SyncTransforms();
        return m;
    }

    [Essai("GrimperMur", 304)]
    public static async Awaitable PiedContreLeMur(Banc b)
    {
        var g = Le<Grimper>(b);
        var prises = Le<PrisesAuBord>(b);
        foreach (var (h, elan) in new[] { (2.6f, false), (3.2f, false), (3.2f, true) })
        {
            string nom = $"{h} m" + (elan ? ", en courant" : "");
            var m = MurProvisoire(h, 20f);
            await b.Placer(new Vector3(20f, 0f, elan ? 92f : 99.3f));
            if (elan) { b.Appuyer(Key.W, Key.LeftShift); await b.Jusqua(() => b.Pos.z > 98.7f, 4f); }
            await b.Taper(Key.Space);
            b.ToutRelacher();
            b.Vrai(nom + " : il pose un pied contre le mur", g.EnCours && g.Actuel == Geste.AppuiMur, g.EnCours ? g.Actuel.ToString() : "aucun geste");
            float pied = 0f, mains = 0f, t0 = Time.time, saut = 0f;
            int pousse = 0, tenu = 0;
            Vector3 avant = b.Joueur.GetComponent<Squelette>().Bassin.position;
            while (g.EnCours && Time.time - t0 < 4f)
            {
                await b.FinImage();
                if (!g.EnCours) break;
                if (g.PousseeDuPied > 0.98f) { pousse++; pied = Mathf.Max(pied, prises.EcartDuPied(1)); }
                mains = Mathf.Max(mains, EcartDesMains(b, h, 100f, out int n)); if (n > 0) tenu++;
                Vector3 ici = b.Joueur.GetComponent<Squelette>().Bassin.position;
                saut = Mathf.Max(saut, (ici - avant).magnitude / Mathf.Max(Time.deltaTime, 0.001f)); avant = ici;
            }
            b.Vrai(nom + " : le pied ne glisse pas sur le mur", pousse > 3 && pied < 0.06f, $"{pied * 100f:0.0} cm, {pousse} images");
            b.Vrai(nom + " : les mains sur le bord", tenu > 5 && mains < 0.02f, $"{mains * 100f:0.0} cm, {tenu} images, {detail}");
            b.Vrai(nom + " : debout en haut", Mathf.Abs(b.Pos.y - h) < 0.04f && b.Pos.z > 100f, $"hauteur {b.Pos.y:0.00} m en {Time.time - t0:0.0} s, bassin au plus vite {saut:0.0} m/s");
            Object.Destroy(m);
            await b.Image(2);
        }
        var haut = MurProvisoire(3.6f, 20f);
        await b.Placer(new Vector3(20f, 0f, 99.3f));
        await b.Taper(Key.Space);
        b.Vrai("3,6 m : trop haut, aucun geste", !g.EnCours);
        await b.Jusqua(() => b.Moteur.AuSol && b.Etats.Corps == null, 3f);
        Object.Destroy(haut);
        var toit = MurProvisoire(2.9f, 20f);
        var auvent = GameObject.CreatePrimitive(PrimitiveType.Cube);
        (auvent.transform.position, auvent.transform.localScale) = (new Vector3(20f, 2.5f, 99f), new Vector3(4f, 0.1f, 1.9f));
        Physics.SyncTransforms();
        await b.Placer(new Vector3(20f, 0f, 99.3f));
        await b.Taper(Key.Space);
        b.Vrai("un auvent au-dessus de lui : il ne grimpe pas à travers", !g.EnCours);
        await b.Jusqua(() => b.Moteur.AuSol && b.Etats.Corps == null, 3f);
        Object.Destroy(toit); Object.Destroy(auvent);
        // Photos
        var mp = MurProvisoire(3.1f, 20f);
        await b.Placer(new Vector3(20f, 0f, 99.35f));
        await b.Taper(Key.Space);
        await b.Film("appui_mur", 24, 0.075f, 90f, 4.6f);
        Object.Destroy(mp);
    }

    [Essai(G, 301)]
    public static async Awaitable CasEnGrimpant(Banc b)
    {
        var g = Le<Grimper>(b);
        await b.Placer(Mur(4, 0.7f));
        await b.Taper(Key.Space);
        await b.Attendre(0.3f);
        b.Sante.RecevoirDegats(15f);
        await b.Image(2);
        b.Vrai("moins de 20 points en grimpant : il continue", g.EnCours);
        await b.Jusqua(() => !g.EnCours, 3f);
        b.Vrai("et il arrive en haut", Mathf.Abs(b.Pos.y - 1.4f) < 0.04f, b.Pos.y);
        await b.Placer(Mur(4, 0.7f));
        await b.Taper(Key.Space);
        await b.Attendre(0.3f);
        b.Sante.RecevoirDegats(25f);
        await b.Image(2);
        b.Vrai("20 points ou plus en grimpant : il lâche prise", !g.EnCours);
        await b.Attendre(1f);
        b.Vrai("et il retombe en bas", b.Pos.y < 0.05f, b.Pos.y);
        // Changer d'arme en grimpant
        await b.Armer();
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
        await b.Placer(Mur(4, 0.7f));
        await b.Taper(Key.Space);
        await b.Attendre(0.3f);
        b.Inventaire.Choisir(1);
        bool pendant = false;
        await b.Jusqua(() => { pendant |= g.EnCours && b.Inventaire.CaseEnMain == 1; return !g.EnCours; }, 3f);
        await b.Attendre(1.2f);
        b.Vrai("changer d'arme en grimpant : attend la fin du geste", !pendant && b.Inventaire.CaseEnMain == 1, $"pendant {pendant}, en main {b.Inventaire.CaseEnMain}, voulue {b.Inventaire.CaseVoulue}");
        // Percuté en grimpant
        await b.Placer(Mur(4, 0.7f));
        await b.Taper(Key.Space);
        await b.Attendre(0.3f);
        Le<PlayerRagdoll>(b).KnockDown(new Vector3(6f, 1f, 0f), 1f, 0.4f);
        await b.Image(2);
        b.Vrai("percuté en grimpant : il s'effondre", !g.EnCours && Le<PlayerRagdoll>(b).IsDown);
        await b.Placer(Vector3.zero);
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
    }

    [Essai(D, 310)]
    public static async Awaitable Vide(Banc b)
    {
        var d = Le<Descendre>(b);
        var s = Le<Suspension>(b);
        (float x, float h, Geste geste, float duree)[] liste = { (8f, 0.8f, Geste.DescendreMain, 0.7f), (16f, 1.4f, Geste.DescendreAssis, 1f), (36f, 3f, Geste.DescendreSuspendre, 1.8f) };
        // 0,3 m : simple pas
        await b.Placer(Bord(0f, 0.3f, 1f), 180f);
        await Marcher(b);
        bool geste = false;
        await b.Jusqua(() => { geste |= d.EnCours; return b.Pos.z < Vides.z - 0.5f; }, 5f);
        b.Vrai("0,3 m : simple pas", !geste && b.Pos.y < 0.05f, b.Pos.y);
        foreach (var l in liste)
        {
            await b.Placer(Bord(l.x, l.h, 1f), 180f);
            float vie = b.Sante.PointsDeVie;
            await Marcher(b);
            await b.Jusqua(() => d.EnCours, 4f);
            b.Egal($"{l.h} m en marchant : le bon geste", d.EnCours ? d.Actuel : (Geste)(-1), l.geste);
            float t0 = Time.time, pire = 0f;
            int tenu = 0;
            await b.Jusqua(() => { pire = Mathf.Max(pire, EcartDesMains(b, l.h, Vides.z, out int n)); if (n > 0) tenu++; return !d.EnCours && !s.EnCours; }, 4f);
            b.ToutRelacher();
            b.Egal($"{l.h} m : durée", Time.time - t0, l.duree, 0.2f);
            await b.Jusqua(() => b.Moteur.AuSol && b.Etats.Corps == null, 3f);
            b.Vrai($"{l.h} m : il arrive en bas sans dégât", b.Pos.y < 0.05f && b.Sante.PointsDeVie >= vie, $"hauteur {b.Pos.y:0.00} m, vie {b.Sante.PointsDeVie:0}");
            b.Vrai($"{l.h} m : la main sur le vrai bord, à moins de 2 cm", tenu > 5 && pire < 0.02f, $"{pire * 100f:0.0} cm, {tenu} images, {detail}");
        }
        // Au trot : il tombe
        await b.Placer(Bord(30f, 3f, 3f), 180f);
        b.Appuyer(Key.W);
        geste = false;
        await b.Jusqua(() => { geste |= d.EnCours || s.EnCours; return b.Pos.y < 1.5f; }, 4f);
        b.ToutRelacher();
        b.Vrai("au trot vers 3 m de vide : il tombe", !geste && b.Pos.y < 1.5f);
        await b.Attendre(1.5f);
        // Longer le bord sur 20 m
        await b.Placer(Bord(47f, 3f, 0.25f), 270f);
        await Marcher(b);
        geste = false;
        await b.Jusqua(() => { geste |= d.EnCours || s.EnCours; return b.Pos.x < Vides.x + 26f || b.Pos.y < 2.9f; }, 30f);
        b.ToutRelacher();
        b.Vrai("longer un bord sur 20 m : aucune descente", !geste && b.Pos.y > 2.95f && b.Pos.x < Vides.x + 27f, $"x {b.Pos.x - Vides.x:0.0}, hauteur {b.Pos.y:0.00}");
        // En visée : il s'arrête au bord
        await b.Armer();
        await b.Placer(Bord(36f, 3f, 1.2f), 180f);
        b.ClicDroit(true);
        b.Appuyer(Key.W);
        await b.Attendre(3f);
        b.Vrai("arme levée : il s'arrête au bord", b.Pos.y > 2.95f && d.RetenuAuBord, $"hauteur {b.Pos.y:0.00}, à {b.Pos.z - Vides.z:0.00} m du bord");
        b.ToutRelacher();
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
        // Pente et escalier
        await b.Placer(b.SurPente20(), 180f);
        await Marcher(b);
        geste = false;
        await b.Jusqua(() => { geste |= d.EnCours; return b.Pos.y < 0.05f; }, 8f);
        b.ToutRelacher();
        b.Vrai("une pente n'est pas un bord", !geste);
        await b.Placer(b.SurEscalier(8), 180f);
        await Marcher(b);
        await b.Jusqua(() => { geste |= d.EnCours; return b.Pos.y < 0.05f; }, 8f);
        b.ToutRelacher();
        b.Vrai("un escalier n'est pas un bord", !geste);
    }

    /// <summary>Suspendu au toit de 7 m.</summary>
    public static async Awaitable<bool> Suspendre(Banc b, float x = 62f, float h = 7f)
    {
        var s = Le<Suspension>(b);
        await b.Placer(Bord(x, h, 1f), 180f);
        await Marcher(b);
        await b.Jusqua(() => s.EnCours, 6f);
        b.ToutRelacher();
        await b.Attendre(0.5f);
        return s.EnCours;
    }

    [Essai(D, 311)]
    public static async Awaitable Suspendu(Banc b)
    {
        var s = Le<Suspension>(b);
        var g = Le<Grimper>(b);
        b.Vrai("7 m de vide : il reste suspendu", await Suspendre(b));
        await b.Attendre(2f);
        b.Vrai("et il attend", s.EnCours);
        b.Vrai("les deux mains à moins de 2 cm du bord", EcartDesMains(b, 7f, Vides.z, out int n) < 0.02f && n == 2, $"{EcartDesMains(b, 7f, Vides.z, out _) * 100f:0.0} cm, {n} mains, {detail}");
        b.Egal("les pieds pendent à 2,1 m du bord", 7f - b.Pos.y, 2.1f, 0.05f);
        // Le souffle baisse de 4 par seconde
        b.Moteur.Souffle.Remettre(80f);
        await b.Attendre(2f);
        b.Egal("souffle : 4 points par seconde", (80f - b.Moteur.Souffle.Valeur) / 2f, 4f, 0.4f);
        // De côté
        float x0 = b.Pos.x, pire = 0f;
        b.Appuyer(Key.D);
        await b.Attendre(2f);
        for (int i = 0; i < 40; i++) { for (int c = 0; c < 2; c++) if (!s.MainEnPas(c)) pire = Mathf.Max(pire, Le<MainsIK>(b).Mains[c].Manque); await b.Image(); }
        b.ToutRelacher();
        await b.Attendre(0.6f);
        b.Vrai("de côté : environ 0,5 m/s", Mathf.Abs(b.Pos.x - x0) > 0.8f && Mathf.Abs(b.Pos.x - x0) < 1.7f, $"{Mathf.Abs(b.Pos.x - x0):0.00} m");
        b.Vrai("de côté : la main qui tient reste sur le bord", pire < 0.02f, $"{pire * 100f:0.0} cm");
        b.Appuyer(Key.D);
        await b.Attendre(6f);
        b.ToutRelacher();
        b.Vrai("au bout du mur : il s'arrête sans tomber", s.EnCours && Mathf.Abs(b.Pos.x - (Vides.x + 62f)) < 2.5f, $"{b.Pos.x - Vides.x - 62f:0.00} m");
        // Remonter
        await b.Taper(Key.Space);
        await b.Jusqua(() => g.EnCours, 0.5f);
        await b.Jusqua(() => !g.EnCours, 3f);
        b.Vrai("il remonte sur le toit", Mathf.Abs(b.Pos.y - 7f) < 0.04f && b.Moteur.AuSol, b.Pos.y);
        // Touché
        await Suspendre(b);
        b.Sante.RecevoirDegats(10f);
        await b.Image(2);
        b.Vrai("10 points suspendu : il tient", s.EnCours);
        b.Sante.RecevoirDegats(22f);
        await b.Image(2);
        b.Vrai("20 points ou plus suspendu : il lâche", !s.EnCours);
        // À bout de souffle
        await Suspendre(b);
        b.Moteur.Souffle.Remettre(1f);
        await b.Jusqua(() => s.Glisse, 2f);
        b.Vrai("souffle à 0 : les doigts glissent", s.Glisse);
        float t = await b.Jusqua(() => !s.EnCours, 4f);
        b.Egal("il tombe après 1,5 s", t, 1.5f, 0.12f);
        // Lâcher d'un vide de 5 m : 2,9 m de chute, sans dégât
        await Suspendre(b, 54f, 5f);
        float vie = b.Sante.PointsDeVie;
        b.Vrai("5 m de vide : suspendu", s.EnCours);
        await b.Taper(Key.C);
        await b.Jusqua(() => b.Moteur.AuSol && b.Etats.Corps == null, 4f);
        b.Vrai("il se lâche de 5 m sans dégât", b.Pos.y < 0.05f && b.Sante.PointsDeVie >= vie, $"vie {b.Sante.PointsDeVie:0}");
    }

    [Essai(R, 320)]
    public static async Awaitable ToitsASauter(Banc b)
    {
        var s = Le<Suspension>(b);
        var g = Le<Grimper>(b);
        float[] rues = { 3f, 5f, 6f, 8f };
        for (int i = 0; i < rues.Length; i++)
        {
            float x = i * 10f, rue = rues[i], pire = 0f;
            await b.Placer(Toits + new Vector3(x, 5f, -13f));
            b.Appuyer(Key.W, Key.LeftShift);
            // Il saute au dernier moment
            await b.Jusqua(() => b.Pos.z > Toits.z - 0.35f - b.Moteur.VitesseSol / 60f, 6f);
            float v = b.Moteur.VitesseSol;
            await b.Taper(Key.Space);
            bool suspendu = false, hisse = false, prise = false;
            int tenu = 0;
            await b.Jusqua(() =>
            {
                suspendu |= s.EnCours; hisse |= g.EnCours; prise |= Le<RattrapageBord>(b).EnCours;
                if (s.EnCours) { pire = Mathf.Max(pire, EcartDesMains(b, 5f, Toits.z + rue, out int n)); tenu += n; }
                if (s.EnCours && !hisse) b.ToutRelacher();
                return (s.EnCours && tenu > 30) || b.Pos.y < 1f || (b.Moteur.AuSol && b.Pos.z > Toits.z + rue - 0.3f && b.Etats.Corps == null);
            }, 5f);
            string detail = $"v {v:0.0} m/s, z {b.Pos.z - Toits.z:0.00}, hauteur {b.Pos.y:0.00}, prise {prise}, hissé {hisse}, suspendu {suspendu}, bord vu à {Le<RattrapageBord>(b).DerniereHauteur:0.00} m";
            if (rue == 3f) b.Vrai("rue de 3 m : il passe d'un saut", b.Pos.y > 4.95f && !suspendu, detail);
            else if (rue == 5f) b.Vrai("rue de 5 m : il arrive sur le bord et se hisse", b.Pos.y > 4.95f && hisse, detail);
            else if (rue == 6f) { b.Vrai("rue de 6 m : il reste suspendu", s.EnCours, detail); b.Vrai("les deux mains à moins de 2 cm du vrai bord", pire < 0.02f && tenu > 10, $"{pire * 100f:0.0} cm"); }
            else b.Vrai("rue de 8 m : il tombe", b.Pos.y < 1.5f && !suspendu, detail);
            b.ToutRelacher();
        }
    }

    [Essai(R, 321)]
    public static async Awaitable CasDuRattrapage(Banc b)
    {
        var s = Le<Suspension>(b);
        var g = Le<Grimper>(b);
        var r = Le<RattrapageBord>(b);
        // Saut juste avant d'attraper : d'un seul élan
        async Awaitable Sauter(float rue, float x)
        {
            await b.Placer(Toits + new Vector3(x, 5f, -13f));
            b.Appuyer(Key.W, Key.LeftShift);
            await b.Jusqua(() => b.Pos.z > Toits.z - 0.35f - b.Moteur.VitesseSol / 60f, 6f);
            await b.Taper(Key.Space);
        }
        await Sauter(6f, 20f);
        await b.Jusqua(() => r.SePrepare || r.EnCours, 3f);
        await b.Taper(Key.Space);
        bool pendu = false;
        await b.Jusqua(() => { pendu |= s.EnCours; return g.EnCours; }, 1.5f);
        b.Vrai("saut juste avant le bord : il remonte d'un seul élan", g.EnCours && !pendu);
        await b.Jusqua(() => !g.EnCours, 3f);
        b.Vrai("et il est sur le toit", b.Pos.y > 4.95f, b.Pos.y);
        b.ToutRelacher();
        // Il tire en arrière : il ne s'accroche pas
        await Sauter(6f, 20f);
        b.ToutRelacher();
        b.Appuyer(Key.S);
        pendu = false;
        await b.Jusqua(() => { pendu |= s.EnCours || r.EnCours || g.EnCours; return b.Pos.y < 1f; }, 3f);
        b.Vrai("il tire dans l'autre sens : il ne s'accroche pas", !pendu);
        b.ToutRelacher();
        // Trop peu de souffle
        await Sauter(6f, 20f);
        b.Moteur.Souffle.Remettre(3f);
        pendu = false;
        await b.Jusqua(() => { pendu |= s.EnCours || r.EnCours || g.EnCours; return b.Pos.y < 1f; }, 3f);
        b.Vrai("souffle sous 10 : il ne s'accroche pas", !pendu);
        b.ToutRelacher();
        // L'arme à la main
        await b.Armer();
        await Sauter(6f, 20f);
        await b.Jusqua(() => s.EnCours || b.Pos.y < 1f, 3f);
        b.ToutRelacher();
        b.Vrai("l'arme à la main : il s'accroche", s.EnCours);
        await b.Attendre(1f);
        b.Vrai("et l'arme est rangée", b.Inventaire.CaseEnMain == 0);
        // De plus de 9 m/s : les doigts glissent
        await b.Placer(Vides + new Vector3(62f, 0f, -0.36f), 0f);
        int glissades = r.Glissades;
        b.Moteur.Corps.enabled = false;
        b.Joueur.transform.position = Vides + new Vector3(62f, 12f, -0.36f);
        b.Moteur.Corps.enabled = true;
        b.Moteur.QuitterLeSol();
        float avant = 0f, apres = 0f;
        await b.Jusqua(() => { if (r.Glissades == glissades) avant = -b.Moteur.VitesseVerticale; else if (apres == 0f) apres = -b.Moteur.VitesseVerticale; return apres > 0f || b.Pos.y < 1f; }, 4f);
        b.Vrai("plus de 9 m/s : les doigts glissent", r.Glissades == glissades + 1 && avant > 9f, $"{avant:0.0} m/s");
        b.Vrai("sa vitesse est divisée par 2", Mathf.Abs(apres / Mathf.Max(avant, 0.1f) - 0.5f) < 0.06f, $"{avant:0.0} puis {apres:0.0} m/s");
        await b.Attendre(2f);
    }

    [Essai(R, 322)]
    public static async Awaitable BalconEnBalcon(Banc b)
    {
        var s = Le<Suspension>(b);
        await b.Placer(Balcons + new Vector3(0f, 9f, 0.7f), 180f);
        float vie = b.Sante.PointsDeVie;
        await Marcher(b);
        await b.Jusqua(() => s.EnCours, 5f);
        b.ToutRelacher();
        b.Vrai("suspendu au balcon du troisième", s.EnCours && Mathf.Abs(s.Bord.point.y - 9f) < 0.05f);
        for (int etage = 2; etage >= 1; etage--)
        {
            await b.Attendre(0.4f);
            await b.Taper(Key.C);
            await b.Jusqua(() => s.EnCours || b.Moteur.AuSol, 3f);
            b.Vrai($"il rattrape le balcon {etage}", s.EnCours && Mathf.Abs(s.Bord.point.y - etage * 3f) < 0.05f, $"hauteur {b.Pos.y:0.00}");
        }
        await b.Attendre(0.4f);
        await b.Taper(Key.C);
        await b.Jusqua(() => b.Moteur.AuSol && b.Etats.Corps == null, 3f);
        b.Vrai("trois étages sans dégât", b.Pos.y < 0.05f && b.Sante.PointsDeVie >= vie, $"vie {b.Sante.PointsDeVie:0}");
    }

    [Essai(G, 305)]
    public static async Awaitable AlEchelle(Banc b)
    {
        var e = Le<MonterEchelle>(b);
        var g = Le<Grimper>(b);
        var q = Le<Squelette>(b);
        await b.Placer(Maison + new Vector3(0f, 0f, -0.9f));
        await b.Taper(Key.Space);
        b.Vrai("saut devant l'échelle : il la prend", e.EnCours);
        await b.Attendre(0.4f);
        b.Appuyer(Key.W);
        await b.Attendre(0.6f);
        float y0 = b.Pos.y, t0 = Time.time, pireMain = 0f, pirePied = 0f;
        int images = 0;
        while (Time.time - t0 < 1.5f && e.EnCours)
        {
            await b.FinImage();
            for (int c = 0; c < 2; c++)
            {
                if (!e.Change[c]) pireMain = Mathf.Max(pireMain, Le<MainsIK>(b).Mains[c].Manque);
                if (!e.Change[2 + c]) { Vector3 semelle = Vector3.Lerp(q.Jambes[c].bas.position, q.Jambes[c].pointe.position, 0.75f); pirePied = Mathf.Max(pirePied, Mathf.Abs(semelle.y - 0.06f - e.Prises[2 + c].y)); }
            }
            images++;
        }
        b.Egal("il monte à 1 m/s", (b.Pos.y - y0) / Mathf.Max(0.1f, Time.time - t0), 1f, 0.08f);
        b.Vrai("les mains sur les vrais barreaux", pireMain < 0.02f, $"{pireMain * 100f:0.0} cm, {images} images");
        b.Vrai("les pieds sur les vrais barreaux", pirePied < 0.03f, $"{pirePied * 100f:0.0} cm");
        await b.Jusqua(() => !e.EnCours && !g.EnCours, 6f);
        b.ToutRelacher();
        await b.Attendre(0.3f);
        b.Vrai("en haut, il passe sur le toit", Mathf.Abs(b.Pos.y - 5f) < 0.04f && b.Moteur.AuSol, b.Pos.y);
        // Redescendre depuis le toit
        await b.Placer(Maison + new Vector3(0f, 5f, 1f), 180f);
        await Marcher(b);
        await b.Jusqua(() => e.EnCours, 6f);
        b.ToutRelacher();
        b.Vrai("en marchant vers l'échelle depuis le toit, il la prend", e.EnCours, b.Pos.y);
        await b.Attendre(0.4f);
        b.Appuyer(Key.S);
        await b.Attendre(0.8f);
        b.Appuyer(Key.LeftShift);
        await b.Attendre(0.3f);
        b.Vrai("arrière + sprint : il se laisse glisser", e.SeLaisseGlisser);
        await b.Jusqua(() => !e.EnCours, 6f);
        b.ToutRelacher();
        await b.Attendre(0.5f);
        b.Vrai("en bas, il pose le pied au sol", b.Pos.y < 0.05f && b.Moteur.AuSol && b.Sante.PointsDeVie >= 100f, b.Pos.y);
    }

    // ------------------------------------------------------------------
    // Photos
    // ------------------------------------------------------------------

    [Essai("PhotosGrimper", 990)]
    public static async Awaitable PhotosMurs(Banc b)
    {
        (int mur, string nom, float pas, float duree)[] liste = { (2, "enjamber", 0.045f, 0.6f), (3, "monter", 0.055f, 0.7f), (4, "se_hisser", 0.08f, 1.1f), (5, "attraper", 0.13f, 1.8f) };
        foreach (var l in liste)
        {
            await b.Placer(Mur(l.mur, 0.7f));
            await b.Taper(Key.Space);
            await b.Film(l.nom, 16, l.pas, 90f, 4.6f);
            await b.Attendre(0.5f);
        }
    }

    [Essai("PhotosGrimper", 991)]
    public static async Awaitable PhotosVides(Banc b)
    {
        (float x, float h, string nom, float pas)[] liste = { (8f, 0.8f, "descendre_main", 0.055f), (16f, 1.4f, "descendre_assis", 0.075f), (62f, 7f, "descendre_suspendre", 0.13f) };
        foreach (var l in liste)
        {
            await b.Placer(Bord(l.x, l.h, 1f), 180f);
            await Marcher(b);
            await b.Jusqua(() => Le<Descendre>(b).EnCours, 4f);
            b.ToutRelacher();
            await b.Film(l.nom, 16, l.pas, 90f, 4.6f);
        }
        b.Appuyer(Key.D);
        await b.Film("suspendu_cote", 16, 0.1f, 20f, 4.6f);
        b.ToutRelacher();
        await b.Attendre(0.4f);
        await b.Taper(Key.Space);
        await b.Film("suspendu_remonter", 16, 0.06f, 90f, 4.6f);
    }

    [Essai("PhotosGrimper", 992)]
    public static async Awaitable PhotosToits(Banc b)
    {
        for (int i = 1; i <= 2; i++)
        {
            await b.Placer(Toits + new Vector3(i * 10f, 5f, -13f));
            b.Appuyer(Key.W, Key.LeftShift);
            await b.Jusqua(() => b.Pos.z > Toits.z - 0.35f - b.Moteur.VitesseSol / 60f, 6f);
            await b.Taper(Key.Space);
            await b.Jusqua(() => Le<RattrapageBord>(b).SePrepare, 2f);
            await b.Film(i == 1 ? "rattraper_5m" : "rattraper_6m", 16, 0.06f, 90f, 5f);
            b.ToutRelacher();
        }
    }

    [Essai("PhotosGrimper", 993)]
    public static async Awaitable PhotosEchelle(Banc b)
    {
        await b.Placer(Maison + new Vector3(0f, 0f, -0.9f));
        await b.Taper(Key.Space);
        await b.Attendre(0.4f);
        b.Appuyer(Key.W);
        await b.Attendre(0.4f);
        await b.Film("echelle_cote", 16, 0.08f, 90f, 4f);
        await b.Jusqua(() => !Le<MonterEchelle>(b).EnCours, 5f);
        await b.Film("echelle_haut", 16, 0.08f, 90f, 4f);
        b.ToutRelacher();
        await b.Placer(Maison + new Vector3(0f, 5f, 1f), 180f);
        await Marcher(b);
        await b.Jusqua(() => Le<Descendre>(b).EnCours, 5f);
        b.ToutRelacher();
        await b.Film("echelle_depuis_toit", 16, 0.14f, 120f, 4.6f);
    }
}
