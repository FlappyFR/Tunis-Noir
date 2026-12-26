using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Mesure un clip sur le modèle du joueur : vitesse d'origine, moments où chaque pied est posé, temps avant la pose.
/// Relancé tout seul quand on glisse un nouveau clip dans le catalogue.
/// </summary>
public static class MesureAnimations
{
    private const string Modele = "Assets/Characters/Player.prefab";
    private const float Cadence = 60f;

    [MenuItem("Tunis Noir/Animations/Tout mesurer de nouveau")]
    public static void ToutMesurer()
    {
        var c = FabriqueAnimations.Catalogue();
        foreach (var e in c.entrees) { Mesurer(e.actuel); Mesurer(e.autre); }
        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tunis Noir/Animations/Liste des animations provisoires")]
    public static void Provisoires()
    {
        var l = FabriqueAnimations.Catalogue().entrees.Where(e => e.actuel.clip != null && e.actuel.provisoire).Select(e => $"{e.geste} : {e.actuel.clip.name} ({e.actuel.source})").ToList();
        Debug.Log($"{l.Count} animations provisoires à remplacer avant la sortie :\n" + string.Join("\n", l));
    }

    /// <summary>Le modèle humain seul, prêt à être posé, caché de la scène ouverte.</summary>
    public static Animator Mannequin()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Modele).GetComponentInChildren<Animator>();
        var copie = Object.Instantiate(source.gameObject);
        copie.hideFlags = HideFlags.HideAndDontSave;
        copie.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var a = copie.GetComponent<Animator>();
        a.runtimeAnimatorController = null;
        a.applyRootMotion = false;
        a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return a;
    }

    public static PlayableGraph Graphe(Animator a, AnimationClip clip, out AnimationClipPlayable p)
    {
        var g = PlayableGraph.Create("Mesure");
        g.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        p = AnimationClipPlayable.Create(g, clip);
        p.SetApplyFootIK(false);
        AnimationPlayableOutput.Create(g, "Pose", a).SetSourcePlayable(p);
        return g;
    }

    public static void Mesurer(CatalogueAnimations.Mouvement m)
    {
        if (m == null || m.clip == null) { if (m != null) m.mesureSur = ""; return; }
        var animator = Mannequin();
        var avant = m.mesures;
        try
        {
            m.mesures = Mesurer(m.clip, animator);
            m.mesureSur = Identite(m.clip);
            // Une animation venue d'ailleurs ne dit pas où est le bord : on garde les valeurs réglées à la main
            if (avant != null && !m.mesures.AUnBord) (m.mesures.bord, m.mesures.mainGauche, m.mesures.mainDroite) = (avant.bord, avant.mainGauche, avant.mainDroite);
        }
        finally { Object.DestroyImmediate(animator.gameObject); }
    }

    public static string Identite(AnimationClip c) => c == null ? "" : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(c)) + "/" + c.name + "/" + c.length.ToString("F4");

    private static MesuresClip Mesurer(AnimationClip clip, Animator a)
    {
        var r = new MesuresClip { duree = clip.length, boucle = clip.isLooping };
        AnimationCurve Lire(string nom) => AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), nom));
        if (!r.boucle && Lire("TrajetZ") != null) { r.x = Lire("TrajetX"); r.z = Lire("TrajetZ"); r.cap = Lire("TrajetCap"); r.y = Lire("TrajetY") ?? new AnimationCurve(); }
        Vector2 Deux(string a1, string b1) { var u = Lire(a1); var v = Lire(b1); return u == null || v == null ? Vector2.zero : new Vector2(u.Evaluate(0f), v.Evaluate(0f)); }
        (r.bord, r.mainGauche, r.mainDroite) = (Deux("BordZ", "BordY"), Deux("MainGDebut", "MainGFin"), Deux("MainDDebut", "MainDFin"));

        int n = Mathf.Max(3, Mathf.RoundToInt(clip.length * Cadence) + 1);
        float pas = clip.length / (n - 1);
        // Pour chaque pied : la pointe et le talon, dans le repère du personnage
        var points = new Vector3[2, 2][];
        for (int c = 0; c < 2; c++) for (int k = 0; k < 2; k++) points[c, k] = new Vector3[n];
        var pieds = new[] { a.GetBoneTransform(HumanBodyBones.LeftFoot), a.GetBoneTransform(HumanBodyBones.RightFoot) };
        var pointes = new[] { a.GetBoneTransform(HumanBodyBones.LeftToes), a.GetBoneTransform(HumanBodyBones.RightToes) };
        var cuisses = new[] { a.GetBoneTransform(HumanBodyBones.LeftUpperLeg), a.GetBoneTransform(HumanBodyBones.RightUpperLeg) };
        var hanches = new[] { new Vector3[n], new Vector3[n] };
        var bassin = a.GetBoneTransform(HumanBodyBones.Hips);
        var graphe = Graphe(a, clip, out var p);
        for (int i = 0; i < n; i++)
        {
            p.SetTime(Mathf.Min(i * pas, clip.length - 0.0001f));
            graphe.Evaluate(0f);
            r.bassin += bassin.position.y / n;
            for (int c = 0; c < 2; c++) { points[c, 0][i] = pointes[c].position; points[c, 1][i] = pieds[c].position; hanches[c][i] = cuisses[c].position; }
        }
        graphe.Destroy();

        // Vitesse d'origine d'une boucle : celle à laquelle recule le pied le plus bas
        Vector3 derive = Vector3.zero;
        // « Bas » : dans la partie basse de la course de ce point (certaines animations gardent la pointe du pied un peu levée à l'appui)
        float Seuil(Vector3[] q, float mini) { float b = Bas(q); return b + Mathf.Max(mini, 0.42f * (q.Max(v => v.y) - b)); }
        float[] hauteur = { Seuil(points[0, 0], 0.045f), Seuil(points[1, 0], 0.045f) }, cheville = { Seuil(points[0, 1], 0.03f), Seuil(points[1, 1], 0.03f) };
        if (r.boucle)
        {
            var reculs = new List<Vector3>();
            for (int c = 0; c < 2; c++)
                for (int k = 0; k < 2; k++)
                    for (int i = 0; i < n - 1; i++)
                    {
                        if (points[c, k][i].y > (k == 0 ? hauteur : cheville)[c]) continue;
                        var v = (points[c, k][i + 1] - points[c, k][i]) / pas; v.y = 0f;
                        reculs.Add(v);
                    }
            // La vitesse la plus fréquente : un pied posé recule toujours à la même vitesse, un pied levé non
            int mieux = 0;
            foreach (var v in reculs)
            {
                float rayon = 0.1f + 0.06f * v.magnitude;
                var voisins = reculs.Where(w => (w - v).sqrMagnitude < rayon * rayon).ToList();
                if (voisins.Count <= mieux) continue;
                mieux = voisins.Count;
                derive = -voisins.Aggregate(Vector3.zero, (a2, w) => a2 + w) / voisins.Count;
            }
            r.vitesse = derive.magnitude < 0.15f ? 0f : derive.magnitude;
            if (r.vitesse == 0f) derive = Vector3.zero;
        }

        for (int c = 0; c < 2; c++)
        {
            var pose = new bool[n];
            for (int i = 0; i < n; i++)
            {
                int j = Mathf.Min(i, n - 2);
                bool Fixe(Vector3[] q, float bas)
                {
                    Vector3 v = (Monde(r, q[j + 1], (j + 1) * pas, derive) - Monde(r, q[j], j * pas, derive)) / pas;
                    // En pleine course, un pied posé dérive un peu : les jambes du modèle n'ont pas la longueur de celles de l'acteur
                    float allure = r.boucle ? r.vitesse : (r.Chemin((j + 1) * pas) - r.Chemin(j * pas)).magnitude / pas;
                    return q[i].y < bas && new Vector3(v.x, v.y * 0.5f, v.z).magnitude < 0.4f + 0.13f * allure;
                }
                pose[i] = Fixe(points[c, 0], hauteur[c]) || Fixe(points[c, 1], cheville[c]);
            }
            Nettoyer(pose, r.boucle);
            // Poids : 1 posé, 0 levé, avec une pente de 50 ms vers l'extérieur de l'appui
            var poids = new float[n]; var attente = new float[n];
            int tour = r.boucle ? n - 1 : n;
            for (int i = 0; i < n; i++)
            {
                int d = 99;
                for (int k = 0; k <= 4; k++) foreach (int s in new[] { i - k, i + k }) if (Dans(pose, s, tour, r.boucle)) d = Mathf.Min(d, k);
                poids[i] = d == 0 ? 1f : Mathf.Clamp01(1f - d / 3f);
                float w = 0f; int m = i;
                while (!Dans(pose, m, tour, r.boucle) && w < 3f) { m++; w += pas; if (!r.boucle && m >= n) { w = 3f; break; } }
                attente[i] = w;
            }
            var courbePoids = FabriqueAnimations.Alleger(poids, 1f / pas, 0.02f, r.boucle);
            var courbeAttente = Lineaire(attente, pas);
            if (c == 0) { r.poidsPiedGauche = courbePoids; r.tempsAvantPoseGauche = courbeAttente; } else { r.poidsPiedDroit = courbePoids; r.tempsAvantPoseDroit = courbeAttente; }
            for (int i = 0; i < tour; i++)
                if (pose[i] && !Dans(pose, i - 1, tour, r.boucle))
                {
                    int plat = i;
                    while (plat < i + 6 && Dans(pose, plat + 1, tour, r.boucle)) plat++;
                    int k = r.boucle ? plat % tour : plat;
                    var q = new PoseDuPied
                    {
                        cheville = points[c, 1][i], hanche = hanches[c][i],
                        milieu = Vector3.Lerp(points[c, 1][k], points[c, 0][k], 0.4f) + derive * ((plat - i) * pas),
                    };
                    if (c == 0) r.poseGauche = q; else r.poseDroite = q;
                    break;
                }
            if (c == 0 && r.boucle && r.vitesse > 0f)
                for (int i = 0; i < tour; i++) if (pose[i] && !Dans(pose, i - 1, tour, true)) { r.phase = i / (float)tour; break; }
        }
        return r;
    }

    private static float Bas(Vector3[] q) { var l = q.Select(v => v.y).OrderBy(y => y).ToList(); return l[l.Count / 20]; }

    private static Vector3 Monde(MesuresClip r, Vector3 local, float t, Vector3 derive) =>
        r.boucle || r.z.length == 0 ? local + derive * t : r.Chemin(t) + Quaternion.Euler(0f, r.Cap(t), 0f) * local;

    private static bool Dans(bool[] pose, int i, int tour, bool boucle)
    {
        if (boucle) return pose[((i % tour) + tour) % tour];
        return i >= 0 && i < pose.Length && pose[i];
    }

    // Retire les appuis et les trous de moins de 3 images
    private static void Nettoyer(bool[] p, bool boucle)
    {
        int n = p.Length;
        foreach (bool valeur in new[] { false, true })
        {
            int i = 0;
            while (i < n)
            {
                int j = i;
                while (j < n && p[j] == p[i]) j++;
                if (p[i] == valeur && j - i <= 3 && (!boucle || (i > 0 && j < n))) for (int k = i; k < j; k++) p[k] = !valeur;
                i = j;
            }
        }
        if (boucle) p[n - 1] = p[0];
    }

    private static AnimationCurve Lineaire(float[] v, float pas)
    {
        var cles = new List<Keyframe>();
        for (int i = 0; i < v.Length; i++)
        {
            bool utile = i == 0 || i == v.Length - 1 || Mathf.Abs(v[i + 1] - 2f * v[i] + v[i - 1]) > 0.001f;
            if (utile) cles.Add(new Keyframe(i * pas, v[i]));
        }
        var c = new AnimationCurve(cles.ToArray());
        for (int i = 0; i < c.length; i++) { AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.Linear); AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.Linear); }
        return c;
    }
}

/// <summary>Un clip glissé à la main dans le catalogue est mesuré tout de suite.</summary>
[CustomEditor(typeof(CatalogueAnimations))]
public class CatalogueAnimationsEditeur : Editor
{
    public override void OnInspectorGUI()
    {
        var c = (CatalogueAnimations)target;
        int provisoires = c.entrees.Count(e => e.actuel.clip != null && e.actuel.provisoire), vides = c.entrees.Count(e => e.actuel.clip == null);
        EditorGUILayout.HelpBox($"{c.entrees.Count} gestes, dont {provisoires} provisoires et {vides} sans animation.\nGlisse un clip dans « actuel » pour remplacer une animation : il est mesuré tout seul.", provisoires + vides > 0 ? MessageType.Warning : MessageType.Info);
        if (GUILayout.Button("Tout mesurer de nouveau")) MesureAnimations.ToutMesurer();
        DrawDefaultInspector();
        foreach (var e in c.entrees)
            foreach (var m in new[] { e.actuel, e.autre })
                if ((m.clip != null || !string.IsNullOrEmpty(m.mesureSur)) && m.mesureSur != MesureAnimations.Identite(m.clip)) { MesureAnimations.Mesurer(m); EditorUtility.SetDirty(c); }
    }
}
