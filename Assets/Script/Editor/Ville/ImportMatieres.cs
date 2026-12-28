using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TunisNoir.Ville;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

/// <summary>
/// Fabrique la pile de matières à partir d'une petite liste (fichier .matieres) : une pile de couleurs, une pile de reliefs, les réglages et la palette.
/// Les images d'origine restent dans Assets/Ville/Textures~ : Unity ne les importe pas une par une. Rugosité, occlusion et hauteur partagent les mêmes images (docs/BATIMENTS.md, partie 17).
/// </summary>
[ScriptedImporter(4, "matieres")]
public class ImportMatieres : ScriptedImporter
{
    public const string Sources = "Assets/Ville/Textures~/";
    public class Ligne { public int tranche; public string nom, source; public float metres, metal, relief, creux; public Color teinte; }
    public static List<Ligne> Lire(string chemin, out int taille)
    {
        var I = CultureInfo.InvariantCulture; taille = 1024; var l = new List<Ligne>(); float F(string s) => float.Parse(s, I);
        foreach (var brute in File.ReadLines(chemin)) { var s = brute.Trim(); if (s == "" || s[0] == '#') continue; if (s.StartsWith("taille")) { taille = int.Parse(s.Substring(6)); continue; } var c = s.Split(';'); l.Add(new Ligne { tranche = int.Parse(c[0]), nom = c[1], source = c[2], metres = F(c[3]), metal = F(c[4]), relief = F(c[5]), creux = F(c[6]), teinte = new Color(F(c[7]), F(c[8]), F(c[9])) }); }
        return l;
    }

    public override void OnImportAsset(AssetImportContext ctx)
    {
        var lignes = Lire(ctx.assetPath, out int taille); int n = lignes.Max(l => l.tranche) + 1, mips = (int)Mathf.Log(taille, 2) + 1;
        var couleurs = new Texture2DArray(taille, taille, n, TextureFormat.BC7, mips, false) { name = "Couleurs", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; var reliefs = new Texture2DArray(taille, taille, n, TextureFormat.BC7, mips, true) { name = "Reliefs", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
        var reglages = new Texture2D(64, 2, TextureFormat.RGBAFloat, false, true) { name = "Réglages", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; var valeurs = new Color[128];
        foreach (var l in lignes)
        {
            var c = Image(ctx, l, taille, "couleur", "BaseColor", true) ?? Plein(taille, new Color32(200, 200, 200, 255)); var no = Image(ctx, l, taille, "normale", "Normal", true) ?? Plein(taille, new Color32(128, 128, 255, 255)); Color32[] ru, ao; bool ph = File.Exists(Sources + l.source + "_arm.jpg");
            if (ph) { var arm = Image(ctx, l, taille, "arm", "", true); ru = arm.Select(p => new Color32(p.g, p.g, p.g, 255)).ToArray(); ao = arm; } else { ru = Image(ctx, l, taille, "rugosite", "Roughness", false) ?? Plein(taille, new Color32(180, 180, 180, 255)); ao = Image(ctx, l, taille, "occlusion", "AO", false) ?? Plein(taille, new Color32(255, 255, 255, 255)); }
            var h = l.creux > 0f ? Image(ctx, l, taille, "hauteur", "", false) : null; if (l.creux > 0f && h == null) ctx.LogImportWarning($"{l.nom} a des creux, mais aucune carte de hauteur"); var a = new Color32[taille * taille]; var b = new Color32[taille * taille]; double clair = 0;
            for (int i = 0; i < a.Length; i++) { a[i] = new Color32(c[i].r, c[i].g, c[i].b, h != null ? h[i].r : (byte)255); b[i] = new Color32(ru[i].r, no[i].g, ao[i].r, no[i].r); clair += 0.2126 * Lin(c[i].r) + 0.7152 * Lin(c[i].g) + 0.0722 * Lin(c[i].b); }
            Poser(couleurs, l.tranche, a, taille, mips, false); Poser(reliefs, l.tranche, b, taille, mips, true); clair /= a.Length;
            valeurs[l.tranche] = new Color(1f / l.metres, l.metal, l.relief, l.creux); valeurs[64 + l.tranche] = new Color((float)clair, l.teinte.r, l.teinte.g, l.teinte.b);
        }
        couleurs.Apply(false, true); reliefs.Apply(false, true); reglages.SetPixels(valeurs); reglages.Apply(false, true);
        var palette = new Texture2D(256, 1, TextureFormat.RGBA32, false, false) { name = "Palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; var teintes = new Color32[256]; for (int i = 0; i < 256; i++) teintes[i] = new Color32(255, 255, 255, 255); void Mettre(int k, uint rgb) => teintes[k] = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); for (int i = 0; i < Palette.Murs.Length; i++) Mettre(i, Palette.Murs[i].rvb); for (int i = 0; i < Palette.Menuiseries.Length; i++) Mettre(128 + i, Palette.Menuiseries[i].rvb); palette.SetPixels32(teintes); palette.Apply(false, true);
        ctx.AddObjectToAsset("couleurs", couleurs); ctx.AddObjectToAsset("reliefs", reliefs); ctx.AddObjectToAsset("reglages", reglages); ctx.AddObjectToAsset("palette", palette); ctx.SetMainObject(couleurs);
    }

    private static float Lin(byte v) { float x = v / 255f; return x <= 0.04045f ? x / 12.92f : Mathf.Pow((x + 0.055f) / 1.055f, 2.4f); }
    private static Color32[] Plein(int t, Color32 c) { var l = new Color32[t * t]; for (int i = 0; i < l.Length; i++) l[i] = c; return l; }
    /// <summary>nom_couleur.jpg pour Poly Haven, M_Nom_BaseColor.jpg pour la bibliothèque de l'équipe.</summary>
    private static Color32[] Image(AssetImportContext ctx, Ligne l, int taille, string suite, string suiteBibliotheque, bool obligatoire)
    {
        string p = new[] { Sources + l.source + "_" + suite + ".jpg", Sources + l.source + "_" + suite + ".png", suiteBibliotheque == "" ? null : Sources + l.source + "_" + suiteBibliotheque + ".jpg" }.FirstOrDefault(x => x != null && File.Exists(x)); if (p == null) { if (obligatoire) ctx.LogImportWarning($"{l.nom} : image « {suite} » introuvable pour {l.source}"); return null; }
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); try
        {
            if (!t.LoadImage(File.ReadAllBytes(p))) return null; var q = t.GetPixels32(); int w = t.width; if (w == taille && t.height == taille) return q; if (t.height != w || w % taille != 0) { ctx.LogImportError($"{p} : {w}×{t.height}, il faut un carré multiple de {taille}"); return null; }
            int k = w / taille; var r = new Color32[taille * taille]; for (int y = 0; y < taille; y++) for (int x = 0; x < taille; x++) { int a = 0, b = 0, c = 0; for (int j = 0; j < k; j++) for (int i = 0; i < k; i++) { var s = q[(y * k + j) * w + x * k + i]; a += s.r; b += s.g; c += s.b; } r[y * taille + x] = new Color32((byte)(a / (k * k)), (byte)(b / (k * k)), (byte)(c / (k * k)), 255); } return r;
        }
        finally { DestroyImmediate(t); }
    }
    private static void Poser(Texture2DArray pile, int tranche, Color32[] p, int taille, int mips, bool lineaire)
    {
        var t = new Texture2D(taille, taille, TextureFormat.RGBA32, true, lineaire); t.SetPixels32(p); t.Apply(true); EditorUtility.CompressTexture(t, TextureFormat.BC7, UnityEditor.TextureCompressionQuality.Fast); var d = t.GetRawTextureData<byte>(); int o = 0;
        for (int m = 0; m < mips; m++) { pile.SetPixelData(d, m, tranche, o); int c = Mathf.Max(1, (taille >> m) + 3 >> 2); o += c * c * 16; }
        DestroyImmediate(t);
    }
}
