using System.Collections.Generic;
using UnityEngine;

/// <summary>Le ciel et la lumière de chaque temps (docs/METEO.md, parties 2 et 10).</summary>
public static class EssaisCiel
{
    private const string G = "Ciel";
    /// <summary>Au milieu de la rue des habitants, face aux façades.</summary>
    internal static readonly Vector3 Rue = SceneEssai.RueDesHabitants;

    /// <summary>Ce temps-là, déjà installé, à cette heure. À rendre avec Rendre.</summary>
    internal static void Mettre(Ciel c, float heure, int jour = 40, Saison s = Saison.Ete)
    {
        Meteo.Actif = JourEtNuit.Actif = CielMeteo.Actif = true;
        Climat.ToujoursCalme = true;
        var d = Climat.Calendrier.D;
        (d.depart, d.saison) = (s, s);
        Climat.Imposer(jour, c, 0f, 24f);
        HeureJeu.Regler(jour, heure);
        Climat.Recaler();
    }

    internal static void Rendre()
    {
        Meteo.Actif = JourEtNuit.Actif = false;
        HeureJeu.Regler(1, 10f);
    }

    [Essai(G, 530)]
    public static async Awaitable ChaqueTemps(Banc b)
    {
        await b.Placer(Rue + new Vector3(-22f, 0.05f, 0f), 90f);
        bool brouillard = RenderSettings.fog; var ciel = RenderSettings.skybox; var ambiance = RenderSettings.ambientSkyColor; float force = RenderSettings.sun.intensity, ombres = RenderSettings.sun.shadowStrength;
        (Ciel c, float h)[] vus = { (Ciel.GrandSoleil, 14f), (Ciel.Nuageux, 14f), (Ciel.Couvert, 14f), (Ciel.Brume, 7.5f), (Ciel.PluieFine, 14f), (Ciel.Pluie, 14f), (Ciel.Orage, 16f), (Ciel.Deluge, 14f), (Ciel.VentFort, 14f), (Ciel.VentDeSable, 14f), (Ciel.Canicule, 14f), (Ciel.Neige, 23f), (Ciel.GrandSoleil, 19.2f), (Ciel.GrandSoleil, 23f), (Ciel.Brume, 23f), (Ciel.VentDeSable, 23f) };
        b.OuvrirPlanche(640, 360, 4, 4);
        string fautes = "";
        foreach (var (c, h) in vus)
        {
            Mettre(c, h);
            await b.Image(6);
            var f = FicheMeteo.De(c);
            // À la visibilité annoncée, il reste 2 % de l'image
            float reste = Mathf.Exp(-Mathf.Pow(RenderSettings.fogDensity * f.visibilite, 2f));
            if (Mathf.Abs(reste - 0.02f) > 0.002f) fautes += $"{c} : {reste:0.000} ; ";
            if (Mathf.Abs(Meteo.Etat.lumiere - f.lumiere) > 0.001f || Meteo.Etat.ciel != c) fautes += $"{c} : pas installé ; ";
            b.PhotoVue();
        }
        b.FermerPlanche("ciel_temps");
        b.Vrai("chaque temps a sa lumière, et on voit jusqu'à la distance annoncée", fautes == "", fautes);

        Mettre(Ciel.GrandSoleil, 14f); await b.Image(3); float plein = RenderSettings.sun.intensity, nettes = RenderSettings.sun.shadowStrength;
        Mettre(Ciel.Couvert, 14f); await b.Image(3);
        b.Vrai("couvert : aucune ombre nette", RenderSettings.sun.shadowStrength < 0.3f && Mathf.Abs(RenderSettings.sun.intensity / plein - 0.25f) < 0.02f && nettes > 0.9f, $"{RenderSettings.sun.intensity:0.00} contre {plein:0.00}");
        Mettre(Ciel.Nuageux, 14f); await b.Image(3);
        b.Vrai("nuageux : des ombres de nuages sur la rue", RenderSettings.sun.cookie != null);

        Rendre(); await b.Image(3);
        b.Vrai("coupé : la scène retrouve exactement sa lumière", RenderSettings.fog == brouillard && RenderSettings.skybox == ciel && RenderSettings.ambientSkyColor == ambiance && RenderSettings.sun.intensity == force && RenderSettings.sun.shadowStrength == ombres && RenderSettings.sun.cookie == null, $"soleil {RenderSettings.sun.intensity} contre {force}, ciel {(RenderSettings.skybox != null ? RenderSettings.skybox.name : "aucun")} contre {(ciel != null ? ciel.name : "aucun")}, ambiance {RenderSettings.ambientSkyColor} contre {ambiance}, brouillard {RenderSettings.fog}");
    }

    [Essai(G, 531)]
    public static async Awaitable PassagesDouxDuCiel(Banc b)
    {
        await b.Placer(Rue + new Vector3(-22f, 0.05f, 0f), 90f);
        Mettre(Ciel.GrandSoleil, 12f, 40);
        await b.Image(3);
        Time.captureDeltaTime = 0.5f; // la lumière ne dépend que de l'heure : deux images par seconde de jeu suffisent à voir un saut
        string pires = ""; var avant = Ciel.GrandSoleil;
        foreach (var c in new[] { Ciel.Brume, Ciel.Orage, Ciel.VentDeSable, Ciel.GrandSoleil })
        {
            Meteo.VerrouillerMeteo(c, "essai");
            await b.Image();
            float soleil = RenderSettings.sun.intensity, air = RenderSettings.fogDensity, sautSoleil = 0f, sautAir = 0f; Color fond = RenderSettings.fogColor; float sautFond = 0f;
            float duree = (float)Climat.DureeDuPassage(avant, c) * 150f + 1f; avant = c;
            for (float t = 0f; t < duree; t += Time.deltaTime)
            {
                await b.Image();
                if (CielMeteo.Eclair > 0f) { await b.Jusqua(() => CielMeteo.Eclair <= 0f, 20f); (soleil, air, fond) = (RenderSettings.sun.intensity, RenderSettings.fogDensity, RenderSettings.fogColor); continue; } // un éclair, lui, doit sauter
                sautSoleil = Mathf.Max(sautSoleil, Mathf.Abs(RenderSettings.sun.intensity - soleil)); sautAir = Mathf.Max(sautAir, Mathf.Abs(RenderSettings.fogDensity - air));
                sautFond = Mathf.Max(sautFond, Mathf.Abs(RenderSettings.fogColor.r - fond.r));
                (soleil, air, fond) = (RenderSettings.sun.intensity, RenderSettings.fogDensity, RenderSettings.fogColor);
            }
            // Un passage de 60 s fait 120 pas : aucun ne doit dépasser quelques centièmes du chemin entier
            if (sautSoleil > 0.08f || sautFond > 0.05f || sautAir > 0.0008f) pires += $"{c} : soleil {sautSoleil:0.000}, fond {sautFond:0.000}, air {sautAir:0.00000} ; ";
        }
        Time.captureDeltaTime = 1f / 60f;
        b.Vrai("d'un temps à l'autre, la lumière et l'air glissent, rien ne saute", pires == "", pires);
        Meteo.LibererMeteo();
        Rendre(); await b.Image(2);
    }

    // Écart de clarté, en part de l'échelle entière, entre la même image avec et sans quelqu'un
    private static float Ecart(Texture2D a, Texture2D c, RectInt z)
    {
        var p = a.GetPixels(z.x, z.y, z.width, z.height); var q = c.GetPixels(z.x, z.y, z.width, z.height);
        float s = 0f;
        for (int i = 0; i < p.Length; i++) s += Mathf.Abs(p[i].grayscale - q[i].grayscale);
        return s / p.Length;
    }

    [Essai(G, 532)]
    public static async Awaitable QuelquUnAQuinzeMetres(Banc b)
    {
        await b.Placer(Rue + new Vector3(-22f, 0.05f, 0f), 90f);
        var qui = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        qui.name = "Silhouette"; qui.transform.position = b.Oeil.transform.position + Vector3.ProjectOnPlane(b.Oeil.transform.forward, Vector3.up).normalized * 15f;
        qui.transform.position = new Vector3(qui.transform.position.x, 0.92f, qui.transform.position.z + 1.6f); qui.transform.localScale = new Vector3(0.5f, 0.88f, 0.4f);
        var rendu = qui.GetComponent<Renderer>(); rendu.material.color = new Color(0.22f, 0.2f, 0.19f);
        // Une vraie personne : des habits sombres, un visage clair
        var tete = GameObject.CreatePrimitive(PrimitiveType.Sphere); tete.transform.position = qui.transform.position + Vector3.up * 0.78f - Vector3.right * 0.12f; tete.transform.localScale = new Vector3(0.24f, 0.3f, 0.24f);
        var visage = tete.GetComponent<Renderer>(); visage.material.color = new Color(0.72f, 0.54f, 0.42f);
        var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        async Awaitable<Texture2D> Voir(bool la)
        {
            rendu.enabled = visage.enabled = la; await b.FinImage();
            var avant = b.Oeil.targetTexture; b.Oeil.targetTexture = rt; b.Oeil.Render(); b.Oeil.targetTexture = avant;
            RenderTexture.active = rt; var t = new Texture2D(960, 540, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); t.Apply(); RenderTexture.active = null; return t;
        }
        // La photo n'a pas le format de la fenêtre
        Vector3 Ou(Vector3 p) { var v = b.Oeil.WorldToViewportPoint(p); v.x = 0.5f + (v.x - 0.5f) * b.Oeil.aspect / (960f / 540f); return v; }
        var mesures = new List<string>(); bool lisible = true;
        foreach (var (c, h) in new[] { (Ciel.VentDeSable, 23f), (Ciel.VentDeSable, 14f), (Ciel.Brume, 23f), (Ciel.Deluge, 23f), (Ciel.Orage, 23f), (Ciel.Neige, 23f) })
        {
            Mettre(c, h); await b.Image(8);
            var a = await Voir(true); var s = await Voir(false);
            // Seulement le corps de la silhouette : les passants bougent d'une photo à l'autre
            Vector3 bas = Ou(qui.transform.position - Vector3.up * 0.6f), haut = Ou(qui.transform.position + Vector3.up * 0.6f), bord = Ou(qui.transform.position + b.Oeil.transform.right * 0.17f);
            int demi = Mathf.Max(2, Mathf.RoundToInt((bord.x - bas.x) * 960f));
            float e = Ecart(a, s, new RectInt(Mathf.RoundToInt(bas.x * 960f) - demi, Mathf.RoundToInt(bas.y * 540f), demi * 2, Mathf.RoundToInt((haut.y - bas.y) * 540f)));
            Vector3 v0 = Ou(tete.transform.position), v1 = Ou(tete.transform.position + b.Oeil.transform.right * 0.09f);
            int r = Mathf.Max(2, Mathf.RoundToInt((v1.x - v0.x) * 960f));
            float f = Ecart(a, s, new RectInt(Mathf.RoundToInt(v0.x * 960f) - r, Mathf.RoundToInt(v0.y * 540f) - r, r * 2, r * 2));
            mesures.Add($"{c} {h:0} h : corps {e:P1}, visage {f:P1}"); lisible &= Mathf.Max(e, f) > 0.02f;
            if (h == 23f) System.IO.File.WriteAllBytes("Logs/Photos/silhouette_" + c + ".png", a.EncodeToPNG());
            Object.Destroy(a); Object.Destroy(s);
        }
        b.Vrai("une personne se distingue à 15 m, même dans le sable la nuit", lisible, string.Join(", ", mesures));
        rt.Release(); Object.Destroy(qui); Object.Destroy(tete);
        Rendre(); await b.Image(2);
    }
}
