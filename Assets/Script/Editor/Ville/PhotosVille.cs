using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TunisNoir.Ville;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>Photographie chaque rue, de face et depuis le trottoir, à 1,60 m de haut (docs/BATIMENTS.md, partie 16). Pour relire son travail avec les yeux.</summary>
public static class PhotosVille
{
    /// <summary>Hors de Git : ces images se refont. Les dix de la validation sont choisies à part.</summary>
    public const string Dossier = "Logs/Ville/";
    public static Camera Appareil() { var o = new GameObject("Appareil photo") { hideFlags = HideFlags.HideAndDontSave }; var c = o.AddComponent<Camera>(); c.enabled = false; c.farClipPlane = Horizon.Portee; c.GetUniversalAdditionalCameraData().renderPostProcessing = true; DynamicGI.UpdateEnvironment(); c.nearClipPlane = 0.1f; c.fieldOfView = 60f; c.allowHDR = true; return c; }

    /// <summary>Attend que tout soit en place, puis prend la photo.</summary>
    public static void Photo(Camera c, string chemin, int l = 1600, int h = 900, float heure = 12f)
    {
        var a = AffichageVille.Active; if (a != null) { NuitDeVille.Regler(heure); a.Suivre(c.transform.position, 0f, 0f, true); a.Suivre(c.transform.position, 1f, 0f, true); } if (Horizon.Actif != null) { Horizon.Actif.Suivre(c.transform.position); Horizon.Actif.Regler(Time.realtimeSinceStartup); }
        var rt = RenderTexture.GetTemporary(l, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var avant = RenderTexture.active; c.aspect = (float)l / h; c.targetTexture = rt; c.Render(); RenderTexture.active = rt; var t = new Texture2D(l, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, l, h), 0, 0); RenderTexture.active = avant; c.targetTexture = null; RenderTexture.ReleaseTemporary(rt); Directory.CreateDirectory(Path.GetDirectoryName(chemin)); File.WriteAllBytes(chemin, t.EncodeToJPG(90)); UnityEngine.Object.DestroyImmediate(t);
    }

    [MenuItem("Tunis Noir/Ville/Photos de la zone de test")]
    public static void ZoneDeTest() => Debug.Log(Rues(GenerateurVille.ZoneDeTest) + " photos dans " + Dossier);

    public static int Rues(Rect zone, Func<string, bool> laquelle = null)
    {
        var plan = VilleCalculee.Plan(); var sol = VilleCalculee.Sol(); var c = Appareil(); int n = 0; try
        {
            foreach (var rue in plan.voies.Where(v => !string.IsNullOrEmpty(v.nom) && v.ligne.Any(p => zone.Contains(new Vector2((float)p.x, (float)p.z)))).GroupBy(v => v.nom).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                if (laquelle != null && !laquelle(rue.Key)) continue; string nom = string.Concat(rue.Key.Select(x => char.IsLetterOrDigit(x) ? x : '_')); int k = 0; foreach (var v in rue) foreach (var (p, d) in Reperes(v.ligne, 45))
                    {
                        if (!zone.Contains(new Vector2((float)p.x, (float)p.z))) continue; k++; float y = (float)sol.Hauteur(p); foreach (int cote in new[] { 1, -1 })
                        {
                            // De face : une vue sans perspective, large de 48 m. L'appareil est au milieu de la rue, pour ne pas voir les maisons d'en face
                            P2 r = d.Droite * cote; c.orthographic = true; c.orthographicSize = 9f; c.nearClipPlane = -0.5f; c.transform.SetPositionAndRotation(new Vector3((float)p.x, y + 8.2f, (float)p.z), Quaternion.LookRotation(new Vector3((float)r.x, 0f, (float)r.z))); Photo(c, $"{Dossier}{nom}/face_{k:00}_{(cote > 0 ? "droite" : "gauche")}.jpg", 1920, 720); n++;
                        }
                        c.orthographic = false; c.nearClipPlane = 0.1f; P2 t = p + d.Droite * (v.chaussee * 0.5 + 0.9); c.transform.SetPositionAndRotation(new Vector3((float)t.x, (float)sol.Hauteur(t) + 1.6f, (float)t.z), Quaternion.LookRotation(new Vector3((float)d.x, 0.06f, (float)d.z))); Photo(c, $"{Dossier}{nom}/trottoir_{k:00}.jpg"); n++;
                    }
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(c.gameObject); }
        return n;
    }
    private static IEnumerable<(P2 p, P2 d)> Reperes(List<P2> l, double pas) { double reste = pas * 0.5; for (int i = 1; i < l.Count; i++) { P2 d = l[i] - l[i - 1]; double n = d.Longueur; if (n < 0.01) continue; d = d.Unite; while (reste < n) { yield return (l[i - 1] + d * reste, d); reste += pas; } reste -= n; } }
}
