using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>DEPLACEMENT.md, étapes 5 et 6 : animations, foulée, pose des pieds.</summary>
public static class EssaisPieds
{
    private const string G = "Pieds";

    // Glissement d'un pied posé : le point du pied qui bouge le moins (talon ou pointe) entre deux images, cumulé sur l'appui
    private class Suivi
    {
        private readonly Vector3[] talon = new Vector3[2], pointe = new Vector3[2];
        private readonly float[] cumul = new float[2];
        private readonly bool[] pose = new bool[2];
        public float pire;
        public readonly List<float> tous = new List<float>();
        public void Lire(Banc b)
        {
            var c = b.Joueur.GetComponent<Squelette>();
            var ik = b.Joueur.GetComponent<PiedsIK>();
            for (int i = 0; i < 2; i++)
            {
                var j = c.Jambes[i];
                Vector3 t = j.bas.TransformPoint(j.talon), p = j.pointe.position;
                bool maintenant = ik.Pieds[i].pose;
                if (maintenant && pose[i])
                {
                    float dt = Plat(t - talon[i]), dp = Plat(p - pointe[i]);
                    cumul[i] += Mathf.Min(dt, dp);
                }
                else
                {
                    if (pose[i]) { tous.Add(cumul[i]); pire = Mathf.Max(pire, cumul[i]); }
                    cumul[i] = 0f;
                }
                pose[i] = maintenant; talon[i] = t; pointe[i] = p;
            }
        }
    }

    /// <summary>Pire glissement d'un pied posé pendant « duree » secondes, en mètres.</summary>
    public static async Awaitable<float> MesurerGlissement(Banc b, float duree)
    {
        var s = new Suivi();
        float t = Time.time;
        while (Time.time - t < duree) { await b.FinImage(); s.Lire(b); }
        return s.tous.Count > 1 ? s.pire : 1f;
    }

    private static float Plat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    [Essai(G, 60)]
    public static async Awaitable Glissement(Banc b)
    {
        foreach (var (nom, vitesse, allure) in new[] { ("0,8 m/s", 0.8f, Key.LeftAlt), ("1,4 m/s", 1.4f, Key.LeftAlt), ("2 m/s", 2f, Key.None), ("3 m/s", 3f, Key.None), ("4 m/s", 4f, Key.None), ("5,2 m/s", 5.2f, Key.LeftShift), ("6,5 m/s", 6.5f, Key.LeftShift) })
        {
            await b.Placer(Vector3.zero);
            float plein = allure == Key.LeftAlt ? 1.4f : allure == Key.LeftShift ? 6.5f : 4f;
            bool marche = allure == Key.LeftAlt;
            if (marche) await b.Taper(Key.LeftAlt);
            b.Moteur.FacteurMilieu = vitesse / plein;
            b.Appuyer(Key.W);
            if (allure == Key.LeftShift) b.Appuyer(Key.LeftShift);
            await b.Attendre(2.2f);
            var s = new Suivi();
            float t = Time.time;
            while (Time.time - t < 2.5f) { await b.FinImage(); s.Lire(b); }
            var a = b.Joueur.Corps;
            b.Vrai($"{nom} : un pied posé ne glisse pas de plus de 2 cm", s.pire < 0.02f && s.tous.Count > 3, $"pire {s.pire * 100f:0.0} cm sur {s.tous.Count} pas, vitesse {b.Moteur.VitesseSol:0.00}, rythme {a.Rythme:0.00}, foulée {a.Foulee:0.00}");
            if (vitesse == 1.4f || vitesse == 4f || vitesse == 6.5f) await b.Film("allure_" + vitesse, 16, vitesse > 3f ? 0.05f : 0.08f);
            b.ToutRelacher();
            if (marche) await b.Taper(Key.LeftAlt);
        }
    }

    [Essai(G, 61)]
    public static async Awaitable MarcheEnVisee(Banc b)
    {
        await b.Armer();
        b.ClicDroit(true); b.Appuyer(Key.W); await b.Attendre(1.5f);
        b.Egal("en visée, rythme", b.Joueur.Corps.Rythme, 0.85f, 0.01f);
        b.Egal("en visée, foulée", b.Joueur.Corps.Foulee, 0.74f, 0.015f);
        foreach (var (touches, angle) in new[] { (new[] { Key.D }, 90f), (new[] { Key.S, Key.D }, 135f), (new[] { Key.S }, 180f), (new[] { Key.S, Key.A }, -135f), (new[] { Key.A }, -90f), (new[] { Key.W, Key.A }, -45f) })
        {
            b.ToutRelacher(); b.ClicDroit(true); b.Appuyer(touches); await b.Attendre(1.2f);
            var s = new Suivi(); float t = Time.time;
            while (Time.time - t < 2.4f) { await b.FinImage(); s.Lire(b); }
            b.Vrai($"de côté à {angle:0}° : les pieds ne glissent pas", s.pire < 0.02f, $"pire {s.pire * 100f:0.0} cm, corps {b.Yaw:0}°");
        }
        b.ToutRelacher();
    }

    [Essai(G, 62)]
    public static async Awaitable Sols(Banc b)
    {
        var c = b.Joueur.GetComponent<Squelette>();
        async Awaitable Immobile(string nom, Vector3 ou, float yaw)
        {
            await b.Placer(ou, yaw);
            await b.Attendre(1.2f);
            for (int i = 0; i < 2; i++)
            {
                var j = c.Jambes[i];
                float mini = float.MaxValue;
                foreach (var p in new[] { j.bas.TransformPoint(j.talon), j.pointe.position - Vector3.up * 0.012f })
                    if (b.Moteur.Rayon(p + Vector3.up * 0.4f, Vector3.down, 1.2f, out var h)) mini = Mathf.Min(mini, p.y - h.point.y);
                b.Vrai($"{nom} : le pied {(i == 0 ? "gauche" : "droit")} touche le sol", Mathf.Abs(mini) < 0.025f, $"{mini * 100f:0.0} cm");
            }
        }
        await Immobile("sol plat", Vector3.zero, 0f);
        b.Cliche("pieds_plat", b.Pos + new Vector3(1.6f, 0.5f, 0.5f), b.Pos + Vector3.up * 0.3f);
        await Immobile("pente de 20°", b.SurPente20(), 0f);
        b.Cliche("pieds_pente20", b.Pos + new Vector3(2.4f, 0.7f, 0.3f), b.Pos + Vector3.up * 0.5f);
        await Immobile("pente de 20°, de côté", b.SurPente20(), 90f);
        b.Cliche("pieds_pente20_cote", b.Pos + new Vector3(0.4f, 0.7f, -2.6f), b.Pos + Vector3.up * 0.5f);
        await Immobile("escalier", b.SurEscalier(), 0f);
        b.Cliche("pieds_escalier", b.Pos + new Vector3(2.4f, 0.7f, 0.3f), b.Pos + Vector3.up * 0.5f);
    }

    [Essai(G, 63)]
    public static async Awaitable PasDansLEscalier(Banc b)
    {
        foreach (bool marche in new[] { true, false })
        {
            await b.Placer(b.PiedDeLEscalier());
            if (marche) await b.Taper(Key.LeftAlt);
            int bons = 0, total = 0;
            float ecartMax = 0f, rythme = 0f;
            string details = "";
            // Deux images après la pose : le pied est à sa place définitive
            var attente = new int[2];
            void Noter(int cote) => attente[cote] = 3;
            void Compter(int cote)
            {
                var j = b.Joueur.GetComponent<Squelette>().Jambes[cote];
                Vector3 m = Vector3.Lerp(j.bas.position, j.pointe.position, 0.4f);
                if (!b.Moteur.SurEscalier || !b.Moteur.Rayon(new Vector3(m.x, b.Pos.y + 0.6f, m.z), Vector3.down, 1.4f, out var ici)) return;
                float bord = 1f;
                for (float d = 0.01f; d < 0.12f; d += 0.01f)
                    foreach (float s in new[] { d, -d })
                        if (b.Moteur.Rayon(new Vector3(m.x, b.Pos.y + 0.6f, m.z + s), Vector3.down, 1.4f, out var h) && Mathf.Abs(h.point.y - ici.point.y) > 0.05f) bord = Mathf.Min(bord, d);
                total++;
                if (bord > 0.08f) bons++;
                var vol = b.Joueur.GetComponent<PrevisionPieds>().Vols[cote];
                float ecart = m.z - vol.arrivee.z;
                ecartMax = Mathf.Max(ecartMax, Mathf.Abs(ecart));
                rythme = b.Joueur.Corps.Rythme;
                details += $" {(cote == 0 ? "g" : "d")}{bord * 100f:0}/{ecart * 100f:0}/{(vol.valable ? vol.deplacement.z * 100f : 99f):0}";
            }
            b.Joueur.Corps.PiedPose += Noter;
            b.Appuyer(Key.W);
            for (int i = 0; i < 600 && b.Pos.y < 2.5f; i++)
            {
                await b.FinImage();
                for (int c = 0; c < 2; c++) if (attente[c] > 0 && --attente[c] == 0) Compter(c);
            }
            b.Joueur.Corps.PiedPose -= Noter;
            b.Vrai($"escalier {(marche ? "au pas" : "au trot")} : 90 % des pas à plus de 8 cm du bord", total >= 4 && bons >= total * 0.9f, $"{bons} sur {total}, rythme {rythme:0.00}, écart avec le point prévu {ecartMax * 100f:0.0} cm ; bord/écart/déplacement :{details}");
            await b.Placer(b.SurEscalier(3));
            b.Appuyer(Key.W);
            await b.Attendre(0.5f);
            await b.Film(marche ? "escalier_marche" : "escalier_trot", 16, marche ? 0.09f : 0.05f);
            b.ToutRelacher();
            if (marche) await b.Taper(Key.LeftAlt);
        }
    }
}

/// <summary>DEPLACEMENT.md, étape 5 : catalogue d'animations, modèle remplaçable.</summary>
public static class EssaisAnimations
{
    private const string G = "Animations";

    [Essai(G, 50)]
    public static async Awaitable Catalogue(Banc b)
    {
        await b.Placer(Vector3.zero);
        var a = b.Joueur.Corps;
        var c = a.Catalogue;
        // Chaque geste utilisé figure dans le registre avec son statut
        string registre = System.IO.File.ReadAllText(RegistreProvisoire.Fichier);
        string oublis = "";
        int n = 0;
        foreach (var e in c.entrees)
        {
            if (e.actuel.clip == null) continue;
            n++;
            if (!registre.Contains($"| {e.geste} | {e.actuel.clip.name} |")) oublis += " " + e.geste;
        }
        b.Vrai("chaque animation utilisée figure dans ANIMATIONS.md", oublis == "", oublis == "" ? n + " gestes" : "manque" + oublis);
        // Remplacer sans toucher au code
        var avant = c.De(Geste.Marche).clip;
        float vitesse = c.De(Geste.Marche).mesures.vitesse;
        c.Echanger(Geste.Marche);
        await b.Taper(UnityEngine.InputSystem.Key.LeftAlt);
        b.Appuyer(UnityEngine.InputSystem.Key.W); await b.Attendre(2.5f);
        b.Vrai("autre animation de marche jouée", c.De(Geste.Marche).clip != avant && a.PartEnMarche > 0.99f, $"{c.De(Geste.Marche).source}, {c.De(Geste.Marche).mesures.vitesse:0.00} m/s au lieu de {vitesse:0.00}");
        float s = await EssaisPieds.MesurerGlissement(b, 2f);
        b.Vrai("après le remplacement, les pieds ne glissent pas", s < 0.02f, $"{s * 100f:0.0} cm");
        b.Vrai("la foulée s'adapte seule à la nouvelle vitesse", Mathf.Abs(a.Rythme * a.Foulee * a.VitesseDesClips - b.Moteur.VitesseSol) < 0.05f, $"{a.Rythme:0.00} × {a.Foulee:0.00} × {a.VitesseDesClips:0.00}");
        await b.Film("marche_mixamo", 8, 0.13f);
        c.Echanger(Geste.Marche);
        b.ToutRelacher();
        await b.Taper(UnityEngine.InputSystem.Key.LeftAlt);
        b.Vrai("retour à la première animation", c.De(Geste.Marche).clip == avant);
        var l = RegistreProvisoire.Provisoires();
        b.Vrai("version publique refusée tant qu'il reste du provisoire", l.Count > 0 && !RegistreProvisoire.Autorise(UnityEditor.BuildOptions.None, l.Count) && RegistreProvisoire.Autorise(UnityEditor.BuildOptions.Development, l.Count) && RegistreProvisoire.Autorise(UnityEditor.BuildOptions.None, 0), l.Count + " éléments provisoires");
    }

    [Essai(G, 51)]
    public static async Awaitable AutreModele(Banc b)
    {
        await b.Placer(Vector3.zero);
        // Un second joueur, identique sauf son Apparence
        var ancien = b.Joueur;
        var abri = new GameObject("Atelier"); abri.SetActive(false);
        var copie = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(OutilApparence.CheminJoueur), abri.transform);
        string erreur = OutilApparence.Remplacer(copie, UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(OutilApparence.CheminRocketbox));
        b.Vrai("le second modèle est accepté", erreur == null, erreur ?? "");
        // Le prefab du joueur contient sa caméra : on garde celle de la scène
        foreach (var cam in copie.GetComponentsInChildren<Camera>(true)) cam.gameObject.SetActive(false);
        ancien.gameObject.SetActive(false);
        copie.transform.SetParent(null);
        copie.transform.position = Vector3.zero;
        await b.Image(2);
        b.ChangerDeJoueur(copie.GetComponent<ThirdPersonController>());
        await b.Placer(Vector3.zero);
        var q = b.Joueur.GetComponent<Squelette>();
        b.Vrai("le squelette est retrouvé sans code", q.Valide && b.Joueur.Corps.isActiveAndEnabled, $"jambe {q.Reglages.longueurJambe:0.00} m, cheville {q.Reglages.hauteurCheville * 100f:0} cm, yeux {q.Reglages.hauteurYeux:0.00} m");
        b.Appuyer(UnityEngine.InputSystem.Key.W); await b.Attendre(1.5f);
        float s = await EssaisPieds.MesurerGlissement(b, 2f);
        b.Vrai("second modèle au trot : les pieds ne glissent pas", s < 0.02f, $"{s * 100f:0.0} cm");
        await b.Film("rocketbox_trot", 8, 0.08f);
        b.ToutRelacher();
        await b.Placer(b.SurEscalier()); await b.Attendre(1f);
        var ik = b.Joueur.GetComponent<PiedsIK>();
        b.Vrai("second modèle dans l'escalier : les pieds atteignent les marches", ik.Pieds[0].manque < 0.01f && ik.Pieds[1].manque < 0.01f);
        await b.FinImage();
        b.Cliche("rocketbox_escalier", b.Pos + new Vector3(2.6f, 1.2f, 1.6f), b.Pos + Vector3.up * 0.9f, 45f);
        Object.Destroy(copie); Object.Destroy(abri);
        ancien.gameObject.SetActive(true);
        await b.Image(2);
        b.ChangerDeJoueur(ancien);
        await b.Placer(Vector3.zero);
    }
}
