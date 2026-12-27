using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Fabrique le mixeur du jeu et la fiche du moteur. Unity ne donne pas ces outils aux scripts : on passe par ceux de son éditeur.
/// Menu « Tunis Noir/Voiture ». Le mixeur n'est créé que s'il n'existe pas : ce qui a été réglé à la main est gardé.
/// </summary>
public static class PreparerLeMixeur
{
    private const string Chemin = "Assets/Resources/Sons/Mixeur.mixer", Fiche = "Assets/Resources/Sons/Moteur 4 cylindres.asset", Dossier = "Assets/Audio/Moteur/";
    private const BindingFlags Tout = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Assembly Editeur = typeof(EditorWindow).Assembly;
    private static Type T(string n) => Editeur.GetType("UnityEditor.Audio." + n, true);

    private static object Appel(object o, string nom, params object[] a)
    {
        var m = o.GetType().GetMethods(Tout).First(x => x.Name == nom && x.GetParameters().Length == a.Length);
        return m.Invoke(o, a);
    }

    [MenuItem("Tunis Noir/Voiture/Créer le mixeur")]
    public static void Mixeur()
    {
        if (AssetDatabase.LoadAssetAtPath<AudioMixer>(Chemin) != null) { Debug.Log("[Mixeur] existe déjà"); return; }
        var tc = T("AudioMixerController"); var tg = T("AudioMixerGroupController"); var te = T("AudioMixerEffectController");
        object c = tc.GetMethod("CreateMixerControllerAtPath", Tout).Invoke(null, new object[] { Chemin });
        object maitre = tc.GetProperty("masterGroup", Tout).GetValue(c), photo = tc.GetProperty("TargetSnapshot", Tout).GetValue(c);

        object Groupe(string nom, object parent)
        {
            object g = Appel(c, "CreateNewGroup", nom, false);
            Appel(c, "AddChildToParent", g, parent);
            return g;
        }
        object Effet(object g, string nom)
        {
            object e = Activator.CreateInstance(te, Tout, null, new object[] { nom }, null);
            AssetDatabase.AddObjectToAsset((UnityEngine.Object)e, (UnityEngine.Object)c);
            ((UnityEngine.Object)e).hideFlags = HideFlags.HideInHierarchy;
            Appel(e, "PreallocateGUIDs");
            var l = (Array)tg.GetProperty("effects", Tout).GetValue(g);
            Appel(g, "InsertEffect", e, l.Length);
            return e;
        }
        void Regler(object e, string p, float v) => te.GetMethod("SetValueForParameter", Tout).Invoke(e, new[] { c, photo, p, v });
        void Exposer(object g, object e, GUID id, string nom)
        {
            object chemin = e == null ? Activator.CreateInstance(T("AudioGroupParameterPath"), Tout, null, new[] { g, (object)id }, null)
                                      : Activator.CreateInstance(T("AudioEffectParameterPath"), Tout, null, new[] { g, e, (object)id }, null);
            Appel(c, "AddExposedParameter", chemin);
            var prop = tc.GetProperty("exposedParameters", Tout);
            var l = (Array)prop.GetValue(c);
            for (int i = 0; i < l.Length; i++)
            {
                object x = l.GetValue(i);
                if (!((GUID)x.GetType().GetField("guid", Tout).GetValue(x)).Equals(id)) continue;
                x.GetType().GetField("name", Tout).SetValue(x, nom);
                l.SetValue(x, i);
            }
            prop.SetValue(c, l);
        }

        // Le dernier gardien : rien ne dépasse, même un accident avec la radio à fond
        object limite = Effet(maitre, "Compressor");
        Regler(limite, "Threshold", -7f); Regler(limite, "Attack", 2f); Regler(limite, "Release", 120f); Regler(limite, "Make up gain", 0f);

        object dehors = Groupe("Dehors", maitre);
        object rue = Effet(dehors, "SFX Reverb");
        Regler(rue, "Dry Level", 0f); Regler(rue, "Room", -10000f); Regler(rue, "Room HF", -900f); Regler(rue, "Decay Time", 0.55f); Regler(rue, "Decay HF Ratio", 0.6f);
        Regler(rue, "Reflections", -300f); Regler(rue, "Reflect Delay", 0.012f); Regler(rue, "Reverb", 0f); Regler(rue, "Reverb Delay", 0.02f);
        Exposer(dehors, rue, (GUID)Appel(rue, "GetGUIDForParameter", "Room"), "Resonance");
        Exposer(dehors, rue, (GUID)Appel(rue, "GetGUIDForParameter", "Decay Time"), "Duree");
        object cabine = Groupe("Habitacle", dehors);
        object vitre = Effet(cabine, "Lowpass Simple");
        Regler(vitre, "Cutoff freq", 22000f);
        Exposer(cabine, vitre, (GUID)Appel(vitre, "GetGUIDForParameter", "Cutoff freq"), "Etouffe");

        foreach (RangSon r in Enum.GetValues(typeof(RangSon)))
        {
            object g = Groupe(r.ToString(), r == RangSon.Chocs ? dehors : r == RangSon.Pneus || r == RangSon.Moteur || r == RangSon.Vent ? cabine : maitre);
            Exposer(g, null, (GUID)Appel(g, "GetGUIDForVolume"), "Volume " + r);
        }
        // La fenêtre du mixeur montre tous les groupes
        var remettre = tc.GetMethod("SanitizeGroupViews", Tout);
        if (remettre != null) remettre.Invoke(c, null);
        EditorUtility.SetDirty((UnityEngine.Object)c);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(Chemin, ImportAssetOptions.ForceUpdate);
        Debug.Log("[Mixeur] créé");
    }

    [MenuItem("Tunis Noir/Voiture/Préparer les réglages de la voiture")]
    public static void Reglages()
    {
        T Trouver<T>(string chemin) where T : ScriptableObject
        {
            var x = AssetDatabase.LoadAssetAtPath<T>(chemin);
            if (x == null) AssetDatabase.CreateAsset(x = ScriptableObject.CreateInstance<T>(), chemin);
            return x;
        }
        var v = Trouver<ReglagesVitesse>("Assets/Resources/Reglages/ReglagesVitesse.asset");
        AudioClip Air(string n) { string f = "Assets/Audio/Vent/" + n + ".wav"; Brut(f); return AssetDatabase.LoadAssetAtPath<AudioClip>(f); }
        v.vent = Air("Vent_voiture"); v.souffleDuMur = Air("Vent_mur");
        v.passagesDePoteau = new[] { Air("Passage_poteau_1"), Air("Passage_poteau_2"), Air("Passage_poteau_3"), Air("Passage_poteau_4") };
        v.passagesDeVoiture = new[] { Air("Passage_voiture_1"), Air("Passage_voiture_2"), Air("Passage_voiture_3") };
        EditorUtility.SetDirty(v);
        var r = Trouver<ReglagesVieVoiture>("Assets/Resources/Reglages/ReglagesVieVoiture.asset");
        AudioClip Pneu(string n) { string f = "Assets/Audio/Pneus/" + n + ".wav"; Brut(f); return AssetDatabase.LoadAssetAtPath<AudioClip>(f); }
        r.pneuMurmure = Pneu("Pneu_murmure"); r.pneuChante = Pneu("Pneu_chante"); r.pneuCrisse = Pneu("Pneu_crisse");
        r.grainDesTraces = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Rue/Bitume_couleur.jpg");
        EditorUtility.SetDirty(r);
        AssetDatabase.SaveAssets();
        Debug.Log("[Réglages] prêts, pneus " + (r.pneuMurmure && r.pneuChante && r.pneuCrisse) + ", grain " + (r.grainDesTraces != null));
    }

    // Des boucles courtes, jouées sans arrêt : pas de compression, donc pas de couture
    private static void Brut(string chemin)
    {
        var i = (AudioImporter)AssetImporter.GetAtPath(chemin);
        var s = i.defaultSampleSettings;
        if (s.compressionFormat == AudioCompressionFormat.PCM && s.loadType == AudioClipLoadType.DecompressOnLoad && s.preloadAudioData) return;
        (s.compressionFormat, s.loadType, s.preloadAudioData) = (AudioCompressionFormat.PCM, AudioClipLoadType.DecompressOnLoad, true);
        i.defaultSampleSettings = s;
        i.SaveAndReimport();
    }

    [MenuItem("Tunis Noir/Voiture/Préparer les sons du moteur")]
    public static void Moteur()
    {
        foreach (string g in AssetDatabase.FindAssets("t:AudioClip", new[] { Dossier.TrimEnd('/') }))
            Brut(AssetDatabase.GUIDToAssetPath(g));
        AudioClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>(Dossier + n + ".wav");
        FicheSonMoteur.Boucle B(string nom, float tours, int cycles) => new FicheSonMoteur.Boucle { nom = nom, fichier = Clip(nom), tours = tours, cycles = cycles };
        var f = AssetDatabase.LoadAssetAtPath<FicheSonMoteur>(Fiche);
        bool nouvelle = f == null;
        if (nouvelle) f = ScriptableObject.CreateInstance<FicheSonMoteur>();
        f.charge = new[] { B("Moteur_Ralenti", 798, 20), B("Moteur_Bas_charge", 1800, 44), B("Moteur_Moyen_charge", 2460, 60), B("Moteur_Haut_charge", 4140, 102), B("Moteur_TresHaut_charge", 5520, 136) };
        f.relache = new[] { B("Moteur_Ralenti", 798, 20), B("Moteur_Bas_relache", 1620, 40), B("Moteur_Moyen_relache", 2370, 57), B("Moteur_Haut_relache", 3720, 90), B("Moteur_TresHaut_relache", 5040, 126) };
        f.echappement = new[] { B("Echappement_Ralenti", 1140, 28), B("Echappement_Moyen", 1680, 42), B("Echappement_Haut", 2700, 68) };
        f.siffle = Clip("Marche_arriere_siffle"); f.ventilateur = Clip("Ventilateur");
        f.levier.fichiers = Enumerable.Range(1, 4).Select(i => Clip("Levier_" + i)).ToArray();
        f.tic.fichiers = Enumerable.Range(1, 8).Select(i => Clip("Tic_" + i)).ToArray();
        // Mesuré par EssaisVie à la sortie du mixeur, pour monter de 6 dB en charge et de 7 pied levé, de 800 à 6 000 tours
        float[] tours = { 800, 1100, 1450, 1800, 2130, 2460, 2900, 3300, 3720, 4140, 4600, 5040, 5520, 6000 };
        AnimationCurve Courbe(params float[] db) { var k = new AnimationCurve(tours.Select((t, i) => new Keyframe(t, db[i])).ToArray()); for (int i = 0; i < k.length; i++) { AnimationUtility.SetKeyLeftTangentMode(k, i, AnimationUtility.TangentMode.Linear); AnimationUtility.SetKeyRightTangentMode(k, i, AnimationUtility.TangentMode.Linear); } return k; }
        f.niveauEnCharge = Courbe(-2.4f, -2.8f, 2.0f, 3.9f, -1.1f, -1.9f, -2.0f, -1.6f, -0.7f, 0.8f, 0.6f, 1.5f, 2.9f, 4.0f);
        f.niveauRelache = Courbe(-3.5f, -1.8f, 3.2f, -0.2f, -2.0f, -2.6f, -2.9f, -2.3f, -1.1f, -1.8f, -1.3f, 0.2f, 0.7f, 0.8f);
        if (nouvelle) AssetDatabase.CreateAsset(f, Fiche);
        EditorUtility.SetDirty(f);
        AssetDatabase.SaveAssets();
        Debug.Log("[Moteur] fiche prête, " + f.charge.Concat(f.relache).Concat(f.echappement).Count(b => b.fichier == null) + " fichier manquant");
    }
}
