using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Les huit sons de ville de docs/LA_RUE_REAGIT.md, en objets prêts à poser dans un décor. Un objet déjà fabriqué n'est jamais modifié.</summary>
public static class FabriqueVille
{
    public const string Dossier = "Assets/Environment/SonsDeVille/";
    private const string Sons = "Assets/Audio/Ville/";
    private const JoursDeSemaine Ouvres = JoursDeSemaine.Tous & ~JoursDeSemaine.Dimanche;

    [MenuItem("Tunis Noir/Rue/Fabriquer les sons de ville")]
    public static string Tout()
    {
        Directory.CreateDirectory(Dossier);
        AssetDatabase.Refresh();
        int n = 0;
        n += Source("Café", "Cafe", 20f, 2.5f, 0.75f, new[] { new Vector2(6f, 12f), new Vector2(17f, 0.5f) }, pluie: 0.7f, match: 1.3f);
        n += Source("Souk", "Souk", 30f, 5f, 0.8f, new[] { new Vector2(8f, 17.5f) }, pluie: 0.5f);
        n += Source("Balcon", "Balcon", 25f, 3f, 0.7f, new[] { new Vector2(18.5f, 23.5f) }, chance: 0.4f, pluie: 0f);
        n += Source("Friture", "Friture", 12f, 1.5f, 0.6f, new[] { new Vector2(11.5f, 14.5f), new Vector2(18.5f, 22f) });
        n += Source("Appel à la prière", "Priere", 150f, 25f, 0.7f, null, prieres: true);
        n += Source("École", "Ecole", 40f, 6f, 0.7f, new[] { new Vector2(12f, 12.75f), new Vector2(17f, 17.75f) }, Ouvres, pluie: 0.4f);
        n += Source("Chantier", "Chantier", 60f, 7f, 0.75f, new[] { new Vector2(7.5f, 12f), new Vector2(13f, 17f) }, Ouvres, pluie: 0f);
        n += Source("Mer", "Mer", 80f, 12f, 0.8f, null, mer: true);
        SonsCourts();
        AssetDatabase.SaveAssets();
        return n + " sons de ville fabriqués";
    }

    private static void SonsCourts()
    {
        const string chemin = "Assets/Resources/Sons/Sons de rue.asset";
        var s = AssetDatabase.LoadAssetAtPath<SonsDeRue>(chemin);
        if (s == null) AssetDatabase.CreateAsset(s = ScriptableObject.CreateInstance<SonsDeRue>(), chemin);
        AudioClip[] Clips(string nom, int n) { var l = new AudioClip[n]; for (int i = 0; i < n; i++) l[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Sons}{nom}_{i + 1}.wav"); return l; }
        if (s.toque.fichiers.Length == 0) s.toque = new SonVarie { fichiers = Clips("Toque_vitre", 3), volume = 0.9f };
        EditorUtility.SetDirty(s);
    }

    private static int Source(string nom, string fichier, float portee, float pres, float volume, Vector2[] heures, JoursDeSemaine jours = JoursDeSemaine.Tous, float chance = 1f, float pluie = 1f, float match = 1f, bool prieres = false, bool mer = false)
    {
        string chemin = Dossier + nom + ".prefab", ogg = Sons + fichier + ".ogg";
        if (AssetImporter.GetAtPath(ogg) is AudioImporter i)
        {
            var r = i.defaultSampleSettings;
            if (r.loadType != AudioClipLoadType.CompressedInMemory || !i.forceToMono) { r.loadType = AudioClipLoadType.CompressedInMemory; r.compressionFormat = AudioCompressionFormat.Vorbis; r.quality = 0.5f; i.defaultSampleSettings = r; i.forceToMono = true; i.SaveAndReimport(); }
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(chemin) != null) return 0;
        var o = new GameObject(nom);
        var v = o.AddComponent<SourceVille>();
        v.Regler(AssetDatabase.LoadAssetAtPath<AudioClip>(ogg), portee, volume, heures, pres);
        var s = new SerializedObject(v);
        s.FindProperty("jours").intValue = (int)jours;
        s.FindProperty("chance").floatValue = chance;
        s.FindProperty("sousLaPluie").floatValue = pluie;
        s.FindProperty("soirDeMatch").floatValue = match;
        s.FindProperty("prieres").boolValue = prieres;
        s.FindProperty("suitLaMer").boolValue = mer;
        s.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(o, chemin);
        Object.DestroyImmediate(o);
        return 1;
    }
}
