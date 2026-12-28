using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Le bout de la ruelle entre les deux immeubles, et la porte de la maison, dans le faux quartier.</summary>
    public static readonly Vector3 BoutDeLaRuelle = new Vector3(-17.8f, 0.14f, 47f), DansLaMaison = new Vector3(13.6f, 0.15f, 9.2f);

    // Abris, sorties et trois habitants (docs/METEO.md, partie 3)
    private static void GensDuQuartier(Transform g, Material metal, Material toile)
    {
        var bois = Matiere("Bois", new Color(0.33f, 0.20f, 0.11f));
        // Un porche étroit devant la maison
        new Maconnerie().Bloc(6.15f, 7.6f, 2.6f, 2.7f, 9f, 14.6f).Finir("Porche", g, metal);

        Abriter("Abri de l'arrêt", g, new Vector3(5.75f, 0.14f, 20f), Vector3.left, 4);
        Abriter("Abri de l'auvent", g, new Vector3(-6.9f, 0.14f, 30f), Vector3.right, 5);
        Abriter("Abri de l'appentis", g, new Vector3(-6.8f, 0.14f, 45.6f), Vector3.right, 3);
        Sortir("Sortie : la maison", g, DansLaMaison, new Vector3(6.8f, 0.14f, 11.5f), new Vector3(9f, 0.15f, 11.5f));
        Sortir("Sortie : la ruelle", g, BoutDeLaRuelle, new Vector3(-6.4f, 0.14f, 41.5f), new Vector3(-17.8f, 0.14f, 41.5f));

        // Un pylône isolé : la foudre peut tomber là
        new Maconnerie().Bloc(-20.15f, -19.85f, 0.1f, 16f, 104.85f, 105.15f).Bloc(-21.5f, -18.5f, 14.4f, 14.6f, 104.92f, 105.08f).Finir("Pylône", g, metal);
        var pylone = new GameObject("Pointe du pylône").AddComponent<PointDeFoudre>(); pylone.transform.SetParent(g, false); pylone.transform.localPosition = new Vector3(-20f, 16f, 105f);

        // Le vieux monsieur et sa chaise, à un mètre du porche
        var chaise = new GameObject("Chaise de Si Béchir").transform;
        chaise.SetParent(g, false); chaise.localPosition = new Vector3(5.45f, 0.14f, 13.9f);
        Poser("Assise", chaise, new Vector3(0f, 0.42f, 0f), new Vector3(0.42f, 0.04f, 0.42f), toile);
        Poser("Dossier", chaise, new Vector3(0.2f, 0.46f, 0f), new Vector3(0.03f, 0.45f, 0.42f), toile);
        for (int k = 0; k < 4; k++) Poser("Pied", chaise, new Vector3(k % 2 == 0 ? -0.18f : 0.18f, 0f, k < 2 ? -0.18f : 0.18f), new Vector3(0.03f, 0.42f, 0.03f), bois);
        Mobile(chaise.gameObject);
        var vieux = DuQuartier("Si Béchir", g, new Vector3(5.45f, 0.14f, 13.1f), -90f, RoleDeRue.VieuxMonsieur, new Vector3(6.9f, 0.14f, 13.9f), Vector3.left, DansLaMaison);
        if (vieux != null) vieux.chaise = chaise;

        // Le serveur : trois tables dehors, une nappe et deux verres sur chacune
        var nappe = Matiere("Nappe", new Color(0.86f, 0.82f, 0.74f)); var verre = Matiere("Glace", new Color(0.86f, 0.92f, 0.95f));
        var nappes = new Transform[3]; var verres = new Transform[6];
        for (int i = 0; i < 3; i++)
        {
            var p = new Vector3(-5.2f, 0.14f, 34.6f + i * 1.9f);
            Rond("Plateau", g, p + Vector3.up * 0.74f, 0.75f, 0.03f, Vector3.up, metal);
            Rond("Pied de table", g, p + Vector3.up * 0.36f, 0.06f, 0.72f, Vector3.up, metal);
            nappes[i] = Mobile(Rond("Nappe", g, p + Vector3.up * 0.762f, 0.8f, 0.008f, Vector3.up, nappe));
            for (int k = 0; k < 2; k++) verres[i * 2 + k] = Mobile(Rond("Verre", g, p + new Vector3(k == 0 ? -0.18f : 0.2f, 0.82f, k == 0 ? 0.12f : -0.1f), 0.07f, 0.1f, Vector3.up, verre));
        }
        var serveur = DuQuartier("Nizar", g, new Vector3(-6.7f, 0.14f, 35.6f), 90f, RoleDeRue.Serveur, new Vector3(-6.5f, 0.14f, 32.4f), Vector3.right, BoutDeLaRuelle);
        if (serveur != null) (serveur.aRanger, serveur.verres, serveur.parasols) = (nappes, verres, Parasols(g, metal));

        // Le pêcheur et ses filets
        var filets = new Transform[2];
        for (int i = 0; i < 2; i++) filets[i] = Mobile(Rond("Filet", g, new Vector3(-6.6f, 0.24f, 50.6f + i * 1.1f), 0.8f - i * 0.1f, 0.2f, Vector3.up, Matiere("Filet", new Color(0.16f, 0.30f, 0.27f))));
        var pecheur = DuQuartier("Am Hédi", g, new Vector3(-6.2f, 0.14f, 49.4f), 90f, RoleDeRue.Pecheur, new Vector3(-6.1f, 0.14f, 47.4f), Vector3.right, BoutDeLaRuelle);
        if (pecheur != null) { pecheur.aRanger = filets; pecheur.GetComponent<FichePNJ>().Metier = Metier.Pecheur; }
        foreach (var h in new[] { vieux, serveur, pecheur }) if (h != null) { EditorUtility.SetDirty(h); PrefabUtility.RecordPrefabInstancePropertyModifications(h); PrefabUtility.RecordPrefabInstancePropertyModifications(h.GetComponent<FichePNJ>()); }
    }

    // Ce qu'on déplace ne gêne pas les pas, et n'est pas soudé au décor
    private static Transform Mobile(GameObject o)
    {
        foreach (var c in o.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (var t in o.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
        return o.transform;
    }

    private static void Abriter(string nom, Transform g, Vector3 place, Vector3 vers, int places)
    {
        var a = new GameObject(nom).AddComponent<PointAbri>();
        a.transform.SetParent(g, false);
        a.transform.SetLocalPositionAndRotation(place, Quaternion.LookRotation(vers));
        a.places = places;
    }

    private static void Sortir(string nom, Transform g, Vector3 place, params Vector3[] chemin)
    {
        var s = new GameObject(nom).AddComponent<PointSortie>();
        s.transform.SetParent(g, false);
        s.transform.localPosition = place;
        s.chemin = chemin.Select((p, i) => Repere("Passage " + (i + 1), s.transform, p - place, Vector3.forward)).ToArray();
    }

    private static Transform Repere(string nom, Transform parent, Vector3 place, Vector3 vers)
    {
        var t = new GameObject(nom).transform;
        t.SetParent(parent, false);
        t.SetLocalPositionAndRotation(place, Quaternion.LookRotation(vers));
        return t;
    }

    private static HabitantMeteo DuQuartier(string nom, Transform g, Vector3 place, float yaw, RoleDeRue role, Vector3 abri, Vector3 versLaRue, Vector3 chezLui)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FabriqueHabitants.Dossier + nom + ".prefab");
        if (prefab == null) { Debug.LogWarning("Habitant à fabriquer d'abord : " + nom); return null; }
        var o = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
        o.transform.SetLocalPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
        var h = o.AddComponent<HabitantMeteo>();
        (h.role, h.abri, h.dedans) = (role, Repere("Abri de " + nom, g, abri, versLaRue), Repere("Chez " + nom, g, chezLui, Vector3.back));
        var s = new SerializedObject(o.GetComponent<Reconnaissance>());
        s.FindProperty("boutique").objectReferenceValue = h.dedans;
        s.ApplyModifiedPropertiesWithoutUndo();
        return h;
    }
}
