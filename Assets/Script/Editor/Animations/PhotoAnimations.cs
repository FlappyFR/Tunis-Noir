using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;

/// <summary>Planche de photos d'un ou plusieurs gestes sur le modèle du joueur, sans toucher à la scène ouverte.</summary>
public static class PhotoAnimations
{
    /// <summary>Une ligne par geste, « colonnes » images réparties sur sa durée. azimut : 90 = profil droit, 0 = face.</summary>
    public static string Planche(string sortie, IList<CatalogueAnimations.Mouvement> gestes, int colonnes = 8, float azimut = 60f, int cote = 200, bool suivre = true)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var animator = MesureAnimations.Mannequin();
        var rt = new RenderTexture(cote, cote, 24) { antiAliasing = 4 };
        var planche = new Texture2D(cote * colonnes, cote * gestes.Count, TextureFormat.RGB24, false);
        try
        {
            EditorSceneManager.MoveGameObjectToScene(animator.gameObject, scene);
            // La peau n'est calculée qu'une fois par image de l'éditeur : on la fige soi-même avant chaque photo
            var peaux = new List<(SkinnedMeshRenderer peau, Mesh fige, Transform copie)>();
            foreach (var s in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var o = new GameObject(s.name) { hideFlags = HideFlags.HideAndDontSave };
                EditorSceneManager.MoveGameObjectToScene(o, scene);
                var fige = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                o.AddComponent<MeshFilter>().sharedMesh = fige;
                o.AddComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                peaux.Add((s, fige, o.transform));
                s.enabled = false;
            }
            var sol = GameObject.CreatePrimitive(PrimitiveType.Plane); sol.hideFlags = HideFlags.HideAndDontSave; EditorSceneManager.MoveGameObjectToScene(sol, scene);
            var gris = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.47f, 0.5f) }; sol.GetComponent<Renderer>().sharedMaterial = gris;
            var lumiere = new GameObject("Soleil") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>(); lumiere.type = LightType.Directional; lumiere.intensity = 1.6f; lumiere.shadows = LightShadows.Soft;
            lumiere.transform.rotation = Quaternion.Euler(50f, 200f + azimut, 0f); EditorSceneManager.MoveGameObjectToScene(lumiere.gameObject, scene);
            var cam = new GameObject("Oeil") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>(); EditorSceneManager.MoveGameObjectToScene(cam.gameObject, scene);
            cam.scene = scene; cam.targetTexture = rt; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.75f, 0.8f, 0.86f); cam.fieldOfView = 24f; cam.enabled = false;
            for (int l = 0; l < gestes.Count; l++)
            {
                var m = gestes[l];
                if (m == null || m.clip == null) continue;
                var g = MesureAnimations.Graphe(animator, m.clip, out var p);
                for (int c = 0; c < colonnes; c++)
                {
                    float t = m.clip.length * (m.mesures.boucle ? c / (float)colonnes : c / (colonnes - 1f));
                    p.SetTime(Mathf.Min(t, m.clip.length - 0.0001f));
                    g.Evaluate(0f);
                    float cap = m.mesures.Cap(t);
                    animator.transform.SetPositionAndRotation(suivre ? Vector3.zero : m.mesures.Chemin(t), Quaternion.Euler(0f, cap, 0f));
                    foreach (var (peau, fige, copie) in peaux) { peau.BakeMesh(fige, true); copie.SetPositionAndRotation(peau.transform.position, peau.transform.rotation); }
                    Quaternion q = Quaternion.Euler(8f, azimut + 180f, 0f);
                    cam.transform.SetPositionAndRotation(new Vector3(0f, 0.95f, 0f) - q * Vector3.forward * 5f, q);
                    cam.Render();
                    RenderTexture.active = rt;
                    planche.ReadPixels(new Rect(0, 0, cote, cote), c * cote, (gestes.Count - 1 - l) * cote);
                }
                g.Destroy();
            }
            RenderTexture.active = null;
            planche.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(sortie));
            File.WriteAllBytes(sortie, planche.EncodeToJPG(85));
            Object.DestroyImmediate(gris);
            foreach (var (_, fige, _) in peaux) Object.DestroyImmediate(fige);
        }
        finally
        {
            Object.DestroyImmediate(animator.gameObject);
            Object.DestroyImmediate(planche);
            rt.Release(); Object.DestroyImmediate(rt);
            EditorSceneManager.ClosePreviewScene(scene);
        }
        return sortie;
    }
}
