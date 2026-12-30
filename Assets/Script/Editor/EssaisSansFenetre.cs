using System.IO;
using UnityEditor;

/// <summary>Lance des essais sans fenêtre, son coupé, puis rend le réglage du son et ferme Unity. -essais "Groupe,Nom" ou -essais tout.</summary>
public static class EssaisSansFenetre
{
    private const string Cle = "TunisNoir.SansFenetre", Son = "TunisNoir.SansFenetre.Son";
    public static void Lancer()
    {
        var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-essais"); if (i < 0 || i + 1 >= a.Length) { EditorApplication.Exit(2); return; }
        if (File.Exists("Logs/Essais.txt")) File.Delete("Logs/Essais.txt");
        SessionState.SetBool(Son, EditorUtility.audioMasterMute); EditorUtility.audioMasterMute = true; SessionState.SetBool(Cle, true);
        SessionState.SetString("TunisNoir.Essais.Filtre", "=" + (a[i + 1] == "tout" ? "" : a[i + 1])); SessionState.SetBool("TunisNoir.Essais.Quitter", true); EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]
    private static void Ecouter() => EditorApplication.playModeStateChanged += e =>
    {
        if (e != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Cle, false)) return;
        SessionState.EraseBool(Cle); EditorUtility.audioMasterMute = SessionState.GetBool(Son, false); EditorApplication.Exit(File.Exists("Logs/Essais.txt") ? 0 : 3);
    };
}
