using UnityEngine;

public static partial class EssaisLumiere
{
    [Essai("LumReflets", 1380)]
    public static async Awaitable Reflets(Banc b)
    {
        Vector3 o = SceneEssai.StoreRouge; var h = await EssaisVoiture.Auto(b, o + new Vector3(0f, 0.06f, -5f)); var g = new GameObject("Lampes d'essai").transform;
        try
        {
            JeuNormal(true, 23f); for (int i = 0; i < 8; i++) PoserLampe(g, o + new Vector3(i * 8f - 24f, 0f, -9f), Modele("Lampadaire récent"));
            await b.Placer(o + new Vector3(3f, 0.05f, -9f), -40f); SondesDeReflet.Fixes = true; await b.Attendre(2.5f);
            b.Vrai("à pied, pas de sonde de voiture", !SondesDeReflet.SondeVoitureActive);
            int faites = SondesDeReflet.Faites; await b.Attendre(1f); b.Vrai("les sondes fixes ne se refont pas pour rien", SondesDeReflet.Faites == faites && faites > 0, $"{faites} faites");
            b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Attendre(1.5f);
            b.Vrai("au volant, le reflet suit la voiture", SondesDeReflet.SondeVoitureActive); b.Vrai("il se dessine vraiment", SondesDeReflet.ImagesDeLaVoiture > 3, $"{SondesDeReflet.ImagesDeLaVoiture} images"); b.Vue.Orienter(115f, 14f); await b.Attendre(0.3f);
            using var m = new MesureLumiere(b);
            SondesDeReflet.Voiture = false; await b.Attendre(0.5f); m.Photo("lum_reflet_sans"); SondesDeReflet.Voiture = true; await b.Attendre(0.8f); m.Photo("lum_reflet_avec");
            await m.Comparer("Sonde de la voiture, une face par image", v => SondesDeReflet.Voiture = v, 4, 1f);
            LumiereDuJeu.Choisir(NiveauLumiere.Basse); await b.Image(3); b.Vrai("en Basse, coupée", !SondesDeReflet.SondeVoitureActive); LumiereDuJeu.Choisir(NiveauLumiere.Moyenne);
        }
        finally { SondesDeReflet.Voiture = true; LumiereDuJeu.Choisir(NiveauLumiere.Moyenne); Object.Destroy(g.gameObject); JeuNormal(false); await b.Image(2); }
    }

    [Essai("LumAir", 1390)]
    public static async Awaitable AirEtTissus(Banc b)
    {
        var g = new GameObject("Essai de l'air").transform; Vector3 p = SceneEssai.PieceSombre;
        try
        {
            foreach (var (c, v) in new[] { (Ciel.GrandSoleil, 10000f), (Ciel.VentDeSable, 150f) }) { EssaisCiel.Mettre(c, 12f); await b.Image(3); b.Egal($"{c} : visibilité", 1.978f / RenderSettings.fogDensity, v, v * 0.35f); }
            // Un trou dans le mur de la pièce, face au soleil du soir (ouest)
            JeuNormal(true, 17.5f); await b.Image(5); var s = RenderSettings.sun.transform.forward;
            var trou = new GameObject("Trou").AddComponent<RayonDeJour>(); trou.transform.SetParent(g); trou.transform.SetPositionAndRotation(SceneEssai.CoinLumiere + new Vector3(3f, 2.2f, -6f), Quaternion.LookRotation(s)); (trou.force, trou.longueur) = (0.15f, 4f);
            await b.Placer(SceneEssai.CoinLumiere + new Vector3(4f, 0.05f, -9f), 0f); await b.Attendre(1.5f);
            b.Vrai("le jour entre par l'ouverture", trou.Passe && ConesDeLumiere.Nombre > 0, $"{ConesDeLumiere.Nombre} cônes, {ConesDeLumiere.PlusFort:0.00}");
            // Le rideau, une personne derrière
            var q = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; q.SetParent(g); Vector3 plat = Vector3.ProjectOnPlane(s, Vector3.up).normalized, ou = SceneEssai.CoinLumiere + new Vector3(4f, 1.3f, -16f);
            q.SetPositionAndRotation(ou, Quaternion.LookRotation(plat)); q.localScale = new Vector3(3f, 2.6f, 0.01f);
            var tissu = new Material(Shader.Find("Tunis Noir/Tissu")); tissu.SetFloat("_Passage", 0.5f); tissu.color = new Color(0.8f, 0.76f, 0.68f); var plein = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = tissu.color };
            var qui = GameObject.CreatePrimitive(PrimitiveType.Capsule).transform; qui.SetParent(g); qui.position = ou - plat * 0.9f + Vector3.down * 0.35f; qui.localScale = new Vector3(0.5f, 0.9f, 0.5f); Object.DestroyImmediate(qui.GetComponent<Collider>());
            await b.Placer(ou + plat * 4f + Vector3.down * 1.25f, Quaternion.LookRotation(-plat).eulerAngles.y); await b.Attendre(0.8f);
            b.OuvrirPlanche(640, 360, 3, 2); var r = q.GetComponent<Renderer>(); r.sharedMaterial = plein; await b.Image(2); b.PhotoVue(); float sans = Au(b, ou + Vector3.Cross(Vector3.up, plat) * 1.1f + Vector3.up * 0.5f);
            r.sharedMaterial = tissu; await b.Image(2); b.PhotoVue(); float clair = Au(b, ou + Vector3.Cross(Vector3.up, plat) * 1.1f + Vector3.up * 0.5f), ombre = Au(b, ou + Vector3.up * (0.9f * plat.magnitude) + s * 0f - Vector3.up * 0.9f);
            b.Vrai("le rideau s'illumine", clair > sans * 1.4f, $"{sans:0.00} → {clair:0.00}"); b.Vrai("on voit une silhouette à travers", ombre < clair * 0.8f, $"{ombre:0.00} contre {clair:0.00}");
            // Le soleil dans l'œil, puis derrière un mur
            await b.Placer(SceneEssai.CoinLumiere + new Vector3(4f, 0.05f, -26f), Quaternion.LookRotation(-plat).eulerAngles.y); b.Vue.transform.rotation = Quaternion.LookRotation(-s); await b.Attendre(0.4f); b.PhotoVue(); b.Vrai("reflet d'objectif du soleil", RefletsDObjectif.Allumes >= 1);
            JeuNormal(true, 23f); for (int i = 0; i < 20; i++) PoserLampe(g, SceneEssai.CoinLumiere + new Vector3(i % 5 * 9f - 14f, 0f, -14f - i / 5 * 9f), Modele("Lampadaire ancien"));
            await b.Placer(SceneEssai.CoinLumiere + new Vector3(4f, 0.05f, -34f), 0f); await b.Attendre(1.5f); b.PhotoVue();
            b.Vrai("douze cônes au plus, tous discrets", ConesDeLumiere.Nombre is > 0 and <= 12 && ConesDeLumiere.PlusFort <= ConesDeLumiere.Plafond, $"{ConesDeLumiere.Nombre}, {ConesDeLumiere.PlusFort:0.00}");
            using (var m = new MesureLumiere(b)) await m.Comparer("Douze cônes", v => ConesDeLumiere.Actif = v, 4, 0.9f);
            EssaisCiel.Mettre(Ciel.VentDeSable, 14f); await b.Attendre(1.5f); b.PhotoVue(); b.FermerPlanche("lum_air");
        }
        finally { ConesDeLumiere.Actif = true; Object.Destroy(g.gameObject); JeuNormal(false); await b.Image(2); }
    }

    /// <summary>Clarté de l'image à cet endroit du monde.</summary>
    private static float Au(Banc b, Vector3 p) { b.Oeil.aspect = 16f / 9f; var v = b.Oeil.WorldToViewportPoint(p); b.Oeil.ResetAspect(); return Clarte(b, new Rect(v.x - 0.015f, v.y - 0.02f, 0.03f, 0.04f)); }
}
