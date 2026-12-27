using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Prépare tout ce que le téléphone lit : les quatorze fiches d'application, les polices, les fonds d'écran et le moteur de rendu de l'écran
/// (menu Tunis Noir > Téléphone). Peut être relancé sans danger : les fiches déjà là gardent ce que l'équipe y a changé.
/// </summary>
public static class FabriqueApplications
{
    private const string Fiches = "Assets/Resources/Telephone/Applications", Interface = "Assets/Interface/Telephone";

    // clé, nom, icône, couleur, classe, fixe en bas, en conduisant, réseau
    private static readonly (string cle, string nom, string icone, int couleur, string ecran, bool fixe, bool conduite, bool reseau)[] Toutes =
    {
        ("taxi", "Taxi", "e559", 0xD9A21B, "ApplicationTaxi", false, false, true),
        ("livraison", "Livraison", "ea72", 0xC9552B, "ApplicationLivraison", false, false, true),
        ("banque", "Banque", "e84f", 0x23684E, "ApplicationBanque", false, false, true),
        ("meteo", "Météo", "e430", 0x3B8FC4, "ApplicationMeteo", false, false, false),
        ("reveil", "Réveil", "e855", 0x5A4A93, "ApplicationReveil", false, false, false),
        ("lampe", "Lampe", "f00b", 0x5C636E, "ApplicationLampe", false, false, false),
        ("chut", "Chut", "e8f5", 0x15181E, "ApplicationChut", false, false, true),
        ("horoscope", "Horoscope", "e65f", 0x8C2F62, "ApplicationHoroscope", false, false, false),
        ("klaxon", "Klaxon", "ef49", 0xC23B2C, "ApplicationKlaxon", false, false, false),
        ("reglages", "Réglages", "e8b8", 0x474E5A, "ApplicationReglages", false, false, false),
        ("telephone", "Téléphone", "e0b0", 0x3C8B4B, "ApplicationAppels", true, true, true),
        ("messages", "Messages", "e0b7", 0x1F63A8, "ApplicationMessages", true, false, true),
        ("photos", "Photos", "e412", 0x9A4B2A, "ApplicationPhotos", true, false, false),
        ("voitures", "Voitures", "e531", 0x1F7C7A, "ApplicationVoitures", true, false, true),
    };

    [MenuItem("Tunis Noir/Téléphone/Préparer les applications")]
    public static string Preparer()
    {
        Directory.CreateDirectory(Fiches);
        AssetDatabase.Refresh();
        for (int i = 0; i < Toutes.Length; i++)
        {
            var t = Toutes[i];
            string chemin = $"{Fiches}/{t.cle}.asset";
            if (AssetDatabase.LoadAssetAtPath<FicheApplication>(chemin) != null) continue;
            var f = ScriptableObject.CreateInstance<FicheApplication>();
            (f.cle, f.nom, f.icone, f.couleur, f.ecran, f.fixe, f.enConduisant, f.reseau, f.ordre) = (t.cle, t.nom, t.icone, ThemeTelephone.Hexa(t.couleur), t.ecran, t.fixe, t.conduite, t.reseau, (i + 1) * 10);
            AssetDatabase.CreateAsset(f, chemin);
        }

        var r = Resources.Load<ReglagesTelephone>("Reglages/ReglagesTelephone");
        r.polices = new[] { "Barlow-Light", "Barlow-Regular", "Barlow-Medium", "Barlow-SemiBold" }.Select(n => AssetDatabase.LoadAssetAtPath<Font>($"{Interface}/Polices/{n}.ttf")).ToArray();
        r.icones = AssetDatabase.LoadAssetAtPath<Font>($"{Interface}/Polices/MaterialIconsRound-Regular.otf");
        string matiere = Interface + "/ImageOpaque.mat";
        r.imageOpaque = AssetDatabase.LoadAssetAtPath<Material>(matiere);
        if (r.imageOpaque == null) AssetDatabase.CreateAsset(r.imageOpaque = new Material(Shader.Find("Tunis Noir/Image opaque")), matiere);
        r.fonds = AssetDatabase.FindAssets("t:Texture2D", new[] { Interface + "/Fonds" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(c => c).Select(c =>
        {
            var im = (TextureImporter)AssetImporter.GetAtPath(c);
            if (im.maxTextureSize != 4096 || im.npotScale != TextureImporterNPOTScale.None || im.wrapMode != TextureWrapMode.Clamp)
            {
                (im.maxTextureSize, im.npotScale, im.wrapMode, im.mipmapEnabled, im.textureCompression) = (4096, TextureImporterNPOTScale.None, TextureWrapMode.Clamp, true, TextureImporterCompression.CompressedHQ);
                im.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(c);
        }).ToArray();
        AudioClip Son(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Telephone/{n}.ogg");
        r.sonneries = new[] { ("Mélodie", "sonnerie_1_melodie"), ("Pressée", "sonnerie_2_pressee"), ("Grave", "sonnerie_3_grave"), ("Oiseau", "sonnerie_4_oiseau"), ("Ancien téléphone", "sonnerie_5_ancienne") }
            .Select(s => new ReglagesTelephone.SonnerieFournie { nom = s.Item1, son = Son(s.Item2) }).ToArray();
        (r.vibreurPoche, r.vibreurMain, r.sonne, r.occupe, r.fini, r.photo) = (Son("vibreur_poche"), Son("vibreur_main"), Son("appel_sonne"), Son("appel_occupe"), Son("appel_fini"), Son("photo"));
        (r.envoye, r.recu, r.verrou, r.deverrou, r.alarme, r.paiement) = (Son("message_envoye"), Son("message_recu"), Son("verrouillage"), Son("deverrouillage"), Son("alarme"), Son("paiement"));
        (r.klaxon, r.klaxonDerriere, r.klaxonAuLoin, r.klaxonDevant) = (Son("klaxon_joueur"), Son("klaxon_derriere"), Son("klaxon_au_loin"), Son("klaxon_devant"));
        r.claquettes = new SonVarie { fichiers = new[] { Son("claquette_1"), Son("claquette_2"), Son("claquette_3") }, volume = 0.7f, variation = 0.06f };
        EditorUtility.SetDirty(r);
        string rendu = MoteurDeRendu();
        AssetDatabase.SaveAssets();
        return $"{Toutes.Length} applications, {r.polices.Count(p => p != null)} polices, icônes {(r.icones != null ? "oui" : "NON")}, {r.fonds.Length} fonds, {r.sonneries.Count(s => s.son != null)} sonneries, {rendu}";
    }

    // Un moteur sans aucun effet, ajouté à la fin de la liste : les autres caméras ne changent pas
    private static string MoteurDeRendu()
    {
        const string chemin = "Assets/Settings/Telephone_Renderer.asset";
        var rendu = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(chemin);
        if (rendu == null)
        {
            var modele = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/Mobile_Renderer.asset");
            if (modele == null) return "moteur de rendu : modèle absent";
            rendu = Object.Instantiate(modele);
            rendu.name = "Telephone_Renderer";
            rendu.rendererFeatures.Clear();
            AssetDatabase.CreateAsset(rendu, chemin);
        }
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" }))
        {
            var so = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid)));
            var liste = so.FindProperty("m_RendererDataList");
            bool la = false;
            for (int i = 0; i < liste.arraySize; i++) la |= liste.GetArrayElementAtIndex(i).objectReferenceValue == rendu;
            if (la) continue;
            liste.arraySize++;
            liste.GetArrayElementAtIndex(liste.arraySize - 1).objectReferenceValue = rendu;
            so.ApplyModifiedPropertiesWithoutUndo();
            n++;
        }
        return $"moteur de rendu ajouté à {n} réglage(s)";
    }
}
