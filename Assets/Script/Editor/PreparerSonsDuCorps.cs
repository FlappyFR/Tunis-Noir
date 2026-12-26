using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Remplit Assets/Resources/Reglages/SonsDuCorps.asset avec les fichiers de Assets/Audio/Corps. Ne touche pas aux emplacements déjà réglés.</summary>
public static class PreparerSonsDuCorps
{
    private const string Dossier = "Assets/Audio/Corps", Fiche = "Assets/Resources/Reglages/SonsDuCorps.asset";

    [MenuItem("Tunis Noir/Personnage/Préparer les sons du corps", priority = 45)]
    public static void Preparer()
    {
        foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[] { Dossier }))
        {
            var i = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g));
            bool longue = new FileInfo(i.assetPath).Length > 400000;
            var r = i.defaultSampleSettings;
            var type = longue ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            var format = longue ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            if (i.forceToMono && r.loadType == type && r.compressionFormat == format) continue;
            i.forceToMono = true;
            r.loadType = type; r.compressionFormat = format; r.quality = 0.7f;
            i.defaultSampleSettings = r;
            i.SaveAndReimport();
        }
        var s = AssetDatabase.LoadAssetAtPath<SonsDuCorps>(Fiche);
        if (s == null) { s = ScriptableObject.CreateInstance<SonsDuCorps>(); AssetDatabase.CreateAsset(s, Fiche); }
        AudioClip[] Trouver(string nom) => AssetDatabase.FindAssets("t:AudioClip", new[] { Dossier }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => { string n = Path.GetFileNameWithoutExtension(p); return n == nom || (n.StartsWith(nom + "_") && n.Substring(nom.Length + 1).All(char.IsDigit)); })
            .OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
        void Son(SonVarie son, string nom, float volume, float variation = 0.05f)
        {
            if (son.fichiers != null && son.fichiers.Any(f => f != null)) return;
            (son.fichiers, son.volume, son.variation) = (Trouver(nom), volume, variation);
        }
        Son(s.grosseEclaboussure, "Eau_grosse", 1f);
        Son(s.petiteEclaboussure, "Eau_petite", 0.7f, 0.1f);
        Son(s.brassee, "Eau_brasse", 0.45f, 0.08f);
        Son(s.pasDansLEau, "Eau_pas", 0.5f, 0.1f);
        Son(s.bulles, "Bulles", 0.5f, 0.12f);
        Son(s.goutte, "Goutte", 0.25f, 0.12f);
        Son(s.coeur, "Coeur", 0.9f, 0.01f);
        Son(s.toux, "Toux", 0.8f, 0.03f);
        Son(s.inspiration, "Inspire", 0.8f, 0.03f);
        Son(s.poignee, "Porte_poignee", 0.5f);
        Son(s.porteFerme, "Porte_ferme", 0.75f);
        Son(s.porteVerrouillee, "Porte_verrou", 0.6f);
        Son(s.porteChoc, "Porte_choc", 1f);
        Son(s.porteGrince, "Porte_grince", 0.25f, 0.08f);
        Son(s.pasMarche, "Pas_marche", 0.35f, 0.06f);
        Son(s.pasCourse, "Pas_course", 0.6f, 0.06f);
        Son(s.impactCorps, "Impact_corps", 0.75f, 0.07f);
        Son(s.impactArme, "Impact_arme", 0.8f, 0.07f);
        Son(s.corpsTombe, "Corps_tombe", 0.8f, 0.05f);
        Son(s.criBref, "Cri_bref", 0.55f, 0.03f);
        Son(s.criAh, "Cri_ah", 0.6f, 0.03f);
        Son(s.criFort, "Cri_fort", 0.85f, 0.03f);
        Son(s.gemissement, "Gemit", 0.4f, 0.04f);
        if (s.sousLEau == null) s.sousLEau = Trouver("Sous_l_eau").FirstOrDefault();
        if (s.essouffle == null) s.essouffle = Trouver("Essouffle").FirstOrDefault();
        EditorUtility.SetDirty(s);
        AssetDatabase.SaveAssets();
    }
}
