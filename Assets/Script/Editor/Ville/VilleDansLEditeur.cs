using UnityEditor;
using UnityEngine;

/// <summary>Montre aussi la ville dans la fenêtre de scène, sans lancer le jeu.</summary>
[InitializeOnLoad]
public static class VilleDansLEditeur
{
    static VilleDansLEditeur() { ChargeurVille.SansJouer = c => AssetDatabase.LoadAssetAtPath<CarreVille>(VilleCalculee.Fiches + CarreVille.Nom(c) + ".carre"); EditorApplication.update += Suivre; EditorApplication.playModeStateChanged += e => { if (e == PlayModeStateChange.ExitingEditMode && AffichageVille.Active != null) AffichageVille.Active.Vider(); }; }
    private static void Suivre()
    {
        var a = AffichageVille.Active; if (a == null || Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer) return; var v = SceneView.lastActiveSceneView; if (v == null || v.camera == null) return;
        NuitDeVille.Regler(12f); a.Suivre(v.camera.transform.position, (float)EditorApplication.timeSinceStartup, 0.016f, false);
    }
}
