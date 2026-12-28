using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Les plaques de rue provisoires : deux prefabs tout simples et l'image de tous les noms. Un prefab qui existe déjà n'est jamais refait : le travail fait dessus reste.
/// Les noms sont dessinés par Windows, qui sait attacher les lettres arabes. Seulement quand un nom change.
/// </summary>
public static class FabriquePanneaux
{
    public const string Dossier = "Assets/Ville/Panneaux/", Noms = Dossier + "Noms des rues.png", AuMur = Dossier + "Plaque au mur.prefab", SurPoteau = Dossier + "Plaque sur poteau.prefab";
    private const float Large = 0.80f, Haut = 0.32f, Hauteur = 2.7f;

    [MenuItem("Tunis Noir/Ville/Redessiner les plaques de rue")]
    private static void Menu() { RegistreLieux.Ecrire(); }

    public static (PlaqueDeRue mur, PlaqueDeRue poteau) Modeles()
    {
        Directory.CreateDirectory(Dossier); var nom = Matiere("Nom de rue", Color.white, 0.2f, true); var bleu = Matiere("Plaque", new Color(0.035f, 0.13f, 0.36f), 0.45f, false); var gris = Matiere("Poteau", new Color(0.33f, 0.34f, 0.35f), 0.35f, false);
        var image = AssetDatabase.LoadAssetAtPath<Texture2D>(Noms); if (image != null && nom.GetTexture("_BaseMap") != image) { nom.SetTexture("_BaseMap", image); EditorUtility.SetDirty(nom); }
        return (Prefab(AuMur, r => { Boite(r, new Vector3(Large, Haut, 0.02f), 0f, bleu); return (new[] { Rectangle(r, 0f, 0.014f, nom, false) }, null); }),
            Prefab(SurPoteau, r =>
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder); p.name = "Poteau"; p.transform.SetParent(r, false); p.transform.localPosition = Vector3.up * 1.46f; p.transform.localScale = new Vector3(0.05f, 1.46f, 0.05f); p.GetComponent<MeshRenderer>().sharedMaterial = gris;
                Boite(r, new Vector3(Large, Haut, 0.064f), Hauteur, bleu); return (new[] { Rectangle(r, Hauteur, 0.036f, nom, false), Rectangle(r, Hauteur, 0.036f, nom, true) }, p);
            }));
    }
    private static PlaqueDeRue Prefab(string chemin, Func<Transform, (MeshFilter[], GameObject)> faire)
    {
        var deja = AssetDatabase.LoadAssetAtPath<PlaqueDeRue>(chemin); if (deja != null) return deja;
        var o = new GameObject(Path.GetFileNameWithoutExtension(chemin)); try { var (noms, pied) = faire(o.transform); o.AddComponent<PlaqueDeRue>().Relier(noms, pied); return PrefabUtility.SaveAsPrefabAsset(o, chemin).GetComponent<PlaqueDeRue>(); } finally { UnityEngine.Object.DestroyImmediate(o); }
    }
    private static void Boite(Transform r, Vector3 taille, float y, Material m) { var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = "Modele"; UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>()); o.transform.SetParent(r, false); o.transform.localPosition = Vector3.up * y; o.transform.localScale = taille; var q = o.GetComponent<MeshRenderer>(); q.sharedMaterial = m; if (taille.z < 0.03f) q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
    private static MeshFilter Rectangle(Transform r, float y, float avant, Material m, bool derriere)
    {
        const string exemple = Dossier + "Nom exemple.asset"; var maille = AssetDatabase.LoadAssetAtPath<Mesh>(exemple); if (maille == null) { maille = PanneauxVille.Nom(0); maille.hideFlags = HideFlags.None; maille.name = "Nom exemple"; AssetDatabase.CreateAsset(maille, exemple); }
        var o = new GameObject(derriere ? "Nom derriere" : "Nom"); o.transform.SetParent(r, false); o.transform.localPosition = new Vector3(0f, y, derriere ? -avant : avant); o.transform.localRotation = Quaternion.Euler(0f, derriere ? 180f : 0f, 0f); var f = o.AddComponent<MeshFilter>(); f.sharedMesh = maille; var q = o.AddComponent<MeshRenderer>(); q.sharedMaterial = m; q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return f;
    }
    private static Material Matiere(string nom, Color couleur, float lisse, bool transparente)
    {
        string p = Dossier + nom + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m != null) return m; m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = nom }; m.SetColor("_BaseColor", couleur); m.SetFloat("_Smoothness", lisse);
        if (transparente) { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_BlendModePreserveSpecular", 0f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 10f); m.SetFloat("_ZWrite", 0f); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false); }
        AssetDatabase.CreateAsset(m, p); return m;
    }

    /// <summary>L'image de tous les noms, lettres blanches sur fond transparent. Rend faux si elle n'a pas pu être faite.</summary>
    public static bool Dessiner(RueVille[] rues)
    {
        const int cases = PanneauxVille.Colonnes * (PanneauxVille.Image / PanneauxVille.CaseY); if (rues.Length > cases) { Debug.LogError($"{rues.Length} rues pour {cases} cases : agrandir l'image des noms (PanneauxVille)."); return false; }
        string liste = string.Join("\n", rues.Select(r => r.nom + "\t" + r.nomArabe)), marque = "noms " + Hash128.Compute(liste + Dessin); var import = AssetImporter.GetAtPath(Noms) as TextureImporter; if (import != null && import.userData == marque && File.Exists(Noms)) return true;
        if (Application.platform != RuntimePlatform.WindowsEditor) { Debug.LogError("Les plaques de rue se redessinent sur Windows seulement."); return false; }
        Directory.CreateDirectory(Dossier); string travail = Path.GetFullPath("Temp/plaques").Replace('\\', '/'); File.WriteAllText(travail + ".txt", liste, new UTF8Encoding(false)); File.WriteAllText(travail + ".ps1", Dessin, new UTF8Encoding(true));
        var info = new System.Diagnostics.ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{travail}.ps1\" \"{travail}.txt\" \"{Path.GetFullPath(Noms)}\" {PanneauxVille.Colonnes} {PanneauxVille.CaseX} {PanneauxVille.CaseY} {PanneauxVille.Image}") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        using (var p = System.Diagnostics.Process.Start(info)) { string erreurs = p.StandardError.ReadToEnd(); if (!p.WaitForExit(60000) || p.ExitCode != 0 || erreurs != "") { Debug.LogError("Les plaques de rue n'ont pas pu être dessinées : " + erreurs); return false; } }
        AssetDatabase.ImportAsset(Noms, ImportAssetOptions.ForceUpdate); import = (TextureImporter)AssetImporter.GetAtPath(Noms); import.textureType = TextureImporterType.Default; import.sRGBTexture = true; import.alphaSource = TextureImporterAlphaSource.FromInput; import.alphaIsTransparency = true; import.mipmapEnabled = true; import.wrapMode = TextureWrapMode.Clamp; import.anisoLevel = 8; import.maxTextureSize = PanneauxVille.Image; import.textureCompression = TextureImporterCompression.CompressedHQ; import.userData = marque; import.SaveAndReimport(); return true;
    }
    /// <summary>L'arabe en haut, le français en bas, chacun rétréci s'il est trop long pour la plaque.</summary>
    private const string Dessin = @"param($liste, $image, [int]$colonnes, [int]$cx, [int]$cy, [int]$cote)
$ErrorActionPreference = 'Stop'; Add-Type -AssemblyName System.Drawing
$b = New-Object Drawing.Bitmap $cote, $cote, ([Drawing.Imaging.PixelFormat]::Format32bppArgb); $g = [Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::FromArgb(0, 255, 255, 255)); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
$police = New-Object Drawing.FontFamily 'Arial'; $blanc = New-Object Drawing.SolidBrush ([Drawing.Color]::White)
function Ecrire($texte, [single]$corps, [single]$x, [single]$y, [single]$l, [single]$h, $arabe) {
  $f = New-Object Drawing.StringFormat ([Drawing.StringFormat]::GenericTypographic); if ($arabe) { $f.FormatFlags = $f.FormatFlags -bor [Drawing.StringFormatFlags]::DirectionRightToLeft }
  $t = New-Object Drawing.Drawing2D.GraphicsPath; $t.AddString($texte, $police, [int][Drawing.FontStyle]::Bold, $corps, (New-Object Drawing.PointF 0, 0), $f); $r = $t.GetBounds(); if ($r.Width -le 0) { throw ""rien a dessiner : $texte"" }
  $k = [Math]::Min([double]1, [Math]::Min([double]($l / $r.Width), [double]($h / $r.Height))); $m = New-Object Drawing.Drawing2D.Matrix; $m.Translate($x + $l / 2, $y + $h / 2); $m.Scale($k, $k); $m.Translate(-($r.X + $r.Width / 2), -($r.Y + $r.Height / 2)); $t.Transform($m); $g.FillPath($blanc, $t); $t.Dispose(); $m.Dispose(); $f.Dispose()
}
$n = 0; foreach ($ligne in [IO.File]::ReadAllLines($liste, [Text.Encoding]::UTF8)) { $d = $ligne.Split([char]9); $x = ($n % $colonnes) * $cx; $y = [Math]::Floor($n / $colonnes) * $cy; Ecrire $d[1] 66 ($x + 12) ($y + 10) ($cx - 24) 72 $true; Ecrire $d[0] 42 ($x + 12) ($y + 95) ($cx - 24) 46 $false; $n++ }
$g.Dispose(); $b.Save($image, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()";
}
