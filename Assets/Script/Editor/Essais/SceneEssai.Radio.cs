using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    // Le poste du café : une radio qui marche en dehors d'une voiture, posée sur une petite table. Formes simples.
    private static void ElementRadio()
    {
        var g = Groupe("Radio", new Vector3(16f, 0f, -20f));
        var bois = Matiere("Bois", new Color(0.33f, 0.20f, 0.11f));
        var plastique = Matiere("Plastique noir", new Color(0.05f, 0.05f, 0.055f));
        var metal = Matiere("Métal", new Color(0.62f, 0.62f, 0.60f));
        Bloc("Plateau", g, new Vector3(0f, 0.73f, 0f), new Vector3(0.8f, 0.03f, 0.6f), bois);
        for (int i = 0; i < 4; i++) Poser("Pied " + (i + 1), g, new Vector3(i % 2 == 0 ? -0.36f : 0.36f, 0f, i < 2 ? -0.26f : 0.26f), new Vector3(0.04f, 0.715f, 0.04f), bois);

        var poste = new GameObject("Poste de radio");
        poste.transform.SetParent(g, false);
        poste.transform.localPosition = new Vector3(0f, 0.745f, 0.05f);
        poste.transform.localRotation = Quaternion.Euler(0f, 12f, 0f);
        Transform p = poste.transform;
        Poser("Boîtier", p, Vector3.zero, new Vector3(0.38f, 0.20f, 0.10f), plastique);
        foreach (float x in new[] { -0.115f, 0.115f }) Rond("Haut-parleur", p, new Vector3(x, 0.09f, -0.051f), 0.125f, 0.006f, Vector3.forward, metal);
        Bloc("Cadran", p, new Vector3(0f, 0.15f, -0.051f), new Vector3(0.10f, 0.035f, 0.004f), metal);
        foreach (float x in new[] { -0.03f, 0.03f }) Rond("Bouton", p, new Vector3(x, 0.07f, -0.056f), 0.028f, 0.012f, Vector3.forward, metal);
        Bloc("Poignée", p, new Vector3(0f, 0.235f, 0f), new Vector3(0.24f, 0.012f, 0.02f), plastique);
        foreach (float x in new[] { -0.115f, 0.115f }) Bloc("Montant", p, new Vector3(x, 0.217f, 0f), new Vector3(0.012f, 0.036f, 0.02f), plastique);
        var antenne = Rond("Antenne", p, new Vector3(0.215f, 0.33f, 0.035f), 0.005f, 0.30f, new Vector3(0.22f, 1f, 0f), metal);
        Object.DestroyImmediate(antenne.GetComponent<Collider>());

        var r = poste.AddComponent<EmetteurRadio>();
        var s = new SerializedObject(r);
        s.FindProperty("station").objectReferenceValue = AssetDatabase.LoadAssetAtPath<StationRadio>("Assets/Audio/Radio/Radio Médina/Radio Médina.asset");
        s.FindProperty("allumeeAuDepart").boolValue = true;
        s.FindProperty("petitHautParleur").boolValue = true;
        s.FindProperty("cran").intValue = 7;
        s.FindProperty("pres").floatValue = 1.5f;
        s.FindProperty("portee").floatValue = 22f;
        s.FindProperty("place").vector3Value = new Vector3(0f, 0.1f, -0.05f);
        s.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject Rond(string nom, Transform parent, Vector3 centre, float diametre, float epaisseur, Vector3 axe, Material matiere)
    {
        var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        o.name = nom;
        o.transform.SetParent(parent, false);
        o.transform.localPosition = centre;
        o.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axe);
        o.transform.localScale = new Vector3(diametre, epaisseur * 0.5f, diametre);
        o.GetComponent<Renderer>().sharedMaterial = matiere;
        return o;
    }
}
