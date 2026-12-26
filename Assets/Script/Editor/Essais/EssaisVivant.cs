using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Le corps vivant : respiration, attentes, pas, blessures, foule, équilibre (docs/DEPLACEMENT.md, partie 13).</summary>
public static class EssaisVivant
{
    private const string G = "Vivant";
    private static T Le<T>(Banc b) where T : Component => b.Joueur.GetComponent<T>();
    private static readonly Vector3 Plat = new Vector3(-40f, 0f, 0f);

    private static PedestrianAI Passant(Vector3 p, float yaw = 0f)
    {
        var o = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Pedestrian.prefab"));
        o.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
        Physics.SyncTransforms();
        var a = o.GetComponent<PedestrianAI>();
        a.SetWalkArea(new Bounds(p, new Vector3(0.2f, 5f, 0.2f)));
        return a;
    }

    [Essai(G, 370)]
    public static async Awaitable Respirer(Banc b)
    {
        await b.Placer(Plat);
        var r = Le<Respiration>(b);
        var s = Le<Squelette>(b);
        async Awaitable<(float amplitude, int cycles, float tete)> Mesurer(float duree)
        {
            float min = 999f, max = -999f, avant = r.Poumons, tMin = 9f, tMax = -9f;
            int cycles = 0;
            for (float t = 0f; t < duree; t += Time.deltaTime)
            {
                await b.FinImage();
                float a = Vector3.SignedAngle(Vector3.up, s.Colonne[s.Colonne.Length - 1].rotation * Quaternion.Inverse(s.Repos(s.Colonne[s.Colonne.Length - 1])) * Vector3.up, b.Joueur.transform.right);
                min = Mathf.Min(min, a); max = Mathf.Max(max, a);
                float h = s.Tete.eulerAngles.x > 180f ? s.Tete.eulerAngles.x - 360f : s.Tete.eulerAngles.x;
                tMin = Mathf.Min(tMin, h); tMax = Mathf.Max(tMax, h);
                if (avant < 0f && r.Poumons >= 0f) cycles++;
                avant = r.Poumons;
            }
            return (max - min, cycles, tMax - tMin);
        }
        var varie = Le<AttentesVariees>(b);
        varie.enabled = false; // le souffle seul : un étirement ou un coup d'œil au hasard bouge plus le torse
        await b.Attendre(6f); // l'effort du placement est passé
        var repos = await Mesurer(8f);
        varie.enabled = true;
        b.Vrai("au repos : le torse bouge toujours un peu", repos.amplitude > 0.6f && repos.amplitude < 6f, $"{repos.amplitude:0.0}°");
        b.Egal("au repos : 15 respirations par minute", r.ParMinute, 15f, 1.5f);
        b.Souffle.ParSeconde = 0f;
        for (int i = 0; i < 180; i++) { b.Souffle.Remettre(5f); await b.Image(); }
        float effort = r.Effort, parMinute = r.ParMinute, audible = r.Audible;
        b.Vrai("à bout de souffle : il respire bien plus vite, et on l'entend", parMinute > 38f && audible > 0.5f, $"{parMinute:0} par minute, volume {audible:0.00}");
        b.Souffle.Remettre(100f);
        await b.Attendre(3f);
        b.Vrai("le souffle revenu, il halète encore un moment, puis se calme", r.Effort < effort - 0.4f && r.Effort > 0.1f, $"{effort:0.00} puis {r.Effort:0.00}");
        await b.Attendre(4f);
        b.Vrai("puis on ne l'entend plus", r.Audible <= 0f && r.ParMinute < 17f, r.ParMinute);
    }

    [Essai(G, 371)]
    public static async Awaitable Attentes(Banc b)
    {
        await b.Placer(Plat);
        var a = Le<AttentesVariees>(b);
        var c = Le<AnimationCorps>(b);
        var avant = a.intervalle;
        var faites = new List<Geste>();
        var temps = new List<float>();
        var s = Le<Squelette>(b);
        await b.Attendre(1.5f); await b.FinImage(); // ses pieds ont fini de se placer après l'essai d'avant
        Vector3 g0 = s.Jambes[0].bas.position, d0 = s.Jambes[1].bas.position;
        string ouGlisse = "";
        float glisse = 0f, saut = 0f, fin = Time.time;
        Quaternion bassin = s.Bassin.rotation;
        Geste en = Geste.Attente, precedent = Geste.Attente;
        float quand = Time.time;
        string ouSaut = "";
        for (float t0 = Time.time; faites.Count < 6 && Time.time - t0 < 110f;)
        {
            await b.FinImage();
            if (c.AttenteEnCours != en)
            {
                // Le premier délai a commencé avant la mesure : il ne compte pas
                if (c.AttenteEnCours != Geste.Attente) { if (faites.Count > 0) temps.Add(Time.time - fin); faites.Add(c.AttenteEnCours); }
                else fin = Time.time;
                precedent = en;
                en = c.AttenteEnCours;
                quand = Time.time;
            }
            float a1 = Quaternion.Angle(bassin, s.Bassin.rotation);
            if (a1 > saut) { saut = a1; ouSaut = $"{c.AttenteEnCours} après {Time.time - quand:0.00} s, avant : {precedent}"; }
            bassin = s.Bassin.rotation;
            float loin = Mathf.Max(Vector3.ProjectOnPlane(s.Jambes[0].bas.position - g0, Vector3.up).magnitude, Vector3.ProjectOnPlane(s.Jambes[1].bas.position - d0, Vector3.up).magnitude);
            if (loin > glisse) { glisse = loin; ouGlisse = $"{c.AttenteEnCours} après {Time.time - quand:0.0} s"; }
        }
        bool deuxFois = false, bonDelai = temps.Count > 0;
        for (int i = 1; i < faites.Count; i++) deuxFois |= faites[i] == faites[i - 1];
        for (int i = 0; i < temps.Count; i++) bonDelai &= temps[i] >= avant.x - 0.6f && temps[i] <= avant.y + 1f;
        b.Vrai("à l'arrêt : des gestes variés", new HashSet<Geste>(faites).Count >= 2 && faites.Count >= 6, string.Join(", ", faites));
        b.Vrai("jamais deux fois de suite le même", !deuxFois);
        b.Vrai("toutes les 6 à 15 s", bonDelai, string.Join(" ", temps.ConvertAll(t => t.ToString("0.0"))));
        b.Vrai("les passages sont doux", saut < 3f, $"bassin : {saut:0.0}° en une image au plus, {ouSaut}");
        b.Vrai("ses pieds ne glissent pas loin", glisse < 0.12f, $"{glisse * 100f:0} cm, {ouGlisse}");
        // Il bouge : le geste s'arrête tout de suite
        a.intervalle = new Vector2(0.2f, 0.3f);
        await b.Placer(Plat);
        await b.Jusqua(() => c.AttenteEnCours != Geste.Attente, 3f);
        await b.Attendre(0.5f);
        b.Appuyer(Key.W);
        await b.Attendre(0.5f);
        b.Vrai("il part sans attendre la fin du geste", b.Moteur.VitesseSol > 2f && c.AttenteEnCours == Geste.Attente, b.Moteur.VitesseSol);
        b.ToutRelacher();
        await b.Attendre(1f);
        // Essoufflé
        for (int i = 0; i < 120; i++) { b.Souffle.Remettre(12f); await b.Image(); }
        b.Egal("essoufflé et arrêté : il reprend son souffle", c.AttenteEnCours, Geste.AttenteEssouffle);
        b.Souffle.Remettre(90f);
        await b.Attendre(1.2f);
        b.Vrai("puis il se redresse", c.AttenteEnCours != Geste.AttenteEssouffle);
        a.intervalle = avant;
    }

    [Essai(G, 372)]
    public static async Awaitable Yeux(Banc b)
    {
        await b.Placer(Plat);
        var y = Le<Clignement>(b);
        int n = y.Nombre;
        float t0 = Time.time;
        var ecarts = new List<float>();
        float dernier = -1f;
        await b.Jusqua(() => { if (y.Nombre > n) { if (dernier > 0f) ecarts.Add(Time.time - dernier); dernier = Time.time; n = y.Nombre; } return ecarts.Count >= 5; }, 40f);
        bool bon = ecarts.Count >= 5;
        foreach (float e in ecarts) bon &= e > 0.2f && e < 6.3f;
        b.Vrai("il cligne des yeux toutes les 3 à 6 s", bon, string.Join(" ", ecarts.ConvertAll(e => e.ToString("0.0"))));
        int total = 0, clignes = 0;
        var tete = Le<Squelette>(b).Tete;
        float vite = 0f;
        for (int i = 0; i < 10; i++)
        {
            await b.Attendre(1.1f);
            n = y.Nombre;
            b.Vue.Orienter(i % 2 == 0 ? 50f : -50f, 10f);
            float pic = 0f;
            for (int k = 0; k < 27; k++) { Quaternion r = tete.rotation; await b.FinImage(); if (k > 0) pic = Mathf.Max(pic, Quaternion.Angle(r, tete.rotation) / Time.deltaTime); }
            vite += pic / 10f;
            total++;
            if (y.Nombre > n) clignes++;
        }
        b.Vrai("presque toujours quand la tête tourne vite", clignes >= 7, $"{clignes} fois sur {total}, la tête tourne à {vite:0}°/s au plus vite");
        b.Note(y.APaupieres ? "ce modèle a des paupières" : "ce modèle n'a pas de paupières qui bougent (lunettes de soleil)");
        // L'autre modèle, avec des paupières
        var autre = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Rocketbox/Male_Adult_01.prefab");
        b.Vrai("le deuxième modèle est là", autre != null);
    }

    [Essai(G, 373)]
    public static async Awaitable Pas(Banc b)
    {
        var p = Le<BruitsDePas>(b);
        var portees = new Dictionary<string, (float bruit, float volume, int nombre)>();
        float loin = 0f;
        void Sur(Vector3 ou, float bruit) => loin = bruit;
        p.Entendu += Sur;
        foreach (var (nom, touches, attendu) in new[] { ("accroupi", new[] { Key.W }, 2f), ("marche", new[] { Key.W }, 5f), ("trot", new[] { Key.W }, 12f), ("sprint", new[] { Key.W, Key.LeftShift }, 20f) })
        {
            await b.Placer(Plat);
            if (nom == "accroupi") await b.Taper(Key.C);
            if (nom == "marche") await b.Taper(Key.LeftAlt);
            b.Appuyer(touches);
            await b.Attendre(1.5f);
            int n = p.Nombre;
            await b.Attendre(3f);
            portees[nom] = (loin, p.DernierVolume, p.Nombre - n);
            b.Egal($"{nom} : on l'entend jusqu'à", loin, attendu, 0.8f);
            float cadence = (p.Nombre - n) / 3f;
            b.Vrai($"{nom} : un bruit par pas", nom == "accroupi" ? cadence > 1f && cadence < 2.6f : nom == "marche" ? cadence > 1.5f && cadence < 2.4f : cadence > 2.2f && cadence < 4.4f, $"{cadence:0.0} par seconde");
            b.ToutRelacher();
            await b.Attendre(0.8f);
        }
        p.Entendu -= Sur;
        b.Vrai("plus il va vite, plus c'est fort", portees["accroupi"].volume < portees["marche"].volume && portees["marche"].volume < portees["trot"].volume && portees["trot"].volume < portees["sprint"].volume,
            $"{portees["accroupi"].volume:0.00} {portees["marche"].volume:0.00} {portees["trot"].volume:0.00} {portees["sprint"].volume:0.00}");
        var sons = SonsDuCorps.ParDefaut;
        b.Vrai("plusieurs sons en rotation", sons.pasMarche.fichiers.Length >= 6 && sons.pasCourse.fichiers.Length >= 6, $"{sons.pasMarche.fichiers.Length} et {sons.pasCourse.fichiers.Length}");
        int pas = p.Nombre;
        await b.Attendre(3f);
        b.Egal("immobile : aucun bruit de pas", p.Nombre, pas);
    }

    [Essai(G, 374)]
    public static async Awaitable Blesse(Banc b)
    {
        var v = Le<SanteVisible>(b);
        var s = Le<Squelette>(b);
        async Awaitable<float> Asymetrie()
        {
            // Écart de hauteur du bassin entre les deux appuis
            float bas = 0f, autre = 0f; int n = 0, m = 0;
            for (int i = 0; i < 240; i++)
            {
                await b.FinImage();
                float h = s.Bassin.position.y - b.Pos.y;
                bool gauche = Le<AnimationCorps>(b).PoidsPied(0) > 0.9f && Le<AnimationCorps>(b).PoidsPied(1) < 0.2f, droite = Le<AnimationCorps>(b).PoidsPied(1) > 0.9f && Le<AnimationCorps>(b).PoidsPied(0) < 0.2f;
                if (gauche) { if (v.Jambe == 0) { bas += h; n++; } else { autre += h; m++; } }
                if (droite) { if (v.Jambe == 1) { bas += h; n++; } else { autre += h; m++; } }
            }
            return n == 0 || m == 0 ? 0f : autre / m - bas / n;
        }
        await b.Placer(Plat);
        await EssaisGrimper.Marcher(b);
        await b.Attendre(1.5f);
        float sain = await Asymetrie();
        b.ToutRelacher();
        await b.Placer(Plat);
        b.Sante.RecevoirDegats(30f); b.Sante.RecevoirDegats(25f); // plus de 40 d'un coup le ferait tomber
        await b.Attendre(0.3f);
        b.Egal("45 points : 2 segments", b.Sante.SegmentsNonVides, 2);
        await EssaisGrimper.Marcher(b);
        await b.Attendre(1.5f);
        float vitesse = b.Moteur.VitesseSol, boite = await Asymetrie();
        b.Vrai("à 2 segments : il boite", v.Boite > 0.95f && boite > Mathf.Abs(sain) + 0.012f, $"{boite * 100f:0.0} cm entre les deux appuis, au lieu de {sain * 100f:0.0}");
        b.Vrai("sans main sur la blessure", v.MainPosee < 0);
        b.Egal("sa vitesse ne change pas", vitesse, b.Moteur.Reglages.marche.vitesse, 0.08f);
        b.ToutRelacher();
        await b.Placer(Plat);
        b.Sante.RecevoirDegats(30f); b.Sante.RecevoirDegats(30f); b.Sante.RecevoirDegats(20f);
        await b.Attendre(1.2f);
        await b.FinImage();
        var mains = Le<MainsIK>(b);
        b.Vrai("à 1 segment : une main sur la blessure", v.MainPosee >= 0 && mains.Mains[v.MainPosee].Poids > 0.95f && mains.Mains[v.MainPosee].Manque < 0.03f, v.MainPosee >= 0 ? $"main {v.MainPosee}, manque {mains.Mains[v.MainPosee].Manque * 100f:0.0} cm" : "aucune");
        await EssaisGrimper.Marcher(b);
        await b.Attendre(1.5f);
        b.Vrai("il la garde en marchant", v.MainPosee >= 0 && mains.Mains[v.MainPosee].Poids > 0.95f);
        b.ToutRelacher();
        b.Sante.RemettreANeuf();
        await b.Attendre(1f);
        b.Vrai("soigné : plus rien", v.Boite <= 0f && v.MainPosee < 0);
    }

    [Essai(G, 375)]
    public static async Awaitable Gens(Banc b)
    {
        var mains = Le<ContactsMains>(b);
        await b.Placer(Plat);
        var gauche = Passant(Plat + new Vector3(-0.62f, 0f, 3.2f), 180f);
        var droite = Passant(Plat + new Vector3(0.62f, 0f, 3.2f), 180f);
        try
        {
            await b.Attendre(0.4f);
            await EssaisGrimper.Marcher(b);
            float profil = 0f;
            await b.Jusqua(() => { profil = Mathf.Max(profil, mains.Profil); return b.Pos.z > Plat.z + 5f; }, 7f);
            b.Vrai("entre deux personnes : il tourne l'épaule", profil > 0.9f, profil);
            b.Vrai("et il passe, sans les faire tomber", b.Pos.z > Plat.z + 5f && gauche.CurrentState != PedestrianAI.State.Ragdoll && droite.CurrentState != PedestrianAI.State.Ragdoll, b.Pos.z - Plat.z);
            await b.Attendre(0.6f);
            b.Vrai("puis il se remet droit", mains.Profil < 0.05f);
            b.ToutRelacher();
        }
        finally { Object.Destroy(gauche.gameObject); Object.Destroy(droite.gameObject); }
        await b.Placer(Plat);
        var cible = Passant(Plat + new Vector3(0.1f, 0f, 9f), 180f);
        try
        {
            await b.Attendre(0.3f);
            b.Appuyer(Key.W, Key.LeftShift);
            var d = Le<Desequilibre>(b);
            int n = d.Nombre;
            await b.Jusqua(() => d.Nombre > n, 5f);
            b.Vrai("en sprint, un choc le déséquilibre", d.EnCours);
            await b.Attendre(0.1f);
            b.Vrai("et fait réagir le passant", cible.CurrentState != PedestrianAI.State.Walking && cible.CurrentState != PedestrianAI.State.Idle, cible.CurrentState.ToString());
            float t = await b.Jusqua(() => !d.EnCours, 2f);
            b.Vrai("il reprend la main en 0,5 s au plus, et continue", t < 0.55f && b.Moteur.VitesseSol > 1.5f, $"{t + 0.1f:0.00} s, {b.Moteur.VitesseSol:0.0} m/s");
            b.ToutRelacher();
        }
        finally { Object.Destroy(cible.gameObject); }
    }

    [Essai(G, 376)]
    public static async Awaitable Trebuche(Banc b)
    {
        var d = Le<Desequilibre>(b);
        var chances = d.chances;
        void Oublier() => typeof(Desequilibre).GetField("dernier", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(d, -100f);
        Oublier();
        try
        {
            var bloc = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bloc.transform.SetPositionAndRotation(Plat + new Vector3(0f, 0.1f, 14f), Quaternion.identity);
            bloc.transform.localScale = new Vector3(4f, 0.2f, 3f);
            Physics.SyncTransforms();
            int n = 0;
            foreach (bool sprint in new[] { false, true })
            {
                await b.Placer(Plat);
                d.chances = new Vector2(1f, 0f); // Placer remet les chances à zéro
                n = d.Nombre;
                b.Appuyer(Key.W);
                if (sprint) b.Appuyer(Key.LeftShift);
                await b.Jusqua(() => b.Pos.z > Plat.z + 15f || d.EnCours, 6f);
                b.Vrai(sprint ? "obstacle de 20 cm en sprint : il peut trébucher" : "le même obstacle au trot : jamais", d.Nombre > n == sprint, $"{d.Nombre - n}");
                if (sprint) await b.Film("vivant_trebuche", 6, 0.08f, 90f, 3.6f);
                b.ToutRelacher();
                await b.Attendre(1f);
                b.Vrai("il ne tombe pas", b.Moteur.AuSol && !Le<PlayerRagdoll>(b).IsDown);
            }
            Object.Destroy(bloc);
            // Virage serré
            Oublier();
            await b.Placer(Plat);
            d.chances = new Vector2(0f, 1f);
            b.Appuyer(Key.W, Key.LeftShift);
            await b.Attendre(1.8f);
            n = d.Nombre;
            b.Relacher(Key.W); b.Appuyer(Key.D);
            await b.Attendre(0.4f);
            b.Vrai("virage trop serré en sprint : il peut trébucher", d.Nombre > n);
            await b.Attendre(0.8f);
            // Pas deux fois en 20 s
            n = d.Nombre;
            b.Relacher(Key.D); b.Appuyer(Key.W);
            await b.Attendre(1.7f);
            b.Relacher(Key.W); b.Appuyer(Key.D);
            await b.Attendre(0.5f);
            b.Egal("mais pas deux fois de suite", d.Nombre, n);
            b.ToutRelacher();
        }
        finally { d.chances = chances; }
        chances = Desequilibre.ChancesNormales;
        b.Vrai("c'est rare", chances.x <= 0.15f && chances.y <= 0.1f, $"{chances.x * 100f:0} % et {chances.y * 100f:0} %");
    }

    [Essai(G, 377)]
    public static async Awaitable AuBord(Banc b)
    {
        var e = Le<Equilibre>(b);
        var s = Le<Squelette>(b);
        // Trouver un bord de plus de 1,2 m dans la zone des vides
        float haut = 0f, x = 0f;
        float Dessus(float ou) => Physics.Raycast(EssaisGrimper.Vides + new Vector3(ou, 20f, 1f), Vector3.down, out var h, 30f) ? h.point.y : 0f;
        for (float i = 0f; i < 90f && haut < 1.5f; i += 0.5f) if (Dessus(i) > 1.5f && Mathf.Abs(Dessus(i - 1f) - Dessus(i)) < 0.01f && Mathf.Abs(Dessus(i + 1f) - Dessus(i)) < 0.01f) { haut = Dessus(i); x = i; }
        await b.Placer(EssaisGrimper.Bord(x, haut + 0.02f, 0.14f), 180f);
        b.Vue.Orienter(180f, 10f);
        await b.Attendre(1f);
        await b.FinImage();
        float ecart = Vector3.Distance(s.Bras[0].bas.position, s.Bras[1].bas.position);
        b.Vrai("au bord du vide : il écarte les bras", e.Poids > 0.95f && ecart > 0.8f, $"{haut:0.0} m de haut, mains écartées de {ecart:0.00} m, poids {e.Poids:0.00}, vide {e.Vide}, geste {Le<AnimationCorps>(b).GesteEnCours}, haut libre {b.Etats.HautLibre}");
        b.Vrai("et regarde en bas", Le<Regard>(b).Priorite == 3, Le<Regard>(b).Priorite);
        await b.Film("vivant_equilibre", 4, 0.3f, 40f, 3.6f);
        await b.Placer(EssaisGrimper.Bord(x, haut + 0.02f, 1.2f), 180f);
        await b.Attendre(1f);
        b.Vrai("à plus d'un mètre du bord : rien", e.Poids <= 0f);
    }

    [Essai(G, 378)]
    public static async Awaitable Ensemble(Banc b)
    {
        var m = Le<MarcherAvec>(b);
        var autre = new GameObject("Compagnon").transform;
        try
        {
            foreach (var (v, attendu) in new[] { (0.7f, 0.9f), (1.15f, 1.15f), (2.2f, 1.6f) })
            {
                await b.Placer(Plat);
                autre.position = Plat + new Vector3(0.9f, 0f, 0.2f);
                m.Suivre(autre);
                b.Appuyer(Key.W);
                float mesure = 0f; int n = 0;
                for (int i = 0; i < 200; i++)
                {
                    await b.Image();
                    // L'autre avance à son allure, sans jamais s'éloigner de plus de 1 m (on ne mesure que la vitesse)
                    autre.position += Vector3.forward * (v * Time.deltaTime);
                    if (i > 110) { mesure += b.Moteur.VitesseSol; n++; }
                    if (Mathf.Abs(autre.position.z - b.Pos.z) > 1.4f) break;
                }
                b.ToutRelacher();
                if (n > 0) b.Vrai($"l'autre marche à {v} m/s : il cale son allure, entre 0,9 et 1,6 m/s", Mathf.Abs(mesure / n - attendu) < 0.3f && mesure / n > 0.85f && mesure / n < 1.65f, $"{mesure / n:0.00} m/s");
                else b.Vrai($"l'autre marche à {v} m/s : il reste avec lui", Mathf.Abs(b.Moteur.VitesseDeMarche - attendu) < 0.35f, b.Moteur.VitesseDeMarche);
            }
            m.Arreter();
            await b.Placer(Plat);
            b.Appuyer(Key.W);
            await b.Attendre(1.2f);
            b.Egal("conversation finie : son allure normale", b.Moteur.VitesseSol, b.Moteur.Reglages.trot.vitesse, 0.1f);
            b.ToutRelacher();
        }
        finally { m.Arreter(); Object.Destroy(autre.gameObject); }
    }

    [Essai(G, 379)]
    public static async Awaitable Occupe(Banc b)
    {
        var o = Le<MainsOccupees>(b);
        var mains = Le<MainsIK>(b);
        await b.Placer(Plat);
        foreach (var quoi in new[] { MainsOccupees.Occupation.Poches, MainsOccupees.Occupation.Telephone, MainsOccupees.Occupation.Cafe })
        {
            b.Vrai($"{quoi} : accepté", o.Occuper(quoi));
            await b.Attendre(1f);
            await b.FinImage();
            float manque = quoi == MainsOccupees.Occupation.Poches ? Mathf.Max(mains.Mains[0].Manque, mains.Mains[1].Manque) : mains.Mains[1].Manque;
            b.Vrai($"{quoi} : la main est à sa place", mains.Mains[1].Poids > 0.95f && manque < 0.03f, $"{manque * 100f:0.0} cm");
            await b.Film($"vivant_{quoi.ToString().ToLowerInvariant()}", 3, 0.2f, 35f, 3f, hauteurVisee: 1.1f);
            await EssaisGrimper.Marcher(b);
            await b.Attendre(1f);
            b.Vrai($"{quoi} : il la garde en marchant", o.Actuelle == quoi);
            b.ToutRelacher();
            if (b.Joueur.GetComponent<CommandesJoueur>().MarcheChoisie) await b.Taper(Key.LeftAlt);
            b.Appuyer(Key.W);
            await b.Attendre(1f);
            b.Vrai($"{quoi} : il se libère en courant", o.Actuelle == MainsOccupees.Occupation.Aucune);
            b.ToutRelacher();
            await b.Attendre(0.6f);
        }
        // Tout seul, au bout d'un moment
        await b.Placer(Plat);
        await b.Jusqua(() => o.Actuelle == MainsOccupees.Occupation.Poches, 60f);
        b.Vrai("longtemps à l'arrêt : il met les mains dans ses poches", o.DeLuiMeme);
        await b.Armer();
        await b.Attendre(0.3f);
        b.Vrai("une arme en main : jamais dans les poches", o.Actuelle == MainsOccupees.Occupation.Aucune && !o.Occuper(MainsOccupees.Occupation.Poches));
        b.Inventaire.Choisir(0);
        await b.Attendre(1f);
    }

    [Essai(G, 380)]
    public static async Awaitable LeTemps(Banc b)
    {
        var m = Le<CorpsEtMeteo>(b);
        var mains = Le<MainsIK>(b);
        var soleil = RenderSettings.sun;
        try
        {
            b.Vrai("la scène a un soleil", soleil != null);
            Vector3 vers = soleil != null ? Vector3.ProjectOnPlane(-soleil.transform.forward, Vector3.up) : Vector3.forward;
            float yaw = Quaternion.LookRotation(vers).eulerAngles.y;
            Meteo.Actuel = Temps.Soleil;
            await b.Placer(Plat, yaw);
            m.Maintenant();
            await b.Jusqua(() => m.EnCours == CorpsEtMeteo.Reaction.Visiere, 2f);
            await b.Attendre(0.9f);
            await b.FinImage();
            b.Vrai("face au soleil : la main en visière", m.EnCours == CorpsEtMeteo.Reaction.Visiere && mains.Mains[0].Poids > 0.95f && mains.Mains[0].Manque < 0.03f, $"{m.EnCours}, manque {mains.Mains[0].Manque * 100f:0.0} cm");
            await b.Film("vivant_visiere", 3, 0.2f, 30f, 2.6f, hauteurVisee: 1.35f);
            await b.Jusqua(() => m.EnCours == CorpsEtMeteo.Reaction.Aucune, 4f);
            await b.Placer(Plat, yaw + 180f);
            m.Maintenant();
            await b.Attendre(1f);
            b.Egal("dos au soleil : rien", m.EnCours, CorpsEtMeteo.Reaction.Aucune);
            Meteo.Actuel = Temps.Canicule;
            m.Maintenant();
            await b.Jusqua(() => m.EnCours == CorpsEtMeteo.Reaction.Front, 2f);
            b.Egal("en pleine canicule : il s'essuie le front", m.EnCours, CorpsEtMeteo.Reaction.Front);
            await b.Film("vivant_front", 6, 0.22f, 30f, 2.6f, hauteurVisee: 1.35f);
            Meteo.Actuel = Temps.Pluie;
            await b.Attendre(1.6f);
            b.Vrai("sous la pluie : les épaules rentrées", m.Rentre >= 1f);
            await b.Film("vivant_pluie", 3, 0.2f, 30f, 3f, hauteurVisee: 1.2f);
            Meteo.Actuel = Temps.Doux;
            await b.Attendre(1.6f);
            b.Vrai("il fait doux : il se redresse", m.Rentre <= 0f);
        }
        finally { Meteo.Actuel = Temps.Doux; }
    }

    [Essai(G, 381)]
    public static async Awaitable Accessoires(Banc b)
    {
        await b.Placer(Plat);
        var sac = new GameObject("Sac d'essai");
        sac.transform.SetParent(Le<Squelette>(b).Colonne[1], false);
        sac.transform.rotation = Quaternion.identity;
        var s = sac.AddComponent<SuitLeCorps>();
        try
        {
            await b.Attendre(2f);
            float repos = 0f, course = 0f;
            for (int i = 0; i < 60; i++) { await b.FinImage(); repos = Mathf.Max(repos, s.Angle); }
            b.Appuyer(Key.W, Key.LeftShift);
            for (int i = 0; i < 60; i++) { await b.FinImage(); course = Mathf.Max(course, s.Angle); }
            b.ToutRelacher();
            b.Vrai("un accessoire suit avec un léger retard", course > repos + 3f && course <= 28.1f && repos < 3f, $"{repos:0.0}° à l'arrêt, {course:0.0}° en partant");
            await b.Attendre(3.5f);
            await b.FinImage();
            b.Vrai("puis revient à sa place", s.Angle < 3f, s.Angle);
        }
        finally { Object.Destroy(sac); }
    }

    [Essai("PhotosVivant", 992)]
    public static async Awaitable Photos(Banc b)
    {
        var a = Le<AttentesVariees>(b);
        var c = Le<AnimationCorps>(b);
        foreach (var g in new[] { Geste.AttenteAppui, Geste.AttenteBras, Geste.AttenteRegard, Geste.AttenteEpaules, Geste.AttenteEssouffle })
        {
            await b.Placer(Plat);
            if (g == Geste.AttenteEssouffle) { b.Souffle.ParSeconde = 0f; b.Souffle.Remettre(12f); }
            c.JouerAttente(g);
            await b.Attendre(0.3f);
            await b.Film("vivant_" + g, 8, Mathf.Min(0.7f, c.Catalogue.De(g).mesures.duree / 9f), g == Geste.AttenteBras ? 0f : 35f, 3.4f);
        }
        b.Souffle.Remettre(100f);
        foreach (var quoi in new[] { MainsOccupees.Occupation.Poches, MainsOccupees.Occupation.Telephone, MainsOccupees.Occupation.Cafe })
        {
            await b.Placer(Plat);
            Le<MainsOccupees>(b).Occuper(quoi);
            await b.Attendre(1f);
            b.OuvrirPlanche(440, 440, 4, 1);
            foreach (float az in new[] { 0f, 50f, 95f, 150f })
            {
                await b.FinImage();
                b.Photo(Quaternion.Euler(0f, az, 0f) * new Vector3(0f, 1.3f, 2.4f), new Vector3(0f, 1.15f, 0f), 36f);
            }
            b.FermerPlanche("vivant_" + quoi);
            Le<MainsOccupees>(b).Liberer();
        }
        await b.Placer(Plat);
        b.Sante.RecevoirDegats(30f); b.Sante.RecevoirDegats(25f);
        await EssaisGrimper.Marcher(b);
        await b.Attendre(1.4f);
        await b.Film("vivant_boite", 10, 0.11f, 0f, 3.6f, 10);
        b.ToutRelacher();
        await b.Placer(Plat);
        b.Sante.RecevoirDegats(30f); b.Sante.RecevoirDegats(30f); b.Sante.RecevoirDegats(20f);
        await EssaisGrimper.Marcher(b);
        await b.Attendre(1.4f);
        await b.Film("vivant_blesse", 8, 0.13f, 40f, 3.4f);
        b.ToutRelacher();
        b.Sante.RemettreANeuf();
        await b.Placer(Plat);
        var g1 = Passant(Plat + new Vector3(-0.62f, 0f, 3.2f), 180f);
        var d1 = Passant(Plat + new Vector3(0.62f, 0f, 3.2f), 180f);
        await EssaisGrimper.Marcher(b);
        await b.Jusqua(() => b.Pos.z > Plat.z + 2.1f, 5f);
        await b.Film("vivant_foule", 8, 0.14f, 25f, 4.2f);
        b.ToutRelacher();
        Object.Destroy(g1.gameObject);
        Object.Destroy(d1.gameObject);
        await b.Placer(Plat);
        var p = Passant(Plat + new Vector3(0.1f, 0f, 9f), 180f);
        b.Appuyer(Key.W, Key.LeftShift);
        await b.Jusqua(() => Le<Desequilibre>(b).EnCours, 5f);
        await b.Film("vivant_choc", 8, 0.07f, 90f, 4.4f);
        b.ToutRelacher();
        Object.Destroy(p.gameObject);
    }
}
