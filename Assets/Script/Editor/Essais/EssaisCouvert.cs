using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>À couvert (docs/DEPLACEMENT.md, partie 8).</summary>
public static class EssaisCouvert
{
    private const string G = "Couvert";
    public static readonly Vector3 Zone = new Vector3(20f, 0f, -60f);
    public const float Haut = 0f, Bas1 = 9f, Bas13 = 18f, Muret = 27f, Poteau = 34f, Bas085 = 41f, Descend = 49f, Bloc = 62f, Premier = 74f, Deuxieme = 76.5f, Bas15 = 86f;
    private static T Le<T>(Banc b) where T : Component => b.Joueur.GetComponent<T>();
    /// <summary>Devant le mur en x, à « recul » mètres de sa face, décalé de « cote » mètres.</summary>
    public static Vector3 Devant(float x, float recul, float cote = 0f) => Zone + new Vector3(x + cote, 0f, -recul);

    /// <summary>Se met à couvert par la touche et attend d'être collé.</summary>
    public static async Awaitable<ACouvert> Cacher(Banc b, float x, float recul = 0.7f, float cote = 0f)
    {
        await b.Placer(Devant(x, recul, cote));
        await b.Taper(Key.Q);
        var c = Le<ACouvert>(b);
        await b.Jusqua(() => c.Actuelle == ACouvert.Phase.Colle, 1.5f);
        return c;
    }

    // Tire partout sur le corps depuis l'autre côté du mur : ce qui est touché dépasse vraiment
    public static HashSet<Transform> Exposes(Banc b, out int touches, out int essais, float largeur = 25f, Vector3? depuis = null)
    {
        var os = new HashSet<Transform>();
        touches = essais = 0;
        Vector3 corps = b.Pos;
        for (int angle = -1; angle <= 1; angle++)
            for (float h = 0.05f; h < 2f; h += 0.05f)
                for (float l = -0.6f; l <= 0.6f; l += 0.05f)
                {
                    Vector3 tireur = depuis ?? new Vector3(corps.x, 1.4f, Zone.z) + Quaternion.Euler(0f, angle * largeur, 0f) * Vector3.forward * 12f;
                    Vector3 but = corps + new Vector3(l, h, 0f);
                    essais++;
                    if (!ArmeAFeu.Tracer(tireur, (but - tireur).normalized, 40f, ~0, null, out _, out _, out var t) || t.corps == null) continue;
                    touches++;
                    os.Add(t.os);
                }
        return os;
    }

    private static string Noms(HashSet<Transform> os) => string.Join(", ", System.Linq.Enumerable.Select(os, o => o.name));

    [Essai(G, 340)]
    public static async Awaitable Choisir(Banc b)
    {
        var c = Le<ACouvert>(b);
        (string nom, float x, float recul, float yaw, bool prend, bool haut)[] liste =
        {
            ("mur de 2,2 m : debout", Haut, 0.8f, 0f, true, true), ("mur de 1 m : accroupi", Bas1, 0.8f, 0f, true, false), ("mur de 1,5 m : accroupi", Bas15, 0.8f, 0f, true, false),
            ("muret de 0,7 m : aucun couvert", Muret, 0.8f, 0f, false, false), ("large de 0,5 m : aucun couvert", Poteau, 0.8f, 0f, false, false),
            ("à 1,1 m : il s'y colle", Haut, 1.1f, 0f, true, true), ("à 1,8 m : trop loin", Haut, 1.8f, 0f, false, false),
            ("à 35° : il s'y colle", Haut, 0.7f, 35f, true, true), ("dos au mur : rien", Haut, 0.8f, 180f, false, false),
        };
        foreach (var l in liste)
        {
            await b.Placer(Devant(l.x, l.recul), l.yaw);
            await b.Taper(Key.Q);
            await b.Attendre(0.6f);
            b.Vrai(l.nom, c.EnCours == l.prend && (!l.prend || (c.Actuelle == ACouvert.Phase.Colle && c.Haut == l.haut && b.Moteur.EstAccroupi == !l.haut)), $"{c.Actuelle}, mur {c.Mur.hauteur:0.00} m, accroupi {b.Moteur.EstAccroupi}");
            if (l.prend) b.Vrai(l.nom + ", hauteur mesurée", Mathf.Abs(c.Mur.hauteur - (l.x == Haut ? 2.2f : l.x == Bas1 ? 1f : 1.5f)) < 0.02f, c.Mur.hauteur);
            c.Quitter();
            await b.Image(2);
        }
        // Jamais tout seul
        await b.Placer(Devant(Haut, 1f));
        b.Appuyer(Key.W);
        bool seul = false;
        await b.Jusqua(() => { seul |= c.EnCours; return false; }, 1.5f);
        b.ToutRelacher();
        await b.Placer(Devant(Bas1, 3f));
        b.Appuyer(Key.W, Key.LeftShift);
        await b.Jusqua(() => { seul |= c.EnCours; return false; }, 1.2f);
        b.ToutRelacher();
        b.Vrai("sans la touche, il ne se met jamais à couvert", !seul);
        await b.Attendre(1f);
        // La manette
        await b.Placer(Devant(Haut, 0.8f));
        await b.TaperBouton(UnityEngine.InputSystem.LowLevel.GamepadButton.RightShoulder);
        await b.Attendre(0.5f);
        b.Vrai("manette : le bouton RB le met à couvert", c.EnCours);
        c.Quitter();
    }

    [Essai(G, 341)]
    public static async Awaitable Entrer(Banc b)
    {
        var c = Le<ACouvert>(b);
        var p = Le<PoseCouvert>(b);
        foreach (var (nom, x) in new[] { ("haut", Haut), ("bas", Bas1) })
        {
            await b.Placer(Devant(x, 0.9f));
            b.Appuyer(Key.Q);
            float t0 = Time.time, tMain = -1f, tDos = -1f;
            await b.Image(1);
            await b.Jusqua(() =>
            {
                if (tMain < 0f && b.Joueur.GetComponent<MainsIK>().Mains[Mathf.Max(0, p.MainAuMur)].Poids > 0.6f && p.MainAuMur >= 0) tMain = Time.time - t0;
                if (c.Actuelle == ACouvert.Phase.Colle) { tDos = Time.time - t0; return true; }
                return false;
            }, 2f);
            b.Relacher(Key.Q);
            b.Egal($"mur {nom} : collé en 0,35 s", tDos, 0.35f, 0.09f);
            b.Vrai($"mur {nom} : une main touche le mur la première", tMain >= 0f && tMain < tDos, $"main à {tMain:0.00} s, dos à {tDos:0.00} s");
            await b.Attendre(0.9f);
            await b.FinImage();
            b.Vrai($"mur {nom} : le corps à 3 cm du mur", p.DistanceDuDos > 0.005f && p.DistanceDuDos < 0.06f, $"{p.DistanceDuDos * 100f:0.0} cm");
            b.Vrai($"mur {nom} : une main à plat sur le mur", p.MainAuMur >= 0 && Le<MainsIK>(b).Mains[p.MainAuMur].Poids > 0.95f && Le<MainsIK>(b).Mains[p.MainAuMur].Manque < 0.03f, $"main {p.MainAuMur}, manque {(p.MainAuMur >= 0 ? Le<MainsIK>(b).Mains[p.MainAuMur].Manque * 100f : 0f):0.0} cm");
            float glisse = 0f;
            var s = Le<Squelette>(b);
            Vector3 g0 = s.Jambes[0].bas.position, d0 = s.Jambes[1].bas.position, r0 = b.Pos;
            await b.Attendre(1f);
            await b.FinImage();
            glisse = Mathf.Max(Vector3.Distance(g0, s.Jambes[0].bas.position), Vector3.Distance(d0, s.Jambes[1].bas.position));
            b.Vrai($"mur {nom} : immobile, ni les pieds ni le corps ne glissent", glisse < 0.02f && Vector3.Distance(r0, b.Pos) < 0.02f, $"pieds {glisse * 100f:0.0} cm, corps {Vector3.Distance(r0, b.Pos) * 100f:0.0} cm");
            await b.Taper(Key.Q);
            await b.Image(2);
            b.Vrai($"mur {nom} : la même touche le fait sortir", !c.EnCours);
        }
        // En sprint
        await b.Placer(Devant(Haut, 9f));
        b.Appuyer(Key.W, Key.LeftShift);
        await b.Jusqua(() => Zone.z - b.Pos.z < 2.9f, 4f);
        float v = b.Moteur.VitesseSol, debut = Time.time;
        await b.Taper(Key.Q);
        b.Relacher(Key.W);
        await b.Jusqua(() => c.Actuelle == ACouvert.Phase.Colle, 2f);
        b.Egal("en sprint, à moins de 3 m : collé en 0,5 s", Time.time - debut, 0.5f, 0.12f);
        b.Vrai("en sprint : il courait vraiment", v > 5.5f && c.EnCours, v);
        await b.Attendre(0.4f);
        b.Vrai("sprint gardé enfoncé en arrivant : il reste à couvert", c.EnCours);
        b.ToutRelacher();
        c.Quitter();
    }

    [Essai(G, 342)]
    public static async Awaitable Longer(Banc b)
    {
        var c = await Cacher(b, Haut);
        // La caméra regarde le mur : D = vers la droite de l'écran (+x)
        b.Appuyer(Key.D);
        await b.Attendre(0.5f);
        float x = b.Pos.x, t = Time.time;
        await b.Attendre(0.5f);
        b.Egal("debout : 1,1 m/s", (b.Pos.x - x) / (Time.time - t), 1.1f, 0.12f);
        await b.Jusqua(() => Mathf.Abs(c.VitesseLeLong) < 0.03f, 3f);
        b.Relacher(Key.D);
        float reste = Zone.x + 2f - b.Pos.x;
        b.Vrai("il s'arrête à 20 cm du coin (épaule)", Mathf.Abs(reste - 0.42f) < 0.05f, $"milieu du corps à {reste:0.00} m");
        c.Quitter();
        c = await Cacher(b, Bas1);
        b.Appuyer(Key.A);
        await b.Attendre(0.5f);
        x = b.Pos.x; t = Time.time;
        await b.Attendre(0.4f);
        b.Egal("accroupi : 0,9 m/s", (x - b.Pos.x) / (Time.time - t), 0.9f, 0.12f);
        b.ToutRelacher();
        c.Quitter();
        // Le mur devient plus bas : il s'accroupit avant de dépasser, puis se redresse au retour
        c = await Cacher(b, Descend);
        b.Appuyer(Key.D);
        int vu = 0;
        await b.Jusqua(() => b.Pos.x > Zone.x + Descend + 1f, 3f);
        for (int i = 0; i < 80 && b.Pos.x < Zone.x + Descend + 2.8f; i++)
        {
            await b.FinImage();
            if (i % 4 == 0) { Exposes(b, out int n, out _, 0f); vu += n; }
        }
        b.Vrai("le mur devient plus bas : il s'accroupit en continuant", b.Moteur.EstAccroupi && !c.Haut && b.Pos.x > Zone.x + Descend + 2f, $"x {b.Pos.x - Zone.x - Descend:0.00}");
        b.Vrai("et rien ne dépasse pendant le passage", vu == 0, vu);
        b.Relacher(Key.D);
        b.Appuyer(Key.A);
        await b.Jusqua(() => b.Pos.x < Zone.x + Descend + 0.4f, 4f);
        await b.Attendre(0.4f);
        b.ToutRelacher();
        b.Vrai("il redevient haut : il se redresse", !b.Moteur.EstAccroupi && c.EnCours && c.Haut);
        c.Quitter();
        // Déjà accroupi : il le reste derrière un mur haut
        await b.Placer(Devant(Haut, 0.7f));
        await b.Taper(Key.C);
        await b.Attendre(0.4f);
        await b.Taper(Key.Q);
        await b.Attendre(0.8f);
        b.Vrai("déjà accroupi : il reste accroupi derrière un mur haut", c.EnCours && c.Haut && b.Moteur.EstAccroupi);
        c.Quitter();
        await b.Taper(Key.C);
    }

    [Essai(G, 343)]
    public static async Awaitable Coins(Banc b)
    {
        // Fait le tour complet d'un bloc de 2,6 m en poussant toujours vers le coin
        var c = await Cacher(b, Bloc);
        int coins = 0;
        float pire = float.NegativeInfinity, attente = 0f;
        Vector3 n = c.Mur.normale;
        for (int i = 0; i < 4; i++)
        {
            float t0 = Time.time, arrive = -1f;
            await b.Jusqua(() =>
            {
                c.Longer(1f);
                if (arrive < 0f && c.Actuelle == ACouvert.Phase.Colle && Mathf.Abs(c.VitesseLeLong) < 0.05f && Time.time - t0 > 0.3f) arrive = Time.time;
                if (c.Actuelle == ACouvert.Phase.Coin && arrive > 0f) { attente = Mathf.Max(attente, Time.time - arrive); arrive = -2f; }
                Vector3 p = b.Pos - (Zone + new Vector3(Bloc, 0f, 1.3f));
                pire = Mathf.Max(pire, 1.3f - Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)));
                return c.Actuelle == ACouvert.Phase.Colle && Vector3.Angle(c.Mur.normale, n) > 80f;
            }, 8f);
            if (Vector3.Angle(c.Mur.normale, n) > 80f) coins++;
            n = c.Mur.normale;
            await b.Attendre(0.1f);
        }
        b.Vrai("pousser au coin le fait passer sur l'autre face : tour complet du bloc", coins == 4 && c.EnCours, $"{coins} coins");
        b.Vrai("il pousse environ 0,3 s avant de tourner", attente > 0.2f && attente < 0.45f, attente);
        b.Vrai("son corps ne traverse jamais le mur", pire < -0.1f, $"au plus près {-pire:0.00} m");
        c.Longer(0f);
        c.Quitter();
        await b.Attendre(0.5f);
    }

    [Essai(G, 344)]
    public static async Awaitable Exposer(Banc b)
    {
        var s = Le<Squelette>(b);
        // Caché : aucun tir de face ne le touche
        foreach (var (nom, x) in new[] { ("2,2 m", Haut), ("1 m", Bas1), ("1,3 m", Bas13), ("0,85 m", Bas085), ("1,5 m", Bas15) })
        {
            var k = await Cacher(b, x);
            await b.Attendre(0.6f);
            await b.FinImage();
            var os = Exposes(b, out int n, out int essais);
            b.Vrai($"caché derrière le mur de {nom} : aucun tir de face ne le touche", k.EnCours && n == 0, $"{n} touches sur {essais} tirs {Noms(os)}");
            k.Quitter();
            await b.Image(3);
        }
        await b.Armer();
        // Penché au coin, des deux côtés, puis au-dessus
        // « Droit » : à droite de l'écran, donc à la gauche de celui qui a le dos au mur
        (string nom, float x, float cote, ACouvert.Sortie sortie)[] liste = { ("coin droit", Haut, 1.55f, ACouvert.Sortie.Gauche), ("coin gauche", Haut, -1.55f, ACouvert.Sortie.Droite), ("mur de 1 m", Bas1, 0f, ACouvert.Sortie.Dessus), ("mur de 1,3 m", Bas13, 0f, ACouvert.Sortie.Dessus) };
        foreach (var l in liste)
        {
            var c = await Cacher(b, l.x, 0.7f, l.cote);
            await b.Attendre(0.5f);
            await b.FinImage();
            Exposes(b, out int cache, out _, l.x == Haut ? 10f : 25f); // près d'un coin, un tireur placé très de côté le voit forcément
            b.Vrai($"{l.nom}, arme en main, sans rien faire : rien ne dépasse", cache == 0, cache);
            b.ClicDroit(true);
            float t0 = Time.time, dehors = -1f;
            await b.Jusqua(() => { if (dehors < 0f && c.Avancee >= 0.999f) dehors = Time.time - t0; return dehors >= 0f; }, 1.5f);
            if (dehors < 0f) b.Note($"SUIVI autour {string.Join(" / ", Physics.OverlapSphere(b.Pos + Vector3.up, 1.6f).Where(x => !x.transform.IsChildOf(b.Joueur.transform)).Select(x => x.transform.root.name + ">" + x.name).Distinct().Take(12))} pos {b.Pos} yaw {b.Yaw:0} vue {b.Vue.Yaw:0} posture {Le<PostureTir>(b).Actuelle} corps {b.Etats.Corps?.Nom} haut libre {b.Etats.HautLibre} cases {b.Inventaire.CaseVoulue}/{b.Inventaire.CaseEnMain} arme occupée {b.Arme.Occupee} balles {b.Arme.Etat.balles} couvert {c.EnCours} vers {c.Vers} avancée {c.Avancee:0.00}");
            b.Egal($"{l.nom} : il sort en 0,25 s", dehors, 0.25f, 0.08f);
            b.Vrai($"{l.nom} : par le bon côté", c.Vers == l.sortie, c.Vers.ToString());
            await b.Attendre(0.35f);
            await b.FinImage();
            var os = Exposes(b, out int n, out _, 0f);
            var jambes = new HashSet<Transform> { s.Jambes[0].haut, s.Jambes[0].milieu, s.Jambes[0].bas, s.Jambes[1].haut, s.Jambes[1].milieu, s.Jambes[1].bas };
            b.Vrai($"{l.nom}, penché : la tête et un bras dépassent", os.Contains(s.Tete) && (os.Contains(s.Bras[0].haut) || os.Contains(s.Bras[1].haut) || os.Contains(s.Bras[0].milieu) || os.Contains(s.Bras[1].milieu)), Noms(os));
            b.Vrai($"{l.nom}, penché : les jambes restent cachées", !os.Overlaps(jambes), $"{n} touches : {Noms(os)}");
            // Le canon ne tire jamais dans son propre couvert
            b.Arme.tirageEnrayage = () => 1f;
            int tires = 0, dansLeMur = 0;
            bool croix = false;
            foreach (float ecart in new[] { 0f, 12f, -12f })
            {
                b.Vue.Orienter(ecart, 0f);
                await b.Attendre(0.35f);
                int avant = b.Arme.Etat.balles;
                // Viser en travers de son propre mur : il n'y a pas la place. Le jeu doit le dire, avec la petite croix.
                bool versSonMur = l.x == Haut && ecart != 0f && ecart > 0f == (l.sortie == ACouvert.Sortie.Droite);
                if (versSonMur) croix = c.CanonBloque.HasValue;
                b.ClicGauche(true); await b.Image(3); b.ClicGauche(false); await b.Image(4);
                if (b.Arme.Etat.balles == avant) continue;
                tires++;
                if (versSonMur) { b.Vrai($"{l.nom} : en travers de son mur, une croix montre l'endroit touché, à 10 cm de décalage au plus", croix == b.Arme.DernierTir.distance < 2f && c.EnPlus <= 0.101f, $"croix {croix}, balle à {b.Arme.DernierTir.distance:0.00} m, décalage {c.EnPlus:0.00}"); continue; }
                if (b.Arme.DernierTir.distance < 2f) dansLeMur++;
            }
            b.Vue.Orienter(0f, 0f);
            b.Vrai($"{l.nom} : les tirs passent le bord sans toucher le mur", tires == 3 && dansLeMur == 0 && c.Crispation <= 0f, $"{tires} tirs, {dansLeMur} dans le mur");
            await b.Attendre(0.4f);
            b.ClicDroit(false);
            t0 = Time.time;
            await b.Jusqua(() => c.Avancee <= 0f, 1.5f);
            b.Egal($"{l.nom} : il se cache en 0,20 s", Time.time - t0, 0.2f, 0.07f);
            await b.Attendre(0.4f);
            await b.FinImage();
            Exposes(b, out n, out _, l.x == Haut ? 10f : 25f);
            b.Vrai($"{l.nom}, relâché : plus rien ne dépasse", n == 0, n);
            b.ToutRelacher();
            c.Quitter();
            await b.Attendre(0.3f);
        }
        // De côté, le couvert ne protège pas
        var cc = await Cacher(b, Haut);
        await b.FinImage();
        Exposes(b, out int parLeCote, out _, 0f, b.Pos + new Vector3(8f, 1.3f, -1f));
        b.Vrai("un tir de côté le touche normalement", parLeCote > 50, parLeCote);
        float vie = b.Sante.PointsDeVie;
        cc.Quitter();
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
    }

    [Essai(G, 345)]
    public static async Awaitable Aveugle(Banc b)
    {
        var s = Le<Squelette>(b);
        await b.Armer();
        b.Arme.tirageEnrayage = () => 1f;
        foreach (var (nom, x, cote) in new[] { ("mur de 1 m", Bas1, 0f), ("mur de 1,5 m", Bas15, 0f), ("coin droit", Haut, 1.55f), ("coin gauche", Haut, -1.55f) })
        {
            var c = await Cacher(b, x, 0.7f, cote);
            await b.Attendre(0.5f);
            int balles = b.Arme.Etat.balles;
            b.ClicGauche(true); await b.Image(2); b.ClicGauche(false);
            float bloom = 0f, avancee = 0f;
            await b.Jusqua(() => { bloom = b.Arme.GetComponent<BloomEtRecul>().BloomActuel; avancee = Mathf.Max(avancee, c.Avancee); return b.Arme.Etat.balles < balles; }, 1.5f);
            b.Vrai($"{nom} : le coup part, sans se montrer", b.Arme.Etat.balles == balles - 1 && avancee == 0f && c.Aveugle > 0.9f, $"{balles - b.Arme.Etat.balles} balle, aveugle {c.Aveugle:0.00}");
            b.Egal($"{nom} : bloom de 5,93°", b.Arme.DernierTir.bloom, 5.93f, 0.05f);
            b.Vrai($"{nom} : la balle ne touche pas son mur", b.Arme.DernierTir.distance > 2f, b.Arme.DernierTir.distance);
            await b.Image(2);
            await b.FinImage();
            var os = Exposes(b, out _, out _, 0f);
            var permis = new HashSet<Transform> { s.Bras[1].bas, s.Bras[1].milieu };
            // La pointe du coude appartient aussi à l'os du haut : il compte seulement si le milieu du bras est visible
            Vector3 milieu = Vector3.Lerp(s.Bras[1].haut.position, s.Bras[1].milieu.position, 0.5f), tireur = new Vector3(b.Pos.x, 1.4f, Zone.z) + Vector3.forward * 12f;
            if (!ArmeAFeu.Tracer(tireur, (milieu - tireur).normalized, 40f, ~0, null, out _, out _, out var vu) || vu.corps == null) permis.Add(s.Bras[1].haut);
            b.Vrai($"{nom} : seulement la main et l'avant-bras dépassent", os.IsSubsetOf(permis), Noms(os));
            await b.Attendre(1.6f);
            await b.FinImage();
            Exposes(b, out int n, out _);
            b.Vrai($"{nom} : puis l'arme revient derrière le mur", c.Aveugle <= 0f && n == 0, $"aveugle {c.Aveugle:0.00}, {n} touches");
            c.Quitter();
            await b.Attendre(0.3f);
        }
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
    }

    [Essai(G, 346)]
    public static async Awaitable Recharger(Banc b)
    {
        await b.Armer();
        // Une recharge commencée continue en se mettant à couvert
        await b.Placer(Devant(Bas1, 0.8f));
        b.Arme.Etat.balles = 3;
        await b.Taper(Key.R);
        await b.Attendre(0.3f);
        bool recharge = b.Arme.EnRecharge;
        await b.Taper(Key.Q);
        var c = Le<ACouvert>(b);
        int vu = 0;
        bool coupee = false;
        await b.Attendre(0.5f);
        b.ClicDroit(true); // il demande à viser : il finit d'abord de recharger, caché
        for (int i = 0; i < 400 && b.Arme.EnRecharge; i++)
        {
            await b.FinImage();
            if (!b.Arme.EnRecharge) break;
            if (c.Avancee > 0f) coupee = true;
            if (i % 10 == 0) { Exposes(b, out int n, out _, 0f); vu += n; }
        }
        b.Vrai("se mettre à couvert pendant une recharge : elle continue", recharge && c.EnCours && b.Arme.Etat.balles > 3, b.Arme.Etat.balles);
        b.Vrai("il recharge en restant caché, même si on garde la visée", !coupee && vu == 0, $"{vu} touches");
        await b.Attendre(0.5f);
        b.Vrai("puis il vise", c.Avancee > 0.9f);
        // Un impact tout près : il se crispe
        await b.Attendre(0.2f);
        EffetsDeTir.Impact(b.Pos + new Vector3(0.3f, 0.95f, 0.35f), Vector3.up, Vector3.back, MatiereTouchee.Pierre);
        await b.Attendre(0.15f);
        b.Vrai("une balle tape le mur à moins de 50 cm : il rentre la tête", c.Crispation > 0.5f && c.Avancee < 0.6f, $"crispation {c.Crispation:0.00}, penché {c.Avancee:0.00}");
        await b.Attendre(1.2f);
        b.Vrai("puis il ressort", c.Avancee > 0.95f);
        EffetsDeTir.Impact(b.Pos + new Vector3(1.4f, 0.95f, 0.35f), Vector3.up, Vector3.back, MatiereTouchee.Pierre);
        await b.Attendre(0.1f);
        b.Vrai("plus loin : il ne bouge pas", c.Crispation <= 0f);
        b.ToutRelacher();
        c.Quitter();
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
    }

    [Essai(G, 347)]
    public static async Awaitable Sortir(Banc b)
    {
        var c = await Cacher(b, Haut);
        b.Appuyer(Key.S);
        float t0 = Time.time;
        await b.Jusqua(() => !c.EnCours, 1.5f);
        b.Egal("s'éloigner du mur pendant 0,2 s : il sort", Time.time - t0, 0.2f, 0.08f);
        b.ToutRelacher();
        c = await Cacher(b, Haut);
        b.Appuyer(Key.LeftShift, Key.D);
        await b.Attendre(0.5f);
        b.Vrai("sprinter à couvert : il quitte le mur et court", !c.EnCours && b.Moteur.Allure == Allure.Sprint, $"{c.Actuelle} {b.Moteur.Allure}");
        b.ToutRelacher();
        // Sauter
        c = await Cacher(b, Bas085);
        await b.Taper(Key.Space);
        b.Vrai("sauter derrière un mur de 0,85 m : il l'enjambe", !c.EnCours && Le<Grimper>(b).EnCours);
        await b.Jusqua(() => !Le<Grimper>(b).EnCours, 2f);
        b.Vrai("il est de l'autre côté, debout", b.Pos.z > Zone.z + 0.3f && b.Pos.y < 0.05f, $"z {b.Pos.z - Zone.z:0.00}");
        c = await Cacher(b, Bas13);
        await b.Taper(Key.Space);
        await b.Attendre(0.3f);
        b.Vrai("derrière un mur de 1,3 m : il reste à couvert", c.EnCours && b.Moteur.AuSol);
        // Renversé dans son couvert
        Le<PlayerRagdoll>(b).KnockDown(Vector3.back * 3f, 0.4f, 1f);
        await b.Image(3);
        b.Vrai("renversé dans son couvert : il le quitte et tombe", !c.EnCours && Le<PlayerRagdoll>(b).IsDown);
        await b.Jusqua(() => !Le<PlayerRagdoll>(b).IsDown && b.Etats.Corps == null, 8f);
        b.Vrai("puis sa largeur normale revient", Mathf.Abs(b.Moteur.Corps.radius - 0.3f) < 0.001f, b.Moteur.Corps.radius);
    }

    [Essai(G, 348)]
    public static async Awaitable Changer(Banc b)
    {
        // Du premier au deuxième couvert, 6 m plus loin, en sortant par le coin
        var c = await Cacher(b, Premier, 0.7f, 0.85f);
        await b.Attendre(0.4f);
        b.Vue.Orienter(8f, 0f);
        await b.Image(2);
        await b.Taper(Key.Q);
        b.Vrai("viser un autre mur à moins de 8 m et appuyer : il y court", c.Actuelle == ACouvert.Phase.Courir, c.Actuelle.ToString());
        float vitesse = 0f, t0 = Time.time;
        await b.Jusqua(() => { vitesse = Mathf.Max(vitesse, b.Moteur.VitesseSol); return c.Actuelle == ACouvert.Phase.Colle; }, 5f);
        b.Egal("à 4 m/s", vitesse, 4f, 0.25f);
        b.Vrai("il se colle au deuxième mur", c.Actuelle == ACouvert.Phase.Colle && !c.Haut && Mathf.Abs(b.Pos.z - (Zone.z + 6f)) < 0.6f, $"z {b.Pos.z - Zone.z:0.00}, {Time.time - t0:0.0} s");
        c.Quitter();
        // Annuler
        c = await Cacher(b, Premier, 0.7f, 0.85f);
        await b.Attendre(0.4f);
        b.Vue.Orienter(8f, 0f);
        await b.Image(2);
        await b.Taper(Key.Q);
        await b.Attendre(0.5f);
        b.Appuyer(Key.S);
        await b.Attendre(0.3f);
        b.Vrai("toute autre direction annule le trajet", !c.EnCours, c.Actuelle.ToString());
        b.ToutRelacher();
        await b.Attendre(0.3f);
        // Les mêmes gestes, demandés par un script comme pour un PNJ
        await b.Placer(Devant(Haut, 5f));
        b.Vrai("PNJ : « va à ce mur »", c.Mesurer(Devant(Haut, 1f, 1.5f), Vector3.forward, 2f, out var m) && c.AllerA(m));
        await b.Jusqua(() => c.Actuelle == ACouvert.Phase.Colle, 5f);
        b.Vrai("PNJ : il y est", c.Actuelle == ACouvert.Phase.Colle);
        c.Longer(-1f);
        await b.Attendre(0.1f);
        c.Longer(0f);
        c.Pencher(ACouvert.Sortie.Gauche);
        await b.Attendre(0.6f);
        b.Vrai("PNJ : « penche-toi »", c.Avancee > 0.95f && c.Vers == ACouvert.Sortie.Gauche);
        c.SeCacher();
        await b.Attendre(0.4f);
        b.Vrai("PNJ : « cache-toi »", c.Avancee <= 0f && c.EnCours);
        c.Quitter();
        // Une voiture sert aussi de couvert
        await b.Placer(new Vector3(-30f, 0f, 0f));
        var auto = await EssaisVoiture.Auto(b); // la sienne : celle de la scène a pu finir contre un mur dans un essai d'avant
        Vector3 cote = auto.transform.right;
        await b.Placer(auto.transform.position + cote * 1.7f - auto.transform.forward * 0.3f + Vector3.up * 0.02f, Quaternion.LookRotation(-cote).eulerAngles.y);
        await b.Taper(Key.Q);
        await b.Attendre(0.8f);
        b.Vrai("une voiture sert de couvert", c.EnCours && !c.Haut, $"hauteur {c.Mur.hauteur:0.00} m");
        c.Quitter();
        EssaisVoiture.Ranger(b, auto);
    }

    // ------------------------------------------------------------------
    [Essai("PhotosCouvert", 997)]
    public static async Awaitable Photos(Banc b)
    {
        await b.Placer(Devant(Haut, 0.9f));
        b.Appuyer(Key.Q); await b.Image(1); b.Relacher(Key.Q);
        await b.Film("couvert_entrer", 8, 0.06f, 215f, 3.2f, fixe: true);
        b.Appuyer(Key.D);
        await b.Film("couvert_longer", 8, 0.12f, 200f, 3.2f, fixe: true);
        b.ToutRelacher();
        await Cacher(b, Bas1);
        await b.Attendre(0.5f);
        await b.Film("couvert_bas", 4, 0.2f, 215f, 3f, fixe: true);
        b.Appuyer(Key.A);
        await b.Film("couvert_bas_longer", 8, 0.12f, 160f, 3.2f, fixe: true);
        b.ToutRelacher();
        await b.Armer();
        foreach (var (nom, x, cote) in new[] { ("droite", Haut, 1.55f), ("gauche", Haut, -1.55f), ("dessus", Bas1, 0f), ("dessus13", Bas13, 0f) })
        {
            var c = await Cacher(b, x, 0.7f, cote);
            await b.Attendre(0.6f);
            float a = nom == "gauche" ? 235f : nom == "droite" ? 125f : 120f;
            await b.Film("couvert_arme_" + nom, 2, 0.1f, 205f, 2.8f, fixe: true);
            b.ClicDroit(true);
            await b.Film("couvert_pencher_" + nom, 8, 0.05f, a, 3f, fixe: true);
            await b.Attendre(0.3f);
            await b.Film("couvert_vise_" + nom, 1, 0.1f, 5f, 3f, fixe: true);
            await b.Film("couvert_dos_" + nom, 1, 0.1f, 180f, 3f, fixe: true);
            b.ClicDroit(false);
            await b.Attendre(0.6f);
            b.ClicGauche(true); await b.Image(2); b.ClicGauche(false);
            await b.Film("couvert_aveugle_" + nom, 8, 0.06f, a, 3f, fixe: true);
            await b.Attendre(1.2f);
            c.Quitter();
            await b.Image(5);
        }
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
    }

    [Essai("PhotosCouvert", 998)]
    public static async Awaitable Ecrans(Banc b)
    {
        await b.Armer();
        await Cacher(b, Haut, 0.7f, 1.55f);
        await b.Attendre(0.8f);
        b.Ecran("couvert_ecran_cache");
        await b.Attendre(0.2f);
        b.ClicDroit(true);
        await b.Attendre(0.8f);
        b.Ecran("couvert_ecran_penche");
        await b.Attendre(0.2f);
        b.ToutRelacher();
        var c = await Cacher(b, Bas1);
        await b.Attendre(0.8f);
        b.Ecran("couvert_ecran_bas");
        await b.Attendre(0.2f);
        c.Quitter();
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
    }
}
