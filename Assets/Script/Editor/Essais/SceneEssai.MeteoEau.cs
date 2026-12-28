using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Les cinq bouches d'égout du faux quartier, le long de la bordure ; la première n'a plus de plaque.</summary>
    public static readonly Vector3[] Egouts = { new Vector3(2.6f, 0f, 207f), new Vector3(-3.6f, 0f, 202f), new Vector3(3.6f, 0f, 170f), new Vector3(-3.6f, 0f, 124f), new Vector3(3.6f, 0f, 82f) };

    // Le point noir, sous le pont, et les égouts (docs/METEO.md, partie 5)
    static partial void EauDuQuartier(Transform g)
    {
        FabriqueMeteo.ZoneInondable(g, new Vector3(0f, -1.2f, PointBas), new Vector2(44f, 47f));
        var metal = Matiere("Poteau", new Color(0.3f, 0.3f, 0.32f)); var noir = Matiere("Trou", new Color(0.015f, 0.015f, 0.015f)); var feuilles = Matiere("Déchets", new Color(0.23f, 0.19f, 0.11f)); var bois = Matiere("Bois", new Color(0.33f, 0.20f, 0.11f));
        for (int i = 0; i < Egouts.Length; i++)
        {
            var b = new GameObject("Bouche d'égout " + (i + 1)).AddComponent<BoucheEgout>();
            b.transform.SetParent(g, false);
            b.transform.localPosition = Egouts[i] + Vector3.up * Pente(Egouts[i].z);
            b.numero = i; b.sansPlaque = i == 0;
            Mobile(Rond("Trou", b.transform, Vector3.up * 0.004f, 0.6f, 0.004f, Vector3.up, noir));
            if (!b.sansPlaque) for (int k = -3; k <= 3; k++) Mobile(Poser("Barreau", b.transform, new Vector3(k * 0.075f, 0.004f, 0f), new Vector3(0.03f, 0.012f, 2f * Mathf.Sqrt(0.09f - k * k * 0.0056f)), metal));
            // Ce qui la bouche : des feuilles, un carton
            var d = new GameObject("Déchets").transform; d.SetParent(b.transform, false);
            for (int k = 0; k < 7; k++) { var t = Mobile(Poser("Tas", d, Quaternion.Euler(0f, k * 137f, 0f) * new Vector3(0f, 0f, 0.05f + k * 0.035f), new Vector3(0.2f, 0.03f + 0.012f * (k % 3), 0.13f), feuilles)); t.localRotation = Quaternion.Euler(k * 7f % 20f, k * 61f, k * 11f % 16f); }
            d.gameObject.SetActive(false); b.dechets = d.gameObject;
            if (!b.sansPlaque) continue;
            var c = new GameObject("Chaise plantée").transform; c.SetParent(b.transform, false); c.localRotation = Quaternion.Euler(14f, 30f, 9f);
            Mobile(Poser("Assise", c, new Vector3(0f, 0.55f, 0f), new Vector3(0.42f, 0.04f, 0.42f), bois)); Mobile(Poser("Dossier", c, new Vector3(0f, 0.58f, -0.2f), new Vector3(0.42f, 0.5f, 0.03f), bois));
            for (int k = 0; k < 4; k++) Mobile(Poser("Pied", c, new Vector3(k % 2 == 0 ? -0.18f : 0.18f, -0.1f, k < 2 ? -0.18f : 0.18f), new Vector3(0.035f, 0.65f, 0.035f), bois));
            c.gameObject.SetActive(false); b.chaise = c.gameObject;
        }
    }
}
