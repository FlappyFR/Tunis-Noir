using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Crée les fichiers de réglage de la météo s'ils manquent : une fiche par temps et les tableaux. Ne touche jamais à ceux qui existent.</summary>
public static partial class FabriqueMeteo
{
    // Chaque champ vide prend le fichier du même nom ; un son choisi à la main reste
    private static void Sons()
    {
        const string chemin = "Assets/Resources/Reglages/SonsDeMeteo.asset";
        var s = AssetDatabase.LoadAssetAtPath<SonsDeMeteo>(chemin);
        if (s == null) AssetDatabase.CreateAsset(s = ScriptableObject.CreateInstance<SonsDeMeteo>(), chemin);
        foreach (var f in typeof(SonsDeMeteo).GetFields())
            if (f.FieldType == typeof(AudioClip) && (AudioClip)f.GetValue(s) == null) f.SetValue(s, AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Meteo/{f.Name}.ogg"));
        void Remplir(SonVarie v, string nom) { if (v.fichiers == null || v.fichiers.Length == 0) v.fichiers = System.Array.ConvertAll(new[] { 1, 2, 3 }, i => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Meteo/{nom}_{i}.ogg")); }
        Remplir(s.tonnerreProche, "Tonnerre_proche"); Remplir(s.tonnerreLoin, "Tonnerre_loin"); Remplir(s.pasDansLaNeige, "Pas_neige"); Remplir(s.gerbe, "Gerbe");
        Remplir(s.volet, "Volet"); Remplir(s.grincement, "Grincement"); Remplir(s.poubelle, "Poubelle"); Remplir(s.balaiSec, "Balai_sec"); Remplir(s.rideau, "Rideau");
        EditorUtility.SetDirty(s);
    }

    /// <summary>Pose un point noir : l'eau du quartier s'y accumule. place : le sol au plus bas.</summary>
    public static ZoneInondable ZoneInondable(Transform parent, Vector3 place, Vector2 taille)
    {
        var z = new GameObject("Zone inondable").AddComponent<ZoneInondable>(); // ajoute ZoneEau
        z.transform.SetParent(parent, false);
        z.transform.localPosition = place;
        z.GetComponent<ZoneEau>().taille = taille;
        return z;
    }
    [MenuItem("Tunis Noir/Météo/Poser une zone inondable ici", priority = 82)]
    public static void PoserUneZone()
    {
        // Au point le plus bas, à 20 m autour du milieu de la vue
        var vue = SceneView.lastActiveSceneView; if (vue == null) return;
        Vector3 o = vue.pivot, bas = o; bool trouve = false;
        for (int x = -20; x <= 20; x += 2) for (int y = -20; y <= 20; y += 2) if (Physics.Raycast(o + new Vector3(x, 30f, y), Vector3.down, out var h, 80f, ~0, QueryTriggerInteraction.Ignore) && (!trouve || h.point.y < bas.y)) (bas, trouve) = (h.point, true);
        if (!trouve) { Debug.LogWarning("Aucun sol sous la vue."); return; }
        var z = ZoneInondable(null, bas, new Vector2(24f, 24f));
        Undo.RegisterCreatedObjectUndo(z.gameObject, "Zone inondable"); Selection.activeGameObject = z.gameObject;
    }

    /// <summary>Mesure les creux de chaque CarteFlaques de la scène : hauteur de la route moins celle d'une règle posée dessus. Ne dessine rien.</summary>
    [MenuItem("Tunis Noir/Météo/Mesurer les creux de la route", priority = 81)]
    public static void MesurerLesCreux()
    {
        foreach (var c in Object.FindObjectsByType<CarteFlaques>(FindObjectsInactive.Include)) { Mesurer(c); EditorUtility.SetDirty(c); if (!Application.isPlaying) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(c.gameObject.scene); }
    }

    /// <summary>Un rayon tous les 50 cm. Le creux est l'écart avec le bord le plus bas par où l'eau s'en irait, cherché dans toute la carte.</summary>
    public static void Mesurer(CarteFlaques c)
    {
        int l = c.cases.x, n = c.cases.y;
        var h = new float[l * n];
        var scene = c.gameObject.scene.GetPhysicsScene();
        for (int j = 0; j < n; j++)
            for (int i = 0; i < l; i++)
            {
                var o = c.transform.position + new Vector3((i + 0.5f) * CarteFlaques.Case, 20f, (j + 0.5f) * CarteFlaques.Case);
                h[j * l + i] = scene.Raycast(o, Vector3.down, out var t, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? t.point.y : float.NaN;
            }
        c.creux = Creux(h, l, n, out _);
        c.Redessiner();
    }

    /// <summary>Les creux, en mm, d'une grille de hauteurs en mètres. NaN : pas de sol, l'eau s'en va par là. Sert aussi à la ville, à l'import.</summary>
    public static float[] Creux(float[] h, int l, int n, out float[] niveaux)
    {
        var eau = new float[l * n]; niveaux = new float[l * n];
        // L'eau part du plus haut et descend tant qu'elle trouve une sortie : ce qui reste est la flaque
        for (int k = 0; k < h.Length; k++) { int i = k % l, j = k / l; eau[k] = float.IsNaN(h[k]) ? float.NegativeInfinity : i == 0 || j == 0 || i == l - 1 || j == n - 1 ? h[k] : 1000f; }
        for (bool bouge = true; bouge;)
        {
            bouge = false;
            for (int sens = 0; sens < 2; sens++)
                for (int q = 0; q < h.Length; q++)
                {
                    int k = sens == 0 ? q : h.Length - 1 - q, i = k % l, j = k / l;
                    if (float.IsNaN(h[k]) || eau[k] <= h[k]) continue;
                    float m = float.MaxValue;
                    if (i > 0) m = Mathf.Min(m, eau[k - 1]); if (i < l - 1) m = Mathf.Min(m, eau[k + 1]); if (j > 0) m = Mathf.Min(m, eau[k - l]); if (j < n - 1) m = Mathf.Min(m, eau[k + l]);
                    float v = Mathf.Max(h[k], m);
                    if (v < eau[k] - 1e-6f) { eau[k] = v; bouge = true; }
                }
        }
        var creux = new float[l * n];
        // Sous 1 mm, c'est le grain de la route. Une étendue de plus de 60 mm est une cuvette : elle appartient aux ZoneInondable, pas aux flaques
        var vu = new bool[l * n]; var file = new System.Collections.Generic.List<int>();
        bool Mouillee(int k) => !float.IsNaN(h[k]) && eau[k] - h[k] >= 0.001f;
        for (int depart = 0; depart < h.Length; depart++)
        {
            if (vu[depart] || !Mouillee(depart)) continue;
            file.Clear(); file.Add(depart); vu[depart] = true;
            float fond = 0f;
            for (int q = 0; q < file.Count; q++)
            {
                int k = file[q], i = k % l;
                fond = Mathf.Max(fond, eau[k] - h[k]);
                void Voir(int v, bool oui) { if (oui && !vu[v] && Mouillee(v)) { vu[v] = true; file.Add(v); } }
                Voir(k - 1, i > 0); Voir(k + 1, i < l - 1); Voir(k - l, k >= l); Voir(k + l, k + l < h.Length);
            }
            if (fond <= 0.0605f) foreach (int k in file)
                {
                    creux[k] = (eau[k] - h[k]) * 1000f;
                    // La hauteur de l'eau est aussi donnée aux cases voisines : l'image la lisse sans la faire tomber
                    for (int y = Mathf.Max(0, k / l - 1); y <= Mathf.Min(n - 1, k / l + 1); y++) for (int x = Mathf.Max(0, k % l - 1); x <= Mathf.Min(l - 1, k % l + 1); x++) niveaux[y * l + x] = y * l + x == k ? eau[k] : Mathf.Max(niveaux[y * l + x], eau[k]);
                }
        }
        return creux;
    }

    [MenuItem("Tunis Noir/Météo/Créer les fiches qui manquent", priority = 80)]
    public static void Fiches()
    {
        Directory.CreateDirectory("Assets/Resources/Meteo/Fiches");
        foreach (Ciel c in System.Enum.GetValues(typeof(Ciel)))
        {
            string chemin = $"Assets/Resources/Meteo/Fiches/{c}.asset";
            if (AssetDatabase.LoadAssetAtPath<FicheMeteo>(chemin) != null) continue;
            var f = ScriptableObject.CreateInstance<FicheMeteo>();
            f.Remplir(c);
            AssetDatabase.CreateAsset(f, chemin);
        }
        const string reglages = "Assets/Resources/Reglages/ReglagesMeteo.asset";
        if (AssetDatabase.LoadAssetAtPath<ReglagesMeteo>(reglages) == null) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<ReglagesMeteo>(), reglages);
        Sons();
        AssetDatabase.SaveAssets();
    }
}
