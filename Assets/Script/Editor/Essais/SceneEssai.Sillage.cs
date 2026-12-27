using UnityEditor;
using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>
    /// Tout ce que le passage d'une voiture fait bouger, le long de la rue : papiers, feuilles et sachets au bord, linge et auvent côté droit, pigeons au milieu.
    /// Rien n'est solide. À part de Rue() : les essais plus anciens gardent la même rue qu'avant.
    /// </summary>
    public static GameObject Legers(Transform rue)
    {
        var g = new GameObject("Objets légers").transform;
        g.SetParent(rue, false);
        GameObject Poser(string nom, float x, float y, float z, float yaw)
        {
            var o = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PreparerLeSillage.Dossier + nom + ".prefab"));
            o.transform.SetParent(g, false);
            o.transform.SetLocalPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
            return o;
        }
        string[] petits = { "Feuille 1", "Papier à plat", "Feuille 2", "Sachet noir", "Feuille 3", "Papier froissé", "Feuille 2", "Sachet blanc", "Feuille 1", "Sachet bleu" };
        for (int i = 0; i < 40; i++)
        {
            // Le long des bordures, là où le vent les range
            float cote = i % 4 == 3 ? -1f : 1f, x = cote * (3.75f - 0.5f * ((i * 37 % 11) / 11f)), z = 22f + i * 1.9f + (i * 53 % 7) * 0.15f;
            Poser(petits[i % petits.Length], x, 0.016f, z, i * 77f);
        }
        // Un fil à linge sur le trottoir, et un auvent
        var metal = Matiere("Poteau", new Color(0.3f, 0.3f, 0.32f));
        void Barre(Vector3 p, Vector3 t) => Object.DestroyImmediate(Bloc("Barre", g, p, t, metal).GetComponent<Collider>());
        Barre(new Vector3(4.9f, 1.08f, 60f), new Vector3(0.04f, 1.9f, 0.04f)); Barre(new Vector3(4.9f, 1.08f, 64f), new Vector3(0.04f, 1.9f, 0.04f)); Barre(new Vector3(4.9f, 2.03f, 62f), new Vector3(0.015f, 0.015f, 4f));
        Poser("Linge blanc", 4.9f, 2.03f, 60.8f, 90f); Poser("Linge rouge", 4.9f, 2.03f, 61.8f, 90f); Poser("Linge bleu", 4.9f, 2.03f, 62.6f, 90f); Poser("Linge blanc", 4.9f, 2.03f, 63.4f, 90f);
        for (int i = 0; i < 4; i++) Barre(new Vector3(i % 2 == 0 ? 5.1f : 6.5f, i % 2 == 0 ? 1.25f : 1.5f, i < 2 ? 70f : 72.6f), new Vector3(0.05f, i % 2 == 0 ? 2.25f : 2.75f, 0.05f));
        Poser("Auvent", 6.5f, 2.87f, 71.3f, 90f).transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-70f, 0f, 0f);
        for (int i = 0; i < 7; i++) Poser("Pigeon", 0.4f + (i * 29 % 13) * 0.22f, 0.014f, 98f + (i * 17 % 11) * 0.3f, i * 103f);
        return g.gameObject;
    }
}
