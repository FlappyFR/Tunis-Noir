using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Transforme les gestes découpés par Outils/Animations/exporter.py en clips Humanoid (Assets/Animations/Base),
/// puis les range dans le catalogue. Un clip refait garde son identifiant : rien à rebrancher.
/// </summary>
public static class FabriqueAnimations
{
    public const string Dossier = "Assets/Animations/Base";
    public const string CheminCatalogue = "Assets/Resources/Reglages/CatalogueAnimations.asset";

    [Serializable] private class Fiche { public string geste, nom, source; public bool boucle, autre; public int n; public float fps; public float[] bord, mainGauche, mainDroite; }
    [Serializable] private class Entete { public string[] os; public int[] parents; public Fiche[] clips; }

    private static readonly (string os, string humain)[] Correspondance =
    {
        ("Hips", "Hips"), ("LeftUpLeg", "LeftUpperLeg"), ("LeftLeg", "LeftLowerLeg"), ("LeftFoot", "LeftFoot"), ("LeftToe", "LeftToes"),
        ("RightUpLeg", "RightUpperLeg"), ("RightLeg", "RightLowerLeg"), ("RightFoot", "RightFoot"), ("RightToe", "RightToes"),
        ("Spine", "Spine"), ("Spine1", "Chest"), ("Spine2", "UpperChest"), ("Neck", "Neck"), ("Head", "Head"),
        ("LeftShoulder", "LeftShoulder"), ("LeftArm", "LeftUpperArm"), ("LeftForeArm", "LeftLowerArm"), ("LeftHand", "LeftHand"),
        ("RightShoulder", "RightShoulder"), ("RightArm", "RightUpperArm"), ("RightForeArm", "RightLowerArm"), ("RightHand", "RightHand"),
    };

    [MenuItem("Tunis Noir/Animations/Fabriquer depuis un fichier...")]
    private static void Menu()
    {
        string f = EditorUtility.OpenFilePanel("Gestes préparés par exporter.py", "Outils/Animations", "bin");
        if (!string.IsNullOrEmpty(f)) Debug.Log(Fabriquer(f));
    }

    public static CatalogueAnimations Catalogue()
    {
        var c = AssetDatabase.LoadAssetAtPath<CatalogueAnimations>(CheminCatalogue);
        if (c != null) return c;
        c = ScriptableObject.CreateInstance<CatalogueAnimations>();
        AssetDatabase.CreateAsset(c, CheminCatalogue);
        return c;
    }

    public static string Fabriquer(string fichier)
    {
        using var f = new BinaryReader(File.OpenRead(fichier));
        var e = JsonUtility.FromJson<Entete>(System.Text.Encoding.UTF8.GetString(f.ReadBytes(f.ReadInt32())));
        int nb = e.os.Length;
        Vector3 V() => new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
        Quaternion Q() => new Quaternion(f.ReadSingle(), f.ReadSingle(), f.ReadSingle(), f.ReadSingle()).normalized;

        var racine = new GameObject("LAFAN") { hideFlags = HideFlags.HideAndDontSave };
        var os = new Transform[nb];
        for (int i = 0; i < nb; i++)
        {
            os[i] = new GameObject(e.os[i]) { hideFlags = HideFlags.HideAndDontSave }.transform;
            os[i].SetParent(e.parents[i] < 0 ? racine.transform : os[e.parents[i]], false);
            os[i].localPosition = V();
        }
        for (int i = 0; i < nb; i++) os[i].localRotation = Q();
        var avatar = Avatar(racine, os);
        var faits = new List<string>();
        try
        {
            if (!avatar.isValid || !avatar.isHuman) return "avatar refusé";
            using var lecteur = new HumanPoseHandler(avatar, racine.transform);
            Directory.CreateDirectory(Dossier);
            var catalogue = Catalogue();
            foreach (var fiche in e.clips)
            {
                var pose = new HumanPose();
                var valeurs = new float[7 + HumanTrait.MuscleCount][];
                for (int i = 0; i < valeurs.Length; i++) valeurs[i] = new float[fiche.n];
                var chemin = new float[4][]; for (int i = 0; i < 4; i++) chemin[i] = new float[fiche.n];
                Quaternion avant = Quaternion.identity;
                for (int k = 0; k < fiche.n; k++)
                {
                    os[0].localPosition = V();
                    for (int i = 0; i < nb; i++) os[i].localRotation = Q();
                    chemin[0][k] = f.ReadSingle(); chemin[3][k] = f.ReadSingle(); chemin[1][k] = f.ReadSingle(); chemin[2][k] = f.ReadSingle();
                    lecteur.GetHumanPose(ref pose);
                    var r = pose.bodyRotation;
                    if (k > 0 && Quaternion.Dot(avant, r) < 0f) r = new Quaternion(-r.x, -r.y, -r.z, -r.w);
                    avant = r;
                    for (int i = 0; i < 3; i++) valeurs[i][k] = pose.bodyPosition[i];
                    for (int i = 0; i < 4; i++) valeurs[3 + i][k] = r[i];
                    for (int i = 0; i < pose.muscles.Length; i++) valeurs[7 + i][k] = pose.muscles[i];
                }
                Ranger(catalogue, fiche, Ecrire(fiche, valeurs, chemin));
                faits.Add(fiche.nom);
            }
            EditorUtility.SetDirty(catalogue);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(avatar);
            UnityEngine.Object.DestroyImmediate(racine);
        }
        return faits.Count + " clips : " + string.Join(", ", faits);
    }

    private static Avatar Avatar(GameObject racine, Transform[] os)
    {
        var description = new HumanDescription
        {
            human = Correspondance.Select(c => new HumanBone { boneName = c.os, humanName = c.humain, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
            skeleton = new[] { racine.transform }.Concat(os).Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = Vector3.one }).ToArray(),
            upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
        };
        return AvatarBuilder.BuildHumanAvatar(racine, description);
    }

    private static readonly string[] RacineCourbes = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };

    private static AnimationClip Ecrire(Fiche fiche, float[][] valeurs, float[][] chemin)
    {
        var clip = new AnimationClip { name = fiche.nom, frameRate = fiche.fps };
        void Courbe(string nom, float[] v, float tolerance) =>
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), nom), Alleger(v, fiche.fps, tolerance, fiche.boucle));
        for (int i = 0; i < 7; i++) Courbe(RacineCourbes[i], valeurs[i], i < 3 ? 0.0008f : 0.0005f);
        for (int i = 0; i < HumanTrait.MuscleCount; i++)
        {
            string nom = HumanTrait.MuscleName[i];
            if (nom.Contains("Eye") || nom.Contains("Jaw")) continue;
            string doigt = Doigt(nom);
            if (doigt != null) Courbe(doigt, new[] { MainDetendue(nom), MainDetendue(nom) }, 1f); // LAFAN n'a pas de doigts : main détendue
            else Courbe(nom, valeurs[7 + i], 0.004f);
        }
        if (!fiche.boucle)
        {
            Courbe("TrajetX", chemin[0], 0.001f);
            Courbe("TrajetZ", chemin[1], 0.001f);
            Courbe("TrajetCap", chemin[2], 0.1f);
            if (chemin[3].Any(v => Mathf.Abs(v) > 0.01f)) Courbe("TrajetY", chemin[3], 0.001f);
        }
        void Deux(string a, string b, float[] v) { if (v != null && v.Length == 2) { Courbe(a, new[] { v[0], v[0] }, 1f); Courbe(b, new[] { v[1], v[1] }, 1f); } }
        Deux("BordZ", "BordY", fiche.bord);
        Deux("MainGDebut", "MainGFin", fiche.mainGauche);
        Deux("MainDDebut", "MainDFin", fiche.mainDroite);
        var r = AnimationUtility.GetAnimationClipSettings(clip);
        r.loopTime = fiche.boucle;
        r.keepOriginalOrientation = r.keepOriginalPositionY = r.keepOriginalPositionXZ = true;
        r.loopBlendOrientation = r.loopBlendPositionY = r.loopBlendPositionXZ = true; // tout reste dans la pose : c'est le code qui déplace le personnage
        AnimationUtility.SetAnimationClipSettings(clip, r);

        string chemin2 = $"{Dossier}/{fiche.nom}.anim";
        var ancien = AssetDatabase.LoadAssetAtPath<AnimationClip>(chemin2);
        if (ancien == null) { AssetDatabase.CreateAsset(clip, chemin2); return clip; }
        EditorUtility.CopySerialized(clip, ancien);
        UnityEngine.Object.DestroyImmediate(clip);
        EditorUtility.SetDirty(ancien);
        return ancien;
    }

    private static string Doigt(string muscle)
    {
        // « Left Index 1 Stretched » s'appelle « LeftHand.Index.1 Stretched » dans un clip
        var m = muscle.Split(' ');
        if (m.Length < 3 || !(m[1] is "Thumb" or "Index" or "Middle" or "Ring" or "Little")) return null;
        return $"{m[0]}Hand.{m[1]}.{string.Join(" ", m.Skip(2))}";
    }

    private static float MainDetendue(string muscle)
    {
        if (muscle.EndsWith("Spread")) return muscle.Contains("Thumb") ? -0.2f : -0.35f;
        if (muscle.Contains("Thumb")) return muscle.Contains("1") ? 0f : 0.35f;
        float serre = muscle.Contains("Index") ? 0f : muscle.Contains("Middle") ? 0.08f : muscle.Contains("Ring") ? 0.14f : 0.18f;
        return (muscle.Contains("1 ") ? 0.35f : 0.25f) - serre;
    }

    /// <summary>Garde seulement les clés utiles : la courbe reste à moins de « tolerance » de l'original.</summary>
    public static AnimationCurve Alleger(float[] v, float fps, float tolerance, bool boucle)
    {
        int n = v.Length;
        if (n < 2) return AnimationCurve.Constant(0f, 1f, n > 0 ? v[0] : 0f);
        var pente = new float[n];
        for (int i = 0; i < n; i++)
        {
            if (i > 0 && i < n - 1) pente[i] = (v[i + 1] - v[i - 1]) * 0.5f;
            else if (boucle && n > 2) pente[i] = (v[1] - v[0] + v[n - 1] - v[n - 2]) * 0.5f;
            else pente[i] = i == 0 ? v[1] - v[0] : v[n - 1] - v[n - 2];
        }
        var garde = new SortedSet<int> { 0, n - 1 };
        var pile = new Stack<(int, int)>();
        pile.Push((0, n - 1));
        while (pile.Count > 0)
        {
            var (a, b) = pile.Pop();
            if (b - a < 2) continue;
            float pire = 0f; int ou = -1; float l = b - a;
            for (int i = a + 1; i < b; i++)
            {
                float t = (i - a) / l, t2 = t * t, t3 = t2 * t;
                float h = (2 * t3 - 3 * t2 + 1) * v[a] + (t3 - 2 * t2 + t) * l * pente[a] + (-2 * t3 + 3 * t2) * v[b] + (t3 - t2) * l * pente[b];
                float ecart = Mathf.Abs(h - v[i]);
                if (ecart > pire) { pire = ecart; ou = i; }
            }
            if (pire <= tolerance) continue;
            garde.Add(ou);
            pile.Push((a, ou));
            pile.Push((ou, b));
        }
        var c = new AnimationCurve(garde.Select(i => new Keyframe(i / fps, v[i], pente[i] * fps, pente[i] * fps)).ToArray());
        return c;
    }

    private static void Ranger(CatalogueAnimations catalogue, Fiche fiche, AnimationClip clip)
    {
        if (!Enum.TryParse<Geste>(fiche.geste, out var geste)) { Debug.LogWarning("Geste inconnu : " + fiche.geste); return; }
        var e = catalogue.Trouver(geste);
        if (e == null) { e = new CatalogueAnimations.Entree { geste = geste }; catalogue.entrees.Add(e); catalogue.entrees.Sort((a, b) => a.geste.CompareTo(b.geste)); }
        var place = fiche.autre ? e.autre : e.actuel;
        // Une animation choisie à la main n'est jamais remplacée : la nouvelle va dans « autre »
        if (!fiche.autre && place.clip != null && place.clip != clip) place = e.autre;
        place.clip = clip;
        place.source = fiche.source;
        place.lien = fiche.source.StartsWith("LAFAN1") ? "https://github.com/ubisoft/ubisoft-laforge-animation-dataset" : fiche.source.StartsWith("Quaternius") ? "https://quaternius.com/packs/universalanimationlibrary.html" : "";
        place.provisoire = true;
        MesureAnimations.Mesurer(place);
    }
}
