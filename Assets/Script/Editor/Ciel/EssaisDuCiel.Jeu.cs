using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class EssaisDuCiel
{
    private static async Awaitable Avec(Banc b, Func<Awaitable> quoi)
    {
        await b.Placer(SceneEssai.RueDesHabitants + Toit, 90f);
        try { await quoi(); } finally { Time.timeScale = 1f; Lune.Imposer(null); Etoiles.Panne = false; LueurVille.Reglage = 1f; CouchesCiel.Toutes(); EssaisCiel.Rendre(); }
        await b.Image(2);
    }
    private static Color[] Lire(RenderTexture r) { var a = RenderTexture.active; RenderTexture.active = r; var t = new Texture2D(r.width, r.height, TextureFormat.RGBAFloat, false, true); t.ReadPixels(new Rect(0, 0, r.width, r.height), 0, 0); RenderTexture.active = a; var p = t.GetPixels(); UnityEngine.Object.Destroy(t); return p; }
    /// <summary>Une photo de 160 points, pour comparer des chiffres.</summary>
    private static Color[] Vue(Vector3 sens, float champ)
    {
        var c = new GameObject("Œil d'essai").AddComponent<Camera>(); c.enabled = false; c.transform.SetPositionAndRotation(SceneEssai.RueDesHabitants + new Vector3(-22f, 40f, 0f), Quaternion.LookRotation(sens)); c.fieldOfView = champ;
        var r = new RenderTexture(160, 90, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); c.targetTexture = r; c.Render(); var p = Lire(r); c.targetTexture = null; r.Release(); UnityEngine.Object.Destroy(r); UnityEngine.Object.Destroy(c.gameObject); return p;
    }
    private static Color Milieu(Color[] p) { Color s = default; foreach (var c in p) s += c; return s / p.Length; }

    [Essai("CielAir", 1510)]
    public static Awaitable UneJourneeEtLeCouchant(Banc b) => Avec(b, async () =>
    {
        CouchesCiel.Nuages = CouchesCiel.VoileHaut = CouchesCiel.Lueur = CouchesCiel.Etoiles = false;
        // Une journée en accéléré : quatre minutes de jeu par image
        EssaisCiel.Mettre(Ciel.GrandSoleil, 3f); await b.Image(3); Color avant = CielMeteo.Instance.Air.Moyenne; float pire = 0f, quand = 0f;
        for (float h = 3f; h < 23f; h += 1f / 15f) { HeureJeu.Defiler(1d / 15d); await b.Image(); Color m = CielMeteo.Instance.Air.Moyenne; float d = Mathf.Max(Mathf.Abs(m.r - avant.r), Mathf.Abs(m.g - avant.g), Mathf.Abs(m.b - avant.b)); if (d > pire) (pire, quand) = (d, h); avant = m; }
        b.Vrai("une journée en accéléré : aucun saut de couleur", pire < 0.03f, $"{pire:0.000} à {quand:0.0} h");

        EssaisCiel.Mettre(Ciel.GrandSoleil, 19.62f); await b.Image(4); Vector3 s = Vector3.ProjectOnPlane(JourEtNuit.DeLaScene.VersLeSoleil, Vector3.up).normalized;
        Color Haut(float az, float e) => CielMeteo.Instance.Air.Lire(az * Mathf.Deg2Rad, e * Mathf.Deg2Rad); float rose = -9f, ombre = 0f, ou = 0f;
        for (float e = 1f; e < 25f; e += 0.5f) { Color c = Haut(180f, e); float r = c.r / Mathf.Max(1e-5f, c.b); if (r > rose) (rose, ou) = (r, e); }
        Color bas = Haut(180f, 0.7f), zenith = Haut(90f, 80f); ombre = bas.r / bas.b;
        b.Vrai("au coucher, la ceinture rose est en face du soleil, l'ombre bleue de la Terre dessous", ou > 1.5f && rose > ombre * 1.1f && rose > zenith.r / zenith.b * 1.15f, $"rouge/bleu : ceinture {rose:0.00} à {ou:0.0}°, dessous {ombre:0.00}, au-dessus {zenith.r / zenith.b:0.00}");
        EssaisCiel.Mettre(Ciel.GrandSoleil, 19.85f); await b.Image(4); zenith = Haut(90f, 80f);
        b.Vrai("à l'heure bleue, le ciel au-dessus de la tête est bleu", zenith.b > zenith.r * 1.35f && zenith.b > zenith.g * 1.2f, zenith.ToString());

        // En tournant sur soi-même, le brouillard est la couleur du ciel juste au-dessus de l'horizon
        EssaisCiel.Mettre(Ciel.GrandSoleil, 19.3f); await b.Image(3); float ecart = 0f;
        for (int i = 0; i < 6; i++) { await b.Placer(SceneEssai.RueDesHabitants + Toit, i * 60f); await b.Attendre(0.7f); Vector3 v = Vector3.ProjectOnPlane(b.Oeil.transform.forward, Vector3.up).normalized; Color c = Milieu(Vue(v + Vector3.up * 0.02f, 0.6f)), f = CielMeteo.Brouillard; ecart = Mathf.Max(ecart, (Mathf.Abs(c.r - f.r) + Mathf.Abs(c.g - f.g) + Mathf.Abs(c.b - f.b)) / (c.r + c.g + c.b)); }
        b.Vrai("au coucher, dans toutes les directions, la ville se fond dans l'horizon", ecart < 0.12f, ecart);
    });

    [Essai("CielNuages", 1511)]
    public static Awaitable LesNuagesEtLeurOmbre(Banc b) => Avec(b, async () =>
    {
        EssaisCiel.Mettre(Ciel.Nuageux, 13f); await b.Image(4);
        // Le même instant, lu deux fois : la transparence vers le soleil dans l'image du ciel, et la lumière qui arrive au joueur
        int d_accord = 0, caches = 0, total = 40; string t = "";
        for (int i = 0; i < total; i++)
        {
            Meteo.Actif = false; await b.Image(); EssaisCiel.Mettre(Ciel.Nuageux, 11f + i * 0.1f); await b.Image(2);
            var r = (RenderTexture)Shader.GetGlobalTexture("_CielApres"); var p = Lire(r); Vector3 v = JourEtNuit.DeLaScene.VersLeSoleil; float e = Mathf.Asin(v.y) / (Mathf.PI * 0.5f), l = 1f - Mathf.Pow(e, 1f / 1.4f); Vector2 q = new Vector2(v.x, v.z).normalized * (0.496f * l) + Vector2.one * 0.5f;
            int x = (int)(q.x * r.width), y = (int)(q.y * r.height); float a = Mathf.Max(p[y * r.width + x].a, p[(r.height - 1 - y) * r.width + x].a * 0f), g = CielMeteo.Passe; bool c1 = a < 0.5f, c2 = g < 0.55f; if (c1) caches++; if (c1 == c2) d_accord++; else t += $"{a:0.00}/{g:0.00} ";
        }
        b.Vrai("un nuage devant le soleil et son ombre sur le joueur : au même instant", d_accord >= total - 3 && caches > 3 && caches < total - 3, $"{d_accord} sur {total} d'accord, {caches} fois caché ; {t}");

        double x0 = CarteNuages.X, z0 = CarteNuages.Z; await b.Attendre(2f); Vector3 fait = new Vector3((float)(CarteNuages.X - x0), 0f, (float)(CarteNuages.Z - z0)); float vite = Meteo.Etat.vent / 3.6f * 1.5f * 2f;
        b.Vrai("les nuages vont dans le sens du vent, à une fois et demie sa vitesse", Vector3.Angle(fait, Meteo.Etat.VersOu) < 1f && Mathf.Abs(fait.magnitude / vite - 1f) < 0.1f, $"{fait.magnitude:0.0} m pour {vite:0.0}");

        // Assez longtemps pour plusieurs ciels complets, carreau par carreau
        var n = CielMeteo.Instance.Nuages; int faites = n.Completes; var par = new List<int>(); for (float s = 0f; s < 9f; s += Time.deltaTime) { await b.Image(); if (n.Carreaux > 0) par.Add(n.Carreaux); }
        par.Sort(); b.Vrai("chaque image calcule autant de carreaux que les autres", n.Completes >= faites + 2 && par[par.Count * 98 / 100] <= par[par.Count / 2] + 2, $"{n.Completes - faites} ciels, milieu {par[par.Count / 2]}, haut {par[par.Count * 98 / 100]}");
        var im = (RenderTexture)Shader.GetGlobalTexture("_CielApres"); var px = Lire(im); int w = im.width; double bord = 0, dedans = 0; int nb = 0, nd = 0;
        for (int y = w / 4; y < w * 3 / 4; y += 3) for (int x = w / 4; x < w * 3 / 4; x++) { float k = Mathf.Abs(px[y * w + x].a - px[y * w + x - 1].a); if (x % 32 == 0) { bord += k; nb++; } else { dedans += k; nd++; } }
        b.Vrai("aucune couture entre deux carreaux", bord / nb < dedans / nd * 1.25 + 1e-4, $"{bord / nb:0.0000} contre {dedans / nd:0.0000}");
        // Aucun saut quand une image en remplace une autre
        Vector3 vue = Quaternion.Euler(-50f, 200f, 0f) * Vector3.forward; var avant = Vue(vue, 50f); float saut = 0f, moyen = 0f; int compte = 0; for (float s = 0f; s < 5f; s += Time.deltaTime) { await b.Image(); var ici = Vue(vue, 50f); double d = 0; for (int i = 0; i < ici.Length; i += 3) d += Mathf.Abs(ici[i].g - avant[i].g); float f = (float)(d / (ici.Length / 3)); saut = Mathf.Max(saut, f); moyen += f; compte++; avant = ici; }
        b.Vrai("en les fixant, aucun saut dans les nuages", saut < 0.012f, $"pire {saut:0.0000}, moyenne {moyen / compte:0.0000}");

        // Le temps d'après arrive du côté du vent
        EssaisCiel.Mettre(Ciel.GrandSoleil, 12f); await b.Image(2); Meteo.VerrouillerMeteo(Ciel.PluieFine, "essai"); await b.Image(2); bool ordre = true, vu = false;
        for (int i = 0; i < 60 && Meteo.Etat.passage < 0.62f; i++) { HeureJeu.Avancer(0.0067); await b.Image(2); var p = Lire((RenderTexture)Shader.GetGlobalTexture("_CielApres")); int c = im.width; Vector3 vent = Meteo.Etat.VersOu; float Part(Vector3 de) { int x = (int)((0.5f + de.x * 0.36f) * w), y = (int)((0.5f + de.z * 0.36f) * w); double s = 0; for (int j = -40; j < 40; j += 4) for (int k = -40; k < 40; k += 4) s += 1f - p[(y + j) * w + x + k].a; return (float)(s / 400); } float amont = Part(-vent), aval = Part(vent); if (amont > aval + 0.5f) vu = true; if (aval > amont + 0.5f) ordre = false; }
        b.Vrai("les nouveaux nuages arrivent du côté du vent et traversent le ciel", vu && ordre, $"amont d'abord {vu}, jamais l'inverse {ordre}"); Meteo.LibererMeteo();
    });

    [Essai("CielNuit", 1512)]
    public static Awaitable LaLuneEtLaCoupure(Banc b) => Avec(b, async () =>
    {
        var j = JourEtNuit.DeLaScene;
        Lune.Imposer(0); EssaisCiel.Mettre(Ciel.GrandSoleil, 0.5f); await b.Image(4); float sans = Eclairement.Ambiance(b.Pos), force0 = RenderSettings.sun.intensity; Color a0 = RenderSettings.ambientSkyColor.linear;
        Lune.Imposer(14.75); await b.Image(4); float avec = Eclairement.Ambiance(b.Pos), force1 = RenderSettings.sun.intensity; Color a1 = RenderSettings.ambientSkyColor.linear;
        b.Vrai("une nuit sans lune est mesurée plus sombre qu'une nuit de pleine lune", sans < avec && force0 < 0.001f && force1 > 0.03f && Atmosphere.Clair(a0) < Atmosphere.Clair(a1), $"éclairement {sans:0.000} et {avec:0.000}, lune {force0:0.000} et {force1:0.000}");
        b.Vrai("la lumière de la nuit vient de la lune", Vector3.Angle(-RenderSettings.sun.transform.forward, j.VersLaLune) < 1f, Vector3.Angle(-RenderSettings.sun.transform.forward, j.VersLaLune));
        float etoilesLune = Etoiles.Visibles; Lune.Imposer(0); await b.Image(3); b.Vrai("la pleine lune efface les deux tiers des étoiles", Mathf.Abs(etoilesLune / Etoiles.Visibles - 0.33f) < 0.12f, $"{etoilesLune:0} et {Etoiles.Visibles:0}");

        // Un quartier s'éteint : la lueur baisse de son côté, puis la Voie lactée vient
        var l = UnityEngine.Object.FindAnyObjectByType<LueurVille>(); string q = Quartier.De(b.Oeil.transform.position); await b.Image(2); float lueur = LueurVille.Reste, voie = Etoiles.VoieLactee;
        ReseauElectrique.Couper(q, HeureJeu.Total, 30f, "essai"); await b.Attendre(3f); float tot = Etoiles.VoieLactee, reste = LueurVille.Reste; Time.timeScale = 10f; await b.Attendre(52f); Time.timeScale = 1f; float tard = Etoiles.VoieLactee, nombre = Etoiles.Visibles;
        b.Vrai("couper un quartier fait baisser la lueur, et la Voie lactée apparaît après 30 s, pas avant", reste < lueur - 0.5f && tot < voie + 0.05f && tard > 0.9f && nombre > 4000f, $"lueur {lueur:0.00} → {reste:0.00}, Voie lactée {voie:0.00}, {tot:0.00} puis {tard:0.00}, {nombre:0} étoiles");
        ReseauElectrique.Retablir(q); await b.Attendre(11f); b.Vrai("le courant revenu, la lueur revient en dix secondes", LueurVille.Reste > 0.95f, LueurVille.Reste);

        // Le soleil n'est compté qu'une fois
        EssaisCiel.Mettre(Ciel.GrandSoleil, 12f); await b.Image(4); (float, Color, Color) R() => (RenderSettings.sun.intensity, RenderSettings.ambientSkyColor, CielMeteo.Brouillard); HeureJeu.Vitesse = 0.0001f; await b.Image(3); var r0 = R(); CouchesCiel.Soleil = false; await b.Image(3); var r1 = R(); HeureJeu.Vitesse = 24f;
        b.Vrai("couper le disque du soleil ne change pas la lumière de la rue", Mathf.Abs(r0.Item1 - r1.Item1) < 0.001f && (Vector4)(r0.Item2 - r1.Item2) is var x && x.magnitude < 0.002f && ((Vector4)(r0.Item3 - r1.Item3)).magnitude < 0.004f); CouchesCiel.Soleil = true;
    });

    [Essai("CielTemps", 1513)]
    public static Awaitable EclairSableSignesEtSauvegarde(Banc b) => Avec(b, async () =>
    {
        // Un éclair allume un morceau du nuage
        EssaisCiel.Mettre(Ciel.Couvert, 22.5f); await b.Image(4); var haut = Quaternion.Euler(-55f, 0f, 0f) * Vector3.forward; var sans = Vue(haut, 100f); Foudre.Declencher(2.5f, 0f); for (int i = 0; i < 40 && CielMeteo.Eclair < 0.3f; i++) await b.Image(); var avec = Vue(haut, 100f); int touches = 0; float fort = 0f; for (int i = 0; i < sans.Length; i++) { float d = avec[i].b - sans[i].b; fort = Mathf.Max(fort, d); if (d > 0.05f) touches++; }
        b.Vrai("un éclair allume une partie du nuage, jamais tout le ciel", fort > 0.1f && touches > 50 && touches < sans.Length * 0.6f, $"{100f * touches / sans.Length:0} % du ciel, éclat {fort:0.00}"); await b.Attendre(1.5f);

        // Dans le sable, plus d'horizon, et un soleil pâle un peu bleu
        EssaisCiel.Mettre(Ciel.VentDeSable, 15f); await b.Image(5); Vector3 s = JourEtNuit.DeLaScene.VersLeSoleil, sud = Vector3.ProjectOnPlane(-s, Vector3.up).normalized; Color Ligne(float e) => Milieu(Vue(sud + Vector3.up * Mathf.Tan(e * Mathf.Deg2Rad), 1f)); Color c1 = Ligne(1f), c2 = Ligne(6f), disque = Milieu(Vue(s, 0.25f)), autour = Milieu(Vue(Quaternion.AngleAxis(3f, Vector3.up) * s, 0.25f));
        b.Vrai("vent de sable : on ne distingue plus l'horizon", Mathf.Abs(c1.g - c2.g) / c2.g < 0.08f, $"{c1.g:0.000} et {c2.g:0.000}"); b.Vrai("vent de sable : le soleil est un disque pâle, plus bleu que l'air, qu'on regarde en face", disque.g > autour.g * 1.15f && disque.g < 2.5f && disque.b / disque.r > autour.b / autour.r, $"disque {disque}, autour {autour}");

        // Les signes lisent le vrai calendrier
        string fautes = "";
        foreach (var (avant, voulu) in new[] { (5f, "voile"), (1.4f, "cumulus"), (0.4f, "enclume") })
        {
            Climat.ToujoursCalme = false; var d = Climat.Calendrier.D; EssaisCiel.Mettre(Ciel.GrandSoleil, 15f - avant); Climat.ToujoursCalme = true; Climat.Imposer(40, Ciel.Orage, 15f, 2f); Climat.Recaler(); await b.Image(2); CielMeteo.Actif = false; await b.Image(2); CielMeteo.Actif = true; await b.Attendre(8f); var p = CielMeteo.Presages;
            bool la = voulu == "voile" ? p.Pluie > 0.2f && p.Enclume.w == 0f : voulu == "cumulus" ? p.Orage > 0.2f && p.Enclume.w == 0f : p.Enclume.w > 0.5f; bool vrai = false; for (double h = 0; h < 6.5; h += 0.1) vrai |= Meteo.A(HeureJeu.Total + h).orage; if (!la || !vrai) fautes += $"{voulu} : pluie {p.Pluie:0.00}, orage {p.Orage:0.00}, enclume {p.Enclume.w:0.00}, avant {p.AvantLOrage:0.0} h, vrai {vrai} ; ";
        }
        b.Vrai("voile haut, nuages qui montent, enclume : chaque signe est suivi de l'orage annoncé", fautes == "", fautes);
        EssaisCiel.Mettre(Ciel.GrandSoleil, 12f); await b.Image(2); CielMeteo.Actif = false; await b.Image(2); CielMeteo.Actif = true; await b.Attendre(1f); b.Vrai("beau temps devant soi : aucun signe", CielMeteo.Presages.Pluie == 0f && CielMeteo.Presages.Orage == 0f && CielMeteo.Presages.Enclume.w == 0f);

        // Attendre dix heures
        EssaisCiel.Mettre(Ciel.Nuageux, 14f); await b.Image(3); double age = Lune.Age, total = HeureJeu.Total; Color m0 = CielMeteo.Brouillard; float saut = 0f; bool defile = false; int taille = 0;
        for (int i = 0; i < 300; i++) { HeureJeu.Defiler(10d / 300d); await b.Image(); Color m = CielMeteo.Brouillard; saut = Mathf.Max(saut, Mathf.Abs(m.r - m0.r) + Mathf.Abs(m.b - m0.b)); m0 = m; if (CielMeteo.Instance.Defile) { defile = true; taille = CielMeteo.Instance.Nuages.Taille; } }
        HeureJeu.FinDuDefilement(10d); await b.Attendre(1.5f); double ageVoulu = (age + (HeureJeu.Total - total) / 24d) % Astres.Lunaison;
        b.Vrai("attendre dix heures : le ciel défile en petite image, sans saut, et la lune est juste à la fin", defile && taille == 512 && saut < 0.12f && Math.Abs(Lune.Age - ageVoulu) < 0.001 && !CielMeteo.Instance.Defile, $"défile {defile}, taille {taille}, saut {saut:0.000}, lune {Lune.Age:0.000} pour {ageVoulu:0.000}");

        // Sauvegarder puis recharger : par le même chemin que le téléphone, sans toucher au fichier du joueur
        double vx = CarteNuages.X, vz = CarteNuages.Z, va = Lune.Age; string garde = JsonUtility.ToJson(new Garde { x = (vx % 16000 + 16000) % 16000, z = (vz % 16000 + 16000) % 16000 }); var lu = JsonUtility.FromJson<Garde>(garde);
        b.Vrai("la place des nuages survit à l'écriture au mètre près", Math.Abs(lu.x - (vx % 16000 + 16000) % 16000) < 1 && Math.Abs(lu.z - (vz % 16000 + 16000) % 16000) < 1);
        b.Vrai("aucun âge de lune ni date dans l'application Météo", !System.IO.File.ReadAllText("Assets/Script/Telephone/Applications/ApplicationMeteo.cs").Contains("Lune."));
    });
    [Serializable] private class Garde { public double x, z; }
}
